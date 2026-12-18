// Shared pure logic for the extension - no DOM, no chrome APIs.
// Loaded by background.js (importScripts), popup.html (<script>), and Node tests.
var VD = (function () {
  var MEDIA_RX = /\.(mp4|webm|mkv|m4a|mp3|ogg|wav|flac|mov|avi|m3u8|mpd)(\?|#|$)/i;
  var HLS_RX = /\.m3u8(\?|#|$)/i;

  function resolveUrl(base, rel) {
    try { return new URL(rel, base).href; } catch (e) { return rel; }
  }

  function isAes(text) { return /#EXT-X-KEY:METHOD=AES/.test(text); }

  // For a master playlist, return the highest-bandwidth variant URL (absolute)
  function pickBestVariant(text, baseUrl) {
    var lines = text.split('\n').map(function (l) { return l.trim(); });
    var best = null;
    var bestBw = -1;
    for (var i = 0; i < lines.length; i++) {
      var m = lines[i].match(/^#EXT-X-STREAM-INF:.*BANDWIDTH=(\d+)/);
      if (!m) continue;
      for (var j = i + 1; j < lines.length; j++) {
        if (!lines[j]) continue;
        if (lines[j][0] === '#') continue;
        var bw = parseInt(m[1], 10);
        if (bw > bestBw) { bestBw = bw; best = resolveUrl(baseUrl, lines[j]); }
        break;
      }
    }
    return best;
  }

  // Media playlist -> absolute segment URLs
  function parseSegments(text, baseUrl) {
    return text.split('\n').map(function (l) { return l.trim(); })
      .filter(function (l) { return l && l[0] !== '#'; })
      .map(function (l) { return resolveUrl(baseUrl, l); });
  }

  return {
    MEDIA_RX: MEDIA_RX,
    HLS_RX: HLS_RX,
    resolveUrl: resolveUrl,
    isAes: isAes,
    pickBestVariant: pickBestVariant,
    parseSegments: parseSegments
  };
})();
if (typeof module !== 'undefined' && module.exports) module.exports = VD;
