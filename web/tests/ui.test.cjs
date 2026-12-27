/* Headless Chrome end-to-end check for web/index.html (CDP, no external packages). */
const fs = require('fs');
const path = require('path');
const cp = require('child_process');
const { pathToFileURL } = require('url');

const root = path.resolve(__dirname, '..', '..');
const chromeCandidates = [
  process.env.CHROME_PATH,
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe',
  'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome',
  '/usr/bin/google-chrome', '/usr/bin/google-chrome-stable', '/usr/bin/chromium', '/usr/bin/chromium-browser'
].filter(Boolean);
const chrome = chromeCandidates.find((candidate) => fs.existsSync(candidate));
if (!chrome) {
  console.error('Chrome/Edge was not found. Set CHROME_PATH to a Chromium-based browser executable.');
  process.exit(2);
}
const profile = path.join(root, '.build', 'chrome-web-profile');
const shotDir = path.join(root, '.build', 'web-shots');
const downloadDir = path.join(root, '.build', 'web-downloads');
const pageUrl = pathToFileURL(path.join(root, 'web', 'index.html')).href;
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
const results = [];
function check(condition, name, detail) {
  results.push({ ok: !!condition, name, detail });
  console.log((condition ? 'PASS ' : 'FAIL ') + name + (detail === undefined ? '' : ' :: ' + detail));
}

async function waitFor(fn, timeout = 10000, interval = 80, label = 'condition') {
  const deadline = Date.now() + timeout;
  let lastError;
  while (Date.now() < deadline) {
    try {
      const value = await fn();
      if (value) return value;
    } catch (error) { lastError = error; }
    await sleep(interval);
  }
  throw new Error('Timed out waiting for ' + label + (lastError ? ': ' + lastError.message : ''));
}

function launchChrome() {
  fs.rmSync(profile, { recursive: true, force: true });
  fs.mkdirSync(profile, { recursive: true });
  return cp.spawn(chrome, [
    '--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + profile,
    '--no-first-run', '--no-default-browser-check', '--disable-extensions',
    '--disable-background-networking', '--window-size=1440,960', 'about:blank'
  ], { stdio: 'ignore', windowsHide: true });
}

