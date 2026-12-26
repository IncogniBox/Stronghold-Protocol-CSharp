using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/http/boot.js`：进程级的启动面 —— 通配监听时的 LAN URL、URL 里的主机名、启动横幅、端口被占用时的提示。
    /// 横幅的 Studio 一行带工坊的钥匙（`server/studio/key.js`）；`SP_STUDIO=off` 时没有这一行。
    /// </summary>
    internal static class Boot
    {
        /// <summary>
        /// `lanUrls(port)`：非内部地址的 http URL —— IPv4 先、IPv6 后（IPv6 字面量加方括号）；
        /// 链路本地（`fe80::`）跳过（一个 URL 带不了 zone id）；同一个 /64 里的多个隐私地址并成一个。
        /// </summary>
        public static List<string> LanUrls(int port)
        {
            var v4 = new List<string>();
            var v6 = new List<string>();
            var v6Seen = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    // `os.networkInterfaces()`（libuv）只列**已启用**的接口；Windows 上那些未连接的
                    // 「本地连接*」适配器（169.254/16）在 C# 里是 Down，必须跳过。
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    IPInterfaceProperties props;
                    try { props = nic.GetIPProperties(); } catch { continue; }
                    foreach (var uni in props.UnicastAddresses)
                    {
                        var address = uni.Address;
                        if (address == null || IPAddress.IsLoopback(address)) continue;
                        if (address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string text = address.ToString();
                            if (text == "0.0.0.0") continue;
                            v4.Add($"http://{text}:{port}");
                            continue;
                        }
                        if (address.AddressFamily != AddressFamily.InterNetworkV6) continue;
                        string ip = address.ToString();
                        if (ip.StartsWith("fe80:", StringComparison.OrdinalIgnoreCase)) continue;
                        string prefix = Lobby.LimitKeyOf(ip);
                        if (!v6Seen.Add(prefix)) continue;
                        v6.Add($"http://[{ip}]:{port}");
                    }
                }
            }
            catch { /* 没有网络接口信息：与 JS 的空列表同一条 */ }
            v4.AddRange(v6);
            return v4;
        }

        /// <summary>`displayHost(host)`：通配绑定（`0.0.0.0` / `::`）读 `localhost`；IPv6 字面量加方括号。</summary>
        public static string DisplayHost(string host)
        {
            if (host == "0.0.0.0" || host == "::") return "localhost";
            return host.Contains(":") ? "[" + host + "]" : host;
        }

        /// <summary>
        /// `printBanner(srv)`：标题、Local、LAN（仅通配监听时）、Studio（带钥匙）、Internet。与 JS 同一条输出
        /// （含首尾空行）。
        /// </summary>
        public static void PrintBanner(string host, int port, Studio studio = null)
        {
            string baseUrl = "http://" + DisplayHost(host) + ":" + port;
            Console.WriteLine();
            Console.WriteLine("  卫戍协议：盟约 · Stronghold Protocol: Alliance v" + Program.UpstreamVersion);
            Console.WriteLine("  Local:   " + baseUrl);
            if (host == "0.0.0.0" || host == "::")
            {
                foreach (var url in LanUrls(port)) Console.WriteLine("  LAN:     " + url);
            }
            // 插件工坊与它的钥匙（改动要它：裸 TCP 隧道看起来就是这台机器，钥匙不是）
            string studioUrl = studio?.PageUrl(baseUrl);
            if (studioUrl != null)
                Console.WriteLine("  Studio:  " + studioUrl + "  (插件工作台 · plugin studio — this machine and the LAN; the link carries its key)");
            Console.WriteLine("  Internet: cloudflared tunnel --url http://localhost:" + port);
            Console.WriteLine();
        }
    }
}
