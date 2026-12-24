// Headless browser smoke test used by CI: serves the published WASM web root under /Picasa.AwA/
// and verifies boot + folder upload + image listing with a real Chromium browser.
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { chromium } from 'playwright-core';

const wwwroot = path.resolve(process.argv[2] ?? 'out/browser/wwwroot');
const screenshots = path.resolve(process.argv[3] ?? 'docs/screenshots');
const prefix = '/Picasa.AwA/';

if (!fs.existsSync(path.join(wwwroot, 'index.html'))) {
  console.error('Missing published web root:', wwwroot);
  process.exit(1);
}

const album = fs.mkdtempSync(path.join(os.tmpdir(), 'picasa-album-'));
for (const name of ['library.png', 'viewer.png']) {
  const src = path.join(screenshots, name);
  if (fs.existsSync(src)) fs.copyFileSync(src, path.join(album, name));
}
if (fs.readdirSync(album).length === 0) {
  console.error('No smoke test images found in', screenshots);
  process.exit(1);
}

const mime = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.mjs': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.wasm': 'application/wasm',
  '.otf': 'font/otf',
  '.ttf': 'font/ttf',
  '.png': 'image/png',
  '.svg': 'image/svg+xml',
  '.ico': 'image/x-icon',
  '.txt': 'text/plain; charset=utf-8',
  '.dat': 'application/octet-stream',
  '.xml': 'application/xml',
};

const server = http.createServer((req, res) => {
  try {
    const url = new URL(req.url, `http://${req.headers.host}`);
    let rel = decodeURIComponent(url.pathname);
    if (!rel.startsWith(prefix)) {
      res.writeHead(404); res.end('not under prefix'); return;
    }
    rel = rel.slice(prefix.length);
    if (rel === '' || rel.endsWith('/')) rel += 'index.html';
    const file = path.join(wwwroot, rel);
    if (!file.startsWith(wwwroot) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) {
      res.writeHead(404); res.end('not found'); return;
    }
    const ext = path.extname(file).toLowerCase();
    res.writeHead(200, { 'content-type': mime[ext] ?? 'application/octet-stream', 'cache-control': 'no-cache' });
    fs.createReadStream(file).pipe(res);
  } catch (error) {
    res.writeHead(500); res.end(String(error));
  }
});
await new Promise((resolve) => server.listen(0, '127.0.0.1', resolve));
const port = server.address().port;

const chromeCandidates = [
  process.env.CHROME_PATH,
  '/usr/bin/google-chrome',
  '/usr/bin/google-chrome-stable',
  '/opt/google/chrome/google-chrome',
  '/usr/bin/chromium',
  '/usr/bin/chromium-browser',
  '/snap/bin/chromium',
  'C:/Program Files/Google/Chrome/Application/chrome.exe',
  'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
].filter(Boolean);
const executablePath = chromeCandidates.find((p) => fs.existsSync(p));
if (!executablePath) {
  console.error('No Chrome/Chromium executable found. Tried:', chromeCandidates.join(', '));
  server.close();
  process.exit(1);
}

