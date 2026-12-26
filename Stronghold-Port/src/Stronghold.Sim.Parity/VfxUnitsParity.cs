// Stronghold.Sim.Parity / VfxUnitsParity.cs
//
// public/js/render/units.js 的纯逻辑切片对拍（常量 / FORMS / 朝向 / 缩放 / 死亡剪辑 / 头顶高度 /
// playedClips / impostorBox / placeOnGround / groundZ / unitDepthKey）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    sealed class UnitsFakeLayer
    {
        public string id;
    }

    sealed class UnitsFakeObj : VfxUnits.IGroundLayerObj
    {
        public object Parent { get; set; }
        public string parentId = "fallback";
        public void AddTo(object layer)
        {
            Parent = layer;
            parentId = ((UnitsFakeLayer)layer).id;
        }
    }

    static int CompareVfxUnits(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var outs = new Dictionary<string, object>(StringComparer.Ordinal);

            Dictionary<string, object> OD(Dictionary<string, double> src)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in src) d[kv.Key] = kv.Value;
                return d;
            }
            Dictionary<string, object> OS(Dictionary<string, string> src)
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var kv in src) d[kv.Key] = kv.Value;
                return d;
            }

            var dirStep = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in VfxUnits.DIR_STEP)
                dirStep[kv.Key] = new List<object> { kv.Value[0], kv.Value[1] };

            outs["consts"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["DIR_STEP"] = dirStep,
                ["SPINE_RETRY_MS"] = VfxUnits.SPINE_RETRY_MS.Select(x => (object)x).ToList(),
                ["SPINE_STUCK_MS"] = VfxUnits.SPINE_STUCK_MS,
                ["START_CLIP_FALLBACK"] = VfxUnits.START_CLIP_FALLBACK,
                ["FLY_HOVER"] = VfxUnits.FLY_HOVER,
                ["DISPLACE_SLIDE"] = VfxUnits.DISPLACE_SLIDE,
                ["SLIDE_FRICTION"] = VfxUnits.SLIDE_FRICTION,
                ["DIE_CLIP_MAX"] = VfxUnits.DIE_CLIP_MAX,
                ["DOWN_STATE"] = OD(VfxUnits.DOWN_STATE),
                ["DOWN_LOOK"] = VfxUnits.DOWN_LOOK,
                ["ALIAS_TINT"] = OD(VfxUnits.ALIAS_TINT),
                ["EL_BAR"] = OD(VfxUnits.EL_BAR),
                ["HEAD_TOP_K"] = VfxUnits.HEAD_TOP_K,
                ["HEAD_TILES_CAP"] = VfxUnits.HEAD_TILES_CAP,
                ["HEAD_TILES_CAP_BOSS"] = VfxUnits.HEAD_TILES_CAP_BOSS,
                ["AMMO_BAR"] = OD(VfxUnits.AMMO_BAR),
                ["WOLF_PIPS"] = OD(VfxUnits.WOLF_PIPS),
                ["STEALTH_FORMS"] = OS(VfxUnits.STEALTH_FORMS),
                ["IMP_BOX"] = OD(VfxUnits.IMP_BOX),
                ["ENEMY_MODEL_FACES_LEFT"] = VfxUnits.ENEMY_MODEL_FACES_LEFT,
            };
            outs["forms"] = VfxUnits.FORMS;

            var dirs = new List<object>();
            foreach (var el in spec.GetProperty("dir").EnumerateArray())
                dirs.Add(VfxUnits.UnitDir(FromJson(el.GetProperty("info")) as Dictionary<string, object>));
            outs["dirs"] = dirs;

            var scales = new List<object>();
            foreach (var el in spec.GetProperty("scales").EnumerateArray())
                scales.Add(VfxUnits.EnemyModelScale(FromJson(el.GetProperty("rec")) as Dictionary<string, object>));
            outs["scales"] = scales;

            var scaleYs = new List<object>();
            foreach (var el in spec.GetProperty("scaleYs").EnumerateArray())
                scaleYs.Add(VfxUnits.EnemyModelScaleY(FromJson(el.GetProperty("rec")) as Dictionary<string, object>));
            outs["scaleYs"] = scaleYs;

            var dieDurs = new List<object>();
            foreach (var el in spec.GetProperty("die").EnumerateArray())
                dieDurs.Add(VfxUnits.DieClipDur(FromJson(el.GetProperty("entry")) as Dictionary<string, object>));
            outs["dieDurs"] = dieDurs;

            var heads = new List<object>();
            foreach (var el in spec.GetProperty("head").EnumerateArray())
                heads.Add(VfxUnits.HeadTilesForUnit(FromJson(el.GetProperty("o")) as Dictionary<string, object>));
            outs["heads"] = heads;

            var clips = new List<object>();
            foreach (var el in spec.GetProperty("clips").EnumerateArray())
            {
                var anims = el.TryGetProperty("anims", out var anEl)
                    ? FromJson(anEl) as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal);
                string formsKey = el.TryGetProperty("formsKey", out var fk) && fk.ValueKind == JsonValueKind.String ? fk.GetString() : null;
                Dictionary<string, object> forms = formsKey != null && VfxUnits.FORMS.TryGetValue(formsKey, out var fv)
                    ? fv as Dictionary<string, object> : null;
                var map = VfxUnits.PlayedClips(anims, forms);
                var entries = map.Select(kv => (object)new List<object> { kv.Key, kv.Value }).ToList();
                clips.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["label"] = el.GetProperty("label").GetString(), ["entries"] = entries,
                });
            }
            outs["clips"] = clips;

            var boxes = new List<object>();
            foreach (var el in spec.GetProperty("boxes").EnumerateArray())
            {
                object idle = el.TryGetProperty("idle", out var idleEl) ? FromJson(idleEl) : null;
                var list = el.TryGetProperty("clips", out var clipsEl) ? FromJson(clipsEl) as List<object> : new List<object>();
                var b = VfxUnits.ImpostorBox(idle, list);
                boxes.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["label"] = el.GetProperty("label").GetString(),
                    ["box"] = b == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x0"] = b["x0"], ["y0"] = b["y0"], ["w"] = b["w"], ["h"] = b["h"], ["over"] = b["over"],
                    },
                });
            }
            outs["boxes"] = boxes;

            var grounds = new List<object>();
            foreach (var el in spec.GetProperty("grounds").EnumerateArray())
            {
                double y = el.GetProperty("y").GetDouble(), z = el.GetProperty("z").GetDouble();
                var calls = new List<object>();
                var fallback = new UnitsFakeLayer { id = "fallback" };
                var obj = new UnitsFakeObj { Parent = fallback };
                var ctx = new UnitsFakeCtx(calls);
                VfxUnits.PlaceOnGround(ctx, obj, fallback, y, z);
                grounds.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["y"] = y, ["z"] = z, ["calls"] = calls, ["parent"] = obj.parentId,
                    ["ground"] = VfxUnits.GroundZ(new UnitsFakeHeight(), 3, 2),
                });
            }
            outs["grounds"] = grounds;

            var depthCam = new UnitsFakeDepth();
            outs["depths"] = new List<object>
            {
                VfxUnits.UnitDepthKey(depthCam, 2, 4, 0),
                VfxUnits.UnitDepthKey(depthCam, 2, 4, 1),
                VfxUnits.UnitDepthKey(new UnitsFakeDepthZero(), 2.5, 1, 0),
            };

            CheckStr("vxunits", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("vfx units pure: " + n + " 项");
        return n;
    }

    sealed class UnitsFakeCtx : VfxUnits.IGroundLayerCtx
    {
        readonly List<object> _calls;
        public UnitsFakeCtx(List<object> calls) { _calls = calls; }
        public object SurfaceLayer(int row)
        {
            _calls.Add((double)row);
            return row == 2 ? new UnitsFakeLayer { id = "L2" } : null;
        }
    }

    sealed class UnitsFakeHeight : VfxUnits.IHeightCtx
    {
        public double? HeightAt(int row, int col) => row == 2 && col == 3 ? 0.4 : -1;
    }

    sealed class UnitsFakeDepth : VfxUnits.IDepthCam
    {
        public double DepthOf(double x, double y, double z) => y * 0.5;
    }

    sealed class UnitsFakeDepthZero : VfxUnits.IDepthCam
    {
        public double DepthOf(double x, double y, double z) => 0;
    }
}
