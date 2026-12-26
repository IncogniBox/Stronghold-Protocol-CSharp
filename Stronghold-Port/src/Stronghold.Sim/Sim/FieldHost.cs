// Stronghold.Sim / FieldHost.cs
//
// 逐行移植自 public/js/ui/fieldHost.js 的相机避让几何：`hudPadding`（四种取景的 HUD 内边距）与 `hudBands`
//（整备期上下两条 HUD 带，含收起的商店条 / 角落按钮）以及 `cornerBand`。原实现直接量 DOM；这里把量到的值放进
// FieldHostDom 由宿主填。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Stronghold.Sim
{
    /// <summary>取景视图的计时器适配（宿主提供 setTimeout / clearTimeout）。</summary>
    public interface IFieldTimers
    {
        object SetTimeout(Action fn, double ms);
        void ClearTimeout(object handle);
    }

    /// <summary>fieldHost 量到的 DOM 值（rem、场地顶、HUD 层上下沿、触摸目标尺寸、角落按钮矩形）。</summary>
    public sealed class FieldHostDom
    {
        public double rem = 100;
        public double fieldTop;
        /// <summary>量到的 `.gm__bonds` 底边（相对场地顶）；0 = 没量到。</summary>
        public double bondsBottom;
        public double? hudTop;
        public double? hudBottom;
        public bool coarse;
        public double tapMin;
        /// <summary>`.gm__corner` 里每个按钮的 (top, height)。</summary>
        public List<(double top, double height)> cornerButtons = new List<(double, double)>();
    }

    public static class FieldHost
    {
        /// <summary>HUD 几何（rem）。</summary>
        public static readonly Dictionary<string, double> HUD_REM = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["bondStripTop"] = 1, ["bondStripBottom"] = 1.98, ["bondArrowPx"] = 44,
            ["shopBarTop"] = 2.64, ["shopBarBorderPx"] = 3,
            ["shopTabTop"] = 0.8, ["shopTabBorderPx"] = 3, ["cornerTop"] = 0.8,
        };

        static double RemOf(FieldHostDom dom) => dom == null ? 100 : dom.rem;

        /// <summary>CSS px 的 HUD 内边距，让场地避开顶栏 / 盟约条 / 队伍面板 / 商店条。</summary>
        public static Dictionary<string, object> HudPadding(string kind, double width, double height, FieldHostDom dom)
        {
            double rem = RemOf(dom);
            double h = height > 0 ? height : 1080;
            double ClampH(double v) => Math.Min(v, h * 0.4);
            var outp = new Dictionary<string, object>(StringComparer.Ordinal);
            double top, bottom, left, right;
            if (kind == "prep" || kind == "bossPrep")
            {
                top = ClampH(rem * 1.95); bottom = ClampH(rem * 3.2); left = rem * 2.25; right = rem * 0.9;
            }
            else if (kind == "boss" || kind == "hidden" || kind == "unite")
            {
                top = ClampH(rem * 1.9); bottom = ClampH(rem * 0.95); left = rem * 2.1; right = rem * 0.95;
            }
            else
            {
                top = ClampH(rem * 1.95); bottom = ClampH(rem * 1.0); left = rem * 2.25; right = rem * 1.05;
            }
            outp["top"] = top; outp["bottom"] = bottom; outp["left"] = left; outp["right"] = right;
            return outp;
        }

        /// <summary>从视口底边到角落按钮命中区顶端的距离；没有按钮给 0。</summary>
        public static double CornerBand(double h, double oy, FieldHostDom dom)
        {
            if (dom == null || dom.cornerButtons == null || dom.cornerButtons.Count == 0) return 0;
            double tap = dom.coarse ? dom.tapMin : 0;
            double top = double.PositiveInfinity;
            foreach (var (t, bh) in dom.cornerButtons)
                if (bh > 0) top = Math.Min(top, t + bh / 2 - Math.Max(bh, tap) / 2);
            return !double.IsPositiveInfinity(top) ? Math.Max(0, h - (top - oy)) : 0;
        }

        /// <summary>整备期上（顶栏 + 盟约条）/ 下（商店条，或收起时的页签 / 角落按钮）两条 HUD 带；别的取景 null。</summary>
        public static Dictionary<string, object> HudBands(string kind, double width, double height, FieldHostDom dom,
            bool foldedShop = false)
        {
            if (kind != "prep" && kind != "bossPrep") return null;
            bool folded = foldedShop;
            double h = height > 0 ? height : 1080;
            double rem = RemOf(dom);
            double oy = dom?.fieldTop ?? 0;
            double safeTop = Math.Max(0, (dom?.hudTop ?? 0) - oy);
            double safeBottom = 0;
            double corner = 0;
            if (folded)
            {
                if (dom?.hudBottom != null && dom.hudBottom.Value - oy > 0)
                    safeBottom = Math.Max(0, h - (dom.hudBottom.Value - oy));
                corner = CornerBand(h, oy, dom);
            }
            double H(string k) => HUD_REM[k];
            double bottom = folded
                ? Math.Max(safeBottom + rem * H("shopTabTop") + H("shopTabBorderPx"),
                    corner != 0 ? corner : safeBottom + rem * H("cornerTop"))
                : rem * H("shopBarTop") + H("shopBarBorderPx");
            // #678：盟约条带 44 px 箭头时更高；量到 `.gm__bonds` 的底边时以它为准。
            double bondsBottom = Math.Max(0, dom?.bondsBottom ?? 0);
            double top = Math.Min(h * 0.4, Math.Max(bondsBottom,
                safeTop + Math.Max(rem * H("bondStripBottom"), rem * H("bondStripTop") + H("bondArrowPx"))));
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["top"] = top,
                ["bottom"] = Math.Min(h * 0.4, bottom),
            };
        }

        /// <summary>取景视图必须有的方法（`guardView` 会逐个包一层）。</summary>
        public static readonly string[] METHODS =
        {
            "setStage", "setCamera", "setPrep", "enterBattle", "pushSnapshot", "pushEvents",
            "highlightTiles", "on", "resize", "destroy",
        };

        /// <summary>可选方法（有就包，没有就返回 null）。</summary>
        public static readonly string[] OPTIONAL =
        {
            "pieceScreenRect", "pieceAtClientPoint", "setSettings", "setMe", "setSkins", "off",
            "tileScreen", "holdPiece", "setPieceDir", "setPen", "prepField", "stripesUnder", "replayDeploys",
        };

        /// <summary>
        /// 渲染偏好：`?render=fallback|engine` 优先，其次 `__SP_RENDER__ === 'fallback'`，否则 auto。
        /// `search` 是 `location.search`（`location` 缺席时传 null）。
        /// </summary>
        public static string RenderPref(string search, string spRender)
        {
            string q = QueryParam(search, "render");
            if (q == "fallback" || q == "engine") return q;
            return spRender == "fallback" ? "fallback" : "auto";
        }

        static string QueryParam(string search, string key)
        {
            if (string.IsNullOrEmpty(search)) return null;
            string s = search[0] == '?' ? search.Substring(1) : search;
            foreach (var part in s.Split('&'))
            {
                if (part.Length == 0) continue;
                int at = part.IndexOf('=');
                string name = at >= 0 ? part.Substring(0, at) : part;
                if (Decode(name) != key) continue;
                return at >= 0 ? Decode(part.Substring(at + 1)) : "";
            }
            return null;
        }

        static string Decode(string s)
        {
            try { return Uri.UnescapeDataString(s.Replace("+", " ")); }
            catch { return s; }
        }

        /// <summary>
        /// 把游戏数据里的 assets / local 清单交给资源 store（现在有就现在给，还在路上就等它落地）。
        /// 参考实现里 store / data 都是宿主对象：`seed` / `seedLocal` 缺席时跳过。
        /// </summary>
        public static async Task SeedAssetsAsync(object store, Func<string, object> getRaw,
            Func<string, Task<object>> load, Action<object> seed, Action<object> seedLocal)
        {
            if (store == null) return;
            async Task Give(string name, Action<object> fn)
            {
                if (fn == null) return;
                object now = getRaw?.Invoke(name);
                if (Json.Truthy(now)) { fn(now); return; }
                try
                {
                    object m = load != null ? await load(name) : null;
                    if (Json.Truthy(m)) fn(m);
                }
                catch { /* 加载失败：store 自己会重试 */ }
            }
            var a = Give("assets", seed);
            var b = Give("local", seedLocal);
            await Task.WhenAll(a, b);
        }

        /// <summary>`guardView` 造出的订阅（`on` 的兜底：调用它就去 view.off）。</summary>
        public sealed class GuardSub
        {
            readonly Action act;
            public GuardSub(Action act) { this.act = act; }
            public void Call() => act?.Invoke();
        }

        /// <summary>
        /// 把取景视图包一层：方法缺失时返回 null（`on` 返回空订阅），任何异常 / 异步失败都只警告一次，
        /// 绝不让它抛进 UI。
        /// </summary>
        public sealed class GuardedFieldView
        {
            public readonly string kind;
            public readonly object raw;
            readonly IReadOnlyDictionary<string, Func<object[], object>> view;
            readonly Action<string> warn;
            readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);

            public GuardedFieldView(object raw, string kind,
                IReadOnlyDictionary<string, Func<object[], object>> view, Action<string> warn = null)
            {
                this.raw = raw;
                this.kind = kind;
                this.view = view;
                this.warn = warn ?? (_ => { });
            }

            Func<object[], object> Find(string name)
                => view != null && view.TryGetValue(name, out var fn) ? fn : null;

            void WarnOnce(string name, string message)
            {
                if (!warned.Add(name)) return;
                warn(message);
            }

            GuardSub FallbackSub(object[] args)
            {
                var off = Find("off");
                return new GuardSub(() =>
                {
                    try { off?.Invoke(args); } catch { /* 忽略 */ }
                });
            }

            /// <summary>调用一个被包住的方法（`on` 的结果可能是 <see cref="GuardSub"/> 或原样的委托）。</summary>
            public object Call(string name, params object[] args)
            {
                var fn = Find(name);
                if (fn == null) return name == "on" ? (object)new GuardSub(() => { }) : null;
                try
                {
                    object outp = fn(args);
                    if (outp is Task task)
                        task.ContinueWith(_ => WarnOnce(name, "[field] " + name + " failed"),
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously);
                    if (name == "on")
                        return outp is Delegate ? outp : FallbackSub(args);
                    return outp;
                }
                catch
                {
                    WarnOnce(name, "[field] " + kind + " view " + name + " failed");
                    return name == "on" ? (object)new GuardSub(() => { }) : null;
                }
            }
        }

        /// <summary>包的入口：`guardView(view, kind)`。</summary>
        public static GuardedFieldView GuardView(object raw, string kind,
            IReadOnlyDictionary<string, Func<object[], object>> view, Action<string> warn = null)
            => new GuardedFieldView(raw, kind, view, warn);

        /// <summary>`mountFieldView` 失败时抛的错误（`Code == "AbortError"` 表示被取消）。</summary>
        public sealed class FieldMountError : Exception
        {
            public readonly string Code;
            public FieldMountError(string message, string code = null) : base(message) { Code = code; }
        }

        /// <summary>`import('../assets.js')` 的产物：`assets` 是共享资源 store（`ready` 是函数时才交给引擎）。</summary>
        public sealed class FieldAssetsModule
        {
            public object assets;
            public bool hasReady;
        }

        /// <summary>`import('../render/app.js')` 的产物。</summary>
        public sealed class FieldEngineModule
        {
            public Func<object, Dictionary<string, object>, Task<object>> createFieldView;
        }

        /// <summary>一个取景视图：原始句柄 + 按名字调用的方法表（guardView 的输入）。</summary>
        public sealed class FieldViewHandle
        {
            public readonly object raw;
            public readonly Dictionary<string, Func<object[], object>> methods;
            public FieldViewHandle(object raw, Dictionary<string, Func<object[], object>> methods = null)
            {
                this.raw = raw;
                this.methods = methods ?? new Dictionary<string, Func<object[], object>>(StringComparer.Ordinal);
            }
        }

        /// <summary>`mountFieldView` 的注入依赖（模块加载、回退构造、数据、定时器）。</summary>
        public sealed class FieldMountDeps
        {
            public object host;
            public Dictionary<string, object> opts;
            public Func<string> renderPref = () => "auto";
            public Func<Task<FieldAssetsModule>> importAssets;
            public Func<Task<FieldEngineModule>> importEngine;
            public Func<string, object> getAssets;
            public Action<object> seedAssets;
            public Func<object, Dictionary<string, object>, FieldViewHandle> createFallbackView;
            public Action<string> consoleWarn;
            public IFieldTimers timers;
            public double loadTimeoutMs = 12000;
        }

        /// <summary>`useFieldView` 的兜底重试：只在可见、在线、仍是 fallback、且连续重试不到两次时触发。</summary>
        public static bool ShouldRetryFallback(bool dead, bool retrying, string viewKind, string renderPref,
            string visibility, bool? onLine, int retries)
            => !(dead || retrying || viewKind != "fallback" || renderPref == "fallback"
                 || visibility != "visible" || onLine == false || retries >= 2);

        static object FieldGet(object o, string k) => KitShared.Get(o, k);

        /// <summary>JS 的 `===`（null 与 undefined 不相等；字符串 / 数字 / 布尔按值，其余按引用）。</summary>
        static bool FieldStrictEq(object a, object b)
        {
            bool au = ReferenceEquals(a, JsJson.Undefined), bu = ReferenceEquals(b, JsJson.Undefined);
            if (au || bu) return au && bu;
            if (a == null || b == null) return a == null && b == null;
            if (a is string sa) return b is string sb && string.Equals(sa, sb, StringComparison.Ordinal);
            if (a is double da) return b is double db && da == db;
            if (a is bool ba) return b is bool bb && ba == bb;
            return ReferenceEquals(a, b);
        }

        static bool FieldTruthy(object v)
            => !ReferenceEquals(v, JsJson.Undefined) && Json.Truthy(v);

        /// <summary>
        /// `store.subscribe` 里对 setMe / setSkins 的判定：`me.playerId` 变了才 setMe（不真值传 null），
        /// `match.public.players` 换了引用才 setSkins。
        /// 返回 `{meChanged, meValue, skinsChanged, players}`。
        /// </summary>
        public static Dictionary<string, object> SkinsPatch(object nextState, object prevState)
        {
            object nextMe = FieldGet(nextState, "me");
            object prevMe = FieldGet(prevState, "me");
            object nextPlayers = FieldGet(FieldGet(FieldGet(nextState, "match"), "public"), "players");
            object prevPlayers = FieldGet(FieldGet(FieldGet(prevState, "match"), "public"), "players");
            object pid = FieldGet(nextMe, "playerId");
            return KitShared.M(
                "meChanged", !FieldStrictEq(pid, FieldGet(prevMe, "playerId")),
                "meValue", FieldTruthy(pid) ? pid : null,
                "skinsChanged", !FieldStrictEq(nextPlayers, prevPlayers),
                "players", nextPlayers);
        }

        /// <summary>视图挂上后先告诉它「我是谁、要显示哪些皮肤」（可选方法，有才调）。</summary>
        public static void ApplyIdentity(IReadOnlyDictionary<string, Func<object[], object>> view,
            object mePlayerId, object players)
        {
            if (view == null) return;
            if (view.TryGetValue("setMe", out var setMe))
                setMe(new object[] { Json.Truthy(mePlayerId) ? mePlayerId : null });
            if (view.TryGetValue("setSkins", out var setSkins))
                setSkins(new object[] { players });
        }

        static void CheckActive(CancellationToken ct)
        {
            if (ct.IsCancellationRequested)
                throw new FieldMountError("Field view initialization cancelled", "AbortError");
        }

        static void DisposeView(object view)
        {
            var handle = view as FieldViewHandle;
            try
            {
                if (handle != null && handle.methods.TryGetValue("destroy", out var destroy)) destroy(new object[0]);
                else if (handle == null && view != null)
                {
                    var m = view.GetType().GetMethod("Destroy");
                    m?.Invoke(view, null);
                }
            }
            catch { /* 忽略 */ }
        }

        /// <summary>`withTimeout(p, ms, what, signal)`：任务先完成 / 超时 / 取消三者先到者说了算。</summary>
        public static async Task<object> WithTimeout(Task<object> p, double ms, string what, CancellationToken ct,
            IFieldTimers timers)
        {
            p ??= Task.FromResult<object>(null);
            var tcs = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            bool settled = false;
            object timer = null;
            IDisposable reg = null;

            void Finish(bool ok, object value, Exception err)
            {
                if (settled) return;
                settled = true;
                if (timer != null) timers?.ClearTimeout(timer);
                reg?.Dispose();
                if (ok) tcs.TrySetResult(value);
                else tcs.TrySetException(err ?? new FieldMountError(what + " timed out"));
            }

            FieldMountError Abort() => new FieldMountError("Field view initialization cancelled", "AbortError");

            if (timers != null)
                timer = timers.SetTimeout(() => Finish(false, null, new FieldMountError(what + " timed out")), ms);
            reg = ct.Register(() => Finish(false, null, Abort()));
            p.ContinueWith(t =>
            {
                if (t.IsFaulted) Finish(false, null, t.Exception.GetBaseException());
                else if (t.IsCanceled) Finish(false, null, Abort());
                else Finish(true, t.Result, null);
            }, TaskContinuationOptions.ExecuteSynchronously);
            if (ct.IsCancellationRequested) Finish(false, null, Abort());
            return await tcs.Task;
        }

        static async Task<object> Box<T>(Task<T> t) => await t;

        /// <summary>
        /// 在 host 里建取景视图：`renderPref` 不是 fallback 时先试引擎（资源 store → 引擎模块 → createFieldView），
        /// 任何一步失败 / 超时 / 取消都退回简化视图；外壳调用一律走 guardView。
        /// </summary>
        public static async Task<GuardedFieldView> MountFieldViewAsync(FieldMountDeps deps, CancellationToken signal)
        {
            CheckActive(signal);
            string pref = deps.renderPref?.Invoke() ?? "auto";
            var opts = deps.opts ?? new Dictionary<string, object>(StringComparer.Ordinal);
            if (pref != "fallback")
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(signal);
                object engineView = null;
                try
                {
                    CheckActive(cts.Token);
                    FieldAssetsModule am = null;
                    // 共享资源 store 是加分项：导入失败只当没有，不影响引擎继续
                    try
                    {
                        am = (FieldAssetsModule)await WithTimeout(
                            deps.importAssets != null ? Box(deps.importAssets()) : null,
                            deps.loadTimeoutMs, "asset store import", cts.Token, deps.timers);
                    }
                    catch (Exception)
                    {
                        CheckActive(cts.Token);
                        am = null;
                    }
                    CheckActive(cts.Token);
                    if (am?.assets != null && am.hasReady)
                    {
                        opts["assets"] = am.assets;
                        deps.seedAssets?.Invoke(am.assets);
                    }
                    var mod = (FieldEngineModule)await WithTimeout(
                        deps.importEngine != null ? Box(deps.importEngine()) : null,
                        deps.loadTimeoutMs, "render engine import", cts.Token, deps.timers);
                    CheckActive(cts.Token);
                    if (mod?.createFieldView == null) throw new FieldMountError("createFieldView missing");

                    async Task<object> Pending()
                    {
                        var engineOpts = new Dictionary<string, object>(opts, StringComparer.Ordinal);
                        object view = await mod.createFieldView(deps.host, engineOpts);
                        if (cts.IsCancellationRequested) DisposeView(view);
                        else engineView = view;
                        return view;
                    }

                    object created = await WithTimeout(Pending(), deps.loadTimeoutMs, "createFieldView",
                        cts.Token, deps.timers);
                    CheckActive(cts.Token);
                    var handle = created as FieldViewHandle ?? new FieldViewHandle(created);
                    var missing = METHODS.Where(k => !handle.methods.ContainsKey(k)).ToList();
                    if (missing.Count > 0) throw new FieldMountError("view lacks " + string.Join(", ", missing));
                    return GuardView(handle.raw, "engine", handle.methods, deps.consoleWarn);
                }
                catch (Exception err)
                {
                    cts.Cancel();
                    DisposeView(engineView);
                    CheckActive(signal);
                    deps.consoleWarn?.Invoke("[field] render engine unavailable, using the simplified view: " + err.Message);
                }
            }
            CheckActive(signal);
            var fbOpts = new Dictionary<string, object>(opts, StringComparer.Ordinal)
            {
                ["assets"] = deps.getAssets?.Invoke("assets"),
            };
            var fb = deps.createFallbackView?.Invoke(deps.host, fbOpts);
            var fbHandle = fb ?? new FieldViewHandle(null);
            return GuardView(fbHandle.raw, "fallback", fbHandle.methods, deps.consoleWarn);
        }
    }
}
