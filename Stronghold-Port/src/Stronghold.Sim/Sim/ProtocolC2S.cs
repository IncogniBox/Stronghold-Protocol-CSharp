// Stronghold.Sim / ProtocolC2S.cs
//
// 逐行移植自上游 0.4 的 shared/protocol.js **C2S 表与 validateC2S**：每条客户端→服务端消息的字段判据、`$optional`
// 与整体判据（`$check`）。形状层只回答「这条帧合不合法」，语义（归属、阶段、计数）在处理器。
//
// 常量取自 shared/constants.js：NAME_MAX_LEN / ROOM_CODE_LEN / MAX_SEATS / DIFFICULTIES / GEO / REHEARSAL_MAX_CANDIDATES /
// EMOTES；Forge 侧额外消息（records.mine / resource.* / g.dev / g.publicFull）保留在表尾，
// 基线与 0.4 对齐时它们不参与 meta 比较。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public sealed class C2SSpec
    {
        public Func<object, bool> Check;
        /// <summary>返回 null = 通过；否则是 validateC2S 原样返回的理由（0.4 的 p2p.signal 专判）。</summary>
        public Func<object, string> CheckMsg;
        public readonly List<string> Optional = new List<string>();
        public readonly List<KeyValuePair<string, Func<object, bool>>> Fields =
            new List<KeyValuePair<string, Func<object, bool>>>();
    }

    public static class ProtocolC2S
    {
        public const int NAME_MAX_LEN = 12;
        public const int ROOM_CODE_LEN = 4;
        public const int MAX_SEATS = 4;
        public const int BENCH_SIZE_MAX = 24;
        public const int REHEARSAL_MAX_CANDIDATES = 16;
        public const int DIY_SLOTS = 12;
        public const double MAX_SAFE_INTEGER = 9007199254740991;

        public static readonly List<string> DIFFICULTIES = new List<string> { "FUNNY", "NORMAL", "HARD", "ABYSS" };

        public static readonly List<string> EMOTES = new List<string>
        {
            "autochess_battle_happy", "autochess_battle_scared", "autochess_battle_sorry", "autochess_battle_thanks",
            "autochess_battle_thinking", "autochess_battle_nice_cooperate", "slug_autochess_battle_nice_work",
            "slug_autochess_battle_thanks", "slug_autochess_battle_sorry", "slug_autochess_battle_bye",
            "slug_autochess_battle_distrust", "slug_autochess_battle_very_soon", "autochess_battle_noproblem",
            "autochess_battle_respect", "autochess_battle_call", "autochess_battle_playingcool", "autochess_battle_sad",
            "autochess_battle_dying", "autochess_battle_fooldoctor_01", "autochess_battle_fooldoctor_02",
            "autochess_battle_fooldoctor_03", "autochess_battle_fooldoctor_04", "autochess_battle_fooldoctor_05",
            "autochess_battle_fooldoctor_06", "autochess_battle_foolamiya_01", "autochess_battle_foolamiya_02",
            "autochess_battle_foolamiya_03", "autochess_battle_foolamiya_04", "autochess_battle_foolamiya_05",
            "autochess_battle_foolamiya_06", "autochess_battle_foolwisdel_01", "autochess_battle_foolwisdel_02",
            "autochess_battle_foolwisdel_03", "autochess_battle_foolwisdel_04", "autochess_battle_foolwisdel_05",
            "autochess_battle_foolwisdel_06",
        };

        public static readonly List<string> S2C = new List<string>
        {
            "welcome", "ok", "error", "pong",
            "p2p.config", "p2p.signal", "p2p.frame",
            "room.state", "room.closed",
            "m.public", "m.private", "m.field", "m.toast", "m.ticker", "m.emote", "m.result",
            "m.layer", "m.unitStats", "m.peek",
            "b.start", "b.pool", "b.end",
            "b.rehearsal", "b.rehearsalCancel",
            "b.snap", "b.ev",
        };

        public static readonly Dictionary<string, object> EV = KitShared.M(
            "SPAWN", "spawn", "ATK", "atk", "DMG", "dmg", "HEAL", "heal", "SKILL", "skill", "ENGAGE", "engage", "DIE", "die",
            "LEAK", "leak", "STATUS", "status", "FX", "fx", "LAYER", "layer", "BOUNTY", "bounty", "DEPLOY", "deploy",
            "CAST", "cast", "RATE", "rate", "RESOURCE", "resource");

        // ---- 小判据 ----

        static bool IsInt(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d && d >= lo && d <= hi;
        static bool IsNum(object v, double lo = double.NegativeInfinity, double hi = double.PositiveInfinity)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && d >= lo && d <= hi;
        static bool IsStr(object v, double max = 64) => v is string s && s.Length <= max;
        static bool IsBool(object v) => v is bool;
        static bool IsId(object v) => v is string s && s.Length > 0 && s.Length <= 64 && ProtocolExtrasIdRe.IsMatch(s);
        static readonly Regex ProtocolExtrasIdRe = new Regex("^[A-Za-z0-9_\\-.:]+$", RegexOptions.CultureInvariant);
        static bool IsPlain(object v) => v is Dictionary<string, object>;
        static bool IsList(object v, double max, Func<object, bool> item)
            => v is List<object> l && l.Count <= max && l.All(item);
        static bool IsMap(object v, double max, Func<string, bool> key, Func<object, bool> val)
        {
            if (!IsPlain(v)) return false;
            var d = (Dictionary<string, object>)v;
            if (d.Count > max) return false;
            foreach (var kv in d) if (!key(kv.Key) || !val(kv.Value)) return false;
            return true;
        }
        static bool IsScalar(object v) => IsStr(v, 64) || IsNum(v) || IsBool(v);
        static bool Nullable(object v, Func<object, bool> check) => v == null || check(v);
        static bool Optional(object v, Func<object, bool> check) => v == null || check(v);

        static string JsTrim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && JsSpace(s[a])) a++;
            while (b > a && JsSpace(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        static bool JsSpace(char ch)
            => ch == ' ' || ch == '\t' || ch == '\n' || ch == '\v' || ch == '\f' || ch == '\r'
               || ch == '\u00A0' || ch == '\u1680' || (ch >= '\u2000' && ch <= '\u200A')
               || ch == '\u2028' || ch == '\u2029' || ch == '\u202F' || ch == '\u205F' || ch == '\u3000' || ch == '\uFEFF';

        static bool IsRoomCode(object v) => v is string s && s.Length <= ROOM_CODE_LEN + 2 && RoomCodeRe.IsMatch(s);
        static readonly Regex RoomCodeRe = new Regex("^[A-Za-z0-9]+$", RegexOptions.CultureInvariant);
        static readonly Regex VersionRe = new Regex("^[a-z0-9]{1,32}(?:@[A-Za-z0-9_]{1,16})?$", RegexOptions.CultureInvariant);
        static readonly Regex StageRe = new Regex("^[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);
        static readonly Regex Hex48 = new Regex("^[0-9a-f]{48}$", RegexOptions.CultureInvariant);
        static readonly Regex Hex12 = new Regex("^[0-9a-f]{12}$", RegexOptions.CultureInvariant);
        static readonly Regex Hex64 = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);

        static bool IsVersionId(object v)
            => v is string s && s.Length <= 40 && VersionRe.IsMatch(s);

        static bool IsPeerDescription(object v)
        {
            if (!(v is Dictionary<string, object> d)) return false;
            var type = Json.Get(d, "type") as string;
            return (type == "offer" || type == "answer") && IsStr(Json.Get(d, "sdp"), 16 * 1024);
        }

        static bool IsPeerCandidate(object v)
        {
            if (!(v is Dictionary<string, object> d)) return false;
            var mid = Json.Get(d, "sdpMid");
            var idx = Json.Get(d, "sdpMLineIndex");
            return IsStr(Json.Get(d, "candidate"), 2048)
                && (mid == null || IsStr(mid, 256))
                && (idx == null || IsInt(idx, 0, 65535));
        }

        static long JsonBytes(object v)
        {
            var s = RecordDiff.Stringify(v);
            return s.Length;
        }

        // ---- 表 ----

        static C2SSpec Spec(List<string> optional, Func<object, bool> check, params (string key, Func<object, bool> fn)[] fields)
        {
            var s = new C2SSpec { Check = check };
            if (optional != null) s.Optional.AddRange(optional);
            foreach (var f in fields) s.Fields.Add(new KeyValuePair<string, Func<object, bool>>(f.key, f.fn));
            return s;
        }

        public static readonly Dictionary<string, C2SSpec> C2S = BuildC2S();

        static Dictionary<string, C2SSpec> BuildC2S()
        {
            var d = new Dictionary<string, C2SSpec>(StringComparer.Ordinal);
            // session & lobby
            d["hello"] = Spec(new List<string> { "token", "version", "noReplace", "claimAt", "delta" }, null,
                ("name", v => v is string s && s.Length <= NAME_MAX_LEN && JsTrim(s).Length > 0),
                ("token", v => v == null || IsStr(v, 64)),
                ("version", v => v == null || IsInt(v, 0, 1e6)),
                ("noReplace", IsBool),
                ("claimAt", v => IsNum(v, 0, MAX_SAFE_INTEGER)),
                ("delta", v => v == null || IsInt(v, 0, 1e6)));
            d["ping"] = Spec(null, null, ("c", v => v is double x && !double.IsNaN(x) && !double.IsInfinity(x)));
            d["room.create"] = Spec(new List<string> { "test", "dev", "difficulty", "version", "soloUnlimited", "modeId", "plugins" }, null,
                ("mode", v => v is string m && (m == "solo" || m == "coop")),
                ("difficulty", v => v is string x && DIFFICULTIES.Contains(x)),
                ("test", v => v is bool b && b),
                // 「全量模拟」：只在测试模式开启的本机上接受（大厅另有一道同判据）。
                ("dev", v => v is bool d && d),
                ("version", v => v == null || IsVersionId(v)),
                ("soloUnlimited", IsBool),
                ("modeId", IsId),
                ("plugins", v => IsList(v, 32, IsPluginEntry)));
            d["room.join"] = Spec(new List<string> { "testAck" }, null,
                ("testAck", v => v is bool t && t),
                ("code", IsRoomCode));
            d["p2p.enable"] = Spec(null, null, ("enabled", IsBool));
            d["p2p.signal"] = Spec(new List<string> { "description", "candidate" }, null,
                ("epoch", IsId), ("to", IsId),
                ("description", IsPeerDescription), ("candidate", IsPeerCandidate));
            // 0.4：description 与 candidate 必须恰好给一个（先于 rid 判）。
            d["p2p.signal"].CheckMsg = m =>
                (m is Dictionary<string, object> md
                 && md.ContainsKey("description") == md.ContainsKey("candidate"))
                    ? "exactly one signal required" : null;
            d["p2p.ready"] = Spec(null, null,
                ("epoch", IsId), ("ready", IsBool), ("seq", v => IsInt(v, 0, MAX_SAFE_INTEGER)));
            d["room.leave"] = Spec(null, null);
            d["room.ready"] = Spec(null, null, ("ready", IsBool));
            d["room.setDifficulty"] = Spec(null, null, ("difficulty", v => v is string x && DIFFICULTIES.Contains(x)));
            d["room.setAiPicksLast"] = Spec(null, null, ("on", IsBool));
            d["room.setSoloUnlimited"] = Spec(null, null, ("on", IsBool));
            d["room.setAiTakeover"] = Spec(null, null, ("on", IsBool));
            d["room.aiRequest"] = Spec(null, null, ("botId", IsId));
            d["room.aiVote"] = Spec(null, null,
                ("voteId", v => v is string s && s.Length <= 16), ("approve", IsBool));
            d["room.addBot"] = Spec(null, null);
            d["room.removeBot"] = Spec(null, null, ("seat", v => IsInt(v, 0, MAX_SEATS - 1)));
            d["room.kick"] = Spec(null, null,
                ("seat", v => IsInt(v, 0, MAX_SEATS - 1)), ("playerId", IsId));
            d["room.start"] = Spec(null, null);
            d["room.rerollSetup"] = Spec(null, null, ("setupRevision", v => IsInt(v, 0, 2147483648.0)));
            d["room.cancelReroll"] = Spec(null, null, ("voteId", v => IsInt(v, 1, 2147483648.0)));
            d["room.proposeVersion"] = Spec(null, null, ("version", IsVersionId));
            d["room.versionVote"] = Spec(null, null,
                ("voteId", v => IsInt(v, 1, 2147483648.0)), ("agree", IsBool));
            d["room.cancelVersionVote"] = Spec(null, null, ("voteId", v => IsInt(v, 1, 2147483648.0)));
            d["room.loadout"] = Spec(new List<string> { "ops" }, null,
                ("entries", v => LoadoutModel.IsLoadoutEntries(v)), ("ops", v => LoadoutModel.IsLoadoutOps(v)));
            d["room.skins"] = Spec(null, null, ("skins", v => ProtocolExtras.IsSkinSelection(v)));
            d["room.card"] = Spec(null, null, ("charId", v => v is string s && (s.Length == 0 || ProtocolExtras.IsCharId(v))));
            d["room.ownership"] = Spec(null, null, ("notOwned", v => OwnershipModel.IsNotOwnedList(v)));
            d["room.diy"] = Spec(null, null, ("picks", v => UiDiyModel.IsDiyPicks(v)));
            d["room.spectate"] = Spec(new List<string> { "testAck" }, null,
                ("testAck", v => v is bool t && t), ("code", IsRoomCode));
            d["room.removeSpectator"] = Spec(null, null, ("playerId", IsId));
            d["room.setPlugins"] = Spec(null, null, ("plugins", v => IsList(v, 32, IsPluginEntry)));
            d["plugins.preview"] = Spec(new List<string> { "version", "plugins" }, null,
                ("version", v => v == null || IsVersionId(v)),
                ("plugins", v => IsList(v, 32, IsPluginEntry)));
            d["room.setMode"] = Spec(null, null, ("modeId", IsId));
            d["room.consent"] = Spec(null, null, ("cs", v => Identity.IsContentHash(v)), ("accept", IsBool));
            d["room.contentReady"] = Spec(new List<string> { "ok" }, null,
                ("cs", v => Identity.IsContentHash(v)), ("ok", IsBool));

            // match
            d["g.bondGroup"] = Spec(null, null,
                ("idx", v => IsInt(v, 0, 1)), ("setupRevision", v => IsInt(v, 0, 2147483648.0)));
            d["g.infoReady"] = Spec(new List<string> { "setupRevision" }, null,
                ("setupRevision", v => IsInt(v, 0, 2147483648.0)));
            d["g.rerollVote"] = Spec(null, null, ("voteId", v => IsInt(v, 1, 2147483648.0)), ("agree", IsBool));
            d["g.band"] = Spec(null, null, ("bandId", IsId));
            d["g.diyBring"] = Spec(null, null, ("slots", v => IsList(v, DIY_SLOTS, IsId)));
            // 规程 指令：空目标 / 一枚干员 uid / 一个商店位 / 一个地块
            d["g.command"] = Spec(null, null, ("effectId", IsId), ("target", v =>
            {
                if (!IsPlain(v)) return false;
                var t = (Dictionary<string, object>)v;
                if (t.Count == 0) return true;
                if (t.Count == 1)
                    return t.TryGetValue("uid", out var uid) ? IsInt(uid, 1, MAX_SAFE_INTEGER)
                        : t.TryGetValue("slot", out var slot) && IsInt(slot, 0, 15);
                return t.Count == 2 && t.TryGetValue("row", out var row) && t.TryGetValue("col", out var col)
                    && IsInt(row, 9, 12) && IsInt(col, 2, 10);
            }));
            d["g.commandChoice"] = Spec(null, null, ("choiceId", IsId), ("idx", v => IsInt(v, 0, 2)));
            d["g.bandSkip"] = Spec(null, null);
            d["g.bandFocus"] = Spec(new List<string> { "bandId" }, null, ("bandId", v => Nullable(v, IsId)));
            d["g.buy"] = Spec(null, null, ("slot", v => IsInt(v, 0, 15)));
            d["g.refresh"] = Spec(null, null);
            d["g.freeze"] = Spec(null, null);
            d["g.levelUp"] = Spec(null, null);
            d["g.sell"] = Spec(null, null, ("uid", v => IsInt(v, 1, 2147483648.0)));
            d["g.move"] = Spec(new List<string> { "dir" }, null,
                ("uid", v => IsInt(v, 1, 2147483648.0)), ("to", Target), ("dir", IsDir));
            d["g.equip"] = Spec(new List<string> { "replaceUid" }, null,
                ("itemUid", v => IsInt(v, 1, 2147483648.0)), ("targetUid", v => IsInt(v, 1, 2147483648.0)),
                ("replaceUid", v => Nullable(v, x => IsInt(x, 1, 2147483648.0))));
            d["g.art"] = Spec(new List<string> { "dir" }, null,
                ("itemUid", v => IsInt(v, 1, 2147483648.0)), ("row", v => IsInt(v, 0, Constants.ROWS - 1)),
                ("col", v => IsInt(v, 0, Constants.COLS - 1)), ("dir", IsDir));
            d["g.destroy"] = Spec(null, null, ("uid", v => IsInt(v, 1, 2147483648.0)));
            d["g.unequip"] = Spec(null, null, ("itemUid", v => IsInt(v, 1, 2147483648.0)));
            d["g.reward"] = Spec(null, null, ("idx", v => IsInt(v, 0, 5)));
            d["g.choice"] = Spec(new List<string> { "choiceId" }, null,
                ("idx", v => IsInt(v, 0, 5)), ("choiceId", IsId));
            d["g.offer"] = Spec(null, null,
                ("offerId", IsId), ("pluginId", IsId), ("seq", v => IsInt(v, 0, 1000000)),
                ("cardId", v => Optional(v, IsId)), ("idx", v => IsInt(v, 0, PluginLimits.PLUGIN_OFFER_SLOTS - 1)));
            d["g.offerRefresh"] = d["g.offer"];
            d["g.ready"] = Spec(null, null, ("ready", IsBool));
            d["g.emote"] = Spec(null, null, ("id", v => v is string s && EMOTES.Contains(s)));
            d["g.watch"] = Spec(new List<string> { "playerId" }, null,
                ("fieldId", v => IsStr(v, 32)), ("playerId", IsId));
            d["g.peek"] = Spec(null, null, ("open", IsBool));
            d["g.autoplay"] = Spec(null, null, ("on", IsBool));
            d["g.pause"] = Spec(null, null, ("on", IsBool));
            d["g.unitStats"] = Spec(new List<string> { "seq" }, null, ("seq", v => IsInt(v, 0, 2147483648.0)));
            d["g.leave"] = Spec(null, null);
            d["g.test"] = Spec(new List<string> { "args" }, null,
                ("cmd", v => TestMode.IsTestCommand(v)),
                ("args", v => v == null || (IsPlain(v) && ((Dictionary<string, object>)v).Count <= 8)));
            d["b.progress"] = Spec(
                new List<string> { "resolved", "leaks", "bossDmg", "by", "done", "left", "leaksBy", "ops" }, null,
                ("battleId", IsId), ("gt", v => IsNum(v, 0, 1e5)), ("killed", v => IsInt(v, 0, 1e5)),
                ("total", v => IsInt(v, 0, 1e5)), ("resolved", v => IsInt(v, 0, 1e5)),
                ("leaks", v => IsNum(v, 0, 1e6)), ("bossDmg", v => IsNum(v, 0, 1e13)),
                ("by", v => IsMap(v, 4, IsId, x => IsNum(x, 0, 1e13))), ("done", IsBool),
                ("left", v => IsMap(v, 4, IsId, x => IsInt(x, 0, 1e5))),
                ("leaksBy", v => IsMap(v, 4, IsId, x => IsNum(x, 0, 1e6))),
                ("ops", v => IsList(v, ProtocolExtras.LEADER_OPS_MAX, IsLeaderOp)));
            d["b.result"] = Spec(new List<string> { "cs" }, null,
                ("battleId", IsId), ("result", v => ProtocolExtras.IsBattleResult(v)), ("cs", v => Identity.IsContentHash(v)));
            d["b.rehearsalResult"] = Spec(new List<string> { "choice", "error" }, null,
                ("taskId", IsId), ("choice", v => v == null || IsInt(v, 0, REHEARSAL_MAX_CANDIDATES - 1)),
                ("error", v => v == null || (v is bool b && b)));
            d["state.resync"] = Spec(null, null);

            // ---- Forge 侧额外消息（不在 0.4 基线内；服务端仍需接受） ----
            d["records.mine"] = Spec(null, null);
            d["resource.challenge.request"] = Spec(null, null);
            d["resource.reset"] = Spec(null, null);
            d["resource.proof"] = Spec(null, null,
                ("nonce", v => v is string s && Hex48.IsMatch(s)),
                ("version", v => v is string s && Hex12.IsMatch(s)),
                ("proofs", v => v is List<object> l && l.Count == 3 && l.All(p => p is string s && Hex64.IsMatch(s))));
            d["g.publicFull"] = Spec(null, null);
            d["g.dev"] = Spec(new List<string>
                {
                    "action", "funds", "lp", "shopLevel", "chessSlots", "itemSlots", "layers", "count", "routeIndex",
                    "value", "bondId", "bandId", "itemId", "chessId", "enemyKey", "stageId", "bossId", "kind", "overrides",
                }, null,
                ("action", v => v == null || (v is string a && ProtocolExtras.DEV_ACTIONS.Contains(a))),
                ("funds", v => IsInt(v, -1000000, 1000000)),
                ("lp", v => IsInt(v, -1000, 1000)),
                ("shopLevel", v => IsInt(v, 1, 12)),
                ("chessSlots", v => IsInt(v, 0, 12)),
                ("itemSlots", v => IsInt(v, 0, 12)),
                ("layers", v => IsInt(v, 1, 999)),
                ("count", v => IsInt(v, 1, 100)),
                ("routeIndex", v => v == null || IsInt(v, 0, 7)),
                ("value", v => IsInt(v, -1000000, 1000000)),
                ("bondId", v => v == null || IsId(v)),
                ("bandId", v => v == null || IsId(v)),
                ("itemId", v => v == null || IsId(v)),
                ("chessId", v => v == null || IsId(v)),
                ("enemyKey", v => v == null || IsId(v)),
                ("stageId", v => v == null || IsId(v)),
                ("bossId", v => v == null || IsId(v)),
                ("kind", v => v == null || (v is string k && (k == "normal" || k == "boss"))),
                ("overrides", v => v == null || (IsPlain(v) && JsonBytes(v) <= 1024)));
            return d;
        }

        static object Prop(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v : null;
        static object Get(object o, string k) => o is Dictionary<string, object> d ? Json.Get(d, k) : null;

        static bool IsPluginEntry(object p)
        {
            if (!IsPlain(p)) return false;
            var d = (Dictionary<string, object>)p;
            if (!Manifests.IsPluginId(Json.Get(d, "id"))) return false;
            if (!d.ContainsKey("settings")) return true;
            return IsMap(Json.Get(d, "settings"), 32, k => IsStr(k, 32), IsScalar);
        }

        static bool IsDir(object v) => v is string s && (s == "UP" || s == "RIGHT" || s == "DOWN" || s == "LEFT");

        static bool Target(object v)
        {
            if (!(v is Dictionary<string, object> d)) return false;
            var area = Json.Get(d, "area");
            if (area is string a && a == "board")
                return IsInt(Json.Get(d, "row"), 0, Constants.ROWS - 1) && IsInt(Json.Get(d, "col"), 0, Constants.COLS - 1);
            if (area is string h && h == "hand") return IsInt(Json.Get(d, "idx"), 0, Geo.HAND_SIZE - 1);
            if (area is string t && t == "temp") return IsInt(Json.Get(d, "idx"), 0, Geo.TEMP_SIZE - 1);
            return false;
        }

        static bool IsLeaderOp(object v)
        {
            if (!(v is Dictionary<string, object> d) || d.Count != 5) return false;
            return IsInt(Json.Get(d, "uid"), 1, 2147483648.0) && IsId(Json.Get(d, "pid")) && IsId(Json.Get(d, "chess"))
                && IsInt(Json.Get(d, "tier"), 0, 10) && IsNum(Json.Get(d, "dmg"), 0, 1e13);
        }

        /// <summary>校验一条已解码的客户端消息：合法返回 null，否则一句短理由。</summary>
        public static string ValidateC2S(object msg)
        {
            if (!(msg is Dictionary<string, object> m)) return "not an object";
            var t = Json.Get(m, "t");
            if (!(t is string ts) || !C2S.TryGetValue(ts, out var spec))
            {
                var text = m.ContainsKey("t") ? JsStr(t) : "undefined";
                return "unknown type " + text.Substring(0, Math.Min(32, text.Length));
            }
            if (spec.CheckMsg != null)
            {
                var reason = spec.CheckMsg(m);
                if (reason != null) return reason;
            }
            if (m.TryGetValue("rid", out var rid) && rid != null && !IsInt(rid, 0, 2147483648.0)) return "bad rid";
            if (spec.Check != null) return spec.Check(m) ? null : "bad shape";
            foreach (var f in spec.Fields)
            {
                bool has = m.TryGetValue(f.Key, out var v);
                if (!has && spec.Optional.Contains(f.Key)) continue;
                if (!f.Value(has ? v : null)) return "bad field " + f.Key;
            }
            return null;
        }

        static string JsStr(object v) => v == null ? "null" : DataUtils.JsString(v);
    }
}