async function main() {
  fs.mkdirSync(shotDir, { recursive: true });
  fs.rmSync(downloadDir, { recursive: true, force: true });
  fs.mkdirSync(downloadDir, { recursive: true });
  const proc = launchChrome();
  let ws;
  try {
    const activePort = await waitFor(() => {
      const f = path.join(profile, 'DevToolsActivePort');
      if (!fs.existsSync(f)) return null;
      const lines = fs.readFileSync(f, 'utf8').trim().split(/\r?\n/);
      return lines[0] ? lines[0] : null;
    }, 15000, 100, 'DevToolsActivePort');
    const port = Number(activePort);
    const targets = await waitFor(async () => {
      try {
        const res = await fetch(`http://127.0.0.1:${port}/json/list`);
        const json = await res.json();
        return json.some((t) => t.type === 'page') ? json : null;
      } catch (error) { return null; }
    }, 10000, 100, 'page target');
    const page = targets.find((t) => t.type === 'page');
    ws = new WebSocket(page.webSocketDebuggerUrl);
    await new Promise((resolve, reject) => {
      ws.addEventListener('open', resolve, { once: true });
      ws.addEventListener('error', reject, { once: true });
    });

    let nextId = 0;
    const pending = new Map();
    const events = [];
    const consoleErrors = [];
    ws.addEventListener('message', (event) => {
      const message = JSON.parse(String(event.data));
      if (message.id) {
        const waiter = pending.get(message.id);
        if (!waiter) return;
        pending.delete(message.id);
        if (message.error) waiter.reject(new Error(JSON.stringify(message.error)));
        else waiter.resolve(message.result);
      } else {
        events.push(message);
        if (message.method === 'Runtime.exceptionThrown') {
          consoleErrors.push('EXCEPTION: ' + JSON.stringify(message.params.exceptionDetails).slice(0, 800));
        }
        if (message.method === 'Log.entryAdded' && ['error'].includes(message.params.entry.level)) {
          consoleErrors.push('LOG: ' + message.params.entry.text + ' ' + (message.params.entry.url || ''));
        }
      }
    });

    function send(method, params = {}) {
      return new Promise((resolve, reject) => {
        const id = ++nextId;
        pending.set(id, { resolve, reject });
        ws.send(JSON.stringify({ id, method, params }));
      });
    }
    async function evaluate(expression, options = {}) {
      const r = await send('Runtime.evaluate', {
        expression, returnByValue: true, awaitPromise: !!options.awaitPromise, userGesture: !!options.userGesture
      });
      if (r.exceptionDetails) throw new Error('JS exception: ' + JSON.stringify(r.exceptionDetails).slice(0, 800));
      return r.result.value;
    }
    async function screenshot(name, fullPage = false) {
      let params = { format: 'png', fromSurface: true, captureBeyondViewport: fullPage };
      if (fullPage) {
        const metrics = await send('Page.getLayoutMetrics');
        const size = metrics.cssContentSize;
        params.clip = { x: 0, y: 0, width: size.width, height: size.height, scale: 1 };
      }
      const shot = await send('Page.captureScreenshot', params);
      const file = path.join(shotDir, name);
      fs.writeFileSync(file, Buffer.from(shot.data, 'base64'));
      console.log('screenshot ' + name + ' ' + fs.statSync(file).size + ' bytes');
    }
    async function setViewport(width, height, mobile) {
      await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile });
      await sleep(250);
    }

    await send('Page.enable');
    await send('Runtime.enable');
    await send('Log.enable');
    await send('Network.enable');
    // Headless Chrome starts without an OS-focused window; emulate focus so clipboard/execCommand behave like a user click.
    await send('Emulation.setFocusEmulationEnabled', { enabled: true });
    await setViewport(1440, 960, false);
    await send('Page.navigate', { url: pageUrl });
    await waitFor(async () => await evaluate("document.documentElement.dataset.ready === 'true'"), 10000, 80, 'app ready');
    check(true, 'page loads via file://', pageUrl);
    const initial = await evaluate(`JSON.stringify({
      title: document.title, ready: document.documentElement.dataset.ready,
      secure: window.isSecureContext, copyDisabled: document.getElementById('copyBtn').disabled,
      downloadDisabled: document.getElementById('downloadBtn').disabled,
      emptyVisible: !document.getElementById('emptyState').hidden,
      badge: document.getElementById('batchBadge').textContent,
      count: document.getElementById('countOut').textContent, line: document.getElementById('lineOut').textContent,
      poem: document.getElementById('poemOut').textContent,
      stat: document.getElementById('statLeft').textContent,
      bodyW: document.body.scrollWidth, innerW: window.innerWidth, bodyH: document.body.scrollHeight
    })`);
    const init = JSON.parse(initial);
    console.log('INITIAL ' + JSON.stringify(init));
    check(init.copyDisabled && init.downloadDisabled, 'copy/export disabled before generating');
    check(init.emptyVisible && init.badge === '等待落笔', 'empty state is shown on first load');
    check(init.count === '12' && init.line === '10' && init.poem === '96', 'default values 12 / 10 / 96');
    check(init.secure === true, 'file page is a secure context for clipboard API');
    check(init.bodyW <= init.innerW + 1, 'desktop has no horizontal overflow', init.bodyW + ' <= ' + init.innerW);
    await screenshot('desktop-home.png');

    // ---- generate default ----
    await evaluate("document.getElementById('generateBtn').click(); 1", { userGesture: true });
    await waitFor(async () => await evaluate("document.documentElement.dataset.generated === '12'"), 8000, 60, 'default generated');
    await sleep(450);
    const gen = JSON.parse(await evaluate(`JSON.stringify({
      articles: document.querySelectorAll('#poems > article.poem').length,
      dividers: document.querySelectorAll('#poems > .poem-divider').length,
      badge: document.getElementById('batchBadge').textContent,
      statLeft: document.getElementById('statLeft').textContent,
      statRight: document.getElementById('statRight').textContent,
      copyDisabled: document.getElementById('copyBtn').disabled,
      downloadDisabled: document.getElementById('downloadBtn').disabled,
      firstTitle: document.querySelector('.poem-title').textContent,
      firstTone: document.querySelector('.poem-tone').textContent,
      lines: document.querySelectorAll('.poem-line').length,
      seed: document.getElementById('poems').dataset.seed,
      texts: window.FuCiDemo.getBatch().poems.map(p => p.lines.map(l => l.text).join('')).join('').length,
      total: window.FuCiDemo.getBatch().totalCharacters,
      scrollTop: document.getElementById('paperScroll').scrollTop,
      bodyW: document.body.scrollWidth, innerW: window.innerWidth, bodyH: document.body.scrollHeight
    })`));
    console.log('AFTER GENERATE ' + JSON.stringify(gen));
    check(gen.articles === 12 && gen.dividers === 11, 'default generates 12 poems with separators');
    check(gen.badge === '已得 12 首', 'badge updates to 已得 12 首');
    check(gen.total === 1152 && gen.statLeft.startsWith('实测 10.0 字/行 · 96.0 字/首 · 共 1,152 字'), 'stats show measured values', gen.statLeft);
    check(!gen.copyDisabled && !gen.downloadDisabled, 'copy/export enabled after generating');
    check(gen.firstTitle.startsWith('《') && gen.firstTitle.endsWith('》'), 'first title has Chinese book marks', gen.firstTitle);
    check(gen.bodyW <= gen.innerW + 1, 'desktop generated view has no horizontal overflow', gen.bodyW + ' <= ' + gen.innerW);
    await screenshot('desktop-generated.png');

    // ---- download TXT ----
    await send('Browser.setDownloadBehavior', { behavior: 'allow', downloadPath: downloadDir, eventsEnabled: true });
    await evaluate("document.getElementById('downloadBtn').click(); 1", { userGesture: true });
    const downloaded = await waitFor(() => {
      const files = fs.readdirSync(downloadDir).filter((f) => f.endsWith('.txt'));
      return files.length ? path.join(downloadDir, files[0]) : null;
    }, 8000, 100, 'TXT download');
    // Wait for download to settle.
    await sleep(300);
    const dlBytes = fs.readFileSync(downloaded);
    const dlText = dlBytes.toString('utf8');
    check(dlBytes[0] === 0xEF && dlBytes[1] === 0xBB && dlBytes[2] === 0xBF, 'downloaded TXT starts with UTF-8 BOM');
    check(dlText.includes('\r\n') && !dlText.replace(/\r\n/g, '').includes('\n'), 'downloaded TXT uses CRLF');
    check(dlText.length > 1500 && dlText.includes('《') && dlText.includes(' / '), 'downloaded TXT has all poem formatting', 'chars=' + dlText.length);
    const pageText = await evaluate("window.FuCiDemo.formatPlainText(window.FuCiDemo.getBatch())");
    check(dlText.replace(/^\uFEFF/, '') === pageText, 'downloaded TXT equals the copyable manuscript');
    console.log('DOWNLOADED ' + path.basename(downloaded) + ' ' + dlBytes.length + ' bytes');

    // ---- clipboard copy (navigator.clipboard path) ----
    await send('Page.bringToFront');
    let granted = false;
    try {
      await send('Browser.grantPermissions', { permissions: ['clipboardReadWrite', 'clipboardSanitizedWrite'], origin: 'file://' });
      granted = true;
    } catch (error) { console.log('grantPermissions warning: ' + error.message); }
    await evaluate("document.getElementById('copyBtn').click(); 1", { userGesture: true });
    await sleep(450);
    const copyState = JSON.parse(await evaluate(`JSON.stringify({
      label: document.getElementById('copyLabel').textContent,
      copiedClass: document.getElementById('copyBtn').classList.contains('copied'),
      toast: document.getElementById('toast').textContent,
      toastShow: document.getElementById('toast').classList.contains('show'),
      aria: document.getElementById('copyBtn').getAttribute('aria-label')
    })`));
    console.log('COPY STATE ' + JSON.stringify(copyState));
    check(copyState.label === '已复制' && copyState.copiedClass && copyState.toastShow, 'copy button gives inline feedback', copyState.toast);
    check(copyState.toast.includes('已复制 12 首'), 'toast confirms 12 copied poems');
    let clipRead = null;
    try {
      clipRead = JSON.parse(await evaluate(`(async () => {
        try {
          const clip = await navigator.clipboard.readText();
          const expected = window.FuCiDemo.formatPlainText(window.FuCiDemo.getBatch());
          return JSON.stringify({ ok: true, len: clip.length, same: clip === expected, head: clip.slice(0, 32) });
        } catch (e) { return JSON.stringify({ ok: false, error: String(e) }); }
      })()`, { awaitPromise: true, userGesture: true }));
    } catch (error) { clipRead = { ok: false, error: error.message }; }
    console.log('CLIPBOARD READ ' + JSON.stringify(clipRead));
    check(clipRead && clipRead.ok && clipRead.same, 'system clipboard receives the full manuscript', JSON.stringify(clipRead).slice(0, 200));
    await screenshot('desktop-copied.png');

    // ---- forced rejection → legacy execCommand fallback ----
    const fallback = JSON.parse(await evaluate(`(async () => {
      const original = navigator.clipboard;
      Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText: function () { return Promise.reject(new Error('forced')); } } });
      document.getElementById('copyBtn').click();
      await new Promise(r => setTimeout(r, 450));
      let read = null;
      try { const t = await original.readText(); read = { len: t.length, same: t === window.FuCiDemo.formatPlainText(window.FuCiDemo.getBatch()) }; } catch (e) { read = { error: String(e) }; }
      Object.defineProperty(navigator, 'clipboard', { configurable: true, value: original });
      return JSON.stringify({ label: document.getElementById('copyLabel').textContent, toast: document.getElementById('toast').textContent, read });
    })()`, { awaitPromise: true, userGesture: true }));
    console.log('FALLBACK COPY ' + JSON.stringify(fallback));
    check(fallback.read && fallback.read.same && fallback.label === '已复制', 'execCommand fallback still copies all text when Clipboard API rejects');

    // ---- Ctrl+Enter regenerates via real key events ----
    const beforeSeed = await evaluate("document.getElementById('poems').dataset.seed");
    await send('Input.dispatchKeyEvent', { type: 'rawKeyDown', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13, nativeVirtualKeyCode: 13, modifiers: 2 });
    await send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Enter', code: 'Enter', windowsVirtualKeyCode: 13, nativeVirtualKeyCode: 13, modifiers: 2 });
    await waitFor(async () => (await evaluate("document.getElementById('poems').dataset.seed")) !== beforeSeed, 8000, 80, 'Ctrl+Enter regeneration');
    const afterSeed = await evaluate("document.getElementById('poems').dataset.seed");
    check(afterSeed !== beforeSeed, 'Ctrl+Enter generates a new batch', beforeSeed + ' -> ' + afterSeed);
    await sleep(350);

    // ---- preset + generate ----
    await evaluate("document.querySelector('.chip[data-preset=\"tipsy\"]').click(); 1", { userGesture: true });
    const presetState = JSON.parse(await evaluate(`JSON.stringify({
      count: document.getElementById('countOut').textContent, line: document.getElementById('lineOut').textContent,
      poem: document.getElementById('poemOut').textContent,
      pressed: Array.from(document.querySelectorAll('.chip')).map(b => b.getAttribute('aria-pressed')),
      fill: document.getElementById('count').style.getPropertyValue('--p')
    })`));
    console.log('PRESET ' + JSON.stringify(presetState));
    check(presetState.count === '6' && presetState.line === '8' && presetState.poem === '56', 'preset 微醺 sets 6 / 8 / 56');
    check(presetState.pressed.join(',') === 'true,false,false', 'active preset aria-pressed reflects selection');
    check(presetState.fill && parseFloat(presetState.fill) > 10 && parseFloat(presetState.fill) < 20, 'range slider fill updates', presetState.fill);
    await evaluate("document.getElementById('generateBtn').click(); 1", { userGesture: true });
    await waitFor(async () => await evaluate("document.documentElement.dataset.generated === '6'"), 8000, 60, 'tipsy generated');
    await sleep(450);
    const tipsy = JSON.parse(await evaluate(`JSON.stringify({ articles: document.querySelectorAll('#poems > article.poem').length,
      statLeft: document.getElementById('statLeft').textContent, badge: document.getElementById('batchBadge').textContent,
      firstTitle: document.querySelector('.poem-title').textContent })`));
    console.log('TIPSY ' + JSON.stringify(tipsy));
    check(tipsy.articles === 6 && tipsy.badge === '已得 6 首', 'generate after preset produces 6 poems');
    check(tipsy.statLeft.includes('共 336 字'), 'tipsy stats total 336 Han', tipsy.statLeft);
    await screenshot('desktop-tipsy.png');

    // ---- viewport checks: compact desktop & mobile ----
    await sleep(3300); // let the copy toast finish so documentation screenshots are clean
    await setViewport(1366, 768, false);
    const compact = JSON.parse(await evaluate(`JSON.stringify({ scrollWidth: document.documentElement.scrollWidth, innerWidth: window.innerWidth,
      scrollHeight: document.documentElement.scrollHeight, innerHeight: window.innerHeight,
      recipeOverflow: document.querySelector('.recipe').scrollHeight - document.querySelector('.recipe').clientHeight,
      paperScrollH: document.getElementById('paperScroll').clientHeight })`));
    console.log('1366x768 ' + JSON.stringify(compact));
    check(compact.scrollWidth <= compact.innerWidth + 1, '1366×768 no horizontal overflow');
    check(compact.recipeOverflow <= 1, 'recipe fits at 1366×768 without its own scrollbar', String(compact.recipeOverflow));
    await screenshot('desktop-1366x768.png');

    await setViewport(390, 844, true);
    await sleep(300);
    const mobile = JSON.parse(await evaluate(`JSON.stringify({ scrollWidth: document.documentElement.scrollWidth, innerWidth: window.innerWidth,
      scrollHeight: document.documentElement.scrollHeight,
      paperH: document.querySelector('.paper').getBoundingClientRect().height,
      recipeH: document.querySelector('.recipe').getBoundingClientRect().height,
      actionsW: document.querySelector('.actions').getBoundingClientRect().width,
      paperW: document.querySelector('.paper').getBoundingClientRect().width,
      col: getComputedStyle(document.querySelector('.workspace')).flexDirection })`));
    console.log('390x844 ' + JSON.stringify(mobile));
    check(mobile.scrollWidth <= mobile.innerWidth + 1, '390px mobile no horizontal overflow', mobile.scrollWidth + ' <= ' + mobile.innerWidth);
    check(mobile.col === 'column', 'mobile stacks recipe above manuscript');
    check(mobile.actionsW <= mobile.paperW, 'mobile action buttons fit in paper card');
    await evaluate("window.scrollTo(0, 0); 1");
    await screenshot('mobile-top.png');
    await evaluate("window.scrollTo(0, 430); 1");
    await sleep(150);
    await screenshot('mobile-manuscript.png');
    await evaluate("window.scrollTo(0, 0); 1");
    await screenshot('mobile-full.png', true);

    // ---- max batch stress: 36 poems × 240 chars, 4 chars/line → 2160 lines ----
    await setViewport(1440, 960, false);
    const stress = JSON.parse(await evaluate(`(() => {
      document.getElementById('count').value = '36';
      document.getElementById('line').value = '4';
      document.getElementById('poem').value = '240';
      document.getElementById('count').dispatchEvent(new Event('input', { bubbles: true }));
      const start = performance.now();
      document.getElementById('generateBtn').click();
      const ms = performance.now() - start;
      const batch = window.FuCiDemo.getBatch();
      return JSON.stringify({ ms, generated: document.documentElement.dataset.generated,
        articles: document.querySelectorAll('#poems > article.poem').length,
        lines: document.querySelectorAll('.poem-line').length,
        total: batch.totalCharacters, totalLines: batch.totalLines,
        statLeft: document.getElementById('statLeft').textContent,
        statRight: document.getElementById('statRight').textContent,
        scrollW: document.documentElement.scrollWidth, innerW: window.innerWidth,
        paperScrollTop: document.getElementById('paperScroll').scrollTop });
    })()`, { userGesture: true }));
    console.log('MAX STRESS ' + JSON.stringify(stress));
    check(stress.articles === 36 && stress.lines === 2160 && stress.total === 8640, 'max batch renders 36 poems / 2160 lines / 8640 Han');
    check(stress.statLeft.includes('共 8,640 字') && stress.generated === '36', 'max batch stats are accurate');
    check(stress.ms < 3000, 'max batch generation + DOM render stays below 3 seconds in headless Chrome', stress.ms.toFixed(1) + ' ms');
    check(stress.paperScrollTop === 0 && stress.scrollW <= stress.innerW + 1, 'max batch scrolls to top and does not overflow horizontally');
    await sleep(250);
    await screenshot('desktop-max.png');

    // ---- console/runtime health ----
    const relevantErrors = consoleErrors.filter((line) => !line.includes('favicon'));
    check(relevantErrors.length === 0, 'no runtime exceptions or console errors', relevantErrors.join(' || ').slice(0, 500));
    const requestUrls = events.filter((e) => e.method === 'Network.requestWillBeSent').map((e) => e.params.request.url);
    const externalRequests = requestUrls.filter((u) => !/^(file:|data:|blob:)/.test(u));
    console.log('network request URLs: ' + JSON.stringify(requestUrls));
    check(requestUrls.some((u) => u.startsWith('file:') && u.endsWith('/web/index.html')), 'page itself loaded from local HTML file');
    check(externalRequests.length === 0, 'no http/https/CDN request is made', externalRequests.join(', '));
    check(events.filter((e) => e.method === 'Runtime.exceptionThrown').length === 0, 'no uncaught runtime exceptions');
  } finally {
    try { if (ws) ws.close(); } catch (e) {}
    try {
      if (process.platform === 'win32') cp.execFileSync('taskkill', ['/PID', String(proc.pid), '/T', '/F'], { stdio: 'ignore' });
      else proc.kill('SIGKILL');
    } catch (e) {}
  }
}

main().then(() => {
  const failed = results.filter((r) => !r.ok);
  console.log(`\n==== WEB UI TEST: ${results.length - failed.length}/${results.length} passed ====`);
  if (failed.length) { for (const f of failed) console.log('FAILED: ' + f.name + ' :: ' + (f.detail || '')); process.exit(1); }
}).catch((error) => { console.error(error && error.stack || error); process.exit(2); });
