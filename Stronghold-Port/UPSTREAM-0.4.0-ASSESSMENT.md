# 上游 0.4.0 评估报告

- 日期：2026-11-30
- 评估对象：`Stronghold-Protocol-v0.4.0.zip`（1.09 GB，49,042 项，含 `node_modules`）
- 对照基线：当前 C# 移植所依据的 `Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`（引擎 0.3.1 + Forge 扩展）
- 解包暂存：`D:\Stronghold-Protocol\上游\v0.4.0`（已解出 `server/`、`shared/`、`data/`、`docs/`、`packs/`、`public/studio/`、`package.json`、`CHANGELOG.md`）

---

## 0. 结论摘要

1. **这个包是上游本体，不是 Forge 分支。** `package.json` 为 `stronghold-protocol-alliance@0.4.0`，`APP_VERSION = '0.4.0'`、`PROTOCOL_VERSION = 1`。它**不含** Forge 的 server-ext 层：`modServer/modRegistry/modHotReload/modDispatch/modCatalog/modLanes/modModules`、`workshop.js`、`accounts.js`、`voiceCdn.js`、`matchmaking.js`、`matchRecords.js`、`notices.js`、`http/mods.js`、`http/workshop.js`、`http/*Lanes.js` 等全部不存在，`shared/workshop.js`、`shared/callBudget.js`、`shared/modIdentity.js`、`shared/modSurface.js`、全部 `*Authoring.js` 也不存在。
2. **当前 C# 移植是「引擎 + Forge 扩展」的合集**：`Lobby.cs` 里 `ProtocolVersion = 2`（Forge 协议），`Program.cs` 的 health 报 `UPSTREAM_VERSION`；`NativeMods.cs`、`PackIndex.cs`、`Accounts.cs`、`WorkshopRoutes.cs`、`VoiceCdn.cs` 等对应的 JS 只存在于 Forge 0.3.1 包。**上游 0.4.0 没有这些的参考实现。**
3. **不需要把 Forge 扩展贴到 0.4.0**：按新决策，Forge 专属功能整体下线并归档，不再维护协议 2/工坊/账号/语音/20 座与上游的差异，因此只承担上游 0.3.1→0.4.0 的引擎增量（server 侧约 +25,197 / −22,374 行）。
4. **决策（2026-11-30）：改为「上游唯一基线」。** Forge 专属功能全部按上游砍掉，代码先原样归档到一个独立文件夹，之后作为 C# 插件重新接入；mod 加载采用「上游 `plugins/<id>` 插件（主）+ 现有原生 mod（辅，可选扩展）」双轨。路线见 §6。

---

## 1. 包身份与基线对照

| 项目 | Forge 0.19.1-0.3.1（现状基线） | 上游 0.4.0（新包） |
|---|---|---|
| 包名/版本 | `stronghold-protocol-alliance@0.19.1`，release `0.19.1-0.3.0/0.3.1` | `stronghold-protocol-alliance@0.4.0` |
| 引擎版本 | 0.3.1（CHANGELOG 顶节 `0.19.1-0.3.1`） | 0.4.0（2026-11-15，§37 系列） |
| 协议 | `PROTOCOL_VERSION = 2`（C# `Lobby.cs` 同为 2） | `PROTOCOL_VERSION = 1` |
| 数据 | 单版本 `data/*.json`（266 个棋子 / 115 件装备） | 默认数据 + `data/versions/` 4 个版本目录（各 16 文件，合计约 20.5 MB） |
| 扩展层 | server-ext/Forge：账号、工坊、mod 热装载、语音 CDN、座位上限、原生 mod 契约 | **无**（纯本体） |
| 官方版本 | 仅第二期下半（act2autochess） | 4 个盟约版本 + 新「规程·序列Ⅰ」(act3autochess@V3_1) |

> 结论：这是**上游**的新版本，不是 Forge 的新版本。Forge 侧目前没有 0.4.0 发行包。

---

## 2. 差异数字（JS 文件，相对 Forge 0.3.1 app）

### 2.1 文件数与行数

| 区域 | 旧 | 新 | 新增 | 删除 | 改动 | 行增/删 |
|---|---|---|---|---|---|---|
| server/sim | 298 | 377 | 82 | 3 | 153 | +14,606 / −4,447 |
| server/match | 70 | 81 | 19 | 8 | 57 | +7,079 / −6,416 |
| server/http | 18 | 13 | 0 | 5 | 9 | +472 / −2,459 |
| server/plugins | 33 | 33 | 0 | 0 | 20 | +300 / −187 |
| server/studio | 53 | 53 | 0 | 0 | 14 | +59 / −32 |
| server/workers | 0 | 4 | 4 | 0 | 0 | +349 / 0 |
| server 根 | 32 | 11 | 4 | 25 | 6 | +897 / −9,900（大头是 Forge 文件缺席） |
| **server 合计** | 506 | 576 | 112 | 42 | 260 | **+25,197 / −22,374** |
| shared | 75 | 55 | 9 | 30（含 `.mjs`） | 32 | +2,116 / −16,128（大头是 Forge 缺席） |

