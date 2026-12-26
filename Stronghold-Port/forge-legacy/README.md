# forge-legacy —— Forge 分支归档

这里存放原先基于 **Stronghold-Protocol-Forge 0.19.1 / 引擎 0.3.1** 的 C# 扩展代码。
项目已改为「上游 0.4.0 唯一基线」，Forge 专属功能整体下线；代码原样移动到这里保存，
**不参与任何 `.csproj` 编译**。旧 Forge app
（`D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`）保留作为行为参考。

上游 0.4.0 的 `server/`、`shared/`、`server/http/` 中没有这些模块的运行实现：
没有 `workshop/` 运行时、`server/accounts.js`、`server/voiceCdn.js`、`server/largeAssets.js`、
`server/modCatalog.js`、`server/matchRecords.js`、`server/notices.js`、`server/roomAssets.js`，
也没有 `/mods/*`、`/api/music`、`/api/records/*`、`/workshop-resources/*`、`/room-data/*` 这些端点。

## server/ 文件 → 旧 Forge JS

| C# 文件 | 旧 JS | 职责 / 将来插件接口面 |
|---|---|---|
| `AccountsLane.cs` | `server/accountsLane.js`、`server/http/accountsLane.js` | `/lane/accounts` 长连接：绑定票据换取账号身份。插件面：账号 lane 注册 |
| `AccountStore.cs` | `server/accounts.js` | `accounts.json` 账号库、scrypt 口令、`hello.auth` 认证；插件面：身份提供者 |
| `BindTickets.cs` | `server/bindTickets.js` | 120 秒一次性绑定票据（mint / verify / consume） |
| `Scrypt.cs` | `server/accounts.js` | scrypt 派生的 C# 实现 |
| `WorkshopRoutes.cs` | `server/workshop.js`（`pack.json.routes`） | 包声明的只读 HTTP 路由 |
| `WorkshopSet.cs` | `shared/workshop.js` `adjudicatePackGraph` + `server/index.js` 装载接线 | 枚举 `workshop/*/pack.json`、形状层、依赖/冲突裁决、登记册禁用 |
| `PackGates.cs` | `server/workshop.js` 装载期声明判据 | `assets` / `server.*` / i18n / 公告 / fx / 试玩名单的装载闸 |
| `PackSourceScans.cs` | `server/workshop.js` 源码扫描 | 包源码的相对 import / 依赖扫描 |
| `VoiceCdn.cs` | `server/voiceCdn.js` | 作者自备 CDN 语音的取回、校验与缓存表 |
| `AssetPack.cs` | `server/assetPack.js` | 大资源备用源的同源代理 |
| `LargeAssets.cs` | `server/largeAssets.js` | 大资源核对/补齐后台任务与三条运维路由 |
| `ModCatalog.cs` | `server/modCatalog.js` | 进程级 mod 目录（id / hash / layer / combat / api） |
| `ModRegistry.cs` | `server/modRegistry.js` | `mod-registry.json` 操作者登记册（读/写/禁用） |
| `ModSets.cs` | `shared/modIdentity.js` | 模组集合摘要、漂移、同集合判定 |
| `MatchRecords.cs` | `server/matchRecords.js` | `match-records.jsonl` 战绩落盘与查询 |
| `Notices.cs` | `server/notices.js`、`shared/plugins/notices.js` | `CHANGELOG.md` → 公告/鸣谢 + 包声明合并 |
| `PackData.cs` | `shared/workshop.js` `applyWorkshop` | 包内容文件并入官方数据、字段级覆盖、冲突表、i18n 覆盖 |
| `PackPanels.cs` | `server/workshop.js` 面板清单、`server/http/mods.js` | `client.panels` 清单、`/mods/panels.json`、面板文件 |
| `PackResources.cs` | `server/workshop.js`（`pack.json.assets` / `fx.manifest`） | `/workshop-resources/` 与 `welcome.modAssets` / `modFx` |
| `MusicLibrary.cs` | `server/musicLibrary.js` | `/api/music`：官方 + 工坊 `assets/bgm` 曲目表 |
| `RoomAssets.cs` | `server/roomAssets.js` | 按房间声明物化数据面（`/room-data/<digest>/…`） |

## 将来做回 C# 插件的接入点

上游 0.4.0 的插件层是 `plugins/<id>`（`plugin.json`）与 `packs/`，热装载入口在
`server/plugins/registry.js` / `install.js` / `pack.js`。以下能力可以作为独立插件重新实现，
而不必再把代码塞回 `Lobby` / `Program`：

