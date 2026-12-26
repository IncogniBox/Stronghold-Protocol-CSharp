// tools/dump-ui-camera.mjs
//
// public/js/ui/gameLogic/camera.js 的纯逻辑对拍（0.4：无布局参数，普通棋盘固定 GEO.NORMAL_RECT）。
// 用法：node tools/dump-ui-camera.mjs
import { writeFileSync, mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
const OUT = resolve(ROOT, 'reference/parity/uicamera.dump.json');
const C = await import('../reference/app/public/js/ui/gameLogic/camera.js');

const buf = new ArrayBuffer(8);
const f64 = new Float64Array(buf);
const u64 = new BigUint64Array(buf);
const bits = (x) => '0x' + (f64[0] = x, u64[0]).toString(16).padStart(16, '0');
const canon = (v) => {
  if (v === null || v === undefined) return 'null';
  if (typeof v === 'number') return bits(v);
  if (typeof v === 'boolean') return v ? 'true' : 'false';
  if (typeof v === 'string') return JSON.stringify(v);
  if (v instanceof Map) return canon([...v.entries()]);
  if (Array.isArray(v)) return '[' + v.map(canon).join(',') + ']';
  const keys = Object.keys(v).sort();
  return '{' + keys.map((k) => JSON.stringify(k) + ':' + canon(v[k])).join(',') + '}';
};
const camOut = (c) => (c === null ? null : { kind: c.kind, opts: { ...c.opts } });

const PL = (id, seat, extra = {}) => ({ playerId: id, seat, alive: true, ...extra });
const PUBS = {
  normal: { round: 3, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1), PL('p3', 2)] },
  bossPairs: { round: 5, bossRound: 5, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1), PL('p3', 2), PL('p4', 3)],
    bossPairs: [['p1', 'p2'], ['p3', 'p4']] },
  oldServer: { round: 5, bossRound: 5, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1), PL('p3', 2)] },
  eliminated: { round: 5, bossRound: 5, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1, { alive: false })] },
  fight: { round: 5, bossRound: 5, phase: 'FINAL_ASSAULT', players: [PL('p1', 0), PL('p2', 1)],
    fields: [{ kind: 'boss', players: ['p1', 'p2'] }, { kind: 'hidden', players: ['p1'] }] },
  hiddenRound: { round: 6, hiddenRound: 6, phase: 'ROUND_START', players: [PL('p1', 0), PL('p2', 1), PL('p3', 2)],
    bossPairs: [['p1', 'p2']] },
  multi: { round: 5, bossRound: 5, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1), PL('p3', 2), PL('p4', 3)],
    bossPairs: [['p3', 'p4'], ['p1', 'p2']] },
  pairNull: { round: 5, bossRound: 5, phase: 'PREP', players: [PL('p1', 0), PL('p2', 1)], bossPairs: null },
  band: { round: 2, phase: 'PREP', players: [PL('p1', 0, { bandId: 'b1' }), PL('p2', 1, { bandId: '' })] },
};

const CAM_CASES = [
  { pub: 'normal', my: 'p1' },
  { pub: 'normal', my: 'p2' },
  { pub: 'bossPairs', my: 'p1' },
  { pub: 'bossPairs', my: 'p2' },
  { pub: 'bossPairs', my: null },
  { pub: 'oldServer', my: 'p2' },
  { pub: 'eliminated', my: 'p2' },
  { pub: 'multi', my: 'p1' },
  { pub: 'multi', my: 'p4' },
  { pub: 'hiddenRound', my: 'p2' },
  { pub: 'pairNull', my: 'p1' },
];
const PUB_OF = (name) => PUBS[name];
const CAM_OUT = CAM_CASES.map((c) => camOut(C.prepCamera(PUB_OF(c.pub), c.my)));

const TEAM_CASES = [
  ['fight', 'p1'], ['fight', 'p2'], ['hiddenRound', 'p2'], ['bossPairs', 'p2'], ['normal', 'p1'],
  ['eliminated', 'p2'], ['bossPairs', 'zz'],
];
const TEAM_OUT = TEAM_CASES.map(([p, m]) => [...C.teamFrameIds(PUB_OF(p), m)].sort());

const FOR_CASES = [
  { pub: 'normal', my: 'p1', folded: false },
  { pub: 'normal', my: 'p1', folded: true },
  { pub: 'bossPairs', my: 'p2', folded: true },
];
const FOR_OUT = FOR_CASES.map((c) => camOut(C.prepCameraFor(PUB_OF(c.pub), c.my, c.folded)));

const FOLD_CASES = [
  { pub: 'normal', my: 'p1', ownPrep: true, folded: true },
  { pub: 'normal', my: 'p1', ownPrep: true, folded: false, current: { kind: 'prep', opts: { shop: true } } },
  { pub: 'normal', my: 'p1', ownPrep: true, folded: true, current: { kind: 'prep', opts: { shop: true } } },
  { pub: 'normal', my: 'p1', ownPrep: true, folded: true, current: { kind: 'prep' } },
  { pub: 'normal', my: 'p1', ownPrep: false, folded: true },
  { pub: 'normal', my: 'p1', ownPrep: true, folded: true, pen: true },
  { pub: 'normal', my: 'p1', ownPrep: true, folded: true, busy: true },
];
const FOLD_OUT = FOLD_CASES.map((c) => camOut(C.foldCamera(c)));

