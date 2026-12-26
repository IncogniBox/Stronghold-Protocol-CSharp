// unity/Port/Assets/Port/Editor/PortScene.cs
//
// 首个可玩场景：构建 Assets/Port/Scenes/Port.unity（只含 PortBattleHost，棋盘/相机/单位/HUD 都在运行时生成），
// 并提供场景校验：重开场景 → 宿主 Start → 跑完整场 → digest 与 Node 一致。
//
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortScene.Build
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortScene.Verify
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
    public static class PortScene
    {
        public const string Path = "Assets/Port/Scenes/Port.unity";
        const string EXPECTED = "reference/parity/battlewaves.expected.json";

        public static void Build()
        {
            try
            {
                Directory.CreateDirectory(System.IO.Path.Combine(Application.dataPath, "Port/Scenes"));
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("PortBattle");
                go.AddComponent<PortBattleHost>();
                if (!EditorSceneManager.SaveScene(scene, Path)) throw new Exception("save scene failed");
                AssetDatabase.Refresh();
                AssetDatabase.SaveAssets();
                Debug.Log("PORT-SCENE-BUILD OK " + Path);
                // 资产刷新后立刻 Exit 会让 Unity 在关闭阶段崩溃：推迟一帧再退出
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-SCENE-BUILD FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        public static void Verify()
        {
            try
            {
                var root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", ".."));
                var expected = (Dictionary<string, object>)Json.Parse(File.ReadAllText(System.IO.Path.Combine(root, EXPECTED)));
                string wantHash = Convert.ToString(KitShared.Get((Dictionary<string, object>)KitShared.Get(expected, "digest"), "hash"));

                var scene = EditorSceneManager.OpenScene(Path);
                var host = UnityEngine.Object.FindObjectOfType<PortBattleHost>();
                if (host == null) throw new Exception("scene has no PortBattleHost");
                host.prepMode = false;   // 校验跑的是整场结算，跳过准备阶段
                host.Start();
                if (host.TileCount <= 0) throw new Exception("scene board has no tiles");
                if (Camera.main == null) throw new Exception("scene has no camera after Start");

                int guard = 0;
                while (!host.Battle.finished && guard++ < 20000) host.Tick(1.0);
                if (!host.Battle.finished) throw new Exception("battle did not finish");
                var digest = Spec.ResultDigest(host.Battle.Result());
                if (Convert.ToString(KitShared.Get(digest, "hash")) != wantHash)
                    throw new Exception("digest mismatch " + KitShared.Get(digest, "hash") + " != " + wantHash);
                Debug.Log("PORT-SCENE OK tiles=" + host.TileCount + " markers=" + host.Markers.Count + " hash=" + wantHash);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-SCENE FAIL " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
