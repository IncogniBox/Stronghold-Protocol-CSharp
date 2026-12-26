// Stronghold.Sim / Match/BotStrategies.cs
//
// 逐行移植自上游 0.4 `server/match/botStrategyContract.js` / `botStrategies.js` / `llmGate.js`（release 侧）：
// 机器人策略是一组钩子（pickBand / pickCard / prepBegin / prepEnd）；默认 legacy，内置 `ioleta` 用伊奥莱塔采购策略。
// 发行包没有 externalAI（llmGate 的 release 闸门），`external` 一律映射回 legacy。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public delegate string BotPickBandFn(IMatchBotPickHost m, MatchPlayerState ps);
    public delegate object BotPickCardFn(IMatchBotCardHost m, MatchPlayerState ps,
        List<Dictionary<string, object>> cards, List<int> indices);
    public delegate object BotPrepBeginFn(MatchBot.IMatchBotPrepHost m, MatchPlayerState ps, bool delegateRehearsal);
    public delegate void BotPrepEndFn(MatchBot.IMatchBotPrepHost m, MatchPlayerState ps, object job);

    /// <summary>`BotStrategy`：一组不可变的机器人钩子。</summary>
    public sealed class BotStrategy
    {
        public string id;
        public BotPickBandFn PickBand;
        public BotPickCardFn PickCard;
        public BotPrepBeginFn PrepBegin;
        public BotPrepEndFn PrepEnd;
    }

    public static class BotStrategies
    {
        static readonly Regex ID_RE = new Regex("^[a-z][a-z0-9-]*$", RegexOptions.Compiled);

        /// <summary>`LEGACY_BOT`：沿用 bot.js 的既有实现。</summary>
        public static readonly BotStrategy Legacy = new BotStrategy
        {
            id = "legacy",
            PickBand = (m, ps) => MatchBot.PickBand(m, ps),
            PickCard = (m, ps, cards, indices) => MatchBot.BotPickCard(m, ps, cards, indices),
            PrepBegin = (m, ps, delegated) => MatchBot.BotPrepBegin(m, ps, delegated),
            PrepEnd = (m, ps, job) => MatchBot.BotPrepEnd(m, ps, job),
        };

        /// <summary>`IOLETA_BOT`：优先拿 band_ioleta，并用伊奥莱塔采购策略跑备战。</summary>
        public static readonly BotStrategy Ioleta = new BotStrategy
        {
            id = "ioleta",
            PickBand = (m, ps) =>
            {
                const string id = "band_ioleta";
                var gd = m.Gd;
                if (gd.BandIds().Contains(id) && !m.BandTaken(id, ps.playerId)
                    && !gd.BandBondIds(id).Any(b => gd.ModeInactiveBonds.Contains(b))) return id;
                return MatchBot.PickBand(m, ps);
            },
            PickCard = (m, ps, cards, indices) => MatchBot.BotPickCard(m, ps, cards, indices),
            PrepBegin = (m, ps, delegated) =>
            {
                if (ps.bandId != "band_ioleta") return MatchBot.BotPrepBegin(m, ps, delegated);
                if (!ps.alive || ps.ready) return null;
                BotIoletaPolicy.RefreshIoletaPlan(m, ps);
                return MatchBot.BotPrepBegin(m, ps, delegated, BotIoletaPolicy.Instance);
            },
            PrepEnd = (m, ps, job) => MatchBot.BotPrepEnd(m, ps, job),
        };

        /// <summary>`ADAPTIVE_BOT`：legacy 采购 + 自适应布阵候选。</summary>
        public static readonly BotStrategy Adaptive = new BotStrategy
        {
            id = "adaptive",
            PickBand = (m, ps) => MatchBot.PickBand(m, ps),
            PickCard = (m, ps, cards, indices) => MatchBot.BotPickCard(m, ps, cards, indices),
            PrepBegin = (m, ps, delegated) => MatchBot.BotPrepBegin(m, ps, delegated, null, true),
            PrepEnd = (m, ps, job) => MatchBot.BotPrepEnd(m, ps, job),
        };

        /// <summary>`IOLETA_ADAPTIVE_BOT`：伊奥莱塔采购 + 自适应布阵候选。</summary>
        public static readonly BotStrategy IoletaAdaptive = new BotStrategy
        {
            id = "ioleta-adaptive",
            PickBand = Ioleta.PickBand,
            PickCard = (m, ps, cards, indices) => MatchBot.BotPickCard(m, ps, cards, indices),
            PrepBegin = (m, ps, delegated) =>
            {
                if (ps.bandId != "band_ioleta") return MatchBot.BotPrepBegin(m, ps, delegated, null, true);
                if (!ps.alive || ps.ready) return null;
                BotIoletaPolicy.RefreshIoletaPlan(m, ps);
                return MatchBot.BotPrepBegin(m, ps, delegated, BotIoletaPolicy.Instance, true);
            },
            PrepEnd = (m, ps, job) => MatchBot.BotPrepEnd(m, ps, job),
        };

        /// <summary>`EXTERNAL_BOT`：external 宿主策略（钩子全部继承 legacy；decide 由 externalAI 宿主接管）。</summary>
        public static readonly BotStrategy External = new BotStrategy
        {
            id = "external",
            PickBand = Legacy.PickBand,
            PickCard = Legacy.PickCard,
            PrepBegin = Legacy.PrepBegin,
            PrepEnd = Legacy.PrepEnd,
        };

        /// <summary>`BOT_STRATEGIES`（开发检出：external 已注册，顺序 legacy → external → 其余）。</summary>
        public static readonly Dictionary<string, BotStrategy> Registry =
            new Dictionary<string, BotStrategy>(StringComparer.Ordinal)
            {
                ["legacy"] = Legacy,
                ["external"] = External,
                ["ioleta"] = Ioleta,
                ["adaptive"] = Adaptive,
                ["ioleta-adaptive"] = IoletaAdaptive,
            };

        /// <summary>`llmIntegrationEnabledNow`（开发检出存在 externalAI.js ⇒ true）。</summary>
        public static bool LlmIntegrationEnabledNow => true;

        /// <summary>`getBotStrategy(selection)`：空 = legacy；`external` 在 release 映射回 legacy。</summary>
        public static BotStrategy GetBotStrategy(object selection, Dictionary<string, BotStrategy> registry = null)
        {
            registry = registry ?? Registry;
            string id = selection as string;
            if (id == null)
            {
                if (selection == null) id = "legacy";
                else throw new Exception("Unknown bot strategy: " + JsString(selection));
            }
            if (id.Length == 0) id = "legacy";
            if (id == "external" && !LlmIntegrationEnabledNow) id = "legacy";
            if (!registry.TryGetValue(id, out var strategy))
                throw new Exception("Unknown bot strategy: " + id + "; available: " + string.Join(", ", registry.Keys));
            return strategy;
        }

        /// <summary>`getBotStrategySeats(selection)`：`seat:id,…` 或 `{ seat: id }`；最多 4 个座位。</summary>
        public static Dictionary<int, BotStrategy> GetBotStrategySeats(object selection,
            Dictionary<string, BotStrategy> registry = null)
        {
            var outp = new Dictionary<int, BotStrategy>();
            if (selection == null || (selection is string s0 && s0.Length == 0)) return outp;
            var entries = new List<KeyValuePair<string, object>>();
            if (selection is string text)
            {
                foreach (var part in text.Split(','))
                {
                    int at = part.IndexOf(':');
                    if (at < 0) throw new Exception("Bot strategy seats: expected seat:id, got \"" + part.Trim() + "\"");
                    entries.Add(new KeyValuePair<string, object>(part.Substring(0, at).Trim(), part.Substring(at + 1).Trim()));
                }
            }
            else if (selection is Dictionary<string, object> map)
            {
                foreach (var kv in map) entries.Add(kv);
            }
            else throw new Exception("Bot strategy seats: a seat:id list or a { seat: id } object is required");
            if (entries.Count > 4) throw new Exception("Bot strategy seats: at most 4 seats");
            foreach (var e in entries)
            {
                if (!Regex.IsMatch(e.Key, "^[0-3]$"))
                    throw new Exception("Bot strategy seats: seat must be 0..3, got \"" + e.Key + "\"");
                int seat = int.Parse(e.Key);
                if (outp.ContainsKey(seat)) throw new Exception("Bot strategy seats: seat " + seat + " is listed twice");
                if (e.Value == null || (e.Value is string sv && sv.Length == 0))
                    throw new Exception("Bot strategy seats: seat " + seat + " needs a strategy id");
                try { outp[seat] = GetBotStrategy(e.Value, registry); }
                catch (Exception cause)
                {
                    throw new Exception("Bot strategy seats: seat " + seat + ": " + cause.Message);
                }
            }
            return outp;
        }

        /// <summary>`releaseIgnoresExternalAi(env)`：发行包若被给了 external / LLM 设置，需提示忽略。</summary>
        public static bool ReleaseIgnoresExternalAi(Func<string, string> env)
        {
            if (LlmIntegrationEnabledNow) return false;
            var seats = (env("SP_BOT_STRATEGY_SEATS") ?? "").Split(',')
                .Select(part => part.Substring(part.IndexOf(':') + 1).Trim());
            if (env("SP_BOT_STRATEGY") == "external" || seats.Contains("external")) return true;
            return env("SP_EXTERNAL_AI_ENABLED") != null || env("SP_LLM_ENABLED") != null;
        }

        static string JsString(object v)
        {
            if (v is string s) return s;
            if (v is double d) return GameLogicShared.JsNum(d);
            return v == null ? "null" : v.ToString();
        }
    }
}
