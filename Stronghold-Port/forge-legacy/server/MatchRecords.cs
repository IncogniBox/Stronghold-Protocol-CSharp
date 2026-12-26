using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/matchRecords.js` 移植：一次**完整结算**写一条记录（JSONL 追加 + 有界压缩重写）。
    ///
    /// 落盘形状与可见性分级都与 JS 同一条口径：
    ///   * 每行一条自含 JSON，行首 `v` 是行格式版本（未知版本跳过并告警，坏行同样）；
    ///   * 两个索引各自有上限（`MAX_PLAYERS` / `MAX_ROOMS`），追加到 `COMPACT_AFTER_APPENDS` 行时原子压缩一次；
    ///   * 可见性三档：`public`（只给座位号 + 是否本人）/ `member`（+ 昵称）/ `owner`（+ 购卡明细）；
    ///     `playerId` 任何档位都不出现在公开面。
    ///
    /// 已知差异：本服务器的 `m.result` 不带 `purchases`（C# 结算帧没有这一格），所以购卡明细恒为空数组；
    /// 其余统计（伤害 / 击杀 / 漏怪 / 金币 / 刷新 / 合成 / 装备 / Boss 伤害 / 联盟层 / 扣血 / 完美回合）都在。
    /// </summary>
    internal sealed class MatchRecords
    {
        public const double RecordVersion = 1;
        public const int MaxPlayers = 20_000;
        public const int MaxRooms = 5_000;
        public const int CompactAfterAppends = 5_000;

        /// <summary>结算落进 journal 的统计键（顺序即公开面顺序，客户端按它渲染）。</summary>
        static readonly string[] StatKeys =
        {
            "dmgDealt", "bossDamage", "kills", "activatedLayers", "buys", "refreshes", "merges",
            "itemsEquipped", "gold", "perfectRounds", "leaks", "lpLost",
        };

        static readonly Regex CodePattern = new Regex("^[A-HJ-NP-Z]{4}$", RegexOptions.Compiled);

        readonly string _file;
        readonly Dictionary<string, Dictionary<string, object>> _byRoom = new(StringComparer.Ordinal);
        readonly Dictionary<string, Dictionary<string, object>> _byPlayer = new(StringComparer.Ordinal);
        int _appended;

        public MatchRecords(string file)
        {
            _file = file;
            if (!System.IO.File.Exists(file)) return;
            string text;
            try { text = System.IO.File.ReadAllText(file); }
            catch (Exception e)
            {
                Console.Error.WriteLine("[records] read failed: " + e.Message);
                return;
            }
            foreach (var line in text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                Dictionary<string, object> row;
                try { row = Stronghold.Sim.Json.Parse(line) as Dictionary<string, object>; }
                catch
                {
                    Console.Error.WriteLine("[records] skipped invalid journal entry");
                    continue;
                }
                if (row == null || AccountUtil.Num(row, "v") != RecordVersion)
                {
                    Console.Error.WriteLine("[records] skipped journal entry with unknown version");
                    continue;
                }
                try { Index(row); }
                catch { Console.Error.WriteLine("[records] skipped invalid journal entry"); }
            }
            _appended = 0;
            Console.WriteLine($"[records] {_byPlayer.Count} player(s) / {_byRoom.Count} room(s) from {file}");
        }

        public static bool IsCode(string code) => code != null && CodePattern.IsMatch(code);

        /// <summary>索引一条记录（装载与 <see cref="Save"/> 共用）。形状不对就抛，由调用方决定跳过还是失败。</summary>
        void Index(Dictionary<string, object> record)
        {
            string code = AccountUtil.S(record, "code");
            var players = AccountUtil.A(record.TryGetValue("players", out var rawPlayers) ? rawPlayers : null);
            double finishedAt = AccountUtil.Num(record, "finishedAt");
            if (!IsCode(code) || players == null || !double.IsFinite(finishedAt)) throw new InvalidOperationException("invalid record");

            if (!_byRoom.TryGetValue(code, out var prior) || finishedAt >= AccountUtil.Num(prior, "finishedAt"))
                _byRoom[code] = record;
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                if (player == null) continue;
                string playerId = AccountUtil.S(player, "playerId");
                if (string.IsNullOrEmpty(playerId) || AccountUtil.IsTrue(player, "isBot")) continue;
                if (!_byPlayer.TryGetValue(playerId, out var last) || finishedAt >= AccountUtil.Num(last, "finishedAt"))
                    _byPlayer[playerId] = record;
            }
            Trim();
        }

        /// <summary>两个索引各自的上限；只在上限被超过时才排序。</summary>
        void Trim()
        {
            if (_byRoom.Count > MaxRooms) DropOldest(_byRoom, MaxRooms);
            if (_byPlayer.Count > MaxPlayers) DropOldest(_byPlayer, MaxPlayers);
        }

        static void DropOldest(Dictionary<string, Dictionary<string, object>> map, int cap)
        {
            var oldest = map.OrderBy(kv => AccountUtil.Num(kv.Value, "finishedAt")).Select(kv => kv.Key).ToList();
            for (int i = 0; i < oldest.Count - cap; i++) map.Remove(oldest[i]);
        }

        static double NumValue(object value)
        {
            double n = AccountUtil.Num(value);
            return double.IsFinite(n) && n > 0 ? n : 0;
        }

        /// <summary>落一条完整结算；`summary` 形状不对（没有 players / 房间号不合法）⇒ 返回 null 且什么都不写。</summary>
        public Dictionary<string, object> Save(string code, string mode, string difficulty, int matchNo,
            Dictionary<string, object> summary, double finishedAt)
        {
            if (!IsCode(code)) return null;
            var players = AccountUtil.A(summary != null && summary.TryGetValue("players", out var raw) ? raw : null);
            if (players == null || players.Count == 0) return null;

            double totalDamage = 0;
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                var stats = AccountUtil.D(player != null && player.TryGetValue("stats", out var rawStats) ? rawStats : null);
                totalDamage += NumValue(stats != null && stats.TryGetValue("dmgDealt", out var dmg) ? dmg : null);
            }

            var rows = new List<object>();
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                if (player == null) continue;
                var stats = AccountUtil.D(player.TryGetValue("stats", out var rawStats) ? rawStats : null);
                var statRow = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var key in StatKeys)
                {
                    double value = NumValue(stats != null && stats.TryGetValue(key, out var v) ? v : null);
                    if (key == "buys" && value == 0)
                    {
                        // JS 的回退：没有 `stats.buys` 时用购卡明细的份数求和（本服务器没有 purchases，恒 0）。
                        double sum = 0;
                        foreach (var purchase in AccountUtil.A(player.TryGetValue("purchases", out var rawBuys) ? rawBuys : null) ?? new List<object>())
                            sum += NumValue(AccountUtil.D(purchase) is { } p ? (p.TryGetValue("count", out var count) ? count : null) : null);
                        value = sum;
                    }
                    statRow[key] = value;
                }

                var bonds = new List<object>();
                foreach (var bondItem in AccountUtil.A(player.TryGetValue("bonds", out var rawBonds) ? rawBonds : null) ?? new List<object>())
                {
                    var bond = AccountUtil.D(bondItem);
                    string bondId = AccountUtil.S(bond, "bondId");
                    if (bondId == null) continue;
                    bonds.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["bondId"] = bondId,
                        ["name"] = Truncate(AccountUtil.S(bond, "name") ?? bondId, 40),
                        ["layers"] = NumValue(bond.TryGetValue("layers", out var layers) ? layers : null),
                        ["active"] = AccountUtil.IsTrue(bond, "active"),
                    });
                }

                var purchases = new List<object>();
                foreach (var purchaseItem in AccountUtil.A(player.TryGetValue("purchases", out var rawPurchases) ? rawPurchases : null) ?? new List<object>())
                {
                    var purchase = AccountUtil.D(purchaseItem);
                    string id = AccountUtil.S(purchase, "id");
                    if (id == null) continue;
                    var byRound = new Dictionary<string, object>(StringComparer.Ordinal);
                    var rawByRound = AccountUtil.D(purchase.TryGetValue("byRound", out var rawRounds) ? rawRounds : null);
                    if (rawByRound != null)
                        foreach (var kv in rawByRound)
                        {
                            double count = AccountUtil.Num(kv.Value);
                            if (!Regex.IsMatch(kv.Key, "^\\d{1,2}$") || !double.IsFinite(count) || count != Math.Floor(count) || count <= 0) continue;
                            byRound[kv.Key] = count;
                        }
                    purchases.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = AccountUtil.S(purchase, "kind") == "item" ? "item" : "chess",
                        ["id"] = id,
                        ["name"] = Truncate(AccountUtil.S(purchase, "name") ?? id, 40),
                        ["count"] = NumValue(purchase.TryGetValue("count", out var count2) ? count2 : null),
                        ["spent"] = NumValue(purchase.TryGetValue("spent", out var spent) ? spent : null),
                        ["byRound"] = byRound,
                    });
                }

                rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = AccountUtil.S(player, "playerId") ?? string.Empty,
                    ["seat"] = NumValue(player.TryGetValue("seat", out var seat) ? seat : null),
                    ["name"] = Truncate(AccountUtil.S(player, "name") ?? string.Empty, 24),
                    ["isBot"] = AccountUtil.IsTrue(player, "isBot"),
                    ["victory"] = AccountUtil.IsTrue(player, "victory"),
                    ["roundsPassed"] = NumValue(player.TryGetValue("roundsPassed", out var rounds) ? rounds : null),
                    ["damageSharePct"] = totalDamage > 0
                        ? Math.Round(NumValue(stats != null && stats.TryGetValue("dmgDealt", out var own) ? own : null) / totalDamage * 1000,
                            MidpointRounding.AwayFromZero) / 10
                        : 0.0,
                    ["stats"] = statRow,
                    ["bonds"] = bonds,
                    ["purchases"] = purchases,
                });
            }

            var record = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = RecordVersion,
                ["id"] = Guid.NewGuid().ToString(),
                ["code"] = code,
                ["matchNo"] = (double)matchNo,
                ["finishedAt"] = finishedAt,
                ["mode"] = mode,
                ["difficulty"] = NetString(summary, "difficulty") ?? difficulty,
                ["victory"] = AccountUtil.IsTrue(summary, "victory"),
                ["roundsPassed"] = NumValue(summary.TryGetValue("roundsPassed", out var teamRounds) ? teamRounds : null),
                ["durationMs"] = NumValue(summary.TryGetValue("durationMs", out var duration) ? duration : null),
                ["players"] = rows,
            };

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file) ?? ".");
                System.IO.File.AppendAllText(_file, Wire.Stringify(record) + "\n", new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Console.Error.WriteLine($"[records] failed to save {code}: {e.Message}");
                return record;
            }
            Index(record);
            _appended++;
            if (_appended >= CompactAfterAppends)
            {
                try { Compact(); }
                catch (Exception e) { Console.Error.WriteLine("[records] compaction failed: " + e.Message); }
            }
            return record;
        }

        /// <summary>原子压缩：把两个索引当前指向的记录重写进文件，其余历史行丢弃。</summary>
        public int Compact()
        {
            var keep = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var record in _byPlayer.Values) keep[AccountUtil.S(record, "id") ?? Guid.NewGuid().ToString()] = record;
            foreach (var record in _byRoom.Values) keep[AccountUtil.S(record, "id") ?? Guid.NewGuid().ToString()] = record;
            var rows = keep.Values.OrderBy(record => AccountUtil.Num(record, "finishedAt")).ToList();

            Directory.CreateDirectory(Path.GetDirectoryName(_file) ?? ".");
            string temporary = _file + "." + Environment.ProcessId + "."
                + Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant() + ".tmp";
            var builder = new StringBuilder();
            foreach (var record in rows) builder.Append(Wire.Stringify(record)).Append('\n');
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var bytes = Encoding.UTF8.GetBytes(builder.ToString());
                    stream.Write(bytes, 0, bytes.Length);
                }
                System.IO.File.Move(temporary, _file, true);
            }
            catch
            {
                try { System.IO.File.Delete(temporary); } catch { /* 临时文件清不掉不影响正确性 */ }
                throw;
            }
            _appended = 0;
            return rows.Count;
        }

        // ---- 可见性 ---------------------------------------------------------------------------------

        static string SeatLabel(double seat)
            => double.IsFinite(seat) && seat >= 0 && seat == Math.Floor(seat) ? "P" + ((int)seat + 1) : "P?";

        static Dictionary<string, object> VisiblePlayer(Dictionary<string, object> player, bool showNames, bool showPurchases)
        {
            double seat = AccountUtil.Num(player, "seat");
            var bonds = new List<object>();
            foreach (var item in AccountUtil.A(player.TryGetValue("bonds", out var raw) ? raw : null) ?? new List<object>())
            {
                var bond = AccountUtil.D(item);
                if (bond == null) continue;
                bonds.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["bondId"] = AccountUtil.S(bond, "bondId"),
                    ["name"] = AccountUtil.S(bond, "name"),
                    ["layers"] = AccountUtil.Num(bond, "layers"),
                    ["active"] = AccountUtil.IsTrue(bond, "active"),
                });
            }
            var stats = AccountUtil.D(player.TryGetValue("stats", out var rawStats) ? rawStats : null);
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seat"] = seat,
                ["name"] = showNames ? AccountUtil.S(player, "name") : SeatLabel(seat),
                ["nameHidden"] = !showNames,
                ["isBot"] = AccountUtil.IsTrue(player, "isBot"),
                ["victory"] = AccountUtil.IsTrue(player, "victory"),
                ["roundsPassed"] = AccountUtil.Num(player, "roundsPassed"),
                ["damageSharePct"] = AccountUtil.Num(player, "damageSharePct"),
                ["stats"] = stats ?? new Dictionary<string, object>(StringComparer.Ordinal),
                ["bonds"] = bonds,
                // 购卡明细只在本人那一档出现；其余档位给 null（**不是**空数组 —— 空数组会撒谎说「他没买过」）。
                ["purchases"] = showPurchases
                    ? (player.TryGetValue("purchases", out var rawPurchases) ? rawPurchases : new List<object>())
                    : null,
            };
        }

        /// <summary>把一条内部记录裁成某个可见档位的形状。</summary>
        static Dictionary<string, object> VisibleRecord(Dictionary<string, object> record, string viewerId, string audience)
        {
            if (record == null) return null;
            var players = AccountUtil.A(record.TryGetValue("players", out var raw) ? raw : null) ?? new List<object>();
            Dictionary<string, object> own = null;
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                if (player != null && viewerId != null && AccountUtil.S(player, "playerId") == viewerId) { own = player; break; }
            }
            string tier = own != null ? "owner" : audience;
            bool showNames = tier == "member" || tier == "owner";
            bool showPurchases = tier == "owner";

            var rows = new List<object>();
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                if (player != null) rows.Add(VisiblePlayer(player, showNames, showPurchases));
            }
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = AccountUtil.Num(record, "v"),
                ["id"] = AccountUtil.S(record, "id"),
                ["code"] = AccountUtil.S(record, "code"),
                ["matchNo"] = AccountUtil.Num(record, "matchNo"),
                ["finishedAt"] = AccountUtil.Num(record, "finishedAt"),
                ["mode"] = AccountUtil.S(record, "mode"),
                ["difficulty"] = AccountUtil.S(record, "difficulty"),
                ["victory"] = AccountUtil.IsTrue(record, "victory"),
                ["roundsPassed"] = AccountUtil.Num(record, "roundsPassed"),
                ["durationMs"] = AccountUtil.Num(record, "durationMs"),
                ["ownSeat"] = own != null ? AccountUtil.Num(own, "seat") : null,
                ["players"] = rows,
            };
        }

        /// <summary>某个 playerId 的最近一局（`records.mine` 走这条：请求者就是 playerId 的持有者 ⇒ OWNER）。</summary>
        public Dictionary<string, object> LatestPlayer(string playerId)
        {
            if (string.IsNullOrEmpty(playerId) || !_byPlayer.TryGetValue(playerId, out var record)) return null;
            return VisibleRecord(record, playerId, "owner");
        }

        /// <summary>房间的最近一局；HTTP 路由只发 `public`（它不知道请求者是不是房间成员）。</summary>
        public Dictionary<string, object> LatestRoom(string code, string audience = "public")
        {
            if (!IsCode(code) || !_byRoom.TryGetValue(code, out var record)) return null;
            return VisibleRecord(record, null, audience);
        }

        /// <summary>
        /// `matchRecords.js latestByAccount`：`/api/records/account/&lt;NAME&gt;` 的形状。
        /// 名字走账号库的**同一套键**（NFC 归一 + 小写、精确匹配）；不做前缀、模糊、正则。
        /// </summary>
        public Dictionary<string, object> LatestByAccount(AccountStore accounts, string name)
        {
            if (accounts == null || name == null || name.Trim().Length == 0) return null;
            var account = accounts.Get(name.Trim());
            if (account == null || string.IsNullOrEmpty(account.PlayerId)) return null;
            if (!_byPlayer.TryGetValue(account.PlayerId, out var record)) return null;
            return OwnAccountSummary(record, account.PlayerId);
        }

        /// <summary>
        /// **账号面**的形状（业主裁令）：只回**被查账号本人**那一行，绝不回同房其他人的昵称、也绝不回购卡明细。
        /// 拿账号名来查的调用方不是账号持有者，所以档位固定在「给自己看名字」，而且不给明细 ——
        /// 这个端点**比本人那一档更严**，而不是更松（本人拿完整明细走已认证的 `records.mine`）。
        /// </summary>
        static Dictionary<string, object> OwnAccountSummary(Dictionary<string, object> record, string playerId)
        {
            if (record == null) return null;
            var players = AccountUtil.A(record.TryGetValue("players", out var raw) ? raw : null) ?? new List<object>();
            Dictionary<string, object> own = null;
            foreach (var item in players)
            {
                var player = AccountUtil.D(item);
                if (player != null && AccountUtil.S(player, "playerId") == playerId) { own = player; break; }
            }
            if (own == null) return null;
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["v"] = AccountUtil.Num(record, "v"),
                ["code"] = AccountUtil.S(record, "code"),
                ["matchNo"] = AccountUtil.Num(record, "matchNo"),
                ["finishedAt"] = AccountUtil.Num(record, "finishedAt"),
                ["mode"] = AccountUtil.S(record, "mode"),
                ["difficulty"] = AccountUtil.S(record, "difficulty"),
                ["victory"] = AccountUtil.IsTrue(record, "victory"),
                ["roundsPassed"] = AccountUtil.Num(record, "roundsPassed"),
                ["durationMs"] = AccountUtil.Num(record, "durationMs"),
                ["ownSeat"] = AccountUtil.Num(own, "seat"),
                // 只有一行：被查账号自己（字段形状与房间面共用 `VisiblePlayer`）。
                ["players"] = new List<object> { VisiblePlayer(own, true, false) },
            };
        }

        static string NetString(Dictionary<string, object> source, string key)
            => source != null && source.TryGetValue(key, out var value) ? value as string : null;

        static string Truncate(string text, int max)
            => text != null && text.Length > max ? text.Substring(0, max) : text;
    }
}
