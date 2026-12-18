// Standalone media downloader - works without the desktop app.
// The background worker records media URLs it sees per tab; this popup offers
// them for download (direct files via chrome.downloads, HLS merged in-page).
// The app is only an optional fallback for encrypted streams / page extraction.

var API_BASES = ['http://127.0.0.1:8080', 'http://localhost:8080'];
var workingBase = null;
var currentTabId = null;

// Optional app connection probe
function probe(i) {
  i = i || 0;
  var conn = document.getElementById('conn');
  if (i >= API_BASES.length) {
    conn.textContent = 'Standalone mode - no app needed';
    conn.style.color = '#2e9e5b';
    return;
  }
  fetch(API_BASES[i] + '/api/status')
    .then(function (r) { return r.json(); })
    .then(function () {
      workingBase = API_BASES[i];
      conn.textContent = 'App connected (optional)';
      conn.style.color = '#2e9e5b';
    })
    .catch(function () { probe(i + 1); });
}
probe();

// ---- detected media list ----
chrome.tabs.query({ active: true, currentWindow: true }, function (tabs) {
  var tab = tabs && tabs[0];
  if (!tab) return;
  currentTabId = tab.id;
  if (tab.url) document.getElementById('url').value = tab.url;
  try {
    chrome.runtime.sendMessage({ cmd: 'getMedia', tabId: tab.id }, function (list) {
      if (chrome.runtime.lastError) { renderMedia([]); return; }
      renderMedia(list || []);
    });
  } catch (e) { renderMedia([]); }
});

function renderMedia(list) {
  var box = document.getElementById('media');
  if (!list.length) {
    box.innerHTML = '<div class="empty">Nothing yet - play the video, then reopen this popup.</div>';
    return;
  }
  box.innerHTML = '';
  list.slice().reverse().forEach(function (item) {
    var row = document.createElement('div');
    row.className = 'mrow';
    var tag = document.createElement('span');
    tag.className = 'tag';
    tag.textContent = (item.type || 'media').toUpperCase();
    var name = document.createElement('span');
    name.className = 'mname';
    var base = item.url.split('/').pop().split('?')[0];
    try { base = decodeURIComponent(base); } catch (e) { }
    name.textContent = base || item.url;
    name.title = item.url;
    var btn = document.createElement('button');
    btn.className = 'mini';
    btn.textContent = 'Get';
    btn.onclick = function () { startDownload(item.url); };
    row.appendChild(tag);
    row.appendChild(name);
    row.appendChild(btn);
    box.appendChild(row);
  });
}

// ---- download engine ----
function saveBlob(blob, name) {
  var a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = name;
  document.body.appendChild(a);
  a.click();
  setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 5000);
}

function mergeHls(url, st) {
  st.textContent = 'Fetching playlist...';
  return fetch(url).then(function (r) { return r.text(); }).then(function (text) {
    // master playlist: pick the highest-bandwidth variant
    if (/#EXT-X-STREAM-INF/.test(text)) {
      var best = VD.pickBestVariant(text, url);
      if (best) return mergeHls(best, st);
    }
    if (VD.isAes(text)) throw new Error('encrypted stream');
    var segs = VD.parseSegments(text, url);
    if (!segs.length) throw new Error('no segments');
    if (segs.length > 900) throw new Error('playlist too long');
    var parts = [];
    var done = 0;
    return new Promise(function (resolve, reject) {
      function next() {
        if (done >= segs.length) {
          saveBlob(new Blob(parts, { type: 'video/mp2t' }), 'video.ts');
          st.textContent = 'Saved video.ts (' + parts.length + ' segments) - plays in VLC';
          resolve();
          return;
        }
        fetch(segs[done]).then(function (r) { return r.arrayBuffer(); }).then(function (buf) {
          parts.push(buf);
          done++;
          st.textContent = 'Downloading segments: ' + done + '/' + segs.length;
          next();
        }).catch(function () {
          st.textContent = 'Segment failed - try again or use the app';
          reject(new Error('segment'));
        });
      }
      next();
    });
  }).catch(function (e) {
    if (e.message === 'segment') return;
    st.textContent = 'Direct HLS failed (' + e.message + ') - trying the app...';
    sendToApp(url, st);
  });
}

function startDownload(url) {
  var st = document.getElementById('st');
  if (VD.HLS_RX.test(url)) { mergeHls(url, st); return; }
  if (/\.mpd(\?|#|$)/i.test(url)) { st.textContent = 'DASH (.mpd) needs the app - trying...'; sendToApp(url, st); return; }
  chrome.downloads.download({ url: url }, function (id) {
    if (id === undefined || chrome.runtime.lastError) {
      st.textContent = 'Browser refused - trying the app...';
      sendToApp(url, st);
    } else {
      st.textContent = 'Downloading in the browser...';
    }
  });
}

// ---- optional app fallback ----
function sendToApp(url, st, i) {
  i = i || 0;
  if (workingBase) i = API_BASES.indexOf(workingBase);
  if (i < 0 || i >= API_BASES.length) {
    st.textContent = 'Can\'t download this one standalone - the desktop app is needed.';
    return;
  }
  st.textContent = 'Sending to app...';
  fetch(API_BASES[i] + '/api/download', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ url: url, quality: 'best', format: 'MP4' })
  })
    .then(function (r) { return r.json(); })
    .then(function (j) {
      workingBase = API_BASES[i];
      st.textContent = j.error ? ('App error: ' + j.error) : 'Sent to the app!';
    })
    .catch(function () { workingBase = null; sendToApp(url, st, i + 1); });
}

document.getElementById('go').onclick = function () {
  var url = document.getElementById('url').value.trim();
  var st = document.getElementById('st');
  if (!url) { st.textContent = 'Paste a URL first'; return; }
  if (!VD.MEDIA_RX.test(url)) {
    st.textContent = 'Not a media link - sending the page to the app if it is running...';
    sendToApp(url, st);
    return;
  }
  startDownload(url);
};
