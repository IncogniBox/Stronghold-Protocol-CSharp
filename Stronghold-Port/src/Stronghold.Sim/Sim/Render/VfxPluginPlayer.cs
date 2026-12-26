// Stronghold.Sim / Sim/Render/VfxPluginPlayer.cs
//
// public/js/render/vfx/pluginPlayer.js：作者插件特效的播放器（翻页动画 + 官方 prefab），
// 与官方特效同一战斗时钟。Pixi 的贴图/精灵/相机由 IPluginBoard / 相机回调注入；逐帧逻辑与 JS 一致。
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using static Stronghold.Sim.VfxSkills;

namespace Stronghold.Sim
{
    /// <summary>Pixi 精灵（渲染层实现；播放器只持有句柄）。</summary>
    public interface IPluginSprite { }

    /// <summary>插件翻页动画的绘制面（Pixi 的 P / layer 的可测替身）。</summary>
    public interface IPluginBoard
    {
        object BaseTexture(string url);
        object Texture(object baseTex);
        IPluginSprite Sprite(object texture, double[] anchor, bool additive);
        void AddChild(IPluginSprite sprite);
        bool BaseValid(IPluginSprite sprite);
        void SetFrame(IPluginSprite sprite, double x, double y, double w, double h);
        void SetVisible(IPluginSprite sprite, bool visible);
        void SetPosition(IPluginSprite sprite, double x, double y);
        void SetSize(IPluginSprite sprite, double w, double h);
        void DestroySprite(IPluginSprite sprite);
        void DestroyTexture(IPluginSprite sprite, bool destroyBase);
        void DestroyBase(object baseTex);
    }

    /// <summary>插件资源的 manifest（assets.manifest.fx）。</summary>
    public interface IPluginAssets
    {
        Dictionary<string, object> ManifestFx { get; }
    }

    /// <summary>官方特效系统的 spawn 面（prefab 类插件特效）。</summary>
    public interface IPluginOfx
    {
        bool Active { get; }
        void NotePluginUnit(string unit);
        IPluginHandle Spawn(string key, double[] pos, Dictionary<string, object> owner, bool loop);
    }

    public interface IPluginHandle
    {
        void Kill();
        void Place(double[] pos);
    }

    public struct PluginProjection
    {
        public double x, y, s;
    }

    public sealed class PluginPlayerOpts
    {
        public IPluginBoard Board;
        public IPluginAssets Assets;
        public Func<double, double, double, PluginProjection> Cam;
        public Func<bool> Enabled;
        public Func<Dictionary<string, object>, Dictionary<string, object>> Record;
        public Func<string, double> Speed;
        public IPluginOfx Ofx;
    }

    /// <summary>一次 play 的选项。</summary>
    public sealed class PluginPlayOpts
    {
        public Dictionary<string, object> owner, target;
        public double? duration, flight;
        public bool loop;
        public Action done;
    }

    public sealed class PluginEntry
    {
        public string key;
        public Dictionary<string, object> b;
        public Dictionary<string, object> owner, target;
        public double? flight;
        public bool loop;
        public Action done;
        public double X, Y, Z;
        public double start, end;
        public bool dead;
        public IPluginSprite sprite;
        public object texture, baseTexture;
        public IPluginHandle handle;
        public Action stop;

        public void Stop() => stop?.Invoke();
    }

    public sealed class VfxPluginPlayer
    {
        sealed class ShotClaim
        {
            public Dictionary<string, object> src, tgt;
            public double at;
        }

        static readonly object NoSource = new object();

        readonly PluginPlayerOpts _o;
        readonly List<PluginEntry> _live = new List<PluginEntry>();
        readonly Dictionary<object, PluginEntry> _loops = new Dictionary<object, PluginEntry>();
        readonly Dictionary<string, object> _textures = new Dictionary<string, object>(StringComparer.Ordinal);
        readonly List<ShotClaim> _hitClaims = new List<ShotClaim>();
        object _source = NoSource;
        Dictionary<string, object> _catalog;
        double _time;

        static readonly object NullId = new object();
        static object K(object id) => id ?? NullId;

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static List<object> Arr(object v) => v as List<object> ?? new List<object>();

        static Dictionary<string, object> Obj(object v) => v as Dictionary<string, object>;

        static string JsStr(object v) => StrKey(v);

