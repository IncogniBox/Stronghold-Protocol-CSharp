// unity/Port/Assets/Port/Editor/PortViewSmoke.cs
//
// 表现层冒烟：建棋盘 → 跑战斗到 t=10s → 建单位标记并断言标记坐标 == 模拟坐标；
// 有图形设备时再离屏渲染一张 PNG（port-view.png）并检查像素方差（不是纯色）。
//
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port \
//     -executeMethod Stronghold.Port.Editor.PortViewSmoke.Run
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stronghold.Port.Editor
{
    public static class PortViewSmoke
    {
        public static void Run()
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var tables = PortData.LoadStreaming();
                var stage = PortData.Stage(tables, PortDemoSpec.WavesStage);

                var boardRoot = new GameObject("Board").transform;
                int tiles = PortBoardView.Build(stage, boardRoot, out var grid);
                if (tiles <= 0) throw new Exception("board has no tiles");
                int paths = PortBoardView.BuildPaths(stage, boardRoot);
                int deploys = PortBoardView.BuildDeployTiles(stage, boardRoot);
                if (paths <= 0) throw new Exception("stage has no groundPaths");
                if (deploys <= 0) throw new Exception("stage has no deployTiles");

                var unitRoot = new GameObject("Units").transform;
                var battle = Spec.CreateBattleFromSpec(PortDemoSpec.BuildWaves(tables), tables);
                battle.Start();
                int guard = 0;
                while (battle.time < 10 && !battle.finished && guard++ < 3000) battle.Step();

                int markers = 0;
                foreach (var u in battle.units)
                {
                    var go = PortBoardView.UnitMarker(unitRoot, u);
                    var want = new Vector3((float)u.x, (float)u.y, -1f);
                    if ((go.transform.position - want).sqrMagnitude > 1e-8)
                        throw new Exception("marker position mismatch for unit " + u.id);
                    markers++;
                }
                if (markers != battle.units.Count) throw new Exception("markers " + markers + " != units " + battle.units.Count);

                int rendered = 0;
                string shot = Path.Combine(root, "port-view.png");
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    var rows = stage.TryGetValue("rows", out var rv) && rv is List<object> rl ? rl : new List<object>();
                    int lineLen = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
                    var cam = PortBoardView.EnsureCamera(lineLen, rows.Count > 0 ? rows.Count : 19);
                    var rt = new RenderTexture(640, 360, 24);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
                    tex.ReadPixels(new UnityEngine.Rect(0, 0, 640, 360), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    File.WriteAllBytes(shot, tex.EncodeToPNG());
                    var colors = new HashSet<int>();
                    var px = tex.GetPixels32();
                    int reds = 0, greens = 0;
                    for (int i = 0; i < px.Length; i++)
                    {
                        var c = px[i];
                        colors.Add(c.r << 16 | c.g << 8 | c.b);
                        if (c.r > 140 && c.g < 115 && c.b < 110) reds++;      // 敌人红
                        if (c.g > 140 && c.r < 130 && c.b < 200) greens++;    // 干员绿（mint 0x4ed8af）
                    }
                    // 背景 1 色 + 地形 4 色 + 单位 2~3 色：至少 6 种说明棋盘与单位都画出来了
                    if (colors.Count < 6) throw new Exception("render looks blank (" + colors.Count + " colors)");
                    if (reds < 20 || greens < 20)
                        throw new Exception("render missing unit markers (reds=" + reds + " greens=" + greens + ")");
                    rendered = 1;
                }

                Debug.Log("PORT-VIEW OK tiles=" + tiles + " markers=" + markers + " rendered=" + rendered
                    + " paths=" + paths + " deploys=" + deploys);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-VIEW FAIL " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
