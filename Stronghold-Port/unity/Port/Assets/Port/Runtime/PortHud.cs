// unity/Port/Assets/Port/Runtime/PortHud.cs
//
// 只读 HUD：时间 / 波次击杀 / 错误数 / 结算状态；空格暂停、R 重开、1/2/3 切速度。
// 用 IMGUI 实现，避免首期引入 UI 预制体与图集；OnGUI 只在有图形设备时绘制。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public sealed class PortHud : MonoBehaviour
    {
        public PortBattleHost host;

        // 颂乐人偶：Fever 期间把成员的技力条换成全员共用的玫红条（PortBattleHost.SetSpBar）。
        readonly HashSet<int> _feverBarIds = new HashSet<int>();
        static readonly string[] FeverChars =
        {
            "char_4182_oblvns", "char_4183_mortis", "char_4184_dolris", "char_4185_amoris", "char_4186_tmoris",
        };

        void Awake()
        {
            if (host == null) host = GetComponent<PortBattleHost>();
        }

        static bool IsFeverMember(Unit u)
        {
            if (u == null || u.def == null) return false;
            string cid = Convert.ToString(KitShared.Get(u.def, "charId"));
            for (int i = 0; i < FeverChars.Length; i++) if (FeverChars[i] == cid) return true;
            return false;
        }

        /// <summary>Fever 期间同步成员技力条替换；Fever 结束一次性清掉。</summary>
        void SyncFeverBars()
        {
            var b = host != null ? host.Battle : null;
            if (b == null || b.players.Count == 0) return;
            var p = b.players[0];
            if (p.feverActive)
            {
                double k = Math.Max(0, Math.Min(1, (p.feverUntil - b.time) / 20.0)); // AveMujicaFever.DURATION
                foreach (var u in b.units)
                {
                    if (u == null || !u.alive || u.kind != "op" || u.side == "enemy") continue;
                    if (!Equals(u.ownerId, p.playerId) || !IsFeverMember(u)) continue;
                    host.SetSpBar(u.id, new Dictionary<string, object>
                    {
                        { "fill", k }, { "tint", 0xEB3F74 },
                    });
                    _feverBarIds.Add(u.id);
                }
            }
            else if (_feverBarIds.Count > 0)
            {
                foreach (var id in _feverBarIds) host.SetSpBar(id, null);
                _feverBarIds.Clear();
            }
        }

        void Update()
        {
            if (host == null || host.Battle == null) return;
            if (host.PrepActive)
            {
                // 准备阶段：Tab 轮换手牌、方向键转向、Enter 开战（左键点棋盘在 host.Update 里落子）
                if (Input.GetKeyDown(KeyCode.Tab)) host.CycleHand(1);
                if (Input.GetKeyDown(KeyCode.LeftBracket)) host.MoveHand(-1);
                if (Input.GetKeyDown(KeyCode.RightBracket)) host.MoveHand(1);
                if (Input.GetKeyDown(KeyCode.UpArrow)) host.RotateFacing("UP");
                if (Input.GetKeyDown(KeyCode.RightArrow)) host.RotateFacing("RIGHT");
                if (Input.GetKeyDown(KeyCode.DownArrow)) host.RotateFacing("DOWN");
                if (Input.GetKeyDown(KeyCode.LeftArrow)) host.RotateFacing("LEFT");
                if (Input.GetKeyDown(KeyCode.X)) host.WithdrawSelected();
                if (Input.GetKeyDown(KeyCode.G)) host.SellSelected();
                if (Input.GetKeyDown(KeyCode.R)) host.RefreshShop();
                if (Input.GetKeyDown(KeyCode.U)) host.LevelUpShop();
                if (Input.GetKeyDown(KeyCode.Alpha1)) host.BuyOffer(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) host.BuyOffer(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) host.BuyOffer(2);
                if (Input.GetKeyDown(KeyCode.Alpha4)) host.BuyOffer(3);
                if (Input.GetKeyDown(KeyCode.Alpha5)) host.BuyOffer(4);
                if (Input.GetKeyDown(KeyCode.Return)) host.StartBattle();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Space)) host.paused = !host.paused;
            if (Input.GetKeyDown(KeyCode.R)) host.Restart();
            if (Input.GetKeyDown(KeyCode.Return) && host.Battle.finished) host.Restart();
            if (Input.GetKeyDown(KeyCode.Alpha1)) host.speed = 0.5f;
            if (Input.GetKeyDown(KeyCode.Alpha2)) host.speed = 1f;
            if (Input.GetKeyDown(KeyCode.Alpha3)) host.speed = 2f;
            if (Input.GetKeyDown(KeyCode.Alpha4)) host.speed = 4f;
            SyncFeverBars();
            host.SyncFeverBgm();
        }

        /// <summary>HUD 第一行文本（冒烟可直接断言）。</summary>
        public string Summary()
        {
            var b = host != null ? host.Battle : null;
            if (b == null) return "battle: (loading)";
            return "t=" + b.time.ToString("0.0") + "s  killed=" + b.killed + "/" + b.total
                + "  leaks=" + b.leakedInTotal
                + "  errors=" + (int)b.errorCount
                + (host.BossLike && b.sharedBoss != null
                    ? "  boss=" + Math.Ceiling(host.BossHp) + "/" + Math.Ceiling(host.BossMax) : "")
                + (b.players.Count > 0 ? "  dp=" + Math.Floor(b.players[0].dp) : "")
                + "  foes=" + AliveEnemies(b)
                + "  ops=" + host.DeployedCount + "/" + AllyOps(b)
                + (b.finished ? "  [" + b.reason + "]  hash=" + ShortHash(host.ResultHash) : "")
                + (host.WorkshopPacks.Count > 0 ? "  ws=" + host.WorkshopPacks.Count : "")
                + (host.WorkshopErrors.Count > 0 ? " wsErr=" + host.WorkshopErrors.Count : "")
                + (host.ViewKind == "unite" && b.started ? UniteSummary(b) : "")
                + (host.PrepActive ? "  PREP " + host.Hand.Count : "")
                + (host.paused ? "  PAUSED" : "");
        }

        /// <summary>准备阶段的提示行（选中的手牌干员 / 操作键；非准备阶段为空）。</summary>
        public string PrepLine()
        {
            if (host == null || !host.PrepActive) return "";
            var u = host.HandUnit;
            var cap = "  cap " + host.DeployedCount + "/" + host.deployCap + "  gold " + host.gold;
            if (u == null) return "prep: all deployed" + cap + "  Enter=start";
            var name = string.IsNullOrEmpty(u.name) ? u.defId : u.name;
            return "prep: " + name + " (" + (host.HandPosition(u) ?? "?") + " " + u.dir + ")" + cap
                + "  Tab=next  []=order  arrows=facing  click=deploy  X=withdraw  G=sell  Enter=start";
        }

        /// <summary>准备阶段的手牌列表（当前选中带 *；非准备阶段为空串）。</summary>
        public string HandLine()
        {
            if (host == null || !host.PrepActive) return "";
            if (host.Hand.Count == 0) return "hand: (empty)";
            var parts = new List<string>();
            foreach (var u in host.Hand)
            {
                var name = string.IsNullOrEmpty(u.name) ? u.defId : u.name;
                parts.Add(u == host.HandUnit ? name + "*" : name);
            }
            return "hand: " + string.Join(", ", parts);
        }

        /// <summary>准备阶段的货架（名字 + 价格；非准备阶段为空串）。</summary>
        public string ShopLine()
        {
            if (host == null || !host.PrepActive) return "";
            if (host.ShopOffers.Count == 0) return "shop: (empty)  R=refresh " + host.shopRefreshCost + "g";
            var parts = new List<string>();
            for (int i = 0; i < host.ShopOffers.Count; i++)
                parts.Add((i + 1) + ")" + host.OfferName(i) + " " + host.OfferPrice(i) + "g");
            return "shop: " + string.Join("  ", parts) + "   R=refresh " + host.shopRefreshCost + "g";
        }

        /// <summary>场上还活着的敌人（含未出场的不算）。</summary>
        static int AliveEnemies(Battle b)
        {
            int n = 0;
            foreach (var e in b.enemies) if (e != null && e.alive) n++;
            return n;
        }

        /// <summary>这一场己方干员总数（HUD 的 ops 分母）。</summary>
        static int AllyOps(Battle b)
        {
            int n = 0;
            foreach (var u in b.allyUnits) if (u.kind == "op") n++;
            return n;
        }

        /// <summary>联防模式每位玩家还剩多少敌人（`Spec.UniteLeft` 的摘要）。</summary>
        static string UniteSummary(Battle b)
        {
            var left = Spec.UniteLeft(b);
            if (left == null || left.Count == 0) return "";
            var parts = new List<string>();
            foreach (var kv in left) parts.Add(kv.Key + "=" + (int)KitShared.Num(kv.Value, 0));
            return "  left " + string.Join(" ", parts);
        }

        /// <summary>结算面板的文本行（`Battle.Result()` + `Spec.ResultDigest`；未结束为空数组）。</summary>
        public string[] ResultLines()
        {
            var lines = new List<string>();
            if (host == null || host.Result == null) return lines.ToArray();
            var r = host.Result;
            lines.Add("RESULT " + Convert.ToString(KitShared.Get(r, "reason"))
                + "   t=" + KitShared.Num(KitShared.Get(r, "time"), 0).ToString("0.0") + "s"
                + "   killed=" + KitShared.Num(KitShared.Get(r, "killed"), 0) + "/" + KitShared.Num(KitShared.Get(r, "total"), 0)
                + "   resolved=" + KitShared.Num(KitShared.Get(r, "resolved"), 0));
            if (KitShared.Get(r, "perPlayer") is Dictionary<string, object> per)
            {
                foreach (var kv in per)
                {
                    var pp = kv.Value as Dictionary<string, object>;
                    lines.Add("  " + kv.Key
                        + "  dmg=" + KitShared.Num(KitShared.Get(pp, "damageDealt"), 0)
                        + "  heal=" + KitShared.Num(KitShared.Get(pp, "healingDone"), 0)
                        + "  leaked=" + KitShared.Num(KitShared.Get(pp, "leakedInTotal"), 0)
                        + "  deaths=" + KitShared.Num(KitShared.Get(pp, "deaths"), 0)
                        + "  perfect=" + (Json.Truthy(KitShared.Get(pp, "perfect")) ? "yes" : "no"));
                }
            }
            lines.Add("digest " + host.ResultHash);
            return lines.ToArray();
        }

        /// <summary>选中单位的详情（名称 / 三维 / 技能 / 站位；未选中为空数组）。</summary>
        public string[] Detail()
        {
            var lines = new List<string>();
            var u = host != null ? host.SelectedUnit : null;
            if (u == null) return lines.ToArray();
            lines.Add((string.IsNullOrEmpty(u.name) ? u.defId : u.name) + "  #" + u.id + "  " + u.kind + "  " + u.side);
            var s = u.s;
            lines.Add("hp " + Math.Ceiling(u.hp) + "/" + s.maxHp
                + "   atk " + Math.Round(s.atk) + "   def " + Math.Round(s.def) + "   res " + Math.Round(s.res)
                + "   aspd " + Math.Round(s.aspd) + "   block " + Math.Round(s.blockCnt));
            if (u.skill != null && !u.skill.noSkill)
            {
                lines.Add("skill " + (string.IsNullOrEmpty(u.skill.name) ? (u.skill.id ?? "-") : u.skill.name)
                    + "   sp " + Math.Floor(u.skill.sp) + "/" + Math.Floor(u.skill.spCost)
                    + (u.skill.active ? "   ACTIVE" : ""));
            }
            lines.Add("tile " + Math.Round(u.y) + "," + Math.Round(u.x) + "   facing " + u.facing + "   " + u.motion);
            int flags = Snapshot.FlagsOf(u);
            var names = new List<string>();
            foreach (var f in FLAG_NAMES) if ((flags & f.bit) != 0) names.Add(f.name);
            if (names.Count > 0) lines.Add("status " + string.Join(", ", names));
            return lines.ToArray();
        }

        static readonly (int bit, string name)[] FLAG_NAMES =
        {
            (Snapshot.UF.BLOCKED, "blocked"), (Snapshot.UF.STUNNED, "stunned"), (Snapshot.UF.FROZEN, "frozen"),
            (Snapshot.UF.STEALTH, "stealth"), (Snapshot.UF.SKILL, "skill"), (Snapshot.UF.SHIELD, "shield"),
            (Snapshot.UF.INVULN, "invuln"), (Snapshot.UF.COLD, "cold"), (Snapshot.UF.SLEEP, "sleep"),
            (Snapshot.UF.FLYING, "flying"),
        };

        static string ShortHash(string h)
            => string.IsNullOrEmpty(h) ? "-" : (h.Length > 8 ? h.Substring(0, 8) : h);

        // ---- 选中菱形（ui/underframe.js 的几何 + 鼠标操作）--------------------------------------------------

        /// <summary>HUD 根字号（1920×1080 时 100 px），按屏幕高度缩放。</summary>
        float Rem => Mathf.Max(10f, Screen.height * (100f / 1080f));

        /// <summary>选中的是场上己方干员且处于准备阶段（可以撤退 / 出售）。</summary>
        public bool CanAct => host != null && host.PrepActive && host.SelectedUnit != null
            && host.SelectedUnit.deployed && host.SelectedUnit.kind == "op" && host.SelectedUnit.side == "ally";

        /// <summary>
        /// 选中棋子的操作按钮（`sell` = 出售，否则撤退）：位置按 `UiUnderframe.UnderframeRect` 的菱形框算，
        /// 与 web 的 `.uframe__btn--sell / --retreat` 一致（25 % / 75 % 处，往上 90 % 的底板）。不可操作返回 null。
        /// </summary>
        public UnityEngine.Rect? ActionButton(bool sell)
        {
            if (!CanAct) return null;
            var u = host.SelectedUnit;
            var p = host.Proj.Project(u.tileC, u.tileR, 0);
            double rem = Rem;
            var g = KitShared.M("x", p.x, "y", p.y, "s", p.s);
            var box = UiUnderframe.UnderframeRect(g, rem);   // 菱形 + 按钮的整体矩形（null = 投影不合法）
            if (box == null) return null;
            double half = p.s > 0 ? p.s * 1.05 : 64;
            double q = half / 2;
            double plate = rem * 0.56;
            double left = sell ? p.x + q - 0.2 * plate : p.x - q - 0.8 * plate;
            double top = p.y - q - plate;
            return new UnityEngine.Rect((float)left, (float)top, (float)plate, (float)plate);
        }

        // ---- 图标（资源树里的真实贴图：assets.json 的角色头像 / 立绘、敌人图标）----------------------------

        Dictionary<string, object> Assets
            => host != null && host.Tables != null && host.Tables.TryGetValue("assets", out var a)
                ? a as Dictionary<string, object> : null;

        Dictionary<string, object> ChessDef(Unit u)
        {
            var tables = host != null ? host.Tables : null;
            if (tables == null || u == null || u.defId == null) return null;
            return tables.TryGetValue("chess", out var c) && c is Dictionary<string, object> chess
                && chess.TryGetValue(u.defId, out var d) ? d as Dictionary<string, object> : null;
        }

        /// <summary>手牌 / 商店用的方形图标（干员头像，敌人用图标）。</summary>
        Texture2D IconOf(Unit u)
        {
            var assets = Assets;
            if (assets == null || u == null) return null;
            return PortAssets.Texture(u.side == "ally"
                ? AssetUrls.ChessAvatarUrl(assets, ChessDef(u))
                : AssetUrls.EnemyIconUrl(assets, u.defId));
        }

        /// <summary>详情面板用的立绘（干员立绘，敌人退回图标）。</summary>
        Texture2D PortraitOf(Unit u)
        {
            var assets = Assets;
            if (assets == null || u == null) return null;
            return PortAssets.Texture(u.side == "ally"
                ? AssetUrls.ChessPortraitUrl(assets, ChessDef(u))
                : AssetUrls.EnemyIconUrl(assets, u.defId));
        }

        /// <summary>鼠标下地块的一行信息（拾取用的 groundTile：row/col、地形、通行、可部署档位）。</summary>
        public string TileLine()
        {
            var g = host != null ? host.HoverGround : null;
            if (g == null) return "";
            var t = host.Board != null ? host.Board.Tile(g.row, g.col) : null;
            if (t == null) return "";
            return "tile " + g.row + "," + g.col + "  " + t.key
                + "  h=" + t.height + "  pass=" + t.pass
                + "  deploy=" + (host.HoverDeploy ?? "-");
        }

        /// <summary>选中单位的信息（render/pick.js 的拾取结果）。</summary>
        public string Selection()
        {
            var u = host != null ? host.SelectedUnit : null;
            if (u == null) return "sel: -";
            return "sel #" + u.id + "  " + (u.side == "enemy" ? "enemy" : u.kind)
                + "  hp " + System.Math.Ceiling(u.hp) + "/" + u.maxHp
                + "  sp " + System.Math.Floor(u.skill != null && !u.skill.noSkill ? u.skill.sp : 0)
                + "/" + System.Math.Floor(u.skill != null && !u.skill.noSkill ? u.skill.spCost : 0)
                + (host.RangePreviewCount > 0 ? "  range=" + host.RangePreviewCount : "");
        }

        /// <summary>官方 Fever HUD 贴图（官方 `arts/ui/[uc]battlecommon` 导出：音符图标 / 圆形光晕 / 玫红填充条）。</summary>
        static Texture2D FeverArt(string file)
            => PortAssets.Texture("/assets/local/ui/fever/" + file);

        /// <summary>颂乐人偶的共享 Fever 条（积攒 0..450；Fever 中显示剩余秒数与五人人声标记）。</summary>
        void DrawFeverBar()
        {
            var b = host != null ? host.Battle : null;
            if (b == null || b.players.Count == 0) return;
            var p = b.players[0];
            if (!p.hasFever) return;
            double k = p.feverActive
                ? Math.Max(0, Math.Min(1, (p.feverUntil - b.time) / 20.0))
                : Math.Max(0, Math.Min(1, p.fever / 450.0));
            float w = 260f, h = 10f;
            float x = (Screen.width - w) / 2f, y = 10f;
            GUI.Box(new UnityEngine.Rect(x - 34, y - 3, w + 40, h + 23), GUIContent.none);
            // 官方贴图：积攒期用 prepare 音符，Fever 中用实心音符；光晕垫在图标后面
            var note = FeverArt(p.feverActive ? "bg_fever.png" : "bg_fever_prepare.png");
            var glow = FeverArt("fever_circle_light.png");
            var fill = FeverArt("sprite_fever_full.png");
            float iw = 26f, ih = 26f;
            float ix = x - 30f, iy = y + 4f;
            var old = GUI.color;
            if (glow != null)
            {
                GUI.color = new Color(0.937f, 0.25f, 0.455f, p.feverActive ? 0.85f : 0.45f);
                GUI.DrawTexture(new UnityEngine.Rect(ix - 10f, iy - 10f, iw + 20f, ih + 20f), glow, ScaleMode.ScaleToFit);
            }
            GUI.color = old;
            if (note != null) GUI.DrawTexture(new UnityEngine.Rect(ix, iy, iw, ih), note, ScaleMode.ScaleToFit);
            var st = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold };
            st.normal.textColor = p.feverActive ? new Color(1f, 0.55f, 0.75f) : new Color(0.85f, 0.6f, 0.7f);
            string label = p.feverActive
                ? "FEVER  " + Math.Ceiling(k * 20) + "s" + (p.feverFull ? "  VOCAL" : "")
                : "FEVER  " + Math.Floor(p.fever) + " / 450";
            GUI.Label(new UnityEngine.Rect(x, y - 1, w, 16), label, st);
            GUI.color = new Color(0.35f, 0.12f, 0.2f, 0.9f);
            GUI.DrawTexture(new UnityEngine.Rect(x, y + 15, w, h), Texture2D.whiteTexture);
            GUI.color = p.feverActive ? new Color(1f, 1f, 1f, 1f) : new Color(0.8f, 0.5f, 0.62f, 0.9f);
            GUI.DrawTexture(new UnityEngine.Rect(x, y + 15, w * (float)k, h), fill != null ? fill : Texture2D.whiteTexture);
            GUI.color = old;
        }

        void OnGUI()
        {
            if (host == null || host.Battle == null) return;
            DrawFeverBar();
            var style = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            GUI.Box(new UnityEngine.Rect(6, 6, 520, 96), GUIContent.none);
            GUI.Label(new UnityEngine.Rect(14, 10, 440, 20), Summary(), style);
            var prep = PrepLine();
            GUI.Label(new UnityEngine.Rect(14, 32, 440, 20),
                prep.Length > 0 ? prep : "space=pause  R=restart  1..4=speed (x" + host.speed + ")", style);
            var handLine = HandLine();
            GUI.Label(new UnityEngine.Rect(14, 54, 500, 20), handLine.Length > 0 ? handLine : Selection(), style);

            // 手牌：真实头像条（选中项描框）
            float detailTop = 108f;
            if (host.PrepActive && host.Hand.Count > 0)
            {
                GUI.Box(new UnityEngine.Rect(6, 104, 520, 52), GUIContent.none);
                float x = 10f;
                foreach (var u in host.Hand)
                {
                    if (u == host.HandUnit) GUI.Box(new UnityEngine.Rect(x - 2, 106, 44, 44), GUIContent.none);
                    var icon = IconOf(u);
                    if (icon != null) GUI.DrawTexture(new UnityEngine.Rect(x, 110, 40, 40), icon, ScaleMode.ScaleToFit);
                    x += 46f;
                }
                detailTop = 162f;
            }

            var detail = Detail();
            if (detail.Length > 0)
            {
                float dh = 16f * detail.Length + 12f;
                var dbox = new UnityEngine.Rect(6, detailTop, 560, dh);
                GUI.Box(dbox, GUIContent.none);
                float dy = detailTop + 6f;
                foreach (var line in detail)
                {
                    GUI.Label(new UnityEngine.Rect(14, dy, 460, 18), line, style);
                    dy += 16f;
                }
                var portrait = PortraitOf(host.SelectedUnit);
                if (portrait != null)
                    GUI.DrawTexture(new UnityEngine.Rect(dbox.xMax - 88f, dbox.y + 6f, 80f, 80f), portrait, ScaleMode.ScaleToFit);
            }

            var tile = TileLine();
            if (tile.Length > 0)
            {
                var tbox = new UnityEngine.Rect(Screen.width - 386, 6, 380, 30);
                GUI.Box(tbox, GUIContent.none);
                GUI.Label(new UnityEngine.Rect(tbox.x + 8, tbox.y + 6, tbox.width - 16, 20), tile, style);
            }

            // 准备阶段的商店栏（头像卡 / 资金 / 升级 / 刷新）
            PortShopBar.Draw(host);

            // 选中菱形的两个操作按钮（鼠标）：撤退 / 出售 +N
            if (CanAct)
            {
                var btn = new GUIStyle(GUI.skin.button) { fontSize = 12 };
                var retreat = ActionButton(false);
                var sell = ActionButton(true);
                if (retreat.HasValue && GUI.Button(retreat.Value, "撤退", btn)) host.WithdrawSelected();
                if (sell.HasValue && GUI.Button(sell.Value, "+" + host.SellPrice(host.SelectedUnit), btn)) host.SellSelected();
            }

            var lines = ResultLines();
            if (lines.Length == 0) return;
            float h = 16f * lines.Length + 34f;
            var box = new UnityEngine.Rect(6, Screen.height - h - 6, 560, h);
            GUI.Box(box, GUIContent.none);
            float y = box.y + 8;
            foreach (var line in lines)
            {
                GUI.Label(new UnityEngine.Rect(14, y, 544, 18), line, style);
                y += 16f;
            }
            GUI.Label(new UnityEngine.Rect(14, y, 544, 18), "Enter=R restart", style);
        }
    }
}
