// Stronghold.Sim / Draft.cs
//
// 逐行移植自 public/js/ui/gameLogic/draft.js 的 normalizeDraft / normalizeSp / normalizePersonalChoice：
// 机变与联军选秀公共态的归一化（顺序、当前回合玩家、谁选了哪一项 / 拿了哪张牌、剩余跳过次数），
// 以及只适配收件人当前 PREP 的私密选择（重构决策 / 教鞭 · 战术特训，名字经 shared/i18n.js 的 t()）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class SpCard
    {
        public Dictionary<string, object> rec;   // 卡记录（字符串 id → { id }）
        public double idx;
        public string takenBy;
    }

    public sealed class SpState
    {
        public string family, name, desc;
        public bool untimed;
        public List<SpCard> cards = new List<SpCard>();
        public List<string> order = new List<string>();
        public string turnPid;
        public List<KeyValuePair<string, double>> pickOf = new List<KeyValuePair<string, double>>();
        public List<KeyValuePair<double, string>> takenBy = new List<KeyValuePair<double, string>>();
        public double pickedCount;
        /// <summary>normalizePersonalChoice 额外附带的私密选择 id（公共态里恒为 null）。</summary>
        public object id;
    }

    public static class Draft
    {
        static object Get(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) ? v : null;

        static bool IsObj(object v) => v is Dictionary<string, object> || v is List<object>;

        static bool IsInt(object v)
            => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) && Math.Floor(d) == d;

        static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool b) return b;
            if (v is double d) return d != 0 && !double.IsNaN(d);
            if (v is string s) return s.Length > 0;
            return true;
        }

        static double Num(object v)
        {
            switch (v)
            {
                case null: return 0;
                case bool b: return b ? 1 : 0;
                case double d: return d;
                case string s:
                    return double.TryParse(s.Trim(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var p) ? p
                        : (s.Trim().Length == 0 ? 0 : double.NaN);
                default: return double.NaN;
            }
        }

        /// <summary>机变选牌的公共态；sp 非对象 → null。</summary>
        public static SpState NormalizeSp(object spRaw, List<object> players = null)
        {
            if (!(spRaw is Dictionary<string, object> sp)) return null;
            var outp = new SpState();
            var ids = new List<string>();
            foreach (var p in players ?? new List<object>())
                if (p is Dictionary<string, object> pd && Get(pd, "playerId") is string pid) ids.Add(pid);

            var orderRaw = Get(sp, "order") as List<object>;
            if (orderRaw != null && orderRaw.Count > 0)
            {
                foreach (var x in orderRaw) if (x is string s) outp.order.Add(s);
            }
            else outp.order.AddRange(ids);

            foreach (var cRaw in Get(sp, "cards") as List<object> ?? new List<object>())
            {
                Dictionary<string, object> card;
                if (cRaw is string cs) card = new Dictionary<string, object>(StringComparer.Ordinal) { ["id"] = cs };
                else if (IsObj(cRaw)) card = new Dictionary<string, object>(cRaw as Dictionary<string, object> ?? new Dictionary<string, object>(), StringComparer.Ordinal);
                else card = new Dictionary<string, object>(StringComparer.Ordinal);
                outp.cards.Add(new SpCard
                {
                    rec = card, idx = outp.cards.Count,
                    takenBy = Get(card, "takenBy") is string tb ? tb : null,
                });
            }

            var takenIdx = new Dictionary<double, string>();
            var pickOfIdx = new Dictionary<string, double>();
            void Add(string pid, double idx)
            {
                if (pid == null || !IsInt(idx) || idx < 0 || idx >= outp.cards.Count) return;
                takenIdx[idx] = pid;
                pickOfIdx[pid] = idx;
            }

            var src = Get(sp, "picks");
            if (src is List<object> pickList)
            {
                for (int i = 0; i < pickList.Count; i++)
                {
                    var v = pickList[i];
                    if (v is Dictionary<string, object> vd) Add(Get(vd, "playerId") as string, Num(Get(vd, "idx")));
                    else if (IsInt(v) && i < outp.order.Count) Add(outp.order[i], (double)v);
                }
            }
            else if (src is Dictionary<string, object> pickDict)
                foreach (var kv in pickDict) Add(kv.Key, Num(kv.Value));
            if (Get(sp, "taken") is Dictionary<string, object> takenDict)
                foreach (var kv in takenDict) Add(kv.Value as string, Num(kv.Key));
            foreach (var card in outp.cards)
                if (Truthy(card.takenBy)) Add(card.takenBy, card.idx);
            foreach (var card in outp.cards)
                card.takenBy = takenIdx.TryGetValue(card.idx, out var tb2) ? tb2 : null;

            if (Get(sp, "turn") is string turnS) outp.turnPid = turnS;
            else if (IsInt(Get(sp, "turn")) && (double)Get(sp, "turn") >= 0
                     && (double)Get(sp, "turn") < outp.order.Count)
                outp.turnPid = outp.order[(int)(double)Get(sp, "turn")];

            outp.family = Get(sp, "family") is string f ? f : null;
            outp.name = Get(sp, "name") is string nm && nm.Length > 0 ? nm : null;
            outp.desc = Get(sp, "desc") is string de && de.Length > 0 ? de : null;
            outp.untimed = Truthy(Get(sp, "untimed"));
            outp.pickOf = pickOfIdx.Select(kv => new KeyValuePair<string, double>(kv.Key, kv.Value)).ToList();
            outp.takenBy = takenIdx.Select(kv => new KeyValuePair<double, string>(kv.Key, kv.Value)).ToList();
            outp.pickedCount = pickOfIdx.Count;
            return outp;
        }

        /// <summary>JS 的 `===`：同类型同值；缺失与 null 都算相等（端口分不出 undefined）。</summary>
        static bool StrictEq(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is double da && b is double db) return da == db;
            if (a is string sa && b is string sb) return string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is bool ba && b is bool bb) return ba == bb;
            return false;
        }

        /// <summary>
        /// 只适配收件人当前 PREP 的私密选择（赏金「教鞭 · 战术特训」）。
        /// </summary>
        public static SpState NormalizePersonalChoice(Dictionary<string, object> pub, Dictionary<string, object> priv,
            string myId)
        {
            object choiceRaw = Get(priv, "personalChoice");
            if (Get(pub, "phase") as string != Phase.PREP || priv == null
                || !(Get(priv, "playerId") is string pid) || pid != myId
                || Equals(Get(priv, "alive"), false) || !Truthy(choiceRaw)
                || !StrictEq(Get(choiceRaw as Dictionary<string, object>, "round"), Get(pub, "round")))
                return null;

            var choice = (Dictionary<string, object>)choiceRaw;
            var sp = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["family"] = "bounty",
                ["name"] = I18n.T("教鞭 · 战术特训"),
                ["desc"] = I18n.T("请选择一项战术特训"),
                ["cards"] = Get(choice, "cards"),
                ["turn"] = myId,
                ["order"] = new List<object> { myId },
                ["picks"] = new Dictionary<string, object>(StringComparer.Ordinal),
            };
            var outp = NormalizeSp(sp);
            outp.id = Get(choice, "id");
            return outp;
        }

        /// <summary>机变 / 联军选秀的公共态（`m.public.draft`）；容错索引 / playerId 回合与对象 / 数组 picks。</summary>
        public static DraftState NormalizeDraft(object draftRaw, List<object> players = null)
        {
            var draft = draftRaw as Dictionary<string, object>;
            var outp = new DraftState();
            var ids = new List<string>();
            foreach (var p in players ?? new List<object>())
                if (p is Dictionary<string, object> pd && Get(pd, "playerId") is string pid) ids.Add(pid);

            var orderRaw = Get(draft, "order") as List<object>;
            if (orderRaw != null && orderRaw.Count > 0)
            {
                foreach (var x in orderRaw) if (x is string s) outp.order.Add(s);
            }
            else outp.order.AddRange(ids);

            object turnRaw = Get(draft, "turn");
            if (turnRaw is string turnS) outp.turnPid = turnS;
            else if (IsInt(turnRaw) && (double)turnRaw >= 0 && (double)turnRaw < outp.order.Count)
                outp.turnPid = outp.order[(int)(double)turnRaw];

            var pickMap = new Dictionary<string, string>(StringComparer.Ordinal);
            void SetPick(string pid, string bandId)
            {
                if (pid == null) return;
                if (!pickMap.ContainsKey(pid)) outp.pickKeys.Add(pid);
                pickMap[pid] = bandId;
            }
            var src = Get(draft, "picks");
            if (src is List<object> pickList)
            {
                for (int i = 0; i < pickList.Count; i++)
                {
                    var v = pickList[i];
                    if (v is string vs)
                    {
                        if (i < outp.order.Count && outp.order[i].Length > 0) SetPick(outp.order[i], vs);
                    }
                    else if (v is Dictionary<string, object> vd)
                    {
                        if (Get(vd, "playerId") is string pid2 && Get(vd, "bandId") is string bid)
                            SetPick(pid2, bid);
                    }
                }
            }
            else if (src is Dictionary<string, object> pickDict)
            {
                foreach (var kv in pickDict)
                    if (kv.Value is string b && b.Length > 0) SetPick(kv.Key, b);
            }
            foreach (var k in outp.pickKeys)
                outp.picks.Add(new KeyValuePair<string, string>(k, pickMap[k]));

            object sk = Get(draft, "skipsLeft");
            if (sk == null) sk = Get(draft, "skips");
            if (sk is Dictionary<string, object> skDict)
                foreach (var kv in skDict)
                    if (kv.Value is double d && !double.IsNaN(d) && !double.IsInfinity(d))
                        outp.skipsLeft.Add(new KeyValuePair<string, double>(kv.Key, d));

            outp.done = outp.order.Count > 0 && outp.order.TrueForAll(pickMap.ContainsKey);
            return outp;
        }
    }

    /// <summary>`normalizeDraft` 的结果（picks / skipsLeft 保持插入顺序，和 JS 的 Map 一致）。</summary>
    public sealed class DraftState
    {
        public List<string> order = new List<string>();
        public string turnPid;
        public readonly List<string> pickKeys = new List<string>();
        public readonly List<KeyValuePair<string, string>> picks = new List<KeyValuePair<string, string>>();
        public readonly List<KeyValuePair<string, double>> skipsLeft = new List<KeyValuePair<string, double>>();
        public bool done;
    }
}
