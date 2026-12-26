// Stronghold.Sim / Match/MatchFieldView.cs
//
// 第 646 批：场地记录（`fields.js` 的 `f`）的三张宿主视图。
// 一局内部仍以 `Dictionary<string, object>` 存场地记录（`MatchClientCombat` 的全部判据都读写这个形状），
// 平台面 / 观战面 / 暂停面各需要一个强类型视图：
//   * `IMatchPlatformField`（中途退出 / 清理）；
//   * `IMatchWatchField`（m.field + b.snap，来自 `f.battle.fieldMeta()` / `snapshot()`）；
//   * `IMatchPauseField`（截止 / 释放计时器与场地时钟）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public sealed class MatchFieldView : IMatchPlatformField, IMatchWatchField, IMatchPauseField,
        IMatchViewFieldProgress, IMatchPendingLpField
    {
        static object Get(object o, string k) => KitShared.Get(o, k);
        static bool Truthy(object v) => Json.Truthy(v);
        static List<string> StrList(object v)
            => (v as List<object>)?.OfType<string>().ToList() ?? new List<string>();

        /// <summary>底层场地记录（`MatchClientCombat` 的判据就是这一份）。</summary>
        public readonly Dictionary<string, object> raw;

        public MatchFieldView(Dictionary<string, object> raw)
        {
            this.raw = raw ?? new Dictionary<string, object>(StringComparer.Ordinal);
        }

        // ---- 三张视图共用的读面 --------------------------------------------------------------------------------------
        public string FieldId => Get(raw, "fieldId") as string;
        public string Kind => Get(raw, "kind") as string;
        public List<string> Players => StrList(Get(raw, "players"));
        public bool Cc => Truthy(Get(raw, "cc"));
        public bool Live => Truthy(Get(raw, "live"));
        public bool Done => Truthy(Get(raw, "done"));
        public string Mode => Get(raw, "mode") as string;

        public Dictionary<string, object> Result
        {
            get => Get(raw, "result") as Dictionary<string, object>;
            set => raw["result"] = value;
        }
        object IMatchViewFieldProgress.Result => Result;
        object IMatchPendingLpField.Result => Result;

        // ---- IMatchViewFieldProgress：m.public.fields[] 的胶囊 --------------------------------------------------------
        /// <summary>`f.battle`（服务端跑的战斗）。</summary>
        public object Battle => Get(raw, "battle");
        /// <summary>`f.progress`（客户端场地自己的计数）。</summary>
        public object Progress => Get(raw, "progress");
        /// <summary>`f.timeline`（服务端场地边跑边长的时间线）。</summary>
        public List<object> Timeline => Get(raw, "timeline") as List<object>;
        /// <summary>`battleProgress(f.battle).leaks`（`_pendingLpView`）。</summary>
        public double? BattleLeaks
        {
            get
            {
                object battle = Get(raw, "battle");
                if (battle is Battle bt)
                {
                    var prog = Stronghold.Sim.Spec.BattleProgress(bt);
                    return prog.TryGetValue("leaks", out var leak) && leak is double d ? d : (double?)null;
                }
                if (battle is MatchDeadBattle) return 0;
                return null;
            }
        }

        // ---- IMatchPauseField：计时器与场地时钟 ---------------------------------------------------------------------
        public object DeadlineTimer { get => Get(raw, "deadlineTimer"); set => raw["deadlineTimer"] = value; }
        public object DoneTimer { get => Get(raw, "doneTimer"); set => raw["doneTimer"] = value; }
        public bool RearmDeadline
        {
            get => Truthy(Get(raw, "rearmDeadline"));
            set { if (value) raw["rearmDeadline"] = true; else raw.Remove("rearmDeadline"); }
        }
        public bool RearmRelease
        {
            get => Truthy(Get(raw, "rearmRelease"));
            set { if (value) raw["rearmRelease"] = true; else raw.Remove("rearmRelease"); }
        }
        public double StartAt
        {
            get => KitShared.Num(Get(raw, "startAt"));
            set => raw["startAt"] = value;
        }
        public double LastProgressAt
        {
            get => KitShared.Num(Get(raw, "lastProgressAt"));
            set => raw["lastProgressAt"] = value;
        }

        // ---- IMatchWatchField：m.field / b.snap ---------------------------------------------------------------------
        public Dictionary<string, object> Spec => Get(raw, "spec") as Dictionary<string, object>;
        public Dictionary<string, object> SpectatorSpec
        {
            get => Get(raw, "spectatorSpec") as Dictionary<string, object>;
            set => raw["spectatorSpec"] = value;
        }

        /// <summary>`f.battle.fieldMeta()`（没有战斗时退回最小帧）。</summary>
        public Dictionary<string, object> FieldMeta()
        {
            object battle = Get(raw, "battle");
            if (battle is MatchDeadBattle dead) return dead.FieldMeta();
            if (battle is Battle live) return live.FieldMeta();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = FieldId,
                ["kind"] = Kind,
                ["rect"] = Get(raw, "rect"),
                ["stageId"] = Get(raw, "stageId"),
                ["units"] = new List<object>(),
            };
        }

        /// <summary>`f.battle.snapshot()`（没有战斗时给零帧）。</summary>
        public Dictionary<string, object> Snapshot()
        {
            if (Get(raw, "battle") is IMatchSimBattle battle) return battle.Snapshot();
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = FieldId, ["t"] = 0.0, ["units"] = new List<object>(),
                ["dp"] = 0.0, ["killed"] = 0.0, ["total"] = 0.0, ["resolved"] = 0.0,
            };
        }

        /// <summary>`f.battle.forceEnd(reason)`（还没有战斗时与 JS 一样抛 TypeError）。</summary>
        public void ForceEnd(string reason)
        {
            if (Get(raw, "battle") is IMatchSimBattle battle) battle.ForceEnd(reason);
            else throw new InvalidOperationException("field.battle is null");
        }
    }

    /// <summary>
    /// 服务端战斗（`RunnerField`）的观战面：`m.field` / `b.snap` 直接取 `f.battle`。
    /// 客户端战斗的场地本来就是 `Dictionary` 记录（走 `MatchFieldView`），服务端战斗不写那份记录。
    /// </summary>
    public sealed class RunnerFieldView : IMatchWatchField
    {
        readonly RunnerField f;
        public RunnerFieldView(RunnerField f) { this.f = f; }

        public string FieldId => f.fieldId;
        public string Kind => f.kind;
        public List<string> Players => f.players ?? new List<string>();
        public bool Cc => false;
        public bool Live => f.live;
        public Dictionary<string, object> FieldMeta()
            => f.battle is Battle b ? b.FieldMeta() : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["fieldId"] = f.fieldId, ["kind"] = f.kind, ["units"] = new List<object>(),
            };
        public Dictionary<string, object> Snapshot() => f.battle?.Snapshot();
        public Dictionary<string, object> Spec => null;
        public Dictionary<string, object> SpectatorSpec { get; set; }
    }
}
