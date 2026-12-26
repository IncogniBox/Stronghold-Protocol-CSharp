// Stronghold.Sim / DownedPlate.cs
//
// 逐行移植自 public/js/ui/downedPlate.js 的纯逻辑 `downedDue`：玩家自己刚倒下、且队友还有人活着时，
// 才弹「协议已失效」对话框（全队倒下时对局会直接结束）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class DownedPlate
    {
        /// <summary>「协议已失效」面板要预载的地图美术（settle/settlemen_personal_fail）。</summary>
        public const string MAP_ART = "settle/settlemen_personal_fail";

        /// <summary>地图美术的门。</summary>
        public static readonly ArtPreloadGate MapGate = new ArtPreloadGate();

        /// <summary>`downedArtReady`。</summary>
        public static bool DownedArtReady => MapGate.Ready;

        /// <summary>`preloadDownedArt`：没有 Image / 已取过时什么都不做；URL 缺席定「未就绪」。</summary>
        public static bool PreloadDownedArt(IList<string> urls, bool hasImage = true)
            => MapGate.Preload(urls, hasImage);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        /// <summary>`{ was, alive, spectator, pub, myId }` → 是否该弹对话框。</summary>
        public static bool DownedDue(Dictionary<string, object> o)
        {
            bool spectator = Json.Truthy(Get(o, "spectator"));
            if (spectator || !Equals(Get(o, "was"), true) || !Equals(Get(o, "alive"), false)) return false;
            var pub = Get(o, "pub") as Dictionary<string, object>;
            object myId = Get(o, "myId");
            var players = (Get(pub, "players") as List<object>) ?? new List<object>();
            foreach (var raw in players)
            {
                if (!(raw is Dictionary<string, object> p)) continue;
                if (!Equals(Get(p, "playerId"), myId) && !Equals(Get(p, "alive"), false)) return true;
            }
            return false;
        }
    }
}
