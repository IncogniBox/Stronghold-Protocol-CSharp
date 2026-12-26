// Stronghold.Sim / Render/VfxSystem.cs
//
// 逐行移植自 public/js/render/vfx/system.js（「官方特效」图层）：效果实例的份额上限与池化、延迟装载（LATE_START）、
// PauseAnotherEffect、预热队列、每帧 gather → 排序 → build → 合批，以及 boardViewProj / unityViewProj / heightfield
// 三个纯几何工具。原模块里 Pixi 容器（ground/over）、FxGL 的绘制与 WebGL 状态复位属于表现层，不在这里；
// GPU 侧只留 IFxGpu 接口（预热 / 上传 / 深度场 / 计数）供 Unity 层实现。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    /// <summary>system.js 的常量与纯函数。</summary>
    public static class VfxSystem
    {
        public static readonly string[] TIERS = { "off", "lite", "full" };

        /// <summary>每个档位同时存在的效果上限。</summary>
        public static readonly Dictionary<string, double> MAX_EFFECTS = new Dictionary<string, double>
        {
            ["lite"] = 90, ["full"] = 220,
        };

        /// <summary>每个档位同时存在的粒子总数上限。</summary>
        public static readonly Dictionary<string, double> MAX_PARTICLES = new Dictionary<string, double>
        {
            ["lite"] = 2500, ["full"] = 6000,
        };

        /// <summary>待装载的一次性效果最多可以迟开始多久（战斗秒）。</summary>
        public const double LATE_START = 0.6;

        /// <summary>每种 prefab 保留的已完成实例数上限。</summary>
        public const int POOL_MAX = 12;

        /// <summary>没有作者时长的一次性效果最多播放多久（战斗秒）。</summary>
        public const double ONE_SHOT_TTL = 4;

        /// <summary>没人拥有的循环效果最多存活多久（战斗秒）。</summary>
        public const double LOOP_TTL = 8;

        /// <summary>每帧用于预热 program / 贴图的真实毫秒数。</summary>
        public const double WARM_MS = 2;

        /// <summary>Unity 战斗帧 → 棋盘帧（x + 10, y + 9, −z）的列主序矩阵。</summary>
        public static float[] NewU2B()
        {
            var m = VfxMath.Mat4();
            m[10] = -1; m[12] = 10; m[13] = 9;
            return m;
        }

        public static readonly float[] U2B = NewU2B();

        static readonly float[] _vpb = VfxMath.Mat4();

        /// <summary>projection.js Camera 在 W × H 视口下的 board→clip 视投影（OpenGL 深度 [near, far]）。</summary>
        public static float[] BoardViewProj(ProjCamera cam, double W, double H, double near = 0.5, double far = 80, float[] outp = null)
        {
            var o = outp ?? VfxMath.Mat4();
            double t = cam.tilt * Math.PI / 180, s = DetMath.Sin(t), c = DetMath.Cos(t);
            double k = cam.scale * cam.dist;
            var P = cam.Position();
            double ax = 2 * cam.cx / W - 1, ay = 1 - 2 * cam.cy / H;
            double A = (far + near) / (far - near), B = -2 * far * near / (far - near);
            // 行：x = (2k/W)·r + ax·f，y = (2k/H)·u + ay·f，z = A·f (+B)，w = f；r = (1,0,0)，u = (0,c,s)，f = (0,s,−c)
            var rx = new[] { 2 * k / W, ax * s, -ax * c };
            var ry = new[] { 0.0, (2 * k / H) * c + ay * s, (2 * k / H) * s - ay * c };
            var rz = new[] { 0.0, A * s, -A * c };
            var rw = new[] { 0.0, s, -c };
            double Dot(double[] r) => r[0] * P.x + r[1] * P.y + r[2] * P.z;
            o[0] = (float)rx[0]; o[4] = (float)rx[1]; o[8] = (float)rx[2]; o[12] = (float)-Dot(rx);
            o[1] = (float)ry[0]; o[5] = (float)ry[1]; o[9] = (float)ry[2]; o[13] = (float)-Dot(ry);
            o[2] = (float)rz[0]; o[6] = (float)rz[1]; o[10] = (float)rz[2]; o[14] = (float)(-Dot(rz) + B);
            o[3] = (float)rw[0]; o[7] = (float)rw[1]; o[11] = (float)rw[2]; o[15] = (float)-Dot(rw);
            return o;
        }

        /// <summary>同上，输入点是 Unity 战斗帧。</summary>
        public static float[] UnityViewProj(ProjCamera cam, double W, double H, double near, double far, float[] outp = null)
            => VfxMath.Mat4Mul(BoardViewProj(cam, W, H, near, far, _vpb), U2B, outp);

        /// <summary>棋盘高度场三角形（格子顶面 + 抬高地格朝低处的墙），给 ZTest 材质的深度预通道。</summary>
        public static float[] Heightfield(Func<int, int, double> heightAt, int rows = 19, int cols = 21, double bias = 0.02)
        {
            var outp = new List<double>();
            double H(int r, int c)
            {
                if (r < 0 || c < 0 || r >= rows || c >= cols) return 0;
                double v = heightAt(r, c);
                if (double.IsNaN(v)) v = 0;
                return Math.Max(0, v);
            }
            void Quad(double[] a, double[] b, double[] c, double[] d)
            {
                outp.AddRange(a); outp.AddRange(b); outp.AddRange(c);
                outp.AddRange(a); outp.AddRange(c); outp.AddRange(d);
            }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double z = H(r, c) - bias;
                    Quad(new double[] { c - 0.5, r - 0.5, z }, new double[] { c + 0.5, r - 0.5, z },
                         new double[] { c + 0.5, r + 0.5, z }, new double[] { c - 0.5, r + 0.5, z });
                    // 朝更低邻格的墙（前与两侧：相机从 −y 方向看）
                    foreach (var d in new[] { new[] { -1, 0 }, new[] { 0, -1 }, new[] { 0, 1 }, new[] { 1, 0 } })
                    {
                        int dr = d[0], dc = d[1];
                        double zn = H(r + dr, c + dc) - bias;
                        if (zn >= z - 1e-3) continue;
                        if (dr == -1) Quad(new double[] { c - 0.5, r - 0.5, zn }, new double[] { c + 0.5, r - 0.5, zn }, new double[] { c + 0.5, r - 0.5, z }, new double[] { c - 0.5, r - 0.5, z });
                        else if (dr == 1) Quad(new double[] { c - 0.5, r + 0.5, zn }, new double[] { c + 0.5, r + 0.5, zn }, new double[] { c + 0.5, r + 0.5, z }, new double[] { c - 0.5, r + 0.5, z });
                        else if (dc == -1) Quad(new double[] { c - 0.5, r - 0.5, zn }, new double[] { c - 0.5, r + 0.5, zn }, new double[] { c - 0.5, r + 0.5, z }, new double[] { c - 0.5, r - 0.5, z });
                        else Quad(new double[] { c + 0.5, r - 0.5, zn }, new double[] { c + 0.5, r + 0.5, zn }, new double[] { c + 0.5, r + 0.5, z }, new double[] { c + 0.5, r - 0.5, z });
                    }
                }
            var arr = new float[outp.Count];
            for (int i = 0; i < arr.Length; i++) arr[i] = (float)outp[i];
            return arr;
        }

        /// <summary>两个绘制条目的顺序：排序层 → 排序序 → 渲染队列 → 由远到近 → 序号。</summary>
        public static int ByUnityOrder(FxEntry a, FxEntry b)
        {
            double d = a.layer - b.layer;
            if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
            d = a.order - b.order;
            if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
            d = (a.mat != null ? a.mat.queue : 0) - (b.mat != null ? b.mat.queue : 0);
            if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
            d = b.dist - a.dist;
            if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
            d = a.seq - b.seq;
            if (d != 0 && !double.IsNaN(d)) return d < 0 ? -1 : 1;
            return 0;
        }

        /// <summary>绘制条目的比较器（Array.prototype.sort 是稳定的，这里配 OrderBy 用）。</summary>
        public sealed class UnityOrderComparer : IComparer<FxEntry>
        {
            public int Compare(FxEntry a, FxEntry b) => ByUnityOrder(a, b);
        }

        public static readonly UnityOrderComparer UnityOrder = new UnityOrderComparer();

        public static bool IsTier(string t) => t == "off" || t == "lite" || t == "full";
    }

    /// <summary>system.js 里 FxLibrary 的最小接口（装载 / 查表 / 网格）。</summary>
    public interface IFxSystemLib
    {
        bool Available { get; }
        bool Has(string key);
        /// <summary>键在表里（值为 null 表示已知缺失）。</summary>
        bool Contains(string key);
        FxEffectDef Def(string key);
        void Load(string key, Action<FxEffectDef> done);
        PsMeshData Mesh(string key);
        void DropImages();
    }

    /// <summary>GPU 侧（原 FxGL）在 system.js 里用到的部分。</summary>
    public interface IFxGpu
    {
        void Program(string kind, VfxCompiledMaterial mat);
        bool Texture(string tex, bool lite);
        void SetHeightfield(float[] hf);
        void Upload(FrameData fd);
        int Draws { get; set; }
        int Tris { get; set; }
        int Programs { get; }
        int Textures { get; }
        double TexBytes { get; }
        void Destroy();
    }

    /// <summary>预热队列的一项：program（kind + 编译后的材质）或贴图。</summary>
    public sealed class FxWarmEntry
    {
        public string id, kind, tex;
        public VfxCompiledMaterial mat;
        public int? tries;
    }

    /// <summary>spawn 的选项（原 JS 的 opts）。</summary>
    public sealed class FxSpawnOpts
    {
        public bool loop, important;
        public uint? seed;
        public Action<FxEffect> track;
        public Action<FxEffect> onFinish;
        public object data, owner;
        public double skip;
    }

    /// <summary>官方特效层：拥有效果实例、按档位限额、池化、逐帧 gather 排序合批。</summary>
    public sealed class OfficialFx
    {
        // ---- 上下文 -------------------------------------------------------------------------------------
        public IFxSystemLib lib;
        public IFxGpu glr;
        public Func<ProjCamera> cam;
        public Func<double> nowMs = () => 0;

        public bool unsupported;
        public string tier;
        public readonly List<FxEffect> effects = new List<FxEffect>();
        public readonly List<FxHandle> pending = new List<FxHandle>();
        public double time;
        public int frameNo;
        public int prepared = -1;
        public int depthDone = -1;
        public readonly FrameData fd = new FrameData();
        public readonly List<FxEntry> ground = new List<FxEntry>();
        public readonly List<FxEntry> over = new List<FxEntry>();
        public bool needDepth;
        public int particles, dropped;
        public object hfSig;
        public bool paused;
        public readonly float[] vpB = VfxMath.Mat4();
        public readonly float[] vpU = VfxMath.Mat4();
        public readonly double[] camU = new double[3];
        public uint seed = 1;
        public readonly List<FxWarmEntry> warmQueue = new List<FxWarmEntry>();
        public readonly Dictionary<FxEffectDef, List<FxEffect>> pool = new Dictionary<FxEffectDef, List<FxEffect>>();
        public int pooled;
        public float[] hf;
        bool _warned;

        public OfficialFx(IFxSystemLib lib, Func<ProjCamera> cam = null, string tier = "off")
        {
            this.lib = lib;
            this.cam = cam;
            this.tier = VfxSystem.IsTier(tier) ? tier : "off";
        }

        public bool Available => lib.Available;

        /// <summary>是否真的在画：档位开着、文件在、上下文是 WebGL2。</summary>
        public bool Active => tier != "off" && !unsupported && lib.Available;

        public bool Lite => tier == "lite";

        public void SetTier(string t)
        {
            string tier2 = VfxSystem.IsTier(t) ? t : "off";
            if (tier2 == tier) return;
            bool wasLite = tier == "lite";
            tier = tier2;
            if (tier2 == "off") Clear();
            else if (wasLite != (tier2 == "lite")) Clear();
            if (wasLite != (tier2 == "lite")) pool.Clear();
        }

        double MaxParticles() => VfxSystem.MAX_PARTICLES.TryGetValue(tier, out var v) ? v : 5000;

        /// <summary>开始一个效果；返回句柄（装载完成前 effect 为 null），关闭 / 不在表里 / 超限时 null。</summary>
        public FxHandle Spawn(string key, FxPlace place = null, FxSpawnOpts opts = null)
        {
            opts = opts ?? new FxSpawnOpts();
            if (!Active || string.IsNullOrEmpty(key)) return null;
            string k = key.ToLowerInvariant();
            if (!lib.Has(k)) return null;
            double lim = VfxSystem.MAX_EFFECTS.TryGetValue(tier, out var l) ? l : 200;
            bool important = opts.loop || opts.important;
            if (k.StartsWith("plugin:", StringComparison.Ordinal)
                && (effects.Count + pending.Count >= Math.Min(128, lim) || particles >= MaxParticles()))
            { dropped++; return null; }
            if (!important && (effects.Count >= lim || particles >= MaxParticles())) { dropped++; return null; }
            var handle = new FxHandle(this, k, place ?? new FxPlace(), opts);
            var def = lib.Def(k);
            if (def != null) handle.Start(def);
            else if (lib.Contains(k)) return null; // 已知缺失
            else
            {
                handle.t0 = time;
                pending.Add(handle);
                lib.Load(k, d =>
                {
                    int i = pending.IndexOf(handle);
                    if (i < 0) return;
                    pending.RemoveAt(i);
                    if (d == null || handle.cancelled || !Active) return;
                    if (!important && time - handle.t0 > VfxSystem.LATE_START) return;
                    handle.Start(d);
                });
            }
            return handle;
        }

        public void Add(FxEffect fx)
        {
            double lim = VfxSystem.MAX_EFFECTS.TryGetValue(tier, out var l) ? l : 200;
            if (effects.Count >= lim * 1.25)
            {
                // 超过硬上限：最老的一次性效果被挤掉
                int i = effects.FindIndex(e => !e.def.loops);
                if (i >= 0) { var gone = effects[i]; effects.RemoveAt(i); gone.Kill(); }
            }
            effects.Add(fx);
        }

        /// <summary>推进所有效果 dt 战斗秒。</summary>
        public void Update(double dt)
        {
            double d = dt > 0 ? Math.Min(dt, 0.25) : 0;
            time += d;
            frameNo++;
            int w = 0, parts = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                var fx = effects[i];
                if (d > 0) fx.Update(d);
                if (fx.Done)
                {
                    if (fx.handle is FxHandle h) { h.effect = null; h.done = true; }
                    Recycle(fx);
                    continue;
                }
                foreach (var s in fx.sys) if (s != null) parts += s.count;
                effects[w++] = fx;
            }
            if (w < effects.Count) effects.RemoveRange(w, effects.Count - w);
            particles = parts;
            PauseOthers();
        }

        /// <summary>PauseAnotherEffect：同主人、同键的效果在它的 _preDelay 后不被绘制，直到它停止。</summary>
        void PauseOthers()
        {
            List<FxEffect> pausers = null;
            foreach (var fx in effects)
            {
                fx.pausedBy = false;
                if (fx.def.pauses.Count > 0 && fx.owner != null && fx.state == "play")
                    (pausers ?? (pausers = new List<FxEffect>())).Add(fx);
            }
            if (pausers == null) return;
            foreach (var p in pausers)
                foreach (var q in p.def.pauses)
                {
                    if (p.time < q.delay) continue;
                    foreach (var fx in effects)
                        if (fx != p && Equals(fx.owner, p.owner) && fx.def.key == q.key) fx.pausedBy = true;
                }
        }

        /// <summary>把若干 prefab 的 program / 贴图排进预热队列（每帧花 WARM_MS 上传）。</summary>
        public void Warm(IEnumerable<string> keys)
        {
            var seen = new HashSet<string>(warmQueue.Select(w => w.id));
            foreach (var key in keys)
            {
                var def = lib.Def(key);
                if (def == null) continue;
                void Add(string kind, object mi)
                {
                    if (mi == null) return;
                    var mat = def.BuildMaterial((int)NumOf(mi), Lite);
                    if (mat == null) return;
                    string id = kind + "|" + mat.key;
                    if (!seen.Contains(id))
                    {
                        seen.Add(id);
                        warmQueue.Add(new FxWarmEntry { id = id, kind = kind, mat = mat });
                    }
                    foreach (var t in mat.textures)
                        if (!string.IsNullOrEmpty(t.key) && !seen.Contains("t|" + t.key))
                        {
                            seen.Add("t|" + t.key);
                            warmQueue.Add(new FxWarmEntry { id = "t|" + t.key, tex = t.key, tries = 0 });
                        }
                }
                for (int i = 0; i < def.n; i++)
                {
                    var r = def.psr[i];
                    if (r != null && r.enabled && r.mode != "none")
                    {
                        Add(r.mode == "mesh" ? "mesh" : "quad", r.mats != null && r.mats.Count > 0 ? r.mats[0] : null);
                        if (def.ps[i] != null && def.ps[i].trail != null)
                            Add("strip", r.mats != null && r.mats.Count > 1 ? r.mats[1] : null);
                    }
                    var mesh = def.mesh[i];
                    if (mesh != null) foreach (var mi in mesh.mats) Add("mesh", mi);
                    foreach (var x in new object[] { def.skinned[i], def.trail[i], def.line[i] })
                    {
                        if (x == null) continue;
                        var mats = x is FxSkinnedR sk ? sk.mats : x is FxTrailR tr ? tr.mats : ((FxLineR)x).mats;
                        foreach (var mi in mats) Add("strip", mi);
                    }
                }
            }
        }

        public void WarmStep()
        {
            if (warmQueue.Count == 0 || glr == null) return;
            double t0 = nowMs();
            while (warmQueue.Count > 0 && nowMs() - t0 < VfxSystem.WARM_MS)
            {
                var w = warmQueue[0];
                warmQueue.RemoveAt(0);
                if (w.kind != null) glr.Program(w.kind, w.mat);
                else if (!glr.Texture(w.tex, Lite) && (w.tries = (w.tries ?? 0) + 1) < 120) warmQueue.Add(w);
            }
        }

        /// <summary>保留一个完成实例给同 prefab 下次播放（上限 _preloadCnt / POOL_MAX）。</summary>
        void Recycle(FxEffect fx)
        {
            if (fx.lite != Lite) return;
            if (!pool.TryGetValue(fx.def, out var list)) { list = new List<FxEffect>(); pool[fx.def] = list; }
            var src = fx.def.pe ?? fx.def.proj;
            double pre = src != null && src.TryGetValue("_preloadCnt", out var pv) && pv is double pd ? pd : double.NaN;
            if (double.IsNaN(pre) || pre == 0) pre = 2;
            double cap = Math.Min(VfxSystem.POOL_MAX, Math.Max(2, pre));
            if (list.Count < cap)
            {
                fx.handle = null; fx.track = null; fx.onFinish = null;
                list.Add(fx);
            }
        }

        /// <summary>取一个池化实例并重置（没有则 null）。</summary>
        public FxEffect Take(FxEffectDef def, uint seed)
        {
            if (!pool.TryGetValue(def, out var list) || list.Count == 0) return null;
            var fx = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            pooled++;
            return fx.Reset(seed);
        }

        /// <summary>清掉所有效果（战斗复位）。</summary>
        public void Clear()
        {
            foreach (var fx in effects) fx.Kill();
            effects.Clear();
            foreach (var h in pending) h.cancelled = true;
            pending.Clear();
        }

        /// <summary>棋盘高度（ZTest 材质的深度预通道），sig 变了才重建。</summary>
        public void SetGround(Func<int, int, double> heightAt, object sig = null, bool hasSig = false)
        {
            if (hasSig && Equals(sig, hfSig)) return;
            hfSig = sig;
            hf = VfxSystem.Heightfield(heightAt);
            glr?.SetHeightfield(hf);
        }

        /// <summary>建好这一帧的几何并按 pass 排序合批（每帧一次，由先画的 pass 触发）。</summary>
        public void Prepare(double W, double H, Action<FrameData> upload = null)
        {
            prepared = frameNo;
            var c = cam();
            VfxSystem.BoardViewProj(c, W, H, 0.5, c.dist + 60, vpB);
            VfxMath.Mat4Mul(vpB, VfxSystem.U2B, vpU);
            var P = c.Position();
            camU[0] = P.x - 10; camU[1] = P.y - 9; camU[2] = -P.z;
            var basis = VfxGeom.CameraBasis(c.tilt, camU, H, 2 * Math.Atan(H / 2 / Math.Max(1e-6, c.scale * c.dist)));
            fd.Reset();
            var g = ground; var o = over;
            g.Clear(); o.Clear();
            int seq = 0; bool depth = false;
            void Sink(FxEntry e)
            {
                e.seq = seq++;
                if (e.mat.zTest != null) depth = true;
                (e.ground ? g : o).Add(e);
            }
            foreach (var fx in effects) fx.Gather(basis, Sink);
            var gs = g.OrderBy(x => x, VfxSystem.UnityOrder).ToList();
            var os = o.OrderBy(x => x, VfxSystem.UnityOrder).ToList();
            ground.Clear(); ground.AddRange(gs);
            over.Clear(); over.AddRange(os);
            // 按绘制顺序写几何：同材质同 kind 的邻居并成一次 draw（它们的区间连续）
            int frameNo2 = frameNo;
            foreach (var list in new[] { ground, over })
            {
                int w = 0; FxEntry prev = null;
                for (int li = 0; li < list.Count; li++)
                {
                    var e = list[li];
                    var r = e.effect.Build(e, basis, fd, frameNo2);
                    if (r == null || r.count == 0) continue;
                    e.kind = r.kind; e.first = r.first; e.count = r.count;
                    if (prev != null && ReferenceEquals(prev.mat, e.mat) && prev.kind == e.kind && prev.ov == null && e.ov == null
                        && prev.meshKey == e.meshKey && prev.submesh == e.submesh
                        && prev.first + prev.count == e.first)
                    { prev.count += e.count; continue; }
                    list[w++] = e;
                    prev = e;
                }
                if (w < list.Count) list.RemoveRange(w, list.Count - w);
            }
            needDepth = depth;
            upload?.Invoke(fd);
            glr?.Upload(fd);
        }

        /// <summary>画一个 pass（Pixi 里被调用；这里只做限流后的准备 / 深度 / 绘制调用）。</summary>
        public void RenderPass(string pass, double W, double H)
        {
            if (!Active || (effects.Count == 0 && warmQueue.Count == 0)) return;
            if (glr == null) { unsupported = true; return; }
            try
            {
                if (pass == "ground" || prepared != frameNo) WarmStep();
                if (prepared != frameNo) Prepare(W, H);
                var items = pass == "over" ? over : ground;
                if (needDepth && depthDone != frameNo) { depthDone = frameNo; }
                _ = items;
            }
            catch (Exception err)
            {
                if (!_warned) { _warned = true; Console.Error.WriteLine("[fx] render failed " + err.Message); }
            }
        }

        public Dictionary<string, object> Stats()
        {
            int systems = 0;
            foreach (var fx in effects) foreach (var s in fx.sys) if (s != null && s.count > 0) systems++;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["tier"] = tier, ["available"] = Available, ["effects"] = (double)effects.Count,
                ["pending"] = (double)pending.Count, ["particles"] = (double)particles, ["reused"] = (double)pooled,
                ["systems"] = (double)systems, ["dropped"] = (double)dropped,
                ["draws"] = (double)(glr != null ? glr.Draws : 0),
                ["programs"] = (double)(glr != null ? glr.Programs : 0),
                ["textures"] = (double)(glr != null ? glr.Textures : 0),
                ["texMB"] = (double)(glr != null ? Math.Round(glr.TexBytes / 1048576) : 0),
            };
        }

        /// <summary>逐帧计数清零（draw 数是每帧的）。</summary>
        public void FrameStats()
        {
            if (glr == null) return;
            glr.Draws = 0; glr.Tris = 0;
        }

        /// <summary>GL 上下文丢失 / 恢复：丢掉 GPU 对象（惰性重建）。</summary>
        public void ContextLost()
        {
            glr = null;
            lib.DropImages();
        }

        public void Destroy()
        {
            Clear();
            try { glr?.Destroy(); } catch { /* 上下文可能已经没了 */ }
            glr = null;
        }

        static double NumOf(object v) => v is double d ? d : v is int i ? i : 0;
    }

    /// <summary>一个已开始（或待装载）的效果，wiring 保存的就是它。</summary>
    public sealed class FxHandle
    {
        public OfficialFx sys;
        public string key;
        public FxPlace placeArgs;
        public FxSpawnOpts opts;
        public FxEffect effect;
        public bool cancelled, done;
        public double t0;
        public List<FxHandle> children;
        public bool stopped;
        public bool stoppedHit;

        public FxHandle(OfficialFx sys, string key, FxPlace place, FxSpawnOpts opts)
        {
            this.sys = sys;
            this.key = key;
            placeArgs = place ?? new FxPlace();
            this.opts = opts;
        }

        public FxEffect Start(FxEffectDef def)
        {
            var s = sys;
            uint seed;
            if (opts.seed.HasValue) seed = opts.seed.Value;
            else
            {
                s.seed = unchecked(s.seed * 1103515245u + 12345u);
                seed = s.seed == 0 ? 1u : s.seed;
            }
            var fx = s.Take(def, seed) ?? new FxEffect(def, seed, s.Lite, 1, s.lib.Mesh);
            fx.Place(placeArgs);
            fx.track = opts.track;
            fx.owner = opts.owner;
            fx.handle = this;
            // 没人停的一次性效果有上限：作者的时长（加 linger），否则 ONE_SHOT_TTL；
            // 没人拥有的循环 prefab 最迟 LOOP_TTL 结束
            if (!opts.loop && !opts.important)
            {
                double? d = null;
                if (def.stats != null && def.stats.TryGetValue("duration", out var dv) && dv is double dd) d = dd;
                fx.ttl = def.isLoop ? VfxSystem.LOOP_TTL
                    : d.HasValue && !double.IsNaN(d.Value) && !double.IsInfinity(d.Value) && d.Value > 0
                        ? Math.Min(VfxSystem.ONE_SHOT_TTL * 2, d.Value + def.delayToPlay + 0.5)
                        : VfxSystem.ONE_SHOT_TTL;
            }
            fx.data = opts.data;
            if (opts.onFinish != null) fx.onFinish = opts.onFinish;
            // prefab 自带的链式效果（OnPlayEmitter）用同样的放置与主人开始；循环的那个跟着它一起停
            children = new List<FxHandle>();
            var own = new FxSpawnOpts
            {
                track = opts.track, data = opts.data, loop = opts.loop, important = opts.important, owner = opts.owner,
            };
            foreach (var e in def.onPlay)
                foreach (var k in e.keys)
                    if (k != def.key)
                    {
                        var c = s.Spawn(k, placeArgs, own);
                        if (c != null) children.Add(c);
                    }
            var prev = fx.onFinish;
            fx.onFinish = f =>
            {
                prev?.Invoke(f);
                StopChildren();
                foreach (var k in def.onFinish)
                    if (k != def.key)
                        s.Spawn(k, new FxPlace
                        {
                            pos = (double[])f.anchor.Clone(), yaw = f.yaw, mirror = f.mirror, groundZ = f.groundZ,
                        }, new FxSpawnOpts { track = opts.track, owner = opts.owner });
            };
            effect = fx;
            // 迟到的开始（技能的起手已经过了剪辑起点）：推进到它应在的位置
            if (opts.skip > 0) fx.Update(Math.Min(1, opts.skip));
            if (stopped) fx.Stop(stoppedHit);
            s.Add(fx);
            return fx;
        }

        public FxHandle Place(FxPlace o)
        {
            Merge(placeArgs, o);
            effect?.Place(o);
            return this;
        }

        public void Stop(bool hit = false)
        {
            stopped = true; stoppedHit = hit;
            cancelled = effect == null;
            effect?.Stop(hit);
            StopChildren();
        }

        public void Kill()
        {
            cancelled = true;
            effect?.Kill();
            if (children != null) foreach (var c in children) c.Kill();
        }

        /// <summary>循环的链式子效果随它一起停（一次性子效果自己播完）。</summary>
        void StopChildren()
        {
            if (children == null) return;
            foreach (var c in children)
                if (sys.lib.Def(c.key) != null && sys.lib.Def(c.key).isLoop) c.Stop();
        }

        public bool Alive => !cancelled && !done && (effect == null || !effect.Done);

        /// <summary>Object.assign(this.placeArgs, o)：只覆盖给出的键；null 的挂点旋转也照写。</summary>
        static void Merge(FxPlace target, FxPlace o)
        {
            if (o == null) return;
            if (o.pos != null) target.pos = (double[])o.pos.Clone();
            if (o.yaw.HasValue) target.yaw = o.yaw;
            if (o.pitch.HasValue) target.pitch = o.pitch;
            if (o.roll.HasValue) target.roll = o.roll;
            if (o.mirror.HasValue) target.mirror = o.mirror;
            if (o.flipY.HasValue) target.flipY = o.flipY;
            if (o.groundZ.HasValue) target.groundZ = o.groundZ;
            if (o.mountRot != null) target.mountRot = (double[])o.mountRot.Clone();
            else if (o.meanNullMountRot) { target.mountRot = null; target.meanNullMountRot = true; }
            if (o.rootRot != null) target.rootRot = (double[])o.rootRot.Clone();
            else if (o.meanNullRootRot) { target.rootRot = null; target.meanNullRootRot = true; }
        }
    }
}
