// account.js — 0.4.2 账号中心客户端逻辑。
//
// 与游戏 WebSocket 协议解耦：账号操作走同源的 HTTP `/api/account/*`（注册 / 登录 / 资料 / 改密 / 云存档 / 战绩）。
// 登录成功后把账号会话令牌交给现有 identity（`sp.token` / `sp.tokens`）与 net 的 `hello.token` 流程；服务端按
// 令牌识别账号并给出稳定 playerId，代号取账号资料。未登录时保持原有的匿名代号游玩方式。
//
// 云存档：settings / loadout / ownership / skins / room.card / stats 与版本化的 diy*，经 store.js 的 savePref 钩子
// 去抖上传；登录时云端有存档则以云端为准写回本机并刷新页面，云端为空则把本机存档上传。

import { createStore, useStore, store, onPrefSaved } from './store.js';
import { identity, net } from './net.js';

export const accountStore = createStore({
  /** 是否已向服务端查询过登录态（/api/account/me） */
  known: false,
  /** 已登录账号视图：{ id, username, name, avatar, createdAt, updatedAt, prefsAt, records, playerId } */
  info: null,
  /** 服务端对局战绩（最新在前）；null = 尚未加载 */
  records: null,
  recordsError: null,
  /** 云存档状态：idle | syncing | synced | error */
  cloud: { status: 'idle', at: 0 },
  /** 账号中心弹窗是否打开（由根部的 <AccountHost /> 渲染，保证层级在最上层） */
  panelOpen: false,
});

/** Preact hook：整个账号状态（变化时重渲染）。 */
export const useAccount = () => useStore((s) => s, Object.is, accountStore);

const ERROR_TEXT = {
  AUTH_REQUIRED: '请先登录账号',
  BAD_CREDENTIALS: '账号名或密码不正确',
  NAME_TAKEN: '该用户名已被占用',
  WEAK_PASSWORD: '密码至少 8 位，且不能含控制字符',
  BAD_USERNAME: '用户名需为 3–24 位字母、数字、下划线或连字符',
  BAD_AVATAR: '头像需为不超过 96 KB 的 PNG / JPEG / WebP 图片',
  PREFS_TOO_LARGE: '云存档数据超出大小限制',
  RATE: '操作过于频繁，请稍后再试',
  NETWORK: '网络不可用，请检查连接后重试',
  BAD_MSG: '请求格式不正确',
  FORBIDDEN: '你没有该操作的权限',
  NOT_FOUND: '记录不存在或已不在审核队列中',
};

/** 账号错误 → 可显示的中文文本。 */
export function accountErrorText(err) {
  if (!err) return '操作失败';
  if (typeof err === 'string') return ERROR_TEXT[err] || err;
  if (err.code && Object.hasOwn(ERROR_TEXT, err.code)) return ERROR_TEXT[err.code];
  if (typeof err.message === 'string' && err.message) return err.message;
  return '操作失败';
}

async function request(path, { method = 'GET', body, token } = {}) {
  const headers = {};
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const tok = token !== undefined ? token : identity.getToken();
  if (tok) headers['Authorization'] = 'Bearer ' + tok;
  let res;
  try {
    res = await fetch(`/api/account/${path}`, {
      method, headers, cache: 'no-store',
      body: body !== undefined ? JSON.stringify(body) : undefined,
    });
  } catch {
    const e = new Error(ERROR_TEXT.NETWORK);
    e.code = 'NETWORK';
    throw e;
  }
  let data = null;
  try { data = await res.json(); } catch { /* 非 JSON */ }
  if (!res.ok || (data && data.error)) {
    const code = data && typeof data.error === 'string' ? data.error : `HTTP_${res.status}`;
    const message = (data && typeof data.message === 'string' && data.message) || ERROR_TEXT[code] || code;
    const e = new Error(message);
    e.code = code;
    e.status = res.status;
    throw e;
  }
  return data || {};
}

// ---- 登录态 ---------------------------------------------------------------------------------------

let initialized = null;

/** 启动 / 刷新后确认登录态（用当前 hello 令牌向 /api/account/me 查询）。 */
export function initAccount() {
  if (!initialized) {
    initialized = doInitAccount();
  }
  return initialized;
}

async function doInitAccount() {
  let info = null;
  try {
    const r = await request('me');
    if (r && r.account) info = r.account;
  } catch (err) {
    if (err?.code && !['AUTH_REQUIRED', 'NOT_FOUND', 'HTTP_404'].includes(err.code)) {
      console.warn('[account] me failed', err);
    }
  }
  accountStore.set({ known: true, info });
  if (info) {
    try { await syncCloudOnLogin(); } catch (err) { console.warn('[account] cloud sync failed', err); }
  }
  return info;
}

