// Stronghold.Sim / FieldTune.cs
//
// 逐行移植自 public/js/render/app/tune.js：相机、拖拽与高亮的时间/几何常量（纯数据）。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class FieldTune
    {
        public const double CAMERA_MS = 750;
        /// <summary>往返敌人预览区的相机移动（configBlackBoard move_time 0.25）。</summary>
        public const double PEN_CAMERA_MS = 250;
        /// <summary>商店与收起商店两档准备相机之间的快速缩放。</summary>
        public const double FOLD_CAMERA_MS = 350;
        /// <summary>丢失 3D 上下文后的重建尝试延迟（ms）。</summary>
        public static readonly List<object> BOARD3D_RETRY_MS = new List<object> { 1200.0, 4000.0, 12000.0 };
        /// <summary>新的丢失在多久之内算失败。</summary>
        public const double BOARD3D_STABLE_MS = 10000;
        /// <summary>显示单位射程的高亮组：整备区 / 临时候补位上永远不画。</summary>
        public static readonly List<object> RANGE_GROUPS = new List<object>
        {
            "facing", "range", "rangeStand", "select", "sel", "selRange",
        };
        /// <summary>最终攻势 / 隐秘核心准备期里，首领受击格的红。</summary>
        public static readonly Dictionary<string, object> LEADER_HIT_STYLE = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["group"] = "leaderHit", ["color"] = (double)0xff3b30, ["fill"] = 0.3, ["line"] = 0.95,
        };
        /// <summary>首个 id 是上一个弹跳目标的弹道种类。</summary>
        public static readonly List<object> CHAIN_KINDS = new List<object> { "chain", "chainHeal" };
        public const double DROP_PENDING_MS = 1300;
        /// <summary>拖拽悬空时单位画在指针下方多少格。</summary>
        public const double DRAG_HOLD_TILES = 0.45;
        /// <summary>回合开始时自己的棋子按部署顺序重放 Start 片段的间隔。</summary>
        public const double DEPLOY_REPLAY_MS = 50;
    }
}
