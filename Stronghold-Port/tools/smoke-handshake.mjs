// tools/smoke-handshake.mjs — `server/net.js onHelloMsg` 的握手对拍（协议版本 / 昵称归一 / 顶号仲裁）。
//
//   dotnet run --project src\Stronghold.Server -- --app <Forge 发行包> --port 3000
//   node tools/smoke-handshake.mjs --port 3000
//
// 断言：
//   ① `welcome.version` 是 `PROTOCOL_VERSION`（2，数字）且回显 `hello.rid`；
//   ② `hello.version` 不对 ⇒ `BAD_MSG` + `version mismatch: server 2`（不建会话、不发 welcome）；
//   ③ 昵称走 `sanitizeName`：控制 / 零宽字符被去掉、空白折叠、截断 12 个码点；空 / 非字符串 ⇒ `bad field name`；
//   ④ 顶号：同一 token 在另一条连接上时，`noReplace` 或更晚的 `claimAt` ⇒ `SESSION_IN_USE`；
//      不带这两格 ⇒ 正常续期，旧连接收到 4001（session replaced）。
//   ⑥ 会话过期（给 `--reconnect-ms` 且服务器以同一 `SP_RECONNECT_WINDOW_MS` 起服）：断线超过窗口的会话被清扫，
//      旧 token 不再续上（resumed=false，新身份），`/healthz.sessions`（registry.size）随之减少。
//   ⑦ 会话表上限（给 `--max-sessions` 且服务器以同一 `SP_MAX_SESSIONS` 起服）：满员时新 hello ⇒ INTERNAL
//      `server full`；有一格离线且不在房间的会话时先逐出它（evictOne）。
const args = process.argv.slice(2);
const argOf = (name) => {
  const i = args.indexOf(name);
  if (i >= 0) return args[i + 1];
  const eq = args.find((a) => a.startsWith(name + '='));
  return eq ? eq.slice(name.length + 1) : null;
};
const port = argOf('--port') || process.env.SP_PORT || '3000';
const wsUrl = `ws://127.0.0.1:${port}/ws`;

const results = [];
const check = (name, ok, detail) => {
  results.push({ name, ok: !!ok });
  console.log((ok ? 'PASS ' : 'FAIL ') + name + (ok ? '' : '  ' + JSON.stringify(detail)));
};
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
let ridSeq = 100;

/** 一条原始连接：发一帧 hello（或指定消息），等 welcome / error / close。 */
async function hello(msg, { waitClose = false } = {}) {
  const ws = new WebSocket(wsUrl);
  const frames = [];
  let closeInfo = null;
  ws.onmessage = (ev) => frames.push(JSON.parse(String(ev.data)));
  ws.onclose = (ev) => { closeInfo = { code: ev.code, reason: ev.reason }; };
  await new Promise((res, rej) => {
    const t = setTimeout(() => rej(new Error('连接超时')), 15000);
    ws.onopen = () => { clearTimeout(t); res(); };
    ws.onerror = () => rej(new Error('连接失败'));
  });
  const rid = ++ridSeq;
  ws.send(JSON.stringify({ ...msg, t: 'hello', rid }));
  let reply = null;
  for (let i = 0; i < 300 && !reply; i++) {
    await sleep(20);
    reply = frames.find((m) => m.t === 'welcome' || m.t === 'error') || null;
  }
  if (waitClose) {
    for (let i = 0; i < 300 && !closeInfo; i++) await sleep(20);
  }
  return { ws, frames, reply, rid, close: () => { try { ws.close(); } catch { /* 已关 */ } }, get closeInfo() { return closeInfo; } };
}

// ---- ① welcome 的形状 ----
{
  const h = await hello({ name: 'Handshake' });
  check('welcome.version === 2（数字，PROTOCOL_VERSION）',
    h.reply?.t === 'welcome' && h.reply.version === 2, h.reply);
  check('welcome 回显 hello 的 rid', h.reply?.rid === h.rid, { rid: h.reply?.rid, sent: h.rid });
  h.close();
}

// ---- ② 协议版本闸 ----
{
  const h = await hello({ name: 'OldClient', version: 3 });
  check('hello.version 不对 ⇒ BAD_MSG + version mismatch: server 2',
    h.reply?.t === 'error' && h.reply.code === 'BAD_MSG'
    && /version mismatch: server 2/.test(h.reply.detail || ''), h.reply);
  h.close();
}

// ---- ③ 昵称归一（control / 零宽 / 折叠 / 12 码点）----
{
  const h = await hello({ name: '  a\u0000b\u200b  c  中文中文中文中文中文  ' });
  const name = h.reply?.name || '';
  const points = [...name].length;
  check('昵称去控制 / 零宽、空白折叠、截断 12 个码点',
    h.reply?.t === 'welcome' && points === 12 && !/[\u0000\u200b]/.test(name)
    && !/ {2,}/.test(name) && name === name.trim(), { name, points });
  h.close();
}
{
  const h = await hello({ name: '   ' });
  check('空昵称 ⇒ BAD_MSG + bad field name',
    h.reply?.t === 'error' && h.reply.code === 'BAD_MSG' && /bad field name/.test(h.reply.detail || ''), h.reply);
  h.close();
}
{
  const h = await hello({ name: 12345 });
  check('非字符串昵称 ⇒ BAD_MSG + bad field name',
    h.reply?.t === 'error' && h.reply.code === 'BAD_MSG' && /bad field name/.test(h.reply.detail || ''), h.reply);
  h.close();
}