- **身份/账号**：`AccountsLane` + `AccountStore` + `BindTickets`（对外只需暴露“验证票据 → playerId”）。
- **工坊包装载与内容合并**：`WorkshopSet` + `PackGates` + `PackData` + `RoomAssets`（输入目录可改为插件包根）。
- **素材/语音/大资源**：`VoiceCdn`、`AssetPack`、`LargeAssets`、`MusicLibrary`、`PackResources`。
- **运维面**：`ModCatalog` + `ModRegistry` + `ModSets`（mod 目录与集合）与 `MatchRecords`（战绩）。
- **展示**：`PackPanels`（面板清单）与 `Notices`（公告/鸣谢）。

接入前需要上游 0.4.0 的 P1（多版本服务器结构）完成，否则这些模块读到的数据面/内容集语义会与
新版 `server/versions.js`、`server/data.js` 不一致。

## accounts/ —— 账号展示面与名片

上游 0.4.0 已删除 `public/js/ui/accounts.js`、`public/js/ui/ownerName.js`（并入 `playerName.js`）、
`public/js/ui/namecards.js`、`public/js/ui/matchmaking.js` 与 `shared/namecards.js`，账号/名片体系随
Forge 账号功能整体下线。

| C# 文件 | 旧 JS | 职责 / 将来插件接口面 |
|---|---|---|
| `src/Stronghold.Sim/Sim/Accounts.cs` | `public/js/ui/accounts.js` | 账号行 → 展示面（`viewOf`）与批量查询去重写入（`storeRows`） |
| `src/Stronghold.Sim/Sim/Namecards.cs` | `shared/namecards.js` | 34 个名片主题目录与 `namecardUrl` / `namecardOf` |
| `src/Stronghold.Sim/Sim/UiNames.cs` | `ui/ownerName.js`、`ui/matchmaking.js` | 服主名后缀（垫片恒 false）与排队人数显示判据 |
| `src/Stronghold.Sim.Parity/{AccountsParity,UiNamesParity,ModeDataParity}.cs` | — | 对应纯函数对拍 |
| `tools/{dump-accounts,dump-namecards,dump-uinames,uinames-loader,stub-uinames}.mjs` | — | 夹具与 ESM 替身 |
| `reference/parity/{accounts,namecards,uinames}.dump.json` | — | 归档前的基线 |

将来作为插件恢复时，展示面可直接复用；名片目录需要与新版 `data/` 或插件包声明重新绑定。

## legacy-ui/ —— 0.4 已删的 0.3.1 模块对拍与纯逻辑

| C# 文件 | 旧 JS | 说明 |
|---|---|---|
| `StatReference.cs` | `shared/statReference.js` | 数值参照（同类内容 min / 中位 / max）与刻度位置；端口无运行时消费者 |
| `BondStrip.cs` | `public/js/ui/bondStrip.js` | `bondBoardKey`（盟约盘 `N_K` 底图键）；0.4 的盟约条不再按底图键取图，无运行时消费者 |

上游 0.4.0 删除了 `shared/enabled.js`、`shared/statReference.js`、`shared/recordDiff.js`、
`shared/packForms.js`、`public/js/ui/cloudPrefs.js`、`public/js/ui/portraitChain.js`、
`public/js/screens/lobbyLinks.js`。这些模块的 0.4 对拍夹具与基线（`*Parity.cs`、
`tools/dump-*.mjs`、`reference/parity/*.dump.json`）已全部归档到这里；其中：

- `Enabled`、`CloudPrefs`、`PackForms`、`PortraitChain` **仍留在 `src/`**：它们是端口保留的 Forge
  工坊 / 界面扩展的运行时依赖（`WorkshopNormalize` / `WorkshopParsers` / `ModSurface` / `SeatArt`）。
- `RecordDiff` 仍留在 `src/`：`Stringify` / `Undefined` 是运行时工具。
- `LobbyLinks` 只保留 `URLSearchParams.get` 的移植（`LobbyCodes.ParseRoomParam` 在用）。

`StatReference.cs` 没有任何运行时消费者，代码本体也一并归档。

## board3d/ —— 0.4 已删的主题与装饰

上游 0.4.0 删除了 `public/js/render/board3d/themes.js` 与 `board3d/decor.js`（棋盘主题天镜阁 /
岁灵洞与装饰件的纯数据）：0.4 的棋盘美术固定在 `atlas.js` / `layout.js` / `scene.js`，不再有主题切换。

| C# 文件 | 旧 JS | 说明 |
|---|---|---|
| `src/VfxBoardThemesParity.cs` | `render/board3d/themes.js` | 主题目录（autochess / skymirror / suilingcave）与图集切块的 0.3.1 对拍 |
| `src/VfxBoardDecorParity.cs` | `render/board3d/decor.js` | 装饰件（DECOR_KINDS、块高、摆放）的 0.3.1 对拍 |

