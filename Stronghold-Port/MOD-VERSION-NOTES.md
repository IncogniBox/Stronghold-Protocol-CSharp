# 「规程·序列Ⅰ（重返星尘）」独立版本 · 维护说明

> 记录日期：2026-12-04（2026-12-05 跟进上游 0.4.2）
> 适用：`D:\Stronghold-Protocol\上游\v0.4.2`（游戏本体）+ `D:\Stronghold-Protocol\工作区\Stronghold-Port`（C# 端口）

## 0. 0.4.2 跟进记录（2026-12-05）

- 本体：从 GitHub release 下载 `Stronghold-Protocol-v0.4.2-update.zip`，以 v0.4.1 为基座解压合成到 `上游\v0.4.2`；按 `UPDATE.json` 的删除清单做了哈希校验删除；**手工合成后删除了 `UPDATE.json`**（否则服务器启动会按 MANIFEST 校验 node_modules 并拒绝启动，这个仓库的本体不带 node_modules）。
- 官方版本：新增 `act3autochess@V3_1_1`（第三期下半，`versions/act3autochess-v3_1_1/`），`act3autochess@V3_1` 显示名改为「第三期上半」；`LOBBY_DEFAULT_VERSION` 改为 `act3autochess@V3_1_1`。
- 端口同步：`VersionRegistry.cs`（新增 V3_1_1、改名、LOBBY_DEFAULT）、`Manifests.cs`（官方 id 列表 + `PLUGIN_APP_VERSION`）、`Program.cs`/`Constants.App.cs`（0.4.2、默认本体路径）、`reference/app`（server/shared/data/public-js 镜像到 0.4.2）、`tools/*.mjs`（上游路径）。
- 行为移植：命令草稿链规则与 troop 轮次计数、bandProgress 0.4.2 全部分支、commandDisplay 进度不再按起始盟约过滤、`exile` 标记与眩晕、汲取者 lifesteal、骏鹰追加伤害 ADDITION、盟约 grant.type、多盟约售卖价、skgoat/swire/rosesa/lemuen/skadi2、vxunits 致命投掷形态、主题 token / themeOwnUi、版本表。
- 对拍：重新生成 `reference/parity` 基线（`versions.dump.json` 需单独跑 `node tools\dump-versions.mjs`，`parity.ps1` 的生成列表不含它），`PARITY OK`。
- 上游 0.4.2 新增的 3 个 op kit（莫菲丝 `char_4152_morphs` / 镜匠 `char_4169_caledo` / 截云 `char_4078_bdhkgt`）已移植到 `Kits042.cs` 并注册；构建 0 error、`PARITY OK`。
- **stardust-1 已跟进 0.4.2 基座修正**（2026-12-05）：
  - 官方干员池轮替：移除 矩 / 乌有，加入 镜匠 / 截云 / 诗怀雅；官方记录按 v3_1_1 替换，星尘自建干员（`chess_x_stardust_*`）原样保留；保留各棋子的 `status.equipLevel` 与 `module.level/active`。
  - 盟约：按 charId 对齐合并 20 名在役干员的 0.4.2 增删（如幽灵鲨 +不屈、黑键 −精准、海沫 −不屈 +技巧、星源 +奇迹）；六个自定义盟约成员 id 随轮替重映射，人数不变（5/9/7/2/10/4）。
  - 基座：`defaultBandId=band_takecare`、`defaultStartLp=24`；`waves.json` 补上 `h07_11` 的 `blockCnt` 修正；星极 2 合 1 的 `mergeCountOverrides` 从 `chess_char_2_19_a` 移到 `chess_char_2_18_a`。
  - 新增脚本 `mods-src/stardust-1/sync-042-base.mjs`；所有 `mods-src` 脚本的上游路径已改为 v0.4.2。重装/回滚备份在 `D:\Stronghold-Protocol\上游\backup\stardust-1-pre-rebase042`。

## 1. 它是什么

「规程·序列Ⅰ（重返星尘）」不是插件，而是一个**独立的游戏版本**：拥有自己的数据快照，在「游戏版本」对话框里与官方的「规程·序列Ⅰ」并列。

| 项 | 值 |
|---|---|
| 版本 id | `act3autochess@V3_1_stardust` |
| 显示名 | 规程·序列Ⅰ（重返星尘） |
| 数据目录 | `data/versions/stardust-1/`（相对游戏本体根） |
| 基座 | 官方 `act3autochess@V3_1`（0.4.2 起显示为「第三期上半」） |
| 赛季 / 家族 | `act3autochess` / `regulation` |
| 默认版本 | **仍是官方**（0.4.2 起为 `act3autochess@V3_1_1`），新版本需手动选择 |

