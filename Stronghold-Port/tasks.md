# Tasks 724l — 观战者接管 AI 座位

> 规格见 `spec.md`。完成后统一构建、全量对拍与实机自证；不执行 git commit。

## 1. Sim：排练按座位取消
- [x] `MatchRehearsalTask` 增 `playerId`；`DelegateRehearsal` 赋值。
- [x] 新增 `MatchRehearsal.CancelSeatRehearsal`（`DropRehearsalTask(..., true)`）。

## 2. Sim：`aiTakeoverRound` 输出
- [x] `MatchViews.PublicPlayerView` 条件追加 `aiTakeoverRound`。
- [x] `MatchPlayerViews.PrivateView` 条件追加 `aiTakeoverRound`。
- [x] `MatchResults.BuildResult`：称号过滤、行内条件键、`title/trophies/reward` 归零。

## 3. Server：房间字段与投票状态
- [x] `Room`：`AiTakeoverEnabled` / `AiTakeoverVotes` / `AiTakeoverSeq`。
- [x] `Lobby`：`AiTakeoverVote` 类、`_aiVotes`、`AiTakeoverVoteMs`。

## 4. Server：核心方法
- [x] `ResetAiTakeover` / `DropAiVote` / `SnapshotAiTakeover`。
- [x] `TakeoverVoters` / `ReconcileAiTakeover`。
- [x] `SetAiTakeover`。
- [x] `AiTakeover`（`room.aiRequest` / `room.aiVote`）。
- [x] `TransferAiSeat`。

## 5. Server：welcome / state / 路由 / 重置
- [x] 提取 `WelcomeFrame`，`Hello` 改调用。
- [x] `RoomState` 条件输出 `aiTakeoverEnabled` / `aiTakeoverVotes`。
- [x] `HandleRoomMessage` 新增三条路由。
- [x] `ResetAiTakeover` 接入 `SetAiTakeover`、`StartMatch` 失败、`OnMatchEnd`、`DisposeRoomLocked`。
- [x] `ReconcileAiTakeover` 接入入口、`HandleGame`、`m.public` 广播回调。

## 6. 验证
- [x] `dotnet build src\Stronghold.Sim.Parity -c Release` 0 错误。
- [x] 全量对拍 `PARITY OK`。
- [x] `dotnet build src\Stronghold.Server -c Debug` 0 错误。
- [x] 实机 smoke：coop + bot + 观战者 → PREP → 开启接管 → 申请 → 投票通过 → 座位变人、`welcome`、`aiTakeoverRound`、`m.private` 可用；PREP 前申请被拒。
- [x] 更新 `HANDOFF.md` 与项目记忆。

## 7. 收尾
- [x] 汇总改动与验证输出；保持未提交状态。