const DEPLOY_FOLD_CASES = [
  [null], [{}], [{ ownPrep: true }], [{ ownPrep: true, editable: true, drag: true }],
  [{ ownPrep: true, editable: true, facing: true }], [{ ownPrep: true, editable: true, pen: true, drag: true }],
  [{ ownPrep: true, editable: true, drag: true, enabled: false }],
];
const DEPLOY_FOLD_OUT = DEPLOY_FOLD_CASES.map(([o]) => C.deployFoldsShop(o));

const ZOOM_STEPS = [[true, true], [true, false], [false, true], [false, false]];
const ZOOM_STEP_OUT = ZOOM_STEPS.map(([z, f]) => C.deployZoomStep(z, f));
const ZOOM_REMEMBER_CASES = [
  [{ zoomed: true }, { next: null, pen: true }],
  [{ release: true }, { next: null, pen: true }],
  [{ release: true }, { next: null, pen: false }],
  [{ release: true }, { next: { kind: 'prep' }, pen: true }],
  [{ release: true }, null],
  [null, null],
];
const ZOOM_REMEMBER_OUT = ZOOM_REMEMBER_CASES.map(([s, f]) => C.deployZoomRemember(s, f));

const PD_CASES = [
  { pub: 'normal', my: 'p1', deployFold: true, folded: false, ownPrep: true },
  { pub: 'normal', my: 'p1', deployFold: true, folded: false, ownPrep: true, partial: true },
  { pub: 'normal', my: 'p1', deployFold: true, folded: true, ownPrep: true, current: { kind: 'prep', opts: { shop: false } } },
  { pub: 'normal', my: 'p1', deployFold: true, folded: false, ownPrep: true, partial: true, current: { kind: 'prep', opts: { shop: 'partial' } } },
  { pub: 'normal', my: 'p1', deployFold: false, folded: true, ownPrep: true },
  { pub: 'normal', my: 'p1', deployFold: false, folded: true, ownPrep: true, busy: true },
  { pub: 'normal', my: 'p1', deployFold: false, folded: true, ownPrep: true, busy: true, releaseDeploy: true },
  null,
];
const PD_OUT = PD_CASES.map((c) => camOut(C.prepDeployCamera(c)));

const FIELD_CASES = [
  ['normal', 'p1'], ['bossPairs', 'p1'], ['bossPairs', 'p2'], ['multi', 'p3'], ['hiddenRound', 'p1'],
];
const FIELD_OUT = FIELD_CASES.map(([p, m]) => C.deployFieldOf(PUB_OF(p), m));

const TILE_CASES = [
  ['normal', 9, 2], ['bossL', 9, 2], ['bossR', 9, 2], ['bossR', 12, 10], ['bossL', 3, 20],
];
const TILE_OUT = TILE_CASES.map(([f, r, c]) => C.fieldTile(f, r, c));
const BOARD_TILE_OUT = TILE_CASES.map(([f, r, c]) => C.boardTileOf(f, r, c));

const BAND_CASES = [['band', 'p1'], ['band', 'p2'], ['band', 'zz'], ['normal', 'p1']];
const BAND_OUT = BAND_CASES.map(([p, m]) => C.ownerBandId(PUB_OF(p), m));

const outs = {
  cameras: CAM_OUT,
  team: TEAM_OUT,
  forCameras: FOR_OUT,
  foldCameras: FOLD_OUT,
  deployFolds: DEPLOY_FOLD_OUT,
  zoomSteps: ZOOM_STEP_OUT.map((s) => ({ release: s.release, zoomed: s.zoomed })),
  zoomRemember: ZOOM_REMEMBER_OUT,
  prepDeploy: PD_OUT,
  fields: FIELD_OUT,
  tiles: TILE_OUT,
  boardTiles: BOARD_TILE_OUT,
  bands: BAND_OUT,
};

const checks = [{
  name: 'uicamera', out: canon(outs),
  spec: {
    pubs: PUBS, camCases: CAM_CASES, teamCases: TEAM_CASES, forCases: FOR_CASES, foldCases: FOLD_CASES,
    deployFoldCases: DEPLOY_FOLD_CASES, zoomSteps: ZOOM_STEPS, zoomRemember: ZOOM_REMEMBER_CASES,
    pdCases: PD_CASES, fieldCases: FIELD_CASES, tileCases: TILE_CASES,
    bandCases: BAND_CASES,
  },
}];
mkdirSync(resolve(ROOT, 'reference/parity'), { recursive: true });
writeFileSync(OUT, JSON.stringify({ checks }, null, 1));
console.log('wrote', OUT, 'outlen', canon(outs).length);
