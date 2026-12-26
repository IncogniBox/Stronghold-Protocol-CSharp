// Stronghold.Sim / Match/MatchDefaultRegistry.cs
//
// 第 642 批：`effectsMeta.js` 的 `createRegistry({ builtins, content })` —— 一局的默认元处理器注册表。
//   · 先内置（`MatchBuiltinMeta.RegisterBuiltins`：items / effects）；
//   · 再内容模块（内容覆盖同名键）：bonds/core + bonds/addon + support → garrisons → items → bands → choices，
//     顺序照 `server/sim/content/index.js` 的 DOMAIN_NAMES（bonds.js 内部再依次装 core / addon / support）。
// 内容模块的 `registerMeta` 在端口里落到 `MetaRegistry`（无前缀的六张表），这里把它摊成 MatchMetaRegistry 的
// `kind:id` 键。
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class MatchDefaultRegistry
    {
        /// <summary>`createRegistry()`：内置 + 内容（内容后注册，覆盖同名键）。</summary>
        public static MatchMetaRegistry Create(Dictionary<string, object> data,
            bool builtins = true, bool content = true)
        {
            var reg = new MatchMetaRegistry();
            if (builtins) MatchBuiltinMeta.RegisterBuiltins(reg, data);
            if (content) RegisterAllMeta(reg, data);
            return reg;
        }

        /// <summary>`registerAllMeta(registry)`。</summary>
        public static MatchMetaRegistry RegisterAllMeta(MatchMetaRegistry reg, Dictionary<string, object> data)
        {
            var c = new MetaRegistry();
            // bonds：core → addon → support（bonds.js 的装载顺序）
            ContentBondsCoreMeta.RegisterMeta(c);
            ContentBondAddonMeta.RegisterMeta(c);
            ContentSupportMeta.RegisterSupportMeta(c);
            // garrisons → items → bands → choices
            ContentGarrisonsMeta.RegisterMeta(c);
            ContentItemsMeta.RegisterMeta(c);
            ContentBandsMeta.RegisterMeta(c,
                KitShared.Get(data, "bands") as Dictionary<string, object> ?? new Dictionary<string, object>());
            Choices.RegisterMeta(c, data);

            foreach (var kv in c.globals) reg.Register("global:" + kv.Key, kv.Value);
            foreach (var kv in c.bonds) reg.Register("bond:" + kv.Key, kv.Value);
            foreach (var kv in c.garrisons) reg.Register("garrison:" + kv.Key, kv.Value);
            foreach (var kv in c.items) reg.Register("item:" + kv.Key, kv.Value);
            foreach (var kv in c.bands) reg.Register("band:" + kv.Key, kv.Value);
            foreach (var kv in c.choices) reg.Register("choice:" + kv.Key, kv.Value);
            return reg;
        }
    }
}
