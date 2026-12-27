// Draws the clips that AbilityPreview wrote, in a headless browser. See README.md.
//   node film.js <clips folder> <pictures folder> <heroes folder> <three folder> <clip,clip,...|all> [every n-th frame | t=seconds,seconds]
const http = require('http'), fs = require('fs'), path = require('path');
const { chromium } = require('playwright');
const [clips, out, heroes, three, which = 'all', step = '1'] = process.argv.slice(2);
const types = { '.html': 'text/html', '.js': 'text/javascript', '.json': 'application/json', '.jpg': 'image/jpeg' };

const server = http.createServer((q, r) => {
  const url = decodeURIComponent(q.url.split('?')[0]);
  const file = url === '/' ? path.join(__dirname, 'page.html') : url.startsWith('/three/') ? path.join(three, url.slice(7)) : url.startsWith('/glb/') ? path.join(heroes, url.slice(5))
    : url.startsWith('/file/') ? url.slice(5) : path.join(clips, url);
  fs.readFile(file, (e, data) => { r.writeHead(e ? 404 : 200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream' }); r.end(data); });
}).listen(0, async () => {
  const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
  const page = await browser.newPage({ viewport: { width: 960, height: 540 } });
  page.on('console', m => { if (m.type() === 'error' && !m.text().includes('favicon') && !m.text().includes('404')) console.log('page:', m.text()); });
  page.on('pageerror', e => console.log('page error:', e.message));
  await page.goto(`http://localhost:${server.address().port}/`);
  await page.waitForFunction('window.ready');
  const ids = which === 'all' ? fs.readdirSync(clips).filter(f => f.endsWith('.json')).map(f => f.slice(0, -5)) : which.split(',');
  for (const id of ids) {
    const start = Date.now(), count = await page.evaluate(u => load(u), '/' + id), lead = await page.evaluate('lead');
    const frames = step.startsWith('t=') ? step.slice(2).split(',').map(t => Math.min(count - 1, Math.round((+t + lead) * 30))) : [...Array(count).keys()].filter(i => i % +step === 0);
    fs.mkdirSync(path.join(out, id), { recursive: true });
    for (const i of frames) {
      const url = await page.evaluate(n => frame(n), i);
      fs.writeFileSync(path.join(out, id, String(i).padStart(4, '0') + '.jpg'), Buffer.from(url.slice(23), 'base64'));
    }
    console.log(id, frames.length, 'pictures', ((Date.now() - start) / 1000).toFixed(1) + ' s');
  }
  await browser.close(); server.close();
});
