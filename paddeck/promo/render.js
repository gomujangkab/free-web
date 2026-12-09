// Renders promo/storyboard.html to video frame by frame, so the result does not depend on machine speed.
//   node render.js <out.mp4> <width> <height> [en]
// Needs Playwright (Chromium) and ffmpeg on the PATH.
const { chromium } = require('playwright');
const { execFileSync } = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');

const [out, width, height] = [process.argv[2] || 'promo.mp4', Number(process.argv[3]) || 1080, Number(process.argv[4]) || 1920];
const FPS = 30, SECONDS = 23;

(async () => {
  const frames = fs.mkdtempSync(path.join(os.tmpdir(), 'paddeck-promo-'));
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width, height } });
  await page.goto('file://' + path.join(__dirname, 'storyboard.html') + (process.argv[5] === 'en' ? '?lang=en' : ''));
  await page.evaluate(() => document.fonts.ready);
  await page.waitForLoadState('networkidle');
  for (let f = 0; f < FPS * SECONDS; f++) {
    await page.evaluate((t) => document.getAnimations().forEach((a) => { a.pause(); a.currentTime = t; }), f * 1000 / FPS);
    await page.screenshot({ path: path.join(frames, String(f).padStart(4, '0') + '.jpg'), quality: 92 });
  }
  await browser.close();
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-framerate', String(FPS), '-i', path.join(frames, '%04d.jpg'),
    '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '20', '-movflags', '+faststart', out]);
  fs.rmSync(frames, { recursive: true });
  console.log('wrote', out);
})();
