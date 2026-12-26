// Stronghold.Sim / Render/VfxPsys.cs
//
// 逐行移植自 public/js/render/vfx/psys.js：一个小的 Unity ParticleSystem 解释器（DESIGN §35.5）——编译描述符
// （曲线烘好、枚举解析）、一个特效实例的粒子状态（struct-of-arrays，全部按 Float32Array 语义存 float）、
// 发射（rate over time / distance、bursts）、形状出生（shapes.js）、重力 / 力 / 速度 / 限速 / 继承速度 / 噪声、
// 生命周期内的尺寸 / 旋转 / 颜色、按速度的尺寸 / 旋转 / 颜色 / 生命、trail 顶点的环形历史、子发射器与 prewarm。
// 碰撞 / 触发 / 灯光 / 外力不搬（场景里没有碰撞体）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    // ---- 编译后的模块 ----------------------------------------------------------------------------------------

    /// <summary>一个编译后的 burst。</summary>
    public sealed class PsBurst
    {
        public double time;
        public VfxCurves.MinMax count;
        public int cycles;
        public double interval, prob;
    }

    public sealed class PsEmission
    {
        public VfxCurves.MinMax rate, rateDist;
        public readonly List<PsBurst> bursts = new List<PsBurst>();
    }

    /// <summary>size / rotation over lifetime（separateAxes 时 x / y / z 各自一条曲线）。</summary>
    public sealed class PsAxes
    {
        public bool sep;
        public VfxCurves.MinMax x, y, z;
    }

    public sealed class PsVelocity
    {
        public VfxCurves.MinMax x, y, z, ox, oy, oz, fx, fy, fz, radial, speed;
        public bool linear, orbital, hasRadial, world;
    }

    public sealed class PsClamp
    {
        public bool sep;
        public VfxCurves.MinMax mag, x, y, z, drag;
        public double dampen;
        public bool bySize, byVel, world;
    }

    public sealed class PsForce
    {
        public VfxCurves.MinMax x, y, z;
        public bool world, perFrame;
    }

    public sealed class PsInheritDef
    {
        public int mode;
        public VfxCurves.MinMax curve;
    }

    public sealed class PsNoise
    {
        public bool sep;
        public VfxCurves.MinMax x, y, z, scroll, pos, rot, size;
        public double freq;
        public bool damping;
        public int octaves;
        public double octMul, octScale;
    }

    public sealed class PsUV
    {
        public int tx, ty, rowMode, rowIndex, frames, timeMode;
        public bool row;
        public double fps, cycles, flipU, flipV;
        public double[] speedRange;
        public VfxCurves.MinMax over, start;
    }

    public sealed class PsSubDef
    {
        public object node;
        public int type, props;
        public double prob;
    }

    public sealed class PsTrailDef
    {
        public int mode, textureMode, ribbons;
        public double ratio, minDist;
        public VfxCurves.MinMax life, width;
        public bool world, die, sizeWidth, sizeLife, inheritColor;
        public VfxCurves.MinMaxColor colorLife, colorTrail;
    }

    public sealed class PsCustomStream
    {
        public int mode, n;
        public VfxCurves.MinMax[] v;
        public VfxCurves.MinMaxColor c;
    }

    public sealed class PsSizeBySpeed
    {
        public bool sep;
        public VfxCurves.MinMax x, y, z;
        public double[] range;
    }

    public sealed class PsColorBySpeed
    {
        public VfxCurves.MinMaxColor c;
        public double[] range;
    }

    public sealed class PsLifeBySpeed
    {
        public VfxCurves.MinMax curve;
        public double[] range;
    }

    /// <summary>一个描述符节点的 ParticleSystem（+ 渲染器）编译一次，实例共享。</summary>
    public sealed class PsDef
    {
        public Dictionary<string, object> raw;
        public double duration;
        public bool looping, prewarm, playOnAwake;
        public VfxCurves.MinMax startDelay;
        public double simSpeed;
        public int space, scalingMode, emitterVelocityMode;
        public uint seed;
        public int maxParticles;
        public VfxCurves.MinMax startLifetime, startSpeed, startSize, startSizeY, startSizeZ;
        public bool size3D;
        public VfxCurves.MinMax startRotation, startRotationX, startRotationY;
        public bool rot3D;
        public double randRotDir;
        public VfxCurves.MinMaxColor startColor;
        public VfxCurves.MinMax gravity;
        public VfxShape shape;
        public PsEmission emission;
        public PsAxes size, rotation;
        public VfxCurves.MinMaxColor color;
        public PsVelocity velocity;
        public PsClamp clamp;
        public PsForce force;
        public PsInheritDef inherit;
        public PsNoise noise;
        public PsUV uv;
        public List<PsSubDef> sub;
        public PsTrailDef trail;
        public PsCustomStream[] custom;
        public PsSizeBySpeed sizeBySpeed;
        public PsSizeBySpeed rotBySpeed;
        public PsColorBySpeed colorBySpeed;
        public PsLifeBySpeed lifeBySpeed;
        public Dictionary<string, object> renderer;
    }

    /// <summary>一帧的渲染矩阵与缩放模式的缩放（PSys.setFrame）。矩阵值按 JS 的 frame.m 原样读：写进 m 时才舍入到 float。</summary>
    public sealed class PsFrame
    {
        public double[] m;
        public double[] scale;
    }

    /// <summary>子发射器继承的父粒子属性。</summary>
    public sealed class PsInheritSrc
    {
        public int props;
        public double r, g, b, a, size, rot, life;
    }

    /// <summary>一个延迟的子发射器 burst。</summary>
    public sealed class PsPending
    {
        public double t;
        public int count;
        public double x, y, z;
        public PsInheritSrc inherit;
    }

    /// <summary>死后仍保留的 trail。</summary>
    public sealed class PsOrphan
    {
        public float[] pts;
        public int n;
        public double t, life;
        public uint seed;
        public double sx, r, g, b, a, ageAtDeath, plife;
        public int i = -1;
    }

    /// <summary>一个子发射器实例（由特效接线）。</summary>
    public sealed class PsChild
    {
        public PSys sys;
        public int type, props;
        public double prob;
    }

    public sealed class PSys
    {
        public const double MAX_STEP = 1.0 / 30;
        /// <summary>一个系统的活粒子上限（失控的 rate 不会分配更多）。</summary>
        public const int SYSTEM_CAP = 2000;
        /// <summary>每颗粒子 trail 保留的点数。</summary>
        public const int TRAIL_POINTS = 24;

        const double GRAVITY = 9.81;
        static readonly string[] FIELDS = { "px", "py", "pz", "vx", "vy", "vz", "tvx", "tvy", "tvz", "age", "life",
            "sx", "sy", "sz", "rx", "ry", "rz", "cr", "cg", "cb", "ca", "subAcc" };

        public PsDef def;
        public VfxRng rng;
        public double emissionScale;
        public bool isSub;
        public VfxCurves.MinMax rate;
        public VfxCurves.MinMax sizeX;
        public VfxCurves.MinMaxColor startColor;
        public int cap;
        public int count;
        public float[] px, py, pz, vx, vy, vz, tvx, tvy, tvz, age, life, sxArr, syArr, szArr, rx, ry, rz, cr, cg, cb, ca, subAcc;
        public uint[] seed;
        public float[] trailBuf;
        public ushort[] trailHead, trailLen;
        public readonly List<PsOrphan> orphans = new List<PsOrphan>();
        public readonly List<PsChild> children = new List<PsChild>();
        public readonly List<PsPending> pending = new List<PsPending>();
        public bool playing, emitting;
        public double time, delay, loopT;
        public int loops;
        public double acc, accDist;
        public int[] burstNext;
        public float[] m, inv;
        bool _invOk;
        public double[] scale = { 1, 1, 1 };
        public bool liveScale;
        public double[] pos = { 0, 0, 0 };
        public double[] prevPos;
        public double[] vel = { 0, 0, 0 };
        public double time0;
        public bool started, wasAlive;
        public int deaths;
        double[] _from;
        double _stepFrac0, _stepFrac1 = 1;

        static readonly ShapeOut _shape = new ShapeOut();
        static readonly ShapeCtx _ctx = new ShapeCtx();
        static readonly double[] _c4 = { 1, 1, 1, 1 };
        static readonly double[] _v3 = { 0, 0, 0 }, _w3 = { 0, 0, 0 };
        static readonly float[] _full = new float[16];

        public PSys(PsDef def, uint seed = 0, double emission = 1, bool sub = false, VfxRng rng = null)
        {
            this.def = def;
            this.rng = rng ?? new VfxRng(def.seed != 0 ? def.seed : (seed != 0 ? seed : 1));
            emissionScale = emission;
            isSub = sub;
            rate = def.emission != null ? def.emission.rate : null;
            sizeX = def.size != null ? def.size.x : null;
            startColor = def.startColor;
            cap = def.maxParticles;
            count = 0;
            px = new float[cap]; py = new float[cap]; pz = new float[cap];
            vx = new float[cap]; vy = new float[cap]; vz = new float[cap];
            tvx = new float[cap]; tvy = new float[cap]; tvz = new float[cap];
            age = new float[cap]; life = new float[cap];
            sxArr = new float[cap]; syArr = new float[cap]; szArr = new float[cap];
            rx = new float[cap]; ry = new float[cap]; rz = new float[cap];
            cr = new float[cap]; cg = new float[cap]; cb = new float[cap]; ca = new float[cap];
            subAcc = new float[cap];
            this.seed = new uint[cap];
            if (def.trail != null)
            {
                trailBuf = new float[cap * TRAIL_POINTS * 4];
                trailHead = new ushort[cap];
                trailLen = new ushort[cap];
            }
            burstNext = def.emission != null ? new int[def.emission.bursts.Count] : new int[0];
            m = VfxMath.Mat4();
            inv = VfxMath.Mat4();
            liveScale = def.space != 1 && def.scalingMode != 2;
        }

        public bool Alive => playing && (emitting || count > 0 || orphans.Count > 0 || pending.Count > 0);

        /// <summary>轴 k（0 x / 1 y / 2 z）的存储尺寸画出来的倍数：缩放模式的缩放（liveScale）否则 1。</summary>
        public double SizeScale(int k) => liveScale ? Math.Abs(scale[k]) : 1;

        static VfxCurves.MinMax Shallow(VfxCurves.MinMax s) => new VfxCurves.MinMax(null)
        {
            mode = s.mode, c = s.c, min = s.min, max = s.max, scalar = s.scalar, a = s.a, b = s.b, peak = s.peak,
        };

        static VfxCurves.MinMaxColor ShallowColor(VfxCurves.MinMaxColor s) => new VfxCurves.MinMaxColor(null)
        {
            mode = s.mode, c = s.c, min = s.min, max = s.max, a = s.a, b = s.b,
        };

        /// <summary>只给本实例替换一条曲线（clip 绑定，§35.10 'ParticleSystem' 路径）。</summary>
        public bool OverrideField(string path, object value)
        {
            double v = Num(value, 0);
            if (path == "EmissionModule.rateOverTime.scalar" && rate != null)
            {
                var c = CloneRate();
                if (c.mode == 0) c.c = v; else if (c.mode == 3) c.max = v; else c.scalar = v;
                return true;
            }
            if (path == "EmissionModule.rateOverTime.minScalar" && rate != null) { CloneRate().min = v; return true; }
            if (path == "SizeModule.curve.scalar" && sizeX != null)
            {
                var c = CloneSizeX();
                if (c.mode == 0) c.c = v; else if (c.mode == 3) c.max = v; else c.scalar = v;
                return true;
            }
            if (path != null)
            {
                int dot = path.LastIndexOf('.');
                if (dot > 0 && path.StartsWith("InitialModule.startColor.", StringComparison.Ordinal))
                {
                    string mid = path.Substring("InitialModule.startColor.".Length);
                    int j = mid.IndexOf('.');
                    if (j > 0)
                    {
                        string which = mid.Substring(0, j), ch = mid.Substring(j + 1);
                        int ci = "rgba".IndexOf(ch);
                        if ((which == "maxColor" || which == "minColor") && ch.Length == 1 && ci >= 0)
                        {
                            var c = CloneStartColor();
                            if (c.mode == 0)
                            {
                                if (ReferenceEquals(c.c, def.startColor.c)) c.c = (double[])c.c.Clone();
                                c.c[ci] = v;
                            }
                            else if (c.mode == 2)
                            {
                                if (which == "maxColor")
                                {
                                    if (ReferenceEquals(c.max, def.startColor.max)) c.max = (double[])c.max.Clone();
                                    c.max[ci] = v;
                                }
                                else
                                {
                                    if (ReferenceEquals(c.min, def.startColor.min)) c.min = (double[])c.min.Clone();
                                    c.min[ci] = v;
                                }
                            }
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        VfxCurves.MinMax CloneRate()
        {
            if (rate == null || ReferenceEquals(rate, def.emission.rate)) rate = Shallow(def.emission.rate);
            return rate;
        }

        VfxCurves.MinMax CloneSizeX()
        {
            if (sizeX == null || ReferenceEquals(sizeX, def.size.x)) sizeX = Shallow(def.size.x);
            return sizeX;
        }

        VfxCurves.MinMaxColor CloneStartColor()
        {
            if (startColor == null || ReferenceEquals(startColor, def.startColor)) startColor = ShallowColor(def.startColor);
            return startColor;
        }

        /// <summary>开始（或重开）：采样 start delay，prewarm 直接模拟一轮。`frame` 在第一步前放置它。</summary>
        public void Play(PsFrame frame = null)
        {
            Clear();
            playing = true;
            emitting = !isSub;
            time = 0;
            delay = def.prewarm ? 0 : Math.Max(0, def.startDelay.At(0, rng.Next()));
            loopT = 0; loops = 0; acc = 0; accDist = 0;
            Array.Clear(burstNext, 0, burstNext.Length);
            started = false;
            if (frame != null) SetFrame(frame);
            prevPos = null;
            if (def.prewarm && emitting)
            {
                // 像已经跑完一轮（Unity：prewarm 时 start delay 不生效）
                double d = def.duration;
                double t = 0;
                while (t < d - 1e-6) { double s = Math.Min(MAX_STEP, d - t); Step(s, true); t += s; }
                prevPos = null;
            }
        }

        /// <summary>停止发射；活粒子走完自己的生命（Unity 的 StopEmitting）。</summary>
        public void StopEmitting() { emitting = false; pending.Clear(); }

        /// <summary>立刻杀掉所有粒子（和孤立 trail）。</summary>
        public void Clear() { count = 0; orphans.Clear(); pending.Clear(); }

        /// <summary>本帧的渲染矩阵与发射器位置（见头注释）。</summary>
        public void SetFrame(PsFrame frame)
        {
            // JS 的 Float32Array.set / frame.m[12] 原值：矩阵舍入到 float，发射器位置取原值
            for (int i = 0; i < 16; i++) m[i] = (float)frame.m[i];
            _invOk = false;
            scale[0] = frame.scale[0]; scale[1] = frame.scale[1]; scale[2] = frame.scale[2];
            pos[0] = frame.m[12]; pos[1] = frame.m[13]; pos[2] = frame.m[14];
        }

        /// <summary>
        /// 渲染矩阵的逆；奇异的（缩放模式的零缩放）用空轴补成单位轴后求逆，使世界 → 局部 → 世界的转换
        /// 保住其它分量。
        /// </summary>
        public float[] Inverse()
        {
            if (!_invOk)
            {
                var mx = m;
                double det = mx[0] * ((double)mx[5] * mx[10] - (double)mx[6] * mx[9])
                    - mx[4] * ((double)mx[1] * mx[10] - (double)mx[2] * mx[9])
                    + mx[8] * ((double)mx[1] * mx[6] - (double)mx[2] * mx[5]);
                double k = Math.Max(Math.Max(FxMath.Hypot(mx[0], mx[1], mx[2]), FxMath.Hypot(mx[4], mx[5], mx[6])),
                    FxMath.Hypot(mx[8], mx[9], mx[10]));
                if (Math.Abs(det) > 1e-6 * k * k * k) VfxMath.Mat4InvertAffine(mx, inv);
                else VfxMath.Mat4InvertAffine(CompleteAxes(mx, _full), inv);
                _invOk = true;
            }
            return inv;
        }

        /// <summary>推进 dt 战斗秒（frame：本帧的渲染矩阵）。</summary>
        public void Update(double dt, PsFrame frame = null)
        {
            if (!playing) return;
            var prev = prevPos != null ? new[] { prevPos[0], prevPos[1], prevPos[2] } : null;
            if (frame != null) SetFrame(frame);
            double sdt = dt * def.simSpeed;
            if (prev != null && dt > 0)
            {
                vel[0] = (pos[0] - prev[0]) / dt; vel[1] = (pos[1] - prev[1]) / dt; vel[2] = (pos[2] - prev[2]) / dt;
            }
            else { vel[0] = vel[1] = vel[2] = 0; }
            _from = prev ?? new[] { pos[0], pos[1], pos[2] };
            double steps = Math.Max(1, Math.Ceiling(sdt / MAX_STEP - 1e-6));
            double h = sdt / steps;
            for (int i = 0; i < steps; i++)
            {
                _stepFrac0 = i / steps; _stepFrac1 = (i + 1) / steps;
                Step(h, false);
            }
            prevPos = new[] { pos[0], pos[1], pos[2] };
        }

        /// <summary>系统时间的一步 h 秒。</summary>
        void Step(double h, bool prewarm)
        {
            if (!(h > 0)) return;
            double t0 = time;
            time += h;
            Simulate(h, prewarm);
            if (pending.Count > 0)
            {
                int w = 0;
                for (int i = 0; i < pending.Count; i++)
                {
                    var p = pending[i];
                    p.t -= h;
                    if (p.t <= 0) EmitAt(p.count, p.x, p.y, p.z, p.inherit);
                    else pending[w++] = p;
                }
                pending.RemoveRange(w, pending.Count - w);
            }
            if (!emitting) return;
            double local0 = t0 - delay, local1 = time - delay;
            if (local1 < 0) return;
            if (def.emission == null)
            {
                // 不发射的系统（只是计时的父节点）也随 duration 结束
                if (!def.looping && local1 >= def.duration) emitting = false;
                return;
            }
            double a = Math.Max(0, local0), b = local1;
            if (!started) { started = true; a = 0; }
            double D = def.duration;
            while (a < b)
            {
                double loopStart = loops * D;
                double segEnd = Math.Min(b, loopStart + D);
                double la = a - loopStart, lb = segEnd - loopStart;
                EmitSpan(la, lb, b - a > 0 ? (segEnd - a) / (b - a) : 1, prewarm);
                a = segEnd;
                if (segEnd >= loopStart + D - 1e-9)
                {
                    if (!def.looping) { emitting = false; break; }
                    loops++;
                    Array.Clear(burstNext, 0, burstNext.Length);
                }
            }
        }

        /// <summary>一轮循环里 la → lb 的发射。</summary>
        void EmitSpan(double la, double lb, double share, bool prewarm)
        {
            var E = def.emission;
            double D = def.duration;
            double tau = Math.Min(1, lb / D);
            double span = lb - la;
            int n = 0;
            double rateV = this.rate.At(tau, rng.Next()) * emissionScale;
            if (rateV > 0)
            {
                acc += rateV * span;
                n = (int)Math.Floor(acc);
                acc -= n;
            }
            int nd = 0;
            double rd = E.rateDist.peak > 0 ? E.rateDist.At(tau, rng.Next()) * emissionScale : 0;
            if (rd > 0 && !prewarm && prevPos != null)
            {
                double f0 = _stepFrac0, f1 = _stepFrac1;
                var fr = _from;
                double dx = (pos[0] - fr[0]) * (f1 - f0), dy = (pos[1] - fr[1]) * (f1 - f0), dz = (pos[2] - fr[2]) * (f1 - f0);
                accDist += rd * Math.Sqrt(dx * dx + dy * dy + dz * dz);
                nd = (int)Math.Floor(accDist);
                accDist -= nd;
            }
            int total = n + nd;
            for (int i = 0; i < total; i++)
            {
                // 摊到这一步里：第 i 颗是这一步的 (n−i)/n 那么旧，放在发射器运动轨迹上
                double f = (double)(i + 1) / total;
                Spawn(tau, (1 - f) * span, f, 0, 0, null, false, 0, 0, 0);
            }
            for (int bi = 0; bi < E.bursts.Count; bi++)
            {
                var B = E.bursts[bi];
                for (;;)
                {
                    int k = burstNext[bi];
                    if (B.cycles > 0 && k >= B.cycles) break;
                    double tf = B.time + k * B.interval;
                    if (tf >= D && k > 0) break;
                    if (tf > lb + 1e-9) break;
                    burstNext[bi] = k + 1;
                    if (tf < la - 1e-9 && !(la == 0 && tf <= 1e-9)) continue;   // 不发射期间错过了（晚开始）
                    if (B.prob < 1 && rng.Next() >= B.prob) continue;
                    int c = JsRound(B.count.At(Math.Min(1, tf / D), rng.Next()) * emissionScale);
                    for (int i = 0; i < c; i++) Spawn(tau, Math.Max(0, lb - tf), 1, i, c, null, false, 0, 0, 0);
                }
            }
        }

        /// <summary>在一个点发射 count 颗（子发射器）：x / y / z 是世界坐标。</summary>
        void EmitAt(int count, double x, double y, double z, PsInheritSrc inherit)
        {
            for (int i = 0; i < count; i++)
                Spawn(Math.Min(1, time / def.duration), 0, 1, i, count, inherit, true, x, y, z);
        }

        /// <summary>父粒子（死亡 / 出生）触发的子发射器：在这一点上爆发。</summary>
        public void Trigger(double x, double y, double z, PsInheritSrc inherit)
        {
            if (!playing) { playing = true; emitting = false; started = true; }
            var E = def.emission;
            if (E == null) return;
            foreach (var B in E.bursts)
            {
                if (B.prob < 1 && rng.Next() >= B.prob) continue;
                int cycles = B.cycles > 0 ? B.cycles : 1;
                for (int k = 0; k < cycles; k++)
                {
                    int c = JsRound(B.count.At(0, rng.Next()) * emissionScale);
                    double t = B.time + k * B.interval;
                    if (c <= 0) continue;
                    if (t <= 1e-6) EmitAt(c, x, y, z, inherit);
                    else pending.Add(new PsPending { t = t, count = c, x = x, y = y, z = z, inherit = inherit });
                }
            }
        }

        /// <summary>
        /// 出生一颗粒子。tau：系统归一化时间；age：初始年龄（秒）；f：这一步里的位置 0…1；
        /// (bi, bc)：burst 中的序号与总数；inherit：子发射器的父；ex/ey/ez：世界发射点。
        /// </summary>
        int Spawn(double tau, double age, double f, int bi, int bc, PsInheritSrc inherit, bool hasPoint, double ex, double ey, double ez)
        {
            if (count >= def.maxParticles || count >= SYSTEM_CAP) return -1;
            int i = count++;
            uint s = rng.Seed();
            seed[i] = s;
            double lifeV = def.startLifetime.At(tau, VfxRand.HashRand(s, VfxRand.RF.LIFETIME));
            if (def.lifeBySpeed != null)
            {
                double sp = FxMath.Hypot(vel[0], vel[1], vel[2]);
                double[] r = def.lifeBySpeed.range;
                lifeV *= def.lifeBySpeed.curve.At(Math.Min(1, Math.Max(0, (sp - r[0]) / ((r[1] - r[0]) == 0 ? 1 : (r[1] - r[0])))),
                    VfxRand.HashRand(s, VfxRand.RF.LIFE_SPEED));
            }
            if (inherit != null && (inherit.props & 8) != 0) lifeV *= Falsy(inherit.life) ? 1 : inherit.life;
            if (!(lifeV > 0)) { count--; return -1; }
            life[i] = (float)lifeV;
            age = Math.Min(age, lifeV * 0.999);
            ageF(i, age);
            double speed = def.startSpeed.At(tau, VfxRand.HashRand(s, VfxRand.RF.SPEED));
            // 尺寸（世界空间系统按出生时缩放模式的缩放，Shape 模式除外；局部空间系统的尺寸画时乘当时的 scale）
            int sk = def.scalingMode == 2 || liveScale ? 1 : 0;
            double scx = sk != 0 ? 1 : Math.Abs(scale[0]);
            double scy = sk != 0 ? 1 : Math.Abs(scale[1]);
            double scz = sk != 0 ? 1 : Math.Abs(scale[2]);
            double sxV = def.startSize.At(tau, VfxRand.HashRand(s, VfxRand.RF.SIZE));
            double syV = sxV, szV = sxV;
            if (def.size3D)
            {
                syV = def.startSizeY.At(tau, VfxRand.HashRand(s, VfxRand.RF.SIZE_Y));
                szV = def.startSizeZ.At(tau, VfxRand.HashRand(s, VfxRand.RF.SIZE_Z));
            }
            if (inherit != null && (inherit.props & 2) != 0) { sxV *= inherit.size; syV *= inherit.size; szV *= inherit.size; }
            sxArr[i] = (float)(sxV * scx); syArr[i] = (float)(syV * scy); szArr[i] = (float)(szV * scz);
            // 旋转（弧度）；一部分粒子镜像
            double dir = def.randRotDir > 0 && VfxRand.HashRand(s, VfxRand.RF.ROT_DIR) < def.randRotDir ? -1 : 1;
            rz[i] = (float)(def.startRotation.At(tau, VfxRand.HashRand(s, VfxRand.RF.ROT)) * dir
                + (inherit != null && (inherit.props & 4) != 0 ? inherit.rot : 0));
            rx[i] = def.rot3D ? (float)(def.startRotationX.At(tau, VfxRand.HashRand(s, VfxRand.RF.ROT_X)) * dir) : 0f;
            ry[i] = def.rot3D ? (float)(def.startRotationY.At(tau, VfxRand.HashRand(s, VfxRand.RF.ROT_Y)) * dir) : 0f;
            // 颜色
            startColor.At(tau, VfxRand.HashRand(s, VfxRand.RF.COLOR), _c4);
            if (inherit != null && (inherit.props & 1) != 0)
            {
                _c4[0] *= inherit.r; _c4[1] *= inherit.g; _c4[2] *= inherit.b; _c4[3] *= inherit.a;
            }
            cr[i] = (float)_c4[0]; cg[i] = (float)_c4[1]; cb[i] = (float)_c4[2]; ca[i] = (float)_c4[3];
            subAcc[i] = 0;
            // shape → 系统局部的位置 / 方向
            _ctx.time = time; _ctx.tau = tau; _ctx.index = bi; _ctx.count = bc;
            def.shape.Sample(rng, _ctx, _shape);
            double ppx = _shape.px, ppy = _shape.py, ppz = _shape.pz;
            double vvx = _shape.dx * speed, vvy = _shape.dy * speed, vvz = _shape.dz * speed;
            if (def.scalingMode == 2) { ppx *= scale[0]; ppy *= scale[1]; ppz *= scale[2]; }
            var mx = m;
            if (hasPoint)
            {
                // 子发射器的点（世界）：形状偏移保持在系统的朝向里
                if (def.space == 1)
                {
                    VfxMath.Mat4Dir(mx, ppx, ppy, ppz, _v3);
                    ppx = ex + _v3[0]; ppy = ey + _v3[1]; ppz = ez + _v3[2];
                    VfxMath.Mat4Dir(mx, vvx, vvy, vvz, _v3); vvx = _v3[0]; vvy = _v3[1]; vvz = _v3[2];
                }
                else
                {
                    VfxMath.Mat4Point(Inverse(), ex, ey, ez, _w3);
                    ppx += _w3[0]; ppy += _w3[1]; ppz += _w3[2];
                }
            }
            else if (def.space == 1)
            {
                // 世界空间：现在经渲染矩阵；沿这一步的发射器运动
                VfxMath.Mat4Point(mx, ppx, ppy, ppz, _v3);
                var fr = _from;
                if (fr != null && f < 1)
                {
                    double k = 1 - (_stepFrac0 + (_stepFrac1 - _stepFrac0) * f);
                    _v3[0] -= (pos[0] - fr[0]) * k; _v3[1] -= (pos[1] - fr[1]) * k; _v3[2] -= (pos[2] - fr[2]) * k;
                }
                ppx = _v3[0]; ppy = _v3[1]; ppz = _v3[2];
                VfxMath.Mat4Dir(mx, vvx, vvy, vvz, _v3);
                if (def.scalingMode == 2)
                {
                    double l0 = FxMath.Hypot(vvx, vvy, vvz), l1 = FxMath.Hypot(_v3[0], _v3[1], _v3[2]);
                    if (Falsy(l1)) l1 = 1;
                    _v3[0] *= l0 / l1; _v3[1] *= l0 / l1; _v3[2] *= l0 / l1;
                }
                vvx = _v3[0]; vvy = _v3[1]; vvz = _v3[2];
            }
            // 继承速度（初始）：发射器世界速度 × 曲线
            if (def.inherit != null && def.inherit.mode == 0)
            {
                double k = def.inherit.curve.At(tau, VfxRand.HashRand(s, VfxRand.RF.INHERIT));
                if (k != 0)
                {
                    if (def.space == 1) { vvx += vel[0] * k; vvy += vel[1] * k; vvz += vel[2] * k; }
                    else
                    {
                        VfxMath.Mat4Dir(Inverse(), vel[0] * k, vel[1] * k, vel[2] * k, _v3);
                        vvx += _v3[0]; vvy += _v3[1]; vvz += _v3[2];
                    }
                }
            }
            double a0 = ageF(i);
            px[i] = (float)(ppx + vvx * a0); py[i] = (float)(ppy + vvy * a0); pz[i] = (float)(ppz + vvz * a0);
            vx[i] = (float)vvx; vy[i] = (float)vvy; vz[i] = (float)vvz;
            tvx[i] = (float)vvx; tvy[i] = (float)vvy; tvz[i] = (float)vvz;
            if (trailLen != null) { trailLen[i] = 0; trailHead[i] = 0; }
            return i;
        }

        // Float32Array 语义的读写（写入即舍入）
        void ageF(int i, double v) => age[i] = (float)v;
        double ageF(int i) => age[i];

        /// <summary>把粒子 j 拷进槽 i（用最后一个交换删除）。</summary>
        void Move(int i, int j)
        {
            px[i] = px[j]; py[i] = py[j]; pz[i] = pz[j];
            vx[i] = vx[j]; vy[i] = vy[j]; vz[i] = vz[j];
            tvx[i] = tvx[j]; tvy[i] = tvy[j]; tvz[i] = tvz[j];
            age[i] = age[j]; life[i] = life[j];
            sxArr[i] = sxArr[j]; syArr[i] = syArr[j]; szArr[i] = szArr[j];
            rx[i] = rx[j]; ry[i] = ry[j]; rz[i] = rz[j];
            cr[i] = cr[j]; cg[i] = cg[j]; cb[i] = cb[j]; ca[i] = ca[j];
            subAcc[i] = subAcc[j];
            seed[i] = seed[j];
            if (trailBuf != null)
            {
                const int P = TRAIL_POINTS * 4;
                Array.Copy(trailBuf, j * P, trailBuf, i * P, P);
                trailHead[i] = trailHead[j]; trailLen[i] = trailLen[j];
            }
        }

        /// <summary>粒子 i 的世界坐标写进 out。</summary>
        public double[] WorldPos(int i, double[] outp)
        {
            if (def.space == 1) { outp[0] = px[i]; outp[1] = py[i]; outp[2] = pz[i]; return outp; }
            return VfxMath.Mat4Point(m, px[i], py[i], pz[i], outp);
        }

        PsInheritSrc InheritOf(int i, int props, PsInheritSrc outp = null)
        {
            var o = outp ?? new PsInheritSrc();
            o.props = props;
            double t = age[i] / life[i];
            double r = cr[i], g = cg[i], b = cb[i], a = ca[i];
            if (def.color != null)
            {
                def.color.At(t, VfxRand.HashRand(seed[i], VfxRand.RF.COLOR_OL), _c4);
                r *= _c4[0]; g *= _c4[1]; b *= _c4[2]; a *= _c4[3];
            }
            o.r = r; o.g = g; o.b = b; o.a = a;
            o.size = sxArr[i] * SizeScale(0) * (sizeX != null ? sizeX.At(t, VfxRand.HashRand(seed[i], VfxRand.RF.SIZE_OL)) : 1);
            o.rot = rz[i];
            o.life = Math.Max(0, life[i] - age[i]) / Math.Max(1e-6, life[i]);
            return o;
        }

        /// <summary>让每颗粒子的年龄、力与移动前进 h 秒。</summary>
        void Simulate(double h, bool prewarm)
        {
            int n0 = count;
            if (n0 == 0 && orphans.Count == 0) return;
            var V = def.velocity;
            var L = def.clamp;
            var Fo = def.force;
            var No = def.noise;
            var R = def.rotation;
            var RB = def.rotBySpeed;
            bool local = def.space != 1;
            double gx = 0, gy = 0, gz = 0;
            double gm = def.gravity.peak != 0 || def.gravity.min != 0
                ? def.gravity.At(Math.Min(1, Math.Max(0, (time - delay) / def.duration)), 0.5) : 0;
            if (gm != 0)
            {
                if (local)
                {
                    VfxMath.Mat4Dir(Inverse(), 0, -GRAVITY * gm, 0, _v3);
                    gx = _v3[0]; gy = _v3[1]; gz = _v3[2];
                }
                else gy = -GRAVITY * gm;
            }
            var inv = local ? Inverse() : null;
            var mx = m;
            var subs = children;
            bool hasBirthSub = subs.Count > 0 && subs.Exists(c => c.type == 0);
            bool hasDeathSub = subs.Count > 0 && subs.Exists(c => c.type == 2);
            var trail = def.trail != null && trailBuf != null ? def.trail : null;
            double noiseT = time - delay;
            int i = 0;
            while (i < count)
            {
                double ageV = age[i] + h;
                if (ageV >= life[i])
                {
                    // 死亡：子发射器、活得比粒子长的 trail，然后交换删除
                    if (hasDeathSub && !prewarm) SubEmit(i, 2);
                    if (trail != null && !trail.die && trailLen[i] > 1) Orphan(i);
                    deaths++;
                    int last = --count;
                    if (i != last) Move(i, last);
                    continue;
                }
                age[i] = (float)ageV;
                double t = ageV / life[i];
                uint s = seed[i];
                double vxV = vx[i], vyV = vy[i], vzV = vz[i];
                // 力 → 存储速度
                vxV += gx * h; vyV += gy * h; vzV += gz * h;
                if (Fo != null)
                {
                    double fr = Fo.perFrame ? rng.Next() : 0;
                    double fx = Fo.x.At(t, Fo.perFrame ? fr : VfxRand.HashRand(s, VfxRand.RF.FORCE_X));
                    double fy = Fo.y.At(t, Fo.perFrame ? fr : VfxRand.HashRand(s, VfxRand.RF.FORCE_Y));
                    double fz = Fo.z.At(t, Fo.perFrame ? fr : VfxRand.HashRand(s, VfxRand.RF.FORCE_Z));
                    if (Fo.world && local) { VfxMath.Mat4Dir(inv, fx, fy, fz, _v3); fx = _v3[0]; fy = _v3[1]; fz = _v3[2]; }
                    else if (!Fo.world && !local) { VfxMath.Mat4Dir(mx, fx, fy, fz, _v3); fx = _v3[0]; fy = _v3[1]; fz = _v3[2]; }
                    vxV += fx * h; vyV += fy * h; vzV += fz * h;
                }
                if (def.inherit != null && def.inherit.mode == 1)
                {
                    double k = def.inherit.curve.At(t, VfxRand.HashRand(s, VfxRand.RF.INHERIT));
                    if (k != 0)
                    {
                        if (local)
                        {
                            VfxMath.Mat4Dir(inv, vel[0] * k, vel[1] * k, vel[2] * k, _v3);
                            vxV += _v3[0] * h; vyV += _v3[1] * h; vzV += _v3[2] * h;
                        }
                        else { vxV += vel[0] * k * h; vyV += vel[1] * k * h; vzV += vel[2] * k * h; }
                    }
                }
                // 动画速度（不累积）：速度 over lifetime、轨道 / 径向、噪声
                double ax = 0, ay = 0, az = 0, spMod = 1;
                if (V != null)
                {
                    if (V.linear)
                    {
                        double lx = V.x.At(t, VfxRand.HashRand(s, VfxRand.RF.VEL_X));
                        double ly = V.y.At(t, VfxRand.HashRand(s, VfxRand.RF.VEL_Y));
                        double lz = V.z.At(t, VfxRand.HashRand(s, VfxRand.RF.VEL_Z));
                        if (V.world && local) { VfxMath.Mat4Dir(inv, lx, ly, lz, _v3); lx = _v3[0]; ly = _v3[1]; lz = _v3[2]; }
                        else if (!V.world && !local) { VfxMath.Mat4Dir(mx, lx, ly, lz, _v3); lx = _v3[0]; ly = _v3[1]; lz = _v3[2]; }
                        ax += lx; ay += ly; az += lz;
                    }
                    if (V.orbital || V.hasRadial)
                    {
                        // 绕系统中心（+ 偏移），在系统的局部轴里
                        double cx, cy, cz;
                        if (local) { cx = px[i]; cy = py[i]; cz = pz[i]; }
                        else
                        {
                            VfxMath.Mat4Point(inv ?? Inverse(), px[i], py[i], pz[i], _w3);
                            cx = _w3[0]; cy = _w3[1]; cz = _w3[2];
                        }
                        cx -= V.fx.At(t, 0); cy -= V.fy.At(t, 0); cz -= V.fz.At(t, 0);
                        double ox = 0, oy = 0, oz = 0;
                        if (V.orbital)
                        {
                            double wx = V.ox.At(t, VfxRand.HashRand(s, VfxRand.RF.ORB_X));
                            double wy = V.oy.At(t, VfxRand.HashRand(s, VfxRand.RF.ORB_Y));
                            double wz = V.oz.At(t, VfxRand.HashRand(s, VfxRand.RF.ORB_Z));
                            ox += wy * cz - wz * cy; oy += wz * cx - wx * cz; oz += wx * cy - wy * cx;
                        }
                        if (V.hasRadial)
                        {
                            double rv = V.radial.At(t, VfxRand.HashRand(s, VfxRand.RF.RADIAL));
                            double l = FxMath.Hypot(cx, cy, cz);
                            if (l > 1e-6) { ox += cx / l * rv; oy += cy / l * rv; oz += cz / l * rv; }
                        }
                        if (!local) { VfxMath.Mat4Dir(mx, ox, oy, oz, _v3); ox = _v3[0]; oy = _v3[1]; oz = _v3[2]; }
                        ax += ox; ay += oy; az += oz;
                    }
                    spMod = V.speed.At(t, VfxRand.HashRand(s, VfxRand.RF.SPEED_MOD));
                }
                if (No != null)
                {
                    double f = No.freq, sc = No.scroll.At(t, 0) * noiseT;
                    double npx = px[i] * f + sc, npy = py[i] * f + sc, npz = pz[i] * f + sc;
                    double nx = 0, ny = 0, nz = 0, amp = 1, fq = 1, norm = 0;
                    for (int o = 0; o < No.octaves; o++)
                    {
                        nx += Noise3(npx * fq, npy * fq, npz * fq + 17.3) * amp;
                        ny += Noise3(npx * fq + 31.7, npy * fq, npz * fq) * amp;
                        nz += Noise3(npx * fq, npy * fq + 53.1, npz * fq) * amp;
                        norm += amp; amp *= No.octMul; fq *= No.octScale;
                    }
                    double k = No.pos.At(t, 0) / norm;
                    double st = No.x.At(t, VfxRand.HashRand(s, VfxRand.RF.NOISE));
                    ax += nx * k * st;
                    ay += ny * k * (No.sep ? No.y.At(t, VfxRand.HashRand(s, VfxRand.RF.NOISE)) : st);
                    az += nz * k * (No.sep ? No.z.At(t, VfxRand.HashRand(s, VfxRand.RF.NOISE)) : st);
                }
                // 限速：阻尼超出部分，然后是阻力（每步）
                if (L != null)
                {
                    double tx = vxV + ax, ty = vyV + ay, tz = vzV + az;
                    bool toW = L.world && local, toL = !L.world && !local;
                    if (toW) { VfxMath.Mat4Dir(mx, tx, ty, tz, _v3); tx = _v3[0]; ty = _v3[1]; tz = _v3[2]; }
                    else if (toL) { VfxMath.Mat4Dir(inv ?? Inverse(), tx, ty, tz, _v3); tx = _v3[0]; ty = _v3[1]; tz = _v3[2]; }
                    double nx = tx, ny = ty, nz = tz;
                    if (L.sep)
                    {
                        double lx = L.x.At(t, VfxRand.HashRand(s, VfxRand.RF.LIMIT));
                        double ly = L.y.At(t, VfxRand.HashRand(s, VfxRand.RF.LIMIT));
                        double lz = L.z.At(t, VfxRand.HashRand(s, VfxRand.RF.LIMIT));
                        if (Math.Abs(nx) > lx) nx = Sign(nx) * (Math.Abs(nx) + (lx - Math.Abs(nx)) * L.dampen);
                        if (Math.Abs(ny) > ly) ny = Sign(ny) * (Math.Abs(ny) + (ly - Math.Abs(ny)) * L.dampen);
                        if (Math.Abs(nz) > lz) nz = Sign(nz) * (Math.Abs(nz) + (lz - Math.Abs(nz)) * L.dampen);
                    }
                    else
                    {
                        double lim = L.mag.At(t, VfxRand.HashRand(s, VfxRand.RF.LIMIT));
                        double sp = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        if (sp > lim && sp > 1e-9)
                        {
                            double k = (sp + (lim - sp) * L.dampen) / sp;
                            nx *= k; ny *= k; nz *= k;
                        }
                    }
                    double drag = L.drag.peak != 0 || L.drag.min != 0 ? L.drag.At(t, VfxRand.HashRand(s, VfxRand.RF.DRAG)) : 0;
                    if (drag > 0)
                    {
                        double k = drag;
                        if (L.bySize) { double sz = Math.Max(sxArr[i] * SizeScale(0), syArr[i] * SizeScale(1)); k *= sz * sz; }
                        if (L.byVel) k *= Math.Sqrt(nx * nx + ny * ny + nz * nz);
                        double d = Math.Max(0, 1 - k * h);
                        nx *= d; ny *= d; nz *= d;
                    }
                    if (toW) { VfxMath.Mat4Dir(inv ?? Inverse(), nx, ny, nz, _v3); nx = _v3[0]; ny = _v3[1]; nz = _v3[2]; }
                    else if (toL) { VfxMath.Mat4Dir(mx, nx, ny, nz, _v3); nx = _v3[0]; ny = _v3[1]; nz = _v3[2]; }
                    // 存储速度吃掉变化（动画部分保持算出来的值）
                    vxV = nx - ax; vyV = ny - ay; vzV = nz - az;
                }
                vx[i] = (float)vxV; vy[i] = (float)vyV; vz[i] = (float)vzV;
                double mvx = (vxV + ax) * spMod, mvy = (vyV + ay) * spMod, mvz = (vzV + az) * spMod;
                tvx[i] = (float)mvx; tvy[i] = (float)mvy; tvz[i] = (float)mvz;
                px[i] = (float)(px[i] + mvx * h);
                py[i] = (float)(py[i] + mvy * h);
                pz[i] = (float)(pz[i] + mvz * h);
                // 旋转 over lifetime / 按速度（rad/s），噪声旋转
                if (R != null)
                {
                    double dir = def.randRotDir > 0 && VfxRand.HashRand(s, VfxRand.RF.ROT_DIR) < def.randRotDir ? -1 : 1;
                    rz[i] = (float)(rz[i] + R.z.At(t, VfxRand.HashRand(s, VfxRand.RF.ROT_OL)) * h * dir);
                    if (R.sep)
                    {
                        rx[i] = (float)(rx[i] + R.x.At(t, VfxRand.HashRand(s, VfxRand.RF.ROT_OL_X)) * h * dir);
                        ry[i] = (float)(ry[i] + R.y.At(t, VfxRand.HashRand(s, VfxRand.RF.ROT_OL_Y)) * h * dir);
                    }
                }
                if (RB != null)
                {
                    double sp = Math.Sqrt(mvx * mvx + mvy * mvy + mvz * mvz);
                    double[] rr = RB.range;
                    double u = Math.Min(1, Math.Max(0, (sp - rr[0]) / ((rr[1] - rr[0]) == 0 ? 1 : (rr[1] - rr[0]))));
                    rz[i] = (float)(rz[i] + RB.z.At(u, VfxRand.HashRand(s, VfxRand.RF.ROT_SPEED)) * h);
                    if (RB.sep)
                    {
                        rx[i] = (float)(rx[i] + RB.x.At(u, VfxRand.HashRand(s, VfxRand.RF.ROT_SPEED)) * h);
                        ry[i] = (float)(ry[i] + RB.y.At(u, VfxRand.HashRand(s, VfxRand.RF.ROT_SPEED)) * h);
                    }
                }
                if (No != null && No.rot.peak != 0)
                    rz[i] = (float)(rz[i] + Noise3(px[i] * No.freq + 91.1, py[i] * No.freq, noiseT) * No.rot.At(t, 0) * h);
                // trail：每 minVertexDistance 一个新点
                if (trail != null) TrailPoint(i, trail);
                // 出生子发射器：这颗粒子发射子系统的 rate over time（及其 burst）
                if (hasBirthSub && !prewarm) SubBirth(i, h);
                i++;
            }
            // 孤立的 trail 随点的过期淡出
            if (orphans.Count > 0)
            {
                int w = 0;
                for (int oi = 0; oi < orphans.Count; oi++)
                {
                    var o = orphans[oi];
                    o.t += h;
                    if (o.t < o.life) orphans[w++] = o;
                }
                orphans.RemoveRange(w, orphans.Count - w);
            }
        }

        /// <summary>粒子 i 移动超过 minVertexDistance 时补一个 trail 点。</summary>
        void TrailPoint(int i, PsTrailDef tr)
        {
            const int P = TRAIL_POINTS;
            int b = i * P * 4;
            double x, y, z;
            if (tr.world) { WorldPos(i, _w3); x = _w3[0]; y = _w3[1]; z = _w3[2]; }
            else { x = px[i]; y = py[i]; z = pz[i]; }
            int n = trailLen[i], head = trailHead[i];
            if (n > 0)
            {
                int last = b + ((head + P - 1) % P) * 4;
                double dx = x - trailBuf[last], dy = y - trailBuf[last + 1], dz = z - trailBuf[last + 2];
                if (dx * dx + dy * dy + dz * dz < tr.minDist * tr.minDist) return;
            }
            int o = b + head * 4;
            trailBuf[o] = (float)x; trailBuf[o + 1] = (float)y; trailBuf[o + 2] = (float)z; trailBuf[o + 3] = age[i];
            trailHead[i] = (ushort)((head + 1) % P);
            if (n < P) trailLen[i] = (ushort)(n + 1);
        }

        /// <summary>留下死掉粒子的 trail，直到它的点过期。</summary>
        void Orphan(int i)
        {
            const int P = TRAIL_POINTS;
            int n = trailLen[i], head = trailHead[i], b = i * P * 4;
            var pts = new float[n * 4];
            for (int k = 0; k < n; k++)
            {
                int o = b + ((head + P - n + k) % P) * 4;
                pts[k * 4] = trailBuf[o]; pts[k * 4 + 1] = trailBuf[o + 1];
                pts[k * 4 + 2] = trailBuf[o + 2]; pts[k * 4 + 3] = trailBuf[o + 3] - age[i];
            }
            var tr = def.trail;
            double lifeV = tr.life.At(1, VfxRand.HashRand(seed[i], VfxRand.RF.TRAIL_LIFE)) * life[i];
            orphans.Add(new PsOrphan
            {
                pts = pts, n = n, t = 0, life = Math.Max(0.01, lifeV), seed = seed[i],
                sx = sxArr[i] * SizeScale(0), r = cr[i], g = cg[i], b = cb[i], a = ca[i],
                ageAtDeath = age[i], plife = life[i],
            });
        }

        /// <summary>触发粒子 i 的 type 类子发射器。</summary>
        void SubEmit(int i, int type)
        {
            var p = WorldPos(i, new double[3]);
            foreach (var c in children)
            {
                if (c.type != type || c.sys == null) continue;
                if (c.prob < 1 && rng.Next() >= c.prob) continue;
                c.sys.Trigger(p[0], p[1], p[2], c.props != 0 ? InheritOf(i, c.props) : null);
            }
        }

        /// <summary>出生子发射器：粒子 i 在它的生命里发射子系统的 rate over time（及出生时的 burst）。</summary>
        void SubBirth(int i, double h)
        {
            foreach (var c in children)
            {
                if (c.type != 0 || c.sys == null || c.sys.def.emission == null) continue;
                var E = c.sys.def.emission;
                double t = age[i] / life[i];
                if (age[i] - h <= 1e-6 && E.bursts.Count > 0)
                {
                    if (!(c.prob < 1 && rng.Next() >= c.prob))
                    {
                        var p = WorldPos(i, new double[3]);
                        c.sys.Trigger(p[0], p[1], p[2], c.props != 0 ? InheritOf(i, c.props) : null);
                    }
                }
                double rateV = E.rate.At(t, 0.5) * c.sys.emissionScale;
                if (rateV > 0)
                {
                    subAcc[i] = (float)(subAcc[i] + rateV * h);
                    int n = (int)Math.Floor((double)subAcc[i]);
                    if (n > 0)
                    {
                        subAcc[i] = (float)(subAcc[i] - n);
                        var p = WorldPos(i, new double[3]);
                        if (!c.sys.playing) { c.sys.playing = true; c.sys.emitting = false; c.sys.started = true; }
                        c.sys.EmitAt(n, p[0], p[1], p[2], c.props != 0 ? InheritOf(i, c.props) : null);
                    }
                }
            }
        }

        // ---- 编译 -----------------------------------------------------------------------------------------

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        public static double Num(object v, double d)
            => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;

        static bool Bool(object v) => v is bool b ? b : v is double x && x == 1;

        /// <summary>JS 的 `!v`（数字：0 与 NaN）。</summary>
        static bool Falsy(double v) => v == 0 || double.IsNaN(v);

        static int I32(object v, int d = 0) => (int)Num(v, d);

        static int JsRound(double x) => (int)Math.Floor(x + 0.5);

        static double Sign(double x) => x > 0 ? 1 : x < 0 ? -1 : x;

        static VfxCurves.MinMax MM_(object v, double d = 0) => new VfxCurves.MinMax(v, d);

        static double[] Arr(object v, double[] d)
        {
            if (!(v is List<object> l)) return (double[])d.Clone();
            var o = new double[l.Count];
            for (int i = 0; i < l.Count; i++) o[i] = Num(l[i], 0);
            return o;
        }

        static PsBurst Burst(object b)
        {
            var bd = Obj(b);
            return new PsBurst
            {
                time = Math.Max(0, Num(Get(bd, "time"), 0)),
                count = MM_(Get(bd, "countCurve") ?? Get(bd, "count"), 0),
                cycles = I32(Get(bd, "cycleCount"), 1),
                interval = Math.Max(0.0001, Num(Get(bd, "repeatInterval"), 0.01)),
                prob = Math.Min(1, Math.Max(0, Num(Get(bd, "probability"), 1))),
            };
        }

        static VfxCurves.MinMax[] Xyz(Dictionary<string, object> m, string[] keys)
            => new[] { MM_(Get(m, keys[0]), 0), MM_(Get(m, keys[1]), 0), MM_(Get(m, keys[2]), 0) };

        /// <summary>编译一个描述符节点的 ParticleSystem（+ 渲染器）一次：曲线烘好、枚举解析。</summary>
        public static PsDef CompileSystem(Dictionary<string, object> ps, Dictionary<string, object> psr, VfxShapeRes res = null)
        {
            var I = Obj(Get(ps, "InitialModule")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var def = new PsDef
            {
                raw = ps,
                duration = Math.Max(0.0001, Num(Get(ps, "lengthInSec"), 1)),
                looping = Bool(Get(ps, "looping")),
                prewarm = Bool(Get(ps, "prewarm")) && Bool(Get(ps, "looping")),
                startDelay = MM_(Get(ps, "startDelay"), 0),
                playOnAwake = !(Get(ps, "playOnAwake") is bool poa && !poa) && !(Get(ps, "playOnAwake") is double poad && poad == 0),
                simSpeed = Math.Max(0, Num(Get(ps, "simulationSpeed"), 1)),
                space = I32(Get(ps, "moveWithTransform"), 0),
                scalingMode = I32(Get(ps, "scalingMode"), 1),
                emitterVelocityMode = I32(Get(ps, "emitterVelocityMode"), 0),
                seed = (uint)((Get(ps, "autoRandomSeed") is bool ars && !ars) || (Get(ps, "autoRandomSeed") is double arn && arn == 0)
                    ? U32(Num(Get(ps, "randomSeed"), 0)) : 0),
                maxParticles = Math.Max(0, Math.Min(SYSTEM_CAP, I32(Get(I, "maxNumParticles"), 1000))),
                startLifetime = MM_(Get(I, "startLifetime"), 5),
                startSpeed = MM_(Get(I, "startSpeed"), 5),
                size3D = Bool(Get(I, "size3D")),
                startSize = MM_(Get(I, "startSize"), 1),
                startSizeY = MM_(Get(I, "startSizeY"), 1),
                startSizeZ = MM_(Get(I, "startSizeZ"), 1),
                rot3D = Bool(Get(I, "rotation3D")),
                startRotation = MM_(Get(I, "startRotation"), 0),
                startRotationX = MM_(Get(I, "startRotationX"), 0),
                startRotationY = MM_(Get(I, "startRotationY"), 0),
                randRotDir = Math.Min(1, Math.Max(0, Num(Get(I, "randomizeRotationDirection"), 0))),
                startColor = new VfxCurves.MinMaxColor(Get(I, "startColor") ?? new List<object> { 1d, 1d, 1d, 1d }),
                gravity = MM_(Get(I, "gravityModifier"), 0),
            };
            var sd = Obj(Get(ps, "ShapeModule"));
            // JS 传 `ps.ShapeModule || null`：非对象也算没有
            def.shape = new VfxShape(sd, res);

            var E = Obj(Get(ps, "EmissionModule"));
            if (E != null)
            {
                def.emission = new PsEmission
                {
                    rate = MM_(Get(E, "rateOverTime"), 0),
                    rateDist = MM_(Get(E, "rateOverDistance"), 0),
                };
                if (Get(E, "m_Bursts") is List<object> bursts)
                    foreach (var b in bursts) def.emission.bursts.Add(Burst(b));
            }
            var S = Obj(Get(ps, "SizeModule"));
            if (S != null)
                def.size = new PsAxes
                {
                    sep = Bool(Get(S, "separateAxes")),
                    x = MM_(Get(S, "curve"), 1), y = MM_(Get(S, "y"), 1), z = MM_(Get(S, "z"), 1),
                };
            var R = Obj(Get(ps, "RotationModule"));
            if (R != null)
                def.rotation = new PsAxes
                {
                    sep = Bool(Get(R, "separateAxes")),
                    x = MM_(Get(R, "x"), 0), y = MM_(Get(R, "y"), 0), z = MM_(Get(R, "curve"), 0),
                };
            var C = Obj(Get(ps, "ColorModule"));
            if (C != null) def.color = new VfxCurves.MinMaxColor(Get(C, "gradient") ?? new List<object> { 1d, 1d, 1d, 1d });
            var V = Obj(Get(ps, "VelocityModule"));
            if (V != null)
            {
                var xyz = Xyz(V, new[] { "x", "y", "z" });
                var orb = Xyz(V, new[] { "orbitalX", "orbitalY", "orbitalZ" });
                var off = Xyz(V, new[] { "orbitalOffsetX", "orbitalOffsetY", "orbitalOffsetZ" });
                var radial = MM_(Get(V, "radial"), 0);
                bool linear = !(xyz[0].constant && xyz[1].constant && xyz[2].constant
                    && Falsy(xyz[0].peak) && Falsy(xyz[1].peak) && Falsy(xyz[2].peak)
                    && xyz[0].min == 0 && xyz[1].min == 0 && xyz[2].min == 0);
                bool orbital = !(orb[0].constant && orb[1].constant && orb[2].constant
                    && Falsy(orb[0].peak) && Falsy(orb[1].peak) && Falsy(orb[2].peak)
                    && orb[0].min == 0 && orb[1].min == 0 && orb[2].min == 0);
                def.velocity = new PsVelocity
                {
                    x = xyz[0], y = xyz[1], z = xyz[2],
                    ox = orb[0], oy = orb[1], oz = orb[2],
                    fx = off[0], fy = off[1], fz = off[2],
                    radial = radial, linear = linear, orbital = orbital,
                    hasRadial = !(radial.constant && radial.peak == 0 && radial.min == 0),
                    speed = MM_(Get(V, "speedModifier"), 1), world = Bool(Get(V, "inWorldSpace")),
                };
            }
            var L = Obj(Get(ps, "ClampVelocityModule"));
            if (L != null)
            {
                def.clamp = new PsClamp
                {
                    sep = Bool(Get(L, "separateAxis")),
                    mag = MM_(Get(L, "magnitude"), 1),
                    x = MM_(Get(L, "x"), 1), y = MM_(Get(L, "y"), 1), z = MM_(Get(L, "z"), 1),
                    dampen = Math.Min(1, Math.Max(0, Num(Get(L, "dampen"), 1))),
                    drag = MM_(Get(L, "drag"), 0),
                    bySize = Bool(Get(L, "multiplyDragByParticleSize")),
                    byVel = Bool(Get(L, "multiplyDragByParticleVelocity")),
                    world = Bool(Get(L, "inWorldSpace")),
                };
            }
            var Fo = Obj(Get(ps, "ForceModule"));
            if (Fo != null)
            {
                var f = Xyz(Fo, new[] { "x", "y", "z" });
                def.force = new PsForce { x = f[0], y = f[1], z = f[2], world = Bool(Get(Fo, "inWorldSpace")), perFrame = Bool(Get(Fo, "randomizePerFrame")) };
            }
            var H = Obj(Get(ps, "InheritVelocityModule"));
            if (H != null)
                def.inherit = new PsInheritDef { mode = I32(Get(H, "m_Mode"), 0), curve = MM_(Get(H, "m_Curve"), 0) };
            var N = Obj(Get(ps, "NoiseModule"));
            if (N != null)
            {
                def.noise = new PsNoise
                {
                    sep = Bool(Get(N, "separateAxes")),
                    x = MM_(Get(N, "strength"), 1),
                    y = MM_(Get(N, "strengthY") ?? Get(N, "strength"), 1),
                    z = MM_(Get(N, "strengthZ") ?? Get(N, "strength"), 1),
                    freq = Math.Max(0.0001, Num(Get(N, "frequency"), 0.5)),
                    scroll = MM_(Get(N, "scrollSpeed"), 0),
                    damping = Bool(Get(N, "damping")),
                    octaves = Math.Max(1, Math.Min(4, I32(Get(N, "octaves"), 1))),
                    octMul = Num(Get(N, "octaveMultiplier"), 0.5),
                    octScale = Num(Get(N, "octaveScale"), 2),
                    pos = MM_(Get(N, "positionAmount"), 1),
                    rot = MM_(Get(N, "rotationAmount"), 0),
                    size = MM_(Get(N, "sizeAmount"), 0),
                };
            }
            var U = Obj(Get(ps, "UVModule"));
            if (U != null)
            {
                int tx = Math.Max(1, I32(Get(U, "tilesX"), 1)), ty = Math.Max(1, I32(Get(U, "tilesY"), 1));
                bool row = Num(Get(U, "animationType"), 0) == 1;
                def.uv = new PsUV
                {
                    tx = tx, ty = ty, row = row,
                    rowMode = I32(Get(U, "rowMode") ?? (Bool(Get(U, "randomRow")) ? 1d : 0d), 0),
                    rowIndex = I32(Get(U, "rowIndex"), 0),
                    frames = row ? tx : tx * ty,
                    timeMode = I32(Get(U, "timeMode"), 0),
                    fps = Num(Get(U, "fps"), 30),
                    speedRange = Get(U, "speedRange") is List<object> ? Arr(Get(U, "speedRange"), new double[] { 0, 1 }) : new double[] { 0, 1 },
                    over = MM_(Get(U, "frameOverTime"), 0),
                    start = MM_(Get(U, "startFrame"), 0),
                    cycles = Math.Max(0, Num(Get(U, "cycles"), 1)),
                    flipU = Math.Min(1, Math.Max(0, Num(Get(U, "flipU"), 0))),
                    flipV = Math.Min(1, Math.Max(0, Num(Get(U, "flipV"), 0))),
                };
            }
            var SB = Obj(Get(ps, "SubModule"));
            if (SB != null && Get(SB, "subEmitters") is List<object> subs)
            {
                var list = new List<PsSubDef>();
                foreach (var s in subs)
                {
                    var so = Obj(s);
                    var e = Obj(Get(so, "emitter"));
                    if (so == null || e == null || Get(e, "node") == null) continue;
                    list.Add(new PsSubDef
                    {
                        node = Get(e, "node"),
                        type = I32(Get(so, "type"), 0),
                        props = I32(Get(so, "properties"), 0),
                        prob = Math.Min(1, Math.Max(0, Num(Get(so, "emitProbability"), 1))),
                    });
                }
                if (list.Count > 0) def.sub = list;
            }
            var T = Obj(Get(ps, "TrailModule"));
            if (T != null)
            {
                def.trail = new PsTrailDef
                {
                    mode = I32(Get(T, "mode"), 0),
                    ratio = Math.Min(1, Math.Max(0, Num(Get(T, "ratio"), 1))),
                    life = MM_(Get(T, "lifetime"), 1),
                    minDist = Math.Max(0, Num(Get(T, "minVertexDistance"), 0.2)),
                    textureMode = I32(Get(T, "textureMode"), 0),
                    world = Bool(Get(T, "worldSpace")),
                    die = !(Get(T, "dieWithParticles") is bool dp && !dp) && !(Get(T, "dieWithParticles") is double dpd && dpd == 0),
                    sizeWidth = !(Get(T, "sizeAffectsWidth") is bool sw && !sw) && !(Get(T, "sizeAffectsWidth") is double swd && swd == 0),
                    sizeLife = Bool(Get(T, "sizeAffectsLifetime")),
                    inheritColor = !(Get(T, "inheritParticleColor") is bool ic && !ic) && !(Get(T, "inheritParticleColor") is double icd && icd == 0),
                    colorLife = new VfxCurves.MinMaxColor(Get(T, "colorOverLifetime") ?? new List<object> { 1d, 1d, 1d, 1d }),
                    width = MM_(Get(T, "widthOverTrail"), 1),
                    colorTrail = new VfxCurves.MinMaxColor(Get(T, "colorOverTrail") ?? new List<object> { 1d, 1d, 1d, 1d }),
                    ribbons = Math.Max(1, I32(Get(T, "ribbonCount"), 1)),
                };
            }
            var CD = Obj(Get(ps, "CustomDataModule"));
            if (CD != null) def.custom = new[] { CustomStream(CD, 0), CustomStream(CD, 1) };
            var SS = Obj(Get(ps, "SizeBySpeedModule"));
            if (SS != null)
                def.sizeBySpeed = new PsSizeBySpeed
                {
                    sep = Bool(Get(SS, "separateAxes")),
                    x = MM_(Get(SS, "curve"), 1), y = MM_(Get(SS, "y"), 1), z = MM_(Get(SS, "z"), 1),
                    range = Get(SS, "range") is List<object> ? Arr(Get(SS, "range"), new double[] { 0, 1 }) : new double[] { 0, 1 },
                };
            var RS = Obj(Get(ps, "RotationBySpeedModule"));
            if (RS != null)
                def.rotBySpeed = new PsSizeBySpeed
                {
                    sep = Bool(Get(RS, "separateAxes")),
                    x = MM_(Get(RS, "x"), 0), y = MM_(Get(RS, "y"), 0), z = MM_(Get(RS, "curve"), 0),
                    range = Get(RS, "range") is List<object> ? Arr(Get(RS, "range"), new double[] { 0, 1 }) : new double[] { 0, 1 },
                };
            var CS = Obj(Get(ps, "ColorBySpeedModule"));
            if (CS != null)
                def.colorBySpeed = new PsColorBySpeed
                {
                    c = new VfxCurves.MinMaxColor(Get(CS, "gradient") ?? new List<object> { 1d, 1d, 1d, 1d }),
                    range = Get(CS, "range") is List<object> ? Arr(Get(CS, "range"), new double[] { 0, 1 }) : new double[] { 0, 1 },
                };
            var LS = Obj(Get(ps, "LifetimeByEmitterSpeedModule"));
            if (LS != null)
                def.lifeBySpeed = new PsLifeBySpeed
                {
                    curve = MM_(Get(LS, "m_Curve") ?? Get(LS, "curve"), 1),
                    range = Get(LS, "m_Range") is List<object> li ? Arr(li, new double[] { 0, 1 })
                        : Get(LS, "range") is List<object> li2 ? Arr(li2, new double[] { 0, 1 }) : new double[] { 0, 1 },
                };
            def.renderer = psr;
            return def;
        }

        static PsCustomStream CustomStream(Dictionary<string, object> CD, int k)
        {
            int mode = I32(Get(CD, "mode" + k), 0);
            if (mode == 1)
            {
                int n = Math.Max(1, Math.Min(4, I32(Get(CD, "vectorComponentCount" + k), 4)));
                var v = new VfxCurves.MinMax[4];
                for (int i = 0; i < 4; i++) v[i] = MM_(Get(CD, "vector" + k + "_" + i), 0);
                return new PsCustomStream { mode = mode, n = n, v = v };
            }
            if (mode == 2)
                return new PsCustomStream
                {
                    mode = mode, n = 4,
                    c = new VfxCurves.MinMaxColor(Get(CD, "color" + k) ?? new List<object> { 1d, 1d, 1d, 1d }),
                };
            return null;
        }

        static uint U32(double d) => unchecked((uint)(long)Math.Truncate(d));

        // ---- 噪声（平滑 value noise，3D，可叠加） ----------------------------------------------------------

        static readonly byte[] PERM = new byte[512];
        static readonly float[] GR = new float[256];

        static PSys()
        {
            var r = new VfxRng(1337);
            var p = new int[256];
            for (int i = 0; i < 256; i++) p[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = (int)(r.Next() * (i + 1));
                int t = p[i]; p[i] = p[j]; p[j] = t;
            }
            for (int i = 0; i < 512; i++) PERM[i] = (byte)p[i & 255];
            var r2 = new VfxRng(4242);
            for (int i = 0; i < 256; i++) GR[i] = (float)(r2.Next() * 2 - 1);
        }

        static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

        /// <summary>[-1, 1] 的平滑 value noise。</summary>
        public static double Noise3(double x, double y, double z)
        {
            double xi = Math.Floor(x), yi = Math.Floor(y), zi = Math.Floor(z);
            double xf = x - xi, yf = y - yi, zf = z - zi;
            int cx = ((int)xi) & 255, cy = ((int)yi) & 255, cz = ((int)zi) & 255;
            double u = Fade(xf), v = Fade(yf), w = Fade(zf);
            int a = PERM[cx] + cy, aa = PERM[a] + cz, ab = PERM[a + 1] + cz, b = PERM[cx + 1] + cy, ba = PERM[b] + cz, bb = PERM[b + 1] + cz;
            return Lerp(Lerp(Lerp(GR[PERM[aa]], GR[PERM[ba]], u), Lerp(GR[PERM[ab]], GR[PERM[bb]], u), v),
                Lerp(Lerp(GR[PERM[aa + 1]], GR[PERM[ba + 1]], u), Lerp(GR[PERM[ab + 1]], GR[PERM[bb + 1]], u), v), w);
        }

        static double Lerp(double p, double q, double t) => p + (q - p) * t;

        /// <summary>
        /// 仿射矩阵 m 的副本，把空基列（零缩放）换成单位轴——另两列叉乘（两列都空：世界轴）——
        /// 得到一个可逆的替身（PSys.Inverse）。
        /// </summary>
        public static float[] CompleteAxes(float[] m, float[] outp)
        {
            Array.Copy(m, outp, 16);
            double Len(int c) => FxMath.Hypot(m[c * 4], m[c * 4 + 1], m[c * 4 + 2]);
            var k = new[] { Len(0), Len(1), Len(2) };
            double eps = 1e-5 * Math.Max(1e-6, Math.Max(k[0], Math.Max(k[1], k[2])));
            var empty = new[] { !(k[0] > eps), !(k[1] > eps), !(k[2] > eps) };
            int n = (empty[0] ? 1 : 0) + (empty[1] ? 1 : 0) + (empty[2] ? 1 : 0);
            for (int c = 0; c < 3; c++)
            {
                if (!empty[c]) continue;
                double x = c == 0 ? 1 : 0, y = c == 1 ? 1 : 0, z = c == 2 ? 1 : 0;
                if (n == 1)
                {
                    int a = ((c + 1) % 3) * 4, b = ((c + 2) % 3) * 4;
                    double cxx = m[a + 1] * m[b + 2] - m[a + 2] * m[b + 1];
                    double cyy = m[a + 2] * m[b] - m[a] * m[b + 2];
                    double czz = m[a] * m[b + 1] - m[a + 1] * m[b];
                    double l = FxMath.Hypot(cxx, cyy, czz);
                    if (l > 1e-12) { x = cxx / l; y = cyy / l; z = czz / l; }
                }
                outp[c * 4] = (float)x; outp[c * 4 + 1] = (float)y; outp[c * 4 + 2] = (float)z;
            }
            return outp;
        }
    }
}
