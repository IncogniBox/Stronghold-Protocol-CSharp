using System.Text.RegularExpressions;
using Stronghold.Sim;

namespace Stronghold.Server
{
    /// <summary>
    /// `tools/assets/anim-roles.mjs resolveRoles`：从骨架的动画名解析出每个角色的片段（idle / deploy / attack /
    /// attackDown / skill / die / move / run / stun），形状与键顺序都和原版一致（锁里的 `anims` 逐字节对拍）。
    /// </summary>
    internal static class AnimRoles
    {
        static Dictionary<string, object> M(params object[] kv) => KitShared.M(kv);

        sealed class Finder
        {
            readonly HashSet<string> _exact;
            readonly Dictionary<string, string> _lower = new(StringComparer.Ordinal);
            public readonly List<string> Names;

            public Finder(List<string> names)
            {
                Names = names;
                _exact = new HashSet<string>(names, StringComparer.Ordinal);
                foreach (var n in names)
                {
                    string k = n.ToLowerInvariant();
                    if (!_lower.ContainsKey(k)) _lower[k] = n;
                }
            }

            public string Find(string name)
            {
                if (string.IsNullOrEmpty(name)) return null;
                if (_exact.Contains(name)) return name;
                return _lower.TryGetValue(name.ToLowerInvariant(), out var hit) ? hit : null;
            }
        }