**运行时类 `VfxBoardThemes` / `VfxBoardDecor` 仍留在 `src/Stronghold.Sim/Sim/Render/`**：Unity 的
`PortBoard3D` / `PortBattleHost` 仍在用它们（0.4 把它们并入了渲染层的固定美术，但没有纯数据替身）。
只是 0.4 不再有可对拍的 `themes.js` / `decor.js`，因此 `*Parity.cs`、`tools/dump-vfx-board*.mjs`
与 `reference/parity/*.dump.json` 归档到这里，并从 `Program.cs` / `parity.ps1` 注销。

## legacy-ui/ 追加：0.4 已删的 workshop / mod / authoring / 面板宿主

上游 0.4.0 删除了 `shared/enemyAuthoring.js`、`bondAuthoring.js`、`kitAuthoring.js`、`itemAuthoring.js`、
`chessAuthoring.js`、`modSurface.js`、`workshop.js`、`modIdentity.js`、`kitImports.js`、
`public/js/mods/*`、`public/js/ui/modComponents.js` 与 `public/js/ui/extensions.js`（面板宿主契约；
`APPEARANCE_LIMITS` 也随账号体系移除）。0.4 改用 `packs/` 与 `shared/plugins/*`。

对应纯逻辑对拍已归档到本目录：

- `*AuthoringParity.cs`（Enemy / Bond / Kit / Item / Chess）与 `dump-*authoring.mjs`、基线。
- `ModSurfaceParity.cs`、`ModComponentsParity.cs`。
- `Workshop*Parity.cs`（Apply / Art / Client / Decls / Extras / I18n / Identity / Indexes / Kits /
  Normalize / Operators / Parsers / Paths / Server / ServerChecks）与 `ModAlign/ModStore/ModSync/ModIdentityParity.cs`。
- `PanelDeclsParity.cs`、`PanelSessionParity.cs`。

运行时类（`ChessAuthoring`、`WorkshopApply/Normalize`、`ModSurface` 等）**仍留在 `src/`**：
Forge 工坊仍在使用；等这些能力按 0.4 的 `packs/` + `shared/plugins/*` 插件模型重做时再一并接管。
**旧面板宿主（`extensions.js`）的运行时类已整体归档到本目录**（见下节）：`src` 与 `unity` 对它们没有任何引用，
0.4 的插件面由 `Sim/Ui.cs` + `PluginFrameHost` 承担；只留 `Sim/Panel.cs`（`gameLogic/panel.js` 的纯逻辑，
`UiPanelParity` 仍在用）。

## legacy-ui/ 追加：0.4 已删的 panels / zip / formNames / framePacer

上游 0.4.0 还删除了：

- `public/js/ui/extensions.js`（旧面板宿主）的全部剩余拷贝式对拍：`PanelApply/Context/DataCloud/Dispose/
  Flush/FlushLoop/FlushSched/HostShell/Mount/Mounts/Normalize/Providers/Reads/Registry/Screen*/Send/Styles/
  Theme/Wraps*`（24 组）——0.4 的面板宿主改为 `shared/plugins/ui.js` 的 UI 插件协议，另有 `PluginFrameHost` 对拍覆盖。
- `shared/zip.js`（`ZIP_*` / `crc32` / `zipWrite` / `zipRead`）。
- `shared/formNames.js`（形态名 / 状态键）。
- `public/js/render/framePacer.js`（帧节拍器）。

对应 `*Parity.cs`、`tools/dump-*.mjs` 与 `reference/parity/*.dump.json` 一并归档；`Program.cs` / `parity.ps1`
注销。旧面板宿主的运行时类（`PanelApply/Context/DataCloud/Dispose/Dom/Flush/FlushLoop/FlushScheduler/
HostShell/MountPlan/Mounts/Normalize/Providers/Reads/Registry/Screen*/SessionSend/SessionWrites/Styles/Theme/
Wraps` + `UiPanelDecls`，共 27 个）也归档到 `src/Stronghold.Sim/Sim/`，`src` / `unity` 无引用；`Panel.cs`
（`gameLogic/panel.js`）仍留在 `src/`。`Zip` / `FormNames` / `FramePacer` 仍留在 `src/`。

## data-0.3.1/ —— golden 套件的冻结数据快照

`reference/app/data/` 已切到上游 0.4.0 的默认数据（8 个根 JSON 数值不同）。golden 套件
（`GoldenParity` / `GoldenDigestParity`）是 Forge 期产物：0.4 没有 `tools/golden.mjs`，基线由外部
Forge 0.3.0 app 的 golden 生成器产出，其 roster 随机抽取与 uniequip 分配依赖 0.3.1 数据。为保持这套
Forge 基线可复现，这里放一份 **0.3.1 默认数据的完整拷贝（23 个 JSON）**，两个 Parity 从这里读数据；
运行时（`StudioTrial` 的 golden 试玩）仍用 0.4 默认数据。等 0.4 的 studio 试玩面重做时，这个快照随
golden 套件一起退休。
