// Renders an SVG at 2x with the system Playwright: node render_map.js <in.svg> <out.png or out.jpg> (JPEG at quality 90).
const { chromium } = require('playwright');
(async () => {
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: 1600, height: 1100 }, deviceScaleFactor: 2 });
  await p.goto('file://' + process.argv[2]);
  const jpeg = process.argv[3].endsWith('.jpg');
  await p.screenshot(jpeg ? { path: process.argv[3], type: 'jpeg', quality: 90 } : { path: process.argv[3] });
  await b.close();
})();
