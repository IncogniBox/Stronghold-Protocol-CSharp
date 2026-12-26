// Stronghold.Sim.Parity / UiCameraParity.cs
//
// public/js/ui/gameLogic/camera.js 的纯逻辑对拍（0.4：无布局参数）。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static object UCCam(Dictionary<string, object> c)
    {
        if (c == null) return null;
        var src = (Dictionary<string, object>)c["opts"];
        var opts = new Dictionary<string, object>(src, StringComparer.Ordinal);
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = c["kind"], ["opts"] = opts };
    }

    static int CompareUiCamera(string path)
    {
        using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");
            var pubs = (Dictionary<string, object>)FromJson(spec.GetProperty("pubs"));
            Dictionary<string, object> PubOf(object v) => v is string s && pubs.TryGetValue(s, out var p)
                ? p as Dictionary<string, object> : null;

            var cameras = new List<object>();
            foreach (var cc in spec.GetProperty("camCases").EnumerateArray())
                cameras.Add(UCCam(CameraLogic.PrepCamera(PubOf(FromJson(cc.GetProperty("pub"))), FromJson(cc.GetProperty("my")))));

            var team = new List<object>();
            foreach (var tc in spec.GetProperty("teamCases").EnumerateArray())
                team.Add(CameraLogic.TeamFrameIds(PubOf(FromJson(tc[0])), FromJson(tc[1])).OrderBy(x => x, StringComparer.Ordinal).Cast<object>().ToList());

            var forCameras = new List<object>();
            foreach (var cc in spec.GetProperty("forCases").EnumerateArray())
                forCameras.Add(UCCam(CameraLogic.PrepCameraFor(PubOf(FromJson(cc.GetProperty("pub"))), FromJson(cc.GetProperty("my")),
                    cc.GetProperty("folded").GetBoolean())));

            var foldCameras = new List<object>();
            foreach (var cc in spec.GetProperty("foldCases").EnumerateArray())
            {
                var s = (Dictionary<string, object>)FromJson(cc);
                s["pub"] = PubOf(FromJson(cc.GetProperty("pub")));
                s["myId"] = FromJson(cc.GetProperty("my"));
                foldCameras.Add(UCCam(CameraLogic.FoldCamera(s)));
            }

            var deployFolds = new List<object>();
            foreach (var cc in spec.GetProperty("deployFoldCases").EnumerateArray())
            {
                var o = cc.ValueKind == JsonValueKind.Array && cc.GetArrayLength() > 0
                    ? FromJson(cc[0]) as Dictionary<string, object> : null;
                deployFolds.Add(CameraLogic.DeployFoldsShop(o));
            }

            var zoomSteps = new List<object>();
            foreach (var zs in spec.GetProperty("zoomSteps").EnumerateArray())
            {
                var r = CameraLogic.DeployZoomStep(zs[0].GetBoolean(), zs[1].GetBoolean());
                zoomSteps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["release"] = r.release, ["zoomed"] = r.zoomed,
                });
            }

            var zoomRemember = new List<object>();
            foreach (var zr in spec.GetProperty("zoomRemember").EnumerateArray())
                zoomRemember.Add(CameraLogic.DeployZoomRemember(
                    FromJson(zr[0]) as Dictionary<string, object>, FromJson(zr[1]) as Dictionary<string, object>));

            var prepDeploy = new List<object>();
            foreach (var cc in spec.GetProperty("pdCases").EnumerateArray())
            {
                if (cc.ValueKind == JsonValueKind.Null) { prepDeploy.Add(null); continue; }
                var s = (Dictionary<string, object>)FromJson(cc);
                s["pub"] = PubOf(FromJson(cc.GetProperty("pub")));
                s["myId"] = FromJson(cc.GetProperty("my"));
                prepDeploy.Add(UCCam(CameraLogic.PrepDeployCamera(s)));
            }

            var fields = new List<object>();
            foreach (var fc in spec.GetProperty("fieldCases").EnumerateArray())
                fields.Add(CameraLogic.DeployFieldOf(PubOf(FromJson(fc[0])), FromJson(fc[1])));

            var tiles = new List<object>();
            var boardTiles = new List<object>();
            foreach (var tc in spec.GetProperty("tileCases").EnumerateArray())
            {
                string fieldName = tc[0].GetString();
                int r = tc[1].GetInt32(), col = tc[2].GetInt32();
                tiles.Add(CameraLogic.FieldTile(fieldName, r, col).Select(x => (object)(double)x).ToList());
                boardTiles.Add(CameraLogic.BoardTileOf(fieldName, r, col).Select(x => (object)(double)x).ToList());
            }

            var bands = new List<object>();
            foreach (var bc in spec.GetProperty("bandCases").EnumerateArray())
                bands.Add(CameraLogic.OwnerBandId(PubOf(FromJson(bc[0])), FromJson(bc[1])));

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["cameras"] = cameras, ["team"] = team, ["forCameras"] = forCameras,
                ["foldCameras"] = foldCameras, ["deployFolds"] = deployFolds,
                ["zoomSteps"] = zoomSteps, ["zoomRemember"] = zoomRemember,
                ["prepDeploy"] = prepDeploy, ["fields"] = fields,
                ["tiles"] = tiles, ["boardTiles"] = boardTiles, ["bands"] = bands,
            };
            CheckStr("uicamera", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui camera pure: " + n + " 项");
        return n;
    }
}
