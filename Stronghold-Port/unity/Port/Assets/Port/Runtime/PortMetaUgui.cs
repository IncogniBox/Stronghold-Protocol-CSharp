// unity/Port/Assets/Port/Runtime/PortMetaUgui.cs
//
// 元界面的 uGUI 版（按 Web 端 title / lobby / room 的视觉语言重做）：
//   深绿黑底、薄荷绿描边与光晕、Novecento 宽体英文、角标与点阵徽记。
//   标题 → 大厅（房间列表）→ 房间（座位 / 准备），本地 mock 数据，ESC 收起。
// 全部用 UnityEngine.UI 运行时搭建，纹理（光晕 / 圆环 / 暗角 / 斜纹）也在运行时生成。
//
// 入口：PortUgui.unity 里的 PortMetaUgui 物体（菜单 Stronghold/UI/重建 uGUI 元界面）。
using System;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Stronghold.Port
{
    [DisallowMultipleComponent]
    public class PortMetaUgui : MonoBehaviour
    {
        sealed class RoomInfo
        {
            public string Name, Host, Mode, Map, Code, Rule;
            public int Players, Ping;
        }

        static readonly RoomInfo[] Rooms =
        {
            new RoomInfo { Name = "星尘协议 · 新手房", Host = "Kestrel", Mode = "排位", Map = "重返星尘 · Ⅰ", Code = "A1B2", Rule = "标准规则 · 4 人", Players = 3, Ping = 28 },
            new RoomInfo { Name = "雷姆必拓车队", Host = "Ame", Mode = "排位", Map = "重返星尘 · Ⅰ", Code = "C7F0", Rule = "标准规则 · 4 人", Players = 2, Ping = 41 },
            new RoomInfo { Name = "颂乐人偶练习", Host = "Oblivionis", Mode = "自定义", Map = "颂乐人偶 · 测试场", Code = "MUSE", Rule = "自定义 · 4 人 · Fever 开启", Players = 4, Ping = 63 },
            new RoomInfo { Name = "崩解实验场", Host = "Quassus", Mode = "自定义", Map = "重返星尘 · Ⅰ", Code = "D3V1", Rule = "自定义 · 4 人", Players = 1, Ping = 17 },
        };

        // Web 端 theme.css 的取色
        static readonly Color Bg0 = Hex("0C0F0E");
        static readonly Color Bg1 = Hex("141816");
        static readonly Color Bg2 = Hex("1E2421");
        static readonly Color Line2 = Hex("3E4B45");
        static readonly Color Line3 = Hex("58675F");
        static readonly Color Mint = Hex("4ED8AF");
        static readonly Color Mint400 = Hex("59F4CA");
        static readonly Color GlowMint = Hex("17F9B7");
        static readonly Color Amber = Hex("F6A329");
        static readonly Color TextHi = Hex("F2F2F2");
        static readonly Color TextMd = Hex("C3CBC7");
        static readonly Color TextLo = Hex("8A948F");
        static readonly Color TextOnMint = Hex("07120E");

        const string LatinTitle = "STRONGHOLD PROTOCOL";
        const string LatinSub = "ALLIANCE";

        // 标题点阵徽记（与 Web 端 Emblem 的 13×14 位图一致）
        static readonly string[] Emblem =
        {
            "XXX..XXX..XXX",
            "XXX..XXX..XXX",
            "XXXXXXXXXXXXX",
            ".XXXXXXXXXXX.",
            "..XXXXXXXXX..",
            "..XXXXXXXXX..",
            "..XXXX.XXXX..",
            "..XXXX.XXXX..",
            "..XXXXXXXXX..",
            "..XXXXXXXXX..",
            "..XXXXXXXXX..",
            ".XXXXXXXXXXX.",
            "XXXXXXXXXXXXX",
            "XXXXXXXXXXXXX",
        };

        RectTransform _overlay, _pageHost, _titlePage, _lobbyPage, _roomPage, _toastRoot;
        Text _toast;
        Font _cjk, _display;
        Sprite _glow, _ring, _vignette, _panelGrad, _dot;
        Texture2D _stripe;
        int _room;
        bool _ready;
        float _toastUntil;

        void Awake()
        {
            EnsureEventSystem();
            _cjk = MakeCjkFont();
            _display = Resources.Load<Font>("fonts/novecento-wide-normal");
            if (_display == null) _display = _cjk;
            MakeTextures();
            BuildCanvas();
            BuildStatic();
            Show("title");
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                _overlay.gameObject.SetActive(!_overlay.gameObject.activeSelf);
            if (_toastRoot != null && _toastRoot.gameObject.activeSelf && Time.unscaledTime >= _toastUntil)
                _toastRoot.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- 资产 / 主题

        static Color Hex(string hex)
        {
            byte r = Convert.ToByte(hex.Substring(0, 2), 16);
            byte g = Convert.ToByte(hex.Substring(2, 2), 16);
            byte b = Convert.ToByte(hex.Substring(4, 2), 16);
            return new Color32(r, g, b, 255);
        }

        static Font MakeCjkFont()
        {
            Font f = null;
            try
            {
                f = Font.CreateDynamicFontFromOSFont(new[]
                {
                    "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Noto Sans CJK SC", "Noto Sans SC",
                }, 16);
            }
            catch { /* 退回内置字体 */ }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Resources.Load<Font>("fonts/bender-regular");
            return f;
        }

        void MakeTextures()
        {
            _glow = MakeRadial(256, (d) => Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f) * 0.85f, GlowMint);
            _ring = MakeRing(256, 0.78f, 0.82f, Mint);
            _vignette = MakeRadial(256, (d) => Mathf.SmoothStep(0.5f, 1f, d) * 0.7f, Color.black);
            _panelGrad = MakeVertical(Bg1, Bg0);
            _dot = MakeDot();
            _stripe = MakeStripe();
        }

        static Sprite MakeSprite(Texture2D tex)
            => Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);

        Sprite MakeRadial(int size, Func<float, float> alpha, Color rgb)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float max = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) / max;
                    px[y * size + x] = new Color(rgb.r, rgb.g, rgb.b, Mathf.Clamp01(alpha(d)));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return MakeSprite(tex);
        }

        Sprite MakeRing(int size, float inner, float outer, Color rgb)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
            float max = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) / max;
                    float a = d >= inner && d <= outer ? 1f : 0f;
                    px[y * size + x] = new Color(rgb.r, rgb.g, rgb.b, a * 0.9f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return MakeSprite(tex);
        }

        static Sprite MakeVertical(Color top, Color bottom)
        {
            var tex = new Texture2D(2, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++)
            {
                var c = Color.Lerp(bottom, top, y / 63f);
                tex.SetPixel(0, y, c);
                tex.SetPixel(1, y, c);
            }
            tex.Apply();
            return MakeSprite(tex);
        }

        Sprite MakeDot()
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            var px = new Color[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8, 8)) / 8f;
                    px[y * 16 + x] = new Color(1, 1, 1, Mathf.Clamp01(1f - d * 1.05f));
                }
            tex.SetPixels(px);
            tex.Apply();
            return MakeSprite(tex);
        }

        static Texture2D MakeStripe()
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool line = (x + y) % 24 < 2;
                    tex.SetPixel(x, y, line ? new Color(0.32f, 0.38f, 0.36f, 0.10f) : Bg1);
                }
            tex.Apply();
            return tex;
        }

        static void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        void BuildCanvas()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            _overlay = Node(transform, "Overlay");
            Full(_overlay);
            AddImage(_overlay, Bg0, false);
        }

        void BuildStatic()
        {
            _pageHost = Node(_overlay, "Pages");
            Full(_pageHost);

            _titlePage = Page("Title");
            _lobbyPage = Page("Lobby");
            _roomPage = Page("Room");
            BuildTitle(_titlePage);
            BuildLobby(_lobbyPage);

            _toastRoot = Node(_overlay, "Toast");
            _toastRoot.anchorMin = _toastRoot.anchorMax = new Vector2(0.5f, 0);
            _toastRoot.pivot = new Vector2(0.5f, 0);
            _toastRoot.anchoredPosition = new Vector2(0, 54);
            _toastRoot.sizeDelta = new Vector2(560, 44);
            AddImage(_toastRoot, new Color32(14, 26, 22, 245), false);
            Border(_toastRoot, Mint);
            _toast = Label(_toastRoot, "", 0, 0, 560, 44, 13, Mint400, TextAnchor.MiddleCenter);
            _toastRoot.gameObject.SetActive(false);
        }

        RectTransform Page(string name)
        {
            var page = Node(_pageHost, name);
            Full(page);
            return page;
        }

        // ---------------------------------------------------------------- 标题（Web 端 title）

        void BuildTitle(RectTransform page)
        {
            var decor = Node(page, "Decor");
            Full(decor);

            var vignetteRt = Node(decor, "Vignette");
            Full(vignetteRt);
            AddImage(vignetteRt, Color.white, false, _vignette);

            var glowRt = Node(decor, "Glow");
            glowRt.anchorMin = glowRt.anchorMax = new Vector2(0.5f, 0);
            glowRt.pivot = new Vector2(0.5f, 0);
            glowRt.anchoredPosition = new Vector2(0, 30);
            glowRt.sizeDelta = new Vector2(1400, 820);
            AddImage(glowRt, Color.white, false, _glow);

            var ringBigRt = Node(decor, "RingBig");
            ringBigRt.anchorMin = ringBigRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringBigRt.anchoredPosition = new Vector2(0, -170);
            ringBigRt.sizeDelta = new Vector2(1120, 1120);
            AddImage(ringBigRt, new Color(1, 1, 1, 0.10f), false, _ring);

            var ringSmallRt = Node(decor, "RingSmall");
            ringSmallRt.anchorMin = ringSmallRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringSmallRt.anchoredPosition = new Vector2(0, -170);
            ringSmallRt.sizeDelta = new Vector2(680, 680);
            AddImage(ringSmallRt, new Color(1, 1, 1, 0.16f), false, _ring);

            Corner(decor, 24, 22, false, false);
            Corner(decor, 24, 22, true, false);
            Corner(decor, 24, 22, false, true);
            Corner(decor, 24, 22, true, true);
            Cross(decor, 0.07f, 0.22f);
            Cross(decor, 0.93f, 0.30f);
            Cross(decor, 0.14f, 0.70f);
            Cross(decor, 0.88f, 0.62f);
            Cross(decor, 0.60f, 0.12f);

            var box = Node(page, "Center");
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 0.5f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.anchoredPosition = new Vector2(0, -6);
            box.sizeDelta = new Vector2(1000, 880);

            EmblemMark(box, 409, 4, 10f);

            Label(box, Spaced(LatinTitle), 0, 152, 1000, 24, 15, TextLo, TextAnchor.MiddleCenter, true);
            Label(box, Spaced(LatinSub), 0, 176, 1000, 34, 28, Mint, TextAnchor.MiddleCenter, true);

            var title = Label(box, "卫戍协议：<color=#4ED8AF>盟约</color>", 0, 218, 1000, 100, 74, TextHi,
                TextAnchor.MiddleCenter, false, FontStyle.Bold, true);
            var glowText = title.gameObject.AddComponent<Outline>();
            glowText.effectColor = new Color(GlowMint.r, GlowMint.g, GlowMint.b, 0.28f);
            glowText.effectDistance = new Vector2(1.5f, -1.5f);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.65f);
            shadow.effectDistance = new Vector2(0, -2);

            Label(box, "调配资金与干员，与同伴协同布防，抵御多波次进攻，直至击败敌方领袖。",
                100, 332, 800, 46, 15, TextMd, TextAnchor.UpperCenter);

            // 登录卡（Web 端 .title-login）
            var card = Node(box, "Login");
            TopLeft(card, 120, 414, 760, 260);
            AddImage(card, Color.white, false, _panelGrad);
            Border(card, Line2);
            Bar(card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -2), new Vector2(328, 0), Mint);

            Label(card, "输入指挥官代号", 28, 20, 300, 20, 12, TextLo, TextAnchor.UpperLeft);
            MakeInput(card, 28, 48, 704, 46);

            Btn(card, "进 入 协 议", 28, 116, 704, 56, () => Show("lobby"),
                new Color32(14, 30, 25, 255), Mint, Mint400, 18);

            var dotRt = Node(card, "StatusDot");
            TopLeft(dotRt, 30, 196, 8, 8);
            AddImage(dotRt, Mint, false, _dot);
            Label(card, "在线 · 延迟 28 ms", 46, 188, 300, 24, 12, TextMd, TextAnchor.MiddleLeft);
            Btn(card, "玩法说明", 520, 184, 90, 28, () => Toast("玩法说明将在后续接入"),
                new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), TextLo, 12);
            Btn(card, "设置", 620, 184, 60, 28, () => Toast("设置页将在后续切片中接入"),
                new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), TextLo, 12);

            Label(page, "v0.4.2 · 项目仓库 · Unity uGUI 预览", 28, 1028, 700, 24, 11, Hex("5D6B65"), TextAnchor.MiddleLeft);
            Label(page, "ESC 收起界面 · 再按恢复", 0, 1028, 1892, 24, 11, Hex("5D6B65"), TextAnchor.MiddleRight);
        }

        void EmblemMark(RectTransform parent, float x, float y, float cell)
        {
            float w = 13 * cell, h = Emblem.Length * cell;
            var rt = Node(parent, "Emblem");
            TopLeft(rt, x, y, w + 52, h);

            Bar(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -10), new Vector2(2, 0), Mint);
            Bar(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -h), new Vector2(12, -h + 2), Mint);
            Bar(rt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-2, -10), new Vector2(0, 0), Mint);
            Bar(rt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -h), new Vector2(0, -h + 2), Mint);

            for (int r = 0; r < Emblem.Length; r++)
            {
                string row = Emblem[r];
                for (int c = 0; c < row.Length; c++)
                {
                    if (row[c] != 'X') continue;
                    bool accent = (r == 6 || r == 7) && (c == 5 || c == 7);
                    float size = cell * (0.45f + 0.35f * (r / (float)(Emblem.Length - 1)));
                    var dotRt = Node(rt, "Dot");
                    TopLeft(dotRt, 26 + c * cell + (cell - size) * 0.5f,
                        r * cell + (cell - size) * 0.5f, size, size);
                    AddImage(dotRt, accent ? GlowMint : new Color(Mint.r, Mint.g, Mint.b, 0.72f), false, _dot);
                }
            }
        }

        // ---------------------------------------------------------------- 大厅（Web 端 lobby）

        void BuildLobby(RectTransform page)
        {
            Header(page, "元界面 · 大厅");

            var side = Node(page, "Side");
            TopLeft(side, 24, 92, 320, 520);
            AddImage(side, Bg1, false);
            Border(side, Line2);

            var avatar = Node(side, "Avatar");
            TopLeft(avatar, 24, 24, 64, 64);
            AddImage(avatar, new Color32(18, 40, 32, 255), false);
            Border(avatar, Mint);
            Label(avatar, "D", 0, 0, 64, 64, 30, Mint, TextAnchor.MiddleCenter, true);

            Label(side, "Dr. Ark", 104, 26, 190, 28, 19, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(side, "等级 42 · 星尘协议", 104, 56, 190, 20, 12, TextLo, TextAnchor.UpperLeft);

            Bar(side, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -112), new Vector2(-24, -111), Line2);

            Label(side, "资金", 24, 128, 100, 18, 11, TextLo, TextAnchor.UpperLeft, true);
            Label(side, "120", 24, 146, 100, 28, 22, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(side, "胜场", 178, 128, 118, 18, 11, TextLo, TextAnchor.UpperLeft, true);
            Label(side, "24 / 9", 178, 146, 118, 28, 22, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);

            Btn(side, "快 速 匹 配", 24, 200, 272, 46, () =>
            {
                _room = 0;
                Show("room");
                Toast("已加入「" + Rooms[0].Name + "」（本地演示）");
            }, new Color32(14, 34, 28, 255), Mint, Mint400, 15);

            Btn(side, "返回标题", 24, 256, 272, 34, () => Show("title"),
                new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), TextLo, 12);

            Bar(side, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 78), new Vector2(-24, 79), Line2);
            Label(side, "P1 · 本地 mock 数据\n尚未连接房间服务器", 24, 438, 272, 44, 11, TextLo, TextAnchor.UpperLeft);

            Label(page, "房间列表", 368, 96, 500, 34, 22, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(page, Spaced("ALLIANCE ROOMS"), 368, 128, 300, 18, 10, Mint, TextAnchor.UpperLeft, true);
            Label(page, "共 " + Rooms.Length + " 个房间", 368, 104, 1300, 24, 11, TextLo, TextAnchor.UpperRight);
            Btn(page, "刷新", 1738, 98, 90, 30, () => Toast("列表已刷新（本地演示）"),
                new Color32(0, 0, 0, 0), Line2, TextLo, 12);

            for (int i = 0; i < Rooms.Length; i++) RoomRow(page, i);
        }

        void RoomRow(RectTransform page, int index)
        {
            var r = Rooms[index];
            var row = Node(page, "Room" + index);
            TopLeft(row, 368, 160 + index * 100, 1460, 88);
            var img = AddImage(row, Bg1, true);
            Border(row, Line2);
            Bar(row, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(2, 0), new Color(Mint.r, Mint.g, Mint.b, 0.55f));

            var btn = row.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = Tint(new Color32(40, 62, 52, 255));
            btn.onClick.AddListener(() =>
            {
                _room = index;
                Show("room");
            });

            Label(row, r.Name, 22, 14, 640, 28, 17, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(row, "房主 " + r.Host, 22, 46, 400, 20, 12, TextLo, TextAnchor.UpperLeft);
            Label(row, "ROOM " + r.Code, 22, 66, 300, 16, 9, new Color(Line3.r, Line3.g, Line3.b, 1), TextAnchor.UpperLeft, true);

            Badge(row, r.Mode, 900, 30, 84, 26, r.Mode == "排位"
                ? new Color32(46, 34, 12, 255) : new Color32(14, 34, 28, 255),
                r.Mode == "排位" ? Amber : Mint);

            Label(row, r.Players + " / 4", 1006, 0, 84, 88, 14, TextMd, TextAnchor.MiddleCenter);
            Label(row, r.Ping + " ms", 1094, 0, 90, 88, 12, TextLo, TextAnchor.MiddleCenter);
            Label(row, "进入 →", 1310, 0, 120, 88, 13, Mint, TextAnchor.MiddleCenter);
        }

        // ---------------------------------------------------------------- 房间（Web 端 room）

        void Show(string screen)
        {
            _titlePage.gameObject.SetActive(screen == "title");
            _lobbyPage.gameObject.SetActive(screen == "lobby");
            _roomPage.gameObject.SetActive(screen == "room");
            if (screen == "room")
            {
                RebuildRoom();
                _roomPage.gameObject.SetActive(true);
            }
            _overlay.gameObject.SetActive(true);
        }

        void RebuildRoom()
        {
            _roomPage.gameObject.SetActive(false);
            Clear(_roomPage);
            var r = Rooms[Mathf.Clamp(_room, 0, Rooms.Length - 1)];

            Header(_roomPage, "大厅 / 房间 " + r.Code);

            var seats = Node(_roomPage, "Seats");
            TopLeft(seats, 24, 92, 440, 560);
            AddImage(seats, Bg1, false);
            Border(seats, Line2);

            Label(seats, "座位", 24, 18, 260, 30, 22, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(seats, Spaced("SQUAD"), 24, 50, 200, 16, 10, Mint, TextAnchor.UpperLeft, true);
            for (int i = 0; i < 4; i++) SeatCard(seats, r, i, 24 + (i % 2) * 200, 84 + (i / 2) * 124);
            Label(seats, "队长为房主；准备状态仅保存在本地（演示）。", 24, 356, 392, 24, 11, TextLo, TextAnchor.UpperLeft);

            var infoTitle = Label(_roomPage, "房间信息", 492, 96, 500, 34, 22, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(_roomPage, Spaced("ROOM INFO"), 492, 128, 300, 18, 10, Mint, TextAnchor.UpperLeft, true);

            var card = Node(_roomPage, "Info");
            TopLeft(card, 492, 160, 720, 270);
            AddImage(card, Color.white, false, _panelGrad);
            Border(card, Line2);

            InfoRow(card, "模式", r.Mode, 22);
            InfoRow(card, "地图", r.Map, 58);
            InfoRow(card, "房间号", r.Code, 94);
            InfoRow(card, "人数", r.Players + " / 4", 130);
            InfoRow(card, "规则", r.Rule, 166);

            Bar(card, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 212), new Vector2(-24, 213), Line2);
            Label(card, "盟约 · 干员 · 资金将在编队切片中接入", 24, 224, 600, 20, 11, TextLo, TextAnchor.UpperLeft);

            Btn(_roomPage, _ready ? "取 消 准 备" : "准 备", 492, 452, 220, 46, () =>
            {
                _ready = !_ready;
                RebuildRoom();
                _roomPage.gameObject.SetActive(true);
            }, _ready ? new Color32(42, 30, 12, 255) : new Color32(14, 34, 28, 255),
                _ready ? Amber : Mint, _ready ? Amber : Mint400, 15);

            Btn(_roomPage, "开 始 行 动", 724, 452, 220, 46,
                () => Toast(_ready ? "P1 演示：房间服务尚未接入" : "请先准备"),
                Bg2, Line2, TextMd, 15);
            Btn(_roomPage, "离开房间", 956, 452, 140, 46, () => Show("lobby"),
                new Color32(0, 0, 0, 0), Line2, TextLo, 13);

            Label(_roomPage, "按 ESC 收起界面，可查看背后的战斗演示。", 492, 528, 700, 24, 11, TextLo, TextAnchor.UpperLeft);
        }

        void SeatCard(RectTransform parent, RoomInfo r, int i, float x, float y)
        {
            var seat = Node(parent, "Seat" + i);
            TopLeft(seat, x, y, 190, 108);
            bool empty = i >= r.Players;
            if (empty)
            {
                var raw = seat.gameObject.AddComponent<RawImage>();
                raw.texture = _stripe;
                raw.uvRect = new Rect(0, 0, 190 / 64f, 108 / 64f);
                raw.raycastTarget = false;
                Border(seat, new Color(Line2.r, Line2.g, Line2.b, 0.7f));
                Label(seat, "空位", 0, 0, 190, 108, 12, TextLo, TextAnchor.MiddleCenter);
                return;
            }

            bool mine = i == 0;
            AddImage(seat, mine ? new Color32(16, 34, 28, 255) : Bg2, false);
            Border(seat, mine ? Mint : Line2);

            string name = mine ? "你" : (i == 1 ? r.Host : (i == 2 ? "Mortis" : "Doloris"));
            bool leader = i <= 1;
            bool ready = mine ? _ready : i != 2;

            Label(seat, name, 14, 12, 160, 26, 15, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            if (leader) Badge(seat, "队长", 14, 44, 52, 20, new Color32(46, 34, 12, 255), Amber);
            else Label(seat, "成员", 14, 44, 100, 20, 11, TextLo, TextAnchor.UpperLeft);

            var dotRt = Node(seat, "ReadyDot");
            TopLeft(dotRt, 14, 78, 8, 8);
            AddImage(dotRt, ready ? Mint : Amber, false, _dot);
            Label(seat, ready ? "已准备" : "未准备", 30, 70, 140, 24, 12, ready ? Mint : Amber, TextAnchor.MiddleLeft);
        }

        void InfoRow(RectTransform card, string k, string v, float y)
        {
            Label(card, k, 24, y, 90, 24, 12, TextLo, TextAnchor.MiddleLeft);
            Label(card, v, 120, y, 570, 24, 14, TextHi, TextAnchor.MiddleLeft);
        }

        // ---------------------------------------------------------------- 顶栏

        void Header(RectTransform page, string crumb)
        {
            var bar = Node(page, "TopBar");
            StretchH(bar, 0, 64);
            AddImage(bar, Bg1, false);
            Bar(bar, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 1), Line2);

            Label(bar, "卫戍协议", 24, 12, 200, 24, 15, TextHi, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Label(bar, Spaced("ALLIANCE"), 24, 34, 200, 16, 10, Mint, TextAnchor.UpperLeft, true);
            Label(bar, crumb, 210, 0, 500, 64, 12, TextLo, TextAnchor.MiddleLeft);

            Label(bar, "房间", 640, 0, 60, 64, 13, Mint, TextAnchor.MiddleCenter);
            Bar(bar, new Vector2(0, 0), new Vector2(0, 0), new Vector2(640, 0), new Vector2(700, 2), Mint);
            Label(bar, "战绩", 706, 0, 60, 64, 13, TextLo, TextAnchor.MiddleCenter);
            Label(bar, "仓库", 772, 0, 60, 64, 13, TextLo, TextAnchor.MiddleCenter);

            Label(bar, "ESC 收起界面 · 再按恢复", 0, 0, 1896, 64, 11, TextLo, TextAnchor.MiddleRight);
        }

        // ---------------------------------------------------------------- 交互 / 工具

        void Toast(string message, float seconds = 1.8f)
        {
            if (_toast == null) return;
            _toast.text = message;
            _toastRoot.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + seconds;
        }

        void MakeInput(RectTransform parent, float x, float y, float w, float h)
        {
            var rt = Node(parent, "Input");
            TopLeft(rt, x, y, w, h);
            var img = AddImage(rt, new Color32(8, 12, 10, 255), true);
            Border(rt, Line3);

            var textRt = Node(rt, "Text");
            Full(textRt);
            textRt.offsetMin = new Vector2(14, 0);
            textRt.offsetMax = new Vector2(-14, 0);
            var text = textRt.gameObject.AddComponent<Text>();
            text.font = _cjk;
            text.fontSize = 16;
            text.color = TextHi;
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            text.raycastTarget = false;

            var phRt = Node(rt, "Placeholder");
            Full(phRt);
            phRt.offsetMin = new Vector2(14, 0);
            phRt.offsetMax = new Vector2(-14, 0);
            var ph = phRt.gameObject.AddComponent<Text>();
            ph.font = _cjk;
            ph.fontSize = 16;
            ph.color = new Color(TextLo.r, TextLo.g, TextLo.b, 0.7f);
            ph.alignment = TextAnchor.MiddleLeft;
            ph.text = "输入指挥官代号（演示可留空）";
            ph.raycastTarget = false;

            var input = rt.gameObject.AddComponent<InputField>();
            input.targetGraphic = img;
            input.textComponent = text;
            input.placeholder = ph;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 16;
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        static void Full(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static void StretchH(RectTransform rt, float top, float height)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, -top - height);
            rt.offsetMax = new Vector2(0, -top);
        }

        static void Bar(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
        {
            var rt = Node(parent, "Bar");
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            AddImage(rt, color, false);
        }

        static void Border(RectTransform rt, Color color)
        {
            Bar(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -1), Vector2.zero, color);
            Bar(rt, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 1), color);
            Bar(rt, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(1, 0), color);
            Bar(rt, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-1, 0), Vector2.zero, color);
        }

        static Image AddImage(RectTransform rt, Color color, bool raycast, Sprite sprite = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            img.raycastTarget = raycast;
            return img;
        }

        Text Label(RectTransform parent, string text, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor, bool display = false,
            FontStyle style = FontStyle.Normal, bool rich = false)
        {
            var rt = Node(parent, "Label");
            TopLeft(rt, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = display ? _display : _cjk;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = rich;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }

        Button Btn(RectTransform parent, string text, float x, float y, float w, float h,
            Action click, Color bg, Color border, Color textColor, int size = 14)
        {
            var rt = Node(parent, "Btn");
            TopLeft(rt, x, y, w, h);
            var img = AddImage(rt, bg, true);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = Tint(new Color32(42, 66, 55, 255));
            btn.onClick.AddListener(() => click());

            Label(rt, text, 0, 0, w, h, size, textColor, TextAnchor.MiddleCenter);
            if (border.a > 0f) Border(rt, border);
            return btn;
        }

        void Badge(RectTransform parent, string text, float x, float y, float w, float h, Color bg, Color fg)
        {
            var rt = Node(parent, "Badge");
            TopLeft(rt, x, y, w, h);
            AddImage(rt, bg, false);
            Border(rt, new Color(fg.r, fg.g, fg.b, 0.55f));
            Label(rt, text, 0, 0, w, h, 11, fg, TextAnchor.MiddleCenter);
        }

        void Corner(RectTransform parent, float size, float inset, bool right, bool bottom)
        {
            var color = new Color(Line3.r, Line3.g, Line3.b, 0.9f);
            float ax = right ? 1f : 0f;
            float ay = bottom ? 0f : 1f;
            float px = right ? -inset : inset;
            float py = bottom ? inset : -inset;

            var h = Node(parent, "CornerH");
            h.anchorMin = h.anchorMax = new Vector2(ax, ay);
            h.pivot = new Vector2(ax, ay);
            h.anchoredPosition = new Vector2(px, py);
            h.sizeDelta = new Vector2(size, 2);
            AddImage(h, color, false);

            var v = Node(parent, "CornerV");
            v.anchorMin = v.anchorMax = new Vector2(ax, ay);
            v.pivot = new Vector2(ax, ay);
            v.anchoredPosition = new Vector2(px, py);
            v.sizeDelta = new Vector2(2, size);
            AddImage(v, color, false);
        }

        void Cross(RectTransform parent, float ax, float ay)
        {
            var color = new Color(Mint.r, Mint.g, Mint.b, 0.35f);
            var v = Node(parent, "Cross");
            v.anchorMin = v.anchorMax = new Vector2(ax, 1f - ay);
            v.pivot = new Vector2(0.5f, 0.5f);
            v.sizeDelta = new Vector2(1, 14);
            AddImage(v, color, false);
            var h = Node(parent, "Cross");
            h.anchorMin = h.anchorMax = new Vector2(ax, 1f - ay);
            h.pivot = new Vector2(0.5f, 0.5f);
            h.sizeDelta = new Vector2(14, 1);
            AddImage(h, color, false);
        }

        static string Spaced(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        static ColorBlock Tint(Color highlighted)
        {
            var c = ColorBlock.defaultColorBlock;
            c.normalColor = new Color(0.86f, 0.89f, 0.87f);
            c.highlightedColor = Color.white;
            c.pressedColor = new Color(0.68f, 0.74f, 0.70f);
            c.selectedColor = new Color(0.86f, 0.89f, 0.87f);
            c.fadeDuration = 0.06f;
            return c;
        }
    }
}
