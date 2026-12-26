# 缺失干员素材 dry-run

生成时间：2026-12-04 10:21:00

数据源：Kengxxiao/ArknightsGameData（名称 → charId）、yuanyan3060（头像/立绘/技能图标）、fexli（Spine），均经 gh-proxy。
“有/缺”指本机 0.4.1 安装的 `data/assets.json` 是否已有该角色条目；kit 指端口的 C# 注册表是否已有该 charId。

| 干员 | charId | 职业 | 本机素材 | C# kit | 头像 | 立绘 | 技能图标 | Spine | 预估体积 |
|---|---|---|---|---|---|---|---|---|---|
| 刻刀 | char_301_cutter | WARRIOR | 缺 | 缺 | 有(52KB +E2) | 有(106KB +E2) | 2/2 | 18 文件 / 2.3MB | 2.6MB |
| 火神 | char_163_hpsts | TANK | 缺 | 缺 | 有(42KB +E2) | 有(83KB +E2) | 2/2 | 18 文件 / 1.9MB | 2.2MB |
| 黑 | char_340_shwaz | SNIPER | 有 | 有 | 有(61KB +E2) | 有(117KB +E2) | 3/3 | 27 文件 / 4.7MB | 5.2MB |
| 刻俄柏 | char_2013_cerber | CASTER | 有 | 有 | 有(65KB +E2) | 有(124KB +E2) | 3/3 | 27 文件 / 4.7MB | 5.2MB |
| 维什戴尔 | char_1035_wisdel | SNIPER | 有 | 有 | 有(73KB +E2) | 有(144KB +E2) | 3/3 | 28 文件 / 15.4MB | 15.9MB |
| 予愿安洁莉娜 | char_1015_aglna2 | SPECIAL | 有 | 有 | 有(70KB +E2) | 有(130KB +E2) | 3/3 | 9 文件 / 2.8MB | 3.2MB |
| 珊比 | char_4235_thumpy | TANK | 有 | 有 | 有(58KB +E2) | 有(121KB +E2) | 3/3 | 9 文件 / 3.2MB | 3.6MB |
| 莱伊 | char_4117_ray | SNIPER | 有 | 有 | 有(55KB +E2) | 有(114KB +E2) | 3/3 | 27 文件 / 13.6MB | 14.0MB |
| 晓歌 | char_497_ctable | PIONEER | 缺 | 缺 | 有(51KB +E2) | 有(111KB +E2) | 2/2 | 27 文件 / 6.7MB | 7.1MB |
| 九色鹿 | char_4019_ncdeer | SUPPORT | 缺 | 缺 | 有(59KB +E2) | 有(122KB +E2) | 2/2 | 18 文件 / 3.6MB | 3.9MB |
| 白金 | char_204_platnm | SNIPER | 缺 | 缺 | 有(50KB +E2) | 有(104KB +E2) | 2/2 | 18 文件 / 2.5MB | 2.8MB |
| 谬因 | char_4229_aphris | CASTER | 有 | 有 | 有(59KB +E2) | 有(120KB +E2) | 3/3 | 9 文件 / 3.1MB | 3.6MB |
| 卡夫卡 | char_214_kafka | SPECIAL | 缺 | 缺 | 有(60KB +E2) | 有(119KB +E2) | 2/2 | 18 文件 / 2.9MB | 3.3MB |

合计预估：72.6MB（只算头像/立绘/技能图标/Spine，不含语音与特效）。

说明：Spine 体积按 fexli 仓库目录列表统计；实际导入时用 `tools/assets/atlas.mjs` 归一化 atlas、`skel.mjs` + `anim-roles.mjs` 解析动作。

复跑命令（会重新下载 gamedata 并探测远端）：

```powershell
node mods-src\stardust-1\asset-gap.mjs
```

## 本机备份检查

`data/backups.json` 里已有完整单位记录的 7 名（职业、形态、技能、天赋齐全，可直接组合出 chess 记录）：

黑、刻俄柏、维什戴尔、予愿安洁莉娜、珊比、莱伊、谬因

其余 6 名（刻刀、火神、晓歌、九色鹿、白金、卡夫卡）在本机 **没有素材、没有 kit、没有备份记录**。

另外：这 13 名在任何随包版本数据里都 **没有现成的 chess 记录**，所以即使素材齐全，也都要新建棋子记录。

## 建议顺序

### 第一批：7 名本机齐全（零下载）

黑 / 刻俄柏 / 维什戴尔 / 予愿安洁莉娜 / 珊比 / 莱伊 / 谬因

- 用 `backups.units` + 现有 assets + 现有 C# kit
- 新建普通/精锐 chess 记录，按文档设置阶级与羁绊
- 特质先接文档里能复用现有钩子的部分

### 第二批：6 名需要导入（约 20MB）

刻刀 / 火神 / 晓歌 / 九色鹿 / 白金 / 卡夫卡

- 按上表下载头像、立绘、Spine、技能图标（合计约 20MB）
- 从官方 gamedata 生成 chess 记录
- **需要新写 6 个 C# kit**（本机与上游都没有现成实现）

### 第三批：已有数据但不在棋池

泥岩、暴行、蜜莓、锡兰（可从根数据/act1 复制记录），以及 8 名「更改」干员的羁绊/特质。

### 单独处理：颂乐人偶 5 名

资源在工坊包 `D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app\workshop\ave-mujica`；需要移植 5 个 JS kit 与 Fever 系统，不能按普通干员处理。
