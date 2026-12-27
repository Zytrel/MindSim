// Makes web/js/helppictures.js from Gui/HelpPictures.cs, so that the pictures of the help are drawn once and are the
// same in both versions. Usage: node tools/helppictures.mjs   (with "check": only says whether the file is up to date)
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const source = readFileSync(join(root, 'Gui/HelpPictures.cs'), 'utf8').replace(/\r\n/g, '\n');
const body = source.split('// ---- shared from here ----\n')[1].replace(/\}\s*$/, '');
const types = 'float|int|string|bool|Color';

const code = body.split('\n').map((line) => {
  // Text in quotation marks and comments stay as they are.
  const parts = line.replace(/^ {4}/, '  ').split(/("(?:[^"\\]|\\.)*"|\/\/.*$)/);
  return parts.map((p, k) => k % 2 ? p.replace(/^\/\/\/ <summary>(.*)<\/summary>$/, '/** $1 */').replace(/^\/\/\/ <summary>/, '// ') : p
    .replace(new RegExp(`^(\\s*)(?:void|${types}) (\\w+)\\(([^()]*)\\)(\\s*\\{.*)?$`), (_, space, name, list, rest) =>
      `${space}function ${name}(${list.replace(new RegExp(`\\b(?:${types}) `, 'g'), '')})${rest ?? ''}`)
    .replace(new RegExp(`\\b(?:${types}) (?=\\w+ = )`, 'g'), 'let ')
    .replace(/\(int\)/g, '')
    .replace(/(\d|\.\d+)f\b/g, '$1')
    .replace(/ == /g, ' === ').replace(/ != /g, ' !== ')).join('');
}).join('\n');

const names = [...source.matchAll(/case "(\w+)"/g)].map((m) => m[1]);
const chapters = JSON.parse(readFileSync(join(root, 'web/help.json'), 'utf8')).chapters;
const cards = chapters.flatMap((c) => c.cards.map((k) => k.id));
for (const id of cards) if (!names.includes(id)) throw new Error(`no picture for the card "${id}"`);
for (const id of names) if (!cards.includes(id)) throw new Error(`no card for the picture "${id}"`);

const out = `// The small moving pictures of the help. MADE from Gui/HelpPictures.cs by "node tools/helppictures.mjs": change it there.
const { sin: Sin, cos: Cos, floor: Floor, sqrt: Sqrt, exp: Exp, pow: Pow, abs: Abs, min: Min, max: Max } = Math;

/** The pictures, drawn with the given tools (see helpview.js). Returns the function that draws one by its name. */
export function pictures({ D, G, R, A, L, V, Q, O, Oval, W, Touch, X, Whole, H, Mix, N, Strokes, Corners, At, colours }) {
  const { Ivory, Gray, White, Aqua, Blue, Gold, Good, Bad, Neutral, Warm, Core1, Violet, Lilac, Wave, Wing, Night0, NightBlue, Morning, Dreamy, Paper, Slate, Blue0, Panel0, Edge0, Button0, Button1 } = colours;
${code.trimEnd()}

  return Picture;
}
`;
const file = join(root, 'web/js/helppictures.js');
if (process.argv[2] === 'check') {
  const same = readFileSync(file, 'utf8').replace(/\r\n/g, '\n') === out;
  console.log(same ? 'helppictures.js is up to date' : 'helppictures.js is OLD: run node tools/helppictures.mjs');
  process.exit(same ? 0 : 1);
}
writeFileSync(file, out);
console.log(`helppictures.js: ${names.length} pictures`);