let exitCode = 0;
const errors = [];
const browser = await chromium.launch({
  executablePath,
  headless: true,
  args: ['--no-sandbox', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--disable-gpu-sandbox'],
});
try {
  const context = await browser.newContext({ viewport: { width: 1280, height: 820 }, deviceScaleFactor: 1 });
  const page = await context.newPage();
  page.on('console', (m) => { if (m.type() === 'error') errors.push('console: ' + m.text()); });
  page.on('pageerror', (e) => errors.push('pageerror: ' + (e.stack || e.message)));
  page.on('requestfailed', (r) => errors.push('requestfailed: ' + r.url()));
  page.on('response', (r) => { if (r.status() >= 400) errors.push(`http ${r.status()}: ${r.url()}`); });

  await page.goto(`http://127.0.0.1:${port}${prefix}?renderer=software`, { waitUntil: 'domcontentloaded', timeout: 60000 });
  await page.waitForFunction(() => !document.getElementById('boot'), null, { timeout: 120000 });
  await page.waitForTimeout(600);

  const labels = async () => page.evaluate(() =>
    Array.from(document.querySelectorAll('[aria-label]')).map((e) => e.getAttribute('aria-label')).filter(Boolean));

  const openBtn = page.locator('[role=button][aria-label="打开文件夹"]').last();
  const box = await openBtn.boundingBox();
  if (!box) throw new Error('Open-folder button not found');
  const chooserPromise = page.waitForEvent('filechooser', { timeout: 15000 });
  await page.mouse.click(box.x + box.width / 2, box.y + box.height / 2);
  const chooser = await chooserPromise;
  await chooser.setFiles(album);

  // Selecting a folder now opens the first image in the viewer automatically; return to the grid to check the folder contents.
  const viewerDeadline = Date.now() + 20000;
  let viewerOpened = false;
  while (Date.now() < viewerDeadline) {
    const text = (await labels()).join('\n');
    if (text.includes('返回图库')) {
      viewerOpened = true;
      break;
    }
    await page.waitForTimeout(400);
  }
  if (!viewerOpened) {
    console.error('Folder picker did not auto-open the viewer. Visible labels:\n' + (await labels()).join('\n'));
    exitCode = 1;
  } else {
    const back = page.locator('[role=button][aria-label="返回图库"]').first();
    const backBox = await back.boundingBox();
    if (!backBox) throw new Error('Back to library button not found');
    await page.mouse.click(backBox.x + backBox.width / 2, backBox.y + backBox.height / 2);
  }

  const deadline = Date.now() + 20000;
  let loaded = false;
  while (Date.now() < deadline) {
    const text = (await labels()).join('\n');
    if (text.includes('album') && text.includes('library.png') && text.includes('viewer.png')) {
      loaded = true;
      break;
    }
    await page.waitForTimeout(400);
  }
  if (!loaded) {
    console.error('Folder contents did not appear. Visible labels:\n' + (await labels()).join('\n'));
    exitCode = 1;
  }

  // Drop an image through a real HTML5 DataTransfer (synthetic events report effectAllowed = 'none').
  if (exitCode === 0) {
    const dropResult = await page.evaluate(() => {
      const c = document.createElement('canvas');
      c.width = 48; c.height = 36;
      const ctx = c.getContext('2d');
      ctx.fillStyle = '#0ea5e9'; ctx.fillRect(0, 0, 48, 36);
      const bin = atob(c.toDataURL('image/png').split(',')[1]);
      const bytes = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      const file = new File([bytes], 'dropped-smoke.png', { type: 'image/png', lastModified: Date.now() });
      const dt = new DataTransfer();
      dt.items.add(file);
      const canvas = document.getElementById('app');
      const r = canvas.getBoundingClientRect();
      const init = { bubbles: true, cancelable: true, clientX: r.left + 400, clientY: r.top + 300, dataTransfer: dt };
      const enter = new DragEvent('dragenter', init); canvas.dispatchEvent(enter);
      const over = new DragEvent('dragover', init); canvas.dispatchEvent(over);
      const drop = new DragEvent('drop', init); canvas.dispatchEvent(drop);
      return { prevented: [enter.defaultPrevented, over.defaultPrevented, drop.defaultPrevented] };
    });
    if (dropResult.prevented.some((value) => !value)) {
      console.error('Drag-and-drop default was not prevented:', JSON.stringify(dropResult));
      exitCode = 1;
    }
    let dropped = false;
    const dropDeadline = Date.now() + 20000;
    while (Date.now() < dropDeadline) {
      const text = (await labels()).join('\n');
      if (text.includes('dropped-smoke.png') && text.includes('返回图库')) {
        dropped = true;
        break;
      }
      await page.waitForTimeout(400);
    }
    if (!dropped) {
      console.error('Dropped file did not open in viewer. Visible labels:\n' + (await labels()).join('\n'));
      exitCode = 1;
    }
  }

  if (errors.length > 0) {
    console.error('Browser errors:\n' + errors.slice(0, 20).join('\n'));
    exitCode = 1;
  }
  if (exitCode === 0) console.log('Browser smoke test passed (folder upload + image library + drag-and-drop).');
} catch (error) {
  console.error(error);
  exitCode = 1;
} finally {
  await browser.close();
  server.close();
  try { fs.rmSync(album, { recursive: true, force: true }); } catch { }
}
process.exit(exitCode);
