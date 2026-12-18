// Watches network requests and remembers media URLs per tab, so the popup can
// offer them for download - no external app required.
importScripts('engine.js');
var media = {}; // tabId -> [{url, type, ts}]

chrome.webRequest.onBeforeRequest.addListener(function (d) {
  if (d.tabId < 0 || !VD.MEDIA_RX.test(d.url)) return;
  var list = media[d.tabId] || (media[d.tabId] = []);
  if (list.some(function (x) { return x.url === d.url; })) return;
  var m = d.url.match(VD.MEDIA_RX);
  list.push({ url: d.url, type: m ? m[1].toLowerCase() : '', ts: Date.now() });
  if (list.length > 30) list.shift();
}, { urls: ["<all_urls>"] });

chrome.tabs.onRemoved.addListener(function (tabId) { delete media[tabId]; });

chrome.runtime.onMessage.addListener(function (msg, sender, sendResponse) {
  if (!msg) return;
  if (msg.cmd === 'getMedia') {
    sendResponse(media[msg.tabId] || []);
    return true;
  }
  if (msg.cmd === 'clearMedia') {
    media[msg.tabId] = [];
    sendResponse(true);
    return true;
  }
});
