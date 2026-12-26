import { readFileSync, appendFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { spawn } from 'node:child_process';

const PTMP = 'D:/Stronghold-Protocol/tmp/ptemp';
mkdirSync(PTMP, { recursive: true });

const APP = 'D:/Stronghold-Protocol/上游/v0.4.2';
const chess = JSON.parse(readFileSync(APP + '/data/versions/stardust-1/chess.json', 'utf8'));
const ids = new Set();
for (const k in chess) {
  const c = chess[k];
  if (c && c.charId && (k.endsWith('_a') || k.endsWith('_b'))) ids.add(c.charId);
}
const only = [];
for (const cid of ids) only.push('--only', 'skins/' + cid);
const py = APP + '/tools/local-extract/extract.py';
const game = process.env.SP_AB_ROOT || 'D:/Hypergryph/Hypergryph Launcher/games/Arknights/Arknights_Data/StreamingAssets/AB/Windows';
const out = 'D:/Stronghold-Protocol/工作区/解包/stardust-outfits';
const table = 'D:/Stronghold-Protocol/工作区/解包/gamedata/skin_table.json';
const log = out + '/extract-outfits.log';
writeFileSync(log, '');
const args = [py, '--game', game, '--out', out, '--skin-table', table, '--plugin-root', APP, ...only];
const p = spawn('python', args, { stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, TEMP: PTMP, TMP: PTMP, PYTHONUNBUFFERED: '1', PYTHONIOENCODING: 'utf-8' } });
p.stdout.on('data', (d) => appendFileSync(log, d));
p.stderr.on('data', (d) => appendFileSync(log, d));
p.on('close', (code) => { appendFileSync(log, '\nEXIT ' + code + '\n'); process.exit(code || 0); });
