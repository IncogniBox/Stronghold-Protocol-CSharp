// Stronghold.Sim / Battle.MatchSim.cs
//
// `Battle` 对上 `fields.js` 无头作业的读面（第 582 批）：`IMatchSimBattle` 的显式实现。
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public sealed partial class Battle : IMatchSimBattle
    {
        bool IMatchSimBattle.Finished => finished;
        void IMatchSimBattle.Step() => Step();
        void IMatchSimBattle.ForceEnd(string reason) => ForceEnd(reason);
        Dictionary<string, object> IMatchSimBattle.Result() => Result();
        Dictionary<string, object> IMatchSimBattle.Snapshot() => SnapshotAll();
        List<object> IMatchSimBattle.DrainEvents() => DrainEvents();
        double IMatchSimBattle.Time => time;
        double IMatchSimBattle.TickCount => tickCount;
        double IMatchSimBattle.Total => total;
        double IMatchSimBattle.Killed => killed;
        double? IMatchSimBattle.Resolved => Resolved;
        string IMatchSimBattle.Kind => kind;
        string IMatchSimBattle.FieldId => fieldId;
        Dictionary<string, object> IMatchSimBattle.UniteLeft() => Spec.UniteLeft(this);
    }
}

