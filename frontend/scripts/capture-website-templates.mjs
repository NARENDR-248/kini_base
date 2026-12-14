// Regenerates the website-template thumbnails used on /register-institute ("Choose Your Default Landing Page").
// Run with the frontend dev server up:  node scripts/capture-website-templates.mjs [baseUrl] [reviewDir]
// Writes public/website-templates/<id>.webp (640x400). With reviewDir, also saves full-page JPEGs there.
import { mkdirSync } from 'node:fs';
import { Browser, sleep } from '../.claude/skills/design-taste-frontend/scripts/lib/cdp.mjs';

const base = process.argv[2] || 'http://localhost:5173';
const review = process.argv[3];
const ids = ['modern-academy', 'professional-institute', 'tech-academy', 'premium-education'];
const out = new URL('../public/website-templates/', import.meta.url);
mkdirSync(out, { recursive: true });
if (review) mkdirSync(review, { recursive: true });

const browser = await Browser.launch();
try {
  for (const id of ids) {
    const page = await browser.newPage({ width: 1280, height: 800 });
    await page.goto(`${base}/website-templates/${id}/preview`, { settleMs: 2500 });
    // Hide the preview bar and anything fixed on screen (e.g. the app's assistant button) so only the template shows.
    await page.eval(`(() => {
      const bar = document.querySelector('[role="note"]'); if (bar) bar.style.display = 'none';
      for (const el of document.querySelectorAll('body *')) if (getComputedStyle(el).position === 'fixed') el.style.display = 'none';
      window.scrollTo(0, 0); return true; })()`);
    await sleep(600);
    const thumb = new URL(`${id}.webp`, out).pathname.replace(/^\/([A-Za-z]:)/, '$1');
    await page.screenshot({ path: thumb, format: 'webp', quality: 80, clip: { x: 0, y: 0, width: 1280, height: 800, scale: 0.5 } });
    if (review) await page.screenshot({ path: `${review}/${id}-full.jpg`, quality: 70, fullPage: true });
    await page.close();
    console.log('captured', id);
  }
} finally {
  await browser.close();
}