创建时新版本与官方规程的差异只有 `config.json` 里的 `config.version.id`；0.4.2 之后 `stardust-1` 已按 `sync-042-base.mjs` 跟进了 `defaultBandId` / `defaultStartLp` / `waves.json`，并采用 v3_1_1 的干员池轮替与在役干员盟约修正。

---

## 2. 为什么要在意：注册表是代码，升级会被覆盖

数据目录不会被上游更新覆盖，但**版本注册表是代码**。以后把游戏本体升级到 0.4.2 / 0.5 时，下面三处会被新包覆盖或需要手工同步，忘了就会导致新版本从「游戏版本」列表里消失，甚至服务器启动时报警。

### 必须同步的 4 处

1. **游戏本体 `shared/versions.js`**（浏览器与工具共用）
   在 `VERSIONS` 末尾追加：

   ```js
   { id: 'act3autochess@V3_1_stardust', season: 'act3autochess', family: 'regulation', label: N_('规程·序列Ⅰ（重返星尘）'), roomModes: ['solo', 'coop'], dir: 'versions/stardust-1/' },
   ```

2. **游戏本体 `public/js/versions.js`**（版本对话框的时期行）
   `VERSION_PERIODS` 追加：

   ```js
   'act3autochess@V3_1_stardust': { half: 'derived', sub: 'V3_1', from: '2026-11-08', to: '2026-11-30' },
   ```

   `PERIOD_TEXT` 追加 `derived` 文案（已存在则跳过）：

   ```js
   derived: N_('本地序列·基于「卫戍协议·规程」{sub}（{from} – {to}）')
   ```

3. **C# 端口 `src/Stronghold.Sim/Sim/VersionRegistry.cs`**
   在 `VERSIONS` 末尾追加：

   ```csharp
   V("act3autochess@V3_1_stardust", "act3autochess", "regulation", "规程·序列Ⅰ（重返星尘）", "versions/stardust-1/"),
   ```

4. **数据目录 `data/versions/stardust-1/`**
   整目录复制进新游戏本体；不要把 mod 内容写进根 `data/` 或 `data/versions/act3autochess-v3_1/`。

### 还要重新生成的东西

- `reference/parity/versions.dump.json`：注册表变了，对拍基线必须重生成，否则 `PARITY` 会失败。

---

## 3. 升级后的操作清单

假设新版本仍是 0.4.x 结构：