### 2.2 新增的共享模块（C# 需要新模块）

`shared/bondTimers.js`、`commandDisplay.js`、`diyBring.js`、`garrisonUpgrades.js`、`itemRules.js`、`leaderOps.js`、`stateDelta.js`、`versions.js`（`uiTheme.js` 为客户端）。

### 2.3 数据

| 项 | 结果 |
|---|---|
| `data/config.json` | **逐字节相同**（默认版本的调参/经济未变） |
| 根目录改动的 JSON | `chess.json`、`items.json`、`tokens.json`、`factions.json`、`backups.json`、`assets.json`、`local-assets.json`、`local-fx.json`（键数不变：棋子 266、装备 115） |
| i18n | 4 个文件改动 |
| 根目录消失 | `asset-pack.json`、`large-assets.json`、`support.json`（Forge 侧文件，上游无引用） |
| 新增 | `data/versions/{act1autochess, act1autochess-v1_1, act2autochess-v2_1, act3autochess-v3_1}`，各 16 文件；act3 棋子 310 个（比默认多 46 键） |

---

## 3. 上游 0.3.1 → 0.4.0 改了什么（按 CHANGELOG 提炼）

### 3.1 0.3.2（2026-10-24）— 规则/战斗结算

- **伤害判定改为官方分阶段顺序**：护盾、屏障、闪避、抵挡、脆弱、庇护按优先级与获得顺序依次生效；元素爆发转为普通无来源伤害；红字按最终伤害判定；大量干员/道具的结算位置调整。
- 首领与敌人的**攻击类技能改为占用普通攻击回合**，冷却从技能动画结束起算；昆图斯第三形态大潮/崩坍节奏、断裂生殖次数等修正。
- 隐秘核心（第 15 回合）重新抽取分组与左右；老鲤/策略定时发放移到休整期开始；血珀、心虚设计师等敌人规则修复。
- 服务器端：**官方版本切换 M1** —— 每个版本的对局在独立子进程（版本模拟进程）运行，`data/versions/` 随发布包提供，`SP_VERSIONS`/`SP_VERSION_DEFAULT`/`SP_MAX_VERSION_HOSTS`。
- 插件：结算入口统一为 `server/sim/attack.js`；SDK `onHitBy/onHitOn/onDamagedOn`、`dealHPLose` 带 type 的语义；`addBuff` 伤判字段与 `reductionGroup`。

### 3.2 0.3.3（2026-10-25）— 修复

- 商店装备栏显示、第一期整备区互换、切换版本后图标缓存（多为客户端，服务器侧影响小）。

### 3.3 0.4.0（2026-11-15）— 规程赛季

- 新官方版本「规程·序列Ⅰ」(act3autochess@V3_1) 并设为大厅默认；单人改官方分级（极速/规程 1–20）。
- 37 名新干员、26 个盟约（含乌萨斯/伊比利亚/莱塔尼亚/聚合）、全部驻守特性、装备（含 5 对合成）、策略指令、新领袖（械/茧/鳍/矩兽）、新敌人组。
- **第 8 行改为 5 格装备区**；放不下的进暂存，休整期结束清空。
- 规程随机盟约规则（核心盟约分组/置灰、附加盟约置灰）、「选择自编」（每阶带入 0–2 名，所属核心盟约被禁不可选）。
- 插件可声明 `versions`（未声明仍只用于第二期下半）；0.3 插件在 0.4 照常可用（`appCompatible` / `APP_ALSO_RUNS`）。
- 服务器：多版本 `server/versions.js`（每版本 cs、数据、manifest、`/data/versions/<slug>/`、`/cs/<cs16>/…`）；content set 按版本拆分；match host 支持 kind `version`。
- 开服/稳定性：`server/workers/*` 模拟池（默认关闭）、`health/eventLoop.js`、`peerRelay.js`、`stateTransport.js` 状态增量广播（默认关闭）、`aiTakeover.js`、`SP_MAX_ONLINE`、关停超时。

---

## 4. 对 C# 移植的影响映射

### 4.1 Sim / 战斗（风险最高）

