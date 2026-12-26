// unity/Port/Assets/Port/Editor/PortFxSmoke.cs
//
// 官方特效 prefab 管线的第一条冒烟：把 local-fx.json 的 prefab / 网格读进 Unity，
// 用已移植的 `OfficialFx` 播放一个真实技能特效，断言它真的产出了绘制几何（fd 里的四边形/网格/带）。
//
//   Unity.exe -batchmode -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortFxSmoke.Run
using System;
using System.Collections.Generic;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortFxSmoke
    {
        public static void Run()
        {
            try
            {
                var tables = PortData.LoadStreaming();
                var lib = new PortFxLibrary(tables);
                Check(lib.Available, "fx library available (local-fx.json)");

                const string key = "accast_attack_01_hit";
                Check(lib.Has(key), "prefab table has " + key);
                var def = lib.Def(key);
                Check(def != null, "prefab compiled " + key);
                Check(def.nodes != null && def.nodes.Count > 0, "prefab nodes");
                var meshKey = def.meshes != null && def.meshes.Count > 0 ? def.meshes[0] as string : null;
                Check(meshKey == null || lib.Mesh(meshKey) != null, "fx mesh " + meshKey);

                var cam = PortCameraRig.ViewCamera("normal", 640, 360);
                var sys = new OfficialFx(lib, () => cam, "full");
                Check(sys.Active, "official fx active (tier=full, lib available)");
                var handle = sys.Spawn(key, new FxPlace { pos = new double[] { -1, 0, 0 } });
                Check(handle != null, "spawn handle");
                for (int i = 0; i < 12; i++) sys.Update(1.0 / 30);
                sys.Prepare(640, 360);
                int geom = sys.fd.nq + sys.fd.nm + sys.fd.ns;
                Check(geom > 0, "fx produced draw geometry (quads=" + sys.fd.nq
                    + " meshes=" + sys.fd.nm + " strips=" + sys.fd.ns + ")");
                Check(sys.over.Count + sys.ground.Count > 0, "fx draw entries");

                // 朝向规则（JS _orient）：四面吸附 / 任意向 / 四方向 / FLIP_TWO_SIDE 翻面
                {
                    var fourRight = PortFxOfficialView.OrientOf(2, false, -1, false, 0, 0, 1, 0, true, false, 0, false);
                    Check(Math.Abs(fourRight.yaw) < 1e-9 && !fourRight.mirror && !fourRight.flipY, "fx orient four-dir right");
                    var fourUp = PortFxOfficialView.OrientOf(2, false, -1, false, 0, 0, 1, 1, true, false, 0, false);
                    Check(Math.Abs(fourUp.yaw - Math.PI / 2) < 1e-9, "fx orient four-dir snaps");
                    var anyDir = PortFxOfficialView.OrientOf(4, false, -1, false, 0, 0, 1, 1, true, false, 0, false);
                    Check(Math.Abs(anyDir.yaw - Math.PI / 4) < 1e-9, "fx orient any-dir");
                    var body = PortFxOfficialView.OrientOf(2, false, -1, false, 0, 0, 1, 0, true, true, Math.PI / 2, false);
                    Check(Math.Abs(body.yaw - Math.PI / 2) < 1e-9, "fx orient four-face body");
                    var mirror = PortFxOfficialView.OrientOf(1, false, -1, false, 0, 0, 0, 0, false, false, 0, true);
                    Check(mirror.mirror && !mirror.flipY, "fx orient flip mirror");
                    var flipY = PortFxOfficialView.OrientOf(1, false, 0, false, 0, 0, 0, 0, false, false, 0, true);
                    Check(flipY.flipY && !flipY.mirror, "fx orient flip flipY");
                }

                // 挂点 / 根旋转（JS _rotate）：HIT 用 Graphic 旋转、MUZZLE 用挂点旋转、其余单位阵
                {
                    var idx = new PortFxIndex(tables);
                    var skin = idx.Skin("char_498_inside");
                    Check(skin != null, "fx index skin");
                    PortFxOfficialView.RotateOf(2, skin, false, false, out var hitRoot, out var hitMount);
                    Check(hitRoot != null && hitMount == null
                        && Math.Abs(hitRoot[0] + 0.258819) < 1e-4 && Math.Abs(hitRoot[3] - 0.965926) < 1e-4,
                        "fx rotate hit graphic root");
                    PortFxOfficialView.RotateOf(3, skin, false, false, out var muzzleRoot, out var muzzleMount);
                    Check(muzzleRoot == null && muzzleMount != null && QuatLen(muzzleMount) > 0.999
                        && QuatLen(muzzleMount) < 1.001, "fx rotate muzzle mount");
                    PortFxOfficialView.RotateOf(3, skin, true, true, out _, out var muzzleBack);
                    Check(muzzleBack != null && QuatLen(muzzleBack) > 0.999, "fx rotate muzzle back left");
                    PortFxOfficialView.RotateOf(5, skin, false, false, out var otherRoot, out var otherMount);
                    Check(otherRoot != null && otherRoot[3] == 1 && otherMount == null, "fx rotate other identity");

                    // 挂点位置：HIT 点在脚上方（HIT 点的 pos 映射成高度 +row），骨骼读数时按骨骼位移
                    var pose = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["back"] = false, ["left"] = false, ["strike"] = false, ["scale"] = 1.0, ["view"] = null,
                    };
                    var hitAt = PortFxOfficialView.SpawnPosOf(2, skin, pose, 9, 9, 0.3);
                    Check(Math.Abs(hitAt.x - 9f) < 1e-3 && Math.Abs(hitAt.y - 0.549603f) < 1e-3
                        && Math.Abs(hitAt.z - 9.232324f) < 1e-3, "fx spawn hit point (" + hitAt + ")");
                    pose["view"] = new StubBoneView();
                    var muzzleAt = PortFxOfficialView.SpawnPosOf(3, skin, pose, 9, 9, 0.3);
                    Check(Math.Abs(muzzleAt.x - 9.5f) < 1e-3 && Math.Abs(muzzleAt.y - 0.55f) < 1e-3
                        && Math.Abs(muzzleAt.z - 9.433f) < 2e-3, "fx spawn muzzle bone (" + muzzleAt + ")");
                    // 跟随用的挂点位置：mount 1（HIT）与 spawn 2 同一点
                    var mountAt = PortFxOfficialView.MountPosOf(1, skin, pose, 9, 9, 0.3);
                    var hitSpawn = PortFxOfficialView.SpawnPosOf(2, skin, pose, 9, 9, 0.3);
                    Check(Math.Abs(mountAt.x - hitSpawn.x) < 1e-3 && Math.Abs(mountAt.y - hitSpawn.y) < 1e-3
                        && Math.Abs(mountAt.z - hitSpawn.z) < 1e-3, "fx mount point matches hit spawn");
                }

                // 弹道轨迹：直线 / Paracurve 抛物弧 / AmiyaS2 摆动
                {
                    var a = new Vector3(0, 0.3f, 0);
                    var b = new Vector3(0, 0.3f, 10);
                    var mid = PortProjectileMath.FlightPoint(a, b, false, default, false, default, 0.5, 0.5);
                    Check(Math.Abs(mid.z - 5f) < 1e-3 && Math.Abs(mid.y - 0.3f) < 1e-3, "projectile straight mid");
                    var mv = KitShared.M("class", "ParacurveMovement", "raiseHeight", 4.0);
                    Check(PortProjectileMath.Paracurve(mv, 0.3, 0.3, 10, 7, out var arc), "projectile paracurve");
                    var apex = PortProjectileMath.FlightPoint(a, b, true, arc, false, default, 0.5, 0.5);
                    Check(apex.y > 2f, "projectile arc rises (" + apex.y + ")");
                    var wmv = KitShared.M("class", "AmiyaS2Movement", "yAnimateOffset", 1.0, "yAnimateSpeed", 1.0);
                    Check(PortProjectileMath.WobbleOf(wmv, 3, out var wob), "projectile wobble");
                    var straight = PortProjectileMath.FlightPoint(a, b, false, default, false, default, 0.25, 0.25);
                    var wobPt = PortProjectileMath.FlightPoint(a, b, false, default, true, wob, 0.25, 0.25);
                    Check((wobPt - straight).sqrMagnitude > 1e-6f, "projectile wobble offsets");
                    // 回环速度 / 发射时特效 / 绳索
                    Check(Math.Abs(PortFx.ComeBackSpeed(KitShared.M("comeBack", 1.0, "speed", 10.0, "comeBackSpeedScale", 0.25)) - 2.5) < 1e-9,
                        "projectile come back speed");
                    Check(PortFx.ComeBackSpeed(KitShared.M("speed", 10.0)) == 0, "projectile no come back");
                    var idx2 = new PortFxIndex(tables);
                    Check(idx2.ProjectileOnStart("projectile_chr_logos_t").Count == 1
                        && idx2.ProjectileOnStart("projectile_chr_logos_t")[0] == "logos_talent_start_01",
                        "projectile on start keys");
                    Check(idx2.ProjectileRope("projectile_chr_inside") == null, "projectile no rope");
                }

                // 诊断：四边形顶点的包围盒 + 前几条绘制条目的材质
                {
                    float mnx = float.MaxValue, mny = float.MaxValue, mnz = float.MaxValue;
                    float mxx = float.MinValue, mxy = float.MinValue, mxz = float.MinValue;
                    var q = sys.fd.quad;
                    for (int i = 0; i < sys.fd.nq; i++)
                    {
                        int o = i * FrameData.QUAD_STRIDE;
                        float px = q[o], py = q[o + 1], pz = q[o + 2];
                        float ax = q[o + 3], ay = q[o + 4], az = q[o + 5];
                        float bx = q[o + 6], by = q[o + 7], bz = q[o + 8];
                        foreach (var s in new[] { -1f, 1f })
                        {
                            float x = px + ax * s + bx * s, y = py + ay * s + by * s, z = pz + az * s + bz * s;
                            mnx = Math.Min(mnx, x); mny = Math.Min(mny, y); mnz = Math.Min(mnz, z);
                            mxx = Math.Max(mxx, x); mxy = Math.Max(mxy, y); mxz = Math.Max(mxz, z);
                        }
                    }
                    Debug.Log("[fx] quad bbox x[" + mnx + "," + mxx + "] y[" + mny + "," + mxy + "] z[" + mnz + "," + mxz + "]");
                    float amin = 1, amax = 0;
                    for (int i = 0; i < sys.fd.nq; i++)
                    {
                        float a = q[i * FrameData.QUAD_STRIDE + 12];
                        amin = Math.Min(amin, a); amax = Math.Max(amax, a);
                    }
                    Debug.Log("[fx] quad alpha " + amin + ".." + amax);
                    var texUrl = lib.TextureUrl("fire_34-871848a0");
                    var probe = PortAssets.Texture(texUrl);
                    Debug.Log("[fx] tex " + texUrl + " -> " + (probe != null ? probe.width + "x" + probe.height : "null"));
                    int shown = 0;
                    foreach (var e in sys.over)
                    {
                        if (e == null || e.mat == null) continue;
                        var tex = e.mat.textures.Count > 0 ? e.mat.textures[0].key : null;
                        Debug.Log("[fx] entry kind=" + e.kind + " count=" + e.count + " src=" + e.mat.src + " dst=" + e.mat.dst
                            + " zTest=" + (e.mat.zTest ?? "-") + " tex=" + tex);
                        if (++shown >= 4) break;
                    }
                }

                // Unity 绘制层：建场景/相机，把同一个特效画进 port-officialfx.png
                int fdQuads = sys.fd.nq;
                int quads = 0, meshes = 0, entries = 0, stEntries = 0, tintEntries = 0, gainEntries = 0;
                int dissEntries = 0, rotEntries = 0, opEntries = 0;
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                    UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
                {
                    const int W = 640, H = 360;
                    var camGo = new GameObject("fxCam");
                    var cam2 = camGo.AddComponent<Camera>();
                    var p2 = PortCameraRig.ViewCamera("normal", W, H);
                    var rt = new RenderTexture(W, H, 24);
                    cam2.targetTexture = rt;
                    PortCameraRig.Apply(cam2, p2, W, H);

                    var viewGo = new GameObject("OfficialFx");
                    var view = viewGo.AddComponent<PortFxOfficialView>();
                    Check(Shader.Find("Port/FxBasic") != null, "fx basic shader available");
                    view.Init(tables, () => p2, W, H);
                    Check(view.Active, "official fx view active");
                    Check(view.Spawn(key, -1, 0, -0.3) != null, "view spawn");
                    for (int i = 0; i < 12; i++)
                    {
                        view.Sync(1f / 30f);
                        if (view.VisibleQuads > 0) { quads = view.VisibleQuads; entries = view.DrawEntries; }
                        if (view.VisibleMeshes > meshes) meshes = view.VisibleMeshes;
                        if (view.StEntries > stEntries) stEntries = view.StEntries;
                        if (view.TintedEntries > tintEntries) tintEntries = view.TintedEntries;
                        if (view.GainEntries > gainEntries) gainEntries = view.GainEntries;
                        if (view.DissolveEntries > dissEntries) dissEntries = view.DissolveEntries;
                        if (view.RotatedEntries > rotEntries) rotEntries = view.RotatedEntries;
                        if (view.OpacityEntries > opEntries) opEntries = view.OpacityEntries;
                    }
                    Check(view.VisibleQuads > 0, "official fx produced unity quads");
                    Check(meshes > 0 && view.SkippedMeshes == 0, "official fx produced unity meshes (" + meshes
                        + ", skipped=" + view.SkippedMeshes + ")");
                    Check(stEntries > 0, "material texture ST applied (" + stEntries + ")");
                    Check(gainEntries > 0, "material family gain applied (" + gainEntries + ")");
                    Check(dissEntries > 0, "dissolve entries drawn (" + dissEntries + ")");
                    cam2.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    tex.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;
                    var png = tex.EncodeToPNG();
                    System.IO.File.WriteAllBytes(
                        System.IO.Path.Combine(GetRoot(), "port-officialfx.png"), png);
                    var px = tex.GetPixels32();
                    int lit = 0, mx = 0;
                    for (int i = 0; i < px.Length; i++)
                    {
                        int s = px[i].r + px[i].g + px[i].b;
                        if (s > mx) mx = s;
                        if (px[i].r > 40 || px[i].g > 40 || px[i].b > 60) lit++;
                    }
                    Debug.Log("[fx] render lit=" + lit + " max=" + mx + " quads=" + view.VisibleQuads
                        + " meshes=" + view.VisibleMeshes + " strips=" + view.VisibleStrips + " entries=" + view.DrawEntries);
                    Check(lit > 30 && mx > 120, "official fx render too dark (lit=" + lit + " max=" + mx + ")");

                    // 诊断：换成不带贴图的 Cull Off 材质再画一张（排除贴图/混合因素，只看几何在画面里的位置与大小）。
                    // 不能用 Unlit/Color：它 Cull Back，而 billboard 四边形在 Unity 的绕序里是背面（JS 的 three.js 是右手系，
                    // 官方 fx 的着色器全部 Cull Off）。
                    var solid = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
                    foreach (var mr in viewGo.GetComponentsInChildren<MeshRenderer>())
                        if (mr != null) mr.sharedMaterial = solid;
                    cam2.Render();
                    RenderTexture.active = rt;
                    var tex2 = new Texture2D(W, H, TextureFormat.RGB24, false);
                    tex2.ReadPixels(new UnityEngine.Rect(0, 0, W, H), 0, 0);
                    tex2.Apply();
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(
                        System.IO.Path.Combine(GetRoot(), "port-officialfx-solid.png"), tex2.EncodeToPNG());
                    var px2 = tex2.GetPixels32();
                    int solidLit = 0;
                    for (int i = 0; i < px2.Length; i++)
                        if (px2[i].r > 40 || px2[i].g > 40 || px2[i].b > 60) solidLit++;
                    Debug.Log("[fx] solid lit=" + solidLit);
                    UnityEngine.Object.DestroyImmediate(tex2);
                    Check(solidLit > 200, "official fx geometry not on screen (solidLit=" + solidLit + ")");

                    UnityEngine.Object.DestroyImmediate(tex);
                    UnityEngine.Object.DestroyImmediate(rt);
                }

                // Disturb 家族（glsl.js disturbOrigin / disturbAnchor）：片元里按原始 UV 重采样，
                // 所以这两族的条目走 `_Family` 分支，UV 不能由 CPU 烘焙
                int disturbEntries = 0, disturbCdEntries = 0;
                {
                    const string anchorKey = "blaze2_attack_01_hit";
                    Check(lib.Has(anchorKey), "prefab table has " + anchorKey);
                    var anchorView = new GameObject("OfficialFxDisturb").AddComponent<PortFxOfficialView>();
                    anchorView.Init(tables, () => PortCameraRig.ViewCamera("normal", 320, 180), 320, 180);
                    Check(anchorView.Spawn(anchorKey, -1, 0, -0.3) != null, "disturb view spawn");
                    for (int i = 0; i < 12; i++)
                    {
                        anchorView.Sync(1f / 30f);
                        if (anchorView.DisturbEntries > disturbEntries) disturbEntries = anchorView.DisturbEntries;
                    }
                    Check(disturbEntries > 0, "disturb entries drawn (" + disturbEntries + ")");
                    Check(anchorView.VisibleQuads > 0, "disturb prefab produced quads");
                    UnityEngine.Object.DestroyImmediate(anchorView.gameObject);
                }
                // Disturb(CustomData)：自定义顶点流（uv3 / uv4）真的送进了片元
                {
                    const string cdKey = "acguad_skill_03_buff";
                    Check(lib.Has(cdKey), "prefab table has " + cdKey);
                    var cdView = new GameObject("OfficialFxDisturbCd").AddComponent<PortFxOfficialView>();
                    cdView.Init(tables, () => PortCameraRig.ViewCamera("normal", 320, 180), 320, 180);
                    Check(cdView.Spawn(cdKey, -1, 0, -0.3) != null, "disturb cd view spawn");
                    for (int i = 0; i < 24; i++)
                    {
                        cdView.Sync(1f / 30f);
                        if (cdView.DisturbCdEntries > disturbCdEntries) disturbCdEntries = cdView.DisturbCdEntries;
                    }
                    Check(disturbCdEntries > 0, "disturb custom-data entries drawn (" + disturbCdEntries + ")");
                    Check(cdView.VisibleQuads > 0, "disturb cd prefab produced quads");
                    UnityEngine.Object.DestroyImmediate(cdView.gameObject);
                }

                // Ram / Mask / Rim / Flipbook / Multiply：主纹理 + 贴图的简单组合（片元按原始 UV 自己套 _ST）
                int simpleEntries = 0;
                {
                    foreach (var simpleKey in new[]
                    {
                        "acnipe_skill_02_buff", "common_heal_range_01", "common_ignite_defense", "aglna2_attack_start_01",
                    })
                    {
                        if (!lib.Has(simpleKey)) continue;
                        var v = new GameObject("OfficialFxSimple").AddComponent<PortFxOfficialView>();
                        v.Init(tables, () => PortCameraRig.ViewCamera("normal", 320, 180), 320, 180);
                        v.Spawn(simpleKey, -1, 0, -0.3);
                        for (int i = 0; i < 20; i++)
                        {
                            v.Sync(1f / 30f);
                            if (v.SimpleEntries > simpleEntries) simpleEntries = v.SimpleEntries;
                        }
                        UnityEngine.Object.DestroyImmediate(v.gameObject);
                    }
                    Check(simpleEntries > 0, "simple family entries drawn (" + simpleEntries + ")");
                }

                Debug.Log("PORT-FX OK key=" + key + " nodes=" + def.nodes.Count
                    + " quads=" + fdQuads + " meshes=" + sys.fd.nm + " strips=" + sys.fd.ns
                    + " entries=" + entries
                    + " effects=" + sys.effects.Count + " particles=" + sys.particles
                    + " unityQuads=" + quads + " unityMeshes=" + meshes
                    + " st=" + stEntries + " tint=" + tintEntries + " gain=" + gainEntries
                    + " diss=" + dissEntries + " rot=" + rotEntries + " op=" + opEntries
                    + " dist=" + disturbEntries + " distCd=" + disturbCdEntries + " simple=" + simpleEntries);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-FX FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("mismatch: " + what);
        }

        static double QuatLen(double[] q)
            => Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);

        /// <summary>门槛用的骨骼读数：固定 (0.5, 0.5) 格偏移、0°。</summary>
        sealed class StubBoneView : IFxBoneView
        {
            public FxBoneOut BoneOffset(List<string> bones, FxBoneOut outp, bool strike)
            {
                outp.x = 0.5;
                outp.up = 0.5;
                outp.angle = 0;
                outp.flip = 1;
                return outp;
            }
        }

        static string GetRoot()
            => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", ".."));
    }
}