// ---- ④ 顶号仲裁（noReplace / claimAt）----
{
  const first = await hello({ name: 'Owner' });
  const token = first.reply?.token;
  check('首次 hello 拿到 token（没有顶号对象）', first.reply?.t === 'welcome' && typeof token === 'string', first.reply);

  const blocked = await hello({ name: 'OtherTab', token, noReplace: true });
  check('同 token + noReplace ⇒ SESSION_IN_USE（不顶号）',
    blocked.reply?.t === 'error' && blocked.reply.code === 'SESSION_IN_USE', blocked.reply);
  blocked.close();

  // 不带 noReplace / claimAt ⇒ 续期并顶掉旧连接（旧连接收到 4001）。
  const takeover = await hello({ name: 'OtherTab', token });
  check('同 token（不带 noReplace）⇒ welcome.resumed === true',
    takeover.reply?.t === 'welcome' && takeover.reply.resumed === true && takeover.reply.token === token, takeover.reply);
  let oldClose = first.closeInfo;
  for (let i = 0; i < 300 && !oldClose; i++) { await sleep(20); oldClose = first.closeInfo; }
  check('被顶掉的旧连接收到 4001（session replaced）', oldClose?.code === 4001, oldClose);

  // claimAt：先登记一个时刻，再由「更晚的 claimAt」申请 ⇒ SESSION_IN_USE；更早的则正常续期。
  const claimA = await hello({ name: 'ClaimA', token, claimAt: 1000 });
  check('claimAt=1000 在 session.claimAt 为空时允许续期', claimA.reply?.t === 'welcome', claimA.reply);
  const claimB = await hello({ name: 'ClaimB', token, claimAt: 2000 });
  check('更晚的 claimAt ⇒ SESSION_IN_USE',
    claimB.reply?.t === 'error' && claimB.reply.code === 'SESSION_IN_USE', claimB.reply);
  claimB.close();
  const claimC = await hello({ name: 'ClaimC', token, claimAt: 500 });
  check('更早的 claimAt ⇒ 正常续期（welcome）', claimC.reply?.t === 'welcome' && claimC.reply.resumed === true, claimC.reply);
  claimC.close();
  claimA.close();
}

// ---- ⑤ 单条消息上限（`server/http/websocket.js WS_MAX_PAYLOAD` = 64 KiB）----
{
  const h = await hello({ name: 'Payload' });
  h.ws.send(JSON.stringify({ t: 'ping', rid: 1, pad: 'x'.repeat(60000) }));
  let pong = null;
  for (let i = 0; i < 100 && !pong; i++) { await sleep(20); pong = h.frames.find((m) => m.t === 'pong'); }
  check('60 KiB 的 ping 仍被处理（收到 pong）', !!pong, h.frames.slice(-1));

  h.ws.send(JSON.stringify({ t: 'ping', rid: 2, pad: 'x'.repeat(70000) }));
  let closed = h.closeInfo;
  for (let i = 0; i < 200 && !closed; i++) { await sleep(20); closed = h.closeInfo; }
  check('超过 64 KiB 的单条消息 ⇒ 1009（message too big）', closed?.code === 1009, closed);
}

// ---- ⑥ 会话过期（`net.js SessionRegistry.sweep` / `onExpire`）----
const reconnectMs = Number(argOf('--reconnect-ms') || process.env.SP_RECONNECT_WINDOW_MS || 0);
const healthzSessions = async () => (await (await fetch(`http://127.0.0.1:${port}/healthz`)).json()).sessions;
if (reconnectMs > 0) {
  const idle = await hello({ name: 'Expiring' });
  const oldToken = idle.reply?.token;
  const oldId = idle.reply?.playerId;
  const baseline = await healthzSessions();
  idle.close();
  // 窗口过去 + 至少一次清扫（周期是 max(20, min(15 s, 窗口/4))）。
  await sleep(reconnectMs + Math.max(50, Math.floor(reconnectMs / 4)) + 400);
  const after = await healthzSessions();
  check('断线超过窗口的会话被清扫（/healthz.sessions 减少）', after <= baseline - 1, { baseline, after });

  const back = await hello({ name: 'Expiring', token: oldToken });
  check('过期 token 不再续上 ⇒ welcome.resumed=false + 新 playerId/token',
    back.reply?.t === 'welcome' && back.reply.resumed === false
    && back.reply.token !== oldToken && back.reply.playerId !== oldId,
    { oldId, oldToken, welcome: back.reply });
  back.close();
}

// ---- ⑦ 会话表上限（`SessionRegistry.create` / `evictOne`）----
const maxSessions = Number(argOf('--max-sessions') || process.env.SP_MAX_SESSIONS || 0);
if (maxSessions > 0) {
  // 先等注册表清空（前面各节关掉的会话都断线了，窗口一过就被清扫），否则 evictOne 会先吃掉它们。
  for (let i = 0; i < 300; i++) { if ((await healthzSessions()) === 0) break; await sleep(100); }
  const held = [];
  for (let i = 0; i < maxSessions; i++) held.push(await hello({ name: 'Cap' + i }));
  check(`会话表装满 ${maxSessions} 条活会话`, held.every((h) => h.reply?.t === 'welcome'),
    held.map((h) => h.reply?.t));
  const overflow = await hello({ name: 'Overflow' });
  check('满员时新 hello ⇒ INTERNAL + server full',
    overflow.reply?.t === 'error' && overflow.reply.code === 'INTERNAL'
    && /server full/.test(overflow.reply.detail || ''), overflow.reply);
  overflow.close();
  held[0].close();
  await sleep(300);
  const freed = await hello({ name: 'Freed' });
  check('逐出最老的离线会话后又进得来（evictOne）', freed.reply?.t === 'welcome', freed.reply);
  freed.close();
  for (const h of held) h.close();
}

const failed = results.filter((r) => !r.ok);
console.log(`\n${results.length - failed.length}/${results.length} PASS`);
process.exit(failed.length ? 1 : 0);