        static readonly Regex DownRe = new("down", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static readonly Regex EdgeRe = new("_(begin|start|end)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        static bool IsDown(string n) => DownRe.IsMatch(n);
        static bool IsEdge(string n) => EdgeRe.IsMatch(n);

        static Dictionary<string, object> Clip(string begin, string loop, string end, string via = null)
        {
            var c = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["begin"] = begin,
                ["loop"] = loop,
                ["end"] = end,
            };
            if (!string.IsNullOrEmpty(via)) c["via"] = via;
            return c;
        }

        static string FirstLike(List<string> names, Regex re, Func<string, bool> ok)
        {
            var hits = names.Where(n => re.IsMatch(n) && (ok == null || ok(n))).ToList();
            if (hits.Count == 0) return null;
            hits.Sort(StringComparer.Ordinal);
            return hits[0];
        }

        static Dictionary<string, object> Triple(Finder find, string prefix)
        {
            string begin = find.Find(prefix + "_Begin") ?? find.Find(prefix + "_Start");
            string loop = find.Find(prefix + "_Loop") ?? find.Find(prefix);
            string end = find.Find(prefix + "_End");
            if (loop != null) return Clip(begin, loop, end);
            if (begin != null) return Clip(null, begin, end);
            return null;
        }

        sealed class Directional
        {
            public List<string> Names;
            public Func<string, string> Real;
        }

        static string RemoveFirst(string s, Regex re)
        {
            var m = re.Match(s);
            return m.Success ? s.Remove(m.Index, m.Length) : s;
        }

        static Directional DirectionalAliases(List<string> names)
        {
            var have = new HashSet<string>(names.Select(n => n.ToLowerInvariant()), StringComparer.Ordinal);
            var order = new List<string>();
            var alias = new Dictionary<string, (string Virtual, string Real)>(StringComparer.Ordinal);
            foreach (var dir in new[] { "Right", "Up" })
            {
                var re = new Regex("_" + dir + "(?=_|$)", RegexOptions.IgnoreCase);
                foreach (var n in names)
                {
                    if (IsDown(n) || !re.IsMatch(n)) continue;
                    string k = RemoveFirst(n, re);
                    string lk = k.ToLowerInvariant();
                    if (!have.Contains(lk) && !alias.ContainsKey(lk))
                    {
                        alias[lk] = (k, n);
                        order.Add(lk);
                    }
                }
            }
            var virtuals = order.Select(lk => alias[lk].Virtual).ToList();
            var all = new List<string>(names);
            all.AddRange(virtuals);
            return new Directional
            {
                Names = all,
                Real = name => name != null && alias.TryGetValue(name.ToLowerInvariant(), out var a) ? a.Real : name,
            };
        }

        static Func<string, string> FormFinder(Finder find, string idle)
        {
            if (string.IsNullOrEmpty(idle) || Regex.IsMatch(idle, "^idle$", RegexOptions.IgnoreCase)) return _ => null;
            var m = Regex.Match(idle, "^(.+)_idle$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string pre = m.Groups[1].Value;
                return b => find.Find(pre + "_" + b);
            }
            m = Regex.Match(idle, "^idle(_?)(.+)$", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string sep = m.Groups[1].Value, suf = m.Groups[2].Value;
                return b => find.Find(b + sep + suf);
            }
            return _ => null;
        }

        static string ResolveIdle(List<string> names, Finder find, Dictionary<string, double> durations)
        {
            string IdleLike(bool animated) => FirstLike(names, new Regex("(^|_)idle", RegexOptions.IgnoreCase), n =>
                !Regex.IsMatch(n, "skill|stun|down", RegexOptions.IgnoreCase)
                && (!animated || !(DurationOf(durations, n) <= 0)));
            return find.Find("Idle")
                ?? (durations != null ? IdleLike(true) : null)
                ?? IdleLike(false)
                ?? find.Find("Default")
                ?? FirstLike(names, new Regex("^default", RegexOptions.IgnoreCase), null)
                ?? (names.Count > 0 ? names[0] : null);
        }

        /// <summary>`Number(durations?.[n])`：缺键是 NaN，null 是 0。</summary>
        static double DurationOf(Dictionary<string, double> durations, string n)
        {
            if (durations == null) return double.NaN;
            return durations.TryGetValue(n, out var v) ? v : double.NaN;
        }

        static Dictionary<string, object> ResolveAttack(List<string> names, Finder find, Func<string, string> form, string idle)
        {
            string a = find.Find("Attack");
            if (a != null) return Clip(null, a, null);
            string begin = find.Find("Attack_Begin") ?? find.Find("Attack_Start");
            string end = find.Find("Attack_End");
            string loop = find.Find("Attack_Loop");
            if (loop != null) return Clip(begin, loop, end);
            string numbered = FirstLike(names, new Regex("^attack", RegexOptions.IgnoreCase), n => !IsDown(n) && !IsEdge(n));
            if (begin != null) return numbered != null ? Clip(begin, numbered, end, "attackAny") : Clip(null, begin, end);
            string c = find.Find("Combat");
            if (c != null) return Clip(null, c, null, "combat");
            string fa = form("Attack") ?? form("Combat");
            if (fa != null) return Clip(null, fa, null, "attackAny");
            string any = numbered ?? FirstLike(names, new Regex("(^|_)attack", RegexOptions.IgnoreCase),
                n => !IsDown(n) && !IsEdge(n) && !Regex.IsMatch(n, "skill", RegexOptions.IgnoreCase));
            if (any != null) return Clip(null, any, null, "attackAny");
            string s = find.Find("Skill_1_Loop") ?? find.Find("Skill1_Loop") ?? find.Find("Skill_Loop")
                ?? FirstLike(names, new Regex("^skill.*attack", RegexOptions.IgnoreCase), n => !IsDown(n) && !IsEdge(n))
                ?? FirstLike(names, new Regex("^skill.*_loop$", RegexOptions.IgnoreCase), n => !IsDown(n));
            if (s != null) return Clip(null, s, null, "skill");
            return idle != null ? Clip(null, idle, null, "idle") : null;
        }

        static Dictionary<string, object> ResolveAttackDown(List<string> names, Finder find)
        {
            string a = find.Find("Attack_Down");
            if (a != null) return Clip(null, a, null);
            var t = Triple(find, "Attack_Down");
            if (t != null) return t;
            string c = find.Find("Combat_Down");
            if (c != null) return Clip(null, c, null, "combat");
            string any = FirstLike(names, new Regex("^attack.*down", RegexOptions.IgnoreCase), n => !IsEdge(n));
            return any != null ? Clip(null, any, null, "attackAny") : null;
        }

        /// <summary>`skillFamily`：一个前缀的片段（带 idle），或 null。</summary>
        static Dictionary<string, object> SkillFamily(List<string> names, Finder find, string prefix, bool numbered)
        {
            string begin = find.Find(prefix + "_Begin") ?? find.Find(prefix + "_Start");
            string end = find.Find(prefix + "_End");
            string idle = find.Find(prefix + "_Idle");
            string attack = find.Find(prefix + "_Attack")
                ?? FirstLike(names, new Regex("^" + Regex.Escape(prefix) + "_Attack", RegexOptions.IgnoreCase),
                    n => !IsDown(n) && !IsEdge(n));
            string single = find.Find(prefix);
            string variant = numbered
                ? FirstLike(names, new Regex("^" + Regex.Escape(prefix) + "_", RegexOptions.IgnoreCase),
                    n => !IsDown(n) && !IsEdge(n) && !Regex.IsMatch(n, "_idle$", RegexOptions.IgnoreCase))
                : null;
            string loop = find.Find(prefix + "_Loop") ?? attack ?? single ?? variant ?? idle ?? begin;
            if (loop == null) return null;
            var c = Clip(loop == begin ? null : begin, loop, loop == end ? null : end);
            c["idle"] = idle;
            return c;
        }

        static Dictionary<string, object> ResolveSkill(List<string> names, Finder find, int index, Dictionary<string, object> attack)
        {
            int n = index + 1;
            string pad = n.ToString("D2");
            var prefixes = new[] { "Skill_" + n, "Skill" + n, "Skill_" + pad, "Skill" };
            foreach (var p in prefixes)
            {
                var c = SkillFamily(names, find, p, p != "Skill");
                if (c != null)
                {
                    var rest = new Dictionary<string, object>(StringComparer.Ordinal);
                    foreach (var kv in c) if (kv.Key != "idle") rest[kv.Key] = kv.Value;
                    rest["index"] = (double)index;
                    rest["idle"] = c["idle"];
                    return rest;
                }
            }
            var dir = DirectionalAliases(names);
            if (dir.Names.Count > names.Count)
            {
                var findDir = new Finder(dir.Names);
                foreach (var p in prefixes)
                {
                    var c = SkillFamily(dir.Names, findDir, p, p != "Skill");
                    if (c == null) continue;
                    return M("begin", dir.Real(c["begin"] as string), "loop", dir.Real(c["loop"] as string),
                        "end", dir.Real(c["end"] as string), "index", (double)index, "idle", dir.Real(c["idle"] as string));
                }
            }
            if (attack != null)
            {
                var copy = new Dictionary<string, object>(attack, StringComparer.Ordinal);
                copy["via"] = "attack";
                copy["index"] = (double)index;
                copy["idle"] = null;
                return copy;
            }
            return null;
        }

        static Dictionary<string, object> ResolveMove(List<string> names, Finder find, Func<string, string> form)
        {
            var t = Triple(find, "Move");
            if (t != null) return t;
            string m = find.Find("Move") ?? form("Move");
            if (m != null) return Clip(null, m, null);
            var r = Triple(find, "Run");
            if (r != null) return r;
            string run = find.Find("Run") ?? form("Run");
            if (run != null) return Clip(null, run, null);
            string any = FirstLike(names, new Regex("^move", RegexOptions.IgnoreCase), n => !IsEdge(n))
                ?? FirstLike(names, new Regex("(^|_)move", RegexOptions.IgnoreCase), n => !IsEdge(n));
            return any != null ? Clip(null, any, null) : null;
        }

        static Dictionary<string, object> ResolveRun(Finder find, Func<string, string> form)
        {
            var t = Triple(find, "Run");
            if (t != null) return t;
            string r = find.Find("Run") ?? form("Run");
            return r != null ? Clip(null, r, null) : null;
        }

        static Dictionary<string, object> ResolveStun(Finder find)
        {
            string stun = find.Find("Stun") ?? find.Find("Stun_1") ?? find.Find("Dizzy_Loop");
            string begin = find.Find("Stun_Begin") ?? find.Find("Dizzy_Begin");
            if (stun != null) return Clip(begin, stun, find.Find("Stun_End") ?? find.Find("Dizzy_End"));
            if (begin != null) return Clip(null, begin, null);
            return null;
        }

        static string ResolveDie(List<string> names, Finder find, Func<string, string> form)
        {
            return find.Find("Die") ?? form("Die")
                ?? FirstLike(names, new Regex("^die", RegexOptions.IgnoreCase), null)
                ?? FirstLike(names, new Regex("_die$", RegexOptions.IgnoreCase), n => !Regex.IsMatch(n, "stun", RegexOptions.IgnoreCase));
        }

        /// <summary>`resolveRoles(animationNames, { skillIndices, numberedSkills, durations })`。</summary>
        public static Dictionary<string, object> Resolve(List<string> animationNames, IEnumerable<int> skillIndices,
            bool numberedSkills, Dictionary<string, double> durations)
        {
            var names = (animationNames ?? new List<string>()).Where(n => !string.IsNullOrEmpty(n)).ToList();
            var find = new Finder(names);
            string idle = ResolveIdle(names, find, durations);
            var form = FormFinder(find, idle);
            string deploy = find.Find("Start") ?? form("Start") ?? idle;
            var attack = ResolveAttack(names, find, form, idle);
            var attackDown = ResolveAttackDown(names, find);

            var indices = new List<int>();
            var given = (skillIndices ?? new[] { 0 }).Where(i => i >= 0 && i < 10).ToList();
            if (given.Count == 0) given.Add(0);
            foreach (var i in given) if (!indices.Contains(i)) indices.Add(i);
            if (numberedSkills)
            {
                var found = new SortedSet<int>();
                foreach (var n in names)
                {
                    var m = Regex.Match(n, "^Skill_?0*(\\d+)(?:$|_)", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    if (!int.TryParse(m.Groups[1].Value, out int v)) continue;
                    if (v >= 1 && v <= 10) found.Add(v - 1);
                }
                foreach (var i in found) if (!indices.Contains(i)) indices.Add(i);
            }
            var skills = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var i in indices)
            {
                var s = ResolveSkill(names, find, i, attack);
                if (s != null) skills[i.ToString()] = s;
            }
            var roles = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["idle"] = idle,
                ["deploy"] = deploy,
                ["attack"] = attack,
                ["attackDown"] = attackDown,
                ["skill"] = skills.TryGetValue(indices[0].ToString(), out var primary) ? primary : null,
                ["die"] = ResolveDie(names, find, form),
                ["move"] = ResolveMove(names, find, form),
                ["stun"] = ResolveStun(find),
            };
            var run = ResolveRun(find, form);
            if (run != null) roles["run"] = run;
            if (indices.Count > 1) roles["skills"] = skills;
            return roles;
        }
    }
}
