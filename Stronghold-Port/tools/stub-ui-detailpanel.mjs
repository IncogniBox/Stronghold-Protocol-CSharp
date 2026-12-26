// tools/stub-ui-detailpanel.mjs
//
// dump-ui-detailpanel.mjs 的替身模块：ui/detailPanel.js / ui/loadoutStats.js 顶层依赖的 Preact 组件、
// 设置、音频、数据存储等。只提供**导入名**，纯逻辑函数本身仍从原文件导入（不改 reference 树）。
export const useEffect = () => {};
export const useTicker = () => {};
export const useSettings = () => ({});
export const useRef = (v) => ({ current: v ?? null });
export const useState = (v) => [v, () => {}];
export const useStore = (sel) => (typeof sel === 'function' ? sel({}) : {});
export const createStore = (init) => ({ get: () => init, set: () => {}, subscribe: () => () => {} });
export const loadPref = (_k, d) => (stubData.prefs && _k in stubData.prefs ? stubData.prefs[_k] : d);
export const savePref = (k, v) => { if (stubData.prefs) stubData.prefs[k] = v; };
export const html = (strings, ...vals) => ({ strings, vals });
export const Icon = () => null;
export const TierChip = () => null;
export const MicroLabel = () => null;
export const Button = () => null;
export const Modal = () => null;
export const confirmDialog = () => null;
export const Img = () => null;
export const Tooltip = () => null;
export const BondDisc = () => null;
export const RichText = () => null;
export const UnitThumb = () => null;
export const OperatorImage = () => null;
export const TokenAvatar = () => null;
export const BondGlyph = () => null;
export const GIcon = () => null;
export const diyToken = () => null;
export const updateSettings = () => {};
export const settingsStore = { get: () => ({}) };
export const dubsInstalled = () => false;
export const audio = {};
export const modComponent = (_id, fn) => fn;
export const unequipAllowed = () => true;
export const stubData = { tables: {}, rawTables: {}, prefs: {} };
export const data = {
  get: (k) => stubData.tables[k] ?? null,
  lookup: (t, id) => (stubData.tables[t] || {})[id] ?? null,
  lookupRaw: (t, id) => (stubData.rawTables[t] || {})[id] ?? null,
  localeName: (x) => x,
  list: () => [],
  load: async () => {},
  status: () => 'ready',
  artUrls: () => [],
  nextArtUrl: () => null,
};
export const localAsset = (group, name) => (typeof stubData.localAsset === 'function' ? stubData.localAsset(group, name) : null);
export const artUrls = () => [];
export const nextArtUrl = () => null;
export const getBoss = (id) => (stubData.tables.bosses || {})[id] ?? null;
export const useData = () => null;
export const voiceLangOverrideOf = () => null;
export const withVoiceLang = (x) => x;
export const Countdown = () => null;
export const PingPill = () => null;
export const DifficultyTag = () => null;
export const PlayerAvatar = () => null;
export const GuideButton = () => null;
export const TestMark = () => null;
export const actions = {};
export const toastError = () => {};
export const net = { send: () => {} };
export const CLIENT_ERR_TEXT = { VERSION: '客户端版本不一致（桩）' };
export const useDocClass = () => {};
export const useModalFocus = () => {};
export const reducedMotion = () => false;
export const useTimedLeave = () => false;
export const updateRotateHintPwaI18n = () => {};
export const store = { get: () => ({}), set: () => {}, subscribe: () => () => {} };
export const shallowEqual = (a, b) => a === b;
export const emptyMatch = () => ({});
export const isSpectating = () => false;
export const holdBlob = () => {};
export const blobOf = () => null;
export const spTap = () => {};
export let CONFIG = null;
export const setConfig = (v) => { CONFIG = v; };
export const getConfig = () => CONFIG;
// ---- ui/components.js / ui/gameComponents.js 的顶层依赖 ----
export const useMemo = (fn) => (typeof fn === 'function' ? fn() : fn);
export const useLayoutEffect = () => {};
export const useReducer = (_r, init) => [init, () => {}];
export const serverNow = () => 0;
export const parseRichText = () => [];
export const rtClassName = () => '';
export const formatBondEffect = () => '';
export const avatarUrlOf = () => null;
export const currentAppearanceLookup = () => null;
export const peerAvatarOf = () => null;
export const h = () => null;
export const Fragment = () => null;
const htmStub = { bind: () => () => null };
export default htmStub;
