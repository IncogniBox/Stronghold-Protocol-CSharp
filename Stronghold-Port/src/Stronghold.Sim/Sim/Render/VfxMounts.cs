// Stronghold.Sim / Render/VfxMounts.cs
//
// 逐行移植自 public/js/render/vfx/mounts.js：官方特效在单位上的落点（皮肤挂点、朝向镜像、背面骨架、
// Graphic 的 −30° 倾角、骨骼跟随点的实时偏移）与挂点的世界旋转。纯函数；骨骼实时偏移用 IFxBoneView 注入
// （对应原工程 unit.view.boneOffset，render/units.js）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Stronghold.Sim
{
    /// <summary>骨骼跟随点的实时读数（原 JS 的 unit.view.boneOffset）。</summary>
    public interface IFxBoneView
    {
        /// <summary>找不到该骨骼时返回 null。</summary>
        FxBoneOut BoneOffset(List<string> bones, FxBoneOut outp, bool strike);
    }

    public sealed class FxBoneOut
    {
        public double x, up, angle;
        public double flip = 1;
    }

    public static class VfxMounts
    {
        /// <summary>各类挂点尝试的名字（不同皮肤叫法不同）。</summary>
        public static readonly Dictionary<string, string[]> POINT_NAMES = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["hit"] = new[] { "HitPoint", "Hit", "hitPoint" },
            ["muzzle"] = new[] { "Muzzle", "MuzzlePoint", "muzzle" },
            ["head"] = new[] { "HeadPoint", "HeadAnchor", "Head" },
        };

        static string[] Special(string n) => new[] { "Special" + n, "SpecialPoint" + n, "Special_" + n };

        /// <summary>画出来的模型面对的相机倾角（度）。</summary>
        public const double SKELETON_TILT = 30;

        static readonly double[] GRAPHIC_ROT = { -0.258819, 0, 0, 0.965926 };
        const double DEG = Math.PI / 180;

        /// <summary>ParticleEffect 落点（spawn location）对应的挂点种类；null = 脚下 / 地面。</summary>
        public static string SpawnKind(double spawn)
        {
            switch (spawn)
            {
                case 2: return "hit";
                case 3: case 6: return "muzzle";
                case 4: return "head";
                case 8: return "s0"; case 9: return "s1"; case 10: return "s2"; case 11: return "s3";
                default:
                    if (spawn >= 13 && spawn <= 16) return "s" + ((int)spawn - 9);
                    if (spawn >= 18 && spawn <= 25) return "s" + ((int)spawn - 10);
                    if (spawn >= 27 && spawn <= 34) return "s" + ((int)spawn - 11);
                    return null;
            }
        }

        /// <summary>落点同时也取其挂点旋转的种类（MUZZLE_POINT 与 Special 点）。</summary>
        public static string SpawnRotationKind(double spawn)
        {
            if (spawn == 3) return "muzzle";
            var k = SpawnKind(spawn);
            return k != null && k.Length > 0 && k[0] == 's' ? k : null;
        }

        /// <summary>落点给特效的旋转：'graphic'（FOOT/HIT/HEAD）、点种类（MUZZLE/Special），否则 null。</summary>
        public static string SpawnRotation(double spawn)
        {
            if (spawn == 1 || spawn == 2 || spawn == 4) return "graphic";
            return SpawnRotationKind(spawn);
        }

        /// <summary>单位的 Graphic 旋转（四元数 [x,y,z,w]）：皮肤的 graphic.rot，否则客户端固定的 −30° 绕 X。</summary>
        public static double[] GraphicRotation(Dictionary<string, object> skin, double[] outp = null)
        {
            var o = outp ?? new double[] { 0, 0, 0, 1 };
            var g = GetGraphicRot(skin, true) ?? GRAPHIC_ROT;
            o[0] = g[0]; o[1] = g[1]; o[2] = g[2]; o[3] = g[3];
            return o;
        }

        /// <summary>FollowMountPoint 的 MountPointType 对应的挂点种类。</summary>
        public static string MountKind(double type)
        {
            switch (type)
            {
                case 1: return "hit";
                case 2: return "muzzle";
                case 3: return "head";
                case 5: return "s0"; case 6: return "s1"; case 8: return "s2"; case 9: return "s3";
                default:
                    if (type >= 10 && type <= 29) return "s" + ((int)type - 6);
                    return null; // FOOT / UI / GROUND
            }
        }

        /// <summary>当前 index.json 的版本（≥2 时 skinShift 无事可做）。</summary>
        public static int IndexVersion = 1;

        public static void SetIndexVersion(double v)
            => IndexVersion = !double.IsNaN(v) && !double.IsInfinity(v) && Math.Floor(v) == v && v > 0 ? (int)v : 1;

        sealed class ShiftBox { public double[] value; }
        static readonly ConditionalWeakTable<object, ShiftBox> _fixes = new ConditionalWeakTable<object, ShiftBox>();

        /// <summary>挂点整体离脚的皮肤修正（84 个皮肤整格偏移），缓存。</summary>
        public static double[] SkinShift(Dictionary<string, object> skin)
        {
            if (skin == null || !skin.TryGetValue("points", out var pts) || pts == null || IndexVersion >= 2) return null;
            if (_fixes.TryGetValue(skin, out var cached)) return cached.value;
            double[] f = null;
            double[] refPos = null;
            bool head = false;
            var names = new List<string> { "HitPoint", "Hit", "HeadPoint" };
            if (pts is Dictionary<string, object> pm) names.AddRange(pm.Keys);
            foreach (var nm in names)
            {
                if (!(pts is Dictionary<string, object> pmm) || !pmm.TryGetValue(nm, out var pRaw)) continue;
                var p = pRaw as Dictionary<string, object>;
                var v = FirstDict(Get(p, "front"), Get(p, "all"), Get(p, "back"));
                if (v != null && Get(v, "pos") is List<object> pos && pos.Count >= 3 && pos.All(x => x is double))
                {
                    refPos = pos.Select(x => (double)x).ToArray();
                    head = nm.StartsWith("Head", StringComparison.Ordinal);
                    break;
                }
            }
            if (refPos != null)
            {
                double x = refPos[0], y = refPos[1], z = refPos[2];
                double yWant = -z * (head ? 1.3 : 0.9);
                if (Math.Abs(x) > 0.9 || y > 1.6 || y < -0.6) f = new[] { -x, yWant - y, 0 };
            }
            _fixes.Add(skin, new ShiftBox { value = f });
            return f;
        }

        /// <summary>某朝向下的皮肤挂点：{ pos, bones, rot, followRot } 或 null。</summary>
        public static Dictionary<string, object> SkinPoint(Dictionary<string, object> skin, string kind, bool back)
        {
            var pts = Get(skin, "points") as Dictionary<string, object>;
            if (pts == null || string.IsNullOrEmpty(kind)) return null;
            var names = kind[0] == 's' ? Special(kind.Substring(1))
                : POINT_NAMES.TryGetValue(kind, out var pn) ? pn : new string[0];
            foreach (var nm in names)
            {
                if (!pts.TryGetValue(nm, out var pRaw)) continue;
                var p = pRaw as Dictionary<string, object>;
                var front = Get(p, "front") as Dictionary<string, object>;
                var backD = Get(p, "back") as Dictionary<string, object>;
                var all = Get(p, "all") as Dictionary<string, object>;
                var f = (back ? backD : front) ?? all ?? front ?? backD;
                if (f == null || !(Get(f, "pos") is List<object> pos) || pos.Count < 3) continue;
                var other = ReferenceEquals(f, front) ? backD : front;
                List<string> bones = null;
                if (Get(f, "bone") is string bone)
                {
                    var otherBone = Get(other, "bone") as string;
                    bones = otherBone != null && otherBone != bone ? new List<string> { bone, otherBone } : new List<string> { bone };
                }
                double[] rot = null;
                if (Get(f, "rot") is List<object> rotL && rotL.Count == 4 && rotL.All(x => x is double d && !double.IsNaN(d) && !double.IsInfinity(d)))
                    rot = rotL.Select(x => (double)x).ToArray();
                bool followRot = bones != null && !(Get(f, "followRot") is bool fr && !fr);
                var sh = SkinShift(skin);
                double[] outPos = pos.Select(x => (double)x).ToArray();
                if (sh != null) outPos = new[] { outPos[0] + sh[0], outPos[1] + sh[1], outPos[2] + sh[2] };
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["pos"] = new List<object>(outPos.Select(x => (object)x)),
                    ["bones"] = bones == null ? null : new List<object>(bones.Select(x => (object)x)),
                    ["rot"] = rot == null ? null : new List<object>(rot.Select(x => (object)x)),
                    ["followRot"] = followRot,
                };
            }
            return null;
        }

        /// <summary>某朝向下的挂点偏移（Unity、单位根坐标系）；皮肤没有则 null。</summary>
        public static double[] PointOffset(Dictionary<string, object> skin, string kind, bool back)
        {
            var p = SkinPoint(skin, kind, back);
            return p == null ? null : ((List<object>)p["pos"]).Select(x => (double)x).ToArray();
        }

        static readonly FxBoneOut _bo = new FxBoneOut();

        /// <summary>骨骼跟随点的实时读数，或 null（没有模型 / 没有该骨骼）。</summary>
        static FxBoneOut LiveBone(Dictionary<string, object> p, Dictionary<string, object> unit)
        {
            var v = p != null && p["bones"] != null ? Get(unit, "view") as IFxBoneView : null;
            if (v == null) return null;
            var bones = ((List<object>)p["bones"]).Select(x => (string)x).ToList();
            var o = v.BoneOffset(bones, _bo, Truthy(Get(unit, "strike")));
            return o != null && !double.IsNaN(o.x) && !double.IsInfinity(o.x) && !double.IsNaN(o.up) && !double.IsInfinity(o.up) ? o : null;
        }

        /// <summary>单位某个挂点在世界（Unity 战斗帧）里的位置。</summary>
        public static double[] UnitPoint(Dictionary<string, object> skin, string kind, Dictionary<string, object> unit, double[] outp = null)
        {
            var o = outp ?? new double[3];
            double k = Get(unit, "scale") is double sc && !double.IsNaN(sc) && !double.IsInfinity(sc) ? sc : 1;
            o[0] = Num(Get(unit, "x")) - 10; o[1] = Num(Get(unit, "y")) - 9; o[2] = -(TruthyNum(Get(unit, "z")));
            var p = string.IsNullOrEmpty(kind) ? null : SkinPoint(skin, kind, Truthy(Get(unit, "back")));
            var b = p != null ? LiveBone(p, unit) : null;
            if (b != null)
            {
                double t = (Get(unit, "tilt") is double tl && !double.IsNaN(tl) && !double.IsInfinity(tl) ? tl : SKELETON_TILT) * DEG;
                o[0] += b.x; o[1] += b.up * Math.Cos(t); o[2] -= b.up * Math.Sin(t);
            }
            else if (p != null)
            {
                var pos = ((List<object>)p["pos"]).Select(x => (double)x).ToArray();
                o[0] += (Truthy(Get(unit, "left")) ? -pos[0] : pos[0]) * k;
                o[1] += pos[1] * k;
                o[2] += pos[2] * k;
            }
            else if (!string.IsNullOrEmpty(kind))
            {
                // 皮肤没有这个点：脚上一个合理的近似（hit ≈ 1/3 格高，muzzle 略高，head ×2）
                double h = kind == "head" ? 0.75 : kind == "muzzle" ? 0.4 : 0.3;
                o[1] += h * 0.866 * k; o[2] -= h * 0.5 * k;
            }
            return o;
        }

        public static double[] SpawnPoint(Dictionary<string, object> skin, double spawn, Dictionary<string, object> unit, double[] outp = null)
            => UnitPoint(skin, SpawnKind(spawn), unit, outp);

        public static double[] MountPoint(Dictionary<string, object> skin, double type, Dictionary<string, object> unit, double[] outp = null)
            => UnitPoint(skin, MountKind(type), unit, outp);

        /// <summary>挂点的世界旋转（Unity 四元数 [x,y,z,w]）；没有种类（GROUND / UI）返回 null。</summary>
        public static double[] MountRotation(Dictionary<string, object> skin, string kind, Dictionary<string, object> unit, double[] outp = null)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            var o = outp ?? new double[] { 0, 0, 0, 1 };
            var g = GetGraphicRot(skin, false) ?? GRAPHIC_ROT;
            var p = SkinPoint(skin, kind, Truthy(Get(unit, "back")));
            var b = p != null ? LiveBone(p, unit) : null;
            bool left = b != null ? b.flip < 0 : Truthy(Get(unit, "left"));
            // 点的局部旋转 l：骨骼转动时 Rz(角度) = (0,0,sin,cos)，否则用它自己的 rot
            double lx = 0, ly = 0, lz = 0, lw = 1;
            if (p != null && (bool)p["followRot"])
            {
                double ang = b != null && !double.IsNaN(b.angle) && !double.IsInfinity(b.angle) ? b.angle * DEG : 0;
                lz = Math.Sin(ang / 2); lw = Math.Cos(ang / 2);
            }
            else if (p != null && p["rot"] != null)
            {
                var r = ((List<object>)p["rot"]).Select(x => (double)x).ToArray();
                lx = r[0]; ly = r[1]; lz = r[2]; lw = r[3];
            }
            // g · Ry(left ? 180° : 0) · l，其中 Ry(180°) · l = (lz, lw, −lx, −ly)
            double fx = left ? lz : lx, fy = left ? lw : ly, fz = left ? -lx : lz, fw = left ? -ly : lw;
            double ax = g[0], ay = g[1], az = g[2], aw = g[3];
            o[0] = aw * fx + ax * fw + ay * fz - az * fy;
            o[1] = aw * fy - ax * fz + ay * fw + az * fx;
            o[2] = aw * fz + ax * fy - ay * fx + az * fw;
            o[3] = aw * fw - ax * fx - ay * fy - az * fz;
            return o;
        }

        static double[] GetGraphicRot(Dictionary<string, object> skin, bool everyFinite)
        {
            var g = Get(skin, "graphic") as Dictionary<string, object>;
            if (!(Get(g, "rot") is List<object> rot) || rot.Count != 4) return null;
            if (everyFinite && !rot.All(x => x is double d && !double.IsNaN(d) && !double.IsInfinity(d))) return null;
            return rot.Select(x => (double)x).ToArray();
        }

        static Dictionary<string, object> FirstDict(params object[] vals)
            => vals.OfType<Dictionary<string, object>>().FirstOrDefault();

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static double Num(object v) => v is double d ? d : v is int i ? i : 0;

        static double TruthyNum(object v) => v is double d && d != 0 && !double.IsNaN(d) ? d : 0;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }
    }
}
