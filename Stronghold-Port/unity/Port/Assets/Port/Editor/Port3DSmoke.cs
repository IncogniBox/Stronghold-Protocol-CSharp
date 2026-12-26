// unity/Port/Assets/Port/Editor/Port3DSmoke.cs
//
// 3D 棋盘冒烟：用移植后的 Projection（render/projection.js）取官方 30° 俯视相机，
// 校验 Unity 相机的投影与 ProjCamera.project 逐像素一致（屏幕 y 轴翻转），再离屏渲染一张 port-3d.png。
//
//   Unity.exe -batchmode -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.Port3DSmoke.Run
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
    public static class Port3DSmoke
    {
        const int W = 640, H = 360;

        public static void Run()
        {
            try
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var tables = PortData.LoadStreaming();
                var stage = PortData.Stage(tables, PortDemoSpec.WavesStage);

                var boardRoot = new GameObject("Board").transform;
                // 有资源树就用官方棋盘网格（atlas 贴图桶），否则回退到顶点色棋盘。
                int tiles = PortBoard3D.BuildOfficialBoard(stage, tables, boardRoot, out var grid);
                bool official = tiles > 0;
                if (!official) tiles = PortBoard3D.BuildBoard(stage, boardRoot, out grid);
                var groundUrl = PortBoard3D.GroundUrl(tables, "autochess");
                bool ground = PortBoard3D.BuildBackground(tables, stage, boardRoot, "autochess") > 0;
                bool hasAssets = Directory.Exists(PortAssets.Root);
                Check(ground || !hasAssets, "board background texture url=" + groundUrl);
                // 远景地面（scene.js `_buildBackground`）：官方 100×100 平面 × 43.16/100 × bgScale(3)，
                // 中心在场地中心（10, −8, 9）
                var bgGo = boardRoot.Find("Background3D");
                var bgMf = bgGo != null ? bgGo.GetComponent<MeshFilter>() : null;
                var bgMesh = bgMf != null ? bgMf.sharedMesh : null;
                Check(bgMesh != null && Mathf.Abs(PortBoard3D.LastBackgroundScale - 3f) < 1e-4f,
                    "background plane (" + (bgMesh != null ? bgMesh.vertexCount : 0) + " verts, scale "
                    + PortBoard3D.LastBackgroundScale + ")");
                if (bgMesh != null)
                {
                    var bb = bgMesh.bounds;
                    Check(Mathf.Abs(bb.center.x - 10f) < 1e-3f && Mathf.Abs(bb.center.z - 9f) < 1e-3f
                        && Mathf.Abs(bb.center.y + 8f) < 1e-3f, "background centre " + bb.center);
                    Check(Mathf.Abs(bb.size.x - 43.16f * 3f) < 0.01f && Mathf.Abs(bb.size.z - 43.16f * 3f) < 0.01f,
                        "background size " + bb.size);
                    // 远景地面吃线性雾（unlitMaterial 默认 fog: true），雾色取主题 mood（scene.js 的
                    // `FOG_COLOR = MOOD?.fog ?? LIGHTING.fog.color`）：默认主题没有 mood，落到 0x0c1114。
                    // 0.4 已删 board3d/themes.js，默认数据里也只剩默认主题的背景图（skymirror / suilingcave
                    // 的 bg 与 mood 不再有资源），所以这里只验默认主题。
                    var bgMat = bgGo.GetComponent<MeshRenderer>()?.sharedMaterial;
                    var fog = bgMat != null ? bgMat.GetColor("_FogColor") : Color.black;
                    Check(bgMat != null && Mathf.Abs(bgMat.GetFloat("_FogNear") - 17f) < 1e-4f
                        && Mathf.Abs(bgMat.GetFloat("_FogFar") - 36f) < 1e-4f, "background fog range");
                    Check(Mathf.Abs(fog.r - 0x0c / 255f) < 1e-3f && Mathf.Abs(fog.g - 0x11 / 255f) < 1e-3f
                        && Mathf.Abs(fog.b - 0x14 / 255f) < 1e-3f, "theme background fog color");
                }
                // 主题底图：默认主题的 bg 要能在资源树里找到（`VfxBoardThemes` 的 bg = [group, key]）
                Check(groundUrl != null && PortAssets.Exists(groundUrl), "theme bg " + VfxBoardThemes.DEFAULT_BOARD_THEME + " -> " + groundUrl);
                var (paths, deploys) = PortBoard3D.BuildOverlays(stage, boardRoot);
                Check(tiles > 0, "board tiles");
                Check(PortBoard3D.LastWallCount > 0, "board side walls (" + PortBoard3D.LastWallCount + ")");
                Check(paths > 0, "path tiles");
                Check(deploys > 0, "deploy tiles");
                // 棋盘 lit 材质（board3d/materials.js）：着色器在、顶点色 / 法线 / 粗糙度 / 自发光都挂上
                Check(Shader.Find("Port/BoardLit") != null, "Port/BoardLit shader");
                Check(PortBoard3D.LastLitVerts > 0, "board lit verts (" + PortBoard3D.LastLitVerts + ")");
                Check(PortBoard3D.LastLit != null && PortBoard3D.LastLit.Materials.Count >= 2,
                    "board lit materials (" + (PortBoard3D.LastLit != null ? PortBoard3D.LastLit.Materials.Count : 0) + ")");
                var litMat = PortBoard3D.LastLit != null && PortBoard3D.LastLit.Materials.Count > 0
                    ? PortBoard3D.LastLit.Materials[0] : null;
                Check(litMat != null && litMat.mainTexture != null, "board lit albedo");
                Check(litMat != null && litMat.GetFloat("_UseNormal") > 0.5f, "board normal map");
                Check(litMat != null && litMat.GetFloat("_UseRough") > 0.5f, "board roughness map");
                Check(litMat != null && litMat.GetFloat("_UseEmission") > 0.5f, "board emission map");
                // 环境反射（materials.js environmentMap 的 PMREM）：所有 lit 材质都开 LIGHTING.env = 1；
                // autochess 的设备贴片没有 `atlas.commonM`，金属度贴图不挂
                Check(litMat != null && Math.Abs(litMat.GetFloat("_EnvIntensity") - 1f) < 1e-4f, "board env intensity");
                // PMREM 探针：mip 链、天顶亮 / 天底暗、灯板、以及材质真的挂上了它
                var envTex = PortEnvProbe.Texture;
                Check(envTex != null && envTex.width == PortEnvProbe.Width && envTex.height == PortEnvProbe.Height,
                    "env probe size");
                Check(envTex.mipmapCount == PortEnvProbe.LevelCount, "env probe mips (" + envTex.mipmapCount + ")");
                float envUp = envTex.GetPixel(0, envTex.height - 1).r;      // 行 0 在底部 ⇒ 顶行 = 天顶
                float envDown = envTex.GetPixel(0, 0).r;
                Check(envUp > 0.5f && envDown < 0.1f, "env probe sky/void (" + envUp + " / " + envDown + ")");
                // 灯板：equirect (x = 8 + i·42 … +26, y = 14 / 22 … +7) 是 rgba(255,255,255,.85)
                Check(PortEnvProbe.Sample(0.08f, 14.5f / 128f).x > PortEnvProbe.Sample(0.20f, 14.5f / 128f).x + 0.2f,
                    "env probe light panels");
                // 粗糙度预过滤：mip0 天顶最亮，越糊越接近平均值（1×1 的最后一级必须更暗且不是全黑）
                float lastMip = envTex.GetPixel(0, 0, PortEnvProbe.LevelCount - 1).r;
                Check(lastMip > 0.1f && lastMip < envUp - 0.05f, "env probe prefilt mip (" + lastMip + ")");
                float roughMid = envTex.GetPixel(0, 7, 4).r;                // mip4（16×8）顶行 = 天顶方向
                Check(roughMid < envUp, "env probe roughness blur (" + roughMid + ")");
                Check(litMat != null && litMat.GetFloat("_EnvUse") > 0.5f, "board env probe bound");
                Check(litMat != null && litMat.GetTexture("_EnvTex") == envTex, "board env probe texture");
                // 漫射项的 irradiance 探针：32×16、天顶明显亮过天底（余弦加权）、材质也挂上
                var irrTex = PortEnvProbe.Irradiance;
                Check(irrTex != null && irrTex.width == PortEnvProbe.IrrWidth && irrTex.height == PortEnvProbe.IrrHeight,
                    "env irradiance size");
                Check(irrTex.GetPixel(0, PortEnvProbe.IrrHeight - 1).r > irrTex.GetPixel(0, 0).r + 0.2f,
                    "env irradiance directional");
                Check(litMat != null && litMat.GetTexture("_EnvIrr") == irrTex, "board env irradiance texture");
                Check(PortBoard3D.LastMetalDecals == 0, "autochess decals have no metalness map");
                // mood 光照：主光强度（天镜阁 6.4 被 THEME_KEY_CAP 夹到 3.0）、半球光按主题换色
                Check(Math.Abs(PortBoard3D.KeyIntensity(null) - 2.6f) < 1e-4f, "autochess key intensity");
                Check(Math.Abs(PortBoard3D.KeyIntensity("skymirror") - 3.0f) < 1e-4f, "skymirror key cap");
                PortBoard3D.MoodHemi("skymirror", out var skyHemi, out var groundHemi);
                PortBoard3D.MoodHemi("suilingcave", out var caveSky, out var caveGround);
                Check(skyHemi != caveSky && groundHemi != caveGround, "theme hemi distinct");
                // 聚光压暗（JS uFocus / uFocusDim）：矩形与系数要真的写进所有 lit 材质
                Check(PortBoard3D.SetFocus(boardRoot, 9, 12, 0, 10, 0.72f), "set focus");
                Check(litMat != null && Math.Abs(litMat.GetFloat("_FocusDim") - 0.72f) < 1e-4f, "focus dim applied");
                int boardRows = stage != null && stage.TryGetValue("rows", out var rowsv) && rowsv is List<object> rl
                    ? rl.Count : 19;
                int boardCols = boardRows > 0 && ((List<object>)stage["rows"])[0] is string rs ? rs.Length : 21;
                Check(PortBoard3D.SetFocus(boardRoot, 0, boardRows - 1, 0, boardCols - 1, 1f), "focus default");

                var camGo = new GameObject("Port3DCamera");
                var cam = camGo.AddComponent<Camera>();
                var p = PortCameraRig.ViewCamera("normal", W, H);
                var rt = new RenderTexture(W, H, 24);
                cam.targetTexture = rt;
                PortCameraRig.Apply(cam, p, W, H);

                foreach (var rc in new[] { (0, 0), (9, 10), (12, 2), (18, 20), (5, 5) })
                {
                    var exp = p.Project(rc.Item2, rc.Item1, 0);
                    var got = cam.WorldToScreenPoint(PortCameraRig.WorldOf(rc.Item2, rc.Item1, 0));
                    Check(Math.Abs(got.x - exp.x) < 0.1 && Math.Abs(got.y - (H - exp.y)) < 0.1,
                        "projection mismatch at " + rc.Item1 + "," + rc.Item2
                        + " got=" + got.x + "," + got.y + " want=" + exp.x + "," + (H - exp.y));
                }
                // 临时：把骨架摆到棋盘中央，渲染进 port-3d.png 供放大核对
                var spineRoot = new GameObject("Spine").transform;
                var opData = PortSpine.Load("/assets/spine/op/char_003_kalts/front", "char_003_kalts");
                var enData = PortSpine.Load("/assets/spine/enemy/enemy_10001_trslim", "enemy_10001_trslim");
                var opGo = PortSpine.Spawn(opData, spineRoot);
                var enGo = PortSpine.Spawn(enData, spineRoot);
                Check(opGo != null && enGo != null, "spine rigs");
                opGo.transform.position = PortCameraRig.WorldOf(9, 9, 0.1);
                enGo.transform.position = PortCameraRig.WorldOf(11, 9, 0.1);
                opGo.transform.rotation = cam.transform.rotation;
                enGo.transform.rotation = cam.transform.rotation;
                opGo.transform.localScale = Vector3.one * PortSpine.FitScale(opData, 1.2f);
                enGo.transform.localScale = Vector3.one * PortSpine.FitScale(enData, 0.9f);

                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                tex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(root, "port-3d.png"), tex.EncodeToPNG());
                var colors = new HashSet<int>();
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++) colors.Add(px[i].r << 16 | px[i].g << 8 | px[i].b);
                Check(colors.Count >= 6, "render looks blank (" + colors.Count + " colors)");

                // 主光阴影（scene.js `LIGHTING.shadow` / `_fitShadow`）：lit 网格要开投影、光的方向与 `key.dir` 相反；
                // 关掉阴影再渲染一张，原阴影覆盖的像素应明显变亮（证明 `_ShadowMapTexture` 真的进了着色）
                var shadowLight = PortBoard3D.LastShadowLight;
                Check(shadowLight != null && shadowLight.shadows != LightShadows.None, "key light shadows");
                Check(PortBoard3D.LastShadowCasters > 0, "shadow casters (" + PortBoard3D.LastShadowCasters + ")");
                var keyL = new Vector3(-5.2f, 10f, -3.4f).normalized;
                Check(Vector3.Dot(shadowLight.transform.forward, -keyL) > 0.999f, "key light direction");
                // 画质切换（scene.js `setQuality`）：同值再设一次返回 false
                Check(PortBoard3D.SetShadows(boardRoot, false), "setQuality low turns shadows off");
                Check(shadowLight.shadows == LightShadows.None, "key light shadows off");
                Check(!PortBoard3D.SetShadows(boardRoot, false), "setQuality low is idempotent");
                cam.Render();
                RenderTexture.active = rt;
                var noShadowTex = new Texture2D(W, H, TextureFormat.RGB24, false);
                noShadowTex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                noShadowTex.Apply();
                RenderTexture.active = null;
                var pxNo = noShadowTex.GetPixels32();
                Check(PortBoard3D.SetShadows(boardRoot, true), "setQuality high turns shadows back on");
                Check(shadowLight.shadows == LightShadows.Soft && !PortBoard3D.SetShadows(boardRoot, true),
                    "key light shadows restored");
                int shadowDarker = 0, shadowBrighter = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    int a = px[i].r + px[i].g + px[i].b, b = pxNo[i].r + pxNo[i].g + pxNo[i].b;
                    if (a + 8 < b) shadowDarker++;
                    else if (b + 8 < a) shadowBrighter++;
                }
                UnityEngine.Object.DestroyImmediate(noShadowTex);
                Check(shadowDarker > 60, "shadow map did not darken the board (" + shadowDarker + ")");
                Check(shadowBrighter * 4 < shadowDarker, "turning shadows off brightened too much ("
                    + shadowBrighter + " vs " + shadowDarker + ")");

                // 主题：整块棋盘换成天镜阁（图集 + 底图）再渲染一张，核对切换主题真的换了画面
                int metalDecals = 0;
                for (int i = boardRoot.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(boardRoot.GetChild(i).gameObject);
                bool skyTiles = PortBoard3D.BuildOfficialBoard(stage, tables, boardRoot, out _, "skymirror") > 0;
                int skyEmissive = PortBoard3D.LastEmissiveVerts;
                int skyLit = PortBoard3D.LastLitVerts;
                int skyBackdrop = PortBoard3D.BuildThemeBackdrop(tables, "skymirror", stage, boardRoot);
                int skyFade = PortBoard3D.BuildThemeFade(tables, "skymirror", stage, boardRoot);
                int skySnow = PortBoard3D.BuildThemeSnow(tables, "skymirror", stage, boardRoot);
                int skyBgScene = PortBoard3D.BuildBgScene(tables, "skymirror", stage, boardRoot);
                int skyBgSceneVerts = PortBoard3D.LastBgSceneVerts;
                // 0.4 删了 board3d/themes.js，默认数据里也没有天镜阁 / 岁陵洞的底图与 mood：主题切换这套断言
                // 只在加载到旧主题资源（0.3.1 数据）时跑。0.4 的棋盘只有固定美术。
                bool themeArt = PortBoard3D.GroundUrl(tables, "skymirror") != null;
                if (hasAssets && themeArt)
                {
                    Check(skyTiles, "theme board atlas (skymirror)");
                    // 天镜阁有自己的背景球（themes.js `bgMesh`）→ JS 不画远景地面，只画球
                    Check(skyBackdrop > 0, "theme sky sphere (" + skyBackdrop + " verts)");
                    Check(skyFade > 0, "theme island fade (" + skyFade + " verts)");
                    Check(skySnow > 0, "theme snow layer (" + skySnow + " flakes)");
                    // 天镜阁的远景场景（themes.js `bgScene`：skymirror_scene 的两件网格，摆在棋盘下方 2 格）
                    Check(skyBgScene > 0, "theme bg scene meshes (" + skyBgScene + " verts)");
                    Check(skyBgSceneVerts == skyBgScene, "theme bg scene verts counter ("
                        + skyBgSceneVerts + " vs " + skyBgScene + ")");
                    // 远景网格不吃雾（JS `_buildBackground` 的 mkMat：`m.fog = false`）
                    MeshRenderer bgSceneMr = null;
                    foreach (Transform ch in boardRoot)
                        if (ch.name.StartsWith("BgScene3D_")) { bgSceneMr = ch.GetComponent<MeshRenderer>(); break; }
                    Check(bgSceneMr != null && bgSceneMr.sharedMaterial != null
                        && bgSceneMr.sharedMaterial.GetFloat("_FogFar") > 1e8f, "theme bg scene has no fog");
                    // 雪花是局部坐标（±16 / ±12 / 高度 −14…−1），整层挂在场地中心（JS `boardCenter`）
                    var snowGo = boardRoot.Find("ThemeSnow3D");
                    var snowMf = snowGo != null ? snowGo.GetComponent<MeshFilter>() : null;
                    Check(snowMf != null && snowMf.sharedMesh != null, "theme snow mesh");
                    if (snowMf != null && snowMf.sharedMesh != null)
                    {
                        var sp = snowGo.localPosition;
                        Check(Mathf.Abs(sp.x - (boardCols - 1) * 0.5f) < 1e-3f
                            && Mathf.Abs(sp.z - (boardRows - 1) * 0.5f) < 1e-3f,
                            "theme snow centered on the board (" + sp.x + ", " + sp.z + ")");
                        var sb = snowMf.sharedMesh.bounds;
                        Check(sb.min.x >= -16.001f && sb.max.x <= 16.001f
                            && sb.min.z >= -12.001f && sb.max.z <= 12.001f
                            && sb.min.y >= -14.001f && sb.max.y <= -0.999f,
                            "theme snow local band " + sb.min + ".." + sb.max);
                        // 雪花贴图是 JS `softTexture` 的线性径向渐变（中心 1、半径一半 0.5、边缘 0）
                        var snowTex = snowMf.GetComponent<MeshRenderer>()?.sharedMaterial?.mainTexture as Texture2D;
                        Check(snowTex != null
                            && snowTex.GetPixel(16, 16).a > 0.9f
                            && Mathf.Abs(snowTex.GetPixel(24, 16).a - 0.5f) < 0.06f
                            && snowTex.GetPixel(31, 16).a < 0.05f,
                            "theme snow soft dot falloff");
                    }
                    Check(skyEmissive > 0, "theme emissive layer (" + skyEmissive + " verts)");
                    Check(skyLit >= skyEmissive, "theme lit board (" + skyLit + " verts)");
                    // 设备贴片的金属度（materials.js decalMaterial：`atlas.commonM` 做 metalnessMap，标量 1）
                    Check(PortBoard3D.LastMetalDecals > 0, "theme decal metalness map "
                        + PortBoard3D.LastMetalDecals);
                    metalDecals = PortBoard3D.LastMetalDecals;
                    Material metalDecal = null;
                    if (PortBoard3D.LastLit != null)
                        foreach (var m in PortBoard3D.LastLit.Materials)
                            if (m != null && m.GetFloat("_AlphaTest") > 0.4f) { metalDecal = m; break; }
                    Check(metalDecal != null && metalDecal.GetFloat("_UseMetal") > 0.5f
                        && metalDecal.GetTexture("_MetalTex") != null, "decal metalness texture");
                    Check(Math.Abs(metalDecal.GetFloat("_AlphaTest") - 0.408f) < 1e-4f, "decal alpha test");
                    Check(Math.Abs(metalDecal.GetFloat("_EnvIntensity") - 1f) < 1e-4f, "decal env intensity");
                    // 主题 mood：清屏色/雾都按主题走
                    var skyClear = PortBoard3D.MoodClear("skymirror", Color.black);
                    Check(skyClear != Color.black, "theme mood clear (skymirror)");
                    Check(PortBoard3D.MoodFog("skymirror", out var skyFog), "theme mood fog (skymirror)");
                    Check(PortBoard3D.MoodFog("suilingcave", out var caveFog), "theme mood fog (suilingcave)");
                    Check(skyFog != caveFog, "theme fog distinct");
                    cam.backgroundColor = skyClear;
                    cam.Render();
                    RenderTexture.active = rt;
                    var themeTex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    themeTex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                    themeTex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(root, "port-theme.png"), themeTex.EncodeToPNG());
                    var pxTheme = themeTex.GetPixels32();
                    int themeDiff = 0;
                    for (int i = 0; i < px.Length; i++)
                        if (Math.Abs(px[i].r - pxTheme[i].r) + Math.Abs(px[i].g - pxTheme[i].g)
                            + Math.Abs(px[i].b - pxTheme[i].b) > 12) themeDiff++;
                    Check(themeDiff > 2000, "theme ground did not change the render (diff=" + themeDiff + ")");
                    UnityEngine.Object.DestroyImmediate(themeTex);
                }

                // 装置 / 门 / 地形：用一张有装置与水域的关卡验证移植后的分类结果确实落到 Unity 网格里
                var m05 = PortData.Stage(tables, "act1autochess_m05");
                var extras = PortBoard3D.BuildExtras(m05, tables, new GameObject("Extras").transform);
                Check(extras.devices > 0, "stage devices (" + extras.devices + ")");
                Check(extras.gates > 0, "stage gates (" + extras.gates + ")");
                Check(extras.terrain > 0, "stage terrain (" + extras.terrain + ")");
                // 地形的四套动画材质（materials.js 的 water / mire / infection / smog）：
                // 每种地形各找一张关卡，`PortTerrainFlow` 还要能把战斗秒写进 `_TimeY`
                Check(Shader.Find("Port/BoardTerrain") != null, "Port/BoardTerrain shader");
                foreach (var pair in new[]
                {
                    ("act1autochess_m05", 1),      // 水面
                    ("act2autochess_m02", 2),      // 沼泽
                    ("act1autochess_m04", 3),      // 活性源石
                    ("act2autochess_m03", 4),      // 毒雾
                })
                {
                    var terrainRoot = new GameObject("Terrain_" + pair.Item1).transform;
                    int n = PortBoard3D.BuildTerrain(PortData.Stage(tables, pair.Item1), tables, terrainRoot);
                    var f = PortBoard3D.LastTerrain;
                    bool hit = false;
                    if (f != null)
                        foreach (var m in f.Materials)
                            if (m != null && Mathf.RoundToInt(m.GetFloat("_Kind")) == pair.Item2) hit = true;
                    Check(n > 0 && hit, "terrain " + pair.Item1 + " kind " + pair.Item2 + " (" + n + " tiles)");
                    f.SetTime(1.5f);
                    Check(Math.Abs(f.Materials[0].GetFloat("_TimeY") - 1.5f) < 1e-4f, "terrain clock");
                    UnityEngine.Object.DestroyImmediate(terrainRoot.gameObject);
                }
                // 官方场景在场时不叠活性源石（scene.js：`if (T.infection.length && !this.official)`）
                {
                    var offRoot = new GameObject("TerrainOfficial").transform;
                    int offN = PortBoard3D.BuildTerrain(PortData.Stage(tables, "act1autochess_m04"), tables, offRoot, true);
                    Check(offN == 0, "official scene still draws the infection overlay (" + offN + " tiles)");
                    UnityEngine.Object.DestroyImmediate(offRoot.gameObject);
                }
                // 官方场景的水面记录也套到棋盘自己的水面上（JS `applyWaterMaterial(this.mat.water, sceneWaterInfo(doc))`）
                {
                    var waterOfficial = new GameObject("TerrainOfficialWater").transform;
                    int wn = PortBoard3D.BuildTerrain(PortData.Stage(tables, "act1autochess_m05"), tables, waterOfficial, true);
                    Material wm = null;
                    if (PortBoard3D.LastTerrain != null)
                        foreach (var m in PortBoard3D.LastTerrain.Materials)
                            if (m != null && Mathf.RoundToInt(m.GetFloat("_Kind")) == 1) wm = m;
                    Check(wn > 0 && wm != null, "official water overlay (" + wn + " tiles)");
                    Check(wm != null && wm.GetVector("_Wet").x < 0.1f && wm.GetFloat("_UseCameraView") == 1f,
                        "official water overlay uses the scene record");
                    UnityEngine.Object.DestroyImmediate(waterOfficial.gameObject);
                }

                // 地块动画精灵（tiles.js `_buildAnim`：海水 / 烟雾 / 沼泽 / 感染 / 传送 / 门 / 终点）
                {
                    var anim = PortBoard3D.LastAnim;
                    Check(extras.anim > 0 && anim != null && anim.Count == extras.anim,
                        "animated tiles (" + extras.anim + ")");
                    int addSprites = 0;
                    foreach (Transform ch in anim.transform)
                    {
                        var sr = ch.GetComponent<SpriteRenderer>();
                        if (sr != null && sr.sharedMaterial != null
                            && sr.sharedMaterial.shader.name == "Port/Additive") addSprites++;
                    }
                    Check(addSprites > 0, "animated tiles additive (" + addSprites + ")");
                    var anProj = PortCameraRig.ViewCamera("normal", W, H);
                    anim.SetTime(0f, anProj, Quaternion.identity);
                    float anA = anim.FirstAlpha;
                    var anGo = anim.transform.GetChild(0);
                    var anPos = anGo.position;
                    var anScale = anGo.localScale;
                    Check(anScale.x > 0f && anScale.y > 0f, "animated tile has size (" + anScale + ")");
                    anim.SetTime(1.7f, anProj, Quaternion.identity);
                    Check(Math.Abs(anim.FirstAlpha - anA) > 1e-4f || (anGo.position - anPos).sqrMagnitude > 1e-8f,
                        "animated tiles update");
                }

                // 门（官方 prefab 网格 + `gateMaterial` 的 2 秒脉冲）与场边青色光带（`glowMaterial` + 虚线贴图）
                Check(Shader.Find("Port/BoardGate") != null && Shader.Find("Port/BoardGlow") != null,
                    "Port/BoardGate + Port/BoardGlow shaders");
                Check(PortBoard3D.LastGateVerts > 0, "official gate meshes (" + PortBoard3D.LastGateVerts + " verts)");
                Check(PortBoard3D.LastEdgeStrips > 0, "field edges (" + PortBoard3D.LastEdgeStrips + " strips)");
                var pulse = PortBoard3D.LastGatePulse;
                Check(pulse != null && pulse.Materials.Count == 3,
                    "gate pulse materials (" + (pulse != null ? pulse.Materials.Count : 0) + ")");
                Check(Math.Abs(PortBoard3D.GatePulse(0f, 0.134f, 0.229f) - 0.134f) < 1e-4f, "gate pulse start");
                Check(Math.Abs(PortBoard3D.GatePulse(1f, 0.134f, 0.229f) - 0.229f) < 1e-4f, "gate pulse mid");
                Check(Math.Abs(PortBoard3D.GatePulse(2f, 0.134f, 0.229f) - 0.134f) < 1e-4f, "gate pulse loop");
                pulse.SetTime(1f);
                Check(Math.Abs(pulse.Materials[0].GetFloat("_Alpha") - 0.229f) < 1e-4f, "gate pulse applied");
                // 漏怪闪光（`flashObjective`）：1.2 秒的脉冲只打终点盒（gateEndAdd / gateEndAb）
                pulse.Flash(9f, 10f);
                pulse.Tick(0.6f);
                Check(Math.Abs(pulse.Materials[1].GetVector("_Flash").x - 0.5f) < 1e-3f, "gate flash decay");
                Check(pulse.Materials[0].GetVector("_Flash").x == 0f, "gate flash start box untouched");
                pulse.Tick(0.7f);
                Check(pulse.Materials[1].GetVector("_Flash").x == 0f, "gate flash cleared");
                // 门 / 终点的线框盒（tiles.js `_drawBoxes` + `drawWireBox`）：每格透明面 + 棱线 + 四角刻度 + 警告三角
                var boxes = PortBoard3D.LastBoxes;
                Check(boxes != null && boxes.Count > 0 && boxes.Count == extras.boxes,
                    "gate wire boxes (" + (boxes != null ? boxes.Count : 0) + ")");
                boxes.SetTime(0f, pulse);
                Check(boxes.LineQuads > 30, "gate wire box lines (" + boxes.LineQuads + ")");
                int boxR = boxes.FirstR, boxC = boxes.FirstC;
                pulse.Flash(boxR, boxC);
                pulse.Tick(0.6f);
                Check(Math.Abs(pulse.FlashAt(boxR, boxC) - 0.5f) < 1e-3f,
                    "wire box flash (" + pulse.FlashAt(boxR, boxC) + ")");
                Check(pulse.FlashAt(boxR, boxC + 1) == 0f, "wire box flash is per tile");

                // 装置：箱子 / 土堆是棋盘 lit 材质的盒；吹风是官方网格；射击台是 `Port/BoardTrap`
                // （m06 的 28 个土堆 + 4 个射击台处于激活状态；m05 的炮台是 hidden，只有 waterPlatform 板）
                var devRoot = new GameObject("DevProps").transform;
                PortBoard3D.BuildDevices(VfxBoardLayout.BuildBoard(PortData.Stage(tables, "act1autochess_m06")),
                    tables, devRoot, null, null, "act1autochess_m06");
                Check(PortBoard3D.LastDeviceVerts > 0, "official device props (" + PortBoard3D.LastDeviceVerts + " verts)");
                Check(PortBoard3D.LastPlatformDevices > 0,
                    "shooting platforms (" + PortBoard3D.LastPlatformDevices + ")");
                Check(Shader.Find("Port/BoardTrap") != null && PortBoard3D.LastTrapMaterial != null, "trap material");
                Check(Math.Abs(PortBoard3D.LastTrapMaterial.GetFloat("_Ambient") - 0.895f) < 1e-3f, "trap _Ambient");
                Check(Math.Abs(PortBoard3D.LastTrapMaterial.GetFloat("_Diffuse") - 0.197f) < 1e-3f, "trap _Diffuse");
                // scene.js `_buildDevices`：官方场景（m06 有）在场时装置材质的主光方向取场景的 `light.dir`
                var trapDir = PortBoard3D.LastTrapMaterial.GetVector("_LightDir");
                Check(Mathf.Abs(trapDir.x - 0.36121f) < 1e-3f && Mathf.Abs(trapDir.y - 0.81889f) < 1e-3f
                    && Mathf.Abs(trapDir.z - 0.44604f) < 1e-3f, "trap light dir from scene " + trapDir);
                UnityEngine.Object.DestroyImmediate(devRoot.gameObject);
                var blowerRoot = new GameObject("DevBlow").transform;
                PortBoard3D.BuildDevices(VfxBoardLayout.BuildBoard(PortData.Stage(tables, "act2autochess_m01")),
                    tables, blowerRoot);
                Check(PortBoard3D.LastBlowerDevices > 0, "wind devices (" + PortBoard3D.LastBlowerDevices + ")");
                // 气流 streaks（tiles.js `_drawFlow`）：每格 3 条贴地短线，随时间沿出风方向流动、加色
                var flow = PortBoard3D.LastFlow;
                Check(flow != null && flow.Streaks > 0 && flow.Streaks % 3 == 0,
                    "airflow streaks (" + (flow != null ? flow.Streaks : 0) + ")");
                var flowMesh = flow.GetComponent<MeshFilter>().sharedMesh;
                var flowMat = flow.GetComponent<MeshRenderer>().sharedMaterial;
                Check(flowMesh != null && flowMesh.vertexCount == flow.Streaks * 4
                    && flowMesh.colors32.Length == flow.Streaks * 4,
                    "airflow mesh (" + (flowMesh != null ? flowMesh.vertexCount : 0) + " verts)");
                Check(flowMat != null && flowMat.shader.name == "Port/Additive", "airflow additive material");
                var flowA = flow.FirstVertex;
                flow.SetTime(0.5f);
                var flowB = flow.FirstVertex;
                Check((flowB - flowA).sqrMagnitude > 1e-8f, "airflow streaks animate");
                UnityEngine.Object.DestroyImmediate(blowerRoot.gameObject);

                // 编辑器手摆摆件（stage.decor）：block / lantern / mark / fence 分别落在 board / wood / glow / mark 四个桶
                var decoStage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rows"] = new List<object> { new string('r', 21), new string('r', 21) },
                    ["decor"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "block", ["r"] = 0.0, ["c"] = 2.0 },
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "lantern", ["r"] = 0.0, ["c"] = 4.0 },
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "mark", ["r"] = 0.0, ["c"] = 6.0 },
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "fence", ["r"] = 0.0, ["c"] = 8.0 },
                    },
                };
                var decoRoot = new GameObject("DecorShow").transform;
                int decoVerts = PortBoard3D.BuildDecor(decoStage, tables, decoRoot);
                Check(decoVerts > 0 && PortBoard3D.LastDecorVerts == decoVerts,
                    "decor buckets (" + decoVerts + " verts)");
                Check(decoRoot.Find("DecorBoard3D") != null && decoRoot.Find("DecorWood3D") != null
                    && decoRoot.Find("DecorGlow3D") != null && decoRoot.Find("DecorMark3D") != null,
                    "decor four buckets");
                UnityEngine.Object.DestroyImmediate(decoRoot.gameObject);

                // 主题自带摆件（decor.js `kind:'prop'` + themes.js `props`）：天镜阁的 `props/skymirror` 组按 id
                // 取真模型（props.json 的 `props` 列表 → manifest 的 `prop_N`），脚底贴地块顶面。
                // 0.4 数据已无主题 props（themes.js 删除），只在旧主题资源在场时验。
                if (hasAssets && themeArt)
                {
                    var plainStage = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["rows"] = new List<object> { new string('r', 21), new string('r', 21) },
                        ["decor"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "block", ["r"] = 0.0, ["c"] = 2.0 },
                        },
                    };
                    var propStage = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["rows"] = new List<object> { new string('r', 21), new string('r', 21) },
                        ["decor"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "block", ["r"] = 0.0, ["c"] = 2.0 },
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "prop", ["v"] = "prop_4", ["r"] = 1.0, ["c"] = 3.0 },
                        },
                    };
                    var plainRoot = new GameObject("DecorPlain").transform;
                    int plainVerts = PortBoard3D.BuildDecor(plainStage, tables, plainRoot, "skymirror");
                    UnityEngine.Object.DestroyImmediate(plainRoot.gameObject);
                    var propRoot = new GameObject("DecorProp").transform;
                    int propVerts = PortBoard3D.BuildDecor(propStage, tables, propRoot, "skymirror");
                    UnityEngine.Object.DestroyImmediate(propRoot.gameObject);
                    Check(propVerts > plainVerts, "theme prop mesh (" + propVerts + " vs " + plainVerts + " verts)");
                    Check(PortBoard3D.LastDecorVerts == propVerts, "theme prop verts counter");
                }

                // 伤害数字字体（render/fx/fonts.js 的规格 → Bender 字体网格）：fill 渐变 / 八向描边 / 阴影三张 mesh
                {
                    Check(PortDmgText.Font != null, "damage font loaded (bender-regular)");
                    var dmgRoot = new GameObject("DmgFont").transform;
                    var dmgText = new PortDmgText(dmgRoot, "dmg0");
                    dmgText.Apply("123", "phys", 22.8, 100.0, Vector3.zero, Quaternion.identity, 80);
                    Check(dmgText.Glyphs == 3 && dmgText.StrokeCopies == 24,
                        "damage font glyphs (" + dmgText.Glyphs + "/" + dmgText.StrokeCopies + ")");
                    var fillMf = dmgRoot.Find("dmg0/fill") != null
                        ? dmgRoot.Find("dmg0/fill").GetComponent<MeshFilter>() : null;
                    var strokeMf = dmgRoot.Find("dmg0/stroke") != null
                        ? dmgRoot.Find("dmg0/stroke").GetComponent<MeshFilter>() : null;
                    var shadowMf = dmgRoot.Find("dmg0/shadow") != null
                        ? dmgRoot.Find("dmg0/shadow").GetComponent<MeshFilter>() : null;
                    Check(fillMf != null && fillMf.sharedMesh != null && fillMf.sharedMesh.vertexCount == 12,
                        "damage font fill mesh");
                    Check(strokeMf != null && strokeMf.sharedMesh != null && strokeMf.sharedMesh.vertexCount == 96,
                        "damage font stroke mesh (8 x glyphs)");
                    Check(shadowMf != null && shadowMf.sharedMesh != null && shadowMf.sharedMesh.vertexCount == 12,
                        "damage font shadow mesh");
                    // 渐变：同一字形的上沿比下沿更亮（fill[0] #fffbe8 → fill[1] #ffb35c）
                    Check(fillMf != null && fillMf.sharedMesh != null
                        && fillMf.sharedMesh.colors[2].r >= fillMf.sharedMesh.colors[0].r
                        && fillMf.sharedMesh.colors[2].g >= fillMf.sharedMesh.colors[0].g,
                        "damage font vertical gradient");
                    dmgText.Destroy();
                    UnityEngine.Object.DestroyImmediate(dmgRoot.gameObject);
                }

                // 地形留档：m05 的水面（焦散 / 菲涅尔）盖在下沉盆地上 → port-terrain.png
                for (int i = boardRoot.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(boardRoot.GetChild(i).gameObject);
                var waterRoot = new GameObject("TerrainShow").transform;
                PortBoard3D.BuildOfficialBoard(m05, tables, waterRoot, out _, "autochess");
                PortBoard3D.BuildExtras(m05, tables, waterRoot);
                cam.backgroundColor = PortBoard3D.MoodClear("autochess", new Color(0.06f, 0.07f, 0.09f));
                cam.Render();
                RenderTexture.active = rt;
                var waterTex = new Texture2D(W, H, TextureFormat.RGB24, false);
                waterTex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                waterTex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(root, "port-terrain.png"), waterTex.EncodeToPNG());
                var waterPx = waterTex.GetPixels32();
                var waterColors = new HashSet<int>();
                for (int i = 0; i < waterPx.Length; i++)
                    waterColors.Add(waterPx[i].r << 16 | waterPx[i].g << 8 | waterPx[i].b);
                Check(waterColors.Count >= 6, "terrain render looks blank (" + waterColors.Count + " colors)");
                UnityEngine.Object.DestroyImmediate(waterTex);
                UnityEngine.Object.DestroyImmediate(waterRoot.gameObject);

                // 0.4 的 buildBoard 不再有木板桶（`atlas.wood` / `woodTint` 随 board3d/layout.js 一起退场）：
                // 主题棋盘仍要能建成，且不再出现 Wood3D
                var woodRoot = new GameObject("ThemeWood").transform;
                int woodTiles = PortBoard3D.BuildOfficialBoard(m05, tables, woodRoot, out _, "skymirror");
                Check(woodTiles > 0 && woodRoot.Find("Wood3D") == null, "theme board (no wood bucket in 0.4)");
                UnityEngine.Object.DestroyImmediate(woodRoot.gameObject);

                // pen 预览：escaped_multi 的 pen 区全是禁行格（JS 同样为空），改用 m05 验证排布
                var enemies = (Dictionary<string, object>)tables["enemies"];
                int pen = PortBoard3D.BuildPenPreview(m05, PortDemoSpec.BuildWaves(tables)["spawns"],
                    k => enemies.TryGetValue(k, out var v) ? v as Dictionary<string, object> : null,
                    new GameObject("PenPreview").transform);
                Check(pen > 0, "pen preview figures (" + pen + ")");

                // 官方场景包（load.js `loadScenePack` + scene.js `_buildScene`）：m01 有 scene.json / scene.bin / lm0..1。
                // 组过滤按 AREAS.normal：HIDDEN@1（左半场）留，HIDDEN@2 / HIDDEN@3（右半场 / boss 场）丢。
                var sceneRoot = new GameObject("ScenePack").transform;
                int sceneMeshes = PortBoard3D.BuildScenePack(PortData.Stage(tables, "act1autochess_m01"),
                    "act1autochess_m01", sceneRoot, tables);
                Check(sceneMeshes == 8, "official scene meshes (" + sceneMeshes + ")");
                // 宿主按 `PortScenePack.Exists` 决定换不换场景：m01 有、演示关卡（escaped_multi）没有
                Check(PortScenePack.Exists("act1autochess_m01") && !PortScenePack.Exists(PortDemoSpec.WavesStage),
                    "official scene availability");
                Check(PortBoard3D.LastSceneGrid != null, "official scene grid");
                Check(PortBoard3D.LastSceneChunks == 10 && PortBoard3D.LastSceneSkipped == 7,
                    "official scene groups (" + PortBoard3D.LastSceneChunks + " kept / "
                    + PortBoard3D.LastSceneSkipped + " skipped)");
                Check(PortBoard3D.LastSceneVerts == 25080, "official scene verts (" + PortBoard3D.LastSceneVerts + ")");
                int sceneVerts = PortBoard3D.LastSceneVerts;
                Check(PortBoard3D.LastSceneTris == 16843, "official scene tris (" + PortBoard3D.LastSceneTris + ")");
                Check(PortBoard3D.LastSceneCutout == 2 && PortBoard3D.LastSceneBlend == 1,
                    "official scene blend classes (" + PortBoard3D.LastSceneCutout + " cutout / "
                    + PortBoard3D.LastSceneBlend + " blend)");
                Check(PortBoard3D.LastSceneWater == 1, "official scene water chunks (" + PortBoard3D.LastSceneWater + ")");
                // 最大的桶（主地形 + 左半场 HIDDEN@1）：lightmap 页、主光颜色 / 方向、旧版 lightmap 读回都要挂上
                Material sceneMat = null;
                int sceneBest = -1;
                foreach (Transform ch in sceneRoot)
                {
                    var mf = ch.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount <= sceneBest) continue;
                    sceneBest = mf.sharedMesh.vertexCount;
                    sceneMat = ch.GetComponent<MeshRenderer>()?.sharedMaterial;
                }
                Check(sceneBest == 21758, "official scene biggest bucket (" + sceneBest + " verts)");
                Check(sceneMat != null && sceneMat.IsKeywordEnabled("SCENE_LM")
                    && sceneMat.GetTexture("_Lightmap") != null, "official scene lightmap");
                Check(sceneMat != null && sceneMat.IsKeywordEnabled("SCENE_LM_V1"),
                    "official scene lightmap read-back");
                Check(sceneMat != null && Math.Abs(sceneMat.GetFloat("_LmScale") - Mathf.Pow(8f, 1f / 2.2f)) < 1e-3f,
                    "official scene lightmap scale (" + (sceneMat != null ? sceneMat.GetFloat("_LmScale") : -1f) + ")");
                Check(sceneMat != null && sceneMat.GetFloat("_Ambient") == 0f, "official scene ambient");
                // 水面（materials.js `waterMaterial` / `waterParams`）：记录字段覆盖 SCENE_WATER_DEFAULTS，
                // 无 env 的增益档（sky ×0.22 / spec ×1.6 / caustics ×0.35），视向用真实相机
                Material waterMat = null;
                int waterVerts = 0;
                foreach (Transform ch in sceneRoot)
                {
                    var mf = ch.GetComponent<MeshFilter>();
                    var mr = ch.GetComponent<MeshRenderer>();
                    if (mf == null || mr == null || mr.sharedMaterial == null
                        || mr.sharedMaterial.shader.name != "Port/BoardTerrain") continue;
                    waterMat = mr.sharedMaterial;
                    waterVerts = mf.sharedMesh != null ? mf.sharedMesh.vertexCount : 0;
                }
                Check(waterMat != null && waterVerts == 4, "official scene water plane (" + waterVerts + " verts)");
                Check(waterMat != null && Mathf.RoundToInt(waterMat.GetFloat("_Kind")) == 1, "scene water kind");
                Check(waterMat != null && Mathf.Abs(waterMat.GetVector("_Deep").y - 0.270538f) < 1e-4f
                    && Mathf.Abs(waterMat.GetVector("_Shallow").y - 1f) < 1e-4f, "scene water colours");
                Check(waterMat != null && Mathf.Abs(waterMat.GetFloat("_Tiling") - 0.45f) < 1e-4f
                    && Mathf.Abs(waterMat.GetFloat("_NormalTiling") - 0.562f) < 1e-4f
                    && Mathf.Abs(waterMat.GetFloat("_BumpScale") - 0.55f) < 1e-4f, "scene water tiling");
                var ws = waterMat != null ? waterMat.GetVector("_WaterSpeed") : Vector4.zero;
                var wf = waterMat != null ? waterMat.GetVector("_FlowSpeed") : Vector4.zero;
                Check(Mathf.Abs(ws.x - 0.73f) < 1e-4f && Mathf.Abs(ws.y - 0.59f) < 1e-4f
                    && Mathf.Abs(wf.x - 0.1f) < 1e-4f && Mathf.Abs(wf.y - 0.07f) < 1e-4f, "scene water speeds");
                Check(waterMat != null && Mathf.Abs(waterMat.GetFloat("_CausticsTiling") - 0.47f) < 1e-4f
                    && Mathf.Abs(waterMat.GetFloat("_CausticsGain") - 0.377f * 0.35f) < 1e-4f
                    && Mathf.Abs(waterMat.GetFloat("_SkyStrength") - 0.767f * 0.22f) < 1e-4f,
                    "scene water caustics / sky");
                Check(waterMat != null && Mathf.Abs(waterMat.GetFloat("_ColorIntensity") - 1.15f) < 1e-4f
                    && Mathf.Abs(waterMat.GetFloat("_SpecPower") - 0.975f * 128f) < 1e-3f
                    && Mathf.Abs(waterMat.GetFloat("_AlphaLift") - 0.2f) < 1e-4f, "scene water gloss / alpha");
                Check(waterMat != null && waterMat.GetFloat("_UseCameraView") == 1f, "scene water camera view");
                var wsun = waterMat != null ? waterMat.GetVector("_SunDir") : Vector4.zero;
                Check(Mathf.Abs(wsun.x - 0.28645f) < 0.001f && Mathf.Abs(wsun.y - 0.53919f) < 0.001f
                    && Mathf.Abs(wsun.z - 0.79196f) < 0.001f, "scene water sun " + wsun);
                var sceneDir = sceneMat != null ? sceneMat.GetVector("_LightDir") : Vector4.zero;
                Check(Math.Abs(sceneDir.x - 0.361f) < 0.01f && Math.Abs(sceneDir.y - 0.819f) < 0.01f
                    && Math.Abs(sceneDir.z - 0.446f) < 0.01f, "official scene light dir " + sceneDir);
                var sceneKey = sceneMat != null ? sceneMat.GetColor("_LightColor") : Color.black;
                Check(Math.Abs(sceneKey.r - 1.1f) < 0.01f && Math.Abs(sceneKey.g - 1.0243f) < 0.01f
                    && Math.Abs(sceneKey.b - 0.9584f) < 0.01f, "official scene light color " + sceneKey);
                cam.backgroundColor = PortBoard3D.MoodClear("autochess", new Color(0.06f, 0.07f, 0.09f));
                cam.Render();
                RenderTexture.active = rt;
                var sceneTex = new Texture2D(W, H, TextureFormat.RGB24, false);
                sceneTex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                sceneTex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(root, "port-scene.png"), sceneTex.EncodeToPNG());
                var scenePx = sceneTex.GetPixels32();
                var sceneColors = new HashSet<int>();
                long sceneLum = 0;
                for (int i = 0; i < scenePx.Length; i++)
                {
                    sceneColors.Add(scenePx[i].r << 16 | scenePx[i].g << 8 | scenePx[i].b);
                    sceneLum += scenePx[i].r + scenePx[i].g + scenePx[i].b;
                }
                Check(sceneColors.Count >= 40, "official scene render looks blank (" + sceneColors.Count + " colors)");
                Check(sceneLum / scenePx.Length > 90, "official scene render is too dark ("
                    + (sceneLum / scenePx.Length) + ")");
                UnityEngine.Object.DestroyImmediate(sceneTex);
                // 分区按取景种类（render/app/view.js `boardArea`）：prep 连整备带，normal 只留左半场，
                // unite 多出右半场（HIDDEN@2），boss 换成 boss 场（HIDDEN@3）。组中心落在分区里才建。
                Check(PortScenePack.AreasFor("prep").Count == 2
                    && PortScenePack.AreasFor("normal").Count == 1
                    && PortScenePack.AreasFor("unite").Count == 1
                    && PortScenePack.AreasFor("boss").Count == 1, "scene areas per view kind");
                Check(PortBoard3D.LastSceneGroups.Contains("HIDDEN@1")
                    && !PortBoard3D.LastSceneGroups.Contains("HIDDEN@2")
                    && !PortBoard3D.LastSceneGroups.Contains("HIDDEN@3"), "normal scene groups");
                var uniteRoot = new GameObject("SceneUnite").transform;
                PortBoard3D.BuildScenePack(PortData.Stage(tables, "act1autochess_m01"),
                    "act1autochess_m01", uniteRoot, tables, "unite");
                Check(PortBoard3D.LastSceneVerts > sceneVerts && PortBoard3D.LastSceneGroups.Contains("HIDDEN@2"),
                    "unite scene groups (" + string.Join(",", PortBoard3D.LastSceneGroups) + ")");
                UnityEngine.Object.DestroyImmediate(uniteRoot.gameObject);
                var bossRoot = new GameObject("SceneBoss").transform;
                PortBoard3D.BuildScenePack(PortData.Stage(tables, "act1autochess_m01"),
                    "act1autochess_m01", bossRoot, tables, "boss");
                Check(PortBoard3D.LastSceneVerts > 0 && PortBoard3D.LastSceneGroups.Contains("HIDDEN@3")
                    && !PortBoard3D.LastSceneGroups.Contains("HIDDEN@1"),
                    "boss scene groups (" + string.Join(",", PortBoard3D.LastSceneGroups) + ")");
                UnityEngine.Object.DestroyImmediate(bossRoot.gameObject);
                UnityEngine.Object.DestroyImmediate(sceneRoot.gameObject);
                // 官方场景没有装置台板：`raised` / `raisedDecal` 仍由棋盘材质画（scene.js 的 else 分支），
                // 其余被场景取代的桶（地面 / 木板 / 玻璃 / 贴片 / 钢管）都不画
                {
                    var slabRoot = new GameObject("SceneSlabs").transform;
                    PortBoard3D.BuildOfficialBoard(PortData.Stage(tables, "act1autochess_m05"), tables, slabRoot,
                        out _, "autochess", true);
                    Check(slabRoot.Find("BoardAtlas3D") == null
                        && slabRoot.Find("Glass3D") == null && slabRoot.Find("Decal3D") == null
                        && slabRoot.Find("Pipe3D") == null, "slabs-only drew a scene-replaced bucket");
                    UnityEngine.Object.DestroyImmediate(slabRoot.gameObject);
                }

                Debug.Log("PORT-3D OK tiles=" + tiles + " paths=" + paths + " deploys=" + deploys + " colors=" + colors.Count
                    + " walls=" + PortBoard3D.LastWallCount + " pen=" + pen
                    + " official=" + (official ? 1 : 0) + " ground=" + (ground ? 1 : 0)
                    + " devices=" + extras.devices + " gates=" + extras.gates + " terrain=" + extras.terrain
                    + " flow=" + flow.Streaks + " anim=" + extras.anim + " boxes=" + extras.boxes
                    + " dome=" + skyBackdrop + " emiss=" + skyEmissive + " fade=" + skyFade + " snow=" + skySnow
                    + " lit=" + skyLit + " metal=" + metalDecals + " shadow=" + shadowDarker
                    + " key=" + PortBoard3D.KeyIntensity("skymirror")
                    + " scene=" + sceneMeshes + "/" + sceneVerts);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-3D FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("mismatch: " + what);
        }
    }
}
