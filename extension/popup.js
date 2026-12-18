// Prefill with the current tab's URL
chrome.tabs.query({ active: true, currentWindow: true }, function (tabs) {
  if (tabs && tabs[0] && tabs[0].url) document.getElementById('url').value = tabs[0].url;
});

document.getElementById('go').onclick = function () {
  var url = document.getElementById('url').value.trim();
  var st = document.getElementById('st');
  if (!url) { st.textContent = 'Paste a URL first'; return; }
  st.textContent = 'Sending...';
  fetch('http://127.0.0.1:8080/api/download', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ url: url, quality: document.getElementById('quality').value, format: 'MP4' })
  })
    .then(function (r) { return r.json(); })
    .then(function (j) { st.textContent = j.error ? ('Error: ' + j.error) : 'Sent! Check the app.'; })
    .catch(function () { st.textContent = 'App not running - start Video Downloader'; });
};
