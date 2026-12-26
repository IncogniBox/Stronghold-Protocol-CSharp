// Stronghold.Sim / NumberInput.cs
//
// 逐行移植自 public/js/ui/numberInput.js 的纯状态机：number <input> 不是受控值——正在输入时（或浏览器报告
// badInput）不回写，只有失焦 / 外部值变化才同步；输入事件留下的三态（部分输入 undefined / 空 null / 数值）。
// 元素本身由宿主提供（Value / BadInput / Focused），这里不碰 DOM。
using System;

namespace Stronghold.Sim
{
    /// <summary>number 输入框的三样状态（对应 el.value / el.validity.badInput / 是否聚焦）。</summary>
    public sealed class NumberInputBox
    {
        public string Value = "";
        public bool BadInput;
        public bool Focused;
    }

    public enum NumberInputKind
    {
        Partial,
        Empty,
        Value,
    }

    public readonly struct NumberInputValue
    {
        public readonly NumberInputKind Kind;
        public readonly double Number;

        NumberInputValue(NumberInputKind kind, double n)
        {
            Kind = kind;
            Number = n;
        }

        public static NumberInputValue Partial() => new NumberInputValue(NumberInputKind.Partial, double.NaN);
        public static NumberInputValue Empty() => new NumberInputValue(NumberInputKind.Empty, double.NaN);
        public static NumberInputValue Of(double n) => new NumberInputValue(NumberInputKind.Value, n);
    }

    public static class NumberInput
    {
        static bool Finite(double d) => !double.IsNaN(d) && !double.IsInfinity(d);

        /// <summary>两个「可能为空」的数按 `!==` 比较：任一侧为空、或 NaN 都算不等。</summary>
        static bool Same(double? a, double? b) => a.HasValue && b.HasValue && a.Value == b.Value;

        /// <summary>
        /// 把 value 写进输入框：正在输入（且没 force）就不动；非有限数的 value 按清空处理。
        /// 返回是否要写，要写时 next 是新的 value 文本。
        /// </summary>
        public static bool Sync(NumberInputBox el, object value, bool force, out string next)
        {
            next = null;
            if (el == null) return false;
            if (!force && el.Focused) return false;
            double? want = value is double d && Finite(d) ? d : (double?)null;
            double? has = string.IsNullOrEmpty(el.Value) ? (double?)null : TestDock.JsNumber(el.Value);
            if (!el.BadInput && Same(has, want)) return false;
            next = want == null ? "" : GameLogicShared.JsNum(want.Value);
            return true;
        }

        /// <summary>输入事件后的值：部分输入是 Partial（JS 的 undefined）、空框 Empty（null）、否则数值。</summary>
        public static NumberInputValue Input(NumberInputBox el)
        {
            if (el.BadInput) return NumberInputValue.Partial();
            if (el.Value.Length == 0) return NumberInputValue.Empty();
            return NumberInputValue.Of(TestDock.JsNumber(el.Value));
        }
    }
}
