// tools/native-mod-demo/DemoMod.cs
//
// 原生 mod 样例：把 `plugins/_template/script/sim/index.js` 的同一份注册写成 C#。
// 编译产物 `NativeModDemo.dll` 放进 `<app>/mods/<pluginId>/`（`mod.json` 点名入口，`mod.lock.json` 登记 sha256）。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using Stronghold.Sim.Mods;

namespace NativeModDemo
{
    public sealed class DemoMod : ISimMod
    {
        public void Register(SimModContext ctx)
        {
            // `sp.log(...)`：装配期日志（每插件最多 20 行）。
            ctx.Log("demo", "mod", "registered");
            // `sp.settings`：房间 / 试玩的设置（`plugin.json.settings` 里声明的 `demoHp`，默认 0）。
            double bonus = 0;
            if (ctx.Settings.TryGetValue("demoHp", out var bonusRaw)) bonus = SimModKit.Num(bonusRaw, 0);
            Content.KitBuilder build = (bb, chess, def) =>
            {
                double atkPct = SimModKit.Num(KitShared.Get(bb, "atk"), 0.5);
                return SimModKit.M(
                    "skill", new SkillSpec
                    {
                        kind = "duration", duration = 10, spCost = 10, initSp = 10, trigger = "SP_FULL",
                        mods = new Dictionary<string, object>(StringComparer.Ordinal) { ["atkPct"] = atkPct },
                    },
                    "talents", SimModKit.L(SimModKit.M(
                        "install", (Action<Battle, Unit>)((battle, unit) =>
                            SimModKit.StatBuff(battle, unit, "native:demo", ("atkFlat", 25), (("hpFlat", 777 + bonus)))))));
            };
            // 带 `_a` 的 chess id 与裸 id 都登记：注入表的查找键按 def 的 baseId / id / 去后缀依次尝试。
            ctx.RegisterKit("chess_x_script_demo_guard_a", build);
            ctx.RegisterKit("chess_x_script_demo_guard", build);
            // `sp.content.register` 的镜像：每次部署再叠一层 `+333 hpFlat`（与 kit 的 +777 一起用于端到端断言）。
            // 第三个参数是 `module.registerMeta`：装配期用注册器登记一条备战期处理器。
            ctx.RegisterContent("demo:content", battle => battle.On("deploy", (c, _) =>
            {
                if (KitShared.Get(c, "unit") is Unit u && u.kind == "op")
                    SimModKit.StatBuff(battle, u, "native:demo:content", ("hpFlat", 333));
            }, 0, null), register => register("global:demo:content",
                SimModKit.M("onPrepStart", (Action<IBuiltinMetaCtx, Dictionary<string, object>>)(
                    (c, _) => c.toast("demo:content", "info")))));
            // `sp.enemies.register` 的镜像：试玩用的占位敌人 +444 最大生命（用于端到端断言）。
            ctx.RegisterEnemy("enemy_1007_slime", def => SimModKit.M(
                "install", (Action<Battle, Unit>)((battle, enemy) =>
                    SimModKit.StatBuff(battle, enemy, "native:demo:enemy", ("hpFlat", 444)))));
            // `sp.meta.register` 的镜像：备战期每次回合开始给本人 +1 资金（设置 `demoHp` 也叠进去，用于房间级断言）。
            ctx.RegisterMeta("global:demo", SimModKit.M(
                "onRoundStart", (Action<IBuiltinMetaCtx, Dictionary<string, object>>)(
                    (c, _) => c.addFunds(1 + bonus, "native:demo"))));
        }
    }
}
