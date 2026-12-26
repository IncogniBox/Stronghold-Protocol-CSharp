// Stronghold.Sim / TextPatterns.cs
//
// 逐行移植自原工程 shared/plugins/textPatterns.js：从技能 / 天赋 / 特性文本里读「数量短语」的模式表。
// 官方上限只从原版表扫描（officialBounds.js 的 text 快照）。
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Stronghold.Sim
{
    public static class TextPatterns
    {
        /// <summary>计数短语（id 与正则）。不是计数的（百分比、时长）不在这里。</summary>
        public static readonly List<(string id, Regex re)> TEXT_COUNT_PATTERNS = new List<(string id, Regex re)>
        {
            ("burst", new Regex(@"(\d+)连发", RegexOptions.Compiled)),
            ("attack-times", new Regex(@"攻击(\d+)次", RegexOptions.Compiled)),
            ("steal", new Regex(@"偷取触发(\d+)次", RegexOptions.Compiled)),
            ("combo", new Regex(@"(\d+|[一二两三四五六七八九十])连击", RegexOptions.Compiled)),
            ("chain-attack", new Regex(@"连续攻击(\d+|[一二两三四五六七八九十])次", RegexOptions.Compiled)),
            ("total-times", new Regex(@"总计(\d+)次", RegexOptions.Compiled)),
            ("extra-targets", new Regex(@"额外攻击(\d+)个目标", RegexOptions.Compiled)),
            ("at-most", new Regex(@"至多(\d+|[一二两三四五六七八九十])个", RegexOptions.Compiled)),
            ("at-most-pack", new Regex(@"至多(\d+|[一二两三四五六七八九十])只", RegexOptions.Compiled)),
            ("initial-pack", new Regex(@"初始(\d+|[一二两三四五六七八九十])只", RegexOptions.Compiled)),
            ("jump-ally", new Regex(@"在(\d+)个友方单位间跳跃", RegexOptions.Compiled)),
            ("jump-enemy", new Regex(@"在(\d+)个敌人间跳跃", RegexOptions.Compiled)),
            ("own-max", new Regex(@"最多拥有(\d+)个", RegexOptions.Compiled)),
            ("exist-n", new Regex(@"存在\s*(\d+)\s*名", RegexOptions.Compiled)),
        };
    }
}
