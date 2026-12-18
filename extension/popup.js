// Prefill with the current tab's URL
chrome.tabs.query({ active: true, currentWindow: true }, function (tabs) {
  if (tabs && tabs[0] && tabs[0].url) document.getElementById('url').value = tabs[0].url;
});

var MEDIA_RX = /\.(mp4|webm|mkv|m4a|mp3|ogg|wav|flac|mov|avi)(\?|#|$)/i;
var HLS_RX = /\.m3u8(\?|#|$)/i;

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

function sendToApp(url, st) {
  st.textContent = 'Sending to app...';
  fetch('http://127.0.0.1:8080/api/download', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ url: url, quality: document.getElementById('quality').value, format: 'MP4' })
  })
    .then(function (r) { return r.json(); })
    .then(function (j) { st.textContent = j.error ? ('Error: ' + j.error) : 'Sent! Check the app.'; })
    .catch(function () { st.textContent = 'App not running - start Video Downloader'; });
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