/** 重新拉取账号资料。 */
export async function refreshAccount() {
  const r = await request('me');
  if (r?.account) accountStore.set({ info: r.account });
  return r?.account || null;
}

async function authCall(kind, body) {
  const r = await request(kind, { method: 'POST', body, token: '' });
  if (!r || typeof r.token !== 'string' || !r.account) {
    const e = new Error('服务器返回异常');
    e.code = 'BAD_RESPONSE';
    throw e;
  }
  // 账号会话令牌接管本页的 hello.token：清掉旧令牌（匿名 / 上一个账号）后保存新令牌并重连。
  identity.clearToken();
  identity.saveToken(r.token);
  identity.saveName(r.account.name || '');
  store.set((s) => ({ me: { ...s.me, name: r.account.name || s.me.name } }));
  net.reconnectNow(r.account.name || net.name || '');
  accountStore.set({ info: r.account, records: null, recordsError: null, known: true });
  try { await syncCloudOnLogin(); } catch (err) { console.warn('[account] cloud sync failed', err); }
  return r.account;
}

/** 注册并登录。 */
export function register(username, password, name) {
  const body = { username, password };
  if (typeof name === 'string' && name.trim()) body.name = name.trim();
  return authCall('register', body);
}

/** 用用户名 + 密码登录。 */
export function login(username, password) {
  return authCall('login', { username, password });
}

/** 退出登录：作废服务端令牌并回到匿名会话。 */
export async function logout() {
  const token = identity.getToken();
  const keepName = accountStore.get().info?.name || identity.loadName() || net.name || '';
  try {
    if (token) await request('logout', { method: 'POST', token });
  } catch { /* 令牌可能已失效：本地照常退出 */ }
  identity.clearToken();
  accountStore.set({ info: null, records: null, recordsError: null });
  if (net.name) {
    // 已经进入过游戏（大厅 / 房间）：用新匿名身份重连
    if (keepName) net.reconnectNow(keepName);
    else net.reconnectNow();
  }
}

/** 修改资料：{ name?, avatar? }（avatar 传 null 清除，传 data URL 设置）。 */
export async function updateProfile(patch) {
  const r = await request('profile', { method: 'POST', body: patch || {} });
  if (r?.account) {
    const prev = accountStore.get().info;
    accountStore.set({ info: r.account });
    if (patch && Object.hasOwn(patch, 'name') && r.account.name && r.account.name !== prev?.name) {
      identity.saveName(r.account.name);
      store.set((s) => ({ me: { ...s.me, name: r.account.name } }));
      net.setName(r.account.name);
    }
  }
  return r?.account || null;
}

/** 修改密码（成功后服务端吊销其它设备的会话）。 */
export async function changePassword(current, next) {
  await request('password', { method: 'POST', body: { current, next } });
}

/** 审核区：待审头像列表（需审核权限，否则抛 FORBIDDEN）。 */
export async function loadAvatarQueue() {
  const r = await request('review/avatars');
  return Array.isArray(r.items) ? r.items : [];
}

/** 审核区：通过 / 拒绝一条待审头像。 */
export async function reviewAvatar(accountId, action) {
  await request('review/avatar', { method: 'POST', body: { accountId, action } });
}

/** 公开资料：只包含审核通过的头像（待审头像对其他玩家不可见）。 */
export async function loadPublicProfile(username) {
  const r = await request(`public/${encodeURIComponent(username)}`, { token: '' });
  return r && r.account ? r.account : null;
}

/** 拉取服务端对局战绩。 */
export async function loadRecords() {
  if (!accountStore.get().info) return [];
  try {
    const r = await request('records?limit=50');
    const records = Array.isArray(r.records) ? r.records : [];
    accountStore.set({ records, recordsError: null });
    return records;
  } catch (err) {
    accountStore.set({ recordsError: accountErrorText(err) });
    throw err;
  }
}

// ---- 云存档 ---------------------------------------------------------------------------------------

const FIXED_SYNC_KEYS = ['settings', 'loadout', 'ownership', 'skins', 'room.card', 'stats'];
const isSyncKey = (key) => typeof key === 'string' && (FIXED_SYNC_KEYS.includes(key) || /^diy(\.[a-z0-9._-]+)?$/.test(key));

let applying = false;

function localSyncKeys() {
  const ls = globalThis.localStorage;
  if (!ls) return [];
  const keys = [];
  try {
    for (let i = 0; i < ls.length; i++) {
      const k = ls.key(i);
      if (typeof k !== 'string' || !k.startsWith('sp.pref.')) continue;
      const key = k.slice('sp.pref.'.length);
      if (isSyncKey(key)) keys.push(key);
    }
  } catch { /* storage disabled */ }
  return keys;
}

