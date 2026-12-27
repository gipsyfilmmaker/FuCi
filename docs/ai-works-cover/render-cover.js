'use strict';
/* Render the local cover HTML with headless Chrome; no network or npm packages. */
const fs = require('fs');
const path = require('path');
const cp = require('child_process');
const { pathToFileURL } = require('url');

const dir = __dirname;
const chromeCandidates = [process.env.CHROME_PATH, 'C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'].filter(Boolean);
const chrome = chromeCandidates.find((p) => fs.existsSync(p));
if (!chrome) { console.error('Chrome/Edge not found'); process.exit(2); }
const profile = path.resolve(dir, '..', '..', '.build', 'cover-chrome-profile');
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
async function waitFor(fn, timeout = 15000, interval = 100) {
  const end = Date.now() + timeout;
  while (Date.now() < end) { try { const v = await fn(); if (v) return v; } catch (_) {} await sleep(interval); }
  throw new Error('Timed out');
}
(async () => {
  fs.rmSync(profile, { recursive: true, force: true });
  fs.mkdirSync(profile, { recursive: true });
  const proc = cp.spawn(chrome, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + profile, '--no-first-run', '--no-default-browser-check', '--disable-extensions', '--disable-background-networking', '--hide-scrollbars', 'about:blank'], { stdio: 'ignore', windowsHide: true });
  let ws;
  try {
    const port = Number(await waitFor(() => {
      const f = path.join(profile, 'DevToolsActivePort');
      if (!fs.existsSync(f)) return null;
      return fs.readFileSync(f, 'utf8').trim().split(/\r?\n/)[0] || null;
    }));
    const targets = await waitFor(async () => {
      const list = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
      return list.some((t) => t.type === 'page') ? list : null;
    });
    ws = new WebSocket(targets.find((t) => t.type === 'page').webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { ws.addEventListener('open', resolve, { once: true }); ws.addEventListener('error', reject, { once: true }); });
    let nextId = 0; const pending = new Map(); const errors = [];
    ws.addEventListener('message', (event) => {
      const msg = JSON.parse(String(event.data));
      if (msg.id) { const p = pending.get(msg.id); if (p) { pending.delete(msg.id); msg.error ? p.reject(new Error(JSON.stringify(msg.error))) : p.resolve(msg.result); } }
      else if (msg.method === 'Runtime.exceptionThrown') errors.push(msg.params.exceptionDetails.text);
    });
    const send = (method, params) => new Promise((resolve, reject) => { const id = ++nextId; pending.set(id, { resolve, reject }); ws.send(JSON.stringify({ id, method, params: params || {} })); });
    const evaluate = async (expression) => { const r = await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true }); if (r.exceptionDetails) throw new Error(JSON.stringify(r.exceptionDetails)); return r.result.value; };
    await send('Page.enable'); await send('Runtime.enable');
    await send('Emulation.setDeviceMetricsOverride', { width: 1600, height: 900, deviceScaleFactor: 1, mobile: false });
    await send('Page.navigate', { url: pathToFileURL(path.join(dir, 'cover-16x9.html')).href });
    await waitFor(() => evaluate("document.readyState === 'complete' && document.fonts.status === 'loaded'"));
    await sleep(700);
    const box = await evaluate("(() => { const r = document.querySelector('.cover').getBoundingClientRect(); return { w: r.width, h: r.height, sw: document.documentElement.scrollWidth, sh: document.documentElement.scrollHeight }; })()");
    if (box.w !== 1600 || box.h !== 900 || box.sw > 1600 || box.sh > 900) throw new Error('Unexpected cover box: ' + JSON.stringify(box));
    const shot = await send('Page.captureScreenshot', { format: 'png', captureBeyondViewport: false });
    const out = path.join(dir, 'fuci-ai-works-cover-1600x900.png');
    fs.writeFileSync(out, Buffer.from(shot.data, 'base64'));
    if (errors.length) throw new Error('Page errors: ' + errors.join('; '));
    console.log('cover rendered:', out, fs.statSync(out).size, 'bytes', JSON.stringify(box));
  } finally {
    try { if (ws) ws.close(); } catch (_) {}
    try { proc.kill(); } catch (_) {}
    await sleep(250);
  }
})().catch((e) => { console.error('render failed:', e && e.stack || e); process.exitCode = 1; });
