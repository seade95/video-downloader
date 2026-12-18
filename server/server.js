#!/usr/bin/env node
// Cross-platform web UI server (Windows, macOS, Linux, Android via Termux).
// Requirements: node 16+, yt-dlp on PATH (or set YTDLP), ffmpeg recommended.
//
//   node server/server.js
//
// Then open http://localhost:8080 on this machine, or http://<lan-ip>:8080
// from any phone/tablet on the same network.
const http = require('http');
const fs = require('fs');
const os = require('os');
const path = require('path');
const { spawn } = require('child_process');

const ROOT = path.resolve(__dirname, '..');
const PORT = parseInt(process.env.PORT || '8080', 10);
const DOWNLOAD_DIR = process.env.DOWNLOAD_DIR || path.join(os.homedir(), 'Downloads', 'VideoDownloader');
const YTDLP = process.env.YTDLP || 'yt-dlp';
fs.mkdirSync(DOWNLOAD_DIR, { recursive: true });

const jobs = [];
const queue = [];
let counter = 0;
let running = false;

function findBrowsers() {
  const home = os.homedir();
  const cands = [];
  if (process.platform === 'win32') {
    const local = process.env.LOCALAPPDATA || path.join(home, 'AppData', 'Local');
    const roaming = process.env.APPDATA || path.join(home, 'AppData', 'Roaming');
    cands.push(['chrome', path.join(local, 'Google', 'Chrome', 'User Data')]);
    cands.push(['edge', path.join(local, 'Microsoft', 'Edge', 'User Data')]);
    cands.push(['firefox', path.join(roaming, 'Mozilla', 'Firefox', 'Profiles')]);
    cands.push(['brave', path.join(local, 'BraveSoftware', 'Brave-Browser', 'User Data')]);
  } else if (process.platform === 'darwin') {
    const app = path.join(home, 'Library', 'Application Support');
    cands.push(['chrome', path.join(app, 'Google', 'Chrome')]);
    cands.push(['firefox', path.join(app, 'Firefox', 'Profiles')]);
    cands.push(['brave', path.join(app, 'BraveSoftware', 'Brave-Browser')]);
  } else {
    cands.push(['firefox', path.join(home, '.mozilla', 'firefox')]);
    cands.push(['chrome', path.join(home, '.config', 'google-chrome')]);
    cands.push(['chromium', path.join(home, '.config', 'chromium')]);
  }
  return cands.filter(c => fs.existsSync(c[1])).map(c => c[0]);
}

function lanIp() {
  const nets = os.networkInterfaces();
  for (const name of Object.keys(nets)) {
    for (const net of nets[name] || []) {
      if (net.family === 'IPv4' && !net.internal) return net.address;
    }
  }
  return 'localhost';
}

function runJob(job) {
  job.status = 'running';
  const args = ['-P', DOWNLOAD_DIR, '--newline', '--windows-filenames', '--continue', '--retries', '10', '--fragment-retries', '10'];
  if (job.audio) {
    args.push('-o', '%(title)s.%(ext)s', '-x', '--audio-format', 'mp3', '--audio-quality', '0');
  } else {
    args.push('-o', '%(title)s [%(height)sp].%(ext)s', '--merge-output-format', job.container || 'mp4');
    const avc = "[vcodec~='^(avc1|h264)']";
    if (job.height > 0) {
      const ladder = { 2160: 1440, 1440: 1080, 1080: 720, 720: 480, 480: 360, 360: 240 };
      const h2 = ladder[job.height] || job.height;
      args.push('-f', 'bv*[height<=' + job.height + ']' + avc + '+ba/bv*[height<=' + h2 + ']' + avc + '+ba/bv*[height<=' + job.height + ']+ba/b[height<=' + job.height + ']');
    } else {
      args.push('-f', 'bv*' + avc + '+ba/bv*+ba/b');
    }
    args.push('-S', 'res,fps,hdr:12,vcodec:h264,acodec:aac,ext:mp4:m4a');
    args.push('--ppa', 'Merger:-movflags +faststart');
  }
  const browsers = findBrowsers();
  if (browsers.length) args.push('--cookies-from-browser', browsers[0]);
  args.push(job.url);

  const p = spawn(YTDLP, args, { windowsHide: true });
  const onLine = (line) => {
    const m = line.match(/\[download\]\s+(\d+(?:\.\d+)?)%/);
    if (m) job.pct = parseFloat(m[1]);
    const dest = line.match(/^\[download\] Destination: (.+)$/);
    if (dest) job.message = 'Saving: ' + path.basename(dest[1].trim());
    const already = line.match(/^(.+?) has already been downloaded/);
    if (already) job.message = 'Already downloaded: ' + path.basename(already[1].trim());
    const e = line.match(/^ERROR:\s*(.+)$/);
    if (e) job.message = e[1];
  };
  let buf = '';
  p.stdout.on('data', d => { buf += d; const lines = buf.split(/\r?\n/); buf = lines.pop(); lines.forEach(onLine); });
  let errbuf = '';
  p.stderr.on('data', d => { errbuf += d; const lines = errbuf.split(/\r?\n/); errbuf = lines.pop(); lines.forEach(onLine); });
  const finish = (code, err) => {
    if (job.finished) return;
    job.finished = true;
    if (err) { job.status = 'error'; job.message = err.message; }
    else if (code === 0) { job.status = 'done'; job.pct = 100; if (!job.message) job.message = 'Saved'; }
    else job.status = 'error';
    running = false;
    worker();
  };
  p.on('close', code => finish(code, null));
  p.on('error', err => finish(null, err));
}

