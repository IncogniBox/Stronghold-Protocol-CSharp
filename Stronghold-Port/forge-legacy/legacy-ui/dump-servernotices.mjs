// tools/dump-servernotices.mjs
//
// server/notices.js 的对拍：公告生成（从 CHANGELOG 文本）、包声明判据、合并体。
// 这个模块可以直接 import（只依赖 node:fs/path），所以判据用的是**真函数**；
// 夹具写进系统临时目录，但 spec 里只记**虚拟路径**（`/fixture/...`），输出里也不含真实路径 —— 提交的 dump 因此稳定。
// 用法：node tools/dump-servernotices.mjs
import { writeFileSync, mkdirSync, rmSync } from 'node:fs';
import { resolve, join } from 'node:path';
import { tmpdir } from 'node:os';
import { engineAnnouncements, noticesIssues, workshopNotices } from '../reference/app/server/notices.js';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity', 'servernotices.dump.json');
const VROOT = '/fixture';
const REAL = join(tmpdir(), 'sp-servernotices-fixture');

rmSync(REAL, { recursive: true, force: true });
mkdirSync(REAL, { recursive: true });

const FILES = {};
const writeFixture = (rel, text) => {
  const real = join(REAL, ...rel.split('/'));
  mkdirSync(join(real, '..'), { recursive: true });
  writeFileSync(real, text);
  FILES[VROOT + '/' + rel] = text;
};

// ---- 引擎公告 -------------------------------------------------------------------------------------------------------

const CHANGELOGS = [
  { name: 'empty', text: '' },
  {
    name: 'simple',
    text: [
      '## 0.16.0 — 2026-10-12',
      '这一版是摘要。',
      '### 新东西',
      '- 第一条',
      '- 第二条',
      '## 0.15.0 — 2026-10-01',
      '上一版的摘要。',
    ].join('\n'),
  },
  { name: 'suffix', text: '# 标题\n\n## 0.16.0-0.2.4 — 2026-10-12\n摘要一行。\n' },
  { name: 'no-sections', text: '## 0.15.3 — 2026-09-30\n摘要。\n* 条目一\n* 条目二\n' },
  { name: 'body-under-section', text: '## 0.16.1 — 2026-10-13\n### 小节\n这一段是小节下的正文。\n- 条目\n' },
  { name: 'continuation', text: '## 0.16.2 — 2026-10-14\n摘要。\n### 小节\n- 第一半\n  第二半继续\n- 另一条\n' },
  { name: 'top-title-ends', text: '## 0.16.3 — 2026-10-15\n摘要。\n# 附录\n- 不该是条目\n' },
  { name: 'no-summary', text: '## 0.16.4 — 2026-10-16\n### 只有小节\n- 条目\n' },
  { name: 'long-summary', text: `## 0.16.5 — 2026-10-17\n${'字'.repeat(700)}\n` },
  {
    name: 'overflow-limit',
    text: ['## 0.10.0 — 2026-01-01', 'a', '## 0.9.0 — 2026-01-01', 'b', '## 0.8.0 — 2026-01-01', 'c'].join('\n'),
  },
];

const engineOut = CHANGELOGS.map((c) => {
  const rel = 'changelog-' + c.name + '.md';
  writeFixture(rel, c.text);
  const opts = { changelogPath: join(REAL, rel) };
  if (c.name === 'overflow-limit') opts.limit = 2;
  return engineAnnouncements(opts);
});

// ---- 包声明判据 -----------------------------------------------------------------------------------------------------

writeFixture('pack-ok/ann.json', '{"version":"1.0.0"}');
writeFixture('pack-ok/cred.json', '[]');
writeFixture('pack-bad/broken.json', '{ nope');

const ISSUE_CASES = [
  { name: 'no-decl', pack: {}, dir: VROOT + '/pack-ok' },
  { name: 'no-dir', pack: { notices: { announcement: 'ann.json' } }, dir: '' },
  { name: 'outside', pack: { notices: { announcement: '../x.json' } }, dir: VROOT + '/pack-ok' },
  { name: 'missing', pack: { notices: { announcement: 'nope.json' } }, dir: VROOT + '/pack-ok' },
  { name: 'ok-both', pack: { notices: { announcement: 'ann.json', credits: 'cred.json' } }, dir: VROOT + '/pack-ok' },
  { name: 'non-string', pack: { notices: { announcement: 5 } }, dir: VROOT + '/pack-ok' },
];

