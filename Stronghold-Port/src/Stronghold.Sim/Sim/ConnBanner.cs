// Stronghold.Sim / ConnBanner.cs
//
// 逐行移植自 public/js/ui/connBanner.js 的纯判定 `bannerVisible`：这条连接状态下横幅是否显示
// （online 只在恢复同步 / 服务器已更新时显示；从未连上时的 connecting / handshaking / idle 不显示）。
// 横幅文案 / 按钮 / 类的装配在组件里，留在宿主。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class ConnBanner
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool Truthy(object v) => Json.Truthy(v);

        static bool OneOf(string s, params string[] set)
        {
            foreach (var x in set) if (s == x) return true;
            return false;
        }

        /// <summary>这条连接状态下是否显示横幅（与组件的早退分支一致）。</summary>
        public static bool BannerVisible(Dictionary<string, object> conn, bool entered, bool restoring,
            bool buildStale = false)
        {
            if (!entered || conn == null) return false;
            string status = Get(conn, "status") as string;
            if (status == "online") return restoring || buildStale;
            if (!Truthy(Get(conn, "everOnline"))
                && OneOf(status, "connecting", "handshaking", "idle")) return false;
            return true;
        }
    }
}
