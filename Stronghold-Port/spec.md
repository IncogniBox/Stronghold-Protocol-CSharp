# Spec 724l — 观战者接管 AI 座位（AI takeover）

## 目标

把上游 v0.4 `server/aiTakeover.js` + `server/lobby.js` 的 `room.setAiTakeover` / `room.aiRequest` / `room.aiVote`
与 `server/match/match/platform.js` 的 `aiHandoverView` / `acceptAiHandover` 逐行移植进 C# 端口，使：

- 房主可在赛前（coop、非 modded）打开「观战者接管 AI 座位」。
- 观战者申请接管一个存活 AI 座位，由在线真人座位（严格多数）投票；通过后观战者直接变成该座位玩家。
- 接管的玩家在公开行 / 私人视图 / 结算中被标记 `aiTakeoverRound`，且不计个人称号、奖杯、奖励。
- `room.state` 暴露 `aiTakeoverEnabled` / `aiTakeoverVotes`。

## 上游依据（唯一基准）

- `D:\Stronghold-Protocol\上游\v0.4.0\server\aiTakeover.js`（全文 1–269）
- `D:\Stronghold-Protocol\上游\v0.4.0\server\lobby.js`
  - 236 import、407 字段、493 `room.state`、840–842 路由、1180–1194 `setAiTakeover`、2155/2171/2548 `resetAiTakeover`
  - 2210 `matchBroadcast`、2351 `handle` 后、2603–2614 `broadcastState` 里的 `reconcileAiTakeover`
- `D:\Stronghold-Protocol\上游\v0.4.0\server\match\match\platform.js` 51–102（`aiHandoverView` / `acceptAiHandover`）
- `D:\Stronghold-Protocol\上游\v0.4.0\server\match\match\rehearsal.js` 187–192（`cancelSeatRehearsal`）
- `D:\Stronghold-Protocol\上游\v0.4.0\server\match\match\views.js` 121、`server/match/player/views.js` 119、`server/match/results.js` 94/116/133–135

## 现状与差异

