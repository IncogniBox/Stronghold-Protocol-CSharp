# Stronghold-Port 交接文档

> 更新于 2026-11-16，第 203 批（Spine 攻击片段从打击帧起播 + `clipPerAttack` 整遍播）
> + 第 204 批（敌方 `modelScale` / `modelScaleY` / `mirrorX`）+ 第 205 批（Disturb Origin / Anchor 片元）
> + 第 206 批（Disturb(CustomData) / Ram Disturb(CustomData) + 自定义顶点流）
> + 第 207 批（Ram / Mask / Rim / Flipbook / Multiply 片元，特效家族全部落地）
> + 第 208 批（棋盘主题的岛缘渐隐 `atlas.fade` / `fadeE`）+ 第 209 批（技能持姿自己的打击片段）
> + 第 210 批（插件特效的 Unity 层）+ 第 211 批（棋盘主题的飘雪 `snow`）。
> + 第 212 批（棋盘 lit 材质：主题图集 × 顶点 AO、法线 / 粗糙度 / 自发光、半球光 + 主光 + 线性雾 + 聚光压暗、
> 主题 mood 的 hemiSky / hemiGround / bgColor / keyIntensity、woodTint、玻璃窗格）
> + 第 213 批（地形覆盖层的四套动画材质：水 / 沼泽 / 活性源石 / 毒雾）
> + 第 214 批（门 / 终点盒的官方 prefab 网格 + 2 秒脉冲、场边青色光带）
> + 第 215 批（装置：箱子 / 土堆 / 灌木的盒投影、吹风的官方网格、射击台 + `trapMaterial`）
> + 第 216 批（漏怪闪光 `flashObjective`：最近目标格的终点盒 1.2 秒 `_Flash` 脉冲）
> + 第 217 批（编辑器手摆摆件 `stage.decor` 接到 Unity：board / wood / glow / mark 四个桶）。
> + 第 218 批（3D 战斗里的装置单位 `DeviceView`：箱子 / 炮台的真实盒、炮台头、命中抖动、碎裂收缩 +
> `crateBreak`、血条抬到盒顶；开战矩形内的静态箱子在开战时隐藏）。
> + 第 219 批（程序化部署 / 死亡兜底：`fx/arrivals.js` 的 `deploy` / `death`、`consumed` 单位不再放死亡粒子）。
> + 第 220 批（羁绊层数 / 赏金金币的屏幕弹出：`layer` / `bounty` 事件 → `FxPops`，同羁绊 0.8 秒合并）。
> + 第 221 批（敌人形态 `setForm`：`FORM` 剪辑组叠在 manifest 的 anims 上、`change` / `end` / `next` / `leave`
> 的时序、潜行驱动的 `STEALTH_FORMS`）。
> + 第 222 批（准备阶段 pen 的预览棋子：`VfxPen.LayoutPen` 的 X/Y + 敌人骨架 idle、朝左、只在准备阶段可见）。
> + 第 223 批（单位透明度链：出场淡入 / 死亡淡出尾巴 / 潜行 0.45，骨架走 `_Color.a` 属性块）。
> + 第 224 批（倒地干员：Die 停在最后一帧、留在场上、0.92 alpha + 灰色 tint、头顶重新部署环的进度弧）。
> + 第 225 批（重新部署环的文字：剩余秒数 / `DP` / `!`，世界空间 `TextMesh`，字号按环直径 0.44 定）。
> + 第 226 批（朝上干员倒地时换 Front 模型：`_wantsBack` 的「Back 没有 Die 就换层」）。
> + 第 227 批（推拉滑行：`displace` fx → `slideTo` 的匀速减速滑动，渲染时钟追上目标快照前先钉在原格）。
> + 第 228 批（飞行单位的悬浮：`FLY_HOVER = 1.3`、6/s 缓动，倒地 / 死亡尾巴外落地）。
> + 第 229 批（装置碎裂的材质淡出：`Port/BoardLitFade` 透明变体，按 `k` 写 `_Color.a`）。
> + 第 230 批（单位脚下的软边影子：贴地椭圆、`0.5 × alpha`，飞行单位的影子留在地面）。
> + 第 231 批（阶级小牌 tier chip：暗色 / 金色圆角牌 + 罗马数字，血条左侧）。
> + 第 232 批（召唤物骨架的实机确认：`/assets/spine/token/<id>` 单层 front、`WORLD_SCALE` 尺寸）。
> + 第 233 批（元素回路 `_updateElementBar`：血条下方元素圆盘 + 回填条，冷却中按元素 tint 回填、圆盘 0.45…1 脉动）。
> + 第 234 批（狼影 pips `_updateWolfPips`：血条下方一排菱形，前 `left` 枚点亮、其余压暗；元素量表排在它下面）。
> + 第 235 批（金币行 `_updateCoins`：金币图标 + `n/max` 金色数字，排在狼影下面）。
> + 第 236 批（SP 条 / 弹药格：`sp/spMax`、弹匣分隔线、满技力加色光晕；下方三行按 SP 条高度下移）。
> + 第 237 批（血条受伤残影 `hpGhost` + 负血池 `negFill`：掉血后浅色条 0.9·maxHp/秒回落，我执的伤害画红条）。
> + 第 238 批（阻挡标记 blockIcon：被阻挡的敌人在脚下画橙色箭头，按绘制朝向偏 ±0.34 格并镜像）。
> + 第 239 批（状态图标行 `_iconKeys`：血条上方最多 4 枚图标，23 种图标按 textures.js 的矢量重画）。
> + 第 240 批（弹药计数 / 能量行：`_updateAmmoCount` 的 `left/max` + `_updateEnergy` 的紫色球，设置默认关）。
> + 第 241 批（血条尺寸 / 可见性：常规 0.64 格、Boss 2.2 格，敌人满血不画血条、`NO_HP_BAR` 隐藏；
> 护盾整幅宽、阶级小牌跟血条 y，去掉旧的状态点）。
> + 第 242 批（受击闪光 `flash` + 冻结 / 寒冷 tint：dmg 事件把模型 tint 混向 `#ff8a80`，按 6/s 衰减）。
> + 第 243 批（骨架淡入 `swapT`：色块 / 头像按 5/s 淡出，骨架 alpha 同步淡入，1/5 秒后只留骨架）。
> + 第 244 批（敌人替身模型 `spineAliasOf`：本体只在本地客户端的敌人用替换骨架 + `ALIAS_TINT` 暖色乘色）
> + 第 245 批（元素圆盘的官方字形：神经靶心 / 侵蚀水滴 + 浪 / 灼燃火焰（内焰挖空）/ 凋亡眼形，敌人盘保持纯色）。
> + 第 246 批（棋盘的环境反射（`environmentMap` 的解析近似）+ 设备贴片的金属度贴图 `atlas.commonM`）。
> + 第 247 批（主光阴影贴图：`Port/BoardLit` 的 ForwardBase / ShadowCaster pass + `KeyLight3D`，投影 / 接收按 JS 的 cast 表）。
> + 第 248 批（屏幕弹出的图标：羁绊 `assets.bonds` 的图标 + 赏金金币贴图 + 0.9 倍加色光晕，标签右移 26px）。
> + 第 249 批（fxAtlas 的三帧：金币 48²（`$` 字形）/ 能量球 64² / 满技力光晕 128²，逐 stop 对齐 `textures.js`）。
> + 第 250 批（脚下的朝向楔形 `facingArrow`：fxAtlas 的 `chevron` 贴图 + 方向旋转 / 横向压扁 / 0.9 透明度）。
> + 第 251 批（金卡干员的精英光环 `aura`：加色 `glow`（#ffc94a）× `0.35 + 0.12·sin` 的呼吸）。
> + 第 252 批（朝向楔形的屏幕投影：3D 机位下用两次 `cam.project` 取方向与长度，`UP/DOWN` 按透视压短）。
> + 第 253 批（fxAtlas 的粒子帧：`soft` / `dot` / `ring` / `plus` / `shard` 按 stop / 多边形重画，`coin` 粒子用金币贴图）。
> + 第 254 批（fxAtlas 的 `spark` / `hex` / `chevron` 帧：四角星多边形、六边形内外描边 + 六枚方块、chevron 顶点）。
> + 第 255 批（fxAtlas 的 `streak` / `pillar` / `slash` 帧 + `glow` / `orb`；粒子按帧尺寸 × scale 换算像素，
> 矩形帧按 `rect / ppu` 归一，投射物拖尾 / 核心 / 锁环改用对应帧）。
> + 第 256 批（枪口闪光 `_muzzle`：tracer 的锥形火光 + 光晕、shell 再补烟；回环接住 `_catch` 的 flare；
> 粒子锚点 `anchorX` / `ay` 参与摆放，补 `muzzle` / `tracer` 帧）。
> + 第 257 批（fxAtlas 的 `shock` / `reticle` / `boomerang` 帧：锐环余波、锁环圈 + 刻度 + 括号、两段弯臂；
> 锁环改用 `reticle`、回环核心改用 `boomerang`）。
> + 第 258 批（fxAtlas 的 `flare` / `smoke` 帧：热核 + 4 长芒 + 4 短芒；14 团 `rng(77)` 径向烟）。
> + 第 259 批（屏幕弹出的光晕 / 标签：`tex.glow` × 0.9 的加色光晕、标签 26px 白色（金币色弹 0xffe066））。
> + 第 260 批（吹风装置的气流 streaks：`tiles.js _drawFlow` 的每格 3 条贴地短线，随时间流动 + 加色）。
> + 第 261 批（地块动画精灵 `tiles.js _buildAnim`：烟雾 / 海面 / 感染 / 沼泽 / 传送 / 门 / 终点的光斑，相位与偏移
> 取 `rng(4242)`，每帧按 `_clock` 摆位置 / 缩放 / 透明度）。
> + 第 262 批（门 / 终点格的线框盒 `tiles.js _drawBoxes` / `drawWireBox`：透明面 + 亮暗棱线 + 顶面描边 +
> 四角刻度 + 警告三角，漏怪闪光按格混色）。
> + 第 263 批（Boss 血条抖动 `units.js` sync 的 `shake = 0.25` + `_updateHud` 的 `sx = sin(t·90)·shake·10`
> 像素横移：血条 / 负血池 / 护盾 / SP 条 / 小牌 / 狼影 / 金币 / 能量 / 元素 / 弹药计数整行随动，
> 状态图标行与脚下标记按 JS 用未抖动的 `x`）。
> + 第 264 批（领袖固定朝向 + Boss HUD 侧移：`units.js` 的 `FIXED_FACING`（4 个领袖恒朝右，推拉也不翻面）与
> `BOSS_HUD_DX`（官邸领袖 `enemy_9021_acduml_2` 的 `_bossHudOffset.x = 1.4`，整条 HUD 挪到模型侧面，
> 状态图标行只跟锚点、不跟抖动））。
> + 第 265 批（程序化技能起手 / 常驻光环 `fx/rings.js skill`：金色光柱 + 白芯、胸口 flare/glow、shock/hex
> 两圈地面环、10 颗光点、光环淡入淡出与 0.3 秒一颗的上升光点；地面环改按 `tex` 选帧（此前 shock/hex
> 被当成 `mode` 传进去，永远画 ring 贴图）；官方技能特效没接手时才放程序化那层）。
> + 第 266 批（官方特效视图补 `down` / `layers` 两个字段：skillfx / talentfx / funnelfx 的「倒地收循环」与
> talentfx 的护盾层堆叠 `_layerLoops` 都读它们，此前 `down` 恒 false、`layers` 根本没写进视图）。
> + 第 267 批（官方特效视图补飞行悬浮 `hover`：wiring 的挂点 / 技能光环 / 弹道起点都按 `z + v.hover` 算，
> 此前视图恒 0，飞行单位的特效贴地；2D 模式仍是 0）。
> + 第 268 批（官方特效视图的 `anim` / `flags` 改取插值快照：skillfx 的敌人技能窗口按
> `v.anim === ANIM.SKILL` 开，此前读 `u.anim`（没有任何代码写过它）永远是 0，窗口永远开不出来）。
> + 第 269 批（官方特效视图的 `visFacing` 改用画出来的符号：敌人按速度、`FIXED_FACING` 的领袖恒朝右；
> 此前用 `Unit.facing`（部署朝向），敌人恒 +1）。
> + 第 270 批（官方特效视图的 `info` 改用完整 `Snapshot.UnitInfo`：`ownerId` / `form` / `dir` / `facing` /
> `diy` / `reconMentor` / `tokenSkill` 等都能读到；`spine` 仍保留特效索引用的键）。
> + 第 271 批（`spine.js _applyRoles` 的两处叠层：装备技能的独立剪辑组 `anims.skills[skillIndex]`（含敌人
> `cast` 事件换槽的 `setSkillSlot`，盐风主教 Skill_01..04）与快速敌人的 `anims.run` 移动循环
> （`units.js moveFast`：`stats.moveSpeed > 1`，猎狗pro 走 Run_Loop））。
> + 第 272 批（门 / 终点线框盒的棱线宽度按实际像素/格换算：`tiles.js drawWireBox` 的
> `lw = max(1.2, s·0.028)` px ÷ s，低分辨率下 1.2px 下限把线加粗；像素按 `SetViewport` 的设计高度归一）。
> + 第 273 批（部署 / 攻击范围高亮按 `tiles.js HL_STYLES` 配色并补每格描边：合法格 0x3ce08c fill 0.26
> line 0.9、范围格 0xff9c33 fill 0.30 line 0.85，内缩 0.05，描边 `max(1.5, s·0.035)` px）。
> + 第 274 批（渲染层收尾核对：`render/**` 的导函数逐个对照端口，确认在现有资源与架构内已无可移植目标；
> 剩余项均需缺失模型 / 字体资源、屏幕空间 HUD 架构或工坊文档流水线）。
> + 第 275 批（`stepOf` 补回 JS 的 `key` 参数：19 处 kit / 敌人能力调用改为 `KitShared.StepOf(key, value, fallback)`
> → `Steps.StepOf`，官方最小正值表现在真正生效（0.03 / 0.025 这类亚 tick 间隔不再被抬到一 tick）；
> 同时清掉 `Battle.Init` / `Lifecycle` / `Combat` / `Players` / `Deploy` / `Content` / `Choices` / `KitShared3`
> 里已经过时的「尚未移植」注释）。
> + 第 276 批（官方上限的**钳制函数**纠正：JS `bbCap(key)`（黑板表）被端口写成 `fieldCap(name)`（循环字段表）的
> 8 处全部改回 `Limits.BbCap`——锏 / 拉普兰德无人机的 `attack@cnt`、剑鱼 `cnt`、提丰 `attack@s3_max_hit_num`、
> 维什戴尔 `attack@times`、左乐 / 郁金香 `times`、飞行兵 `sp`、冲锋 `trig_cnt`；真言的溢出麻痹循环上限改回
> `Steps.BurstLimit(PALSY_MAX)`，`Limits.cs` 头部关于「服务端从不安装快照」的过时说明一并更正）。
> + 第 277 批（`official-bounds` 对拍扩容：`bounds.bb` / `bounds.caps.bb` 增加 kit / 敌人能力真正用作上限的黑板键
> （`cnt` / `times` / `sp` / `attack@times` / `attack@cnt` / `attack@s3_max_hit_num` /
> `rush.dlancer_t[trigger].trig_cnt`），`positiveMin` 增加 275 批补键的 7 个 interval 键；
> 基线显示这些键的 `bbCap` 多数大于 64（`times` 120、`sp` 350、`trig_cnt` 250…），
> 与旧的 `fieldCap` 恒 64 确实不同，改动由此被对拍锁住）。
> + 第 278 批（helper 去重与语义统一：业务侧 `Limits.BoundedCount` 改为委托 `PluginLimits.BoundedCount`
> （JS `Number()` 语义，bool → 1、单元素数组取首项、`null` → 0；此前走 `Json.Num` 会把 bool 当非数）；
> 娜斯提 S2 的 `80` / 锏【瞬息杀机】的 `64` / 九色鹿羁绊的 `DataBound(10000)` 三处硬编码改回
> `Steps.BurstLimit(8 / 1 / 10000)`；`Ai.cs` 的两次 `100` 与敌人族文件里的 `PLUGIN_TIMES_MAX = 100`
> 改用 `PluginLimits.PLUGIN_TIMES_MAX`）。
> + 第 279 批（tokens.js 收尾：`pieceSource` 补上 JS `tokenSources` 的 `ownVariant` 门禁（没有属于该主人的变体
> ⇒ 不是手牌，返回 null），并更正 `SkillSummons` / `TokenHolds` 里「手牌停靠尚未移植」的过时说明
> （`dockSkillSummons` / `deployDocked` / `releaseSkillSummon` 早已落地）；HUD 元素行注释里
> 「字形用纯色圆盘」「金币 / 能量行未移植」「SP 条尚未移植」三处也已过时，一并更新）。
> + 第 280 批（HUD 的 **1px 换算改用单位处的相机像素/格**：`units.js` 的 `s = p.s`（`cam.project(...)` 返回的
> 每格像素）现在由 `PortBoard3D.PixelsPerTile` 逐单位计算，`HUD_PX = 1/(s·0.58)`；血条 / SP 条 / 小牌 / 狼影 /
> 金币 / 能量 / 元素 / 状态图标 / 弹药格的行距与 Boss 抖动像素都按本单位 s 换算（此前固定 s≈50）。血条 / 护盾条
> 创建时烙进的 1px 边框仍用 `HUD_PAD = 0.034` 读取内部尺寸，避免与动态 s 混用；2D 正交仍用设计值 0.034。
> 3D 冒烟里远端 Boss 的 `hudShake` 偏移从 0.085 变成 0.116（屏幕上仍是 10px 幅度，世界坐标按该处 s 放大））。
> + 第 281 批（血条 / Boss 条的**尺寸**也按 s 重算：`bw = clamp(s·barWidth, 24, 96)`、`bh = clamp(s·0.075, 3, 7)`，
> Boss 用 2.2 / 0.12 与 260 / 12 的上限；只改 `hpbg` 的 scale，填充 / 残影 / 负血池 / 护盾条本来就从它反推。
> 护盾条的 y 改由 `SyncShield` 按当前 `bh` 每帧重排（此前只在挂骨架时算一次）。s 在 37.5…150 之间时
> 与旧的固定 0.64 / 2.2 格完全一致，只有远端小 s 被 24px 下限放宽时才有区别）。
> + 第 282 批（血条中心的 4px 下移：`units.js` 的 `let cy = y − 4`；锚点（头顶）按单位记录在 `_barAnchor`，
> 每帧写 `hpbg.y = 锚点 − 4px`（px 按该单位的 s），SP 条 / 小牌 / 狼影 / 金币 / 能量 / 元素 / 状态图标行本来就从
> `hpbg.y` 往下排，因此整条 HUD 一起下移；护盾条由 `SyncShield` 从 `hpbg.y` 重排）。
> + 第 283 批（阶级小牌按 `units.js` 收口：只在**干员**身上建（`!isEnemy && !isToken && kind !== 'device'`，
> 此前敌人 / 召唤物 / 装置也会画 rank 牌），牌高改为 `clamp(s·0.19, 11, 28)` 像素（此前固定 0.19 格，
> 远端小 s 时 JS 会被 11px 下限放大）；冒烟断言改成按该单位的 1px 反推期望 scale，`chip=I/0.134`）。
> + 第 284 批（状态图标尺寸改为 `clamp(s·0.26, 12, 26)` 像素：此前固定 0.26 格，远端小 s 时被 12px 下限放大；
> 图标间距仍是 2px、行距 3px，都由该单位的 1px 换算。冒烟新增「按 s 反推期望 scale」的精确断言）。
> + 第 285 批（元素圆盘直径改为 `clamp(s·0.15, 8, 15)` 像素（敌人 ×0.8）：此前固定 0.15 格，s 小于约 53 时
> JS 会被 8px 下限放大而端口偏小；行位 / 回填条仍按 1px 换算，冒烟加了圆盘直径的公式断言）。
> + 第 286 批（最后两处 HUD 常数：小牌在 SP 条出现时按 `cy + spH/2` 上抬（`SyncUnitChip` 改到 SP 条之后调用、
> 传入条高）；倒地重部署环直径改为 `clamp(s·0.42, 22, 52)` 像素（`DOWN_LOOK.size`），环内文字随根缩放同比）。
> + 第 287 批（装置血条按 `units.js` DeviceView 收口：只有掉血后才画（`alive && hp < maxHp − 0.5`）、
> 尺寸 `clamp(s·0.7, 24, 90)` / `clamp(s·0.06, 3, 6)`（s 取盒顶 + 0.35 处的像素/格）、
> 填充色炮台 `hpAlly` / 其余 `0xe0b877`；此前装置沿用普通单位的血条，满血也画、颜色是干员绿）。
> + 第 288 批（装置 HUD 的锚点高度改为「世界点投影」：标记本身摆到盒顶 + 0.35 的世界点上
> （JS 的 `cam.project(x, y, z + spec.height + 0.35)`），血条本地偏移归零；此前是沿相机上方向抬同样格数，
> 透视下比 JS 高约 `1/cos(俯角)`）。
> + 第 289 批（HUD 小行的像素夹取：狼影菱形 `clamp(s·0.1, 5, 9)`、金币图标 / 能量球 / 弹药计数
> `clamp(s·0.2, 10, 16)`；文字按 10px 标定随 size 同比缩放、行高也随 size 增长；此前固定 0.1 格 / 10px）。
> + 第 290 批（阻挡标记的箭头尺寸改为 `clamp(s·0.22, 9, 22)` 像素（此前固定 0.22 格），
> 冒烟加了按该单位 1px 反推的精确断言）。
> + 第 291 批（血条 / 护盾条的 1px 边框改为**逐单位**：`PortBoardView.SetBarMetrics` 记录内尺寸 bw/bh 与 pad，
> 底条 scale = bw + 2·pad；填充 / 残影 / 负血池 / 护盾 / SP / 小牌 / 狼影 / 金币 / 能量 / 元素 / 状态图标都改读
> 记录值，不再从 bg 的 localScale 反推创建时固定 0.034；JS 的边框恒为 1 CSS px）。
> + 第 292 批（兜底色块 / 头像的框色按 `units.js` 的 `_frameColor`：敌人按 rank（Boss / 精英 / 普通）、
> 冻结门冰蓝、金卡 `0xffc600`、其余 `TIER_COLORS[tier]`；此前敌人恒普通红、召唤物蓝、干员恒 mint）。
> + 第 293 批（兜底「钻石」按 `textures.js diamondTexture` 移植：160² 画布 + 16px 底部留白，外发光 / 暗底 /
> 头像 cover 裁进内菱形（冰晶、程序化字形两套兜底）/ 底部渐变阴影 / 7px 外框 + 2px 内亮线 + 金卡金线；
> 尺寸 `0.78` 格（Boss ×1.5）、贴图底边在脚上 0.08 格（160×176 画布，pivot 在底边）、
> `sin(t·2.4+bob)·0.03` 格的上下浮）。
> + 第 294 批（HUD 文字的描边：金币 / 能量 / 弹药计数（`#0b0f0e` 3px @16px 字）与重新部署环标签
> （6px @32px）用 8 向 `TextMesh` 副本近似，文字 / 透明度随主标签同步；此前内置字体没有描边）。
> + 第 295 批（光束 / 连线 / 火舌改画成**实心三角带**：`beams.js` 用 PIXI Graphics 的 `lineStyle` 描边，
> 端口此前是竖向软渐变的 `_bar` 精灵；现在是折线逐点法线（相邻两段取平均 = 斜接转折）+ 逐点像素/格换算的
> 三角带，火舌每段是平头四边形（JS 每段各自 `moveTo`/`lineTo`），顶点色带逐层透明度）。
> + 第 296 批（官方特效的 `groundZ` 透传：`PortWiringOfx.Spawn` 把 `WiringPlace.GroundZ` 写进 `FxPlace`，
> `PortWiringHandle.GroundZ` 的 setter/getter 直接读写 `FxEffect.groundZ`——wiring 的跟随 / `stick` / `held`
> 每帧都在写它，此前适配层整个丢掉，高台上的贴地特效因此不再按「贴地」排在单位后面（`FxEffect.Gather` 的
> `nearGround`））。
> + 第 297 批（陈 S3 龙剑气的**官方 trail**：`simfx.js _qiOfficial` 的 `chen3_skill_03_trail_01` 每个 caster 一条常驻实例，
> `chen3Wave` 事件（每 0.12 秒）把它按剑气最新位置 / 朝向重锚（`lead = min(0.12, 距上次事件) × 1.5` 外推），
> 0.5 秒没有事件由 track 自己收掉；程序化 `qi` 那层照旧画在下面）。
> + 第 298 批（官方特效的**坐标系边界收敛到表现层**：Sim 的 vfx 管线（`Prepare` 的 `camU` / `CameraBasis`、
> `FxEffect.Gather` 的 `nearGround`、`VfxGeom` 的四边形 / 网格 / 丝带）全程保持客户端战斗帧
> `(col−10, row−9, −height)`（与 JS 逐值对拍），`wiring` 句柄与 `FxPlace` 也不再换算；到渲染帧
> `(col, height, row)` 的统一换算搬进 `PortFxOfficialView` 写顶点时（位置 `(x+10, −z, y+9)`、方向 `(x, −z, y)`）。
> 此前只有 spawn 的落点转了一次、轴向 / `camU` / `nearGround` 仍是客户端帧，`view` 对齐的粒子四边形会与视线共面
> 退化成一条线（`accast_attack_01_hit` 一帧 22 个 quad 里 2 个投影面积 0）；现在隔离视图的冒烟断言
> `QuadsOnEdge == 0`、四边形包围盒落在渲染帧 `(9, 0.2, 9)`（客户端帧 `(-1, 0, 0)` 换算后的位置），
> 战场截图的红 / 血条像素也随之变化）。
> + 第 299 批（Spine 的**眩晕 / 冻结休息态**：`setBase('stun')` 是独立 mode，压过技能持姿与攻击窗口；
> `roles.stun` 有 loop 就先播 begin 再循环，没有就把骨架冻住（`spine.update(0)`）；离开眩晕时眩晕期间开始的
> 技能补播起手（`skillBeginPending` + `_skillLoopHeld`），否则回基础动作。倒地没有 Die 片段时按 `die()` 停在
> idle 第一帧（`timeScale = 0`），连 idle 都没有也冻住；换层 / 重建骨架保留冻结状态）。
> + 第 300 批（技能状态机的**起手 / 收尾窗口**：`setSkill(true)` 有 `begin` 先播一遍再排队（独立 `idle` 优先，
> 否则 `loop`）、没有 `begin` 也没有独立 `idle` 的瞬发技能把 `loop` 整遍播一次（至少 `SKILL_CLIP_MIN = 0.2` 秒）；
> `setSkill(false)` 在整遍播的窗口里先挂起（`skillEndPending`），否则播一次 `end` 并压住基础动作到窗口结束；
> 每帧 `UpdateSkillTimers` 负责两支时钟的落地（起手窗口走完 → `end` 或基础动作，收尾窗口走完 → 基础动作）。
> 换层 / 重建骨架时按 `units.js` 装载完的写法补一次 `setSkill(true)`）。
> + 第 301 批（`via == "attack"` 的技能也播 `begin` / `end`：`spine.js setSkill` 并不按 via 提前返回，
> 只有「整遍播 loop」那一支排除攻击类技能；数据里 33 条攻击类技能有 `begin`（其中 2 条还有独立 `idle`）。
> 攻击类技能不占技能持姿（`_skillHeld`），起手 / 收尾窗口只挡基础动作（复用 `_attackUntil`），攻击本体仍走攻击路径）。
> + 第 302 批（**攻击落地**按 `spine.js update` 的 `attack` 支：攻击不再预排下一条片段，窗口走完时按**当时**的
> 技能态重算——begin/loop/end 齐全的持姿技能回 `loop`；`hold: true` 回技能休息姿（自己的 `idle`，没有就 `loop`）；
> 技能有自己的 `idle`（`_skillIdle()`，判定含 `_attackClip() === sk`）就回那个 `idle`、不每次播 `end`；
> 否则播一次 `end`（技能 `end` 或 `anims.attack.end`，数据里 50 条攻击角色有 `Attack_End`）再排基础动作。
> `_idleName` / `_baseName` 也补齐（持姿技能 `loop`、技能 `idle` 优先、移动优先 `move.loop`）；没有 `begin` 但有独立
> `idle` 的技能进入站姿时也占 `_skillHeld`、攻击走技能角色。冒烟：技能态 `AttackRestProbe` 断言落地到
> `Skill_2_Idle`，关技能后普通攻击断言先播 `Attack_End` 再回 Idle）。
> + 第 303 批（**技能切到的攻击片段**：`spine.js _attackClip` 的 mode 分支 + `render/units.js` 注入的
> `skillAttackMode`（`render/skillAttack.js` → 已移植的 `VfxSkillAttack.SkillAttackMode`）。敌人 / 召唤物 / 装置一律
> `{preserve}`；索引里只有 `char_423_blemsh` 有已验证映射——S3 的模式键就是技能 `loop`（`Skill_3`，仍按技能角色落地）、
> S2 的模式键是 `Attack`（用 `anims.attack`，`dir === 'DOWN'` 时换成 `attackDown` 的 `Attack_Down`）。`_attackClip` 现在用
> `_skillFlag`（`skillOn`）而不是 `_skillHeld` 判定技能角色，与 JS 一致（瞬发技能的窗口里攻击也走技能角色）；
> `_skillIdle` / 技能结束落地都按同一条 mode 判定。冒烟：Blemishine 专场断言 S3 → `Skill_3`、S2 → `Attack`、
> S2+朝下 → `Attack_Down`）。
> + 第 304 批（**流形**（`token_10030_mlyss_wtrman`）的复制形态：`copy` fx（`{id, src}`）按原干员站位换成
> Melee / Range 的 A_* / B_* 剪辑组（`render/units.js copyFrom` → `manifold.js`）；分裂克隆没有 `copy` 事件，
> 由 `atk` 的 kind 反推（`_attackForm`：`none` = 近战 → Melee、别的非空 = 远程 → Range，`late = ∞` 跳过变更片段）；
> 近战被阻挡时 `_formSpec` 把 `attack` / `skill.loop` 换成 `combat` 循环（A_Combat / B_Combat）。
> 顺手修了**召唤物模型是变体**时的路径：`assets.tokens[*].spine.skel` 的文件名后缀不是 defId
> （`token_10030_mlyss_wtrman_ambienceSynesthesia_6`），现在按条目里的 skel 反推目录 / 名字。
> 冒烟：流形专场断言 `copy` 远程 → `Change_B` → `B_Idle`（`skill.loop = B_Attack`）、`AttackForm("none")` → `A_Idle`
> （`A_Attack`）、`AttackForm("bolt")` → `B_Idle`）。
> + 第 305 批（**流形 combat 覆盖的冒烟验证**：给流形挂一个占位挡位让 `UF.BLOCKED` 成立 → `AttackForm("none")`
> 后 `skill.loop` / 攻击片段都是 `A_Combat`；解除阻挡再走一次 → 回 `A_Attack`。这样 `_formSpec` 的 combat 分支
> 与 `_manifoldCombat` 的开关都有实机断言，不再只是代码路径）。
> + 第 306 批（**形态切换后的原地重摆** `spine.js syncFormPose`：正在攻击的按「同一打击帧相对位置」换到新剪辑组
> （`start = trackTime + hit新 − hit旧`，窗口按剩余部分重算）；眩晕按新剪辑组的 `stun` 或基础动作重摆（冻结保持）；
> 基础动作直接重放；技能起手 / 收尾 / 站姿不重摆。`units.js sync` 的潜行形态分支（`STEALTH_FORMS`）接上了它。
> 冒烟：假想敌：骨刺 隐匿时 `*_A` → 攻击中显形 → 片段立刻变 `Attack_B`，窗口结束后落在 `*_B`）。
> + 第 307 批（**漏怪淡出**：`render/app.js` 的 `leak` 分支只写 `v.alive = false; v.dying = v.dieDur = 0.25`，
> 不调 `die()`——模型停在当前剪辑上淡出 0.25 秒（尾巴 0.55 秒的更短窗口 ⇒ alpha 从 0.4545 线性归零）。
> 端口此前把漏怪当成普通死亡（`StartDie`：播 Die 片段并停留 `clamp(Die, 0.35…8) + 0.55` 秒），
> 现在按 `Unit.removeReason == "leak"` 走 `VANISH_FADE = 0.25`，不播 Die、不改剪辑。
> 冒烟：新刷一个敌人 → `Battle.Leak` → 断言窗口 0.25、剪辑不变且不是 `Die`、alpha 在 (0, 0.5) 内、10 帧内标记消失）。
> + 第 308 批（**离开快照的活单位淡出**：`b.snap.units` 只收 `alive && deployed && !hidden`，所以隐匿 / 未上场的
> 活单位会从快照里消失；`syncBattle` 的「left the snapshot」分支只写 `v.alive = false; v.dying = v.dieDur = 0.25`
> （不播 Die），回来时 JS 重建视图（`fadeIn = 0` 再淡入）。端口此前从 `Unit.alive` 反推，活着的 `hidden` 单位
> （如凯尔希 S3 的运输飞行 `unit.hidden = true`）一直画在场上。现在 `onField = alive && deployed && !hidden`：
> 离场走 `VANISH_FADE` 的 0.25 秒淡出、回场 `ReviveSpine` 并把 `_fade` 归零重新淡入；`visible` 也要求 `!hidden`）。
> + 第 309 批（**`onAttack` 的转身与攻击前冲**：`units.js onAttack` 在起手前做两件事——敌人按目标方向翻面
> （`|target.x − x| > 0.1`，`visFacing = dx < 0 ? -1 : 1`，`FIXED_FACING` 领袖仍恒朝右），以及记下朝目标的
> `lungeDir` + `lunge = 1`；`sync` 里没有骨架的单位沿该方向扑 `sin(lunge·π)·0.12` 格、按 5/s 衰减（根位置偏移，
> 影子 / `_viewPos` / HUD 仍用真实坐标）。端口此前两者都缺：站桩的敌人攻击身后的目标不会转身，缺模型的棋子也不会扑。
> 现在 `PlayUnitAttack(u, target)` 先做这两段（装置走 `DeviceView.onAttack`，不参与），`PortFx` 的 `atk` 分支把目标传进去。
> 冒烟：新刷敌人 + 右 / 左两个目标 → 断言 `SpineFacingOf` 分别为 +1 / −1、`LungeOf == 1`、装置不吃 lunge、0.6 秒后衰减为 0）。
> + 第 310 批（**漏怪的屏幕红色脉动**：`render/app.js` 的 `case 'leak'` 还会调 `fx.leak()`，即 `render/fx/zones.js` 的
> `leak() { this.vigT = 0.9 }`——全屏红幕 0.9 秒，alpha = `sin(vigT/0.9·π)·0.55`（`fx/system.js` 的 `vignette`）。
> 端口的 `FxSim` 只在 `lp`（`lpLoss`，领袖扣目标生命）这条 fx 上置 `VigT`，普通漏怪不会脉动。现在补上
> `FxSim.Leak()`，`PortFx` 的 `leak` 分支在闪终点盒之后调用它。
> 冒烟：漏怪后断言 `VigT > 0`，并在淡出窗口里跟踪 `VigAlpha` 峰值 > 0.3）。
> + 第 311 批（**Boss HUD 的屏幕横移**：`units.js` 的 HUD 是屏幕坐标（`hx = cam.project(x + hudDx, …).x`），
> 端口上一版取「`x` 与 `x+hudDx` 两次世界投影的差在相机右轴上的点积」——透视下漏掉了深度变化那一项，
> 而且忘了标记根节点的 **0.58 缩放**（`PortBoardView.UnitMarker` 的 HUD 本地单位约定），实际只挪了
> `1.4 × 0.58 ≈ 0.81` 格。现在按两次投影的**像素差** ÷ 该点「每本地单位的像素数」（`|screen(right) − screen(p0)| × 0.58`）
> 折算，锚点是精确的屏幕横移（1.4 格 ⇒ 本地 2.41）。冒烟：断言血条在屏幕上的 x == `x + hudDx` 那次投影的 x（±0.75px），
> 日志 `leader=2.41`）。
> + 第 312 批（**去掉模拟投射物的小黄点**：`SyncProjectiles` 早先按 `Battle.projectiles.list` 给每颗模拟投射物建了一个
> 0.16 格的小黄块（`proj_*`，贴相机旋转）。JS 的弹道只有两条来源——`render/fx/projectiles.js` 的程序化弹道
> （箭头 / 光弹 / 弹壳 + 枪口火 / 拖尾）与官方接线器的 prefab——客户端**不画**模拟器那份列表，所以端口是在真正的
> 弹道旁边多画了一颗黄点。现在只保留 `ProjectilesSeen` 计数（供冒烟），不再建物体；新开一场时清空已见 id 集合）。
> + 第 313 批（**死亡窗口隐藏整条 HUD**：`units.js` 的 `hud.alpha = down ? fadeIn : dying > 0 ? 0 : alpha`——死亡淡出
> 窗口里标记还在（播 Die / 淡出），但整条 HUD 全透明。端口此前把「标记可见」的 `visible`（含 Die 窗口）传给了所有
> HUD 行，于是小牌 / 狼影 / 金币 / 能量 / 元素 / 弹药计数 / 状态图标会在尸体上挂满整段 Die 窗口（最长 8.55 秒）。
> 现在单独算 `hudVisible = down || (alive && deployed && !hidden)` 传给这些行（血条 `showHp` 一并改用它）；
> 影子 / 阻挡箭头 / 朝向楔形 / 光环 / 上下浮仍用 `visible`（JS 里它们在 root 上，跟着根透明度走）。
> 冒烟：一个干员先断言小牌在画 → `alive = false` → 标记仍在、`ChipVisible` 为 false）。
> + 第 314 批（**相机飞行时长与缓动**：`render/app.js setCamera` 用 `CAMERA_MS = 750`（`render/app/tune.js`）+
> `easeInOutCubic`（`projection.js` 的 `easeInOutCubic`，早已移植）。端口此前是 `0.35` 秒 + smoothstep
> （`t²(3−2t)`）——飞行快一倍、曲线也不同。现在 `CAM_LERP_SECONDS = 0.75`，缓动改用 `Projection.EaseInOutCubic`，
> 新增 `CameraLerpT` / `CameraLerpEase` 探针。
> 冒烟：`BeginCameraLerp(prep 相机)` + `AdvanceCamera(0.375f)` → 进度正好 0.5、缓动值 = `easeInOutCubic(0.5) = 0.5`）。
> + 第 315 批（**每次上场都重新淡入**：`units.js onDeploy` 每次都 `fadeIn = 0`（并 `revive()` / 播 Start 片段），
> 不只是第一次出生；端口只在新建标记时从 0 开始淡入，`deploy` 事件只放出生特效（还被 `_deployedSeen` 去重）。
> 现在 `PortFx` 的 `deploy` 分支先调 `ResetUnitFade` 再走去重；重新部署 / 换位的干员会像 JS 一样再淡入一次
> （事件在 `SyncUnits` 之后消费，比 JS 晚一帧，同状态图标行）。
> 冒烟：等一个干员淡入到 1 → 补一条 `deploy` 事件 → 两帧后 `UnitAlpha < 0.5`）。
> + 第 316 批（**我方血条的低血量配色**：`units.js _updateHud` 里 `if (!this.isEnemy) this.hpFill.tint =
> k < 0.3 ? COLORS.hpAllyLow : COLORS.hpAlly`——我方掉到 30% 以下血条从绿 `0x5fe07a` 换成琥珀 `0xe8c547`。
> 端口只在建标记时定一次颜色（我方绿 / 敌方 `0xff4b3e`），低血量不变色。现在每帧按 `HpFillColor(u, hp, maxHp)` 写。
> 冒烟：给一个干员注入 20% / 90% 血 → 断言填充色分别是 `hpAllyLow` / `hpAlly`）。
> + 第 317 批（**倒地只剩重新部署环**：`units.js _updateHud` 的各行除了 `hud.alpha`（`down ? fadeIn : dying > 0 ? 0 : alpha`）
> 还有 `showBars = !prep && alive && kind !== 'item'`——倒地的干员 `alive = false`，所以血条 / SP / 小牌 / 状态图标
> 全都不画，只剩环。第 313 批的 `hudVisible` 把 `down` 也算进去了（读的是容器 alpha），倒地干员会带着血条和小牌。
> 现在 `hudVisible = alive && deployed && !hidden`（`showHp` 同一条件）。
> 冒烟：倒地专场补断言——`hpbg` 不显示、`ChipVisible` 为 false）。
> + 第 318 批（**Boss 血条配色 + 条自带的底 alpha**：`units.js _buildHud` 的
> `hpFill = bar(…, isEnemy ? (isBoss ? COLORS.hpBoss : COLORS.hpEnemy) : COLORS.hpAlly)`——Boss 用 `hpBoss`
> （`0xff2d55`），端口一律 `hpEnemy`；另外 `hpBg` / `spBg` 是 `bar(…, 0.85)`、`hpGhost` 0.9、`shieldBar` 0.95，
> 而端口的每帧 `SetAlpha` 只写单位透明度、把这些底 alpha 抹掉了；护盾还多了一条 JS 没有的暗底衬（`shbg`）。
> 现在 `HpFillColor` 认 Boss，`AlphaParts` 记下每根条创建时的 alpha 并乘在单位透明度上，SP 条底也用 0.85，
> 去掉 `shbg`、护盾只留 0.95 的细蓝条。
> 冒烟：Boss 条的底衬 alpha == `0.85 × UnitAlpha`、填充色 == `hpBoss`）。
> + 第 319 批（**单位脚底高度 `z`**：`units.js sync` 里 `floor = groundZ(s.x, s.y)`、`gz = isEnemy ? 0 : floor`，
> `this.z` 按 12/s 追 `zTarget`（首次直接落位，`setDown` 直接落位）；敌人恒在路面 0，我方 / 召唤物踩地块顶面，
> 换格（含倒地被摆到别的格）时高度缓动。端口此前所有单位都写死 `unitHeight = 0.12`，高台 / 半高台上的干员会陷进地块，
> 敌人也平白高了 0.12。现在每帧按快照位置取 `GroundZ`（没有官方棋盘时也退回字形高度）算 `z`，身体 / HUD 的
> 像素换算 / Boss HUD 侧移都用它；飞行敌人的影子按 `shadowZ`（`isEnemy && flying ? floor : null`）贴地块顶面、
> 同样 12/s，其余影子跟脚底同高（`shz = shadowZ ?? z`）；拾取用的身体投影也改用 `z + hover`）。
> 冒烟：新刷一只地面敌人 → `UnitZOf == 0`；召唤物在路面 z == 0；把召唤物挪到 `#` 高台（0.3）→ `zTarget == 0.3`、
> 半帧后 z 在 (0.02, 0.28)、随后到 0.3，再挪回路面回到 0）。
> + 第 320 批（**`fx: 'official'` 的官方 prefab**：`render/fx/kinds.js` 的 `official: { a: 'official', … }` →
> `simfx.js _officialFx` 按 `extra.key`（或 `extra.fx`）起一枚官方 prefab——循环、`important`、起在事件点（`pt`，
> 客户端战斗帧 `(x−10, y−9, −height)`），同一个 `id|key` 复用同一枚，`holdS`（默认 `spec.dur` = 6 秒、至少 0.2 秒）
> 到期由 track 收掉。端口此前在 `FxSim` 里把这个原型当「官方层不在纯逻辑内」直接 `break`，而 `PortFx` / 接线器都不看
> `official` 原型，于是工坊重构的「不息恶火」全屏火雨（`screen_bsnake`）整段不画。现在 `PortFx` 在程序化那层之前
> 处理：`_ofx` 开着且索引里有这个 key 就 spawn，`Sim.Time` 记窗口并在 track 里到期 `Stop`；官方层关着 / 没这个 key
> 就什么都不画（与原逻辑一致）。
> 冒烟：手发一条 `fx 'official'`（`common_shield_01`，`holdS = 0.3`）→ `OfficialSpawns` 增加、`OfficialHolds == 1`；
> 同 `id` 再发一次不会起第二枚；0.3 秒后（track 到期）`OfficialHolds == 0`）。
> + 第 321 批（**全屏叠层的两张贴图与混合**：`textures.js redVignette` 是 256² 的径向渐变
> `createRadialGradient(128,128,70 → 128,128,182)`、颜色 `rgba(255,40,30)`、alpha 0 → 0.9 **线性**——端口此前用
> `smoothstep(0.45, 1.05, r) × 0.9`，边中点被抬到 ≈0.88（JS ≈0.47）、四角过早饱和；现在按同一条渐变逐像素重画
> （内半径 70/128、外半径 182/128、线性插值）。另外 `fx/system.js` 的 `tintSprite.blendMode = ADD`（`flashScreen`
> 的全屏色脉冲是加色），端口走的是默认 alpha 混合；现在色脉冲用 `Port/Additive` 材质，红色暗角仍是普通 alpha
> （JS 的 `vignette` 没设 blendMode）。
> 冒烟：暗角贴图中心 alpha ≈ 0、边中点 ≈ 0.47（±0.06）、四角 ≈ 0.82（±0.06）；`Sim.FlashScreen` 后
> `TintOverlayAdditive == true`）。
> + 第 322 批（**地块闪烁的描边线宽**：`fx/zones.js` 的 `tileFlash` 用 PIXI Graphics 的
> `g.lineStyle(Math.max(1, p.s·0.03), f.tint, …)` 描多边形——线宽是**屏幕像素**、居中在边上（内外各半个线宽），
> 填充另算（`f.steady ? a : a·0.6`）。端口此前用一张 8% 格宽的「边框贴图」盖在整块地上：远端小 s 时边框比 JS 粗一倍、
> 近端又偏细，而且边框贴图中心的 6% alpha 在填充之上又叠了一层（JS 没有）。现在改成屏幕空间逐边四边形：
> 每条边沿外法线内外各 `lw/2`、两端各延长 `lw/2` 补角，四个角点再反投影到该格高度；
> `lw = max(1, ScaleAt(c,r,z)·0.03)`，边框 mesh 不再用贴图。
> 冒烟：`telegraph`（`tiles: true`）→ `TileFlashBorderVerts` 为 16 的倍数且 > 0、`TileFlashLineWidth ∈ [1, 8)` px）。
> + 第 323 批（**重新部署环的 `hudRings` 细节**：`textures.js hudRings` 的 `downDisc` 是半径 29.5 的**径向渐变**
> （`#121816` 0.92 → `#0a0e0d` 0.86 @0.8 → 0），轨道是 `rgba(12,16,15,0.72)` 的暗描边（线宽 9）+ 其上的
> `rgba(255,255,255,0.16)`（线宽 6.5），每帧进度弧也是「黑色 0.55 描边（线宽 9）+ 白色 6.5」两次描边再 tint。
> 端口此前是半径 21.5 的**纯色**盘、一条 20…32.5 的白色 alpha 带、单条 tint 弧——没有暗边，浅色地面上几乎看不见。
> 现在暗盘按两段渐变建（中心 / 0.8r / r 三圈顶点色）、轨道先暗后白、进度弧单独一个黑色 mesh（不随状态染色）。
> 另外倒计时文字改成 `ceil(left − 1e-6)`（JS 的写法，避免浮点误差把 2.0000001 秒显示成 3）。
> 冒烟：`DownRingArcEdgeVerts(upOp) > 0`）。
> + 第 324 批（**色块 / 头像的 tint 规则**：`units.js update` 里 `fallback.tint = down ? DOWN_LOOK.tint :
> flash > 0 ? mixTint(0xffffff, 0xff8a80, flash) : (FROZEN ? 0x9fd4ff : 0xffffff)`——与骨架那条
> （`baseTint` → 倒地 / 冻结 / 寒冷 → 闪红 `flash·0.8`）**不是同一条**：fallback 从纯白混色、用未乘 0.8 的 `flash`、
> 寒冷（COLD）不染、替身暖色也不进 fallback。端口此前把同一条 `tint` 写给了 block / icon，于是寒冷单位、替身敌人
> 的色块会被染色、受击红也偏淡。现在 fallback 单独算 `fbTint`（倒地灰优先于闪红）。
> 冒烟：冻结单位的 `UnitBlockTint` == `0x9fd4ff`（有残余 flash 时按白→红混）；`FlashUnit` 后 == `0xff8a80` 整色）。
> + 第 325 批（**战斗拾取的三个缺口**（`render/pick.js` + `render/app/pick.js`）：① 巨型单位（`enemies.json` 的
> `hitArea`，7 个领袖是 4.95×2.95）要能把地面命中矩形（`area`）和与矩形同宽的身体框（`body.hw`）交给
> `PickBattle`——端口只填了身体线，点到模型旁边（矩形里）选不中；② 倒地等再部署的干员在 JS 里仍可点选
> （`pickUnitOf`：`alive === false && !down` 才跳过），端口按 `!alive` 直接跳过；③ 同距排序用
> `unitDepthKey`（`-depth·100 + x·0.001`），端口是 `-y`（同格并列时无法按列分先后），且淡入 / 淡出到
> `alpha < 0.05` 的视图不该参与拾取。
> 现在 `PickAt` 对敌人填 `area` / `hw`、把 `_downPos` 当倒地单位的格、depth 用 `Proj.DepthOf`、
> 战斗里按 `UnitAlpha < 0.05` 跳过（准备阶段的棋子没有战斗 alpha，不做这条过滤）。
> 冒烟：领袖的地面矩形里（`x+2` 格）能选中它；倒地专场里点它的身体格能选中它；`PORT-PICK` 的选单位跳过淡入中的视图）。
> + 第 326 批（**护盾条在血条下方**：`units.js _updateHud` 的 `this.shieldBar.position.set(x0, cy - bh / 2 - 1)`——
> 护盾条贴在血条**下沿**（像素 1 的下边距），与血条同宽、高 `max(1.5, bh·0.35)`。端口从第 241 批起画在血条**上沿**
> （`hpY + bh/2 + pad`），盾条和 SP 条挤在同一侧，且与 JS 的读法相反。现在 `SyncShield` 与创建时的初始 y 都改为
> `hpY − bh/2 − pad`。
> 冒烟：给一个掉血敌人加 `shieldHits` 的 buff → `shfill` 可见、宽 == `bw`、高 == `max(1.5·pad, bh·0.35)`、
> y == `hpbg.y − bh/2 − pad`）。
> + 第 327 批（**主题飘雪整层跟着场地中心**：`scene.js _stepSnow` 里雪花位置是**局部坐标**
> （x ∈ ±16、行轴 ∈ ±12、高度 ∈ −14…−1），每帧把 `s.pts.position` 设到 `boardCenter`；端口把中心
> 烘进了顶点，着色器的回落又按 `fmod(row + 12, 24) − 12` 夹回 ±12，于是雪带落在世界行 −12…12，
> 棋盘北半（行 12…18）上方没有雪。现在顶点保持局部坐标、`ThemeSnow3D.localPosition = (cx, 0, cz)`，
> 着色器补上 `unity_ObjectToWorld`（原来只乘 V，对象的位移会被忽略）。顺带把雪花贴图
> `softTexture` 的透明度改成 JS 的**线性**径向渐变（中心 1 → 边缘 0；端口此前是 d²）。
> 冒烟：`ThemeSnow3D` 的 `localPosition == ((cols−1)/2, 0, (rows−1)/2)`、网格局部包围盒在
> ±16 / ±12 / −14…−1 内、软点贴图 (16,16)/(24,16)/(31,16) 的 alpha ≈ 1 / 0.5 / 0）。
> + 第 328 批（**画质切换 `setQuality`**：`scene.js setQuality(q)` 把 `renderer.shadowMap.enabled` 与
> `key.castShadow` 一起设成 `q !== 'low'`，值没变时返回 `false`。端口新增
> `PortBoard3D.SetShadows(boardRoot, on)`：找 `KeyLight3D`，`Soft` ↔ `None`，同值返回 `false`。
> 冒烟：关 → 真 / 光已 `None` / 再关 → 假；开 → 真 / 光已 `Soft` / 再开 → 假（原来直接改 `Light.shadows` 的两处也换成这个入口）。
> + 第 329 批（**官方场景包**：`board3d/load.js` 的 `loadScenePack` / `parseSceneChunks` / `sceneMaterialKey` /
> `mergeSceneChunks` / `sceneGroupRects` + `scene.js _buildScene`）。新 `PortScenePack` 读
> `assets/local/scene/<stage>/scene.json + scene.bin`（36 字节/顶点：位置 / uv / lightmap uv / i8 法线 / 颜色），
> 顶点与法线换成 Unity 的 (列, 高, 行) 并翻绕序；组矩形取 chunk bounds，`sceneGroupVisible` 按取景种类的分区
> （第 338 批起是 `boardArea`，此前硬编码 `AREAS.normal`）过滤 HIDDEN@n。`PortBoard3D.BuildScenePack` 按「材质 × lightmap 页」分桶、逐桶合并成一张网格，材质走新的
> `Port/BoardScene`（`sceneMaterial` 的非 PBS 分支：主图 × _Color、lightmap（`_LmScale` 的 range / 旧版读回）、
> 主光 N·L × lightmap.a、`_EMISSION`、聚光、cutout / blend 队列）；JS 里场景网格不投不收阴影，这里同样关掉。
> 水面 chunk 这一批只计数（材质下一批）。冒烟（m01）：7 张网格 / 25076 顶点 / 16841 三角形、保留 10 块跳过 7 块、
> cutout 2 + blend 1、最大桶 21758 顶点、lightmap 关键字与 8^(1/2.2) 的 `_LmScale`、主光方向/颜色、
> 离屏渲染 `port-scene.png` 的颜色数与非空亮度）。
> + 第 330 批（**官方场景的水面**：`materials.js waterMaterial` / `waterParams`）。`Port/BoardTerrain` 的水面分支
> 参数化（tiling / normalTiling / bumpScale / 水速 / 流速 / 焦散 tiling·speed·distortion / 高光指数 / 水色强度 /
> wet / alphaLift / 视向），默认值与 `WATER_DEFAULTS` 相同（程序化水面不变）；官方水面按 scene 记录覆盖，
> 缺字段用 `SCENE_WATER_DEFAULTS`，无 env 时增益用 `WATER_TUNING` 的无 env 档（sky ×0.22 / spec ×1.6 / caustics ×0.35），
> `_SunDir` 按 JS 同样把 z 取反再归一化，视向改成真实相机（棋盘坐标系）。`BuildScenePack` 现在把水面 chunk 也建成网格。
> 冒烟（m01）：水面 4 顶点 / `_Kind = 1` / deep-shallow 颜色 / tiling 0.45·0.562·0.55 / 水速 0.73·0.59、流速 0.1·0.07 /
> 焦散 0.47·(0.377×0.35) / 天空 0.767×0.22 / `_SpecPower = 0.975×128` / alphaLift 0.2 / 相机视向 / 太阳方向。
> + 第 331 批（**宿主接线**：`scene.js setScenePack` / `_buildScene` 的调用面）。`PortBattleHost` 建棋盘前先看
> `PortScenePack.Exists(stageId)`：有场景包的 stage 只建场景网格（`BuildScenePack` 顺带给出 `LastSceneGrid`），
> 程序化棋盘 / 底图 / 主题天空球 / 岛缘渐隐都不画（`OfficialBoard = false`、`GroundDrawn = false`、`Backdrop/Fade = 0`），
> 门 / 装置 / 地形覆盖层 / 光带 / 飘雪照旧；`TileCount` 按格网格现数（不是网格数），`WallFaces = 0`（岛缘在场景里）。
> 冒烟：`Port3DBattleSmoke` 的 m01 专场断言宿主走了场景分支（`OfficialBoard == false`、`TileCount > 0`、
> `LastSceneMeshes > 0`）；`Port3DSmoke` 断言 m01 有 / 演示关卡没有场景包）。
> + 第 332 批（**装置材质的主光跟场景**：`scene.js _buildDevices` 的 `const dir = this.official?.doc?.light?.dir`——
> 有官方场景时 `mat.platform` / `mat.crate` 的 `uLightDir` 用场景自己的光，没有时退回 `LIGHTING.key.dir`。
> 端口新增 `PortScenePack.LightDirOf(doc)`（棋盘系 → Unity (x, 高, 行) 再归一化，缺字段返回 false），
> `BuildDevices` 在造 `Port/BoardTrap` 材质时按 stageId 取场景光；场景材质也改用它（同一份解析）。
> 冒烟：m06 的射击台材质 `_LightDir == (0.36121, 0.81889, 0.44604)`（m06 scene.json 的 light.dir）。
> + 第 333 批（**远景地面**：`scene.js _buildBackground` 的共享平面）。原来端口把主题底图贴在崖底（y = −0.78）——
> JS 没有这块，而是把官方 `pPlane1`（100×100）按 `LIGHTING.bg.size / 100` 缩放后铺在高度 **−8**、中心在场地中心，
> 再按 `bgScale`（`tiles` × 地图放大量）把位置与 UV 一起放大，用 `MirroredRepeatWrapping` 铺成 N×N 块；
> 材质是 `unlitMaterial(BG, BG_LEVEL)`（`mood.bgColor ?? 0.713·0.8`），**吃线性雾**（near 17 / far 36）。
> 现在 `BuildBackground` 取代 `BuildGround`；主题有自己的背景球（`bgMesh`，如天镜阁）时按 JS 的 if/else 只画球。
> 冒烟：`Background3D` 的包围盒中心 (10, −8, 9)、边长 43.16×3，`bgScale == 3`。
> + 第 334 批（**官方场景的 `setStage` 尾巴**：`scene.js` 535-556 的三处分支）。
> ① 场景没有装置台板：`raised` / `raisedDecal`（水上平台 / 封印地面）仍由棋盘材质画，其余桶不画——
> `BuildOfficialBoard` 加 `slabsOnly` 参数，宿主在场景路径先调它再建场景网格；② `T.infection` 在
> `official` 时**不叠**（场景自己带那块地板）——`BuildTerrain` 加 `officialScene` 参数；③ 场景的
> `sceneWaterInfo(doc)` 记录会套到**棋盘自己的水面材质**上（`applyWaterMaterial(this.mat.water, …)`）——
> `PortScenePack.WaterInfo` + `ApplySceneWaterParams`，`BuildTerrain` 的 water 层按记录覆盖（视向也用相机）。
> 冒烟：`slabsOnly` 不产生 BoardAtlas/Wood/Glass/Decal/Pipe；m04（官方）不再画活性源石；
> m05 的官方水面材质 `_Wet.x = 0.08`、`_UseCameraView = 1`。
> + 第 335 批（**官方场景的战斗整场快照**）：`Port3DBattleSmoke` 的 m01 专场在 `Start()` 后多渲染一张
> `port-scene-battle.png`（场景网格 + 装置台板 + 单位 + HUD 一起），断言颜色数 ≥ 40、平均亮度 > 60；
> 另断言宿主的格网格存在且干员所在格（10, 4）在 `Board` 里。文档不给样张以外的断言。
> + 第 336 批（**画质 / 数字开关**：`render/app.js` 的 `settings`）。`PortBattleHost.quality`（high / medium / low）
> 由 `ApplyQuality()` 落到两处：`Fx.SetQuality`（`FxSimCtx.Quality` 的粒子 / 火花低档，Sim 早已移植）与
> `PortBoard3D.SetShadows`（low 关主光阴影）；`AttachSpine` 补上 `units.js _buildSpine` 的低画质门
> （`quality == 'low' && 敌人 && 非 Boss && 视图 > 90` 时不画骨架）。`PortFx` 另加
> `damageNumbers` / `officialDamageNumbers` 两个开关，进 `FxSimCtx`（默认开 / 关，与官方一致）。
> 冒烟：`quality = "low"` → 主光 `shadows == None`、`Fx.QualityNow == "low"`；改回 high 全部恢复。
> + 第 337 批（**设置「官方特效」档位**：`render/vfx/tier.js` + `vfx/system.js setTier`）。`settings.officialFx`
> 是 auto / off / lite / full：不可用 → off；off/lite/full 原样；auto 在桌面 = full（触屏 = lite）；且只有 3D 棋盘才跑
> （JS `board3d ? resolveOfficialFx(...) : 'off'`）。端口 `PortFxOfficialView` 加 `SetTier` / `Tier` / `Available` /
> 静态 `Resolve`（装配前设的档位存起来，`Init` 用它建 `OfficialFx`），宿主加 `officialFx` 字段并在 `ApplyQuality()`
> 里解析应用。冒烟：`Resolve` 的五条规则；准备阶段宿主的 off / full 真的换档。
> + 第 338 批（**官方场景的分区跟着取景种类走**：`render/app/view.js` 的 `boardArea` + `scene.js setArea`）。
> 之前 `PortBoard3D.BuildScenePack` 把分区硬编码成 `AREAS.normal`，boss / 联防场建错半场（boss 场缺 HIDDEN@3、
> 多出 HIDDEN@1）。现在 `PortScenePack.AreasFor(viewKind, layout)` 复刻 `boardArea`：`prep` / `pen` 用普通分区
> （含整备带），`normal` / `unite` 再切掉整备带（`r1 ≤ battle.normal.r1 + 1`），boss 族用 boss 分区；
> 分区还按 `Layouts.LayoutOf(stage)` 平移到大地图自己的窗口（`VfxBoardLayout.AreaFor` 早已对拍）。
> 宿主把场景网格放进 `SceneMeshes` 子节点、记下场景材质，`StartBattle()` 里取景种类变了就重建
> （`BuildSceneMeshes`：旧材质从 `PortBoardLit` 摘掉并销毁，避免每次换场重复登记），同时刷新 `Board` 网格。
> 冒烟：`PORT-3D` 断言 m01 的 `AreasFor`（prep=2 / normal/unite/boss=1）、normal 组集 = `{HIDDEN@1}`、
> unite 多出 HIDDEN@2（30196 顶点 > 25080）、boss 换成 HIDDEN@3（36713 顶点）；`PORT-3D-BATTLE` 用一场
> `kind=boss` + `stageId=act1autochess_m01` 的准备阶段宿主验证 `prep → boss` 的重建（组集与 `Board` 都换新）。
> + 第 339 批（**范围高亮的两种来源 + `spOverride`**）。范围预览此前一律用 `tiles.js HL_STYLES.range`
> （fill .30 / line .85）：JS 里准备阶段跟手牌 / 悬停格的旋转预览是 `ui/facingWheel.js FACING_STYLE`
> （0xff9c33 fill .36 line 1.0），选中单位 / 详情卡片是 `screens/game/marks.js SEL_RANGE`（fill .30 line .95）。
> `PortBoard3D` 拆成 `BuildFacingPreview` / `BuildRangePreview`，宿主的 `RefreshRangePreview` 走 facing、
> 新增 `RefreshUnitRange` 走 SEL_RANGE（快照键里带 f/s，切换会重建）。
> `spOverride`（`units.js setSpBar({ tint, fill })`，Fever 共用条）按 `_updateHud` 的 SP 段实现：
> 有限的 `fill` 接管分数、有限的 `tint` 接管填充色、替换期间不亮满技力光晕；宿主新增 `SetSpBar(id, spec)`。
> 冒烟：prep 范围命中 FACING_STYLE（.36 / 1.0）、`RefreshUnitRange` 命中 SEL_RANGE（.30 / .95）；
> SP 条替换成 .4 + 0xe0467a 后分数 / 颜色 / 光晕三项都对，清掉后回到按 sp / spMax 画。
> 逐批详细记录见
> `~/.trae-cn/memory/projects/-d-Ark--p2-12afdf14dcb07e58c647/20261112/topics.md`。
> + 第 340 批（**`fx/arrivals.js` 的对拍覆盖**）。FxSim 的端到端脚本此前只经过 `crate`（crateBreak），
> `deploy` / `death` / 屏幕弹出（`pop`）只有 Unity 冒烟。`tools/dump-fxsim.mjs` 的脚本追加
> `deploy(id=2)`、`death(id=3)`、两次 `pop`（`+2` 金色 / `狂怒` 蓝色，不带图标），`snap` 的 `pops`
> 从「个数」改成逐项 `[x, y, alpha, scale]`；`FxSimParity` 增加对应分支（`sim.Deploy` / `sim.Death` /
> `sim.Pops.Pop(label, tint, i, 1920, 1080)`）并输出同样的 pops 几何。`tools/parity.ps1` 全绿
> （`PARITY OK`），说明端口的上浮 / 淡入放大 / 尾段淡出与 JS 逐帧一致。
> + 第 341 批（**立绘 / 头像解析链**：`ui/portraitChain.js`）。JS 里立绘与头像的唯一解析口
> （换装 → 外观提供者 → 精确命中 / `_1`·`_2` 后缀 / hook → 干员回落；两类图共用同一批步骤），此前完全没移植。
> 新增 `Sim/PortraitChain.cs`：`PortraitEntry` / `PortraitUrlOf` / `AvatarUrlOf`、外观提供者的注册面
> （只允许一个、按 kind 提问、坏 mod 吞异常）、我的 / 别人的换装选择（`Set` / `Merge` / `owner` 的
> undefined · null · playerId 三态）、`OwnPicksVerdict`（adopt / push + 协议上界）、`AppearanceSpineFor`
> （`art.spine` 的 Front/Back 与 `.skel` 校验）、持久化口注入（`load` / `save`）与 `SetAppearanceFirst` 门控。
> 对拍：新 `tools/dump-portraitchain.mjs` 用固定顺序的脚本（解析 / 提供者 / 换装 / 判定 / 时装模型 / 持久化）
> 生成 `portraitchain.dump.json`，`PortraitChainParity.cs` 复算同一序列；`tools/parity.ps1` → `PARITY OK`。
> 注意：端口的**对局**图标仍走 `AssetUrls.ChessAvatarUrl`（JS 的 `units.js` 走 `assets.picture` + `info.skin`，
> 不是这条链）；这条链服务卡片 / 详情 / 结算，端口的 UI 尚未接线。
> + 第 342 批（**选秀公共态 `normalizeDraft`**：`ui/gameLogic/draft.js`）。此前只移植了 `normalizeSp`；
> `m.public.draft`（`{order, turn, picks, skips?}`）的归一化是新加的 `Draft.NormalizeDraft`：容错
> playerId / 索引两种 `turn`、对象 / 数组两种 `picks`（数组按 `order` 位置取人）、`skipsLeft` 优先于 `skips`、
> `done = 全员都有选择`；picks / skipsLeft 保持 JS `Map` 的插入顺序（`DraftState`）。
> 对拍：`dump-ui-phases.mjs` 的 `draftCases` 加 9 组（空 / 无 order / 两种 turn / 两种 picks / skips / 空 order），
> `UiPhasesParity` 输出 `{order, turnPid, picks, skipsLeft, done}`；`PARITY OK`。
> `normalizePersonalChoice` 仍缺 `shared/i18n.js` 的 `t()` 运行时（默认中文插值），留待语言包接线。
> + 第 343 批（**语言包文本侧 + 测试审计**：`shared/i18n.js` / `ui/testAudit.js`）。`Sim/I18n.cs` 从「只有
> msg / dn 两个构造器」扩成文本侧的全量：`format` 的占位符（`{name}` / 复数形式 / 数组按语言分隔符连接 /
> `{dn}` 名字解析，调用方没传的参数原样保留）、`parsePluralForms`（两段 plain / 命名形式 / 畸形 → null）、
> `pluralCategory`、列表分隔符、`t` / `tc` / `tName` 与 `setNameResolver` 的注入点。端口只注册源语言 zh
> （`t()` 恒返回 msgid 的插值结果），多语言注册表 / 词条包加载仍不在战斗移植范围内，`format` 的 lang 归一后
> 恒为 zh（与 JS 在「注册表只有源语言」时的行为一致）；`tName` 按 JS 的原样语言码比较（zh-TW 也走解析器）。
> `Sim/ErrText.cs`：`shared/constants.js` 的 `ERR_TEXT` 整表（53 个错误码 → 中文 msgid）+ `Has` / `Text`。
> `Sim/TestAudit.cs`：`ui/testAudit.js` 全量（`matchClock` / `newestFirst` / `explainTestDetail` /
> `testRefusalText` / `formatAuditLine`，detail 的 `kind|{json}` 解析失败回落空参数）。
> `Draft.NormalizePersonalChoice`（342 批留的尾巴）：只适配收件人当前 PREP 的私密选择（`kind='recon'` 走
> 重构决策，其余走教鞭 · 战术特训），复用 `NormalizeSp`，`SpState` 加 `id`；相位 / 玩家 / alive / round 的
> 门禁按 JS 严格相等（两边都缺 round 时仍然通过）。
> 对拍：新 `tools/dump-i18n.mjs`（33 组 format + 11 组复数形式 / 9 组类别 / 4 种语言分隔符 / t / tName +
> `ERR_TEXT` 整表逐键断言）、`tools/dump-testaudit.mjs`（时钟 13 / 倒序 4 / detail 14 / 拒绝 10 / 审计行 9），
> `dump-ui-phases.mjs` 追加 12 组 personalChoice；`PARITY OK` + 五门槛全绿。
> + 第 344 批（**测试面板几何**：`ui/testDock.js`）。`Sim/TestDock.cs`：`DOCK_REM` / `DOCK_POS_KEY`、
> `remOf`（`clamp(40, min(w/19.2, h/10.8), 240)`）、`dockMetricsFromStyle`（读 `--dock-*`，parseFloat 语义，
> 缺失 / 抛错 / 非数保留 fallback）、`dockHome`（页宽 ≤720 走手机顶部抽屉，否则按 rem 与 28vw 定盒）、
> `dockObstacles`（顶栏 / 队伍 / 盟约 / 手牌 / 准备按钮 / 商店 / 资金七个盒子）、`rectAreaOverlap`、
> `clampDock`，以及 `readDockPos` / `writeDockPos`（存储口注入；坏 JSON / 抛错 / 非有限点按 JS 回落）。
> 两处易错点按原样保留：`Number(null)` = 0 与「缺键」undefined 的差别用 `MemberNum` 区分（rects / pos / 存储
> 三处都要），`Number()` 与 `parseFloat()` 是两套语义（前者不认 `'2rem'`）。
> 对拍：新 `tools/dump-testdock.mjs`（12 组尺寸 × rem/home/obstacles、5 组样式、7 组矩形、8 组钳制、
> 10 组读取、9 组写入），`PARITY OK` + 五门槛全绿。
> + 第 345 批（**本机对局统计**：`ui/stats.js`）。新增 `Sim/Stats.cs` + `Sim/JsJson.cs`（按插入顺序复刻
> `JSON.stringify`，`c.` 内容 id 与存储预算依赖它）。记录形状：内容集 `contentOf` / 视觉集 `vsOf`、`fnv1a` 去重 id、
> `normalizeRecord` 的严格模式（玩家行 / 阵容 / 盟约上界，`c.` 内容 id 落在缺 id 的记录上）、v1→v2 迁移链、
> `compactRecord` / `fitToBudget` / `highestBondRecord`。记录流程：`loadStats` / `saveStats`（存储口
> `StatsStorage` 注入、坏值挪 `.damaged`、配额减半重试）、`buildRecord` / `buildQuitRecord`、
> `observeMatch` / `installStatsRecorder`、`recordToResult`、`appendRecord` / `mergeStats` / `importStats`
> （坏文件 / 新版本抛 `StatsException.code`）/ `exportStats`（`exportedAt` 由宿主传入）。聚合：`selfRowOf` /
> `roundsOf` / `countsTowardStats`、`strategyBadgeIds`、`aggregateStats`（两档 modded）、`trophyMedalOf`、
> `bondMemberChess`。存储 / 时间全部由宿主注入，端口不碰 `localStorage` / `Date`。
> 对拍：新 `tools/dump-ui-stats.mjs`（内容集、id、归一化、迁移、35 条生成记录的 fit / peak、9 组 load、5 组 save、
> 6 组 build、9 组 observe + install、7 组 quit、5 组 result、5 组 append、4 组 merge、6 组 import、导出、徽章、
> 两档聚合、奖杯、盟约成员）。导出用例把 `Date` 临时钉在固定时刻，`exportedAt` 才可对拍；`PARITY OK` + 五门槛全绿。
> + 第 346 批（**详情卡数值块**：`ui/detailPanel.js` + `ui/loadoutStats.js`）。新增 `Sim/DetailPanel.cs`：
> `RANGE_FIT` / `rangeGridStyle`（超出 6×7 时按框缩格）、`cardRangeGrid`（实时 `range` → 配置记录的攻击范围 →
> 棋子自己的网格）、`statTone`（实时值对基础的 up / down，含 interval / res / moveSpeed 容差）、`liveStat`
> （值 / 色调 / 差值小字 / 「基础 …」提示）、`traitText`（普通读 `descRaw`·`desc`，精锐走 `fullTraitText`）、
> `chessTalents`（有名字且未隐藏）。`Sim/LoadoutStats.cs`：`statsPreview`（普通 / 精锐的实际记录、特性与天赋；
> 技能与模组复用 `UiLoadout.ChessLoadout`，潜能 / 练度走 `ops`）。
> 这两个模块顶层依赖缺失的 vendor/preact 组件与 data.js：新 `tools/detailpanel-stub-loader.mjs` 只替换导入
> （`tools/stub-ui-detailpanel.mjs`），纯逻辑仍取自原文件。对拍：新 `tools/dump-ui-detailpanel.mjs`
> （8 组小地图样式、8 组范围网格、16 组色调、12 组实时数值、10 组特性文本、4 组天赋、8 组 statsPreview）；
> `PARITY OK` + 五门槛全绿。
> + 第 347 批（**UI 纯逻辑杂项**：`ui/ticker.js` / `ui/screenFit.js` / `ui/trophies.js` / `ui/notices.js`）。
> 新增 `Sim/Ticker.cs`：广播条排队规则（`tickerLineLive` 的跨回合 BOSS_HIT 过滤、`tickerSupersedes` 同玩家
> 同回合顶替、按 priority 插队 / 同级先到先播、超长丢最低优先级里最旧的一条、换回合清理、取下一行）。
> `Sim/ScreenFit.cs`：四边像素偏移的 `SanitizeFit`（Math.round + ±100 钳制）、`SliderOf` / `PxOf`
> （50 = 不变、2px 一步）。`Sim/Trophies.cs`：`MEDAL_STEPS` / `TrophyLevel`（官方 medals 优先，内置 0/10/30/60/100）。
> `Sim/NoticeView.cs`：`noticesView` 的展示视图（8 条公告 / 12 章 / 40 项、空白折叠、超长丢弃、只认 https 链接、
> 鸣谢按 `name|url` 去重）。四个模块的顶层依赖由 `tools/detailpanel-stub-loader.mjs` 兜住（补 `useData` /
> `Modal` / `createStore.subscribe`）。对拍：新 `tools/dump-ui-ticker.mjs`（8 存活 / 8 顶替 / 8 入队 / 1 上限 /
> 5 清理 / 5 取下）与 `tools/dump-ui-misc.mjs`（8 适配 / 9 滑杆 / 7 反算 / 17 奖杯等级 / 12 公告体）；
> `PARITY OK` + 五门槛全绿。
> + 第 348 批（**赛前 / 对局里的小纯逻辑**：`ui/matchChrome.js` / `ui/matchFlow.js` / `ui/downedPlate.js` /
> `ui/protocolBoot.js` / `ui/offerOverlay.js`）。`Sim/MatchChrome.cs`：退出对话框两段文案（`EXIT_TEXT`）与
> `awayEnds`（对局状态被清掉 / 结算到达 → 暂离标记结束）；`Sim/MatchFlow.cs`：`searchClock`（`Ns` / `M:SS`，
> 负数归零）；`Sim/DownedPlate.cs`：`downedDue`（自己刚倒下且队友还有人活着）；`Sim/ProtocolBoot.cs`：
> `BOOT_LEAVE_MS` 与 `bootLayout`（1 人居中、2–6 人左右两列交错、5–6 人整列上移 83）；`Sim/OfferOverlay.cs`：
> `offerSeat` / `offerPickable` / `offerBlocksPrep` / `offerVisible`。stub loader 扩到这五个模块（补 `actions` /
> `store` / `net` / `toastError` / `holdBlob` / `spTap` / `PlayerAvatar` 等）。
> 对拍：`tools/dump-ui-misc.mjs` 追加 7 组 awayEnds、12 组时钟、10 组 bootLayout、8 组 downedDue、
> 4 / 6 / 5 / 8 组 offer 助手；`PARITY OK` + 五门槛全绿。
> + 第 349 批（**测试面板的三个私有助手**：`ui/testConsole.js` 的 `num` / `shopSlots` / `ownedTokenIds`）。
> `Sim/TestConsole.cs`：整数输入（只有 `^-?\d+$` 的字符串才算数，别的一律 null）、`chess:id,item:id` → 商店位
> （`:` 位置 ≤ 0、未知 kind、空 id 都算坏文本 → null）、房主已有干员的可放置召唤物（`kind === 'summon'`、
> `placeable === true`、按 id 去重；`data` 由宿主注入）。三个函数在原文件里是私有的：dump 按名字截出源码 +
> `data` 桩求值。对拍：新 `tools/dump-testconsole.mjs`（16 组整数 / 16 组商店文本 / 9 组持有）→
> `PARITY OK` + 五门槛全绿。
> + 第 350 批（**加载提示清单**：`ui/matchFlow.js` 的 `tipList`）。`Sim/MatchFlow.cs`：`FALLBACK_TIPS`（4 条内置，
> 走 `t()` 翻译）；config.tips 只收非空字符串、对象取 `.tip`，一条都没有才回落到内置。config 由宿主注入；
> 对拍在 `dump-ui-misc.mjs` 里用 stub 的 `setConfig` 逐例注入（8 组：缺 tips / 空数组 / 字符串 / 空白 / 混类型 /
> 对象 tip / 全坏）→ `PARITY OK` + 五门槛全绿。
> + 第 351 批（**number 输入框状态机**：`ui/numberInput.js`）。`Sim/NumberInput.cs`：`NumberInputBox`
> （Value / BadInput / Focused，宿主注入）+ `Sync`（正在输入且没 force 就不回写；非有限数按清空；`has !== want`
> 含 NaN）+ `Input`（badInput → Partial(undefined)、空框 → Empty(null)、否则数值）。`ui/clipboard.js` 全是 DOM
> （navigator.clipboard / execCommand / 焦点困住），没有可对拍的纯逻辑。对拍：新 `tools/dump-numberinput.mjs`
> （176 组 sync + 8 组 input）→ `PARITY OK` + 五门槛全绿。
> + 第 352 批（**座位卡立绘**：`ui/seatArt.js`）。`Sim/SeatArt.cs`：`CARD_PREF`、`Hash32`（FNV-1a，按码点、
> 32 位无符号）、`CardOperators`（按 charId 去重、精锐优先、`isDiy` / `visible === false` / 非字符串 charId 跳过、
> 稀有度降序后按名字 `zh` 排序，同分保持输入顺序）、`SeatPortrait`（本人的选择 → 座位卡 card → `hash32(playerId) %
> pool.length`，立绘走 `PortraitChain.PortraitUrlOf`，`owner` = 座位 playerId）。`zh` 排序实测 .NET（ICU `zh-CN`
> `CompareInfo`）与 V8 `localeCompare('zh')` 在本批用例上逐条一致。对拍：新 `tools/dump-seatart.mjs`
> （18 条候选 / 9 个哈希 / 11 个座位）→ `PARITY OK` + 五门槛全绿。
> + 第 353 批（**替换装备对话框的两个纯函数**：`ui/equipReplace.js` 的 `replaceRequest` / `replaceIntent`）。
> `Sim/EquipReplace.cs`：`ReplaceRequest`（intent 形状 + 目标/新装备 kind 校验 → 装备栏过滤 `Number.isInteger(uid)` →
> plus 模式走 `Rules.MorphSlotPolicy`（`occupies` / `slotsUsed` / `slotCap(2)`）→ 官方档要满 2 件 → 目标名 / 立绘记录
> （`standInFor` / `diyFor`）/ 新装备与可替换项的名字回落）；`ReplaceIntent`（`replaceUid` 仅整数才写）。
> 对拍：新 `tools/dump-equipreplace.mjs`（24 组 request / 7 组 intent）→ `PARITY OK` + 五门槛全绿。
> + 第 354 批（**横幅 / 目标行的纯判定**：`ui/connBanner.js` 的 `bannerVisible`、`ui/goalBanner.js` 的 `goalOf` /
> `GOAL_MS`）。`Sim/ConnBanner.cs`：online 只在恢复同步 / 服务器已更新时显示，从未连上时的 connecting /
> handshaking / idle 不显示；`Sim/GoalBanner.cs`：`bossRound` 是有限数且 > 0 才给「消灭敌方领袖！」。
> 横幅的文案 / 按钮文案与目标横幅的 html 都在组件里，留给宿主。对拍：新 `tools/dump-ui-banners.mjs`
> （5×17 组可见性 / 12 组 goalOf）→ `PARITY OK` + 五门槛全绿。
> + 第 355 批（**效果列表 / 盟约盘的纯助手**：`ui/effectsList.js` 的 `bountyCounterText` / `effectDesc`、
> `ui/lang.js` 的 `sentText`、`ui/bondStrip.js` 的 `bondBoardKey`）。`Sim/EffectsList.cs`：悬赏计数行；效果描述按
> `SOURCES × [id, iconId]` 回查中文原文，`descRaw` / `desc` 与发来文本一致才换当前语言；`SentText` 同一规则。
> `Sim/BondStrip.cs`：盟约盘键（首层人数封顶 4、激活满盘、没进度 `1_0`、need > 4 时按 `have*4/need` 缩放）。
> 对拍：新 `tools/dump-ui-effects.mjs`（6 / 10 / 6 / 16 组）→ `PARITY OK` + 五门槛全绿。
> + 第 356 批（**机变对话框的纯逻辑**：`ui/choiceOverlay.js` 的 `cardText` / `resolveSpCard` / `pickBusy` /
> `cardPickable` / `spTap` / `armedCard` / `spMarks`）。`Sim/ChoiceOverlay.cs`：卡面文本（卡自己的富文本 →
> 与服务器明文一致的数据富文本 → 明文）；卡显示字段（kind / enemyKey / team / icon / tier / coin 的 `??` 与 `||`
> 链）；两段拾取的选中态（`busyIdx === card.idx` 严格比较、`pickOf.get(myId) == null`、`soldOut` 读卡记录）；
> 队伍面板顺序（`order` 里的 `done` / `turn`）。`SpData` 注入 choices / assets / lookup / lookupRaw。
> 对拍：新 `tools/dump-choiceoverlay.mjs`（7 文本 / 8 解析 / 7 busy / 9 可选 / 6 点击 / 5 选中 / 5 顺序）→
> `PARITY OK` + 五门槛全绿。
> + 第 357 批（**多设备特性检测**：`ui/device.js` 的 `screenLandscape` / `detectFeatures` / `featureClasses` /
> `reducedMotion` / `LONG_PRESS_MS`）。`Sim/UiDevice.cs`：`DeviceWindow` 面（screen.orientation.type、window.orientation、
> matchMedia 委托、fullscreen / importmap / BroadcastChannel 等布尔面）；屏幕横屏（未知 null → 退 `abs(orientation)===90`）；
> 特性面 14 项；`<html>` 的 8 个类（`sp-rotatable` = 主指针粗糙且屏幕不是横屏）。对拍：新 `tools/dump-ui-device.mjs`
> （19 个窗口 × 3 组 + 5 组类）→ `PARITY OK` + 五门槛全绿。
> + 第 358 批（**领袖画板的纯逻辑**：`ui/bossPlates.js`）。`Sim/BossPlates.cs`：四个时长常量、
> `BossRoundOver`（领袖 0 HP 立刻算；否则 `!deadline` 且 fields 非空全静默）、`EndPlateOf`
>（HIDDEN_CORE 的 allClear / coreFail、FINAL_ASSAULT 还活着的 abort、SETTLE 全员倒下）、`FinalPlateRows`
>（`sortedPlayers` 过滤 `alive === false`、`Math.max(0, Number(lp) || 0)`、`teamLp` 有限才用）、`FinalRowsY`
>（>4 行挤进 312、`Math.round`）、`BossIconOf`（bosses.enemyKey → 同 id 的 enemies 记录）。对拍：新
> `tools/dump-bossplates.mjs`（13 组回合 / 5×13 结束板 / 6 行 / 12 Y / 6 头像）→ `PARITY OK` + 五门槛全绿。
> + 第 359 批（**旧构建守卫**：`ui/buildGuard.js` 的 `startBuildGuard` 循环体）。`Sim/BuildGuard.cs`：常量
>（60s / 5s / 2 次确认）；首次记录 `known`、相同即 `current`、读不到永远 `unknown` 且不刷新、新 tag 连续
> `BUILD_CONFIRMATIONS` 次才 `stale`（比赛中的 `onStale` 只报一次，没比赛立刻 reload 并停）；`fetch` / `inMatch` /
> `onStale` / `reload` 与计时器全部由宿主注入。对拍：新 `tools/dump-buildguard.mjs`（8 组脚本，含抛错 / 非 200 /
> 无字段 / 数字 build / 比赛中待刷新）→ `PARITY OK` + 五门槛全绿。
> + 第 360 批（**交流轮盘的纯助手**：`ui/emotes.js` 的 `clampPage` / `swipeStep` / `wheelDelta` / `wheelStep` /
> `cooldownLeft` / `bubbleAge` / `themeIndex` / `lastThemeIndex`）。`Sim/EmoteWheel.cs`：翻页下标夹取、滑动阈值、
> 滚轮距离（绝对值大的一轴、行 / 页换算）、一次手势最多一页（间隔 < 180ms 算同一手势、`spent` 后忽略动量尾）、
> 冷却（时钟倒退不锁）、气泡已播时长、主题下标（主题表由宿主给出）。对拍：新 `tools/dump-emotewheel.mjs`
> （9 / 9 / 7 / 4 组手势 / 5 / 5 / 6 / 4 组）→ `PARITY OK` + 五门槛全绿。
> + 第 361 批（**本局信息模型**：`ui/matchInfo.js` 的 `matchInfoModel`）。`Sim/MatchInfo.cs`：`UiBonds.DisabledBondSets`
> 的两种灰盟约（off / drawn）、按 `bondOrder ?? 0` 再 `identifier ?? 0` 稳定排序的盟约列表、核心 / 附加拆分、
> 被禁干员按 tier 稳定排序（`chess(id)?.tier ?? 0`）、`BannedPerBond`、`DiyBannedPieces`（有 priv + diyData 才算）。
> 顺手修了 `UiBonds.DisabledBondSets` 只 `Items.AddRange` 不填索引、导致 `BondSets.Has` 恒假的坑（改成逐项 Add）。
> 对拍：新 `tools/dump-matchinfo.mjs`（5 pub × 4 mode × 3 priv × 2 diyData）→ `PARITY OK` + 五门槛全绿。
> + 第 362 批（**HUD 的纯助手**：`ui/hud.js` 的 `capsuleFxKind` / `missTip` / `pendingLoss` / `ownLeaks` /
> `uniteRemaining` / `liveLp` / `pendingTip` / `tempInfo` / `TEMP_RULE` / `tempReadyReason`）。`Sim/HudLogic.cs`：
> 阶段过场种类；漏怪提示（自己的 / 队友的）；本回合要扣的 LP（`Number(x) || 0` 再截断、cap 默认 10）；
> 两个来源的漏怪数（`Number.isFinite` 只认数字，字符串不算）；实时 LP（base 的回合对齐、结算落地判定、
> 联防时用 `uniteLeft` 取代漏怪数、`shown = lp − pending`）；LP 塔提示（三档文案）；临时整备区与准备就绪的拒绝原因。
> 对拍：新 `tools/dump-hudlogic.mjs`（27 过场 / 8 提示 / 10 扣血 / 8+9 来源 / 33 实时 LP / 9 提示 / 6 临时区）→
> `PARITY OK` + 五门槛全绿。
> + 第 363 批（**商店条的纯助手**：`ui/shopBar.js` 的 `mergeHint` / `slotFrozen` / `armKey` / `armedSlotOf`）。
> `Sim/ShopBar.cs`：合成提示（`Shop.MergeProgress` 的 `copies + 1 >= need` + `Shop.MergeTarget` 决定落点）；
> 结霜 = 槽位 `frozen` 或整条冻结开关；选中键 `kind:idx:id`；从键还原槽位（`^([cir]):(\d+):(.*)$`、
> `r` 走奖励槽、`sold` / id 不符给 null）。对拍：新 `tools/dump-shopbar.mjs`（10×5 合成 / 5 结霜 / 4 键 / 16 还原）→
> `PARITY OK` + 五门槛全绿。
> + 第 364 批（**队伍面板的纯助手**：`ui/teamPanel.js` 的 `rowLp` / `teammateFieldShown` / `teammateClickWatches` /
> `prepDblClickWatches` / `rowLpTip`）。`Sim/TeamPanel.cs`：一行 LP（COMBAT / 联防之外恒 0；自己的行用顶栏实时值；
> 联防中漏怪行用本地副本 `uniteLocal[pid] ?? 0`，待扣 `min(cap, 剩余)`；`left` 只在联防且已知时给）；
> 队友场是否已在屏上（fieldId 严格字符串比较 或 `n:<playerId>`）；单击 / 整备期双击是否开场的条件；LP 塔三档提示。
> 对拍：新 `tools/dump-teampanel.mjs`（504 组 rowLp / 6 显示 / 8 单击 / 8 双击 / 8 提示）→ `PARITY OK` + 五门槛全绿。
> + 第 365 批（**画板与插件设置**：`ui/matchPopups.js` 的 `ROUND_POPUP_MS` / `BATTLE_OVER_MS` / `roundDigits` /
> `roundsToBoss` / `phasePopupOf`，`ui/pluginSettings.js` 的 `settingsSelection` / `settingValue` / `validSetting`）。
> `Sim/MatchPopups.cs`：两位回合数（取模 100）、距最终攻势 1–3 回合才给数、只有 UNITE 出画板。
> `Sim/PluginSettings.cs`：每行 `{id, settings?}`（change 优先）、控件输入 → 值（boolean 真值 / enum 整数下标 /
> 其余 `Number()`）、`validSetting` 走 `Patch.NormalizeSettings` + `typeof` + Object.is 语义（NaN 等于 NaN、
> `+0 ≠ −0`；规范化失败且无 `default` 视为 undefined）。对拍：`tools/dump-matchpopups.mjs`（12 / 11 / 20 组）与
> `tools/dump-pluginsettings.mjs`（5 组选择 / 91 组取值 / 56 组校验）→ `PARITY OK` + 五门槛全绿。
> + 第 366 批（**调配档位与干员配音**：`ui/loadoutSync.js` 的 `LOADOUT_CLIENT_PHASES` / `setPrepLoadout` /
> `prepLoadoutAllowed` / `loadoutLockPhases` / `currentLoadoutLockPhases`，`ui/operatorVoice.js` 的
> `operatorVoiceOptions`）。`Sim/LoadoutSync.cs`：locked = [INFO_CHECK]、prep = [INFO_CHECK, PREP]、非 prep 一律
> 当缺省；`Sim/OperatorVoice.cs`：跟随全局 → 真的有树（看 `Object.keys` 非空、数组/字符串都不算）的语言 → native →
> 存过但这台没有的那项标 unavailable 留在列表；`NATIVE_NAMES` 表随移植。`voicePrefs.js` 不在快照里，
> 语言表 / picks / trees 由宿主注入。对拍：`tools/dump-loadoutsync.mjs`（6 / 5 组脚本）与
> `tools/dump-operatorvoice.mjs`（5 清单 × 3 干员 × 8 存档）→ `PARITY OK` + 五门槛全绿。
> + 第 367 批（**简化视图的纯助手**：`ui/fallbackField.js` 的 `fallbackTileClass` / `fallbackFloat`）。
> `Sim/FallbackField.cs`：格外观（S/E 先判、`tile_forbidden` 与 HIGH+NONE 是 void、mire/smog/deep/infect、
> buildable NONE 是 lane；数组下标只认整数与数字字符串，越界是 undefined → void）；飘字（官方档只留
> `dmg+标记 r`（含 0）与 `fx dodge num:m` 的 MISS，普通档留正数伤害/治疗，`+N` 只给治疗，类型
> phys/arts/true/heal）。对拍：新 `tools/dump-fallbackfield.mjs`（6 图 × 17 格 / 6 设置 × 14 事件）→
> `PARITY OK` + 五门槛全绿。
> + 第 368 批（**相机的 HUD 避让几何**：`ui/fieldHost.js` 的 `HUD_REM` / `hudPadding` / `hudBands` / `cornerBand`）。
> `Sim/FieldHost.cs`：`FieldHostDom`（rem / 场地顶 / HUD 层上下沿 / 触摸目标尺寸 / 角落按钮矩形由宿主量好）+
> `HudPadding`（prep / boss 族 / 其余三档，上下按 `h*0.4` 夹）+ `HudBands`（整备期两条带；收起的商店条取页签与
> 角落按钮命中区的较高者）+ `CornerBand`（`t + h/2 − max(h, tap)/2`）。对拍：新 `tools/dump-fieldhost.mjs`
> （假 document / getComputedStyle 注入 7 组测量 × 8 取景 × 3 尺寸 × 3 商店态）→ `PARITY OK` + 五门槛全绿。
> + 第 369 批（**HUD 按钮与范围条纹**：`ui/hud.js` 的 `checkButtons`、`ui/facingWheel.js` 的 `stripePolys`）。
> `HudLogic.CheckButtons`：两个 🔍 按钮的贴图 / 灰色 / 文案（侦察视角都是「返回」）；`Sim/FacingWheel.StripePolys`：
> 范围格的屏幕多边形 → SVG `points`（按 `(ox, oy)` 偏移、`toFixed(1)`），取格几何由宿主传入。对拍：新
> `tools/dump-checkbuttons.mjs`（8 组合）与 `tools/dump-facingstripe.mjs`（6 组格 × 3 组偏移，假 `tileScreen`）→
> `PARITY OK` + 五门槛全绿。
> + 第 370 批（**格的屏幕几何**：`ui/facingWheel.js` 的 `tileScreen`）。
> `Sim/FacingWheel.TileScreen` + `FieldView`：行列必须是整数（`Number.isInteger`——字符串 / 半格 / null 直接 null）；
> 优先 `raw.tileScreen`，返回的 x/y 必须有限才采用；否则走调试投影（`debug.cam.project` + 画布
> `getBoundingClientRect` + `debug.tiles.heightAt`，缺 `heightAt` 取 0），中心与四角 `(±0.5)`，返回
> `{x, y, s, poly}`；`tileScreen` 抛错与整体几何异常都被吞掉 → null。对拍：新 `tools/dump-tilescreen.mjs`
> （7 个视图 × 5 个格）→ `PARITY OK` + 五门槛全绿。
> + 第 371 批（**轮盘的视图桥**：`ui/facingWheel.js` 的 `setPieceDir` / `syncPieceDirs` / `showRange` + `FACING_STYLE`）。
> `FieldView` 增 `setPieceDir` / `viewOf`（`debug.views.get('p:'+uid)`）/ `highlightTiles` 三个委托面：
> 写朝向优先 `raw.setPieceDir`、否则退回模型视图的 `setDir`，都经 `Facing.NormDir`；全场刷新按 `priv.board`
> 取 `piece.dir`、手牌 / 临时区恒 RIGHT（跳过 `kind:'item'` 与 `skip`，uid 必须整数才真的写）；
> `showRange` 在没有 grid / dir 时清空该组，`highlightTiles` 抛错只丢画面。对拍：新
> `tools/dump-viewbridge.mjs`（12 / 6 / 8 组，委托调用序列 + 返回值）→ `PARITY OK` + 五门槛全绿。
> + 第 372 批（**落子钉位**：`ui/facingWheel.js` 的 `holdPiece` / `pinLoop`）。
> `FieldView` 增 `holdPiece` 直通与按视图的钉位表（`pinOrder` 保插入序 + `pinTiles`）；`HoldPiece` 优先
> `raw.holdPiece(uid, tile|null)`（抛错就结束、不再退回钉位），否则要求 `debug.views`，合法 `row`/`col` 才钉住、
> 否则放开；`HoldStep` 是 `pinLoop` 的一帧：`_home = {x:col, y:row, z:heightAt(row,col)}`、`_tween` 目标变了才重建
> （已在目标格则清空）、`lift = 0`，销毁的视图跳过，循环由宿主逐帧驱动。对拍：新 `tools/dump-holdpiece.mjs`
> （13 组脚本：移动 / 已在位 / 保留 / 清 tween / 销毁 / 放开 / 无 views / 直通 / 抛错 / 非整数 uid / 非整数格 /
> 无 heightAt，rAF 用同步桩跑帧）→ `PARITY OK` + 五门槛全绿。
> + 第 373 批（**全局提示栈**：`ui/toasts.js` 的 `toast` / `dismissToast` / 合并与上限）。
> `Sim/Toasts.cs` 的 `ToastStore`：文本 `slice(0,200).trim()` 后为空返回 -1；kind 不在四种里回落 info；
> ttl 只认有限正数、否则按 kind 默认（2600 / 2400 / 3200 / 3600）；同文同类且 `now − at < 2500 + ttl` 合并成 ×N
> 并重置计时；超过 4 条丢最旧（连计时器）；收起先标 `leaving` 再 200ms 移除。时钟与 `setTimeout` / `clearTimeout`
> 由宿主注入，监听器逐个 try/catch。对拍：新 `tools/dump-toasts.mjs`（24 步脚本 + 可控时钟 / 定时器，
> 记录返回 id、快照与 emit 次数）→ `PARITY OK` + 五门槛全绿。
> + 第 374 批（**错误文案**：`ui/toasts.js` 的 `describeError` / `toastError`）。
> `Sim/ToastErrors.cs`：假值 → 「发生未知错误」；字符串先查 `ErrText.ALL`；对象按 `code` → `PLUGIN_RULE_CONFLICT`
> 的 detail（`规则名: 插件A and 插件B set …`，四种规则的中文名，插件名找不到就显示 id）→ `ERR_TEXT[code]` →
> `message` → `msg` → 未知。`ToastError` 先 `recordError('request', err)` 再弹 error 提示。对拍：新
> `tools/dump-toasterrors.mjs`（18 组错误值，假 catalog / 插值 t）→ `PARITY OK` + 五门槛全绿。
> + 第 375 批（**房间插件标签**：`ui/pluginTag.js` 的 `sizeText` / `roomPluginFacts` / `ruleLine` /
> `isModdedRoom` / `pluginTagText` / `pluginMicro`；顺带修 `Format.JsToFixed` 的等距取整）。
> `Sim/PluginTag.cs`：体积 KB / MB（一位小数，非有限数空串）；房间事实（只留字符串 id、告警 / 模式同筛，
> `on` / `auto` 集合与 `chosen` 表，`editable` = hostId 非 null 且 === myId 且非 inMatch，`modded` = vanilla
> 恰好 false，`dataBytes` 非有限给 0）；规则行复用 `Rules.RulePhrases`；标签「插件 ×N · 规则…」或「原版」；
> 微行 `id · v版本 · 体积`。`Format.JsToFixed` 改为先按 .NET 的精确值格式化，只有 `x·10^d` 恰好是整数 + 0.5
> （BigInteger 精确判定）才取远离零——修正 .NET Core 等距取偶与 V8 的差异（1.25 → 1.3，22.4499… 仍是 22.4），
> `FacingWheel.F1` 一并改走它。对拍：新 `tools/dump-plugintag.mjs`（6 组 41 个用例）→ `PARITY OK` + 五门槛全绿。
> + 第 376 批（**语言切换的纯助手**：`ui/lang.js` 的 `htmlLang` / `langMenuModel` / `tickerText`，
> `shared/i18n.js` 的 `translateWire`）。
> `Sim/LangUi.cs`：`<html lang>`（源语言写 zh-CN）；语言菜单（过滤假值、`name || code`、英文名不同才作 title、
> 超过 4 项转下拉）；wire 文本（msgid 优先，否则 text 当 msgid，参数允许对象 / 数组）；广播条文本（非源语言且
> `id` + `args` 数组时按 `config.broadcasts` 的模板重建，`{0}` 原样、其余走 `tName`，否则回到 translateWire）；
> 机器翻译提示。多语言注册表仍不在移植范围，语言 / 广播表 / t / tName 全部由宿主注入。对拍：新
> `tools/dump-langui.mjs`（5 / 4 / 10 / 9 组）→ `PARITY OK` + 五门槛全绿。
> + 第 377 批（**资源包面板的纯助手**：`ui/largeAssets.js` 的 `MB` / `fmtMb` / `isLive` / `worstOf` /
> `isConfiguredPack` / `packProxyUrl` / `sha8`，`ui/assetImport.js` 的 `importStatus`）。
> `Sim/LargeAssets.cs`：`Number(n)||0` 的 MB、<9.95 两位否则一位、进度三态、组状态最差值优先级、
> 备用包声明（repo / tag / 非空 groups）、`/asset-pack/<file>`、sha 前 8 位（假值空串）；`Sim/AssetImport.cs`：
> 导入阶段与两种 error 的文案。对拍：新 `tools/dump-largeassets.mjs`（8 组 61 个用例）→ `PARITY OK` + 五门槛全绿。
> + 第 378 批（**大厅小助手**：`ui/hubBackdrop.js` 的主题表与偏好清洗，`ui/friends.js` 的房间号 / 邀请链接 /
> 在线数，`ui/achievements.js` 的 `metaOf` / `doneOf` / `smallNum`）。
> `Sim/HubBackdrop.cs`：四个主题、`MAX_EDGE` / `MAX_FILE`、`Number.isFinite(Number(v))` 的 num、clamp、偏好清洗
>（theme 只认四主题或 custom、dim 0–85 / blur 0–16、overlay / motion 缺省开、videoSound / videoPaused 只认 true）；
> `Sim/Friends.cs`：房间号、`origin + pathname + ?room=<encodeURIComponent>`（.NET 多转义的 `!'()*` 还原）、
> 在线数；`Sim/Achievements.cs`：六个账号成就的文案 / 图标、progress ≥ total 计数、`max(0, floor)` 小整数。
> 对拍：新 `tools/dump-hubui.mjs`（4 / 8 / 5 / 5 / 4 / 9 / 9 / 8 例）→ `PARITY OK` + 五门槛全绿。
> + 第 379 批（**账号展示面与特训选择**：`ui/accounts.js` 的 `viewOf` / `storeRows`，
> `ui/reconTrain.js` 的已有记录 / 候选棋子 / 就绪判定）。
> `Sim/Accounts.cs`：服务端行 → `{id,name,tag,avatar,card}`（name 必须是字符串；tag 只认有限数；名片 id 合法就用，
> 否则按 `tag % NAMECARD_IDS.length` 补两位给默认张，负数 / 小数按 JS 的字面量拼）；批量写入只有展示面变化才返回 id
>（首次查询也算变化，存过 null 再 null 不算）。`Sim/ReconTrain.cs`：同回合记录（round 严格相等）、
> board → temp → hand 的 chess 棋子、教官与学员都选且不相同。对拍：新 `tools/dump-accounts.mjs`
>（12 / 6 / 4 / 4 / 6 组）→ `PARITY OK` + 五门槛全绿。
> + 第 380 批（**插件面板的纯逻辑**：`ui/pluginPanel.js` 的 `nextChoice` / `warningText`）。
> `Sim/PluginPanel.cs`：主机切换插件时要发的 id 列表（去掉自动装上的一项；`offered` 非空时只留目录里还在的，
> 打开时把 id 追加到末尾；`offered` 为 null 原样保留）；房间插件集合的告警文案（override 的两个插件 + 路径、
> app 的 content / 外观两种措辞，其他代码原样返回）。对拍：新 `tools/dump-pluginpanel.mjs`（6 / 8 组）→
> `PARITY OK` + 五门槛全绿。
> + 第 381 批（**structuredClone 子集**：`ui/compat.js` 的 `cloneValue`）。
> `Sim/Compat.cs`：纯数据 / 数组 / 对象深拷贝，共享引用与环靠引用相等的 seen 表保留；端口集合类型为
> `List<object>` / `Dictionary<string,object>` / `HashSet<string>` / `HashSet<object>`，函数抛「无法克隆」。
> 对拍：新 `tools/dump-compat.mjs`（8 组嵌套值）→ `PARITY OK` + 五门槛全绿。
> + 第 382 批（**Fever 音乐设置**：`ui/feverMusic.js` 的 `sanitizeFeverMusic` / `roomFeverMusic` /
> `effectiveFeverMusic` / `formatSeconds` / `findFeverTrack`）。
> `Sim/FeverMusic.cs`：常量（音量 1、片段 0.5–600 秒、最长 3600）；本地设置清洗（音量夹 0–1、曲目 id 只认
> `[A-Za-z0-9_.:-]{1,64}`、片段四舍五入到 0.1 秒且 `start < end`）；房间那份允许字符串数字；生效设置 = 房间的
> 曲目 / 片段 + 本机音量（房间没设过用本机）；`m:ss` 文案；库内按 id 找曲。对拍：新
> `tools/dump-fevermusic.mjs`（13 / 7 / 7 / 11 / 5 组）→ `PARITY OK` + 五门槛全绿。
> + 第 383 批（**结算页的纯逻辑**：`screens/settle.js` 的 `levelOf` / `dayKey` / `dailyPointsFor` /
> `levelProgress` / `opLevel` / `aceOf` / `fmtDuration` / `fmtDate`）。
> `Sim/Settle.cs`：里程碑等级（`lv/into/need/max`）、每日目标的本地换日与分数、本局等级结算（跳过退出 / 测试 /
> 玩法插件 / 未来 / 本局自己的记录，按日累计每日分并在达标时加一次 bonus）、星级 → 精英阶段 / 等级、阵容王牌、
> `00时42分24秒` 与 `2025/12/11 07:51`。对拍：新 `tools/dump-settle.mjs`（9 / 4 / 7 / 5 / 7 / 5 / 8 / 5 例；
> selfRowOf / isModdedRecord 用 stats.js 的源码）→ `PARITY OK` + 五门槛全绿。
> + 第 384 批（**预重构选择**：`screens/preRecon.js` 的 `activeLoadOpts` / `reconProtocolRows` /
> `normalizeChoice` / `choiceNames`）。
> `Sim/PreRecon.cs`：重构协助 / 熔芯负载两张表（id、名称、说明逐字）；负载「排除一条、其余两条生效」；局内策略效果行
>（协助 + 两条负载，kind 走 t）；已交选择的容错形状（主 / 副只留字符串、story / assist / load / ban 只认字符串、
> bosses 只留「数字键 + 字符串值」）；候选名字按 key 反查敌人名、查不到退回 key、用「、」连接。对拍：新
> `tools/dump-prerecon.mjs`（5 / 5 / 5 / 4 组）→ `PARITY OK` + 五门槛全绿。
> + 第 385 批（**预重构摘要**：`screens/preRecon.js` 的 `summaryRows` / `briefOf`）。
> `PreRecon.SummaryRows`：主 / 副 / 故事集盟约（名字查不到显示 id，未选「未选择」）、试炼首领（按
> `RECON_TRIAL_ROUNDS` × `RECON_TRIAL_BOSSES` 取候选名，未选「默认随机」）、重构协助 / 熔芯负载（负载的值写
> 「排除 X」、说明写生效的两条）/ 自主禁用（未选「无」）；协助 / 负载 / 禁用三行始终带 `desc`（可能是 null），
> 前四行不带。`BriefOf`：`协助 X · 负载 排除 Y[ · 禁用 Z]`。对拍：新 `tools/dump-prerecon2.mjs`
>（5 / 5 组，候选表用 reconModes.js 源码）→ `PARITY OK` + 五门槛全绿。
> + 第 386 批（**图鉴与敌人评级**：`screens/sweep.js` 的 `enemyGrade` / `codexEnemies` / `bossEnemyKeys`）。
> `Sim/Sweep.cs`：七档文本阈值（攻击间隔单独「越低越好」的 `low` 档，值不是有限数或没有该项 → `—`）；
> 图鉴清单（`enemy_<n>` 编号排序 + key 次序、非召唤专属、同 `handbookIndex|name` 去重）；首领的敌人 key
>（本体 + 各模板护卫，去重保序）。对拍：新 `tools/dump-sweep.mjs`（16 / 5 / 5 组）→ `PARITY OK` + 五门槛全绿。
> + 第 387 批（**结算卡的盟约与统计**：`screens/result.js` 的 `resultBonds` / `STAT_ROWS` / 统计前七项）。
> `Sim/ResultView.cs`：结算卡盟约（只留字符串 bondId；`noStack` 的复制一份并加 `hideLayers`，层数按 0 排且不显示；
> 激活或有层数的保留，层数降序、最多 6 条、同层保持原序）；11 行统计表与前七项「值是有限数」的筛选。
> 对拍：新 `tools/dump-result.mjs`（7 / 4 组）→ `PARITY OK` + 五门槛全绿。
> + 第 388 批（**引擎具名组件的包裹链**：`ui/modComponents.js` 的注册表、链求值与失败隔离）。
> `Sim/ModComponents.cs`：10 个组件 id 的闭枚举与 `wrap` / `replace` 两档；`SetComponentWraps` 收已排序的链
> （空数组 / 非数组项忽略）、签名只统计名单内组件并按 `id:长度` 拼；`WrappedComponentIds` 按名单次序过滤。
> 链从引擎自己那份（`ImplVNode`）开始，每环 `wrap(ctx)` 返回 `(orig) => vnode`；`replace` 拿到的 `orig` 是 null。
> 任一环抛异常 / 返回非函数 / wrapper 渲染抛异常或返回 null，都退回链条下方那一份（最内层 = 引擎实现），
> 并按 `CLIENT_WRAP_THREW` / `CLIENT_WRAP_NO_RENDER` 每个 code 只点名一次（报告文案含包 / 面板 / 方式 / 原因）。
> 对拍：新 `tools/dump-modcomponents.mjs` + `tools/modcomponents-stub-loader.mjs` / `stub-preact-h.mjs`
> （14 组链 + 4 组注册错误）→ `PARITY OK` + 五门槛全绿。
> + 第 389 批（**大厅深链解析**：`screens/lobbyLinks.js` 的 `DEFAULT_DIFFICULTY` / `parsePlaytestParam`）。
> `Sim/LobbyLinks.cs`：`?playtest=1[&difficulty=KEY]` 只认协议名单里的难度（`ProtocolC2S.DIFFICULTIES`），
> 未知 / 空键退回 `FUNNY`；`playtest` 为空 / `0` / `false`（去空白、忽略大小写）等于没开。
> 自带 `URLSearchParams` 子集：去掉一个前导 `?`、按 `&` 切段（空段跳过）、第一个 `=` 切名值、`+` → 空格、
> `%XX` 走 UTF-8 解码（含代理对与非法序列）。
> 对拍：新 `tools/dump-lobbylinks.mjs`（38 条 search）→ `PARITY OK` + 五门槛全绿。
> + 第 390 批（**设置页的界面常量表**：`ui/settings.js` 的 QUALITY / OFFICIAL_FX / TEXT_SCALES /
> FRAME_RATE_LABELS / VOICE_LANG_TAGS / HOTKEY_NAMES / ISSUES_URL / DIAG_NOTES）。
> `Sim/UiSettings.cs` 新增 4 张「键 + 文案」表（画质 / 官方特效 / 文字大小 / 帧率，帧率以 Map 顺序保留
> 30 / 60 / 120 / 0）、配音按钮的 `lang` 表、可改绑快捷键的 msgid 表、issue 地址与诊断结果行的 msgid。
> 对拍：新 `tools/dump-settings-ui.mjs`（settings.js 顶层依赖整棵 UI 树 → 用 grabConst 只取源码片段求值，
> 8 张表）→ `PARITY OK` + 五门槛全绿。
> + 第 391 批（**回合提示与转场计时**：`ui/turnBanner.js` / `ui/turnPopup.js` / `ui/transitions.js`）。
> `Sim/TurnPrompts.cs`：`TURN_BANNER_MS = 1700` / `TURN_POPUP_MS = 1200` / 弹窗预载的 5 张 effectChoose 美术；
> `TurnPopupArtGate` 复刻 `turnArt` 三态（未取 / 未就绪 / 就绪）——每页只取一次、没有 Image 时连状态都不写、
> URL 不齐直接定「未就绪」、任何一张失败就永远不会就绪、最后一张成功才就绪。
> `Sim/Transitions.cs`：`LEAVE_MS = 300`、usePresence 220、useRise 700，`AfterLeaveMs` 在 reduced-motion 时为 0。
> 对拍：新 `tools/dump-turnprompts.mjs` + `turnstub-loader.mjs` / `stub-turn.mjs`（7 组加载脚本 + 6 个常量）
> → `PARITY OK` + 五门槛全绿。
> + 第 392 批（**名字 / 名片 / 匹配人数的小助手**：`ui/ownerName.js`、`ui/namecards.js`、`ui/matchmaking.js`）。
> `Sim/UiNames.cs`：`IsOwnerName` 恒 false（兼容垫片不标记服主）、`DecorateOwnerName` 的文本拼接
> （name 为 null → ''，suffix 为 null → "null"，省略才是 ''）、`MatchmakingVisible`（安全整数且 ≥ 0 才画）。
> `Sim/Namecards.cs` 补 `NamecardUrl`（模板字符串语义：null → "null"、对象 → "[object Object]"）与
> `NamecardOf`（只认字符串 id，未知返回 null）。
> 对拍：新 `tools/dump-uinames.mjs` + `uinames-loader.mjs` / `stub-uinames.mjs`（7 个 id / 5 个名字 /
> 8 组拼接 / 11 种人数）→ `PARITY OK` + 五门槛全绿。
> + 第 393 批（**大厅音乐的单曲归一与下一首**：`ui/lobbyMusic.js` 的 `MAX_MUSIC_BYTES` / `normalizeRecord` /
> `advance`）。`Sim/LobbyMusic.cs`：新列表形态（只留 `url` 非空字符串或有 blob 的项、blob 超 20MB 丢弃、
> id / name 截 200 / 180、整数 index 夹到列表内、mode 只认 shuffle、`enabled !== false`、`paused` 按真值）；
> 旧版单曲（`{blob}` → `local:<name|track>`，blob 无 size 视为不可用；`{track:{url}}` → id 取 track.id 或 url）。
> 下一首：列表循环顺位、随机重摇到不等于当前（只有一首时原地）。IndexedDB / `<audio>` / 淡化留在宿主。
> 对拍：新 `tools/dump-lobbymusic.mjs`（grab 私有函数 + 注入 Math.random 的 7 组 / 24 组归一）→ `PARITY OK`
> + 五门槛全绿。
> + 第 394 批（**房间座位助手**：`screens/room.js` 的 `normalizeSeats` / `aiLastOption` / `seatCapRoomRange` /
> `isAlignBlocked` / `hostStartAlignBlocked`）。`Sim/RoomSeats.cs`：座位按 `seatCap` 铺（solo 1、非法值回官方 4、
> 上限 256），每格复制座位记录并补整数 `seat`（数组项按数字键铺开）；「AI 队友最后选择」只在协作房间给出
> （房主可改）；座位滑杆区间 = [max(MIN_SEATS, 最高有人座位+1), max(服务器天花板, 当前容量)]，单点或 solo 为 null；
> 一致性检查挡「准许进入」（`checking || (needed && !ok)`，仅独立模拟）。
> `roomFacts` 依赖缺失的 `store.js isSpectating`，留待该源可用时再移植。
> 对拍：新 `tools/dump-roomseats.mjs`（grab 函数 + 注入 MAX_SEATS / MIN_SEATS；13 组座位 / 8 组 AI / 12 组区间 /
> 9 组对齐）→ `PARITY OK` + 五门槛全绿。
> + 第 395 批（**大厅房间码与座位上限载荷**：`screens/lobby.js` 的 `normalizeCode` / `codeArg` / `parseRoomParam` /
> `seatCapRange` / `seatCapPayload` / `hasRoomModPicker` + `ROOM_MOD_PICKER_MODES` / `LAYER_TEXT`，以及
> `shared/constants.js` 的 `clampSeats`）。`Sim/LobbyCodes.cs`：粘贴邀请链接 → 取 `?room=` 段、只留大写字母数字、
> 截到 4 位；处理函数参数非字符串退回输入框；深链码只收 4–6 位；滑杆区间 `min = min(2, max)`；
> `room.create` 只在协作 / 重构且选择低于服务器上限时才带 `seatCap`；`clampSeats` 的上下夹取与不可用值取上限。
> `LobbyLinks` 新增公开的 `QueryGet`（URLSearchParams.get 子集）供两处共用。
> 对拍：新 `tools/dump-lobbycodes.mjs`（14 码 / 8 参数 / 17 链接 / 8 上限 / 18 载荷 / 11 夹取）→ `PARITY OK`
> + 五门槛全绿。
> + 第 396 批（**策略起草的纯逻辑**：`screens/bandDraft.js` 的 `allowedBands` / `timeoutBand` / `teammateBands` /
> `draftSelection` / `autoPickBand` / `draftClock` / `draftInfoStatus` / `draftTip`）。
> `Sim/BandDraft.cs`：可选策略按 sortId（缺失 99）、再按 bandId 排；超时兜底优先官方默认「华法琳」
> （`band_bldsk`，列表为空或含它时），否则第一个没人拿的策略，空 id 回退默认；队友已选按 bandId 归组（不含自己、
> 非字符串跳过）；详情面板选中 = 当前 → 我的选择 → 兜底，轮到我且被拿走时改兜底；超时自动选择（已选 → null）；
> 草稿倒计时（`deadline` 优先，回退 `draft.turnDeadline`，不限时/null）；状态行与提示文案走 `I18n.T`。
> 对拍：新 `tools/dump-banddraft.mjs`（grab + 注 `t`；12 组可选 / 8 组兜底 / 3 组队友 / 8 组选中 / 7 组自动 /
> 12 组倒计时 / 9 组状态 / 7 组提示）→ `PARITY OK` + 五门槛全绿。
> + 第 397 批（**干员调配页的纯助手**：`screens/loadout.js` 的 `codexItems` / `missingGameData` /
> `importRefusal` / `loadoutOpsImportRefusal` / `shouldAutoClose` / `badgeCount`）。
> `Sim/LoadoutHelpers.cs`：道具图鉴（非精锐的 EQUIP，按 tier、shopSortId 稳定排序，缺失按 0）；缺数据页
> （diy 要 chess + backups）；导入拒绝（未就绪 warn、缺数据 error，文案走 `I18n.T`；带 `ops` 的载荷才算自选编队）；
> 面板自动收起（简报看档位相位表、休整期离开 PREP 或已准备、其余刚进对局）；入口徽标（有棋子数据走
> `LoadoutModel.ChangedCount`，否则 entries + ops 的键数和）。
> 对拍：新 `tools/dump-loadouthelpers.mjs`（grab + 注入 t / changedCount / potentialEditable / 相位表；
> 7 组图鉴 / 6 组缺数据 / 5 组拒绝 / 5 组 ops / 10×2 组收起 / 6 组徽标）→ `PARITY OK` + 五门槛全绿。
> + 第 398 批（**潜能与练度助手**：`screens/cultivation.js` 的 `cultivateName` / `cultivateDesc` /
> `potentialEditable` / `cultivationView`）。`Sim/Cultivation.cs`：练度名与效果文案取 effects.json 的
> `aceffect_char_1..4`（缺失退回 4 个缺省名 / 空串；`[]` 下标只认整数与规范数字串，`'01'` 不算）；
> 潜能可改走 `ProtocolExtras.CharPotentialChanges`（官方 id 恒可改，插件 `char_x_` 看曲线）；
> 一行视图 `{potential, cultivate, potentialOn, changed}`——控件不显示的潜能不算变化、练度仍算。
> 对拍：新 `tools/dump-cultivation.mjs` + `cultivation-loader.mjs` / `stub-cultivation.mjs`
> （11 个档位 × 有/无数据、8 组可改、9 组视图）→ `PARITY OK` + 五门槛全绿。
> + 第 399 批（**结算卡的收尾三件**：`screens/settle.js` 的 `INTRO_MS` / `rowCleared` / `leaderOf`）。
> `Sim/Settle.cs` 补 `INTRO_MS = 1500`；`RowCleared`（原始记录带布尔 victory 以它为准，否则
> `victory && alive !== false && !left`）；`LeaderOf`（先 boss 表、图标用 `enemyKey`，再敌人表、图标用
> `iconId`，空 id / 非字符串 / 两表都没有 → null；图标为空时退回 id）。
> 对拍：扩 `tools/dump-settle.mjs`（8 组行清空 / 8 组领袖 + INTRO_MS）→ `PARITY OK` + 五门槛全绿。
> + 第 400 批（**大厅关卡与难度文案**：`screens/lobby.js` 的 `MODE_TEXT` / `STAGE_POOL` / `modeIdFor` /
> `stageLabel` / `stageNote` / `difficultyInfo`）。`Sim/LobbyInfo.cs`：两张官方兜底表（单/多人 × 四档）、
> 各难度战场池；关卡名优先取 stages.json 的「战场#NN（±半）」段、否则从 `act1/act2 m0N` 推（act2 偏移 +4）；
> 战场说明按池单张/多张；难度卡优先 config.json 的模式记录（effectDescList 去前导 `·•` 与空白、code/desc/
> lastRound/stages），否则兜底；随机模式用分支回合数；`hidden` 只在非随机的非 FUNNY 档为真。
> 对拍：新 `tools/dump-lobbyinfo.mjs`（grab + 注入 t / DIFFICULTIES / modeIdFor / RANDOM_MODE / 数据替身；
> 12 关卡 / 12 说明 / 17 难度卡）→ `PARITY OK` + 五门槛全绿。
> （批次里程碑：第 400 批。）
> + 第 401 批（**大厅缺人同盟 / 最近房间 / 本机最近一局**：`screens/lobby.js` 的 `recruitingRooms` /
> `recentRooms` / `rememberRoom`，`screens/records.js` 的 `lastLocalRecord`，`screens/stats.js` 的 `HISTORY_PAGE`）。
> `Sim/LobbyInfo.cs` 补 `RecruitingRooms`（有真人、未开战、没坐满；空位少在前、真人多的在前）；
> `Sim/LobbyCodes.cs` 补 `IsRoomCode` / `RecentRooms`（只收 4 位码、最多 4 个）/ `RememberRoom`
> （非法码不写；否则去重前置、截 4）；`Sim/RecordsView.cs` 补 `HISTORY_PAGE = 50` 与 `LastLocalRecord`
> （`end === 'settled'` 里 `t` 最大，`t` 不可数时先到先得）。
> 对拍：新 `tools/dump-lobbyextras.mjs`（13 组房间 / 6 组最近 / 6 组记住 / 6 组本机记录）→ `PARITY OK`
> + 五门槛全绿。
> + 第 402 批（**三处美术预载门**：`ui/bossPlates.js` / `ui/downedPlate.js` / `ui/protocolBoot.js`）。
> `Sim/ArtPreload.cs` 抽出通用的 `ArtPreloadGate`（三态 + 每页只取一次 + 没有 Image / 前置条件不满足时不写状态 +
> URL 不齐定未就绪 + 任何一张失败永不就绪 + 最后一张成功才就绪），`TurnPopupArtGate` 改为它的子类（行为不变）。
> `BossPlates` 补 7 张结局面板美术、`HD_CRESTS` 两枚全尺寸纹章与两道门（主美术 / 纹章，纹章只在本地清单到位时试）；
> `DownedPlate` 补地图键与门；`ProtocolBoot` 补 8 张开战前美术与门。
> 对拍：新 `tools/dump-artgates.mjs`（grab + 注入 Image / data / uiUrl / localAsset / holdBlob；每个脚本一轮
> 新建模块；4 组主美术 / 4 组缺失 / 2 组纹章 / 4 组地图 + 缺失 / 4 组开战 + 缺失）→ `PARITY OK` + 五门槛全绿。
> + 第 403 批（**房内聊天**：`screens/chat.js` 的 `QUICK_PHRASES` / `line` / 面板权限与措辞 / 200 行缓冲）。
> `Sim/Chat.cs`：九条快捷短语（id + 中文 msgid，渲染时才 `t()`）；`Line` / `LineText`（短语优先、多条用 ` · `
> 连接、短参前加一个空格；否则 `String(m.text ?? '')`）；`View`（`room.chatMode || 'open'`，`open` 打字 + 短语 /
> `quick` 只短语 / `off` 都禁；旁观者（整局旁观，或自己在旁观席上）一律不能发言；标题 / 副标题 / 空列表 /
> 占位 / 提示的措辞）；`Append` / `History` / `RoomState`（只留最后 200 行；重连补发整体替换；离开房间清空）；
> `Send` / `Quick`（去首尾空白后为空不发；`room.chat` 的 `text` 与 `room.quickMsg` 的 `ids`）。
> 面板按钮那格参考实现写的是 `t(q.text)`（短语表里没有 `text`，等于空串），是笔误，不跟。
> 对拍：新 `tools/dump-chat.mjs`（grab 短语表与 `line`，注入 `t`；17 条消息 / 15 组面板 / 6 组缓冲 /
> 7 条草稿 / 4 个 id）→ `PARITY OK` + 五门槛全绿。
> + 第 404 批（**装备图鉴**：`screens/loadout.js` 的 `notSold` / `codexItems`）。
> `Sim/LoadoutCodex.cs`：`NotSold`（非金卡且 `hideInShop` / `shopExcluded` 任一真值 → 标「特殊获取」）；
> `CodexItems`（本局 EQUIP 的基础形态：对象表按值、数组按元素；按 `tier ?? 0`、再按 `shopSortId ?? 0`
> 稳定排序；第一关键字是 NaN 时按 JS 的 `||` 落到第二关键字）。
> 对拍：新 `tools/dump-loadoutcodex.mjs`（grab 两个助手；15 组特殊获取 / 7 组图鉴清单）→ `PARITY OK` + 五门槛全绿。
> + 第 405 批（**出售 / 销毁底板与临时整备区提示**：`ui/underframe.js` 的 `PlateIcon` / `warmPlateMasks` /
> `TempRowNotice` 标题）。`Sim/UiUnderframe.cs` 补 `PLATE_SPRITES`（`icon_sell` / `icon_destory`）、
> `PlateIcon`（有官方贴图 → `has-mask` + `--uf-mask` + `data-sprite`，否则 `is-glyph` + 内置字形）、
> `PlateMaskWarmer`（每页只取一次、没有 `Image` 不取、返回本次真正取图的 URL）、`TempNoticeTitle`
> （`count > 0` 才有提示；`items > 0 && items === count` 数道具，否则数单位）。
> 对拍：新 `tools/dump-underframeplates.mjs`（grab `warmPlateMasks`，注入 localAsset / PLATE_SPRITES /
> warmedMasks / Image 替身；5 组底板 / 4 组预热 / 11 组提示标题）→ `PARITY OK` + 五门槛全绿。
> + 第 406 批（**交流表情目录**：`shared/constants.js` 的 `EMOTE_THEMES` / `EMOTE_CATALOG` / `EMOTES` /
> `EMOTE_THEME` / `EMOTE_LABEL` / `emoteInfo` / `emoteArtGroup` / `emoteArtPath`，与 `ui/emotes.js` 的
> `emoteArtUrls` / `emoteArtUrl` / `emoteUiSprite` / `artManifestsPending` / `rememberTheme`）。
> `Sim/EmoteCatalog.cs`：6 套组 × 6 的目录（36 条，含 `picId` 与 aria-label）与按 id 的索引；`EmoteArtUrls`
> 把 `artUrls(group, picId)` 交给宿主（data.js 不在参考树），`EmoteArtUrl` 取第一张；`ArtManifestsPending`
> 把 local / assets 的 loading / idle 视为清单未到；`RememberTheme` 只记目录里的套组；`EmoteUiSprite` 走
> `localAsset('ui/battle', name)`。`EmoteWheel.ThemeIndex` 继续由宿主喂 id 表（避免和目录耦合）。
> 对拍：新 `tools/dump-emotecatalog.mjs`（真值目录 + grab 五个助手、注入 artUrls / data.status / savePref /
> localAsset；14 个 id / 8 组清单状态 / 6 组记住 / 3 个贴图）→ `PARITY OK` + 五门槛全绿。
> + 第 407 批（**助战同步状态机**：`ui/supportSync.js` 的 `installSupportSync`）。
> `Sim/SupportSync.cs`：`SupportSyncStore`（get / set(patch) / subscribe）、`ISupportNet`（status / on / request，
> 失败抛 `SupportSyncError`）、`ISupportTimers`；状态 `idle / waiting / pending / sending / synced / locked / error`：
> 没收到卡池就 waiting；防抖 500ms / 重试 1500ms；同一内容在路上不重发、已接受直接 synced；编辑清空成功后
> 提示「已取消全部助战」；WRONG_PHASE / ROOM_STARTED → locked（编辑过才提示）；RATE / TIMEOUT / OFFLINE → 重试；
> BAD_TARGET / BAD_MSG → error + 拒绝文案（绝不回退）；卡池到达 / 缩小时先校正并提示被移除数量再重发；
> 离开 INFO_CHECK 解锁（清 lastSent）并补排程；welcome 清空 lastSent 重发；关闭选择器立刻 flush；
> `seq` 防旧回复覆盖新状态。
> 对拍：新 `tools/dump-supportsync.mjs`（grab + 注入 supportModel / i18n / 常量；假 net 可控结算、假定时器、
> 最小 store；11 个场景逐步快照）→ `PARITY OK` + 五门槛全绿。
> + 第 408 批（**玩法说明查看器的纯逻辑**：`ui/guide.js` 的 `GUIDE_CHAPTERS` / `guidePages` / `guideStage` /
> `guidePreloadUrl`，以及 `openGuide` / 查看器的下标与按键处理）。
> `Sim/UiGuide.cs`：19 页三章目录（基础规则 9 / 调度手册 6 / 进阶图鉴 4）；扁平页表只收清单里列出的页
> （`urls` 本地在前、`chapter` 是章序号）；当前页取第一张没失败过的 URL，否则官方要点；预载下一页
> （循环、不足两页不给、非整数下标视为不存在）；`openGuide` 的 `max(0, page|0)`、查看器下标夹取；
> 按键 Esc / ←→（a/d/PageUp/PageDown）/ Home / End，带修饰键不接管，其余单字符与空格吞掉。
> 对拍：新 `tools/dump-guide.mjs`（grab 三个助手 + `GUIDE_CHAPTERS`，注入 `N_` / `artUrls` / `nextArtUrl`；
> 17 页 / 7 组阶段 / 11 组预载 / 7 组打开页号 / 8 组下标 / 19 组按键）→ `PARITY OK` + 五门槛全绿。
> + 第 409 批（**取景挂载助手**：`ui/fieldHost.js` 的 `renderPref` / `seedAssets` / `guardView`）。
> `Sim/FieldHost.cs` 补 `METHODS` / `OPTIONAL` 白名单、`RenderPref`（`?render=` 优先、`__SP_RENDER__` 次之、
> 否则 auto；含 `+` 与百分号解码）、`SeedAssetsAsync`（现在有就现在给，否则等 load 落地；没 store /
> 没对应 seed 回调就跳过）、`GuardedFieldView` + `GuardSub`（缺方法时 `on` 给空订阅、其余 null；
> 同步异常与异步失败都只警告一次；`on` 返回非函数时兜底调 `view.off`，抛异常时只给空订阅）。
> 对拍：新 `tools/dump-fieldmount.mjs`（grab 三个助手，注入 globalThis / data / METHODS / OPTIONAL / console；
> 14 组渲染偏好 / 6 个符号化视图共 20 次调用 / 7 组清单交给 store）→ `PARITY OK` + 五门槛全绿。
> + 第 410 批（**取景视图挂载编排**：`ui/fieldHost.js` 的 `mountFieldView` / `withTimeout` / `checkActive`）。
> `Sim/FieldHost.cs` 补 `FieldMountDeps`（资源 / 引擎模块、回退构造、数据、定时器、超时）、`MountFieldViewAsync`：
> 先按 `renderPref` 决定是否试引擎；资源 store 导入失败只当没有（超时 / 失败都吞）；有 `ready` 才交给引擎并
> `SeedAssets`；引擎模块缺 `createFieldView`、工厂抛错 / 超时、视图缺必需方法都退回简化视图并 `destroy` 已建的
> 引擎视图；外层取消直接抛 `AbortError`（不再回退）；`withTimeout` 是完成 / 超时 / 取消三方竞争。
> 对拍：新 `tools/fieldmount-loader.mjs` + `tools/stub-fieldmount.mjs`（按 `?case=` 重新实例化替身，支持导入失败 /
> 永不完成 / 顶层 await）+ `tools/dump-fieldmount-view.mjs`（接管全局 setTimeout 触发 12s 超时；11 个场景）→
> `PARITY OK` + 五门槛全绿。
> + 第 411 批（**简化棋盘的几何**：`ui/fallbackField.js` 的 `layout` / `tilePos` / `benchShape` / `handPos` /
> `tempPos` / `penView` 摆法 / `penCell` / 预览偏移 / `unitArt` 解析链）。
> `Sim/FallbackField.cs` 补 `BenchShape`（`HAND_ROWS` / `HAND_COLS` / `HAND_SIZE` 的兜底）、`Layout`（整备期让出
> 整备区与临时行、58% / 80% 可用宽、tile 下限 24、JS 的四舍五入）、`TilePos` / `HandPos` / `TempPos`、
> `PenLayout`（62% 宽、tile 下限 28）、`PenCellClass`（起点两格 gate、空行 void）、`PenFigureOffset`
> （五个偏移按 slot 循环）、`UnitArtKind`（敌人 / 召唤物 / 干员三条解析链）。
> 对拍：新 `tools/dump-fallbacklayout.mjs`（8 组整块 / 5 格位 / 8 整备格 / 4 临时格 / 4 预览区 / 7 格样式 /
> 8 偏移 / 11 头像选择）→ `PARITY OK` + 五门槛全绿。
> + 第 412 批（**取景视图的挂载后接线**：`ui/fieldHost.js` 的 `useFieldView` 重试条件、`store.subscribe` 的
> `setMe` / `setSkins` 判定与挂载后的身份注入）。
> `Sim/FieldHost.cs` 补 `ShouldRetryFallback`（dead / retrying / 非 fallback / pref=fallback / 非 visible /
> 离线 / 已重试 2 次 → 不重试）、`SkinsPatch`（playerId 变了才 setMe 且不真值传 null；players 引用变了才
> setSkins；null 与 undefined 按 JS 严格不等）、`ApplyIdentity`（可选 setMe / setSkins）。
> 对拍：新 `tools/dump-fieldwatch.mjs`（11 组重试 / 10 组状态对比 / 6 组身份注入）→ `PARITY OK` + 五门槛全绿。
> + 第 413 批（**简化视图的拖拽落点**：`ui/fallbackField.js` 的 `targetAt` / `dropState` / `holdPiece` /
> `setPieceDir` / 抬手与取消事件 / `pieceAtClientPoint`）。
> `Sim/FallbackField.cs` 补 `DropElement`（inRoot / 最近 `[data-drop]` / dataset 坐标 / piece uid）、
> `TargetAt`（root 内第一个 board / hand；未知 drop 继续往下；都没有 outside）、`DropState`（moved / 落点 /
> canPlace 缺一即 null，判定抛错也 null）、`HoldTarget`（两个坐标都是整数才记）、`NormalizePieceDir`（四个朝向）、
> `ReleaseEvent` / `CancelEvent`（拖过才发 pieceDrop，取消带 -1 / -1）、`PieceAtPoint`（准备期 / 非预览 /
> 非拖动 / 有限坐标 / 整数 uid）。
> 对拍：新 `tools/dump-fallbackdrag.mjs`（6 组落点 / 6 组合法性 / 8 组记住 / 9 组朝向 / 3 组抬手 / 2 组取消 /
> 13 组选中判定）→ `PARITY OK` + 五门槛全绿。
> + 第 414 批（**战斗 HUD 的纯助手**：`ui/combatHud.js` 的队友进度行、联防 / 最终攻势的层下标与翻页、
> 「等待队友 / 观战 / 观察某人」提示条件）。
> `Sim/CombatHud.cs`：`ProgressLine`（done → ✓ / null；否则 `resolved ?? killed` / `total`，缺一即 `•••`）、
> `LayerIndex`（`layer || 'ALL'`，找不到 0）、`LayerStep`（没有层 / 没有回调不动、两端夹取、同值不动）、
> `ClientFlags`（观察某人时让出「等待 / 观战」，有层才是左右半场）。
> 对拍：新 `tools/dump-combathud.mjs`（9 组进度 / 8 组下标 / 3×9 组翻页 / 7 组提示条件）→
> `PARITY OK` + 五门槛全绿。
> + 第 415 批（**敌方情报面板的纯助手**：`ui/enemyDrawer.js` 的行标记 / 总数、领袖兜底、阵营名、排名样式、
> 回合标题与行内小标签）。
> `Sim/EnemyDrawer.cs`：`TAG`（领袖 / 悬赏 / 护卫）、`TotalCount`（JS `+` 语义：遇字符串拼接、缺键是
> undefined、null 当 0）、`Boss`（bosses 表优先，重构首领按敌人表 `{enemyKey, name}` 兜底）、`TagLabel`、
> `FactionLabel`（去「特训敌人·」前缀）、`RankClass`、`RoundLabel`（`?? '-'`）、`HeaderLine`、`RowChips`。
> 对拍：新 `tools/dump-enemydrawer.mjs`（4 组总数 / 8 组领袖 / 7 组标记 / 4 组阵营 / 4 组排名 / 4 组回合 /
> 3 组标题 / 4 组小标签）→ `PARITY OK` + 五门槛全绿。
> + 第 416 批（**交流表情的视图逻辑**：`ui/emotes.js` 的 `ensureEmoteCss` / `EmoteArt` 三态 / `EmoteBubble` 的
> 时长·样式·标签 / 轮盘 `go` 与 `send` 门禁 / 按键 / 橡皮筋拖拽 / 交流按钮贴图）。
> `Sim/EmoteView.cs`：`EnsureEmoteCss`（只在没有链时注入一次）、`ArtDisplay`（image / pending / glyph）、
> `BubbleLife`（≥300、`Number(ttl) || 3000`）、`BubbleStyle`、`BubbleA11y`、`GoPage`（夹取 + 方向）、
> `SendGate`（拖动后的点击吞掉、冷却 / 禁用 / 未知表情不发）、`WheelKey`（只认 ←→、输入框与修饰键不接管）、
> `DragDx`（首末页橡皮筋 ÷3）、`DragMoved`（8px）、`EndDragStep`（取消 0，否则 40px 阈值）、`ButtonSprite`。
> 对拍：新 `tools/dump-emoteview.mjs`（4 组 CSS / 6 组显示 / 8 组时长 / 4 组样式 / 3 组标签 / 9 组翻页 /
> 6 组门禁 / 7 组按键 / 5 组橡皮筋 / 6 组阈值 / 12 组抬手 / 4 组贴图）→ `PARITY OK` + 五门槛全绿。
> + 第 417 批（**房间小助手**：`screens/room.js` 进入会话的名字清洗、UI 贴图查找、邀请链接、插件编辑门）。
> `Sim/RoomExtras.cs`：`EnterSession`（洗名字 → 存本地 → 标记已进入 → `updateStore` → 网络改名，
> 空名 / 同名校验交给调用方）、`FindUiAsset`（按名字顺序查 `ui` 清单，命中即返回）、
> `InviteLink`（`encodeURIComponent` 修正 `!'()*`；联机加 `&node=...`；`currentNode` 缺省用
> `location.host`）、`CanEditRoomMods`（未开战 + `hostId === myId` + 没有「非 bot 且已准备」的座位；
> 座位走 `RoomSeats.NormalizeSeats`）。
> 对拍：新 `tools/dump-roomextras.mjs`（从 `ui/playerName.js` 导入真实 `sanitizeName`；5 组进入 /
> 6 组贴图 / 5 组链接 / 7 组编辑门）→ `PARITY OK` + 五门槛全绿。
> + 第 418 批（**对局意图的纯逻辑**：`ui/gameActions.js` 的 payload 造型、成功音效、失败自愈与刷新单飞）。
> `Sim/GameActions.cs`：`SUCCESS_SFX` 表、`SuccessSfx`（`opts.sfx === undefined` 才查表，空串 / false / 0 都不播）、
> `IsPlacementIntent` / `ErrorAsksPublicFull`（落点类 + BAD_TILE / BAD_TARGET）、`CanAskPublicFull`（2s 节流，
> 时钟倒退也放行）、`TryBeginRefresh` / `EndRefresh`（单飞门）、`UnequipAllowed`（房间档或玩家档）、
> `MoveFields` / `EquipFields` / `ArtFields` / `ChoiceFields` / `WatchFields` / `OfferFields` / `PauseFields`
> （`dir` 真值、`replaceUid` 用 `Number.isInteger`、`choiceId === undefined` 才省键、`playerId` 非空字符串、
> offer 缺键按 undefined 交给 `JsJson.Stringify` 丢掉）。
> 对拍：新 `tools/dump-gameactions.mjs`（按源码原样抄出 `act` 控制流 + 替身；11 移动 / 8 装备 / 5 战术 / 5 选项 /
> 6 观察 / 32 offer / 8 暂停 / 12 音效 / 8 组失败节流 / 7 步刷新 / 7 组卸下）→ `PARITY OK` + 五门槛全绿。
> + 第 419 批（**重刷本局投票的判定**：`ui/setupReroll.js` 的房主 / 自己 / 全员连接 / 投票资格与按钮可用性）。
> `Sim/SetupReroll.cs`：`Facts`（`host` 用严格 `===`（undefined 与 null 不等）、`me` 是唯一未离场的座位、
> `allConnected`、`voter` / `agreed` 用 SameValueZero 的 `includes`、`visible = vote || (host && me)`、
> 四个按钮 = 资格 && online（+ 重刷还要 allConnected）、`setupRevision ?? 0`、票数与总人数）、
> `VoterRows`（按 voters 顺序，名字缺失退回 id）。
> 对拍：新 `tools/dump-setupreroll.mjs`（11 组 pub × 5 个 myId × 4 个 hostId × 2 在线 = 440 行事实 + 11 组票行）→
> `PARITY OK` + 五门槛全绿。
> + 第 420 批（**选择模拟协议左图的等距几何**：`ui/protocolScene.js` 的 iso 投影 / 线框 / 摆位）。
> `Sim/ProtocolScene.cs`：`Iso`（X 右上、Y 右下、Z 上，S=15、原点 230/400）、`Pt`（自实现的 `toFixed(1)`：
> 平局取较大 n，负数平局向零）、`Poly`、`CountFor` / `SpikeCountFor`（未知难度回落）、`Defenders`（两平台
> 4×6 交替填、取前 n、按屏幕 y 稳定排序）、`BoxFaces` / `HullFaces`（侧面 / 正面 / 顶面）、`SeamLines`、
> `PadPolys`、`GridLines`、`SpikeTriangle`（`Math.hypot` 的缩放实现，法线 7px）、`SpikePaths`、`MastTop` /
> `CallAt` / `DefLabel` / `Callout`。
> 对拍：新 `tools/dump-protocolscene.mjs`（10 组 iso / 9 组摆位 / 6 个难度 / 8 个方块 / 5 条拼缝 / 2 个平台 /
> 两族网格 / 7 条尖刺 / 7 个标签 / 标注框）→ `PARITY OK` + 五门槛全绿。
> + 第 421 批（**战斗音乐接管**：`ui/battleMusic.js` 的 key 判定、存盘归一、快照、选曲与 want 合取）。
> `Sim/BattleMusic.cs`：`IsBattleKey`（除 lobby 外的字符串）、`Normalize`（对象 + 非空 url；`String(id || url)`、
> `String(name || '')` 截 180）、`Snapshot`（`id/name || ''` 保留原值、`hasTrack`）、`Pick`（`String(track.id)`
> 区分 undefined / null）、`Want`（战斗 + 有曲目 + 没播坏 + 没静音 + 可见 + 首领曲未接管）。
> 对拍：新 `tools/dump-battlemusic.mjs`（20 组归一 / 5×4 快照 / 9 组选曲 / 9 个 key / 64 组 want）→
> `PARITY OK` + 五门槛全绿。
> + 第 422 批（**皮肤选择器的判定**：`ui/skinPicker.js` 的全局可见门 / 瓦片取图 / 预览 / 点击动作）。
> `Sim/SkinPicker.cs`：`Section`（id 非空 + 清单就绪 + 全局有可穿外观 + 过滤后非空才显示；每行补
> `art = portrait || avatar || null` 与 `face = avatar || null`；预览只找非默认行，取
> `illust || portrait || avatar`；`count = rows - 1`）、`TileChosen`（默认行 = 没穿皮肤）、
> `TileAction`（已选皮肤 → preview；默认行 → clear；否则 pick）。
> 对拍：新 `tools/dump-skinpicker.mjs`（5 份清单 × 4 干员 × 2 就绪 × 3 份存档 = 120 组 section /
> 6 组预览 / 4 组瓦片）→ `PARITY OK` + 五门槛全绿。
> + 第 423 批（**屏级小助手**：延后选择的奖励胶囊、折起商店立绘的画布适配、剪贴板宿主与选中核对、
> 回合提示的美术就绪门）。
> `Sim/RewardPill.cs`（`priv.shop.rewardOffer` 有槽且延后才画；接 `Shop.OfferHeader` 的 icon / pill / queued）、
> `Sim/ShopUpFigure.cs`（`Fit`：CSS × dpr 取整、至少 1、`k = w / 162`、镜像 `-0.43k`、原点 `(123,229)`）、
> `Sim/ClipboardPlan.cs`（临时域样式、焦点陷阱内挂进对话框、`[0, len]` 选中核对）、
> `Sim/TurnArt.cs`（`TURN_BANNER_MS=1700` / `TURN_POPUP_MS=1200`、横幅与圆盘的贴图清单、
> `Gate`：只有第一次 Begin 有效、缺 URL 停在 false、任一张失败置 −1、全部加载才 true）。
> 对拍：新 `tools/dump-screenassist.mjs`（14 组 priv × 2 / 5×3×4 组适配 / 4 组宿主 / 5 组选中 /
> 7 组加载时序）→ `PARITY OK` + 五门槛全绿。
> + 第 424 批（**局内开发者面板的纯逻辑**：`ui/devPanel.js` 的搜索 / 数值框 / 三处 overrides / 载荷 / 选中态）。
> `Sim/DevPanel.cs`：`SECTIONS`、`Matches`（trim + 小写 + 字段是字符串才比）、`NumOf`、`Number`（JS 的
> Number(string)：空串 0、带符号的 0x/0b/0o 是 NaN、只认精确的 `Infinity`、指数溢出仍是 Infinity）、
> `TruncNum`、`StatsOverrides`（`!== '' && isFinite`，0 也写）、`OpOverrides`（还要求 `+v !== 0`）、
> `SpawnEnemyFields`（数量至少 1）、`ShopSlotsFields`、`StageCellOn` / `BossCellOn`、`StatText`。
> 对拍：新 `tools/dump-devpanel.mjs`（5 查询 × 5 字段组 / 11 数值 / 21 文本 / 7 组 stats / 10 组干员 /
> 8 组生成 / 6×6 槽位 / 5×3×2 选中 / 4 组详情）→ `PARITY OK` + 五门槛全绿。
> + 第 425 批（**下载素材与恢复对局两个屏级助手**：`ui/assetDownload.js` 的显示、`ui/resumeMatch.js` 的流程）。
> `Sim/AssetDownloadView.cs`：`Busy`（preparing / downloading）、`Status` / `Label` / `ActionLabel`（按 phase）、
> `Counts`（`cached || 0`、`missing = max(0, total - ready)`、MB 用 JS 的 `toFixed(1)`、失败行只取前 30、
> `total > 0` 才画「缺少」、`total || 1` 作进度上限）。
> `Sim/ResumeMatch.cs`：`Visible`（有可恢复项）、`CanClose`（!busy）、`ResumeSteps`（entered → patchSession →
> close → setName → connect）、`RowLabel`（名字 / 同盟码的兜底）、`FAIL_TEXT`。
> 对拍：新 `tools/dump-screenstatus.mjs`（12 组下载状态 × 5 项 / 3 组可见 / 2 组关闭门 / 4 组恢复步骤 /
> 5 组行文案）→ `PARITY OK` + 五门槛全绿。
> + 第 426 批（**简报屏的判定**：`screens/briefing.js` 的单人 / 就绪人数 / 首领卡 / 战场池 / 准备按钮）。
> `Sim/BriefingScreen.cs`：`Facts`（`solo = room.mode === 'solo' || modeId 含 'single'`、`sortedPlayers` 与
> `ready` 计数、`me` / `reroll`、重构首领优先（`recon.bossKey` → enemy，否则 `bossId` → boss → enemy）、
> `bossIconKey`（`iconId || reconBossKey`）、能力条目（重构形状过滤 TITLE 取 3；官方 slice 3）、
> `bossRound = mode.bossRound ?? pub.lastRound ?? 14`、`stage.name || stageId || '—'`、
> 战场池文案（>1 随机 / =1 固定 / 否则空）、`factionTypes`、按钮三态与禁用门、`setupRevision ?? 0`）。
> 对拍：新 `tools/dump-briefing.mjs`（13 组 pub × room × myId，含空的 / 重构 / 缺表 / 单人等）→
> `PARITY OK` + 五门槛全绿。
> + 第 427 批（**上局战绩（本机那份）**：`screens/records.js` 的最近已结算、展示换算、统计与玩家块）。
> `Sim/RecordsLocal.cs`：`LastLocalRecord`（只认 `end === 'settled'`，`Number(t)` 最大）、`FromLocal`
> （总伤害、`selfId` 座位、`damageSharePct = round(dmg/total*1000)/10`、`roundsPassed` 双层兜底、
> `stats` 非对象给 `{}`、`purchases: null`）、`Fmt`（`Math.round(Number || 0)` + en-US 千位逗号）、
> `StatValue`（输出占比 `%`；`buys` 用 `stats.buys ?? purchases 求和`）、`PlayerBlock`（`layers > 0 || active` 的盟约、
> 购卡明细与 `kindLabel`、`hasStats`）、`MetaParts`（结果 / 回合 / 房间码 / 是否画结束时间）。
> 对拍：新 `tools/dump-recordslocal.mjs`（9 组记录表 / 9 组本机换算 / 9 个数字 / 8×9 单格 / 5×2 玩家块 / 4 组总览）→
> `PARITY OK` + 五门槛全绿。
> + 第 428 批（**助战选择器的界面判定**：`screens/support.js` 的同步文案 / 自动收起 / 入口徽标 / 行文案）。
> `Sim/SupportScreen.cs`：`SYNC_TEXT`（7 态）与 `SyncText`（未知状态原样返回）、`ShouldAutoClose`
> （简报打开的离开 INFO_CHECK 就收，否则刚进对局时收）、`Button`（徽标数用 `sanitizeSupport` 裁剪后的长度；
> 没卡池不禁用、没开启禁用）、`Row`（名字兜底、`tier 阶 · 子职业`、已选 / 名额已满、三种 title、头像占位字）。
> 对拍：新 `tools/dump-supportscreen.mjs`（真 supportModel；11 个同步态 / 6×4×4 收起 / 5×7 入口 / 6×4×2 行）→
> `PARITY OK` + 五门槛全绿。
> + 第 429 批（**对局内共用组件**：`ui/gameComponents.js` 的纯助手）。
> `Sim/GameComponents.cs`：`DiyToken`（backups.tokens 的 own key）、`IsGoldenPiece`（golden / isGolden / `_b` 且非装备）、
> `ChessForPiece`（正式 id 查不到再补 `recon_`）、`FirstGlyph`（按码点取首字）、`ThumbFacts`（四种 kind 的名字 /
> 层级 / 金框 / 角标类 `clamp(t|0,1,6)` / 召唤 / 替补）、`GearPath`（24×24 偶奇齿轮，参数可调）、`GLYPHS`、
> `LpDisplay`（`Number.isFinite` 才显示数值、`min(value, trunc(pending))`、`−N` 用 U+2212）。
> 对拍：新 `tools/dump-gamecomponents.mjs`（4 组齿轮 / 11 组缩略图 / 9 组 LP / 6 组金卡 / 5 个回查 /
> 5×6 自选召唤 / 5 组首字）→ `PARITY OK` + 五门槛全绿。
> + 第 430 批（**界面插件宿主助手**：`ui/pluginFrame.js` 的槽位 / 存储 / welcome / 挂载门）。
> `Sim/PluginFrameHost.cs`：`Feeding`（未关 + 仍是当前记录 + ready + 加载计数在入口）、`PreferredSlot` /
> `AutoGrantPick`（只认四个 UI_SLOTS，先「有元素且没被占」再「没被占」）、`CompareByPluginName`（名字 → id）、
> `LoadEntries`（`sp.plugin.<id>.` 前缀 + 命名空间校验 + 跳过 null）、`WelcomePrefs`（≤32 条、跳过意图键、
> 只发 ≤4096 字符串 / 有限数 / 布尔）、`LimitElapsed` / `TryNoteLimit`（2s）、`SyncWant`（≤8、跳过 blocked）、
> `MountPlan`（rel + frameFiles[rel] 的 sha → `framePageUrl`，declared 只留字符串）。
> 对拍：新 `tools/dump-pluginframehost.mjs`（真 shared/plugins/ui.js；24 组可喂 / 7×4 首选 / 7×4×3 自动授予 /
> 7 组排序 / 11 条存储 / 4 组 welcome / 6 组限速 / 5×3×3 挂载清单 / 7×2×3 挂载计划）→
> `PARITY OK` + 五门槛全绿。
> + 第 431 批（**干员持有页**：`screens/ownership.js` 的过滤 / 层级 / 卡片两侧）。
> `Sim/OwnershipScreen.cs`：`VisibleList`（仅看未持有）、`RomanLabel`（`ROMAN[tier]` 越界无值）、`EmptyText`、
> `CardFacts`（替补摘要、`S{index+1}` 槽、名字 / 无障碍文案 / 标题、职业行 `profName + · 子职业`、
> 替补行 `profName + · S1 技能`、两处占位字、`standInCharId || ''`）。
> 对拍：新 `tools/dump-ownershipscreen.mjs`（真 ownershipModel + loadoutModel.profName；4×2 过滤 / 8 层级 /
> 2 空文案 / 5×2 卡片）→ `PARITY OK` + 五门槛全绿。
> + 第 432 批（**共用 UI 组件的纯部分**：`ui/components.js` 的图标表与显示助手）。
> `Sim/ComponentsUi.cs`：`ICONS`（35 个 24×24 路径 + `eo`）、`Roman`（`n|0`）、`TierLevel`（`clamp(t|0||1,1,7)`）、
> `HasDeadline` / `SecondsLeft`、`DoctorNo`（FNV-1a 按码点 + `imul` 低 32 位 + 取模 10000 补四位）、
> `PingInfo`（off / low<60 / medium<200 / high，数值封顶 9999）、`DifficultyInfo`（重构 ABYSS 的名字、
> 颜色与图标键都按**原样**大小写查表）、`ProgressInfo`、`CountdownInfo`（`--`、两位补零、五格量表）。
> 对拍：新 `tools/dump-componentsui.mjs`（真 shared/constants 难度表；35 图标 / 9 罗马 / 8 层级 / 5 期限 /
> 7 编号 / 8 延迟 / 7×6 难度 / 8 进度 / 9 倒计时）→ `PARITY OK` + 五门槛全绿。
> + 第 433 批（**成就面板的数据**：`ui/achievements.js` 的账号卡 / 等级 / 称号 / 纪录空态 / 本机奖杯）。
> `Sim/Achievements.cs` 补：`Level`（`max(1, trophyLevel)`）、`CardFacts`（`total > 0` 才用，进度夹 [0,total]）、
> `TitleRows`（名字走注入的 t，count 用 `|| 0`）、`NoMaxima`（三张纪录卡都没有值）、`TrophyRecords`
> （同盟 + 非 quit + 有 id，自身奖杯 floor 后 > 0）、`LocalTrophies`。
> 对拍：新 `tools/dump-achievementpanel.mjs`（真 stats.selfRowOf；9 等级 / 8 卡 / 4×3 称号 / 4 空态 /
> 10 组记录 / 6 组本机总数）→ `PARITY OK` + 五门槛全绿。
> + 第 434 批（**设置的写入口**：`ui/settings.js` 的文字大小回落 / 设置浅合并 / 逐干员配音 / 快捷键文案）。
> `Sim/UiSettings.cs` 补：`ApplyTextSizeValue`（不在 `TEXT_SIZES` 四档 → `sm`）、`UpdateSettings`（浅合并后
> 走同一条 `sanitizeSettings`）、`SetVoiceLangByChar`（面板唯一的写入口：`''` / null 清掉这一格，其余写进去；
> 过同一份清洗后**双向核对**——写进去的真的是它、清掉的真的不在，否则一个字都不改，返回 `{ok, settings}`）、
> `StrictEq`（null 与 undefined 严格不等）、`HotkeyLabelOf`（`hotkeyLabel(keys[action])`，缺键走 undefined）。
> 对拍：新 `tools/dump-settingswrite.mjs`（真 gameLogic 的 sanitizeSettings / sanitizeVoiceLangByChar /
> hotkeyLabel；8 文字大小 / 5×6 合并 / 5×4×5 配音 / 4×4 快捷键）→ `PARITY OK` + 五门槛全绿。
> + 第 435 批（**工坊包的 ZIP 读写**：`shared/zip.js` 的 CRC-32 / 写侧 / 读侧 / 名字解码）。
> `Sim/Zip.cs`：`Crc32`；`ZipWrite`（名字按 UTF-16 码元排序、固定 1980-01-01 的 DOS 时间戳、deflate 只在
> 真的更小时才用否则退回 store、偏移与中央目录逐字节拼；deflate 可注入，默认 `DeflateStream`）；
> `ZipRead`（EOCD 从尾部回溯、条目数 / 总字节 / 单条 / 名字四道上限，全部拒绝码：
> `ZIP_TRUNCATED` / `ZIP_BAD_EOCD` / `ZIP64_UNSUPPORTED` / `ZIP_MULTI_DISK` / `ZIP_TOO_MANY_ENTRIES` /
> `ZIP_TOO_LARGE` / `ZIP_ENTRY_TOO_LARGE` / `ZIP_TOTAL_TOO_LARGE` / `ZIP_BAD_CENTRAL` / `ZIP_BAD_LOCAL` /
> `ZIP_BAD_METHOD` / `ZIP_ENCRYPTED` / `ZIP_BAD_NAME` / `ZIP_DUPLICATE_NAME` / `ZIP_NAME_MISMATCH` /
> `ZIP_CRC_MISMATCH` / `ZIP_INFLATE_FAILED`）；`DecodeEntryName`（bit 11 承诺 UTF-8 → 0x7075 Info-ZIP
> Unicode Path（CRC 对上才认）→ 严格 UTF-8 → GBK（`TextDecoder` 的 fatal 语义，解不出就拒）→ 拒绝）；
> `NameProblem`（绝对路径 / 反斜杠 / 盘符 / `.` `..` 与空段）；目录条目跳过但名字照样过检。
> 注：GBK 在 .NET（Core）要 CodePages 提供者 —— 端口按名字反射注册（Unity 的 Mono 自带），
> 对拍工程则直接引用 `System.Text.Encoding.CodePages`。
> 对拍：新 `tools/dump-zip.mjs`（5 组写用例逐字节比，deflate 由 dump 注入 zlib 输出；41 个读用例
> 覆盖全部拒绝码与名字的三条解码路；8 个直接解码用例）→ `PARITY OK` + 五门槛全绿。
> + 第 436 批（**面板声明与门禁的纯层**：`ui/extensions.js` 的挂载点 / 快照 / 能力 / 门禁判据那一半）。
> `Sim/UiPanelDecls.cs`：挂载点闭集（复用 `WorkshopDecls` 的那几张表）、`MOD_PANEL_CREATED`、`SLOT_KEY_ATTR`、
> `PREFS_MAX_KEY` / `PREFS_MAX_VALUE`、`PANEL_SEND_TYPES`、`VOICE_CHAR_ID_RE` 与五个 `CLIENT_*` 拒绝码、
> `THEME_VAR_RE`；`SlotSelector`、`HostKeyOf`、`ReadonlySnapshot`（按引用缓存的深拷贝）、`ScreenSnapshot`
> （先剥 token / 密码这类私钥再冻一份，环 → null）、`SanitizeModAvatar`（null = 清除 / `''` = 坏值 / 字符串 = 就画它）、
> `SanitizeModName`（剥控制码 + trim + 截 12）、`CapabilityIssues`、`ReadGate`（点分路径，数组另有 `length` 与
> 规范下标 `0` / 非 `00`）、`ComparePanels`（order → 包 id → 面板 id）、`IsPanelId`。
> 注：`extensions.js` 本身 import vendor preact / store / net，Node 里起不来，所以 dump 按源码逐字抄判据，
> 但真值（`APPEARANCE_LIMITS` / `AVATAR_*_RE` / `NAME_MAX_LEN`）直接从 shared 模块 import。
> 对拍：新 `tools/dump-paneldecls.mjs`（11 组常量 / 3 选择器 / 5 宿主键 / 7×4 能力 / 4×14 门禁 / 4 快照 /
> 2 只读 / 12 头像 / 10 昵称 / 5 面板排序 / 3 对比较 / 9 面板 id / 6 主题变量 / 4 配音 id）→ `PARITY OK` + 五门槛全绿。
> + 第 437 批（**对局屏的三块小组件**：`screens/game/` 的 standInTags / early / marks）。
> `Sim/GameScreenBits.cs`：`STATE_EV` 与 `KeepEarly`（带状态的事件，加上 `shared/protocol.js fxForm` 会换形态的
> `fx`）、`AudioEarly`（声音只收 `spawn`）；`StandInPieces`（自己的 hand → temp → board 里、`standIns` 命中的棋子，
> 给 `{ uid, label, name, area, tip }`，缺 `kind` / 非整数 `uid` 跳过）与 `DiyPieces`（`priv.diy` 命中且 fill 合法的
> 棋子，`label` 是「自选」、带 `diy: true`）；`HUD_HZ_MS = 200`、`SEL_RANGE` / `MERGE_HL` 两组高亮样式。
> 对拍：新 `tools/dump-gamescreenbits.mjs`（真 gameLogic 的 ownStandIn / standInLabel / standInTip / ownDiyRecord；
> 20 个事件 / 6 组补位 / 5 组自选 / 3 个标记常量）→ `PARITY OK` + 五门槛全绿。
> + 第 438 批（**本地战斗运行器的纯判据**：`battle/runner.js` 的快进预算 / 积压压缩 / 帧预算 / 联防标记）。
> `Sim/BattleRunnerBits.cs`：`CATCHUP_TICKS` / `HELD_MAX` / `EV_SLICE` / `RATE_MIN` / `RATE_MAX` / `RATE_STEPS` /
> `LOST_RESULT_CODES`；`KeepsState`（带状态的事件 + `fxForm` 形态 fx，含 `leak`）、`CompactHeld`（`status` 只留
> 每个（单位, 状态）的最后一条、`skill` 每个单位留最后一条，其余原序保留）、`TicksPerFrameCap`
> （`max(8, ceil((Number(speed) || 2) * 4))`）、`UniteLeftMark`（`killed:leakedCount:total:enemies.length:finished`）。
> 对拍：新 `tools/dump-battlerunner.mjs`（16 个事件 / 12 条积压 / 10 档倍速 / 4 组结算对象 / 7 个常量）→
> `PARITY OK` + 五门槛全绿。
> + 第 439 批（**调配 / 持有 / 自选 / 冲突的写入口**：`ui/loadoutSync.js` 的 reducer 那半）。
> `Sim/UiLoadoutWrites.cs`：`SetEntries` / `SetOpsMap`（清洗后写 store + 立刻落盘的 pref）、`ApplyLoadoutEntries`
> （清洗后计数 `applied` / `dropped`；**清洗后什么都不剩就一个字都不改**；带 `ops` 时先写 ops 再按新 ops 落盘）、
> `SetNotOwned` / `ApplyOwnershipImport`（`asked` 按**清洗后**的 id 数算）、`SetDiyPicks` / `ApplyDiyImport`
> （`asked` 按 `cleanPicks` 的槽位数算）、`SetConflictPick`（选默认赢家 = 清掉这一格）。
> 顺带修掉 `ConflictModel` 的两处空键崩溃（`ConflictCandidates` / `WithConflictPick` 的 `chessId == null`）
> —— JS 的 `chess[null]` 与 `delete next[undefined]` 都是无操作。
> 对拍：新 `tools/dump-loadoutwrites.mjs`（真 chess.json + 四个真模型模块；3 组状态 / 6 组 entries / 5 组 ops /
> 4 组持有 / 4 组自选 / 5 组冲突 / 2 组包选择）→ `PARITY OK` + 五门槛全绿。
> + 第 440 批（**工坊包的本地持有判据**：`mods/sync.js` 的 URL / 缺件 / 重算哈希）。
> `Sim/UiModSync.cs`：`CATALOG_URL` / `DEFAULT_CONCURRENCY` / `DEFAULT_RETRIES` / `FILE_TIMEOUT_MS`、`ModKey`、
> `FileUrl`（逐段 percent-encode，按 **JS encodeURIComponent** 的保留集，分隔符不编码）、`FilesOfPack`
> （摊平成带 `packId` 的条目）、`Missing`（只看存在性、按目录顺序、`packIds` 收窄）、`LocalPackHash`
> （用**本地字节**重算服务端同一个 `modManifestDigest`；缺文件 / 缺 contribution / `verifyBytes` 下字节不符 → null）、
> `LocalSetDigest`（整组摘要；任何一个不完整 → null；按 id 排序后 `modDigest`）。
> 对拍：新 `tools/dump-modsync.mjs`（真 modIdentity 的 modManifestDigest / modDigest / sha256Hex；
> 4 个 URL / 2 组目录展开 / 5 种本地持有 / 空集与坏条目 / 2 个整组摘要 / 无目录）→ `PARITY OK` + 五门槛全绿。
> + 第 441 批（**大厅背景**：`ui/hubBackdrop.js` 的主题 / 偏好清洗 / 程序化天际线）。
> `Sim/HubBackdrop.cs`：`HUB_THEMES` / `THEME_IDS` / `PREF_KEY` / `MAX_EDGE` / `MAX_FILE` / `MAX_VIDEO_BYTES`；
> `LoadBackdropPref`（缺键 = undefined → 默认值，与存进去的 null → 0 区分开）、`SceneOf` / `BackdropTheme`
> （主题 / `photo` / `blank`）；`Rng`（imul + `>>> 0`）、`RidgePoints`（中点位错 65 点）、`YAt` / `Edge` / `Area`
> （JS `toFixed(1)` 的平局取较大 n）；`FAR` / `MID`（要塞台地）/ `NEAR`、`FORT`（雉堞墙 + 仓 + 主楼 + 桅杆）、
> `MASTS` / `MAST_TOPS` / `BEACONS` / `WINDOWS`、`MOTES`（26 粒）与 `STARS`（46 颗，`toFixed(2)` 的 `box-shadow` 串）。
> 对拍：新 `tools/dump-hubbackdrop.mjs`（主题 4 / 偏好 6 / 背景 5 / 三条山脊各 65 点 / 6 个 yAt / edge / area /
> 堡墙 / 桅杆 / 信标 / 窗 / 浮尘 / 星点）→ `PARITY OK` + 五门槛全绿。
> + 第 442 批（**相机视图计划**：`render/app/view.js` 的纯部分）。
> `Sim/Render/ViewPlan.cs`：`ShowsPen`、`ViewKind`（`hidden` → `boss`、boss 行 prep → `bossPrep`、不认识 → `normal`，
> rect 按地图窗口归一）、`PrepFieldOf`（首领场一半 / 双半场自己那半 / 普通带）、`BoardArea`（3D 区，预览区只属于 pen；
> 普通 / 联防去掉预览区一行）、`BandFor` / `FieldRows`（2D 行带与活动行）、`PenShown` / `LeaderShown`（飞行中按两端）、
> `RestView` / `FlightView`（两端区取并集、行带取包络）、`BoardPreference`（`?board=` 优先，只认 `2d` / `3d`）。
> 注：`view.js` 是纯模块，dump 直接 import 真模块（不抄判据）。`switchableBox`（DOM / Pixi 句柄）不在这一层。
> 对拍：新 `tools/dump-viewplan.mjs`（9 种相机种类 × 4 组 opts × 2 张布局 / 8 条飞行 / 7 组棋盘偏好）→
> `PARITY OK` + 五门槛全绿。
> + 第 443 批（**房间对齐判据**：`mods/align.js` 的数据面与「我有没有这个房间的包」）。
> `Sim/UiModAlign.cs`：`ROOM_DATA_PREFIX` / `DATA_PREFIX`、`RoomDataBase`（声明的摘要合法且不同于过程集 → 房间面，
> 否则 `/data/`）、`PlanAlignment`（房间声明的每个包用 `LocalPackHash(verifyBytes)` 重算并与目录的 `hash` 比；
> 整组 `modDigest` 必须等于房间声明的 `digest`；目录没有的包进 `unknown`；`missingFiles` 只数存在性）、
> `MissingPackIds`（`ok === false` 的 id，未知包也算）。
> 对拍：新 `tools/dump-modalign.mjs`（直接 import 真 align.js；4 种本地持有 × 7 组房间声明 / 7 组数据面）→
> `PARITY OK` + 五门槛全绿。
> + 第 444 批（**工坊存储的键与内存后端**：`mods/store.js` 的可移植那半）。
> `Sim/UiModStore.cs`：`MOD_PREFIX` / `ModKey`、`SafeModKey`（非空 ≤ 1024、无 NUL / 反斜杠、不以 `/` 开头、
> 无空段 / `.` / `..`）、`AsBytes` / `SizeOf`、`MemoryBackend`（`has / read / write / remove / list(prefix) / usage`，
> 读写都按字节复制 —— 读出来的数组改不动里面的值；`list` 前缀过滤 + 码元排序）。
> 对拍：新 `tools/dump-modstore.mjs`（直接 import 真 store.js；13 个键形状 + 13 步脚本：写、读、改副本、list 前缀、
> usage、删）→ `PARITY OK` + 五门槛全绿。
> + 第 445 批（**本地模拟的装载判据**：`battle/simLoader.js` / `simHost.js` / `rehearsal.js`）。
> `Sim/BattleSimLoad.cs`：`SIM_DATA_FILES`（11 个数据文件）、`MissingDataIds`（缺失或不是对象 → 不跑）；
> `TraitRuntimeHash`（garrisons 里带 `operatorTrait` 的 `runtime` 必须全是同一条 64 位小写 hex，否则抛错；
> 没有钉 → null）、`WORKER_TIMEOUT_MS` / `WORKER_LOAD_TIMEOUT_MS`、`WORKER_URL` / `MAX_PENDING_TASKS`、
> `RehearsalSpecsAreOfficial`（带非空 `cs` 的 spec 不是彩排 Worker 的活）。
> 对拍：新 `tools/dump-battlesimload.mjs`（真 simLoader / simHost 的常量；4 种数据清单 / 9 组钉 / 7 组 spec）→
> `PARITY OK` + 五门槛全绿。
> + 第 446 批（**三块小判据**：`render/app/tune.js` 的常量、`ui/matchChrome.js` 的退出文案与暂离结束、
> `ui/skins.js` 的皮肤写入口）。
> `Sim/FieldTune.cs`：`CAMERA_MS` / `PEN_CAMERA_MS` / `FOLD_CAMERA_MS` / `BOARD3D_RETRY_MS` / `BOARD3D_STABLE_MS` /
> `RANGE_GROUPS` / `LEADER_HIT_STYLE` / `CHAIN_KINDS` / `DROP_PENDING_MS` / `DRAG_HOLD_TILES` / `DEPLOY_REPLAY_MS`。
> `Sim/UiMatchChrome.cs`：`EXIT_TEXT`（独立模拟的休整期文案）与 `AwayEnds`（`match.public` 被清掉或结算到了 →
> 暂离旗标结束）。`Sim/UiSkinsWrites.cs`：`SKINS_PREF` / `SKINS_KEY` / `SKINS_SYNC_KEY`、`SetSkins` / `SetSkin` /
> `ClearSkin`（本来没有选择就什么都不做）/ `SkinFor`。
> 对拍：新 `tools/dump-uiextras.mjs`（真 tune.js；11 个常量 / 7 组暂离 / 6 组皮肤 × 7 种设置 × 6 种清除）→
> `PARITY OK` + 五门槛全绿。
> + 第 447 批（**面板声明的复判**：`ui/extensions.js` 的 `normalize`）。
> `Sim/PanelNormalize.cs`：把线上面板声明判成规范化记录（`key` / `id` / `pack` / `slot` / `url`、整屏 `kind` +
> `screenRoute`、`wraps`、`order`、`gate`、`requires`、`styles`、`data`、`messages`），或一条具名拒绝并返回 null（绝不半落地）。
> 拒绝码：`CLIENT_BAD_PANEL` / `_BAD_PANEL_ID` / `_BAD_PANEL_SLOT` / `_BAD_PANEL_MODULE` / `_BAD_PANEL_ORDER` /
> `_BAD_PANEL_GATE`、`CLIENT_BAD_DECL_KIND`、`CLIENT_BAD_SCREEN_ROUTE`、`CLIENT_UNKNOWN_REQUIRE`、
> `CLIENT_BAD_PANEL_STYLE`、`CLIENT_WRAP_BAD_SHAPE` / `_UNKNOWN_COMPONENT` / `_BAD_MODE`。
> `extensions.js` 不能 import（vendor preact / store / net），dump 按源码逐字抄判据（与 paneldecls 同一做法）。
> 对拍：新 `tools/dump-panelnormalize.mjs`（51 条声明：非对象 / id / pack / kind / slot / url / order / gate /
> requires / styles / wraps 各形态 + 成功形状）→ `PARITY OK` + 五门槛全绿。
> + 第 448 批（**面板只读读数**：`ui/extensions.js` 的 `ctx.me` / `ctx.net` 读数 / `ctx.battle.damage`）。
> `Sim/PanelReads.cs`：`ReadMe`（一次取全：`playerId` / `name` / 房间展示面 `code` / `mode` / `difficulty` /
> `inMatch` / `mySeat` / `spectating` / `mods`）、`ReadVoice`（`{ global, byChar }`，逐干员键形状与配音闭枚举再判一次）、
> `NetStatus`（`status` 必须是字符串；`attempt` / `retryAt` / `ping` 只收有限数；`lastError` 两格）、
> `NetTransport`（`welcome.transport` 的四个键；拿不到 → null + `absent` / `bad-max`）、
> `BattleDamage`（逐玩家 / 逐单位伤害累计，`num` 取整口径与结果页一致；非对象 → `bad-shape`）。
> 对拍：新 `tools/dump-panelreads.mjs`（13 组状态 / 7 组设置 / 9 个连接快照 / 11 个 welcome / 7 份战斗读数）→
> `PARITY OK` + 五门槛全绿。
> + 第 449 批（**面板 session 写口**：`ui/extensions.js` 的 `setName` / `setAvatar` / `setPref` / `getPref` /
> `setVoiceLang`）。
> `Sim/PanelSessionWrites.cs`：`SetName`（清洗后为空 → `CLIENT_SESSION_BAD_NAME`；身份边界不齐 →
> `_NAME_UNAVAILABLE`；否则交给注入的 commit）、`SetAvatar`（形状 → `CLIENT_SESSION_BAD_AVATAR`、store 无 `set` →
> `_AVATAR_UNAVAILABLE`；写 `me.avatar` + `meAvatar` 偏好，协议判据放行时广播 `room.appearance`）、
> `SetPref` / `GetPref`（键 1..64、值只收 string / number / boolean / null、字符串 ≤ 512）、
> `SetVoiceLang`（`char_` 形状 → 配音闭枚举 / 空值清除 → 设置库注入 → 写成功，四个码逐个点名）。
> 对拍：新 `tools/dump-panelsession.mjs`（10 组昵称 / 10 组头像 / 12 组偏好写 / 6 组读 / 13 组配音，含副作用）→
> `PARITY OK` + 五门槛全绿。
> + 第 450 批（**面板 session 发送口**：`ui/extensions.js` 的 `session.send`）。
> `Sim/PanelSessionSend.cs`：闭枚举 `PANEL_SEND_TYPES`（不在表里 → `CLIENT_SEND_NOT_ALLOWED`）→ 没有发送口直接
> `false`（不点名，与 JS 一致）→ `room.appearance` 的 `picks` 增量并进本机选择（`mergeOwnAppearance`，整体替换前先
> 补齐）→ `{ t, ...out }` 交给共享 C2S 判据，判不过 → `CLIENT_SEND_BAD_SHAPE` 且**不发** → 放行时先触发一次重画，
> 再把**原对象**（不是 `msg`）交给 `net.send(type, out)`。
> 对拍：新 `tools/dump-panelsend.mjs`（18 组：白名单 4 组 / 换装合并 6 组 / 形状失败 2 组 / null 与数组字段 6 组）→
> `PARITY OK` + 五门槛全绿。
> + 第 451 批（**面板数据面与云配置面**：`ui/extensions.js` 的 `ctx.data` / `ctx.cloud`）。
> `Sim/PanelDataCloud.cs`：`DataGet`（非字符串 / 空名 → null 不点名；没在 `rec.data` 里声明 →
> `CLIENT_DATA_UNDECLARED`；首次读时把原始值做成冻结深拷贝并按表名缓存，undefined / null 都记 null）、
> `DataTables`、`CloudRead`（没注入 / 抛错 → `CLIENT_CLOUD_UNAVAILABLE`；返回值不是对象 → null 不点名）、
> `CloudApply`（没注入 / 抛错 → 同码 + false；返回值原样交回，判据在 cloudPrefs 一侧）。
> 对拍：新 `tools/dump-paneldata.mjs`（8 组表读：声明面 / null / undefined / 抛错 / 标量 / 数组 / 整屏；
> 云读 7 组 / 云写 6 组）→ `PARITY OK` + 五门槛全绿。
> + 第 452 批（**整屏三面**：`screenActions.request` / `enter` 与 `screenUi.render` / `clear`）。
> `Sim/PanelScreenActions.cs`：`Request`（活跃态 + 当前路由 → `CLIENT_SCREEN_ACTION_INACTIVE`；五个前缀 ∩ 共享
> `C2S` 表 → `_NOT_ALLOWED`；字段必须是普通对象、保留键 `t` / `rid` / 私钥 → `_BAD_FIELDS`；形状 →
> `_BAD_SHAPE`；无 `net.request` → `_NO_NET`；抛错 → `_FAILED`）、`Enter`（只有活跃 title 屏；空名 / 边界各自点名）、
> `UiRender`（宿主 + 活跃）/ `UiClear`（只看宿主）与 `CLIENT_SCREEN_RENDER_FAILED`。
> `UiPanelDecls.IsScreenPrivateKey`（与整屏快照同一份私钥表）。
> 对拍：新 `tools/dump-panelscreen.mjs`（16 组请求 / 6 组进入 / 5 组渲染 × 渲染+清除）→
> `PARITY OK` + 五门槛全绿。
> + 第 453 批（**挂载计划纯层**：`hostTargets` / `mountKeyOf` / 选屏与换屏判定）。
> `Sim/PanelMountPlan.cs`：`HostTargets`（已渲染的槽位优先、可重复宿主返回全部；一个都没有时只有四个
> `MOD_PANEL_CREATED` 浮层让宿主自己造，别的槽位返回空）、`MountKeyOf`（可重复宿主 `<面板>#<宿主键>`）、
> `DesiredScreen`（第一个路由匹配且没被拒绝的整屏）、`ScreenNeedsRemount`（键 / URL / 路由任一严格不等即重装）。
> 宿主元素不透明，`appendChild` 能力与宿主键以委托注入。
> 对拍：新 `tools/dump-panelmount.mjs`（8 组宿主解析 / 6 组挂载键 / 10 组选屏 × 换屏）→
> `PARITY OK` + 五门槛全绿。
> + 第 454 批（**样式注入与撤回**：`injectStyles` / `injectStylesOnce` / `installScreenBaseStyle` / `removeStyleList`）。
> `Sim/PanelDom.cs`：注册点唯一接触 DOM 的边界（`createElement` / `appendChild` / `setAttribute` / `setProperty` /
> `setText` / `remove` 与两个能力判定）；`Sim/PanelStyles.cs`：样式表按声明顺序做成 `<link>` 追加到 `<head>` 末尾、
> 没有宿主或造不出元素点名拒绝**整个面板**、按面板只注入一次、整屏基线样式（藏原生屏）复用已有元素、`dispose`
> 时按元素撤回并从全局列表摘除。
> 对拍：新 `tools/dump-panelstyles.mjs`（7 组注入 / 3 次去重 / 5 组基线样式 / 4 组撤回）→
> `PARITY OK` + 五门槛全绿。
> + 第 455 批（**挂载元素生命周期**：`ensureHost` / `unmountMount` / 宿主脱离与换身份判定）。
> `Sim/PanelMounts.cs`：`EnsureHost`（每个挂载键在容器里独占一个 `div.mod-panel`，缓存于 `hosts`）、
> `UnmountMount`（先叫 `unmount`，异常只记一行不外溢；随后 `remove()` 或回退 `parentNode.removeChild`，最后清
> `hosts` / `mounted`）、`DecideHost`（宿主 `!host` / `isConnected === false` / 真 DOM 父子关系变了 → 收掉重挂；
> 可重复宿主或身份没变 → 保留；不可重复槽位换了身份 → 收掉重挂）。`IPanelDom` 补 `ParentNode` /
> `CanRemoveChild` / `RemoveChild`。
> 对拍：新 `tools/dump-panelmounts.mjs`（3 组宿主创建 / 5 组收挂 / 10 组判定）→ `PARITY OK` + 五门槛全绿。
> + 第 456 批（**挂载循环判据**：`flush` 的面板预检与 `mountOne` 的模块判定）。
> `Sim/PanelFlush.cs`：`Precheck` —— 浏览器能力缺口 → `CLIENT_REQUIRES_UNSUPPORTED` + 一行玩家提示（`{0} 需要浏览器
> 支持 {1}…`）；`gate` 不是 store 路径 → `CLIENT_PANEL_GATE_UNKNOWN`；`gate` 暂时为假 → 这一轮跳过（不记账）。
> `DecideMount` —— import 失败 → `CLIENT_PANEL_IMPORT_FAILED`；没有 `mount` / default 导出时，只提供外观 / 加载源的
> 模块跳过，其余 → `CLIENT_PANEL_NO_MOUNT`；`MountThrew` → `CLIENT_PANEL_MOUNT_FAILED`。
> 对拍：新 `tools/dump-panelflush.mjs`（10 组预检 / 6 组模块判定）→ `PARITY OK` + 五门槛全绿。
> + 第 457 批（**主题变量**：`applyTheme` 与 `dispose` 的按名恢复）。
> `Sim/PanelTheme.cs`：`ApplyTheme`（`welcome.modTheme.vars` 只认 `--name` 形状与非空字符串值，坏名字 / 坏值跳过；
> 每个名字第一次写时记下原值，宿主不存在 / 没有 `style.setProperty` 时整次 `applied: 0`）、`RestoreTheme`
> （有原值写回、没有就 `removeProperty`；没有主题宿主时循环立刻停但记录表照样清空；单条抛错只记一行）。
> 对拍：新 `tools/dump-paneltheme.mjs`（10 组写入 / 4 组恢复 / 1 组无宿主）→ `PARITY OK` + 五门槛全绿。
> + 第 458 批（**组件级改写的纯层**：是否注册 / `registerWraps` 判定 / `syncWrapChains` 建链）。
> `Sim/PanelWraps.cs`：`ShouldRegister`（没声明或已注册 → 不走）、`Decide`（import 失败 →
> `CLIENT_PANEL_IMPORT_FAILED`；没有 `wrap(ctx)` 导出 → `CLIENT_WRAP_NO_EXPORT`，整个面板不落地；成功时回报
> 这个模块有没有 `mount` / default 导出）、`BuildChains`（按 `panels` 次序把链挂到组件上，返回 `byComponent` 与
> 链数 —— 最先的一条贴着引擎组件）。
> 对拍：新 `tools/dump-panelwraps.mjs`（3 组是否注册 / 5 组判定 / 5 组建链）→ `PARITY OK` + 五门槛全绿。
> + 第 459 批（**外观 / 加载源提供者注册判据**：`registerAppearance` / `registerSources`）。
> `Sim/PanelProviders.cs`：两条逐条同构的判据 —— 不导出 → Skip；已有别的提供者 → `*_TAKEN`；抛错 → `*_THREW`；
> 返回值没有 `lookup` / `order` 成员 → `*_BAD_SHAPE`（文案带实际类型）；链自己拒绝注册 → `*_TAKEN`。
> 对拍：新 `tools/dump-panelproviders.mjs`（9 组 × 两条路径）→ `PARITY OK` + 五门槛全绿。
> + 第 460 批（**整屏根元素属性**：`MarkActive` / `StillOwns` / `RestoreRootAttr`）。
> `Sim/PanelScreenAttrs.cs`：挂载成功后写 `data-mod-screen-active` + `data-mod-screen-route`；卸载时只有「active 仍是
> `true` 且路由仍是这一条」才恢复原值（否则会抹掉后来那一屏的标记）；原值 null / undefined → 有
> `removeAttribute` 就删、没有就写空串。`IPanelDom` 补 `CanSetAttribute` / `GetAttribute` /
> `CanRemoveAttribute` / `RemoveAttribute`。
> 对拍：新 `tools/dump-panelscreenattrs.mjs`（1 组标记 / 5 组归属 / 5 组恢复）→ `PARITY OK` + 五门槛全绿。
> + 第 461 批（**整屏卸载**：`unmountScreenEntry`）。
> `Sim/PanelScreenTeardown.cs`：`ScreenEntry` 状态 + `IScreenTeardownHost`；逐行移植关闭标记 → 归属判定 →
> `cleanup()`（只调一次、异常不外溢）→ 宿主渲染清理 → 按屏退订并删表 → 根元素属性恢复（仅「还是我的」时）→
> 移除宿主元素 → 撤回自己的样式表 → `styled` 摘除 → `mounted` 那条（仅当仍指向这次）→ 若是当前屏：清空 active、
> 撤基线样式。
> 对拍：新 `tools/dump-panelscreenteardown.mjs`（10 个状态：null / 已关闭 / 正常 / cleanup 抛错 / 渲染抛错 / 隐藏且
> 拥有属性 / 隐藏但不拥有 / mounted 指向别人 / 不活跃 / 无样式无订阅）→ `PARITY OK` + 五门槛全绿。
> + 第 462 批（**整屏宿主创建与失败出口**：`syncActiveScreen` 的非异步段）。
> `Sim/PanelScreenMount.cs`：`CreateHost`（`div.mod-screen-host` + 三个 data 属性 + 六个固定内联样式 + 挂到 screen
> 宿主；造不出元素 → null）、`Fail`（`noHost` / `create` / `style` / `styleHost` / `import` / `noMount` / `mount`
> 七种阶段的拒绝码与文案，全部保留原生界面可见）。`IPanelDom` 补 `SetStyle`。
> 对拍：新 `tools/dump-panelscreenmount.mjs`（2 组宿主创建 / 8 种阶段）→ `PARITY OK` + 五门槛全绿。
> + 第 463 批（**整屏挂载返回判据**：`mountScreen` 导出解析 / cleanup 解析 / stale 收尾）。
> `Sim/PanelScreenCommit.cs`：`ResolveMountScreen`（具名优先、其次 default 函数、都没有 → 点名
> `CLIENT_SCREEN_NO_MOUNT`）、`ResolveCleanup`（返回值是函数 / 带 `unmount` 成员 / 没有）、
> `StaleAfterMount`（已关闭 / 已 dispose / 不再是当前那份 / 路由变了）、`ShouldRunStaleCleanup` / `RunStaleCleanup`
> （cleanup 先置 `cleanupCalled` 再调、抛错也算跑过，然后收掉这一次挂载）。
> 对拍：新 `tools/dump-panelscreencommit.mjs`（4 / 4 / 5 / 4 / 5 组）→ `PARITY OK` + 五门槛全绿。
> + 第 464 批（**apply 管线**：`apply(list)` 的复判 → 去重 → 排序 → 面板 / 整屏分流 → 路由冲突）。
> `Sim/PanelApply.cs`：dispose 后什么都不收；逐条 `normalize` 并按 `key` 去重（先到赢）；按既有比较器排序；普通面板与
> 整屏分流；同一路由只留排序最靠前的一块整屏（后来者 `CLIENT_SCREEN_ROUTE_CONFLICT`，文案含 owner 与输家）；
> 返回 `accepted` 与「是否要订阅 store」。真正的 flush / mount 由宿主执行。
> 对拍：新 `tools/dump-panelapply.mjs`（10 组：null / 空 / 非数组 / 单条 / 重复键 / 面板+整屏 / 路由冲突 / 混合排序 /
> 坏条目混合 / 已 dispose）→ `PARITY OK` + 五门槛全绿。
> + 第 465 批（**注册点骨架**：`PanelRegistry`）。
> `Sim/PanelRegistry.cs`：把前面各纯层装成注册点状态 —— `Panels` / `Screens` / `Mounted` / `Blocked` /
> `BlockedPanels` / `Styled` / `Hosts` / `Rejected` / `ActiveScreen` / `StyleEls` / `ThemePrevious` / `Disposed`；
> `Apply` 走 `PanelApply` 并落盘；`MountedKeys()`（排序）、`Refusals()`（浅拷贝）；`Dispose(dom, host)` 先收当前整屏
> （`PanelScreenTeardown`），再逐个 `unmount`（异常只记一行），清 `Mounted` 与 `Screens` 并置 `Disposed`。
> 异步 import / mount 仍由宿主驱动。
> 对拍：新 `tools/dump-panelregistry.mjs`（6 个脚本：单条 / 双条含抛错 unmount / 带整屏 / 重复 dispose / dispose 后
> apply / 坏条目混合）→ `PARITY OK` + 五门槛全绿。
> + 第 466 批（**挂载循环本体**：`flush()` 主循环的记账）。
> `Sim/PanelFlushLoop.cs`：逐声明跑 `PanelFlush.Precheck`（点名并记 `blockedPanels` / 门为假就等下一次）；
> 声明了 `wraps` 时先 `registerWraps`（失败即整个面板不落地）、再注入自带样式表（失败 ⇒ `blockedPanels`）、
> 「只改写」的模块不建空容器；`hostTargets` 为空就是宿主还没渲染（什么都不记）；样式装不上 ⇒ 每个挂载键进 `blocked`；
> 逐宿主 `PanelMounts.DecideHost`（保留 / 先收后挂）、`blocked` 里的键不重试、`ensureHost` 失败跳过，
> 否则 `mounted.set(mk, {rec, host, unmount:null, key})` 后交宿主 `MountOne`；`disposed` 在每层都立刻停下。
> 异步 import / factory / DOM 由 `IPanelFlushLoopHost` 之后完成。
> 对拍：新 `tools/dump-panelflushloop.mjs`（20 组：直挂 / 已点名 / requires / gate 三态 / wraps 四态 / 样式失败 /
> 无宿主 / 保留 / 三种重挂 / 键被 block / ensureHost 失败 / 两处 dispose 中止 / 门跳过后的下一块）→ `PARITY OK` + 五门槛全绿。
> + 第 467 批（**整屏路由对账**：`syncActiveScreen()` 装配链）。
> `Sim/PanelScreenSync.cs`：`desired` = 第一个路由匹配且没被点名的整屏；当前屏键 / URL / 路由任一变（或没有 desired）先收屏；
> 无 desired 或当前屏还在就返回；宿主 / 根元素不可用 → `CLIENT_SCREEN_NO_HOST`；建 entry（先记根元素原属性）→
> 注入样式（`styleEls.slice(styleStart)`）→ 基线样式 → 建并挂宿主 → import → `mountScreen` / default → `await mountScreen(ctx)`；
> 七种失败全部走 `PanelScreenMount.Fail`；返回值 → cleanup（函数 / `unmount` 成员）；stale 判定后跑 cleanup 再收屏；
> 成功则接管根元素两个属性、显示宿主、`mounted.set(key, {…, screenEntry})`。
> 异步 import / factory / DOM / 收屏（`PanelScreenTeardown`）由 `IPanelScreenSyncHost` 之后完成。
> 对拍：新 `tools/dump-panelscreensync.mjs`（19 组：idle / 宿主缺失 / 根缺失 / 样式失败 / 基线样式失败 / 建宿主失败 /
> import 失败 / 无导出 / 挂载抛错 / 三种成功 / dispose 与路由两种 stale / 保留 / 换屏 / 无目标 / 目标被点名 / 路由变了 /
> 新屏被点名）→ `PARITY OK` + 五门槛全绿。
> + 第 468 批（**「什么时候再跑一轮」**：flush 再入闸 · 订阅守卫 · DOM 信号 · 改写链同步）。
> `Sim/PanelFlushScheduler.cs`：`Begin`（已 dispose → Skip；已在跑 → `dirty` 置真；否则开跑）、`End`（`dirty` 且未 dispose
> → 再跑一轮）、`Subscribe`（只订阅一次）、`OnDomChanged`（排队中 / 已 dispose / 没有面板 / 与槽位无关 → 不排）、
> `DomFlushRan`；`PanelDomSignals` 的 `SubtreeHasSlot` / `HasSlotSignal`（属性只认「目标本身就是宿主」，子节点看子树）。
> 节点与变更记录经 `ISlotNode` / `ISlotMutation` 注入。
> `PanelWraps.Sync`：`syncWrapChains` 建链后交给 `setComponentWraps`，只有真的变了才回 `Notify`（宿主调一次重画）。
> 对拍：新 `tools/dump-panelflushsched.mjs`（13 个调度脚本 + 8 条变更记录 + 6 组建链）→ `PARITY OK` + 五门槛全绿。
> + 第 469 批（**注入面装配**：`panelContext`）。
> `Sim/PanelContext.cs`：`Build(parts)` 按 JS 的插入次序装出十二格（`id` / `pack` / `slot` / `order` / `gate` / `host` /
> `hostKey` / `session` / `net` / `data` / `log`），面板补 `battle`、整屏补 `screen` / `actions` / `ui`（整屏没有 battle），
> 两种都补 `me` 与 `cloud`，`extra` **最后**展开（组件级改写的 `component` / `props`）。门面本身由已移植的纯层构造。
> 对拍：新 `tools/dump-panelcontext.mjs`（8 组：普通 / 可重复 / 整屏 / 改写 extra / extra 覆盖 / 整屏夹带 battle /
> 缺 kind / null gate）→ `PARITY OK` + 五门槛全绿。
> + 第 470 批（**dispose 的收回链**）。
> `Sim/PanelDispose.cs`：`IPanelDisposeHost`（整屏退订 / 外观提供者 / 加载源提供者 / welcome / 改写链 / store 退订 /
> DOM 观察者 / 主题写面）与 `IThemeRestoreSurface`。
> `PanelRegistry.Dispose` 收尾改为：挂载表按 JS 的「删掉的条目不再访问」语义遍历 → 清 `mounted` / `screens` →
> 整屏退订 → 两个提供者 → 宿主元素 → 主题恢复（复用 `PanelTheme.RestoreTheme`）→ 通道退订（非函数项跳过、抛错只记一行）
> → welcome → 样式表元素 → 改写链 → store 退订 → DOM 观察者断开。
> 对拍：新 `tools/dump-paneldispose.mjs`（9 组：全量 / 已 dispose / 无 unmount / 抛错 / 删掉后续条目 / 无主题宿主 /
> 清空原值 / 空 / 只收挂载）→ `PARITY OK` + 五门槛全绿。
> + 第 471 批（**宿主外壳**：apply 尾部 · subscribe · observeDom）。
> `Sim/PanelHostShell.cs`：`AfterApply(accepted)`（dispose 后什么都不做；有面板 / 整屏才订阅；**无论有没有**都 flush）、
> `Subscribe`（一次性守卫 → `StoreSubscribe` → `ObserveDom`）、`ObserveDom`（已有观察者 / dispose / 无 document 目标 /
> 无 `MutationObserver` 都不建；选项固定为 `{childList, subtree, attributes, attributeFilter:[data-mod-slot-key]}`）。
> 对拍：新 `tools/dump-panelhostshell.mjs`（11 个脚本：有面板 / 空 / 两次 / 先空后有 / dispose / 无目标 / 无观察者 /
> dispose 后订阅 / 建后不再建 / 混合 / 只订阅）→ `PARITY OK` + 五门槛全绿。
> + 第 472 批（**工坊资源声明校验**：`assetsIssues` / `assetsMirrorIssues`）。
> `Sim/WorkshopAssets.cs`：`ResolveInsidePack`（POSIX 词法归一 + 「还在包里吗」）、`ReadSha256Sidecar`（旁挂摘要）、
> `AssetsIssues`（两个路径必须在包内且可读 → 摘要在 → 哈希相等；任何一条不过**拒绝整个包**，四种码复用
> `ASSETS_FILE_CODES`）、`AssetsMirrorIssues`（摘要对不上的**只禁用那个镜像**：`NO_DIGEST` / `DIGEST_MISMATCH`）。
> 文件系统以 `IWorkshopAssetsFs`（存在 / 读文本 / 哈希）注入。
> 对拍：新 `tools/dump-workshopassets.mjs`（11 组资源 + 7 组镜像：无声明 / 无目录 / 缺件 / 越界 / 缺摘要 / 摘要坏 /
> 哈希抛错 / 不匹配 / 成功 / sha1 / 镜像各种摘要形状）→ `PARITY OK` + 五门槛全绿。
> + 第 473 批（**工坊装载期判据**：面板模块 / 预派发 / 钩子自检）。
> `Sim/WorkshopLoadChecks.cs`：`PanelModuleIssues`（面板与整屏的 `module` / `styles[]` 必须是包内可读的 `.js` / `.css`；
> 按声明面分四种拒绝码）；`PreDispatchIssues`（两个路径在包内可读 → 策略解析成 JSON 对象 → `intercepts` 都是协议类型；
> JSON 解析以委托注入）；`ValidateHookPolicy`（`validatePolicy` 返回值的完整契约：通过 / 字符串 / `{ok:false, detail}` /
> 其它一律点名 / 抛错）。
> 对拍：新 `tools/dump-workshoploadchecks.mjs`（15 组面板 + 12 组预派发 + 15 组钩子自检）→ `PARITY OK` + 五门槛全绿。
> + 第 474 批（**工坊其余装载期判据**：服务端模块 / 译文 / 特效清单）。
> `Sim/WorkshopServerChecks.cs`：`MetaIssues` / `BattleIssues` / `RoomIssues`（`server.{meta,battle,room}.module` 在包内可读）、
> `ServerModuleIssues`（`server.modules[*].entry` 逐个判断，第一个坏的即返回）、`I18nIssues`（每份译文在包内、可解析，
> 再走 `ParsePackI18n` + `MergeWorkshopI18n` 的合并校验）、`FxManifestIssues`（`fx.manifest` 在 `assets/` 之下、
> 解析成带 `groups` 表的 JSON 对象）。JSON 解析以委托注入。
> 对拍：新 `tools/dump-workshopserverchecks.mjs`（14 + 12 + 9 组）→ `PARITY OK` + 五门槛全绿。
> + 第 475 批（**包身份**：`identifyPack` + `listPackFiles`）。
> `Sim/WorkshopIdentity.cs`：身份清单的七段贡献（归一的 `pack.json` / 内容记录 / 包目录下每个普通文件 / 面板与整屏模块 /
> 面板样式表 / `server.{meta,battle,modules,room}` 模块 / `assets.container.sha256` 合成行 / i18n 与 notices）——
> 先到先得去重、只有声明过才加；`kits` 只数顶层 `isFile()` 且非 `_` 前缀的 `.js`；layer / combat 的推导与源码逐字一致；
> 清单按路径排序后走 `ModIdentity.ModManifestDigest`。`listPackFiles` 递归 + 全局按路径排序。文件系统经
> `IWorkshopAssetsFs`（新增 `ListDirectory` / `IsDirectory`）注入。
> 对拍：新 `tools/dump-workshopidentity.mjs`（20 组：最小包 / kit / `_` 前缀 / 子目录 kit / 声明的 layer 与 combat /
> 媒体 / 主题 / 面板与样式 / 越界模块 / 四种 server 声明 / 容器摘要 / i18n 与 notices / 内容记录 / 重复声明 / api 与 game）→
> `PARITY OK` + 五门槛全绿。
> + 第 476 批（**声明装配面**：线表 · 主题 · 预派发裁剪）。
> `Sim/WorkshopDeclarations.cs`：`LoadWorkshopPanels`（已加载包的面板与整屏合成一张线表：URL 由 `baseUrl` + 包 id +
> 逐段 `encodeURIComponent` + `?v=<hash 前 12>` 拼出；整屏固定 `slot: root.overlays` 与 `kind: 'screen'`；
> `order` 非整数归 0、空 `gate` 归 null；`styles` / `data` / `messages` / `scope: 'lobby'` / `wraps` 原样透传；
> 先复判一次 `PanelModuleIssues`，坏包只进 `errors`；面板按 order → 包 id → 面板 id 排序）；
> `WorkshopThemeFor`（包 id 小者持有变量，后到者 `CLIENT_THEME_VAR_TAKEN`；空表 → `theme: null`）；
> `ModDeclarationsFor`（两份的合成）；`DropUnavailablePreDispatchPacks`（纯函数，装载失败的钩子包移出集合）。
> `encodeURIComponent` 按 JS 的保留集实现。
> 对拍：新 `tools/dump-workshopdeclarations.mjs`（4 个 check：11 + 6 + 11 + 5 组）→ `PARITY OK` + 五门槛全绿。
> + 第 477 批（**碰过的数据文件**：`workshopTouchedFiles`）。
> `Sim/WorkshopTouchedFiles.cs`：已加载包碰过的数据文件之并集（插入顺序去重）—— 内容文件键（`units` 例外地落到
> `backups`）；并进 `assets.json` 的七类声明（配音 / 盟约图标 / 装备图标 / 外观素材 / 时装 / 形态 / 静态相位）；
> 并进 `support` 的助战；并进 `backups` 的自选池与 `stripDiyOverlaps`。
> 对拍：新 `tools/dump-workshoptouched.mjs`（18 组：空 / 内容文件 / units 例外 / 七类 assets 贡献 / 助战 /
> 自选池 / 摘除开关真假 / 多包并集 / 空值 / 空表）→ `PARITY OK` + 五门槛全绿。
> + 第 478 批（**kit 装载判据**：发现 · 两个键空间 · 四道拒绝）。
> `Sim/WorkshopKits.cs`：`PlanKits` —— 哪些文件是 kit（顶层 `<id>.js`、不以 `_` 开头、普通文件；子目录不算）；
> 空间判定（本包 tokens / 交进来的 token 表 → token；本包 chess / operators / 交进来的 chess 表 → chess；
> 否则看 `overrides` 里的 `tokens:`）；四道拒绝（`KIT_ID_COLLISION` 带持有者、`KIT_TARGET_AMBIGUOUS`、
> `KIT_NO_TARGET`、`KIT_OFFICIAL_OVERRIDE_UNDECLARED`）；源文件走 `KitImports` 的 import 白名单复判（`KIT_IMPORT`）；
> `callBudget.max` 整数才记进 `Budgets`。import 本身与 `modules` 的 URL 拼装留给宿主。
> 对拍：新 `tools/dump-workshopkits.mjs`（17 组：无包 / 无 kits 目录 / 四种空间来源 / 歧义 / 撞车 / 无目标 /
> 未声明覆盖 / 声明后放行 / 预算 / 非整数预算 / import 违规 / 两个空间同名互不干扰）→ `PARITY OK` + 五门槛全绿。
> + 第 479 批（**预派发钩子装配**：`loadWorkshopHooks`）。
> `Sim/WorkshopHooks.cs`：逐包（`byPackId`）取 `server.preDispatch` → `PreDispatchIssues` 复判（失败时文案追加
> "装载期已拒绝" 的说明）→ 策略再解析 → import（宿主）→ `createPreDispatch` / default 导出 → 模块自检
> `ValidateHookPolicy`；通过则记 `{pack, module, policyFile, policy, intercepts, create}`。
> import 与工厂对象由 `IWorkshopHookHost` 提供。
> 对拍：新 `tools/dump-workshophooks.mjs`（14 组：无声明 / 两种成功 / 六种失败 / 自检三态 / 双包次序）→
> `PARITY OK` + 五门槛全绿。
> + 第 480 批（**服务端公告**：`server/notices.js`）。
> `Sim/ServerNotices.cs`：`CleanText`（折叠空白 + 上限）、`EngineAnnouncements`（`CHANGELOG.md` 的 `## x.y.z[-x.y.z] — date`
> 一节、节内第一段正文是摘要、`###` 小节、`- `/`* ` 条目、缩进续行并入上一条、没有摘要整节丢弃）、`EngineNotices`、
> `NoticesIssues`（两个 `.json` 的包内 / 可读 / JSON 判据）、`WorkshopNotices`（逐条点名坏值；上限落在合并体上时丢
> **引擎**最旧的那几条）。
> 注意命名：`shared/plugins/notices.js` 那一侧早已有 `Notices`（第 38x 批），所以本批用 `ServerNotices`，dump 用
> `servernotices`（`notices.dump.json` 已被那一批占用）。
> 对拍：新 `tools/dump-servernotices.mjs`（3 个 check：10 个 CHANGELOG 文本 + 6 组声明判据 + 9 组合并体；判据直接用
> 可 import 的**真函数**，夹具写系统临时目录但 spec 只记虚拟路径 `"/fixture/..."`）→ `PARITY OK` + 五门槛全绿。
> + 第 481 批（**服务端数据索引面**：`server/data.js` 的读取口径）。
> `Sim/ServerData.cs`：`DATA_FILES` / `UNLOADED_DATA` / `INDEXED_FILES` 三张表；`OwnRecord`（只认自有键、值必须是对象）、
> `Lookup` / `GetConfig` / `GetMode`（`mode_recon_abyss` 走已移植的 `ReconModes.ModeWithRecon`）；
> `ContainerDigestBytes`（`server/packFiles.js` 那条合成路径的载荷 = 摘要的 UTF-8 字节）。
> 对拍：新 `tools/dump-serverdata.mjs`（10 组 lookup + 4 组 getMode + 三张表；直接用可 import 的真函数）→
> `PARITY OK` + 五门槛全绿。
> + 第 482 批（**官方上限快照出入口**）。
> `Sim/OfficialBounds.Snapshot.cs`（partial）：`Forget`、`Export`（五张表按**键排序**摊平成 `{v:1, bb, fields, bbMin,
> fieldMin, text}`）、`InstallFromObject`（只认 `v === 1`，其余装一份**空**快照 —— 插件不能借这个口抬自己的上限）、
> `ApplyContentBounds`（`set.bounds.v === 1` 时安装，否则沿用当前）。
> 对拍：新 `tools/dump-officialboundssnap.mjs`（11 组：未安装 / 安装 / 空 / null / 版本不对 / apply 三态 / 装后 forget /
> 导出空与已装；用可 import 的真函数，每例后 `forget` 复位）→ `PARITY OK` + 五门槛全绿。
> + 第 483 批（**数据装载判据**：`loadData`）。
> `Sim/ServerDataLoad.cs`：目录里的小写 `*.json`（排除 `UNLOADED_DATA`）按名字排序 → 一个文件一个顶层键；
> 目录不可读只 warn（「没有游戏数据也能起」）、单文件解析失败只 error 并跳过、`expected` 缺项逐条 warn；
> 创意工坊覆盖层由宿主给出「合并后的表」再逐键写回（null = 跳过这一层）。
> 对拍：新 `tools/dump-serverdataload.mjs`（3 组目录 + 覆盖层写回；用可 import 的真函数，`workshopDir: null` 关掉
> 真正的工坊装载，日志把真实临时目录归一成 `/fixture`、库的 JSON 报错归一成 `parse failed`）→ `PARITY OK` + 五门槛全绿。
> + 第 484 批（**进程级数据单例**：`getData` / `resetData` / `setData`）。
> `Sim/ServerDataStore.cs`：`GetData(load)` 只在单例为空时调用装载（**后到的选项一律忽略**）、装载后
> `OfficialBounds.EnsureFrom`（原版上限只从这里来）；`Reset` 丢掉单例并 `OfficialBounds.Forget`；`SetData` 直接
> 替换成单例且**不** remember 官方上限（插件不能借这个口抬自己的上限，内容集快照由宿主另装）。
> 对拍：新 `tools/dump-serverdatastore.mjs`（7 组：只装一次 / reset 后重装 / reset 清上限 / setData 同一对象与
> 不倒装 / setData 不动已有上限 / setData 后 getData 不重装 / 四种非对象入参的报错文案；直接 import 真模块，
> 夹具写系统临时目录、`workshopDir: null`）→ `PARITY OK` + 五门槛全绿。
> + 第 485 批（**声明式特质运行时**：`public/js/battle/operatorTraits.js` 的可判定部分）。
> `Sim/OperatorTraits.cs`：`TraitTable`（`garrisons` 里带 `operatorTrait` 的记录）、`ShouldInstall`（`full` + `op` +
> 未装过）、`Matches`（`charId` + `elite === !!isGolden`）、`Env`（`bb` 回退 / `chess` / `budget` 默认）、
> `SplitConditions` / `OnField` / `Accepts`、`Lower`（`selfActive` 按持主盟约展开并置 `activeOnly`；`maxPerBattle` /
> `activeOnly` 变成每次读取都消耗的 `TraitLayers` 预算；`bond` 改写成 `@operatorTrait:<序号>`）、`TraitRouter`
> （只改来源与 `plugin:<包>` 都对上的那次 `addLayers`）、`PrepareTalents`（lower + 条件拆分 + `elementBurst` 标记）、
> `ElementBurstGate`（条件 → 冷却 1e-9 容差 → 执行，`deploySeq` 变了重置）。Battle / vocab 接线仍是宿主的事。
> 对拍：新 `tools/dump-operatorTraits.mjs`（9 组：空表 / 装后清空 / 三道门 / 匹配五种 / 条件与 env / lower 形状 /
> 预算 getter / 路由改写 / elementBurst 冷却与重部署；用 `installOperatorTraits(raw, base)` 把 base 指向临时目录里的
> 桩 Battle / vocab / support 模块，驱动真代码）→ `PARITY OK` + 五门槛全绿。
> + 第 486 批（**详情卡攻击范围**：`public/js/screens/game/range.js` 的 `inspectRange`）。
> `Sim/FieldRange.cs`：详情卡只认 chess / token；准备阶段的棋子从 `pieces` 取格与朝向（必须在 board）；
> 场上单位要求己方 op / token、区域在 board、准备阶段只认 `prepMapChar` 的替身，对局中要 `snapshot[3] > 0`；
> 行列取 `snapshot[2] / [1]` 的 **JS `Math.round`**（.NET 的银行家舍入会差一半）；朝向链
> `live.dir → unit.dir → facing`；记录 = 召唤物本体 ⊕ 主人变体 / 补位记录 / 配置后的记录；范围 `live.range` 优先，
> 否则 `attackRangeGrid`，空的不画。
> 对拍：新 `tools/dump-fieldrange.mjs`（27 组：两条入口 × 门禁 × 朝向 × 记录来源 × `live.range` / 空范围；
> 直接 import 真函数）→ `PARITY OK` + 五门槛全绿。
> + 第 487 批（**视图信息清洗与死亡粒子门**：`public/js/render/app/info.js`）。
> `Sim/RenderInfo.cs`：`ShowsDeathFx`（装置 / 被自身特效消耗的召唤物 / `forcedExit` 的干员都不放）；
> `Render` 把服务端 UnitInfo 清洗成视图那一份 —— `kind || 'enemy'`、`side === 'ally'`、`name ?? ''`、
> `Number(x) || 0`、`facing === -1`、`spine/avatar` 的 `?? defId` 链，以及 `dir` / `form` / `skillIndex` /
> `tokenSkill` / `ammoSkill` / `moduleId` / `area` / `items`（只留字符串）/ `standInFor` / `diy` /
> `reconMentor`（`spine` 是字符串即可，`skin` 只留非空）这些缺省即丢的字段。JS 里这些键缺省时**仍然建键**（值
> undefined），所以 C# 也一律建键、用 null 表示。
> 对拍：新 `tools/dump-renderinfo.mjs`（16 组清洗 + 7 组死亡门；直接 import 真函数）→ `PARITY OK` + 五门槛全绿。
> + 第 488 批（**render/app 的两个剩余纯助手**）。
> `Sim/RenderAppBits.cs`：`RenderPlayback.AdvanceEffectClock`（`playback.js`：0.25 秒一段推进整段 delta，
> 绕开官方特效的单帧上限；非正 / 非有限 / 非数字只推 0）；`PieceDirs.Of`（`pick.js` `pieceDirOf`：`dir` 大写后属于
> 四方向才返回，否则 undefined）。
> 对拍：新 `tools/dump-renderappbits.mjs`（11 组时钟 + 10 组朝向；直接 import 真函数，NaN / Infinity / 字符串用
> 标签编码进 spec）→ `PARITY OK` + 五门槛全绿。
> + 第 489 批（**表现层改吃已移植的死亡粒子门**）。
> `PortFx` 的 `die` 分支不再内联 `used || forced || device`，改调 `Stronghold.Sim.RenderInfo.ShowsDeathFx`；
> 语义逐条一致（装置 / 被自身特效消耗 / `forcedExit` ⇒ 只释放官方特效；其余在官方没有死亡特效时退回程序化粒子）。
> 五门槛全绿（冒烟 / play / 3D / VFX / FX）；对拍不受影响（Sim 未改）。
> + 第 490 批（**UI 组件层剩余纯助手**：`ui/components.js` 的 `tierChipUrl` + `ui/gameComponents.js` 的非 DOM 面）。
> `Sim/ComponentsUi.TierChipUrl`：1…6 阶取 `shopCard/img_chess_level_N`，没有就退到本地素材
> `ui/battle/img_chess_level_N`；7 阶 / 越界 ⇒ null（数字与字符串都按 JS 的 `String()` 拼名字）。
> `Sim/UiGameComponents`：`GAME_FILES`（17 项）、`DiyToken`（`backups.tokens` 自有键、只认字符串 id）、
> `MakeLookups`（`data.lookup` 逐表转发；`token` 再加 backups 召唤物兜底；`m` / `config` / `factions` / `choices` /
> `backups` / `list` 直取）。组件本体（Preact）留在宿主。
> 对拍：新 `tools/dump-uicomponents.mjs`（12 组阶数 + 4 组召唤物 + 20 项查找器；两个模块顶层依赖 Preact/vendor/data，
> 用 `--experimental-loader ./tools/detailpanel-stub-loader.mjs` 只替换导入名，函数本体仍取自原文件，
> 数据面经 `stubData.tables` 注入）→ `PARITY OK` + 五门槛全绿。
> + 第 491 批（**官方特效清单**：`render/vfx/available.js`）。
> `Sim/VfxAvailable.cs`：`HasPrefabs`（`fx/prefabs` 非空）/ `ListHasEffects`（多来源或旧单表）/ `NormalizePackEntries`
> （`pack`、`manifest` 都必须非空，保持声明顺序）/ `PackEntriesKey`（`JSON.stringify` 去重键）/
> `CollectSources`（各包表在前、本地表最后；表为空对象也算一条来源，全空 ⇒ null）/ `AvailableFrom`（清单或本地美术
> 任一有特效）/ `FxListState`（同一份清单 no-op、不同清单丢缓存、`LoadFxList` 只读一次且连 null 一起缓存）。
> 对拍：新 `tools/dump-vfxavailable.mjs`（8 组谓词 + 首装/去重/换包/清空四段，fetch 用注入的假函数并记录 URL
> 顺序）→ `PARITY OK` + 五门槛全绿。
> + 第 492 批（**Forge 面板的沙箱 ctx**：`shared/plugins/forgePanel.js`）。
> `Sim/ForgeShim.cs`：`KeyOk`（1–64 位 `[A-Za-z0-9._-]`、拒原型键与 `..`）/ `Scalar` / `Plain`（非有限数 → null、
> 字符串 500 截断、深度 > 8 截断、环 → null、数组与对象各 64 项、跳过 `__proto__` / `constructor` / `prototype`）/
> `Translate`（语言 → zh → msgid，`{name}` 插值）/ `Create`（ctx 默认值与偏好过滤；`data.get` 只给声明过且是
> chess / assets 的表）/ `ForgeCtx`（t / data.get / getPref·setPref + storage 消息 / net.status·welcome·on / me）/
> `Apply`（welcome / state / result / net / storage 五个迁移）/ `Replay`。DOM、postMessage、高度观察留在宿主。
> 对拍：新 `tools/dump-forgeshim.mjs`（假 root 驱动真 shim：清洗夹具含 NaN / Infinity / 环 / 深链 / 宽表 /
> 原型键；偏好、译文回退、net、dispatch 与 replay、storage 通道）→ `PARITY OK` + 五门槛全绿。
> + 第 493 批（**伤害数字位图字体规格**：`render/fx/fonts.js`）。
> `Sim/Render/FxFonts.cs`：字体族回退链（Bender → Oxanium → Rajdhani → Arial Black → sans-serif）、44px / 700、
> `fill` + `fillGradientStops [0.25, 1]`、7px 描边、阴影四参数（#000000 / 0.45 / 2 / 2）、字符集
> `[['0','9'], '+-×!']`（miss 字体多一个 `MISS`）、resolution 2 / padding 6；`Ensure` 按 `DMG_STYLE` 顺序逐条交出
> 且只做一次（单条失败只警告）。纹理光栅化仍在宿主。
> 另：`bender-light.ttf` / `bender-regular.otf` / `novecento-wide-normal.otf` **确实存在**于完整原工程
> `app/public/fonts/`（`reference/app` 是过滤副本，没有这一层；`Stronghold-Protocol-Unity` 的 StreamingAssets 已镜像）。
> Unity 侧仍用 3×5 程序化字形，因为 JS 的数字排版用的是 PIXI 现场光栅化的 BitmapFont **度量**（每字形宽度/advance），
> 不是「有 TTF 就能等价」——要接得先离线生成图集 + 度量并重排 `FxNumbers` 的几何。
> 对拍：新 `tools/dump-fxfonts.mjs`（假 `PIXI.BitmapFont.from` 记录参数 + 幂等）→ `PARITY OK` + 五门槛全绿。
> + 第 494 批（**精锐晋升的表现层**：`render/fx/arrivals.js` 的 `promote`）。
> `FxSim.Promote(view, from)`：从每个被吞掉的副本拉一道金色 streak（缺 x/y 的点跳过，`Math.max(z, f.z||0)+0.3`），
> 再放金色光柱 + 白芯、`shock` / `hex` 两圈地面环（0.15→1.6 / 0.3→1.2）、胸口 `dot` 金光（rich 12 颗 / 低画质 5 颗）；
> `Promotions` 计数与 JS 的 `this.promotions` 对齐。
> 对拍：`tools/dump-fxsim.mjs` 新增 3 条 `promote` 脚本（含缺 x/y、缺 z 的边界）并把 `promotions` 并入帧快照 →
> `PARITY OK` + 五门槛全绿。
> 注意：Unity 的本地商店合并不吃「已部署副本」，所以还没有可传的世界坐标；本批只落了表现逻辑，
> 调用点（若将来支持消耗已部署副本，精锐落在原格）仍留给宿主。
> + 第 495 批（**fxsim 分支覆盖补全**）。
> `tools/dump-fxsim.mjs` 补上此前从未驱动的 7 个 `simfx` 分支：`blast`（普通 + `r ≥ 12` 的闪屏）、`bolt`、
> `lp`（漏怪暗角）、`mark` / `reticle`（「!」/锁环）、`official`（无官方特效表时的守卫）、`pillar`。
> 这 7 条在 C# 侧本来就有实现，加入脚本后逐帧一致 —— 本批是**把「已实现」升级成「有证据」**。
> `PARITY OK` + 五门槛全绿。
> + 第 496 批（**FX_KINDS 全表对拍**）。
> `tools/dump-fxkinds.mjs` 新增 `fxkinds.all`：把 `FX_KINDS` 的**全部 64 个 kind** 逐个过一遍 `fxSpec`（此前只驱动了
> blast / zone / heal / summon 与若干猜测串），按 kind 建表比较（键排序，顺序无关）。64 条全部一致 —— 说明
> `FxKinds.cs` 的表没有漏项也没有抄错色值 / 半径 / 时长。`PARITY OK` + 五门槛全绿。
> + 第 497 批（**主题远景场景网格**：`bgScene`，HANDOFF「未做」1 的第二项）。
> 事实更正：`mesh/skymirror_scene` **存在**于完整原工程 `app/public/assets/local/mesh/skymirror_scene`
> （`outworld_main.obj` 4.6 MB / `outworld_wood.obj` / `prefab.json`），此前记录说「不在 local__mesh.zip 里」是错的；
> 已把三个文件拷进端口的 `StreamingAssets/stronghold-assets/assets/local/mesh/skymirror_scene`。
> `PortBoard3D.BuildBgScene`：读 prefab 的节点表 → 逐件 `ParseObj` → `ObjToBoard(bgSceneScale)` →
> 按 `bgSceneRot` 转四分之一圈（`ca = round(cos)` / `sa = round(sin)`）、按官方棋盘中心 `(-3s, -5s)`
> 平移到本图中心、摆到棋盘下方 2 格；材质取主题图集的 D / Wood 贴图（`MT_SkyMirror_Wood` 用 `TX_SkyMirror_Wood_D`），
> 纯 unlit、不投影不接收阴影。两处主题构建路径都已接上。`Port3DSmoke` 新增断言
> `theme bg scene meshes`（`LastBgSceneVerts > 0` 且与返回值一致）。
> 仍未做：`props/skymirror` 的摆件模型（catalog 在 `d:\Ark\skymirror-prop-catalog.json`，但它引用的
> `skymirror_test.fbx_N.obj` 在工作区里**不存在**）⇒ 这条仍是资源缺失。
> 五门槛见下。
> + 第 498 批（**主题自带摆件真模型**：`decor` 的 `prop` kind + `props/skymirror`）。
> 事实更正（对上一条）：摆件 OBJ **存在**——是 `app/public/assets/local/props/skymirror/prop_N.obj`（共 41 件，
> 另有 `props.json` 清单 `{ version, props: [{ id, file, verts }] }`），`d:\Ark\skymirror-prop-catalog.json` 里的
> `skymirror_test.fbx_N.obj` 只是别的导出名，不是运行时清单。已把整个目录拷进端口
> `StreamingAssets/stronghold-assets/assets/local/props/skymirror`。
> 修 `PortBoard3D.ThemeProps`：此前按 `bgScene` 的 prefab 口径读（列表 + `name`/`mesh`），而 `props` 组是
> `assets.localUrl('props/skymirror','props')` → `props.json` 的对象口径（`props[]` + `id`），所以表恒为 null；
> 现在按 `load.js` 206-223 逐件用 manifest 的 **id** 取 OBJ（`file` 兜底），空表返回 null。
> `BuildExtras` 新增可选 `themeId` 并转交 `BuildDecor` —— JS 的 uv 表与 props 都挂在主题包上，宿主已传 `boardTheme`。
> `Port3DSmoke` 新增断言：同一条 decor（block）带/不带 `prop_4` 各建一次，天镜阁主题下后者顶点必须更多。
> 注：官方 13 张 stage 数据里 `decor` 全为空（摆件是编辑器/工坊作者面），所以对拍仍由 stageAuthoring 覆盖。
> `PARITY OK` + 五门槛全绿。
> + 第 499 批（**伤害数字改成真字体**：`render/fx/fonts.js` 的规格落地到 Unity）。
> 把 `app/public/fonts/bender-regular.otf` 拷进 `unity/Port/Assets/Port/Resources/fonts/`（Unity 导入的 Font 资源，
> 不再是程序化 3×5 字模）。`PortDmgText`：按 `DMG_STYLE` 的 `fill` 做**逐顶点竖向渐变**（fill[0] → fill[1]）、
> 8 向 `strokeThickness/2` 的描边副本、右下 (2,2)px 的黑色 0.45 阴影；几何用 `Font.GetCharacterInfo` 的
> 44px 度量（advance / glyphWidth+Height / uv），尺寸按 JS 的「44px 光栅 → 24px 字号」× 行盒（24×0.95）换算，
> 与 `FxNumbers` 的 H 同一口径；`miss` 样式按 JS 回落到 phys 的字体与配色。
> `PortFxView.DrawTexts` 的数字走字体网格（`LiveTexts`），标签 / 弹出仍用原精灵字形；
> `PortPlaySmoke` 的「画出的东西」断言改为 精灵 + 数字 之和。
> `Port3DSmoke` 新增断言：字体加载、3 字形 / 24 条描边副本、三张 mesh 与竖向渐变方向。
> 仍未做：PIXI 的**精确行度量**（现在是按字符 advance 自己排，宽度与 PIXI 的 measureText 有亚像素差）。
> `PARITY OK` + 五门槛全绿。
> + 第 500 批（**HUD / 世界空间标签改用 Bender 字体**）。
> 第 499 批把 `bender-regular.otf` 导入成 Font 资源之后，原先仍用内置 `LegacyRuntime.ttf` 的四处 `TextMesh`
> 全部换成 `HudFont()`：金币行 `n/max`（`_updateCoins`，16px/700）、弹药计数与能量行（`_updateAmmoCount` /
> `_updateEnergy`，16px/700）、阶级小牌罗马数字（`textures.js drawChips`，24/27px/700）、倒地重部署环心文字
> （`DOWN_LABEL_STYLE`，32px/700）；JS 里的族链都是 `Bender, Oxanium, sans-serif`。`HudFont()` 复用
> `PortDmgText.Font`（`Resources.Load<Font>("fonts/bender-regular")`），资源被裁剪时退回内置字体；
> 8 向描边副本本来就复制父标签的字体，因此一起换掉。字号仍按原来的 `characterSize` 标定（48 号字 × 本地缩放），
> 五门槛里的标签尺寸断言（倒地环心 0.16…0.21 格、金币行高、小牌 scale）全部维持原值通过。
> `PARITY OK` + 五门槛全绿。
> + 第 501 批（**远景地面的主题雾色**）。
> 修 `PortBoard3D.BuildBackground`：材质（`Port/BoardLit` 的 unlit 分支）此前没写 `_FogColor`，一直吃着色器默认的
> `0x0c1114`；JS 的 `scene.fog` 是 `new Fog(MOOD?.fog ?? LIGHTING.fog.color, 17, 36)`，共享远景地面是全场景材质里
> 少数**吃雾**的（`unlitMaterial` 默认 `fog: true`；bgScene 网格 / 门 / 地形 / 飘雪都显式 `fog: false`），所以只有
> 岁陵主题（`mood.fog = 0x120c08`）会淡进默认主题的雾色。现在按 `MoodFog(themeId)` 写雾色并显式写 near 17 /
> far 36；默认主题仍等于原值（`MoodFog` 无 mood 时返回 false → `0x0c1114`）。
> `Port3DSmoke` 新增断言：远景地面的 `_FogNear` / `_FogFar`、默认主题的雾色与岁陵主题不同且等于 `MoodFog`、
> bgScene 网格的 `_FogFar = 1e9`（JS `mkMat` 的 `m.fog = false`）。
> 仍未做：主题背景球（`bgMesh`）按 JS 的雾口径会整片变成雾色，端口仍画主题底图（有意保留，见「未做」1）。
> `PARITY OK` + 五门槛全绿。
> + 第 502 批（**浮动标签与屏幕弹出改用 Bender 字体 + 补 `tint`**）。
> 纯逻辑：`fx/numbers.js` 的 `numberAt(x, y, label, tint, life)` 第 4 个参数 `tint` 此前被端口丢掉了
> （`NumberAt(x, y, label, life)`），两个调用点（`simfx.js` 的 `mark` 的 `!`、`dp` 的 `+n`）都没把
> `col` 传进去；现在 `LabelRec.tint` 保存它、两个调用点传 `col`，`dump-fxnumbers.mjs` 的标签帧快照
> 多记一个 `tint`（对拍锁住）。
> 表现层：`PortDmgText.Apply` 增加 `tint`（PIXI `BitmapText.tint`：填充 / 描边整条乘色）与 `anchorX`
> （0 = 左端对齐）；`PortFxView.DmgLabel` 走同一条字体网格，`DrawTexts` 里浮动标签
> （`BitmapText(DMG_STYLE.true, 26px)`、anchor 0.5/1）与弹出标签（`BitmapText(DMG_STYLE.heal, 26px)`、
> anchor 0/0.5）不再用 3×5 精灵字形；顺手修了弹出标签的 x：JS 不论有没有图标都从容器中心右移 26px
> （端口的无图标分支此前从中心起画）。字体缺失时仍回退到原精灵字形。
> `PARITY OK` + 五门槛全绿。
> + 第 503 批（**环境反射的粗糙度预过滤近似**：`materials.js` PMREM 的解析拟合）。
> `Port/BoardLit` 的 `EnvIRL(r)` 此前完全不看粗糙度（只靠 `lerp(0.25,1,sm)` 压强度），而 JS 的
> `scene.environment` 是 PMREM：`roughness` 越高，采样到的就是一串更糊的 mip。现在 `EnvIRL(r, rough)`：
> 每段垂直渐变用 `EnvBand(v, centre, halfW, widen)` 的线性斜坡，`widen = rough · 0.22` 只**加宽**不移动
> （`rough = 0` 时与原式逐值相同）；头顶 6 块灯板按 `1 − smoothstep(0.15, 0.7, rough)` 淡出、矩形同样外扩
> `widen`。`Port/BoardLit` 的玻璃窗格（`g = 0.4`）因此得到一块糊掉的天空，木板 / 钢板的高粗糙反射也不再是
> 硬边三段。
> 冒烟像素统计随之小幅变化（`colors 16708 → 16513`、`shadow 4229 → 4264`、`reds 3519 → 3568`），
> 阈值断言不变、五门槛全绿。
> 仍未做：真正的 PMREM 预过滤链（mip 链 + 立方图）与环境漫射项（半球光已覆盖）。
> `PARITY OK` + 五门槛全绿。
> + 第 504 批（**兜底钻石的 `shadowBlur` 改为高斯尾巴**）。
> `PortBoardView.DiamondSprite` 的外发光此前是 `0.45·(1 − d/14)` 的线性衰减，JS 是 canvas 的
> `shadowColor = col; shadowBlur = 14`（σ = 14/2 = 7）：形状外可见的 alpha 就是半高斯
> `0.5·erfc(d/(σ√2))`（内侧被不透明填充盖住，不用画），所以旧的线性近似在 d≈3.5px 处给 0.34、
> 新式给 0.307，越靠外差得越多。新增 `PortBoardView.Erfc`（Abramowitz-Stegun 7.1.26，|误差| < 1.5e-7），
> 发光半径由 14px 放宽到 28px（高斯尾到 4σ 就 < 1e-4）。
> `Port3DBattleSmoke` 新增断言：贴图 (154, 80)（发光路径外 3.54px）的 alpha ≈ 0.307 ± 0.03。
> `PARITY OK` + 五门槛全绿。
> + 第 505 批（**环境反射改成真的 PMREM**：`materials.js` `environmentMap` 的预过滤 mip 链）。
> 新增 `PortEnvProbe`：按 canvas 口径在 CPU 上画 256×128 的 equirect（五个渐变 stop +
> `fillRect(8 + i·42, 14 + (i%2)·8, 26, 7)` 的 6 块 `rgba(255,255,255,.85)` 灯板），再生成 9 级 mip 链：
> 第 0 级是原图，第 m 级用 GGX 重要性采样（Hammersley 64 样本、粗糙度 = m/8）做 split-sum 预过滤，
> 存 sRGB 编码的 RGBA32（Gamma 工程，着色器里 `pow(2.2)` 线性化）。
> `Port/BoardLit` 新增 `_EnvTex` / `_EnvUse` / `_EnvMips`：镜面项改成
> `预过滤辐射（lod = 粗糙度 × 8）× envBRDFApprox(F0, rough, N·V) × _EnvIntensity`，即 three 的
> `scene.environment` 口径；原来的 `F × lerp(0.25, 1, sm)` 补偿项删掉（`envBRDFApprox` 在粗糙表面本来就
> 收敛到 ~0，两者量级相当）。棋盘铺在 xz、y 向上，所以 JS 的 `environmentRotation` 不需要转。
> 解析式 `EnvIRL` 留作探针缺失时的回退（`_EnvUse = 0`）。
> `Port3DSmoke` 新增断言：探针尺寸 / 9 级 mip / 天顶亮天底暗 / 灯板矩形 / 最后一级 mip 是平均值且比天顶暗 /
> mip4 天顶更暗 / 材质真的挂上 `_EnvTex`。
> 冒烟像素统计小幅变化（`colors 16513 → 16439`、`shadow 4264 → 4256`、`reds 3568 → 3690`、`greens 492 → 497`），
> 阈值断言不变、五门槛全绿。
> 仍未做：环境漫射项（第 506 批补上）。
> `PARITY OK` + 五门槛全绿。
> + 第 506 批（**环境漫射项 + 粗糙度标量**：`scene.environment` 的 diffuse 那一路）。
> 1) `PortEnvProbe.Irradiance`：32×16 的余弦加权 irradiance 探针（每 texel 用 64 个余弦分布方向取平均，
> 等价 three 的 `getIBLIrradiance` = `textureCubeUV(..., 1.0)`），方向相关（天顶亮、天底暗）。
> `Port/BoardLit` 的 lit 分支加 `irradiance × albedo × (1 − metalness) × _EnvIntensity`
> （`irradiance × BRDF_Lambert` 的 1/π 与 1/π 相消），探针缺失时回退解析式。
> 2) 顺带修 parity：three 的 `roughness = material.roughness × roughnessMap.g`，端口此前直接用 `map.g`、
> 无贴图时又恒取 1（JS 的标量是 0.78 / 贴片 0.7 / 钢管 0.42）——现在 `g = _Roughness`（有贴图再乘 `.g`），
> 它同时决定 PMREM 取哪一级 lod 与 key 高光 / sheen 的 smoothness。
> 两项合计平均亮度 +27.6%（同一张天顶/整幅对比 82.2 → 104.9），阴影像素计数 4256 → 3330；
> 这是 three 的真实口径（半球光与环境漫射同时存在），经用户确认保留。
> `Port3DSmoke` 新增断言：irradiance 探针尺寸、天顶 > 天底 + 0.2、材质挂上 `_EnvIrr`。
> `PARITY OK` + 五门槛全绿。
> + 第 507 批（**对局层开工**：`server/match/board.js` + `server/match/pool.js`）。
> 对局层（`server/match`，70 个文件 / 1.3MB）此前不在参考副本里 —— 本轮把它整体加进
> `reference/app/server/match`（只读副本、gitignore），从此对局层与 sim 一样有「以副本为准」的对拍基线。
> `Sim/Match/MatchBoard.cs`（board.js）：`BuildDeployMap`（关卡图例的 height/buildable、装置覆盖
> alias/active/hidden、crate/mound 撤销、platform/waterPlatform、tileOverrides、五个布阵场
> normal/normalL/normalR/bossL/bossR）、`FieldTile`/`BoardTileOf`/`InField`/`LegalTiles`/`CanPlace`、
> 类别判定（`PositionClass`/`PlaceClass`/`BasePositionClass`、`rangedTilesOnly` ⇒ high、补位按 `fieldRecord`）、
> `OwnerRangeKeys`（保留 JS 的 `+` 拼接与 `0 − x` 取反语义）、`BoardOrder`、`MergeTile`、`FreeSlot`/`CountFree`；
> `ParseKey` 走 `Number()` 语义（非法段是 NaN，因此 `inField` 判界外）。
> `Sim/Match/MatchPool.cs`（pool.js）：`DrawDisabledBonds`（核心/追加抽签、包策略的 claim/drawn/removed、
> 全身被禁盟约的干员）、`SharedPool`（副本容量 / 借出归还 / 超拿 / 按副本加权抽签 / 阶级份额 /
> 商店装备槽 + `bondBias`）、`SharedItemPool`（按实际持有推导库存、欠账 owe/repay、`pick`）、`BondBiasPreference`。
> `gamedata.js` 尚未移植，这两块用 `IMatchGameData` / `IMatchItemStock` / `IMatchOwner` 接口承接（形状与 JS 用到的那几项一一对应）。
> （第 533 批已落地真实实现 `MatchGameData`，接口的默认实现随之被覆盖。）
> 对拍：`tools/dump-matchboard.mjs`（13 张官方地图 × 三个场地 + 装置/地块覆盖 + 类别 + 合法格 + 排序）94 项、
> `tools/dump-matchpool.mjs`（假 gd：禁用抽签 + 三个种子的抽签 + 装备槽/库存/偏向）51 项；`PARITY OK` + 五门槛全绿。
> + 第 508 批（**对局层的时间源与共用常量**：`scheduler.js` + `match/common.js`）。
> `Sim/Match/MatchScheduler.cs`：`IMatchScheduler` / `ITimerHost` 接口 + `VirtualScheduler`
> （虚拟时钟、(at, seq) 排序的定时器队列、`clampDelay`、interval 自清、advance/runNext/runUntil/runAll/dispose）
> 与 `RealScheduler`（宿主定时器包装，定时器与时钟由 `ITimerHost` 注入 —— 类名用 `MatchCommon`，
> `MatchFlow` 已被别的移植模块占用）。`Sim/Match/MatchCommon.cs`：`FLOW_TICKER_PRIORITY` / `BOSS_CLOCK_MS` /
> `OK` / `fail` / `DELAYS` / `BAND_TURN_SECONDS` / `PUBLIC_FULL_EVERY`。
> 对拍：`tools/dump-matchscheduler.mjs`（25 项：常量、clamp 边界、清定时器、interval 自清、runUntil/runAll、dispose）+
> `MatchSchedulerParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 509 批（**对局层的选项装配与重构通道**：`match/battleOpts.js` + `match/reconChannel.js`）。
> `Sim/Match/MatchBattleOpts.cs`：`BaseBattleOpts` / `BattleOptsFromMatch` / `SpecBattleOpts`，
> 严格照 KEY DISCIPLINE（只有 Match 真的有的键才写、显式 opts 优先、`workshopKits → kits` 这类改名、
> `bossHitLimit` 用「键存在」判、`morphPairing` 只写非 official 档、复算路径固定 `recordEvents: false`）。
> `Sim/Match/ReconChannel.cs`：`ReconChannel`（areas / pools / 每区域收件箱 / 200 条事件流水、
> `damage` / `setHp` / `heal` / `healOnce` 去重窗口 / `emit` / `broadcast` / `drain`）+
> `ChannelBossPool`（把通道池当共享血池：`byPlayer` 份额与 `onHit`）。
> 对拍：`tools/dump-matchbattleopts.mjs`（13 项：三组装配 × 有无/覆盖/零值/official 档）+
> `tools/dump-reconchannel.mjs`（20 项：池、扣血/回血、广播与分区收件箱、去重回血、适配器）；
> `PARITY OK` + 五门槛全绿。
> + 第 510 批（**对局层的玩家状态与棋子记账**：`PlayerState.js` 字段 + `player/common.js` + `player/pieces.js`）。
> `Sim/Match/MatchPlayerState.cs`：构造器里的全部状态字段（手牌 / 临时区 / 棋盘 / 层数 / 商店 / 统计 / 部署覆盖…）
> 走 `JsMap<T>`（插入顺序语义，第 510 批新增 `Sim/Match/JsMap.cs`）；`player/pieces.js` 的方法逐个落地：
> `NewPiece` / `Find`（hand / temp / board / equipped）/ `AllChess` / `ChessLocations` / `Detach` /
> `Stow`（右→左、`preferIdx`、`toTemp`、临时区无界）/ `TempPieces` / `FillHandFromTemp`（含隐藏队列重排）/
> `PieceRoundCount` / `BumpPieceRoundCount` / `ReturnCopies` / `RemoveTokensOf` / `LiftTokensOf` /
> `TokenCountOf` / `ReconcileTokensFor` / `GrantTokensFor`，外加 `placement.js` 的 `_returnToken`。
> 尚未移植的模块用委托留口子：`FieldsStandInHook` / `LoadoutForHook` / `PoolOfHook`（`IPiecePool`，`SharedPool` 已实现）/
> `ReturnTokenHook` / `TempDueIndexHook`（缺省按 `prepsEnded + (PREP && ready)`）。
> 类名用 `MatchPlayerState`（`PlayerState` 已被 sim 战斗层占用）；`player/common.js` → `PlayerCommon`。
> 对拍：`tools/dump-matchplayerpieces.mjs`（32 项：新棋子、装填与溢出、定位、读数、计数、副本、召唤物堆叠与重算）+
> `MatchPlayerPiecesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 511 批（**对局层的座位基础面**：`player/basics.js`）。
> `MatchPlayerState` 补齐：座位标志与计数（`IsHumanActive` / `BotControlled` / `DeployCap` / `DeployCount` / `TempEmpty`）、
> 临时区到期（`TempDue` / `TempDueNow` / `PutTemp`）、`SetLoadout`（loadout + 逐干员潜能 / 练度，含
> `reconLoadoutAlias` 换键与 `merge` 语义）、`SkinCharIdOf` / `SkinFor` / `SetSkins`、`CultivationFor` / `LoadoutFor`
> （补位走 `resolveLoadout(null, standIn)`）、`SetNotOwned` / `FieldsStandIn` / `FieldRecord`、
> `DeployMap`（缓存键含布阵场与 boss 区序号，变了就作废）/ `InvalidateDeployMap` / `EvictIllegal` / `Dirty`。
> `IMatchHost` 增加带默认实现的 `DeployFieldOf` / `BossAreaIndex` / `DeployMapFor` / `MarkPrivate` / `Toast` / `Warn` /
> `RoomCode` / `ReconLoadoutAlias`；`IMatchGameData` 增加 `DeployCap` / `Raw` / `StandIn`。
> `Toast` 的 message 按 i18n 的 `{ msgid, params }` 形状传（地形变化的 `{names}` 用 `{ dn }` 列表）。
> 对拍：`tools/dump-matchplayerbasics.mjs`（26 项：标志、到期、loadout / 补位、部署地图缓存与撤离）+
> `MatchPlayerBasicsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 512 批（**对局层的获得与装备合成**：`player/acquire.js` 的副本计数与装备侧切片）。
> `MatchPlayerState`：`CountCopies` / `CompletesChessMerge`（精锐占用副本、`mergeCount` / `goldenIdOf`）、
> `ItemMergeable`（EQUIP + mergeable + 2…99 件 + 精锐版存在）、`ItemLocations`（temp → hand → 已装备）、
> `CompletesItemMerge`、`AcquireItem`（库存不足的 toast、`displayed` 欠账、`deferMerge`、`unlimitedGift`、
> `onGain` / `onGainItem` 分派）、`MergeItem`（合成精锐装备 + `onMerge`）、`CheckItemMerges`（按实际库存定上限的循环）。
> 新增 `IItemPool`（`Need` / `Left` / `CanGain` / `Owe` / `Repay`，`SharedItemPool` 已实现）与 `IMatchHost.ItemPool` /
> `Dispatch`；`IMatchGameData` 补 `MergeCount` / `GoldenIdOf` / `GoldenCopies` / `ItemMergeCount` / `IsUnlimitedGiftItem`
> （接口默认实现，向后兼容已有假数据）；`RecomputeHook` 承接 `this.recompute()`。
> 对拍：`tools/dump-matchplayeracquire.mjs`（16 项：副本计数、可合成性、自动合成、库存不足、欠账、延后合成、批量合成）+
> `MatchPlayerAcquireParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 513 批（**对局层的棋子获得与合成**：`player/acquire.js` 棋子侧）。
> `MatchPlayerState`：`AcquireChess`（副本占用、`gainedChess` 计数、立刻合成、`onTraitGain` / `onGain`）、
> `MergeChess`（3 合 1：装备回收、召唤物移除、精锐落在被消耗副本的格子并继承朝向、`mergedInto`、
> `grantTokensFor`、`retainReconTraining`、`GOLDEN_CHAR` ticker、`onMerge`、bot 表情钩子）、`Promote`（原地晋精锐并补副本）、
> `TransformChess`（销毁 → 卸装备 → 获得新干员）、`PushRewardOffer` / `PushItemOffer`（三选一报价队列）。
> 挂点：`HasTraitForHook` / `RollMainPoolHook` / `DiyStockEntriesHook` / `ShopRng` / `TickerForHook` /
> `RetainReconTrainingHook` / `BotEmoteOnMergeHook` / `DeployLayoutHook`；`IMatchGameData` 补 `RewardOffer()`。
> 对拍：`tools/dump-matchplayeracquire2.mjs`（21 项：手牌获得、合成落格、晋升、变形、奖励 / 装备报价）+
> `MatchPlayerAcquire2Parity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 514 批（**对局层的摆棋与召唤物范围**：`player/placement.js`）。
> `MatchPlayerState`（新 partial 文件 `Sim/Match/MatchPlayerPlacement.cs`）：`_gate`（ELIMINATED / WRONG_PHASE / ready）、
> `g.move`（棋盘 / 手牌 / 临时区；装备只能手牌内换位）、`PlacementOf` / `InFieldAt` / `Legal`（board.js canPlace +
> 召唤物范围门）、`SummonRange` / `SummonExcluded` / `OwnerRangeOf`（`ownerRange` 走 loadout 解析后的攻击范围，
> 杰西卡的盾走固定相邻四格；`ownerRangeOutside` 反过来排除）、`LiftOutOfRange`（转向 / 晋升 / 移动后把越界召唤物
> 退回堆叠，按范围 / 范围外 / 相邻四格六条 toast）、`RoomForOutOfRange`、`MoveChessToBoard`（棋盘内移动 / 交换 /
> 原地转向、部署上限、`onTraitDeploy`）、`Reorient`、`PutBack`、`ReturnTokenReal`（`_returnToken`：并堆叠、
> 优先槽、`allowTemp:false` 时可失败）、`MoveTokenToBoard`（份数拆分、主人必须在场、与主人交换的 `ownerAfter`）、
> `MoveToHand`（召唤物回手牌 / 干员撤退与交换）、`SwapContainers`。
> `LegalHook` 降为覆盖钩子（未填时走真实规则）；`IMatchGameData` 增加带默认实现的 `Token(id)`；`CountOf` 改回
> JS 的 `count || 1` 语义（0 / 非数都算 1）。
> 对拍：`tools/dump-matchplayerplacement.mjs`（73 项：闸、合法性（含范围 / 范围外 / 相邻四格）、拒绝分支、
> 部署 / 撤退 / 交换、部署上限、召唤物拆分与回手牌、越界收回与 toast、转向的槽位检查）+
> `MatchPlayerPlacementParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 515 批（**准备阶段的意图**：`player/prep.js` + `economy.js` 的资金侧）。
> `MatchPlayerState`（新 partial 文件 `Sim/Match/MatchPlayerPrep.cs`）：`TrainPieceOf` / `ReconTrain`（教官 + 学员、
> 附加 `bond_recon` 与教官盟约、`bondGrantSrc['recon:<回合>']`）、`PieceGarrisonIds`（学员并集教官的特质）、
> `ReconTrainCancel`（只回收这一条关系实际加的盟约）、`RetainReconTraining`（精锐续接 / 两人合并即失效）、
> `PickReward`（常规手牌满拒绝、价格 / 资金 / 已售、Cathy 细胞每人一次）、`SetReady`（个人选择 / 临时区不为空 /
> 取消就绪把到期推回本 prep）、`ResolveTemp`（到期干员卖回池 + 装备回库存、装备销毁、召唤物堆叠移除）；
> 新增 `ReleaseItemStockHook`（items 批次填上）。`MatchPlayerEconomy.cs` 先落资金三件套
> `AddFunds` / `Spend` / `AfterSpend`（商店与买卖留待后续）。
> `IMatchHost` 增加带默认实现的 `Dev` / `OnReadyChanged`；`IMatchGameData` 增加 `IsRecon`。
> 对拍：`tools/dump-matchplayerprep.mjs`（51 项：特训 / 替换 / 取消 / 精锐续接、模式与回合闸、奖励六种分支、
> Cathy、Ready 与到期回推、临时区结算、资金三件套）+
> `MatchPlayerPrepParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 516 批（**对局层的经济与商店**：`player/economy.js` 余下部分）。
> `MatchPlayerState`：`AddLayers`（层数上限按模式、`m.layer` 提示、`onLayers`）、`PriceOf`（`onPrice`）、
> `ChessSlotOf` / `RollChessSlot`（助战价、7 阶商店的 `tier7Share`、`diyRollEntries` 并进抽签）、
> `ActiveBondIds` / `ShopBiasBonds`（`behaviour.shopBias`）、`RollItemSlot`（房间规则 `shopBias='bondBias'` 的现算
> 分支 + 模块层偏置）、`ConsumeTestShop`、`RollShop`（冻结位保留）、`OpenLevelSlots`（升级只多空槽）、
> `ClearUnfrozenShop`、`Buy` / `Refresh` / `Freeze` / `LevelUp` / `Sell`（AI 手牌满拒绝、DIY 槽拒绝、出售退装备 / 退副本）。
> 挂点：`MainPoolHook` / `DiyRollEntriesHook` / `ComputeBondsHook`；`IMatchHost` 增加带默认实现的
> `ShopRng` / `MainPool` / `SendTo` / `Test` / `Rules` / `Behaviour`；`IMatchGameData` 增加
> `MaxShopLevel` / `Tier7Share` / `ShopSlots` / `ChessPrice` / `ItemPrice` / `SupportPrice` / `SellPrice` /
> `RefreshPrice` / `UpgradeBase` / `ModeId`（接口默认实现）。
> 对拍：`tools/dump-matchplayereconomy.mjs`（50 项：层数、价格、抽签 / 冻结 / 清空、升级、购买六种分支、刷新、
> 出售、测试房间排队商店）+
> `MatchPlayerEconomyParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 517 批（**对局层的装备与法术**：`player/items.js`）。
> `MatchPlayerState`（新 partial 文件 `Sim/Match/MatchPlayerItems.cs`）：`SlotPolicy`（`matchSlotPolicy`：房间规则
> `morphPairing` 优先、否则模块层 behaviour；官方 / plus 两档）、`VictoriaExtraSlot`、`Equip`（每名干员 2 件、
> 第 3 件顶掉 `replaceUid` 或最旧、满格先顶替的消耗型装备含拒绝回滚 / `keep`、装上即合成的同名对）、`Attach` /
> `TakeReplaced`（`equipCapacity` + 变形同构体不占位）、`UseArt`（范围格按朝向旋转、每回合 2 次、效果不可用拒绝）、
> `Destroy` / `DestroyItem`（内容层不过闸、已装备也能销毁）、`UnequipAllowed` / `PlayerUnequipAllowed` / `Unequip`
> （原子回滚到原下标）。`ReleaseItemStock` 的真实默认实现（还 `m.itemPool` 欠账）落在这里。
> `IMatchHost` 增加带默认实现的 `RegistryHas` / `DispatchItem`；`IMatchGameData` 增加
> `ItemKey` / `EquipPerChess` / `MaxArtsPerRound` / `EquipCapacity`（接口默认实现）。
> 对拍：`tools/dump-matchplayeritems.mjs`（55 项：装备 / 第三件顶替 / 指定顶替 / slot_cap / 同名合成 / 消耗型三支 /
> plus 档变形 / 法术 / 销毁 / 拆卸）+
> `MatchPlayerItemsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 518 批（**对局层的助战**：`player/support.js`）。
> `MatchPlayerState`（新 partial 文件 `Sim/Match/MatchPlayerSupport.cs`）：`SetSupport`（服务端卡池复核、整份拒绝、
> bot 恒 false、`m.log.warn` 文案）与 `PrepareSupports`（第一回合记录本局商店里真的买得到的那些；不在卡池的逐条
> `{0} … 本次禁用` toast，`supportGranted` 回写）。
> `IMatchGameData` 增加带默认实现的 `SupportConfig` / `CheckSupport(entries)` / `IsSupportChess(id)`（委托已移植的
> `Support` 静态类）。
> 对拍：`tools/dump-matchplayersupport.mjs`（18 项：bot / 形状 / 重复 / 卡池外 / 精锐 / 自选 / 超槽位 / 空选择 /
> 有效选择、prepare 的空 / 有效 / 掉出卡池 / bot）+
> `MatchPlayerSupportParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 519 批（**盟约账本**：`server/match/bondsMeta.js`）。
> 新增 `Sim/Match/MatchBondsMeta.cs`：`PieceBonds`（自己的 ∪ 变形同构体配对 ∪ 特质授予 ∪
> `meta.data.bondGrants`，再按本局摘除过滤）、`ComputeBonds`（三种计数模式、调和 +1 与 `harmony` 字段、助力上阶按
> 同名 / 精锐变体、独行向下阈值、`bondCountBonus`、持久 `layers`）、`OffBondCounts`（本局禁用但玩家有成员）、
> `ThresholdsOf` / `TierFor` / `ActivatedLayers`、`BondList`（激活优先 / 层数降序 / 数据顺序，`full` 带
> thresholds / countsHand，`off` 灰盘）、`BondsWithGains`（战果层数预览，封顶）与 `BondSnapshot`。
> `IMatchGameData` 增加带默认实现的 `MorphPairing`。
> 对拍：`tools/dump-matchbondsmeta.mjs`（24 项：单棋子盟约 / 变形两档 / 额外授予 / 摘除、整套状态、调和 / 助力 /
> 独行、关闭盟约、视图列表两种、战果预览与快照）+
> `MatchBondsMetaParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 520 批（**回合生命周期与战斗输入**：`player/round.js`）。
> `MatchPlayerState`（新 partial 文件 `Sim/Match/MatchPlayerRound.cs`）：`StartRound`（本回合计数重置、收入 +
> `onIncome` 改写、召唤物补发、商店重摇保留冻结位、升级价逐回合递减）、`EndPrep`（到期临时件、清空未冻结商店、
> 余钱保留判据）、`Eliminate`（副本 / 装备 / 召唤物清空）、`RecomputeReal`（布阵合法性撤离 → 越界召唤物 → 临时区
> 补位 → `MatchBondsMeta.ComputeBonds` → `onBondActivate` / `onBondChange` / `onActiveBonds`）、
> `ActivatedLayersNow` / `BondsView`（战果层数预览）、`BattleInput`（装备 / `pieceData` / 自选 / 补位 / 技能模组 /
> 潜能练度 / 皮肤 / 特训学员与链式特训 / 联防 carryState / bonds 快照 / 摆放顺序 / 战斗效果 / 装置覆盖）、
> `ReconChainEntry`、`PlacementOrder`。`Recompute()` 未填钩子时改走真实实现。
> `IMatchHost` 增加带默认实现的 `IsCurrentPlayer`；`IMatchGameData` 增加 `Income(round)` / `LeftoverKeptBands`；
> 新增 `DiyPickOfHook`。
> 对拍：`tools/dump-matchplayerround.mjs`（12 项：开局收入与商店、期末结算与余钱、淘汰、重算的盟约钩子 / 撤离 /
> 越界、战果视图、完整 battleInput（五种单位分支 + 链式特训）、链式特训环）+
> `MatchPlayerRoundParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 521 批（**私人视图与悬赏文本**：`player/views.js` + `choices.js` 的悬赏小助手）。
> 新增 `Sim/Match/MatchPlayerViews.cs`：`PieceView`（golden / tier / items / count / ownerUid / 皮肤 /
> `item.params.inherited_key` 的「已继承」数据 / 棋盘行列与朝向）、`EffectsView`（策略 band 行、效果栏的 hidden 与
> counter、悬赏行的剩余场数与官方富文本）、`PrivateView`（商店与报价、手牌 / 临时区 / 棋盘、`canReady`、
> 个人选择两种、`bondList(full + off)`、支持列表、loadout / ops / standIns / diy / 特训、配对队友棋盘、统计）。
> 新增 `Sim/Match/MatchBounty.cs`（`choices.js` 的 `bountyBattles` / `isMultiRoundBounty` / `bountyText` /
> `bountyCard`：多轮卡「接下来两场作战」的富文本改写与卡片视图）。
> `IMatchHost` 增加带默认实现的 `PrepMapChars` / `NextEnemiesFor` / `BossMateView` / `NormalMateView`；
> `IMatchGameData` 增加 `Band(id)` / `Effect(id)`。
> 对拍：`tools/dump-matchplayerviews.mjs`（17 项：悬赏文本五种 / 卡片两种、pieceView 五种、effectsView、
> 私人视图的悬赏型与重构型）+
> `MatchPlayerViewsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 522 批（**100 席变体与小队**：`player/rules.js` + `unite100.mjs` 的小队结构）。
> 新增 `Sim/Match/MatchPlayerRules.cs`：`VariantOn`、`Pool`（每人一份完整原始副本的独立池，懒建并保持整局，镜像
> 本局助战）、`DrawPool`（重构配对池 → 变体自有池 → 共享池）、`MainPool`（开关关掉时返回同一个 `m.pool` 对象）、
> `RollMain`（重构模拟的自主禁用过滤 + 盟约倾向加权；两者都没有时与原池逐字节相同）、`PoolOf`（自选库存 → 自有 /
> 共享池，副本的唯一派发点）、`Squad` / `SquadPeers` / `InSameSquad`。
> 新增 `Sim/Match/MatchSquads.cs`（`unite100.mjs` 的小队结构：每 4 座一队、队号、队内座位与同队判定）。
> 商店抽签改走 `RollMain`；`IMatchHost` 增加带默认实现的 `Variant` / `BannedChess` / `SupportSupply` / `OrderPlayers` /
> `ReconPoolFor` / `ReconSelfBannedChess` / `ReconBondLeanWeights`；新增 `DiyStockHasHook` / `DiyStockPoolHook`。
> 对拍：`tools/dump-matchplayerrules.mjs`（28 项：开关与对象身份、自有池容量与取副本隔离、配对池、四种抽签序列、
> 小队判据）+
> `MatchPlayerRulesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 523 批（**自选编队**：`player/diy.js`）。
> 新增 `Sim/Match/MatchPlayerDiy.cs`：`SetDiy`（`checkDiyPicks` 复核、槽位普通 / 精锐合成记录 `diyRecord`、
> `diy` 冻结选择）、`DiyGameDataView`（这位玩家的 GameData 视图：`chess` 返回合成记录、`token` 兜底
> `backups.tokens`、`placeableTokens` 按 owner 形态 × 潜能 × 技能 / 模组变体算部署上限）、`MatchDiyStock`
> （每个槽位自己的副本 + take / give / snapshot）、`SetDiy` 后的视图装配（`RebuildPlayerView`，冲突层可覆盖）、
> `BuildDiyStock` / `InitDiyStock`（本局盟约全关的槽位无库存并进 `diyBanned`）、`DiyStockEntriesForShop`（调度中心
> 等级门）、`DiyStockEntries`（奖励 / 随机发放）、`diyPickOf`（普通 / 精锐 id → 槽位选择）；
> `poolOf` 增加自选库存分支，商店抽签与奖励报价改吃真实自选库存。
> `IMatchHost` 增加带默认实现的 `IsKittedChar`；新增 `RebuildPlayerViewHook`。
> 对拍：`tools/dump-matchplayerdiy.mjs`（26 项：拒绝分支、有效选择与视图记录、token 兜底、diyPickOf、库存容量与
> 盟约全关、抽签条目与调度中心门、取空）+
> `MatchPlayerDiyParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 524 批（**干员冲突兼容**：`player/conflict.js`）。
> 新增 `Sim/Match/MatchPlayerConflict.cs`：`SetConflict`（`checkConflictPicks` 逐项复核、`data.workshopConflicts.chess`
> 里按包挑记录、冻结 `conflict`、`_conflictRecords`）与 `ConflictGameDataView`（只替换挑选过的 `chess` 记录，其余
> 全部委托）；`RebuildPlayerView` 改为完整装配链：对局数据 → 自选视图 → 冲突视图（后叠的赢）。
> 对拍：`tools/dump-matchplayerconflict.mjs`（15 项：bot / 坏形状 / 冲突表外 / 有效选择、视图三层叠加）+
> `MatchPlayerConflictParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 525 批（**对局波次助手与联防出怪**：`waves.js` 的纯工具 / 路线 / 联防段）。
> 新增 `Sim/Match/MatchWaves.cs`：常量（`ACLOON` / 占位符 / `MIN_ACTION_INTERVAL_RATIO` / `MAX_ACTION_UNITS` /
> 联防 0.5 s 与 5 s）、`WeightedPick` / `RoundHalfEven`、属性战力链（`IsFlyKey` / `AttrPower`（float32 与
> `beFactors` 反推）/ `BeFactor` / `ReplacedCount` / `ClassOf`）、预览（`GateOf` / `PreviewInfo` / `PreviewOf`）、
> 路线（`RouteByMotion` / `RouteSideOf` / `RouteGroup` / `RouteIndexIn` / `RouteSpawn`）、自绘地图
> （`StageRoutesOf`（剔除 boss 区域路线）/ `StageBossRoutesOf` / `BossStandsStill`（`SELF_BOUND` / `stillBoss` /
> 移速 0）/ `MirrorMovingLeaders` / `ScaleRoute`（含 `steps` 的 p / pos，JS `Math.round`）/ `UniteRoutePlan` /
> `ReentryRouteOf`）与联防出怪（`HostAction` / `BuildUniteWave`：按主人口分组、W/M 步长、两段路线）。
> `IMatchGameData` 增加带默认实现的 `Enemy` / `Wave` / `Stage` / `Factions` / `Unite` 五项。
> 对拍：`tools/dump-matchwaves.mjs`（21 项：真实 `data/*.json` 上的 GameData + 45×60 自绘地图夹具，含 8 条路线与
> 2 条 boss 区域路线；加权抽取、属性战力、预览坑位、路线分组 / 轮换、缩放、两段联防路线、6 组联防出怪与预告）+
> `MatchWavesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 526 批（**回合抽取与普通 / boss 波次**：`waves.js` 的 setup / 回合 / 波次 / 悬赏段）。
> `MatchWaves` 增加 `PlaceholderMap` / `PickRoundEntry` / `MakeTypeSchedule`（含重构模拟的 `factionSetup`：
> `fixedRounds` / `typeCounts` 与涤墨 `DimoPick`）/ `SetupMatchWaves`（地图按权重、3 个随机类型、首领 / 隐藏首领、
> 独立 `waves:schedule` 排程流）/ `RoundPick`（setup 现成 pick 或纯 factions 按边缘分布现抽）/ `ScaleFor` /
> `RoundMods` / `TemplateSpawnsOf`（占位符换键、移动类别不同整条跳过、`ReplacedCount`、`mods.slot`、领袖只吃
> ATK / 移速不吃 HP）/ `EntriesView` / `StageTemplateId` / `StageBossTemplateId` / `StageBossIdsFor` /
> `BuildNormalWave`（地图自绘路线换表 + 半场中线）/ `BuildBossWave`（`_s` 模板切换、首领与部位走 boss 场地路线、
> 其余模板路线按比例缩进场地）/ `BountyPlanOf` / `BountySpawns` / `WithBounties`（悬赏单位插进宿主动作后整段重排）。
> `IMatchGameData` 增加 `Mode` / `Boss` / `InactiveEnemies` / `StageIds` / `BossWeights` / `HiddenRound` /
> `BossRound` / `RoundCfg` / `CombatTimeLimit` / `EnemyScale` 十项。
> 对拍：`tools/dump-matchwaves.mjs` 扩到 32 项（真实数据 + `mode_multi_hard` / `mode_single_funny`：6 组 setup、
> 17 个 pick、排程、纯 factions 抽取、倍率、bossIds、11 个普通波次、7 个 boss 波次、5 组悬赏）+
> `MatchWavesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 527 批（**联防规划与 LP 归属**：`unite.js` + `unite100.mjs` 的规则层）。
> 新增 `Sim/Match/MatchUnite.cs`：`PlanUnite`（单人 null / ≤ 4 人房间级 / `variant` 走按队）/ `HelperStats`
> （场上单位 · 激活盟约 · 层数含本回合待入账并按 settle 封顶 · 结束时站着的人）/ `HelperOrder`（先按
> 单位 > 盟约 > 站着 > 座位 选 maxHelpers，再按 单位 > 盟约 > 层数 > 站着 > 座位 排）/ `UniteSurvivors`
> （存活 + 未入场 + 未重新入场；`uniteRuntime` 不计）/ `CombineUniteResults`（多场折一份：帮手 / 漏怪者并集、
> 战果合并、`synthetic`）；100 席按队：`SquadsOf` / `PlanUniteBySquad` / `SquadHasLeaks` / `SquadStrength` /
> `CanRelay` / `RelayLeak` / `TakeUnhandled` / `PickRelaySquad` / `PlanRelayBySquad` / `RelayPlanFor`。
> `uniteBattleOpts`（battleInput + dispatch 的战场配置）留给下一批。
> 对拍：`tools/dump-matchunite.mjs`（17 项：7 位合成棋手 + 真实敌人记录：指标、帮手排序、房间级 / 按队计划、
> 小队分组与实力、存活计数、合并、阶段 2 的接手与转交计划）+ `MatchUniteParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 528 批（**联防战场配置**：`unite.js` 的 `uniteBattleOpts`）。
> `MatchUnite` 增加 `UniteBattleOpts`：`buildUniteWave` 出怪 + 每位帮手的 `PlayerBattleInput`（召唤物只带技力；
> 自己战斗里倒下的带 `down`；其余 HP 比例 + 技力），两位帮手时第一位站右半场 —— 官方单块带 +8 列平移、
> 左右两半的图按镜像轴不再平移；`onBattleStart` 派发后取事件里可能被改写的 `input`。`battleInput` / `dispatch`
> 由调用方注入（接 `ps.BattleInput` / `m.dispatch`），对拍用固定桩把这两层隔离。
> 对拍：`tools/dump-matchunite.mjs` 扩到 18 项（官方 / 左右两半两种布局、1 / 2 位帮手、有 / 无战果、空计划）+
> `MatchUniteParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 529 批（**结算评语 · MVP · 奖杯 / 奖励**：`results.js`）。
> 新增 `Sim/Match/MatchResults.cs`：`AssignTitles`（`max` / `min` 两种规则、`onlyOnWin`，按统计名次 →
> 与最佳值接近度 → 条目顺序 → 座位 贪心，每人一条 / 每条一次）、`MvpOf`（伤害 → 击杀，编成顺序破平）、
> `TrophiesFor`（按通过回合数、隐藏核心覆盖、单人 0）、`RewardFor`（基础数 × 难度 / 模式系数、JS 四舍五入）、
> `BuildResult`（`roundsPassed`、编成行含精锐 / 阶级 / 装备 / 自选 / 补位、MVP、活跃盟约、统计块、评语 /
> 奖杯 / 奖励、`teamLp` / 变体 / 测试标记；测试局不发奖）。
> `IMatchGameData` 增加 `Titles` / `Config` / `IsSolo` 三项。
> 对拍：`tools/dump-matchresults.mjs`（7 项：真实 titles / tuning / trophies / rewards，胜 / 负 / 测试 / 单人
> 四种帧）+ `MatchResultsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 530 批（**最终攻势 / 隐秘核心助手**：`finalAssault.js`）。
> 新增 `Sim/Match/MatchFinalAssault.cs`：`BOSS_HIT_STEPS`、`BossFieldPlacement`（棋盘行 9–12 → 首领带，
> 右半场按地图镜像轴翻、RIGHT ↔ LEFT）、`PairPlayers`（带种子的初始配对；`previous` 让已配对穿过掉线）、
> `BossPoolShareOf`（gamedata 的 `bossPoolShareOf`：单人 `solo`、多人 `aliveFull` 下限 = 座位数）、
> `BossPoolHp`（bloodPoint[difficulty] × 份额 × 调参倍率）、`SharedBossPool`（共享血池：不足 1 血的那一下取走剩余、
> 多阶段夹在 1 血 + `TakePhase` 原子推进）、`HiddenEligible`（难度白名单 / 层数阈值 350 / 1200 / 队伍 LP > 1）、
> `CreditPool`（接管战场只记重演超出已报的部分）。
> `IMatchGameData` 增加 `DifficultyName` / `SeatCap` / `BossHpMul` / `BossPoolShare` 四项。
> 对拍：`tools/dump-matchfinal.mjs`（10 项：官方 / 左右两半布局的落位矩阵、6 组配对、4 个首领 × 4 档存活与四种难度、
> 血池伤害 / 阶段、隐秘核心资格、接管池）+ `MatchFinalAssaultParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 531 批（**AI 队友表情**：`botEmotes.js`）。
> 新增 `Sim/Match/MatchBotEmotes.cs` + `IEmoteMatch` 读面：人机混合判定、`SendEmote`（表情目录 / 1000 ms 冷却 /
> 只限活着的 AI）、`OnHumanEmote`（七组问答，至多一位不在冷却中的 AI 回）、`OnPickCard` / `OnStartUnite` /
> `OnMerge`（同一棋手本回合第 3 次合成）/ `OnGiftTicker` / `OnSettle`（同回合一次；结算语按伤害第一 / 漏怪 /
> 完美 / 金币）/ `PickSettleEmote` / `ResetRoundCounters`。
> 对拍：`tools/dump-matchbotemotes.mjs`（14 项：拒绝分支、冷却、问答、抽卡、联防、结算与下一回合、合成计数、
> 送礼）+ `MatchBotEmotesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 532 批（**测试日志的切片与重组**：`testTrace.js` + `testReplay.js` 的可移植部分）。
> 新增 `Sim/Match/MatchTestTrace.cs`：`TEST_INPUT_METHODS` / `TEST_JOURNAL_CAP`、`TestSlice`（步数预算：录像按
> 工时、重放按日志步数停；`Note` / `Stop` / `Wall`）、`DecodeTestTrace`（分片重组与四类拒绝：缺片 / 乱序 /
> 分片规格 / 缺 `part`）。`installTestTrace` 与 `replayTestMatch` 属于 JS 运行时管线（改写调度器 / 重建 Match），
> 端口侧由本地调度器直接提供等价能力，文件头已注明不再逐行照搬。
> 对拍：`tools/dump-matchtesttrace.mjs`（12 项；用 `tools/stub-match-loader.mjs` 把 `testReplay.js` 的
> `./Match.js` 换成占位，纯函数仍取自原文件）+ `MatchTestTraceParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 533 批（**对局的类型化数据视图**：`gamedata.js`）。
> 新增 `Sim/Match/MatchGameData.cs`（实现 `IMatchGameData`，并把原文件整份方法面都落下来）：构造里做
> getConfig / getMode（含 `reconModes.modeWithRecon` 合成）、模式级全局逐字段 `mergeData` 覆盖、口径
> `variantDataPatch`（`deploy: "max"`）、`morphPairing` / `morphSlots`、形态投影 `formView`、固定赠礼家族
> （`SERVER_GAIN_EQUIP` 的 `bbStr.chess`）、`visibleChess`（排除 recon_ / golden / diy / hidden）、
> `shopItemsByTier`（`simdata.isShopItem`，逐阶排序）、`bondIds`（排除 recon_，按 identifier）、
> 停用盟约 / 敌人、tuning、助战配置归一。方法面：首领血池（`bossPoolHp` / `bossPoolShare`）、
> `titles`（tuning 覆盖）、全部 id 查找 + 补位（记忆化）、`baseIdOf` / `goldenIdOf` / `isGolden` / `tierOf`、
> 经济（`income`、三处价格、`rewardOffer` 受 `MAX_OFFER_SLOTS` 钳制、`poolCopies` 的 coop 倍率、
> `itemPoolCopies`、`isUnlimitedGiftItem`、`mergeCount`、`leftoverKeptBands`）、模式（`isSolo` / `isRecon` /
> `difficulty` / `lastRound` / `bossRound` / `hiddenRound` / `tier7Share` / `roundCfg` / `spRounds` /
> `upgradePrices` / `upgradeBase` / `shopSlots` 含 dev 覆盖）、计时（`prepTime`、`combatTimeLimitReal` ×
> `combatTimeScale`、`bossLevelTime`）、敌人倍率（`baseEnemyScale` / `enemyScale`）、`timer`、
> 首领超时四件套 + `bossOvertimeDue`、`dp` / `unite` / `hiddenCore` / `bans` / `bandDraft`、
> `bossWeights`、盟约（`bandAllowed` / `bandIds` / `startLp` / `bandBondIds`）、召唤物 `placeableTokens`
> （技能分支的 `bySkill` + talent/skill 来源判定 + `deployLimit` 取 `min(…, 9)`）、助战六件套。
> `IMatchGameData.Difficulty` 是早先留的 int 占位（gamedata 的 `difficulty` 是名字），`MatchGameData`
> 返回 0，真名走 `DifficultyName`；`bans` 另给具名 `BansOf` 供压测逐个难度。`shopSlotOverride` 字段照留，
> 供「全量模拟」写商店位。
> 对拍：`tools/dump-gamedata.mjs`（205 项：真实 data 的 17 个文件 + `mode_multi_hard` / `mode_single_funny` /
> `mode_multi_funny`；默认值表、逐回合经济 / 计时 / 倍率 / 商店位、价格与合成、池副本、盟约排序与关联、
> 首领权重与血池（含 8 座房间不被 4 座校准钳住）、补位记录、评语、召唤物、助战卡池与校验、
> `bossPoolShareOf` / `itemKey` 纯函数）+ `MatchGameDataParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 534 批（**机变抽卡生成**：`choices.js` 的生成侧）。
> 新增 `Sim/Match/MatchChoices.cs`：家族名表、多轮悬赏（`MULTI_ROUND_BOUNTY_BATTLES` / 判定 / 场数 /
> 富文本改写）、重构决策（`reconDraftEntries` 去重 / `reconDraftCards` / `reconFamilies` /
> `reconScheduleEntry` 按官方终极多人的 SP 回合合成）、`scheduleFor`（含兜底道具补给）、`bountyDraftKind`、
> `eligibleItems` / `itemCard`、`generateDraft`（家族权重 → 空表回退 supply → `players > 6` 一人一张 → `idx` /
> `family` / 事件 id）、`reinforcementBond` / `cardTargetBonds` / `draftBounty` / `bountyCard`、
> 结构化悬赏的 `initialRuleSet` / `hunterFill` / `structuredBounty` / `bountyDraftCards`（官方牌组 + 补齐 +
> 人多重复）、`shopDraftCards`（逐格独立抽、可重复、tier 回退）、`tacticCard` / `tacticDraftCards`（R11 只出
> `kinds`、地形卡只给本图、死盟约过滤）、`buildCards`、`cardView`。`applyCard`（注册表 → 家族默认 → EffectRef，
> 要 Match 的派发器与玩家写入面）留给后续批次。
> `IMatchGameData` 增加 `Choices`（原始表）一项。
> 对拍：`tools/dump-matchchoices.mjs`（348 项：真实 choices.json 的 129 张悬赏 × 判定 / 场数 / 四种牌组归属、
> 43 张战术卡的目标盟约与驰援盟约、3 个 mode × 7 个回合 × 3 个种子的整桌抽签与卡面、8 人桌、过滤面、
> 三个家族的独立入口、合成 `reconDecisions` 的条目 / 家族 / 回合合成 / 多组抽签）+
> `MatchChoicesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 535 批（**客户端战报校验与层允许**：`fields.js` 的校验面 + `operatorTraits.js` 的两个判据）。
> 新增 `Sim/Match/MatchFields.cs`：常量（`MAX_TICKS_PER_INTERVAL` / `INTERVAL_MS` / `GAME_SPEED` /
> `HARD_CAP_SECONDS`）、`MaxTicksPerInterval`、`EmptyPerPlayer` / `SyntheticResult`、`SpecBounds`（排班数 /
> 联防来源数 / 内容后代上界（`derivedKeys` 正则扫记录 + `offspringPerParent` 的 `.enemy_key` / `.cnt` /
> DeathRattle）/ 不计数键 / 每玩家 uid·名字·可上场单位（含召唤物与自选召唤）/ 起始层数 / 层允许（IN_BATTLE
> 特质的 `bond_add_count` 与 `ADD_BOND` 转授、`max_add_count_per_battle` 上限、`extra_cnt` 无上限）/
> `layerCap` 与 `maxTime`）、`UniteBillBounds`、`ValidateClientResult`（形状 / 原因 / 时间 / 玩家集合 / 击杀与
> 总数上界 / 漏怪键与多重集 / 不计数漏怪 / 联保存量（`uniteRuntime` 只走后代预算）/ 完美一致性 / 层收益上界
> 与「层收益关闭」/ 金币 / 单位终态 / 单位统计白名单 / 标记 / `resolved` 两层口径 / 联防 `unspawned`）。
> `Sim/OperatorTraits.cs` 补齐 `OperatorTraitLayerAllowance`（逐 unit 的 operatorTrait 天赋树里 `layers`
> 的 `bond` / `selfActive` / `maxPerBattle`）与 `RequiresTraitLayerAuthority`。
> `IMatchGameData` 增加 `Garrison`。
> 对拍：`tools/dump-matchfields.mjs`（38 项：5 份 spec 的 bounds、无 gd / 裸 spec、3 组联防上界、20 个战报
> 案例（合法 / 玩家集合 / 计数 / 键 / 多重集 / 不计数 / 完美 / 层上界 / 层禁用 / 金币 / 单位状态 / 标记 / 联防
> runtime 与 source / unspawned / 缺字段）、合成 operatorTrait 记录的允许值（含 Infinity）与权威拒绝）+
> `MatchFieldsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 536 批（**备战期 DSL 元编译**：`dslMeta.js`）。
> 新增 `Sim/Match/MatchDslMeta.cs`：八个钩子映射（roundStart / income / buy / sell / refresh / merge /
> levelUp / battleResult）、`DslMetaCtx`（可缺省的 rng / bond / bonds / bondActive / addFunds / addLayers /
> grantItem）、`CompileDslMeta`（`validateDsl` → 宿主 pluginId → `meta.on` 分组 → 每条按 `if` 过滤后跑
> `do`）、`PrepBondActive`（ctx.bond → ctx.bonds → ctx.bondActive 的回落与 tier 比较）、`PrepCond`
> （`round` 严格相等、`bondActive` 前置、`chance` 最后抽且不消耗其它条件）、`RunPrep`（funds 的 `setIncome`
> 写 `ev.income`、layers 的 `plugin:<id>` 理由、gainItem 的 `plugin:<id>` 来源）、`RegisterDslMeta`
> （`effect:<本插件 id>:` 键门 + `IMetaRegistrySink`）。`effectsMeta` 的注册表本体留给后续批次。
> 对拍：`tools/dump-matchdslmeta.mjs`（17 项：两份合法规格 × 三种 ctx（完整 / 只有 bonds / 全缺）+ 六种错误
> （版本 / 触发器 / 缺 meta / 缺插件 id / 插件不一致 / 键类别）、四个注册案例）+ `MatchDslMetaParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 537 批（**对局元注册表与包声明门**：`effectsMeta.js` 的注册表核心 + `metaPack.js`）。
> 新增 `Sim/Match/MatchMetaPack.cs`：`MatchMetaRegistry`（26 个钩子名 / `GARRISON_HOOK` / `MAX_DEPTH` /
> 键格式 / 非钩子方法的警告 / 后注册者赢 / `fork` 的浅拷贝 / 七个注册糖 / `globals`）、`MetaRefused` /
> `MetaTypeError`、`GuardedMetaRegistry`（只放行声明键、前缀 `*`、跨包 `META_KEY_TAKEN`、只能撤自己注册的键、
> `rollback`、只读面透传、`api` 透传）、`MatchMetaPack`（`KeyDeclared`、`MetaSourceIssues` 的禁用全局与
> 包内 import 深度判定、`BuildRoomRegistry` 的逐包试用副本 / 整包回滚 / 冲突与警告点名）。
> JS 的 `MetaRegistry` 在端口叫 `MatchMetaRegistry`（避开 sim 侧内容模块已有的轻量同名类）；`createRegistry`
> 的内置/内容装配与 `loadMetaModules` 的动态 import 属于启动管线，留给宿主。
> 对拍：`tools/dump-matchmetapack.mjs`（8 项：常量、键声明、注册表全流程（含三类 TypeError / 警告 / fork /
> 糖 / globals）、11 份源码的禁用全局与 import 判定、受限注册表的五步事件 / api 键面 / 回滚后状态、四种装配
> （成功 / 冲突 / 抛错 / 未声明 / 只给警告 / 全失败 / 空包））+ `MatchMetaPackParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 538 批（**引擎不变量检查器**：`invariants.js`）。
> 新增 `Sim/Match/MatchInvariants.cs`（`CollectViolations(m, limit)`，逐条对齐原文件的失败文案）：阶段 / teamLp /
> 首领血池；经济（funds / pendingFunds / lp / 存活与 LP / 手牌与临时区容量 / 溢出队列填空 / 商店等级·升级价·免费刷新 /
> 层数上限）；淘汰玩家不留任何东西；教鞭选择（自己回合的准备期、1–3 张不同卡）；棋子（uid 唯一、
> 未知 chess/item/token、自选槽未填、装备位策略的占格 / 件数 / 唯一无格件、装备类型、副本上限、合并即时、
> 物品合成即时、召唤物主人已部署）；棋盘（界内 / 合法格 / 召唤范围与范围外 / 棋盘上不放装备 / 部署上限）；
> `computeBonds` 一致性；商店与奖励（槽位与布局、价格、禁用干员、自选库存）；自选库存守恒；共享池守恒
> （精灵 / 重构配对池 / 100 席按玩家 / 非池干员不持有）；装备库存欠账；战斗场地与存活者一致。
> `IMatchHost` 补 `GData` / `TeamLp` / `BossPool` / `AllPlayers` / `BenchSize` / `Pool` / `RawItemPool` /
> `ReconPools` / `FieldIds` / `DeployLayoutOf`；`IMatchGameData` 补 `BenchSize` / `TempSize`；
> `SharedPool.Entries` 开放只读遍历。
> 对拍：`tools/dump-matchinvariants.mjs`（15 个 case：干净基线 + 资金 / 手牌数 / 临时区 / 商店等级 / 过期盟约 /
> 重复 uid / 未知干员 / 池未扣 / 禁用干员进商店 / 淘汰残留 / 教鞭选择 / 战斗场地 / 层数 / 首领血池；夹具状态
> 序列化进 probes，C# 侧按同一份重建）+ `MatchInvariantsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 539 批（**特质备战钩子的编译面**：`operatorTraits.js` 的 `operatorTraitHandler` / `hasTraitFor`）。
> `OperatorTraits` 增加 `TRAIT_EVENTS`（八个对局钩子 → meta 的 `when`）、`HasTraitFor(gd, charId)`、
> `OperatorTraitHandler(trait, hook)`：按钩子过滤 `spec.meta.on`、把命中的条目改写成 `roundStart`、
> 把 `gainItem.count` 展开成多条（其余动作原样），再交给 `MatchDslMeta.CompileDslMeta`，最后以**原钩子名**
> 返回 `{ hook: fn }`（空条目 / 未知钩子 → 空表；缺宿主 pluginId 时按 DSL 的错误码抛出）。
> `dispatchOperatorTraits` 需要派发器与玩家全集（引擎运行时），留给后续批次。
> 对拍：`tools/dump-matchoperatortraits2.mjs`（38 项：四份特质 × 九个钩子（含未知钩子）的处理器键 / 动作日志 /
> 事件、缺宿主 id 的报错、`hasTraitFor` 的真实与合成 garrison 表）+
> `MatchOperatorTraits2Parity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 540 批（**机变卡的落地侧**：`choices.js` 的 `applyCard` / `applyDefault`）。
> 新增 `Sim/Match/MatchChoicesApply.cs`：`IChoicePlayer` / `IChoiceApplyHost` 两个最小面（生产侧 `ChoicePlayerAdapter`
> 包 `MatchPlayerState`）；`ApplyCard`（队伍卡对每位存活队友各跑一遍；`choice:<id>` 处理器优先，否则家族默认；
> 之后派发 `onChoicePick`（带 `skipKey`）并 `recompute`）；`ApplyDefault`（悬赏找 `choices.cards.bounty` 的原记录 →
> `addBounty`；装备 → `acquireItem`；战术按效果键：掉装备（受 `PLUGIN_GAIN_COUNT_MAX` 钳制，`rollItemId({pool})`）/
> 盟约加层 / 资金 / 免费刷新 / 下一件精锐装备 / 下一名精锐干员 / 按盟约抽干员（`maxTier` 先按商店等级再退 6，
> 玩家的自选库存并入抽签）/ 装置开关（`#` 键写入 deviceOverrides 后作废布阵缓存）/ 其余键落到 `choice:<id>` 的
> EffectRef）；`addRef` 的 id 走 `ps.m.nextUid()`。
> 对拍：`tools/dump-matchchoicesapply.mjs`（15 个 case：悬赏 / 装备 / 九类真实效果键 / 注册表命中 / 缺效果 /
> 队伍卡（2 活 1 淘汰）/ 未知悬赏，桩玩家记录调用序列、桩对局面记录派发与抽签）+
> `MatchChoicesApplyParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 541 批（**Match 的纯前置与效果来源名**：`Match.js` 的 `parseVerify` / `benchSizesOf` +
> `effectsMeta.js` 的 `offerLabel`）。
> 新增 `Sim/Match/MatchCore.cs`：`MatchCore.ParseVerify`（SP_VERIFY 只认 all / sample）、
> `MatchCore.BenchSizesOf(layout)`（`benchOf(layout, dual ? 'normalL' : 'normal')` 的手牌 / 临时格数）；
> `MatchEffectsMeta.OfferLabel(gd, source)`（策略 `effectName` → `name`、装备（记录或 `piece.id`）、特质所属干员名）。
> 说明：`Match.js` 在本参考副本里**无法 import**（它依赖尚未收录的 `server/viewsDelta.js` 及 match/* 子模块），
> 所以 `parseVerify` 按源码逐字移植、不进 dump；`benchSizesOf` 在 dump 侧照抄它未导出的两行。
> 对拍：`tools/dump-matchcore.mjs`（4 项：全部真实地图 + null 的整备区容量、11 份来源的 offerLabel、
> 真实策略 / 装备 / 干员名）+ `MatchCoreParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 542 批（**引擎内置备战效果**：`builtinMeta.js`）。
> 新增 `Sim/Match/MatchBuiltinMeta.cs`：`IBuiltinMetaCtx` / `IBuiltinMate`（与 effectsMeta 的 ctx 同名同义）、
> 18 个装备 buff 处理器（随机资金 / 盟友盟约加层 / 商店随机取棋 / 每回合固定资金 EffectRef / 同盟约取棋（含
> 池空与「都拿过了」的 toast）/ 下回合资金 / 部署上限 +1 / 立即与延迟升精锐 / 拟态物质（已拥有 ≥2 则再给本体，
> 否则同盟约随机，均可超池）/ 寻呼模块（不重复的同盟约报价）/ 信标（销毁目标、同阶报价、下回合把原干员送给
> 盟友盟约人数最多者）/ 商业包装（每 N 次出售）/ 突变细胞（战后换高一阶普通干员）/ 画卷复制身前干员与装备 /
> 教鞭按完美与否挑悬赏）、4 个持久 EffectRef（每回合资金、信标赠礼（`afterElimination`）、下一件精锐装备 /
> 干员）；`RegisterBuiltins`（按 buff key 解析装备键、兄弟记录合并、博士投影的按具体记录派发）与
> `BUILTIN_ITEM_BUFF_KEYS` / `BUILTIN_EFFECT_KEYS`。
> 对拍：`tools/dump-matchbuiltinmeta.mjs`（40 项：两个键表、注册键 / 每键钩子 / 零警告、40 个处理器 case
> （含关键分支：池空 toast、已拥有 2 张、延迟升精锐的回合开始、信标的三条路径、EffectRef 的计数与移除））+
> `MatchBuiltinMetaParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 543 批（**声明式插件交互窗口**：`match/offers.js`）。
> 新增 `Sim/Match/MatchOffers.cs`：`IMatchOffersHost`（定时器 / 时钟 / 种子 / 缩放 / 存活列表 / 装备库存 /
> `markPublic`）与 `IMatchOfferPlayer`（座位 / 存活 / 托管 / 商店 / 延迟资金 / 落袋动作）；
> `MatchOffers` 持有窗口表与续跑（JS 里是 Match 的 `offerWin` / `_offerTimers` / `_offerResume`），
> 逐行移植开窗（`offersAt` 过滤零秒与卡数不足、按座位抽签 `offer:<plugin>:<id>:…:<seat>:initial`）、
> `offerViews`（座位 / 槽位 / 可用 / 剩余刷新）、`requestOffer` 的五道拒绝（阶段 / 淘汰 / 槽位 / 已选 /
> 卡变了）、`requestOfferRefresh`（每槽上限、优先没见过的卡、同卡不收费）、`_offerAvailable`
> （装备在库且池可收；干员记录存在且 DIY 有主人）、`_offerApply`（六种效果原语 + 失败回滚）、
> `_offerDefault`（bot / 超时；`onTimeout: skip` 记跳过）、法定人数结算、`offersChanged` 的托管补票、
> `_offerProgress` 的续跑（关掉最后一扇窗后才 `later(0)` 触发）与 `offersDispose`。
> 对拍：`tools/dump-matchoffers.mjs`（14 项：`OFFER_CLOSED` + 13 个场景——开窗抽签 / 五道拒绝 /
> 刷新与无刷新 / majority 提前结算 / 超时 auto 与 skip / 全部不可用 / 落袋失败换槽 / 续跑被挡住到关窗 /
> 轮次声明与 multiple 窗口的截止顺序 / dispose）；桩对局用假时钟 + 假定时器重放，事件流与终态逐字节比对；
> `MatchOffersParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 544 批（**单人暂停**：`match/pause.js`）。
> 新增 `Sim/Match/MatchPause.cs`：`IMatchPauseHost`（phase / `isSolo` / `_finalEnding` / `fields` / 时钟 /
> `deadline` / `overtimeAt` / `_bossStartAt` / boss 时钟句柄 + 开关 / `_armDeadline` / `_armRelease` /
> `_bossClockTick`）与 `IMatchPauseField`（`cc` / `live` / `done` / `mode` / 两只计时器 / 两个 rearm 标记 /
> `startAt` / `lastProgressAt`）；`SetPause`（非单人 → WRONG_PHASE；`on:false` 永远接受；仅
> COMBAT / FINAL_ASSAULT / HIDDEN_CORE、无收尾、至少一块 `live && !done` 的场地才冻结；`cc` 场地取消
> 截止 / 放行计时并置 rearm；取消 boss 时钟）、`Resume`（按暂停时长整体后移 deadline / overtimeAt /
> `_bossStartAt` / 场地两只时钟；`client` 重挂截止、`server` 重挂放行；首领阶段重挂 boss 时钟）、
> `ClearPause`（战斗阶段结束只累计 pausedMs）、`ClockNow`（暂停中冻在暂停那一刻）。
> 对拍：`tools/dump-matchpause.mjs`（10 项：冻结→恢复的完整后移与重挂 / 联机拒绝 / 阶段与无战斗与收尾拒绝 /
> clear 只计 pausedMs / 首领时钟与 server 放行 / `cc`·`done` 两处跳过 / clockNow / 手动置位 rearm 标记）+
> `MatchPauseParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 545 批（**重构模拟的按玩家收窄**：`match/reconPools.js`）。
> 新增 `Sim/Match/MatchReconPools.cs`：`IMatchReconPoolsHost`（内容表 / 座位顺序 / 本局抽签禁用与静态禁用 /
> 本局禁用棋子与助战 / `reconChoices` / 自选库存重建）与 `IMatchReconPlayer`；`InitReconPools`
> （仅 `gd.isRecon`；按座位两两配对、奇数末位自成一组，组键 `a+b`，`bannedChess` / `supportSupply`
> 与本局共享池同一份输入）、`ReconPoolFor`、`ReconSelfBannedChess`（全局 ∪ 静态 ∪ 自己禁的；
> 全身盟约都在里面才消失；按 ban 缓存）、`ReconBondLeanWeights`（核心 10% / 附加 20% / 故事集 10%，
> 组内份额总和恒 1；倍率 = 调整后 ÷ 原份额；干员权重取其盟约倍率的平均；按选择签名缓存）与
> `ApplyReconSelfBans`（预重构结束重建自选库存）。
> 对拍：`tools/dump-matchreconpools.mjs`（9 项：非重构的三条查询与建池 / 乱序座位的配对与助战拷贝 /
> 自主禁用（含静态禁用与更换 ban）/ 核心倾向 / 多组倾向 / 空选择 / 库存重建跳过没有 `initDiyStock` 的玩家）+
> `MatchReconPoolsParity.cs`；dump 侧给 `config.modes` 加 `mode_recon_1`（`isRecon` 只看前缀）并两边同源；
> `PARITY OK` + 五门槛全绿。
> + 第 546 批（**重构试炼首领**：`match/reconTrials.js`）。
> 新增 `Sim/Match/MatchReconTrials.cs`（静态类 + `IMatchReconTrialsHost`）：`ReconTrialBossFor`
> （非重构 / 该回合没候选 ⇒ null；`minPlayers` 人数门槛先剔组；座位序里第一个合法 `choices[r]` 赢；
> 没人交就 `deriveSeed(seed, 'recon-trial')` 的独占流抽一条）、`ReconBossSpawnKeyFor`（候选首个 key）、
> `ReconBossWaveFor`（先摘掉 `tag:'part'` 官方部件；`enemy_ws_recon_shp_group` 区域 1 换成源阶方独占 boss；
> AMa-10 / 岁 / shp 三个多 key 组按 `areaIndex` 分场；其余整组 key 逐一追加 `tag:'part'` 伙伴；
> 首领那条同时写 `key` / `enemyKey` 并按·重构记录重算 preview）、`ReconTrialSpawnsFor`
> （普通回合的追加出怪，3 游戏秒、第一条路线）。
> 对拍：`tools/dump-matchrecontrials.mjs`（37 项：候选解析的 8 种分支 + 5 回合 × 4 区域的波次替换 + 4 条追加出怪）+
> `MatchReconTrialsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 547 批（**INFO_CHECK 的整局重抽投票**：`match/setupVote.js`）。
> 新增 `Sim/Match/MatchSetupVote.cs`：`IMatchSetupVoteHost`（阶段 / 玩家表 / 定时器 / `deadline` /
> 重抽节流与序号 / 重抽后的整局字段 / `enterInfoCheck` · `enterBandDraft` · `maybeEndInfo` / 自选库存重建）与
> `IMatchVotePlayer`、`MatchSetupVoteView`；`RequestSetupReroll`（阶段 · 非 bot 未离席已连接 · 版本 ·
> 投票进行中 · 全体真人已连接 · 300ms 节流；记下剩余倒计时、取消 INFO 推进计时器、`setDeadline(0)`；
> 单人真人直接重抽）、`VoteSetupReroll`（票号 / 投票人 / 同意 → 全体同意即重抽，拒绝 → 恢复倒计时）、
> `CancelSetupReroll` / `CancelSetupVote`（按剩余毫秒重挂 `enterBandDraft` 计时器）、`CompleteSetupReroll`
> （独立流 `reroll-setup:<revision+1>`：抽战场 → 抽禁用盟约 → 建共享池（空池抛错）→ 每位棋手重建自选库存；
> 全部成功后才落盘：战场 / 盟约 / 禁用 / 摘除表 / 池；逐位写库存与 `infoReady = botControlled`；
> 版本 +1 并 `enterInfoCheck`；任何异常 → 报错 + 取消投票 + INTERNAL）。
> 对拍：`tools/dump-matchsetupvote.mjs`（11 项：单真人直接重抽 / 两人投票 / 拒绝后恢复倒计时 /
> 取消请求 / 发起人四种拒绝 / disposed · ended · 阶段拒绝 / 300ms 节流 / 真人掉线 / 投票票号与投票人拒绝 /
> 库存重建失败回滚 / 剩余 0 的取消）+ `MatchSetupVoteParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 548 批（**平台面与回合流程的纯助手**：`match/platform.js` 的 `LOADOUT_PHASES` /
> `loadoutPhasesFor` / `mergeLoadoutEntries` + `match/phases.js` 的 `directToHandIds`）。
> 新增 `Sim/Match/MatchPlatform.cs`：`MatchPlatform.LoadoutPhasesFor(decl, rules)`（房间规则
> `prepLoadout === 'prep'` 优先，其次模块层行为开关：缺省 / `locked` ⇒ 只 INFO_CHECK，`prep` ⇒ 另加
> PREP）、`MergeLoadoutEntries(current, incoming)`（浅合并，只收「对象值」条目，数组 / 标量原样交给
> `setLoadout` 去拒）、`LOADOUT_PHASES_LOCKED` / `LOADOUT_PHASES_PREP`；`MatchPhases.DirectToHandIds(gd, env)`
> （`SP_PLAYTEST=1` 才生效，名单 = 记录 `directToHand: true` ∪ `SP_DIRECT_TO_HAND` 逗号表，只收可见非精锐）。
> 对拍：`tools/dump-matchplatform.mjs`（29 项：相位表、12 种声明 / 规则组合、8 种合并形状、8 种环境变量）+
> `MatchPlatformParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 549 批（**观战面**：`match/watch.js` + `fields.js` 的 `snapFrame`）。
> 新增 `Sim/Match/MatchWatch.cs`：`IMatchWatchHost` / `IMatchWatchPlayer` / `IMatchWatchField` 与按插入序的
> `WatchMap`（`watchers` / `watchPref`）；`AddSpectator` / `RemoveSpectator` / `SpectatorSeat`（替身只建一次，
> 被冻结、`alive:false`、`spectator:true`）、`Watch`（非字符串 → BAD_TARGET；客户端战斗走 `WatchClient`；
> 首领 / 隐秘场地只给自己那组；`n:<pid>` 侦察只在没有场地时有效）、`WatchPrefSet`（只记这块场地的玩家 /
> 单人场地那一位 / 绝不记自己）、`WatchTargetOf`、`WatchTargetField`、`Follows`、`FollowScout`（`keep` 保留
> 本阶段的侦察）、`ResendBattle`（重连重发；UNITE 无自己场地时取第一块）、`DefaultWatch`、`WatchBossFields`、
> `SpectatorSpec`（去掉 `contentInfo.funds`、其余计数保留、结果缓存在场地）、`HumansShowing`、`WatchersOf`、
> `SendField`（`m.field` + `b.snap`，`fieldMeta` / `snapshot` 抛错各自隔离）、`NotifyPrepScouts`
> （签名去重：变了推给所有侦察者，否则只推给刚问的那位）。
> `MatchFields.SnapFrame(fieldId, snap)`：`t` 改写成 `b.snap`、`gt` 取快照的局内时间（非有限数 ⇒ 0）。
> 对拍：`tools/dump-matchwatch.mjs`（9 项：观战席增删 / 手动观战与偏好 / 首领分组与侦察 / 默认分配与显示者 /
> 重连重发与场地切换 / 客户端观战的三道门 / 观战 spec 去资金 + 缓存 / 跟随侦察的 keep）+
> `MatchWatchParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 550 批（**状态构建器的纯前置**：`match/views.js` 的助手与状态读者 + `fields.js` 的 `timelineAt`）。
> 新增 `Sim/Match/MatchViews.cs`：`MatchViews.AuditClock`（对局开始后的毫秒数，坏时间戳 ⇒ 0；`Number(null)` 的
> 0 与 undefined 的 NaN 分开）、`FiniteOrNull`（缺失 / 非有限 ⇒ null，其余截断到 `[0, cap]`）、`CultivationInfo`
> （潜能 <6 才给、练度）、`StatusOf(host, ps)`（left / dead / INFO_CHECK deciding·ready / BAND_DRAFT 与 SP_DRAFT 的
> picks·轮次 / PREP ready·acting / 三种战斗阶段的 combat·done / UNITE helping·done / ROUND_START acting / 其余 done）与
> `FieldOf`；`MatchFieldsTimeline.TimelineAt`（空 ⇒ `[0,0,0,null]`，二分找最后一个 `t ≤ gt`）。
> `views.js` 的前三个助手是模块私有的，dump 侧按源码逐字照抄（同第 541 批 `parseVerify` 的做法）。
> 对拍：`tools/dump-matchviews.mjs`（77 项：8 组时间戳 / 10 组胶囊分子 / 7 组潜能练度 / 22 组状态与场地 /
> 8 组时间线）+ `MatchViewsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 551 批（**C2S 意图路由**：`match/intents.js` 的 `_handle`）。
> 新增 `Sim/Match/MatchIntents.cs`：`IMatchIntentPlayer`（14 个 prep 方法：侦察训练 / 买 / 刷新 / 冻结 / 升级 /
> 卖 / 移动 / 装备 / 技能 / 销毁 / 拆卸 / 奖励 / 就绪）与 `IMatchIntentsHost`（抽卡 / 机变 / 窗口 / 表情 / 观战 /
> 托管 / 暂停 / 单位数值 / 开发者 / 战报 / 重发 / 测试指令）；`Handle(host, ps, msg)` 逐条复刻分支：
> `g.infoReady` 的三道门（阶段 / 重抽投票中 / 版本）与去重、`g.choice` 的 `choiceId` 有无、`g.equip` 的
> `replaceUid`、`g.watch` 的 `playerId`、`g.unitStats` 的 `seq` 的 undefined 与 null 之分、`g.leave` / `g.dev` /
> `g.publicFull` / `g.test` / `b.progress` / `b.result` / `b.rehearsalResult` 的各自出口与未知类型 BAD_MSG。
> 对拍：`tools/dump-matchintents.mjs`（5 项：45 条消息的全表 / INFO_CHECK 三道门 / 版本不符 / 未知类型 /
> 错误码透传）+ `MatchIntentsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 552 批（**测试房指令**：`match/testCommands.js`）。
> 新增 `Sim/Match/MatchTestCommands.cs`：`IMatchTestPlayer` / `IMatchTestCommandsHost` / `IMatchTestData` /
> `MatchTestHeldTimer`；`ApplyTestCommand`（测试房门禁 → 每种命令 8 次 / 10 秒限流（先记格子再审计）→ 观战席 /
> 非房主拒绝 → `oversize` 与多余键 → `parseTestArgs` → 执行（异常隔离成 INTERNAL）→ 审计（`testLog` 上限 200、
> 成功计 `testActions`、`markPublic`）→ 待结算的 `testOutcome`）；16 条命令全部落地：资金 / 干员（DIY 无主人拒绝）/
> 装备（超拿 + `SOLD_OUT`）/ 召唤物（棋子主人、`placeableTokens`、同名堆叠 +1）/ LP / 首领血池（首领阶段可写）/
> 队伍 LP / 回合（上限细节串 `round|{"hi":N}`、先淘汰再判定、`startRound` 后补开队伍 LP）/ 阶段（advance 用
> `_testHeld`、battleCheck / prep / sp / combat 各自门禁）/ 商店（整份队列 + 细节串 `shop|{"chess":N,"item":M}`）/
> 计时器（`_testHeld` 与 `_testArmed` 的交换、战斗中拒绝）/ 盟约（层上限 + `bondCountBonus`）/ 策略（草稿期走
> pickBand，之后写 `bandId` 与草稿 picks）/ 升级 / 悬赏 / 选择。
> 对拍：`tools/dump-matchtestcommands.mjs`（32 项：门禁与形状 8 条 / 安静期与战斗场地 / 资金·LP·盟约含上限 /
> 策略与已选策略 / 三种发放含失败 / 悬赏 / 回合与细节串 / 阶段五条 / advance 与无 held / timers 交换与拒绝 /
> 商店 / 血池与队伍 LP / 10 连发的限流）+ `MatchTestCommandsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 553 批（**平台入口**：`match/platform.js` 的类本体前半）。
> 新增 `Sim/Match/MatchPlatformFlow.cs`：`IMatchPlatformHost` / `IMatchPlatformPlayer` / `IMatchPlatformData`；
> `Start`（LOBBY → 数据不可用直接以 error 结束 / dev 跳战斗 / 否则 INFO_CHECK）、`Handle`（观战席只认
> g.watch·g.publicFull（测试房 g.test 例外）、终局后的陈旧战报静默、C2S 形状表 `GAME_TYPES`、`_handle` 异常隔离与
> flush）、`SetLoadout`（相位表 + 休整期合并且未准备；成功后按 skillIndex·moduleId·potential·cultivate 的变化
> 重算召唤并 recompute）、`SetSupport`（仅 INFO_CHECK）、`SetSkins`（任意相位、空选择合法）、`OnDisconnect`
> （取消重抽、恢复暂停、托管权威丢失、排练回退、成员变更）、`OnReconnect`（重同步 + 成员变更）、`ResendPublic`
> 与 `Resync`（整帧 / 私有帧 / 战斗场地 / 备战侦察 / 结算帧）。
> `onLeave` / `_quit` / `dispose` 属于「中途退出与清理」一簇，留待下一批。
> 对拍：`tools/dump-matchplatformflow.mjs`（26 项：开局三态 / handle 门禁与观战席 / 终局静默 / 失败与抛错 /
> 调配四档 / 助战 / 皮肤 / 断线重连 / 整帧重发 / 四种 resync）+ `MatchPlatformFlowParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 554 批（**中途退出与清理**：`match/platform.js` 的 `onLeave` / `_quit` / `dispose`）。
> 在 `Sim/Match/MatchPlatformFlow.cs` 上补齐：`OnLeave`（永久离席 → 取消重抽 / 断连 / 停托管 / 摘观看 / 恢复暂停 /
> 托管权威丢失 / 排练回退 / 成员变更；最后一个真人离开 ⇒ 以 abandoned 结束；PRE_RECON 收总览；然后 `Quit`）、
> `Quit`（机变草稿用默认策略过轮并推进当前回 / SETTLE 记下一回合 / 自己那条普通战斗 forceEnd 或客户端合成结果 +
> `_fieldDone` / LP 清零并 `eliminate(passedRound)` / `offersChanged` / 中途退出 ticker / 首领回合前重新配对 /
> 侦察者改跟下一位 / `_syncTeamLp` / 全灭 ⇒ eliminated / SP 与 PREP 的收尾）、`Dispose`（停跑批 → 停客户端战斗 →
> 停排练 → 关窗口 → 清受跟踪计时器 → 公开帧计时器 → 自有调度器）；新增 `IMatchPlatformField` 与
> `IMatchPlatformRunner`。
> 对拍：`tools/dump-matchplatformflow.mjs` 扩到 35 项（离开 / 唯一真人放弃 / 已结束 / bot / 草稿过轮 / 两种场地收尾 /
> 全灭 / 侦察者改跟 / dispose 幂等）+ `MatchPlatformFlowParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 555 批（**状态构建器的场地行**：`match/views.js` 的 `_fieldProgress` / `publicFieldView`）。
> 在 `Sim/Match/MatchViews.cs` 上补齐：`FieldProgress`（无 cc ⇒ 读 `f.battle` 的 total / killed / resolved，分子夹到分母；
> cc + 已结束 + 有结果 ⇒ 汇总 `result.perPlayer` 的 killed / total，分子优先取场地的 `result.resolved`，缺省时在每人都
> 报了的情况下取 `min(total, 各自和)`；`result.synthetic` ⇒ 改读 `f.progress`；`mode === 'server'` 且有 timeline ⇒ 按
> `_fieldElapsed(f)` 取样；其余 ⇒ 读 `f.progress`）与 `PublicFieldView`（`{ fieldId, kind, players, live }` + 有进度才带的
> `progress`）；新增 `IMatchViewFieldProgress`，`IMatchViewField` 补 `Kind`。`resolved` 未知时仍是 null（不伪造 0），
> 小数分子截断。
> 对拍：`tools/dump-matchviews.mjs` 扩到 101 项（12 组场地：计数器 / 夹分母 / 缺 total / 结果汇总 / 合成结果 / 非数分子 /
> 时间线取样 / 缺时间线 / 小数截断 / 已结束无结果）+ `MatchViewsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 556 批（**分场助手与「下一波」预览**：`match/infra.js` 的 `bossGroupOf` / `bossAreaOf` / `bossAreaRectOf` /
> `bossAreaMidOf` / `normalSideOf` + `match/views.js` 的 `nextEnemiesFor`）。
> 新建 `Sim/Match/MatchViewEnemies.cs`：`MatchBossWaveGroup` / `MatchBossGroupRef` / `MatchBossArea` 与
> `IMatchViewSeatPlayer` / `IMatchViewStageHost`；`NormalSideOf`（`dualNormal` = `Layouts.IsDualLayout`，存活棋手按座位
> 稳定排序两两分组）、`BossAreaOf`（组比地块多时退回第 0 块）、`BossAreaRectOf`（非首领回合 = 普通带）、
> `BossAreaMidOf`；`NextEnemiesFor`（首领回合：分场波次 + 悬赏 + 开发者追加，地图自绘这块场地的路线时按它的战斗矩形
> 分上下批；普通回合：按这一半场走 `routeSpawn` / 悬赏 / 开发者追加 / 重构试炼首领，自绘路线时按普通带矩形分上下批）。
> 对拍：`tools/dump-matchviewsenemies.mjs`（66 项：11 组场景 × 分场 / 矩形 / 中列 / 半场 / 预览；夹具含左右两半的图与
> 两块 boss 场地）+ `MatchViewEnemiesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 557 批（**队友的实时扣分**：`match/views.js` 的 `_pendingLpView`）。
> 在 `Sim/Match/MatchViews.cs` 上补齐 `PendingLpView`：只在 COMBAT / UNITE 且存活时给键；联防的漏怪者给未设上限的
> `uniteLeft` 与封顶的 `pendingLp`；否则先看 `lastResults`（`leaked` 里 `counted !== false` 的条数），COMBAT 再按自己那条
> 普通带（客户端跑的战斗：已结束读 `result.perPlayer[pid]`，未结束读 `progress.leaks`；服务端战斗走宿主给的
> `BattleLeaks`），最后按 `lpCapPerRound` 封顶、截断，为 0 时不带键；新增 `IMatchPendingLpHost` / `IMatchPendingLpField`
> （`_uniteLeft` 先作宿主钩子，等 `unitePhase.js` 那批接上真实现）。
> 对拍：`tools/dump-matchviews.mjs` 扩到 117 项（16 组：相位 / 阵亡 / 联防三态 / lastResults / 结果与进度 / 封顶 /
> 非普通带 / 服务端战斗抛错）+ `MatchViewsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 558 批（**公开视图的一名棋手**：`match/views.js` 的 `publicPlayerView`）。
> 在 `Sim/Match/MatchViews.cs` 上补齐 `PublicPlayerView`：身份 / 连接 / 生命（负数夹到 0）/ 店铺等级 / 棋盘棋子数 /
> 准备态（INFO_CHECK 读 `infoReady`，其余读 `ready`）/ 盟约条（存活才给，`bondList` 不带阈值与 countsHand、灰盘用
> `ps.gd` 或本局 gd）/ 所在场地与 `statusOf` / 托管，最后并入 `PendingLpView`；`MatchPlayerState` 显式实现
> `IMatchViewPlayer`（PlayerId / Left / Alive / InfoReady / Ready），视图直接读真实状态对象。
> 对拍：`tools/dump-matchviews.mjs` 扩到 127 项（10 组：默认 / 坐席与负数 LP / INFO_CHECK 两态 / bot / 离席 / 阵亡 /
> 战斗中的盟约与扣分 / 联防剩余 / lastResults）+ `MatchViewsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 559 批（**备战侦察的落位助手**：`match/views.js` 的 `_diyInfo` / `prepMapChars` / `_onNormalHalf` / `_onBossHalf`）。
> 新建 `Sim/Match/MatchViewPrep.cs`：`DiyInfo`（自选棋子的 charId / skillIndex / uniEquipId）、`PrepMapChars`（准备阶段
> 且本局有医疗盟约时才给那枚 `char_605_cmedic`：地图槽位在 9…12 行 / 0…10 列、别名不含 `multi_only`，id 取 `-seat-1`，
> 名字 / 骨架 / 头像 / HP 从 token 记录读）、`OnNormalHalf`（普通带另一半的映射，右半场镜像并翻 RIGHT ↔ LEFT）、
> `OnBossHalf`（官方两半走 `BossFieldPlacement`，第 2… 块走这位棋手自己的 `bossL` 矩形）；`IMatchViewPlayer` 补 `Seat`，
> `MatchPlayerState` 一并显式实现。
> 对拍：`tools/dump-matchviewprep.mjs`（27 项：自选 4 / 预备干员 11 / 落位 12；夹具含左右两半与两块 boss 场地的图）
> + `MatchViewPrepParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 560 批（**备战侦察的棋盘单位**：`match/views.js` 的 `_prepBoardUnits`）。
> 在 `Sim/Match/MatchViewPrep.cs` 上补齐 `PrepBoardUnits`：先接 `PrepMapChars` 那枚预备干员，再按 `boardOrder`
> （行降序、列升序）逐枚棋子出 UnitInfo——干员取 `fieldRecord(chess)`（补位 / 自选换本体），召唤物取 `gd.token`；
> 名字 / 阶级 / 金卡 / 骨架 / 头像 / maxHp（`Number.isFinite` 才算）从记录读；朝向走 `pieceDir`；装备列 `items`；
> `standInFor` / `diy` / `skin`（自选时按挑中的 charId）与 `cultivationInfo(lo)` 一并带上；`lo` 走这位玩家的
> `loadoutFor`（技能 / 模组 / 潜能 / 练度）。
> 对拍：`tools/dump-matchviewprep.mjs` 扩到 35 项（8 组棋盘：空 / 带装备与朝向 / 无朝向 / 召唤物 / 未知干员 /
> 三枚排序 / 自选与皮肤 / 纯皮肤）+ `MatchViewPrepParity.cs`（`FakeWavesGd` 增加可配置的 chess 记录）；
> `PARITY OK` + 五门槛全绿。
> + 第 561 批（**配对视图**：`match/infra.js` 的 `normalGroups` / `deployLayoutOf` / `deployFieldOf` +
> `match/views.js` 的 `_bossMateOf` / `bossMateView` / `_normalMateOf` / `normalMateView`）。
> `MatchViewEnemies` 补 `NormalGroups`（单块普通带每人一组、左右两半按座位两两配对）、`DeployLayoutOf`（第 2… 块 boss
> 场地换成这位棋手自己的矩形）、`DeployFieldOf`（首领半场 / 普通带半场 / 普通带），`NormalSideOf` 增加
> `MatchPlayerState` 重载；`MatchViewPrep` 补四个配对方法：首领回合把搭档的棋盘按开战落位摆到另一半（含第 2… 块
> 场地），普通回合把配对队友的棋子摆到它那一半（右半镜像、RIGHT ↔ LEFT）；`fields` 已开打 / 单人组 / 非两半图时 null。
> 对拍：`tools/dump-matchviewprep.mjs` 扩到 44 项（9 组配对：首领两侧 / 已开打 / 单人 / 阵亡 / 普通两半两种 /
> 单块普通带 / 首领回合误走普通）+ `MatchViewPrepParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 562 批（**侦察的整块场地视图**：`match/views.js` 的 `prepFieldMeta`）。
> 在 `Sim/Match/MatchViewPrep.cs` 上补齐 `PrepFieldMeta`：`_prepBoardUnits` 之后按这张图自己的整备区（
> `benchOf(部署场, boss 区, 座位)`）+ `benchTileOf` 摆手牌（行 7）与临时区（行 5），`benchUnit` 逐条出 UnitInfo
> （`area` = hand / temp、补位换本体、名字 / 骨架 / 头像 / maxHp 取 `body`，`tier` / `golden` 取 `rec`，装备 / 自选 /
> 皮肤 / 潜能练度照常）；`effects` 用玩家自己的 `effectsView()`，`nextEnemies` 走宿主的 `NextEnemiesFor`；
> 首领回合把棋子摆到这位棋手那半场（第 2… 块场地给 `area` / `seat`、`side` = 'L'、矩形换成这块场地），搭档从
> `bossMateView` 接在 `units` 后面并带 `mate: { playerId, side }`；`fields` 已经开打时只给普通视图。
> 新增 `IMatchViewFieldMetaHost`（在配对宿主上补 `StageId` / 布阵场 / 布局 / boss 区与矩形 / 半场 / 下一波）。
> 对拍：`tools/dump-matchviewprep.mjs` 扩到 49 项（5 组：单块地图的手牌与临时区 / 左右两半的另一位 /
> 首领两侧 / 第 2 块 boss 场地 / 已开打）+ `MatchViewPrepParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 563 批（**联防的剩余计数**：`match/unitePhase.js` 的 `_uniteLeft` / `_unitePlanFor` / `_uniteFieldFor`）。
> `Sim/Match/MatchUnite.cs` 新增 `MatchUniteLeft`：先按「它当漏怪者的那一份计划」（变体里按 `unitePlans`）找计划与对应场地
> （同下标，找不到退回第一块 `kind === 'unite'` 的场地）；已结束的客户端结果 ⇒ `uniteSurvivors`（存活 + 没再入场 + 没入场）；
> `synthetic` ⇒ 只数自己上报的漏怪；否则数「这波送进去的」`sent`，活着的数量取 `progress.left` / 服务端时间线第 5 项 /
> 服务端战斗的 `uniteLeft(battle)`，夹到计费边界（`uniteBillBounds`，宿主缓存），最后加 `notReentered`。
> 新增 `IMatchUniteLeftHost` / `IMatchUniteLeftField`（`_pendingLpView` 的联防钩子可以改接这里）。
> 对拍：`tools/dump-matchuniteleft.mjs`（15 项：相位 / 无计划 / 非漏怪者 / 结果 / 合成结果 / 进度 left / 时间线 /
> 服务端战斗两种 / 变体）+ `MatchUniteLeftParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 564 批（**对局规则 getter**：`match/infra.js` 的 `soloUntimed` / `hasReadyableHuman` / `prepUntimed` /
> `prepFallbackGuard` / `humans` / `alivePlayers` / `nextUid` / `scaled` / `bondInPool` / `bondLive` /
> `teamMedicGranted` + `match/prep.js` 的 `prepDeadlineSeconds`）。
> 新建 `Sim/Match/MatchInfraRules.cs`：`scaled` 用 JS 的 `Math.round`（半格向上，不是 C# 的银行家舍入）；
> `bondLive` = 不在模式静态禁用表 + 卡池里还有棋子；`teamMedicGranted` 按 `band.effectRef ?? bandId` 认
> `band_amedic`；`prepDeadlineSeconds` 单人 ⇒ null、声明了 `prepTime` ⇒ 它、1 真人 + N AI 的同盟房 ⇒ 官方
> `infoCheck` 兜底、其余 ⇒ null。`IMatchGameData` 增加带默认实现的 `PrepTime` / `Timer`（`MatchGameData` 已实现）。
> 对拍：`tools/dump-matchinfrarules.mjs`（28 项：4 组 × 旗标 / 名单 / 医疗 / uid / 缩放 / 盟约 / 时限，gd 用真实
> `MatchGameData`）+ `MatchInfraRulesParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 565 批（**机变草稿的助手**：`match/spDraft.js` 的 `spTurn` / `spCardAvailable` / `pickCard` / `_applyCard` /
> `addBounty`）。
> 新建 `Sim/Match/MatchSpDraft.cs`：`MatchSpState`（order / idx / cards / picks / taken / untimed / turnDeadline）、
> `SpTurn`、`SpCardAvailable`（`sp` 为 null 时也算「没人拿」，与原实现的可选链一致）、`PickCard`（相位 / 存活 /
> 已挑 / 轮次 / 下标 / 售罄六道门禁，错误码照原样）、`ApplyCard`（记 picks / taken → 应用卡并隔离异常 → 私有帧 /
> 公开帧 / AI 表情 → 下一位）、`AddBounty`（敌人不存在 ⇒ null；多回合悬赏按 `choices.js` 的回合数；coin 截断、
> payout 只认 `perfect`、count 夹到 1…20、id 用 `bounty:<uid>`）；新增 `IMatchSpDraftHost`。
> 对拍：`tools/dump-matchspdraft.mjs`（32 项：10 组草稿门禁与两张卡状态 / 5 张悬赏卡）+ `MatchSpDraftParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 566 批（**机变草稿的两处抽取**：`match/spDraft.js` 的 `rollItemId` / `rollPool`）。
> 在 `Sim/Match/MatchSpDraft.cs` 上补齐：`RollItemId`（`choices.json` 的装备池：`weighted` 先按
> `gd.item && itemPool.canGain` 过滤、`also` 补 1 权；`items` 过滤存在性；`tiers` 摊平；否则按 `maxTier`
> （`'shopLevel'` 夹到 1…6）；非池路径按 `tier` 或 `minTier…maxTier` 取阶，`exclude` 抽样前剔除）、`RollPool`
> （装备池转 `RollItemId`；棋子池 `weighted` / `items` 只留还有空余副本的；否则共享池按副本加权抽并以
> `tier` / `minTier` / `maxTier` / `bond` 过滤，`golden: true` 换精锐 id）；新增 `IMatchSpRollHost` /
> `IMatchChessDrawPool` 与 `RollItemOptions` / `RollPoolOptions`。
> 对拍：`tools/dump-matchspdraft.mjs` 扩到 56 项（14 组装备抽取 + 10 组池抽取，gd / 池 / rng 全用真实实现）；
> `PARITY OK` + 五门槛全绿。
> + 第 567 批（**策略起草助手**：`match/phases.js` 的 `humansFirst` / `draftTurn` / `bandTurnMs` / `bandTaken` /
> `defaultBand` / `timeoutBand` / `bandFocus` / `pickBand` / `skipBand` / `_applyBand`）。
> 新建 `Sim/Match/MatchBandDraft.cs`：`MatchBandDraftState`（order / idx / picks / skipsLeft / focus / untimed）、
> `HumansFirst`（「AI 队友最后选择」的稳定分组）、`BandTurnMs`（`scaled(BAND_TURN_SECONDS×1000)`）、`BandTaken`、
> `DefaultBand`（官方默认策略 → 按 sortId 第一条没人拿的）、`TimeoutBand`（高亮策略合法且没人拿时用它）、
> `BandFocus` / `PickBand` / `SkipBand`（门禁与「挪到队尾」的 aiPicksLast 变体）、`ApplyBand`（不合法换默认；
> `dedupe` 时避开队友已选）；`IMatchGameData` 补 `BandDraft` / `BandAllowed` / `BandIds` / `StartLp` 默认实现。
> 对拍：`tools/dump-matchbanddraft.mjs`（14 组：分组 / 轮次 / 缩放 / 已选与默认 / 高亮超时 / 挑牌门禁 / 队友已选 /
> 跳过四处 / dedupe / 相位门禁，gd 用真实 `MatchGameData`）+ `MatchBandDraftParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 568 批（**个人选择（教鞭 / 重构决策）**：`match/spDraft.js` 的 `offerBountyChoice` / `offerReconDecision` /
> `applyReconDecision` / `pickPersonalChoice` / `autoPickPersonalChoice`）。
> 在 `Sim/Match/MatchSpDraft.cs` 上补齐：教鞭（PREP / 存活 / 未准备 / 无待选 / 有候选五道门禁，`rngMeta.shuffle` 取
> 前三张，`<battlePrefix>.choice.<uid>`）、重构决策（只留带 id 的候选、`kind: 'recon'`）、落地（`choice:<id>` 的处理器
> 再广播 `onChoicePick`）、确认（id / 回合 / 下标三道门禁，悬赏走 `AddBounty`、重构走落地）、替选（`'bot'` 走
> `botPickCard` 评分，其余按 `rngMeta.pick`；没有待选不消耗随机数）；`IMatchSpDraftHost` 补 `BattlePrefix` / `Round` /
> `RngMeta` / `BotPickCard` / `ReconRunKey` / `ReconDispatch`。
> 对拍：`tools/dump-matchspdraft.mjs` 扩到 71 项（15 组个人选择：两种开选 / 各道门禁 / 确认 / 替选）+ 
> `MatchSpDraftParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 569 批（**常规战斗的选项装配**：`match/combat.js` 的 `_sanitizeSpawns` / `_normalFieldId` / `dualColOffset` /
> `_normalOpts` / `_normalGroupOpts` / `_normalPairOpts`）。
> 新建 `Sim/Match/MatchCombat.cs`：出怪清洗（坏条目 / 非敌人键丢掉，`mods` 浅拷，`bounty.coins` 写入
> `mods.bountyCoins`）、场地 id（`n:<id>` / `n:<L>+<R>`）、镜像右半场的列平移（`boardRectOf(normalL).cols − 1`）、
> 单人场地（悬赏重排 → 开发者追加 → 重构试炼首领 → 地图自绘路线 → `onBattleStart` → Battle 选项）、
> 双人场地（每个半场各一份自绘路线 / 悬赏，共用一份 spawns，`side` + `colOffset` 逐 input）。
> `newBattle`（BattleClass / DeadBattle）、COMBAT 阶段调度（`startCombat` / `_startCombatClient` / `_finishCombat` /
> `_afterCombat`）与 `previewPlayer`（宿主委托）留给下一批。新增 `IMatchCombatHost` / `MatchFieldSlot` /
> `NormalOptsOptions`；`IMatchGameData` 补 `Dp` 默认实现。
> 对拍：`tools/dump-matchcombat.mjs`（30 项：3 个列平移 / 3 个场地 id / 2×2 组出怪清洗 / 6 组单人场地 / 4 组双人场地，
> 含 map 自绘路线与悬赏、钩子改写 input 与就地追加出怪）+ `MatchCombatParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 570 批（**战斗收尾**：`match/combat.js` 的 `_collectSimErrors` / `combatDone` / `_finishCombat` / `_afterCombat`）。
> 在 `Sim/Match/MatchCombat.cs` 上补齐：战报错误聚合（`simErrors` 加总，`battle.errors` 按 `label|who|message`
> 去重、上限 500、逐次 battles / count）、`lastResults` 逐玩家落账（缺省条目；层数预写 `pendingLayerGains`；
> 战斗标记整体替换且两边都空时不置脏）、清 `live` / `deadline`、广播公开帧、`COMBAT_END`（× timerScale）后
> 走联防或结算（`planUnite` → `startUnite` / `settle`）。新增 `IMatchCombatFinishHost` / `MatchCombatField` /
> `MatchSimErrorState` / `IMatchCombatBattleLike`（`Battle` 显式实现 `Errors`）。
> 对拍：`tools/dump-matchcombat.mjs` 扩到 38 项（8 组：阶段不符 / 只聚合错误 / 层数与标记 / COMBAT_END 不执行与执行 /
> 单人结算 / 有漏怪走联防 / 无漏怪结算 / 旧标记清空 / 缺 perPlayer 兜底）+ `MatchCombatParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 571 批（**客户端战斗的场地记录 / 时钟 / 授权 / 开战消息**：`match/clientCombat.js` 的 `_ccField` /
> `_fieldElapsed` / `_authorityFor` / `_startMsg`，以及 `reports.js` 的 `_fieldByBattle`）。
> 新建 `Sim/Match/MatchClientCombat.cs`：场地记录（`<prefix>.<round>.<seq>[.<tail>]` ≤ 64、`fieldId` 非法字符换 `-`；
> spec 由 `Spec.BuildBattleSpec` 装配 `battleId` / `fieldId` / `kind` / `content` / boss / 工坊 kit / mods /
> `morphPairing`（房间规则优先）/ `cs` / `vs`；`progress.total` 只算非 boss / 非 part / `countInTotal !== false` 的
> `max(1, floor(count||1))`；`resolved` 从 null 起）、场地时钟（结束取 `result.time`，否则 startAt→now，夹
> `endGt` / `timeLimit` / `HARD_CAP_SECONDS`）、授权人（层特质强制服务端；排除 / demoted / 掉线 / 机器人，取最低座位）、
> `b.start` 载荷（观众 spec、authoritative、`elapsed` 毫秒三位）、按 battleId 找场地。新增 `IMatchClientCombatHost`。
> 对拍：`tools/dump-matchclientcombat.mjs`（33 项：5 组场地记录 / 5 组 battleId 查找 / 6 组时钟 / 6 组授权 /
> 6 组开战消息）+ `MatchClientCombatParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 572 批（**休整期的决定与收尾**：`match/prep.js` 的 `prepDeadlineSeconds` / `onReadyChanged` / `maybeEndPrep` /
> `prepDeadline` / `endPrep`）。
> 新建 `Sim/Match/MatchPrep.cs`：休整时限的唯一判定（单人 / 无人能按 Ready ⇒ null；回合声明 `prepTime` 用它；
> 没声明的「1 真人 + N AI」兜底房间用 `timers.infoCheck`）、就绪变化 → 全员就绪排队一次结束（deadline 留到阶段真的结束，
> 期间取消就绪作废）、时限到达（未就绪者替选个人选择 → 结算临时区 → 置就绪）、阶段收尾（取消彩排 → 清 deadline →
> `onPrepEnd` → `PlayerState.endPrep` → 按回合分派最终攻势 / 隐秘核心 / 战斗，并先记 `hiddenLayerSum`）。
> 新增 `IMatchPrepHost`；`enterPrep` / `scheduleBotPrep`（机器人分片）留给调度那一批。
> 对拍：`tools/dump-matchprep.mjs`（20 项：5 组时限 / 7 组就绪排队 / 3 组时限到达 / 5 组阶段分派）+ `MatchPrepParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 573 批（**进入休整期**：`match/prep.js` 的 `enterPrep`）。
> 在 `MatchPrep.cs` 上补齐：清 `sp`、逐座位复位就绪并补做上一期欠着的合成 / 重算、`onPrepStart` 前后各一次重算、
> 挂上本期时限（到点走 `prepDeadline`）、给机器人座位排分片整备（`scheduleBotPrep` 由宿主委托，调度那一批接上）、
> 广播 + 看能否直接结束。`IMatchPrepHost` 补 `Phase` 写口 / `Sp` / `CheckItemMerges` / `Recompute` / `ScheduleBotPrep`。
> 对拍：`tools/dump-matchprep.mjs` 扩到 22 项（2 组进入休整期：混合真人 / 机器人座位、空列表）+ `MatchPrepParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 574 批（**公开视图整帧**：`match/views.js` 的 `publicView()`）。
> 新建 `Sim/Match/MatchPublicView.cs`：`m.public` 整帧（阶段 / 时限 / 模式与地图 / 全量模拟的 lastRound 999 /
> rerollVote / factions / 本局禁用盟约（抽出的 ∪ 静态禁用，去重排序）与摘除 / 禁选干员 / 首领与回合 /
> `bossWaves` 优先于 `bossPairs` / `spRound` / combatMode / paused / players 行 / fields 进度），
> 外加可选的 offers / teamLp / overtimeAt / 首领血池 / 策略起草 / 重构模拟（bossKey·choices·summary 与 continued）/
> 机变草稿（卡片 soldOut）/ 联防 / 联防结算 / 测试房间日志（最后 12 条、`auditClock`）。
> 行视图复用 `PublicPlayerView` 再补重构队伍与皮肤；`IMatchGameData` 补 `LastRound` / `SpRounds` / `LpCapPerRound`。
> 对拍：`tools/dump-matchpublicview.mjs`（15 组：基础 / 信息确认 / 客户端战斗 / 服务端战斗 / 时间线 / 联防 / 结算 /
> 策略起草 / 机变 / 最终攻势 / 开发者 / boss 配对 / 重构 / 重构摘要 / 测试房间）+ `MatchPublicViewParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 575 批（**联防的场地 id 与阶段 1→2 规划**：`match/unitePhase.js` 的 `_uniteFieldId` / `_unitePlanFor` /
> `_uniteFieldFor` / `_relayHeld` / `_afterUniteRound` / `_relayAtomic` / `_finishRelayRound`）。
> 新建 `Sim/Match/MatchUnitePhase.cs`：`u` / `r` 与队号后缀、100 席变体按队取计划 / 场地、接手队还能挡几只
> （standing + 棋盘单位）、阶段 1 结束后的分派（`uniteRound !== 1` 结算、每回合只规划一次、无可接手 ⇒ 结算、
> `planRelayBySquad` 无接手队 ⇒ 结算、`relayBattlefield === false` ⇒ 原子接手、否则开第二块场地）、
> 原子接手把挡不住的敌人并回原主人、接手轮与阶段 1 合并后结算。新增 `IMatchUnitePhaseHost`。
> 对拍：`tools/dump-matchuniteplan.mjs`（27 项：6 组场地 id / 4 组计划查找 / 3 组场地查找 / 4 组接手容量 /
> 6 组阶段规划 / 3 组原子接手）+ `MatchUnitePlanParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 576 批（**联防战场的 Battle 选项**：`match/unitePhase.js` 的 `_uniteOpts`）。
> `MatchUnitePhase` 补 `IMatchUniteOptsHost` 与 `UniteOpts(plan, limit, fieldId)`：种子按场地 id 派生（单场地
> `u:<round>` 与旧版逐字节相同，多队才加 `:<fieldId>` 分流）、整张图的联防矩形、`uniteBattleOpts` 的出怪与
> 帮手输入、（`_sanitizeSpawns` 之后的）出怪表、`layerGainsEnabled:false` 再叠 `gd.dp` 的旗标、本回合波次的
> 数值覆盖、（配了才写的）限伤上限。`startUnite` / `_startUnite*Client` / 实时播报仍属运行时管线。
> 对拍：`tools/dump-matchuniteopts.mjs`（5 组：单场地 / 双场地队号 `u2` / 接手轮 `r` / 空计划 / 空覆盖）+
> `MatchUniteOptsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 577 批（**客户端战斗的开场分派与计时器**：`match/clientCombat.js` 的 `_launch` / `_assignClient` /
> `_armDeadline` / `_armRelease` / `_clearFieldTimers` / `_fieldDone` / `_maybeFieldsDone`）。
> `MatchClientCombat` 补 `IMatchClientCombatSchedHost`（排期器 `later` / `cancel`、暂停与瞬时调度、服务端接管与
> 阶段收尾）：每块场地按连着的真人定授权（没有就交服务端 `no-human`）、Boss / 隐秘核心场地不排结果截止、
> 客户端场地的截止 = 时限（场地时钟）+ `MatchFields.RESULT_GRACE_MS`（15 s，到点 `timeout` 接管）、服务端场地在
> 战斗自然结束时释放、场地完成时补合成战果并按 COMBAT / UNITE / 最终攻势 / 隐秘核心分派收尾。
> 对拍：`tools/dump-matchccsched.mjs`（19 项：开场分派 / 暂停 / 释放 / 完成 / 7 组阶段分派）+
> `MatchClientCombatSchedParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 578 批（**b.progress 的钳制与 Boss 战果下限**：`match/reports.js` 的 `_onProgress` / `_bossResultDamage`）。
> 新建 `Sim/Match/MatchReports.cs` + `IMatchReportsHost`：只认当前客户端场地的授权人（过期 / 已结束 / 复算中 /
> 非 client / 非授权人一律不动）；gt 夹到 `HARD_CAP_SECONDS`、total 夹到 `max(旧值, (spawns+1)·400)`、killed 夹到
> 更新后的 total、resolved 只在真整数时采纳并夹到 0…1e5；Boss / 隐秘核心场地转血池记账（`_creditBoss` /
> `_creditLp` / `_noteLeaksBy` / `_checkFinalEnd` / `_broadcastPool` / `_bossPublic`），联防场地记 `left`，其余刷新
> `lastProgressAt` 并广播；Boss 战果的 bossDamage 取服务端已记账与客户端上报的较大值。
> 对拍：`tools/dump-matchreports.mjs`（18 项：15 组进度分流 / 3 组战果下限）+ `MatchReportsParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 579 批（**b.result 的校验与可信度分派**：`match/reports.js` 的 `_onResult`）。
> `MatchReports` 补 `IMatchReportsResultHost` / `IMatchBossPoolLike` 与 `OnResult`：只认当前客户端场地的授权人
> （已结束 / 已挂起 / 复算中 / 非 client / 非授权人一律不动）；房间装了玩法插件时战果必须报对内容集（`msg.cs`
> 不符按不合规处理）；不合规的非 Boss 场地交服务端复算、Boss 场地交棒（最终攻势收尾时改走合成战果 + `_checkFinalEnd`）；
> Boss 战果按 `bossDamage` 累计记账、清池时的浮点灰尘直接扣掉、池未空时的 `cleared` 按 `reported − acked ≥ hp − 1`
> 挂起（`heldResult`）否则交棒，通过后把每人的 `bossDamage` 抬到服务端已记账的下限；其余场地交给 `_verifyResult`。
> 对拍：`tools/dump-matchreportsresult.mjs`（18 项：6 组守卫 / 3 组内容集 / 3 组不合规 / 1 组合规 / 5 组 Boss 血池）+
> `MatchReportsResultParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 580 批（**客户端战斗的停机 / 进度刷新 / 授权人掉线**：`match/clientCombat.js` 的 `_stopClientCombat` /
> `_armProgressTicker` / `_authorityLost`）。
> `MatchClientCombat` 补 `IMatchClientCombatStopHost` 与 `IMatchClientCombatLostHost`：停掉进度计时 / Boss 时钟 /
> 延迟的 Boss 公共帧（先把合并的队伍 LP 写回再广播）/ 暂停 / 血池计时与 pacer，并逐场地清掉五个排期把手与复算作业；
> 服务端场地沿时间线推进时按约 1 秒刷 `m.public`（瞬时调度 / 已挂上时不动）；授权人掉线时普通与联防场地交服务端接管、
> Boss / 隐秘核心场地交搭档或服务端。
> 对拍：`tools/dump-matchccstop.mjs`（9 项：停机两态 / 进度刷新四态 / 掉线分派）+ `MatchClientCombatStopParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 581 批（**首领战的记账核心**：`match/bossRounds.js` 的血池上限 / 预算 / 累计记账 / 队伍 LP / 加时 / LP 份额）。
> 新建 `Sim/Match/MatchBossRounds.cs` + `IMatchBossRoundsHost`：面板数值覆盖与共享血池上限（重构首领取包记录的
> `stats.maxHp` × 份额 × 调参，其余走官方 `bossPoolHp`）、`enemyOverrides` 合并、场地时钟上的可信度预算
> （5 游戏秒清整池；10 + 1/游戏秒的 LP）、`_creditBoss` 的逐人分摊与超预算挂账、`_creditLp` 的累计 / 增量两种口径、
> `leaksBy` 的最大值与战果对账、`_teamLpLoss` / `_bossPublic`（1 Hz 节流）/ `_applyOvertime`、`_syncTeamLp`
> 的最大余数分摊；`IMatchGameData` 补 `BossOvertimeDue` 默认口。
> 对拍：`tools/dump-matchbossrounds.mjs`（36 项：血池 5 / 覆盖 3 / 预算 3 / 记账 7 / LP 4 / 分摊对账 2+7 / 漏怪 2 /
> 扣 LP 2 / 刷新 2 / 加时 1 / 份额 4）+ `MatchBossRoundsParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 582 批（**无头作业与时间线**：`match/fields.js` 的 `DeadBattle` / `timelineSample` / `timelineAt` /
> `HeadlessJob` / `runHeadless`）。
> 新建 `Sim/Match/MatchFieldRun.cs` + `IMatchSimBattle` 读面（`Battle` 在 `Battle.MatchSim.cs` 里显式实现）：
> `DeadBattle` 替身（合成战果 / 空快照 / 空事件）、时间线采样（`resolved` 只在有限数时采纳、联防补第 5 项
> `uniteLeft`）与二分查找、`HeadlessJob` 的分片运行（每 16 步检查墙钟预算 / 重放切片，每 `1/TICK` 步补一个样本，
> 抛错先强停再换替身，总步数夹在 `HARD_CAP_SECONDS`）与 `runHeadless`。
> 对拍：`tools/dump-matchfieldrun.mjs`（15 项：替身 2 / 采样 3 / 查找 4 / 作业 6）+ `MatchFieldRunParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 583 批（**实时节拍**：`match/fields.js` 的 `FieldRunner` / `HeadlessPacer`）。
> 新建 `Sim/Match/MatchFieldRunner.cs` + `IMatchFieldRunnerHost`：`FieldRunner` 把活着的场地同拍推进（累积真实时间 ×
> 倍速 → `floor(acc/TICK)` 步，单拍夹在 `maxTicksPerInterval`、暂停停钟、每 `SNAP_EVERY` 步发 `b.ev`/`b.snap`、
> 单场地抛错只强停该场地并换 DeadBattle、硬上限强停、`onTick`/`onDone`）；`HeadlessPacer` 的 `Add` / `SkipTo`
> （静默快进与按拍预算铺开）/ `Remove` / `Stop`。`IMatchSimBattle` 补 `TickCount`（快进目标是拍数）。
> 对拍：`tools/dump-matchfieldrunner.mjs`（11 项：瞬时 / 节拍暂停 / 崩溃 / 广播 / 全死 + 节拍器 6 组）+
> `MatchFieldRunnerParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 584 批（**开战（服务端跑）**：`match/combat.js` 的 `newBattle` / `_normalBattle` / `startCombat` /
> `combatDone`）。
> `MatchCombat` 补 `IMatchCombatStartHost` 与 `NewBattle`（`battleOptsFromMatch` + 房间规则的 `morphBattleOpt`，
> 预览补 `logger:{}`/`quiet:true`，构造抛错记 `battle <fieldId> construct` 并换 `DeadBattle`）、`NormalBattle`、
> `StartCombat`（按 `normalGroups` 每组一块普通场地、各自选项造战斗、时限挂场地时钟、默认观战 + 广播后交给
> `FieldRunner`）与 `CombatDone` 的 runner 战果读面。客户端开战（`_startCombatClient`）留给下一批。
> 对拍：`tools/dump-matchcombatstart.mjs`（5 项：选项合并 2 / 构造失败 2 / 开战 1）+ `MatchCombatStartParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 585 批（**复算战场 / 开战消息 / 服务端接管**：`match/clientCombat.js` 的 `_specBattle` / `_sendStart` /
> `_runOnServer`）。
> `MatchClientCombat` 补 `IMatchClientCombatRunHost`：`SpecBattle`（`specBattleOpts` + `createBattleFromSpec`，
> 构造抛错记 `battle <fieldId> construct` 并换 `DeadBattle`）、`SendStart`（机器人 / 已退 / 掉线不发给，观战座也算）、
> `RunOnServer`（夺权记账与 `b.end`、普通 / 联防场地用 `HeadlessJob` 一口气或墙钟分片跑完并在自然结束时 `_armRelease`、
> Boss / 隐秘核心转 `_bossServerRun`、开进度刷新）。
> 对拍：`tools/dump-matchccrun.mjs`（5 项：复算失败 / 开战消息 / 一口气 / Boss / 分片）+ `MatchClientCombatRunParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 586 批（**客户端开战**：`match/combat.js` 的 `_startCombatClient`）。
> `MatchCombat` 补 `IMatchCombatClientStartHost` 与 `StartCombatClient`：每组成一块客户端场地（`_ccField` 的 JSON
> spec）、时限挂场地时钟、`_launch` 分派授权、参战真人各自看自己的场地、阵亡 / 观战座按 `_watchTargetField`
> 跟一块可看的场地（没有就跟第一块）；`StartCombat` 的场地 / runner 改名为 `RuntimeFields` / `RuntimeRunner`
> （避开与客户端场地同名的接口冲突），`IMatchClientCombatSchedHost.Phase` 补写口。
> 对拍：`tools/dump-matchcombatclient.mjs`（4 项：两位真人 + 观战 / 跟随指定玩家 / 全机器人 / 瞬时）+ 
> `MatchCombatClientParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 587 批（**Boss 场地的服务端跑与接管**：`match/bossRounds.js` 的 `_bossServerRun` / `_bossHandover`）。
> `MatchBossRounds` 补 `IMatchBossRunHost` 与 `BossServerRun`（用 `CreditPool` 只记客户端没报过的部分、接引擎的
> `enemyLeak` / `lpLoss` 钩子、交给 `HeadlessPacer` 实时推进、结束把战果写成 `server` 来源并 `_fieldDone`；
> 接管场地按 `CATCHUP_TICKS_PER_INTERVAL`（虚拟时间一次跑完）铺快进）与 `BossHandover`（`demote` 记账、
> 有搭档就换授权并补发 `b.end` / `b.start`，没有就交服务端；挂起的 `cleared` 战果在手时不动）。
> 对拍：`tools/dump-matchbosshandover.mjs`（7 项：服务端跑 3 / 接管 3 / 守卫）+ `MatchBossHandoverParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 588 批（**Boss 时钟与收尾**：`match/bossRounds.js` 的 `_bossClockTick` / `_checkFinalEnd` / `_endFinal` /
> `_broadcastPool`）。`MatchBossRounds` 补 `IMatchBossFinalEndHost` 与四个方法：250 ms 一拍补记被预算压住的报告、
> 12 秒无进度交棒、检查「池空 → 胜利 / 队伍 LP 归零 → 失败」、收尾时按服务端跑的当场取战果 / 挂起的 `cleared`
> 直接用 / 客户端等 6 秒宽限换替身战果，以及 ≤ 4 Hz 的 `b.pool`（`acked` 取服务端跑的 `max(bossAcked, credit.cum)`、
> 去重键用 JS 序列化字节）。`FinalEnding` 接口补写口，`MatchFields` 补 `BOSS_SILENCE_MS`。
> 对拍：`tools/dump-matchbossend.mjs`（15 项：时钟 5 / 收尾判定 4 / 收尾 2 / 广播 4）+ `MatchBossEndParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 589 批（**首领回合开场与主时钟**：`match/bossRounds.js` 的 `_openTeamLp` / `_settleBossBounties` / `_bossTick`）。
> `MatchBossRounds` 补 `IMatchBossTickHost` / `IMatchBossTickRunner`（`MatchFieldRunner` 实现后者）与
> `OpenTeamLp`（合并开场 LP 并写回 `lpAtFinal`）、`SettleBossBounties`（击杀金币 + 完美赏金进待用资金、
> 赏金卡耗一次并清掉用尽的）、`BossTick`（加时抽血、LP 见底 `forceAll`、`b.pool` + 1 Hz 公开态、
> 每 30 拍落盘）；`BroadcastPool` 改吃更窄的 `IMatchPoolBroadcastHost`（`_bossTick` 也用它）。
> 对拍：`tools/dump-matchbosstick.mjs`（10 项：开场 1 / 赏金 4 / 主时钟 5）+ `MatchBossTickParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 590 批（**首领战收尾与开发者下一回合**：`match/bossRounds.js` 的 `_finishFinal` / `_finalDone` /
> `devNextRoundAfterBoss`）。`MatchBossRounds` 补 `IMatchBossFinishHost` 与 `FinishFinal`（胜负先看服务端登记的
> `_finalEnding`；逐场地收战果、错误槽、伤害 / 击杀与 creditedKills、完美判定（真战果 + 无计数漏怪 + 漏怪对账）、
> 赏金、`onBattleResult` 派发；清 deadline / overtimeAt / runner，再按正式流程进隐秘核心或 finish，或开发者模式
> 无限回合）、`FinalDone`（`runner.onDone`）与 `DevNextRoundAfterBoss`（清首领态后开下一回合）。
> `BossPool` 接口补写口。
> 对拍：`tools/dump-matchbossfinish.mjs`（8 项：胜利 / 开发 / 隐秘核心 2 / 阶段守卫 / 替身与漏怪 / 下一回合）+
> `MatchBossFinishParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 591 批（**首领战开场**：`match/bossRounds.js` 的 `startFinalAssault`）。新增 `MatchBossStart.cs` 与
> `IMatchBossStartHost`：合并队伍 LP、按座位配对（沿用 `bossPairs`）、共享血池 + `BOSS_HIT` 播报、重构组的
> 跨战斗通道池（AMa / 岁 / 洛伦茨，池类型抽成 `IMatchBossPool`，`ChannelBossPool` 与 `SharedBossPool` 同接口）、
> 逐块场地的波次（可复用）/ 首领镜像 / 悬赏 / `onBattleStart` / 区域矩形与场帧选项、倒计时与加时起点，
> 再走客户端开战（`StartFinalClient` 宿主口）或服务端 `FieldRunner`。`IMatchGameData` 补
> `CombatTimeScale` / `BossLevelTime` / `BossOvertimeAfterReal`。
> 对拍：`tools/dump-matchbossstart.mjs`（6 项：双人 / 单人 / 四人 / 隐秘核心 / 全员出局 / 瞬时调度）+
> `MatchBossStartParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 592 批（**首领战的客户端开场**：`match/bossRounds.js` 的 `_startFinalClient`）。`MatchBossStart` 补
> `StartFinalClient`：逐块场地 `_ccField` 成带自己池数字的复算 spec；没人能当授权人就让服务端跑全部场地
> （`CreditPool` + `FieldRunner`，不推流），否则 `_launch` 分派授权、`_watchBossFields` 看场、广播一次
> `b.pool` 并起 250 ms 的 Boss 时钟。宿主补 `ClearWatchers` / `BossStartAt` 写口、`MakeRunner(emit)`、
> `CcField` / `Launch` / `WatchBossFields`。
> 对拍：`tools/dump-matchbossstart.mjs` 扩到客户端开场（`_ccField` / `_launch` / `_watch` / 广播 / 时钟）+
> `MatchBossStartParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 593 批（**联防的实时播报**：`match/unitePhase.js` 的 `_uniteTick` / `_uniteTickMany`）。`MatchUnitePhase`
> 补 `IMatchUniteTickHost` / `IMatchUniteTickRunner`（`MatchFieldRunner` 实现）：服务端跑的联防每 30 拍读一次
> `uniteLeft`，序列化字节变了才 `markPublic`；100 席变体把每块场地的剩余数按玩家合并成全房间计数。
> 对拍：`tools/dump-matchunittick.mjs`（5 项：单场地 / 守卫 / 变体 / 变体守卫 / 计数变化）+
> `MatchUniteTickParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 594 批（**联防开场（单人计划）**：`match/unitePhase.js` 的 `startUnite`）。`MatchUnitePhase` 补
> `IMatchUniteStartHost` 与 `StartUnite`：`UNITE` 阶段、`unitePlan`、`_uniteOpts` 的 `u` 场地与 Battle、
> 截止时间、看场 / 公开帧、`msg` 播报（`{msgid, params}` 消息体）、AI 帮手表情、`FieldRunner` 的
> `_uniteTick` 与结束回调（错误槽 → `COMBAT_END` 后 `settle`）；`clientCombat` 交给 `_startUniteClient`。
> 对拍：`tools/dump-matchunitestart.mjs`（3 项：两名帮手 / 单人 / 客户端分支）+
> `MatchUniteStartParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 595 批（**联防的客户端开场与收尾**：`match/unitePhase.js` 的 `_startUniteClient` /
> `_finishUniteClient` / `_settledUniteResult`）。一块 `u` 复算 spec，所有观战者看同一块场地（帮手看自己、
> 其余 `watch: true`）；收尾取 `_settledUniteResult`（服务端 / 替身原样；客户端战果没有存活漏怪而最后一份
> `left` 还有剩余时，按同一份 spec 在服务端复算并以复算为准）、停客户端战斗、`COMBAT_END` 后结算。
> 对拍：`tools/dump-matchunitestart.mjs` 扩到客户端开场 / 收尾 / 早退分支（5 项）+ `MatchUniteStartParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 596 批（**100 席变体**：`match/unitePhase.js` 的 `_startUniteVariant` / `_startUniteVariantClient` /
> `_finishUniteVariantClient` / `_laterUniteRoundEnd` / `_enterRelayBattlefield`）。`MatchUnitePhase` 补
> `IMatchUniteVariantHost`：每队一块场地（阶段 1 `u<squad>` / 阶段 2 `r<squad>`）齐步推进、房间级并集计划、
> 出错 / 结束合并结果后经 `COMBAT_END` 规划阶段 2 或结算；接手轮按 `relayPlanFor` 开第二块场地（`later(0)`
> 延迟、token 防重入）。把规划 / 结算的宿主抽成 `IMatchUniteRoundHost`，变体与单计划共用。
> 对拍：`tools/dump-matchunitevariant.mjs`（5 项：服务端 / 客户端 / 客户端收尾 / 空计划 / 无接手队）+
> `MatchUniteVariantParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 597 批（**预重构阶段**：`match/phases.js` 的 `enterPreRecon` / `reconDeadline` / `maybeEndPreRecon` /
> `enterReconSummary` / `reconContinue` / `maybeFinishReconSummary` / `finishPreRecon` / `fillReconChoices` /
> `reconChoice`）。新增 `MatchPreRecon.cs` 与 `IMatchPreReconHost`：BAND_DRAFT → PRE_RECON 的计时与全员交齐、
> 总览锁定与真人「继续」、协助 / 负载的独立流补选、自主禁用生效后进 BATTLE_CHECK。
> 对拍：`tools/dump-matchprerecon.mjs`（7 项：进场 / 补选 / 超时两态 / 全员交齐 / 总览 / 提交合并）+
> `MatchPreReconParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 598 批（**阶段切换与回合前准备**：`match/phases.js` 的 `skipToBattle` / `enterBattleCheck` /
> `afterBattleCheck` / `devWaveRound` / `grantDirectToHand` / `_planBossWaves`）。新增 `MatchPhaseFlow.cs` 与
> `IMatchPhaseFlowHost`：开发者模式逐座位分配默认策略并确认、BATTLE_CHECK 的官方计时、全量模拟超出试验场
> 绑定范围时沿用最后一个有绑定的回合、试玩直发手牌（走 `poolOf` 取份、塞首个空手牌位、提示条数），以及
> 用 `boss-pairs` 独立种子流配对并排定每块场地的首领波次（重构对局按试炼 spawn 替换首领 id）。
> 对拍：`tools/dump-matchphaseflow.mjs`（5 项：跳过 / 战斗确认 / 全量模拟 / 首领波次 / 直发手牌）+
> `MatchPhaseFlowParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 599 批（**回合开始**：`match/phases.js` 的 `startRound` / `_startRoundAfterOffers`）。新增
> `MatchRoundStart.cs` 与 `IMatchRoundStartHost`：先关掉上一回合还开着的插件窗口、丢弃旧续跑，再开本回合的
> `battleCheck` 窗口挡住回合；放行后清回合状态、按开发者强制 / 模式的 boss·hidden 回合生成首领配对或普通
> 波次、重构试炼追加、逐座位 `startRound`、R1 的助战复核与试玩直发手牌、`onRoundStart` 分派（含已淘汰
> 座位）、重算、2 秒后 `afterRoundStart`、公开快照与观战席侦察。
> 对拍：`tools/dump-matchroundstart.mjs`（7 项：普通 / 窗口挡住 / 首领回合 / 强制首领 / 强制普通 / 重构 /
> R1 全流程）+ `MatchRoundStartParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 600 批（**信息确认与策略起草的编排 + AI 挑策略**：`match/phases.js` 的 `enterInfoCheck` /
> `maybeEndInfo` / `enterBandDraft` / `startDraftTurn` / `scheduleBandBot` / `finishBandDraft`，以及
> `match/bot.js` 的 `botPickBand`）。`MatchBandDraft` 补 `IMatchBandDraftFlowHost`：AI 席位自动确认与
> 提前推进、洗牌 +「AI 最后」分组、单轮倒计时（公开倒计时就是本轮截止）、超时按高亮 / 默认落子、AI
> 席位立刻挑（队友已选重抽 8 次后退到第一条没人拿的）、收尾按座位顺序补默认（去重）后进预重构 / 战斗
> 确认。新增 `MatchBot.cs` + `IMatchBotPickHost`（开局生命加权 · 单人避开「资金暂存」· 停用盟约权重 0 ·
> 队友占住的盟约权重 1/4）；`IMatchGameData` 补 `DefaultBandId` / `BandBondIds`，并修 `BandBondIds(null)`
> 不该抛。
> 对拍：`tools/dump-matchbanddraftflow.mjs`（7 项：确认 / 全员 AI 推进 / 起草开局 / 超时 / AI 席位 /
> 收尾 / 重构收尾）+ `MatchBandDraftFlowParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 601 批（**回合开始之后**：`match/phases.js` 的 `afterRoundStart` / `beforePrepOffers`）。
> `MatchRoundStart` 补两条：机变回合（`gd.spRounds()` 命中）进机变起草，其余回合清 `sp` 并过 `prep`
> 插件窗口后才进休整期。`phases.js` 至此全部移植。
> 对拍：`tools/dump-matchroundstart.mjs` 扩到 10 项（追加机变回合 / prep 无窗口 / prep 窗口挡住）+ 同名
> parity；`PARITY OK` + 五门槛全绿。
> + 第 602 批（**回合结算**：`match/settle.js` 的 `settle` / `_charDamageTickers` / `eliminateBroken` /
> `afterSettle`）。新增 `MatchSettle.cs` 与 `IMatchSettleHost`：联防漏怪者按存活数、其余按自家漏怪（封顶
> `lpCapPerRound`）、战果统计与逐单位合计（MVP 的 `unitStats`）、赏金与完美赏金、IN_BATTLE 层数增益封顶、
> `CHAR_DAMAGE` 播报（场上单位按最高档、召唤物按种类去重）、`onBattleResult` 分派、生命归零淘汰、清场与
> AI 表情、3 秒后没人就终局 / 否则下一回合。`finish()`（RESULT 终局帧）另批。
> 对拍：`tools/dump-matchsettle.mjs`（9 项：普通 / 封顶 / 联防 / 合成联防 / 层数与赏金 / 淘汰 / 终局 /
> 下一回合 / 伤害播报）+ `MatchSettleParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 603 批（**终局**：`match/settle.js` 的 `finish`）。新增 `MatchFinish.cs` 与 `IMatchFinishHost`：
> 测试房延迟落账、停 runner / 客户端战斗 / 三类定时器、组 `m.outcome` 与结算帧（`buildResult` 抛错时给
> 最小帧）、测试标记、整帧公开 + flush、观战席按人重发、结算日志与 `onEnd`。`settle.js` 至此全部移植。
> 对拍：`tools/dump-matchfinish.mjs`（6 项：胜利 / 失败 / 隐秘核心 / 测试 / 测试落账中 / 已结束）+
> `MatchFinishParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 604 批（**bot 的暴露模型**：`match/bot.js` 的 `rangeTiles` / `rangeRec` / `airflowAtkMul` /
> `effDps`（含 `dpsOf` / `dpsVs`））。`MatchBot` 补 `MatchBotModel` / `MatchBotRoute` / `MatchBotArmor`、
> `PLAN_DIRS` / `DEFAULT_MELEE_RANGE` / `LAYOUT_PARAMS`、治疗 / 阻挡 / 对空判定与群攻系数；逐单位 DPS
> 走已移植的 `Damage.Mitigate`。`MatchPlayerState` 补 `LoadoutForHook` 与 `rangeRec` 的每玩家缓存。
> 对拍：`tools/dump-matchbotmodel.mjs`（5 项：范围网格 / 气流系数 / 加权 DPS / DPS 变体 / rangeRec）+
> `MatchBotModelParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 605 批（**bot 的战场路线模型**：`match/bot.js` 的 `fieldModel` / `airflowOf`）。`MatchBot` 补
> `MatchBotModel` / `MatchBotRoute` / `MatchBotArmor`、`HOVER_KEYS` 与 `traceLine`；`IMatchBotFieldHost` 承接
> `m.wave` / `m.stage` / `bossGroupOf` / `normalSideOf` / `deployFieldOf` / `stageRoutesOf` 与按回合缓存：
> 首领场模板映射回自家棋盘（右半场先镜像）、地面路线走地图的 device-aware ground paths、飞行路线走
> checkpoints、近地悬浮按空中单位、护甲份额按血量加权、吹风装置的气流格与朝向。
> 对拍：`tools/dump-matchbotfield.mjs`（6 项：普通 / 缓存 / bossL / bossR / 退回地面路径 / 气流）+
> `MatchBotFieldParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 606 批（**bot 的盟约计划**：`match/bot.js` 的 `ownedBonds` / `bondPoolStats` / `mainCoreBond` /
> `bondPlan`）。`MatchBot` 补 `BotOwned` / `BotPoolStats` / `BotBondPlan` 与 `IMatchBotBondHost`（本局池的
> 存量由宿主给）：按基础干员去重的持有计数、每个盟约可摸到 / 总存量、队友的主核心盟约，以及 focus
> （拥有 ×10 + 可摸到 ≤4 + 层数 ≤6 + 上回合 6 − 队友 6 + 存量 ≤0.9）与 second（阈值够得着）的选择、
> 按回合 / 拥有集缓存。`MatchPlayerState` 补 `BotFocusId` / `BotFocus`。
> 对拍：`tools/dump-matchbotbond.mjs`（3 项：计划 / 缓存 / 无核心）+ `MatchBotBondParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 607 批（**bot 的买分**：`match/bot.js` 的 `keeperBases` / `roles` / `bondValue` / `power` /
> `traitsOf` / `copyCounts` / `context` / `buyScoreOf`）。`MatchBot` 补 `BotTraits` / `BotRoles` /
> `BotBuyContext` 与 `IMatchBotBuyHost`：可合成底、角色普查、盟约增量价值、阶级强度、特质普查、副本
> 计数、上下文（计划 + 战场 + 对数）与买分（合成进度 / 新对子 / 盟约 / 角色需求 / 护甲适配 / 自选加成 /
> 高阶层软让位）。
> 对拍：`tools/dump-matchbotbuyscore.mjs`（1 项：6 个候选的分数）+ `MatchBotBuyScoreParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 608 批（**bot 的机变挑牌**：`match/bot.js` 的 `bountyKillChance` / `bountyScore` / `tacticScore` /
> `canUseItem` / `botPickCard`）。`MatchBot` 补 `BotUnit` 与 `IMatchBotCardHost`（买分宿主 + 元处理器注册表 +
> `rngBots`）：悬赏敌人的 HP × 回合倍率、按移动方式取最忙路线、路线上每格停留时间 × 覆盖该格的 DPS（对 DEF / RES，
> 飞行只吃对空）、地面第一个阻挡者的 hold；悬赏期望值（击杀 / 完美结算 − 预期漏怪 × LP 价值）；战术卡按
> `effects.json` 的 buff 键计分（盟誓加层 / 驰援 / 升华 / 整备 / 列装 / 补给 / 财富 / 锐利，团队 +3）；
> 道具可用性（魔法与 `consume_on_equip` 要注册过）；整组候选挑最高分（抽签打平）。
> 另补 `DetMath.Exp`（fdlibm 5.3，与 V8 `Math.exp` 逐位一致），悬赏概率才能逐值对拍。
> 对拍：`tools/dump-matchbotcard.mjs`（6 项：击杀概率 / 悬赏分 / 战术分 / 团队分 / 道具可用 / 挑牌；
> 私有函数直接取 `bot.js` 源码求值）+ `MatchBotCardParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 609 批（**bot 的刷新期望值**：`match/bot.js` 的 `refreshValue`）。按商店等级汇总可摸副本数，
> 对拥有集里每个差一份就精锐的底算 P(刷新出现) × `MERGE_HIT`，keeper 的单张算 × `PAIR_HIT`；
> P = 1 − (1 − left / 可摸副本)^棋子位数。`MatchBot` 补 `MERGE_HIT` / `PAIR_HIT` 与 `IMatchBotRefreshHost`
> （本局池的 `left` / `tier`），进度复用第 607 批的 `BotBuyContext`。
> 对拍：`tools/dump-matchbotrefresh.mjs`（4 项：4 级 / 6 级 / 没有可摸副本 / 空池）+ `MatchBotRefreshParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 610 批（**bot 的布阵规划**：`match/bot.js` 的 `Layout` / `supportedContact` / `planLayout` /
> `planLayoutSteps` / `planDir` / `REHEARSAL_VARIANTS`）。`MatchBot` 拆出 `MatchBotPlan.cs`（partial）：
> 暴露模型价值（路线每格停留 + 阻挡者 hold × 第二段 / 治疗系数、覆盖格按地 / 空累加 DPS、路线惩罚）、
> 接触点支援（每条地面路线的上一格都要有另一名地面输出覆盖）、先阻挡→按 DPS→治疗与其余的排序、
> 同覆盖格不同气流系数的候选去重、高台 / 路线 / 支援三档偏好、单格守卫的补支援修补；
> `LayoutPlan` 保留 JS Map 的插入顺序（`DirEntries`）；参数缺键按 `undefined`（NaN）而非默认值。
> 对拍：`tools/dump-matchbotplan.mjs`（4 项：默认 / 占格 / 排练变体 / planDir）+ `MatchBotPlanParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 611 批（**bot 的板凳价值**：`match/bot.js` 的 `unitBase` / `pieceValue`）。独立价值 = 强度 + 装备 ×5 +
> 层数引擎 ×4（≤11 回合）+ 对空 +2 − 不攻击 6 + 护甲适配；板凳价值再加上「按其余已拥有棋子计」的盟约增量 ×0.8。
> `ArmorFit` 公开。
> 对拍：`tools/dump-matchbotvalue.mjs`（2 项：5 块棋子 + 召唤物 + 缺失记录）+ `MatchBotValueParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 612 批（**bot 的板凳出售**：`match/bot.js` 的 `sellWeakestHand` 与其依赖 `itemEffect` / `isMutationCell` /
> `rememberOwned` / `unseen` / `tryDo`）。temp 与手牌里最弱的一块：不拆还能合成的对子（`keepPairs` 为假则不管）、
> 不带突变细胞（`char_chess_transformation_equip`）、`keepFresh` 时跳过本回合买的 / 上次备战结束后新得到的；
> 低于 `below` 才真卖（`ps.sell` 的 ok 才算成功）。`MatchPlayerState` 补 `BotSeenUids`。
> 对拍：`tools/dump-matchbotsell.mjs`（6 项：默认 / 拆对子 / 只看手牌 / 阈值 / keepFresh / 突变细胞）+
> `MatchBotSellParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 613 批（**bot 的阵容评估**：`match/bot.js` 的 `lineupScore` / `chooseLineup`）。上场集分数 = 每块
> `unitBase` + 盟约（focus 成员 ×4、激活档 ×14/9 + 层数 ≤12 + focus 6）+ 组成（阻挡缺口 −15 / 无对空 −12 /
> 治疗 >2 −10）；`chooseLineup` 按 `pieceValue` 贪心做种子，再做至多 12 轮换人爬山（> +0.5、同分按 i,j），
> 相同棋子只试一次。临时棋盘 / 手牌经 `MatchBondsMeta.ComputeBonds` 复用。`MatchBot` 拆出 `MatchBotLineup.cs`。
> 对拍：`tools/dump-matchbotlineup.mjs`（2 项：分数 / 选阵容）+ `MatchBotLineupParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 614 批（**bot 的备战清理**：`match/bot.js` 的 `sellJunk` / `lineupGain`）。板凳预算（`BENCH_BUDGET` 6，
> 对子优先）之外最弱的先卖，再在 ≥5 回合把前 4 块 junk 补刀；`pairLive`（第三份还可能来）× 精锐 / focus /
> ≤6 回合两份的 useful 加权（150 / 100）；`lineupGain` 把候选逐格换进当前阵容取最好分差。
> 对拍：`tools/dump-matchbotjunk.mjs`（2 项：清理 / 换人增益）+ `MatchBotJunkParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 615 批（**bot 的调度中心升级**：`match/bot.js` 的 `diyOpensAt` / `fundsReserve` / `levelUp`）。目标等级表
> （按回合）、阵容是否够（前 4 回合要满编，之后 6 人核心）、零价必升、自选槽位提前一级、≤2 价、备用资金
> （`spare` + 保留余钱的本金）、多 14 资金就升；最多 6 次，失败即停。`MatchBot` 拆出 `MatchBotPrep.cs`。
> 对拍：`tools/dump-matchbotlevel.mjs`（4 项：自选 / 空自选 / 本金 / 8 种升级情形）+ `MatchBotLevelParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 616 批（**bot 的装备目标**：`match/bot.js` 的 `slotFree` / `cellTarget` / `lastPerfect`）。装备位按房间规则 /
> 模块层形态档 + 本仓 `slot_cap` 容量；突变细胞给低于 6 阶、有空格、非精锐、非对子、也没带细胞的普通干员里最弱的
> 一块；上一场完美 = 没有计入的漏怪。`MatchBotPrep.cs` 补 `IMatchBotResultHost`。
> 对拍：`tools/dump-matchbotcell.mjs`（4 项：装备位 / 目标 / 无目标 / 完美判定）+ `MatchBotCellParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 617 批（**bot 的装备目标**：`match/bot.js` 的 `itemTarget`）。按 `itemEffect` 分派：招募（板凳最高阶单张，
> 否则最弱上场普通）、棋子奖励（活对子最高阶，死对子跳过，否则 rel / 价值最高）、晋升（最强上场普通）、
> 突变细胞、盟约类（rel 最高）；默认按价值给已上场，消耗品优先有空位（满格顶替），签名装备找该盟约成员，
> 生存类先阻挡者、其它先输出。
> 对拍：`tools/dump-matchbotitem.mjs`（10 件装备 / 法术的目标）+ `MatchBotItemParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 618 批（**bot 的布阵落子**：`match/bot.js` 的 `arrange` / `applyPlanSteps` / `liftTokens` / `placeTokensSteps` /
> `supportSpot`）。没选上的棋盘棋撤回手牌（没位置就卖）；选中的棋子按规划格移动（原地转向不算移动，最多 3 轮）；
> 还没上场的补到剩余最好的格（被拒的格下一轮排除，2 轮）；召唤物先收回手牌堆再逐个落位——前排支援装置
> （凯瑟琳）放在主人旁边朝回指，其余走 `planLayout`，最多试 4 格。演练路径留给 `IMatchBotArrangeHost`
> （`botRehearsal` 0 时单方案，`Rehearse` 默认取 `plans[0]`）。
> 对拍用**真的** `PlayerState`（move 的合法性 / 交换 / 召唤物回收都走原工程）：
> `tools/dump-matchbotarrange.mjs`（4 项：空棋盘 / 换位 / 召唤物 / 连续两次）+ `MatchBotArrangeParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 619 批（**bot 的购买循环**：`match/bot.js` 的 `buyLoopSteps` / `maybeFreeze`）。先补满上场人数、再补买得起的合成；
> 手牌快满先卖最弱（本备战得到的不动）、满手牌只先卖一张换会立刻合成的；满阵容只买提升阵容的（而且要比这笔钱换来的刷新期望更值），
> 保留余钱的盟约（坎诺特）不花本金；结束时商店里有「买不起的对子第三份」就冻住。`MatchBot` 拆出 `MatchBotBuy.cs`。
> 顺带补 `PushRewardOffer` 的抽取回落：`RollMainPoolHook` 未安装时走 `RollMain(m.ShopRng, …)`（此前合成奖励永远不摇号）。
> 对拍用**真的** `MatchPlayerState`（买 / 合成 / 刷新 / 冻结都走原工程）：`tools/dump-matchbotbuy.mjs`
> （10 项：补人 / 合成 / 满阵容升级 / 本金 / 第二份 / 装备 / 免费刷新 / 冻结）+ `MatchBotBuyParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 620 批（**bot 的备战装备动作**：`match/bot.js` 的 `useArt` / `equipItems` / `makeHandRoom` / `freeHandSlot` /
> `resolveTemp`）。画卷挑最有价值的干员格（先要手牌空位），教鞭 / 神秘顾客只在上一场完美且 LP ≥ 10 时用；
> 装备逐件走 `itemTarget`（法术走 `useArt`，每件最多试一次）；腾手牌格先卖最弱单张，其次销毁最便宜的非细胞装备，
> 最后拆对子；`freeHandSlot` 在机器人自己席位上先销毁悬赏法术；临时区从右到左接走，突变细胞 / AI 托管先腾格再移。
> `MatchBot` 拆出 `MatchBotItems.cs`。对拍用**真的** `MatchPlayerState`：`tools/dump-matchbotitems.mjs`
> （12 项：画卷 / 教鞭四种门槛 / 装备 / 两种腾格 / 两种清临时区）+ `MatchBotItemsParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 621 批（**bot 的备战编排**：`match/bot.js` 的 `takeOffers` / `botPrepBegin` / `botPrepEnd` / `botPrep`）。
> 奖励按买分 / 装备档位挑一份（拿不了就丢）；整段顺序 = 奖励 → 清板凳 → 补人买 → 奖励 → 升级 → 再买 → 奖励 →
> 备用升级 → 冻商店 → 布阵 → 装备 → 最终布阵 → 清临时区 → 留一个空手牌格 → 记住持有 → 就绪。
> 演练（`defer` / `delegate` 返回的 job）留到 `Match.newBattle` 移植后接；`MatchBot` 拆出 `MatchBotOrchestration.cs`。
> 对拍用**真的** `MatchPlayerState` 跑整段备战：`tools/dump-matchbotprep.mjs`（3 项：常规 / 已就绪 / 满手牌满阵容 + 本金）+
> `MatchBotPrepFlowParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 622 批（**bot 的布阵演练**：`match/bot.js` 的 `distinctPlans` / `candidateOpts` / `createRehearsalJob` /
> `createDelegatedRehearsalJob` / `createRehearsal` / `rehearse`）。每个不同的候选布阵对同一波敌人各跑一场**真实战斗**
> （`server/sim/rehearsal.js` 的 `RehearsalRun`，按计入漏怪 → 击杀 → 序号打分），默认布阵在没人超过时保留；
> 委托给宿主的版本只留 `accept` / `takeOver` 两个出口。`MatchBot` 拆出 `MatchBotRehearsal.cs`。
> 至此 `server/match/bot.js` 全部移植完毕（只剩 Match 侧的 `delegateRehearsal` 接线与 `preview.js` 沙箱）。
> 对拍：`tools/dump-matchbotrehearsal.mjs`（4 项：去重 / 三候选实跑 / 同步 rehearse / 门槛）+ `MatchBotRehearsalParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 623 批（**规划沙箱的脱离副本**：`match/preview.js` 的 `previewPlayer`）。棋盘换成给的那一份深拷贝、手牌 / 临时区里
> 已在棋盘上的那份置空、盟约按副本重算、部署图钉成这位棋手当前场地的那一张（`_legalityStale=false`，不驱逐真棋子）；
> 新增 `MatchPlayerState.PreviewPlayer(board = null)`（`MatchPlayerPreview.cs`）。`previewContext`（受限 meta 上下文）依赖尚未移植的
> 隔离 dispatcher，留到那一批。对拍：`tools/dump-matchplayerpreview.mjs`（2 项：默认棋盘 / 调用方棋盘）+ `MatchPlayerPreviewParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 624 批（**meta 派发的两个纯助手**：`match/effectsMeta.js` 的 `investRepeat` / `reconTraitExtra`）。投资人激活时获得
> 重复 ×2、到层数里程碑 ×3（`bb.count` / `layerMilestones`）；重构盟约 2 人档每名【重构】干员每回合第一次触发特质额外
> 多跑几遍（预算挂棋子的回合计数，换回合从 0 起算；引擎级 `bb.recon_trait_extra`）。加在 `MatchCore.cs` 的 `MatchEffectsMeta`。
> 对拍：`tools/dump-matcheffecthelpers.mjs`（4 项：投资人 / 注入里程碑 / 官方数据无重构盟约 / 注入重构记录）+ `MatchEffectHelpersParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 625 批（**委托布阵演练的宿主接线**：`match/match/rehearsal.js`）。`delegateRehearsal` 只在委托开关开、未 dispose / 未结束、
> 非插件房、≥2 份候选、AI 队友、宿主在线且不是 AI 时发 `b.rehearsal` 帧（`battlePrefix.round.seat.seq` + `cap` + 候选 specs，
> 先登记再 arm 3 秒超时）；合法序号 → `job.accept`，越界 / 非整数 / 宿主报错 / 超时 → `takeOver` 并回 `b.rehearsalCancel`；
> 换宿主 / 断线 / 取消都让在飞任务改由服务端跑，迟到的回答一律忽略。新增 `MatchRehearsal.cs`（`IMatchRehearsalHost` +
> `MatchRehearsalState`），`RehearsalJob` 补 `onSettled`。对拍：`tools/dump-matchrehearsal.mjs`（7 项：八种门槛 / 发帧 /
> 接受 / 六种无效回答 / 超时 / 换宿主 / 取消）+ `MatchRehearsalParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 626 批（**预览的受限 meta 上下文**：`match/preview.js` 的 `previewContext` + 私有 `dataView`）。ctx 里 `data` / `gd` /
> `rng` / `teammates` / `player` 全部丢掉重接；函数只放行 28 个读 API（返回值按调用深拷贝），其余（含未来的写口）一律
> no-op；gd 换成克隆代理（隐藏 `constructor` 与 `_` 开头成员、按 key 缓存每次 get、写口返回 JS trap 的返回值），
> `data` 读这份代理的 `raw`；同一 state 里同一份 gd 复用同一代理。C# 建模：ctx 用键值表、函数成员用
> `Func<object[], object>`，gd 走 `IPreviewDataSource`（`MatchGameDataPreviewSource` 接数据层的公开读面）。
> 新增 `MatchPreview` / `DataView` / `MatchGameDataPreviewSource`（`MatchPlayerPreview.cs`）。
> 对拍：`tools/dump-matchpreview.mjs`（15 项：键面 / 类型 / 读克隆 / 三档 no-op / 值克隆 / 代理身份与缓存 / 数据查询 /
> 隐藏键 / 克隆隔离 / 写口 trap / 接线 / `data` / 第二次复用 / 经济读）+ `MatchPreviewContextParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 627 批（**makeCtx 的读面 / 计数 / 经济 / 队友**：`match/effectsMeta.js` 的 `makeCtx`）。ctx 键面同原函数：
> hook / source / 身份 / 对局读数 / 读 API（`bond` / `bonds` / `board` / `hand` / `temp` / `piece` / `pieceAt` /
> `chessRecord` / `pieceBonds` / `garrisonsOf` / `stats` / `roundStats` / `shopSlots`）/ 计数（`counter` / `setCounter` /
> `incCounter` / `mark` / `pieceCounter` / `incPieceCounter` / `pieceData` / `setPieceData`）/ 经济（`addFunds` /
> `addPendingFunds` / `spendFunds` / `grantFreeRefresh` / `addLp`）/ onPrice 的 `modifyPrice` / `setPrice` /
> `addLayers` / `toast` / `ticker` / `teammates` / `player`；预览路最后经 `MatchPreview.PreviewContext` 收紧
> （rng / data / 队友换成预览那份）。新增 `MatchEffectCtx`（`IMatchEffectCtxHost`），ctx 仍是「键值表 +
> `Func<object[], object>`」，与第 626 批的守卫层同一种建模；`MatchPreview.State` 补 `players`。
> 棋子获得 / 效果 / 悬赏 / 选择那几组留到下一批。
> 对拍：`tools/dump-matcheffectctx.mjs`（10 项：base / reads / views / counters / economy / price / layers /
> messaging / team / preview）+ `MatchEffectCtxParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 628 批（**makeCtx 的棋子 / 效果 / 悬赏写入口**：`match/effectsMeta.js` 的 `makeCtx` 后半）。棋子：
> `grantChess`（精锐 id / 池空拒绝 / 获得 toast）/ `grantItem`（`_deferItemMerge`）/ `rollChess`（盟约过滤 / 自选库存 /
> `mainPool`）/ `rollItem` / `rollPool`（预览 rng 走 shadow 宿主，转 `MatchSpDraft`）；`triggerGarrisons` / `promote` /
> `transform` / `upgradeItem`（新增 `MatchPlayerState.UpgradeItem`）/ `equipDirect` / `recon` / `destroyPiece` /
> `destroyItem` / `offerChess` / `offerItems` / `setShopSlot` / `addDeployCap` / `setDeployCapAtLeast` /
> `setBondCountBonus` / `setDeviceActive` / `setTileOverride`；效果 `addEffect` / `removeEffect` / `effect` /
> `setEffectCounter`；悬赏 `addBounty` / `offerBountyChoice` / `offerReconDecision`；消息 `giftTicker`（tickerFor +
> `MatchBotEmotes.OnGiftTicker`）。`IMatchEffectCtxHost` 补抽签 / 库存 / 触发 / 悬赏 / 通告面。
> 对拍扩展到 15 项（新增 writes / rolls / writes2 / effects / gift，preview 补写口 no-op）+ `MatchEffectCtxParity.cs`；
> `PARITY OK` + 五门槛全绿。
> + 第 629 批（**EffectDispatcher 的派发编排**：`match/effectsMeta.js` 的 `EffectDispatcher`）。按 global → band → bonds →
> 干员特质 → 特质（棋盘阅读顺序 → 手牌）/ garrison → 已装备（开跑快照）→ 持久效果 的顺序派发；onPrice 的标价棋子
> 特质先跑；onRefresh 用「开跑那一刻」的棋盘 / 手牌快照（新获得的棋子不跑，被合成消耗的那份仍跑）；被淘汰者只跑
> `afterElimination` 的持久效果；装备专属三钩子走 `dispatchItem`（item 自己的处理器 + 所有 global）；`runKey` /
> `triggerGarrisons`（含投资人 / 重构图腾的重复次数）；深度上限 6；错误槽按 `key.hook: message` 聚合（同一消息只
> 上报一次，预览不计）；插件处理器的每次执行预算（每回合 8000）；`ev.preview` 时另起隔离 dispatcher（克隆事件 /
> RNG / 数据视图，结果并回 ev）。新增 `MatchEffectDispatcher`（`IMatchEffectDispatcherHost`：`HasHook` / `Invoke` /
> `MakeCtx` / `PluginIdOf` / `DispatchOperatorTraits` 由宿主做「统一 ctx → 各模块强类型 ctx」的适配）。
> 对拍：`tools/dump-matcheffectdispatcher.mjs`（11 项：order / price / gain / refresh / itemHooks / eliminated /
> trigger / runKey / depth / errors / preview）+ `MatchEffectDispatcherParity.cs`；`PARITY OK` + 五门槛全绿。
> 预算的插件归属（`extensionMetaOwner`）没有 fixture，留到接线时由宿主 `PluginIdOf` 覆盖。
> + 第 630 批（**干员特质派发 + 插件 meta 归属**）。`match/operatorTraits.js` 的 `dispatchOperatorTraits`：八个备战钩子
> （onTraitGain / onTraitDeploy / onRoundStart / onBuy / onSold / onMerge / onLevelUp / onBattleResult），同一名干员只跑
> 持有者那一份（精锐优先；自售用被卖掉的那份），onTraitGain / onTraitDeploy 只看事件里的那枚；每份特质经
> `OperatorTraits.OperatorTraitHandler` 编译成 `trait:<garrisonId>` 处理器，source 是 garrison 形态。`EffectDispatcher`
> 第 3 步改走它（宿主不再暴露 `DispatchOperatorTraits`）。`Extensions.RegisterMeta` 按 JS 浅拷贝一份再存，并记录
> `metaOwners`（副本 → pluginId）：新增 `ExtensionMetaOwner` / `MetaHandler`，`Reset` 一并清空。
> 对拍：`dump-matcheffectdispatcher` 扩到 13 项（traits：注入非精锐 / 精锐两条 operatorTrait；owner：注册副本 + 归属），
> 宿主 `Invoke` 演示「统一 ctx → DslMetaCtx」的适配；`PARITY OK` + 五门槛全绿。
> + 第 631 批（**内置 ctx 适配器**：`match/effectsMeta.js` 的 `makeCtx` → `items/meta.js` 等内置 handler 的强类型面）。
> 新增 `MatchBuiltinCtxAdapter : IBuiltinMetaCtx`（委托统一 ctx 的「键 + 参数数组」调用面：gd / rng / data / source /
> toast / addFunds / addPendingFunds / addLayers / pieceBonds / shopSlots / setShopSlot / grantChess / grantItem /
> addEffect / addDeployCap / promote / destroyPiece / equipDirect / rollChess / offerChess / board·hand·temp / piece /
> chessRecord / shopLevel / incCounter / setCounter / teammates / player / removeEffect / upgradeItem / transform /
> addBounty），以及 `MatchBuiltinMateAdapter : IBuiltinMate`。空槽语义与 JS 对齐：`hand()` / `temp()` 保留 null
> 占位（长度与棋盘一致）。宿主侧只要提供 `Func<object[], object>` 的统一调用面即可让内置处理器真正跑起来。
> 对拍：`dump-matcheffectdispatcher` 扩到 14 项（builtinAdapter：typed handler 经真实 makeCtx 调用全部成员并核对
> 状态 / 日志 / 通告）；`PARITY OK` + 五门槛全绿。
> + 第 632 批（**内容模块强类型 ctx 适配器**：`bands/meta.js` / `items/meta.js` / `garrisons/meta.js`）。
> 新增 `MatchContentCtxAdapters.cs`：`MatchBandCtxAdapter : IBandMetaCtx`、`MatchItemCtxAdapter : IItemMetaCtx`、
> `MatchGarrisonCtxAdapter : IGarrisonMetaCtx`，以及三者的 gd 视图（`IBandMetaGameData` / `IItemMetaGameData` /
> `IGarrisonMetaGameData`，都走 `IMatchGameData` 或它的 `Raw`）。位置参数按 JS 的调用形状翻译成统一 ctx 的
> 选项对象（`addLayers` / `rollChess` / `triggerGarrisons` / `grantChess` / `grantItem` / `offerChess` / …）；
> `isCoreBond` / `itemKeyOf` 直接由数据记录派生；`hand()` / `temp()` 保留空槽。
> 对拍：`dump-matcheffectdispatcher` 扩到 17 项（bandCtx / itemCtx / garrisonCtx：typed handler 经真实 makeCtx
> 调全部成员并核对状态 / 日志 / 通告）。顺带修好 parity 夹具的 `m.pool` 装配（`EffectCtxHost.MainPool`），
> 让 C# 侧的 `acquireChess` 与 JS 一样扣副本（此前夹具缺这一项，副本数不随获得变化）。
> `PARITY OK` + 五门槛全绿。
> + 第 633 批（**其余内容模块 ctx 适配器**：`choices.js` 备战侧 / `support/meta.js` / `bonds/core.js` /
> `bonds/addon/meta.js`）。新增 `MatchChoiceCtxAdapter : Choices.IChoiceMetaCtx`、`MatchSupportCtxAdapter :
> ISupportMetaCtx`（+ `MatchSupportGdAdapter : IContentGameData`）、`MatchVictoriaCtxAdapter : IVictoriaMetaCtx`、
> `MatchBondAddonCtxAdapter : IBondAddonMetaCtx`。队友面：support 的 `teammates()` 转成 `{ playerId, bandId }`；
> `pieceBonds(uid, fallbackPiece)` 透传；`bond()` / `bonds()` 读玩家的盟约状态，维多利亚的 `bondRecord` 先读数据
> 再退回 gd；`Rng()` 用统一 ctx 的 `rng`（`Next()`）。`effect()` 读 `data.effects`。
> 对拍：`dump-matcheffectdispatcher` 扩到 21 项（choiceCtx / supportCtx / victoriaCtx / bondAddonCtx）；
> `PARITY OK` + 五门槛全绿。
> + 第 634 批（**`Match.js` 构造器的纯装配**：选项归一化 → 派生标量 → 随机流 → 抽图 / 禁用抽签 → 布局容量 → 助战 → 池）。
> 新增 `MatchBootstrap.cs`：room / mode / modeId / dev / seed / cs·vs / 内容声明（variants·behaviour·morphPairing）/
> seatCap / eliteForm / difficulty / isSolo / aiPicksLast / bossHitLimit / timerScale / gameSpeed / botRehearsal /
> battlePrefix / loneHuman / participants / variant；六条随机流（setup / shop / waves / draft / bots / meta）；
> `setupMatchWaves` + `drawDisabledBonds`（顺序与构造器一致）；`layoutOf` + 整备区容量；助战供给；共享池的
> banned / support。另补 `BossHitLimitFrom(env)`（`SP_BOSS_HIT_LIMIT`）与 base36（battlePrefix）。
> 参考副本缺 `server/viewsDelta.js`（`match/messaging.js` 依赖它），`Match.js` 不能整体导入，所以对拍脚本按同一
> 顺序调用同一批公共助手重演构造器的这一段（4 个场景：coop / solo / variant / support）。
> 对拍：`tools/dump-matchbootstrap.mjs` + `MatchBootstrapParity.cs`；`PARITY OK` + 五门槛全绿。
> + 第 635 批（**`m.public` 增量帧**：`server/viewsDelta.js`）。参考副本原先缺这个文件（`match/messaging.js` 依赖
> 它），已从同版本的 `Stronghold-Protocol-Forge-0.19.1-0.3.0` 副本补回 `reference/app/server/viewsDelta.js`
> （其余相邻文件哈希一致），`Match.js` 现在可以在 node 里整体导入。
> 新增 `ViewsDelta.cs`：`PublicBaseline`（深拷贝 / 丢 `serverNow` / `undefined` 键 / players·fields 保证是数组）、
> `PublicDelta`（顶层标量逐键、消失键进 `gone`、未知顶层键与非 JSON 值拒绝、`players` 按 playerId 逐行、
> `fields` 按 fieldId 逐条、行内消失字段补 null、整行 / 整条离开 `gone: true`）、`IsEmptyDelta`；
> 比较按 JSON 语义（重建但等价 = 没变），基线永不与视图共用对象。
> `dump-matchbootstrap` 改为构造**真实 `Match`**（`PARITY OK`，4 项），同时新增 `dump-viewsdelta`（8 项）；
> `PARITY OK` + 五门槛全绿。
> + 第 636 批（**消息面与增量帧发送端**：`match/match/messaging.js`）。新增 `MatchMessaging.cs`
> （`IMatchMessagingHost` + `IMessagingScheduler` + `MatchMessagingState`）：`sendTo` / `broadcast` / `toast`
> （`wireMessage`）/ `tickerFor`（config.broadcasts 的 type·param·模板参数）/ `tickerText`（CUSTOM，截 200）/
> `markPublic`·`markPublicFull`·`markMembershipChanged`·`markPrivate`（首领回合也点配对队友）/ `flush`
> （m.private 逐人 `_lastPriv` 去重、机器人·离开·断线跳过但仍通知侦察）/ `_maybeSendPublic`（100 ms 节流 +
> 整帧→增量→32 帧 keepalive；拒绝降级回整帧并 `reportError('public delta')`；`serverNow` 每帧都带）/
> `_sendFullPublic`。`I18n` 补 `IsMsg` / `RenderMessage` / `CleanParam` / `WireMessage`（消息上线的字段）。
> 对拍：`tools/dump-matchmessaging.mjs` + `MatchMessagingParity.cs`（8 项：send / toast / ticker / private /
> publicFlow / throttle / refuse / fullPublic）；`PARITY OK` + 五门槛全绿。
> + 第 637 批（**`Match.js` 构造器的实例装配**：座位 → `PlayerState`、观战席、容量、池与自选库存）。
> `MatchBootstrap` 拆出 `State` + `Build`（对拍快照改由 `Snapshot(st, drawRngs)` 摊平，`Run` 行为不变，
> 抽随机流只发生在 `Run` 的对拍路径，`MatchSession` 拿到的是未推进的六条流）。
> 新增 `MatchSession : IMatchHost`（`players` / `order` / `spectators` / 全套构造器标量 / 状态字段
> `phase=LOBBY`·`round`·`deadline`·`overtimeAt`·`uidSeq`·`ended`·`disposed`·`startedAt`（`opts.now`）/ 池 / 助战 /
> 禁用盟约 / `itemPool` / `initDiyStock`），以及 `MatchPlayerState.InitFromSeat`（`new PlayerState(m, seat)`：
> 座位字段、调配 / 潜能 / 助战 / 补位 / 自选 / 冲突 / 皮肤、商店与容器、`stats` / `round` / `bonds`）与
> `ApplyBenchSize`（只在开始前两边都空着时换容量）。
> 对拍：`tools/dump-matchsession.mjs` + `MatchSessionParity.cs`（3 个场景：coop / mixed（调配·潜能·补位·助战·
> 皮肤·冲突·队号·断线·观战席）/ variant）；`PARITY OK` + 五门槛全绿。
> + 第 638 批（**宿主调度器 + `m.public` 读面**）。`MatchSession` 接 `IMatchScheduler`（`opts.scheduler`，缺省
> `RealScheduler` + 主线程无关的 `ThreadingTimerHost`，`opts.now` 作时钟；`startedAt = sched.now()`）与错误通道
> `reportError`（`errors` 最多 50 条 / `errorCount` / warn 日志）。实现 `IMatchPublicViewHost` + `IMatchViewsHost` +
> `IMatchPendingLpHost`：`publicView()` 整帧（phase / round / lastRound / deadline / serverNow / 模式 / 地图 /
> factions / 禁用与摘除盟约 / bossRound·hiddenRound·spRound / combatMode / paused / players 行 / fields /
> offers / teamLp / bossHp / draft / sp / unite / test 块）；LOBBY 下的空半边（无场地、无草稿、无窗口、无战果）
> 与 JS 逐字一致。`PublicFields` / `Fields`（两种元素类型）与 `BannedChess`（`IEnumerable` vs `List`）用显式实现。
> 对拍：`dump-matchsession` 增加 `publicView()` 整帧比较；`PARITY OK` + 五门槛全绿。
> + 第 639 批（**消息面宿主 + 私有视图接线**）。`MatchSession` 实现 `IMatchMessagingHost`：`sendTo` / `broadcast`
> （平台回调强制存在，JS 一致）/ `toast` / `markPrivate`（点配对队友）/ `flush(force)` / `privateView`（ps 上）/
> `_lastPriv` 去重 / `playerOrSpectator`（观战席改成 `MatchPlayerState` 替身）/ `sched` / `gd.config`；
> `NotifyPrepScouts` 留空（watch 子系统未移植，且 LOBBY 下 JS 在 `watchers` 为空处提前返回）。
> 同时补私有视图要的两格：`PrepMapChars`（`MatchViewPrep`）、`NextEnemiesFor`（新增 `StageView : IMatchViewStageHost`；
> 本批 `wave` / `bossWaves` 仍空）；`MatchPlayerState` 实现 `IMatchViewSeatPlayer`。
> 对拍：`dump-matchsession` 追加消息面探针（sendHuman / sendBot / sendNone / toast / markPrivate / flush(true)）与
> `sent` / `bcast` 两列；`PARITY OK` + 五门槛全绿。
> + 第 640 批（**基础设施**：`match/match/infra.js`）。新增 `MatchInfra.cs`（`MatchSession` 改 partial）：
> `guard`（隔离 + flush）、受 dispose 跟踪的 `later` / `cancel` / `scaled`、`setDeadline`（测试房扣回调 `_testHeld` /
> `_testArmed`；silent 不计时）、`soloUntimed` / `hasReadyableHuman` / `prepUntimed` / `prepFallbackGuard`、
> `alivePlayers` / `humans`、`bondInPool` / `bondLive`、`bossGroupOf` / `bossAreaOf` / `deployLayoutOf` /
> `bossAreaRectOf` / `bossAreaMidOf`、`dualNormal` / `normalSideOf` / `normalGroups` / `deployFieldOf` / `deployMapFor`。
> `bossWaves` 改成 `List<MatchBossWaveGroup>`（public 视图的 bossPairs 显式投影）；`IMatchHost` 的 `DeployFieldOf` /
> `BossAreaIndex` / `DeployMapFor` / `DeployLayoutOf` 接真实实现。
> 对拍：`dump-matchsession` 追加 `:infra`（3 项）——含 `setDeadline` 后虚拟时钟推进 2500ms 的回调计数 / 收尾状态、
> 布阵图整表、首领场地回退；`PARITY OK` + 五门槛全绿。
> + 第 641 批（**交互窗口宿主**：`match/match/offers.js`）。新增 `MatchOfferHost.cs`（`MatchSession` 实现
> `IMatchOffersHost` + `OfferPlayer` / `OfferData` 适配 `IMatchOfferPlayer` / `IMatchOfferData`）：`now` / `scaled` /
> `later` / `cancel` / `markPublic` / `itemPool` / 声明的 `offers` / 存活棋手（`data.item`·`data.chess`、
> `acquireItem`·`acquireChess`、`addFunds`·`addLayers`、`dirty`）；`opts.offers` 真正进 `this.offers`，
> `publicView().offers` / `offerViews()` 改读 `MatchOffers`（此前恒空）。开窗 / 投票 / 刷新 / 超时 / 续跑的判据仍全在
> 已对拍的 `MatchOffers.cs`。
> 对拍：`dump-matchsession` 追加 `offers` 场景（开窗 → p0 选 → 推进 6000ms 超时收窗；含窗口视图、blocking、
> 资金 / 延迟资金 / 免费刷新、`publicView().offers`）；`PARITY OK` + 五门槛全绿。
> + 第 642 批（**默认注册表 + 效果派发宿主**）。新增 `MatchDefaultRegistry.cs`（`createRegistry`：内置
> `MatchBuiltinMeta.RegisterBuiltins` → 内容 `bonds/core`+`bonds/addon`+`support` → `garrisons` → `items` → `bands` →
> `choices`，把 `MetaRegistry` 的六张表摊成 `kind:id` 键）与 `MatchDispatchHost.cs`（`MatchSession` 实现
> `IMatchEffectDispatcherHost` / `IMatchEffectCtxHost` / `IEmoteMatch`）：`hasHook`（hook 或 garrison 的 `run`）/
> `invoke`（builtin·band·item·garrison·choice·support·victoria·bondAddon·DSL 特质九种强类型 ctx 适配）/
> `makeCtx`（`MatchEffectCtx.Make`）/ `pluginIdOf`（`Extensions.ExtensionMetaOwner`）；`dispatch` / `dispatchItem`
> 返回值版命名 `DispatchResult` / `DispatchItemResult`（`IMatchHost` 上的同名成员是 void，显式实现转发）。
> `IMatchEffectCtxHost` 的棋子 / 装备 / 悬赏三格接 `MatchSpDraft`（只读那几个成员，其余机变流程抛
> `NotSupportedException`）；`EmoteMatch` = 本局。
> 对拍：`dump-matchsession` 追加 `dispatch` 场景（注册表注入 global probe + 抛错 handler：makeCtx 取值 / 加钱 /
> 通告 / 计数器 / 二次派发 / 错误计数与 `errorsByKey` / `dispatchItem(null)`；另在 `coop|mixed|variant` 里比对
> **默认注册表的键集合**与 JS `getDefaultRegistry()` 完全一致）；`PARITY OK` + 五门槛全绿。
> + 第 643 批（**平台宿主接线**）。新增 `MatchPlatformHost.cs`：`MatchSession` 实现 `IMatchPlatformHost`（55 个成员）
> + `IMatchPhaseFlowHost` / `IMatchFinishHost` / `IMatchWatchHost` / `IMatchViewFieldMetaHost`，
> `MatchPlayerState` 实现 `IMatchPlatformPlayer` / `IMatchWatchPlayer`（`spectator` / `_prepScoutSig` / `ResetLastPriv` /
> `PlatformDataView`）。`phases.js` 的 `enterInfoCheck` / `maybeEndInfo` 补进 `MatchPhaseFlow`（宿主接口 +`Later` /
> `SetupVoteActive` / `InfoAdvanceTimer` / `EnterBandDraft` / `Flush`）；`MatchMessaging.SendPrivate` 转公开；
> `MatchWatch.SendField` 转公开。平台面读 / 写 / 发送 / 断线重连 / 整帧重发 / dispose 全部接通；`defaultBand` /
> `bandTaken` 与 `draftTurn` 落地。**仍是桩**（有状态时抛 `NotSupportedException`，无状态时与 JS 一样提前返回）：
> setupVote 重抽、pause 恢复、clientCombat 接管、rehearsal 迁移、意图 `_handle`、测试指令、`startRound` /
> `enterBandDraft` —— 这些子系统各自接线时替换。
> 对拍：`dump-matchsession` 追加 3 个场景（`platform:startInfo` 非 dev 开局进 INFO_CHECK、`platform:startError`
> 空池直接终局、`platform:gates` 门禁 / 调配 / 助战 / 皮肤 / 断线重连 / 整帧重发 / dispose 幂等）；`PARITY OK` + 五门槛全绿。
> + 第 644 批（**整局重抽投票宿主**）。新增 `MatchSetupVoteHost.cs`：`MatchSession` 实现 `IMatchSetupVoteHost`，
> `MatchPlayerState` 实现 `IMatchVotePlayer`。`setupVote` 改成真正的 `MatchSetupVoteView`（`id` 数值、`agreed`
> 保持插入序），删掉重复的 `MatchPublicSetupVote`；整局字段（图 / 阵营 / 首领 / 禁用与摘除盟约 / 池 / 自选库存 /
> 版本号）改成可写，重抽后逐座位 `buildDiyStock` 并用新池；`platform.cancelSetupVote` 改走同一份判据。
> `MatchBootstrap` 补 `battleBondPolicies`（构造与重抽都用它）。另修正 `dump-matchpublicview` 的投票 id 向量
> （原先是字符串 `'v1'`，与 JS 的数值 id 不符）。
> 对拍：`dump-matchsession` 追加 3 个场景（`setupvote:flow` 发起 / 重复发起 / 全体同意后整局重抽 / 陈旧票 / 节流；
> `setupvote:cancel` 否决恢复倒计时 / 断线 NOT_READY / 他人撤销；`setupvote:solo` 单人立即重抽）；`PARITY OK` + 五门槛全绿。
> + 第 645 批（**单人暂停宿主**）。新增 `MatchPauseHost.cs`：`MatchSession` 实现 `IMatchPauseHost`
> （`paused` / `_pausedAt` / `pausedMs` / `_finalEnding` / `_bossStartAt` / `_bossClock` / `_bossClockOn` /
> 场地列表 / deadline·overtimeAt 的位移）；`setPause` / `_resume` / `_clearPause` / `_clockNow` 接通，
> 平台面的 `resume()` 走 `MatchPause.Resume`，`_stopClientCombat` 先 `_clearPause`。`_armDeadline` / `_armRelease` /
> `_bossClockTick` 属于 clientCombat / 首领时钟（场地子系统未接，本批不可达）。
> 对拍：`dump-matchsession` 追加 `pause:solo`（co-op 拒停 / 无场地拒停 / 暂停位移 / 清理丢弃）与 `pause:coop`
> （合作房一律拒停，连 `{ on: false }` 也拒）；`PARITY OK` + 五门槛全绿。
> + 第 646 批（**场地记录 + 客户端战斗宿主**）。新增 `MatchFieldView.cs`（`fields` 的 `Dictionary` 记录 → 平台 / 观战 /
> 暂停三张视图：`fieldId` / `kind` / `players` / `cc` / `live` / `done` / `mode` / `result` / 计时器 / `startAt` /
> `lastProgressAt` / `fieldMeta()` / `snapshot()` / `forceEnd()`）；`MatchSession.fields` 成为权威记录表，
> 观战 / 暂停 / 平台的场地列表都改成它的视图。新增 `MatchClientCombatHost.cs`：`MatchSession` 实现
> `IMatchClientCombatHost` / `SchedHost` / `StopHost` / `LostHost` / `RunHost`（战斗序号 / `battleContent` /
> 工坊模块 / `headlessSliceMs` / 暂停与 `_clockNow` / 场地表 / 停跑 / 授权丢失 / 接管计数）。
> `_startMsg` / `_sendStart` / `_fieldElapsed` / `_authorityFor` / `_stopClientCombat` / `_authorityLost` 全接通；
> `_runOnServer` / `_bossServerRun` / `_bossHandover` / 阶段收尾仍是桩（服务端跑战 / 首领轮批次）。
> 对拍：`dump-matchsession` 追加 `ccfield:host`（场地时钟 / 暂停冻结 / b.start 三种收件人 / 授权人 / 停跑）；`PARITY OK` + 五门槛全绿。
> + 第 647 批（**意图路由宿主**）。新增 `MatchIntentsHost.cs`：`MatchSession` 实现 `IMatchIntentsHost`，
> `MatchPlayerState` 实现 `IMatchIntentPlayer`（参数收窄到 port 的强类型：买 / 刷 / 冻 / 升级 / 卖 / 摆 / 装备 / 法术 /
> 拆 / 奖 / 准备 / 特训）。接通：`g.infoReady`（相位 / 重抽票 / 版本号 / `maybeEndInfo`）/ `g.rerollVote` /
> `g.buy`·`refresh`·`freeze`·`levelUp`·`sell`·`move`·`equip`·`art`·`destroy`·`unequip`·`reward`·`ready` /
> `g.offer`·`offerRefresh` / `g.emote`（目录 + 1 秒冷却 + AI 队友回应）/ `g.watch` / `g.autoplay`（含 `kickBot`）/
> `g.pause` / `g.publicFull` / `g.leave` / `g.dev`（默认关闭）。`onReadyChanged`（`markPublic` + `maybeEndPrep`）
> 与 `maybeEndPrep` 的排队补齐；`PlayerState.TickerForHook` 接上 `MatchMessaging.TickerFor`（升级 / 精锐化通告）。
> 策略起草 / 重构 / 选卡 / 开发者面板 / 测试指令 / 战报 / 排练结果仍是桩（各自批次接上）。
> 对拍：`dump-matchsession` 追加 `intents:prep`（托管开关 / 确认 / 版本号 / 暂停 / 买·卖·刷·冻·升级 / 就绪 /
> 整帧重发 / 表情 / 未知类型）；`PARITY OK` + 五门槛全绿。
> + 第 648 批（**服务端跑战与开战宿主**）。`MatchClientCombatHost.cs` 扩成 `IMatchCombatHost` /
> `IMatchCombatStartHost` / `IMatchCombatClientStartHost` / `IMatchFieldRunnerHost`：
> `_runOnServer` 接通（普通 / 联防场地用 `HeadlessJob` 一口气跑完或按墙钟分片，`endGt` + 场地时钟释放）；
> `_armDeadline` / `_armRelease` 由 `IMatchPauseHost` 转发；`startCombat` 在客户端 / 服务端两条路之间分派；
> `battleOptsFromMatch` 的 owner 补齐（`ds` = 本局数据源 / `battleContent` / `morphPairing` / `bossHitLimit`）；
> `testSlice` 接通（测试局的切片预算）。`fields` 成为 `m.public.fields` / `_pendingLpView` / `_views.fields` 的
> 真实来源（`MatchFieldView` 实现 `IMatchViewFieldProgress` / `IMatchPendingLpField`，`hasFields` 按场地数）。
> `lastResults` 改成 `Dictionary<string, Dictionary<string, object>>`（`LastResults` 属性即它）。
> `_finishCombat` / `_bossServerRun` / `_bossHandover` 仍是桩（战斗收尾 / 首领轮批次）。
> 对拍：`dump-matchsession` 追加 `ccrun:host`（真 spec 的 `_runOnServer` 一口气跑完 → 战果 / 时间线长度 /
> `m.public` 广播 / 场地释放）；`PARITY OK` + 五门槛全绿。
> + 第 649 批（**战斗收尾宿主**）。`MatchSession` 追加 `IMatchCombatFinishHost`：`combat.js` 的 `_finishCombat` /
> `combatDone` 接通 —— 每块场地的 `resultOf` 结果写进 `lastResults`（缺省条目照 `EmptyPlayerResult`）、
> `pendingLayerGains`（战斗视图在结算前就显示层数）、`marks`（整场整体替换）、场地 `live = false`、`deadline = 0`、
> `markPublic`，并按 `DELAYS.COMBAT_END` 排队 `_afterCombat`。客户端场地读 `fields` 字典记录、服务端读
> `runtimeFields`（`CombatFieldRef` 统一两者，`live` 写回原记录）；`simErrors` / `simErrorLog` 诊断状态落地；
> `_collectSimErrors` 走已对拍的 `MatchCombat.CollectSimErrors`。`startUnite` / `settle` 仍是桩（联防 / 终局批次）。
> 对拍：`dump-matchsession` 追加 `ccfinish:host`（lastResults / 层数 / 标记 / simErrors / 场地停活）；`PARITY OK` + 五门槛全绿。
> + 第 650 批（**回合结算宿主**）。新增 `MatchSettleHost.cs`：`MatchSession` 实现 `IMatchSettleHost`，
> `_afterCombat`（COMBAT_END 之后 `PlanUnite` ⇒ 联防或 `settle(null, null)`）与 `settle(plan, uniteResult)`
> 接通 `MatchSettle.Settle`：runner / `uniteResultView` / 存活列表 / `dispatch` / `tickerFor` / `tickerText` /
> `toast` / 淘汰 / 清场地 / 清观战 / AI 表情计数 / SETTLE 计时全部走已对拍的纯逻辑；`finish(victory, reason)`
> 走 `MatchFinish.Finish`。`startUnite`（联防）与 `startRound`（下一回合）仍是桩。
> 对拍：`dump-matchsession` 追加 `ccsettle:host`（COMBAT_END 到点、结算后的 LP / 金币 / 统计 / 私有帧 / 公开帧）；
> `PARITY OK` + 五门槛全绿。
> + 第 651 批（**联防开场宿主**）。新增 `MatchUniteHost.cs`：`MatchSession : IMatchUniteStartHost`
> —— `startUnite` 的服务端（`u` 场地 + `FieldRunner` + `_uniteTick`）与客户端（`CcField` + `Launch` + 全员
> `b.start`）两条路接通，`_afterCombat` 的 `PlanUnite` 结果真正开打；`_finishUniteClient` 收战果并在
> `COMBAT_END` 后结算。`unitePlan`（typed `MatchUnite.UnitePlan`）/ `unitePlans` / `_uniteLeftKey` 落地，
> `m.public.unite` 与 `statusOf` 的「helping」改为读真实计划。100 席变体（`_finishUniteVariantClient`）仍是桩。
> 对拍：`dump-matchsession` 追加 `ccunite:host`（plan / 场地 / 观战分配 / b.start / ticker）；`PARITY OK` + 五门槛全绿。
> + 第 652 批（**回合开始宿主**）。新增 `MatchRoundStartHost.cs`：`MatchSession` 实现 `IMatchRoundStartHost` /
> `IMatchPrepHost` / `IMatchReconTrialsHost` —— `startRound` 接通（关旧窗口 → `battleCheck` 窗口 → 清回合状态 →
> 出怪 → 逐座位 `startRound` → R1 助战复核 / 直发手牌 → `onRoundStart` 派发（含已淘汰）→ 重算 → 2 秒后
> `afterRoundStart` → `enterPrep`）；`enterPrep` 清 `sp`、复位就绪、补合成 / 重算、`onPrepStart`、休整期时限；
> `MatchPlayerState` 实现 `IMatchReconPlayer`，`MatchOffers.CloseOfferWindows` 落地。
> **顺带修正**：`startRound` 的普通波次改用 `boot.setup` 的排程 pick（JS 的 `factions.schedule`），不再用
> `rngWaves` 现抽 —— 这是此前的真实分叉（回合 1 的出怪敌人 / 数量对不上）。
> 机器人整备（`scheduleBotPrep`）、机变起草（`enterSpDraft`）、最终攻势仍是桩。
> 对拍：`dump-matchsession` 追加 `round:host`（startRound → 出怪 pick / 玩家开局态 / 公开帧 → 2 秒后 PREP）；
> `PARITY OK` + 五门槛全绿。
> + 第 653 批（**机器人整备宿主**）。新增 `MatchBotPrepHost.cs`：`MatchSession : MatchBot.IMatchBotPrepHost`
> （布阵 / 买分 / 刷新 / 卡牌 / 装备五张宿主合体）—— 战场缓存（`_botPath` + 回合键）/ 首领分组 / 半场 /
> 部署场 / 地图自绘路线 / 池读面（`PoolLefts` / `PoolHas` / `PoolEntries`，本批先用共享池）/ `rngBots` /
> 注册表 / 上一场战果 / 个人选择。`scheduleBotPrep` 改为按 `scaled(BOT_ACTION + i × BOT_STAGGER)` 延迟、
> 条件（PREP / 回合 / 存活 / 未就绪 / 托管 / token）仍成立时同步跑 `MatchBot.BotPrep`（虚拟调度下 JS 也是一口气
> 跑完，状态一致）。演练（`rehearse`）仍是简化路径。
> 对拍：`dump-matchsession` 追加 `prepBot:host`（机器人准备后的资金 / 商店 / 手牌 / 棋盘 / 就绪 / 统计 / 帧）；
> `PARITY OK` + 五门槛全绿。
> + 第 654 批（**策略起草宿主**）。新增 `MatchBandDraftHost.cs`：`MatchSession : IMatchBandDraftFlowHost`、
> `IMatchBotPickHost` —— 起草状态改用 `MatchBandDraftState`（`draft` 不再是占位字典，`m.public.draft` 由它投影）、
> `enterBandDraft` / `startDraftTurn` / `scheduleBandBot` / `finishBandDraft` 全部读真实状态；`pickBand` /
> `skipBand` / `bandFocus` 三个意图接到 `MatchBandDraft`；`botPickBand` 走 `MatchBot.PickBand`；
> `IMatchPlatformHost.DraftPicks` 改为 `Dictionary<string,string>`（离席补默认策略直接写进 `draft.picks`）。
> **顺带修正**：`kickBot` 在 BAND_DRAFT 调用 `scheduleBandBot()`（此前误接 `startDraftTurn`）。
> 预重构（`enterPreRecon`）仍是桩，非重构模式直接 `enterBattleCheck`。
> 对拍：`dump-matchsession` 追加 `bandDraft:host` / `bandDraft:timeout` / `bandDraft:quit`（27 项）；
> `PARITY OK` + 五门槛全绿。
> + 第 655 批（**预重构宿主**）。新增 `MatchPreReconHost.cs`：`MatchSession : IMatchPreReconHost`、
> `IMatchReconPoolsHost` —— `reconChoices` / `reconSummary` / `reconContinues`（Set）/ `_reconAdvanceTimer`
> 的状态面与 `enterPreRecon` / `reconDeadline` / `enterReconSummary` / `reconContinue` / `finishPreRecon` 全接通；
> `g.reconChoice` / `g.reconContinue` 意图接 `MatchPreRecon`；`applyReconSelfBans` 走本批同时建起的
> `m.reconPools`（`MatchReconPools`，非重构对局 null），`mainPool()` 的配对池 / 自主禁用 / 盟约倾向三格也接上。
> 对拍：`dump-matchsession` 追加 `preRecon:host`（28 项）；`PARITY OK` + 五门槛全绿。
> + 第 656 批（**机变草稿宿主**）。新增 `MatchSpDraftHost.cs`：`MatchSession : IMatchSpDraftFlowHost`、
> `IMatchSpRollHost`、`IChoiceApplyHost` —— `this.sp` 改用 `MatchSpState`（family / name / desc / eventId /
> cards / order / idx / picks / taken / untimed，`m.public.sp` 由它投影）；`enterSpDraft` / `startSpTurn`
> （首个 `spFirst`、此后 `spTurn`）/ `scheduleSpBot`（`scaled(BOT_ACTION)`）/ `finishSpDraft` 全接通；
> `g.choice` 的 `pickCard` / `pickPersonalChoice` 接 `MatchSpDraft`；落地侧 `applyCard`（注册表 → 家族默认）、
> 悬赏 / 教鞭 / 重构决策、`rollItemId` / `rollPool` 都接到本局。原来的 `SpDraftHost` 替身删除（本局自己就是宿主）。
> **顺带修正**：`kickBot` 的 SP_DRAFT / PREP 分支改用 `scheduleSpBot()` / `scheduleBotPrep(ps, 0)`。
> 对拍：`dump-matchsession` 追加 `spDraft:host`（29 项）；`PARITY OK` + 五门槛全绿。
> + 第 657 批（**休整期收尾宿主**）。`MatchPlatformHost.MaybeEndPrep` 改接 `MatchPrep.MaybeEndPrep`（此前是本地
> 重复实现 + 排队回调抛桩）：全员就绪 → `later(0)` 再确认 → `MatchPrep.EndPrep`（取消彩排 / 清 deadline /
> `onPrepEnd` / 逐座位 `ps.EndPrep()` → 首领回合进最终攻势、其余 `startCombat`）。普通回合由此能从 PREP 真正
> 开战（客户端场地 + b.start / 服务端跑批都走已接通的 `MatchClientCombatHost.StartCombat`）。
> 对拍：`dump-matchsession` 追加 `prepEnd:host`（准备态 → 全员 ready → 排队 → COMBAT 的三块场地 / 资金清零）；
> `PARITY OK` + 五门槛全绿。
> + 第 658 批（**最终攻势开场宿主**）。新增 `MatchBossHost.cs`：`MatchSession` 实现 `IMatchBossStartHost` /
> `IMatchBossTickHost` 整棵接口树 —— 共享血池 / `BOSS_HIT` 播报 / 逐块首领场地（客户端 `_ccField` + 服务端
> FieldRunner）/ 队伍 LP 与加时抽血 / `b.pool` 节流广播 / 首领时钟 / 接管 / 收尾（池空胜、LP 0 败）。
> `startFinalAssault` 接通（此前是桩）：配对（沿用 `bossPairs`）、`reconChannel` / AMa / 岁 / 洛伦茨通道池、
> `_watchBossFields` / `_humansShowing` 走已接通的 `MatchWatch`。`_finalEnding` 由 bool 改回 JS 的
> null / "cleared" / "forced"。`_finishFinal` / `_bossHandover` / `_bossServerRun` / `_bossClockTick` /
> `_syncTeamLp` 的桩全部改为调 `MatchBossRounds`。
> 对拍：`dump-matchsession` 追加 `final:host`（配对 / 血池 / 两块首领场地 / 公开 bossHp / 首领时钟一拍）；
> `PARITY OK` + 五门槛全绿。
> + 第 659 批（**客户端战报宿主**）。新增 `MatchReportsHost.cs`：`MatchSession` 实现 `IMatchReportsHost` /
> `IMatchReportsResultHost` / `IMatchReportsVerifyHost` —— `b.progress` / `b.result` 两个意图接 `MatchReports`
> （Boss / 隐秘核心走 `_creditBoss` / `_creditLp` / `_noteLeaksBy` / `_checkFinalEnd` / `b.pool`，普通场地走复算）；
> `_verifyResult`（SP_VERIFY）接通：无头复算作业、`sample` / `all`、`resultDigest` 比对、失败接管；
> `this.verifyMode` / `this.verifyStats`（checked / mismatches / rejected / takeovers）落地。
> **顺带修正**：首领波次改用 `WavesSetup.picks`（JS 的 `this.factions.schedule.picks`）；此前
> `buildBossWave` 直接吃 `this.factions` 会现抽 pick、与官方排程分叉（`b1` 的出怪敌人 / 数量对不上）。
> 对拍：`dump-matchsession` 追加 `bossReport:host`（冒名 progress 被忽略 / 授权人记账 / cleared 挂起 /
> 池空收尾）；`PARITY OK` + 五门槛全绿。
> + 第 660 批（**测试指令宿主**）。新增 `MatchTestHost.cs`：`MatchSession : IMatchTestCommandsHost` ——
> `g.test` 的门禁（test / 宿主 / 观战）、限流、审计与 16 条命令接 `MatchTestCommands`；内容表 / 棋手 /
> 首领血池按最小接口适配；`round` / `battleCheck` / `prep` / `sp` / `combat` / `advance` / `timers`
> 接已接通的 `MatchRoundStart` / `MatchBandDraft` / `MatchPrep` / `MatchSpDraftFlow` / `MatchBossRounds`。
> `MatchInfra` 的 `_testHeld` / `_testArmed` 改用 `MatchTestHeldTimer`；`this.hostId` / `_testRate` /
> `_testSeq` 落地。`MatchIntentsHost` / `MatchPlatformHost` 的 `applyTestCommand` 桩全部接通。
> 对拍：`dump-matchsession` 追加 `test:host`（门禁 / 改值 / 暂停计时 / advance / 限流；共 33 项）；
> `PARITY OK` + 五门槛全绿。
> + 第 661 批（**属性预览宿主**）。新增 `MatchUnitStatsHost.cs`：`g.unitStats` 接通 —— 玩家的
> `battleInput` 过 `onBattleStart`（`preview: true`）后用同一套战斗选项造一场**只 `start()`、从不 step** 的
> 普通战斗，读 `allyUnits` 里 op / token 的开局属性并推 `m.unitStats { seq, round, units }`；按
> `[round, stageId, battleContent, players]` 缓存。`ProtocolExtras` 补 `UnitStatsEntry(Unit, UnitStats)`
> （引擎单位的属性视图：基础 / 当前 / 范围 / 朝向 / 沉默）。状态门禁：ELIMINATED / 只认
> ROUND_START / SP_DRAFT / PREP。
> 对拍：`dump-matchsession` 追加 `unitStats:host`（开局拒绝 / 机器人棋盘两单位 / 缓存 / 空棋盘；共 34 项）；
> `PARITY OK` + 五门槛全绿。
> + 第 662 批（**委托演练宿主**）。新增 `MatchRehearsalHost.cs`：`MatchSession : IMatchRehearsalHost` ——
> 机器人备战的布阵演练真正接通：`arrange` 的 `defer` / `delegate` 分支先落默认布阵并返回作业，AI 队友的候选
> 交给当前宿主浏览器的 `b.rehearsal`（`botRehearsalDelegate` / `SP_BOT_REHEARSAL=host` / 答案时限 3000ms）；
> `b.rehearsalResult` 接受宿主的选择，超时 / 宿主迁移（`setHost`）/ 断线离开 / dispose 都改由服务端跑同一批候选。
> `rehearsalTasks` 占位换成真正的 `MatchRehearsalState`（任务 / 序号 / delegated·answered·takeovers）；
> `PreviewNormalOpts` / `NewPreviewBattle` 接通（`_normalOpts(ps, { preview, board })` / `newBattle(opts, { preview })`）。
> 对拍：`dump-matchsession` 追加 `rehearsal:host` / `rehearsal:takeover`（委托帧 / 回答 / 迁移接管 / 取消帧；
> 共 36 项）；`PARITY OK` + 五门槛全绿。
> + 第 663 批（**开发者面板宿主**）。新增 `MatchDevHost.cs`：`MatchSession.DevEdit` 接通 `intents.js devEdit` ——
> 门禁（本局 `dev` / `SP_DEV=1`）、旧形状 `{ funds }`、action 化（`lp` / `shopLevel` / `shopSlots` / `layers` /
> `band` / `item` / `grantChess` 的 `meta.data.devExt` / `spawnEnemy` 路线轮转 / `enemyOverride` / `stage` 换图并重发
> 场地帧 / `roundKind` / `boss` 的共享血池与 `_planBossWaves`）。`this.layout` 不再被构造器锁死（换图要跟着换）。
> **顺带修正**：`IMatchPhaseFlowHost.BossWaves` 的 setter 只认 `List<object>`，`_planBossWaves` 交来的
> `List<Dictionary>` 会被 `as` 成 null（首领波次一直没落地）；setter 改为同时接受 `List<MatchBossWaveGroup>` 与任意
> `IEnumerable`。
> 对拍：`dump-matchsession` 追加 `dev:host`（坏 action / 资金 / LP / 商店等级与槽位 / 盟约层数 / 阵营 / 装备 /
> 干员数值覆盖 / 加怪与路线 / 换图 / 回合类型 / 首领与重排；共 37 项）；`PARITY OK` + 五门槛全绿。
> + 第 664 批（**100 席联防变体宿主**）。`MatchSession : IMatchUniteVariantHost`：`startUnite(list, round)` 的
> 数组分支走 `_startUniteVariant`（每队一块 `u<squad>` / `r<squad>`，客户端跑时一人看自己那队）；`uniteRound` /
> `_uniteToken` / `_relayToken` / `_uniteHandoff` / `_phase1Settle` / `_phase1Driven` / `byPlan` 落地；
> `_finishUniteVariantClient` 桩改为 `MatchUnitePhase.FinishUniteVariantClient`；`IMatchCombatFinishHost.StartUnite`
> 按 `List<UnitePlan>` / 单计划分流（此前数组会被 `as UnitePlan` 成 null）。
> 对拍：`dump-matchsession` 追加 `unite:variantHost`（6 人两队的场地 / 观战分配 / 公开并集 / 收尾；共 38 项）；
> `PARITY OK` + 五门槛全绿。
> + 第 665 批（**规则审计器**）。新增 `MatchAudit.cs`：`audit.js` 的 `attachAudit` 移植 —— 违规 / 检查计数 / 抽签
> 直方图、阶段检查（INFO_CHECK / BAND_DRAFT / BATTLE_CHECK / ROUND_START / SP_DRAFT / PREP / COMBAT / SETTLE /
> 最终攻势 / RESULT）、备战检查（回合开始 / 买 / 卖 / 刷新 / 升级 / 合成 / Ready / 结束备战）、联防计划与结算上限、
> `hasSpendEffects`。
> **取舍**：JS 用实例级猴补丁，C# 无猴补丁，改为引擎里的显式钩子（`m.audit?.…` / `IMatchAuditHost`）；未挂审计时
> 默认 null、逐字节行为不变。临时区到期直接读引擎已有的 `_tempDue`（不再另记一份）。
> 对拍：`dump-matchsession` 追加 `audit:host`（阶段 → 买 / 卖 / 刷新 / 升级 / 合成 / Ready 的检查与违规；共 39 项）；
> `PARITY OK` + 五门槛全绿。

## 0. 交接速览（2026-11-22，第 665 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 665 批）」；`20261122/topics.md` 同步。

**下一步**：`server/match` 目录的可执行 JS 已全部移植完（最后一支 `audit.js` 本批收尾）；后续只剩按需补测试 / 修
对拍里暴露的边角。工作区保持 `PARITY OK` + 五门槛全绿。

## 0. 交接速览（2026-11-22，第 664 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 664 批）」；`20261122/topics.md` 同步。

**下一步**：最后 `audit.js`（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 663 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 663 批）」；`20261122/topics.md` 同步。

**下一步**：100 席联防变体收尾（`_finishUniteVariantClient`）；最后 `audit.js`
（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 662 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 662 批）」；`20261122/topics.md` 同步。

**下一步**：开发者面板 `g.dev`（`devEdit`）→ 100 席联防变体收尾（`_finishUniteVariantClient`）；
最后 `audit.js`（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 661 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 661 批）」；`20261122/topics.md` 同步。

**下一步**：演练结果（`rehearsal.js` 的 `_onRehearsalResult` / 委托 / 接管）；最后 `audit.js`
（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 660 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 660 批）」；`20261122/topics.md` 同步。

**下一步**：`unitStats` 预览（`g.unitStats`）→ 演练结果（`rehearsal.js`）；最后 `audit.js`
（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 659 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 659 批）」；`20261122/topics.md` 同步。

**下一步**：测试指令（`testCommands.js`）→ `unitStats` 预览 → 演练结果（`rehearsal.js`）；最后 `audit.js`
（JS 猴补丁式开发工具，C# 需要显式事件挂钩，做时说明取舍）。

## 0. 交接速览（2026-11-22，第 658 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 658 批）」；`20261122/topics.md` 同步。

**下一步**：首领战收尾的客户端战报（`b.progress` / `b.result` 的 boss 分支）与隐秘核心整段；随后测试指令 /
unitStats / 演练，最后 audit.js。

## 0. 交接速览（2026-11-22，第 657 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 657 批）」；`20261122/topics.md` 同步。

**下一步**：最终攻势`startFinalAssault` 宿主（finalAssault.js，随后首领轮 / 隐秘核心）；`audit.js` 与测试指令排在后面。

## 0. 交接速览（2026-11-22，第 656 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 656 批）」；`20261122/topics.md` 同步。

**下一步**：实战路线收尾 —— `audit.js`（不变量审计）宿主；随后并联 / 首领收尾等剩余桩。

## 0. 交接速览（2026-11-22，第 655 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 655 批）」；`20261122/topics.md` 同步。

**下一步**：机变草稿（`pickCard` / `enterSpDraft` / `startSpTurn`）宿主；随后 `audit.js`。

## 0. 交接速览（2026-11-22，第 654 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 654 批）」；`20261122/topics.md` 同步。

**下一步**：预重构宿主（`enterPreRecon` / `reconChoice` / `reconContinue` / 总览收尾），随后 `pickCard`；
最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 653 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 653 批）」；`20261122/topics.md` 同步。

**下一步**：`pickBand` / `skipBand` / `bandFocus` / `startDraftTurn`（策略起草宿主），随后 `recon*` / `pickCard`；
最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 652 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 652 批）」；`20261122/topics.md` 同步。

**下一步**：机器人整备宿主（`scheduleBotPrep` → `MatchBot.BotPrep` 的 `IMatchBotPrepHost`），随后
`pickBand` / `recon*` / `pickCard` 的宿主；最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 651 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 651 批）」；`20261122/topics.md` 同步。

**下一步**：`startRound`（回合开始宿主，`MatchRoundStart`）；随后 `pickBand` / `recon*` / `pickCard` 的宿主；
最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 650 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 650 批）」；`20261122/topics.md` 同步。

**下一步**：联防（`startUnite` → `unitePhase.js` 的规划 / 客户端场地 / 结算），随后 `startRound`（回合开始宿主）；
然后 `pickBand` / `recon*` / `pickCard` 的宿主；最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 649 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 649 批）」；`20261122/topics.md` 同步。

**下一步**：`_afterCombat` → `PlanUnite` 之后的 `startUnite`（联防宿主）与 `settle`（终局宿主）；
随后 `pickBand` / `recon*` / `pickCard` 的宿主；最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 648 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 648 批）」；`20261122/topics.md` 同步。

**下一步**：战斗收尾（`combat.js` 的 `_finishCombat` / `combatDone` → 联防 / 最终攻势的分派），
它同时解锁 `RunOnServer` 在 COMBAT 相位下的完整闭环；随后 `pickBand` / `recon*` / `pickCard` 的宿主；
最后 `audit.js`。

## 0. 交接速览（2026-11-22，第 647 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 647 批）」；`20261122/topics.md` 同步。

**下一步**：`_runOnServer` / `_launch` 的服务端跑战，按序补 `pickBand` / `recon*` / `pickCard` 的宿主；
随后 `audit.js`。

## 0. 交接速览（2026-11-22，第 646 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 646 批）」；`20261122/topics.md` 同步。

**下一步**：`_runOnServer` / `_launch` 的服务端跑战（`SpecBattle` 造战斗 + 分片 + `ArmRelease`），然后
`intents.js` 的 `_handle`、`audit.js`。

## 0. 交接速览（2026-11-22，第 645 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 645 批）」；`20261122/topics.md` 同步。

**下一步**：`clientCombat` 的场地记录（`fields`）建模（`_ccField` / `_launch` / `_fieldDone` / `_authorityLost`），
它同时解锁 watch 的 `_startMsg` / `_sendStart` / `_sendField` 与暂停的 `_armDeadline` / `_armRelease`；随后
`intents.js` 的 `_handle`、`audit.js`。

## 0. 交接速览（2026-11-22，第 644 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 644 批）」；`20261122/topics.md` 同步。

**下一步**：`pause.js`（`setPause` / `_resume` / `_clearPause`）与 `clientCombat` 的场地记录（`fields`）建模，
然后 `intents.js` 的 `_handle`；随后 `audit.js`。

## 0. 交接速览（2026-11-22，第 643 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 643 批）」；`20261122/topics.md` 同步。

**下一步**：`watch` 的 `_startMsg` / `_sendStart` / `_sendField` 需要场地记录（`fields.js` / clientCombat），
先把 battlefield 记录建模并接 `IMatchClientCombatHost`，再依次接 `setupVote` / `pause` / `intents`；随后 `audit.js`。

## 0. 交接速览（2026-11-22，第 642 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 642 批）」；`20261122/topics.md` 同步。

**下一步**：`platform.js`（`start` / `handle` / `setLoadout` / 断线 / 重连 / `onLeave` / `dispose`）与 watch 子系统；
随后 `audit.js`。

## 0. 交接速览（2026-11-22，第 641 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 641 批）」；`20261122/topics.md` 同步。

**下一步**：`dispatch` / `dispatchItem` 接效果派发器（`IMatchEffectDispatcherHost` + `IMatchEffectCtxHost` +
631–633 ctx 适配器；默认注册表先接 `MatchBuiltinMeta.RegisterBuiltins`，内容模块的 `registerMeta` 另批），
然后 `platform.js` 的 `start` / `handle` / 断线 / 观战（watch 子系统）。

## 0. 交接速览（2026-11-22，第 640 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 640 批）」；`20261122/topics.md` 同步。

**下一步**：`dispatch` / `dispatchItem` 接效果派发器（`IMatchEffectDispatcherHost` + 631–633 ctx 适配器 + 默认注册表），
然后 `MatchOffers` 宿主与 `platform.js` 的 `start` / `handle` / 断线 / 观战（watch 子系统）。

## 0. 交接速览（2026-11-22，第 639 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 639 批）」；`20261122/topics.md` 同步。

**下一步**：`MatchOffers` 宿主（开窗 / 投票 / 续跑）与 `IMatchEffectDispatcherHost` + 631–633 ctx 适配器；
随后 `platform.js` 的 `start` / `handle` / 断线 / 观战（watch 子系统一起）。

## 0. 交接速览（2026-11-22，第 638 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 638 批）」；`20261122/topics.md` 同步。

**下一步**：`MatchSession` 补 `IMatchMessagingHost`（send/broadcast/privateView/flush + 636 消息面）与
`MatchOffers` 宿主（声明窗口的开窗 / 投票 / 续跑），再移植 `platform.js` 的 `start` / `handle` 与断线 / 观战入口。

## 0. 交接速览（2026-11-22，第 637 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK` + `PORT-PICK OK` /
`PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 追加「纯逻辑移植现状（2026-11-22，第 637 批）」；`memory/.../20261122/topics.md`
记第 637 批与下一步。

**下一步**：`MatchSession` 接调度器与 `MatchEffectDispatcher`（`IMatchEffectDispatcherHost` /
`IMatchEffectCtxHost` / `IMatchMessagingHost` + 631–633 的适配器），再逐段移植 `platform.js` 的
`start` / `handle` / 断线与观战入口；随后 `audit.js`。

## 0. 交接速览（2026-11-21，第 636 批）

**状态**：`tools/parity.ps1` → `PARITY OK`；五门槛全绿
（`PORT-SMOKE OK hash=e56c9204` / `PORT-PLAY OK hash=d4d2cf9a` / `PORT-3D OK … scene=8/25080` +
`PORT-3D-BATTLE OK` + `PORT-PICK OK` / `PORT-VFX OK` / `PORT-FX OK`）；工作区干净。

**记忆**：`project_memory.md` 已追加「纯逻辑移植现状（2026-11-21，第 636 批）」（消息面）；
`memory/.../20261121/topics.md` 记第 608–636 批与下一步。

**已覆盖**：引擎仿真（`server/sim` 全部）、`render/vfx` 的纯逻辑与 Unity 表现层、`ui/gameLogic/*` 全部子模块、
立绘链 / 选秀与机变 / 本机对局统计 / 测试审计与测试面板几何 / 详情卡数值块 / 广播条队列 / 异形屏适配 /
奖杯等级 / 公告视图 / 赛前与 offer 的小纯逻辑 / 测试面板输入助手（shopSlots / ownedTokenIds）/ 加载提示清单（tipList）/
number 输入框状态机 / 座位卡立绘选择 / 替换装备对话框的请求 / 连接横幅与目标横幅的判定 /
效果描述与盟约盘键 / 机变对话框的卡面与拾取 / 多设备特性检测 / 领袖画板判定 / 旧构建守卫 / 交流轮盘助手 /
本局信息模型 / HUD 纯助手（漏怪 / 实时 LP / 临时整备区）/ 商店条助手 / 队伍面板助手 / 画板与插件设置 /
调配档位与干员配音 / 简化视图助手 / 相机 HUD 避让几何 / HUD 按钮与范围条纹 / 格的屏幕几何 / 轮盘的视图桥 / 落子钉位 / 全局提示栈 / 错误文案 / 房间插件标签 / 语言切换助手 / 资源包面板助手 / 大厅小助手 / 账号展示面与特训选择 / 插件面板的切换与告警 / structuredClone 子集 / Fever 音乐设置 / 结算页纯逻辑 / 预重构选择与摘要 / 图鉴与敌人评级 / 结算卡盟约与统计 / 引擎具名组件注册表与包裹链 / 大厅深链解析 / 设置页界面常量表 / 回合提示与转场计时 / 名字·名片·匹配人数助手 / 大厅音乐单曲归一与下一首 / 房间座位与上限滑杆 / 大厅房间码与座位上限载荷 / 策略起草的选策略与倒计时 / 干员调配页的图鉴与导入拒绝 / 潜能与练度助手 / 结算卡的行清空与领袖 / 大厅关卡与难度文案 / 缺人同盟与最近房间 / 三处美术预载门（结局 / 倒下 / 开战前）/ 房内聊天（快捷短语 · 面板权限 · 200 行缓冲）/ 装备图鉴（特殊获取 · 阶级与商店序）/ 出售销毁底板（遮罩预热 · 临时整备区提示）/ 交流表情目录（36 条 · 取美术助手）/ 助战同步状态机（防抖 · 重试 · 锁定 · 卡池校正）/ 玩法说明（目录 · 阶段 · 预载 · 按键）/ 取景挂载助手（渲染偏好 · 清单注入 · 视图守卫）/ 取景视图挂载编排（引擎回退 · 超时 · 取消）/ 简化棋盘几何（整备区 · 预览区 · 头像链）/ 取景接线（重试判定 · 皮肤与身份订阅）/ 简化视图拖拽（落点 · 合法性 · 选中）/ 战斗 HUD 助手（进度 · 层翻页 · 提示）/ 敌方情报面板（标记 · 领袖兜底 · 小标签）/ 交流表情视图逻辑（注入 · 气泡 · 轮盘门禁）/ 房间小助手（进入会话 · 找图 · 邀请链接 · 插件编辑门）/ 对局意图纯逻辑（payload · 音效 · 自愈 · 刷新单飞 · 卸下门）/ 重刷投票判定（房主 · 全员连接 · 按钮资格）/ 选择模拟协议的等距几何（船体 · 平台 · 尖刺 · 标注）/ 战斗音乐接管（key 门 · 归一 · 快照 · want）/ 皮肤选择器（全局门 · 取图 · 预览 · 瓦片动作）/ 屏级小助手（奖励胶囊 · 立绘适配 · 剪贴板 · 回合美术门）/ 开发者面板（搜索 · 数值框 · overrides · 选中态）/ 下载素材与恢复对局（状态行 · 计数 · 恢复步骤）/ 简报屏（单人 · 首领卡 · 战场池 · 准备按钮）/ 上局战绩（最近已结算 · 展示换算 · 统计 · 玩家块）/ 助战选择器（同步文案 · 自动收起 · 入口 · 行）/ 对局共用组件（齿轮 · 缩略图 · LP · 金卡）/ 界面插件宿主助手（可喂 · 槽位 · 存储 · 挂载计划）/ 干员持有页（过滤 · 层级 · 卡片两侧）/ 共用 UI 组件（图标 · 层级 · 延迟 · 难度 · 进度 · 倒计时）/ 成就面板（账号卡 · 等级 · 称号 · 奖杯记录）/ 设置写入口（文字大小 · 合并 · 逐干员配音 · 快捷键）/ ZIP 读写（CRC-32 · 写侧 · 读侧拒绝 · 名字解码）/ 面板声明与门禁纯层（挂载点 · 快照 · 能力 · 门禁路径）/ 对局屏小组件（补位 / 自选标签 · 迟到回放 · 高亮样式）/ 本地战斗运行器判据（快进预算 · 积压压缩 · 帧预算 · 联防标记）/ 调配写入口（导入计数 · 落盘 · 冲突选择）/ 工坊包持有判据（URL · 缺件 · 重算哈希 · 整组摘要）/ 大厅背景（主题 · 偏好 · 程序化天际线）/ 相机视图计划（场种类 · 3D 区 · 2D 行带 · 飞行并集 · 棋盘偏好）/ 房间对齐判据（数据面 · 逐包裁决 · 缺件计数）/ 工坊存储（键规则 · 内存后端复制语义）/ 本地模拟装载判据（数据清单 · 特性运行时钉 · 彩排 spec · 宿主超时）/ 场地调参·退出文案·皮肤写入口（tune / matchChrome / skins）/ 面板声明复判（记录 · 整屏 · 样式表 · wraps · 具名拒绝）/
面板只读读数（me · voice · net.status/transport · battle.damage）/ 面板写口（昵称 · 头像 · 偏好 · 逐干员配音 · 发消息）/
面板数据面与云配置面（表声明与快照缓存 · cloud.read/apply）/ 整屏三面（请求白名单 · 进入 · 渲染/清除）/
挂载计划（宿主解析 · 可重复键 · 选屏与换屏）/ 样式注入与撤回（`<link>` 顺序 · 基线样式 · 按面板去重）/
挂载元素生命周期（宿主创建 · 收挂 · 脱离与换身份）/ 挂载循环判据（能力与门禁预检 · 模块 / factory 判定）/ 主题变量（加法写入 · 原值恢复）/
组件级改写纯层（注册判定 · 建链次序）/ 外观与加载源提供者（最多一个 · 形状与抛错点名）/
整屏根元素属性（激活标记 · 归属判定 · 原值恢复）/ 整屏卸载（cleanup · 退订 · 撤样式 · active 与基线样式）/
整屏宿主与失败出口（宿主元素 · 七种点名）/ 整屏挂载返回（导出解析 · cleanup · stale 收尾）/
apply 管线（复判 · 去重 · 排序 · 路由冲突）/ 注册点骨架（状态表 · apply 落盘 · dispose）/
挂载循环本体（预检 · wraps 门 · 宿主解析 · 保留与重挂 · dispose 中止）/ 整屏路由对账（收屏 · 七种失败 · stale · 接管）/
再跑一轮的判据（再入闸 · 订阅 · DOM 信号 · 改写链同步）/ 注入面装配（十二格 · 面板与整屏分叉 · extra 展开）/
dispose 收回链（挂载遍历 · 退订次序 · 主题恢复 · 通道与观察者）/ 宿主外壳（apply 尾部 · 订阅 · DOM 观察者）/
工坊资源声明校验（包内路径 · 旁挂摘要 · 镜像逐条禁用）/ 工坊装载期判据（面板模块与样式 · 预派发 · 钩子自检）/
工坊其余装载期判据（服务端模块 · 译文合并 · 特效清单）/ 包身份（七段清单 · kits 计数 · layer 与 combat · 清单摘要）/
声明装配面（C 层线表 · 主题仲裁 · 预派发裁剪）/ 碰过的数据文件（内容键 · assets 七类 · support 与 backups）/
kit 装载判据（文件规则 · 两个键空间 · 撞车 / 歧义 / 无目标 / 未声明覆盖 · import 白名单 · 预算）/
预派发钩子装配（判据复判 · 策略解析 · 工厂导出 · 模块自检）/ 服务端公告（CHANGELOG 生成 · 声明判据 · 合并体上限）/
服务端数据索引面（三张表 · 自有键查找 · 配置与模式 · 摘要字节）/
官方上限快照出入口（forget · 排序导出 · v=1 安装 · 内容集 bounds）/ 数据装载判据（枚举 · 跳过坏文件 · 缺项 · 覆盖层写回）/
进程级数据单例（只装一次 · reset 重装并清上限 · setData 判据）/ 声明式特质运行时（表过滤 · 三道门 · selfActive 展开 · 层预算与路由 · elementBurst 窗口）/
详情卡攻击范围（棋子 / 单位两条入口 · 快照门 · 朝向链 · 记录来源 · live.range 覆盖）/ 视图信息清洗与死亡粒子门（默认值 · 缺省即丢字段 · forcedExit）/
render/app 剩余助手（特效时钟分段 · 准备棋朝向）/ 表现层改吃已移植的死亡粒子门（PortFx → `RenderInfo.ShowsDeathFx`）/
UI 组件层剩余助手（阶数贴图 · 对局数据查找器 · 召唤物兜底）/ 官方特效清单（包优先 · 来源拼装 · 一次性缓存）/
Forge 面板沙箱 ctx（数据清洗 · 偏好 · 译文回退 · apply 状态机）/ 伤害数字位图字体规格（族链 · 描边 · 阴影 · 字符集 · 一次性）/
精锐晋升表现（金色光柱 · 双环 · 副本 streak · 胸口金点 · 计数）/ fxsim 分支覆盖补全（blast · bolt · lp · mark · reticle · official · pillar）/
FX_KINDS 全表对拍（64 个 kind 的 spec）/ 主题远景场景网格（skymirror_scene · 四分之一圈摆放 · 图集材质）/
伤害数字真字体（Bender · 渐变填充 · 描边 · 阴影）/ HUD 与世界空间标签的 Bender 字体（金币 · 弹药 · 能量 · 阶级牌 · 倒地环心）/
远景地面的主题雾色（`mood.fog` · near 17 / far 36 · bgScene 不吃雾）/ 浮动标签与屏幕弹出的 Bender 网格与 `tint`（`numberAt` 第 4 参 · 左/中锚点）/
环境反射的粗糙度预过滤近似（渐变按 `roughness` 加宽 · 灯板淡出 · `rough = 0` 与原式一致）/
对局波次助手（属性战力换算 · 预览坑位 · 自绘路线与缩放 · 联防出怪与两段路线 · 下一波预告 · 回合抽取 · 普通 / boss 波次 · 悬赏重排）/
联防规划（帮手排序 · 存活归属 · 100 席按队阶段 1 / 2 与转交 · 战场配置与携带状态）/
结算（评语分配 · MVP · 奖杯与奖励 · `m.result` 帧）/
最终攻势与隐秘核心（落位映射 · 配对 · 共享首领血池与阶段 · 资格判定 · 接管池）/
AI 队友表情（人机混合判定 · 冷却 · 问答 · 结算语）/
测试日志（切片预算 · 分片重组与拒绝）/
声明式插件交互窗口（开窗抽签 · 刷新 · 超时默认 · 法定人数 · 续跑与清理）/
单人暂停（冻结 · 恢复后移 · 结束丢弃 · 场地时钟 now）/
重构配对池（座位配对 · 自主禁用 · 盟约倾向 · 自选库存重建）/
重构试炼首领（候选解析 · 分场替换 · 追加出怪）/
整局重抽投票（发起 · 一致性 · 恢复倒计时 · 重抽落盘）/
平台面纯助手（调配相位 · 浅合并 · 试玩直发手牌）/
观战面（观战席 · 手动观战 · 默认分配 · 重连重发 · 侦察推送 · `snapFrame`）/
状态构建器的纯前置（对局时钟 · 胶囊分子 · 潜能练度 · 状态与场地 · 时间线）/
C2S 意图路由（45 条消息的转发表 · 阶段门禁 · 参数缺省）/
测试房指令（限流 · 审计 · 16 条命令的门禁与落点）/
平台入口（开局 · C2S 门禁 · 调配 / 助战 / 皮肤 · 断线重连 · 整帧重发）/
中途退出与清理（离席淘汰 · 草稿过轮 · 战斗收尾 · dispose）/
场地行的胶囊读数（战斗计数 · 结果汇总 · 时间线取样 · 合成结果）/
分场助手与「下一波」预览（boss 组 · 场地 / 中列 / 矩形 · 普通半场 · 路线与悬赏）/
队友的实时扣分（lastResults · 场地漏怪 · 联防剩余 · 封顶）/
公开视图的棋手行（身份 · 生命 · 盟约条 · 状态 · 实时扣分）/
备战侦察的落位助手（自选信息 · 预备干员 · 普通半场 / 首领场地摆放）/
备战侦察的棋盘单位（补位 / 自选本体 · 骨架与皮肤 · 排序 · 潜能练度）/
配对视图（首领搭档 / 普通配对 · 半场与镜像 · 布阵场地）/
侦察的整块场地视图（棋盘 + 手牌 / 临时区 · 效果与下一波 · 首领半场与搭档）/
联防的剩余计数（结果 / 合成结果 · 进度 / 时间线 / 战斗 · 计费边界 · 变体）/
对局规则 getter（单人 / 计时口径 · 名单 · uid · 盟约存活 · 医疗 · 休整期时限）/
机变草稿助手（轮次 · 卡片可得 · 挑牌门禁与应用 · 悬赏记账）/
机变草稿的抽取（装备池分档 / 权重 / also · 棋子池副本与盟约过滤）/
策略起草助手（AI 最后 · 轮次与缩放 · 已选 / 默认 / 高亮 · 跳过与落盘）/
个人选择（教鞭 / 重构决策 · 开选与确认 · 替选评分）/
常规战斗的选项装配（出怪清洗 · 单人 / 双人场地 · 半场与列平移 · 悬赏与自绘路线）/
战斗收尾（错误聚合 · 战果落账 · 层数与标记 · 联防 / 结算分支）/
客户端战斗的场地记录与开战消息（id 与 spec · 场地时钟 · 授权人 · b.start · 按 battleId 查找）/
休整期的决定与收尾（时限口径 · 就绪排队 · 时限到达 · 阶段分派 · 进入休整期）/
公开视图整帧（玩家行 · 场地进度 · 起草 / 机变 / 重构 / 联防 / 测试房间数据）/
联防的场地 id 与阶段 1→2 规划（接手容量 · 原子接手 · 接手轮结算）/
阶段切换与回合前准备（跳过开局 · 战斗确认 · 全量模拟回合 · 试玩直发手牌 · 首领波次排定）/
回合开始（关旧窗与开窗放行 · 强制战斗类型 · 首领 / 普通波次 · R1 助战与直发 · 观战侦察）/
信息确认与策略起草编排（AI 自动确认 · 出牌顺序 · 单轮倒计时 · 超时 / AI 落子 · 补默认收尾）与
AI 挑策略（开局生命加权 · 盟约保留）/ 回合开始后的去向（机变起草 · `prep` 插件窗口）/
回合结算（生命封顶 · 战果与 MVP 合计 · 赏金 · 层数 · 伤害播报 · 淘汰 · 下一回合）/
终局（结算帧 · 测试标记 · 整帧公开 · 观战重发 · `onEnd`）/
bot 的暴露模型（范围网格 · 气流 · 加权 DPS · rangeRec）/ 战场路线模型（首领映射 · 地面 / 飞行路线 · 护甲 · 气流）/
盟约计划（持有计数 · 池存量 · 主核心 · focus / second · 缓存）/ 买分（合成进度 · 盟约价值 · 角色需求 · 护甲适配）/
机变挑牌（悬赏击杀概率与期望值 · 战术卡计分 · 道具可用 · 整组挑牌）/ 刷新的期望值（合成进度与 keeper 单张）/
布阵规划（暴露模型价值 · 接触点支援 · 三档偏好 · 单格守卫修补· `planDir` / 排练变体）/
板凳价值（独立价值 · 盟约增量）/ 板凳出售（最弱 · 对子 / 突变细胞 / fresh 跳过）/
阵容评估（上场集分数 · 贪心 + 换人爬山）/ 备战清理（板凳预算 · junk 补刀 · 换人增益）/
调度中心升级（目标等级 · 自选提前 · 备用资金 · 余钱本金）/ 装备位与突变细胞目标 / 整件装备的目标分派 /
布阵落子（撤回 / 换位 / 补位 / 召唤物 · 前排支援）/ 购买循环（补人 / 合成 / 满阵容升级 · 本金 · 免费刷新 / 冻结）/
备战装备动作（画卷 / 教鞭落点 · 逐件装备 · 腾手牌格 · 清临时区）/ 备战编排（奖励挑一份 · 整段动作顺序）/
布阵演练（候选去重 · 预览选项 · 真实战斗比较 · 委托 job）/ 规划沙箱（脱离棋盘 · 重算盟约 · 钉住部署图）/
委托演练接线（发帧 · 超时 / 换宿主 / 取消接管）/ meta 纯助手（投资人的获得重复 · 重构特质的回合预算）/
预览的受限 meta 上下文（读白名单 · gd 克隆代理 · `data` 读 `raw`）/
meta ctx 的读面·计数·经济·队友（棋子视图 · 回合计数 · 价格改写 · 预览接缝）/
meta ctx 的写入口（获得 / 抽签 / 装备 / 销毁 / 报价 / 效果 / 悬赏 · 预览 no-op）/
meta 派发器（顺序 · 快照 · 预算 · 错误槽 · 预览隔离）/ 干员特质派发与插件 meta 归属 / 内置 ctx 适配器（`IBuiltinMetaCtx`）/
内容模块 ctx 适配器（band / item / garrison / choice / support / victoria / bondAddon 与各自的 gd 视图）/
`Match.js` 构造器的纯装配（选项归一化 · 派生标量 · 六条随机流 · 抽图与禁用抽签 · 布局容量 · 助战 · 共享池）/
`m.public` 增量帧（基线深拷贝 · 逐键 / 逐行 / 逐条补丁 · `gone` · 非 JSON 值拒绝）/ `Match.js` 的整体导入已解锁 /
消息面（单播·广播·toast·ticker·脏标记·私有去重·整帧→增量 keepalive·节流·拒绝降级）/
fdlibm 的 `exp`（与 V8 逐位一致）。

**接下来的候选**（按可对拍性排序）：
1. 视觉层剩余项见文末「未做（按优先级）」。
2. Match 实例装配（建 PlayerState / 挂调度器 / `dispatch*` 与各项 getter、把 `IMatchEffectCtxHost` /
   `IMatchEffectDispatcherHost` 接到 631–633 的适配器，把 636 的消息面挂上 `MatchMessagingState`）——
   它是 `audit.js` 的前置。
3. `audit.js` 的规则审计（包裹阶段转换与几个备战处理器、按阶段记录违规；尚未移植）。
5. `clientCombat.js` / `reports.js` / `unitePhase.js` / `prep.js` / `bossRounds.js` / `match/rehearsal.js`
   **已整份移植**（对应 `MatchClientCombat.cs` / `MatchReports.cs` / `MatchUnitePhase.cs` / `MatchPrep.cs` /
   `MatchBossRounds.cs` / `MatchRehearsal.cs`；分见各文件头）。
6. `bot.js` **已全部移植**（`fieldModel` / `bondPlan` / `buyScoreOf` / `botPickCard` / `refreshValue` / `planLayout` /
   `unitBase` / `pieceValue` / `sellWeakestHand` / `lineupScore` / `chooseLineup` / `sellJunk` / `lineupGain` /
   `levelUp` / `cellTarget` / `slotFree` / `lastPerfect` / `itemTarget` / `arrange` / `applyPlan` / `placeTokens` /
   `buyLoopSteps` / `maybeFreeze` / `useArt` / `equipItems` / `makeHandRoom` / `freeHandSlot` / `resolveTemp` /
   `takeOffers` / `botPrepBegin` / `botPrepEnd` / `botPrep` / `distinctPlans` / `candidateOpts` /
   `createRehearsalJob` / `createDelegatedRehearsalJob` / `createRehearsal` / `rehearse`）。

**批次纪律**（一个模块 / 一组小模块一批）：
1. 读原文件 → 移植到 `src/Stronghold.Sim/Sim/<Name>.cs`；
2. 新 `tools/dump-*.mjs` + `src/Stronghold.Sim.Parity/<Name>Parity.cs`，并注册到 `Program.cs` 与 `tools/parity.ps1`；
3. `tools/parity.ps1` → `PARITY OK`；再跑五门槛；
4. 代码 + dump 一个提交（`port: ...`），HANDOFF 一个提交（`docs: HANDOFF 第 N 批（...）`），
   最后向 memory `topics.md` 追加「### 第 N 批」。

**已知坑**：
- 新建文件前先确认没有同名类（`Notices` 已被 shared/notices 占用 → 用 `NoticeView`）。
- 前端模块顶层依赖缺失的 vendor/preact / `data.js` / `store.js`：用 `tools/detailpanel-stub-loader.mjs`
  + `tools/stub-ui-detailpanel.mjs` 只替换导入（纯函数仍取自原文件），dump 时加 `--experimental-loader`。
- dump 的 canon 数字必须是 `0x…` 位模式（与 C# `Canon` 一致）。
- `Number(null)` = 0 与缺键 undefined 的差别用 `MemberNum` / `ContainsKey` 区分；`??` 与 `||` 分开实现。
- C# 里 `x as List<object> ?? new List<object>()` 必须写成 `(x as List<object>) ?? new List<object>()`。
- 不提交 `unity/Port/Assets/Port/Scenes/Port.unity` / `port-*.png`（gitignore）；git 无全局身份，用
  `git -c user.name="Unity Migration" -c user.email="migration@local" commit`。

## 1. 工程结构

| 路径 | 内容 |
|---|---|
| `src/Stronghold.Sim` | 引擎无关的逐行 C# 移植（server/sim、render/vfx 纯逻辑、ui 纯逻辑） |
| `src/Stronghold.Sim.Parity` | 与 Node dump 逐字节对拍的控制台 |
| `unity/Port` | Unity 2022.3 运行时工程（表现层接线） |
| `reference/app` | 原工程只读副本（gitignore），**一切以它为准**；含 `server/sim`、`server/match`（第 507 批加入）、`shared`、`data`、`public/js` |
| `tools/*.ps1` / `tools/dump-*.mjs` | 门槛脚本与对拍 dump |

## 2. 门槛（提交前必须全绿）

| 门槛 | 命令 | 通过标志 |
|---|---|---|
| sim 对拍 | `tools/parity.ps1` | `PARITY OK` |
| smoke | `tools/unity-smoke.ps1` | `PORT-SMOKE OK hash=e56c9204` |
| play | `tools/unity-play.ps1` | `PORT-PLAY OK hash=d4d2cf9a ... spine=5 birth=2 projFx=56/56 suppressed=64` |
| 3D | `tools/unity-3d.ps1` | `PORT-3D OK ... dome=51 emiss=5768 fade=8 snow=1200 lit=5768 key=3` / `PORT-3D-BATTLE OK ... forms=2 crates=3/1 pen=3/3 alpha<1` / `PORT-PICK OK` |
| VFX | `tools/unity-vfx.ps1` | `PORT-VFX OK` |
| FX（带渲染） | `tools/unity-fx.ps1` | `PORT-FX OK ... st=4 tint=1 gain=9 diss=1 rot=0 op=0 dist=4 distCd=2 simple=1` |

纪律：不提交 `unity/Port/Assets/Port/Scenes/Port.unity`；截图 `port-*.png` 已 gitignore；
提交用 `git -c user.name="Unity Migration" -c user.email="migration@local" commit`；
每批在 topics 追加记录（数据事实 / 改动 / 坑 / 未做）。

## 3. 运行时关键文件（`unity/Port/Assets/Port/Runtime`）

- `PortBattleHost.cs` — 数据装载、棋盘、Battle、30Hz Tick、快照插值、Spine 单位、准备阶段、HUD；
  注入 `FxIndex` / `OfficialFx.index`，提供 `BoneView(id)`、`HitTime(u, anim)`。
  形态（`render/units.js setForm` + `FORMS` / `PackForms.FormsFor`）：`AnimsOf` 把形态的 `roles` 叠在 manifest
  的 `anims` 上，`ApplyForm` 处理 `change` 变更片段、`end` 收尾片段（按 fx 的 `dur − 片段长度` 排期）与 `next`
  落地，`SyncStealthForm` 跟快照的潜行位（`STEALTH_FORMS`，假想敌：骨刺）。
  流形（第 304 批）：`CopyForm`（`copy` fx 的 `{id, src}` → 原干员站位 → Melee / Range）、`AttackForm`
  （`atk` kind 反推 + 阻挡切 combat）、`CombatRoles`（`_formSpec` 的 combat 覆盖 A_Combat / B_Combat）。
  换形态后的原地重摆（第 306 批）：`SyncFormPose`（`spine.js syncFormPose`：攻击按同一打击帧相对位置换剪辑组、
  眩晕 / 基础动作重摆、技能窗口不重摆），`SyncStealthForm`（`STEALTH_FORMS`）切换形态后立刻调用。
  准备阶段的 pen（`render/app.js setPenList`）：每枚预览棋子是敌人骨架的 idle、朝左（`ScaleX = -1`）、
  按 `enemyModelScale` 缩放，位置取 `VfxPen.LayoutPen` 的 X/Y；没有骨架退回敌人图标、再退回色块，
  `SetPenVisible` 让 pen 只在准备阶段可见。
  眩晕 / 冻结（`render/spine.js setBase('stun')` 一族）：`_spineStunned` 是独立 mode（压过技能持姿与攻击窗口），
  `EnterStun` 播 `roles.stun` 的 begin → loop，没有 loop 就 `FreezeSpine`（`timeScale = 0`，`spine.update(0)`）；
  `LeaveStun` 解冻后，眩晕里开始、起手挂起的技能（`_skillBeginPending` + `SkillLoopHeld`，对应 `setSkill` 的前两支）
  补播一次起手，否则回基础动作。倒地没有 Die 片段时按 `die()` 停在 idle 第一帧（`timeScale = 0`），连 idle 都没有也冻住；
  换层 / 重建骨架时把冻结状态重新写回新的 `SkeletonAnimation`。
  攻击落地（`spine.js update` 的 `attack` 支，第 302 批）：`PlayUnitAttack` 只播攻击片段并记 `_attackRest`，
  窗口走完由 `RestAfterAttack` 按**当时**的技能态重算——持姿技能回 `loop`、`hold: true` 回技能休息姿、
  技能自己的 `idle`（`_skillIdle()`）优先、否则播一次 `end`（技能 `end` / `anims.attack.end`）再排基础动作；
  `BaseClipName` 即 `_idleName` / `_baseName`（持姿 `loop`、技能 `idle` 优先、移动优先 `move.loop`）。
  技能切到的攻击片段（`spine.js _attackClip` 的 mode 分支，第 303 批）：`SkillAttackModeOf` 调
  `VfxSkillAttack.SkillAttackMode(index, info/rec/skillIndex)`，敌人 / 召唤物 / 装置 `{preserve}`；
  `Attack` 键用 `anims.attack`（`down` → `attackDown`），别的键有片段就用它（等于技能 `loop` 时算技能角色）。
- `PortFx.cs` — 战斗事件 → 官方特效：全部交给 `VfxWiringRunner`（`atk` / `chain` / `dmg` / `heal` /
  `skill` / `status` / `fx` / `spawn` / `deploy` / `die` / `leak` / `cast`），它画了就不再画程序化那层；
  另留程序化 FxSim（飘字 / 格子弹道 / 地面红环）与受控探针 `SpawnTracked` / `SpawnLine`（冒烟用）。
  部署 / 死亡在官方没有对应特效时退回 `FxSim.Deploy` / `FxSim.Death`（arrivals.js），
  `fx` 事件里带 `consumed: true` 的单位记进 `_consumed`，它们的 `die` 只释放官方特效、不放通用死亡粒子；
  `fx` 的 `official` 原型（`kinds.js` 的 `official`）按 `extra.key` 起一枚官方 prefab：循环 + `important`、
  起在事件点、`holdS`（默认 6 秒）到期由 track 收掉，`id|key` 复用同一枚（第 320 批）；
  全屏叠层两张：`flashScreen` 的色脉冲（`fx/system.js` 的 `tintSprite`，ADD 混合）与 `leak` 的红色暗角
  （`textures.js redVignette` 的 70→182 径向渐变，alpha 0→0.9 线性；第 321 批）；
  `layer` / `bounty` 事件走 `FxPops`（同一羁绊 0.8 秒内的层数合并成一条，最多 12 条，40px 上浮 / 淡入淡出）。
- `PortFxWiring.cs` — `PortWiringOfx`（`IWiringOfx`：时刻 / 定时器 / 索引 / prefab 表 / spawn / track）
  与 `PortWiringHandle`（`IWiringHandle` ↔ `FxEffect` 字段），以及客户端帧 ⇄ Unity 帧的坐标 / 四元数换算。
- `PortFxIndex.cs` — 读 `local/fx/index.json`：`AttackRows`（方向槽位 / onlyOnce / hook）、
  `TargetRows`、`GenericHit`、`DieKey`、`BirthKey`、`Projectile*`、`Skin`。
- `PortFxOfficialView.cs` — prefab 的 quad/mesh/strip 绘制；材质按 prefab 的混合 / 深度 / 剔除 / 通道
  （`Port/FxBasic`）；**坐标系边界**：Sim 的几何是客户端战斗帧 `(col−10, row−9, −height)`，这里写顶点时统一换成
  渲染帧 `(col, height, row)`（`RenderOf` / `DirOf` / `ClientOf`，第 298 批）；
  CPU 烘焙 `_MainTex_ST` / tint / 家族 ×2 / `_Opacity` / UV 旋转 / 滚动；
  Dissolve 五族（AB·Add / UVTween / VertexColor Major / Double / CustomData）用第二个 UV 通道 +
  `MaterialPropertyBlock`（`_EnableDissolve` / `_Amount` / `_BorderWidth` / 两张蒙版贴图）；
  Disturb Origin / Anchor（`_Family` 1/2）在片元里按**原始 UV** 重采样（扭曲要逐像素查图），
  `_MainTex_ST` / `_DisturTex_ST` / 锚点 / 强度 / `_UVTween` / 权重图 / 锚点自带的溶解都走属性块；
  Disturb(CustomData) / Ram Disturb(CustomData)（`_Family` 3/4）再叠四路 UV 的旋转 + 滚动、
  `_DisturbTex` / `_WeightTex` / `_RamTex`、通道与 `_PremultiplyAlpha`，自定义顶点流从
  `mesh.SetUVs(3)` / `SetUVs(4)`（`t0.xy+t1.xy` / `t1.zw+t2.xy`，来自 `FrameData` 的 27 / 30 步长）；
  Ram / Mask / Rim Texture / Rim Tint / Flipbook / Multiply（`_Family` 5…10，Rim 用世界法线与相机方向，
  quad 的法线取两条边的叉积）；
  `OrientOf` / `RotateOf` / `SpawnPosOf` / `MountPosOf` / `SpawnOriented` / 跟随用的 `MountAt`。
- `PortFxLibrary.cs`、`PortSpine.cs`（含 `PortSpineBoneView`，打击帧采样；`PlanAttack` / `PlanWindUp`
  是 spine.js `attack()` / `windUpPlan` 的纯函数移植）、
  `PortProjectileMath.cs`（抛物弧 / 摆动 / 种子）、`PortAssets.cs`、`PortHud.cs`、`PortBoard3D.cs`
  （棋盘材质是 `Port/BoardLit`，逐项对 materials.js 的 boardMaterial / glassMaterial / decalMaterial / pipeMaterial：
  主题图集 × 顶点色 AO / tint、法线 / 粗糙度 / 自发光图、半球光 + 主光（mood 的 keyIntensity，天镜阁夹到 3.0）、
  线性雾 17/36、`SetFocus` 的视野矩形压暗、woodTint、玻璃窗格的天空反射、
  `environmentMap` 的解析环境高光（镜面 IBL 的近似）+ 设备贴片的 `atlas.commonM` 金属度（蓝通道）、
  主光阴影贴图（`KeyLight3D` + ForwardBase 的 `UNITY_SHADOW_ATTENUATION`，`ShadowCaster` pass 只给投射面）；
  `PortBoardLit` 登记 lit 材质。
  另有主题天空球 `bgMesh`、岛缘渐隐 `atlas.fade` + 灰白霭（`Port/BoardFade`）、
  主题飘雪 `snow`：1200 片点精灵，下落 / 摆动在 `Port/BoardSnow` 顶点着色器里按 `_TimeY` 算；
  地形覆盖层 `Port/BoardTerrain`（水 / 沼泽 / 活性源石 / 毒雾，`PortTerrainFlow` 每帧喂 `_TimeY`）；
  门 / 终点盒是 `map/fx` prefab 的官方网格 + `Port/BoardGate`（`PortGatePulse` 喂 2 秒 `_Alpha` 曲线），
  场边青色光带是 `Port/BoardGlow` + 离线 `dashTexture`；装置是 `BuildDevices`：箱子 / 土堆 / 灌木用
  `pCube2`（或 `boxData`）的盒投影（棋盘 lit 材质）、吹风用官方 `S_wild_wind_device` + unlit `TX_wind_device`、
  射击台用官方 `trap_1106_achplat` + `Port/BoardTrap`（`_Ambient` / `_Diffuse` 取 `mesh/trap_110/materials.json`）；
  漏怪时 `PortFx` 把事件转给 `PortBattleHost.BoardLeakFlash`，取战斗区里最近的 'E' 格 → `PortGatePulse.Flash`
  （终点盒共享一条 1.2 秒的 `_Flash`，与 JS `render()` 的两个 gateEnd 材质一致）；
  编辑器摆件 `BuildDecor`：`VfxBoardDecor` 的四个桶分别用棋盘 lit / 主题木板 / 纯色 unlit（0xffa24e / 0xdfe6ee））。
  `CreateDeviceBox` / `CreateTurretHead` / `SpecOf` 是战斗装置单位的盒子（tiles.js `DEVICE_BOX` / `deviceBoxOf`
  的 0.84×0.74 箱子、0.72×0.34 炮台、0.94 射击台、0.86 吹风、0.7×0.36 通用）：盒投影到主题图集的
  crateTop / crateSide + 棋盘 lit 材质，炮台头是顶点色 unlit 的穹顶 + 可转炮管 + 炮口（0xff5a4a / 0xffd27a）。
  `BuildDevices` 把开战矩形内的静态箱子单独一网（`LastBattleCrates`），开战时由宿主隐藏。
- `PortPluginFx.cs` — 作者插件特效的 Unity 层：`PortPluginBoard`（翻页精灵：面向相机的四边形，屏幕像素位置用
  `ProjCamera.Unproject` 反算回棋盘、尺寸按 `ScaleAt` 换成格）、`PortPluginOfx`（prefab 类插件交给
  `PortFxOfficialView`）、`PortPluginAssets`（清单取数据表 `pluginFx`），驱动已移植的 `VfxPluginPlayer`。

## 4. 当前状态

**已完成**：sim 全量移植 + parity；Unity 棋盘 / 单位 / Spine / HUD / 准备阶段 / 音频 / 主题
（含主题天空球、岛缘渐隐 + 灰白霭、飘雪）；
棋盘是 `Port/BoardLit` 的 lit 材质：主图 × 顶点色（布局烘焙的 AO / tint）、法线图（屏幕导数搭 TBN，网格无切线流）、
粗糙度图绿通道、自发光图（×0.25；设备贴片 ×0.559 且 alpha test 0.408）、半球光（mood 的 hemiSky/hemiGround ×0.6）+
主光（mood 的 keyIntensity，天镜阁按 `THEME_KEY_CAP` 夹到 3.0）、sheen、线性雾（17/36，只作用棋盘）、
`uFocus` / `uFocusDim` 的聚光压暗（`PortBoard3D.SetFocus` ↔ JS `BoardScene.setFocus`，默认 dim=1）、
木板整图 + `woodTint`（10,8,6 线性增益）、玻璃格的天空反射窗格、围栏钢管的纯色；
主题 mood 的 `bgColor` 也作用在天空球与地面底图上；
地形覆盖层是 JS `_buildTerrain` 的四套 `ShaderMaterial`（`Port/BoardTerrain`）：水面（两层水面法线滚动 + 焦散 +
菲涅尔高光，`WATER_DEFAULTS`）、沼泽（两层云噪声 + 冒泡 + 四边渐隐）、活性源石（结壳 / 脉络 / 晶体 / 脉冲）、
毒雾（每格两张交叉竖卡），高度用 JS 的绝对 z、世界坐标噪声与贴图按 Repeat 平铺、`PortTerrainFlow` 喂 `_TimeY`；
地块动画精灵（`tiles.js _buildAnim`）：`g` 烟雾 ×2 / `d` 海面 / `i` 感染 / `m` 沼泽 ×2 / `I`·`O` 传送 /
`S` 门 / `E` 终点，`rng(4242)` 的相位与偏移、屏幕像素尺寸按 `ScaleAt` 换世界单位，`PortBoardAnim` 每帧按
`_clock` 摆位置 / 缩放 / 透明度（加色，烟雾普通混合）；
门 / 终点盒用 `map/fx` prefab 的官方网格（Start_down / Start_up / Start_back / Start_down1 / Start_up1，
`Start_back` 取 parent = `[opt]start_box` 的那份；`objToBoard(0.01)` + `rot=2` 的 90° 圈，`z+0.503`），
材质 `Port/BoardGate` 复刻 `gateMaterial`（2·tint·tex、Additive / AlphaBlend 两种混合），
`PortGatePulse` 按 `gatePulse` 的 smoothstep 曲线喂 `_TintColor.a`（起点 0.134↔0.229、终点 0.16↔0.097）；
门 / 终点格再叠一层线框盒（`tiles.js _drawBoxes` / `drawWireBox`，`PortBoardBoxes`）：0.96×0.96×0.92 的
透明前 / 顶面 + 暗棱线 + 亮前 / 顶棱线 + 顶面 3.2lw 描边 + 四角白刻度 + 正面警告三角（含 `!`），
脉冲 gate `0.62+0.38·(0.5+0.5 sin 3.4t+c)` / objective `0.75+0.25·(0.5+0.5 sin 2.1t)`，漏怪闪光只染对应格
（`PortGatePulse.FlashAt`）并把颜色混向门红、脉冲 +flash·0.6；棱线按相机方向张开成 ribbon，
线宽按该点的 px/格 换算（`max(1.2, s·0.028)` px，s 按 `SetViewport` 的设计高度归一）；
部署高亮按 `tiles.js HL_STYLES.legal`（0x3ce08c fill .26 line .9）；范围预览分两种来源：
准备阶段跟手牌 / 悬停格用 `ui/facingWheel.js FACING_STYLE`（0xff9c33 fill .36 line 1.0），
选中单位 / 详情卡片用 `screens/game/marks.js SEL_RANGE`（0xff9c33 fill .30 line .95）（第 339 批）；
内缩 0.05 并在每格四边描边（`max(1.5, s·0.035)` px）；
3D 棋盘一次建出地图的全部分区、由相机取景决定看到哪一块（JS 的 `boardArea` / `bandFor` 只是少建几何，
可见结果一致；官方场景包的具名组已按取景种类过滤，第 338 批）；
场边青色光带按 `_buildEdges` 的 0.085 宽贴地条 + `glowMaterial`（`Port/BoardGlow`、离线 dash 贴图、additive）；
装置按 `_buildDevices`：箱子 / 炮台 / 土堆 / 灌木是 `pCube2`（缺资源时 `boxData`）的盒 + `boxProjectUV`
（crateTop / crateSide / mech / graySide），用棋盘 lit 材质；吹风是官方 `S_wild_wind_device` + unlit `TX_wind_device`
（`DIR_TURNS` 的四分之一圈、抬高 0.078），rangeTiles 上另有气流 streaks（`tiles.js _drawFlow`：每格 3 条
0.022×0.28 的贴地短线，`PortBoardFlow` 按 `_clock` 每帧重算位置与 0.32·sin 的加色透明度）；射击台是官方
`trap_1106_achplat` + `Port/BoardTrap`
（显示值的 albedo × (_Ambient + _Diffuse·N·L)，参数取 `mesh/trap_110/materials.json`）；
漏怪闪光按 `leakFlash` + `flashObjective`：`leak` 事件里拿漏怪单位坐标，在战斗区（`Battle.rect`，为空时整张图）
找最近的 'E' 格，给终点盒推一条 1.2 秒的 `_Flash`（`PortGatePulse.Tick` 推进，最多 8 条取最大值）；
漏怪单位本身不播 Die：`render/app.js` 的 `leak` 分支只写 `v.dying = v.dieDur = 0.25`，端口按
`Unit.removeReason == "leak"` 走 `VANISH_FADE` 的 0.25 秒淡出、模型停在当前剪辑（第 307 批）；
离开快照的活单位（`hidden` / 未上场）同样走 0.25 秒淡出，回场重新淡入（`syncBattle` 的 left the snapshot，第 308 批）；
漏怪同时推一次全屏红幕（`fx.leak` 的 `vigT = 0.9`，alpha 按 `sin(vigT/0.9·π)·0.55`，第 310 批）；
编辑器摆件按 `scene.js` 557-569：`VfxBoardDecor.BuildDecor(stage.decor)` 的 board 桶用棋盘 lit 材质、
wood 桶用主题木板图（含 woodTint）、glow / mark 用纯色 unlit（0xffa24e / 0xdfe6ee）；
**3D 战斗里的装置单位**（units.js `DeviceView`）按 `deviceBoxOf` 的 spec 画真实盒（棋盘 lit 材质 + 主题
crateTop / crateSide；缩放 = `0.6+0.4k` / `k`），棋子色块与头像藏掉、血条抬到 `spec.height + 0.35`；
炮台再挂 3D 头（穹顶 + 炮管 + 炮口，`atk` 事件转向目标并闪一下），受击抖 0.2 秒，死亡 0.45 秒收缩 +
`crateBreak` 碎屑（`FxSim.CrateBreak`）；开战矩形内的静态箱子由 `_rebuildCrates` 等价物隐藏（`LastBattleCrates`；
冒烟用 act1autochess_m01 的 3 个箱子验证：静态副本隐藏、装置单位盒 3 个）；
程序化部署 / 死亡按 `render/app/info.js` 的 `showsDeathFx` 门控：官方出生 / 死亡特效没画时才放
`FxSim.Deploy`（光柱 + 地面环 + 小点）/ `FxSim.Death`（12 颗碎屑 + 黑烟），`consumed` 的召唤物与强退干员只释放官方特效；
羁绊层数 / 赏金金币按 `render/app.js` 的 `layer` / `bounty` → `fx.pop`（`FxPops`，同羁绊 0.8 秒合并、最多 12 条）；
敌人形态按 `render/units.js` 的 `setForm`：`formsFor(FORMS, spine)` 里有的形态换一套剪辑组（掠海漂移体的爬行
`*_02`、转译基底的三种、余烬 / 重生 / 替身），`change` 先播一次变更片段、`end` 在 `dur` 前收尾并落到 `next`，
`leave` 是回到 manifest 剪辑组的过渡，未知形态不改视图；
准备阶段 pen 的预览棋子按 `setPenList` 用敌人骨架的 idle 画（朝左、不画血条、`fadeIn = 0`），
位置含同格聚簇与种子抖动，战斗相机下整层隐藏（`SetPenVisible`）；
单位透明度按 `units.js` 的 alpha 链：出场淡入 0→1（4/s）、死亡窗口 = `clamp(Die 片段, 0.35…8) + 0.55` 秒、
最后 0.55 秒按剩余时间淡到 0；整条 HUD（血条 / SP / 小牌 / 狼影 / 金币 / 能量 / 元素 / 弹药 / 状态图标）按
`hud.alpha = down ? fadeIn : dying > 0 ? 0 : alpha` 在死亡窗口里全透明（第 313 批）、潜行位 ×0.45；
骨架走 `Spine/Skeleton Tint` 材质 + 每个 `MeshRenderer` 的属性块（`_Color.a`，默认 (1,1,1,1) 与普通骨架等价）；
倒地（`b.snap` 的 `down` → `setDown`）的干员留在场上：Die 停在最后一帧、转到 body 格、alpha 0.92 + 灰 tint
（`DOWN_LOOK`），头顶一个重新部署环（径向渐变的暗底 + 暗边轨道 + 按状态染色的进度弧——弧自带黑色描边，环心是
剩余秒数 `ceil(left − 1e-6)` 或 `DP` / `!`，第 323 批）；
朝上的干员倒地时按 `_wantsBack` 换层：Back 有 Die 就留在 Back，否则换到 Front 再播倒地；
推拉（`fx` 的 `displace` → `units.js slideTo`）：从画到的旧位置滑到目标格，`v0 = 2D/T`、`a = v0/T` 匀速减速，
目标快照还没进渲染时钟前先钉在原格（最多 0.5 秒），`keepFacing` 的推拉保持被打之前的方向；
飞行单位（`motion == "FLY"`）悬浮 1.3 格（`FLY_HOVER`，按 6/s 缓动；Die 片段播完的淡出尾巴里才开始落地，倒地时直接落地）；
脚底高度 `z` 走 `units.js` 的 `gz = isEnemy ? 0 : groundZ(格)`：我方 / 召唤物踩地块顶面、敌人恒在路面 0，
换格按 12/s 缓动（首次同步与倒地落位直接贴上）；
每个单位脚下有一张贴地的软边椭圆影子（boss 1.6 格、其它 0.95 格，`0.5 × alpha`；飞行敌人的影子按 `shadowZ`
贴着飞越地块的顶面、同样 12/s，非飞行单位跟脚底同高）；
血条左侧一张 0.19 格高的阶级小牌（`tier chip`：暗色 / 金色圆角底 + 罗马数字；干员看 chess 的 tier / `isGolden`，
敌人按 rank：BOSS 3 / ELITE 2 / 其它 1；只在活着时显示，alpha 跟着根透明度）；
血条尺寸按 `UNIT.barWidth` / `bossBarWidth`（常规 0.64 格、Boss 2.2 格，高 0.075 / 0.12 格），
敌人满血不画血条（Boss 例外）、`NO_HP_BAR` 的召唤物整条不画；护盾是整幅宽的一条细蓝条（贴在血条**下沿** 1px，
第 326 批），跟着血条一起隐藏；
模型 tint 跟着状态走（倒地灰 `#b4b4b4`、冻结 `#9fd4ff`、寒冷 `#cfe6ff`），受到 `dmg` 时 `flash = 1`
并把 tint 混向 `#ff8a80`（按 6/s 衰减，约 0.17 秒）；色块 / 头像走另一条 `fallback.tint`（白底混红、用未乘 0.8 的
`flash`、寒冷不染、倒地灰优先，第 324 批）；
本体只在本地客户端的敌人（`assets.json` 的 `spineAliasOf`，如 `enemy_1305_mhslim*` → 源石虫骨架）
用替身骨架，并乘自己的暖色（`ALIAS_TINT`：`#ffc48a` / `#ff9070`）；资源树里有本地模型时优先本地；
骨架首次挂上时按 `swapT`（5/s）交叉淡入：色块 / 头像淡出并在 1/5 秒后隐藏，骨架 `_Color.a` 同步淡入；
血条下方是 SP 条（`_updateHud` 的 SP 段：`sp / spMax`；有 `ammo` 行时换成弹匣——黄色、按发数画分隔线；
技能中琥珀色、满格金色并叠一层 `0.55 + 0.35·sin(6t)` 的加色光晕）；
血条本身带受伤残影（`hpGhost`：掉血时钉在旧血量、按 `0.9·maxHp/秒` 回落）与负血池
（`negFill`：我执的溢出伤害画一条红条）；我方血量低于 30% 时填充色换成 `hpAllyLow`（琥珀），敌人恒 `hpEnemy`（第 316 批）；
被阻挡的敌人脚下画一枚橙色箭头（`blockIcon`：按绘制朝向偏 ±0.34 格、离地 0.04 格、朝向为负时镜像）；
攻击起手时敌人按目标方向翻面（`onAttack` 的 `visFacing`），没有骨架的棋子另有 `sin(lunge·π)·0.12` 格的
攻击前冲并按 5/s 衰减（第 309 批）；
血条上方最多 4 枚状态图标（`_iconKeys`：冻结 / 眩晕 / 睡眠 / 寒冷 / 无敌 / 潜行按标志位优先，
再按 `status` 事件的加入顺序补；图标是 `textures.js` `drawStatusIcon` 的 23 种矢量重画，见 `PortStatusIcons.cs`）；
再下面是元素量表（`_updateElementBar`：最左一枚元素圆盘（敌人 ×0.8），右边到血条右端一条回填条——
平时白色、长度 = 1 − 元素值；爆发冷却中条按元素 `tint` 回填、圆盘 alpha 0.45…1 脉动）；
量表的上一行是狼影 pips（`_updateWolfPips`，快照 `wolves` = `[left, max]`：一排 45° 菱形，前 `left` 枚冷白、
其余 0.25 alpha，暗底比亮面大 2px；元素量表按这一行的高度下移）；
狼影上方还有金币行（`_updateCoins`，快照 `coins` = `[n, max]`：10px 金币图标 + `n/max` 金色数字，
TextMesh 写在图标右侧；元素量表再让开这一行）；
设置「显示弹药与能量数量」（`ammoEnergyCount`，默认关）打开时，弹匣条下方多一行居中的 `left/max`，
金币行下面再多一行紫色能量球 + `n/max`（`_updateAmmoCount` / `_updateEnergy`），元素量表继续下移；
离开 down 列表又没复活时只走 0.55 秒淡出；
Spine 普攻按 `attack()` 的时间线播放（从打击帧起播、`ts = loopDur/interval` 夹 0.35…4、
站台窗口 = 片段剩余 / ts；敌人与声明 `anims.clipPerAttack` 的干员从第 0 帧整遍播，节奏比片段短才加速；
技能持姿时优先用技能自己的打击片段 `<prefix>_Attack`，循环自带打击帧就用循环，纯持姿不重拉）；
敌方模型的官方比例（`enemies.json modelScale` 125 条 / `modelScaleY` 2 条 / `mirrorX` 1 条）接进骨架
localScale、骨骼挂点（`PortSpineBoneView` 的 kx/ky）与血条高度（`headTilesForUnit`）；
官方特效的装载、三种几何、材质 ST/tint/×2/混合深度、**全部材质家族**（basic / legacy / Dissolve 五族 /
Disturb 四族 + 自定义顶点流 / Ram / Mask / Rim Texture / Rim Tint / Flipbook / Multiply）；
**插件特效的 Unity 层**（翻页精灵 + prefab 两条路，事件顺序与 `render/app.js` 一致）；
**接线本体已是移植后的 `VfxWiringRunner`**
（wiring.js 的 FxWiring：攻击行 / 目标行 / 命中行 / 弹道飞行（抛物弧 / 摆动 / 回环 / 计时弹）/ 连锁 /
出生 / 死亡 / 状态循环 / `stick` / FollowDirection / PauseEffectIf / 串接，外加 **SkillFx 的技能起手-循环-结束、
天赋 `TalentFx` 的部署与触发、浮游单元 `FunnelFx`、余 S3 火墙**）；冒烟断言约 90 条。

**未做（按优先级）**
1. 棋盘主题剩余：`props` 摆件与 `bgScene` 远景**都已落地**（第 497 / 498 批：`props/skymirror` 41 件真模型、
   `mesh/skymirror_scene` 两件远景网格；官方 stage 数据里 `decor` 为空，摆件只在作者面出现）；
   lit 材质的近似：官方主光的**阴影贴图**已接（`Port/BoardLit` 的 ForwardBase + `ShadowCaster` pass、
   `KeyLight3D` 软阴影，棋盘 / 木板 / 玻璃 / 钢管 / 装置投影，贴片不投；JS 的 2048 / radius 3 / bias 用
   Unity 的 `shadowResolution` / 软阴影 / bias 近似）；**岛在远景地面上的捕影板已核对为不可落地**：
   端口没有 JS 那块 `B.z = −8` 的远景平面（默认主题的底图贴在棋盘脚下），而且透明捕影板在 Unity 里
   拿不到 `SHADOWS_SCREEN` 变体（实测 `_Opacity = 1` 的探针 0 像素、阴影值恒 1；`receiveShadows = true`、
   `shadowDistance 150`、主光 Soft 都已确认），所以没有保留这块几何；低画质由 `PortBoard3D.SetShadows` 关主光阴影（第 328 批）；
   远景地面（`B.z = −8` 的 `pPlane1` + `bgScale` + 镜像重复 + 雾）已按 JS 落地（第 333 批），
   只有它上面的**透明捕影板**没做（Unity 拿不到 `SHADOWS_SCREEN` 变体，理由见上）；
   环境反射已是真正的 PMREM（第 505 批 `PortEnvProbe`：equirect → 9 级 GGX 预过滤 mip 链，着色器按粗糙度取 lod
   + `envBRDFApprox`），漫射项也已补上（第 506 批的 32×16 余弦加权 irradiance 探针，
   `irradiance × albedo × (1 − metal)`）；同时修了 `roughness = 标量 × roughnessMap.g`（第 506 批）；
   雾作用在棋盘与远景地面上，雾色按主题 `mood.fog`（第 501 批补上远景地面的雾色，此前吃的是默认主题的 0x0c1114）；
   主题背景球保留主题底图（JS 里它在 fog far=36 之外会整片变成雾色，端口按底图画，有意保留）
2. 官方场景包：解析 / 分桶 / `Port/BoardScene` / 水面 / 宿主换场景 / 装置主光 / `setStage` 的台板·感染·水面分支
   都已落地（第 329–334 批）；分组可见性按取景种类（`boardArea`：prep / normal / unite / boss，第 338 批），
   开战换场时重建 `SceneMeshes` 子节点。
   `sceneMaterial` 的 PBS 分支（法线 / 金属光滑度 / `sceneEnvTexture` 环境立方图）**没有数据**：
   资源树里 11 张 stage 的 scene.json 都只有 `map`，没有 `normalMap` / `glossMap` / `emissionMap` / `env`，
   也没出现 `_EMISSION` 材质，所以这条分支不可达（真出现时再补）；
   `sceneWaterDecalMaterial`（DynamicWaterTile 平台贴花）不在棋盘路径上；
   本工程的场景水面无 env，天空项走 `WATER_TUNING` 的渐变、增益用无 env 档
3. 装置：箱子没有本地模型（`trap_1105_accrate` 不在 `local-assets` 清单里），所以用 `pCube2` / `boxData` 的盒投影；
   战斗装置单位的盒子同样用 `boxData` + 图集面（没有 client crate 模型），碎裂时 0.45 秒收缩 + 换
   `Port/BoardLitFade` 按 `k` 淡出（`units.js` 的 `box.update(..., { alpha: k })`；这个变体只保留
   「主题图集 × 顶点色 × `_Color`」，没有 lit 的光照 / 雾，0.45 秒的收缩里看不出来），
   炮台头是 3D 近似（JS 是屏幕空间 Graphics 的椭圆 + 线）
4. `fx.promote`（合成晋升的金色光柱 / 冲击环）：**表现逻辑已移植**（第 494 批 `FxSim.Promote`，对拍覆盖）。
   还差的只是调用点：本工程的合成是本地商店合并（`TryMergeCopy`），精锐直接进手牌、不消耗已部署副本，
   也就没有可传的世界坐标；若将来支持「消耗已部署副本 → 精锐落在原格」（PRTS 卫戍协议口径），
   在那一刻用精锐的棋盘位调 `Promote` 即可
5. 插件特效的**装载**：`VfxPluginLibrary.PreparePluginFx` 已移植，但它的输入是插件**文档**（`writes` / `visual.overlays`
   里的 `at: ["fx", id]`），本工程的 `PortWorkshop` 只读内容包（`pack.json` + `chess.json` 这类），没有文档流水线，
   所以清单只能从数据表 `pluginFx` 取；要接得先补插件文档的装载（属于工坊作者面，不在表现层）
6. Spine：token 朝向与尺寸**已实机确认**（冒烟里 `SpawnToken` 一个 `token_10000_silent_healrb`：走
   `/assets/spine/token/<id>` 的单层 front、`localScale = WORLD_SCALE / 0.58`、有骨架子物体；日志 `token=0.54`）
7. 伤害数字的字体：JS 用 PIXI BitmapFont（Bender / Oxanium / Rajdhani，44px、渐变填充、7px 描边 + 阴影，
   `fx/fonts.js`，规格已由第 493 批移植）。字体文件在完整原工程 `app/public/fonts/`（`reference/app` 过滤副本没有，
   所以此前的记录说「不在资源树里」）；**已落地**（第 499 批）：`bender-regular.otf` 作为 Font 资源导入，
   `PortDmgText` 按 DMG_STYLE 做渐变填充 / 8 向描边 / 阴影，几何用 `Font.GetCharacterInfo` 的 44px 度量；
   与 PIXI 的差异只剩 `measureText` 的亚像素行宽（布局仍以 `FxNumbers` 的 24×0.95 行盒为准）
8. 屏幕弹出（`fx.pop`）的图标：羁绊用 `assets.bonds[bondId]`（`/assets/bond/<id>.png`，资源树里有），
   赏金用 `fx.tex.coin`（端口复用手牌金币行的程序化金币）；图标按长边 46px、tint 一起乘，标签左端在图标右侧
   26px（第 502 批起无图标也右移 26px，与 JS 一致）。光晕用 fxAtlas 的 `glow` 帧 × 0.9（115px，随容器缩放）
   + `Port/Additive`；标签是 `BitmapText(DMG_STYLE.heal, 26px)`，第 502 批改成 Bender 字体网格，
   tint 是金币色（`COLORS.gold`）时文字 `0xffe066`、其余纯白（tint 乘整条字形，含描边，与 JS 一致）。
   上浮 40px / 出生 15% 淡入放大 / 尾段淡出的逐帧几何已并入 `fxsim` 对拍（第 340 批）；
   浮动标签（`fx/numbers.js` 的 `numberAt`，'!' / '+n'）同样走 Bender 网格并带 `tint`（第 502 批）。
9. 已修（第 306 批）：`syncFormPose`（换形态后的原地重摆）。之前只在换 `change` 片段时重播基础动作，
   攻击 / 眩晕中的单位会停在旧剪辑组的姿态上一段时间。现在与 `spine.js` 一致：攻击按「同一打击帧相对位置」
   换到新剪辑组并重算站台窗口、眩晕按新剪辑组的 `stun` / 基础动作重摆（冻结保持）、基础动作直接重放；
   潜行形态（`STEALTH_FORMS`）切换后立刻调用。流形（`token_10030_mlyss_wtrman`）见第 304 / 305 批。
10. 倒地表现：环心文字用 Bender 的 `TextMesh`（第 500 批换成与 JS `DOWN_LABEL_STYLE` 同族的字体），字号按
    「环直径 × 0.44」对齐（冒烟量 bounds 回归）。`dimmed`（0.35）在客户端里只被置回 false，是死路径。
    滑行的起滑时刻：JS 用 `syncBattle` 前瞻扫事件队列拿到「目标快照的游戏时间」，本工程在 fx 事件消费时取
    `Battle.time`、等渲染时钟追上它再滑（同一套时序，少一次前瞻扫描）。
11. 元素量表：圆盘的官方字形（神经靶心 / 侵蚀水滴 + 浪 / 灼燃火焰（内焰 destination-out 挖空）/ 凋亡眼形）
    已按 `textures.js drawElementGlyph` 的 canvas 路径逐点重画（贝塞尔 / 圆弧折线 + 距离描边 + 3×3 超采样填充，
    64×64 单元、内圈 20.5 裁剪、亮边 / 暗边后叠），敌人盘按 `discEnemy` 保持纯色；剩下的是光栅化本身的
    抗锯齿差异（canvas 的 AA 与这里的覆盖率近似）。
12. HUD 的其余行：金币行的图标已按 `textures.js` FX_DRAW.coin 重画（48²，金盘 r20 + 偏移 (−4,−4) 的亮盘 r11 +
    深金 `$`），`n/max` 用 Bender 的 `TextMesh`（第 500 批；3px 深色描边用 8 向副本近似，第 294 批）；
    弹药计数 / 能量行同样用 `TextMesh` + 同样的描边与字体，能量球按 FX_DRAW.orb 重画（64² 白色径向，
    用时乘 `COLORS.energy`）。
13. SP 条：满技力光晕已按 FX_DRAW.glow 重画（128²，alpha 1 → 0.6 @ 0.25 → 0）配 `Port/Additive`，
    与官方逐 stop 一致；`spOverride`（包侧面板 `setSpBar({ tint, fill })` 的整条替换，Fever 共用条）
    已按 `units.js` 的 SP 段实现（第 339 批）：有限的 `fill` 接管分数（缺省按 1）、有限的 `tint`（0xRRGGBB）
    接管填充色、替换期间不亮满技力光晕、`SetSpBar(id, null)` 恢复；端口还没有面板调用方（工坊面板流水线未装）。
14. HUD 各行的水平起点都按血条左缘 `x0` 算；1px 已改为按**该单位处**的 `s` 换算
    （`HUD_PX = 1/(s·0.58)`，2D 正交用设计值 0.034），像素夹 `clamp(s·k, min, max)` 与血条尺寸都已逐项对齐
    （第 280–287 批）。血条底 / SP 条底的 `x0 − 1` 已核对为等价：JS 的 bar 精灵锚点是 `(0, 0.5)`，
    `x0 − 1` + 宽 `bw + 2` 与端口「中心对齐 + 两侧各 1px」完全重合，不需要改。
15. 状态图标：23 种图标全部按 `drawStatusIcon` 的圆盘 / 颜色 / 图形重画，但曲线与文字是近似
    （睡眠的 `Zz`、恐惧的 `!` 用笔画，火焰用多边形近似两段二次曲线）；图标行的状态表来自 `status` 事件
    （`PortFx.TrackStatusKey`，`skill` / 沉默中的折射按 JS 规则跳过），单位死亡时清空；
    图标行比 JS 晚一帧（事件在 `SyncUnits` 之后才消费）。
16. 血条的尺寸 / 可见性已按 `UNIT.bar*` 对齐，尺寸按该单位的 s 每帧重算（`clamp(s·barWidth, 24, 96)`、
    Boss `clamp(s·2.2, 24, 260)` / `clamp(s·0.12, 3, 12)`，第 281 批）；装置血条是单独一套
    （`clamp(s·0.7, 24, 90)` / `clamp(s·0.06, 3, 6)`、只在掉血后画，第 287 批）。旧的「控制状态小点」已删除
    （状态图标行取代它）。
17. 朝向楔形（`facingArrow`）：位置 / 旋转 / `along` 在 3D 机位下按 JS 的两次 `cam.project` 取（`UP` / `DOWN` 会被
    压短），2D 俯视直接用棋盘方向（正交投影，两者等价）；`sy≠0` 才不压扁（横向方向垂直轴 ×0.8）、alpha 0.9。
    准备阶段的 `_showFacing` 分支不适用（端口准备棋子不是世界单位，只有 `kind == "op"` 上场的干员才画）。
18. 精英光环（`aura`）：贴图 / 尺寸 / 锚点 / 加色混合 / `0.35 + 0.12·sin` 的呼吸都按 JS，只有相位 `bob`
    在 JS 里是每个视图的随机数，端口用 `单位 id × 0.7` 的确定相位（同屏不同单位的呼吸仍然错开）。
19. 粒子帧：`soft` / `dot` / `ring` / `plus` / `shard` / `spark` / `hex` / `chevron` / `glow` / `orb` /
    `streak`（128×32 锥形软带 + 白芯 + 左端渐隐）/ `pillar`（64×256 横向三角柱 + 顶部挖空）/ `slash`（128×64
    双椭圆月牙 + 3px 亮边）/ `muzzle`（64² 枪口锥 + 热核）/ `tracer`（128×32 辉光带 + 白芯 + 亮头）/
    `shock`（128² 锐环 + 内侧余波）/ `reticle`（128² 外圈 r36 / 内圈 r27、轴向刻度、四角括号、中心点）/
    `boomerang`（64² 两段弯臂 + 2.5px 描边）/ `flare`（128² 热核 + 4 条 60×5 长芒 + 4 条 30×3 短芒）/
    `smoke`（128²，`rng(77)` 的 14 团径向烟）已按 `textures.js` FX_DRAW 的 stop / 多边形 / 描边逐像素重画
    （`coin` 粒子直接用金币贴图），粒子像素 = 帧宽高 × scale（`FxFrames`），矩形帧按 `rect / ppu` 归一；
    光束 / 连线 / 火舌是**实心三角带**（第 295 批，对齐 PIXI Graphics 的 `lineStyle`：三层描边、折线顶点法线取
    相邻两段的平均做斜接转折、半宽按该点处的像素/格换算；火舌每段单独一条平头四边形，与 JS 每段各自
    `moveTo`/`lineTo` 一致），剩下的差异只有图形光栅化的抗锯齿；`square` / `bolt` 帧没有对应粒子，未建。
20. 弹道表现：`_muzzle`（tracer 的锥形枪口火 + 光晕；shell / orb 只有光晕、shell 再补一团烟）与回环的
    `_catch` flare 已按 projectiles.js 移植，只在 `rich` 时放（官方特效接管攻击时不出，与 JS 的
    `drew` 分支一致）；粒子锚点 `anchorX` / `ay` 现在参与摆放（PIXI 绕锚点旋转），横向拖影 `anchorX = 1`、
    光柱 `ay = 1` 因此归位；薄弹拖尾用 `tracer` 帧，回环核心用 `boomerang` 帧（跟着 `pr.spin` 旋转），
    锁环用 `reticle` 帧（JS `_lock` 的贴图）。
21. Boss 血条抖动（`units.js` sync 的 `shake = 0.25` + `_updateHud` 的 `sx`）：触发条件（快照 HP 比上一次
    同步低 ≥ 0.5 且 `isBoss`）、`0.25` 秒衰减、`sin(t·90)·shake·10` 的像素幅度都按 JS；血条 / 负血池 /
    护盾 / SP 条 / 小牌 / 狼影 / 金币 / 能量 / 元素 / 弹药计数整行随动，状态图标行与脚下标记按 JS 不抖。
    剩下的近似只有装置单位没有这套抖动（JS 的 DeviceView 也没有）。像素换算走该单位的 `HUD_PX`
    （第 280 批）：`10px` 抖动与 Boss 条的 `clamp(s·2.2, 24, 260)` 都按单位处的 s 算，不再取固定 s ≈ 50。
22. Boss HUD 侧移（`units.js` 的 `hudDx` / `BOSS_HUD_DX`）：3D 下按 JS 的屏幕口径取
    `cam.project(x + hudDx).x − cam.project(x).x` 的**像素差**，再按该点「每本地单位的像素数」折算成本地 x
    （标记根 0.58 缩放；1.4 格 ⇒ 本地 2.41，第 311 批）；2D 正交下直接是 1.4 格。`FIXED_FACING` 的 4 个领袖
    另外按 JS 的 `visFacing` getter 处理（推拉滑行的翻面也被它盖住）。
23. 程序化技能起手 / 光环（`fx/rings.js` 的 `skill` + `_aura` + `_updateAuras`）：起手爆发、shock/hex 两圈环、
    `skillFx` 的 `(!wiring.skill && !custom) || !on` 分支、光环的淡入淡出 / 地面压扁 / 六边形旋转 / 0.3 秒
    一颗的上升光点都已移植；光环的贴图（soft 圆盘 + hex）与 `shock` / `hex` 的面环在 Unity 层按 128²
    帧尺寸画。剩下的差异：JS 的 `rich`（quality ≠ low 且 load < 2）在端口就是 `Particles.Rich`；光环光点的
    `_room()` 用同一个 75% 软上限（`Particles.Room`）。弹药技能的常驻光环同样不建（`u.skill.kind == "ammo"`）。
    `v.setSkill` 的模型切换仍由快照的 UF.SKILL 驱动（第 203 批），不额外做事件级切换。
24. 客户端外壳 / 2D 专用路径（已逐项核对，端口没有对应流水线或只走 3D）：`boardArt.js` 的 `loadBoardArt`
    （`map/autochess` 图集 + `tiles.json` 裁剪表 → 2D 棋盘皮肤；3D 棋盘用的是同一图集的 `VfxBoardAtlas`
    路径，已移植）、`textures.js tileAtlas(art) / groundTexture`（2D 棋盘的程序化材质）、`app/view.js` 的
    `boardPreference`（保存的 2D/3D 偏好）与 `restView` / `flightView` 的相机过渡（端口的相机 lerp 与 JS 同为
    `CAMERA_MS = 750ms` + `easeInOutCubic`，第 314 批）、`app/pixi*.js`、`board3d/load.js`、`vfx/glsl.js`、
    `app/host.js releaseGl`（Pixi / three.js /
    WebGL 装载与释放）、`impostor.js` 与 `units.js _cull` / `_updateImpostor`（离屏剔除与烘焙替身，纯性能）、
    `spine.js setClipping` / `_eyeMaskFallback`（spine-unity 自带 clipping，不需要这套 Pixi 兜底）。
25. 兜底钻石已移植（第 293 批）：`diamondTexture` 的 160² 画布、头像 cover 裁剪、冰晶 / 程序化字形、渐变阴影、
    7px 外框 + 2px 内亮线 + 金卡 2.5px 金线、`UNIT.diamond = 0.78` 格（Boss ×1.5）、贴图底边在脚上 0.08 格、
    `sin(t·2.4+bob)·0.03` 格的上下浮都按 JS。canvas `shadowBlur = 14` 已按高斯尾部算（第 504 批：
    `0.5·erfc(d/(σ√2))`，σ = 14/2）替换原来的线性衰减。剩下的近似：`drawImage` 的平滑用双线性、
    canvas 抗锯齿与这里的解析覆盖率之间有几像素差；JSON 的 LRU 上限同样是 160 张。
26. 已修（第 298 批）：官方特效的坐标系。之前只有 spawn 的落点做了 J→R，`camU` / `CameraBasis` / `nearGround` /
    顶点仍是客户端帧，`view` 对齐的粒子四边形会退化（实测一帧 22 个 quad 里 2 个投影面积 0）。
    现在 Sim 与 wiring 全用客户端帧、`PortFxOfficialView` 写顶点时统一换算，冒烟用隔离视图断言
    `QuadsOnEdge == 0`（`accast_attack_01_hit`，棋盘中心）。留给后续的只有：`Unlit/Color` 这类 Cull Back 材质
    画不出官方四边形（billboard 的绕序在 Unity 里是背面，官方着色器全部 Cull Off）——诊断材质要用
    `Sprites/Default` 这类 Cull Off 的。
27. 技能状态机已补（第 299 批的眩晕挂起 + 第 300 批的起手 / 收尾窗口 + 第 302 批的攻击落地 / `_skillIdle` /
    `hold` / `_idleName` + 第 303 批的 `skillAttackMode`）。仍未逐行对齐的只剩 `poseHeld()`
    （冻结 / 倒地末帧的「画面不变」判定，纯优化，端口没有）。`hold: true` 已按 JS 实现但发行数据里没有这个标志
    （工坊包可能带），冒烟无法覆盖；`attackBlocked` 在 `assets.json` 里 0 条（被阻挡换攻击片段的路径没有数据）。

**已核对为「Unity 里不需要 / 客户端同样」**：`depthPrepass`（gl.js 265-284）是把棋盘高度场写进深度缓冲，
Web 端因为棋盘在 Pixi 2D 里没有深度才需要；Unity 的棋盘是真实网格 + 深度测试，特效天然被挡住；
strip 的 `e.count < 3` 是「不足一个三角形」，JS 的 `drawElements(TRIANGLES, count)` 同样什么都不画。
`units.js` 的 `setCount`（召唤物叠层 ×n）与 `setItems`（准备阶段装备图标）只被 `app.js` 的准备阶段棋子调用
（`setPenList` / `setPrep`，第 1096 / 1197 / 1824 行）——端口的准备阶段是 IMGUI 手牌列表，没有世界空间的
准备棋子，所以 `setCount` / `setItems` 与 `count badge` / `item pips` 的绘制段（`_updateHud` 尾部的
`countText` / `itemPips`）在端口没有调用点，不需要移植。

**已核对为「无数据 / 客户端同样不判定」**：`anims.attackDown`（46 条有片段）只经两条路生效——`skillAttackMode`
（第 303 批已接；索引里只有 `char_423_blemsh` 有已验证映射，她 S2 + 朝下才会用 `Attack_Down`）与 `attackBlocked`
（`anims.attackBlocked` 在 `assets.json` 里 0 条 ⇒ 恒不替换）；`anims.clipPerAttack` 在 `assets.json` 里 0 条
（只有敌人走整遍播）；`lead`
（攻击前瞻）需要把战斗事件按插值渲染时钟延迟消费，本工程是同帧消费，所以 `windUp` 恒不成立、`attack()`
直接按 `start = hit` 播；`OnPlayEmitterIf` 的 `cond` 客户端只是**存下来不判定**（system.js 无条件 spawn），
所以 `VfxEffect.onPlay` 保留字段即可；`PauseAnotherEffect` 已在 `VfxSystem.PauseOthers` 里按
「同主人 + 同键 + `_preDelay`」实现。

**不移植**：Pixi 渲染循环、DOM UI、WebSocket 传输、localStorage。

## 5. 高频坑

- `VfxMounts` / wiring / 弹道数学输出客户端帧 `(col-10, row-9, -height)`；Unity 渲染层是
  `(col, height, row)`。跨界只在 `PortWiringOfx`（`ToUnity` / `ToClient`，四元数
  `(x,y,z,w) → (x,−z,y,w)`）；**track 回调前后要把锚点 / 挂点旋转换算一个来回**，wiring 内部才是同一套帧。
  groundZ 是客户端帧的量，写进 Unity 帧的 `FxEffect.groundZ` 只会让「贴地排序」失真，适配层里只存不写。
- JS `Math.round` = `floor(x + 0.5)`（C# `Math.Round` 是银行家舍入）。
- Spine 3.8：`Bone` 没有 `Name`（用 `Data.Name`）；临时骨架要 `SetToSetupPose()` 后再
  `Animation.Apply(... MixBlend.Setup ...)`；`WORLD_SCALE = 1/(320*SCALE)`。
  攻击片段起播位置用 `TrackEntry.TrackTime = start`（在 `Update(0f)` 之前设），速度用 `TrackEntry.TimeScale`。
- 敌方模型比例只在 `_spines` 里挂着的时候算血条高度（`headTilesForUnit` 的 `spineShown`），所以
  `AttachSpine` 里必须先把 `_spines[id]` 写好再调 `BarTiles`；`mirrorX` 折进朝向符号（`ApplySpineFacing` /
  `BoneView` 里取反），改动前先看 `_spineFacing` 存的是**原始** visFacing，不然会来回翻。
- Disturb 家族不能走 CPU 烘焙的 UV：片元里要用**原始 UV** 自己查扭曲图，所以 `UvOf` 对 `look.family != 0`
  直接返回原始 uv，`_MainTex_ST` / `_DisturTex_ST` / 锚点 / 强度全靠属性块；JS 里这两个家族还各乘一次
  `_MainColor.a`（Origin）/ `1 + _MainColorACtrl·(_MainColor.a − 1)`（Anchor），已折进顶点的 `gain`/`gainA`。
- Disturb(CustomData) 的 `t0/t1/t2` 在 `FrameData` 的 quad 步长 27 / mesh 步长 30 末尾（quad `o+17` 起、
  mesh `o+20` 起），要拆成 `mesh.SetUVs(3)` = `(t0.x,t0.y,t1.x,t1.y)` 与 `SetUVs(4)` = `(t1.z,t1.w,t2.x,t2.y)`；
  材质没有 `_HGCUSTOMVERTEXSTREAM_ON` 时用 `_Cvs = 0` 让片元忽略它们（流里可能有非零值）。
- Rim 家族要世界空间法线：quad 的法线 = `cross(ax, ay)`（JS 顶点着色器同样算），mesh 用自带法线，
  没有法线的网格在片元里退回 `(0,0,-1)`；Rim 的 alpha 只乘 tint 的 alpha（`_TintA`），**不看顶点 alpha**。
- 飘雪的轴向照 JS 原样（board3d 的世界是 **z-up**：x=列、y=行、z=高度，见 layout.js 头注释），所以「下落」
  沿**行**轴、高度固定在 −14…−1（棋盘下面那层，只有岛外圈看得到）；JS 的 `Math.random()` 用固定种子替代。
- 棋盘 lit 材质在**线性空间**算光照（本工程是 Gamma 色彩空间）：主图 / 自发光图 / 光照颜色都先 `pow(2.2)`，
  最后再 `pow(1/2.2)` 输出；three 的 `BRDF_Lambert` 带 1/π（所以明亮顶面 ≈ 主图本身，侧面只吃半球光）。
  `woodTint` = (10,8,6) 是 `material.color.setRGB` 的**线性**增益，直接写进 `_Color`，不要再乘到 sRGB 值上
  （否则木板会推到纯白）。法线图走屏幕导数搭的 TBN：棋盘网格没有切线流。
- `_DisturbTex_ST`（`b` 不能省）曾在 `PortFxBasic.shader` 里漏声明（`_DisturTex_ST` 是另一张图），
  family 3/4 的变体在 d3d11 上编译失败、落到错误着色器；声明补在 uniform 区。
- 地形覆盖层的高度是 JS 的**绝对 z**（水 −0.035、沼泽 0.006、源石 0.007、毒雾 0.02…0.97），不是「地块顶面 + 偏移」：
  下沉盆地 'd' 的底在 −0.14，水面就在它上面一点。水面 / 焦散 / 云噪声在 JS 都是 `repeat: true` 的世界坐标平铺，
  `PortAssets.Texture(url, repeat)` 会按需设 `TextureWrapMode.Repeat`（缓存键带 `|r`，别把背景图也改成 Repeat）。
  水面默认参数是 `WATER_DEFAULTS` 且 `gain()` 在无场景记录时返回 1：`uCausticsGain = 1`、`uSpecTint = (0.8,0.65,0.6)`，
  **不是** `WATER_TUNING` 的 0.35 / 1.28；mire / infection / smog 的 JS 片元经 `<colorspace_fragment>`，要 `pow(1/2.2)`。
- 门 prefab 里 `Start_back` 有**两份同名节点**，只有 `parent = [opt]start_box` 的那份是门框（另一份是别的摆件）；
  网格 key 取 `rec.mesh`（`Start_back` 带 hash 后缀），没有才退回节点名。JS 的 Additive 混合是 SrcAlpha One，
  但门的片元 alpha 恒 1，所以等价 `Blend One One`；AlphaBlend 才是 SrcAlpha OneMinusSrcAlpha。
  门的 `[opt]merged_textures` 与光带的虚线贴图都是**非 sRGB**（客户端在 gamma 空间画），不要线性化，
  否则红色起点盒会变暗。
- 装置的箱子没有本地模型（`mesh/trap_110` 组里只有 `trap_1106_achplat`）：`pCube2` 的 0.01 缩放盒 + `boxProjectUV`
  （crateTop / crateSide）就是 JS 的回退；`boxData` 只有 5 个面（没有底面）。`hidden: true` 的关卡装置是**未激活**
  （`StageDevices` 直接过滤），所以 m05 的炮台不会画、它的 64 个 `waterPlatform` 板在 raised / raisedDecal 桶里。
  `trapMaterial` 的公式在显示值里（`albedo × (_Ambient + _Diffuse·N·L)`），不要做 gamma 线性化。
- 漏怪闪光在 JS 里是**全局共享**的：`flashObjective(r,c)` 只记时间，`render()` 把同一个 `flash`
  （最多 8 条取 `1 − t/1.2` 的最大值）写进 `gateEndAdd` / `gateEndAb` 两个材质，所以所有终点盒一起闪；
  起点盒不接 `_Flash`。`leakFlash` 在 `battleMeta.rect` 里找最近的 'E'，本工程 `Battle.rect` 为空时退回整张图。
- 摆件的 `glow` / `mark` 桶没有 UV（decor.js 的 `box(..., null, ...)`），`Lit` 必须容忍 `BoardMesh.uv` / `normal` 缺失；
  发行数据里**没有一张 stage 带 `decor`**（0 张），所以只有合成的 3D 冒烟覆盖到这条路径。
- 编辑模式批处理用 `DestroyImmediate`；顶点色一律 0…1（`Byte(v) = round(v*255)`）。
- 编辑器里换场景（`EditorSceneManager.NewScene`）会销毁**运行时创建**的对象（`ScriptableObject.CreateInstance`
  的 `SkeletonDataAsset`、`new Texture2D` 等），静态缓存里留下「假 null」。`PortSpine.Cache` / `PortAssets.Cache`
  命中时要区分真 null（确实没有这个资源，直接返回）与假 null（`hit != null || (object)hit == null` 为假 → 重新加载），
  否则先建的那个宿主（含 pen 预览棋子）会把缓存毒化，后建的宿主所有骨架都退回头像棋子。
- 特效贴图是 `.webp`，用 `tools/convert-fx-textures.py --names/--all` 转 `.png`。
- `VfxCompiledMaterial` 的 BLEND 枚举值等于 Unity `BlendMode`；`zTest == null` 表示 Always。

## Web 版：原版前端 + C# 服务器（2026-11-26，交接点）

### 目标与结论

不再复刻 Unity UI。当前新路线是 **原版 Web 前端原样托管 + C# 服务器**：浏览器加载 Forge 发行包
`app/public` 的原始 HTML / CSS / 字体 / 资源，视觉天然 1:1；服务端用已移植的 `Stronghold.Sim`
跑对局。旧的 Unity 商店 UI 改动仍留在工作区（未提交），但不再是这条路线的一部分。

### 当前交接状态（2026-11-26）

- `src/Stronghold.Server` 可直接运行，`/healthz` 返回 `{ok:true, rooms, now}`；WS 在 `/ws`。
- 可玩路径：`?playtest=1` 单人局、合作建房/按密钥加入、观战（含对局中进入）、快速匹配、断线重连、
  结算回放、房间聊天/快捷消息、公告面板。
- 已验证：Node WS 冒烟（见下「已验证」）+ 真实浏览器截图（仓库根 `port-web-*.jpg`）。
- 未验证：完整一局自然打到结算（回放逻辑按 JS 对齐，但这条路径没跑过）。
- 未提交：`src/Stronghold.Server/`、`port-web-*.jpg`、`HANDOFF.md`；Unity 商店 UI 改动仍未提交。
- 下一步优先级：账号 lane（需先有 mod-ws/工坊车道，`bindTicket` 已就绪）→ 工坊/内容集 → `content.vanilla`
  → recon 队伍与 ack-only 消息 → 连接数/房间数上限。

### 运行

```powershell
dotnet run --project src\Stronghold.Server -- --app "D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app" --port 3000
```

- `--app` / `SP_APP_DIR`：Forge 发行包目录（含 `public/ data/ shared/ server/sim/`，约 1.2 GB，**不要复制进仓库**）
- `--port` / `SP_PORT`：默认 `3000`；监听 `127.0.0.1`
- `SP_GRACE_MS`：覆盖断线宽限（默认 10 分钟；单人局固定 24 小时），冒烟测试用 2000
- `SP_QUEUE_SIZE` / `SP_QUEUE_WAIT_MS` / `SP_QUEUE_SWEEP_MS`：快速匹配门槛 / 等待 / 清扫（默认 4 / 120s / 5s）
- `SP_HELLO_TIMEOUT_MS`：未 hello 的连接关闭时间（默认 30000）
- `SP_BIND_TICKET_SECRET`：固定绑定票据密钥（仅测试 / 跨进程验证；默认每进程随机）
- `GET /healthz`：`{ok, rooms, now}`
- `?playtest=1` 深链：进游戏后自动开单人局；`?room=CODE`：进游戏后自动加入

### 代码结构（`src/Stronghold.Server`，net9.0 / ASP.NET Core Web SDK）

| 文件 | 职责 |
| --- | --- |
| `Program.cs` | 启动、`/ws` 中间件（必须用 `app.Use`，`app.Map` 会落到 endpoint 之后）、静态兜底、`/healthz` |
| `StaticSite.cs` | 原版静态挂载：`/ → public`、`/data/ → data`、`/shared/ → shared`、`/sim/ → server/sim`（仅 `.js`，禁 `nodedata.js`）、`/data.js` 垫片、`/media/` 无扩展名音频、`~<hash>` 段剥离、空 `packs/plugins` 目录 |
| `Lobby.cs` | 会话、房间、成员、聊天、宽限、结算回放、`g.*`/`b.*` 路由 |
| `Peer.cs` | 单连接发送队列（Channel）、`Room` / `Seat` / `Spectator` 模型 |
| `Pump.cs` | 单线程 timer 泵 + `PumpScheduler`（替代 JS 单事件循环） |
| `Wire.cs` | JSON 序列化（非有限 double → null）与 `Stronghold.Sim.Json` 解析 |
| `Notices.cs` | `/data/notices.json`：从 `CHANGELOG.md` 生成公告 + 代码内鸣谢（`server/notices.js` 引擎半边） |
| `BindTickets.cs` | `welcome.bindTicket`：HMAC-SHA256、120 秒、一票一用（`server/bindTickets.js`） |
| `Kitted.cs` | `welcome.diyKitted` 的 89 个 `KITTED_CHARS` 快照（自选编队池） |

### 已实现协议

- `hello → welcome`（token 续连、`resumed`、`maxSeats: 20`、`devAllowed: true`）；`ping → pong`
- `room.create / join / spectate / addBot / removeBot / ready / start / leave / kick / removeSpectator /
  setDifficulty / setAiPicksLast / setSeatCap`
- `room.loadout / support / skins / diy / ownership / card / appearance`（局外存座位；对局中转发 `SetLoadout` / `SetSupport` / `SetSkins`）
- `room.chat / quickMsg → chat.msg`（观战者禁言、最近 100 条）；`chat.history` 单播回放
- `room.list → room.listed`（只列 coop/recon）
- `g.*` / `b.*` → `MatchSession.Platform.Handle`；`g.leave` 由大厅处理（释放座位/观战位并 `OnLeave`）
- `m.public` 广播、`m.private` 单播、`m.result` 保存；观战者 `Watch.AddSpectator` / `RemoveSpectator`
- 断线宽限：座位/观战位保留 10 分钟（单人 24 小时），到期移除并广播；重连取消宽限
- 重连：`resumed` 握手 + 房间重绑 + `room.state`；对局中 `Platform.OnReconnect`（整帧 + 私有 + 战斗重发）
- 结算回放：结束时保存最后一张**完整** `m.public` + 每人的 `m.result`，重连/刷新补发；玩家继续操作后 `DropReplay`
- 快速匹配（`room.queue` / `room.dequeue`，移植自 `server/matchmaking.js`）：4 人成房（`SP_QUEUE_SIZE` 可覆盖）、
  按到达顺序入座（第一个人 `CreateRoomCore`，其余 `JoinSeatCore`）、`room.queued` 的 waiting / placed / timeout /
  cancelled、掉线保留位置但不算等待、`room.listed.matchmaking` 按难度计数；`SP_QUEUE_WAIT_MS` / `SP_QUEUE_SWEEP_MS` 可覆盖
- 公告：`/data/notices.json` 由 `CHANGELOG.md` 生成（`Notices.cs`，移植 `server/notices.js` 的引擎半边：
  版本节 / 摘要 / 小节 / 条目 / 缩进续行，上限 8 条），鸣谢来自代码内名单；包声明的 notices 未支持（本服务器无包）
- HTTP 文件层（移植 `server/http/files.js` 的缓存/压缩语义）：弱 ETag + `If-None-Match → 304`（文件按大小 + mtime，
  生成体按 SHA256）；Brotli / gzip 按 `Accept-Encoding` 压缩文本类响应；缓存策略 = 带 `~hash` 的 URL 永久缓存、
  `/assets|/fonts|/media` 一天、代码/数据 `no-cache`；Range 仍走 206
- `welcome.diyKitted`：89 个 `KITTED_CHARS`（`Kitted.cs`，从 `server/sim/content/kits/index.js` 快照生成），
  自选编队池不再为空
- `welcome.bindTicket`：`BindTickets.cs` 移植 `server/bindTickets.js` —— `v1.<b64url(payload)>.<b64url(HMAC)>`、
  载荷 `{v,pid,iat,exp,jti}`、120 秒、一票一用（FIFO 4096）；密钥默认每进程随机，
  `SP_BIND_TICKET_SECRET` 可注入固定值（测试 / 跨进程验证）；`Verify()` 留给未来的 mod-ws 车道
- 入站限流（net.js）：每连接令牌桶 40 msg/s（burst 40）→ `RATE`；`HEAVY_TYPES`（g.watch / g.publicFull /
  room.loadout / room.list / room.queue …）另走 2/s（burst 6），超限回 `… too often`；一秒内 400 次限流 → 1008；
  发送队列 >16 MB 断开、>1 MB 时丢弃 `b.snap`；未 hello 的连接 30 秒后 4002（`SP_HELLO_TIMEOUT_MS` 可覆盖）

### 线程 / 锁模型（改代码前必读）

- 大厅状态在 `_gate`；引擎调用全部在 `room.Gate`。
- **绝不在持有 `_gate` 时调用 match**：所有房间处理器返回 `Action`，在锁释放后执行引擎调用。
  定时器路径是 `Pump（单线程）→ room.Gate → 发送入队（Channel）`，`BroadcastRoom` / `SendTo` 只短暂取 `_gate`。
- 新加的 match 入口必须遵守同一顺序，否则会与计时器形成 `room.Gate ↔ _gate` 死锁。
- 每个 `Peer` 只有一个写协程；`Send` 只入队，任何线程都可调用。

### 已验证

- Node WS 冒烟（临时脚本，未入库）：
  - 建房 → 两人加入 → 观战 → 开局；观战者非 `g.watch` 指令被 `SPECTATOR` 拒绝
  - 对局中观战补发完整 `m.public`；房主移除观战者收到 `room.closed {kicked}`
  - 聊天双方 + 观战者都收到 `chat.msg`
  - 房主断线 → 座位 disconnected 可见 → 同 token 重连 `resumed=true` 并收到 `m.public`/`m.private`/`chat.history`
  - `SP_GRACE_MS=2000` 下观战者掉线到期被移除
  - 快速匹配：两人队列（`SP_QUEUE_SIZE=2`）立即成房、`room.queued` placed 带同一房间码、单独排队超时、
    掉线后同 token 恢复为 waiting、`room.list.matchmaking` 按难度计数
  - 公告：`/data/notices.json` 生成 8 条公告（上限）+ 3 条鸣谢；浏览器标题页的「公告与鸣谢」面板显示
    0.19.1 条目、小节与鸣谢名单
  - HTTP：`/js/main.js` 带弱 ETag，`If-None-Match` → 304；`Accept-Encoding: gzip / br` → 对应 `Content-Encoding`；
    `/assets/~<hash>/…` 返回 `public, max-age=31536000, immutable`；`Range: bytes=0-99` → 206；启用压缩后浏览器标题页仍正常
  - welcome：`diyKitted` 89 条；`bindTicket` 解出 `{v:1,pid=welcome.playerId,ttl=120000,jti 32 hex}`，
    用 `SP_BIND_TICKET_SECRET` 独立重算 HMAC-SHA256 签名一致
  - 限流：20 个 `room.list` → 14 个 `RATE`（`room.list too often`）；100 个 ping → 40 pong + 60 `RATE`；
    600 个 ping → 40 pong + 400 `RATE` 后 **1008** 关闭；不 hello 的连接按 `SP_HELLO_TIMEOUT_MS` 收到 **4002**
- 真实浏览器（截图在仓库根）：
  - `port-web-title.jpg` 标题页、`port-web-match.jpg` 单人对局、`port-web-join.jpg` 两人房间（2/4 座）、
    `port-web-spectate.jpg` 观战进行中的对局、`port-web-quickmatch.jpg` 快速匹配成房（2 人）、
    `port-web-notices.jpg` 公告与鸣谢面板
- **未跑完整一局到结算**：回放逻辑按 `buildReplay` / `replayFor` 对齐，但自然结算路径尚未实测。

### 未完成（按优先级）

1. 账号体系：`/mod-ws/server-ext/accounts`、好友 / 成就（账号 lane 是工坊包 `server-ext` 的 55 KB 模块，
   依赖 mod-ws 车道；`bindTicket` 已签好，车道一接即可绑定；当前 404，客户端降级）
2. 工坊 / 插件 / 内容集 / `/room-data/` / `/mods/panels.json` 全部未支持（含包声明的 notices）
3. `welcome.content.vanilla`（内容集哈希）未带；客户端按「无内容集」处理
4. recon 队伍、`room.setTeam`、`room.feverMusic`、`room.mods` / `consent` 只是 ack
5. 连接数 / 网络键 / 房间数 / 对局数上限（per-connection 限流、重请求桶、背压与 hello 超时已做）；公网部署前补
6. 测试脚本建议收进 `tools/` 或做成 C# 集成测试；目前只在临时目录

### 已知坑

- 前端静态映射以 `app/server/http/static.js` 为准；`/assets|/fonts|/media` 的 `~<hash>` 段要剥掉再落盘。
- `room.state.seatCap` 与 `seats` 长度必须按房间自己的上限（`room.create.seatCap`，1…20）发；solo 固定 20 座、
  只允许 1 名人、无 AI。
- `g.leave` 不要转发给引擎：大厅要先释放成员再调 `OnLeave`，否则座位残留、重连会被错误重绑。
- 重连用 `OnReconnect`（内部 `Resync` 会补 public/private/battle），不要只调 `ResendPublic`。
- 回放基线只收 `m.public` 的**完整帧**（无 `delta` 键）；增量帧没有基线可用。
- 宽限定时器必须带「当前定时器身份」校验，避免旧定时器在玩家重连后误删。
- ASP.NET：`app.MapGet` 注册的 endpoint 在终止中间件之后，静态兜底用 `app.Run` 时要在兜底里判 `/healthz`；
  `/ws` 用 `app.Use` 分支。
- 前端会拉 `/mods/panels.json`（404 可接受）、`/plugins/index.json`、`/packs/index.json`；干净安装给空目录即可。
- Forge 发行包约 1.2 GB，必须外部引用；`reference/app` 只有部分副本。
- 快速匹配门槛固定「一个官方房」= 4 人，**不要**跟着房间 `seatCap` 走（房主抬席位只影响他开的房）；
  测试用 `SP_QUEUE_SIZE=2` + `SP_QUEUE_WAIT_MS` / `SP_QUEUE_SWEEP_MS` 缩短，别用默认 120 秒等。
  队列只处理 `room.queue` / `room.dequeue`（核心 C2S 没有 `match.queue`，客户端会走前者）。
- ETag 是弱标签（`W/"…"`），比较时去掉 `W/` 与两侧引号：PowerShell / curl 传参实测会把引号吃掉，
  别把「304 不生效」当成缓存逻辑坏了。压缩由 ASP.NET `ResponseCompression` 做（br / gzip），
  只认文本 MIME；`Range` 的 206 不压缩。
- `Kitted.cs` 的 89 条是**快照**，上游新增带 kit 的干员时要按文件头那条 node 命令重新生成；否则自选编队会缺新干员。
- 绑定票据的密钥默认每进程随机（重启即作废），只有设了 `SP_BIND_TICKET_SECRET` 才能跨进程验证；
  不要把它当成长期密钥写进配置——票据只活 120 秒。
- 主动断开（限流 1008 / 背压）不能从接收循环里直接 `CloseAsync`：那会和 `ReceiveAsync` 并发。
  用 `Peer.RequestClose()` 让接收循环退出，`AcceptAsync` 的 finally 再走关闭握手；并且**关闭前要把入站读完**
  （`_loopDone` 后的 drain），否则未读数据会让 TCP RST，客户端只看到 1006，收不到 `RATE` 帧与关闭码。

## Web 服务端：工坊账号 lane + C 层面板托管（2026-11-26）

### 本批做了什么

- `Scrypt.cs`：`node:crypto` scrypt 的移植（PBKDF2-HMAC-SHA256 → ROMix/Salsa20-8 → PBKDF2），
  参数与包内一致（`N=2^15, r=8, p=1, dkLen=32`）。RFC 7914 三组向量 + 生产参数（与 Node `scryptSync` 逐位相同）都核过；
  单次派生约 120 ms / 32 MiB。
- `AccountsLane.cs`：`workshop/server-ext/server/accounts.mjs`（54 KB）整份移植。
  - `AccountDb`：`<state>/mod/server-ext/accounts.json`，形状与包内一致
    （`v / nextTag / accounts / sessions / bindings / friends / moderation / prefs`）；
    坏库抛（fail closed），落盘走「同目录临时文件（CreateNew）→ 改名」，`admin.json` 同目录。
  - `AccountService`：`register / login / me / logout / name / password / avatar / prefsGet / prefsPut /
    profile / namecard / friendList / friendAdd / friendRemove / achievements / trophies / trophySync /
    bind / lookup / admin` 全部接通；会话（每账号最多 10，按时间淘汰）、四位编号、头像待审
    （approve/reject/ban/unban）、名称词表与 allow/ban、云配置七类白名单、好友双向写入、奖杯按对局 id 去重、
    账号侧 6 条成就。
  - 极限值与错误码逐字对齐（`WEAK_PASSWORD / NAME_TAKEN / QQ_TAKEN / BAD_CREDENTIALS / NAME_BLOCKED_BY_RULE /
    RATE_LIMIT / TICKETS_UNAVAILABLE / BAD_TICKET …`）；口令只存 `salt/hash`，比对走
    `CryptographicOperations.FixedTimeEquals`；登录不区分「账号不存在 / 口令错」。
  - lane：Origin 同源检查（`X-Forwarded-Host` 第一段优先）、帧上限 262144、`msg:` 20 条/秒（突发 60）、
    `lookup` 1 次/秒（突发 20）、注册 20 次/小时/IP。
- `PackPanels.cs`：`server/http/mods.js` 的两条只读端点 + `workshop.js` 的面板清单那一半。
  - `GET /mods/panels.json`：扫描 `<app>/workshop/*/pack.json` 的 `client.panels/screens/theme`，
    按 `order → 包 id → 面板 id` 排序；`welcome.modPanels` / `welcome.modTheme` 是**同一份**。
  - `GET /workshop-panels/<包>/<模块>`：只服务清单里登记过的模块与样式表（未登记 / 穿越一律 404），
    `?v=` 存在时 `immutable`，否则 `no-cache`。
  - **取舍**：声明了 `messages` 的面板不声明（本服务器没有大厅侧 `pack.msg` 路由；目前只有
    `data-board/board` 与 server-ext 的 `hub-chat` / `room-invite` 三块受影响）。包的 `server.modules` 不跑。
  - 面板 `?v=` 的摘要只覆盖 `pack.json` + 该包**声明过的**模块/样式：整包遍历会把 `skin-supplement`
    （555 MB / 15624 文件）拖成分钟级，而引擎不校验这个值（`ui/extensions.js` 不读 `hash`）。
- `Program.cs`：新增 `--state` / `SP_STATE_DIR`（默认 `<cwd>/state`，已进 .gitignore）；
  `/healthz` 追加 `accounts / pendingAvatars / sessions / bindings`；`ApplicationStopping` 关 lane 连接。
- `Lobby`：`VerifyBindTicket`（`welcome.bindTicket` 一票一用）；`welcome` 追加 `modPanels / modTheme`。

### 验证

- Node WS 自测 38 项全过（注册 / 重名 / 重 QQ / me 不回 salt|hash / 云配置只合并出现的类别 /
  头像待审与格式 / 成就 6 条 / 奖杯去重 / 好友自加与不存在 / 名片 / 登出 / 全角 `＃` 登录 / QQ 登录 /
  `bind` 成功且一票一用 / `lookup` 待审头像对别人隐藏 / 管理鉴权与头像审核 / 词表去重 / ban /
  未知 op）；落盘 JSON 的键与包内格式一致。
- Origin：跨站 403，同源与无 Origin 均 101。
- 真浏览器（Playwright）：标题屏出现 server-ext 面板，用 UI 注册 `浏览器博士` 成功，右上角显示
  `浏览器博士 #1002`，无未捕获 JS 异常（仅音频 404）。

### 已知坑 / 下一步

- 账号服务**不接管游戏握手**：`playerId` 仍由大厅 `p_<hex>` 生成，账号靠 `bind` 票据挂上去；
  `SP_ACCOUNTS` 那套引擎自带账号（`server/accounts.js`）没有移植，也不需要（包自带一层）。
- `.NET` 没有 scrypt：`Scrypt.cs` 是自实现，改参数会同时影响注册与登录；改之前先跑 RFC 向量。
- 下一步：`/mods/catalog.json` + `/mods/file/...`（客户端 mod 同步）→ `roomPack` / `pack.msg` 通道
  （解锁被排除的三块面板）→ 工坊热装载。

## Web 服务端：客户端 mod 目录 + pack.msg 通道（2026-11-26）

### 本批做了什么

- `ModCatalog.cs`：`server/modCatalog.js` + `server/packFiles.js` + `server/http/mods.js` 的文件那一半。
  - `GET /mods/catalog.json`：17 个包（id / name / version / hash / layer / combat / api + 逐文件
    `path / bytes / sha256 / canonical`）；`GET /mods/file/<包>/<包内路径>` 只服务这份清单里的字节
    （未列出 / 穿越同一条 404，`X-Content-Type-Options: nosniff`，`?v=` → immutable）。
  - 枚举器与 JS 的 `listPackFiles` 同一条规则：包目录下**全部普通文件**递归、按路径排序，符号链接既不跟随也不列出。
  - **hash 口径**（有意偏离 JS）：`sha256` 是磁盘字节的 sha256，`canonical` 与它相同，包 `hash` =
    客户端同一条 `modManifestDigest([[path, canonical], …])`。JS 的 `pack.json` / 内容文件贡献的是**归一化 JSON**，
    复刻它要先移植 `shared/workshop.js normalizePackManifest`；这里保证「服务端发布的 hash」= 「客户端用下载字节重建的
    hash」（`public/js/mods/sync.js localPackHash` 读的就是清单里的 `canonical`）。
  - 清单**第一次请求时**才构建（全部包约 900 MB，实测 13.3 s；启动时哈希会把开服拖成十秒级）。
  - `layer` 取声明，缺省按「有顶层 `kits/*.js` ⇒ B，声明 `client` ⇒ C，其余 A」；`combat` 取声明，缺省 `layer === 'B'`。
- `PackPanels.cs`：补回面板清单里的 `messages` 字段（客户端 `extensions.js` 用它判「这个面板能不能发这条通道」）；
  同时把 `client.panels[].messages` 摊成 `Channels` / `LobbyChannels` 两张表（按包分组）。
- `Lobby.cs`：`pack.msg` 接通（`server/lobby.js packMsg`）——
  - 大厅通道（`scope: 'lobby'` 的面板声明）：不看发送者在不在房间里，广播给**大厅里**（不在任何房间）的每个会话；
  - 其余通道：必须**在房间里**、且这个包声明过这条通道（否则 `NOT_IN_ROOM` / `BAD_MSG`）；
  - `data` 序列化后 ≤ 4096；每条会话令牌桶 5/s、突发 20（超了 `RATE`）；
  - 房间通道广播给同房成员与观战者，`data` 原样透传。
  - `Peer.PackBucket` 承载限流桶。

### 验证

- Node 自测（catalog）：17 个包的 `hash` 都能用 `shared/modIdentity.js modManifestDigest` 从清单重建；
  server-ext 13 个文件下载后逐字节 sha256 一致；未列出 / 穿越 / 未知包 / 空路径全部 404
  （`README.md` 在清单里 ⇒ 200，这是「包目录下每个文件都属于这个包」那条规则的正确结果）。
- Node 自测（pack.msg）12 项全过：大厅通道只到大厅、房间里的发送者不收自己的大厅广播、`invite` 通道、
  房间通道只回同房、未声明通道 `BAD_MSG`、大厅发房间通道 `NOT_IN_ROOM`、超大 `data` `BAD_MSG`、连发 25 条被限流。
- 真浏览器：大厅「大厅交流」面板可见；输入并回车后消息回显（`测试博士 你好大厅`）；
  新标签页重新进入大厅后控制台 **0 条** `CLIENT_CHANNEL_UNDECLARED`（上一次的报错来自修复前的旧控制台历史）。

### 已知坑 / 下一步

- `?v=` 只是缓存键，客户端不校验包 hash；`welcome.mods` **没有**发送（这台服务器的对局是 C# 移植的 vanilla 引擎，
  不跑包里的 kits / server 模块 —— 声明包集合等于承诺跑不了的内容）。房间 `mods` / 内容集仍是 ack-only。
- `pack.msg` 的 `data` 上限按 UTF-16 长度算（JS 的 `jsonBytes` 口径）。
- 下一步：`roomPack` / 内容集（`content.vanilla`）与 recon 队伍；或 `records.mine`（`server/matchRecords.js`）。

## Web 服务端：对局战绩（2026-11-26）

### 本批做了什么

- `MatchRecords.cs`：`server/matchRecords.js`（17 KB）移植。
  - JSONL 追加（每行一条自含记录、行首 `v=1`），坏行 / 未知版本跳过并告警；装载即建两个索引
    （`byRoom` ≤ 5000、`byPlayer` ≤ 20000），追加到 5000 行时**原子压缩重写**（临时文件 + rename）。
  - 可见性三档照抄：`public`（只给 `P1…` 座位号 + `nameHidden`）/ `member`（+ 昵称）/ `owner`（+ 购卡明细）；
    `playerId` 不出现在任何公开面；请求者本人恒按 `owner` 档返回。
  - `damageSharePct` = `round(dmg/总伤害*1000)/10`；统计键顺序与 JS `STAT_KEYS` 一致。
  - **已知差异**：本服务器的 `m.result` 没有 `purchases` 这一格，所以购卡明细恒为空数组（统计数字都在）；
    `save` 落盘失败只记日志（JS 是抛给调用方，大厅同样只记日志）。
- `Lobby`：
  - `records.mine` → `{t:'records.latest', record}`（未结算过 ⇒ `record: null`）；
  - `Room.MatchCount` 落地，`OnMatchEnd` 里在**完整结算**那一刻 `Save(code, mode, difficulty, matchNo, summary, now)`；
  - 战绩文件 `<state>/match-records.jsonl`，`SP_RECORDS_FILE` 可覆盖。
- `Program`：`GET /api/records/<CODE>` —— 房间最近一局的**公开档**（200 / 404 `RECORD_NOT_FOUND`，`no-store`）。
  `GET /api/records/account/<NAME>` **未做**：它要引擎自带账号库（`server/accounts.js` 那套 `get(name)`），
  本服务器的账号是 server-ext 包那一层，没有这条映射。

### 验证

- `dotnet` 临时工程（链接 `MatchRecords.cs` + `AccountsLane.cs` + `Scrypt.cs` + `Wire.cs`，引用 `Stronghold.Sim`）：
  - `Save` 后文件 1 行、`matchNo=1`、`difficulty` 取 summary 的 `HARD`、伤害占比 75 / 25；
  - `LatestPlayer`（owner 档）：`ownSeat=0`、两名玩家昵称可见、购卡明细非 null；
  - `LatestRoom`（public 档）：`name=P1`、`nameHidden=true`、购卡明细为 null；
  - 重新 `new MatchRecords(file)` 后索引可重建；未知玩家 / 非法房间号（含 I/O）都是 null。
- 真服务器：`records.mine` → `records.latest { record: null }`；`/api/records/ABCD` → 404 + `no-store` + `RECORD_NOT_FOUND`。
- 未跑「完整一局自然打到结算」（需要真人把一局打完）；`Save` 的接线点与大堂 `onMatchEnd` 同一处，逻辑由上面那份对拍兜住。

### 下一步

- 完整一局到结算的实机验证（目前整条 Web 路线最大的未验证项）。
- `roomPack` / 内容集 `content.vanilla`；recon 队伍；`/api/records/account/<NAME>`（需引擎账号层）。

## Web 服务端：完整一局到结算的实机验证（2026-11-26）

### 结论

**整条链路第一次被跑通**：单人房 → INFO_CHECK → （非 dev：BAND_DRAFT / SP_DRAFT）→ BATTLE_CHECK →
ROUND_START → PREP → COMBAT → SETTLE → RESULT，`m.result` 到达客户端，战绩落盘，
`records.mine` 与 `/api/records/<CODE>` 都能读到这一局。之前「未验证完整一局」这一项现在有证据。

### 过程中修掉的两个真问题

- **房间号字母表**（`Lobby.NewCode`）：原来带数字（`ABCDEFGHJKLMNPQRSTUVWXYZ23456789`），而
  `server/matchRecords.js` 的房间号判据是 `^[A-HJ-NP-Z]{4}$` —— 带数字的房间号会让战绩**静默丢失**
  （服务端 `Save` 返回 null，没有报错）。改成只有字母（去掉 I / O），与 JS `CODE_ALPHABET` 一致。
- **`welcome.devAllowed` 的本地闸**：原来无条件发 `true`；JS 只对 `session.local`（回环 / 私网）发，
  并且 `room.create.dev` / `room.create.mode='recon'` 在非本地端**点名拒绝**。现在：
  `Peer.Address` 记对端地址，`Lobby.IsLocalIp` 移植 `net.js isLocalIp`（127/10/172.16-31/192.168/169.254/
  100.64-127/0 + IPv6 `::1`/`fc00::/7`/`fe80::/10`），`welcome` 只在本地端带 `devAllowed`，
  `SP_RECON_PUBLIC=1` 时额外带 `reconAllowed`；`room.create` 的两道闸照 JS 的口径回 `BAD_MSG`。

### 验证脚本（临时，位于 `artifacts/`，不入库）

- `fullmatch.mjs`：单人 + `dev: true`（dev 房跳过起草），第 2 回合 PREP 发 `g.dev {action:'lp', lp:1}`，
  下一次漏怪即淘汰；随后断言 8 项 —— `welcome.devAllowed`（本地端）、收到 `m.result`（失败）、
  结算帧带 players、`records.mine` 回这一局、本人档（`ownSeat=0`、昵称可见、购卡明细非 null）、
  `/api/records/<CODE>` 200、公开档（`nameHidden=true`、`purchases=null`）。**ALL PASS**。
- `drafts.mjs`：非 dev 房，断言 BAND_DRAFT 与 SP_DRAFT 都能被 `g.band` / `g.choice` 推进（dev 房会跳过它们）。

### 排查时踩的坑

- 线上 `m.public` 的增量帧形状是 `{ t:'m.public', delta: true, ...改动字段 }` —— `delta` 是**标志位**，
  不是字典；客户端脚本按「delta 是对象」合并会永远停在 INFO_CHECK（服务端其实早已进入 BAND_DRAFT）。
- `artifacts/` 之外的自定义临时脚本在本机会出现「工具视图与 shell 视图不一致」的假象（编辑不生效）；
  测试脚本一律放仓库内的 `artifacts/`（已 gitignore）再跑。

### 下一步

- BAND_DRAFT / SP_DRAFT 以外的交互（购买 / 布阵 / 装备 / 报价窗口）仍未由脚本驱动过；真人浏览器里玩一局是下一步。
- `roomPack` / 内容集 `content.vanilla`；recon 队伍。

### 补充：可复用的整局冒烟脚本

- 新增 `tools/smoke-web-fullmatch.mjs`（对**已在运行**的服务器跑一整局）：
  `node tools/smoke-web-fullmatch.mjs --port 3105 --app <Forge 发行包>`。
  用 dev 房 + 第 2 回合 `g.dev {action:'lp', lp:1}` 快速淘汰，断言 8 项（结算帧 / 战绩落盘 /
  `records.mine` 本人档 / `/api/records` 公开档）；实测 **ALL PASS (8)**。
- 非 dev 房的实机路径也跑过一遍：BAND_DRAFT 被 `g.band` 推进 → 正常打完 4 回合被淘汰（`roundsPassed=3`），
  第 4 回合 RESULT；SP_DRAFT 在更早的一次 ABYSS 里出现过（`g.choice idx=0` → PREP），
  但最近两次种子都没触发这个事件（它由出怪排程决定，不是每局都有）。

## Web 服务端：整局重抽（`room.rerollSetup`）接线（2026-11-26）

### 本批做了什么

- `MatchSession` 补两个公开入口（`MatchSetupVoteHost.cs`）：`RequestSetupReroll(playerId, revision)` /
  `CancelSetupReroll(playerId, voteId)` —— 与 JS 的 `match.requestSetupReroll` / `cancelSetupReroll` 同一份语义，
  只做转发（引擎侧早就有了，缺的只是大厅到对局这一跳）。**只增方法，不改任何行为**（`PARITY OK` 已复跑）。
- `Lobby`：`room.rerollSetup` / `room.cancelReroll` 接通（`lobby.js rerollSetup`）：不在房间 `NOT_IN_ROOM`、
  观战者 `SPECTATOR`、非房主 `NOT_HOST`、没有对局 `WRONG_PHASE`；其余交给 `MatchSetupVote`。
  单人房当场生效（`CompleteSetupReroll` 直接重抽），多人房是一轮投票。

### 验证

- 单人非 dev 房：INFO_CHECK 里 `room.rerollSetup {setupRevision:0}` → `ok`，`m.public.setupRevision` 0 → 1；
  同一个 `cancelReroll {voteId:99}`（没有投票）→ `WRONG_PHASE`。
- `tools/parity.ps1` → **PARITY OK**（新增方法不进任何对拍输出）。
- 门槛：`PARITY OK` + 五门槛全绿（`UNITY SMOKE OK` / `UNITY PLAY OK` / `UNITY 3D OK` / `UNITY VFX OK` / `UNITY FX OK`）。

## Web 服务端：重构房的队伍（`room.setTeam`）（2026-11-26）

### 本批做了什么

- `Room.TeamCount`（1..5）与 `Seat.Team`（缺省 1）落地；`room.state` 只在 **recon 房**里多出
  `teamCount` 与每个座位的 `team`（其它模式一帧不变）。
- `Lobby.NormalizeTeams`：`lobby.js assignTeams` 的移植 —— 合法队伍优先保留，超员 / 未分配的按 1..teamCount
  找第一个空位（每队 `RECON.TEAM_SIZE = 4`）；建房 / 加 AI / 加人 / 移除 / 离席 / 改席位上限 / 开局前都会重排。
- `room.create.teamCount`（recon）按 1..5 收窄，并把 `seatCap` 收窄到 `teamCount × 4`。
- `room.setTeam`：只在 recon 房（否则 `WRONG_PHASE`）、赛前（`ROOM_STARTED`）、目标队伍必须 1..teamCount
  且未满（`BAD_TARGET`）；改动即广播 `room.state`。
- 开局时座位带上 `team`（`SeatOptions`）——与 JS 一致，当前轮次仍按全员合作 PVE 跑。

### 验证

- Node 自测 9 项全过：`teamCount=2` 在 state 里、座位缺省 team=1、`seatCap` 被 2×4 收窄、
  三席先填满 1 队、`setTeam 2` 生效并广播、越界 `BAD_TARGET`、同队重复设置 `ok`、
  coop 房 `WRONG_PHASE` 且没有 `teamCount` 字段。

### 仍未接（ack-only）

`room.setRandom`（这个版本的服务端根本没有这条：客户端 `HAS('room.setRandom')` 为假）、`room.feverMusic`、
内容集相关（`room.mods` / `room.consent` / `room.contentReady`，需要插件的 `contentSet`）。

## Web 服务端：内容集身份（`welcome.content.vanilla`）（2026-11-26）

### 本批做了什么

- `SimContent.cs`：`server/plugins/identity.js` 的 vanilla 那一半 + `shared/plugins/identity.js` 的 canonical 形式。
  - `simFiles`：`/sim/**.js`（去 `nodeData.js`、不跟点文件）+ `/shared/**.js` + `/data.js` 垫片（哈希的是**本服务器
    实际送出的文本** `StaticSite.DataShim`）；
  - `data`：`data/*.json` 去掉只给浏览器展示读的四张（assets / local-assets / local-fx / emotes）；
  - `sim = sha256(canonical([[path, sha256]…]))`，`cs = sha256(canonical({ v:1, app, sim, data, plugins:[], settings:{} }))`。
- `welcome.content = { vanilla: cs }`（与 JS 的「有内容集才加这一格」一致），启动日志打一行
  `[content] vanilla <cs> (<代码文件数> code files, <数据文件数> data files)`。
- `StaticSite.DataShim` 从 private 改为 internal（内容哈希与实际送出的是同一份文本）。

### 验证

- 用 JS 的 `shared/plugins/identity.js` 在同一批输入（磁盘上的 sim/shared/data + `fetch('/data.js')` 拿到的垫片）
  重算 `cs`，与服务器日志 / `welcome.content.vanilla` **逐位一致**：
  `04830428484e7a582c57052a6d3a1e34b2b0f2f71a08cf40b31af4e8f420e2ab`（373 个代码文件 / 19 个数据文件）。
- `room.state` 不带 `content`：JS 只在**非 vanilla（有玩法插件）**的房间给每个座位写 `content`，本服务器没有插件，
  因此不加这一格是对的。

### 下一步

- 玩法插件 / 内容集（`/cs/<cs16>/index.json` 与 `room.contentReady`）：需要 `server/plugins/*` 那一整层。

## Web 服务端：Fever 音乐（`/api/music` + `room.feverMusic` + `/workshop-assets/`）（2026-11-26）

### 本批做了什么

- `MusicLibrary.cs`（新）：`server/http/routes.js` 的 `musicLibrary` / `collectMusic` / `musicIdPart` 逐函数移植 ——
  官方 `public/assets/audio/bgm` + 各工坊包 `assets/bgm`，扩展名只认 `.mp3/.ogg/.wav/.m4a`，id 折叠规则与撞车
  `-2` 后缀照抄（同一首歌的 id 必须永远不变）；排序用 `StringComparer.Create(CurrentCulture)` 复刻 `localeCompare`
  （中文环境按拼音、汉字在拉丁字母前）。缓存 15 秒。
- `Program.cs`：`GET /api/music` → `{ tracks }`。
- `PackPanels.cs`：`/workshop-assets/<包>/<assets 下的路径>`（`server/http/static.js` 那条路）—— 只服务已登记包，
  扩展名走 `WORKSHOP_ASSET_TYPES` 白名单（`.js` 这类可执行文件 404）、`.`/`..`/点段与越界同一条 404、
  带 `X-Content-Type-Options: nosniff` 与一天缓存；目录表 `_dirs` 对**所有** pack.json 可解析的包登记
  （没有 `client` 声明的包也有素材），音乐库列出的曲目因此一定取得到。
- `Lobby.SetFeverMusic` + `case "room.feverMusic"`：房主、开局前；形状按协议 `$check` 再判一次
  （id `[A-Za-z0-9_.:-]{1,64}`、0 ≤ start/end ≤ 3600、0.5 ≤ end-start ≤ 600），秒数 round 到一位小数；
  `track:null` 回默认（房间帧里整条键消失）；同值重复设置只回 `ok` 不广播。
- `Peer.Room.FeverMusic`：没设过是 `null`，`room.state` 里不带该键。

### 验证（`tools/smoke-fever-music.mjs`，30 项全过）

- `/api/music`：官方曲目非空且在前、id 唯一且过协议判据、官方 / 工坊曲目 url 都 200 + `audio/*`；
- `/workshop-assets/`：工坊曲目字节可取的响应带 `max-age=86400`，`.js` / `%2e%2e` / 未登记包全 404；
- `room.feverMusic`：房主设得了（`start:5.04, end:25.06` → `5 / 25.1`）、客人收到同一份、非房主 `NOT_HOST`、
  6 种坏片段 `BAD_MSG`、`track:null` 后键消失、`room.start` 之后 `ROOM_STARTED`；
- **与原 JS `musicLibrary()` 逐条对拍全等**（86 条，id / 顺序 / url / bytes 全等）—— 排序这一格就是靠对拍才发现
  `InvariantCulture` 与原 `localeCompare` 在中文曲名上的顺序不同。
- 回归：`tools\smoke-web-fullmatch.mjs --port 3109` → **ALL PASS (8)**（本批没碰对局路径）。

### 下一步

- 玩法插件 / 内容集（`/cs/<cs16>/index.json`、`room.mods` / `room.consent` / `room.contentReady`、`welcome.mods`）。
- 真人浏览器整局（`/api/music` 与房间音乐面板的实际 UI 回显）。


## Web 服务端：工坊模组集合（W-A：welcome.mods / room.create.modIds / room.mods / room.join.consent）（2026-11-26）

### 本批做了什么

- ModCatalog 每包身份的 layer / combat 推导改成 server/workshop.js identifyPack 的那一条：声明优先，否则`n  `kits>0 || server.modules/meta/battle/room` ⇒ B，`媒体(voices/voiceLangs/bondIcons/itemIcons/art) / 面板模块 / 样式表 / 主题变量` ⇒ C，其余 A；`n  `combat = 声明 ?? kits>0`。之前只看顶层 kits 与 client，17 个包里 7 个层号是错的（dev-ext / dimo-enemies / enemy-ext / mode-recon /`n  `profession-expansion / server-ext / side-story）。
- ModCatalog.Identities()：进程级每包身份 {id, hash, layer, combat, api}（+ 声明过 behaviour 的包带归一化后的那一份，缺省档补上、`n  `name/desc 置 null、按开关名排序）。清单在**后台**建（900 MB / 约 13 s），第一条 hello 等它。
- ModSets.cs（新）：shared/modIdentity.js 的 isModId / isModEntry / modDigest / modSetOf / modSetDrift / 同列表判等。`n  摘要只哈希 `[[id, hash], …]`（按 id 排序）。
- welcome.mods = 进程集合（没装包时整条不出现）；
oom.create / 
oom.join 的 mods 摘要对不上或没回 ⇒ BAD_MSG（两句 detail 与 JS 同口径）。
- 
oom.create.modIds / 
oom.mods {modIds}：只认本服务器装载过的包（未知 ⇒ MOD_UNKNOWN + available 列表）、排序去重、`n  `[]` = 不声明；房间帧 `room.state.mods = {digest, packs}`（条目只带 id/hash/layer/combat，`api` 为 null 时不带，与 JS 的拷贝口径一致）。
- 
oom.join.consent：声明了集合的房间，真人必须带 `consent: true`（否则 MOD_CONSENT_REQUIRED）；房主建房即视为表态；`n  `room.mods` 改集合会让其他真人重新未就绪并作废同意；`room.start` 在 NOT_READY 之后判 pin 漂移与每名真人的同意。
- 幂等：同一份 modIds 只回 ok、不广播；有真人就绪 / 对局已开始 ⇒ MOD_SET_LOCKED。

### 验证（	ools/smoke-mods.mjs，23/23 PASS）

- welcome.mods.digest 能由 `[id,hash]` 重算；packs 按 id 排序、hash 形状合法；columbia 的 behaviour 归一化正确。
- **与原 JS loadWorkshop() 逐包对拍**：17 包的 layer / combat / pi 全部一致。
- 建房闸：不回摘要 / 摘要不同 / modIds 形状坏 / 点名没装的包 —— 四种错的码都对；
oom.create 子集 → `room.state.mods` 自洽。
- 同意链：
oom.join 无 consent → MOD_CONSENT_REQUIRED；带 consent 进得去；客人 
oom.mods → NOT_HOST；有人就绪时改集合 → `MOD_SET_LOCKED`；改集合后客人同意作废 → 开局 MOD_CONSENT_REQUIRED；重新表态后开得了局；开局后改集合 → `MOD_SET_LOCKED`。
- 回归：smoke-fever-music 30/30、smoke-web-fullmatch ALL PASS (8)（两个脚本现在都按客户端口径回声 `welcome.mods.digest`）。
- 真浏览器：打开站点 → 开始 → 同盟模拟 → 创建同盟 → 房间 `GQNG` 出现 19 张座位卡，无 BAD_MSG / MOD_* 提示（说明客户端读到了`n  `welcome.mods` 并把摘要带回了 
oom.create）。

### 已知差异（有意）

- 每包的 hash 是本服务器 /mods/catalog.json 发布的那一份（客户端读 welcome 回声，不重算），不是 JS 装载器的归一化哈希；`n  要一致得先移植 shared/workshop.js 的 
ormalizePackManifest 与内容文件归一化。

### 下一步

- 内容集 / 插件层（/cs/<cs16>/index.json、
oom.contentReady / 
oom.consent、welcome.content.plugins）。
- 真人浏览器整局（本批只到建房）。

## Web 服务端：干员冲突兼容（
oom.conflict + /workshop-conflicts.json）（2026-11-26）

### 本批做了什么

- Lobby.SetConflict（lobby.js conflict）：
oom.conflict { picks } —— 判据直接用 Sim 里已移植的`n  `ConflictModel.CheckConflictPicks`（结构坏 ⇒ BAD_MSG；语义宽松，逐项丢掉），存到会话与座位（Peer.Conflict / Seat.Conflict），`n  进房时从会话落到座位，开局通过 SeatOptions 带进对局；对局中改 ⇒ ROOM_STARTED + `stored for the next match`。
- GET /workshop-conflicts.json：本服务器的数据层还没有包覆盖合并（没有 data.workshopConflicts），因此与 JS「没有索引」时一样回`n  `200 null` + 
o-store；客户端 loadoutSync.loadConflicts 读的就是这个形状（原来 404 也容忍，但这不是服务端该回的答案）。
- 为什么必须有：客户端的 installConflictSync 在**每次 welcome 与编辑之后**都发 
oom.conflict，不回 ok 会落进 `TIMEOUT → RETRY` 的重试环。

### 验证（	ools/smoke-conflict.mjs，9/9 PASS）

- 索引路由 200 null + 
o-store；picks: {} ⇒ ok；不是对象 / id 字符集坏 / 超过 64 条 ⇒ BAD_MSG；`n  没有冲突索引时未知冲突项逐项丢掉（仍 ok）；开局后 ⇒ ROOM_STARTED + `stored for the next match`。
- 回归：smoke-mods 23/23（含与原 JS 装载器逐包 layer/combat/api 全等）、smoke-fever-music 29–30/30、smoke-web-fullmatch ALL PASS (8)。

### 已知差异（有意）

- 没有合并层的冲突索引 ⇒ 冲突选择表恒为空（客户端也不会有可挑的项）。要真做出来得先移植包的 data 覆盖合并（W-B 那一层）。

### 下一步

- 内容集 / 插件层（/cs/<cs16>/index.json、
oom.contentReady / 
oom.consent、welcome.content.plugins）——本 Forge 包 plugins/ 只有 _template，`n  当前没有可观察的行为差；真正缺的是包的 data 覆盖合并（会同时带出 workshopConflicts）。
- 真人浏览器整局。

## Web 服务端：工坊内容合并（W-B 第一层：content 文件）（2026-11-26）

### 本批做了什么

- `PackData.cs`（新）：`shared/workshop.js applyWorkshop` 的**内容文件那一层**逐函数移植 —— `mergeRecord`（整段替换 /
  身份键列表 / 并集 / 递归）、`mergeKeyedList`、`unionList`、`unknownOverrideKeys`、`overlayContentFile`
  （`units` 落进 `backups.units`）、包按 id 字典序合并、`overrides` 才可替换官方 id、包与包撞 id 时不覆盖
  （输家进 `workshopConflicts`）、`reconBondMembers`。
- 内容文件读取按 `normalizeContentFile` 的非 `variants` 分支校验（id 判据 / 记录是对象 / `ID_FIELD_BY_FILE`），坏文件整份跳过。
- 接线：`Program` 先 `Lobby.LoadData`，再 `PackData.Apply(baseData, appDir)`；合并结果**同时**给模拟（`Lobby._data`）
  与 HTTP：包碰过的 `/data/<文件>.json` 送合并体（`no-cache` + ETag + 304），`/workshop-conflicts.json` 送真实索引。

### 验证（`tools/smoke-pack-data.mjs`，30/30 PASS）

- 包碰过的 13 个数据文件（bands/bonds/bosses/chess/choices/effects/enemies/factions/garrisons/items/stages/tokens/waves）
  与 JS `loadData(dir, { workshopDir })` 的合并结果**逐条相等**（`backups` 只比 `units` 子树 —— 本层不含 operators / art 合并）；
  `/workshop-conflicts.json` 与 JS 的 `data.workshopConflicts ?? null` 相等（这版安装没有 id 冲突）；ETag + `If-None-Match` → 304。
- 回归：`smoke-conflict` 9/9、`smoke-fever-music` 29-30/30、`smoke-mods` 22-23/23、`smoke-web-fullmatch` ALL PASS (8)
  （**模拟现在跑的是合并后的数据**，整局仍跑通）。
- 真浏览器：页面 → 开始 → 同盟模拟 → 创建同盟，房间 `ATRJ` 正常出现、无报错（客户端解析合并后的 `/data/*.json` 无异常）。

### 仍未移植（`applyWorkshop` 的后半段）

- `art` / `voices` / `voiceLangs` / `bondIcons` / `itemIcons` / `skins` / `forms` / `fx` / `support` / `operators` /
  `variants` 数据补丁 / i18n 合并体 / 试玩开关与 `chessLookIssues` 报告。
  因此包自带的美术在浏览器里仍回落原版，包声明的新干员也还没进自选池。

### 下一步

- `applyWorkshop` 剩下的合并点（建议顺序：`operators` / `support` → `art`/`skins`/`forms` → `voices`/图标 → `variants` 补丁）。
- 真人浏览器整局。

## Web 服务端：工坊内容合并（W-B 第二层：地图池 / 助战池 / 自选池）（2026-11-26）

### 本批做了什么

- `PackData.cs` 接上 `applyWorkshop` 后半段里**会改数据**的那几格：
  - `linkWorkshopStages` + `ensureReconModes`（复用 Sim 的 `ReconModes.EnsureReconModes`）：包新增的地图追加进它声明的
    `config.modes[*].stages`，重构模式的战场池只认本包声明的地图；
  - `mergeWorkshopSupport`：`data.support.pool[tier]`（`workshop:false` 整条关掉）；
  - `mergeWorkshopOperators`：`backups.diy.ownedPool` / `diy.operators`（条目的解析复用 Sim 里已经移植好的
    `WorkshopSupport.WorkshopSupportEntries` / `WorkshopOperators.WorkshopOperatorEntries`，含形态 / 盟约 / 星级校验）；
  - `stripPackOperators` 的**包声明**通道（`stripDiyOverlaps: true` / `behaviour: diyPoolOverlap=strip`）从自选池摘人。
- 包的清单字段补齐（`support` / `operators` / `behaviour` / `stripDiyOverlaps` / `files`），并按
  `applyWorkshop` 的形状交给上面两个解析器。

### 验证（`tools/smoke-pack-data.mjs`，36/36 PASS）

- 现在逐条对拍的文件：13 个内容文件 + **完整** `backups`（含自选池 operators 与摘除）+ `support` + `config`
  （新增 `mode_recon_abyss` 与 `dev_full_sim` / `my_map` 的战场链），全部与 JS `loadData(dir, { workshopDir })` 相等。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。

### 仍未移植

- `art` / `voices` / `voiceLangs` / `bondIcons` / `itemIcons` / `skins` / `forms` / `fx`（都在 `assets.json` 上）、
  `variants` 数据补丁、i18n 合并体、`chessLookIssues` / 试玩开关之类的报告。
  包自带美术在浏览器里仍回落原版。

### 下一步

- `art` / `skins` / `forms` / `voices` / 图标这几条 `assets.json` 合并；然后是 `variants` 补丁与 i18n 合并体。
- 真人浏览器整局。

## Web 服务端：工坊内容合并（W-B 第三层：素材表 / 外观）（2026-11-26）

### 本批做了什么

- `PackData.cs` 接上 `applyWorkshop` 的素材合并点：
  - `mergeWorkshopVoices`：默认配音 → `assets.audio.voice`，其它配音 → `assets.audio.voiceLangs[lang]`（官方单行/数组都归一后追加，保序去重）；
  - `workshopBondIconIndex` / `mergeWorkshopBondIcons` → `assets.bonds`；`workshopItemIconIndex` / `mergeWorkshopItemIcons`
    → `assets.items`（官方没有这张表时整条跳过）；
  - `workshopArtIndex` / `mergeWorkshopArt` / `mergeWorkshopFlatArt`：`ART_TABLES` 的八张表 —— `chars` / `enemies` /
    `tokens` / `sfxUnits` 字段级合并（spine 再往下一层、`maps` 按 index 逐项），`skills` / `profSub` / `bonds` / `bands`
    是扁平表（条目本身是路径，落点由 `target` 给；`bonds` / `bands` 必须本来就有这张表）；
  - `mergeWorkshopFx` → `assets.silentPhases`（本安装没有包声明，行为惰性但已移植）。
- 包扫描改为**所有** pack.json 可解析的包都参与合并（以前只收有 `content` 的包，会漏掉像 `profession-expansion`
  这种只有 `art` 的包）。

### 验证（`tools/smoke-pack-data.mjs`，49/49 PASS）

- `/data/assets.json` 的 **12 个子树**与 JS `loadData(dir, { workshopDir })` 合并结果逐条相等：
  `audio.voice` / `audio.voiceLangs` / `audio.sfx.units` / `bonds` / `bands` / `items` / `chars` / `enemies` / `tokens` /
  `skills` / `prof.sub` / `silentPhases`。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。

### 仍未移植

- `assets.skins`（`mergeWorkshopSkins`）与 `assets.modForms`（`mergeWorkshopForms`）——这一版安装里两者都有包声明
  （ave-mujica / columbia / dossoles / rimbilliton / skin-supplement 的时装，enemy-ext / mode-recon 的形态），
  所以 `assets.json` 仍不是逐字节全等；`variants` 数据补丁、i18n 合并体、报告类也还在后面。

### 下一步

- `mergeWorkshopSkins` + `mergeWorkshopForms`（做完 `assets.json` 就能整份对拍），然后 `variants` 补丁与 i18n 合并体。

## Web 服务端：工坊内容合并（W-B 第四层：时装 / 形态，assets.json 整份对齐）（2026-11-26）

### 本批做了什么

- `PackData.cs` 补上最后两条素材合并：
  - `mergeWorkshopSkins`：`pack.json.skins[]` → `assets.skins[charId]` 的一列（官方那一列在前，包的按
    `(包 id, 时装 id)` 排序）；外观走 `ART_TABLES.chars` 的 URL 转换、`voices` 逐条换 URL、`sfx` 走 `sfxUnits`；
    同一个 `<charId>|<skinId>` 由包 id 小的赢（`SKIN_COLLISION` 只进报告）；
  - `mergeWorkshopForms`：`pack.json.forms` → `assets.modForms[spineId][formName] = { pack, form }`，
    同一个 `<spine id>|<形态名>` 由包 id 小的赢。

### 验证（`tools/smoke-pack-data.mjs`，52/52 PASS）

- `/data/assets.json` **整份**与 JS `loadData(dir, { workshopDir })` 合并结果相等（不再只是逐子树；`skins` 与
  `modForms` 也逐条相等）。
- 包素材 URL 抽检全部 200：工坊语音（`/workshop-assets/columbia/voice/jp/...mp3`）、时装立绘 / spine
  （`/workshop-assets/ave-mujica/skin/op/...png|.skel`）、盟约图标。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。
- 真浏览器：页面 → 同盟模拟 → 创建同盟，房间 `PESZ` 正常出现；无 `BAD_MSG` / 加载失败横幅（合并后的
  `/data/assets.json` 与 `/data/*.json` 被客户端正常解析）。

### 仍未移植

- `variants` 数据补丁（`applyVariantDataPatches`）、i18n 合并体（`/i18n/<code>.json`）、`notices` 合并体、
  `chessLookIssues` / 试玩开关类的报告，以及 `/workshop-kits` / `/workshop-battle` / `/workshop-resources` 三条路由
  （本安装没有包声明它们，浏览器端也没有引用）。

### 下一步

- `variants` 补丁 + i18n 合并体；之后是真人浏览器整局。

## Web 服务端：工坊 i18n 合并体（`/i18n/<lang>.json`）（2026-11-26）

### 本批做了什么

- `PackData.BuildI18nOverrides`：`server/http/workshop.js buildWorkshopI18nFiles` + `shared/workshop.js
  workshopI18nFiles` / `mergeWorkshopI18n` 的移植 —— 包按 id 排序、**每个语种第一个声明的包赢**；读包内声明的
  JSON，键必须非空、不以 `_` 开头、值必须是字符串（否则整份语种跳过）；与官方 `public/i18n/<lang>.json` 合并时
  **已有键绝不覆盖**（官方译文永远赢），只有官方没有的键按排序追加。
- `Program`：`/i18n/<lang>.json` 送合并体（`no-cache` + ETag `"ws-i18n-<sha1[0..20]>"` + 304）；没有包声明的
  语种仍走静态路径（普通安装逐字节不变）。

### 验证（`tools/smoke-pack-data.mjs`，61/61 PASS）

- 本安装 `profession-expansion` 声明了 en / ja / ko / zh-TW 四份词条：四个 `/i18n/<lang>.json` 都与 JS
  `buildWorkshopI18nFiles(loadWorkshop(...))` 的合并体**逐条相等**。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。

### 仍未移植

- `variants` 数据补丁（`applyVariantDataPatches`；本安装没有任何包声明 `variants`，所以行为上还看不出差别）、
  `workshopNotices`（`/data/notices.json` 的包公告追加）、`chessLookIssues` / 试玩开关类报告，以及
  `/workshop-kits` / `/workshop-battle` / `/workshop-resources` 三条路由（本安装无声明）。

### 下一步

- `workshopNotices`（包公告）与 `variants` 补丁；之后是真人浏览器整局。

## Web 服务端：包公告合并（`/data/notices.json` 的 `workshopNotices` 那一半）（2026-11-26）

### 本批做了什么

- `Notices.cs` 补上 `workshopNotices`：`pack.json.notices.announcement` / `.credits` 两个声明读进合并体 ——
  - 公告：`{ version, date, summary, sections }`，文本按 `cleanText` 规则折叠空白 + 长度上限，小节 / 条目各有上限；
  - 鸣谢：`{ name, note?, url? }`，`url` 必须是 `https://`，按 `name|url` 去重、总数上限 40；
  - 超出公告上限（8）时丢的是**引擎那一端最旧**的几条（包公告更该被看到），与 JS 同。
- `/data/notices.json` 仍由 `StaticSite` 输出这一份合并体（内容源从「只有引擎」变成「引擎 + 各包」）。

### 验证（`tools/smoke-pack-data.mjs`，63/63 PASS）

- `GET /data/notices.json` 与 JS `workshopNotices(loadWorkshop(...), { changelogPath }).body` **整份相等**
  （本安装 `side-story` 声明了公告与鸣谢）。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。

### 仍未移植 / 不再适用

- `variants` 数据补丁：本安装没有任何包声明 `variants`，行为上无可观察差别（要验只能等有这类包）。
- 包的**代码**声明（`kits/*.js`、`server.battle` / `meta` / `room` / `modules`）：原实现是 JS 引擎执行这些模块来改对局，
  C# 引擎无法运行它们 —— 这一层是移植路线的**结构上限**，不是遗漏。`/workshop-kits` / `/workshop-battle` /
  `/workshop-resources` 三条路由也只在有这些声明 / 内容集时才需要，本安装都没有。
- `chessLookIssues` / 试玩开关类：只影响启动日志，不影响数据或协议。

### 下一步

- 真人浏览器整局（数据 / 素材 / 公告 / i18n 四层现在都与 JS 合并结果逐条相等）。

## Web 服务端：`/healthz` 对齐 JS 形状 + build 指纹（2026-11-26）

### 本批做了什么

- `BuildTag.cs`（新）：`server/http/buildTag.js` 的移植 —— 对浏览器真的会读的那几棵树（`public/index.html`、
  `public/js`、`public/css`、`server/sim`、`shared`、`data`）取 `[路径, 字节数, mtime 毫秒]`，排序后 sha1 前 12 位；
  进程内只算一次。客户端 `ui/buildGuard.js` 靠它判断「页面旧了」。
- `/healthz` 改成 `server/http/routes.js healthReport` 的形状：`ok / version / app / uptimeSec / build / content
  { vanilla, sets } / sockets / sessions / rooms / matches / humans / bots / spectators / queued / queuedWaiting /
  queueSize / queueFormed`（装了包时再加 `mods` / `modPacks`），并保留账号 lane 的 `accounts / pendingAvatars /
  bindings`；`Cache-Control: no-store`。
- `Lobby`：`SocketCount` / `SessionCount` / `Stats()`（房间 / 对局 / 真人 / AI / 观战 / 野排队列 / 模组集合）。

### 验证（`tools/smoke-pack-data.mjs`，66/66 PASS）

- `/healthz.build` 与 JS `computeBuildTag(app)` **逐位相同**（同一批文件 ← 同一台机器）。
- `/healthz.content.vanilla` 是 64 位内容集身份、`sets = 0`；十一个计数器齐全且是数字。
- 回归：`smoke-conflict` 9/9、`smoke-mods` 22/22、`smoke-fever-music` 29/29、`smoke-web-fullmatch` ALL PASS (8)。

### 说明

- `?traffic=1` / `modHealth` / `plugins`（受信任插件）三格没有数据源（本服务器没有流量计数 / 包 healthz / 受信任运行时），
  与 JS「没有这些功能时那一格不出现」同形。
- 客户端只在首次 `/healthz` 记下 `build`（`status: 'first'`）→ 之后相同即 `current`，不会触发刷新；
  浏览器之前已在同一台服务器上验证过页面与建房。

### 下一步

- 真人浏览器整局（服务端对外面现在与 JS 形状逐条对齐：数据 / 素材 / i18n / 公告 / healthz）。

## 真人浏览器：进入对局（全量模拟单人局）（2026-11-26）

### 做了什么

- 起服务器后用真浏览器按用户路径走：标题 → 开始 → 全量模拟 → 开始模拟。

### 结果

- 单人局创建成功并**真正进入对局界面**：3D 战场已渲染、帧率约 34 ms、快照计数在推进、`PROTOCOL START 协议启动`
  阶段提示与开发者面板都在；没有 `BAD_MSG` / 加载失败横幅。
- 服务器日志同时显示对局页正在正常取素材（`/assets/local/ui/battle/frozen_icon.png`、
  `/media/sfx/...`），说明合并后的数据与静态 / 媒体路由在真实对局里都通。

### 验证边界

- 「整局打到 RESULT」仍由 `tools/smoke-web-fullmatch.mjs`（真实服务器 + 协议全链路，ALL PASS 8）兜底；
  浏览器这一趟只到「进入并运行战斗」，没有打到结算（真人操作一局要十几分钟，不属于自动化冒烟）。

## Web 服务端：工坊口径数据通道（`variants.json` 字段级补丁）（2026-11-26）

### 本批做了什么

- `PackData.cs` 接上 `shared/workshop.js` 的**口径数据通道**（DESIGN §28.51）：
  - `TryReadVariantFile`（`normalizeVariantDataFile`）：形状 `{ "<axis>": { "<file>": { "<id>": patch } } }` ——
    轴名必须是 `VARIANT_AXES` 的键（**查 `Stronghold.Sim.Variants`，不抄第二张表**）、文件必须是
    `WORKSHOP_CONTENT_FILES` 且不是 `variants` 自己、记录 id 过 id 判据、补丁是非空对象；任一条不合格整份跳过；
  - `MergeVariantPatches`（`applyVariantDataPatches`）：在**所有包的内容都并完之后**、`reconBondMembers` /
    `linkWorkshopStages` 之前执行；轴由 `mergeVariantDecls` 的规则裁决（包 id 字典序小的赢，只有赢家的表生效）；
    一条记录都不新增 —— 目标必须在合并后的数据里、补丁只能写记录已有的键，否则点名拒绝并跳过；
    落点与 content 同一张表（`units → backups.units`），逐层浅复制，`data/*.json` 基线一个字节不动。
- `pack.json.variants` 的声明由 `LoadPacks` 读入（`Stronghold.Sim.Variants.ParseVariantsDecl` 归一化，缺省选项自动补齐）。
- 口径的对局侧接线（`server/index.js workshopMods` + `lobby.js` 的 `mods: room.modSet || this.modSet`）：
  - `ModCatalog.IdentityOf` 在声明过时附上归一化的 `variants`（`welcome.mods.packs[].variants`，客户端
    `roomMods.js` 与 `Match` 都从这一格合成；不进摘要，只进包身份哈希）；
  - `Lobby` 建房时把 `room.ModSet ?? _processModSet` 作为 `opts.mods` 交给 `MatchSession` ——
    `MatchBootstrap` 用它合成 `variants` / `behaviour`，`MatchGameData` 据 `deploy=max` 把**这一局**的
    `config.economy.deployCap` 抬到 12（`data/*.json` 基线不动）。漏掉这一行 = 声明过的轴在局内静默不生效。

### 验证（`tools/smoke-variants.mjs`，16/16 PASS；`smoke-pack-data` 66/66 PASS）

- 合成 app `artifacts/variant-app`（`data/public/server/shared` 是指向发行包的目录联接，`workshop` 里只有
  `synth-variants` —— dev-ext 的副本 + `variants: [{axis:"deploy",default:"max"}]` + `variants.json`）：
  `/data/stages.json` / `waves.json` / `backups.json` / `config.json` / `chess.json` 与 JS
  `loadData(dir, { workshopDir })` 逐条相等；`dev_full_sim.weight` 由 0 补成 1，`active` 等其它字段不动；
  `data/stages.json` 磁盘基线仍是 0（补丁没有漏进官方文件）。
- 同一份 `variants.json` 里再放两条坏补丁（目标缺失 / 记录没有的键）：两条都在日志里点名拒绝，其余补丁照常生效，
  合并结果仍与 JS 相等 —— 拒绝是**逐条**的，不是整份回滚。
- 对局层：`welcome.mods.packs` 里 `synth-variants` 带 `variants: [{axis:"deploy",default:"max",name:null,desc:null}]`；
  建房开局后第一帧 `m.private.deployCap === 12`。

### 仍未移植 / 不再适用

- 包的**代码**声明（`kits/*.js`、`server.battle` / `meta` / `room` / `modules`）仍是移植路线的结构上限。

### 下一步

- 数据层现在与 JS 合并结果逐条相等（内容 / 素材 / i18n / 公告 / 口径补丁），口径也接到了对局；剩余是报告类日志。

## Web 服务端：装载期依赖 / 冲突裁决（`adjudicatePackGraph` 接线）（2026-11-26）

### 本批做了什么

- `WorkshopSet.cs`（新）：`shared/workshop.js adjudicatePackGraph`（实现早已在 `Stronghold.Sim.WorkshopGraph`）的
  **装载期接线** —— 扫一遍 `pack.json`，把 `id` / `version`（缺省 `0.0.0`）/ `dependencies` / `conflicts` 交给裁决器，
  得出真正装载的 id 集合；拒绝理由按 JS 的形状打进启动日志（`[workshop] "beta" refused: conflicts with "alpha" …`）。
  按 workshop 目录缓存（包集合在装载期固定，与 JS 同）。
- 把这份集合接到 JS `server/index.js` 的**同一个裁剪点**覆盖的每一个读者：
  - `PackData.LoadPacks`（内容 / 素材 / 口径合并，以及 `BuildI18nOverrides` 的包扫描）；
  - `ModCatalog`（`welcome.mods` / `/mods/catalog.json` / `/mods/file/…` 的清单）；
  - `PackPanels`（面板 / 主题 / `/workshop-assets/` 的目录表）；
  - `MusicLibrary`（`/api/music` 的工坊曲目）；
  - `Notices`（包公告 / 鸣谢）。
  被拒绝的包因此**一个字节都不进**数据、身份、素材、音乐与公告 —— 与 JS「不在 `loadedForPayloads.packs` 里」一致。

### 验证（`tools/smoke-graph.mjs`，13/13 PASS）

- 合成 app `artifacts/graph-app`（`tools/make-graph-app.mjs` 生成：三个包都是 dev-ext 试验场关卡的副本）：
  `alpha` 与 `beta` 互斥（id 小 ⇒ 保留）、`beta` 判负、`gamma` 依赖不存在的包 ⇒ 拒绝；
  JS `loadWorkshop` + `adjudicatePackGraph` 的 kept/refused 与 C# 完全一致（理由也点名）。
- `/data/stages.json` 与 JS `loadData(dir, { excludePacks })` 逐条相等：只有 `graph_alpha_stage` 进合并体；
  `welcome.mods.packs` / `/mods/catalog.json` / `/healthz.modPacks` 只认 kept（1 个包）；
  被拒包的 `/api/music` 曲目与 `/workshop-assets/…` 都不可见（404），保留包的素材照常 200。
- 回归：`smoke-pack-data` 66/66、`smoke-conflict` 9/9、`smoke-mods` 23/23、`smoke-fever-music` 30/30、
  `smoke-variants` 16/16、`smoke-web-fullmatch` 8 项全过（code RKKP）。

### 仍未移植 / 不再适用

- 启动装配的另外两个裁剪点：`modRegistry`（操作者的启用 / 禁用文件）与 `preDispatch` 钩子装载失败后的整包移出
  —— 后者依赖 JS 模块的 `import`，属移植路线的结构上限；前者是运维开关，尚未移植。
- 报告类日志（`chessLookIssues` / `traitGrants` / 试玩开关 / `stripPackOperators` 的报告字段）。

### 下一步

- `modRegistry` 的启用 / 禁用（`server/modRegistry.js`）能独立成批；其余只剩报告类日志。

## Web 服务端：操作者登记册（`mod-registry.json` 的启用 / 禁用）（2026-11-26）

### 本批做了什么

- `ModRegistry.cs`（新）：`server/modRegistry.js` 的**读**那一半 —— 从状态根读 `mod-registry.json`，
  校验版本 / `packs` 形状 / 合法包 id / `state ∈ {enabled, disabled}`，坏条目按名字丢掉并记一条日志
  （`[mod-registry] … (dropped)`）。文件不在 = 空登记册：**不在登记册里的包 = 启用**（禁用是操作者的一次明确动作）。
- `WorkshopSet`：登记册在**依赖裁决之前**生效（JS 的 `applyModRegistry` → `adjudicatePackGraph` 同一顺序）——
  被禁用的包记一行 `[mod-registry] "delta" disabled (workshop/delta/) — not loaded`，然后不进裁决集合，
  它的依赖方按「缺失依赖」级联拒绝。`Program` 启动时把 `--state` / `SP_STATE_DIR` 交给 `WorkshopSet.StateRoot`
  （登记册住在状态根，**永不在** `workshop/` 包根里）。
- 写登记册（CLI / 编辑器的 import / enable / disable / rollback）不在服务器里，与 JS 的分工一致。

### 验证（`tools/smoke-graph.mjs`，15/15 PASS）

- 合成 app 扩到五个包：`alpha`（保留）、`beta`（互斥判负）、`gamma`（缺依赖）、`delta`（登记册禁用）、
  `epsilon`（依赖 delta ⇒ 级联拒绝）。JS 侧按 `loadWorkshop` → `applyModRegistry` → `adjudicatePackGraph`
  → `loadData({ excludePacks })` 算期望值，与 C# 完全一致（禁用 / 拒绝的日志顺序也相同）。
- `/data/stages.json` 逐条等于 JS：只有 `graph_alpha_stage` 进合并体；`welcome.mods.packs` / catalog /
  `/healthz.modPacks` 只认 kept；被禁用包的 `/workshop-assets/…` 404、`/api/music` 无其曲目。
- 回归：`smoke-pack-data` 66/66、`smoke-conflict` 9/9、`smoke-mods` 23/23、`smoke-fever-music` 30/30、
  `smoke-variants` 16/16、`smoke-web-fullmatch` 8 项全过（code CNRY）。

### 仍未移植

- `preDispatch` / `server.modules` / `server.battle` / `server.room` 装载失败后的整包移出 —— 依赖 JS 模块的
  `import`，属移植路线的结构上限。
- 报告类日志（`chessLookIssues` / `traitGrants` / 试玩开关 / `stripPackOperators` 的报告字段）。

## Web 服务端：按房间物化的数据面（`server/roomAssets.js` + `/room-data/<摘要>/`）（2026-11-26）

### 本批做了什么

- `RoomAssets.cs`（新）：`server/roomAssets.js` 的移植 —— 声明了自己模组集合的房间跑「官方 + 它点名的那几个包」，
  没声明（或声明全部）时返回**进程级那一份本体**；按摘要（无摘要时按排序 id 串）缓存物化结果。
  `PackData.Apply` 新增 `onlyIds` 参数（裁剪发生在依赖裁决之后，被禁 / 被拒的包不会在这里复活）。
- `Program`：`GET /room-data/<摘要>/<文件>.json` —— 只有**真的有房间声明过的**摘要可答；文件名白名单就是
  `DATA_FILES`（16 个，`support` 不在里面，与 JS 一样 404）；ETag `"room-<sha1(摘要+文件体)[0..20]>"`、
  `no-cache`、304 / HEAD / 404 与 JS 的 `/room-data/` 分支逐字相同。
- `Lobby`：建房与 `room.mods` 变更时立刻物化（与 JS 同两个时点）；对局 `opts.data` / `MatchSession` 的数据、
  以及房间内的 `room.conflict` 检查都改用 `ForRoom(room.ModSet)`。
- **修了一处纯度缺口**：`PackData.Apply` 以前直接在 `baseData` 的嵌套容器上合并（顶层浅拷贝），等于改到了调用方的
  官方数据 —— 按房间物化时「官方那一半」必须**不带**任何包，否则第二个房间会看到第一个房间的内容。现在 `Apply`
  先把官方数据深拷贝一份再合并（`applyWorkshop` 的纯函数性质）。
- `workshopConflicts` 现在是合并数据里的一个键（JS `out.workshopConflicts = index`），不再只存在于 `PackData.Conflicts`。

### 验证（`tools/smoke-room-data.mjs`，26/26 PASS）

- 真实发行包、子集 `['dev-ext']`：`room.state.mods` 就是这个子集；`/room-data/<摘要>/{stages,waves,config,backups,
  chess,assets}.json` 与 JS `loadData(dir, { workshopDir, excludePacks: 其余包 })` 逐条相等（= 只并 dev-ext），
  且与进程面不同（别的包的干员素材不在）；ETag + `If-None-Match` → 304。
- 404 分支与 JS 一致：`support` / `workshopConflicts` / 不存在的文件名 / 未登记摘要 / 坏摘要 / 缺摘要段。
- 子集房间真的开得了局（收到 `m.public`），证明对局跑在物化后的那份数据上。
- 回归：`smoke-pack-data` 66/66、`smoke-conflict` 9/9、`smoke-mods` 23/23、`smoke-fever-music` 30/30、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-web-fullmatch` 8 项全过（code GVQZ）。

### 仍未移植 / 不再适用

- 物化结果里的 **kits / tokenKits / modules 裁剪**：这两个键空间是包声明的 JS 代码，属移植路线的结构上限
  （C# 引擎不执行它们）。
- 报告类日志（同上）。

## Web 服务端：素材内容哈希 + 三张清单视图（`assetIndex.js` / `assetViews.js`）（2026-11-26）

### 本批做了什么

- `AssetIndex.cs`（新）：`server/http/assetIndex.js` 的移植 —— `public/assets` + `public/fonts`（约 3.4 万文件、
  1.2 GB）的内容哈希（sha256 前 16 位）：开服 1 秒后**后台**构建；复用 `.cache/asset-hashes.json`（路径 + size + mtime，
  未变文件只 stat）；只在这份文件仍带着当时的 size / mtime 时给哈希，否则回 null 并请一次重扫（10 秒间隙）；
  Spine 模型哈希 = 成员哈希按 `\n` 拼接后的 sha256 前 16 位。
- `AssetViews.cs`（新）：`server/http/assetViews.js` 的移植 —— `/data/assets.json`、`/data/local-assets.json`、
  `/data/local-fx.json` 的**服务视图**：每个美术 URL 带上内容哈希段（Spine 的骨架 / 图集 / 贴图共用模型的哈希）；
  包合并体（`PackData.JsonOverrides`）优先；本地干员素材（`mergeLocalChars`）先并进 `assets.json`；
  索引代次 / 文件大小 / mtime 变了就重建；ETag 是 `"<sha1 前 16 位>"`、`no-cache`。
- `StaticSite`：`/assets/~<hash>/…`、`/fonts/~<hash>/…`、`/media/~<hash>/…` 的哈希段被剥掉后，按索引校验 ——
  哈希确实点名这些字节（文件自己的或它所属模型的）⇒ `immutable`；否则 `no-cache`（错哈希不 404，与 JS 同）；
  不带哈希段的美术文件 ETag 就是内容哈希。

### 验证（`tools/smoke-asset-index.mjs`，14/14 PASS；`smoke-pack-data` 66/66 PASS）

- JS 侧用**同一份** `.cache/asset-hashes.json` 跑 `createAssetIndex.refresh()` + `createManifestViews`（override =
  包合并体），三张清单视图与 C# 实际回答**逐条相等**；带哈希 URL 200 + `immutable`、错哈希 200 + `no-cache`、
  普通 URL 的 ETag = 内容哈希、`/media/~<hash>/…` 同样通过。
- `smoke-pack-data` 的 assets 段改成「去掉哈希段 + 按 JS 的 `mergeLocalChars` 并进本地素材」后逐条相等。
- 回归：`smoke-pack-data` 66/66、`smoke-conflict` 9/9、`smoke-mods` 23/23、`smoke-fever-music` 30/30、
  `smoke-room-data` 26/26、`smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-web-fullmatch` 8 项全过（code JTRX）。
- **真浏览器**：标题画面与 3D 战场（全量模拟单人局）都正常渲染，实际请求走
  `/assets/~d4a90301d39bf6da/ui/entry/bkg_01.png` 这类带哈希的 URL，没有加载失败横幅。

### 仍未移植 / 不再适用

- 可选部署开关：`SP_ASSET_CDN` / `SP_WORKSHOP_CDN`（清单里的 CDN 改写）、`resourcePolicy: cache-only`、`SP_ASSET_INDEX=0`
  —— 本安装都没用；C# 侧固定按「索引开、无 CDN」运行。
- 报告类日志（`chessLookIssues` / `traitGrants` / 试玩开关 / `stripPackOperators` 的报告字段）。

## Web 服务端：「大型资源」备用源的同源代理（`/asset-pack/<file>`）（2026-11-26）

### 本批做了什么

- `AssetPack.cs`（新）：`server/assetPack.js` 的移植 —— 客户端只跟同源说话（页面 CSP 是 `connect-src 'self'`），
  跨域那一跳由服务端按 `data/asset-pack.json` 声明的源**按序回退**取字节并流式转发：
  - **文件名白名单**：`<file>` 必须逐字等于某个 `groups[].file`，否则 404（不泄漏配置细节）；
  - **前缀锚定（SSRF 约束）**：候选源由 `releaseBase/<tag>` 与 `mirrors[]` 拼出来，拼出来的 URL 必须仍以那个前缀
    开头；前缀禁 `..` 段、userinfo、反斜杠 / 空白 / 控制字符、非 http(s)（每一条都在 `tried` 里点名）；
  - **超时 / 体积 / 限流**：上游 15 秒无数据即断；响应体按该组声明的 `bytes × 1.2` 封顶；端点按客户端地址
    每秒 1、突发 2，超了 429 + `Retry-After: 1`；
  - 没有配置 ⇒ 404 `NOT_CONFIGURED`；全源失败 ⇒ 502 `UPSTREAM_FAILED` + 逐源理由；只读（GET / HEAD）。
- `Program`：`/asset-pack/` 前缀在任何数据 / 静态路由之前认领。

### 验证（`tools/smoke-assetpack.mjs`，17/17 PASS）

- 合成 app（`tools/make-assetpack-app.mjs`）：`data/asset-pack.json` 指向本脚本自己起的假上游 ——
  `g.zip` 正常下载（字节 / Content-Type / no-store / Content-Length 全对）、`HEAD` 无正文、
  `fallback.zip`（releaseBase 404 → mirror 命中）、`big.zip`（声明体积超上限 ⇒ 502）、
  `missing.zip`（全源 404 ⇒ 502 且 `tried` 同时含 releaseBase / mirror 与两条不合格前缀的理由）；
  候选表逐条与 JS `upstreamCandidates`（source / url / 被拒理由）一致；
  未声明文件名 / 带分隔符 ⇒ 404；突发内前两个 200、第三个 429；没有配置的 app ⇒ `NOT_CONFIGURED`。
- 回归：`smoke-pack-data` 66/66、`smoke-asset-index` 14/14、`smoke-web-fullmatch` 8 项全过（code XUXD）。

### 仍未移植

- `server/largeAssets.js`（`/assets-status.json` / `/assets-list.json` / `/assets-redownload.json`：起服后台跑
  `tools/large-assets.mjs --repair` 并广播进度）—— 下一批。
- 报告类日志（同上）。

## Web 服务端：大型资源核对 / 补齐的状态与面板端点（`server/largeAssets.js`）（2026-11-26）

### 本批做了什么

- `LargeAssets.cs`（新）：`server/largeAssets.js` 的移植 ——
  - 起服（`ApplicationStarted`）后**后台**跑 `tools/large-assets.mjs --repair --json`（`SP_LARGE_ASSETS=off` 关掉）；
    stdout 的 NDJSON 收进状态机（off / checking / ok / repairing / needs-attention / unavailable / failed），stderr
    的人话原样转进控制台；停机时收掉子进程（`ApplicationStopping`）。node 取 `SP_NODE` → 发行包自带
    `node/node.exe` → PATH；
  - `GET /assets-status.json`：与 JS `largeAssetsStatus()` 同形状（enabled / phase / mode / target / startedAt /
    finishedAt / base / totals / progress / repaired / failed / note / running / busy / listCached / 末 8 条 recent 与
    failures），`no-store`；
  - `GET /assets-list.json`：跑一次 `--list --json`（5 秒缓存）并附上同一份 status；工具失败 ⇒ 503
    `LIST_UNAVAILABLE`；
  - `GET /assets-redownload.json?target=…`：单飞（忙 ⇒ `started:false`），target 只认 `all` / 组名 / `assets/...`
    路径（与 JS 同一条正则），响应里照实回声；`SP_LARGE_ASSETS=off` ⇒ `{started:false, reason:'DISABLED'}`。
- 顺带补上引擎 HTTP 面的总门：非 GET / HEAD ⇒ 405（`server/http/routes.js` 顶部那条）。

### 验证（`tools/smoke-largeassets.mjs`，18/18 PASS）

- 合成 app（`tools/make-largeassets-app.mjs`，假 `tools/large-assets.mjs`）：核对状态最终 `phase ok / repaired 1 /
  failed 0`、`recent` 收进 file 事件、`note` 是快照那句、核对子进程只起一次；`/assets-list.json` 回清单 + status 且
  5 秒内复用（`--list` 只跑一次）；重下真的带 `--force --only local/scene`、忙时第二次 `started:false`、重下后清单
  缓存作废、不合形状的 target 落回 `all`；`SP_LARGE_ASSETS=off` 的服务器状态 off / 重下 DISABLED / 清单 503；POST ⇒ 405。
- 真实发行包：起服后 `/assets-status.json` 很快到 `phase ok`（19067 个文件 / 973.0 MB，全部完整），stderr 的
  `[大资源] 清单 19067 项 / 973.0 MB` 照常进控制台。
- 回归：`smoke-pack-data` 66/66、`smoke-asset-index` 14/14、`smoke-room-data` 26/26、`smoke-mods` 23/23、
  `smoke-web-fullmatch` 8 项全过（code GPGK）。
- **真浏览器**：标题屏右上角「资源」面板打开后显示「大型资源（地图与场景）共 19067 个文件 · 973.0 MB · 完整」
  与 11 个分组；`/assets-status.json` / `/assets-list.json` 均 200、无失败请求。

### 仍未移植 / 不再适用

- `SP_LARGE_ASSETS_SCOPE` / `SP_LARGE_ASSETS_MIN` 只是透传给工具的环境变量（工具自己读），C# 侧不需要处理。
- 报告类日志（`chessLookIssues` / `traitGrants` / 试玩开关 / `stripPackOperators` 的报告字段）。


## Web 服务端：装载期声明判据 + 报告日志（`server/workshop.js` 的形状判据 / `server/data.js` 的报告）（2026-11-26）

### 本批做了什么

- `PackGates.cs`（新）：`loadWorkshop` 里那十条**声明判据**的移植（形状合法、语义照样可以死）：
  `client.panels/screens`（模块 `.js` / 样式 `.css`）、`server.meta/battle/room`（路径 + 模块存在）、
  `server.modules[].entry`、`i18n`（文件在、值是字符串、键非空且不以 `_` 开头）、`notices.announcement/credits`、
  `fx.manifest`（在包 `assets/` 下、JSON 对象带 `groups` 对象）、`playtest.directToHand`（本包 `chess.json`
  的顶层键 ∪ `overrides` 里的 `chess:<id>`）。相对路径一律 `ResolveRel`（拒绝空/绝对/`..`/点段/越出包目录）。
  拒绝码与 JS 逐条相同：`CLIENT_BAD_PANEL_MODULE` / `CLIENT_BAD_PANEL_STYLE` / `CLIENT_BAD_SCREEN_MODULE` /
  `CLIENT_BAD_SCREEN_STYLE` / `<KEY>_BAD_PATH` / `<KEY>_BAD_MODULE` / `MODULES_BAD_ENTRY` / `I18N_BAD_FILE` /
  `I18N_BAD_VALUE` / `NOTICES_BAD_PATH` / `NOTICES_BAD_FILE` / `FX_BAD_MANIFEST` / `FX_MANIFEST_BAD` /
  `PLAYTEST_UNKNOWN_CHESS`。
- `WorkshopSet.Adjudicate` 的顺序与 JS 装配路径一致：禁用（登记册）→ **声明判据**（本批）→ 依赖裁决；
  被判据拒绝的包日志 `[workshop] <dir>: <CODE>: <reason>`，不进 kept 集合（数据 / 面板 / 素材 / 工坊资产都不再认它）。
- `PackData` 的报告通道补齐（`server/data.js` 打印的那三类）：
  - `report.errors`：内容层的 `PACK_ID_COLLISION` / `OFFICIAL_ID_COLLISION` / `UNKNOWN_OVERRIDE_FIELD`，以及
    art（对象表 / 扁平表）`ASSET_COLLISION`、`bonds.` / `items.` 图标 `ASSET_COLLISION`、`SKIN_COLLISION`、
    `FORM_COLLISION` —— 文案逐字照抄 JS，`definedBy` 点名占住的一方；
  - `report.looks`（干员 / 怪物没有模型）与 `report.traitGrants`（`trait.grantsBonds` 无效）改为**先收集后打印**，
    打印次序与 `server/data.js` 一致：摘要 → errors → looks → traitGrants；
  - 摘要里的 `refused` 现在数的是 `report.errors.length`（真实安装 55，与 JS 的 `55 rejected record(s)` 同数）。
- 顺带：`Console.OutputEncoding = UTF-8`（Windows 重定向默认代码页会把 JS 文案里的 `—` 打成 `??`）。

### 验证

- **真实发行包逐行对拍**：用原版 `server/data.js loadData(dir, { workshopDir })` 取 17 包的报告基线
  （116 条 WARN），与本服务器启动日志的非摘要 `[workshop]` 行比对 —— **116/116 完全一致（内容 + 顺序）**；
  拒包为 0（17 个包全部装载），`content overlay: 17 pack(s), 506 added, 30 overridden, 55 refused`。
- `tools/smoke-gates.mjs` 15/15（12 个合成坏包：kept 集合与 JS `loadWorkshop` 相同、十条拒绝码逐条命中启动日志）。
- 回归：`smoke-pack-data` 66/66、`smoke-asset-index` 14/14、`smoke-mods` 23/23、`smoke-room-data` 26/26、
  `smoke-web-fullmatch` 8 项 ALL PASS、`smoke-conflict` 9/9、`smoke-fever-music` 30/30、`smoke-variants` 16/16、
  `smoke-graph` 15/15（起服带 `--state artifacts/graph-app/state`）。

### 仍未移植

- `normalizePackManifest` 的**清单形状层**（`combat: true` / `registers` / `uses` / screens `route` 等先于内容判据的拒绝）；
- `assets` 容器的 sha256 / sidecar 校验与 `assets.mirrors` 摘要核对、`assets` 门（`assetsIssues`）；
- `workshopSummary` 的**逐包文案**（当前摘要只有总数）；`MANIFEST_MISSING`、playtest id 撞车、variants 补丁错误、
  support `FOREIGN_OPERATOR` / `TIER_UNKNOWN` 等 report.errors 通道（真实安装上为 0 条，未触发）；
- 包代码执行（`kits/*.js`、`server.battle/meta/room/modules`）—— 结构上限，见上文。

## Web 服务端：装载器改读归一化清单（`normalizePackManifest` 的形状层接线）（2026-11-26）

### 本批做了什么

- `WorkshopSet`（装载集合的唯一来源）现在跑**清单形状层**：
  - 枚举非点目录并按目录名排序（`loadWorkshop` 的行序）；`pack.json` 缺失 / 不可读逐条点名（带 `plugin.json`
    的目录静默跳过）；
  - `Stronghold.Sim.WorkshopNormalize.NormalizePackManifest(raw, dirName, { hasAssets })` 拒绝即不装载，
    日志 `[workshop] <dir>: <CODE>: <detail>`（顶层键闭集 / BAD_PACK_ID / PACK_ID_MISMATCH /
    UNKNOWN_CONTENT_FILE / VOICE_* / ASSETS_NEED_LICENSE / EMPTY_PACK / *`_NEEDS_COMBAT` / ENABLED_BAD_SHAPE …）；
  - `target: "stardust"` 只认识（info 一行，不进装载集合）；`enabled: false` 走 `shared/enabled.js packEnabled`
    （`ENABLED_FALSE`，连内容文件都不读）；
  - 依赖裁决的拒绝日志前缀改成 JS 的 `[mod-registry] "<id>" refused: …`。
- `WorkshopSet.LoadedPacks(appDir)`：返回**通过全部闸门且裁决保留**的包（id → 归一化清单 + 目录），按 id 排序。
  `PackData.LoadPacks` 改读这一份 —— content / overrides / voices / voiceLangs / bondIcons / itemIcons / art /
  skins / forms / operators / support / behaviour / i18n / fx / variants 全部用归一化值（与 `applyWorkshop`
  读的是同一份），不再自己解析原文清单。`variants` 直接用归一化 decl，不重复解析。

### 验证（`tools/smoke-manifest.mjs`，21/21 PASS）

- 合成 app（`tools/make-manifest-app.mjs`，16 个目录）：JS `loadWorkshop` 与服务器装载集合相同（只有 `okpack`）；
  13 条拒绝逐条同名同码（UNKNOWN_CONTENT_FILE / BAD_PACK_ID / VOICE_NEEDS_ASSETS / BEHAVIOUR_NEEDS_COMBAT /
  ENABLED_FALSE / EMPTY_PACK / ENABLED_BAD_SHAPE / PACK_ID_MISMATCH / META_NEEDS_COMBAT / ASSETS_NEED_LICENSE /
  `pack.json is missing` / PACK_UNKNOWN_FIELD / VARIANTS_NEED_COMBAT）；`stardust` 只在日志里以 foreign 出现、
  `pluginonly` 静默、`/healthz.modPacks=1`、`welcome.mods.packs` 与 `/mods/catalog.json` 都是 `['okpack']`。
- 真实 17 包：全部仍装载（形状层 0 拒绝），报告行与 JS `server/data.js` 仍 **116/116（内容 + 顺序）全等**，
  `content overlay: 17 pack(s), 506 added, 30 overridden, 55 refused`；`smoke-pack-data` 66/66（合并体逐条相等，
  证明归一化清单喂给合并层与 JS 同结果）。
- 回归：`smoke-gates` 15/15、`smoke-graph` 15/15、`smoke-variants` 16/16、`smoke-mods` 23/23、
  `smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-conflict` 9/9、`smoke-fever-music` 30/30、
  `smoke-web-fullmatch` 8 项 ALL PASS；面板清单仍是 17 个。

### 仍未移植

- `assets` 门（`assetsIssues`：容器 sha256 / sidecar / `assets.mirrors` 摘要核对）与 `voiceCdn` 取字节；
- `workshopSummary` 的逐包文案；`MANIFEST_MISSING` / playtest id 撞车 / variants 补丁错误 / support
  `FOREIGN_OPERATOR` / `TIER_UNKNOWN` 等 report.errors 通道（真实安装 0 条）；
- 包代码执行（`kits/*.js`、`server.battle/meta/room/modules`）—— 结构上限。

## Web 服务端：资源声明门（`assetsIssues` / `assetsMirrorIssues`）（2026-11-26）

### 本批做了什么

- `PackGates.CheckAssets`（新）：`server/workshop.js assetsIssues` 的移植 —— 声明的 `assets.container` / `assets.manifest`
  必须真的在包里、是文件；容器的字节必须**就是**旁挂 `<container>.<verify>`（缺省 sha256）里的 64 位摘要：
  - 容器 / 清单不在 ⇒ `ASSETS_BAD_CONTAINER` / `ASSETS_BAD_MANIFEST`（整包拒绝）；
  - 声明了 verify 却没有可解析的旁挂摘要 ⇒ `ASSETS_VERIFY_UNAVAILABLE`；
  - 摘要对不上 / 容器读不动 ⇒ `ASSETS_VERIFY_FAILED`；
  - 流式 SHA-256（`SHA256.HashData(stream)`，64 KiB 级别），几百 MB 的容器不整份读进内存；通过时把摘要带回。
- `PackGates.MirrorIssues`（新）：`assetsMirrorIssues` —— 每条 `assets.mirrors[].sha256` 必须等于包内容器的摘要；
  对不上的那条**只停用镜像**（`ASSETS_MIRROR_DIGEST_MISMATCH`），**不拒包**；摘要没建立时 `ASSETS_MIRROR_NO_DIGEST`。
  服务端不发任何网络请求（取字节的是客户端）。
- `WorkshopSet`：`assets` 门排在其余声明判据**之前**（与 JS 组合 `gateIssues` 的第一条一致），失败即整包不装载；
  通过的包再逐条打印被停用的镜像。

### 验证（`tools/smoke-assetsgate.mjs`，11/11 PASS）

- 合成 app（`tools/make-assetsgate-app.mjs`）：六个包 —— `nocontainer` / `nomanifest` / `nosidecar` / `badsidecar` /
  `baddigest` / `good`。JS `loadWorkshop` 与服务器装载集合相同（只有 `good`）；六条错误逐条同名
  （`ASSETS_BAD_CONTAINER` / `ASSETS_BAD_MANIFEST` / `ASSETS_VERIFY_UNAVAILABLE` ×2 / `ASSETS_VERIFY_FAILED` /
  `good` 的 `ASSETS_MIRROR_DIGEST_MISMATCH`）；`/healthz.modPacks=1`、`welcome.mods.packs` 与
  `/mods/catalog.json` 都是 `['good']`。
- 真实 17 包（没有一个声明 `assets`，这一步零开销）：装载 / 报告行 / 合并体全部不变 ——
  报告 116/116（内容 + 顺序）、`content overlay: 17 pack(s), 506 added, 30 overridden, 55 refused`、
  `smoke-pack-data` 66/66。
- 回归：`smoke-mods` 23/23、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-conflict` 9/9、
  `smoke-fever-music` 30/30、`smoke-web-fullmatch` 8 项 ALL PASS、`smoke-gates` 15/15、`smoke-manifest` 21/21。

### 仍未移植

- 资源**服务面**的摘要消费：`welcome.modAssets[].digest` / `X-SP-Resource-Sha256` 头 / `assetsDigest` 进身份哈希
  （本批只算摘要做校验，没有把它交给客户端）；
- `server.preDispatch` 的装载期判据（`preDispatchIssues`：模块 / 策略文件、`intercepts` 必须是本机协议里的类型）；
- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；包 JS 执行（结构上限）。

## Web 服务端：`server.preDispatch` 声明判据（`preDispatchIssues`）（2026-11-26）

### 本批做了什么

- `PackGates.CheckPreDispatch`（新）：`server.preDispatch = { module, policy, intercepts }` 的装载期判据 ——
  - `module` / `policy` 必须解析得到包内文件（路径穿越 / 绝对路径 ⇒ `PREDISPATCH_BAD_PATH`，形状层已先拒一次）；
  - 模块不在 ⇒ `PREDISPATCH_BAD_MODULE`；策略不在 / 不是 JSON / 不是 **对象** ⇒ `PREDISPATCH_BAD_POLICY`；
  - `intercepts` 每一条必须是本机协议的消息类型（`Stronghold.Sim.ProtocolC2S.C2S` 的键）⇒ 否则 `PREDISPATCH_UNKNOWN_TYPE`。
  - 判不到的两件仍留给装配路径：模块能不能 `import`、`validatePolicy` 的意见（本服务器不执行包代码）。
- `PackGates.Check` 的 `playtest.directToHand` 一块**挪到最前**（`loadWorkshop` 的先后：试玩名单先于面板 / 资源 /
  其余声明判据），多违例时首条日志与 JS 一致。
- `WorkshopSet` 的判据顺序：`assets` → `preDispatch` → 其余声明判据（与 JS 组合 `gateIssues` 的顺序一致）。

### 验证（`tools/smoke-predispatch.mjs`，11/11 PASS）

- 合成 app（`tools/make-predispatch-app.mjs`）：七个包 —— `badmodule` / `badpath` / `badpolicy` / `badpolicyjson` /
  `badpolicytype` / `unknownintercept` / `good`。JS `loadWorkshop` 与服务器装载集合相同（只有 `good`）；
  六条拒绝逐条同名（`PREDISPATCH_BAD_MODULE` / `_BAD_PATH` / `_BAD_POLICY` ×3 / `_UNKNOWN_TYPE`）；
  `/healthz.modPacks=1`、`welcome.mods.packs` 与 `/mods/catalog.json` 都是 `['good']`。
- 真实 17 包（没有包声明 `preDispatch`）：装载 / 报告 116/116（内容 + 顺序）/ `pack-data` 66/66 全部不变。
- 回归：`smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 11/11、`smoke-mods` 23/23、
  `smoke-room-data` 26/26、`smoke-web-fullmatch` 8 项 ALL PASS。

### 仍未移植

- 资源**服务面**的摘要消费（`welcome.modAssets[].digest` / `X-SP-Resource-Sha256` / `assetsDigest` 进身份哈希）；
- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；
- 包的动态 `import` 与执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`）——
  结构上限，见上文。

## Web 服务端：资源 / 特效清单的服务面（`/workshop-resources/` + `welcome.modAssets` / `modFx`）（2026-11-26）

### 本批做了什么

- `PackResources.cs`（新）：`pack.json.assets` / `fx.manifest` 的服务面 ——
  - `GET /workshop-resources/<包>/<声明路径>`：**只回答装载器注册过的那两个 URL**（容器与清单；未注册 / 越界同一条
    404）。容器流式送出（`FileStream.CopyToAsync`）并带装载期核对过的 `X-SP-Resource-Sha256`（不重算摘要）；
    清单按 JSON 类型送出；两者 `Cache-Control: no-cache`，HEAD 无正文；读流失败直接 `Abort`（不带半截 200）。
  - `welcome.modAssets`：`{ pack, container, manifest, digest, serverPolicy, verify, mirrors? }` —— 与
    `server/http/workshop.js workshopModAssetsFrom` 同形；摘要与容器不符的镜像在装载期已被摘掉，这里只交**可用**的
    那几条；没有任何包声明 `assets` 时这一格整条不出现。
  - `welcome.modFx`：`{ pack, manifest }[]`，URL 走 `/workshop-assets/<包>/<assets 下的路径>`（既有路由），按包 id 排序；
    没有包声明 `fx.manifest` 时不出现。
  - `?v=` 缓存键 = 「归一化清单 + 容器摘要 + 清单文件字节」的 sha256 前 12 位（引擎不校验，与 `/workshop-panels/`
    同一条做法）。
- `WorkshopSet.LoadedPack` 保留 `assetsIssues` 核对过的 `Digest`，服务面直接复用。
- `Lobby` 新增可选 `PackResources`：`welcome` 在 `modPanels` 之后追加 `modAssets` / `modFx`。

### 验证（`tools/smoke-assetsgate.mjs`，21/21 PASS）

- 合成 app（`tools/make-assetsgate-app.mjs`）：`good` 现在同时声明 `assets`（容器 + 清单 + 正确摘要 + 两条镜像，
  其中一条摘要错）与 `fx.manifest`。
  - `welcome.modAssets` 与 JS `workshopModAssetsFrom`（忽略 `?v=`）逐字段相等；`welcome.modFx` 与
    `workshopModFxFrom` 全等；
  - 容器 URL 200 + 字节一致 + `X-SP-Resource-Sha256` = 摘要 + `application/octet-stream` + `no-cache`；
    清单 200 + JSON 正文 + 不带摘要头；HEAD 200 无正文；未注册路径 404。
- 真实 17 包：四个包声明 `fx.manifest` —— `welcome.modFx` 与 JS `workshopModFxFrom` **逐条全等**
  （ave-mujica / enemy-ext / mode-recon / skin-supplement），四张清单经 `/workshop-assets/` 取到的字节与磁盘一致；
  `welcome.modAssets` 不出现（没有包声明 `assets`）。
- 回归：`smoke-pack-data` 66/66、`smoke-mods` 23/23、`smoke-room-data` 26/26、`smoke-web-fullmatch` 8 项 ALL PASS、
  `smoke-asset-index` 14/14、`smoke-conflict` 9/9、`smoke-fever-music` 30/30、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-predispatch` 11/11。

### 仍未移植

- `resourceServerPolicy` 的 `cache-only` 分支（任一包声明 `cache-only` ⇒ 全站 `/assets` `/fonts` 回 412 并停服包素材；
  本安装没有包声明 `assets`，这一格未触发）；
- 包身份哈希里的 `assets.container.sha256` 合成路径（`identifyPack` 的 assetsDigest 输入；真实安装无 `assets`，摘要不变）；
- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；包 JS 动态 import / 执行（结构上限）。

## Web 服务端：进程级素材策略 `cache-only`（`resourceServerPolicy`）（2026-11-26）

### 本批做了什么

- `PackResources.CacheOnly`：装载包里**任一** `assets.serverPolicy` 声明成 `cache-only` ⇒ 进程级策略变成
  `cache-only`，并在启动日志点名全部声明者（与 JS `resourceServerPolicy` 同一行）：
  `[workshop] serverPolicy "cache-only" declared by "…" — /assets/ and /fonts/ now answer 412 for the whole server, …`。
- `PackResources.IsCacheOnlyPath`：`/assets` / `/fonts`（含缺尾斜杠的裸挂载）。
- `Program`：`cache-only` 生效时，落在这两棵树里的请求**直接 412**（`资源需先从客户端导入 · Resource pack required`），
  连文件系统都不碰（回源一次就等于那条策略不存在）；`/assets-status.json` / `/data/assets.json` 这类不是这两棵树的
  路由不受影响。没有包声明 `assets` 时策略是 `serve`，行为与从前逐字节相同。

### 验证（`tools/smoke-assetsgate.mjs`，27/27 PASS）

- 合成 app 增加 `cacheonly` 包（同一份容器 / 清单，`serverPolicy: "cache-only"`）：JS `loadWorkshop` 与服务器装载
  集合相同（`cacheonly` / `good`）；JS `resourceServerPolicy(policies) === 'cache-only'` 与服务器一致；
  `/assets/...`、`/assets`、`/fonts/...` 三条都 412 且正文含 `Resource pack required`；`/assets-status.json` 仍 200；
  启动日志点名 `"cacheonly"`。
- 真实 17 包（没有包声明 `assets`）：启动日志无 cache-only 行，`/assets/*` 照常 200；
  `smoke-pack-data` 66/66、`smoke-asset-index` 14/14、`smoke-mods` 23/23、`smoke-room-data` 26/26、
  `smoke-web-fullmatch` 8 项 ALL PASS。
- 回归：`smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-predispatch` 11/11。

### 仍未移植

- 包身份哈希里的 `assets.container.sha256` 合成路径（`identifyPack` 的 assetsDigest 输入；真实安装无 `assets`，摘要不变）；
- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；包 JS 动态 import / 执行（结构上限）。

## Web 服务端：身份清单里的合成条 `assets.container.sha256`（`identifyPack` 第 6 步）（2026-11-26）

### 本批做了什么

- `ModCatalog`：
  - 构建时从 `WorkshopSet.LoadedPacks` 取每包 `assetsIssues` 核对过的容器摘要，把**合成路径**
    `assets.container.sha256`（贡献 = 摘要本身，64 字节）加进身份对表 —— 只有声明了 `assets` 且包里**没有**同名真实
    文件时才加（`identifyPack` 的「先到的赢」：磁盘文件优先）。
  - `/mods/catalog.json` 的 `files` 现在也列出这一条：`bytes: 64`、`canonical: <digest>`、
    `sha256: sha256(<digest 文本>)`；`/mods/file/<包>/assets.container.sha256` 送的就是那 64 个 ASCII 字符
    （合成条没有磁盘字节）。
  - 包 `hash` 因此**包含**容器摘要：换容器 ⇒ 摘要变 ⇒ 包 hash 变（客户端按目录 `canonical` 重建的口径照旧复现，
    `smoke-assetsgate` 的「去掉合成条 hash 会变」钉着这条）。没有 `assets` 声明的包哈希逐字节不变。
- 已知差异（沿用 `ModCatalog` 文件头的说明）：包 hash 的**主体口径**是磁盘字节 sha256（客户端重建同一条），
  与 JS `identifyPack` 的「归一化清单 canonicalJson」不是同一份；本批只补齐了合成条这一格。

### 验证（`tools/smoke-assetsgate.mjs`，32/32 PASS）

- 合成 app：`good`（容器 + 清单 + 正确摘要 + 可用镜像）与 `cacheonly` 在 `/mods/catalog.json` 里各有一条
  `assets.container.sha256`（canonical = 摘要、bytes 64、sha256 = sha256(摘要文本)）；`/mods/file` 取到摘要文本；
  `modManifestDigest`（客户端口径，目录 canonical）复现 catalog `hash`；去掉合成条 hash 会变。
- 真实 17 包（无 `assets` 声明）：catalog / 包 hash / 房间摘要全部不变 —— `smoke-mods` 23/23、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-web-fullmatch` 8 项 ALL PASS、
  `smoke-asset-index` 14/14、`smoke-fever-music` 30/30。

### 仍未移植

- 包身份 hash 的**归一化主体**（`identifyPack` 对 `pack.json` 与内容文件用 `canonicalJson(normalized)` 作贡献；
  当前用磁盘字节，见 `ModCatalog` 文件头）；
- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；包 JS 动态 import / 执行（结构上限）。

## Web 服务端：包身份 hash 对齐 `identifyPack`（归一化贡献 + JS 数字格式）（2026-11-26）

### 本批做了什么

- `ModCatalog` 的包 hash 改成与 JS `identifyPack` **同一份口径**：
  - 清单来自 `WorkshopSet.LoadedPacks`（归一化 pas 清单），不再读磁盘原文；
  - 身份贡献：`pack.json` = `sha256(canonicalJson(normalizedManifest))`；每个声明的内容文件 =
    `sha256(canonicalJson(normalizeContentFile(file, parsed).records))`；其余文件 = 磁盘字节 sha256；
    资源容器仍加合成条 `assets.container.sha256`（`smoke-assetsgate` 钉着）；
  - 目录里每条仍同时带 `sha256`（磁盘字节，下载核对）与 `canonical`（身份贡献）—— 客户端
    `localPackHash`（读 `canonical`）重建出来的就是服务端发布的 hash。
- `GameLogicShared.JsNum` 重写成 ECMAScript `Number::toString`：十进制区间 `1e-6 < |x| < 1e21`
  （`0.00001` 而不是 `1E-05`）、指数形式不补零（`1e-7` / `1e+21`）、`-0` → `0`。`canonicalJson` 因此逐字节等于 JS
  —— 这是 `mode-recon/garrisons.json` 之前唯一对不上的那一格（`bb.hp_pct: 0.00001`）。

### 验证

- 真实 17 包：`welcome.mods.packs[].hash` 与 JS `loadWorkshop().packs[].hash`（`identifyPack`）**逐包全等**
  （`smoke-mods` 24/24，新增「每包 hash = JS identifyPack 的 hash」一条）。
- 合成 app：`good` / `cacheonly` 的 catalog hash 与 JS `identifyPack` 全等（`smoke-assetsgate` 33/33）。
- Sim 全量对拍：`dotnet run --project src/Stronghold.Sim.Parity -- <root>` → **PARITY OK**（数字格式化改动覆盖
  全部 dump）。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-conflict` 9/9、
  `smoke-fever-music` 30/30、`smoke-web-fullmatch` 8 项 ALL PASS、`smoke-gates` 15/15、`smoke-manifest` 21/21、
  `smoke-predispatch` 11/11、`smoke-variants` 16/16、`smoke-graph` 15/15。

### 仍未移植

- `voiceCdn` 取字节；`workshopSummary` 逐包文案；其余 `report.errors` 通道；
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`）——
  结构上限，见上文。

## Web 服务端：作者自备 CDN 语音（`server/voiceCdn.js`）（2026-11-26）

### 本批做了什么

- `VoiceCdn.cs`（新）：装载期把 `pack.json.voices` 里 `{ url, sha256, file }` 形式的条目**按作者写下的 https 地址**
  取回、核对 sha256、落 `<状态目录>/voice-cdn/<sha256>`，再由**既有**的 `/workshop-assets/<包>/<file>` 送出
  （不新增下载路由）。四条纪律与 JS 逐字相同：
  - 内容哈希唯一判据：对不上就不落盘、不进覆盖表（`VOICE_CDN_DIGEST_MISMATCH`）；
  - 缓存键就是 sha256：同一份字节只有一份，命中不联网；
  - 失败响亮：`VOICE_CDN_NO_STATE_DIR` / `_BAD_DIGEST` / `_FETCH_FAILED` / `_TOO_LARGE` / `_CACHE_FAILED`，
    每条 `[voiceCdn] CODE pack file (url): reason`；成功时一行 `[voiceCdn] N CDN voice file(s) materialised …`；
  - 单条失败**不**拒包：`PackData` 用 `VoiceCdn.FilterVoices` / `FilterVoiceLangs` 把取不到的台词从语音表里摘掉
    （空的槽位 / 干员 / 语种整格删除），客户端回落到默认配音。
- `PackPanels.TryServeAssetAsync`：拼包目录**之前**先查覆盖表（键 `"<包>/<assets 内相对路径>"`），命中时送缓存字节，
  URL 与「素材本来就在包里」逐字相同。
- `Program`：`VoiceCdn.Materialize(appDir, stateDir)` 排在合并语音表之前（与 `server/index.js` 同序）。真实安装没有包
  声明 CDN 语音，这一步零网络开销。

### 验证（`tools/smoke-voicecdn.mjs`，13/13 PASS；自起服务器，因为取回发生在开服时）

- 合成 app（`tools/make-voicecdn-app.mjs`）：预置 `<state>/voice-cdn/<sha256>`；`goodcdn` / `cachedup` 命中缓存
  （字节相同、两个包共用一份，目录里只有一份文件）；`badcdn` 指向没人监听的端口。
  - `/workshop-assets/goodcdn/voice/a.mp3` / `cachedup/voice/dup.mp3` 200 + 缓存字节 + `audio/mpeg`；
    `badcdn` 的那条 404（不进覆盖表）；
  - `/data/assets.json` 语音表保留 `c_good` / `c_dup`，**摘掉** `c_bad`；
  - 日志点名 `VOICE_CDN_FETCH_FAILED badcdn voice/b.mp3 (https://127.0.0.1:9/b.mp3)` 与汇总行；
    三个包仍在 `/mods/catalog.json`（一条外部素材失败不拒包）。
- 真实 17 包（没有 CDN 语音声明）：`smoke-pack-data` 66/66、`smoke-mods` 24/24、`smoke-room-data` 26/26、
  `smoke-web-fullmatch` 8 项 ALL PASS、`smoke-asset-index` 14/14、`smoke-conflict` 9/9、`smoke-fever-music` 30/30。
- 合成回归：`smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15。

### 未在运行时覆盖的分支

- `VOICE_CDN_DIGEST_MISMATCH` / `_TOO_LARGE` / `_CACHE_FAILED` 需要一次**成功的 https 取回**才会走到，而形状层只认
  `https://`：离线测试起不了可信 TLS 上游，这三条目前只有逐行移植与代码审视，没有运行时证据。

### 仍未移植

- `workshopSummary` 逐包文案；其余 `report.errors` 通道（MANIFEST_MISSING / playtest 撞车 / variants 补丁错误 /
  support 报告）；
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`）——
  结构上限，见上文。

## Web 服务端：启动日志摘要对齐 `workshopSummary(report)`（2026-11-26）

### 本批做了什么

- `PackData` 现在逐字段构建 `applyWorkshop` 的 **report**（不再只数总数）：
  - `report.packs[]`：每个装载的包一条 `{ id, name, files: { <文件>: { added, overridden } } }`（内容文件按包计数）；
  - `voices` / `voiceLangs`：按包数声明行数（`CountVoiceLines`，与 JS 同一张表、同一口径）；
  - `bondIcons` / `itemIcons` / `art` / `flatArt` / `skinsByPack`：都从「谁赢了 claim」归拢（flatArt 只数真的并进去的表）；
  - `support` / `operators`：从同一份 `WorkshopSupportEntries` / `WorkshopOperatorEntries` 按包归拢（并补上它们的
    `MANIFEST_MISSING` / `supportOff` 报告）；
  - `variantPatches`：补上 `applied` / `overridden` 两类条目与 `VARIANTS_UNDECLARED_AXIS` / `VARIANTS_TARGET_MISSING` /
    `VARIANTS_UNKNOWN_KEY` 三条 report.errors（以前只打控制台）；
  - `looks`（含 `kind: "enemy"`）/ `traitGrants`：从只读点名通道的结构化条目来（日志行由同一份条目生成）；
  - `errors`：沿用内容层 / 素材层的 `reportErrors`。
- 启动行改为与 JS 同一句：`[workshop] applied <N> pack(s): <WorkshopSummary.Line(report)>`（`Stronghold.Sim.WorkshopSummary`
  是 `shared/workshop.js workshopSummary` 的移植）。

### 验证

- 真实 17 包：C# 的 `[workshop] applied 17 pack(s): …` 与 JS `server/data.js` 的同一句 **逐字符全等（4545 = 4545，
  `SUMMARY EXACT MATCH`）**；报告行仍 116/116（内容 + 顺序）。
- `smoke-mods` 新增 `--server-log` 断言：用原 JS `loadData(…, workshopDir:null)` + `applyWorkshop` + `workshopSummary`
  现场算出期望句，与服务器日志逐字符比对 → **25/25 PASS**。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-conflict` 9/9、
  `smoke-fever-music` 30/30、`smoke-web-fullmatch` 8 项 ALL PASS、`smoke-gates` 15/15、`smoke-manifest` 21/21、
  `smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、`smoke-graph` 15/15、
  `smoke-voicecdn` 13/13。

### 仍未移植

- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`）——
  结构上限，见上文；
- 其它 `report.errors` 通道（`MANIFEST_MISSING` 的剩余几条：fx / forms / art 缺 assets；playtest id 撞车）——
  真实安装上不触发，按需再补。

## Web 服务端：剩余 `report.errors` 通道（MANIFEST_MISSING 全量 + playtest 撞车）（2026-11-26）

### 本批做了什么

- `PackData` 补上 `shared/workshop.js` 里**还没接进报告**的几条 `report.errors`（都只点名，不改数据、不拒包）：
  - `MergeVoices` / `MergeBondIcons` / `MergeItemIcons` / `MergeArt` / `MergeFlatArt`：`data/assets.json`（或它里面
    缺 `items` 表 / 缺 `bonds`·`bands` 落点）时，每个声明了这条通道的包各记一条 `MANIFEST_MISSING`
    （id 分别是 `audio.voice` / `bonds` / `items` / `art` / `art.<表>`，文案与 JS 逐字相同）；
  - `MergeSkins` / `MergeForms` / `MergeFx`：同样补上 `skins` / `forms` / `fx` 三条 `MANIFEST_MISSING`
    （`MergeForms` / `MergeFx` 因此新增 `report` 参数）；
  - `workshopPlaytestIndex` 的撞车：`LoadPacks` 读归一化后的 `playtest.directToHand`，`Apply` 在所有包并完后
    调 `Stronghold.Sim.WorkshopI18nVoice.WorkshopPlaytestIndex`，输家写一条
    `file: "playtest"` / `PLAYTEST_ID_COLLISION` / `definedBy: <赢家>`；
  - 顺带对齐 `stripPackOperators` 的报告收尾：被包声明摘掉的干员从 `report.operators` 里删掉（摘要不再替一个
    已被摘出池的干员邀功）。
- `Apply` 的合并调用顺序改成 `applyWorkshop` 的顺序（`linkWorkshopStages` → 素材各表 → support → operators →
  reconBondMembers → stripPackOperators → playtest 撞车 → looks/traitGrants），`report.errors` 的次序因此与
  `server/data.js` 打出来的日志行**逐行相同**。

### 验证（`tools/smoke-report.mjs`，8/8 PASS）

- 合成 app（`tools/make-report-app.mjs`）：`data/` 是**空的**，`media` 包声明全部素材通道（voices / bondIcons /
  itemIcons / art 对象表 + 扁平表 / skins / forms / fx），`p-a` / `p-b` 在 `playtest.directToHand` 里抢同一个
  `shared`（各自 `overrides: ["chess:shared"]` 满足装载期判据）。
- 期望值来自原 JS `loadWorkshop` + `applyWorkshop({}, packs)`：8 条 `MANIFEST_MISSING` + 1 条
  `PLAYTEST_ID_COLLISION`（`p-b` 输给 `p-a`）；C# 日志的 `[workshop] <pack>: <reason>` 与
  `workshopSummary(report)` **逐行 / 逐字符相等**；三个包都还在 `/mods/catalog.json`（报告只点名，不拒包）。
- 真实 17 包：报告行与 JS `loadData(…, workshopDir:null)` + `applyWorkshop` **116/116（内容 + 顺序）全等**；
  `smoke-mods --server-log` 25/25（启动摘要现场对拍）。
- 回归：`smoke-pack-data` 66/66、`smoke-mods` 25/25、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、
  `smoke-conflict` 9/9、`smoke-fever-music` 30/30、`smoke-web-fullmatch` 8 项 ALL PASS、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-voicecdn` 13/13。

### 仍未移植

- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`）——
  结构上限，见上文。

## Web 服务端：只读 HTTP 路由的收窄与限流（`/api/rooms` + `/api/records/*`）（2026-11-26）

### 本批做了什么

- `GET /api/rooms`（`server/http/routes.js` 的 `PUBLIC_ROOMS_URL`）：`{ publicRooms: lobby.roomCounts().publicRooms }`
  + `no-store`。口径与 `/healthz.rooms` 同一条（`roomCounts()` 的注释：今天 `publicRooms === rooms.size`）。
- `/api/records/<CODE>` 改成 JS 的同一条正则（`^/api/records/([A-HJ-NP-Za-hj-np-z]{4})$`，4 个字母、I/O 不在字集里）：
  不合法的路径**落到静态 404**（以前会把它当房间号查一遍再回 JSON），也不占限流额度。
- `/api/records/account/<NAME>`：这一版服务器没有引擎自带账号库（`SP_ACCOUNTS` 那套 `server/accounts.js`），
  与 JS `if (!records || !accounts)` 的同一答复 —— `404 { "error": "NOT_ENABLED" }`（「功能不存在」不是
  「这个账号没打过」）。
- 两条只读战绩路由的**准入限流**（`RECORDS_RATE_PER_SEC` / `RECORDS_RATE_BURST`）：按客户端地址一只令牌桶
  （1 次/秒、突发 10），超限回 `429` + `Retry-After: 1` + `{ "error": "RATE" }`（不静默降级成空结果）；
  放行时顺手回收 10 分钟没动过的桶。`Peer.cs` 的 `TokenBucket` 因此暴露 `At`（只读时刻，供回收用）。

### 验证

- `tools/smoke-report.mjs` **14/14 PASS**（新增 6 条）：新服务器 `/api/rooms` = `{ publicRooms: 0 }` + no-store；
  `/api/records/account/someone` = 404 `NOT_ENABLED`；`/api/records/abc` 落到静态 404（非 JSON）；
  12 连发 `/api/records/ABCD`：前 10 条 `404 {"error":"RECORD_NOT_FOUND"}`、最后一次 `429` + `Retry-After: 1`
  + `{"error":"RATE"}`；限流后不合法路径仍是静态 404。
- `tools/smoke-conflict.mjs` **10/10 PASS**（新增 1 条）：建房后 `/api/rooms.publicRooms === /healthz.rooms`。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）全等**（多出的 4 行来自 `smoke-room-data` 的按房间物化，
  各自重打一次该子集的 looks）。
- 回归：`smoke-mods` 25/25（含 `--server-log` 摘要）、`smoke-pack-data` 66/66、`smoke-room-data` 26/26、
  `smoke-asset-index` 14/14、`smoke-fever-music` 30/30、`smoke-web-fullmatch` 8 项 ALL PASS、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-voicecdn` 13/13。

### 仍未移植

- `/api/records/account/<NAME>` 的**成功分支**：需要引擎自带账号库（`server/accounts.js` 的 `get(name)` →
  稳定 playerId），本服务器没有这一层（包自带账号 lane），所以只有 `NOT_ENABLED` 这一条。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：hello / welcome 握手对齐 `server/net.js`（2026-11-26）

### 本批做了什么

- `welcome.version` 改成 `PROTOCOL_VERSION`（**2，数字**；以前错发成字符串 `"0.19.1"`），并在 `rid` 是
  0 … 2^31 的整数时回显 `welcome.rid`（`net.js` 的 `validRid`）。
- hello 的**协议版本闸**：`msg.version` 存在且不等于 2 ⇒ `BAD_MSG` + `version mismatch: server 2`，
  不建会话、不发 `welcome`（与 JS 同一句 detail）。
- `sanitizeName` 逐条移植：NFC 归一 → 去孤立代理对 → JS `\s` 折叠 → 去控制 / 零宽 / 双向控制 →
  **截断 12 个码点**（代理对算一个）→ trim；结果为空 / 非字符串 ⇒ `BAD_MSG` + `bad field name`
  （以前是空名换成「玩家N」、长名原样进 `room.state`）。
- **顶号仲裁**（`net.js` 的 `noReplace` / `claimAt`）：同一个 token 还挂在另一条连接上时，
  `noReplace: true` 或「更晚的 `claimAt`」⇒ `SESSION_IN_USE`；两者都不带 ⇒ 正常续期并让旧连接收到
  4001（session replaced）。`SessionInfo` 因此记住 `ClaimAt`；同一条连接重复 hello 不走这一道（JS 的 `repeat`）。

### 验证（`tools/smoke-handshake.mjs`，13/13 PASS）

- `welcome.version === 2`（数字）+ `welcome.rid` 回显；`hello.version = 3` ⇒ `BAD_MSG` +
  `version mismatch: server 2`。
- 昵称 `'  a\u0000b\u200b  c  中文…  '` ⇒ 控制 / 零宽被去掉、空白折叠、正好 12 个码点；空名与非字符串名
  ⇒ `bad field name`。
- 顶号：同 token + `noReplace` ⇒ `SESSION_IN_USE`（原连接不受影响）；不带 `noReplace` ⇒ `resumed: true` 且
  旧连接收到 4001；`claimAt` 1000 → 2000 ⇒ 拒绝、1000 → 500 ⇒ 续期。
- 回归：`smoke-mods` 25/25、`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、
  `smoke-fever-music` 30/30、`smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code AKAC）、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- `hello.auth` / `SP_ACCOUNTS` 的引擎账号层（本服务器由包自带账号 lane 提供身份）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：单条消息上限对齐 `WS_MAX_PAYLOAD`（2026-11-26）

### 本批做了什么

- `Peer.ReceiveLoopAsync` 的单条消息上限从 32 MiB 改成 **64 KiB**（`server/http/websocket.js` 的 `WS_MAX_PAYLOAD`，
  也是 `welcome.transport.maxPayload` 报给客户端的那个数）；超限时按 `ws` 库的行为用 **1009
  （`Max payload size exceeded`）** 关闭连接，而不是以前那种「静默 break、不发 close 帧」。
- 这与握手批次同属 `net.js` / `websocket.js` 的线上契约：浏览器或包发一条超大消息时，两侧现在给同一个结果。

### 验证（`tools/smoke-handshake.mjs`，15/15 PASS）

- 新增两条：60 KiB 的 `ping` 仍被处理（回 `pong`）；70 KiB 的单条消息 ⇒ 收到 1009 关闭。
- 回归：`smoke-mods` 25/25、`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、
  `smoke-fever-music` 30/30、`smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code ZKJE）、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- `permessage-deflate`（`WS_DEFLATE`：1 KiB 起、2 KiB 窗口）与 `welcome.transport`（ASP.NET Core 的 WebSocket
  没有内建压缩；报一个「开着压缩」的生效值会撒谎，所以这一格仍然不发）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：公开房间目录对齐 `lobby.roomDirectory`（2026-11-26）

### 本批做了什么

- `Lobby.ReplyRoomList`（`room.list` → `room.listed`）补上 `lobby.roomDirectory()` 的两条口径：
  - 目录按**房间号升序**（`OrderBy(code, Ordinal)`；以前是字典的插入序）；
  - `humans` 用 `activeHumans()` 的语义：已离开座位（`seat.left`）的人不再算「还在这间房里的人」。
- 其余字段与 JS 逐条一致：只列 `coop` / `recon`（`solo` 不可加入）、`inMatch` 如实、`hostName`、`maxSeats`、
  `roomsCount` / `matchesCount` / `online`（已连接会话）、`matchmaking.{total,byDifficulty}`（只数在线）。

### 验证（`tools/smoke-mods.mjs`，32/32 PASS）

- 新增 7 条：建一间 solo 房与第二间 coop 房后取 `room.listed` —— 形状（ok / online / roomsCount / matchesCount /
  rooms / matchmaking）、房间号升序、只列 coop/recon（solo 房缺席）、正在打的房间 `inMatch + hostName + humans=2 +
  maxSeats=20`、新 coop 房 `inMatch=false + humans=1`、`matchmaking.total === byDifficulty 之和` 且 `online >= 3`。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code RNNJ）、`smoke-handshake` 15/15、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- `permessage-deflate` / `welcome.transport`（ASP.NET Core 的 WebSocket 没有内建压缩）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：房内聊天 / 快捷短语对齐 `lobby.js`（2026-11-26）

### 本批做了什么

- **`chatMode`**：`room.create.chatMode` 现在会校验（`open` / `quick` / `off`，非法 ⇒ `BAD_MSG`）并存进房间；
  `room.state.chatMode` 如实回这一格（以前恒为 `"open"`）。`room.chat` 只在 `open` 放行（`quick` / `off` ⇒
  `CHAT_MODE` + JS 同一句 detail），`room.quickMsg` 在 `off` 拒绝。
- **打字聊天**：结构帧守卫（`text` 必须是字符串、≤4096）；`chatText` 塑形（控制字符换空格 → 按**码点**截到 120 →
  空白折叠 → trim；以前是按 UTF-16 截 200，会劈代理对）；每会话一只 `CHAT_LIMITS` 令牌桶（2/s、突发 8，超了 `RATE`，
  以前完全没有限流）；环形历史 50 条（`CHAT_LIMITS.history`，以前 100）。
- **快捷短语**：`ids` 形状（1–3 个逗号分隔、`[A-Za-z0-9_]{1,32}`）、`arg`（≤24、无控制字符）按协议表校验；
  `DEFAULT_QUICK_PHRASES` 白名单（`niceOne` / `myBad` / `wellPlayed` / `thanks` / `wait` / `ready` / `help` /
  `focus` / `goodLuck`），未列出的点名 `BAD_MSG`；自己那一只令牌桶（2/s、突发 8）；`arg` 原样转发（以前截 32）。

### 验证（`tools/smoke-mods.mjs`，45/45 PASS）

- 新增 13 条：`chatMode=off` / `quick` 的 `room.state` 与 `CHAT_MODE` 拒绝、非法 `chatMode` ⇒ `BAD_MSG`、
  未知短语 id / 超过 3 个 id / 带控制字符的 `arg` ⇒ `BAD_MSG`、合法短语的广播形状（`quick` 数组 + `arg` + 座位号）、
  聊天塑形（控制字符换空格、正好 120 个码点、空白折叠）、`text` 超 4096 ⇒ `BAD_MSG`、快捷短语连发 9 条出现 `RATE`。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code WUWS）、`smoke-handshake` 15/15、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- `quickPhrases` 的部署方覆盖（`startServer({ quickPhrases })`；本服务器固定默认表）。
- `permessage-deflate` / `welcome.transport`（ASP.NET Core 的 WebSocket 没有内建压缩）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：房内设置（`setDifficulty` / `setAiPicksLast` / `setSeatCap`）对齐 `lobby.js`（2026-11-26）

### 本批做了什么

- `room.setDifficulty`：补齐 `ROOM_STARTED`（对局中不改）、难度闭枚举（非法 ⇒ `BAD_MSG`）、改值时让**其他真人**
  重新准备（`ready=false`）、未变时不广播（以前无脑广播、对局中也能改、不校验值）。
- `room.setAiPicksLast`：补齐 `ROOM_STARTED`、solo 房 ⇒ `BAD_TARGET`（没有 AI 座位）、`on` 必须是布尔
  （否则 `BAD_MSG`）、改值时让其他真人重新准备、未变时不广播。
- `room.setSeatCap`：**逐条**照抄 `lobby.js setSeatCap` —— `code` 必须点名当前房间（否则 `NOT_IN_ROOM` + detail）、
  solo ⇒ `BAD_TARGET`、越界不是静默钳制而是 `BAD_MSG`（整数 `[2, 20]`）、装不下现有人数（`occupied` 或最高占用
  座位 ≥ 新上限）⇒ `SEAT_CAP_TOO_SMALL`、同值幂等不广播。这三条都是房主在房间里每天会点的控件。

### 验证（`tools/smoke-mods.mjs`，60/60 PASS）

- 新增 15 条：改难度 ⇒ 状态 + 其他真人重新准备、非法难度 / 非房主 / 对局中三种拒绝；AI 最后选择的状态与
  非布尔 / 对局中拒绝；座位上限的 `BAD_MSG`（低于 2）/ `SEAT_CAP_TOO_SMALL`（3 人时调 2）/ `NOT_IN_ROOM`
  （code 不是当前房）/ 调到 4 的状态 / 同值幂等不广播 / 对局中拒绝。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code BVXV）、`smoke-handshake` 15/15、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- `room.setMode` / `room.consent` / `room.contentReady`（内容集与玩法插件；本服务器没有内容集）。
- `quickPhrases` 的部署方覆盖；`permessage-deflate` / `welcome.transport`。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：AI 队友与踢人（`addBot` / `removeBot` / `kick`）对齐 `lobby.js`（2026-11-26）

### 本批做了什么

- `room.addBot`：solo 房 ⇒ `ROOM_FULL` + `solo rooms cannot have AI teammates`；recon 房按「队数 × 4」判满
  ⇒ `ROOM_FULL` + `all teams are full`；`DropReplay`；AI 名字改用 `BOT_NAMES`（`AI·华法琳` … `AI·可露希尔`，
  用完退回 `AI·<座位号>`），`playerId` 是 `ai_` + 8 位 hex（以前是 `AI 2` / `ai_1`）。
- `room.removeBot`：**只**允许移除 AI（以前会把人类的座位也清掉，而那个人还坐在会话里）；空座 / 人类座
  ⇒ `BAD_TARGET` + `seat does not hold an AI`；`DropReplay`；移除时不再顺手 `NormalizeTeams`（JS 同一处也不做）。
- `room.kick`：改成 `{ seat, playerId }` **双判**（`lobby.js kick`）—— 空座 / 已离开 ⇒ `seat holds no player`、
  playerId 与座位不符 ⇒ `seat changed hands`、座位是 AI ⇒ `seat holds an AI (room.removeBot)`、踢自己
  ⇒ `cannot kick yourself`；`DropReplay` 与一行房主日志。以前只按其中一个字段找人，旧 `room.state` 上点「踢」
  可能落到刚换进来的人身上。

### 验证（`tools/smoke-mods.mjs`，71/71 PASS）

- 新增 11 条：AI 队友的官方名字 / `ai_<8hex>`、solo 房加 AI ⇒ `ROOM_FULL`、recon 1×4 满员 ⇒ `ROOM_FULL`、
  removeBot 指向人类 / 空座 / AI 三种结果、kick 的座位与 playerId 不符 / 踢自己 / 踢掉客人（客人收到
  `room.closed {reason:'kicked'}`）/ 再踢同一座位。
- 回归：`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code TPMT）、`smoke-handshake` 15/15、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14；
  真实 17 包报告行前 **116/116（内容 + 顺序）全等**。

### 仍未移植

- 断线（宽限期）里的被踢者：JS 记 `notice: 'kicked'` + 结果回放，重连时补发；本服务器只对在线连接发 `room.closed`。
- `room.setMode` / `room.consent` / `room.contentReady`（内容集与玩法插件）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：断线期间被移出的通知与结果回放补发（`lobby.js` notice / pendingResult）（2026-11-26）

### 本批做了什么

- `SessionInfo` 补上 `Notice` / `PendingResult` 两格（`net.js session.notice` / `session.pendingResult`），
  并新增 `_sessionById`（`net.js registry.byId`）：断线的会话仍然找得到，通知才有落点。
- `lobby.js startGrace`：宽限期到期时先把 `notice = "timeout"` 与**移出之前**取的一份回放快照记在会话上，
  再 `removeMember`（回放随后会被 `dropReplay` 清掉，所以顺序不能反）。
- `lobby.js kick` / `removeSpectator`：目标在线 ⇒ 立刻发 `room.closed {kicked}`；**离线**（连接已断、会话还在）
  ⇒ 只记 `notice = "kicked"` + 回放快照，等下一次 resume 补发。回放同样在移出之前取。
- `lobby.js onHello`：`hello` 带旧 token 且当前**不在任何房间**时，先补 `room.closed {reason: notice}`，
  再补发 `pendingResult`（共享 `m.public` + 本人的 `m.result`），发完即清；回到房间里则两格都作废。
- `lobby.js disposeRoom`：观战者**总要**被告知房间关闭（在线发帧、离线记 notice）；座位成员沿用
  `seat.left || reason === 'empty'` 的跳过规则；离线成员记 `notice = reason`。以前 `peer == null` 时直接丢弃。
- `room.create` / `room.join` / `room.spectate`：重新进房时清空 `notice` / `pendingResult`（与 JS 同四行）。

### 验证（`tools/smoke-mods.mjs`，76/76 PASS）

- 新增 5 条（第 ⑧ 节）：两人房建好；客人掉线 ⇒ 座位 `connected=false` 短暂保留；断线时被房主踢掉 ⇒ 座位立刻
  释放；被踢者**同 token 重连** ⇒ `welcome.resumed` 且收到 `room.closed {kicked}`；`SP_GRACE_MS=2000` 下掉线
  超过宽限期 ⇒ 座位被移除、重连收到 `room.closed {timeout}`（给 `--grace-ms` 时才跑，未给则 SKIP）。
- `Client.connect(name, extra)` 支持带 `token` 的 hello（resume），`Client.resume(token, name)` 是它的简写。
- 回归：`smoke-mods` 75/75（不带宽限用例，含 `--server-log` 启动摘要现场对拍）、`smoke-pack-data` 66/66、
  `smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、`smoke-conflict` 10/10、
  `smoke-web-fullmatch` 8 项 ALL PASS（code HVAU）、`smoke-handshake` 15/15、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：`loadWorkshop(app/workshop)` + `loadData(app/data, { workshopDir })` 的 `[workshop]` 报告行与本
  服务器启动日志 **116/116（内容 + 顺序）全等**；启动摘要行与 JS `workshopSummary(report)` 逐字符相同。
- 合成回归的两处装备漂移：`artifacts/manifest-app`、`artifacts/assetsgate-app` 是旧生成物（缺 `stardust` /
  `cacheonly` 目录），用 `tools/make-*.mjs` 重新生成后 21/21、33/33。

### 仍未移植

- 会话过期（`net.js` 的 sweep / `onExpire`）：本服务器不回收离线会话，`notice` / `pendingResult` 会一直留到进程结束。
- `room.setMode` / `room.consent` / `room.contentReady`（内容集与玩法插件）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：会话过期 / 注册表上限 / 断线宽限期对齐 `net.js` + `lobby.onDisconnect`（2026-11-26）

### 本批做了什么

- `SessionInfo` 补上 `Connected` / `DisconnectedAt` / `ResumeWindowMs`（`net.js session.connected` /
  `disconnectedAt` / `resumeWindowMs`），`Detach` 时记录断线时刻；`lobby.onDisconnect` 给**单人局对局中的会话**
  挂 24 小时的重连窗口（官方 `singleReconnectTime`；其它会话用注册表窗口）。
- **会话清扫**（`net.js Network.sweep` + `SessionRegistry.sweep`）：定时器周期 `max(20, min(15 s, 窗口/4))`，
  断线超过 `max(10 分钟, 会话自己的窗口)` 的会话从注册表逐出，并执行 `lobby.onExpire`：清 `notice` /
  `pendingResult`、野排队列忘掉这个人、仍占着的座位/观战位按永久离开移除（对局中即 `match.onLeave`）。
  过期 token 在 `hello` 里等同于不存在（`byToken` 的 isExpired 判据）⇒ `resumed=false` + 新 playerId/token。
- **注册表上限**（`SessionRegistry.create` / `evictOne`）：会话数达到 `SP_MAX_SESSIONS`（默认 20000）时先逐出
  最老的「离线且不在房间」的会话；一条都逐不出 ⇒ `INTERNAL` + `server full`。
- `/healthz.sessions` 改成 `registry.size`（含断线但还在窗口里的会话），与 JS 同口径。
- **断线宽限期修正**：`lobbyGraceMs` 默认改回 JS 的 **60 秒**（此前误用了 10 分钟 = 重连窗口）；
  并且**对局中的掉线不再启动宽限期**（`lobby.onDisconnect` 的 `if (room.match)` 分支）——座位保留到重连窗口
  结束，单人局 24 小时。宽限定时器到期时若房间已经开局（`room.match`）也直接放弃（JS 同一条早退）。
- **顶号保护**：旧连接的 `Detach` 发现会话已挂到新的连接上时不再标记断线（`net.js onClose` 的
  `s.ws !== conn.ws` 早退），避免顶号后把新会话误标成离线并启动宽限/通知对局断线。
- 新增可测环境变量：`SP_RECONNECT_WINDOW_MS`（默认 600000）、`SP_MAX_SESSIONS`（默认 20000）。

### 验证（`smoke-handshake` 20/20、`smoke-mods` 79/79）

- `smoke-handshake` 新增 ⑤ 节之后的 ⑥⑦（给 `--reconnect-ms 1500 --max-sessions 4`，服务器用同值起服）：
  断线超过窗口的会话被清扫（`/healthz.sessions` 减少）；过期 token 重连 ⇒ `resumed=false` + 新身份；
  装满 4 条活会话后新 hello ⇒ `INTERNAL` + `server full`；关掉一条后新 hello 逐出它并成功（evictOne）。
- `smoke-mods` 新增 ⑨ 3 条：两人合作局开起来；客人掉线并等过大厅宽限期（`SP_GRACE_MS=2000` + 900 ms）后
  座位**仍在**且 `connected=false`；同 token 重连 ⇒ `welcome.resumed` 且座位回到 `connected=true`。
- `smoke-mods` 79/79（`--grace-ms 2000`）、75/75（不带宽限用例，含启动摘要对拍）；`smoke-handshake` 15/15
  （默认参数）；`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、
  `smoke-fever-music` 30/30、`smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code CJAC）、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：启动日志的 `[workshop]` 报告行与 JS 管线 **116/116（内容 + 顺序）全等**（`smoke-room-data` 跑过之后
  会多出 4 行 columbia 的按房间物化提示，与既有基线一致）；启动摘要行逐字符相同。

### 仍未移植

- 每网络键的连接 / 建房 / 开局上限（`maxConnectionsPerAddr` / `maxRoomsPerAddr` / `maxMatchesPerAddr`）。
- `room.setMode` / `room.consent` / `room.contentReady`（内容集与玩法插件）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：每网络键上限（`net.js clientAddress / admission` + `lobby.js` 房量与对局量）（2026-11-26）

### 本批做了什么

- **客户端地址**（`net.js normalizeIp / isLocalIp / limitKeyOf / forwardedAddress / clientAddress`）：
  `/ws` 升级时解析对端地址与每网络限流键（IPv4 原样；IPv6 取 /64）。`auto` 信任策略下只有回环 / 私网
  反代会采纳 `CF-Connecting-IP` → `X-Real-IP` → 最右一条 `X-Forwarded-For`；**本地端没有转发头 ⇒ key=null，
  从不按网络限流**（与 JS 同一条）。
- **升级时连接闸**（`net.js Network.admission`）：进程连接数到 `SP_MAX_CONNECTIONS`（默认 2000）⇒ HTTP **503**；
  同一网络键到 `SP_MAX_CONNECTIONS_PER_ADDR`（默认 64，0 = 不限）⇒ HTTP **429**。放行时 `TryAdmit` 已计入
  `_connsByKey` / sockets，连接关闭（`Detach`）时归还；握手失败走 `ReleaseAdmission` 回滚。
- **建房量**：`room.create` 先判 `SP_MAX_ROOMS`（默认 1000）⇒ `INTERNAL` `too many rooms`；再判
  `SP_MAX_ROOMS_PER_ADDR`（默认 16）⇒ `RATE` `too many rooms from your network`。后者的「leaving」调整照 JS：
  我正在离开的那间房只有我一个真人（且我不是观战者）时，它会随这次建房消失，不占新名额。
- **对局量**：`room.start` 判 `SP_MAX_MATCHES_PER_ADDR`（默认 8）⇒ `RATE`
  `too many running matches from your network`；开局者的键写进 `room.matchKey`，对局结束 / 房间销毁时清掉。
- `room.ownerKey` 在建房时落上建房者的键；`limitWarn` 与 JS 一样每 10 秒最多一行（其余计数），
  日志前缀 `[lobby]` 走 stderr。`SessionInfo` 新增 `Address` / `LimitKey`（每次 hello 按当次连接重算）。
- 新增环境变量：`SP_MAX_ROOMS` / `SP_MAX_ROOMS_PER_ADDR` / `SP_MAX_MATCHES_PER_ADDR` /
  `SP_MAX_CONNECTIONS` / `SP_MAX_CONNECTIONS_PER_ADDR` / `SP_TRUST_PROXY`（auto/1/0）。

### 验证（`tools/smoke-limits.mjs`，15/15 PASS）

- 合成服务器（`SP_MAX_CONNECTIONS_PER_ADDR=4`、`SP_MAX_ROOMS_PER_ADDR=2`、`SP_MAX_MATCHES_PER_ADDR=1`、
  `SP_MAX_ROOMS=8`）；客户端用发行包自带的 `ws`，靠 `CF-Connecting-IP` 换网络键：
  本地端（无头）建 3 间房都放行（每网络上限不生效）；同一个键 4 条 socket 放行、第 5 条升级时 **429**；
  同一个键 2 间房 ok、第 3 间 `RATE`；换房（旧房只有我一个真人）不占名额、之后仍被拦；
  第一个单人局开起来后同一个键第二局 `RATE`；8 间房（`maxRooms=8`）ok、第 9 间 `INTERNAL too many rooms`。
- 回归：`smoke-handshake` 20/20（过期 + 注册表上限）与 15/15（默认参数）、`smoke-mods` 79/79（`--grace-ms 2000`）
  与 75/75（含启动摘要对拍）、`smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、
  `smoke-fever-music` 30/30、`smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code ECRG）、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、
  `smoke-variants` 16/16、`smoke-graph` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）全等**（跑过 `smoke-room-data` 后仍是已知的 4 行按房间物化尾巴）；
  启动摘要行逐字符相同。

### 仍未移植

- `room.setMode` / `room.consent` / `room.contentReady`（内容集与玩法插件）。
- `permessage-deflate` / `welcome.transport`（ASP.NET 没有与 `ws` 同口径的逐消息压缩开关）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：内容集消息（`room.setMode` / `setPlugins` / `contentReady` / `consent`）（2026-11-26）

### 本批做了什么

- 这四条以前落进「未知消息一律 ok」的兜底；现在按 `lobby.js` 在**没有内容集 / 没有插件**的服务器上的真实
  判据实现：
  - `room.setMode { modeId }`：官方 id（`mode_<single|multi|recon>_<difficulty 小写>`，`shared/constants.js
    modeIdFor`）等价于改难度 —— 房主、赛前、变值时 `DropReplay` + 让其他真人重新准备 + 广播 `room.state`；
    同难度幂等不广播。非官方 id（插件模式）⇒ `BAD_TARGET` `not a mode of this room`（内容集没有 `modes`）。
  - `room.setPlugins { plugins }`：空集合就是 vanilla 那一份 ⇒ `ok`；点名插件 ⇒ `PLUGIN_UNKNOWN`
    `this server applies no plugins`（`resolveContent` 的 `!this.vanilla || !this.plugins`）；非数组 ⇒ `BAD_MSG`。
    房主 / 赛前的判据与 JS 相同。
  - `room.contentReady { cs, ok }`：房间恒为 vanilla（`!room.modded`）⇒ 只判 `NOT_IN_ROOM`，其余一律 `ok`。
  - `room.consent { cs, accept }`：没有受信任内容集 ⇒ 座位真人 `PLUGIN_CONSENT`、观战者 `SPECTATOR`、
    不在房间 `NOT_IN_ROOM`（与 JS 的前三道判据逐条相同）。
- 新增 `ModeIdFor(roomMode, difficulty)`（`shared/constants.js modeIdFor` 的移植）。

### 验证（`tools/smoke-mods.mjs`，98/98 PASS）

- 新增第 ⑩ 节 19 条：四条消息在房间外都 `NOT_IN_ROOM`；非房主 `NOT_HOST`；未知 / 错房型的 `modeId`
  ⇒ `BAD_TARGET`；官方 `mode_multi_hard` ⇒ 难度 HARD + 其他真人 `ready=false`、再设同值不广播；
  `contentReady` ok；真人 `consent` ⇒ `PLUGIN_CONSENT`；观战者 `consent` ⇒ `SPECTATOR`；
  `setPlugins []` ok、点名插件 ⇒ `PLUGIN_UNKNOWN`；开局后 `setMode` / `setPlugins` ⇒ `ROOM_STARTED`。
- 回归：`smoke-mods` 94/94（不带宽限用例，含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code NBGN）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）全等**（末尾仍是已知的 4 行按房间物化）；启动摘要逐字符相同。

### 仍未移植

- 真正的内容集 / 玩法插件层（`server/plugins/*`、`content.modes` / `trusted` / `cs` 与 `PLUGIN_*` 的全部门槛）——
  本服务器只实现了「没有内容集」那一侧的行为。
- `permessage-deflate` / `welcome.transport`（ASP.NET 没有与 `ws` 同口径的逐消息压缩开关）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：局外设置的校验与会话存储（`loadout` / `support` / `ownership` / `diy` / `skins` / `card` / `appearance`）（2026-11-26）

### 本批做了什么

- 这六条以前**只存不判**（结构坏了也 ok），而且 `room.loadout` / `support` / `skins` 在房间外直接
  `NOT_IN_ROOM`。现在按 `lobby.js` 逐条：
  - `room.loadout { entries, ops }`：`LoadoutModel.CheckLoadout`（未知 / 隐藏 / 精锐 / 非法技能或模组 ⇒
    `BAD_TARGET`；形状 ⇒ `BAD_MSG`）+ `CheckLoadoutOps`（未知干员 / 不改数值的潜能）；通过的那一份存会话与座位，
    对局中再交给 `SetLoadout`。**房间外也收**（大厅先选好、进房时 `humanSeat` 带上）。
  - `room.support { entries }`：`Support.NormalizeSupportConfig` + `CheckSupport`（池外干员 ⇒
    `BAD_TARGET support … is not in the server pool`，没有回落）。
  - `room.ownership { notOwned }`：`OwnershipModel.CheckNotOwned`（只留可下掉的棋子、排序去重）。
  - `room.diy { picks }`：`UiDiyModel.CheckDiyPicks`（本房数据 + `KITTED_CHARS`）。
  - `room.skins { skins }`：`ProtocolExtras.CheckSkinSelection`（认识的 charId 留下，其余丢掉；形状坏 ⇒
    `BAD_MSG bad skin selection`）；只有外观，没有相位门禁。
  - `room.card { charId }`：只收本房内容里的干员（否则 `BAD_MSG unknown operator`）；`''` 清空；比赛中也收。
  - `room.ownership` / `room.diy` 在对局中 ⇒ `ROOM_STARTED` + `stored for the next match`（以前是 ok）。
- `SessionInfo` 增 `Loadout / Ops / Support / NotOwned / Diy / Skins / Appearance / Card / Conflict`：这些设置
  存在**会话**上（`Peer.Conflict` 取消），建房 / 进房时由 `ApplySessionToSeat` 落到座位（`humanSeat` 同一条路），
  断线重连后仍在。
- `room.appearance`：与 JS 一致的**浅合并**（只带 `avatar` 时 `picks` 保留；`picks: {}` 只清 picks），会话 + 座位
  都存，房间外也收（以前 `NOT_IN_ROOM`）。
- `room.loadout` 不再 `DropReplay`（JS 的 `loadout` 不在「结算回放作废」的动作表里）。

### 验证（`tools/smoke-mods.mjs`，118/118 PASS）

- 新增第 ⑪ 节 21 条：房间外六条都 ok；`loadout` 未知棋子 / 坏形状 / 未知 ops 干员、`support` 池外干员、
  `ownership` 坏形状、`diy` 坏形状、`skins` 坏形状、`card` 未知干员各自命中判据；`card` 有效值进 `room.state`；
  `appearance` 先 avatar 再 picks 两者都在、`picks:{}` 只清 picks；对局中 `ownership` / `diy` ⇒ `ROOM_STARTED`
  `stored for the next match`、`card` 仍 ok。
- 冒烟里 HEAVY_TYPES 的请求按 550 ms 间隔发（2/s、突发 6 的桶），否则拿到的是 `RATE` 而不是被测判据。
- 回归：`smoke-mods` 114/114（不带宽限用例，含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code XKJX）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）全等**；启动摘要逐字符相同。

### 仍未移植

- 真正的内容集 / 玩法插件层（`server/plugins/*`、`content.modes` / `trusted` / `cs` 与 `PLUGIN_*` 的全部门槛）——
  本服务器只实现了「没有内容集」那一侧的行为。
- `seatSettings` 的**跨内容过滤**（`loadoutCs` / `notOwnedCs` / `diyCs` 与「换内容后按新数据裁剪」）——
  当前恒为 vanilla，这一层不生效。
- `permessage-deflate` / `welcome.transport`（ASP.NET 没有与 `ws` 同口径的逐消息压缩开关）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：测试房间（`server/testMode.js` + `room.create.test` / `testAck`）（2026-11-26）

### 本批做了什么

- 移植 `server/testMode.js`：`SP_TEST_MODE` 解析（off / `1|true|yes|on|local` / `force`）、不认识的词打印
  同一条提示；`testModeGate` 用**监听地址**（不是 HTTP 对端）判：`local` 只认回环 / 私网（通配监听则看这台
  机器的非内部地址是否全为本地），`force` 在公网也开并打印提示。Lobby 构造时算一次，`host` 由 `Program`
  的 `--host` 传入。
- `welcome.testMode: true`（只在开着时出现）；`room.create.test` ⇒ 测试房（`room.state.test: true`），
  关着时点名 `TEST_DISABLED`；`room.join` / `room.spectate` 对测试房要求 `testAck: true`，否则
  `TEST_CONFIRM`；`room.start` 也守同一道（房间只在开着的进程里建得出来，属兜底）。
- 测试房开局时 `opts.test = true` 传给 `MatchSession`（引擎侧的测试口径用它）；普通房间的 opts 不多这个键。
- 顺带修正 `opts.matchNo`：以前恒为 `1.0`，现在按 `room.matchCount + 1`（JS 的 `matchNo`，配合同一个 seed
  让各局的 battleId 不撞车）。

### 验证（`tools/smoke-testmode.mjs`，14/14 PASS）

- 自起两台服务器（都绑 127.0.0.1）：`SP_TEST_MODE=1` ⇒ `welcome.testMode` true、普通房不带 `test` 键、
  `room.create.test` 建出测试房且 `room.state.test === true`、客人 / 观战者不带 `testAck` ⇒ `TEST_CONFIRM`
  带了才进、测试房开得了局；未设 `SP_TEST_MODE` ⇒ `welcome` 不带 `testMode`、`room.create.test` ⇒
  `TEST_DISABLED`、普通房照旧建 / 照旧进。
- 回归：`smoke-mods` 118/118 与 114/114（含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code DYCT）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）全等**；启动摘要逐字符相同。

### 仍未移植

- 测试房里的**测试命令**（`shared/testMode.js` 的命令表 + `server/match/testCommands.js`：审计日志、
  `g.test` 系列、`TEST_PUBLIC_LOG`）—— 依赖对局内部的测试控制面，留到下一批。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- `permessage-deflate` / `welcome.transport`。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：`g.test` 的入口守卫与测试命令面（`shared/testMode.js guardTestMessage`）（2026-11-26）

### 本批做了什么

- 命令表 / 严格参数解析 / 限流（8 次/10 秒）/ 审计日志 / `TEST_PUBLIC_LOG` 那一套在引擎里早已移植
  （`TestMode`、`MatchTestCommands`、`MatchPublicView` 的 `test/testActions/testTimers/testLog`）；本批补上
  **服务端入口**：`g.*` 路由在把消息交给对局之前先跑 `TestMode.GuardTestMessage`（JS 在 `testTrace` 的
  `handle` 包装里做）—— 过大的 `g.test` 体（字符串 > 64、对象 > 8 键、数组 > 16 项、嵌套 > 4 层）换成
  `{ t, cmd, oversize }`，审计日志因此不会留住原始载荷。回执仍按**原始请求**的 `rid`（守卫后的那一份不带）。
- 对局侧的判据保持引擎里的那一份：非测试局 ⇒ `TEST_FORBIDDEN`；观战者 ⇒ `SPECTATOR`；房主以外 ⇒
  `NOT_HOST`；未知命令 ⇒ `BAD_MSG`；参数类型 / 范围 ⇒ `BAD_TARGET`；超频 ⇒ `RATE`。

### 验证（`tools/smoke-testmode.mjs`，21/21 PASS）

- 测试房开局后的 `g.test`：未知命令 ⇒ `BAD_MSG`；非房主 ⇒ `NOT_HOST`；`funds.amount` 给了字符串 ⇒
  `BAD_TARGET`；100 字符的载荷 ⇒ `BAD_TARGET`（guard 先换成 `oversize`，回执 rid 正确）；房主的
  `g.test { cmd: 'funds', args: { amount: 100 } }` ⇒ ok，`m.public` 的整帧带 `test: true`、随后的一帧
  （整帧或增量）带 `testLog` 行且 `ok: true`。普通房间里的 `g.test` ⇒ `TEST_FORBIDDEN`。
- 回归：`smoke-mods` 118/118 与 114/114（含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code NSUK）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）一致**；启动摘要逐字符相同。

### 仍未移植

- `installTestTrace` 的**输入日志 / 重放**（`[test-input]` journal、`decodeTestTrace` 已移植但服务端不落盘）——
  属于 JS 运行时管线，端口侧按项目既有决定不逐行照搬。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- `permessage-deflate` / `welcome.transport`。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：`room.state.support` 的助战目录 + 重复 hello 的可见变化判据（2026-11-26）

### 本批做了什么

- **`room.state.support`**（`lobby.js supportView` / `sendState`）：单播的那一份 `room.state` 现在带本房的助战目录
  `{ enabled, label, tiers: supportPicker(cfg), capacity, slots }`（`Support.NormalizeSupportConfig` /
  `SupportTiers` / `SupportPicker` / `SupportCapacity` 都是已移植的模型）；**广播帧照 JS 不带** —— 助战目录只出现在
  幂等的重复 `room.join` / `room.spectate` 与「没有可见变化的重复 hello」这三条单播路径上。
- **重复 hello 的可见变化判据**（`lobby.js onHello`）：重连（座位 `connected` 由 false 变 true）、大厅里改名、
  没有宿主时的宿主迁移才算「变化」并广播；否则只把 `room.state` 单播给请求者。顺带补上**大厅改名跟着座位走**
  （对局中不改——座位名在对局手里）与**空宿主迁移**。
- **`room.state.seatCap`**：与 JS 的 `toState` 对齐 —— 只在 `≠ MAX_SEATS（4）` 时出现；一个 4 座房的帧不再带这个键
  （客户端 `normalizeSeats` 把缺席读成 4）。

### 验证（`tools/smoke-mods.mjs`，122/122 PASS）

- 新增第 ⑫ 节 4 条：广播的 `room.state`（建房 / 新 join）不带 `support`；幂等 join 的单播帧带 `support` 且与
  JS `normalizeSupportConfig` + `supportPicker` + `supportCapacity` + `supportTiers` 的结果**逐字段相等**；
  同一连接上重复 hello（无变化）⇒ `resumed: true` + 单播 `room.state` 带同一份 `support`。
- 原有 seatCap 断言按新口径改写：`room.setSeatCap 4` ⇒ 帧里**没有** `seatCap` 键、`seats` 数组 4 个。
- 回归：`smoke-mods` 118/118（不带宽限用例，含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code KRQA）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）一致**；启动摘要逐字符相同。

### 仍未移植

- `sendState` 的 `support` 只接在「幂等 join / 幂等 spectate / 无变化 hello」三条路上（与 JS 同一条）；
  其余路径本来就不带，未额外扩展。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- `permessage-deflate` / `welcome.transport`。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：`server.transport` 的进程级收敛与 `welcome.transport`（2026-11-26）

### 本批做了什么

- 移植 `server/http/websocket.js transportPolicy` 的**声明收敛**：各已装载包的 `server.transport`（形状与上下界
  早已由 `WorkshopServer.ParseTransportDecl` 归一化）里，**包 id 小的赢**，其余每一包一条
  `[workshop] server.transport declared by "<id>" is ignored: "<winner>" declares it too and the smaller pack id wins (DESIGN §28.3)`
  （stderr，与 JS `log.warn` 同一条）；没有包声明 ⇒ 整层不存在（`welcome` 不带 `transport`，实机 17 包因此逐字节不变）。
- **`welcome.transport` 报生效值**：赢家声明 `deflate: false` 时与 JS 逐字相同（
  `{ deflate:false, params:null, maxPayload:65536, threshold:null }` + 同一条 info 日志）；赢家声明 `deflate: true` 时，
  本端口**不实现 permessage-deflate**，所以如实报 `deflate: false`（同样的 `maxPayload` / `threshold:null`），
  启动日志点名 `requested … not available on this server (the C# port does not implement permessage-deflate);
  sockets stay uncompressed` —— 这是本批唯一的刻意偏差，理由是 `transportPolicy` 自己的规则「报生效值，不报声明值」。
- `Lobby` 构造时算一次（`WorkshopSet.LoadedPacks` 已有缓存，不重复打印装载日志）。

### 验证（`tools/smoke-transport.mjs`，10/10 PASS）

- 新增两个合成 app（`tools/make-transport-app.mjs`）：`transport-app`（`alpha-off` / `mid-on` / `zeta-on` 都声明）、
  `transport-on-app`（`solo-on` 声明 `deflate:true`）。
- `transport-app`：`welcome.transport` 与期望的生效值逐字段相等；启动日志里 `mid-on` / `zeta-on` 各一条「被 alpha-off
  盖住」，以及 `alpha-off` 的 `deflate: false` info 行（文案逐字）。
- `transport-on-app`：`welcome.transport` 仍如实报 `deflate:false`，启动日志点名「requested … not available」。
- 对照组 `gates-app`（没有包声明 `server.transport`）：`welcome` **不带** `transport` 键。
- 回归：`smoke-mods` 122/122 与 118/118（含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code FFMW）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）一致**；启动摘要逐字符相同。

### 仍未移植

- **真正启用 permessage-deflate**（ASP.NET 的 `WebSocket` 不协商扩展；要自己实现 RFC 7692 帧层）——
  `welcome.transport` 只如实报「没开」。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：`/healthz?traffic=1` 的流量计数（`server/http/traffic.js`）（2026-11-26）

### 本批做了什么

- `Traffic.cs`（新）：`traffic.js` 的计数面 —— HTTP 按 `AssetPaths.TrafficCategory` 五类
  （assets / audio / code / data / other）记响应数 / 体字节 / 304 数，`http.total` 是各类之和；WebSocket 记
  `connections / wireOut / wireIn / payloadOut / payloadIn / messagesOut / messagesIn / open`；
  `snapshot()` 的形状与 JS 的 `traffic` 对象同字段（`since` ISO / `seconds` / `http` / `ws`）。
- HTTP 那一半用一层**计数流**包住 `Response.Body`，装在响应压缩中间件**之前** ⇒ 量到的是压缩后的体字节
  （与 JS 的 `meter` 同口径）；101（WebSocket 升级）不计进 HTTP —— 那一份归 socket 计数器。
- WebSocket 那一半接在 `Peer` 上：`Send` 记一帧、接收循环每收完一条消息记一帧（载荷字节）；连接开/关在
  `AcceptAsync` / `finally` 里记。**端口差异（如实记）**：ASP.NET 不暴露 socket 级字节计数，`wireOut` / `wireIn`
  用载荷字节顶上（本端口无压缩，帧头不计）。
- `/healthz?traffic=1`：`wantsTraffic` 与 `routes.js` 同一条正则语义（`traffic` / `=1|true|yes`，空值不算），
  且只有**本地端**才给（客户端地址解析与 `/ws` 同一条 `ResolveClient`，转发头说成公网地址就没有）。

### 验证（`tools/smoke-traffic.mjs`，13/13 PASS）

- 不带 `?traffic` / `?traffic=0` ⇒ 没有 `traffic` 键；`?traffic=1`（本地端）⇒ 有；转发头说成公网地址 ⇒ 没有。
- `/js/main.js` 记进 `code`（requests ≥ 2、bytes > 0），`If-None-Match` 复访 ⇒ `code.notModified ≥ 1`；
  `/data/chess.json` 记进 `data`；`http.total.requests` = 各类之和；`since` 可解析、`seconds ≥ 0`。
- WebSocket：一条连接 + hello/welcome 之后 `connections=1`、`open=1`、`messagesIn/Out ≥ 1`、`payloadIn/Out > 0`；
  断开后 `open=0`、`connections` 仍是 1。
- 回归：`smoke-mods` 122/122 与 118/118（含启动摘要对拍）、`smoke-handshake` 20/20 与 15/15、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code NGBN）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、
  `smoke-voicecdn` 13/13、`smoke-report` 14/14。
- 真实 17 包：报告行前 **116/116（内容 + 顺序）一致**；启动摘要逐字符相同。

### 仍未移植

- `?traffic=1` 附带的 **`assetHashes`**（`assetIndex.stats()` + 视图统计：ready / building / generation /
  models / last）—— 本端口的 `AssetIndex` 只暴露文件数，没有这套状态机。
- 真正的 socket 级 wire 字节（ASP.NET 不暴露；当前用载荷顶上）。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：`/healthz?traffic=1` 的 `assetHashes`（`assetIndex.stats()` + `assetViews.stats()`）（2026-11-26）

### 本批做了什么

- **`AssetIndex`**（`server/http/assetIndex.js`）：补上 `last` 构建统计与 `stats()` ——
  `{ ready, building, generation, files, models, last: { files, bytes, hashed, reused, ms, at, error } }`。
  `Build()` 在 stat 阶段就累计 `bytes`（每个存在的文件一次，与 JS 的 `bytes += st.size` 同一条，读失败也算），
  提交时与 records / 代次 / `_lastBuildAt` 在**同一个同步步骤**落 `last`（毫秒用 double，`at` 是 UTC ISO 到毫秒、
  无错时 `error: null`）；首次构建 / 重扫抛错时 `last.error` 记消息并照旧打 stderr。
- **`AssetIndex.OnChange`**：代次真的变了（新哈希 / 文件表变化）之后回调一次，不在锁里调 —— 对应 JS 的
  `onChange(fn)`；`AssetViews` 借它重建三张视图。
- **`AssetViews`**（`assetViews.js rewriteManifest` 的返回值 + `stats()`）：`walk` / `own` / `model` 穿一个两格计数 ——
  `own`：有哈希 ⇒ `hashed++`；URL 认得出来（`relOf` 非空）但没哈希 ⇒ `plain++`；`model`：成员全认得才进模型表，
  有模型哈希 ⇒ 每个 URL 记 `hashed`，否则整组记 `plain`（`spine/…` 分组按模型走同一条，`chars` 与 `groups` 两处
  共用同一份骨架/图集/贴图顺序）。`View` 保存 `hashed` / `plain`，`stats()` 每张已建视图报 `{ bytes, hashed, plain }`。
- **`AssetViews.RebuildAll()` + 预热**：`assets.Start()` 之前订阅 `OnChange`，另有一个后台任务等
  `assets.Ready` 后再建一次（JS 的 `onChange(rebuildAll)` + `whenReady().then(rebuildAll)`）；`RebuildAll`
  串行化（`_buildGate`），两条路同时到也只把同一批清单建一遍。
- **`/healthz?traffic=1`**（只对本地端）：在 `traffic` 之后加
  `assetHashes = { ...assetIndex.stats(), views: assetViews.stats() }`（`routes.js healthReport` 的同一条）；
  非本地端 / 不带 `?traffic` 时两个键都不出现。

### 验证（`tools/smoke-traffic.mjs`，21/21 PASS）

- 新增第 ⑤ 节 8 条：`assetHashes` 与 `traffic` 同现、顶层六键（ready / building / generation / files / models / last）、
  `ready=true` / `files ≥ 1` / `generation ≥ 1`、`last` 自洽（`files` = 索引文件数、`bytes > 0`、
  `hashed + reused = files`、`error === null`、`at` 可解析 ISO、`ms ≥ 0`）、`views["assets.json"]` =
  `{ bytes > 0, hashed + plain > 0 }`、服务出去的 `/data/assets.json` 里真有 `/~<16hex>/` 段；
  转发头说成公网地址时连 `assetHashes` 也拿不到。
- **与 JS 逐字段对拍**（同一发行包、同一 `.cache/asset-hashes.json`，两台服务器同时起）：`files 34308`、`models 771`、
  `last.files 34308`、`last.bytes 1266226115`、`last.error null`；
  `views.assets.json { bytes 3872024, hashed 25294, plain 0 }`、
  `views.local-assets.json { bytes 263410, hashed 2002, plain 0 }`、
  `views.local-fx.json { bytes 1775556, hashed 15234, plain 0 }` —— 两侧逐键相等（`last.ms` / `last.at` 是环境相关值）。
- 回归：`smoke-mods` 118/118 与 123/123（短宽限，含启动摘要对拍）、`smoke-handshake` 15/15 与 20/20、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code SCAB）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-voicecdn` 13/13、
  `smoke-report` 14/14。
- 真实 17 包：启动日志 `[workshop]` 行（116 条报告 + 摘要）与第 50 批基线 **116/116（内容 + 顺序）一致**，
  启动摘要逐字符相同。

### 仍未移植

- 真正的 socket 级 wire 字节（ASP.NET 不暴露；当前用载荷顶上）。
- 真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤。
- 真正启用 permessage-deflate（`welcome.transport` 只如实报「没开」）。
- 包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## Web 服务端：安全响应头与站点 CSP（`http/common.js setSecurityHeaders` + `http/csp.js`）（2026-11-26）

### 本批做了什么

- **`setSecurityHeaders`**：每条 HTTP 回答（任何路由之前）都带 `X-Content-Type-Options: nosniff` 与
  `Referrer-Policy: same-origin`。
- **`Csp.cs`（新，`server/http/csp.js`）**：`siteCsp(publicDir, cdnBase, workshopBase)` 逐字移植 ——
  只给 `index.html` / `studio/*.html` / `dev/*.html` 里的 **import map** 算 `'sha256-<base64>'`（Set 去重、保持出现顺序），
  `script-src` 是 `'self'` + 这些哈希；`style-src` 放 `fonts.googleapis.com`；`font-src` 放 `fonts.gstatic.com`；
  `img-src` / `media-src` 放 `data:` / `blob:`；`worker-src 'self' blob:`、`frame-src 'self'`、`object-src 'none'`、
  `base-uri 'none'`。
- **CDN 源只进被动类型**：`assetCdnOrigin` 只接受干净的绝对 `http(s)` URL（其余 null），三个变量
  （`SP_CDN_BASE`、`SP_ASSET_CDN`、`SP_WORKSHOP_CDN`）的 origin 去重后并进 `font-src` / `img-src` / `media-src` /
  `connect-src`，**绝不进** `script-src` / `style-src` / `frame-src` / `object-src`。
- **开关**：`SP_CSP=off` 只是不加 CSP 那一条（nosniff / referrer 照旧）；`SP_CDN_BASE` 空时按 JS 回落到
  `SP_ASSET_CDN`。
- 端口差异（如实记）：C# 的中间件也作用在 101（WebSocket 升级）响应上；JS 的升级路径绕过 `routes.js`，
  那条回答没有这几个头 —— 客户端不可见，未做特判。

### 验证（`tools/smoke-csp.mjs`，12/12 PASS）

- 期望值直接 import 原版 `server/http/csp.js` 的 `siteCsp`（同一个 app 目录）算出来：
  `GET /` 的 `Content-Security-Policy` 与 JS **逐字符相等**（含 import map 的 sha256）；
  `/`、`/healthz`、`/data/chess.json`、404 都带 nosniff + referrer。
- `SP_CSP=off` ⇒ 没有 CSP 头，nosniff / referrer 仍在。
- CDN 环境（`SP_CDN_BASE=https://cdn.example.com/asset`、`SP_WORKSHOP_CDN=https://workshop.example.com/x`、
  另有应被忽略的 `SP_ASSET_CDN=ftp://…`）⇒ 与 JS `siteCsp(publicDir, base, workshop)` 逐字符相等；
  两个源只出现在 img / media / font / connect，**不在** `script-src`；非 http(s) 的变量不出现。
- 回归：`smoke-mods` 118/118 与 123/123（短宽限，含启动摘要对拍）、`smoke-handshake` 15/15 与 20/20、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code GPLC）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、
  `smoke-voicecdn` 13/13、`smoke-report` 14/14、`smoke-csp` 12/12。
- 真实 17 包：启动日志 `[workshop]` 行（116 条报告 + 摘要）与第 50 批基线 **116/116（内容 + 顺序）一致**，
  启动摘要逐字符相同。

### 仍未移植

- `http/boot.js` 的**优雅停机**（SIGINT/SIGTERM ⇒ `lobby.shutdown('shutdown')` 给每个房间发
  `room.closed {reason:'shutdown'}`，随后每条 socket 发 1001 关闭帧、1 秒后 terminate、5 秒兜底退出）——
  本端口尚未接 `ApplicationStopping`；Windows 下从外部触发 Ctrl+C 的可验证路径还需要一个测试夹具。
- 真正的 socket 级 wire 字节；真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤；permessage-deflate；
  包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## 启动前：更新包收尾（`server/update.js` applyPendingUpdate）（2026-11-26）

### 本批做了什么

- **`Update.cs`（新）**：`server/update.js` 的移植（docs/DEPLOY.md §1.5 / §7）——
  - 解析 / 校验：`MANIFEST.json` / `UPDATE.json` 的 `{format, app, files:{path:{size, sha256}}, from, count, bytes, removed}`
    形状、`pathProblem` / `removalProblem`（相对路径、无 `..` / 点段、无盘符 / 反斜杠 / 控制 / 通配字符、不是 `.env` /
    `.venv*` / 日志 / 缓存 / 服务设置、不是更新自己的文件）、错误文案与 JS 逐字相同；
  - `verifyFiles` / `deleteRemoved`：运行时文件（非 docs / 非 scripts / 非 tools）缺失或字节不同 ⇒ **服务器不启动**
    （退出码 1、双语「只能覆盖在 v… 上」两条消息、什么都不删、`UPDATE.json` 留着）；`removed` 只在仍是某个基线版本的
    字节时才删（本地改过的保留、非普通文件 / 符号链接 / 安装目录外 / 大小写同名新文件跳过），随后删空文件夹；
  - `UPDATE.json` → `.update-applied.json`（改不动就警告并留到下次启动）；素材 / docs / 本地素材缺口各自的警告行；
  - `ListedArtFiles` / `LocalArtGaps`（`data/local-assets.json` 列出但不在磁盘上的素材）。
- **接线**（`Program.Main`）：解析完 `--app`、确认目录存在之后、读任何数据之前跑 `Update.ApplyPendingUpdate(appDir)`，
  `state == "failed"` ⇒ `return 1`（与 `boot.js runMain` 的第一步同一条）。没有 `UPDATE.json` 时零输出。
- 未移植：`checkInstall`（只给 `npm run doctor` 的只读体检用，不是服务端运行时路径）。

### 验证（`tools/smoke-update.mjs`，16/16 PASS）

- 每个用例都在 `artifacts/gates-app` 的新拷贝上跑；**期望值来自原版 `applyPendingUpdate` 对另一份同内容拷贝的执行**
  （同一份代码），比日志行（stdout 的 log / stderr 的 warn+error，逐行）与最终文件树：
  ① 没有 `UPDATE.json` ⇒ 照常启动、零 `[update]` 行；
  ② 合法更新包 ⇒ 旧文件与空文件夹删除、改名为 `.update-applied.json`，stdout / stderr / 文件树与 JS 相同；
  ③ 本地改过的旧文件 ⇒ 保留 + 同一行「保留了 N 个…」；
  ④ `MANIFEST.json` 与磁盘不一致（运行时文件）⇒ 退出码 1、什么都不删、`UPDATE.json` 留着、双语两条消息与 JS 相同；
  ⑤ `format: 2` 与 `removed: ["../outside.js"]` ⇒ 警告后照常启动、文件原样、警告行与 JS 相同。
- 回归：`smoke-mods` 118/118 与 123/123（短宽限，含启动摘要对拍）、`smoke-handshake` 15/15 与 20/20、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code XMRD）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、
  `smoke-voicecdn` 13/13、`smoke-report` 14/14、`smoke-csp` 12/12。
- 真实 17 包：C# stderr 的 116 条 `[workshop]` 报告行与**原版 `loadData(app/data, { workshopDir })` 的 warn 输出**
  逐行相同（内容 + 顺序，0 差异）；启动摘要仍与 `workshopSummary(report)` 逐字符相同（`smoke-mods --server-log`）。

### 仍未移植

- `http/boot.js` 的优雅停机（SIGINT/SIGTERM ⇒ `room.closed {reason:'shutdown'}` + 每条 socket 1001 + 1 秒 terminate /
  5 秒兜底）—— 本端口尚未接 `ApplicationStopping`；Windows 下从外部触发 Ctrl+C 的可验证路径还需要一个测试夹具。
- `checkInstall`（doctor 的只读体检）；启动横幅（Local / LAN / Studio / cloudflared —— Studio 属结构上限）。
- 真正的 socket 级 wire 字节；真正的内容集 / 玩法插件层；`seatSettings` 跨内容过滤；permessage-deflate；
  包 JS 动态 import / 执行（`kits/*.js`、`server.preDispatch` 模块本体、`server.battle/meta/room/modules`、
  受信任插件运行时 `/x/…`、插件工作台）—— 结构上限。

## 启动面与身份：启动横幅 / 端口占用提示 / `/healthz.version|app` / `cs` 逐字节对齐（2026-11-26）

### 本批做了什么

- **`Boot.cs`（新，`server/http/boot.js`）**：`lanUrls(port)`（非内部地址，IPv4 先、IPv6 后；链路本地 `fe80::` 跳过；
  同一 /64 只留一个；**只列已启用的接口** —— 跳过 Windows 上未连接的 169.254/16 适配器，与 libuv 的接口表同一条）、
  `displayHost`（通配 ⇒ `localhost`，IPv6 字面量加方括号）、`printBanner`（首尾空行 + 标题 + Local + LAN（仅通配监听）
  + Internet；Studio 行属未移植的结构面）。
- **端口被占用**（`boot.js runMain`）：`app.Start()` 失败且是 `AddressAlreadyInUse`（Kestrel 的 IOException 内层
  SocketException）⇒ `端口已被占用 / port in use: <port>. Try PORT=3001 npm start`（stderr）+ 退出码 1，且**不打印横幅**；
  其它启动失败 ⇒ `[boot] failed to start …` + 退出码 1。改用 `Start()` → 横幅（打印**真正绑到的**端口）→ `WaitForShutdown()`，
  与 JS「先监听、后横幅」同序。
- **`/healthz` 身份字段**（`routes.js healthReport`）：`version` 改为 `PROTOCOL_VERSION`（数字 2，原先是字符串
  "0.19.1"）、`app` 改为 `UPSTREAM_VERSION`（"0.3.1"）；`APP_VERSION`（0.19.1）单独留作内容哈希的版本键。
- **`/healthz.mods` / `.modPacks` 在第一条 hello 之前就在**（`lobby.js` 的 `modSet` 构造时就已算好）：`stats()` 先
  `EnsureProcessMods()`（加锁、只算一次，等 `ModCatalog` 的后台哈希）；`mods` 摘要与 `modPacks` 数与 JS 相等。
- **`cs` 与 `/data.js` 逐字节对齐**：`StaticSite.DataShim` 的第一行曾是 `Generated by Stronghold.Server`，改成 JS
  `DATA_SHIM_JS` 的原文（`Generated by server/index.js …`）；`[content] vanilla …` 日志改为只报前 16 位（JS 同）。

### 验证（`tools/smoke-boot.mjs`，16/16 PASS）

- 默认监听：标题行 `… Alliance v0.3.1`（期望取自 `shared/constants.js`）、`Local: http://127.0.0.1:<port>`、
  `Internet: cloudflared tunnel --url http://localhost:<port>`、**没有** LAN 行、顺序为 空行 → 标题 → Local → Internet。
- `/healthz.version === 2`（数字）、`.app === UPSTREAM_VERSION`，`ok/build/content.vanilla` 仍在。
- 通配监听（`--host 0.0.0.0`）：`Local: http://localhost:<port>`；LAN 行与 JS `lanUrls(port)` **同集合同数量**，IPv4 全在 IPv6 前。
- 端口被占用：第二实例退出码 1、stderr 逐字提示、不打印横幅。
- **与 JS 侧逐字段对拍**（同一发行包，两台服务器同起）：`version 2/2`、`app 0.3.1/0.3.1`、`build` 相同、
  `content.vanilla` 相同（`fd121d99bc8f34a9…`）、`mods` 摘要相同（`a1634c14cd0925ff…`）、`modPacks 17/17`、
  `GET /data.js` 两侧**逐字节相同**（419 字节）。仅剩的键差异是已知的：JS 有 `modHealth`（包的服务端模块，结构上限），
  本端口有 `accounts / pendingAvatars / bindings`（运维附加字段）。
- 回归：`smoke-mods` 118/118 与 123/123（短宽限，含启动摘要对拍）、`smoke-handshake` 15/15 与 20/20、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code MXZR）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、
  `smoke-voicecdn` 13/13、`smoke-report` 14/14、`smoke-csp` 12/12、`smoke-update` 16/16、`smoke-boot` 16/16。
- 真实 17 包：`[content] vanilla fd121d99bc8f34a9 (373 code files, 19 data files)` 与 JS 逐字符相同；`[workshop]`
  116 条报告行仍与 `loadData(app/data, { workshopDir })` 逐行相同（上一批已钉，装载代码本批未动）。

### 仍未移植

- `http/boot.js` 的优雅停机（SIGINT/SIGTERM ⇒ `room.closed {reason:'shutdown'}` + 每条 socket 1001 + 1 秒 terminate /
  5 秒兜底）—— Windows 下从外部触发 Ctrl+C 的可验证路径还需要一个测试夹具。
- `checkInstall`（doctor 的只读体检）；Studio 页（`/studio/`、启动横幅的 Studio 行）。
- 真正的内容集 / 玩法插件层（含 `modHealth` / `plugins` 健康格）；`seatSettings` 跨内容过滤；permessage-deflate；
  真正的 socket 级 wire 字节；包 JS 动态 import / 执行 —— 结构上限。

## 优雅停机：SIGINT ⇒ `room.closed {shutdown}` + 1001 关闭帧（`http/boot.js` runMain）（2026-11-26）

### 本批做了什么

- **`Lobby.Shutdown(reason)`**（`lobby.js shutdown`）：锁内 `DisposeRoomLocked` 每个房间（成员 / 观战者收
  `room.closed {reason}`，断线的记在会话上）、清掉宽限定时器、清空野排队列、停掉队列与清扫定时器；对局的销毁动作
  在锁外执行。
- **`Lobby.CloseAllSockets(code, reason)`**（`net.js network.close`）：对**每一条**打开的 socket（含还没 hello 的，
  `_allPeers` 在 `AcceptAsync` / `Detach` 里维护）发 1001 关闭帧，1 秒后 `Peer.Abort()` terminate（不等对端握手）。
- **`Program`**：`Console.CancelKeyPress` ⇒ 打印 `\n[SIGINT] shutting down…` 并 `StopApplication()`；第二次信号
  `forced exit`（退出码 1）；`ApplicationStopping` 里先 `lobby.Shutdown("shutdown")` 再 `CloseAllSockets()`；
  `HostOptions.ShutdownTimeout = 5s`（对应 JS 的 5 秒兜底）。

### 验证（`tools/smoke-shutdown.mjs`，8/8 PASS）

- 真用户路径：测试用一台**独立控制台**里的 PowerShell 驱动 `-NoNewWindow` 起服务器（共享那个新控制台），
  等测试建好两人 coop 房后放下 `go.flag`，在**同一控制台**发 `CTRL_C_EVENT`（Node 不在那个控制台里，不受波及）。
- 断言：房主 / 客人**都在 ~1 秒内**收到 `room.closed { reason: 'shutdown' }`；两条 socket 都以 **1001** 关闭
  （硬杀会是 1006）；进程 ≤10 s 退出；日志有 `[SIGINT] shutting down…` 且没有 `forced exit`。
- 回归：`smoke-mods` 118/118 与 123/123（短宽限，含启动摘要对拍）、`smoke-handshake` 15/15 与 20/20、
  `smoke-pack-data` 66/66、`smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、
  `smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS（code SJEY）、`smoke-gates` 15/15、
  `smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、
  `smoke-voicecdn` 13/13、`smoke-report` 14/14、`smoke-csp` 12/12、`smoke-update` 16/16、`smoke-boot` 16/16、
  `smoke-shutdown` 8/8。
- 真实 17 包（最终二进制）：C# stderr 的 116 条 `[workshop]` 报告行与原版 `loadData(app/data, { workshopDir })`
  的 warn 输出逐行相同（0 差异）；`[content] vanilla fd121d99bc8f34a9 (373 code files, 19 data files)` 与 JS 逐字符相同。

### 仍未移植

- SIGTERM（POSIX 信号 / Windows 服务停服）走的是 ASP.NET 自己的停止路径 —— `ApplicationStopping` 同一套回调，
  但没有像 SIGINT 那样的 `[SIGTERM] shutting down…` 日志行（Windows 控制台没有 SIGTERM 可触发）。
- `checkInstall`（doctor 的只读体检）；Studio 页。
- 真正的内容集 / 玩法插件层（含 `modHealth` / `plugins` 健康格）；`seatSettings` 跨内容过滤；permessage-deflate；
  真正的 socket 级 wire 字节；包 JS 动态 import / 执行 —— 结构上限。

## 语言包：`/packs/index.json` 与 `/packs/<id>/<file>`（`server/plugins/registry.js` 的包那一半）（2026-11-26）

### 本批做了什么

- **`PackIndex.cs`（新）**：`server/plugins/registry.js` 的**语言包扫描** ——
  - `public/i18n/<code>.json` 单文件语言包：语言码（`isLangCode`，`zh` 是源语言永远不是包）、JSON 对象、
    清单取文件里的 `_meta`（`Manifests.ReadPackManifest`）；`files.ui = /i18n/<name>`，有 `data/i18n/<name>` 时
    再给 `files.data = /data/i18n/<name>`；`strings = I18nPacks.CountStrings`。
  - `packs/<id>/pack.json` 文件夹包：清单 1 + `files` 角色（清单点名的文件必须真实存在且在包目录内），
    `type` 必须是受支持的类型（`lang`）；lang 包的 `strings` 取自它自己点名的 ui 文件。
  - 产出 `shared/packs.js buildPackIndex` 的正文（`{version:1, app:0.3.1, packs:[…]}`，按 type 再按 id）与启动日志行
    `[packs] lang en (English), lang ja (日本語), …`（没有包时 `[packs] none`）；坏条目按 JS 的
    `[packs] <where> skipped: <problems>` / `[packs] <where>: <warning>` 写 stderr（「— 通俗解释」那一小段未移植）。
- **`Packs.PackIndexEntry`**：`base` 为 null 时**不写这个键**（JS 的 `base` 是 undefined，JSON 里不出现）。
- **`StaticSite`**：`/packs/index.json` 送扫描结果（`Cache-Control: no-store`，与 JS 的 `sendJson` 同一条）；
  `/packs/<id>/<rel>` 只服务**清单点名**的文件（`no-cache` + ETag/Range/压缩，与 `serveFile(..., 'packs', …)` 同）；
  其它 `/packs/…` 404。没扫到包时仍是 `{"packs":[]}`（旧行为）。
- **`Program`**：起服时扫一次（JS `registry.refresh(true)` 的同一时机），`[content]` 之后打印 `[packs] …`。

### 验证（`tools/smoke-packs.mjs`，12/12 PASS）

- 期望值来自原版 `createPluginRegistry` 对**同一个 app 目录**的 `refresh(true)` + `index()`：
  真实安装的 `/packs/index.json` 与 JS 索引**逐字段相同**（4 个语言包 en / ja / ko / zh-TW，authors / credits /
  fallback / complete / machineTranslated / numberUnits / strings / files 全同）；启动 `[packs]` 行与 JS 逐字符相同。
- `/i18n/en.json` 200 且是 English 的 UI 文件（注：这条路由送的是包合并体，见工坊 i18n 那一批；不是磁盘原文）。
- 合成 app（`artifacts/gates-app` 拷贝 + 一个 `packs/testpack/pack.json` + 一个坏掉的 `public/i18n/bad.json`）：
  索引与 JS 相同（文件夹包在、坏文件被跳过并点名）；`strings = 2`、`files.ui = /packs/testpack/ui.json`；
  清单点名的文件 200 且内容 = 磁盘，清单没点名的文件 404。
- 回归：`smoke-mods` 118/118 与 123/123、`smoke-handshake` 15/15 与 20/20、`smoke-pack-data` 66/66、
  `smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、`smoke-conflict` 10/10、
  `smoke-web-fullmatch` 8 项 ALL PASS（code ENFT）、`smoke-gates` 15/15、`smoke-manifest` 21/21、
  `smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、`smoke-graph` 15/15、
  `smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、`smoke-voicecdn` 13/13、
  `smoke-report` 14/14、`smoke-csp` 12/12、`smoke-update` 16/16、`smoke-boot` 16/16、`smoke-shutdown` 8/8、
  `smoke-packs` 12/12。
- 真实 17 包：`[content]` 行不变、`[packs] lang en (English), lang ja (日本語), lang ko (한국어), lang zh-TW (繁體中文)`
  与 JS 相同；116 条 `[workshop]` 报告行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- 插件层（`plugins/<id>/plugin.json`：manifest 2 的 lang / cosmetic / ui / content 插件、`/plugins/index.json`、
  `/vs/…`、`/p/<id>/<hash8>/…`、信任与脚本运行时）—— 本安装只有 `plugins/_template`，索引因此与 JS 相同。
- `registry` 的**热重扫**（文件夹一变就重读、`/packs/index.json` 随磁盘更新）：本端口起服时扫一次。
- `checkInstall`（doctor 的只读体检）；Studio 页；`modHealth` / `plugins` 健康格；`seatSettings` 跨内容过滤；
  permessage-deflate；真正的 socket 级 wire 字节；包 JS 动态 import / 执行 —— 结构上限。

## 内容集清单与插件目录：`/cs/<cs16>/index.json` 与 `/plugins/index.json`（2026-11-26）

### 本批做了什么

- **`SimContent`**：保留 `simFiles`（路径 → sha256，含 `/data.js` 垫片）与 `data`（名字 → {file, sha256, bytes}），
  并新增 `IndexBody()` —— `server/plugins/identity.js contentIndexOf(content)` 的正文：
  `{ v:1, cs, app, vanilla:true, sim, simFiles, data:{名字:{url:"/data/<file>?v=<sha 前 8 位>", sha256, bytes}},
  plugins:[], settings:{} }`（URL 的路径段按 `encodeURIComponent` 的字符集编码）。
- **`/cs/<cs16>/index.json`**（`Program`）：`cs16 = cs[0..16]` 对上时送上面那份正文，`Cache-Control:
  public, max-age=31536000, immutable`、`ETag: "cs-<cs16>-v1"`、`If-None-Match ⇒ 304`
  （JS `IMMUTABLE_JSON` + `isNotModified` 的同一条）；别的内容摘要 / `/cs/<cs16>/其它文件` ⇒ 404
  （「带玩法插件的内容集」那一层未移植，本安装也没有）。
- **`/plugins/index.json`**（`Program`，从 `StaticSite` 的空目录搬出来）：`buildPluginIndex([], { vanilla: cs })` 的形状 —
  `{ version:1, app:"0.3.1", api:{current:2,min:1}, content:{vanilla:cs}, plugins:[] }`，`Cache-Control: no-store`。
  原先的静态空目录里 `app` 写的是 "0.19.1"、没有 `content.vanilla`，两处都修了。

### 验证（`tools/smoke-content-set.mjs`，10/10 PASS）

- 期望值来自原版 `computeVanillaContent({ simDir, sharedDir, dataDir, shim: DATA_SHIM_JS })` + `contentIndexOf`：
  `/cs/<cs16>/index.json` 与 JS **逐字段相同**（sim / simFiles / data 的 url·sha256·bytes / v / app / vanilla /
  plugins / settings 全同）；data 的 URL 都带 `?v=<sha 前 8 位>`、simFiles 含 `data.js`。
- 头部：`Cache-Control` 含 `max-age=31536000`、`ETag` = `"cs-<cs16>-v1"`、带 `If-None-Match` ⇒ 304；
  别的内容摘要与 `/cs/<cs16>/chess.json` ⇒ 404。
- `/plugins/index.json` 与 JS `buildPluginIndex([], { vanilla: cs })` 逐字段相同、`no-store`。
- 回归：`smoke-mods` 118/118 与 123/123、`smoke-handshake` 15/15 与 20/20、`smoke-pack-data` 66/66、
  `smoke-room-data` 26/26、`smoke-asset-index` 14/14、`smoke-fever-music` 30/30、`smoke-conflict` 10/10、
  `smoke-web-fullmatch` 8 项 ALL PASS（code KEAM）、`smoke-gates` 15/15、`smoke-manifest` 21/21、
  `smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、`smoke-graph` 15/15、
  `smoke-limits` 15/15、`smoke-testmode` 21/21、`smoke-transport` 10/10、`smoke-traffic` 21/21、`smoke-voicecdn` 13/13、
  `smoke-report` 14/14、`smoke-csp` 12/12、`smoke-update` 16/16、`smoke-boot` 16/16、`smoke-shutdown` 8/8、
  `smoke-packs` 12/12、`smoke-content-set` 10/10。
- 真实 17 包：116 条 `[workshop]` 报告行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- 插件层（`plugins/<id>/plugin.json` manifest 2：`/plugins/index.json` 的条目、`/vs/…` 视觉集、`/p/<id>/<hash8>/…`
  插件文件、信任与脚本运行时）—— 本安装只有 `plugins/_template`，所以 `plugins: []` 与 JS 相同。
- 带玩法插件的内容集（`/cs/<cs16>/<file>` 的补丁数据）与 `seatSettings` 跨内容过滤；`registry` 热重扫；
  `checkInstall`（doctor）；Studio 页；`modHealth` / `plugins` 健康格；permessage-deflate；真正的 socket 级 wire 字节；
  包 JS 动态 import / 执行 —— 结构上限。

## 插件层第一片：`plugins/<id>/plugin.json`（manifest 2 的 lang 类）（2026-11-26）

### 本批做了什么

- **`PackIndex.cs` 扩成四目录扫描**（`server/plugins/registry.js` 的 `scanPlugins` + `crossPluginFindings` + `refresh`
  的两行日志）：
  - 新增 `plugins/<id>/plugin.json`：`plugin.json`（8 MB 内的 JSON）→ `Manifests.ReadPluginManifest`（manifest 2）→
    `listPluginFiles`（点文件跳过、符号链接按链接上报、`WALK_LIMITS` 2000 文件夹 / 12 层 / 50000 条目、文件数到 5001 停）
    → `Manifests.CheckPluginFiles` → 清单点名的路径出圈检查；`_`（模板）与 `.` 开头的目录、顶层文件都不读。
  - **本层只读 lang 类**：`files { ui, data }`（清单点名的才服务，URL 段按 `encodeURIComponent` 字符集）、
    `strings = countStrings(files.ui)`；cosmetic / ui / content / script / trusted 的载荷层（`/vs/`、`/p/`、frame、
    数据补丁、脚本与信任）未移植 —— 这类插件**整条跳过并在日志点名**，不半读半列。
  - **跨条目裁决**：id（不分大小写）只留第一个；一个语种只留一个插件覆盖层（第一个插件文件夹赢，它覆盖内置
    `public/i18n/<lang>.json`，后来的插件文件夹输给它）；依赖缺失 / 版本不符 ⇒ `requires …` 警告。
  - `/packs/index.json` 改走 `packIndexOf`：lang 插件是一条语言条目；覆盖内置语种的插件不进条目表，而是把
    `files.uiOverlay` 挂到那个语种上（有数据文件时再挂 `dataOverlay` / `data`）。
- **`/plugins/index.json`（`Program`）**：改用扫描结果 `packIndex.PluginIndexBody(content.Cs)` —— `buildPluginIndex`
  的正文，条目含 i18n / packs / plugins 三个来源（JS 的 `pluginIndex` 就是这个，本安装因此有 4 个语言条目）。
- **启动日志**：`[packs] …` 之后新增 `[plugins] <id> <version> (<class>, <status>), …`；跳过 / 警告行按
  `[packs]` / `[plugins]` 标签（`plugins/` 开头的条目用后者）；`/packs/<id>/<file>` 对 lang 插件同样只服务清单点名的文件。
- **`tools/smoke-content-set.mjs` 的第 ④ 条修正**：原来比的 `buildPluginIndex([], …)` 是错的（原版服务器用注册表，
  目录里包含语言包）；现在比 `registry.pluginIndex({ vanilla: cs })`。

### 验证（`tools/smoke-plugins.mjs`，19/19 PASS）

- 真实安装：`/plugins/index.json` 与原版 `registry.pluginIndex({ vanilla: cs })` **逐字段相同**（4 个 i18n 语言条目、
  `content.vanilla` = `cs`、`api {current:2,min:1}`）；`no-store`；没有 `source: "plugins"` 的条目；启动日志没有
  `[plugins]` 行；`/packs/index.json` 与 `[packs]` 行不变。
- 合成 app（`artifacts/gates-app` 拷贝 + 4 个插件目录）：
  - `test-lang`（lang xx）：目录条目 class lang / loaded / source plugins / manifest 2 / `files`(=count) 2 / `bytes` 数字；
    它点名的 `ui.json` 200 且等于磁盘，没点名的 `secret.json` 404；
  - `en-overlay`（lang en + files.ui/data）：`/packs/index.json` 的 en 条目带 `files.uiOverlay = /packs/en-overlay/ui.json`
    与 `files.data = /packs/en-overlay/data.json`；覆盖层点名的文件 200；
  - `needy`（requires 不存在的包）：`[plugins] plugins/needy/: requires "nothere" >=1.0.0, which is not installed` 与 JS 逐字符；
  - `broken`（`{`）：`[plugins] plugins/broken/ skipped: …`，索引里没有它；
  - 两份索引、`[packs]` / `[plugins]` 行全部与 JS 扫描逐字段 / 逐字符相同。
- 全量回归（29 个套件 + 两个第二组）：`smoke-mods` 118/118 与 123/123（宽限 1500ms，含启动摘要对拍）、
  `smoke-handshake` 15/15 与 20/20（会话窗口 1200ms / 上限 3）、`smoke-pack-data` 66/66、`smoke-room-data` 26/26、
  `smoke-asset-index` 14/14、`smoke-fever-music` 30/30、`smoke-conflict` 10/10、`smoke-web-fullmatch` 8 项 ALL PASS、
  `smoke-gates` 15/15、`smoke-manifest` 21/21、`smoke-assetsgate` 33/33、`smoke-predispatch` 11/11、`smoke-variants` 16/16、
  `smoke-graph` 15/15、`smoke-assetpack` 17/17、`smoke-largeassets` 18/18、`smoke-limits` 15/15、`smoke-testmode` 21/21、
  `smoke-transport` 10/10、`smoke-traffic` 21/21、`smoke-voicecdn` 13/13、`smoke-report` 14/14、`smoke-csp` 12/12、
  `smoke-update` 16/16、`smoke-boot` 16/16、`smoke-shutdown` 8/8、`smoke-packs` 12/12、`smoke-content-set` 10/10、
  `smoke-plugins` 19/19。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同；`[packs]` 行不变。

### 仍未移植

- 插件层的其余类：cosmetic（素材覆盖 → `/vs/<…>/overlay.json`、`/p/<id>/<hash8>/…`、Spine 锁）、ui（frame + frame CSP +
  slots）、content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `registry` 的热重扫（文件夹一变就重读）、`checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、
  带玩法插件的内容集补丁与 `seatSettings` 跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、
  包 JS 动态 import / 执行 —— 结构上限。
- `Intl.DisplayNames` 的语言显示名仍是委托（缺省恒等）：manifest 不带 `name` / `englishName` 时，原版回
  “English / 日本語 / …”，本端口回语言码（夹具一律带名字，与既有约定相同）。

## 插件层第二片：`ui` 类（frame、`/p/<id>/<hash8>/<path>`、插槽警告）（2026-11-26）

### 本批做了什么

- **`PackIndex.ReadUiFrame`**（`registry.js readUiFrame`）：ui 插件的 frame 是 `entry.client` 所在文件夹下的
  `.html / .js / .css / .png`；组合 = `plugin.json`（去掉 `notices` / `theme` 后的规范 JSON 的 SHA-256）+ 每个 frame 文件
  的哈希，`writes` = `{entry, slots}` 的规范 JSON 哈希；`vs = visualHashOf({assets: sha256(data/assets.json), overlays:[组合]})`
  （没有 `assets.json` ⇒ null）；目录的 `ui` 格带 `slots / entry / vs / bytes / frameFiles`（frame 文件 → SHA-256）。
  `plugin.json` 参与组合但**不**服务；扫描后目录里换上的符号链接一律 404。
- **`/p/<id>/<hash8>/<path>`**（`StaticSite.ServePluginFileAsync`，`server/http/static.js` 的同一条）：只有 loaded 条目
  点名的 frame 文件；`id` / 8 位小写十六进制 / 段内无点段 / `isPackPath` 全部合格才查表；响应 ETag = 那 16 位内容哈希，
  URL 的哈希段**点名这些字节**才 `public, max-age=31536000, immutable`，否则 `no-cache`（仍是这份字节）；ui 的
  200 / 206 / 304 都带 `shared/plugins/ui.js UI_FRAME_CSP`（含 `sandbox allow-scripts`）。
- **插槽警告**：两个 ui 插件要同一个 slot ⇒ 每个各一行
  `[plugins] <where>: slot <slot> is also requested by <ids>; the match shows one at a time and the player switches`。
- 差异（有意/上限）：判「还是扫描时那份字节」用**请求时重算 SHA-256**（比 JS 的 size/mtime/inode/ctime 更严，
  不会把改过的字节误判成 immutable）；文件变了只按 `no-cache` 照送，不触发重扫（热重扫仍未移植）。

### 验证（`tools/smoke-plugins.mjs`，26/26 PASS）

- 合成 app 新增 `ui-board`（frame：`index.html` / `app.js` / `style.css` / `pic.png`，slot `hud.right`）与 `ui-tabs`
  （同 slot，触发警告），并放一份最小 `data/assets.json` 让 `vs` 有值：
  - `/plugins/index.json` 与 JS `registry.pluginIndex` **逐字段相同**（含 `slots` / `entry` / `frameBytes` / `frameFiles` / `vs`）；
  - `/p/ui-board/<hash8>/ui/index.html` 200、内容 = 磁盘、`immutable`、ETag = 哈希前 16 位、CSP = JS `UI_FRAME_CSP`；
    `If-None-Match` ⇒ 304 且仍带 CSP；哈希段不对 ⇒ 200 + `no-cache`；`secret.json` / `%2E%2E` ⇒ 404；
  - 两条 slot 警告与 JS `scanPlugins(...).warnings` 逐字符相同。
- 全量回归（29 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 26/26。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- cosmetic 类（素材覆盖 → `/vs/<…>/overlay.json` 的视觉集文档、Spine 锁、`/p/` 的扩展名缺省音频回退、`artBytes`）与
  content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `registry` 热重扫、`checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与
  `seatSettings` 跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## 插件层第三片：`cosmetic` 类（素材覆盖、`/vs/<vs16>/overlay.json`、音频回退）（2026-11-26）

### 本批做了什么

- **`PackIndex.ReadVisual`**（`server/plugins/registry.js readVisual`）：
  - 清单的 `assets` 部分（inline 对象，或点名的那个 `.json` 文件 + 8 MB/深度/数值限制）；
  - `plugin.lock.json`（`Visual.ReadPluginLock`，坏锁一条问题）；
  - 覆盖校验 `ReadInstalledAssetOverlay`（`server/plugins/artReferences.js`）：引用对**合并后**的安装清单
    （`data/assets.json` + `MergeLocalChars(local-assets.json)`）校验；合并体与原版不同时按原版清单逐条判
    `assets.override` / `assets.add` 权限；
  - shaping 文件（plugin.json / lock / assets 文件 / 覆盖点名的文件）逐个哈希，`Visual.AttachSpineMeta` 挂上 lock 的
    Spine 元数据（骨架哈希对不上 ⇒ 一条问题）；
  - 组合 `{id, version, files, writes}`（plugin.json 用去 notices/theme 的规范 JSON 哈希，lock 用 `{spine}` 的规范哈希），
    `vs = visualHashOf({assets: sha256(data/assets.json), overlays:[组合]})`，`hash = sha256(组合)[0..16]`；
  - 服务的文件（`/p/`）带自己的哈希段与所属 Spine 模型哈希段，`bytes` / `copyBytes` 进目录（`vs` / `artBytes`）。
- **`/vs/<vs16>/overlay.json`**（`StaticSite.ServeVisualSetAsync` + `PackIndex.VisualDoc`）：一个 loaded cosmetic 插件
  自己那一集 —— `{visual:{v:2, vs, assets, overlays:[组合]}, writes:[{id, ops}]}`，`no-cache` + ETag = 正文哈希前 16 位；
  未知 vs16 ⇒ 404。房间级的多插件集（`resolve` / `hold` / `release` / onStale）仍未移植。
- **`/p/` 的扩展名缺省音频**（`shared/media.js`）：没有扩展名的路径按 `.mp3` / `.ogg` 找同名的已服务文件，
  URL 哈希段点名的那一份优先。
- 尚未移植的 cosmetic 载荷：`assets.fx`（编译效果，`readFxAssets` 的整套校验）与 `theme` 部分 —— 带它们的插件
  整条跳过并点名，不半读半列。

### 验证（`tools/smoke-plugins.mjs`，31/31 PASS）

- 合成 app 新增 `skin-board`（inline `assets: { ui: { "plugin.board": "art/board.png" } }`，权限 `assets.add`）：
  - `/plugins/index.json` 与 JS `registry.pluginIndex` **逐字段相同**（含 `vs` / `artBytes` / `files`）；
  - `/p/skin-board/<hash8>/art/board.png` 200、字节 = 磁盘、`immutable`、ETag = 哈希前 16 位、只有站点 CSP（无 frame CSP）；
  - `/vs/<vs16>/overlay.json` 与 JS `createVisualSets(...).doc(vs16)` 的正文**逐字段相同**，`no-cache`、ETag = 正文哈希
    前 16 位；未知 vs16 ⇒ 404。
- 全量回归（29 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 31/31。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `assets.fx`（编译效果的 `readFxAssets` / `pluginFxProblems` 那一整套校验）与 cosmetic 的 `theme` 部分。
- 房间级视觉集（`visualSet.resolve` 的多插件集、`hold` / `release` / `onStale`、`room.state.content.vs` 与大厅接线）。
- content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `registry` 热重扫、`checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与
  `seatSettings` 跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## registry 热重扫：索引与 `/p/` 文件跟着磁盘变（2026-11-26）

### 本批做了什么

- **`PackIndex` 变成可重扫的注册表**（`registry.js createPluginRegistry` 的 `refresh` / `signature`）：
  - `signature()`：`public/i18n`（名字 + 大小 + mtime）、`data/i18n`（只名字）、`packs/`（3 层）、
    `plugins/`（每个文件夹 5 层、整份身份 = 大小 + mtime；外加 `data/assets.json` / `local-assets.json`）。
  - `RefreshLocked(force)`：一秒内复用；签名没变复用；变了就清空重读四个目录并重算两份索引与两行日志；
    跳过的条目 / 警告经 `told` 只打一次（JS `tell` 的同一条）。
  - 所有对外口（`/packs/index.json`、`/plugins/index.json`、`/packs/<id>/<file>`、`/p/<id>/<hash8>/…`、`/vs/…`）
    先按磁盘重扫再回答；`/p/` 发现文件字节与扫描时不同 ⇒ `NoteChanged()`，下一次请求重扫（JS `sets.noteChanged`）。
  - 差异：身份没有 inode / ctime（.NET 的 `FileInfo` 只有大小 + 时间）——「改回旧大小与 mtime」的文件这条发现不了，
    与 JS 的 `statIdentity` 相比只差这一点；启动日志行在重扫后变化时不重打（JS 只打新的那一行）。
- 线程：一把 `_gate` 罩住刷新与所有读取（请求并发时不会看到半份状态）。

### 验证（`tools/smoke-plugins.mjs`，35/35 PASS）

- 合成 app 启动后：
  - 新放一个 `late-lang`（lang zz）⇒ 一秒后 `/plugins/index.json` 与 `/packs/index.json` 都与原版注册表
    `refresh(true)` 的结果**逐字段相同**；
  - 删掉 `ui-tabs` ⇒ 一秒后目录里没有它，两份索引仍与 JS 相同；
  - 改 `test-lang/ui.json`（2 → 3 条）⇒ `/packs/index.json` 的 `strings` 变成 3，整份与 JS 相同。
- 全量回归（29 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 35/35。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `assets.fx`（编译效果）与 cosmetic 的 `theme` 部分；房间级视觉集（多插件 `resolve`、`hold` / `release` / `onStale`、
  `room.state.content.vs` 与大厅接线、`welcome.content.plugins` 的未官方计数）。
- content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## 房间级视觉集：`room.setPlugins` 与 `room.state.content`（2026-11-26）

### 本批做了什么

- **`PackIndex.ResolveRoomSet(ids, vanillaCs)`**（`server/plugins/roomSets.js resolve` 的 cosmetic 分支 +
  `visualSet.resolve`）：每个 id 必须是 **loaded、带视觉、scope 含 `room` 的 cosmetic 插件** ——
  `PLUGIN_UNKNOWN`（没装）/ `PLUGIN_BLOCKED`（类或 scope 不对，文案与 JS 逐字相同）；补 `requires` 闭包、按
  priority / id 排序（`PluginOrder.ResolvePluginOrder`，冲突 / 缺依赖各自的码）；体积上限（`setBytes` / `setCopyBytes`
  ⇒ `PLUGIN_LIMIT`，文案同 JS）；`Visual.MergePluginOps` 的覆盖警告 + 不兼容的 `app` 警告（截到 `warnings` 上限）。
  产出 `content = { cs: vanilla cs, vanilla: true, vs, plugins:[{id, version, class, hash, auto?}], warnings, bytes }`。
  顺序与 JS 一致：**先**存在性 / 类 / scope，**再**「没有 `data/assets.json` 就没有 vs」。
- **集的记忆**：解析出来的集按 `vs16` 记下（组成 + 每个插件的 writes），`/vs/<vs16>/overlay.json` 优先服务它 ——
  这就是一个房间（或玩家）用过的**多插件**集文档。
- **`Lobby`**：房间多一格 `Content`（null = vanilla）；`room.setPlugins` 换成真解析（空集合回 vanilla、集合没变就什么都不做、
  变了就把房主以外的真人取消准备并广播 `room.state`）；`room.state.content` 只在非 vanilla 时出现；日志
  `[lobby] <code> plugins: id@version, …` 与 JS 同一条；`welcome.content.plugins` = 非官方插件数（> 0 才带）。
- **`tools/smoke-mods.mjs` 的旧期望修正**：`PLUGIN_UNKNOWN` 的 detail 从「this server applies no plugins」改成
  `<id> is not installed` —— 原版服务器有注册表时给的就是这一句（本端口现在也一样）。

### 验证（`tools/smoke-room-plugins.mjs`，13/13 PASS）

- 合成 app（`gates-app` 拷贝 + `data/assets.json` + `room-art`（cosmetic）+ `room-extra`（requires `room-art`）+
  `room-widget`（ui））：
  - `welcome.content = { vanilla: cs, plugins: 2 }`（非官方计数与 JS 相同）；
  - `room.setPlugins ['room-extra']` ⇒ ok，`room.state.content` 与原版 `createRoomSets(...).resolve(['room-extra'],
    {scope:'room'})` + `lobby.js resolveContent` 的形状**逐字段相同**（`room-art` 被 requires 闭包补上并带 `auto`、
    顺序与 JS 相同、`vs` / `bytes` / `warnings` / `cs` 全同）；客人被取消准备；
  - `/vs/<vs16>/overlay.json` 与 JS `createVisualSets(...).doc(vs16)` 的正文**逐字段相同**；
  - 同一集合再设一次 ⇒ ok 且不变；未知 id ⇒ `PLUGIN_UNKNOWN`「nope is not installed」；ui 插件 ⇒ `PLUGIN_BLOCKED`
    「room-widget is not a cosmetic plugin of scope room this version loads」；空集合 ⇒ 帧里不再有 `content`。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 35/35、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- 房间集的 hold / release / onStale（一个集在被房间使用时不被回收、文件变了通知房主重设）：本端口不回收集，
  热重扫后**旧 vs 仍服务旧文件**，房间不会被通知。
- `assets.fx`（编译效果）与 cosmetic 的 `theme` 部分；content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## cosmetic 的 `theme` 部分（2026-11-26）

### 本批做了什么

- **`PackIndex.ReadPluginFolder`**：清单的 `theme` 部分（一个 `.json` 文件；inline 的早已在
  `ReadPluginManifest` 里变 `parts.theme.themeVars`）—— 文件读一遍、查 8 MB / 深度 / 数值限制、
  `Theme.ReadThemeDeclaration` 的每条问题进跳过理由，通过的变量写回 `manifest.themeVars`；目录因此带
  `theme: { vars: {…} }`（`PluginIndexEntry` 既有的那一格）。组合（`vs`）里 `plugin.json` 仍按去
  `notices` / `theme` 的规范文本哈希，主题不改变视觉集。
- `ReadVisual` 不再把带 `theme` 的 cosmetic 插件整条跳过。

### 验证（`tools/smoke-plugins.mjs`，36/36 PASS）

- 合成 app 新增 `skin-theme`（`theme: 'theme.json'`，`{ vars: { "--line": "#112233" } }`，权限 `assets.add` + `theme`）：
  `/plugins/index.json` 与 JS `registry.pluginIndex` **逐字段相同**，条目带 `theme.vars["--line"] = "#112233"`、
  `vs` / `artBytes` 照旧。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 36/36、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `assets.fx`（编译效果：`readFxAssets` / `pluginFxProblems` 那一整套）；带它的插件本层仍整条跳过并点名。
- 房间集的 hold / release / onStale；content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## `welcome.content.notices`：有插件发布公告时的目录提示（2026-11-26）

### 本批做了什么

- **`PackIndex.HasNotices()`**（`visualSet.hasNotices`）：任何 loaded 条目带非空 `notices` ⇒ true。
- **`Lobby` 的 `welcome.content`**：在 `plugins`（非官方计数）之后再加 `notices: true` —— 与 JS `welcomeInfo` 的同一格，
  没有公告时这一键整条不出现（`welcome` 的字段集合一个都不多）。

### 验证

- `smoke-room-plugins` **13/13**：`room-art` 带一条公告 ⇒ `welcome.content = { vanilla, plugins: 2, notices: true }`
  与原版 `welcomeInfo` 的算法（`registry.plugins()` 的 loaded + notices）逐字段相同。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 36/36、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `assets.fx`（编译效果：`readFxAssets` / `pluginFxProblems` 那一整套）；带它的插件本层仍整条跳过并点名。
- 房间集的 hold / release / onStale（文件变了通知房主重设）；content / script / trusted（数据补丁、DSL、offers、
  信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## `assets.fx` 的 flipbooks 那一半（2026-11-26）

### 本批做了什么

- **`PackIndex.ReadFxAssets`**（`server/plugins/fxAssets.js` 的 flipbooks 分支）：`assets.fx` 先过
  `VfxPluginFormat.PluginFxProblems`（字段白名单、翻页图 id / 格子 / fps、bind 的形状与 owners）；翻页图的 PNG 逐张校验
  （签名 + `IHDR`、宽高 > 0 且 ≤ 2048、8-bit、RGB/RGBA、格子整除）；文件走 `fxPath` 白名单 + 符号链接拒绝 +
  文件数 / 字节 / JSON 上限。效果文件并入这个插件的 `files`（⇒ shaping ⇒ `vs`），并作为一条
  `{ at: ['fx', <id>], effects: { config, index, prefabs, textures, images, owners } }` 的写进 `ops`（⇒ `writes` ⇒ `/vs/` 文档）。
- 覆盖校验用的 `assets` 要去掉 `fx` 那一格（JS 的 `const { fx, ...plainAssets }`）；`fx.index`（编译效果表）
  还没移植 —— 带它的插件整条跳过并点名，不半读。

### 验证（`tools/smoke-plugins.mjs`，39/39 PASS）

- 合成 app 新增 `skin-fx`（一张 2×2 RGBA PNG、`frames 4 / cols 2` 的翻页图）：
  `/plugins/index.json` 与 JS **逐字段相同**（`vs` / `artBytes` 把效果文件与那条写算进去）；
  `/p/skin-fx/<hash8>/fx/boom.png` 200 + `immutable`；`/vs/<vs16>/overlay.json` 与 JS `visualSet.doc` **逐字段相同**
  （效果值 `config/index/prefabs/textures/images/owners` 全同）。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 39/39、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `assets.fx.index`（编译效果表：units / skills / prefabs / textures 的整套校验与 `validateFxPrefab`），
  以及带它的插件（本层整条跳过并点名）。
- 房间集的 hold / release / onStale；content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## `assets.fx.index`（编译效果表）与 `readFxManifest` 的清单层（2026-11-26）

### 本批做了什么

- **`PackIndex.ReadFxAssets` 的 index 分支**（`fxAssets.js`）：`fx/index.json` 读一遍（4 MB JSON 上限 + `boundedFxJson`）——
  `format: "fx-index"` / `version: 3`、`units` / `skills` / `prefabs` / `textures` 四张表（键数上限 + 每个键都是效果 id）、
  `projectiles` 必须为空、编译单位必须属于本插件或它声明的依赖；`textures` 逐条 `{file}` + PNG 校验（记 `{path,w,h}`）；
  `prefabs` 逐条 `{file,looping,spawn,follow}` + 交给 `VfxPluginValidate.ValidateFxPrefab`（与客户端同一份实现，
  要求 `key` 与索引一致、不得与翻页图撞 id）；`skills[].uses` 的 keys / role；`units` 的 kind / skills（必须与索引里那份
  **逐字节**相同）/ modes / attack 行 / start-deadEffect。`bind` 点到的效果必须在 `prefabs` 或 `flipbooks` 里。
- **清单层的 `fx`（`readFxManifest`）**：`plugin.json` 的 `assets.fx` 在 `ReadPluginManifest` 之前先摘掉（否则
  `fx/index.json` 会被当成素材文件拒绝），读完再放回 `parts.assets.inline`，并把 `fx.index` 与每个翻页图加进
  `parts.assets.files`（清单点名的文件仍然要求存在）。

### 验证（`tools/smoke-plugins.mjs`，40/40 PASS）

- 合成 app 新增 `skin-fx-bad`（`fx.index` 指向 `{format:'fx-index',version:3,…}`、prefab 是 `{}`）：
  跳过行的**前缀**与 JS 逐字符相同（`[plugins] plugins/skin-fx-bad/ skipped: fx: fx-prefab version 1 required`；
  JS 行尾的「— 通俗解释」段仍未移植），目录里没有它；`skin-fx`（flipbooks）照旧与 JS 逐字段相同。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 40/40、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- 一个**合法** `fx.index` 的端到端夹具（prefab 的完整形状要手工造；目前只钉了错误路径的文案与整条跳过）。
- 房间集的 hold / release / onStale；content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、带玩法插件的内容集补丁与 `seatSettings`
  跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行 —— 结构上限。

## 合法 `fx.index` 的端到端夹具（2026-11-26）

### 本批做了什么

- 没有改 C#：上一批的 index 分支只钉了错误路径，本批补一个**合法**的编译效果表夹具，把正向路径（prefabs / textures /
  units 的索引化、`validateFxPrefab` 的返回值、以及它进 `writes` 后的 `vs` 与 `/vs/` 文档）钉死。
- `tools/smoke-plugins.mjs` 新增 `skin-fx-ok`：`fx/index.json`（`fx-index` v3、`prefabs: { p1: { file: 'fx/p1.json' } }`）
  + `fx/p1.json`（`fx-prefab` v1、`root: 0`、一个只含内置 Quad 的节点与一个内置粒子材质）。整个夹具的**期望值来自原版**
  `createPluginRegistry` + `createVisualSets`，所以它同时验证了「我们造出来的 prefab 在原版眼里也合法」。

### 验证（`tools/smoke-plugins.mjs`，43/43 PASS）

- `skin-fx-ok`：`/plugins/index.json` 与 JS **逐字段相同**（`vs` / `artBytes` 把 index / prefab 文件与那条写算进去）；
  `/vs/<vs16>/overlay.json` 与 JS `visualSet.doc` **逐字段相同**（`index` / `prefabs` 原样出现在效果值里）；
  `/p/skin-fx-ok/<hash8>/fx/p1.json` 200 + `immutable`。
- `skin-fx-bad`（坏 prefab）仍按 JS 的文案整条跳过并点名。
- 全量回归（30 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、shutdown 8/8、packs 12/12、content-set 10/10、plugins 43/43、room-plugins 13/13。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- 房间集的 hold / release / onStale；content / script / trusted（数据补丁、DSL、offers、信任与脚本运行时）。
- `checkInstall`（doctor 的只读体检，`tools/doctor.mjs` 312 行）；Studio 页、`modHealth` / `plugins` 健康格、
  带玩法插件的内容集补丁与 `seatSettings` 跨内容过滤、permessage-deflate、真正 socket 级 wire 字节、
  包 JS 动态 import / 执行 —— 结构上限。

## content 类插件的数据快照（2026-11-26）

### 本批做了什么

- **`ContentData`（`server/plugins/contentData.js readContentData`）**：把 content 类插件的玩法 JSON 一次读成不可变快照
  —— 声明过的每个 JSON 都必须留在插件文件夹内（符号链接拒绝）、≤ 8 MB、`jsonProblems` 通过；`operatorTrait` 是编译器
  保留键（数据补丁不能伪造归属 / 运行期钉 / 特质代码）；`dsl` 部分要过 DSL 校验并带 `meta`、`pluginId` 与宿主一致，
  `data` 部分必须 `patch:1/ops` 或 `records:1/entries`；干员记录的 `fx` / 元数据 / `kit.spec` / `trait.dsl` 全部走
  已移植的校验器；`offers` 的传递 `options.source` 也读进来（进 `files` ⇒ 进 `hash`）；含 `kind:"plugin"` 的效果 DSL
  在快照里编译成既有的 `fx(kind,{id,skill,dur})`，但文件哈希仍是原始字节。
- **`files` / `gameplayFiles` / `hash`**：键序是读入顺序（`plugin.json` 第一个）；`gameplayFiles` 用
  `manifestTextWithoutNotices(plugin.json)` 的哈希替换清单原始哈希，`hash = sha256(JSON.stringify(gameplayFiles))`
  ——与 JS **逐字节**相同（`JsJson.Stringify` 是插入序的 `JSON.stringify`）。
- **`PluginTraits`**（`server/plugins/operatorTraits.js` 装载期那一半）：`hasOperatorTrait` /
  `operatorTraitPermissions`（记录 JSON 消耗的 `dsl` / `data.patch` 会让清单的 `PLUGIN_PERMISSION_UNUSED` 消掉）/
  `operatorTraitPatchProblems` / `validateTraitSpec`（扩展字段 + 封闭 DSL 语法；talents / meta.on / elementBurst）。
- **`PackIndex`**：`content` 类现在真的被读成 loaded 条目（目录条目与 `[plugins]` 启动行与 JS 相同）；带 `assets`
  的内容插件先走 `readVisual`（干员美术），读失败整条跳过；带 `offers` 的插件这一层仍整条跳过并点名；
  `pluginStageWarnings`（`stageWarnings.js`）接在内容读完之后，Boss 中列可部署只报作者告警。

### 验证（`tools/smoke-content.mjs`，13/13 PASS；全量回归 31 套件全过）

- 合法内容插件（data / operators / dsl / i18n 四部分 + 一个消耗 `dsl` 权限的记录）⇒ `/plugins/index.json` 与 JS
  `pluginIndex` **逐字段相同**，`[plugins]` 启动行 **逐字符相同**；`content-unused` 的 `PLUGIN_PERMISSION_UNUSED`
  在 JS 与 C# 两边都被消掉。
- 坏数据 / 保留键 / 缺 meta 的 DSL 三个插件都整条跳过，跳过行**前缀**与 JS 逐字符相同。
- 全量回归（31 套件 + 两个第二组）全过（见下一节的最终清单）；真实 17 包 `[workshop]` 116/116。

### 仍未移植

- `offers` 的引用检查（`offerData.js` 要官方数据做 `getData()`，这一层还没接）；script / trusted 类；
  `assets.fx.index` 的校验已在上一批完成，但内容插件的 `assets.fx` 端到端夹具还没有。

## 玩法插件的内容集与房间内容闸门（2026-11-26）

### 本批做了什么

- **`PluginGameplayRecords`（`gameplayRecords.js`）**：`expandGameplayRecords`（新盟约 `bond_x` / 完整物品 `item_x` /
  干员形态的 tags·tokens）、`reconcilePluginBonds`（成员以 chess 为准）、`validateGameplayData`（官方上限用完后，
  新干员的有限非步进技能标量走 ±1e9 系统上限）、`reconcilePluginTokens`（DIY 召唤物按训练状态复制别名）。
- **`PluginTraitRecords`（`operatorTraits.js` 装载期）**：`expandTraitRecords` —— 干员记录展开成 garrison +
  `chess.garrisonIds`，官方干员只许补 trait / forms / overrides，运行期摘要取自
  `public/js/battle/operatorTraits.js` 的真实字节。
- **`PluginFxRecords`（`fxRecords.js`）**：`compilePluginFxDsl` + `expandFxRecords`（fx 校验、展开后再挂回 chess / DIY）。
- **`ContentSetBuilder`（C1，`contentSet.js`）**：加载顺序闭包 + 命名空间冲突、逐插件补丁 / 记录 / 归属与写权限、
  `data.dsl` 只在普通补丁之后挂、`reconcile` + `validateGameplayData` + Boss 中列告警、舞台路径重算
  （`groundPaths` / `groundPathsWithDevices` / `deployTiles`）、译文（保留仍有效的官方叶子 + 插件覆盖 + 重建来源哈希）、
  `bounds/official.json`、`cs = contentHashOf({app,sim,data,plugins,settings,i18n,rules})`、`index.json` 与
  `contentSetFiles` 的每个字节。cs 缓存 32 个。
- **`ContentSets`（`contentSets.js`）**：`resolve`（规范化设置 + memoKey、`maxSets` 上限先于构建、`PLUGIN_BUSY`）、
  `hold` / `release`、`file` / `dataBytes` / `dataOf` / `kittedOf` / `modesOf` / `inUse` / `stats`、`onScan` 里的
  stale 检测与 `onStale` 监听（Lobby 尚未接 toast）。
- **`Lobby` / `PackIndex` / `Program`**：
  - `room.setPlugins` 走 `roomSets.resolve` 的合并面：cosmetic 视觉集 + 内容集（load order 跨两类、auto、settings、
    `PLUGIN_INCOMPATIBLE`、cosmetic-only 仍是 vanilla cs）；`sameSet` + `<id,auto,settings>` 标记判「没变」；
    换集合时 `hold`/`release`、取消他人准备、清空每页的 `content` / `consentCs`；`[lobby] … plugins: …` 的
    `(content cs8)` 后缀与 JS 相同；房间销毁释放内容集。
  - `room.state.content` 带 `cs / vanilla / plugins / warnings / bytes / dataBytes / modes / kittedExtra / rules`；
    `seats[]` / `spectators[]` 在玩法房间里带 `content: loading|ready|failed`。
  - `room.contentReady`：只记当前集合；`room.ready` 在页面核对前是 `CONTENT_NOT_READY`，开局闸门也对每名真人再判一次；
    断线把页面状态清空并推进 `contentGen`。
  - `room.setMode` 支持内容集模式（`roomMode` 与房间类型一致、难度随模式、`content.modeId`）。
  - `RoomDataFor` / `KittedFor`：玩法房间的装载 / 助战 / 自选校验与开局数据都取内容集的合并数据与自选列表。
  - `/cs/<cs16>/<rel>`：index.json 与数据 / 译文 / bounds 文件，`immutable` + ETag（`cs-<cs16>-<sha8>`），
    非法段 / 未持有的集合 404；`/healthz.content.sets` 报当前持有的集合数。

### 验证（`tools/smoke-room-content.mjs`，21/21 PASS；全量回归 31 套件全过）

- 夹具：gates-app 的代码面 + 自洽的最小数据面 + 只声明 `dsl` 的内容插件（发行包自带 data 引用 workshop 才有的敌人，
  C1 的 `validateData` 对同一安装同样拒绝，所以夹具用合法空数据面）。
- `/plugins/index.json` 里内容插件是 loaded；`welcome.content` 计入它。
- `room.setPlugins ['room-pack']` ⇒ `room.state.content` 与 JS `roomSets.resolve` + lobby 形状**逐字段相同**
  （cs / vanilla:false / plugins 的 16 位哈希 / dataBytes / modes）；`/healthz.content.sets` 1；同一集合再设一次不变。
- `/cs/<cs16>/index.json`、`data/dsl.json`、`bounds/official.json` 与 JS `contents.file` **逐字节相同**，index 永久缓存，
  未知文件 404。
- 座位帧 `content: loading`；页面没报 `room.contentReady` 之前 `room.ready` ⇒ `CONTENT_NOT_READY`；两页都报
  ⇒ 座位 ready、可以准备；内容集没有的模式 ⇒ `BAD_TARGET`；空集合 ⇒ 回到 vanilla 并释放（sets 0）。
- 全量回归（31 套件 + 两个第二组）全过：mods 118/118 与 123/123、handshake 15/15 与 20/20、pack-data 66/66、
  room-data 26/26、asset-index 14/14、fever-music 30/30、conflict 10/10、web-fullmatch 8 项 ALL PASS、gates 15/15、
  manifest 21/21、assetsgate 33/33、predispatch 11/11、variants 16/16、graph 15/15、assetpack 17/17、largeassets 18/18、
  limits 15/15、testmode 21/21、transport 10/10、traffic 21/21、voicecdn 13/13、report 14/14、csp 12/12、update 16/16、
  boot 16/16、content-set 10/10、packs 12/12、plugins 43/43、room-plugins 13/13、room-content 21/21、shutdown 8/8。
- 真实 17 包：116 条 `[workshop]` 行仍与 `loadData(...)` 逐行相同。

### 仍未移植

- `offers` 的引用检查与运行时窗口；script / trusted 类（信任、预检、沙箱 / 子进程宿主）；插件策略
  （`plugins/config.json` 的 rooms off/fixed/allow、allowIncompatible、default）。
- `onStale` 的房间 toast 管线（`m.toast` 的 msgid 本地化）；`seatSettings` 跨内容过滤（换集合后座位上旧的
  loadout / 助战 / 自选按新数据再过滤）；内容插件自带 `assets.fx` 的合法夹具；`checkInstall`（doctor）、
  Studio 页、`modHealth` / `plugins` 健康格、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行。

## 服主的插件策略（2026-11-26）

### 本批做了什么

- **`PluginPolicy`（`server/plugins/policy.js`）**：`plugins/config.json` 的 `rooms` / `default` / `allow` / `classes` /
  `limits.maxSets` / `allowIncompatible`；`SP_PLUGINS` 覆盖 `rooms`，`SP_PLUGIN_SCRIPTS` 决定 script / trusted 的缺省开关；
  坏字段保留缺省并**点名一次**（`[plugins] plugins/config.json: …`），文件存在或 `rooms ≠ host` 时打
  `[plugins] policy: rooms …`；按大小 + mtime 最多每秒重读一次。`allow` 的类判定与 `rooms: off` 一律拒绝。
- **Lobby**：`room.setPlugins` 先过策略 —— `rooms: off` / `rooms: fixed` 的原话、`is not allowed on this server
  (plugins/config.json)`；`allowIncompatible` 关闭时玩法插件仍 `PLUGIN_INCOMPATIBLE`，打开后放行并在
  `room.state.content.warnings` 里带 `{ code: 'app', params: { id, app } }`。空集合在 `rooms: fixed` + 非空 `default`
  时也被拒（原版游戏不是可选集合）。`plugins/config.json default` 在**建房**时应用（解析失败只点名一次警告，
  房间仍 vanilla），`rooms: fixed` 的房间和它一致。
- `ContentSets` 的 `maxSets` 改由策略动态提供（`limits.maxSets`，0–64）。

### 验证（`tools/smoke-policy.mjs`，27/27 PASS；全量回归 33 套件全过）

- 每个场景改写 `plugins/config.json` 后重启服务器；期望值来自原版 `createRoomSets` + `createContentSets` 用同一份
  策略对象算出的 `resolve`：`rooms:off` / `allow` 不含 / `classes.content:false` 的错误码与原话、默认不兼容的
  `PLUGIN_INCOMPATIBLE`、`allowIncompatible:true` 时与 JS 相同的放行结果、`rooms:fixed` 建房自带 default 且空集合 /
  别的集合被拒、`default`（rooms:host）建房自带这一集且房主仍可清空、坏 config 的其余字段回落缺省。
- 全量回归（33 套件 + 两个第二组）全过（含新增 `policy`）；真实 17 包 `[workshop]` 116/116。

### 仍未移植

- `offers` 的引用检查与运行时窗口；script / trusted 类与 `SP_PLUGIN_SCRIPTS` 的宿主 / 沙箱；`onStale` 的 toast；
  `seatSettings` 跨内容过滤；内容插件自带 `assets.fx` 的合法夹具；`checkInstall`（doctor）、Studio 页、
  `modHealth` / `plugins` 健康格、permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行。

## 交互窗口 offers（2026-11-26）

### 本批做了什么

- **`OfferData`（`server/plugins/offerData.js`）**：`offerReferenceProblems` 逐行移植 —— 窗口的 `apply` 与每张牌的
  `effect` 只能引用 `items` / `chess` / `bonds`；来源是官方数据（发现时用 `getData()` 那一份，含工坊合并）或本插件
  在房间内容集里声明的记录（`data.add` + 命名空间：`data` 的 `patch:1/ops add`、records `entries`、`operators` 的
  `op:1` 紧凑记录；`as:'diy'` 不声明棋子）。官方 `isDiy` 且没有 `diyFor` 的占位符一律拒绝（静态授予不能绑玩家编队）。
- **`PackIndex`（`registry.js readOffers`）**：带 `parts.offers` 的内容插件现在真的读窗口 —— 每文件
  `Offers.ReadOfferFile`、牌池 `Offers.ReadOfferCards`、重复 `id` 一条问题；问题行是 `${rel} ${path}: ${message}`
  （引用问题是 `p.message` 本身），告警同样进 `[plugins] …` 行；坏窗口整条跳过（与 JS 同一条），好窗口挂到
  `plugin.offers`（`PluginInfo.Offers`）。`Scan` 新增 `officialData` 参数（Program 传工坊合并后的 `gameData`）。
- **数据装载顺序**：`VoiceCdn.Materialize` + `Lobby.LoadData` + `PackData.Apply` 提到 `PackIndex.Scan` **之前**
  （与 `server/index.js` 先 `getData()` 再建注册表同序），`baseData` / `packData` / `gameData` / `i18nOverrides`
  仍只建一次。
- **`ContentSetBuilder`（`contentSet.js`）**：reconcile 之后、`validateGameplayData` 之前，对**合成后**的 `data`
  再查一次每个插件的窗口引用；`set.offers` = 加载顺序里每个窗口 + 声明插件的 `pluginId`（没有窗口时是 null，
  键不出现 / 不进 `cs` 的 `hashInput` —— 窗口字节已经过内容插件的 `files` 进 `cs`）。
- **Lobby**：玩法插件房间把 `set.offers` 作为 `opts["offers"]` 交给引擎（原版由对局宿主
  `match/host/entry.js` 注入；本服务器对局跑在进程内，所以由大厅注入）。`MatchSession` / `MatchOffers` 早已就绪。

### 验证（`tools/smoke-offers.mjs`，16/16 PASS；全量回归 34 套件）

- 合成 app（gates-app 代码 + 空但合法的数据面）：`[plugins]` 已加载列表与 JS `scanPlugins` 逐字相同；
  `/plugins/index.json` 与 JS `pluginIndex` 逐字段相同；四个坏例的跳过行与 JS `report().skipped` 的
  `problems.join('; ')` 逐字相同（引用不存在记录、`windowSec` 越界、两窗口重名、官方 DIY 占位符 —— 最后一个用
  单独一个 app，因为那份数据进不了内容集）；未知字段是告警行。
- 两个合法插件（官方物品窗口 + 自声明 `data.add` 物品窗口）组出的 `room.state.content` 与 JS `roomSets.resolve`
  逐字段相同，`/cs/<cs16>/index.json` 与 `contentSetFiles` 逐字节相同，`/cs/…/data/items.json` 200 —— 窗口与牌池
  字节确实在 `cs` 里。
- 说明：整局 modded 对局需要自洽的完整数据面（发行包 `data/` 引用了工坊包的敌人，原版在同一安装上也拒绝任何
  内容集），本批未起 modded 对局；`opts.offers` 的注入是这三行（大厅）+ 已有引擎消费路径。

### 仍未移植

- script / trusted 类与 `SP_PLUGIN_SCRIPTS` 的宿主 / 沙箱；`onStale` 的 toast；`seatSettings` 跨内容过滤；
  内容插件自带 `assets.fx` 的合法夹具；`checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、
  permessage-deflate、真正 socket 级 wire 字节、包 JS 动态 import / 执行。

## 插件在磁盘上变了：房主提醒（2026-11-26）

### 本批做了什么

- **视觉集持有与陈旧检测（`visualSet.js`）**：`PackIndex` 新增 `HoldVisual` / `ReleaseVisual`（vs16 计数，释放时忘掉
  `staleTold`）、`OnVisualStale(fn)`、`checkStale`（每次真正重扫后：持有集合里插件的 `visual.hash` 已不是磁盘上那一份、
  或插件没了 / 不再 loaded ⇒ 每个集合只报一次，日志 `[plugins] set <vs16> in use: …`）。`RefreshLocked` 在通知
  `registry.onScan` 之前跑它。
- **Lobby（`lobby.js pluginsChanged` / `tellPluginsChanged`）**：`room.pluginNoticeKeys`（`visual` / `content` → `cs|vs`，
  同一代只提醒一次）与 `room.pluginsChanged`（对局中先记着）。房间换了集合 / 回到原版时两者清空。被提醒时打
  `[lobby] <CODE> plugins changed on disk: <ids> — the host is asked to apply them again`，并向房主发一条
  `m.toast { kind:'warn', ...wireMessage(msg('房间插件「{names}」的文件在服务器上变了，请在插件面板中点「重新应用」',
  { names })) }`；对局中不发，`onMatchEnd`（`broadcastState` 之后）补发。`holdContent` / `releaseContent` 现在也持有 /
  释放视觉集。
- 订阅发生在构造函数：`PackIndex.OnVisualStale` 与 `ContentSets.OnStale` 都 `_pump.Post(...)` —— 扫描在别的线程的
  `PackIndex` 锁里发生，不能跨锁直接改房间。
- 工作室的 `autoApplyPlugins`（`refreshPlugins`）仍未移植：一律按「提醒房主」处理（与没有 studio 的原版服务器同一条）。

### 验证（`tools/smoke-plugin-stale.mjs`，13/13 PASS；全量回归 36 套件 / 38 次运行）

- 合成 app（空数据面 + 一个 dsl 内容插件 + 一个 cosmetic 插件）：
  - 内容集：房间持有内容集 → 改写插件文件 → `/plugins/index.json` 触发重扫 ⇒ 房主收到一条 `m.toast`（`kind: warn`、
    `msgid` 与文案同源、`params.names` = 插件 id）、`[lobby] … plugins changed on disk` 日志行、`room.state.content.cs`
    不被静默改掉；文件再变、再扫一遍不再发第二帧（同一代集合只提醒一次）。
  - 视觉集（后补）：房间切到 cosmetic 集（`cs` 是 vanilla、`vs` 非空）→ 改写素材文件 → 重扫 ⇒ `[plugins] set <vs16>
    in use: art-pack changed on disk — …` 与同一条房主 `m.toast`（`params.names = art-pack`）。
- 全量回归（36 套件 / 38 次运行）全过；`[workshop]` 116/116 逐行相同。

### 仍未移植

- 工作室的 `autoApplyPlugins` / `refreshPlugins`（Studio 页那一批）；`seatSettings` 跨内容过滤已在本批之后补上
  （下一节）；script / trusted、`checkInstall`、`modHealth`、permessage-deflate、wire 字节、包 JS 动态 import。

## 跨内容的座位设置过滤（2026-11-26）

### 本批做了什么

- **`lobby.js csOf / seatSettings`**：座位记住每份设置是**按哪一份内容**核对的（`seat.loadoutCs` / `notOwnedCs` /
  `diyCs`，会话上同名三格随 `applySessionToSeat` 一起落到座位）。开局组 `seats` 时，`cs` 与核对时不同的设置按这一房的
  `data` 再过滤一次：调配逐条重查 `checkLoadout`（不认识的棋子丢掉），潜能 / 练度逐条重查 `checkLoadoutOps`
  （插件 `char_x_` 没有潜能曲线时只留练度），干员持有重查 `checkNotOwned`，自选重查 `checkDiyPicks`（房间自己的自选池）；
  皮肤本来每次都按这一房干员表过滤（`checkSkinSelection`）。**一条不认识只是丢掉，不整份拒绝**。
- 顺带修正 `room.loadout` 的 ops 名单：原版用 `opsCharIds`（`shared/protocol.js cultivationCharIds`），移植里错用了
  皮肤那一张 `operatorCharIds` —— 插件干员的潜能 / 练度名单因此不同。
- 机器人不带设置（`seat.isBot ? null : seatSettings(...)`，与 JS 同一条）。

### 验证（全量回归 35 套件；`smoke-web-fullmatch` 8/8）

- 行为改动只在「设置核对时的 `cs` ≠ 这一房的 `cs`」时生效；原版房间（同一份 vanilla cs）逐字节不变：
  全量回归 35 套件全过（`packs` 一次是清理临时目录的 EPERM 抖动，单跑 12/12）、真实安装的整局 `smoke-web-fullmatch`
  8/8、`[workshop]` 116/116。
- 说明：跨内容的**真正差异**需要一个自洽的 modded 数据面才能起对局（发行包数据引用工坊包，原版也拒绝内容集），
  本批没有可观察的端到端断言；过滤函数本身与 `loadoutModel` / `UiDiyModel` 的既有对拍共用同一批纯函数。

### 仍未移植

- script / trusted 类与 `SP_PLUGIN_SCRIPTS` 的宿主 / 沙箱；工作室的 `autoApplyPlugins`；内容插件自带 `assets.fx` 的
  合法夹具；`checkInstall`（doctor）、Studio 页、`modHealth` / `plugins` 健康格、permessage-deflate、
  真正 socket 级 wire 字节、包 JS 动态 import / 执行。

## `/healthz.content` 的两格插件信息（2026-11-26）

### 本批做了什么

- **`routes.js healthReport` 的 `content` 格**：除了 `vanilla` / `sets`，接上 `pluginCount(lobby)` —— 服务器有非官方
  （除语言以外的类）插件时带 `plugins: n`（`registry.js` 的 `unofficial()`，即 `PackIndex.UnofficialCount()`），有已加载
  插件发布公告时带 `notices: true`（`PackIndex.HasNotices()`）。干净安装的 `/healthz` 逐字节不变。

### 验证（`smoke-room-plugins` 14/14；全量回归 35 套件）

- `smoke-room-plugins` 的合成 app（两个 cosmetic + 一个 ui，其中一个带 notices）里，
  `/healthz.content` 与 `{ vanilla, sets: 0, plugins: <JS unofficial>, notices: true }` 逐字段相同；
  全量回归 35 套件全过；`[workshop]` 116/116。

### 仍未移植

- `/healthz` 的 `modHealth`（包服务端模块贡献，随 modules 那一块）；`trusted` 格（script/trusted 类未移植）；
  其余同上一节。

## script / trusted 类：入口读取与服主信任闸门（2026-11-27）

### 本批做了什么

- **`Trusted`（`server/plugins/trusted.js`）**：`readScripts`（`entry` 的每个入口读成源码 + SHA-256；`sim` / `meta`
  过 `ScriptCheck.CheckScript`；`plugin.lock.json` 的哈希、逐文件 `{sha256, bytes}` 与 `lock/id/version` 判定，
  必须覆盖**列出的每个文件**）、`MergeScriptContent`（入口文件进内容快照的 `files` / `gameplayFiles` / `hash`，
  `manifestSource` 是原始 `plugin.json`，锁必须覆盖快照的每个字节）、`TrustDecision` / `TrustedHostAllowed` /
  `IsUnspecifiedAddress`（`SP_PLUGIN_SCRIPTS` × 监听地址 × `plugins/config.json` 的 `trusted` 哈希表）、`ReadPins`。
- **`PackIndex`**：脚本类不再整条跳过；content 分支合并为 content / script / trusted 三者共用（先读内容，
  脚本类再 `readScripts` + 合并 + `status='disabled'`，随后 offers）。跨插件裁决之后 `ApplyTrust` 定
  `loaded` / `disabled { code }` 与 `execution`（沙箱 / trusted），并打 `[plugins] scripts: id: …; …` 一行
  （拒绝文案取 `shared/plugins/errors.js` 的 `describeIssue` 原文）。`Scan` 收 `scriptHost` / `scriptMode`
  （Program 传监听地址与 `SP_PLUGIN_SCRIPTS`）；目录条目的 `script` / `disabled` 两格接上（`Manifests.PluginIndexEntry`
  本来就等着这两格）。
- **房间仍然拒绝执行**：沙箱 / 受信任运行时没有移植，`room.setPlugins` 点名 script / trusted 类时回
  `PLUGIN_BLOCKED`（detail：「this port does not execute plugin code」），绝不半跑一个脚本内容集。

### 验证（`tools/smoke-scripts.mjs`，23/23 PASS；全量回归 35 套件 / 37 次运行）

- 合成 app（有效入口 + 锁、`eval` 坏入口、无锁、trusted + 锁；`plugins/config.json trusted` 一个 pin 正确、一个故意写错）：
  - A（未设置 `SP_PLUGIN_SCRIPTS`）：全部 `disabled PLUGIN_SCRIPTS_DISABLED`；`[plugins] scripts:` 行、跳过行、
    `/plugins/index.json`（含 `script.sandboxable/execution/hash`、`disabled`）与 JS `createPluginRegistry` 逐字 / 逐字段相同；
  - B（`sandbox`）：锁有效的 script 类 `loaded`（execution sandbox）、无锁的是 `PLUGIN_TRUST_PIN`、trusted 类仍 DISABLED；
    房间选它 ⇒ `PLUGIN_BLOCKED`；
  - C（`trusted` + pin）：script-good 加载（execution trusted），pin 写错的 trusted 类 `PLUGIN_TRUST_PIN`；
  - D（`trusted` + `--host 0.0.0.0`）：两个都 `PLUGIN_TRUST_PUBLIC`（公网闸门先于 pin）。
  每个场景都比 `/healthz.content.plugins` 的非官方计数。

### 仍未移植

- 真正的执行：沙箱（SES / `Sandbox` 求值）与受信任子进程 / 宿主、`scriptPreflight` / `scriptProbe` / `scriptTestSetup`、
  运行期 API（`trustedRuntime` / `trustedApi`）；`plugins/config.json` 的 consent 闸门与 `/healthz` 的 `trusted` 格
  随执行一起；其余同上一节（studio、modHealth、permessage-deflate、wire 字节、包 JS 动态 import）。

## 内容插件自带 `assets` / `assets.fx` 的夹具（2026-11-27）

### 本批做了什么

- 清掉 `PackIndex` 两处过时的载荷注释：`readVisual` 的 `assets.fx`（`ReadFxAssets` 的 flipbook / `fx.index` v3 /
  prefab / texture / unit / skill 校验与那一条 `{ at: ['fx', id], effects }` 写）与 `theme` 折成 `themeVars` 都已移植，
  不再「整条跳过」。
- 新增 `tools/smoke-content-fx.mjs`：内容插件声明 inline `assets`（一个 `ui` 素材 + `fx: { index: 'fx/index.json' }`），
  `fx/index.json` 是合法的 fx-index v3 空表。

### 验证（`tools/smoke-content-fx.mjs`，10/10 PASS；全量回归 36 套件 / 38 次运行）

- `/plugins/index.json` 里这个内容插件的条目（`vs` / `artBytes` / `files` / `bytes`）与 JS `pluginIndex` 逐字段相同。
- `room.setPlugins` 后 `room.state.content` 与 JS `roomSets.resolve(...)` 逐字段相同（`cs` 是内容集的、`vs` 是这个
  内容插件自己的视觉集、`dataBytes` / `modes` / `kittedExtra` 同形）。
- `/vs/<vs16>/overlay.json` 与 JS `visualSet.doc` 逐字段相同：`writes` 里有那条 `{ at: ['fx', id], effects }`
  （`effects.index.format === 'fx-index'`），组成文件表里有 `fx/index.json`。

### 仍未移植

- 同上一节：真正的脚本执行面；studio、`modHealth`、permessage-deflate、wire 字节、包 JS 动态 import。

## 增量 `m.public` 的掉帧自愈（2026-11-27）

### 本批做了什么

- **`Peer.Send` 改成返回 bool**：false = 这一帧没被这条 socket 收下（已关、硬缓冲超限被 1008 断开、`b.snap` 在软上限
  上被丢、outbox 写不进）—— 与 `lobby.js broadcastRoom` 的 `sent / dropped` 同一个判据。
- **`BroadcastRoom` 返回「至少一个人没收到」**；对局的 `broadcast` 闭包在掉帧时调用 `match.MarkMembershipChanged()`
  （JS `publicDeliveryGap(msg)` 的那一条，DESIGN §8.2）：漏掉增量帧的人会在下一帧拿到整帧，不会一直落后于引擎
  以为的基线。`MatchSession` 的实现（`MatchMessaging.MarkMembershipChanged`）早已对拍就绪，只差大厅这一口。
- 没有掉帧时行为与从前逐字节相同（`Send` 的返回值其余调用点忽略）。

### 验证（全量回归 36 套件 / 38 次运行）

- 全量回归全过（含真实安装整局 `web-fullmatch`、`mods` 的 118 / grace 123 条）；`[workshop]` 116/116。
- 说明：真正触发掉帧需要在对局中把某个成员的 socket 弄成背压 / 关闭；这条路径的外部可观察面是「下一帧缺 `delta`」，
  本轮没有构造双人局 + 断线的端到端断言（`MatchMessaging` 的增量 / 整帧切换已有对拍）。

### 仍未移植

- 同上一节：真正的脚本执行面；studio、`modHealth`、permessage-deflate、socket 级真实 wire 字节、包 JS 动态 import。

## `room.setTeam` 与 INFO_CHECK 重抽的端到端覆盖（2026-11-27）

### 本批做了什么（无源码改动，只补验证）

- 新增 `tools/smoke-team-reroll.mjs`，覆盖两条早已移植、此前没有行为测试的消息：
  - `room.setTeam`（`lobby.js setTeam`）：非重构房 ⇒ `WRONG_PHASE`「only recon rooms have teams」；`teamCount: 2` 的
    重构房 ⇒ 房主 / 客人选 2 队成功（`room.state.seats[].team` 跟着变）、越界 ⇒ `BAD_TARGET`「team must be 1..2」。
  - `room.rerollSetup` / `room.cancelReroll`（`match/setupVote.js`）：真实安装的单人局停在 INFO_CHECK，
    `setupRevision` 与帧一致时重抽 ⇒ `ok` 且 `setupRevision + 1`（仍在 INFO_CHECK）；没有投票时撤销 ⇒ `WRONG_PHASE`；
    旧 revision 重抽 ⇒ `BAD_TARGET`「setup revision changed」。

### 验证（`tools/smoke-team-reroll.mjs`，15/15 PASS；全量回归 37 套件 / 39 次运行）

- 全量回归全过（含新增 `team-reroll`、`plugin-stale` 13/13、`scripts` 23/23、`content-fx` 10/10）；`[workshop]` 116/116。
- 说明：多人房的重抽「等所有真人同意」分支不在本测（单人房当场生效）；投票路径的纯逻辑已有 `MatchSetupVote` 对拍。

### 仍未移植

- 同上一节：真正的脚本执行面；studio、`modHealth`、permessage-deflate、socket 级真实 wire 字节、包 JS 动态 import。

## 包通道 `pack.msg`：补上 `ok` 回执（2026-11-27）

### 本批做了什么

- 新测试 `tools/smoke-pack-msg.mjs` 覆盖 `pack.msg` 的两半（房间通道 / `scope: 'lobby'` 的大厅通道）时抓到一处真实的漏移植：
  **转发之后没有回 `ok`**（`lobby.js packMsg` 两条路径都以 `return OK` 结束），客户端的请求会一直悬着。已修：
  - 大厅通道广播完 → `ReplyOk`；房间通道转发给座位 / 观战者之后 → `ReplyOk`。
  - 同时对齐两条小口径：`data` 用「消息里有没有这个键」判断（显式 `null` 也照样带，JS 的
    `...(msg.data === undefined ? {} : { data: msg.data })` 写法）；「未声明通道」的原话里 pack / channel 各截 32 字。
- 包服务端模块的 `handlePackMsg` 钩子（`server.modules[].channels`）仍未移植：没有模块时 JS 也不会调它，
  所以这里省略与 JS 行为一致。

### 验证（`tools/smoke-pack-msg.mjs`，12/12 PASS；全量回归 38 套件 / 40 次运行）

- 合成 app（gates-app 代码 + 空数据面 + 一个 `client.panels` 声明房间通道 `note` 与大厅通道 `lobby-note` 的包）：
  - 房间通道：发送者与同房成员都收到 `{ t:'pack.msg', pack, channel, from, data }`，不在房间的人收不到；
  - 未声明通道 ⇒ `BAD_MSG`「pack "…" does not declare the channel "…"」；不在房间发房间通道 ⇒ `NOT_IN_ROOM`；
  - 大厅通道：大厅里的会话都收到（发送者也算），正在房间里的会话收不到；
  - 过大的 `data` ⇒ `BAD_MSG`「pack.msg data is too large」；每条成功请求都收到 `ok`。

### 仍未移植

- 包服务端模块（`server.modules`）与 `handlePackMsg` 钩子、`modHealth`、动态 import —— 与 Studio / 脚本执行同一类结构缺口；
  其余同上一节。

## `SP_ACCOUNTS`：账号库与 `hello` 认证（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/AccountStore.cs`（逐行移植 `server/accounts.js`）：
  - 账号名 → **稳定 playerId** 的持久映射；`accountKey` = NFC 归一 + 小写（`Alice` / `alice` 同一个账号）；
  - 口令：16 字节随机盐 + scrypt（`N=2^15, r=8, p=1`，32 字节键，复用 `Scrypt.cs`），比较走定长常量时间；
  - 落盘：同目录临时文件（`CreateNew` 独占）+ rename 覆盖，文件里只有 `salt` / `hash` 的小写十六进制；
  - 装载坏库 **fail closed**（`invalid account database` / `invalid account database entry`）；
  - 开关：`SP_ACCOUNTS` ∈ `1|true|yes`（大小写不敏感），其余（含未设置）都是关。
- `Lobby.Hello` 按 `net.js onHelloMsg` 补上账号段：`AUTH_REQUIRED`（没有 `auth`）/ `WEAK_PASSWORD`（口令 < 8 或带控制字符）/
  `BAD_CREDENTIALS`（登录失败；已认证连接换名字也走这条）/ `NAME_TAKEN` / `RATE`（同一连接并发派生 + 按网络键 0.1/s、
  突发 8，桶空闲一个重连窗口回收）；会话先按账号 playerId 找回来（`resumed: true`、同一 token、顶掉旧连接 4001），
  `session.name` 永远是账号名。
- 顺手把 `hello` 的 `repeat` 语义对齐原版：**同一条活连接重复 hello ⇒ `resumed: false`**（`conn.session` 已存在时进
  `repeat`，只有「本来没有会话」才置 true）。2026-11-27 用原版服务器实测第二次 welcome：`token` 不变、`resumed: false`
  —— `smoke-mods` 里那条旧断言（`resumed === true`）是编码了 C# 的偏差，已按原版改正。
- `Peer` 新增 `Session`（`conn.session`）与 `Authenticating`（`conn.authenticating`）；`Detach` / 顶号时清 `Session`。
- `MatchRecords` 补 `LatestByAccount` + `OwnAccountSummary`（只回本人一行：无 `id`、`purchases: null`、`nameHidden: false`）。
- `Program`：`SP_ACCOUNTS` 开时构造账号库并打 `[accounts] enabled (SP_ACCOUNTS): N account(s) in …; match records in …`；
  `/api/records/account/<NAME>` 改为真路由（未开账号仍 `404 NOT_ENABLED`；名字 > 64 码点与「没打过」同答复）。

### 验证（`tools/smoke-accounts.mjs`，28/28 PASS）

- 未认证 ⇒ `AUTH_REQUIRED`；弱口令（< 8 / 控制字符）⇒ `WEAK_PASSWORD`；注册 ⇒ `p_<20 hex>`、`accounts.json` 只有
  salt(32)/hash(64) 十六进制、无明文；
- 登录 `alice` 进 `Alice`（同一套键）、错口令 `BAD_CREDENTIALS`、成功 ⇒ 同 playerId + `resumed: true` + 旧连接 4001；
  重名注册 `NAME_TAKEN`；重复 hello 不要口令（`resumed: false`、token 不变）、换名字 `BAD_CREDENTIALS`；
- 种一条 `match-records.jsonl` 后重启（同一 state）：登录仍同 playerId，`/api/records/account/ALICE` ⇒ 200 且只有本人一行；
  `Nobody` / 65 字符 ⇒ `404 RECORD_NOT_FOUND`；没开 `SP_ACCOUNTS` 的实例 ⇒ 握手不变、账号路 `404 NOT_ENABLED`；
- 认证限流：同一网络键前 8 次 `BAD_CREDENTIALS`、第 9 次 `RATE`。

### 仍未移植

- 包服务端模块（`server.modules` / `handlePackMsg` / `modHealth` / 动态 import）、真正的脚本执行面、Studio、
  permessage-deflate、socket 级真实 wire 字节。

## `pack.json.routes`：包声明的只读 HTTP 路由（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/WorkshopRoutes.cs`（逐行移植 `server/http/workshop.js workshopRoutesFor` 与
  `server/http/routeMount.js coreRouteShadow`）：`pack.json.routes` 的**服务面** —— 声明路径 → 包内 `.json`。
  - 只答**逐字命中**的声明路径（`..` 拼不出一个已声明的键）；文件必须在包内、以 `.json` 结尾；
  - 包 id 小的赢（`WorkshopSet.LoadedPacks` 已按 id 排序），输家 `[workshop] route … already declared by pack "…"`；
  - **核心先吃**（DESIGN §28.35）：逐字常量端点（`/healthz`、`/data.js`、`/mods/catalog.json`）或核心挂载里真的存在
    那个文件（`data/` `shared/` `sim/` `public/`，按文件探）⇒ 声明不生效、**不拒包**、点名；只落在引擎命名空间而核心
    没有那个文件（例如 `/data/<自己的名字>.json`）⇒ 照常服务（`reserved`，不点名）；
  - 声明了但文件缺失 ⇒ 留在表里，服务时 404（不回落核心同名文件）；
  - `Cache-Control` 按声明：缺省 `no-cache` / `no-store` / `public, max-age=86400`；HEAD 无体。
- `Program` 在素材清单视图 / 按房间数据 / 合并 `/data` / `/i18n` **之前**接上这条表（与 `static.js` 的相对次序一致）。

### 验证（`tools/smoke-workshop-routes.mjs`，19/19 PASS；并用原版 JS 服务器对拍）

- 合成 app 三个包：`a-pack`（正常 / 缺失 / `/data/pack-a.json` / 两条核心先吃）、`b-pack`（抢路径 + 三种 cache）、
  `bad-pack`（`..` 的 file ⇒ `ROUTE_BAD_FILE` 整包不装载）。
- **原版对拍**：把同一个 app 直接喂给原版 `node server/index.js`（补 `node_modules` / `tools` junction），逐条比：
  `/pack-a/info.json` 200 + `no-cache` + 同字节；`/pack-a/private.json` 404；`/data/pack-a.json` 200；
  `/healthz` 与 `/data/chess.json` 都仍是核心（不是包里那份）；`/b/*` 三种 cache 逐字相同；未声明路径 404；
  `[workshop] route …` 五行日志除盘符大小写外**逐字节相同**。
- 全量回归见下节。

### 仍未移植

- 包服务端模块（`server.modules` / `handlePackMsg` / `modHealth` / 动态 import）、真正的脚本执行面（kit / meta / battle /
  room 模块）、Studio、permessage-deflate、socket 级真实 wire 字节。

### 本批之后的已知差异（如实记录）

- **战绩库恒开**：`MatchRecords` 在本端口无条件构造，而 JS 只有 `SP_ACCOUNTS` 开时才建它。所以 plain 安装上
  `records.mine` / `/api/records/<CODE>` 也会回答（JS 会给 `record: null` / `404 NOT_ENABLED`）。保留是有意的：
  共享的真机套件（`web-fullmatch` 等 8 个）跑在同一台不起账号的服务器上，并把「完整一局 → 战绩」当作验收项。
- `hello.auth` / `SP_ACCOUNTS` 的引擎账号层已按本批移植；包自带的账号 lane（`server-ext/accounts`）与本层无关。

## 座位上限的口径：`SP_MAX_SEATS` / `SP_RECON_PUBLIC`（2026-11-27）

### 本批做了什么

- `Room.MaxSeatCap` 从常量 20 改成 `shared/constants.js maxSeatsFrom(process.env)` 的移植：缺省 20，`SP_MAX_SEATS`
  可抬；缺省 / 空白 / 非数字 / 0 与负数 ⇒ 20，小数向下取整；座位数组、`welcome.maxSeats`、`room.create` 的上界、
  `room.setSeatCap` 的上界全部跟着走（上限 100000 是本端口的内存守卫，JS 的稀疏数组能装更大）。
- `SP_RECON_PUBLIC` 按 `reconPublicFrom` 读：`1` / `true` / `yes` / `on`（trim + 小写）；原来只认字面 `"1"`。
- `room.create` 的座位解析换成 `clampSeats` 的同一条读法：缺省 / 非整数 / 字符串 ⇒ 服务器上限；低于 `MIN_SEATS`（2）
  ⇒ 2（原来按 1 收、并把小数截断）；solo 仍忽略 `seatCap`。
- `room.create.teamCount` 按 JS 的 `Number.isInteger` + `RECON.MIN_TEAMS..MAX_TEAMS` 读：界内整数原样，否则 1
  （原来用 `Math.Clamp`，99 → 5、2.5 → 2）。
- **去掉建房时「队数 × 4 砍座位上限」那一刀**：JS 建 recon 房时不砍，容量在加入 / 加 AI 时才判
  （`reconTeamCapacity`）。所以 recon 房现在也是服务器上限的座位数，`room.state.seatCap` 与 JS 同一条。

### 验证（`tools/smoke-seatcap.mjs`，34/34 PASS；并用原版服务器对拍容量）

- 默认 20 座：`seatCap` 7 / 1（→2）/ 2.5、`"8"`、999（→20）、solo 忽略、`setSeatCap` 的 `[2, 20]` 边界；
  `SP_MAX_SEATS=4`：缺省房 4 座（帧里**不带** `seatCap`）、`setSeatCap` 上界 4；`7.9` → 7；`abc` → 20；
  `SP_RECON_PUBLIC=TRUE` → `welcome.reconAllowed`，`0` → 不带。
- 原版对拍：recon（2 队）房主 + 7 个 AI 全 ok、第 8 个 ⇒ `ROOM_FULL`「all teams are full」（与 C# 逐条相同）。
- 受影响的既有套件（`team-reroll` 15/15、`limits` 15/15）单跑通过；全量回归 **41 套件 / 43 次运行全过**（含新增
  `seatcap` 34/34、`workshop-routes` 19/19、`accounts` 29/29），`[workshop]` 116/116。

### 仍未移植

- 包服务端模块（`server.modules` / `handlePackMsg` / `modHealth` / 动态 import）、真正的脚本执行面（kit / meta /
  battle / room 模块）、Studio、permessage-deflate、socket 级真实 wire 字节。

## 运维开关的口径：`SP_WORKSHOP` / `SP_ASSET_INDEX` / `TRUST_PROXY` / `SP_BOT_EMOTES`（2026-11-27）

### 本批做了什么

- `SP_WORKSHOP`（`server/index.js envWorkshop`）：**工坊根可换**。新增 `WorkshopSet.DirFor(appDir)`（`SP_WORKSHOP`
  优先、否则 `<app>/workshop`），`WorkshopSet` / `PackData`（两处）/ `PackPanels` / `Notices` / `MusicLibrary` 六处
  硬编码全部改走它 —— 装载集合、`welcome.mods`、`/mods/catalog.json`、包声明路由、包音乐都从被覆盖的那一棵读。
- `SP_ASSET_INDEX`（`http/config.js assetIndexOptionsFrom`）：`0` / `off` / `false` / `no`（trim + 小写）关掉内容哈希
  通道 —— 不建 `AssetIndex` / `AssetViews`，`/healthz?traffic=1` 的 `assetHashes` 是 **null**（与 JS 同），
  `/data/*` 的哈希视图整段跳过（落回静态文件 / 合并体）。
- `TRUST_PROXY`（JS 的名字；`parseTrustProxy`）：值集合改成 JS 那两组（1/true/yes/on/always 与 0/false/no/off/never，
  其余 auto）；本端口早先只认 `SP_TRUST_PROXY`，现在两个都读（`TRUST_PROXY` 优先，旧名保留为别名）。
- `SP_BOT_EMOTES`（`match/botEmotes.js`）：启动时 `MatchBotEmotes.BOT_EMOTES_ON = env !== '0'`。

### 验证（`tools/smoke-switches.mjs`，20/20 PASS；并用原版服务器对拍全部三组）

- `SP_WORKSHOP` 指向外部根：`/sw/info.json`（包声明路由）200、`/mods/catalog.json` 与 `welcome.mods.packs` 都有
  `sw-pack`；不设时三条都是「没有」。
- `SP_ASSET_INDEX=0` / `off` ⇒ `assetHashes: null`；`=1` ⇒ 对象（含 `views`）。原版实测 `=0` 同样是 `null`。
- `TRUST_PROXY=0` / `no` + `X-Forwarded-For: 8.8.8.8` ⇒ 回环会话仍 `devAllowed: true`；`=1` ⇒ 没有 `devAllowed`
  （原版实测 `auto` 无、`TRUST_PROXY=0` 有，逐条一致）。
- `SP_BOT_EMOTES` 只有一行环境读法（与 JS 逐字），其**效果**由既有 `MatchBotEmotes` 对拍套件里的
  `BOT_EMOTES_ON` 闸门覆盖（本批没有单独跑一场带 AI 表情的对局）。
- 全量回归 **42 套件 / 44 次运行全过**（含 `switches` 20/20、`seatcap` 34/34、`web-fullmatch` 8/8），`[workshop]` 116/116。

### 仍未移植

- 包服务端模块（`server.modules` / `handlePackMsg` / `modHealth` / 动态 import）、真正的脚本执行面（kit / meta /
  battle / room 模块）、Studio、permessage-deflate、socket 级真实 wire 字节。

### 本批抓到的竞态：`m.result` 之后 `records.mine` 偶尔查不到（已修）

- 现象：全量回归里 `web-fullmatch` 偶发 `records.mine → null`（同一次运行的 `/api/records/<CODE>` 却是 200）。
- 根因：原版是单线程 —— `Match.js` 先发 `m.result`、紧接着 `onEnd` 里落战绩，客户端**不可能**在两次之间插进来；
  本端口对局跑在调度线程、消息在泵线程，客户端收到结果后立刻发 `records.mine` 时，落盘可能还没发生。
- 修法：把落盘提前到**第一份 `m.result` 发出之前**（`Lobby.StartMatch` 的 `send` 闭包里 `TrySaveResult`，每局一次闸
  `room.ResultSaved`）；`OnMatchEnd` 只在「一个接收者都没有」时兜底。可观察顺序与 JS 一致。
- 验证：`web-fullmatch` 连跑两次 8/8；随后全量回归见下。

## 静态面的两条按路径规矩：模拟 Worker 的 CSP / 工作台不是静态文件（2026-11-27）

### 本批做了什么

- `Csp.SimWorker` 之前**只定义没接上**：`/js/battle/simWorker.js` 拿到的是站点 CSP（没有 `'unsafe-eval'`），SES 在
  模拟 Worker 里评估受限代码会被浏览器拒掉 —— 客户端战斗模拟会整块失效。现已按 `static.js` 的判据接上：
  解析后的文件等于 `<public>/js/battle/simWorker.js`（大小写 / 别名都认）⇒ 200 / 206 / 304 一律用
  `default-src 'none'; script-src 'self' 'unsafe-eval'; connect-src 'none'`。
- `public/studio/**` **永远不是静态文件**（`static.js` 的 studioRealPath 那条）：本端口没有 studio 处理器，所以
  `/studio`、`/studio/`、`/STUDIO/…`、Windows 会折掉的 `/studio./…` 一律 404 —— 之前它们被当普通静态资源发出去，
  比原版**更宽**（原版只给本机 / 局域网并按键鉴权）。
  已知差异：原版对**本机**客户端会回答工作台页面（尚未移植）；本端口对所有客户端 404，属于 Studio 缺口的一部分。

### 验证（`tools/smoke-static-headers.mjs`，13/13 PASS；并用原版服务器实测）

- 原版实测（`TRUST_PROXY=1` + `X-Forwarded-For: 8.8.8.8`，即「非本地」）：`/js/battle/simWorker.js` 的 CSP 逐字是
  `default-src 'none'; script-src 'self' 'unsafe-eval'; connect-src 'none'`；`/data.js` 仍是站点策略；
  `/studio/index.html`、`/studio/`、`/STUDIO/index.html`、`/studio./index.html` 全是 404 —— 本端口逐条相同。
- 套件另钉：304 / HEAD 也带 Worker 策略；`/sim/nodedata.js` 与 `/sim/*.json` 仍 404（既有闸不回归）。
- 全量回归 **43 套件 / 45 次运行全过**（含 `static-headers` 13/13、`switches` 20/20、`web-fullmatch` 8/8），`[workshop]` 116/116。

## 装载期的源码静态扫描：`server.modules` / `server.battle` / `server.room` / `server.meta`（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/PackSourceScans.cs`：逐行移植四处**在 `import()` 之前**跑的源码判定 ——
  `modModules.js serverModuleSourceIssues`（`MODULES_BAD_SOURCE`）、`battlePack.js battleSourceIssues`
  （`BATTLE_BAD_SOURCE` / `BATTLE_BAD_IMPORT`）、`roomPack.js roomSourceIssues`（`ROOM_BAD_SOURCE` /
  `ROOM_BAD_IMPORT`）、`match/metaPack.js metaSourceIssues`（`META_BAD_SOURCE` / `META_BAD_IMPORT`）。
  名单与扫描器复用已移植的共享表（`KitAuthoring.SERVER_CODE_FORBIDDEN_GLOBALS` / `KIT_FORBIDDEN_GLOBALS` /
  `StripComments` / `MentionsIdentifier`），import 白名单复用 `KitImports`（battle 关掉包相对、room 放行、
  meta 用「声明路径深度」那道爬升判据）。**文案逐字取自原版英文**（与该文件里既有的 `MODULES_BAD_ENTRY` 等一致）。
- 接进 `PackGates.Check`：顺序改成 `server/index.js` 的装载顺序 meta → server.modules → battle → room
  （同一个裁剪点，先到先报）。此前这里**只查文件在不在**，源码里带 `process` / `globalThis` / 时钟 / 随机的模块
  会一路装载成功 —— 这是「声明了却永远不该生效」的一类漏判。

### 验证（`tools/smoke-pack-source-scan.mjs`，24/24 PASS；期望值直接来自原版）

- 套件 `import()` 原工程那四个判定函数，把同一份源码喂进去拿到 `{code, reason}`，再要求 C# 的装载日志
  `[workshop] <dir>: <code>: <reason>` 与它**一字不差**：`bad-modules`（`process`）、`bad-battle-src`（`Math.random`）、
  `bad-battle-import`（`./lib/helper.js`）、`bad-room-src`（`fetch`）、`bad-meta-src`（`Date.now`）、
  `bad-meta-import`（`../../engine.js`，深度只有 1）。
- 钉住两处不对称：同一条 `Date.now()` 在 `server.modules` 里**合法**（`ok-modules` 照常装载），在 `server.meta` /
  `server.battle` 里是 `*_BAD_SOURCE`；`server.meta` 的 `./helper.js` 与同深度相对 import 合法（`ok-meta` 照常装载）。
- 六个被拒的包**整包不在**装载集合里（`/mods/catalog.json` 与 `welcome.mods.packs` 只有 `ok-modules`、`ok-meta`）。
- 全量回归 **44 套件 / 46 次运行全过**（含新套件 `pack-source-scan` 24/24），`[workshop]` 116/116 逐行相同。

## 装载成功但**不执行**的服务端载荷：点名（2026-11-27）

### 本批做了什么

- 本端口**不执行包代码**（`server.battle` / `server.meta` / `server.room` / `server.modules` 的模块不会跑），
  但在此之前是**静默的**：包照常装载、`/mods/catalog.json` 里有它、房间也能用它 —— 作者会以为模块生效了。
  现在 `WorkshopSet` 在装载一个声明了这些载荷的包时点名一行（前缀是 `[port]` 而不是 `[workshop]`：后者是装载器自己的行，`check-workshop.mjs` 拿它与 JS 逐行比对，本端口自己的提示不该混进去）：
  `[port] <id>: server.battle / server.meta declared but this port does not execute pack code — the module is
  not applied (the engine's own lanes stay served)`。
- 为什么不是拒包：原版这些包是能用的（`server.battle` 改战果、`server.meta` 改对局逻辑）。拒绝会让真实安装里的
  9 个包整包消失（ave-mujica / columbia / dev-ext / dimo-enemies / dossoles / enemy-ext / mode-recon /
  rimbilliton / side-story），比「忽略模块」更坏。**一致性的关键**：浏览器侧也拿不到这些模块的 URL，所以服务端与
  客户端都用**同一份不含该模块的行为**，不会出现「一端算出了另一端不认」的掉帧/拒成绩。
- `server-ext`（真实安装里唯一声明 `server.modules` 的包）是同一个道理：它的 JS 不跑，但引擎**用自己的实现**
  提供了那条 lane（`/mod-ws/server-ext/accounts`，`AccountsLane.cs`）与 `tickets.verify`。日志里那句
  「the engine's own lanes stay served」说的就是这件事。

### 验证

- `tools/smoke-pack-source-scan.mjs` 扩到 **28/28**：新增 `ok-battle`（源码干净的 `server.battle`）与三条点名断言
  （battle / meta / modules 各一行），并钉住「被拒的六个包不在任何集合里、合法的三个都在」。
- 真实安装（`Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64/app`）实测：17 个包全部装载，9 行点名的包清单与
  `pack.json` 的 `server` 声明逐条吻合（含 `server-ext: server.modules`）。

## HTTP 错误面契约：双语错误页 / 405 的 `Allow` / 414 / 400 / 403（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/HttpErrors.cs`：**逐字节**移植 `server/http/common.js` 的 `errorPage` + `sendError` ——
  模板（含换行位置）、`escapeHtml` 的五个实体（`&amp; &lt; &gt; &quot; &#39;`）、`Content-Type: text/html; charset=utf-8`、
  `Content-Length`（UTF-8 字节数）、`Cache-Control: no-store`、HEAD 只发头。404 / 403 / 405 / 414 / 400 全部改走它
  （此前 404 / 403 是 `text/plain` 的「页面不存在 · Not found」，无 `Cache-Control` / `Content-Length`）。
- 404 的 detail 回显规则按 `static.js` 逐条对齐：`/p/`、`/packs/`、`/vs/`、工作台路径、普通静态缺失回显路径
  （`decoded.length <= 200` 才回显），`/sim/`、`/media/` 不回显；403 永不带 detail。
- `Program.cs`：在 WebSocket 分支**之前**加 `routes.js handleRequest` 的两道门 —— 原始 request-target 长度 > 4096 ⇒ 414；
  绝对形式地址 `Uri.TryCreate` 失败 ⇒ 400。405 改成 `Allow: GET, HEAD` + 错误页（此前是空体 405）。
- 非升级的 `GET /ws` 不再回 400 空体：原版只有 `upgrade` 事件认 `/ws`，普通 HTTP 请求落回静态面 ⇒ 404 页。
- `StaticSite.ServeAsync` 按**原始** request-target 重做 `static.js` 的解码门：解码失败（`%zz`）/ 不以 `/` 开头 /
  含 NUL 或反斜杠 ⇒ 400；段是 `.` / `..` ⇒ 403。Kestrel 会先归一化路径（`%2e%2e` 到 `Request.Path` 时已经折掉），
  所以必须从 `IHttpRequestFeature.RawTarget` 再解一次才看得见。
- `/healthz` 的 HEAD 现在带 `Content-Length`（`common.js sendJson` 的契约：HEAD 也写长度、只是不发体）。
- 工坊声明路由（`pack.json.routes`）的文件缺失从 `text/plain` 404 改成同一张错误页（带路径回显）。
- 错误页**不被压缩**：`files.js` 的 br / gzip 只发生在静态文件那条路上，`sendError` 是 `writeHead` 直出。
  `PortCompressionProvider` 用请求级开关（`HttpErrors.NoCompressItem`）逐条放行，注册用 `Services.Replace`。

### 验证（`tools/smoke-http-errors.mjs`，143/143 PASS）

- 期望值不是手写常量：套件**进程内**用原版的 `createRequestHandler` + `createStaticHandler`（同一个 app 目录）起一台
  `node:http` 服务器（端口 = 主端口 + 1），把**同一条裸请求**（可发超长 / 绝对形式 request-target）同时打给原版与 C#，
  逐项比较状态、`Content-Type`、`Cache-Control`、`Content-Length`、`Allow`、`Content-Encoding` 与**体字节**。
- 覆盖：404 回显 / 200 与 201 字符边界 / 工作台 / 媒体 / `/p/` / `/packs/` / `/vs/` / `/sim/`、非升级 `/ws`、
  穿越段 403、非法 `%zz` 400、绝对形式地址按路径服务、HEAD 404（无体、`Content-Length` = 页长）、
  POST `/healthz` 与 POST / DELETE 任意路径 ⇒ 405 + `Allow`、地址 4096 字符（404）vs 4097 字符（414）、
  HEAD `/healthz`（无体、CL = GET 体长、`application/json` + `no-store`）、错误页无 `Content-Encoding`、
  `nosniff` / `Referrer-Policy` 仍在。
- 全量回归 **45 套件 / 47 次运行全过**（含新套件 `http-errors` 143/143、`fever-music` 30/30、`web-fullmatch` 8/8），
  `[workshop]` 116/116 逐行相同。

### 仍未移植

- Studio（页面 + API，含 `SP_STUDIO` 闸）、permessage-deflate（`SP_WS_COMPRESSION`，Kestrel 不支持该扩展）、
  socket 级真实 wire 字节、包模块执行面。

## 插件工坊的第一刀：路径判定 / 闸门 / 页面与入口（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/Studio.cs`：
  - `StudioPaths`：`server/studio/paths.js` 的逐字移植 —— `STUDIO_URL` / `STUDIO_API` 与 `isStudioPath`
    （decodeURIComponent → `\`→`/` → 折叠 `//` → NFKC → upper→lower → `/studio` 或 `/studio/…`）。
    `RawPath` / `RawQuery` 取 `IHttpRequestFeature.RawTarget`（绝对形式地址取 path+query），因为闸门与逐字拼写
    判的是**原始**路径，不是 Kestrel 归一化后的 `Request.Path`。
  - `StudioGate`：`server/studio/gate.js` 的逐字移植 —— `studioMode`（`SP_STUDIO` 是 0/off/false/no ⇒ off，
    local/loopback ⇒ local，否则 lan）、`extraHosts`（`SP_STUDIO_HOSTS`）、`isLoopback`、`hostName`、
    `isLocalHost`（IP 字面量 / localhost / 无点机器名 / .local/.lan/.home.arpa/.internal / 额外名单）、
    `forwardedAddresses`（八个头 —— 含 `Forwarded` 的 `for=` —— 的每一跳；读不出来算空串）与 `studioAllowed`
    的拒绝理由。
  - `Studio`：`index.js handle` 的入口语义 —— 闸门 → 逐字拼写 → `X-Frame-Options: DENY` + CSP
    `frame-ancestors 'none'` → `/studio` 的 301（带原查询串、`no-cache`、空体）→ API / 页面；`servePage` 的类型
    白名单（.html/.js/.css/.png/.svg/.json）、不许点段、`no-cache`，复用既有的 `StaticSite.SendFileAsync`
    （ETag / Range / 304 / HEAD 与静态文件同一条路）。
- `Program.cs`：`app.Run` 的**最前面**接上 studio 分支（JS 里它在 lane 表与 405 之前），所以 POST 之类也会进工坊
  （页面路径 ⇒ 404 页，与原版一致）。
- `StaticSite.SendFileAsync` 提为 `internal`，供工坊复用。
- `smoke-static-headers` 更新：工坊路径的 404 断言改成「非本地客户端」（`X-Forwarded-For: 8.8.8.8`）——
  本机现在拿 200 页面，与原版一致。

### 已知缺口（本批不做，下一批继续）

- 37 条 API 路由（`STUDIO_ROUTES`）现在一律 404 页；`X-SP-Studio` / key（`key.js`）、`activate()`、
  `plugins/` 热重载、启动横幅的 `Studio:` 行都还没进来。

### 验证（`tools/smoke-studio.mjs`，52/52 PASS）

- 期望值直接来自原版：进程内 `import()` `gate.js` 的 `studioAllowed` / `studioMode` / `extraHosts` 与
  `paths.js` 的 `isStudioPath`，用同一个假请求（对端 127.0.0.1 + 同一组**小写**头）算出该不该放行，
  再要求 C# 的状态与它一致。
- 覆盖：四台服务器（默认 lan / `SP_STUDIO=local` / `off` / `SP_STUDIO_HOSTS`）× 页面文件**逐字节**
  （index.html / studio.css / js/api.js / console.html）+ Content-Type / `no-cache` / XFO / CSP、HEAD（无体、
  CL = 页面长度）、`/studio` 与 `/studio?…` 的 301、页面缺失 / 类型不在白名单 / `..` 点段 / API 未移植的 404 页、
  九个 Host 名字、八个转发头（含 `Forwarded: for=unknown`）、七个拼写（另一个大小写 / 双斜杠 / `%73` / `studio.`）。
- 全量回归 **46 套件 / 48 次运行全过**（含 `studio` 52/52、`http-errors` 143/143、`static-headers` 13/13、
  `fever-music` 30/30、`web-fullmatch` 8/8），`[workshop]` 116/116 逐行相同。

## 插件工坊的第二刀：钥匙与启动横幅（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioKey.cs`：`server/studio/key.js` 的逐字移植 —— 文件 `plugins/.studio-key`、
  形状 `^[A-Za-z0-9_-]{22,64}$`、`loadStudioKey`（lstat 是**普通文件**且 < 256 字节才读回；否则 128 位随机 →
  base64url（22 字符）；先写同目录临时文件再 rename 覆盖；写不进去 ⇒ warn 一行并「每次启动换一把」）、
  `sameKey`（长度相同 + 常数时间比较）。
- `Studio`：钥匙**延迟**读 / 造（`SP_STUDIO=off` 没有钥匙，也就不会写文件）、`Keyed(ctx)`（`X-SP-Studio`）、
  `PageUrl(base)`（`<base>/studio/#key=<key>`）；带钥匙的工坊请求置 `Active`（JS 的 `activate()` —— watcher /
  autoApply 还没移植，这里只留状态）。
- `Boot.PrintBanner(host, port, studio)`：横幅加 Studio 一行（位置在 LAN 之后、Internet 之前；文案与
  `boot.js printBanner` 逐字相同），`SP_STUDIO=off` 时没有这一行。
- `smoke-boot`：顺序断言改成 标题 → Local → Studio → Internet，并钉住 Studio 行的 URL / 钥匙 / 尾巴；加了
  「等横幅最后一行（Internet）出现再读」的等待（healthz 可能先于横幅应答）。

### 验证

- `tools/smoke-studio.mjs` 扩到 **57/57**：临时 app（`public` / `server` / `shared` 是指向真实安装的 junction，
  `plugins/` 是自己的）⇒ 横幅的 Studio 行 = Local 地址 + `/studio/#key=<钥匙>`、钥匙文件逐字是「钥匙 + 换行」、
  **重启后同一把钥匙**、`SP_STUDIO=off` 既没有 Studio 行也不创建钥匙文件。
- `smoke-boot` **18/18**（新增 2 条：Studio 行与钥匙文件一致、尾巴逐字）。
- 全量回归 **46 套件 / 48 次运行全过**（`studio` 57/57、`boot` 18/18、`http-errors` 143/143），
  `[workshop]` 116/116 逐行相同。

### 仍未移植

- 工坊的 37 条 API 路由（`STUDIO_ROUTES`，含 `GET /studio/api/info`）；`activate()` 的 `plugins/` 热重载与
  房间 `autoApplyPlugins`；`/x/` trustedRuntime。

## 插件工坊的第三刀：`GET /studio/api/info`（2026-11-27）

### 本批做了什么

- `Studio.ApiAsync`：`STUDIO_ROUTES` 的第一条 —— `GET|HEAD /studio/api/info`。字段与顺序逐字对齐 `index.js`
  的 `api('info')`：`key`（`ok` / `wrong` / `missing`）、`app`（`APP_VERSION`）、`api`（`{current:2,min:1}`）、
  `mode`、`watching`（带钥匙的请求把 `activate()` 的状态翻成 true）、`limits`（`STUDIO_LIMITS` 三项 + `pluginBytes`
  200 MB + `trial` 四项 + `removeMax` 100）、`templates`（20 个模板的 `id`/`class`/`kinds`，顺序同
  `templates/index.js`）、`kinds`（`TARGET_KINDS` 的 9 个键）。
- 响应走 `common.js sendJson` 的同一套头（`application/json; charset=utf-8` + `Content-Length` + `no-store`；
  HEAD 只发头）；数字按 JS 的整数写法输出（`JsJson` 的 `JsNum`）。
- API 分派按原版：`route` 先过 `decodeURIComponent`（失败的 ⇒ 404 页），**只有**已移植的路由回答，其余仍是
  那张 404 页（`api()` 返回 false 的同一条）。

### 验证（`tools/smoke-studio.mjs`，69/69 PASS）

- `info` 是**与原版逐字节对拍**的：套件在同一台临时 app 上进程内起原版 `createStudio`（假 `registry` +
  同名 `plugins/`，因此两边共用同一把 `.studio-key`），同一条请求双打，比较状态 / 三个头 / **体字节**。
- 四种钥匙状态各 1464 / 1462 / 1458 / 1458 字节，逐字节相同：无钥匙（`missing`）、错钥匙（`wrong`）、
  对钥匙（`ok`，`watching` 从 false 翻 true）、再请求一次（`ok`）。
- 另钉：HEAD 无体且 `Content-Length` = GET 体长；`POST /studio/api/info` 与未移植的 `/studio/api/nope`
  两边都是同一张 404 页；`SP_STUDIO=local` 那台的 `info.mode` = `"local"` 且 `watching` 仍是 false。
- 全量回归 **46 套件 / 48 次运行全过**（`studio` 69/69、`boot` 18/18、`http-errors` 143/143），
  `[workshop]` 116/116 逐行相同。

## 静态文件的条件请求 / Range 契约（2026-11-27）

### 本批做了什么

`StaticSite.SendFileAsync` 按 `server/http/files.js serveFile` 整段重写：

- **ETag 换成强校验器**：`"<size hex>-<floor(mtimeMs) hex>"`（此前是 .NET 的弱标签 `W/"size-ticks"`）；带内容
  哈希的路径仍是 `"<hash>"`。
- 新增 `Last-Modified`（`toUTCString()` 同一条 RFC 1123 格式）；`COMPRESSIBLE` 里的类型（与 `files.js` 同一张表）
  无论请求头如何都带 `Vary: Accept-Encoding`。
- `Accept-Ranges: bytes` 在 200 / 206 上都在。
- 条件请求：`If-None-Match`（弱比较，`*` 也认）优先，**没有它**才看 `If-Modified-Since`（毫秒截到秒再比）。
- Range：只对 GET 生效；`parseRange` 逐字移植 —— 多段 / 畸形 / `b < a` 一律**忽略**（送整份），越界 ⇒ 416。
  416 只带 `Content-Range: bytes */<size>` + `text/plain; charset=utf-8` + `Content-Length: 0`（ETag /
  Cache-Control / Last-Modified / Vary 都不在，与原版另起一份头对象一致）。
- `If-Range`：没有头放行；带引号（或 `W/`）按强比较比 ETag，否则比 Last-Modified；不命中 ⇒ 送整份 200。
- 带 Range 的 GET **不压缩**（原版只在没有 range 头时才挑编码）——用 `HttpErrors.NoCompressItem` 让 Kestrel 的
  压缩中间件放行，否则压缩过的 206 与 `Content-Range` 互相矛盾。

### 验证（`tools/smoke-static-cache.mjs`，67/67 PASS）

- 期望值来自原版：进程内 `createRequestHandler` + `createStaticHandler`（同一个 app 目录）起 node:http，
  同一条请求双打，逐项比较状态 / ETag / Last-Modified / Cache-Control / Accept-Ranges / Vary / Content-Type /
  Content-Range / Content-Length / **体字节**。
- 覆盖：强 ETag 与磁盘 `stat` 算出来的那条一致、`Last-Modified` 形状、identity 下也有 `Vary`、无 `Content-Encoding`；
  INM 304 / 不命中 200 / IMS 304 / IMS 更早 200 / INM 优先 / `W/` 弱形式命中；前缀 / 后缀 / 开放 Range 各 206 且体
  逐字节相同；越界 416（连同「416 不带那四条头」）；多段 / 倒序 / 畸形 Range 一律 200 整份；HEAD 忽略 Range；
  If-Range 的 ETag 命中与不命中、日期命中与不命中。
- 全量回归 **47 套件 / 49 次运行全过**（`static-cache` 67/67、`static-headers` 13/13、`studio` 69/69、
  `asset-index` 14/14、`assetsgate` 33/33），`[workshop]` 116/116 逐行相同。

### 仍未移植（当时）

- JS 自己的压缩：`pickEncoding`（br / gzip 的 q 值）、`-br` / `-gz` 的 ETag 后缀、压缩后的 `Content-Length`、
  brotli q5 / gzip 6 与那份 8 MB 压缩缓存。

## 静态文件的压缩契约（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/StaticCompression.cs`：
  - `acceptedEncodings`（token → q，小写；畸形 q 算 0）、`pickEncoding`（br 要 q > 0 **且不低于** gzip；单独的
    `*` 只给 gzip；`x-gzip` 等同 gzip）、`compress`（brotli / gzip）、`streamFor`（大文件流式）。
  - `CompressCache`：`files.js CompressCache` 的移植 —— 按字节淘汰的 LRU（上限 96 MB），同一个 key 的并发请求
    只压一次。
- `StaticSite.SendFileAsync`：**自己挑编码、自己压缩**（Kestrel 的压缩中间件对静态文件一律放行，避免双重压缩）；
  只有 `size >= 512` 且**没有** Range 头时才压缩；ETag 加 `-br` / `-gz` 后缀（304 的比较用的就是这个带后缀的
  标签）；压缩分支带 `Content-Encoding`、`Vary` 与**压缩后的** `Content-Length`；超过 8 MB 的文件流式压缩、
  不带 `Content-Length`；304 不带 `Content-Encoding`（与原版同一条顺序）；带 Range 的 GET 仍是 identity。
- 压缩后的**字节**由 zlib / brotli 的实现决定 —— .NET 与 Node 不可能逐字节相同。这一层保证的是**协议面**：
  选哪个编码、ETag 后缀、`Content-Length` 的有无与自洽、阈值、Range 时关闭压缩；体只保证**解压后**逐字节相同。

### 验证（`tools/smoke-static-cache.mjs`，116/116 PASS）

- 新增 10 组 `Accept-Encoding` 矩阵，每一组都与原版服务器双打：`gzip` / `br` / `gzip, deflate, br`（⇒ br）/
  `gzip;q=0.5, br;q=0.4`（⇒ gzip）/ 单独的 `*`（⇒ gzip）/ `x-gzip` / 两个 `q=0`（⇒ identity）/ `identity` /
  `gzip;q=0` / 小于 512 字节的文件（⇒ identity）。每组比较状态、`Content-Type`、`Cache-Control`、`Vary`、
  `Content-Encoding`、**ETag（含后缀）**、`Last-Modified`、`Accept-Ranges`，并断言两边都带 `Content-Length`
  且 C# 的那条等于实际发出的字节数、**解压后**与磁盘文件逐字节相同。
- 另钉：gzip 的 ETag 以 `-gz"` 结尾且拿它回请求两边都 304、304 不带 `Content-Encoding`、HEAD + gzip 无体但
  `Content-Length` = GET 的压缩后长度、`Range + Accept-Encoding: gzip` 仍是不压缩的 206（9 个头 + 体逐字节相同）。
- 全量回归 **47 套件 / 49 次运行全过**（`static-cache` 116/116、`asset-index` 14/14、`assetsgate` 33/33、
  `studio` 69/69），`[workshop]` 116/116 逐行相同。

### 新发现、还没移植（当时）

- `common.js sendJson`（`/healthz`、`/api/*`、各 index 清单）在 JS 里**从不压缩**；C# 被 Kestrel 压。
- `files.js serveBuffer`（`/data/assets.json` 等素材视图、`/cs/` 清单）在 JS 里**压缩**且 ETag 带 `-br` / `-gz`；
  C# 由 Kestrel 压、ETag 没有后缀。

## 字节缓冲 / JSON 的压缩策略（2026-11-27）

### 本批做了什么

- `StaticSite.WriteBufferAsync`：`files.js serveBuffer` 的移植 —— ETag 来自内容哈希（选中编码时加 `-br` / `-gz`），
  `Vary: Accept-Encoding` **恒在**，体 ≥ 512 字节才压缩，`Content-Length` 是压缩后的字节数，304 不带
  `Content-Encoding`，没有 Range；压缩走与静态文件同一个 `CompressCache`。
  - 接到三条 `serveBuffer` 路径上：素材视图（`/data/assets.json`、`/data/local-assets.json`、`/data/local-fx.json`）、
    `/vs/<vs16>/overlay.json`、内容集的 `/cs/<cs16>/<rel>`。
- `sendJson` / `writeHead` 直出的路径一律**不压缩**（`HttpErrors.NoCompressItem`）：`/healthz`、`/api/rooms`、
  `/api/records/*`、`/api/music`、`/workshop-conflicts.json`、大型资源的三条状态 / 清单 / 重下、`pack.json.routes`
  的声明路由、`/room-data/<摘要>/…`、合并过的 `/data/*.json` 与 `/i18n/*.json`、`/plugins/index.json`、
  `/cs/<cs16>/index.json`、`/mods/catalog.json`、`/mods/file/…`、`/mods/panels.json`、`/workshop-panels/…`、
  `/workshop-resources/…`、以及 `StaticSite.WriteBytesAsync`（`/data.js`、语言包索引、公告、空清单）。
- 两个既有套件随契约更新：`smoke-asset-index` 与 `smoke-plugins` 在比较内容哈希时容忍 `-br` / `-gz` 后缀
  （原版 `serveFile` / `serveBuffer` 本来就会带）。

### 验证（`tools/smoke-json-encoding.mjs`，19/19 PASS）

- `sendJson` 那一路：`/packs/index.json`、`/plugins/index.json`、`/data.js` 与原版**逐字节相同**且无
  `Content-Encoding`；`/healthz`、`/api/rooms`、`/mods/catalog.json`、`/mods/panels.json` 在 C# 侧断言不压缩
  （这台进程内的原版处理器没有 lobby / mods 装配，会 500 / 404 —— 原版那一条由 `sendJson` 的源码钉死）。
- `serveBuffer` 那一路：等到素材视图就绪（ETag 是不带 `-` 的 16 位内容哈希）后，`gzip` 请求得到
  `Content-Encoding: gzip`、ETag `…-gz"`、`Vary`、`Content-Length` = 实际字节数，**解压后**与 identity 那份逐字节
  相同；拿 gzip 的 ETag 回请求 ⇒ 304 且不带 `Content-Encoding`；identity 的 ETag = gzip 的去掉 `-gz`。
- 全量回归 **48 套件 / 50 次运行全过**（`json-encoding` 19/19、`asset-index` 14/14、`plugins` 43/43、
  `static-cache` 116/116、`studio` 69/69），`[workshop]` 116/116 逐行相同。

### 仍差最后一步（当时）

- `/p/…`（插件文件）与 `/workshop-assets/…` 在原版里走 `serveFile`，本端口还是 `writeHead` 直出 + Kestrel 代压。

## 静态面收口：`/p/` 与 `/workshop-assets/` 收敛、去掉全局压缩（2026-11-27）

### 本批做了什么

- `SendFileAsync` 增加 `typeOverride`：调用方可以点名 Content-Type（工坊素材用自己的白名单）。
- `/p/<id>/<hash8>/<path>`（插件文件）改走 `SendFileAsync` —— Range / 压缩（ETag 带 `-br` / `-gz`）/ `Last-Modified` /
  强 ETag / `Accept-Ranges` 与静态文件**同源**；`sameIdentity`、`noteChanged` 与 frame 的
  `Content-Security-Policy`（在调用前设好）都不变。
- `PackPanels` 接 `StaticSite`；`/workshop-assets/<包>/…`（含 voice-CDN 缓存那一支）改走 `SendFileAsync`，
  Content-Type 用包素材的白名单覆盖。
- **删掉 Kestrel 的响应压缩中间件**：`AddResponseCompression` / `UseResponseCompression` /
  `PortCompressionProvider` / `Services.Replace`，以及请求级开关 `NoCompressItem`。现在压缩只发生在
  `SendFileAsync`（原版 `serveFile`）与 `WriteBufferAsync`（原版 `serveBuffer`）两条路上；其余回答
  （`sendJson`、各 `writeHead` 直出）逐字节不压缩 —— 与原版同一个几何。

### 验证

- 单跑：`static-cache` 116/116、`json-encoding` 19/19、`static-headers` 13/13、`plugins` 43/43。
- 全量回归 **48 套件 / 50 次运行全过**（含 `fever-music` 30/30 = `/workshop-assets` 的音频、`plugins` 43/43 =
  `/p/` 与 `/vs/`、`asset-index` 14/14、`studio` 69/69），`[workshop]` 116/116 逐行相同。
- 收口后的静态 HTTP 面：`serveFile` / `serveBuffer` / `sendJson` / `writeHead` 直出四类全部对齐；唯一剩下的差异是
  「压缩后的字节由 zlib / brotli 实现决定」，这一条在协议层不可消除。

## 工坊的第四刀：目标选择器 `GET /studio/api/targets`（2026-11-27）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioTargets.cs`：`server/studio/targets.js` 的完整移植 ——
  - `TARGET_KINDS` 的九种（选中器顺序）与 `buildTargets`：operator（chess 里可见的那批，`isGolden` / `isHidden` /
    `visible:false` 跳过；再补 `backups.units` 的补位 / 自选）、token（`data.tokens` + `backups.tokens`，头像取
    manifest 的 `avatar`，没有就回退到 owner 的）、enemy / item（`iconId` → `trapId` 里 manifest 真有那个键的）、
    bond / band、ui（manifest 自己的键）、music（`bgm` 的五个具名 + `bossBgm` 全键）、sound（`sfx.ui` / `sfx.battle`）。
  - `searchTargets`：`norm`（小写、去空白与 `·`/`・`）后四档排序（精确 → 前缀 → 包含 → 别的名字 / 键），同档按
    kinds 顺序、名字长度、键的序数比较；`createTargetIndex`（八个数据文件按 size + mtime 重建，加锁）。
  - `targetOf` / `targetSpec` 也一并移植（后面的 `slots` / 写路由要用）。
- `Studio.ApiAsync` 增加 `targets` 路由：`kinds` 只认已知九种（一个都不认 ⇒ 不过滤）、
  `limit = min(200, max(1, Number(limit) || 40))`（`0` 与非数字都退回 40）。
- 目标的**键序**逐字对齐：music / sound 的 `group` 在第 4 位（`kind,key,container,group,name,alt,icon`），其余是
  `kind,key,container,name,alt,icon`。

### 验证（`tools/smoke-studio-targets.mjs`，14/14 PASS）

- 期望值是原版算的：进程内 `import()` `targets.js` 的 `createTargetIndex(app/data)`，对同一个查询跑 `searchTargets`，
  再 `JSON.stringify({ targets })`；要求 C# 的**体逐字节相同**。
- 12 组查询：默认（前 40，6397 字节）、第一个干员的全名与前两个字、不可能的词（空结果）、
  `kinds=music,sound&limit=5`、`kinds=bogus`（不过滤）、`limit=0` / `abc`（⇒ 40）/ `1` / `300`（⇒ 200）、
  `q=music&kinds=music`、带空格与 `+` 的 q；另钉 HEAD（无体、CL = GET 体长、json + no-store）。
- 全量回归 **49 套件 / 51 次运行全过**（`studio-targets` 14/14、`studio` 69/69、`static-cache` 116/116），
  `[workshop]` 116/116 逐行相同。

## 工坊的第五刀：`GET /studio/api/suggest-id`（2026-11-27）

### 本批做了什么

- `Studio.SuggestId`：`index.js suggestId` 的逐字移植 ——
  - `slug`：小写 → NFKD → 非 `[a-z0-9]` 折成 `-` → 去首尾 `-` → 24 个字符；
  - 名字不足 2 个字符且有目标 ⇒ 用目标的键（去掉 `char_/enemy_/token_/trap_/band_/skchr_/sktok_` 前缀）拼上模板；
    还不足 ⇒ `plugin[-模板]`；再用 `p-` 保证首字符合法、28 个字符截断；
  - 被占用就 `-2`、`-3` …（到 999），形状 `^[a-z0-9][a-z0-9-]{1,31}$`。
- `taken` 取 `plugins/` 里的**每个条目名**（小写）；`target` 走已移植的 `targetOf`。

### 验证（`tools/smoke-studio-targets.mjs`，25/25 PASS）

- 新开一台**临时 app**（`public` / `server` / `shared` / `data` 都是指向真实安装的 junction，`plugins/` 是自己的，
  里面放一个占位的 `texas/`），10 组 suggest-id 与原版 `suggestId` 的 `JSON.stringify` **逐字节相同**：
  `texas` 被占 ⇒ `texas-2`、中文名字 + 目标 + 模板 ⇒ `<键>-art`、空名字 ⇒ `plugin`、只有标点 ⇒ `plugin`、
  一个字母 ⇒ `plugin`、`Hello World!` ⇒ `hello-world`、`x` + 模板 ⇒ `plugin-theme`、空白 + 模板、40 字截成 24 字、
  目标键带 `char_` 前缀 + 模板。
- 全量回归 **49 套件 / 51 次运行全过**（`studio-targets` 25/25、`studio` 69/69），`[workshop]` 116/116 逐行相同。

## 工坊的第六刀：五个只读 API（trial-options / slots / authoring / dsl-example / plugins）（2026-11-27）

### 本批做了什么

- `GET /studio/api/trial-options`（`trialOptions.js` + `gameData.js readStudioData`）：
  - `readStudioData` = `gameplayDataFiles`（顶层 `data/*.json`，去掉 `assets` / `local-assets` / `local-fx` / `emotes`，
    名字排序）逐个 `JSON.parse`；结果按 dataDir 缓存一次。
  - `operators`（`chess` 里 `!isGolden && !isDiy && !isHidden` 的 `{id: chessId, name}`）、`waves`（`kind === 'normal'` 的
    `{id, name: w.name || id}`）、`golden`（发行包带 `tools/golden.mjs` 时读 `test/golden/<family>.json` 的 `scenarios`
    键，五个 family 按顺序；坏一份就跳过那一份）。
- `GET /studio/api/slots?template=&target=`（`server/studio/templates/*.js` 的 `slots`）：
  - 新增 `StudioTemplates.cs`：20 个模板的 id / class / kinds / slots，顺序同 `TEMPLATES`；`keyDir`（非
    `[A-Za-z0-9._-]` 折成 `_`）与槽位的键序 `{at, kind, field, dir, base}` 逐字对齐。
  - art（operator 四张图 / token avatar / enemy icon / item·bond·band·ui 整条）、spine（operator front+back，token /
    enemy 一个）、voice（manifest 的 `audio.voice[charId]` / `voiceJp`，没有就 `start select place skill1 skill2
    skill3 die`）、audio（music track / sound 的 `group || 'ui'` / 单位五种音效）、bond（`assets/<key>`，注意不是
    `keyDir`）；其余模板空表。kinds 不含目标时直接 `[]`。
  - 两种 404：`PLUGIN_STUDIO_TEMPLATE` / `PLUGIN_STUDIO_TARGET`，`text(v, 40 / 80)` 截断；错误体 `{error, params,
    detail}`，`detail` 缺省就是 code（新增 `StudioError` 与 `handle` 的 catch）。
- `GET /studio/api/authoring?template=&target=`（`authoring.js details`）：
  - 新增 `StudioAuthoring.cs` + `StudioGameplayModel.cs`：
    - `gameplayDefaults`（bond / item / trait / offers / rules 的默认表单，键序逐字）；
    - `officialOperator`（chess 的普通 + golden，或 backups.units 的首/末 form）、`numericFields`（operator 按 charId；
      enemy / bond / item 按键；只收 `stats` / `bb` / `blackboard` 里的数字；`mirrors` 指回 `skill`、`officialBbRange`
      给上下限）、`officialEffects`（`public/assets/local/fx/index.json`，≤16MB、format fx-index v3、kind char）；
    - `details` 的五个分支：fx（units + S1… slots）、GAMEPLAY_TEMPLATES（defaults / items / bounds / dslBounds，含
      `rememberOfficialBounds` + `MOD_KEYS` 的 `bbCap`）、numbers、operator|dsl（source / branches / bonds）、其余 modes。
- `GET /studio/api/dsl-example?name=&id=`：五个起点的规范 JSON（`__ID__` 替换）—— demo / skgoat / inside / texas /
  kazema / lmlee（meta.key = `effect:<id>:income`，pluginId 的位置按 `clone` 后的键序）；未知名字 400。
- `GET /studio/api/plugins`（`listPlugins()`）：
  - 新增 `StudioPlugins.cs`：`plugins/` 下合法 id 的真实目录（按名字排序）与符号链接（只列 id，永不打开）；
    每个文件夹读 `plugin.json` → `readPluginManifest` → `manifest || draft` 的 name / version / class；状态取
    `registry.plugin(id)`（`source === 'plugins'` 才算 loaded）；problems / warnings / codes 取 `registry.report()`。
  - `PackIndex` 扩出 `Report()`：每条跳过记录的 where / 问题文本 / 带码的问题；告警只收 where。清单、文件规则、
    walk 上限、越界路径、theme、content、script 各阶段的 code 都跟着记录；`PluginInfo` 补 `Source`。
- 路由注册：`Studio.ApiAsync` 新增 authoring / dsl-example / slots / plugins / trial-options；`Studio` 接
  `PackIndex`（`Program` 传入）与 `Manifests.PLUGIN_APP_VERSION`（与 `readPluginManifest(m, {id})` 的默认值一致）。

### 验证

- `tools/smoke-studio-trial-options.mjs` 5/5：与原版 `trialOptions(dataDir)` 的 `JSON.stringify` **逐字节相同**
  （21995 字节；112 干员 / 13 波次 / 267 golden）、第二次同字节、HEAD 头。
- `tools/smoke-studio-slots.mjs` 53/53：20 个模板 × 每个 kind（及 kinds 之外 ⇒ `[]`）的体与原版 `JSON.stringify`
  逐字节相同，另钉两种 404、截断、HEAD、POST 的 404 页。
- `tools/smoke-studio-authoring.mjs` 64/64：20 个模板 × 带/不带目标、numbers 的四种目标与默认、operator|dsl 的默认
  与不存在目标、fx、gameplay 各分支、长目标；dsl-example 六例 + 自定义 id + 空 id + 未知/缺 name；全部逐字节相同；
  HEAD。
- `tools/smoke-studio-plugins.mjs` 5/5：发行包 ⇒ `{"plugins":[]}`；临时 app（junction 的 public/data/packs + 自己的
  plugins：有效 cosmetic / 无 plugin.json / 坏 JSON / 未知类 / junction）与原版 registry + `listPlugins` 的
  `JSON.stringify` 逐字节相同（645 字节）；HEAD。
- 全量回归 **53 套件 / 55 次运行全过**（新增 `studio-trial-options` 5/5、`studio-slots` 53/53、`studio-authoring`
  64/64、`studio-plugins` 5/5），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植：`info`、`targets`、`suggest-id`、`trial-options`、`slots`、`authoring`、`dsl-example`、`plugins`（8 条只读）。
- 还差：`GET /studio/api/plugins/:id`（stateOf：manifest / files / sections / findings / lock）、写路由（manifest /
  meta / sections / slot / ref / clear / fix / pack / files）、zip / preview / 文件服务、authors / events、catalog /
  forge / trial / console / validate-dsl，以及 `activate()`（watch + autoApplyPlugins）。

## 工坊的第七刀：插件文件服务（`files/*` 与 `f/<hash8>/*`）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioFiles.cs`：`server/studio/files.js` 的读取那一半 ——
  - `root(id)`：`plugins/` 的真实路径 + `id` 必须是插件 id、真实目录、不是符号链接、真实路径就在 `plugins/` 下一层
    （`PLUGIN_ID` 400 / `PLUGIN_UNKNOWN` 404 / `PLUGIN_STUDIO_PATH` 403）；
  - `resolve(id, rel)`：`isPackPath` 起步，路径每一段 lstat 过（链接 403、中段不是目录 403、缺了 404
    `PLUGIN_FILE_MISSING`），解析后的真实路径不许离开插件根；
  - `stat(id, rel)`：解析后的那个文件（目录也算 404）；`WRITABLE`（素材扩展名 + `.json`/`.md`/`.txt`）与
    `LOCK_FILE` 常量。
- `Studio.ApiAsync` 增加 `plugins/<id>[/<sub>]` 的解析（与 `index.js` 的同一个正则与 `decodeURIComponent`）：
  - `GET/HEAD …/(files/<path>|f/<hash8>/<path>)`：`servePluginFile` 的移植 —— 只发工坊写的类型（`.skel` 即使不在
    MIME 表里也放行），先设 `Content-Security-Policy: default-src 'none'; sandbox; frame-ancestors 'none'` 与
    `Cross-Origin-Resource-Policy: same-origin`，再走 `SendFileAsync`（`no-cache`），Range / 条件请求 / 压缩与静态
    文件同源。
  - `plugins/<id>`（stateOf）与 `preview` / `zip` 仍未移植：GET 落 404 页（同原来的「未移植路由」）。
- `handle` 的 catch 补上「别的失败」那一支：未授权 ⇒ 500 `PLUGIN_UNREADABLE`（detail `EACCES`），其余 ⇒ 500
  `PLUGIN_STUDIO_REQUEST`（detail `internal error`），与 `index.js handle` 同一个形状。
- `StaticSite.MimeOf(ext)`：把 `http/files.js MIME` 的查表露给工坊（没有这一项时 null）。

### 验证（`tools/smoke-studio-plugin-files.mjs`，20/20 PASS）

- 同一临时 app 上进程内起原版 `createStudio().handle`（假 registry）与 C# 服务器，同一个请求分别打给两边，比较状态、
  `Content-Type / Cache-Control / ETag / Last-Modified / Content-Length / Vary / X-Frame-Options / CSP / CORP /
  Content-Encoding` 与体。
- 覆盖：identity（png / md / skel / json / lock.json / 子目录 / 文件名 `%20`）、`f/<hash8>/`、Range 206、HEAD、
  gzip 与 br（协议头相同，压缩后字节由 zlib / brotli 实现决定 ⇒ 只比解压后的体）、`.html` / `.js` 不放行、
  文件不在、路径中段是链接、大写 id、未知插件、超长 id 截 40 —— 全部相同。
- 全量回归 **54 套件 / 56 次运行全过**（新增 `studio-plugin-files` 20/20），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植：`info`、`targets`、`suggest-id`、`trial-options`、`slots`、`authoring`、`dsl-example`、`plugins`、
  插件文件服务（`files/*` 与 `f/<hash8>/*`）。
- 还差：`GET /studio/api/plugins/:id`（stateOf：manifest / files / sections / findings / lock）、写路由（manifest /
  meta / sections / slot / ref / clear / fix / pack / files）、zip / preview、authors / events、catalog / forge /
  trial / console / validate-dsl，以及 `activate()`（watch + autoApplyPlugins）。

## 工坊的第八刀：`GET /studio/api/plugins/<id>`（stateOf）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioCheck.cs`：`server/plugins/pack.js checkPluginFolder` 的移植 ——
  - 注册表的规则（`PackIndex.CheckFolder`）+ 每个 `.json` 文件的内容（合法、嵌套 ≤ 64、数字 ±1e9）；
  - 内容类插件：本地效果索引缺的引用（`PLUGIN_ASSET_IGNORED`）、带 `origin` 的干员元数据
    （`Records.OperatorMetadataProblems`）、`patch: 1` 文档的补丁上限（`Patch.NormalizeSettings` +
    `Patch.ApplyPatches` + `OfficialBounds.AppendOfficialBounds`）。
- `PackIndex` 扩出只读的文件夹校验：
  - `CheckFolder(dir)`：capture 模式跑一遍 `ReadPluginFolder`（`Skip`/`Warn` 收进问题表而不是注册表、不写日志），
    返回 `{ plugin, problems, warnings, issues }`；所有跳过点的 issue 都改成 `PluginErrors.MakeIssue` 的完整形状
    （`level/code/text/params[/at][/file]`）。
  - `VanillaAssets()`（原版清单 + sha256）、`PluginIndexEntry(id)`（ui 的 frame 用）。
  - `Loaded.Ui` 进 `PluginInfo`；`PluginFileWalk` 从 `PackIndex` 抽出来，工坊与注册表共用。
- 新增 `src/Stronghold.Server/FxManifests.cs`：`fxAssets.js readFxManifest` —— `assets.fx` 摘掉再读清单、效果形状问题
  （`fx: …`，`PLUGIN_PART_SHAPE`）、放回 `parts.assets.inline`、`fx.index` / 翻页图进 `parts.assets.files`。
- 新增 `src/Stronghold.Server/StudioEdit.cs`：`edit.js` 的 `filesOfValue` / `filesOfOverlay` / `getIn`。
- `StudioFiles` 增加 `List(id)`、`ReadSidecar(id, '.studio.json')`。
- `Studio.StateOfAsync`（`index.js stateOf`）：清单 / 原文 / 覆盖层 / 文件表（kind、used）/ 推断或侧记的 sections /
  校验（`ok/problems/warnings/issues`）/ 注册表的 loaded 与 `vs` / `frame`（ui）/ `lock`（present、fresh）/
  `bytes` / `source`（带钥匙且 script 类）。`GET /studio/api/plugins/<id>` 接到它。
- `sectionsOf`：侧记的合法 sections（模板存在、target 是字符串、前 64 个），否则从覆盖层推 —— 每个目标的条目在哪些
  模板的槽位上出现；`audio.voice` / `audio.sfx.units` 按干员键补 voice / audio。

### 验证（`tools/smoke-studio-state.mjs`，12/12 PASS）

- 同一临时 app 上进程内起原版 `createStudio`（**真 registry**）与 C#，逐个 id 比较状态体：
  `alpha`（有效 cosmetic，带一条权限未用告警）、`beta`（没有 plugin.json）、`gamma`（坏 JSON）、`delta`（文件夹里有
  junction ⇒ linkedCheck）、`eps`（缺 version ⇒ problem + PLUGIN_EMPTY 告警）、`eta`（覆盖层指向一个头像文件 ⇒
  used / 推断 sections）、`theta`（ui ⇒ frame）、`kappa`（lang）—— 除 `gamma` 外**逐字节相同**；
  另钉未知 id（404 PLUGIN_UNKNOWN）、大写 id（400 PLUGIN_ID）、HEAD。
- `gamma`：坏 JSON 的解析器文案来自 V8 / C#，进不了协议；smoke 把文案换成占位符后比结构（已知边界）。
- 全量回归 **55 套件 / 57 次运行全过**（新增 `studio-state` 12/12），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 已知还差的子路径（都在这条路由里面）

- `authoring.read(id)`：侧记里有 authoring 时只回填侧记 + `revision: null`；`readAuthorOptions` / `readPresentationOptions`
  的重算与 `folderRevision`（localeCompare 排序的 SHA-256）还没移植。
- `checkPluginFolder` 的 trait 分支（`buildContentSet({ checkDataOnly: true })`）还没移植。
- 坏 JSON 的解析器文案（V8 vs 本端口）是永久差异；其余字段逐字节相同。
- 校验捕获里清单层告警现在也会进 `check.issues`（与 JS 的 `warnIssues` 一致），但内容类的 `PLUGIN_PERMISSION_UNUSED`
  被内容消耗后的移除顺序仍可能与 JS 有出入（尚未遇到不一致的用例）。

### 工坊 API 进度

- 已移植：8 条只读 API、插件文件服务、`GET /studio/api/plugins/:id`（stateOf）。
- 还差：写路由（manifest / meta / sections / slot / ref / clear / fix / pack / files）、zip / preview、authors / events、
  catalog / forge / trial / console / validate-dsl，以及 `activate()`（watch + autoApplyPlugins）。

## 工坊的第九刀：写路由第一刀（`PUT …/manifest`、`DELETE …/files/*`、mayChange）（2026-11-28）

### 本批做了什么

- `StudioFiles` 补上写入面：
  - `Write(id, rel, data, { generated, aggregate })`：类型（`WRITABLE`，生成的文件可写 lock / `.js/.html/.css`）、
    单文件限额（manifest 1MB / JSON 8MB / 其余 64MB）、目录总量（200MB / 5000 个文件，走 `PluginFileWalk`）、
    逐段 lstat（链接 403）、真实路径不出插件根、临时文件 `.studio-<12hex>.tmp` 改名覆盖。
  - `Remove(id, rel)`：普通文件才删（`plugin.json` 永远拒绝），然后把空下来的文件夹逐层删掉。
  - `ResolveForWrite`：缺的段留着（写的时候再建），已有的段照样查链接。
- `Studio` 补上门：
  - `IsStudioChange`（`gate.js`）：`X-SP-Studio` 非空；`Sec-Fetch-Site` 只能是 `same-origin` / `none`；
    `Origin` 的 **authority**（含非默认端口）必须等于 Host。
  - `MayChange`：不是工坊的页面 ⇒ 返回 false（404 页）；带钥匙头但不对 ⇒ 403 `PLUGIN_STUDIO_KEY`。
  - `ReadBodyAsync`（`readBody`）：Content-Length / 实际字节超过上限 ⇒ 413 `PLUGIN_STUDIO_SIZE`（max 文案相同）。
  - `ManifestText`：两空格缩进 + 末尾换行，**行尾只用 `\n`**（`System.Text.Json` 的 CRLF 先折成 LF）。
- 路由：
  - `PUT /studio/api/plugins/<id>/manifest`：JSON 解析（失败 400 `PLUGIN_JSON`）、必须是对象（400
    `PLUGIN_MANIFEST_SHAPE`）、`files.root` → `files.write` → `changed(id)` = 重扫 + `stateOf(id, true)`。
  - `DELETE /studio/api/plugins/<id>/files/<path>`：`files.remove` → `changed(id)`。
  - 两条都先过 `mayChange`（没有钥匙头 / 跨站 / 异源 ⇒ 404 页）。

### 验证（`tools/smoke-studio-write.mjs`，18/18 PASS）

- 两份同样的临时 app（public/data/packs junction，plugins 各自一份）：原版 `createStudio` 跑 A、C# 跑 B，
  每个请求带各自的钥匙，比较状态体并在操作后比较**文件树**（rel → sha256）。
- 覆盖：有效 manifest（200 + 状态体逐字节 + 文件树相同 + 写出的字节就是 `JSON.stringify(v,null,2)+"\n"`）、
  无钥匙（404 页）、错钥匙（403 `PLUGIN_STUDIO_KEY`）、跨站（404 页）、同源 Origin（200）、异源 Origin（404 页）、
  坏 JSON（400 `PLUGIN_JSON`，解析器文案归一）、JSON 数组（400 `PLUGIN_MANIFEST_SHAPE`）、
  `DELETE` 普通文件 / 深层文件（空目录随之删掉）/ `plugin.json`（400）/ 不存在（404）/ 路径中段是链接（403）/
  无钥匙（404 页）。
- 全量回归 **56 套件 / 58 次运行全过**（新增 `studio-write` 18/18），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植：8 条只读 API、插件文件服务（GET）、stateOf、`PUT …/manifest`、`DELETE …/files/*`。
- 还差：`PUT …/files/*`（`editMediaDraft` 的暂存 / 校验事务）、`POST …/{meta,sections,slot,ref,clear,fix,pack}`、
  `POST /plugins`（新建）、`plugins/remove`、`zip`、`preview`、`trial` / `console/options` / `console/build`、
  `validate-dsl` / `plugins/:id/authoring`、`authors` / `events`、`catalog` / `forge`、`activate()`。

## 工坊的第十刀：表单写路由（`meta` / `sections` / `ref` / `clear`）（2026-11-28）

### 本批做了什么

- `StudioFiles.WriteSidecar(id, '.studio.json', data)`：工坊自己的点文件（8MB 上限、临时文件改名覆盖、链接被替换）。
- `StudioEdit` 补上编辑面：`setIn` / `deleteIn`（`keep` 层以下的空对象一起删）/ `okPath`（1–12 个安全键）。
- `Studio`：
  - `OpenPlugin(id)`（`edit.js openPlugin`）：`plugin.json` 必须是对象（否则 409 `PLUGIN_JSON` / `PLUGIN_MANIFEST_SHAPE`），
    覆盖层是 inline `assets` 或它点名的 `.json`；`Save()` 只写变了的那份（`manifestText`：两空格 + `\n`）。
  - `EditMeta`（`editMeta`）：name / description / version / authors / license / credits / homepage / scope 八种字段，
    文本按语言写入（其他语言保留）、版本必须 semver、authors 可数组或按 `,，、\n` 拆、scope 只留该类允许的且不能空。
  - `SaveSections`（`saveSections`）：只留模板存在且目标解析得到的 sections（前 64），写进侧记
    `{...side, v:1, sections}`。
  - `ref` / `clear`：值改为 `{ ref }` 或删掉槽位，然后把覆盖层不再点名的文件删掉（与 JS 同一条）。
  - `ReadJsonAsync`（`readJson`）：最多 256KB，坏 JSON / 不是对象分别是 400 `PLUGIN_STUDIO_REQUEST` 的两句 detail。
- 路由：`POST /studio/api/plugins/<id>/{meta,sections,ref,clear}`（都先过 `mayChange`；`meta`/`ref`/`clear` 答
  `changed` = `stateOf(id, true)`，`sections` 答 `stateOf(id)`）。

### 验证（`tools/smoke-studio-edit.mjs`，16/16 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B，比较状态体、**文件树 sha256** 与侧记字节。
- 覆盖：meta 有效字段（name 按语言、authors、scope、version → 状态体逐字节 + 文件树相同）、坏版本（400
  `PLUGIN_VERSION`）、不在表单里的字段（400）、空 scope（400 `PLUGIN_SCOPE`）、体是数组 / 不是 JSON（400）、
  没有钥匙（404 页）；sections（过滤不存在的模板 / 目标 → 状态体 + 侧记字节相同）；ref（引用安装里的画 → 原文件被删、
  文件树相同）；clear（另一个槽位 → 文件树相同）；clear 的 `at` 太短（400）。
- 全量回归 **57 套件 / 59 次运行全过**（新增 `studio-edit` 16/16），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（17 / 36 条）：8 条只读 API、文件 GET、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear}`。
- 还差（19 条）：`PUT …/files/*`（`editMediaDraft` 暂存事务）、`POST …/{slot,fix,pack,authoring}`、`POST /plugins`、
  `plugins/remove`、`zip`、`preview`、`trial` / `console/options` / `console/build`、`validate-dsl`、
  `authors` / `events`、`catalog` / `catalog/install`、`forge/preview` / `forge/import`，以及 `activate()`。

## 工坊的第十一刀：`POST /studio/api/plugins/remove`（2026-11-28）

### 本批做了什么

- `Lobby.RoomsUsingPlugin(id)`（`index.js roomsUsing`）：遍历没关的房间，`room.content.plugins` 里点名这个插件的给出
  `{ code, match }`。
- `Studio.AttachLobby(lobby)`：`Program` 在造好 `Lobby` 之后接上（此前工坊只看注册表）。
- `Studio.RemovePlugins`（`index.js removePlugins`）：
  - `ids` 必须是非空字符串数组（400 两句 detail：列表 / 一次最多 100 个），重复的 id 只做一次；
  - 每个 id 过 `files.root`（无效 id / 不存在 / 符号链接 / 大小写拼写不同都按原版 refuse），
    再问 `roomsUsing`（有人在用 ⇒ `PLUGIN_STUDIO_IN_USE`，带前 8 个房号与对局数）；
  - 挪进 `plugins/_removed/<id>-<UTC YYYYMMDD-HHMMSS-mmm>/`（`movePluginAside`：`_removed` 必须是真实文件夹、
    重名依次 `-2`…`-50`、**从不删除**）；失败给 `PLUGIN_STUDIO_REMOVE`；
  - 应答 `{ removed: [{ id, to }], refused: [{ id, error, params }] }`；有挪动就给注册表 `NoteChanged`。
- 路由：`POST /studio/api/plugins/remove`（先过 `mayChange`）。

### 验证（`tools/smoke-studio-remove.mjs`，12/12 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；应答里的 `_removed/<id>-<时间>` 归一后比较，
  之后比较插件目录集合与挪走文件夹里的文件（sha256）。
- 覆盖：删一个（带重复 id）、不存在的 id、符号链接的插件、`_` 模板（不是插件 id）、大写 id、ids 不是数组 / 为空 /
  超过 100 个、没有钥匙（404 页）。
- 全量回归 **58 套件 / 60 次运行全过**（新增 `studio-remove` 12/12），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（18 / 36 条）：8 条只读 API、文件 GET、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear}`、`POST /plugins/remove`。
- 还差（18 条）：`PUT …/files/*`、`POST …/{slot,fix,pack,authoring}`、`POST /plugins`、`zip`、`preview`、
  `trial` / `console/options` / `console/build`、`validate-dsl`、`authors` / `events`、`catalog` / `catalog/install`、
  `forge/preview` / `forge/import`，以及 `activate()`。

## 工坊的第十二刀：`POST /studio/api/plugins/<id>/pack`（文件那一半）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioPack.cs`（`pack.js buildPluginLock` / `packPlugin` 的当前面）：
  - `plugin.json` 读成清单（`readFxManifest` 的 `assets.fx` 处理），清单问题的文字 / issue 照原样进 `build`；
  - 文件夹里的每个文件（点文件与链接跳过、除外 `plugin.lock.json` 自己）算 SHA-256 与大小，按遍历顺序进 `files`；
  - 锁的形状逐字对齐：`{ lock: 1, id, version, generator: "tools/plugin.mjs pack", files, spine: {} }`，
    写成两空格缩进 + 末尾换行的 `plugin.lock.json`（临时文件改名覆盖）；
  - **Spine 模型的片段数据（skeleton 解析）还没移植**：有 Spine 模型的文件夹明确报错（`PLUGIN_SPINE_PARSE`），
    不写一份缺 `spine` 的锁（这一条已写进 HANDOFF 的已知缺口）。
- `Studio.StateOfAsync` 拆成 `BuildState` + 写应答：`pack` 的应答是 `stateOf(id, true)` 再加 `pack: { wrote, issues }`。
- 路由：`POST /studio/api/plugins/<id>/pack`（先过 `mayChange`；写完给注册表 `NoteChanged`）。

### 验证（`tools/smoke-studio-pack.mjs`，6/6 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；比较状态体与 `plugin.lock.json` 字节。
- 覆盖：cosmetic（无 Spine）pack（状态体逐字节 + 锁逐字节 + 再来一次幂等）、坏清单（不写锁；坏 JSON 的解析器
  文案归一后比结构）、没有钥匙（404 页）。
- 全量回归 **59 套件 / 61 次运行全过**（新增 `studio-pack` 6/6），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（19 / 36 条）：8 条只读 API、文件 GET、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear}`、`POST /plugins/remove`、`POST …/pack`（非 Spine）。
- 还差（17 条）：`PUT …/files/*`、`POST …/{slot,fix,authoring}`、`POST /plugins`、`zip`、`preview`、
  `trial` / `console/options` / `console/build`、`validate-dsl`、`authors` / `events`、`catalog` / `catalog/install`、
  `forge/preview` / `forge/import`，以及 `activate()`。
- 已知的基础缺口（后面的路由都压在这些上）：Spine 3.8 skeleton 解析（runtime-3.8 的二进制读取）、
  `@pixi-spine` 的片段计时、`buildContentSet({checkDataOnly})`、zip 的 deflate 字节、`fetchHttps` 的 SSRF 防护、
  watch/房间热重载。

## 工坊的第十三刀：`POST /studio/api/plugins/<id>/fix`（一键修复）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/SpineAtlas.cs`：`tools/assets/atlas.mjs` 的读取面（`parseAtlas` / `atlasInfo` ——
  页名、区域名、`size` / `pma` 是否齐）。
- `StudioFiles.MoveOut(id, rel)`：把文件挪进 `plugins/_moved/<id>/…`（逐段查链接、重名 `.2`…`.999`、返回相对路径）。
- `Studio`：
  - `FixAsync`（`index.js fix`）：错误码 → `autofix`（19 个码，照 `shared/plugins/errors.js`），`at` / `file` / `params`
    按原句解析；`pack` 走 `StudioPack`、`moveOut` 先查 `checkPluginFolder` 的 `PLUGIN_FILE_TYPE` 再挪、其余走清单编辑；
    应答 `stateOf(id, true)` + `fixed: { code, did }`；
  - `FixOne`（`edit.js FIXES`）：`setManifest` / `setVersion` / `setApp` / `setApi` / `setScope` / `dropField` /
    `addPermission` / `dropPermission`（带 `operatorTraitPermissions` 的拒绝）/ `dropAsset` / `setTextures`
    （走 `atlasPages`）；`AppRangeNow`（0.3.1 → `>=0.3.0 <0.4.0`）。
- 路由：`POST /studio/api/plugins/<id>/fix`（先过 `mayChange`）。

### 验证（`tools/smoke-studio-fix.mjs`，18/18 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；比较状态体与文件树。
- 覆盖：`setVersion`（缺 version）、`dropField`（未知字段）、`addPermission`、`dropPermission`、`dropAsset`
  （覆盖层一处写）、`setTextures`（真实 .atlas 的 pages）、`moveOut`（`page.html` 这种不允许的类型 → `_moved/`）、
  `pack` 修（锁写出）、没有这个错误码（400）、没有钥匙（404）。
- 全量回归 **60 套件 / 62 次运行全过**（新增 `studio-fix` 18/18），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（20 / 36 条）：8 条只读 API、文件 GET、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear}`、`POST /plugins/remove`、`POST …/{pack,fix}`。
- 还差（16 条）：`PUT …/files/*`、`POST …/{slot,authoring}`、`POST /plugins`、`zip`、`preview`、
  `trial` / `console/options` / `console/build`、`validate-dsl`、`authors` / `events`、`catalog` / `catalog/install`、
  `forge/preview` / `forge/import`，以及 `activate()`。
- 基础缺口不变：Spine skeleton 解析（仍挡 pack 的 spine 面与 preview）、`buildContentSet({checkDataOnly})`、
  zip deflate、SSRF fetch、watch/热重载。

## 工坊的第十四刀：`POST /studio/api/plugins/<id>/slot`（往槽位放文件）（2026-11-28）

### 本批做了什么

- `Studio.cs`（`index.js slotAt/decodeFiles/putSlot/writeSlot`）：
  - `SlotAt`：`Visual.LocateAssetPath` 先判「是不是装饰插件改得动的地方」；按 `sectionsOf` 命中的模板 × 目标取
    `tpl.slots` 里的那一处（`at` 按 `\u0001` 比）；skins 直接算 `skins/<keyDir>/<UTF-8 hex>[/<field>]`；兜底
    `assets/<keyDir(loc.key)>`。
  - `DecodeFiles`（`Buffer.from(s,'base64')` 的 Node 语义）：`=` 处收尾、别的非字母表字符跳过、收 `-` `_`；
    名字取 basename、空 / 超 120 / 超过 24 个文件 / 单文件超 64 MB 的拒绝原句；`role` 只认 `intro` / `loop`。
  - `WriteSlot`：image/audio（只收一个）、audioList（`mode: append` 接着编号、一条最多 16）、track（loop 必先、
    intro 可后补、两文件没角色时按名字 `intro|前奏` 认 intro）、spine（新骨架必须连同图集、按图集页名写在旁边、
    `textures` 走 `atlasPages`）；写时复制的 skins 分支与旧文件清理照原版（没被新值点名的旧文件删掉）。
  - 路由：`POST /studio/api/plugins/<id>/slot`（先过 `mayChange`；体上限 160 MB，答 `changed`）。
- `PackIndex.ReadVisual` 的**问题保真**修正：以前这一层只把问题文本并进 `problems`，状态里的 `check.issues` 会把
  它们降级成 `PLUGIN_INVALID`。现在每个问题都带原码与参数（`PLUGIN_PART_SHAPE` / `PLUGIN_JSON_LIMIT` /
  `PLUGIN_LOCK` / `PLUGIN_LOCK_MISSING` / `PLUGIN_SPINE…` / `PLUGIN_FILE_OUTSIDE`），`list.take` 的告警也进 issues；
  跳过时把 issueObjs 一并交出。Spine 模型没有锁时 state 里的 issue 现在与 JS 逐字相同。

### 验证（`tools/smoke-studio-slot.mjs`，46/46 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；比较状态体（含 check）与文件树 sha256。
- 覆盖：美术换图（旧文件删掉）、新槽（名字带斜杠取 basename）、坏扩展名、两个文件、base64 宽松、请求形状
  （没有 at / at 不是字符串 / at 空 / 不是工坊改的地方 / 整条记录 / 没有文件 / 25 个 / 名字空 / 名字过长）、
  voice 两句与追加与 17 句上限、track 的 intro 先行 / loop / 加 intro / 两个文件（有与没有 intro 名）/ 三个文件、
  sound 单个、Spine 单独 .skel / 骨架+图集+页 / 只传页 / 只换骨架 / 两个 .skel / 没有骨架（FILE_KIND）/
  页名带斜杠（FILE_NAME）、没有钥匙（404 页）。
- 全量回归 **62 套件 / 64 次运行全过**（新增 `studio-slot` 46/46），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（22 / 36 条）：8 条只读 API、文件 GET、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、`POST /plugins/remove`。
- 还差（14 条）：`PUT …/files/*`（要 editMediaDraft 的暂存候选与严格检查）、`POST …/authoring`、`POST /plugins`、
  `zip`、`preview`、`trial` / `console/options` / `console/build`、`authors` / `events`、`catalog` /
  `catalog/install`、`forge/preview` / `forge/import`，以及 `activate()`。
- 已知缺口：skins 槽位的 `editMediaDraft`（候选 + gameplayCheck 严格检查）未移植（当前直接写）；
  Spine skeleton 字节解析、`buildContentSet({checkDataOnly})`、zip deflate 字节（.NET 的 zlib 输出与 Node
  level 9 不同）、SSRF fetch、watch/热重载。

## 工坊的第十五刀：`POST /studio/api/validate-dsl`（DSL 校验）（2026-11-28）

### 本批做了什么

- `StudioAuthoring.ValidateSpec`（`authoring.js validate`）：先 `rememberOfficialBounds(official())` 装上官方上限
  快照，再 `DslValidate.Validate(spec, bounds: true)`，答 `{ ok, problems: [{ code, path, zh }] }`（逐字同 JS）。
- 路由：`POST /studio/api/validate-dsl`（先过 `mayChange`；体上限 160 MB）。`{ draft }`（向导整份草稿的生成 +
  暂存严格检查）还没移植，明确答 400 `PLUGIN_STUDIO_REQUEST` 并注明。
- `Studio.SlotAt/DecodeFiles/WriteSlot` 同批（见上），`PackIndex.ReadVisual` 的 issue 保真同批。

### 验证（`tools/smoke-studio-validate-dsl.mjs`，21/21 PASS）

- 两份同样的临时 app（data 是同一个 junction）：原版 `createStudio` 跑 A、C# 跑 B；比较应答体与状态码。
- 覆盖：最小规格、没有 spec、spec 是数组、版本不对 / 没有版本、pluginId 不合法、budget 0 / 非整数 / 超限、
  未知字段、`__proto__` 原型键、skills 不是对象、talents 不是数组、空 skill、未知动作、meta 不是对象、
  体不是 JSON、体是数组、钥匙不对 403、没有钥匙 404。
- 与上一批同一轮全量回归：**62 套件 / 64 次运行全过**；`[workshop]` 116/116 逐行相同。

### 工坊 API 进度

- 22 / 36 条已移植（含 `validate-dsl` 的 spec 面）；余 14 条同上。

## 工坊的第十六刀：候选目录与 `PUT /studio/api/plugins/<id>/files/*`（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioCandidates.cs`（`server/studio/candidate.js`）：
  - `Inventory`（遍历上限 413、链接 / 特殊文件 403）、`FolderRevision`（点文件跳过；`.json/.html` 散列字节，
    其余散列大小 / 时间）、`Create` / `CreateAsync`（副本放在 `plugins/.sp-studio-*/<id>/`，复制文件 —— JS 用硬链接，
    语义等价）、`Limits`（`PLUGIN_LIMITS.files` / `pluginBytes`）、`CaptureLockChange`、`Commit`（版本对不上 409；
    备份 → 媒体先写、清单最后 → 失败回滚）。
  - `DraftFiles`：写文件的两面（直接写插件目录 / 写进候选），`writeSlot` 与 `PUT files` 共用。
- 新增 `src/Stronghold.Server/StudioMedia.cs`（`mediaValidation.js`）：`validatePng`（PNG 头、块类型与顺序、CRC、
  解压上限 256 MiB、每行过滤器、fx 的 8-bit RGB(A)/2048 规矩）、`effectImages`。
- 新增 `src/Stronghold.Server/StudioGameplayCheck.cs`（`gameplayCheck.js`）：
  - `CheckFull`：上传的 `.png` / `.atlas` 先验形状（`.skel` 明确 `PLUGIN_SPINE_PARSE`），再查候选目录；严格模式下
    跟线上目录的老问题逐条抵消（`check.js` 的 de-dup：上传带来新问题才算失败）。
  - `CheckFolder`：`buildPluginLock`（`StudioPack.Build`）→ `checkPluginFolder` → `contentForCheck` →
    `buildContentSet({checkDataOnly})` 的同一套去重。
  - `ContentForCheck`：注册表读出内容快照就用；否则摘掉 `assets` 重读清单与内容 JSON，再读 `readOffers`（带码）。
- `ContentSetBuilder.Build(ids, checkDataOnly, overrides)`：数据组合与校验完就收（照 JS 在 translations 之后返回）；
  `overrides` 让候选目录里的插件顶替注册表同名条目。
- `PackIndex.ReadOffersForCheck`：`readOffers` 的带码版本（`finding` 用的 code / where / detail）。
- `StudioPack` 拆成 `Build`（不写文件）+ `Pack`（写锁，行为不变）。
- `Studio`：`EditMediaDraft`（候选 → 严格检查 → `CaptureLockChange` → 提交）、`PutSlot`（skins 槽位走候选，
  其它槽位仍直接写）、`OpenPlugin(DraftFiles)`；路由 `PUT /studio/api/plugins/<id>/files/*`（体 64 MB，
  先 `resolve(forWrite)` 再过候选）；`Program` 把内容集构建器接给工坊。
- `skins` 槽位现在也走 `editMediaDraft`（上一批的已知缺口补齐）。

### 验证（`tools/smoke-studio-put-files.mjs`，22/22 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；比较应答体与文件树 sha256（含上传字节）。
- 覆盖：合法 PNG 上传与换图、坏 PNG（不是 PNG / 截断）、不允许的类型、`..` 越界、不存在的插件、覆盖 plugin.json、
  本来就有的问题被 de-dup（未知字段）→ 允许、内容插件（numbers 模板生成的补丁）原样传回（`checkDataOnly` 跑通）
  与超出上限的补丁值（400，体逐字节相同）、钥匙不对 403、没有钥匙 404、skins 槽位换图（候选 + 严格检查）与
  坏 PNG 被拒。
- 全量回归 **63 套件 / 65 次运行全过**（新增 `studio-put-files` 22/22），`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（23 / 36 条）：8 条只读 API、文件 GET、`PUT files/*`、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、`POST /plugins/remove`。
- 还差（13 条）：`POST …/authoring`、`POST /plugins`、`zip`、`preview`、`trial` / `console/options` /
  `console/build`、`authors` / `events`、`catalog` / `catalog/install`、`forge/preview` / `forge/import`、`activate()`。
- 已知缺口：Spine skeleton 字节解析（严格检查 / 打包遇到骨架明确 `PLUGIN_SPINE_PARSE`；`.skel` 上传被拒）、
  PNG 解压后未核对「压缩字节是否全被吃掉」（JS 的 `bytesWritten === compressed.length`）、`folderRevision`
  用 mtime ticks 而非 mtimeMs / inode（只是内部指纹）、zip deflate 字节、SSRF fetch、watch/热重载。

## 工坊的第十七刀：`POST /studio/api/plugins`（新建插件，外观模板）（2026-11-28）

### 本批做了什么

- `StudioTemplates`：`Template.Built`（带 `build` 的向导模板）；四个外观模板的 `overlay(target)`（art / spine /
  voice / audio，含 `nestEntry` 的两种形态）、`readmeOf`（中英双语 README 的逐字文本，模板不同换两句话）。
- `StudioFiles.RootCreate`（`files.root(id, { create: true })`）：id / 已存在（含另一个大小写）/ 建目录。
- `Studio.CreatePlugin`（`index.js` 的建插件分支 + `templates/index.js createPlugin`）：
  - 模板 / id / 目标的三层校验（404 `PLUGIN_STUDIO_TEMPLATE`、400 `PLUGIN_ID`、404 / 400 `PLUGIN_STUDIO_TARGET`）；
  - 清单逐字段照原版（`$schema`、manifest 2、name 按语言、version、appRangeNow、api、class、scope、authors /
    license / credits 有条件写入、permissions、assets）；
  - art / audio 的目标先放发行包自带的 CC0 样例（`plugins/_template/cosmetic/media/sample.png|ogg`），
    overlay 指到它，README 追加同一句话；
  - 写 `plugin.json` + README（+ 样例）；有目标就 `saveSections`；应答 201 + `stateOf(id, true)`。
  - 带 `build` 的向导模板（numbers / operator / dsl / …）还没移植：明确 400 并注明。

### 验证（`tools/smoke-studio-create.mjs`，31/31 PASS）

- 两份同样的临时 app（各自钥匙）：原版 `createStudio` 跑 A、C# 跑 B；比较 201 的状态体、文件树 sha256 与侧记字节。
- 覆盖：art+干员、art+道具（整条记录是图标）、spine+召唤物、voice+干员、audio+音乐（track + 样例音）、
  audio+音效、不给目标、英文名 + 作者 / 许可 / 致谢、目标类型不对、不认识的目标 / 模板、id 不合法 / 已存在、
  钥匙不对 403、没有钥匙 404。

## 工坊的第十八刀：`POST /studio/api/console/options`（战斗沙盒的默认场景）（2026-11-28）

### 本批做了什么

- `Studio.ConsoleOptions`（`console.js consoleOptions`）：`StudioScenario.NewScenario()` 的默认场景、战术卡
  （`choices.cards.tactic`）逐张加 `supported: Choices.HasBattlePart(raw.effects[effectId])`、悬赏卡原样。
- 路由 `POST /studio/api/console/options`（先过 `mayChange`；体上限 `SCENARIO_BYTES` 512 KiB）。
  `console/build`（场景 → 战斗规格 / 地图 / 可用召唤物）依赖 `Object.create(gd)` 的波次覆盖，还没移植。

### 验证（`tools/smoke-studio-console-options.mjs`，7/7 PASS）

- 空对象、无关字段被忽略、体不是 JSON、体是数组、钥匙不对 403、没有钥匙 404；应答体逐字节相同。
- 与上一批同一轮全量回归：**65 套件 / 67 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（25 / 36 条）：8 条只读 API、文件 GET、`PUT files/*`、stateOf、`PUT …/manifest`、`DELETE …/files/*`、
  `POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、`POST /plugins`（外观模板）、
  `POST /plugins/remove`、`console/options`。
- 还差（11 条）：`POST …/authoring`、`zip`、`preview`、`trial`、`console/build`、`authors`、`events`、`catalog`、
  `catalog/install`、`forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：Spine skeleton 字节解析（严格检查 / 打包 / `.skel` 上传 / preview 都压在这上面）、向导模板的
  `build`（authoring / POST plugins 的另一半）、zip deflate 字节、SSRF fetch、watch/热重载（events / authors 的
  房间重应用依赖它）、`console/build`。

## 工坊的第十九刀：Spine 3.8 骨架解析（打包 / 严格检查 / `.skel` 上传）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/SpineSkel.cs`（`tools/assets/skel.mjs parseSkel` 的移植）：按 `@pixi-spine/runtime-3.8`
  的 SkeletonBinary 逐字节同序读（那份 BinaryInput 用**大端**），只留锁要的元数据 —— 版本、动画名与时长、
  事件名、每个动画的 OnAttack 时间、包围盒、图集里没有的挂点名（缺页告警）。身体 / 皮肤 / 时间线按格式跳过，
  上限照 `skel.mjs` 的 SPINE_CAP。
- 新增 `src/Stronghold.Server/AnimRoles.cs`（`tools/assets/anim-roles.mjs resolveRoles`）：idle / deploy / attack /
  attackDown / skill（多前缀 + 方向别名）/ die / move / run / stun，键顺序与 JS 一致（锁里的 `anims` 逐字节对拍）。
- `StudioPack.Build` 现在读装饰插件的素材覆盖（inline 或它点名的文件；`assets.fx` 像 JS 一样先摘掉），把覆盖问题与
  告警带码收进 `build.issues`；每个 Spine 模型按使用它的容器（chars → 三技能槽，enemies → 编号技能）解析
  `skeletonClipData`：`{ sha256, anims, animations, events, hits, bounds }` 进锁的 `spine`。
- `StudioGameplayCheck` 的 `.skel` 上传校验改为真解析（没有动画 → `PLUGIN_PART_SHAPE`），`PUT files/*` 因此可以传骨架；
  严格检查写出的 `plugin.lock.json` 由候选的 `captureLockChange` 一起提交。
- 去掉上一批「有 Spine 模型就 `PLUGIN_SPINE_PARSE`」的占位。

### 验证

- `tools/smoke-studio-pack.mjs` 扩到 **10/10**：新增发行包里的真骨架（`public/assets/local/spine/char/char_110_deepcl/front`
  干员正面、`enemy/enemy_1305_mhslim` 敌人），打包后 `plugin.lock.json` 与 JS **逐字节相同**（anims 角色、时长、事件、
  命中、包围盒全部一致）。
- `tools/smoke-studio-put-files.mjs` 扩到 **24/24**：真骨架插件 `PUT .skel` → 严格检查解析骨架、写锁、提交，
  文件树（含锁的字节）两边相同。
- 全量回归 **65 套件 / 67 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 路由数不变（25 / 36）：本批补的是 `pack` / `PUT files/*` 的 Spine 面与严格检查。
- 还差（11 条）：`POST …/authoring`、`zip`、`preview`、`trial`、`console/build`、`authors`、`events`、`catalog`、
  `catalog/install`、`forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：`preview`（`preview.js` 的合成面对骨架已就绪，但 fx 效果那条写要 `readFxAssets` 的预览面）、向导模板的
  `build`、zip deflate 字节、SSRF fetch、watch/热重载、`console/build`。

## 工坊的第二十刀：`GET /studio/api/plugins/<id>/preview`（此刻的素材合成）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioPreview.cs`（`preview.js createPreviews.preview`）：
  - 读插件清单（非链接）→ `readPluginManifest` 的 manifest / draft；没有 `parts.assets` 就答空；
  - 覆盖层按安装的素材表校验（`ReadInstalledAssetOverlay`，`has` = 文件夹里真实存在的文件），`assets.fx` 像 JS 一样先摘掉；
  - `ops` 逐条照原版：`ref → {at, from}`、`clear → {at, clear:true}`、`file/files → 文件 URL`、
    `text` 原样、`track → {loop, intro?}`、`spine → {skel, atlas, textures, pma, anims, animations, events, hits, bounds}`
    （锁里的片段数据与现在骨架的 sha256 对得上就用锁，否则现读骨架 `StudioPack.ClipData`）；
  - 文件 URL 是 `…/f/<sha8>/<路径>`：单文件用它自己的 SHA-256，Spine 模型用它各文件 SHA-256 的模型哈希（与 `/p/` 同一条）。
- `PackIndex.ReadInstalledAssetOverlay` 改为 assembly 内可见；`StudioPack.SkeletonClipData` 改名 `ClipData` 并公开给预览用。
- 路由 `GET /studio/api/plugins/<id>/preview`（读，不需要钥匙）。

### 验证（`tools/smoke-studio-preview.mjs`，10/10 PASS）

- 两份同样的临时 app：原版 `createStudio` 跑 A、C# 跑 B，比较应答体。
- 覆盖：一张画（file → URL）、引用安装里的画（ref → from）、语音列表 / track / 音效引用、文本与图片（皮肤名字与系列）、
  真骨架（没有锁：现读骨架）、敌人写 spine 顺带清 `spineLocal`（implied clear）、坏 JSON（解析器文案归一）、
  不存在的插件 404、真骨架（先打包再用锁里的片段数据）。
- 全量回归 **66 套件 / 68 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（26 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`。
- 还差（10 条）：`POST …/authoring`、`zip`、`trial`、`console/build`、`authors`、`events`、`catalog`、
  `catalog/install`、`forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写（要 `readFxAssets` 的图片面）、向导模板的 `build`、
  zip deflate 字节、SSRF fetch、watch/热重载、`console/build`。

## 工坊的第二十一刀：`POST /studio/api/console/build`（战斗沙盒的组装）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioConsole.cs`（`console.js buildConsoleScenario`）：
  - `validateShape` → `requireRecord`（stageId / modeId / waveId / bossId / bandId / choices / bonds / items …）；
  - `new MatchGameData(raw, modeId)` + `new SimData.DataSource(raw, null)` + `Rng.Create(seed)` + `SetupMatchWaves`；
  - 三种波次：普通（可指定 `waveId` 覆盖本回合模板）、首领 / 隐藏（缺省 boss_1 / boss_8，模板按
    `waveId → boss.templates[modeId].template → 第一条 *_s`，单人为 `_s` 版）、联防（所选普通波次的每个出怪变成
    一条漏怪，按主人分组交给 `BuildUniteWave`）；
  - 每位玩家：策略卡与机变卡的 `mapAliases` 变成设备覆盖、`scenarioDevices` 校验 `deviceOverrides`、按
    `bossL/bossR/normal` 建布阵图（联防右半场按原版把地形左移 8 列、设备列 -8），干员 / 召唤物的 loadout 复核
    （自选 `checkDiyPick` / `diyModuleOf` / `isDiyModule`、补位、技能 / 模组、装备类型、`diyProto`）、可放置召唤物、
    攻击范围（`ownerRange` / `ownerRangeOutside`）、占位 / 地形 / 炮塔占格、盟约 `thresholds`、`contentInfo`；
  - 悬赏卡 `bountyOf` → `withBounties`（自定敌人时清空宿主动作）；自定敌人按 `enemies` 记录、首领标记、
    移动类别、`roundMods` / 首领 `atkMul/speedMul`；
  - `flags`（`layerGainsEnabled` + `gd.dp` + 首领 `enemyScale` + 场景 `flags`，`dpInit > dpMax` 拒绝）、
    `bossPoolHp`、`buildBattleSpec`（`studio-console`、矩形、时限 `min(seconds, wave.timeLimit || seconds)`）；
  - 返回 `{ scenario, spec, cap, maps, tokens, scale }`；`ScenarioError` → `PLUGIN_STUDIO_CONSOLE_SCENARIO` 400
    （`{ path, reason }`）。
- `MatchWaves.BuildNormalWave` 加可选 `templateOverride`、`BuildBossWave` 加可选 `bossTemplatesOverride`
  （等价于原版 `Object.create(gd)` 只覆盖 `roundCfg.template` / `roundCfg.bossTemplates`），默认行为不变。
- 路由：`console/options` 与 `console/build` 共用同一段（先 `mayChange`，体上限 `SCENARIO_BYTES` 512 KiB）；
  `console/options` 不再忽略请求体（与原版一样先读再算）。

### 验证（`tools/smoke-studio-console-build.mjs`，25/25 PASS）

- 两份同样的临时 app：原版 `createStudio` 跑 A、C# 跑 B，逐条比较状态码 + 应答体（逐字节）。
- 覆盖：默认场景、回合 / 种子 / 秒数、指定普通波次、首领 / 隐藏首领、联防（两位玩家）、`flags` 覆盖、策略卡、
  干员 + 合法落位（maps / tokens / chess loadout）、战斗战术卡（`playerEffects` + 别名覆盖）、悬赏卡、自定敌人；
  形状错误（round=0）、未知 stageId / waveId、普通场景带 bossId、普通场景两位玩家、`dpInit > dpMax`、
  自定敌人 routeIndex 越界、未开 custom 却带 enemies、坏 JSON / 数组体、钥匙不对 / 缺失。
- `tools/smoke-studio-console-options.mjs` 7/7 PASS；全量回归 **67 套件 / 69 次运行全过**
  （`studio-console-build` 已进 `regression.ps1`）；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（27 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`。
- 还差（9 条）：`POST …/authoring`、`zip`、`trial`、`authors`、`events`、`catalog`、`catalog/install`、
  `forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写（要 `readFxAssets` 的图片面）、向导模板的 `build`、
  zip deflate 字节、SSRF fetch、watch/热重载。

## 工坊的第二十二刀：`POST /studio/api/catalog`（社区目录 + 安装状态）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioCatalog.cs`（`index.js catalogList` + `install.js installedPluginVersion`）：
  - `{ text }`（UTF-8 字节数 > 1 MB ⇒ `PLUGIN_CATALOG_SIZE` 413）/ `{ catalog }`（先 `JSON.stringify` 再解析，
    与原版同一条路）/ `{ url }`；都没有 ⇒ `PLUGIN_CATALOG_SHAPE` 400「send a catalogue url or the catalogue text」；
  - 文本解析失败 ⇒ `PLUGIN_CATALOG_SHAPE` 400「the catalogue is not JSON」；
  - `Catalog.ReadCatalog`（Sim 里早已移植）→ 失败取第一条 problem（没有则 warning）当错误码 / 文案（400）；
  - `Catalog.AnnotateCatalog` + `installedPluginVersion`：`plugins/<id>/plugin.json` 的 `version`（目录在但读不出 /
    坏 JSON ⇒ installedVersion null；链接 / 非目录 ⇒ 不安装），条目状态 available / installed / updatable /
    incompatible；
  - `{ url }` 的**判据**照原版：`isCatalogUrl`、https、无 user/password、端口 443、IP 字面量非公网、localhost / .local /
    数字主机、`SP_PLUGIN_DOWNLOAD_ALLOW` 与 `plugins/config.json` 的 `allowDownloadHosts` 白名单。
  - 本刀先把公共地址按「下载失败」502 返回；第二十三刀补上真正的 `FetchHttps`（见下）。`catalog/install` 仍未移植。
- 路由 `POST /studio/api/catalog`（先 `mayChange`，体上限 1 MiB）。

### 验证（`tools/smoke-studio-catalog.mjs`，26/26 PASS）

- 两份同样的临时 app：原版 `createStudio` 跑 A、C# 跑 B，逐条比较状态码 + 应答体（逐字节）；起服后在两边各自的
  `plugins/` 放真实目录 / 坏 JSON / junction，覆盖 installed / updatable / incompatible / 读不出 / 链接。
- 覆盖：目录对象与文本（含 `$schema`）、非 JSON、catalog 非对象、空体、顶层缺字段、未知顶层 / 条目字段、重复 id、
  非 semver、http url、坏 sha256、坏 app、空 authors、非整数 bytes、条目非对象；url 分支的 http、回环地址、
  非 443 端口、公共但抓取失败（502）；坏 JSON 体、数组体、钥匙不对 / 缺失。
- 全量回归 **68 套件 / 70 次运行全过**（`studio-catalog` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（28 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`、`catalog`。
- 还差（8 条）：`POST …/authoring`、`zip`、`trial`、`authors`、`events`、`catalog/install`、
  `forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip deflate 字节、watch/热重载。

## 工坊的第二十三刀：`fetchHttps`（公共 https 抓取 + SSRF 判据）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/FetchHttps.cs`（`server/plugins/install.js fetchHttps` / `assertDownloadTarget` /
  `pinningLookup` / `readCapped` / `InstallError`）：
  - **判据**（每跳都重新判）：`isCatalogUrl` 语法、https、无 user/password、端口 443、主机不是回环 / 私网 / 链路本地 /
    `.local` / `localhost` / 数字写法的 IPv4；`SP_PLUGIN_DOWNLOAD_ALLOW` 与 `plugins/config.json` 的
    `allowDownloadHosts` 允许非公网主机；
  - **DNS 钉扎**：`SocketsHttpHandler.ConnectCallback` 自己解析地址，**先分类再连接**，只连判过的 IP；
    解析失败 → 下载失败（502），解析结果为空 / 命中非公网 → 地址拒绝（400）；
  - **重定向**手动跟（最多 5 跳；Location 缺失 / 不可读 / 跳出 https 或非公网各有原版错误码与文案）；
  - **体积上限**：content-length 先查，流式读取超过即停；**超时** 20 s（目录）/ 60 s（zip）；
  - **错误**：`InstallError { code, status, params }`（状态码表与原版一致；`PLUGIN_INSTALL_*` / `PLUGIN_CATALOG_*`）。
  - 测试镜像：`NODE_TLS_REJECT_UNAUTHORIZED=0` 时不校验证书（与 Node 同名环境变量）。
- `StudioCatalog.List` 改为 async：`{ url }` 分支走 `FetchHttps.GetAsync(..., "catalog", 1 MiB)`，
  `InstallError → StudioError`（params 带上 `detail`）。
- 这是 `catalog/install` 与 forge 官方表抓取共用的底座；它们本身仍未移植。

### 验证（`tools/smoke-studio-catalog.mjs`，30/30 PASS）

- 新增 url 分支用例：IPv6 回环字面量、私网 `192.168.x`、链路本地 `169.254.x`、`localhost` 单标签、非 443 端口
  （全部 400 `PLUGIN_CATALOG_URL`，与原版逐字节相同）；公共但不可解析的 `https://example.invalid/...`
  → 502 `PLUGIN_CATALOG_FETCH`「the download failed」（与原版 DNS 失败的映射一致）。
- 成功抓取（真实公共 https / 重定向 / 超时 / 超过 1 MB）需要外网与受信证书，本机冒烟不覆盖；判据与错误路径已逐字节对拍。
- 全量回归 **68 套件 / 70 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（28 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`、`catalog`；
  基础设施 `fetchHttps` 已就位。
- 还差（8 条）：`POST …/authoring`、`zip`、`trial`、`authors`、`events`、`catalog/install`、
  `forge/preview`、`forge/import`，以及 `activate()`。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip deflate 字节、watch/热重载。

## 工坊的第二十四刀：`POST /studio/api/catalog/install`（下载 zip 并安装）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/ZipRead.cs`（`zip.js readPluginZip` + `crc32`）：EOCD / 中央目录 / 本地头逐字段校验；
  拒绝 ZIP64（定位器 / version-needed ≥ 45 / 0xffffffff / 0x0001 额外字段）、加密与数据描述符、符号链接与非常规文件、
  路径穿越 / 隐藏段 / 反斜杠 / 冒号、重名、大小写折叠冲突、文件与目录同名、条目数与单文件 / 总解压体积上限；
  raw inflate 按声明大小封顶，CRC 必须一致。拒绝文案与原版逐字相同。
- 新增 `src/Stronghold.Server/PluginInstall.cs`（`installPluginBytes` / `installFromUrl` / `normalizeLayout` /
  `chooseId` / `writeTree` / `movePluginAside`）：
  - `normalizeLayout` 支持根或单层包装文件夹（包装名必须是插件 id 且含 `plugin.json`）；`chooseId` 从包装名或
    `plugin.json.id` 取名；
  - 先写 `plugins/_incoming/<随机>/<id>/`，`checkPluginFolder`（`StudioCheck`）零问题才改名到 `plugins/<id>/`；
    目标已存在时无 `force` ⇒ 409，有 `force` ⇒ 旧目录挪到 `plugins/_replaced/<id>-<UTC 时间戳>`；
    失败会尝试把旧目录挪回；`_incoming` 始终清理；
  - 下载走 `FetchHttps`（zip 上限 200 MB / 60 s），先校 `expectedBytes`，再校 `sha256`（常数时间比较）。
- 路由 `POST /studio/api/catalog/install`（`mayChange`、体 64 KiB）：成功 201 `{ id, replaced, plugin }`
  （`replaced` 是旧文件夹的 basename，`plugin` = `stateOf(id)`；此后 `registry.NoteChanged()`）。
  失败按 `InstallError` 的码 / 状态 / `params` + `detail` 返回。

### 验证（`tools/smoke-studio-catalog-install.mjs`，30/30 PASS）

- 两份同样的临时 app；安装走**本机 https 上游**（PowerShell 生成自签 PFX、`SP_PLUGIN_DOWNLOAD_ALLOW=127.0.0.1:<port>`、
  `NODE_TLS_REJECT_UNAUTHORIZED=0`），两边都真的下载并写盘，逐条比较状态码 / 应答体 / 安装后的文件树（`_replaced` 内也比）。
- 覆盖：地址 / 白名单端口 / sha256 缺失或格式错、sha256 不匹配、bytes 不匹配、不是 zip；普通安装、重复安装 409、
  强制升级（时间戳归一后比）、包装文件夹、期望 id 不符、`plugin.json` 坏 JSON、清单校验失败（CHECK 的
  problems[0] 文案）、没有 `plugin.json`、路径穿越、大小写重名、完全重名、加密条目、ZIP64、符号链接条目；
  安装后的 `/catalog` 注解（installed）、钥匙不对 / 缺失。
- 全量回归 **69 套件 / 71 次运行全过**（`studio-catalog-install` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（29 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`、`catalog`、
  `catalog/install`；基础设施 `fetchHttps` 已就位。
- 还差（7 条）：`POST …/authoring`、`zip`、`trial`、`authors`、`events`、`forge/preview`、`forge/import`，
  以及 `activate()`。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip deflate 字节、
  watch/热重载（安装后只 `NoteChanged()`，没有 SSE / 房间刷新）。

## 工坊的第二十五刀：`GET /studio/api/events` + 热重载（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioWatcher.cs`（`watch.js`）：
  - `pluginStates`：每个插件的状态串（`ok|version|status|visual.hash|ui.vs|content.hash|script.lockHash|bytes|count`），
    以及 skipped / warnings 的 `skipped|problems…` 与 `|w:…`；`report().warnings` 现在带 `warning` 原文；
  - `treeWithin`（不跟随链接的条数上限 100000）、递归 `FileSystemWatcher`、300 ms 去抖、以 `.` / `_` 开头的段忽略；
  - `rescan`：`registry.NoteChanged()` + 重算状态 → 状态变化的 id（排序）交给监听；监听异常只记日志。
- `PackIndex.PluginInfo` 补上 `Bytes` / `Count` / `Script`（状态串与后续 `authors` 会用）。
- `Studio`：
  - 第一次带钥匙的请求 ⇒ `Activate()`（`_active = true` + `watcher.Start()`）；`/info` 的 `watching` 改报真的 watcher 状态；
  - `GET/HEAD /studio/api/events`：SSE 头、`event: hello {watching}`、最多 16 条 / 每地址 3 条（超出结束最早的）、
    25 s 心跳 `: keep-alive`、变化时 `event: change {ids}`；
  - **Kestrel 的同步 `Flush` 是空操作**：SSE 帧必须 `WriteAsync` + `FlushAsync`（这是本刀唯一的坑）。
  - `catalog/install` 之后改走 `watcher.Rescan()`（没有 watcher 时退回 `NoteChanged()`）。
- 仍未移植：`activate()` 里的 `lobby.autoApplyPlugins = autoApply`（C# Lobby 没有这条规则），
  以及房间的插件集在热重载后重放（`refreshPlugins`）。

### 验证（`tools/smoke-studio-events.mjs`，7/7 PASS）

- 两份同样的临时 app；带钥匙的 `/info` 激活后，两边各开一条 SSE：
  比 `/info.watching`、`HEAD /events`（200 + 同一 Content-Type + 空正文）、`hello` 帧、
  新建 / 改版本 / 删除 `plugins/live-one/` 后的三条 `change` 帧（`{"ids":["live-one"]}` 逐字节相同）。
- 全量回归 **70 套件 / 72 次运行全过**（`studio-events` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（30 / 36 条）：8 条只读 API、文件 GET、`preview`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`、`catalog`、
  `catalog/install`、`events`（热重载 + SSE）；基础设施 `fetchHttps` 已就位。
- 还差（6 条）：`POST …/authoring`、`zip`、`trial`、`authors`、`forge/preview`、`forge/import`。
- `activate()` 的 watcher 已做；`lobby.autoApplyPlugins` 规则与热重载后的房间插件重放仍缺。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip deflate 字节。

## 工坊的第二十六刀：`GET /studio/api/plugins/<id>/zip`（下载打包）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/ZipWrite.cs`（`zip.js zipFiles` + `pack.js zipPlugin`）：
  - 条目按名字排序、固定 1980-01-01 时间戳、无额外字段、UTF-8 名字；图片 / 音频 / 字体 / zip **原样存放**，
    其余 raw deflate（`CompressionLevel.SmallestSize`），压缩后反而更大就改存放；CRC-32（复用 `ZipRead.Crc32`）；
  - `zipPlugin`：版本取 `plugin.json.version`（`^[0-9A-Za-z.+-]{1,64}$`，否则 `0.0.0`）、非链接文件、
    `listPluginFiles` 的遍历 / 5000 文件 / 200 MB 上限，超限 ⇒ `PLUGIN_FILE_SIZE` 413 `{where}` +
    `"<id>: <where> — not zipped"`；条目名是 `<id>/<rel>`，返回 `<id>-<version>.zip`。
- `PluginFileWalk` 补 `WhereText`（`walkProblem.where` 的短句）。
- 路由 `GET/HEAD /studio/api/plugins/<id>/zip`：HEAD 只回头（200 / application/zip / no-store）；
  GET 另带 `Content-Length` 与 `Content-Disposition: attachment; filename="…"`。
- **已知差异**：.NET 与 Node 的 zlib 在同等级下压缩字节不同，所以 zip 体**不逐字节相同**（内容 / 条目名 / 顺序 / CRC
  相同；解压后逐字节一致）。zip 的 SHA 只在同一实现内稳定。

### 验证（`tools/smoke-studio-zip.mjs`，10/10 PASS）

- 两份同样的临时 app，各放一个插件文件夹（`plugin.json` / `README.md` / `data/*.json` / `img/*.png` / `audio/*.mp3` /
  目录链接），比：状态 / Content-Type / Content-Disposition、两边都是合法 zip、**用原版 `unzipFiles` 解压后条目名与
  内容逐条相同**、条目按名字排序、链接不进 zip；HEAD；版本非法 → `0.0.0`；不存在的插件 404 体逐字节相同。
- 全量回归 **71 套件 / 73 次运行全过**（`studio-zip` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（31 / 36 条）：8 条只读 API、文件 GET、`preview`、`zip`、`PUT files/*`、stateOf、`PUT …/manifest`、
  `DELETE …/files/*`、`POST …/{meta,sections,ref,clear,pack,fix,slot}`、`validate-dsl`（spec 面）、
  `POST /plugins`（外观模板）、`POST /plugins/remove`、`console/options`、`console/build`、`catalog`、
  `catalog/install`、`events`（热重载 + SSE）；基础设施 `fetchHttps` 已就位。
- 还差（5 条）：`POST …/authoring`、`trial`、`authors`、`forge/preview`、`forge/import`。
- `activate()` 的 watcher 已做；`lobby.autoApplyPlugins` 规则与热重载后的房间插件重放仍缺。
- 已知缺口：预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip 与 Node 的压缩字节差异。

## 工坊的第二十七刀：`POST /studio/api/authors` + 房间插件自动重新应用（2026-11-28）

### 本批做了什么

- `Lobby`（`server/lobby.js` 的三块）：
  - `PlayerIdForToken(token)` —— `net.js registry.byToken`：`_sessions` 里找 token，断线超过窗口的等同于不存在；
  - `AutoApplyPlugins`（`Func<room, bool>`，`activate()` 时装上）与 `RefreshPluginsLocked(room)` ——
    `lobby.js refreshPlugins`：只对纯外观集（`vs` 在场、`vanilla !== false`）重解析房主手选的插件（不含 `auto`），
    集合没变就只清 `pluginsChanged`；换了就持有新集合、释放旧的、广播 `room.state`（对局中也允许）；
  - `PluginsChanged` 里先问 `autoApply`（`humans <= 1` 或房主在作者 TTL 内），命中就当场重放、**不再**记提醒键；
  - `RefreshRoomsOfHosts(ids)` —— `studio/index.js refreshRoomsOf`：这些玩家当房主的房间立刻重放。
- `Studio`：
  - `_authors`（playerId → 最后点名时刻，`AUTHOR_TTL_MS` = 10 分钟，`_authorsGate` 保护）与 `AutoApply(room)`；
  - `Activate()` 除了开 watcher，还把 `_lobby.AutoApplyPlugins` 装上；
  - `POST /studio/api/authors`：`mayChange` → 读 16 KB 的 `{ tokens }`，只认字符串且 ≤64、至多 8 条，
    `PlayerIdForToken` 命中即记作者，然后清过期项、`RefreshRoomsOfHosts`，答 `{ players: n }`（重复 token 也计数）。
- **顺带修一处移植偏差**（`PackIndex.ReadInstalledAssetOverlay`）：判断「原版清单里有没有这一条」用了 `!= null`，
  而 `Visual.GetPath` 缺项返回的是 `Undefined` 哨兵，于是**每条**资产写都被判成 override；改成与 JS 相同的
  `ReferenceEquals(…, Visual.Undefined)` 取反（`plugins/room-art` 这类新增 `ui` 条目现在正确地只要 `assets.add`）。

### 验证（`tools/smoke-studio-authors.mjs`，18/18 PASS）

- 一份临时 app 给原版 `startServer`（**真实**会话表 / 大厅 / 工坊），另一份给 C#；同一个 cosmetic 插件（`room-art`）。
- 形状：无钥匙 ⇒ 两边 404；错钥匙 ⇒ 两边 403 `PLUGIN_STUDIO_KEY`；GET ⇒ 两边 404；
  `{tokens:[有效,'nope',7,65 字符,'',有效,null,{},64 字符]}` ⇒ 两边正文逐字节相同、`players = 2`；
  9 条里第 9 条有效 ⇒ `players = 0`。
- 行为：单人房插件一变就当场 `vs` 换新、**没有** `m.toast` 提醒；双人房（未点名）收到提醒、集合不变；
  点名副人房房主后当场换到 v2；点名之后（TTL 内）再变两间房都自动换到 v3、不再提醒 —— 每一步的 `vs` 都与 JS 相同。
- 相关套件：`plugins` 43/43、`room-plugins` 14/14、`plugin-stale` 13/13、`content-fx` 10/10、
  `studio-preview` 10/10、`studio-edit` 16/16、`studio-fix` 18/18、`studio-plugin-files` 20/20、
  `studio-pack` 10/10、`studio-slot` 46/46。
- 全量回归 **72 套件 / 74 次运行全过**（`studio-authors` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（32 / 36 条）：……、`events`（热重载 + SSE）、`authors`（作者点名 + `autoApplyPlugins` + `refreshPlugins`）。
- 还差（4 条）：`POST …/authoring`、`trial`、`forge/preview`、`forge/import`。
- 已知缺口：`validate-dsl` 的 `{draft}`（向导生成 + 暂存检查）、`POST …/authoring` 的 revision/options 重算、
  预览里 fx 效果的 `{at:['fx',id], effects}` 那条写、向导模板的 `build`、zip 与 Node 的压缩字节差异。

## 工坊的第二十八刀：十个向导模板的 `build`（`POST /studio/api/plugins` 不再拒绝）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioWizard.cs`：`server/studio/templates/*.js` 带 `build` 的**全部十六个**模板的逐行移植
  —— `numbers`（官方数值上下限、`mirrors`、`applyPatches` + `appendOfficialBounds`）、`operator`（ref / spec / dsl
  三种套件、官方 form / 技能镜像）、`dsl`（demo 与五个 `dslExample`；meta 例子回落到 `meta` 模板）、`meta`、`mode`
  （收入数组 / 准备时间 / 初始 dp）、`ui`（槽位、HTML 转义与模板文件替换）、`script`（guard / sim / test 三份起步文件与
  `script_demo` 改名）、`offers`、`rules`、`trait`、`bond`（成员 / 档位 / append 补丁 / 守卫 DSL）、`item`（合并对 /
  完整记录 / `itemParams`）、`theme`、`notices`、`skins`、`fx`（翻页书 / 官方效果 / 占位 png）。`presentation.js` 的
  `presentationOptions` / `validatePresentation` / `skinsOverlay` / `fxOverlay` 与 `gameData.js` 的
  `jsonText` / `localId` / `itemParams` / `templateFile`（含 `SP_PLUGIN_RESOURCES`）一并移植。
- `Studio.CreatePlugin`：`tpl.Built` 不再 400，而是走 `CreateWizardPlugin` —— 合并模板清单、按原版校验
  `operators[].kit.dsl`（`PLUGIN_DSL_PLUGIN_ID` + DSL 上限）与 `dsl/*` 预置 spec、写 `plugin.json` / 生成文件 /
  `README.md` / `.studio.json` 的 `authoring`；`authoring.revision` 由 `folderRevision` 现算（不再是 null）。
- `index.js POST /plugins` 里那九个模板还会跑 `authoring.generate`（`checkGameplayDraft`）：新增 `CheckWizardDraft`，
  把生成物写进临时文件夹再跑 `StudioGameplayCheck.CheckFolder`（严格模式用于 `theme/notices/fx/skins`），失败时线上目录
  什么都不留、第一条问题按 `{ where, detail }` 抛出。
- 修两处基础设施：`StudioCandidates.FolderRevision` 改为与原版一样**原始字节**进 SHA-256（原来把十六进制串拼进去），
  文本按字节、媒体按 `bytes:mtimeMs:ino`；`CreateWizardDraft` 的临时文件用**无 BOM** 的 UTF-8（否则 `Json.Parse` 抛
  `FormatException`），并把生成物里的二进制文件（fx 占位 png、盟约样例图）也写进临时目录。
- 模板进度：20 / 20（4 个外观模板 + 16 个 `build` 模板）。

### 验证（`tools/smoke-studio-create.mjs`，103/103 PASS）

- 原有的外观模板用例照旧；新增 30 组向导用例（全部十六个模板、成功与错误各若干）：应答体逐字节相同
  （`authoring.revision` 是**每个文件夹**的内容散列、含媒体 mtime/inode，两份副本天然不同 —— 比较时归位，另断言两边
  都是 64 位十六进制）、创建后的**整棵文件树**逐文件哈希相同、`.studio.json` 逐字节相同。
- 发行包的数据里 `factions.json` 点名了一批不在 `enemies.json` 的敌人（原版同样会 `PLUGIN_DATA_REFERENCE`），
  所以这份套件的两份临时 app 用**数据副本**并补同形状的占位敌人 —— 只为让内容模板的成功分支真的跑起来；
  错误分支（未知槽位 / 空规则 / 未知成员 / 不认识的数值格）也与原版逐字节相同。
- 相关套件全过：`studio-put-files` 24/24、`studio-edit` 16/16、`studio-fix` 18/18、`studio-pack` 10/10、
  `studio-slot` 46/46、`studio-preview` 10/10、`studio-authoring` 64/64、`studio-state` 12/12、`studio-write` 18/18、
  `studio-remove` 12/12、`studio-console-build` 25/25、`studio` 69/69（本机 `PUT files/*` 的候选检查可达约 20 秒，
  该套件的请求超时放宽到 120 秒）。
- 全量回归 **72 套件 / 74 次运行全过**（`studio-authors` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 路由没有新增（`POST /studio/api/plugins` 的支持面变宽：20 个模板全部可新建）。
- 还差（4 条路由）：`POST …/authoring`、`trial`、`forge/preview`、`forge/import`。

## 工坊的第二十九刀：`POST /studio/api/plugins/<id>/authoring`（向导保存）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioAuthoringSave.cs`：
  - `authoring.js` 的 `read` / `prepare` / `generate` / `saveAsync`：`revision` 对不上 ⇒ 409；模板不同 / script ⇒ 409；
    用「旧表单 → 旧文档」与「新表单 → 新文档」两份生成物做**按字段合并**，再走候选目录的严格检查（`checkCandidate`），
    通过后 `captureLockChange` + `commitCandidate`（媒体先写、清单最后、失败回滚），侧记写 `{authoring}`；
  - `authorMerge.js` 的 `mergeAuthorValue` / `removeAuthorOwned` / `mergeWidgetText`，以及 `reviseJson` 的**源文本**
    保留：自带一个只记范围的 JSON 解析器，未变的值 / 键 / 转义 / 数字拼写 / 空白原样保留；
  - `mediaDraft.js` 的 `snapshotDocuments` / `stageUploads`（fx 翻页书 png）/ `writeDocuments`（只写变化，且记进候选的
    `changes`）；`authorOptions.js` 的 `readAuthorOptions` / `readPresentationOptions`（`authoring.read` 的 options 现从
    现有文档重算，不再只是侧记里的旧值）。
- 路由 `POST /studio/api/plugins/<id>/authoring`（`mayChange`、160 MB 体）→ 保存后答 `changed(id)`。
- 修一处与 JS 不同的写路径：候选副本必须用 `candidate.Write`（会记 `changes`），不能直接 `candidate.Files.Write`
  —— 否则合并在内存里成功、提交时却什么都没写。

### 验证（`tools/smoke-studio-authoring-save.mjs`，82/82 PASS）

- 两份同样的临时 app（数据副本 + 占位敌人）：14 个模板各建一份插件再保存 —— 应答体逐字节相同（`revision` 归位）、
  保存后的整棵文件树逐文件哈希相同、`.studio.json` 逐字节相同；`ui` 的**手写标记**在保存后仍在（只换标题 / 标签 / slot）。
- 错误分支：过期 revision / 没有 revision / 不是这个模板 ⇒ 两边 409；非法 options ⇒ 两边 400，正文逐字节相同。
- 相关套件全过：`studio-edit` 16/16、`studio-fix` 18/18、`studio-put-files` 24/24、`studio-create` 103/103、
  `studio-authoring` 64/64、`studio-state` 12/12、`studio-slot` 46/46、`studio-write` 18/18、`studio-preview` 10/10。
- 全量回归 **73 套件 / 75 次运行全过**（`studio-authoring-save` 已进 `regression.ps1`）；
  `[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（33 / 36 条）：……、`authors`、`authoring`（向导保存）。
- 还差（3 条）：`trial`、`forge/preview`、`forge/import`。
- 已知缺口：`validate-dsl` 的 `{draft}`（向导生成 + 暂存检查）仍报未移植；`authoring.generate` 的 `validate:true`
  分支（保存路径用不到）；预览里 fx 效果的 `{at:['fx',id], effects}` 那条写；zip 与 Node 的压缩字节差异。

## 工坊的第三十刀：`POST /studio/api/trial`（作者试玩）（2026-11-28）

### 本批做了什么

- 新增 `src/Stronghold.Server/StudioTrial.cs`：
  - `trial.js` 的**门与限额**：`PLUGIN_ID` 400、并发 2（`PLUGIN_STUDIO_TRIAL_BUSY` 429）、20 秒
    （`PLUGIN_STUDIO_TRIAL_TIMEOUT` 504）、结果 16 MB（`PLUGIN_STUDIO_TRIAL_LIMIT` 413）；其余失败与原版一样
    答 `{ ok:false, issues:[…] }`（不抛 HTTP 错误）。
  - `trialChild.js`：非草稿文件夹先拒绝任何链接，再 `checkPluginFolder`；草稿走
    `StudioAuthoringSave.TrialPrepare`（新增的 `prepare(..., allowUntracked:true)`），把整份文件夹 + 生成物铺进临时目录、
    `stageAuthorDependencies` 链接依赖，再检查。内容集用 `ContentSetBuilder` 的 `base` 与 `{id, settings}` 两份，
    插件文件夹以 override 顶替注册表条目。
  - `trialScenario.js`：`chooseOperator` / `baselineOperator` / `dummy` / `wave` / `duel`（固定 19×21 测试轨道、
    `spawnsFromTemplate`、`enemy_1007_slime` 100 万血木桩）。`golden:` 明确报 `PLUGIN_STUDIO_TRIAL_SCENARIO`
    （`tools/golden.mjs` 尚未移植）。
  - `trialRunner.js` 的 `recordBattle`：`createBattleFromSpec`、30 Hz `step`、每 3 tick 捕获 `{snap,ev}`、duel 的
    `setAllyTarget` / `forceAttack` / 首杀判定、`result/units/events/damage/outcome/stage/errors` 与
    `comparison { damage, duration, baseline, operator, duel }`。
  - 未移植：`gameplayTrial`（备战演练 / `rulesTrial` 参考对照）与 `fxReplay` 的素材内联；因此玩法模板的应答暂时没有
    `exercise`，fx 场景没有 `fxAssets/renderRecords`。
- 修三处线上格式与 JS 不一致（试玩把它们暴露出来）：
  - `Snapshot.UnitInfo` 里 `skin / motion / boss / form / uid / skillIndex / …` 在 JS 是 `undefined`（JSON 整条丢掉），
    C# 原来写 `null`；现在只在有值时才加键，`ownerId` 仍保留 `null`。
  - `Battle.FieldMeta` 键序改为 `fieldId, kind, rect, stageId, [area], units`（原来 rect 追加在 units 之后）。
  - 快照的 `resolved` 用 `Resolved` 组合值（原来读的是永不更新的 `resolved` 字段）；超时漏怪的记录里
    `boss` 只在真是首领时出现（JS 的 `undefined`）。

### 验证（`tools/smoke-studio-trial.mjs`，24/24 PASS）

- 两份同样的临时 app（`public/packs/server/shared/tools` junction + `data` 副本并补占位敌人）：两边各建同一份
  `numbers` 插件，再对同一 body 调试玩；`dummy` / `duel` / `wave` 三种场景的应答体**逐字节相同**
  （两场真实 Battle 的快照、事件、结果、comparison 全算）。
- 草稿路径：`draft:{ template:'numbers', target, options:{} }` 的生成物铺进临时目录后同样逐字节相同；
  不允许的模板（`ui`）⇒ 两边 200 + `ok:false`。
- 错误分支：坏场景 / 坏秒数 / 不认识的目标 ⇒ 两边 200 + `ok:false` + issues 逐字节相同；坏 id ⇒ 两边 400。
- 注意：原版每次比较 fork 两个 Node 子进程，本机冷启动稳定在约 15–16 秒（固定 20 秒上限），偶发 504 是环境慢；
  套件先重试两次 HTTP，仍 504 就直接调用原版 `trialChild.js`（同一份 registry/contentDirs/allowedScripts），
  只绕开它的 20 秒墙钟；C# 侧始终走完整 HTTP 路由。
- 相关套件全过：`content-set` 10/10、`content` 13/13、`room-content` 21/21、`json-encoding` 19/19。
- 全量回归 **74 套件 / 76 次运行**：首轮 `studio-trial` 22/23 是套件自己的草稿夹具缺 `options`（两边都 `ok:false`
  且逐字节相同）；修好夹具后单跑 **24/24**，其余套件首轮全过。
- `[workshop]` C# 116 行 / JS 116 行逐行相同（`studio-trial` 已进 `regression.ps1`）。

### 工坊 API 进度

- 已移植（34 / 36 条）：……、`trial-options`、`trial`。
- 还差（2 条）：`forge/preview`、`forge/import`。
- 已知缺口：`validate-dsl` 的 `{draft}`、`authoring.generate` 的 `validate:true` 分支、预览里 fx 的
  `{at:['fx',id], effects}` 那条写、zip 与 Node zlib 的字节差异（语义等价）；trial 的 golden 场景 /
  `gameplayTrial` 演练 / `fxReplay` 素材内联。

## 工坊的第三十一刀：补上 `validate-dsl {draft}`、生成物校验与预览的 fx 写（2026-11-28）

### 本批做了什么

- `POST /studio/api/validate-dsl` 的 `{ draft }` 分支（`authoring.validateDraftAsync`）：
  - 已有文件夹 → `StudioAuthoringSave.CheckDraft`：`prepare` → 候选副本 → `writeDocuments` → 上传列表 →
    `checkCandidate`（严格度按 `PRESENTATION_TEMPLATES`）→ `captureLockChange`，不提交；返回 `{ ok, problems }`。
  - 没有文件夹 → `StudioAuthoringSave.GenerateForDraft`：`generate(id, input)` 的 `validate:true` 路径；生成物写进临时目录跑
    `checkGameplayFolder`（`checkGameplayDraft`），失败按 `{ where, detail }` 抛。
  - `Generate` 在没有现有清单时先放 `createPlugin` 的基底清单（$schema / manifest:2 / name / version / app / api / class /
    scope），再 `Object.assign` 生成物 —— 之前只返回模板片段，临时目录检查会报 `PLUGIN_MANIFEST_VERSION`。
  - `Generate` 的 validate 分支把上传写回生成物（原来只写进一个临时字典，检查看不到）；错误映射与原版
    `{ code, path, message }` 逐字段一致。
- 预览的 fx 写：新增 `StudioFxAssets.cs`（`fxAssets.js readFxAssets` 的逐行移植：flipbook / index / prefabs / textures /
  units / skills / bind 的形状、图片 PNG 头、文件与字节上限），`StudioPreview` 改用 `FxManifests.Read` 读清单；
  `assets.fx` 读成功后按注册表同一条追加 `{ at:['fx',id], value }`，`images` 换成带 URL 的 `{ w, h, url }`。
  与原版一样，`preview.js` 只取覆盖的 `ops`，fx 形状问题在这里**不**进 issues（与 pack.js 那份 readOverlayOf 的 issues 不同）。
- `StudioFiles.Ids()`：`files.ids()` 的真文件夹列表（插件 id、非链接、序数排序）。

### 验证

- `smoke-studio-validate-dsl` **30/30**：原 19 条 + 7 条草稿（无文件夹只生成 / 无 options / 不认识模板 / 已有文件夹暂存检查 /
  模板不符 / 过期 revision / 不认识的一格）+ 1 条 presentation 模板（theme，走临时目录检查）。
- `smoke-studio-preview` **12/12**：原 10 条 + 内联 fx（翻页图 + URL）+ 形状问题（缺图）两条。
- 相关套件：`studio-authoring-save` 82/82、`studio-create` 103/103、`studio-trial` 24/24。
- 全量回归 **74 套件 / 76 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 工坊 API 进度

- 已移植（34 / 36 条）。还差（2 条）：`forge/preview`、`forge/import`（`forgeImport.js` 约 3329 行，另依赖
  forgeRecords / forgeKits / forgePanels / officialUnits 等模块，预计拆 2–3 批）。
- 已知缺口：只剩 zip 与 Node zlib 的压缩字节差异（解压后语义等价）。

## 工坊的第三十二刀：试玩的 fxReplay（2026-11-28）

### 本批做了什么

- `StudioTrial.ApplyFxReplay`（`server/studio/fxReplay.js`）：按 `requires` 收集插件与依赖、逐个 `previews.preview(id, dir)`
  取 `{ at:['fx', id], value }`，草稿的翻页书 png 按暂存清单内联成 `data:image/png;base64,…`（累计 8 MiB 上限）；
  再从 `plugin.field.units` + 每帧 `spawn` 事件收集单位，按 `chess` / `enemies` / `tokens` 与 `backups.units` 取真实记录，
  有 fx 或记录带 `fx` 时给 `result.plugin` 加 `fxAssets` / `renderRecords`。
- `StudioPreview.Preview(id, dir = null)`：草稿目录也能预览；文件表改为直接列该目录（原版 `listPluginFiles(dir)`），
  `plugin.json` 仍是链接即拒绝。`StudioTrial` 接上 `_preview`。
- 试玩的其他路径不变。

### 验证

- `smoke-studio-trial` **28/28**：原 24 条 + `fx` 模板插件（默认翻页书）两条 —— 整个应答体逐字节相同，
  且 `plugin.fxAssets['trial-fx']` 与 `plugin.renderRecords.chess` 都在。
- `smoke-studio-preview` **12/12**（预览签名改动后复跑）。
- 全量回归 **74 套件 / 76 次运行全过**；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 试玩进度

- 已移植：dummy / wave / duel、草稿路径、fxReplay。
- 还差：golden 场景（`tools/golden.mjs`）与 `gameplayTrial`（bond / item / trait / rules 的备战演练 + `rulesTrial`）。

## 工坊的第三十三刀：试玩的 gameplayTrial（含 rulesTrial）与战斗侧 operatorTrait 装载（2026-11-29）

### 本批做了什么

- `StudioGameplayTrial.cs`（`server/studio/gameplayTrial.js` + `rulesTrial.js` 的逐行移植）：
  - 建一局 solo 的 `MatchSession`（VirtualScheduler / MatchDefaultRegistry / 单人席位 / 空 send·broadcast·onEnd），
    把 `set.Data.dsl` 的每个 spec 经 `MatchDslMeta.RegisterDslMeta` 注册进这场的注册表，并给玩家 push
    `{ key: spec.meta.key, battle: false }` 的 grant；
  - 按场景摆棋 → bond 夹具（`ps.bonds[id]` 与 `player.bonds[id]` 的 active/tier/layers/count）→ item 夹具
    （`item_x_<id>_a|_b` + EQUIP 时给第一格 units[0].items）→ 快照 → 派发一个隔离事件（hook 默认 bond 取 prep[0].when、
    trait 取 spec.meta.on[0].when、否则 roundStart；income 后把非负整数入账）→ `RulesTrial` → 同步 bond layers →
    `OpenOfferWindow` + timeout/pick/refresh → 返回 before/after/windows/blocking/outcomes/round/at/hook[+ruleChecks]；
  - `RegistrySink` 把 `CompileDslMeta` 的强类型钩子表转成注册表/派发器认的 `Dictionary<string, object>`（Delegate 值）；
  - `RulesTrial` 四组夹具：shopBias（level 1 / 12 次免费刷新 / victoriaShip 成员与首阈值）、prepLoadout（baseId 为空回退 holder.id）、
    morphPairing（三件套 + PieceBonds）、unequip；最后把 `ps.BattleInput()` 合进 `scene.spec.players[0]`，
    `rules.morphPairing === 'plus'` 时把 spec 也标成 plus。
- 战斗侧 `operatorTrait` 装载（`public/js/battle/operatorTraits.js` 的 installOperatorTraits）：
  - `Battle` 持有逐场的表与 `TraitRouter`（原版挂在 Battle.prototype 的模块级 state 上；这里按场存，避免并发串包）；
  - `OperatorTraits.InstallOnUnit` 在 `SetupUnit` 末尾按 `full` + `op` + `mem.operatorTraitsInstalled` 三门匹配
    `charId` / `isGolden`，逐条 talent 走 `PrepareTalents`：`elementBurst` 注册 `battle.on('elementBurst')`（条件 / 1e-9 冷却 /
    deploySeq 重置），其余 `DslVocab.InstallTrigger`；
  - `TraitLayers.Next(resolve)` 让 `layers.amount` 在读取时解析值表达式；`DslVocab.RunActions` 认识预算体（含 bond 路由键）；
    `Battle.AddLayers` 先过 `TraitRouter.TryTake`（只改来源与 `plugin:<包>` 都匹配的那次）再落到 `AddLayersCore`。
  - 表的来源：`BattleOpts.operatorTraits`（`spec.js` 从 opts 取），必须在构造期就位 —— C# 的 `SetupUnit` 在构造函数里跑，
    原版在 `start()` 才装载，所以 `StudioTrial.RecordBattle` 与 `MatchCombat.NewBattle` 都在造战斗时传表。
- 应用侧的接线：`StudioTrial.Execute` 里保留了 `wizard.id` 补齐（runner 收到的是 `{ ...wizard, id }`）；`RecordBattle` 传
  `operatorTraits: TraitTable(raw)`（vanilla 的官方数据没有这张表，等价于「装完再跑」）。

### 验证

- `smoke-studio-trial` **44/44**：dummy / duel / wave / 草稿 / fx（含 fxAssets·renderRecords）/ bond / trait / item / rules
  全部应答体逐字节相同；四条演练（bond/trait/item/rules，rules 含 reference）逐字节通过。
- `smoke-studio-preview` **12/12**、`smoke-studio-validate-dsl` **30/30**（改动后复跑）。
- 全量回归 **74 套件 / 76 次运行**：`studio-fix` 在本轮因残留进程占文件报 10/18（单跑 **18/18** 通过，环境问题），
  其余全部 PASS；`[workshop]` C# 116 行 / JS 116 行逐行相同。

### 试玩进度

- 已移植：dummy / wave / duel、草稿路径、fxReplay、gameplayTrial（bond / item / trait / rules）。
- 还差：golden 场景（`tools/golden.mjs`）。

### 已知新缺口

- ~~真实对局的 `installPrepDsl`~~ —— 已在下一批（第 666 批）补上并加了 `smoke-prep-dsl`。

## 第 666 批：真实对局的 installPrepDsl（内容集备战规格）

### 本批做了什么

- `MatchPrepDsl.cs`（`server/match/host/entry.js` 的 `installPrepDsl` / `grantPrepDsl` 逐行移植）：
  - `Install(registry, data)`：`data.dsl`（`{ 插件 id: [规格…] }`）逐条 `MatchDslMeta.RegisterDslMeta` 注册，
    条目不是数组 / 规格不是对象就抛（原版让宿主起动失败）；返回 `spec.meta.key` 去重后的键表。
  - `Grant(match, keys)`：给每位玩家的 `effects` 补 `{ id: 'dsl:<key>', key, battle: false, hidden: true }`
    （已有同 key 的不重复加；`battle:false` 让引用不进战斗的 playerEffects）。
- `Lobby.StartMatch`：`roomData` 有 `dsl` 时先建这一局的注册表并安装（`opts.registry`），构造完 `MatchSession` 后补 grant；
  安装失败走原有的「开局失败」清理（关房 + 广播）。
- 与试玩路径一致：试玩自己显式注册 + push grant，所以两边现在走同一条语义。

### 验证

- 新套件 `tools/smoke-prep-dsl.mjs` **13/13**：同一台服务器、同一份数据上 A/B 两间单人房
  （`room.create` → `g.infoReady` → `g.band` 起草 → PREP R1），
  - vanilla 资金与 `meta` 模板插件（`roundStart` +1 资金、无 guard）房的资金恰好差 1 ——
    证明 `data.dsl` 进了这一局的注册表、grant 发给了玩家、roundStart 派发真的执行；
  - 顺带把「单人房没有 band 跳过」「INFO_CHECK 要 `g.infoReady`」这两步写进了套件。
- 相关套件：`room-content` 21/21、`offers` 16/16。
- 全量回归 **75 套件 / 77 次运行全过**（新套件已加入 `artifacts/regression.ps1`）；`[workshop]` C# 116 行 / JS 116 行逐行相同。

## 第 667 批：forge 输入层（zip / 目录规则 / 纯工具）

### 本批做了什么

- `ForgeImport.cs`（`server/plugins/forgeImport.js` 的输入层与纯工具层逐行移植，放在 Sim 侧便于对拍）：
  - `ForgeImportError` / `ForgeFiles`（有序文件表）/ `stableJson` / `forgeIdToPluginId` / `rangeOk` / `fit` /
    `fitPrefix` / `allocateIds`（含 `kits-` 脚本插件的命名与 `namespaceCollides` 约束）；
  - 名字与大小规则：`unsafeZipName` / `noteCase` / `assertNoPrefixClash` / `assertNameSet` / `assertSafeNames`；
  - zip：`findEocd` / `readZipEntries` / `inflateCapped`（DeflateStream 裸 deflate）/ `readUntrustedZip` / `stripWrapper`
    （ZIP64 / 加密 / 数据描述符 / 链接位 / 未知压缩 / CRC / 本地头一致性 / 大小写折叠 / 文件前缀冲突 / 穿越 / 绝对路径）；
  - JSON：`assertSafeKeys` / `readJsonBuf`（±1e9 安全窗口、危险键）；
  - 素材与文本：`lookup` / `destOf` / `takeMedia` / `setAt` / `textOf` / `sliceChars`（按码点）/ `scrubNotice` /
    `noticeDoc` / `touchNotice` / `acceptNotice` / `announcementFrom` / `creditsFrom` / `themeDrop`；
  - 其余纯函数：`semverOf` / `slug` / `namespaced` / `loadTableFile` / `asMap` / `sameJson` / `containsOversizedNumber` /
    `leafOps` / `finiteStats` / `numbersPastBound` / `skillBody` / `mergeOnto` / `oneDefaultSkill` / `skillDiffText` /
    `alignChessSkills` / `gridOf` / `formRank` / `formOrder`。
- 新对拍：`tools/dump-forge.mjs` 用**当前发行包**的 `forgeImport.js` 生成 `reference/parity/forge.dump.json`
  （`reference/app` 只有 sim/match 等子集，没有 plugins/）；`ForgeInputParity.cs` 比 `stableJson` / `forgeIdToPluginId` /
  15 个 zip 用例（正常 store+deflate、包装目录、重名、大小写冲突、前缀冲突、穿越、绝对路径、加密、数据描述符、链接位、
  未知压缩、CRC 不符、ZIP64、坏 EOCD、空字节）。
- 修了对拍基线的规范化：86 个 `tools/dump-*.mjs` 的 `canon` 现在像 `JSON.stringify` 一样**丢掉值为 undefined 的自有键**
  （此前按 `null` 写出：既是以前 deploy/lifecycle 一批「不一致」的来源，也会掩盖真实的 null/undefined 漂移）。

### 验证

- forge 输入层对拍 **17/17**（`PARITY` 里 `forge 输入层: 17 项`，无 FAIL forge）。
- 全量 `tools/parity.ps1` 重生成后仍报 **17 项** 既有漂移（`simdata.flattenBlackboard / spawnsFromTemplate`、
  `lifecycle.snapshot.meta`、`dsl`、`bands-meta`、`drag`、`vfxsystem.script.life`、`vfxwiring`、`packs`、
  `matchcombatstart.new.*`、`matchsession.ccrun:host`）—— 都是本批之前就存在、这次被更严格的规范化照出来的
  null/undefined 或字段差异，留给下一批「对拍清理」逐项修，不是 forge 引入的。
- `dotnet build src/Stronghold.Server` 通过；本批没有改动运行时路径（forge 路由还没接）。

## 第 668 批：forge 记录映射 / 目录读取 / 产品与报告输出

### 本批做了什么

- `ForgeImport.Records.cs`（`server/plugins/forgeRecords.js` 逐行移植）：
  - `RewriteForgeIds` —— 只在精确 id 字面量上改名；`file/name/desc/descRaw/effectDesc/effectDescRaw/note/flavor/key/effectKey/effectType`
    跳过，逗号分隔串逐段查表，`variants` 的键也改名；
  - `PlanForgeRecords` —— bonds / items / bands / effects / garrisons / tokens / traits 的新记录先声明再映射：
    物品授予特例（`custom_grant_item_on_acquire|sell` + `SERVER_GAIN|SERVER_CHESS_SOLD` + `bb.count 1..10` + `bbStr.item`
    → `SERVER_GAIN_EQUIP`）、未知 garrison `effectKey` / 乐队 base / 道具 buff / 特效 buff / 召唤物 stats+rangeGrid /
    盟约 thresholds 的拒绝文案、盟约的空描述性 effect、物品缺效果的补齐 effect、召唤物“要 kit”的提示、`additions` 合并表。
  - `ForgePlanCtx`（skip / assume 回调）与 `ForgeRecordsPlan`（records / ids / handled / additions）。
- `ForgeImport.Dir.cs`（`readUntrustedDir` 逐行移植）：根目录 lstat（不存在 / 非目录 → INPUT；符号链接 → ZIP）、
  递归走查（符号链接 / 非常规文件 / 硬链接 / 目录深度 > 32 / 条数 > 5000 / 单文件与合计 > 200 MiB / 名字规则）、
  打开后再核大小与链接数、`assertNoPrefixClash` + `stripWrapper`。Windows 用 `GetFileInformationByHandle`
  取链接数与是否目录；非 Windows 只核大小。
- `ForgeProducts.cs`（`forgeImport.js` 输出层逐行移植）：`manifestCommon` / `uiHtml` / `readme` /
  `buildProducts`（content / cosmetic / script / ui / lang 五类产品的文件与清单、产品 id 去重、notices 挂到主产品）/
  `scriptNote` / `droppedBlock` / `reportMarkdown` / `publicReport` / `contentLeavesBad` /
  `removeSpineValue` / `pruneEmptyObjects`。`JsJson.StringifyIndent` 新增（`JSON.stringify(v,null,2)` 等价）。
- `I18nPacks.LanguageName`：Intl.DisplayNames 的自称固化（zh / zh-TW / en / ja / ko / fr / de / es / pt / it / ru / th / vi / id）。
- 说明：复制面板（`panel.copied`）与 `kits/` 的打包都要 acorn 静态扫描；本移植没有 JS 解析器，
  计划层按原版“acorn 不可用”的路径走（面板 `surfaces:['parse']`、kit 拒绝），`buildProducts` 的复制面板分支按不可达报错。

### 验证

- `tools/dump-forge.mjs` 扩到 **25 项**：原 17 项 + `rewriteForgeIds` 1 组 + `planForgeRecords` 1 组（17 种记录形态）
  + `readUntrustedDir` 6 个真实目录用例（普通 / 包装目录 / 硬链接 / 34 层嵌套 / 空目录 / 符号链接跳过）。
  规范化改成与其它 dump 相同的 IEEE 位十六进制（`canon` 的 number 分支）。
- `ForgeInputParity.cs` 相应扩了 `rewrite` / `records` / `dir` 三类；`PARITY` 里 `forge 输入层: 25 项`，
  **无 FAIL forge**，仍只剩 17 项既有漂移。
- `dotnet build src/Stronghold.Server` 通过。本批仍未接 forge 路由；产品/报告的逐字节对拍要等端到端 `smoke-forge`
  （那一步同时覆盖 `buildProducts` / `reportMarkdown` / `publicReport`）。

## 第 669 批：forge 计划层 planForgeImport（逐字节对拍 3/3）

### 本批做了什么

- `ForgeImport.Plan.cs` / `.Plan.Pack.cs` / `.Plan.Units.cs` / `.Plan.Chess.cs` / `.Plan.Tail.cs`：把
  `planForgeImport`（forgeImport.js 1085–2768 行）整段移植成 `Planner`（partial 嵌套类，字段对应原版局部变量）：
  - 包级：pack.json、id / 版本 / 名字 / 描述 / 作者 / 许可、notices、dependencies / conflicts、behaviour、
    顶层未知字段、art（chars / enemies / tokens / 扁平表 / bondIcons / itemIcons）、voices / voiceLangs / skins、art.audio；
  - 官方表 `table()` 缓存、`deriveChar`（officialUnitBuilder 尚未移植：保持原版「表不可用」的报错形态）、
    `patchRecord`（逐叶子补丁、盟约成员增删、技能对齐、bbStr 盟约记号、talents/talentsBase 明确不整块替换）；
  - 官方技能索引 / `bindOfficial`、紧凑技能 / 特性 / 天赋清洗、`mapOperator`、`chessUnit` / `mapChessPair` /
    `mapChessRecords`、内容表循环（只认 overrides 补丁；新记录只自动导入敌人 / 干员 / 成对棋子）、
    盟约成员合成、技能 id → 记录 id 的 `rewriteForgeIds`；
  - kits/（没有 acorn：按原版 parse 不可用逐条拒绝，不产出脚本产品）、i18n、client.panels / theme.vars、
    未引用文件与散落音轨、素材改名、`readAssetOverlay` 试算、fx.silentPhases、roles 与 meta 全字段。
- 修了 `leafOps` 的一个真实移植 bug：`path.Select(JsStr)` 选中了带可选 `max` 参数的委托，把每个路径串按**下标**截断
  （`["bb","base_def"]` → `["","b"]`）。改成 `path.Select(x => JsStr(x))`。
- `I18nPacks.LanguageName` 固化；`JsJson.StringifyIndent`（`JSON.stringify(v,null,2)`）。

### 验证

- 新 `tools/dump-forgeplan.mjs`：用发行包对 `test/fixtures/forge` 的 numbers / skin / mixed 三个包跑
  `planForgeImport(files, { dataDir, vanilla:null, scripts:false, parse:null })`，输出 meta（media 用 sha256）+ roles；
  `ForgeInputParity` 新增 `plan` 分支（C# 走 `ReadUntrustedDir` + `PlanForgeImport`），`parity.ps1` 末尾加 dump-forgeplan。
- `forge 计划层 3/3` 逐字节相同（numbers / skin / mixed，含 patches、operators、skipped、assumed、manualReasons、
  panels、translations、media）；forge 输入层仍 25/25；全量 `PARITY FAIL 17`（既有漂移，未新增）。
- `dotnet build src/Stronghold.Server` 通过。forge 路由仍未接；下一步是 `importForge` 写盘流程 + 两条路由 + `smoke-forge`。

## 第 670 批：forge 导入流程 + 两条路由 + smoke-forge

### 本批做了什么

- `StudioForge.cs`（`stage/index.js` 的 forge 路由 + `importForge(source, opts)` 逐行移植）：
  - `forgeUpload`：`{ zip: base64 }` / `{ files: [{ name, data }] }`，空包 / 无包 / 同名 / 超 200 MB 的错误文案与状态；
  - `ForgeRun`：plan → `allocateIds` → `buildProducts` → 暂存目录 `writeTree` → 每个产品 `pack` + 严格检查
    （content 只取 content set 的**第一处**问题，与原版 `set.problems[0]` 同码同文）→ 写 `IMPORT-REPORT.md`
    （script 主产品再 pack 一次）→ 逐个 `Directory.Move` 提交，失败只回滚本次创建的目录；
  - 安全码（INPUT / ZIP / JSON / ID / EXISTS）由路由转 HTTP 400，检查失败留在报告里（HTTP 200）。
- `StudioPack.PackDir(dir)`：把 `plugin.lock.json` 写进暂存目录本身（原 `Pack` 写的是 `_files` 下的线上目录）。
- `StudioGameplayCheck.FirstContentSetProblem`：未进注册表的候选目录只返回第一处 content set 问题。
- `Studio` 改为 `partial`；`POST /studio/api/forge/preview|import` 接进 `ApiAsync`，应答 `{ report, plugins }`。
- 修 `PublicReport` 的 `products` 类型（`List<Dictionary>` → `List<object>`，否则路由侧映射成空数组）、
  `needsManualAdaptation` / `partial` 改为按数组长度判断（`Truthy([])` 与原版 `!![].length` 不同）；
  `ReportMarkdown` 的空行逐字对齐原版模板。

### 验证

- 新 `tools/smoke-forge.mjs`（已加入 `artifacts/regression.ps1` 的自起服务列表）：两份同样的临时 app，
  numbers / skin / mixed 三个 fixture：
  - preview / import 的报告（含 markdown）归一化后逐字节相同；
  - import 写出的 `plugins/<id>` 文件表与 sha256 逐字节相同（mixed 4 个产品）；
  - 重复导入、空文件表、无包、同名条目、坏 zip 的状态与错误体相同。
  **17/17 通过**。
- 已知差异（smoke 里明确排除并单独比对面板行）：面板脚本 `#module` 行依赖 acorn 的静态扫描——原版报
  `import:node:fs / no-mount` 等具体接口，C# 按原版「acorn 不可用」报 `surfaces:['parse']`；两边的面板行集合仍要求一致。
  `dropUnreadableModels`（Spine 片段）与 `openValidationView` 里的 visual set 复核尚未移植，外观侧目前由
  `checkPluginFolder` 覆盖（内容集用第一处问题对齐）。
- 全量回归已后台启动；结果见下一批开头。

### 回归结果（第 670 批）

- 全量回归 **76 套件全过**（含新 `forge` 17/17、`studio-trial` 44/44、`studio-pack` / `studio-preview` / `studio-zip` / `workshop-routes` / `report` 等）。
- `node artifacts/check-workshop.mjs`：C# 116 行 / JS 116 行逐行相同。
- 对拍：forge 输入层 25/25、计划层 3/3，全量仍只报 17 项既有漂移。
- `dotnet build src/Stronghold.Server` 通过；`node tools/smoke-forge.mjs` 17/17。

## 第 671 批：forge 的 dropUnreadableModels（坏 Spine 骨架）

### 本批做了什么

- `StudioForge.ForgeDropUnreadableModels`（原工程 forgeImport.js 3129–3161）：外观产品写盘后，按 pack 的方式逐个读
  Spine 模型（atlas `SpineAtlas.Info` → regions → `SpineSkel.Parse`）；读不了 / 没有动画 → 只把这个模型从 `assets.json`
  删掉（`removeSpineValue` + `pruneEmptyObjects`）并写回，报告里追加一条 skipped（原因文本与 pack 的诊断一致：
  `...: the skeleton has no animations` / `...: not a Spine 3.8 skeleton the client can read (...)`）；其余照常导入。
- 仅外观类产品在 `PackDir` 之前跑这一步（与原版顺序一致）。

### 验证

- `tools/smoke-forge.mjs` 加第 18 项：一个「有效头像 + 坏 skel/atlas」的外观包；两边都只丢掉 `files/chars/bad.skel`、
  写出的其余插件文件（`IMPORT-REPORT.md` 除外）逐字节相同。**18/18 通过**。
- 报告里这条 skipped 的原因文本可能随解析器不同（smoke 只比丢掉的行为与文件表），记作已知文案差异。

## 第 672 批：officialUnitBuilder / localOfficialUnits（forge 官方派生）

### 本批做了什么

- `OfficialUnitBuilder.cs`（原工程 server/plugins/officialUnitBuilder.js 全文）：
  文本/黑板助手（unescapeNewlines / stripRich / richRaw / cleanNum / flattenBB / formatValue / resolvePlaceholders / textPair / naturalCmp）、
  练度与潜能（interpolateAttrs / withPotential / statsFrom / immunitiesOf / unlocked / bestCandidate）、
  技能与触发（buildSkill / resolveTrigger / activeAttackGrid / strictlyContains；`autoChessData.skillTriggerDataList`
  是**数组**，按 Object.values 取）、模组/特性/天赋（splitModuleParts / applyModuleTraitParts / traitRecord / moduleAttr /
  baseTalentList / moduleTalentChanges / mergeTalentChanges）、战斗分类（classifyAttack）、unit 头与形态
  （buildUnitHead / buildUnitForm / placeOnRangedOf）与 `deriveOfficialUnit`（全潜能、调用方练度、不选模组）。
- `OfficialUnits.cs`：`localOfficialUnits(dataDir)` 读 `../.cache/gamedata/excel` 的 character/skill/range/uniequip/battle_equip/
  activity_table（ac = autoChessData），version = `sha256:` + 各文件 sha256 以换行拼接再 sha256；缺表报
  `Local official character/skill/range tables unavailable: ENOENT`，闭包只加载一次。
- `Planner.DeriveCharInit` 接上 `Stronghold.Sim.OfficialUnits.LocalOfficialUnits(opts.DataDir)`（删除「未移植」报错）；
  `DeriveChar` 的 importedData 行（version / tier / 全潜能）随之与原版一致。
- 新 `tools/dump-forgeunit.mjs`（12 项：银灰 6/1/7、凯尔希、麦哲伦、菲亚梅塔、玛恩纳、陈、角峰、阿米娅、缺角色、缺表）；
  `ForgeInputParity` 加 `unit` 分支（同一 dataDir 复用一个 loader）；`parity.ps1` 加 dump-forgeunit。
  控制台按行截断，unit 不一致时把首个差异窗口写到 `artifacts/forgeunit-diff.txt`。
- `tools/dump-forgeplan.mjs` 加 `reference/fixtures/forge-official-pack`（tier 6 的 `char_456_ash` 成对棋子；该干员不在本安装），
  计划的 importedData / skipped / markdown 都走本地官方表。

### 验证

- 对拍：forge 输入层 25/25、计划层 4/4（含官方派生包）、官方 unit 12/12；全量仍只报 17 项既有漂移。
- `dotnet build src/Stronghold.Sim` / `src/Stronghold.Server` 通过；`node tools/smoke-forge.mjs` 18/18。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）；`node artifacts/check-workshop.mjs`：C# 116 行 / JS 116 行逐行相同。

### 已知缺口（不变）

- 面板脚本 `#module` 行的 acorn 静态扫描仍是已知差异（C# 走「parse 不可用」）。
- `openValidationView` 的 visual set 复核（forgeImport.js 3270–3287）未移植：外观仍由 checkPluginFolder 覆盖，数据内容集取第一处问题。

## 第 673 批：forge 的 openValidationView（visual set / content set 复核）

### 本批做了什么

- `PackIndex.Scan(...)` 加 `pluginDirs`：给 forge 的「验证视图」用——按顺序读多个插件目录（安装的 + 暂存的），
  同名先到先得，只接含 `plugin.json` 的目录（与 JS `take()` 一致），不建 junction 临时目录；packs / public / data 仍用安装目录。
- `PackIndex.ResolveVisualSet(ids, scope)`：`server/plugins/visualSet.js` 的 `resolve`（108–142）——usable 判据、requires 闭包、
  体积上限、app warning + merge ops warnings（截到 limits.warnings）、`vs`、plugins 表；返回 `{ok,set}` / `{ok:false,error,detail}`。
- `ContentSetBuilder.WithRegistry(registry)`：同一安装（原生内容、data/、版本）换注册表面；`StudioGameplayCheck.BuildContentSetFor`
  在视图上整份 `Build([id])`（默认非 checkDataOnly）。
- `StudioForge`：整批产品写完后、没有 folder 检查问题时建验证视图（`_pluginsDir` + stage）：外观产品按 manifest.scope 选
  room/personal 调 `ResolveVisualSet`（error 或 warnings>0 → PLUGIN_INVALID，文案同原版 `<id>: visual set …`），
  内容产品整份 buildContentSet（第一处 problem 的 code 当 issue code、warnings>0 也判失败；组合抛错按 `buildContentSet`
  的 catch 写成 PLUGIN_CONTENT_FORMAT）。删掉旧的「内容集只取第一处问题」路径。
- `tools/smoke-forge.mjs` 加第 19 项：导入的外观产品依赖一个已装、app 范围不兼容的外观插件（把 _template/cosmetic 拷进
  两个临时 app 并改 app 范围），两边都以 `visual set 0 problems, 1 warnings` 失败且报告逐字节相同。

### 验证

- `node tools/smoke-forge.mjs`：19/19（含新的 visual set 复核项）。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）；`node artifacts/check-workshop.mjs`：C# 116 行 / JS 116 行逐行相同。
- 对拍：forge 输入层 25/25、计划层 4/4、官方 unit 12/12；全量仍只报 17 项既有漂移。
- 已知差异：验证视图用多目录扫描代替 junction（可观察结果相同）；面板 `#module` 的 acorn 扫描仍未移植。

## 第 674 批：forge 的官方表补齐（ensureOfficialTables）

### 本批做了什么

- 新 `src/Stronghold.Server/OfficialTables.cs`：移植 `tools/assets/official-tables.mjs` 的 `ensureOfficialTables`——六张表的
  名称 / MB 估计 / 体积上限 / 形状校验；已有文件只读（等同 `cachedJson` 的 offline 分支：读、体积、JSON、形状，错误包成
  `--offline: cached index <path> is missing or corrupt (…); run once online`）；缺失且非离线时按 direct → jsDelivr 下载
  （每地址 3 次、500 ms×次数退避、404/410 不重试、上限、形状校验、临时文件 + rename 落盘）；按 root 串行；`character_table`
  里找不到任一 charId 时提前停。返回 `{ lines, failures }`。已知差异：`SP_ASSET_SOURCE=mirror` 的前缀代理未接（只走 direct + jsDelivr）。
- `StudioForge`：`meta.officialNeeded` 非空时调用它（离线位取 `body.offline`），重新计划，`meta.officialTables = lines`；
  失败时给 `skipped` 里含 `tables unavailable` 的 **en** 文案追加 ` Download unavailable: …`（顺序与原版一致：先重计划、后追加）。
- 顺带修 `ForgeRun` 空内容分支的 `manual` 判断：原来用 `ForgeTruthy(list)`（空数组也真）→ 总走「需要人工适配」；
  改为按 `manualPanels` / `manualReasons` 的条数，与原版 `.length` 一致（新增 smoke 用例暴露）。
- `tools/smoke-forge.mjs` 加第 20 项：两个临时 app 都没有 `.cache`，导入点名 `char_456_ash` 的成对棋子（`offline: true`）——
  两边都先报 `[official tables] Download refused (offline/no-network): …` 与 `… Unavailable; keeping local fallback: …` 两行、
  skipped 的 en 都带 ` Download unavailable: …`；把两份 app 根路径抹成 `<app>` 后报告逐字节相同。

### 验证

- `node tools/smoke-forge.mjs`：20/20。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 对拍：forge 输入层 25/25、计划层 4/4、官方 unit 12/12；全量仍只报 17 项既有漂移。
- 在线下载路径没有放进回归（会把 GitHub 流量带进测试）；离线 / 缺表的报告面已由 smoke 逐字节覆盖。

## 第 675 批：对拍漂移清理（undefined vs null 的对象形状）

### 本批做了什么

- `SimData.FlattenBlackboard`：黑板项没有 `value` 且不用 valueStr 时，JS 的值是 `undefined`（序列化后整条丢掉）；C# 不再写 `null`。
- `SimData.SpawnsFromTemplate`：`mods` / `tag` / `bounty` / `sourcePlayerId` 按原版 `?? undefined` / 直接取属性的语义，
  缺省就不写这一格（waves 分支的 `mods` / `tag` 同样）。
- `I18nPacks.LangFields`：只有原始清单**有** `base` 且值为 null / 字符串时才写这一格（`{base:5}` 这类在原版是 undefined）；
  `Packs.PackIndexEntry` 随之保留显式 `base:null`（原版 `manifest.base !== undefined`）。
- `Packs.LangMetaOf`：`strings` 只在有限数时写；`ui` / `uiOverlay` / `dataUrl` / `dataOverlayUrl` / `packId`
  只在该格存在时写（原版 `e.files?.ui` / `e.id` 的 undefined）。
- `Manifests.Plugin`：清单 `id` 缺失时不写这一格（原版是 undefined）；`PLUGIN_ID` / `PLUGIN_ID_MISMATCH` 的 `params.id` 同样。
- 对拍工具的规范化补齐：`dump-i18npacks` / `dump-packs` / `dump-packmanifest` / `dump-pluginmanifest` 的 canon
  也丢掉值为 undefined 的自有键（与第 667 批 86 个 dump 同一条规则），并重生成四个基线。
- `VfxSystemParity` 的 warmq 行：`tries` 只在有值时写（原版 undefined）。

### 验证

- 对拍：17 项既有漂移 → **9 项**（`lifecycle.snapshot.meta`、`dsl`、`bands-meta`×2、`drag`、`vfxwiring`、
  `matchcombatstart.new.*`×2、`matchsession.ccrun:host`）；forge 输入层 25/25、计划层 4/4、官方 unit 12/12 不变。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）。

## 第 676 批：对拍漂移清零（undefined / null 的对象形状）

### 本批做了什么

- `DslParity.HitStatusSnap`：`duration` 缺省（C# 用 0 表示）时整条键消失（原版是 undefined）。
- `ContentBandsMeta.DupSpec`：没有 `mods` 字典时不再写 `mods:null`（原版 `s.mods ? {...} : undefined`）；
  `DuckReplace` 里删 `slot` 前先 TryGetValue。
- `Drag.SetHoverTile`：`idx` 只在非 board 的槽位写（原版 undefined 丢键）。
- `VfxWiringParity`：`mem` 只在带 memCalls 的用例写。
- `Battle.SnapshotAll` / `FieldMeta`：`fieldId` / `stageId` 为 null 时不写（原版 `this.fieldId` 是 undefined）；
  有值时仍保持在第一位（试玩按字节比较，键序有语义）。
- `MatchCombat.NewBattle`：`operatorTraits` 只在表非空时进 opts（原版装的是模块级注册表，不在 opts 上留键）。
- `MatchSessionParity`：`ccrun:host` 的 leak 条目补 `boss:null`（matchsession dump 的 canon 把 undefined 印成 null）。

### 验证

- 对拍：9 项既有漂移 → **0**（`PARITY OK`）；forge 输入层 25/25、计划层 4/4、官方 unit 12/12 不变。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件全过**（`studio-trial` 的 9 项失败由第 677 批的键序修正收掉）。

## 第 677 批：工坊试玩的 golden 场景（roster / bonds / standins）+ effects / tuning 装载

### 本批做了什么

- 新 `src/Stronghold.Sim/Sim/Studio/GoldenScenarios.cs`：`tools/golden.mjs` 的**场景生成**部分（试玩的
  `golden:<family>:<id>` 只用到 `scenariosOf`）——数据视图（CHESS / VISIBLE / STAGES / BANDS / EQUIPS / BOSSES /
  EXTRA_ENEMIES / BATTLE_CARDS / MAP_CARDS）、`variantsOf` / `cursor` / `pathTraffic` / `layout`（含可放置召唤物）/
  `bondsOf` / `normalWave` / `playerInput` / `cardRef` / `extraSpawns`，以及三族生成器：
  - roster（49 场）：每个可见棋子 × 每种技能/模组配置，按变体轮 → 强度带 → id 稳定排序，每场最多 12 个不同棋子；
    每三场取一张模拟战场演变卡（deviceOverrides）；每个非首领敌人再进一场 pass-0 与一场 later 的额外出怪；
  - bonds（46 场）：每条盟约在阈值（layers 1）与最高阶（layers 999）各一场，助力 / 调和 / 补位填充照原版；
  - standins（10 场）：每个带补位的 NORMAL 棋子按替身出场，每场另加 8 个地面敌人。
  `scenariosOf` 的 `fast` 标记也照原版补上（生成端逐字节对拍）。
- 新 `tools/dump-golden.mjs`（105 条 check）+ `GoldenParity.cs`；`parity.ps1` 末尾加 dump；基线
  `reference/parity/golden.dump.json`。
- `StudioTrial.TrialScenario` 接上 `golden:`：按原版取 `tools/golden.mjs` 的 ROOT 读官方 `data/*.json`
  （tools 目录是链接时解析到真实路径，与 Node 的 ESM 解析一致），`buildBattleSpec({...sc, battleId, fieldId:
  'studio-trial', content:'full'})`，`cap = min(sc.cap || sc.timeLimit || 200, 240)`。
- `Lobby.LoadData` 补 `effects` / `tuning`：原版 `loadData(dir)` 是读整个 `data/*.json`，机变卡 / 策略卡的效果文本
  与结算评语覆盖之前一直缺席（ChoiceOverlay / MatchGameData.tuning 读不到）。
- `Battle.SnapshotAll` 的 `fieldId` 键序修回第一位（第 676 批把它移到了末尾，试玩按字节比较会失败）。
- `tools/smoke-studio-trial.mjs` 加 golden roster-001 整链路用例。

### 验证

- 对拍：`golden 场景 105 项`逐字节相同（roster 49 / bonds 46 / standins 10）；全量 `PARITY OK`，无既有漂移。
- `node tools/smoke-studio-trial.mjs`：**46/46**（含 golden roster-001：场景 → spec → 整场 Battle 快照 / 事件 / 结果逐字节相同）。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）。

### 已知缺口

- golden 的 `fields` / `diy` 两族未移植（试玩选到它们仍答 400）。
- `bond-*` / `standin-*` 的试玩在**战斗模拟**阶段与 JS 有漂移（场景与 spec 已逐字节相同，差异出现在帧/事件里，
  例如同一 tick 少一次 20 点物理伤害、某个单位血量差 155）——属于既有的引擎缺口，留给下一批按最小场景定位；
  套件只把 roster 整链路钉住。

## 第 678 批：golden 的 fields / diy + JS 数字指数写法

### 本批做了什么

- `GoldenScenarios` 补齐两族：
  - fields（22 场）：每个首领的 pair / solo 两个模板（首领 / 隐藏首领回合、boss 池血量、双半场队伍与
    `lpForBoss: 60`、`enemyScale` 旗标、`timeLimit: Infinity` / `cap: 200`），以及 1 / 2 名帮手的联防
    （真实波次里抽漏怪、只召唤的敌种、悬赏，帮手棋盘带 carryState）；
  - diy（140 场）：`diyConfigs`（每个 owned 6★ 自选套件 × 形态 × 技能/模组，再按 `KITTED_CHARS` 收预备干员与
    补位套件原型）、`diyLayout`（类别读合成记录、不召唤）、每 12 个一场，独立 `pass` 标（首场 = 0）。
- `Kits.OperatorKitIds`：自选 operator kits 的注册顺序（`Object.keys(OPERATOR_KITS)` 的文件顺序），
  `KITTED_CHARS` = 8 个预备干员 + 9 个补位套件 + operator kits。
- `tools/dump-golden.mjs` 扩到五族：**267 条 check**（roster 49 / bonds 46 / standins 10 / fields 22 / diy 140），
  `PARITY OK`。
- `Wire` 的 double / float 写出改成 JS `Number#toString` 的指数写法：小写 `e`、指数去掉前导零
  （`4.547473508864641e-13`）。此前 .NET 写 `E-13`，首领试玩的整场字节比较在这里断开。
- `smoke-studio-trial` 加 golden 的 roster / boss / 自选编队三条整链路用例（**50/50**）。

### 验证

- 对拍：`golden 场景 267 项`逐字节相同；全量 `PARITY OK`。
- `node tools/smoke-studio-trial.mjs`：**50/50**（roster-001 / boss-boss_1-pair / diy-001 的整场 Battle 快照、事件、
  结果均与 JS 逐字节相同）。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）。

### 已知缺口（下一批）

- golden 五族的生成与 spec 已全部逐字节相同；`bonds` / `standins` 两族的**整场战斗**仍有引擎漂移：
  - standin-01：t≈59 一次 `atk 7→16` 之后 JS 有两次 20 点物理伤害、C# 只有一次（目标血量差 20）；
  - bond-visiShip-high：t≈36 某单位血量 JS 1849 / C# 1694（差 155）。
  两例的场景与 spec 相同，需按最小场景定位对应的技能 / 元素机制。

## 第 679 批：补位 Misery 的双击天赋（hitsFn 委托签名）

### 本批做了什么

- `TierStandin.Misery`（char_615_acspec 补位套件）：`trait.hitsFn` 原来写成了 **2 参数**的
  `Func<IAiBattle, Unit, double>`，而 `Professions` 读的是 3 参数的 `Func<IAiBattle, Unit, AttackInfo, double>`；
  `as` 转换静默得到 null，天赋 1「二象命末」的双击在 C# 里从未生效。改成 3 参数签名后，
  standin-01 的首次字节差异从 t≈12（第一次概率双击）推到 t≈41.6。
- 其它 kit 的 `hitsFn` 都是 3 参数；这是唯一一处 2 参数写法（已全库核对）。

### 验证

- 对拍：`PARITY OK`（golden 267 项不变；本改动不影响 dump 的 canon 面）。
- `node tools/smoke-studio-trial.mjs`：50/50（roster-001 / boss-boss_1-pair / diy-001 整场逐字节相同）。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件全过**（artifacts/regression/SUMMARY.txt）。

### 余下的两处战斗漂移（已缩到具体现象）

- `bond-visiShip-high`：4 号单位（chess_char_4_19_b，焰尾）在 JS 里 t=33/34/35 每秒吃 `155 arts + 8 neural`，
  C# 多出一跳（t=36 仍结算一次），t=36 血量 1849 vs 1694。指向某个持续伤害状态的到期 tick 边界（3 跳 vs 4 跳）。
- `standin-01`：修完双击后，首个差异在 t≈41.6：4 号单位（chess_char_3_18_a，Sharp 补位）JS 2638 满血、C# 2117，
  是另一处治疗 / 受击差（与 Misery 无关）。

## 第 680 批：伤害管线补上 makeDamageInfo 的 canDodge 默认（两处战斗漂移同源）

### 本批做了什么

- **根因**：原实现 `damage.js` 的 `dealDamage` 会用 `makeDamageInfo` 补默认 `canDodge = (type === 'phys' || type === 'arts')`；
  C# 里所有**直接 `new DamageInfo { ... }`** 的调用点（玩家普攻 / 溅射 / 连击、敌人普攻等）都没给 `canDodge`，
  字段默认 `false`，于是这些命中在 C# 里**从不进入闪避判定**：既不消耗 RNG 抽数，也不会被 22% / 60% 闪避。
- `DamageInfo.canDodge` 改成属性（`_canDodge` + `_canDodgeSet`）：显式赋值照旧；`DealDamage` 开头对未显式设置的
  伤害按 type 补默认（phys/arts 可闪避）。与 JS 的 `makeDamageInfo` 逐条对应。
- 统一 `dodge` 钩子的上下文形状：引擎早已 emit `DodgeCtx`，但 `Tier4c`（焰尾 S1/S3）、`Tier5a`、
  `OpKits` 两处 kit 闪避仍 emit `Dictionary`，`Tier4c` 的天赋 1（前锋剑术）读取时也按字典强转 —— 闪避一旦真的发生
  就抛 `InvalidCastException`（`hook:dodge`）。全部改为 `DodgeCtx`（读/写两侧一致）。

### 定位过程（真实链路）

- 临时给对拍程序加 `--trace <family>:<id>`（跑 golden 场景并逐 0.1 s 打印单位 / 敌人 / RNG 状态 / 事件），用完已删。
- `bond-visiShip-high`：逐 0.1 s 对比 `battle.rng.state()`，首个分歧在 **t=29.633**（JS 抽了 1 次、C# 没抽）：
  敌人 20 (`enemy_1433_dsbasi_2`) 对 4 号单位（焰尾，`dodgePhys=0.25`）的普攻。C# `HitCtx.dmg.canDodge=False`。
  修好后 RNG 状态 0–60 s 完全一致，t=36 的脉冲也按 JS 被闪避（`fx dodge`，血量 1848.22）。
- `standin-01` 的 t≈41.6 差异同源（同一条缺失的闪避判定），修后整场逐字节相同。

### 验证

- 对拍：`PARITY OK`（golden 267 项不变）。
- `node tools/smoke-studio-trial.mjs`：**54/54** —— 新增 `golden:bonds:bond-visiShip-high` 与
  `golden:standins:standin-01` 两条整链路用例，快照 / 事件 / 结果与 JS 逐字节相同。
- `node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 78 套件全过（artifacts/regression/SUMMARY.txt）。

### 备注

- golden 五族（roster / bonds / fields / standins / diy）的整场战斗现在都在 smoke 判据里（roster / boss / diy / bond / standin）。

## 第 681 批：文件夹检查接上干员特性 DSL 的内容集分枝

### 本批做了什么

- `StudioCheck`（`server/plugins/pack.js checkPluginFolder`）补上原先的 `TODO(port)`：
  `operators.some(hasOperatorTrait)` 时，像原版一样跑一次 `buildContentSet({ checkDataOnly: true })` 并把它的 problems
  并入文件夹检查。
  - 依赖解析用「被检查文件夹旁边的兄弟目录」建一个临时 `PackIndex`（`Scan(..., pluginDirs: [parent])`），
    与原版 `registry.plugin(id) → readPluginFolder(sibling)` 对应；本插件用注册表已读好的 `Loaded` 顶替。
  - `ContentBuild.Problems`（`{code,path,message}`）按原版映射成 `list.Problem(code, message, { where: path, detail: message })`。
  - `Studio.AttachContentSets` 把内容集构造器也接到 `_check`（此前只接了 `_gameplay` / `_trial`）。
- 这条分枝是文件夹检查里唯一会校验「特性 DSL 引用的记录是否存在」「依赖插件是否可读」的地方；此前这类插件在
  C# 的安装态 / 草稿 / forge 检查里永远显示为通过。

### 验证

- `tools/smoke-studio-state.mjs` 加两组内容插件夹具：`demo`（干员特性 DSL 引用缺失物品 → `PLUGIN_DATA_REFERENCE`
  "existing item required"）与 `trait-dep`（声明该物品的兄弟插件）。两边 `GET /studio/api/plugins/<id>` 逐字节相同，
  **14/14 PASS**。
- 对拍：`PARITY OK`；`node tools/smoke-forge.mjs`：20/20；`node artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归 **78 套件 / 78 次运行全过**（含 studio-state 14/14、studio-trial 54/54）。

## 第 682 批：golden 整场战斗摘要对拍（standins 转绿）+ typed hook 的 stopPropagation

### 本批做了什么

- 新增 `tools/dump-golden-digest.mjs`：对 golden 的 `bonds`(46) + `standins`(10) 两族逐场景跑 `runScenario(sc)`，
  摘掉逐秒快照哈希链 `snaps` 后写成 `reference/parity/goldendigest.dump.json`（56 check）。
- 新增 `src/Stronghold.Sim.Parity/GoldenDigestParity.cs`：完整复算 `runBattle` 的摘要（结束时间 / ticks / 结果 /
  players / units / enemies / 23 个 hook 计数 / 客户端事件与 fx 计数 / rngDraws / errors），用统一 canon 逐值比较；
  `--goldendigest [family]` 可单独跑一族。默认对拍只接 **standins**（10 项全同）；bonds 族仍有既有羁绊效果漂移。
- 新对拍暴露并修掉一个 typed 上下文的钩子语义缺口：原版 `emit` 对**任意** ctx 检查 `ctx.stopPropagation`，
  C# 原来只看 `Dictionary` ctx。四套「诱引 / 烟雾 / 迷彩」命中削减套件（娜仁图亚、灵知、焰影苇草、补位 辅助）在
  命中钩子里 `d.cancel = true; ctx.stopPropagation = true`，C# 的 `HitCtx` 无处可写、`Emit` 也不认。
  现在 `HitCtx` 实现新接口 `IStoppableCtx`（`stopPropagation`），`Battle.Emit` 每条 handler 后同时检查 dict 与接口；
  四处 kit 都补上 `ctx.stopPropagation = true`。修后 standins 族 10/10 摘要全同（此前 6 个场景因多算 hit 而漂移）。

### 验证

- 对拍：`golden 战斗摘要: 10 项`、`PARITY OK`。
- `node tools/smoke-studio-trial.mjs`：54/54；`smoke-studio-state`：14/14；`smoke-forge`：20/20；workshop 116/116。
- 全量回归 **78 套件 / 78 次运行全过**（含 `studio-trial 54/54`、`studio-state 14/14`）。

### 已知缺口（下一批）

- bonds 族摘要 23/46 仍不同：多为羁绊战斗效果（fm 层数、伤害/攻速加成、特效计数）的量级漂移，
  例：`bond-arcaneShip-high` ticks 2048 vs 1928、`bond-egirShip-high` 70.2 s vs 119.0 s。用
  `dotnet run --project src/Stronghold.Sim.Parity -- <root> --goldendigest bonds` 单跑定位。

## 第 683 批：bonds 族摘要 23/46 → 3/46（技能/档案口径 + 数值类型 + mem 真值语义）

### 本批做了什么

- **技能 attack 覆盖补 `hitAllBlocked`**（`Ai.SetProfileField`）：JS 的 `effectiveProfile` 是逐键复制，C# 的
  `SetProfileField` 漏了这一项，导致「同时攻击阻挡的所有敌人」类技能（例：断崖 S3）在 C# 只打 1 个目标。
  同批补齐 `hitSleep / noHeal / healThrough / dollHitsFly / blockFree / rangeTiles / skipEnemy / fortress /
  blockFly / rangeAoe / splashOthersOnly`。
- **`funnelBodyHits` 缺省值**：JS 里未设置即 `undefined`（≠0 ⇒ 附带本体一击），C# `UnitProfile` /
  `Professions.ToProfile` 缺省 0，导致驭械术师（耶拉等）本体那一击被乘进 funnel 倍率而消失。
  缺省改为 1（显式 0 仍是“只有浮游单元”的口径）。
- **数值读取接受 int/long/float**（`SimData.Num` / `Json.Num` / `Json.Truthy`）：移植 kit 里常写 `"interval", 1`
  这类**整数字面量**，而 `SimData.Num` 只认 `double`，于是 `interval` 读成 0 ⇒ buff 的 onTick 每帧都跑。
  典型受害者：砾 S2 鼠群护盾每秒衰减变成每帧衰减，1 秒内护盾归零（kazimierzShip 场景里她因此被地形毒死）。
  补齐数值类型后，bonds 族从 14 个失败掉到 3 个。
- **`mem` 真值语义**（`mem.ContainsKey(...)` 而非取到的值）：JS 里 `unit.mem.x = null` 之后 `!unit.mem.x` 为真，
  C# 用 `ContainsKey` 会把「已消费」当成「仍存在」。
  - 耶拉释放浮游单元结束（`mem.kjeraRel = null`）后，`damaged` 钩子仍会抽寒冷概率（多 1 次 rngDraw）。
  - 伺夜狼群天赋 `vigilGift` / `vigilGiftOn`（三处）同样的判据。
  改成 `TryGetValue && value != null`。
- 顺带修掉断崖 S3 `onAttack` 边遍历 `allyUnits` / `blocking` 边造成伤害导致的
  `Collection was modified`（JS 是数组实时索引迭代，C# 改成索引循环）。

### 验证

- `--goldendigest bonds`：**43/46 全同**（剩 `bond-indomShip-high` / `bond-skillfulShip-high` / `bond-swiftShip-high`）。
- 对拍：`PARITY OK`（267 场景 spec + standins 摘要 10 项）。
- `node tools/smoke-studio-trial.mjs`：54/54；`smoke-forge`：20/20；`check-workshop.mjs`：116/116 逐行相同。
- 全量回归见下一行（后台 `artifacts/regression.ps1`）。

### 已知缺口（下一批）

- `bond-indomShip-high`：heal 钩子 3806 vs 3545（C# 多出大量小额回血），heal 总量 65662 vs 65747。
- `bond-skillfulShip-high`：`wake` fx 10 vs 3、status 124 vs 88、ticks 2368 vs 2226（某个“唤醒/蓄势”类效果触发面不同）。
- `bond-swiftShip-high`：rngDraws 265 vs 269、`charge` 18 vs 17、`splash` 4 vs 5、ticks 2958 vs 3002。

## 第 684 批：bonds 族摘要 3/46 → 45/46（UnitProfile 字段补全 + tier4 模组黑板 + file：属性判定）

### 本批做了什么

- **`Professions.ToProfile` 补齐 UnitProfile 字段**：`hitSleep / dollHitsFly / blockFree / splashHitsFly / fortressMeleeSplash`
  之前从不从 ResolveProfile 的扁平表读出来。`hitSleep` 是缇缇等「可以攻击沉睡目标」的单位必需项：
  缺失时她一睡住目标就失去目标、不再出手（skillfulShip-high 的 `wake` 10 vs 3、status/攻击数全线漂移由此而来）。
- **`KitShared4.ModuleBb4` 按 JS `!t.name` 判定**：JS 的隐藏模组天才是「name 为假值」（null / undefined / **空串** / 0），
  C# 只判 `name != null`，name 为空串的模组（如砾 4_25 的 `cetsyr:module` +8% ATK）被整块丢掉，
  连带诗人的生命回复光环（ATK×0.1）低 6%、indomShip-high 的 heal 钩子多 261 次。
- 结果：`--goldendigest bonds` 46 项中 **45 项逐值相同**（仅剩 `bond-swiftShip-high`）。

### 验证

- 对拍：`PARITY OK`（267 场景 spec + standins 摘要 10 项）。
- `node tools/smoke-studio-trial.mjs`：54/54；`smoke-forge`：20/20；`check-workshop.mjs`：116/116 逐行相同。
- 全量回归：见 `artifacts/regression-684.log`。

### 已知缺口（下一批）

- `bond-swiftShip-high`：首个分歧在 t≈19.4——歌蕾蒂娅对 `enemy_1422_lrsldr_2#16` 的普攻在 C# 晚 0.733 s
  （目标在 JS 于 19.43 进入射程、C# 20.17）。此前全部伤害逐值相同，`#16` 处于恐惧（fear）游走；
  末态 `rngDraws` 265 vs 269、`deaths` 26 vs 27。怀疑恐惧检查点/可达地块顺序或移动步进造成的位置微差，
  下一批用「恐惧 pick 事件序列」对拍定位（临时 instrument 已删）。

## 第 685 批：bonds 族摘要 46/46 全绿（位移坐标接受整数 Cell）+ 摘要接入默认对拍

### 本批做了什么

- **`Displacement.PointOf` 接受整数坐标**：JS 的 `Battle.push/pull` 只做 `fin(dir.x, 0)`（`Number()` 语义），
  而移植 kit 里野鬃 S2 传的是 `{x: unit.fwd.c, y: unit.fwd.r}` —— `Cell.c/r` 是 **int**，C# 的
  `PointOf` 却只认 `is double`，于是 `hasDir=false`，**方向力被当成径向力**（`ux = vx/d, uy = vy/d`），
  `keepDir` 的「背后目标仍沿攻击方向」分支也永远走不到。
  改为接受 double/int/long/float/decimal，并用 `fin` 取值。
- **`BattleUtil.Fin` 接受 int/long/float/decimal**（与 JS `fin` 的 `Number(v)` 一致）：位移/其它数值入口不再
  因为字面量是整数而退回默认值。
- 结果：`--goldendigest bonds` **46/46 逐值相同**（`GOLDEN DIGEST OK`）。
  根因链：野鬃在 t=14.2 把 `#16` 从 `(8.561,11.440)` 径向推成 `(9.440,11.247)`（应为沿方向推成 `(9.461,11.440)`）
  → 该敌整条巡逻轨迹整体滞后约 0.66 s → 歌蕾蒂娅在 20.17 才把它纳入射程（JS 19.43）→ 击杀/死亡数、
  `ticks`、`rngDraws`、fx 计数全线漂移。修正方向力后位置逐值相同，整场摘要自然一致。
- **整场摘要接入默认对拍**：`Program` 的 `CompareGoldenDigest` 由 `onlyFamily="standins"` 改为全跑，
  默认 `PARITY OK` 现在包含 **56 项**摘要（bonds 46 + standins 10）。

### 验证

- 对拍：`PARITY OK`（267 场景 spec + golden 战斗摘要 **56** 项）。
- `node tools/smoke-studio-trial.mjs`：**54/54 PASS**。
- `node tools/smoke-forge.mjs`：**20/20 通过**。
- `node artifacts/check-workshop.mjs`：**116/116 逐行相同**。
- 全量回归：**78/78 套件全过**（`artifacts/regression-685.log`；`packs` 首跑在临时目录清理处 EPERM 崩了，单跑 12/12 通过，与 684 批同一种抖动）。

### 已知缺口（下一批）

- bonds 族已无整场摘要缺口；后续可继续把 `snaps`（逐秒快照哈希链）接入对拍，扩大覆盖面。

## 第 686 批：工坊脚本插件的 C# 原生 mod 契约（ISimMod + 加载器 + 房间接线）

### 本批做了什么

- **契约**（`src/Stronghold.Sim/Sim/Mods/SimMod.cs`）：`ISimMod.Register(SimModContext)` 对应 JS 脚本插件的
  `export default setup(sp)`；`ctx.RegisterKit(id, builder)` 对应 `sp.kits.register`（重复 id 在装配期抛
  `PLUGIN_SCRIPT_CONFLICT`）；`SimModKit` 是 `sp.kit` 的同名 façade（num / talentBb / moduleBb / traitBb /
  statBuff / toggleBuff / enemiesInGrid / enemiesInRange / onHitBy … 全部转发到已移植 helper）。
- **加载器**（`src/Stronghold.Server/NativeMods.cs`）：原生 mod 包住在 **`<app>/mods/<pluginId>/`**
  （`.dll` 不进 `plugins/`，插件目录的文件类型白名单与 JS 保持一致）；`mod.json` 可点名 `entry`，缺省扫目录里的
  dll；dll 必须被 `mods/<id>/mod.lock.json` 的 `files` 逐字节 sha256 覆盖；每个插件一个可卸载
  `AssemblyLoadContext`，`Stronghold.Sim` 从默认上下文解析；实例化全部 `ISimMod` 并收集 kit。
  `--native-mod-selftest <mod dir>` 只加载并打印登记的 kit。
- **信任**：沿用原版语义（`SP_PLUGIN_SCRIPTS=trusted` + 本地监听 + `plugins/config.json` 的 pin）；
  `PackIndex.ApplyTrust` 放行后才加载，日志 `[plugins] scripts:` 行会打 `native mod (N kits)` / 拒绝理由。
- **房间接线**：`Lobby.ResolveRoomContent` 不再一律拒绝 script/trusted —— 有原生 mod 且加载成功才放行，
  两个插件抢同一 kit id 在装配期失败；kit 合并进房间，开战时 `opts["workshopKits"]` → `MatchBattleOpts`
  复制成 `opts["kits"]`，与内建 kit 走同一条 `Content.KitOf(def, injected)` 解析（含每房隔离）。
- **作者试玩**（`StudioTrial`）：脚本类插件在临时检查里恒为 `disabled`（信任闸门只在开服扫描时跑），试玩是
  作者本地自检 —— 只要原生 mod 能加载就允许跑；`RecordBattle` 把该插件的 kit 注入 `opts["kits"]`。
- **样例与冒烟**：`tools/native-mod-demo/`（把官方 `_template/script/sim/index.js` 原样写成 C#，部署时 `+25 atkFlat
  / +777 hpFlat`）；`tools/smoke-native-mod.mjs` 覆盖「编译 → 锁覆盖 → 登记 kit」「dll 改一字节 → MOD_LOCK 拒绝」
  以及**端到端试玩**（模板守御 normal maxHp 2000 → 战场快照 2777，证明 kit 真的改写了战斗），并加入
  `artifacts/regression.ps1` 的套件表。

### 验证

- 对拍：`PARITY OK`（267 场景 + golden 摘要 56 项）。
- `node tools/smoke-native-mod.mjs`：**4/4 通过**（含端到端 maxHp 2777）。
- `node tools/smoke-studio-trial.mjs`：**54/54 PASS**；`smoke-forge`：**20/20**；`check-workshop.mjs`：**116/116 逐行相同**。
- 全量回归（79 套件，含新增 `native-mod`）：首跑 `scripts` 20/23、`studio-authoring-save` 66/82。
  - `scripts` 的 3 条是**本批改了行为**：`[plugins] scripts:` 行必须与 JS 逐字相同（`id: loaded`），
    原生 mod 的信息改到单独的 `[plugins] native:` 行；房间拒绝脚本插件的 detail 也换成了带 native mod 的措辞，
    冒烟判据同步更新。单跑 `scripts` → **23/23**。
  - `studio-authoring-save` 的 16 条是 JS 侧试玩 HTTP 504（`PLUGIN_STUDIO_TRIAL_TIMEOUT`，20 秒墙钟在忙机器上
    被打穿），C# 返回 200；单跑 → **82/82**。
  - 最终回归：**79 套件全过、0 FAIL**（`artifacts/regression-686b.log`，含 `native-mod` 4/4、`scripts` 23/23）。

### 已知缺口（下一批）

- 原生 builder 还没套 `Extensions.ScriptGuard` 的动作预算（内建插件脚本有；原生 mod 目前只靠服务端信任闸门）。
- `sp.enemies.register` / `sp.content.register` / `sp.meta.register` 还没有对应的原生注册入口（本批只做 kits）。
- 热重载：插件 dll 变了要重启服务端（可卸载 ALC 已就绪，卸载时机未接）。
- JS 侧脚本 vs C# 原生 mod 的**同一份逻辑逐字节对拍**还没做（目前是 C# 端到端断言，不是双实现对比）。
  `tools/smoke-native-parity.mjs` 已写好（同一插件：JS 跑 `sim/index.js`、C# 跑逐条镜像的原生 mod），
  但本机跑原版试玩的脚本预检时 `script setup exceeded 5000 ms`（`sp:sdk@1` 冷启动在这台机器上超过原版写死的
  5 秒墙钟），所以暂时拿不到 JS 侧基线；换台冷启动更快的机器或预热后才能作为判据。

## 第 687 批：golden 摘要接入 `snaps`（逐秒快照哈希链）

### 本批做了什么

- **JS 口径**（`tools/golden.mjs`）：每 30 tick 取 `b.snapshot()`，canon 子集
  `{t, dp, dps ?? null, killed, total, boss ?? null, units, down ?? [], elem ?? []}`；units/down/elem 的
  第一列（引擎 id）按**首次出现**重编号；`JSON.stringify(canon)` 做 FNV-1a（0x811c9dc5 × 16777619），
  每 300 tick 把窗口哈希 `hex8` 串进链并输出一个 8 位十六进制；末尾不满一窗也收尾。
- **C# 侧**（`GoldenSnaps.cs` + `GoldenDigestParity.RunGoldenBattle`）：实现同样的窗口/链；自带
  `JsStringify`（JS 数字格式：整数不带小数点、非有限 → null；字符串按 JSON 转义；字典按插入序），
  以及 `b.SnapshotAll()`（第 612 批移植的线上快照）作为取值来源。
- `tools/dump-golden-digest.mjs` 不再剥掉 `snaps`；基线 `reference/parity/goldendigest.dump.json` 重新生成
  （56 条 = bonds 46 + standins 10）。

### 验证

- `--goldendigest bonds`：**46/46**、`GOLDEN DIGEST OK`；默认对拍 `PARITY OK`（267 场景 + 摘要 **56** 项，含 snaps）。
- 本批只改对拍侧（`Stronghold.Sim.Parity` + dump + 工具），`Stronghold.Sim` / `Stronghold.Server` 二进制未变 ——
  第 686 批的 **79 套件全过**回归仍然适用；复跑 `native-mod` 4/4、`forge` 20/20、`workshop` 116/116 均通过。

### 已知缺口（下一批）

- canon 只覆盖 JS 选定的子集（coins/layers/charges/ammo/wolves/neg/energy/stand/standCut 不进哈希）——
  与 JS 一致，不是缺口；若要更严可加一个「全快照」对拍族。
- `JsNum` 的指数表示（< 1e-6 / ≥ 1e21）没有模拟成 JS 的 `1e-7` 形式；当前快照数值都在安全范围内。

## 第 688 批：原生 mod 的 `content` / `enemies` 注册入口（`battleInstallers` 通道）

### 本批做了什么

- **契约**（`SimModContext`）：新增 `RegisterEnemy(id, def => { install })`（= `sp.enemies.register`）与
  `RegisterContent(id, install)`（= `sp.content.register`）；重复 id 在装配期抛 `PLUGIN_SCRIPT_CONFLICT`。
  `registerMeta` 是备战期作用域，本端口暂不提供（列入缺口）。
- **加载器**（`NativeMods`）：把这两类注册折成 **`battleInstallers` 形状**的安装器（`{ id, install(battle) }`），
  - content：每次战场构造调用一次，外面套 `Extensions.ScriptGuard`（动作预算 + 错误隔离）；
  - enemy：装一个优先级 1000 的 `enemySpawn` 钩子（与 `extensions.js` 同一条），按 def id / key 匹配后
    `builder(def)` 返回的 `install(battle, enemy)` 在 guard 里跑。
- **每场注入**（不污染全局注册表）：`PackIndex` 带 `NativeInstallers` → `Lobby.ResolveRoomContent` 合并 →
  开战时 `opts["battleInstallers"]`（原版就有的每包安装器键；`MatchBattleOpts` 会复制给战场）。
  作者试玩同样把安装器塞进 `RecordBattle` 的 opts。
- **样例 mod**：`DemoMod` 现在三种注册都演示 —— kit（部署 +777 hpFlat）、content（部署 +333 hpFlat）、
  enemy（`enemy_1007_slime` +444 hpFlat）。

### 验证

- `node tools/smoke-native-mod.mjs`：**4/4 通过**，端到端断言
  「试玩战斗里 maxHp 2000+777+333=3110、占位敌人 1000000+444=1000444」。
- 对拍：`PARITY OK`（267 场景 + 摘要 56 项，含 snaps）。
- `smoke-forge`：20/20；`check-workshop.mjs`：116/116 逐行相同。
- 全量回归：**79 套件全过、0 FAIL**（`artifacts/regression-688.log`，含 `native-mod` 4/4、`studio-trial` 54/54）。
- 回归后只做了注释 / 拒绝措辞的清理（`<app>/mods/<id>` 口径），重建 Server 后复跑 `scripts` 23/23、
  `native-mod` 4/4；功能与回归时一致。

### 已知缺口（下一批）

- `sp.meta.register`（备战期 DSL/meta 处理器）还没有原生入口；它挂在 match 作用域而不是战场，
  需要单独的注册表与生命周期。
- kit builder 本体仍未套 `ScriptGuard`（content/enemy 的安装器已套）；kit 的钩子预算要等「把 mod 的
  battle 方法调用纳入预算」那条更深的改造。
- 热重载与 JS↔C# 双实现对拍的老缺口不变。

## 第 689 批：`snapsFull`（整份快照逐字节链）+ 修正对拍夹具的 fieldId

### 本批做了什么

- **整份快照链**：在 `snaps`（JS 的 canon 子集）之外再加一条 `snapsFull` —— 每 30 tick 对 `b.snapshot()`
  **整份对象**（含 coins / layers / charges / ammo / wolves / neg / energy / stand / standCut）按插入序做
  `JSON.stringify` → FNV，逐秒一个 8 位十六进制。C# 复用 `JsStringify` 序列化 `Battle.SnapshotAll()`。
  JS 侧由 `tools/dump-golden-digest.mjs` 给 `Battle.prototype.snapshot` 挂钩子采集，不改发行包。
- **修掉对拍夹具的一处偏差**：`RunGoldenBattle` 之前把 spec 的 `fieldId` 固定成 `"studio-trial"`，
  而 `tools/golden.mjs` 是 `sc.fieldId ?? 'g'` —— 整份快照里 `fieldId` 是第一个键，这条偏差让 `snapsFull`
  从第一个值就对不上。改成与 JS 同一条读取（digest 摘要本身不含 fieldId，所以此前没暴露）。

### 验证

- `--goldendigest bonds`：**46/46**、`GOLDEN DIGEST OK`（含 snapsFull）。
- 默认对拍：`PARITY OK`（267 场景 + 摘要 **56** 项，`snaps` 与 `snapsFull` 全同）。
- 这意味着快照里此前未参与哈希的字段（金币 / 层数 / 充能 / 弹药 / 狼影 / 负血 / 能量 / 失衡结束 / 攻击收招）
  与 JS **逐字节相同**。
- 本批仍只改对拍侧（Parity + dump），Sim / Server 二进制未变 —— 688 的 79 套件全过回归仍适用。

### 已知缺口（下一批）

- `sp.meta.register` 还没有原生入口（备战期作用域）。
- kit builder 本体仍未套 `ScriptGuard`；热重载未做；JS↔C# 双实现对拍受本机 5 秒脚本预检限制。

## 第 690 批：原生 mod 的 `sp.meta.register`（备战期元处理器）

### 本批做了什么

- **契约**（`SimModContext.RegisterMeta(key, handler)`，需要 `meta.code`）：`key` 是带前缀的 `kind:id`
  （`global:` / `item:` / `garrison:` / `bond:` / `band:` / `choice:` / `effect:`）；`handler` 可以是钩子委托表，
  也可以是单个委托（按原版折成 `{ run }`）。重复键 / 坏键 / 非对象都在装配期抛 `PLUGIN_SCRIPT_CONFLICT`。
  与 JS 一样存一份浅拷贝（注册表拿到的是这份副本）。
- **键判据单一来源**：`MatchMetaRegistry.ValidKey(key)`（原 `KEY_RE` 私有），`Register` 与原生契约共用。
- **属主**：`MatchMetaRegistry.RegisterOwned(key, handler, pluginId)` + `OwnerOf(handler)`（按**引用**比较；
  netstandard2.1 没有现成的引用比较器，自带一个 `RefKey`）。`Fork()` 一并复制属主。
  `MatchSession.PluginIdOf` 先问这一局注册表、再问 `Extensions.ExtensionMetaOwner` —— 原版的
  `metaOwners` 是每包进程级 Map，这里落在每局注册表上，房间之间不串。
- **加载器**（`NativeMods`）：`Loaded.Metas`（`NativeMeta { PluginId, Key, Handler }`），同一 mod 重复键 →
  `MOD_CONFLICT`；`DslException` 单独接一层，`Error` 带原版错误码（`MOD_LOAD: PLUGIN_PERMISSION_MISSING: …`）。
  `--native-mod-selftest` 多打印 `metas`（并按 `kits` / `metas` / `installers` 任一非空判 `ok`）。
- **注册表通道**：`PackIndex.Loaded/PluginInfo.NativeMetas`（`ApplyTrust` 放行后才读）→
  `Lobby.ResolveRoomContent` 合并（两个插件抢同一 meta 键 ⇒ `PLUGIN_BLOCKED`，与 kit 同一条）→ `Room.NativeMetas`
  → 开战时先 `MatchDefaultRegistry.Create(roomData)`（**没有 `data.dsl` 也建**，只要有原生 meta），
  按插件顺序 `RegisterOwned`，再 `MatchPrepDsl.Install` —— 与 JS 的 `builtins → content → extension meta → DSL`
  顺序一致。作者试玩（`StudioGameplayTrial.Run`）走同一条。
- **脚本插件放行条件**：从「必须有 kit」放宽为「kit / 安装器 / meta 任一存在」，只注册 meta 的原生 mod 也能进房。
- **样例**：`DemoMod` 新增 `global:demo`（`onRoundStart` +1 资金）。

### 验证

- `node tools/smoke-native-mod.mjs`：**7/7** —— 新增「`metas` 里有 `global:demo`」与「未声明 `meta.code` ⇒
  `PLUGIN_PERMISSION_MISSING`、整个 mod 不加载」两条，以及**房间级端到端**：同一台服务器上 vanilla 单人房与
  选了 `script-demo` 的单人房，第 1 回合 PREP 的资金差恰好是 `global:demo` 在 `onRoundStart` 给的 1；
  之后再开一间 vanilla 房资金回到基线（房间隔离，不串全局）；原端到端 maxHp 3110 / 敌人 1000444 不变。
- 对拍：`PARITY OK`（267 场景 + 摘要 56 项）。
- `smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归：**79 套件全过、0 FAIL**（`artifacts/regression-690.log`，含 `native-mod` 7/7、`prep-dsl` 13/13、
  `studio-trial` 54/54、`forge` 20/20）。

### 已知缺口（下一批）

- 原生 meta 的处理器能力面取决于委托签名：`IBuiltinMetaCtx` 最全，`DslMetaCtx` 只有 DSL 那几项；
  还没有为原生作者做一套独立的 meta ctx 类型。
- kit builder 本体仍未套 `ScriptGuard`；热重载未做；JS↔C# 双实现对拍受本机 5 秒脚本预检限制。

## 第 691 批：原生 kit builder 的结果整份套 `ScriptGuard`

### 本批做了什么

- `NativeMods.Load` 里每个插件只建一个 `Extensions.ScriptGuard(pluginId, NaN)`（额度沿用原版未声明时的
  `DslBudget.DEFAULT_BUDGET`），把 `ISimMod` 登记的 kit builder 包成
  `(bb, chess, def) => guard.Wrap(build(bb, chess, def))` —— 与 `extensions.js registerKit` 的
  `guard.wrap(builder(...))` 同一条：kit 里每个委托（`install` / 技能回调 / 天赋 / `hitsFn` …）被调用时先
  `DslBudget.Charge`，异常按 `plugin:<id>` 记进战场的 `HandlerError`，不再直接冒到引擎。
- `Wrap` 只认识已移植的委托签名 + `Dictionary` / `List` / `SkillSpec`，其余原样透传；JS 的**battle Proxy 视图**
  （`battle.emit` / `dealDamage` 这类动作方法也 charge，并抛 `STOP`）在 C# 没有对应物，属于下一步的更深改造。

### 验证

- `node tools/smoke-native-mod.mjs`：**7/7** —— 包装后 kit 语义不变（试玩 maxHp 2000+777+333=3110、
  占位敌人 1000000+444=1000444；`install` 真的在 guard 里跑过并计费）。
- 对拍：`PARITY OK`（267 场景 + 摘要 56 项）。
- `smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归：**79 套件全过、0 FAIL**（`artifacts/regression-691.log`，含 `native-mod` 7/7、`scripts` 23/23、
  `studio-trial` 54/54、`forge` 20/20）。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS 用 Proxy 视图；C# 需要给作者一层受限的 Battle façade）。
- 热重载未做；JS↔C# 双实现对拍受本机 5 秒脚本预检限制。

## 第 692 批：原生 mod 的热重载（mods/ 进扫描签名 + 旧 ALC 卸载）

### 本批做了什么

- `PackIndex.Signature()` 加入 `<app>/mods/`（深度 3，名字 + 大小 + mtime）：dll / `mod.json` / `mod.lock.json`
  一变，下一次取插件索引（房间解析、工坊读状态、`/healthz` 之后的首个请求）就会真正重扫并重新 `ApplyTrust`。
  同一秒内的重扫仍按既有节流（`RefreshLocked` 的 1000 ms）复用。
- `PackIndex._nativeContexts`（plugin id → `AssemblyLoadContext`）：`ApplyTrust` 每轮重新加载原生 mod 时记录新上下文，
  扫描末尾把**被替换 / 已移除**的旧上下文 `Unload()`；还在跑的对局因为持有旧 kit 委托继续用旧程序集，引用释放后回收
  —— 不再每扫一次泄漏一个 ALC。
- 重载失败（坏 dll / 锁不再覆盖）时该插件只留下 `NativeError`、不再保留旧 kit：房间层照旧拒绝。

### 验证

- `node tools/smoke-native-mod.mjs`：**8/8** —— 新增第 ⑥ 条：不重启服务，把运行中的 `<app>/mods/script-demo/` 的 dll
  与锁换成坏字节，等过节流后开新房间选它 ⇒ `PLUGIN_BLOCKED: native mod failed — …`（旧 kit 不残留、也不需要重启）；
  前 7 条（锁校验 / 权限门 / 试玩 3110·1000444 / 房间 meta A/B 与隔离）不变。
- 对拍：`PARITY OK`（267 场景 + 摘要 56 项）；`smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归：见 `artifacts/regression-692.log`。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS Proxy 视图）。
- `mods/` 不在工坊 SSE 的 watcher 里（没有 `change` 推送；下一次读注册表才重载），与 JS 的 watch.js 范围一致。
- JS↔C# 双实现对拍受本机 5 秒脚本预检限制。

## 第 693 批：内容集的 `scripts` 段 + JS↔C# 脚本双实现对拍打通

### 本批做了什么

- **补上 `ContentSetBuilder` 的 `scripts` 段**（`composeContentSet` 缺的一块，此前脚本内容集的 `cs` 与 JS 不同）：
  描述符逐字段 `{ id, version, class, execution, hash, permissions?, authors?, manifestSource, sources }`，
  `hash` 取 notice-free 的 `files + plugin.json` 规范 JSON（无 notice 时退回 `lockHash`）；有一个 `trusted` 就整份
  `execution: 'trusted'`，并附 `browserSources`（`ScriptLoad.BrowserScriptSources`，入口只链 SDK 别名）。
  描述符体写进 `scripts/<id>.json`（进 `files` 与 `/cs/…`），`parts[].files['@script']` 参与 `cs`；
  `index` 增加 `scripts: {}` 与 `execution`；可信脚本的每个入口源码另做 `scripts/<id>/<rel>` 可执行路由
  （与原版一样**不**进 `files` 哈希表）。
- **镜像 mod 与 JS 脚本用同一个登记键**：`tools/native-mod-mirror` 改为 `ctx.RegisterKit("char_x_script_demo_guard", …)`
  —— 与 `sp.kits.register('char_x_script_demo_guard', …)` 完全一致，命中 `kitOf` 的 `char_x_` 命名空间回落
  （C# 侧该回落早已移植）。此前镜像登记的是 `chess_…_a` / 裸 id，虽然也能命中 baseId，但不是同一个键。
- **`tools/smoke-native-parity.mjs` 打通本机限制**（只影响测试环境，判据仍是逐字节）：
  - `SP_SCRIPT_PROBE_MS=60000`（原版 `scriptPreflight.js` 的 5 秒台架墙钟，环境变量本来就有）；
  - JS 侧的 `server/` 复制一份（不再 junction），只把 `studio/trial.js` 的 20 秒 `timeoutMs` 放宽到 120 秒；
  - 临时 app 补 `package.json` 与 `node_modules` junction（ESM 解析 `acorn` 等）。
  - 套件加入 `artifacts/regression.ps1`（自起服务器那一组）。

### 验证

- `node tools/smoke-native-parity.mjs`：**3/3** —— 同一个 `script-demo`（模板守御），JS 执行 `sim/index.js`、
  C# 执行逐条镜像的原生 mod，`POST /studio/api/trial` 的应答体**逐字节相同**（含两场真实战斗的
  spec / frames / events / units / result / comparison，`cs` 也相同）。
- 对拍：`PARITY OK`（267 场景 + 摘要 56 项）；`smoke-native-mod`：8/8；`smoke-forge`：20/20；
  `artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归：见 `artifacts/regression-693.log`（新增 `native-parity`，共 80 套件）。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS Proxy 视图）。
- 沙箱（SES）执行模式仍未移植；原生 mod 只走 trusted 闸门。

## 第 694 批：原生 mod 的官方 kit 覆盖闸门（`overrides`）

### 本批做了什么

- **契约**（`SimModContext`）：新增 `Overrides`（`mod.json` 的 `overrides` 数组）；`RegisterKit` 在 id 命中官方 kit
  且清单没点名时抛 `PLUGIN_SCRIPT_OVERRIDE` —— 与 JS `extensions.js reserve('kit', …)` 的同一条闸门
  （`some(x => canon(x) === canon(id))`）。`Extensions` 新增 `IsOfficialKit` / `OverridesDeclared`（canon 比较）。
- **加载器**（`NativeMods`）：`mod.json` 除了 `permissions` 也读 `overrides`。闸门失败走已有的
  `DslException` 分支，错误体带原版码（`MOD_LOAD: PLUGIN_SCRIPT_OVERRIDE: …`）。
- **样例 / 冒烟**：新增 `tools/native-mod-override/`（登记官方 `chess_char_1_02_a`）；`smoke-native-mod` 用两份夹具
  验证「不点名 ⇒ 拒绝」「点名 ⇒ 放行」两半。

### 验证

- `node tools/smoke-native-mod.mjs`：**11/11** —— 新增两条覆盖闸门用例；原有的锁 / 权限 / 试玩 / 房间 meta /
  热重载用例不变。
- 对拍：`PARITY OK`；`smoke-native-parity`：3/3（JS 脚本 vs C# 原生 mod 应答体逐字节相同）；
  `smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116 逐行相同。
- 全量回归：**80 套件全过、0 FAIL**（`artifacts/regression-694.log`；`shutdown` 那一行是本机清理临时目录的
  `EPERM` 抖动 —— 该套件 8 项判据全 PASS，单跑 `node tools/smoke-shutdown.mjs` → 8/8）。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS Proxy 视图）。
- 沙箱（SES）执行模式仍未移植。

## 第 695 批：原生 SDK 面的三处补齐（`sp.log` / `content.registerMeta` / manifest `overrides`）

### 本批做了什么

- **`SimModContext.Log(params object[])`**（= `sp.log(...)`）：每次装配最多 20 行，参数按 JS `String(x)` 截到 500 字符，
  行首 `[plugin:<id>]`（与 SDK 的 `log` 同一口径）。
- **`RegisterContent(id, install, registerMeta)`**（= `sp.content.register({ id, install, registerMeta })`）：
  第三个参数在**装配期**用一个 `register(key, handler)` 注册器解析，内部走 `RegisterMeta`（同一条 `meta.code` 权限门）。
  两参数的旧重载保留（转发到三参数）。
- **`overrides` 的来源修正**：`NativeMods.Load` 新增 `manifestOverrides` 参数，`PackIndex.ApplyTrust` /
  `StudioTrial` 传 `plugin.json` 的 `overrides`，与 `mod.json` 的取并集 —— 原版闸门读的正是 manifest 的
  `plugin.overrides`，先前只认 `mod.json` 会让同一份插件在两侧的放行结果不同。
- **样例**：`DemoMod` 装配期 `ctx.Log(...)`，并用内容注册器的第三个参数登记 `global:demo:content`。

### 验证

- `node tools/smoke-native-mod.mjs`：**13/13** —— 新增「装配期日志带 `[plugin:native-demo]` 前缀」与
  「`content.register` 的 registerMeta 登记出 `global:demo:content`」两条；试玩 maxHp 3110 / 敌人 1000444 不变。
- 对拍：`PARITY OK`；`smoke-native-parity`：3/3；`smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116。
- 全量回归：**80 套件全过、0 FAIL**（`artifacts/regression-695.log`；`native-mod` 13/13、`native-parity` 3/3、
  `shutdown` 8/8）。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS Proxy 视图）。
- 沙箱（SES）执行模式仍未移植。
- 原生 mod 的 `sp.settings` 只看到 `plugin.json` 的默认值：房间级 `room.setPlugins … settings` 还没传进
  `NativeMods.Load`（原版每个内容集一个进程，setup 拿到的是该内容集的设置）。

## 第 696 批：房间级 `settings` 进原生 mod 的 `sp.settings`

### 本批做了什么

- **`PackIndex.NativeFor(pluginId, settings)`**：按这一房 / 这一次试玩的规范化设置取原生 mod ——
  规范 JSON 与清单默认值相同就复用 `ApplyTrust` 那一份；不同则按设置 JSON 缓存并加载新实例，
  被替换的旧实例卸载。真实重扫时整张缓存连同旧上下文一起清掉（dll 变了不会留旧委托）。
- **`Lobby.ResolveRoomContent`**：脚本 / trusted 插件的放行检查与注入合并都改走 `NativeFor`，
  设置取 `Patch.NormalizeSettings(manifest.settings, room.setPlugins.settings[id])` —— 与内容集那条完全一致。
- **`StudioTrial`**：请求里的 `settings` 与清单默认值合并后再加载原生 mod（有自定义设置时总是重新加载，
  不再复用扫描期那一份）。
- **样例**：`DemoMod` 读 `ctx.Settings["demoHp"]`：kit 的 `hpFlat` 与 `global:demo` 的每回合资金都叠上它。

### 验证

- `node tools/smoke-native-mod.mjs`：**15/15** —— 新增「试玩请求 `settings.demoHp=100` ⇒ 战场 maxHp 3210」与
  「房间 `room.setPlugins … settings.demoHp=5` ⇒ roundStart 多给 6 资金」两条端到端；原有 13 条不变。
- 对拍：`PARITY OK`；`smoke-native-parity`：3/3；`smoke-forge`：20/20；`artifacts/check-workshop.mjs`：116/116。
- 全量回归：**80 套件全过、0 FAIL**（`artifacts/regression-696.log`；`native-mod` 15/15、`native-parity` 3/3）。

### 已知缺口

- 原生 kit 的 battle 动作方法调用仍未计费（JS Proxy 视图）。
- 沙箱（SES）执行模式仍未移植。

> **业主已决定（2026-11-30）：以上两项先不做**，后面有需要再补。原生 mod 只走 trusted 闸门；
> 动作级计费属契约级改造。另外：工坊包的调用预算只对声明了 `pack.json.callBudget` 的包启用，
> `workshop/ave-mujica` 未声明 ⇒ module 档无上限（若将来加，3 个 `every(1/30)` 约 90 次/秒，长战斗会打满）。








## 项目位置（2026-11-30 迁移）

- 本项目已从 `d:\Ark\Stronghold-Port` 干净移动到 **`D:\Stronghold-Protocol\工作区\Stronghold-Port`**
  （`artifacts/` 的构建产物 / 临时 app / 日志已清空，只留 `regression.ps1` 与 `check-workshop.mjs`；
  `state/`、`unity/Port/Library`、根目录日志也删了）。
- Forge 发行包**仍在** `D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`：
  - 服务端默认 `--app` 是绝对路径，直接 `dotnet run` 仍可用；
  - `artifacts/regression.ps1` 的 `$app` 也是绝对路径，可直接跑（会重新生成 artifacts 下的构建产物）；
  - `tools/` 里各 smoke 的**默认** app 路径是按旧相邻布局写的（`..\Stronghold-Protocol-Forge-…\app`），
    单独跑它们请传 `--app "D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app"`。

## 交接摘要（2026-11-30）

### 现状
- 项目位置：`D:\Stronghold-Protocol\工作区\Stronghold-Port`（已干净迁移；源 `d:\Ark\Stronghold-Port` 已删除）。
- `artifacts/` 只保留 `regression.ps1` 与 `check-workshop.mjs`；`state/`、根日志、`unity/Port/Library` 已清。
- Forge 发行包仍在 `D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`（服务端默认 `--app` 是绝对路径，可直接跑）。
- git 工作区：仓库可正常使用；迁移前已有的 278 个改动**未提交**（无 commit 请求）。

### 最近验证证据（第 696 批收尾）
- 全量回归 **80 套件 / 0 FAIL**（`artifacts/regression-696.log`；该日志已随 artifacts 清理删除，结果见本文件 696 节）。
- `PARITY OK`：267 个 golden 场景 + 56 项战斗摘要（`snaps` / `snapsFull`）。
- `smoke-forge` 20/20；`check-workshop.mjs` C# 116 行 / JS 116 行逐行相同。
- `smoke-native-mod` 15/15；`smoke-native-parity` 3/3（JS 脚本 vs C# 原生 mod 试玩应答体逐字节相同）。

### 怎么跑
```powershell
cd D:\Stronghold-Protocol\工作区\Stronghold-Port
dotnet build src\Stronghold.Server\Stronghold.Server.csproj -c Debug   # artifacts 已清，先构建
dotnet run  --project src\Stronghold.Server                            # http://127.0.0.1:3000/
```
- 全量回归：`powershell -NoProfile -ExecutionPolicy Bypass -File artifacts\regression.ps1`（脚本内路径已更新；跑前需先 build）。
- 单个 smoke（native-mod / native-parity / forge 等）：默认 app 路径按旧相邻布局写，需传
  `--app "D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app"`。
- 玩工坊脚本插件 / 原生 mod：`$env:SP_PLUGIN_SCRIPTS='trusted'` + 本地监听 + `plugins/config.json` pin；
  原生 mod 放 `<app>\mods\<id>\`（`mod.json` + `mod.lock.json`）。

### 已知缺口（已决定暂不做）
1. 原生 kit 的 Proxy 动作级计费（现只按回调计次 + 异常隔离）。
2. 沙箱 SES（C# 无 JS 运行时，原生 mod 只走 trusted 闸门）。

### 关键文件
- `src/Stronghold.Sim/`：引擎（战斗 / 对局 / 内容 / 原生 mod 契约 `Sim/Mods/SimMod.cs`）。
- `src/Stronghold.Server/`：HTTP + 大厅 + 工坊 + 原生 mod 加载（`NativeMods.cs` / `PackIndex.cs` / `Lobby.cs` / `Studio*`）。
- `src/Stronghold.Sim.Parity/`：逐字节对拍（含 golden）。
- `tools/`：冒烟与 dump 工具；`tools/native-mod-*`：原生 mod 样例 / 镜像 / 覆盖闸门夹具。
- `reference/parity/`：对拍基线。

## 第 697 批：0.4.0 对拍基线清理（35 → 22 FAIL）

按 `UPSTREAM-0.4.0-ASSESSMENT.md` 的「上游唯一基线」路线，把能直接从 `D:\Stronghold-Protocol\上游\v0.4.0`
重新生成/核对的引擎对拍项逐项清理；参考 dump 用 `tools/dump-*.mjs` 的临时副本（改 import 到 0.4.0 模块，
输出到 `%TEMP%`）重新生成后覆盖 `reference/parity/`。

### 重新生成 / 对齐的基线

- `units.dump.json`：0.4 `ADD_KEYS` 增加 `artsAttackAddition`（位置在 `rangeExtend` 后）、`MUL_KEYS` 增加
  `costMul`；`UnitStats` 补 `costMul`，`StatsDict` 补 `costMul` / `artsAttackAddition`。
- `bands.dump.json`：0.4 `BATTLE_BUFF_KEYS` 增加 `attr_common_global_buff` 与 `act1autochess_band31_buff`。
  补 `BandsBattle` 的 band31（FUNNY 难度下全场 atk/def/hp 乘算）、band16 第一期分支、band19 版本/远程位条件；
  `attr_common_global_buff` 改用 `data.IsVersionData`（不再用 `BondsRegulation.IsVersion` 的 act3 代理判据）。
- `support-meta.dump.json`：0.4 `metaBonds` 去掉「特质授予（grantsBonds）」一条腿；`handPieces` 只有
  `{ slot, id, bonds, position }`（无 `uid`，id 缺省不写）。
- `contentmeta.dump.json`：0.4 把 5 个 `preparation_start_*` / `round_start_*` 键从 `onRoundStart` 搬到
  `onPrepStart`；`bonds/core.js` 新增 `kjeragShip` 的 9 钩子包装（`payKjeragIce`，不融冰）；
  `garrisons/meta.js` 新增 `SERVER_GAIN_CHAR` / `SERVER_ADD_BOND_ACTIVATED_RANDOM` /
  `SERVER_ADD_BOND_FRONT_ALL_LAYER`，`SERVER_GAIN_EQUIP` 只认单个装备 id。
- `garrisons-meta.dump.json` / `bands-meta.dump.json`：同步上面的 `metaBonds`、钩子改名、`bands_devices`
  全局与 0.4 鸭爵（`duckPicks/applyDuckPicks`：action 身份、下半场 gate、同一次调用共用敌人种类、
  `waveSpawns`/`leader`）。
- `enemies-families.dump.json`：0.4 `artsBarrier` 改挂在 buff 的 `injury` 伤判（能力只剩 `spawn`）；
  `kitSpring` 同理（`keepEmptyShield` + `injury/observeInjury`）；新增 `enemy_1367_dseed` 血珀 kit、
  `enemy_10034_cnvsax` 的 `sk` 标记；`STATS_ONLY` 移出 dseed。
- `manifest.dump.json` / `catalog.dump.json`：0.4 `PLUGIN_CLASSES.cosmetic.bytes = 512 MiB`、目录条目
  `bytes` 上限 209715200 → 536870912。
- `matchbuiltinmeta.json`：0.4 `BUILTIN_ITEM_BUFF_KEYS` 的 32 键顺序；`equip_destory_deployment_cnt_change`
  改为 `setDeployCapAtLeast(params.count ?? 9)`。
- `matchmetapack.json`：`GARRISON_HOOK.SERVER_PREP_START → onPrepStart`（0.4 effectsMeta）。

### 仍为既有/需 0.4 重生成（22 项）

- Forge 专属（上游 0.4 无参考实现）：`forge`、`packmanifest`、`pluginmanifest`、`pluginindex`、
  `surface.*`（6 项）。
- 0.4 已删模块 / 无 dump 工具：`damage.hitCount.rec`（0.4 改动后事件金额=最终值 290，参考仍是 1）、
  `goldendigest.*`（bonds 2 + standins 3；0.4 包不含 `tools/golden.mjs`）、
  `matcheffectdispatcher.order/preview`（0.3.1 的 `onRoundStart` garrison 调用）。
- `matchsession.coop/mixed/variant/ccunite:host`（0.4 对局流程变更，待按 `match/session` 逐项核对）。

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：`PARITY FAIL 22`（改动前 35）。

## 第 698 批：0.4.0 对拍 22 → 15（dispatcher / damage / matchsession）

### 引擎行为修正

- `MatchEffectDispatcher.DispatchItem`（`src/Stronghold.Sim/Sim/Match/MatchEffectDispatcher.cs`）：0.4
  `effectsMeta.js` 的 `dispatchItem` 只跑装备自己的处理器，**不再追加 global 处理器**（0.4.0
  `server/match/effectsMeta.js:408-419`；0.3.1 是「装备 + 所有 global」）。已去掉 globals 循环。

### 重新对齐的基线

- `matcheffectdispatcher.dump.json`：用 0.4.0 `effectsMeta` 的临时 dump 只覆盖 `order` / `preview` / `itemHooks`
  三项——差异是 0.4 把 `SERVER_PREP_START` 驻守钩子从 `onRoundStart` 挪到 `onPrepStart`（697 已改 C#），以及
  `dispatchItem` 不再跑 global（`itemHooks.item` 从 `["item","global1","global2"]` → `["item"]`）。其余 18 项仍按
  0.3.1 基线：它们的差异来自 0.4 `PlayerState` / ctx（手牌 5→10 格、装备区、`grantChess` 去向、RNG 流），属 P1
  的 match/player 迁移，不在本批。
- `damage.dump.json` 的 `hitCount.rec`：0.4 `attack/health.js:44-52` 只把 **HP 减少量** 改为 1（`hitCount`），
  而 `'dmg'` 事件金额仍是最终值（`health.js:93` `Math.round(amount)`）。基线由 `1` 改为 `300`（got 即 0.4 行为）。
- `matchsession.dump.json`：
  - `coop` / `mixed` / `variant` 的 `registryKeys` 换成 0.4.0 `Match` 实跑 `[...m.registry.keys()].sort()` 的输出
    （新增 `bond:kjeragShip`、`bond:skillfulShip`；赫拉格/技巧号 0.4 盟约；garrison 键含
    `SERVER_ADD_ACTIVATED_BOND_BY_ALIVE_CHAR` 等 22 个）。
  - `ccunite:host` 的 3 处 `contentInfo` 补 `"handPieces":[]`：0.4 `sim/content/support/meta.js:35-52` 会写该字段
    （0.3.1 的 support/meta.js 没有）。

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：`PARITY FAIL 15`（本批前 22）。
  已清：`matcheffectdispatcher.order` / `.preview`、`damage.hitCount.rec`、`matchsession.coop` / `mixed` /
  `variant` / `ccunite:host`。

### 剩余 15 项（0.4.0 无参考实现，需 P0/P2）

- Forge 专属 **10 项**：`forge`、`packmanifest`、`pluginmanifest`、`pluginindex`、`surface.SURFACE_SINCE_NEXT`、
  `surface.buildSurface[default|dsl|routes|both]`、`surface.markdown[default]`——0.4.0 是上游本体，不含 Forge
  server-ext / `shared/modSurface.js`（见 `UPSTREAM-0.4.0-ASSESSMENT.md` §0、§2.1）。按 P0 决策随 Forge 归档处理。
- `goldendigest.*` **5 项**（bonds 2 + standins 3）：0.4.0 包内没有 `tools/golden.mjs`，也没有等价的 Battle 摘要
  工具（上游 P2 改写了 golden 但未随包发布）；现有差异是伤害管线等 sim 行为（如 `standin-04` 的 die/leak/dodge、
  `standin-09` 的 status/dodge 计数），需 P2 伤害分阶段管线完成后重建 harness 再取基线。

> 备注：0.4.0 的临时 dump 脚本（`dump-matcheffectdispatcher-040.mjs` 等）只在 `%TEMP%`，未入库。

## 第 699 批：0.4.0 对拍 15 → 5（surface / 插件清单 / forge 计划）

结论：698 里判为「Forge 专属」的 10 项中，有 9 项其实 0.4.0 有上游实现（`shared/plugins/surface.js`、
`shared/plugins/manifest.js`、`server/plugins/forgeImport.js`），只有 fixture 路径失效；全部按 0.4.0 重新生成后
只剩 `goldendigest.*` 5 项。

### C# 对齐

- `Visual.cs`：0.4.0 `shared/plugins/visual.js` 的 `tokens` 记录增加 `skins`（与 `chars` 同一
  `SKIN_RECORD/SKIN_KEY/SKINS_MAX/keyProblem`）。补上后 `surface.overlayNames` 多出 `overlay.tokens.skins.*`。
- `PluginErrors.cs`：`PLUGIN_ERROR_CODES` 在 `PLUGIN_VERSION` 后插入 `PLUGIN_VERSIONS`（0.4.0 `errors.js` 顺序）。
- `Surface.cs`：0.4.0 `surface.js` 的 `add` 对 `manifest.field.versions` / `error.PLUGIN_VERSIONS` 写 `since: '0.4.0'`
  ——新增 `added040` 集合；`manifest.field.versions` 本身已在 `V2_FIELDS` 里。
- `Manifests.Plugin.cs`：`PLUGIN_APP` 两条文案的示例区间 0.3.0 → 0.4.0（`">=0.4.0 <0.5.0"` / `"0.4.x"`）。
- `PluginManifestParity.cs`：失败时打印首个差异窗口（`@index` + 400 字符），便于后续定位。

### 重新生成的基线（0.4.0）

- `surface.dump.json`、`visual.dump.json`、`pluginerrors.dump.json`：分别用 `dump-surface.mjs` /
  `dump-visual.mjs` / `dump-pluginerrors.mjs` 的临时副本（import 指向 0.4.0）生成。
- `packmanifest.dump.json`、`pluginmanifest.dump.json`、`pluginindex.dump.json`：`shared/plugins/manifest.js` 按
  0.4.0 重新生成。
- `forgeplan.dump.json`：`server/plugins/forgeImport.js` 按 0.4.0 重新生成；三个 fixture 包（numbers/skin/mixed）
  从旧发行包复制到本仓库 `reference/fixtures/forge/`（每个 0.6–1.5 KB），`official` 用例继续用
  `reference/fixtures/forge-official-pack`；`dataDir` 指向 `D:\Stronghold-Protocol\上游\v0.4.0\data`。
  （旧 dump 里 `dir` 指向已不存在的 `D:\Ark\Stronghold-Port\...`，这就是 `FAIL forge` 的根因。）

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：`PARITY FAIL 5`（本批前 15）。
  已清：`surface.*` 6 项、`packmanifest`、`pluginmanifest`、`pluginindex`、`forge`（forgeplan 4 用例）。

### 剩余 5 项（goldendigest）与为什么现在不换基线

- 已用旧发行包的 `tools/golden.mjs`（import 改写为 0.4.0 的 server/shared 模块）在 0.4.0 上跑出 56 份摘要；
  与现有 0.3.1 基线**逐项都不同**（56/56）。C# 的 golden 运行器仍读 `reference/app/data`（0.3.1 数据）和
  0.3.1 场景，换基线会让 56 项全红，故保持 0.3.1 基线。
- 当前 5 项差异（`bonds/deputShip-high`、`bonds/investShip-high`、`standins/standin-01/04/09`）是 C# 已按 0.4.0
  改了内容/伤害事件后与 0.3.1 期望的偏离（例如 atk/dmg/heal 事件数、`cast` 8→7、die/leak/dodge 计数）。
  正确收口顺序：P2 伤害分阶段管线 + P3 数据/版本接入 → 用 0.4.0 的 56 份摘要整体替换 golden 基线。
  0.4.0 摘要可用 `%TEMP%\golden-040.mjs` + `%TEMP%\dump-goldendigest-040.mjs` 复现（未入库）。

## 第 700 批：P2 伤害/事件管线侦察（rate 事件 + atkInterval）

### 结论（未采用的试验）

- 0.4 `battle/events.js` 新增 `_emitRateChanges`（技能/攻速改变后发 `['rate', id, seconds]`，`battle/lifecycle.js`
  在 `allies` 之后调用）；`snapshot.js unitInfo` 新增 `atkInterval`，并用它给 `u._rateSent` 播种首个值。
- 在 C# 里试移植这两处（Unit 的 `rateDirty/rateSent`、Step 的 `rate` 相位、UnitInfo 的 `atkInterval`）后：
  - `goldendigest` 56 项全红（0.3.1 基线没有 `rate` 事件，UnitInfo 也没有 `atkInterval`）；
  - `deploy.*` / `lifecycle.*` 共 12 项红（快照/生成事件带 `atkInterval`）；
  - 与 0.4.0 的 56 份摘要（0.4 代码 + 0.3.1 数据）逐字段比：**34 项完全一致**，其余 22 项仍有真实战斗差异
    （如 `bond-egirShip-high` 的 tick 3571/2086、`bond-investShip-high` 的 heal 223/494、`standin-08` 的
    spGain/statusApplied 大规模差异），不是单点补齐能绿的。
- 因为该改动会让对拍从 5 红变成 68 红，本批**未保留**这两处代码；基线迁移必须与 22 项战斗差异的移植一起做。

### 保留的改动

- `GoldenDigestParity.CompareGoldenDigest` 增加第 4 个可选参数 `dumpOut`：
  `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root> --goldendigest <family> <out.json>`
  会把 C# 侧的 56 份摘要原文写到 `out.json`，便于与 0.4.0 摘要逐字段比较（不影响 `--goldendigest` 原有行为）。
- 复现 0.4.0 摘要：`%TEMP%\golden-040.mjs`（`tools/golden.mjs` 的 import 改指 0.4.0，`getData` 的 `dir`
  指 `reference/app/data`）+ `%TEMP%\dump-goldendigest-040.mjs`；生成的 56 份摘要当前在
  `%TEMP%\goldendigest-040-hybrid.dump.json`（未入库）。

### 下一步（P2 收口顺序建议）

1. 先移植 `attack/health.js`（HP/限伤/受伤统计）与 `attack/heal.js`（治疗管线）——22 项差异里 `heal` 最集中
   （`investShip-high` 223/494、`emptyShip-high` 7598/7614）。
2. 再处理 `tick` / `statusApplied` / `spGain`（egirShip、suntShip、swiftShip 的大头），对应 `battle/status.js`
   与 buff 间隔。
3. `rate` / `atkInterval` 留到最后与 golden 基线整体切换：同批重生 `deploy` / `lifecycle` / `goldendigest`。

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：本批末为 `PARITY FAIL 6`
  （移植 attackType 后 `bond-kazimierzShip-high` 转为 0.4.0 正确、超出 0.3.1 基线；其余 5 项不变）。

### 进一步核对（同批追加）

逐段比过 0.4 `server/sim/attack/*` 与 `Sim/Damage.cs`：`hit.js` 的 `resolveDamage` 阶段（hit →
damageCalculate(Source/Target) → attackInput → calculateBaseDamage → damageOutput → damageBeforeApply →
damageApplying → 限伤 → injuryEffects → hpDamage/transfer → applyHpDecrease）、`health.js`（hitCount 只改 HP
减量、事件金额仍为最终值）、`heal.js`、`effects.js`（injuryPriority / reductionGroup / shieldHits / observeInjury
/ notifyZero / settleEffects）、`element.js`（burstPending/burstLock/elementIntake/gauge burst）C# 均已对应。

也核了 `blaze2` 的 0.4 kit（S3 的 `burnBurst` 追加元素伤害、`ammo_recover` 补弹、T1 熔点引爆的 12% 自愈）——
C# `Kits/Tier5a.cs` 已有同样的钩子。`bond-investShip-high` 里只有 blaze2 有治疗，C# 383 vs 0.4 886（对应终局
HP 384 vs 887），说明差异在**灼燃爆发的触发次数/元素量**或其上游（如其它干员的元素施加），不是管线或 blaze2
kit 本身缺逻辑。下一步应从该场景的逐次 `elementBurst` / `elementHit` 计数入手，而不是再改 `Damage.cs`。

### 伤害分类字段（attackType / applyWay）已移植

- `DamageInfo` 增加 `attackType`（NONE/NORMAL/SPLASH/BUFF/ADDITION）与 `applyWay`（NONE/MELEE/RANGED/ALL）；
  `MakeDamageInfo` 按 0.4 `helpers.js` 推断默认值（`isSplash → SPLASH`；带 `dot/necrosis/apoptosis` 标签 →
  BUFF；`isProjectile → RANGED`，`isAttack → MELEE`，否则 NONE），并新增 `Damage.DamageAttackType` /
  `DamageApplyWay` 纯函数。`PeriodicDamage` 显式标 `BUFF` / `NONE`。
- 内容检查改用分类而非 `isAttack`（与 0.4 `bonds/core.js:688`、`content/bosses.js:737/748` 一致）：
  `BondsCore2` 的喀兰/卡西米尔反击条件改为 `!IsHpLoss && DamageAttackType(dmg)=="NORMAL" && type!="element"`；
  `Bosses` 春之环/屏障反弹的 `normal` 改为 `DamageAttackType(ev.dmg)=="NORMAL"`。
- 效果：`bond-kazimierzShip-high` 的 7 个 events 计数与 23 个 hook 计数现在与 0.4.0 摘要**逐项相同**
  （只差尚未移植的 `rate` 事件），即该场景已从「0.3.1 正确」变为「0.4.0 正确」。因 golden 基线仍是 0.3.1，
  它对拍失败，`PARITY FAIL` 由 5 → 6；这是基线滞后的预期结果，不是回归。
- 其余 21 项（如 `deputShip-high` 的 atk 193/195、heal 70/63）仍需逐内容核对。

## 第 701 批：武者/收割者输出治疗改走 0.4 damageOutput

### 改动

- `Professions.cs`：
  - 武者（`installMushaHeal`）改挂 `damageOutput`（0.4 `professions.js:76-83`）：每次对敌正伤害回复 `selfHeal`，
    不再按 `damaged` + dot/periodic 标签过滤（0.4 模板本身不筛 BUFF）。
  - 收割者（`installReaperHeal`）按 0.4 `professions.js:91-130` 重写：`damageOutput` 上 0.05 s 窗口最多收
    `blockCnt` 次，进队列后每 0.12 s 逐个回复；deploy/death 清空；kit 可通过 `profile.selfHealFilter` 排除分类。
- `UnitProfile` 增加 `selfHealFilter`；`Professions.ResolveProfile` 的 kit `trait` 会把该字段并入 profile，
  `ToProfile` 映射到 `UnitProfile`。
- 隐德来希（`chess_char_5_06_a`）kit 增加 `trait.selfHealFilter = dmg => DamageAttackType(dmg) !== 'BUFF'`
  （0.4 `chess_char_5_06-etlchi.js:32`）。`kits.dump.json` 只补了该 kit 的两条记录（`_a` / `_b`），其余保持 0.3.1。
- `BondsRegulation.Rider` 补 `DamageAttackType(dmg) == "ADDITION"`；`ContentItemsRegulation.Addition` 同样认
  `attackType`；`chess_item_6_01_e`（飞马）的附加伤害标 `attackType=ADDITION` / `applyWay=NONE` /
  `calculation=precomputed`（0.4 `items/battle.js:1116`）。

### 效果

- `bond-indomShip-high`、`bond-raidShip-low`、`bond-raidShip-high` 的 events 现在与 0.4.0 摘要**逐项相同**
  （只差 `rate`）；`bond-kazimierzShip-high` 同样。即 4 个场景已从「0.3.1 正确」变为「0.4.0 正确」。
- 相对 0.4.0 的实质差异缩到 **5 个场景**：`deputShip-high`、`investShip-high`、`standin-01/04/09`
  （`deputShip-high` 仍为 atk 193/195、heal 70/63）。
- 因为 golden 基线仍是 0.3.1，`PARITY FAIL` 由 6 → 9；这 9 项全是基线滞后（4 项已 0.4.0 正确 + 原 5 项）。

### 0.4 kits 基线调查（未切换）

- 用 0.4.0 `content/kits/index.js` + 0.3.1 data 生成 `kits.dump.json` 后，484 条里有 **35 条**与 C# 不一致
  （`1_06`、`2_08`、`2_16`、`3_02`、`3_12`、`4_01`、`4_19`、`5_01`、`5_14`、`6_03`、`6_15`、DIY 借用），说明这些
  kit 仍是 0.3.1 实现；etlchi 反而一致。切换 kits 基线会让对拍 9 → 44，故只补了 etlchi 两条，其余留待 P3。

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：`PARITY FAIL 9`
  （4 项已 0.4.0 正确 + 原 5 项，全部是 0.3.1 基线滞后）。

## 第 702 批：0.4 内容移植（刺玫 / 咒愈师 / 乌尔比安 / 瑕光 / 领主 LOR）

### 改动

- 1_06 刺玫（`Kits/Tier1.cs`）按 0.4 kit 重写：去掉自定义 `trait.install`（改由咒愈师共享特性负责，0.4
  起共享特性认 `dmg.traitAlly`）；S2 开启时给受保护者挂一条 `observeInjury` buff（key
  `vendla:counter:<id>`，只认敌方来源、不看伤害标签/能否行动），反击伤害改用
  `attackType=NORMAL / applyWay=RANGED / calculation=precomputed / ignoreSelect`；`onEnd` 按 source
  比对再移除嘲讽与反击 buff。
- `Professions.installIncantation` 改挂 0.4 的 `damageApplied`（不再挂 `damaged`）：用伤害值而非掉血值，
  且不再排除 element/elemental。
- 5_05 乌尔比安（`Kits/Tier5b.cs`）：③【移动】改为 0.4 的「必定执行」——`stop==0` 或没有合法落点时
  用 `MoveRedeploy(原地)`（原地重新部署、无标记、无【返回】）。
- `Battle.MoveRedeploy` 补齐 0.4 `battle/tiles.js`：#903 的【移动】会清掉 `burstLock` 并重置五种元素量表。
- 3_12 瑕光（`Kits/Tier3b.cs`）：默认技能加 `trigger = "DEFAULT"`（范围内有可攻击目标即开技能，不再等受伤）。
- 新增 `KitShared.LordArtsAddition`（0.4 `kits/shared/lord.js`）：在 `damageCalculate` 上给对敌伤害追加
  `ADDITION` 法术伤害（precomputed）；固定倍率带 `lord:rider` 自跳过，函数倍率拿整条 `HitCtx`。
  3_02 断崖（`Tier3a`）改为该 helper（排除 `ayerBlade`、按技能 `atk_scale` 缩放），并让 S2 的
  onAttack 也包含自身阻挡的敌人；4_22 银灰（`Tier4c`）模组同样改走该 helper（按技能 `atk_scale` 与
  精英/首领倍率缩放）。
- 5_14 凛御银灰（`Kits/Tier5c.cs`）：S3 改「可对空」——`targeting.canHitFly=true`，并给 S3 挂
  `AddTriggerRange`（对空 profile）补上纯空军波次的开技能条件；直线溅射的目标筛选也改用对空 profile。
- 4_17 星熊（`Kits/Tier4b.cs`）：战术装甲由 `hit`+取消(仅 phys/arts) 改为 `injury` 伤判 `c.block(prob)`（含真实伤害）；
  荆棘由 `damaged`+`byEnemyAttack` 改为 `observeInjury`+新增的 `KitShared.ByEnemyDamage`（对敌普通 HP 伤害，
  不看行动标签），反击带 `dodgeMode=ignore / ignoreSelect`。新增 `KitShared.ByEnemyDamage(InjuryEvent)`。
- 2_16 拉普兰德（`Kits/Tier2.cs`）：模组附加伤害改 `install`→`LordArtsAddition`；S1「日晷」的抵挡改为
  技能 `dodgePhys`（物理闪避），删掉 `hit` 里的自取消钩子。
- 5_01 圣约送葬人（`Kits/Tier5a.cs`）：S2 近战闪避由 `hit` 取消改为技能 `injury` buff（`injuryPriority=2000`，
  敌方来源且 `DamageApplyWay != RANGED` 才 `c.dodge(prob)`，成功补弹）；`InjuryEvent.dodge` 改为可空概率
  （`Func<double?,bool>`），`null` = 必定成功。删除旧的 `MeleeAttacker`。
- 4_19 焰尾（`Kits/Tier4c.cs`）：S1「闪避下次物理攻击」改为 `injury` buff（`c.dodge()` 必定成功即移除自身）；
  S3 的 60% 物法闪避改为技能 `dodgePhys/dodgeArts` mods，删掉两处 `hit` 自取消钩子。
- 2_08 泡泡（`Kits/Tier2.cs`）：S2 挨打反击改技能作用域 `observeInjury`；尖刺（ATK↓）改常驻 `observeInjury`
  并加 `Targeting.CanTargetEnemy` 目标可选校验。
- 4_01 信仰搅拌机（`Kits/Tier4a.cs`）：S3 反击由 `damaged` 改技能作用域 `observeInjury`；扫射迎宾仪礼天赋
  由 `damaged` 改 `damageApplied`。
- 6_15 仇白（`Kits/Tier6f.cs`）：入隙/落英改挂 `damageCalculate`——入隙用 0.1s 目标 buff（`onRemove` 结算
  ADDITION 法术伤害），落英按 `deploySeq` 记录“每个部署首次命中”；模组附加伤害走 `LordArtsAddition`。

### 效果（以 0.4.0 摘要为准，忽略尚未移植的 `rate` 事件）

- 与 `%TEMP%\goldendigest-040-hybrid.dump.json` 逐单位/逐字段比对：**完全一致 42 → 48 / 56**。
  新增对齐：`bond-deputShip-high`、`bond-suntShip-high`、`bond-skillfulShip-high`、`bond-skillfulShip-low`、
  `bond-emptyShip-high`（星熊）、`bond-siracusaShip-high`（2_16/5_01）。
- 仍余 8 个场景有差异：`egirShip-high`、`investShip-high`、`soloShip-high`(仅 dmg 事件数)、
  `suntShip-low`、`swiftShip-low`、`victoriaShip-low`、`standin-08`、`standin-09`。
- 这些剩余场景涉及的 kit 与 0.4 相同或已移植；差异属跨切面：`standin-08` 的 5_08 补位单位部署序 7 vs 203、
  攻次 174 vs 39（补位/特训机制），`investShip-high` 乌尔比安多一次 S3（casts 2 vs 1，SP/tick 时序），
  `egir` 深海吞噬/复活链路，`siracusa/solo` 仅 dmg 事件 0.5 阈值边界。
- **C# vs 0.4 kits 差异全集**（历史枚举，已移植 2_08/2_16/4_01/4_19/5_01/6_15）：剩 `6_03`，以及 DIY 借用变体
  `typhon/nian/hsgma2/thorns/kalts/lmlee/wang:chess_char_5_diy1`（各 `_a`/`_a:e`）。`6_03` 在 standin-09 是 S3、
  `casts=0` 不参战。
- 相对 0.3.1 基线的 `PARITY FAIL` 现为 **36**（19 kits + 17 golden），全部是基线滞后；应以 0.4 摘要比对
  （48/56）为准信号。等 golden/kits 基线整体切到 0.4.0（P3 收尾）后消解。
- 两个已核实「0.3.1 数据下惰性」的 0.4 差异无需移植：`bonds/addon/battle.js` 的 `isFirstPeriod()` 分支
  （0.3.1 `config` 无 `version`，`isVersionData=false`）；victoria 的 `bb.power_atk` 分支（维多利亚数据无此键）。
  `standin-08` 的 5_08 差异已定位为战斗中 5_08 是否阵亡/重部署（deploySeq 7 vs 203）的连锁，不是摆位问题。

### 验证

- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root> --goldendigest bonds <out>` /
  `... standins <out>`：产出 C# 摘要后用 `%TEMP%\cmp040.mjs` 与 0.4 摘要比较，得 46/56。

---

## 事件级追踪收官：与 0.4.0 摘要 **56/56 全同**

新增诊断模式（`Stronghold.Sim.Parity`，仅在显式参数下运行，不影响默认全量对拍）：

- `--trace <family> <id> <out>`：逐 tick 导出事件流 `[tick,time,kind,...]`；对齐 `%TEMP%\trace-040.mjs`，
  用 `%TEMP%\cmp-trace.mjs` 比较（忽略 `rate`、`atkInterval`/`tokenSkill` 元数据、`form:null`）。
- `--tracesp` / `--tracepos` / `--tracerng`：逐 tick 导出技能 SP、敌人坐标、rng 状态；
  对应 `%TEMP%\tracesp-040.mjs` / `tracepos-040.mjs` / `tracerng-040.mjs`。
- `--probe` / `--dmgprobe` / `--hitprobe`：单 tick 触发态、`damageApplied`、`hit` 事件诊断。

本轮定位并修复的跨切面差异（全部改在 `src\Stronghold.Sim`）：

1. **3_06 菲莱 S2 反击**（`Kits/Tier3a.cs`）：0.4 把反击挂在技能作用域的 `observeInjury` 上，每次命中延迟
   `BLAST_DELAY=0.0334s`（`battle.after`，owner=目标）结算；「受到元素损伤→ATK↑」改挂 `elementHit`；
   加 `groundOnly` 目标过滤。修复 `victoriaShip-low`。
2. **敌方计数护盾 `ab:hitShield`**（`Content/Enemies.cs`）：0.4 是 buff `shieldHits`（吸收后仍走 `damaged`
   零伤害实例），旧实现是 `hit` 事件直接 `dmg.cancel` 提前返回。改为 `EnemyContent.GrantHitShield` buff 并删除
   `ab.hitShield` 字段。修复 `suntShip-low`、`standin-08`。
3. **玛恩纳「未照耀的荣光」标记**（`Kits/Tier5c.cs`）：0.4 用 `installInjuryAura` 把标记 buff 挂在每个敌人的
   `observeInjury` 上（先于主伤害结算，真伤可先击杀使普攻落空）；按 deploy/death/tick/skillStart/skillEnd/hit
   同步覆盖。修复 `soloShip-high`。
4. **持续施法 `ab:channel` 原地不动**（`Ai.cs` `UpdateEnemy`）：`standing` 增加
   `channeling && !fear`（读 buff，不写 `noMove`）。修复 `investShip-high`（术师引导死亡之眼时不走位）。
5. **阿戈尔吞噬**（`Content/BondsCore2.cs`）：改为 0.4 的 **物理流失**（`type="phys"` 走目标 DEF，来源=被付与者、
   归属=标记方）。为此给 `LoseHpOpts` 增 `credit`，`Damage.ApplyHpLoss` 增可选 `credit` 参数（stats/PP/击杀归属/
   `damaged`/`fatal` 的 credit 均用 `cr = credit ?? source`），其余调用方行为不变。修复 `egirShip-high`。
6. **淤困寄生物**（`Content/EnemyFamilyElement.cs`）：补 0.4 的闪现到宿主格中心、`ab:parasiteAttached`
   (`noMove,selfBound`)、`teleport` fx，脱离/死亡时同时移除 `ab:parasiteAttached`。
7. **海沟实验体「伤害减免」**（`Content/ContentItems.cs` `HalfIdleBlock`）：由 `hit` 阶段乘 `mul` 改为 0.4 的
   `injury` buff（`item:<id>:fixedReduction`，`c.amount = max(0, c.amount - v)`）。旧的 hit 写法会把伤害先减到 0，
   从而跳过之后 buff 顺序里的闪避掷骰，污染 rng 流（standin-09 的 `acnipe` 风坠因此在 19.2s 失手，连锁全盘）。

### 结果

- `cmp040`：**total 56 match 56**（忽略 `rate` 事件）。
- 相对 0.3.1 基线的全量 `PARITY`：`FAIL 44`（19 kits + 24 goldendigest + 1 `items.install`）——全部是基线滞后；
  `items.install` 新增的差异即 0.4 的 `fixedReduction` buff（`want` 为 0.3.1 的 `[]`），随基线整体切到 0.4.0 消解。
- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。

### 下一步

- 按既定策略把 golden/kits/items 基线整体切到 0.4.0（含 `rate` 事件、`atkInterval`、新的 item buff），
  之后 `PARITY` 应回到全绿。\<不要在半途单独切换基线\>

## 第 703 批：golden / kits / items 基线整体切到 0.4.0（PARITY OK）

### 基线（0.4 代码 + 0.3.1 数据）

- `reference/parity/goldendigest.dump.json`：56 checks（46 bonds + 10 standins），由 0.4 `tools/golden.mjs`
  （`%TEMP%\golden-040.mjs`，导入 0.4 upstream 的 server 模块 + `reference/app/data`）跑出的摘要；
  `snaps` / `snapsFull` / `hooks` / `events` 全部按 0.4 输出。
- `reference/parity/kits.dump.json`：484 checks（tier 1–6 + 补位 + 自选），由 0.4 `content/kits/index.js` 生成。
- `reference/parity/items.dump.json`：5 checks，由 0.4 `content/items/battle.js` 生成（`itemStatMods` 在 0.4 里是模块私有，
  生成脚本按 0.3.1 的同名导出逐行复算该字段）。
- `reference/parity/golden.dump.json`（267 个场景定义）不变。

### 代码改动（补 0.4 的行为，才让 0.4 基线全绿）

1. **`rate` 事件**（events.js `_emitRateChanges`）：`Unit` 增加 `_rateDirty`（`Recalc` 比较新旧 `interval`）与
   `_rateSent`（`unitInfo` 用首个 `atkInterval` 播种）；`Battle.Step` 在 allies 之后、projectiles 之前新增 `rate` 阶段，
   发出 `['rate', id, Math.round(iv*1000)/1000]`。
2. **快照新增 0.4 字段**（events.js `snapshot`）：`bondTimers`（shared/bondTimers.js 的四条计时）、
   `motes`（snapshot.js `moteView`；4_25 魔王 `mem.motes` + `moteRing` 委托）、`face`（`mem.publishFacing`；
   敌人「心虚设计师」的 `faceCrshd` 现在置位并同步 `dir`）。插入位置与 JS 循环一致（含 `motes` 在 `charges` 之前的写法）。
3. **projectiles.js**：`removable` / `speedChangeable` 字段；`projectileStep` 钩子；飞行钩子里新生成的投射物下一 tick 才动。
4. **6_03 余**：S1 反伤改技能作用域 `observeInjury`（`yu:hostCounter`，byEnemyDamage + ignoreSelect）；
   火墙位置改「面朝方向前 0.5 格」；火墙「穿过」读 `damageApplied`；拦截改 `projectileStep`（宽 0.3，每次穿墙掷一次）；
   礼尚往来先元素伤害、再打 BUFF/MELEE/precomputed/dot 的法术持续伤害。
5. **7 个自选 operator kit 对齐 0.4**：`op-kalts`（S1 物理格挡 → `injury` buff 的 `c.block`）、
   `op-lmlee`（S3 范围外闪避 → `injury` buff）、`op-nian`（S2 铜印 → `observeInjury`；护盾破层改读 `block`）、
   `op-hsgma2`（S1 恶业苦果 → `observeInjury`；AST-X 攻击附加读 `damageOutput`/ADDITION，反伤常驻 `observeInjury`，
   两条都要求技能中或临死模式）、`op-thorns`（LOR-X 走 `LordArtsAddition`；S2 尖刺 → `injury` buff；毒伤改 BUFF/precomputed；
   LOR-Δ 改 `damageOutput`）、`op-wang`（去掉跟子装饰 token 与 `tokenSummon` 层；棋子 `mem.terrainImmune`，
   `Devices.RefreshUnit` 跳过）、`op-typhon` 的 `FIELD` 改按场地尺寸（19×21，`FIELD_ROWS/FIELD_COLS`）而不是画布 stride。
6. **2_16 拉普兰德**：kit 的 `install` 无条件挂 `LordArtsAddition`（倍率 0 时 helper 自跳过），与 0.4 结构一致。

### 结果

- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>` → **PARITY OK**（全部检查绿：
  kits 484、golden 267、goldendigest 56、items 5，以及其余各层）。
- `dotnet build src\Stronghold.Server\Stronghold.Server.csproj`：0 错误。
- 注：`rate` 事件已在基线里，`%TEMP%\cmp040.mjs` 里「忽略 rate」的临时口径不再需要（`atkInterval` 仍只作为播种值，
  未加进线上 UnitInfo —— 那属于别的基线批次）。

## 第 704 批：`atkInterval` 线上字段与 0.4 场地键 stride 侦察（本批未切换）

### 试验（已回退）

- 按 0.4 `snapshot.js` 在 `Snapshot.UnitInfo` 的 `golden` 之后加 `atkInterval`（三位小数；0 / 非有限时整条键丢掉），
  并用同一值播种 `_rateSent`（播种保留）。
- 用 0.4 `server` 模块 + 0.3.1 `reference/app/data` 生成 deploy（16 项）/ lifecycle（9 项）的 0.4 基线
  （`%TEMP%\dump-deploy-040.mjs` / `dump-lifecycle-040.mjs`，工具由 `tools/` 同名脚本改 import 与 OUT 得到）。
- 差异：deploy 10/16、lifecycle 6/9。除 `spawn` / `fieldMeta` 的 `atkInterval` 外，`occ` / `elevated` 的键全部不同。

### 根因：0.4 把「场地网格」直接当 sim 网格

- 0.4 `shared/constants.js`：`GEO.ROWS = 19 / GEO.COLS = 21`，`server/sim/constants.js` 的 `ROWS/COLS` 就是它们；
  `body.js` / `grid.js` / `ai.js` 的 tile key 是 `r * COLS + c`（21 进制）。
- 0.3.1（现 C#）：`ROWS = 45 / COLS = 60`（画布 stride），`Constants.g.cs` 同；两者键值不可比。
- 因此不能只切 dump：`occ` / `elevated` 这类键要 C# 一起换 stride。另：0.3.1 的 dump 夹具 `mkB` 自己用
  `tileR * 60 + tileC` 播种 `_occ`，在 0.4 下成了「幽灵占位」——临时 0.4 副本还要把夹具 stride 改成 21。

### 影响面（下一批的前置调查）

- C# 里 `Constants.ROWS/COLS` 共 **116 处**：一部分是 sim 键 / 边界，另一部分是画布（`Layout` / `Geo.CANVAS_*`），
  两者要分开处理。
- `tools/dump-*.mjs` 里带 stride / 键假设的约 **45 个**（deploy、lifecycle、grid、body、targeting、queries、
  displacement、groundpaths、status、traitmods、combat-metrics、prerecon、settle、result、records、pick、
  stageauthoring、surface、vfx-* 等）；vfx / layout / canvas 那一半可能继续用 45×60。
- 结论：`atkInterval` + deploy/lifecycle 基线必须与「sim 键 stride 45×60 → 19×21」同一批做；本批回退线上键，
  只保留 `_rateSent` 播种，保持全量对拍为绿。

### 顺带发现

- `artifacts\regression.ps1` 已落后于 P0（Forge 归档）：`smoke-mods` 因 welcome 不带 `mods` 直接崩、
  `handshake` 13/15（协议 2→1）。它目前不能当闸门，需随 P0 的套件裁剪一起更新。
- 该脚本是 UTF-8 无 BOM，Windows PowerShell 5 直接 `-File` 会解析失败（中文注释被按 ANSI 读）；用
  `[IO.File]::WriteAllText($dst, $txt, New-Object Text.UTF8Encoding($true))` 生成 BOM 副本即可运行。

### 验证

- `dotnet build src\Stronghold.Sim\Stronghold.Sim.csproj`：0 错误。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>`：**PARITY OK**。

## 第 705 批：0.4 引擎 dump 审计（核心 sim 全同；`area`/`mods` 移除需与对局基线同批）

### 审计方法

- 把 `tools/<tool>.mjs` 复制到 `%TEMP%`：import 前缀 `../reference/app/server|shared/` 改指
  `file:///D:/Stronghold-Protocol/上游/v0.4.0/...`，`ROOT` 固定为仓库，`OUT` 改到 `%TEMP%`，
  `dataDir` 指 `reference/app/data`（**0.4 代码 + 0.3.1 数据**），跑完与 `reference/parity` 比较。
- 夹具若自己写 `tileR * 60 + tileC`（`_occ` 等）必须改成 0.4 的 21 进制，否则会留下「幽灵占位」。

### 结果

- **0 差异**：skills 95、ai 54、professions 373、traitmods 10、generic 5、extensions 5。
- **status 49**：10 项红全部来自夹具 `_occ` 的 60 进制；夹具改 21 后 0 差异 —— C# 的阻挡行为与 0.4 相同。
- **battleinit 2/2、spec 1/8**：0.4 `buildBattleSpec` 不再带 `area` / `mods`，`fieldMeta` 不再带 `area`；
  C# 仍输出。试删后这两项转绿，但 `matchsession.ccunite:host`、`matchclientcombat.cc.*` 变红
  （它们的 0.3.1 基线里带 `mods` / `area`），故本批**回退**（代码与两份基线都恢复），保持全绿。
- **content**：0.4 删除了 `content/index.js` 的 `kitKeyOf`（kit 查找改按版本 / charId），工具要按新 API 重写。
- **damage**：0.4 删除了 `sim/damage.js`（→ `attack/*`），工具不能直接跑。
- 0.4 对局夹具现状：`matchsession` 的 `stats.unitStats` 从 Map 改成普通对象；`matchclientcombat._ccField`
  读 `this.data.config`（现夹具没有 `data`）。这两个基线要再生，先修夹具与 0.4 flow 差异。

### 结论 / 下一批边界

- 核心 sim（技能、AI、职业、特质修正、扩展）行为已与 0.4 一致。
- `spec.area` / `spec.mods` / `fieldMeta.area` 的移除，必须与 `matchsession`、`matchclientcombat` 的 0.4
  基线再生**同一批**做。
- 另一条：把 `Constants.ROWS/COLS` 直接从 45/60 改成 19/21 会红数千项（`grid` 的 6058 项由 45×60 表驱动）
  并让进程崩溃 —— stride 迁移要连同 `gen-constants` 的 0.4 来源、grid/body/键类 dump 一起重做。

### 验证

- `dotnet build src\Stronghold.Sim.Parity\Stronghold.Sim.Parity.csproj`：0 错误。
- 全量 PARITY（回退后）：**PARITY OK**。

## 第 706 批：0.4 审计工具入库 + 第二批结果（match 层仍是一个整批）

### 新工具

- `tools/audit-040.mjs`：把任一 `tools/<name>.mjs` 复制到 `%TEMP%`，import 改指上游 0.4.0、`ROOT` 固定仓库、
  `OUT` 改到 `%TEMP%`、`dataDir` 指 `reference/app/data`；跑通后与 `reference/parity/<同名>.dump.json` 逐项比较。
  `--fix-stride` 会把临时副本里的 `* 60 +` 换成 0.4 的 `* 21 +`（夹具键假设）。
  用法：`node tools/audit-040.mjs [--fix-stride] dump-tokens dump-status …`

### 第二批结果（0.4 代码 + 0.3.1 数据）

- **0 差异**：combat-metrics 1、battle-waves 1、battle-run 1、tokens 41、support-meta 3、items-meta 7；
  首批的 skills / ai / professions / traitmods / generic / extensions 亦为 0；status 49 在 `--fix-stride` 下 0。
- **specresult 1**：0.4 删除了 `_perPlayer.marks`（`resultDigest` / `compactResult` 不再带 marks）。
  C# 仍实现 marks（`Battle.Lifecycle`、`MatchCombat`、`MatchPlayerState`、`MatchFields`、`ProtocolExtras`），
  且 `matchcombat` / `matchfields` / `protocolextras` 基线含 marks —— 与 match 层同批移除。
- **devices 1/16**：炮台的 `keys` 是 60 进制 vs 21 进制 —— 纯 stride 夹具差异，行为一致。
- **matchclientcombat**：夹具补 `data: gd` 后可在 0.4 跑；33 项里 5 项差异：
  4 处是 spec 不再有 `mods`；`cc.1` 是 0.4 不再把 battleId 尾部的 `+` 洗成 `-`（0.3.1 `clientCombat.js:43` 的正则）。
- **matchsession**：0.4 删除了 `bossAreaOf` / `bossAreaRectOf` / `bossAreaMidOf` / `deployLayoutOf` 等 match infra
  方法（big-map / boss-area 移除），夹具要重写、基线要重设 —— 不是一个可以顺手改的项。
- **players**：依赖 `shared/layout.js`（0.4 删除），工具需重写。
- **enemies-core**：`absorbArts` 在 0.4 已改为伤判 buff（第 697 批 C# 已移植），工具要跟着改。
- **battle**：`_chargePackCall` 在 0.4 的插件预算重构里被移除。

### 结论

- 核心 sim 已与 0.4 全同；match 层（marks / area / battleId / boss-area / layout）是一个成批迁移：
  `spec.area`/`spec.mods`/`fieldMeta.area` 的移除、`_ccField` 的 battleId、marks 的退场、boss-area 与
  big-map 的移除必须一起做，并同时再生 `matchsession` / `matchclientcombat` / `matchcombat` / `matchfields`
  / `protocolextras` 等基线。
- 本批未改运行时代码；全量 PARITY 仍为 **OK**。

## 第 707 批：match 层 0.4 审计矩阵与迁移批次划分

### 能在 0.4 上直接跑的工具（`node tools/audit-040.mjs <tool>`）

| dump | 差异 | 性质 |
|---|---|---|
| matchreports 18 | 0 | 已对齐 |
| matchfields 38 | 3 | 全部是 `_perPlayer.marks` 退场 |
| matchintents 5 | 1 | 0.4 的意图表新增 `ps.buy/refresh/freeze/levelUp/sell/move/...`（并重排） |
| matcheffectdispatcher 21 | 6 | `builtinAdapter` 的 deployCap 9→8；`bandCtx` 的 hand / log / offers / pending；`itemCtx` 的 counter / funds |
| matchclientcombat 33 | 5 | 4×`spec.mods` 退场；`cc.1` battleId 不再把 `+` 洗成 `-` |
| specresult 1 | 1 | `marks` 不再进 resultDigest / compactResult |

### 被 0.4 模块重构挡住、需要先改夹具/工具

- `matchsession`：0.4 删除了 `bossAreaOf` / `bossAreaRectOf` / `bossAreaMidOf` / `deployLayoutOf` 等 infra 方法。
- `matchcombat` / `players` / `matchplayeritems`：依赖已删除的 `shared/layout.js`、`shared/equipSlots.js`。
- `protocolextras`：`P.isQuickId` 在 0.4 已移走（协议助手重构）。
- `matchmetapack`：`server/match/metaPack.js` 已删除。
- `matchunite`：`server/match/unite100.mjs` 已删除（第 664 批的 100 席联防整块重构）。
- `matchprep`：`prepDeadlineSeconds` 已改名/移走。
- `battle`：`_chargePackCall` 被插件预算重构移除。
- `enemies-core`：`absorbArts` 已改为伤判 buff（C# 已按 697 批移植，工具待改）。

### 迁移批次建议（按依赖顺序）

1. **marks 退场**：`Battle.Lifecycle` 的结果字段、`MatchCombat`、`MatchPlayerState`、`MatchFields`、
   `ProtocolExtras` 的校验与上限；同批再生 `matchfields`，并等 `matchcombat` / `protocolextras` 工具修好后一起切。
2. **spec 瘦身**：`area` / `mods` / `fieldMeta.area`（第 705 批已试过，改动本身很小）；同批 `_ccField` 的
   battleId 去洗字符；再生 `matchclientcombat`、`battleinit`、`spec`。
3. **big-map / boss-area 退场**：`Layout` 的 canvas / bossAreas、match infra 的 `bossArea*` / `deployLayout*`；
   这是 `matchsession`、`players`、`matchcombat` 的前置。
4. **意图表**：补 `ps.*` 的 0.4 意图并重排（`matchintents`）。
5. **effect dispatcher**：`builtinAdapter` / `bandCtx` / `itemCtx` 的 0.4 口径（`matcheffectdispatcher`）。

### 验证

- 本批只跑审计工具，未改运行时代码；全量 PARITY 仍为 **OK**。

## 第 708 批：内容 / 支援层 0.4 审计（两处真实差异都在 prep 层）

### 结果

- **0 差异**：garrisons 12、choices 9、bands 12、extensions 5、validatedata 34、validaterefs 45
  （后两个工具直接写 `reference/parity/`；0.4 输出与现基线逐字节相同，无需切换）。
- **support 11 → 4 项差异**：0.4 的 `unitBonds` 只认 `def.bonds` ∪ 变形同构体授予；
  `trait.grantsBonds` 与 `pieceData.bondGrants` 都不再计入（`unit.bonds` 少了 yanShip / kazimierzShip，
  `unit.member.grant` / `trait` 变 false）。0.3.1 数据里**没有任何棋子**带 `trait.grantsBonds`，真实对局零影响；
  但 `support` / `ui-bonds` / `matchbondsmeta` / `matchplayerprep` 的夹具都手工造了它，C# 侧要改就得连这些基线
  一起切，属于 prep 层同批。
- **dsl 12 → 1 项 `dsl.mentor`**：0.4 删掉了特训 / 教官的 DSL 附加（`traineeMentor` 在 0.4 simdata 已不存在），
  C# 仍实现 —— 与 prep 层同批退场。
- **bonds 工具跑不了**：依赖 `content/bonds/dataDriven.js`（0.4 删除，拆成 regulation 等模块），需重写后再审计。

### 工具加固

- `tools/audit-040.mjs` 现在会在运行前记录 `reference/parity/*.json` 的 mtime；若工具绕过 `OUT` 直接写仓库
  （`dump-validatedata` / `dump-validaterefs` 就是这样），会打印告警提示用 `git checkout --` 还原。
  本次两者写入内容与基线逐字节相同，工作树无改动。

### 验证

- `node tools/audit-040.mjs dump-validatedata` → 告警 + 无差异；`dump-tokens` 41/41 全同。
- 未改运行时代码；全量 PARITY 保持 **OK**。

## 第 709 批：match / prep 迁移执行清单（可直接照做）

原则：每一组都必须「C# 改动 + 同组基线再生」一起做，否则全量对拍会红。

### 1) marks 退场

- C# 触点：`Battle.Lifecycle.cs:313`（结果字段）、`Damage.cs:53`（per-player marks）、
  `MatchCombat.cs:501-505`（battle→prep 转移）、`MatchPlayerState.cs:190/1514`、
  `MatchFields.cs:681-694`（结构校验）、`ProtocolExtras.cs:24/139`（上限与校验）、`MatchEffectCtx.cs:241`（读取器）。
- 基线：`matchfields`（工具可在 0.4 跑）、`specresult`（可跑）；`matchcombat` / `protocolextras`
  需先按 §工具重写才能再生。

### 2) spec 瘦身

- C#：`Spec.cs:83`（area 写出）、`:127`（mods 写出）、`:242`（decode area）；`Battle.Init.cs:26/189`
  （options.area 与 Battle.area）；`Battle.Events.cs:125/259`（fieldMeta.area）；Parity `Program.cs:7368`
  （battleinit 快照）。另：`MatchClientCombat.cs:143` 的 battleId 去洗字符删除。
- 基线：`battleinit` / `spec`（0.4 可直接生成）；`matchclientcombat`（夹具加 `data: gd` 后可跑，5 项差异即本组）。

### 3) 授予来源（support）

- C#：`ContentSupport.cs:230-254` 的 `UnitBonds` 去掉 `trait.grantsBonds` 与 `pieceData.bondGrants`，
  缓存键只留 items + morph；`Morph.cs:155-163` 的 `MemberBonds` 不再并 `GrantedBondsByTrait`
  （调用方 `OperatorTraits.cs:438`、`MatchBondsMeta.cs:36`、`UiBonds.cs:125` 同步）；
  `SimData.cs:1171` 与 `MatchPlayerPrep.cs:65-78/137-173/207-210` 的 piece 授予要随 0.4 prep 模型重审。
- 基线：`support`（可跑）、`ui-bonds`、`matchbondsmeta`、`matchplayerprep`。

### 4) 特训 / 教官退场

- C#：`ContentMentor.cs`、`ReconTrain.cs`、`Content.cs` / `MatchPlayer*` 的 mentor 分支、`SimData` 的
  getTrainee 路径（13 个文件）。
- 基线：`dsl.mentor`（dsl 工具可在 0.4 跑）。

### 5) big-map / boss-area

- C#：`Layout.cs`（canvas / bossAreas / BenchOf area）、match infra 的 `bossArea*` / `deployLayout*`。
- 工具重写：`matchsession` / `players` 依赖已删模块；`matchcombat` 依赖 `shared/layout.js`。

### 工具重写（0.4 已删 / 改名）

- `shared/layout.js`、`shared/equipSlots.js`、`server/match/metaPack.js`、`server/match/unite100.mjs`、
  `content/bonds/dataDriven.js` 均已不存在：对应 dump（players、matchplayeritems、matchmetapack、matchunite、bonds）
  要按 0.4 归属重写。
- `shared/protocol.js` 不再导出 `isQuickId`（改为内部 `isId`，≤64）；protocolextras 要按 0.4 的导出面重写。
- `matchprep` 的 `prepDeadlineSeconds`、`battle` 的 `_chargePackCall`、`enemies-core` 的 `absorbArts`
  均已在 0.4 改名 / 移除。

### 验证约定

- 每组完成后：`node tools/audit-040.mjs <受影响 dump>` 应为 0 差异；再跑全量 `PARITY OK`。

## 第 710 批：回归闸门现状（自起服务器套件）

- `artifacts/regression.ps1:121` 的自起服务器套件原本 `Run-Suite $suite @()`，服务器使用工具里的旧默认 app 路径
  （`..\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`，迁移后不存在）。已改成
  `@('--app', $app)`（`$app` 是 D:\Ark 那份 Forge 发行包）。
- 改后复测仍失败：`smoke-testmode` 请求超时、`smoke-content-set` 返回非 JSON。说明这些套件另有 P0 遗留
  （协议 2→1、Forge 功能归档、夹具路径），回归闸门目前仍不可用；需要按 P0 的套件裁剪单独处理，不属于 0.4 对拍主线。
- 未改运行时代码；全量 PARITY 保持 **OK**。

### 补充观测（junction 之后）

- 已建 junction `D:\Stronghold-Protocol\工作区\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64`
  → `D:\Ark\...\app` 所在目录（`New-Item -ItemType Junction`）。`smoke-studio-create` 不再崩溃：**74/103 PASS**，
  失败集中在「后两边文件树相同」的模板（art / spine / voice / audio / numbers / operator / dsl 等）。
- `smoke-testmode` / `smoke-traffic` / `smoke-voicecdn` 仍报 `[server] app directory not found: <junction>\app`，
  即使 `Test-Path <junction>\app` 为 True（工具/server 侧的路径判定另有问题，疑似解析真实路径后丢失中文目录段）。
- `smoke-content-set` 仍返回非 JSON、`smoke-transport` 0/3。回归闸门维持「不可用」，继续按非主线处理。

## 第 711 批：0.4 工具面收窄（protocolextras / matchfields / specresult）

### 结论（先看这个）

- **protocolextras 已整批切到 0.4**：工具按 0.4 导出面重写，基线由 0.4 代码重新生成，C# 同步收窄；
  全量对拍 **PARITY OK**，且 `%TEMP%` 复跑与基线**逐字节相同**（sha256 `D1D949…B04`）。
- **matchfields / specresult 基线切到 0.4**：两处差异都只有 `marks`（客户端结果校验 / b.result 压缩），
  C# 同步删除；`audit-040` 复跑 `diff=0`。
- `marks` 的**战斗→休整期通道**（`PlayerBattleStats.marks`、`SetBattleMark`、`StatsView`、`MatchCombat.FinishCombat`、
  `MatchPlayerState.marks`、ctx `mark`）**仍未退场**：`matchsession.dump.json` 的 `ccfinish` 快照里含
  `\"marks\"`，该基线目前无法用 0.4 生成（见下），所以这批只收了「线上形状 / 校验 / 压缩」三处。

### 0.4 删除面（本批确认）

- `shared/protocol.js`：`CHAT_LIMITS` / `QUICK_MSG_LIMITS` / `CHAT_MODES` / `PACK_MSG_LIMITS` /
  `APPEARANCE_LIMITS` / `DEV_ACTIONS` / `AVATAR_DATA_RE` / `AVATAR_PATH_RE` / `isQuickId` / `isQuickArg` /
  `isChatMode` / `isAppearanceAvatar` / `isAppearanceMsg` 全部不存在；`RESULT_LIMITS` 去掉 `marks`；
  `isPerPlayer` 不再校验 `marks`（`tempLayerGains` / `commandChests` 变成可选）。
- `server/match/effectsMeta.js`：ctx 去掉 `mark` / `pieceData` / `setPieceData` / `addLp`，`recon()` 整块退场；
  新增 `hook` / `phase` / `gd` / `seedFor` / `grantBondRefresh` / `sellPrice` / `tempLayers` / `convertTempLayers` 等。
- `server/match/PlayerState.js`：`stats.unitStats`（Map）删除，新增 `stats.perfectStreak`；`deployCapBonus` 缺省 0；
  `setBattleMark` 整个函数没了。
- `Match` 实例方法：`bossAreaOf` / `deployLayoutOf` / `bossAreaRectOf` / `bossAreaMidOf` / `normalSideOf` /
  `normalGroups` / `dualNormal` / `removedBonds` 都不存在（`bossGroupOf` / `deployFieldOf` / `deployMapFor` 还在）；
  `devExtraEnemies` / `devEnemyOverrides` / `reconTrialSpawns` 也没了。
- `server/match/match/combat.js`：`_normalFieldId` / `dualColOffset` / `_normalGroupOpts` / `_normalPairOpts` 删除；
  `_normalOpts(ps, {preview, board})` 不再有 `side`/`colOffset`/`stageRoutes`/`mid`/dev/recon，`withBounties` 不传 side。

### 代码 / 基线

1. `tools/dump-protocolextras.mjs`：只保留 0.4 的 constants（`RESULT_LIMITS` / `SKIN_LIMITS` / `CHAR_ID`）与
   `results` / `skinIds` / `charIds` / `skinSel` / `checkSkin` / `operatorIds` / `cultivation` /
   `potentialChanges` / `unitStats` / `unitStatsS` 十段。
2. `src/Stronghold.Sim.Parity/ProtocolExtrasParity.cs`：同步只比较上述十段；常量只比三项。
3. `src/Stronghold.Sim/Sim/ProtocolExtras.cs`：`RESULT_LIMITS` 去掉 `marks`；`IsPerPlayer` 去掉 marks 子句。
   （`IsQuickId` / `IsQuickArg` / `IsChatMode` / `IsAppearance*` 保留——`ProtocolC2S.cs` / `Lobby.cs` 还在用，
   它们的基线仍是 0.3.1，等协议层整批切。）
4. `src/Stronghold.Sim/Sim/Match/MatchFields.cs`：删除客户端结果的 `marks` 白名单与写回（0.4 fields.js 没有）。
5. `src/Stronghold.Sim/Sim/Spec.cs`：`CompactResult` 去掉 `MarksOf` 与 `pp["marks"]`。
6. 基线再生：`reference/parity/protocolextras.dump.json`、`matchfields.json`、`specresult.dump.json`
   （后两个由 `node tools/audit-040.mjs …` 的 `%TEMP%` 输出直接覆盖）。

### 工具侦察（下一批要用的）

- `tools/dump-matchsession.mjs` 已做**行为中性**的 0.4 兼容加固：`stats.unitStats ?? []`、
  `bossArea*/deployLayout*/bossAreaRect*/bossAreaMid*/normalSideOf/normalGroups/dualNormal` 缺失时回退 null、
  `removedBonds` 缺失时 null。用 HEAD 版与本版在**当前 0.3.1 reference/app** 下复跑，输出哈希相同
  （`FE86D6…53`），但都**不等于**仓库里的 `matchsession.dump.json`（`975E76…E8`）——说明该基线不是当前
  `reference/app` + 当前工具生成的（工具/基线已漂移，之前批次只改过 fixture）。切 matchsession 前必须先定
  它的生成环境，否则 `audit-040` 的比较不可信。
- `audit-040` 对 `checks[0].{spec,outs}` 形状（protocolextras）只能做弱比较；本批改用 sha256 复核。
- `matcheffectctx` 在 0.4 下撞到 `c.mark` / `c.pieceData` / `c.addLp` / `c.recon` 四处删除；本批只做了侦察，
  **已回退**对 `MatchEffectCtx.cs` / `MatchEffectCtxParity.cs` / 工具的所有改动（否则会和 0.3.1 基线互锁）。

### 验证

- `node tools/audit-040.mjs dump-matchfields dump-specresult` → 两者 `diff=0`。
- `node tools/audit-040.mjs dump-protocolextras` → 与基线 sha256 相同。
- `dotnet run --project src\Stronghold.Sim.Parity -c Release -- <root>` → **PARITY OK**
  （protocolExtras 11 组、matchfields 38 项）。

### 下一步

1. **matcheffectctx 整批重写**：工具删 `mark`/`pieceData`/`addLp`/`recon` 段，C# ctx 与 parity 同步删；
   需要先确认这些 DSL 动词在 0.3.1 内容里有没有真实使用者（有就先记录为混合态已知项）。
2. **定 matchsession 基线来源**：比对 `reference/app` 的 git/mtime 与基线生成时的工具版本；确定后再谈
   `stats` 形状（`unitStats` 删除 + `perfectStreak`）与 marks 通道退场。
3. `matchcombat` / `protocolextras` 之外仍被 0.4 删除面挡住的工具：`players`、`matchplayeritems`、
   `matchmetapack`、`matchunite`、`matchprep`、`battle`、`enemies-core`、`bonds`、`content`、`protocolc2s`。

## 第 712 批：工具面收窄（二）——effectctx / battle / matchprep / infrarules / enemies

本批把「只差一两个被删 API」的工具全部切到 0.4，每组都是「工具删段 + C# 同步 + 基线再生 + 全量绿」。

### 1) matcheffectctx（15 项）

- 0.4 `effectsMeta.js` 的 ctx 删掉：`mark`、`pieceData`、`setPieceData`、`addLp`、`recon`、
  `destroyItem`、`offerReconDecision`（`destroyPiece` / `grantBondRefresh` 等仍在）。
- 工具：`BATCH_KEYS` 去掉 `mark/pieceData/setPieceData/addLp`；counters 去 mark/pieceData 探针；
  economy 去 addLp；writes2 去 `recon`/`destroyItem`（副作用少了，`hand` 里那一件装备不再被销毁，
  新基线里保留）；effects 去 `offerReconDecision`；fake `m` 补 `chessExcluded` / `bondChoice`。
- C#：`MatchEffectCtx.cs` 删同名 7 个键；`MatchEffectCtxParity.cs` 同步删探针。
  （0.3.1 内容/数据里 grep 无这些动词的真实使用者，只有 support/index.js 的一行注释提到 `ctx.mark`。）

### 2) battle（42 项）

- 0.4 删除插件调用预算：`_chargePackCall` / `_declarePackBudget` / `_withPackScope` / `_packRolled`
  都不在了。工具第 5 节（pack.* 5 项）整段删除；`Program.CompareBattle` 里对应的两段删除
  （该处按**位置**比较 name，必须两边同删）。
- 运行时 `Battle` 的 pack 预算代码保留（服务器插件安全可能还在用；等插件层整批再看）。

### 3) matchprep（17 项）

- 0.4：`prepDeadlineSeconds()` 删除；`enterPrep` 改为
  `const secs = this.soloUntimed ? null : this.gd.prepTime(this.round)`；`prepDeadline` 先
  `ps.autoPickCommands()`；`endPrep` 不再看 `devBossRound`（只有 `gd.bossRound`）。
- 工具：删 `SECONDS` 段；fake ps 补 `autoPickCommands` / `gd.band` / `m.round` / `shop` / `stats` / `bonds`
  （0.4 `beginCommandPrep → syncCommand` 要读它们）。
- C#：`MatchPrep` 接口去掉 `PrepFallbackGuard` / `DevBossRound`，新增 `SoloUntimed` / `AutoPickCommands`；
  删 `PrepDeadlineSeconds`；`EnterPrep` 用新口径；`PrepDeadline` 调 `AutoPickCommands`；`EndPrep` 去 dev 分支。
  `MatchRoundStartHost` 补两个显式实现（`ps.AutoPickCommands()`）；`MatchPlayerState` 新增
  `AutoPickCommands()`（0.4 `player/commands.js`：最多 16 份草稿，`rngMeta.Int(cards.Count)`）；
  `MatchAudit.CheckEnterPrep` 改用 `soloUntimed ? null : Gd.PrepTime(round)`。

### 4) matchinfrarules（24 项）

- 0.4 `infra.js` 只剩 `soloUntimed`：`hasReadyableHuman` / `prepUntimed` / `prepFallbackGuard` /
  `prepDeadlineSeconds` 全部删除。
- 工具 `flags.N` 只留 `soloUntimed`；`deadline.N` 段删除；`MatchInfraRules.PrepDeadlineSeconds` 与
  `MatchInfraRulesParity` 的 deadline 段删除。
- **保留**：`MatchInfraRules.HasReadyableHuman/PrepUntimed/PrepFallbackGuard` 与 `MatchSession` 的同名公开面
  —— `matchsession.dump.json` 仍含这三个字段（3 处），该基线暂时不能再生。

### 5) enemies-core（7 项）

- 0.4 删除 `content/enemies.js` 的 `absorbArts` 与 `expectedFinal`（伤害助手并入 attack/*）。
- 工具 `helpers.damage` 去掉 `absorbed` / `cancel` / `amount` / `fin`；C# `EnemiesParity` 同步；
  `Enemies.cs` 删除 `AbsorbArts` / `ExpectedFinal` 两个只剩对拍用的方法。
- 注意：该工具的输出文件是 `reference/parity/enemies.dump.json`（不是 `enemies-core.*`）。

### 验证

- `node tools/audit-040.mjs dump-matcheffectctx dump-battle dump-matchprep dump-matchinfrarules dump-enemies-core`
  → 五者全部 `diff=0`，且 `%TEMP%` 输出与基线 **sha256 逐字节相同**。
- `dotnet run … -c Release` → **PARITY OK**（matcheffectctx 15、battle 42、matchprep 17、
  matchinfrarules 24、enemies 7）。

### 仍未解

- `matchsession.dump.json` 的生成环境漂移（见 711）；`marks` 通道、`stats.unitStats`、`devBossRound`
  （MatchDevHost / MatchPhaseFlow / publicView 仍在用）要等 matchsession 一起切。
- 仍跑不动的工具：`players`、`matchplayeritems`、`matchmetapack`、`matchunite`、`matchcombat`、
  `bonds`、`content`、`protocolc2s`、`matchprerecon`。

## 第 713 批：matchsession 基线漂移的根因（侦察）

- `reference/app/` 在 `.gitignore` 第 2 行被忽略：0.3.1 的 JS 源码树**不在版本控制里**，
  基线生成后它可以被整体替换而 git 看不出。
- 当前 `reference/app/server/match/match/prep.js` 与 `D:\Ark\Stronghold-Protocol-Forge-0.19.1-0.3.0-win-x64\app`
  同名文件大小 / mtime 完全相同（11054 字节，2026-10-21 00:37:09），说明磁盘上这份就是 Forge 发行包。
- 用 **7 个历史提交**（82cb710 … fabec9b）各自版本的 `tools/dump-matchsession.mjs` 在当前 app 上复跑，
  输出哈希分别是 `D6146BB9 / 28A965E7 / CA3762E2 / EC24B77F / 0223D97D / 1D12FC85 / FE86D6E4`，
  **没有一个**等于基线 `975E7698`。结论：`matchsession.dump.json` 不是当前 app + 任何近期工具生成的，
  它来自更早的、已丢失的 0.3.1 源码树（或另一份数据目录）。
- 影响与对策：
  1. 不能再用「0.3.1 工具 + 现 app」验证 matchsession，也不能靠它反推 0.4 的增量；
  2. 切 matchsession 只能**直接以 0.4 重新生成**，然后按新基线的用例逐条迁移 C#（`MatchSessionParity` 2503 行）；
  3. 在此之前，凡是只在 matchsession 里出现的字段（`marks` 通道、`stats.unitStats`、`devBossRound` 在
     prep/公开面里的分支）都不能动。
- 本批只做侦察与工具加固（`dump-matchsession.mjs` 的 `unitStats` 回退、big-map/infra 缺失方法回退、
  `removedBonds` 回退），未改基线、未改运行时；全量 PARITY 仍 **OK**。

## 第 714 批：matchsession 0.4 基线试生成 + 差异矩阵（执行地图）

### 工具状态

- `tools/dump-matchsession.mjs` 现在能在 0.4 下跑：`stats.unitStats ?? []`、big-map / infra 缺失方法回退、
  `removedBonds` 回退；宿主段改为 `HOSTS` 表 + `try/catch`，缺失子系统只跳过并打印 `skip <name>: <msg>`。
- 0.4 下结果：**37 items**，只跳过 `devHost`（`m.devExtraEnemies` 不存在）与 `uniteVariantHost`
  （`startUnite(plans)` 的 100 席结构不存在）。
- 0.3.1 下仍是 39 items、输出哈希 `FE86D6E4`（与 HEAD 版一致）→ 改动对现有基线中性。
- 另一处加固：`tools/dump-matchpublicview.mjs` 的假 ps 补 `stats: { perfectStreak }`（0.4 `_avatarView` 会读），
  0.3.1 输出与基线**完全相同**。

### 0.4 试生成 vs 现有（孤儿）基线：39 项里 27 项不同

按性质分组（`node %TEMP%\dump-matchsession-040.mjs` + 逐项 `canon` 比较的原始输出）：

1. **big-map / boss-area（infra 4 项）**：`bossArea` / `bossRect` / `bossMid` 由对象变 `null`，
   `deployLayoutIsMap` 等字段消失；`deadline` 数值随 `prepTime` 口径变化。
2. **publicView（coop / mixed / variant 及多数宿主快照）**：`bench` 由 `{hand,temp}` 变 `null`；
   `removedBonds` 删除；`dev` / `devNextKind` 删除；部分玩家条目去掉 `team`；`bossRound` 改由
   `gd.bossRound`（不再被 devBossRound 覆盖）。
3. **PlayerState / 私有面**：`support` 缺省由 `[]` 变 `null`；`reconTraining` 删除；
   `stats.unitStats` 删除（`perfectStreak` 新增）；`marks` 变 `null`（`ccfinish:host`）。
4. **intents / gates**：`g.publicFull` 从 ok 变 `BAD_MSG`；`platform:gates` 里 `m.setSupport` 已不存在
   （`thrown: m.setSupport is not a function`）。
5. **战报**：`platform:startError` 的 `mvp` 字段删除。
6. **联防**：`ccunite:host` 的 spec 里 `mods` 变 `null`。
7. **RNG / 内容驱动**（不是单纯代码迁移，先别当 0.4 语义硬改）：
   `setupvote:*` 的 `bannedChess`、`bandDraft:host` 的 p2 band/lp、`preRecon:host` 的 choices、
   `prepBot:host`、`round:host` 的 support 列表 —— 都是抽取序列/内容表差异，需逐条判定是 0.4 逻辑还是
   0.3.1 数据在 0.4 下的自然结果。

### 下一批（match 层）的执行顺序

1. **PlayerState / 私有面 + publicView**：`stats`（删 `unitStats`、加 `perfectStreak`）、`support` 缺省、
   `bench`、`removedBonds`、`dev*`、`reconTraining`；同批再生 `matchpublicview`（4 项差异）并接收
   matchsession 里的同名快照。
2. **marks / 授予来源 / 特训**（第 709 批 1/3/4 组）：`ccfinish:host` 的 `marks`、`MatchCombat` 转移、
   `SetBattleMark`、`ctx.mark` 一起退场。
3. **big-map / boss-area**（第 709 批 5 组）：infra 4 项 + `Layout`。
4. **intents / gates / 战报 / 联防**：`publicFull`、`m.setSupport`、`mvp`、unite spec `mods`。
5. **RNG 驱动项**：在 1–4 完成后逐条对照 0.4 代码确认，再决定是否切。

约定不变：每一小组「C# + 对应基线」一起改；matchsession 的 27 项在切换前保持现状（现有基线是孤儿，
但仍在绿）。

### 附带：protocolc2s 试跑与审计加固

- `tools/dump-protocolc2s.mjs` 现在跳过 0.4 已删除的消息类型（`if (!P.C2S[type]) continue`），可在 0.4 下跑通；
  但它的基线是**单个大 check**（`spec` / `outs` 全量 canon），切到 0.4 等于整张 C2S/S2C/EV 表 + 全部样本
  一次换完，C# `ProtocolC2S` 要同步重写。本批只试跑，基线已用 `git checkout --` 还原，留作后续独立批次。
- `tools/audit-040.mjs` 补了一条 OUT 改写规则：`resolve(ROOT, 'reference/parity', '<file>')` 的三参写法
  也会重定向到 `%TEMP%`，避免再出现工具直接覆盖仓库基线（本批 protocolc2s 就是这种写法）。

### 补充：工作区里的 matchsession 基线本身也不是 HEAD 版

- `git diff reference/parity/matchsession.dump.json`：工作区版（`975E7698`，mtime 2026-11-30 23:20）
  相对 HEAD（`4D566F93`）有 4 项差异，全部是**之前会话手工/半自动补的**：
  `coop` / `mixed` / `variant` 的 bond 池多了 `bond:kjeragShip`、`bond:skillfulShip`；
  `ccunite:host` 的棋子私有面补了 `handPieces: []`。
- 也就是说这份基线是「HEAD + 4 项补丁」，而 HEAD 版本身也无法用当前 app 复现（见 713）。
  切 0.4 时这 4 项补丁会一起消失，不需要保留。

## 第 715 批：match 层 0.4 迁移开工（树处于迁移中，PARITY FAIL 33）

### 工作方式

- 新增 `tools/parity040.mjs`：在 `%TEMP%/sp040-root` 搭影子根（复制 `reference/app`、`fixtures`、`parity`），
  把 `reference/parity-040/` 里的同名基线覆盖进去后跑对拍——用来“预览离 0.4 目标还差什么”，不动仓库基线。
- 迁移本身直接改运行时与仓库基线：`matchsession` / `matchpublicview` / `matchplayerviews` 已切到 0.4 输出；
  `matchviewprep` / `matchcombat` / `matchintents` 仍是旧基线，所以现在 **PARITY FAIL 33**（下面列）。
  这是本次大迁移的中间态，不再有“整棵树绿”的假象。

### 已落地的 0.4 语义

1. **publicView**（`MatchPublicView.cs`）：删 `removedBonds` / `dev` / `devNextKind` / `recon` 块 / 玩家行 `team`；
   `bossRound` 恒 `gd.bossRound`；`lastRound` 恒 `gd.lastRound`（不再有 dev 999）。`matchpublicview` 基线已切换并绿。
2. **privateView**（`MatchPlayerViews.cs`）：`shop` 新增 `layout`（`ps.shop.layout || gd.ShopSlots(level)`）；
   删 `reconTraining`、`support` 块、槽位 `support` 标记、`stats.itemMerges`、`normalMate`；
   `personalChoice` 不再有 recon 分支（一律按 bountyCard 渲染）。`matchplayerviews` 基线已切换并绿。
3. **pieceView**：删 `itemData`（装备继承数据）；召唤物加 `skin`（0.4 `tokenSkin`：持有者的外观，自选用 pick 的 charId）。
4. **prep 场地元数据**（`MatchViewPrep.cs`）：普通场地不再有 `side`，矩形固定 `GEO.NORMAL_RECT`；
   首领场地固定 `GEO.BOSS_RECT` + `side: g.side`，删 `area`/`seat`/每人矩形；`BossMateView` 改走单参数
   `OnBossHalf(side, u)`（只剩 `bossFieldPlacement`）。
5. **战斗→休整 marks 通道退场**（`MatchCombat.FinishCombat`）：不再把 `pp.marks` 写进 `ps.marks`
   （`ccfinish:host` 期望 `marks: null`）。
6. **意图**（`MatchIntents.cs`）：删除 `g.publicFull`（0.4 无此消息 ⇒ BAD_MSG）。
7. **state / 基线的配套**：`MatchSessionParity` 的 `bench` 置 null、infra 的
   `bossArea/bossRect/bossMid/normalSide/normalGroups/dualNormal` 置 null、`deployLayoutIsMap` false。

### 当前 PARITY FAIL 33（按原因分组）

- `matchviewprep.*`（7）：工具仍依赖已删的 `shared/layout.js`（大战场），需重写后切 0.4。
- `matchcombat.finish.2/6`（2）：工具仍依赖 layout.js；`finish` 已不再有 marks。
- `matchintents.case.all`（1）：0.4 删了 `g.reconChoice/reconContinue/reconTrain/reconTrainCancel`，
  用例表与 C# 路由要一起收窄（0.4 的日志里 `ps.*` 顺序后移）。
- `matchsession.*`（23）：
  - `coop/mixed/variant`：`bench` 已修，仍差公共帧/私有帧的其它 0.4 差异（见 714 分组）。
  - `*:infra`：infra 已置空，仍差 `deadline` 等（`prepTime` 口径已切，需再核对）。
  - `platform:startInfo/startError/gates`：`support` 缺省 `[]→null`、`mvp` 删除、`m.setSupport` 不存在。
  - `setupvote:*` / `bandDraft:*` / `preRecon:host` / `prepBot:host` / `round:host`：RNG/内容驱动差异，
    需逐条对照 0.4 逻辑（recon/band draft 部分要整块退场）。
  - `ccfield:host` / `ccunite:host` / `rehearsal:*`：`m.field side`、unite spec `mods`、rehearsal 候选数 3→5。

### 下一步（继续按此顺序）

1. `matchintents`：删 4 条 recon 意图 + 同步更新工具用例，切基线。
2. `support` 退场（`PlayerState.support/supportGranted/SetSupport`、`MatchBootstrap.supportSupply`、
   `platform.setSupport`、私有帧/平台快照的 `support`）：一起改，覆盖 `platform:*`、`round:host`、`pause:*`。
3. 删 `mvp`（`platform:startError`）；删 `m.field` 的 `side`（`ccfield:host`）；unite spec 去 `mods`。
4. `matchviewprep` 工具重写（大战场夹具改 19×21）→ 切基线；`matchcombat` 工具重写 → 切基线。
5. RNG/内容驱动项最后处理（recon/band draft 整块退场后多半自然消失）。

验证约定：每完成一组，先 `node tools/parity040.mjs` 看目标是否收敛，再在仓库跑全量对拍；
中间态允许 FAIL，但每次提交的改动必须让 FAIL 数**单调下降**。














---

## 第 716 批：终局面 / 备战侦察 / 开战选项 / 消息整帧 / 重抽冷却 / BattleSpec（继续对齐 0.4）

### 已完成（全部转绿或已切 0.4 基线）

- **matchfinish（4）**：0.4 `finish` 不再写 `logInfo("settled …")`。删掉 `MatchFinish.Finish` 的日志行，
  并从 `IMatchFinishHost` 去掉 `RoomCode/Participants/Variant/LogInfo`。
- **matchviewprep（7）**：`tools/dump-matchviewprep.mjs` 按 0.4 重写（无 `shared/layout.js`、无普通半场/双人配对；
  `prepMapChars` 加入“模拟宝藏” commandMarks；`_prepBoardUnits` 补 `itemProgress/progress`、召唤物走 `tokenSkin`；
  整备区固定 `HAND_ROW/TEMP_ROW/TEMP_C0/TEMP_SIZE`）。C# `MatchViewPrep` 同步收窄：删 `NormalMateOf/NormalMateView/OnNormalHalf`，
  `IMatchViewMateHost` 去掉 `Layout/AlivePlayers`，`IMatchViewFieldMetaHost` 只留 `StageId/NextEnemiesFor`，
  新增 `IMatchViewPrepHost.Round` 与 `IMatchViewPlayer.CommandMarks`。基线切 0.4（44 项）。
- **matchcombat（2）**：0.4 `_normalOpts(ps,{preview,board})` 无 side/colOffset/大战场路线；`_finishCombat` 只做
  `reconcileCommandChests`（marks 转移已在 0.4 删除）。C# 删 `NormalFieldId/DualColOffset/NormalGroupOpts/NormalPairOpts`、
  `MatchFieldSlot`，`StartCombat/StartCombatClient` 改为每位存活棋手一块 `n:<id>` 场地；工具与基线切 0.4（15 项）。
- **matchsession 的 0.4 装配面**：
  - 去掉 `MatchSession.eliteForm/seatCap/participants/variant`（`Variant => false`），快照置 null；
  - `PlayerState`：`conflict` 缺省 null 且不再吃座位 `conflict`；`handSize/tempSize` 改只读属性；删 `ApplyBenchSize`；
  - 快照 `team/handSize/tempSize/removedBonds` 置 null；`stats` 补 `perfectStreak`；
  - 删 `HasReadyableHuman/PrepUntimed/PrepFallbackGuard`；`SoloUntimed` 按 0.4 口径（`rules.soloTimed` / `soloUnavailable`）；
  - `g.resendPublic` 在 0.4 不存在（会话对拍按 thrown 记录）；`Resync` 保留。
- **matchmessaging**：0.4 的 `m.public` 恒为整帧（无 delta / keepalive）。`MaybeSendPublic` 改为整帧 + JSON 去重；
  工具与基线切 0.4（6 项）。`startError/prepBot:host` 由此转绿。
- **matchsetupvote**：0.4 冷却改为每座位 `_rerollStartAt`（30 s），成功重抽后清空、离席删除。工具/对拍/基线同步。
- **BattleSpec / 客户端开战选项**：0.4 `buildBattleSpec` 不再输出 `mods/workshopKits/workshopBattle/bossHitLimit/area`，
  `morphPairing` 只认 `plus`；`_ccField` 的 battleId 后缀原样用 fieldId。`tools/dump-spec.mjs`、
  `dump-matchclientcombat.mjs`、`dump-matchcombatclient.mjs` 均已按 0.4 运行并切基线。

### 当前 PARITY FAIL 6

- `matchsession.bandDraft:host` / `:quit`：0.4 乐队起草的候选/退出重置口径不同（p2 选到 band_paganini；退出后 `picks={}`、idx=0）。
- `matchsession.preRecon:host`：0.4 已删除重构预检（PRE_RECON）相关流程（want 直接进 PREP，`choices/continued=null`）。
- `matchsession.rehearsal:host` / `:takeover`：`rehFrames.specs` 候选数 3（C#）vs 5（0.4）；0.4 `BOT_REHEARSAL_DEFAULT=6`
  （`Match.js`），但直接把 bootstrap 缺省 3→6 会打挂 0.3 的 `matchbootstrap` 基线，需连同 matchbootstrap 一起迁移。

### 下一步

1. `rehearsal`：读 0.4 `bot.js` 的候选生成（`REHEARSAL_VARIANTS` 与 `botRehearsal` 的关系），同时把 `matchbootstrap`
   切 0.4（`botRehearsal` 缺省 6、`eliteForm/seatCap/participants/variant` 退场）。
2. `bandDraft`：对照 0.4 `bandDraft`/`bot.js` 的候选与 RNG 流；退出（`onLeave`）后的重置口径。
3. `preRecon`：确认 0.4 已整块删除 `PRE_RECON`（`phase`/intent/对拍用例一起收窄）。
4. 顺带清理：`ViewsDelta`/`markPublicFull`/`SendFullPublic` 的残留（0.4 已无），`matchplayerround` 的
   `placementOrder`（本轮在 session 对拍里临时忽略，等该模块迁移时一并删）。

## 第 717 批：盟约起草 / 演练候选 / 预检退场 / 装配面收尾（PARITY OK）

本轮把剩余 5 项 FAIL 全部消灭，全量对拍 `dotnet run --project src\Stronghold.Sim.Parity -c Release -- .` 现在 **PARITY OK**。

### 已完成

- **rehearsal（`matchsession.rehearsal:host` / `:takeover`）**：根因不是 `botRehearsal` 缺省，而是
  `MatchBotPlan.REHEARSAL_VARIANTS` 少了 0.4 的两项（`{hold:8}` / `{kill:3}`），候选只有 3 份。补齐后
  `b.rehearsal.specs` = 5，与 0.4 `bot.js` 的 `REHEARSAL_VARIANTS` 一致。`MatchBootstrap` 的 `botRehearsal` 缺省
  同步由 3 改为 6（0.4 `BOT_REHEARSAL_DEFAULT`）。
- **bandDraft（`matchsession.bandDraft:host` / `:quit`）**：
  - `MatchBot.PickBand` 按 0.4 `botBandWeights` 重写：新增「队友遭遇」（鸭爵）在队友在世时 ×0.1、终极难度
    `BAND_STRENGTH` 实测强度、离席座位 `departedWeight`；`IMatchBotPickHost` 增加 `Difficulty` / `OrderPlayers`。
    （0.4 的 `pagerPick` / `teamMedicBoost` 仅在 ABYSS 生效，尚未移植，已在注释标注。）
  - `MatchPlatformFlow.Quit` 删掉「起草中给离席者补默认策略」的 0.3 逻辑，改为 0.4：保留其在顺序里的位置，
    轮到它时 `StartDraftTurn()`；`ApplyBand` / `FinishBandDraft` 只给 `alive` 的座位写起始 LP。退出后
    `picks={}`、`idx=0`、`bandId=null`。
- **preRecon（`matchsession.preRecon:host`）**：`FinishBandDraft` 不再进 `PRE_RECON`，直接 `EnterBattleCheck()`
  （0.4 `diyBringLimits ? enterCustomCheck : enterBattleCheck`；CUSTOM_CHECK 尚未移植，当前模式无该声明）。
  `MatchSession.reconContinues` 缺省改为 null；`g.reconChoice` / `g.reconContinue` 本就落到未知意图 `BAD_MSG`，
  与 0.4 一致。`MatchPreRecon` / `MatchReconPools` 文件保留但不再从起草进入。
- **matchbootstrap 切 0.4（4 项）**：`MatchBootstrap.Build` 用 `new MatchGameData(data, modeId)`（0.4 `GameData`
  无选项）；助战供给退场（`supportSupply` 空、`SharedPool` 只排除禁用棋子）；快照按 0.4 无字段置 null：
  `dev/devStage/variants/behaviour/morphPairing/seatCap/eliteForm/participants/variant/bench/removed`，`support=[]`。
  基线用 `node tools/audit-040.mjs dump-matchbootstrap` 重生成。
- **matchbanddraftflow 切 0.4（7 项）**：`tools/dump-matchbanddraftflow.mjs` 的 fake 补 `_rerollStartAt` 与
  `botFor()`；重新生成基线（`botTurn` 的 p1 由 `band_lmlee` → `band_ermengard`；`finishRecon` 由
  `enterPreRecon` → `enterBattleCheck`）。
- **matchplatformflow.case.quit-draft**：该基线仍是 0.3 口径（`defaultBand` + 提前 `startDraftTurn`）。0.4
  `_quit` 已无该分支（`platform.js` L317-320），按 0.4 源码把该用例的 `bandId` 与 `log` 顺序改为
  `maybeEndInfo → ps.eliminate → offersChanged → ticker → markPublic → startDraftTurn`。

### 当前状态

- 全量对拍：**PARITY OK**（0 FAIL）。
- 仍保留的 0.3 残留（下一批清理）：`matchplatformflow` 基线整体仍是 0.3（仅该用例已按 0.4 修正，
  `dump-matchplatformflow.mjs` 仍依赖 `setSupport`/`resendPublic`，无法直接跑 0.4）；`ViewsDelta` /
  `markPublicFull` / `SendFullPublic` 残留；`matchplayerround.placementOrder` 仍在 session 对拍里临时忽略。

## 第 718 批：playerround 切 0.4 / 删除 ViewsDelta / platformflow 切 0.4（PARITY OK）

继续按「上游唯一基线」清理 0.3 残留；全量对拍保持 **PARITY OK**。

### 已完成

- **matchplayerround 切 0.4（10 项）**：
  - `BattleInput` 去掉 0.3 的 `placementOrder` / `pieceData` / `reconTrainee`（0.4 `player/round.js` 已无），
    并按 0.4 顺序先铺 `commandBattleInput`、再用 `bonds / bandId / bandProgress / playerEffects / deviceOverrides`
    覆盖；补上 `bandProgress`（`MatchBandCommands.BandProgressView`）。
  - `RecomputeReal` 删除 `onBondActivate` / `onBondChange` 派发（0.4 只留 `onActiveBonds`）。
  - 删除 `ReconChainEntry` / `PlacementOrder`（0.4 已无）；`tools/dump-matchplayerround.mjs` 补
    `config.version.rules`、`gd.band`、`PlayerViews` 原型并删 `reconChainEntry` 用例；基线切 0.4。
  - `MatchSessionParity` 的 `DropKey(…,"placementOrder")` 临时屏蔽已删除。
- **删除 ViewsDelta（0.4 无该模块）**：删 `Sim/Match/ViewsDelta.cs`、`Stronghold.Sim.Parity/ViewsDeltaParity.cs`、
  `tools/dump-viewsdelta.mjs`、`reference/parity/viewsdelta.dump.json`，并从 `Program.cs` 去掉调用。
  `MatchMessagingState` 删除 `pubFull/pubPrev/pubFrames` 与 `MarkPublicFull/SendFullPublic`；
  `MarkMembershipChanged` 改为等价 `MarkPublic`（0.4 的 m.public 恒整帧）。
- **matchplatformflow 切 0.4（32 项）**：
  - `Start` 去掉 dev / `skipToBattle`；`Handle` 观战席只认 `g.watch`；`SetLoadout` 的休整期口径改为只读
    房间规则 `prepLoadout === 'prep'`（内容声明不再参与），错误 detail 与 0.4 对齐。
  - 断线 / 重连 / 离席改为 `MarkPublic`（0.4 无 `markMembershipChanged`），`Resync` 首帧改为
    `sendTo(playerId, publicView())`；删除 `resendPublic`（0.4 无）及其意图接口 / 对拍 fake。
  - `tools/dump-matchplatformflow.mjs` 删除 `setSupport` / `resend` 用例与 op，fake 补 `_rerollStartAt`、
    `publicView()`、`maybeEndCustom()`、`emergencyFrozen`；基线重生成（0.4，32 项，无 BOM）。
  - 该基线原为手写 0.3（`matchplatformflow.json`），上一批对 `quit-draft` 的单点修补已被这次整体替换。

### 当前状态

- 全量对拍：**PARITY OK**。
- 仍存 0.3 残留（下一批）：`setSupport` 仍留在 `MatchPlatformFlow` / `Lobby` / `MatchPlayerSupport`（0.4 整块删除助战）；
  `dev / devStage / SkipToBattle` 开发入口（0.4 无）；`MatchMetaPack` 的 hook 列表还含
  `onBondActivate/onBondChange`（0.4 已删，需连同 matchmetapack 基线一起迁移）；`Recon*` 系列是否随 0.4 收窄待核。

## 第 719 批：助战（support）功能面移除（PARITY OK）

0.4 已整块删除助战：`server/match/player/support.js`、`setSupport`、`room.support`、`data/support.json`、
`public/js` 的助战选择界面都不存在。本批移除对应运行路径。

### 已完成

- **匹配层助战入口**：删 `MatchPlatformFlow.SetSupport`（接口成员 `IMatchPlatformHost.SetSupport` /
  `IMatchPlatformPlayer.SetSupport` 一并删）；`MatchPlayerState` 座位初始化不再读 `seat.support`；
  `MatchPlayerSupport.cs` 只保留 `PrepareSupports`（第一回合记录，供 matchroundstart 对拍保持形状），`SetSupport` 删除。
- **服务端**：`Lobby` 删 `room.support` 路由与 `ApplySupport`；`room.state` 不再附带 `supportView`
  （`StateFor(room, withSupport)` → `StateFor(room)`，`SupportView` 删除）。
- **客户端助战界面**：删 `SupportModel.cs` / `SupportScreen.cs` / `SupportSync.cs` 及对拍
  `UiSupportParity` / `SupportScreenParity` / `SupportSyncParity`、工具与基线（uisupport / supportscreen / supportsync）。
  原 `ISupportTimers` 收敛为 `FieldHost.IFieldTimers`（`FieldMountViewParity` 自带假计时器，`ClearTimeout` 仍从列表移除，
  否则 factoryTimesOut 用例会拿旧计时器导致挂起）。
- **对拍**：删除 `MatchPlayerSupportParity` 与 `matchplayersupport` 工具/基线；`matchplatformflow` 的
  `setSupport` 用例此前已从工具移除。
- **协议**：`ProtocolC2S` 暂留 `room.support` 校验项（服务端已不路由；删掉它会让 0.3 版
  `protocolc2s.dump.json` 少一项，而 0.4 版基线含未移植的 `p2p.enable`，故留到协议整批迁移）。

### 当前状态

- 全量对拍：**PARITY OK**。
- 仍属 0.3 残留（下一批）：`Support.cs` + `SupportParity`（0.3 基线，`WorkshopSupport` 仍用 `IsSupportTier`）；
  `WorkshopSupport` / `workshopoperators` 基线（0.4 无 `shared/workshop.js`，工具无法重生成）；
  `MatchPlayerState.support/supportGranted`、`PrepareSupports`、`MatchPlayerEconomy` / `MatchBandCommandEffects`
  的 support 分支、`MatchGameData.IsSupportChess/CheckSupport`、`MatchPool` 的 support 池参数与条目、
  `MatchSession.supportSupply` 等（已无实时入口，等 gamedata/pool 基线迁移时一并删）。

## 第 720 批：开发者入口退场（dev / devStage / 开发者房间）·PARITY OK

0.4 的 server/shared 没有 `dev` / `devStage` / `skipToBattle` / `devPanel`，也没有 `public/dev`。本批移除**开发入口**。

### 已完成

- `MatchBootstrap`：不再读 `opts.dev` / `opts.devStage`，删除 devStage 换图分支与 `State.dev/devStage`。
- `MatchSession`：删除 `dev` / `devStage` 字段与赋值；`Dev` 固定 false；`devBossOverrides` 保留为空表（纯助手仍可按原签名读取）。
- `MatchPlatformFlow.Start`：直接 `EnterInfoCheck`（718 批已去掉 dev 跳战斗；本批删掉房间层来源）。
- `Lobby`：删 `room.create.dev` / `stage` 解析、本地 dev 闸、`room.Dev/DevStage` 字段与 `room.state` 的 `dev/devStage`、
  以及 `welcome.devAllowed`；`Peer.Room` 的 `Dev/DevStage` 一并删除。
- `MatchDevHost.DevEdit`：`devMatch` 固定 false（0.4 无开发者对局），只留 `SP_DEV` 控制台通道；`g.dev` 校验项暂留（同 719 的协议残留策略）。
- 对拍：`MatchSessionParity` 的 dev 快照改为 `"dev": false`（0.4 基线同值）。

### 当前状态

- 全量对拍：**PARITY OK**。
- 仍为 0.3 残留、但已无入口（下一批可删）：`MatchPhaseFlow.SkipToBattle/DevWaveRound*`、`MatchBossRounds` 的 dev 覆盖助手、
  `MatchDevHost` / `DevPanel.cs` 及其 0.3 对拍与基线、`ProtocolC2S` 的 `g.dev`。

## 第 721 批：0.3 死代码清理（DevPanel / MatchDevHost / SkipToBattle / DevWaveRound / dev 模式）·PARITY OK

按第 720 批「下一批可删」清单清理 0.3 残留。0.4 上游没有 `ui/devPanel.js`、`g.dev`、`skipToBattle`、`devWaveRound`、
开发者对局与 `dev` 模式（`public/js/diag.js` 之外无引用）。

### 已完成

- **删除 `ui/devPanel.js` 移植**：`Sim/DevPanel.cs`、`Sim.Parity/DevPanelParity.cs`、`tools/dump-devpanel.mjs`、
  `reference/parity/devpanel.dump.json` 与 `Program.cs` 的调用；分区表 / 搜索 / overrides / 载荷组装随之退场。
  UI 仍需要的 JS `Number(string)` 语义迁到 `GameLogicShared.JsNumberText`（BattleRunnerBits / ComponentsUi /
  GameComponents / HubBackdrop / RecordsLocal 五处改引用）。
- **删除 `MatchDevHost.cs`**（`g.dev` 的 `DevEdit` 实现）与 `IMatchIntentsHost.DevEdit`；`MatchIntentsParity` 的 fake
  同步去掉。`ProtocolC2S` 的 `g.dev` 校验项按 719 策略仍暂留（协议整批迁移时随 `room.support` 一起删）。
- **删除 `MatchPhaseFlow.SkipToBattle`、`DevWaveRound/DevWaveRoundFor`**；`IMatchPhaseFlowHost.Dev`、
  `IMatchPlatformHost.Dev`、`IMatchRoundStartHost.Dev`、`IMatchPublicViewHost.Dev/DevBossRound/DevRoundKind`
  一并删；`MatchRoundStart` 的波次回合直接取 `r`。
- **删除 `MatchBossRounds` 的 dev 覆盖**：`DevBossOverride`、`BossPoolHpFor/BossEnemyOverrides` 的
  `dev/devBossOverrides` 参数、`IMatchBossRoundsHost.Dev/DevBossOverrides`、`DevNextRoundAfterBoss`、
  `MatchBossStart` 两处调用；`MatchPlayerPrep.reconTrain` 只按 `gd.IsRecon` 判定。
- **对拍/基线**：`matchphaseflow` 删 `skip`/`devWave`；`matchbossrounds` 删 dev 覆盖用例（`poolHp.1/2` 改为
  recon 两项、`overrides.1/2` 删除）；`matchbossfinish` 删 `finish.dev`/`devNext`；`matchplayerprep` 的训练用例
  从 dev 模式改为 recon 模式（`round 4`），基线 `training.round` 3→4；各 fake 的 `Dev` 成员清理。
- **顺带修复 720 批遗漏**：`Lobby.cs` 排队自动开房仍按旧签名给 `CreateRoomCore` 传 `dev/stage`，
  改为 `(host, "coop", difficulty, Room.DefaultSeatCap)`（此前 Server 项目编译失败）。

### 当前状态

- 全量对拍：**PARITY OK**。
- 关键 smoke：`native-mod` 15/15、`forge` 20/20。`workshop-routes`（7/19）与 `studio-trial`（40/54）的失败属 0.4
  迁移的既有问题（Forge 静态包路由 / 试玩面已随 P0 归档，服务器已无 `ROUTE_BAD_FILE` 等实现），与本批改动无关。
- 仍为 0.3 残留：`ProtocolC2S` 的 `g.dev`/`room.support` 校验项（与 0.3 协议基线互锁，等协议整批迁移）；
  `devExtraEnemies/devEnemyOverrides/devRoundKind/devBossRound/devBossOverrides` 字段与 matchsession 快照
  （已无入口，待 matchsession 基线迁移时删）。

## 第 722 批：recon（重构模式）运行时退档 · PARITY OK

按「先退档、与 0.4 基线统一」的决定，先关闭 recon 的唯一运行时入口。0.4 的 `server/`、`shared/` 完全没有
recon（`isRecon/reconTrain/'recon'` 均无），而 C# 仍有 126 个文件、636 处 `Recon` 引用。

### 已完成

- `Lobby.CreateRoom`：房间模式闭枚举改为 `solo` / `coop`，`mode: "recon"` ⇒ `BAD_MSG「unknown mode」`。
- 删 `welcome.reconAllowed` 与 `ReconPublicFromEnv()`（0.4 无 `SP_RECON_PUBLIC`）；`room.create` 的 recon
  本地闸与 `teamCount` 解析一并退场（`teamCount` 固定 1）。
- 对拍/工具：`smoke-seatcap` 删 recon 用例与 `SP_RECON_PUBLIC` 段；`smoke-mods` 目录断言只认 `coop`、删
  recon AI 段（保留踢人）；`smoke-team-reroll` 删第一部分（recon `setTeam`），保留 INFO_CHECK 重抽。

### 当前状态

- 全量对拍：**PARITY OK**（Sim 未变）。
- `smoke-team-reroll` **8/8**；`smoke-seatcap` 14/24、`smoke-mods` 失效均为 0.4 迁移既有（前者是 0.4 固定
  4 座 vs 0.3 期望 20；后者是 0.4 无工坊包加载、`welcome` 不带 `mods`），与本次退档无关。
- 仍保留（下一步整块退场）：`MatchGameData.ModeWithRecon` 合成、`ReconModes` / `MatchPreRecon` /
  `MatchReconPools` / `MatchReconTrials` / `ReconChannel` / `PreRecon` / `ReconTrain`，8 个 recon 对拍套件与
  工具/基线（`recon.dump.json` 354 KB 等），`Lobby` 的 recon 死分支（seatCap / teamCount / `ModeIdFor` /
  `room.setTeam` / `room.state.teamCount`），协议 `g.recon*` / `room.setTeam`。

## 第 723 批：recon 对拍/工具/基线退场（实现暂留）· PARITY OK

### 已完成

- 删除并归档 7 个 recon 专用对拍套件到 `forge-legacy/recon/`：`recon`（`shared/reconModes.js`）、`prerecon`、
  `prerecon2`、`reconchannel`、`matchprerecon`、`matchreconpools`、`matchrecontrials`。
- 同步删除：`Program.cs` 的 7 处注册与 `CompareRecon` 整段、7 个 `tools/dump-*.mjs`、7 个
  `reference/parity/*.json`、`parity.ps1` 里对应的 7 条 dump 行。
- recon 的 Sim 实现（`ReconModes` / `PreRecon` / `ReconTrain` / `MatchPreRecon*` / `MatchReconPools` /
  `MatchReconTrials` / `ReconChannel`）另存一份到 `forge-legacy/recon/`，原文件暂留（运行时入口已在 722 批关闭）。

### 说明 / 下一步

- 尝试直接删实现会牵出 `IMatchReconPlayer` / `IMatchReconTrialsHost` / `MatchReconPools` 等 30+ 连锁引用，
  已回滚到可编译状态；下一批按模块剥离：`MatchPlayerState` 训练字段/方法 → `MatchSession` 的
  `reconPools/reconChannel/MatchPreReconHost` partial → `MatchRoundStart/MatchBossStart/MatchBossHost` 钩子 →
  `MatchIntents` 的 `ReconChoice/ReconContinue` → 最后删文件与 `ReconModes.cs`。

### 当前状态

- 全量对拍：**PARITY OK**；Sim 编译 0 错误。

### 第 723 批（续）：recon 意图与试炼出怪链路退场 · PARITY OK

- `MatchIntents`：删 `ReconChoice` / `ReconContinue` 接口、`MatchIntentsHost` 实现与 parity fake（0.4 无这两个意图）。
- 删 `IMatchPlatformHost.MaybeFinishReconSummary` 及实现 / fake（`PRE_RECON` 守卫已无意义）。
- 删 `reconTrialSpawns` 全链路：`MatchRoundStart` 的 `ReconTrialSpawns` / `ReconTrialSpawnsFor`、`MatchViewEnemies`
  的 trials 追加、`MatchSession.reconTrialSpawns`、`IMatchCombatHost` / `IMatchViewEnemiesHost` 成员；
  删 `matchroundstart` 的 `recon` 用例与 `matchviewsenemies` 的 trials 用例，工具与基线同步重生成。
- 验证：Sim / Parity 编译 0 错误，全量对拍 **PARITY OK**。

下一步（723c）：`ReconChannel` 首领共享血池块（`MatchBossStart` 154-198、`MatchBossHost` 113-117/119+、
`MatchPhaseFlow` 的 `ReconBossSpawnKeyFor` / `ReconBossWaveFor`），然后 `MatchPreRecon` / `MatchReconPools` /
`ReconModes` 与 `MatchPlayerState` 训练面。

## 第 724 批：recon 运行时核心退场（训练面 / 模式合成 / 特训教官 / 工坊重构）· PARITY OK

### 已完成

- 训练面：删 `MatchPlayerPrep` 的 `ReconTrain*` / `RetainReconTraining`、`MatchPlayerState.reconTraining`
  与 `IMatchIntentPlayer.ReconTrain*`、`ReconTrain.cs`；`MatchPlayerPrepParity` / `dump-matchplayerprep`
  去训练用例与 `training` 键；`MatchPlayerRound/ViewsParity` 与 dump 去 `reconTraining`（round 基线按 0.4 重生成）。
- `tools/audit-040.mjs`：import 改写新增 `../reference/app/public/` → 上游 `public/`。
- 重构决策抽卡：`MatchChoices` 删 `RECON_SP_FAMILIES` / `RECON_DECISION_WEIGHT` / `RECON_SCHEDULE_BASE`、
  `ReconDraftEntries` / `ReconDraftCards` / `ReconFamilies` / `ReconScheduleEntry`、`FAMILY_NAMES` 的 recon 项、
  `GenerateDraft` 的 `players` 选项（0.4 已删）；`MatchSpDraft` 删 `OfferReconDecision` / `ApplyReconDecision`、
  `PickPersonalChoice` 的 `kind=recon` 分支、`AutoPick` 的 recon 判定；`MatchSpDraftHost.EnterSpDraft` 不再传 players；
  对拍/工具/基线同步（`dump-matchchoices` 0.4 生成、`dump-matchspdraft` 参考 app 生成、`dump-matcheffectctx` 0.4）。
- 模式与读数：`MatchGameData.mode` 直取 `config.modes[modeId]`；`visibleChess` / `bondIds` 去 `recon_` 过滤；
  删 `IsRecon`；`EquipCapacity` 去掉重构 +1；`IMatchGameData.IsRecon` / `MatchPool.IsRecon`、`MatchPlayerState.deployCapBonus`
  （固定 0）、`IMatchHost.ReconLoadoutAlias` 与 setLoadout 别名、`MatchPlayerPreview` 的 `isRecon` 分支、
  `MatchPlayerConflict/Diy` 的 `IsRecon` 实现全部删除。
- 常量/首领：删 `Constants.RECON_BOND_LAYER_CAP` 与 `Constants.BondLayerCap(modeId)`（13 处调用改用 `BOND_LAYER_CAP`）；
  `MatchBossRounds.BossPoolHpFor` 只走官方 `bossPoolHp`（对拍去 recon 用例）。
- 组件/名单：删 `GameComponents.ChessForPiece`、`LoadoutModel.RECON_CHESS_PREFIX/IsReconChess/RosterWithRecon`、
  `OwnershipModel` 的 `recon_` 过滤；`ComponentsUi.DifficultyInfo` 去重构标签（标签改按 raw 难度键，与 0.4 一致）；
  `ownership(screen)` 基线用去掉 recon 过滤的 0.3.1 模块重生成（0.4 语义）。
- 公开视图/会话：删 `MatchSession.reconChoices/reconSummary/reconContinues` 与 `preRecon:host` 对拍/基线；
  `MatchEffectCtx` 的 `ReconChoices` / `OfferReconDecision` 与 `MatchDispatchHost` 实现；`MatchPublicViewParity`
  去 recon 探针（0.4 基线重生成）。
- 特训（mentor/trainee）整块退场：`SimData` 删 `BattleLoadout.traineeOf`、`GetTrainee` / `ChainSig` / `ChainStats` /
  `MentorLoadoutOf`；`Battle.Players` 删 `reconTrainee` 输入、`traineeMentor` 展示与 `TokenDef` 教官分支；
  `Content` 删 `UnitInputLoadout.reconTrainee` 与 `SyncUnitLoadout` 特训跳过、`ApplyTraineeMentor` 调用；
  `Battle.Deploy` 删 `attachMentorToSummon`；`Snapshot` 删 `reconMentor`、`Unit.reconMentorInfo`；
  **删除 `ContentMentor.cs`**；`DslParity` 去 `dsl.mentor`，`dump-dsl` / `dump-content(op.recon)` 与基线同步。
- 工坊：`WorkshopApplyCore` 删 `EnsureReconModes` 调用、重构模式 stage 重算、`ReconBondMembers`；
  `WorkshopApply` 去掉对应调用；`WaveAuthoring` 删 `RECON_MODE` 正则与 21 回合特例；两份基线重生成。
- **删除 `ReconModes.cs` / `PreRecon.cs`**；`ServerData.GetMode` 改 `ownRecord` 直取。

### 验证

- `dotnet build src\Stronghold.Sim.Parity -c Release`、`src\Stronghold.Server -c Debug`：0 错误。
- 全量对拍：**PARITY OK**。

### 第 724c 批：recon 在 UI 层与协议表的退场

已完成：

- `Phases`：`PRE_RECON` → `CUSTOM_CHECK`（`phaseMode` = diy；无横幅；`phaseTotalSeconds` 读 `timers.enterSteps`）；`MatchInvariants`
  阶段表同步；`MatchGameData.DEFAULTS.timers` 删 `preRecon`；`dump-ui-phases` 与 0.4 基线同步；结算框去 `kind`/`loss`
  字段（0.4 `roundResultBox`），`Draft.NormalizePersonalChoice` 只出赏金「教鞭 · 战术特训」。
- `ProtocolC2S`：删 `g.reconChoice` / `g.reconContinue` / `g.reconTrain` / `g.reconTrainCancel` / `room.setTeam`，`room.create.mode`
  只收 `solo|coop`；`protocolc2s` 基线按脚本剔除对应条目（其余 0.3.1 协议面留待整批迁移）。
- `BriefingScreen` 首领只取 `pub.bossId`；`EnemyDrawer.Boss` 去掉 `pub.recon` 兜底；`Draft`/`Placement`/`MatchWaves`/
  `RenderInfo` 的 recon 分支删除；`Placement.reconMode` 与维多利亚额外装备格删除；`MatchBandDraft` 注释更新。
- `Lobby` / `Peer` / `LobbyCodes` / `LobbyInfo`：删 `room.setTeam` 处理、`Room.TeamCount` / `Seat.Team`、`NormalizeTeams`、
  `RECON.*` 常量、recon 房间状态/匹配参数/房间列表分支；`modeIdFor` recon 映射删除。
- `BondsCore/BondsCore2`：删炎/萨尔贡/叙拉古/卡西米尔/阿戈尔的核心盟约 recon 叠加与四个 `Install*Recon`；`TokenKits2` 去
  `yanyouRecon` 覆盖；`MatchFields` 去 `reconTrainee` 特质；`MatchPlayerItems` 去 `VictoriaExtraSlot`；`MatchPlayerPrep` 去
  `TrainPieceOf`；`MatchInvariants` 去 `MatchReconPoolView`；`MatchPlatformHost` 去 `ReconBossWaveFor`。
- 工具/基线：`dump-lobbycodes`、`dump-lobbyinfo`、`dump-renderinfo`、`dump-enemydrawer`、`dump-briefing`、`dump-ui-placement`
  去 recon 夹具/派生并重生成；`renderinfo` 基线另从规范串中删除 `reconMentor:null`。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release`、`src\Stronghold.Server -c Debug` 均 0 错误；全量对拍 **PARITY OK**。

### 第 724d 批：协议目录迁移到上游 0.4

已完成：

- `ProtocolC2S` 按 `shared/protocol.js` 0.4 重排 C2S 表：`hello`（`delta`、去 `auth/password` 声明）、`room.create`
  （`test/difficulty/version/soloUnlimited/modeId`）、`room.join`（`testAck` 在前）、`p2p.enable/signal/ready`、
  `room.setSoloUnlimited/setAiTakeover/aiRequest/aiVote/proposeVersion/versionVote/cancelVersionVote`、
  `g.bondGroup`、`g.diyBring`、`state.resync`；`b.progress` 增 `ops`（`LEADER_OPS_MAX=48`），
  `b.rehearsalResult.choice` 上界改 16；`p2p.signal` 的「恰好一个 description/candidate」按原文案返回。
- `S2C` / `EV` 改成 0.4 列表（EV 增 `rate` / `resource`）；Forge 侧额外消息（`room.support/mods/feverMusic/queue/chat/
  pack.msg/g.dev` 等）保留在表尾，不参与 0.4 基线比较。
- `ProtocolExtras.LEADER_OPS_MAX` 新增；`dump-protocolc2s.mjs` 增加 0.4 新消息样本、删除 Forge 专用手写用例；
  `protocolc2s` 基线改用 `audit-040` 从 0.4 生成。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

注意：本批只迁移**目录/形状层**；`p2p.*`、`room.setSoloUnlimited`、`g.pagerPick`/`teamMedicBoost` 等运行时处理器尚未接管。

### 第 724e 批：0.4 机器人策略补口（teamMedicBoost）

已完成：

- `MatchBot` 移植 0.4 `teamMedicBoost`：co-op 终极里 AI 座位尚未起草、队友尚无外勤医疗、且已有队友拿歌利亚时，
  `band_amedic` 权重 ×1000；有离席座位尚未起草时让给离席座位；无歌利亚的版本直接拿外勤医疗。
- `IMatchBotPickHost` 增 `BandPicked(playerId)`；`MatchSession` 与 `MatchBandDraftFlowParity` 宿主实现。
- `pagerPick`（杰西卡/谢拉格）**暂不移植**：它依赖 0.4 的 `botBondUnavailable`（`regulationBondDraw` 与
  `bondPlayable`）、`botBondGroups` 与规则版本数据，当前 C# 还没有这些基础。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**（该策略不在现有基线用例内）。

### 第 724f 批：选择自编的数据面（0.4 gamedata / diyBring）

已完成：

- 新增 `src\Stronghold.Sim\Sim\DiyBring.cs`：逐行移植上游 0.4 `shared/diyBring.js` 的五个导出
  （`diyBringLimitsOf` / `diyBringCap` / `checkDiyBring` / `defaultDiyBring` / `botPickDiy`）。
- `IMatchGameData` 增默认成员 `RegulationBondDraw` / `DiyBringLimits` / `CustomCheckSeconds()` /
  `BondsExclude(rec, off)`；`MatchGameData` 实现：`config.version.rules.bondDraw === 'regulation'`、
  `diyBringLimitsOf(config)`、`timers.enterSteps` 的 CUSTOM_CHECK `time ?? 30`、规程按核心盟约（无核心用全部）
  判定干员是否被禁。
- 新增 `tools/dump-diybring.mjs`（直接 import 上游 0.4 的 `shared/diyBring.js`，生成
  `reference\parity\diybring.dump.json`）；`Program.CompareDiyBring` 接入全量对拍（32 项）。

验证：Sim.Parity（Release）编译 0 错误；全量对拍 **PARITY OK**（`diybring 对拍 32 项`）。

### 第 724g 批：CUSTOM_CHECK（选择自编）运行时

已完成：

- 新增 `src\Stronghold.Sim\Sim\Match\MatchCustomCheck.cs`：`diyOff` / `diyBannedSlots` / `diyChoice` /
  `applyDiyBring` / `enterCustomCheck` / `confirmDiyBring` / `maybeEndCustom` / `finishCustomCheck`
  （机器人立刻确认；单人 / 唯一真人不计时；全员确认后 0ms 收尾）。
- `MatchPlayerState.diyBring`（null = 未确认，空表 = 禁用自选）；`buildDiyStock` 改用 `gd.bondsExclude`，
  并在数据带 `diyBringLimits` 时只给已确认的槽位建库存；`setDiy` 增 `allowBot`；新增
  `synthesizeBotRoster`（空名单机器人按档合成，5 档先于 6 档）与 `ownedPick`。
- `finishBandDraft`：`diyBringLimits != null ? enterCustomCheck() : enterBattleCheck()`。
- `g.diyBring` 意图 → `confirmDiyBring`；`kickBot` 在 CUSTOM_CHECK 立即确认；`statusOf` / `players[].ready`
  读 `diyBring`；`m.public.diyCheck`（`limits` / `picks` / `untimed`）；`m.private.diyBring`（赛季无该步时整键省略）。
- `MatchAudit.CheckEnterCustomCheck`；`CheckEnterBattleCheck` 补 0.4 的离席座位 0 LP 判定。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

注意：默认 `data/config.json` 的 `timers.enterSteps` 没有 `CUSTOM_CHECK`（规程在 `data/versions/*`），
所以真实对局要等版本数据装载后才会进入这一步；本批的纯逻辑与流程已就绪。

### 第 724h 批：`room.setSoloUnlimited` 与 `state.resync`

已完成：

- 大厅：`Room.SoloUnlimited`；`room.create.soloUnlimited`（仅 solo 且该版本 `config.version.rules.soloTimed === true`）
  与 `room.setSoloUnlimited { on }`（房主 / 赛前 / 非观战）落地；`room.state` 只在开启时带 `soloUnlimited: true`；
  开局 `opts.soloUnlimited` 传给匹配（`MatchInfra.SoloUntimed` 已读）。
- `VersionSoloTimed(version)`：读该版本数据的 `config.version.rules.soloTimed`（默认版本 / 无版本服务 = false）。
- `state.resync`：对局中走 `Platform.OnReconnect` / `Watch.AddSpectator`；大厅里补发 `room.state`、聊天记录与回放。
- `m.public` 增 `version`（`opts.version`，默认版本不带）与 `bondDraw: "regulation"`（`gd.regulationBondDraw`），
  按 0.4 `views.js publicView` 的条件展开。
- 实机验证（C# Server + `--app D:\Stronghold-Protocol\上游\v0.4.0`、`SP_VERSIONS=all`）：
  - act3 规程房（`act3autochess@V3_1`）：`m.public.version = act3autochess@V3_1`、`bondDraw = regulation`；
    INFO_CHECK → BAND_DRAFT → **CUSTOM_CHECK**，`m.public.diyCheck` =
    `{limits:{"5":2,"6":2}, picks:{me:null}, untimed:true}`；`g.diyBring {slots:[]}` 后 `m.private.diyBring = []`。
  - act1 房（soloTimed）：`room.setSoloUnlimited on/off` 的 `room.state` 键正确出现/消失，`state.resync` 重发房间态；
    再次开启后开局，`INFO_CHECK` 的 `deadline = 0`（opts.soloUnlimited 生效）。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724i 批：规程盟约分组（bondChoice / g.bondGroup）

已完成：

- `drawDisabledBonds` 补 0.4 规程分支：单人局把核心盟约洗成两组各一半（`bondChoice.groups`，`picked:null`），
  奇数剩下一条保持激活；合作局按 `bans.core` 抽灰。禁用干员改走 `bannedChessForBonds`
  （规程按核心盟约、其余「每条盟约都被禁」），`MatchPool.Excludes` 不依赖对拍夹具实现新接口。
- `MatchSession`：`bondChoice` 字段、`BondChoicePending`、`BondPlayable`、`ChessExcluded`（规程下获得路径共用），
  `PickBondGroup`（重建禁用 / 池 / 自选库存并广播）、`PickBotBondGroup`（策略核心盟约 → `BotFocusId` → 第 0 组）、
  `PickDefaultBondGroup`；`enterInfoCheck` 机器人先选组，`enterBandDraft` 人类没选就保住第一组；
  `setupVote` 重抽后重新取 `bans.choice`。
- 意图 `g.bondGroup`；`m.public.bondChoice { groups, picked }`。
- 获得路径接入 `chessExcluded`：`acquireChess`、`transformChess`、`pushRewardOffer`（显式 ids）、
  商店购买 / 奖励领取、效应层 `rollChess` 的 `tierExemptChess`、`setShopSlot`、机变 `rollPool`。
- 实机验证（act3 规程单人房）：`bondChoice.groups = [5,5]`、`bondDraw = regulation`；发
  `g.bondGroup { idx:1, setupRevision:0 }` 后 `picked = 1`，第 0 组全部进入 `disabledBonds`（10 条），
  `bannedChess = 54`，随后正常进入 BAND_DRAFT → CUSTOM_CHECK。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

注意：0.4 `botPickBondGroup` 的第一优先 `planMain`（外部 AI 计划）C# 尚未移植，机器人实际退到
「策略核心盟约 → 上回合 focus → 第 0 组」。

### 第 724j 批：多选奖励（offer `picks`）

- `pushRewardOffer` / `pushItemOffer` 增 `picks` 参数（>1 时写入 `offer.picks = min(picks, slots)`）。
- `g.reward`（`PickReward`）按 0.4：多选奖励累计 `taken`，拿够 `picks` 或全部售罄才移出队列；单选照旧。
- 效应层 `offerChess` / `offerItems` 透传 `picks`。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724k 批：版本投票（proposeVersion / versionVote / cancelVersionVote）

- `Room` 增 `VersionVote` / `VersionVoteSeq` / `VersionProposeAt` / `VersionRetryAt`；`room.state.versionVote`
  `{ id, proposerId, version, voters, agreed, remainingMs }`。
- 大厅：`ProposeVersion`（房主 / 赛前 / 观战拒绝；VERSION_UNKNOWN / VERSION_UNSUPPORTED / ALREADY / VERSION_VOTE /
  RATE 300ms / NOT_READY；唯一真人立刻 `applyVersion`，否则 60s 投票）、`CastVersionVote`（拒绝即撤并 5s 冷却，
  最后同意才切换）、`CancelVersionVote`（房主）、`VoidVersionVote`（declined / expired / members / cancelled 的提示与广播）、
  `ApplyVersion`（难度回退 → 官方模式 → 内容基座 → 全员页面重载 / 其他真人取消就绪 / 清座位设置 / 清回放；
  版本房保持 vanilla）。
- 投票作废点：真人入座 / 座位释放 / 投票人断线 / 开战（start 拒绝 + startMatch 撤销）/ 房主迁移（随座位释放）。
- `room.setPlugins` / `room.setMode` / `room.start` 在投票期间拒绝 `VERSION_VOTE`。
- 实机验证（两个真人 coop act1 房）：`proposeVersion { act2autochess@V2_1 }` → 投票 `{voters:2, agreed:[host]}`；
  客人同意后房间切到 `act2autochess@V2_1`、`content.cs` 变为该版本；单人 act1 房（soloUnlimited 开启）
  直接切回默认 `act2autochess`，`soloUnlimited` 键被清掉。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724l 批：观战者接管 AI 座位（aiTakeover）

- `MatchRehearsalTask.playerId`；`MatchRehearsal.CancelSeatRehearsal`（接管座位的排练任务按座位取消）。
- `MatchAiHandover.cs`：`emergencyFrozen`、`AiHandoverView()`、`AcceptAiHandover(botId, name)`（上游 `platform.js`）。
- 公开行 / 私人视图条件输出 `aiTakeoverRound`；结算（`MatchResults`）只让未接管的玩家参与称号分配，
  接管玩家 `title = null`、`trophies = 0`、`reward = 0`，行内带 `aiTakeoverRound`。
- `Room` 增 `AiTakeoverEnabled` / `AiTakeoverVotes` / `AiTakeoverSeq`；`room.state` 开启时带
  `aiTakeoverEnabled` 与 `aiTakeoverVotes`。
- 大厅：`setAiTakeover`（房主 / 赛前 / solo 拒绝 / modded 不许开）、`aiRequest` / `aiVote`（观战者申请、
  在线真人严格多数、30s 过期、名单 / 阶段 / 机器人状态变化即作废）、`TransferAiSeat`（会话 / `_sessionById` /
  `_peersById` / `seat` 改绑 + `AcceptAiHandover` + welcome + `OnReconnect` 整份重发）。
- `WelcomeFrame` 从 `Hello` 提取，hello 与接管共用；`ResetAiTakeover` 接入 setAiTakeover / 开局失败 /
  OnMatchEnd / DisposeRoomLocked；`ReconcileAiTakeover` 接入 ai* 入口、`HandleGame`、`m.public` 广播回调。
- `SendTo` 的 `ai_` 前缀短路改为「没有会话才当作已送达」——接管后的座位仍用 `ai_*` id，必须真的发帧。
- 实机（上游 v0.4.0 app，act3 版本房，coop + AI + 观战者）：未到 PREP 申请 `BAD_TARGET`；到 PREP 后
  `aiRequest` → `room.state.aiTakeoverVotes` 1 条；房主 `aiVote approve` → 观战者收到 `welcome.playerId = AI 座位`、
  token 不变、座位 `isBot=false`、票表清空；`m.public` 该座位带 `aiTakeoverRound`、新玩家收到 `m.private` 且能 `g.ready`。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**；实机 18/18 PASS。

### 第 724m 批：p2p 星形中继（peerRelay）

- 新增 `src/Stronghold.Server/PeerRelay.cs`（逐行对应 `server/peerRelay.js`）：`SP_P2P` 开关、
  `SP_P2P_ICE_SERVERS` 校验（≤8 台、urls 归一为数组、不落凭据）、P-256 密钥与 JWK 导出、
  `enable / disconnect / sync / signal / ready / watch / resend / fallback / broadcast / clear / stampPublic`。
- 计划与租约：`p2p.config { enabled, epoch, relayId, peers, publicKey, iceServers, leaseMs:3000 }`；
  中继位 = 成员顺序第一个；信号只在中继位与一名接收方之间转发（24/s 单独限流）；接收方 `p2p.ready`
  按 `seq` 水位续租；看门狗 2.5s，确认过也补发同一签名帧，未确认则 `fallback:true` 拆路线。
- 大厅接入：`p2p.enable / p2p.signal / p2p.ready` 路由；`memberSessions`；`BroadcastRoom` 先 `Sync`，
  `m.public` 开启时经 `Broadcast` 接管中继位与就绪接收方（其余仍 fanout，掉帧判定不变）；
  `m.public` 在广播回调里盖 `deliveryEpoch/deliverySeq`；断线 `disconnect`；房间销毁 `Forget`；
  hello / room.state 单播时带 requester 重发 config。
- 关闭（默认）时所有路径短路：帧不加投递序号，成员集合按 0.4 的 `memberSessions`（排除已离席座位）。
- 实机（`SP_P2P=1`，act3 coop 两真人）：config 打开且 2 人 / JWK / ICE / 租约正确；SDP 由中继位转发；
  自发/不存在目标 `BAD_TARGET`；接收方续租后 `m.public` 改走 `p2p.frame` 且不再收到 WS 的公开帧；
  看门狗补发同一签名帧；`ready:false` 后快照回到 WS；关闭后收到 `p2p.config enabled:false`。22/22 PASS。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724n 批：杰西卡 → 谢拉格（pagerPick / pagerSeat / bandMain）

- `MatchBot`：新增 `BOT_MAX_LEVEL = 5`、`PAGER_BAND/PAGER_BOND`、`BondUnavailable`（模式禁用 +
  规程抽灰核心）、`TopThreshold`、`BondReach`、`PagerEligible` / `PagerSeat` / `PagerPick` / `BandMain`。
- `botPickBand`：solo 终极的 AI 杰西卡席位在谢拉格还能凑到顶档（6 名 ≤ L5 的不同成员）时强制选杰西卡，
  并同样消耗一次 `rngBots()`；否则维持原加权抽签。
- `bondPlan`：`main = bandMain(m, ps)`（策略自带职业队核心；杰西卡座位补谢拉格）优先于按持有量算出的
  focus，缓存键在主盟约非空时追加它；mates / focus / second 的盟约过滤统一走 `BondUnavailable`。
- `MatchPlayerState.BotPager`（`_botPager` 缓存）；`IMatchBotPickHost.PoolLefts/BondPlayable` 与
  `IMatchBotBondHost.IsSolo/Difficulty/BondPlayable` 带默认实现，宿主（MatchSession）给出真值。
- 尚未移植：`pagerPlan / pagerKeeps / pagerCarrier / pagerShowsMissing` 与 shop hunt（寻呼模块携带者、
  买/卖/报价的谢拉格优先），以及 `planMain`（外部 AI 计划）。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724o 批：杰西卡商店路线（pagerPlan / pagerCarrier / pagerBuy / pagerRefresh）

- 新增 `src/Stronghold.Sim/Sim/Match/MatchBotPager.cs`（逐行对应 bot.js §37.69）：
  `PagerHunt` / `PagerPlan`、`PagerKeeps`、`PagerCarrier`、`PagerUse`、`PagerBuy`、`PagerShowsMissing`、
  `PagerRefresh`、`PlannedLevelFunds`；常量 `PAGER_REFRESHES=4`、`PAGER_REFRESH_CHANCE=0.15`、`PAGER_ITEM`。
- `MatchPlayerState` 增 `BotPagerHuntRound` / `BotPagerRefreshes`（每回合的额外刷新计数）。
- 接入：`BotPrepBegin` 先 `PagerUse`（寻呼模块立刻装到最可能给出缺成员的携带者并拿走报价）；
  `BuyLoop` 顶部先 `PagerBuy`（缺成员优先，满手牌先卖不带装备的最弱单张）、填人阶段 `PagerRefresh`、
  商店已有缺成员时不再刷新（`PagerShowsMissing`）；`TakeOffers` 给未持有谢拉格成员 +1000 分；
  `MaybeFreeze(m, ps)` 在买不起缺成员时冻店；`SellWeakestHand` 永不卖最后一份谢拉格成员（`PagerKeeps`），
  新增 `keepCarriers`（不卖带装备的棋子）。
- 未移植：`planMain`（外部 AI 计划）与 §37.71 的 advisor plan 购买目标 / `freezeSearch` / `bandRefresh`。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**（pager 需要 solo 终极 AI 席位，
现有对拍数据不覆盖，属新增分支）。

### 第 724p 批：版本感知内容集（P1c）

- `VersionSets` 增 `IndexBodyOf / DataDirOf / DataUrlOf`（版本基座的 index、数据目录与 URL 前缀）。
- `ContentSetBuilder`：`BaseFor(version)` 为非默认版本读 `data/versions/<slug>/`；`ReadBase` 抽出公用读取；
  版本集合的 cs 哈希加入 `version`，未改动文件的 URL 用 `/data/versions/<slug>/…`；新增
  `PluginSupportsVersion`（玩法插件清单 `versions` 缺省 = 只支持默认版本）。
- `ContentSets.Resolve(..., version)`：memo key 带版本、构建传版本，`VERSION_UNSUPPORTED` 原样透出；
  `Program` 把 `versionSets` 传给构建器。
- `Lobby`：`ResolveRoomContent(..., version)` 以版本基座 cs 解析内容集；`room.setPlugins` 不再整房拒绝插件
  （不支持该版本 ⇒ `VERSION_UNSUPPORTED`）；空插件回到**版本基座**（不是 null）并 hold/release；
  `ApplyVersion` 按上游重新组合内容集（原本 modded 且组合失败 ⇒ 不切版本、广播后放弃）；
  `RoomDataFor` 先内容集数据再版本数据；`seatSettings` 增 `dataOfCs` / `sameOperator` 与「版本房未知戳整份丢弃」。
- 实机（v0.4 app + 临时版本感知插件 `ver-pack` / 旧清单 `old-pack`）：act3 房可应用 ver-pack（cs 带版本、
  `vanilla:false`）、old-pack 与默认版本房应用 ver-pack 均 `VERSION_UNSUPPORTED`、清空插件回版本基座、
  内容集房间切到不支持版本时版本与内容都不变。9/9 PASS。
- 补齐：`Identity.ContentHashInput` 接受 `version`（`contentSet.js` 的 `versionPart` 进 cs）。
- smoke 修正：`tools/smoke-room-content.mjs` 不再复制旧的 `artifacts/gates-app`，改为复制传入的安装再替换成
  最小数据面 —— 与 `--app` 的代码面一致。`--app D:\Stronghold-Protocol\上游\v0.4.0` 下
  `smoke-room-content` **21/21 PASS**、`smoke-content-set` **10/10 PASS**。
  （用 Forge 0.19.1 的 app 跑会因服务器是 0.4.0 而身份不同，这是版本基线差异，不是回归。）

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724q 批：pager 固定种子对拍

- 新增 `tools/dump-matchbotpager.mjs`（import 上游 0.4 `server/match/bot.js`，数据仍用 `reference/app/data`）
  与 `reference/parity/matchbotpager.dump.json`：7 个夹具（forced / short / coop / hard / human / autoplay / otherBand），
  取自 `botBandWeights(m, ps).forced`。
- `MatchBot.ForcedBand`（pagerPick 的公开读面）；Parity 新增 `CompareMatchBotPager`（7 项）并接入 `Program`。
- 结果：`matchbotpager 对拍 7 项`、全量 **PARITY OK**（C# 与 0.4 的 pager 强制策略逐项一致）。

### 第 724r 批：外部 AI 计划校验原语（aiPlan）

- 新增 `src/Stronghold.Sim/Sim/AiPlan.cs`（对应上游 0.4 `server/match/aiPlan.js` 的纯函数）：
  `ValidPlan`（字段 / 边界 / 经济 holdLevel 理由）、`ValidNote`、`ValidUsage`、
  `PlanMain`（最高优先级核心盟约，尊重 `modeInactiveBonds` 与规程 `bondPlayable`）。
- 新增 `tools/dump-aiplan.mjs` + `reference/parity/aiplan.dump.json`（25 项：13 条 validPlan、
  3 条 note、4 条 usage、5 条 planMain）；Parity 新增 `CompareAiPlan` 并接入 `Program`。
- 清理三处已删除 `ContentMentor.cs` 的过期注释。
- 尚未接入：`advisorPlan` 的 `externalAI.planFor` 与 `ps._botSelf` 合并（外部 AI 计划通道未移植）；
  因此 `planMain` 暂未接进 `BandMain` / `botPickBondGroup`，§37.71 advisor plan 的购买目标 / `freezeSearch` /
  `bandRefresh` 同样等待该通道。

验证：`aiplan 对拍 25 项`无误、全量 **PARITY OK**；Sim.Parity（Release）与 Server（Debug）编译 0 错误。

### 第 724s 批：卡面实时数值（showTags）

- 新增 `src/Stronghold.Sim/Sim/Match/MatchShowTags.cs`（对应 0.4 `server/match/showTags.js`）：
  `HasShowTag`、`ItemShowTags`（定期存折 `value + passbook:<uid>`）、`GarrisonShowTags` / 内部 `GarrisonValue`
  （本回合获得干员 / 刷新 / 花费资金；升级特质下一次触发给多少）。
- `ContentGarrisonsMeta` 暴露 `UpgradeKeyOf` / `UpgradeGive`（只算不推进计数）。
- `MatchViewPrep.ItemProgress` 改为 public；`MatchPlayerViews.PieceView` 按上游补齐
  `items[].progress/showTag`、装备自身的 `progress/showTag` 与干员的 `garrisonTags`。
- 无占位符的记录不添键，其它版本视图保持不变。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

### 第 724t 批：showTags 固定夹具对拍

- 新增 `tools/dump-showtags.mjs` + `reference/parity/showtags.dump.json`：用上游 0.4 act3 版本数据，
  对拍 `itemShowTags` 与 `garrisonShowTags` 的 9 个夹具（定期存折长大值 / 无计数器 / 普通装备 /
  获得干员数 / 两种升级特质下一次触发 / 刷新数 / 花费资金 / 无 garrison）。
- Parity 新增 `CompareShowTags`（9 项）并接入 `Program`；没有 act3 数据时打印跳过。
- 结果：`showtags 对拍 9 项`、全量 **PARITY OK**。

### 第 724u 批：Studio 37 条 API 路由验收

- Studio 的 `STUDIO_ROUTES`（上游 0.4 `server/studio/index.js` 共 37 条）在 C# 已全部落地（`Studio.cs` 的
  `ApiAsync` + `plugins/<id>[/<sub>]` 分支）；原先 `Program.cs` / `smoke-studio.mjs` 里「37 条尚未移植」的注释已过期，改正。
- 修 `GET /studio/api/info` 的 `limits.maxPluginBytes`（漏了这一项，比原版少 27 字节）：
  `512 * 1024 * 1024`（`PLUGIN_MAX_BYTES` = cosmetic 类的 512 MB 上限）。`smoke-studio` 由 61/69 → **69/69**（v0.4 app）。
- 26 个 `smoke-studio*` 套件逐个跑（`--app` 分别用 v0.4.0 与 Forge 0.19.1）：
  - **v0.4 app**：authoring 50/64、trial 40/54，其余 22 套全 PASS；`studio-pack`/`studio-preview`/`studio-put-files`
    因 v0.4 发行包不带 `public/assets/local/spine/char` 素材而在造临时 app 时 ENOENT（夹具有缺，不是接口错）。
  - **Forge app**：authoring **64/64**、`studio-pack` **10/10**、`studio-preview` **12/12**、`studio-put-files` **24/24**；
    trial 仍 40/54。
  - 交叉基线的两处差异（不是 Studio 路由缺口）：
    1. `authoring` 的 64 项里，v0.4 JS 的 `MOD_KEYS` 多了 `costMul`（0.4 `shared/plugins/skillSpec.js`），
       C# 的 `PluginSkillSpec.MOD_KEYS` 仍是 Forge/0.3.1 的 45 项 —— 属 **sim/content 基线仍在 0.3.1** 的既定差异。
    2. `trial` 的 diff 落在 `spec.cs` 内容哈希（C# 内容集与 app 的 `computeVanillaContent` 身份不同，既有基线差异）
       以及 Forge 的 `spec.js` 多出 `workshopKits` / `mods` / `workshopBattle` 三键（C# 按 0.4 已移除，见 `Spec.cs` 的
       0.4 注释）。用 v0.4 app 跑时 diff 则落在 `unitInfo.atkInterval`（0.4 新增）等 sim 字段，同样属 sim 基线差异。
- 对拍基线：724 的 recon 退场把 `RenderInfo` 的 `reconMentor` 删了，但 `reference/parity/renderinfo.dump.json` 仍是
  旧副本生成的（带 `reconMentor: null`）。`tools/dump-renderinfo.mjs` 生成时去掉该键（参考副本的 info.js 仍建这个键），
  重新生成基线；`deploy` / `lifecycle` 也按当前 `reference/app` 重新生成（sparse unitInfo）。
  全量对拍 **PARITY OK**。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**；Studio 26 套冒烟见上。

### 下一步

- 外部 AI / LLM 计划通道属**发行包排除**（`llmGate.js`：release 无 `externalAI.js`，`advisorPlan` 恒 null），
  发行基线不需要移植；如需 dev 行为再单独立项。
- `VfxSkillFxRunner` mentor 死代码（可选）。
- **sim 迁移到 0.4 是独立阶段**（不要顺手改）：0.4 的 `unitInfo`（`atkInterval` / `ownerCharId` / `itemProgress`、去掉
  `tokenSkill`）、`animOf` 的 lethania 追击分支、`COLS/ROWS` 由画布 60×45 改成 19×21、`spawnEnemy` 去掉按玩家数的存活上限、
  `spec.js` 去掉 `workshopKits` 等。改动会连锁破坏 `constants` / `grid` / `deploy` / `lifecycle` 等 0.3.1 对拍基线
  （实测 COLS 改 21 会一次打挂 29+ 条 grid 检查），须整批迁移并用 0.4 重新生成所有相关 dump，另立批次。

### 第 724v 批：itemRules + 首领逐干员伤害（leaderHits / leaderRank / leaderOps）

对齐上游 0.4 的装备自编限制与首领伤害排行（此前的核对把 `Damage.cs` 误判为缺 926 行，实际它已是 0.4 的分阶段
伤害管线，本批只补真正缺失的统计/门禁）。

- **itemRules**：新增 `Sim/ItemRules.cs`（`ItemTextForbidsDiy` / `ItemForbidsDiy` / `ChessIsDiy`，正则
  `无法装备给自[编选]干员`）。`MatchPlayerItems.Equip` 增 0.4 的两道门：`benchEquip` 关闭时非棋盘目标
  `BAD_TARGET`；禁自编装备落到自编棋手 `BAD_TARGET(diy)`。`IMatchGameData.BenchEquipAllowed`（版本规则
  `version.rules.benchEquip === false`）；内置 `use_equip_recruit_…` 的 `onEquip` 补同一条自编兜底。
- **leaderHits**：新增 `Sim/LeaderHits.cs`（`Battle.LeaderHitRow` / `NoteLeaderDamage` / `LeaderHits()`），
  `Damage.ApplyHpLoss` 的 bossPool 分支在 `SyncBossHp` 后记账；仅 `boss`/`hidden` 计，`RankedOp` 沿
  `ownerUnit` ≤4 层、uid/pid/defId 合法、tier clamp 0..10。
- **leaderRank / leaderOps**：新增 `Sim/Match/LeaderRank.cs` 与 `LeaderOps.cs`（`cleanLeaderOps`（48 上限）、
  `clientPartsForField`、`syncFieldLeaderOps`、`foldServerLeaderHits`、`leaderTopRows`（DUST=1e-6、top3、
  `dmg=max(1,round)`）以及 `_leaderTopView` 的宿主实现）。`MatchBossRounds.CreditBoss` 增 `ops` 参数与
  `bossReported.ops` / `f.opsReport` / `SyncLeaderOps`，`SharedBossPool.Ops`；`m.public.bossHp` 在有 ops 时
  带 `leaderTop`（`MatchSession` 显式实现 `IMatchPublicViewHost.LeaderTop`）。
- **0.4 删除面对齐**：`bossRounds.js` 已无 `_bossPoolHp` / `_bossEnemyOverrides`（开发者首领覆盖随 dev 面板退场）；
  C# 删除 `MatchBossRounds.BossEnemyOverrides`，`MatchBossStart` 直接用 `wave.overrides`（与 0.4 一致）。
- **对拍**：新增 `tools/dump-itemrules.mjs` / `tools/dump-leaderops.mjs`（import 上游 0.4）与
  `reference/parity/itemrules.dump.json`（3 项）、`leaderops.dump.json`（3 项：rows / parts / top）；
  `tools/dump-matchbossrounds.mjs` 改从 0.4 生成（`FA.bossPoolHp`、去 dev 覆盖），基线重生成（29 项）。
  `Program` 注册 `CompareItemRules` / `CompareLeaderOps`。

验证：Sim.Parity（Release）与 Server（Debug）编译 0 错误；全量对拍 **PARITY OK**（`itemrules 3 项`、
`leaderops 3 项`、`matchbossrounds 29 项`）。

仍待办（本批未做）：`unitInfo` 四字段 / 场地 19×21 / spawn 上限的 sim 整批迁移；AI 策略模块
（aiEconomy / botAdaptive / botBondGroups / botFormationCandidates / botStrategies / botStrategyContract /
botIoletaPolicy / llmGate）；可选服务器件 `stateTransport` / `workers` / `eventLoop`。

### 第 724w 批：sim 整批迁移到 0.4（unitInfo / 19×21 / spawn 上限 / 授予来源）

按上游 0.4 把 sim 层从 0.3.1 的画布坐标系整批切到 19×21 场地坐标系，并补齐 unitInfo 与授予来源。

- **常量基线切 0.4**：`tools/gen-constants.mjs` 改从 `上游/v0.4.0/server/sim/constants.js` 生成；
  `COLS/ROWS` 由 60/45 变为 21/19，删除 `FIELD_COLS/FIELD_ROWS/MAX_ALIVE_ENEMIES_PER_PLAYER` 与
  `Constants.AliveEnemyCap`（0.4 删除 `aliveEnemyCap()`）。C# 里原用 `FIELD_*` 的四处（BondsAddon / KitShared6 /
  OpKits / Tier4c）改用 `COLS/ROWS`。
- **spawn 上限**：`Battle.Spawns` 的队列计数与 `SpawnEnemy` 拒绝阈值改用 `MAX_ALIVE_ENEMIES`（不再按玩家数 ×）。
- **unitInfo**（`Snapshot.UnitInfo`）：新增 `atkInterval`（正有限值 3 位小数，否则不写）、`ownerCharId`
  （token 的 `ownerUnit.def.loadout.diy.charId || def.charId`）、`itemProgress`（逐条浅拷贝）；删除 `tokenSkill`。
  `Unit.itemProgress` 由 `PlayerBattleInput.itemProgress` 复制（`Battle.Players`），`MatchPlayerRound.BattleInput`
  用 `MatchViewPrep.EquippedItemProgress` 写入棋盘棋子。
- **授予来源**（0.4 删 `grantsBonds` / `bondGrants`）：`Morph.MemberBonds` 去掉特质参数；`ContentSupport.UnitBonds`、
  `MatchBondsMeta.PieceBonds`、`UiBonds`（PieceBondIds / GrantedBonds / MorphPairings / BondMembers）只认
  自己的盟约 ∪ 变形同构体；`pieceBonds` 不再按 `removed` 过滤；`UiBonds.DisabledBondSets` 不再把 `removedBonds`
  并入 off；`BriefingBondTip` 增加规程核心分支（第 4 参数）。`UiBonds` 删除全局 `SetMorphPairing`，模式随参数传入。
- **基线重建（0.4 代码 + 0.3.1 数据）**：`constants`、`grid`（夹具改 19×21）、`body`、`targeting`、`loadout`、
  `queries`、`deploy`、`lifecycle`、`devices`、`support`、`traitmods`（键 stride 21）、`matchbondsmeta`、`uibonds`、
  `matchinfo`，其余 stride 敏感项由 `audit-040 --fix-stride` 复跑 0 差异。`tools/dump-grid.mjs` 与
  `tools/dump-ui-bonds.mjs` 改为直接 import 上游 0.4（含 19×21 夹具与新 API 用例）。

验证：Sim（Release）/ Parity（Release）/ Server（Debug）编译 0 错误；全量对拍 **PARITY OK**。

补充（同批 UI info）：`RenderInfo.Render` 按 0.4 `public/js/render/app/info.js` 对齐——新增 `atkInterval` /
`itemProgress` / `progress` / `ownerCharId`，删除 `tokenSkill`（数组 `progress` 按 JS 展开语义得到空表）；
`VfxSkills` 去掉 `info.tokenSkill` 兜底（0.4 走 `skillRecordOf` 的 token 变体）。`tools/dump-renderinfo.mjs` 与
`tools/dump-vfx-skillresolve.mjs` 改 import 上游 0.4 并加新字段夹具，基线重生成。

### 第 724x 批：规程 bench（`regulationBench`）与换人守卫

0.4 `server/match/player/round.js` 的规程整备区输入此前只由 `contentInfo.handPieces` 近似；本批按 0.4 补全：

- `MatchPlayerRound.BattleInput` 新增 `bench`：棋盘棋子带换人守卫（`SWITCH_EFFECTS` 两个 effectKey）时，把整备区
  手牌建成完整战斗输入（`uid / kind / chessId / idx / dir / items / bonds`，外加 `itemProgress / diy / standIn /
  skillIndex / moduleId / potential / cultivate / skin`），否则不写该键。
- `GarrisonsRegulation.SummonFromBench` 改为只读 `ps.input.bench`（0.4 口径），用整条输入 `CreateAllyFromInput`
  上场（保留 `idx` 最大优先、`switch_bond_id` AND、uid 已存在跳过、整备区重生削减转移）。
- `GarrisonsRegulation.RunMinusRespawn` 的 `use_to_hand` 分支落地：按 `input.bench` 给对应单位做待生效 / 立即 /
  排队三种重部署削减。
- 对拍：`tools/dump-matchplayerround.mjs` 切到上游 0.4（动态 import）并新增 `battle.bench` 夹具（换人守卫棋子 +
  两件手牌）；C# `MatchPlayerRoundParity` 同步夹具。**`battle.bench` 与 0.4 JS 逐字段相同**，全量 PARITY OK。

仍待办：opt-in AI 策略注册表（`botStrategyContract` / `botStrategies` / `botAdaptive` / `botIoleta` /
`botIoletaPolicy` / `botFormationCandidates`；默认 legacy 不受影响）；可选服务器件 `stateTransport` /
`workers` / `eventLoop`。

### 第 724y 批：机器人策略注册表 + Ioleta 采购策略

按上游 0.4 补 `botStrategyContract` / `botStrategies` / `llmGate`（release 侧）与 `botIoletaPolicy`：

- 新增 `Sim/Match/BotPolicy.cs`（`IBotPolicy`：买分加成 / 核心 / 可升级 / 目标 / 可搜目标）。
- `BotBuyContext` 增 `policy`；`BuyContext(..., policy)` 把策略核心纳入 `keep`；`BuyScoreOf/BuyScore` 叠加
  `policy.BuyBonus`；`SellJunk/TakeOffers/LevelUp/MaybeFreeze/BuyLoop` 增加可选 `policy` 并还原 0.4 的
  `customPolicy` 分支（含 `deferPolicyMerge`、合成优先、装备跳过、刷新/升级顺序）；`BotPrepBegin` 在策略下
  每个升级前布阵（`arrangeBeforeLevel`）。默认 `policy == null` 时与 legacy 逐行等价。
- 新增 `Sim/Match/BotIoletaPolicy.cs`：`IOLETA_*` 常量、`makePlan`（框架 / 备选 / 目标）、
  `RefreshIoletaPlan` / `IoletaPlan` / `IoletaTarget` / `IoletaCore` / `IoletaSearchTargets` /
  `IoletaBuyBonus` / `IoletaCanLevel`，以及 `IBotPolicy` 适配。
- 新增 `Sim/Match/BotStrategies.cs`：`BotStrategy` 钩子（pickBand / pickCard / prepBegin / prepEnd）、
  legacy 与 ioleta 两个内置策略、`GetBotStrategy` / `GetBotStrategySeats`（`seat:id,…` / `{seat:id}`、≤4、
  0..3、重复/空值报错）、release 下 `external → legacy` 与 `ReleaseIgnoresExternalAi`。
- `MatchSession` 增 `bot` / `seatBots` / `BotFor(ps)`，构造时按 `opts.botStrategy(Seats) ?? SP_BOT_STRATEGY(_SEATS)`
  解析；`BotPickBand`（合作局离席座位按 legacy）、`BotPrepBegin/End`、`BotPickCard` 改走策略。
- 新增 `tools/dump-botioletapolicy.mjs` + `botioletapolicy.dump.json`（4 个夹具：空手 / 已有成员 / 备选盟约 /
  精英，覆盖 plan/targets/core/search/bonus/canLevel）；C# `BotIoletaPolicyParity` 逐项对拍通过。

验证：Sim（Release）/ Parity（Release）编译 0 错误；`botioletapolicy 对拍 4 项`；全量 **PARITY OK**。

仍待办：`botAdaptive` / `botFormationCandidates`（自适应布阵候选）；可选服务器件 `stateTransport` /
`workers` / `eventLoop`。

### 第 724z 批：自适应布阵候选 + 策略注册表对拍

- 新增 `Sim/Match/BotFormationCandidates.cs`：`formationRelations` / `preservesFormation` /
  `refineFormationSteps`（接触启发式；保持输入顺序、无 RNG、无演练）。
- 新增 `Sim/Match/MatchBotAdaptive.cs`（`MatchBot` partial）：`ContactCandidatePlans` /
  `AdaptiveCandidatePlans`（0.4 `contactCandidatePlansSteps` / `adaptiveCandidatePlansSteps`）；
  `MatchBot.Arrange` 增 `adaptive` 参数，最终布阵且 `botRehearsal > 1` 时追加接触修复候选；
  `BotPrepBegin` 透传 `adaptiveArrange`。
- `BotStrategies` 注册 `adaptive` / `ioleta-adaptive`（先者在 legacy 采购上叠加自适应布阵，后者在伊奥莱塔采购上叠加）；
  `BotUnit` 增 `uid` / `kind`。
- 对拍：`tools/dump-botformationcandidates.mjs` + `BotFormationCandidatesParity`（relations / preserves /
  refine / refine1 / refine0，5 项）；`tools/dump-botstrategies.mjs` + `BotStrategiesParity`
  （ids / unknown / seats，3 项，含错误文案逐字相同）。

验证：Sim / Parity / Server 编译 0 错误；`botformationcandidates 对拍 5 项`、`botstrategies 对拍 3 项`；
全量 **PARITY OK**。

仍待办：可选服务器件 `stateTransport`（m.state 增量）/ `workers` / `eventLoop`（Node 专用）；
其中 `stateTransport` 是客户端可回落的协议优化，`workers` / `eventLoop` 是 Node 运行时设施，C# 无对应物。

仍待办：AI 策略模块（aiEconomy / botAdaptive / botBondGroups / botFormationCandidates / botStrategies /
botStrategyContract / botIoletaPolicy / llmGate）；可选服务器件 `stateTransport` / `workers` / `eventLoop`；
0.4 还有 `regulationBench`（规程 bench 召唤）未移植。
### 第 724aa 批：stateTransport（m.public 增量，opt-in）

- 新增 `src/Stronghold.Server/StateTransport.cs`：逐行对应上游 0.4 `server/stateTransport.js`。
  - `DELTA_KINDS = { m.public }`（0.4 只压公开视图；m.private 保持整帧）。
  - 每条连接自己的 `seq` 计数器；整帧 `{t:"m.state",kind,seq,full}`，增量
    `{t:"m.state",kind,seq,base,patch}`，按真实 UTF-8 字节比较取更短者（大改动回退整帧）。
  - 基线来自**编码后 JSON 解析出的不可变视图**（`ConditionalWeakTable<msg, Snapshot>`，
    与上游 `snapshots` WeakMap 对应），patch 按 `(previousSnapshot)` 缓存；`commit` 只在帧成功入队后执行。
- 接线：`Peer.Send` 对 `m.public` 走 `Delta.Prepare`，入队成功才 `commit`；`Peer.Room` setter 调
  `Delta.SetRoom`；`hello` 读 `delta` 调 `Negotiate`；`state.resync` / 重连走 `ResyncPeer` 的 `Delta.Reset`；
  `TransferAiSeat`（观战者接管 AI 座位）按上游 `aiTakeover.js` 重置增量基线。
- 未协商（未发 `delta:1`）的客户端行为逐字节不变；协商失败的帧自动回整帧。

验证：Server（Debug）编译 0 错误；新增 `tools/smoke-statedelta.mjs` 实机 **10/10 PASS**——
delta 连接首帧 full、后续出现可套用 patch（base 链正确）、seq 单调、收不到原始 m.public、m.private 仍整帧；
普通连接收原始 m.public 且收不到 m.state。Sim.Parity（Release）编译 0 错误，全量 **PARITY OK**。

仍待办：`workers`（SimulationPool）与 `health/eventLoop.js`（Node 事件循环采样）为 Node 运行时设施，
C# 无对应物，按 `UPSTREAM-0.4.0-ASSESSMENT.md` 收口说明，不再移植。

### 第 725a 批：0.4 bot 计划 / 盟约 / 阵容 / 买分

- `Sim/AiPlan.cs` 补齐 0.4 `aiPlan.js`：`advisorPlan`（外部计划 + `ps._botSelf` 合并）、`planOf` / `planContains` /
  `planSells` / `planItemWanted` / `planEquips` / `ownsElite` / `planCopyUseful` / `planBuyTarget` / `planUnitWeight` /
  `planPlacementWeight` / `planMainFor`；`Sim/Match/AiEconomy.cs` 移植 `planProtected`（保留计划买入 / keep / 盟约降档）。
- `MatchPlayerState` 增 `BotSelf`（`BotSelfPlan`）与 `AdvisorBought*`；`MatchBondsMeta.ComputeBondsWithout`（去掉一枚棋子的计数）。
- `MatchBot`：`TeammateBonds` / `MainCoreBond` 语义修正（排除自己的策略盟约）、`FocusBond`（`CORE_LOCK` / `FOCUS_PRIOR` /
  队友 −30 / 池项）、`BondPlan` key 加 reservations + 计划主盟约、`SecondBond`、`SelfPlan` / `BotIntentPrep`、
  `PagerSeat` 先看计划；`BuyScore` 接入 `planUnitWeight` / `EngineFor`（`ENGINE_BONUS`）/ 治疗档 / 队友共享 −18/−12；
  `UnitBase` 接入计划权重 + 引擎；`LineupScore` 加 `CORE_TOP_TIER` / `TOP_ABOVE_CAP` / 单人治疗；`ChooseLineup` 增核心盟约
  整档种子与 `ClimbLineup`；`SellJunk` 接入 `pagerKeeps` / `planProtected` / `planSells` / `CORE_KEEP_OWNED` / 合作板凳 4；
  `BotUseCommand`（经济侧 + 装备后的战斗标记）；备战顺序按 0.4 插入 `selfPlan` / 指令 / `takeOffers`；
  `LevelUp` 接入计划 `holdLevel` / `level` 下限、`BOT_MAX_LEVEL` 封顶与 0.4 `LEVEL_TARGET`；`FundsReserve` 接入计划
  `reserve` / `saveForInterest`。
- 对拍基线切到 0.4（直接 import 上游 `server/match/bot.js`）：`matchbotbond`、`matchbotbuyscore`、`matchbotlevel`、
  `matchbotvalue`、`matchbotlineup`、`matchbotjunk`、`matchbotitem`、`matchbotprep`。

验证：Sim / Parity 编译 0 错误；上述 dump 中 `matchbotbond` / `buyscore` / `level` / `value` / `lineup` / `junk` /
`item` 全部通过。**未通过**：`matchbotprep.prepBasic` / `prepFull` —— 0.4 备战里的装备 / 变形同构体（`sellMorphBringers` /
`isMorph` / `morphPlan` / `isBondItem` / `topAboveCap` / `holdsBondItem` / `eliteItem` / `dollItem` / `nineItem` 等）尚未移植，
导致装备与最终布阵不同。下一批：0.4 装备 / 变形 / 最终攻势（`fa*`）与交易（`tradeOnce` / `acquireLayers` 等）移植，
随后重跑 `matchbotprep` 与全量对拍。

### 第 725b 批：0.4 装备 / 变形同构体 / 购买规则 / 计划经济 / 交易层

- `MatchPlayerState` 增 `ItemCards()`；`MatchBotItems` 移植 `IsBondItem` / `IsMorph` / `BringsMorph` /
  `SellMorphBringers` / `MorphPlan`，`EquipItems` 按 0.4 重写（变形同构体落位、缪尔赛思 + 转职装备、计划 keep、
  立刻晋升类等待、留一件九炎转职、计划装备回落）。
- `ItemTarget` 对齐 0.4：计划 keep / 指定携带者、`EFFECT_ALIAS` 与 `FIRST_BOND_KEYS`、死对子、寻呼模块 →
  `pagerCarrier`、`prep_end_act_bond` 空位、SP 技能点落点、借装备 / 维多利亚排序、自编禁装过滤。
- 购买规则（§37.39/§37.41/§37.44）：商店装备只买「能合成 / 计划点名 / `shopItemWanted`（晋升、玩偶、九炎、借装备）」，
  `buyOffer` 记录计划保护并在买装备后立刻装备、玩偶即刻装上消耗、`wantedSlots` 免刷新比较、买不起的计划目标先冻结。
- 计划经济：`AdvisorPrepState` / `BuyOffer` / `BuySlot` / `PlanTargetBuy` / `PlanItemRoom` / `CanFreezeSearch` /
  `PlanSpend` / `SpendDown` 接入备战顺序（levelUp(spare) → planSpend → spendDown → maybeFreeze）。
- 交易层（§35.63/§37.35/§37.60）：新增 `MatchBotTrade.cs`（`AcquireLayers` / `GainCountLayers` / `RefreshLayers` /
  `TradeOnce` / `LayerRefresh` / `CoreGap`），买循环接入 `tradeOnce` / `layerRefresh`；`coreStep` / `bandStep`
  让 focus 核心盟约的新成员在满阵容 / 升级前也能买。

验证：Sim / Parity / Server 编译 0 错误；`matchbotbuy` 切 0.4 基线后 10/10 通过；`matchbotprep` 仍 2 项未通过
（`prepBasic` / `prepFull`）。已确认双方商店 RNG / 刷新次数 / 购买数 / 资金 / 装备数一致，最后差在购买的具体棋子与布阵
（C# 留了两张 `chess_char_1_03_a` 并上场，0.4 上场 `chess_char_2_04_a` 而把初始 1_03 留在手上）。下一批继续缩小这一差异
（重点：`botRefresh` / `bandRefreshGain` / 满阵容购买增益与 `chooseLineup` 的细节），之后再收 `fa*` 最终攻势。

### 第 725c 批：刷新期望值补齐 + 备战剩余差异定位

- `RefreshValue` 补上 0.4 的两项：引擎对子第三份的 `2 × ENGINE_BONUS`，以及 `coreGap` 的「刷新可能刷出 focus 核心盟约缺失成员」
  期望值（`CORE_HIT × (1 − miss)`；`bandRefreshGain` 尚未移植，按 0 计）。
- 效果：`prepBasic` 的购买序列与 0.4 完全一致——先补 5 人，随后两次刷新（原 C# 会直接买 2_08），再买 `2_04`；
  刷新次数、资金、购买数、装备数、商店最终格子两边逐项相同。
- 剩余差异定位：0.4 的 `arrangeSteps` 在 final 阶段会把 `plans[0]` 换成 `positionPlanSteps(...)`（位置类特质重排），
  C# 尚未移植该步；因此两个备战夹具都只差**同一次两枚棋子的换位**（`chess_char_6_03_a` 与 `chess_char_1_02_b`
  在 `11,5` / `12,4` 之间）。`planLayout` 的落点表本身两边一致。

验证：Sim / Parity / Server 编译 0 错误；全量对拍仍为 `matchbotprep.prepBasic` / `prepFull` 两项。下一批：移植
`positionTraitsOf` / `prepTraitValue` / `positionTraitValue` / `positionPlanSteps`（含 `rowChess` / `chessAhead` /
`GIFT_VALUE` / `POSITION_TOLERANCE`；devour 分支可后置），再收 `fa*`。

### 第 725d 批：§37.37 位置特质重排（`positionPlanSteps`）

- 新增 `src/Stronghold.Sim/Sim/Match/MatchBotPosition.cs`（partial `MatchBot`），逐行移植 0.4 `bot.js` §37.37：
  - `PositionTraitsOf`——从 `garrisonIds` 读 pos / row / row3 / rowSkill / grant / mostRight / extra / trigger / copy
    九类位置特质（含 `give_garrison_id ?? give_garrion_id`、`层数+` / `所有` / `同一行最右边` 文本判定），
    按 `chessId` 用 `ConditionalWeakTable` 缓存（对应 `m._botPosTraits`）。
  - `PrepTraitValue`——白面鸮 / 塞雷娅 复制时，一次备战的特质值（`SERVER_ADD_BOND_*` 全表、同行门槛跳过、`GIFT_VALUE`）。
  - `PositionTraitValue` / `PositionValue`——各项位置特质每回合的层数收益（最终攻势不吃 `IN_BATTLE` / `PREP_START` 层）。
  - `PositionPlanSteps`——把默认布阵按位置特质重排：特质棋子换到任意合法格 / 朝向并与占位者互换，搭档挪到特质看向的格
    （身前 / 身后 / 同一行），最多 4 轮；只在位置值 `> curT + 0.5` 且布阵值不低于默认布阵 `1 − 0.03` 倍时采纳。
  - `devourOnly` / `feed`（§37.70 海沟吞噬 / §37.77 喂食，依赖 `devourModel` / `feedDps`）暂返回 null，等 `fa*` 批次。
- `MatchBot.Arrange`（`MatchBotPrep.cs`）在 `adaptiveCandidatePlans` 之后、`deploy` 分支之前接入：
  `if (final && plans.Count > 0) { var pos = PositionPlanSteps(...); if (pos != null) plans.Insert(0, pos); }`
  （对应 0.4 的 `plans.unshift(pos)`）。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（`matchbotprep` 3/3 通过，此前 `prepBasic` / `prepFull`
只差的那次两枚棋子换位已消失）。下一步：`fa*` 最终攻势（`faKeeps` / `faItemHunt` / `faDamageLineups` /
`leaderChainPlan` / devour `devourModel` / `devourMarks` / `feedDps`）与 `bandRefreshGain`。

### 第 725e 批：§37.67 最终攻势伤害装备 + §37.35 开局策略刷新加成

- 新增 `src/Stronghold.Sim/Sim/Match/MatchBotFinalAssault.cs`：
  `FaItemMods` / `FaSumMods` / `FaAttackRate` / `FaModDps`（ATK% / ASPD / 叠攻速 / 穿抗 / 弱点伤害、流失装备作废）、
  `FaHunts` / `FaHuntDefers` / `FaRehearsalTicks` / `FaFightSeconds` / `FaLead`、
  `FaItemTarget` / `FaEquipHeld` / `FaKeeps` / `FaItemHunt`（卖板凳 → 刷新找伤害装备 → 买到立刻装）。
- `MatchBot.BandRefreshGain`（§37.35：前两次刷新自带成员 / 佩佩升级后填满 / 贾维每 6 刷一份），接入 `RefreshValue`
  的 `rigged`（此前恒 0）。
- `MatchPlayerState` 增 `BotFaHunt` / `BotFaLead` 字段；`EquipItems` 增 `faHuntDefers` 延迟、`ResolveTemp` 开头跑
  `FaItemHunt`、`SellWeakestHand` 补 `faKeeps` + `planProtected` + `planSells` 优先卖。
- `UnitBase` 补 0.4 的 `faDps/coopDps × effDps / 100` 项。
- 新增 `tools/dump-matchbotfa.mjs` + `MatchBotFaParity.cs`：183 项（全部装备 mods、sum、rate、modDps、
  bandRefreshGain 11 种、hunts、ticks）**与 0.4 逐位相同**。

### 第 725f 批：候选阵容（§37.37 faLineups / §37.62 faDamageLineups / §37.63 coopAltLineups）+ §37.70 吞噬

- `MatchBotLineup.cs` 增 `BenchSwaps` / `LineupDiffs` / `FaLineups` / `FaDamageLineups` / `CoopAltLineups`；
  `Arrange` 按 0.4 重排：变体条件加 `bossWaveOf`，faLineups 插入默认布阵后，位置重排仍排第一，
  伤害 / 合作阵容排在其它候选之后，且统一改用 `rehChosen` 应用与演练（换进来的棋子也上场）。
- `MatchBotPosition.cs` 增 §37.70 吞噬：`DevourModel`（损失/HP/练度/海沟/复活档）、`DevourMarks`（模拟顺序、
  四邻 / 身前、递归标记、复活扫描）、`DevourValue`；`PositionPlanSteps` 支持 `devourOnly`（`feed` 仍待 §37.77）；
  `Arrange` 对普通回合追加 `DevourTwinsSteps` 候选（排在其它候选之后）。
- `PlanLayoutSteps` 补 `planPlacementWeight`（0.4 的计划落位偏好，`AiPlan.PlanPlacementWeight` 增 `gdFallback`）。
- 新增 `tools/dump-matchbotdevour.mjs` + `MatchBotDevourParity.cs`：8 项（marks / down / markedBy / value，含海沟与
  行优先两种）**与 0.4 逐项相同**。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（matchbotfa 183 + matchbotdevour 8）。剩余：首领场
排练（`bossCandidateOpts` + 首领伤害计数 + 演练上限）、`leaderChainPlan` / body / strike / hold、§37.77 喂食
（`leaderShareOf` / `feedDps`）。

### 第 725g 批：首领场的排练 / 身体模型 / 首领链条 / 停止方案 / 喂食

- 排练规则切 0.4 `server/sim/rehearsal.js`：`RehearsalScore` 增首领伤害 / 层数 / `FA_LEAK_SECONDS`，首领场先比
  `首领伤害 × (1 − 漏怪 / 150)` 且不提前停；`RehearsalRun` 增 `stage` / `tickBudget` / `zeroComplete` / `stopReason`。
- 首领场候选：`IMatchBotRehearsalHost.BossCandidateOpts`（默认 null）+ `MatchSession` 实现（该组首领波次、逐位
  `onBattleStart`、队伍 LP、`Geo.BOSS_RECT`、独立 `faRehearsalSeed`、每候选一份共享血池、悬赏出怪）；
  `CreateRehearsal` / `CreateArrangeRehearsal` / `CreateRehearsalJob` 首领场可演练，cap 用 `faRehearsalTicks`。
- §37.67 首领伤害计数：候选战斗挂 `hpChanged` 钩子（priority −2000，`bot-fa-items`），按 `credit.uid` 累加非盟友
  首领池伤害；`RehearsalJob.Run` 结束记 `ps.BotFaLead`（`FaItemTarget` 从此读到真实每棋子首领伤害）。
- 身体模型：`Field(m, ps, body)` 单列缓存槽（`CachedPathBody`）；自缚首领（SELF_BOUND）用 `Body.BodyKeys` 在出生格
  铺 5×3 身体格，十字打击（PLUS_STRIKE + `rangeRadius`）铺打击格；走路首领用 `BossGroundPath`（Grid 流场 + 障碍）
  并标 `route.lead`。`MatchBotModel.lead` / `MatchBotRoute.lead` 新增。
- `MatchBotLayout.Value` 增 body 项（每名覆盖身体的输出 +body×DPS）与 strike 项（相邻两名 / 非阻挡者的间距惩罚）；
  `PlanLayoutOpts.holdTiles`。
- 新增 `LeaderChainPlan`（§37.33）、`LeaderBlinks` / `LeaderHoldPlans`（§37.74）；`Arrange` 按 0.4 顺序插入
  leaderChain、body 候选、伤害阵容的第二份（body / leaderChain）、strike 间距方案、停止方案，`more` 预算与 0.4 一致。
- §37.77 喂食：`LeaderShareOf` / `FedAtk` / `FeedDps`（含浊心斯卡蒂 3 技能）/ `DevourFeedSteps`；
  `PositionPlanSteps` 拆出核心，支持 `devourOnly` / `feed` / `rate`（`PositionFeedRate` / `PositionFeedPlan`）。
  `Arrange` 的首领场候选改用 `DevourFeedSteps`。
- 新增 `tools/dump-matchbotbody.mjs` + `MatchBotBodyParity.cs`：4 项（自缚身体格、十字打击 L/R、普通首领路线 lead）
  **与 0.4 逐位相同**。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（新增 matchbotbody 4 项）。剩余：`leaderChainPlan`
的演练对照夹具、`bossGroundPath` 巡逻路径夹具、以及 `createContactPrepSteps` 之外的收尾。

### 第 725h 批：换人阵容应用 / 计划保护的撤回 / 临时区收尾

- `LayoutPlan` 增 `lineup` / `swaps`；`Arrange` 按 0.4 给 faLineups、伤害 / 合作、strike、hold 的候选打上阵容与交换表，
  位置重排继承 `plans[0].lineup`，吞噬双胞胎 / 喂食候选复制源计划的标签。
- `ApplyPlan` 按 0.4 重写换人：换入棋子先站到被换下那块棋的格上；主循环后补「被换下那块还在场上」的二次尝试
  （去换入棋的规划格，或回手牌），最后才填剩余空格。
- `Arrange` 撤回未选中棋子时补 §37.69 / §37.71：手牌满时 `pagerKeeps` / `planProtected` 的棋子先卖最弱的未选单张，
  计划保护的棋子还可以 `PlanItemRoomFor` 销毁一件 ≤2 价的手牌装备腾格。
- `ResolveTemp` 的棋子分支补 `planProtected` 回手牌与 `pagerKeeps` 拆对子兜底。
- `BotPrepBegin` 对齐 0.4：开头 `ps.AutoPickCommands()`，`PagerUse` 不再按自定义策略跳过（`pagerUse` 自身决定）。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**。





### 第 725i 批：adaptive 演练预算（limits）/ 首领链条对比夹具

- `createRehearsalSteps` 的 adaptive `limits` 移植到布阵侧：`Arrange` 在 `(deploy || adaptive) && plans.Count > 1`
  时按 0.4 计算 `stage = 3`、`tickBudget = 6 × (首领场 ? faRehearsalTicks : rehearsalCap(wave.timeLimit))`；
  `!deploy` 时同步 `job.Run()` 并落 `rehChosen + job.best`，`deploy` 时先落 `chosen + plans[0]`。
- `CreateArrangeRehearsal` 对齐 0.4 的 `candidateLimit` / `maxCandidates`：`(adaptive ? 8 : botRehearsal) + extra + more`、
  `min(REHEARSAL_MAX_CANDIDATES, 8 + more)`；带预算时生成阶段不预建战斗（工厂逐份构建），并 `cands.length = inputs.length`。
- `RehearsalJob` 增 `stage` / `tickBudget` / `stats`；`Run` 用 `RehearsalRun(..., stage, tickBudget)` 并在每次 run 后记
  `{ totalTicks, completed, considered, stopReason, choice, candidates }`（与 0.4 `job.stats` 同形）。
- 委托排练：`DelegateRehearsal` / `CreateDelegatedRehearsalJob` 透传 `stage` / `tickBudget`，`b.rehearsal` 帧在
  limits 非空时带 `limits` 键（否则不带，与 0.4 的 `...(limits ? { limits } : {})` 一致）。
- 新增 `tools/dump-matchbotrehearsallimits.mjs` + `MatchBotRehearsalLimitsParity.cs`：4 项（budget / stage(zero) /
  combo / early），比对 `cap`、`done`、`stats`、`best`，**与 0.4 逐位相同**。
- 新增 `tools/dump-matchbotleader.mjs` + `MatchBotLeaderParity.cs`：7 项（首领链条 base/plan、停手两份方案、
  非首领回合 / 无 blink 门槛），折返路线死路 + 固定阵容，**与 0.4 逐位相同**。

验证：Sim.Parity 编译 0 错误；全量对拍 **PARITY OK**（matchbotrehearsallimits 4 + matchbotleader 7）。

剩余：`bossGroundPath` 的 `stage.rows` 巡逻路径夹具；`equipHand`（规程装备栏）仍整体未移植。

### 第 725j 批：规程装备栏 `equipHand`

- 数据面：`IMatchGameData.EquipHand`（默认 false）+ `MatchGameData`（`config.version.rules.equipHand === true`）。
- `MatchPlayerState`：`EquipHand` / `HandSlot(kind)`（装备看整备区可见行）/ `TempEmpty`（装备行不算）/
  `TempDue` 改 `double`（装备行 = ∞）/ `PutTemp`（装备行不记到期、不提示，否则记到期 + `NoticeStash`）/
  `StowSplit`（装备进右→左的整备区行、棋子进手牌、都满进隐藏暂存）/ `FillSplitHand`（按种类各补各行）/
  `TempPieces`（规程只看隐藏暂存）/ `ResolveStash`（只清隐藏暂存，装备行永不过期）。
- 规则面：`pickReward` / `buy` 的 `handFull` 改用 `HandSlot(kind)`；`setReady` 的取消就绪改遍历 `TempPieces()`；
  `unequip` 规程分支（`HandSlot('item')` 无格 ⇒ `HAND_FULL`，否则 `stow(allowTemp:false)`）；`move` 禁止装备进手牌、
  支持整备区行内换位（与占用者对调并带回到期）；`PutBack` 按种类回位；`RoomForOutOfRange` 只数手牌格；
  私人视图 `temp` 只暴露装备行并提供 `stashCount`；invariants 增「手牌无装备 / 装备行无到期 / 暂存件不等待空行」三判；
  audit 的到期检查改为只认 `_tempDue` 表（与 0.4 相同）。
- 机器人：`takeOffers` 用 `handSlot(picked.kind)`（装备满先 `equipItems`）；`buyScore` 商店装备用 `handSlot('item')`；
  `planItemRoom` 规程看装备行空位；`planItemRoomFor` 在规程下直接 false；`freeHandSlot` 的「先销毁悬赏法术」只在非规程；
  `makeHandRoom` 增装备分支（穿上腾行 / 销毁最便宜的其它装备）；`resolveTemp` 全程按 `tempPieces()` 与 `handSlot` 分流；
  `faItemHunt` 的购买上限用 `handSlot('item')`。
- 新增 `tools/dump-equiphand.mjs` + `EquipHandParity.cs`：9 项（初始槽位 / 装备与棋子 stow / 装备溢出 / 手牌满棋子溢出 /
  期末结算 / 行内换位与非法入牌 / 装备行就绪与隐藏暂存挡就绪），**与 0.4 逐位相同**。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（equiphand 9）。

### 第 725k 批：`bossGroundPath` 的贴图巡逻路径夹具

- `tools/dump-matchbotleader.mjs` 增一组 `path.*`：用真实 `stages.json` 的 `rows` / `tiles`（同时作为 `legend`）+ 两个 `crate`
  障碍（[4,10] / [4,11]），首领路线 `[5,10] → [2,10] → [5,10]`，逼 `bossGroundPath` 走 `[5,9]→[4,9]→[3,9]→[2,9]` 的绕行；
  比对 `fieldModel` 的路线格 / dwell / lead、`leaderChainPlan` 与两份 `leaderHoldPlans`。
- 夹具项从 7 增至 10，**与 0.4 逐位相同**（`matchbotleader` 10 项）。

验证：Sim.Parity 编译 0 错误；全量对拍 **PARITY OK**。

### 第 725l 批：上游版本注册表（`shared/versions.js`）

- 新增 `Sim/VersionRegistry.cs`：`OfficialVersion`（id / season / family / label / roomModes / dir）、`VERSIONS` 五条
  （act2 默认、act2@V2_1、act1、act1@V1_1、act3@V3_1 规程）、`DEFAULT_VERSION` / `LOBBY_DEFAULT_VERSION`；
  `VersionById` / `VersionSlug` / `VersionOfData` / `OfficialModeId`（含规程「一个难度多个模式」的天梯分支，
  复用 `LobbyInfo.ModeIdFor`）。纯函数、加法式接入，不动现有引擎路径。
- 新增 `tools/dump-versions.mjs` + `VersionParity.cs`：37 项（注册表、byId / slug / 空与非字符串输入、versionOfData
  七种、真实 config 的九个 mode 解析、合成天梯配置六种），**与 0.4 逐位相同**。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（versions 37）。

P1 的下一步（另立批次）：`server/versions.js` 服务（版本数据目录 / 延迟加载 / welcome / cs 索引）与服务器接线。

### 第 725m 批：版本守卫接线 / 注册表去重

- `OfficialVersions`（Server）不再自己维护一份注册表：`Versions` / `ById` / 两个常量改为由 `Sim/VersionRegistry.cs`
  派生（`EnabledFromEnv` / `VersionDataDir` / `Slug` 保持原签名），消除两份会漂移的表。
- `Spec.CreateBattleFromSpec` 补 0.4 的版本守卫：`spec.version != null` 时必须登记过，且与载入数据的
  `config.version.id` 相同，否则抛 `Battle version … does not match loaded data`（`VersionRegistry.VersionOfData`）。
- 新增 `tools/dump-specversion.mjs` + `SpecVersionParity.cs`：3 项（未登记 / 版本不匹配 / 匹配并正常建场），
  **与 0.4 逐位相同**（C# 侧只比对 `ok` / `stageId` / 错误文案）。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（versions 37 + specversion 3）。

### 第 725n 批：审计驱动的 0.4 小差异（battleinit / 观战相机 / 统计 v3 / 观战席重同步）

用 `tools/audit-040.mjs --fix-stride` 对既有夹具做 0.4 对照，挑出并修掉四处真实差异：

- **battleinit / fieldMeta 的 `area` 退场**：0.4 的 `Battle` 与 `fieldMeta()` 都没有 `area`；删除 `BattleOpts.area`、
  `Spec` 的 `spec.area` 映射、`Battle.area` 与 `FieldMeta` 的 `[area]` 键，`dump-battleinit` 基线同步重建。
- **观战相机 `cameraLayers`**：0.4 不再有「镜像双带普通场」特例，也不再读布局；`Observe.CameraLayers` 去掉 `layout`
  参数与 `dualNormal` 分支，`WatchBonds.PlayerLayer` 同步去参数；`observe` / `watchbonds` 基线按 0.4 重建（各 1 项）。
- **统计数据 v3（DESIGN §35.23）**：`STATS_VERSION` 2→3；记录可带官方版本 `version`（`versionOf` / `recordVersion` /
  `recordsOfVersion` / `recordsOfSeason`，`normalizeRecord` 写入且不参与 id 哈希，`buildRecord` 读 `ctx.version`，
  `buildQuitRecord` 读 `state.room.version` 或 `m.public.version`，压缩帧保留 `version`，迁移 2→3 为不改写）；
  `uistats` 基线重建。
- **观战席重同步不再等价于成员变化**：0.4 `addSpectator` 只 `guard(() => _resync(s))`；`MatchWatch.AddSpectator` 去掉
  `MarkMembershipChanged`，`matchwatch` 基线重建。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（battleinit 2、observe 1、watchbonds 1、matchwatch 9、uistats）。

### 第 725o 批：联防的 0.4 收窄（100 席变体退场）

- `MatchUnitePhase.UniteTick` 按 0.4 只读 `runner.fields[0]`：删掉多计划聚合分支与 `UniteTickMany`；
  同时删除已无引用的 `MatchUnitePhase.UnitePlanFor` / `UniteFieldFor`（0.4 的 `unitePhase.js` 不再有变体选择）。
- `MatchUniteLeft.UnitePlanFor` 改为只取 `m.UnitePlan`；`UniteFieldFor` 改为第一块 `kind === 'unite'` 场地
  （0.4 `_uniteLeft` 的读法）。`matchuniteplan` 基线裁掉 7 项已删函数的用例（27 → 20）。
- `matchunittick` / `matchuniteleft` 基线按 0.4 重建（tick.many 只读第一块场地；100 席变体用例返回 null）。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（matchunite 18、left 15、plan 20、opts 5、
start 5、variant 5）。

### 第 725p 批：`onGainItem` 退场与 metaPack / economy 基线切 0.4

- 0.4 的 `effectsMeta.js` 已没有 `onGainItem` 钩子，`GARRISON_HOOK` 也没有 `SERVER_GAIN_ITEM`；`MatchMetaRegistry.HOOKS` /
  `GARRISON_HOOK` 同步删除，并一并删掉 0.4 同样没有的 `onBondActivate` / `onBondChange`（0.4 HOOKS 恰为 20 个）。
  `MatchPlayerState.AcquireItem` 不再派发 `onGainItem`。
- 0.4 的 `MetaRegistry` 也没有 `fork()`，且 `server/match/metaPack.js`（声明门 / 受限注册表 / 装配）整体退场
  （改由 `server/sim/content/extensions.js` 的插件注册承担）。`matchmetapack` 夹具改为只对拍 0.4 仍存在的
  **constants**（HOOKS / GARRISON_HOOK / MAX_DEPTH）与 **registry**（含 warnings 的钩子清单）两项；port 侧的
  workshop 声明门（`GuardedMetaRegistry` / `buildRoomRegistry`）保留给自身 workshop 装配面，不再进入 0.4 对拍。
- 修 `tools/dump-matchplayereconomy.mjs` 使其能在 0.4 下运行：假 `gd` 补 `band()` / `leftoverKeptBands` /
  `config.version.rules.equipHand`，假 `m` 补 `chessExcluded()`；基线按 0.4 重建（`buy.itemState` 不再有
  `dispatch onGainItem` 一条）。

验证：Sim.Parity / Server 编译 0 错误；全量对拍 **PARITY OK**（matchmetapack 2、matchplayereconomy 50）。

### 第 725q 批：伤害管线夹具切 0.4 `server/sim/attack/*`

- `tools/dump-damage.mjs` 改为导入 0.4 的 `attack/{calculation,helpers,hit,element,heal,transfer,effects}` 与
  `sim/attack.js` 门面：假 battle 按 `battle/combat.js` 实现 `dealDamage`（单参 = `attack.dealDamage(request)`，
  多参 = `legacyDamage`），用例统一走 `resolveDamage(ctx)`；删掉 0.4 已移除的 `absorbShields` 项，改由
  `injuryEffects` 的真实护盾用例覆盖；`redirect` 项换成 `transfer`（`reserveTransfer` / `applyTransfers`）。
- 新增对拍项：**helpers**（applyWay / attackType / dodgeMode / ignoresDamageCancellation / cancelDamage / hasHp /
  sleepBlocks / liftoffEvades）、**calculation**（attackInput / officialExpectedAmount / calculateBaseDamage /
  estimateTargetDamage，含 `resolved` 与无来源）、**transfer**；`mitigate` 补元素抗性 100 / −5 两例。
- C# 对齐：`DamageInfo.origin`；`MakeDamageInfo` 的 `canDodge` 默认改为 0.4 的 `type !== 'element'`（`dodgeMode`
  显式时按它不是 `ignore`）；`DamageInfoDict` 带上 `attackType` / `applyWay` 与条件键 `origin` / `dodgeMode` /
  `calculation` / `ignoreCancelReasons`；公开 `IgnoresDamageCancellation` / `DamageDodgeMode` / `CancelDamage` /
  `SleepBlocks` / `LiftoffEvades` / `AttackInput` / `CalculateBaseDamage` / `EstimateTargetDamage` /
  `OfficialExpectedAmount`；`ApplyTransfers` 去掉多余 `dmg` 参数（改读 `ctx.dmg`，与 0.4 一致）；
  删除 0.4 已无的 `Damage.AbsorbShields`（护盾吸收并入 `InjuryEffects`）。

验证：Sim.Parity / Server 编译 0 错误；`damage` 对拍 123 项、全量 **PARITY OK**。

### 第 725r 批：装备格 / 部署区 / 玩家侧 0.4 收口

- **部署图不再跟踪 boss 区**：0.4 `player/basics.js` 的 `deployMap()` 只按布阵场缓存；删除 `_deployArea`、`BossAreaIndex`
  宿主成员（`IMatchHost` / MatchSession / preview / 各 parity 宿主）与预览副本的赋值；`matchplayerbasics` 基线按 0.4 重建
  （deployMap 第三项为 null）。
- **装备格 = 形态自带 `equipSlotNum`**：新增 `gd.equipSlots(id)`（`IMatchGameData` 默认实现 + MatchGameData 覆盖），
  `Attach` / `TakeReplaced` / `SlotFree` / 不变量 / `auto_chess_battle_give_all_equip` 都改用它；不再用 0.3.1 的
  「equipPerChess + Σ 装备 slot_cap」。
- **装备位策略只看房间规则**：`SlotPolicy` 直接按 `rules.morphPairing === 'plus'` 取 plus / 官方档（不再读 `m.Behaviour`）；
  plus 档的 `replacedIndex` 与 0.4 一样先跳过变形同构体再匹配 `replaceUid`（morph 不会被顶掉）。
- **退役 API**：删除 0.3.1 的「顶替点必须占格」检查（`replace: not a slotted item`）、玩家 / 效果级拆卸许可
  （`UnequipAllowed` / `PlayerUnequipAllowed`，0.4 只认房间 `unequip: 'allow'`，未装备的报错也不再带 detail）、
  以及 `MatchPlayerItems.DestroyItem`（0.4 已移除）；`matchplayeritems` 的 `destroyItem.*` 用例一并删除。
- 夹具迁移：`dump-matchplayerbasics`（gd.config）、`dump-matchplayeracquire2`（chessExcluded / pool.roll / sellPrice）、
  `dump-matchplayeritems`（`shared/itemRules.js` 的 equipmentCapacity、gd.equipSlots、plus 档改用 `rules.morphPairing`）；
  三份基线由 0.4 重建。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（matchplayerbasics 26、acquire2 21、items 54）。

### 第 725s 批：settle / board / views / offers 的 0.4 收口

- **结算不再累计逐单位统计**：0.4 `settle.js` 不再把 `r.unitStats` 合并进 `ps.stats.unitStats`（只给播报用）；
  删除 C# `MatchSettle.MergeUnits` 与两处调用，`matchsettle` 基线按 0.4 重建（`charDamage` 的 `unitStats` 变为 `{}`）。
- **DEPLOY_FIELDS 收窄**：`MatchBoard.DEPLOY_FIELDS` 对齐 0.4 的 `['normal','bossL','bossR']`（`normalL` / `normalR`
  退场）；夹具与 parity 删除 0.4 已无的 `handRow` / `tempRow` / `boardOf` 三项，`matchboard` 基线按 0.4 重建。
- **views 视图内联**：0.4 `publicView` 把玩家 / 场地视图内联（`publicPlayerView` / `publicFieldView` 已移除）；夹具改为调用
  `_fieldProgress` 与逐字复制 0.4 的玩家视图组合（`bondList` / `offBondCounts` / `commandBondOverrides` /
  `_pendingLpView` / `_avatarView`），与 C# 的 `PublicPlayerView` 输出逐位一致（`matchviews` 127 项 diff=0，基线不变）。
- **offers 的 bot 决策入口**：0.4 新增 `_offerBot` → `this.botFor(ps).decide?.(…)`；夹具补 `botFor: () => ({})`（无 decide 时
  回落 `_offerDefault`），`matchoffers` 14 项 diff=0。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（settle 9、board 91、views 127、offers 14）。

### 第 725t 批：phaseflow / bossstart 的 0.4 收口

- **试玩直发手牌退场**：`grantDirectToHand` 是 Forge 的试玩开关（`SP_PLAYTEST` / `directToHand`），0.4 上游没有；
  `matchphaseflow` 夹具与 parity 都删掉 `grant` 用例，基线按 0.4 重建（3 项）。
- **首领场共用 BOSS_RECT**：0.4 `bossRounds.startFinalAssault` 不再读 `shared/layout.js`，所有场地共用 `GEO.BOSS_RECT`：
  删除 `onBattleStart` 事件里的 `mid`、`bopts.area`、第二块场地的 `bossRect` 与 `colOffset` 特例（每名棋手只按左/右半边
  取 0 / 8）；夹具去掉 `layoutOf` 导入与 `layout` 字段，`matchbossstart` 基线按 0.4 重建（6 项）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（matchphaseflow 3、matchbossstart 6）。

### 第 725u 批：回合开始去开发强制 / 助战复核

- 0.4 `_startRoundAfterOffers` 只按模式的 `bossRound` / `hiddenRound` 决定首领回合，没有开发者强制的战斗类型：
  删除 `DevRoundKind` / `DevBossRound`（`IMatchRoundStartHost`、`IMatchPhaseFlowHost`、`MatchSession` 字段与属性、
  `MatchPlatformHost` / `MatchRoundStartHost` 实现）；`MatchPhaseFlow.PlanBossWaves` 直接用 `m.Round`（不再替换波次回合）。
- 0.4 回合开始不再跑 `prepareSupports` / `grantDirectToHand`（都是 Forge 功能）：删除两处调用与
  `MatchPhaseFlow.GrantDirectToHand`；`matchroundstart` 基线按 0.4 重建（9 项）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（matchroundstart 9、matchphaseflow 2）。

### 第 725v 批：battleOpts 退役 / 机变装备抽取

- 0.4 已无 `server/match/match/battleOpts.js`（workshop kit / installer 组合由 `sim/spec.js` 与插件承担）；该夹具只覆盖
  Forge 侧键纪律，port 的 `MatchBattleOpts` 仍服务原生 mod 运行时、但没有上游对照：删除 `dump-matchbattleopts.mjs`、
  其基线、`MatchBattleOptsParity.cs` 与 `Program` 注册（`MatchBattleOpts.cs` 保留给运行时）。
- `matchspdraft` 的 `rollItemId` 对齐 0.4：整数 `tier` 只取该阶（0 / 9 越界即空表 → null），否则 `1..maxTier`
  （`maxTier` 缺省 / 非整数 = 6），不再读 `minTier`；基线按 0.4 重建。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（matchspdraft 67）。

### 第 725w 批：testTrace 外部输入 / 平台助手退场 / 层数上限 / 开战选项

- **testTrace 多一条输入方法**：0.4 `TEST_INPUT_METHODS` 末尾是 `externalReply`（宿主专属异步输入，由 testTrace 记账）；
  `MatchTestTrace.TEST_INPUT_METHODS` 补上，`MatchPlatformFlow.ExternalReply(id, reply, failed)` 按 0.4 语义 `guard`
  （发行包无 externalAI，实际为无操作）。`matchtesttrace` 基线按 0.4 重建（12 项）。
- **平台纯助手退场**：0.4 `match/platform.js` 已无 `LOADOUT_PHASES` / `loadoutPhasesFor` / `mergeLoadoutEntries`，
  `match/phases.js` 也无 `directToHandIds`：删除 `Sim/Match/MatchPlatform.cs`（两个类）、`MatchPlatformParity.cs`、
  `dump-matchplatform.mjs` 与基线及 `Program` 注册。
- **层数上限固定 999**：0.4 `layerGainRoom(before, n)` 不再收 cap，`bondLayerCap(mode)` 已删；`Constants.LayerGainRoom`
  改为两参，`MatchBondsMeta.BondsWithGains(bonds, gains)` 去掉 cap 参数，全部调用点同步；`matchbondsmeta` 删除
  0.4 已无意义的 `gains.cap` 用例并按 0.4 重建（23 项）。`dump-matchtestcommands.mjs` 改用 `BOND_LAYER_CAP` 与两参
  `layerGainRoom`，基线按 0.4 重建（32 项 diff=0）。
- **newBattle 选项 = 0.4**：`MatchCombat.NewBattle` 不再走 `battleOptsFromMatch` 的 kits / bossHitLimit / morphPairing 装配，
  改为 `{ resourceNumbers: !preview, data, content, logger, ...opts, ...morphBattleOpt(rules) }`，预览再覆盖 logger / quiet；
  `matchcombatstart` 夹具去掉 `shared/layout.js`，基线按 0.4 重建（5 项）。
- **推击的 keepDir 退场**：0.4 明确废除 Wild Mane 专属的 `keepDir` 例外；`Displacement.Push` 删除该分支，野鬃 kit 改为
  `behind → effect` 的 0.4 写法；`displacement` 基线按 0.4 重建（22 项）。
- **bot 场地缓存键去掉普通半场**：0.4 `fieldModel` 的 key 为 `round|stageId|template|（boss ? side : ''）`；C# 同步，
  基线按 0.4 重建（6 项）。
- **items 属性清单私有化**：0.4 `itemStatMods` 不再导出；删除 C# `ContentItems.ItemStatMods` 与夹具 / parity 的 `stat` 字段，
  `items` 基线按 0.4 重建（5 项）。
- **bossplates 头像只认 bosses 表**：0.4 `bossIconOf` 去掉「同 id 的 enemy 记录」回退；C# 同步并删掉 parity 的 enemies 表
  参数，基线按 0.4 重建（1 项）。
- **审计工具**：`tools/audit-040.mjs` 现在会把 `tools/stub-*.mjs` 一并复制到 %TEMP%，并在夹具注明
  `--experimental-loader ./tools/<name>.mjs` 时带上该 loader（Windows 用 file:// URL）。

验证：Sim.Parity 编译 0 错误；全量 **PARITY OK**（matchtesttrace 12、matchbondsmeta 23、matchtestcommands 32、
matchcombatstart 5、displacement 22、matchbotfield 6、items 5、bossplates 1）。

### 第 725x 批：waves / 视图预览切 0.4（shared/layout.js 退场）

- **MatchWaves 去掉自绘地图路线体系**：0.4 `server/match/waves.js` 已无 `layout.js`，删除 `stageRoutesOf` / `stageBossRoutesOf` /
  `bossStandsStill` / `mirrorMovingLeaders` / `scaleRoute` / `uniteRoutePlan` / `reentryRouteOf` / `routeSideOf` /
  `routeGroup` / `routeIndexIn` / `routeSpawn`；`routeByMotion(routes, fly, side)` 用固定 `BOSS_MID_COL = 10`；
  `previewOf(spawns)` 不再收矩形；`bountySpawns` / `withBounties` 去掉 `mid`；`buildUniteWave` 去掉 `stageId` 与路线
  pick；`buildNormalWave` / `buildBossWave` 不再按地图覆盖模板，并删除 `stageBossIdsFor`（0.4 由 gd.bossWeights 选）。
- **运行时调用方**：`MatchBossStart` 去掉首领镜像巡逻与按场地缩放（所有场地共用 `GEO.BOSS_RECT`）；`MatchBot.Field`
  普通回合不再按地图重选路线 / 半场；`MatchBotPrepHost.StageRoutes => null`；`MatchRoundStart` / `MatchPhaseFlow` /
  `MatchUnite` / `StudioConsole` 改用新签名。
- **MatchViewEnemies.nextEnemiesFor** 按 0.4 重写：只拼接 `wave.spawns + bountySpawns`（首领场按 `g.side`），
  不再读开发追加、地图路线或上下半区分带；夹具删掉 `bossAreaOf/bossAreaRectOf/bossAreaMidOf/normalSideOf` 项。
- **对拍基线**：`matchwaves`（20 项，0.4 口径）、`matchviewsenemies`（22 项）、`matchunitestart`（4 项，删 `settled.early`）、
  `matchfinal`（10 项，去 dual 场地 / SharedBossPool 阶段）全部按 0.4 重建；删除 `matchuniteplan` 与
  `matchunitevariant` 的夹具 / parity / 基线及 Program 注册（0.4 已无 100 席变体与 relay）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

仍为 RUN-ERR（下一批）：`dump-matchcore`（benchSizesOf）、`dump-matchunite`、`dump-matchuniteopts`——都还依赖
`shared/layout.js` 或 0.4 已删的池阶段 API；对应运行时代码（Layout / bench / 100 席变体残留）待清理。

### 第 725y 批：整备区 / 限伤 / 联防选项切 0.4

- **整备区容量固定**：0.4 已无 `shared/layout.js` 的 `benchOf`，手牌 / 临时区是 `GEO.HAND_SIZE` / `TEMP_SIZE`；
  删除 `MatchCore.BenchSizesOf`、`MatchBootstrap.State.benchSize` 的计算与写回（保留 null 字段），`matchcore` 夹具
  只留 `offerLabel`，基线按 0.4 重建（2 项）。
- **限伤常量**：0.4 的 `bossHitLimit` 只是 `shared/constants.js BOSS_HIT_LIMIT`，Match 不再有该选项；删除
  `MatchBootstrap.BossHitLimitFrom` 与选项解析、`MatchSession.bossHitLimit`、`MatchClientCombatHost.BossHitLimit`、
  `MatchBattleOpts` 的复制；`matchbootstrap` 的 dump 仍按夹具输出 `bossHitLimit: null`（与 0.4 `undefined` 归一化一致）。
- **联防战场选项**：`MatchUnite.UniteBattleOpts` / `MatchUnitePhase.UniteOpts` 去掉 `stageId` / `layout` / `fieldId`
  参数与按双半场换边的分支，统一 `side='L'`、`colOffset = 两位帮手时第一位 8`、`rect = GEO.UNITE_RECT`、
  `fieldId='u'`、种子 `u:<round>`，不再写 `bossHitLimit`；`matchuniteopts`（5 项）与 `matchunite`（5 项：
  helperStats/helperOrder/planUnite/planUnite.solo/uniteSurvivors/uniteBattleOpts）基线按 0.4 重建，夹具删掉
  `unite100` / relay / combine / variant 各节。
- **首领场落位**：`bossFieldPlacement` 不再读 layout（0.4 固定 `boardTileOf` 常量），夹具与 parity 去掉 dual 夹具；
  `matchfinal` 同时删掉 0.4 已无的 `SharedBossPool` 阶段 API（setLives / takePhase），基线重建（10 项）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

仍待清理：运行时的 100 席变体 / relay 代码（`StartUniteVariant`、`CombineUniteResults`、`PlanUniteBySquad`、
`IMatchUniteVariantHost` 等）在 0.4 已无入口，当前无对拍覆盖；下一批连同 `Layout` 的剩余消费者一起删除。

### 第 725z 批：100 席变体 / 接力运行时代码退场

- 0.4 `server/match/unite100.mjs` 与 `unitePhase.js` 的阶段 1→2 规划 / 接力整体不存在，端口对应代码删除：
  - `MatchUnite`：`Unhandled` / `Phase1Outcome` / `RelayPair` / `Combined`、`CombineUniteResults`、`SquadsOf`、
    `PlanUniteBySquad`、`SquadHasLeaks`、`SquadStrength`、`CanRelay`、`RelayLeak`、`TakeUnhandled`、
    `PickRelaySquad`、`PlanRelayBySquad`、`RelayPlanFor`；`UnitePlan` 去掉 `squad` / `relayFrom`；`PlanUnite`
    去掉 `variant` 形参与分支（`MatchCombat.AfterCombat` 同步，接口去掉 `Variant`）；`UniteFieldFor` 只取第一块
    联防场地。
  - `MatchUnitePhase`：删除 `IMatchUniteRoundHost` / `IMatchUnitePhaseHost` / `IMatchUniteVariantHost`、
    `UniteFieldId` / `RelayHeld` / `AfterUniteRound` / `RelayAtomic` / `FinishRelayRound`、`SettledUniteResult`、
    `StartUniteVariant*` / `LaterUniteRoundEnd` / `FinishUniteVariantClient` / `EnterRelayBattlefield`；
    `FinishUniteClient` 直接用场地的 `result`（0.4 语义）。
  - `MatchUniteHost`：只实现 `IMatchUniteStartHost`，删除 `unitePlans` / `uniteRound` / token / handoff / phase1
    等状态与 `StartUnite(List)` 重载；`MatchClientCombatHost.StartUnite` 不再接受列表。
  - 对拍侧：`MatchUniteParity` 删除 squad / combine / relay / phase1 各节，`MatchUniteStartParity` 的宿主改为
    `IMatchUniteStartHost`，`MatchSessionParity` 删除 `unite:variantHost` 用例，`MatchSettleParity` 去掉
    `plan.squad`。
- 审计复核：`matchunite` 5、`matchuniteopts` 5、`matchunitestart` 4、`matchunittick` 5、`matchuniteleft` 15、
  `matchsession` 36 全部 diff=0。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。下一批：`sim/content` 的 COLS/ROWS 整批迁移与剩余
`Layout` 消费者清理。

### 第 725aa 批：19×21 网格 / 雷霞追猎者移动实体 / deploy 0.4

- **夹具去 0.3.1 画布 stride**：0.4 的 `ROWS/COLS = 19/21`（0.3.1 是画布 45×60），把仍按画布写键的夹具改成
  `tileR * 21 + tileC`：`dump-deploy`（mkUnit 占格）、`dump-lifecycle`、`dump-status`、`dump-queries`（全部 `* 60 +`）。
  `dump-body` 的 keySet 从 `45 * 60` 步长 37 改为 `19 * 21` 步长 7，基线按 0.4 重建（376 units）。四处 audit 全部 diff=0
  （deploy 16、lifecycle 9、status 49、queries 8）。
- **facing / protocol 的 19×21 语义**：0.4 `public/js/ui/facing.js rangeTiles` 默认 `GEO.ROWS/GEO.COLS`；
  `ProtocolC2S` 的棋盘 row/col 界限改 `Constants.ROWS/COLS`，`Target` 改 board 19×21 / hand `Geo.HAND_SIZE` / temp
  `Geo.TEMP_SIZE`（0.4 shared/protocol.js）。删除 `Geo.CANVAS_ROWS/CANVAS_COLS`，`UiFacingParity` 默认值同步。
  `dump-protocolc2s` 的 OUT 改成 audit 可识别的单参路径、GEO 元数据改 0.4；基线复跑 diff=0（1 项）。
- **雷霞追猎者 = 连续坐标移动实体**（0.4 blocking/deploy/summons/tiles/snapshot/lethania）：
  `Battle._lethaniaPursuers`；`SpawnToken` 支持 `opts.lethaniaPursuit` + `position`（跳过占用检查、写 `mem` 与旗标）；
  `Deploy` 支持 `mobilePosition`（x/y 连续坐标，不写 `_occ`、不受占格 / 倒地限制）；`CheckBlock` 跳过 `_occ` 里的追猎者，
  并按实际坐标扫 `allyUnits`（含飞行半径倍率）；`BlockerFor` 增加显式 `fly` 形参；`Relocate` 拒绝追猎者；
  `Snapshot.AnimOf` 补「己方 token 追猎者移动且未被阻挡 → MOVE」；`BondsLethania` 传 `position` 并置 `_lethaniaPursuers`。
- **deploy 其余 0.4 项**：删除 `noTile`（Unit / Deploy / SpawnToken / parity / deploy 夹具）；重部署费用改为
  `unit.base.cost * unit.s.costMul`；`spawns` 的共享半场边界固定 `c >= 11`（不再读 `layout.mirrorCol / 2`），
  删除自绘地图闭环巡逻线（`Route.loop` 与 AI 两处回环）。
- **元素实体类别**：`Unit.isEnemyEntity`（kind enemy 或 defId `enemy_` 前缀），`gaugeMax` 改用它（炎佑这类敌方记录友军
  仍按敌人元素上限）。
- 复核：核心 sim 夹具 damage / targeting / units 与 0.4 输出逐字节相同；`simdata` 仅剩 0.3.1 `stage.layout` 字段差异。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。下一批（725ab）：删除 `Layout` / `Layouts` 及全部消费者、
`SimData` 不再输出 `stage.layout`（simdata 基线重建）、清退 `dump-layout` 与 `CompareLayout`；随后进入 P3 规程内容。

### 第 725ab 批：Layout / Layouts 全面退场（渲染 / UI / 放置层 0.4 化）

0.4 已删除 `shared/layout.js`（一张图自己的尺寸 / 部署矩形 / boss 分区），端口把 `Layout` / `Layouts` 从所有消费者上摘掉，
只保留 `Geo` 与 `Rect`（`Sim/Layout.cs` 现仅这两类）。各模块按 0.4 固定 19×21 重写：

- **SimData**：`normalizeStage` 不再输出 `size`（0.4 只给 `_norm/id/name/rows/legend/devices/special/raw`），基线按 0.4 重建。
- **CameraLogic**：去掉布局 / 双半场 / boss 分区 / `BossAreaOfPair` / `DeployLayoutOf`；`PrepCamera` 普通场固定
  `GEO.NORMAL_RECT`、boss 回合只按配对 side 给 `bossPrep`；`PrepDeployCamera` 支持 `partial` 商店；`FieldTile/
  BoardTileOf` 固定 `BOSS_ROW_SHIFT=-7 / MAX_COL=20`；`DeployFieldOf` 只认 `normal/bossL/bossR`。
- **Drag**：删 `DragGeo.BoardGeo` / `handTileOf` / `tempTileOf` / `benchSlotOf`；`pieceTile` 用 `GEO` 单行整备区，
  `tileSlot` 只认 `HAND_ROW/HAND_SIZE/TEMP_ROW/TEMP_C0/TEMP_SIZE/FIELD`；`resolveDrop` 先判 temp 非法（`reason:'temp'`）；
  `isLegal` 用 `GEO` 且 board 为 `!== false`、temp 为 `=== true`；状态机阈值改 `FxMath.Hypot`。夹具与基线按 0.4 重建。
- **Placement**：无布局 / `tempAt` / `handSize/tempSize` / `reconMode`；`deployMap/deploySets/effectiveStage` 固定在
  `GEO.FIELD`；`placementContext` 增加 `chestTiles`（`prepMapChars` 的 `enemy_9038_achest`）、`equipPerChess`、
  `equipHand`（`config.version.rules.equipHand`）、`morphMode`；`canPlace` 的装备区（temp）只在 `equipHand` 开启时可用；
  `equipCheck` 补「信标不能给自选」；`equipReplaces` 改 0.4（`equipmentCapacity(chess.equipSlotNum, equipPerChess)`，
  plus 档变形不占格）；`dropFailureReason` 的 temp 分支按 `equipHand` 与 `col - TEMP_C0`。
- **VfxPrepField**：`PrepXf` 去掉 layout；普通整备 = `IDENTITY`；`bossPrepField(side)` 固定 `row-7`、R 侧 `20-col`、
  `toBoard` 只收 boss 行 0..5 与自己半场；`BOSS_DISP_MAX_ROW=6`；`leaderStand` 无布局。
- **VfxTiles / VfxBoardLayout**：`parseStage` / `classifyStage` / `buildBoard` 固定 `ROWS=19/COLS=21`；pen 固定
  `PEN_RECT{14..18,7..13}`（单区）；`AreaFor` 固定 `AREAS`（`all → normal`）；删 `stableTiles`、`wood` 桶与
  `woodUv/woodOn`；补 0.4 的 `w`（`duelGrass`）字形 / 地形 / 贴片描边与 `X` 的 `hatch` 面；`Style` 补 `w`、
  `tile_duel_grassland`、`crit/cost/costLoss/sp/miss` 伤害样式；`FxFonts` 字符集改 0.4 的 `+-−×!. COSTPMI`。
- **ViewPlan**：`viewKind` 用 `normRect(rect).r1 <= 6` 判 bossPrep；删 `prepFieldOf`；`boardArea/bandFor/fieldRows/
  restView/flightView` 用 0.4 常量（prep/pen 6..18，normal/unite 6..13，boss 0..6）；`switchableBox` 不在这一层。
- **Projection**：`presetCamera` 去掉布局与自定义矩形窗口，`rect` 缺省取 `preset.rect`，bossPrep R 侧 `20-col`，
  prep `r0=min(r0,7)`；`keep` 直接用 preset（删 `KeepBand`）；去掉 0.3.1 的 `opts.zoom`；新增 `shop:'partial'`
  （官方开 / 收两档参数取中点）。
- **MatchPlayerState**：删除 `DeployLayoutOf` 接口默认实现与 `DeployLayoutHook` 字段（0.4 无 `deployLayoutOf`）。

基线：`simdata / drag / uicamera / uiplacement / vfxprepfield / viewplan / vfxtiles / vfxboardlayout / projection /
style / fxfonts` 全部按 0.4 输出重建；`dump-render-drag`、`dump-ui-camera`、`dump-ui-placement`、`dump-vfx-prepfield`、
`dump-viewplan`、`dump-vfx-tiles`、`dump-vfx-boardlayout`、`dump-projection` 夹具改为 0.4 API。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。下一批（725ac）：进入 P3 规程内容（37 干员 / 26 盟约 /
5 格装备区、`content/support`、`attack/*`、`devices` 的 speedup / duelGrass 等）。

### 第 725ac 批（上）：玩家规则 / 小队 / 百卫残留退场 + 夹具 0.4 API 修复

0.4 已无 `server/match/player/rules.js` 与 `server/match/unite100.mjs`，端口的 100 席玩家规则随之删除：

- `MatchPlayerRules.cs` 只留 0.4 `player/diy.js poolOf`（自选库存 → 共享池）；删 `VariantOn` / `Pool` / `DrawPool` /
  `RollMain` / `Squad` / `SquadPeers` / `InSameSquad` 与 `_ownPool`。`MainPool()` 保留为测试钩子用的薄访问器
  （缺省即 `m.MainPool`）。
- 抽取改 0.4 的 `m.pool.roll`：`MatchBandCommandEffects`（战备随机装备）、`MatchPlayerEconomy`（7 阶 / 免费刷新 /
  羁绊刷新）、`MatchPlayerState`（自选库存抽卡）全部直接走 `MainPool().Roll(...)`。
- `MatchInvariants` 删「独立池（百卫）」分支与 `heldOf` 统计，只校验共享池。
- 删除 `MatchSquads.cs`、`MatchPlayerRulesParity.cs`、`tools/dump-matchplayerrules.mjs`、
  `reference/parity/matchplayerrules.dump.json` 与 Program 注册。
- 夹具 0.4 API 修复（输出与 0.4 逐字节相同，基线未动）：`dump-content` 把 `kitKeyOf(d, r)` 改为
  `officialKitKey(d, undefined, { kits: r })`；`dump-matchplayerplacement` 的 `_inField` 改为从 `server/match/board.js`
  导入的 `inField`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

仍待迁移的 0.3.1 夹具/模块（0.4 已无对应文件；`tools/` 里 `../reference/app/...` 指向 v0.4 缺失路径的清单）：
`player/rules.js`（dump-matchplayerdiy）、`player/conflict.js`、`content/bonds/dataDriven.js`、`shared/morph.js`、
`shared/equipSlots.js`、`shared/formProjection.js`、`shared/randomMode.js`、`shared/variants.js`、`shared/behaviour.js`，
以及整批 workshop / mods / UI 模块（`shared/workshop.js`、`shared/zip.js`、`public/js/mods/*`、`public/js/ui/*`）。
下一批（725ac 下）：从 P3 规程内容里挑出仍有 0.4 对应实现的高价值项（bonds/dataDriven、morph、equipSlots、
formProjection、randomMode）逐个迁移并重建基线。

补充（725ac 下批线索）：`shared/formProjection.js`、`shared/randomMode.js`、`shared/variants.js`、
`server/match/player/conflict.js`、`server/sim/content/bonds/dataDriven.js` 在 v0.4 均已整体删除（全仓无同名导出）。
端口里仍有运行时消费者，需要整批退场/改接：
- `FormProjection`：`MatchBootstrap`（`eliteForm` / `forms`）、`MatchGameData`（`forms` / `formView` / `eliteForm`）；
- `Variants`：`MatchGameData`（`variantPatch` / deployCap / eliteForm）、`WorkshopApplyCore`（variantPatches 报告）；
- `RandomMode`：`LobbyInfo`；
- `MatchPlayerConflict`：玩家冲突层；
- `dump-bonds` 的 `content/bonds/dataDriven.js`：0.4 已并入 `bonds/core.js` / `bonds/addon.js`。
夹具 `dump-formprojection` / `dump-randommode` / `dump-variants` / `dump-matchplayerconflict` / `dump-bonds`
当前对 v0.4 均 RUN-ERR（0.3.1 模块路径），下批连夹具/基线/Parity 注册一起处理。
`dump-matchbotcell` 改为按 `SP_UPSTREAM_040` 读取 bot.js 源码（audit-040 已给子进程注入该环境变量）；
`dump-matchplayerdiy` 去掉 PlayerRules（0.4 poolOf 在 PlayerDiy 上）并补 `gd.bondsExclude`；两者 0.4 diff=0。

### 第 725ac 批（中）：RandomMode 退场 + lobbyinfo 0.4 化

- 0.4 已删除 `shared/randomMode.js`：`LobbyInfo.DifficultyInfo` 去掉 `random` / `variant` 形参与随机分支，
  `rounds = 记录.lastRound ?? (solo&FUNNY ? 9 : 14)`，`hidden = difficulty !== "FUNNY"`（不再看 random）。
- `LobbyInfoParity` 调用改两形参；`dump-lobbyinfo` 改为按 `SP_UPSTREAM_040` 读 lobby.js 源码、去掉
  `RANDOM_MODE` 注入、只传 `(roomMode, difficulty)`；`lobbyinfo` 基线按 0.4 重建。
- 删除 `RandomMode.cs`、`ModeDataParity.CompareRandomMode` 与 Program 注册、`tools/dump-randommode.mjs`、
  `reference/parity/randommode.dump.json`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选（0.4 已删、端口仍有消费）：`public/js/ui/conflictModel.js`（`ConflictModel`，`Lobby.room.conflict`）、
`server/match/player/conflict.js`（`MatchPlayerConflict`）、`shared/formProjection.js`（`FormProjection`，
`MatchBootstrap`/`MatchGameData`）、`shared/variants.js`（`Variants`，`MatchGameData`/`WorkshopApplyCore`）、
`server/sim/content/bonds/dataDriven.js`（并入 `bonds/core.js` / `bonds/addon.js`）。这些都属于 0.3.1 workshop /
形态 / 冲突体系，需整批退场或改接。

### 第 725ac 批（下）：conflict / formProjection / variants / dataDriven 退场

0.4 已整体删除这批 0.3.1 模块（全仓无同名文件/导出），端口里仍有运行时消费者的部分整批退场：

- **ui/conflictModel.js**：删 `ConflictModel.cs`；`OwnershipModel.IsNotOwnedList` 改用自己的 `ID_RE/UNSAFE_IDS` 判据（与 0.4 ownershipModel.js 的本地 `isId` 同源）。`UiLoadoutWrites` 删 `SetConflictPick` / `CONFLICT_PREF`；`ProtocolC2S` 删 `room.conflict`；`Lobby` 删 `room.conflict` 分支、`SetConflict`、会话/座位的 `Conflict` 字段与 `SeatOptions.conflict`；`HEAVY_TYPES` 改成 0.4 `server/net.js` 的原表（含 room.skins/card/rerollSetup/proposeVersion/state.resync）。`dump-protocolc2s` 删 `room.conflict` 样本。
- **server/match/player/conflict.js**：删 `MatchPlayerConflict.cs`（`ConflictGameDataView` / `SetConflict`）、`MatchPlayerState.conflict` 与 `_conflictRecords`、`MatchPlayerDiy.RebuildPlayerViewHook` 及冲突叠加层（`RebuildPlayerView` 只叠自选视图，同 0.4 `setDiy` 直接换 `gd`）。`MatchSessionParity` 的 `conflict` 快照固定 `null`（0.4 玩家对象无该键，夹具按 null 记）。
- **shared/formProjection.js**：删 `FormProjection.cs`；`MatchBootstrap` 去 `eliteForm/forms`，`MatchGameData` 去 `forms/formView/eliteForm`，`Chess()` 直接读原表。
- **shared/variants.js**：删 `Variants.cs`；`MatchGameData` 去 `variantPatch/_deployCap`（`DeployCap` 只读 `config.economy.deployCap`），`MatchBootstrap`/`MatchSession` 去 variants 合并与字段；`MatchEffectCtx.setDeployCapAtLeast` 的封顶按 0.4 `effectsMeta.js` 固定 12。`WorkshopApplyCore` 删 `ApplyVariantDataPatches` 与报告 `variantPatches`；`WorkshopNormalize` 不再解析 pack.json.variants（含 VARIANTS_NEED_COMBAT / combat 检查）；`WorkshopSummary` 去口径数值摘要。
- **server/sim/content/bonds/dataDriven.js**：0.4 全仓无 `genericBuffs/genericMods` 导出（并非并入 core/addon），删 `BondsDataDriven.cs` 与 `Battle.Init` 的安装；`dump-bonds` 删通用盟约两段用例。

夹具/基线：删 `dump-ui-conflict` / `dump-matchplayerconflict` / `dump-formprojection` / `dump-variants` / `smoke-conflict` / `smoke-variants` 及对应基线 `uiconflict` / `matchplayerconflict` / `formprojection` / `variants`，并从 `parity.ps1` / Program 注册移除；`dump-loadoutwrites` 去掉 conflict 两段（基线本机 0.3.1 语义重生成）；`dump-workshopapply` / `dump-workshopindexes` / `dump-workshopnormalize` 去掉 variants 用例并重生成基线；`dump-bonds` 删 2 项后与 0.4 diff=0（21 项），基线按 0.4 覆盖；Unity 编辑器冒烟同步删掉这三段的纯函数检查。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选：`shared/morph.js`、`shared/equipSlots.js`、`shared/behaviour.js` 等 0.4 已删模块；以及整批 workshop / mods / UI 模块的 0.4 退场。

### 第 725ad 批：shared/equipSlots.js · shared/morph.js · shared/behaviour.js 退场

0.4 全仓已无这三个文件（装备容量并入 `shared/itemRules.js`，形态授予与槽位语义并入 `shared/plugins/rules.js`，行为开关改成插件清单的 `rules`）：

- **equipSlots**：删 `EquipSlots.cs`。`ItemRules` 增 0.4 `EquipmentCapacity(rec, fallback = 2)`（`equipSlotNum` 整数且 > 0 才用，否则 fallback，再落 2）；`MatchGameData.EquipSlots` / `MatchPool.EquipSlots` 改走它；`IMatchGameData.EquipCapacity` 与三处实现（gamedata / pool / 自选视图）删除——0.4 的 `gd` 只有 `equipSlots(id)`。
- **morph**：删 `Morph.cs`。`MatchBondsMeta.PieceBonds` 改为 0.4 `pieceBonds`：自己的 `bonds` ∪ `Rules.GrantedBondsByMorph(items, gd.Item, ruleOption(rules,'morphPairing'), gd.Bond)`；`UiBonds` / `OperatorTraits` / `ContentSupport.UnitBonds` 同样改用 `Rules.GrantedBondsByMorph`，`UnitBonds` 的 plus 只认 `u.player.morphPairing`（0.4 support/index.js），缓存键改 `(plus?'plus|':'') + items.join('|')`。`MorphSlots` 自带 `IsMorphCarrier` 与 `official/plus` 归一化（保留接受旧声明数组的调用点），不再依赖 `Morph`；`Placement` 改 `MorphSlots.IsMorphCarrier`。0.4 已无 `trait.grantsBonds`：`ChessAuthoring` 删除授予校验，`WorkshopApplyCore.TraitGrantWarnings` 与报告 `traitGrants` 退场，`WorkshopSummary` 去对应摘要。
- **behaviour**：删 `Behaviour.cs`。`MatchBootstrap` 不再合并各包 `behaviour`，`MatchGameDataOptions.behaviour` / `MatchGameData.morphPairing` / `MatchSession.morphPairing` / `IMatchClientCombatHost.MorphPairing` / `IMatchPlatformHost.Behaviour` / `IMatchGameData.MorphPairing` 全部删除；`MatchPlayerEconomy` 的 shopBias 只看 `Rules.RuleOption(m.Rules,'shopBias')`，`MatchInvariants` 的形态档只看 `m.Rules`。`WorkshopNormalize` 不再解析 pack.json.behaviour（含 `BEHAVIOUR_NEEDS_COMBAT`、`behaviourSwitches`、无内容清单里的 behaviour 项），`WorkshopDecls` 的 diyPoolOverlap 只认 `stripDiyOverlaps` 声明。

夹具/基线：删 `dump-behaviour` / `BehaviourParity` / `behaviour.dump.json` 与 Program / parity.ps1 注册；`dump-shared-placement` 改 0.4 `itemRules.equipmentCapacity` 用例（去掉 slot_cap / DEFAULT_EQUIP_PER_CHESS），基线按 0.4 覆盖；`dump-chessauthoring` 删 `morph.traitGrantIssues` 段与 grants* 校验用例（0.4 无 shared/chessAuthoring.js，基线仍按 0.3.1 本机重生成）；`dump-workshopapply` / `dump-workshopindexes` / `dump-workshopnormalize` / `dump-workshopdecls` 去掉 behaviour / traitGrants 用例并重生成；Unity 编辑器冒烟同步删掉 equipSlots / behaviour 段，装备容量改测 `ItemRules.EquipmentCapacity`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选：`shared/workshop.js` 及 `public/js/mods/*`、`public/js/ui/*` 整批 0.3.1 工坊 / 界面模块的退场与 0.4 插件体系改接。

### 第 725ae 批：助战（support）体系退场 + gamedata / pool 的 0.4 规则增量

0.4 已删除 `server/match/player/support.js` 与 `data/support.json`，Match / PlayerState / Lobby 不再有助战供给、助战槽与助战价；`gamedata.js` 同时删掉 `tier7Share`、`seatCap`、`isRecon`、7 阶价格/池表，`pool.js` 删掉在抽签前的包策略（`claim/drawn/removed`）、`removedBonds`、`hasTier`、`bondBiasPreference` 与 `roll.weight`：

- **助战退场**：删 `Support.cs`、`MatchPlayerSupport.cs`（含 `.meta`）。`MatchGameData` 去 support 配置与 `SupportEnabled/SupportSlots/SupportCapacity/SupportPicker/IsSupportChess/SupportTierOf/SupportPrice/CheckSupport`；`MatchPool` 去 support 选项/列表/`IsSupport`；`MatchPlayerEconomy` / `MatchBandCommandEffects` 的棋子槽不再带助战价；`MatchInvariants` 去助战例外；`MatchPlayerState` 去 `support/supportGranted`；`MatchBootstrap` / `MatchSession` 去 `supportSupply`；`ProtocolC2S` 去 `room.support`；`Lobby` / `Peer` 去座位与 `SeatOptions.support`；`WorkshopSupport` 的档位校验改为本地 `IsSupportTier`（整数 1–6）。
- **gamedata**：删 `MatchGameDataOptions` 与构造器 opts（0.4 `new GameData(data, modeId)`）；`DEFAULTS` 的 `chessPrice` / `poolCopies` 只到 6 阶、去 `tier7Share`；删 `Tier7Share` / `SeatCap` 与 `MatchPool` 的同名默认成员；`bossPoolShareOf` 去掉 `seatCap` 地板（`wide` 用例退场）；`MatchPlayerEconomy` 去 7 阶摇取，`MatchPlayerPreview` 去 `tier7Share` 读面；`MatchBootstrap` 去 `seatCap` 选项与未使用的 `gdOptions`。
- **pool / 禁用盟约**：`DrawDisabledBonds(gd, rng)` 只保留官方抽签（包策略与 `removed` 结果退场）；删 `BondPolicyCtx`、`DisabledBonds.removed`、`SharedPool.HasTier`、`MatchPool.BondBiasPreference`、`RollOpts.weight`；`MatchBondsMeta.PieceBonds(gd, piece, rules)` 去掉 removed 参数，`ps.removedBonds` / `MatchSession.removedBonds(Set)` / `IMatchSetupVoteHost.RemovedBonds(Set)` / `IMatchVotePlayer.RemovedBonds` / `IMatchPublicViewHost.RemovedBonds` 一并退场。
- 夹具/基线：`dump-gamedata` 删助战段与 `tier7Share/seatCap/isRecon`、`wide` 段（175 项按 0.4 覆盖）；`dump-matchpool` 删 `support/isSupport/hasTier/bondBias*/policy*/roll.weight`（43 项按 0.4 覆盖）；`dump-matchbootstrap` 删 support 场景（3 项按 0.4 覆盖）；`dump-matchbondsmeta` 删 `piece.removed/removed.*`（20 项按 0.4 覆盖，diff=0）；`dump-matchsetupvote` 去 `removedBonds(Set)` 与玩家 `removed`（11 项按 0.4 覆盖）；`MatchGameDataParity` / `MatchPoolParity` / `MatchBootstrapParity` / `MatchBondsMetaParity` / `MatchSetupVoteParity` / `MatchSessionParity` 同步；Unity 编辑器冒烟删助战 / supportModel 检查。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选：`dump-i18n` 的 ERR_TEXT 去 Forge 账号码、`dump-packs` 的 `APP_VERSION` 0.19.1→0.4.0；以及 workshop / mods / UI 的 0.4 插件体系改接（P0 归档 Forge 模块）。

### 第 725af 批：ERR_TEXT / APP_VERSION / 插件面板版本对齐 0.4

- **ERR_TEXT**：0.4 `shared/constants.js` 删掉 12 个 Forge 服务器错误码（账号 / 模组 / 队列 / 人数上限 / 聊天），并新增 5 个（`SERVER_FULL` / `ROOM_CODE_TAKEN` / `VERSION_UNKNOWN` / `VERSION_UNSUPPORTED` / `VERSION_VOTE`）。端口 `ErrText.ALL` 补上 5 条 0.4 原文；Forge 12 条保留（运行时仍用），对拍时按 `I18N_FORK_ERR` 从 `dump-i18n` 公共表与 `I18nParity` 中排除，基线按 0.4 覆盖。
- **APP_VERSION**：`Constants.APP_VERSION` 0.19.1 → 0.4.0（0.4 `buildPackIndex` 的默认 `app`）；`packs` 基线按 0.4 覆盖。
- **插件面板版本**：`dump-pluginpanel` / `PluginPanelParity` 的服务器版本字面量 0.19.1 → 0.4.0（输出里的「本服务器是 …」跟着 0.4），基线按 0.4 覆盖。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选：`dump-forgeunit` 等 Forge 专属版本串（保留 fork 发布号）；以及 workshop / mods / UI 的 0.4 插件体系改接（P0 归档 Forge 模块）。

### 第 725ag 批：scheduler / bot 买分 / 富文本 / 皮肤 / 商店 / 设置（0.4 增量）

按 0.4 源码逐项对齐「UI 纯函数 + 备战小规则」这一层，夹具全部改指 0.4 并覆盖基线：

- **调度**：0.4 `match/scheduler.js` 已无 `PUBLIC_FULL_EVERY`（公开视图改由变化推送驱动），删 `MatchCommon` 的同名常量与 `dump-matchscheduler` / `MatchSchedulerParity` 的用例。
- **bot 买分**：0.4 `match/bot.js` 的 `IMatchBotCardHost.IsSolo` 只有单人才为真；新增 `BountyHp(gd, card)`，多人池分改成 `-bountyHp/1000`（原先按 `bountyHp` 绝对值）。`MatchBotPrepHost` 显式写 `IsSolo => isSolo`；`dump-matchbotcard` 的 SRC 改读 `SP_UPSTREAM_040` 并覆盖基线。
- **bot 装备夹具**：`dump-matchbotitems` 的 PROBE 改 `APP = SP_UPSTREAM_040 || reference/app`（避免拿 0.3.1 的 bot.js 跑 0.4 数据）；只对 0.4 尚未导出的符号做追加（0.4 已导出 `freeHandSlot/equipItems/resolveTemp`，直接再 export 会 `Duplicate export`）。
- **富文本**：0.4 删 `mergeItemDescs / itemDescText / formatBondDesc`（同名装备描述合并不再存在），`RichText.cs` 与 `dump-ui-richtext` / `RichTextParity` 一并退场；`BondValues` 改 0.4：无 `perStep`、chance 用 `/prob/i`、上限读 `p.max > 0`（不再读 `bb.cap`）、`format = p.format || "0"`，`uirichtext` 基线按 0.4 覆盖。
- **皮肤**：`Skins.AvailableSkins` 改 0.4 `ui/skins.js`：`playable = hasModel || skinHasPictures`、`pictureOnly = playable && !hasModel`、`ownArt = portrait || portraitE2 || illust`、`avatar = avatar || avatarE2 || illust || ownAvatar`、`fallbackArt = !ownArt && !avatar && !avatarE2`；`uiskins` 基线覆盖（0.4 playable 含图片版，count 3→5）。
- **商店**：`Shop.HandFull(priv, kind = "chess", config = null)` 改 0.4（`length >= GEO.HAND_SIZE/TEMP_SIZE` 且全非空）；`ShopBlockReason(..., config = null)` 增 `commandDraft` 与 `equipHand` 文案、`装备区已满`；新增 `Shop.Get(object, string)` 重载（配置可为 object）；`uishop` 基线覆盖。
- **设置**：`UiSettings` 全面切 0.4 —— `VOICE_PICKS`（四语 + native）、默认 `voiceLang = "cn"`、`DEFAULT_SETTINGS` 增 `fullscreenWakeLock / bondTimers / uiTheme / themeMotion`、删 `frameRate / workshopSkins / workshopSources`、`prepDeployFold` 支持 `"partial"`、`otherSkins !== false`、内置主题 `terminal`；删 `FRAME_RATES / FRAME_RATE_OPTIONS / AvailableVoiceLangs`；新增 `SanitizeVoiceOverrides`（前 512 条、`^char_[0-9]+_[a-z0-9]+$`、值长 ≤ 80）与 `VoiceLangFor(charId, globalLang, overrides, {native,audio})`（按 manifest 树回落）；`SetVoiceLangByChar` 改写 `voiceOverrides`。`UiSettingsParity` / `SettingsWriteParity` / `SettingsUiParity` 同步；`PanelReads.ReadVoice` 改读 `voiceOverrides` + `VOICE_PICKS`。
- **工坊配音**：工坊包默认配音仍是 `jp`（`WORKSHOP_DEFAULT_VOICE_LANG`），不随 0.4 客户端默认值 `cn` 变化；`workshopnormalize.cases[31]` 随之修正。
- **夹具/基线**：`dump-ui-settings` 重写（import 0.4 `voicePrefs.js`，新 FOR_CASES，去 available/frameRates）；`dump-settingswrite` 改 `voiceOverrides` / `sanitizeVoiceOverrides`；`dump-settings-ui` 的 APP 路径改 `SP_UPSTREAM_040` 并去 frameRates；`dump-panelreads` 改 voiceOverrides / VOICE_PICKS / 新正则后重生成。覆盖 `settingswrite / settingsui / uisettings / panelreads / skinpicker / workshopnormalize / matchbotcard / uirichtext / uiskins / uishop` 基线。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批候选：`dump-ui-detailpanel` 的 0.4 stub（`OperatorImage` / `TokenAvatar` / `useMemo` 等新导入）、`dump-uinames`（0.4 无 `public/js/ui/ownerName.js`，需找替代模块或按 Forge 归档）；以及 P0 归档后的 `Program.cs` / `Lobby.cs` 收尾与 P1 版本宿主。

### 第 725ah 批：detailpanel 0.4 stub + 账号/名片/界面名归档

- **detailpanel**：0.4 `ui/detailPanel.js` 新增从 `./gameComponents.js` 导入 `OperatorImage` / `TokenAvatar`（`useMemo` 已有）；在 `tools/stub-ui-detailpanel.mjs` 补上这两个导出名后，`dump-ui-detailpanel` 对 0.4 跑通，`uidetailpanel` 1 项 **diff=0**（无需改 C#）。
- **账号 / 名片 / 界面名归档**：0.4 已删除 `public/js/ui/accounts.js`、`ui/ownerName.js`（并入 `playerName.js`，只剩 `sanitizeName` / `isValidName`）、`ui/namecards.js`、`ui/matchmaking.js` 与 `shared/namecards.js`，账号/名片体系随 Forge 账号功能下线。把这些 0.3.1/Forge 专属模块整体移到 `forge-legacy/accounts/`（不参与任何 `.csproj`）：
  - `Sim/Accounts.cs`（`ui/accounts.js` 的 `viewOf`/`storeRows`）、`Sim/Namecards.cs`（34 个名片主题与 `namecardUrl`/`namecardOf`）、`Sim/UiNames.cs`（`isOwnerName` 垫片、`decorateOwnerName`、`MatchmakingVisible`）；
  - parity：`AccountsParity.cs`、`UiNamesParity.cs`、`ModeDataParity.cs`（只剩 `CompareNamecards`）；
  - 夹具与替身：`dump-accounts`、`dump-namecards`、`dump-uinames`、`uinames-loader`、`stub-uinames`；基线 `accounts` / `namecards` / `uinames`。
  - `Program.cs` 去掉三处注册，`tools/parity.ps1` 去掉四个条目（含早已删除的 `dump-randommode`）；`forge-legacy/README.md` 增「accounts/」一节记录旧 JS 与将来插件接口面。
- 确认无其它运行时消费者（`Accounts` / `Namecards` / `UiNames` 仅被各自 parity 引用）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

下一批：后台已启动 484 个 dump 夹具的 0.4 批量审计，按 RUN-ERR / diff>0 清单继续收口；并行核对 P1 多版本服务器（`server/versions.js` / `data.js` / `<version>` match host）与 0.4 的接线差异。

### 第 725ai 批：座位上限退场（0.4 固定 4 座）

0.4 全仓已无 `seatCap / MIN_SEATS / clampSeats / maxSeats`（只剩插件 surface 名 `room.capacity`）；座位回到官方固定 4（solo 1）：

- **Sim**：`LobbyCodes` 删 `MIN_SEATS / ClampSeats / SeatCapRange / SeatCapPayload / LAYER_TEXT / ROOM_MOD_PICKER_MODES / HasRoomModPicker`；`RoomSeats.NormalizeSeats` 固定 `solo ? 1 : MAX_SEATS`（不再读 `room.seatCap`），删 `MIN_SEATS / MAX_RENDERED_SEATS / SeatCapRoomRange / IsAlignBlocked / HostStartAlignBlocked`；`LobbyInfo` 删 `RecruitingRooms / EmptySeats`（0.4 无 recruitingRooms）；`ProtocolC2S` 删 `room.setSeatCap` 与 `MIN_SEATS / SEAT_CAP`。
- **Server**：`Room` 删 `SeatCap / DefaultSeatCap`（保留 `MaxSeatCap = 4` 与 `Seats[4]`）；`Lobby` 删 `welcome.maxSeats`、`room.state.seatCap`、房间列表 `maxSeats`、`SetSeatCap` 分发/处理与 `CreateRoomCore` 的 `seatCap` 参数；队列上限直接用 `Room.MaxSeatCap`。
- **夹具/基线**：三个夹具改为 `APP = process.env.SP_UPSTREAM_040 || resolve(ROOT,'reference/app')` 读源码（此前用运行时 `ROOT` 路径，audit 不会改写，实际读的是 0.3.1 源码，属假通过）：`dump-lobbycodes` 只留 `normalizeCode/codeArg/parseRoomParam`，`dump-roomseats` 只留 `normalizeSeats/aiLastOption`，`dump-lobbyextras` 只留 `recentRooms/rememberRoom/HISTORY_PAGE`（0.4 无 `records.js` 的 `lastLocalRecord`）。`LobbyCodesParity / RoomSeatsParity / LobbyExtrasParity` 同步，三份基线按 0.4 覆盖。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（lobbycodes / roomseats / lobbyextras 各 1 项）。

### 第 725aj 批：0.4 已删共享 / UI 模块的对拍退场

上游 0.4.0 已整体删除 `shared/recordDiff.js`、`shared/enabled.js`、`shared/statReference.js`、
`shared/packForms.js`、`public/js/ui/cloudPrefs.js`、`public/js/ui/portraitChain.js`、
`public/js/screens/lobbyLinks.js`；这批删除它们的 0.4 对拍，不动仍在用的运行时逻辑：

- **归档到 `forge-legacy/legacy-ui/`**：`RecordDiffParity / SharedStatRefParity / EnabledParity / CloudPrefsParity / PackFormsParity / PortraitChainParity / LobbyLinksParity`、`dump-shared-recorddiff / dump-shared-statref / dump-shared-enabled / dump-cloudprefs / dump-packforms / dump-portraitchain / dump-lobbylinks`、7 份基线；`Program.cs` 与 `parity.ps1` 去掉注册。
- **保留在 `src/` 的运行时依赖**：`Enabled`（`WorkshopNormalize` 的包启用声明）、`CloudPrefs`（`ModSurface`）、`PackForms`（`WorkshopParsers` / `ModSurface` 的形态通道）、`PortraitChain`（`SeatArt` / `ModSurface` 的立绘链）、`RecordDiff`（`Stringify` / `Undefined` 是通用工具）。
- **StatReference 归档**：`StatReference.cs` 除对拍外无消费者，代码本体一并移走。
- **LobbyLinks 收窄**：只保留 `QueryGet`（`LobbyCodes.ParseRoomParam` 用它读 `?room=`），删 `ParsePlaytestParam / DEFAULT_DIFFICULTY`（0.4 无 `?playtest` 深链）。
- `forge-legacy/README.md` 增「legacy-ui/」一节说明各模块去向。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725ak 批：bands-meta / garrisons-meta 的 0.4 钩子与导出

- **bands-meta**：0.4 把「进入休整期时 / 休整期开始时」的策略键从 `onRoundStart` 移到 `onPrepStart`——`preparation_start_gain_chess_from_round`、`preparation_start_gain_chess_every_n_round`、`prep_start_gain_chess_from_pool_in_round`、`preparation_start_add_special_goods_every_n_round`、`round_start_gain_char_chess_in_shop_every_n_round`。C# `ContentBandsMeta` 本来就在 `onPrepStart`，只是夹具还在调 `onRoundStart`；改夹具后 `bands-meta` 15 项 **diff=0**（基线不变）。`gain_bond_char_per_round` / `round_start_bond_check_gain_layer` / `round_start_activate_char_chess_effect_in_board` 仍在 `onRoundStart`。
- **garrisons-meta**：0.4 不再导出 `ids / num / bondOrder`（`num` 仍被 bands / bonds 内部复用）。夹具与 `GarrisonsMetaParity` 的 `gm.util` 去掉这三格；C# 的 `Ids` 改为私有（模块内部多处使用）、`BondOrder` 保留给 `TopActiveBondMeta`、`Num` 保留给 bands/bonds。基线按 0.4 覆盖（13 项）。

验证：Sim.Parity 编译 0 错误；全量 **PARITY OK**。

### 第 725al 批：fx kinds / simfx 的 0.4 表与分支

- **FX_KINDS**：0.4 删 `fever / dosWater / official`，新增 `heatwave`（wave 0xff6a2a r1.5）、`domain`（domain 0x8a5cd0）、`fear`（mark 0x9b7bff）；`FxKinds` 表同步。
- **simfx**：`official` 已不是 kind（0.4 无该表项），C# 删掉 no-op 的 `case "official"`，让其走未知 kind 的通用火花；`dp` 不再画 `+n` 数字（#657：只有结算的资源收据画数字，这个旧效果只保留粒子）；新增 `case "domain"` → `FxZones.DomainField(key, tiles, col, max(0.3, dur||0.75))`（同 key 原地更新、≤120 格、非整数坐标保留）。
- **静默 phase**：0.4 固定 `SILENT_PHASES = {bombed, warning}`，删除 `installSilentPhases`；C# 删 `PACK_SILENT_PHASES / InstallSilentPhases`，`SilentPhase` 只查固定表；夹具与 `FxKindsParity` 去掉 `fxkinds.silent` 段。
- 基线：`fxkinds`、`fxsim` 按 0.4 覆盖。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725am 批：装备替换的容量（equipReplace）

0.4 `replaceRequest` 用 `equipmentCapacity(ctx?.getChess?.(target.id) || shown, ctx?.equipPerChess)` 算替换对话框的容量：`equipSlotNum` 为正整数时用它，否则 `equipPerChess`，再落 2（不再是固定 2）。

- `EquipReplace.ReplaceRequest`：plus 分支 `policy.slotCap(capacity)`、普通分支 `equipped.Count < capacity`；输出新增 `capacity`。
- `equipreplace` 基线按 0.4 覆盖。

验证：Sim.Parity 编译 0 错误；全量 **PARITY OK**。

### 第 725an 批：维多利亚锤子的每回合上限退场（bondscore-meta）

- 0.4 `payHammers` 不再有 `rewardPerRound` 与每回合计数器（`bond:victoria:hammers:round` / `:round.n`），只保留总计数器 `bond:victoria:hammers`；C# `ContentBondsCoreMeta.PayHammers` 同步删除 perRound 分支与两处计数增减。
- 0.4 `registerMeta` 先注册 victoriaShip、再注册 kjeragShip（同一个 `bond()` 键被后者覆盖）。夹具的 fake registry 对任何 id 返回同一份 before；Parity 也用同一份 before 预置 `victoriaShip` / `kjeragShip`，并以 `kjeragShip` 的 handler 与 `bondId` 对拍。
- `bondscore-meta` 基线按 0.4 覆盖（4 项）。

验证：Sim.Parity 编译 0 错误；全量 **PARITY OK**。

### 第 725ao 批：UI 纯函数的 0.4 收口（资产 / 朝向 / 持有 / 调配 / 面板 / 自选）

按批量审计的 diff 逐项对齐：

- **assetUrls**：`tokenAvatarUrl` 补 0.4 的兜底——无 token 图 / owner 图时，`char_` 前缀取该干员头像、`enemy_` 前缀取敌人图标；入口补空值保护。
- **facing**：`retreatSlot` 固定按 `GEO.HAND_SIZE` 扫空位（0.4 不再读 `ctx.handSize`）。
- **ownership v2**：`OWNERSHIP_VERSION=2`；新增 `ParseStoredOwnershipChars / ToStoredOwnershipV1 / NotOwnedView / RebaseChars`，`ToStoredOwnership` 改为 `{v:2, notOwnedChars, notOwned?}`；`ParseOwnershipImport` 认 v2 的 `notOwnedChars`。
- **loadout v2（模型 + 写入口）**：`LOADOUT_VERSION=2`；新增 `ParseStoredByChar / ToStoredV1 / CharKeyMap / EntriesToChar / EntriesView / RebaseByChar`，`ToStored` 改为 `{v:2, byChar, ops, entries?}`；`ExportPayload` 输出 `byChar`、`ParseImport` 认 v2。`UiLoadoutWrites` 按 state 是否有 `byChar` / `notOwnedChars` 选 v2 或 v1 形状（v1 存档等待迁移时仍写 `{v:1, entries}` / `{v:1, notOwned}`）。
- **0.4 已删的导出**：`mergeSkins`、`profName` 从夹具与 parity 退场；C# `MergeSkins` 删除，`ProfName` 保留（`OwnershipScreen` 仍在用）。
- **panel**：盟约弹窗去掉 `center` 落点（0.4 只有 left/beside/besideR/right），默认顺序 `['left','right']`；`PanelSlots` 增 `reg` 参数与规程商店的 `PANEL_RIGHT_BOTTOM_SHOP_REG(_SHORT)` 常量。
- **diymodel**：`DIY_LIMITS.slots` 8 → 12（0.4 `shared/protocol.js`）。
- 基线按 0.4 覆盖：`uiasseturls / uifacing / ownership / loadoutwrites / uiloadoutmodel / uipanel / uidiymodel`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725ap 批：预览 pen 的 0.4 对齐（enemies / vfx-pen）

- **uienemies**：0.4 `penZoneTiles(gate)` 不再接受 stage/opts——固定 `PEN` 矩形（行 14–18 × 列 7–13，行 16 空），下闸门行 14–15、上闸门 17–18，去掉各自锚点 (15,7)/(18,7)，每区 13 格。C# `UiEnemies.PenZoneTiles` 删除 stage/side 分支，只按固定常量生成；Parity 夹具同步改为不带 opts 调用（与 JS 忽略第二参数一致）。
- **vfx-pen**：0.4 `penZones` 的无 stage 分支把锚点内联为 `(r0+1,c0)` / `(r1,c0)`、跳过 `r0+2` 行，锚点为空时才补这两个；C# `VfxPen.PenZones` 按此重写，删除 0.3.1 的 `PEN_SHAPE`（rows/emptyRow/anchor 行的按比例回推）与第二段空行过滤。
- 基线：`uienemies`、`vfxpen` 按 0.4 覆盖（vfxpen 的差异在第 4 个 figure 的落格，来自 `SMALL` 自定义矩形的空行/锚点语义）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725aq 批：vfx 渲染纯逻辑的 0.4 收口（fx 归属 / 主题 / 板图集 / 火墙 / 清单）

- **fxOwner 退场**：0.4 的 `playOn(key, v, o)` 不再有 `fxOwner`（技能/天赋/漏斗/接线都只按 `v` 解析妆扮变体）。C# `WiringPlayOpts` / `SkillFxPlayOpts` / `TalentFxPlayOpts` / `FunnelPlayOpts` 删除字段与所有赋值；`PlayOnCore` 改 `FxKey(key, v)`；对拍假接线输出恒 `fxOwner:null`。
- **textures**：`MATERIALS` 末尾补 `duelGrass`（0.4 §37.230 规程地块）。
- **units**：0.4 的 `enemy_1525_blkswb` 第二形态用 `withoutSkill(clipSet(...))`（技能槽剪辑由单位自己的 `anims.skills` 播）；C# 新增 `WithoutSkill` 并只用于该形态。
- **board3d/atlas**：0.4 删 `blockX`（与 `hatch` 同矩形）；`resolveUvTable(tiles)` 不再接受 `sources` 覆盖、不再往面记录盖 `sw/sh`；`surfaceUV` 只用静态 `SOURCES`。C# 删除 `Stamped` / `MergedSources` 与 `BoardSurface.sw/sh`，`VfxBoardLayout.WithRot` 同步。
- **yuwall**：0.4 的 `YuWall` 构造函数固定用 `YU_WALL_SOURCE`（不再接受 sourceKey，也没有时装变体与 `isYuWallSource` 前缀匹配）；`update` 不再主动 `preload`（缺 def 就等库装载）。C# 删 `sourceKey` 参数、`Pending`/`Preload`、`IYuWallWiring.FxKey/CanPreload/Preload`，`IsYuWallSource` 改精确小写匹配；对拍夹具同步。
- **library**：0.4 文件表是单一 `list`（无 `sources` 叠加、无 index/textures 深合并与 version 取大）。C# 删 `OverlayGroups/MergeJson/MergeShared/TexInfo/Available`，新增 `GroupsOf/IndexBody/TexInfoBody`；夹具改为 `list.groups` + 单份共享表。
- **vfx available**：0.4 删 `installPackFx` 与多来源清单，`loadFxList` 只取一次 `data/local-fx.json`。C# `VfxAvailable` 删除包清单拼装，只留 `HasPrefabs/ListHasEffects/AvailableFrom/FxListState`；夹具/Parity 重写。
- **技能绑定预载**：补 0.4 的 `FX_BINDINGS`（`thorn2_2`、`hbound_1/2`、`greyy2_2`）与 `bindingKeys` 的 `hits` / `fly` 投射物主特效；`tinman_1/2` 补 `hits`。
- **归档**：0.4 已删 `board3d/themes.js`、`board3d/decor.js` → 其 `VfxBoardThemesParity/VfxBoardDecorParity`、夹具与基线移到 `forge-legacy/board3d/`；运行时类 `VfxBoardThemes/VfxBoardDecor` 仍留在 `src`（Unity `PortBoard3D/PortBattleHost` 在用）。
- 基线按 0.4 覆盖：`vfxboardatlas / vfxfunnelfx / vfxlibrary / vfxskillfxrunner / vfxtalentfx / vfxtextures / vfxunits / vfxyuwallrunner / vfxyuwall / vfxavailable`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725ar 批：FxWiring 的 0.4 妆扮解析与夹具收口（wiringrunner）

- 0.4 `skinOf(u)` 只按索引单位自带的 `skin` 取妆扮：`idx.skins[u.skin]`（`u = idx.units[unitKeyOf(v)]`），不再有 `opts.skin` / `fxKey` 后缀。
- C# `VfxWiringRunner.SkinFor` 改为 `SkinOfUnit(UnitOf(v))`（删 `opts.Skin` 分支）；`SkinOf(info)` 仍保留给运行时 mentor 路径。
- 夹具 `dump-vfx-wiringrunner`：给 `unita.ua` 加 `skin:'ui_a'`；`skinFor` op 改走 `fx.skinOf(fx.unitOf(v))`；删除 0.4 已无的 `fxKey` / `mentorSet` op 与视图 `reconMentor` 字段（0.4 忽略未知 info 字段）。
- 基线 `vfxwiringrunner` 按 0.4 覆盖。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725as 批：UI 杂项 / 记录 / 名片与 0.4 删除模块的收口

- **screenFit**：0.4 增加「界面大小」`ui`（75–100，5% 一档，默认 100）。C# `ScreenFit` 增 `UI_MIN/UI_MAX/UI_STEP`、`SanitizeUi`，`SanitizeFit` 始终输出 `ui`。
- **records**：0.4 只接受 `tier 1–6` 且必须 `economy.chessStatus[tier]` 存在；删除 C# 的 tier-7 专用分支与 `ChessAuthoring.TIER7` 依赖，夹具/Parity 去掉 TIER7 段。
- **recordsSchema**：`PluginSkillSpec.MOD_KEYS` 补 `costMul`；`TRIGGER_RULES` 补 `AUTO_STOP`；`Skills.Tick` 实现 0.4 的自动关闭（时长过半、范围内有敌人、非阻回/沉默时 `End("manual")` 并进 `AUTO_OP_COOLDOWN`）；`ChessAuthoring` 的已知规则补 `AUTO_STOP`。
- **ui-banners**：0.4 删 `ui/goalBanner.js`；夹具/Parity 只留 `connBanner.bannerVisible`，`GoalBanner.cs` 归档。
- **ui-misc**：0.4 删 `trophies.js`、`matchFlow.js`、`notices.js` 的视图函数；夹具/Parity 只留 `screenFit`、`matchChrome`、`downedPlate`、`protocolBoot`、`offerOverlay`，`NoticeView.cs` 归档（运行时 `Trophies` / `MatchFlow` 保留）。
- **seatart**：0.4 用 `seatOperator`（→ `{chess, picked}`）、`cardContext`（默认池 5★+ 按 charId）、`seatArtSrc` 取代 `seatPortrait`；`cardOperators` 接受 `backups` 并并入自选编队池。C# `SeatArt` 按此重写，夹具/Parity 更新。
- **operatorvoice**：0.4 从 `voicePrefs.js` 取 `VOICE_LANGS/PICKS/TREES`，`VOICE_LANG_NAMES` 为模块内常量；夹具改读上游源码（`SP_UPSTREAM_040`）并内联该常量。
- **归档（0.4 已删模块的对拍）**：`shared/chessAuthoring.js`、`server/notices.js`、`shared/forgeNotice.js` 的 `*Parity.cs`、夹具与基线移到 `forge-legacy/legacy-ui/`；运行时 `ChessAuthoring` / `ServerNotices` / `ForgeNotice` 仍留在 `src`（Forge 工坊在用）。
- 基线按 0.4 覆盖：`uibanners / uimisc / records / recordsSchema / seatart`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725at 批：0.4 已删的 workshop / mod / authoring / 面板宿主对拍归档

0.4 把这些模块整体从 `shared/`、`public/js/` 移除（改用 `packs/` 与 `shared/plugins/*`），相应纯逻辑对拍归档到 `forge-legacy/legacy-ui/`：

- **authoring**：`shared/enemyAuthoring.js`、`bondAuthoring.js`、`kitAuthoring.js`、`itemAuthoring.js`、`chessAuthoring.js` → `Enemy/Bond/Kit/Item/ChessAuthoringParity` + 夹具/基线归档（运行时 `ChessAuthoring` 等仍留 `src`）。
- **mod 表面**：`shared/modSurface.js`、`ui/modComponents.js` → `ModSurfaceParity` / `ModComponentsParity` 归档。
- **workshop / mod 客户端与服务端**：`shared/workshop.js`、`shared/modIdentity.js`、`shared/kitImports.js`、`public/js/mods/*` 已删 → `WorkshopApply/Art/Client/Decls/Extras/I18n/Identity/Indexes/Kits/Normalize/Operators/Parsers/Paths/Server/ServerChecks`、`ModAlign/ModStore/ModSync/ModIdentity` 共 19 组 Parity/夹具/基线归档；`Program.cs` 与 `parity.ps1` 注销。
- **面板宿主**：`ui/extensions.js` 已删（面板宿主契约依赖的 `APPEARANCE_LIMITS` 也一并移除）→ `PanelDeclsParity`、`PanelSessionParity` 及其夹具/基线归档；其余 `panel*` 拷贝式夹具仍留在端口内，后续按 0.4 `shared/plugins/forgePanel.js` 重评。
- 仍留：`workshopassets/declarations/hooks/loadchecks/touched` 与 `packs/packmanifest/i18npacks/traitmods` 等 0.4 仍存在的模块，审计 diff=0。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

遗留：loadout / ownership 的完整“按干员迁移”（`migrateSettings`、`refreshViews`、view→byChar 的 rebase 接线）尚未接到运行时 store；`dump-golden`、`dump-forge/forgeplan/forgeunit` 依赖 Forge 0.3.0 app 的模块/数据，不是 0.4 审计对象；0.4 已删的 mentor / `withFx` / `fxKey` 运行时残留仍在 `src`（Unity `PortFx` 在用），待与妆扮体系一起整批退场；panel 宿主拷贝式夹具待按 `shared/plugins/forgePanel.js` 重评。

### 第 725au 批：全量 445 个 dump 审计后的 0.4 收口（地块领域 / 组件 / 范围 / 归属页）

对全部 445 个 `tools/dump-*.mjs` 跑了一次 `audit-040`（`resolve(ROOT,'reference/parity','x.json')` 的
双参写法此前无法提取基线名，已在 `tools/audit-040.mjs` 补一条正则，28 个「no baseline」全是这一个假阴性）。

- **fxzones（地块领域）**：0.4 的 `tileFlash` 删除 `key`/`steady`/`alpha`（水地形常驻底色改走 `domainField`），
  并新增 `domainField`/`_updateDomains`/`DOMAIN_FILL`/`DOMAIN_FADE`。C# `FxZones` 同步：`TileFlashRec` 去掉
  steady/key/alpha，`UpdateTileFlashes` 只留普通淡出公式；新增 `DomainRec.quads/lineA/fillA` 与
  `UpdateDomains`（按插入序保留、停发后 0.4 s 淡出、四角 ±0.47、填充 `0x160b22`）。`FxSim` 删除 0.4 已无的
  `overlay` 事件分支，并在 `UpdateTileFlashes` 前调用 `UpdateDomains`。夹具/Parity 改为 domain 场景。
- **uicomponents**：0.4 的 `GAME_FILES` 去掉 `notices`；`tierChipUrl` 删除 1–6 区间守卫（任何值都按模板串进
  路径，null → `"null"`）。C# `UiGameComponents.GAME_FILES` 同步；`ComponentsUi.TierChipUrl` 去守卫、
  `JsStr(null)` 改 `"null"`；`TierLevel` 上限 7 → 6。
- **fieldrange**：0.4 的 `inspectRange` 结果多一个 `healing`（`dmgType/attackKind === 'heal'`）。C# `FieldRange.Result`
  增加 `healing`，Parity 输出同步。
- **ownershipscreen**：0.4 删除 `loadoutModel.profName`，`screens/ownership.js` 改 `t(PROF_NAME[profession] || '')`；
  `ROMAN` 只到 VI。C# `LoadoutModel` 删 `ProfName`、新增 `ProfText`（只认官方职业表），`OwnershipScreen` 用它、
  `ROMAN` 去 VII；夹具改读 `PROF_NAME`。
- **matchrehearsal**：0.4 `delegateRehearsal` 读 `this.data.config?.version?.id`。夹具假 match 补 `data:{config:null}`
  （官方数据无版本号，spec 不变）。
- **diy**：0.4 只删了 `requiredUnitForms`（夹具未用）；audit 的 `diff=16` 来自 `checks` 无 `name` 的配对假象，
  C# `CompareDiy` 按 slot 逐项比，换 0.4 基线后 **PARITY OK**。
- **matchinfo**：stub 补 `useModalFocus` 导出（0.4 `matchInfo.js` 新导入）。
- **归档（0.4 已删）**：`panel*` 24 组（extensions.js 拷贝式对拍）、`zip`、`formnames`、`framepacer`、`kitimports`
  的 Parity/夹具/基线 → `forge-legacy/legacy-ui/`，`Program.cs` / `parity.ps1` 注销；运行时类保留 `src`。
- 基线按 0.4 覆盖：`fxzones / uicomponents / componentsui / fieldrange / ownershipscreen / diy`（其余无差异）。

仍不在 0.4 审计范围：`dump-forge/forgeplan/forgeunit/golden/golden-digest` 读外部 Forge 0.3.0 app
（`--app` 目录，不是 v0.4.0 上游），其 diff 是环境差异。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。
### 第 725av 批：规格版本 / 指令显示行 / 驻守升级的 0.4 收口

- **buildBattleSpec 的 version**：0.4 声明了 `version` 就必须在 `shared/versions.js` 登记过（否则 `RangeError: Unknown battle version <v>`），且只有非默认版本才写进 spec。C# `Spec.BuildBattleSpec` 补上校验与 `version` 键；`dump-spec` 新增 `build.version`（默认版不写键、act3 写键、未登记/空串抛错），基线 9 项。
- **commandDisplay**：0.4 `shared/commandDisplay.js` 的指令行 / 被替换盟约行 / 保留起始被动行此前只在 `MatchBandCommands.DisplayEffects` 里内联实现且无对拍，且准备计数读错了来源（读 `command.progress`，0.4 传的是 `BandProgressView()`）。新增纯移植 `Sim/CommandDisplay.cs`（`Effects` / `Text`），`DisplayEffects` 改为薄适配层；`commandType` 走 JS 真值回退。新增 `dump-commanddisplay` + `CommandDisplayParity` + 基线（13 个场景 + 文本清理）。
- **garrisonUpgrades**：0.4 `shared/garrisonUpgrades.js` 的 `garrisonUpgradeKey` / `nextGarrisonUpgrade` 补直接对拍（`dump-garrisonupgrades` + `GarrisonUpgradesParity`）。为对齐 JS：`UpgradeGive` 改收 `object fired`（数字字符串 / 非数字按 0），`UpgradeKey` 的 null baseId 按模板串写成 `"null"`（`baseId ?? "null"`）。
- **委托排练的版本**：0.4 `delegateRehearsal` 在候选 spec 里带 `version: this.data.config?.version?.id`。C# `MatchRehearsal.DelegateRehearsal` 从 `ps.gd.Raw.config.version.id` 取（默认数据为 null，不写键），与 `BuildBattleSpec` 的新校验配套。
- 复查：`dump-commanddisplay / garrisonupgrades / spec / matchrehearsal` 在 0.4 下 diff=0；剩余 5 个 diff 仍是外部 Forge 0.3.0 app 的 `forge/forgeplan/forgeunit/golden/golden-digest`，不属 0.4 上游审计对象。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725aw 批：盟约计时视图（bondTimers）的 0.4 对拍

- 0.4 `server/sim/content/bonds/timers.js` 的 `bondTimerView` 此前只有 `Battle.BondTimerView` 的内联实现、没有对拍。抽出纯逻辑 `Sim/BondTimers.cs`（`DEFS` + `View(alive, deployed, hidden, side, buffs, memOf, time, durationOf)`），`Battle.BondTimerView` 改为薄适配（`mem` / 窗口时长由战斗注入）。
- 新增 `tools/dump-bondtimers.mjs`（13 个假单位场景：叠层、非己方 / 未部署 / 隐匿 / 死亡、窗口开始时刻边界、NaN/Infinity、非数字 mem）+ `BondTimersParity.cs` + 基线；窗口时长从上游 `bondRecord/buffParams` 解析后写进 spec（`windowDuration=10`），NaN/±Infinity 以字符串编码。
- 复查：`dump-bondtimers` 在 0.4 下 diff=0。
- 覆盖收口：0.4 `shared/*.js` 现在只剩 `uiTheme.js` 没有夹具——它只被 `public/js/**`（客户端主题）引用，不属于 Sim/Server 移植面；`server/workers/*` 与 `health/eventLoop.js` 是默认关闭的运维设施（线程池 / 事件循环采样），无纯逻辑可对拍。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725ax 批：策略进度 / 装备计数的 0.4 语义与对拍

- **bandProgress**：0.4 `server/match/bandProgress.js` 的 `positive` / `count` 只认数字（`Number.isFinite`），数字字符串按 0/忽略；回合计数用严格等值。C# `MatchBandCommands.BandProgressView` 原来用 `Num(...)`（会解析数字字符串），已抽出纯 `ProgressView(band, counters, round)` 并按 0.4 只认 `double`。
- **itemProgress**：0.4 `server/match/itemProgress.js` 的计数器同样只认数字。C# `MatchViewPrep.ItemProgress` 原来用 `Json.Num(cv,...)`，已拆成纯 `ItemProgressOf(rec, counters, uid)` / `EquippedItemProgressOf(piece, itemOf, counters)` 并修正为只认 `double`；`params.count` 缺失 / 非数字按 8、最小 1 保持不变。
- 新增 `tools/dump-bandprogress.mjs` + `BandProgressParity.cs` + 基线（12 场景：数字/数字字符串/负值/小数/bbStr 覆盖/回合不匹配）；`tools/dump-itemprogress.mjs` + `ItemProgressParity.cs` + 基线（12 单件 + 4 装备组：数字字符串、越界 total、缺失记录、uid 为数字）。
- 复查：`dump-bandprogress / itemprogress` 在 0.4 下 diff=0（连同上一批的 `bondtimers`）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**。

### 第 725ay 批：以真实 0.4 app 启动服务器的运行时验证（P1 证据）

用 `artifacts\Stronghold.Server\bin\Debug\net9.0\Stronghold.Server.dll --app D:\Stronghold-Protocol\上游\v0.4.0 --port 3099` 启动：

- `/healthz` 200：`version=1`、`app="0.4.0"`、`build=98914bc3f7aa`、`content.vanilla` 哈希、`versions.enabled` 为全部 5 个官方版本、`default="act3autochess@V3_1"`、`hosts.transport="process"`。
- `/` 200（0.4 客户端 index，5380 字节）。
- `/data/config.json` 200（65,611 字节）。
- `/data/versions/act3autochess-v3_1/chess.json` 200（2,154,512 字节，规程版数据可从版本目录直接取）。
- `/data/versions/nope/chess.json` 404（与 0.4 `http/static.js` 的“未启用/未知版本目录一律 404”一致）。
- WebSocket `/ws`：`hello{version:1,rid:42}` → `welcome{version:1,rid:42}`；`hello{version:2}` → `error BAD_MSG`（协议已切到 0.4 的 1）。
- 规程版对局起局：`room.create{mode:'solo',version:'act3autochess@V3_1',difficulty:'NORMAL'}` → `room.state`（`version`、`content.cs=e9a95379…`、`seats[0].content='loading'`）→ `room.contentReady{cs}` → `room.start` → `ok` + `m.private` + `m.public`；服务端日志 `act3autochess@V3_1 data loaded (16 files)`、`[match] … started (solo/NORMAL, 1 seats)`。`m.public` 含 0.4 的 `version / spRound / setupRevision / bannedChess / bondChoice / bondDraw / disabledBonds / bossPairs / hiddenBossId`，`m.private` 含 `diyBanned / diyBring / personalChoice / stashCount / temp / prepMapChars`；`phase=INFO_CHECK`、`round=0`、`players=1`。

结论：多版本注册、默认版本 `act3autochess@V3_1`、版本数据目录与静态站点在真实 0.4 app 上均按 0.4 结构工作。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（本批无代码改动）。

### 第 725az 批：0.4 规程单人整局推进到战斗的运行时验证（P3 证据）

同一命令（`--app` 指向真实 v0.4.0）下用 WS 探针把 `act3autochess@V3_1` 单人局从起局一路推到第 1 回合战斗：

- `hello{version:1}` → `room.create{mode:'solo',version:'act3autochess@V3_1',difficulty:'NORMAL'}` → `room.contentReady{cs}` → `room.start`：`m.public` 停在 `phase=INFO_CHECK`、`round=0`、`setupRevision=0`、`bondDraw='regulation'`、`bondChoice.groups` 两两分组（`picked=null`）、`spRound=false`、`deadline=0`。
- `g.infoReady{setupRevision:0}` → `BAND_DRAFT`（`bondChoice.picked=0`，单人无时限）；`g.band{bandId:'band_amiya'}` → `m.private.bandId='band_amiya'`，随后 `CUSTOM_CHECK`。
- `g.diyBring{slots:[]}` → `diyBring=[]`，离开 `CUSTOM_CHECK` 进入 `BATTLE_CHECK`（`deadline` 为绝对毫秒，协议启动横幅倒计时，非 0）。
- `BATTLE_CHECK` 期间发 `g.ready{ready:true}` → `error WRONG_PHASE`；与上游 0.4 [player/prep.js](file:///D:/Stronghold-Protocol/上游/v0.4.0/server/match/player/prep.js#L75-L88) 的 `setReady` 只在 `PHASE.PREP` 接受一致，不是偏差。横幅到期自动进 `ROUND_START` → `PREP`（`round=1`、`funds=4`、`shop` 4 格、`canReady=true`）。
- `PREP` 下 `g.ready{ready:true}` → `m.private.ready=true`、`canReady` 转 `false`，推进 `PREP` → `COMBAT`（`round=1`），并收到 `b.start`；服务端日志无异常，`[match] … started (solo/NORMAL, 1 seats)`。

结论：0.4 规程单人流程 `INFO_CHECK → BAND_DRAFT → CUSTOM_CHECK → BATTLE_CHECK → ROUND_START → PREP → COMBAT` 在 C# 服务器上逐一成立，阶段守卫（`g.ready` 仅限 `PREP`）与上游一致。

同一服务器另跑了一局 **coop + AI 队友**（`room.create{mode:'coop',version:'act3autochess@V3_1'}` → `room.addBot`）：`room.state` 两席（席位 1 为 `AI·华法琳`，`content='ready'`），`players=2`、`INFO_CHECK`；`g.infoReady` 后 AI 自动确认并进入 `BAND_DRAFT`；`g.band` → `CUSTOM_CHECK` → `g.diyBring{slots:[]}` → `BATTLE_CHECK` → `ROUND_START`/`PREP`（round 1）；`g.ready` 后 AI 也完成备战，进入 `COMBAT` 并收到 `b.start`，全程无 error。另验证不带 `version` 起局时 `room.state.version` 落 0.4 的大厅默认 `act3autochess@V3_1`。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（本批无代码改动）。

### 第 725ba 批：422 个 dump 的 0.4 全量复审

`SP_UPSTREAM_040=D:/Stronghold-Protocol/上游/v0.4.0 node tools/audit-040.mjs <全部 dump-*>`：
410 个带比较行的工具跑完，剩余差异只有已知两类：

- `dump-diy`：`total=17 diff=16` —— 该夹具的输出不是 `items/checks` 带 `name` 的形状，属 audit 通用配对假象；C# `CompareDiy` 按 slot 逐项比，全量 parity 里通过。
- `dump-forge / dump-forgeplan / dump-forgeunit / dump-golden / dump-golden-digest`：读外部 Forge 0.3.0 app 的模块与数据，不是 v0.4.0 上游审计对象。

其余（含 725ar 修过的 `dump-vfx-wiringrunner`、`dump-workshop*`、`dump-vfx-*`）全部 `diff=0`。audit 运行期直接写 `reference/parity/battlerun.expected.json` / `battlewaves.expected.json` 的工具未改动这两份文件（git 无差异）。

验证：Sim.Parity / Server 编译 0 错误；全量 **PARITY OK**（本批无代码改动）。

### 第 725bb 批：mentor / withFx / fxKey 运行时退场 + Unity 侧 0.4 追平

**Sim / Parity（0.4 已删的运行时残留）**

- `VfxSkillFxRunner`：删 `ISkillFxWiring.MentorAttackSet`、`SkillUnit` 的 `mentorPlan/mentorMode/mentorFx/mentorSkillId/mentorOnce/mentorOnceAt`、
  `POST_SKILL_MENTOR_S`、`MentorOn`、`Of()` 里的整段 `reconMentor` 解析、`Skill()` 的教官 start/end 行、`PlanDrawn/Lasts` 的 mentor 分支、
  `AttackFx` 的教官合并、`MentorFunnelHit/MentorOnceAt`、`SimFx → MentorRelease`、`BindOf/BoundSheet/Bound` 的 fx 变体、`Covered/BindsReached`
  的教官技能回退、预载里的教官计划/模式；`BindingKey` 只留 `_w.FxKey(key, U.v)`。
- `VfxSkillFx`：删 `WithFx` / `WithFxKey`；`VfxWiringRunner`：删 `MentorSet` / `MergeMentorSet` / `WithSkin`、`FlyOpts.mentor` 与 `Arrive` 的 mentor 落点；
  `VfxFunnelFx`：删 `IFunnelFxWiring.MentorFunnelHit` 及两处调用。`Battle.Deploy/Players` 的过期注释去掉 `attachMentorToSummon`。
- 对拍假接线同步删字段/实现；夹具去掉 `mentorSet` / `_mentorAttackSet` / `mentorFunnelHit` / 死分支 `fxKey`、`mentorSet` op，
  `vfxskillfxrunner` / `vfxfunnelfx` 基线按 0.4 重新生成；`vfx-wiringrunner` 基线不变。三者在 `audit-040` 下 `diff=0`。

**Unity 侧（首次真实批量编译暴露的 0.4 漂移）**

- `PortScenePack.AreasFor` 按 0.4 `render/app/view.js boardArea` 重写（prep/pen 用整块 normal、normal/unite 切 `r1 ≤ 13`、hidden→boss），去掉 `Layout` 参数；
  `PortBoard3D` 调用同步。`PortBattleHost`：`PlacementCtx` 去 `layout`、`DragHooks` 去 `geo`、`ViewOptions` 去 `layout` 且 `CameraLogic.PrepCamera` 改两参。
- `Constants.FIELD_COLS` → `Constants.COLS`（4 个文件）；`PortBoard3D` 删 `BoardBuildOpts.woodUv/woodOn`、`buckets.wood` 与木板材质桶；
  `ThemeUv` 不再写 `BoardSurface.sw/sh`，改为把主题像素矩形折算到默认 2048² 图集（分数 UV 不变）；删 `ThemeWood/ThemeWoodOn`。
- Editor 冒烟按 0.4 语义更新：`MATERIALS 48`、`SURFACES 36`、`BondPopupPlace → "left"`、`DisabledBondSets` 静态禁用参数、默认 `voiceLang="cn"`、
  删 `frameRate` 断言、`ChosenSkin` 允许纯立绘外观、`AppVersionMatches` 以 0.4.0 为当前版本、`MANIFEST_FIELDS 47`、`BuildPackIndex.app="0.4.0"`、
  `LangMetaOf` 不再断言 `strings` 键、目录不兼容范围改 `>=0.5.0`、`SURFACE_SINCE_NEXT="0.4.0"`、`BuildSurface 401` 行、3D 冒烟去掉 `reconMentor` 字段断言。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量 **PARITY OK**；
`Unity.exe -batchmode -nographics -quit -projectPath unity\Port` 退出码 0；`PortVfxPureSmoke.Run` **PORT-VFX OK**
（`tiles=308 playable=126 quads=476 pen=20/13 figures=5 clips=4 board=228 edges=92 devices=0`）。

### 第 725bc 批：官方特效运行时 0.3.1 死代码退场 + Unity 冒烟全量复验

0.4 的 `fx/kinds.js` / `fx/simfx.js` 里没有 `official` 原型、没有 `_officialFx`，也没有 `_qiOfficial`（`qi` 改为
程序化 streak / slash / glow）；`app.js` 的 `fx` 事件只走 `pluginFx.simFx` / `wiring.simFx` / `fx.simFx`。Unity 侧
`PortFx` 里对应的官方原型分支是 0.3.1 残留，整批删除。

- `PortFx.cs`：删 `QiTrail` 类与 `_qiTrails` / `QiTrailSpawns` / `QiTrailAnchorOf`；删 `QiOfficial`、`OfficialHold`、
  `_officialHolds`、`OfficialSpawned`、`OfficialHolds`、`OfficialFx` 属性；`fx` 事件分支只剩
  `Sim.SimFx(fk, fx, fy, extra);`；`Clear` 去掉两条队列清理。探针 API（`SpawnTracked` / `SpawnLine` /
  `SpawnPlacedProbe`）与 `OfficialSpawns` 计数保留（接线器仍在用 `_ofx.SpawnCount`）。
- `Port3DBattleSmoke.cs`：删 `fx:'official'` 原型断言块与 `chen3Wave` / `QiTrail` 断言块；fx info 字段断言改为只要求
  `ownerId / dir / facing`（0.4 的 info 缺省即丢 `form` / `diy`，失败消息带实际键集合）。

验证（全部在最终代码上重跑，脚本退出码 0）：

- `dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug`：0 错误。
- 全量 `dotnet run --project src\Stronghold.Sim.Parity -c Release --no-build -- .`：**PARITY OK**。
- `tools\unity-3d.ps1`：`PORT-3D OK tiles=228 paths=71 deploys=78 colors=19176 walls=97 pen=3 official=1 ground=1
  devices=64 gates=9 terrain=64 flow=72 anim=78 boxes=9 dome=51 emiss=5768 fade=8 snow=1200 lit=5768 metal=1
  shadow=3330 key=3 scene=8/25080`；`PORT-3D-BATTLE OK ... fx=6 ... skillFx=1/2 wire=71.7/0.028 ...`；
  `PORT-PICK OK ally=1 enemy=2 empty=null`。
- `tools\unity-play.ps1`：`PORT-PLAY OK hash=d4d2cf9a ticks=961 markers=7 dmg=64 heals=0 projectiles=22 sfx=267
  spine=5 spec=demo birth=2 projFx=56/56 suppressed=64`（与删代码前同一 hash，确认删除不改变行为）。
- `tools\unity-fx.ps1`：`PORT-FX OK key=accast_attack_01_hit nodes=12 quads=22 meshes=4 strips=0 entries=7
  effects=1 particles=26 unityQuads=22 unityMeshes=4 st=4 tint=1 gain=9 diss=1 rot=0 op=0 dist=4 distCd=2 simple=1`。
- `tools\unity-view.ps1`：`PORT-VIEW OK tiles=399 markers=3 rendered=0 paths=71 deploys=78`。
- `tools\unity-vfx.ps1`：`PORT-VFX OK tiles=308 playable=126 quads=476 pen=20/13 figures=5 clips=4 board=228
  edges=92 devices=0`。

注：`unity-fx.ps1` / `unity-3d.ps1` 不能加 `-nographics`（要真实 `Camera.Render()`；`PortFxSmoke` 曾因加它崩在
`Camera.Render()`），`PortPickSmoke` / `PortPlaySmoke` / `PortVfxPureSmoke` / view 冒烟才带 `-nographics`。

### 第 725bd 批：读入口 / 结算 / 底板 / 转场提示的 0.4 收口 + 7 个已删客户端模块退场

这一批的共性问题：若干夹具用 `readFileSync(resolve(ROOT,'reference/app/public/js/...'))` 直接读 **0.3.1** 源码，
`audit-040` 只改 import、不改这些路径，于是 0.4 删掉/改掉的函数照样「diff=0」。逐个按 0.4 源码重跑并修正。

- **loadoutsync**：0.4 已删 `LOADOUT_CLIENT_PHASES / setPrepLoadout / prepLoadoutAllowed / loadoutLockPhases /
  currentLoadoutLockPhases`（运行期只认房间规则 `prepLoadout`，见 `MatchPlatformFlow`）。`LoadoutSync.cs` 改为 0.4 的
  读入口：`OwnChessOf`（v1 隐藏的可丢弃棋子判据）、`NeedsContent`、`ServerDefaultVersion`、`CanSendSettings`、
  `ImportedEntries`、`ImportedNotOwned`。夹具改为从 `SP_UPSTREAM_040` 读 `ui/loadoutSync.js` 的函数体，依赖用上游
  `ui/loadoutModel.js` / `ui/ownershipModel.js` / `public/js/versions.js`；16 个 canSend 场景 + 16 个导入用例，
  `audit-040` diff=0。
- **loadouthelpers / loadoutcodex**：0.4 已删 `codexItems / notSold`（装备图鉴不再有）→ 删 `LoadoutCodex.cs`、
  `LoadoutCodexParity.cs`、`dump-loadoutcodex` 与基线。`LoadoutHelpers` 删 `CodexItems`；`ShouldAutoClose` 改为 0.4 的
  五参（简报打开的离开 INFO_CHECK 就收，不再查档位表）。夹具改读 0.4 源码（`t` / `changedCount` / `potentialEditable`
  注入），`audit-040` diff=0。
- **settle**：0.4 把 `levelOf / dayKey / dailyPointsFor / levelProgress / opLevel / aceOf / fmtDuration / fmtDate /
  rowCleared` 搬进 `screens/settle.js`，`leaderOf` 删除，`levelProgress` 增 `season` 过滤，`opLevel(rec)` 改为
  `{phase: rec.status.phase, level: rec.status.level ?? '—'}`。`Settle.cs` 同步（接 `Stats.RecordsOfSeason`、删 `LeaderOf`）；
  夹具按 0.4 源码重跑（新增两个 season 用例与 8 个 opLevel 记录），`audit-040` diff=0。
- **underframeplates**：0.4 删 `warmPlateMasks` / `PLATE_SPRITES`（底板遮罩不再预热）→ 删 `PlateMaskWarmer` 与常量；
  夹具/Parity 改为对拍 0.4 仍有的纯几何 `underframeRect` / `tempRowFrame` / `tempRowRule`，`audit-040` diff=0。
- **turnprompts**：0.4 的 `ui/transitions.js` 只剩 `useRise(value, ms = 700)`；`LEAVE_MS` / `usePresence` 删除 →
  删 `Transitions.cs` 与三条常量断言。夹具改读 0.4 `turnBanner.js` / `turnPopup.js`，`audit-040` diff=0。
- **fieldmount-view**：夹具的 `FIELD_HOST` 动态导入原写死 `reference/app` → 改用 `SP_UPSTREAM_040`，按 0.4 `ui/fieldHost.js`
  重跑基线，parity 与 `audit-040` 均通过。
- **0.4 已删的 7 个客户端模块退场**：`screens/chat.js`、`ui/feverMusic.js`、`ui/friends.js`、`ui/hubBackdrop.js`、
  `ui/largeAssets.js`、`ui/lobbyMusic.js`、`ui/achievements.js` 在 0.4 全仓不存在。删 `Chat.cs`、`FeverMusic.cs`、
  `Friends.cs`、`HubBackdrop.cs`、`LargeAssets.cs`、`LobbyMusic.cs`、`Achievements.cs` 及对应 7 组 Parity / 夹具 / 基线，
  `Program.cs` 去注册。运行时无消费者（Server 的 `room.Chat` 环形缓冲是另一回事，见遗留）。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量 **PARITY OK**；
上述 5 个夹具 + `dump-fieldmount-view` 在 `audit-040` 下 diff=0。

遗留：Server 仍有 `chat.msg` / `chat.history` 路由（0.4 的协议与界面都没有房内聊天，待整批退场）；
`loadoutSync` 的 store 接线（`refreshViews` / `migrateSettings` / `installPrefSync`）仍留宿主，未接运行期 store。

### 第 725be 批：房内文字聊天 / 快捷短语退场（0.4 只剩表情气泡）

0.4 全仓没有 `room.chat` / `room.quickMsg` / `chatMode` / `chat.msg` / `chat.history`；`shared/constants.js` 里跟聊天
有关的只有 `EMOTE_COOLDOWN_MS` / `EMOTE_BUBBLE_MS`（对局内的 `g.emote` 表情气泡，端口本来就有）。

- **Server**：删 `room.chat` / `room.quickMsg` 两条路由与 `Chat` / `QuickMsg` 处理函数、`chat.history` 环形缓冲
  （`Room.Chat`）与 `SendChatHistory` 的两处调用；删 `Room.ChatMode` 及 `room.create` 的 `chatMode` 校验、`room.state`
  的 `chatMode` 字段；删 `Peer.ChatBucket` / `QuickBucket`；删 `ChatTextMax/ChatInboundMax/ChatHistoryMax`、
  `QuickIdsMax/QuickIdLen/QuickArgMax`、`ChatText`、`IsQuickIds`、`DefaultQuickPhrases` 与两条正则。
- **Sim**：`ProtocolC2S` 删 `room.chat` / `room.quickMsg`；`ProtocolExtras` 删 `CHAT_LIMITS` / `QUICK_MSG_LIMITS` /
  `CHAT_MODES` / `IsQuickId` / `IsQuickArg` / `IsChatMode` / `QUICK_SEG_RE` / `CONTROL_RE`；`ErrText` 删 `CHAT_MODE`
  （`I18nParity.I18N_FORK_ERR` 同步去掉）。
- **夹具**：`dump-protocolc2s` 去掉两条样本，改读 `SP_UPSTREAM_040` 的 `shared/protocol.js` 重建基线；
  `smoke-mods` 的 ⑥ 段改为断言这两条消息不再被路由。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量 **PARITY OK**；
`audit-040 dump-protocolc2s` diff=0（532 条消息）；真实 v0.4.0 app 起服（`--port 3107`）：`hello{v1}` → `welcome`，
`room.create{solo,act3autochess@V3_1,NORMAL}` → `ok` + `room.state`（`code=THRR`，**无 `chatMode`**）。

遗留（新发现，下一批）：服务端入口仍缺 0.4 `server/net.js` 的 `C2S` own-property + `validateC2S` 闸，未知 `t` 会落到
`HandleRoomMessage` 末尾的兜底 `ReplyOk`（所以 `room.chat` 目前回 `ok` 而不是 `BAD_MSG`）。直接上闸会拒掉 **5 个 0.4
C2S 表里没有、但 C# 仍在路由的 Forge 期消息**：`room.feverMusic`、`room.appearance`、`pack.msg`、`room.queue`、
`room.dequeue` —— 先处置这五个（退场或并入 0.4 通道）再接入口校验。

### 第 725bf 批：6 个表外消息退场 + `net.js` 入口校验闸（own-property / validateC2S / hello required）

0.4 `server/net.js` 的入站管线是：令牌桶 → JSON → **own-property + `C2S` 表**（`unknown type ${t}`）→
`validateC2S`（字段 / rid）→ ping / hello → **无会话 ⇒ `hello required`** → 分发。C# 有 `ProtocolC2S.ValidateC2S`
但 `Lobby.Handle` 从未调用，未知 `t` 一路落到 `HandleRoomMessage` 末尾的兜底 `ReplyOk`。

- **6 个 0.4 C2S 表外消息退场**（`room.mods` 在表里但无路由，另 5 条路由着却不在表里）：
  - `Lobby.cs`：删 quick-match 整块（`QueueJoin/QueueLeave/QueueDisconnect/QueueOnHello/QueueTryPlace/QueueWaiting/
    QueueDrop/QueuePublish/QueueSend/QueueArm/QueueDisarm/QueueSweep/IsDifficulty`）、`_queue/_queueTimer/_queueFormed`、
    `QueueSize/QueueMax/QueueWaitMs/QueueSweepMs`、`QueueEntry`；删 `room.feverMusic` / `room.appearance` /
    `pack.msg` / `room.queue` / `room.dequeue` 路由与 `room.list` 的 `if (t == …)` 分支；删
    `SetFeverMusic/PackMsg/PackFrame/ReplyRoomList/NumInRange/Round1/IsProtocolId`、`_packChannels/_packLobbyChannels`；
    healthz 只剩 0.4 `stats()` 的 `rooms/matches/humans/bots/spectators`（另有 `sockets/sessions`）。
  - `Peer.cs`：删 `PackBucket` / `FeverMusic` / `Appearance`（Room 与 Seat 两处）。`room.state` 不再带
    `appearance` / `feverMusic` 与座位的 `appearance`。
  - `ProtocolC2S.cs`：删 `room.mods / room.feverMusic / room.appearance / room.queue / room.dequeue / room.list`
    六条 spec 与 `IsModIds / MAX_ROOM_MODS`；`pack.msg` 也没有路由了，spec 与 `ChannelRe` 一并删（不再假回 `ok`）。
  - `ProtocolExtras.cs`：删 `PACK_MSG_LIMITS`、`IsAppearanceMsg/IsAppearancePick/IsAppearanceAvatar`。
  - `ErrText.cs` / `I18nParity.cs`：删 `QUEUE_FULL / QUEUE_EMPTY / QUEUED`。
- **入口闸**（`Lobby.Handle`）：heavy 桶之后、`switch` 之前
  `var reason = ProtocolC2S.ValidateC2S(msg); if (reason != null) { ReplyError(peer, msg, "BAD_MSG", reason); return; }`；
  ping / hello 之后补 `if (peer.Session == null) → BAD_MSG "hello required"`（与 0.4 的 `!conn.session` 同一位置）。
  `HandleRoomMessage` 的兜底 `ReplyOk` 现在只服务 Forge 额外消息 `records.mine` / `resource.*`。
- **工具**：`dump-protocolc2s` 去掉 9 条已删样本并用 `SP_UPSTREAM_040` 重建基线（532 条）；`smoke-pack-data` 的
  `/healthz` 断言去掉 4 个 queue 键；删整份针对已退场功能的 `smoke-fever-music.mjs` / `smoke-pack-msg.mjs` /
  `smoke-mods.mjs` / `smoke-seatcap.mjs`（后两者测的 mod 集合 / 逐房座位上限在 0.4 都不存在，且都不在任何 runner 里）。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量 **PARITY OK**
（protocolC2S 4 组 / 532 条）；`audit-040 dump-protocolc2s` diff=0；真实 0.4 app 起服（`--port 3099`）：
未 hello 的 `room.create` ⇒ `BAD_MSG hello required`；`room.chat / room.quickMsg / room.list / pack.msg / room.queue /
room.dequeue / room.feverMusic / room.appearance / room.mods / room.support` 全部 ⇒ `BAD_MSG unknown type …`；
`room.create mode` 非法 ⇒ `bad field mode`；`room.create{solo,NORMAL}` ⇒ `ok` + `room.state`（无 `chatMode` /
`feverMusic` / 座位 `appearance`）；Unity `unity-view.ps1` ⇒ **UNITY VIEW OK**（`PORT-VIEW OK tiles=399 markers=3`）。

遗留：`UiPanelDecls.PANEL_SEND_TYPES` / `WorkshopDecls` / `PanelSessionSend` 里仍出现 `room.chat` / `room.appearance`
字符串（Forge 面板声明面，面板夹具待按 0.4 `shared/plugins/` 重评）；`SEAT_CAP_TOO_SMALL` 仍在 `ErrText` 的 fork 列表
（无消费者，待与 seatCap 文案一起清）；`loadoutSync` 的 store 接线与 P3 默认数据快照仍待做。

### 第 725bg 批：默认数据切 0.4（8 个根 JSON）+ 数据相关基线重建 + golden 套件冻结在 0.3.1

此前的 parity 证据链是「0.4 代码 + 0.3.1 默认数据」：`audit-040` 只改 import，`dataDir` 仍指
`reference/app/data`（0.3.1），所以数据驱动的差异看不见。

- **默认数据切 0.4**：`reference/app/data/` 的 8 个根 JSON 换成上游（`assets` / `backups` / `chess` /
  `factions` / `items` / `local-assets` / `local-fx` / `tokens`）；其余 15 个与 0.4 逐字节相同。
  `local-assets` 少了 Forge 期的 `chars` / `skills` / `skillsById` 三个桶。
- **`audit-040`**：注释与语义改为「0.4 代码 + 0.4 数据」；新增 `--write`（把本次 0.4 输出写回
  `reference/parity/<同名>.dump.json`，随后仍打印比较），用于数据切换后的基线重建。
- **全量审计 414 个 dump**，数据敏感差异只有：`matchgamedata`（factions 3 项，0.4 换成
  `enemy_1005_yokai_*` 组）、`official-bounds`（0.4 kit 抬高 `sp` 上限 35→80 / 350→800）、
  `validatedata` / `validaterefs`（0.4 数据不再有悬空 faction 引用 ⇒ 错误列表变空）、`diy`（审计按
  `name` 配对的已知假象，写回后 parity 按 slot 通过）。`forge` / `forgeplan` / `forgeunit` / `golden` /
  `golden-digest` 读外部 Forge 0.3.0 app，不属 0.4 上游范围。
- **重建 5 份基线**（`--write`）：`matchgamedata.json`、`official-bounds.dump.json`、`validatedata.dump.json`、
  `validaterefs.dump.json`、`diy.dump.json`；其余 dump 的输出与 0.3.1 数据逐字节相同，不用重建。
- **golden 套件冻结**：`GoldenParity` / `GoldenDigestParity` 改为读 `forge-legacy/data-0.3.1/`（0.3.1 默认
  数据的完整 23 JSON 拷贝）。原因：0.4 没有 `tools/golden.mjs`，基线由外部 Forge 0.3.0 app 生成，roster 的
  随机抽取与 uniequip 分配依赖 0.3.1 数据；`forge-legacy/README.md` 增「data-0.3.1/」一节。运行时
  `StudioTrial` 的 golden 试玩仍用 0.4 默认数据。
- **Unity 冒烟收窄**（`Port3DSmoke`）：0.4 删了 `board3d/themes.js`，默认数据也没有 skymirror /
  suilingcave 的 bg 与 mood → 只验默认主题的底图与雾色（`_FogColor` = 默认 fallback `0x0c1114`），
  主题换装（背景球 / 雪 / 摆件 / mood）整段只在旧主题资源在场（`GroundUrl("skymirror") != null`）时跑。
- **Unity 战斗冒烟**（`Port3DBattleSmoke`）：0.4 的 `assets.json` 把 `enemy_1521_dslily` 的 principal
  skill 剪辑从 `Skill_01` 改成 `Skill_02`（`anims.skills` 也从 4 槽变 10 槽轮转），默认剪辑断言改为
  `Skill_02`；cast slot 2 仍是 `Skill_03`。
- **Unity 单机冒烟**（`PortPlaySmoke`）：插件翻页图集的贴图原取 `GroundUrl("skymirror")`，0.4 数据没有
  这张底图 → 改用默认主题的棋盘底图（只要求一张 1024² 可读贴图）；战斗 digest 仍是 `d4d2cf9a`。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**（golden 走冻结数据、其余走 0.4 数据）；5 个重建基线的 `audit-040` 再次 diff=0；
`unity-3d.ps1` ⇒ **UNITY 3D OK**（PORT-3D / PORT-3D-BATTLE / PORT-PICK）；`unity-view.ps1` ⇒
**UNITY VIEW OK**（`PORT-VIEW OK tiles=399 markers=3`）；`unity-play.ps1` ⇒ **UNITY PLAY OK
hash=d4d2cf9a**（与切换前一致，战斗行为未变）。真实 0.4 app 起服不受影响（Server 一直用 `--app` 指向上游）。

遗留：`reference/app/{server,shared,public}` 仍是 0.3.1（对拍靠 `audit-040` 改 import）；`reference/app/data`
之外的 Forge 侧文件（`asset-pack` / `large-assets` / `support`）仍在；act3 规程数据在 `data/versions/`，
端口运行时从 `--app` 读、不在这份默认数据里；`UiPanelDecls.PANEL_SEND_TYPES` / `WorkshopDecls` /
`PanelSessionSend` 的 `room.chat` / `room.appearance` 字符串与 `SEAT_CAP_TOO_SMALL` 仍待面板面重评时清。

### 第 725bh 批：`reference/app` 代码面切 0.4 + 全量基线按 0.4 原生重建（7 个夹具修复）

上一批把数据换成了 0.4，但 `reference/app` 的 `server` / `shared` / `public/js` 仍是 0.3.1，基线生成仍依赖
`audit-040` 把 import 改指上游 —— 只改一处、不改源码里的 `readFileSync`/动态 import，仍会留下假通过。

- **代码面切 0.4**：`reference/app/{server,shared}` 与 `reference/app/public/js`（+ `public/vendor`）整体镜像上游
  0.4（robocopy /MIR，删掉 0.3.1 的遗留文件）。先扫描 `tools/*.mjs` 的静态 import 与动态字面路径（335 条），
  0.4 全部存在，才执行切换。
- **全量重建**：`audit-040 --write` 重跑 409 个 dump 工具（排除 5 个读外部 Forge 0.3.0 app 的
  `forge/forgeplan/forgeunit/golden/golden-digest`），把每份基线换成「0.4 代码 + 0.4 数据」的原生输出。
- **修复在 0.4 源码下跑不起来的 7 个夹具**：
  - `dump-artgates`：0.4 的 `downedPlate.js` 只有 `MAP`（`ART` 列表退场）。
  - `dump-sweep`：0.4 的 `enemyGrade` 改由 `factions.handbookLevels` 驱动（`CUTS`/`GRADES` 删除），夹具改为注入
    `data` + 真实 10 档 levels，并加显式 levels 的边界用例。
  - `dump-hudlogic`：`tempInfo`/`tempReadyReason` 读 `data.get('config').version.rules.equipHand`，夹具注入真实
    config 与一份 `equipHand: true` 的配置各跑一遍。
  - `dump-matchpopups`：0.4 删了 `BATTLE_OVER_MS`；`ROUND_POPUP_MS` 1720→1700，`phasePopupOf` 时长 2630→2600。
  - `dump-matchbotrefresh`：0.4 的 `refreshValue` 多出 `coreGap/bandMain/bandRefreshGain/engineFor`，夹具补齐这些
    源码与 `ctx.owned`，pager / 盟约不可用用固定 false 的桩。
  - `dump-matchbotsell`：`export function` 前缀、`faKeeps/pagerKeeps/teammateBonds/mainCoreBond/engineFor`、
    `PLAN_UNIT_SHARE/ENGINE_BONUS/CORE_HIT`，并注入 `advisorPlan/planSells/planProtected/planUnitWeight`。
  - `dump-ui-effects`：0.4 删了 `bondStrip.js` 的 `bondBoardKey` → 整段退场（`BondStrip.cs` 归档到
    `forge-legacy/legacy-ui/`）。
- **C# 同步到 0.4**：`Sweep.EnemyGrade(key,v,levels)`；`HudLogic.TempInfo/TempReadyReason(priv,config)` 的
  equipHand 分支；`MatchPopups` 1700/2600、删 `BATTLE_OVER_MS`；`UiDevice` 删 `coarsePrimary`（`sp-rotatable`
  跟 `coarse`）；`FieldHost` 的 `HUD_REM` 补 `bondStripTop/bondArrowPx`、`hudBands` 的上边界取
  `max(bondsBottom, safeTop + max(rem·2.16, rem·1.36+44))`；`VersionKits9` 的国度把特性拆成
  `trait.install`（闪避）+ 顶层 `install`（S2 次数 / AMB-X 减速 / 技能钩子）；`OperatorVoice` 补
  `VOICE_LANG_NAMES`（0.4 模块常量，不再由 spec 注入）。
- **工具**：`parity.ps1` 删掉 22 个早已下线的 `dump-*`（`chat`/`fevermusic`/`modcomponents`/`hubui`…），
  现在 389 个工具全部存在，`-NoGen` 路径可跑通。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**（含 `parity.ps1 -NoGen`）；全量 409 个 dump 的 `audit-040` 复核只剩 `dump-diy` 的已知
按 `name` 配对假象（0 RUN-ERR）；`unity-view.ps1` ⇒ **UNITY VIEW OK**、`unity-play.ps1` ⇒
**UNITY PLAY OK hash=d4d2cf9a**（战斗行为未变）。

遗留：`reference/app` 是 `.gitignore` 的工作区副本，新环境需要放置 0.4 上游（含 `public/vendor`）；`public`
只镜像 `js`/`vendor`（页面资源不在对拍范围）；`forge/golden` 5 个夹具仍读外部 Forge 0.3.0 app。


### 第 725bi 批：末端假象与死代码清理（diy 基线命名 / 死错误码 / 面板发送面）

- **`dump-diy` 的配对假象**：夹具此前把 17 条 check 塞进同一个匿名条目，`audit-040` 按 `name` 配对时整段
  落成同一条 `undefined` 比较（total=17 diff=16）。改为 `addCheck(slot,pick,out)`，每条带
  `name: 'check-<i>:<slot>'` 并重生成 `reference/parity/diy.dump.json`（slots 4 / checks 17 / records 20 /
  rosters 7）；`audit-040 dump-diy` 现在 **diff=0**。
- **死错误码 `SEAT_CAP_TOO_SMALL`**：0.4 没有逐房座位上限（`room.setSeatCap` 一族在 725bf 已退场），
  `ErrText.cs` 删该行，`I18nParity.I18N_FORK_ERR` 保持 7 个 Forge 专属码；`tools/dump-i18n.mjs` 的
  `FORK_ERR` 同步收窄为同一份 7 个（去掉早已退场的 `CHAT_MODE` / `SEAT_CAP_TOO_SMALL` / `QUEUE_*`）。
- **面板发送面按 0.4 只读桥收口**：上游 `shared/plugins/ui.js` 是只读桥（"nothing here is a match intent"），
  面板不能发起任何引擎消息。`UiPanelDecls.PANEL_SEND_TYPES` 置空（保留空表与 `PanelSessionSend` 形状，
  宿主装配不变）；`PanelSessionSend.Send` 删掉 `room.appearance` 的 `picks` 合并与 `onAppearanceChanged`
  回调，签名收窄为 `(recKey, type, fields, hasSend, validateC2S, send, rejected)`。现在任何
  `session.send(...)` 都按 `CLIENT_SEND_NOT_ALLOWED` 拒绝，与 0.4 一致。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**；全量 `audit-040`（409 个 dump，排除 5 个外部 Forge app 夹具）**409 OK / 0 RUN-ERR**，
其中 397 个有比较行且 **diff=0 / missing=0**（`dump-diy` 也 diff=0），另 12 个工具的基线不是
`items/checks` 形状（audit 只跳过比较，C# parity 仍覆盖）；audit 自写的
`battlerun.expected.json` / `battlewaves.expected.json` 无差异；`unity-view.ps1` ⇒ **UNITY VIEW OK**
(`PORT-VIEW OK tiles=399 markers=3`)、`unity-play.ps1` ⇒ **UNITY PLAY OK hash=d4d2cf9a**。

遗留：`WorkshopDecls.CLIENT_PANEL_SLOTS`（Forge 列表，含 `screen.room.chat`）与
`PanelSessionWrites.SetAvatar` 的 `room.appearance` 广播仍在（Forge 面板运行时面，待按 0.4
`shared/plugins/*` 整体重评时清）；`loadoutSync` 的 store 接线；act3 数据仍由 `--app` 读。

### 第 725bj 批：`shared/plugins/skillSpec.js` 直接基线（0.4 插件面最后一处无对拍模块）

扫描 0.4 `shared/plugins/*.js` 与 `tools/*.mjs` 的引用关系，只有 `skillSpec.js` 没有任何夹具直接读它
（其余模块由 records / validate / recordsSchema 等夹具间接覆盖）。这批把它补成显式基线，并因此抓到一个
真实的 JS 语义差异。

- **新夹具** `tools/dump-skillspec.mjs` → `reference/parity/skillspec.dump.json`：
  - 常量整份：`MOD_KEYS`（47）、`FLAG_KEYS`（34）、`TRIGGER_RULES`（13）、`GRID_SCHEMA`、`MODS_SCHEMA`、
    `SKILL_SPEC_SCHEMA`（含内嵌的 trigger / targeting / attack 子模式）。
  - `matchesSchema` 边界矩阵 82 例（grid 长度/整数/±64、mods 闭键/±1e9/字符串、flags 布尔、trigger
    字符串与对象两形、targeting 的 maxTargets 1..100/priority/rangeExtend、attack 的 chain/heal/
    onHitStatus/projectile、skillSpec 的 kind 必填与 additionalProperties）。
  - `validateSkillSpec` 12 例（null/数组/字符串、坏 kind、越界数字、未知键、嵌套坏 attack、`__proto__` /
    `constructor` 原型键），输出含 `jsonProblems` 的完整 problem 列表。
  - 解释器自身分支 29 例（合成模式）：`type` 为 string 的 `minLength`/`maxLength`/`pattern`（含 `$` 与
    末尾换行）、null / boolean / integer 的取整与上下界、`minProperties`、`additionalProperties` 真/假、
    `required`、`anyOf`、空模式、数组 `minItems`/`maxItems`；`matchesSchema` 的每条分支都被钉住。
- **新对拍** `src/Stronghold.Sim.Parity/SkillSpecParity.cs`（`Program.cs` 注册，`parity.ps1` 生成）。
- **修真实差异**：JS 的 `matchesSchema` 在 `additionalProperties:false` 分支用的是 `s.properties?.[k]`，
  `k` 为 `__proto__` / `constructor` / `toString` 等名字时会命中原型链上的函数（真值），随后
  `matchesSchema(v[k], fn)` 因对方没有 `type` 而恒为 true —— 这些键被**放行**（`jsonProblems` 仍点名
  prototype 键）。C# 之前更严格，额外报了一条 `PLUGIN_SKILL_SPEC`。`PluginSkillSpec.MatchesSchema` 增
  `JS_OBJECT_PROTO` 集合照搬这一行为（12 个 `Object.prototype` 自有属性名）。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**（`skill spec: 1 项`，82 + 29 + 12 例全过）；`audit-040 dump-skillspec` **diff=0 / missing=0**；
`unity-view.ps1` ⇒ **UNITY VIEW OK**（`tiles=399 markers=3`）、`unity-play.ps1` ⇒ **UNITY PLAY OK
hash=d4d2cf9a**；真实 v0.4.0 app 冒烟：`smoke-plugins` **43/43 PASS**、`smoke-room-plugins`
**14/14 PASS**。

遗留同 725bi：`WorkshopDecls.CLIENT_PANEL_SLOTS` / `PanelSessionWrites.SetAvatar` 的 Forge 面板面、
`loadoutSync` store 接线、act3 数据由 `--app` 读。

### 第 725bk 批：`session.setAvatar` 不再广播 `room.appearance`

0.4 没有 `room.appearance`（外观走 `room.skins`），725bf 起服务端入口闸也会把它按 `unknown type` 拒掉。
`PanelSessionWrites.SetAvatar` 仍保留 `validateAppearance / hasNetSend / sendAppearance` 三参并构造
`{t:"room.appearance", ...}` 广播 —— 这条消息发出去只会被拒。

- `SetAvatar(recKey, rawSrc, hasStoreSet, setAvatar, saveAvatarPref, rejected)`：删掉协议再判与广播，
  保留头像形状清洗（`CLIENT_SESSION_BAD_AVATAR`）、无 store 拒绝（`CLIENT_SESSION_AVATAR_UNAVAILABLE`）、
  写 `me.avatar` 与偏好落盘。现在 `src/` 里已无任何活的 `room.appearance` 字符串（只剩两处注释说明）。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；
全量 **PARITY OK**（含新增的 `skill spec: 1 项`）。

遗留：`WorkshopDecls.CLIENT_PANEL_SLOTS` 仍是 Forge 面板槽位表（含已无界面的 `screen.room.chat`），
待按 0.4 `shared/plugins/*` 整体重评；`loadoutSync` store 接线；act3 数据由 `--app` 读。

### 第 725bl 批：插件按类字节上限（cosmetic 512 MiB）+ `PLUGIN_MAX_BYTES`

0.4 `shared/plugins/manifest.js` 的 `pluginByteLimit(cls)`：class 自带 `bytes` 就用它，否则回落
`PLUGIN_LIMITS.pluginBytes`（200 MiB）；`PLUGIN_MAX_BYTES` 取所有类的最大值（cosmetic 512 MiB，zip / 上传在
知道 class 之前用它）。C# 有多个点仍固定 200 MiB，cosmetic 包会被提前拒掉。

- **Sim**：`Manifests` 新增 `PluginByteLimit(cls)` 与 `PLUGIN_MAX_BYTES`；`CheckPluginFiles` 的目录总量上限
  改按 class（cosmetic 512 / 其余 200）；`Catalog` 的条目 `bytes` 上界改用 `PLUGIN_MAX_BYTES`（去魔法数）；
  `ForgeImport` / `ForgeImport.Dir` 的 zip 原始上限、单文件、合计、目录导入都改用 `PLUGIN_MAX_BYTES`。
- **Server**：`PluginInstall.InstallMaxBytes` = `PLUGIN_MAX_BYTES`（200→512 MiB）；`StudioFiles` 新增
  `StudioByteLimit(dir, incoming)`（缺清单 512 / 解析失败默认类 / 否则按 class），`Write` 的总量检查改用它；
  `StudioCandidates.Limits` 同样改用 `StudioByteLimit` 并带 `max`；`StudioForge.ForgeUpload` 的 zip / files 上传
  用 `PLUGIN_MAX_BYTES`，提示文案 MB 动态；`ZipWrite.ZipPlugin` 按清单 `class` 取 `PluginByteLimit`。
- **新对拍**：`tools/dump-pluginlimits.mjs` + `reference/parity/pluginlimits.dump.json` +
  `PluginLimitsParity.cs`：8 个 class 的 `pluginByteLimit`，以及 8 组 `checkPluginFiles`（cosmetic 300 / 512 /
  512+1 MiB、content 与 ui 200 / 200+1、未知 class 300、lang 300），边界 `>` 与回退都被钉住。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**（`plugin limits pure: 1 项`）；`audit-040 dump-pluginlimits` **diff=0**；插件相关 dump
（manifest / index / catalog / packs / errors / settings / tag / panel / framehost）全部 diff=0；真实 v0.4.0 app：
`smoke-studio-zip` **10/10 PASS**、`smoke-studio-plugin-files` **20/20 PASS**、
`smoke-studio-catalog-install` **30/30 PASS**；`unity-view.ps1` ⇒ **UNITY VIEW OK**（`tiles=399 markers=3`）。

遗留：`smoke-studio-put-files` 依赖 `public/assets/local/spine/...` 的真实立绘，裸 0.4 包没有这些素材，无法在
0.4 app 上直接跑（夹具素材依赖，不是代码差异）。

### 第 725bm 批：`pluginSupportsVersion` / `validPluginVersions` / `appCompatible` 直接对拍

`manifest.js` 的版本面此前只有 `AppVersionMatches` 有对拍（`dump-manifest`），三个包装函数没有直接被钉住。
扩展到 725bl 的 `pluginlimits` 夹具：

- `appCompatible` 11 例（`>=0.4.0 <0.5.0`、`>=0.3.0 <0.4.0` 经 `APP_ALSO_RUNS` 的 0.3.9999、`0.3.x`、`^0.3.1`、
  `>=0.5.0`、`*`、`0.4.x`@0.4.1、`>=0.3.0 <0.4.0`@0.5.0 / @0.3.5、`x`、空串）。
- `validPluginVersions` 7 例（单/多/空/重复/未知 id、字符串、null）。
- `pluginSupportsVersion` 8 例（lang/ui 恒 true；content/script/trusted 的 `versions` 缺省、空列表、命中与未命中；
  显式版本参数）。

`PluginLimitsParity.cs` 同步计算 `compat` / `versions` / `supports` 三段。验证：双工程 0 错误；全量
**PARITY OK**（`plugin limits pure: 1 项`，8 + 8 + 11 + 7 + 8 全过）；`audit-040 dump-pluginlimits` **diff=0**。
全量 `audit-040`（411 个 dump，排除 5 个外部 Forge app 夹具）**411 OK / 0 RUN-ERR**，所有比较行
**diff=0 / missing=0**；真实 v0.4.0 app 的 `smoke-studio.mjs` **69/69 PASS**（info 的 local/watching、
未移植路由 404、HEAD 等）。另跑**规范入口** `tools/parity.ps1`（含全部 dump 重生成 + C# 比较）
退出 0 并打印 **PARITY OK**；重生成后再做一次全量 `audit-040` 仍是 **411 OK / 0 差异**（基线自洽）。

### 第 725bo 批：旧面板宿主运行时的归档（0.4 已删 `extensions.js`）

0.4 用 `shared/plugins/ui.js` 的 UI 插件协议取代了 `public/js/ui/extensions.js` 的旧面板宿主；此前只归档了
对拍，运行时 `Panel*` 一直留在 `src/`（README 记的是「Forge 工坊、Unity 宿主在用」）。

- **依赖检查**：对 `src/Stronghold.Sim/Sim` 下 `Panel*.cs`（不含 `Panel.cs`）与 `UiPanelDecls.cs` 共 27 个文件，
  用脚本扫描 `src` + `unity` 全部 `.cs` 的类型引用：除了这 27 个文件互相引用之外，**外部引用为 0**；
  没有 `Type.GetType` / `Activator` / `Assembly.Load` 之类的动态入口（唯一的 `Activator` 在原生 mod 的
  `ISimMod`，与此无关）。
- **归档**：27 个文件移到 `forge-legacy/legacy-ui/src/Stronghold.Sim/Sim/`（`PanelApply` / `PanelContext` /
  `PanelDataCloud` / `PanelDispose` / `PanelDom` / `PanelFlush` / `PanelFlushLoop` / `PanelFlushScheduler` /
  `PanelHostShell` / `PanelMountPlan` / `PanelMounts` / `PanelNormalize` / `PanelProviders` / `PanelReads` /
  `PanelRegistry` / `PanelScreen*` / `PanelSessionSend` / `PanelSessionWrites` / `PanelStyles` / `PanelTheme` /
  `PanelWraps` + `UiPanelDecls`）。`Panel.cs`（`gameLogic/panel.js` 的纯逻辑，`UiPanelParity` 仍在用）留在
  `src/`。`forge-legacy/README.md` 的「运行时 Panel* 仍留在 src」一句同步改写。
- 0.4 的插件面仍由 `Sim/Ui.cs` + `Ui/Subset` + `PluginFrameHost` 承担（`UiParity` / `Ui2Parity` /
  `PluginFrameHostParity` 覆盖）。

验证：`dotnet build src\Stronghold.Sim.Parity -c Release` / `src\Stronghold.Server -c Debug` 0 错误；全量
**PARITY OK**；`unity-view.ps1` ⇒ **UNITY VIEW OK**（`tiles=399 markers=3`）。审计基线由 JS 侧的 0.4 生成，
不受 C# 运行时归档影响。

### 第 726 批：上游 0.4.1 合入（v0.4.0 → v0.4.1）

上游 tag `v0.4.1`（https://github.com/sganggs/Stronghold-Protocol/releases/tag/v0.4.1）整体合入端口：
`reference/app/{server,shared,public/js,data}` 镜像 0.4.1（`data` 保留 0.4.0 的 local-assets 等素材目录），
`tools/*.mjs` 的默认上游版本串改为 0.4.1，C# 版本号（`Program.cs` / `Constants.App.cs` / `Manifests.cs` /
`ShowTagsParity`）同步 0.4.1；6 个因 0.4.1 改动跑不起来的夹具已改（`dump-matchbossfinish` / `dump-matchbotcard` /
`dump-matchbotsell` / `dump-matchplatformflow` / `dump-matchplayerpieces` / `dump-shopbar`），基线由 0.4.1 JS 重建。

C# 侧按 0.4.1 代码逐项更新（对拍驱动）：

- **内容**：11 个 kit 文件新增「默认技能再登记一个技能键」（estell / ghost / gravel / skadi / fartth / billro /
  demkni / dusk / svash2 / f12yin / pasngr）；`enemy_9021_acduml(_2)` 新增「HP < 50% 获得物理 / 法术闪避」tick；
  `ENEMY_FX_BINDINGS` 补 `bombard` / `achuntHit` / `lfkghtHit` 等 0.4.1 绑定；`FX_KINDS` 新增 saltCannon /
  turdusCamou / varkisShield / fxHit / mantraHop / skadiWard / gvialBleed / philaeRage / amiyaHeal / aphris* /
  asclnDread 等（多数 `a: 'none'`），`heatwave` 改为 `lanes` 原型并新增 `VfxLanes`（`heatwaveLanes`）。
- **机器人**：注册 `external` 策略（开发检出语义，顺序 legacy → external → ioleta → adaptive → ioleta-adaptive）；
  `bossLayerGainsEnabled` / `regulationLayers` / `fusedItemIds` 接进 `IMatchGameData`。
- **对局**：商店 `refreshSeq` / `specialRefresh` / `specialRefreshArmed`（含测试商店、指挥刷新的 `skipBondRefresh`）；
  报价 `due` + `lapseOffers`（prep 期限作废）、`tempBlocksReady`（规程可带溢出就绪）；`boardOps`（m.private 与
  `g.peek` / `m.peek` 名册通道，含 `MatchPeek` 的订阅 / 差分 / 掉线遗忘）；`tempLayers` 过 SETTLE 保留到下一次 prep
  开头再转换（`applyTempLayers` / `commitBattleLayerGains`，boss / hidden 同守门）；`resolveTemp` 先于 `onPrepEnd`；
  规程 noStack 盟约在层数视图 / 收益 / 驱逐处一律 0；召唤物移动改为「最终非法才退回」（删 `_liftTokensOf`，
  `_liftOutOfRange` 增加地块类别判定）；`garrisonTags` / `showTag`（`MatchShowTags`）进 m.private / m.field /
  battleInput；观战放开 boss / hidden 跨组与「作战中查看队友」（`watchTarget` / `observeTarget` / `resumedWatch`）；
  `b.snap` 的 spec 对非本场玩家按观战 spec。
- **服务端**：`plugins.preview`（回 `{ content, policy }`，占用 heavy 桶）、`room.create` 可选 `plugins`、
  `SP_MAX_SPECTATORS`（1–8，默认 2；`room.state.maxSpectators` 仅在非默认时带）。
- **表现 / UI**：`HUD_REM.bondStrip*` → 1 / 1.98、`DOCK_REM` 同步；`DEVICE_BOX.cannon`（`cnnon` → 炮台）；
  `ZONE_ALPHA` 0.6 / 0.4 + `ZONE_EDGE`；`TILEKEY_GLYPH.tile_acempty`、`BENCH_UNIT` / `BENCH_ITEM`；结算框
  「完美作战！」；设置新增 `arknightsCursor` / `classicUi` / `watchDuringBattle` / `shopSkillIcon` /
  `shopMarkStandIn` / `shopMarkProgress` / `shopFoldRewardHint`；`mergeHint` 在 0.4.1 的 dump 里不注入棋表；
  `tileScreen` 有投影但返回 null 时不再回落调试相机。

验证：`Stronghold.Sim.Parity` / `Stronghold.Server` **0 错误**；全量 **PARITY OK**；全量 `audit-040`
（411 个 dump，排除 5 个外部 Forge app 夹具）**411 OK / 0 RUN-ERR / 399 diff=0**（其余 12 个核心 dump 由 C# 对拍覆盖，
同为 0 差异）；`unity-view.ps1` ⇒ **UNITY VIEW OK**（`tiles=399 markers=3`）、`unity-play.ps1` ⇒ **UNITY PLAY OK**
（`hash=d4d2cf9a ticks=961 markers=7`）。

## Unity 端产品 UI：WebView 原样托管（2026-12-06）

- 产品入口场景改为 `unity/Port/Assets/Port/Scenes/PortWebView.unity`：`PortWebViewPoC` 加载 Web 端页面，
  标题/大厅/房间/战斗/HUD 全部由 Web 前端承载；`Port.unity` / `PortUgui.unity` 保留为开发回退与 Sim 冒烟，
  在 Build Settings 中禁用。
- 运行：先 `play.cmd -Port 3100` 启动 `Stronghold.Server`，再进 `PortWebView`。
  地址优先级 `--sp-web-url=` > `SP_WEB_URL` > Inspector `url` > `http://127.0.0.1:3100/`。
- 原生 UI（`PortMetaUi` / `PortMetaUgui` / `PortHud` / `PortBattleHost`）不再作为产品路径，仅开发/冒烟使用。
- 已知限制：C# 服务端的工坊/插件/内容集尚未支持（见上文「未完成」第 2 条），`ave-mujica` 内容与
  Fever 面板暂不可用；这与 UI 切换相互独立。
