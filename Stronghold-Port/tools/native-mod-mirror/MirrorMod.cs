// tools/native-mod-mirror/MirrorMod.cs
//
// 与官方 `plugins/_template/script/sim/index.js` **逐条对应**的 C# 镜像（不带额外调试效果）：
//   skill: duration 10s / spCost 10 / initSp 10 / SP_FULL / atkPct = bb.atk (默认 0.5)
//   talent: 部署时给本单位 `script:training` +25 atkFlat（`{owner:unit}` 作用域）
// 用途：JS 脚本插件与 C# 原生 mod 的**同一份逻辑逐字节对拍**（tools/smoke-native-parity.mjs）。
using System;
using Stronghold.Sim;
using Stronghold.Sim.Mods;

namespace NativeModMirror
{
    public sealed class MirrorMod : ISimMod
    {
        public void Register(SimModContext ctx)
        {
            Content.KitBuilder build = (bb, chess, def) => SimModKit.M(
                "skill", new SkillSpec
                {
                    kind = "duration", duration = 10, spCost = 10, initSp = 10, trigger = "SP_FULL",
                    mods = SimModKit.M("atkPct", SimModKit.Num(KitShared.Get(bb, "atk"), 0.5)),
                },
                "talents", SimModKit.L(SimModKit.M("install", (Action<Battle, Unit>)((battle, unit) =>
                    battle.On("deploy", (c, _) =>
                    {
                        if (ReferenceEquals(KitShared.Get(c, "unit"), unit))
                            SimModKit.StatBuff(battle, unit, "script:training", ("atkFlat", 25));
                    }, 0, unit)))));
            // 与 `sp.kits.register('char_x_script_demo_guard', …)` 同一个键（`kitOf` 的 `char_x_` 命名空间回落）。
            ctx.RegisterKit("char_x_script_demo_guard", build);
        }
    }
}
