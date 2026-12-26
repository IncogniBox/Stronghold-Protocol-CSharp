// Stronghold.Sim / Render/VfxClips.cs
//
// 逐行移植自 public/js/render/vfx/clips.js：官方战斗特效用到的 Animator / legacy Animation 剪辑（DESIGN §35.10）——
// 按 target 归组的曲线（compileClip）、按剪辑时间求值并交给 sink（sampleClip）、循环 / PingPong / 保持（clipTime）、
// 四元数 → Unity 欧拉角（quatToEuler，Z X Y 顺序）。预制体上不存在的对象（node: null）与 MonoBehaviour 字段跳过。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>sampleClip 的输出端（JS 的 sink）。</summary>
    public interface IClipSink
    {
        void Transform(object node, double[] pos, double[] rot, double[] scale, double[] euler);
        void Active(object node, bool on);
        void Material(object node, string type, string prop, int comp, double v);
        void Renderer(object node, string type, string path, double v);
        void System(object node, string path, double v);
    }

    /// <summary>一个 target 的 Transform 轨道（每个分量一条曲线，null = 该轴未被动画）。</summary>
    public sealed class ClipNodeTrack
    {
        public object node;
        public List<double[]>[] pos = new List<double[]>[3];
        public List<double[]>[] rot = new List<double[]>[4];
        public List<double[]>[] euler = new List<double[]>[3];
        public List<double[]>[] scale = new List<double[]>[3];
    }

    /// <summary>一条 m_IsActive 曲线。</summary>
    public sealed class ClipActive { public object node; public List<double[]> keys; }

    /// <summary>一条材质属性曲线。</summary>
    public sealed class ClipMaterial
    {
        public object node; public string type, prop; public int comp; public List<double[]> keys;
    }

    /// <summary>一条渲染器字段曲线。</summary>
    public sealed class ClipRenderer { public object node; public string type, path; public List<double[]> keys; }

    /// <summary>一条 ParticleSystem 字段曲线。</summary>
    public sealed class ClipSystem { public object node; public string path; public List<double[]> keys; }

    /// <summary>compileClip 的结果。</summary>
    public sealed class CompiledClip
    {
        public string name = "";
        public double length;
        public bool loop, pingPong, legacy;
        public readonly List<ClipNodeTrack> nodes = new List<ClipNodeTrack>();
        public readonly List<ClipActive> active = new List<ClipActive>();
        public readonly List<ClipMaterial> material = new List<ClipMaterial>();
        public readonly List<ClipRenderer> renderer = new List<ClipRenderer>();
        public readonly List<ClipSystem> system = new List<ClipSystem>();
    }

    public static class VfxClips
    {
        static readonly Dictionary<char, int> COMP = new Dictionary<char, int>
        {
            ['r'] = 0, ['g'] = 1, ['b'] = 2, ['a'] = 3, ['x'] = 0, ['y'] = 1, ['z'] = 2, ['w'] = 3,
        };

        static readonly HashSet<string> RENDERERS = new HashSet<string>(StringComparer.Ordinal)
        {
            "MeshRenderer", "ParticleSystemRenderer", "TrailRenderer", "LineRenderer", "SkinnedMeshRenderer", "SpriteRenderer",
        };

        static readonly Regex TransformRx = new Regex(
            "^(localPosition|localRotation|localEulerAnglesRaw|localEulerAngles|localEulerAnglesBaked|localScale)\\.([xyzw])$");
        static readonly Regex MaterialRx = new Regex("^material\\.([^.]+)(?:\\.([rgbaxyzw]))?$");

        static double NumOf(object v)
        {
            if (v is double d) return d;
            if (v is int i) return i;
            if (v == null) return 0;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p) ? p : double.NaN;
            return double.NaN;
        }

        /// <summary>JS 的 `Number(x) || 0`（NaN / 0 → 0）。</summary>
        static double NumOr0(object v)
        {
            double n = NumOf(v);
            return double.IsNaN(n) || n == 0 ? 0 : n;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is int i) return i != 0;
            if (v is string s) return s.Length > 0;
            return true;
        }

        static List<double[]> KeysOf(object v)
        {
            var outp = new List<double[]>();
            if (!(v is List<object> list)) return outp;
            foreach (var row in list)
            {
                if (!(row is List<object> ro)) { outp.Add(new double[0]); continue; }
                var r = new double[ro.Count];
                for (int i = 0; i < ro.Count; i++) r[i] = ro[i] is double d ? d : double.NaN;
                outp.Add(r);
            }
            return outp;
        }

        /// <summary>按 target 归组剪辑曲线。</summary>
        public static CompiledClip CompileClip(Dictionary<string, object> clip)
        {
            var outp = new CompiledClip
            {
                name = clip != null && clip.TryGetValue("name", out var nm) ? Convert.ToString(nm, CultureInfo.InvariantCulture) ?? "" : "",
                length = Math.Max(0, clip != null && clip.TryGetValue("length", out var ln) ? NumOr0(ln) : 0),
            };
            double wrap = clip != null && clip.TryGetValue("wrapMode", out var wm) ? NumOr0(wm) : 0;
            outp.loop = (clip != null && clip.TryGetValue("loop", out var lp) && Truthy(lp)) || wrap == 2;
            outp.pingPong = wrap == 4;
            outp.legacy = clip != null && clip.TryGetValue("legacy", out var lg) && Truthy(lg);
            var curves = clip != null && clip.TryGetValue("curves", out var cv) && cv is List<object> cl ? cl : null;
            if (curves == null) return outp;
            foreach (var raw in curves)
            {
                if (!(raw is Dictionary<string, object> cv2)) continue;
                if (!cv2.TryGetValue("node", out var node) || node == null) continue;
                if (!(cv2.TryGetValue("keys", out var keysObj) && keysObj is List<object> keysList && keysList.Count > 0)) continue;
                var keys = KeysOf(keysObj);
                string type = cv2.TryGetValue("type", out var tv) ? Convert.ToString(tv, CultureInfo.InvariantCulture) : null;
                string p = cv2.TryGetValue("property", out var pv) ? Convert.ToString(pv, CultureInfo.InvariantCulture) ?? "" : "";
                if (type == "Transform")
                {
                    var m = TransformRx.Match(p);
                    if (!m.Success) continue;
                    var t = FindNode(outp, node);
                    if (t == null)
                    {
                        t = new ClipNodeTrack { node = node };
                        outp.nodes.Add(t);
                    }
                    var slot = m.Groups[1].Value == "localPosition" ? t.pos
                        : m.Groups[1].Value == "localRotation" ? t.rot
                        : m.Groups[1].Value == "localScale" ? t.scale : t.euler;
                    slot[COMP[m.Groups[2].Value[0]]] = keys;
                }
                else if (type == "GameObject" && p == "m_IsActive")
                    outp.active.Add(new ClipActive { node = node, keys = keys });
                else if (RENDERERS.Contains(type ?? "") && p.StartsWith("material.", StringComparison.Ordinal))
                {
                    var m = MaterialRx.Match(p);
                    if (m.Success)
                    {
                        char compChar = m.Groups[2].Success ? m.Groups[2].Value[0] : '\0';
                        outp.material.Add(new ClipMaterial
                        {
                            node = node, type = type, prop = m.Groups[1].Value,
                            comp = compChar != '\0' ? COMP[compChar] : -1, keys = keys,
                        });
                    }
                }
                else if (RENDERERS.Contains(type ?? ""))
                    outp.renderer.Add(new ClipRenderer { node = node, type = type, path = p, keys = keys });
                else if (type == "ParticleSystem")
                    outp.system.Add(new ClipSystem { node = node, path = p, keys = keys });
            }
            return outp;
        }

        static ClipNodeTrack FindNode(CompiledClip c, object node)
        {
            foreach (var t in c.nodes)
                if (Equals(t.node, node)) return t;
            return null;
        }

        /// <summary>经过 t 秒时采样的剪辑时间。</summary>
        public static double ClipTime(CompiledClip c, double t)
        {
            if (!(c.length > 0)) return 0;
            if (c.pingPong)
            {
                double x = ((t % (2 * c.length)) + 2 * c.length) % (2 * c.length);
                return x > c.length ? 2 * c.length - x : x;
            }
            if (c.loop) return ((t % c.length) + c.length) % c.length;
            return Math.Min(Math.Max(0, t), c.length);
        }

        static readonly double[] _pos = { double.NaN, double.NaN, double.NaN };
        static readonly double[] _rot = { double.NaN, double.NaN, double.NaN, double.NaN };
        static readonly double[] _eul = { double.NaN, double.NaN, double.NaN };
        static readonly double[] _scl = { double.NaN, double.NaN, double.NaN };

        static bool Fill(double[] dst, List<double[]>[] keysArr, double t)
        {
            bool any = false;
            for (int i = 0; i < keysArr.Length; i++)
            {
                var k = keysArr[i];
                if (k != null) { dst[i] = VfxCurves.EvalCurve(k, t); any = true; }
                else dst[i] = double.NaN;
            }
            return any;
        }

        /// <summary>把编译好的剪辑在 elapsed 秒处求值，逐条交给 sink。</summary>
        public static void SampleClip(CompiledClip c, double t, IClipSink sink)
        {
            double ct = ClipTime(c, t);
            foreach (var tr in c.nodes)
            {
                bool hp = Fill(_pos, tr.pos, ct), hr = Fill(_rot, tr.rot, ct);
                bool he = Fill(_eul, tr.euler, ct), hs = Fill(_scl, tr.scale, ct);
                if (hr)
                {
                    // 四元数轨道：被动画的分量在这里，未动画的分量由 sink 用节点自身的值补
                    sink.Transform(tr.node, hp ? _pos : null, _rot, hs ? _scl : null, null);
                }
                else sink.Transform(tr.node, hp ? _pos : null, null, hs ? _scl : null, he ? _eul : null);
            }
            foreach (var a in c.active) sink.Active(a.node, VfxCurves.EvalCurve(a.keys, ct) > 0.5);
            foreach (var m in c.material) sink.Material(m.node, m.type, m.prop, m.comp, VfxCurves.EvalCurve(m.keys, ct));
            foreach (var r in c.renderer) sink.Renderer(r.node, r.type, r.path, VfxCurves.EvalCurve(r.keys, ct));
            foreach (var s in c.system) sink.System(s.node, s.path, VfxCurves.EvalCurve(s.keys, ct));
        }

        /// <summary>四元数的 Unity 欧拉角（度，Z X Y 顺序）写进 out[0..2]。</summary>
        public static double[] QuatToEuler(double[] q, double[] outp = null)
        {
            var o = outp ?? new double[3];
            double x = q[0], y = q[1], z = q[2], w = q[3];
            // 旋转矩阵（列向量约定）
            double m12 = 2 * (y * z - w * x);
            double m02 = 2 * (x * z + w * y), m22 = 1 - 2 * (x * x + y * y);
            double m10 = 2 * (x * y + w * z), m11 = 1 - 2 * (x * x + z * z);
            double sx = Math.Max(-1, Math.Min(1, -m12));
            double R = 180 / Math.PI;
            o[0] = FxMath.Asin(sx) * R;
            if (Math.Abs(sx) < 0.99999)
            {
                o[1] = DetMath.Atan2(m02, m22) * R;
                o[2] = DetMath.Atan2(m10, m11) * R;
            }
            else
            {
                // 万向锁：整个转角放在 y
                double m00 = 1 - 2 * (y * y + z * z), m20 = 2 * (x * z - w * y);
                o[1] = DetMath.Atan2(-m20, m00) * R;
                o[2] = 0;
            }
            return o;
        }
    }
}