| 上游变化 | C# 对应 | 影响 |
|---|---|---|
| `sim/attack/*` 新增 10 文件（+976 行），`sim/damage.js` 删除（−674） | `Sim/Damage.cs`、`Battle.Combat.cs`、`Battle.Status.cs`、`EnemyFamily*.cs` | **大**：伤判管线重写，几乎所有伤害/护盾/闪避路径都要按新顺序重排 |
| `sim/battle/*` 15 文件（+475/−392），新增 `leaderHits.js` | `Battle.*.cs`、`CombatMetrics*.cs` | 中：首领伤害、攻击回合、动画冷却 |
| `kits/ops` 145 文件改动；新增 57 个 `ver-*.js` + 3 个 `op-*.js`（+6,526/−724） | `Kits/Tier*.cs`、`OpKits.cs` | **大（内容量最大）**：版本差异化 kit 查找 + 37 新干员 |
| `bonds/{regulation,lethania,timers}.js` 新增，`core.js`/`addon` 改动（+1,402/−570） | `Content/Bonds*.cs`、`BandBonds.cs` | 大：新盟约引擎与随机置灰 |
| `enemies/regulation.js`、`regulation-bosses.js`、`garrisons/regulation.js`（+2,391） | `Content/Enemies*.cs`、`GarrisonsBattle.cs`、`Bosses.cs` | 大：新敌人组/驻守/首领 |
| `items/battle.js`（+604/−207） | `Content/ContentItems.cs` | 中：装备战斗效果与 5 格区 |
| `sim/content/index.js`（+70/−515） | `SimContent.cs`、`Content.cs` | 中：按版本/charId 的内容注册与 kit 查找 |
| `devices.js`、`effects`、`waves` 等 | `Devices.cs`、`Battle.Events.cs` | 中 |

### 4.2 Match / 备战与 AI

| 上游变化 | C# 对应 | 影响 |
|---|---|---|
| `match/bot.js`（+3,011/−282） | `Ai.cs` | **大**：AI 策略框架、排练、买卖叠层 |
| 新增 `match/aiEconomy/aiPlan/botAdaptive/botBondGroups/botFormationCandidates/botIoleta*/botPrep/botStrategies/botStrategyContract/llmGate/llmRelease` | `Ai*.cs` | 大：AI 拆分与新策略 |
| `match/match/phases.js`、`prep.js`、`items.js`、`choices.js`、`spDraft.js` 等 | `Match/*` | 中：5 格装备区、自编 bring、策略命令 |
| 新增 `bandCommands/bandCommandEffects/bandProgress/itemProgress/leaderRank/showTags/player/commands` | `Match/*` | 中 |
| 删除/合并 `match/player/{conflict,rules,support}.js`、`match/{metaPack,battleOpts,reconChannel,reconPools,reconTrials}.js` | `MatchPlayer*`、`MatchMetaPack.cs`、`MatchBattleOpts` | 中：C# 模块仍在，但**上游 JS 参考已不存在**，需重新定位新归属 |

### 4.3 Server / 大厅 / HTTP / 数据

| 上游变化 | C# 对应 | 影响 |
|---|---|---|
| 新增 `server/versions.js`（290 行）、`data.js` 版本加载（`VERSION_DATA_FILES`/`versionDataDir`/`getVersionData`） | `Lobby.cs`、`ContentSets.cs`、`PackData.cs` | **大**：版本注册表、每版本 cs/数据/manifest |
| `lobby.js`（+950/−1,586）重写 | `Lobby.cs`（约 1,200 行） | **大**：版本投票、房间版本、默认版本、席位 |
| `http/config.js`（+136）、`static.js`（+123/−542）、`routes.js`（+48/−364） | `Boot.cs`、`StaticSite.cs`、`Wire.cs` | 大：`SP_VERSIONS`、`/data/versions/`、`/cs/…` |
| 新增 `workers/{pool,roomPool,simulation,memory}.js`、`health/eventLoop.js` | 无对应 | 中：默认关闭的扩展，可后置 |
| 新增 `peerRelay.js`、`stateTransport.js`、`aiTakeover.js` | `Peer.cs`（部分） | 中 |
| `index.js`（+156/−400） | `Program.cs` | 中：装配顺序变化 |

### 4.4 插件 / Mod 层（关键）

上游插件系统的改动是**向后兼容的小增量**，但会碰到 C# 的 manifest/cs 模块：

