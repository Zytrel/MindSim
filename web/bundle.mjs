// Builds web/MindSim.html: ONE self-contained file (style, scripts and Three.js inlined) that opens by double-click.
// Usage: node bundle.mjs   (needs esbuild: npm i esbuild)
import { build } from 'esbuild';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
const dir = dirname(fileURLToPath(import.meta.url));
const pack = async (entry) => (await build({ entryPoints: [join(dir, entry)], bundle: true, minify: true, format: 'iife', write: false, target: 'es2020', logLevel: 'error' })).outputFiles[0].text;
const js = await pack('js/main.js');
// The worker that computes the sounds travels along as text (see audio.js).
const worker = await pack('js/synthworker.js');
let html = readFileSync(join(dir, 'index.html'), 'utf8');
const css = readFileSync(join(dir, 'style.css'), 'utf8');
const atmosphere = readFileSync(join(dir, 'atmosphere.glsl'), 'utf8');
const chapters = readFileSync(join(dir, 'chapters.json'), 'utf8');
// The script of the moving background travels along as text (see universeview.js).
const wallpaper = readFileSync(join(dir, 'wallpaper.js'), 'utf8');
html = html.replace('<link rel="stylesheet" href="style.css">', () => `<style>\n${css}\n</style>`)
  .replace('<script type="module" src="js/main.js"></script>', () =>
    `<script type="text/x-glsl" id="atmosphere">\n${atmosphere}\n</script>\n` +
    `<script type="application/json" id="chapters">${chapters.replace(/</g, '\\u003c')}</script>\n` +
    `<script type="text/plain" id="wallpaper">\n${wallpaper.replace(/<\/script/gi, '<\\/script')}\n</script>\n` +
    `<script type="text/js-worker" id="synth-worker">\n${worker.replace(/<\/script/gi, '<\\/script')}\n</script>\n` +
    `<script>\n${js.replace(/<\/script/gi, '<\\/script')}\n</script>`);
// Icons travel along as data URLs.
html = html.replace(/href="(icons\/[^"]+\.png)"/g, (_, file) =>
  `href="data:image/png;base64,${readFileSync(join(dir, file)).toString('base64')}"`);
writeFileSync(join(dir, 'MindSim.html'), html);
console.log('MindSim.html', (html.length / 1024).toFixed(0), 'KB');
