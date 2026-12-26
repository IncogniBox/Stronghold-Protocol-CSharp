// tools/make-voicecdn-app.mjs — 生成**作者自备 CDN 语音**（`server/voiceCdn.js`）对拍用的 app。
//
// 形状层只认 `https://`，所以成功路径用**预置缓存**验证：`<state>/voice-cdn/<sha256>` 已经有那份字节时，
// 装载期不联网、直接把覆盖表指向它；`/workshop-assets/<包>/<file>` 送出缓存字节。
// 取不回来的那一条用「本机一个没人监听的端口」造 `VOICE_CDN_FETCH_FAILED`：那条台词必须从语音表里摘掉。
//
//   goodcdn  —— 缓存命中（sha 预置），台词保留；
//   cachedup —— 同一份字节（同一 sha、不同 URL、不同 file）也命中同一份缓存，台词保留；
//   badcdn   —— https://127.0.0.1:9/… 连不上 ⇒ FETCH_FAILED，台词被摘掉。
import { createHash } from 'node:crypto';
import { mkdirSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import path from 'node:path';

const appDir = process.argv[2] || 'D:\\Ark\\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\\app';
const root = process.argv[3] || path.join('artifacts');
const dir = path.join(root, 'voicecdn-app');
const AUDIO = Buffer.from('fake mp3 bytes for the voice CDN fixture\n');
const SHA = createHash('sha256').update(AUDIO).digest('hex');

const baseManifest = (id, extra) => ({
  id,
  name: 'CDN 语音 ' + id,
  version: '1.0.0',
  author: 'voiceCdn 对拍',
  gameVersion: '0.3.1',
  description: '作者自备 CDN 语音（装载期取回 / 缓存 / 失败点名）的对拍包。',
  license: 'CC0-1.0', // CDN 语音必须声明 license（VOICE_CDN_NEEDS_LICENSE）
  ...extra,
});

rmSync(dir, { recursive: true, force: true });
mkdirSync(dir, { recursive: true });
for (const d of ['public', 'server', 'shared', 'data']) symlinkSync(path.join(appDir, d), path.join(dir, d), 'junction');
mkdirSync(path.join(dir, 'workshop'), { recursive: true });

function pack(id, manifest, files = {}) {
  const packDir = path.join(dir, 'workshop', id);
  mkdirSync(packDir, { recursive: true });
  writeFileSync(path.join(packDir, 'pack.json'), JSON.stringify(manifest, null, 2) + '\n');
  for (const [rel, content] of Object.entries(files)) {
    const abs = path.join(packDir, ...rel.split('/'));
    mkdirSync(path.dirname(abs), { recursive: true });
    writeFileSync(abs, content);
  }
}

const chess = (id) => JSON.stringify({ [id]: { chessId: id, profession: 'PIONEER', rarity: 1 } }, null, 2);
const voice = (charId, file, url, sha) => ({
  voices: { [charId]: { place: [{ url, sha256: sha, file }] } },
});

pack('goodcdn', baseManifest('goodcdn', { content: ['chess'], ...voice('c_good', 'voice/a.mp3', 'https://cdn.example.invalid/a.mp3', SHA) }), {
  'chess.json': chess('g1'),
});
pack('cachedup', baseManifest('cachedup', { content: ['chess'], ...voice('c_dup', 'voice/dup.mp3', 'https://cdn.example.invalid/dup.mp3', SHA) }), {
  'chess.json': chess('g2'),
});
pack('badcdn', baseManifest('badcdn', {
  content: ['chess'],
  ...voice('c_bad', 'voice/b.mp3', 'https://127.0.0.1:9/b.mp3', 'a'.repeat(64)),
}), {
  'chess.json': chess('g3'),
});

// 预置缓存：`<app>/state/voice-cdn/<sha256>` = 那份字节（装载期命中后不联网）。
mkdirSync(path.join(dir, 'state', 'voice-cdn'), { recursive: true });
writeFileSync(path.join(dir, 'state', 'voice-cdn', SHA), AUDIO);

console.log('voicecdn-app ready:', dir, 'sha=', SHA);
