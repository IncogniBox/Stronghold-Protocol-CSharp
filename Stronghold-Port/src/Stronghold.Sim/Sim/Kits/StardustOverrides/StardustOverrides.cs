using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    // Only the built-in layer is replaceable. Explicit packs and declarative kits take priority.
    internal static partial class StardustOverrides
    {
        const string Version = "act3autochess@V3_1_stardust";
        static readonly Dictionary<string, Func<Content.KitBuilder, Content.KitBuilder>> Builders =
            new Dictionary<string, Func<Content.KitBuilder, Content.KitBuilder>>(StringComparer.Ordinal)
            {
                { "char_2015_dusk", Dusk },
                { "char_x_stardust_beagle2", FearlessBeagle },
            };

        internal static Content.KitBuilder Resolve(string versionId, Dictionary<string, object> def,
            Content.KitBuilder original)
        {
            if (versionId == Version && !Content.IsOtherBody(def)
                && KitShared.Get(def, "charId") is string id && Builders.TryGetValue(id, out var build))
                return build(original);
            return original;
        }
    }
}
