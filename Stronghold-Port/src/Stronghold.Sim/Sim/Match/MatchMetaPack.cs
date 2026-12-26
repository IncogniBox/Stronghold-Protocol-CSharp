// Stronghold.Sim / Match/MatchMetaPack.cs
//
// 逐行移植自原工程 server/match/effectsMeta.js 的**注册表核心**（HOOKS / GARRISON_HOOK / MetaRegistry）
// 与 server/match/metaPack.js 的**声明门**（metaSourceIssues / keyDeclared / MetaRefused /
// GuardedMetaRegistry / buildRoomRegistry）。
//
// 装配所需的「动态 import」与内容层的 createRegistry(registerBuiltins / registerAllMeta) 属于启动管线，端口侧
// 由宿主装配（本文件只保留纯判据与注册表结构）。JS 的 MetaRegistry 在这里叫 `MatchMetaRegistry`，以避开
// sim 侧内容模块已有的轻量 `MetaRegistry`。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    /// <summary>`MetaRegistry.register` 的键格式错误（JS 的 TypeError）。</summary>
    public sealed class MetaTypeError : Exception
    {
        public MetaTypeError(string message) : base(message) { }
    }

    /// <summary>受限注册表拒绝一次注册（带错误码，装配层点名而不是打堆栈）。</summary>
    public sealed class MetaRefused : Exception
    {
        public string Code { get; }
        public MetaRefused(string code, string message) : base(message) { Code = code; }
    }

    /// <summary>对局元处理器注册表（effectsMeta.js 的 MetaRegistry）。</summary>
    public sealed class MatchMetaRegistry
    {
        /// <summary>处理器对象按**引用**做键（原版用 Map 的同一身份；netstandard2.1 没有现成的引用比较器）。</summary>
        sealed class RefKey : IEqualityComparer<object>
        {
            public static readonly RefKey Instance = new RefKey();
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o)
                => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        public static readonly string[] HOOKS =
        {
            "onRoundStart", "onIncome", "onPrepStart", "onPrepEnd", "onGain", "onSold", "onRefresh",
            "onPrice", "onBuy", "onSpend", "onMerge", "onLevelUp", "onBattleStart", "onBattleResult", "onChoicePick",
            "onEquip", "onArt", "onDestroy", "onLayers", "onActiveBonds",
        };
        /// <summary>处理器对象可以携带的非钩子成员。</summary>
        public static readonly HashSet<string> HANDLER_EXTRAS = new HashSet<string>(StringComparer.Ordinal) { "run", "garrisonHooks" };
        /// <summary>特质 eventType → 派发钩子。</summary>
        public static readonly Dictionary<string, string> GARRISON_HOOK = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["SERVER_GAIN"] = "onGain", ["SERVER_PREP_START"] = "onPrepStart",
            ["SERVER_PREP_FIN"] = "onPrepEnd", ["SERVER_CHESS_SOLD"] = "onSold", ["SERVER_PRICE"] = "onPrice",
            ["SERVER_REFRESH_SHOP"] = "onRefresh", ["SERVER_BATTLE_FIN"] = "onBattleResult",
        };
        public const int MAX_DEPTH = 6;

        static readonly Regex KEY_RE = new Regex("^(garrison|band|bond|item|choice|effect|global):[A-Za-z0-9_\\-.:#]+$",
            RegexOptions.CultureInvariant);

        readonly Dictionary<string, Dictionary<string, object>> _h = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
        /// <summary>处理器对象 → 登记它的插件（`extensionMetaOwner` 的每局副本；按引用相等）。</summary>
        readonly Dictionary<object, string> _owners = new Dictionary<object, string>(RefKey.Instance);
        /// <summary>不抛错的注册问题（钩子名拼错之类）。</summary>
        public List<string> warnings = new List<string>();

        /// <summary>一条键是否满足 `kind:id` 的格式（原版 `MetaRegistry.register` 的 TypeError 判据）。</summary>
        public static bool ValidKey(string key) => key != null && KEY_RE.IsMatch(key);

        /// <summary>注册一个处理器对象（或裸函数 = `{ run }`）；同键后注册的赢。</summary>
        public MatchMetaRegistry Register(string key, object handler)
        {
            if (!ValidKey(key))
                throw new MetaTypeError("MetaRegistry.register: bad key " + (key == null ? "null" : key));
            Dictionary<string, object> h;
            if (handler is Delegate d)
                h = new Dictionary<string, object>(StringComparer.Ordinal) { ["run"] = d };
            else
                h = handler as Dictionary<string, object>;
            if (h == null)
                throw new MetaTypeError("MetaRegistry.register(" + key + "): handler must be an object or function");
            foreach (var kv in h)
                if (kv.Value is Delegate && !HOOKS.Contains(kv.Key) && !HANDLER_EXTRAS.Contains(kv.Key) && warnings.Count < 200)
                    warnings.Add(key + ": '" + kv.Key + "' is not a hook (" + string.Join(" ", HOOKS) + ")");
            _h[key] = h;
            return this;
        }

        public bool Unregister(string key) => key != null && _h.Remove(key);
        public Dictionary<string, object> Get(string key) => key != null && _h.TryGetValue(key, out var h) ? h : null;
        public bool Has(string key) => key != null && _h.ContainsKey(key);
        public List<string> Keys() => _h.Keys.ToList();

        /// <summary>
        /// 登记一条**属于某个插件**的处理器（原生 mod 的 `sp.meta.register`）：与 <see cref="Register"/> 同一条写入，
        /// 另记下处理器对象的属主，供派发器的每回合预算与错误归因（原版 `extensions.js` 的 `metaOwners`）。
        /// </summary>
        public MatchMetaRegistry RegisterOwned(string key, object handler, string pluginId)
        {
            Register(key, handler);
            if (handler != null && !string.IsNullOrEmpty(pluginId) && _h.TryGetValue(key, out var h))
                _owners[h] = pluginId;
            return this;
        }

        /// <summary>注册表里这份处理器属于哪个插件；官方 / 未知 ⇒ null（`extensionMetaOwner`）。</summary>
        public string OwnerOf(Dictionary<string, object> handler)
            => handler != null && _owners.TryGetValue(handler, out var pid) ? pid : null;

        /// <summary>内容相同、互不影响的副本（处理器对象共享）。</summary>
        public MatchMetaRegistry Fork()
        {
            var copy = new MatchMetaRegistry();
            foreach (var kv in _h) copy._h[kv.Key] = kv.Value;
            foreach (var kv in _owners) copy._owners[kv.Key] = kv.Value;
            copy.warnings = new List<string>(warnings);
            return copy;
        }

        // 糖
        public MatchMetaRegistry Garrison(string effectKey, object h) => Register("garrison:" + effectKey, h);
        public MatchMetaRegistry Band(string bandId, object h) => Register("band:" + bandId, h);
        public MatchMetaRegistry Bond(string bondId, object h) => Register("bond:" + bondId, h);
        public MatchMetaRegistry Item(string key, object h) => Register("item:" + ItemKeyOf(key), h);
        public MatchMetaRegistry Choice(string effectId, object h) => Register("choice:" + effectId, h);
        public MatchMetaRegistry Effect(string id, object h) => Register("effect:" + id, h);
        public MatchMetaRegistry Global(string name, object h) => Register("global:" + name, h);

        static string ItemKeyOf(object key)
        {
            var s = key as string ?? "";
            return s.EndsWith("_a", StringComparison.Ordinal) || s.EndsWith("_b", StringComparison.Ordinal)
                ? s.Substring(0, s.Length - 2) : s;
        }

        /// <summary>`global:` 条目（插入顺序）。</summary>
        public List<object> Globals()
        {
            var outp = new List<object>();
            foreach (var kv in _h)
                if (kv.Key.StartsWith("global:", StringComparison.Ordinal))
                    outp.Add(new List<object> { kv.Key, kv.Value });
            return outp;
        }
    }

    /// <summary>`pack.json.server.meta` 的一包（装配时用）。</summary>
    public sealed class MetaPackDecl
    {
        public string id;
        public List<string> registers = new List<string>();
        public Action<GuardedMetaRegistry> registerMeta;
    }

    public sealed class MetaPackBuild
    {
        public MatchMetaRegistry registry;
        public List<object> errors = new List<object>();
    }

    /// <summary>受限注册表：包拿到的就是这一个对象，只放行声明过的键。</summary>
    public sealed class GuardedMetaRegistry
    {
        readonly MatchMetaRegistry _target;
        readonly List<string> _registers;
        readonly string _packId;
        readonly HashSet<string> _mine = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _owners;
        readonly object _api;

        public GuardedMetaRegistry(MatchMetaRegistry target, string packId, IEnumerable<string> registers,
            Dictionary<string, string> owners = null, object api = null)
        {
            _target = target;
            _packId = packId ?? "";
            _registers = registers != null ? registers.ToList() : new List<string>();
            _owners = owners ?? new Dictionary<string, string>(StringComparer.Ordinal);
            _api = api;
        }

        /// <summary>撤销这次装配留下的持有登记（装配层在包失败时调）。</summary>
        public void Rollback()
        {
            foreach (var key in _mine) _owners.Remove(key);
            _mine.Clear();
        }

        public object api => _api;
        public string packId => _packId;
        public List<string> registers => new List<string>(_registers);

        void Allow(string key)
        {
            if (string.IsNullOrEmpty(key))
                throw new MetaRefused("META_UNDECLARED_KEY",
                    "a meta module must register a \"<class>:<id>\" key, got " + JsonString(key));
            if (!MatchMetaPack.KeyDeclared(key, _registers))
                throw new MetaRefused("META_UNDECLARED_KEY",
                    "\"" + key + "\" is not in this pack's server.meta.registers — a pack may register only the keys it declared ("
                    + (_registers.Count > 0 ? string.Join(", ", _registers) : "none")
                    + "); declaring it is what puts it into the room digest gate (DESIGN §29)");
            if (_owners.TryGetValue(key, out var holder) && holder != _packId)
                throw new MetaRefused("META_KEY_TAKEN",
                    "\"" + key + "\" is already registered by pack \"" + holder
                    + "\" — the pack with the smaller id keeps it (DESIGN §28.3), and an \"overrides\" entry does not win against another pack");
        }

        public GuardedMetaRegistry Register(string key, object handler)
        {
            Allow(key);
            _target.Register(key, handler);
            _mine.Add(key);
            _owners[key] = _packId;
            return this;
        }

        /// <summary>只许撤掉自己这次注册过的键。</summary>
        public bool Unregister(string key)
        {
            if (key == null || !_mine.Contains(key))
                throw new MetaRefused("META_NOT_OWNED",
                    "unregister(\"" + (key ?? "") + "\") refused: a meta module may only remove a key it registered itself in this same call "
                    + "(removing an official or another pack's handler is a silent behaviour change)");
            _mine.Remove(key);
            _owners.Remove(key);
            return _target.Unregister(key);
        }

        public GuardedMetaRegistry Garrison(string effectKey, object h) => Register("garrison:" + effectKey, h);
        public GuardedMetaRegistry Band(string bandId, object h) => Register("band:" + bandId, h);
        public GuardedMetaRegistry Bond(string bondId, object h) => Register("bond:" + bondId, h);
        public GuardedMetaRegistry Item(string key, object h) => Register("item:" + NormItemKey(key), h);
        public GuardedMetaRegistry Choice(string effectId, object h) => Register("choice:" + effectId, h);
        public GuardedMetaRegistry Effect(string id, object h) => Register("effect:" + id, h);
        public GuardedMetaRegistry Global(string name, object h) => Register("global:" + name, h);

        static string NormItemKey(object key)
        {
            var s = key as string ?? "";
            return s.EndsWith("_a", StringComparison.Ordinal) || s.EndsWith("_b", StringComparison.Ordinal)
                ? s.Substring(0, s.Length - 2) : s;
        }

        public Dictionary<string, object> Get(string key) => _target.Get(key);
        public bool Has(string key) => _target.Has(key);
        public List<string> Keys() => _target.Keys();
        public List<object> Globals() => _target.Globals();

        static string JsonString(string s)
            => s == null ? "null" : "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    public static class MatchMetaPack
    {
        static readonly Regex IMPORT_FROM_RE = new Regex("\\bimport\\s+(?:[\\s\\S]*?\\s+from\\s+)?['\"]([^'\"]+)['\"]",
            RegexOptions.CultureInvariant);
        static readonly Regex IMPORT_DYN_RE = new Regex("\\bimport\\s*\\(\\s*['\"]([^'\"]+)['\"]\\s*\\)",
            RegexOptions.CultureInvariant);

        /// <summary>一条注册键是否落在声明里（逐字相同，或一条结尾 `*` 的前缀）。</summary>
        public static bool KeyDeclared(string key, IEnumerable<string> registers)
        {
            if (registers == null) return false;
            foreach (var entry in registers)
            {
                if (entry == null) continue;
                if (entry == key) return true;
                if (entry.EndsWith("*", StringComparison.Ordinal) && entry.Length > 1
                    && key != null && key.StartsWith(entry.Substring(0, entry.Length - 1), StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        /// <summary>一条相对说明符爬了几层 `../`（`./x` → 0）。</summary>
        static int ClimbOf(string spec)
        {
            int n = 0;
            var rest = spec;
            while (rest.StartsWith("../", StringComparison.Ordinal)) { n++; rest = rest.Substring(3); }
            return n;
        }

        static List<string> ImportSpecifiers(string code)
        {
            var outp = new List<string>();
            foreach (Match m in IMPORT_FROM_RE.Matches(code)) outp.Add(m.Groups[1].Value);
            foreach (Match m in IMPORT_DYN_RE.Matches(code)) outp.Add(m.Groups[1].Value);
            return outp;
        }

        /// <summary>静态判定一个 meta 模块的源码（在 import 之前；启发式，不是沙箱）。</summary>
        public static List<object> MetaSourceIssues(string source, string packId = "", string modulePath = "")
        {
            var text = source ?? "";
            var code = KitAuthoring.StripComments(text);
            var outp = new List<object>();
            foreach (var pair in KitAuthoring.KIT_FORBIDDEN_GLOBALS.Concat(KitAuthoring.SERVER_CODE_FORBIDDEN_GLOBALS))
            {
                if (!(pair is List<object> p) || p.Count < 2) continue;
                var needle = Convert.ToString(p[0]);
                var why = Convert.ToString(p[1]);
                if (!KitAuthoring.MentionsIdentifier(code, needle)) continue;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["code"] = "META_BAD_SOURCE",
                    ["reason"] = "\"" + needle + "\" is not allowed in a server.meta module"
                        + (!string.IsNullOrEmpty(packId) ? " (\"" + packId + "\")" : "") + ": " + why,
                });
            }
            int depth = (modulePath ?? "").Split('/').Length - 1;
            foreach (var spec in ImportSpecifiers(code))
            {
                if (spec.StartsWith("./", StringComparison.Ordinal) && !spec.StartsWith("../", StringComparison.Ordinal)) continue;
                if (spec.StartsWith("../", StringComparison.Ordinal) && ClimbOf(spec) <= depth) continue;
                outp.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["code"] = "META_BAD_IMPORT",
                    ["reason"] = "\"" + spec + "\" is not a file inside this pack: a server.meta module may import only its own pack's files "
                        + "(helpers come from registry.api — see docs/WORKSHOP.md §1.11)",
                });
            }
            return outp;
        }

        /// <summary>每局一次：在这一局的副本上按包 id 升序逐包注册（失败的包整包回滚）。</summary>
        public static MetaPackBuild BuildRoomRegistry(IEnumerable<MetaPackDecl> packs, MatchMetaRegistry baseReg,
            Action<string> log = null)
        {
            var list = (packs ?? Enumerable.Empty<MetaPackDecl>())
                .Where(p => p != null && p.registerMeta != null)
                .OrderBy(p => p.id ?? "", StringComparer.Ordinal).ToList();
            var outp = new MetaPackBuild();
            if (list.Count == 0) return outp;
            var reg = baseReg != null ? baseReg.Fork() : new MatchMetaRegistry();
            var owners = new Dictionary<string, string>(StringComparer.Ordinal);
            int committed = 0;
            foreach (var pack in list)
            {
                var trial = reg.Fork();
                var guard = new GuardedMetaRegistry(trial, pack.id, pack.registers, owners);
                try
                {
                    pack.registerMeta(guard);
                }
                catch (Exception e)
                {
                    guard.Rollback();
                    var code = e is MetaRefused mr ? mr.Code : "META_REGISTER_THREW";
                    var reason = (pack.id ?? "") + ": " + e.Message;
                    outp.errors.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["pack"] = pack.id, ["code"] = code, ["reason"] = reason,
                    });
                    log?.Invoke("[workshop] " + code + ": " + reason);
                    continue;
                }
                if (trial.warnings.Count > 0)
                    log?.Invoke("[workshop] " + pack.id + ": " + trial.warnings.Count
                        + " handler method(s) are not hooks and will never run, e.g. "
                        + string.Join("; ", trial.warnings.Take(2)));
                reg = trial;
                committed++;
            }
            if (committed == 0) return outp;
            outp.registry = reg;
            return outp;
        }
    }
}
