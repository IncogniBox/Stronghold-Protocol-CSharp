// unity/Port/Assets/Port/Runtime/PortFxWiring.cs
//
// 官方特效的接线适配层：把 Unity 里的 `OfficialFx`（system.js 的移植）包成已移植的 `VfxWiringRunner`
// （wiring.js 的 FxWiring，含 SkillFx / TalentFx / FunnelFx）需要的 `IWiringOfx`，并把每个效果包成 `IWiringHandle`。
// 坐标：wiring / FxEffect / Sim 的 vfx 几何全程用客户端战斗帧 `(col−10, row−9, −height)`，这里原样交给 `FxPlace`
// （yaw / 四元数也是同一个坐标系）；到渲染帧 `(col, height, row)` 的换算在 `PortFxOfficialView` 写顶点时做。
// 每帧的 track 由 `OfficialFx.Update` 调用 FxEffect 自己的 track（与 JS 一样在推进时刻前回调），
// 所以适配层只负责把 FxEffect 找到对应的句柄。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    /// <summary>wiring 句柄：状态直接读写 FxEffect 的字段（锚点是同一个数组，跟随写法与 JS 一致）。</summary>
    public sealed class PortWiringHandle : IWiringHandle
    {
        public FxHandle handle;
        public PortWiringOfx ofx;

        static readonly double[] _zero = new double[3];

        public string Key => handle != null ? handle.key : null;
        public bool Alive => handle != null && handle.Alive;
        public FxEffect Fx => handle != null ? handle.effect : null;

        public double Time
        {
            get => Fx != null ? Fx.time : 0;
            set { if (Fx != null) Fx.time = value; }
        }

        public object Def
        {
            get => ofx != null ? ofx.LibDef(Key) : null;
            set { }
        }

        /// <summary>锚点（客户端战斗帧，与 `FxEffect.anchor` 是同一个数组，wiring 直接写）。</summary>
        public double[] Anchor => Fx != null ? Fx.anchor : _zero;

        /// <summary>地面高度是客户端帧的量（`-height`），与 FxEffect.groundZ 同一套坐标，直接读写。</summary>
        double _groundZ;
        public double GroundZ
        {
            get => Fx != null ? Fx.groundZ : _groundZ;
            set { _groundZ = value; if (Fx != null) Fx.groundZ = value; }
        }

        public double Yaw
        {
            get => Fx != null ? Fx.yaw : 0;
            set { if (Fx != null) Fx.yaw = value; }
        }

        public bool Mirror
        {
            get => Fx != null && Fx.mirror;
            set { if (Fx != null) Fx.mirror = value; }
        }

        public bool FlipY
        {
            get => Fx != null && Fx.flipY;
            set { if (Fx != null) Fx.flipY = value; }
        }

        public double[] MountRot
        {
            get => Fx != null ? Fx.mountRot : null;
            set { if (Fx != null) Fx.mountRot = value; }
        }

        public double[] RootRot
        {
            get => Fx != null ? Fx.rootRot : null;
            set { if (Fx != null) Fx.rootRot = value; }
        }

        public bool Hidden
        {
            get => Fx != null && Fx.hidden;
            set { if (Fx != null) Fx.hidden = value; }
        }

        public double Pitch
        {
            get => Fx != null ? Fx.pitch : 0;
            set { if (Fx != null) Fx.pitch = value; }
        }

        public void Stop() => handle?.Stop();
        public void Kill() => handle?.Kill();

        public void LinkLines(double[] a, double[] b)
        {
            if (Fx == null) return;
            Fx.LinkLines(a, b);
            if (ofx != null) ofx.Lines++;
        }
    }

    /// <summary>
    /// 一局官方特效系统交给 wiring 的那一面（wiring.js 里 `ofx` 的职责）：时刻 / 定时器 / 档位 / 索引 /
    /// prefab 表 / 高度 / 相机 / spawn。track 由特效系统逐帧回调。
    /// </summary>
    public sealed class PortWiringOfx : IWiringOfx
    {
        readonly PortBattleHost _host;
        readonly PortFxOfficialView _view;
        readonly PortFx _fx;
        readonly Dictionary<FxEffect, PortWiringHandle> _handles = new Dictionary<FxEffect, PortWiringHandle>();

        public PortWiringOfx(PortBattleHost host, PortFxOfficialView view, PortFx fx)
        {
            _host = host;
            _view = view;
            _fx = fx;
        }

        /// <summary>累计 spawn 过的特效数（冒烟断言用）。</summary>
        public int SpawnCount { get; private set; }
        /// <summary>LinkLines 调用次数（连锁闪电线 / 绳索的条数，冒烟断言用）。</summary>
        public int Lines { get; set; }
        /// <summary>带 FollowDirection 的 prefab 开播次数（冒烟断言用）。</summary>
        public int DirectionSpawns { get; private set; }
        /// <summary>带 PauseEffectIf 的 prefab 开播次数（冒烟断言用）。</summary>
        public int PauseSpawns { get; private set; }

        public bool Active => _view != null && _view.Active;
        public double Time => _view != null ? _view.SystemTime : 0;
        public List<TalentFxTimer> Timers { get; } = new List<TalentFxTimer>();
        public bool Lite => false;
        public object Tier => _view != null ? (object)_view.Tier : null;
        public Dictionary<string, object> Idx => _host != null && _host.FxIndex != null ? _host.FxIndex.Document : null;

        public bool LibHas(string key) => !string.IsNullOrEmpty(key) && _view != null && _view.LibHas(key);

        public object LibDef(string key)
            => string.IsNullOrEmpty(key) || _view == null ? null : (object)_view.RawDef(key);

        public HashSet<string> LibDefs => _view != null ? _view.DefKeys : new HashSet<string>(StringComparer.Ordinal);

        /// <summary>同步装载（Unity 的 prefab JSON 直接读文件，没有异步期）；返回装到的条数。</summary>
        public int Preload(List<string> keys, bool half)
        {
            int n = 0;
            if (keys == null || _view == null) return 0;
            foreach (var k in keys) if (!string.IsNullOrEmpty(k) && _view.RawDef(k) != null) n++;
            return n;
        }

        public void Warm(List<string> keys) { }
        public void NotePluginUnit(string unit) { }

        public double? HeightAt(int row, int col) => _fx != null ? (double?)_fx.Height(row, col) : (double?)null;
        public double? CamTilt() => null;
        public Dictionary<string, object> FieldRect() => null;
        public double? CamX() => null;
        public bool CanPreload => false;

        public void Preload(string key, Action done)
        {
            _view?.RawDef(key);
            done?.Invoke();
        }

        public IWiringHandle Spawn(string key, WiringPlace place, WiringSpawnOpts opts)
        {
            if (_view == null) return null;
            opts = opts ?? new WiringSpawnOpts();
            var fxPlace = new FxPlace
            {
                // Sim 的 vfx 管线与 wiring 用的是同一个客户端战斗帧 `(col−10, row−9, −height)`；到渲染帧的换算在
                // `PortFxOfficialView` 写顶点时做（第 298 批）
                pos = place != null ? place.Pos : null,
                yaw = place != null ? place.Yaw : 0,
                // JS `ofx.spawn(key, { pos, groundZ })`：贴地判定（FxEffect.Gather 的 nearGround）用这个高度
                groundZ = place != null ? place.GroundZ : 0,
                mirror = place != null && place.Mirror,
                flipY = place != null && place.FlipY,
                mountRot = place != null ? place.MountRot : null,
                rootRot = place != null ? place.RootRot : null,
            };
            var handle = _view.SpawnPlaced(key, fxPlace, new FxSpawnOpts
            {
                loop = opts.Loop,
                important = opts.Important,
                skip = opts.Skip,
                owner = opts.Owner,
                track = opts.Track != null ? TrackOf(opts.Track) : null,
            });
            if (handle == null) return null;
            SpawnCount++;
            var wh = new PortWiringHandle { handle = handle, ofx = this };
            if (handle.effect != null) _handles[handle.effect] = wh;
            var def = _view.RawDef(handle.key);
            if (def != null)
            {
                if (def.TryGetValue("direction", out var dir) && Json.Truthy(dir)) DirectionSpawns++;
                if (def.TryGetValue("pause", out var pz) && Json.Truthy(pz)) PauseSpawns++;
            }
            return wh;
        }

        /// <summary>清空句柄映射（重开）。</summary>
        public void Clear() => _handles.Clear();

        // ---- 坐标 ----------------------------------------------------------------------------------------------------
        //
        // wiring、`FxEffect` 与 Sim 的 vfx 几何全程用客户端的战斗帧 `(col−10, row−9, −height)`（VfxMounts / 弹道数学 /
        // `VfxSystem.Prepare` 的输出，与 JS 逐值对拍）。句柄直接读写这个帧，不再换算；渲染帧 `(col, height, row)`
        // 的换算只在 `PortFxOfficialView` 写顶点时做（第 298 批）。

        Action<FxEffect> TrackOf(Action<IWiringHandle> track)
        {
            return fx =>
            {
                var wh = Resolve(fx);
                if (wh == null) return;
                track(wh);
            };
        }

        /// <summary>FxEffect → 句柄；OnPlayEmitter 的子效果没有登记过，用 FxEffect.handle 现包一个。</summary>
        PortWiringHandle Resolve(FxEffect fx)
        {
            if (fx == null) return null;
            if (_handles.TryGetValue(fx, out var hit) && hit != null) return hit;
            if (!(fx.handle is FxHandle h)) return null;
            var wh = new PortWiringHandle { handle = h, ofx = this };
            _handles[fx] = wh;
            return wh;
        }
    }
}
