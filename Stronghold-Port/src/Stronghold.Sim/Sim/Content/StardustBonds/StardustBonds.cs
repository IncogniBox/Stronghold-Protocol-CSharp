// Stronghold.Sim / Content/StardustBonds/StardustBonds.cs
//
// 「规程·序列Ⅰ（重返星尘）」版本的追加盟约：只在该版本的数据里存在，官方版本没有这些盟约 id，
// 因此安装器即使在全局注册，也不会影响官方对局。
//
// 每个盟约一个文件：
//   RimbillitonBond.cs  雷姆必拓
//   ColumbiaBond.cs     哥伦比亚
//   QuassusBond.cs      崩解
//   TaraBond.cs         塔拉（联合盟约）
//   DreamCastleBond.cs  梦城堡（联合盟约）
//   DeepSeaHunterBond.cs 深海猎人（联合盟约）
//   ReunionMovementBond.cs 整合运动（联合盟约）
//   BlacksteelBond.cs   黑钢国际（联合盟约）
//   RhineBond.cs        莱茵生命（联合盟约）
//   HigashiBond.cs      东（核心盟约）
//   （激发 / 调度员的数据已加入，备战侧行为留待下一批）
using System;
using System.Collections.Generic;

namespace Stronghold.Sim
{
    public static class StardustBonds
    {
        public const string RIMBILLITON = "rimbillitonShip";
        public const string COLUMBIA = "columbiaShip";
        public const string QUASSUS = "quassusShip";
        public const string PROVOKE = "provokeShip";
        public const string TRADER = "traderShip";
        public const string AVEMUJICA = "aveMujica";
        public const string TARA = "taraShip";
        public const string DREAM_CASTLE = "dreamCastleShip";
        public const string DEEP_SEA = "deepseaShip";
        public const string REUNION = "reunionShip";
        public const string BLACKSTEEL = "blacksteelShip";
        public const string RHINE = "rhineShip";
        public const string HIGASHI = "higashiShip";
        public const string URSUS_STUDENT = "ursusStudentShip";
        public const string URSUS = "ursusShip";
        public const string PINE = "pineShip";

        public const string KEY_RIMBILLITON = "bond:rimbillitonShip";
        public const string KEY_RIMBILLITON_LAST = "bond:rimbillitonShip:last";
        public const string KEY_COLUMBIA = "bond:columbiaShip";

        static bool _registered;

        /// <summary>只有「重返星尘」版本才安装这些干员特质（官方版本的同名干员不受影响）。</summary>
        public static bool IsStardust(Battle b)
            => b?.data != null
               && Equals(G(G(b.data.Config, "version"), "id"), "act3autochess@V3_1_stardust");

        /// <summary>把追加盟约的安装器挂到 BondsCore；重复调用无副作用。</summary>
        public static void RegisterAll()
        {
            if (_registered) return;
            _registered = true;
            BondsCore.RegisterBondInstaller(RIMBILLITON, RimbillitonBond.Install);
            BondsCore.RegisterBondInstaller(COLUMBIA, ColumbiaBond.Install);
            BondsCore.RegisterBondInstaller(QUASSUS, QuassusBond.Install);
            BondsCore.RegisterBondInstaller(PROVOKE, ProvokeBond.Install);
            BondsCore.RegisterBondInstaller(AVEMUJICA, AveMujicaBond.Install);
            BondsCore.RegisterBondInstaller(TARA, TaraBond.Install);
            BondsCore.RegisterBondInstaller(DREAM_CASTLE, DreamCastleBond.Install);
            BondsCore.RegisterBondInstaller(DEEP_SEA, DeepSeaHunterBond.Install);
            BondsCore.RegisterBondInstaller(REUNION, ReunionMovementBond.Install);
            BondsCore.RegisterBondInstaller(BLACKSTEEL, BlacksteelBond.Install);
            BondsCore.RegisterBondInstaller(RHINE, RhineBond.Install);
            BondsCore.RegisterBondInstaller(HIGASHI, HigashiBond.Install);
            BondsCore.RegisterBondInstaller(URSUS_STUDENT, UrsusStudentBond.Install);
            BondsCore.RegisterBondInstaller(PINE, PineBond.Install);
        }

        // ---- 共用 ----

        internal static object G(object o, string k) => KitShared.Get(o, k);

        internal static double Num(object v, double d = 0) => KitShared.Num(v, d);

        internal static Dictionary<string, object> Bb(Battle b, string bondId)
            => ContentSupport.BuffParams(ContentSupport.BondRecord(b, bondId), "env_gbuff_new")
               ?? new Dictionary<string, object>(StringComparer.Ordinal);

        internal static Dictionary<string, object> Mods(params object[] kv) => KitShared.M(kv);
    }
}
