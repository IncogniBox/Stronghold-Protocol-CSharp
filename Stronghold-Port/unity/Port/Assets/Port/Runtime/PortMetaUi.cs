// unity/Port/Assets/Port/Runtime/PortMetaUi.cs
//
// 元界面（P1 最小闭环）：标题 → 大厅（房间列表）→ 房间（座位 / 准备）。
// 全部用 UI Toolkit 运行时 API 搭建（VisualElement + USS 类），不依赖 UXML；
// 数据是本地 mock，按钮只做界面流转 —— 网络与真实房间协议留给后续切片。
//
// 入口：Port.unity 里的 PortMetaUi 物体（PortUiSetup 生成），Play 即显示。
// ESC 收起界面可查看背后的战斗演示，再按 ESC 恢复。
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Stronghold.Port
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public class PortMetaUi : MonoBehaviour
    {
        sealed class RoomInfo
        {
            public string Name, Host, Mode, Map, Code, Rule;
            public int Players, Ping;
        }

        static readonly RoomInfo[] Rooms =
        {
            new RoomInfo
            {
                Name = "星尘协议 · 新手房", Host = "Kestrel", Mode = "排位", Map = "重返星尘 · Ⅰ",
                Code = "A1B2", Rule = "标准规则 · 4 人", Players = 3, Ping = 28,
            },
            new RoomInfo
            {
                Name = "雷姆必拓车队", Host = "Ame", Mode = "排位", Map = "重返星尘 · Ⅰ",
                Code = "C7F0", Rule = "标准规则 · 4 人", Players = 2, Ping = 41,
            },
            new RoomInfo
            {
                Name = "颂乐人偶练习", Host = "Oblivionis", Mode = "自定义", Map = "颂乐人偶 · 测试场",
                Code = "MUSE", Rule = "自定义 · 4 人 · Fever 开启", Players = 4, Ping = 63,
            },
            new RoomInfo
            {
                Name = "崩解实验场", Host = "Quassus", Mode = "自定义", Map = "重返星尘 · Ⅰ",
                Code = "D3V1", Rule = "自定义 · 4 人", Players = 1, Ping = 17,
            },
        };

        static readonly string[] SeatNames = { "", "Kestrel", "Mortis", "Doloris" };

        UIDocument _doc;
        VisualElement _root, _host, _toastWrap;
        Label _toast;
        string _screen = "title";
        int _room;
        bool _ready;
        float _toastUntil;

        void Awake()
        {
            _doc = GetComponent<UIDocument>();
        }

        void OnEnable()
        {
            if (_doc == null) _doc = GetComponent<UIDocument>();
            _root = _doc != null ? _doc.rootVisualElement : null;
            if (_root == null)
            {
                Debug.LogWarning("[PortMetaUi] UIDocument 没有 PanelSettings，元界面未创建。");
                return;
            }

            _root.Clear();
            _root.AddToClassList("meta-root");
            var sheet = Resources.Load<StyleSheet>("PortMeta");
            if (sheet != null) _root.styleSheets.Add(sheet);
            ApplyFont();

            _host = new VisualElement();
            _host.style.flexGrow = 1;
            _host.style.flexDirection = FlexDirection.Column;
            _root.Add(_host);

            _toastWrap = new VisualElement();
            _toastWrap.AddToClassList("toast-wrap");
            _toastWrap.style.display = DisplayStyle.None;
            _toast = new Label();
            _toast.AddToClassList("toast");
            _toastWrap.Add(_toast);
            _root.Add(_toastWrap);

            Show("title");
        }

        void Update()
        {
            if (_root == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                _root.style.display = _root.style.display == DisplayStyle.None
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            }
            if (_toastWrap != null && _toastWrap.style.display == DisplayStyle.Flex && Time.unscaledTime >= _toastUntil)
                _toastWrap.style.display = DisplayStyle.None;
        }

        void ApplyFont()
        {
            Font f = null;
            try
            {
                f = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC", "Noto Sans SC",
                }, 16);
            }
            catch { /* 没有中文字体时退回内置字体 */ }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.Load<Font>("fonts/bender-regular");
            if (f != null) _root.style.unityFont = f;
        }

        // ---------------------------------------------------------------- 页面

        void Show(string screen)
        {
            _screen = screen;
            if (_host == null) return;
            _host.Clear();
            if (screen == "title") BuildTitle();
            else if (screen == "lobby") BuildLobby();
            else BuildRoom();
        }

        void BuildTitle()
        {
            _host.Add(TopBar("元界面 · 标题"));

            var wrap = new VisualElement();
            wrap.AddToClassList("title-wrap");
            wrap.Add(Text("STRONGHOLD PROTOCOL · ALLIANCE", "title-kicker"));
            wrap.Add(Text("卫戍协议：盟约", "title-main"));
            wrap.Add(Text("UI Toolkit 元界面 · P1 切片", "title-sub"));
            wrap.Add(Text("标题 / 大厅 / 房间三段流转，数据为本地 mock；房间协议与网络连接将在后续切片接入。", "title-desc"));

            var rule = new VisualElement();
            rule.AddToClassList("title-rule");
            wrap.Add(rule);

            var btns = new VisualElement();
            btns.AddToClassList("title-btns");
            btns.Add(Btn("开始行动", "btn btn-primary", () => Show("lobby")));
            btns.Add(Btn("查看战斗演示", "btn", HideAndHint));
            btns.Add(Btn("设置", "btn btn-ghost", () => Toast("设置页将在后续切片中接入")));
            wrap.Add(btns);

            wrap.Add(Text("v0.4.2 · Unity 2022.3 · UI Toolkit", "title-foot"));
            _host.Add(wrap);
        }

        void BuildLobby()
        {
            _host.Add(TopBar("元界面 · 大厅"));

            var body = new VisualElement();
            body.AddToClassList("meta-body");
            _host.Add(body);

            var side = new VisualElement();
            side.AddToClassList("side");

            var profile = new VisualElement();
            profile.AddToClassList("card");
            var avatarRow = new VisualElement();
            avatarRow.AddToClassList("row");
            avatarRow.Add(Text("D", "avatar"));
            var who = new VisualElement();
            who.AddToClassList("col");
            who.Add(Text("Dr. Ark", "name"));
            who.Add(Text("等级 42 · 星尘协议", "tiny"));
            avatarRow.Add(who);
            profile.Add(avatarRow);

            var stats = new VisualElement();
            stats.AddToClassList("row");
            stats.Add(Text("资金 120", "meta-hint"));
            var gap = new VisualElement();
            gap.style.flexGrow = 1;
            stats.Add(gap);
            stats.Add(Text("24 胜 / 9 负", "meta-hint"));
            stats.style.marginTop = 12;
            profile.Add(stats);
            side.Add(profile);

            side.Add(Btn("快速匹配", "btn btn-primary", () =>
            {
                _room = 0;
                Show("room");
                Toast("已加入「" + Rooms[0].Name + "」（本地演示）");
            }));
            side.Add(Btn("返回标题", "btn btn-ghost", () => Show("title")));
            var tail = new VisualElement();
            tail.style.flexGrow = 1;
            side.Add(tail);
            side.Add(Text("P1 · 本地 mock 数据\n尚未连接房间服务器", "tiny"));
            body.Add(side);

            var main = new VisualElement();
            main.AddToClassList("meta-main");

            var head = new VisualElement();
            head.AddToClassList("section-head");
            head.Add(Text("房间列表", "section-title"));
            var sp = new VisualElement();
            sp.style.flexGrow = 1;
            head.Add(sp);
            head.Add(Text("共 " + Rooms.Length + " 个房间", "tiny"));
            var refresh = Btn("刷新", "btn btn-ghost", () => Toast("列表已刷新（本地演示）"));
            refresh.style.marginLeft = 12;
            head.Add(refresh);
            main.Add(head);

            for (int i = 0; i < Rooms.Length; i++) main.Add(RoomRow(i));
            body.Add(main);
        }

        VisualElement RoomRow(int i)
        {
            var r = Rooms[i];
            var row = new VisualElement();
            row.AddToClassList("room");
            row.RegisterCallback<ClickEvent>(_ =>
            {
                _room = i;
                Show("room");
            });

            var info = new VisualElement();
            info.AddToClassList("col");
            info.style.flexGrow = 1;
            info.Add(Text(r.Name, "room-name"));
            info.Add(Text("房主 " + r.Host, "room-host"));
            row.Add(info);

            var mode = Text(r.Mode, "chip");
            if (r.Mode == "排位") mode.AddToClassList("chip-warm");
            row.Add(mode);

            row.Add(Text(r.Players + "/4", "players"));
            row.Add(Text(r.Ping + " ms", "ping"));
            var enter = Text("进入 →", "accent");
            enter.style.marginLeft = 10;
            row.Add(enter);
            return row;
        }

        void BuildRoom()
        {
            var r = Rooms[Mathf.Clamp(_room, 0, Rooms.Length - 1)];
            _host.Add(TopBar("大厅 / 房间 " + r.Code));

            var body = new VisualElement();
            body.AddToClassList("meta-body");
            _host.Add(body);

            var left = new VisualElement();
            left.AddToClassList("room-side");
            left.Add(Text("座位", "section-title"));

            var seats = new VisualElement();
            seats.AddToClassList("seats");
            seats.style.marginTop = 12;
            for (int i = 0; i < 4; i++) seats.Add(SeatCard(r, i));
            left.Add(seats);
            left.Add(Text("队长为房主；准备状态仅保存在本地（演示）。", "tiny"));
            body.Add(left);

            var main = new VisualElement();
            main.AddToClassList("meta-main");
            main.Add(Text("房间信息", "section-title"));

            var card = new VisualElement();
            card.AddToClassList("card");
            card.style.marginTop = 12;
            card.Add(InfoRow("模式", r.Mode));
            card.Add(InfoRow("地图", r.Map));
            card.Add(InfoRow("房间号", r.Code));
            card.Add(InfoRow("人数", r.Players + " / 4"));
            card.Add(InfoRow("规则", r.Rule));
            main.Add(card);

            var actions = new VisualElement();
            actions.AddToClassList("room-actions");
            actions.Add(Btn(_ready ? "取消准备" : "准备", _ready ? "btn btn-warm" : "btn btn-primary", () =>
            {
                _ready = !_ready;
                Show("room");
            }));
            actions.Add(Btn("开始行动", "btn", () =>
                Toast(_ready ? "P1 演示：房间服务尚未接入" : "请先准备")));
            actions.Add(Btn("离开房间", "btn btn-ghost", () => Show("lobby")));
            main.Add(actions);

            main.Add(Text("后续切片：编队 / 商店 / 结算等元界面会沿用这套 UI Toolkit 结构。", "tiny"));
            body.Add(main);
        }

        VisualElement SeatCard(RoomInfo r, int i)
        {
            bool empty = i >= r.Players;
            var seat = new VisualElement();
            seat.AddToClassList("seat");
            if (empty)
            {
                seat.AddToClassList("seat-empty");
                seat.Add(Text("空位", "seat-tag"));
                return seat;
            }

            bool mine = i == 0;
            if (mine) seat.AddToClassList("seat-mine");
            string nm = mine ? "你" : SeatNames[i];
            seat.Add(Text(nm, "seat-name"));

            string tags = mine ? "队长" : "成员";
            seat.Add(Text(tags, "seat-tag"));

            bool ready = mine ? _ready : i != 2;
            var state = Text(ready ? "已准备" : "未准备", ready ? "ready-on" : "ready-off");
            state.style.marginTop = 10;
            seat.Add(state);
            return seat;
        }

        VisualElement InfoRow(string k, string v)
        {
            var row = new VisualElement();
            row.AddToClassList("info-row");
            row.Add(Text(k, "info-k"));
            row.Add(Text(v, "info-v"));
            return row;
        }

        // ---------------------------------------------------------------- 组件

        VisualElement TopBar(string crumb)
        {
            var bar = new VisualElement();
            bar.AddToClassList("meta-top");
            bar.Add(Text("卫戍协议", "meta-brand"));
            bar.Add(Text(crumb, "meta-crumb"));
            bar.Add(Text("ESC 收起界面 · 再按恢复", "meta-hint"));
            return bar;
        }

        static Label Text(string text, string cls)
        {
            var label = new Label(text);
            AddClass(label, cls);
            return label;
        }

        static Button Btn(string text, string cls, Action click)
        {
            var button = new Button(click) { text = text };
            AddClass(button, cls);
            return button;
        }

        static void AddClass(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (var c in classes.Split(' '))
                if (c.Length > 0) e.AddToClassList(c);
        }

        // ---------------------------------------------------------------- 交互

        void HideAndHint()
        {
            _root.style.display = DisplayStyle.None;
        }

        void Toast(string message, float seconds = 1.8f)
        {
            if (_toast == null) return;
            _toast.text = message;
            _toastWrap.style.display = DisplayStyle.Flex;
            _toastUntil = Time.unscaledTime + seconds;
        }

#if UNITY_EDITOR
        /// <summary>编辑器截图用：把面板渲染到 RenderTexture 再存 PNG（批处理验证 / 预览）。</summary>
        public void CaptureForEditor(string path, Action done)
        {
            StartCoroutine(CaptureRoutine(path, done));
        }

        System.Collections.IEnumerator CaptureRoutine(string path, Action done)
        {
            if (_doc == null || _doc.panelSettings == null)
            {
                Debug.LogError("[PortMetaUi] 截图失败：没有 PanelSettings");
                if (done != null) done();
                yield break;
            }

            const int w = 1600, h = 900;
            var settings = Instantiate(_doc.panelSettings);
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            settings.targetTexture = rt;
            _doc.panelSettings = settings;

            yield return null;
            yield return null;
            yield return null;

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            try
            {
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log("PORT UI SHOT " + path);
            }
            catch (Exception e)
            {
                Debug.LogError("[PortMetaUi] 截图写入失败：" + e.Message);
            }

            Destroy(tex);
            Destroy(rt);
            Destroy(settings);
            if (done != null) done();
        }
#endif
    }
}
