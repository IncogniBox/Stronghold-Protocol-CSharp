using System;
using System.Collections.Generic;

namespace Stronghold.Server
{
    /// <summary>
    /// `server/sim/content/kits/index.js` 的 `KITTED_CHARS`（128 个）：`welcome.diyKitted`，客户端自选编队
    /// 只允许从这里选。生成命令（Forge 发行包目录内）：
    /// `node -e "import('file:///.../app/server/sim/content/kits/index.js').then(m=>console.log(JSON.stringify(m.KITTED_CHARS)))"`
    /// 上游加了带 kit 的干员时，这一份要同步重新生成。
    /// </summary>
    internal static class Kitted
    {
        public static readonly IReadOnlyList<string> Chars = new[]
        {
            "char_600_cpione", "char_601_cguard", "char_602_cdfend", "char_603_csnipe",
            "char_604_ccast", "char_605_cmedic", "char_606_csuppo", "char_607_cspec",
            "char_609_acguad", "char_617_sharp2", "char_615_acspec", "char_613_acmedc",
            "char_610_acfend", "char_608_acpion", "char_611_acnipe", "char_612_accast",
            "char_614_acsupo", "char_112_siege", "char_010_chen", "char_4009_irene",
            "char_188_helage", "char_147_shining", "char_179_cgbird", "char_362_saga",
            "char_180_amgoat", "char_2013_cerber", "char_4027_heyak", "char_197_poca",
            "char_2012_typhon", "char_4138_narant", "char_4133_logos", "char_4204_mantra",
            "char_4226_veen", "char_4121_zuole", "char_2024_chyue", "char_017_huang",
            "char_340_shwaz", "char_4055_bgsnow", "char_134_ifrit", "char_4229_aphris",
            "char_4080_lin", "char_2014_nian", "char_1044_hsgma2", "char_4235_thumpy",
            "char_416_zumama", "char_4065_judge", "char_2025_shu", "char_485_pallas",
            "char_4011_lessng", "char_4037_demetr", "char_113_cqbw", "char_300_phenxi",
            "char_1035_wisdel", "char_293_thorns", "char_1050_chen3", "char_1043_leizi2",
            "char_4098_vvana", "char_1051_headb2", "char_4088_hodrer", "char_1013_chen2",
            "char_4117_ray", "char_4132_ascln", "char_1034_jesca2", "char_4230_mcnist",
            "char_003_kalts", "char_479_sleach", "char_4228_closur", "char_377_gdglow",
            "char_225_haak", "char_250_phatom", "char_1502_crosly", "char_322_lmlee",
            "char_400_weedy", "char_2027_wang", "char_4048_doroth", "char_1015_aglna2",
            "char_4046_ebnhlz", "char_248_mgllan", "char_2023_ling", "char_4195_radian",
            "char_1031_slent2", "char_4202_haruka", "char_1042_phatm2", "char_4072_ironmn",
            "char_4212_nasti", "char_450_necras", "char_1052_kalts2", "char_4179_monstr",
            "char_4231_clemnt", "char_4244_tocka", "char_4246_dminon", "char_4247_oxi",
            "char_4152_morphs", "char_136_hsguma", "char_172_svrash", "char_213_mostma",
            "char_245_cello", "char_291_aglina", "char_332_archet", "char_391_rosmon",
            "char_420_flamtl", "char_423_blemsh", "char_426_billro", "char_427_vigil",
            "char_430_fartth", "char_1014_nearl2", "char_1020_reed2", "char_1026_gvial2",
            "char_1038_whitw2", "char_1045_svash2", "char_1046_sbell2", "char_1047_halo2",
            "char_2015_dusk", "char_4010_etlchi", "char_4039_horn", "char_4064_mlynar",
            "char_4082_qiubai", "char_4146_nymph", "char_103_angel", "char_222_bpipe",
            "char_311_mudrok", "char_1028_texas2", "char_1032_excu2", "char_1033_swire2",
            "char_1041_angel2", "char_4056_titi", "char_4087_ines", "char_4194_rmixer",
        };

        /// <summary>同一个列表，`welcome.diyKitted` 直接发这一份（避免每个握手重建）。</summary>
        public static readonly List<object> Values = new List<object>(Chars);
    }
}
