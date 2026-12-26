// Stronghold.Sim / UiModAlign.cs
//
// 逐行移植自 public/js/mods/align.js 的纯判据：这一局在哪张数据面上模拟、以及「我到底有没有这个房间的包」。
// 下载由调用方负责（`alignRoom`），这一层只回答 yes/no 与逐包的裁决。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class UiModAlign
    {
        /// <summary>房间自己的数据面前缀（server/http/static.js ROOM_DATA_PREFIX 的同一个字符串）。</summary>
        public const string ROOM_DATA_PREFIX = "/room-data/";
        /// <summary>每个安装都有的过程数据面。</summary>
        public const string DATA_PREFIX = "/data/";
        /// <summary>mod 摘要：sha256，小写十六进制。</summary>
        static readonly Regex DIGEST_RE = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        /// <summary>这一局的战斗该在哪张数据面上模拟：声明了自己那套 → 房间的；否则 → 过程的。</summary>
        public static string RoomDataBase(object mods, object welcomeMods)
        {
            string digest = Get(mods as Dictionary<string, object>, "digest") is string d ? d : "";
            string process = Get(welcomeMods as Dictionary<string, object>, "digest") is string p ? p : "";
            if (!DIGEST_RE.IsMatch(digest) || digest == process) return DATA_PREFIX;
            return ROOM_DATA_PREFIX + digest + "/";
        }

        /// <summary>
        /// 不动任何下载，回答「对齐这个房间需要什么」：房间声明的每个包在本地是否完整（字节要能重算出目录里的
        /// `sha256`，且整组摘要与房间声明的一致）；目录里没有的包进 `unknown`；`missingFiles` 只数存在性。
        /// </summary>
        public static Dictionary<string, object> PlanAlignment(Dictionary<string, object> catalog, object mods,
            Func<string, byte[]> read, Func<string, bool> has)
        {
            var roomPacks = new List<Dictionary<string, object>>();
            if (Get(mods as Dictionary<string, object>, "packs") is List<object> list)
                foreach (var p in list)
                    if (p is Dictionary<string, object> pd && Get(pd, "id") is string) roomPacks.Add(pd);
            if (roomPacks.Count == 0)
                return M("needed", false, "ok", true, "digest", null, "held", null,
                    "packs", new List<object>(), "unknown", new List<object>(), "missingFiles", 0.0);

            var known = new HashSet<object>();
            if (Get(catalog, "packs") is List<object> cpacks)
                foreach (var p in cpacks) known.Add(Get(p as Dictionary<string, object>, "id"));

            var unknown = new List<object>();
            foreach (var p in roomPacks)
                if (!known.Contains((string)Get(p, "id"))) unknown.Add(Get(p, "id"));

            var packs = new List<object>();
            var verified = new List<object>();
            foreach (var p in roomPacks)
            {
                string id = (string)Get(p, "id");
                if (!known.Contains(id))
                {
                    packs.Add(M("id", id, "ok", false, "known", false));
                    continue;
                }
                var local = UiModSync.LocalPackHash(id, read, catalog, true);
                bool ok = local != null && string.Equals(local, Get(p, "hash") as string, StringComparison.Ordinal);
                packs.Add(M("id", id, "ok", ok, "known", true));
                if (ok) verified.Add(M("id", id, "hash", Get(p, "hash")));
            }
            string held = verified.Count == roomPacks.Count ? ModIdentity.ModDigest(verified) : null;

            var ids = roomPacks.Where(p => known.Contains((string)Get(p, "id"))).Select(p => (string)Get(p, "id")).ToList();
            var missing = UiModSync.Missing(catalog, ids, has);

            object declared = Get(mods as Dictionary<string, object>, "digest");
            bool planOk = unknown.Count == 0 && held != null
                && declared is string ds && string.Equals(held, ds, StringComparison.Ordinal);
            return M("needed", true, "ok", planOk, "digest", declared ?? null, "held", held,
                "packs", packs, "unknown", unknown, "missingFiles", (double)missing.Count);
        }

        /// <summary>「为什么进不去」的那一半：这一端缺哪些包（目录里没有的也算）。</summary>
        public static List<object> MissingPackIds(Dictionary<string, object> plan)
        {
            var outp = new List<object>();
            if (Get(plan, "packs") is List<object> packs)
                foreach (var p in packs)
                    if (p is Dictionary<string, object> pd && Equals(Get(pd, "ok"), false)) outp.Add(Get(pd, "id"));
            return outp;
        }
    }
}
