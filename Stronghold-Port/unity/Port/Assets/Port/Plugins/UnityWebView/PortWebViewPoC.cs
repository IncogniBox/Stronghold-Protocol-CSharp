// Unity 端产品 UI 入口：整个界面（标题/大厅/房间/战斗/HUD）都由 Web 端页面承载。
// 依赖 unity-webview（Windows 用 WebView2 离屏渲染 + 贴图）与已安装的 WebView2 运行时。
//
// 场景：Assets/Port/Scenes/PortWebView.unity（菜单 Stronghold/WebView/重建 PoC 场景）
// 服务：开发期需先运行 play.cmd -Port 3100（Stronghold.Server）。
// 地址优先级：--sp-web-url= > 环境变量 SP_WEB_URL > Inspector url > http://127.0.0.1:3100/
using System.Collections;
using Gree.UnityWebView;
using UnityEngine;

namespace Stronghold.Port.WebView
{
    [DisallowMultipleComponent]
    public class PortWebViewPoC : MonoBehaviour
    {
        [Tooltip("Web 端地址；默认连本机 3100 端口的 Stronghold 服务")]
        public string url = "http://127.0.0.1:3100/";

        [Tooltip("Windows 上每 N 帧刷新一次 WebView 贴图；1 最流畅、最耗性能")]
        public int bitmapRefreshCycle = 1;

        WebViewObject _web;
        string _targetUrl;
        float _startedAt;
        bool _loaded;
        string _error;

        IEnumerator Start()
        {
            _web = GetComponent<WebViewObject>();
            if (_web == null) _web = gameObject.AddComponent<WebViewObject>();

            _targetUrl = ResolveUrl();
            _startedAt = Time.realtimeSinceStartup;

            _web.bitmapRefreshCycle = Mathf.Max(1, bitmapRefreshCycle);
            _web.Init(
                cb: msg => Debug.Log("[WebView] " + msg),
                err: msg => { _error = msg; Debug.LogError("[WebView] " + msg); },
                httpErr: msg => Debug.LogWarning("[WebView] http " + msg),
                started: msg => Debug.Log("[WebView] started"),
                hooked: msg => Debug.Log("[WebView] hooked"),
                ld: msg =>
                {
                    _loaded = true;
                    _error = null;
                    Debug.Log("[WebView] loaded " + _targetUrl);
                    _web.EvaluateJS("window.focus()");
                },
                transparent: false,
                zoom: false,
                enableWKWebView: false);

            _web.SetMargins(0, 0, 0, 0);
            yield return null;
            _web.LoadURL(_targetUrl);
            _web.SetVisibility(true);
            Debug.Log("[WebView] loading " + _targetUrl);
        }

        void Update()
        {
            if (!DevVisible) return;
            if (Input.GetKeyDown(KeyCode.F5)) Reload();
        }

        public void Reload()
        {
            if (_web == null) return;
            _loaded = false;
            _error = null;
            _startedAt = Time.realtimeSinceStartup;
            _web.LoadURL(_targetUrl);
        }

        static bool DevVisible
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        string ResolveUrl()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                const string prefix = "--sp-web-url=";
                if (args[i].StartsWith(prefix)) return args[i].Substring(prefix.Length);
                if (args[i] == "--sp-web-url" && i + 1 < args.Length) return args[i + 1];
            }
            var env = System.Environment.GetEnvironmentVariable("SP_WEB_URL");
            if (!string.IsNullOrEmpty(env)) return env;
            return string.IsNullOrEmpty(url) ? "http://127.0.0.1:3100/" : url;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void OnGUI()
        {
            if (_loaded) return;
            bool slow = Time.realtimeSinceStartup - _startedAt > 8f;
            if (!slow && string.IsNullOrEmpty(_error)) return;
            string msg = string.IsNullOrEmpty(_error)
                ? "正在加载 " + _targetUrl + " …\n若始终无画面：请先运行 play.cmd -Port 3100"
                : "Web 端加载失败：" + _error + "\n请确认 play.cmd -Port 3100 已启动";
            GUI.Box(new Rect(12, 12, 560, 78), "");
            GUI.Label(new Rect(24, 18, 536, 64), msg + "\nF5 重试");
        }
#endif
    }
}