- 已存在 [MatchAiHandover.cs](file:///D:/Stronghold-Protocol/工作区/Stronghold-Port/src/Stronghold.Sim/Sim/Match/MatchAiHandover.cs)：
  `emergencyFrozen`、`AiHandoverView()`、`AcceptAiHandover(botId, name)`。
- 已存在 `MatchPlayerState.AiTakeoverRound`（`MatchPlayerState.cs:203`）、`MatchSession.loneHuman` 可变。
- **当前不可编译**：`AcceptAiHandover` 调用了尚不存在的 `MatchRehearsal.CancelSeatRehearsal`，且 `MatchRehearsalTask`
  没有 `playerId`。
- Server 侧完全没有 `setAiTakeover` / `ai*` 路由、房间字段、投票与会话改绑。
- 公开行 / 私人视图 / 结算尚未输出 `aiTakeoverRound`。
- C# 没有 `stateDelta` 传输，也没有“版本宿主”子进程；`welcome.delta` / `resetStateDelta` 不移植（无对应能力）。

## 需求

### R1 排练任务按座位取消（Sim）

文件：`src\Stronghold.Sim\Sim\Match\MatchRehearsal.cs`

1. `MatchRehearsalTask` 增加 `public string playerId;`（在 `executor` 后）。
2. `DelegateRehearsal` 创建任务时赋值 `playerId = ps.playerId`。
3. 新增：
   ```csharp
   /// <summary>`cancelSeatRehearsal(playerId)`：只取消该座位派出的任务（继承座位的前机器人不得套用迟到的布阵）。</summary>
   public static void CancelSeatRehearsal(IMatchRehearsalHost m, MatchRehearsalState st, string playerId)
   {
       foreach (var task in st.tasks.Values.ToList())
           if (task.playerId == playerId) DropRehearsalTask(m, st, task, true);
   }
   ```
   对应 `rehearsal.js:187–192`。

### R2 公开行 / 私人视图 / 结算标记（Sim）

1. `src\Stronghold.Sim\Sim\Match\MatchViews.cs` 的 `PublicPlayerView`（约 352–380 行）：
   在返回前追加
   ```csharp
   if (ps.AiTakeoverRound is int takeoverRound) v["aiTakeoverRound"] = (double)takeoverRound;
   ```
2. `src\Stronghold.Sim\Sim\Match\MatchPlayerViews.cs` 的 `PrivateView()`：
   在 `return outp;` 前追加同样的条件键（`this` 即 `MatchPlayerState`）。
3. `src\Stronghold.Sim\Sim\Match\MatchResults.cs` 的 `BuildResult`：
   - `AssignTitles(gd, sorted, ...)` 改为只传 `sorted.Where(p => p.AiTakeoverRound == null).ToList()`。
   - 每个玩家行改为先构造 `var row = new Dictionary<...>`，当 `ps.AiTakeoverRound is int ar` 时写入
     `row["aiTakeoverRound"] = (double)ar;`，再 `rows.Add(row)`。
   - `title` / `trophies` / `reward` 在 `meta.test || ps.AiTakeoverRound is int` 时分别为 `null` / `0.0` / `0.0`
     （对应 results.js 133–135）。

### R3 房间字段（Server）

文件：`src\Stronghold.Server\Peer.cs` 的 `Room`（约 342 行 `SoloUnlimited` 附近）新增：

```csharp
/// <summary>`lobby.js room.aiTakeoverEnabled`：房主赛前允许观战者接管 AI 座位（§35.100）。</summary>
public bool AiTakeoverEnabled;
/// <summary>`room.aiTakeoverVotes`：room.state 里的投票快照（仅开启时发送）。</summary>
public List<Dictionary<string, object>> AiTakeoverVotes = new();
/// <summary>`room.aiTakeoverSeq`：投票 id 序号（以字符串下发）。</summary>
public int AiTakeoverSeq;
```

### R4 投票状态（Server）

文件：`src\Stronghold.Server\Lobby.cs`

1. 新增内部类（放在 `RoomVersionVote` 附近）：
   ```csharp
   internal sealed class AiTakeoverVote
   {
       public string Id;
       public string ApplicantId;
       public string ApplicantName;
       public string BotId;
       public int Round;
       public List<string> Eligible;
       public HashSet<string> Yes = new(StringComparer.Ordinal);
       public HashSet<string> No = new(StringComparer.Ordinal);
       public double ExpiresAt;
       public Timer Timer;
   }
   ```
2. 字段：`readonly Dictionary<Room, Dictionary<string, AiTakeoverVote>> _aiVotes = new();`
3. 常量：`const double AiTakeoverVoteMs = 30_000;`

### R5 reset / snapshot / voters / reconcile（Server）

均在 `Lobby.cs` 内，调用前提：`room.Gate` → `_gate` 的锁序（与对局定时器一致）。

1. `void ResetAiTakeover(Room room)`：清掉 `_aiVotes[room]` 所有 `Timer` 并移除该键；`room.AiTakeoverVotes.Clear()`。
2. `void DropAiVote(Dictionary<string, AiTakeoverVote> votes, string id)`：`votes[id].Timer?.Dispose()` 后移除。
3. `void SnapshotAiTakeover(Room room, Dictionary<string, AiTakeoverVote> votes)`：
   写入 `room.AiTakeoverVotes`，每项键与上游 `snapshot()` 一致：
   `id`(string) / `applicantId` / `applicantName` / `botId` / `expiresAt`(double) / `eligible` / `yes` / `no`。
4. `List<string> TakeoverVoters(Room room)`：座位中 `!IsBot && !Left && Connected`，且对局玩家 `autoplay == false`
   （`room.Match.players` 可查时）；若结果为空且房主座位 `Connected`，加入 `room.HostId`。对应 `takeoverVoters()`。
5. `bool ReconcileAiTakeover(Room room)`：对每个在飞投票，若出现以下任一情况则丢弃并返回 `changed=true`：
   未开启 / `room.Modded` / 无对局 / 阶段 ≠ `PREP` / `m.round != v.Round` / `ended` / `disposed` /
   `emergencyFrozen` / 申请人观战席不存在或未连接 / 申请人会话不存在或未连接 / 机器人不存在或 `!isBot` / `left` /
   `!alive` / 已过 `ExpiresAt` / 当前 `TakeoverVoters` 与 `v.Eligible` 不一致。有变化时重写快照。

调用点（对应上游三处）：
- `AiTakeover` 处理入口开头；
- `HandleGame` 中 `match.Platform.Handle` 之后（`room.Gate` 内）；
- 对局 `broadcast` 回调收到 `m.public` 时（先 `lock(room.Gate) lock(_gate)` 再 reconcile，再原有广播）。

### R6 `room.setAiTakeover`（Server）

`Action SetAiTakeover(Peer peer, Dictionary<string, object> msg)`，对应 lobby.js 1180–1194：

- 无房 `NOT_IN_ROOM`；非房主 `NOT_HOST`；已开局 `ROOM_STARTED`。
- `room.Mode == "solo"` 或（`on` 且 `room.Modded`）→ `BAD_TARGET`。
- `DropReplay(room, peer.PlayerId)`。
- `on` 与当前值不同时：写值、`ResetAiTakeover(room)`、其他非房主真人座位 `Ready = false`、
  `BroadcastRoom(room, RoomState(room))`。
- `ReplyOk`。

### R7 `room.aiRequest` / `room.aiVote`（Server）

`Action AiTakeover(Peer peer, Dictionary<string, object> msg)`：在 `_gate` 内做「无房 / 观战身份」等基础判断，
返回的 Action 中执行 `lock (room.Gate) { lock (_gate) { ... } }`，再回复与广播。对应 `aiTakeoverInProcess`（192–223）。

前置条件（不满足 → `BAD_TARGET`，detail `AI handover requires preparation in an original-content match`）：
`room.AiTakeoverEnabled && room.Mode=="coop" && !room.Modded && room.Match != null && m.phase=="PREP" && !m.ended && !m.disposed && !m.emergencyFrozen`。

`room.aiRequest`：
- 发送者必须是该房观战者且会话已连接；`botId` 必须存在、`isBot`、`!left`、`alive`。
- 同一申请人或同一 `botId` 已有在飞投票 → `BAD_TARGET`（`request already pending`）。
- `TakeoverVoters` 为空 → `BAD_TARGET`（`no online voter available`）。
- `AiTakeoverSeq` 自增得 `id`；建 `AiTakeoverVote`（`Round = m.round`，`ExpiresAt = NowMs()+30_000`），
  注册 30 秒定时器（到期且仍是同一票 → `DropAiVote` + 快照 + 广播）。
- `SnapshotAiTakeover` + 广播 + `ReplyOk`。

`room.aiVote`：
- 投票不存在 → `BAD_TARGET`（`request expired`）；投票人不在 `Eligible` → `BAD_TARGET`
  （`only online human room teammates can vote`）。
- 按 `approve` 从对侧集合移除、加入本侧集合。
- `required = Eligible.Count / 2 + 1`。
- `No.Count >= required` → 丢弃、快照、广播、`ReplyOk`。
- `Yes.Count >= required` → 丢弃后 `TransferAiSeat`，快照、广播；转移失败返回其错误。
- 否则快照 + 广播 + `ReplyOk`。

### R8 座位转移（Server）

`string TransferAiSeat(Room room, string applicantId, string botId)`（`room.Gate` + `_gate` 内），对应 aiTakeover.js 42–63：

1. 取 `session = SessionOf(applicantId)`、`spectator = SpectatorOf(room, applicantId)`、`peer = PeerOf(applicantId)`、
   `ps = m.players[botId]`、`seat = SeatOf(room, botId)`。
2. 校验：开启 / coop / 非 modded / 会话与观战席均存在且连接 / peer 存在 / `ps` 为存活 AI / 座位存在 /
   `PREP` / 未结束 / 未冻结 / `SessionOf(botId) == null`。
3. `CancelGrace(applicantId)`；从 `room.Spectators` 移除；`m.Watch.RemoveSpectator(applicantId)`。
4. 改绑：`_sessionById.Remove(applicantId)`、`session.PlayerId = botId`、`_sessionById[botId] = session`；
   `_peersById` 同样改键；`peer.PlayerId = botId`；`peer.Room = room`；
   `session.Notice = null`、`session.PendingResult = null`。
5. `m.AcceptAiHandover(botId, session.Name)`；若返回 `error` 则返回其 detail。
6. 座位：`IsBot=false`、`Connected=true`、`Left=false`、`Ready=false`、`Name=session.Name`。
7. 向该 peer 发 `WelcomeFrame(peer, session, resumed:false, null)`。
8. 返回 null 表示成功。

### R9 welcome 复用（Server）

把 `Hello`（`Lobby.cs:955–990`）里 welcome 帧的构造提取为：

```csharp
Dictionary<string, object> WelcomeFrame(Peer peer, SessionInfo info, string token, bool resumed, Dictionary<string, object> req)
```

保留 `t/playerId/token/name/serverNow/version/resumed/maxSeats/diyKitted/content/versions/testMode/rid` 全部现有逻辑，
`Hello` 改为调用它；`TransferAiSeat` 复用同一构造（`resumed:false`、`rid` 不回声）。

### R10 `room.state`（Server）

`RoomState`（约 4038 行）在 `soloUnlimited` 附近追加，且仅开启时输出（与 JS 493 一致）：

```csharp
if (room.AiTakeoverEnabled)
{
    state["aiTakeoverEnabled"] = true;
    state["aiTakeoverVotes"] = room.AiTakeoverVotes;
}
```

### R11 路由与重置（Server）

1. `HandleRoomMessage` switch（约 1109–1116 行）新增：
   ```csharp
   case "room.setAiTakeover": return SetAiTakeover(peer, msg);
   case "room.aiRequest":
   case "room.aiVote": return AiTakeover(peer, msg);
   ```
   （`ProtocolC2S.cs:201–204` 已存在 schema，无需改协议表。）
2. `ResetAiTakeover(room)` 调用点：
   - `SetAiTakeover` 变值时；
   - `StartMatch` 构造失败分支（2646–2654）；
   - `OnMatchEnd`（2674 起）；
   - `DisposeRoomLocked`（3349 起）。

### R12 文档

- `HANDOFF.md` 追加 724l 记录与本批验证结果，更新「下一步」。
- 项目记忆追加 724l 要点（AI 接管、投票 30s/严格多数、会话改绑、`aiTakeoverRound`）。

## 明确假设 / 偏差

1. **无版本宿主子进程**：上游对非默认官方版本走 `hostView` 的宿主分支；C# 所有对局都在进程内，因此统一走
   `aiHandoverView` / `acceptAiHandover` 的等价校验。对用户可见行为与上游两分支并集一致。
2. **无 stateDelta**：不移植 `resetStateDelta` / `welcome.delta`；改绑后依靠 `AcceptAiHandover` 的
   `MarkPublic()` + `ps.Dirty()` 与 `room.state` 广播恢复页面。
3. **`session.roomCode` 不存在**：以 `SpectatorOf` / `peer.Room == room` 判定成员关系。
4. **`on` 字段**：缺省按 false 处理（上游 JS 的 undefined 语义不照搬）。
5. `takeoverVoters` 读取对局 `autoplay` 时要求持有 `room.Gate`；所有调用点已满足该锁序。

## 验收标准

1. `dotnet build src\Stronghold.Sim.Parity\Stronghold.Sim.Parity.csproj -c Release` → 0 错误。
2. `dotnet run --project src\Stronghold.Sim.Parity -c Release --no-build -- .` → `PARITY OK`。
3. `dotnet build src\Stronghold.Server\Stronghold.Server.csproj -c Debug` → 0 错误。
4. 实机（不设 `SP_DEV=1`）：
   - 房主 coop 房 + 一个机器人 + 一名观战者，推进到 `PREP`；
   - `room.setAiTakeover {on:true}` → `room.state.aiTakeoverEnabled === true`；
   - 观战者 `room.aiRequest {botId}` → `room.state.aiTakeoverVotes` 出现该申请；
   - 房主 `room.aiVote {voteId, approve:true}` → 观战者收到 `welcome.playerId == botId`；
     `room.state` 对应座位 `isBot === false`、`aiTakeoverVotes` 清空；
   - `m.public.players` 中该座位带 `aiTakeoverRound`，且该玩家可正常收到 `m.private`；
   - 未到 `PREP` 时 `room.aiRequest` 返回 `BAD_TARGET`。
5. `HANDOFF.md` 与项目记忆已更新。
6. 不执行 git commit。

## 需要审批

请确认以上范围与假设（尤其「统一走进程内接管、不移植 stateDelta」）。批准后按 `tasks.md` 执行。