        static double JsNum(object v)
        {
            if (v == null) return 0;
            if (v is double d) return d;
            if (v is bool b) return b ? 1 : 0;
            if (v is string s)
            {
                var t = s.Trim();
                if (t.Length == 0) return 0;
                return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ? x : double.NaN;
            }
            return double.NaN;
        }

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        public VfxPluginPlayer(PluginPlayerOpts opts)
        {
            _o = opts ?? new PluginPlayerOpts();
            _catalog = VfxPluginLibrary.MergePluginFx(null, new Dictionary<string, object>(StringComparer.Ordinal));
        }

        public double Time => _time;
        public int LiveCount => _live.Count;
        public int ClaimCount => _hitClaims.Count;
        public int LoopCount => _loops.Count;
        public int TextureCount => _textures.Count;
        public IEnumerable<PluginEntry> LiveEntries => _live;

        public void Refresh()
        {
            var source = _o.Assets != null ? _o.Assets.ManifestFx : null;
            if (!ReferenceEquals(source, _source))
            {
                Clear();
                ClearTextures();
                _source = source;
                _catalog = VfxPluginLibrary.MergePluginFx(null, source);
            }
        }

        public Dictionary<string, object> Binding(Dictionary<string, object> v)
        {
            var info = Get(v, "info") as Dictionary<string, object>;
            var rec = _o.Record != null ? _o.Record(info) : null;
            var diy = Get(info, "diy") as Dictionary<string, object>;
            object idx = Get(diy, "skillIndex") ?? Get(info, "skillIndex") ?? Get(Get(rec, "skill") as Dictionary<string, object>, "index");
            _o.Ofx?.NotePluginUnit(Get(Get(rec, "fx") as Dictionary<string, object>, "unit") as string);
            var sk = VfxSkills.SkillRecordOf(rec, idx != null ? (double?)JsNum(idx) : null);
            object charId = Get(rec, "charId");
            if (!Truthy(charId)) charId = Get(diy, "charId");
            var bindings = Get(_catalog, "bindings") as Dictionary<string, object>;
            var all = Truthy(charId) ? Get(bindings, JsStr(charId)) as Dictionary<string, object> : null;
            if (all == null) return new Dictionary<string, object>(StringComparer.Ordinal);
            var byIdx = Get(all, JsStr(idx));
            if (byIdx != null) return byIdx as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            var bySk = sk != null ? Get(all, JsStr(Get(sk, "skillId"))) : null;
            return bySk as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        public PluginEntry Play(string key, Dictionary<string, object> at, PluginPlayOpts o = null)
        {
            o = o ?? new PluginPlayOpts();
            Refresh();
            if (_o.Enabled == null || !_o.Enabled() || at == null || Truthy(Get(o.owner, "destroyed"))
                || Equals(Get(o.owner, "alive"), false) || _live.Count >= 128) return null;
            var books = Get(_catalog, "books") as Dictionary<string, object>;
            var descriptors = Get(_catalog, "descriptors") as Dictionary<string, object>;
            var b = books != null && books.TryGetValue(key ?? "", out var bv) ? bv as Dictionary<string, object> : null;
            bool prefab = descriptors != null && key != null && descriptors.ContainsKey(key);
            if (b == null && !prefab) return null;
            if (prefab && (_o.Ofx == null || !_o.Ofx.Active)) return null;
            double px = JsNum(Get(at, "x")), py = JsNum(Get(at, "y")), pz = JsNum(Get(at, "z"));
            double duration = o.duration ?? (o.loop ? 600 : b != null ? JsNum(Get(b, "frames")) / JsNum(Get(b, "fps")) : 4);
            var e = new PluginEntry
            {
                key = key, b = b, owner = o.owner, target = o.target, flight = o.flight, loop = o.loop,
                done = o.done, X = px, Y = py, Z = pz,
                start = _time, end = _time + duration, dead = false,
            };
            if (b != null)
            {
                var url = JsStr(Get(b, "url"));
                if (!_textures.TryGetValue(url, out var baseTex))
                {
                    baseTex = _o.Board.BaseTexture(url);
                    _textures[url] = baseTex;
                }
                e.baseTexture = baseTex;
                e.texture = _o.Board.Texture(baseTex);
                var anchorRaw = Get(b, "anchor") as List<object>;
                var anchor = anchorRaw != null && anchorRaw.Count >= 2
                    ? new[] { JsNum(anchorRaw[0]), JsNum(anchorRaw[1]) }
                    : new[] { 0.5, 0.5 };
                e.sprite = _o.Board.Sprite(e.texture, anchor, JsStr(Get(b, "blend")) == "add");
                _o.Board.AddChild(e.sprite);
            }
            else
            {
                e.handle = _o.Ofx.Spawn(key, new[] { px - 10, py - 9, -pz }, o.owner, o.loop);
                if (e.handle == null) return null;
            }
            e.stop = () =>
            {
                if (e.dead) return;
                e.dead = true;
                e.handle?.Kill();
                if (e.sprite != null) _o.Board.DestroySprite(e.sprite);
                if (e.texture != null) _o.Board.DestroyTexture(e.sprite, false);
                _live.Remove(e);
            };
            _live.Add(e);
            return e;
        }

        public PluginEntry Phase(Dictionary<string, object> v, string phase, Dictionary<string, object> at = null,
            PluginPlayOpts options = null)
        {
            Refresh();
            var binding = Binding(v);
            var key = Get(binding, phase) as string;
            var o = new PluginPlayOpts();
            if (options != null)
            {
                o.owner = options.owner; o.target = options.target; o.duration = options.duration;
                o.flight = options.flight; o.loop = options.loop; o.done = options.done;
            }
            if (o.owner == null) o.owner = v;
            return Play(key, at ?? v, o);
        }

        public bool Skill(Dictionary<string, object> v, bool on)
        {
            var id = Get(Get(v, "info") as Dictionary<string, object>, "id") ?? Get(v, "id");
            if (_loops.TryGetValue(K(id), out var held)) { held.Stop(); _loops.Remove(K(id)); }
            if (!on) return Phase(v, "skillEnd") != null;
            var start = Phase(v, "skillStart");
            var e = Phase(v, "skillLoop", v, new PluginPlayOpts { loop = true });
            if (e != null) _loops[K(id)] = e;
            return start != null || e != null;
        }

        public void Sync(List<Dictionary<string, object>> views)
        {
            if (_o.Enabled == null || !_o.Enabled()) return;
            foreach (var v in views ?? new List<Dictionary<string, object>>())
            {
                var id = Get(Get(v, "info") as Dictionary<string, object>, "id") ?? Get(v, "id");
                bool on = !Equals(Get(v, "alive"), false) && (ToInt32(Get(v, "flags")) & 16) != 0;
                _loops.TryGetValue(K(id), out var held);
                if (!on && held != null) { held.Stop(); _loops.Remove(K(id)); }
                if (on && (held == null || held.dead))
                {
                    var e = Phase(v, "skillLoop", v, new PluginPlayOpts { loop = true });
                    if (e != null) _loops[K(id)] = e;
                }
            }
        }

        static int ToInt32(object v)
        {
            var d = JsNum(v);
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            d = Math.Truncate(d) % 4294967296.0;
            if (d < 0) d += 4294967296.0;
            return (int)(d >= 2147483648.0 ? d - 4294967296.0 : d);
        }

        public bool Attack(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind)
        {
            if (src == null || tgt == null) return false;
            var cast = Phase(src, "attack");
            if (string.IsNullOrEmpty(kind) || kind == "none") return cast != null;
            double speed = _o.Speed != null ? _o.Speed(kind) : 12;
            double flight = Math.Max(0.05, Math.Min(3,
                FxMath.Hypot(JsNum(Get(tgt, "x")) - JsNum(Get(src, "x")), JsNum(Get(tgt, "y")) - JsNum(Get(src, "y")))
                / Math.Max(1, speed)));
            var projectile = Phase(src, "projectile", src, new PluginPlayOpts { target = tgt, flight = flight, duration = flight });
            if (_o.Enabled != null && _o.Enabled() && !Equals(Get(src, "alive"), false) && !Truthy(Get(src, "destroyed"))
                && Truthy(Get(Binding(src), "hit")) && _hitClaims.Count < 128)
                _hitClaims.Add(new ShotClaim { src = src, tgt = tgt, at = _time + flight });
            return projectile != null;
        }

        public bool Hit(Dictionary<string, object> src, Dictionary<string, object> target)
            => src != null && Phase(src, "hit", target) != null;

        public bool SimFx(string kind, double x, double y, Dictionary<string, object> extra)
        {
            Refresh();
            var silent = Arr(Get(_catalog, "silent"));
            if (kind == "phase" && silent.Any(s => Equals(s, Get(extra, "kind")))) return true;
            if (kind != "plugin") return false;
            var skill = Get(extra, "skill");
            if (skill is string skillKey)
            {
                double? dur = extra != null && extra.TryGetValue("dur", out var dv) && dv is double dd
                    && !double.IsNaN(dd) && !double.IsInfinity(dd) ? Math.Max(0, Math.Min(30, dd)) : (double?)null;
                Play(skillKey, new Dictionary<string, object>(StringComparer.Ordinal) { ["x"] = x, ["y"] = y },
                    new PluginPlayOpts { duration = dur });
            }
            return true;
        }

        public void Update(double dt)
        {
            Refresh();
            if (_o.Enabled == null || !_o.Enabled()) { Clear(); return; }
            _time += Math.Max(0, dt);
            foreach (var claim in _hitClaims.ToList())
            {
                if (Truthy(Get(claim.src, "destroyed")) || Equals(Get(claim.src, "alive"), false)
                    || Truthy(Get(claim.tgt, "destroyed")) || Equals(Get(claim.tgt, "alive"), false))
                {
                    _hitClaims.Remove(claim);
                }
                else if (claim.at <= _time)
                {
                    _hitClaims.Remove(claim);
                    Phase(claim.src, "hit", claim.tgt);
                }
            }
            foreach (var e in _live.ToList())
            {
                if (e.owner != null && (Truthy(Get(e.owner, "destroyed")) || Equals(Get(e.owner, "alive"), false)))
                {
                    e.Stop();
                    continue;
                }
                if (_time >= e.end) { e.Stop(); e.done?.Invoke(); continue; }
                double age = _time - e.start;
                double px = e.X, py = e.Y, pz = e.Z;
                if (e.loop && e.owner != null)
                {
                    px = JsNum(Get(e.owner, "x")); py = JsNum(Get(e.owner, "y")); pz = JsNum(Get(e.owner, "z"));
                }
                if (e.flight.HasValue && e.target != null)
                {
                    double f = Math.Min(1, age / e.flight.Value);
                    px = e.X + (JsNum(Get(e.target, "x")) - e.X) * f;
                    py = e.Y + (JsNum(Get(e.target, "y")) - e.Y) * f;
                    pz = e.Z + 0.4;
                }
                e.handle?.Place(new[] { px - 10, py - 9, -(pz) });
                if (e.b == null) continue;
                var b = new Dictionary<string, object>(e.b, StringComparer.Ordinal)
                {
                    ["loop"] = e.loop || (e.flight.HasValue && e.flight.Value != 0) || Truthy(Get(e.b, "loop")),
                };
                var frame = VfxPluginFormat.FlipbookFrame(b, age);
                if (frame == null) { e.Stop(); continue; }
                if (_o.Board != null && e.sprite != null && !_o.Board.BaseValid(e.sprite)) { _o.Board.SetVisible(e.sprite, false); continue; }
                double w = JsNum(Get(e.b, "w")) / JsNum(Get(e.b, "cols"));
                double h = JsNum(Get(e.b, "h")) / JsNum(Get(frame, "rows"));
                _o.Board.SetFrame(e.sprite, JsNum(Get(frame, "col")) * w, JsNum(Get(frame, "row")) * h, w, h);
                var p = _o.Cam(px, py, pz + 0.4);
                _o.Board.SetVisible(e.sprite, true);
                _o.Board.SetPosition(e.sprite, p.x, p.y);
                double width = p.s * (e.b.TryGetValue("scale", out var scaleRaw) && scaleRaw != null ? JsNum(scaleRaw) : 1);
                _o.Board.SetSize(e.sprite, width, width * h / w);
            }
        }

        public void Clear()
        {
            foreach (var e in _live.ToList()) e.Stop();
            _loops.Clear();
            _hitClaims.Clear();
        }

        public void ClearTextures()
        {
            foreach (var baseTex in _textures.Values.ToList()) _o.Board.DestroyBase(baseTex);
            _textures.Clear();
        }

        public void Destroy()
        {
            Clear();
            ClearTextures();
        }
    }
}
