using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/roomAssets.js`：**按房间物化**这一局要用的游戏数据（W-B，DESIGN §28.16）。
    ///
    /// 一个声明了自己模组集合的房间跑的是「官方 + 它点名的那几个包」，而 `/data/*.json` 送的是「官方 + 全部已装包」。
    /// 所以按房间物化的结果有两张面孔：
    ///   * 对局 / 大厅的房间内检查拿 `ForRoom(room.ModSet).Data`（与 JS 的 `assets.data` 同一份对象）；
    ///   * 浏览器拿 `GET /room-data/&lt;摘要&gt;/&lt;文件&gt;.json`（`TryGetByDigest`）—— **只有真的有房间声明过的摘要**
    ///     会被回答，所以客户端编不出一个组合让服务器去合并。
    ///
    /// 三条性质与 JS 逐字相同：
    ///   * 没声明集合（或声明了全部）的房间拿到的是**进程级那一份本体**（同一个对象，不是拷贝）；
    ///   * 按摘要缓存（同一个集合只物化一次）；键在没有摘要时是排序后的 id 串；
    ///   * 物化是纯的：`PackData.Apply` 不碰输入（官方数据那一份从不被改），所以一个房间的对局改不到另一个房间。
    ///
    /// 官方那一半必须**不带工坊叠加**：否则「只并这几个包」无从谈起。
    /// </summary>
    internal sealed class RoomAssets
    {
        /// <summary>`DATA_FILES`：`/room-data/<摘要>/<文件>.json` 的文件名白名单（与 `/data/` 那一份相同）。</summary>
        public static readonly HashSet<string> DataFiles = new HashSet<string>(StringComparer.Ordinal)
        {
            "config", "chess", "bonds", "garrisons", "items", "bands", "effects", "choices",
            "enemies", "factions", "waves", "stages", "bosses", "tokens", "assets", "backups",
        };

        sealed class Set
        {
            public Dictionary<string, object> Data;
            public readonly Dictionary<string, byte[]> Json = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        }

        readonly string _appDir;
        readonly Dictionary<string, object> _official;
        readonly Dictionary<string, object> _process;
        readonly HashSet<string> _allIds;
        readonly object _gate = new object();
        readonly Dictionary<string, Set> _cache = new Dictionary<string, Set>(StringComparer.Ordinal);
        readonly Dictionary<string, Set> _byDigest = new Dictionary<string, Set>(StringComparer.Ordinal);

        public RoomAssets(string appDir, Dictionary<string, object> official, Dictionary<string, object> process)
        {
            _appDir = appDir;
            _official = official ?? new Dictionary<string, object>(StringComparer.Ordinal);
            _process = process ?? _official;
            _allIds = WorkshopSet.KeptIds(appDir);
        }

        /// <summary>
        /// 这一局的数据（`forRoom`）：没有声明集合（或声明了全部）时返回**进程级那一份本体**；
        /// 否则按摘要物化「官方 + 它点名的那几个包」并缓存。
        /// </summary>
        public Dictionary<string, object> ForRoom(Dictionary<string, object> modSet)
        {
            var ids = new List<string>();
            if (modSet != null && modSet.TryGetValue("packs", out var rawPacks) && rawPacks is List<object> packs)
            {
                foreach (var item in packs)
                {
                    if (item is Dictionary<string, object> pack
                        && pack.TryGetValue("id", out var rawId) && rawId is string id && id.Length > 0)
                        ids.Add(id);
                }
            }
            // 空集合与全集的合并结果本来就是进程级那一份。
            if (ids.Count == 0 || (ids.Count == _allIds.Count && ids.All(_allIds.Contains))) return _process;

            string digest = modSet.TryGetValue("digest", out var rawDigest) && rawDigest is string text && text.Length > 0 ? text : null;
            string key = digest ?? string.Join(",", ids.OrderBy(id => id, StringComparer.Ordinal));
            lock (_gate)
            {
                if (_cache.TryGetValue(key, out var hit)) return hit.Data;
                var merged = PackData.Apply(_official, _appDir, new HashSet<string>(ids, StringComparer.Ordinal));
                var set = new Set { Data = merged?.Data ?? _official };
                _cache[key] = set;
                if (digest != null) _byDigest[digest] = set;
                Console.WriteLine("[room-assets] materialised " + ids.Count + " pack(s) for a room ("
                    + (merged?.Summary ?? "no overlay") + ")");
                return set.Data;
            }
        }

        /// <summary>
        /// `byDigest` + `/room-data/<摘要>/<文件>.json` 的文件体：只有**真的被房间声明过**的摘要可答。
        /// 返回的字节按（摘要, 文件）缓存 —— `chess.json` 这类大文件不需要每次请求都重新序列化。
        /// </summary>
        public bool TryGetByDigest(string digest, string name, out byte[] body)
        {
            body = null;
            if (digest == null || name == null) return false;
            Set set;
            lock (_gate)
            {
                if (!_byDigest.TryGetValue(digest, out set)) return false;
                if (set.Json.TryGetValue(name, out body)) return true;
            }
            if (!set.Data.TryGetValue(name, out var value) || value == null) return false;
            var bytes = Encoding.UTF8.GetBytes(Wire.Stringify(value));
            lock (_gate) { set.Json[name] = bytes; }
            body = bytes;
            return true;
        }

        /// <summary>已经物化了几套（诊断用），与 JS 的 `size()` 同义。</summary>
        public int Size()
        {
            lock (_gate) return _cache.Count;
        }
    }
}