0. **先备份**：把当前 `上游\<当前版本>\data\versions\stardust-1\` 整个目录复制到安全位置（替换本体前做，防止连同旧目录一起被删）。
1. 用新本体替换/新建 `D:\Stronghold-Protocol\上游\vX.Y.Z`（或把官方 update 包覆盖到旧本体副本上），确认官方版本目录存在。
2. **手工覆盖 update 包时删除根目录的 `UPDATE.json`**，否则服务器会按 MANIFEST 校验 node_modules（本仓库本体不含 node_modules）并拒绝启动。
3. 把备份的 `stardust-1/` 复制进新本体的 `data/versions/`。
4. 按上面的「必须同步的 4 处」补三处代码；若官方新增/改名了版本，同步 `VersionRegistry.cs`、`Manifests.cs`、`Program.cs`、`Constants.App.cs` 与 `reference/app`。
5. 重新生成对拍基线并跑对拍（**`dump-versions.mjs` 不在 `parity.ps1` 的生成列表里，要单独跑**）：

   ```powershell
   cd D:\Stronghold-Protocol\工作区\Stronghold-Port
   node tools\dump-versions.mjs
   .\tools\parity.ps1
   ```

5. 编译并启动：

   ```powershell
   dotnet build src\Stronghold.Server\Stronghold.Server.csproj -c Debug
   .\play.cmd -Port 3100
   ```

6. 核对版本已启用：

   ```powershell
   (Invoke-WebRequest http://127.0.0.1:3100/healthz -UseBasicParsing).Content
   ```

   `versions.enabled` 里应出现 `act3autochess@V3_1_stardust`，`versions.default` 为当时的官方大厅默认版本（0.4.2 为 `act3autochess@V3_1_1`）。

7. 浏览器里打开「游戏版本」，确认新行存在，选它创建一局独立模拟到第 1 回合整备板。

### 如果上游改了官方规程的数据

例如新版本把 `act3autochess@V3_1` 换成 `V3_2`，或规程数据本身有更新：

1. 以新的官方规程目录为基座，重新复制成 `data/versions/stardust-1/`。
2. 把 `config.json` 的 `config.version.id` 改成 `act3autochess@V3_1_stardust`（或按新基座改名，同时改三处注册表）。
3. 重新重放这个版本的 mod 改动（当前还没有 mod 内容，所以只有改 id 这一步）。
4. 更新 `VERSION_PERIODS` 的 `sub` / 日期与显示名。
5. 重跑第 3 节的步骤 4–7。

---

## 4. 硬约束（踩过的坑）

- **版本 id 不能带连字符**。前端 `shared/protocol.js` 的 `isVersionId` 正则是
  `^[a-z0-9]{1,32}(?:@[A-Za-z0-9_]{1,16})?$`；
  `stardust-1` 会被判为非法，点「开始模拟」时报 `invalid room.create: bad field version`。
  数据目录名可以带连字符（`versions/stardust-1/`），但 **id 不行**。
- **不要再用插件方式注册这个模式**。旧的 `plugins/stardust-1/` 已移到
  `plugins/_removed/stardust-1-*`；插件模式与独立版本会形成两个重复入口。
- **官方数据一个字节都不要改**。所有玩法改动只落在 `data/versions/stardust-1/`。
  校验方法（两目录逐文件哈希，预期只有 `config.json` 不同）：

  ```powershell
  $a='D:\Stronghold-Protocol\上游\v0.4.2\data\versions\act3autochess-v3_1'
  $b='D:\Stronghold-Protocol\上游\v0.4.2\data\versions\stardust-1'
  Get-ChildItem $a -Recurse -File | ForEach-Object {
    $rel=$_.FullName.Substring($a.Length+1); $pb=Join-Path $b $rel
    $h1=(Get-FileHash $_.FullName).Hash; $h2=(Get-FileHash $pb).Hash
    if($h1 -ne $h2){ "DIFF $rel" }
  }
  ```

- **默认版本保持官方**。若确实想默认进这个版本，设环境变量
  `SP_VERSION_DEFAULT=act3autochess@V3_1_stardust`，不要改 `LOBBY_DEFAULT_VERSION` 常量。

---

## 5. 相关文件索引

| 文件 | 作用 |
|---|---|
| `data/versions/stardust-1/` | 版本数据（唯一的 mod 落点） |
| `shared/versions.js` | 版本注册表（游戏本体，升级会覆盖） |
| `public/js/versions.js` | 版本对话框时期文案（游戏本体，升级会覆盖） |
| `src/Stronghold.Sim/Sim/VersionRegistry.cs` | C# 侧注册表 |
| `reference/parity/versions.dump.json` | 版本对拍基线 |
| `tools/dump-versions.mjs` | 重生成基线 |
| `tools/parity.ps1` | 全量对拍入口 |
| `play.cmd` | 一键启动服务器 |

---

## 6. 星尘版本的 mod 源文件与当前进度

mod 源文件不在游戏本体里，在端口仓库：

```
mods-src/stardust-1/
├─ bonds/
│  ├─ rimbillitonShip.json   雷姆必拓
│  ├─ columbiaShip.json      哥伦比亚
│  ├─ quassusShip.json       崩解
│  ├─ provokeShip.json       激发
│  └─ traderShip.json        调度员
└─ build.mjs                 把上面每个文件合并进星尘版本
```

合并命令：

```powershell
cd D:\Stronghold-Protocol\工作区\Stronghold-Port
node mods-src\stardust-1\build.mjs
```

它会写：版本的 `bonds.json` / `effects.json` / `config.json`（`activeBondIds`）/ `chess.json`（按阵营补成员羁绊），
以及根 `data/assets.json` 的盟约图标映射（只新增键，不改官方键）。合并后需重启服务器。

行为代码（每个盟约一个文件）：

```
src/Stronghold.Sim/Sim/Content/StardustBonds/
├─ StardustBonds.cs       注册入口（BondsCore.Install 调用）
├─ RimbillitonBond.cs     生命加成 + 最后上场减伤
├─ ColumbiaBond.cs        携带装备成员增伤
└─ QuassusBond.cs         物理易伤
```

当前状态（2026-12-04 第一批）：

| 盟约 | 数据 | 成员 | 已实现行为 | 待补 |
|---|---|---|---|---|
| 雷姆必拓 | 已并入 | 4（黑/予愿安洁莉娜/珊比/莱伊） | 生命 +(25+1×L)%、最后上场减伤 | 6 人档护盾 / 护盾消耗爆发 |
| 哥伦比亚 | 已并入 | 自动：`nationId=columbia` 的 17 名 | 装备成员伤害 ×(125+0.8×L)% | 源石辅助仪授予、效果范围扩大 |
| 崩解 | 已并入 | 3（黑/刻俄柏/维什戴尔） | 攻击力≥防御时物理易伤 | 物理伤害下限、3 人档防御削减/追加伤害 |
| 激发 | 已并入 | 1（维什戴尔） | 无（备战/元素侧机制） | 特殊地块、狂躁损伤、40 层延长 |
| 调度员 | 已并入 | 空（待名单） | 无（备战侧） | 售出特质 2/3 次、投资人计数 |
| 颂乐人偶 | 已并入 | 5（祥子/睦/初华/若麦/海铃） | 1–5 人档、成员效果、Fever（450 上限 / 20 秒）、颂乐音符穿透、Fever 音乐 | — |

注意：

- 成员是否吃到盟约效果由 **棋子的 `bonds` 数组**决定，不是只看盟约记录的 `members`。给一个新盟约加成员时，两处都要写（`build.mjs` 会同时处理，前提是 mod 文件里给了 `members`）。
- 空成员的盟约能在盟约面板看到，但永远无法激活；名单到位后改对应 mod 文件的 `members` 再跑一次 `build.mjs`。
- `data/assets.json` 是全局素材表，新盟约图标目前复用现有图标路径；这一步只影响显示，不影响官方玩法。
- 六个盟约图标已改为独立文件：`public/assets/bond/{rimbillitonShip,columbiaShip,quassusShip,provokeShip,traderShip,aveMujicaShip}.png`，
  并由 `build.mjs` 写入 `assets.bonds` 映射（`iconFile` 字段）。

---

## 6.1 第二批：工坊包干员导入 + 盟约战斗机制（2026-12-04）

脚本：

- `mods-src/stardust-1/add-pack-operators.mjs` —— 颂乐人偶 5 人 + 卡夫卡 / 刻刀 / 白金
- `mods-src/stardust-1/add-changed-operators.mjs` —— 寒芒克洛丝 / 莱恩哈特 / 断崖 / 松果
- `mods-src/stardust-1/add-vulcan.mjs` —— 火神（官方 character_table / skill_table 现场生成）
- `mods-src/stardust-1/adjust-modules.mjs` —— 按文档调整全部棋子的模组等级

已进版本（普通 + 精锐各一条）：

| 干员 | chessId 前缀 | 阶级 | 羁绊 |
|---|---|---|---|
| 丰川祥子 | `chess_x_stardust_4182oblvns` | 6 | 颂乐人偶、奇迹 |
| 若叶睦 | `chess_x_stardust_4183mortis` | 5 | 颂乐人偶、雷姆必拓、不屈 |
| 三角初华 | `chess_x_stardust_4184dolris` | 4 | 颂乐人偶、助力 |
| 祐天寺若麦 | `chess_x_stardust_4185amoris` | 2 | 颂乐人偶、灵巧 |
| 八幡海铃 | `chess_x_stardust_4186tmoris` | 3 | 颂乐人偶、叙拉古、独行 |
| 卡夫卡 | `chess_x_stardust_214kafka` | 2 | 哥伦比亚、突袭 |
| 刻刀 | `chess_x_stardust_301cutter` | 1 | 哥伦比亚、迅捷、崩解 |
| 火神 | `chess_x_stardust_163hpsts` | 2 | 崩解、坚守 |
| 娜斯提 | `chess_x_stardust_4212nasti` | 5 | 哥伦比亚、助力 |
| 白金 | `chess_x_stardust_204platnm` | 3 | 哥伦比亚、精准、独行 |
| 寒芒克洛丝 | `chess_x_stardust_1021kroos2` | 4 | （原羁绊）+ 雷姆必拓 |
| 莱恩哈特 | `chess_x_stardust_373lionhd` | 4 | （原羁绊）+ 雷姆必拓 |
| 断崖 | `chess_x_stardust_294ayer` | 3 | （原羁绊）+ 雷姆必拓 |
| 松果 | `chess_x_stardust_440pinecn` | 3 | （原羁绊）+ 哥伦比亚 |

素材：

- 颂乐人偶 5 人、卡夫卡 / 刻刀取自工坊包（`ave-mujica` / `columbia`）；
- 白金取自 Aceship/Arknight-Images（头像/立绘/Spine/技能图标），均已写入 `data/assets.json` 并放到 `public/assets/`。

技能 kit：

- `src/Stronghold.Sim/Sim/Kits/StardustKits.cs` 移植颂乐人偶 5 人的技能（若麦三/八连击、海铃五连击与恐惧领域、睦替身与凋亡损伤、初华治疗/鼓舞、祥子音符/双月）。
- 更改干员的新 id 指回同名官方 kit（克洛丝 / 莱恩哈特 / 断崖 / 松果）。

盟约战斗机制：

- 雷姆必拓 6 人档：护盾（每 5 秒 1 层、至多 2 层）、持盾攻击追加 150% 生命上限物理伤害、破盾八格 100% 生命上限法术 + 眩晕 2 秒。
- 崩解：物理伤害下限、3 人档防御削减与追加物理伤害。
- 激发：技能开启标记地块、敌方狂躁损伤、友方持续损伤/爆发减伤/攻击叠伤。
- 颂乐人偶：4 人档无视防御/法抗、5 人档效果翻倍、若麦/海铃/睦/祥子的成员效果；Fever（共享 450 上限、20 秒，五类充能来源与初华/五人乘数）、祥子颂乐音符穿透、Fever 期间 KiLLKiSS 20 秒片段（五人齐全人声 / 缺人伴奏）均已移植。
- 干员特质：霜叶、霍尔海雅、星极、锡兰、卡夫卡、刻刀（战斗内加层/护盾）。
- **所有星尘特质只在版本 id 为 `act3autochess@V3_1_stardust` 时安装**，官方版本的同名干员不再受影响。

备战侧已实现（`StardustBondsMeta.cs` + `MatchOperatorTraitsDispatch`）：

- 颂乐人偶 1 人：每回合首次出售 → 1 次免费刷新；2 人：休整期结束所有已激活盟约 +1 层；3 人：进入休整期 +1 资金；5 人：以上翻倍。
- 调度员：售出时类特质按 2/3 次重复触发（达到 100 层为 3 次），激活计数改为场上 + 整备区。
- 涤火杰西卡：休整期结束每携带 1 件装备 → 哥伦比亚 +3/+6 层。
- 霍尔海雅：获得装备时额外获得 1 件同阶级随机装备（每回合 1 次）。
- 娜斯提：获得时获得 1 件等于调度中心等级的随机装备（精锐为进阶装备）。
- 哥伦比亚 6 人档：进入休整期时获得 1 件随机阶级的进阶装备。

模组等级已按《重构模拟新增盟约干员》表调整（`adjust-modules.mjs`）：
1–3 阶普通 0 / 精锐 1；4–5 阶普通 1 / 精锐 2；6–7 阶普通 1 / 精锐 3，并同步 `module.level/active`。

新增策略与装备（本批）：

- 策略「开拓大地」（雷姆必拓，26 血）：首次激活雷姆必拓的当帧立即发放 1 名调度中心等级的精锐雷姆必拓干员（`StardustBondsMeta.KaituoActivate`，不延迟到休整期）。
- 策略「无忧梦呓」（颂乐人偶，21 血）：每回合首次获得颂乐人偶干员时，立即获得 1 位调度中心等级的随机干员。
- 装备「绿叶菜罐头」：受伤 -5%/-10%，变形同构体可授予雷姆必拓盟约。
- 装备「同行者」：无视 10%/20% 防御与法抗，变形同构体可授予哥伦比亚盟约。
- 装备「崩解源石」：造成伤害时使目标防御 -40/-60，至多 5 层。
- 装备「幸福在途」：已按需求移除（数据、效果与战斗实现均已删除）。
- 图标暂复用同类官方装备图，后续可替换为专属图标。

仍未完成（缺少文档 / 需要装备数据）：

- 哥伦比亚 3/6 人档的源石辅助仪与「进入休整期获得随机进阶装备」（新装备数据尚未建立）。
- 晓歌 / 九色鹿：当前设计文档未给出阶级与羁绊，暂不导入（素材已可从 Aceship 获取）。
- 激发（阈值 2）目前只有维什戴尔、调度员（阈值 3）目前只有可露希尔，现有文档没有给出其余成员，两个盟约暂时无法激活。
- 尚未建立：源石辅助仪（装备格 + 继承）、沙盘·α/β（装备时发放干员/装备）、策略「混沌本质」（哥伦比亚每 50 层发沙盘）；这些需要接入比赛层装备与发放接口。
- 刻刀在两份文档里阶级冲突（哥伦比亚文档 1 阶 / 附加盟约文档 3 阶），当前按 1 阶处理并同时挂上【崩解】。

验证：`dotnet build` 0 错误、`PARITY OK`；真实浏览器走通「重返星尘」版本到第 1 回合整备，无错误弹窗；新干员素材 HTTP 200。

---

## 7. 新增干员：第一批（7 名，已进游戏）

脚本：

- `mods-src/stardust-1/add-operators.mjs` —— 从 `data/backups.json` 的形态组合普通/精锐 chess 记录
- `mods-src/stardust-1/asset-gap.mjs` —— 缺失素材 dry-run（见 `ASSET-GAP-REPORT.md`）

已加入版本 `chess.json` 的棋子（普通 + 精锐各一条）：

| 干员 | chessId 前缀 | 阶级 | 羁绊 |
|---|---|---|---|
| 黑 | `chess_x_stardust_340shwaz` | 4 | 哥伦比亚、雷姆必拓、崩解 |
| 刻俄柏 | `chess_x_stardust_2013cerber` | 5 | 崩解、精准 |
| 维什戴尔 | `chess_x_stardust_1035wisdel` | 6 | 崩解、激发 |
| 予愿安洁莉娜 | `chess_x_stardust_1015aglna2` | 6 | 叙拉古、雷姆必拓、灵巧 |
| 珊比 | `chess_x_stardust_4235thumpy` | 4 | 雷姆必拓、坚守 |
| 莱伊 | `chess_x_stardust_4117ray` | 5 | 雷姆必拓、精准 |
| 谬因 | `chess_x_stardust_4229aphris` | 6 | 哥伦比亚、奥术 |

状态：

- 技能使用官方备份形态的默认技能（index 0），技能行为走端口已有的 C# kit
- 道具/卫戍为空；商店按阶级自然抽取
- 文档特质已接入 5 人（代码：[StardustTraits.cs](file:///D:/Stronghold-Protocol/工作区/Stronghold-Port/src/Stronghold.Sim/Sim/Content/StardustTraits/StardustTraits.cs)）：
  - 黑：开技能 → 周围四格干员已激活盟约 +2/+4（同盟约 12/24 上限）
  - 刻俄柏：击杀 → 崩解 +2/+4、精准 +1/+2（上限 16/32、8/16）
  - 珊比：雷姆必拓每 4/2 层，受伤 -0.1%
  - 予愿安洁莉娜：叙拉古+雷姆必拓每 100 层，攻击追加 50%/100% 伤害
  - 维什戴尔：部署时复制身前一格干员的第一/全部盟约（不改激活状态）
- 暂未接入：莱伊（复制身前一格“战斗中”特质）、谬因（哥伦比亚每 10/5 层，装备效果 +1%）

## 8. 第三批：策略 / 装备 / 两名干员（2026-12-04）

脚本：`mods-src/stardust-1/add-batch3.mjs`、`patch-ctable-ncdeer.mjs`。

### 策略（全部为盟约型策略，可在 BAND_DRAFT 选中）

| 策略 | 血量 | 使用 | 行为 |
|---|---|---|---|
| 混沌本质 | 24 | 点击，消耗 3 | 获得 1 件沙盘·α/β；每次购买哥伦比亚干员，指令消耗 -1；使用后重置为 3 |
| 无忧梦呓 | 22 | 拖拽己方干员，消耗 0 | 出售目标并获得 1 名颂乐人偶；冷却 = 获得干员阶级 |
| 蕈菇幻觉 | 20 | 拖拽己方干员，消耗 0 | 触发目标的 <售出时> 类特质 |
| 美梦成真 | 24 | 拖拽己方干员，消耗 1 | 下场战斗每次攻击同时伤害身前一格的敌我单位 |

指令行为在 `MatchBandCommandEffects.Plan` 中新增 4 个 case；美梦成真通过临时 mark 传入战斗输入，
由 `Unit.stardustSplash` + `StardustItems.InstallSplash` 结算。

### 装备

- **源石辅助仪**（6 阶，仅哥伦比亚授予）：装备格 +1/+2；`onPrepStart` 吸收并销毁持有者其余装备
  （博士投影 / 变形同构体除外），被吸收装备仍参与战斗。装备格计算见 `MatchPlayerItems.SlotCapWith`。
- **沙盘·α / β**（3 阶，装备时销毁）：α 获得 1/2 名不高于调度中心的哥伦比亚干员；β 获得 1/2 件随机装备。
- **绿叶菜罐头** 修正为「攻击额外造成目标生命上限 5%/8% 物理伤害」。
- **同行者** 修正为 9%/15%。
- 专属图标：源石辅助仪 / 沙盘·α / 沙盘·β / 同行者 / 绿叶菜罐头 已使用提供的图标
  （`mods-src/stardust-1/icons/` → `public/assets/item/stardust_*.png`，映射写入 `assets.items`）。

### 干员

- 新增：晓歌（2 阶，调度员）、九色鹿（4 阶，炎 + 调度员；休整期下一名购买 -1/-2，整备区生效）。
- 修正：若叶睦（+激发）、三角初华（聚合）、八幡海铃（迅捷）、祐天寺若麦（崩解）、刻刀（哥伦比亚+崩解）、
  白金（卡西米尔+调度员）、卡夫卡（3 阶、哥伦比亚+不屈）。
- 版本内所有模式的 `inactiveBondIds` 清空，卡西米尔/灵巧/奇迹/投资人/独行等盟约在星尘版本可用。
- 盟约名单按《新增干员》文档收窄（`restrict-bond-members.mjs`），文档未提到的干员已从对应盟约移除：
  颂乐人偶 5、雷姆必拓 9、崩解 7、激发 2、哥伦比亚 10、调度员 4。
  被移除的包括娜斯提（哥伦比亚）以及寒芒克洛丝/莱恩哈特/断崖（雷姆必拓）、松果（哥伦比亚）等旧批次成员。

### 校验

- `dotnet build src/Stronghold.Server`：0 错误。
- 全量对拍：`PARITY OK`。
- 真实浏览器（横屏 1582×804）：选中「重返星尘」→ 独立模拟 → 核心盟约颂乐人偶 → 策略列表可见
  「开拓大地 / 无忧梦呓 / 混沌本质 / 蕈菇幻觉 / 美梦成真」；选中「混沌本质」进入第 1 回合，
  第 3 回合资金足够时点击指令成功扣除 3 资金并提示「指令已使用」。

---

## 9. 第七批：自选编队加入莫菲丝（2026-12-16）

脚本：`mods-src/stardust-1/add-morphs.mjs`、`mods-src/stardust-1/fix-diy-slots.mjs`。

按需求「目前只作为自选编队干员」——不写 `chess.json`（不进商店、不做棋子），只补自选侧的四处数据：

| 数据 | 来源 | 内容 |
|---|---|---|
| `backups.units.char_4152_morphs` | 官方 `versions/act3autochess-v3_1_1/backups.json` | 6★ 术师·召唤（塑灵术师），三形态 `2/1/4/0`、`2/60/7/1`、`2/60/7/3`；莫菲丝证章 / 低语时光（SOC-X） |
| `backups.tokens.token_10073_morphs_ghost` | 同上 | 召唤物「卡尔顿」 |
| `backups.diy.operators` / `diy.ownedPool` | 同上 | 自选池从 59 人 → 60 人 |
| `Kitted.cs`（端口快照） | 上游 `server/sim/content/kits/index.js` 的 `KITTED_CHARS` | 127 → 128 个，补 `char_4152_morphs`（`op-morphs.js` 已由 `Kits042.cs` 移植） |

素材：`data/assets.json` 的 `chars` / `tokens` / `skills` / `modules` 官方 0.4.2 已带她的条目，
`public/assets/` 缺的只有召唤物战斗模型（公开素材源没有）——从官方客户端解包（工作区\解包\莫菲丝\spine\token）
装入 `public/assets/spine/token/token_10073_morphs_ghost/`（skel / atlas / png，`pma: false`）。

**顺带修掉的旧 bug**：`adjust-modules.mjs` 曾把 12 个自选位（`chess_char_{5,6}_diy{1..6}_{a,b}`）的
`status.equipLevel` 也按阶级改写（a 位 1、5 阶 b 位 2），而 `backups` 里所有干员只有 `2/1/4/0`、`2/60/7/1`、
`2/60/7/3` 三种形态；`shared/standIn.js` 的 `unitForm` 是精确匹配，于是**任何**自选干员都会被
`shared/diy.js` 判为 `no form for <slot>`、进房时被丢掉。`fix-diy-slots.mjs` 已把 18 条自选位状态恢复成
官方 v3_1_1 的 `2/1/4/0` / `2/60/7/1` / `2/60/7/3`，并在 `adjust-modules.mjs` 里跳过自选位，防重跑复发。

校验：

- `dotnet build src/Stronghold.Server`：0 错误。
- `shared/diy.js validateDiyPicks`：莫菲丝在 6 阶位（三技能，带/不带低语时光）与 5 阶位（二技能）均 `ok`，
  死芒等原有干员同样恢复合法。
- 真实浏览器（1582×804）：大厅版本「规程·序列Ⅰ（重返星尘）」→ 物资调配处 → 干员调配 → 自选编队 →
  6 阶第一个空位选择「莫菲丝」，确认后显示 `1 60 6★ 莫菲丝`，已选 1/12。

---

## 10. 第八批：跟进第三期下半（2026-12-16）

脚本：`mods-src/stardust-1/sync-v311.mjs`（幂等，`--dry` 只打印不写）。

做法是三方差分（上半 `v3_1` / 下半 `v3_1_1` / 星尘）：星尘某条 == 上半且下半不同 → 换成下半；
星尘与上下半都不同 → 星尘自改保留；下半新增 → 补上；下半删除但星尘仍在、且可能被星尘自建内容引用 → 保留不删。

| 文件 | 同步结果 |
|---|---|
| `waves` | 43 条（只换 BGM） |
| `stages` | 2 条（m09 / m12 权重 50→10） |
| `items` | 116 条（只重排 identifier；星尘自建 12 条保留） |
| `enemies` | 更新 25、补官方新增 2；官方移除的 3 条保留（`enemy_10196_ubba_2` 仍被星尘波次引用） |
| `garrisons` | 更新 96、补官方新增 26；官方移除的 16 条保留；星尘自建 74 条保留 |
| `effects` | 更新 12、补官方新增 3；官方移除 1 条保留；星尘自建 20 条保留 |
| `bands` | 更新 5（`band_bonus` 总血量 24→18、`band_pith` 赠送棋子换 id 等） |
| `bosses` | 16 条（血量上调，如 boss_1 普通 945600→1040160、深渊 3.94M→6.5M） |
| `choices` / `factions` | 各 1 / 2 条（选择池、CRITIC 名单） |
| `bonds` | 仅 `kjeragShip` 按下半重做；其余星尘自建成员保留 |
| `tokens` | 纸偶 / 爬行号 的 owners 修正回 `chess_char_3_23_*`（风丸）/ `chess_char_3_21_*`（凯瑟琳）；星尘重做的「小自在」保留 |

模组等级（维护者决定「全部改回官方」）：130 条官方棋子的 `status` 与 `module.level/active` 恢复下半值；
`config.economy.chessStatus` 同步恢复（普通 0、精锐 1、6 阶精锐 3）；星尘自建 56 个棋子里有 27 条按同一口径归一
（此前是「普通 1 / 精锐 2」，`status` 与 backups 形态对不上，现已全部可用）。`adjust-modules.mjs` 已停用。

保留不动的星尘自建内容：夕（`chess_char_6_17_a/b`，塑灵术师重做版）、9 名干员的自建羁绊成员、
56 个 `chess_x_stardust_*` 棋子、自建盟约 / 装备 / 策略 / 卫戍、`config` 的版本 id / 经济 / 模式 / bandDraft。

校验：同步后三方差分「停在上半」与「星尘缺」全为 0；全部棋子 `status` 都能在 `backups` 形态里找到（0 条不可用）；
夕与自建内容逐项仍在；召唤物 owners 与星尘棋子 id 对齐。

### 10.1 夕：基础范围与文案（2026-12-16）

- `dusk-range.mjs`：`chess_char_6_17_a/b` 的基础攻击范围从 `3-6`（9 格）改成与死芒一致 `3-1`（10 格）；
  技能范围（泼墨淋漓 4/5/4、写意胜形 3/4/4/4/3）不动。
- `dusk-text.mjs`：天赋按官方行文重排（两档统一，「；」分句、（）括注，去掉自造的技术性括注）；
  特性加 `<@ba.kw>` 关键词与 115% 标色；技能里的「眩晕」按官方改为 `<$ba.stun>晕眩</>`。
  天赋没有潜能数值，所以不加 `<@ba.talpu>`（官方天赋只给潜能变化上色）。
  同步写回 `operators/dusk.json`，下次 apply 不会回退旧文案。




