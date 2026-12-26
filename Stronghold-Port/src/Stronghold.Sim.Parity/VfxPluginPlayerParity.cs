// Stronghold.Sim.Parity / VfxPluginPlayerParity.cs
//
// public/js/render/vfx/pluginPlayer.js 的 PluginFxPlayer：假 Pixi 绘制面 / 官方 spawn / 资源 + ops trace 对拍。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class PluginFakeBase
    {
        public string id, url;
        public bool valid = true;
    }

    sealed class PluginFakeTexture
    {
        public string id;
        public PluginFakeBase baseTex;
    }

    sealed class PluginFakeSprite : IPluginSprite
    {
        public string id, tex;
        public PluginFakeBase baseTex;
        public double[] anchor;
        public bool additive, visible = true;
        public double width, height;
        public object frame;
    }

    sealed class PluginFakeBoard : IPluginBoard
    {
        public readonly List<object> calls = new List<object>();
        int bi, si, ti;

        static Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        public object BaseTexture(string url) => new PluginFakeBase { id = "base" + (++bi), url = url };

        public object Texture(object baseTex) => new PluginFakeTexture { id = "tex" + (++ti), baseTex = baseTex as PluginFakeBase };

        public IPluginSprite Sprite(object texture, double[] anchor, bool additive)
        {
            var t = texture as PluginFakeTexture;
            var s = new PluginFakeSprite
            {
                id = "spr" + (++si), tex = t != null ? t.id : null, baseTex = t != null ? t.baseTex : null,
                anchor = anchor, additive = additive,
            };
            calls.Add(D("op", "anchor", "sprite", s.id, "x", anchor[0], "y", anchor[1]));
            return s;
        }

        public void AddChild(IPluginSprite sprite)
        {
            var s = (PluginFakeSprite)sprite;
            calls.Add(D("op", "add", "sprite", s.id, "tex", s.tex, "base", s.baseTex != null ? s.baseTex.id : null,
                "blend", s.additive ? 2.0 : 0.0,
                "anchor", s.anchor == null ? null : new List<object> { s.anchor[0], s.anchor[1] }));
        }

        public bool BaseValid(IPluginSprite sprite) => ((PluginFakeSprite)sprite).baseTex?.valid ?? true;

        public void SetFrame(IPluginSprite sprite, double x, double y, double w, double h)
        {
            var s = (PluginFakeSprite)sprite;
            s.frame = D("x", x, "y", y, "w", w, "h", h);
            calls.Add(D("op", "frame", "tex", s.tex, "x", x, "y", y, "w", w, "h", h));
        }

        public void SetVisible(IPluginSprite sprite, bool visible)
        {
            var s = (PluginFakeSprite)sprite;
            s.visible = visible;
            calls.Add(D("op", "visible", "sprite", s.id, "value", visible));
        }

        public void SetPosition(IPluginSprite sprite, double x, double y)
            => calls.Add(D("op", "pos", "sprite", ((PluginFakeSprite)sprite).id, "x", x, "y", y));

        public void SetSize(IPluginSprite sprite, double w, double h)
        {
            var s = (PluginFakeSprite)sprite;
            s.width = w; s.height = h;
            calls.Add(D("op", "size", "sprite", s.id, "width", w, "height", h));
        }

        public void DestroySprite(IPluginSprite sprite)
            => calls.Add(D("op", "destroySprite", "sprite", ((PluginFakeSprite)sprite).id));

        public void DestroyTexture(IPluginSprite sprite, bool destroyBase)
            => calls.Add(D("op", "destroyTexture", "tex", ((PluginFakeSprite)sprite).tex));

        public void DestroyBase(object baseTex)
        {
            var b = baseTex as PluginFakeBase;
            if (b != null) b.valid = false;
            calls.Add(D("op", "destroyBase", "base", b != null ? b.id : null, "url", b != null ? b.url : null));
        }
    }

    sealed class PluginFakeHandle : IPluginHandle
    {
        public string id, key;
        public double[] pos;
        public string owner;
        public bool loop;
        public int killed;
        public readonly List<object> places = new List<object>();
        public void Kill() => killed++;
        public void Place(double[] p) => places.Add(new List<object> { p[0], p[1], p[2] });
    }

    sealed class PluginFakeOfx : IPluginOfx
    {
        public readonly List<object> notes = new List<object>();
        public readonly List<PluginFakeHandle> spawns = new List<PluginFakeHandle>();
        int hi;
        public bool Active => true;
        public void NotePluginUnit(string unit) => notes.Add(unit);
        public IPluginHandle Spawn(string key, double[] pos, Dictionary<string, object> owner, bool loop)
        {
            var h = new PluginFakeHandle
            {
                id = "h" + (++hi), key = key, pos = (double[])pos.Clone(),
                owner = owner != null ? JStrStatic(GetStatic(GetStatic(owner, "info"), "id") ?? GetStatic(owner, "id")) : null,
                loop = loop,
            };
            spawns.Add(h);
            return h;
        }
    }

    sealed class PluginFakeAssets : IPluginAssets
    {
        public Dictionary<string, object> fx;
        public Dictionary<string, object> ManifestFx => fx;
    }

    static int CompareVfxPluginPlayer(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var recs = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("recs", out var recEl))
                foreach (var p in recEl.EnumerateObject()) recs[p.Name] = FromJson(p.Value);
            var views = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("views", out var viewsEl))
                foreach (var p in viewsEl.EnumerateObject()) views[p.Name] = FromJson(p.Value);
            var speeds = new Dictionary<string, object>(StringComparer.Ordinal);
            if (spec.TryGetProperty("speeds", out var spEl))
                foreach (var p in spEl.EnumerateObject()) speeds[p.Name] = FromJson(p.Value);

            var board = new PluginFakeBoard();
            var ofx = new PluginFakeOfx();
            var assets = new PluginFakeAssets { fx = FromJson(spec.GetProperty("fx")) as Dictionary<string, object> };
            bool enabled = spec.TryGetProperty("enabled", out var enEl) && enEl.ValueKind == JsonValueKind.True;

            var player = new VfxPluginPlayer(new PluginPlayerOpts
            {
                Board = board,
                Assets = assets,
                Cam = (x, y, z) => new PluginProjection { x = x * 2 + 1, y = y * 2 + 2, s = 300 },
                Enabled = () => enabled,
                Record = info => info != null && recs.TryGetValue(JStrStatic(GetStatic(info, "recKey")) ?? "", out var r)
                    ? r as Dictionary<string, object> : null,
                Speed = kind => kind != null && speeds.TryGetValue(kind, out var s) && s is double d ? d : 1,
                Ofx = ofx,
            });

            var trace = new List<object>();
            int cc = 0, sc = 0, nc = 0;

            Dictionary<string, object> V(string id)
                => id == null ? null : views.TryGetValue(id, out var v) ? v as Dictionary<string, object> : null;

            static Dictionary<string, object> D(params object[] kv)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
                return d;
            }

            object EntrySum(PluginEntry e)
            {
                if (e == null) return null;
                var ownerInfo = GetStatic(e.owner, "info");
                return D(
                    "key", e.key, "start", e.start, "end", e.end, "loop", e.loop, "dead", e.dead,
                    "sprite", e.sprite is PluginFakeSprite sp ? sp.id : null,
                    "handle", e.handle is PluginFakeHandle h ? h.id : null,
                    "owner", e.owner != null ? JStrStatic(GetStatic(ownerInfo, "id") ?? GetStatic(e.owner, "id")) : null,
                    "flight", e.flight.HasValue ? (object)e.flight.Value : null);
            }

            object SpawnSum(PluginFakeHandle h) => D(
                "id", h.id, "key", h.key, "pos", new List<object> { h.pos[0], h.pos[1], h.pos[2] },
                "owner", h.owner, "loop", h.loop, "killed", (double)h.killed, "places", h.places);

            foreach (var opEl in spec.GetProperty("ops").EnumerateArray())
            {
                var op = FromJson(opEl) as Dictionary<string, object>;
                string kind = JStrStatic(GetStatic(op, "op"));
                object ret = null;
                switch (kind)
                {
                    case "refresh": player.Refresh(); break;
                    case "binding": ret = player.Binding(V(JStrStatic(GetStatic(op, "v")))); break;
                    case "play":
                    {
                        var at = GetStatic(op, "at") as Dictionary<string, object>;
                        ret = EntrySum(player.Play(JStrStatic(GetStatic(op, "key")), at,
                            new PluginPlayOpts { loop = GetStatic(op, "loop") is bool lb && lb }));
                        break;
                    }
                    case "phase":
                    {
                        var atId = JStrStatic(GetStatic(op, "at"));
                        ret = EntrySum(player.Phase(V(JStrStatic(GetStatic(op, "v"))), JStrStatic(GetStatic(op, "phase")),
                            atId != null ? V(atId) : null, null));
                        break;
                    }
                    case "skill":
                        ret = player.Skill(V(JStrStatic(GetStatic(op, "v"))), GetStatic(op, "on") is bool sb && sb);
                        break;
                    case "sync":
                    {
                        var list = new List<Dictionary<string, object>>();
                        foreach (var idEl in GetStatic(op, "views") as List<object> ?? new List<object>())
                        {
                            var v = V(JStrStatic(idEl));
                            if (v != null) list.Add(v);
                        }
                        player.Sync(list);
                        break;
                    }
                    case "attack":
                        ret = player.Attack(V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))),
                            JStrStatic(GetStatic(op, "kind")));
                        break;
                    case "hit":
                        ret = player.Hit(V(JStrStatic(GetStatic(op, "src"))), V(JStrStatic(GetStatic(op, "tgt"))));
                        break;
                    case "simFx":
                        ret = player.SimFx(JStrStatic(GetStatic(op, "kind")),
                            GetStatic(op, "x") is double ox ? ox : 0, GetStatic(op, "y") is double oy ? oy : 0,
                            GetStatic(op, "extra") as Dictionary<string, object>);
                        break;
                    case "update":
                        player.Update(GetStatic(op, "dt") is double dt ? dt : 0);
                        break;
                    case "setEnabled": enabled = GetStatic(op, "value") is bool ev && ev; break;
                    case "clear": player.Clear(); break;
                    case "clearTextures": player.ClearTextures(); break;
                    case "destroy": player.Destroy(); break;
                    default: Fail("vxpp: 未知 op " + kind); break;
                }
                var frames = new List<object>();
                foreach (var e in player.LiveEntries)
                {
                    if (e.b == null || !(e.sprite is PluginFakeSprite s)) continue;
                    frames.Add(D("sprite", s.id, "visible", s.visible, "width", s.width, "height", s.height, "frame", s.frame));
                }
                trace.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["op"] = kind, ["ret"] = ret,
                    ["calls"] = board.calls.Skip(cc).Select(x => (object)x).ToList(),
                    ["spawns"] = ofx.spawns.Skip(sc).Select(x => (object)SpawnSum(x)).ToList(),
                    ["notes"] = ofx.notes.Skip(nc).ToList(),
                    ["live"] = (double)player.LiveCount, ["loops"] = (double)player.LoopCount,
                    ["claims"] = (double)player.ClaimCount, ["time"] = player.Time,
                    ["bases"] = (double)player.TextureCount, ["frames"] = frames,
                });
                cc = board.calls.Count; sc = ofx.spawns.Count; nc = ofx.notes.Count;
            }
            CheckStr("vxpp trace", Canon(trace), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx plugin player: " + n + " 项");
        return n;
    }
}
