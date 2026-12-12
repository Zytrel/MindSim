// Builds web/MindSim.html: ONE self-contained file (style, scripts and Three.js inlined) that opens by double-click.
// Usage: node bundle.mjs   (needs esbuild: npm i esbuild)
import { build } from 'esbuild';
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
const dir = dirname(fileURLToPath(import.meta.url));
const js = (await build({ entryPoints: [join(dir, 'js/main.js')], bundle: true, minify: true, format: 'iife', write: false, target: 'es2020' })).outputFiles[0].text;
let html = readFileSync(join(dir, 'index.html'), 'utf8');
const css = readFileSync(join(dir, 'style.css'), 'utf8');
html = html.replace('<link rel="stylesheet" href="style.css">', () => `<style>\n${css}\n</style>`)
  .replace('<script type="module" src="js/main.js"></script>', () => `<script>\n${js.replace(/<\/script/gi, '<\\/script')}\n</script>`);
writeFileSync(join(dir, 'MindSim.html'), html);
console.log('MindSim.html', (html.length / 1024).toFixed(0), 'KB');
