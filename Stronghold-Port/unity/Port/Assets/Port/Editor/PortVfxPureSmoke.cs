// unity/Port/Assets/Port/Editor/PortVfxPureSmoke.cs
//
// Unity 层接线冒烟：确认移植到 Stronghold.Sim 的 vfx 纯数据模块能在 Unity(Mono) 下用真实 StreamingAssets 数据运行
// （棋盘解析、pen 分区/落位、网格四边形、剪辑表、头顶高度、图集常量）。
//
// 批处理：
//   node tools/sync-unity-data.mjs
//   Unity.exe -batchmode -nographics -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortVfxPureSmoke.Run
using System;
using System.Collections.Generic;
using System.Linq;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortVfxPureSmoke
    {
        public static void Run()
        {
            try
            {
                var tables = PortData.LoadStreaming();
                var stage = PortData.Stage(tables, PortDemoSpec.WavesStage);

                var grid = VfxTiles.ParseStage(stage);
                int rows = grid.Size()[0], cols = grid.Size()[1];
                Check(rows == 19 && cols == 21, "grid size " + rows + "x" + cols);

                int drawn = 0, playable = 0;
                foreach (var rowRaw in grid.Rows)
                    foreach (var tRaw in (List<object>)rowRaw)
                    {
                        var t = (Dictionary<string, object>)tRaw;
                        if (Json.Truthy(t["drawn"])) drawn++;
                        if (Json.Truthy(t["playable"])) playable++;
                    }
                Check(drawn > 0, "drawn=" + drawn);
                Check(playable > 0 && playable < drawn, "playable=" + playable);

                var quads = VfxTiles.BuildTileQuads(grid, new Dictionary<string, object>(StringComparer.Ordinal));
                Check(quads.Count > 0, "tile quads");

                var zonesReal = VfxPen.PenZones(stage);
                Check(zonesReal.Zones.Count == 2, "real pen zones=" + zonesReal.Zones.Count);
                Check(VfxTiles.PenRects(stage).Count > 0, "real pen rect");

                // 真实关卡的 pen 区可能是全禁行格（本 demo 就是），落位逻辑用合成 pen 验证。
                var srows = new List<object>();
                for (int r = 0; r < 19; r++)
                {
                    var a = new char[21];
                    for (int c = 0; c < 21; c++) a[c] = r >= 14 && r <= 18 && c >= 7 && c <= 13 ? 'f' : '#';
                    srows.Add(new string(a));
                }
                var stage2 = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rows"] = srows,
                    ["tiles"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["f"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["tileKey"] = "tile_floor", ["passable"] = "ALL",
                        },
                    },
                };
                var zones = VfxPen.PenZones(stage2);
                Check(zones.Lower.Tiles.Count > 0 && zones.Upper.Tiles.Count > 0,
                    "pen zones " + zones.Lower.Tiles.Count + "/" + zones.Upper.Tiles.Count);

                var list = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["enemyKey"] = "smoke_a", ["count"] = 3.0, ["gate"] = "lower", ["t"] = 0.0,
                    },
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["enemyKey"] = "smoke_b", ["count"] = 2.0, ["gate"] = "upper", ["t"] = 1.0,
                    },
                };
                var layout = VfxPen.LayoutPen(list, new VfxPen.LayoutOpts { stage = stage2 });
                Check(layout.Figures.Count == 5, "figures=" + layout.Figures.Count);
                foreach (var f in layout.Figures)
                    Check(VfxPen.InPen(f.Row, f.Col), "figure outside pen: " + f.Row + "," + f.Col);

                var clips = VfxUnits.PlayedClips(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["idle"] = "I", ["move"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["begin"] = "MB", ["loop"] = "ML", ["end"] = "ME",
                    },
                });
                Check(clips.Count == 4, "clips=" + clips.Count);

                double head = VfxUnits.HeadTilesForUnit(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["isEnemy"] = false,
                });
                Check(Math.Abs(head - Style.UNIT["headroom"]) < 1e-12, "head=" + head);

                Check(VfxTextures.RingArcIndex(0.5) == 24, "ringArc");
                Check(VfxTextures.MATERIALS.Length == 48, "materials=" + VfxTextures.MATERIALS.Length);

                // prepfield：官方 boss 变换（row − 7 / 20 − c）、tilesToDisp 裁剪、领袖站位。
                var bossL = VfxPrepField.BossPrepField("L");
                var bossR = VfxPrepField.BossPrepField("R");
                var dl = bossL.ToDisp(7, 0);
                Check(dl[0] == 0 && dl[1] == 0, "bossL disp " + dl[0] + "," + dl[1]);
                var dr = bossR.ToDisp(7, 3);
                Check(dr[0] == 0 && dr[1] == 17, "bossR disp " + dr[0] + "," + dr[1]);
                Check(Equals(VfxPrepField.MirrorDir("right"), "LEFT"), "mirrorDir");
                var kept = VfxPrepField.TilesToDisp(bossL, new List<object>
                {
                    new List<object> { 7.0, 3.0 }, new List<object> { 13.0, 0.0 },
                    new List<object> { 6.0, 0.0 }, new List<object> { 0.0, 0.0 },
                });
                Check(kept.Count == 2, "tilesToDisp kept=" + kept.Count);
                var stand = VfxPrepField.LeaderStand(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["boss"] = true, ["enemyKey"] = "smoke", ["start"] = new List<object> { 1.0, 2.0 },
                    },
                }, _ => null, null);
                Check(stand != null && stand.row == 1 && stand.col == 2, "leader stand");

                // board3d/atlas：面表 / tiles.json 覆盖 / 四角 UV / 侧面裁切 / tint。
                Check(VfxBoardAtlas.SURFACES.Count == 36, "surfaces=" + VfxBoardAtlas.SURFACES.Count);
                var uvTable = VfxBoardAtlas.ResolveUvTable(null);
                Check(uvTable["concrete"].src == "D" && uvTable["hazardX"].src == "common", "atlas sources");
                var uv8 = VfxBoardAtlas.SurfaceUV(uvTable["concrete"], null, 2);
                Check(uv8.Length == 8 && uv8[0] == (256.0 + 2) / 2048.0, "surfaceUV u0");
                var side = VfxBoardAtlas.SideRect(uvTable["goldSide"], 2, 1);
                Check(side[3] < 1 && side[0] == 0 && side[1] == 0 && side[2] == 1, "side rect");
                var tint = VfxBoardAtlas.TintRgb("#ff8000");
                Check(tint[0] == 1 && Math.Abs(tint[1] - 128.0 / 255.0) < 1e-12 && tint[2] == 0, "tintRgb");

                // board3d/layout：分区 / 分类 / 整块网格（真实 demo 关卡）。
                var areaNormal = VfxBoardLayout.AreaFor("normal");
                Check(areaNormal.Count == 2 && areaNormal[0].r0 == 6 && areaNormal[1].r1 == 18, "areaFor normal");
                var bb = VfxBoardLayout.BuildBoard(stage, new BoardBuildOpts());
                Check(bb.tiles > 0 && bb.buckets.board.vertexCount > 0, "board tiles=" + bb.tiles);
                Check(bb.gates.Count > 0, "gates=" + bb.gates.Count);
                Check(bb.edges.Count > 0, "edges=" + bb.edges.Count);
                Check(bb.bounds[1] > bb.bounds[0] && bb.bounds[3] > bb.bounds[2], "bounds");
                var tubeGeom = new BoardGeom();
                VfxBoardLayout.Tube(tubeGeom, new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, 0.05);
                Check(tubeGeom.VertexCount == 80, "tube verts=" + tubeGeom.VertexCount);
                var objMesh = VfxBoardObj.ParseObj("v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");
                Check(objMesh != null && objMesh.position.Length == 9 && objMesh.index.Length == 3
                    && objMesh.normal == null, "obj parse");
                Check(VfxBoardObj.ParseObj("") == null, "obj empty");
                Check(VfxBoardThemes.BOARD_THEME_IDS.Count == 3, "themes=" + VfxBoardThemes.BOARD_THEME_IDS.Count);
                var skyAtlas = (Dictionary<string, object>)VfxBoardThemes.BoardTheme("skymirror")["atlas"];
                Check((string)skyAtlas["d"] == "TX_SkyMirror_D", "theme atlas");
                Check(ReferenceEquals(VfxBoardThemes.BoardTheme("nope"), VfxBoardThemes.BOARD_THEMES["autochess"]),
                    "theme fallback");
                var decoStage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rows"] = new List<object> { new string('r', 21), new string('r', 21) },
                    ["decor"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["kind"] = "block", ["r"] = 0.0, ["c"] = 2.0,
                        },
                    },
                };
                var deco = VfxBoardDecor.BuildDecor(decoStage, VfxBoardLayout.ClassifyStage(decoStage),
                    VfxBoardAtlas.ResolveUvTable(null), null);
                Check(deco != null && deco.board != null && deco.board.vertexCount >= 20, "decor block");
                Check(VfxBoardDecor.DECOR_KINDS.Length == 9, "decor kinds");
                Check(HighGround.MeleeOnHighGround(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["position"] = "MELEE",
                    ["trait"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["desc"] = HighGround.PLACE_ON_RANGED,
                    },
                }), "high ground");
                Check(ItemRules.EquipmentCapacity(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["equipSlotNum"] = 3.0,
                }, 2) == 3
                    && ItemRules.EquipmentCapacity(new Dictionary<string, object>(StringComparer.Ordinal), 2) == 2,
                    "equip cap");
                Check(SummonPlacement.SummonPlacementGrid("token_10032_jesca2_jckshd").Count == 4, "summon grid");
                Check(Facing.DIRS.Length == 4 && Facing.DEAD_ZONE_TILES == 0.5, "facing consts");
                var ro = Facing.RotateOffset(0, 1, "LEFT");
                Check(ro[0] == 0 && ro[1] == -1, "rotate offset");
                Check((string)Facing.BoardDir("RIGHT", true) == "LEFT", "boardDir mirror");
                Check((string)Facing.DirFromKey("ArrowUp") == "UP", "dirFromKey");
                Check((string)Facing.PieceDir(null) == "RIGHT", "pieceDir default");
                var loChess = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["chessId"] = "n1", ["baseId"] = "n1", ["charId"] = "char_n1",
                    ["skill"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["index"] = 0.0 },
                    ["skills"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["index"] = 0.0, ["isDefault"] = true },
                    },
                };
                var lo = UiLoadout.ChessLoadout(loChess, null, null, new Dictionary<string, object>(StringComparer.Ordinal));
                Check(lo != null && lo["skillIndex"] is double si0 && si0 == 0, "chessLoadout");
                Check(ProtocolLoadout.MODULE_NONE == "none", "module none");
                Check(UiStandIn.StandInLabel(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["standInFor"] = "char_z",
                }) == "替补", "standIn label");
                var pRows = new List<object>();
                for (int r = 0; r < 19; r++)
                    pRows.Add(r >= 9 && r <= 12 ? "##" + new string('r', 9) + new string('#', 10) : new string('#', 21));
                var pStage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rows"] = pRows,
                    ["tiles"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["r"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["height"] = "LOW", ["buildable"] = "ALL",
                        },
                    },
                };
                var pPriv = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hand"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = 1.0, ["kind"] = "chess", ["id"] = "c1",
                        },
                    },
                };
                Func<object, object> pChess = id => id is string s && s == "c1"
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["position"] = "MELEE" }
                    : null;
                var pCtx = Placement.PlacementContext(pPriv, pStage, true, "normal", pChess);
                Check(pCtx.deploy.melee.Contains("9,2"), "placement deploy 9,2");
                Check(Placement.CanPlace(pCtx, 1, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "board", ["row"] = 9.0, ["col"] = 2.0,
                }).ok, "placement move ok");
                Check(Placement.CanPlace(pCtx, 1, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["area"] = "board", ["row"] = 0.0, ["col"] = 0.0,
                }).code == "BAD_TILE", "placement off field");
                Check(Phases.PhaseMode("PREP") == "prep" && Phases.PhaseMode(null) == "loading", "phaseMode");
                var cd = Phases.CountdownState(13000, 10000, 30);
                Check((string)cd["text"] == "03" && (double)cd["remain"] == 3, "countdown");
                var ord = Phases.DeployOrder(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = 2.0, ["kind"] = "chess", ["row"] = 9.0, ["col"] = 3.0,
                    },
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["uid"] = 1.0, ["kind"] = "chess", ["row"] = 9.0, ["col"] = 3.0,
                    },
                });
                Check(ord.Count == 2 && ord[0] == 1 && ord[1] == 2, "deployOrder");
                var camPub = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["round"] = 1.0, ["phase"] = "PREP",
                    ["players"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["playerId"] = "p1", ["seat"] = 0.0, ["alive"] = true,
                        },
                    },
                };
                var cam = CameraLogic.PrepCamera(camPub, "p1");
                Check((string)cam["kind"] == "prep", "prep camera");
                Check(CameraLogic.DeployFieldOf(camPub, "p1") == "normal", "deploy field");
                var ft = CameraLogic.FieldTile("normal", 9, 2);
                Check(ft[0] == 9 && ft[1] == 2, "field tile identity");
                Check(Shop.PriceTone(new Dictionary<string, object>(StringComparer.Ordinal) { ["price"] = 0.0 })
                    == "discount", "priceTone");
                var mergePriv = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["board"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = 1.0, ["kind"] = "chess", ["id"] = "c1",
                        },
                    },
                    ["hand"] = new List<object>(), ["temp"] = new List<object>(),
                };
                var mp = Shop.MergeProgress(mergePriv, "c1", id => id is string s && s == "c1"
                    ? new Dictionary<string, object>(StringComparer.Ordinal) { ["upgradeNum"] = 3.0 }
                    : null);
                Check(mp.copies == 1 && mp.need == 3, "mergeProgress");
                Check(Shop.ReadyShopFold(
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["round"] = 1.0, ["ready"] = false },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["round"] = 1.0, ["ready"] = true })
                    == "fold", "readyShopFold");
                var diySlot = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["isDiy"] = true, ["chessId"] = "slot",
                };
                var diyPriv = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["diy"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["slot"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = "c" },
                    },
                };
                var dp = UiDiy.OwnDiyPick(diyPriv, diySlot);
                Check(dp != null && (string)dp["charId"] == "c", "ownDiyPick");
                Check(UiDiy.CardDiy(diySlot, null, null, null) == null, "cardDiy no data");
                Check(UiDiy.IsDiyRecord(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["diyFor"] = "x",
                }), "isDiyRecord");
                var resultIn = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["victory"] = true, ["teamLp"] = 10.0,
                    ["players"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["playerId"] = "p1", ["alive"] = false, ["lp"] = 5.0,
                        },
                    },
                };
                var nr = Result.NormalizeResult(resultIn, null);
                var nrPlayers = (List<object>)nr["players"];
                Check((bool)nr["victory"] && nrPlayers.Count == 1
                    && (double)((Dictionary<string, object>)nrPlayers[0])["lp"] == 0, "normalizeResult");
                var panelVp = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["width"] = 1920.0, ["height"] = 1080.0,
                };
                var panelSlots = Panel.PanelSlots(panelVp, 16);
                Check(Math.Abs((double)((Dictionary<string, object>)panelSlots["left"])["left"] - 16 * 2.3) < 1e-9,
                    "panelSlots");
                Check(Panel.PanelSide(null, panelSlots) == "left", "panelSide null");
                Check(Panel.BondPopupPlace(null, panelVp, 16, null) == "left", "bondPopupPlace");
                Check(Watch.OwnFieldId("p1") == "n:p1" && Watch.OwnFieldId(null) == "n:null", "ownFieldId");
                var watchFields = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "n:a" },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["fieldId"] = "n:b" },
                };
                Check(Watch.CycleField(watchFields, "n:b") == "n:a", "cycleField wrap");
                Check(Watch.CycleField(watchFields, null) == "n:a", "cycleField first");
                Check((string)Watch.WatchTarget(null, null, "p1")["reason"] == "无效的目标", "watchTarget null");
                var watchPub = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "COMBAT",
                    ["fields"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["fieldId"] = "b:1", ["kind"] = "boss", ["players"] = new List<object> { "p2" },
                        },
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["fieldId"] = "n:p1", ["kind"] = "normal", ["players"] = new List<object> { "p1" },
                        },
                    },
                    ["players"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p1", ["seat"] = 0.0 },
                    },
                };
                Check((string)Watch.WatchTarget(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = "p2", ["fieldId"] = "b:1",
                }, watchPub, "p1")["reason"] == "无法查看另一组队友的战场", "watchTarget boss");
                Check(Watch.SwitcherLabel(null, null, "p1") == "自己", "switcherLabel self");
                Check(Watch.FieldLabel(null, null, "p1") == "—", "fieldLabel null");
                var bubbles = Watch.ActiveBubbles(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["playerId"] = "p1", ["id"] = "a", ["seq"] = 1.0, ["at"] = 1000.0,
                    },
                }, 1500);
                Check(bubbles.Count == 1 && (string)bubbles[0].Value["id"] == "a", "activeBubbles");
                Check(Format.FmtNum(1500000.0) == "150万" && Format.FmtNum(12345.0) == "12,345", "fmtNum");
                Check(Format.BossPctText(0) == "0.0%" && Format.BossPctText(null) == null, "bossPctText");
                Check(Format.SnapHud(null) == null && Format.HasFlag(5.0, 4), "snapHud/hasFlag");
                Check(Format.AttackInterval(100.0) == 100, "attackInterval");
                Check((double)Format.RangeGridBox(null)["rows"] == 1, "rangeGridBox");
                var enemyRows = UiEnemies.GroupEnemies(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["enemyKey"] = "a", ["count"] = 2.0 },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["enemyKey"] = "a", ["count"] = 3.0 },
                });
                Check(enemyRows.Count == 1 && (double)((Dictionary<string, object>)enemyRows[0])["count"] == 5, "groupEnemies");
                Check(UiEnemies.PenZoneTiles("lower").Count == 13, "penZoneTiles");
                Check(UiEnemies.PreviewEnemyKey(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemyKey"] = "k1",
                }) == "k1", "previewEnemyKey");
                Check(UiEnemies.FactionTypes(new List<object> { "a", "a" }).Count == 1, "factionTypes");
                Check(UiBonds.BondTier(2.0, new List<object> { 1.0, 2.0, 3.0 }) == 2
                    && (double)UiBonds.NextThreshold(2.0, new List<object> { 1.0, 2.0, 3.0 }) == 3, "bondTier/next");
                var sortedBonds = UiBonds.SortBonds(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["bondId"] = "b2" },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["bondId"] = "b1", ["active"] = true },
                });
                Check((string)((Dictionary<string, object>)sortedBonds[0])["bondId"] == "b1", "sortBonds");
                Check(UiBonds.BriefingBondTip("甲", "off") == "甲：本局禁用（该盟约不会激活）", "briefingBondTip");
                Check(UiBonds.BandOffLine(new List<object> { "一" }) == "本局禁用【一】盟约，此策略效果可能无法发挥", "bandOffLine");
                var disabledSets = UiBonds.DisabledBondSets(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["removedBonds"] = new List<object> { "b2" },
                    ["drawnDisabledBonds"] = new List<object> { "b1", "b2" },
                }, new List<object> { "b2" });
                Check(disabledSets.Off.Count == 1 && disabledSets.Drawn.Count == 1, "disabledBondSets");
                var terrStage = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["rows"] = new List<object> { "i" },
                    ["tiles"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["i"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["special"] = "start" },
                    },
                };
                var terr = UiTerrain.TerrainInfo(terrStage, 0, 0);
                Check(terr != null && (string)terr["name"] == "红门" && UiTerrain.TerrainInfo(null, 0, 0) == null,
                    "terrainInfo");
                Check(UiTerrain.DeviceInfo(null, 0, 0) == null && UiTerrain.DeviceUnitsForEntry(null, null, true).Count == 0,
                    "deviceInfo/unitsForEntry");
                var notedDevices = UiTerrain.NoteDeviceUnits(new Dictionary<object, object>(), null, new List<object>
                {
                    new List<object>
                    {
                        "spawn", new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["kind"] = "device", ["id"] = 11.0,
                        },
                    },
                });
                Check(notedDevices.Count == 1, "noteDeviceUnits");
                Check(UiShortcuts.HotkeyLabel("KeyQ") == "Q"
                    && (string)UiShortcuts.SanitizeHotkeys(null)["buy"] == "KeyW", "hotkeyLabel/sanitize");
                Check(UiShortcuts.ActionForKey(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "r",
                }) == "refresh", "actionForKey");
                Check((string)UiShortcuts.CaptureHotkey(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = "Escape",
                })["kind"] == "cancel", "captureHotkey");
                var defSettings = UiSettings.SanitizeSettings(null);
                Check((double)defSettings["bgm"] == 0.6 && (string)defSettings["voiceLang"] == "cn", "sanitizeSettings");
                Check(UiSettings.VoiceLangFor(null, "char_1", null) == "cn", "voiceLangFor");
                var bandBondMap = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["b1"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["name"] = "一" },
                };
                Check(BandBonds.BandBondIds(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["desc"] = "在<一>部分干员缺席时",
                }, bandBondMap).Count == 1, "bandBondIds");
                var flatRec = RecordDiff.FlattenRecord(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["b"] = 1.0 },
                });
                Check(flatRec.Count == 1 && flatRec.ContainsKey("a.b"), "flattenRecord");
                Check(RecordDiff.ShortValue("hi") == "\"hi\"" && RecordDiff.ShortValue(RecordDiff.Undefined) == null,
                    "shortValue");
                var diff = RecordDiff.DiffRecords(
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = 1.0 },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = 2.0 });
                Check((bool)diff["changed"] && (double)diff["total"] == 1, "diffRecords");
                Check(!(bool)Enabled.ParseEnabledDecl(null)["ok"]
                    && (bool)Enabled.PackEnabled(new Dictionary<string, object>())["enabled"]
                    && !(bool)Enabled.ParseEnabledDecl(null, false)["declared"], "enabled");
                Check((string)AssetPaths.SplitHashedPath("/assets/~0123456789abcdef/x.png")["hash"] == "0123456789abcdef"
                    && AssetPaths.HashedPath("/assets/x.png", "0123456789abcdef") == "/assets/~0123456789abcdef/x.png",
                    "splitHashedPath/hashedPath");
                Check(AssetPaths.TrafficCategory("/media/bgm/a") == "audio"
                    && AssetPaths.TrafficCategory("/data/x.json") == "data", "trafficCategory");
                Check(Media.MEDIA_PREFIX == "/media/" && Media.AUDIO_EXTS[0] == ".mp3", "media");
                Check(ModIdentity.IsModId("abc") && !ModIdentity.IsModId("-bad"), "isModId");
                Check(ModIdentity.Sha256Hex("abc")
                    == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "sha256Hex");
                Check(ModIdentity.CanonicalJson(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["b"] = 1.0, ["a"] = 2.0,
                }) == "{\"a\":2,\"b\":1}", "canonicalJson");
                Check(ModIdentity.ModDigest(new List<object>())
                    == "4f53cda18c2baa0c0354bb5f9a3ecbe5ed12ab4d8e11ba873c2f11161202b945", "modDigest");
                Check(ModIdentity.ModSetOf(new List<object>()) == null
                    && (bool)ModIdentity.ModSetDrift(null, new List<object>())["ok"], "modSetOf/modSetDrift");
                var ot = MatchStatus.OvertimeState(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "FINAL_ASSAULT", ["overtimeAt"] = 100000.0,
                }, 105500.0);
                Check((string)ot["state"] == "drain" && (double)ot["secs"] == 5 && (double)ot["lost"] == 5, "overtimeState");
                Check(MatchStatus.FrozenNow(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["paused"] = true, ["pausedAt"] = 900.0,
                }, 1000) == 900 && (double)MatchStatus.RemainAt(100000.0, 95000.0) == 5, "frozenNow/remainAt");
                Check(MatchStatus.PauseAvailable(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "COMBAT",
                }, solo: true) && !MatchStatus.PauseAvailable(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["phase"] = "COMBAT",
                }, solo: false), "pauseAvailable");
                Check((string)MatchStatus.PauseIntent(true)["t"] == "g.pause", "pauseIntent");
                var cml = CombatMetricsLayout.Layout(400, 444, 900);
                Check((double)cml["availableHeight"] == 392 && !(bool)cml["viewportDocked"]
                    && (double)cml["viewportPanelTop"] == 6, "combatMetricsLayout");
                var obsField = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["kind"] = "unite", ["players"] = new List<object> { "a", "b" },
                };
                var obsSides = Observe.SidesOf(obsField);
                Check(obsSides["a"] == "L" && obsSides["b"] == "R", "sidesOf");
                Check(Observe.CameraLayers(obsField, null, "a").Count == 3, "cameraLayers");
                Check((string)Observe.ObserveTarget(null, null, "a")["reason"] == "无效的目标"
                    && Observe.LoneHalf(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["kind"] = "unite", ["sides"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["a"] = "L" },
                    }) == "L", "observeTarget/loneHalf");
                var wbPub = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["players"] = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p1" },
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p2" },
                    },
                    ["fields"] = new List<object>(),
                };
                Check(WatchBonds.ScreenFieldId(combat: true, battleFieldId: "b:1") == "b:1"
                    && WatchBonds.BondOwnerId(wbPub, "p1", "n:p2") == "p2", "screenFieldId/bondOwnerId");
                var liveBonds = WatchBonds.WithLiveLayers(new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["bondId"] = "b1", ["layers"] = 1.0 },
                }, new Dictionary<string, object>(StringComparer.Ordinal) { ["b1"] = 4.0 });
                Check((double)((Dictionary<string, object>)liveBonds[0])["layers"] == 4, "withLiveLayers");
                Check(WatchBonds.OwnerBoard(null, "p1") == null
                    && WatchBonds.ToggleBond(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["id"] = "b1", ["ownerId"] = "p1",
                    }, "b1", "p1", "strip") == null, "ownerBoard/toggleBond");
                var ownClean = OwnershipModel.CleanIds(new List<object> { "b", "a", "a" });
                Check(ownClean.Count == 2 && (string)ownClean[0] == "a" && (string)ownClean[1] == "b", "cleanIds");
                Check(OwnershipModel.IsOwned(new List<object> { "c_a" }, "c_b")
                    && !OwnershipModel.IsOwned(new List<object> { "c_a" }, "c_a"), "isOwned");
                Check(OwnershipModel.SetOwned(new List<object> { "c_a" }, "c_b").Count == 2, "setOwned");
                Check((bool)OwnershipModel.ParseOwnershipImport("[\"b\",\"a\"]")["ok"]
                    && (string)OwnershipModel.ExportOwnership(null, 0)["exportedAt"] == "1970-01-01T00:00:00.000Z",
                    "ownershipImport/export");

                // ui/diyModel：自选编队的清洗 / 默认选择 / 候选 / 导出导入。
                var diySkills = new List<object>
                {
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["index"] = 0.0 },
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["index"] = 1.0 },
                };
                var diyForms = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["2/1/4/0"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["status"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["phase"] = 2.0, ["level"] = 1.0, ["skillLevel"] = 4.0, ["equipLevel"] = 0.0,
                        },
                        ["skills"] = new List<object>(diySkills), ["modules"] = new List<object>(),
                    },
                    ["2/60/7/1"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["status"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["phase"] = 2.0, ["level"] = 60.0, ["skillLevel"] = 7.0, ["equipLevel"] = 1.0,
                        },
                        ["skills"] = new List<object>(diySkills),
                        ["modules"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal) { ["uniEquipId"] = "ue_a" },
                        },
                    },
                };
                var diyData = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["chess"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["slot5a"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["chessId"] = "slot5a", ["baseId"] = "slot5a", ["goldenId"] = "slot5b",
                            ["tier"] = 5.0, ["isGolden"] = false, ["isDiy"] = true,
                            ["status"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["phase"] = 2.0, ["level"] = 1.0, ["skillLevel"] = 4.0, ["equipLevel"] = 0.0,
                            },
                        },
                        ["slot5b"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["chessId"] = "slot5b", ["baseId"] = "slot5a", ["goldenId"] = "slot5b",
                            ["tier"] = 5.0, ["isGolden"] = true, ["isDiy"] = true,
                            ["status"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["phase"] = 2.0, ["level"] = 60.0, ["skillLevel"] = 7.0, ["equipLevel"] = 1.0,
                            },
                        },
                    },
                    ["backups"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["units"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["u1"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["charId"] = "u1", ["forms"] = diyForms,
                            },
                        },
                        ["diy"] = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["slots"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["slot5a"] = new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["tier"] = 5.0, ["goldenId"] = "slot5b", ["shopLevel"] = 5.0,
                                },
                            },
                            ["prototypes"] = new Dictionary<string, object>(StringComparer.Ordinal),
                            ["ownedPool"] = new List<object> { "u1" },
                            ["operators"] = new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["u1"] = new Dictionary<string, object>(StringComparer.Ordinal)
                                {
                                    ["bonds"] = new List<object> { "b1" },
                                },
                            },
                        },
                    },
                };
                var diyClean = UiDiyModel.CleanPicks(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["slot5a"] = new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["charId"] = "u1", ["skillIndex"] = 3.5, ["uniEquipId"] = null,
                    },
                    ["bad id"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = "u1" },
                });
                Check(diyClean.Count == 1 && ((Dictionary<string, object>)diyClean["slot5a"]).ContainsKey("uniEquipId")
                    && !((Dictionary<string, object>)diyClean["slot5a"]).ContainsKey("skillIndex"), "cleanPicks");
                var diyDefault = UiDiyModel.DefaultPick("u1", "slot5a", diyData);
                Check((double)diyDefault["skillIndex"] == 1 && (string)diyDefault["uniEquipId"] == "ue_a", "defaultPick");
                Check(UiDiyModel.DiySlotList(diyData).Count == 1
                    && (double)((Dictionary<string, object>)UiDiyModel.DiySlotList(diyData)[0])["shopLevel"] == 5,
                    "diySlotList");
                Check(UiDiyModel.SanitizeDiyPicks(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["slot5a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = "u1", ["skillIndex"] = 1.0 },
                }, diyData, new[] { "u1" }).Count == 1, "sanitizeDiyPicks");
                Check(UiDiyModel.PickOptions("slot5a", new Dictionary<string, object>(StringComparer.Ordinal),
                    diyData, null).Count == 0
                    && UiDiyModel.PickOptions("slot5a", new Dictionary<string, object>(StringComparer.Ordinal),
                        diyData, new[] { "u1" }).Count == 1, "pickOptions kitted");
                Check(UiDiyModel.SetPick(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["slot5a"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["charId"] = "u1" },
                }, "slot5a", null).Count == 0, "setPick clear");
                Check((string)UiDiyModel.ExportDiy(null, 0)["exportedAt"] == "1970-01-01T00:00:00.000Z"
                    && (bool)UiDiyModel.ParseDiyImport("{\"v\":1,\"picks\":{}}")["ok"], "diyExport/import");
                Check((string)UiDiyModel.ParseDiyImport("{\"v\":9,\"picks\":{}}")["error"] == "这份数据来自更新的版本（v{v}），请先更新游戏",
                    "diyImport version msgid");

                // ui/loadoutModel：干员调配的技能/模组选项、存档清洗、潜能练度与导出导入。
                var loNormal = KitShared.M("chessId", "c1", "baseId", "c1", "goldenId", "c1b", "tier", 1.0,
                    "visible", true, "charId", "u1", "profession", "PIONEER", "name", "甲",
                    "bonds", new List<object> { "b1" },
                    "skills", new List<object> { KitShared.M("index", 0.0), KitShared.M("index", 1.0) },
                    "skill", KitShared.M("index", 0.0));
                var loGolden = KitShared.M("chessId", "c1b", "baseId", "c1", "isGolden", true, "tier", 1.0,
                    "charId", "u1",
                    "skills", new List<object> { KitShared.M("index", 0.0), KitShared.M("index", 1.0) },
                    "modules", new List<object>
                    {
                        KitShared.M("uniEquipId", "m1", "typeName", "MAR-X", "isDefault", true),
                    });
                var loOpt = LoadoutModel.LoadoutOptions(loNormal, loGolden);
                Check(((List<object>)loOpt["skills"]).Count == 2 && (string)loOpt["defaultModule"] == "m1", "loadoutOptions");
                var loEff = LoadoutModel.EffectiveChoice(null, loNormal, loGolden);
                Check((double)loEff["skill"] == 0 && (string)loEff["module"] == "m1" && !(bool)loEff["changed"],
                    "effectiveChoice");
                var loSet = LoadoutModel.SetChoice(null, loNormal, loGolden, KitShared.M("skill", 1.0));
                Check(loSet["c1"] is Dictionary<string, object> loEntry && (double)loEntry["skill"] == 1, "setChoice");
                Check(LoadoutModel.ParseStored(KitShared.M("v", 1.0, "entries", loSet)).Count == 1, "parseStored");
                Check(LoadoutModel.ParseStored(KitShared.M("v", 1.0, "entries",
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["c1"] = KitShared.M("skill", 12.0) })).Count == 0,
                    "parseStored bad skill");
                var loOps = LoadoutModel.ParseStoredOps(KitShared.M("ops", KitShared.M("u1", KitShared.M("potential", 3.0))));
                var loOpsOf = LoadoutModel.OpsOf(loOps, "u1");
                Check((double)loOpsOf["potential"] == 3 && (bool)loOpsOf["changed"], "parseStoredOps/opsOf");
                Check(LoadoutModel.SanitizeEntries(loSet, id => id == "c1" ? loNormal : null).Count == 1, "sanitizeEntries");
                Check(LoadoutModel.ChangedCount(loSet, id => id == "c1" ? loNormal : null) == 1, "changedCount");
                Check(LoadoutModel.RosterOf(new List<object> { loNormal, loGolden }).Count == 1, "rosterOf");
                Check(LoadoutModel.IsLoadoutSlot(loNormal) && !LoadoutModel.IsLoadoutSlot(loGolden), "isLoadoutSlot");
                Check(LoadoutModel.SkillLabel(0.0) == "S1"
                    && LoadoutModel.ModuleBadge(KitShared.M("typeName", "MAR-X")) == "X", "skillLabel/moduleBadge");
                Check(LoadoutModel.FullTraitText(KitShared.M("descRaw", "本体", "moduleDesc", "追加")) == "本体\n追加",
                    "fullTraitText");
                Check(LoadoutModel.AttrRows(KitShared.M("atk", 5.0, "res", 0.25))[1] is Dictionary<string, object> loRow
                    && (string)loRow["text"] == "+0.25", "attrRows");
                Check((string)LoadoutModel.ExportPayload(null, 0)["exportedAt"] == "1970-01-01T00:00:00.000Z",
                    "exportPayload");
                Check((string)LoadoutModel.ParseImport("{\"v\":9,\"entries\":{}}")["error"]
                    == "这份调配来自更新的版本（v9），请先更新游戏", "parseImport version");

                // ui/abilityLines、playerName、titleHexagon：三支小纯函数。
                var abRows = AbilityLines.AbilityRows(new List<object>
                {
                    KitShared.M("textRaw", "x"),
                    KitShared.M("textRaw", "y", "format", "SILENCE"),
                }, true);
                Check(abRows.Count == 2
                    && !(bool)((Dictionary<string, object>)abRows[0])["off"]
                    && (bool)((Dictionary<string, object>)abRows[1])["off"], "abilityRows");
                Check(PlayerName.SanitizeName("  a  b ") == "a b" && !PlayerName.IsValidName("   "), "sanitizeName");
                Check(PlayerName.SanitizeName("abcdefghijklm") == "abcdefghijkl", "sanitizeName clamp");
                Check(PlayerName.StripLoneSurrogates("a" + (char)0xd800 + "b") == "ab", "stripLoneSurrogates");
                Check(TitleHexagon.TitleSectorClip(0.0) == null && TitleHexagon.TitleSectorClip(20.0)
                    == "polygon(47% 0%,0% 93%,4% 100%,96% 100%,100% 93%,53% 0%)", "titleSectorClip");

                // ui/assetUrls：资产清单 → URL 的纯解析。
                var auM = KitShared.M(
                    "ui", KitShared.M("skillIcon/empty", "ui/empty.png"),
                    "chars", KitShared.M("c1", KitShared.M("avatar", "a.png", "avatarE2", "a2.png", "portrait", "p.png")),
                    "skills", KitShared.M("s1", "s1.png"),
                    "prof", KitShared.M("icon", KitShared.M("pioneer", "pr.png")),
                    "bonds", KitShared.M("b1", "b1.png"),
                    "bands", KitShared.M("band1", "band1.png"),
                    "items", KitShared.M("i1", "i1.png"),
                    "enemies", KitShared.M("e1", KitShared.M("icon", "e1.png")),
                    "tokens", KitShared.M("t1", KitShared.M("owner", "c1")));
                Check(AssetUrls.UiUrl(auM, "skillIcon/empty") == "ui/empty.png" && AssetUrls.UiUrl(auM, "nope") == null,
                    "uiUrl");
                Check(AssetUrls.ChessAvatarUrl(auM, KitShared.M("charId", "c1")) == "a.png"
                    && AssetUrls.ChessAvatarUrl(auM, KitShared.M("charId", "c1", "isGolden", true)) == "a2.png",
                    "chessAvatarUrl");
                Check(AssetUrls.ChessPortraitUrl(auM, KitShared.M("charId", "c1")) == "p.png", "chessPortraitUrl");
                Check(AssetUrls.SkillIconUrl(auM, KitShared.M("skill", KitShared.M("iconId", "s1"))) == "s1.png",
                    "skillIconUrl");
                Check(AssetUrls.ProfIconUrl(auM, "pioneer") == "pr.png", "profIconUrl");
                Check(AssetUrls.BondIconUrl(auM, "b1") == "b1.png" && AssetUrls.BandIconUrl(auM, "band1") == "band1.png",
                    "bond/band icon");
                Check(AssetUrls.ItemIconUrl(auM, "i1") == "i1.png" && AssetUrls.EnemyIconUrl(auM, "e1_2") == "e1.png",
                    "item/enemy icon");
                Check(AssetUrls.TokenAvatarUrl(auM, "t1") == "a.png" && AssetUrls.FactionIconUrl(auM, "x") == null,
                    "token/faction icon");
                var auLocal = KitShared.M("groups", KitShared.M("module", KitShared.M("MAR-X", KitShared.M("path", "m/x.png"))));
                Check(AssetUrls.ModuleTypeIconUrl(auLocal, "mar-x") == "m/x.png", "moduleTypeIconUrl");
                Check(AssetUrls.EffectIconUrl(auM, KitShared.M("iconKind", "team")) == null, "effectIconUrl");

                // ui/skins：外观目录、可穿判定与存档选择。
                var skM = KitShared.M("chars", KitShared.M("c1", KitShared.M(
                    "illust", "i.png", "avatar", "a.png",
                    "skins", KitShared.M(
                        "s1", KitShared.M("name", "一", "spine", KitShared.M("front", KitShared.M("skel", "x.skel"))),
                        "s2", KitShared.M("illust", "i2.png")))));
                Check(Skins.SkinHasModel(KitShared.M("spine", KitShared.M("front", KitShared.M("skel", "x"))))
                    && !Skins.SkinHasModel(KitShared.M("illust", "x")), "skinHasModel");
                var skRows = Skins.AvailableSkins(skM, "c1");
                Check(skRows.Count == 3 && (bool)((Dictionary<string, object>)skRows[0])["own"]
                    && (bool)((Dictionary<string, object>)skRows[1])["playable"], "availableSkins");
                Check(Skins.HasSkinChoices(skM, "c1") && Skins.HasAnySkinChoices(skM)
                    && !Skins.HasSkinChoices(skM, "nope"), "skinChoices");
                Check(Skins.ChosenSkin(skM, "c1", KitShared.M("c1", "s1")) == "s1"
                    && Skins.ChosenSkin(skM, "c1", KitShared.M("c1", "s2")) == "s2", "chosenSkin");
                Check(Skins.ParseStoredSkins(KitShared.M("c1", "s1", "c2", "")).Count == 1, "parseStoredSkins");

                // ui/richText：官方富文本、占位符、装备与盟约文本。
                var rtSegs = RichText.ParseRichText("<@ba.vup>+15%</> 停顿");
                Check(rtSegs.Count == 2
                    && (string)((Dictionary<string, object>)rtSegs[0])["text"] == "+15%"
                    && (string)((List<object>)((Dictionary<string, object>)rtSegs[0])["cls"])[0] == "ba.vup",
                    "parseRichText");
                Check(RichText.RichTextPlain("a<@ba.vup>b</>c") == "abc"
                    && RichText.RichTextPlain("x\\ny") == "x\ny", "richTextPlain");
                Check(RichText.RtClassName("ba.vup") == "rt-vup" && RichText.RtClassName("ba.stun", true) == "rt-term"
                    && RichText.RtClassName("nope") == "rt-hl", "rtClassName");
                Check(RichText.FormatPlaceholder(0.155, "0%") == "16%"
                    && RichText.FormatPlaceholder(2.5, "0") == "3", "formatPlaceholder");
                Check(RichText.FillPlaceholders("{0:0%} / {1}", new List<object> { 0.15, null },
                    new List<object> { "0%", "0" }) == "15% / {1}", "fillPlaceholders");
                var rtBond = KitShared.M("effectDescRaw", "每层 +{0:0%}，最多 {1:0%}",
                    "effectDescParams", new List<object>
                    {
                        KitShared.M("index", 0.0, "base", "a", "perStack", "ap", "format", "0%"),
                        KitShared.M("index", 1.0, "base", "cap", "format", "0%"),
                    },
                    "bb", KitShared.M("a", 0.01, "ap", 0.005, "cap", 0.8));
                Check(RichText.FormatBondEffect(rtBond, 10) == "每层 +6%，最多 80%", "formatBondEffect");

                // ui/uiPlugins：界面插件目录、开关与推荐。
                var upPl = new List<object>
                {
                    KitShared.M("id", "ui-a", "class", "ui", "status", "loaded",
                        "scope", new List<object> { "personal" }),
                    KitShared.M("id", "ui-b", "class", "ui", "status", "loaded",
                        "scope", new List<object> { "room" }),
                };
                Check(UiPlugins.UiPluginEntries(upPl).Count == 1 && UiPlugins.IsPluginId("ui-a")
                    && !UiPlugins.IsPluginId("A"), "uiPluginEntries");
                var upSet = UiPlugins.SetUiPlugin(new List<object> { "ui-b" }, "ui-a", true);
                Check((bool)((Dictionary<string, object>)upSet["result"])["ok"]
                    && ((List<object>)upSet["ids"]).Count == 2, "setUiPlugin");
                var upFull = UiPlugins.SetUiPlugin(
                    new List<object> { "p1", "p2", "p3", "p4", "p5", "p6", "p7", "p8" }, "p9", true);
                Check((string)((Dictionary<string, object>)upFull["result"])["error"] == "PLUGIN_LIMIT", "setUiPlugin limit");
                Check((string)((Dictionary<string, object>)UiPlugins.ToggleRecommend(
                    new List<object>(), "BAD", true)["result"])["error"] == "PLUGIN_SHAPE", "toggleRecommend shape");
                var upRoom = KitShared.M("uiRecommend", new List<object> { "ui-a", "bad id" },
                    "state", KitShared.M("uiRecommend", new List<object> { "ui-b", "ui-a" }));
                Check(UiPlugins.ServerRecommend(upRoom).Count == 2, "serverRecommend");
                Check(UiPlugins.VisibleRecommend(upRoom, true, new List<object> { "ui-z" }).Count == 3,
                    "visibleRecommend");

                // shared/i18nPacks：语言码、清单语言字段、回退链与脚本族。
                Check(I18nPacks.CanonicalLang("EN") == "en" && I18nPacks.CanonicalLang("english") == null
                    && I18nPacks.CanonicalLang("zh_hant_tw") == "zh-Hant-TW"
                    && I18nPacks.IsLangCode("zh-TW") && !I18nPacks.IsLangCode("zh-tw"), "canonicalLang");
                Check(I18nPacks.PrimaryLang("pt-BR") == "pt"
                    && I18nPacks.LangList(new List<object> { "en", "EN", "zh" }).Count == 1, "primaryLang/langList");
                var ipFields = I18nPacks.LangFields("en", KitShared.M("base", "pt",
                    "fallback", new List<object> { "fr", "en" }, "complete", true,
                    "numberUnits", new List<object> { "万", "亿" }));
                Check((string)ipFields["base"] == "pt" && ((List<object>)ipFields["fallback"]).Count == 1
                    && (bool)ipFields["complete"] && ((List<object>)ipFields["numberUnits"]).Count == 2, "langFields");
                Check(I18nPacks.CountStrings(KitShared.M("_meta", KitShared.M(), "a", "x", "_b", "y", "c", "")) == 1,
                    "countStrings");
                var ipMetas = KitShared.M("pt-BR", KitShared.M("base", "pt"),
                    "pt", KitShared.M("fallback", new List<object> { "en" }), "en", KitShared.M());
                Dictionary<string, object> IpMeta(string code)
                    => ipMetas.TryGetValue(code, out var v) ? v as Dictionary<string, object> : null;
                Check(I18nPacks.ComputeChain("pt-BR", IpMeta, _ => true).Count == 3
                    && I18nPacks.ComputeChain("zh", IpMeta, _ => true).Count == 0, "computeChain");
                Check(I18nPacks.ScriptOf("中文") == "cjk" && I18nPacks.ScriptOf("abc") == "alphabetic",
                    "scriptOf");

                // shared/plugins/errors：错误码表与 issue 构造（校验面）。
                Check(PluginErrors.IsPluginErrorCode("PLUGIN_VERSION") && !PluginErrors.IsPluginErrorCode("NOPE"),
                    "isPluginErrorCode");
                var peIssue = PluginErrors.MakeIssue("problem", "PLUGIN_VERSION", "bad",
                    KitShared.M("at", new List<object> { "version" }, "need", "semver"));
                Check((string)peIssue["code"] == "PLUGIN_VERSION"
                    && (string)((List<object>)peIssue["at"])[0] == "version"
                    && (string)((Dictionary<string, object>)peIssue["params"])["need"] == "semver", "makeIssue");
                var peUnknown = PluginErrors.MakeIssue("warning", "NOPE", "x", null);
                Check((string)peUnknown["code"] == "PLUGIN_INVALID"
                    && (string)((Dictionary<string, object>)peUnknown["params"])["code"] == "NOPE", "makeIssue unknown");
                var peList = PluginErrors.NewIssueList();
                peList.Problem("PLUGIN_VERSION", "a");
                peList.Warning("PLUGIN_TEXT", "b");
                peList.Take(KitShared.M("problems", new List<object> { "p" }, "warnings", new List<object> { "w" }));
                Check(peList.problems.Count == 2 && peList.warnings.Count == 2 && peList.issues.Count == 4, "issueList");
                Check(PluginErrors.IssuesOf(KitShared.M("problems", new List<object> { "a" },
                    "warnings", new List<object>())).Count == 1, "issuesOf");
                Check(PluginErrors.FillText("{where}: {need}", KitShared.M("where", "version", "need", "semver"))
                    == "version: semver" && PluginErrors.ErrorLang("zh-TW") == "zh", "fillText/errorLang");
                Check(PluginErrors.IssueWhere(KitShared.M("at", new List<object> { "a", "b" })) == "a.b", "issueWhere");

                // shared/plugins/theme：token 表与颜色 / 时间 / 缓动文法、声明读取。
                Check(Theme.THEME_TOKENS.Count == 61 && (string)Theme.THEME_TOKENS["--bg-0"] == "colour", "theme tokens");
                Check(Theme.AcceptColour("#fff") == "#fff" && Theme.AcceptColour("rgb(1 2 3 / 0.5)") == "rgb(1 2 3 / 0.5)"
                    && Theme.AcceptColour("RGB(1,2,3)") == null && Theme.AcceptColour("red") == null, "acceptColour");
                Check(Theme.AcceptTime("2000ms") == "2000ms" && Theme.AcceptTime("2001ms") == null
                    && Theme.AcceptTime("2s") == "2s", "acceptTime");
                Check(Theme.AcceptEasing("cubic-bezier(0, 0, 1, 1)") != null
                    && Theme.AcceptEasing("cubic-bezier(1.1,0,0,0)") == null, "acceptEasing");
                Check(Theme.AcceptThemeValue("--t-fast", "200ms") == "200ms"
                    && Theme.AcceptThemeValue("--bg-0", "url(x)") == null, "acceptThemeValue");
                var thDecl = Theme.ReadThemeDeclaration(KitShared.M("vars", KitShared.M("--bg-0", "#fff", "--nope", "x")));
                Check(thDecl["vars"] == null && ((List<object>)thDecl["problems"]).Count == 1, "readThemeDeclaration");
                Check(Theme.ThemeVarsOf(KitShared.M("theme", KitShared.M("vars", KitShared.M("--bg-0", "#fff")))).Count == 1,
                    "themeVarsOf");
                Check(Theme.ResolveThemeVars(new List<object>
                {
                    KitShared.M("id", "a", "vars", KitShared.M("--bg-0", "#111")),
                    KitShared.M("id", "b", "vars", KitShared.M("--bg-0", "#222")),
                }).Count == 1, "resolveThemeVars");

                // shared/sha256：UTF-8 字节与摘要（含孤立代理项 → U+FFFD）。
                Check(Sha256.Sha256Hex("abc")
                    == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", "sha256 abc");
                Check(Sha256.Sha256Hex("")
                    == "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", "sha256 empty");
                Check(Sha256.Utf8("中文").Length == 6
                    && Sha256.Utf8("a" + (char)0xd800 + "b").SequenceEqual(new byte[] { 97, 239, 191, 189, 98 }),
                    "utf8 lone surrogate");
                var shaIncr = Sha256.Create();
                shaIncr.Update("ab");
                shaIncr.Update("c");
                Check(shaIncr.Hex() == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
                    "sha256 incremental");

                // shared/plugins/identity：canonical JSON、sim 摘要与内容哈希。
                Check(Identity.CanonicalJson(KitShared.M("b", 1.0, "a", 2.0)) == "{\"a\":2,\"b\":1}", "canonicalJson");
                Check(Identity.CanonicalJson(new List<object> { 1.0, "x", null, true }) == "[1,\"x\",null,true]",
                    "canonicalJson array");
                Check(Identity.SimHashOf(KitShared.M("b", "h2", "a", "h1")) == Identity.SimHashOf(new List<object>
                {
                    new List<object> { "a", "h1" }, new List<object> { "b", "h2" },
                }), "simHashOf order");
                Check(Identity.IsContentHash(new string('a', 64)) && !Identity.IsContentHash("A")
                    && Identity.CsUrlPart(new string('a', 64)).Length == 16, "isContentHash/csUrlPart");
                var idParts = KitShared.M("app", "0.3.0", "sim", "abc", "data", KitShared.M("x", "1"));
                Check(Identity.ContentHashOf(idParts)
                    == Sha256.Sha256Hex(Identity.CanonicalJson(Identity.ContentHashInput(idParts))), "contentHashOf");
                Check((string)Identity.ContentHashInput(KitShared.M())["app"] == "undefined",
                    "contentHashInput missing app");

                // shared/plugins/notices：公告校验、排序与已读存储。
                Check(Notices.IsNoticeDate("2024-02-29") && !Notices.IsNoticeDate("2023-02-29")
                    && !Notices.IsNoticeDate("2024-2-9"), "isNoticeDate");
                var nt = Notices.ReadNotices(new List<object> { KitShared.M("id", "n1", "title", "t", "body", "b") });
                Check(nt["notices"] != null && ((List<object>)nt["notices"]).Count == 1, "readNotices");
                Check(Notices.ReadNotices(new List<object> { KitShared.M("id", "Bad") })["notices"] == null,
                    "readNotices bad id");
                Check(Notices.ManifestTextWithoutNotices(KitShared.M("a", 1.0, "notices", new List<object>(),
                    "theme", KitShared.M())) == "{\"a\":1}", "manifestTextWithoutNotices");
                Check(Notices.CompareNotices(KitShared.M("date", "2024-01-02"), KitShared.M()) == -1, "compareNotices");
                var ntPlugins = new List<object>
                {
                    KitShared.M("id", "p1", "name", "甲", "notices", new List<object>
                    {
                        KitShared.M("id", "a", "title", "t", "body", "b", "date", "2024-01-01"),
                    }),
                };
                Check(Notices.CollectNotices(ntPlugins).Count == 1, "collectNotices");
                var ntView = Notices.NoticeView(ntPlugins, "en", new List<object>());
                Check(((List<object>)ntView["notices"]).Count == 1 && (bool)ntView["unread"], "noticeView");
                Check((string)Notices.LocalizeNotice(KitShared.M("title", "T", "body", "B",
                    "i18n", KitShared.M("en", KitShared.M("title", "TE", "body", "BE"))), "en", null)["title"] == "TE",
                    "localizeNotice");
                var ntStore = new Dictionary<string, string>();
                Check(Notices.WriteSeen(new[] { "a" }, (k, v) => ntStore[k] = v)
                    && ntStore.ContainsKey(Notices.NOTICES_SEEN_KEY), "writeSeen");
                Check(Notices.ReadSeen(k => ntStore.TryGetValue(k, out var v) ? v : null).Count == 1, "readSeen");

                // shared/plugins/rules：规则开关、Forge 导入、合成与变形槽位策略。
                Check(Rules.RULE_NAMES.Count == 4 && Rules.RuleOption(null, "shopBias") == "official"
                    && Rules.RuleOption(KitShared.M("shopBias", "bondBias"), "shopBias") == "bondBias"
                    && Rules.RuleOption(KitShared.M(), "nope") == "", "ruleOption");
                Check(Rules.RulePhrases(KitShared.M("shopBias", "bondBias", "unequip", "allow")).Count == 2,
                    "rulePhrases");
                Check(Rules.ReadDeclaredRules(new Dictionary<string, object>(), true,
                    PluginErrors.NewIssueList(), "content") == null, "readDeclaredRules empty");
                var rlBad = PluginErrors.NewIssueList();
                Check(Rules.ReadDeclaredRules(KitShared.M("nope", "x"), true, rlBad, "content") == null
                    && rlBad.problems.Count == 1, "readDeclaredRules unknown");
                var rlForge = Rules.ReadForgeBehaviour(new List<object>
                {
                    KitShared.M("switch", "shopBias"), KitShared.M("switch", "nope"),
                });
                Check(rlForge["rules"] != null
                    && (string)((Dictionary<string, object>)rlForge["rules"])["shopBias"] == "official"
                    && ((List<object>)rlForge["skipped"]).Count == 1, "readForgeBehaviour");
                var rlCompose = Rules.ComposeRules(new List<object>
                {
                    KitShared.M("id", "a", "rules", KitShared.M("shopBias", "bondBias")),
                    KitShared.M("id", "b", "rules", KitShared.M("shopBias", "official")),
                });
                Check(((List<object>)rlCompose["problems"]).Count == 1 && rlCompose["rules"] == null, "composeRules");
                var rlItems = KitShared.M("m", KitShared.M("canGiveBond", true),
                    "a", KitShared.M("giveBondId", "bondA"));
                Check(Rules.GrantedBondsByMorph(new List<object> { "m", "a" }, id => KitShared.Get(rlItems, id)).Count == 1
                    && Rules.GrantedBondsByMorph(new List<object> { "a" }, id => KitShared.Get(rlItems, id)).Count == 0,
                    "grantedBondsByMorph");
                Check(ReferenceEquals(Rules.MorphSlotPolicy("official"), Rules.OFFICIAL_SLOT_POLICY),
                    "morphSlotPolicy official identity");
                var rlPlus = Rules.MorphSlotPolicy("plus", it => Equals(it, "m"));
                Check(rlPlus.slotsUsed(new List<object> { "m", "a" }) == 1
                    && rlPlus.replacedIndex(new List<object> { "m", "a", "b" }, null) == 1, "morphSlotPolicy plus");
                Check((string)Rules.MorphBattleOpt(KitShared.M("morphPairing", "plus"))["morphPairing"] == "plus"
                    && Rules.MorphBattleOpt(null).Count == 0, "morphBattleOpt");

                // shared/plugins/manifest：基础面（id / 路径 / 版本范围 / 文件规则 / JSON 限制）。
                Check(Manifests.IsPluginId("ui-a") && !Manifests.IsPluginId("UI-a")
                    && Manifests.IsPackId("My.Pack_1"), "manifest ids");
                Check(Manifests.IsPackPath("img/a.png") && !Manifests.IsPackPath("../a")
                    && Manifests.ExtOf("A.JSON") == ".json", "packPath/ext");
                Check(Manifests.IsSemver("1.2.3-dev") && !Manifests.IsSemver("01.2.3"), "semver");
                Check(Manifests.IsVersionRange(">=0.2.0 <0.3.0") && !Manifests.IsVersionRange("abc"), "versionRange");
                Check(Manifests.AppVersionMatches("^0.4.0") && !Manifests.AppVersionMatches("^0.3.0")
                    && Manifests.AppVersionMatches("0.3.x", "0.3.9"), "appVersionMatches");
                Check(Manifests.ClassStatus("lang") == "loaded" && Manifests.ClassStatus("nope") == "unsupported",
                    "classStatus");
                Check(Manifests.CheckJsonLimits(KitShared.M("a", 1e9)) == null
                    && Manifests.CheckJsonLimits(KitShared.M("a", 1e9 + 1)) != null, "checkJsonLimits");
                var mfFiles = Manifests.CheckPluginFiles(KitShared.M("class", "content", "files", KitShared.M(),
                    "parts", KitShared.M(), "entry", KitShared.M()),
                    new List<object> { KitShared.M("rel", "a.json", "bytes", 1.0) });
                Check((double)mfFiles["count"] == 1 && ((List<object>)mfFiles["problems"]).Count == 0, "checkPluginFiles");
                Check(Manifests.DeclaredPaths(KitShared.M("files", KitShared.M("ui", "ui.json"))).Count == 1,
                    "declaredPaths");
                Check(Manifests.MANIFEST_FIELDS.Count == 47 && Manifests.UI_SLOT_IDS.Count == 4, "manifest fields");
                var pkRes = Manifests.ReadPackManifest(KitShared.M("type", "lang", "lang", "en",
                    "name", "English", "englishName", "English"), true, KitShared.M("id", "en", "type", "lang"));
                Check(pkRes["manifest"] != null
                    && (string)((Dictionary<string, object>)pkRes["manifest"])["class"] == "lang", "readPackManifest");
                Check(Manifests.ReadPackManifest(KitShared.M(), true, KitShared.M("id", "x"))["manifest"] == null,
                    "readPackManifest bad type");
                Check(Manifests.ReadPackManifest(KitShared.M("type", "lang", "lang", "en"), true, KitShared.M("id", "p"))
                    .ContainsKey("problems"), "readPackManifest result shape");
                var pmRes = Manifests.ReadPluginManifest(KitShared.M("manifest", 2.0, "class", "ui",
                    "name", "U", "version", "1.0.0", "app", "*", "api", 1.0,
                    "entry", KitShared.M("client", "index.html"), "slots", new List<object> { "hud.right" },
                    "permissions", new List<object> { "ui.frame" }), KitShared.M("id", "ui-one"));
                var pm = pmRes["manifest"] as Dictionary<string, object>;
                Check(pm != null && (string)pm["class"] == "ui" && (string)pm["type"] == "ui"
                    && ((List<object>)pm["slots"]).Count == 1 && (double)pm["api"] == 1.0, "readPluginManifest ui");
                var pmBad = Manifests.ReadPluginManifest(KitShared.M("manifest", 1.0), KitShared.M("id", "x"));
                Check(pmBad["manifest"] == null && ((List<object>)pmBad["problems"]).Count == 1
                    && !pmBad.ContainsKey("draft"), "readPluginManifest bad version");
                var pmSettings = Manifests.ReadPluginManifest(KitShared.M("manifest", 2.0, "class", "content",
                    "name", "C", "version", "1.0.0", "app", "*", "api", 2.0,
                    "settings", KitShared.M("n", KitShared.M("type", "integer", "min", 0.0, "max", 10.0,
                        "step", 2.0, "default", 4.0)),
                    "data", "d.json", "permissions", new List<object> { "data.add" }), KitShared.M("id", "cont"));
                var pmS = pmSettings["manifest"] as Dictionary<string, object>;
                Check(pmS != null && ((Dictionary<string, object>)pmS["settings"]).TryGetValue("n", out var setObj)
                    && (double)((Dictionary<string, object>)setObj)["default"] == 4.0, "readPluginManifest setting");
                Dictionary<string, object> IdxManifest(Dictionary<string, object> extra)
                {
                    var d = KitShared.M("manifest", 2.0, "name", "N", "englishName", "N", "names", KitShared.M(),
                        "description", KitShared.M(), "version", "1.0.0", "app", "*", "compatible", true, "api", 1.0,
                        "scope", new List<object> { "personal" }, "authors", new List<object>(), "credits", "",
                        "license", "", "homepage", "", "requires", KitShared.M(), "optional", KitShared.M(),
                        "conflicts", KitShared.M(), "loadAfter", new List<object>(), "loadBefore", new List<object>(),
                        "priority", 0.0, "settings", KitShared.M(), "permissions", new List<object>());
                    foreach (var kv in extra) d[kv.Key] = kv.Value;
                    return d;
                }
                var idxBody = Manifests.BuildPluginIndex(new List<object>
                {
                    KitShared.M("id", "ui-b", "class", "ui", "status", "loaded", "source", "plugin",
                        "manifest", IdxManifest(KitShared.M()), "ui",
                        KitShared.M("slots", new List<object> { "hud.right" }, "entry", "index.html")),
                    KitShared.M("id", "lang-a", "class", "lang", "status", "loaded", "source", "pack",
                        "manifest", IdxManifest(KitShared.M("lang", "ja"))),
                });
                var idxPlugins = (List<object>)idxBody["plugins"];
                var idxLang = (Dictionary<string, object>)idxPlugins[0];
                var idxUi = (Dictionary<string, object>)idxPlugins[1];
                Check(idxPlugins.Count == 2 && (string)idxLang["id"] == "lang-a" && (string)idxLang["lang"] == "ja"
                    && (string)idxUi["id"] == "ui-b" && (string)idxUi["entry"] == "index.html"
                    && ((List<object>)idxUi["slots"]).Count == 1 && (double)idxBody["version"] == 1.0,
                    "buildPluginIndex");
                var pkManifest = KitShared.M("id", "ja-pack", "type", "lang", "name", "日本語", "englishName", "Japanese",
                    "version", "1.0.0", "app", ">=0.2.0", "compatible", true, "authors", new List<object>(),
                    "credits", "", "license", "", "lang", "ja", "base", null, "fallback", new List<object> { "en" },
                    "complete", false, "machineTranslated", false, "numberUnits", null);
                var pkEntry = Packs.PackIndexEntry(pkManifest,
                    KitShared.M("files", KitShared.M("ui", "/packs/ja/ui.json"), "strings", 12.0));
                Check((string)pkEntry["type"] == "lang" && pkEntry.ContainsKey("base")
                    && (double)pkEntry["strings"] == 12.0
                    && ((Dictionary<string, object>)pkEntry["files"]).ContainsKey("ui"), "packIndexEntry");
                var pkIndex = Packs.BuildPackIndex(new List<object> { pkEntry });
                Check(((List<object>)pkIndex["packs"]).Count == 1 && (string)pkIndex["app"] == "0.4.0",
                    "buildPackIndex");
                var pkRead = Packs.ReadPackIndex(KitShared.M("packs", new List<object>
                {
                    KitShared.M("id", "ja", "type", "lang", "lang", "ja", "files", KitShared.M("ui", "/u")),
                    KitShared.M("id", "x", "type", "lang", "lang", "zh", "files", KitShared.M("ui", "/u")),
                    KitShared.M("id", "BAD ID", "type", "lang", "lang", "ja", "files", KitShared.M("ui", "/u")),
                }), null);
                var pkMeta = Packs.LangMetaOf((Dictionary<string, object>)pkRead[0]);
                Check(pkRead.Count == 1 && (string)pkMeta["code"] == "ja" && (string)pkMeta["name"] == "ja"
                    && Equals(pkMeta["data"], false), "readPackIndex/langMetaOf");
                Dictionary<string, object> OrdEntry(string id, Dictionary<string, object> requires)
                    => KitShared.M("id", id, "version", "1.0.0", "requires", requires,
                        "optional", KitShared.M(), "conflicts", KitShared.M(),
                        "loadAfter", new List<object>(), "loadBefore", new List<object>(), "priority", 0.0);
                var ordTable = KitShared.M("a", OrdEntry("a", KitShared.M()),
                    "b", OrdEntry("b", KitShared.M("a", "^1.0.0")));
                Dictionary<string, object> OrdLookup(string id)
                    => ordTable.TryGetValue(id, out var ov) ? ov as Dictionary<string, object> : null;
                var ordRes = PluginOrder.ResolvePluginOrder(new List<object> { "b" }, OrdLookup);
                var ordOrder = (List<object>)ordRes["order"];
                var ordAuto = (List<object>)ordRes["auto"];
                Check(ordOrder.Count == 2 && (string)ordOrder[0] == "a" && (string)ordOrder[1] == "b"
                    && ordAuto.Count == 1 && (string)ordAuto[0] == "a", "resolvePluginOrder");
                Check((string)PluginOrder.ResolvePluginOrder(new List<object> { "ghost" }, OrdLookup)["error"]
                    == "PLUGIN_UNKNOWN", "resolvePluginOrder unknown");
                Check(DataUtils.Namespace("ab-cd") == "ab_cd" && DataUtils.NamespaceCollides("ab", "ab-cd")
                    && !DataUtils.NamespaceCollides("ab", "abc"), "dataUtils namespaces");
                Check(DataUtils.RecordId("chess_ab_cd", "ab", "chess")
                    && !DataUtils.RecordId("chess_ab_cd", "abc", "chess")
                    && DataUtils.RecordId("enemy_x_1", null, "enemy"), "dataUtils recordId");
                Check(DataUtils.JsonProblems(KitShared.M("a", 1e9 + 1.0, "__proto__", 1.0)).Count == 2,
                    "dataUtils jsonProblems");
                var duMerged = DataUtils.MergeData(
                    KitShared.M("a", KitShared.M("x", 1.0), "b", 1.0),
                    KitShared.M("a", KitShared.M("y", 2.0), "b", 5.0));
                Check((double)((Dictionary<string, object>)duMerged["a"])["x"] == 1.0
                    && (double)((Dictionary<string, object>)duMerged["a"])["y"] == 2.0
                    && (double)duMerged["b"] == 5.0, "dataUtils mergeData");
                var patchBase = KitShared.M("other",
                    KitShared.M("a", 1.0, "list", new List<object> { 1.0, 2.0, 3.0 }),
                    "enemies", KitShared.M(), "config", KitShared.M("modes", KitShared.M()));
                var patchGood = Patch.ApplyPatches(patchBase, new List<object>
                {
                    KitShared.M("op", "set", "file", "other", "path", new List<object> { "a" }, "value", 2.0),
                    KitShared.M("op", "append", "file", "other", "path", new List<object> { "list" },
                        "value", new List<object> { 4.0 }),
                });
                var pgOther = (Dictionary<string, object>)((Dictionary<string, object>)patchGood["data"])["other"];
                Check(((List<object>)patchGood["problems"]).Count == 0 && (double)pgOther["a"] == 2.0
                    && ((List<object>)pgOther["list"]).Count == 4, "applyPatches set/append");
                var patchBad = Patch.ApplyPatches(patchBase, new List<object>
                {
                    KitShared.M("op", "set", "file", "other", "path", new List<object> { "a" }, "value", "x"),
                });
                Check(((List<object>)patchBad["problems"]).Count == 1 && patchBad["data"] == patchBase,
                    "applyPatches refuses");
                var patchAdd = Patch.ApplyPatches(patchBase, new List<object>
                {
                    KitShared.M("op", "add", "file", "enemies", "id", "enemy_x_ab_z",
                        "value", KitShared.M("id", "enemy_x_ab_z")),
                }, KitShared.M("pluginId", "ab"));
                Check(((List<object>)patchAdd["problems"]).Count == 0
                    && ((Dictionary<string, object>)((Dictionary<string, object>)patchAdd["data"])["enemies"])
                        .ContainsKey("enemy_x_ab_z"), "applyPatches add");
                var normed = Patch.NormalizeSettings(
                    KitShared.M("n", KitShared.M("type", "integer", "min", 0.0, "max", 10.0, "step", 2.0,
                        "default", 0.0)), KitShared.M("n", 5.0));
                Check((double)normed["n"] == 0.0, "normalizeSettings off-grid");
                Check((string)RecordsSchema.OPERATOR_ART_SCHEMA["type"] == "object"
                    && ((Dictionary<string, object>)RecordsSchema.OPERATOR_ART_SCHEMA["properties"]).ContainsKey("assets")
                    && (string)RecordsSchema.RECORDS_SCHEMA["title"] == "P1b compact records"
                    && ((List<object>)RecordsSchema.RECORD_SCHEMA["anyOf"]).Count == 2, "recordsSchema");
                var sck = ScriptCheck.CheckScript("import { kit } from 'sp:sdk@1'; const x = 1;");
                Check(Equals(sck["sandboxable"], true) && ((List<object>)sck["imports"]).Count == 1,
                    "checkScript import");
                var sckBad = ScriptCheck.CheckScript("eval('x'); Math.random();");
                Check(Equals(sckBad["sandboxable"], false) && ((List<object>)sckBad["problems"]).Count == 2,
                    "checkScript refuses");
                Check(ScriptCheck.LinkScript("import a from 'sp:sdk@1';", "/sdk.js")
                    == "import a from \"/sdk.js\";", "linkScript");

                var catOk = Catalog.ReadCatalog(KitShared.M("catalog", 1.0, "name", "Test catalogue",
                    "plugins", new List<object>
                    {
                        KitShared.M("id", "demo-plugin", "name", "Demo", "version", "1.2.3", "class", "lang",
                            "url", "https://example.com/demo.zip", "sha256", new string('a', 64)),
                    }));
                Check(Equals(catOk["ok"], true)
                    && ((List<object>)((Dictionary<string, object>)catOk["catalog"])["plugins"]).Count == 1,
                    "catalog read");
                var catEmoji = Catalog.ReadCatalog(KitShared.M("catalog", 1.0, "name", "C",
                    "plugins", new List<object>
                    {
                        KitShared.M("id", "demo-plugin", "name", string.Concat(Enumerable.Repeat("😀", 80)),
                            "version", "1.2.3", "class", "lang",
                            "url", "https://example.com/demo.zip", "sha256", new string('a', 64)),
                    }));
                Check(Equals(catEmoji["ok"], true), "catalog name counts code points");
                var catDup = Catalog.ReadCatalog(KitShared.M("catalog", 1.0, "name", "C",
                    "plugins", new List<object>
                    {
                        KitShared.M("id", "demo-plugin", "name", "A", "version", "1.2.3", "class", "lang",
                            "url", "https://example.com/a.zip", "sha256", new string('a', 64)),
                        KitShared.M("id", "demo-plugin", "name", "B", "version", "1.2.3", "class", "lang",
                            "url", "https://example.com/b.zip", "sha256", new string('a', 64)),
                    }));
                Check(Equals(catDup["ok"], false) && ((List<object>)catDup["problems"]).Any(p =>
                    Equals(((Dictionary<string, object>)p)["code"], "PLUGIN_CATALOG_ID")), "catalog duplicate id");
                Check(Catalog.IsCatalogUrl("https://127.0.0.1/x.zip")
                    && !Catalog.IsCatalogUrl("https://user:pass@example.com/x.zip")
                    && !Catalog.IsCatalogUrl("https://localhost/x.zip"), "catalog urls");
                Check(Catalog.CompareSemver("1.0.0-beta", "1.0.0") == 0
                    && Catalog.CompareSemver("1.2.3", "1.2.4") < 0, "catalog semver");
                var stEntry = KitShared.M("version", "1.2.3");
                Check(Equals(Catalog.EntryStatus(stEntry, "1.2.2")["status"], "updatable")
                    && Equals(Catalog.EntryStatus(stEntry, Catalog.NotInstalled)["status"], "available")
                    && Equals(Catalog.EntryStatus(stEntry, null)["status"], "installed")
                    && Equals(Catalog.EntryStatus(KitShared.M("version", "1.2.3", "app", ">=0.5.0"),
                        "1.2.3")["status"], "incompatible"), "catalog entry status");
                var catAnnotated = Catalog.AnnotateCatalog(
                    KitShared.M("plugins", new List<object> { KitShared.M("id", "demo-plugin", "version", "1.2.3") }),
                    id => id == "demo-plugin" ? (object)"1.2.2" : Catalog.NotInstalled);
                Check(Equals(((Dictionary<string, object>)catAnnotated[0])["status"], "updatable")
                    && Equals(((Dictionary<string, object>)catAnnotated[0])["installedVersion"], "1.2.2"),
                    "catalog annotate");

                var offFile = Offers.ReadOfferFile(KitShared.M("offer", 1.0, "id", "draft",
                    "when", KitShared.M("at", "battleCheck"),
                    "options", KitShared.M("source", "cards.json")));
                Check(offFile["offer"] != null && ((List<object>)offFile["problems"]).Count == 0, "offer file");
                var offRounds = Offers.ReadRounds(new List<object> { 3.0, 1.0, 3.0 });
                Check(((List<object>)offRounds["rounds"]).Count == 2 && Offers.RoundsMatch(offRounds, 3.0)
                    && !Offers.RoundsMatch(offRounds, 2.0), "offer rounds");
                Check(Offers.RoundsText(Offers.ReadRounds(KitShared.M("every", 2.0))) == "every 2",
                    "offer roundsText");
                Check(Offers.EffectProblem(KitShared.M("funds", 1001.0), "apply") == "apply.funds: wrong value",
                    "offer effect");
                var offCards = Offers.ReadOfferCards(new List<object>
                {
                    KitShared.M("id", "a", "name", "A", "desc", "d", "icon", "funds",
                        "apply", KitShared.M("funds", 5.0)),
                }, KitShared.M("slots", 1.0));
                Check(((List<object>)offCards["cards"]).Count == 1
                    && ((List<object>)offCards["problems"]).Count == 0, "offer cards");
                var offWin = (Dictionary<string, object>)offFile["offer"];
                Check(Offers.OfferAt(offWin, KitShared.M("at", "battleCheck", "round", 7.0))
                    && !Offers.OfferAt(offWin, KitShared.M("at", "prep", "round", 7.0)), "offerAt");
                Check(Offers.OffersAt(new List<object>
                    {
                        KitShared.M("pluginId", "demo-plugin", "offers", new List<object> { offWin }),
                    }, KitShared.M("at", "battleCheck", "round", 2.0)).Count == 1, "offersAt");

                Check(Steps.STEP_TICK == 1.0 / 30.0 && Steps.STEP_PER_TICK == 8.0, "step constants");
                Check(Steps.IsStepKey("interval") && Steps.IsStepKey("a@period") && Steps.IsStepKey("cost")
                    && !Steps.IsStepKey("costly") && Steps.IsStepKey("coin_cnt"), "step keys");
                Check(Steps.StepOf("unknown", 0.02) == 0.02
                    && Steps.StepOf("unknown", 0.001) == Steps.STEP_TICK, "stepOf");
                Check(Steps.BurstLimit(10.0) == 100.0 && Steps.BurstLimit(-1.0) == 64.0, "burstLimit");

                Check(ScriptLoad.ScriptExecution(new List<object> { KitShared.M("execution", "trusted") }) == "trusted"
                    && ScriptLoad.ScriptExecution(new List<object>()) == null, "scriptExecution");
                bool execMismatch = false;
                try
                {
                    ScriptLoad.ScriptExecution(new List<object>
                    {
                        KitShared.M("execution", "sandbox", "class", "script"),
                        KitShared.M("execution", "trusted"),
                    });
                }
                catch (ScriptLoad.ScriptLoadError e) { execMismatch = e.Message == "script execution mode mismatch"; }
                Check(execMismatch, "scriptExecution mixed modes");
                var slSources = ScriptLoad.BrowserScriptSources(KitShared.M(
                    "manifestSource", "{\"entry\":{\"sim\":\"main.js\"}}",
                    "sources", KitShared.M("main.js", "import a from 'sp:sdk@1';", "other.js", "const a = 1;")));
                Check(slSources["main.js"] is string slLinked && slLinked.Contains("/shared/plugins/sdk.js")
                    && Equals(slSources["other.js"], "const a = 1;"), "browserScriptSources");
                Check(ScriptLoad.ScriptUrl("0123456789abcdefXYZ", "demo-plugin", "main.js")
                    == "/cs/0123456789abcdef/scripts/demo-plugin/main.js", "scriptUrl");
                var slDesc = KitShared.M("id", "demo-plugin", "class", "script",
                    "manifestSource", "{\"class\":\"script\",\"id\":\"demo-plugin\",\"entry\":{\"sim\":\"main.js\"}}",
                    "sources", KitShared.M("main.js", "const a = 1;"));
                var slInput = KitShared.M("plugins", new List<object>
                {
                    KitShared.M("id", "demo-plugin", "files", KitShared.M(
                        "@script", Sha256.Sha256Hex(Notices.Stringify(slDesc)),
                        "plugin.json", Sha256.Sha256Hex(slDesc["manifestSource"]),
                        "main.js", Sha256.Sha256Hex("const a = 1;"))),
                });
                ScriptLoad.VerifyScripts(new List<object> { slDesc }, slInput);
                bool verifyBad = false;
                try
                {
                    var tampered = (List<object>)slInput["plugins"];
                    ((Dictionary<string, object>)tampered[0])["files"] = KitShared.M(
                        "@script", Sha256.Sha256Hex(Notices.Stringify(slDesc)),
                        "plugin.json", Sha256.Sha256Hex(slDesc["manifestSource"]),
                        "main.js", Sha256.Sha256Hex("const b = 2;"));
                    ScriptLoad.VerifyScripts(new List<object> { slDesc }, slInput);
                }
                catch (ScriptLoad.ScriptLoadError e) { verifyBad = e.Message == "plugin entry hash mismatch: main.js"; }
                Check(verifyBad, "verifyScripts refuses entry hash");

                Check((double)Sandbox.SANDBOX_LIMITS["files"] == 64
                    && (double)Sandbox.SANDBOX_LIMITS["bytes"] == 1048576, "sandbox limits");
                Check(Sandbox.LocalPath("a/b.js") && !Sandbox.LocalPath("../a.js")
                    && !Sandbox.LocalPath("a/b.txt"), "sandbox localPath");
                Check(Sandbox.ResolveSandboxImport("./b.js", "a/main.js") == "a/b.js"
                    && Sandbox.ResolveSandboxImport("../b.js", "a/main.js") == "b.js"
                    && Sandbox.ResolveSandboxImport("sp:sdk@1", "x/y.js") == "sp:sdk@1", "sandbox resolve");
                bool sandboxEscape = false;
                try { Sandbox.ResolveSandboxImport("../../b.js", "a/main.js"); }
                catch (Sandbox.SandboxError e)
                {
                    sandboxEscape = e.Code == "PLUGIN_SANDBOX_IMPORT"
                        && e.Message == "PLUGIN_SANDBOX_IMPORT: ../../b.js";
                }
                Check(sandboxEscape, "sandbox resolve refuses escape");

                Check(PluginLimits.PLUGIN_SPAWN_ENTRIES == 64 && PluginLimits.PLUGIN_SPAWN_TOTAL == 600
                    && PluginLimits.PLUGIN_OFFER_SLOTS == 6 && PluginLimits.PLUGIN_GAIN_COUNT_KEYS.Count == 2,
                    "limits constants");
                Check(PluginLimits.DataBound(5.0) == 64 && PluginLimits.DataBound(10.0) == 100
                    && PluginLimits.DataBound(-1.0) == 64, "limits dataBound");
                Check(PluginLimits.BoundedCount(2.5, 10.0, 7.0) == 2.5
                    && PluginLimits.BoundedCount("abc", 10.0, 7.0) == 7.0
                    && PluginLimits.BoundedCount(new List<object> { 5.0 }, 10.0, 7.0) == 5.0,
                    "limits boundedCount");
                Check(PluginLimits.IsStepKey("a@interval") && !PluginLimits.IsStepKey("xinterval"),
                    "limits isStepKey");

                var bbRange = OfficialBounds.OfficialBbRange("interval");
                Check((double)bbRange["max"] > 0 && (double)bbRange["max"] == -(double)bbRange["min"]
                    && (double)bbRange["positiveMin"] > 0, "officialBbRange");
                Check((double)OfficialBounds.OfficialBbRange("none_key")["max"] == 64, "officialBbRange unknown");
                var boundBad = new List<object>();
                OfficialBounds.AppendOfficialBounds(
                    KitShared.M("config", KitShared.M("economy",
                        KitShared.M("rewardOffer", KitShared.M("count", 7.0)))),
                    KitShared.M(),
                    (p, m, c) => boundBad.Add(KitShared.L(p, m, c)));
                Check(boundBad.Count == 1
                    && Equals(((List<object>)boundBad[0])[0], "config.economy.rewardOffer.count")
                    && Equals(((List<object>)boundBad[0])[2], "PLUGIN_DATA_BOUND"), "appendOfficialBounds");

                var vData = KitShared.M(
                    "config", KitShared.M("unite", KitShared.M("templates", KitShared.M()), "modes", KitShared.M()),
                    "chess", KitShared.M(),
                    "bonds", KitShared.M("b1", KitShared.M("bondId", "b1", "members", new List<object>(),
                        "thresholds", new List<object>(), "effectId", "e1")),
                    "garrisons", KitShared.M(), "items", KitShared.M(), "bands", KitShared.M(),
                    "effects", KitShared.M(),
                    "choices", KitShared.M("pools", KitShared.M(),
                        "cards", KitShared.M("bounty", new List<object>())),
                    "enemies", KitShared.M(), "factions", KitShared.M("entries", KitShared.M()),
                    "waves", KitShared.M(), "stages", KitShared.M(), "bosses", KitShared.M(),
                    "tokens", KitShared.M());
                var vErrs = Validate.ValidateReferences(vData);
                Check(vErrs.Count == 2 && Equals(vErrs[0], "bond b1: no thresholds")
                    && Equals(vErrs[1], "bond b1: effect e1 missing"), "validateReferences");

                var vdData = KitShared.M(
                    "config", KitShared.M("modes", KitShared.M(), "economy", KitShared.M(),
                        "unite", KitShared.M("templates", KitShared.M())),
                    "chess", KitShared.M(), "bonds", KitShared.M(), "garrisons", KitShared.M(),
                    "items", KitShared.M(), "bands", KitShared.M(), "effects", KitShared.M(),
                    "choices", KitShared.M("pools", KitShared.M(),
                        "cards", KitShared.M("bounty", new List<object>())),
                    "enemies", KitShared.M(), "factions", KitShared.M("entries", KitShared.M()),
                    "waves", KitShared.M(), "stages", KitShared.M(), "bosses", KitShared.M(),
                    "tokens", KitShared.M(),
                    "backups", KitShared.M("diy", KitShared.M("slots", KitShared.M(),
                        "operators", KitShared.M(), "ownedPool", new List<object>()), "units", KitShared.M()));
                Check(Validate.ValidateData(vdData).Count == 0, "validateData clean");
                var vdBad = new Dictionary<string, object>(vdData, StringComparer.Ordinal);
                vdBad.Remove("enemies");
                var vdProblems = Validate.ValidateData(vdBad);
                Check(vdProblems.Count == 1
                    && Equals(((Dictionary<string, object>)vdProblems[0])["message"], "data table required"),
                    "validateData table");

                Check(Ui.UI_API == 1 && (double)Ui.UI_LIMITS["messageBytes"] == 8192, "ui constants");
                Check(!Ui.IsMatchIntent(KitShared.M("t", "b.snap"))
                    && Ui.IsMatchIntent(KitShared.M("g.play", 1.0)) && Ui.IsIntentType("room.join"),
                    "ui intents");
                var uiMsg = Ui.ValidatePluginMessage(KitShared.M("v", 1.0, "t", "notice", "text", "hi"));
                Check(Equals(uiMsg["ok"], true)
                    && Equals(((Dictionary<string, object>)uiMsg["msg"])["text"], "hi"),
                    "ui validatePluginMessage");
                Check(Equals(Ui.ValidatePluginMessage(KitShared.M("v", 2.0, "t", "ready"))["reason"], "version"),
                    "ui message version");
                var uiLimiter = Ui.CreateRateLimiter(2, 2, () => 0);
                Check(uiLimiter.Allow("p") && uiLimiter.Allow("p") && !uiLimiter.Allow("p"), "ui rate limiter");
                Check(Ui.ClampHeight(100.6) == 101 && Ui.ClampNotice("  a  b ") == "a b", "ui clamp");
                var uiSlots = Ui.CreateSlotTable();
                Check(Equals(uiSlots.Request("p1", "hud.right", new List<object> { "hud.right" })["ok"], true)
                    && Equals(uiSlots.Request("p2", "hud.right", new List<object> { "hud.right" })["ok"], false),
                    "ui slots");

                Check(Equals(Ui.SubsetPublic(KitShared.M("phase", "prep", "paused", 1.0))["paused"], false),
                    "ui subsetPublic");
                var uiPriv = Ui.SubsetPrivate(KitShared.M("lp", 3.0,
                    "hand", new List<object> { KitShared.M("uid", 1.0) }));
                Check(((List<object>)uiPriv["hand"]).Count == 1, "ui subsetPrivate");
                var uiEv = Ui.SanitizeEvent(new List<object> { "dmg", 1.0, 10.0, "phys", "r" });
                Check(Equals(uiEv["unitId"], 1.0) && Equals(uiEv["amount"], 10.0)
                    && Equals(uiEv["kind"], "phys") && Equals(uiEv["crit"], true), "ui sanitizeEvent");
                var uiBattle = Ui.BattlePayload(KitShared.M("snap", KitShared.M("t", "b.snap", "a", 1.0)));
                Check(!((Dictionary<string, object>)uiBattle["snap"]).ContainsKey("t")
                    && ((List<object>)uiBattle["events"]).Count == 0, "ui battlePayload");
                Check(Ui.FrameEntryAllowed("demo-plugin", "/p/demo-plugin/abcdef01/ui/index.html")
                    && !Ui.FrameEntryAllowed("demo-plugin", "/p/demo-plugin/abcdef01/../x.html"),
                    "ui frame entry");
                Check(Ui.FramePageUrl("demo-plugin", "ui/index.html", new string('a', 64))
                    == "/p/demo-plugin/aaaaaaaa/ui/index.html", "ui frame url");
                Check(Equals(Ui.NetSlot(null, 5.0, 1000.0)["send"], true)
                    && Equals(Ui.NetSlot(100.0, 500.0, 1000.0)["wait"], 600.0), "ui netSlot");

                Check(Visual.VISUAL_HASH_VERSION == 2 && Visual.PLUGIN_FILES_URL == "/p/"
                    && Visual.LOCK_FILE == "plugin.lock.json", "visual constants");
                Check(Visual.IsAssetKey("a/b-1") && !Visual.IsAssetKey("a b") && !Visual.IsAssetKey("__proto__")
                    && Visual.IsSkinKey("c@1#2") && !Visual.IsSkinKey("a/b"), "visual keys");
                var visVanilla = KitShared.M("chars", KitShared.M("c1", KitShared.M("avatar", "old.png")),
                    "enemies", KitShared.M("e1", KitShared.M("icon", "e1.png",
                        "spineLocal", KitShared.M("skel", "e1.skel"))));
                var visOv = Visual.ReadAssetOverlay(KitShared.M(
                    "chars", KitShared.M("c1", KitShared.M("avatar", "art/a.png")),
                    "enemies", KitShared.M("e1", KitShared.M("spine", KitShared.M("skel", "art/s.skel")))),
                    KitShared.M("vanilla", visVanilla,
                        "permissions", new List<object> { "assets.override" },
                        "has", (Func<string, bool>)(rel => true)));
                Check(((List<object>)visOv["ops"]).Count == 3 && ((List<object>)visOv["problems"]).Count == 0,
                    "visual readAssetOverlay");
                Check(Visual.LocateAssetPath(new List<object> { "chars", "c1", "skins", "s1", "name" })?.key == "c1"
                    && Visual.LocateAssetPath(new List<object> { "chars", "c1", "nope" }) == null,
                    "visual locate");

                var visDoc = KitShared.M("visual", KitShared.M("overlays", new List<object> {
                        KitShared.M("id", "p", "version", "1", "files", KitShared.M("a.png", new string('a', 64))) }),
                    "writes", new List<object> { KitShared.M("id", "p", "ops", new List<object> {
                        KitShared.M("at", new List<object> { "chars", "c1", "avatar" }, "file", "a.png") }) });
                var visSet = Visual.PrepareVisualDoc(visDoc);
                Check(visSet.ops.Count == 1 && visSet.urls.Count == 1
                    && visSet.urls[0] == "/p/p/aaaaaaaa/a.png", "visual prepare");
                var visLay = Visual.LayVisualOps(KitShared.M("chars", KitShared.M("c1",
                        KitShared.M("avatar", "own.png"))),
                    new List<Visual.PreparedSet> { visSet }, null);
                var visManifest = (Dictionary<string, object>)visLay["manifest"];
                Check(Equals(((Dictionary<string, object>)((Dictionary<string, object>)visManifest["chars"])["c1"])["avatar"],
                    "/p/p/aaaaaaaa/a.png"), "visual lay");

                var visApplied = (Dictionary<string, object>)Visual.ApplyOps(
                    KitShared.M("x", 1.0, "y", KitShared.M("z", 2.0)),
                    new List<object> { KitShared.M("at", new List<object> { "x" }, "value", Visual.Undefined) });
                Check(!visApplied.ContainsKey("x")
                    && Equals(((Dictionary<string, object>)visApplied["y"])["z"], 2.0), "visual applyOps");
                var visMerged = Visual.MergePluginOps(new List<object> {
                    KitShared.M("id", "a", "ops", new List<object> {
                        KitShared.M("at", new List<object> { "chars", "c1", "avatar" }) }),
                    KitShared.M("id", "b", "ops", new List<object> {
                        KitShared.M("at", new List<object> { "chars", "c1", "avatar" }) }) });
                Check(((List<object>)visMerged["warnings"]).Count == 1, "visual merge");

                var visHash = Visual.VisualHashOf(KitShared.M("assets", new string('d', 64),
                    "overlays", new List<object>()));
                Check(visHash.Length == 64 && Visual.IsVisualHash(visHash), "visual hash");
                var visChecked = KitShared.M("visual", KitShared.M("v", 2.0, "vs", visHash,
                        "assets", new string('d', 64), "overlays", new List<object>()),
                    "writes", new List<object>());
                Check(Visual.CheckVisualDoc(visChecked, visHash) == null
                    && Visual.CheckVisualDoc(visChecked, "zz") == "no visual hash to check against",
                    "visual check document");

                var visLock = (Dictionary<string, object>)Visual.ReadPluginLock(KitShared.M("lock", 1.0,
                    "files", KitShared.M("a.png", KitShared.M("sha256", new string('a', 64), "bytes", 1.0))))["lock"];
                Check(visLock != null && ((Dictionary<string, object>)visLock["files"]).ContainsKey("a.png"),
                    "visual readPluginLock");

                Check(Surface.SURFACE_SINCE == "0.3.0" && Surface.SURFACE_SINCE_NEXT == "0.4.0"
                    && Sdk.SDK_ID == "sp:sdk@1", "surface constants");
                var surfNames = Surface.OverlayNames();
                Check(surfNames.Contains("overlay.chars.avatar") && surfNames.Contains("overlay.chars.skins.*")
                    && surfNames.Contains("overlay.audio.bgm.combat") && surfNames.Contains("overlay.enemies.spine"),
                    "surface overlayNames");
                var recNames = Surface.RecordNames();
                Check(((List<object>)recNames["operator"]).Count > 0
                    && ((List<object>)recNames["generic"]).Count > 0, "surface recordNames");
                var surfRows = Surface.BuildSurface();
                Check(surfRows.Count == 401
                    && Surface.SurfaceMarkdown(surfRows).StartsWith("| name | stability | since | anchor |",
                        StringComparison.Ordinal), "surface buildSurface");
                Check(Surface.UncoveredSdkExports(KitShared.M("kit", 1.0, "extra", 1.0), surfRows).Count == 1,
                    "surface uncoveredSdkExports");

                var tier7Status = (Dictionary<string, object>)ChessAuthoring.TIER7["status"];
                Check((double)ChessAuthoring.TIER7["price"] == 5
                    && Equals(((Dictionary<string, object>)tier7Status["golden"])["skillLevel"], 10.0),
                    "chessAuthoring TIER7");
                var recText = Records.Text(KitShared.M("descRaw", "{atk} {atk:0%} <@x>y</>",
                    "bb", KitShared.M("atk", 12.5)));
                Check(Equals(recText["desc"], "12.5 1250% y"), "records text");
                var recMeta = Records.OperatorMetadataProblems(KitShared.M("op", 1.0,
                        "origin", KitShared.M("chessId", "nope")), "smoke",
                    KitShared.M("chess", KitShared.M()));
                Check(recMeta.Count == 1
                    && Equals(((Dictionary<string, object>)recMeta[0])["code"], "PLUGIN_RECORD_ORIGIN"),
                    "records metadata");
                var recBadId = Records.ExpandRecords(KitShared.M("stages", KitShared.M()),
                    new List<object>(), "Bad_ID");
                Check(((List<object>)recBadId["problems"]).Count == 1, "records plugin id");
                var recOut = Records.ExpandRecords(KitShared.M("stages", KitShared.M()),
                    new List<object> { KitShared.M("file", "stages", "id", "stage_x_smoke_s",
                        "value", KitShared.M()) }, "smoke");
                var recStages = (Dictionary<string, object>)((Dictionary<string, object>)recOut["data"])["stages"];
                Check(((List<object>)recOut["problems"]).Count == 0
                    && ((Dictionary<string, object>)recStages["stage_x_smoke_s"])["size"] is List<object>,
                    "records expandRecords");

                Check(TextPatterns.TEXT_COUNT_PATTERNS.Count == 14
                    && TextNumber.TextFinite("连续攻击十次",
                        new System.Text.RegularExpressions.Regex(@"连续攻击(\d+|[一二两三四五六七八九十])次"), 0) == 10
                    && TextNumber.TextCount("至多99只",
                        new System.Text.RegularExpressions.Regex(@"至多(\d+)只"), 0, "at-most-pack") == 64,
                    "textNumber");

                Debug.Log("PORT-VFX OK tiles=" + drawn + " playable=" + playable + " quads=" + quads.Count
                    + " pen=" + zones.Lower.Tiles.Count + "/" + zones.Upper.Tiles.Count
                    + " figures=" + layout.Figures.Count + " clips=" + clips.Count
                    + " board=" + bb.tiles + " edges=" + bb.edges.Count + " devices=" + bb.devices.Count);
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-VFX FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool ok, string what)
        {
            if (!ok) throw new Exception("mismatch: " + what);
        }
    }
}