function collectLocalPrefs(keys) {
  const out = {};
  const ls = globalThis.localStorage;
  if (!ls) return out;
  for (const key of keys) {
    try {
      const raw = ls.getItem('sp.pref.' + key);
      if (raw != null) out[key] = JSON.parse(raw);
    } catch { /* 损坏的本地值跳过 */ }
  }
  return out;
}

function applyRemotePrefs(remotePrefs) {
  const ls = globalThis.localStorage;
  if (!ls) return false;
  let changed = false;
  const remoteKeys = new Set(Object.keys(remotePrefs || {}).filter(isSyncKey));
  for (const key of remoteKeys) {
    const raw = JSON.stringify(remotePrefs[key]);
    try {
      if (ls.getItem('sp.pref.' + key) !== raw) {
        ls.setItem('sp.pref.' + key, raw);
        changed = true;
      }
    } catch { /* quota */ }
  }
  // 云端是同步项的权威快照：本机多出的同步项在登录 / 恢复时移除
  for (const key of localSyncKeys()) {
    if (remoteKeys.has(key)) continue;
    try { ls.removeItem('sp.pref.' + key); changed = true; } catch { /* ignore */ }
  }
  return changed;
}

/** 把本机指定同步项上传到账号云存档。 */
export async function pushPrefs(keys = localSyncKeys()) {
  if (!accountStore.get().info) {
    const e = new Error(ERROR_TEXT.AUTH_REQUIRED);
    e.code = 'AUTH_REQUIRED';
    throw e;
  }
  const prefs = collectLocalPrefs(keys);
  accountStore.set({ cloud: { status: 'syncing', at: Date.now() } });
  try {
    const r = await request('prefs', { method: 'POST', body: { prefs } });
    const prev = accountStore.get().info;
    if (prev && typeof r.updatedAt === 'number') accountStore.set({ info: { ...prev, prefsAt: r.updatedAt } });
    accountStore.set({ cloud: { status: 'synced', at: Date.now() } });
    return r;
  } catch (err) {
    accountStore.set({ cloud: { status: 'error', at: Date.now() } });
    throw err;
  }
}

/** 从账号云存档恢复本机（写回 localStorage 后刷新页面让各模块重新读取）。 */
export async function downloadCloudPrefs() {
  if (!accountStore.get().info) {
    const e = new Error(ERROR_TEXT.AUTH_REQUIRED);
    e.code = 'AUTH_REQUIRED';
    throw e;
  }
  const r = await request('prefs');
  const prefs = r && r.prefs && typeof r.prefs === 'object' ? r.prefs : {};
  applying = true;
  let changed = false;
  try { changed = applyRemotePrefs(prefs); } finally { applying = false; }
  accountStore.set({ cloud: { status: 'synced', at: Date.now() } });
  if (changed) {
    try { globalThis.location.reload(); } catch { /* 非浏览器环境 */ }
  }
  return changed;
}

async function syncCloudOnLogin() {
  if (!accountStore.get().info || applying) return;
  const r = await request('prefs');
  const prefs = r && r.prefs && typeof r.prefs === 'object' ? r.prefs : {};
  const remoteKeys = Object.keys(prefs).filter(isSyncKey);
  if (remoteKeys.length === 0) {
    const local = localSyncKeys();
    if (local.length) await pushPrefs(local);
    return;
  }
  applying = true;
  let changed = false;
  try { changed = applyRemotePrefs(prefs); } finally { applying = false; }
  if (changed) {
    try { globalThis.location.reload(); } catch { /* 非浏览器环境 */ }
  }
}

let pushTimer = null;
const dirtyKeys = new Set();

function onLocalPrefChanged(key) {
  if (applying || !isSyncKey(key) || !accountStore.get().info) return;
  dirtyKeys.add(key);
  clearTimeout(pushTimer);
  pushTimer = setTimeout(() => {
    const keys = [...dirtyKeys];
    dirtyKeys.clear();
    if (!keys.length || !accountStore.get().info) return;
    pushPrefs(keys).catch((err) => console.warn('[account] cloud save push failed', err));
  }, 1500);
}

/** main.js 启动时安装：savePref（以及直接写 localStorage 的模块）变化去抖上传。 */
export function installAccountSync() {
  onPrefSaved(onLocalPrefChanged);
  try {
    globalThis.addEventListener?.('storage', (ev) => {
      if (!ev || typeof ev.key !== 'string' || !ev.key.startsWith('sp.pref.')) return;
      onLocalPrefChanged(ev.key.slice('sp.pref.'.length));
    });
  } catch { /* 无 window */ }
}
