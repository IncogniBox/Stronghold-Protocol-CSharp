// Stronghold.Sim / Render/FxEffect.cs
//
// 逐行移植自 public/js/render/vfx/effect.js：一个官方特效 prefab（DESIGN §35.4）作为一个播放实例——Unity TRS 顺序
// 的节点层级、粒子系统（VfxPsys）、剪辑（VfxClips）、Trail / Line / Mesh 渲染器与 §35.11 的行为，跑在战斗时钟上。
//   compileEffect(descriptor, lib) → FxEffectDef（共享，曲线烘好、材质懒编译）
//   new FxEffect(def, { seed, lite, emission }) / Place / Update / Stop / Kill / Gather / Build / Collect
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    // ---- 编译后的渲染器 --------------------------------------------------------------------------------------

    public sealed class FxTrailParams
    {
        public double width = 1;
        public List<double[]> widthCurve;
        public VfxCurves.GradientLut color;
        public int alignment, textureMode;
    }

    public sealed class FxMeshR
    {
        public bool enabled;
        public string mesh;
        public double order, layer;
        public List<object> mats;
    }

    public sealed class FxSkinnedR
    {
        public bool enabled;
        public string mesh;
        public List<int> bones;
        public double order, layer;
        public List<object> mats;
    }

    public sealed class FxTrailR
    {
        public bool enabled;
        public double time, minDist;
        public bool emitting;
        public FxTrailParams p;
        public double order, layer;
        public List<object> mats;
    }

    public sealed class FxLineR
    {
        public bool enabled;
        public List<double[]> points;
        public bool world, loop;
        public FxTrailParams p;
        public double order, layer;
        public List<object> mats;
    }

    public sealed class FxTweener
    {
        public int node;
        public double x, y, sx, sy;
        public string second;
        public bool keep;
        public double period;
        public List<object> extra;
    }

    public sealed class FxUvRot
    {
        public int node;
        public bool[] flags;
        public double[] angles;
    }

    public sealed class FxLod
    {
        public HashSet<int> disable = new HashSet<int>();
        public Dictionary<int, double> hook = new Dictionary<int, double>();
    }

    public sealed class FxFollow
    {
        public int mount;
        public bool keepRot, scale, owner;
    }

    public sealed class FxDirection
    {
        public bool fourDir, leftIsDefault, reverseBack;
    }

    public sealed class FxOnPlay
    {
        public List<string> keys;
        public double delay;
        public Dictionary<string, object> cond;
    }

    public sealed class FxPauseCond
    {
        public string kind;
        public int[] flags;
        public double combo;
        public bool no;
    }

    public sealed class FxPause
    {
        public List<FxPauseCond> conds = new List<FxPauseCond>();
        public bool unknown, all;
    }

    public sealed class FxPauseDef
    {
        public string key;
        public double delay;
    }

    public sealed class FxAnimator
    {
        public int node, clip;
    }

    /// <summary>一个描述符编译后的共享定义（不可变；材质懒编译）。</summary>
    public sealed class FxEffectDef
    {
        public string key = "";
        public Dictionary<string, object> desc;
        public int n;
        public List<Dictionary<string, object>> nodes;
        public int[] parent;
        public float[] baseTrs;      // n × 10（Float32Array 语义）
        public byte[] activeBase;
        public PsDef[] ps;
        public PsRenderer[] psr;
        public FxMeshR[] mesh;
        public FxSkinnedR[] skinned;
        public FxTrailR[] trail;
        public FxLineR[] line;
        public HashSet<int> subNodes = new HashSet<int>();
        public byte[] hasPsAncestor;
        public List<CompiledClip> clips = new List<CompiledClip>();
        public List<FxAnimator> animators = new List<FxAnimator>();
        public Dictionary<string, object> pe, proj;
        public Dictionary<int, double> fxDelay = new Dictionary<int, double>();
        public List<FxTweener> tweeners = new List<FxTweener>();
        public List<FxUvRot> uvRot = new List<FxUvRot>();
        public FxLod lod;
        public FxFollow follow;
        public FxDirection direction;
        public List<FxOnPlay> onPlay = new List<FxOnPlay>();
        public List<string> onFinish = new List<string>();
        public string switchableBack, switchableRight, switchableUp, switchableDown, switchableLeft;
        public bool switchableReverse, switchableRightSet;
        public double[] colorMod;
        public FxPause pause;
        public List<FxPauseDef> pauses = new List<FxPauseDef>();
        public List<object> materialsRaw;
        public VfxCompiledMaterial[] materials, lite;
        public List<object> textures, meshes;
        public Dictionary<string, object> stats;
        public List<object> refs;
        public double[] rootPos;
        public double delayToPlay, randomDelay, delayToFinish, maxLifetime;
        public bool isLoop, holdByOwner, leftIsDefault, flipIfLeft, rotate180Y, useBodyRotation, back;
        public int spawn, rotateType, rotY = -1, rotZ = -1;
        public double mainYaw;
        public List<int> inactiveOnFinish = new List<int>(), inactiveOnHit = new List<int>();
        public bool loops;

        /// <summary>懒编译节点 i 的材质（与 JS 的 def.material 一致：没有材质时 null）。</summary>
        public VfxCompiledMaterial BuildMaterial(int i, bool lite)
        {
            var list = lite ? this.lite : materials;
            if (i < 0 || i >= list.Length) return null;
            if (list[i] == null)
            {
                var raw = materialsRaw != null && i < materialsRaw.Count ? materialsRaw[i] as Dictionary<string, object> : null;
                list[i] = raw != null ? VfxMaterials.CompileMaterial(raw, lite) : null;
            }
            return list[i];
        }

        public bool HasMaterial(int i) => materialsRaw != null && i >= 0 && i < materialsRaw.Count && materialsRaw[i] is Dictionary<string, object>;
    }

    /// <summary>放置参数。</summary>
    public sealed class FxPlace
    {
        public double[] pos, mountRot, rootRot;
        public double? yaw, pitch, roll, groundZ;
        public bool? mirror, flipY;
        public bool meanNullMountRot, meanNullRootRot;
    }

    /// <summary>一个 gather 出来的绘制条目（还没有几何）。</summary>
    public sealed class FxEntry
    {
        public string part;
        public int node, submesh;
        public VfxCompiledMaterial mat;
        public Dictionary<string, object> ov;
        public double order, layer, dist;
        public bool ground;
        public FxEffect effect;
        public string meshKey;
        public string kind;
        public int first, count;
        public int seq;
    }

    /// <summary>一个 TrailRenderer 实例的环形点历史。</summary>
    public sealed class FxTrailState
    {
        public float[] pts = new float[256 * 4];
        public int n, head;
        public bool emitting;
    }

    public sealed class FxEffect
    {
        public const double STOP_FADE = 0.6;
        /// <summary>客户端 Direction 枚举的世界 yaw（UP 0, RIGHT 1, DOWN 2, LEFT 3）。</summary>
        public static readonly double[] DIR_YAW = { Math.PI / 2, 0, -Math.PI / 2, Math.PI };

        static readonly Dictionary<int, string> RENDER_MODE = new Dictionary<int, string>
        {
            [0] = "billboard", [1] = "stretch", [2] = "horizontal", [3] = "vertical", [4] = "mesh", [5] = "none",
        };

        static readonly Dictionary<int, string> ALIGN = new Dictionary<int, string>
        {
            [0] = "view", [1] = "world", [2] = "local", [3] = "facing", [4] = "velocity",
        };

        public FxEffectDef def;
        public int id;
        public bool lite;
        public Func<string, PsMeshData> lib;
        public float[] loc;
        public byte[] act, hier, prevHier;
        public float[] actAt;
        public List<float[]> world = new List<float[]>();
        public byte[] forcedOff;
        public Dictionary<int, Dictionary<string, object>> matOv = new Dictionary<int, Dictionary<string, object>>();
        public Dictionary<int, Dictionary<string, object>> rendOv = new Dictionary<int, Dictionary<string, object>>();
        public PSys[] sys;
        public Dictionary<int, FxTrailState> trails = new Dictionary<int, FxTrailState>();
        public Dictionary<int, List<double[]>> linePts = new Dictionary<int, List<double[]>>();
        public double[] anchor = { 0, 0, 0 };
        public double yaw, pitch, roll;
        public bool mirror;
        public bool flipY;
        public double[] mountRot, rootRot;
        public double groundZ, time, delay;
        public string state = "play";
        public double linger;
        public bool started;
        public Action<FxEffect> track;
        public bool hidden, pausedBy;
        public object owner;
        public double[] tint;
        public double speed = 1, ttl = double.PositiveInfinity;
        public Action<FxEffect> onFinish;
        public object data;
        public object handle;
        public double? fade; public double stopT;

        static int seq;
        static readonly Random _rand = new Random(12345);

        static readonly float[] _m = VfxMath.Mat4();
        static readonly double[] _q = { 0, 0, 0, 1 }, _q2 = { 0, 0, 0, 1 }, _p3 = { 0, 0, 0 }, _s3 = { 1, 1, 1 };
        static readonly float[] MIRROR = VfxMath.Mat4();
        static readonly double[] _qa = { 0, 0, 0, 1 };

        static double Num(object v, double d) => v is double x && !double.IsNaN(x) && !double.IsInfinity(x) ? x : d;
        static bool On(object v) => v is bool b ? b : v is double x && x == 1;
        static bool IsObj(object v) => v is Dictionary<string, object>;
        static object Get(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) ? v : null;
        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;
        static double[] Arr(object v) => v is List<object> l ? l.ConvertAll(x => Num(x, 0)).ToArray() : null;
        static List<object> ListOr(object v) => v as List<object> ?? new List<object>();

        /// <summary>网格引用（{ mesh }、{ builtin } 或 'builtin:Quad'）→ 库键。</summary>
        public static string MeshRef(object v)
        {
            if (v is string s) return string.IsNullOrEmpty(s) ? null : s;
            var d = v as Dictionary<string, object>;
            if (d != null && Get(d, "mesh") is string m) return m;
            if (d != null && Get(d, "builtin") is string b) return "builtin:" + b;
            return null;
        }

        /// <summary>ParticleSystemRenderer 的渲染器信息。</summary>
        static PsRenderer PsrInfo(Dictionary<string, object> r)
        {
            if (r == null) return null;
            string mode;
            if (Get(r, "renderMode") is string rm)
                mode = rm == "horizontalBillboard" ? "horizontal" : rm == "verticalBillboard" ? "vertical" : rm;
            else
            {
                mode = RENDER_MODE.TryGetValue((int)Num(Get(r, "m_RenderMode"), 0), out var mm) ? mm : null;
                if (mode == null) mode = "billboard";
            }
            string align;
            if (Get(r, "renderAlignment") is string ra) align = ra;
            else align = ALIGN.TryGetValue((int)Num(Get(r, "m_RenderAlignment"), 0), out var av) ? av : null;
            if (string.IsNullOrEmpty(align)) align = "view";
            return new PsRenderer
            {
                enabled = !(Get(r, "m_Enabled") is bool eb && !eb) && !(Get(r, "m_Enabled") is double ed && ed == 0),
                mode = mode, align = align,
                sortMode = (int)Num(Get(r, "m_SortMode"), 0),
                fudge = Num(Get(r, "m_SortingFudge"), 0),
                order = Num(Get(r, "m_SortingOrder"), 0),
                layer = Num(Get(r, "m_SortingLayer"), 0),
                pivot = Get(r, "m_Pivot") is List<object> pv ? pv.ConvertAll(x => Num(x, 0)).ToArray() : null,
                flip = Get(r, "m_Flip") is List<object> fv ? fv.ConvertAll(x => Num(x, 0)).ToArray() : null,
                lengthScale = Num(Get(r, "m_LengthScale"), 2),
                velocityScale = Num(Get(r, "m_VelocityScale"), 0),
                cameraVelocityScale = Num(Get(r, "m_CameraVelocityScale"), 0),
                minSize = Num(Get(r, "m_MinParticleSize"), 0),
                maxSize = Num(Get(r, "m_MaxParticleSize"), 0.5),
                mesh = MeshRef(Get(r, "m_Mesh")),
                mats = ListOr(Get(r, "materials")),
                streams = VfxGeom.StreamLayout(r),
            };
        }

        static FxTrailParams TrailParams(object p)
        {
            var P = IsObj(p) ? (Dictionary<string, object>)p : new Dictionary<string, object>();
            List<double[]> curve;
            var wc = Get(P, "widthCurve");
            if (wc is List<object> wcl) curve = wcl.ConvertAll(x => x is List<object> row ? row.ConvertAll(y => Num(y, 0)).ToArray() : new double[] { 0, 1 });
            else if (wc is Dictionary<string, object> wcd && Get(wcd, "keys") is List<object> keys) curve = keys.ConvertAll(x => x is List<object> row ? row.ConvertAll(y => Num(y, 0)).ToArray() : new double[] { 0, 1 });
            else curve = new List<double[]> { new double[] { 0, 1, 0, 0 } };
            return new FxTrailParams
            {
                width = Num(Get(P, "widthMultiplier"), 1),
                widthCurve = curve,
                color = new VfxCurves.GradientLut(VfxCurves.Gradient.Parse(Obj(Get(P, "colorGradient")))),
                alignment = (int)Num(Get(P, "alignment"), 0),
                textureMode = (int)Num(Get(P, "textureMode"), 0),
            };
        }

        /// <summary>编译一个 prefab 描述符（共享，不可变）。</summary>
        public static FxEffectDef CompileEffect(Dictionary<string, object> desc, Func<string, PsMeshData> lib = null)
        {
            var nodesRaw = Get(desc, "nodes") as List<object>;
            var nodes = new List<Dictionary<string, object>>();
            if (nodesRaw != null) foreach (var nd in nodesRaw) nodes.Add(nd as Dictionary<string, object>);
            int n = nodes.Count;
            var def = new FxEffectDef
            {
                key = Get(desc, "key") as string ?? "",
                desc = desc, n = n, nodes = nodes,
                parent = new int[n], baseTrs = new float[n * 10], activeBase = new byte[n],
                ps = new PsDef[n], psr = new PsRenderer[n], mesh = new FxMeshR[n], skinned = new FxSkinnedR[n],
                trail = new FxTrailR[n], line = new FxLineR[n], hasPsAncestor = new byte[n],
                textures = ListOr(Get(desc, "textures")), meshes = ListOr(Get(desc, "meshes")),
                stats = Obj(Get(desc, "stats")) ?? new Dictionary<string, object>(),
                refs = ListOr(Get(desc, "refs")),
                materialsRaw = Get(desc, "materials") as List<object>,
            };
            def.materials = new VfxCompiledMaterial[def.materialsRaw != null ? def.materialsRaw.Count : 0];
            def.lite = new VfxCompiledMaterial[def.materials.Length];
            var res = new VfxShapeRes
            {
                mesh = key =>
                {
                    var md = lib != null ? lib(key) : null;
                    return md == null ? null : new VfxMesh { positions = md.positions, normals = md.normals, submeshes = md.submeshes };
                },
            };
            var clipsRaw = Get(desc, "clips") as List<object>;
            if (clipsRaw != null) foreach (var c in clipsRaw) def.clips.Add(VfxClips.CompileClip(c as Dictionary<string, object>));

            for (int i = 0; i < n; i++)
            {
                var nd = nodes[i];
                def.parent[i] = Get(nd, "parent") == null ? -1 : (int)Num(Get(nd, "parent"), 0);
                var p = Arr(Get(nd, "pos")) ?? new double[] { 0, 0, 0 };
                var q = Arr(Get(nd, "rot")) ?? new double[] { 0, 0, 0, 1 };
                var s = Arr(Get(nd, "scale")) ?? new double[] { 1, 1, 1 };
                int o = i * 10;
                def.baseTrs[o] = (float)Num(p[0], 0); def.baseTrs[o + 1] = (float)Num(p[1], 0); def.baseTrs[o + 2] = (float)Num(p[2], 0);
                def.baseTrs[o + 3] = (float)Num(q[0], 0); def.baseTrs[o + 4] = (float)Num(q[1], 0);
                def.baseTrs[o + 5] = (float)Num(q[2], 0); def.baseTrs[o + 6] = (float)Num(q[3], 1);
                def.baseTrs[o + 7] = (float)Num(s[0], 1); def.baseTrs[o + 8] = (float)Num(s[1], 1); def.baseTrs[o + 9] = (float)Num(s[2], 1);
                def.activeBase[i] = Get(nd, "active") is bool ab && !ab || Get(nd, "active") is double ad && ad == 0 ? (byte)0 : (byte)1;
                var psNode = Obj(Get(nd, "particleSystem"));
                if (psNode != null)
                {
                    def.ps[i] = PSys.CompileSystem(psNode, Obj(Get(nd, "particleSystemRenderer")), res);
                    var sub = Obj(Get(psNode, "SubModule"));
                    if (sub != null && Get(sub, "subEmitters") is List<object> ses)
                        foreach (var se in ses)
                        {
                            var so = Obj(se);
                            var em = Obj(Get(so, "emitter"));
                            if (so != null && em != null && Get(em, "node") != null) def.subNodes.Add((int)Num(Get(em, "node"), 0));
                        }
                }
                var psrNode = Obj(Get(nd, "particleSystemRenderer"));
                if (psrNode != null) def.psr[i] = PsrInfo(psrNode);
                var mrNode = Obj(Get(nd, "meshRenderer"));
                if (mrNode != null && Get(nd, "meshFilter") != null)
                    def.mesh[i] = new FxMeshR
                    {
                        enabled = !(Get(mrNode, "m_Enabled") is bool mb && !mb) && !(Get(mrNode, "m_Enabled") is double md && md == 0),
                        mesh = MeshRef(Get(nd, "meshFilter")),
                        order = Num(Get(mrNode, "m_SortingOrder"), 0), layer = Num(Get(mrNode, "m_SortingLayer"), 0),
                        mats = ListOr(Get(mrNode, "materials")),
                    };
                var skNode = Obj(Get(nd, "skinnedMeshRenderer"));
                if (skNode != null)
                {
                    var bones = new List<int>();
                    if (Get(skNode, "m_Bones") is List<object> bl)
                        foreach (var b in bl) bones.Add(Obj(b) != null && Get(Obj(b), "node") != null ? (int)Num(Get(Obj(b), "node"), 0) : -1);
                    def.skinned[i] = new FxSkinnedR
                    {
                        enabled = !(Get(skNode, "m_Enabled") is bool sb && !sb) && !(Get(skNode, "m_Enabled") is double sd && sd == 0),
                        mesh = MeshRef(Get(skNode, "m_Mesh")), bones = bones,
                        order = Num(Get(skNode, "m_SortingOrder"), 0), layer = Num(Get(skNode, "m_SortingLayer"), 0),
                        mats = ListOr(Get(skNode, "materials")),
                    };
                }
                var trNode = Obj(Get(nd, "trailRenderer"));
                if (trNode != null)
                    def.trail[i] = new FxTrailR
                    {
                        enabled = !(Get(trNode, "m_Enabled") is bool tb && !tb) && !(Get(trNode, "m_Enabled") is double td && td == 0),
                        time = Math.Max(0.01, Num(Get(trNode, "m_Time"), 1)),
                        minDist = Math.Max(0, Num(Get(trNode, "m_MinVertexDistance"), 0.1)),
                        emitting = !(Get(trNode, "m_Emitting") is bool eb2 && !eb2) && !(Get(trNode, "m_Emitting") is double ed2 && ed2 == 0),
                        p = TrailParams(Get(trNode, "m_Parameters")),
                        order = Num(Get(trNode, "m_SortingOrder"), 0), layer = Num(Get(trNode, "m_SortingLayer"), 0),
                        mats = ListOr(Get(trNode, "materials")),
                    };
                var lnNode = Obj(Get(nd, "lineRenderer"));
                if (lnNode != null)
                {
                    var pts = new List<double[]>();
                    if (Get(lnNode, "m_Positions") is List<object> pl)
                        foreach (var pp in pl) if (pp is List<object> row) pts.Add(row.ConvertAll(x => Num(x, 0)).ToArray());
                    def.line[i] = new FxLineR
                    {
                        enabled = !(Get(lnNode, "m_Enabled") is bool lb && !lb) && !(Get(lnNode, "m_Enabled") is double ld && ld == 0),
                        points = pts, world = On(Get(lnNode, "m_UseWorldSpace")), loop = On(Get(lnNode, "m_Loop")),
                        p = TrailParams(Get(lnNode, "m_Parameters")),
                        order = Num(Get(lnNode, "m_SortingOrder"), 0), layer = Num(Get(lnNode, "m_SortingLayer"), 0),
                        mats = ListOr(Get(lnNode, "materials")),
                    };
                }
                var anim = Obj(Get(nd, "animator"));
                if (anim != null && On(Get(anim, "enabled") ?? true) && Get(anim, "default") != null)
                    def.animators.Add(new FxAnimator { node = i, clip = (int)Num(Get(anim, "default"), 0) });
                else
                {
                    var anim2 = Obj(Get(nd, "animation"));
                    if (anim2 != null && On(Get(anim2, "enabled") ?? true) && Get(anim2, "default") != null
                        && On(Get(anim2, "playAutomatically") ?? true))
                        def.animators.Add(new FxAnimator { node = i, clip = (int)Num(Get(anim2, "default"), 0) });
                }
                var behaviours = Get(nd, "behaviours") as List<object>;
                if (behaviours != null)
                    foreach (var bv in behaviours)
                    {
                        var b = Obj(bv);
                        if (b == null || (Get(b, "enabled") is bool be && !be)) continue;
                        var f = Obj(Get(b, "fields")) ?? new Dictionary<string, object>(StringComparer.Ordinal);
                        string cls = Get(b, "class") as string;
                        switch (cls)
                        {
                            case "ParticleEffect":
                            case "EmptyEffect":
                                if (def.pe == null) def.pe = f;
                                break;
                            case "ProjectileEffect": def.proj = f; break;
                            case "FxDelay": def.fxDelay[i] = Math.Max(0, Num(Get(f, "_delayTime"), 0)); break;
                            case "FxUVTweener":
                            case "FxUVTweenerAdvance":
                                def.tweeners.Add(new FxTweener
                                {
                                    node = i, x = Num(Get(f, "xspeed"), 0), y = Num(Get(f, "yspeed"), 0),
                                    second = On(Get(f, "useSecondMap")) ? Convert.ToString(Get(f, "secondMapName")) ?? "" : null,
                                    sx = Num(Get(f, "secondXSpeed"), 0), sy = Num(Get(f, "secondYSpeed"), 0),
                                    keep = On(Get(f, "keepInitOffset") ?? 1d),
                                    period = cls == "FxUVTweenerAdvance" && On(Get(f, "tweenRepeat")) ? Math.Max(0, Num(Get(f, "tweenAnmTime"), 0)) : 0,
                                    extra = ListOr(Get(f, "extraMapSettings")),
                                });
                                break;
                            case "FxUVRotation":
                                def.uvRot.Add(new FxUvRot
                                {
                                    node = i,
                                    flags = new[] { On(Get(f, "_rotateTex1")), On(Get(f, "_rotateTex2")), On(Get(f, "_rotateTex3")), On(Get(f, "_rotateTex4")) },
                                    angles = new[] { Num(Get(f, "angle1") ?? Get(f, "_angle1"), 0), Num(Get(f, "_angle2"), 0), Num(Get(f, "_angle3"), 0), Num(Get(f, "_angle4"), 0) },
                                });
                                break;
                            case "FxLODSetting":
                            {
                                var lod = new FxLod();
                                if (Get(f, "_disableObjects") is List<object> dis)
                                    foreach (var d in dis) if (Obj(d) != null && Get(Obj(d), "node") != null) lod.disable.Add((int)Num(Get(Obj(d), "node"), 0));
                                if (Get(f, "_particleDetailsHookers") is List<object> hooks)
                                    foreach (var h in hooks)
                                    {
                                        var ho = Obj(h);
                                        var part = Obj(Get(ho, "_particle"));
                                        if (ho != null && part != null && Get(part, "node") != null)
                                            lod.hook[(int)Num(Get(part, "node"), 0)] = Math.Max(0, Math.Min(1, Num(Get(ho, "_detailPercentage"), 1)));
                                    }
                                def.lod = lod;
                                break;
                            }
                            case "FollowMountPoint":
                                def.follow = new FxFollow { mount = (int)Num(Get(f, "_mountPointType"), 0), keepRot = On(Get(f, "_keepOriginRotation")), scale = On(Get(f, "_followScale")) };
                                break;
                            case "FollowOwner":
                            case "FollowOwnerRootTileHeight":
                            case "FollowTileHeight":
                                if (def.follow == null) def.follow = new FxFollow { mount = 0, keepRot = true, owner = true };
                                break;
                            case "FollowDirection":
                                def.direction = new FxDirection { fourDir = On(Get(f, "_useFourDir")), leftIsDefault = On(Get(f, "_leftIsDefault")), reverseBack = On(Get(f, "_reverseWhenFaceToBack")) };
                                break;
                            case "OnPlayEmitter":
                            case "OnPlayEmitterIf":
                            {
                                var keys = new List<string>();
                                if (Get(f, "_effects") is List<object> ope)
                                    foreach (var k in ope) keys.Add((Convert.ToString(k) ?? "").ToLowerInvariant());
                                def.onPlay.Add(new FxOnPlay { keys = keys, delay = Num(Get(f, "_preDelay"), 0), cond = cls == "OnPlayEmitterIf" ? f : null });
                                break;
                            }
                            case "OnFinishEmitter":
                                if (Get(f, "_effects") is List<object> ofe)
                                    foreach (var k in ofe) def.onFinish.Add((Convert.ToString(k) ?? "").ToLowerInvariant());
                                break;
                            case "SwitchableBackEffect":
                                def.switchableBack = Get(f, "_backEffect") != null ? (Convert.ToString(Get(f, "_backEffect")) ?? "").ToLowerInvariant() : null;
                                break;
                            case "SwitchableRightEffect":
                                def.switchableRight = Get(f, "_rightEffect") != null ? (Convert.ToString(Get(f, "_rightEffect")) ?? "").ToLowerInvariant() : null;
                                def.switchableReverse = On(Get(f, "_reverseLeftRight"));
                                def.switchableRightSet = true;
                                break;
                            case "SwitchableEffectByFaceDirection":
                                def.switchableUp = Get(f, "_upEffect") != null ? (Convert.ToString(Get(f, "_upEffect")) ?? "").ToLowerInvariant() : null;
                                def.switchableDown = Get(f, "_downEffect") != null ? (Convert.ToString(Get(f, "_downEffect")) ?? "").ToLowerInvariant() : null;
                                def.switchableLeft = Get(f, "_leftEffect") != null ? (Convert.ToString(Get(f, "_leftEffect")) ?? "").ToLowerInvariant() : null;
                                break;
                            case "ColorModifier":
                                if (Get(f, "_color") is List<object> col) def.colorMod = col.ConvertAll(x => Num(x, 1)).ToArray();
                                break;
                            case "PauseAnotherEffect":
                                if (Get(f, "_effect") != null)
                                    def.pauses.Add(new FxPauseDef { key = (Convert.ToString(Get(f, "_effect")) ?? "").ToLowerInvariant(), delay = Math.Max(0, Num(Get(f, "_preDelay"), 0)) });
                                break;
                            case "PauseEffectIf":
                            {
                                int Ck(object v) => Num(v, 0) == 1 ? 1 : Num(v, 0) == 2 ? 2 : 0;
                                var conds = new List<FxPauseCond>();
                                void Add(int c, FxPauseCond q) { if (c != 0) { q.no = c == 2; conds.Add(q); } }
                                var list = new List<double>();
                                if (Get(f, "_pauseWhenAbnormalFlags") is List<object> paf) foreach (var x in paf) list.Add(Num(x, -1));
                                var flags = new List<int> { (int)Num(Get(f, "_pauseWhenAbnormalFlag"), -1) };
                                foreach (var x in list) flags.Add((int)x);
                                Add(Ck(Get(f, "_checkAbnormalFlag")), new FxPauseCond { kind = "flag", flags = flags.FindAll(x => x >= 0).ToArray() });
                                Add(Ck(Get(f, "_checkNotInAbnormalFlag")), new FxPauseCond { kind = "notFlag", flags = new[] { (int)Num(Get(f, "_pauseWhenNotInAbnormalFlag"), 0) } });
                                Add(Ck(Get(f, "_checkAbnormalCombo")), new FxPauseCond { kind = "combo", combo = Num(Get(f, "_pauseWhenAbnormalCombo"), -1) });
                                Add(Ck(Get(f, "_checkFaceToBack")), new FxPauseCond { kind = "back" });
                                Add(Ck(Get(f, "_checkFaceToRight")), new FxPauseCond { kind = "right" });
                                var unknownNames = new[] { "_checkAbnormalImmune", "_checkUnitModeIndex", "_checkContainBuff", "_checkCharacterSharedBlackboardKey", "_checkState", "_checkDisappear" };
                                bool unknown = false;
                                foreach (var nm in unknownNames) if (Ck(Get(f, nm)) > 0) unknown = true;
                                if (conds.Count > 0 || unknown) def.pause = new FxPause { conds = conds, unknown = unknown, all = On(Get(f, "_requireAllConditions")) };
                                break;
                            }
                        }
                    }
            }
            int rootIdx = Get(desc, "root") is double rr && rr >= 0 && rr < n ? (int)rr : 0;
            if (n > 0) def.activeBase[rootIdx] = 1;
            def.rootPos = n > 0
                ? new[] { (double)def.baseTrs[rootIdx * 10], def.baseTrs[rootIdx * 10 + 1], def.baseTrs[rootIdx * 10 + 2] }
                : new double[] { 0, 0, 0 };
            if (n > 0)
            {
                def.baseTrs[rootIdx * 10] = 0; def.baseTrs[rootIdx * 10 + 1] = 0; def.baseTrs[rootIdx * 10 + 2] = 0;
            }
            for (int i = 0; i < n; i++)
            {
                int p = def.parent[i];
                while (p >= 0) { if (def.ps[p] != null) { def.hasPsAncestor[i] = 1; break; } p = def.parent[p]; }
            }
            var pe = def.pe ?? def.proj ?? new Dictionary<string, object>(StringComparer.Ordinal);
            def.delayToPlay = Math.Max(0, Num(Get(pe, "_delayToPlay"), 0));
            def.randomDelay = Math.Max(0, Num(Get(pe, "_randomPlayDelay"), 0));
            def.delayToFinish = Math.Max(0, Num(Get(pe, "_delayToFinish"), 0));
            def.maxLifetime = Num(Get(pe, "_maxLifetime"), -1);
            def.isLoop = On(Get(pe, "_isLoop"));
            def.spawn = (int)Num(Get(def.pe, "_spawnLocation"), 0);
            def.holdByOwner = On(Get(def.pe, "_holdByOwner"));
            def.rotateType = (int)Num(Get(def.pe, "_rotateType"), 0);
            def.leftIsDefault = On(Get(def.pe, "_leftIsDefault"));
            def.rotY = def.pe != null ? NodeOf(Get(def.pe, "_rotationY")) : -1;
            def.rotZ = def.pe != null ? NodeOf(Get(def.pe, "_rotationZ")) : -1;
            if (Get(pe, "_inactiveOnFinish") is List<object> iof)
                foreach (var x in iof) { var d = Obj(x); if (d != null && Get(d, "node") != null) def.inactiveOnFinish.Add((int)Num(Get(d, "node"), 0)); }
            if (Get(def.proj, "_inactiveOnHit") is List<object> ioh)
                foreach (var x in ioh) { var d = Obj(x); if (d != null && Get(d, "node") != null) def.inactiveOnHit.Add((int)Num(Get(d, "node"), 0)); }
            def.flipIfLeft = On(Get(def.proj, "_flipIfLeft"));
            def.rotate180Y = On(Get(def.proj, "_rotate180Y"));
            int mdv = (int)Num(Get(pe, "_mainDir"), 1);
            def.mainYaw = (def.rotateType == 2 || def.rotateType == 4 || def.proj != null) && mdv >= 0 && mdv <= 3 ? DIR_YAW[mdv] : 0;
            def.useBodyRotation = On(Get(def.pe, "_useBodyRotation"));
            foreach (var nd in nodes)
            {
                if (nd == null) continue;
                var pos = Arr(Get(nd, "pos"));
                if ((Get(nd, "name") as string) == "static_offset" && (int)Num(Get(nd, "parent"), 0) == (Get(desc, "root") is double rv ? (int)rv : 0) && pos != null)
                { def.back = Num(pos[2], 0) > 0; break; }
            }
            bool anyLoopPs = false;
            for (int i = 0; i < n; i++) if (def.ps[i] != null && def.ps[i].looping && def.ps[i].playOnAwake) { anyLoopPs = true; break; }
            bool anyLoopClip = false;
            foreach (var a in def.animators) if (a.clip >= 0 && a.clip < def.clips.Count && def.clips[a.clip].loop) { anyLoopClip = true; break; }
            def.loops = def.isLoop || anyLoopPs || anyLoopClip;
            return def;
        }

        static int NodeOf(object v)
        {
            var d = Obj(v);
            return d != null && Get(d, "node") != null ? (int)Num(Get(d, "node"), 0) : -1;
        }

        // ---- 实例 ----------------------------------------------------------------------------------------

        public FxEffect(FxEffectDef def, uint seed = 0, bool lite = false, double emission = 1, Func<string, PsMeshData> lib = null)
        {
            this.def = def;
            id = ++seq;
            this.lite = lite;
            this.lib = lib;
            time = 0; state = "play"; linger = 0; started = false; track = null; hidden = false; pausedBy = false;
            owner = null; tint = def.colorMod; speed = 1; ttl = double.PositiveInfinity; onFinish = null; data = null;
            handle = null; stopT = 0;
            int n = def.n;
            loc = (float[])def.baseTrs.Clone();
            act = (byte[])def.activeBase.Clone();
            hier = new byte[n];
            prevHier = new byte[n];
            actAt = new float[n];
            for (int i = 0; i < n; i++) { actAt[i] = -1; world.Add(VfxMath.Mat4()); }
            forcedOff = new byte[n];
            sys = new PSys[n];
            delay = def.delayToPlay + (def.randomDelay > 0 ? _rand.NextDouble() * def.randomDelay : 0);
            double em = emission * (this.lite ? 0.5 : 1);
            uint seed0 = seed != 0 ? seed : (uint)(_rand.NextDouble() * 4294967296.0);
            for (int i = 0; i < n; i++)
            {
                if (def.ps[i] == null) continue;
                double e = em;
                if (this.lite && def.lod != null && def.lod.hook.TryGetValue(i, out var hv)) e *= hv;
                sys[i] = new PSys(def.ps[i], (uint)(seed0 + (uint)i * 7919), e, def.subNodes.Contains(i));
            }
            for (int i = 0; i < n; i++)
            {
                var pd = def.ps[i];
                if (pd == null || pd.sub == null) continue;
                var ch = sys[i].children;
                ch.Clear();
                foreach (var s in pd.sub)
                {
                    int node = (int)Num(s.node, 0);
                    if (node >= 0 && node < n && sys[node] != null)
                        ch.Add(new PsChild { sys = sys[node], type = s.type, props = s.props, prob = s.prob });
                }
            }
            if (this.lite && def.lod != null)
                foreach (var nd in def.lod.disable)
                    if (nd >= 0 && nd < n) { act[nd] = 0; forcedOff[nd] = 1; }
            foreach (var nd in def.fxDelay.Keys)
                if (nd >= 0 && nd < n) act[nd] = 0;
        }

        /// <summary>把完成过的实例重置成新的（system.js 按 prefab / 档池化）；seed 重设它的系统。</summary>
        public FxEffect Reset(uint seed)
        {
            var def = this.def;
            int n = def.n;
            Array.Copy(def.baseTrs, loc, def.baseTrs.Length);
            Array.Copy(def.activeBase, act, n);
            Array.Clear(hier, 0, n); Array.Clear(prevHier, 0, n); Array.Clear(forcedOff, 0, n);
            for (int i = 0; i < n; i++) actAt[i] = -1;
            matOv.Clear(); rendOv.Clear(); trails.Clear(); linePts.Clear();
            anchor[0] = anchor[1] = anchor[2] = 0;
            yaw = pitch = roll = 0; mirror = false; flipY = false; groundZ = 0; mountRot = null; rootRot = null;
            time = 0;
            delay = def.delayToPlay + (def.randomDelay > 0 ? _rand.NextDouble() * def.randomDelay : 0);
            state = "play"; linger = 0; started = false; track = null; hidden = false; pausedBy = false; owner = null;
            tint = def.colorMod; speed = 1; ttl = double.PositiveInfinity; onFinish = null; data = null;
            handle = null; fade = 1; stopT = 0;
            uint seed0 = seed != 0 ? seed : (uint)(_rand.NextDouble() * 4294967296.0);
            for (int i = 0; i < n; i++)
            {
                var s = sys[i];
                if (s == null) continue;
                s.Clear(); s.playing = false; s.emitting = false; s.deaths = 0; s.prevPos = null; s.started = false;
                s.rate = def.ps[i].emission != null ? def.ps[i].emission.rate : null;
                s.sizeX = def.ps[i].size != null ? def.ps[i].size.x : null;
                s.startColor = def.ps[i].startColor;
                s.rng.ResetSeed((uint)(seed0 + (uint)i * 7919));
            }
            if (lite && def.lod != null)
                foreach (var nd in def.lod.disable)
                    if (nd >= 0 && nd < n) { act[nd] = 0; forcedOff[nd] = 1; }
            foreach (var nd in def.fxDelay.Keys)
                if (nd >= 0 && nd < n) act[nd] = 0;
            return this;
        }

        /// <summary>放置（锚点、朝向、镜像、地面高度、挂点旋转）。</summary>
        public FxEffect Place(FxPlace o)
        {
            if (o.pos != null) { anchor[0] = o.pos[0]; anchor[1] = o.pos[1]; anchor[2] = o.pos[2]; }
            if (o.yaw.HasValue) yaw = o.yaw.Value;
            if (o.pitch.HasValue) pitch = o.pitch.Value;
            if (o.roll.HasValue) roll = o.roll.Value;
            if (o.mirror.HasValue) mirror = o.mirror.Value;
            if (o.flipY.HasValue) flipY = o.flipY.Value;
            if (o.groundZ.HasValue) groundZ = o.groundZ.Value;
            if (o.mountRot != null && o.mountRot.Length == 4)
            {
                if (mountRot == null) mountRot = new double[] { 0, 0, 0, 1 };
                Array.Copy(o.mountRot, mountRot, 4);
            }
            else if (o.meanNullMountRot) mountRot = null;
            if (o.rootRot != null && o.rootRot.Length == 4)
            {
                if (rootRot == null) rootRot = new double[] { 0, 0, 0, 1 };
                Array.Copy(o.rootRot, rootRot, 4);
            }
            else if (o.meanNullRootRot) rootRot = null;
            return this;
        }

        public bool Done => state == "done";

        /// <summary>prefab 是否画 LineRenderer。</summary>
        public bool HasLines
        {
            get
            {
                foreach (var l in def.line) if (l != null) return true;
                return false;
            }
        }

        /// <summary>游戏给的 LineRenderer 端点（世界坐标，Unity 系）。</summary>
        public void LinkLines(double[] from, double[] to)
        {
            for (int i = 0; i < def.n; i++)
            {
                if (def.line[i] == null) continue;
                if (!linePts.TryGetValue(i, out var p) || p.Count != 2)
                {
                    p = new List<double[]> { new double[] { 0, 0, 0 }, new double[] { 0, 0, 0 } };
                    linePts[i] = p;
                }
                for (int k = 0; k < 3; k++) { p[0][k] = from[k]; p[1][k] = to[k]; }
            }
        }

        public double Ctime => time - delay;

        /// <summary>停止（游戏结束它）：循环特效停止发射，粒子走完后结束；`hit` 也立刻隐藏 _inactiveOnHit。</summary>
        public void Stop(bool hit = false)
        {
            if (state == "done") return;
            foreach (var nd in def.inactiveOnFinish) { forcedOff[nd] = 1; act[nd] = 0; }
            if (hit) foreach (var nd in def.inactiveOnHit) { forcedOff[nd] = 1; act[nd] = 0; }
            foreach (var s in sys) if (s != null) s.StopEmitting();
            foreach (var t in trails.Values) t.emitting = false;
            if (state == "play") { state = "stopping"; stopT = 0; }
        }

        /// <summary>立刻移除。</summary>
        public void Kill()
        {
            state = "done";
            foreach (var s in sys) if (s != null) s.Clear();
            trails.Clear();
        }

        // ---- 剪辑 sink ------------------------------------------------------------------------------------

        sealed class FxSink : IClipSink
        {
            readonly FxEffect e;
            public FxSink(FxEffect e) { this.e = e; }

            public void Transform(object node, double[] pos, double[] rot, double[] scale, double[] euler)
            {
                int nd = (int)Num(node, 0);
                int o = nd * 10;
                var L = e.loc;
                if (pos != null) for (int k = 0; k < 3; k++) if (!double.IsNaN(pos[k])) L[o + k] = (float)pos[k];
                if (rot != null)
                {
                    for (int k = 0; k < 4; k++) if (!double.IsNaN(rot[k])) L[o + 3 + k] = (float)rot[k];
                    double l = FxMath.Hypot(L[o + 3], L[o + 4], L[o + 5], L[o + 6]);
                    if (l == 0) l = 1;
                    L[o + 3] = (float)(L[o + 3] / l); L[o + 4] = (float)(L[o + 4] / l);
                    L[o + 5] = (float)(L[o + 5] / l); L[o + 6] = (float)(L[o + 6] / l);
                }
                else if (euler != null)
                {
                    // 缺的轴保留节点自己的欧拉角
                    var b = e.BaseEuler(nd);
                    VfxMath.QuatEuler(double.IsNaN(euler[0]) ? b[0] : euler[0], double.IsNaN(euler[1]) ? b[1] : euler[1],
                        double.IsNaN(euler[2]) ? b[2] : euler[2], _q2);
                    L[o + 3] = (float)_q2[0]; L[o + 4] = (float)_q2[1]; L[o + 5] = (float)_q2[2]; L[o + 6] = (float)_q2[3];
                }
                if (scale != null) for (int k = 0; k < 3; k++) if (!double.IsNaN(scale[k])) L[o + 7 + k] = (float)scale[k];
            }

            public void Active(object node, bool v)
            {
                int nd = (int)Num(node, 0);
                if (e.forcedOff[nd] == 0 && !e.def.fxDelay.ContainsKey(nd)) e.act[nd] = v ? (byte)1 : (byte)0;
            }

            public void Material(object node, string type, string prop, int comp, double v)
            {
                int nd = (int)Num(node, 0);
                if (!e.matOv.TryGetValue(nd, out var ov)) { ov = new Dictionary<string, object>(StringComparer.Ordinal); e.matOv[nd] = ov; }
                if (comp < 0) ov[prop] = v;
                else
                {
                    if (!(ov.TryGetValue(prop, out var a) && a is double[] arr))
                    {
                        arr = e.BaseVec(nd, prop);
                        ov[prop] = arr;
                    }
                    if (comp < arr.Length) arr[comp] = v;
                }
            }

            public void Renderer(object node, string type, string path, double v)
            {
                int nd = (int)Num(node, 0);
                if (!e.rendOv.TryGetValue(nd, out var ov)) { ov = new Dictionary<string, object>(StringComparer.Ordinal); e.rendOv[nd] = ov; }
                if (path == "m_Parameters.widthMultiplier") ov["width"] = v;
                else if (path == "m_Time") ov["time"] = v;
                else if (path == "m_Enabled") ov["enabled"] = v > 0.5;
            }

            public void System(object node, string path, double v)
            {
                int nd = (int)Num(node, 0);
                if (nd >= 0 && nd < e.sys.Length && e.sys[nd] != null) e.sys[nd].OverrideField(path, v);
            }
        }

        FxSink __sink;
        public IClipSink Sink() { return __sink ?? (__sink = new FxSink(this)); }

        Dictionary<int, double[]> __eul;
        double[] BaseEuler(int node)
        {
            if (__eul == null) __eul = new Dictionary<int, double[]>();
            if (__eul.TryGetValue(node, out var e)) return e;
            int o = node * 10;
            var q = new[] { (double)def.baseTrs[o + 3], def.baseTrs[o + 4], def.baseTrs[o + 5], def.baseTrs[o + 6] };
            e = VfxClips.QuatToEuler(q);
            __eul[node] = e;
            return e;
        }

        /// <summary>渲染器起始的材质向量（它第一个材质里的值）。</summary>
        double[] BaseVec(int node, string prop)
        {
            var mats = (def.psr[node] != null ? def.psr[node].mats : null)
                ?? (def.mesh[node] != null ? def.mesh[node].mats : null)
                ?? (def.trail[node] != null ? def.trail[node].mats : null)
                ?? (def.line[node] != null ? def.line[node].mats : null)
                ?? (def.skinned[node] != null ? def.skinned[node].mats : null)
                ?? new List<object>();
            int mi = mats.FindIndex(x => x != null);
            var m = mi >= 0 ? def.BuildMaterial((int)Num(mats[mi], 0), lite) : null;
            if (m != null && m.vecs.TryGetValue(prop, out var v)) return v.ToArray();
            return prop.EndsWith("_ST", StringComparison.Ordinal) ? new double[] { 1, 1, 0, 0 } : new double[] { 1, 1, 1, 1 };
        }

        // ---- 更新 ----------------------------------------------------------------------------------------

        /// <summary>推进 dt 战斗秒。</summary>
        public void Update(double dt)
        {
            if (state == "done") return;
            if (track != null) { try { track(this); } catch { /* owner 走了：特效留在原地 */ } }
            dt *= speed;
            time += dt;
            var def = this.def;
            double ct = Ctime;
            if (ct < 0) return;
            if (state == "play" && time >= ttl) Stop();
            bool first = !started;
            started = true;
            foreach (var kv in def.fxDelay) if (forcedOff[kv.Key] == 0 && ct >= kv.Value) act[kv.Key] = 1;
            int n = def.n;
            for (int i = 0; i < n; i++)
            {
                int p = def.parent[i];
                prevHier[i] = hier[i];
                hier[i] = act[i] != 0 && (p < 0 || hier[p] != 0) ? (byte)1 : (byte)0;
                if (hier[i] != 0 && prevHier[i] == 0) actAt[i] = (float)ct;
            }
            foreach (var a in def.animators)
            {
                if (hier[a.node] == 0) continue;
                if (a.clip >= 0 && a.clip < def.clips.Count)
                    VfxClips.SampleClip(def.clips[a.clip], ct - Math.Max(0, actAt[a.node]), Sink());
            }
            if (def.animators.Count > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    int p = def.parent[i];
                    byte h = act[i] != 0 && (p < 0 || hier[p] != 0) ? (byte)1 : (byte)0;
                    if (h != 0 && hier[i] == 0 && prevHier[i] == 0) actAt[i] = (float)ct;
                    hier[i] = h;
                }
            }
            foreach (var tw in def.tweeners)
            {
                if (hier[tw.node] == 0) continue;
                double t = ct - Math.Max(0, actAt[tw.node]);
                if (tw.period > 0) t %= tw.period;
                Tween(tw.node, "_MainTex_ST", tw.x * t, tw.y * t, tw.keep);
                if (!string.IsNullOrEmpty(tw.second)) Tween(tw.node, tw.second + "_ST", tw.sx * t, tw.sy * t, tw.keep);
                foreach (var ex in tw.extra)
                {
                    var exd = Obj(ex);
                    if (exd != null && Get(exd, "name") != null)
                        Tween(tw.node, Convert.ToString(Get(exd, "name")) + "_ST", Num(Get(exd, "xspeed"), 0) * t, Num(Get(exd, "yspeed"), 0) * t, tw.keep);
                }
            }
            foreach (var r in def.uvRot)
            {
                if (!matOv.TryGetValue(r.node, out var ov)) { ov = new Dictionary<string, object>(StringComparer.Ordinal); matOv[r.node] = ov; }
                bool any = false;
                foreach (var f in r.flags) if (f) any = true;
                ov["_HG_UV_ROTATION"] = any ? 1d : 0d;
                for (int k = 0; k < 4; k++)
                {
                    double a = r.flags[k] ? r.angles[k] * Math.PI / 180 : 0;
                    double c = DetMath.Cos(a), s = DetMath.Sin(a);
                    ov["_Rotation" + k] = new[] { c, s, -s, c };
                }
            }
            Matrices();
            for (int i = 0; i < n; i++)
            {
                var s = sys[i];
                if (s == null) continue;
                if (hier[i] == 0) { if (s.playing && prevHier[i] != 0) { s.Clear(); s.playing = false; } continue; }
                var frame = Frame(i);
                if (!s.playing && !s.isSub)
                {
                    bool becameActive = prevHier[i] == 0 || first;
                    if (becameActive && (s.def.playOnAwake || (first && def.hasPsAncestor[i] != 0)) && state == "play") s.Play(frame);
                }
                if (s.playing) s.Update(dt, frame);
                else if (s.isSub) s.SetFrame(frame);
            }
            for (int i = 0; i < n; i++)
            {
                var tr = def.trail[i];
                if (tr == null) continue;
                if (!trails.TryGetValue(i, out var st))
                {
                    st = new FxTrailState { emitting = tr.emitting };
                    trails[i] = st;
                }
                double life = rendOv.TryGetValue(i, out var rov) && rov.TryGetValue("time", out var tv) && tv is double td ? td : tr.time;
                while (st.n > 0)
                {
                    int o = ((st.head - st.n + 256) % 256) * 4;
                    if (time - st.pts[o + 3] > life) st.n--; else break;
                }
                if (hier[i] == 0 || !st.emitting || state != "play") continue;
                var w = world[i];
                double x = w[12], y = w[13], z = w[14];
                if (st.n > 0)
                {
                    int o = ((st.head - 1 + 256) % 256) * 4;
                    double dx = x - st.pts[o], dy = y - st.pts[o + 1], dz = z - st.pts[o + 2];
                    if (dx * dx + dy * dy + dz * dz < tr.minDist * tr.minDist) continue;
                }
                int oo = st.head * 4;
                st.pts[oo] = (float)x; st.pts[oo + 1] = (float)y; st.pts[oo + 2] = (float)z; st.pts[oo + 3] = (float)time;
                st.head = (st.head + 1) % 256;
                if (st.n < 255) st.n++;
            }
            Lifecycle(dt);
        }

        void Tween(int node, string prop, double dx, double dy, bool keep)
        {
            if (!matOv.TryGetValue(node, out var ov)) { ov = new Dictionary<string, object>(StringComparer.Ordinal); matOv[node] = ov; }
            var baseV = BaseVec(node, prop);
            if (!(ov.TryGetValue(prop, out var a) && a is double[] arr))
            {
                arr = (double[])baseV.Clone();
                ov[prop] = arr;
            }
            arr[2] = (keep ? baseV[2] : 0) + dx;
            arr[3] = (keep ? baseV[3] : 0) + dy;
        }

        /// <summary>每节点的世界矩阵：锚点 · 朝向 · 层级上的局部 TRS，然后镜像。</summary>
        void Matrices()
        {
            var def = this.def;
            var L = loc;
            int n = def.n;
            for (int i = 0; i < n; i++)
            {
                int o = i * 10;
                _p3[0] = L[o]; _p3[1] = L[o + 1]; _p3[2] = L[o + 2];
                _q[0] = L[o + 3]; _q[1] = L[o + 4]; _q[2] = L[o + 5]; _q[3] = L[o + 6];
                _s3[0] = L[o + 7]; _s3[1] = L[o + 8]; _s3[2] = L[o + 9];
                if (i == 0)
                {
                    if (rootRot != null) { _q[0] = rootRot[0]; _q[1] = rootRot[1]; _q[2] = rootRot[2]; _q[3] = rootRot[3]; }
                    else if (def.proj != null) { _q[0] = 0; _q[1] = 0; _q[2] = 0; _q[3] = 1; }
                }
                if (i == def.rotZ) DirQuat(yaw - def.mainYaw, pitch, roll, _q);
                else if (i == 0 && def.rotZ < 0 && (yaw != 0 || pitch != 0 || roll != 0 || def.mainYaw != 0))
                {
                    DirQuat(yaw - def.mainYaw, pitch, roll, _q2);
                    VfxMath.QuatMul(_q2, _q, _q);
                    VfxMath.QuatNormalize(_q);
                }
                if (i == def.rotY)
                {
                    if (flipY) VfxMath.QuatAxis(0, 1, 0, Math.PI, _q);
                    else { _q[0] = 0; _q[1] = 0; _q[2] = 0; _q[3] = 1; }
                }
                if (i == 0 && def.rotate180Y) VfxMath.QuatMul(VfxMath.QuatAxis(0, 1, 0, Math.PI, _q2), _q, _q);
                if (i == 0 && mountRot != null) { _q[0] = mountRot[0]; _q[1] = mountRot[1]; _q[2] = mountRot[2]; _q[3] = mountRot[3]; }
                VfxMath.Mat4Trs(_p3, _q, _s3, _m);
                int p = def.parent[i];
                if (p < 0)
                {
                    _m[12] = (float)(_m[12] + anchor[0]);
                    _m[13] = (float)(_m[13] + anchor[1]);
                    _m[14] = (float)(_m[14] + anchor[2]);
                    Array.Copy(_m, world[i], 16);
                }
                else VfxMath.Mat4Mul(world[p], _m, world[i]);
            }
            if (mirror)
            {
                // 关于锚点反射 x：S = T(a) · diag(−1, 1, 1) · T(−a)
                Array.Clear(MIRROR, 0, 16);
                MIRROR[0] = -1; MIRROR[5] = 1; MIRROR[10] = 1; MIRROR[15] = 1;
                MIRROR[12] = (float)(2 * anchor[0]);
                for (int i = 0; i < n; i++) VfxMath.Mat4Mul(MIRROR, world[i], world[i]);
            }
        }

        float[] __frameM;
        double[] __frameScale, __basis;

        /// <summary>系统节点 i 的渲染帧：世界旋转 / 位置 + 缩放模式的缩放（矩阵按 Float32Array 写出）。</summary>
        PsFrame Frame(int i)
        {
            var s = sys[i];
            var w = world[i];
            if (__frameM == null) { __frameM = VfxMath.Mat4(); __frameScale = new[] { 1.0, 1, 1 }; }
            int mode = s.def.scalingMode;
            if (mode == 0)
            {
                Array.Copy(w, __frameM, 16);
                VfxMath.Mat4Scale(w, __frameScale);
                return new PsFrame { m = F32(__frameM), scale = __frameScale };
            }
            int o = i * 10;
            var L = loc;
            double sx = mode == 1 ? L[o + 7] : 1, sy = mode == 1 ? L[o + 8] : 1, sz = mode == 1 ? L[o + 9] : 1;
            if (__basis == null) __basis = new double[9];
            BasisOf(w, mirror ? -1 : 1, __basis);
            var m = __frameM;
            for (int r = 0; r < 3; r++)
            {
                m[r] = (float)(__basis[r] * sx);
                m[4 + r] = (float)(__basis[3 + r] * sy);
                m[8 + r] = (float)(__basis[6 + r] * sz);
            }
            m[3] = 0; m[7] = 0; m[11] = 0; m[12] = w[12]; m[13] = w[13]; m[14] = w[14]; m[15] = 1;
            if (mode == 1) { __frameScale[0] = sx; __frameScale[1] = sy; __frameScale[2] = sz; }
            else VfxMath.Mat4Scale(w, __frameScale);
            return new PsFrame { m = F32(m), scale = __frameScale };
        }

        /// <summary>Float32Array 的矩阵 → PsFrame 的 double 视图（值已是 float）。</summary>
        static double[] F32(float[] m)
        {
            var o = new double[16];
            for (int i = 0; i < 16; i++) o[i] = m[i];
            return o;
        }

        void Lifecycle(double dt)
        {
            var def = this.def;
            if (state == "stopping")
            {
                // 停下后 STOP_FADE 内淡出（长寿命一次性粒子不能活得比状态久）[ASSUMED]
                stopT += dt;
                double end = Math.Max(STOP_FADE, def.delayToFinish + 0.3);
                if (stopT >= end) { state = "done"; return; }
                fade = Math.Min(1, Math.Max(0, (end - stopT) / 0.3));
            }
            if (state == "linger")
            {
                linger -= dt;
                if (linger <= 0) state = "done";
                return;
            }
            double ct = Ctime;
            bool busy = false;
            for (int i = 0; i < def.n; i++)
            {
                var s = sys[i];
                if (s != null && (s.Alive || (s.isSub && s.count > 0))) { busy = true; break; }
            }
            if (!busy && state == "stopping") foreach (var t in trails.Values) if (t.n > 1) { busy = true; break; }
            if (!busy) foreach (var kv in def.fxDelay) if (forcedOff[kv.Key] == 0 && ct < kv.Value) { busy = true; break; }
            if (!busy && state == "play")
            {
                foreach (var a in def.animators)
                {
                    if (a.clip < 0 || a.clip >= def.clips.Count) continue;
                    var c = def.clips[a.clip];
                    if (c.loop) { busy = true; break; }
                    if (hier[a.node] != 0 && ct - Math.Max(0, actAt[a.node]) < c.length) { busy = true; break; }
                }
                // 静态特效（没有系统、没有剪辑）：用作者写的时长
                if (!busy && !AnySys() && def.animators.Count == 0 && trails.Count == 0)
                {
                    double dur = def.maxLifetime > 0 ? def.maxLifetime : (Num(Get(def.stats, "duration"), 0) is double sd && sd != 0 ? sd : 1);
                    if (ct < dur) busy = true;
                }
                if (!busy && def.isLoop && state == "play") busy = true;
            }
            if (def.maxLifetime > 0 && ct >= def.maxLifetime) busy = false;
            if (!busy) Finish();
        }

        bool AnySys()
        {
            foreach (var s in sys) if (s != null) return true;
            return false;
        }

        void Finish()
        {
            var def = this.def;
            foreach (var nd in def.inactiveOnFinish) { forcedOff[nd] = 1; act[nd] = 0; }
            foreach (var s in sys) if (s != null) s.StopEmitting();
            if (onFinish != null) { var f = onFinish; onFinish = null; try { f(this); } catch { /* 链式特效可省 */ } }
            if (def.delayToFinish > 0) { state = "linger"; linger = def.delayToFinish; }
            else state = "done";
        }

        /// <summary>本帧可见的渲染器作为绘制条目（还没有几何）；sink(entry)。</summary>
        public void Gather(CamBasis cam, Action<FxEntry> sink)
        {
            if (state == "done" || Ctime < 0 || hidden || pausedBy) return;
            var def = this.def;
            int n = def.n;
            var camPos = cam.pos;
            for (int i = 0; i < n; i++)
            {
                if (hier[i] == 0) continue;
                var w = world[i];
                double dx = w[12] - camPos[0], dy = w[13] - camPos[1], dz = w[14] - camPos[2];
                double dist = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                bool nearGround = Math.Abs(w[14] - groundZ) < 0.25;
                matOv.TryGetValue(i, out var ov);
                var r = def.psr[i];
                var s = sys[i];
                if (r != null && s != null && r.enabled && r.mode != "none")
                {
                    VfxCompiledMaterial m0 = r.mats != null && r.mats.Count > 0 && r.mats[0] != null ? def.BuildMaterial((int)Num(r.mats[0], 0), lite) : null;
                    if (m0 != null && s.count > 0)
                    {
                        var meshData = r.mode == "mesh" ? (r.mesh != null && lib != null ? lib(r.mesh) : null) : null;
                        if (r.mode != "mesh" || meshData != null)
                            sink(Entry("ps", i, 0, m0, ov, r.order, r.layer, dist + r.fudge,
                                BehindUnits(r.layer, r.order, def.back) || (IsFlatParticles(r, w, meshData) && nearGround),
                                r.mode == "mesh" ? r.mesh : null));
                    }
                    if (s.def.trail != null && r.mats != null && r.mats.Count > 1 && r.mats[1] != null && (s.count > 0 || s.orphans.Count > 0))
                    {
                        var m1 = def.BuildMaterial((int)Num(r.mats[1], 0), lite);
                        if (m1 != null) sink(Entry("trailmod", i, 0, m1, ov, r.order, r.layer, dist + r.fudge, BehindUnits(r.layer, r.order, def.back), null));
                    }
                }
                var mr = def.mesh[i];
                if (mr != null && mr.enabled && mr.mesh != null
                    && !(rendOv.TryGetValue(i, out var rov2) && rov2.TryGetValue("enabled", out var en) && en is bool enb && !enb))
                {
                    var md = lib != null ? lib(mr.mesh) : null;
                    if (md != null && md.submeshes != null)
                    {
                        bool flat = BehindUnits(mr.layer, mr.order, def.back) || (IsFlatMesh(md, w) && nearGround);
                        for (int k = 0; k < mr.mats.Count; k++)
                        {
                            if (mr.mats[k] == null || k >= md.submeshes.Count) continue;
                            var mat = def.BuildMaterial((int)Num(mr.mats[k], 0), lite);
                            if (mat != null) sink(Entry("mesh", i, k, mat, ov, mr.order, mr.layer, dist, flat, mr.mesh));
                        }
                    }
                }
                var sk = def.skinned[i];
                if (sk != null && sk.enabled && sk.mesh != null)
                {
                    var md = lib != null ? lib(sk.mesh) : null;
                    if (md != null && VfxGeom.SkinStride(md) != 0)
                    {
                        for (int k = 0; k < sk.mats.Count; k++)
                        {
                            if (sk.mats[k] == null || k >= (md.submeshes != null ? md.submeshes.Count : 0)) continue;
                            var mat = def.BuildMaterial((int)Num(sk.mats[k], 0), lite);
                            if (mat != null) sink(Entry("skinned", i, k, mat, ov, sk.order, sk.layer, dist, BehindUnits(sk.layer, sk.order, def.back), sk.mesh));
                        }
                    }
                }
                var tr = def.trail[i];
                if (tr != null && tr.enabled && tr.mats != null && tr.mats.Count > 0 && tr.mats[0] != null)
                {
                    trails.TryGetValue(i, out var st);
                    var mat = st != null && st.n > 0 ? def.BuildMaterial((int)Num(tr.mats[0], 0), lite) : null;
                    if (mat != null) sink(Entry("trail", i, 0, mat, ov, tr.order, tr.layer, dist, BehindUnits(tr.layer, tr.order, def.back), null));
                }
                var ln = def.line[i];
                // 世界空间线的作者点是编辑器占位符：等游戏设了端点（linkLines）才画
                if (ln != null && ln.enabled && ln.mats != null && ln.mats.Count > 0 && ln.mats[0] != null && (!ln.world || linePts.ContainsKey(i)))
                {
                    var pts = linePts.TryGetValue(i, out var lp) ? lp : ln.points;
                    var mat = pts.Count >= 2 ? def.BuildMaterial((int)Num(ln.mats[0], 0), lite) : null;
                    if (mat != null) sink(Entry("line", i, 0, mat, ov, ln.order, ln.layer, dist, BehindUnits(ln.layer, ln.order, def.back), null));
                }
            }
        }

        FxEntry Entry(string part, int node, int submesh, VfxCompiledMaterial mat, Dictionary<string, object> ov,
            double order, double layer, double dist, bool ground, string meshKey)
        {
            return new FxEntry
            {
                part = part, node = node, submesh = submesh, mat = mat, ov = ov, order = order, layer = layer,
                dist = dist, ground = ground, effect = this, meshKey = meshKey, seq = 0,
            };
        }

        /// <summary>把 gather 出来的条目写成几何：{ kind, first, count } 或 null。</summary>
        public GeomRange Build(FxEntry e, CamBasis cam, FrameData fd, int frameNo)
        {
            var def = this.def;
            int i = e.node;
            var w = world[i];
            var tint = Tint();
            switch (e.part)
            {
                case "ps":
                {
                    var r = def.psr[i];
                    var s = sys[i];
                    var info = new PsRenderer
                    {
                        mode = r.mode, align = r.align, enabled = r.enabled, sortMode = r.sortMode, fudge = r.fudge,
                        order = r.order, layer = r.layer, pivot = r.pivot, flip = r.flip, lengthScale = r.lengthScale,
                        velocityScale = r.velocityScale, cameraVelocityScale = r.cameraVelocityScale,
                        minSize = r.minSize, maxSize = r.maxSize, streams = r.streams, mesh = r.mesh, mats = r.mats,
                        tint = tint,
                        hasMeshData = e.meshKey != null && lib != null ? lib(e.meshKey) != null : false,
                    };
                    return VfxGeom.BuildParticles(s, info, cam, fd, frameNo);
                }
                case "trailmod":
                {
                    var res = VfxGeom.BuildParticleTrails(sys[i], cam, fd, tint);
                    return res == null ? null : new GeomRange { kind = "strip", first = res.first, count = res.count };
                }
                case "mesh":
                    return new GeomRange { kind = "mesh", first = VfxGeom.BuildMeshInstance(w, fd, tint), count = 1 };
                case "skinned":
                {
                    var sk = def.skinned[i];
                    var md = lib != null ? lib(sk.mesh) : null;
                    var bones = new List<float[]>();
                    foreach (var b in sk.bones) bones.Add(b >= 0 && b < def.n ? world[b] : null);
                    var res = VfxGeom.BuildSkinned(md, bones, e.submesh, fd, tint);
                    return res == null ? null : new GeomRange { kind = "strip", first = res.first, count = res.count };
                }
                case "trail":
                {
                    trails.TryGetValue(i, out var st);
                    var res = TrailStrip(i, def.trail[i], st, cam, fd);
                    return res == null ? null : new GeomRange { kind = "strip", first = res.first, count = res.count };
                }
                case "line":
                {
                    var ln = def.line[i];
                    var pts = linePts.TryGetValue(i, out var lp) ? lp : ln.points;
                    var buf = new float[(pts.Count + 1) * 3 + 12];
                    int cnt = VfxGeom.LinePoints(pts, linePts.ContainsKey(i) ? true : ln.world, w, ln.loop, buf);
                    var P = ln.p;
                    double wmv = rendOv.TryGetValue(i, out var rov) && rov.TryGetValue("width", out var wv) && wv is double wd ? wd : P.width;
                    var res = VfxGeom.BuildRibbon(buf, cnt,
                        (k, u) => VfxCurves.EvalCurve(P.widthCurve, u) * wmv / 2,
                        (k, u, outp) =>
                        {
                            P.color.At(u, outp);
                            if (tint != null) { outp[0] *= tint[0]; outp[1] *= tint[1]; outp[2] *= tint[2]; outp[3] *= tint[3]; }
                        }, fd, new RibbonOpts { texMode = P.textureMode, cam = cam, alignZ = P.alignment == 1 ? new double[] { w[8], w[9], w[10] } : null });
                    return res == null ? null : new GeomRange { kind = "strip", first = res.first, count = res.count };
                }
                default: return null;
            }
        }

        /// <summary>按节点顺序 gather + build（测试、单个特效）。</summary>
        public void Collect(CamBasis cam, FrameData fd, Action<FxEntry> sink, int frameNo = 0)
        {
            Gather(cam, e =>
            {
                var g = Build(e, cam, fd, frameNo);
                if (g != null) { e.kind = g.kind; e.first = g.first; e.count = g.count; sink(e); }
            });
        }

        /// <summary>本帧的颜色倍数：ColorModifier × 停止淡出。</summary>
        public double[] Tint()
        {
            double f = fade ?? 1;
            if (f >= 1) return tint;
            var t = new double[4];
            var b = tint ?? new double[] { 1, 1, 1, 1 };
            t[0] = b[0]; t[1] = b[1]; t[2] = b[2]; t[3] = b[3] * f;
            return t;
        }

        /// <summary>TrailRenderer 的 ribbon：节点现在（头）与它的点从新到旧。</summary>
        GeomRange TrailStrip(int i, FxTrailR tr, FxTrailState st, CamBasis cam, FrameData fd)
        {
            var w = world[i];
            int cnt = st.n + 1;
            var buf = new float[Math.Max(cnt, 64) * 3];
            int k = 0;
            if (hier[i] != 0 && st.emitting && state == "play") { buf[0] = w[12]; buf[1] = w[13]; buf[2] = w[14]; k = 1; }
            for (int j = 0; j < st.n; j++)
            {
                int o = ((st.head - 1 - j + 512) % 256) * 4;
                buf[k * 3] = st.pts[o]; buf[k * 3 + 1] = st.pts[o + 1]; buf[k * 3 + 2] = st.pts[o + 2];
                k++;
            }
            if (k < 2) return null;
            var P = tr.p;
            double wm = rendOv.TryGetValue(i, out var rov) && rov.TryGetValue("width", out var wv) && wv is double wd ? wd : P.width;
            var tint = Tint();
            var res = VfxGeom.BuildRibbon(buf, k,
                (j, u) => VfxCurves.EvalCurve(P.widthCurve, u) * wm / 2,
                (j, u, outp) =>
                {
                    P.color.At(u, outp);
                    if (tint != null) { outp[0] *= tint[0]; outp[1] *= tint[1]; outp[2] *= tint[2]; outp[3] *= tint[3]; }
                }, fd, new RibbonOpts { texMode = P.textureMode, cam = cam, alignZ = P.alignment == 1 ? new double[] { w[8], w[9], w[10] } : null });
            return res;
        }

        // ---- 方向 / 基 ------------------------------------------------------------------------------------

        /// <summary>朝向的旋转：yaw 绕 Z，然后 pitch 绕转过的 Y，再 roll 绕转过的 X。</summary>
        static double[] DirQuat(double yaw, double pitch, double roll, double[] outp)
        {
            VfxMath.QuatAxis(0, 0, 1, yaw, outp);
            if (pitch != 0) VfxMath.QuatMul(outp, VfxMath.QuatAxis(0, 1, 0, pitch, _qa), outp);
            if (roll != 0) VfxMath.QuatMul(outp, VfxMath.QuatAxis(1, 0, 0, roll, _qa), outp);
            return VfxMath.QuatNormalize(outp);
        }

        /// <summary>
        /// 世界矩阵列的正交基（x / y / z 轴，9 个数）：每列归一化；空的（零缩放，短于最长列的 1e-5）用另两列的叉乘
        /// 重建（× 手性：镜像世界为 −1），两列都空则用世界轴。
        /// </summary>
        public static double[] BasisOf(float[] w, int hand, double[] outp)
        {
            var k = new[] { FxMath.Hypot(w[0], w[1], w[2]), FxMath.Hypot(w[4], w[5], w[6]), FxMath.Hypot(w[8], w[9], w[10]) };
            double eps = 1e-5 * Math.Max(1e-6, Math.Max(k[0], Math.Max(k[1], k[2])));
            for (int c = 0; c < 3; c++) for (int r = 0; r < 3; r++) outp[c * 3 + r] = k[c] > eps ? w[c * 4 + r] / k[c] : 0;
            var empty = new[] { !(k[0] > eps), !(k[1] > eps), !(k[2] > eps) };
            int nEmpty = (empty[0] ? 1 : 0) + (empty[1] ? 1 : 0) + (empty[2] ? 1 : 0);
            if (nEmpty >= 2)
            {
                for (int c = 0; c < 3; c++)
                    if (empty[c])
                    {
                        outp[c * 3] = c == 0 ? 1 : 0; outp[c * 3 + 1] = c == 1 ? 1 : 0; outp[c * 3 + 2] = c == 2 ? 1 : 0;
                    }
                return outp;
            }
            if (nEmpty == 1)
            {
                int c = empty[0] ? 0 : empty[1] ? 1 : 2, a = (c + 1) % 3, b = (c + 2) % 3;
                double ax = outp[a * 3], ay = outp[a * 3 + 1], az = outp[a * 3 + 2];
                double bx = outp[b * 3], by = outp[b * 3 + 1], bz = outp[b * 3 + 2];
                double x = ay * bz - az * by, y = az * bx - ax * bz, z = ax * by - ay * bx;
                double l = FxMath.Hypot(x, y, z);
                if (l == 0) l = 1;
                outp[c * 3] = x * hand / l; outp[c * 3 + 1] = y * hand / l; outp[c * 3 + 2] = z * hand / l;
            }
            return outp;
        }

        /// <summary>渲染器排在单位之前（画在地面那一趟、单位下面）。</summary>
        public static bool BehindUnits(double layer, double order, bool back = false)
            => layer < 0 || (layer == 0 && (order < 0 || (back && order == 0)));

        /// <summary>平铺在棋盘上的粒子：world / vertical billboard、躺在 XY 里的 local 四边形（或平网格）。</summary>
        static bool IsFlatParticles(PsRenderer r, float[] w, PsMeshData meshData)
        {
            if (r.mode == "vertical") return true;
            if (r.mode == "stretch" || r.mode == "horizontal") return false;
            if (r.align == "world") return r.mode != "mesh" || FlatZ(meshData);
            if (r.align != "local") return false;
            if (r.mode == "mesh" && !FlatZ(meshData)) return false;
            double l = FxMath.Hypot(w[8], w[9], w[10]);
            if (l == 0) l = 1;
            return Math.Abs(w[10] / l) > 0.82;
        }

        /// <summary>平面网格：躺在自己的 XY 平面里。</summary>
        static bool FlatZ(PsMeshData md)
        {
            if (md == null) return false;
            if (md.flat.HasValue) return md.flat.Value;
            var P = md.positions ?? new double[0];
            double zmin = double.PositiveInfinity, zmax = double.NegativeInfinity, ext = 0;
            for (int k = 0; k < P.Length; k += 3)
            {
                zmin = Math.Min(zmin, P[k + 2]); zmax = Math.Max(zmax, P[k + 2]);
                ext = Math.Max(ext, Math.Max(Math.Abs(P[k]), Math.Abs(P[k + 1])));
            }
            md.flat = P.Length > 0 && zmax - zmin <= Math.Max(1e-4, ext * 0.05);
            return md.flat.Value;
        }

        static bool IsFlatMesh(PsMeshData md, float[] w)
        {
            if (!FlatZ(md)) return false;
            double l = FxMath.Hypot(w[8], w[9], w[10]);
            if (l == 0) l = 1;
            return Math.Abs(w[10] / l) > 0.82;
        }
    }
}