const issueOut = ISSUE_CASES.map((c) => {
  const realDir = c.dir ? join(REAL, ...c.dir.slice(VROOT.length + 1).split('/')) : '';
  return noticesIssues(c.pack, realDir);
});

// ---- 合并体 ---------------------------------------------------------------------------------------------------------

const ANN = (over = {}) => JSON.stringify({ version: '1.0.0', date: '2026-01-01', summary: '摘要', sections: [], ...over });

writeFixture('w0/a/ann.json', ANN());
writeFixture('w0/a/cred.json', JSON.stringify([{ name: '作者', note: '画图', url: 'https://example.com/a' }]));
writeFixture('w1/a/ann.json', '[]');
writeFixture('w2/a/ann.json', ANN({ version: '' }));
writeFixture('w3/a/ann.json', ANN({ sections: [{ name: '小节', items: ['一', '', 5] }] }));
writeFixture('w3/a/cred.json', JSON.stringify([{ name: '' }, { name: 'ok' }, { name: 'http', url: 'http://x' }]));
writeFixture('w4/a/ann.json', ANN({ summary: '包公告' }));
writeFixture('w4/a/cred.json', JSON.stringify([{ name: 'Stronghold-Protocol-Forge', note: 'dup', url: 'https://github.com/XiaMo233M/Stronghold-Protocol-Forge' }]));
writeFixture('w5/a/cred.json', '{}');
writeFixture('w6/a/ann.json', ANN());
writeFixture('w6/b/ann.json', ANN({ summary: '第二个包' }));

const eightReleases = Array.from({ length: 8 }, (_, i) => `## 0.${20 - i}.0 — 2026-01-0${(i % 9) + 1}\n摘要 ${i}\n`).join('\n');
writeFixture('changelog-eight.md', eightReleases);
writeFixture('changelog-simple.md', CHANGELOGS.find((x) => x.name === 'simple').text);

const WORKSHOP_CASES = [
  { name: 'no-packs', packs: [] },
  { name: 'one-ok', packs: [{ id: 'a', dir: VROOT + '/w0/a', notices: { announcement: 'ann.json', credits: 'cred.json' } }] },
  { name: 'ann-array', packs: [{ id: 'a', dir: VROOT + '/w1/a', notices: { announcement: 'ann.json' } }] },
  { name: 'ann-missing-version', packs: [{ id: 'a', dir: VROOT + '/w2/a', notices: { announcement: 'ann.json' } }] },
  { name: 'sections-and-credits', packs: [{ id: 'a', dir: VROOT + '/w3/a', notices: { announcement: 'ann.json', credits: 'cred.json' } }] },
  { name: 'credits-dedupe', packs: [{ id: 'a', dir: VROOT + '/w4/a', notices: { credits: 'cred.json' } }] },
  { name: 'credits-not-array', packs: [{ id: 'a', dir: VROOT + '/w5/a', notices: { credits: 'cred.json' } }] },
  { name: 'two-packs', packs: [{ id: 'b', dir: VROOT + '/w6/b', notices: { announcement: 'ann.json' } }, { id: 'a', dir: VROOT + '/w6/a', notices: { announcement: 'ann.json' } }] },
  { name: 'overflow', packs: [{ id: 'a', dir: VROOT + '/w4/a', notices: { announcement: 'ann.json' } }], changelog: 'changelog-eight.md' },
];

const workshopOut = WORKSHOP_CASES.map((c) => {
  const loaded = {
    packs: c.packs.map((p) => ({ ...p, dir: join(REAL, ...p.dir.slice(VROOT.length + 1).split('/')) })),
  };
  const changelog = c.changelog || 'changelog-simple.md';
  return workshopNotices(loaded, { changelogPath: join(REAL, changelog) });
});

// ---- 输出 ---------------------------------------------------------------------------------------------------------

const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') {
    const buf = new ArrayBuffer(8), f = new Float64Array(buf), u = new BigUint64Array(buf);
    f[0] = v;
    return '0x' + u[0].toString(16).padStart(16, '0');
  }
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};

writeFileSync(OUT, JSON.stringify({
  checks: [
    { name: 'servernoticesengine', spec: { cases: CHANGELOGS }, out: canon(engineOut) },
    { name: 'servernoticesissues', spec: { cases: ISSUE_CASES, files: FILES }, out: canon(issueOut) },
    { name: 'servernoticesworkshop', spec: { cases: WORKSHOP_CASES, files: FILES }, out: canon(workshopOut) },
  ],
}, null, 1));
console.log('wrote', OUT);