- `shared/plugins/manifest.js`：新增可选 `versions`（`PLUGIN_VERSIONS`）、`pluginSupportsVersion`（未声明 = 仅 act2）、`validPluginVersions`；`APP_VERSION` 改名、`appCompatible` + `APP_ALSO_RUNS`（0.3 的 `app` 范围在 0.4 可跑）；cosmetic 包上限 512 MB（`pluginByteLimit`）。
- `shared/plugins/identity.js`：`cs` 输入新增 `version` 字段（非默认版本）。
- `server/plugins/{contentSet,contentSets,registry,install,roomSets,pack,identity,officialUnitBuilder,forgeImport}.js` 改动。
- C# 对应：`Sim/Manifests.Plugin.cs`、`Manifests.Index.cs`、`PluginErrors.cs`、`Server/PackIndex.cs`、`ContentSets.cs`、`PluginInstall.cs`、`ContentSetBuilder.cs`、`PluginPolicy.cs`、`Studio*.cs`。
- **Forge 原生 mod 契约（`mods/<id>/mod.json`、`mod.lock.json`、`NativeMods/PackIndex`）在 0.4.0 没有 JS 参考**，只能继续以现有 C# 实现为准，重接新版 `lobby/index` 装配点。

### 4.5 数据层

- 默认数据可直接被现有 C# 加载器读取（`config.json` 字节相同、棋子/装备键数不变），但 8 个根 JSON 的数值有变动，**现有 parity 快照会大面积不一致**。
- 新版本数据需要：`DataVersion` 概念、`VERSION_DATA_FILES`（不含 `assets`）、按版本缓存、`versionDataDir` 路径规则。
- 规程内容（37 干员/26 盟约/驻守/敌人）主要在 `data/versions/act3autochess-v3_1/`，默认数据不加载。

---

## 5. 验证体系的影响

- 现有：617 个 `tools/*.mjs`、499 份 `reference/parity/*.dump.json`（37.4 MB）、80 套回归。
- **约 40 个 dump 脚本引用了上游已不存在的模块**（`shared/workshop.js` 18 个、`server/workshop.js` 12 个、`matchmaking.js` 3 个、`viewsDelta.js` 2 个，以及 `sim/damage.js`、`match/metaPack.js`、`modRegistry.js`、`match/match/battleOpts.js`、`shared/kitAuthoring.js`、`shared/behaviour.js` 各 1 个）。这些 dump 只能在 Forge 0.3.1 上继续生成。
- 引擎侧 dump 需要按 `--app <0.4.0>` 重新生成；`golden` 场景需增加 version 维度（上游 0.3.2 已给 golden/botbench 加 `--version`）。
- `smoke-native-mod`、`smoke-native-parity`、`smoke-forge`、`smoke-workshop-*` 依赖 `mods/`、`workshop/` 目录；上游包没有，验证时必须保留旧 app 或造夹具。
- 决策后（上游唯一基线）：这些 Forge dump 脚本与夹具**直接删除**，不再维护双基线；上游引擎 dump 全部按 0.4.0 重新生成一次。

---

## 6. 路线（2026-11-30 决策：上游唯一基线）

### P0 基线切换与 Forge 归档
- 完整解包 0.4.0（含 `node_modules`、`public/`、`data/versions/`）作为唯一 app 目录。
- 新建 `forge-legacy/`（位于 `src/` 之外，不进任何 `.csproj`），**移动**而非删除以下 C# 模块及其 parity/工具/夹具，并附一份 README 说明用途与将来做成 C# 插件的接口面：
  - 账号/工坊/语音/静态资源：`AccountsLane`、`AccountStore`、`BindTickets`、`WorkshopRoutes`、`WorkshopSet`、`VoiceCdn`、`AssetPack`、`LargeAssets`
  - Forge mod 目录面：`ModCatalog`、`ModRegistry`、`ModSets`（`NativeMods`、`PackIndex` 保留，作为可选扩展）
  - 其他：`MatchRecords`、`Notices`，以及 `AccountsParity` 等仅服务 Forge 的 parity 文件
- `Program.cs`、`Lobby.cs` 去掉上述接线；`PROTOCOL_VERSION` 2→1；座位回到官方 4；清理对应 `SP_*` 环境变量与路由。
- 验收：`dotnet build` 通过 → 启动 → 静态页/大厅/单人 act2 可跑；聚焦本批改动的 smoke。

**P0 归档清单（初版，移动后需去接线）**

| 类别 | C# 文件 | Program.cs 接缝 |
|---|---|---|
| 账号 | `AccountsLane`、`AccountStore`、`BindTickets`、`Scrypt` | 165-171、208-209、277-279 |
| 工坊 | `WorkshopRoutes`、`WorkshopSet` | 38、188-189 |
| 语音 | `VoiceCdn` | 125-127 |
| 静态资源 | `AssetPack`、`LargeAssets` | 152-155、337-379 |
| Forge mod 目录 | `ModCatalog`、`ModRegistry`、`ModSets` | 158-160、205 |
| 战绩/公告 | `MatchRecords`、`Notices` | 164、205 |

