// Stronghold.Sim / Render/VfxTier.cs
//
// 逐行移植自 public/js/render/vfx/tier.js：设置「官方特效」（officialFx）'auto' | 'off' | 'lite' | 'full' →
// 官方战斗特效跑的档位。'auto'（默认）桌面 = 完整、触摸设备 = 精简；本地客户端没导出特效时一律关闭。
using System;

namespace Stronghold.Sim
{
    public static class VfxTier
    {
        public static readonly string[] OFFICIAL_FX = { "auto", "off", "lite", "full" };

        /// <summary>触摸优先设备（只有粗指针、没有细指针）。JS 查 matchMedia；C# 侧不查，默认 false。</summary>
        public static bool TouchDevice() => false;

        /// <summary>设置值的实际档位（'off' | 'lite' | 'full'）。</summary>
        public static string ResolveOfficialFx(string value, bool available = true, bool touch = false)
        {
            if (!available) return "off";
            if (value == "off" || value == "lite" || value == "full") return value;
            return touch ? "lite" : "full";
        }

        /// <summary>带默认真实设备判定的重载（调用方可以传入自己的 touch 结果）。</summary>
        public static string ResolveOfficialFx(string value, bool available, bool? touch)
            => ResolveOfficialFx(value, available, touch ?? TouchDevice());
    }
}
