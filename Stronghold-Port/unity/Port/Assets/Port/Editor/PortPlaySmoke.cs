// unity/Port/Assets/Port/Editor/PortPlaySmoke.cs
//
// 运行时宿主冒烟：在编辑器里直接构建 PortBattleHost（与 Play 模式同一个 Start/Tick 路径），
// 用不同的墙钟步长与倍速把整场跑完，断言 resultDigest 仍与 Node 完全一致（步进序列不随帧率变化）。
//
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port \
//     -executeMethod Stronghold.Port.Editor.PortPlaySmoke.Run
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortPlaySmoke
    {
        const string EXPECTED = "reference/parity/battlewaves.expected.json";

        public static void Run()
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                var wantHash = ExpectedHash(Path.Combine(root, EXPECTED));
                // 版本数据（SP_DATA_VERSION）下战斗结果与该版本的波次一致，但不再等于默认版本的基线 hash。
                var versioned = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SP_DATA_VERSION"));
                void CheckHash(string got, string what)
                    => Check(versioned || got == wantHash, what + (versioned ? " (version data)" : ""));

                // 工坊包装载：临时塞一个只有 chess.json 的包，走 normalize + applyWorkshop 全链路
                var packDir = Path.Combine(PortWorkshop.WorkshopDir, "smoke_pack");
                var depDir = Path.Combine(PortWorkshop.WorkshopDir, "smoke_dep");
                try
                {
                    Directory.CreateDirectory(packDir);
                    File.WriteAllText(Path.Combine(packDir, "pack.json"),
                        "{\"id\":\"smoke_pack\",\"name\":\"Smoke\",\"version\":\"1.0.0\",\"content\":[\"chess\"]}");
                    File.WriteAllText(Path.Combine(packDir, "chess.json"),
                        "{\"chess_smoke_test\":{\"chessId\":\"chess_smoke_test\",\"name\":\"Smoke\",\"tier\":1}}");
                    // 第二个包依赖一个不存在的包：必须被 adjudicatePackGraph 点名拒绝
                    Directory.CreateDirectory(depDir);
                    File.WriteAllText(Path.Combine(depDir, "pack.json"),
                        "{\"id\":\"smoke_dep\",\"name\":\"SmokeDep\",\"version\":\"1.0.0\",\"content\":[\"chess\"],"
                        + "\"dependencies\":[{\"id\":\"missing_pack\"}]}");
                    File.WriteAllText(Path.Combine(depDir, "chess.json"),
                        "{\"chess_dep_test\":{\"chessId\":\"chess_dep_test\",\"name\":\"Dep\",\"tier\":1}}");
                    var loaded = PortWorkshop.LoadAndApply(PortData.LoadStreaming());
                    Check(loaded.Ids.IndexOf("smoke_pack") >= 0, "workshop pack loaded");
                    Check(loaded.Ids.IndexOf("smoke_dep") < 0, "dependent pack refused");
                    Check(loaded.Data.TryGetValue("chess", out var chessObj)
                        && chessObj is Dictionary<string, object> chessMerged
                        && chessMerged.ContainsKey("chess_smoke_test")
                        && !chessMerged.ContainsKey("chess_dep_test"), "workshop record merged");
                    Check(loaded.Errors.Count == 1 && Equals(KitShared.Get(loaded.Errors[0], "code"), "PACK_REFUSED"),
                        "workshop refused error (" + loaded.Errors.Count + ")");

                    // 走真实宿主：Start 自己装载目录里的包，HUD 也要报出来
                    var goWs = new GameObject("PortWorkshopHost");
                    var wsHost = goWs.AddComponent<PortBattleHost>();
                    wsHost.Start();
                    Check(wsHost.WorkshopIds.IndexOf("smoke_pack") >= 0, "host workshop ids");
                    Check(wsHost.WorkshopPacks.Count == 1 && wsHost.WorkshopErrors.Count == 1,
                        "host workshop packs (" + wsHost.WorkshopPacks.Count + "/" + wsHost.WorkshopErrors.Count + ")");
                    Check(wsHost.Tables.TryGetValue("chess", out var hostChess)
                        && hostChess is Dictionary<string, object> hostMerged
                        && hostMerged.ContainsKey("chess_smoke_test"), "host workshop record merged");
                    var wsHud = goWs.GetComponent<PortHud>();
                    Check(wsHud != null && wsHud.Summary().Contains("ws=1") && wsHud.Summary().Contains("wsErr=1"),
                        "hud workshop line");
                    UnityEngine.Object.DestroyImmediate(goWs);
                }
                finally
                {
                    if (Directory.Exists(packDir)) Directory.Delete(packDir, true);
                    if (Directory.Exists(depDir)) Directory.Delete(depDir, true);
                }
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                var go = new GameObject("PortBattle");
                var host = go.AddComponent<PortBattleHost>();
                host.prepMode = false;   // 这一批断言的是自动开战（准备阶段另有用例）
                host.Start();
                Check(host.TileCount > 0, "board tiles");
                Check(host.SpecSource == "demo", "spec source (" + host.SpecSource + ")");
                Check(host.CurrentSpec != null && Equals(KitShared.Get(host.CurrentSpec, "v"), 1.0), "battle spec version");
                var spec = host.CurrentSpec;
                var specStageId = Convert.ToString(KitShared.Get(spec, "stageId"));
                var specStages = (Dictionary<string, object>)host.Tables["stages"];
                Check(!string.IsNullOrEmpty(specStageId) && specStages.ContainsKey(specStageId), "spec stageId");
                Check(host.Fx != null && host.Fx.Sim != null, "fx sim attached at start");
                var hud = go.GetComponent<PortHud>();
                Check(hud != null, "hud attached");
                Check(hud.Summary().StartsWith("t=0.0"), "hud summary at start (" + hud.Summary() + ")");
                Check(hud.Summary().Contains("dp=") && hud.Summary().Contains("foes=")
                    && hud.Summary().Contains("ops="), "hud battle stats (" + hud.Summary() + ")");

                // 战斗计量（移植的 battle/metrics.js）：开打前挂上，结束时逐项对账
                var metrics = CombatMetrics.Track(host.Battle);
                int maxSprites = RunToEnd(host, 0.5);
                var battle = host.Battle;
                Check(battle.finished, "battle finished");
                var metricSnap = metrics.Read();
                var metricRows = (List<object>)metricSnap["rows"];
                Check(metricRows.Count > 0 && (double)metricSnap["seconds"] > 0, "metrics rows/seconds");
                Check(((List<object>)metricSnap["owners"]).Contains("p1"), "metrics owners");
                double metricDamage = 0, metricHealing = 0, statDamage = 0, statHealing = 0;
                foreach (var rowRaw in metricRows)
                {
                    var row = (Dictionary<string, object>)rowRaw;
                    metricDamage += (double)row["damage"];
                    metricHealing += (double)row["healing"];
                    double byType = 0;
                    foreach (var t in CombatMetrics.DAMAGE_TYPES)
                        byType += (double)((Dictionary<string, object>)row["types"])[t];
                    Check(Math.Abs(byType - (double)row["damage"]) < 1e-6, "metrics type buckets");
                }
                foreach (var u in battle.allyUnits) { statDamage += u.stats.dmg; statHealing += u.stats.heal; }
                Check(Math.Abs(metricDamage - statDamage) < 1e-6,
                    "metrics damage (" + metricDamage + " vs " + statDamage + ")");
                Check(Math.Abs(metricHealing - statHealing) < 1e-6,
                    "metrics healing (" + metricHealing + " vs " + statHealing + ")");
                // 关掉之后不再累加，已记下的行仍可读
                metrics.Stop();
                var metricAfterStop = metrics.Read();
                double stopDamage = 0;
                foreach (var rowRaw in (List<object>)metricAfterStop["rows"])
                    stopDamage += (double)((Dictionary<string, object>)rowRaw)["damage"];
                Check(Math.Abs(stopDamage - metricDamage) < 1e-6, "metrics stop freezes");
                // combineCombat：同一份快照按玩家过滤/合并
                var combined = CombatMetrics.Combine(new List<object> { metricSnap }, "p1");
                Check(Math.Abs((double)combined["damage"] - metricDamage) < 1e-6, "metrics combine p1");
                var combinedAll = CombatMetrics.Combine(new List<object> { metricSnap });
                Check(Math.Abs((double)combinedAll["damage"] - metricDamage) < 1e-6
                    && ((List<object>)combinedAll["rows"]).Count >= ((List<object>)combined["rows"]).Count,
                    "metrics combine all");
                var digest = Spec.ResultDigest(battle.Result());
                CheckHash(Convert.ToString(KitShared.Get(digest, "hash")), "digest.hash (speed 1)");
                Check(host.Result != null, "result captured");
                CheckHash(host.ResultHash, "result digest (" + host.ResultHash + ")");
                Check(hud.ResultLines().Length >= 3, "result panel lines (" + hud.ResultLines().Length + ")");
                Check(hud.Summary().Contains("hash="), "hud result hash (" + hud.Summary() + ")");
                Check(hud.Summary().Contains("[cleared]"), "hud summary at end (" + hud.Summary() + ")");
                Check(hud.Summary().Contains("foes=0"), "hud enemies cleared (" + hud.Summary() + ")");
                Check(host.Fx != null, "fx attached");
                Check(host.Fx.DmgCount > 0, "damage floaters (" + host.Fx.DmgCount + ")");
                Check(host.Fx.AttackCount > 0, "attack beams (" + host.Fx.AttackCount + ")");
                Check(host.Fx.BirthSpawns > 0, "official deploy effects (" + host.Fx.BirthSpawns + ")");
                Check(maxSprites > 0, "fx drawn (" + maxSprites + ")");
                Check(host.FxIndex != null && host.FxIndex.Available,
                    "fx index loaded (" + (host.FxIndex != null ? host.FxIndex.UnitCount : 0) + ")");
                // 索引取键（固定数据）：施放 / 命中 / combat 回退 / generic / 死亡 / 部署
                var fxIdx = host.FxIndex;
                Check(fxIdx.AttackKey("char_199_yak", false) == "yak_attack_start", "fx index yak cast");
                Check(fxIdx.AttackKey("char_199_yak", true) == "yak_attack_01_end", "fx index yak hit");
                Check(fxIdx.AttackKey("char_498_inside", false) == "inside_attack_01_start_front", "fx index inside cast");
                Check(fxIdx.AttackKey("enemy_1001_bigbo", true) == "bigbo_attack_01_hit", "fx index combat fallback");
                // 远程攻击的 attack 没有 hit 行；被阻挡时切到 combat（近战 blow）
                Check(fxIdx.AttackKey("char_140_whitew", true) == null, "fx index ranged hit none");
                Check(fxIdx.AttackKey("char_140_whitew", true, true) == "whitew_attack_01_hit", "fx index blocked combat row");
                // 行的一次性标记：普攻施放是 oneshot，bigbo 的 combat 施放是循环行（要定时停）
                Check(fxIdx.AttackRow("char_199_yak", false)?.oneshot == true, "fx index yak cast oneshot");
                Check(fxIdx.AttackRow("enemy_1001_bigbo", false, true)?.oneshot == false, "fx index bigbo looping cast");
                // 打在目标身上的行（castTarget / inputTarget）：dusk 有两条 inputTarget（一次性 + 循环）
                var duskRows = fxIdx.TargetRows("char_2015_dusk");
                Check(duskRows.Count == 2
                    && duskRows[0].key == "dusk_attack_01_hit" && duskRows[0].oneshot
                    && duskRows[1].key == "dusk_attack_01_hit_02" && !duskRows[1].oneshot,
                    "fx index target rows (" + duskRows.Count + ")");
                Check(fxIdx.TargetRows("char_199_yak").Count == 0, "fx index no target rows");
                // 多行攻击：humus 两条 cast、excu 两条 hit 全播
                var humusCast = fxIdx.AttackRows("char_491_humus", false);
                Check(humusCast.Count == 2 && humusCast[0].key == "humus_attack_range_01"
                    && humusCast[1].key == "humus_attack_start_01", "fx index multi cast rows");
                var excuHit = fxIdx.AttackRows("char_279_excu", true);
                Check(excuHit.Count == 2 && excuHit[0].key == "excu_attack_01_hit"
                    && excuHit[1].key == "excu_attack_02_hit", "fx index multi hit rows");
                // 方向行按朝向取槽（directionType 3：UP 0 / RIGHT 1 / DOWN 2 / LEFT 3）
                Check(fxIdx.AttackRows("char_4137_udflow", false, false, "UP")[0].key == "udflow_attack_01_start_01_up"
                    && fxIdx.AttackRows("char_4137_udflow", false, false, "DOWN")[0].key == "udflow_attack_01_start_01_down"
                    && fxIdx.AttackRows("char_4137_udflow", false, false, "RIGHT")[0].key == "udflow_attack_01_start_01",
                    "fx index directional slots");
                // onlyOnce：gravel 从第二次攻击起不再播
                Check(fxIdx.AttackRows("char_237_gravel", false, false, null, 0).Count == 1
                    && fxIdx.AttackRows("char_237_gravel", false, false, null, 1).Count == 0,
                    "fx index onlyOnce row");
                // 四方向朝向标记（aroma 第一条施放行带 useFourDirectionalFace，按 UP 取 up 变体）
                var aromaCast = fxIdx.AttackRows("char_446_aroma", false, false, "UP");
                Check(aromaCast.Count == 2 && aromaCast[0].fourFace && aromaCast[0].key == "aroma_attack_start_up_01"
                    && !aromaCast[1].fourFace, "fx index four face flag");
                Check(fxIdx.GenericHit("arts", false) == "common_magic_hit_01", "fx index arts hit");
                Check(fxIdx.GenericHit("phys", true) == "common_enemy_hit_01", "fx index enemy hit");
                Check(fxIdx.GenericHit("heal", false) == "common_heal_hit_01", "fx index heal hit");
                Check(fxIdx.DieKey(null, true) == "common_enemy_die_01", "fx index enemy die");
                Check(fxIdx.BirthKey("char_498_inside") == "common_char_birth_01", "fx index birth");
                // 状态循环（generic.status：sim 的状态名 → 循环 prefab）
                Check(fxIdx.StatusKey("stun") == "buff_stun", "fx index status stun");
                Check(fxIdx.StatusKey("freeze") == "buff_autochess_frozen", "fx index status freeze");
                Check(fxIdx.StatusKey("artsFragile") == "buff_ fragile_01", "fx index status artsFragile");
                Check(fxIdx.StatusKey("noSuchStatus") == null, "fx index status missing");
                // 模式：技能切到的模式、无映射时的 S<n> 方向分身、Default 回落
                string ModeName(Dictionary<string, object> m) => m != null && m.TryGetValue("name", out var nv) ? nv as string : null;
                Check(fxIdx.SkillModeName("char_498_inside", "skchr_inside_2") == "S2", "fx index skill mode name");
                Check(fxIdx.SkillModeName("char_498_inside", "skchr_inside_1") == "S1", "fx index skill mode S1");
                Check(ModeName(fxIdx.Mode("char_498_inside", "RIGHT", true, "skchr_inside_2", 1, null)) == "S2",
                    "fx index mode by skill");
                Check(ModeName(fxIdx.Mode("char_431_ashlok", "DOWN", true, "skchr_ashlok_2", 2, null)) == "S2(D)",
                    "fx index mode facing down");
                Check(ModeName(fxIdx.Mode("char_431_ashlok", "UP", true, "skchr_ashlok_2", 2, null)) == "S2(U)",
                    "fx index mode facing up");
                Check(ModeName(fxIdx.Mode("char_431_ashlok", "RIGHT", true, "skchr_ashlok_2", 2, null)) == "S2(LR)",
                    "fx index mode facing lr");
                Check(ModeName(fxIdx.Mode("char_431_ashlok", "DOWN", false, null, 0, null)) == "Default",
                    "fx index mode default fallback");
                // 出生天赋（talents 的 when=deploy）：nearl2 有一次性出生行；敌方的 AppearSyncedTalent 只有循环行（不播）
                Check(fxIdx.Document != null, "fx index document");
                var nearlBirth = fxIdx.DeployTalentKeys("char_1014_nearl2", "RIGHT", null);
                Check(nearlBirth.Count == 1 && nearlBirth[0] == "nearl2_birth_01_start",
                    "fx index deploy talent rows (" + string.Join(",", nearlBirth) + ")");
                Check(fxIdx.DeployTalentKeys("enemy_10028_vtswd", "RIGHT", null).Count == 0,
                    "fx index deploy talent loops only");
                // FollowDirection 的朝向规则（rotateType 1：朝左翻面，朝右不翻）
                Check(PortFxOfficialView.OrientOf(1, false, -1, false, 0, 0, 0, 0, false, false, 0, true).mirror,
                    "orient flips to the left");
                Check(!PortFxOfficialView.OrientOf(1, false, -1, false, 0, 0, 0, 0, false, false, 0, false).mirror,
                    "orient keeps the right");
                Check(host.Fx.OfficialSpawns > 0, "official fx requested (" + host.Fx.OfficialSpawns + ")");
                Check(host.OfficialFx != null && host.OfficialFx.Spawned > 0,
                    "official fx spawned (" + (host.OfficialFx != null ? host.OfficialFx.Spawned : 0) + ")");
                Check(host.OfficialFx.index != null && host.OfficialFx.index.Skin("char_498_inside") != null,
                    "official fx skin index");
                Check(host.Fx.ProjectileShots > 0, "official projectiles fired (" + host.Fx.ProjectileShots + ")");
                Check(host.Fx.ProjectileHits > 0, "official projectiles arrived (" + host.Fx.ProjectileHits + ")");
                Check(host.Fx.ProceduralSuppressed > 0,
                    "procedural shots suppressed (" + host.Fx.ProceduralSuppressed + ")");
                // 连锁弹的闪电线键（ChainLightningEffectBehaviour 的 _mainEffect）
                Check(fxIdx.ProjectileChain("projectile_leizi") == "leizi_attack_02_line", "fx index chain line key");
                // 鱼叉弹的绳索键（HarpoonRenderer 的 _mainEffect）
                Check(fxIdx.ProjectileRope("projectile_slchan_s1") == "slchan_skill_01_line", "fx index rope key");
                Check(fxIdx.ProjectileRope("projectile_leizi") == null, "fx index no rope");
                Check(host.Buffer != null && host.Buffer.Size > 0, "snapshot buffer");
                Check(host.SampleCount > 0, "interp samples");
                Check(host.PathTiles > 0, "stage groundPaths");
                Check(host.DeployTiles > 0, "stage deployTiles");

                foreach (var u in battle.units)
                {
                    var marker = host.Markers[u.id];
                    if (!u.alive || !u.deployed) continue;
                    var want = host.use3D
                        ? PortCameraRig.WorldOf(u.x, u.y, host.UnitZOf(u.id))
                        : new Vector3((float)u.x, (float)u.y, -1f);
                    if (host.TrySample(u.id, out var s))
                        want = host.use3D
                            ? PortCameraRig.WorldOf(s.x, s.y, host.UnitZOf(u.id))
                            : new Vector3((float)s.x, (float)s.y, -1f);
                    Check((marker.transform.position - want).sqrMagnitude < 1e-8, "marker position " + u.id);
                    Check(marker.activeSelf, "marker active " + u.id);
                    var fill = marker.transform.Find("hpfill");
                    Check(fill != null && fill.localScale.x > 0f, "hp bar " + u.id);
                    Check(marker.transform.Find("shfill") != null, "shield bar " + u.id);
                    Check(marker.transform.Find("hpghost") != null, "hp ghost bar " + u.id);
                }

                // 攻击片段的节奏规划（render/spine.js 的 `attack()` / `windUpPlan`）：
                // 干员从打击帧起播、按 loopDur/interval 压/拉；敌人整遍播（节奏比片段短才加速）
                var planOp = PortSpine.PlanAttack(1.8f, 1.167f, 1.2f, false, false);
                Check(!planOp.whole && Math.Abs(planOp.start - 1.167f) < 1e-4, "attack plan op start");
                Check(Math.Abs(planOp.ts - 1.5f) < 1e-4, "attack plan op ts (" + planOp.ts + ")");
                Check(Math.Abs(planOp.window - (1.8f - 1.167f) / 1.5f) < 1e-4,
                    "attack plan op window (" + planOp.window + ")");
                var planEnemy = PortSpine.PlanAttack(1.8f, 0.9f, 3.0f, true, false);
                Check(planEnemy.whole && planEnemy.start == 0f && Math.Abs(planEnemy.ts - 1f) < 1e-4
                    && Math.Abs(planEnemy.window - 1.8f) < 1e-4, "attack plan enemy whole");
                // 节奏比片段短：整遍播仍是第 0 帧，但加速到 2×（一次攻击一遍）
                var planFast = PortSpine.PlanAttack(1.8f, 0.9f, 0.9f, true, false);
                Check(!planFast.whole && planFast.start == 0.9f && Math.Abs(planFast.ts - 2f) < 1e-4
                    && Math.Abs(planFast.window - 0.45f) < 1e-4, "attack plan fast rhythm (" + planFast.ts + ")");
                var planDeclared = PortSpine.PlanAttack(1.8f, 0.9f, 5.0f, true, true);
                Check(planDeclared.whole && planDeclared.start == 0f && Math.Abs(planDeclared.ts - 1f) < 1e-4,
                    "attack plan clipPerAttack");
                // 前摇规划（windUpPlan）：前瞻 0.2 s 不够自然前摇，压缩到 3.75× 并从 0.417 s 起播
                var wind = PortSpine.PlanWindUp(1.8f, 1.167f, 1.2f, 0.2f);
                Check(Math.Abs(wind.ts - 1.5f) < 1e-4 && Math.Abs(wind.tsWind - 3.75f) < 1e-4
                    && Math.Abs(wind.start - 0.417f) < 1e-3, "wind up plan (" + wind.ts + "/" + wind.tsWind + "/" + wind.start + ")");
                Check(host.SpineAttackClips > 0 && host.SpineAttackClips == host.SpineAttackFromHit + host.SpineAttackWhole,
                    "spine attack plans (" + host.SpineAttackFromHit + "/" + host.SpineAttackWhole + ")"
                    + " clips=" + host.SpineAttackClips + " units=" + host.SpineUnits
                    + " base=" + host.SpineBaseSwitches + " atk=" + host.Fx.AttackCount);
                // 技能持姿自己的打击片段（render/spine.js `_skillPrefix` / `_skillOwnAttack`）
                var skillClips = new List<string>
                {
                    "Idle", "Attack", "Skill_3_Begin", "Skill_3", "Skill_3_End", "Skill_3_Attack", "Skill_3_Attack_Down",
                };
                Check(PortSpine.SkillPrefix("Skill_3_Begin") == "Skill_3", "spine skill prefix (" + PortSpine.SkillPrefix("Skill_3_Begin") + ")");
                Check(PortSpine.SkillPrefix("Skill_3_Loop") == "Skill_3", "spine skill prefix loop");
                Check(PortSpine.SkillOwnAttackName(skillClips, "Skill_3_Begin", "Skill_3", "Skill_3_End", null,
                        n => n == "Skill_3_Attack") == "Skill_3_Attack", "spine skill own attack");
                Check(PortSpine.SkillOwnAttackName(skillClips, null, "Skill_3_Loop", null, null, n => true) == "Skill_3_Attack",
                    "spine skill own attack from loop prefix");
                Check(PortSpine.SkillOwnAttackName(skillClips, "Skill_9_Begin", "Skill_9", "Skill_9_End", null, null) == null,
                    "spine skill own attack none");
                Check(PortSpine.SkillOwnAttackName(skillClips, "Skill_3_Begin", "Skill_3_Attack", "Skill_3_End", null, null) == null,
                    "spine skill own attack skips attack loop");

                // 插件特效的 Unity 层（翻页精灵）：合成一份 fx 清单，播一个 2×2 / 4 帧的翻页图集
                {
                    // 0.4 的默认数据没有天镜阁底图（themes.js / local-assets 条目一并退场）：翻页图集只需要
                    // 任意一张能读到的贴图，这里改用默认主题的棋盘底图。
                    string pluginTexUrl = PortBoard3D.GroundUrl(host.Tables, "autochess")
                        ?? PortAssets.LocalAsset(host.Tables, "map/skymirror", "TX_SkyMirror_D");
                    var book = KitShared.M("image", "fx/a.png", "frames", 4.0, "cols", 2.0, "fps", 8.0,
                        "anchor", KitShared.L(0.5, 0.5), "blend", "add");
                    var pluginPayload = KitShared.M(
                        "owners", KitShared.L("myplug"),
                        "config", KitShared.M(
                            "flipbooks", KitShared.M("b1", book),
                            "bind", KitShared.M("char_x_myplug_a", KitShared.M("0", KitShared.M("attack", "b1")))),
                        "images", KitShared.M("fx/a.png", KitShared.M("url", pluginTexUrl, "w", 1024.0, "h", 1024.0)));
                    var plugin = new PortPluginFx(host, host.OfficialFx, host.Fx,
                        KitShared.M("myplug", pluginPayload));
                    bool drew = plugin.SimFx("plugin", 9.0, 9.0,
                        KitShared.M("skill", "plugin:myplug:b1", "dur", 1.0));
                    Check(drew, "plugin fx accepted the plugin kind");
                    for (int i = 0; i < 6; i++) plugin.Update(1.0 / 30);
                    Check(plugin.Sprites == 1, "plugin sprite created (" + plugin.Sprites + ")");
                    Check(plugin.Visible == 1, "plugin sprite placed on screen (" + plugin.Visible + ")");
                    Check(plugin.LastFrameWidth > 0f, "plugin flipbook frame rect (" + plugin.LastFrameWidth + ")");
                    Check(!plugin.SimFx("dmg", 1, 1, null), "plugin fx ignores other kinds");
                    plugin.Clear();
                    UnityEngine.Object.DestroyImmediate(host.transform.Find("PluginFx").gameObject);
                }

                // 倍速 + 不同墙钟步长：模拟步进仍按整 TICK 消费，digest 必须不变
                host.speed = 4f;
                host.Restart();
                Check(host.Battle.time == 0, "restart resets time");
                Check(host.Result == null && host.ResultHash == "", "restart clears result");
                RunToEnd(host, 1.0);
                var digest2 = Spec.ResultDigest(host.Battle.Result());
                CheckHash(Convert.ToString(KitShared.Get(digest2, "hash")), "digest.hash (speed 4)");

                // BattleSpec 过线：把这一场的 spec JSON 往返一次，用「内联 spec」再开一场，结果必须一致
                var specJson = RecordDiff.Stringify(host.CurrentSpec);
                int dmgCount = host.Fx.DmgCount, healCount = host.Fx.HealCount;
                int birthCount = host.Fx.BirthSpawns;
                int projShots = host.Fx.ProjectileShots, projHits = host.Fx.ProjectileHits;
                int projSeen = host.ProjectilesSeen, markerCount = host.Markers.Count;
                // 模拟器的投射物只计数：JS 的弹道由 fx（程序化 / 官方）画，没有「按列表画小点」的通道
                Check(projSeen > 0, "sim projectiles counted (" + projSeen + ")");
                Check(host.ProjectileDotMarkers == 0, "no procedural projectile dots ("
                    + host.ProjectileDotMarkers + ")");
                string specSource = host.SpecSource;
                UnityEngine.Object.DestroyImmediate(go);
                var go2 = new GameObject("PortBattleSpec");
                var host2 = go2.AddComponent<PortBattleHost>();
                host2.specJson = specJson;
                host2.prepMode = false;
                host2.Start();
                Check(host2.SpecSource == "inline", "inline spec source (" + host2.SpecSource + ")");
                Check(host2.Fx != null && host2.Fx.Sim != null, "inline fx sim attached");
                int inlineSprites = RunToEnd(host2, 0.5);
                var digest3 = Spec.ResultDigest(host2.Battle.Result());
                CheckHash(Convert.ToString(KitShared.Get(digest3, "hash")), "digest.hash (inline spec)");
                CheckHash(host2.ResultHash, "inline result digest");
                Check(inlineSprites > 0, "inline fx sprites drawn (" + inlineSprites + ")");

                // StreamingAssets/stronghold-data/spec.json：落到磁盘上的那份 spec 同样能开一局
                UnityEngine.Object.DestroyImmediate(go2);
                var specPath = Path.Combine(PortData.StreamingDir, "spec.json");
                try
                {
                    File.WriteAllText(specPath, specJson);
                    var go3 = new GameObject("PortBattleSpecFile");
                    var host3 = go3.AddComponent<PortBattleHost>();
                    host3.prepMode = false;
                    host3.Start();
                    Check(host3.SpecSource == "file", "file spec source (" + host3.SpecSource + ")");
                    int fileSprites = RunToEnd(host3, 0.5);
                    var digest4 = Spec.ResultDigest(host3.Battle.Result());
                    CheckHash(Convert.ToString(KitShared.Get(digest4, "hash")), "digest.hash (file spec)");
                    CheckHash(host3.ResultHash, "file result digest");
                    Check(fileSprites > 0, "file fx sprites drawn (" + fileSprites + ")");
                    UnityEngine.Object.DestroyImmediate(go3);
                }
                finally
                {
                    if (File.Exists(specPath)) File.Delete(specPath);
                }

                // Boss 场：camera preset 走 `boss`（rect 取自 Battle.rect），不是普通关的 normal 取景
                var bossSpec = Spec.BuildBattleSpec(KitShared.M(
                    "kind", "boss", "seed", 3.0, "stageId", PortDemoSpec.WavesStage,
                    "boss", KitShared.M("poolHp", 100.0, "poolMax", 100.0)));
                var goBoss = new GameObject("PortBossSpec");
                var hostBoss = goBoss.AddComponent<PortBattleHost>();
                hostBoss.specJson = RecordDiff.Stringify(bossSpec);
                hostBoss.prepMode = false;
                hostBoss.Start();
                Check(hostBoss.ViewKind == "boss", "boss view kind (" + hostBoss.ViewKind + ")");
                Check(hostBoss.BossLike && hostBoss.BossMax > 0 && hostBoss.BossHp > 0, "boss pool hp");
                var bossHud = goBoss.GetComponent<PortHud>();
                Check(bossHud != null && bossHud.Summary().Contains("boss="), "boss hud line");
                hostBoss.SetViewport(640, 360);
                var wantBoss = Projection.PresetCamera("boss", 640, 360, hostBoss.ViewOptions());
                Check(Math.Abs(hostBoss.Proj.ty - wantBoss.ty) < 1e-6
                    && Math.Abs(hostBoss.Proj.scale - wantBoss.scale) < 1e-6, "boss camera preset");
                UnityEngine.Object.DestroyImmediate(goBoss);

                // 联防（unite）：两位玩家、三只带 sourcePlayerId 的敌人；HUD 要显示每位剩余数
                var uniteSpec = KitShared.M(
                    "v", 1.0, "kind", "unite", "seed", 11.0, "stageId", PortDemoSpec.WavesStage, "timeLimit", null, "total", 3.0,
                    "players", KitShared.L(
                        KitShared.M("playerId", "p1", "dp", 99.0, "units", KitShared.L(
                            KitShared.M("chessId", "chess_char_1_01_a", "uid", "u1", "row", 9.0, "col", 6.0, "dir", "RIGHT"))),
                        KitShared.M("playerId", "p2", "dp", 99.0, "units", KitShared.L())),
                    "spawns", KitShared.L(
                        KitShared.M("time", 1.0, "enemyKey", "enemy_1000_gopro_2", "routeIndex", 0.0, "count", 1.0, "sourcePlayerId", "p1"),
                        KitShared.M("time", 2.0, "enemyKey", "enemy_1000_gopro_2", "routeIndex", 0.0, "count", 1.0, "sourcePlayerId", "p2"),
                        KitShared.M("time", 3.0, "enemyKey", "enemy_1000_gopro_2", "routeIndex", 0.0, "count", 1.0, "sourcePlayerId", "p1")),
                    "routes", KitShared.L(KitShared.M("id", 0.0, "legs", KitShared.L(
                        KitShared.M("r", 10.0, "c", 16.0), KitShared.M("r", 10.0, "c", 2.0)))),
                    "flags", new Dictionary<string, object>(StringComparer.Ordinal),
                    "enemyOverrides", new Dictionary<string, object>(StringComparer.Ordinal),
                    "content", "generic");
                var goUnite = new GameObject("PortUniteSpec");
                var hostUnite = goUnite.AddComponent<PortBattleHost>();
                hostUnite.specJson = RecordDiff.Stringify(uniteSpec);
                hostUnite.prepMode = false;
                hostUnite.Start();
                Check(hostUnite.ViewKind == "unite", "unite view kind (" + hostUnite.ViewKind + ")");
                var left = Spec.UniteLeft(hostUnite.Battle);
                Check(left != null && left.Count == 2, "unite left players");
                var uniteHud = goUnite.GetComponent<PortHud>();
                Check(uniteHud != null && uniteHud.Summary().Contains("left")
                    && uniteHud.Summary().Contains("p1=") && uniteHud.Summary().Contains("p2="),
                    "unite hud (" + (uniteHud != null ? uniteHud.Summary() : "no hud") + ")");
                // 敌方模型比例（units.js `enemyModelScale`）：gopro_2 的 0.963 要真的写进骨架的 localScale
                for (int i = 0; i < 4; i++) hostUnite.Tick(0.5);   // 走到 t≈2：t=1 / t=2 的两只已上场
                var goproRec = (Dictionary<string, object>)((Dictionary<string, object>)hostUnite.Tables["enemies"])["enemy_1000_gopro_2"];
                float goproK = (float)VfxUnits.EnemyModelScale(goproRec);
                Check(Math.Abs(goproK - 1f) > 1e-6f, "gopro modelScale is a real factor (" + goproK + ")");
                var goproView = hostUnite.Battle.units.Find(x => x.side == "enemy" && x.deployed
                    && x.defId == "enemy_1000_gopro_2" && hostUnite.Markers.TryGetValue(x.id, out var gm)
                    && gm != null && gm.GetComponentInChildren<Spine.Unity.SkeletonAnimation>() != null);
                Check(goproView != null, "enemy skeleton for the model scale check");
                var goproScale = hostUnite.Markers[goproView.id]
                    .GetComponentInChildren<Spine.Unity.SkeletonAnimation>().transform.localScale;
                float goproBase = PortSpine.WORLD_SCALE / 0.58f;
                Check(Math.Abs(goproScale.x - goproBase * goproK) < 1e-4f
                    && Math.Abs(goproScale.y - goproBase * goproK) < 1e-4f
                    && Math.Abs(goproScale.z - goproBase) < 1e-4f,
                    "enemy model scale applied (" + goproScale + " vs " + goproBase * goproK + ")");
                UnityEngine.Object.DestroyImmediate(goUnite);

                // 准备阶段（本地简化层）：不自动开战；手牌干员只能落在 `Placement.TileAllows` 认可的格
                var goPrep = new GameObject("PortPrep");
                var prepHost = goPrep.AddComponent<PortBattleHost>();
                // 两个干员（RANGED 隐现 + MELEE 角峰），用来验证手牌排序与逐个落位
                var twoSpec = (Dictionary<string, object>)Json.Parse(specJson);
                var twoPlayers = (List<object>)twoSpec["players"];
                ((Dictionary<string, object>)twoPlayers[0])["units"] = KitShared.L(
                    KitShared.M("chessId", "chess_char_1_01_a", "uid", "u1", "row", 9.0, "col", 6.0, "dir", "RIGHT"),
                    KitShared.M("chessId", "chess_char_1_02_a", "uid", "u2", "row", 10.0, "col", 6.0, "dir", "RIGHT"));
                prepHost.specJson = RecordDiff.Stringify(twoSpec);   // prepMode 默认开：顺便断言默认值
                prepHost.Start();
                Check(prepHost.PrepActive && !prepHost.Battle.started, "prep holds the battle");
                // 准备阶段取景走 `CameraLogic.PrepCamera` → `Projection` 的 prep preset（自己整备区）
                Check(prepHost.ViewKind == "prep", "prep view kind (" + prepHost.ViewKind + ")");
                prepHost.SetViewport(640, 360);
                var wantPrepCam = Projection.PresetCamera("prep", 640, 360, prepHost.ViewOptions());
                Check(Math.Abs(prepHost.Proj.ty - wantPrepCam.ty) < 1e-6
                    && Math.Abs(prepHost.Proj.scale - wantPrepCam.scale) < 1e-6, "prep camera preset");
                // 相机与投影必须逐像素一致（prep 的 HUD 主点位移也要套进 Unity 投影矩阵）；
                // 批处理里 Screen 尺寸不是 640×360，先用 RenderTexture 固定相机像素域
                var camRt = new RenderTexture(640, 360, 24);
                prepHost.ViewCamera.targetTexture = camRt;
                var camWant = prepHost.Proj.Project(3, 9, 0);
                var camGot = prepHost.ViewCamera.WorldToScreenPoint(PortCameraRig.WorldOf(3, 9, 0));
                prepHost.ViewCamera.targetTexture = null;
                Check(Math.Abs(camGot.x - camWant.x) < 0.5 && Math.Abs(camGot.y - (360 - camWant.y)) < 0.5,
                    "prep camera matches projection (" + camGot + " vs " + camWant.x + "," + (360 - camWant.y) + ")");
                Check(prepHost.Hand.Count == 2, "prep hand (" + prepHost.Hand.Count + ")");
                var handUnit = prepHost.HandUnit;
                Check(handUnit != null && !handUnit.deployed, "prep hand unit");
                var prepHud = goPrep.GetComponent<PortHud>();
                var handLine = prepHud != null ? prepHud.HandLine() : "";
                Check(handLine.StartsWith("hand: ") && handLine.Contains("*")
                    && handLine.Contains(string.IsNullOrEmpty(handUnit.name) ? handUnit.defId : handUnit.name)
                    && handLine.IndexOf('*') == handLine.LastIndexOf('*'),
                    "prep hand line (" + handLine + ")");
                // 货架：3 个可买的棋子，价格来自数据；HUD 上带名字与价格
                Check(prepHost.ShopOffers.Count == 3, "prep shop offers (" + prepHost.ShopOffers.Count + ")");
                Check(prepHud.ShopLine().StartsWith("shop: ") && prepHud.ShopLine().Contains("g"),
                    "prep shop line (" + prepHud.ShopLine() + ")");
                Check(prepHost.OfferPrice(0) > 0, "prep offer price");
                // 整备区排序：[ / ] 交换相邻槽位，边界不越界
                Check(!prepHost.MoveHand(-1), "prep hand first slot");
                Check(prepHost.MoveHand(1) && prepHost.Hand[0] != handUnit && prepHost.Hand[1] == handUnit,
                    "prep hand reorder");
                Check(!prepHost.MoveHand(1), "prep hand last slot");
                Check(prepHost.MoveHand(-1) && prepHost.Hand[0] == handUnit, "prep hand reorder back");
                Check(prepHud != null && prepHud.Summary().Contains("PREP 2")
                    && prepHud.PrepLine().StartsWith("prep: "), "prep hud (" + (prepHud != null ? prepHud.PrepLine() : "no hud") + ")");
                int badR = -1, badC = -1, okR = -1, okC = -1, legalCount = 0;
                for (int r = 0; r < prepHost.BoardRows; r++)
                    for (int c = 0; c < prepHost.BoardCols; c++)
                    {
                        if (prepHost.CanDeployAt(r, c))
                        {
                            legalCount++;
                            if (okR < 0) { okR = r; okC = c; }
                        }
                        else if (badR < 0) { badR = r; badC = c; }
                    }
                Check(okR >= 0 && badR >= 0, "prep tile scan");
                // 合法格高亮 + 部署上限
                prepHost.RefreshDeployHighlight();
                Check(prepHost.DeployHighlightCount == legalCount,
                    "deploy highlight (" + prepHost.DeployHighlightCount + " vs " + legalCount + ")");
                var deployRoot = prepHost.transform.Find("DeployHighlight");
                Check(deployRoot != null && deployRoot.childCount == 1, "deploy highlight mesh");
                Check(prepHud.PrepLine().Contains("cap 0/8"), "prep hud cap (" + prepHud.PrepLine() + ")");
                prepHost.deployCap = 0;
                Check(!prepHost.TryDeployAt(okR, okC) && !handUnit.deployed, "prep cap refused");
                prepHost.deployCap = 8;
                // 朝向：方向键改手牌单位朝向，部署后保持
                Check(prepHost.RotateFacing("UP") && handUnit.dir == "UP", "prep facing up (" + handUnit.dir + ")");
                Check(prepHud.PrepLine().Contains(" UP"), "prep hud facing (" + prepHud.PrepLine() + ")");
                Check(!prepHost.RotateFacing("UP"), "prep facing unchanged");
                Check(!prepHost.TryDeployAt(badR, badC) && !handUnit.deployed, "prep illegal tile refused");
                Check(prepHost.TryDeployAt(okR, okC), "prep deploy legal");
                Check(handUnit.deployed && handUnit.tileR == okR && handUnit.tileC == okC,
                    "prep unit on tile (" + handUnit.tileR + "," + handUnit.tileC + " vs " + okR + "," + okC + ")");
                Check(prepHost.Hand.Count == 1 && prepHost.HandUnit != null && prepHost.HandUnit != handUnit,
                    "prep hand one left (" + prepHost.Hand.Count + ")");
                Check(prepHud.HandLine().StartsWith("hand: ") && prepHud.HandLine().Contains("*")
                    && !prepHud.HandLine().Contains(string.IsNullOrEmpty(handUnit.name) ? handUnit.defId : handUnit.name),
                    "prep hand line after deploy (" + prepHud.HandLine() + ")");
                Check(prepHud.Summary().Contains("PREP 1"), "prep hud count (" + prepHud.Summary() + ")");
                Check(handUnit.dir == "UP", "prep deploy keeps facing (" + handUnit.dir + ")");
                // 攻击范围预览：选中刚部署的干员，范围格 = Facing.RangeTiles（朝向 UP）
                prepHost.Select(new PickUnit { id = handUnit.id, x = handUnit.x, y = handUnit.y });
                prepHost.RefreshRangePreview(okR, okC);
                Check(prepHost.RangePreviewCount > 0, "range preview (" + prepHost.RangePreviewCount + ")");
                var rangeRoot = prepHost.transform.Find("RangePreview");
                Check(rangeRoot != null && rangeRoot.childCount == 1, "range preview mesh");
                Check(prepHud.Selection().Contains("range="), "hud range (" + prepHud.Selection() + ")");
                // 选中菱形（ui/underframe.js 的几何）：撤退 / 出售两个按钮都要落在屏幕上
                Check(prepHud.CanAct, "underframe actions available");
                var sellBtn = prepHud.ActionButton(true);
                var backBtn = prepHud.ActionButton(false);
                Check(sellBtn.HasValue && sellBtn.Value.width > 0, "underframe sell button");
                Check(backBtn.HasValue && backBtn.Value.x < sellBtn.Value.x, "underframe retreat left of sell");
                // 单位渲染：准备阶段部署的干员要挂上真实骨架（批处理里也能加载）
                Check(prepHost.SpineUnits > 0, "prep spine units (" + prepHost.SpineUnits + ")");
                // 转回 RIGHT：范围预览按新朝向重画（格数等于 RangeCells 的结果）
                Check(prepHost.RotateFacing("RIGHT") && handUnit.dir == "RIGHT", "facing right after deploy");
                prepHost.RefreshRangePreview(okR, okC);
                var rightCells = prepHost.RangeCells(okR, okC);
                Check(rightCells != null && prepHost.RangePreviewCount == rightCells.Count,
                    "range preview follows facing (" + prepHost.RangePreviewCount + ")");
                // 拖拽（移植的 render/drag.js）：把干员拖到另一个合法空格，朝向保持
                int destR = -1, destC = -1;
                for (int pass = 0; pass < 2 && destR < 0; pass++)
                    for (int r = 0; r < prepHost.BoardRows && destR < 0; r++)
                        for (int c = 0; c < prepHost.BoardCols; c++)
                        {
                            if (r == okR && c == okC) continue;
                            if (pass == 0 && Math.Abs(r - okR) + Math.Abs(c - okC) > 2) continue;
                            if (!prepHost.CanMoveTo(handUnit, r, c)) continue;
                            destR = r; destC = c; break;
                        }
                Check(destR >= 0, "drag destination");
                Check(!prepHost.MoveDeployed(handUnit, badR, badC), "drag refuses illegal tile");
                // 按下/落点都用地面的格中心；屏幕坐标直接取自 `Projection`（与 Unity 的画布尺寸无关）
                var fromQ = Projection.TileQuad(prepHost.Proj, okR, okC, 0.0);
                var toQ = Projection.TileQuad(prepHost.Proj, destR, destC, 0.0);
                double fx = 0, fy = 0, tx = 0, ty = 0;
                foreach (var q in fromQ) { fx += q.x; fy += q.y; }
                foreach (var q in toQ) { tx += q.x; ty += q.y; }
                fx /= fromQ.Count; fy /= fromQ.Count; tx /= toQ.Count; ty /= toQ.Count;
                var fromSp = new Vector3((float)fx, (float)(360 - fy), 0);
                var toSp = new Vector3((float)tx, (float)(360 - ty), 0);
                var dragCtl = prepHost.DragCtl;
                Check(dragCtl != null, "drag controller");
                dragCtl.SetEditable(true);
                dragCtl.PointerDown(new DragPointer { pointerId = 1, x = fromSp.x, y = fromSp.y, clientX = fromSp.x, clientY = fromSp.y });
                dragCtl.PointerMove(new DragPointer { pointerId = 1, x = toSp.x, y = toSp.y, clientX = toSp.x, clientY = toSp.y });
                dragCtl.PointerUp(new DragPointer { pointerId = 1, x = toSp.x, y = toSp.y, clientX = toSp.x, clientY = toSp.y });
                Check(handUnit.tileR == destR && handUnit.tileC == destC,
                    "drag moved unit (" + handUnit.tileR + "," + handUnit.tileC + " vs " + destR + "," + destC + ")");
                Check(handUnit.dir == "RIGHT", "drag keeps facing (" + handUnit.dir + ")");
                Check(!prepHost.Hand.Contains(handUnit), "dragged unit stays on the board");
                // 撤回：回到手牌、部署数归零、高亮恢复，可以再摆一次
                Check(prepHost.WithdrawSelected(), "prep withdraw");
                Check(!handUnit.deployed && prepHost.Hand.Count == 2 && prepHost.Hand.Contains(handUnit),
                    "prep withdraw to hand");
                Check(prepHost.DeployedCount == 0, "prep deployed count after withdraw");
                prepHost.CycleHand(1);   // 撤回的干员排在槽位末尾，转回它
                Check(prepHost.HandUnit == handUnit, "prep hand select withdrawn");
                prepHost.RefreshDeployHighlight();
                Check(prepHost.DeployHighlightCount == legalCount,
                    "deploy highlight after withdraw (" + prepHost.DeployHighlightCount + ")");
                Check(prepHost.TryDeployAt(okR, okC) && handUnit.deployed, "prep redeploy");
                Check(prepHost.Hand.Count == 1, "prep hand after redeploy");
                // 出售：按数据 sellPrice 加金币，棋子离场且不回手牌
                var chessTable = (Dictionary<string, object>)prepHost.Tables["chess"];
                var soldRec = (Dictionary<string, object>)chessTable[handUnit.defId];
                int wantSell = (int)Math.Floor(KitShared.Num(KitShared.Get(soldRec, "sellPrice"), 0));
                int gold0 = prepHost.gold;
                prepHost.Select(new PickUnit { id = handUnit.id, x = handUnit.x, y = handUnit.y });
                Check(prepHost.SellSelected() == wantSell && prepHost.gold == gold0 + wantSell,
                    "prep sell gold (" + prepHost.gold + " vs " + gold0 + "+" + wantSell + ")");
                Check(!handUnit.deployed && prepHost.DeployedCount == 0
                    && prepHost.Hand.Count == 1 && !prepHost.Hand.Contains(handUnit), "prep sold piece off board");
                Check(prepHud.PrepLine().Contains("gold " + prepHost.gold), "prep hud gold (" + prepHud.PrepLine() + ")");
                Check(prepHost.SellSelected() == 0, "prep sell nothing");
                prepHost.RefreshHand();
                Check(!prepHost.Hand.Contains(handUnit) && prepHost.Hand.Count == 1,
                    "sold piece not back in hand after refresh");
                // 商店：买下货位 0（扣金币、进手牌）、买不起时拒绝、花刷新费补满货架
                int offersBefore = prepHost.ShopOffers.Count;
                int goldBeforeBuy = prepHost.gold;
                int handBeforeBuy = prepHost.Hand.Count;
                int price0 = prepHost.OfferPrice(0);
                Check(prepHost.BuyOffer(0), "prep shop buy");
                Check(prepHost.gold == goldBeforeBuy - price0 && prepHost.Hand.Count == handBeforeBuy + 1
                    && prepHost.ShopOffers.Count == offersBefore - 1, "prep shop buy state ("
                    + prepHost.gold + "/" + prepHost.Hand.Count + "/" + prepHost.ShopOffers.Count + ")");
                var bought = prepHost.Hand[prepHost.Hand.Count - 1];
                Check(bought != null && !bought.deployed && bought.kind == "op", "prep bought unit");
                prepHost.gold = 0;
                Check(!prepHost.BuyOffer(0), "prep shop cannot afford");
                prepHost.gold = goldBeforeBuy - price0;
                int goldBeforeRefresh = prepHost.gold;
                Check(prepHost.RefreshShop() && prepHost.ShopOffers.Count == 3
                    && prepHost.gold == goldBeforeRefresh - prepHost.shopRefreshCost, "prep shop refresh");
                // 商店升级（本地简化层）：1→2 级，价格 = 官方缺省 5，干员货位 3→4
                int goldBeforeLevel = prepHost.gold;
                Check(prepHost.ShopSlotCount == 3 && prepHost.UpgradeShopPrice == 5, "prep shop level model");
                Check(prepHost.LevelUpShop() && prepHost.shopLevel == 2 && prepHost.ShopOffers.Count == 4
                    && prepHost.gold == goldBeforeLevel - 5, "prep shop level up ("
                    + prepHost.shopLevel + "/" + prepHost.ShopOffers.Count + "/" + prepHost.gold + ")");
                // 合成：同 id 的两个基础复制品 → 精锐（upgradeChessId），基础复制品离手
                prepHost.gold = 20;
                Unit golden = null;
                for (int i = 0; i < 3 && golden == null; i++)
                {
                    var b = prepHost.BuyChess("chess_char_1_01_a");
                    Check(b != null, "prep buy specific " + i);
                    if (b.defId == "chess_char_1_01_b") golden = b;
                }
                Check(golden != null && prepHost.Hand.Contains(golden), "prep merge into golden");
                int baseAfter = 0;
                foreach (var h in prepHost.Hand) if (h.defId == "chess_char_1_01_a") baseAfter++;
                Check(baseAfter == 0, "prep merge removes base copies (" + baseAfter + ")");
                int prepTicks = prepHost.Battle.tickCount;
                prepHost.Tick(1.0);
                Check(prepHost.Battle.tickCount == prepTicks, "prep holds the clock");
                prepHost.StartBattle();
                Check(prepHost.Battle.started && !prepHost.PrepActive, "prep starts the battle");
                Check(!handUnit.alive && !handUnit.deployed, "sold piece stays off the board");
                Check(!bought.deployed, "unplaced shop piece stays off the board");
                Check(!golden.deployed, "merged golden stays off the board");
                Check(prepHost.ViewKind == "normal", "battle view kind after prep (" + prepHost.ViewKind + ")");
                var wantBattleCam = Projection.PresetCamera("normal", 640, 360, prepHost.ViewOptions());
                Check(Math.Abs(prepHost.Proj.ty - wantBattleCam.ty) < 1e-6
                    && Math.Abs(prepHost.Proj.scale - wantBattleCam.scale) < 1e-6, "battle camera after prep");
                // 准备 → 开战的镜头过渡（Projection.LerpCamera + smoothstep）
                Check(prepHost.CameraLerpActive, "camera transition started");
                prepHost.AdvanceCamera(1f);
                Check(!prepHost.CameraLerpActive && Math.Abs(prepHost.CameraBlend - 1) < 1e-9,
                    "camera transition finished (" + prepHost.CameraBlend + ")");
                prepHost.Tick(0.2);
                Check(prepHost.Battle.tickCount > prepTicks, "prep battle ticks after start");
                UnityEngine.Object.DestroyImmediate(goPrep);

                // 音效接线：战斗事件（atk / dmg / heal / die）必须请求过具体曲目（批处理下只计数不播）
                Check(PortAudio.SfxRequests > 0, "battle sfx requests");
                Debug.Log("PORT-PLAY OK hash=" + wantHash + " ticks=" + battle.tickCount + " markers=" + markerCount
                    + " dmg=" + dmgCount + " heals=" + healCount + " projectiles=" + projSeen
                    + " sfx=" + PortAudio.SfxRequests + " spine=" + prepHost.SpineUnits + " spec=" + specSource
                    + " birth=" + birthCount + " projFx=" + projShots + "/" + projHits
                    + " suppressed=" + host.Fx.ProceduralSuppressed);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-PLAY FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>按墙钟块推进到结束，返回过程中画出的最大 FxSim 精灵数（表现层断言用）。</summary>
        static int RunToEnd(PortBattleHost host, double chunk)
        {
            int guard = 0;
            int maxSprites = 0;
            while (!host.Battle.finished && guard++ < 20000)
            {
                host.Tick(chunk);
                int drawn = host.FxSprites + host.FxTexts;
                if (drawn > maxSprites) maxSprites = drawn;
            }
            if (!host.Battle.finished) throw new Exception("battle did not finish");
            return maxSprites;
        }

        static string ExpectedHash(string path)
        {
            if (!File.Exists(path)) throw new Exception("missing expected digest: " + path + " (run node tools/dump-battle-run.mjs)");
            var expected = (Dictionary<string, object>)Json.Parse(File.ReadAllText(path));
            var digest = (Dictionary<string, object>)KitShared.Get(expected, "digest");
            return Convert.ToString(KitShared.Get(digest, "hash"));
        }

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("mismatch: " + what);
        }
    }
}
