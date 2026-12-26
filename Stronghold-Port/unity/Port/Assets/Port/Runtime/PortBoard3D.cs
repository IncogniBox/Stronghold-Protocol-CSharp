// unity/Port/Assets/Port/Runtime/PortBoard3D.cs
//
// 3D 棋盘：一块 mesh 画出所有格（顶点色），路线与可部署格是叠在上方的半透明 mesh。
// 世界坐标与模拟器一致：x=列、z=行（Unity 的 Y 是高度），格子 (r,c) 覆盖 [c−½,c+½]×[r−½,r+½]。
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortBoard3D
    {
        /// <summary>最近一次 `BuildBoard` 画出的侧面 / 崖面数量（冒烟断言用）。</summary>
        public static int LastWallCount { get; private set; }
        /// <summary>最近一次画主题天空球（`bgMesh`）的顶点数（冒烟断言用）。</summary>
        public static int LastBackdropVerts { get; private set; }
        /// <summary>最近一次用 lit 材质（`Port/BoardLit`）画出的棋盘顶点数（冒烟断言用）。</summary>
        public static int LastLitVerts { get; private set; }
        /// <summary>最近一次挂上 lit 材质的棋盘组件（`SetFocus` 的入口；冒烟断言用）。</summary>
        public static PortBoardLit LastLit { get; private set; }
        /// <summary>最近一次带自发光图（`atlas.e` / `commonE`）的棋盘顶点数（冒烟断言用）。</summary>
        public static int LastEmissiveVerts { get; private set; }
        /// <summary>最近一次带金属度贴图（`atlas.commonM`）的贴片材质数（冒烟断言用）。</summary>
        public static int LastMetalDecals { get; private set; }
        /// <summary>最近一次给棋盘 lit 网格打开阴影投射的个数（冒烟断言用）。</summary>
        public static int LastShadowCasters { get; private set; }
        /// <summary>最近一次建出的主光（只用于阴影贴图；`Port/BoardLit` 自己算 BRDF）。</summary>
        public static Light LastShadowLight { get; private set; }
        /// <summary>最近一次画地形覆盖层（水 / 沼泽 / 毒雾 / 感染）的格数（冒烟断言用）。</summary>
        public static int LastTerrainTiles { get; private set; }
        /// <summary>最近一次建出来的地形动画材质（宿主每帧喂战斗秒）。</summary>
        public static PortTerrainFlow LastTerrain { get; private set; }
        /// <summary>最近一次画出的门 / 终点盒顶点数（冒烟断言用）。</summary>
        public static int LastGateVerts { get; private set; }
        /// <summary>最近一次画出的场边光带条数（冒烟断言用）。</summary>
        public static int LastEdgeStrips { get; private set; }
        /// <summary>最近一次建出来的门脉冲材质（宿主每帧喂战斗秒）。</summary>
        public static PortGatePulse LastGatePulse { get; private set; }
        /// <summary>最近一次画的岛缘渐隐四边形顶点数（`atlas.fade`；没有主题蒙版时为 0）。</summary>
        public static int LastFadeVerts { get; private set; }
        /// <summary>最近一次建出来的飘雪片数（主题 `snow`；没有飘雪时为 0）。</summary>
        public static int LastSnowFlakes { get; private set; }
        /// <summary>最近一次建出来的飘雪层（宿主每帧喂战斗秒）。</summary>
        public static PortThemeSnow LastSnow { get; private set; }
        /// <summary>最近一次远景地面的顶点数 / 放大倍数（`bgScale`；没有 BG 图时为 0）。</summary>
        public static int LastBackgroundVerts { get; private set; }
        public static float LastBackgroundScale { get; private set; }
        /// <summary>最近一次官方棋盘构建的格网格（装置单位取地面高度用；`heightAt` 等价物）。</summary>
        public static BoardBuild LastBuild { get; private set; }
        /// <summary>开战矩形内、由模拟器装置单位取代的静态箱子网格（开战时隐藏；JS `setBattleRect`）。</summary>
        public static GameObject LastBattleCrates { get; private set; }
        /// <summary>最近一次装载的官方场景包（stage 没有 scene.json / scene.bin 时为 null）。</summary>
        public static PortScenePack LastScenePack { get; private set; }
        /// <summary>最近一次官方场景画出的网格数（每个「材质 × lightmap 页」一张）。</summary>
        public static int LastSceneMeshes { get; private set; }
        /// <summary>画进网格的 chunk 数 / 因所属区域没建而丢掉的 chunk 数（`sceneGroupVisible`）。</summary>
        public static int LastSceneChunks { get; private set; }
        public static int LastSceneSkipped { get; private set; }
        /// <summary>水面 chunk 数（水面材质另做；这里只计数）。</summary>
        public static int LastSceneWater { get; private set; }
        public static int LastSceneVerts { get; private set; }
        public static int LastSceneTris { get; private set; }
        /// <summary>cutout / blend 分桶数（`sceneBlend`）。</summary>
        public static int LastSceneCutout { get; private set; }
        public static int LastSceneBlend { get; private set; }
        /// <summary>官方场景那一次的格网格（拾取 / 地面高度用；与 `BuildOfficialBoard` 的 grid 同一个）。</summary>
        public static Stronghold.Sim.Grid LastSceneGrid { get; private set; }
        /// <summary>这次真正建出来的具名组（`HIDDEN@1` 这类；冒烟断言「当前取景建的是哪半场」用）。</summary>
        public static List<string> LastSceneGroups { get; private set; } = new List<string>();

        /// <summary>棋盘：返回格数（不含地图窗口外的空格）。</summary>
        public static int BuildBoard(Dictionary<string, object> stage, Transform parent, out Stronghold.Sim.Grid grid)
        {
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int height = rows.Count;
            int width = height > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            grid = new Stronghold.Sim.Grid(stage, 0, height - 1, 0, width - 1);
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            int n = 0;
            int walls = 0;
            for (int r = 0; r < height; r++)
                for (int c = 0; c < width; c++)
                {
                    var tile = grid.Tile(r, c);
                    if (tile == null) continue;
                    float h = (float)Style.GlyphHeight(tile.glyph);
                    var top = PortBoardView.TileColor(tile);
                    AddQuad(verts, colors, tris, c, r, h, 0.48f, top);
                    // 四侧：邻居更低（或地图外）就露出一面墙；地图外的那面从崖底（−0.75）升起
                    walls += AddWall(verts, colors, tris, grid, r, c, 'S', h, top);
                    walls += AddWall(verts, colors, tris, grid, r, c, 'N', h, top);
                    walls += AddWall(verts, colors, tris, grid, r, c, 'E', h, top);
                    walls += AddWall(verts, colors, tris, grid, r, c, 'W', h, top);
                    n++;
                }
            LastWallCount = walls;
            MeshObject("Board3D", parent, verts, colors, tris, "Stronghold/VertexColor", "Sprites/Default");
            return n;
        }

        /// <summary>
        /// 官方棋盘：直接用移植后的 `VfxBoardLayout.BuildBoard`（render/board3d/layout.js）产出的网格桶
        /// （board / raised / wood / decal / pipe / glass）。材质是 `Port/BoardLit`（board3d/materials.js 的
        /// boardMaterial / glassMaterial / decalMaterial / pipeMaterial）：主图取主题 atlas（`VfxBoardThemes`），
        /// 顶点色是 layout 烘焙的 AO / tint，法线 / 粗糙度 / 自发光取主题的 n / r / e，光照按主题 mood 的
        /// 半球光 + 主光。返回格数；没有资源树时返回 0，让调用方回退到顶点色棋盘。
        /// </summary>
        public static int BuildOfficialBoard(Dictionary<string, object> stage, Dictionary<string, object> tables,
            Transform parent, out Stronghold.Sim.Grid grid, string themeId = null, bool slabsOnly = false)
        {
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int height = rows.Count;
            int width = height > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            grid = new Stronghold.Sim.Grid(stage, 0, height - 1, 0, width - 1);
            if (!Directory.Exists(PortAssets.Root)) return 0;

            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var opts = new BoardBuildOpts();
            var uv = ThemeUv(theme);
            if (uv != null)
            {
                opts.uv = uv;
            }
            var build = VfxBoardLayout.BuildBoard(stage, opts);
            LastBuild = build;
            LastWallCount = build.edges.Count;
            LastEmissiveVerts = 0;
            LastLitVerts = 0;
            LastMetalDecals = 0;
            LastShadowCasters = 0;

            var lit = parent.GetComponent<PortBoardLit>();
            if (lit == null) lit = parent.gameObject.AddComponent<PortBoardLit>();
            lit.Clear();
            LastLit = lit;

            string group = ThemeGroup(theme);
            string dTex = ThemeTex(theme, "d") ?? "TX_autochessi_D";
            string cTex = ThemeTex(theme, "common") ?? "TX_autochessi_common_D";
            string nTex = ThemeTex(theme, "n") ?? "TX_autochessi_N_rgb";
            string rTex = ThemeTex(theme, "r") ?? "TX_autochessi_M_rough";
            string eTex = ThemeTex(theme, "e") ?? "TX_autochessi_E";
            string commonE = ThemeTex(theme, "commonE") ?? "TX_autochessi_common_E";
            // 默认图集都在 map/autochess 组，主题图集在主题自己的组里
            string GroupOf(string tex) => tex.StartsWith("TX_autochessi", StringComparison.Ordinal) ? "map/autochess" : group;
            var rig = RigOf(themeId, height, width);

            // MT_autochess：图集 × 顶点色（烘焙 AO / tint）× 法线 / 粗糙度 / 自发光
            var boardSpec = new LitSpec
            {
                group = GroupOf(dTex), map = dTex,
                normalKey = nTex, roughKey = rTex, emissionKey = eTex,
            };
            // MT_autochess 的玻璃格：同一张图集，片元里把每格内方块改成天空反射
            var glassSpec = new LitSpec
            {
                group = GroupOf(dTex), map = dTex,
                normalKey = nTex, roughKey = rTex, emissionKey = eTex,
                glass = true, cloudKey = "T_noise_clouds_01",
            };
            // MT_autochess_common：设备贴片，alpha test 0.408、自发光 ×0.559、无顶点色；
            // 主题自带 `atlas.commonM` 时用它做金属度（three 的 metalnessMap 取蓝通道，标量给 1）
            var decalSpec = new LitSpec
            {
                group = GroupOf(cTex), map = cTex, emissionKey = commonE,
                metalKey = ThemeTex(theme, "commonM"),
                vertexColor = false, alphaTest = 0.408f, roughness = 0.7f, emissive = 0.559f,
            };
            // 围栏钢管：纯色、无贴图（pipeMaterial 的 0xf0922b / roughness 0.42 / metalness 0.35）
            var pipeSpec = new LitSpec
            {
                group = group, map = null, vertexColor = false, color = Linear(Rgb(0xf0922b)),
                roughness = 0.42f, metalness = 0.35f,
            };

            // 主光（scene.js 的 `key`）：本工程的 BRDF 自己算，这盏灯只为 `_ShadowMapTexture` 服务
            LastShadowLight = EnsureKeyLight(parent, rig);

            int drawn = 0;
            // `slabsOnly`：官方场景在场时只画装置台板（scene.js 的 `M.raised` / `M.raisedDecal`），
            // 地面 / 钢管 / 贴片 / 玻璃都由场景网格取代（0.4 的 buildBoard 没有木板桶）
            if (!slabsOnly)
            {
                drawn += Lit("BoardAtlas3D", build.buckets.board, parent, boardSpec, tables, rig, lit);
                drawn += Lit("Pipe3D", build.buckets.pipe, parent, pipeSpec, tables, rig, lit);
                drawn += Lit("Decal3D", build.buckets.decal, parent, decalSpec, tables, rig, lit);
                drawn += Lit("Glass3D", build.buckets.glass, parent, glassSpec, tables, rig, lit);
            }
            drawn += Lit("Raised3D", build.buckets.raised, parent, boardSpec, tables, rig, lit);
            drawn += Lit("RaisedDecal3D", build.buckets.raisedDecal, parent, decalSpec, tables, rig, lit);
            return slabsOnly ? drawn : (drawn > 0 ? build.tiles : 0);
        }

        /// <summary>
        /// 主光的阴影光源（scene.js 314-325 / 907-929）：`LIGHTING.key` 的方向 + `LIGHTING.shadow`
        /// （2048 贴图、PCF 软阴影、bias −0.0004 / normalBias 0.025）。只给 `Port/BoardLit` 的阴影采样用：
        /// JS 的棋盘 / 木板 / 玻璃 / 钢管 / 摆件木板 / 装置会投影，贴片（decal / raisedDecal）不投。
        /// </summary>
        static Light EnsureKeyLight(Transform parent, BoardRig rig)
        {
            var existing = parent.Find("KeyLight3D");
            var go = existing != null ? existing.gameObject : new GameObject("KeyLight3D");
            if (existing == null) go.transform.SetParent(parent, false);
            var light = go.GetComponent<Light>();
            if (light == null) light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = rig.keyColor;
            light.intensity = 1f;        // 本工程的着色不读这盏灯的颜色，只为阴影贴图
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.12f;
            light.shadowResolution = UnityEngine.Rendering.LightShadowResolution.VeryHigh;
            // _fitShadow：position = center + dir·30、target = center ⇒ 光的前向 = −dir
            var dir = new Vector3(-5.2f, 10f, -3.4f).normalized;
            go.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
            go.transform.position = new Vector3(0f, 30f, 0f);
            return light;
        }

        /// <summary>
        /// 画质切换（scene.js `setQuality`）：`low` 关掉主光阴影（JS 的 `renderer.shadowMap.enabled = key.castShadow = on`，
        /// 抗锯齿在上下文创建时固定）；同值再设一次返回 false，与 JS 的 `return false` 一致。
        /// </summary>
        public static bool SetShadows(Transform boardRoot, bool on)
        {
            var go = boardRoot != null ? boardRoot.Find("KeyLight3D") : null;
            var light = go != null ? go.GetComponent<Light>() : null;
            if (light == null) return false;
            var want = on ? LightShadows.Soft : LightShadows.None;
            if (light.shadows == want) return false;
            light.shadows = want;
            return true;
        }

        /// <summary>
        /// 官方场景（board3d/scene.js `_buildScene`）：stage 自己的烘焙网格换掉程序化棋盘。
        /// 先按「材质 × lightmap 页」分桶（load.js `sceneMaterialKey`），丢掉所属区域没建的组（HIDDEN@n，
        /// `sceneGroupVisible` 对 `boardArea(viewKind)` 的分区），再逐桶合并成一张网格（`mergeSceneChunks`）。
        /// 水面（`isSceneWater` 的 StylizedWater 面 / kind water）用 `Port/BoardTerrain` 的水面分支，
        /// 参数走 `waterParams`（scene 记录优先，缺的用 SCENE_WATER_DEFAULTS），返回画出的网格数。
        /// `stage` 只用来让 `LastBuild`（装置单位的地面高度）保持最新。
        /// `outMaterials` 给出这次新建的场景材质（宿主换取景重建时要把旧的从 lit 表里摘掉）。
        /// </summary>
        public static int BuildScenePack(Dictionary<string, object> stage, string stageId,
            Transform parent, Dictionary<string, object> tables = null, string viewKind = "normal",
            List<Material> outMaterials = null)
        {
            LastScenePack = null;
            LastSceneMeshes = 0; LastSceneChunks = 0; LastSceneSkipped = 0; LastSceneWater = 0;
            LastSceneVerts = 0; LastSceneTris = 0; LastSceneCutout = 0; LastSceneBlend = 0;
            LastSceneGrid = null;
            LastSceneGroups = new List<string>();
            if (stage != null)
            {
                var rows = stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
                int height = rows.Count;
                int width = height > 0 && rows[0] is string first ? first.Length : Constants.COLS;
                LastSceneGrid = new Stronghold.Sim.Grid(stage, 0, height - 1, 0, width - 1);
            }
            var pack = PortScenePack.Load(stageId);
            if (pack == null || parent == null) return 0;
            LastScenePack = pack;
            // boardArea(viewKind)：prep / normal / unite / boss 族各自要建的格矩形
            var areas = PortScenePack.AreasFor(viewKind);
            var buckets = new Dictionary<string, List<PortSceneChunk>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var c in pack.chunks)
            {
                if (!string.IsNullOrEmpty(c.group))
                {
                    Vector4? ground = pack.groups.TryGetValue(c.group, out var gr) ? gr : (Vector4?)null;
                    if (!PortScenePack.GroupVisible(ground, areas)) { LastSceneSkipped++; continue; }
                    if (!LastSceneGroups.Contains(c.group)) LastSceneGroups.Add(c.group);
                }
                LastSceneChunks++;
                var cinfo = pack.InfoOf(c.material);
                bool water = PortScenePack.IsSceneWater(cinfo, c.material) || Equals(KitShared.Get(cinfo, "kind"), "water");
                if (water) LastSceneWater++;
                // sceneMaterialKey：水面不带 lightmap 页（水面着色器不采样）
                string key = c.material + "|" + (water ? "" : c.lightmap.ToString());
                if (!buckets.TryGetValue(key, out var list))
                {
                    list = new List<PortSceneChunk>();
                    buckets[key] = list;
                    order.Add(key);
                }
                list.Add(c);
            }
            var lit = parent.GetComponent<PortBoardLit>();
            if (lit == null) lit = parent.gameObject.AddComponent<PortBoardLit>();
            foreach (var key in order)
            {
                var list = buckets[key];
                var info = pack.InfoOf(list[0].material);
                bool water = PortScenePack.IsSceneWater(info, list[0].material) || Equals(KitShared.Get(info, "kind"), "water");
                var mat = water ? MakeSceneWaterMaterial(info, tables, lit) : MakeSceneMaterial(pack, info, list[0], lit);
                if (mat == null) continue;
                if (outMaterials != null) outMaterials.Add(mat);
                var verts = new List<Vector3>();
                var uv = new List<Vector2>();
                var uv1 = new List<Vector2>();
                var normals = new List<Vector3>();
                var tris = new List<int>();
                foreach (var c in list)
                {
                    int b = verts.Count;
                    verts.AddRange(c.position);
                    uv.AddRange(c.uv);
                    uv1.AddRange(c.uv1);
                    normals.AddRange(c.normal);
                    foreach (var idx in c.index) tris.Add(idx + b);
                }
                var mesh = new Mesh { name = "Scene3D_" + list[0].material };
                if (verts.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = verts.ToArray();
                mesh.uv = uv.ToArray();
                mesh.uv2 = uv1.ToArray();
                mesh.normals = normals.ToArray();
                mesh.triangles = tris.ToArray();
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name + (list[0].lightmap >= 0 ? "_lm" + list[0].lightmap : ""));
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().mesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                // JS：场景网格 castShadow = receiveShadow = false（阴影全在烘焙 lightmap 里）
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                LastSceneMeshes++;
                LastSceneVerts += verts.Count;
                LastSceneTris += tris.Count / 3;
                var blend = PortScenePack.Blend(info);
                if (blend == "cutout") LastSceneCutout++;
                else if (blend == "blend") LastSceneBlend++;
            }
            return LastSceneMeshes;
        }

        /// <summary>一张官方场景的材质（materials.js `sceneMaterial` 的非 PBS 分支）：主图 + lightmap + 主光 + 自发光 + 聚光。</summary>
        static Material MakeSceneMaterial(PortScenePack pack, Dictionary<string, object> info,
            PortSceneChunk sample, PortBoardLit lit)
        {
            var sh = Shader.Find("Port/BoardScene");
            if (sh == null) return null;
            var mat = new Material(sh);
            var blend = PortScenePack.Blend(info);
            var mapName = KitShared.Get(info, "map") as string;
            mat.mainTexture = mapName != null ? PortAssets.Texture(PortScenePack.TEX_DIR + "/" + mapName + ".png") : null;
            mat.SetColor("_Color", PortScenePack.ColorOf(info, "_Color", Color.white));
            mat.SetFloat("_Cutoff", blend == "cutout" ? PortScenePack.FloatOf(info, "_Cutoff", 0.5f) : 0f);
            bool gamma = (KitShared.Get(pack.doc, "lightEncoding") as string) == "gamma";
            float range = (float)KitShared.Num(KitShared.Get(pack.doc, "lightRange"), gamma ? 3f : 8f);
            if (range <= 0f) range = gamma ? 3f : 8f;
            Texture2D lm = sample.lightmap >= 0 && sample.lightmap < pack.lightmapPages
                ? PortAssets.Texture(PortScenePack.DirOf(pack.stage) + "/lm" + sample.lightmap + ".png") : null;
            if (lm != null)
            {
                mat.SetTexture("_Lightmap", lm);
                // materials.js `uLmScale`：gamma 编码用 range，旧版提取用 range^(1/2.2)，都乘 SCENE_LIGHT.indirect
                mat.SetFloat("_LmScale", gamma ? range : Mathf.Pow(range, 1f / 2.2f));
                mat.SetFloat("_Ambient", 0f);
                mat.EnableKeyword("SCENE_LM");
                if (!gamma) mat.EnableKeyword("SCENE_LM_V1");
            }
            else mat.SetFloat("_Ambient", 0.5f);      // SCENE_LIGHT.ambient
            // 主光（scene.json `light`；棋盘系 (x=列, y=行, z=高) → Unity (x, 高, 行)）
            if (!PortScenePack.LightDirOf(pack.doc, out var dir)) dir = new Vector3(0.36f, 0.82f, 0.45f);
            mat.SetVector("_LightDir", dir);
            var L = KitShared.Get(pack.doc, "light") as Dictionary<string, object>;
            var lcol = Color.white;
            if (KitShared.Get(L, "color") is List<object> cl && cl.Count >= 3)
                lcol = new Color((float)KitShared.Num(cl[0]), (float)KitShared.Num(cl[1]), (float)KitShared.Num(cl[2]));
            float k = (float)KitShared.Num(KitShared.Get(L, "intensity"), 1f) * 1f;   // SCENE_LIGHT.direct
            mat.SetColor("_LightColor", new Color(lcol.r * k, lcol.g * k, lcol.b * k, 1f));
            var emisName = KitShared.Get(info, "emissionMap") as string;
            var emisTex = emisName != null ? PortAssets.Texture(PortScenePack.TEX_DIR + "/" + emisName + ".png") : null;
            if (PortScenePack.Emissive(info) && emisTex != null)
            {
                mat.SetTexture("_EmissionTex", emisTex);
                mat.SetColor("_EmissionColor", PortScenePack.ColorOf(info, "_EmissionColor", Color.black));
                mat.EnableKeyword("SCENE_EMIS");
            }
            mat.SetVector("_Focus", new Vector4(-50f, -50f, 70f, 70f));
            mat.SetFloat("_FocusDim", 1f);
            if (blend == "blend")
            {
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.renderQueue = blend == "cutout" ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest
                    : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }
            if (lit != null) lit.Materials.Add(mat);
            return mat;
        }

        /// <summary>
        /// 官方场景记录的 `waterParams` 写进一个 `Port/BoardTerrain` 水面材质（materials.js `applyWaterMaterial`）：
        /// 记录里有的字段覆盖 SCENE_WATER_DEFAULTS，剩下的用默认值；本工程没解环境立方图（`WATER_ENV` 不参与），
        /// 天空项走 `WATER_TUNING` 的渐变，所以增益用「无 env」那一档（sky 0.22 / spec 1.6 / caustics 0.35）；
        /// 视向用真实相机（JS 有 info 时 `uViewDir = 0`）。
        /// </summary>
        static void ApplySceneWaterParams(Material mat, Dictionary<string, object> info)
        {
            mat.SetVector("_Deep", PortScenePack.ColorOf(info, "_DeepWaterColor", new Color(0f, 0.270538f, 0.404412f, 0.672f)));
            mat.SetVector("_Shallow", PortScenePack.ColorOf(info, "_ShallowWaterColor", new Color(0.389706f, 1f, 0.696957f, 0.503f)));
            mat.SetFloat("_Tiling", PortScenePack.FloatOf(info, "_Tiling", 0.45f));
            mat.SetFloat("_NormalTiling", PortScenePack.FloatOf(info, "_NormalTiling", 0.562f));
            mat.SetFloat("_BumpScale", PortScenePack.FloatOf(info, "_BumpScale", 0.55f));
            var waterSpeed = PortScenePack.ColorOf(info, "_WaterSpeed", new Color(0.73f, 0.59f, 0f, 0f));
            var flowSpeed = PortScenePack.ColorOf(info, "_FlowSpeed", new Color(0.1f, 0.07f, 0f, 0f));
            mat.SetVector("_WaterSpeed", new Vector4(waterSpeed.r, waterSpeed.g, 0f, 0f));
            mat.SetVector("_FlowSpeed", new Vector4(flowSpeed.r, flowSpeed.g, 0f, 0f));
            mat.SetFloat("_CausticsTiling", PortScenePack.FloatOf(info, "_CausticsTiling", 0.47f));
            mat.SetFloat("_CausticsSpeed", PortScenePack.FloatOf(info, "_CausticsSpeed", 0.277f));
            // 无 env：水色 / 高光 / 焦散 / 天空的增益是 WATER_TUNING 的无 env 档
            mat.SetFloat("_CausticsGain", PortScenePack.FloatOf(info, "_CausticsBrightness", 0.377f) * 0.35f);
            mat.SetFloat("_SkyStrength", PortScenePack.FloatOf(info, "_SkyStrength", 0.767f) * 0.22f);
            mat.SetFloat("_ColorIntensity", PortScenePack.FloatOf(info, "_WaterColorIntensity", 1.15f));
            float gloss = PortScenePack.FloatOf(info, "_Glossiness", 0.975f);
            mat.SetFloat("_SpecPower", Mathf.Max(2f, gloss * 128f));
            mat.SetVector("_Wet", new Vector4(0.08f, 0.2f, 0f, 0f));
            mat.SetFloat("_AlphaLift", 0.2f);
            mat.SetColor("_SpecTint", new Color(0.8f, 0.96f, 1.04f, 1f));
            mat.SetColor("_CausticsTint", new Color(0.55f, 0.85f, 0.9f, 1f));
            // _SunDir：场景记录的方向在 Unity 的 z 取反坐标系里（JS 同样 `sun[2] = -sun[2]`），换回棋盘的 z-up
            var sun = PortScenePack.ColorOf(info, "_SunDir", new Color(0.34f, 0.64f, -0.94f));
            var sv = new Vector3(sun.r, sun.g, -sun.b);
            mat.SetVector("_SunDir", sv.sqrMagnitude > 1e-8f ? sv.normalized : Vector3.up);
            mat.SetFloat("_UseCameraView", 1f);
        }

        /// <summary>官方场景的水面材质（`Port/BoardTerrain` 的 `_Kind = 1`）：贴图 + `ApplySceneWaterParams`。</summary>
        static Material MakeSceneWaterMaterial(Dictionary<string, object> info, Dictionary<string, object> tables, PortBoardLit lit)
        {
            var sh = Shader.Find("Port/BoardTerrain");
            if (sh == null) return null;
            var mat = new Material(sh);
            mat.SetFloat("_Kind", 1f);
            var waterN = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/water", "[ucp]TX_water_normal"), true);
            var caustics = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/water", "TX_Caustics256"), true);
            if (waterN != null) mat.SetTexture("_WaterN", waterN);
            if (caustics != null) mat.SetTexture("_Caustics", caustics);
            ApplySceneWaterParams(mat, info);
            mat.SetFloat("_FocusDim", 1f);
            if (lit != null) lit.Materials.Add(mat);
            return mat;
        }

        /// <summary>一种 lit 材质的描述（materials.js 里的一个工厂）。</summary>
        sealed class LitSpec
        {
            /// <summary>贴图所在的 local-assets 组。</summary>
            public string group;
            /// <summary>主图 key（null = 纯色）。</summary>
            public string map;
            public string normalKey, roughKey, emissionKey, cloudKey, metalKey;
            /// <summary>线性空间的增益（JS 的 material.color；woodTint 会 > 1）。</summary>
            public Color color = Color.white;
            public bool vertexColor = true;
            public bool glass;
            /// <summary>false = 走 unlit 分支（吹风装置这类 `unlitMaterial`）。</summary>
            public bool lit = true;
            public float alphaTest, roughness = 0.78f, emissive = 0.25f, metalness;
        }

        /// <summary>光照 / 雾 / 聚光的一组常量（scene.js 的 LIGHTING + 主题 mood）。</summary>
        sealed class BoardRig
        {
            public Color keyColor, hemiSky, hemiGround, fogColor;
            public float keyIntensity, hemiIntensity = 0.6f, focusDim = 1f;
            public Vector4 focus;
        }

        /// <summary>按主题 mood 组装光照（`keyIntensityFor` / `HEMI_*` / `FOG_COLOR`）+ 默认视野矩形。</summary>
        static BoardRig RigOf(string themeId, int rows, int cols)
        {
            MoodHemi(themeId, out var sky, out var ground);
            return new BoardRig
            {
                keyColor = Rgb(0xfff1df),
                keyIntensity = KeyIntensity(themeId),
                hemiSky = sky,
                hemiGround = ground,
                fogColor = MoodFog(themeId, out var fog) ? fog : Rgb(0x0c1114),
                // JS `focusUniforms` 的默认视野矩形是 (0, 9, 10, 12)，但 `uFocusDim` 自 2026-10-25 起是 1
                // （场地外不再压暗）；这里按整块棋盘给矩形，压暗系数同样是 1。
                focus = new Vector4(-0.5f, -0.5f, cols - 0.5f, rows - 0.5f),
            };
        }

        /// <summary>sRGB → 线性（JS 的 Color 在线性空间里存；本工程是 Gamma 色彩空间，光照要手动线性化）。</summary>
        static Color Linear(Color c)
            => new Color(Mathf.Pow(c.r, 2.2f), Mathf.Pow(c.g, 2.2f), Mathf.Pow(c.b, 2.2f), c.a);

        /// <summary>0xRRGGBB → Color。</summary>
        static Color Rgb(int v)
            => new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);

        /// <summary>主题 mood 的清屏色（`mood.clear`）；主题没有 mood 时返回 fallback。</summary>
        public static Color MoodClear(string themeId, Color fallback)
        {
            var mood = KitShared.Get(VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME), "mood")
                as Dictionary<string, object>;
            double v = mood != null ? KitShared.Num(KitShared.Get(mood, "clear"), -1) : -1;
            return v >= 0 ? Rgb((int)v) : fallback;
        }

        /// <summary>主题 mood 的雾色（`mood.fog`，缺省取 `mood.clear`）；主题没有 mood 时返回 false。</summary>
        public static bool MoodFog(string themeId, out Color color)
        {
            color = default;
            var mood = MoodOf(themeId);
            if (mood == null) return false;
            double f = KitShared.Num(KitShared.Get(mood, "fog"), KitShared.Num(KitShared.Get(mood, "clear"), -1));
            if (f < 0) return false;
            color = Rgb((int)f);
            return true;
        }

        /// <summary>主题的 `mood` 记录（没有返回 null）。</summary>
        static Dictionary<string, object> MoodOf(string themeId)
            => KitShared.Get(VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME), "mood")
                as Dictionary<string, object>;

        /// <summary>
        /// 主光强度（scene.js `keyIntensityFor`）：主题 mood 的 `keyIntensity`，缺省 2.6；天镜阁夹到 3.0
        /// （`THEME_KEY_CAP`：6.4 倍主光是给官方场景的烘焙 lightmap 调的，程序化棋盘会被推成纯白）。
        /// </summary>
        public static float KeyIntensity(string themeId)
        {
            var mood = MoodOf(themeId);
            double want = mood != null ? KitShared.Num(KitShared.Get(mood, "keyIntensity"), 2.6) : 2.6;
            double cap = themeId == "skymirror" ? 3.0 : double.PositiveInfinity;
            return (float)Math.Min(want, cap);
        }

        /// <summary>半球光的天空色 / 地面色（`mood.hemiSky` / `mood.hemiGround`，缺省是 LIGHTING 的值）。</summary>
        public static void MoodHemi(string themeId, out Color sky, out Color ground)
        {
            var mood = MoodOf(themeId);
            double s = mood != null ? KitShared.Num(KitShared.Get(mood, "hemiSky"), 0xe4ecf4) : 0xe4ecf4;
            double g = mood != null ? KitShared.Num(KitShared.Get(mood, "hemiGround"), 0x4a5058) : 0x4a5058;
            sky = Rgb((int)s);
            ground = Rgb((int)g);
        }

        /// <summary>背景亮度（`mood.bgColor`，缺省 `LIGHTING.bg.color × LIGHTING.bg.dim` = 0.713 × 0.8）。</summary>
        public static float MoodBg(string themeId)
        {
            var mood = MoodOf(themeId);
            double v = mood != null ? KitShared.Num(KitShared.Get(mood, "bgColor"), -1) : -1;
            return (float)(v >= 0 ? v : 0.713 * 0.8);
        }

        /// <summary>主题木板图的提亮系数（`atlas.woodTint`，线性空间的 RGB；没有时白）。</summary>
        static Color WoodTint(Dictionary<string, object> theme)
        {
            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            var tint = atlas != null ? KitShared.Get(atlas, "woodTint") as List<object> : null;
            if (tint == null || tint.Count < 3) return Color.white;
            return new Color((float)KitShared.Num(tint[0], 1), (float)KitShared.Num(tint[1], 1),
                (float)KitShared.Num(tint[2], 1), 1f);
        }

        /// <summary>主题 atlas 的组名（取 `bg` 的组；默认主题是 `map/autochess`）。</summary>
        static string ThemeGroup(Dictionary<string, object> theme)
        {
            var bg = KitShared.Get(theme, "bg") as List<object>;
            return bg != null && bg.Count > 0 && bg[0] is string g ? g : "map/autochess";
        }

        /// <summary>主题 atlas 的贴图名（`atlas.d` / `atlas.common` / …）。</summary>
        static string ThemeTex(Dictionary<string, object> theme, string key)
        {
            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            return atlas != null ? KitShared.Get(atlas, key) as string : null;
        }

        /// <summary>主题自己的高台木板整图（`atlas.wood = [name, w, h]`）。</summary>
        static string ThemeWoodTex(Dictionary<string, object> theme)
        {
            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            var wood = atlas != null ? KitShared.Get(atlas, "wood") as List<object> : null;
            return wood != null && wood.Count >= 3 ? wood[0] as string : null;
        }

        /// <summary>
        /// 主题 atlas 的面表：`atlas.sources`（像素尺寸）+ `atlas.surfaces`（名字 → { src, rect, rot?, flipX? }）。
        /// 合并到默认表上 —— 主题没覆盖的键仍用 autochess 的面，避免 `BuildBoard` 里按名字直接索引时炸掉。
        /// </summary>
        static Dictionary<string, BoardSurface> ThemeUv(Dictionary<string, object> theme)
        {
            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            if (atlas == null) return null;
            var merged = VfxBoardAtlas.ResolveUvTable(null);
            var sources = new Dictionary<string, BoardSource>(StringComparer.Ordinal);
            if (KitShared.Get(atlas, "sources") is Dictionary<string, object> srcs)
                foreach (var kv in srcs)
                    if (kv.Value is Dictionary<string, object> s)
                        sources[kv.Key] = new BoardSource
                        {
                            w = KitShared.Num(KitShared.Get(s, "w"), 1024),
                            h = KitShared.Num(KitShared.Get(s, "h"), 1024),
                        };
            if (KitShared.Get(atlas, "surfaces") is Dictionary<string, object> surfaces)
                foreach (var kv in surfaces)
                {
                    if (!(kv.Value is Dictionary<string, object> rec)) continue;
                    var rect = KitShared.Get(rec, "rect") as List<object>;
                    if (rect == null || rect.Count < 4) continue;
                    var src = KitShared.Get(rec, "src") as string ?? "D";
                    var bs = new BoardSurface
                    {
                        src = src,
                        rect = new[]
                        {
                            KitShared.Num(rect[0], 0), KitShared.Num(rect[1], 0),
                            KitShared.Num(rect[2], 0), KitShared.Num(rect[3], 0),
                        },
                    };
                    // 0.4 的 BoardSurface 只带像素矩形，UV 按 SOURCES 归一：把主题自己的像素尺寸折算到默认
                    // 图集（2048²）的像素空间，分数 UV 与原 sw/sh 语义一致
                    if (sources.TryGetValue(src, out var s2) && s2.w > 0 && s2.h > 0)
                    {
                        double kx = 2048.0 / s2.w, ky = 2048.0 / s2.h;
                        bs.rect = new[] { bs.rect[0] * kx, bs.rect[1] * ky, bs.rect[2] * kx, bs.rect[3] * ky };
                        bs.src = "D";
                    }
                    merged[kv.Key] = bs;
                }
            return merged;
        }

        /// <summary>
        /// 一个网格桶 → Unity 网格 + `Port/BoardLit` 材质。棋盘空间是 (x=列, y=行, z=高)，Unity 场景是
        /// (x=列, y=高, z=行)：交换 y/z 会翻转手性，三角形绕序同时倒过来。顶点色（layout 烘焙的 AO / tint）
        /// 一并上传。返回顶点数。
        /// </summary>
        static int Lit(string name, BoardMesh m, Transform parent, LitSpec spec,
            Dictionary<string, object> tables, BoardRig rig, PortBoardLit lit)
        {
            if (m == null || m.vertexCount == 0) return 0;
            int n = m.vertexCount;
            var verts = new Vector3[n];
            var normals = new Vector3[n];
            var uvs = m.uv != null ? new Vector2[n] : null;
            var colors = m.color != null ? new Color[n] : null;
            for (int i = 0; i < n; i++)
            {
                verts[i] = new Vector3(m.position[i * 3], m.position[i * 3 + 2], m.position[i * 3 + 1]);
                normals[i] = m.normal != null
                    ? new Vector3(m.normal[i * 3], m.normal[i * 3 + 2], m.normal[i * 3 + 1])
                    : Vector3.up;
                if (uvs != null) uvs[i] = new Vector2(m.uv[i * 2], m.uv[i * 2 + 1]);
                if (colors != null) colors[i] = new Color(m.color[i * 3], m.color[i * 3 + 1], m.color[i * 3 + 2], 1f);
            }
            var tris = new int[m.index.Length];
            for (int i = 0; i < m.index.Length; i += 3)
            {
                tris[i] = m.index[i];
                tris[i + 1] = m.index[i + 2];
                tris[i + 2] = m.index[i + 1];
            }

            var mesh = new Mesh();
            mesh.indexFormat = m.index32 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.normals = normals;
            if (uvs != null) mesh.uv = uvs;
            if (colors != null) mesh.colors = colors;
            mesh.SetTriangles(tris, 0);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material mat = MakeLitMaterial(spec, tables, rig);
            if (mat == null)
            {
                // 着色器缺失（资源被裁剪）时退回 unlit，至少画面还在
                mat = new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"));
                var tex = TextureOf(tables, spec.group, spec.map);
                if (tex != null) mat.mainTexture = tex;
            }
            else if (lit != null) lit.Materials.Add(mat);
            // 阴影：JS 的 decal / raisedDecal 是 `cast: false`，其余棋盘桶都投影并接收
            bool castShadow = spec.lit && spec.alphaTest <= 0f;
            mr.shadowCastingMode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            if (castShadow) LastShadowCasters++;
            mr.sharedMaterial = mat;
            LastLitVerts += n;
            if (spec.emissionKey != null) LastEmissiveVerts += n;
            return n;
        }

        /// <summary>按 `LitSpec` 配一个 `Port/BoardLit` 材质；着色器缺失返回 null。</summary>
        static Material MakeLitMaterial(LitSpec spec, Dictionary<string, object> tables, BoardRig rig)
        {
            var sh = Shader.Find("Port/BoardLit");
            if (sh == null) return null;
            var mat = new Material(sh);
            var map = TextureOf(tables, spec.group, spec.map);
            if (map != null) mat.mainTexture = map;
            var nmap = TextureOf(tables, spec.group, spec.normalKey);
            var rmap = TextureOf(tables, spec.group, spec.roughKey);
            var emap = TextureOf(tables, spec.group, spec.emissionKey);
            var mmap = TextureOf(tables, spec.group, spec.metalKey);
            // 云图是世界坐标采样（glassMaterial 的 `uCloud`），JS 用 repeat 平铺
            var cmap = TextureOf(tables, "map/water", spec.cloudKey, true);
            if (nmap != null) mat.SetTexture("_NormalTex", nmap);
            if (rmap != null) mat.SetTexture("_RoughTex", rmap);
            if (emap != null) mat.SetTexture("_EmissionTex", emap);
            if (mmap != null) mat.SetTexture("_MetalTex", mmap);
            if (cmap != null) mat.SetTexture("_CloudTex", cmap);
            mat.SetColor("_Color", spec.color);
            mat.SetFloat("_UseNormal", nmap != null ? 1 : 0);
            mat.SetFloat("_UseRough", rmap != null ? 1 : 0);
            mat.SetFloat("_UseEmission", emap != null ? 1 : 0);
            mat.SetFloat("_UseMetal", mmap != null ? 1 : 0);
            if (mmap != null) LastMetalDecals++;
            mat.SetFloat("_EnvIntensity", 1f);   // LIGHTING.env
            // scene.environment：materials.js environmentMap 的 PMREM（CPU 预过滤的 mip 链），按粗糙度取 lod；
            // 漫射项另用 32×16 的余弦加权 irradiance 探针（three 的 getIBLIrradiance）
            var env = PortEnvProbe.Texture;
            var irr = PortEnvProbe.Irradiance;
            if (env != null && irr != null)
            {
                mat.SetTexture("_EnvTex", env);
                mat.SetTexture("_EnvIrr", irr);
                mat.SetFloat("_EnvUse", 1f);
                mat.SetFloat("_EnvMips", PortEnvProbe.LevelCount);
            }
            mat.SetFloat("_VertexColor", spec.vertexColor ? 1 : 0);
            mat.SetFloat("_Glass", spec.glass ? 1 : 0);
            mat.SetFloat("_AlphaTest", spec.alphaTest);
            mat.SetFloat("_Roughness", spec.roughness);
            mat.SetFloat("_Emissive", spec.emissive);
            mat.SetFloat("_Metalness", spec.metalness);
            mat.SetFloat("_Lit", spec.lit ? 1 : 0);
            // LIGHTING.key.dir = [-5.2, -3.4, 10]（z-up）→ Unity 的 (x, 高, 行)；归一化在着色器里
            mat.SetVector("_KeyDir", new Vector4(-5.2f, 10f, -3.4f, 0f));
            mat.SetColor("_KeyColor", rig.keyColor);
            mat.SetFloat("_KeyIntensity", rig.keyIntensity);
            mat.SetColor("_HemiSky", rig.hemiSky);
            mat.SetColor("_HemiGround", rig.hemiGround);
            mat.SetFloat("_HemiIntensity", rig.hemiIntensity);
            mat.SetVector("_Focus", rig.focus);
            mat.SetFloat("_FocusDim", rig.focusDim);
            mat.SetFloat("_FocusSoft", 2.2f);   // focusUniforms.uFocusSoft
            mat.SetColor("_FogColor", rig.fogColor);
            mat.SetFloat("_FogNear", 17f);      // LIGHTING.fog.near
            mat.SetFloat("_FogFar", 36f);       // LIGHTING.fog.far
            return mat;
        }

        /// <summary>local-assets 里的一张贴图；key 为空返回 null。`repeat` 对应 JS 的世界坐标平铺。</summary>
        static Texture2D TextureOf(Dictionary<string, object> tables, string group, string key, bool repeat = false)
            => string.IsNullOrEmpty(key) || string.IsNullOrEmpty(group)
                ? null : PortAssets.Texture(PortAssets.LocalAsset(tables, group, key), repeat);

        /// <summary>
        /// JS `BoardScene.setFocus(rect)`：视野矩形（含端点格）外扩半格，按 `dim` 把矩形外的片元压暗
        /// （JS 的 `uFocusDim`，默认 1 = 不压暗）。返回是否找到棋盘 lit 材质。
        /// </summary>
        public static bool SetFocus(Transform boardRoot, int r0, int r1, int c0, int c1, float dim = 1f)
        {
            var lit = boardRoot != null ? boardRoot.GetComponent<PortBoardLit>() : null;
            if (lit == null) return false;
            lit.SetFocus(new Vector4(c0 - 0.5f, r0 - 0.5f, c1 + 0.5f, r1 + 0.5f), dim);
            return true;
        }

        /// <summary>
        /// 主题的天空球（`VfxBoardThemes` 的 `bgMesh` = [组, prefab 节点]）：读该组的 prefab 与节点网格，
        /// 按 `objToBoard` 换到棋盘坐标，再按「把整块棋盘包住」的比例放大（JS scene.js `_buildBackdrop`：
        /// `span = max(宽, 高, 30)`，`s = span * 2.2 / r0`），材质是主题背景图、只画背面（相机在球内）。
        /// 返回顶点数；主题没有 `bgMesh` 或资源缺失返回 0。
        /// </summary>
        public static int BuildThemeBackdrop(Dictionary<string, object> tables, string themeId,
            Dictionary<string, object> stage, Transform parent)
        {
            LastBackdropVerts = 0;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            if (!(KitShared.Get(theme, "bgMesh") is List<object> bgMesh) || bgMesh.Count < 2) return 0;
            if (!(bgMesh[0] is string group) || !(bgMesh[1] is string node)) return 0;
            var prefabUrl = PortAssets.LocalAsset(tables, group, "prefab");
            var prefabFile = PortAssets.FileOf(prefabUrl);
            if (prefabFile == null || !System.IO.File.Exists(prefabFile)) return 0;
            List<object> records;
            try { records = Json.Parse(System.IO.File.ReadAllText(prefabFile)) as List<object>; }
            catch { return 0; }
            if (records == null) return 0;
            Dictionary<string, object> rec = null;
            foreach (var raw in records)
                if (raw is Dictionary<string, object> d && (d.TryGetValue("name", out var nv) && nv as string == node))
                { rec = d; break; }
            if (rec == null || !(KitShared.Get(rec, "mesh") is string meshKey)) return 0;
            var objUrl = PortAssets.LocalAsset(tables, group, meshKey);
            var objFile = PortAssets.FileOf(objUrl);
            if (objFile == null || !System.IO.File.Exists(objFile)) return 0;
            var obj = VfxBoardObj.ParseObj(System.IO.File.ReadAllText(objFile));
            if (obj == null) return 0;
            var (bp, bn) = VfxBoardLayout.ObjToBoard(obj.position, obj.normal, 1);
            double r0 = 0;
            for (int i = 0; i + 2 < bp.Length; i += 3)
                r0 = Math.Max(r0, Math.Sqrt(bp[i] * bp[i] + bp[i + 1] * bp[i + 1] + bp[i + 2] * bp[i + 2]));
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            double span = Math.Max(Math.Max(C, R), 30);
            double s = r0 > 0 ? span * 2.2 / r0 : 1;
            double cx = (C - 1) / 2.0, cy = (R - 1) / 2.0;
            int vcount = bp.Length / 3;
            var verts = new Vector3[vcount];
            var normals = bn != null ? new Vector3[vcount] : null;
            for (int i = 0; i < vcount; i++)
            {
                double bx = cx + bp[i * 3] * s;
                double by = cy + bp[i * 3 + 1] * s;
                double bz = bp[i * 3 + 2] * s;
                verts[i] = new Vector3((float)bx, (float)bz, (float)by);
                if (normals != null)
                    normals[i] = new Vector3((float)bn[i * 3], (float)bn[i * 3 + 2], (float)bn[i * 3 + 1]);
            }
            var uvs = obj.uv != null ? new Vector2[vcount] : null;
            if (uvs != null)
                for (int i = 0; i < vcount; i++) uvs[i] = new Vector2(obj.uv[i * 2], obj.uv[i * 2 + 1]);
            var tris = new int[obj.index.Length];
            for (int i = 0; i + 2 < obj.index.Length; i += 3)
            {
                tris[i] = obj.index[i];
                tris[i + 1] = obj.index[i + 2];
                tris[i + 2] = obj.index[i + 1];
            }
            var mesh = new Mesh { name = "BgSphere3D" };
            mesh.indexFormat = obj.index32 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts;
            if (normals != null) mesh.normals = normals;
            if (uvs != null) mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var go = new GameObject("BgSphere3D");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // 主题背景球是 unlit 的（JS `unlitMaterial`：背景图 × BG_LEVEL），只画背面（相机在球内）。
            // 雾不作用在它身上：JS 的球半径（span × 2.2 ≈ 66）远在 fog far 之外，照字面会给整颗球涂成雾色；
            // 本工程保留主题底图，岛缘的融边由 `BuildThemeFade` 负责。
            var sh = Shader.Find("Port/BoardLit") ?? Shader.Find("Unlit/Texture");
            var mat = new Material(sh);
            if (sh != null && sh.name == "Port/BoardLit")
            {
                mat.SetFloat("_Lit", 0);
                mat.SetFloat("_Cull", 1);
                mat.SetFloat("_VertexColor", 0);
                mat.SetFloat("_FogFar", 1e9f);
                float bg = MoodBg(themeId);
                mat.SetColor("_Color", new Color(bg, bg, bg, 1f));
            }
            var tex = PortAssets.Texture(GroundUrl(tables, themeId));
            if (tex != null) mat.mainTexture = tex;
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            LastBackdropVerts = vcount;
            return vcount;
        }

        /// <summary>主题远景网格（`bgScene`）累计顶点数（冒烟断言用）。</summary>
        public static int LastBgSceneVerts { get; private set; }

        /// <summary>
        /// 主题的「地图场景背景」（board3d/load.js 的 `bgScene` + scene.js 的 `_buildBackground` 第二段）：
        /// prefab 里一个节点一件（按材质分），`objToBoard(scale)` 后按 `bgSceneRot` 转四分之一圈、平移到本图中心，
        /// 摆到棋盘下方 2 格；材质取主题图集的 D / Wood 贴图，纯 unlit、不投影不接收阴影。
        /// 返回顶点数；主题没有 `bgScene` 或资源缺失返回 0。
        /// </summary>
        public static int BuildBgScene(Dictionary<string, object> tables, string themeId,
            Dictionary<string, object> stage, Transform parent)
        {
            LastBgSceneVerts = 0;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            if (!(KitShared.Get(theme, "bgScene") is string group) || string.IsNullOrEmpty(group)) return 0;
            double s = KitShared.Num(KitShared.Get(theme, "bgSceneScale"), 1);
            int rot = (int)Math.Floor(KitShared.Num(KitShared.Get(theme, "bgSceneRot"), 0));
            var prefabFile = PortAssets.FileOf(PortAssets.LocalAsset(tables, group, "prefab"));
            if (prefabFile == null || !System.IO.File.Exists(prefabFile)) return 0;
            List<object> records;
            try { records = Json.Parse(System.IO.File.ReadAllText(prefabFile)) as List<object>; }
            catch { return 0; }
            if (records == null) return 0;

            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list
                ? list : new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            double cx = (C - 1) / 2.0, cy = (R - 1) / 2.0;
            double ang = rot * Math.PI / 2, ca = Math.Round(Math.Cos(ang)), sa = Math.Round(Math.Sin(ang));
            double cx0 = -3 * s, cy0 = -5 * s;
            double tx = cx - (cx0 * ca - cy0 * sa), ty = cy - (cx0 * sa + cy0 * ca);

            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            string dName = atlas != null ? KitShared.Get(atlas, "d") as string : null;
            string woodName = atlas != null && KitShared.Get(atlas, "wood") is List<object> wl && wl.Count > 0
                ? wl[0] as string : null;

            int total = 0;
            foreach (var raw in records)
            {
                if (!(raw is Dictionary<string, object> rec) || !(KitShared.Get(rec, "mesh") is string meshKey)) continue;
                var objFile = PortAssets.FileOf(PortAssets.LocalAsset(tables, group, meshKey));
                if (objFile == null || !System.IO.File.Exists(objFile)) continue;
                ObjMesh obj;
                try { obj = VfxBoardObj.ParseObj(System.IO.File.ReadAllText(objFile)); }
                catch { continue; }
                if (obj == null) continue;
                var (bp, bn) = VfxBoardLayout.ObjToBoard(obj.position, obj.normal, s);
                int vcount = bp.Length / 3;
                var verts = new Vector3[vcount];
                var normals = bn != null ? new Vector3[vcount] : null;
                for (int i = 0; i < vcount; i++)
                {
                    double bx = tx + bp[i * 3] * ca - bp[i * 3 + 1] * sa;
                    double by = ty + bp[i * 3] * sa + bp[i * 3 + 1] * ca;
                    double bz = -2 + bp[i * 3 + 2];
                    verts[i] = new Vector3((float)bx, (float)bz, (float)by);
                    if (normals != null)
                        normals[i] = new Vector3(
                            (float)(bn[i * 3] * ca - bn[i * 3 + 1] * sa),
                            (float)bn[i * 3 + 2],
                            (float)(bn[i * 3] * sa + bn[i * 3 + 1] * ca));
                }
                var uvs = obj.uv != null ? new Vector2[vcount] : null;
                if (uvs != null)
                    for (int i = 0; i < vcount; i++) uvs[i] = new Vector2(obj.uv[i * 2], obj.uv[i * 2 + 1]);
                var tris = new int[obj.index.Length];
                for (int i = 0; i + 2 < obj.index.Length; i += 3)
                {
                    tris[i] = obj.index[i];
                    tris[i + 1] = obj.index[i + 2];
                    tris[i + 2] = obj.index[i + 1];
                }
                var mesh = new Mesh { name = "BgScene3D_" + meshKey };
                mesh.indexFormat = obj.index32 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.vertices = verts;
                if (normals != null) mesh.normals = normals;
                if (uvs != null) mesh.uv = uvs;
                mesh.triangles = tris;
                mesh.RecalculateBounds();

                string matName = KitShared.Get(rec, "materials") is List<object> mats && mats.Count > 0
                    ? mats[0] as string : null;
                string texName = matName == "MT_SkyMirror_Wood" ? woodName : dName;
                var tex = texName != null ? PortAssets.Texture(PortAssets.LocalAsset(tables, "map/skymirror", texName)) : null;
                var sh = Shader.Find("Port/BoardLit") ?? Shader.Find("Unlit/Texture");
                var mat = new Material(sh);
                if (sh != null && sh.name == "Port/BoardLit")
                {
                    mat.SetFloat("_Lit", 0);
                    mat.SetFloat("_Cull", 0);
                    mat.SetFloat("_VertexColor", 0);
                    mat.SetFloat("_FogFar", 1e9f);
                    mat.SetColor("_Color", Color.white);
                }
                if (tex != null) mat.mainTexture = tex;

                var go = new GameObject("BgScene3D_" + meshKey);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().mesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                total += vcount;
            }
            LastBgSceneVerts = total;
            return total;
        }

        /// <summary>
        /// 岛缘渐隐（board3d/scene.js `_buildFade`，主题 `atlas.fade` / `fadeE`）：棋盘**下方**一张铺满整幅背景的四边形，
        /// 材质按径向蒙版把岛外压进雾色（`Port/BoardFade`），再叠一层灰白霭（JS 的 `fadeVeil`，0xb8c0c8 / 0.35）。
        /// 蒙版白心的半边长按岛的 1.5 倍取（夹在 20…背景半边长 × 0.95），所以铺得多大都不会把过渡推离岛缘。
        /// 返回两块四边形的顶点数；主题没有 `atlas.fade` 或贴图缺失返回 0。
        /// </summary>
        public static int BuildThemeFade(Dictionary<string, object> tables, string themeId,
            Dictionary<string, object> stage, Transform parent)
        {
            LastFadeVerts = 0;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var atlas = KitShared.Get(theme, "atlas") as Dictionary<string, object>;
            string mask = atlas != null ? KitShared.Get(atlas, "fade") as string : null;
            if (string.IsNullOrEmpty(mask)) return 0;
            string group = ThemeGroup(theme);
            var maskTex = PortAssets.Texture(PortAssets.LocalAsset(tables, group, mask));
            if (maskTex == null) return 0;
            string maskE = KitShared.Get(atlas, "fadeE") as string;
            var glowTex = !string.IsNullOrEmpty(maskE)
                ? PortAssets.Texture(PortAssets.LocalAsset(tables, group, maskE)) : null;

            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            float cx = (C - 1) * 0.5f, cz = (R - 1) * 0.5f;
            // `LIGHTING.bg`（43.16 格 × 3 份镜像）铺满整幅背景：半边长 = 21.58
            const float hx = 43.16f * 3f / 3f / 2f;
            float half = Mathf.Min(hx * 0.95f, Mathf.Max(20f, Mathf.Max(C - 1, R - 1) * 1.5f));
            var fog = MoodFog(themeId, out var fogColor) ? fogColor : Rgb(0x0c1114);

            int verts = AddFadeQuad(parent, "ThemeFade3D", cx, cz, hx, -7.95f, maskTex, glowTex, fog, 0.94f, 0.7f, half);
            // 灰白霭：同一块四边形再往上一层（棋盘会挡住它），颜色固定、不发光
            verts += AddFadeQuad(parent, "ThemeFadeVeil3D", cx, cz, hx, -7.93f, maskTex, null,
                Rgb(0xb8c0c8), 0.35f, 0f, half);
            LastFadeVerts = verts;
            return verts;
        }

        /// <summary>
        /// 主题要求下的实时飘雪（themes.js `snow`）：一层点精灵（1200 片），每帧下落 + 轻微横向摆动，落到脚下回到顶上。
        /// 轴向照 JS：世界是 z-up（x=列 / y=行 / z=高度），所以「下落」沿**行**轴、所在高度在 −14…−1（棋盘下面那层，
        /// 只有岛的外圈看得到）。下落与摆动在 `Port/BoardSnow` 的顶点着色器里按 `_TimeY` 算，CPU 每帧只喂时间。
        /// 返回雪花片数；主题没有 `snow` 时返回 0。
        /// </summary>
        public static int BuildThemeSnow(Dictionary<string, object> tables, string themeId,
            Dictionary<string, object> stage, Transform parent)
        {
            LastSnowFlakes = 0;
            LastSnow = null;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            if (!(KitShared.Get(theme, "snow") is bool snow) || !snow) return 0;
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            float cx = (C - 1) * 0.5f, cz = (R - 1) * 0.5f;

            const int N = 1200;
            var rng = new System.Random(20261115);
            var verts = new Vector3[N * 4];
            var uvs = new Vector2[N * 4];
            var uvs2 = new Vector2[N * 4];
            var tris = new int[N * 6];
            var corners = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            for (int i = 0; i < N; i++)
            {
                // JS：x ∈ [−16,16]、行轴 ∈ [−12,12]、高度 ∈ [−14,−1]（局部坐标，整层由 transform 跟着棋盘中心，
                // 与 `_stepSnow` 里 `s.pts.position.set(boardCenter[0], boardCenter[1], 0)` 一致）
                float x = (float)(-16 + rng.NextDouble() * 32);
                float row = (float)(-12 + rng.NextDouble() * 24);
                float up = (float)(-14 + rng.NextDouble() * 13);
                float speed = (float)(1.0 + rng.NextDouble() * 1.8);
                float phase = (float)(rng.NextDouble() * Math.PI * 2);
                int b = i * 4;
                for (int k = 0; k < 4; k++)
                {
                    verts[b + k] = new Vector3(x, up, row);
                    uvs[b + k] = corners[k];
                    uvs2[b + k] = new Vector2(speed, phase);
                }
                int t = i * 6;
                tris[t] = b; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
                tris[t + 3] = b; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
            }
            var mesh = new Mesh { name = "ThemeSnow3D" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.uv2 = uvs2;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var go = new GameObject("ThemeSnow3D");
            go.transform.SetParent(parent, false);
            // 整层跟着当前场地中心（JS `boardCenter` = bounds 中心；棋盘外圈的雪花也要包住棋盘）
            go.transform.localPosition = new Vector3(cx, 0f, cz);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Port/BoardSnow");
            if (sh == null) return 0;
            var mat = new Material(sh);
            mat.mainTexture = SoftDot();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var snowComp = go.AddComponent<PortThemeSnow>();
            snowComp.Bind(mat);
            LastSnow = snowComp;
            LastSnowFlakes = N;
            return N;
        }

        static Texture2D _softDot;

        /// <summary>一张 32×32 的径向软点（JS `softTexture(T, 32)`：径向渐变 1 → 0 的**线性**透明度）。</summary>
        static Texture2D SoftDot()
        {
            if (_softDot != null) return _softDot;
            const int S = 32;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = (y + 0.5f) / S * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    byte a = (byte)Mathf.RoundToInt(d * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "softdot";
            _softDot = tex;
            return tex;
        }

        /// <summary>一块渐隐四边形（朝上、铺满 ±`hx`）。返回顶点数。</summary>
        static int AddFadeQuad(Transform parent, string name, float cx, float cz, float hx, float y,
            Texture mask, Texture glow, Color color, float strength, float g, float half)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(cx - hx, y, cz - hx), new Vector3(cx + hx, y, cz - hx),
                new Vector3(cx + hx, y, cz + hx), new Vector3(cx - hx, y, cz + hx),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };   // 法线朝上（从 +y 看）
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Port/BoardFade");
            if (sh == null) return 0;
            var mat = new Material(sh);
            mat.mainTexture = mask;
            mat.SetColor("_Color", color);
            mat.SetFloat("_Strength", strength);
            mat.SetFloat("_Glow", g);
            mat.SetVector("_Center", new Vector4(cx, cz, 0, 0));
            mat.SetFloat("_Half", half);
            if (glow != null) mat.SetTexture("_GlowTex", glow);
            mr.sharedMaterial = mat;
            return 4;
        }

        /// <summary>
        /// 主题背景图的 URL：`VfxBoardThemes` 里 `bg` = [local-assets group, key]
        /// （autochess → `TX_autochessi_BG`、skymirror → `TX_SkyMirror_background`、suilingcave → `TX_SuilingCave_BG`）。
        /// 未知主题回退到默认主题；资源表缺失返回 null。
        /// </summary>
        public static string GroundUrl(Dictionary<string, object> tables, string themeId)
        {
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var bg = KitShared.Get(theme, "bg") as List<object>;
            if (bg == null || bg.Count < 2 || !(bg[0] is string group) || !(bg[1] is string key)) return null;
            return PortAssets.LocalAsset(tables, group, key);
        }

        /// <summary>
        /// 远景地面（scene.js `_buildBackground` 的共享平面；官方场景 / 主题背景球在场时不画）：官方 `pPlane1` 的
        /// 100×100 平面按 `LIGHTING.bg.size / 100` 缩放，铺在高度 −8、边长再按 `bgScale`（`tiles` × 地图放大量）
        /// 扩大，中心在场地中心；UV 同样放大后由镜像重复（three `MirroredRepeatWrapping`）铺成 N×N 块。
        /// 材质是 `unlitMaterial(BG, BG_LEVEL)`：主题 `bg` 图 × `MoodBg`，吃线性雾（near 17 / far 36）。
        /// 返回顶点数（没有 BG 图时为 0）。
        /// </summary>
        public static int BuildBackground(Dictionary<string, object> tables, Dictionary<string, object> stage,
            Transform parent, string themeId)
        {
            LastBackgroundVerts = 0;
            LastBackgroundScale = 0f;
            var rows = stage != null && stage.TryGetValue("rows", out var rv) && rv is List<object> list ? list : new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            float cx = (C - 1) * 0.5f, cz = (R - 1) * 0.5f;
            // scene.js 518：地图比官方窗口大时背景也等比放大
            float bgScale = 3f * Mathf.Max(1f, Mathf.Max(R / 19f, C / 21f));
            const float BG_SIZE = 43.16f, BG_Z = -8f;
            var tex = PortAssets.Texture(GroundUrl(tables, themeId));
            if (tex == null) return 0;
            // three 的 MirroredRepeatWrapping：UV 超出 0…1 后每个整数格镜像一次
            tex.wrapMode = TextureWrapMode.Mirror;
            var obj = LocalObj(tables, "mesh/s_background_common", "pPlane1");
            Vector3[] verts;
            Vector2[] uvs;
            int[] tris;
            if (obj != null && obj.position != null && obj.position.Length >= 9 && obj.index != null && obj.index.Length >= 3)
            {
                var (bp, _) = VfxBoardLayout.ObjToBoard(obj.position, obj.normal, BG_SIZE / 100.0);
                int n = bp.Length / 3;
                verts = new Vector3[n];
                uvs = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    verts[i] = new Vector3(cx + bp[i * 3] * bgScale, BG_Z, cz + bp[i * 3 + 1] * bgScale);
                    float u = obj.uv != null ? obj.uv[i * 2] : 0f, v = obj.uv != null ? obj.uv[i * 2 + 1] : 0f;
                    uvs[i] = new Vector2(0.5f + (u - 0.5f) * bgScale, 0.5f + (v - 0.5f) * bgScale);
                }
                tris = new int[obj.index.Length];
                for (int i = 0; i + 2 < obj.index.Length; i += 3)
                {
                    tris[i] = obj.index[i];
                    tris[i + 1] = obj.index[i + 2];
                    tris[i + 2] = obj.index[i + 1];
                }
            }
            else
            {
                float h = BG_SIZE * bgScale * 0.5f;
                verts = new[]
                {
                    new Vector3(cx - h, BG_Z, cz - h), new Vector3(cx + h, BG_Z, cz - h),
                    new Vector3(cx + h, BG_Z, cz + h), new Vector3(cx - h, BG_Z, cz + h),
                };
                uvs = new[] { new Vector2(0, 0), new Vector2(bgScale, 0), new Vector2(bgScale, bgScale), new Vector2(0, bgScale) };
                tris = new[] { 0, 2, 1, 0, 3, 2 };   // 法线朝上（从 +y 看）
            }
            var mesh = new Mesh { name = "Background3D" };
            if (verts.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var go = new GameObject("Background3D");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Port/BoardLit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            mat.mainTexture = tex;
            if (sh != null && sh.name == "Port/BoardLit")
            {
                mat.SetFloat("_Lit", 0);
                mat.SetFloat("_VertexColor", 0);
                mat.SetFloat("_Cull", 0);
                float bg = MoodBg(themeId);
                mat.SetColor("_Color", new Color(bg, bg, bg, 1f));
                // 线性雾的雾色跟主题走（scene.js 的 `FOG_COLOR = MOOD?.fog ?? LIGHTING.fog.color`；
                // 此前这里没写 `_FogColor`，岁陵主题的远景地面会淡进默认主题的雾色）
                mat.SetColor("_FogColor", MoodFog(themeId, out var fogColor) ? fogColor : Rgb(0x0c1114));
                mat.SetFloat("_FogNear", 17f);
                mat.SetFloat("_FogFar", 36f);
            }
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            LastBackgroundVerts = verts.Length;
            LastBackgroundScale = bgScale;
            return verts.Length;
        }

        /// <summary>一格的某一侧（S=+row / N=−row / E=+col / W=−col）在需要时补一面墙；返回 1/0。</summary>
        static int AddWall(List<Vector3> verts, List<Color> colors, List<int> tris, Stronghold.Sim.Grid grid,
            int r, int c, char dir, float h, Color top)
        {
            int nr = r, nc = c;
            if (dir == 'S') nr++; else if (dir == 'N') nr--; else if (dir == 'E') nc++; else nc--;
            var nb = grid.Tile(nr, nc);
            float y0 = nb == null ? -0.75f : (float)Style.GlyphHeight(nb.glyph);
            if (h <= y0 + 1e-4f) return 0;
            float a = 0.48f;
            float x0, z0, x1, z1;
            if (dir == 'S') { x0 = c - a; z0 = r + a; x1 = c + a; z1 = r + a; }
            else if (dir == 'N') { x0 = c + a; z0 = r - a; x1 = c - a; z1 = r - a; }
            else if (dir == 'E') { x0 = c + a; z0 = r - a; x1 = c + a; z1 = r + a; }
            else { x0 = c - a; z0 = r + a; x1 = c - a; z1 = r - a; }
            var col = new Color(top.r * 0.62f, top.g * 0.62f, top.b * 0.62f);
            int i0 = verts.Count;
            verts.Add(new Vector3(x0, y0, z0));
            verts.Add(new Vector3(x1, y0, z1));
            verts.Add(new Vector3(x1, h, z1));
            verts.Add(new Vector3(x0, h, z0));
            for (int k = 0; k < 4; k++) colors.Add(col);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
            return 1;
        }

        /// <summary>
        /// 准备阶段左侧 pen 的敌人预览：把 spec 的 spawns 聚合成敌人组，用移植的 `UiEnemies.GroupEnemies` +
        /// `PenPlacement`（`VfxPen.LayoutPen`）算出每个预览棋子的格子，画成半透明小方块。
        /// </summary>
        public static int BuildPenPreview(Dictionary<string, object> stage, object spawns,
            Func<string, Dictionary<string, object>> getEnemy, Transform parent)
        {
            if (!(spawns is List<object> spawnList) || spawnList.Count == 0 || stage == null) return 0;
            var entries = new List<object>();
            foreach (var raw in spawnList)
            {
                if (!(raw is Dictionary<string, object> s)) continue;
                // spec 里的出怪条目既有 `enemyKey`（SpawnsFromTemplate）也有 `key`（手写 spec）
                var key = Get(s, "enemyKey") as string ?? Get(s, "key") as string;
                if (string.IsNullOrEmpty(key)) continue;
                entries.Add(KitShared.M("enemyKey", key, "tag", null, "count", 1.0));
            }
            if (entries.Count == 0) return 0;
            var grouped = UiEnemies.GroupEnemies(entries, getEnemy);
            var placed = UiEnemies.PenPlacement(grouped, KitShared.M("stage", stage));
            var rows = Get(stage, "rows") as List<object> ?? new List<object>();
            int R = rows.Count > 0 ? rows.Count : 19;
            int C = rows.Count > 0 && rows[0] is string first ? first.Length : Constants.COLS;
            var grid = new Stronghold.Sim.Grid(stage, 0, R - 1, 0, C - 1);
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            int n = 0;
            foreach (var raw in placed)
            {
                if (!(raw is Dictionary<string, object> p)) continue;
                int r = (int)Math.Round(KitShared.Num(Get(p, "row"), 0));
                int c = (int)Math.Round(KitShared.Num(Get(p, "col"), 0));
                var tile = grid.Tile(r, c);
                float h = tile != null ? (float)Style.GlyphHeight(tile.glyph) : 0f;
                Color col;
                if (Json.Truthy(Get(p, "boss"))) col = new Color(0.92f, 0.32f, 0.32f, 0.85f);
                else if (Json.Truthy(Get(p, "elite"))) col = new Color(0.95f, 0.68f, 0.25f, 0.85f);
                else if (Json.Truthy(Get(p, "fly"))) col = new Color(0.35f, 0.80f, 0.95f, 0.85f);
                else col = new Color(0.72f, 0.48f, 0.92f, 0.85f);
                AddQuad(verts, colors, tris, c, r, h + 0.04f, 0.20f, col);
                n++;
            }
            MeshObject("PenPreview3D", parent, verts, colors, tris, "Stronghold/VertexColorBlend", "Sprites/Default");
            return n;
        }

        /// <summary>最近一次画的高亮格填充色 / 棱线色 / 顶点数（冒烟断言用）。</summary>
        public static Color LastOverlayColor { get; private set; }
        public static Color LastOverlayLineColor { get; private set; }
        public static int LastOverlayVerts { get; private set; }

        /// <summary>
        /// 选中单位 / 打开的详情卡片的攻击范围（`screens/game/marks.js` 的 `SEL_RANGE`：0xff9c33、fill 0.30、
        /// line 0.95、组 `selRange`）；每格一块内缩 0.05 的半透明面 + 一圈描边（`_drawHighlights` 的 lineStyle）。
        /// 返回格数。
        /// </summary>
        public static int BuildRangePreview(List<object> cells, Func<int, int, float> heightAt, Transform parent,
            Camera cam = null, int viewHeight = 0)
            => BuildTileOverlay("RangePreview3D", cells, heightAt, parent,
                0xff9c33, 0.30f, 0.95f, 0.028f, cam, viewHeight);

        /// <summary>
        /// 朝向轮盘 / 拖拽落子时旋转后的攻击范围（`ui/facingWheel.js` 的 `FACING_STYLE`：0xff9c33、fill 0.36、
        /// line 1.0、组 `facing`）。准备阶段跟着手牌 + 悬停格画。
        /// </summary>
        public static int BuildFacingPreview(List<object> cells, Func<int, int, float> heightAt, Transform parent,
            Camera cam = null, int viewHeight = 0)
            => BuildTileOverlay("FacingPreview3D", cells, heightAt, parent,
                0xff9c33, 0.36f, 1.0f, 0.028f, cam, viewHeight);

        /// <summary>准备阶段：当前手牌干员的合法部署格（`HL_STYLES.legal`：0x3ce08c、fill 0.26、line 0.9）。</summary>
        public static int BuildDeployHighlight(List<object> cells, Func<int, int, float> heightAt, Transform parent,
            Camera cam = null, int viewHeight = 0)
            => BuildTileOverlay("DeployHighlight3D", cells, heightAt, parent,
                0x3ce08c, 0.26f, 0.90f, 0.026f, cam, viewHeight);

        static int BuildTileOverlay(string name, List<object> cells, Func<int, int, float> heightAt,
            Transform parent, int rgb, float fillA, float lineA, float lift, Camera cam = null, int viewHeight = 0)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var fill = Rgb(rgb);
            fill.a = fillA;
            var line = Rgb(rgb);
            line.a = lineA;
            float pxScale = cam != null && viewHeight > 0
                ? (float)viewHeight / Mathf.Max(1, cam.pixelHeight) : 1f;
            const float inset = 0.05f;
            int n = 0;
            foreach (var raw in cells ?? new List<object>())
            {
                if (!(raw is List<object> rc) || rc.Count < 2 || !(rc[0] is double) || !(rc[1] is double)) continue;
                int r = (int)Math.Round((double)rc[0]), c = (int)Math.Round((double)rc[1]);
                float y = heightAt(r, c) + lift;
                AddQuad(verts, colors, tris, c, r, y, 0.5f - inset, fill);
                // 描边：`lw = max(1.5, s·0.035)` px，换算回格后取半宽；抬高 4mm 避免与填充面 z-fighting
                float s = cam != null ? OverlayPixelsPerTile(cam, c, r, y) * pxScale : 50f;
                float half = Mathf.Max(1.5f, s * 0.035f) / Mathf.Max(1f, s) * 0.5f;
                float x0 = c - 0.5f + inset, x1 = c + 0.5f - inset;
                float z0 = r - 0.5f + inset, z1 = r + 0.5f - inset;
                float ly = y + 0.004f;
                AddOverlayQuad(verts, colors, tris,
                    new Vector3(x0, ly, z0 - half), new Vector3(x1, ly, z0 - half),
                    new Vector3(x1, ly, z0 + half), new Vector3(x0, ly, z0 + half), line);
                AddOverlayQuad(verts, colors, tris,
                    new Vector3(x0, ly, z1 - half), new Vector3(x1, ly, z1 - half),
                    new Vector3(x1, ly, z1 + half), new Vector3(x0, ly, z1 + half), line);
                AddOverlayQuad(verts, colors, tris,
                    new Vector3(x0 - half, ly, z0), new Vector3(x0 + half, ly, z0),
                    new Vector3(x0 + half, ly, z1), new Vector3(x0 - half, ly, z1), line);
                AddOverlayQuad(verts, colors, tris,
                    new Vector3(x1 - half, ly, z0), new Vector3(x1 + half, ly, z0),
                    new Vector3(x1 + half, ly, z1), new Vector3(x1 - half, ly, z1), line);
                n++;
            }
            LastOverlayColor = fill;
            LastOverlayLineColor = line;
            LastOverlayVerts = verts.Count;
            MeshObject(name, parent, verts, colors, tris, "Stronghold/VertexColorBlend", "Sprites/Default");
            return n;
        }

        /// <summary>该点在画面上每格占多少像素（高亮描边用；与线框盒里的同名计算一致）。</summary>
        static float OverlayPixelsPerTile(Camera cam, float c, float r, float z)
        {
            var p0 = cam.WorldToScreenPoint(new Vector3(c, z, r));
            var p1 = cam.WorldToScreenPoint(new Vector3(c + 1f, z, r));
            return Vector2.Distance(new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y));
        }

        /// <summary>
        /// 该位置在画面上每格占多少像素（`cam.scaleAt(c, r, z)`）：高亮描边与 HUD 的 1px 换算共用。
        /// `viewHeight` 给了就按设计视口高度归一（与 JS 的 CSS 像素一致）。
        /// </summary>
        public static float PixelsPerTile(Camera cam, float c, float r, float z, int viewHeight = 0)
        {
            if (cam == null) return 50f;
            float s = OverlayPixelsPerTile(cam, c, r, z);
            if (viewHeight > 0 && cam.pixelHeight > 0) s *= (float)viewHeight / cam.pixelHeight;
            return s;
        }

        /// <summary>任意四点四边形（逆时针，与棋盘 / 线框盒的顶点序一致）。</summary>
        static void AddOverlayQuad(List<Vector3> vs, List<Color> cs, List<int> ts,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            int i = vs.Count;
            vs.Add(a); vs.Add(b); vs.Add(c); vs.Add(d);
            cs.Add(col); cs.Add(col); cs.Add(col); cs.Add(col);
            ts.Add(i); ts.Add(i + 1); ts.Add(i + 2);
            ts.Add(i); ts.Add(i + 2); ts.Add(i + 3);
        }

        static object Get(object o, string k)
            => o is Dictionary<string, object> d && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>路线小点 + 可部署格（半透明）。返回 (pathTiles, deployTiles)。</summary>
        public static (int paths, int deploys) BuildOverlays(Dictionary<string, object> stage, Transform parent)
        {
            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var seen = new HashSet<long>();
            int paths = 0;
            if (stage != null && stage.TryGetValue("groundPaths", out var pv) && pv is Dictionary<string, object> ground)
                foreach (var kv in ground)
                {
                    if (!(kv.Value is List<object> poly)) continue;
                    foreach (var pt in poly)
                    {
                        if (!(pt is List<object> rc) || rc.Count < 2 || !(rc[0] is double) || !(rc[1] is double)) continue;
                        int r = (int)Math.Round((double)rc[0]), c = (int)Math.Round((double)rc[1]);
                        if (!seen.Add((long)r * 100 + c)) continue;
                        AddQuad(verts, colors, tris, c, r, 0.02f, 0.08f, new Color(0.36f, 0.62f, 0.80f, 0.55f));
                        paths++;
                    }
                }
            int deploys = 0;
            var seen2 = new HashSet<long>();
            if (stage != null && stage.TryGetValue("deployTiles", out var dv) && dv != null)
            {
                var pairs = new List<object>();
                CollectPairs(dv, pairs, 0);
                foreach (var p in pairs)
                {
                    var rc = (List<object>)p;
                    int r = (int)Math.Round((double)rc[0]), c = (int)Math.Round((double)rc[1]);
                    if (!seen2.Add((long)r * 100 + c)) continue;
                    AddQuad(verts, colors, tris, c, r, 0.03f, 0.41f, new Color(0.30f, 0.52f, 0.85f, 0.18f));
                    deploys++;
                }
            }
            MeshObject("Overlays3D", parent, verts, colors, tris, "Stronghold/VertexColorBlend", "Sprites/Default");
            return (paths, deploys);
        }

        /// <summary>棋子之外的棋盘内容（水域 / 地形 / 门 / 光带 / 装置 / 摆件）的绘制数量（冒烟断言用）。</summary>
        public sealed class ExtraCounts
        {
            public int terrain, gates, devices, edges, decor, anim, boxes;
        }

        /// <summary>
        /// 用移植后的 `VfxBoardLayout.BuildBoard` 的分类结果画地形覆盖、门与装置（几何体本身仍由本文件的方格 mesh 负责）。
        /// 地形是 JS `scene.js._buildTerrain` 的四套动画材质（见 `BuildTerrain`）。返回画出的数量。
        /// </summary>
        public static ExtraCounts BuildExtras(Dictionary<string, object> stage, Dictionary<string, object> tables,
            Transform parent, Stronghold.Sim.Rect battleRect = null, string themeId = null)
        {
            var counts = new ExtraCounts();
            LastAnim = null;
            LastBoxes = null;
            if (stage == null) return counts;
            var build = VfxBoardLayout.BuildBoard(stage);
            var grid = build.grid;
            float H(int r, int c)
                => r < 0 || r >= grid.Count || c < 0 || c >= grid[r].Count || grid[r][c] == null
                    ? 0f : (float)grid[r][c].h;

            // 地形（水 / 沼泽 / 毒雾 / 感染）：JS 的四套动画材质；官方场景不再叠活性源石（`!this.official`）
            bool officialScene = PortScenePack.Exists(KitShared.Get(stage, "id") as string);
            counts.terrain = BuildTerrain(build, tables, parent, officialScene);

            // 门：官方 prefab 网格 + `Port/BoardGate`（起点红 / 终点蓝，2 秒脉冲）；资源缺失时退回色块
            counts.gates = build.gates.Count;
            LastGateVerts = BuildGates(build, tables, parent);
            if (LastGateVerts == 0)
            {
                var gv = new List<Vector3>(); var gc = new List<Color>(); var gt = new List<int>();
                foreach (var g in build.gates)
                {
                    var col = g.kind == "end" ? new Color(0.85f, 0.32f, 0.32f) : new Color(0.32f, 0.80f, 0.46f);
                    AddBox(gv, gc, gt, g.c, g.r, 0.8f, H(g.r, g.c) + 0.01f, 0.10f, col);
                }
                MeshObject("Gates3D", parent, gv, gc, gt, "Stronghold/VertexColor", "Sprites/Default");
            }

            // 场边青色光带（glowMaterial + dashTexture）
            counts.edges = BuildEdges(build, parent);

            // 装置：官方模型（箱子 / 炮台 / 土堆 / 灌木的盒、吹风的官方网格、射击台）
            counts.devices = build.devices.Count;
            LastDeviceVerts = BuildDevices(build, tables, parent, null, battleRect, KitShared.Get(stage, "id") as string);
            if (LastDeviceVerts == 0)
            {
                // 资源缺失时的色块回退
                var dv = new List<Vector3>(); var dc = new List<Color>(); var dt = new List<int>();
                foreach (var d in build.devices)
                {
                    float h = (float)VfxBoardLayout.DeviceH(d.kind);
                    AddBox(dv, dc, dt, d.c, d.r, 0.88f, H(d.r, d.c), Math.Max(0.06f, h), DeviceColor(d.kind));
                }
                MeshObject("Devices3D", parent, dv, dc, dt, "Stronghold/VertexColor", "Sprites/Default");
            }
            // 地块动画精灵（tiles.js `_buildAnim`：烟雾 / 海面 / 感染 / 沼泽 / 传送 / 门 / 终点的贴地光斑）
            counts.anim = BuildAnim(build, parent);

            // 门 / 终点格的线框盒（tiles.js `_buildBoxes` + `drawWireBox`）
            counts.boxes = BuildBoxes(build, parent);

            // 编辑器手摆摆件（stage.decor）
            counts.decor = BuildDecor(stage, tables, parent, themeId);
            return counts;
        }

        /// <summary>
        /// 地块动画精灵（tiles.js `_buildAnim` + `update`）：按 glyph 给每格挂 1–2 枚 fxAtlas 精灵
        /// （g 烟雾 ×2 / d 海面 / i 感染 / m 沼泽 ×2 / I·O 传送 / S 门 / E 终点），
        /// 相位与偏移取 `rng(4242)`；位置 / 尺寸 / 透明度在 `PortBoardAnim.SetTime` 里按屏幕像素换算。
        /// </summary>
        /// <summary>门 / 终点格的线框盒层（tiles.js `_buildBoxes`：只收 S / E 格）。</summary>
        static int BuildBoxes(BoardBuild build, Transform parent)
        {
            if (build?.grid == null) return 0;
            var go = new GameObject("BoardBoxes");
            go.transform.SetParent(parent, false);
            var boxes = go.AddComponent<PortBoardBoxes>();
            int n = boxes.Init(build);
            if (n == 0) { UnityEngine.Object.Destroy(go); return 0; }
            LastBoxes = boxes;
            return n;
        }

        static int BuildAnim(BoardBuild build, Transform parent)
        {
            if (build?.grid == null) return 0;
            var go = new GameObject("BoardAnim");
            go.transform.SetParent(parent, false);
            var anim = go.AddComponent<PortBoardAnim>();
            int n = anim.Init(build);
            if (n == 0) { UnityEngine.Object.Destroy(go); return 0; }
            LastAnim = anim;
            return n;
        }

        public static int BuildTerrain(Dictionary<string, object> stage, Dictionary<string, object> tables, Transform parent,
            bool officialScene = false)
        {
            // 官方场景在场时，JS 把场景的水面记录套到棋盘自己的水面材质上（applyWaterMaterial）
            var doc = officialScene ? PortScenePack.Load(KitShared.Get(stage, "id") as string)?.doc : null;
            return BuildTerrain(VfxBoardLayout.BuildBoard(stage), tables, parent, officialScene, doc);
        }

        /// <summary>
        /// 地形覆盖层（JS `scene.js._buildTerrain` + materials.js 的四套 ShaderMaterial）：
        /// 水面（z = −0.035 的整格四边形）、沼泽（0.006，内缩 0.02）、活性源石（0.007，内缩 0.02）、
        /// 毒雾（每格两张交叉竖卡，0.02…0.97）。返回覆盖的格数；没有资源 / 着色器时返回 0。
        /// 高度是 JS 的**绝对** z（下沉盆地 'd' 的底在 −0.14，水面在它上面一点），不是地块顶面 + 偏移。
        /// `officialScene` 为真时**不画活性源石**（JS 的 `!this.official`：官方场景自己带那块地板，再叠一层只是重复）。
        /// </summary>
        public static int BuildTerrain(BoardBuild build, Dictionary<string, object> tables, Transform parent,
            bool officialScene = false, Dictionary<string, object> sceneDoc = null)
        {
            LastTerrainTiles = 0;
            LastTerrain = null;
            if (build?.terrain == null || !Directory.Exists(PortAssets.Root)) return 0;
            var sh = Shader.Find("Port/BoardTerrain");
            if (sh == null) return 0;
            var flow = parent.GetComponent<PortTerrainFlow>();
            if (flow == null) flow = parent.gameObject.AddComponent<PortTerrainFlow>();
            flow.Materials.Clear();
            var lit = parent.GetComponent<PortBoardLit>();
            var focus = lit != null ? lit.Focus : new Vector4(-50f, -50f, 70f, 70f);
            float focusDim = lit != null ? lit.FocusDim : 1f;

            var noise = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/water", "T_noise_clouds_01"), true);
            var waterN = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/water", "[ucp]TX_water_normal"), true);
            var caustics = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/water", "TX_Caustics256"), true);

            int tiles = 0;
            var sceneWater = sceneDoc != null ? PortScenePack.WaterInfo(sceneDoc) : null;
            tiles += TerrainLayer("TerrainWater3D", build.terrain, "water", 1, -0.035f, 0f, false,
                sh, noise, waterN, caustics, focus, focusDim, flow, lit, parent, sceneWater);
            tiles += TerrainLayer("TerrainMire3D", build.terrain, "mire", 2, 0.006f, 0.02f, false,
                sh, noise, waterN, caustics, focus, focusDim, flow, lit, parent);
            if (!officialScene)
                tiles += TerrainLayer("TerrainInfection3D", build.terrain, "infection", 3, 0.007f, 0.02f, false,
                    sh, noise, waterN, caustics, focus, focusDim, flow, lit, parent);
            tiles += TerrainLayer("TerrainSmog3D", build.terrain, "smog", 4, 0.02f, 0f, true,
                sh, noise, waterN, caustics, focus, focusDim, flow, lit, parent);
            LastTerrainTiles = tiles;
            LastTerrain = tiles > 0 ? flow : null;
            return tiles;
        }

        /// <summary>一种地形覆盖层 → 一块网格 + 一个 `Port/BoardTerrain` 材质；返回格数。</summary>
        static int TerrainLayer(string name, Dictionary<string, List<List<int>>> terrain, string key, int kind,
            float z, float inset, bool cards, Shader sh, Texture2D noise, Texture2D waterN, Texture2D caustics,
            Vector4 focus, float focusDim, PortTerrainFlow flow, PortBoardLit lit, Transform parent,
            Dictionary<string, object> sceneWater = null)
        {
            if (!terrain.TryGetValue(key, out var tiles) || tiles == null || tiles.Count == 0) return 0;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int n = 0;
            foreach (var rc in tiles)
            {
                if (rc == null || rc.Count < 2) continue;
                int r = rc[0], c = rc[1];
                if (cards)
                {
                    // 两张交叉的竖卡：方向 (1,0) 与 (0.7,0.7)，高 0.95、半宽 0.55
                    var dirs = new[] { new Vector2(1f, 0f), new Vector2(0.7f, 0.7f) };
                    foreach (var d in dirs)
                    {
                        const float h = 0.95f, w = 0.55f;
                        int b = verts.Count;
                        verts.Add(new Vector3(c - d.x * w, z, r - d.y * w));
                        verts.Add(new Vector3(c + d.x * w, z, r + d.y * w));
                        verts.Add(new Vector3(c + d.x * w, z + h, r + d.y * w));
                        verts.Add(new Vector3(c - d.x * w, z + h, r - d.y * w));
                        uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                        uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                        tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                        tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                    }
                }
                else
                {
                    float a = 0.5f - inset;
                    int b = verts.Count;
                    verts.Add(new Vector3(c - a, z, r - a));
                    verts.Add(new Vector3(c + a, z, r - a));
                    verts.Add(new Vector3(c + a, z, r + a));
                    verts.Add(new Vector3(c - a, z, r + a));
                    uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                    uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                }
                n++;
            }
            if (verts.Count == 0) return 0;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(sh);
            mat.SetFloat("_Kind", kind);
            if (noise != null) mat.SetTexture("_NoiseTex", noise);
            if (waterN != null) mat.SetTexture("_WaterN", waterN);
            if (caustics != null) mat.SetTexture("_Caustics", caustics);
            mat.SetVector("_Focus", focus);
            mat.SetFloat("_FocusDim", focusDim);
            // 官方场景的水面记录套到棋盘自己的水面上（JS `applyWaterMaterial(this.mat.water, sceneWaterInfo(doc))`）
            if (kind == 1 && sceneWater != null) ApplySceneWaterParams(mat, sceneWater);
            mr.sharedMaterial = mat;
            flow.Materials.Add(mat);
            if (lit != null) lit.Materials.Add(mat);
            return n;
        }

        /// <summary>门的 `_TintColor.a` 曲线（scene.js `gatePulse`）：2 秒一个来回，两端 [from, mid] 之间 smoothstep。</summary>
        public static float GatePulse(float t, float from, float mid)
        {
            float u = t % 2f;
            if (u < 0) u += 2f;
            float x = u < 1f ? u : 2f - u;
            return from + (mid - from) * x * x * (3f - 2f * x);
        }

        /// <summary>门 / 终点盒的一段几何（合并用）。</summary>
        sealed class GateGeom
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();
        }

        static readonly Dictionary<string, ObjMesh> GateObjCache =
            new Dictionary<string, ObjMesh>(StringComparer.Ordinal);

        /// <summary>
        /// 起点 / 终点盒（scene.js `_buildGates` + materials.js `gateMaterial`）：`map/fx` prefab 的官方网格
        /// （Start_down / Start_up / Start_back / Start_down1 / Start_up1），每格按 `objToBoard(0.01)` + `rot=2`
        /// 的 90° 圈放在 `z + 0.503`。起点三个部件 additive 红 (1,0,0)、终点 down additive 蓝 (0,0.0897,1)、
        /// 终点 up alphaBlend 白 (1,1,1)；`_Alpha` 由 `PortGatePulse` 按 2 秒曲线喂。
        /// 返回顶点数；资源或着色器缺失返回 0（调用方退回色块）。
        /// </summary>
        public static int BuildGates(BoardBuild build, Dictionary<string, object> tables, Transform parent)
        {
            LastGateVerts = 0;
            LastGatePulse = null;
            if (build?.gates == null || build.gates.Count == 0) return 0;
            var sh = Shader.Find("Port/BoardGate");
            if (sh == null) return 0;
            var prefabFile = PortAssets.FileOf(PortAssets.LocalAsset(tables, "map/fx", "prefab"));
            if (prefabFile == null || !System.IO.File.Exists(prefabFile)) return 0;
            List<object> prefab;
            try { prefab = Json.Parse(System.IO.File.ReadAllText(prefabFile)) as List<object>; }
            catch { return 0; }
            if (prefab == null) return 0;
            var tex = PortAssets.Texture(PortAssets.LocalAsset(tables, "map/fx", "[opt]merged_textures"));
            if (tex == null) return 0;

            var parts = new Dictionary<string, ObjMesh>(StringComparer.Ordinal)
            {
                ["startDown"] = GatePart(tables, prefab, "Start_down"),
                ["startUp"] = GatePart(tables, prefab, "Start_up"),
                ["startBack"] = GatePart(tables, prefab, "Start_back"),
                ["endDown"] = GatePart(tables, prefab, "Start_down1"),
                ["endUp"] = GatePart(tables, prefab, "Start_up1"),
            };
            var startAdd = new GateGeom();
            var endAdd = new GateGeom();
            var endAb = new GateGeom();
            foreach (var g in build.gates)
            {
                float x = g.c, y = g.r, z = (float)g.z + 0.5f + 0.003f;
                if (g.kind == "start")
                {
                    AppendGate(startAdd, parts["startDown"], x, y, z);
                    AppendGate(startAdd, parts["startUp"], x, y, z);
                    AppendGate(startAdd, parts["startBack"], x, y, z);
                }
                else
                {
                    AppendGate(endAdd, parts["endDown"], x, y, z);
                    AppendGate(endAb, parts["endUp"], x, y, z);
                }
            }

            var pulse = parent.GetComponent<PortGatePulse>();
            if (pulse == null) pulse = parent.gameObject.AddComponent<PortGatePulse>();
            pulse.Clear();
            // GATE_TINT：起点红 alpha 0.134→0.229；终点蓝 0.16→0.097；终点 AlphaBlend 恒 1
            int verts = 0;
            verts += EmitGate("GateStart3D", startAdd, sh, tex, parent, pulse, true,
                new Color(1f, 0f, 0f), 0.134f, 0.229f, false);
            verts += EmitGate("GateEndAdd3D", endAdd, sh, tex, parent, pulse, true,
                new Color(0f, 0.0897f, 1f), 0.16f, 0.097f, true);
            verts += EmitGate("GateEndBlend3D", endAb, sh, tex, parent, pulse, false,
                Color.white, 1f, 1f, true);
            LastGateVerts = verts;
            LastGatePulse = verts > 0 ? pulse : null;
            return verts;
        }

        /// <summary>prefab 节点 → 该节点的 OBJ 网格（按 mesh key 缓存）。</summary>
        static ObjMesh GatePart(Dictionary<string, object> tables, List<object> prefab, string node)
        {
            Dictionary<string, object> rec = null;
            foreach (var raw in prefab)
            {
                if (!(raw is Dictionary<string, object> d)) continue;
                if (KitShared.Get(d, "name") as string != node) continue;
                // `Start_back` 有两份同名节点，只有 parent = [opt]start_box 的那份是门框
                if (node == "Start_back" && KitShared.Get(d, "parent") as string != "[opt]start_box") continue;
                rec = d;
                break;
            }
            string key = rec != null && KitShared.Get(rec, "mesh") is string mk ? mk : node;
            if (GateObjCache.TryGetValue(key, out var hit)) return hit;
            var url = PortAssets.LocalAsset(tables, "map/fx", key);
            var file = PortAssets.FileOf(url);
            ObjMesh mesh = null;
            if (file != null && System.IO.File.Exists(file))
            {
                try { mesh = VfxBoardObj.ParseObj(System.IO.File.ReadAllText(file)); }
                catch { mesh = null; }
            }
            GateObjCache[key] = mesh;
            return mesh;
        }

        /// <summary>一个 prefab 网格 → 门几何（棋盘系的 90° 圈 + 平移，再换到 Unity 的 (x, 高, 行)）。</summary>
        static void AppendGate(GateGeom g, ObjMesh obj, float x, float y, float z, int rot = 2)
        {
            if (obj == null || obj.position == null || obj.index == null) return;
            var (bp, _) = VfxBoardLayout.ObjToBoard(obj.position, obj.normal, 0.01);
            float a = rot * Mathf.PI / 2f;
            float ca = Mathf.Round(Mathf.Cos(a)), sa = Mathf.Round(Mathf.Sin(a));
            int b0 = g.verts.Count;
            int vcount = bp.Length / 3;
            for (int i = 0; i < vcount; i++)
            {
                float px = bp[i * 3], py = bp[i * 3 + 1];
                float bx = x + px * ca - py * sa;
                float by = y + px * sa + py * ca;
                float bz = z + bp[i * 3 + 2];
                g.verts.Add(new Vector3(bx, bz, by));
                g.uvs.Add(obj.uv != null
                    ? new Vector2(obj.uv[i * 2], obj.uv[i * 2 + 1]) : Vector2.zero);
            }
            for (int i = 0; i + 2 < obj.index.Length; i += 3)
            {
                g.tris.Add(b0 + obj.index[i]);
                g.tris.Add(b0 + obj.index[i + 2]);
                g.tris.Add(b0 + obj.index[i + 1]);
            }
        }

        /// <summary>一段门几何 → 网格 + `Port/BoardGate` 材质（登记到脉冲组件；`end` 的材质同时接漏怪闪光）。返回顶点数。</summary>
        static int EmitGate(string name, GateGeom g, Shader sh, Texture2D tex, Transform parent,
            PortGatePulse pulse, bool additive, Color tint, float from, float mid, bool end)
        {
            if (g.verts.Count == 0) return 0;
            var mesh = new Mesh { name = name };
            mesh.indexFormat = g.verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(g.verts);
            mesh.SetUVs(0, g.uvs);
            mesh.SetTriangles(g.tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(sh);
            mat.mainTexture = tex;
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Alpha", from);
            mat.SetFloat("_Additive", additive ? 1f : 0f);
            // JS：Additive 是 SrcAlpha One（片元 alpha 恒 1，等价 One One）；AlphaBlend 是 SrcAlpha OneMinusSrcAlpha
            mat.SetFloat("_SrcBlend", additive ? 1f : 5f);
            mat.SetFloat("_DstBlend", additive ? 1f : 10f);
            mat.SetFloat("_Cull", 0f);
            mr.sharedMaterial = mat;
            pulse.Add(mat, from, mid);
            if (end) pulse.AddEnd(mat);
            return g.verts.Count;
        }

        /// <summary>
        /// 场边青色光带（scene.js `_buildEdges` + `glowMaterial`）：每段边一条 0.085 宽的贴地条
        /// （`z + 0.006`，四周内缩 0.018），虚线贴图 additive。返回条数。
        /// </summary>
        public static int BuildEdges(BoardBuild build, Transform parent)
        {
            LastEdgeStrips = 0;
            if (build?.edges == null || build.edges.Count == 0) return 0;
            var sh = Shader.Find("Port/BoardGlow");
            if (sh == null) return 0;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float w = 0.085f, e = 0.018f;
            int n = 0;
            foreach (var s in build.edges)
            {
                float x0 = s.c - 0.5f, x1 = s.c + 0.5f, y0 = s.r - 0.5f, y1 = s.r + 0.5f;
                float z = (float)s.z + 0.006f;
                float[] q;
                switch (s.dir)
                {
                    case "S": q = new[] { x0, y0 + e, x1, y0 + e, x1, y0 + e + w, x0, y0 + e + w }; break;
                    case "N": q = new[] { x1, y1 - e, x0, y1 - e, x0, y1 - e - w, x1, y1 - e - w }; break;
                    case "E": q = new[] { x1 - e, y0, x1 - e, y1, x1 - e - w, y1, x1 - e - w, y0 }; break;
                    default: q = new[] { x0 + e, y1, x0 + e, y0, x0 + e + w, y0, x0 + e + w, y1 }; break;
                }
                int b = verts.Count;
                for (int k = 0; k < 4; k++)
                    verts.Add(new Vector3(q[k * 2], z, q[k * 2 + 1]));
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
                n++;
            }
            if (verts.Count == 0) return 0;
            var mesh = new Mesh { name = "FieldEdges3D" };
            mesh.indexFormat = verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("FieldEdges3D");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(sh);
            mat.mainTexture = DashTexture();
            mat.SetColor("_Color", Rgb(0x39d6ff));
            mr.sharedMaterial = mat;
            LastEdgeStrips = n;
            return n;
        }

        static Texture2D _dash;

        /// <summary>
        /// `dashTexture`（scene.js）的替身：128×8，每 32px 一条 26px 横杠，竖直 alpha 0→1→0（RGB 白）。
        /// </summary>
        static Texture2D DashTexture()
        {
            if (_dash != null) return _dash;
            const int W = 128, H = 8;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float t = (y + 0.5f) / H;
                float a = Mathf.Clamp01(t <= 0.5f ? t * 2f : (1f - t) * 2f);
                for (int x = 0; x < W; x++)
                {
                    bool bar = x >= 2 && (x - 2) % 32 < 26;
                    px[y * W + x] = new Color32(255, 255, 255,
                        (byte)Mathf.RoundToInt(a * 255f * (bar ? 1f : 0f)));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.name = "dash";
            _dash = tex;
            return _dash;
        }

        /// <summary>最近一次画出的装置顶点数（冒烟断言用）。</summary>
        public static int LastDeviceVerts { get; private set; }
        /// <summary>最近一次画出的吹风装置数（冒烟断言用）。</summary>
        public static int LastBlowerDevices { get; private set; }
        /// <summary>最近一次画出的射击台数（冒烟断言用）。</summary>
        public static int LastPlatformDevices { get; private set; }
        /// <summary>最近一次建出来的 `Port/BoardTrap` 材质（冒烟断言 `_Ambient` / `_Diffuse` 用）。</summary>
        public static Material LastTrapMaterial { get; private set; }
        /// <summary>最近一次画出的编辑器摆件顶点数（冒烟断言用）。</summary>
        public static int LastDecorVerts { get; private set; }
        /// <summary>最近一次建出的吹风气流动画层（tiles.js `_drawFlow`；冒烟断言用）。</summary>
        public static PortBoardFlow LastFlow { get; private set; }
        /// <summary>最近一次建出的地块动画精灵层（tiles.js `_buildAnim`；冒烟断言用）。</summary>
        public static PortBoardAnim LastAnim { get; private set; }
        /// <summary>最近一次建出的门 / 终点线框盒层（tiles.js `_drawBoxes`；冒烟断言用）。</summary>
        public static PortBoardBoxes LastBoxes { get; private set; }

        /// <summary>装置几何 + 顶点色（合并用）。</summary>
        sealed class DeviceGeom
        {
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Vector3> normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<int> tris = new List<int>();
        }

        /// <summary>一块程序化几何（棋盘空间）。</summary>
        sealed class GeomData
        {
            public float[] pos, nrm, uv;
            public int[] idx;
        }

        static readonly Dictionary<string, ObjMesh> LocalObjCache = new Dictionary<string, ObjMesh>(StringComparer.Ordinal);

        /// <summary>local-assets 里的一组 OBJ（按 "组/键" 缓存）。</summary>
        static ObjMesh LocalObj(Dictionary<string, object> tables, string group, string key)
        {
            string k = group + "/" + key;
            if (LocalObjCache.TryGetValue(k, out var hit)) return hit;
            var url = PortAssets.LocalAsset(tables, group, key);
            var file = PortAssets.FileOf(url);
            ObjMesh mesh = null;
            if (file != null && System.IO.File.Exists(file))
            {
                try { mesh = VfxBoardObj.ParseObj(System.IO.File.ReadAllText(file)); }
                catch { mesh = null; }
            }
            LocalObjCache[k] = mesh;
            return mesh;
        }

        /// <summary>DIR_TURNS：让吹风装置的出风口（网格的 −x）朝 `dir` 的四分之一圈。</summary>
        static int DirTurns(string dir)
            => dir == "DOWN" ? 1 : dir == "RIGHT" ? 2 : dir == "UP" ? 3 : 0;

        /// <summary>
        /// 装置（scene.js `_buildDevices`）：箱子 / 炮台 / 土堆 / 灌木用盒几何（`pCube2` 的 0.01 缩放或 `boxData`
        /// 回退，再盒投影到 crateTop / crateSide），吹风用官方 `S_wild_wind_device`（unlit `TX_wind_device`、
        /// `DIR_TURNS` 的四分之一圈、抬高 0.078），射击台用官方 `trap_1106_achplat` + `Port/BoardTrap`。
        /// `waterPlatform` / `sealedFloor` 的板由 raised / raisedDecal 桶画（JS 同样不在这里画）。返回顶点数。
        /// </summary>
        public static int BuildDevices(BoardBuild build, Dictionary<string, object> tables, Transform parent,
            string themeId = null, Stronghold.Sim.Rect battleRect = null, string stageId = null)
        {
            LastDeviceVerts = 0;
            LastBlowerDevices = 0;
            LastPlatformDevices = 0;
            LastTrapMaterial = null;
            LastBattleCrates = null;
            LastFlow = null;
            if (build?.devices == null || build.devices.Count == 0) return 0;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var uvt = ThemeUv(theme) ?? VfxBoardAtlas.ResolveUvTable(null);
            string GroupOf(string tex) => tex.StartsWith("TX_autochessi", StringComparison.Ordinal)
                ? "map/autochess" : ThemeGroup(theme);
            var lit = parent.GetComponent<PortBoardLit>();
            var rig = RigOf(themeId, 1, 1);
            if (lit != null) { rig.focus = lit.Focus; rig.focusDim = lit.FocusDim; }

            // 箱子：pCube2（无资源时 boxData(0.9, 0.675)），盒投影到 crateTop / crateSide
            var crate = LocalObj(tables, "mesh/s_common_box_01", "pCube2");
            GeomData crateG;
            if (crate != null && crate.position != null && crate.normal != null)
            {
                var (p, n) = VfxBoardLayout.ObjToBoard(crate.position, crate.normal, 0.01);
                var (uv, _) = VfxBoardLayout.BoxProjectUv(p, n, uvt["crateTop"], uvt["crateSide"]);
                crateG = new GeomData { pos = p, nrm = n, uv = uv, idx = crate.index };
            }
            else
            {
                crateG = BoxData(0.9f, 0.675f);
                var (uv, _) = VfxBoardLayout.BoxProjectUv(crateG.pos, crateG.nrm, uvt["crateTop"], uvt["crateSide"]);
                crateG.uv = uv;
            }
            // 炮台：boxData(0.72, 0.34)，顶面 mech、侧面 graySide
            var turretG = BoxData(0.72f, 0.34f);
            var topUv = VfxBoardAtlas.SurfaceUV(uvt["mech"]);
            var sideUv = VfxBoardAtlas.SurfaceUV(uvt["graySide"]);
            for (int f = 0; f < 5; f++)
                for (int k2 = 0; k2 < 8; k2++)
                    turretG.uv[f * 8 + k2] = (float)(f == 0 ? topUv[k2] : sideUv[k2]);
            // 灌木：boxData(0.7, 0.32)，所有 UV 0.02、顶点色绿
            var bushG = BoxData(0.7f, 0.32f);
            for (int i = 0; i < bushG.uv.Length; i++) bushG.uv[i] = 0.02f;

            var props = new DeviceGeom();
            var crates = new DeviceGeom();
            var battleCrates = new DeviceGeom();
            var blowers = new DeviceGeom();
            var platforms = new DeviceGeom();
            var bushColor = new Color(0.25f, 0.48f, 0.22f);
            foreach (var d in build.devices)
            {
                float x = d.c, y = d.r, z = (float)d.z0;
                switch (d.kind)
                {
                    case "crate":
                        // 开战矩形内的箱子在战斗里由模拟器的装置单位画（units.js DeviceView）：静态副本在战斗中隐藏
                        AppendGeom(InBattleRect(battleRect, d.r, d.c) ? battleCrates : crates,
                            crateG, x, y, z, 0, 1f, 1f, Color.white);
                        break;
                    case "turret":
                        AppendGeom(props, turretG, x, y, z, 0, 1f, 1f, Color.white);
                        break;
                    case "mound":
                        AppendGeom(props, crateG, x, y, z, 0, 0.95f, 0.55f, Color.white);
                        break;
                    case "bush":
                        AppendGeom(props, bushG, x, y, z, 0, 1f, 1f, bushColor);
                        break;
                    case "blower":
                    {
                        var wind = LocalObj(tables, "mesh/s_wind_device", "S_wild_wind_device");
                        if (wind == null || wind.position == null) break;
                        var (p, n) = VfxBoardLayout.ObjToBoard(wind.position, wind.normal, 1);
                        AppendGeom(blowers, new GeomData { pos = p, nrm = n, uv = wind.uv, idx = wind.index },
                            x, y, z + 0.078f, DirTurns(d.dir), 1f, 1f, Color.white);
                        LastBlowerDevices++;
                        break;
                    }
                    case "platform":
                    {
                        var plat = LocalObj(tables, "mesh/trap_110", "trap_1106_achplat");
                        if (plat == null || plat.position == null) break;
                        var (p, n) = VfxBoardLayout.ObjToBoard(plat.position, plat.normal, 0.01);
                        AppendGeom(platforms, new GeomData { pos = p, nrm = n, uv = plat.uv, idx = plat.index },
                            x, y, z, 0, 1f, 1f, Color.white);
                        LastPlatformDevices++;
                        break;
                    }
                    default:
                        // waterPlatform / sealedFloor：板已经由 raised / raisedDecal 桶画过
                        break;
                }
            }

            int verts = 0;
            if (props.verts.Count > 0 || crates.verts.Count > 0 || battleCrates.verts.Count > 0)
            {
                // JS 用 mat.board（棋盘 lit 材质）；盒子的 UV 落在 crateTop / crateSide / mech 面上
                var spec = new LitSpec
                {
                    group = GroupOf(ThemeTex(theme, "d") ?? "TX_autochessi_D"),
                    map = ThemeTex(theme, "d") ?? "TX_autochessi_D",
                    normalKey = ThemeTex(theme, "n") ?? "TX_autochessi_N_rgb",
                    roughKey = ThemeTex(theme, "r") ?? "TX_autochessi_M_rough",
                    emissionKey = ThemeTex(theme, "e") ?? "TX_autochessi_E",
                };
                var mat = MakeLitMaterial(spec, tables, rig);
                if (mat != null && lit != null) lit.Materials.Add(mat);
                verts += EmitDevice("DeviceProps3D", props, mat, parent);
                // 静态箱子（JS 的 `meshes.crates`：独立网格，开战矩形内的那份单独一网，开战时隐藏）
                verts += EmitDevice("DeviceCrates3D", crates, mat, parent);
                var battleCrateGo = EmitDeviceObject("DeviceBattleCrates3D", battleCrates, mat, parent);
                if (battleCrateGo != null) LastBattleCrates = battleCrateGo;
            }
            if (blowers.verts.Count > 0)
            {
                // JS `unlitMaterial(TX_wind_device)`：不发光、不吃雾
                var spec = new LitSpec { group = "map/common", map = "TX_wind_device", vertexColor = false, lit = false };
                var mat = MakeLitMaterial(spec, tables, rig);
                if (mat != null) mat.SetFloat("_FogFar", 1e9f);
                verts += EmitDevice("DeviceBlowers3D", blowers, mat, parent);
            }
            if (platforms.verts.Count > 0)
            {
                var sh = Shader.Find("Port/BoardTrap");
                Material mat = null;
                if (sh != null)
                {
                    var tex = TextureOf(tables, "mesh/trap_110", "TX_trap_1106_achplat");
                    if (tex != null)
                    {
                        mat = new Material(sh);
                        mat.mainTexture = tex;
                        var floats = TrapMaterialFloats(tables);
                        mat.SetFloat("_Ambient", (float)KitShared.Num(KitShared.Get(floats, "_Ambient"), 0.9));
                        mat.SetFloat("_Diffuse", (float)KitShared.Num(KitShared.Get(floats, "_Diffuse"), 0.2));
                        mat.SetVector("_Focus", rig.focus);
                        mat.SetFloat("_FocusDim", rig.focusDim);
                        // scene.js `_buildDevices`：官方场景在场时，装置材质的 `uLightDir` 用场景自己的 `light.dir`
                        var scenePack = PortScenePack.Load(stageId);
                        if (scenePack != null && PortScenePack.LightDirOf(scenePack.doc, out var sceneKeyDir))
                            mat.SetVector("_LightDir", sceneKeyDir);
                        if (lit != null) lit.Materials.Add(mat);
                        LastTrapMaterial = mat;
                    }
                }
                verts += EmitDevice("DevicePlatforms3D", platforms, mat, parent);
            }
            BuildFlow(build, parent);
            LastDeviceVerts = verts;
            return verts;
        }

        /// <summary>
        /// 吹风装置的气流 streaks（tiles.js `_drawFlow`）：沿 `rangeTiles` 每格 3 条 0.022 宽 × 0.28 长的贴地短线，
        /// 相位 `time·0.9 + k/3 + ((r·7+c·3)%10)/10`、alpha `0.32·sin(ph·π)`、加色。网格每帧重建。
        /// </summary>
        static void BuildFlow(BoardBuild build, Transform parent)
        {
            if (build?.devices == null) return;
            bool any = false;
            foreach (var d in build.devices)
                if (d.kind == "blower" && d.rangeTiles != null && d.rangeTiles.Count > 0) { any = true; break; }
            if (!any) return;
            var go = new GameObject("BoardFlow3D");
            go.transform.SetParent(parent, false);
            var flow = go.AddComponent<PortBoardFlow>();
            if (flow.Init(build) > 0) LastFlow = flow;
            else UnityEngine.Object.Destroy(go);
        }

        /// <summary>`mesh/trap_110/materials.json` 里 MT_trap_1106_achplat 的 floats（_Ambient / _Diffuse）。</summary>
        static Dictionary<string, object> TrapMaterialFloats(Dictionary<string, object> tables)
        {
            var url = PortAssets.LocalAsset(tables, "mesh/trap_110", "materials");
            var file = PortAssets.FileOf(url);
            if (file == null || !System.IO.File.Exists(file)) return null;
            try
            {
                if (!(Json.Parse(System.IO.File.ReadAllText(file)) is Dictionary<string, object> doc)) return null;
                if (!(KitShared.Get(doc, "MT_trap_1106_achplat") is Dictionary<string, object> rec)) return null;
                return KitShared.Get(rec, "floats") as Dictionary<string, object>;
            }
            catch { return null; }
        }

        /// <summary>`boxData(size, height)`（scene.js 1079）：地面上的轴对齐盒子，5 个面（无底面）。</summary>
        static GeomData BoxData(float size, float height)
        {
            float a = size / 2f;
            var pos = new List<float>();
            var nrm = new List<float>();
            var uv = new List<float>();
            var idx = new List<int>();
            var faces = new (float nx, float ny, float nz, float[,] q)[]
            {
                (0, 0, 1, new float[,] { { -a, -a, height }, { a, -a, height }, { a, a, height }, { -a, a, height } }),
                (0, -1, 0, new float[,] { { -a, -a, 0 }, { a, -a, 0 }, { a, -a, height }, { -a, -a, height } }),
                (1, 0, 0, new float[,] { { a, -a, 0 }, { a, a, 0 }, { a, a, height }, { a, -a, height } }),
                (0, 1, 0, new float[,] { { a, a, 0 }, { -a, a, 0 }, { -a, a, height }, { a, a, height } }),
                (-1, 0, 0, new float[,] { { -a, a, 0 }, { -a, -a, 0 }, { -a, -a, height }, { -a, a, height } }),
            };
            foreach (var f in faces)
            {
                int b = pos.Count / 3;
                for (int k = 0; k < 4; k++)
                {
                    pos.Add(f.q[k, 0]); pos.Add(f.q[k, 1]); pos.Add(f.q[k, 2]);
                    nrm.Add(f.nx); nrm.Add(f.ny); nrm.Add(f.nz);
                }
                uv.AddRange(new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f });
                idx.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            return new GeomData { pos = pos.ToArray(), nrm = nrm.ToArray(), uv = uv.ToArray(), idx = idx.ToArray() };
        }

        /// <summary>
        /// 一块装置几何 → 棋盘放置（`placeMesh`：棋盘系 xy 上转 `rot` 个 90°、缩放 s / sz，再加平移），
        /// 然后换到 Unity 的 (x, 高, 行)，三角形绕序倒过来。
        /// </summary>
        static void AppendGeom(DeviceGeom g, GeomData src, float x, float y, float z, int rot,
            float s, float sz, Color color)
        {
            if (src?.pos == null) return;
            float a = rot * Mathf.PI / 2f;
            float ca = Mathf.Round(Mathf.Cos(a)), sa = Mathf.Round(Mathf.Sin(a));
            int b0 = g.verts.Count;
            int vcount = src.pos.Length / 3;
            for (int i = 0; i < vcount; i++)
            {
                float px = src.pos[i * 3] * s, py = src.pos[i * 3 + 1] * s;
                float bx = x + px * ca - py * sa;
                float by = y + px * sa + py * ca;
                float bz = z + src.pos[i * 3 + 2] * sz;
                g.verts.Add(new Vector3(bx, bz, by));
                if (src.nrm != null)
                {
                    float nx = src.nrm[i * 3], ny = src.nrm[i * 3 + 1], nz = src.nrm[i * 3 + 2];
                    g.normals.Add(new Vector3(nx * ca - ny * sa, nz, nx * sa + ny * ca));
                }
                else g.normals.Add(Vector3.up);
                g.uvs.Add(src.uv != null ? new Vector2(src.uv[i * 2], src.uv[i * 2 + 1]) : Vector2.zero);
                g.colors.Add(color);
            }
            if (src.idx != null)
                for (int i = 0; i + 2 < src.idx.Length; i += 3)
                {
                    g.tris.Add(b0 + src.idx[i]);
                    g.tris.Add(b0 + src.idx[i + 2]);
                    g.tris.Add(b0 + src.idx[i + 1]);
                }
        }

        /// <summary>一块装置几何 → 网格（带顶点色）+ 材质。返回顶点数。</summary>
        static int EmitDevice(string name, DeviceGeom g, Material mat, Transform parent)
            => EmitDeviceObject(name, g, mat, parent) != null ? g.verts.Count : 0;

        /// <summary>一块装置几何 → 网格对象（调用方可能要留存句柄，例如开战时隐藏的静态箱子）。</summary>
        static GameObject EmitDeviceObject(string name, DeviceGeom g, Material mat, Transform parent)
        {
            if (g.verts.Count == 0) return null;
            if (mat == null) mat = new Material(Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default"));
            var mesh = new Mesh { name = name };
            mesh.indexFormat = g.verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(g.verts);
            mesh.SetNormals(g.normals);
            mesh.SetUVs(0, g.uvs);
            mesh.SetColors(g.colors);
            mesh.SetTriangles(g.tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        /// <summary>格子在开战矩形内（JS `setBattleRect` 的 `inside()`）；没有矩形返回 false。</summary>
        static bool InBattleRect(Stronghold.Sim.Rect rect, int r, int c)
            => rect != null && r >= rect.r0 && r <= rect.r1 && c >= rect.c0 && c <= rect.c1;

        // ---- 战斗装置单位（units.js DeviceView 的 3D 分支） --------------------------------------------------

        /// <summary>装置盒的尺寸（tiles.js `DEVICE_BOX`：size / height，炮台多一个 turret 标记）。</summary>
        public struct DeviceSpec
        {
            public float size, height;
            public bool turret;
        }

        /// <summary>`deviceBoxOf(defId)`（tiles.js）：按装置键选盒子；都不匹配时是 `GENERIC_DEVICE`。</summary>
        public static DeviceSpec SpecOf(string defId)
        {
            string k = defId ?? "";
            if (k.Contains("accrate") || k.Contains("crate")) return new DeviceSpec { size = 0.84f, height = 0.74f };
            if (k.Contains("aclasert") || k.Contains("turret")) return new DeviceSpec { size = 0.72f, height = 0.34f, turret = true };
            if (k.Contains("achplat") || k.Contains("plat"))
                return new DeviceSpec { size = 0.94f, height = (float)Style.TILE_H["platform"] };
            if (k.Contains("blower")) return new DeviceSpec { size = 0.86f, height = 0.28f };
            return new DeviceSpec { size = 0.7f, height = 0.36f };
        }

        /// <summary>一个装置单位盒：网格根节点 + 材质（冒烟断言用顶点数）。</summary>
        public sealed class DeviceBoxHandle
        {
            public GameObject root;
            public Material material;
            public int verts;
        }

        /// <summary>
        /// 战斗装置单位的盒子（scene.js `createDevice` 的非 client-crate 分支）：`boxData` 盒、盒投影到主题图集的
        /// crateTop / crateSide、材质就是棋盘 lit 材质（`mat.board`）。缩放由调用方按 units.js 的
        /// `size = spec.size · (0.6 + 0.4k)` / `height = spec.height · k` 每帧写进 transform。
        /// </summary>
        public static DeviceBoxHandle CreateDeviceBox(Dictionary<string, object> tables, Transform parent,
            float size, float height, string themeId = null)
        {
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var uvt = ThemeUv(theme) ?? VfxBoardAtlas.ResolveUvTable(null);
            var baseGeom = BoxData(size, height);
            var (uv, _) = VfxBoardLayout.BoxProjectUv(baseGeom.pos, baseGeom.nrm, uvt["crateTop"], uvt["crateSide"]);
            baseGeom.uv = uv;
            var g = new DeviceGeom();
            AppendGeom(g, baseGeom, 0f, 0f, 0f, 0, 1f, 1f, Color.white);

            var lit = LastLit;
            var rig = RigOf(themeId, 1, 1);
            if (lit != null) { rig.focus = lit.Focus; rig.focusDim = lit.FocusDim; }
            string dTex = ThemeTex(theme, "d") ?? "TX_autochessi_D";
            var spec = new LitSpec
            {
                group = ThemeTexGroup(theme, dTex), map = dTex,
                normalKey = ThemeTex(theme, "n") ?? "TX_autochessi_N_rgb",
                roughKey = ThemeTex(theme, "r") ?? "TX_autochessi_M_rough",
                emissionKey = ThemeTex(theme, "e") ?? "TX_autochessi_E",
            };
            var mat = MakeLitMaterial(spec, tables, rig);
            if (mat != null && lit != null) lit.Materials.Add(mat);
            var root = EmitDeviceObject("DeviceUnit3D", g, mat, parent);
            return new DeviceBoxHandle { root = root, material = mat, verts = g.verts.Count };
        }

        /// <summary>炮台头（units.js `DeviceView._drawHead` 的 3D 版：穹顶 + 可转炮管 + 炮口闪光）。</summary>
        public sealed class DeviceHeadHandle
        {
            public Transform root;
            /// <summary>绕 Y 轴转（Unity 的转角 = −aim）。</summary>
            public Transform pivot;
            public Transform barrel;
            public float barrelLength = 0.42f;
            public GameObject muzzleDim, muzzleHot;
        }

        /// <summary>
        /// 炮台头：扁圆穹顶（0x1c2124）+ 内圈（0x4b565c）+ 炮管（0x39444a，上沿 0x9aa7ad）+ 炮口（0xff5a4a / 0xffd27a）。
        /// 全部用顶点色 unlit（`Stronghold/VertexColor`，Cull Off）——JS 里这几层就是 Graphics 的纯色填充。
        /// </summary>
        public static DeviceHeadHandle CreateTurretHead(Transform parent)
        {
            var h = new DeviceHeadHandle();
            var root = new GameObject("DeviceHead");
            root.transform.SetParent(parent, false);
            h.root = root.transform;
            var domeV = new List<Vector3>(); var domeC = new List<Color>(); var domeT = new List<int>();
            AddDisc(domeV, domeC, domeT, 0.20f, 0.13f, 0.05f, Rgb(0x1c2124));
            AddDisc(domeV, domeC, domeT, 0.14f, 0.09f, 0.07f, Rgb(0x4b565c));
            MeshObject("DeviceHeadDome", root.transform, domeV, domeC, domeT,
                "Stronghold/VertexColor", "Sprites/Default").transform.localPosition = new Vector3(0f, 0.04f, 0f);

            var pivot = new GameObject("DeviceHeadPivot").transform;
            pivot.SetParent(root.transform, false);
            h.pivot = pivot;
            var bV = new List<Vector3>(); var bC = new List<Color>(); var bT = new List<int>();
            // 炮管：从 x=0.05 伸到 0.42，宽 0.07、厚 0.04；上沿一条 0x9aa7ad 的亮线
            AddLocalBox(bV, bC, bT, 0.05f, 0.42f, -0.035f, 0.035f, -0.02f, 0.02f, Rgb(0x39444a));
            AddLocalBox(bV, bC, bT, 0.05f, 0.42f, -0.015f, 0.015f, 0.02f, 0.035f, Rgb(0x9aa7ad));
            var barrelGo = MeshObject("DeviceHeadBarrel", pivot, bV, bC, bT,
                "Stronghold/VertexColor", "Sprites/Default");
            h.barrel = barrelGo.transform;

            h.muzzleDim = Muzzle("DeviceMuzzleDim", pivot, 0xff5a4a);
            h.muzzleHot = Muzzle("DeviceMuzzleHot", pivot, 0xffd27a);
            h.muzzleHot.SetActive(false);
            return h;
        }

        static GameObject Muzzle(string name, Transform parent, int rgb)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            AddDisc(v, c, t, 0.045f, 0.045f, 0.03f, Rgb(rgb));
            var go = MeshObject(name, parent, v, c, t, "Stronghold/VertexColor", "Sprites/Default");
            go.transform.localPosition = new Vector3(0.42f, 0.02f, 0f);
            return go;
        }

        /// <summary>Unity 局部坐标的扁圆柱（炮台穹顶 / 炮口）：底面 y=0，顶面 y=height，椭圆半径 rx / rz。</summary>
        static void AddDisc(List<Vector3> verts, List<Color> colors, List<int> tris,
            float rx, float rz, float height, Color color, int seg = 20)
        {
            int c0 = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            colors.Add(color);
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                verts.Add(new Vector3(Mathf.Cos(a) * rx, height, Mathf.Sin(a) * rz));
                colors.Add(color);
            }
            for (int i = 0; i < seg; i++)
            {
                tris.Add(c0);
                tris.Add(c0 + 1 + (i + 1) % seg);
                tris.Add(c0 + 1 + i);
            }
            // 侧壁（Cull Off，朝里朝外都看得见）
            int s0 = verts.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                float x = Mathf.Cos(a) * rx, z = Mathf.Sin(a) * rz;
                verts.Add(new Vector3(x, 0f, z)); colors.Add(color);
                verts.Add(new Vector3(x, height, z)); colors.Add(color);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = s0 + i * 2, b = s0 + ((i + 1) % seg) * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(b + 1);
                tris.Add(a); tris.Add(b + 1); tris.Add(b);
            }
        }

        /// <summary>Unity 局部坐标的轴对齐盒（x0…x1 / z0…z1 / y0…y1）。</summary>
        static void AddLocalBox(List<Vector3> verts, List<Color> colors, List<int> tris,
            float x0, float x1, float z0, float z1, float y0, float y1, Color color)
        {
            int i0 = verts.Count;
            Vector3[] v =
            {
                new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0),
                new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1),
            };
            for (int k = 0; k < 8; k++) { verts.Add(v[k]); colors.Add(color); }
            int[] q = { 0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6, 4, 0, 3, 4, 3, 7, 1, 5, 6, 1, 6, 2, 3, 2, 6, 3, 6, 7, 4, 5, 1, 4, 1, 0 };
            foreach (int idx in q) tris.Add(i0 + idx);
        }

        /// <summary>主题贴图所在的 local-assets 组（默认 `TX_autochessi_*` 在 map/autochess，主题图集在主题组）。</summary>
        static string ThemeTexGroup(Dictionary<string, object> theme, string tex)
            => tex.StartsWith("TX_autochessi", StringComparison.Ordinal) ? "map/autochess" : ThemeGroup(theme);

        /// <summary>纯色 unlit（JS 的 `MeshBasicMaterial({ color })`：摆件的 glow / mark）。</summary>
        static LitSpec UnlitColor(Color c)
            => new LitSpec { map = null, vertexColor = false, lit = false, color = Linear(c) };

        /// <summary>主题自带的真实摆件表（themes.js `props` 组：prefab 节点 → OBJ）；没有该组返回 null。</summary>
        /// <summary>
        /// 主题自带摆件网格（board3d/load.js 206-223）：组的 `props` 记录是 `{ version, props: [{ id, file }] }`，
        /// 每件按 manifest 的 id 取 OBJ（`file` 只在 manifest 缺 id 时兜底）。没有组 / 没有记录 → null。
        /// </summary>
        static Dictionary<string, ObjMesh> ThemeProps(Dictionary<string, object> tables, Dictionary<string, object> theme)
        {
            var group = KitShared.Get(theme, "props") as string;
            if (string.IsNullOrEmpty(group)) return null;
            var docFile = PortAssets.FileOf(PortAssets.LocalAsset(tables, group, "props"));
            if (docFile == null || !System.IO.File.Exists(docFile)) return null;
            Dictionary<string, object> doc;
            try { doc = Json.Parse(System.IO.File.ReadAllText(docFile)) as Dictionary<string, object>; }
            catch { return null; }
            if (doc == null || !(KitShared.Get(doc, "props") is List<object> list) || list.Count == 0) return null;
            var outp = new Dictionary<string, ObjMesh>(StringComparer.Ordinal);
            foreach (var raw in list)
            {
                if (!(raw is Dictionary<string, object> rec)) continue;
                if (!(KitShared.Get(rec, "id") is string id) || id.Length == 0) continue;
                var mesh = LocalObj(tables, group, id);
                if (mesh == null && KitShared.Get(rec, "file") is string file) mesh = LocalObj(tables, group, file);
                if (mesh != null) outp[id] = mesh;
            }
            return outp.Count > 0 ? outp : null;
        }

        /// <summary>
        /// 编辑器手摆摆件（scene.js 557-569 + board3d/decor.js）：`VfxBoardDecor.BuildDecor` 把 `stage.decor` 的
        /// 九种 kind 变成 board / wood / glow / mark 四个桶。board 用棋盘 lit 材质、wood 用主题木板图（含 woodTint）、
        /// glow / mark 是纯色 unlit（0xffa24e 灯 / 0xdfe6ee 记号，JS 的 MeshBasicMaterial）。返回顶点数。
        /// </summary>
        public static int BuildDecor(Dictionary<string, object> stage, Dictionary<string, object> tables,
            Transform parent, string themeId = null)
        {
            LastDecorVerts = 0;
            if (stage == null || !Directory.Exists(PortAssets.Root)) return 0;
            var theme = VfxBoardThemes.BoardTheme(themeId ?? VfxBoardThemes.DEFAULT_BOARD_THEME);
            var uvt = ThemeUv(theme) ?? VfxBoardAtlas.ResolveUvTable(null);
            var decor = VfxBoardDecor.BuildDecor(stage, VfxBoardLayout.ClassifyStage(stage), uvt,
                ThemeProps(tables, theme));
            if (decor == null) return 0;
            var lit = parent.GetComponent<PortBoardLit>();
            var rig = RigOf(themeId, 1, 1);
            if (lit != null) { rig.focus = lit.Focus; rig.focusDim = lit.FocusDim; }

            string dTex = ThemeTex(theme, "d") ?? "TX_autochessi_D";
            string woodTex = ThemeWoodTex(theme) ?? dTex;
            string nTex = ThemeTex(theme, "n") ?? "TX_autochessi_N_rgb";
            string rTex = ThemeTex(theme, "r") ?? "TX_autochessi_M_rough";
            string eTex = ThemeTex(theme, "e") ?? "TX_autochessi_E";
            var boardSpec = new LitSpec
            {
                group = ThemeTexGroup(theme, dTex), map = dTex,
                normalKey = nTex, roughKey = rTex, emissionKey = eTex,
            };
            var woodSpec = new LitSpec
            {
                group = ThemeTexGroup(theme, woodTex), map = woodTex,
                normalKey = nTex, roughKey = rTex, emissionKey = eTex,
                color = WoodTint(theme),
            };
            int verts = 0;
            verts += Lit("DecorBoard3D", decor.board, parent, boardSpec, tables, rig, lit);
            verts += Lit("DecorWood3D", decor.wood, parent, woodSpec, tables, rig, lit);
            verts += Lit("DecorGlow3D", decor.glow, parent, UnlitColor(Rgb(0xffa24e)), tables, rig, lit);
            verts += Lit("DecorMark3D", decor.mark, parent, UnlitColor(Rgb(0xdfe6ee)), tables, rig, lit);
            LastDecorVerts = verts;
            return verts;
        }

        static Color DeviceColor(string kind)
        {
            switch (kind)
            {
                case "crate": return new Color(0.62f, 0.46f, 0.28f);
                case "turret": return new Color(0.32f, 0.56f, 0.78f);
                case "blower": return new Color(0.42f, 0.66f, 0.60f);
                case "platform": return new Color(0.56f, 0.58f, 0.60f);
                case "waterPlatform": return new Color(0.36f, 0.56f, 0.72f);
                case "sealedFloor": return new Color(0.42f, 0.42f, 0.47f);
                default: return new Color(0.52f, 0.54f, 0.56f);
            }
        }

        /// <summary>轴对齐盒：顶面 + 四个侧面。</summary>
        static void AddBox(List<Vector3> verts, List<Color> colors, List<int> tris,
            float c, float r, float size, float z0, float h, Color color)
        {
            float a = size * 0.5f, z1 = z0 + h;
            AddQuad(verts, colors, tris, (int)c, (int)r, z1, a, color);
            var side = new Color(color.r * 0.72f, color.g * 0.72f, color.b * 0.72f);
            int i0 = verts.Count;
            verts.Add(new Vector3(c - a, z0, r - a)); verts.Add(new Vector3(c + a, z0, r - a));
            verts.Add(new Vector3(c + a, z1, r - a)); verts.Add(new Vector3(c - a, z1, r - a));
            for (int k = 0; k < 4; k++) colors.Add(side);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);

            i0 = verts.Count;
            verts.Add(new Vector3(c - a, z0, r + a)); verts.Add(new Vector3(c + a, z0, r + a));
            verts.Add(new Vector3(c + a, z1, r + a)); verts.Add(new Vector3(c - a, z1, r + a));
            for (int k = 0; k < 4; k++) colors.Add(side);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1); tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);

            i0 = verts.Count;
            verts.Add(new Vector3(c - a, z0, r - a)); verts.Add(new Vector3(c - a, z0, r + a));
            verts.Add(new Vector3(c - a, z1, r + a)); verts.Add(new Vector3(c - a, z1, r - a));
            for (int k = 0; k < 4; k++) colors.Add(side);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1); tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);

            i0 = verts.Count;
            verts.Add(new Vector3(c + a, z0, r - a)); verts.Add(new Vector3(c + a, z0, r + a));
            verts.Add(new Vector3(c + a, z1, r + a)); verts.Add(new Vector3(c + a, z1, r - a));
            for (int k = 0; k < 4; k++) colors.Add(side);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2); tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        static void AddQuad(List<Vector3> verts, List<Color> colors, List<int> tris,
            int c, int r, float y, float a, Color color)
        {
            int i0 = verts.Count;
            verts.Add(new Vector3(c - a, y, r - a));
            verts.Add(new Vector3(c + a, y, r - a));
            verts.Add(new Vector3(c + a, y, r + a));
            verts.Add(new Vector3(c - a, y, r + a));
            for (int k = 0; k < 4; k++) colors.Add(color);
            tris.Add(i0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        static GameObject MeshObject(string name, Transform parent, List<Vector3> verts, List<Color> colors,
            List<int> tris, string shader, string fallback)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (verts.Count == 0) return go;
            var mesh = new Mesh();
            mesh.indexFormat = verts.Count > 65000
                ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().mesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find(shader) ?? Shader.Find(fallback);
            if (sh != null) mr.sharedMaterial = new Material(sh);
            return go;
        }

        static void CollectPairs(object node, List<object> outp, int depth)
        {
            if (node == null || depth > 6) return;
            if (node is List<object> l)
            {
                if (l.Count >= 2 && l[0] is double && l[1] is double) { outp.Add(l); return; }
                foreach (var x in l) CollectPairs(x, outp, depth + 1);
            }
            else if (node is Dictionary<string, object> d)
                foreach (var kv in d) CollectPairs(kv.Value, outp, depth + 1);
        }
    }

    /// <summary>
    /// 棋盘 lit 材质的登记表（挂在棋盘根节点上）。`PortBoard3D.SetFocus` 对应 JS `BoardScene.setFocus` +
    /// `render()` 里对 `uFocus` 的缓动更新：矩形是世界坐标的 (x0, z0, x1, z1)，`FocusDim` 是矩形外的压暗系数。
    /// </summary>
    public sealed class PortBoardLit : MonoBehaviour
    {
        public readonly List<Material> Materials = new List<Material>();
        public Vector4 Focus = new Vector4(-50f, -50f, 70f, 70f);
        public float FocusDim = 1f;

        /// <summary>重建棋盘前清空（材质会被新的桶重新登记）。</summary>
        public void Clear()
        {
            Materials.Clear();
            Focus = new Vector4(-50f, -50f, 70f, 70f);
            FocusDim = 1f;
        }

        /// <summary>视野矩形 + 压暗系数写进每个 lit 材质。</summary>
        public void SetFocus(Vector4 rect, float dim)
        {
            Focus = rect;
            FocusDim = dim;
            foreach (var m in Materials)
            {
                if (m == null) continue;
                m.SetVector("_Focus", rect);
                m.SetFloat("_FocusDim", dim);
            }
        }
    }

    /// <summary>
    /// 门 / 终点盒的 `_TintColor.a` 脉冲（JS `gatePulse`）：每帧按战斗秒写进三段门材质
    /// （起点红 0.134↔0.229、终点蓝 0.16↔0.097、终点 AlphaBlend 恒 1）。
    /// </summary>
    public sealed class PortGatePulse : MonoBehaviour
    {
        public readonly List<Material> Materials = new List<Material>();
        readonly List<Vector2> _ranges = new List<Vector2>();
        readonly List<Material> _endMaterials = new List<Material>();
        /// <summary>漏怪闪光记录：x = 行、y = 列、z = 年龄（秒）；线框盒要按格取。</summary>
        readonly List<Vector3> _flashAges = new List<Vector3>();

        public void Clear()
        {
            Materials.Clear();
            _ranges.Clear();
            _endMaterials.Clear();
            _flashAges.Clear();
        }

        public void Add(Material m, float from, float mid)
        {
            Materials.Add(m);
            _ranges.Add(new Vector2(from, mid));
        }

        /// <summary>终点盒材质（`gateEndAdd` / `gateEndAb`）：漏怪闪光只打在这两个上。</summary>
        public void AddEnd(Material m) => _endMaterials.Add(m);

        /// <summary>漏怪闪光（scene.js `flashObjective`）：最多 8 条，1.2 秒的红色脉冲。</summary>
        public void Flash(float r, float c)
        {
            _flashAges.Add(new Vector3(r, c, 0f));
            if (_flashAges.Count > 8) _flashAges.RemoveAt(0);
        }

        /// <summary>这一格的漏怪闪光强度（tiles.js `_drawBoxes` 的 `1 − t/1.2`）。</summary>
        public float FlashAt(int r, int c)
        {
            float flash = 0f;
            foreach (var v in _flashAges)
                if ((int)v.x == r && (int)v.y == c)
                    flash = Mathf.Max(flash, Mathf.Max(0f, 1f - v.z / 1.2f));
            return flash;
        }

        /// <summary>每帧推进闪光年龄并写 `_Flash`（render() 里 `[gateEndAdd, gateEndAb]` 的那两行）。</summary>
        public void Tick(float dt)
        {
            float flash = 0f;
            for (int i = _flashAges.Count - 1; i >= 0; i--)
            {
                var v = _flashAges[i];
                v.z += dt;
                if (v.z > 1.2f) { _flashAges.RemoveAt(i); continue; }
                _flashAges[i] = v;
                flash = Mathf.Max(flash, 1f - v.z / 1.2f);
            }
            if (_endMaterials.Count == 0) return;
            var c = new Vector4(flash, flash * 0.12f, flash * 0.1f, 0f);
            foreach (var m in _endMaterials)
                if (m != null) m.SetVector("_Flash", c);
        }

        public void SetTime(float seconds)
        {
            for (int i = 0; i < Materials.Count; i++)
                if (Materials[i] != null)
                    Materials[i].SetFloat("_Alpha", PortBoard3D.GatePulse(seconds, _ranges[i].x, _ranges[i].y));
        }
    }

    /// <summary>地形覆盖层（水 / 沼泽 / 毒雾 / 感染）的动画材质：每帧把战斗秒写进 `_TimeY`（JS 的 `uTime`）。</summary>
    public sealed class PortTerrainFlow : MonoBehaviour
    {
        public readonly List<Material> Materials = new List<Material>();

        public void SetTime(float seconds)
        {
            foreach (var m in Materials)
                if (m != null) m.SetFloat("_TimeY", seconds);
        }
    }

    /// <summary>
    /// 地块动画精灵（tiles.js `_buildAnim` / `update`）：`g` 烟雾（smoke ×2、普通混合）、`d` 海面（soft）、
    /// `i` 感染（glow）、`m` 沼泽（dot ×2）、`I`·`O` 传送（ring）、`S` 门 / `E` 终点（glow）。
    /// JS 的尺寸 / 位移都是屏幕像素（`p.s` 是每格像素），这里按 `ProjCamera.ScaleAt` 换成世界尺寸；
    /// 位置偏移（烟雾上升 / 漂移）在相机屏幕轴上做，与 JS 的 `sprite.position` 一致。
    /// </summary>
    public sealed class PortBoardAnim : MonoBehaviour
    {
        sealed class Item
        {
            public SpriteRenderer sr;
            public string kind;
            public int r, c;
            public float h, phase, ox, oy, sp, frame;
            public Color tint;
        }

        readonly List<Item> _items = new List<Item>();

        /// <summary>动画精灵数（冒烟断言用）。</summary>
        public int Count => _items.Count;
        /// <summary>第一个精灵当前的 alpha（冒烟断言用）。</summary>
        public float FirstAlpha => _items.Count > 0 && _items[0].sr != null ? _items[0].sr.color.a : 0f;

        public int Init(Stronghold.Sim.BoardBuild build)
        {
            if (build?.grid == null) return 0;
            var rng = new VfxRng(4242);
            var sh = Shader.Find("Port/Additive");
            var addMat = sh != null ? new Material(sh) : null;
            for (int r = 0; r < build.grid.Count; r++)
                for (int c = 0; c < build.grid[r].Count; c++)
                {
                    var t = build.grid[r][c];
                    if (t == null || !t.drawn || !t.inArea) continue;
                    string kind;
                    Sprite sprite;
                    int n = 1;
                    int tint;
                    bool add = true;
                    float frame = 128f;
                    switch (t.glyph)
                    {
                        case "g": kind = "smog"; sprite = PortFxView.FxSmokeSprite(); n = 2; tint = 0xb8c4c0;
                            add = false; break;
                        case "d": kind = "sea"; sprite = PortFxView.FxSoftSprite(); tint = 0x5fe0ff; break;
                        case "i": kind = "infect"; sprite = PortFxView.FxGlowSprite(); tint = 0xff6a3d; break;
                        case "m": kind = "mire"; sprite = PortFxView.FxDotSprite(); n = 2; tint = 0xc8d890;
                            frame = 32f; break;
                        case "I": case "O": kind = "tel"; sprite = PortFxView.FxRingSprite(); tint = 0xb36bff; break;
                        case "S": kind = "gateGlow"; sprite = PortFxView.FxGlowSprite(); tint = 0xff3b30; break;
                        case "E": kind = "objGlow"; sprite = PortFxView.FxGlowSprite(); tint = 0x39a7ff; break;
                        default: continue;
                    }
                    for (int i = 0; i < n; i++)
                    {
                        var go = new GameObject("anim_" + kind);
                        go.transform.SetParent(transform, false);
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = sprite;
                        sr.sortingOrder = 1;
                        if (add) sr.sharedMaterial = addMat;
                        _items.Add(new Item
                        {
                            sr = sr, kind = kind, r = r, c = c, h = (float)t.h, frame = frame,
                            tint = new Color(((tint >> 16) & 0xFF) / 255f, ((tint >> 8) & 0xFF) / 255f,
                                (tint & 0xFF) / 255f, 1f),
                            phase = (float)(rng.Next() * Math.PI * 2),
                            ox = (float)((rng.Next() - 0.5) * 0.5),
                            oy = (float)((rng.Next() - 0.5) * 0.5),
                            sp = (float)(0.6 + rng.Next() * 0.8),
                        });
                    }
                }
            return _items.Count;
        }

        /// <summary>按战斗秒摆放 / 缩放 / 淡化所有精灵（`tiles.js update` 的 animSprites 分支）。</summary>
        public void SetTime(float seconds, ProjCamera proj, Quaternion camRot)
        {
            if (proj == null) return;
            float t = seconds;
            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                float jx = it.kind == "smog" || it.kind == "mire" ? it.ox : 0f;
                float jy = it.kind == "smog" || it.kind == "mire" ? it.oy : 0f;
                double x = it.c + jx, y = it.r + jy, z = it.h + 0.02;
                double s = proj.ScaleAt(x, y, z);
                if (!(s > 1e-6)) { it.sr.enabled = false; continue; }
                it.sr.enabled = true;
                float sx, sy, alpha;
                var offset = Vector3.zero;
                switch (it.kind)
                {
                    case "smog":
                    {
                        float k = Mathf.Repeat(t * 0.25f * it.sp + it.phase, 1f);
                        offset = new Vector3(Mathf.Sin(t * 0.5f + it.phase) * 0.08f, -k * 0.5f, 0f);
                        sx = 0.9f + k * 0.8f; sy = 0.6f + k * 0.5f;
                        alpha = 0.55f * Mathf.Sin(k * Mathf.PI);
                        break;
                    }
                    case "sea":
                        sx = 1.05f; sy = 0.62f;
                        alpha = 0.1f + 0.08f * Mathf.Sin(t * 1.6f + it.phase);
                        break;
                    case "infect":
                        sx = 1.2f; sy = 0.75f;
                        alpha = 0.22f + 0.16f * Mathf.Sin(t * 2.2f + it.phase);
                        break;
                    case "mire":
                    {
                        float k = Mathf.Repeat(t * 0.6f * it.sp + it.phase, 1f);
                        sx = sy = 0.12f * (0.4f + k);
                        alpha = 0.6f * (1f - k);
                        break;
                    }
                    case "tel":
                        sx = 0.9f; sy = 0.55f;
                        alpha = 0.35f + 0.25f * Mathf.Sin(t * 2f + it.phase);
                        break;
                    case "gateGlow":
                        sx = 2.1f; sy = 1.2f;
                        alpha = 0.3f + 0.15f * Mathf.Sin(t * 3.2f + it.phase);
                        break;
                    default:   // objGlow
                        sx = 2.0f; sy = 1.15f;
                        alpha = 0.28f + 0.1f * Mathf.Sin(t * 2f + it.phase);
                        break;
                }
                var world = PortCameraRig.WorldOf(x, y, z) + camRot * offset;
                it.sr.transform.position = world;
                it.sr.transform.rotation = camRot;
                it.sr.transform.localScale = new Vector3((float)(it.frame * sx / s), (float)(it.frame * sy / s), 1f);
                var col = it.tint;
                col.a = Mathf.Clamp01(alpha);
                it.sr.color = col;
            }
        }
    }

    /// <summary>
    /// 门 / 终点格的线框盒（tiles.js `_buildBoxes` + `drawWireBox`）：0.96×0.96、高 0.92 的透明前 / 顶面，
    /// 暗棱线 + 亮前 / 顶棱线 + 顶面双描边 + 四角白刻度 + 正面的警告三角（`!`）。
    /// 脉冲 gate `0.62+0.38·(0.5+0.5 sin(3.4t+c))`、objective `0.75+0.25·(0.5+0.5 sin(2.1t))`，
    /// 漏怪闪光把 objective 的颜色混向 gate 红并加 `flash·0.6`；棱线是按相机方向张开的 ribbon。
    /// </summary>
    public sealed class PortBoardBoxes : MonoBehaviour
    {
        sealed class Box
        {
            public int r, c;
            public bool gate;
        }

        readonly List<Box> _boxes = new List<Box>();
        Mesh _lineMesh, _faceMesh;
        readonly List<Vector3> _lv = new List<Vector3>(), _fv = new List<Vector3>();
        readonly List<Color> _lc = new List<Color>(), _fc = new List<Color>();
        readonly List<int> _lt = new List<int>(), _ft = new List<int>();

        /// <summary>线框盒数量（冒烟断言用）。</summary>
        public int Count => _boxes.Count;
        /// <summary>最近一帧画出的棱线四边形 / 三角形数（冒烟断言用）。</summary>
        public int LineQuads { get; private set; }
        /// <summary>第一个盒子的坐标（冒烟断言用）。</summary>
        public int FirstR => _boxes.Count > 0 ? _boxes[0].r : -1;
        public int FirstC => _boxes.Count > 0 ? _boxes[0].c : -1;

        public int Init(BoardBuild build)
        {
            if (build?.grid == null) return 0;
            for (int r = 0; r < build.grid.Count; r++)
                for (int c = 0; c < build.grid[r].Count; c++)
                {
                    var t = build.grid[r][c];
                    if (t == null || !t.drawn || !t.inArea) continue;
                    if (t.glyph != "S" && t.glyph != "E") continue;
                    _boxes.Add(new Box { r = r, c = c, gate = t.glyph == "S" });
                }
            if (_boxes.Count == 0) return 0;

            _lineMesh = new Mesh { name = "BoxLines3D" };
            _lineMesh.MarkDynamic();
            var lineGo = new GameObject("BoxLines3D");
            lineGo.transform.SetParent(transform, false);
            lineGo.AddComponent<MeshFilter>().mesh = _lineMesh;
            var lr = lineGo.AddComponent<MeshRenderer>();
            var addSh = Shader.Find("Port/Additive");
            if (addSh != null) lr.sharedMaterial = new Material(addSh);
            lr.sortingOrder = 1;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            _faceMesh = new Mesh { name = "BoxFaces3D" };
            _faceMesh.MarkDynamic();
            var faceGo = new GameObject("BoxFaces3D");
            faceGo.transform.SetParent(transform, false);
            faceGo.AddComponent<MeshFilter>().mesh = _faceMesh;
            var fr = faceGo.AddComponent<MeshRenderer>();
            var faceSh = Shader.Find("Sprites/Default") ?? addSh;
            if (faceSh != null) fr.sharedMaterial = new Material(faceSh);
            fr.sortingOrder = 1;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fr.receiveShadows = false;
            return _boxes.Count;
        }

        /// <summary>最近一帧第一个线框盒的像素/格（`cam.scaleAt`；没有相机时按参考值 50）。</summary>
        public float LastScalePx { get; private set; }
        /// <summary>最近一帧第一个线框盒的棱线半宽（格；`max(1.2px, s·0.028px) ÷ s`）。</summary>
        public float LastLineWidth { get; private set; }

        public void SetTime(float t, PortGatePulse pulse, Camera cam = null, int viewHeight = 0)
        {
            if (_lineMesh == null) return;
            _lv.Clear(); _lc.Clear(); _lt.Clear();
            _fv.Clear(); _fc.Clear(); _ft.Clear();
            LineQuads = 0;
            var camRot = cam != null ? cam.transform.rotation : Quaternion.identity;
            var forward = camRot * Vector3.forward;
            var right = camRot * Vector3.right;
            var up = camRot * Vector3.up;
            const float a = 0.48f, z0 = 0.02f, height = 0.92f;
            // 屏幕像素 → 设计视口的像素（`SetViewport` 的 ViewHeight）；批量模式 / 任意窗口尺寸下保持同一观感
            float pxScale = cam != null && viewHeight > 0
                ? (float)viewHeight / Mathf.Max(1, cam.pixelHeight) : 1f;
            bool first = true;
            foreach (var b in _boxes)
            {
                // JS `drawWireBox` 的线宽是屏幕像素：`lw = max(1.2, s·0.028)`，换回世界宽度要除以该点的 px/格
                float sPx = cam != null ? PixelsPerTile(cam, b.c, b.r, z0) * pxScale : 50f;
                float lw = Mathf.Max(1.2f / Mathf.Max(1f, sPx), 0.028f);
                if (first) { first = false; LastScalePx = sPx; LastLineWidth = lw; }
                float flash = b.gate || pulse == null ? 0f : pulse.FlashAt(b.r, b.c);
                float p = b.gate
                    ? 0.62f + 0.38f * (0.5f + 0.5f * Mathf.Sin(t * 3.4f + b.c))
                    : 0.75f + 0.25f * (0.5f + 0.5f * Mathf.Sin(t * 2.1f));
                p = Mathf.Min(1.25f, p + flash * 0.6f);
                var col = b.gate ? Rgb(0xff3b30)
                    : flash > 0f ? MixColor(0x39a7ff, 0xff3b30, flash) : Rgb(0x39a7ff);

                var b0 = new Vector3(b.c - a, z0, b.r - a);
                var b1 = new Vector3(b.c + a, z0, b.r - a);
                var b2 = new Vector3(b.c + a, z0, b.r + a);
                var b3 = new Vector3(b.c - a, z0, b.r + a);
                var t0 = b0 + Vector3.up * height;
                var t1 = b1 + Vector3.up * height;
                var t2 = b2 + Vector3.up * height;
                var t3 = b3 + Vector3.up * height;

                // 前 / 顶面
                AddQuad(_fv, _fc, _ft, b0, b1, t1, t0, Alpha(col, 0.08f * p));
                AddQuad(_fv, _fc, _ft, t0, t1, t2, t3, Alpha(col, 0.05f * p));

                // 背面棱线（暗）
                var back = Alpha(col, 0.3f * p);
                float backW = lw * 0.35f;
                Seg(b2, b3, backW, back, forward, up);
                Seg(b2, t2, backW, back, forward, up);
                Seg(b3, t3, backW, back, forward, up);
                Seg(b1, b2, backW, back, forward, up);
                Seg(b0, b3, backW, back, forward, up);

                // 前 / 顶亮棱线
                var bright = Alpha(col, 0.95f * p);
                float brightW = lw * 0.8f;
                Seg(b0, b1, brightW, bright, forward, up);
                Seg(b1, t1, brightW, bright, forward, up);
                Seg(t1, t0, brightW, bright, forward, up);
                Seg(t0, b0, brightW, bright, forward, up);
                Seg(t0, t1, brightW, bright, forward, up);
                Seg(t1, t2, brightW, bright, forward, up);
                Seg(t2, t3, brightW, bright, forward, up);
                Seg(t3, t0, brightW, bright, forward, up);

                // 顶面外侧辉光
                var glow = Alpha(col, 0.25f * p);
                Seg(t0, t1, lw * 1.6f, glow, forward, up);
                Seg(t1, t2, lw * 1.6f, glow, forward, up);
                Seg(t2, t3, lw * 1.6f, glow, forward, up);
                Seg(t3, t0, lw * 1.6f, glow, forward, up);

                // 四角白刻度
                var tick = Alpha(Color.white, 0.55f * p);
                float tw = lw * 0.65f;
                CornerTick(b0, b1, t0, tw, tick, forward, up);
                CornerTick(b1, b0, t1, tw, tick, forward, up);
                CornerTick(t0, t1, b0, tw, tick, forward, up);
                CornerTick(t1, t0, b1, tw, tick, forward, up);

                // 正面警告三角 + `!`
                var f = new Vector3(b.c, z0 + height * 0.5f, b.r - a);
                const float tri = 0.2f;
                var triCol = Alpha(b.gate ? Rgb(0xffd0c8) : Rgb(0xd8f0ff), 0.95f * p);
                var p1 = f + up * tri;
                var p2 = f + right * (tri * 1.1f) - up * (tri * 0.8f);
                var p3 = f - right * (tri * 1.1f) - up * (tri * 0.8f);
                Seg(p1, p2, lw * 0.7f, triCol, forward, up);
                Seg(p2, p3, lw * 0.7f, triCol, forward, up);
                Seg(p3, p1, lw * 0.7f, triCol, forward, up);
                BillQuad(f - up * (tri * 0.075f), right, up, lw * 1.4f, tri * 0.75f, triCol);
                BillDisc(f + up * (tri * 0.52f), right, up, lw * 0.9f, triCol);
            }
            Apply(_lineMesh, _lv, _lc, _lt);
            Apply(_faceMesh, _fv, _fc, _ft);
        }

        /// <summary>该点在画面上每格占多少像素（JS 的 `cam.scaleAt(c, r, z)`：把 (c, r) 与 (c+1, r) 投到屏幕上量差）。</summary>
        static float PixelsPerTile(Camera cam, float c, float r, float z)
        {
            var p0 = cam.WorldToScreenPoint(new Vector3(c, z, r));
            var p1 = cam.WorldToScreenPoint(new Vector3(c + 1f, z, r));
            return Vector2.Distance(new Vector2(p0.x, p0.y), new Vector2(p1.x, p1.y));
        }

        void CornerTick(Vector3 corner, Vector3 towardA, Vector3 towardB, float w, Color col,
            Vector3 forward, Vector3 up)
        {
            var p1 = Vector3.Lerp(corner, towardA, 0.18f);
            var p2 = Vector3.Lerp(corner, towardB, 0.18f);
            Seg(p1, corner, w, col, forward, up);
            Seg(corner, p2, w, col, forward, up);
        }

        /// <summary>按相机方向张开的棱线（ribbon）。</summary>
        void Seg(Vector3 p, Vector3 q, float halfW, Color col, Vector3 forward, Vector3 up)
        {
            var dir = q - p;
            if (dir.sqrMagnitude < 1e-10f) return;
            var perp = Vector3.Cross(dir, forward);
            if (perp.sqrMagnitude < 1e-8f) perp = Vector3.Cross(dir, up);
            if (perp.sqrMagnitude < 1e-8f) return;
            perp = perp.normalized * halfW;
            AddQuad(_lv, _lc, _lt, p - perp, p + perp, q + perp, q - perp, col);
            LineQuads++;
        }

        void BillQuad(Vector3 center, Vector3 right, Vector3 up, float w, float h, Color col)
        {
            var r = right * (w * 0.5f);
            var u = up * (h * 0.5f);
            AddQuad(_lv, _lc, _lt, center - r - u, center + r - u, center + r + u, center - r + u, col);
            LineQuads++;
        }

        void BillDisc(Vector3 center, Vector3 right, Vector3 up, float radius, Color col)
        {
            const int seg = 10;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                var p0 = center + right * (Mathf.Cos(a0) * radius) + up * (Mathf.Sin(a0) * radius);
                var p1 = center + right * (Mathf.Cos(a1) * radius) + up * (Mathf.Sin(a1) * radius);
                int b = _lv.Count;
                _lv.Add(center); _lv.Add(p0); _lv.Add(p1);
                _lc.Add(col); _lc.Add(col); _lc.Add(col);
                _lt.Add(b); _lt.Add(b + 1); _lt.Add(b + 2);
                LineQuads++;
            }
        }

        static void AddQuad(List<Vector3> vs, List<Color> cs, List<int> ts,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            int i = vs.Count;
            vs.Add(a); vs.Add(b); vs.Add(c); vs.Add(d);
            cs.Add(col); cs.Add(col); cs.Add(col); cs.Add(col);
            ts.Add(i); ts.Add(i + 1); ts.Add(i + 2);
            ts.Add(i); ts.Add(i + 2); ts.Add(i + 3);
        }

        static void Apply(Mesh mesh, List<Vector3> vs, List<Color> cs, List<int> ts)
        {
            mesh.Clear();
            if (vs.Count == 0) return;
            mesh.SetVertices(vs);
            mesh.SetColors(cs);
            mesh.SetTriangles(ts, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000, 100, 1000));
        }

        static Color Rgb(int rgb)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        static Color MixColor(int ar, int br, float t)
        {
            float k = Mathf.Clamp01(t);
            int rr = (int)Mathf.Round(((ar >> 16) & 255) + (((br >> 16) & 255) - ((ar >> 16) & 255)) * k);
            int gg = (int)Mathf.Round(((ar >> 8) & 255) + (((br >> 8) & 255) - ((ar >> 8) & 255)) * k);
            int bb = (int)Mathf.Round((ar & 255) + ((br & 255) - (ar & 255)) * k);
            return new Color(rr / 255f, gg / 255f, bb / 255f, 1f);
        }

        static Color Alpha(Color c, float a)
        {
            c.a = Mathf.Clamp01(a);
            return c;
        }
    }

    /// <summary>
    /// 吹风装置的气流（tiles.js `_drawFlow`）：沿 `rangeTiles` 每格 3 条 0.022 宽 × 0.28 长的贴地短线，
    /// 位置与透明度随时间沿出风方向流动（相位 `time·0.9 + k/3 + ((r·7+c·3)%10)/10`），加色混合。
    /// 顶点数在构建时固定，`SetTime` 每帧只改位置 / 顶点色。
    /// </summary>
    public sealed class PortBoardFlow : MonoBehaviour
    {
        struct Cell
        {
            public int r, c;
            public float h, dx, dy;
        }

        readonly List<Cell> _cells = new List<Cell>();
        Mesh _mesh;
        Vector3[] _pos;
        Color[] _cols;

        /// <summary>短线总数（每格 3 条；冒烟断言用）。</summary>
        public int Streaks { get; private set; }

        /// <summary>第一条短线的起点（冒烟断言动画用）。</summary>
        public Vector3 FirstVertex => _pos != null && _pos.Length > 0 ? _pos[0] : Vector3.zero;

        public int Init(BoardBuild build)
        {
            if (build?.devices != null)
                foreach (var d in build.devices)
                {
                    if (d.kind != "blower" || d.rangeTiles == null) continue;
                    float dx = d.dir == "LEFT" ? -1f : d.dir == "RIGHT" ? 1f : 0f;
                    float dy = d.dir == "UP" ? 1f : d.dir == "DOWN" ? -1f : 0f;
                    foreach (var raw in d.rangeTiles)
                    {
                        if (!(raw is List<object> rc) || rc.Count < 2) continue;
                        if (!(rc[0] is double rd) || !(rc[1] is double cd)) continue;
                        int r = (int)rd, c = (int)cd;
                        if (r == d.r && c == d.c) continue;
                        if (build.grid == null || r < 0 || r >= build.grid.Count
                            || c < 0 || c >= build.grid[r].Count) continue;
                        var tile = build.grid[r][c];
                        if (tile == null || !tile.drawn) continue;
                        _cells.Add(new Cell { r = r, c = c, h = (float)tile.h, dx = dx, dy = dy });
                    }
                }
            Streaks = _cells.Count * 3;
            if (Streaks == 0) return 0;
            _pos = new Vector3[Streaks * 4];
            _cols = new Color[Streaks * 4];
            var tris = new int[Streaks * 6];
            for (int i = 0; i < Streaks; i++)
            {
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
            }
            _mesh = new Mesh { name = "BoardFlow3D" };
            _mesh.MarkDynamic();
            _mesh.vertices = _pos;
            _mesh.colors = _cols;
            _mesh.triangles = tris;
            _mesh.bounds = new Bounds(Vector3.zero, new Vector3(1000, 100, 1000));
            gameObject.AddComponent<MeshFilter>().mesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Port/Additive");
            if (sh != null) mr.sharedMaterial = new Material(sh);
            SetTime(0f);
            return Streaks;
        }

        public void SetTime(float seconds)
        {
            if (_pos == null) return;
            const float half = 0.011f, len = 0.28f;
            var col = new Color(0.847f, 0.965f, 1f);   // 0xd8f6ff
            for (int i = 0; i < _cells.Count; i++)
            {
                var cell = _cells[i];
                for (int k = 0; k < 3; k++)
                {
                    float bias = ((cell.r * 7 + cell.c * 3) % 10) / 10f;
                    float ph = Mathf.Repeat(seconds * 0.9f + k / 3f + bias, 1f);
                    float ox = (k - 1) * 0.28f * (cell.dy != 0 ? 1f : 0f);
                    float oy = (k - 1) * 0.28f * (cell.dx != 0 ? 1f : 0f);
                    float x0 = cell.c + ox + cell.dx * (ph - 0.5f);
                    float y0 = cell.r + oy + cell.dy * (ph - 0.5f);
                    float x1 = x0 + cell.dx * len, y1 = y0 + cell.dy * len;
                    float px = -cell.dy * half, py = cell.dx * half;
                    float z = cell.h + 0.05f;
                    int vi = (i * 3 + k) * 4;
                    _pos[vi] = new Vector3(x0 - px, z, y0 - py);
                    _pos[vi + 1] = new Vector3(x0 + px, z, y0 + py);
                    _pos[vi + 2] = new Vector3(x1 + px, z, y1 + py);
                    _pos[vi + 3] = new Vector3(x1 - px, z, y1 - py);
                    var c2 = col;
                    c2.a = 0.32f * Mathf.Sin(ph * Mathf.PI);
                    _cols[vi] = _cols[vi + 1] = _cols[vi + 2] = _cols[vi + 3] = c2;
                }
            }
            _mesh.SetVertices(_pos);
            _mesh.SetColors(_cols);
        }
    }

    /// <summary>主题飘雪层：每帧把战斗秒喂给材质（下落与摆动在 `Port/BoardSnow` 的顶点着色器里算）。</summary>
    public sealed class PortThemeSnow : MonoBehaviour
    {
        Material _mat;

        public void Bind(Material mat) => _mat = mat;

        /// <summary>战斗秒（与官方特效同一个时钟）。</summary>
        public void SetTime(float seconds)
        {
            if (_mat != null) _mat.SetFloat("_TimeY", seconds);
        }
    }
}
