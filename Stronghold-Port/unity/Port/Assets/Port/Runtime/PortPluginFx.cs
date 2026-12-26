// unity/Port/Assets/Port/Runtime/PortPluginFx.cs
//
// 作者插件特效的 Unity 层：把移植后的纯逻辑 `VfxPluginPlayer`（render/vfx/pluginPlayer.js）接到 Unity 上。
//   * 翻页精灵（`IPluginBoard`）：每个精灵一块面向相机的四边形，UV 由帧矩形给；屏幕像素位置用移植后的投影
//     反算回棋盘坐标（`ProjCamera.Unproject`），尺寸按同一处的「每格像素」（`ScaleAt`）换成格。
//   * 官方 prefab 类插件（`IPluginOfx`）：交给宿主已有的 `PortFxOfficialView`（坐标与 `FxPlace` 同为客户端战斗帧，
//     渲染帧换算在那一层写顶点时做）。
//   * `IPluginAssets.ManifestFx` 是插件 fx 清单：本工程从数据表的 `pluginFx`（插件 id → 载荷）取，
//     没有安装任何带 fx 的插件时是空表（翻页与 prefab 都不播，与客户端一致）。
using System;
using System.Collections.Generic;
using System.Linq;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    /// <summary>插件翻页精灵的绘制面（Pixi 精灵路径的 Unity 替身）。</summary>
    public sealed class PortPluginBoard : IPluginBoard
    {
        sealed class Slot
        {
            public GameObject go;
            public Mesh mesh;
            public Material mat;
            public Texture2D tex;
            public float ax = 0.5f, ay = 0.5f, z = 0.4f;
            public float px, py, w = 1f, h = 1f;
            public bool visible = true;
            public bool placed;
        }

        readonly Transform _parent;
        readonly Func<ProjCamera> _proj;
        readonly Func<Camera> _cam;
        readonly Dictionary<IPluginSprite, Slot> _slots = new Dictionary<IPluginSprite, Slot>();
        readonly List<Slot> _all = new List<Slot>();
        int _order;

        public PortPluginBoard(Transform parent, Func<ProjCamera> proj, Func<Camera> cam)
        {
            _parent = parent;
            _proj = proj;
            _cam = cam;
        }

        /// <summary>活着的精灵数（冒烟断言用）。</summary>
        public int Sprites => _all.Count;
        /// <summary>这一帧真正显示的精灵数。</summary>
        public int Visible { get; private set; }
        /// <summary>最近一次 SetFrame 的帧矩形宽度（像素；冒烟断言用）。</summary>
        public float LastFrameWidth { get; private set; }

        public object BaseTexture(string url)
        {
            var tex = string.IsNullOrEmpty(url) ? null : PortAssets.Texture(url);
            return tex;
        }

        /// <summary>一张贴图（本工程里就是贴图本身；帧矩形在 `SetFrame` 里换 UV）。</summary>
        public object Texture(object baseTex) => baseTex;

        public IPluginSprite Sprite(object texture, double[] anchor, bool additive)
        {
            var tex = texture as Texture2D;
            var go = new GameObject("pluginFx");
            go.transform.SetParent(_parent, false);
            var mesh = new Mesh { name = "pluginFx" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0),
                new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var sh = Shader.Find("Port/FxBasic");
            var mat = new Material(sh ?? Shader.Find("Sprites/Default"));
            if (sh != null)
            {
                // 精灵本来就是屏幕空间的一块贴图：不写深度、总通过深度测试，靠 renderOrder 压在最上面
                mat.SetFloat("_SrcBlend", 5);
                mat.SetFloat("_DstBlend", additive ? 1 : 10);
                mat.SetFloat("_ZWrite", 0);
                mat.SetFloat("_ZTest", 8);
                mat.SetFloat("_Cull", 0);
            }
            mat.mainTexture = tex;
            mr.sharedMaterial = mat;
            mr.sortingOrder = 40 + (_order++ % 8);
            var slot = new Slot
            {
                go = go, mesh = mesh, mat = mat, tex = tex,
                ax = anchor != null && anchor.Length > 0 ? (float)anchor[0] : 0.5f,
                ay = anchor != null && anchor.Length > 1 ? (float)anchor[1] : 0.5f,
            };
            var sprite = new Handle { slot = slot };
            _slots[sprite] = slot;
            _all.Add(slot);
            return sprite;
        }

        sealed class Handle : IPluginSprite
        {
            public Slot slot;
        }

        public void AddChild(IPluginSprite sprite) { }

        public bool BaseValid(IPluginSprite sprite) => SlotOf(sprite)?.tex != null;

        /// <summary>帧矩形（贴图左上角原点的像素；Unity 贴图是左下角，这里把 V 翻过来）。</summary>
        public void SetFrame(IPluginSprite sprite, double x, double y, double w, double h)
        {
            var s = SlotOf(sprite);
            if (s == null || s.tex == null || w <= 0 || h <= 0) return;
            float tw = s.tex.width, th = s.tex.height;
            float u0 = (float)(x / tw), u1 = (float)((x + w) / tw);
            float v1 = 1f - (float)(y / th), v0 = 1f - (float)((y + h) / th);
            s.mesh.uv = new[] { new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1) };
            LastFrameWidth = (float)w;
        }

        public void SetVisible(IPluginSprite sprite, bool visible)
        {
            var s = SlotOf(sprite);
            if (s != null) s.visible = visible;
        }

        public void SetPosition(IPluginSprite sprite, double x, double y)
        {
            var s = SlotOf(sprite);
            if (s == null) return;
            s.px = (float)x; s.py = (float)y; s.placed = true;
        }

        public void SetSize(IPluginSprite sprite, double w, double h)
        {
            var s = SlotOf(sprite);
            if (s == null) return;
            s.w = Mathf.Max(0.0001f, (float)w); s.h = Mathf.Max(0.0001f, (float)h);
        }

        /// <summary>每帧把屏幕上的像素位置 / 尺寸换成世界位置与格尺寸（锚点也在这里生效）。</summary>
        public void Flush()
        {
            Visible = 0;
            var proj = _proj != null ? _proj() : null;
            var cam = _cam != null ? _cam() : null;
            foreach (var s in _all)
            {
                bool show = s.visible && s.placed && proj != null;
                if (!show) { s.go.SetActive(false); continue; }
                // 锚点：Pixi 的 (0.5,0.5) 是中心，(0,0) 是左上角
                float cx = s.px + (0.5f - s.ax) * s.w;
                float cy = s.py + (0.5f - s.ay) * s.h;
                var hit = proj.Unproject(cx, cy, s.z);
                if (hit == null) { s.go.SetActive(false); continue; }
                float k = (float)proj.ScaleAt(hit.Value.x, hit.Value.y, s.z);
                if (!(k > 1e-6f)) { s.go.SetActive(false); continue; }
                s.go.transform.position = PortCameraRig.WorldOf(hit.Value.x, hit.Value.y, s.z);
                if (cam != null) s.go.transform.rotation = cam.transform.rotation;
                s.go.transform.localScale = new Vector3(s.w / k, s.h / k, 1f);
                s.go.SetActive(true);
                Visible++;
            }
        }

        public void DestroySprite(IPluginSprite sprite)
        {
            var s = SlotOf(sprite);
            if (s == null) return;
            if (s.mesh != null) UnityEngine.Object.Destroy(s.mesh);
            if (s.go != null) UnityEngine.Object.Destroy(s.go);
            _slots.Remove(sprite);
            _all.Remove(s);
        }

        public void DestroyTexture(IPluginSprite sprite, bool destroyBase) { }
        public void DestroyBase(object baseTex) { }

        Slot SlotOf(IPluginSprite sprite)
            => sprite is Handle h && h.slot != null ? h.slot : null;
    }

    /// <summary>插件 fx 清单（`assets.manifest.fx`；本工程取数据表的 `pluginFx`）。</summary>
    public sealed class PortPluginAssets : IPluginAssets
    {
        public PortPluginAssets(Dictionary<string, object> manifestFx) { ManifestFx = manifestFx; }
        public Dictionary<string, object> ManifestFx { get; }
    }

    /// <summary>官方 prefab 类插件特效的 spawn 面（交给宿主的 `PortFxOfficialView`）。</summary>
    public sealed class PortPluginOfx : IPluginOfx
    {
        readonly PortFxOfficialView _view;
        readonly PortFx _fx;

        public PortPluginOfx(PortFxOfficialView view, PortFx fx) { _view = view; _fx = fx; }

        public bool Active => _view != null && _view.Active;

        public void NotePluginUnit(string unit) { }

        public IPluginHandle Spawn(string key, double[] pos, Dictionary<string, object> owner, bool loop)
        {
            if (_view == null || string.IsNullOrEmpty(key)) return null;
            // 插件 API 的坐标与 `FxPlace` 同为客户端战斗帧（渲染帧换算在 `PortFxOfficialView` 里做）
            var handle = _view.SpawnPlaced(key, new FxPlace { pos = pos },
                new FxSpawnOpts { loop = loop, owner = owner });
            return handle == null ? null : new Handle { handle = handle };
        }

        sealed class Handle : IPluginHandle
        {
            public FxHandle handle;
            public void Kill() => handle?.Kill();
            public void Place(double[] pos)
            {
                if (handle == null || handle.effect == null) return;
                if (pos != null && handle.effect.anchor != null)
                {
                    int n = Math.Min(3, pos.Length);
                    for (int i = 0; i < n; i++) handle.effect.anchor[i] = pos[i];
                }
            }
        }
    }

    /// <summary>
    /// 一局里插件特效的宿主：翻页精灵 + 官方 prefab 两条路，事件与每帧推进都转给移植后的 `VfxPluginPlayer`。
    /// 与 JS 的顺序一致：`attack` / `hit` / `skill` / `simFx` 返回 true 表示「插件画了」，调用方就不再画程序化那层。
    /// </summary>
    public sealed class PortPluginFx
    {
        readonly PortPluginBoard _board;
        readonly VfxPluginPlayer _player;
        readonly PortBattleHost _host;

        public PortPluginFx(PortBattleHost host, PortFxOfficialView ofx, PortFx fx, Dictionary<string, object> manifestFx)
        {
            _host = host;
            var root = new GameObject("PluginFx");
            root.transform.SetParent(host != null ? host.transform : null, false);
            _board = new PortPluginBoard(root.transform,
                () => host != null ? host.Proj : null,
                () => host != null ? host.ViewCamera : null);
            _player = new VfxPluginPlayer(new PluginPlayerOpts
            {
                Board = _board,
                Assets = new PortPluginAssets(manifestFx),
                Cam = (x, y, z) =>
                {
                    var p = host != null ? host.Proj : null;
                    if (p == null) return new PluginProjection();
                    var q = p.Project(x, y, z);
                    return new PluginProjection { x = q.x, y = q.y, s = q.s };
                },
                Enabled = () => true,
                Record = RecordOf,
                Speed = kind => 12,
                Ofx = new PortPluginOfx(ofx, fx),
            });
        }

        /// <summary>这一帧活着的翻页精灵数（冒烟断言用）。</summary>
        public int Sprites => _board.Sprites;
        /// <summary>这一帧真正显示的精灵数。</summary>
        public int Visible => _board.Visible;
        /// <summary>插件特效播过的次数（翻页 + prefab）。</summary>
        public int Played { get; private set; }
        /// <summary>最近一次 SetFrame 的帧矩形宽度（像素；冒烟断言用）。</summary>
        public float LastFrameWidth => _board.LastFrameWidth;

        /// <summary>视图字典 → 单位的数据记录（JS 的 `ctx.lookupDef(info)`）。</summary>
        Dictionary<string, object> RecordOf(Dictionary<string, object> info)
        {
            if (_host == null || info == null) return null;
            if (!(info.TryGetValue("id", out var idRaw))) return null;
            double id = idRaw is double d ? d : KitShared.Num(idRaw, 0);
            return _host.UnitRecord(_host.UnitById((int)id));
        }

        public bool Attack(Dictionary<string, object> src, Dictionary<string, object> tgt, string kind)
            => _player.Attack(src, tgt, kind);
        public bool Hit(Dictionary<string, object> src, Dictionary<string, object> target)
            => _player.Hit(src, target);
        public bool Skill(Dictionary<string, object> v, bool on) => _player.Skill(v, on);
        public bool SimFx(string kind, double x, double y, Dictionary<string, object> extra)
            => _player.SimFx(kind, x, y, extra);

        public void Update(double dt)
        {
            _player.Update(dt);
            _board.Flush();
            if (_player.LiveCount > Played) Played = _player.LiveCount;
        }

        public void Sync(List<Dictionary<string, object>> views) => _player.Sync(views);
        public void Clear() => _player.Clear();
    }
}
