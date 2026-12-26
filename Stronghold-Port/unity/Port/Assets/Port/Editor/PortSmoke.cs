// unity/Port/Assets/Port/Editor/PortSmoke.cs
//
// Unity 层冒烟：确认 Unity 能编译 Stronghold.Sim 包、从 StreamingAssets 读真实数据、按同一个 spec 跑完整场战斗，
// 并得到与 Node/C# 对拍完全相同的 resultDigest（JSON 字节 + FNV 哈希）。
//
// 批处理：
//   node tools/sync-unity-data.mjs
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortSmoke.Run
//
// 期望值来自 reference/parity/battlerun.expected.json（tools/dump-battle-run.mjs 生成）。
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortSmoke
    {
        const string EXPECTED = "reference/parity/battlerun.expected.json";

        public static void Run()
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                var expectedPath = Path.Combine(root, EXPECTED);
                if (!File.Exists(expectedPath))
                    throw new Exception("missing expected digest: " + expectedPath + " (run node tools/dump-battle-run.mjs)");
                var expected = (Dictionary<string, object>)Json.Parse(File.ReadAllText(expectedPath));

                var tables = PortData.LoadStreaming();
                var spec = PortDemoSpec.Build(tables);
                var battle = Spec.CreateBattleFromSpec(spec, tables);
                battle.Start();
                battle.RunToEnd();
                var digest = Spec.ResultDigest(battle.Result());

                string wantJson = Convert.ToString(KitShared.Get(expected, "digest") is Dictionary<string, object> d
                    ? KitShared.Get(d, "json") : null);
                string wantHash = Convert.ToString(KitShared.Get(expected, "digest") is Dictionary<string, object> d2
                    ? KitShared.Get(d2, "hash") : null);
                string gotJson = Convert.ToString(KitShared.Get(digest, "json"));
                string gotHash = Convert.ToString(KitShared.Get(digest, "hash"));

                Check(battle.finished == Json.Truthy(KitShared.Get(expected, "finished")), "finished");
                Check(battle.reason == Convert.ToString(KitShared.Get(expected, "reason")), "reason");
                Check(Math.Abs(battle.time - KitShared.Num(KitShared.Get(expected, "time"), -1)) < 1e-9, "time");
                Check(battle.tickCount == (int)KitShared.Num(KitShared.Get(expected, "tickCount"), -1), "tickCount");
                Check(battle.killed == KitShared.Num(KitShared.Get(expected, "killed"), -1), "killed");
                Check(battle.total == KitShared.Num(KitShared.Get(expected, "total"), -1), "total");
                Check(battle.errorCount == KitShared.Num(KitShared.Get(expected, "errors"), -1), "errors");
                Check(gotHash == wantHash, "digest.hash (" + gotHash + " != " + wantHash + ")");
                Check(gotJson == wantJson, "digest.json");
                VerifyAssets(tables);

                Debug.Log("PORT-SMOKE OK hash=" + gotHash + " time=" + battle.time + " ticks=" + battle.tickCount);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-SMOKE FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("mismatch: " + what);
        }

        /// <summary>
        /// 资源树（StreamingAssets/stronghold-assets）的路径与解码：data 里的 path 能直接读到文件，png 能解码成预期尺寸。
        /// 树不在时只打一行 SKIP（它由 tools/import-assets.ps1 从 Forge 发行包生成，不入库）。
        /// </summary>
        static void VerifyAssets(Dictionary<string, object> tables)
        {
            if (!Directory.Exists(PortAssets.Root))
            {
                Debug.Log("PORT-ASSETS SKIP (run tools/import-assets.ps1)");
                return;
            }

            var assets = (Dictionary<string, object>)tables["assets"];
            var local = (Dictionary<string, object>)tables["local-assets"];
            int avatars = 0;

            foreach (var kv in (Dictionary<string, object>)assets["chars"])
            {
                if (!(kv.Value is Dictionary<string, object> c)) continue;
                var url = KitShared.Get(c, "avatar") as string;
                if (!PortAssets.Exists(url)) continue;
                var tex = PortAssets.LoadTexture(url);
                Check(tex != null && tex.width == 180 && tex.height == 180, "asset avatar " + url);
                UnityEngine.Object.DestroyImmediate(tex);
                if (++avatars >= 2) break;
            }
            Check(avatars >= 1, "asset avatars");

            var groups = (Dictionary<string, object>)local["groups"];
            var sell = (Dictionary<string, object>)((Dictionary<string, object>)groups["ui/battle"])["icon_sell"];
            var sellUrl = (string)sell["path"];
            var sellTex = PortAssets.LoadTexture(sellUrl);
            Check(sellTex != null && sellTex.width == 68 && sellTex.height == 68, "asset icon_sell " + sellUrl);
            UnityEngine.Object.DestroyImmediate(sellTex);

            var bg = (Dictionary<string, object>)((Dictionary<string, object>)groups["map/autochess"])["TX_autochessi_BG"];
            Check(PortAssets.Exists((string)bg["path"]), "asset map bg " + bg["path"]);

            var bgm = (Dictionary<string, object>)((Dictionary<string, object>)assets["audio"])["bgm"];
            var prep = (Dictionary<string, object>)bgm["prep"];
            Check(PortAssets.Exists((string)prep["loop"]), "asset bgm " + prep["loop"]);

            // HUD 图标链路：chess 记录 → AssetUrls → 资源树；同一张图必须命中缓存（每帧取用）
            var chess = (Dictionary<string, object>)tables["chess"];
            Dictionary<string, object> sample = null;
            foreach (var kv in chess)
                if (kv.Value is Dictionary<string, object> d && d.ContainsKey("charId")) { sample = d; break; }
            Check(sample != null, "asset chess sample");

            var avatarUrl = AssetUrls.ChessAvatarUrl(assets, sample);
            Check(avatarUrl != null && PortAssets.Exists(avatarUrl), "asset hud avatar " + avatarUrl);
            Check(ReferenceEquals(PortAssets.Texture(avatarUrl), PortAssets.Texture(avatarUrl)), "asset cache " + avatarUrl);
            var avatarSprite = PortAssets.SpriteOf(avatarUrl);
            Check(avatarSprite != null && ReferenceEquals(avatarSprite, PortAssets.SpriteOf(avatarUrl)), "asset sprite " + avatarUrl);
            var portraitUrl = AssetUrls.ChessPortraitUrl(assets, sample);
            Check(portraitUrl != null && PortAssets.Texture(portraitUrl) != null, "asset hud portrait " + portraitUrl);
            var enemyUrl = AssetUrls.EnemyIconUrl(assets, "enemy_10001_trslim");
            Check(enemyUrl != null && PortAssets.Texture(enemyUrl) != null, "asset hud enemy " + enemyUrl);

            // 音乐 / 音效：曲目表 → 资源树（mp3 存在即可，解码在运行时）
            var prepBgm = PortAudio.BgmLoop(tables, "prep");
            var bossBgm = PortAudio.BgmLoop(tables, "boss");
            Check(prepBgm != null && PortAssets.Exists(prepBgm), "asset bgm prep " + prepBgm);
            Check(bossBgm != null && PortAssets.Exists(bossBgm), "asset bgm boss " + bossBgm);
            Check(prepBgm != bossBgm, "asset bgm boss distinct");
            var click = PortAudio.SfxUrl(tables, "ui", "click");
            Check(click != null && PortAssets.Exists(click), "asset sfx click " + click);
            var atk = PortAudio.SfxUnit(tables, "char_003_kalts", "attack");
            var hit = PortAudio.SfxBattle(tables, "enemyHit");
            Check(atk != null && PortAssets.Exists(atk), "asset sfx attack " + atk);
            Check(hit != null && PortAssets.Exists(hit), "asset sfx enemyHit " + hit);

            // 特效贴图（local/fx/tex）：webp 已用 tools/convert-fx-textures.py 转出同名 png
            foreach (var prefix in new[] { "smoke_01", "smoke_05", "star_01", "trail_01" })
            {
                var fxUrl = PortAssets.FindAsset("/assets/local/fx/tex", prefix);
                Check(fxUrl != null && PortAssets.SpriteOf(fxUrl) != null, "asset fx tex " + prefix);
            }

            // Spine 3.8 骨架（二进制 .skel）：干员与敌人都要能读出来（动画表非空）
            var opSkel = PortSpine.Load("/assets/spine/op/char_003_kalts/front", "char_003_kalts");
            var enSkel = PortSpine.Load("/assets/spine/enemy/enemy_10001_trslim", "enemy_10001_trslim");
            Check(opSkel != null && enSkel != null, "asset spine load");
            Check(PortSpine.FirstAnimation(opSkel, "Idle", "Default") != null, "asset spine op anim");
            Check(PortSpine.FirstAnimation(enSkel, "Idle", "Default") != null, "asset spine enemy anim");
            // 骨架实例化：批处理下也能建出网格（骨骼姿态与贴图另由 3D 预览核对）
            var rigRoot = new GameObject("spineProbe").transform;
            var rig = PortSpine.Spawn(opSkel, rigRoot);
            var rigMesh = rig != null ? rig.GetComponent<MeshFilter>() : null;
            Check(rigMesh != null && rigMesh.sharedMesh != null && rigMesh.sharedMesh.vertexCount > 0,
                "asset spine rig mesh");
            UnityEngine.Object.DestroyImmediate(rigRoot.gameObject);

            Debug.Log("PORT-ASSETS OK avatars=" + avatars + " icon_sell=68x68 map=ok bgm=ok hud=ok audio=ok fx=ok cached=" + PortAssets.CachedCount);
        }
    }
}
