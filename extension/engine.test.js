// Unit tests for engine.js (run: node engine.test.js)
const assert = require('assert');
const VD = require('./engine.js');

// media type detection
assert.strictEqual(VD.MEDIA_RX.test('https://x.com/a/b.mp4'), true);
assert.strictEqual(VD.MEDIA_RX.test('https://x.com/a/b.mp4?token=1'), true);
assert.strictEqual(VD.MEDIA_RX.test('https://x.com/watch?v=abc'), false);
assert.strictEqual(VD.MEDIA_RX.test('https://x.com/live/index.m3u8'), true);
assert.strictEqual(VD.HLS_RX.test('https://x.com/live/index.m3u8'), true);

// AES detection
assert.strictEqual(VD.isAes('#EXTM3U\n#EXT-X-KEY:METHOD=AES-128,URI="key.bin"'), true);
assert.strictEqual(VD.isAes('#EXTM3U\n#EXTINF:4,'), false);

// master playlist: highest bandwidth wins, relative URL resolved
const master = [
  '#EXTM3U',
  '#EXT-X-STREAM-INF:BANDWIDTH=800000,RESOLUTION=640x360',
  'low/index.m3u8',
  '#EXT-X-STREAM-INF:BANDWIDTH=5000000,RESOLUTION=1920x1080',
  'high/index.m3u8'
].join('\n');
assert.strictEqual(VD.pickBestVariant(master, 'https://cdn.example.com/v/master.m3u8'),
  'https://cdn.example.com/v/high/index.m3u8');

// media playlist: segments resolved against the playlist URL
const media = [
  '#EXTM3U',
  '#EXT-X-VERSION:3',
  '#EXTINF:4.0,',
  'seg0.ts',
  '#EXTINF:4.0,',
  'https://other.example.com/seg1.ts',
  '#EXTINF:4.0,',
  '../seg2.ts'
].join('\n');
const segs = VD.parseSegments(media, 'https://cdn.example.com/v/play/index.m3u8');
assert.deepStrictEqual(segs, [
  'https://cdn.example.com/v/play/seg0.ts',
  'https://other.example.com/seg1.ts',
  'https://cdn.example.com/v/seg2.ts'
]);

// empty playlist
assert.deepStrictEqual(VD.parseSegments('#EXTM3U\n', 'https://a.com/x.m3u8'), []);

console.log('all engine tests passed');