function worker() {
  if (running) return;
  const job = queue.shift();
  if (!job) return;
  running = true;
  runJob(job);
}

function json(res, obj) {
  const body = JSON.stringify(obj);
  res.writeHead(200, { 'Content-Type': 'application/json', 'Content-Length': Buffer.byteLength(body) });
  res.end(body);
}

const server = http.createServer((req, res) => {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');
  if (req.method === 'OPTIONS') { res.writeHead(204); res.end(); return; }
  const url = new URL(req.url, 'http://localhost');
  if (req.method === 'GET' && (url.pathname === '/' || url.pathname === '/index.html')) {
    fs.readFile(path.join(ROOT, 'web', 'index.html'), (err, data) => {
      if (err) { res.writeHead(500); res.end('web/index.html missing'); return; }
      res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8' });
      res.end(data);
    });
    return;
  }
  if (url.pathname === '/api/status') {
    let files = [];
    try {
      files = fs.readdirSync(DOWNLOAD_DIR)
        .filter(f => !f.endsWith('.part') && !f.endsWith('.ytdl'))
        .map(f => ({ f, t: fs.statSync(path.join(DOWNLOAD_DIR, f)).mtimeMs }))
        .sort((a, b) => b.t - a.t).slice(0, 50).map(x => x.f);
    } catch (e) { /* ignore */ }
    json(res, {
      port: PORT,
      dir: DOWNLOAD_DIR,
      lan: lanIp(),
      jobs: jobs.slice(-20).reverse().map(j => ({ id: j.id, url: j.url, status: j.status, pct: j.pct || 0, message: j.message || '' })),
      files
    });
    return;
  }
  if (url.pathname === '/api/download' && req.method === 'POST') {
    let body = '';
    req.on('data', d => { body += d; });
    req.on('end', () => {
      let data = {};
      try { data = JSON.parse(body); } catch (e) { /* ignore */ }
      if (!data.url) { json(res, { error: 'missing url' }); return; }
      const job = { id: String(++counter), url: data.url, status: 'queued', pct: 0, message: '', finished: false };
      if (data.quality === 'mp3') job.audio = true;
      else if (data.quality && data.quality !== 'best') job.height = parseInt(data.quality, 10) || 0;
      job.container = (data.format || 'mp4').toLowerCase();
      jobs.push(job);
      queue.push(job);
      worker();
      json(res, { id: job.id });
    });
    return;
  }
  if (url.pathname.startsWith('/files/')) {
    const name = path.basename(decodeURIComponent(url.pathname.slice(7)));
    const full = path.join(DOWNLOAD_DIR, name);
    if (!fs.existsSync(full)) { res.writeHead(404); res.end('not found'); return; }
    const stat = fs.statSync(full);
    res.writeHead(200, {
      'Content-Type': 'application/octet-stream',
      'Content-Length': stat.size,
      'Content-Disposition': 'attachment; filename="' + name + '"'
    });
    fs.createReadStream(full).pipe(res);
    return;
  }
  res.writeHead(404);
  res.end('not found');
});

server.listen(PORT, '0.0.0.0', () => {
  console.log('Video Downloader web UI: http://localhost:' + PORT + '/');
  console.log('Phone/other devices:     http://' + lanIp() + ':' + PORT + '/');
  console.log('Saving to: ' + DOWNLOAD_DIR);
});
