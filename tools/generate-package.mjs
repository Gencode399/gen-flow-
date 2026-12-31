#!/usr/bin/env node
/* Gen Flow portal package generator (Node CLI twin of the WinUI 3 wizard).
   Usage: node tools/generate-package.mjs --name "Adım Portalı" --slug adim --maxMB 250 --theme dark --platform vercel --out ./out */
import { cp, readFile, writeFile, mkdir } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import crypto from 'node:crypto';

const root = path.dirname(fileURLToPath(import.meta.url)) + '/..';
const args = {};
for (let i = 2; i < process.argv.length; i += 2) args[process.argv[i].replace(/^--/, '')] = process.argv[i + 1];

const name = args.name || 'Gen Flow';
const slug = (args.slug || 'benim-portalim').toLowerCase();
if (!/^[a-z0-9][a-z0-9-]{2,30}$/.test(slug)) { console.error('Geçersiz slug'); process.exit(1); }
const maxMB = Math.min(10240, Math.max(1, Number(args.maxMB || 250)));
const out = path.resolve(args.out || `./dist/${slug}`);

await mkdir(out, { recursive: true });
await cp(path.join(root, 'portal'), out, { recursive: true });

const config = {
  maxBytes: maxMB * 1024 * 1024,
  theme: args.theme || 'dark',
  peerId: crypto.randomBytes(8).toString('hex'),
  owner: args.owner || slug,
  portal: slug,
  generatedAt: new Date().toISOString()
};
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
const size = maxMB >= 1024 ? `${(maxMB / 1024).toFixed(1)} GB` : `${maxMB} MB`;

const indexPath = path.join(out, 'public', 'index.html');
let html = await readFile(indexPath, 'utf8');
html = html
  .replaceAll('__GENFLOW_TITLE__', esc(name))
  .replaceAll('__GENFLOW_OWNER__', esc(config.owner))
  .replaceAll('__GENFLOW_MAXSIZE__', size)
  .replaceAll('__GENFLOW_CONFIG__', JSON.stringify(config));
await writeFile(indexPath, html);
await writeFile(path.join(out, 'genflow.json'), JSON.stringify({ app: 'Gen Flow', portal: slug, displayName: name, platform: args.platform || 'vercel', maxBytes: config.maxBytes }, null, 2));
console.log(`✓ Paket hazır: ${out}`);
if (!existsSync(path.join(out, 'public', 'icon.png'))) console.warn('Uyarı: public/icon.png eksik');
