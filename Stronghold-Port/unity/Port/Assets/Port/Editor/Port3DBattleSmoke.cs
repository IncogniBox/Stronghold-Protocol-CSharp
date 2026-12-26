// unity/Port/Assets/Port/Editor/Port3DBattleSmoke.cs
//
// 3D 战斗冒烟：用 PortBattleHost 以 3D 棋盘跑到 t=10，离屏渲染一张 port-3d-battle.png，
// 断言画面里有干员（绿）、敌人（红）与血条，说明 3D 相机 + 插值标记 + 事件飘字这条链路通。
//
//   Unity.exe -batchmode -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.Port3DBattleSmoke.Run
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
    public static class Port3DBattleSmoke
    {
        const int W = 640, H = 360;

        public static void Run()
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("PortBattle3D");
                var host = go.AddComponent<PortBattleHost>();
                host.use3D = true;
                host.prepMode = false;   // 这一段要一场已经开打的战斗
                host.speed = 4f;
                host.Start();
                if (host.ViewCamera == null) throw new Exception("no view camera");
                // 这一场后面要补跑很多 tick（装置 / 滑行 / 倒地 / 淡出）：别让清场或超时把战斗提前结束
                host.Battle.timeLimit = 300;
                host.Battle.autoFinish = false;

                // 渲染尺寸固定为 640×360（与截图一致），相机按同一视口重取景
                host.SetViewport(W, H);
                int guard = 0;
                while (host.Battle.time < 10 && !host.Battle.finished && guard++ < 4000) host.Tick(0.25);
                if (host.Battle.time < 10) throw new Exception("battle did not reach t=10");

                var rt = new RenderTexture(W, H, 24);
                host.ViewCamera.targetTexture = rt;
                host.ViewCamera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                host.ViewCamera.targetTexture = null;
                File.WriteAllBytes(Path.Combine(root, "port-3d-battle.png"), tex.EncodeToPNG());

                int reds = 0, greens = 0, bars = 0;
                var px = tex.GetPixels32();
                foreach (var c in px)
                {
                    if (c.r > 170 && c.g < 120 && c.b < 120) reds++;
                    if (c.g > 150 && c.r < 130 && c.b < 200) greens++;
                    if (c.r > 200 && c.g > 200 && c.b > 200) bars++;
                }
                if (greens < 20) throw new Exception("no operator marker in render (greens=" + greens + ")");
                if (reds < 20) throw new Exception("no enemy markers in render (reds=" + reds + ")");
                if (host.Fx.DmgCount <= 0) throw new Exception("no damage events consumed");
                if (host.Fx.AttackCount <= 0) throw new Exception("no attack beams spawned");
                // 画质（settings.quality）：low 关主光阴影 + 特效走低画质档；high 恢复
                host.quality = "low";
                host.ApplyQuality();
                var qLight = PortBoard3D.LastShadowLight;
                if (qLight == null || qLight.shadows != LightShadows.None)
                    throw new Exception("quality low did not turn the key light's shadow off");
                if (host.Fx.QualityNow != "low")
                    throw new Exception("quality low not applied to fx (" + host.Fx.QualityNow + ")");
                host.quality = "high";
                host.ApplyQuality();
                if (qLight.shadows == LightShadows.None) throw new Exception("quality high did not restore shadows");
                if (host.Fx.QualityNow != "high")
                    throw new Exception("quality high not applied to fx (" + host.Fx.QualityNow + ")");
                // 设置「官方特效」的档位（render/vfx/tier.js `resolveOfficialFx`）
                if (PortFxOfficialView.Resolve("auto", true, false) != "full"
                    || PortFxOfficialView.Resolve("auto", true, true) != "lite"
                    || PortFxOfficialView.Resolve("auto", false) != "off"
                    || PortFxOfficialView.Resolve("lite", true) != "lite"
                    || PortFxOfficialView.Resolve("bogus", true) != "full")
                    throw new Exception("official fx tier resolution");
                // 门 / 终点线框盒的线宽按该点的像素/格换算（tiles.js drawWireBox：`lw = max(1.2, s·0.028)` px ÷ s）
                var wireBoxes = PortBoard3D.LastBoxes;
                if (wireBoxes == null || !(wireBoxes.LastScalePx > 1f))
                    throw new Exception("wire box scale missing ("
                        + (wireBoxes != null ? wireBoxes.LastScalePx : -1f) + ")");
                float wantWireLw = Mathf.Max(1.2f / wireBoxes.LastScalePx, 0.028f);
                if (Math.Abs(wireBoxes.LastLineWidth - wantWireLw) > 1e-4f)
                    throw new Exception("wire box line width " + wireBoxes.LastLineWidth + " want " + wantWireLw);
                // 低分辨率下 1.2px 的下限要真的把棱线加粗（JS `max(1.2, s·0.028)`）：用 64×64 的探针相机
                var probeCamGo = new GameObject("WireProbeCam");
                var probeCam = probeCamGo.AddComponent<Camera>();
                probeCam.orthographic = true;
                probeCam.orthographicSize = 10f;
                probeCam.aspect = 1f;
                probeCamGo.transform.position = new Vector3(8f, 100f, 8f);
                probeCamGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var probeRt = new RenderTexture(64, 64, 16);
                probeCam.targetTexture = probeRt;
                wireBoxes.SetTime(0f, PortBoard3D.LastGatePulse, probeCam, 64);
                if (!(wireBoxes.LastLineWidth > 0.1f))
                    throw new Exception("wire box 1.2px floor not applied ("
                        + wireBoxes.LastLineWidth + " @ " + wireBoxes.LastScalePx + " px/tile)");
                UnityEngine.Object.DestroyImmediate(probeRt);
                UnityEngine.Object.DestroyImmediate(probeCamGo);
                wireBoxes.SetTime(0f, PortBoard3D.LastGatePulse, host.ViewCamera, host.ViewHeight);
                // 骨架基础动作跟着快照切（敌人出怪 → idle/move 至少切过一次）
                if (host.SpineUnits <= 0) throw new Exception("no unit skeleton attached");
                if (host.SpineBaseSwitches <= 0) throw new Exception("spine base clip never switched (idle/move)");
                if (host.SpineAttackClips <= 0) throw new Exception("spine attack clip never played");
                // 打击帧对齐（render/spine.js `attack()`）：干员从打击帧起播、按节奏压/拉；敌人整遍播
                if (host.SpineAttackFromHit <= 0)
                    throw new Exception("no operator attack clip started at the strike frame");
                if (host.SpineAttackFromHit + host.SpineAttackWhole != host.SpineAttackClips)
                    throw new Exception("attack plans do not add up ("
                        + host.SpineAttackFromHit + "+" + host.SpineAttackWhole + " != " + host.SpineAttackClips + ")");

                // 敌方模型比例（units.js `enemyModelScale`）：尺寸系数与纵向拉伸写进骨架的 localScale
                var enemiesTbl = (Dictionary<string, object>)host.Tables["enemies"];
                int scaledEnemies = 0;
                foreach (var e in host.Battle.units)
                {
                    if (e.side != "enemy" || !e.deployed) continue;
                    if (!host.Markers.TryGetValue(e.id, out var m) || m == null) continue;
                    var anim = m.GetComponentInChildren<Spine.Unity.SkeletonAnimation>();
                    if (anim == null) continue;
                    var rec = (Dictionary<string, object>)enemiesTbl[e.defId];
                    float wantK = (float)VfxUnits.EnemyModelScale(rec);
                    float wantKY = (float)VfxUnits.EnemyModelScaleY(rec);
                    float baseScale = PortSpine.WORLD_SCALE / 0.58f;
                    var sc = anim.transform.localScale;
                    if (Math.Abs(sc.x - baseScale * wantK) > 1e-4f
                        || Math.Abs(sc.y - baseScale * wantK * wantKY) > 1e-4f
                        || Math.Abs(sc.z - baseScale) > 1e-4f)
                        throw new Exception("enemy model scale not applied (" + sc + " want "
                            + baseScale * wantK + "/" + baseScale * wantK * wantKY + " for " + e.defId + ")");
                    scaledEnemies++;
                }
                if (scaledEnemies <= 0) throw new Exception("no deployed enemy skeleton for the model scale check");

                // 阶级小牌（units.js 的 tier chip）：干员的 chess tier → 罗马数字，暗色圆角牌 + 白字
                var chipOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (chipOp == null) throw new Exception("no operator for the tier chip check");
                string chipText = host.ChipTextOf(chipOp.id);
                if (Array.IndexOf(new[] { "I", "II", "III", "IV", "V", "VI", "VII" }, chipText) < 0)
                    throw new Exception("tier chip text (" + chipText + ")");
                var chipGo = host.Markers[chipOp.id].transform.Find("chip");
                if (chipGo == null || !chipGo.gameObject.activeSelf)
                    throw new Exception("tier chip not drawn");
                var chipLabel = chipGo.Find("label");
                float chipH = chipLabel != null ? chipLabel.GetComponent<MeshRenderer>().bounds.size.y : 0f;
                // 牌高按 units.js 的 clamp(s·0.19, 11, 28) 像素（s 由该单位的 1px 反推）
                float chipPad = host.HudPxOf(chipOp.id);
                float chipSpx = chipPad > 0f ? 1f / (chipPad * 0.58f) : 50f;
                float wantChip = Mathf.Clamp(chipSpx * 0.19f, 11f, 28f) / (chipSpx * 0.58f);
                if (Math.Abs(chipGo.localScale.y - wantChip) > 1e-3f)
                    throw new Exception("tier chip size (" + chipGo.localScale.y + " want " + wantChip + ")");
                if (!(chipH > 0.06f && chipH < 0.20f))
                    throw new Exception("tier chip label size (" + chipH + ")");

                // 召唤物（token）的骨架：`SpineData` 走 /assets/spine/token/<id> 的单层 front、尺寸同 WORLD_SCALE
                var tokenOwner = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (tokenOwner == null) throw new Exception("no operator for the token spine check");
                var token = host.Battle.SpawnToken(tokenOwner, "token_10000_silent_healrb", 10, 6);
                if (token == null) throw new Exception("token not spawned");
                host.Tick(0.1);
                var tokenMarker = host.Markers.TryGetValue(token.id, out var tm) ? tm : null;
                if (tokenMarker == null) throw new Exception("token has no marker");
                var tokenSpine = tokenMarker.GetComponentInChildren<Spine.Unity.SkeletonAnimation>();
                if (tokenSpine == null) throw new Exception("token has no spine model");
                if (host.SpineLayerOf(token.id) != "front")
                    throw new Exception("token spine layer is " + host.SpineLayerOf(token.id));
                float tokenScale = tokenSpine.transform.localScale.x;
                if (Math.Abs(tokenScale - PortSpine.WORLD_SCALE / 0.58f) > 1e-3f)
                    throw new Exception("token spine scale (" + tokenScale + ")");

                // 脚底高度（units.js sync 的 `z` / `zTarget`）：我方踩地块顶面、敌人恒在路面 0，换格按 12/s 缓动
                var groundEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    new Dictionary<string, object> { ["pos"] = new List<object> { 10.0, 13.0 } });
                if (groundEnemy == null) throw new Exception("could not spawn a ground enemy for the z check");
                host.Tick(0.1);
                if (Math.Abs(host.UnitZOf(groundEnemy.id)) > 1e-3f)
                    throw new Exception("enemy does not stand on the road plane (" + host.UnitZOf(groundEnemy.id) + ")");
                if (Math.Abs(host.UnitZOf(token.id)) > 1e-3f)
                    throw new Exception("token on a road tile is lifted (" + host.UnitZOf(token.id) + ")");
                bool wasInterp = host.useInterp;
                host.useInterp = false;   // 直接读模拟坐标（否则样本会把改过的格子盖回去）
                token.y = 6; token.x = 10;   // row 6 / col 10 是禁行高台 '#'（0.3 格）
                host.Tick(0.05);
                if (Math.Abs(host.UnitZTargetOf(token.id) - 0.3f) > 1e-3f)
                    throw new Exception("tile top not used as the z target (" + host.UnitZTargetOf(token.id) + ")");
                float zMid = host.UnitZOf(token.id);
                if (!(zMid > 0.02f && zMid < 0.28f))
                    throw new Exception("z does not ease towards the tile top (" + zMid + ")");
                for (int i = 0; i < 30 && Math.Abs(host.UnitZOf(token.id) - 0.3f) > 1e-3f; i++) host.Tick(0.05);
                if (Math.Abs(host.UnitZOf(token.id) - 0.3f) > 1e-3f)
                    throw new Exception("z never reached the tile top (" + host.UnitZOf(token.id) + ")");
                token.y = 10; token.x = 6;
                for (int i = 0; i < 30 && host.UnitZOf(token.id) > 1e-3f; i++) host.Tick(0.05);
                if (host.UnitZOf(token.id) > 1e-3f)
                    throw new Exception("z never came back to the road plane (" + host.UnitZOf(token.id) + ")");
                host.useInterp = wasInterp;
                host.SyncUnits();

                // 替身模型（units.js `spineAliasOf` + ALIAS_TINT）：本体只在本地客户端的敌人用源石虫的骨架，
                // 并乘上自己的熔岩暖色（#ffc48a）
                var aliasEnemy = host.Battle.SpawnEnemy("enemy_1305_mhslim",
                    new Dictionary<string, object> { ["pos"] = new List<object> { 12.0, 8.0 } });
                if (aliasEnemy == null) throw new Exception("could not spawn the alias enemy");
                host.Tick(0.02);
                host.SyncUnits();
                if (host.Markers[aliasEnemy.id].GetComponentInChildren<Spine.Unity.SkeletonAnimation>() == null)
                    throw new Exception("alias enemy did not load the replacement skeleton (alias="
                        + (host.SpineAliasKeyOf(aliasEnemy.id) ?? "null") + " misses=" + host.SpineMissCount + ")");
                var aliasTint = host.UnitTintOf(aliasEnemy.id);
                var aliasBase = new Color(1f, 0xC4 / 255f, 0x8A / 255f);
                var aliasWant = Color.Lerp(aliasBase, new Color(1f, 0x8A / 255f, 0x80 / 255f),
                    Mathf.Clamp01(host.UnitFlashOf(aliasEnemy.id) * 0.8f));
                if (Mathf.Max(Mathf.Abs(aliasTint.r - aliasWant.r),
                        Mathf.Max(Mathf.Abs(aliasTint.g - aliasWant.g), Mathf.Abs(aliasTint.b - aliasWant.b))) > 0.03f)
                    throw new Exception("alias tint (" + aliasTint + " want " + aliasWant + ")");

                // SP 条（units.js `_updateHud` 的 SP 段 + `_updateAmmoCuts`）：血条下方一条 `sp / spMax`；
                // 有 `ammo` 行时换成弹匣（黄色、按发数画分隔线）；满技力且不在技能中时画加色光晕。
                var spUnit = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (spUnit == null) throw new Exception("no operator for the sp bar check");
                host.Tick(0.02);
                if (!host.SpBarVisible(spUnit.id)) throw new Exception("sp bar not drawn");
                if (Math.Abs(host.SpBarHeight(spUnit.id) - 0.14f * 0.6f) > 0.012f)
                    throw new Exception("sp bar height (" + host.SpBarHeight(spUnit.id) + ")");
                if (host.SpBarCuts(spUnit.id) != 0) throw new Exception("sp bar has ammo cuts without ammo");
                float spFill = host.SpBarFill(spUnit.id);
                if (!(spFill >= 0f && spFill <= 1f)) throw new Exception("sp fill out of range (" + spFill + ")");
                bool spSkill = (Snapshot.FlagsOf(spUnit) & Snapshot.UF.SKILL) != 0;
                bool expectGlow = host.SpBarFill(spUnit.id) >= 0.999f && !spSkill;
                if (host.SpGlowVisible(spUnit.id) != expectGlow)
                    throw new Exception("sp ready glow " + host.SpGlowVisible(spUnit.id) + " (skill=" + spSkill + ")");
                // 弹匣：3/5 → 黄色、4 条分隔线、条更高（AMMO_BAR.height = 0.85 × 血条）
                foreach (var fr in host.Buffer.snaps)
                {
                    (fr.ammo ?? (fr.ammo = new Dictionary<object, List<object>>()))[(double)spUnit.id]
                        = new List<object> { 3.0, 5.0 };
                }
                host.Tick(0.02);
                if (Math.Abs(host.SpBarFill(spUnit.id) - 0.6f) > 0.03f)
                    throw new Exception("ammo sp fill (" + host.SpBarFill(spUnit.id) + ")");
                if (host.SpBarCuts(spUnit.id) != 4)
                    throw new Exception("ammo cuts (" + host.SpBarCuts(spUnit.id) + ")");
                if (Math.Abs(host.SpBarHeight(spUnit.id) - 0.14f * 0.85f) > 0.012f)
                    throw new Exception("ammo bar height (" + host.SpBarHeight(spUnit.id) + ")");
                var ammoTint = host.SpBarTint(spUnit.id);
                if (Math.Abs(ammoTint.r - 1f) > 0.02f || Math.Abs(ammoTint.g - 0xd0 / 255f) > 0.02f)
                    throw new Exception("ammo tint (" + ammoTint + ")");
                // 满弹匣 → 光晕（不在技能中时）
                foreach (var fr in host.Buffer.snaps)
                    if (fr.ammo != null) fr.ammo[(double)spUnit.id] = new List<object> { 5.0, 5.0 };
                host.Tick(0.02);
                if (Math.Abs(host.SpBarFill(spUnit.id) - 1f) > 0.01f)
                    throw new Exception("full ammo fill (" + host.SpBarFill(spUnit.id) + ")");
                bool fullSkill = (Snapshot.FlagsOf(spUnit) & Snapshot.UF.SKILL) != 0;
                if (host.SpGlowVisible(spUnit.id) == fullSkill)
                    throw new Exception("sp glow state at full ammo (" + host.SpGlowVisible(spUnit.id) + ", skill=" + fullSkill + ")");
                foreach (var fr in host.Buffer.snaps)
                    if (fr.ammo != null) fr.ammo.Remove((double)spUnit.id);
                host.Tick(0.02);
                if (host.SpBarCuts(spUnit.id) != 0) throw new Exception("ammo cuts did not clear");
                // 包侧面板的整条替换（`units.js setSpBar` 的 `spOverride`）：`fill` 接管分数、`tint` 接管颜色，
                // 替换期间不亮满技力光晕（Fever 的全员共用条）；传 null 恢复按 sp / spMax 画
                host.SetSpBar(spUnit.id, KitShared.M("fill", 0.4, "tint", 0xe0467a));
                host.Tick(0.02);
                if (Math.Abs(host.SpBarFill(spUnit.id) - 0.4f) > 0.01f)
                    throw new Exception("sp override fill (" + host.SpBarFill(spUnit.id) + ")");
                var ovTint = host.SpBarTint(spUnit.id);
                if (Math.Abs(ovTint.r - 0xe0 / 255f) > 0.02f || Math.Abs(ovTint.g - 0x46 / 255f) > 0.02f
                    || Math.Abs(ovTint.b - 0x7a / 255f) > 0.02f)
                    throw new Exception("sp override tint (" + ovTint + ")");
                if (host.SpGlowVisible(spUnit.id)) throw new Exception("sp override still draws the ready glow");
                host.SetSpBar(spUnit.id, null);
                host.Tick(0.02);
                bool backReady = host.SpBarFill(spUnit.id) >= 0.999f
                    && (Snapshot.FlagsOf(spUnit) & Snapshot.UF.SKILL) == 0;
                if (host.SpGlowVisible(spUnit.id) != backReady)
                    throw new Exception("sp override did not clear (fill=" + host.SpBarFill(spUnit.id)
                        + ", glow=" + host.SpGlowVisible(spUnit.id) + ")");
                // 眩晕的基础动作（spine.js `setBase('stun')` / `_enterStun` / `_leaveStun`）：`roles.stun` 有 loop 就
                // begin→loop，没有就把骨架冻住（`spine.update(0)`）；离开眩晕解冻，重复进入只算一次。
                {
                    int frozeAny = 0;
                    foreach (var su in host.Battle.allyUnits)
                    {
                        if (su.kind != "op" || !su.alive || !host.HasSpine(su.id)) continue;
                        int stunBefore = host.StunEnters;
                        host.StunProbe(su.id, true);
                        if (host.StunEnters != stunBefore + 1)
                            throw new Exception("stun not entered (" + host.StunEnters + ")");
                        if (host.SpineFrozen(su.id)) frozeAny++;
                        host.StunProbe(su.id, false);
                        if (host.SpineFrozen(su.id)) throw new Exception("stun freeze never lifted");
                        int again = host.StunEnters;
                        host.StunProbe(su.id, true);
                        host.StunProbe(su.id, true);
                        if (host.StunEnters != again + 1) throw new Exception("stun entered twice");
                        host.StunProbe(su.id, false);
                        if (host.SpineFrozen(su.id)) throw new Exception("stun freeze never lifted (2)");
                    }
                    // 演示里的干员都没有 stun 片段：至少有一个被真的冻住
                    if (frozeAny <= 0) throw new Exception("no stun-less skeleton froze");
                }

                // 设置「显示弹药与能量数量」（units.js `_updateAmmoCount` / `_updateEnergy`，默认关）：
                // 弹匣下方的 `left/max` 与紫色能量球 + `n/max`
                host.ammoEnergyCount = true;
                foreach (var fr in host.Buffer.snaps)
                {
                    (fr.ammo ?? (fr.ammo = new Dictionary<object, List<object>>()))[(double)spUnit.id]
                        = new List<object> { 3.0, 5.0 };
                    (fr.energy ?? (fr.energy = new Dictionary<object, List<object>>()))[(double)spUnit.id]
                        = new List<object> { 2.0, 4.0 };
                }
                host.Tick(0.02);
                host.SyncUnits();
                if (!host.AmmoCountVisible(spUnit.id)) throw new Exception("ammo count not drawn with the setting on");
                if (host.AmmoCountText(spUnit.id) != "3/5")
                    throw new Exception("ammo count text (" + host.AmmoCountText(spUnit.id) + ")");
                if (!host.EnergyRowVisible(spUnit.id)) throw new Exception("energy row not drawn with the setting on");
                if (host.EnergyRowText(spUnit.id) != "2/4")
                    throw new Exception("energy row text (" + host.EnergyRowText(spUnit.id) + ")");
                // 尺寸 `clamp(s·0.2, 10, 16)` 像素：能量球直径与文字缩放（文字按 10px 标定）
                {
                    float pad0 = host.HudPxOf(spUnit.id);
                    float sPx0 = pad0 > 0f ? 1f / (pad0 * 0.58f) : 50f;
                    float px0 = Mathf.Clamp(sPx0 * 0.2f, 10f, 16f);
                    var orb = host.Markers[spUnit.id].transform.Find("energy/icon");
                    if (orb == null || Math.Abs(orb.localScale.x - px0 * pad0) > 0.005f)
                        throw new Exception("energy orb size (" + (orb != null ? orb.localScale.x : 0f) + " want " + (px0 * pad0) + ")");
                    var eLabel = host.Markers[spUnit.id].transform.Find("energy/label");
                    if (eLabel == null || Math.Abs(eLabel.localScale.x - px0 / 10f) > 0.01f)
                        throw new Exception("energy label scale (" + (eLabel != null ? eLabel.localScale.x : 0f) + ")");
                    var aLabel = host.Markers[spUnit.id].transform.Find("ammoCount/label");
                    if (aLabel == null || Math.Abs(aLabel.localScale.x - px0 / 10f) > 0.01f)
                        throw new Exception("ammo count label scale (" + (aLabel != null ? aLabel.localScale.x : 0f) + ")");
                }
                host.ammoEnergyCount = false;   // 默认关：两行都藏起来
                host.SyncUnits();
                if (host.AmmoCountVisible(spUnit.id) || host.EnergyRowVisible(spUnit.id))
                    throw new Exception("ammo/energy rows should hide with the setting off");
                foreach (var fr in host.Buffer.snaps)
                {
                    if (fr.ammo != null) fr.ammo.Remove((double)spUnit.id);
                    if (fr.energy != null) fr.energy.Remove((double)spUnit.id);
                }
                host.Tick(0.02);

                // 受伤残影（units.js 的 hpGhost）：掉血后浅色条钉在旧血量，再按 0.9·maxHp/秒 回落
                var ghostEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    new Dictionary<string, object> { ["pos"] = new List<object> { 11.0, 8.0 } });
                if (ghostEnemy == null) throw new Exception("could not spawn an enemy for the hp ghost check");
                host.Tick(0.02);
                // 骨架淡入（units.js `swapT`）：刚挂上骨架时色块 / 头像淡出，1/5 秒后骨架完全接管
                float swap0 = host.SwapOf(ghostEnemy.id);
                if (!(swap0 > 0f && swap0 < 1f))
                    throw new Exception("spine swap did not start (" + swap0 + ")");
                var fallbackSr = host.Markers[ghostEnemy.id].transform.Find("block").GetComponent<SpriteRenderer>();
                if (!fallbackSr.enabled) throw new Exception("fallback block hidden mid-swap");
                if (Math.Abs(fallbackSr.color.a - host.UnitAlpha(ghostEnemy.id) * (1f - swap0)) > 0.02f)
                    throw new Exception("fallback block alpha (" + fallbackSr.color.a + ")");
                // 兜底钻石的截图（骨架接管前的那几帧，给人工核对菱形 / 头像 / 外框）
                var fbTex = RenderTexture2D(host, W, H);
                File.WriteAllBytes(Path.Combine(root, "port-3d-fallback.png"), fbTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(fbTex);
                for (int i = 0; i < 6 && host.SwapOf(ghostEnemy.id) < 1f; i++) host.Tick(0.05);
                if (host.SwapOf(ghostEnemy.id) < 1f)
                    throw new Exception("spine swap never finished (" + host.SwapOf(ghostEnemy.id) + ")");
                if (fallbackSr.enabled) throw new Exception("fallback block still drawn after the swap");
                var ghostSrc = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive);
                if (ghostSrc == null) throw new Exception("no operator to damage with (hp ghost)");
                double ghostHpBefore = host.HpGhostOf(ghostEnemy.id);
                if (!(ghostHpBefore >= ghostEnemy.hp - 1e-6))
                    throw new Exception("hp ghost below hp (" + ghostHpBefore + " < " + ghostEnemy.hp + ")");
                // 血条可见性（units.js `showHp`）：敌人满血不画血条，掉血后才出现
                var ghostHpBg = host.Markers[ghostEnemy.id].transform.Find("hpbg");
                float barW = ghostHpBg.localScale.x - 2f * host.HudPxOf(ghostEnemy.id);
                var ghostBar = host.Markers[ghostEnemy.id].transform.Find("hpghost");
                if (ghostBar == null) throw new Exception("no hp ghost child on the marker");
                if (ghostHpBg.gameObject.activeSelf)
                    throw new Exception("full-health enemy still draws an hp bar");
                host.Battle.DealDamage(ghostSrc, ghostEnemy,
                    new DamageInfo { amount = Math.Max(1, ghostEnemy.maxHp * 0.4), type = "phys" });
                host.Tick(0.02);
                double ghostHp = host.HpGhostOf(ghostEnemy.id);
                if (!(ghostHp > ghostEnemy.hp + 1e-6))
                    throw new Exception("hp ghost did not lag behind the loss (" + ghostHp + " vs " + ghostEnemy.hp + ")");
                double ghostFrac = ghostEnemy.maxHp > 0 ? ghostHp / ghostEnemy.maxHp : 0;
                if (Math.Abs(ghostBar.localScale.x - barW * ghostFrac) > 0.02)
                    throw new Exception("hp ghost width (" + ghostBar.localScale.x + " want " + barW * ghostFrac + ")");
                host.Tick(0.1);
                if (!(host.HpGhostOf(ghostEnemy.id) < ghostHp - 1e-6))
                    throw new Exception("hp ghost did not ease down (" + host.HpGhostOf(ghostEnemy.id) + " vs " + ghostHp + ")");
                if (!ghostHpBg.gameObject.activeSelf)   // 渲染时钟追上后血条才出现（快照滞后）
                    throw new Exception("damaged enemy does not draw its hp bar");
                // 受击闪光（units.js `onHit`）：dmg 事件把 `flash` 置 1，模型 tint 混向 #ff8a80，按 6/s 衰减
                if (host.UnitFlashOf(ghostEnemy.id) <= 0f) throw new Exception("hit flash never started");
                host.SyncUnits();
                var flashTint = host.UnitTintOf(ghostEnemy.id);
                if (!(flashTint.r > flashTint.g + 0.1f))
                    throw new Exception("hit flash tint (" + flashTint + ")");
                // 负血池（units.js 的 negFill，斩业星熊「我执」）：快照 `neg` = 0.4 → 血条上一条 40% 的红条
                foreach (var fr in host.Buffer.snaps)
                    (fr.neg ?? (fr.neg = new Dictionary<object, double>()))[(double)ghostEnemy.id] = 0.4;
                host.Tick(0.02);
                var negBar = host.Markers[ghostEnemy.id].transform.Find("hpneg");
                if (negBar == null || !negBar.gameObject.activeSelf)
                    throw new Exception("negative hp pool not drawn");
                if (Math.Abs(negBar.localScale.x - barW * 0.4f) > 0.02f)
                    throw new Exception("negative hp pool width (" + negBar.localScale.x + ")");
                foreach (var fr in host.Buffer.snaps)
                    if (fr.neg != null) fr.neg.Remove((double)ghostEnemy.id);
                host.Tick(0.02);
                if (negBar.gameObject.activeSelf) throw new Exception("negative hp pool did not clear");
                // 护盾条（units.js `_updateHud`）：`shieldBar.position.set(x0, cy - bh/2 - 1)`——在血条**下方**、
                // 与血条同宽、高 `max(1.5, bh·0.35)`（端口此前画在血条上沿）
                host.Battle.AddBuff(ghostEnemy, new Dictionary<string, object>
                {
                    ["key"] = "test:shield", ["duration"] = 999.0, ["shieldHits"] = 1.0,
                });
                host.SyncUnits();
                var shFill = host.Markers[ghostEnemy.id].transform.Find("shfill");
                if (shFill == null || !shFill.gameObject.activeSelf) throw new Exception("shield bar not drawn");
                PortBoardView.BarMetrics(host.Markers[ghostEnemy.id], out var shBw, out var shBh, out var shPad);
                float wantShH = Mathf.Max(1.5f * shPad, shBh * 0.35f);
                if (Math.Abs(shFill.localScale.x - shBw) > 1e-3f)
                    throw new Exception("shield bar width (" + shFill.localScale.x + " want " + shBw + ")");
                if (Math.Abs(shFill.localScale.y - wantShH) > 1e-3f)
                    throw new Exception("shield bar height (" + shFill.localScale.y + " want " + wantShH + ")");
                float wantShY = ghostHpBg.localPosition.y - shBh * 0.5f - shPad;
                if (Math.Abs(shFill.localPosition.y - wantShY) > 1e-3f)
                    throw new Exception("shield bar is not below the hp bar (" + shFill.localPosition.y
                        + " want " + wantShY + ")");
                host.Battle.RemoveBuff(ghostEnemy, "test:shield");
                host.SyncUnits();
                // Boss 血条抖动（units.js sync：`hp < this.hp - 0.5 && isBoss` → shake = 0.25；
                // _updateHud 里 `sx = sin(t·90)·shake·10` 像素，血条整行横移，0.25 秒后归零）
                var bossEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(12.0, 6.0), "tag", "boss"));
                if (bossEnemy == null || !bossEnemy.isBoss) throw new Exception("could not spawn a boss enemy");
                host.Tick(0.02);
                if (host.HudShakePx(bossEnemy.id) != 0f)
                    throw new Exception("boss bar shakes before taking damage");
                var bossBg = host.Markers[bossEnemy.id].transform.Find("hpbg");
                if (bossBg == null) throw new Exception("boss has no hp bar background");
                if (Math.Abs(bossBg.localPosition.x) > 1e-4f)
                    throw new Exception("boss bar starts off-center (" + bossBg.localPosition.x + ")");
                // 血条底衬 0.85 alpha（`units.js` bar(hpBack, 0.85)）；Boss 的填充色是 hpBoss（0xff2d55）
                float wantBgA = 0.85f * host.UnitAlpha(bossEnemy.id);
                if (Math.Abs(bossBg.GetComponent<SpriteRenderer>().color.a - wantBgA) > 0.02f)
                    throw new Exception("hp bar background alpha (" + bossBg.GetComponent<SpriteRenderer>().color.a
                        + " want " + wantBgA + ")");
                var bossFill = host.Markers[bossEnemy.id].transform.Find("hpfill");
                var bossFillCol = bossFill != null ? bossFill.GetComponent<SpriteRenderer>().color : Color.clear;
                if (Math.Abs(bossFillCol.r - 0xff / 255f) > 0.02f || Math.Abs(bossFillCol.g - 0x2d / 255f) > 0.02f)
                    throw new Exception("boss hp fill is not hpBoss (" + bossFillCol + ")");
                host.Battle.DealDamage(ghostSrc, bossEnemy,
                    new DamageInfo { amount = Math.Max(1, bossEnemy.maxHp * 0.2), type = "phys" });
                float bossShake = 0f, bossDx = 0f;
                for (int i = 0; i < 25; i++)
                {
                    host.Tick(0.02);
                    bossShake = Math.Max(bossShake, host.HudShakeLeft(bossEnemy.id));
                    bossDx = Math.Max(bossDx, Math.Abs(bossBg.localPosition.x));
                    if (bossShake > 0f
                        && Math.Abs(bossBg.localPosition.x - host.HudShakePx(bossEnemy.id) * host.HudPxOf(bossEnemy.id)) > 1e-4f)
                        throw new Exception("boss bar offset does not follow the shake ("
                            + bossBg.localPosition.x + " vs " + host.HudShakePx(bossEnemy.id) + " px)");
                }
                if (!(bossShake > 0f && bossShake <= 0.25f))
                    throw new Exception("boss bar shake never started (" + bossShake + ")");
                if (!(bossDx > 0.02f))
                    throw new Exception("boss bar did not move (" + bossDx + ")");
                for (int i = 0; i < 40 && host.HudShakeLeft(bossEnemy.id) > 0f; i++) host.Tick(0.02);
                if (host.HudShakeLeft(bossEnemy.id) > 0f)
                    throw new Exception("boss bar shake never decayed (" + host.HudShakeLeft(bossEnemy.id) + ")");
                host.Tick(0.02);
                if (Math.Abs(bossBg.localPosition.x) > 1e-4f)
                    throw new Exception("boss bar did not return to the center (" + bossBg.localPosition.x + ")");
                // 兜底色块的框色（units.js `_frameColor`）：Boss 用 ENEMY_FRAME.boss；干员按 chess 的 TIER_COLORS[tier]
                var bossFrameWant = PortBoardView.FromRgb((int)Stronghold.Sim.Style.ENEMY_FRAME["boss"]);
                var bossFrameGot = host.UnitFrameColorOf(bossEnemy.id);
                if (Math.Abs(bossFrameGot.r - bossFrameWant.r) > 1e-3f
                    || Math.Abs(bossFrameGot.g - bossFrameWant.g) > 1e-3f
                    || Math.Abs(bossFrameGot.b - bossFrameWant.b) > 1e-3f)
                    throw new Exception("boss fallback frame color (" + bossFrameGot + ")");
                var opFrame = host.UnitFrameColorOf(ghostSrc.id);
                bool tierHit = false;
                foreach (var c in Stronghold.Sim.Style.TIER_COLORS)
                {
                    var col = PortBoardView.FromRgb((int)c);
                    if (Math.Abs(opFrame.r - col.r) < 1e-3f && Math.Abs(opFrame.g - col.g) < 1e-3f
                        && Math.Abs(opFrame.b - col.b) < 1e-3f) { tierHit = true; break; }
                }
                if (!tierHit) throw new Exception("operator fallback frame color is not a tier color (" + opFrame + ")");
                var opBlock = host.Markers[ghostSrc.id].transform.Find("block").GetComponent<SpriteRenderer>();
                var opTint = host.UnitTintOf(ghostSrc.id);
                // 钻石的框色已烘进贴图，渲染器本身只乘 tint
                if (Math.Abs(opBlock.color.r - opTint.r) > 0.02f
                    || Math.Abs(opBlock.color.g - opTint.g) > 0.02f)
                    throw new Exception("fallback diamond tint (" + opBlock.color + ")");
                // 贴图上的外框像素 = 框色（Boss 取 ENEMY_FRAME.boss；x=142 / y=87 落在 7px 外框内）
                var bossBlock = host.Markers[bossEnemy.id].transform.Find("block").GetComponent<SpriteRenderer>();
                var bossTex = bossBlock != null && bossBlock.sprite != null ? bossBlock.sprite.texture : null;
                if (bossTex == null)
                    throw new Exception("boss fallback diamond texture missing");
                var framePx = bossTex.GetPixel(142, 87);
                if (Math.Abs(framePx.r - bossFrameWant.r) > 0.05f || Math.Abs(framePx.g - bossFrameWant.g) > 0.05f
                    || Math.Abs(framePx.b - bossFrameWant.b) > 0.05f)
                    throw new Exception("diamond frame pixel (" + framePx + " want " + bossFrameWant + ")");
                // 外发光是 canvas `shadowBlur = 14`（σ = 7）的高斯尾部：贴图 (154, 80) → 画布 py=79.5、离菱形中心
                // 横移 74.5px，在发光路径（inset 10 → 70px）外 3.54px，期望 alpha = 0.5·erfc(3.54/(7√2)) ≈ 0.307
                // （旧的线性近似会给 0.34）
                var glowPx = bossTex.GetPixel(154, 80);
                if (Math.Abs(glowPx.a - 0.307f) > 0.03f)
                    throw new Exception("diamond glow pixel alpha (" + glowPx.a + " want ~0.307)");
                // 兜底钻石（units.js `diamondTexture` / UNIT.diamond = 0.78 格）：160×176 贴图，本地缩放按 0.78/0.58 反推
                var blockTr = host.Markers[ghostSrc.id].transform.Find("block");
                var blockSprite = blockTr.GetComponent<SpriteRenderer>().sprite;
                if (blockSprite == null || blockSprite.texture == null
                    || blockSprite.texture.width != 160 || blockSprite.texture.height != 176)
                    throw new Exception("fallback diamond texture ("
                        + (blockSprite != null && blockSprite.texture != null
                            ? blockSprite.texture.width + "x" + blockSprite.texture.height : "null") + ")");
                float wantDiamond = 0.78f / (0.58f * blockSprite.bounds.size.x);
                if (Math.Abs(blockTr.localScale.x - wantDiamond) > 0.02f)
                    throw new Exception("fallback diamond scale (" + blockTr.localScale.x + " want " + wantDiamond + ")");
                // 贴图（160×176，底部 16px 留白）的 pivot 在底边；底边高度 = 0.08 − 16/160·0.78 格
                if (Math.Abs(blockSprite.pivot.y) > 0.01f)
                    throw new Exception("fallback diamond pivot (" + blockSprite.pivot.y + ")");
                float wantBase = (0.08f - 16f / 160f * 0.78f) / 0.58f;
                if (Math.Abs(blockTr.localPosition.y - wantBase) > 0.03f / 0.58f + 1e-3f)
                    throw new Exception("fallback diamond bob out of range (" + blockTr.localPosition.y
                        + " want " + wantBase + " ± " + (0.03f / 0.58f) + ")");
                // 非 Boss 掉血不抖（ghostEnemy 刚被打掉 40%）
                if (Math.Abs(host.Markers[ghostEnemy.id].transform.Find("hpbg").localPosition.x) > 1e-4f)
                    throw new Exception("a non-boss bar shakes on damage");
                // 阻挡标记（units.js 的 blockIcon）：被阻挡的敌人在脚下画橙色箭头，按绘制朝向偏 ±0.34 格
                ghostEnemy.blockedBy = ghostSrc;
                host.Tick(0.02);
                if (!host.BlockIconVisible(ghostEnemy.id)) throw new Exception("blocked icon not drawn");
                float blockX = host.BlockIconX(ghostEnemy.id);
                if (Math.Abs(Math.Abs(blockX) - 0.34f / 0.58f) > 1e-3f)
                    throw new Exception("blocked icon offset (" + blockX + ")");
                var blockSr = host.Markers[ghostEnemy.id].transform.Find("blocked").GetComponent<SpriteRenderer>();
                if (Math.Abs(blockSr.color.a - 0.85f * host.UnitAlpha(ghostEnemy.id)) > 0.02f)
                    throw new Exception("blocked icon alpha (" + blockSr.color.a + ")");
                if (Math.Abs(blockSr.transform.localScale.x) < 0.3f)
                    throw new Exception("blocked icon size (" + blockSr.transform.localScale.x + ")");
                // 尺寸 `clamp(s·0.22, 9, 22)` px（此前固定 0.22 格）
                {
                    float pad0 = host.HudPxOf(ghostEnemy.id);
                    float sPx0 = pad0 > 0f ? 1f / (pad0 * 0.58f) : 50f;
                    float want0 = Mathf.Clamp(sPx0 * 0.22f, 9f, 22f) / (sPx0 * 0.58f);
                    if (Math.Abs(Math.Abs(blockSr.transform.localScale.x) - want0) > 0.01f)
                        throw new Exception("blocked icon size (" + Math.Abs(blockSr.transform.localScale.x)
                            + " want " + want0 + ")");
                }
                ghostEnemy.blockedBy = null;
                host.Tick(0.02);
                if (host.BlockIconVisible(ghostEnemy.id)) throw new Exception("blocked icon should hide without a blocker");
                // 朝向楔形（units.js `facingArrow` + fxAtlas 的 chevron）：脚下沿方向 0.36 格、贴图朝右、按方向旋转，
                // 横向方向在垂直轴压到 0.8，alpha 0.9、tint #ff9c33；敌人没有
                var wedgeOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (wedgeOp == null) throw new Exception("no operator for the facing wedge");
                wedgeOp.dir = "UP";
                host.Tick(0.02);
                if (!host.FacingVisible(wedgeOp.id)) throw new Exception("facing wedge not drawn");
                if (Math.Abs(host.FacingRotation(wedgeOp.id) - 90f) > 0.5f)
                    throw new Exception("facing rotation for UP (" + host.FacingRotation(wedgeOp.id) + ")");
                var fscale = host.FacingScale(wedgeOp.id);
                if (Math.Abs(fscale.y - 0.22f / 0.58f) > 1e-3f)
                    throw new Exception("facing perpendicular for UP (" + fscale.y + ")");
                // 3D 机位下 UP 被投影压短：`along ∈ [0.35, 1.2]`，沿贴图 x 轴缩小，且不会比垂直方向长
                if (!(fscale.x >= 0.22f / 0.58f * 0.35f - 1e-3f && fscale.x <= fscale.y + 1e-3f))
                    throw new Exception("facing along for UP (" + fscale.x + ")");
                var fpos = host.FacingPosition(wedgeOp.id);
                if (!(fpos.y > 0.3f) || Math.Abs(fpos.x) > 0.05f)
                    throw new Exception("facing offset for UP (" + fpos + ")");
                var fsr = host.Markers[wedgeOp.id].transform.Find("facing").GetComponent<SpriteRenderer>();
                if (Math.Abs(fsr.color.a - 0.9f * host.UnitAlpha(wedgeOp.id)) > 0.02f)
                    throw new Exception("facing alpha (" + fsr.color.a + ")");
                if (Math.Abs(fsr.color.r - 1f) > 0.01f || Math.Abs(fsr.color.g - 0.612f) > 0.01f)
                    throw new Exception("facing tint is not #ff9c33 (" + fsr.color + ")");
                wedgeOp.dir = "RIGHT";
                host.Tick(0.02);
                if (Math.Abs(host.FacingRotation(wedgeOp.id)) > 0.5f)
                    throw new Exception("facing rotation for RIGHT (" + host.FacingRotation(wedgeOp.id) + ")");
                fscale = host.FacingScale(wedgeOp.id);
                if (Math.Abs(fscale.y - 0.22f / 0.58f * 0.8f) > 1e-3f)
                    throw new Exception("facing perpendicular for RIGHT (" + fscale.y + ")");
                if (Math.Abs(fscale.x - 0.22f / 0.58f) > 0.03f)
                    throw new Exception("facing along for RIGHT (" + fscale.x + ")");
                fpos = host.FacingPosition(wedgeOp.id);
                if (!(fpos.x > 0.3f) || Math.Abs(fpos.y) > 0.05f)
                    throw new Exception("facing offset for RIGHT (" + fpos + ")");
                if (host.FacingVisible(ghostEnemy.id))
                    throw new Exception("enemies must not draw a facing wedge");
                // 精英光环（units.js 的 `aura`）：金卡干员本体下面一层加色 `glow`（#ffc94a，alpha 0.35 ± 0.12）
                var goldUnit = host.Battle.CreateAllyFromInput(host.Battle.players[0], KitShared.M(
                    "chessId", "chess_char_1_01_b", "uid", "smoke_golden", "row", 9.0, "col", 4.0, "dir", "RIGHT"));
                if (goldUnit == null) throw new Exception("golden operator not created");
                host.Tick(0.02);
                if (!host.AuraVisible(goldUnit.id)) throw new Exception("elite aura not drawn");
                var auraSr = host.Markers[goldUnit.id].transform.Find("aura").GetComponent<SpriteRenderer>();
                if (auraSr.sharedMaterial == null || auraSr.sharedMaterial.shader.name != "Port/Additive")
                    throw new Exception("elite aura is not additive");
                if (Math.Abs(auraSr.transform.localScale.x - 1.3f / 0.58f) > 0.01f
                    || Math.Abs(auraSr.transform.localScale.y - 1.9f / 0.58f) > 0.01f)
                    throw new Exception("elite aura size (" + auraSr.transform.localScale + ")");
                float auraAlpha = auraSr.color.a;
                float auraBase = host.UnitAlpha(goldUnit.id);
                if (!(auraAlpha >= 0.23f * auraBase - 0.01f && auraAlpha <= 0.47f * auraBase + 0.01f))
                    throw new Exception("elite aura alpha (" + auraAlpha + ")");
                if (Math.Abs(auraSr.color.r - 1f) > 0.01f || Math.Abs(auraSr.color.g - 0.788f) > 0.01f)
                    throw new Exception("elite aura tint is not #ffc94a (" + auraSr.color + ")");
                // 状态图标行（units.js `_iconKeys`）：标志位（冻结）优先，状态键按加入顺序补，最多 4 枚
                host.Battle.AddBuff(ghostEnemy, new Dictionary<string, object>
                {
                    ["key"] = "test:freeze", ["status"] = "freeze", ["duration"] = 999.0,
                    ["flags"] = new Dictionary<string, object> { ["freeze"] = true },
                });
                host.Battle.AddBuff(ghostEnemy, new Dictionary<string, object>
                {
                    ["key"] = "test:slow", ["status"] = "slow", ["duration"] = 999.0,
                });
                host.Tick(0.02);   // status 事件在这一帧的 SyncUnits 之后才消费
                host.SyncUnits();  // 不推进模拟，直接按新的状态表重画图标行
                // 冻结的模型 tint（units.js：`UF.FROZEN` → 0x9fd4ff，受击闪光再混向 #ff8a80）
                var frozenTint = host.UnitTintOf(ghostEnemy.id);
                var frozenBase = new Color(0x9F / 255f, 0xD4 / 255f, 1f);
                var flashMix = Mathf.Clamp01(host.UnitFlashOf(ghostEnemy.id) * 0.8f);
                var frozenWant = Color.Lerp(frozenBase, new Color(1f, 0x8A / 255f, 0x80 / 255f), flashMix);
                if (Mathf.Max(Mathf.Abs(frozenTint.r - frozenWant.r),
                        Mathf.Max(Mathf.Abs(frozenTint.g - frozenWant.g), Mathf.Abs(frozenTint.b - frozenWant.b))) > 0.03f)
                    throw new Exception("frozen tint (" + frozenTint + " want " + frozenWant + ")");
                // 色块 / 头像的 tint 是另一条规则（units.js update 的 `fallback.tint`）：冻结蓝相同，但受击闪红从**白**混、
                // 用未乘 0.8 的 flash（骨架是 `mixTint(tint, …, flash·0.8)`）
                var frozenBlock = host.UnitBlockTint(ghostEnemy.id);
                float fbFlash = Mathf.Clamp01(host.UnitFlashOf(ghostEnemy.id));
                var frozenBlockWant = fbFlash > 0f
                    ? Color.Lerp(Color.white, new Color(1f, 0x8A / 255f, 0x80 / 255f), fbFlash)
                    : frozenBase;
                if (Mathf.Max(Mathf.Abs(frozenBlock.r - frozenBlockWant.r),
                        Mathf.Max(Mathf.Abs(frozenBlock.g - frozenBlockWant.g),
                            Mathf.Abs(frozenBlock.b - frozenBlockWant.b))) > 0.03f)
                    throw new Exception("fallback frozen tint (" + frozenBlock + " want " + frozenBlockWant + ")");
                host.FlashUnit(ghostEnemy.id);
                host.SyncUnits();   // 不推进时钟：flash 仍是 1
                var flashBlock = host.UnitBlockTint(ghostEnemy.id);
                var flashBlockWant = new Color(1f, 0x8A / 255f, 0x80 / 255f);
                if (Mathf.Max(Mathf.Abs(flashBlock.r - flashBlockWant.r),
                        Mathf.Max(Mathf.Abs(flashBlock.g - flashBlockWant.g),
                            Mathf.Abs(flashBlock.b - flashBlockWant.b))) > 0.03f)
                    throw new Exception("fallback flash tint (" + flashBlock + " want " + flashBlockWant + ")");
                if (!host.StatusIconsVisible(ghostEnemy.id)) throw new Exception("status icons not drawn");
                var iconKeys = host.StatusIconKeysOf(ghostEnemy.id).Split(',');
                if (Array.IndexOf(iconKeys, "freeze") < 0 || Array.IndexOf(iconKeys, "slow") < 0)
                    throw new Exception("status icon keys (" + host.StatusIconKeysOf(ghostEnemy.id) + "; raw=" 
                        + string.Join("|", host.Fx.StatusKeysOf(ghostEnemy.id) ?? new List<string>()) + ")");
                // 图标大小 `clamp(s·0.26, 12, 26)` px：用该单位的 1px 反推 s
                float iconPad = host.HudPxOf(ghostEnemy.id);
                float iconSpx = iconPad > 0f ? 1f / (iconPad * 0.58f) : 50f;
                float wantIcon = Mathf.Clamp(iconSpx * 0.26f, 12f, 26f) / (iconSpx * 0.58f);
                if (Math.Abs(host.StatusIconScale(ghostEnemy.id) - wantIcon) > 1e-3f)
                    throw new Exception("status icon size (" + host.StatusIconScale(ghostEnemy.id) + " want " + wantIcon + ")");
                var statusRow = host.Markers[ghostEnemy.id].transform.Find("statusIcons");
                if (statusRow == null) throw new Exception("status icon row missing");
                int slots = 0;
                foreach (Transform c in statusRow)
                    if (c.gameObject.activeSelf)
                    {
                        if (c.GetComponent<SpriteRenderer>().sprite == null)
                            throw new Exception("status icon has no sprite (" + c.name + ")");
                        slots++;
                    }
                if (slots != iconKeys.Length) throw new Exception("status icon slots (" + slots + "/" + iconKeys.Length + ")");
                foreach (var key in iconKeys)
                    if (PortStatusIcons.Get(key) == null) throw new Exception("status icon texture missing for " + key);
                host.Battle.RemoveBuff(ghostEnemy, "test:freeze");
                host.Battle.RemoveBuff(ghostEnemy, "test:slow");
                host.Tick(0.02);   // off 事件同样晚一帧
                host.SyncUnits();
                if (host.StatusIconsVisible(ghostEnemy.id))
                    throw new Exception("status icons did not clear (" + host.StatusIconKeysOf(ghostEnemy.id) + ")");

                // 元素量表（units.js `_updateElementBar`）：血条下方一枚元素圆盘 + 到血条右端的回填条。
                // 直接给插值缓冲里每一帧的该单位元组补上 `elem`（[el, fill, until, dur]），等价于服务端 b.snap 的 elem 行。
                var elUnit = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (elUnit == null) throw new Exception("no operator for the element bar check");
                void InjectElem(string el, double fill, double until, double dur)
                {
                    foreach (var fr in host.Buffer.snaps)
                    {
                        if (!fr.units.TryGetValue((double)elUnit.id, out var tup)) continue;
                        while (tup.Count > 9) tup.RemoveAt(tup.Count - 1);
                        tup.Add(el); tup.Add(fill); tup.Add(until); tup.Add(dur);
                    }
                }
                // 爆发冷却中：条按元素亮色回填（k = 1 − 剩余 / 全程），圆盘 alpha 在 0.45…1 之间脉动
                double elDur = 1.0, elUntil = host.Buffer.renderT + 0.5;
                InjectElem("burn", 1.0, elUntil, elDur);
                host.Tick(0.02);
                if (!host.ElementBarVisible(elUnit.id)) throw new Exception("element bar not drawn");
                if (host.ElementColorId(elUnit.id) != "burn")
                    throw new Exception("element disc is " + host.ElementColorId(elUnit.id));
                double expK = Math.Min(1, Math.Max(0, 1 - (elUntil - host.Buffer.renderT) / elDur));
                if (Math.Abs(host.ElementFill(elUnit.id) - expK) > 0.03)
                    throw new Exception("element refill " + host.ElementFill(elUnit.id) + " want " + expK);
                var elTint = host.ElementFillColor(elUnit.id);
                if (Math.Abs(elTint.r - 0xe0 / 255f) > 0.02 || Math.Abs(elTint.g - 0x63 / 255f) > 0.02)
                    throw new Exception("cooling fill is not the element tint (" + elTint + ")");
                float elAlpha = host.ElementDiscAlpha(elUnit.id);
                if (!(elAlpha >= 0.4f && elAlpha <= 1.0f))
                    throw new Exception("element disc does not pulse while cooling (" + elAlpha + ")");
                // 狼影 pips（units.js `_updateWolfPips`，快照 `wolves` = [left, max]）：血条正下方一排菱形，
                // 前 left 枚点亮，其余压暗；元素量表要排到这一行下面。
                var elDisc = host.Markers[elUnit.id].transform.Find("elbar/eldisc");
                if (elDisc == null) throw new Exception("element disc missing");
                // 圆盘直径 `clamp(s·0.15, 8, 15)` 像素（敌人 ×0.8）：用该单位的 1px 反推 s
                float elPad = host.HudPxOf(elUnit.id);
                float elSpx = elPad > 0f ? 1f / (elPad * 0.58f) : 50f;
                float wantDisc = Mathf.Clamp(elSpx * 0.15f, 8f, 15f) * (elUnit.side == "enemy" ? 0.8f : 1f) / (elSpx * 0.58f);
                if (Math.Abs(host.ElementDiscSize(elUnit.id) - wantDisc) > 1e-3f)
                    throw new Exception("element disc size (" + host.ElementDiscSize(elUnit.id) + " want " + wantDisc + ")");
                // 圆盘里的官方字形（textures.js `drawElementGlyph`）：四种元素各有字形且互不相同，敌人盘是纯色
                foreach (var glyphEl in new[] { "neural", "erosion", "burn", "apoptosis" })
                {
                    int gp = host.ElementGlyphPixels(glyphEl);
                    if (gp < 40) throw new Exception("element glyph missing: " + glyphEl + " (" + gp + ")");
                    if (host.ElementGlyphPixels(glyphEl, true) != 0)
                        throw new Exception("enemy disc should stay plain (" + glyphEl + ": "
                            + host.ElementGlyphPixels(glyphEl, true) + ")");
                }
                var glyphHashes = new HashSet<int>();
                foreach (var glyphEl in new[] { "neural", "erosion", "burn", "apoptosis" })
                    if (!glyphHashes.Add(host.ElementGlyphHash(glyphEl)))
                        throw new Exception("element glyphs are not distinct (" + glyphEl + ")");
                if (elDisc.GetComponent<SpriteRenderer>().sprite == null)
                    throw new Exception("element disc sprite missing");
                float elY0 = elDisc.localPosition.y;
                foreach (var fr in host.Buffer.snaps)
                {
                    (fr.wolves ?? (fr.wolves = new Dictionary<object, List<object>>()))[(double)elUnit.id]
                        = new List<object> { 2.0, 4.0 };
                }
                host.Tick(0.02);
                if (!host.WolfPipsVisible(elUnit.id)) throw new Exception("wolf pips not drawn");
                if (host.WolfPipsMax(elUnit.id) != 4 || host.WolfPipsLit(elUnit.id) != 2)
                    throw new Exception("wolf pips " + host.WolfPipsLit(elUnit.id) + "/" + host.WolfPipsMax(elUnit.id));
                var wolfGo = host.Markers[elUnit.id].transform.Find("wolfpips");
                int wolfOn = 0, wolfLit = 0, wolfBack = 0;
                float wolfPad = host.HudPxOf(elUnit.id);
                float wolfS = wolfPad > 0f ? 1f / (wolfPad * 0.58f) : 50f;
                float wolfSide = Mathf.Clamp(wolfS * 0.1f, 5f, 9f) / (wolfS * 0.58f) / 1.41421356f;
                foreach (Transform c in wolfGo)
                {
                    if (!c.gameObject.activeSelf) continue;
                    if (c.name.StartsWith("lit"))
                    {
                        wolfOn++;
                        float la = c.GetComponent<SpriteRenderer>().color.a;
                        if (Math.Abs(la - host.UnitAlpha(elUnit.id)) < 0.02f) wolfLit++;
                        if (Math.Abs(c.localScale.x - wolfSide) > 0.02f)
                            throw new Exception("wolf pip size (" + c.localScale.x + " want " + wolfSide + ")");
                        if (Math.Abs(c.localRotation.eulerAngles.z - 45f) > 0.5f)
                            throw new Exception("wolf pip is not a diamond (" + c.localRotation.eulerAngles.z + ")");
                    }
                    else if (c.name.StartsWith("back")) wolfBack++;
                }
                if (wolfOn != 4 || wolfLit != 2 || wolfBack != 4)
                    throw new Exception("wolf pip sprites " + wolfOn + "/" + wolfLit + "/" + wolfBack);
                float elY1 = elDisc.localPosition.y;
                if (!(elY0 - elY1 > 0.2f && elY0 - elY1 < 0.4f))
                    throw new Exception("element row did not move below the wolf pips (" + elY0 + " -> " + elY1 + ")");
                // 金币行（units.js `_updateCoins`，快照 `coins` = [n, max]）：金币图标 + n/max 金色数字，
                // 排在狼影行下面，元素量表再往下让开一行。
                foreach (var fr in host.Buffer.snaps)
                {
                    (fr.coins ?? (fr.coins = new Dictionary<object, List<object>>()))[(double)elUnit.id]
                        = new List<object> { 3.0, 5.0 };
                }
                host.Tick(0.02);
                if (!host.CoinRowVisible(elUnit.id)) throw new Exception("coin row not drawn");
                if (host.CoinRowText(elUnit.id) != "3/5")
                    throw new Exception("coin row text (" + host.CoinRowText(elUnit.id) + ")");
                float elY2 = elDisc.localPosition.y;
                if (!(elY1 - elY2 > 0.45f && elY1 - elY2 < 0.8f))
                    throw new Exception("element row did not move below the coin row (" + elY1 + " -> " + elY2 + ")");
                var coinIcon = host.Markers[elUnit.id].transform.Find("coins/icon");
                float coinLabelH = host.Markers[elUnit.id].transform.Find("coins/label")
                    .GetComponent<MeshRenderer>().bounds.size.y;
                if (!(coinLabelH > 0.1f && coinLabelH < 0.35f))
                    throw new Exception("coin label size (" + coinLabelH + ")");
                if (coinIcon == null || coinIcon.GetComponent<SpriteRenderer>().color.a < 0.9f)
                    throw new Exception("coin icon missing or transparent");
                // 金币图标 / 文字按 `clamp(s·0.2, 10, 16)` 像素缩放（文字按 10px 标定）
                {
                    float pad0 = host.HudPxOf(elUnit.id);
                    float sPx0 = pad0 > 0f ? 1f / (pad0 * 0.58f) : 50f;
                    float px0 = Mathf.Clamp(sPx0 * 0.2f, 10f, 16f);
                    if (coinIcon != null && Math.Abs(coinIcon.localScale.x - px0 * pad0) > 0.005f)
                        throw new Exception("coin icon size (" + coinIcon.localScale.x + " want " + (px0 * pad0) + ")");
                    var cLabel = host.Markers[elUnit.id].transform.Find("coins/label");
                    if (cLabel == null || Math.Abs(cLabel.localScale.x - px0 / 10f) > 0.01f)
                        throw new Exception("coin label scale (" + (cLabel != null ? cLabel.localScale.x : 0f) + ")");
                    // PIXI.Text 的 3px 深色描边：8 向副本，文字与透明度跟着标签
                    var strokeRoot = cLabel != null ? cLabel.Find("stroke") : null;
                    if (strokeRoot == null || strokeRoot.childCount != 8)
                        throw new Exception("coin label stroke missing (" + (strokeRoot != null ? strokeRoot.childCount : 0) + ")");
                    var s0 = strokeRoot.GetChild(0).GetComponent<TextMesh>();
                    if (s0 == null || s0.text != "3/5" || Math.Abs(s0.color.a - host.UnitAlpha(elUnit.id)) > 0.05f)
                        throw new Exception("coin label stroke (" + (s0 != null ? s0.text + "/" + s0.color.a : "null") + ")");
                }
                // 没有 wolves / coins 行就整行藏起来，元素量表回到血条正下方
                foreach (var fr in host.Buffer.snaps)
                {
                    if (fr.wolves != null) fr.wolves.Remove((double)elUnit.id);
                    if (fr.coins != null) fr.coins.Remove((double)elUnit.id);
                }
                host.Tick(0.02);
                if (host.WolfPipsVisible(elUnit.id)) throw new Exception("wolf pips should hide without a wolves row");
                if (host.CoinRowVisible(elUnit.id)) throw new Exception("coin row should hide without a coins row");
                if (Math.Abs(elDisc.localPosition.y - elY0) > 0.02f)
                    throw new Exception("element row did not move back up (" + elDisc.localPosition.y + " vs " + elY0 + ")");
                // 平常（没有冷却）：白条、长度 = 1 − 元素值
                InjectElem("neural", 0.25, 0.0, 0.0);
                host.Tick(0.02);
                if (Math.Abs(host.ElementFill(elUnit.id) - 0.75f) > 0.03)
                    throw new Exception("element value bar " + host.ElementFill(elUnit.id));
                if (host.ElementColorId(elUnit.id) != "neural")
                    throw new Exception("element disc did not switch (" + host.ElementColorId(elUnit.id) + ")");
                var elFillCol = host.ElementFillColor(elUnit.id);
                if (elFillCol.r < 0.95f || elFillCol.g < 0.95f || elFillCol.b < 0.95f)
                    throw new Exception("element value fill is not white (" + elFillCol + ")");
                if (Math.Abs(host.ElementDiscAlpha(elUnit.id) - host.UnitAlpha(elUnit.id)) > 0.01f)
                    throw new Exception("element disc pulses without a cooldown (" + host.ElementDiscAlpha(elUnit.id) + ")");
                // 快照里没有 elem 行：整行藏起来
                foreach (var fr in host.Buffer.snaps)
                    if (fr.units.TryGetValue((double)elUnit.id, out var tup))
                        while (tup.Count > 9) tup.RemoveAt(tup.Count - 1);
                host.Tick(0.02);
                if (host.ElementBarVisible(elUnit.id)) throw new Exception("element bar should hide without an elem row");


                // 推拉（battle/displacement.js 的 displace fx → units.js slideTo）：视图先钉在原格，再滑到目标格
                var pushEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    new Dictionary<string, object> { ["pos"] = new List<object> { 10.0, 8.0 } });
                if (pushEnemy == null) throw new Exception("could not spawn an enemy for the displace check");
                host.Tick(0.05);
                double viewX0 = host.ViewPositionOf(pushEnemy.id).x;
                double movedTiles = 0;
                foreach (var d in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0) })
                {
                    // 用 Push（会顺带失衡，敌人不会立刻走回去），不是裸 Displace
                    movedTiles = host.Battle.Push(pushEnemy, 0.0, new Dictionary<string, object>
                    {
                        ["dir"] = new Dictionary<string, object> { ["x"] = d.Item1, ["y"] = d.Item2 },
                    });
                    if (movedTiles > 0) break;
                }
                if (!(movedTiles > 0)) throw new Exception("enemy was not pushed (at " + pushEnemy.x + "," + pushEnemy.y + ")");
                host.Tick(0.02);
                if (!host.Sliding(pushEnemy.id)) throw new Exception("displace did not start a slide");
                host.Tick(0.02);   // 事件是在这一帧的 SyncUnits 之后才被消费的：下一帧才看得到「钉在起点」
                var range = host.SlideRangeOf(pushEnemy.id);
                if (Math.Abs(range.x0 - viewX0) > 1.0)
                    throw new Exception("slide origin is not near the drawn position (" + range.x0 + " vs " + viewX0 + ")");
                if (Math.Abs(range.x1 - pushEnemy.x) > 0.15)
                    throw new Exception("slide destination is not the displaced position (" + range.x1 + " vs " + pushEnemy.x + ")");
                var held = host.ViewPositionOf(pushEnemy.id);
                if (Math.Abs(held.x - range.x0) > 0.05 || Math.Abs(held.y - range.y0) > 0.05)
                    throw new Exception("slide did not hold at the origin (" + held + " vs " + range + ")");
                // 滑行真的在推进（朝目标方向走了）：推的方向可能是 ±x；渲染时钟追上目标快照前先钉着
                double sign = range.x1 >= range.x0 ? 1 : -1;
                bool advanced = false;
                for (int i = 0; i < 20 && host.Sliding(pushEnemy.id); i++)
                {
                    host.Tick(0.05);
                    double xx = host.ViewPositionOf(pushEnemy.id).x;
                    if ((xx - range.x0) * sign > 0.05) { advanced = true; break; }
                }
                if (!advanced)
                    throw new Exception("slide did not advance (" + range.x0 + " -> "
                        + host.ViewPositionOf(pushEnemy.id).x + ", dest " + range.x1 + ")");
                for (int i = 0; i < 40 && host.Sliding(pushEnemy.id); i++) host.Tick(0.05);
                if (host.Sliding(pushEnemy.id)) throw new Exception("slide never finished");

                // 飞行单位悬浮（units.js `FLY_HOVER = 1.3`，6/s 缓动；走路的不浮）
                var flyer = host.Battle.SpawnEnemy("enemy_1005_yokai",
                    new Dictionary<string, object> { ["pos"] = new List<object> { 10.0, 13.0 } });
                if (flyer == null) throw new Exception("could not spawn a flying enemy");
                for (int i = 0; i < 12; i++) host.Tick(0.1);
                float flyHover = host.UnitHover(flyer.id);
                if (flyHover < 1.1f) throw new Exception("flying enemy does not hover (" + flyHover + ")");
                var flyMarker = host.Markers[flyer.id];
                if (Math.Abs(flyMarker.transform.position.y - (host.UnitZOf(flyer.id) + host.UnitHover(flyer.id))) > 0.05f)
                    throw new Exception("hover not applied to the marker (" + flyMarker.transform.position.y + ")");
                // 悬浮高度也要进官方特效的视图（wiring 的挂点 / 技能光环按 `z + v.hover` 算）
                var flyerView = host.Fx.ViewDictOf(flyer.id);
                if (flyerView == null || Math.Abs(Convert.ToDouble(flyerView["hover"]) - flyHover) > 0.05)
                    throw new Exception("flyer hover not exposed to the fx view");
                var flyerSim = host.Fx.Sim.ViewOf(flyer.id);
                if (flyerSim != null)
                {
                    if (Math.Abs(flyerSim.hover - flyHover) > 0.05)
                        throw new Exception("flyer hover not in the FxSim view");
                }
                else if (flyer.alive)
                    throw new Exception("live flyer missing from the FxSim views");
                if (host.UnitHover(pushEnemy.id) > 0.01f)
                    throw new Exception("a walking enemy hovers (" + host.UnitHover(pushEnemy.id) + ")");
                // 脚下影子（units.js 的 shadow：贴地、0.5 × alpha；飞行单位的影子留在地面）
                var flyShadow = host.ShadowOf(flyer.id);
                if (flyShadow == null || !flyShadow.activeSelf) throw new Exception("no ground shadow under the flyer");
                if (Math.Abs(flyShadow.transform.position.y - (flyMarker.transform.position.y - host.UnitHover(flyer.id))) > 0.2f)
                    throw new Exception("flyer shadow is not on the ground (" + flyShadow.transform.position.y + ")");
                if (Math.Abs(flyShadow.GetComponent<SpriteRenderer>().color.a - 0.5f) > 0.05f)
                    throw new Exception("shadow alpha (" + flyShadow.GetComponent<SpriteRenderer>().color.a + ")");
                if (host.ShadowOf(pushEnemy.id) == null) throw new Exception("walking enemy has no shadow");

                // 3D 装置单位（units.js DeviceView）：箱子 / 炮台画成真实盒 + 炮台头；死亡时碎裂收缩
                var devRect = new Stronghold.Sim.Rect(9, 12, 0, 10);
                int cRow = -1, cCol = -1, tRow = -1, tCol = -1;
                for (int r = devRect.r0; r <= devRect.r1; r++)
                    for (int c = devRect.c0; c <= devRect.c1; c++)
                    {
                        if (!host.Battle.grid.InRect(r, c) || host.Battle.UnitAt(r, c) != null) continue;
                        if (cRow < 0) { cRow = r; cCol = c; }
                        else if (tRow < 0) { tRow = r; tCol = c; }
                    }
                if (tRow < 0) throw new Exception("no free tiles for the device views");
                var crateUnit = host.Battle.SpawnDevice("trap_1105_accrate", cRow, cCol);
                var turretUnit = host.Battle.SpawnDevice("trap_1104_aclasert", tRow, tCol);
                host.Tick(0.05);
                if (crateUnit == null || turretUnit == null)
                    throw new Exception("device units not spawned (" + (crateUnit != null) + "/" + (turretUnit != null) + ")");
                if (host.DeviceUnits < 2) throw new Exception("device views not built (" + host.DeviceUnits + ")");
                if (host.DeviceBoxVerts <= 0) throw new Exception("device boxes have no geometry");
                if (host.DeviceTurretHeads != 1) throw new Exception("turret head not built (" + host.DeviceTurretHeads + ")");
                foreach (var du in new[] { crateUnit, turretUnit })
                {
                    var boxGo = host.DeviceBoxOf(du.id);
                    if (boxGo == null) throw new Exception("no box for device " + du.defId);
                    var mf = boxGo.GetComponent<MeshFilter>();
                    var mr = boxGo.GetComponent<MeshRenderer>();
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)
                        throw new Exception("device box mesh empty for " + du.defId);
                    if (mr == null || !mr.enabled) throw new Exception("device box not rendered for " + du.defId);
                    if (boxGo.transform.localScale.x < 0.99f)
                        throw new Exception("device box shrank before dying (" + boxGo.transform.localScale + ")");
                }
                // HUD 锚点：标记摆在盒顶 + 0.35 的世界点上（`units.js` DeviceView 的投影点），血条本地偏移为 0
                if (!host.Markers.TryGetValue(crateUnit.id, out var crateMarker))
                    throw new Exception("no marker for the crate device");
                var hpBg = crateMarker.transform.Find("hpbg");
                if (hpBg == null || Math.Abs(hpBg.localPosition.y) > 1e-4f)
                    throw new Exception("device hp bar should sit on the hud anchor (local y="
                        + (hpBg != null ? hpBg.localPosition.y : 0f) + ")");
                var crateBoxRoot = host.DeviceBoxOf(crateUnit.id);
                if (crateBoxRoot == null) throw new Exception("no box root for the crate device");
                float wantMarkerY = crateBoxRoot.transform.position.y + PortBoard3D.SpecOf("trap_1105_accrate").height + 0.35f;
                if (Math.Abs(crateMarker.transform.position.y - wantMarkerY) > 0.02f)
                    throw new Exception("device hud anchor y (" + crateMarker.transform.position.y
                        + " want " + wantMarkerY + ")");
                // 装置血条只在掉血后画（DeviceView.update 的 `show = alive && hp < maxHp - 0.5`）
                if (hpBg.gameObject.activeSelf) throw new Exception("full-health device still draws an hp bar");
                host.Battle.DealDamage(ghostSrc, crateUnit,
                    new DamageInfo { amount = Math.Max(1, crateUnit.maxHp * 0.4), type = "true" });
                host.Battle.DealDamage(ghostSrc, turretUnit,
                    new DamageInfo { amount = Math.Max(1, turretUnit.maxHp * 0.4), type = "true" });
                host.Tick(0.15);
                if (!hpBg.gameObject.activeSelf) throw new Exception("damaged device does not draw its hp bar");
                // 尺寸 `bw = clamp(s·0.7, 24, 90)`、`bh = clamp(s·0.06, 3, 6)`，s 取盒顶 + 0.35 处的像素/格
                float devPad = host.HudPxOf(crateUnit.id);
                float devS = devPad > 0f ? 1f / (devPad * 0.58f) : 50f;
                float wantW = Mathf.Clamp(devS * 0.7f, 24f, 90f) / (devS * 0.58f);
                float wantH = Mathf.Clamp(devS * 0.06f, 3f, 6f) / (devS * 0.58f);
                if (Math.Abs(hpBg.localScale.x - (wantW + 2f * devPad)) > 0.02f)
                    throw new Exception("device hp bar width (" + hpBg.localScale.x + " want " + (wantW + 2f * devPad) + ")");
                if (Math.Abs(hpBg.localScale.y - (wantH + 2f * devPad)) > 0.02f)
                    throw new Exception("device hp bar height (" + hpBg.localScale.y + " want " + (wantH + 2f * devPad) + ")");
                // 填充色：箱子等用 0xe0b877，炮台用 COLORS.hpAlly（DeviceView 构造函数的 hpFill）
                var crateFill = crateMarker.transform.Find("hpfill").GetComponent<SpriteRenderer>();
                var turretFill = host.Markers[turretUnit.id].transform.Find("hpfill").GetComponent<SpriteRenderer>();
                var wantCrate = PortBoardView.FromRgb(0xe0b877);
                var wantTurret = PortBoardView.Palette("hpAlly");
                if (Math.Abs(crateFill.color.r - wantCrate.r) > 1e-3f || Math.Abs(crateFill.color.g - wantCrate.g) > 1e-3f
                    || Math.Abs(crateFill.color.b - wantCrate.b) > 1e-3f)
                    throw new Exception("crate hp fill tint (" + crateFill.color + ")");
                if (Math.Abs(turretFill.color.g - wantTurret.g) > 1e-3f || Math.Abs(turretFill.color.b - wantTurret.b) > 1e-3f)
                    throw new Exception("turret hp fill tint (" + turretFill.color + ")");
                // 留一张装置（箱子 + 炮台）在场上的截图给人工核对
                var devTex = RenderTexture2D(host, W, H);
                File.WriteAllBytes(Path.Combine(root, "port-3d-devices.png"), devTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(devTex);
                // 炮台开火：注一次 atk → 炮口闪光（fire > 0）
                var aimTarget = host.Battle.units.Find(x => x.side == "enemy")
                    ?? host.Battle.units.Find(x => x.side == "ally" && x.kind != "device");
                if (aimTarget == null) throw new Exception("no unit for the turret aim (units=" + host.Battle.units.Count + ")");
                host.Battle.Ev(new List<object> { "atk", (double)turretUnit.id, (double)aimTarget.id, "none" });
                host.Tick(0.05);
                if (host.DeviceTurretFire(turretUnit.id) <= 0) throw new Exception("turret never fired");
                // 碎裂：打死箱子 → 收缩 0.45 秒后盒子消失，crateBreak 粒子放一次
                host.Battle.Kill(crateUnit);
                host.Tick(0.1);
                if (host.DeviceBreaks <= 0) throw new Exception("device break never started");
                if (host.Fx.CrateBreaks <= 0) throw new Exception("crateBreak particles never spawned");
                // 碎裂窗口里盒子换成透明的淡出材质（units.js 的 `box.update(..., { alpha: k })`）
                host.Tick(0.1);
                float boxAlpha = host.DeviceBoxAlpha(crateUnit.id);
                if (!(boxAlpha > 0f && boxAlpha < 0.95f))
                    throw new Exception("device box does not fade (" + boxAlpha + ")");
                if (!host.DeviceFadeReady(crateUnit.id))
                    throw new Exception("device fade material not applied (Port/BoardLitFade + theme texture)");
                for (int i = 0; i < 8; i++) host.Tick(0.1);
                if (host.DeviceBoxOf(crateUnit.id) != null)
                    throw new Exception("dead device box never removed");

                // 技能动作：把一名干员的技能置为激活 → 应切到 skill.begin/loop；置回后必须退出站姿
                var skillOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.skill != null);
                if (skillOp == null) throw new Exception("no ally with a skill for the spine skill check");
                skillOp.skill.active = true;
                skillOp.skill.timeLeft = 1.0;
                host.Tick(0.05);
                if (host.SpineSkillClips <= 0) throw new Exception("spine skill clip never started");
                if (host.SpineSkillHeld <= 0) throw new Exception("spine skill stance not held");
                skillOp.skill.active = false;
                skillOp.skill.timeLeft = 0;
                // 关掉技能：有 `end` 就先播完收尾窗口、瞬发技能先播完整遍（`spine.js setSkill(false)` 两支），然后才放开基础动作
                for (int i = 0; i < 40 && host.SpineSkillHeld != 0; i++) host.Tick(0.1);
                if (host.SpineSkillHeld != 0) throw new Exception("spine skill stance did not end");

                // 攻击落地（`spine.js update` 的 attack 支）：技能开着时攻击片段就是技能角色，窗口走完回技能自己的
                // idle（`_skillIdle()`：Skill_2_Idle 这类）；关掉技能后普通攻击要播一次 `anims.attack.end` 再回 Idle。
                host.SkillProbe(skillOp.id, true);
                if (host.SpineSkillHeld <= 0) throw new Exception("skill probe did not hold a stance");
                string wantSkillIdle = host.SkillIdleClipOf(skillOp.id);
                if (string.IsNullOrEmpty(wantSkillIdle))
                    throw new Exception("demo operator has no distinct skill idle clip");
                int skillIdleRests = host.SpineRestSkillIdle;
                string restProbe = host.AttackRestProbe(skillOp.id);
                if (host.SpineRestSkillIdle != skillIdleRests + 1)
                    throw new Exception("attack never rested into the skill idle (" + host.SpineRestSkillIdle
                        + "; probe " + restProbe + ", state " + host.SkillStateReport(skillOp.id)
                        + ", clip " + host.SpineClipOf(skillOp.id) + ", held=" + host.SpineSkillHeld + ")");
                if (host.RestKindOf(skillOp.id) != "skillIdle" || host.RestClipOf(skillOp.id) != wantSkillIdle)
                    throw new Exception("attack rest is " + host.RestKindOf(skillOp.id) + "/"
                        + host.RestClipOf(skillOp.id) + " (want skillIdle/" + wantSkillIdle + ")");
                if (host.SpineClipOf(skillOp.id) != wantSkillIdle)
                    throw new Exception("skill idle rest did not reach the track (" + host.SpineClipOf(skillOp.id) + ")");
                host.SkillProbe(skillOp.id, false);
                // 普通攻击：窗口走完后先播一次 `anims.attack.end`，再排基础动作（这里走真实的时钟推进）
                string wantEnd = host.AttackEndClipOf(skillOp.id);
                if (string.IsNullOrEmpty(wantEnd)) throw new Exception("demo attack has no end clip");
                int endRests = host.SpineRestEnd;
                host.PlayUnitAttack(skillOp);
                for (int i = 0; i < 60 && host.SpineRestEnd == endRests; i++) host.Tick(0.1);
                if (host.SpineRestEnd == endRests) throw new Exception("normal attack never played its end clip");
                if (host.RestKindOf(skillOp.id) != "end" || host.RestClipOf(skillOp.id) != wantEnd)
                    throw new Exception("normal attack rest is " + host.RestKindOf(skillOp.id) + "/"
                        + host.RestClipOf(skillOp.id) + " (want end/" + wantEnd + ")");

                // 技能切到的攻击片段（spine.js `_attackClip` 的 mode 分支 + render/units.js 注入的 `skillAttackMode`）：
                // 索引里只有 char_423_blemsh 有已验证映射 —— S3 的模式键就是技能 loop（Skill_3），S2 的模式键是 `Attack`
                // （朝下时换成 `attackDown` 的 Attack_Down）。单独开一场，免得影响主战斗的时间线。
                var bmGo = new GameObject("PortBlemishineBoard");
                var bmHost = bmGo.AddComponent<PortBattleHost>();
                bmHost.use3D = true;
                bmHost.prepMode = false;
                bmHost.specJson = "{\"v\":1,\"kind\":\"normal\",\"seed\":7,\"stageId\":\"act1autochess_m01\","
                    + "\"timeLimit\":30,\"players\":[{\"playerId\":\"p1\",\"dp\":99,\"units\":[{\"chessId\":\"chess_char_3_12_a\","
                    + "\"uid\":\"u1\",\"row\":10,\"col\":4,\"dir\":\"RIGHT\"}]}],\"spawns\":[],\"routes\":[],"
                    + "\"flags\":{},\"enemyOverrides\":{},\"content\":\"generic\"}";
                bmHost.Start();
                // 宿主接线：m01 有官方场景包 → 换掉程序化棋盘（`PortScenePack.Exists` 的分支）
                if (bmHost.OfficialBoard || bmHost.TileCount <= 0 || PortBoard3D.LastSceneMeshes <= 0)
                    throw new Exception("official scene board was not built by the host (tiles=" + bmHost.TileCount
                        + ", meshes=" + PortBoard3D.LastSceneMeshes + ")");
                if (bmHost.Board == null || bmHost.Board.Tile(10, 4) == null)
                    throw new Exception("official scene host has no board grid at the operator's tile");
                bmHost.Battle.timeLimit = 300;
                bmHost.Battle.autoFinish = false;
                bmHost.SetViewport(W, H);
                for (int i = 0; i < 6; i++) bmHost.Tick(0.1);
                // 官方场景 + 战斗宿主整场快照（人工核对 + 非空断言）：场景网格、台板、单位、HUD 要一起画出来
                {
                    var sceneTex = RenderTexture2D(bmHost, W, H);
                    File.WriteAllBytes(Path.Combine(root, "port-scene-battle.png"), sceneTex.EncodeToPNG());
                    var spx = sceneTex.GetPixels32();
                    var scolors = new HashSet<int>();
                    long slum = 0;
                    for (int i = 0; i < spx.Length; i++)
                    {
                        scolors.Add(spx[i].r << 16 | spx[i].g << 8 | spx[i].b);
                        slum += spx[i].r + spx[i].g + spx[i].b;
                    }
                    if (scolors.Count < 40) throw new Exception("official scene battle render looks blank (" + scolors.Count + " colors)");
                    if (slum / spx.Length < 60) throw new Exception("official scene battle render is too dark (" + (slum / spx.Length) + ")");
                    UnityEngine.Object.DestroyImmediate(sceneTex);
                }
                var bmOp = bmHost.Battle.allyUnits.Find(x => x.kind == "op");
                if (bmOp == null) throw new Exception("no blemishine unit for the skill mode check");
                if (bmHost.SpineClipOf(bmOp.id) == null) throw new Exception("blemishine has no spine model");
                bmHost.SkillProbe(bmOp.id, true);
                bmHost.PlayUnitAttack(bmOp);
                if (bmHost.SpineClipOf(bmOp.id) != "Skill_3")
                    throw new Exception("S3 attack clip is " + bmHost.SpineClipOf(bmOp.id) + " (want Skill_3)");
                bmHost.SetSkillSlot(bmOp.id, 1);            // S2 的已验证映射 → 普通攻击
                bmHost.PlayUnitAttack(bmOp);
                if (bmHost.SpineClipOf(bmOp.id) != "Attack")
                    throw new Exception("S2 attack clip is " + bmHost.SpineClipOf(bmOp.id) + " (want Attack)");
                bmOp.dir = "DOWN";
                bmHost.PlayUnitAttack(bmOp);
                if (bmHost.SpineClipOf(bmOp.id) != "Attack_Down")
                    throw new Exception("S2/DOWN attack clip is " + bmHost.SpineClipOf(bmOp.id) + " (want Attack_Down)");
                bmHost.SkillProbe(bmOp.id, false);
                bmHost.SetSkillSlot(bmOp.id, 2);

                // 流形（§36.31，`token_10030_mlyss_wtrman`）：`copy` fx 的原干员站位决定复制体形态（units.js copyFrom
                // → manifold.js：RANGED → Range 的 B_* 剪辑组，MELEE → Melee 的 A_*），漏掉的复制按 atk kind 反推。
                var mfGo = new GameObject("PortManifoldBoard");
                var mfHost = mfGo.AddComponent<PortBattleHost>();
                mfHost.use3D = true;
                mfHost.prepMode = false;
                mfHost.specJson = "{\"v\":1,\"kind\":\"normal\",\"seed\":7,\"stageId\":\"act1autochess_m01\","
                    + "\"timeLimit\":30,\"players\":[{\"playerId\":\"p1\",\"dp\":99,\"units\":[{\"chessId\":\"chess_char_1_01_a\","
                    + "\"uid\":\"u1\",\"row\":10,\"col\":2,\"dir\":\"RIGHT\"},{\"chessId\":\"chess_char_3_12_a\","
                    + "\"uid\":\"u2\",\"row\":11,\"col\":2,\"dir\":\"RIGHT\"}]}],\"spawns\":[],\"routes\":[],"
                    + "\"flags\":{},\"enemyOverrides\":{},\"content\":\"generic\"}";
                mfHost.Start();
                mfHost.Battle.timeLimit = 300;
                mfHost.Battle.autoFinish = false;
                mfHost.SetViewport(W, H);
                for (int i = 0; i < 6; i++) mfHost.Tick(0.1);
                var rangedOp = mfHost.Battle.allyUnits.Find(x => x.kind == "op" && x.defId == "chess_char_1_01_a");
                if (rangedOp == null) throw new Exception("no ranged operator for the manifold copy check");
                var manifold = mfHost.Battle.SpawnToken(rangedOp, "token_10030_mlyss_wtrman", 10.0, 4.0,
                    KitShared.M("anySource", true));
                if (manifold == null) throw new Exception("manifold token did not spawn");
                mfHost.Tick(0.1);
                if (mfHost.SpineClipOf(manifold.id) == null) throw new Exception("manifold token has no spine model");
                // 复制远程干员 → Range：先播 Change_B，之后的基础动作是 B_* 剪辑组
                mfHost.CopyForm(manifold.id, rangedOp.id);
                if (mfHost.SpineClipOf(manifold.id) != "Change_B")
                    throw new Exception("manifold copy clip is " + mfHost.SpineClipOf(manifold.id) + " (want Change_B)");
                for (int i = 0; i < 20 && mfHost.SpineClipOf(manifold.id) == "Change_B"; i++) mfHost.Tick(0.1);
                if (mfHost.SpineClipOf(manifold.id) != "B_Idle")
                    throw new Exception("manifold range idle is " + mfHost.SpineClipOf(manifold.id) + " (want B_Idle)");
                if (mfHost.SkillClipOf(manifold.id) != "B_Attack")
                    throw new Exception("manifold range skill clip is " + mfHost.SkillClipOf(manifold.id) + " (want B_Attack)");
                // 漏掉的复制（分裂克隆）：atk kind 反推 —— `none` = 近战 → Melee（无变更片段，直接换剪辑组）
                mfHost.AttackForm(manifold.id, "none");
                if (mfHost.SpineClipOf(manifold.id) != "A_Idle")
                    throw new Exception("manifold melee idle is " + mfHost.SpineClipOf(manifold.id) + " (want A_Idle)");
                if (mfHost.SkillClipOf(manifold.id) != "A_Attack")
                    throw new Exception("manifold melee skill clip is " + mfHost.SkillClipOf(manifold.id) + " (want A_Attack)");
                mfHost.AttackForm(manifold.id, "bolt");     // 远程 kind → Range
                if (mfHost.SpineClipOf(manifold.id) != "B_Idle")
                    throw new Exception("manifold ranged attack form is " + mfHost.SpineClipOf(manifold.id) + " (want B_Idle)");
                // 近战流形被阻挡：`_formSpec` 的 combat 覆盖把 attack / skill.loop 换成 A_Combat（B_Combat 同理）。
                // UF.BLOCKED 对被阻挡的友军只看 `blocking.Count`，这里放一个占位挡位即可。
                manifold.blocking.Add(manifold);
                mfHost.AttackForm(manifold.id, "none");
                if (mfHost.SkillClipOf(manifold.id) != "A_Combat")
                    throw new Exception("manifold combat skill clip is " + mfHost.SkillClipOf(manifold.id) + " (want A_Combat)");
                mfHost.PlayUnitAttack(manifold);
                if (mfHost.SpineClipOf(manifold.id) != "A_Combat")
                    throw new Exception("manifold combat attack clip is " + mfHost.SpineClipOf(manifold.id) + " (want A_Combat)");
                manifold.blocking.Clear();
                mfHost.AttackForm(manifold.id, "none");     // 解除阻挡：回 A_Attack
                if (mfHost.SkillClipOf(manifold.id) != "A_Attack")
                    throw new Exception("manifold combat did not lift (" + mfHost.SkillClipOf(manifold.id) + ", want A_Attack)");

                // 潜行形态（STEALTH_FORMS，假想敌：骨刺）：隐匿时 A_*，显形后 revealed 的 B_*；攻击中换形态要按
                //「同一打击帧相对位置」重摆（spine.js syncFormPose ← units.js sync 的 stealth 分支）
                var stGo = new GameObject("PortStealthBoard");
                var stHost = stGo.AddComponent<PortBattleHost>();
                stHost.use3D = true;
                stHost.prepMode = false;
                stHost.Start();
                stHost.Battle.timeLimit = 300;
                stHost.Battle.autoFinish = false;
                stHost.SetViewport(W, H);
                stHost.Tick(0.1);
                var sneak = stHost.Battle.SpawnEnemy("enemy_9008_acbunn");
                if (sneak == null) throw new Exception("stealth enemy did not spawn");
                sneak.flags["stealth"] = true;
                for (int i = 0; i < 10 && stHost.SpineClipOf(sneak.id) == null; i++) stHost.Tick(0.1);
                string sneakClip = stHost.SpineClipOf(sneak.id);
                if (sneakClip == null || !sneakClip.EndsWith("_A", StringComparison.Ordinal))
                    throw new Exception("stealth enemy clip is " + sneakClip + " (want an *_A clip; flags="
                        + Snapshot.FlagsOf(sneak) + " form=" + stHost.FormOfUnit(sneak.id) + ")");
                stHost.PlayUnitAttack(sneak);
                if (stHost.SpineClipOf(sneak.id) != "Attack_A")
                    throw new Exception("stealth enemy attack is " + stHost.SpineClipOf(sneak.id) + " (want Attack_A)");
                sneak.flags.Remove("stealth");
                stHost.Tick(0.02);
                if (stHost.SpineClipOf(sneak.id) != "Attack_B")
                    throw new Exception("stealth form did not re-pose the running attack ("
                        + stHost.SpineClipOf(sneak.id) + ", want Attack_B)");
                for (int i = 0; i < 30 && stHost.SpineClipOf(sneak.id) == "Attack_B"; i++) stHost.Tick(0.1);
                string revealClip = stHost.SpineClipOf(sneak.id);
                if (revealClip == null || !revealClip.EndsWith("_B", StringComparison.Ordinal))
                    throw new Exception("revealed clip is " + revealClip + " (want an *_B clip)");

                // 状态循环：给一名在场干员挂 stun → generic.status 的循环开播；移除后必须停
                var statusOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (statusOp == null) throw new Exception("no deployed ally for the status loop check");
                int loopsBefore = host.Fx.StatusLoops;
                host.Battle.ApplyStatus(statusOp, "stun", new StatusOpts { duration = 1.0 });
                host.Tick(0.05);
                if (host.Fx.StatusLoops <= loopsBefore) throw new Exception("status loop never started (stun)");
                int statusSpawns = host.Fx.StatusSpawns;
                host.Battle.RemoveBuff(statusOp, "stun");
                host.Tick(0.05);
                if (host.Fx.StatusLoops != loopsBefore) throw new Exception("status loop did not stop (stun)");

                // 模式：技能开着时普攻要按技能切到的模式（inside 的 S2）取行，不再固定 Default
                if (statusOp.skill == null) throw new Exception("no skill runtime for the mode check");
                int modeBefore = host.Fx.SkillModeAttacks;
                bool wasSkillOn = statusOp.skill.active;
                double wasLeft = statusOp.skill.timeLeft;
                statusOp.skill.active = true;
                statusOp.skill.timeLeft = 5.0;
                host.Battle.Ev(new List<object> { "atk", (double)statusOp.id, null, "none" });
                host.Fx.Consume();   // 只消费这条事件、不推进模拟（Step 可能把手工置上的技能结束掉）
                statusOp.skill.active = wasSkillOn;
                statusOp.skill.timeLeft = wasLeft;
                if (host.Fx.SkillModeAttacks <= modeBefore)
                    throw new Exception("skill mode never used for the attack rows");
                if (host.Fx.LastSkillModeName != "S2")
                    throw new Exception("unexpected skill mode " + host.Fx.LastSkillModeName + " (inside expects S2)");

                // 敌方出生：注入 'spawn'（快照 info 形态）→ 地面红环，并走一次出生天赋
                var spawnEnemy = host.Battle.units.Find(x => x.side == "enemy");
                if (spawnEnemy == null) throw new Exception("no enemy for the spawn ring check");
                int ringsBefore = host.Fx.SpawnRings;
                int liveRingsBefore = host.Fx.Sim.Rings.Rings.Count;
                host.Battle.Ev(new List<object>
                {
                    "spawn", new Dictionary<string, object> { ["id"] = (double)spawnEnemy.id },
                });
                host.Tick(0.05);
                if (host.Fx.SpawnRings <= ringsBefore) throw new Exception("enemy spawn ring never drawn");
                if (host.Fx.Sim.Rings.Rings.Count <= liveRingsBefore) throw new Exception("spawn ring not in the fx system");

                // stick / FollowDirection / PauseEffectIf：三个受控特效各验一条每帧规则
                // stick：每帧落回单位的出生点（把单位挪两格，锚点要跟着走）
                var stickFx = host.Fx.SpawnTracked("common_shield_01", statusOp, true);
                host.Tick(0.02);
                if (stickFx == null) throw new Exception("tracked fx not spawned (stick)");
                double stickX0 = stickFx.effect.anchor[0];
                statusOp.x += 2;
                host.Tick(0.2);
                double stickX1 = stickFx.effect.anchor[0];
                statusOp.x -= 2;
                host.Tick(0.02);
                if (Math.Abs(stickX1 - stickX0) < 0.5)
                    throw new Exception("stick fx did not follow the unit (" + stickX0 + " -> " + stickX1 + ")");
                // FollowDirection：登记为每帧重取朝向的跟随（朝向规则本身在 PortPlaySmoke 里用纯函数断言）
                int dirTracks = host.Fx.DirFollowTracks;
                var dirFx = host.Fx.SpawnTracked("acguad_attack_start", statusOp);
                host.Tick(0.02);
                if (dirFx == null) throw new Exception("tracked fx not spawned (direction)");
                if (host.Fx.DirFollowTracks <= dirTracks)
                    throw new Exception("FollowDirection track not registered");
                // PauseEffectIf：buff_stun 在自己的「未眩晕」条件下隐藏
                int pauseTracks = host.Fx.PauseTracks;
                var pauseFx = host.Fx.SpawnTracked("buff_stun", statusOp);
                host.Tick(0.02);
                if (pauseFx == null) throw new Exception("tracked fx not spawned (pause)");
                if (host.Fx.PauseTracks <= pauseTracks) throw new Exception("PauseEffectIf track not registered");
                bool hiddenWhenClear = pauseFx.effect.hidden;
                host.Battle.ApplyStatus(statusOp, "stun", new StatusOpts { duration = 1.0 });
                host.Tick(0.02);
                bool shownWhenStunned = !pauseFx.effect.hidden;
                host.Battle.RemoveBuff(statusOp, "stun");
                if (!hiddenWhenClear || !shownWhenStunned)
                    throw new Exception("PauseEffectIf did not track the stun state ("
                        + hiddenWhenClear + "/" + shownWhenStunned + ")");
                stickFx.Stop();
                dirFx.Stop();
                pauseFx.Stop();

                // 串接特效：OnPlayEmitter 的子键就地开播；OnFinishEmitter 的行在父特效结束后落点
                int chainedBefore = host.Fx.ChainedSpawns;
                var chainFx = host.Fx.SpawnTracked("bearmi_die_01_start", statusOp);
                host.Tick(0.02);
                if (chainFx == null) throw new Exception("tracked fx not spawned (onPlay)");
                if (host.Fx.ChainedSpawns <= chainedBefore) throw new Exception("OnPlay child never spawned");
                var finishFx = host.Fx.SpawnTracked("amgoat_skill_03_buff", statusOp);
                host.Tick(0.02);
                if (finishFx == null) throw new Exception("tracked fx not spawned (onFinish)");
                int afterOnPlay = host.Fx.ChainedSpawns;
                finishFx.Stop();
                // 循环特效的 onFinish 要等粒子停完（含 linger），最多再推 4 秒
                for (int wait = 0; wait < 16 && host.Fx.ChainedSpawns <= afterOnPlay; wait++) host.Tick(0.25);
                if (host.Fx.ChainedSpawns <= afterOnPlay) throw new Exception("OnFinish row never spawned");
                chainFx.Stop();

                // 连锁闪电线：两端 HIT 点连线（linePts 有端点、Strip 几何能画出来）
                int linesBefore = host.Fx.ChainLines;
                var lineFx = host.Fx.SpawnLine("leizi_attack_02_line", statusOp, spawnEnemy, host.Battle.time + 0.2);
                host.Tick(0.02);
                if (lineFx == null) throw new Exception("chain line not spawned");
                if (host.Fx.ChainLines <= linesBefore) throw new Exception("chain line not counted");
                if (lineFx.effect == null || lineFx.effect.linePts.Count == 0)
                    throw new Exception("chain line has no linked points");
                host.Tick(0.02);
                if (host.OfficialFx.VisibleStrips <= 0)
                    throw new Exception("chain line drew no strips (" + host.OfficialFx.VisibleStrips + ")");
                lineFx.Stop();
                // wiring 的落点要把 groundZ 透传进 FxEffect（JS `ofx.spawn(key, { pos, groundZ })`）：
                // FxEffect.Gather 的 nearGround 用它决定贴地特效排不排在单位后面
                var placedFx = host.Fx.SpawnPlacedProbe("leizi_attack_02_line", new double[] { -1, 0, 0 }, -1.5);
                if (placedFx == null) throw new Exception("placed probe did not spawn");
                if (Math.Abs(placedFx.groundZ + 1.5) > 1e-9)
                    throw new Exception("wiring groundZ dropped (" + placedFx.groundZ + ")");
                placedFx.Kill();
                // 官方特效的坐标系边界：Sim 的 vfx 几何是客户端帧，`PortFxOfficialView` 写顶点时换到渲染帧。
                // 换错的症状是 view 对齐的四边形与视线共面（投影成一条线）——隔离一个视图只看这一枚特效。
                {
                    var frameGo = new GameObject("FxFrames");
                    var frameView = frameGo.AddComponent<PortFxOfficialView>();
                    frameView.Init(host.Tables, () => host.Proj, W, H);
                    if (!frameView.Active) throw new Exception("fx frame probe view inactive");
                    if (frameView.Spawn("accast_attack_01_hit", -1, 0, 0) == null)
                        throw new Exception("fx frame probe spawn failed");
                    int pq = 0;
                    for (int i = 0; i < 12; i++)
                    {
                        frameView.Sync(1f / 30f);
                        if (frameView.VisibleQuads > pq) pq = frameView.VisibleQuads;
                    }
                    if (pq <= 0) throw new Exception("fx frame probe drew no quads");
                    if (frameView.QuadsOnEdge > 0)
                        throw new Exception("fx quads lie on the view axis (" + frameView.QuadsOnEdge + ")");
                    // 落点映射：客户端帧 (-1, 0, 0) → 渲染帧 (col 9, height 0, row 9)
                    Bounds bb = default;
                    bool hasBB = false;
                    foreach (var mf in frameGo.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var m = mf.sharedMesh;
                        if (m == null || m.name != "fxquad" || m.vertexCount == 0) continue;
                        if (!hasBB) { bb = m.bounds; hasBB = true; }
                        else bb.Encapsulate(m.bounds);
                    }
                    if (!hasBB) throw new Exception("fx frame probe has no quad mesh");
                    var bc = bb.center;
                    if (Math.Abs(bc.x - 9f) > 1.5f || Math.Abs(bc.y - 0.2f) > 1.2f || Math.Abs(bc.z - 9f) > 1.5f)
                        throw new Exception("fx quads not at the spawn point (" + bc + ")");
                    UnityEngine.Object.DestroyImmediate(frameGo);
                }

                // fx 事件通道：blast / healField 各一枚，phase(bombed) 按 kinds.js 静默 → 不画
                int fxCountBefore = host.Fx.FxCount;
                host.Battle.Ev(new List<object> { "fx", "blast", 5.0, 9.0, null });
                host.Battle.Ev(new List<object> { "fx", "healField", 6.0, 9.0, null });
                host.Battle.Ev(new List<object>
                {
                    "fx", "phase", 7.0, 9.0,
                    new Dictionary<string, object> { ["kind"] = "bombed" },
                });
                host.Tick(0.1);
                if (host.Fx.FxCount != fxCountBefore + 2)
                    throw new Exception("fx kinds applied " + (host.Fx.FxCount - fxCountBefore) + " != 2");
                // FxSim → Unity 渲染链：blast 一定产生粒子，渲染器必须真的画出精灵
                if (host.Fx.Sim == null || host.Fx.Sim.Particles.Parts.Count == 0)
                    throw new Exception("FxSim produced no particles");
                if (host.Fx.LiveSprites <= 0) throw new Exception("FxSim renderer drew nothing");
                // 程序化部署 / 死亡（arrivals.js `deploy` / `death`）：官方特效都有时会走官方那层，
                // 这里直接验纯函数（光柱 + 地面环 / 死亡碎屑）
                var probeView = new FxView { id = 990001, x = 9.0, y = 9.0, z = 0, isEnemy = false };
                int parts0 = host.Fx.Sim.Particles.Parts.Count;
                int rings0 = host.Fx.Sim.Rings.Rings.Count;
                host.Fx.Sim.Deploy(probeView);
                if (host.Fx.Sim.Particles.Parts.Count <= parts0 || host.Fx.Sim.Rings.Rings.Count <= rings0)
                    throw new Exception("procedural deploy spawned nothing");
                int parts1 = host.Fx.Sim.Particles.Parts.Count;
                host.Fx.Sim.Death(probeView);
                if (host.Fx.Sim.Particles.Parts.Count <= parts1)
                    throw new Exception("procedural death spawned nothing");
                // 光束 / 连线（fx/beams.js）：JS 是 PIXI Graphics 的实心线段，端口是同形状的三角带
                // （一束三遍 × 7 点 → 42 顶点）
                var beamA = new FxView { id = 990002, x = 8.0, y = 8.0, z = 0 };
                var beamB = new FxView { id = 990003, x = 12.0, y = 9.0, z = 0 };
                host.Fx.Sim.SpawnBeam(beamA, beamB, 0xc9a2ff, 0.22, 1, false);
                host.Tick(0.02);
                if (host.Fx.Sim.Beams.Beams.Count == 0) throw new Exception("beam probe expired before it drew");
                if (host.Fx.BeamVerts < 42)
                    throw new Exception("beam mesh not filled (verts=" + host.Fx.BeamVerts + ")");
                // 羁绊层数 / 赏金金币的屏幕弹出（render/app.js 的 layer / bounty → fx.pop）
                int popsBefore = host.Fx.Sim.Pops.Pops.Count;
                host.Battle.Ev(new List<object> { "layer", "p1", "bond_test", 2.0 });
                host.Battle.Ev(new List<object> { "bounty", "p1", 3.0 });
                host.Tick(0.05);
                if (host.Fx.LayerPops < 1) throw new Exception("bond layer pop never spawned");
                if (host.Fx.BountyPops < 1) throw new Exception("bounty pop never spawned");
                if (host.Fx.Sim.Pops.Pops.Count < popsBefore + 2)
                    throw new Exception("screen pops not in the fx system");
                // 弹出图标（fx/arrivals.js `pop(icon, …)`）：羁绊用 `assets.bonds[bondId]` 的图标
                // （`/assets/bond/*.png`）、赏金用 `fx.tex.coin`（端口的程序化金币）
                host.Battle.Ev(new List<object> { "layer", "p1", "yanShip", 1.0 });
                host.Tick(0.05);
                var iconPop = host.Fx.Sim.Pops.Pops.Find(x => x.icon != null && x.icon.StartsWith("/assets/bond/"));
                if (iconPop == null) throw new Exception("layer pop has no bond icon url");
                if (!PortAssets.Exists(iconPop.icon)) throw new Exception("bond icon missing: " + iconPop.icon);
                if (host.Fx.Sim.Pops.Pops.Find(x => x.icon == "fx:coin") == null)
                    throw new Exception("bounty pop has no coin icon");
                if (host.Fx.PopIcons < 2) throw new Exception("pop icons not drawn (" + host.Fx.PopIcons + ")");
                // 弹出光晕是 tex.glow × 0.9 × 容器缩放（0.6…1.1 → 69…127px），标签金币色时 0xffe066、其余纯白
                if (host.Fx.PopGlowPx < 68.9 || host.Fx.PopGlowPx > 127.1)
                    throw new Exception("pop glow size " + host.Fx.PopGlowPx);
                {
                    var lt = host.Fx.PopLabelTint;
                    bool white = Math.Abs(lt.r - 1f) < 0.01f && Math.Abs(lt.g - 1f) < 0.01f
                        && Math.Abs(lt.b - 1f) < 0.01f;
                    bool gold = Math.Abs(lt.r - 1f) < 0.01f && Math.Abs(lt.g - 0.8784f) < 0.01f
                        && Math.Abs(lt.b - 0.4f) < 0.01f;
                    if (!white && !gold)
                        throw new Exception("pop label tint " + lt);
                }
                // fxAtlas 的程序化帧（textures.js FX_DRAW）：金币 48²（金盘 + 偏移亮盘 + `$`）、
                // 能量球 64²（白色径向，用时乘 COLORS.energy）、满技力光晕 128²（径向 stop 0.25 → 0.6）
                var coinTex = host.CoinIcon().texture;
                if (coinTex.width != 48 || coinTex.height != 48)
                    throw new Exception("coin frame is " + coinTex.width + "x" + coinTex.height);
                int coinGold = 0, coinLight = 0, coinDark = 0;
                foreach (var c in coinTex.GetPixels32())
                {
                    if (c.a < 200) continue;
                    if (c.r > 245 && c.g > 190 && c.b < 40) coinGold++;
                    else if (c.r > 245 && c.g > 235 && c.b > 140) coinLight++;
                    else if (c.r > 180 && c.g > 120 && c.b < 60) coinDark++;
                }
                if (coinGold < 600 || coinLight < 250 || coinDark < 25)
                    throw new Exception("fxAtlas coin pixels " + coinGold + "/" + coinLight + "/" + coinDark);
                var orbTex = PortBattleHost.EnergyOrbIcon().texture;
                if (orbTex.width != 64) throw new Exception("orb frame is " + orbTex.width);
                var op = orbTex.GetPixels32();
                int orbCenter = op[32 * 64 + 32].a;
                int orb030 = op[32 * 64 + 42].a;   // r ≈ 0.328 → 0.79
                int orb055 = op[32 * 64 + 50].a;   // r ≈ 0.578 → 0.28
                if (Math.Abs(orbCenter - 255) > 6 || Math.Abs(orb030 - 201) > 12
                    || Math.Abs(orb055 - 72) > 12 || op[0].a > 6)
                    throw new Exception("fxAtlas orb alpha " + orbCenter + "/" + orb030 + "/" + orb055
                        + "/" + op[0].a);
                var glowTex = PortBattleHost.SpGlowIcon().texture;
                if (glowTex.width != 128) throw new Exception("glow frame is " + glowTex.width);
                var gpx = glowTex.GetPixels32();
                int gCenter = gpx[64 * 128 + 64].a;
                int gQuarter = gpx[64 * 128 + 80].a;   // r ≈ 0.258 → 0.59
                if (Math.Abs(gCenter - 252) > 6 || Math.Abs(gQuarter - 151) > 12 || gpx[0].a > 6)
                    throw new Exception("fxAtlas glow alpha " + gCenter + "/" + gQuarter + "/" + gpx[0].a);
                // fxAtlas 的粒子帧（textures.js FX_DRAW 的 soft / dot / ring / plus / shard）
                int FxAlpha(Sprite s, int px0, int py0) => s.texture.GetPixels32()[py0 * s.texture.width + px0].a;
                var fxSoft = PortFxView.FxSoftSprite();
                if (Math.Abs(FxAlpha(fxSoft, 32, 32) - 199) > 8 || Math.Abs(FxAlpha(fxSoft, 48, 32) - 99) > 10
                    || FxAlpha(fxSoft, 0, 0) > 8)
                    throw new Exception("fx soft profile " + FxAlpha(fxSoft, 32, 32) + "/" + FxAlpha(fxSoft, 48, 32));
                var fxDot = PortFxView.FxDotSprite();
                if (Math.Abs(FxAlpha(fxDot, 32, 32) - 252) > 8 || Math.Abs(FxAlpha(fxDot, 48, 32) - 173) > 10
                    || FxAlpha(fxDot, 0, 0) > 8)
                    throw new Exception("fx dot profile " + FxAlpha(fxDot, 32, 32) + "/" + FxAlpha(fxDot, 48, 32));
                var fxRing = PortFxView.FxRingSprite();
                if (FxAlpha(fxRing, 32, 32) > 8 || FxAlpha(fxRing, 59, 32) < 200 || FxAlpha(fxRing, 0, 0) > 8)
                    throw new Exception("fx ring profile " + FxAlpha(fxRing, 32, 32) + "/" + FxAlpha(fxRing, 59, 32));
                var fxPlus = PortFxView.FxPlusSprite();
                if (FxAlpha(fxPlus, 32, 32) < 250 || FxAlpha(fxPlus, 32, 20) < 250
                    || FxAlpha(fxPlus, 32, 8) > 60 || FxAlpha(fxPlus, 0, 0) > 8)
                    throw new Exception("fx plus profile " + FxAlpha(fxPlus, 32, 32) + "/" + FxAlpha(fxPlus, 32, 8));
                var fxShard = PortFxView.FxShardSprite();
                if (FxAlpha(fxShard, 32, 32) < 250 || FxAlpha(fxShard, 32, 4) < 250
                    || FxAlpha(fxShard, 58, 32) > 8 || FxAlpha(fxShard, 0, 0) > 8)
                    throw new Exception("fx shard profile " + FxAlpha(fxShard, 32, 32) + "/" + FxAlpha(fxShard, 58, 32));
                var fxSpark = PortFxView.FxSparkSprite();
                if (FxAlpha(fxSpark, 32, 32) < 250 || FxAlpha(fxSpark, 32, 24) < 250
                    || Math.Abs(FxAlpha(fxSpark, 44, 44) - 50) > 12 || FxAlpha(fxSpark, 0, 0) > 8)
                    throw new Exception("fx spark profile " + FxAlpha(fxSpark, 32, 24) + "/" + FxAlpha(fxSpark, 44, 44));
                var fxHex = PortFxView.FxHexSprite();
                if (FxAlpha(fxHex, 64, 64) > 8 || FxAlpha(fxHex, 117, 64) < 200 || FxAlpha(fxHex, 123, 64) < 200)
                    throw new Exception("fx hex profile " + FxAlpha(fxHex, 64, 64) + "/" + FxAlpha(fxHex, 117, 64));
                var fxChev = PortFxView.FxChevronSprite();
                if (FxAlpha(fxChev, 31, 44) < 250 || FxAlpha(fxChev, 45, 44) > 8)
                    throw new Exception("fx chevron profile " + FxAlpha(fxChev, 31, 44) + "/" + FxAlpha(fxChev, 45, 44));
                // streak 128×32：锥形软带 + 白芯 + 左端渐隐（采样点按 Unity 自下而上的行号）
                var fxStreak = PortFxView.FxStreakSprite();
                if (fxStreak.texture.width != 128 || fxStreak.texture.height != 32)
                    throw new Exception("fx streak frame " + fxStreak.texture.width + "x" + fxStreak.texture.height);
                if (Math.Abs(FxAlpha(fxStreak, 60, 16) - 140) > 15 || FxAlpha(fxStreak, 110, 16) < 210
                    || FxAlpha(fxStreak, 2, 16) > 14 || FxAlpha(fxStreak, 60, 2) > 10)
                    throw new Exception("fx streak profile " + FxAlpha(fxStreak, 60, 16) + "/"
                        + FxAlpha(fxStreak, 110, 16) + "/" + FxAlpha(fxStreak, 2, 16));
                // pillar 64×256：横向三角柱，顶部按 1−v/0.35 挖空
                var fxPillar = PortFxView.FxPillarSprite();
                if (fxPillar.texture.width != 64 || fxPillar.texture.height != 256)
                    throw new Exception("fx pillar frame " + fxPillar.texture.width + "x" + fxPillar.texture.height);
                if (Math.Abs(FxAlpha(fxPillar, 32, 60) - 251) > 10 || Math.Abs(FxAlpha(fxPillar, 32, 191) - 181) > 14
                    || FxAlpha(fxPillar, 32, 250) > 30 || FxAlpha(fxPillar, 1, 60) > 25)
                    throw new Exception("fx pillar profile " + FxAlpha(fxPillar, 32, 60) + "/"
                        + FxAlpha(fxPillar, 32, 191) + "/" + FxAlpha(fxPillar, 32, 250));
                // slash 128×64：双椭圆月牙 + 3px 亮边
                var fxSlash = PortFxView.FxSlashSprite();
                if (fxSlash.texture.width != 128 || fxSlash.texture.height != 64)
                    throw new Exception("fx slash frame " + fxSlash.texture.width + "x" + fxSlash.texture.height);
                if (Math.Abs(FxAlpha(fxSlash, 64, 43) - 209) > 20 || FxAlpha(fxSlash, 64, 50) < 205
                    || FxAlpha(fxSlash, 64, 23) > 12 || FxAlpha(fxSlash, 64, 58) > 12
                    || FxAlpha(fxSlash, 110, 18) < 90 || FxAlpha(fxSlash, 0, 30) > 8)
                    throw new Exception("fx slash profile " + FxAlpha(fxSlash, 64, 43) + "/"
                        + FxAlpha(fxSlash, 64, 50) + "/" + FxAlpha(fxSlash, 64, 23) + "/"
                        + FxAlpha(fxSlash, 110, 18));
                // muzzle 64²：火花热核 + 向右收窄的锥（锚点 0.19 在 (12,32)）
                var fxMuzzle = PortFxView.FxMuzzleSprite();
                if (fxMuzzle.texture.width != 64 || fxMuzzle.texture.height != 64)
                    throw new Exception("fx muzzle frame " + fxMuzzle.texture.width + "x" + fxMuzzle.texture.height);
                if (FxAlpha(fxMuzzle, 12, 31) < 240 || Math.Abs(FxAlpha(fxMuzzle, 40, 31) - 104) > 14
                    || FxAlpha(fxMuzzle, 60, 31) > 22 || FxAlpha(fxMuzzle, 40, 52) > 8)
                    throw new Exception("fx muzzle profile " + FxAlpha(fxMuzzle, 12, 31) + "/"
                        + FxAlpha(fxMuzzle, 40, 31) + "/" + FxAlpha(fxMuzzle, 60, 31));
                // tracer 128×32：辉光带 + 白芯 + 左端渐隐 + 右端亮头
                var fxTracer = PortFxView.FxTracerSprite();
                if (fxTracer.texture.width != 128 || fxTracer.texture.height != 32)
                    throw new Exception("fx tracer frame " + fxTracer.texture.width + "x" + fxTracer.texture.height);
                if (Math.Abs(FxAlpha(fxTracer, 60, 15) - 105) > 16 || FxAlpha(fxTracer, 118, 15) < 220
                    || FxAlpha(fxTracer, 60, 27) > 22 || FxAlpha(fxTracer, 2, 15) > 12
                    || FxAlpha(fxTracer, 60, 31) > 8)
                    throw new Exception("fx tracer profile " + FxAlpha(fxTracer, 60, 15) + "/"
                        + FxAlpha(fxTracer, 118, 15) + "/" + FxAlpha(fxTracer, 2, 15));
                // shock 128²：细锐环（0.9r 处最亮）+ 内侧余波
                var fxShock = PortFxView.FxShockSprite();
                if (Math.Abs(FxAlpha(fxShock, 121, 64) - 217) > 15
                    || Math.Abs(FxAlpha(fxShock, 117, 64) - 146) > 16
                    || FxAlpha(fxShock, 64, 64) > 8 || FxAlpha(fxShock, 0, 0) > 8)
                    throw new Exception("fx shock profile " + FxAlpha(fxShock, 121, 64) + "/"
                        + FxAlpha(fxShock, 117, 64) + "/" + FxAlpha(fxShock, 64, 64));
                // reticle 128²：外圈 r36 / 内圈 r27、轴向刻度、四角括号、中心点
                var fxReticle = PortFxView.FxReticleSprite();
                if (FxAlpha(fxReticle, 64, 64) < 250 || FxAlpha(fxReticle, 89, 89) < 240
                    || Math.Abs(FxAlpha(fxReticle, 83, 83) - 129) > 16
                    || FxAlpha(fxReticle, 104, 64) < 240 || FxAlpha(fxReticle, 116, 116) < 240
                    || FxAlpha(fxReticle, 106, 106) > 8)
                    throw new Exception("fx reticle profile " + FxAlpha(fxReticle, 64, 64) + "/"
                        + FxAlpha(fxReticle, 83, 83) + "/" + FxAlpha(fxReticle, 106, 106));
                // boomerang 64²：两段弯臂（canvas (32,35) 为肘，Unity 行要取反）
                var fxBoom = PortFxView.FxBoomerangSprite();
                if (Math.Abs(FxAlpha(fxBoom, 32, 43) - 230) > 12 || FxAlpha(fxBoom, 50, 25) < 180
                    || FxAlpha(fxBoom, 32, 49) < 240 || FxAlpha(fxBoom, 32, 8) > 12
                    || FxAlpha(fxBoom, 0, 0) > 8)
                    throw new Exception("fx boomerang profile " + FxAlpha(fxBoom, 32, 43) + "/"
                        + FxAlpha(fxBoom, 50, 25) + "/" + FxAlpha(fxBoom, 32, 8));
                // flare 128²：热核 + 4 条长芒（60×5）+ 4 条短芒（30×3）
                var fxFlare = PortFxView.FxFlareSprite();
                if (FxAlpha(fxFlare, 64, 64) < 250 || Math.Abs(FxAlpha(fxFlare, 104, 64) - 93) > 14
                    || Math.Abs(FxAlpha(fxFlare, 79, 79) - 103) > 14 || FxAlpha(fxFlare, 114, 114) > 10
                    || FxAlpha(fxFlare, 64, 4) > 10)
                    throw new Exception("fx flare profile " + FxAlpha(fxFlare, 64, 64) + "/"
                        + FxAlpha(fxFlare, 104, 64) + "/" + FxAlpha(fxFlare, 79, 79));
                // smoke 128²：14 团固定种子（rng(77)）的径向烟
                var fxSmoke2 = PortFxView.FxSmokeSprite();
                int smokeMax = 0, smokeN = 0;
                foreach (var c in fxSmoke2.texture.GetPixels32())
                {
                    if (c.a > smokeMax) smokeMax = c.a;
                    if (c.a > 8) smokeN++;
                }
                if (Math.Abs(FxAlpha(fxSmoke2, 64, 63) - 150) > 14
                    || FxAlpha(fxSmoke2, 0, 127) > 8 || FxAlpha(fxSmoke2, 127, 0) > 8
                    || smokeMax < 140 || smokeMax > 160 || smokeN < 7000)
                    throw new Exception("fx smoke profile " + FxAlpha(fxSmoke2, 64, 63) + "/"
                        + smokeMax + "/" + smokeN);
                // 枪口闪光（projectiles.js `_muzzle`）：tracer 弹在射手处放 muzzle（锚点 0.19）+ glow，
                // shell 只有 glow + 烟（没有 muzzle）
                {
                    var mcam = new ProjCamera(new Dictionary<string, object>
                    {
                        ["tx"] = 5.0, ["ty"] = 10.0, ["tz"] = 0.0, ["tilt"] = 30.0, ["dist"] = 16.0,
                        ["scale"] = 64.0, ["cx"] = 320.0, ["cy"] = 180.0,
                    });
                    var v1 = new FxView { id = 1, x = 3, y = 8, z = 0, hover = 0, headTiles = 1.5, facing = 1 };
                    var v2 = new FxView { id = 2, x = 6, y = 11, z = 0, hover = 0, headTiles = 1.2, facing = 1 };
                    var msim = new FxSim(new FxSimCtx
                    {
                        Cam = mcam,
                        ViewOf = id => id == 1 ? v1 : id == 2 ? v2 : null,
                        HeightAt = (r, c) => 0,
                        Quality = "high", Load = 0, TimeScale = 2,
                    });
                    msim.Attack(v1, v2, "arrow");
                    if (msim.MuzzleFx != 1) throw new Exception("muzzle flash count " + msim.MuzzleFx);
                    int muzzleParts = 0, glowParts = 0;
                    foreach (var pt in msim.Particles.Parts)
                    {
                        if (pt.tex == "muzzle")
                        {
                            muzzleParts++;
                            if (Math.Abs(pt.anchorX - 0.19) > 1e-9)
                                throw new Exception("muzzle anchor " + pt.anchorX);
                        }
                        if (pt.tex == "glow") glowParts++;
                    }
                    if (muzzleParts != 1 || glowParts != 1)
                        throw new Exception("muzzle particles " + muzzleParts + "/" + glowParts);
                    // shell：glow + smoke，没有 muzzle 贴图
                    var shellSim = new FxSim(new FxSimCtx
                    {
                        Cam = mcam,
                        ViewOf = id => id == 1 ? v1 : id == 2 ? v2 : null,
                        HeightAt = (r, c) => 0,
                        Quality = "high", Load = 0, TimeScale = 2,
                    });
                    shellSim.Attack(v1, v2, "bomb");
                    if (shellSim.MuzzleFx != 1) throw new Exception("shell muzzle count " + shellSim.MuzzleFx);
                    int shellMuzzle = 0, shellSmoke = 0;
                    foreach (var pt in shellSim.Particles.Parts)
                    {
                        if (pt.tex == "muzzle") shellMuzzle++;
                        if (pt.tex == "smoke") shellSmoke++;
                    }
                    if (shellMuzzle != 0 || shellSmoke != 1)
                        throw new Exception("shell muzzle particles " + shellMuzzle + "/" + shellSmoke);
                }
                // 敌人形态（units.js setForm + FORMS）：掠海漂移体切到爬行模式 → 剪辑组换成 *_02
                var formEnemy = host.Battle.SpawnEnemy("enemy_2025_syufo", KitShared.M("pos", KitShared.L(10.0, 4.0)));
                host.Tick(0.05);
                if (formEnemy == null) throw new Exception("form enemy not spawned");
                if (host.FormClipOf(formEnemy.id) != "Idle_01")
                    throw new Exception("unexpected base idle for the form enemy: " + host.FormClipOf(formEnemy.id));
                host.Battle.Ev(new List<object>
                {
                    "fx", "form", 4.0, 10.0, KitShared.M("id", (double)formEnemy.id, "form", "crawl"),
                });
                host.Tick(0.05);
                if (host.FormOf(formEnemy.id) != "crawl") throw new Exception("form not applied");
                if (host.FormClipOf(formEnemy.id) != "Idle_02")
                    throw new Exception("form clip set not applied (" + host.FormClipOf(formEnemy.id) + ")");
                // 未知形态不改；回到 null 恢复 manifest 剪辑
                host.Battle.Ev(new List<object>
                {
                    "fx", "form", 4.0, 10.0, KitShared.M("id", (double)formEnemy.id, "form", "nope"),
                });
                host.Tick(0.05);
                if (host.FormOf(formEnemy.id) != "crawl") throw new Exception("unknown form changed the view");
                host.Battle.Ev(new List<object>
                {
                    "fx", "form", 4.0, 10.0,
                    new Dictionary<string, object> { ["id"] = (double)formEnemy.id, ["form"] = null },
                });
                host.Tick(0.05);
                if (host.FormOf(formEnemy.id) != null) throw new Exception("form did not reset");
                if (host.FormSwitches < 2) throw new Exception("form switches not counted");
                // 特效贴图（local/fx）落到画面上：留一张快照给人工核对
                host.Fx.Advance(0.05f);
                var fxTex = RenderTexture2D(host, W, H);
                File.WriteAllBytes(Path.Combine(root, "port-fx.png"), fxTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(fxTex);

                // 准备阶段的表现：合法部署格高亮 + 攻击范围预览必须真的改变画面（有/无叠加两次渲染对比）
                go.SetActive(false);
                var goPrep = new GameObject("PortPrep3D");
                var prep = goPrep.AddComponent<PortBattleHost>();
                prep.use3D = true;
                prep.prepMode = true;
                prep.Start();
                prep.SetViewport(W, H);
                // 设置「官方特效」off / full 真的换档（system.js `setTier`）
                if (prep.OfficialFx != null && prep.OfficialFx.Available)
                {
                    prep.officialFx = "off";
                    prep.ApplyQuality();
                    if (prep.OfficialFx.Tier != "off")
                        throw new Exception("official fx setting off not applied (" + prep.OfficialFx.Tier + ")");
                    prep.officialFx = "full";
                    prep.ApplyQuality();
                    if (prep.OfficialFx.Tier != "full")
                        throw new Exception("official fx setting full not applied (" + prep.OfficialFx.Tier + ")");
                }
                Color32[] before = RenderPixels(prep, W, H);
                int dR = -1, dC = -1;
                for (int r = 0; r < prep.BoardRows && dR < 0; r++)
                    for (int c = 0; c < prep.BoardCols; c++)
                        if (prep.CanDeployAt(r, c)) { dR = r; dC = c; break; }
                if (dR < 0) throw new Exception("prep has no deploy tile");
                prep.RefreshDeployHighlight();
                // 高亮的配色 / 描边（tiles.js HL_STYLES.legal / ui/facingWheel.js FACING_STYLE）：0x3ce08c fill 0.26
                // line 0.90、0xff9c33 fill 0.36 line 1.0，每格一块内缩 0.05 的填充面 + 四条描边
                var hlFill = PortBoard3D.LastOverlayColor;
                var hlLine = PortBoard3D.LastOverlayLineColor;
                if (Math.Abs(hlFill.r - 0x3c / 255f) > 0.02f || Math.Abs(hlFill.a - 0.26f) > 0.02f)
                    throw new Exception("deploy highlight fill is not HL_STYLES.legal (" + hlFill + ")");
                if (Math.Abs(hlLine.a - 0.90f) > 0.02f)
                    throw new Exception("deploy highlight line alpha (" + hlLine.a + ")");
                if (PortBoard3D.LastOverlayVerts < prep.DeployHighlightCount * 20)
                    throw new Exception("deploy highlight has no per-tile outline ("
                        + PortBoard3D.LastOverlayVerts + " verts for " + prep.DeployHighlightCount + " tiles)");
                prep.RefreshRangePreview(dR, dC);
                if (prep.DeployHighlightCount <= 0) throw new Exception("prep deploy highlight empty");
                if (prep.RangePreviewCount <= 0) throw new Exception("prep range preview empty");
                if (Math.Abs(PortBoard3D.LastOverlayColor.r - 0xff / 255f) > 0.02f
                    || Math.Abs(PortBoard3D.LastOverlayColor.g - 0x9c / 255f) > 0.02f
                    || Math.Abs(PortBoard3D.LastOverlayColor.a - 0.36f) > 0.02f)
                    throw new Exception("facing preview fill is not FACING_STYLE (" + PortBoard3D.LastOverlayColor + ")");
                if (Math.Abs(PortBoard3D.LastOverlayLineColor.a - 1.0f) > 0.02f)
                    throw new Exception("facing preview line alpha (" + PortBoard3D.LastOverlayLineColor.a + ")");
                // 选中单位的范围是 `screens/game/marks.js` 的 SEL_RANGE：fill 0.30 / line 0.95
                prep.RefreshUnitRange(dR, dC, prep.HandUnit);
                if (prep.RangePreviewCount <= 0) throw new Exception("inspect range preview empty");
                if (Math.Abs(PortBoard3D.LastOverlayColor.a - 0.30f) > 0.02f
                    || Math.Abs(PortBoard3D.LastOverlayLineColor.a - 0.95f) > 0.02f)
                    throw new Exception("inspect range style is not SEL_RANGE (" + PortBoard3D.LastOverlayColor
                        + " / " + PortBoard3D.LastOverlayLineColor.a + ")");
                // 准备阶段的 pen：预览棋子是敌人骨架的 idle（朝左），战斗相机下隐藏
                if (host.PenVisible) throw new Exception("pen figures are visible in battle");
                if (prep.PenFigures <= 0) throw new Exception("prep pen has no figures");
                if (prep.PenSpines <= 0) throw new Exception("pen figures have no spine models");
                if (prep.PenSpines + prep.PenIcons < prep.PenFigures)
                    throw new Exception("some pen figures have no model or icon");
                if (!prep.PenVisible) throw new Exception("prep pen is hidden");
                var texPrep = RenderTexture2D(prep, W, H);
                File.WriteAllBytes(Path.Combine(root, "port-prep.png"), texPrep.EncodeToPNG());
                var after = texPrep.GetPixels32();
                int diff = 0;
                for (int i = 0; i < before.Length; i++)
                    if (Math.Abs(before[i].r - after[i].r) + Math.Abs(before[i].g - after[i].g)
                        + Math.Abs(before[i].b - after[i].b) > 12) diff++;
                if (diff < 200) throw new Exception("prep overlays did not render (diff=" + diff + ")");
                // 再拆掉两块叠加、重渲染：应与第一张几乎一致，证明上面的差异确实来自叠加
                var hiGo = goPrep.transform.Find("DeployHighlight");
                if (hiGo != null) UnityEngine.Object.DestroyImmediate(hiGo.gameObject);
                var rgGo = goPrep.transform.Find("RangePreview");
                if (rgGo != null) UnityEngine.Object.DestroyImmediate(rgGo.gameObject);
                var back = RenderPixels(prep, W, H);
                int backDiff = 0;
                for (int i = 0; i < before.Length; i++)
                    if (Math.Abs(before[i].r - back[i].r) + Math.Abs(before[i].g - back[i].g)
                        + Math.Abs(before[i].b - back[i].b) > 12) backDiff++;
                if (backDiff > diff / 4) throw new Exception("prep baseline unstable (back=" + backDiff + " diff=" + diff + ")");
                // 漏怪：最近的 'E' 目标格闪光（JS leakFlash → board.flashObjective 的终点盒 uFlash）
                host.Battle.Ev(new List<object> { "leak", (double)spawnEnemy.id });
                host.Tick(0.05);
                if (host.GateFlashes <= 0) throw new Exception("leak never flashed the objective box");

                // 真实关卡上的箱子（act1autochess_m01 的 3 个 crate）：开战矩形内的静态副本隐藏，模拟器装置单位画成盒子
                var crateGo = new GameObject("PortCrateBoard");
                var crateHost = crateGo.AddComponent<PortBattleHost>();
                crateHost.use3D = true;
                crateHost.prepMode = false;
                crateHost.specJson = "{\"v\":1,\"kind\":\"normal\",\"seed\":42,\"stageId\":\"act1autochess_m01\","
                    + "\"timeLimit\":10,\"players\":[{\"playerId\":\"p1\",\"dp\":99,\"units\":[{\"chessId\":\"chess_char_1_01_a\","
                    + "\"uid\":\"u1\",\"row\":10,\"col\":3,\"dir\":\"RIGHT\"}]}],\"spawns\":[],\"routes\":[],"
                    + "\"flags\":{},\"enemyOverrides\":{},\"content\":\"generic\"}";
                crateHost.Start();
                if (!crateHost.HasBattleCrates) throw new Exception("battle-rect static crates not built");
                if (!crateHost.BattleCratesHidden) throw new Exception("static crates inside the battle rect are still drawn");
                if (crateHost.DeviceUnits < 3)
                    throw new Exception("stage crates not drawn as device units (" + crateHost.DeviceUnits + ")");
                if (crateHost.DeviceBoxVerts <= 0) throw new Exception("stage crate boxes have no geometry");

                // 透明度（units.js 的 alpha 链）：活着的单位 = 1；死亡先整段播 Die（这期间仍是 1），
                // 最后 0.55 秒尾巴按剩余时间淡到 0；血条在整个死亡窗口里隐去，骨架材质的 `_Color.a` 跟着根透明度走
                var alphaEnemy = host.Battle.units.Find(x => x.side == "enemy" && x.alive && x.deployed);
                if (alphaEnemy == null) throw new Exception("no deployed enemy for the alpha check");
                host.Tick(0.05);
                float alphaAlive = host.UnitAlpha(alphaEnemy.id);
                if (Math.Abs(alphaAlive - 1f) > 1e-3f)
                    throw new Exception("live unit alpha is not 1 (" + alphaAlive + ")");
                host.Battle.Kill(alphaEnemy);
                host.Tick(0.05);
                if (host.UnitAlpha(alphaEnemy.id) < 0.999f)
                    throw new Exception("death fade starts before the Die clip ends");
                var dyingBar = host.Markers[alphaEnemy.id].transform.Find("hpfill");
                if (dyingBar != null && dyingBar.GetComponent<SpriteRenderer>().color.a > 1e-3f)
                    throw new Exception("hp bar not hidden during the death fade");
                float alphaDying = 1f;
                for (int i = 0; i < 120 && !host.Battle.finished; i++)
                {
                    host.Tick(0.1);
                    alphaDying = host.UnitAlpha(alphaEnemy.id);
                    if (alphaDying < 0.999f) break;
                }
                if (alphaDying >= 0.999f)
                    throw new Exception("death fade never started (" + alphaDying + " t=" + host.Battle.time
                        + " finished=" + host.Battle.finished + " active=" + host.Markers[alphaEnemy.id].activeSelf + ")");
                if (Math.Abs(host.SpineAlpha(alphaEnemy.id) - alphaDying) > 1e-3f)
                    throw new Exception("spine material alpha not applied ("
                        + host.SpineAlpha(alphaEnemy.id) + " != " + alphaDying + ")");
                for (int i = 0; i < 60 && host.UnitAlpha(alphaEnemy.id) > 1e-3f; i++) host.Tick(0.1);
                if (host.UnitAlpha(alphaEnemy.id) > 1e-3f)
                    throw new Exception("death fade never finished (" + host.UnitAlpha(alphaEnemy.id) + ")");
                if (!host.Battle.finished && host.Markers[alphaEnemy.id].activeSelf)
                    throw new Exception("dead unit marker never hidden");

                // 朝上的干员倒地：Back 没有 Die 就必须换成 Front（units.js `_wantsBack`）
                var upGo = new GameObject("PortUpBoard");
                var upHost = upGo.AddComponent<PortBattleHost>();
                upHost.use3D = true;
                upHost.prepMode = false;
                upHost.specJson = "{\"v\":1,\"kind\":\"normal\",\"seed\":7,\"stageId\":\"act1autochess_m01\","
                    + "\"timeLimit\":30,\"players\":[{\"playerId\":\"p1\",\"dp\":99,\"units\":[{\"chessId\":\"chess_char_1_01_a\","
                    + "\"uid\":\"u1\",\"row\":10,\"col\":4,\"dir\":\"UP\"}]}],\"spawns\":[],\"routes\":[],"
                    + "\"flags\":{},\"enemyOverrides\":{},\"content\":\"generic\"}";
                upHost.Start();
                upHost.Battle.timeLimit = 300;
                upHost.Battle.autoFinish = false;
                for (int i = 0; i < 6; i++) upHost.Tick(0.1);   // 出场淡入走完（0 → 1，4/s），alpha 才回到 1
                var upOp = upHost.Battle.allyUnits.Find(x => x.kind == "op");
                if (upOp == null) throw new Exception("up-facing operator not deployed");
                if (upHost.SpineLayerOf(upOp.id) != "back")
                    throw new Exception("up-facing operator is not on the back model (" + upHost.SpineLayerOf(upOp.id) + ")");
                var upBack = PortSpine.Load("/assets/spine/op/char_1_01_a/back", "char_1_01_a");
                bool backHasDie = PortSpine.HasAnimation(upBack, "Die");
                upHost.Battle.Kill(upOp);
                for (int i = 0; i < 10 && upHost.DownUnits == 0; i++) upHost.Tick(0.1);
                if (upHost.DownUnits == 0) throw new Exception("up-facing operator never went down");
                // 倒地状态要进官方特效的视图（`v.down`：skillfx / talentfx / funnelfx 见到就收起循环）
                var upView = upHost.Fx.ViewDictOf(upOp.id);
                if (upView == null || !Convert.ToBoolean(upView["down"]))
                    throw new Exception("downed operator's fx view is not marked down");
                string wantLayer = backHasDie ? "back" : "front";
                if (upHost.SpineLayerOf(upOp.id) != wantLayer)
                    throw new Exception("down layer is " + upHost.SpineLayerOf(upOp.id) + " (want " + wantLayer + ")");
                // 倒地表现（b.snap `down` / units.js setDown）：视图留在场上、停在 Die 最后一帧、alpha 0.92、
                // 头顶一个重新部署环（暗底 + 进度弧 + 倒计时文字）；离开 down 列表又没复活时只走 0.55 秒淡出
                if (upHost.DownRings != 1) throw new Exception("redeploy ring not built (" + upHost.DownRings + ")");
                // 倒地时只剩重新部署环（units.js `showBars = !prep && alive`）：血条 / 小牌都不画
                var upHpBg = upHost.Markers[upOp.id].transform.Find("hpbg");
                if (upHpBg != null && upHpBg.gameObject.activeSelf)
                    throw new Exception("downed operator still draws its hp bar");
                if (upHost.ChipVisible(upOp.id))
                    throw new Exception("downed operator still draws the tier chip");
                if (Math.Abs(upHost.UnitAlpha(upOp.id) - 0.92f) > 0.02f)
                    throw new Exception("down unit alpha (" + upHost.UnitAlpha(upOp.id) + ")");
                if (Math.Abs(upHost.SpineAlpha(upOp.id) - upHost.UnitAlpha(upOp.id)) > 1e-3f)
                    throw new Exception("down tint not applied to the model");
                float ringProgress = upHost.DownRingProgress(upOp.id);
                if (!(ringProgress > 0f && ringProgress < 1f))
                    throw new Exception("redeploy ring progress (" + ringProgress + ")");
                if (upHost.DownRingVerts(upOp.id) <= 0) throw new Exception("redeploy ring has no geometry");
                // `hudRings` 的进度弧是「黑边 + 白弧」两次描边（暗边不随状态染色）
                if (upHost.DownRingArcEdgeVerts(upOp.id) <= 0)
                    throw new Exception("redeploy ring arc has no dark edge");
                string ringLabel = upHost.DownRingLabel(upOp.id);
                if (!int.TryParse(ringLabel, out _))
                    throw new Exception("redeploy ring label is not the countdown (" + ringLabel + ")");
                float labelH = upHost.DownRingLabelHeight(upOp.id);
                if (!(labelH > 0.16f && labelH < 0.21f))
                    throw new Exception("redeploy ring label size (" + labelH + "，环直径 0.42)");
                var downMarker = upHost.Markers[upOp.id];
                if (!downMarker.activeSelf) throw new Exception("down unit left the field");
                var wantAt = PortCameraRig.WorldOf(upOp.tileC, upOp.tileR, upHost.UnitZOf(upOp.id));
                if (Vector3.Distance(downMarker.transform.position, wantAt) > 0.05f)
                    throw new Exception("down unit not laid on its body tile (" + downMarker.transform.position + ")");
                // 倒地干员仍在拾取列表里（render/app/pick.js 的 pickUnitOf：`alive === false && !down` 才跳过）
                var downSp = upHost.ViewCamera.WorldToScreenPoint(
                    PortCameraRig.WorldOf(upOp.tileC, upOp.tileR, upHost.UnitZOf(upOp.id)));
                var downPick = upHost.PickAt(new Vector2(downSp.x, downSp.y));
                if (downPick == null || Convert.ToInt32(downPick.id) != upOp.id)
                    throw new Exception("downed operator is not pickable ("
                        + (downPick != null ? downPick.id : null) + ")");
                upOp.respawnAt = double.PositiveInfinity;
                for (int i = 0; i < 10 && upHost.DownUnits > 0; i++) upHost.Tick(0.1);
                if (upHost.DownUnits != 0 || upHost.DownRings != 0)
                    throw new Exception("down state not cleared (" + upHost.DownUnits + "/" + upHost.DownRings + ")");
                upHost.Tick(0.2);   // 0.55 秒的淡出尾巴：过了这一小段就该小于 1
                if (upHost.UnitAlpha(upOp.id) >= 0.9f)
                    throw new Exception("left-down unit did not fade (" + upHost.UnitAlpha(upOp.id) + ")");
                for (int i = 0; i < 20 && upHost.UnitAlpha(upOp.id) > 1e-3f; i++) upHost.Tick(0.1);
                if (upHost.Markers[upOp.id].activeSelf)
                    throw new Exception("left-down unit marker never hidden");

                // 领袖的固定朝向 + Boss HUD 侧移（units.js FIXED_FACING / BOSS_HUD_DX，GitHub #648）：
                // 这些敌人永远按原画朝右；官方 prefab 的 `_bossHudOffset.x = 1.4` 把整条 HUD 挪到模型侧面。
                // 单独开一场，免得新增的出生 / tick 改动主战斗的时间线。
                var leadGo = new GameObject("PortLeaderBoard");
                var leadHost = leadGo.AddComponent<PortBattleHost>();
                leadHost.use3D = true;
                leadHost.prepMode = false;
                leadHost.speed = 4f;
                leadHost.Start();
                leadHost.Battle.timeLimit = 300;
                leadHost.Battle.autoFinish = false;
                leadHost.SetViewport(W, H);
                leadHost.Tick(0.1);
                var leaderEnemy = leadHost.Battle.SpawnEnemy("enemy_9021_acduml_2",
                    KitShared.M("pos", KitShared.L(10.0, 6.0)));
                if (leaderEnemy == null) throw new Exception("could not spawn the fixed-facing leader");
                leadHost.Tick(0.02);
                if (leadHost.SpineFacingOf(leaderEnemy.id) != 1)
                    throw new Exception("fixed-facing leader is not drawn facing right (" + leadHost.SpineFacingOf(leaderEnemy.id) + ")");
                float leaderAnchor = leadHost.HudAnchorDxOf(leaderEnemy.id);
                if (!(leaderAnchor > 0.3f))
                    throw new Exception("boss HUD offset missing (" + leaderAnchor + ")");
                var leaderBg = leadHost.Markers[leaderEnemy.id].transform.Find("hpbg");
                if (leaderBg == null || Math.Abs(leaderBg.localPosition.x - leaderAnchor) > 1e-3f)
                    throw new Exception("boss HUD is not beside the model ("
                        + (leaderBg != null ? leaderBg.localPosition.x : float.NaN) + " vs " + leaderAnchor + ")");
                // HUD 锚点是**屏幕**横移（units.js `hx = cam.project(x + hudDx, …).x`）：血条在屏幕上的 x
                // 要落在「单位位置 + hudDx 格」那次投影的 x 上（透视下与相机右轴的点积差一阶不等）
                float hudDxTiles = leadHost.BossHudDxOf(leaderEnemy.defId);
                if (!(hudDxTiles > 0f)) throw new Exception("BOSS_HUD_DX missing for the leader");
                var leadCam = leadHost.ViewCamera;
                Vector3 leadPos = leadHost.Markers[leaderEnemy.id].transform.position;
                float wantHudX = leadCam.WorldToScreenPoint(new Vector3(leadPos.x + hudDxTiles, leadPos.y, leadPos.z)).x;
                float gotHudX = leadCam.WorldToScreenPoint(leaderBg.position).x;
                if (Math.Abs(wantHudX - gotHudX) > 0.75f)
                    throw new Exception("boss HUD screen x " + gotHudX + " want " + wantHudX);
                // 巨型单位的命中矩形（data `hitArea`，render/pick.js 的 `area` / AREA_PICK）：点在身体旁的地面矩形里
                // 也能选中（领袖 w 4.95 × h 2.95、中心 +1 格）。刚出生的视图 alpha 还是 0（淡入），先推两帧
                leadHost.Tick(0.05);
                leadHost.Tick(0.05);
                var areaSp = leadHost.ViewCamera.WorldToScreenPoint(
                    PortCameraRig.WorldOf(leaderEnemy.x + 2.0, leaderEnemy.y, 0f));
                var areaPick = leadHost.PickAt(new Vector2(areaSp.x, areaSp.y));
                if (areaPick == null || Convert.ToInt32(areaPick.id) != leaderEnemy.id)
                {
                    var eTbl = (Dictionary<string, object>)leadHost.Tables["enemies"];
                    var eRec = (Dictionary<string, object>)eTbl[leaderEnemy.defId];
                    var ha = eRec.ContainsKey("hitArea") ? (Dictionary<string, object>)eRec["hitArea"] : null;
                    var rect = ha != null ? Pick.HitRectAt(leaderEnemy.x, leaderEnemy.y, ha) : null;
                    string diag = ha == null ? "no hitArea" : "hitArea keys=" + ha.Count;
                    diag += rect != null ? " rect=" + rect.x0 + ".." + rect.x1 + " / " + rect.y0 + ".." + rect.y1 : " rect=null";
                    diag += " pt=" + (leadHost.HoverGround != null
                        ? leadHost.HoverGround.x + "," + leadHost.HoverGround.y : "null");
                    throw new Exception("leader hit area is not pickable ("
                        + (areaPick != null ? areaPick.id : null) + "; deployed=" + leaderEnemy.deployed
                        + ", at " + leaderEnemy.x + "," + leaderEnemy.y + "; " + diag + ")");
                }
                // 快照按 dir 走（x 逐帧 ±0.2）：领袖仍朝右；普通敌人跟着速度翻面
                void InjectWalk(int id, double dir)
                {
                    int n = 0;
                    foreach (var fr in leadHost.Buffer.snaps)
                    {
                        if (!fr.units.TryGetValue((double)id, out var tup)) continue;
                        tup[1] = 6.0 + dir * 0.2 * n++;
                    }
                }
                double WalkVx(int id) => leadHost.TrySample(id, out var sm) ? sm.vx : 0.0;
                void DriveUntil(int id, double dir)
                {
                    for (int i = 0; i < 12 && Math.Sign(WalkVx(id)) != Math.Sign(dir); i++)
                    {
                        InjectWalk(id, dir);
                        leadHost.Tick(0.05);
                    }
                    if (Math.Sign(WalkVx(id)) != Math.Sign(dir))
                        throw new Exception("could not drive unit " + id + " " + dir + " (vx=" + WalkVx(id) + ")");
                }
                DriveUntil(leaderEnemy.id, -1.0);
                if (leadHost.SpineFacingOf(leaderEnemy.id) != 1)
                    throw new Exception("fixed-facing leader turned left (vx=" + WalkVx(leaderEnemy.id)
                        + ", facing=" + leadHost.SpineFacingOf(leaderEnemy.id) + ")");
                var normalEnemy = leadHost.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(5.0, 6.0)));
                if (normalEnemy == null) throw new Exception("could not spawn a control enemy");
                leadHost.Tick(0.02);
                DriveUntil(normalEnemy.id, 1.0);
                if (leadHost.SpineFacingOf(normalEnemy.id) != 1)
                    throw new Exception("a regular enemy did not turn right (vx=" + WalkVx(normalEnemy.id)
                        + ", facing=" + leadHost.SpineFacingOf(normalEnemy.id) + ")");
                DriveUntil(normalEnemy.id, -1.0);
                if (leadHost.SpineFacingOf(normalEnemy.id) != -1)
                    throw new Exception("a regular enemy did not turn left (vx=" + WalkVx(normalEnemy.id)
                        + ", facing=" + leadHost.SpineFacingOf(normalEnemy.id) + ")");
                // 官方特效视图的朝向也要跟画出来的符号（units.js 的 `visFacing`，不是部署朝向）
                var leaderFxView = leadHost.Fx.ViewDictOf(leaderEnemy.id);
                if (leaderFxView == null || Convert.ToDouble(leaderFxView["visFacing"]) != 1.0)
                    throw new Exception("leader fx view is not facing right");
                var normalFxView = leadHost.Fx.ViewDictOf(normalEnemy.id);
                if (normalFxView == null || Convert.ToDouble(normalFxView["visFacing"]) != -1.0)
                    throw new Exception("normal enemy fx view is not facing left");
                // 没有 BOSS_HUD_DX 的敌人 HUD 留在中心
                if (Math.Abs(leadHost.HudAnchorDxOf(normalEnemy.id)) > 1e-4f)
                    throw new Exception("a regular enemy got a boss HUD offset");
                if (Math.Abs(leadHost.Markers[normalEnemy.id].transform.Find("hpbg").localPosition.x) > 1e-3f)
                    throw new Exception("a regular enemy's HUD is not centered");

                // 程序化技能起手 / 光环（fx/rings.js `skill`）：官方技能特效没接手的单位（这里用一只没有技能的敌人）
                // 走 fallback —— 金色光柱 + 白芯、胸口 flare/glow、shock/hex 两圈地面环、10 颗光点 + 常驻光环
                var fxSkillEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 6.0)));
                if (fxSkillEnemy == null) throw new Exception("could not spawn an enemy for the skill fx check");
                host.Tick(0.02);
                int bursts0 = host.Fx.SkillBursts;
                int skillParts0 = host.Fx.Sim.Particles.Parts.Count;
                int rings2 = host.Fx.Sim.Rings.Rings.Count;
                int auras0 = host.Fx.Sim.Rings.Auras.Count;
                host.Battle.Ev(new List<object> { "skill", (double)fxSkillEnemy.id, 1.0 });
                host.Tick(0.02);
                if (host.Fx.SkillBursts != bursts0 + 1)
                    throw new Exception("procedural skill burst did not run (" + host.Fx.SkillBursts + ")");
                if (host.Fx.Sim.Particles.Parts.Count < skillParts0 + 4)
                    throw new Exception("skill burst spawned no particles ("
                        + (host.Fx.Sim.Particles.Parts.Count - skillParts0) + ")");
                if (host.Fx.Sim.Rings.Rings.Count < rings2 + 2)
                    throw new Exception("skill burst spawned no rings ("
                        + (host.Fx.Sim.Rings.Rings.Count - rings2) + ")");
                if (!host.Fx.Sim.Rings.Rings.Exists(r => r.tex == "shock" && r.r1 > 1.6))
                    throw new Exception("skill shock ring missing or wrong size");
                if (!host.Fx.Sim.Rings.Rings.Exists(r => r.tex == "hex"))
                    throw new Exception("skill hex ring missing");
                if (host.Fx.Sim.Rings.Auras.Count != auras0 + 1)
                    throw new Exception("skill aura not created (" + host.Fx.Sim.Rings.Auras.Count + ")");
                host.Fx.Advance(0.1f);
                var aura = host.Fx.Sim.Rings.Auras.Find(a => a.view != null && a.view.id == fxSkillEnemy.id);
                if (aura == null || !(aura.alpha > 0.3))
                    throw new Exception("skill aura did not fade in (" + (aura != null ? aura.alpha : -1) + ")");
                // 光环每 0.3 秒冒一颗上升的金色光点（rings.js 的 mote；fadeIn 0.1 与爆发火花区分）
                host.Fx.Advance(0.35f);
                if (!host.Fx.Sim.Particles.Parts.Exists(p => p.fadeIn > 0 && Math.Abs(p.tint - 0xffe28a) < 0.5))
                    throw new Exception("skill aura never emitted a mote");
                int ends0 = host.Fx.SkillEnds;
                host.Battle.Ev(new List<object> { "skill", (double)fxSkillEnemy.id, 0.0 });
                host.Tick(0.02);
                if (host.Fx.SkillEnds != ends0 + 1)
                    throw new Exception("procedural skill end did not run");
                if (aura == null || !aura.off) throw new Exception("skill aura is not turning off");
                for (int i = 0; i < 20 && host.Fx.Sim.Rings.Auras.Count > auras0; i++) host.Fx.Advance(0.05f);
                if (host.Fx.Sim.Rings.Auras.Count > auras0)
                    throw new Exception("skill aura never faded out (" + host.Fx.Sim.Rings.Auras.Count + ")");

                // 快照的 `layers`（命中抵消的护盾层数）要进官方特效的视图：talentfx 的护盾层堆叠按它切
                var layersOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (layersOp == null) throw new Exception("no operator for the fx layers check");
                foreach (var fr in host.Buffer.snaps)
                    (fr.layers ?? (fr.layers = new Dictionary<object, double>()))[(double)layersOp.id] = 3.0;
                host.Tick(0.02);
                var layersView = host.Fx.ViewDictOf(layersOp.id);
                if (layersView == null || !layersView.TryGetValue("layers", out var layersVal)
                    || Math.Abs(Convert.ToDouble(layersVal) - 3.0) > 1e-6)
                    throw new Exception("snapshot layers not exposed to the fx view ("
                        + (layersView != null && layersView.TryGetValue("layers", out var q) ? q : null) + ")");
                // 官方特效的 info 用完整的 unitInfo（ownerId / dir / facing 必有；form / diy 在 0.4 缺省即丢），
                // skillfx / talentfx / diy 的攻击行按这些字段选记录，spine 仍是特效索引用的键
                var infoView = layersView != null && layersView.TryGetValue("info", out var infoRaw)
                    ? infoRaw as Dictionary<string, object> : null;
                if (infoView == null
                    || !infoView.ContainsKey("ownerId") || !infoView.ContainsKey("dir")
                    || !infoView.ContainsKey("facing"))
                    throw new Exception("fx info is missing the unitInfo fields ("
                        + (infoView == null ? "null" : string.Join(",", infoView.Keys)) + ")");
                if ((infoView["spine"] as string) != host.FxUnitKey(layersOp))
                    throw new Exception("fx info spine key changed (" + infoView["spine"] + ")");
                // 快照的 anim 要进官方特效视图（skillfx 按 `v.anim === ANIM.SKILL` 开敌人技能窗口；
                // `Unit.anim` 从来没人写，读它永远是 0）
                bool sawSkillAnim = false;
                for (int i = 0; i < 6 && !sawSkillAnim; i++)
                {
                    foreach (var fr in host.Buffer.snaps)
                        if (fr.units.TryGetValue((double)layersOp.id, out var tup) && tup.Count > 8)
                            tup[8] = (double)Snapshot.Anim.SKILL;
                    host.Tick(0.02);
                    var animView = host.Fx.ViewDictOf(layersOp.id);
                    sawSkillAnim = animView != null && Convert.ToInt32(animView["anim"]) == Snapshot.Anim.SKILL;
                }
                if (!sawSkillAnim)
                    throw new Exception("snapshot anim not exposed to the fx view");

                // 技能槽的独立剪辑组（spine.js setSkillIndex / _applyRoles）：多技能 Boss 的 cast 事件换到
                // `anims.skills[index]`（盐风主教昆图斯；0.4 的 assets.json 把 principal 指向 Skill_02，
                // 0.3.1 是 Skill_01）；快速敌人走自己的 Run 循环（units.js moveFast）
                var slotEnemy = host.Battle.SpawnEnemy("enemy_1521_dslily",
                    KitShared.M("pos", KitShared.L(3.0, 6.0)));
                if (slotEnemy == null) throw new Exception("could not spawn the multi-skill boss");
                host.Tick(0.05);
                if (host.SkillClipOf(slotEnemy.id) != "Skill_02")
                    throw new Exception("multi-skill boss default skill clip (" + host.SkillClipOf(slotEnemy.id) + ")");
                host.Battle.Ev(new List<object> { "cast", (double)slotEnemy.id, 2.0, 1.0 });
                host.Tick(0.05);
                if (host.SkillClipOf(slotEnemy.id) != "Skill_03")
                    throw new Exception("cast slot did not swap the skill clip (" + host.SkillClipOf(slotEnemy.id) + ")");
                if (host.MoveClipOf(fxSkillEnemy.id) != "Run_Loop")
                    throw new Exception("fast enemy does not use the Run cycle (" + host.MoveClipOf(fxSkillEnemy.id) + ")");
                var slowEnemy = host.Battle.SpawnEnemy("enemy_1305_mhslim",
                    KitShared.M("pos", KitShared.L(3.0, 8.0)));
                if (slowEnemy == null) throw new Exception("could not spawn the slow control enemy");
                host.Tick(0.05);
                if (host.MoveClipOf(slowEnemy.id) != "Move_Loop")
                    throw new Exception("slow enemy uses the Run cycle (" + host.MoveClipOf(slowEnemy.id) + ")");

                // 漏怪（render/app.js 的 `leak` 分支）：不播 Die，只把视图淡出 0.25 秒
                // （`v.alive = false; v.dying = v.dieDur = 0.25`，模型停在当前剪辑上）
                var leakEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 6.0)));
                if (leakEnemy == null) throw new Exception("could not spawn the leak enemy");
                host.Tick(0.05);
                string leakClip = host.SpineClipOf(leakEnemy.id);
                if (string.IsNullOrEmpty(leakClip)) throw new Exception("leak enemy has no spine clip");
                host.Battle.Leak(leakEnemy);
                host.Tick(0.02);
                if (Math.Abs(host.DieWindowOf(leakEnemy.id) - PortBattleHost.VANISH_FADE) > 1e-4f)
                    throw new Exception("leak fade window is " + host.DieWindowOf(leakEnemy.id) + " want "
                        + PortBattleHost.VANISH_FADE);
                if (host.SpineClipOf(leakEnemy.id) == "Die")
                    throw new Exception("leak played the Die clip");
                if (host.SpineClipOf(leakEnemy.id) != leakClip)
                    throw new Exception("leak changed the model clip (" + leakClip + " -> "
                        + host.SpineClipOf(leakEnemy.id) + ")");
                float leakAlpha = host.UnitAlpha(leakEnemy.id);
                if (!(leakAlpha > 0f && leakAlpha < 0.5f))
                    throw new Exception("leak fade did not start (" + leakAlpha + ")");
                // `fx.leak()`（zones.js）：屏幕红色脉动 0.9 秒，alpha = sin(vigT/0.9·π)·0.55
                if (!(host.Fx.Sim.VigT > 0))
                    throw new Exception("leak did not arm the screen vignette");
                double vigPeak = host.Fx.Sim.VigAlpha;
                for (int i = 0; i < 10 && host.Markers[leakEnemy.id].activeSelf; i++)
                {
                    host.Tick(0.05);
                    vigPeak = Math.Max(vigPeak, host.Fx.Sim.VigAlpha);
                }
                if (host.Markers[leakEnemy.id].activeSelf)
                    throw new Exception("leaked unit never disappeared");
                if (vigPeak < 0.3)
                    throw new Exception("leak vignette never pulsed (" + vigPeak + ")");
                // 红色暗角贴图（textures.js `redVignette`）：径向渐变 r 70→182（÷128），alpha 0→0.9 线性——
                // 中心全透明、边中点 ≈ 0.47、四角 ≈ 0.82（不是 smoothstep）
                float vigCenter = host.Fx.VigAlphaAt(0, 0);
                if (vigCenter > 0.02f)
                    throw new Exception("vignette center is not transparent (" + vigCenter + ")");
                float vigEdge = host.Fx.VigAlphaAt(1, 0);
                if (Math.Abs(vigEdge - 0.47f) > 0.06f)
                    throw new Exception("vignette edge alpha " + vigEdge + " want ≈ 0.47");
                float vigCorner = host.Fx.VigAlphaAt(0.95, 0.95);
                if (Math.Abs(vigCorner - 0.82f) > 0.06f)
                    throw new Exception("vignette corner alpha " + vigCorner + " want ≈ 0.82");
                // 全屏色脉冲（`fx/system.js` 的 `tintSprite.blendMode = ADD`）：必须用加色材质画
                host.Fx.Sim.FlashScreen(0xff7a33, 0.5);
                host.Fx.Advance(1f / 60f);
                if (!host.Fx.TintOverlayAdditive)
                    throw new Exception("flashScreen overlay is not additive");
                // 地块闪烁的描边（zones.js `tileFlash` 的 Graphics 描边）：线宽 `max(1, p.s·0.03)` **屏幕像素**，
                // 每块地四条边各一个四边形（16 个顶点），不是固定比例的边框贴图
                host.Fx.Sim.SimFx("telegraph", 10.0, 9.0,
                    new Dictionary<string, object> { ["r"] = 1.0, ["dur"] = 0.5, ["tiles"] = true });
                host.Fx.Advance(1f / 60f);
                if (host.Fx.TileFlashBorderVerts < 16)
                    throw new Exception("tile flash border has no geometry (" + host.Fx.TileFlashBorderVerts + ")");
                if (host.Fx.TileFlashBorderVerts % 16 != 0)
                    throw new Exception("tile flash border is not per-edge quads (" + host.Fx.TileFlashBorderVerts + ")");
                if (!(host.Fx.TileFlashLineWidth >= 1.0 && host.Fx.TileFlashLineWidth < 8.0))
                    throw new Exception("tile flash line width (" + host.Fx.TileFlashLineWidth + ")");

                // 离开快照的活单位（`b.snap.units` 只收 `alive && deployed && !hidden`，隐匿的单位从快照里消失）：
                // `syncBattle` 的「left the snapshot」只写 `v.dying = v.dieDur = 0.25`，回来时 JS 重建视图（淡入）
                var hideEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 4.0)));
                if (hideEnemy == null) throw new Exception("could not spawn the hidden enemy");
                host.Tick(0.05);
                string hideClip = host.SpineClipOf(hideEnemy.id);
                hideEnemy.hidden = true;
                host.Tick(0.02);
                if (Math.Abs(host.DieWindowOf(hideEnemy.id) - PortBattleHost.VANISH_FADE) > 1e-4f)
                    throw new Exception("hidden enemy fade window is " + host.DieWindowOf(hideEnemy.id));
                if (host.SpineClipOf(hideEnemy.id) == "Die")
                    throw new Exception("hidden enemy played the Die clip");
                if (host.SpineClipOf(hideEnemy.id) != hideClip)
                    throw new Exception("hidden enemy changed the model clip (" + hideClip + " -> "
                        + host.SpineClipOf(hideEnemy.id) + ")");
                float hideAlpha = host.UnitAlpha(hideEnemy.id);
                if (!(hideAlpha > 0f && hideAlpha < 0.5f))
                    throw new Exception("hidden fade did not start (" + hideAlpha + ")");
                for (int i = 0; i < 10 && host.Markers[hideEnemy.id].activeSelf; i++) host.Tick(0.05);
                if (host.Markers[hideEnemy.id].activeSelf)
                    throw new Exception("hidden unit never disappeared");
                hideEnemy.hidden = false;
                host.Tick(0.02);
                if (host.DieWindowOf(hideEnemy.id) > 1e-6f)
                    throw new Exception("reappearing unit kept the fade window ("
                        + host.DieWindowOf(hideEnemy.id) + ")");
                if (!host.Markers[hideEnemy.id].activeSelf)
                    throw new Exception("reappearing unit did not come back");
                if (!(host.UnitAlpha(hideEnemy.id) < 1f))
                    throw new Exception("reappearing unit did not fade in (" + host.UnitAlpha(hideEnemy.id) + ")");

                // units.js `onAttack`：敌人按目标方向转身（|dx| > 0.1），并记下朝目标的攻击前冲
                // （`lungeDir` / `lunge = 1`，0.12 格 × sin(π·lunge)，按 5/s 衰减；装置没有这一段）
                var turnEnemy = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 6.0)));
                if (turnEnemy == null) throw new Exception("could not spawn the turning enemy");
                var rightTarget = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 8.0)));
                if (rightTarget == null) throw new Exception("could not spawn the right target");
                host.PlayUnitAttack(turnEnemy, rightTarget);
                if (host.SpineFacingOf(turnEnemy.id) != 1)
                    throw new Exception("enemy did not turn towards a right-hand target ("
                        + host.SpineFacingOf(turnEnemy.id) + ")");
                if (Math.Abs(host.LungeOf(turnEnemy.id) - 1.0) > 1e-6)
                    throw new Exception("attack lunge not set (" + host.LungeOf(turnEnemy.id) + ")");
                var leftTarget = host.Battle.SpawnEnemy("enemy_1000_gopro_2",
                    KitShared.M("pos", KitShared.L(11.0, 4.0)));
                if (leftTarget == null) throw new Exception("could not spawn the left target");
                host.PlayUnitAttack(turnEnemy, leftTarget);
                if (host.SpineFacingOf(turnEnemy.id) != -1)
                    throw new Exception("enemy did not turn towards a left-hand target ("
                        + host.SpineFacingOf(turnEnemy.id) + ")");
                var anyDevice = host.Battle.units.Find(x => x.kind == "device" && x.alive);
                if (anyDevice != null)
                {
                    host.PlayUnitAttack(anyDevice, rightTarget);
                    if (host.LungeOf(anyDevice.id) != 0)
                        throw new Exception("device got an attack lunge (" + host.LungeOf(anyDevice.id) + ")");
                }
                host.Tick(0.6);
                if (host.LungeOf(turnEnemy.id) > 1e-6)
                    throw new Exception("attack lunge never decayed (" + host.LungeOf(turnEnemy.id) + ")");

                // 血条低血量配色（units.js `_updateHud`：我方 k < 0.3 → COLORS.hpAllyLow，否则 hpAlly；敌人恒 hpEnemy）
                var lowOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (lowOp == null) throw new Exception("no operator for the hp colour check");
                double lowMax = lowOp.maxHp;
                void InjectHp(double frac)
                {
                    foreach (var fr in host.Buffer.snaps)
                        if (fr.units.TryGetValue((double)lowOp.id, out var tup) && tup.Count > 4)
                        {
                            tup[3] = Math.Max(1, lowMax * frac);
                            tup[4] = lowMax;
                        }
                }
                InjectHp(0.2);
                host.Tick(0.05);
                var lowFill = host.Markers[lowOp.id].transform.Find("hpfill");
                if (lowFill == null) throw new Exception("operator has no hp fill");
                var lowCol = lowFill.GetComponent<SpriteRenderer>().color;
                if (Math.Abs(lowCol.r - 0xe8 / 255f) > 0.02f || Math.Abs(lowCol.g - 0xc5 / 255f) > 0.02f)
                    throw new Exception("low-hp fill is not hpAllyLow (" + lowCol + ")");
                InjectHp(0.9);
                host.Tick(0.05);
                var highCol = lowFill.GetComponent<SpriteRenderer>().color;
                if (Math.Abs(highCol.r - 0x5f / 255f) > 0.02f || Math.Abs(highCol.g - 0xe0 / 255f) > 0.02f)
                    throw new Exception("healthy fill is not hpAlly (" + highCol + ")");

                // units.js `onDeploy`：每次 `deploy` 事件都 `fadeIn = 0`（重新淡入），不只是第一次出生
                var fadeOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (fadeOp == null) throw new Exception("no operator for the deploy fade check");
                for (int i = 0; i < 40 && host.UnitAlpha(fadeOp.id) < 1f; i++) host.Tick(0.05);
                if (host.UnitAlpha(fadeOp.id) < 1f)
                    throw new Exception("operator never finished fading in (" + host.UnitAlpha(fadeOp.id) + ")");
                host.Battle.Ev(new List<object> { "deploy", (double)fadeOp.id });
                host.Tick(0.02);   // 事件在 SyncUnits 之后消费（JS 同帧、端口晚一帧）
                host.Tick(0.02);
                if (!(host.UnitAlpha(fadeOp.id) < 0.5f))
                    throw new Exception("deploy did not restart the fade-in (" + host.UnitAlpha(fadeOp.id) + ")");

                // HUD 的可见性与标记不同（units.js `hud.alpha = down ? fadeIn : dying > 0 ? 0 : alpha`）：
                // 死亡淡出窗口里标记仍在（播 Die / 淡出），整条 HUD（血条 / SP / 小牌 / 狼尾 / 金币 / 元素 / 状态图标）不画
                var hudOp = host.Battle.allyUnits.Find(x => x.kind == "op" && x.alive && x.deployed);
                if (hudOp == null) throw new Exception("no operator for the dying-HUD check");
                host.Tick(0.02);
                if (!host.ChipVisible(hudOp.id))
                    throw new Exception("operator chip is not drawn before the death");
                hudOp.alive = false;
                hudOp.removeReason = "killed";
                host.Tick(0.02);
                if (!host.Markers[hudOp.id].activeSelf)
                    throw new Exception("dying unit's marker should stay for its death window");
                if (host.ChipVisible(hudOp.id))
                    throw new Exception("dying unit still draws the HUD chip");

                // 相机飞行（render/app.js setCamera）：`CAMERA_MS = 750`、`easeInOutCubic`；
                // 0.375 秒正好走到一半，缓动值 = easeInOutCubic(0.5) = 0.5
                var camFrom = PortCameraRig.ViewCamera("prep", W, H);
                host.BeginCameraLerp(camFrom);
                host.AdvanceCamera(0.375f);
                if (Math.Abs(host.CameraLerpT - 0.5) > 0.01)
                    throw new Exception("camera lerp duration (" + host.CameraLerpT + " after 0.375s)");
                if (Math.Abs(host.CameraLerpEase - 0.5) > 0.01)
                    throw new Exception("camera lerp is not easeInOutCubic (" + host.CameraLerpEase + " at t=0.5)");
                if (Math.Abs(host.CameraLerpEase - Projection.EaseInOutCubic(host.CameraLerpT)) > 1e-9)
                    throw new Exception("camera lerp easing (" + host.CameraLerpEase + ")");

                // 官方场景的分区跟着取景走（view.js `boardArea` + scene.js `setArea`）：准备场按 prep 建（含整备带，
                // HIDDEN@1），开战后 boss 场换成分区里的 boss 半场（HIDDEN@3），HIDDEN@1 不再建。
                {
                    var sbGo = new GameObject("PortSceneBossPrep");
                    var sbHost = sbGo.AddComponent<PortBattleHost>();
                    sbHost.use3D = true;
                    sbHost.prepMode = true;
                    sbHost.specJson = "{\"v\":1,\"kind\":\"boss\",\"seed\":7,\"stageId\":\"act1autochess_m01\","
                        + "\"timeLimit\":30,\"boss\":{\"poolHp\":100,\"poolMax\":100},"
                        + "\"players\":[{\"playerId\":\"p1\",\"dp\":99,\"units\":[{\"chessId\":\"chess_char_3_12_a\","
                        + "\"uid\":\"u1\",\"row\":10,\"col\":4,\"dir\":\"RIGHT\"}]}],\"spawns\":[],\"routes\":[],"
                        + "\"flags\":{},\"enemyOverrides\":{},\"content\":\"generic\"}";
                    sbHost.Start();
                    if (sbHost.SceneKind != "prep" || !sbHost.SceneGroups.Contains("HIDDEN@1")
                        || sbHost.SceneGroups.Contains("HIDDEN@3"))
                        throw new Exception("prep scene groups (" + sbHost.SceneKind + ": "
                            + string.Join(",", sbHost.SceneGroups) + ")");
                    sbHost.StartBattle();
                    if (sbHost.SceneKind != "boss" || !sbHost.SceneGroups.Contains("HIDDEN@3")
                        || sbHost.SceneGroups.Contains("HIDDEN@1") || sbHost.Board == null)
                        throw new Exception("boss scene groups after battle start (" + sbHost.SceneKind + ": "
                            + string.Join(",", sbHost.SceneGroups) + ")");
                    UnityEngine.Object.DestroyImmediate(sbGo);
                }

                Debug.Log("PORT-3D-BATTLE OK t=" + host.Battle.time + " markers=" + host.Markers.Count
                    + " spine=" + host.SpineUnits + " base=" + host.SpineBaseSwitches
                    + " atkClip=" + host.SpineAttackClips + " skill=" + host.SpineSkillClips
                    + "/" + host.SkillOnceClips + "/" + host.SkillEndPendingHits
                    + " atkPlan=" + host.SpineAttackFromHit + "/" + host.SpineAttackWhole
                    + " status=" + statusSpawns + " ring=" + host.Fx.SpawnRings
                    + " talent=" + host.Fx.TalentDeploySpawns + " chain=" + host.Fx.ChainedSpawns
                    + " dmg=" + host.Fx.DmgCount + " atk=" + host.Fx.AttackCount + " fx=" + host.Fx.FxCount
                    + " reds=" + reds + " greens=" + greens + " bars=" + bars
                    + " dev=" + host.DeviceUnits + "/" + host.DeviceBoxVerts + " heads=" + host.DeviceTurretHeads
                    + " breaks=" + host.DeviceBreaks + "/" + host.Fx.CrateBreaks
                    + " boxA=" + boxAlpha.ToString("0.00")
                    + " fxDeaths=" + host.Fx.DeathFx + " fxDeploys=" + host.Fx.DeployFx
                    + " pops=" + host.Fx.LayerPops + "/" + host.Fx.BountyPops
                    + " forms=" + host.FormSwitches
                    + " crates=" + crateHost.DeviceUnits + "/" + (crateHost.BattleCratesHidden ? 1 : 0)
                    + " pen=" + prep.PenFigures + "/" + prep.PenSpines
                    + " units=" + host.Battle.units.Count
                    + " prepDiff=" + diff + " prepBack=" + backDiff
                    + " highlight=" + prep.DeployHighlightCount + " range=" + prep.RangePreviewCount
                    + " gateFlash=" + host.GateFlashes
                    + " alpha=" + alphaDying.ToString("0.00")
                    + " down=" + ringProgress.ToString("0.00")
                    + " upBackDie=" + (backHasDie ? 1 : 0)
                    + " slide=" + movedTiles.ToString("0.00")
                    + " hover=" + flyHover.ToString("0.00")
                    + " chip=" + chipText + "/" + chipH.ToString("0.000")
                    + " token=" + tokenScale.ToString("0.00")
                    + " elem=" + expK.ToString("0.00") + "/" + elAlpha.ToString("0.00")
                    + " wolf=" + wolfLit + "/" + wolfOn
                    + " coin=" + host.CoinRowText(elUnit.id)
                    + " sp=" + spFill.ToString("0.00") + "/" + host.SpBarHeight(spUnit.id).ToString("0.000")
                    + " ghost=" + ghostFrac.ToString("0.00")
                    + " hudShake=" + bossShake.ToString("0.00") + "/" + bossDx.ToString("0.000")
                    + " leader=" + leaderAnchor.ToString("0.00") + "/" + leadHost.SpineFacingOf(leaderEnemy.id)
                    + " skillFx=" + host.Fx.SkillBursts + "/" + host.Fx.SkillEnds
                    + " wire=" + wireBoxes.LastScalePx.ToString("0.0") + "/" + wireBoxes.LastLineWidth.ToString("0.000")
                    + " blocked=" + Math.Abs(blockX).ToString("0.00")
                    + " icons=" + iconKeys.Length
                    + " ammo=" + host.AmmoCountText(spUnit.id)
                    + " bar=" + barW.ToString("0.00")
                    + " flash=" + host.HitFlashes
                    + " swap=" + swap0.ToString("0.00")
                    + " alias=" + (host.Markers[aliasEnemy.id].GetComponentInChildren<Spine.Unity.SkeletonAnimation>() != null ? 1 : 0));
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-3D-BATTLE FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>用宿主的相机离屏渲染一帧，返回像素。</summary>
        static Color32[] RenderPixels(PortBattleHost host, int w, int h)
        {
            var tex = RenderTexture2D(host, w, h);
            var px = tex.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex);
            return px;
        }

        /// <summary>用宿主的相机离屏渲染一张纹理（调用方负责销毁）。</summary>
        static Texture2D RenderTexture2D(PortBattleHost host, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24);
            host.ViewCamera.targetTexture = rt;
            host.ViewCamera.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new UnityEngine.Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            host.ViewCamera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }
    }
}
