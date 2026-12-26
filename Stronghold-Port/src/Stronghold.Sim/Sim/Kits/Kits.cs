// Stronghold.Sim / Kits/Kits.cs
//
// 逐行移植自原工程 server/sim/content/kits/index.js 的注册表：baseChessId → (bb, chess, def) => Kit。
// 目前只登记 tier 1（18 个棋子；chess_char_1_15 属于 tier-6 组，随 tier6 一起登记）。
using System;
using System.Collections.Generic;
using System.Linq;

namespace Stronghold.Sim
{
    public static partial class Kits
    {
        /// <summary>内建 kit 注册表（KITS[baseChessId] = 构建器）。</summary>
        public static readonly Dictionary<string, object> Registry = new Dictionary<string, object>(StringComparer.Ordinal);
        /// <summary>`Object.keys(OPERATOR_KITS)`（文件顺序）：自选编队的遍历顺序。</summary>
        public static readonly List<string> OperatorKitIds = new List<string>();

        static Kits()
        {
            void Add(string key, Content.KitBuilder f) => Registry[key] = f;

            // tier 1（KIT_FILES 第 1 组）
            Add("chess_char_1_01_a", Inside);
            Add("chess_char_1_02_a", (bb, chess, def) => Yak(bb, chess));
            Add("chess_char_1_03_a", (bb, chess, def) => Leizi(bb, chess));
            Add("chess_char_1_04_a", Udflow);
            Add("chess_char_1_05_a", (bb, chess, def) => Vigna(bb, chess));
            Add("chess_char_1_06_a", (bb, chess, def) => Vendla(bb, chess));
            Add("chess_char_1_07_a", (bb, chess, def) => Prove(bb, chess));
            Add("chess_char_1_08_a", Texas);
            Add("chess_char_1_09_a", (bb, chess, def) => Caper(bb, chess));
            Add("chess_char_1_10_a", Sunbr);
            Add("chess_char_1_11_a", (bb, chess, def) => Skgoat(bb, chess));
            Add("chess_char_1_12_a", (bb, chess, def) => Estell(bb, chess));
            Add("chess_char_1_13_a", (bb, chess, def) => Podego(bb, chess));
            Add("chess_char_1_14_a", (bb, chess, def) => Greyy(bb, chess));
            Add("chess_char_1_16_a", TinmanKit);
            Add("chess_char_1_17_a", Indigo);
            Add("chess_char_1_18_a", (bb, chess, def) => Utage(bb, chess));
            Add("chess_char_1_19_a", Wildmn);
            Add("chess_char_1_20_a", (bb, chess, def) => Liskam(bb, chess));

            // tier 2（KIT_FILES 第 2 组）
            Add("chess_char_2_01_a", (bb, chess, def) => Excu(bb, chess));
            Add("chess_char_2_02_a", (bb, chess, def) => Silent(bb, chess));
            Add("chess_char_2_03_a", Slchan);
            Add("chess_char_2_04_a", Grabds);
            Add("chess_char_2_05_a", (bb, chess, def) => Harold(bb, chess));
            Add("chess_char_2_06_a", Papyrs);
            Add("chess_char_2_07_a", (bb, chess, def) => Ghost(bb, chess));
            Add("chess_char_2_08_a", (bb, chess, def) => Bubble(bb, chess));
            Add("chess_char_2_09_a", (bb, chess, def) => Humus(bb, chess));
            Add("chess_char_2_10_a", (bb, chess, def) => Rockr(bb, chess));
            Add("chess_char_2_11_a", (bb, chess, def) => Kazema(bb, chess));
            Add("chess_char_2_12_a", (bb, chess, def) => Gravel(bb, chess));
            Add("chess_char_2_13_a", Tippi);
            Add("chess_char_2_14_a", (bb, chess, def) => Flower(bb, chess));
            Add("chess_char_2_15_a", (bb, chess, def) => Akkord(bb, chess));
            Add("chess_char_2_16_a", (bb, chess, def) => Whitew(bb, chess));
            Add("chess_char_2_17_a", Branch);
            Add("chess_char_2_18_a", (bb, chess, def) => Ashlok(bb, chess));
            Add("chess_char_2_19_a", Tinman2);

            // tier 3（KIT_FILES 第 3 组）
            Add("chess_char_3_01_a", Angel);
            Add("chess_char_3_02_a", Ayer);
            Add("chess_char_3_03_a", Swire);
            Add("chess_char_3_04_a", Swire2);
            Add("chess_char_3_05_a", Skadi);
            Add("chess_char_3_06_a", Philae);
            Add("chess_char_3_07_a", Forcer);
            Add("chess_char_3_08_a", Mint);
            Add("chess_char_3_09_a", Haini);
            Add("chess_char_3_10_a", Pinecn);
            Add("chess_char_3_11_a", Snhunt);
            Add("chess_char_3_12_a", Blemsh);
            Add("chess_char_3_13_a", Malist);
            Add("chess_char_3_14_a", Slbell);
            Add("chess_char_3_15_a", Vodfox);
            Add("chess_char_3_16_a", Snakek);
            Add("chess_char_3_17_a", Shotst);
            Add("chess_char_3_18_a", Vulpis);
            Add("chess_char_3_19_a", Vigil);
            Add("chess_char_3_20_a", Kjera);
            Add("chess_char_3_21_a", Archet);

            Add("chess_char_5_01_a", (bb, chess, def) => Excu2(bb, chess, def));
            Add("chess_char_5_02_a", (bb, chess, def) => Titi(bb, chess, def));
            Add("chess_char_5_03_a", (bb, chess, def) => Blaze2(bb, chess, def));
            Add("chess_char_5_04_a", (bb, chess, def) => Bldsk5(bb, chess, def));
            Add("chess_char_5_05_a", (bb, chess, def) => Ulpia(bb, chess, def));
            Add("chess_char_5_06_a", (bb, chess, def) => Etlchi(bb, chess, def));
            Add("chess_char_5_07_a", (bb, chess, def) => Surtr(bb, chess, def));
            Add("chess_char_5_08_a", (bb, chess, def) => Horn(bb, chess, def));
            Add("chess_char_5_09_a", (bb, chess, def) => Cetsyr5(bb, chess, def));
            Add("chess_char_5_10_a", (bb, chess, def) => Lisa5(bb, chess, def));
            Add("chess_char_5_11_a", (bb, chess, def) => Demkni(bb, chess, def));
            Add("chess_char_5_12_a", (bb, chess, def) => Dusk(bb, chess, def));
            Add("chess_char_5_13_a", (bb, chess, def) => Ghost2(bb, chess, def));
            Add("chess_char_5_14_a", (bb, chess, def) => Svash2(bb, chess, def));
            Add("chess_char_5_15_a", (bb, chess, def) => Thorn2(bb, chess, def));
            Add("chess_char_5_16_a", (bb, chess, def) => Plosis5(bb, chess, def));
            Add("chess_char_5_17_a", (bb, chess, def) => F12yin(bb, chess, def));
            Add("chess_char_5_18_a", (bb, chess, def) => Gvial2b(bb, chess, def));
            Add("chess_char_5_19_a", (bb, chess, def) => Mlynar(bb, chess, def));
            Add("chess_char_5_20_a", (bb, chess, def) => Aglina(bb, chess, def));
            Add("chess_char_5_21_a", (bb, chess, def) => Sntlla(bb, chess, def));
            Add("chess_char_5_22_a", (bb, chess, def) => Nymph(bb, chess, def));
            Add("chess_char_5_23_a", (bb, chess, def) => Reckpr5(bb, chess, def));

            // tier 6（KIT_FILES 第 6 组，含隐藏的 1_15）
            Add("chess_char_1_15_a", (bb, chess, def) => Pithst(bb, chess, def));
            Add("chess_char_6_01_a", (bb, chess, def) => Lemuen(bb, chess, def));
            Add("chess_char_6_02_a", (bb, chess, def) => Sbell2(bb, chess, def));
            Add("chess_char_6_03_a", (bb, chess, def) => Yu(bb, chess, def));
            Add("chess_char_6_04_a", (bb, chess, def) => Skadi2(bb, chess, def));
            Add("chess_char_6_05_a", (bb, chess, def) => Pasngr(bb, chess, def));
            Add("chess_char_6_06_a", (bb, chess, def) => Pepe(bb, chess, def));
            Add("chess_char_6_07_a", (bb, chess, def) => Siege2(bb, chess, def));
            Add("chess_char_6_08_a", (bb, chess, def) => Reed2(bb, chess, def));
            Add("chess_char_6_09_a", (bb, chess, def) => Cello(bb, chess, def));
            Add("chess_char_6_10_a", (bb, chess, def) => Nymph6(bb, chess, def));
            Add("chess_char_6_11_a", (bb, chess, def) => Mlyss(bb, chess, def));
            Add("chess_char_6_12_a", (bb, chess, def) => Rosmon(bb, chess, def));
            Add("chess_char_6_13_a", (bb, chess, def) => Angel2(bb, chess, def));
            Add("chess_char_6_14_a", (bb, chess, def) => Lumen(bb, chess, def));
            Add("chess_char_6_15_a", (bb, chess, def) => Qiubai(bb, chess, def));
            Add("chess_char_6_16_a", (bb, chess, def) => Halo2(bb, chess, def));
            Add("chess_char_6_17_a", (bb, chess, def) => Nearl2(bb, chess, def));
            Add("chess_char_6_18_a", (bb, chess, def) => Whitw2(bb, chess, def));
            Add("chess_char_6_19_a", (bb, chess, def) => Blkkgt(bb, chess, def));
            Add("chess_char_6_20_a", (bb, chess, def) => Agoat2(bb, chess, def));

            // 补位 stand-in kits（kits/index.js STANDIN_KITS；注册键 = stand-in 的 charId）
            Add("char_609_acguad", (bb, chess, def) => SharpAcguad(bb, chess, def));
            Add("char_617_sharp2", (bb, chess, def) => Sharp2(bb, chess, def));
            Add("char_611_acnipe", (bb, chess, def) => Stormeye(bb, chess, def));
            Add("char_612_accast", (bb, chess, def) => PithCast(bb, chess, def));
            Add("char_613_acmedc", (bb, chess, def) => TouchMedc(bb, chess, def));
            Add("char_610_acfend", (bb, chess, def) => Mechanist(bb, chess, def));
            Add("char_615_acspec", (bb, chess, def) => Misery(bb, chess, def));
            Add("char_608_acpion", (bb, chess, def) => Tulip(bb, chess, def));
            Add("char_614_acsupo", (bb, chess, def) => Raidian(bb, chess, def));

            // 自选 operator kits（kits/index.js OPERATOR_KITS；注册键 = 干员 charId）
            int operatorStart = Registry.Count;
            Add("char_112_siege", (bb, chess, def) => OpSiege(bb, chess, def));
            Add("char_010_chen", (bb, chess, def) => OpChen(bb, chess, def));
            Add("char_4009_irene", (bb, chess, def) => OpIrene(bb, chess, def));
            Add("char_188_helage", (bb, chess, def) => OpHelage(bb, chess, def));
            Add("char_147_shining", (bb, chess, def) => OpShining(bb, chess, def));
            Add("char_179_cgbird", (bb, chess, def) => OpCgbird(bb, chess, def));
            Add("char_362_saga", (bb, chess, def) => OpSaga(bb, chess, def));
            Add("char_180_amgoat", (bb, chess, def) => OpAmgoat(bb, chess, def));
            Add("char_2013_cerber", (bb, chess, def) => OpCerber(bb, chess, def));
            Add("char_4027_heyak", (bb, chess, def) => OpHeyak(bb, chess, def));
            Add("char_197_poca", (bb, chess, def) => OpPoca(bb, chess, def));
            Add("char_2012_typhon", (bb, chess, def) => OpTyphon(bb, chess, def));
            Add("char_4138_narant", (bb, chess, def) => OpNarant(bb, chess, def));
            Add("char_4133_logos", (bb, chess, def) => OpLogos(bb, chess, def));
            Add("char_4204_mantra", (bb, chess, def) => OpMantra(bb, chess, def));
            Add("char_4226_veen", (bb, chess, def) => OpVeen(bb, chess, def));
            Add("char_4121_zuole", (bb, chess, def) => OpZuole(bb, chess, def));
            Add("char_2024_chyue", (bb, chess, def) => OpChyue(bb, chess, def));
            Add("char_017_huang", (bb, chess, def) => OpHuang(bb, chess, def));
            Add("char_340_shwaz", (bb, chess, def) => OpShwaz(bb, chess, def));
            Add("char_4055_bgsnow", (bb, chess, def) => OpBgsnow(bb, chess, def));
            Add("char_134_ifrit", (bb, chess, def) => OpIfrit(bb, chess, def));
            Add("char_4229_aphris", (bb, chess, def) => OpAphris(bb, chess, def));
            Add("char_4080_lin", (bb, chess, def) => OpLin(bb, chess, def));
            Add("char_2014_nian", (bb, chess, def) => OpNian(bb, chess, def));
            Add("char_1044_hsgma2", (bb, chess, def) => OpHsgma2(bb, chess, def));
            Add("char_4235_thumpy", (bb, chess, def) => OpThumpy(bb, chess, def));
            Add("char_416_zumama", (bb, chess, def) => OpZumama(bb, chess, def));
            Add("char_4065_judge", (bb, chess, def) => OpJudge(bb, chess, def));
            Add("char_2025_shu", (bb, chess, def) => OpShu(bb, chess, def));
            Add("char_485_pallas", (bb, chess, def) => OpPallas(bb, chess, def));
            Add("char_4011_lessng", (bb, chess, def) => OpLessng(bb, chess, def));
            Add("char_4037_demetr", (bb, chess, def) => OpDemetr(bb, chess, def));
            Add("char_113_cqbw", (bb, chess, def) => OpCqbw(bb, chess, def));
            Add("char_300_phenxi", (bb, chess, def) => OpPhenxi(bb, chess, def));
            Add("char_1035_wisdel", (bb, chess, def) => OpWisdel(bb, chess, def));
            Add("char_293_thorns", (bb, chess, def) => OpThorns(bb, chess, def));
            Add("char_1050_chen3", (bb, chess, def) => OpChen3(bb, chess, def));
            Add("char_1043_leizi2", (bb, chess, def) => OpLeizi2(bb, chess, def));
            Add("char_4098_vvana", (bb, chess, def) => OpVvana(bb, chess, def));
            Add("char_1051_headb2", (bb, chess, def) => OpHeadb2(bb, chess, def));
            Add("char_4088_hodrer", (bb, chess, def) => OpHodrer(bb, chess, def));
            Add("char_1013_chen2", (bb, chess, def) => OpChen2(bb, chess, def));
            Add("char_4117_ray", (bb, chess, def) => OpRay(bb, chess, def));
            Add("char_4132_ascln", (bb, chess, def) => OpAscln(bb, chess, def));
            Add("char_1034_jesca2", (bb, chess, def) => OpJesca2(bb, chess, def));
            Add("char_4230_mcnist", (bb, chess, def) => OpMcnist(bb, chess, def));
            Add("char_003_kalts", (bb, chess, def) => OpKalts(bb, chess, def));
            Add("char_479_sleach", (bb, chess, def) => OpSleach(bb, chess, def));
            Add("char_4228_closur", (bb, chess, def) => OpClosur(bb, chess, def));
            Add("char_377_gdglow", (bb, chess, def) => OpGdglow(bb, chess, def));
            Add("char_225_haak", (bb, chess, def) => OpHaak(bb, chess, def));
            Add("char_250_phatom", (bb, chess, def) => OpPhatom(bb, chess, def));
            Add("char_1502_crosly", (bb, chess, def) => OpCrosly(bb, chess, def));
            Add("char_322_lmlee", (bb, chess, def) => OpLmlee(bb, chess, def));
            Add("char_400_weedy", (bb, chess, def) => OpWeedy(bb, chess, def));
            Add("char_2027_wang", (bb, chess, def) => OpWang(bb, chess, def));
            Add("char_4048_doroth", (bb, chess, def) => OpDoroth(bb, chess, def));
            Add("char_1015_aglna2", (bb, chess, def) => OpAglna2(bb, chess, def));
            Add("char_4046_ebnhlz", (bb, chess, def) => OpEbnhlz(bb, chess, def));
            Add("char_248_mgllan", (bb, chess, def) => OpMgllan(bb, chess, def));
            Add("char_2023_ling", (bb, chess, def) => OpLing(bb, chess, def));
            Add("char_4195_radian", (bb, chess, def) => OpRadian(bb, chess, def));
            Add("char_1031_slent2", (bb, chess, def) => OpSlent2(bb, chess, def));
            Add("char_4202_haruka", (bb, chess, def) => OpHaruka(bb, chess, def));
            Add("char_1042_phatm2", (bb, chess, def) => OpPhatm2(bb, chess, def));
            Add("char_4072_ironmn", (bb, chess, def) => OpIronmn(bb, chess, def));
            Add("char_4212_nasti", (bb, chess, def) => OpNasti(bb, chess, def));
            Add("char_450_necras", (bb, chess, def) => OpNecras(bb, chess, def));
            Add("char_1052_kalts2", (bb, chess, def) => OpKalts2(bb, chess, def));
            Add("char_4179_monstr", (bb, chess, def) => OpMonstr(bb, chess, def));
            Add("char_4231_clemnt", (bb, chess, def) => OpClemnt(bb, chess, def));

            OperatorKitIds.AddRange(Registry.Keys.Skip(operatorStart));

            // 第一期 / 规程·序列Ⅰ 的 charId kits（kits/index.js VERSION_KITS；注册键 = 干员 charId）
            Add("char_195_glassb", (bb, chess, def) => VGlassb(bb, chess, def));
            Add("char_185_frncat", (bb, chess, def) => VFrncat(bb, chess, def));
            Add("char_355_ethan", (bb, chess, def) => VEthan(bb, chess, def));
            Add("char_1036_fang2", (bb, chess, def) => VFang2(bb, chess, def));
            Add("char_492_quercu", (bb, chess, def) => VQuercu(bb, chess, def));
            Add("char_218_cuttle", (bb, chess, def) => VCuttle(bb, chess, def));
            Add("char_135_halo", (bb, chess, def) => VHalo(bb, chess, def));
            Add("char_346_aosta", (bb, chess, def) => VAosta(bb, chess, def));
            Add("char_367_swllow", (bb, chess, def) => VSwllow(bb, chess, def));
            Add("char_194_leto", (bb, chess, def) => VLeto(bb, chess, def));
            Add("char_4066_highmo", (bb, chess, def) => VHighmo(bb, chess, def));
            Add("char_219_meteo", (bb, chess, def) => VMeteo(bb, chess, def));
            Add("char_499_kaitou", (bb, chess, def) => VKaitou(bb, chess, def));
            Add("char_4041_chnut", (bb, chess, def) => VChnut(bb, chess, def));
            Add("char_129_bluep", (bb, chess, def) => VBluep(bb, chess, def));
            Add("char_422_aurora", (bb, chess, def) => VAurora(bb, chess, def));
            Add("char_325_bison", (bb, chess, def) => VBison(bb, chess, def));
            Add("char_274_astesi", (bb, chess, def) => VAstesi(bb, chess, def));
            Add("char_333_sidero", (bb, chess, def) => VSidero(bb, chess, def));
            Add("char_1027_greyy2", (bb, chess, def) => VGreyy2(bb, chess, def));
            Add("char_193_frostl", (bb, chess, def) => VFrostl(bb, chess, def));
            Add("char_455_nothin", (bb, chess, def) => VNothin(bb, chess, def));
            Add("char_4198_christ", (bb, chess, def) => VChrist(bb, chess, def));
            Add("char_618_acrbot", (bb, chess, def) => VAcrbot(bb, chess, def));
            Add("char_328_cammou", (bb, chess, def) => VCammou(bb, chess, def));
            Add("char_4203_kichi", (bb, chess, def) => VKichi(bb, chess, def));
            Add("char_488_buildr", (bb, chess, def) => VBuildr(bb, chess, def));
            Add("char_4031_liesel", (bb, chess, def) => VLiesel(bb, chess, def));
            Add("char_4047_pianst", (bb, chess, def) => VPianst(bb, chess, def));
            Add("char_347_jaksel", (bb, chess, def) => VJaksel(bb, chess, def));
            Add("char_4165_ctrail", (bb, chess, def) => VCtrail(bb, chess, def));
            Add("char_4245_alga", (bb, chess, def) => VAlga(bb, chess, def));
            Add("char_4166_varkis", (bb, chess, def) => VVarkis(bb, chess, def));
            Add("char_1037_amiya3", (bb, chess, def) => VAmiya3(bb, chess, def));
            Add("char_4222_taraxa", (bb, chess, def) => VTaraxa(bb, chess, def));
            Add("char_4221_ju", (bb, chess, def) => VJu(bb, chess, def));
            Add("char_4232_hbound", (bb, chess, def) => VHbound(bb, chess, def));
            Add("char_4177_brigid", (bb, chess, def) => VBrigid(bb, chess, def));
            Add("char_484_robrta", (bb, chess, def) => VRobrta(bb, chess, def));
            Add("char_4224_turdus", (bb, chess, def) => VTurdus(bb, chess, def));
            Add("char_4147_mitm", (bb, chess, def) => VMitm(bb, chess, def));
            Add("char_198_blackd", (bb, chess, def) => VBlackd(bb, chess, def));
            Add("char_133_mm", (bb, chess, def) => VMm(bb, chess, def));
            Add("char_109_fmout", (bb, chess, def) => VFmout(bb, chess, def));
            Add("char_215_mantic", (bb, chess, def) => VMantic(bb, chess, def));
            Add("char_345_folnic", (bb, chess, def) => VFolnic(bb, chess, def));
            Add("char_449_glider", (bb, chess, def) => VGlider(bb, chess, def));
            Add("char_4045_heidi", (bb, chess, def) => VHeidi(bb, chess, def));
            Add("char_473_mberry", (bb, chess, def) => VMberry(bb, chess, def));
            Add("char_4004_pudd", (bb, chess, def) => VPudd(bb, chess, def));
            Add("char_230_savage", (bb, chess, def) => VSavage(bb, chess, def));
            Add("char_271_spikes", (bb, chess, def) => VSpikes(bb, chess, def));
            Add("char_243_waaifu", (bb, chess, def) => VWaaifu(bb, chess, def));
            Add("char_4119_wanqin", (bb, chess, def) => VWanqin(bb, chess, def));
            Add("char_304_zebra", (bb, chess, def) => VZebra(bb, chess, def));
            Add("char_348_ceylon", (bb, chess, def) => VCeylon(bb, chess, def));

            // 0.4.2 新增版本 kit（kits/index.js VERSION_KITS；注册键 = 干员 charId）
            Add("char_4169_caledo", (bb, chess, def) => Caledo(bb, chess, def));
            Add("char_4078_bdhkgt", (bb, chess, def) => Bdhkgt(bb, chess, def));

            // 自选借用 tier kit（kits/index.js DIY_BORROW_KITS；注册键 = 干员 charId）
            AddVerDiyKits(Add);

            // 自选 operator kits 续（op-dminon 等）
            Add("char_4246_dminon", (bb, chess, def) => VDminon(bb, chess, def));
            Add("char_4244_tocka", (bb, chess, def) => VTocka(bb, chess, def));
            Add("char_4247_oxi", (bb, chess, def) => VOxi(bb, chess, def));
            Add("char_4152_morphs", (bb, chess, def) => Morphs(bb, chess, def));

            // tier 4（KIT_FILES 第 4 组）
            Add("chess_char_4_01_a", Rmixer);
            Add("chess_char_4_02_a", Mostma);
            Add("chess_char_4_03_a", Kjera4);
            Add("chess_char_4_04_a", Ines);
            Add("chess_char_4_05_a", Beewax);
            Add("chess_char_4_06_a", Kroos2);
            Add("chess_char_4_07_a", Bpipe);
            Add("chess_char_4_08_a", Rosesa);
            Add("chess_char_4_09_a", Mizuki);
            Add("chess_char_4_10_a", Aroma);
            Add("chess_char_4_11_a", Cathy);
            Add("chess_char_4_12_a", Glady);
            Add("chess_char_4_13_a", Gnosis);
            Add("chess_char_4_14_a", Lionhd);
            Add("chess_char_4_15_a", Reckpr);
            Add("chess_char_4_16_a", Texas2);
            Add("chess_char_4_17_a", Hsguma);
            Add("chess_char_4_18_a", Mudrok);
            Add("chess_char_4_19_a", Flamtl);
            Add("chess_char_4_20_a", Fartth);
            Add("chess_char_4_21_a", Plosis);
            Add("chess_char_4_22_a", Svrash);
            Add("chess_char_4_23_a", Gvial2);
            Add("chess_char_4_24_a", Billro);
            Add("chess_char_4_25_a", Cetsyr);
            Add("chess_char_4_26_a", Bldsk);

            // 「规程·序列Ⅰ（重返星尘）」颂乐人偶 5 人（新版本棋子专属）
            RegisterStardustKits();
        }
    }
}
