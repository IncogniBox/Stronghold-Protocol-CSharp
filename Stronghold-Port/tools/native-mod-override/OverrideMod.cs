// tools/native-mod-override/OverrideMod.cs
//
// 覆盖闸门的样例：登记一个**官方 kit**（`chess_char_1_02_a`）。`mod.json` 不点名 `overrides` 时，
// 装配期必须抛 `PLUGIN_SCRIPT_OVERRIDE`（与 JS `extensions.js reserve('kit', …)` 同一条）；
// 点名之后才允许替换（冒烟的两份夹具分别验证这两半）。
using Stronghold.Sim;
using Stronghold.Sim.Mods;

namespace NativeModOverride
{
    public sealed class OverrideMod : ISimMod
    {
        public void Register(SimModContext ctx)
        {
            ctx.RegisterKit("chess_char_1_02_a", (bb, chess, def) => SimModKit.M(
                "skill", new SkillSpec
                {
                    kind = "duration", duration = 5, spCost = 5, initSp = 5, trigger = "SP_FULL",
                    mods = SimModKit.M("atkPct", 0.1),
                }));
        }
    }
}
