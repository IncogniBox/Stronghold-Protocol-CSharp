// unity/Port/Assets/Port/Editor/PortPickSmoke.cs
//
// 拾取冒烟：跑战斗到 t=6，取干员 / 敌人标记的屏幕坐标调用 host.PickAt（render/pick.js 的 pickBattle），
// 断言选中的就是那个单位；空地返回 null；HUD 选中行显示该单位。
//
//   Unity.exe -batchmode -quit -projectPath unity/Port -executeMethod Stronghold.Port.Editor.PortPickSmoke.Run
using System;
using System.Collections.Generic;
using System.IO;
using Stronghold.Port;
using Stronghold.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Stronghold.Port.Editor
{
    public static class PortPickSmoke
    {
        const int W = 640, H = 360;

        public static void Run()
        {
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("PortPick");
                var host = go.AddComponent<PortBattleHost>();
                host.use3D = true;
                host.prepMode = false;   // 拾取用例要一场已经开打的战斗
                host.speed = 4f;
                host.Start();
                host.SetViewport(W, H);
                var rt = new RenderTexture(W, H, 24);
                host.ViewCamera.targetTexture = rt;

                int guard = 0;
                while (host.Battle.time < 4 && !host.Battle.finished && guard++ < 2000) host.Tick(0.25);
                host.Tick(0.05);   // 刚出生那一帧的视图 alpha 还是 0（淡入 4/s），再推一帧让所有单位可拾取

                int pickedAlly = -1, pickedEnemy = -1;
                foreach (var u in host.Battle.units)
                {
                    if (!u.alive || !u.deployed) continue;
                    if (host.UnitAlpha(u.id) < 0.05f) continue;   // 淡入 / 淡出里看不见的视图不参与拾取（pick.js）
                    double x = u.x, y = u.y;
                    if (host.TrySample(u.id, out var s)) { x = s.x; y = s.y; }
                    var sp = host.ViewCamera.WorldToScreenPoint(PortCameraRig.WorldOf(x, y, host.UnitZOf(u.id)));
                    if (sp.z < 0) continue;
                    var hit = host.PickAt(new Vector2(sp.x, sp.y));
                    if (u.side == "ally" && pickedAlly < 0)
                    {
                        if (hit == null || Convert.ToInt32(hit.id) != u.id)
                            throw new Exception("ally pick mismatch at " + u.id + " got " + (hit != null ? hit.id : null));
                        pickedAlly = u.id;
                    }
                    else if (u.side == "enemy" && pickedEnemy < 0)
                    {
                        if (hit == null || Convert.ToInt32(hit.id) != u.id)
                            throw new Exception("enemy pick mismatch at " + u.id + " got " + (hit != null ? hit.id : null));
                        pickedEnemy = u.id;
                    }
                }
                if (pickedAlly < 0) throw new Exception("no ally picked");
                if (pickedEnemy < 0) throw new Exception("no enemy picked");

                var empty = host.PickAt(new Vector2(4f, 4f));
                if (empty != null) throw new Exception("empty corner picked " + empty.id);

                var ally = host.UnitById(pickedAlly);
                var asp = host.ViewCamera.WorldToScreenPoint(PortCameraRig.WorldOf(ally.x, ally.y, host.UnitZOf(ally.id)));
                host.Select(host.PickAt(new Vector2(asp.x, asp.y)));
                host.SyncUnits();   // 选中后刷新标记/高亮
                var hud = go.GetComponent<PortHud>();
                if (hud == null || !hud.Selection().Contains("#" + pickedAlly))
                    throw new Exception("hud selection line: " + (hud != null ? hud.Selection() : "no hud"));
                var detail = hud.Detail();
                if (detail.Length < 3) throw new Exception("hud detail lines: " + detail.Length);
                if (!detail[0].Contains("#" + pickedAlly)) throw new Exception("hud detail first line: " + detail[0]);
                if (host.SelectionRing == null || !host.SelectionRing.activeSelf)
                    throw new Exception("selection ring missing");
                var ringPos = host.SelectionRing.transform.position;
                if (Math.Abs(ringPos.x - (float)ally.x) > 0.05f || Math.Abs(ringPos.z - (float)ally.y) > 0.05f)
                    throw new Exception("selection ring off: " + ringPos + " vs " + ally.x + "," + ally.y);

                // 地块悬停：可部署格投到屏幕上再拾取，HoverGround / HoverDeploy / HUD 行都要对上
                var sets = Placement.DeploySetsOf(host.Stage);
                PickGround hovered = null;
                string hoveredKind = null;
                for (int r = 0; r < host.BoardRows && hovered == null; r++)
                {
                    for (int c = 0; c < host.BoardCols; c++)
                    {
                        var key = GameLogicShared.TileKey(r, c);
                        string kind = sets.melee.Contains(key) ? "melee"
                            : sets.ranged.Contains(key) ? "ranged" : null;
                        if (kind == null) continue;
                        var quad = Projection.TileQuad(host.Proj, r, c, 0.0);
                        double sx = 0, sy = 0;
                        foreach (var p in quad) { sx += p.x; sy += p.y; }
                        sx /= quad.Count; sy /= quad.Count;
                        host.PickAt(new Vector2((float)sx, (float)(H - sy)));
                        if (host.HoverGround != null && host.HoverGround.row == r && host.HoverGround.col == c)
                        {
                            hovered = host.HoverGround;
                            hoveredKind = kind;
                            break;
                        }
                    }
                }
                if (hovered == null) throw new Exception("no deploy tile hovered");
                if (host.HoverDeploy != hoveredKind)
                    throw new Exception("hover deploy: " + host.HoverDeploy + " vs " + hoveredKind);
                var tileLine = hud.TileLine();
                var wantTile = "tile " + hovered.row + "," + hovered.col + "  ";
                if (!tileLine.StartsWith(wantTile) || !tileLine.Contains("deploy=" + hoveredKind))
                    throw new Exception("hud tile line: " + tileLine);

                host.ViewCamera.targetTexture = null;
                Debug.Log("PORT-PICK OK ally=" + pickedAlly + " enemy=" + pickedEnemy + " empty=null");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("PORT-PICK FAIL " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