- **保留**：`NativeMods`（原生 mod 可选扩展）、`PackIndex`、`Traffic`、`Peer`（上游 WebSocket）、`Studio*`、`ZipRead/ZipWrite`。
- 协议：`Lobby.cs` 的 `ProtocolVersion = 2` 改为 1；`Lobby` 构造签名去掉 `records/mods/accountStore` 参数；座位上限按上游 4。
- 每个归档文件在 `forge-legacy/README.md` 里注明对应的旧 JS（如 `AccountsLane → server/accounts.js`），供将来做成 C# 插件。

### P1 上游服务器结构
- `server/versions.js`、`data.js` 多版本加载、`http/{config,static,routes,websocket}.js`、`lobby.js` 重写。
- content set 按版本、match host kind `version`（`SP_MATCH_HOST` process/worker 可后置）。
- 插件 `versions` 字段、`appCompatible`、cs 带 version（`Manifests.Plugin.cs`、`ContentSetBuilder.cs`）。
- 本批之后默认 act2 走新结构，非默认版本可暂不启用。

### P2 引擎规则增量（0.3.2/0.3.3）
- 伤害结算分阶段管线（`sim/attack/*`）→ `Damage.cs`/`Battle.Combat.cs`。
- 首领/敌人攻击技能占攻击回合、冷却从动画结束起算。
- 隐秘核心重抽、休整期发放时机、血珀/心虚设计师等修复。
- 验证：默认版本 golden 按上游同步改写（上游已改写其 golden，可直接对照）。

### P3 规程内容（最大头）
- act3 数据接入：37 干员 kit、26 盟约、驻守、敌人组、首领、装备与 5 格区、自编 bring。
- 默认数据 8 个 JSON 数值更新与新快照。

### 验证与工具
- 删除全部依赖 Forge 模块的 `dump-*.mjs`、smoke、fixtures（约 40 个脚本）。
- 其余 dump 对 0.4.0 重新生成一次；golden 增加 version 维度。
- `regression.ps1` 改为单一 app 路径，套件表随之缩减。

---

## 7. 风险与不要现在做的事

1. **P0 只做「归档 + 去接线 + 切协议」**：Forge C# 模块移动后先保证编译与默认 act2 可跑，不要在同一批里改伤害/内容规则。
2. **不要先做 P3（规程内容）**：P1 的版本/内容集结构是它和大厅的地基，先做会返工。
3. **不要一次性重生成全部 parity dump**：先删 Forge 专属脚本，再对剩余引擎模块按 P1/P2 的模块边界分批重建。
4. `shared/protocol.js`、`shared/constants.js` 的差异混有 Forge 分支改动（协议 2、座位上限、语音等），**不能当作上游变更直接照搬**；切上游时以新包为准逐项取舍。
5. 上游 `data/config.json` 字节相同是个好消息：默认版本的调参、经济、模式表可直接复用现有 C# 解析。
6. 旧 Forge app（`D:\Ark\...\app`）保留不删，作为归档模块将来做成插件时的行为参考；`forge-legacy/README` 需记录每个模块对应的旧 JS 文件。

---

## 8. 证据索引

- 新包版本/协议：`D:\Stronghold-Protocol\上游\v0.4.0\package.json`、`shared/constants.js`
- 版本注册表：`shared/versions.js`、`server/versions.js`、`server/data.js`
- 伤害结算：`server/sim/attack/*.js`（`index/calculation/effects/element/heal/health/hit/legacy/transfer`）
- 新内容：`server/sim/content/{bonds/regulation.js, bonds/lethania.js, enemies/regulation.js, garrisons/regulation.js, regulation-bosses.js, items/battle.js}`
- 多版本服务器：`server/index.js`、`server/http/config.js`、`server/lobby.js`、`server/match/host/*`
- 插件兼容：`shared/plugins/manifest.js`、`shared/plugins/identity.js`
- 现有 C# 对照：`src/Stronghold.Sim/Sim/{Damage.cs,Battle.Combat.cs,Ai.cs}`、`src/Stronghold.Server/{Lobby.cs,PackIndex.cs,NativeMods.cs,ContentSets.cs}`、`src/Stronghold.Sim/Sim/Manifests.Plugin.cs`
- 现有验证：`tools/`（617 个脚本）、`reference/parity/`（499 份 dump）、`artifacts/regression.ps1`
