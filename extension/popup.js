// Prefill with the current tab's URL
chrome.tabs.query({ active: true, currentWindow: true }, function (tabs) {
  if (tabs && tabs[0] && tabs[0].url) document.getElementById('url').value = tabs[0].url;
});

var MEDIA_RX = /\.(mp4|webm|mkv|m4a|mp3|ogg|wav|flac|mov|avi)(\?|#|$)/i;
var HLS_RX = /\.m3u8(\?|#|$)/i;
var API_BASES = ['http://127.0.0.1:8080', 'http://localhost:8080'];
var workingBase = null;

// Show the app connection state when the popup opens
function probe(i) {
  i = i || 0;
  var conn = document.getElementById('conn');
  if (i >= API_BASES.length) { conn.textContent = 'App: not running'; conn.style.color = '#c0392b'; return; }
  fetch(API_BASES[i] + '/api/status')
    .then(function (r) { return r.json(); })
    .then(function () { workingBase = API_BASES[i]; conn.textContent = 'App: connected'; conn.style.color = '#2e9e5b'; })
    .catch(function () { probe(i + 1); });
}
probe();

function saveBlob(blob, name) {
  var a = document.createElement('a');
  a.href = URL.createObjectURL(blob);
  a.download = name;
  document.body.appendChild(a);
  a.click();
  setTimeout(function () { URL.revokeObjectURL(a.href); a.remove(); }, 5000);
}

// Merge an HLS playlist into one file without the app
function mergeHls(url, st) {
  st.textContent = 'Fetching playlist...';
  fetch(url).then(function (r) { return r.text(); }).then(function (text) {
    if (/#EXT-X-KEY:METHOD=AES/.test(text)) throw new Error('encrypted stream');
    var base = url.substring(0, url.lastIndexOf('/') + 1);
    var segs = text.split('\n').map(function (l) { return l.trim(); })
      .filter(function (l) { return l && l[0] !== '#'; })
      .map(function (l) { return /^https?:/.test(l) ? l : base + l; });
    if (!segs.length) throw new Error('no segments');
    if (segs.length > 900) throw new Error('playlist too long');
    var parts = [];
    var done = 0;
    function next() {
      if (done >= segs.length) {
        st.textContent = 'Saving...';
        saveBlob(new Blob(parts, { type: 'video/mp2t' }), 'video.ts');
        st.textContent = 'Saved video.ts (' + parts.length + ' segments) - plays in VLC';
        return;
      }
      fetch(segs[done]).then(function (r) { return r.arrayBuffer(); }).then(function (buf) {
        parts.push(buf);
        done++;
        st.textContent = 'Downloading segments: ' + done + '/' + segs.length;
        next();
      }).catch(function () { st.textContent = 'Segment failed - send it to the app instead'; });
    }
    next();
  }).catch(function (e) {
    st.textContent = 'Direct HLS failed (' + e.message + ') - sending to app...';
    sendToApp(url, st);
  });
}

function sendToApp(url, st, i) {
  i = i || 0;
  if (workingBase) { i = API_BASES.indexOf(workingBase); }
  if (i < 0 || i >= API_BASES.length) { st.textContent = 'App not running - start Video Downloader'; return; }
  st.textContent = 'Sending to app (' + API_BASES[i] + ')...';
  fetch(API_BASES[i] + '/api/download', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ url: url, quality: document.getElementById('quality').value, format: 'MP4' })
  })
    .then(function (r) { return r.json(); })
    .then(function (j) {
      workingBase = API_BASES[i];
      st.textContent = j.error ? ('App error: ' + j.error) : 'Sent! Check the app.';
    })
    .catch(function () { workingBase = null; sendToApp(url, st, i + 1); });
}

document.getElementById('go').onclick = function () {
  var url = document.getElementById('url').value.trim();
  var st = document.getElementById('st');
  if (!url) { st.textContent = 'Paste a URL first'; return; }
  if (MEDIA_RX.test(url)) {
    // direct media file: download right here, no app needed
    chrome.downloads.download({ url: url }, function (id) {
      if (id === undefined || chrome.runtime.lastError) {
        st.textContent = 'Direct download failed - sending to app...';
        sendToApp(url, st);
      } else {
        st.textContent = 'Downloading directly in the browser...';
      }
    });
    return;
  }
  if (HLS_RX.test(url)) { mergeHls(url, st); return; }
  sendToApp(url, st);
};
