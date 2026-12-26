// Stronghold.Sim.Parity / Program.cs
//
// 逐模块对拍的**结构**：原工程的一份 dump（Node 侧生成 JSON）→ C# 侧按同名 API 复算 → 逐值比较。
// 目前覆盖 constants 模块；后续每个 sim 模块都加一条（dump 文件 + 比较器）。
//
// 用法：dotnet run --project src/Stronghold.Sim.Parity -- <repoRoot>
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int _fail;

    static int Main(string[] args)
    {
        string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
        if (args.Length == 2 && args[1] == "--stardust") return CheckStardust(root);
        if (args.Length == 2 && args[1] == "--fearless-beagle") return CheckFearlessBeagleSuite(root);
        if (args.Length >= 4 && args[1] == "--trace")
        {
            TraceGoldenBattle(root, args[2], args[3], args.Length >= 5 ? args[4] : Path.Combine(root, "trace.json"));
            return 0;
        }
        if (args.Length >= 6 && args[1] == "--hitprobe")
        {
            HitProbeGolden(root, args[2], args[3], int.Parse(args[4]), int.Parse(args[5]));
            return 0;
        }
        if (args.Length >= 7 && args[1] == "--dmgprobe")
        {
            DmgProbeGolden(root, args[2], args[3], int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6]));
            return 0;
        }
        if (args.Length >= 6 && args[1] == "--probe")
        {
            ProbeGolden(root, args[2], args[3], int.Parse(args[4]), int.Parse(args[5]));
            return 0;
        }
        if (args.Length >= 4 && args[1] == "--tracerng")
        {
            TraceGoldenRng(root, args[2], args[3], args.Length >= 5 ? args[4] : Path.Combine(root, "tracerng.json"));
            return 0;
        }
        if (args.Length >= 4 && args[1] == "--tracepos")
        {
            TraceGoldenPos(root, args[2], args[3], args.Length >= 5 ? args[4] : Path.Combine(root, "tracepos.json"));
            return 0;
        }
        if (args.Length >= 4 && args[1] == "--tracesp")
        {
            TraceGoldenSp(root, args[2], args[3], args.Length >= 5 ? args[4] : Path.Combine(root, "tracesp.json"));
            return 0;
        }
        if (args.Length >= 2 && args[1] == "--goldendigest")
        {
            CompareGoldenDigest(Path.Combine(root, "reference", "parity", "goldendigest.dump.json"), root,
                args.Length >= 3 ? args[2] : null, args.Length >= 4 ? args[3] : null);
            Console.WriteLine(_fail == 0 ? "GOLDEN DIGEST OK" : "GOLDEN DIGEST FAILED: " + _fail);
            return _fail == 0 ? 0 : 1;
        }
        string dumpPath = Path.Combine(root, "reference", "parity", "constants.dump.json");
        if (!File.Exists(dumpPath))
        {
            Console.WriteLine("找不到 " + dumpPath + " —— 先跑 node tools/gen-constants.mjs");
            return 2;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(dumpPath));
        CompareType(typeof(Constants), doc.RootElement, "Constants");

        // 函数：固定输入的输出（0.4 已删除 aliveEnemyCap，常量里不再有该段）

        string mathPath = Path.Combine(root, "reference", "parity", "math.dump.json");
        if (File.Exists(mathPath)) CompareMath(mathPath);

        string dirPath = Path.Combine(root, "reference", "parity", "dir.dump.json");
        if (File.Exists(dirPath)) CompareDir(dirPath);

        string gridPath = Path.Combine(root, "reference", "parity", "grid.dump.json");
        if (File.Exists(gridPath)) CompareGrid(gridPath);

        string bodyPath = Path.Combine(root, "reference", "parity", "body.dump.json");
        if (File.Exists(bodyPath)) CompareBody(bodyPath);

        string potPath = Path.Combine(root, "reference", "parity", "potential.dump.json");
        if (File.Exists(potPath)) ComparePotential(root, potPath);

        string loPath = Path.Combine(root, "reference", "parity", "loadout.dump.json");
        if (File.Exists(loPath)) CompareLoadout(root, loPath);

        string siPath = Path.Combine(root, "reference", "parity", "standin.dump.json");
        if (File.Exists(siPath)) CompareStandIn(root, siPath);

        string diyPath = Path.Combine(root, "reference", "parity", "diy.dump.json");
        if (File.Exists(diyPath)) CompareDiy(root, diyPath);
        string diyBringPath = Path.Combine(root, "reference", "parity", "diybring.dump.json");
        if (File.Exists(diyBringPath)) CompareDiyBring(diyBringPath);

        string simPath = Path.Combine(root, "reference", "parity", "simdata.dump.json");
        if (File.Exists(simPath)) CompareSimData(root, simPath);

        string unitsPath = Path.Combine(root, "reference", "parity", "units.dump.json");
        if (File.Exists(unitsPath)) CompareUnits(unitsPath);

        string damagePath = Path.Combine(root, "reference", "parity", "damage.dump.json");
        if (File.Exists(damagePath)) CompareDamage(damagePath);

        string targetingPath = Path.Combine(root, "reference", "parity", "targeting.dump.json");
        if (File.Exists(targetingPath)) CompareTargeting(targetingPath);

        string skillsPath = Path.Combine(root, "reference", "parity", "skills.dump.json");
        if (File.Exists(skillsPath)) CompareSkills(skillsPath);

        string aiPath = Path.Combine(root, "reference", "parity", "ai.dump.json");
        if (File.Exists(aiPath)) CompareAi(aiPath);

        string battlePath = Path.Combine(root, "reference", "parity", "battle.dump.json");
        if (File.Exists(battlePath)) CompareBattle(battlePath);

        string profPath = Path.Combine(root, "reference", "parity", "professions.dump.json");
        if (File.Exists(profPath)) CompareProfessions(profPath);

        string playersPath = Path.Combine(root, "reference", "parity", "players.dump.json");
        if (File.Exists(playersPath)) ComparePlayers(root, playersPath);

        string statusPath = Path.Combine(root, "reference", "parity", "status.dump.json");
        if (File.Exists(statusPath)) CompareStatus(statusPath);

        string queriesPath = Path.Combine(root, "reference", "parity", "queries.dump.json");
        if (File.Exists(queriesPath)) CompareQueries(queriesPath);

        string deployPath = Path.Combine(root, "reference", "parity", "deploy.dump.json");
        if (File.Exists(deployPath)) CompareDeploy(root, deployPath);

        string lifecyclePath = Path.Combine(root, "reference", "parity", "lifecycle.dump.json");
        if (File.Exists(lifecyclePath)) CompareLifecycle(lifecyclePath);

        string displacementPath = Path.Combine(root, "reference", "parity", "displacement.dump.json");
        if (File.Exists(displacementPath)) CompareDisplacement(displacementPath);

        string traitModsPath = Path.Combine(root, "reference", "parity", "traitmods.dump.json");
        if (File.Exists(traitModsPath)) CompareTraitMods(traitModsPath);

        string contentPath = Path.Combine(root, "reference", "parity", "content.dump.json");
        if (File.Exists(contentPath)) CompareContent(root, contentPath);

        string genericPath = Path.Combine(root, "reference", "parity", "generic.dump.json");
        if (File.Exists(genericPath)) CompareGeneric(root, genericPath);

        string battleInitPath = Path.Combine(root, "reference", "parity", "battleinit.dump.json");
        if (File.Exists(battleInitPath)) CompareBattleInit(root, battleInitPath);

        string specPath = Path.Combine(root, "reference", "parity", "spec.dump.json");
        if (File.Exists(specPath)) CompareSpec(root, specPath);

        string kitsPath = Path.Combine(root, "reference", "parity", "kits.dump.json");
        if (File.Exists(kitsPath)) CompareKits(root, kitsPath);

        string tokensPath = Path.Combine(root, "reference", "parity", "tokens.dump.json");
        if (File.Exists(tokensPath)) CompareTokens(root, tokensPath);

        string devicesPath = Path.Combine(root, "reference", "parity", "devices.dump.json");
        if (File.Exists(devicesPath)) CompareDevices(root, devicesPath);

        string enemiesPath = Path.Combine(root, "reference", "parity", "enemies.dump.json");
        if (File.Exists(enemiesPath)) CompareEnemies(root, enemiesPath);

        string enemyFamiliesPath = Path.Combine(root, "reference", "parity", "enemies-families.dump.json");
        if (File.Exists(enemyFamiliesPath)) CompareEnemyFamilies(root, enemyFamiliesPath);

        string supportPath = Path.Combine(root, "reference", "parity", "support.dump.json");
        if (File.Exists(supportPath)) CompareSupport(root, supportPath);

        string itemsPath = Path.Combine(root, "reference", "parity", "items.dump.json");
        if (File.Exists(itemsPath)) CompareItems(root, itemsPath);

        string bondsPath = Path.Combine(root, "reference", "parity", "bonds.dump.json");
        if (File.Exists(bondsPath)) CompareBonds(root, bondsPath);

        string bondTimersPath = Path.Combine(root, "reference", "parity", "bondtimers.dump.json");
        if (File.Exists(bondTimersPath)) CompareBondTimers(bondTimersPath);

        string garrisonsPath = Path.Combine(root, "reference", "parity", "garrisons.dump.json");
        if (File.Exists(garrisonsPath)) CompareGarrisons(root, garrisonsPath);

        string bandsPath = Path.Combine(root, "reference", "parity", "bands.dump.json");
        if (File.Exists(bandsPath)) CompareBands(root, bandsPath);

        string choicesPath = Path.Combine(root, "reference", "parity", "choices.dump.json");
        if (File.Exists(choicesPath)) CompareChoices(root, choicesPath);

        string rehearsalPath = Path.Combine(root, "reference", "parity", "rehearsal.dump.json");
        if (File.Exists(rehearsalPath)) CompareRehearsal(root, rehearsalPath);

        string boundsPath = Path.Combine(root, "reference", "parity", "official-bounds.dump.json");
        if (File.Exists(boundsPath)) CompareOfficialBounds(root, boundsPath);

        string dslPath = Path.Combine(root, "reference", "parity", "dsl.dump.json");
        if (File.Exists(dslPath)) CompareDsl(root, dslPath);

        string extPath = Path.Combine(root, "reference", "parity", "extensions.dump.json");
        if (File.Exists(extPath)) CompareExtensions(root, extPath);

        string gpPath = Path.Combine(root, "reference", "parity", "groundpaths.dump.json");
        if (File.Exists(gpPath)) CompareGroundPaths(root, gpPath);

        string smPath = Path.Combine(root, "reference", "parity", "support-meta.dump.json");
        if (File.Exists(smPath)) CompareSupportMeta(root, smPath);

        string bamPath = Path.Combine(root, "reference", "parity", "bondaddon-meta.dump.json");
        if (File.Exists(bamPath)) CompareBondAddonMeta(root, bamPath);

        string imPath = Path.Combine(root, "reference", "parity", "items-meta.dump.json");
        if (File.Exists(imPath)) CompareItemsMeta(root, imPath);

        string gmPath = Path.Combine(root, "reference", "parity", "garrisons-meta.dump.json");
        if (File.Exists(gmPath)) CompareGarrisonsMeta(root, gmPath);

        string garrisonUpgradesPath = Path.Combine(root, "reference", "parity", "garrisonupgrades.dump.json");
        if (File.Exists(garrisonUpgradesPath)) CompareGarrisonUpgrades(garrisonUpgradesPath);

        string bmPath = Path.Combine(root, "reference", "parity", "bands-meta.dump.json");
        if (File.Exists(bmPath)) CompareBandsMeta(root, bmPath);

        string bcmPath = Path.Combine(root, "reference", "parity", "bondscore-meta.dump.json");
        if (File.Exists(bcmPath)) CompareBondsCoreMeta(root, bcmPath);

        string chmPath = Path.Combine(root, "reference", "parity", "choices-meta.dump.json");
        if (File.Exists(chmPath)) CompareChoicesMeta(root, chmPath);

        string cmPath = Path.Combine(root, "reference", "parity", "contentmeta.dump.json");
        if (File.Exists(cmPath)) CompareContentMeta(root, cmPath);

        string srPath = Path.Combine(root, "reference", "parity", "specresult.dump.json");
        if (File.Exists(srPath)) CompareSpecResult(root, srPath);

        string brPath = Path.Combine(root, "reference", "parity", "battlerun.dump.json");
        if (File.Exists(brPath)) CompareBattleRun(root, brPath);

        string bwPath = Path.Combine(root, "reference", "parity", "battlewaves.dump.json");
        if (File.Exists(bwPath)) CompareBattleWaves(root, bwPath);


        string ipPath = Path.Combine(root, "reference", "parity", "interp.dump.json");
        if (File.Exists(ipPath)) CompareInterp(root, ipPath);

        string pjPath = Path.Combine(root, "reference", "parity", "projection.dump.json");
        if (File.Exists(pjPath)) CompareProjection(root, pjPath);

        string stPath = Path.Combine(root, "reference", "parity", "style.dump.json");
        if (File.Exists(stPath)) CompareStyle(root, stPath);

        string pkPath = Path.Combine(root, "reference", "parity", "pick.dump.json");
        if (File.Exists(pkPath)) ComparePick(root, pkPath);

        string dgPath = Path.Combine(root, "reference", "parity", "drag.dump.json");
        if (File.Exists(dgPath)) CompareDrag(root, dgPath);

        string bcmpPath = Path.Combine(root, "reference", "parity", "combat-metrics.dump.json");
        if (File.Exists(bcmpPath)) CompareBattleMetrics(root, bcmpPath);

        string fkPath = Path.Combine(root, "reference", "parity", "fxkinds.dump.json");
        if (File.Exists(fkPath)) CompareFxKinds(root, fkPath);

        string rxPath = Path.Combine(root, "reference", "parity", "render-extra.dump.json");
        if (File.Exists(rxPath)) CompareRenderExtra(root, rxPath);

        string fcPath = Path.Combine(root, "reference", "parity", "fxcamera.dump.json");
        if (File.Exists(fcPath)) CompareFxCamera(root, fcPath);

        string fpPath2 = Path.Combine(root, "reference", "parity", "fxproj.dump.json");
        if (File.Exists(fpPath2)) CompareFxProj(root, fpPath2);

        string fnPath = Path.Combine(root, "reference", "parity", "fxnumbers.dump.json");
        if (File.Exists(fnPath)) CompareFxNumbers(root, fnPath);

        string frPath = Path.Combine(root, "reference", "parity", "fxrings.dump.json");
        if (File.Exists(frPath)) CompareFxRings(root, frPath);

        string fzPath = Path.Combine(root, "reference", "parity", "fxzones.dump.json");
        if (File.Exists(fzPath)) CompareFxZones(root, fzPath);

        string fbPath = Path.Combine(root, "reference", "parity", "fxbeams.dump.json");
        if (File.Exists(fbPath)) CompareFxBeams(root, fbPath);

        string flPath = Path.Combine(root, "reference", "parity", "fxlocks.dump.json");
        if (File.Exists(flPath)) CompareFxLocks(root, flPath);

        string fpopsPath = Path.Combine(root, "reference", "parity", "fxpops.dump.json");
        if (File.Exists(fpopsPath)) CompareFxPops(root, fpopsPath);

        string fpartPath = Path.Combine(root, "reference", "parity", "fxparticles.dump.json");
        if (File.Exists(fpartPath)) CompareFxParticles(root, fpartPath);

        string prPath = Path.Combine(root, "reference", "parity", "promote.dump.json");
        if (File.Exists(prPath)) ComparePromote(root, prPath);

        string fsPath = Path.Combine(root, "reference", "parity", "fxsim.dump.json");
        if (File.Exists(fsPath)) CompareFxSim(root, fsPath);

        string vrPath = Path.Combine(root, "reference", "parity", "vfxrng.dump.json");
        if (File.Exists(vrPath)) CompareVfxRng(root, vrPath);

        string vmPath = Path.Combine(root, "reference", "parity", "vfxmath.dump.json");
        if (File.Exists(vmPath)) CompareVfxMath(root, vmPath);

        string vcPath = Path.Combine(root, "reference", "parity", "vfxcurves.dump.json");
        if (File.Exists(vcPath)) CompareVfxCurves(root, vcPath);

        string vfPath = Path.Combine(root, "reference", "parity", "vfxflight.dump.json");
        if (File.Exists(vfPath)) CompareVfxFlight(root, vfPath);

        string vtPath = Path.Combine(root, "reference", "parity", "vfxtier.dump.json");
        if (File.Exists(vtPath)) CompareVfxTier(root, vtPath);

        string vsPath = Path.Combine(root, "reference", "parity", "vfxshapes.dump.json");
        if (File.Exists(vsPath)) CompareVfxShapes(root, vsPath);

        string vcpPath = Path.Combine(root, "reference", "parity", "vfxclips.dump.json");
        if (File.Exists(vcpPath)) CompareVfxClips(root, vcpPath);

        string vmatPath = Path.Combine(root, "reference", "parity", "vfxmaterials.dump.json");
        if (File.Exists(vmatPath)) CompareVfxMaterials(root, vmatPath);

        string vlibPath = Path.Combine(root, "reference", "parity", "vfxlibrary.dump.json");
        if (File.Exists(vlibPath)) CompareVfxLibrary(root, vlibPath);

        string vpsysPath = Path.Combine(root, "reference", "parity", "vfxpsys.dump.json");
        if (File.Exists(vpsysPath)) CompareVfxPsys(root, vpsysPath);

        string vgeomPath = Path.Combine(root, "reference", "parity", "vfxgeom.dump.json");
        if (File.Exists(vgeomPath)) CompareVfxGeom(root, vgeomPath);

        string veffPath = Path.Combine(root, "reference", "parity", "vfxeffect.dump.json");
        if (File.Exists(veffPath)) CompareVfxEffect(root, veffPath);

        string vsysPath = Path.Combine(root, "reference", "parity", "vfxsystem.dump.json");
        if (File.Exists(vsysPath)) CompareVfxSystem(vsysPath);

        string vplugPath = Path.Combine(root, "reference", "parity", "vfxpluginformat.dump.json");
        if (File.Exists(vplugPath)) CompareVfxPluginFormat(vplugPath);

        string vvalPath = Path.Combine(root, "reference", "parity", "vfxpluginvalidate.dump.json");
        if (File.Exists(vvalPath)) CompareVfxPluginValidate(vvalPath);

        string vwirePath = Path.Combine(root, "reference", "parity", "vfxwiring.dump.json");
        if (File.Exists(vwirePath)) CompareVfxWiring(vwirePath);

        string vmountPath = Path.Combine(root, "reference", "parity", "vfxmounts.dump.json");
        if (File.Exists(vmountPath)) CompareVfxMounts(vmountPath);

        string vwallPath = Path.Combine(root, "reference", "parity", "vfxyuwall.dump.json");
        if (File.Exists(vwallPath)) CompareVfxYuwall(vwallPath);

        string vfunPath = Path.Combine(root, "reference", "parity", "vxffunnels.dump.json");
        if (File.Exists(vfunPath)) CompareVfxFunnels(vfunPath);

        string vplibPath = Path.Combine(root, "reference", "parity", "vfxpluginlibrary.dump.json");
        if (File.Exists(vplibPath)) CompareVfxPluginLibrary(vplibPath);

        string vsrPath = Path.Combine(root, "reference", "parity", "vfxskillresolve.dump.json");
        if (File.Exists(vsrPath)) CompareVfxSkillResolve(vsrPath);

        string vspPath = Path.Combine(root, "reference", "parity", "vfxskillplan.dump.json");
        if (File.Exists(vspPath)) CompareVfxSkillPlan(vspPath);

        string vtxPath = Path.Combine(root, "reference", "parity", "vfxtalents.dump.json");
        if (File.Exists(vtxPath)) CompareVfxTalents(vtxPath);

        string vtfxPath = Path.Combine(root, "reference", "parity", "vfxtalentfx.dump.json");
        if (File.Exists(vtfxPath)) CompareVfxTalentFx(vtfxPath);

        string vsfxPath = Path.Combine(root, "reference", "parity", "vfxskillfx.dump.json");
        if (File.Exists(vsfxPath)) CompareVfxSkillFx(vsfxPath);

        string vfxrPath = Path.Combine(root, "reference", "parity", "vfxskillfxrunner.dump.json");
        if (File.Exists(vfxrPath)) CompareVfxSkillFxRunner(vfxrPath);

        string vffxPath = Path.Combine(root, "reference", "parity", "vfxfunnelfx.dump.json");
        if (File.Exists(vffxPath)) CompareVfxFunnelFx(vffxPath);

        string vwrPath = Path.Combine(root, "reference", "parity", "vfxwiringrunner.dump.json");
        if (File.Exists(vwrPath)) CompareVfxWiringRunner(vwrPath);

        string vppPath = Path.Combine(root, "reference", "parity", "vfxpluginplayer.dump.json");
        if (File.Exists(vppPath)) CompareVfxPluginPlayer(vppPath);

        string vsaPath = Path.Combine(root, "reference", "parity", "vfxskillattack.dump.json");
        if (File.Exists(vsaPath)) CompareVfxSkillAttack(vsaPath);

        string vywPath = Path.Combine(root, "reference", "parity", "vfxyuwallrunner.dump.json");
        if (File.Exists(vywPath)) CompareVfxYuWallInstance(vywPath);

        string vunPath = Path.Combine(root, "reference", "parity", "vfxunits.dump.json");
        if (File.Exists(vunPath)) CompareVfxUnits(vunPath);

        string vtiPath = Path.Combine(root, "reference", "parity", "vfxtiles.dump.json");
        if (File.Exists(vtiPath)) CompareVfxTiles(vtiPath);

        string vpnPath = Path.Combine(root, "reference", "parity", "vfxpen.dump.json");
        if (File.Exists(vpnPath)) CompareVfxPen(vpnPath);

        string vtxpPath = Path.Combine(root, "reference", "parity", "vfxtextures.dump.json");
        if (File.Exists(vtxpPath)) CompareVfxTextures(vtxpPath);

        string vprPath = Path.Combine(root, "reference", "parity", "vfxprep.dump.json");
        if (File.Exists(vprPath)) CompareVfxPrep(vprPath);

        string vpfPath = Path.Combine(root, "reference", "parity", "vfxprepfield.dump.json");
        if (File.Exists(vpfPath)) CompareVfxPrepField(vpfPath);

        string vbaPath = Path.Combine(root, "reference", "parity", "vfxboardatlas.dump.json");
        if (File.Exists(vbaPath)) CompareVfxBoardAtlas(vbaPath);

        string vblPath = Path.Combine(root, "reference", "parity", "vfxboardlayout.dump.json");
        if (File.Exists(vblPath)) CompareVfxBoardLayout(vblPath);

        string vboPath = Path.Combine(root, "reference", "parity", "vfxboardobj.dump.json");
        if (File.Exists(vboPath)) CompareVfxBoardObj(vboPath);

        string shpPath = Path.Combine(root, "reference", "parity", "sharedplacement.dump.json");
        if (File.Exists(shpPath)) CompareSharedPlacement(shpPath);

        string uifPath = Path.Combine(root, "reference", "parity", "uifacing.dump.json");
        if (File.Exists(uifPath)) CompareUiFacing(uifPath);

        string uilPath = Path.Combine(root, "reference", "parity", "uiloadout.dump.json");
        if (File.Exists(uilPath)) CompareUiLoadout(uilPath);

        string uisPath = Path.Combine(root, "reference", "parity", "uistandin.dump.json");
        if (File.Exists(uisPath)) CompareUiStandIn(uisPath);

        string upPath = Path.Combine(root, "reference", "parity", "uiplacement.dump.json");
        if (File.Exists(upPath)) CompareUiPlacement(upPath);

        string uphPath = Path.Combine(root, "reference", "parity", "uiphases.dump.json");
        if (File.Exists(uphPath)) CompareUiPhases(uphPath);

        string ucamPath = Path.Combine(root, "reference", "parity", "uicamera.dump.json");
        if (File.Exists(ucamPath)) CompareUiCamera(ucamPath);

        string ushPath = Path.Combine(root, "reference", "parity", "uishop.dump.json");
        if (File.Exists(ushPath)) CompareUiShop(ushPath);

        string udiyPath = Path.Combine(root, "reference", "parity", "uidiy.dump.json");
        if (File.Exists(udiyPath)) CompareUiDiy(udiyPath);

        string uresPath = Path.Combine(root, "reference", "parity", "uiresult.dump.json");
        if (File.Exists(uresPath)) CompareUiResult(uresPath);

        string upanelPath = Path.Combine(root, "reference", "parity", "uipanel.dump.json");
        if (File.Exists(upanelPath)) CompareUiPanel(upanelPath);

        string uwPath = Path.Combine(root, "reference", "parity", "uiwatch.dump.json");
        if (File.Exists(uwPath)) CompareUiWatch(uwPath);

        string ufmtPath = Path.Combine(root, "reference", "parity", "uiformat.dump.json");
        if (File.Exists(ufmtPath)) CompareUiFormat(ufmtPath);

        string uenmPath = Path.Combine(root, "reference", "parity", "uienemies.dump.json");
        if (File.Exists(uenmPath)) CompareUiEnemies(uenmPath);

        string ubndPath = Path.Combine(root, "reference", "parity", "uibonds.dump.json");
        if (File.Exists(ubndPath)) CompareUiBonds(ubndPath);

        string utrnPath = Path.Combine(root, "reference", "parity", "uiterrain.dump.json");
        if (File.Exists(utrnPath)) CompareUiTerrain(utrnPath);

        string ushrtPath = Path.Combine(root, "reference", "parity", "uishortcuts.dump.json");
        if (File.Exists(ushrtPath)) CompareUiShortcuts(ushrtPath);

        string usetPath = Path.Combine(root, "reference", "parity", "uisettings.dump.json");
        if (File.Exists(usetPath)) CompareUiSettings(usetPath);

        string uufPath = Path.Combine(root, "reference", "parity", "ui-underframe.dump.json");
        if (File.Exists(uufPath)) CompareUiUnderframe(uufPath);

        string sbbPath = Path.Combine(root, "reference", "parity", "sharedbandbonds.dump.json");
        if (File.Exists(sbbPath)) CompareSharedBandBonds(sbbPath);

        string sapPath = Path.Combine(root, "reference", "parity", "sharedassetpaths.dump.json");
        if (File.Exists(sapPath)) CompareSharedAssetPaths(sapPath);

        string umsPath = Path.Combine(root, "reference", "parity", "uimatchstatus.dump.json");
        if (File.Exists(umsPath)) CompareUiMatchStatus(umsPath);

        string ucmPath = Path.Combine(root, "reference", "parity", "uicombatmetrics.dump.json");
        if (File.Exists(ucmPath)) CompareUiCombatMetrics(ucmPath);

        string obsPath = Path.Combine(root, "reference", "parity", "observe.dump.json");
        if (File.Exists(obsPath)) CompareObserve(obsPath);

        string wbPath = Path.Combine(root, "reference", "parity", "watchbonds.dump.json");
        if (File.Exists(wbPath)) CompareWatchBonds(wbPath);

        string uownPath = Path.Combine(root, "reference", "parity", "ownership.dump.json");
        if (File.Exists(uownPath)) CompareUiOwnership(uownPath);

        string udmPath = Path.Combine(root, "reference", "parity", "uidiymodel.dump.json");
        if (File.Exists(udmPath)) CompareUiDiyModel(udmPath);

        string ulmPath = Path.Combine(root, "reference", "parity", "uiloadoutmodel.dump.json");
        if (File.Exists(ulmPath)) CompareUiLoadoutModel(ulmPath);

        string uabPath = Path.Combine(root, "reference", "parity", "uiabilitylines.dump.json");
        if (File.Exists(uabPath)) CompareUiAbilityLines(uabPath);

        string upnPath = Path.Combine(root, "reference", "parity", "uiplayername.dump.json");
        if (File.Exists(upnPath)) CompareUiPlayerName(upnPath);

        string uthPath = Path.Combine(root, "reference", "parity", "uititlehex.dump.json");
        if (File.Exists(uthPath)) CompareUiTitleHex(uthPath);

        string uauPath = Path.Combine(root, "reference", "parity", "uiasseturls.dump.json");
        if (File.Exists(uauPath)) CompareUiAssetUrls(uauPath);

        string uskPath = Path.Combine(root, "reference", "parity", "uiskins.dump.json");
        if (File.Exists(uskPath)) CompareUiSkins(uskPath);

        string urtPath = Path.Combine(root, "reference", "parity", "uirichtext.dump.json");
        if (File.Exists(urtPath)) CompareUiRichText(urtPath);

        string uupPath = Path.Combine(root, "reference", "parity", "uiuiplugins.dump.json");
        if (File.Exists(uupPath)) CompareUiPlugins(uupPath);

        string i18npPath = Path.Combine(root, "reference", "parity", "i18npacks.dump.json");
        if (File.Exists(i18npPath)) CompareI18nPacks(i18npPath);

        string i18nPath = Path.Combine(root, "reference", "parity", "i18n.dump.json");
        if (File.Exists(i18nPath)) CompareI18n(i18nPath);

        string taPath = Path.Combine(root, "reference", "parity", "testaudit.dump.json");
        if (File.Exists(taPath)) CompareTestAudit(taPath);

        string tdPath = Path.Combine(root, "reference", "parity", "testdock.dump.json");
        if (File.Exists(tdPath)) CompareTestDock(tdPath);

        string tcPath = Path.Combine(root, "reference", "parity", "testconsole.dump.json");
        if (File.Exists(tcPath)) CompareTestConsole(tcPath);

        string niPath = Path.Combine(root, "reference", "parity", "numberinput.dump.json");
        if (File.Exists(niPath)) CompareNumberInput(niPath);

        string saPath = Path.Combine(root, "reference", "parity", "seatart.dump.json");
        if (File.Exists(saPath)) CompareSeatArt(saPath);

        string erPath = Path.Combine(root, "reference", "parity", "equipreplace.dump.json");
        if (File.Exists(erPath)) CompareEquipReplace(erPath);

        string ubPath = Path.Combine(root, "reference", "parity", "uibanners.dump.json");
        if (File.Exists(ubPath)) CompareUiBanners(ubPath);

        string uePath = Path.Combine(root, "reference", "parity", "uieffects.dump.json");
        if (File.Exists(uePath)) CompareUiEffects(uePath);

        string coPath = Path.Combine(root, "reference", "parity", "choiceoverlay.dump.json");
        if (File.Exists(coPath)) CompareChoiceOverlay(coPath);

        string udvPath = Path.Combine(root, "reference", "parity", "uidevice.dump.json");
        if (File.Exists(udvPath)) CompareUiDevice(udvPath);

        string bpPath = Path.Combine(root, "reference", "parity", "bossplates.dump.json");
        if (File.Exists(bpPath)) CompareBossPlates(bpPath);

        string bgPath = Path.Combine(root, "reference", "parity", "buildguard.dump.json");
        if (File.Exists(bgPath)) CompareBuildGuard(bgPath);

        string ewPath = Path.Combine(root, "reference", "parity", "emotewheel.dump.json");
        if (File.Exists(ewPath)) CompareEmoteWheel(ewPath);

        string miPath = Path.Combine(root, "reference", "parity", "matchinfo.dump.json");
        if (File.Exists(miPath)) CompareMatchInfo(miPath);

        string hlPath = Path.Combine(root, "reference", "parity", "hudlogic.dump.json");
        if (File.Exists(hlPath)) CompareHudLogic(hlPath);

        string sbPath = Path.Combine(root, "reference", "parity", "shopbar.dump.json");
        if (File.Exists(sbPath)) CompareShopBar(sbPath);

        string tpPath = Path.Combine(root, "reference", "parity", "teampanel.dump.json");
        if (File.Exists(tpPath)) CompareTeamPanel(tpPath);

        string mpPath = Path.Combine(root, "reference", "parity", "matchpopups.dump.json");
        if (File.Exists(mpPath)) CompareMatchPopups(mpPath);

        string pspPath = Path.Combine(root, "reference", "parity", "pluginsettings.dump.json");
        if (File.Exists(pspPath)) ComparePluginSettings(pspPath);

        string lsPath = Path.Combine(root, "reference", "parity", "loadoutsync.dump.json");
        if (File.Exists(lsPath)) CompareLoadoutSync(lsPath);

        string ovPath = Path.Combine(root, "reference", "parity", "operatorvoice.dump.json");
        if (File.Exists(ovPath)) CompareOperatorVoice(ovPath);

        string ffPath = Path.Combine(root, "reference", "parity", "fallbackfield.dump.json");
        if (File.Exists(ffPath)) CompareFallbackField(ffPath);

        string fhPath = Path.Combine(root, "reference", "parity", "fieldhost.dump.json");
        if (File.Exists(fhPath)) CompareFieldHost(fhPath);

        string cbPath = Path.Combine(root, "reference", "parity", "checkbuttons.dump.json");
        if (File.Exists(cbPath)) CompareCheckButtons(cbPath);

        string fstPath = Path.Combine(root, "reference", "parity", "facingstripe.dump.json");
        if (File.Exists(fstPath)) CompareFacingStripe(fstPath);

        string tsPath = Path.Combine(root, "reference", "parity", "tilescreen.dump.json");
        if (File.Exists(tsPath)) CompareTileScreen(tsPath);

        string vbPath = Path.Combine(root, "reference", "parity", "viewbridge.dump.json");
        if (File.Exists(vbPath)) CompareViewBridge(vbPath);

        string hpPath = Path.Combine(root, "reference", "parity", "holdpiece.dump.json");
        if (File.Exists(hpPath)) CompareHoldPiece(hpPath);

        string toastsPath = Path.Combine(root, "reference", "parity", "toasts.dump.json");
        if (File.Exists(toastsPath)) CompareToasts(toastsPath);

        string tePath = Path.Combine(root, "reference", "parity", "toasterrors.dump.json");
        if (File.Exists(tePath)) CompareToastErrors(tePath);

        string ptPath = Path.Combine(root, "reference", "parity", "plugintag.dump.json");
        if (File.Exists(ptPath)) ComparePluginTag(ptPath);

        string luPath = Path.Combine(root, "reference", "parity", "langui.dump.json");
        if (File.Exists(luPath)) CompareLangUi(luPath);

        string ppPath = Path.Combine(root, "reference", "parity", "pluginpanel.dump.json");
        if (File.Exists(ppPath)) ComparePluginPanel(ppPath);

        string compatPath = Path.Combine(root, "reference", "parity", "compat.dump.json");
        if (File.Exists(compatPath)) CompareCompat(compatPath);

        string settlePath = Path.Combine(root, "reference", "parity", "settle.dump.json");
        if (File.Exists(settlePath)) CompareSettle(settlePath);

        string sweepPath = Path.Combine(root, "reference", "parity", "sweep.dump.json");
        if (File.Exists(sweepPath)) CompareSweep(sweepPath);

        string resultPath = Path.Combine(root, "reference", "parity", "result.dump.json");
        if (File.Exists(resultPath)) CompareResultView(resultPath);

        string ustPath = Path.Combine(root, "reference", "parity", "uistats.dump.json");
        if (File.Exists(ustPath)) CompareUiStats(ustPath);

        string udpPath = Path.Combine(root, "reference", "parity", "uidetailpanel.dump.json");
        if (File.Exists(udpPath)) CompareDetailPanel(udpPath);

        string utkPath = Path.Combine(root, "reference", "parity", "uiticker.dump.json");
        if (File.Exists(utkPath)) CompareTicker(utkPath);

        string ums2Path = Path.Combine(root, "reference", "parity", "uimisc.dump.json");
        if (File.Exists(ums2Path)) CompareUiMisc(ums2Path);

        string perrPath = Path.Combine(root, "reference", "parity", "pluginerrors.dump.json");
        if (File.Exists(perrPath)) ComparePluginErrors(perrPath);

        string thmPath = Path.Combine(root, "reference", "parity", "theme.dump.json");
        if (File.Exists(thmPath)) CompareTheme(thmPath);

        string shaPath = Path.Combine(root, "reference", "parity", "sha256.dump.json");
        if (File.Exists(shaPath)) CompareSha256(shaPath);

        string idnPath = Path.Combine(root, "reference", "parity", "identity.dump.json");
        if (File.Exists(idnPath)) CompareIdentity(idnPath);

        string ntcPath = Path.Combine(root, "reference", "parity", "notices.dump.json");
        if (File.Exists(ntcPath)) CompareNotices(ntcPath);

        string rulPath = Path.Combine(root, "reference", "parity", "rules.dump.json");
        if (File.Exists(rulPath)) CompareRules(rulPath);

        string mfsPath = Path.Combine(root, "reference", "parity", "manifest.dump.json");
        if (File.Exists(mfsPath)) CompareManifest(mfsPath);

        string fgiPath = Path.Combine(root, "reference", "parity", "forge.dump.json");
        if (File.Exists(fgiPath)) CompareForgeInput(fgiPath);

        string fgpPath = Path.Combine(root, "reference", "parity", "forgeplan.dump.json");
        if (File.Exists(fgpPath)) CompareForgeInput(fgpPath);

        string fguPath = Path.Combine(root, "reference", "parity", "forgeunit.dump.json");
        if (File.Exists(fguPath)) CompareForgeInput(fguPath);

        string gldPath = Path.Combine(root, "reference", "parity", "golden.dump.json");
        if (File.Exists(gldPath)) CompareGolden(gldPath, root);

        string gddPath = Path.Combine(root, "reference", "parity", "goldendigest.dump.json");
        // bonds（46）与 standins（10）两族的整场摘要都已全同，默认全跑。
        if (File.Exists(gddPath)) CompareGoldenDigest(gddPath, root);

        string pkmPath = Path.Combine(root, "reference", "parity", "packmanifest.dump.json");
        if (File.Exists(pkmPath)) ComparePackManifest(pkmPath);

        string plmPath = Path.Combine(root, "reference", "parity", "pluginmanifest.dump.json");
        if (File.Exists(plmPath)) ComparePluginManifest(plmPath);

        string pixPath = Path.Combine(root, "reference", "parity", "pluginindex.dump.json");
        if (File.Exists(pixPath)) ComparePluginIndex(pixPath);

        string pksPath = Path.Combine(root, "reference", "parity", "packs.dump.json");
        if (File.Exists(pksPath)) ComparePacks(pksPath);

        string ordPath = Path.Combine(root, "reference", "parity", "order.dump.json");
        if (File.Exists(ordPath)) ComparePluginOrder(ordPath);

        string dutPath = Path.Combine(root, "reference", "parity", "datautils.dump.json");
        if (File.Exists(dutPath)) CompareDataUtils(dutPath);

        string sspPath = Path.Combine(root, "reference", "parity", "skillspec.dump.json");
        if (File.Exists(sspPath)) CompareSkillSpec(sspPath);

        string plimPath = Path.Combine(root, "reference", "parity", "pluginlimits.dump.json");
        if (File.Exists(plimPath)) ComparePluginLimits(plimPath);

        string patPath = Path.Combine(root, "reference", "parity", "patch.dump.json");
        if (File.Exists(patPath)) ComparePatch(patPath);

        string rscPath = Path.Combine(root, "reference", "parity", "recordsSchema.dump.json");
        if (File.Exists(rscPath)) CompareRecordsSchema(rscPath);

        string sckPath = Path.Combine(root, "reference", "parity", "scriptcheck.dump.json");
        if (File.Exists(sckPath)) CompareScriptCheck(sckPath);

        string catPath = Path.Combine(root, "reference", "parity", "catalog.dump.json");
        if (File.Exists(catPath)) CompareCatalog(catPath);

        string offPath = Path.Combine(root, "reference", "parity", "offers.dump.json");
        if (File.Exists(offPath)) CompareOffers(offPath);

        string stpPath = Path.Combine(root, "reference", "parity", "steps.dump.json");
        if (File.Exists(stpPath)) CompareSteps(stpPath);

        string slPath = Path.Combine(root, "reference", "parity", "scriptload.dump.json");
        if (File.Exists(slPath)) CompareScriptLoad(slPath);

        string sbxPath = Path.Combine(root, "reference", "parity", "sandbox.dump.json");
        if (File.Exists(sbxPath)) CompareSandbox(sbxPath);

        string limPath = Path.Combine(root, "reference", "parity", "limits.dump.json");
        if (File.Exists(limPath)) CompareLimits(limPath);

        string bapPath = Path.Combine(root, "reference", "parity", "boundsappend.dump.json");
        if (File.Exists(bapPath)) CompareBoundsAppend(root, bapPath);

        string vrfPath = Path.Combine(root, "reference", "parity", "validaterefs.dump.json");
        if (File.Exists(vrfPath)) CompareValidateRefs(root, vrfPath);

        string vdtPath = Path.Combine(root, "reference", "parity", "validatedata.dump.json");
        if (File.Exists(vdtPath)) CompareValidateData(root, vdtPath);

        string uiPath = Path.Combine(root, "reference", "parity", "ui.dump.json");
        if (File.Exists(uiPath)) CompareUi(uiPath);

        string ui2Path = Path.Combine(root, "reference", "parity", "ui2.dump.json");
        if (File.Exists(ui2Path)) CompareUi2(ui2Path);

        string visPath = Path.Combine(root, "reference", "parity", "visual.dump.json");
        if (File.Exists(visPath)) CompareVisual(visPath);

        string surfacePath = Path.Combine(root, "reference", "parity", "surface.dump.json");
        if (File.Exists(surfacePath)) CompareSurface(surfacePath);

        string recordsPath = Path.Combine(root, "reference", "parity", "records.dump.json");
        if (File.Exists(recordsPath)) CompareRecords(recordsPath);

        string textNumberPath = Path.Combine(root, "reference", "parity", "textnumber.dump.json");
        if (File.Exists(textNumberPath)) CompareTextNumber(textNumberPath);



        string testModePath = Path.Combine(root, "reference", "parity", "testmode.dump.json");
        if (File.Exists(testModePath)) CompareTestMode(testModePath);

        string i18nDataPath = Path.Combine(root, "reference", "parity", "i18ndata.dump.json");
        if (File.Exists(i18nDataPath)) CompareI18nData(i18nDataPath);

        string scenarioPath = Path.Combine(root, "reference", "parity", "scenario.dump.json");
        if (File.Exists(scenarioPath)) CompareScenario(scenarioPath);

        string protoExtraPath = Path.Combine(root, "reference", "parity", "protocolextras.dump.json");
        if (File.Exists(protoExtraPath)) CompareProtocolExtras(protoExtraPath);

        string protocolC2SPath = Path.Combine(root, "reference", "parity", "protocolc2s.dump.json");
        if (File.Exists(protocolC2SPath)) CompareProtocolC2S(protocolC2SPath);

        string settingsUiPath = Path.Combine(root, "reference", "parity", "settingsui.dump.json");
        if (File.Exists(settingsUiPath)) CompareSettingsUi(settingsUiPath);

        string turnPromptsPath = Path.Combine(root, "reference", "parity", "turnprompts.dump.json");
        if (File.Exists(turnPromptsPath)) CompareTurnPrompts(turnPromptsPath);

        string roomSeatsPath = Path.Combine(root, "reference", "parity", "roomseats.dump.json");
        if (File.Exists(roomSeatsPath)) CompareRoomSeats(roomSeatsPath);

        string lobbyCodesPath = Path.Combine(root, "reference", "parity", "lobbycodes.dump.json");
        if (File.Exists(lobbyCodesPath)) CompareLobbyCodes(lobbyCodesPath);

        string bandDraftPath = Path.Combine(root, "reference", "parity", "banddraft.dump.json");
        if (File.Exists(bandDraftPath)) CompareBandDraft(bandDraftPath);
        string commandDisplayPath = Path.Combine(root, "reference", "parity", "commanddisplay.dump.json");
        if (File.Exists(commandDisplayPath)) CompareCommandDisplay(commandDisplayPath);
        string bandProgressPath = Path.Combine(root, "reference", "parity", "bandprogress.dump.json");
        if (File.Exists(bandProgressPath)) CompareBandProgress(bandProgressPath);
        string itemProgressPath = Path.Combine(root, "reference", "parity", "itemprogress.dump.json");
        if (File.Exists(itemProgressPath)) CompareItemProgress(itemProgressPath);

        string loadoutHelpersPath = Path.Combine(root, "reference", "parity", "loadouthelpers.dump.json");
        if (File.Exists(loadoutHelpersPath)) CompareLoadoutHelpers(loadoutHelpersPath);

        string cultivationPath = Path.Combine(root, "reference", "parity", "cultivation.dump.json");
        if (File.Exists(cultivationPath)) CompareCultivation(cultivationPath);

        string lobbyInfoPath = Path.Combine(root, "reference", "parity", "lobbyinfo.dump.json");
        if (File.Exists(lobbyInfoPath)) CompareLobbyInfo(lobbyInfoPath);

        string lobbyExtrasPath = Path.Combine(root, "reference", "parity", "lobbyextras.dump.json");
        if (File.Exists(lobbyExtrasPath)) CompareLobbyExtras(lobbyExtrasPath);

        string artGatesPath = Path.Combine(root, "reference", "parity", "artgates.dump.json");
        if (File.Exists(artGatesPath)) CompareArtGates(artGatesPath);

        string underframePlatesPath = Path.Combine(root, "reference", "parity", "underframeplates.dump.json");
        if (File.Exists(underframePlatesPath)) CompareUnderframePlates(underframePlatesPath);

        string emoteCatalogPath = Path.Combine(root, "reference", "parity", "emotecatalog.dump.json");
        if (File.Exists(emoteCatalogPath)) CompareEmoteCatalog(emoteCatalogPath);

        string guidePath = Path.Combine(root, "reference", "parity", "guide.dump.json");
        if (File.Exists(guidePath)) CompareGuide(guidePath);

        string fieldMountPath = Path.Combine(root, "reference", "parity", "fieldmount.dump.json");
        if (File.Exists(fieldMountPath)) CompareFieldMount(fieldMountPath);

        string fieldMountViewPath = Path.Combine(root, "reference", "parity", "fieldmount-view.dump.json");
        if (File.Exists(fieldMountViewPath)) CompareFieldMountView(fieldMountViewPath);

        string fallbackLayoutPath = Path.Combine(root, "reference", "parity", "fallbacklayout.dump.json");
        if (File.Exists(fallbackLayoutPath)) CompareFallbackLayout(fallbackLayoutPath);

        string fieldWatchPath = Path.Combine(root, "reference", "parity", "fieldwatch.dump.json");
        if (File.Exists(fieldWatchPath)) CompareFieldWatch(fieldWatchPath);

        string fallbackDragPath = Path.Combine(root, "reference", "parity", "fallbackdrag.dump.json");
        if (File.Exists(fallbackDragPath)) CompareFallbackDrag(fallbackDragPath);

        string combatHudPath = Path.Combine(root, "reference", "parity", "combathud.dump.json");
        if (File.Exists(combatHudPath)) CompareCombatHud(combatHudPath);

        string enemyDrawerPath = Path.Combine(root, "reference", "parity", "enemydrawer.dump.json");
        if (File.Exists(enemyDrawerPath)) CompareEnemyDrawer(enemyDrawerPath);

        string emoteViewPath = Path.Combine(root, "reference", "parity", "emoteview.dump.json");
        if (File.Exists(emoteViewPath)) CompareEmoteView(emoteViewPath);

        string roomExtrasPath = Path.Combine(root, "reference", "parity", "roomextras.dump.json");
        if (File.Exists(roomExtrasPath)) CompareRoomExtras(roomExtrasPath);

        string gameActionsPath = Path.Combine(root, "reference", "parity", "gameactions.dump.json");
        if (File.Exists(gameActionsPath)) CompareGameActions(gameActionsPath);

        string setupRerollPath = Path.Combine(root, "reference", "parity", "setupreroll.dump.json");
        if (File.Exists(setupRerollPath)) CompareSetupReroll(setupRerollPath);

        string protocolScenePath = Path.Combine(root, "reference", "parity", "protocolscene.dump.json");
        if (File.Exists(protocolScenePath)) CompareProtocolScene(protocolScenePath);

        string battleMusicPath = Path.Combine(root, "reference", "parity", "battlemusic.dump.json");
        if (File.Exists(battleMusicPath)) CompareBattleMusic(battleMusicPath);

        string skinPickerPath = Path.Combine(root, "reference", "parity", "skinpicker.dump.json");
        if (File.Exists(skinPickerPath)) CompareSkinPicker(skinPickerPath);

        string screenAssistPath = Path.Combine(root, "reference", "parity", "screenassist.dump.json");
        if (File.Exists(screenAssistPath)) CompareScreenAssist(screenAssistPath);

        string screenStatusPath = Path.Combine(root, "reference", "parity", "screenstatus.dump.json");
        if (File.Exists(screenStatusPath)) CompareScreenStatus(screenStatusPath);

        string briefingPath = Path.Combine(root, "reference", "parity", "briefing.dump.json");
        if (File.Exists(briefingPath)) CompareBriefing(briefingPath);

        string recordsLocalPath = Path.Combine(root, "reference", "parity", "recordslocal.dump.json");
        if (File.Exists(recordsLocalPath)) CompareRecordsLocal(recordsLocalPath);

        string gameComponentsPath = Path.Combine(root, "reference", "parity", "gamecomponents.dump.json");
        if (File.Exists(gameComponentsPath)) CompareGameComponents(gameComponentsPath);

        string pluginFrameHostPath = Path.Combine(root, "reference", "parity", "pluginframehost.dump.json");
        if (File.Exists(pluginFrameHostPath)) ComparePluginFrameHost(pluginFrameHostPath);

        string ownershipScreenPath = Path.Combine(root, "reference", "parity", "ownershipscreen.dump.json");
        if (File.Exists(ownershipScreenPath)) CompareOwnershipScreen(ownershipScreenPath);

        string componentsUiPath = Path.Combine(root, "reference", "parity", "componentsui.dump.json");
        if (File.Exists(componentsUiPath)) CompareComponentsUi(componentsUiPath);

        string settingsWritePath = Path.Combine(root, "reference", "parity", "settingswrite.dump.json");
        if (File.Exists(settingsWritePath)) CompareSettingsWrite(settingsWritePath);


        string gameScreenBitsPath = Path.Combine(root, "reference", "parity", "gamescreenbits.dump.json");
        if (File.Exists(gameScreenBitsPath)) CompareGameScreenBits(gameScreenBitsPath);

        string battleRunnerPath = Path.Combine(root, "reference", "parity", "battlerunner.dump.json");
        if (File.Exists(battleRunnerPath)) CompareBattleRunner(battleRunnerPath);

        string loadoutWritesPath = Path.Combine(root, "reference", "parity", "loadoutwrites.dump.json");
        if (File.Exists(loadoutWritesPath)) CompareLoadoutWrites(root, loadoutWritesPath);

        string viewPlanPath = Path.Combine(root, "reference", "parity", "viewplan.dump.json");
        if (File.Exists(viewPlanPath)) CompareViewPlan(viewPlanPath);

        string battleSimLoadPath = Path.Combine(root, "reference", "parity", "battlesimload.dump.json");
        if (File.Exists(battleSimLoadPath)) CompareBattleSimLoad(battleSimLoadPath);

        string uiExtrasPath = Path.Combine(root, "reference", "parity", "uiextras.dump.json");
        if (File.Exists(uiExtrasPath)) CompareUiExtras(uiExtrasPath);

























        string workshopAssetsPath = Path.Combine(root, "reference", "parity", "workshopassets.dump.json");
        if (File.Exists(workshopAssetsPath)) CompareWorkshopAssets(workshopAssetsPath);

        string workshopLoadChecksPath = Path.Combine(root, "reference", "parity", "workshoploadchecks.dump.json");
        if (File.Exists(workshopLoadChecksPath)) CompareWorkshopLoadChecks(workshopLoadChecksPath);

        string workshopDeclarationsPath = Path.Combine(root, "reference", "parity", "workshopdeclarations.dump.json");
        if (File.Exists(workshopDeclarationsPath)) CompareWorkshopDeclarations(workshopDeclarationsPath);

        string workshopTouchedPath = Path.Combine(root, "reference", "parity", "workshoptouched.dump.json");
        if (File.Exists(workshopTouchedPath)) CompareWorkshopTouched(workshopTouchedPath);

        string workshopHooksPath = Path.Combine(root, "reference", "parity", "workshophooks.dump.json");
        if (File.Exists(workshopHooksPath)) CompareWorkshopHooks(workshopHooksPath);

        string serverDataPath = Path.Combine(root, "reference", "parity", "serverdata.dump.json");
        if (File.Exists(serverDataPath)) CompareServerData(serverDataPath);

        string officialBoundsSnapPath = Path.Combine(root, "reference", "parity", "officialboundssnap.dump.json");
        if (File.Exists(officialBoundsSnapPath)) CompareOfficialBoundsSnap(officialBoundsSnapPath);

        string serverDataLoadPath = Path.Combine(root, "reference", "parity", "serverdataload.dump.json");
        if (File.Exists(serverDataLoadPath)) CompareServerDataLoad(serverDataLoadPath);

        string serverDataStorePath = Path.Combine(root, "reference", "parity", "serverdatastore.dump.json");
        if (File.Exists(serverDataStorePath)) CompareServerDataStore(serverDataStorePath);

        string operatorTraitsPath = Path.Combine(root, "reference", "parity", "operatortraits.dump.json");
        if (File.Exists(operatorTraitsPath)) CompareOperatorTraits(operatorTraitsPath);

        string fieldRangePath = Path.Combine(root, "reference", "parity", "fieldrange.dump.json");
        if (File.Exists(fieldRangePath)) CompareFieldRange(fieldRangePath);

        string renderInfoPath = Path.Combine(root, "reference", "parity", "renderinfo.dump.json");
        if (File.Exists(renderInfoPath)) CompareRenderInfo(renderInfoPath);

        string renderAppBitsPath = Path.Combine(root, "reference", "parity", "renderappbits.dump.json");
        if (File.Exists(renderAppBitsPath)) CompareRenderAppBits(renderAppBitsPath);

        string uiComponentsPath = Path.Combine(root, "reference", "parity", "uicomponents.dump.json");
        if (File.Exists(uiComponentsPath)) CompareUiComponents(uiComponentsPath);

        string vfxAvailablePath = Path.Combine(root, "reference", "parity", "vfxavailable.dump.json");
        if (File.Exists(vfxAvailablePath)) CompareVfxAvailable(vfxAvailablePath);

        string forgeShimPath = Path.Combine(root, "reference", "parity", "forgeshim.dump.json");
        if (File.Exists(forgeShimPath)) CompareForgeShim(forgeShimPath);

        string fxFontsPath = Path.Combine(root, "reference", "parity", "fxfonts.dump.json");
        if (File.Exists(fxFontsPath)) CompareFxFonts(fxFontsPath);

        string matchBoardPath = Path.Combine(root, "reference", "parity", "matchboard.dump.json");
        if (File.Exists(matchBoardPath)) CompareMatchBoard(root, matchBoardPath);

        string matchPoolPath = Path.Combine(root, "reference", "parity", "matchpool.dump.json");
        if (File.Exists(matchPoolPath)) CompareMatchPool(root, matchPoolPath);

        string matchSchedulerPath = Path.Combine(root, "reference", "parity", "matchscheduler.dump.json");
        if (File.Exists(matchSchedulerPath)) CompareMatchScheduler(matchSchedulerPath);

        string playerPiecesPath = Path.Combine(root, "reference", "parity", "matchplayerpieces.dump.json");
        if (File.Exists(playerPiecesPath)) CompareMatchPlayerPieces(playerPiecesPath);

        string playerBasicsPath = Path.Combine(root, "reference", "parity", "matchplayerbasics.dump.json");
        if (File.Exists(playerBasicsPath)) CompareMatchPlayerBasics(root, playerBasicsPath);

        string playerAcquirePath = Path.Combine(root, "reference", "parity", "matchplayeracquire.dump.json");
        if (File.Exists(playerAcquirePath)) CompareMatchPlayerAcquire(playerAcquirePath);

        string playerAcquire2Path = Path.Combine(root, "reference", "parity", "matchplayeracquire2.dump.json");
        if (File.Exists(playerAcquire2Path)) CompareMatchPlayerAcquire2(playerAcquire2Path);

        string playerPlacementPath = Path.Combine(root, "reference", "parity", "matchplayerplacement.dump.json");
        if (File.Exists(playerPlacementPath)) CompareMatchPlayerPlacement(playerPlacementPath);

        string playerPrepPath = Path.Combine(root, "reference", "parity", "matchplayerprep.dump.json");
        if (File.Exists(playerPrepPath)) CompareMatchPlayerPrep(playerPrepPath);

        string playerEconomyPath = Path.Combine(root, "reference", "parity", "matchplayereconomy.dump.json");
        if (File.Exists(playerEconomyPath)) CompareMatchPlayerEconomy(playerEconomyPath);

        string playerItemsPath = Path.Combine(root, "reference", "parity", "matchplayeritems.dump.json");
        if (File.Exists(playerItemsPath)) CompareMatchPlayerItems(playerItemsPath);

        string bondsMetaPath = Path.Combine(root, "reference", "parity", "matchbondsmeta.dump.json");
        if (File.Exists(bondsMetaPath)) CompareMatchBondsMeta(bondsMetaPath);

        string playerRoundPath = Path.Combine(root, "reference", "parity", "matchplayerround.dump.json");
        if (File.Exists(playerRoundPath)) CompareMatchPlayerRound(playerRoundPath);

        string playerViewsPath = Path.Combine(root, "reference", "parity", "matchplayerviews.dump.json");
        if (File.Exists(playerViewsPath)) CompareMatchPlayerViews(playerViewsPath);

        string playerDiyPath = Path.Combine(root, "reference", "parity", "matchplayerdiy.dump.json");
        if (File.Exists(playerDiyPath)) CompareMatchPlayerDiy(playerDiyPath, root);

        string matchWavesPath = Path.Combine(root, "reference", "parity", "matchwaves.dump.json");
        if (File.Exists(matchWavesPath)) CompareMatchWaves(matchWavesPath, root);

        string matchUnitePath = Path.Combine(root, "reference", "parity", "matchunite.dump.json");
        if (File.Exists(matchUnitePath)) CompareMatchUnite(matchUnitePath, root);

        string matchResultsPath = Path.Combine(root, "reference", "parity", "matchresults.dump.json");
        if (File.Exists(matchResultsPath)) CompareMatchResults(matchResultsPath, root);

        string matchFinalPath = Path.Combine(root, "reference", "parity", "matchfinal.dump.json");
        if (File.Exists(matchFinalPath)) CompareMatchFinal(matchFinalPath, root);

        string matchEmotesPath = Path.Combine(root, "reference", "parity", "matchbotemotes.json");
        if (File.Exists(matchEmotesPath)) CompareMatchBotEmotes(matchEmotesPath);

        string matchTracePath = Path.Combine(root, "reference", "parity", "matchtesttrace.json");
        if (File.Exists(matchTracePath)) CompareMatchTestTrace(matchTracePath);

        string matchGdPath = Path.Combine(root, "reference", "parity", "matchgamedata.json");
        if (File.Exists(matchGdPath)) CompareMatchGameData(matchGdPath, root);

        string matchChoicesPath = Path.Combine(root, "reference", "parity", "matchchoices.json");
        if (File.Exists(matchChoicesPath)) CompareMatchChoices(matchChoicesPath, root);

        string matchFieldsPath = Path.Combine(root, "reference", "parity", "matchfields.json");
        if (File.Exists(matchFieldsPath)) CompareMatchFields(matchFieldsPath, root);

        string matchDslMetaPath = Path.Combine(root, "reference", "parity", "matchdslmeta.json");
        if (File.Exists(matchDslMetaPath)) CompareMatchDslMeta(matchDslMetaPath, root);

        string matchMetaPackPath = Path.Combine(root, "reference", "parity", "matchmetapack.json");
        if (File.Exists(matchMetaPackPath)) CompareMatchMetaPack(matchMetaPackPath, root);

        string matchInvariantsPath = Path.Combine(root, "reference", "parity", "matchinvariants.json");
        if (File.Exists(matchInvariantsPath)) CompareMatchInvariants(matchInvariantsPath, root);

        string matchOpTraits2Path = Path.Combine(root, "reference", "parity", "matchoperatortraits2.json");
        if (File.Exists(matchOpTraits2Path)) CompareMatchOperatorTraits2(matchOpTraits2Path, root);

        string matchChoicesApplyPath = Path.Combine(root, "reference", "parity", "matchchoicesapply.json");
        if (File.Exists(matchChoicesApplyPath)) CompareMatchChoicesApply(matchChoicesApplyPath, root);

        string matchCorePath = Path.Combine(root, "reference", "parity", "matchcore.json");
        if (File.Exists(matchCorePath)) CompareMatchCore(matchCorePath, root);

        string matchBuiltinPath = Path.Combine(root, "reference", "parity", "matchbuiltinmeta.json");
        if (File.Exists(matchBuiltinPath)) CompareMatchBuiltinMeta(matchBuiltinPath, root);

        string matchOffersPath = Path.Combine(root, "reference", "parity", "matchoffers.json");
        if (File.Exists(matchOffersPath)) CompareMatchOffers(matchOffersPath);

        string matchPausePath = Path.Combine(root, "reference", "parity", "matchpause.json");
        if (File.Exists(matchPausePath)) CompareMatchPause(matchPausePath);


        string matchSetupVotePath = Path.Combine(root, "reference", "parity", "matchsetupvote.json");
        if (File.Exists(matchSetupVotePath)) CompareMatchSetupVote(matchSetupVotePath, root);

        string matchWatchPath = Path.Combine(root, "reference", "parity", "matchwatch.json");
        if (File.Exists(matchWatchPath)) CompareMatchWatch(matchWatchPath);

        string matchViewsPath = Path.Combine(root, "reference", "parity", "matchviews.json");
        if (File.Exists(matchViewsPath)) CompareMatchViews(matchViewsPath);

        string matchViewEnemiesPath = Path.Combine(root, "reference", "parity", "matchviewsenemies.json");
        if (File.Exists(matchViewEnemiesPath)) CompareMatchViewEnemies(matchViewEnemiesPath, root);

        string matchViewPrepPath = Path.Combine(root, "reference", "parity", "matchviewprep.json");
        if (File.Exists(matchViewPrepPath)) CompareMatchViewPrep(matchViewPrepPath, root);

        string matchUniteLeftPath = Path.Combine(root, "reference", "parity", "matchuniteleft.json");
        if (File.Exists(matchUniteLeftPath)) CompareMatchUniteLeft(matchUniteLeftPath);

        string matchInfraRulesPath = Path.Combine(root, "reference", "parity", "matchinfrarules.json");
        if (File.Exists(matchInfraRulesPath)) CompareMatchInfraRules(matchInfraRulesPath, root);

        string matchSpDraftPath = Path.Combine(root, "reference", "parity", "matchspdraft.json");
        if (File.Exists(matchSpDraftPath)) CompareMatchSpDraft(matchSpDraftPath, root);

        string matchCombatPath = Path.Combine(root, "reference", "parity", "matchcombat.dump.json");
        if (File.Exists(matchCombatPath)) CompareMatchCombat(matchCombatPath, root);

        string matchClientCombatPath = Path.Combine(root, "reference", "parity", "matchclientcombat.dump.json");
        if (File.Exists(matchClientCombatPath)) CompareMatchClientCombat(matchClientCombatPath, root);

        string matchPrepPath = Path.Combine(root, "reference", "parity", "matchprep.dump.json");
        if (File.Exists(matchPrepPath)) CompareMatchPrepPhase(matchPrepPath);

        string matchPublicViewPath = Path.Combine(root, "reference", "parity", "matchpublicview.dump.json");
        if (File.Exists(matchPublicViewPath)) CompareMatchPublicView(matchPublicViewPath, root);

        string matchUniteOptsPath = Path.Combine(root, "reference", "parity", "matchuniteopts.dump.json");
        if (File.Exists(matchUniteOptsPath)) CompareMatchUniteOpts(matchUniteOptsPath, root);

        string matchCcSchedPath = Path.Combine(root, "reference", "parity", "matchccsched.dump.json");
        if (File.Exists(matchCcSchedPath)) CompareMatchClientCombatSched(matchCcSchedPath);

        string matchReportsPath = Path.Combine(root, "reference", "parity", "matchreports.dump.json");
        if (File.Exists(matchReportsPath)) CompareMatchReports(matchReportsPath);

        string matchReportsResultPath = Path.Combine(root, "reference", "parity", "matchreportsresult.dump.json");
        if (File.Exists(matchReportsResultPath)) CompareMatchReportsResult(matchReportsResultPath, root);

        string matchCcStopPath = Path.Combine(root, "reference", "parity", "matchccstop.dump.json");
        if (File.Exists(matchCcStopPath)) CompareMatchClientCombatStop(matchCcStopPath);

        string matchBossRoundsPath = Path.Combine(root, "reference", "parity", "matchbossrounds.dump.json");
        if (File.Exists(matchBossRoundsPath)) CompareMatchBossRounds(matchBossRoundsPath, root);

        string matchFieldRunPath = Path.Combine(root, "reference", "parity", "matchfieldrun.dump.json");
        if (File.Exists(matchFieldRunPath)) CompareMatchFieldRun(matchFieldRunPath);

        string matchFieldRunnerPath = Path.Combine(root, "reference", "parity", "matchfieldrunner.dump.json");
        if (File.Exists(matchFieldRunnerPath)) CompareMatchFieldRunner(matchFieldRunnerPath);

        string matchCombatStartPath = Path.Combine(root, "reference", "parity", "matchcombatstart.dump.json");
        if (File.Exists(matchCombatStartPath)) CompareMatchCombatStart(matchCombatStartPath, root);

        string matchCcRunPath = Path.Combine(root, "reference", "parity", "matchccrun.dump.json");
        if (File.Exists(matchCcRunPath)) CompareMatchClientCombatRun(matchCcRunPath);

        string matchCombatClientPath = Path.Combine(root, "reference", "parity", "matchcombatclient.dump.json");
        if (File.Exists(matchCombatClientPath)) CompareMatchCombatClient(matchCombatClientPath, root);

        string matchBossHandoverPath = Path.Combine(root, "reference", "parity", "matchbosshandover.dump.json");
        if (File.Exists(matchBossHandoverPath)) CompareMatchBossHandover(matchBossHandoverPath);

        string matchBossEndPath = Path.Combine(root, "reference", "parity", "matchbossend.dump.json");
        if (File.Exists(matchBossEndPath)) CompareMatchBossEnd(matchBossEndPath);

        string matchBossTickPath = Path.Combine(root, "reference", "parity", "matchbosstick.dump.json");
        if (File.Exists(matchBossTickPath)) CompareMatchBossTick(matchBossTickPath);

        string matchBossFinishPath = Path.Combine(root, "reference", "parity", "matchbossfinish.dump.json");
        if (File.Exists(matchBossFinishPath)) CompareMatchBossFinish(matchBossFinishPath);

        string matchBossStartPath = Path.Combine(root, "reference", "parity", "matchbossstart.dump.json");
        if (File.Exists(matchBossStartPath)) CompareMatchBossStart(matchBossStartPath, root);

        string matchUniteTickPath = Path.Combine(root, "reference", "parity", "matchunittick.dump.json");
        if (File.Exists(matchUniteTickPath)) CompareMatchUniteTick(matchUniteTickPath);

        string matchUniteStartPath = Path.Combine(root, "reference", "parity", "matchunitestart.dump.json");
        if (File.Exists(matchUniteStartPath)) CompareMatchUniteStart(matchUniteStartPath, root);

        string matchPhaseFlowPath = Path.Combine(root, "reference", "parity", "matchphaseflow.dump.json");
        if (File.Exists(matchPhaseFlowPath)) CompareMatchPhaseFlow(matchPhaseFlowPath, root);

        string matchRoundStartPath = Path.Combine(root, "reference", "parity", "matchroundstart.dump.json");
        if (File.Exists(matchRoundStartPath)) CompareMatchRoundStart(matchRoundStartPath, root);

        string matchBandDraftFlowPath = Path.Combine(root, "reference", "parity", "matchbanddraftflow.dump.json");
        if (File.Exists(matchBandDraftFlowPath)) CompareMatchBandDraftFlow(matchBandDraftFlowPath, root);

        string matchSettlePath = Path.Combine(root, "reference", "parity", "matchsettle.dump.json");
        if (File.Exists(matchSettlePath)) CompareMatchSettle(matchSettlePath, root);

        string matchFinishPath = Path.Combine(root, "reference", "parity", "matchfinish.dump.json");
        if (File.Exists(matchFinishPath)) CompareMatchFinish(matchFinishPath, root);

        string matchBotModelPath = Path.Combine(root, "reference", "parity", "matchbotmodel.dump.json");
        if (File.Exists(matchBotModelPath)) CompareMatchBotModel(matchBotModelPath, root);

        string matchBotFieldPath = Path.Combine(root, "reference", "parity", "matchbotfield.dump.json");
        if (File.Exists(matchBotFieldPath)) CompareMatchBotField(matchBotFieldPath, root);

        string matchBotBondPath = Path.Combine(root, "reference", "parity", "matchbotbond.dump.json");
        if (File.Exists(matchBotBondPath)) CompareMatchBotBond(matchBotBondPath, root);

        string matchBotPagerPath = Path.Combine(root, "reference", "parity", "matchbotpager.dump.json");
        if (File.Exists(matchBotPagerPath)) CompareMatchBotPager(matchBotPagerPath, root);

        string aiPlanPath = Path.Combine(root, "reference", "parity", "aiplan.dump.json");
        if (File.Exists(aiPlanPath)) CompareAiPlan(aiPlanPath, root);

        string ioletoPath = Path.Combine(root, "reference", "parity", "botioletapolicy.dump.json");
        if (File.Exists(ioletoPath)) CompareBotIoletaPolicy(ioletoPath, root);

        string formationPath = Path.Combine(root, "reference", "parity", "botformationcandidates.dump.json");
        if (File.Exists(formationPath)) CompareBotFormationCandidates(formationPath);

        string strategiesPath = Path.Combine(root, "reference", "parity", "botstrategies.dump.json");
        if (File.Exists(strategiesPath)) CompareBotStrategies(strategiesPath);

        string stateDeltaPath = Path.Combine(root, "reference", "parity", "statedelta.dump.json");
        if (File.Exists(stateDeltaPath)) CompareStateDelta(stateDeltaPath);

        string showTagsPath = Path.Combine(root, "reference", "parity", "showtags.dump.json");
        if (File.Exists(showTagsPath)) CompareShowTags(showTagsPath, root);

        string itemRulesPath = Path.Combine(root, "reference", "parity", "itemrules.dump.json");
        if (File.Exists(itemRulesPath)) CompareItemRules(itemRulesPath);

        string leaderOpsPath = Path.Combine(root, "reference", "parity", "leaderops.dump.json");
        if (File.Exists(leaderOpsPath)) CompareLeaderOps(leaderOpsPath);

        string matchBotBuyPath = Path.Combine(root, "reference", "parity", "matchbotbuyscore.dump.json");
        if (File.Exists(matchBotBuyPath)) CompareMatchBotBuyScore(matchBotBuyPath, root);

        string matchBotCardPath = Path.Combine(root, "reference", "parity", "matchbotcard.dump.json");
        if (File.Exists(matchBotCardPath)) CompareMatchBotCard(matchBotCardPath, root);

        string matchBotRefreshPath = Path.Combine(root, "reference", "parity", "matchbotrefresh.dump.json");
        if (File.Exists(matchBotRefreshPath)) CompareMatchBotRefresh(matchBotRefreshPath, root);

        string matchBotPlanPath = Path.Combine(root, "reference", "parity", "matchbotplan.dump.json");
        if (File.Exists(matchBotPlanPath)) CompareMatchBotPlan(matchBotPlanPath, root);

        string matchBotValuePath = Path.Combine(root, "reference", "parity", "matchbotvalue.dump.json");
        if (File.Exists(matchBotValuePath)) CompareMatchBotValue(matchBotValuePath, root);

        string matchBotSellPath = Path.Combine(root, "reference", "parity", "matchbotsell.dump.json");
        if (File.Exists(matchBotSellPath)) CompareMatchBotSell(matchBotSellPath, root);

        string matchBotLineupPath = Path.Combine(root, "reference", "parity", "matchbotlineup.dump.json");
        if (File.Exists(matchBotLineupPath)) CompareMatchBotLineup(matchBotLineupPath, root);

        string matchBotJunkPath = Path.Combine(root, "reference", "parity", "matchbotjunk.dump.json");
        if (File.Exists(matchBotJunkPath)) CompareMatchBotJunk(matchBotJunkPath, root);

        string matchBotLevelPath = Path.Combine(root, "reference", "parity", "matchbotlevel.dump.json");
        if (File.Exists(matchBotLevelPath)) CompareMatchBotLevel(matchBotLevelPath, root);

        string matchBotCellPath = Path.Combine(root, "reference", "parity", "matchbotcell.dump.json");
        if (File.Exists(matchBotCellPath)) CompareMatchBotCell(matchBotCellPath, root);

        string matchBotItemPath = Path.Combine(root, "reference", "parity", "matchbotitem.dump.json");
        if (File.Exists(matchBotItemPath)) CompareMatchBotItem(matchBotItemPath, root);

        string matchBotArrangePath = Path.Combine(root, "reference", "parity", "matchbotarrange.dump.json");
        if (File.Exists(matchBotArrangePath)) CompareMatchBotArrange(matchBotArrangePath, root);

        string matchBotBuyLoopPath = Path.Combine(root, "reference", "parity", "matchbotbuy.dump.json");
        if (File.Exists(matchBotBuyLoopPath)) CompareMatchBotBuy(matchBotBuyLoopPath, root);

        string matchBotItemsPath = Path.Combine(root, "reference", "parity", "matchbotitems.dump.json");
        if (File.Exists(matchBotItemsPath)) CompareMatchBotItems(matchBotItemsPath, root);

        string matchBotPrepFlowPath = Path.Combine(root, "reference", "parity", "matchbotprep.dump.json");
        if (File.Exists(matchBotPrepFlowPath)) CompareMatchBotPrepFlow(matchBotPrepFlowPath, root);

        string matchBotRehearsalPath = Path.Combine(root, "reference", "parity", "matchbotrehearsal.dump.json");
        if (File.Exists(matchBotRehearsalPath)) CompareMatchBotRehearsal(matchBotRehearsalPath, root);

        string matchBotRehearsalLimitsPath = Path.Combine(root, "reference", "parity", "matchbotrehearsallimits.dump.json");
        if (File.Exists(matchBotRehearsalLimitsPath)) CompareMatchBotRehearsalLimits(matchBotRehearsalLimitsPath, root);

        string matchBotFaPath = Path.Combine(root, "reference", "parity", "matchbotfa.dump.json");
        if (File.Exists(matchBotFaPath)) CompareMatchBotFa(matchBotFaPath, root);

        string matchBotDevourPath = Path.Combine(root, "reference", "parity", "matchbotdevour.dump.json");
        if (File.Exists(matchBotDevourPath)) CompareMatchBotDevour(matchBotDevourPath);

        string matchBotBodyPath = Path.Combine(root, "reference", "parity", "matchbotbody.dump.json");
        if (File.Exists(matchBotBodyPath)) CompareMatchBotBody(matchBotBodyPath, root);

        string matchBotLeaderPath = Path.Combine(root, "reference", "parity", "matchbotleader.dump.json");
        if (File.Exists(matchBotLeaderPath)) CompareMatchBotLeader(matchBotLeaderPath, root);

        string equipHandPath = Path.Combine(root, "reference", "parity", "equiphand.dump.json");
        if (File.Exists(equipHandPath)) CompareEquipHand(equipHandPath, root);

        string versionsPath = Path.Combine(root, "reference", "parity", "versions.dump.json");
        if (File.Exists(versionsPath)) CompareVersions(versionsPath, root);

        string specVersionPath = Path.Combine(root, "reference", "parity", "specversion.dump.json");
        if (File.Exists(specVersionPath)) CompareSpecVersion(specVersionPath, root);

        string matchPlayerPreviewPath = Path.Combine(root, "reference", "parity", "matchplayerpreview.dump.json");
        if (File.Exists(matchPlayerPreviewPath)) CompareMatchPlayerPreview(matchPlayerPreviewPath, root);

        string matchPreviewContextPath = Path.Combine(root, "reference", "parity", "matchpreviewcontext.dump.json");
        if (File.Exists(matchPreviewContextPath)) CompareMatchPreviewContext(matchPreviewContextPath, root);

        string matchEffectCtxPath = Path.Combine(root, "reference", "parity", "matcheffectctx.dump.json");
        if (File.Exists(matchEffectCtxPath)) CompareMatchEffectCtx(matchEffectCtxPath, root);

        string matchEffectDispatcherPath = Path.Combine(root, "reference", "parity", "matcheffectdispatcher.dump.json");
        if (File.Exists(matchEffectDispatcherPath)) CompareMatchEffectDispatcher(matchEffectDispatcherPath, root);

        string matchEffectHelpersPath = Path.Combine(root, "reference", "parity", "matcheffecthelpers.dump.json");
        if (File.Exists(matchEffectHelpersPath)) CompareMatchEffectHelpers(matchEffectHelpersPath, root);

        string matchBootstrapPath = Path.Combine(root, "reference", "parity", "matchbootstrap.dump.json");
        if (File.Exists(matchBootstrapPath)) CompareMatchBootstrap(matchBootstrapPath, root);

        string matchMessagingPath = Path.Combine(root, "reference", "parity", "matchmessaging.dump.json");
        if (File.Exists(matchMessagingPath)) CompareMatchMessaging(matchMessagingPath, root);

        string matchSessionPath = Path.Combine(root, "reference", "parity", "matchsession.dump.json");
        if (File.Exists(matchSessionPath)) CompareMatchSession(matchSessionPath, root);

        string matchRehearsalPath = Path.Combine(root, "reference", "parity", "matchrehearsal.dump.json");
        if (File.Exists(matchRehearsalPath)) CompareMatchRehearsalDelegate(matchRehearsalPath, root);

        string matchBandDraftPath = Path.Combine(root, "reference", "parity", "matchbanddraft.json");
        if (File.Exists(matchBandDraftPath)) CompareMatchBandDraft(matchBandDraftPath, root);

        string matchIntentsPath = Path.Combine(root, "reference", "parity", "matchintents.json");
        if (File.Exists(matchIntentsPath)) CompareMatchIntents(matchIntentsPath);

        string matchTestCommandsPath = Path.Combine(root, "reference", "parity", "matchtestcommands.json");
        if (File.Exists(matchTestCommandsPath)) CompareMatchTestCommands(matchTestCommandsPath, root);

        string matchPlatformFlowPath = Path.Combine(root, "reference", "parity", "matchplatformflow.json");
        if (File.Exists(matchPlatformFlowPath)) CompareMatchPlatformFlow(matchPlatformFlowPath);

        Console.WriteLine(_fail == 0 ? "PARITY OK" : ("PARITY FAIL " + _fail));
        return _fail == 0 ? 0 : 1;
    }

    // ---- damage.js ----
    sealed class FakeDamageBattle : IDamageBattle
    {
        public double time { get; set; } = 5;
        public string kind { get; set; } = "normal";
        public double bossHitLimit { get; set; } = double.NaN;
        public Rng rng { get; set; } = Rng.Create(1);
        public readonly List<object> events = new List<object>();
        public readonly List<object> fx = new List<object>();
        public readonly List<object> statuses = new List<object>();
        public readonly Dictionary<object, PlayerBattleStats> pp = new Dictionary<object, PlayerBattleStats>();

        public bool HasHook(string name) => false;
        public object Emit(string name, object ctx) { events.Add(new List<object> { "emit", name }); return ctx; }
        public void Ev(params object[] tuple) => events.Add(new List<object>(tuple));
        public void Fx(string name, Dictionary<string, object> payload)
            => fx.Add(new List<object> { name, payload });
        public PlayerBattleStats PP(object playerId)
        {
            if (playerId == null) return null;
            if (!pp.TryGetValue(playerId, out var v)) { v = new PlayerBattleStats(); pp[playerId] = v; }
            return v;
        }
        public Buff AddBuff(Unit u, Buff b) { u.buffs.Add(b); u.MarkDirty(); return b; }
        public void RemoveBuffAt(Unit u, int index) { u.buffs.RemoveAt(index); u.MarkDirty(); }
        public void ApplyStatus(Unit target, string key, StatusOpts opts)
            => statuses.Add(new List<object>
            {
                (double)target.id, key,
                new Dictionary<string, object>
                {
                    ["duration"] = opts?.duration.HasValue == true ? (object)opts.duration.Value : null,
                    ["value"] = opts?.value.HasValue == true ? (object)opts.value.Value : null,
                    ["force"] = opts?.force == true,
                },
            });
        public void Kill(Unit target, Unit source) { target.alive = false; }
        public void SyncBossHp(Unit target) { }
        public void InternalError(string where, Exception e) { }
        public double DealDamage(Unit source, Unit target, DamageInfo dmg) => Damage.DealDamage(this, source, target, dmg);
        public void SkillsOnDamaged(Unit target) => events.Add(new List<object> { "skillDamaged", (double)target.id });
        public void NoteLeaderDamage(Unit credit, double dealt) { }

        public Dictionary<string, object> Record() => new Dictionary<string, object>
        {
            ["events"] = events,
            ["fx"] = fx,
            ["statuses"] = statuses,
            ["pp"] = pp.Select(kv => new List<object>
            {
                kv.Key,
                new Dictionary<string, object>
                {
                    ["damageDealt"] = kv.Value.damageDealt, ["bossDamage"] = kv.Value.bossDamage, ["healingDone"] = kv.Value.healingDone,
                },
            }).Cast<object>().ToList(),
        };
    }

    sealed class FakeBossPool : IBossPool
    {
        public double hp { get; set; }
        public double maxHp => hp;
        public void Damage(object playerId, double amount) { }
    }

    static List<object> DamageBuffList(Unit u) => u.buffs.Select(b => (object)new Dictionary<string, object>
    {
        ["key"] = b.key, ["stacks"] = (double)b.stacks, ["maxStacks"] = (double)b.maxStacks,
        ["duration"] = b.duration, ["timeLeft"] = b.timeLeft,
        ["mods"] = b.mods?.ToDictionary(x => x.Key, x => (object)x.Value),
        ["flags"] = b.flags?.ToDictionary(x => x.Key, x => (object)x.Value),
        ["shield"] = b.shield, ["shieldHits"] = b.shieldHits, ["shieldType"] = b.shieldType,
        ["visible"] = b.visible, ["status"] = b.status,
    }).ToList();

    static Dictionary<string, object> DamageSnap(Unit u) => new Dictionary<string, object>
    {
        ["hp"] = u.hp, ["alive"] = u.alive, ["hpRatio"] = u.hpRatio,
        ["elem"] = u.elem.ToDictionary(x => x.Key, x => (object)x.Value),
        ["buffs"] = DamageBuffList(u),
        ["stats"] = new Dictionary<string, object>
        {
            ["dmg"] = u.stats.dmg, ["taken"] = u.stats.taken, ["heal"] = u.stats.heal, ["elem"] = u.stats.elem,
        },
    };

    static Unit DmgUnit(int id, string side = "ally", string kind = "op", double? hp = null)
    {
        var u = new Unit(new UnitInit
        {
            id = id, side = side, kind = kind,
            def = new Dictionary<string, object>
            {
                ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL",
                ["epResistance"] = 0.0, ["epDamageResistance"] = 0.0,
            },
            defId = "u", name = "U", x = 3, y = 3, dir = "RIGHT",
            baseStats = new Dictionary<string, double>
            {
                ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
                ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1,
            },
        });
        u.deployed = true;
        if (hp.HasValue) u.hp = hp.Value;
        return u;
    }

    static void CompareDamage(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("damage." + what + " got=" + got + " want=" + want); n++; }

        // makeDamageInfo
        var dmgIns = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object>(),
            new Dictionary<string, object> { ["amount"] = 100.0 },
            new Dictionary<string, object> { ["amount"] = "50", ["type"] = "arts" },
            new Dictionary<string, object> { ["amount"] = 10.0, ["type"] = "true", ["canDodge"] = true, ["tags"] = new List<object> { "x" } },
            new Dictionary<string, object> { ["amount"] = 10.0, ["type"] = "element", ["element"] = "burn", ["sourceless"] = true, ["ignoreSleep"] = 1.0 },
            new Dictionary<string, object> { ["amount"] = 10.0, ["type"] = "true" },
            new Dictionary<string, object> { ["amount"] = 10.0, ["type"] = "elemental", ["dodgeMode"] = "ignore" },
            new Dictionary<string, object>
            {
                ["amount"] = 10.0, ["type"] = "arts", ["attackType"] = "ADDITION", ["applyWay"] = "ALL",
                ["isSplash"] = true, ["calculation"] = "resolved",
            },
            new Dictionary<string, object>
            {
                ["amount"] = 10.0, ["ignoreCancelReasons"] = new List<object> { "dodge", "block" },
                ["origin"] = new Dictionary<string, object> { ["src"] = 1.0 }, ["isAttack"] = true,
            },
        };
        int i0 = 0;
        foreach (var el in r.GetProperty("makeDamageInfo").EnumerateArray())
        {
            var d = Damage.MakeDamageInfo(dmgIns[i0++]);
            Eq("makeDamageInfo[" + (i0 - 1) + "]", Canon(DamageInfoDict(d)), el.GetString());
        }
        Eq("periodic", Canon(DamageInfoDict(Damage.PeriodicDamage(60))), r.GetProperty("periodic").GetString());
        var hpLossIns = new object[] { new DamageInfo { tags = new List<string> { "hpLoss" } }, new DamageInfo(), null };
        i0 = 0;
        foreach (var el in r.GetProperty("isHpLoss").EnumerateArray())
            Eq("isHpLoss", Damage.IsHpLoss(hpLossIns[i0++] as DamageInfo).ToString(), el.GetBoolean().ToString());

        // transfer（0.4 transfer.js：reserveTransfer / applyTransfers）
        {
            var ctx = new HpDamageCtx
            {
                amount = 100,
                dmg = Damage.MakeDamageInfo(new Dictionary<string, object> { ["tags"] = new List<object> { "x" } }),
            };
            var calls = new List<object>();
            var rets = new List<object>
            {
                Damage.ReserveTransfer(ctx, 0.4, "a", (amt, tags) => calls.Add(new List<object> { "a", amt, tags.Cast<object>().ToList() })),
                Damage.ReserveTransfer(ctx, 0.3, "b", (amt, tags) => calls.Add(new List<object> { "b", amt, tags.Cast<object>().ToList() })),
                Damage.ReserveTransfer(ctx, 0.5, "a", (amt, tags) => calls.Add(new List<object> { "dup" })),
                Damage.ReserveTransfer(ctx, 0.0, "c", (amt, tags) => calls.Add(new List<object> { "zero" })),
            };
            double before = ctx.amount;
            Damage.ApplyTransfers(new FakeDamageBattle(), ctx);
            var outD = new Dictionary<string, object>
            {
                ["rets"] = rets,
                ["before"] = before,
                ["after"] = ctx.amount,
                ["entries"] = ctx.transfers.Entries.Select(e => (object)new List<object> { e.Amount, e.Tag }).ToList(),
                ["calls"] = calls,
            };
            Eq("transfer", Canon(outD), JE(r.GetProperty("transfer")));
        }

        // mitigate
        var mitIns = new[]
        {
            (1000.0, "phys", new Dictionary<string, object>()),
            (1000.0, "arts", new Dictionary<string, object>()),
            (1000.0, "true", new Dictionary<string, object>()),
            (1000.0, "elemental", new Dictionary<string, object> { ["elementalRes"] = 40.0 }),
            (1000.0, "phys", new Dictionary<string, object> { ["defIgnoreFlat"] = 500.0 }),
            (1000.0, "arts", new Dictionary<string, object> { ["resIgnorePct"] = 0.5 }),
            (10.0, "phys", new Dictionary<string, object> { ["defIgnorePct"] = 1.0 }),
            (1000.0, "elemental", new Dictionary<string, object> { ["elementalRes"] = 100.0 }),
            (1000.0, "elemental", new Dictionary<string, object> { ["elementalRes"] = -5.0 }),
        };
        var tsDummy = new UnitStats { def = 200, res = 30 };
        i0 = 0;
        foreach (var el in r.GetProperty("mitigate").EnumerateArray())
        {
            var (amount, type, ign) = mitIns[i0];
            double v = type == "phys"
                ? DamageOnlyMitigate(amount, type, tsDummy, SimData.Num(SimData.Get(ign, "defIgnorePct"), 0), SimData.Num(SimData.Get(ign, "defIgnoreFlat"), 0), 0, 0, 0)
                : type == "arts"
                    ? DamageOnlyMitigate(amount, type, tsDummy, 0, 0, SimData.Num(SimData.Get(ign, "resIgnorePct"), 0), SimData.Num(SimData.Get(ign, "resIgnoreFlat"), 0), 0)
                    : type == "elemental"
                        ? DamageOnlyMitigate(amount, type, tsDummy, 0, 0, 0, 0, SimData.Num(SimData.Get(ign, "elementalRes"), 0))
                        : Damage.Mitigate(amount, type, tsDummy, 0);
            i0++;
            Eq("mitigate[" + (i0 - 1) + "]", Canon(new Dictionary<string, object>
            {
                ["amount"] = amount, ["type"] = type, ["ign"] = ign, ["v"] = v,
            }), el.GetString());
        }

        // helpers（0.4 helpers.js：applyWay / attackType / dodgeMode / ignores / cancel / hasHp / sleep / liftoff）
        {
            var h = r.GetProperty("helpers");
            DamageInfo DI(Dictionary<string, object> d) => Damage.MakeDamageInfo(d);

            Eq("helpers.applyWay", Canon(new List<object>
            {
                Damage.DamageApplyWay(new DamageInfo()),
                Damage.DamageApplyWay(new DamageInfo { isAttack = true }),
                Damage.DamageApplyWay(new DamageInfo { isProjectile = true }),
                Damage.DamageApplyWay(new DamageInfo { applyWay = "ALL", isAttack = true }),
            }), JE(h.GetProperty("applyWay")));

            Eq("helpers.attackType", Canon(new List<object>
            {
                Damage.DamageAttackType(new DamageInfo()),
                Damage.DamageAttackType(new DamageInfo { isSplash = true }),
                Damage.DamageAttackType(new DamageInfo { tags = new List<string> { "dot" } }),
                Damage.DamageAttackType(new DamageInfo { tags = new List<string> { "necrosis" } }),
                Damage.DamageAttackType(new DamageInfo { attackType = "ADDITION", isSplash = true }),
            }), JE(h.GetProperty("attackType")));

            var dmIns = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>(),
                new Dictionary<string, object> { ["canDodge"] = false },
                new Dictionary<string, object> { ["dodgeMode"] = "uncancellable" },
                new Dictionary<string, object> { ["dodgeMode"] = "ignore" },
                new Dictionary<string, object> { ["ignoreCancelReasons"] = new List<object> { "dodge" } },
                new Dictionary<string, object> { ["canDodge"] = false, ["ignoreCancelReasons"] = new List<object> { "dodge" } },
            };
            Eq("helpers.dodgeMode", Canon(dmIns.Select(d => (object)Damage.DamageDodgeMode(DI(d))).ToList()),
                JE(h.GetProperty("dodgeMode")));

            var igIns = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object>(),
                new Dictionary<string, object> { ["dodgeMode"] = "ignore" },
                new Dictionary<string, object> { ["canDodge"] = false },
                new Dictionary<string, object> { ["ignoreCancelReasons"] = new List<object> { "dodge" } },
                new Dictionary<string, object> { ["ignoreCancelReasons"] = new List<object> { "block" } },
            };
            Eq("helpers.ignores", Canon(igIns.Select(d => (object)new List<object>
            {
                Damage.IgnoresDamageCancellation(DI(d), "dodge"),
                Damage.IgnoresDamageCancellation(DI(d), "block"),
            }).ToList()), JE(h.GetProperty("ignores")));

            List<object> CancelCase(Dictionary<string, object> d, string reason)
            {
                var dmg = DI(d);
                bool ret = Damage.CancelDamage(dmg, reason);
                return new List<object> { ret, dmg.missed ? (object)true : null, dmg.cancel ? (object)true : null };
            }
            var canIns = new List<Dictionary<string, object>>
            {
                new Dictionary<string, object> { ["dodgeMode"] = "uncancellable", ["ignoreCancelReasons"] = new List<object> { "miss" } },
                new Dictionary<string, object>(),
            };
            Eq("helpers.cancel", Canon(canIns.Select(d => (object)new List<object>
            {
                CancelCase(d, "miss"), CancelCase(d, "dodge"), CancelCase(d, "block"),
            }).ToList()), JE(h.GetProperty("cancel")));

            var hpUnits = new object[]
            {
                null,
                DmgUnit(1),
                DmgUnit(1, hp: 0),
                DmgUnit(1, hp: 5),
                new Unit(new UnitInit { id = 9, side = "enemy", kind = "enemy", defId = "u", name = "U" })
                {
                    bossPool = new FakeBossPool(),
                },
            };
            ((Unit)hpUnits[3]).alive = false;
            Eq("helpers.hasHp", Canon(hpUnits.Select(u => (object)Damage.HasHp(u as Unit)).ToList()), JE(h.GetProperty("hasHp")));

            Unit SleepT()
            {
                var u = DmgUnit(1, "enemy", "enemy");
                u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
                {
                    ["key"] = "sl", ["flags"] = new Dictionary<string, object> { ["sleep"] = true },
                }));
                u.MarkDirty();
                return u;
            }
            Unit Src(bool hit)
            {
                var s = DmgUnit(2);
                s.profile = new UnitProfile { hitSleep = hit };
                return s;
            }
            Eq("helpers.sleep", Canon(new List<object>
            {
                Damage.SleepBlocks(SleepT(), Src(false), new DamageInfo()),
                Damage.SleepBlocks(SleepT(), Src(true), new DamageInfo()),
                Damage.SleepBlocks(SleepT(), null, new DamageInfo { ignoreSleep = true }),
                Damage.SleepBlocks(DmgUnit(1), null, new DamageInfo()),
            }), JE(h.GetProperty("sleep")));

            Unit LiftoffT()
            {
                var u = DmgUnit(1, "ally", "op");
                u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
                {
                    ["key"] = "lf", ["flags"] = new Dictionary<string, object> { ["liftoff"] = true },
                }));
                u.MarkDirty();
                return u;
            }
            Unit Ground(string side, bool flying)
            {
                var s = DmgUnit(2);
                s.side = side;
                if (flying)
                {
                    s.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
                    {
                        ["key"] = "fly", ["flags"] = new Dictionary<string, object> { ["levitate"] = true },
                    }));
                    s.MarkDirty();
                }
                return s;
            }
            Eq("helpers.liftoff", Canon(new List<object>
            {
                Damage.LiftoffEvades(LiftoffT(), Ground("enemy", false), new DamageInfo()),
                Damage.LiftoffEvades(LiftoffT(), Ground("ally", false), new DamageInfo()),
                Damage.LiftoffEvades(LiftoffT(), Ground("enemy", true), new DamageInfo()),
                Damage.LiftoffEvades(LiftoffT(), Ground("enemy", false), new DamageInfo { ignoreSelect = true }),
            }), JE(h.GetProperty("liftoff")));
        }

        // calculation（0.4 calculation.js）
        {
            var c = r.GetProperty("calculation");
            var ts = new UnitStats
            {
                def = 200, res = 30, artsAttackAddition = 25, dmgTakenMul = 1.5,
                physTakenMul = 0.8, artsTakenMul = 1.2, elementalTakenMul = 0.9, trueTakenMul = 1.1,
            };
            var ss = new UnitStats
            {
                defIgnorePct = 0.2, defIgnoreFlat = 50, resIgnorePct = 0.1, resIgnoreFlat = 5,
                dmgDealtMul = 1.3, physDealtMul = 0.9, artsDealtMul = 1.4,
            };
            var target = new Unit(new UnitInit
            {
                id = 7, side = "enemy", kind = "enemy", defId = "u", name = "U",
                def = new Dictionary<string, object> { ["id"] = "u", ["epDamageResistance"] = 35.0 },
                baseStats = new Dictionary<string, double>
                {
                    ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
                    ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1,
                },
            });
            var types = new[] { "phys", "arts", "true", "elemental" };
            DamageInfo Probe(string t, string calc = null) => Damage.MakeDamageInfo(new Dictionary<string, object>
            {
                ["amount"] = 1000.0, ["type"] = t, ["mul"] = 1.2,
                ["defIgnorePct"] = 0.1, ["defIgnoreFlat"] = 10.0, ["resIgnorePct"] = 0.05, ["resIgnoreFlat"] = 2.0,
                ["calculation"] = calc,
            });

            Eq("calculation.attackInput", Canon(new List<object>
            {
                Damage.AttackInput(100, "arts", ts),
                Damage.AttackInput(100, "phys", ts),
                Damage.AttackInput(100, "arts", new UnitStats()),
            }), JE(c.GetProperty("attackInput")));
            Eq("calculation.expected", Canon(types.Select(t => (object)Damage.OfficialExpectedAmount(Probe(t), t, ts, target)).ToList()),
                JE(c.GetProperty("expected")));
            Eq("calculation.base", Canon(types.Select(t => (object)Damage.CalculateBaseDamage(Probe(t), t, ts, ss, target)).ToList()),
                JE(c.GetProperty("base")));
            Eq("calculation.baseNoSrc", Canon(types.Select(t => (object)Damage.CalculateBaseDamage(Probe(t), t, ts, null, target)).ToList()),
                JE(c.GetProperty("baseNoSrc")));
            Eq("calculation.baseResolved", Canon(types.Select(t => (object)Damage.CalculateBaseDamage(Probe(t, "resolved"), t, ts, ss, target)).ToList()),
                JE(c.GetProperty("baseResolved")));
            Eq("calculation.estimate", Canon(types.Select(t => (object)Damage.EstimateTargetDamage(500, t, ts)).ToList()),
                JE(c.GetProperty("estimate")));
            Eq("calculation.estimateNeg", Canon(new List<object>
            {
                Damage.EstimateTargetDamage(-5, "phys", ts),
                Damage.EstimateTargetDamage(double.NaN, "phys", ts),
            }), JE(c.GetProperty("estimateNeg")));
        }

        {
            var marks = new[]
            {
                Damage.OfficialDamageMark(100, 50),
                Damage.OfficialDamageMark(149, 100),
                Damage.OfficialDamageMark(150, 100),
                Damage.OfficialDamageMark(0, 0),
                Damage.OfficialDamageMark(double.NaN, 10),
            };
            var markEls = r.GetProperty("mark").EnumerateArray().ToList();
            for (int mi = 0; mi < marks.Length; mi++)
            {
                string exp = markEls[mi].ValueKind == JsonValueKind.Null ? "null" : markEls[mi].GetString();
                Eq("mark[" + mi + "]", marks[mi] ?? "null", exp);
            }
        }

        // cases
        int ci = 0;
        foreach (var c in r.GetProperty("cases").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            switch (name)
            {
                case "phys":
                case "arts":
                case "true":
                case "shield":
                case "fatal":
                case "invuln":
                case "sleep":
                case "hitCount":
                {
                    var b = new FakeDamageBattle();
                    var t = DmgUnit(1, "enemy", "enemy", name == "fatal" ? 50 : (double?)null);
                    if (name == "shield") { t.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "sh", ["shield"] = 100.0 })); t.MarkDirty(); }
                    if (name == "invuln") { t.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "inv", ["flags"] = new Dictionary<string, object> { ["invulnerable"] = true } })); t.MarkDirty(); }
                    if (name == "sleep") { t.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "sl", ["flags"] = new Dictionary<string, object> { ["sleep"] = true } })); t.MarkDirty(); }
                    if (name == "hitCount") { t.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "hc", ["flags"] = new Dictionary<string, object> { ["hitCount"] = true } })); t.MarkDirty(); }
                    var type = name == "arts" ? "arts" : name == "phys" ? "phys" : "true";
                    bool canDodge = name == "phys" || name == "arts";
                    var dmg = Damage.MakeDamageInfo(new Dictionary<string, object>
                    {
                        ["amount"] = 300.0, ["type"] = type, ["canDodge"] = canDodge,
                    });
                    double dealt = Damage.DealDamage(b, DmgUnit(2), t, dmg);
                    Eq(name + ".dealt", dealt.ToString("R", CultureInfo.InvariantCulture), c.GetProperty("dealt").GetDouble().ToString("R", CultureInfo.InvariantCulture));
                    Eq(name + ".snap", Canon(DamageSnap(t)), c.GetProperty("snap").GetString());
                    Eq(name + ".rec", Canon(b.Record()), c.GetProperty("rec").GetString());
                    break;
                }
                default:
                {
                    if (name.StartsWith("elem-", StringComparison.Ordinal))
                    {
                        var parts = name.Split('-');
                        string el = parts[1];
                        string side = parts[2];
                        var b = new FakeDamageBattle();
                        var t = DmgUnit(1, side, side == "ally" ? "op" : "enemy");
                        var dmg = Damage.MakeDamageInfo(new Dictionary<string, object>
                        {
                            ["amount"] = 2000.0, ["type"] = "element", ["element"] = el, ["mul"] = 1.0,
                        });
                        double dealt = Damage.DealDamage(b, DmgUnit(2), t, dmg);
                        Eq(name + ".dealt", dealt.ToString("R", CultureInfo.InvariantCulture), c.GetProperty("dealt").GetDouble().ToString("R", CultureInfo.InvariantCulture));
                        Eq(name + ".snap", Canon(DamageSnap(t)), c.GetProperty("snap").GetString());
                        Eq(name + ".rec", Canon(b.Record()), c.GetProperty("rec").GetString());
                        Eq(name + ".view", Canon(ElementViewList(Damage.ElementView(t, 5))), c.GetProperty("view").GetString());
                    }
                    else if (name == "elemLock")
                    {
                        var b = new FakeDamageBattle();
                        var t = DmgUnit(1, "enemy", "enemy");
                        Damage.DealDamage(b, DmgUnit(2), t, Damage.MakeDamageInfo(new Dictionary<string, object> { ["amount"] = 2000.0, ["type"] = "element", ["element"] = "burn" }));
                        double dealt = Damage.DealDamage(b, DmgUnit(2), t, Damage.MakeDamageInfo(new Dictionary<string, object> { ["amount"] = 2000.0, ["type"] = "element", ["element"] = "burn" }));
                        Eq(name + ".dealt", dealt.ToString("R", CultureInfo.InvariantCulture), c.GetProperty("dealt").GetDouble().ToString("R", CultureInfo.InvariantCulture));
                        Eq(name + ".snap", Canon(DamageSnap(t)), c.GetProperty("snap").GetString());
                        Eq(name + ".rec", Canon(b.Record()), c.GetProperty("rec").GetString());
                        Eq(name + ".view", Canon(ElementViewList(Damage.ElementView(t, 5))), c.GetProperty("view").GetString());
                    }
                    else
                    {
                        var b = new FakeDamageBattle();
                        var src = DmgUnit(2);
                        Unit t;
                        HealOpts opts = null;
                        if (name == "heal") { t = DmgUnit(3, hp: 400); }
                        else if (name == "overheal") { t = DmgUnit(3, hp: 900); opts = new HealOpts { overheal = true }; }
                        else if (name == "noHeal")
                        {
                            t = DmgUnit(3, hp: 400);
                            t.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "nh", ["flags"] = new Dictionary<string, object> { ["noHeal"] = true } }));
                            t.MarkDirty();
                        }
                        else { t = DmgUnit(3, hp: 400); src = t; }
                        double got = Damage.Heal(b, src, t, 300, opts);
                        Eq(name + ".got", got.ToString("R", CultureInfo.InvariantCulture), c.GetProperty("got").GetDouble().ToString("R", CultureInfo.InvariantCulture));
                        Eq(name + ".snap", Canon(DamageSnap(t)), c.GetProperty("snap").GetString());
                        Eq(name + ".rec", Canon(b.Record()), c.GetProperty("rec").GetString());
                    }
                    break;
                }
            }
            ci++;
        }

        Console.WriteLine("damage 对拍 " + n + " 项");
    }

    // ---- targeting.js ----
    static Dictionary<string, object> ObjFlags(params string[] keys)
    {
        var d = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var k in keys) d[k] = true;
        return d;
    }

    static void AddBuffFlags(Unit u, string key, params string[] flags)
    {
        var desc = new Dictionary<string, object> { ["key"] = key };
        if (flags.Length > 0) desc["flags"] = ObjFlags(flags);
        u.buffs.Add(Buffs.MakeBuff(desc));
        u.MarkDirty();
    }

    static Unit TUnit(int id, string side = "enemy", double x = 3, double y = 3, string motion = null,
        Dictionary<string, double> baseOver = null, Dictionary<string, object> def = null, bool isBoss = false,
        int spawnSeq = 0, int aggroSeq = 0, int deploySeq = 0, double? hp = null, UnitProfile profile = null)
    {
        var b = new Dictionary<string, double>
        {
            ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
            ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1,
            ["rangeRadius"] = 0, ["tauntLevel"] = 0,
        };
        if (baseOver != null) foreach (var kv in baseOver) b[kv.Key] = kv.Value;
        var u = new Unit(new UnitInit
        {
            id = id, side = side, kind = side == "ally" ? "op" : "enemy",
            def = def ?? new Dictionary<string, object>
            {
                ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL",
            },
            defId = "u", name = "U", x = x, y = y, dir = "RIGHT", motion = motion, baseStats = b,
        });
        u.deployed = true;
        if (hp.HasValue) u.hp = hp.Value;
        u.isBoss = isBoss;
        u.spawnSeq = spawnSeq;
        u.aggroSeq = aggroSeq;
        u.deploySeq = deploySeq;
        u.profile = profile;
        return u;
    }

    sealed class FakeTargetingBattle : ITargetingBattle
    {
        public Dictionary<int, double> dist;
        public double RemainingDistance(Unit e) => dist.TryGetValue(e.id, out var d) ? d : 0;
    }

    static void CompareTargeting(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("targeting." + what + " got=" + got + " want=" + want); n++; }

        // absoluteRangeKeys
        var absCases = r.GetProperty("abs").EnumerateArray().ToList();
        var absCanon = r.GetProperty("absCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        for (int i = 0; i < absCases.Count; i++)
        {
            var c = absCases[i];
            object grid = c.GetProperty("grid").ValueKind == JsonValueKind.Null ? null : Json.Parse(c.GetProperty("grid").GetRawText());
            double rr = c.GetProperty("r").GetDouble();
            double cc = c.GetProperty("c").GetDouble();
            string dir = c.GetProperty("dir").GetString();
            var extEl = c.GetProperty("extend");
            double extend = extEl.ValueKind == JsonValueKind.String
                ? (extEl.GetString() == "NaN" ? double.NaN : double.PositiveInfinity)
                : extEl.GetDouble();
            var got = Targeting.AbsoluteRangeKeys(grid, rr, cc, dir, extend);
            Eq("abs[" + i + "]", Canon(got.Select(x => (object)(double)x).ToList()), absCanon[i]);
        }

        // tileKeyOf
        var tileCanon = r.GetProperty("tileCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        var tileCases = r.GetProperty("tileKeys").EnumerateArray().ToList();
        for (int i = 0; i < tileCases.Count; i++)
        {
            var u = TUnit(1, "enemy", tileCases[i].GetProperty("x").GetDouble(), tileCases[i].GetProperty("y").GetDouble());
            Eq("tileKeyOf[" + i + "]", Canon((double)Targeting.TileKeyOf(u)), tileCanon[i]);
        }

        Eq("stealthOffKey", Targeting.StealthOffKey("burn"), r.GetProperty("stealthOffKey").GetString());

        // enemyStealthed
        var stealthUnits = new List<Unit>();
        stealthUnits.Add(TUnit(1));
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); AddBuffFlags(e, "f", "reveal"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); e.blockedBy = TUnit(2, "ally"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); AddBuffFlags(e, "stealthOff:s", "stealthOff"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); AddBuffFlags(e, "t", "stealth");
            AddBuffFlags(e, "stealthOff:s", "stealthOff"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "x", "stealthOff"); stealthUnits.Add(e);
        }
        {
            var e = TUnit(1); AddBuffFlags(e, "s", "stealth"); AddBuffFlags(e, "stealthOff:s"); stealthUnits.Add(e);
        }
        var stealthCanon = r.GetProperty("stealthCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        for (int i = 0; i < stealthUnits.Count; i++)
            Eq("enemyStealthed[" + i + "]", Canon(Targeting.EnemyStealthed(stealthUnits[i])), stealthCanon[i]);

        // canTargetEnemy
        var eProfiles = new[]
        {
            (UnitProfile)null,
            new UnitProfile { hitSleep = true },
            new UnitProfile { canHitFly = true },
            new UnitProfile { groundOnly = true },
            new UnitProfile { dollHitsFly = true },
            new UnitProfile { skipEnemy = x => x.id == 1 },
            new UnitProfile { canHitFly = true, groundOnly = true },
        };
        var eCases = new (string name, Action<Unit> setup, Dictionary<string, object> trait)[]
        {
            ("base", _ => { }, null),
            ("dead", u => u.alive = false, null),
            ("hidden", u => u.hidden = true, null),
            ("notDeployed", u => u.deployed = false, null),
            ("untargetable", u => AddBuffFlags(u, "f", "untargetable"), null),
            ("sleep", u => AddBuffFlags(u, "f", "sleep"), null),
            ("stealth", u => AddBuffFlags(u, "s", "stealth"), null),
            ("stealthReveal", u => { AddBuffFlags(u, "s", "stealth"); AddBuffFlags(u, "f", "reveal"); }, null),
            ("fly", u => u.motion = "FLY", null),
            ("flyDoll", u => u.motion = "FLY", new Dictionary<string, object> { ["doll"] = true }),
            ("dollFalse", u => u.motion = "FLY", new Dictionary<string, object> { ["doll"] = false }),
            ("groundFlyFlag", u => AddBuffFlags(u, "f", "float"), null),
        };
        var enemyCanon = r.GetProperty("enemyCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        int ei = 0;
        foreach (var (name, setup, trait) in eCases)
        {
            for (int pi = 0; pi < eProfiles.Length; pi++)
            {
                var e = TUnit(1);
                setup(e);
                var a = TUnit(100, "ally");
                if (trait != null) a.trait = trait;
                Eq("enemy." + name + "/" + pi, Canon(Targeting.CanTargetEnemy(a, e, eProfiles[pi])), enemyCanon[ei++]);
            }
        }

        // canTargetAlly / areaSelectable / auraSelectable / evadesGround
        var aCases = new (string name, Action<Unit> aSetup, Action<Unit> srcSetup, bool hasSrc, bool ranged)[]
        {
            ("base", _ => { }, _ => { }, true, false),
            ("baseRanged", _ => { }, _ => { }, true, true),
            ("dead", u => u.alive = false, _ => { }, true, true),
            ("notDeployed", u => u.deployed = false, _ => { }, true, true),
            ("hidden", u => u.hidden = true, _ => { }, true, true),
            ("device", u => u.kind = "device", _ => { }, true, true),
            ("untargetable", u => AddBuffFlags(u, "f", "untargetable"), _ => { }, true, true),
            ("sleep", u => AddBuffFlags(u, "f", "sleep"), _ => { }, true, true),
            ("stealthRanged", u => AddBuffFlags(u, "f", "stealth"), _ => { }, true, true),
            ("stealthRangedBlocked", u => AddBuffFlags(u, "f", "stealth"), s => s.blockedBy = s.mem["a"] as Unit, true, true),
            ("stealthRangedBlockedFree", u => AddBuffFlags(u, "f", "stealth"), s => { s.blockedBy = s.mem["a"] as Unit; s.profile = new UnitProfile { blockFree = true }; }, true, true),
            ("stealthMelee", u => AddBuffFlags(u, "f", "stealth"), _ => { }, true, false),
            ("camouRanged", u => AddBuffFlags(u, "f", "camou"), _ => { }, true, true),
            ("camouRangedBlocked", u => AddBuffFlags(u, "f", "camou"), s => s.blockedBy = s.mem["a"] as Unit, true, true),
            ("liftoffGround", u => AddBuffFlags(u, "f", "liftoff"), s => s.motion = "GROUND", true, true),
            ("liftoffFlyer", u => AddBuffFlags(u, "f", "liftoff"), s => s.motion = "FLY", true, true),
            ("liftoffFloat", u => AddBuffFlags(u, "f", "liftoff"), s => AddBuffFlags(s, "f", "float"), true, true),
            ("liftoffAllySrc", u => AddBuffFlags(u, "f", "liftoff"), s => s.side = "ally", true, true),
            ("invulnerable", u => AddBuffFlags(u, "f", "invulnerable"), _ => { }, true, true),
            ("nullSrc", u => AddBuffFlags(u, "f", "liftoff"), null, false, true),
        };
        var allyCanon = r.GetProperty("allyCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        for (int i = 0; i < aCases.Length; i++)
        {
            var (name, aSetup, srcSetup, hasSrc, ranged) = aCases[i];
            var a = TUnit(2, "ally");
            aSetup(a);
            Unit src = null;
            if (hasSrc)
            {
                src = TUnit(1);
                src.mem["a"] = a;
                srcSetup(src);
            }
            var got = new List<object>
            {
                hasSrc ? (object)Targeting.CanTargetAlly(src, a, ranged) : null,
                Targeting.AreaSelectable(src, a),
                Targeting.AuraSelectable(src, a),
                Targeting.EvadesGround(src, a),
            };
            Eq("ally." + name, Canon(got), allyCanon[i]);
        }

        // sortEnemyTargets
        var candSpecs = new[]
        {
            new { id = 11, x = 3.0, y = 3.0, fly = false, def = 10.0, hp = 1000.0, atk = 500.0, taunt = 0.0, spawnSeq = 4, dist = 9.0, blocked = true, boss = false, rank = "NORMAL", burst = false, weight = 1.0, rangeRadius = 0.0, applyWay = "MELEE" },
            new { id = 12, x = 3.0, y = 3.0, fly = true, def = 80.0, hp = 300.0, atk = 100.0, taunt = 0.0, spawnSeq = 1, dist = 2.0, blocked = false, boss = false, rank = "ELITE", burst = false, weight = 3.0, rangeRadius = 2.0, applyWay = "RANGED" },
            new { id = 13, x = 3.0, y = 3.0, fly = false, def = 200.0, hp = 150.0, atk = 900.0, taunt = 2.0, spawnSeq = 2, dist = 2.0, blocked = false, boss = true, rank = "BOSS", burst = true, weight = 5.0, rangeRadius = 3.0, applyWay = "RANGED" },
            new { id = 14, x = 3.0, y = 3.0, fly = false, def = 50.0, hp = 1000.0, atk = 50.0, taunt = 0.0, spawnSeq = 3, dist = 0.0, blocked = false, boss = false, rank = "NORMAL", burst = false, weight = 0.0, rangeRadius = 0.0, applyWay = "MELEE" },
            new { id = 15, x = 6.0, y = 3.0, fly = false, def = 0.0, hp = 800.0, atk = 10.0, taunt = 1.0, spawnSeq = 5, dist = 0.0, blocked = false, boss = false, rank = "NORMAL", burst = true, weight = 2.0, rangeRadius = 1.0, applyWay = "RANGED" },
            new { id = 16, x = 3.0, y = 3.0, fly = true, def = 120.0, hp = 1000.0, atk = 200.0, taunt = 0.0, spawnSeq = 2, dist = 1.0, blocked = false, boss = false, rank = "NORMAL", burst = false, weight = 4.0, rangeRadius = 0.0, applyWay = (string)null },
        };
        var attacker = TUnit(100, "ally", 2, 2);
        List<Unit> MkCands()
        {
            var list = new List<Unit>();
            foreach (var s in candSpecs)
            {
                var baseOver = new Dictionary<string, double>
                {
                    ["def"] = s.def, ["atk"] = s.atk, ["massLevel"] = s.weight,
                    ["rangeRadius"] = s.rangeRadius, ["tauntLevel"] = s.taunt,
                };
                var defObj = new Dictionary<string, object>
                {
                    ["id"] = "e" + s.id, ["name"] = "E", ["dmgType"] = "phys", ["rank"] = s.rank,
                };
                if (s.applyWay != null) defObj["applyWay"] = s.applyWay;
                var e = TUnit(s.id, "enemy", s.x, s.y, s.fly ? "FLY" : null, baseOver, defObj, s.boss, s.spawnSeq, 0, 0, s.hp);
                if (s.burst) AddBuffFlags(e, "b", "burstLock");
                if (s.blocked) e.blockedBy = attacker;
                list.Add(e);
            }
            return list;
        }
        var battle = new FakeTargetingBattle { dist = candSpecs.ToDictionary(s => s.id, s => s.dist) };
        var priorities = new[] { "fly", "lowDef", "highDef", "ranged", "lowestHp", "highestHp", "lowestHpRatio", "highestAtk", "boss", "elite", "notBurst", "ground", "heaviest", "nearest", "farthest", null, "", "bogus" };
        var sortCanon = r.GetProperty("sortCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        for (int i = 0; i < priorities.Length; i++)
        {
            var ids = Targeting.SortEnemyTargets(battle, attacker, MkCands(), priorities[i]).Select(e => (object)(double)e.id).ToList();
            Eq("sortEnemy[" + (priorities[i] ?? "null") + "]", Canon(ids), sortCanon[i]);
        }

        // sortAllyTargets / aggroCmp
        var allySpecs = new[]
        {
            new { id = 21, taunt = 0.0, aggroSeq = 3, deploySeq = 3 },
            new { id = 22, taunt = 2.0, aggroSeq = 1, deploySeq = 1 },
            new { id = 23, taunt = 2.0, aggroSeq = 5, deploySeq = 4 },
            new { id = 24, taunt = 0.0, aggroSeq = 0, deploySeq = 2 },
            new { id = 25, taunt = 1.0, aggroSeq = 0, deploySeq = 6 },
        };
        List<Unit> MkAllies()
        {
            var list = new List<Unit>();
            foreach (var s in allySpecs)
                list.Add(TUnit(s.id, "ally", baseOver: new Dictionary<string, double> { ["tauntLevel"] = s.taunt },
                    aggroSeq: s.aggroSeq, deploySeq: s.deploySeq));
            return list;
        }
        var allySortCanon = r.GetProperty("allySortCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        int asIdx = 0;
        foreach (var blockedId in new int?[] { null, 21, 24 })
        {
            foreach (var blockFree in new[] { false, true })
            {
                var enemy = TUnit(1, "enemy", profile: blockFree ? new UnitProfile { blockFree = true } : null);
                var all = MkAllies();
                if (blockedId.HasValue) enemy.blockedBy = all.First(a => a.id == blockedId.Value);
                var ids = Targeting.SortAllyTargets(enemy, all).Select(a => (object)(double)a.id).ToList();
                Eq("sortAlly[" + (blockedId?.ToString() ?? "null") + "/" + blockFree + "]", Canon(ids), allySortCanon[asIdx++]);
            }
        }

        var aggroCanon = r.GetProperty("aggroCanon").EnumerateArray().Select(x => x.GetString()).ToList();
        var allAlly = MkAllies();
        int ai = 0;
        foreach (var a in allAlly)
            foreach (var b in allAlly)
                Eq("aggroCmp[" + a.id + "," + b.id + "]", Canon(Targeting.AggroCmp(a, b)), aggroCanon[ai++]);

        Console.WriteLine("targeting 对拍 " + n + " 项");
    }

    // ---- skills.js ----
    sealed class FakeSkillBattle : ISkillBattle
    {
        public double time { get; set; }
        public List<Unit> enemies = new List<Unit>();
        public List<Unit> allies = new List<Unit>();
        public HashSet<string> hooks = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<Unit> allyTargets = new HashSet<Unit>();
        public HashSet<int> rangeChanged = new HashSet<int>();
        public double? spGainMul, spGainAdd;
        public List<object> events = new List<object>();
        public List<object> buffs = new List<object>();
        public List<object> emitted = new List<object>();

        static int Tile(Unit u) => u.tileR * Constants.COLS + u.tileC;

        public object Safe(Func<object> fn, string label, Unit unit)
        {
            try { return fn(); }
            catch { events.Add(new List<object> { "safeErr", label }); return null; }
        }

        public void Ev(List<object> parts) => events.Add(parts);

        public bool HasHook(string name) => hooks.Contains(name);

        public object Emit(string name, object ctx)
        {
            events.Add(new List<object> { "emit", name });
            var d = ctx as Dictionary<string, object>;
            object amt = d != null && d.TryGetValue("amount", out var a) ? a : null;
            emitted.Add(new List<object> { name, amt });
            if (name == "spGain" && d != null)
            {
                double v = amt is double dv ? dv : 0;
                if (spGainMul.HasValue) v *= spGainMul.Value;
                if (spGainAdd.HasValue) v += spGainAdd.Value;
                d["amount"] = v;
            }
            return ctx;
        }

        public Buff AddBuff(Unit u, Dictionary<string, object> desc)
        {
            object mods = desc.TryGetValue("mods", out var m) ? m : null;
            object flags = desc.TryGetValue("flags", out var fl) ? fl : null;
            object tags = desc.TryGetValue("tags", out var tg) ? tg : null;
            buffs.Add(new List<object> { (double)u.id, desc["key"], mods, flags, tags });
            var b = Buffs.MakeBuff(desc);
            u.buffs.Add(b);
            u.MarkDirty();
            return b;
        }

        public void RemoveBuff(Unit u, string key)
        {
            int i = u.buffs.FindIndex(x => x.key == key);
            if (i >= 0) { u.buffs.RemoveAt(i); u.MarkDirty(); }
            buffs.Add(new List<object> { (double)u.id, "rm", key });
        }

        public void RefreshRange(Unit u) => events.Add(new List<object> { "range", (double)u.id });

        public void After(double delay, Action fn, Unit owner)
            => events.Add(new List<object> { "after", delay, owner != null ? (object)(double)owner.id : null });

        public List<Unit> EnemiesInKeys(IEnumerable<int> keys, Unit attacker, UnitProfile profile)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var e in enemies)
            {
                if (!e.alive || !e.deployed || e.hidden) continue;
                if (!set.Contains(Tile(e))) continue;
                if (!Targeting.CanTargetEnemy(attacker, e, profile)) continue;
                outp.Add(e);
            }
            return outp;
        }

        public bool AnyEnemyInKeys(IEnumerable<int> keys, Unit unit)
        {
            if (keys == null) return false;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            return enemies.Any(e => e.alive && e.deployed && set.Contains(Tile(e)));
        }

        public List<Unit> AllyTargetsInKeys(IEnumerable<int> keys, Unit attacker)
        {
            var outp = new List<Unit>();
            if (allyTargets.Count == 0 || keys == null || allyTargets.Contains(attacker)) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var a in allyTargets)
                if (a.alive && a.deployed && !a.hidden && set.Contains(Tile(a))) outp.Add(a);
            return outp;
        }

        public bool HasAllyTargets => allyTargets.Count > 0;

        public List<Unit> InjuredAlliesInKeys(IEnumerable<int> keys, Unit healer, bool includeElement)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var a in allies)
            {
                if (!a.alive || !a.deployed || a.hidden || a.kind == "device") continue;
                if (!set.Contains(Tile(a))) continue;
                if (a != healer && a.s.flags.TryGetValue("noHeal", out var nh) && nh) continue;
                bool injured = a.hp < a.s.maxHp - 1e-6;
                bool elem = includeElement && a.elem.Values.Sum() > 0;
                if (injured || elem) outp.Add(a);
            }
            outp.Sort((a, b) =>
            {
                int c = a.hpRatio.CompareTo(b.hpRatio);
                return c != 0 ? c : a.deploySeq.CompareTo(b.deploySeq);
            });
            return outp;
        }

        public IEnumerable<Unit> Enemies => enemies;

        public bool RangeChanged(Unit u) => rangeChanged.Contains(u.id);

        public List<Unit> BlockedTargets(Unit u, UnitProfile profile)
            => u.blocking.Where(e => e.alive && Targeting.CanTargetEnemy(u, e, profile)).ToList();

        public Dictionary<string, object> Record() => new Dictionary<string, object>
        {
            ["events"] = events, ["buffs"] = buffs, ["emitted"] = emitted,
        };
    }

    static Unit SUnit(int id, string side = "ally", double x = 3, double y = 3,
        Dictionary<string, double> baseOver = null, UnitProfile profile = null, double? hp = null,
        List<int> rangeKeys = null, int deploySeq = 0)
    {
        var b = new Dictionary<string, double>
        {
            ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
            ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1,
            ["rangeRadius"] = 0, ["tauntLevel"] = 0,
        };
        if (baseOver != null) foreach (var kv in baseOver) b[kv.Key] = kv.Value;
        var u = new Unit(new UnitInit
        {
            id = id, side = side, kind = side == "enemy" ? "enemy" : "op",
            def = new Dictionary<string, object>
            {
                ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL",
            },
            defId = "u", x = x, y = y, dir = "RIGHT", baseStats = b,
        });
        u.deployed = true;
        if (hp.HasValue) u.hp = hp.Value;
        u.profile = profile;
        if (rangeKeys != null)
        {
            u.rangeKeys = rangeKeys;
            u.baseRangeKeys = rangeKeys;
            u.rangeKeySet = new HashSet<int>(rangeKeys);
        }
        u.deploySeq = deploySeq;
        u.MarkDirty();
        return u;
    }

    static string SkState(SkillRuntime sk) => Canon(new Dictionary<string, object>
    {
        ["sp"] = sk.sp, ["charges"] = sk.charges, ["spCost"] = sk.spCost, ["spTotal"] = sk.spTotal,
        ["ready"] = sk.ready, ["active"] = sk.active, ["timeLeft"] = sk.timeLeft,
        ["ammoLeft"] = sk.ammoLeft, ["ammoMax"] = sk.ammoMax, ["pending"] = sk.pending,
        ["activations"] = sk.activations, ["opReadyAt"] = sk.opReadyAt,
        ["nextCastAt"] = sk.nextCastAt, ["rule"] = sk.rule,
    });

    static string SkCtor(SkillRuntime sk) => Canon(new Dictionary<string, object>
    {
        ["id"] = sk.id, ["name"] = sk.name, ["kind"] = sk.kind, ["duration"] = sk.duration, ["ammo"] = sk.ammo,
        ["baseSpCost"] = sk.baseSpCost, ["initSp"] = sk.initSp, ["maxCharges"] = sk.maxCharges, ["spType"] = sk.spType,
        ["rule"] = sk.rule, ["triggerGrid"] = sk.triggerGrid, ["triggerAllies"] = sk.triggerAllies,
        ["triggerEnemies"] = sk.triggerEnemies, ["triggerHpAtMost"] = sk.triggerHpAtMost,
        ["healSkill"] = sk.healSkill, ["manual"] = sk.manual, ["noSkill"] = sk.noSkill,
        ["spCost"] = sk.spCost, ["spTotal"] = sk.spTotal, ["ready"] = sk.ready, ["isTimed"] = sk.isTimed,
        ["allyTargetsOk"] = sk.allyTargetsOk,
    });

    static void CompareSkills(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var checks = r.GetProperty("checks").EnumerateArray().ToList();
        int n = 0;
        void Add(string name, object v)
        {
            string want = checks[n].GetProperty("out").GetString();
            string wantName = checks[n].GetProperty("name").GetString();
            if (wantName != name) Fail("skills.name[" + n + "] got=" + name + " want=" + wantName);
            string got = Canon(v);
            if (got != want) Fail("skills." + name + " got=" + got + " want=" + want);
            n++;
        }
        List<object> L(params object[] xs) => new List<object>(xs);
        Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        Dictionary<string, object> Def1() => new Dictionary<string, object>
        {
            ["id"] = "d", ["name"] = "D", ["duration"] = 5.0, ["spCost"] = 10.0, ["initSp"] = 2.0,
            ["maxCharges"] = 2.0, ["spType"] = "attack", ["skillType"] = "AUTO",
            ["trigger"] = new Dictionary<string, object> { ["rule"] = "SP_FULL" },
        };

        // ---- 1. 构造矩阵 ----
        {
            var u = SUnit(1);
            var def = Def1();
            Add("ctor.null-spec-null-def", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, null)));
            Add("ctor.null-spec-def", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, def, null)));
            Add("ctor.empty-spec-def", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, def, new SkillSpec())));
            Add("ctor.duration", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, def, new SkillSpec
            {
                id = "s1", name = "S1", kind = "duration", duration = "5", spCost = "20", initSp = 1.0,
                charges = 3.0, spType = "hurt", trigger = "search", mods = D("atkFlat", 10.0),
            })));
            Add("ctor.ammo", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, D("duration", 1.0),
                new SkillSpec { kind = "ammo", ammo = 3.7, duration = 8.0 })));
            Add("ctor.passive", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, def, new SkillSpec { kind = "passive", spCost = 5.0 })));
            Add("ctor.toggle", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { kind = "toggle" })));
            Add("ctor.trigger-obj", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec
            {
                trigger = new TriggerSpec
                {
                    rule = "custom_range_2",
                    grid = L(L(0.0, 0.0), L(0.0, 1.0)),
                    allies = true, enemies = true, hpAtMost = 0.5,
                },
            })));
            Add("ctor.always", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { trigger = "always" })));
            Add("ctor.manual-rule", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { trigger = "manual" })));
            Add("ctor.bogus-rule", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { trigger = "bogus" })));
            Add("ctor.heal-profile", SkCtor(new SkillRuntime(new FakeSkillBattle(),
                SUnit(1, profile: new UnitProfile { dmgType = "heal", heal = new HealInfo() }), null, new SkillSpec())));
            Add("ctor.heal-spec", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { heal = true })));
            Add("ctor.ally-targets", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec
            {
                attack = D(), allyTargets = true,
            })));
            Add("ctor.ally-targets-attack", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { attack = D() })));
            Add("ctor.ally-targets-duration", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { kind = "duration" })));
            Add("ctor.ally-targets-passive", SkCtor(new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec
            {
                kind = "passive", attack = D(),
            })));
        }

        // ---- 2. SP ----
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 10.0, initSp = 4.0 });
            Add("sp.init", SkState(sk));
            sk.Reset();
            Add("sp.reset-init", SkState(sk));
            Add("sp.gain-3", L(sk.GainSp(3), SkState(sk)));
            Add("sp.gain-7-charge", L(sk.GainSp(7), SkState(sk)));
            Add("sp.gain-25-cap", L(sk.GainSp(25), SkState(sk)));
            Add("sp.gain-0", L(sk.GainSp(0), SkState(sk)));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 10.0, charges = 3.0 });
            sk.Reset();
            for (int i = 0; i < 2; i++) sk.GainSp(10);
            Add("sp.multi-2", SkState(sk));
            sk.GainSp(10);
            Add("sp.multi-3", SkState(sk));
            sk.GainSp(10);
            Add("sp.multi-full", SkState(sk));
        }
        {
            var u = SUnit(1);
            AddBuffFlags(u, "ns", "noSp");
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 10.0 });
            sk.Reset();
            Add("sp.noSp-flag", L(sk.GainSp(5), SkState(sk)));
            Add("sp.noSp-init-ok", L(sk.GainSp(5, "init", true, true), SkState(sk)));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { hooks = { "spGain" }, spGainMul = 2 };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0 });
            sk.Reset();
            Add("sp.hook-double", L(sk.GainSp(3), SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { hooks = { "spGain" }, spGainAdd = -5 };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0 });
            sk.Reset();
            Add("sp.hook-zero", L(sk.GainSp(3), SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { kind = "duration", spCost = 10.0 });
            sk.Reset(); sk.GainSp(10);
            sk.Activate("manual");
            Add("sp.active-timed-block", L(sk.GainSp(5), SkState(sk)));
            Add("sp.spTotal-active", sk.spTotal);
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 10.0, initSp = 7.0 });
            sk.Reset();
            sk.SetSpTotal(25);
            Add("sp.setSpTotal-25", L(null, SkState(sk)));
            sk.SetSpTotal(double.NaN);
            Add("sp.setSpTotal-nan", L(null, SkState(sk)));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 10.0 });
            sk.Reset(); sk.GainSp(25);
            sk.spCostMul = 2;
            Add("sp.costMul-2", SkState(sk));
            sk.spCostMul = 0;
            Add("sp.costMul-0", SkState(sk));
            sk.spCostMul = -1;
            Add("sp.costMul-neg", L(sk.spCostMul, SkState(sk)));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spCost = 0.0 });
            sk.Reset();
            Add("sp.free", SkState(sk));
            Add("sp.free-gain", L(sk.GainSp(5), SkState(sk)));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spType = "hurt" });
            sk.Reset();
            sk.OnDamaged();
            Add("sp.hurt", SkState(sk));
        }
        {
            var u = SUnit(1);
            var sk = new SkillRuntime(new FakeSkillBattle(), u, null, new SkillSpec { spType = "attack" });
            sk.Reset();
            sk.OnAttackPerformed(new List<Unit>(), false, false);
            Add("sp.attack", SkState(sk));
        }

        // ---- 3. activate / end ----
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0, attack = D("dmgType", "phys") });
            u.skill = sk;
            sk.Reset();
            Add("act.ready", SkState(sk));
            bool ok = sk.Activate("manual");
            Add("act.activate", L(ok, SkState(sk), Canon(sk.AttackOverride()), b.Record()));
            sk.OnAttackPerformed(new List<Unit>(), true, false);
            Add("act.after-attack", L(null, SkState(sk), sk.AttackOverride(), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            bool ok = sk.Activate();
            Add("act.instant-noattack", L(ok, SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { time = 2 };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                kind = "duration", duration = 5.0, spCost = 10.0, initSp = 10.0,
                mods = D("atkFlat", 7.0), flags = D("taunt", true),
            });
            u.skill = sk;
            sk.Reset();
            bool ok = sk.Activate();
            Add("act.duration", L(ok, SkState(sk), sk.AttackOverride(), sk.TargetingOverride(), b.Record()));
            sk.Tick(2);
            Add("act.duration-tick-2", SkState(sk));
            sk.Tick(3);
            Add("act.duration-end", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                kind = "ammo", ammo = 2.0, duration = 5.0, spCost = 10.0, initSp = 10.0,
            });
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            Add("act.ammo-start", SkState(sk));
            sk.AddAmmo(2);
            Add("act.ammo-add", SkState(sk));
            sk.OnAttackPerformed(new List<Unit>(), false, true);
            Add("act.ammo-noammo", SkState(sk));
            sk.OnAttackPerformed(new List<Unit>(), false, false);
            Add("act.ammo-1", SkState(sk));
            sk.OnAttackPerformed(new List<Unit>(), false, false);
            Add("act.ammo-end", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { kind = "toggle", spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            Add("act.toggle", SkState(sk));
            sk.Tick(100);
            Add("act.toggle-tick", SkState(sk));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { time = 1 };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { kind = "passive", duration = 0.0 });
            u.skill = sk;
            sk.Reset();
            Add("act.passive", L(SkState(sk), b.Record(), u.skillAnimUntil));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { kind = "duration", duration = 0.001, spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            sk.Tick(0.0005);
            Add("act.min-duration", SkState(sk));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 0.0 });
            u.skill = sk;
            sk.Reset();
            Add("act.not-ready", L(sk.Activate(), SkState(sk)));
            sk.GainSp(10);
            AddBuffFlags(u, "si", "silence");
            Add("act.silence", L(sk.Activate(), SkState(sk)));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0, attack = D() });
            u.skill = sk;
            sk.Reset();
            Add("act.free", L(sk.Activate("manual", true), SkState(sk)));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { hooks = { "skillStart", "skillEnd" } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0, attack = D() });
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            sk.OnAttackPerformed(new List<Unit>(), true);
            Add("act.hooks", b.Record());
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle { hooks = { "skillEnd" } };
            var spec = new SkillSpec
            {
                kind = "duration", duration = 1.0, spCost = 10.0, initSp = 10.0, mods = D("atkFlat", 3.0),
                onEnd = ctx =>
                {
                    if (ctx.reason == "duration") ctx.skill.Activate("manual", true);
                    return null;
                },
            };
            var sk = new SkillRuntime(b, u, null, spec);
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            sk.Tick(1.5);
            Add("act.end-reactivate", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { kind = "passive" });
            u.skill = sk;
            sk.Reset();
            sk.End("manual");
            Add("act.passive-end-manual", SkState(sk));
            sk.End("death");
            Add("act.passive-end-death", SkState(sk));
        }

        // ---- 4. tick 规则 ----
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.default-about-attack", L(sk.OnAboutToAttack(), SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { trigger = "SP_FULL", spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.sp-full", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { trigger = "SEARCH", spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.search", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var e = SUnit(10, "enemy", 5, 3);
            AddBuffFlags(e, "u", "untargetable");
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                trigger = new TriggerSpec { rule = "SKILL_RANGE", grid = L(L(0.0, 0.0), L(0.0, 1.0), L(0.0, 2.0)) },
                spCost = 10.0, initSp = 10.0,
            });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.skill-range", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                trigger = new TriggerSpec { rule = "CUSTOM_RANGE", grid = L(L(0.0, 0.0), L(0.0, 1.0), L(0.0, 2.0)) },
                spCost = 10.0, initSp = 10.0,
            });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.custom-range", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var e = SUnit(10, "enemy", 8, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { trigger = "GDGLOW_SKILL_2", spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.gdglow", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 },
                baseOver: new Dictionary<string, double> { ["rangeRadius"] = 1 });
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
            {
                ["key"] = "re", ["mods"] = D("rangeExtend", 1.0), ["persist"] = true,
                ["duration"] = double.PositiveInfinity,
            }));
            u.MarkDirty();
            var e = SUnit(10, "enemy", 6, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                trigger = new TriggerSpec { rule = "ACTIVE_RANGE", grid = L(L(0.0, 0.0), L(0.0, 1.0), L(0.0, 2.0)) },
                spCost = 10.0, initSp = 10.0,
            });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.active-range", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 3 });
            var a = SUnit(20, hp: 400, deploySeq: 1);
            var b = new FakeSkillBattle { allies = { a } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                trigger = new TriggerSpec { rule = "SKILL_RANGE", grid = L(L(0.0, 0.0)), allies = true },
                spCost = 10.0, initSp = 10.0,
            });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.trigger-allies", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var e = SUnit(10, "enemy", 5, 3);
            u.blocking.Add(e);
            e.blockedBy = u;
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            Add("tick.blocked", L(sk.OnAboutToAttack(), SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, profile: new UnitProfile { noAttack = true }, rangeKeys: new List<int> { 3 * Constants.COLS + 3 });
            var e = SUnit(10, "enemy", 3, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Tick(0.1);
            Add("tick.noAttack-default", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 3 });
            var a = SUnit(20, hp: 500, deploySeq: 1);
            var b = new FakeSkillBattle { allies = { a } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec
            {
                spCost = 10.0, initSp = 10.0, trigger = new TriggerSpec { allies = true }, attack = D(),
            });
            u.skill = sk;
            sk.Reset();
            Add("tick.ally-hp-at-most", L(sk.OnAboutToAttack(), SkState(sk), b.Record()));
            a.hp = 1000;
            sk.pending = true;
            b.time = 0.05;
            sk.Tick(0.1);
            Add("tick.ally-withdrawn", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0, attack = D() });
            u.skill = sk;
            sk.Reset();
            Add("tick.op-cooling-first", L(sk.OnAboutToAttack(), SkState(sk)));
            sk.pending = false;
            b.time = 1;
            Add("tick.op-cooling-second", L(sk.OnAboutToAttack(), SkState(sk)));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 3 });
            var e = SUnit(10, "enemy", 3, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { trigger = "TAKE_DAMAGE", spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.OnDamaged();
            Add("tick.take-damage", L(SkState(sk), b.Record()));
        }

        // ---- 5. 内容触发范围 ----
        {
            var u = SUnit(1, profile: new UnitProfile { noAttack = true });
            var e = SUnit(10, "enemy", 8, 8);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.AddTriggerRange((bb, uu) => L(new List<int> { 8 * Constants.COLS + 8 }));
            sk.Tick(0.1);
            Add("range.extra-keys", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var e = SUnit(10, "enemy", 8, 8);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.AddTriggerRange((bb, uu) => L(new List<int> { 8 * Constants.COLS + 8 }), true);
            sk.Tick(0.1);
            Add("range.attack-only-tick", SkState(sk));
            Add("range.attack-only-about", L(sk.OnAboutToAttack(), SkState(sk)));
        }
        {
            var u = SUnit(1, profile: new UnitProfile { noAttack = true });
            var ally = SUnit(30, x: 8, y: 3, rangeKeys: new List<int> { 3 * Constants.COLS + 8 });
            var e = SUnit(10, "enemy", 8, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.AddTriggerRange((bb, uu) => L(ally));
            sk.Tick(0.1);
            Add("range.ally-unit", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, profile: new UnitProfile { noAttack = true });
            var e = SUnit(10, "enemy", 8, 8);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            var off = sk.AddTriggerRange((bb, uu) => L(new TriggerRangeEntry
            {
                keys = new List<int> { 8 * Constants.COLS + 8 },
                profile = new UnitProfile { canHitFly = true },
            }));
            sk.Tick(0.1);
            Add("range.entry-profile", L(SkState(sk), b.Record()));
            off();
            Add("range.unregister", (double)sk.triggerRanges.Count);
            sk.Tick(0.1);
            Add("range.after-unregister", SkState(sk));
        }
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var dev = SUnit(40, x: 5, y: 3);
            var b = new FakeSkillBattle { allyTargets = { dev } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0, attack = D() });
            u.skill = sk;
            sk.Reset();
            Add("target.ally-device", L(sk.OnAboutToAttack(), SkState(sk), b.Record()));
            Add("target.allyTargetsOk", sk.allyTargetsOk);
        }

        // ---- 6. setTrigger / 辅助 ----
        {
            var u = SUnit(1, rangeKeys: new List<int> { 3 * Constants.COLS + 5 });
            var e = SUnit(10, "enemy", 5, 3);
            var b = new FakeSkillBattle { enemies = { e } };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.SetTrigger("search");
            Add("misc.setTrigger", L(sk.rule, sk.triggerGrid));
            sk.Tick(0.1);
            Add("misc.setTrigger-tick", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1);
            var b = new FakeSkillBattle();
            var sk = new SkillRuntime(b, u, null, new SkillSpec { spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.AddCharge(5);
            Add("misc.addCharge", SkState(sk));
            sk.AddAmmo(3);
            Add("misc.addAmmo-inactive", SkState(sk));
            sk.Extend(5);
            Add("misc.extend-inactive", SkState(sk));
            sk.Stop();
            Add("misc.stop", L(SkState(sk), b.Record()));
        }
        {
            var u = SUnit(1, hp: 500);
            var b = new FakeSkillBattle { time = 2 };
            var sk = new SkillRuntime(b, u, null, new SkillSpec { kind = "duration", duration = 5.0, spCost = 10.0, initSp = 10.0 });
            u.skill = sk;
            sk.Reset();
            sk.Activate();
            sk.Extend(3);
            Add("misc.extend-active", SkState(sk));
        }

        Console.WriteLine("skills 对拍 " + n + " 项");
    }

    // ---- ai.js ----
    sealed class FakeAiBattle : IAiBattle, ITargetingBattle
    {
        public double time { get; set; }
        public Grid grid { get; set; }
        public List<Unit> allyUnits { get; set; } = new List<Unit>();
        public List<Unit> enemies { get; set; } = new List<Unit>();
        public HashSet<string> hooks = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<Unit> allyTargets = new HashSet<Unit>();
        public Dictionary<int, double> dist = new Dictionary<int, double>();
        public bool beforeAttackCancel, palsyKeep;
        public List<object> ev = new List<object>();
        public List<object> proj = new List<object>();
        public List<object> status = new List<object>();
        public List<object> heals = new List<object>();
        public List<object> dmg = new List<object>();
        public List<object> fx = new List<object>();
        public Dictionary<int, List<Unit>> _attackCommit;
        double _fearSeq, _attackSeq;

        static int Tile(Unit u) => u.tileR * Constants.COLS + u.tileC;
        static bool Alive(Unit u) => u != null && u.alive && u.deployed && !u.hidden;

        public double Rng() => 0;
        public bool HasHook(string name) => hooks.Contains(name);

        public object Emit(string name, object ctx)
        {
            ev.Add(new List<object> { "emit", name });
            if (name == "beforeAttack" && ctx is BeforeAttackCtx bc && beforeAttackCancel) bc.targets = new List<Unit>();
            if (name == "palsyTrigger" && ctx is Dictionary<string, object> d && palsyKeep) d["keep"] = true;
            return ctx;
        }

        public void Ev(List<object> parts) => ev.Add(parts);

        public object Safe(Func<object> fn, string label, Unit unit)
        {
            try { return fn(); }
            catch { ev.Add(new List<object> { "safeErr", label }); return null; }
        }

        public void Fx(string name, Dictionary<string, object> payload)
            => fx.Add(new List<object> { name, payload });

        /// <summary>ai 对拍不跑调度器：只登记一次到期时间（professions 的 afterHit 余震在 ai dump 里不触发）。</summary>
        public Sched After(double seconds, Action fn)
        {
            var s = new Sched { due = time + seconds };
            after.Add(new List<object> { seconds });
            return s;
        }

        public List<object> after = new List<object>();

        public double DealDamage(Unit source, Unit target, DamageInfo d)
        {
            dmg.Add(new List<object>
            {
                (double)source.id, (double)target.id, d.amount, d.type, d.isAttack, d.isSplash,
                d.mul, d.tags.Cast<object>().ToList(), d.attackId,
            });
            target.hp -= d.amount;
            return d.amount;
        }

        public double Heal(Unit source, Unit target, double amount)
        {
            heals.Add(new List<object> { (double)source.id, (double)target.id, amount });
            target.hp = Math.Min(target.s.maxHp, target.hp + amount);
            return amount;
        }

        public void ApplyStatus(Unit target, string key, StatusOpts opts)
            => status.Add(new List<object> { (double)target.id, key, opts?.duration });

        public void RemoveBuff(Unit target, Buff buff)
        {
            int i = target.buffs.IndexOf(buff);
            if (i >= 0) target.buffs.RemoveAt(i);
            ev.Add(new List<object> { "rmBuff", (double)target.id, buff.key });
        }

        public List<Unit> InjuredAlliesInKeys(IEnumerable<int> keys, Unit healer, bool inc)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var a in allyUnits)
            {
                if (!Alive(a) || a.kind == "device") continue;
                if (!set.Contains(Tile(a))) continue;
                if (a != healer && a.s.flags.TryGetValue("noHeal", out var nh) && nh) continue;
                bool injured = a.hp < a.s.maxHp - 1e-6;
                bool elem = inc && a.elem.Values.Sum() > 0;
                if (injured || elem) outp.Add(a);
            }
            outp.Sort((x, y) =>
            {
                int c = x.hpRatio.CompareTo(y.hpRatio);
                return c != 0 ? c : x.deploySeq.CompareTo(y.deploySeq);
            });
            return outp;
        }

        public List<Unit> EnemiesInKeys(IEnumerable<int> keys, Unit attacker, UnitProfile profile)
        {
            var outp = new List<Unit>();
            if (keys == null) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var e in enemies)
            {
                if (!Alive(e)) continue;
                if (!set.Contains(Tile(e))) continue;
                if (!Targeting.CanTargetEnemy(attacker, e, profile)) continue;
                outp.Add(e);
            }
            return outp;
        }

        public List<Unit> BlockedTargets(Unit u, UnitProfile profile)
            => u.blocking.Where(e => e.alive && Targeting.CanTargetEnemy(u, e, profile)).ToList();

        public List<Unit> AllyTargetsInKeys(IEnumerable<int> keys, Unit attacker)
        {
            var outp = new List<Unit>();
            if (allyTargets.Count == 0 || keys == null) return outp;
            var set = keys as HashSet<int> ?? new HashSet<int>(keys);
            foreach (var a in allyTargets) if (Alive(a) && set.Contains(Tile(a))) outp.Add(a);
            return outp;
        }

        public bool HasAllyTargets => allyTargets.Count > 0;

        public List<Unit> FoesInRadius(double x, double y, double r, bool aliveOnly)
            => enemies.Where(e => Alive(e) && DetMath.Hypot(e.x - x, e.y - y) <= r + 0.1 + 1e-9).ToList();

        public List<Unit> EnemiesInRadius(double x, double y, double r)
            => enemies.Where(e => Alive(e) && DetMath.Hypot(e.x - x, e.y - y) <= r + 1e-9).ToList();

        public List<Unit> AlliesInRadius(double x, double y, double r)
            => allyUnits.Where(a => Alive(a) && DetMath.Hypot(a.x - x, a.y - y) <= r + 0.25 + 1e-9).ToList();

        public bool IsAllyTarget(Unit u) => allyTargets.Contains(u);
        public bool CheckBlock(Unit e) => false;
        public void Unblock(Unit e) { }
        public void SetHidden(Unit e, bool hidden) => e.hidden = hidden;
        public void CutAttackStand(Unit e) { }
        public void StealthSwitch(Unit e) { }
        public void Leak(Unit e) { }
        public void RefreshRange(Unit u) { }
        public bool RangeChanged(Unit u) => false;

        public Projectile AddProjectile(Projectile p)
        {
            proj.Add(new Dictionary<string, object>
            {
                ["visual"] = p.visual, ["speed"] = p.speed,
                ["target"] = p.target != null ? (object)(double)p.target.id : null,
                ["from"] = p.fromUnit != null ? (object)(double)p.fromUnit.id : "pt",
                ["source"] = p.source != null ? (object)(double)p.source.id : null,
            });
            p.onHit?.Invoke(new ProjectileHit { target = p.target, x = p.target?.x ?? 0, y = p.target?.y ?? 0 });
            return p;
        }

        public double NextAttackSeq() => ++_attackSeq;
        public Dictionary<int, List<Unit>> attackCommit { get => _attackCommit; set => _attackCommit = value; }
        public double fearSeq { get => _fearSeq; set => _fearSeq = value; }
        public double RemainingDistance(Unit e) => dist.TryGetValue(e.id, out var d) ? d : 0;
        public Dictionary<string, object> Record() => new Dictionary<string, object>
        {
            ["ev"] = ev, ["proj"] = proj, ["status"] = status, ["heals"] = heals, ["dmg"] = dmg, ["fx"] = fx,
        };
    }

    static Unit AUnit(int id, string side = "ally", double x = 3, double y = 3,
        Dictionary<string, double> baseOver = null, Dictionary<string, object> def = null, UnitProfile profile = null,
        double? hp = null, List<int> rangeKeys = null, int spawnSeq = 0, int deploySeq = 0, int aggroSeq = 0,
        List<Unit> blocking = null)
    {
        var b = new Dictionary<string, double>
        {
            ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
            ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1,
            ["rangeRadius"] = 0, ["tauntLevel"] = 0,
        };
        if (baseOver != null) foreach (var kv in baseOver) b[kv.Key] = kv.Value;
        var d = def ?? new Dictionary<string, object>
        {
            ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL",
        };
        var u = new Unit(new UnitInit
        {
            id = id, side = side, kind = side == "enemy" ? "enemy" : "op", def = d, defId = "u",
            x = x, y = y, dir = "RIGHT", baseStats = b,
        });
        u.deployed = true;
        if (hp.HasValue) u.hp = hp.Value;
        u.profile = profile;
        if (rangeKeys != null)
        {
            u.rangeKeys = rangeKeys;
            u.baseRangeKeys = rangeKeys;
            u.rangeKeySet = new HashSet<int>(rangeKeys);
        }
        u.spawnSeq = spawnSeq;
        u.deploySeq = deploySeq;
        u.aggroSeq = aggroSeq;
        if (blocking != null) foreach (var e in blocking) { u.blocking.Add(e); e.blockedBy = u; }
        u.MarkDirty();
        return u;
    }

    static Dictionary<string, object> ProfSnap(UnitProfile p)
    {
        Dictionary<string, object> heal = null;
        if (p?.heal != null)
        {
            var h = p.heal;
            heal = new Dictionary<string, object>
            {
                ["mode"] = h.mode,
                ["count"] = h.count.HasValue ? (object)h.count.Value : null,
                ["falloff"] = h.falloff.HasValue ? (object)h.falloff.Value : null,
                ["hpAtMost"] = h.hpAtMost.HasValue ? (object)h.hpAtMost.Value : null,
                ["elementHealRatio"] = h.elementHealRatio != 0 ? (object)h.elementHealRatio : null,
                ["farMul"] = h.farMul.HasValue ? (object)h.farMul.Value : null,
                ["nearDist"] = h.nearDist.HasValue ? (object)h.nearDist.Value : null,
            };
        }
        return new Dictionary<string, object>
        {
            ["isSkill"] = p?.isSkill ?? false,
            ["dmgType"] = p?.dmgType,
            ["atkScale"] = p?.atkScale.HasValue == true ? (object)p.atkScale.Value : null,
            ["heal"] = heal,
            ["splashRadius"] = p?.splashRadius ?? 0,
            ["splashScale"] = p?.splashScale ?? 1,
            ["hits"] = p?.hits ?? 1,
            ["hitDmgMul"] = p?.hitDmgMul ?? 0,
            ["maxTargets"] = p?.maxTargets ?? 0,
            ["priority"] = p?.priority,
            ["allInRange"] = p?.allInRange ?? false,
            ["canHitFly"] = p?.canHitFly ?? false,
            ["groundOnly"] = p?.groundOnly ?? false,
            ["skillDmgMul"] = p != null ? p.skillDmgMul : 1,
            ["tags"] = p?.tags?.Select(x => (object)x).ToList(),
            ["attack"] = p?.attack,
            ["projectile"] = p?.projectile,
            ["noAttack"] = p?.noAttack ?? false,
            ["fortress"] = p?.fortress ?? false,
            ["melee"] = p?.melee.HasValue == true ? (object)p.melee.Value : null,
            ["blockFree"] = p?.blockFree ?? false,
        };
    }

    static Dictionary<string, object> LegSnap(Leg l)
    {
        var d = new Dictionary<string, object> { ["t"] = l.t };
        if (l.t == "move" || l.t == "appear") { d["r"] = (double)l.r; d["c"] = (double)l.c; }
        if (l.t == "wait") d["time"] = l.time;
        if (l.final) d["final"] = true;
        return d;
    }

    static void CompareAi(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var checks = r.GetProperty("checks").EnumerateArray().ToList();
        int n = 0;
        void Add(string name, object v)
        {
            string want = checks[n].GetProperty("out").GetString();
            string wantName = checks[n].GetProperty("name").GetString();
            if (wantName != name) Fail("ai.name[" + n + "] got=" + name + " want=" + wantName);
            string got = Canon(v);
            if (got != want) Fail("ai." + name + " got=" + got + " want=" + want);
            n++;
        }
        List<object> L(params object[] xs) => new List<object>(xs);
        Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        Dictionary<string, object> Def(params object[] kv)
        {
            var d = new Dictionary<string, object>
            {
                ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL",
            };
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
        Dictionary<string, double> Base(params object[] kv)
        {
            var d = new Dictionary<string, double>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = Convert.ToDouble(kv[i + 1], System.Globalization.CultureInfo.InvariantCulture);
            return d;
        }

        // ---- 1. attackCountdown ----
        var cdNames = new[] { "1/0.5", "0.03333333333333333/0.03333333333333333", "0.5/1", "0/1", "1e-10/1e-9", "3/0.3333333333333333" };
        var cdVals = new[] { (1.0, 0.5), (1.0 / 30, 1.0 / 30), (0.5, 1.0), (0.0, 1.0), (1e-10, 1e-9), (3.0, 1.0 / 3) };
        for (int i = 0; i < cdVals.Length; i++)
            Add("countdown." + cdNames[i], Ai.AttackCountdown(cdVals[i].Item1, cdVals[i].Item2));

        // ---- 2. compileRoute ----
        {
            var route = D(
                "checkpoints", L(
                    D("type", "MOVE", "pos", L(3.0, 4.0)),
                    D("type", "WAIT", "time", 2.5),
                    D("type", "WAIT"),
                    D("type", "DISAPPEAR"),
                    D("type", "APPEAR", "pos", L(9.0, 9.0)),
                    D("type", "MOVE", "pos", L(-1.0, 30.0))),
                "end", L(10.0, 4.0));
            Add("route.plain", Ai.CompileRoute(route).Select(x => (object)LegSnap(x)).ToList());
            Add("route.rect", Ai.CompileRoute(route, (2, 8, 1, 12)).Select(x => (object)LegSnap(x)).ToList());
            Add("route.empty", Ai.CompileRoute(new Dictionary<string, object>()).Select(x => (object)LegSnap(x)).ToList());
        }

        // ---- 3. attackStand / windup ----
        {
            var cases = new[]
            {
                new { def = Def("attackAnim", D("dur", 1.2, "hit", 0.4)), baseOver = Base("bat", 1.0, "aspd", 100.0) },
                new { def = Def("attackAnim", D("dur", 1.0)), baseOver = Base("bat", 1.0, "aspd", 100.0) },
                new { def = Def(), baseOver = Base("bat", 1.0, "aspd", 100.0) },
                new { def = Def("attackMoves", true, "attackAnim", D("dur", 1.0, "hit", 0.2)), baseOver = Base("bat", 1.0, "aspd", 100.0) },
                new { def = Def("attackAnim", D("dur", 1.0, "hit", 0.5)), baseOver = Base("bat", 2.0, "aspd", 100.0) },
                new { def = Def("attackAnim", D("dur", 1.0, "hit", 9.0)), baseOver = Base("bat", 1.0, "aspd", 100.0) },
            };
            for (int i = 0; i < cases.Length; i++)
            {
                var e = AUnit(i + 1, "enemy", baseOver: cases[i].baseOver, def: cases[i].def);
                var st = Ai.AttackStand(e);
                Add("stand." + i, new Dictionary<string, object> { ["wind"] = st.wind, ["rest"] = st.rest });
                Add("windup." + i, Ai.AttackWindup(e));
            }
            var e2 = AUnit(99, "enemy", def: Def("attackAnim", D("dur", 1.0, "hit", 0.5)), profile: new UnitProfile { attackMoves = true });
            var st2 = Ai.AttackStand(e2);
            Add("stand.profile-moves", new Dictionary<string, object> { ["wind"] = st2.wind, ["rest"] = st2.rest });
        }

        // ---- 4. effectiveProfile ----
        {
            var b = new FakeSkillBattle();
            var spec = new SkillSpec
            {
                kind = "instant", spCost = 10.0, initSp = 10.0,
                attack = D(
                    "dmgType", "arts", "atkScale", 2.0, "splashRadius", 1.5, "dmgMul", 3.0, "hits", 2.0,
                    "maxTargets", 2.0, "tags", L("x"),
                    "onHit", (Func<SkillHitCtx, object>)(c => 1.0),
                    "onEachHit", (Func<SkillHitCtx, object>)(c => 2.0)),
                targeting = new TargetingSpec
                {
                    maxTargets = 3.0, priority = "fly", allInRange = true, canHitFly = true,
                    rangeGrid = L(L(0.0, 0.0)),
                },
            };
            var u = AUnit(1, profile: new UnitProfile { dmgType = "phys", atkScale = 1.0 });
            var sk = new SkillRuntime(b, u, null, spec);
            u.skill = sk;
            sk.Reset();
            Add("prof.base", ProfSnap(Ai.EffectiveProfile(u)));
            sk.Activate();
            Add("prof.override", ProfSnap(Ai.EffectiveProfile(u)));
            Add("prof.isSkill", Ai.EffectiveProfile(u).isSkill);
            Add("prof.has-onHit", Ai.EffectiveProfile(u).skillOnHit != null ? "function" : "undefined");
            Add("prof.has-onEachHit", Ai.EffectiveProfile(u).skillOnEachHit != null ? "function" : "undefined");
            var u2 = AUnit(2, profile: new UnitProfile { dmgType = "phys" });
            var sk2 = new SkillRuntime(b, u2, null, new SkillSpec { kind = "instant", spCost = 10.0, initSp = 10.0, attack = D("dmgType", "heal") });
            u2.skill = sk2;
            sk2.Reset(); sk2.Activate();
            Add("prof.heal-override", ProfSnap(Ai.EffectiveProfile(u2)));
            var u3 = AUnit(3, profile: new UnitProfile { dmgType = "heal", heal = new HealInfo { mode = "multi" } });
            var sk3 = new SkillRuntime(b, u3, null, new SkillSpec { kind = "instant", spCost = 10.0, initSp = 10.0, attack = D("dmgType", "arts") });
            u3.skill = sk3;
            sk3.Reset(); sk3.Activate();
            Add("prof.heal-cleared", ProfSnap(Ai.EffectiveProfile(u3)));
        }

        // ---- 5. acquireTargets ----
        List<int> RangeKeys(params int[] cs) => cs.Select(c => 3 * Constants.COLS + c).ToList();
        List<object> Ids(List<Unit> us) => us.Select(x => (object)(double)x.id).ToList();
        {
            var e1 = AUnit(10, "enemy", 4, 3, spawnSeq: 2);
            var e2 = AUnit(11, "enemy", 5, 3, spawnSeq: 1);
            var e3 = AUnit(12, "enemy", 9, 3);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1, e2, e3 } };
            b.dist[10] = 5; b.dist[11] = 2; b.dist[12] = 0;
            var u = AUnit(1, rangeKeys: RangeKeys(4, 5));
            Add("acq.normal", Ids(Ai.AcquireTargets(b, u, new UnitProfile { priority = "boss" })));
            Add("acq.nearest", Ids(Ai.AcquireTargets(b, u, new UnitProfile { priority = "nearest" })));
            Add("acq.allInRange", Ids(Ai.AcquireTargets(b, u, new UnitProfile { allInRange = true })));
            Add("acq.maxTargets", Ids(Ai.AcquireTargets(b, u, new UnitProfile { maxTargets = 1, priority = "lowestHp" })));
            Add("acq.hitAllBlocked", Ids(Ai.AcquireTargets(b, u, new UnitProfile { hitAllBlocked = true })));
        }
        {
            var e1 = AUnit(20, "enemy", 3, 5, spawnSeq: 1);
            var dev = AUnit(40, "ally", 4, 3);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1 }, allyTargets = { dev } };
            var u = AUnit(1, rangeKeys: RangeKeys(4), blocking: new List<Unit> { e1 });
            Add("acq.blocked", Ids(Ai.AcquireTargets(b, u, new UnitProfile())));
            Add("acq.ally-extra", Ids(Ai.AcquireTargets(b, u, new UnitProfile())));
            Add("acq.ally-all", Ids(Ai.AcquireTargets(b, u, new UnitProfile { allInRange = true })));
        }
        {
            var a1 = AUnit(21, hp: 400, deploySeq: 2);
            var a2 = AUnit(22, hp: 600, deploySeq: 1);
            var a3 = AUnit(23, hp: 1000);
            a1.x = 4; a1.tileC = 4; a2.x = 5; a2.tileC = 5; a3.x = 6; a3.tileC = 6;
            var b = new FakeAiBattle { allyUnits = new List<Unit> { a1, a2, a3 } };
            var u = AUnit(1, rangeKeys: RangeKeys(4, 5, 6));
            var healProf = new UnitProfile { dmgType = "heal", heal = new HealInfo { mode = "single" } };
            Add("acq.heal-single", Ids(Ai.AcquireTargets(b, u, healProf)));
            Add("acq.heal-multi", Ids(Ai.AcquireTargets(b, u, new UnitProfile
            {
                dmgType = "heal", heal = new HealInfo { mode = "multi", count = 3 },
            })));
            Add("acq.heal-ratio", Ids(Ai.AcquireTargets(b, u, new UnitProfile
            {
                dmgType = "heal", heal = new HealInfo { mode = "single", hpAtMost = 0.5 },
            })));
        }
        {
            var e1 = AUnit(30, "enemy", 3, 5);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1 } };
            var u = AUnit(1, rangeKeys: RangeKeys(4), blocking: new List<Unit> { e1 });
            var prof = new UnitProfile { fortress = true };
            var got = Ai.AcquireTargets(b, u, prof);
            Add("acq.fortress-block", L(Ids(got), prof._fortressMelee));
        }

        // ---- 6. chainHealNext ----
        {
            var a1 = AUnit(51, hp: 500, aggroSeq: 2);
            var a2 = AUnit(52, hp: 500, aggroSeq: 5);
            var a3 = AUnit(53, hp: 100, aggroSeq: 9);
            a1.x = 4; a1.tileC = 4; a2.x = 5; a2.y = 4; a2.tileC = 5; a2.tileR = 4; a3.x = 8; a3.y = 8; a3.tileC = 8; a3.tileR = 8;
            var b = new FakeAiBattle { allyUnits = new List<Unit> { a1, a2, a3 } };
            var src = AUnit(50, hp: 500);
            Add("chain.next", (double)Ai.ChainHealNext(b, src, src, new HashSet<int> { 50 }).id);
            var none = Ai.ChainHealNext(b, src, a3, new HashSet<int> { 50, 53 });
            Add("chain.none", none == null ? (object)null : (object)(double)none.id);
        }

        // ---- 7. performAttack / resolveHit ----
        {
            var e1 = AUnit(60, "enemy", 4, 3, hp: 5000);
            var e2 = AUnit(61, "enemy", 4.5, 3, hp: 5000);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1, e2 } };
            var u = AUnit(1, baseOver: Base("atk", 100.0));
            Ai.PerformAttack(b, u, new UnitProfile { dmgType = "phys", atkScale = 1.0, hits = 1 }, new List<Unit> { e1 });
            Add("hit.basic", L(null, b.Record()));
        }
        {
            var e1 = AUnit(62, "enemy", 4, 3, hp: 5000);
            var e2 = AUnit(63, "enemy", 4.5, 3, hp: 5000);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1, e2 } };
            var u = AUnit(1, baseOver: Base("atk", 100.0));
            Ai.PerformAttack(b, u, new UnitProfile
            {
                dmgType = "arts", atkScale = 2.0, splashRadius = 1.0, splashScale = 0.5, hits = 2,
                hitDmgMul = 0.5, onHitStatus = new HitStatusSpec { key = "burn", duration = 3 },
            }, new List<Unit> { e1 });
            Add("hit.splash", L(null, b.Record()));
        }
        {
            var e1 = AUnit(64, "enemy", 4, 3, hp: 5000);
            var e2 = AUnit(65, "enemy", 5, 3, hp: 5000);
            var e3 = AUnit(66, "enemy", 6, 3, hp: 5000);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1, e2, e3 } };
            var u = AUnit(1, baseOver: Base("atk", 100.0));
            Ai.PerformAttack(b, u, new UnitProfile
            {
                dmgType = "arts",
                chain = new ChainSpec { count = 3, radius = 1.7, falloff = 0.2, sluggish = 2 },
            }, new List<Unit> { e1 });
            Add("hit.chain", L(null, b.Record()));
        }
        {
            var e1 = AUnit(67, "enemy", 4, 3, hp: 5000);
            var b = new FakeAiBattle { enemies = new List<Unit> { e1 }, beforeAttackCancel = true };
            b.hooks.Add("beforeAttack");
            var u = AUnit(1);
            Ai.PerformAttack(b, u, new UnitProfile { dmgType = "phys" }, new List<Unit> { e1 });
            Add("hit.cancelled", L(null, b.Record()));
        }
        {
            var a1 = AUnit(71, hp: 400, aggroSeq: 1);
            var a2 = AUnit(72, hp: 500, aggroSeq: 2);
            a1.x = 4; a1.tileC = 4; a2.x = 5; a2.tileC = 5;
            var b = new FakeAiBattle { allyUnits = new List<Unit> { a1, a2 } };
            var u = AUnit(1, baseOver: Base("atk", 100.0));
            Ai.PerformAttack(b, u, new UnitProfile
            {
                dmgType = "heal", heal = new HealInfo { mode = "chain", count = 2, falloff = 0.25 }, healScale = 2,
            }, new List<Unit> { a1 });
            Add("heal.chain", L(null, b.Record()));
        }

        // ---- 8. enemyAttack ----
        Unit EnemyFixture(int id = 90, double x = 4, double y = 3, double atk = 100, double rangeRadius = 0,
            string applyWay = "MELEE", UnitProfile profile = null, Dictionary<string, object> defExtra = null,
            double atkCd = 0)
        {
            var def = Def("applyWay", applyWay, "attackAnim", D("dur", 1.0, "hit", 0.5));
            if (defExtra != null) foreach (var kv in defExtra) def[kv.Key] = kv.Value;
            var e = AUnit(id, "enemy", x, y, baseOver: Base("atk", atk, "rangeRadius", rangeRadius, "bat", 1.0, "aspd", 100.0), def: def, profile: profile);
            e.atkCd = atkCd;
            e.route = new Route { legs = new List<Leg> { new Leg { t = "wait", time = 999 } }, legIdx = 0 };
            return e;
        }
        {
            var e = EnemyFixture();
            var bl = AUnit(1, x: 4, y: 3);
            e.blockedBy = bl;
            var b = new FakeAiBattle { allyUnits = new List<Unit> { bl } };
            Ai.UpdateEnemy(b, e, 0.1);
            Add("enemy.melee-windup", L(null, e.atkCd, e.swing, b.Record()));
            Ai.UpdateEnemy(b, e, 1);
            Add("enemy.melee-strike", L(null, e.atkCd, e.atkStandUntil, b.Record()));
        }
        {
            var e = EnemyFixture(profile: new UnitProfile { noAttack = true });
            var bl = AUnit(1, x: 4, y: 3);
            e.blockedBy = bl;
            var b = new FakeAiBattle { allyUnits = new List<Unit> { bl } };
            Ai.UpdateEnemy(b, e, 0.1);
            Add("enemy.noAttack", L(null, e.swing));
        }
        {
            var e = EnemyFixture(x: 3, y: 3, rangeRadius: 2, atk: 50, applyWay: "RANGED", defExtra: new Dictionary<string, object> { ["dmgType"] = "arts" });
            var a = AUnit(2, x: 5, y: 3);
            var b = new FakeAiBattle { allyUnits = new List<Unit> { a } };
            Ai.UpdateEnemy(b, e, 0.01);
            Add("enemy.ranged", L(null, e.swing, b.Record()));
            Ai.UpdateEnemy(b, e, 1);
            Add("enemy.ranged-strike", L(null, e.atkCd, b.Record()));
        }
        {
            var e = EnemyFixture();
            var bl = AUnit(1, x: 4, y: 3);
            e.blockedBy = bl;
            e.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
            {
                ["key"] = "palsy", ["stacks"] = 2.0, ["maxStacks"] = 3.0, ["status"] = "palsy",
            }));
            var b = new FakeAiBattle { allyUnits = new List<Unit> { bl } };
            b.palsyKeep = false;
            Ai.UpdateEnemy(b, e, 1);
            Add("enemy.palsy", L(null, e.atkCd, (double)e.buffs.Count, b.Record()));
        }

        Console.WriteLine("ai 对拍 " + n + " 项");
    }

    // ---- battle 基础层（hooks / util / events._ev / status._removeBuffAt） ----
    static Unit BUnit(int id)
    {
        var u = new Unit(new UnitInit
        {
            id = id, side = "ally", kind = "op",
            def = new Dictionary<string, object> { ["id"] = "u", ["name"] = "U", ["dmgType"] = "phys", ["rank"] = "NORMAL" },
            defId = "u", x = 3, y = 3, dir = "RIGHT",
            baseStats = new Dictionary<string, double>
            {
                ["maxHp"] = 100, ["atk"] = 1, ["def"] = 0, ["res"] = 0, ["aspd"] = 100, ["bat"] = 1,
                ["blockCnt"] = 0, ["moveSpeed"] = 0,
            },
        });
        u.deployed = true;
        return u;
    }

    static void CompareBattle(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        var checks = r.GetProperty("checks").EnumerateArray().ToList();
        int n = 0;
        void Add(string name, object v)
        {
            string want = checks[n].GetProperty("out").GetString();
            string wantName = checks[n].GetProperty("name").GetString();
            if (wantName != name) Fail("battle.name[" + n + "] got=" + name + " want=" + wantName);
            string got = Canon(v);
            if (got != want) Fail("battle." + name + " got=" + got + " want=" + want);
            n++;
        }
        List<object> L(params object[] xs) => new List<object>(xs);
        Dictionary<string, object> D(params object[] kv)
        {
            var d = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        // ---- 1. util ----
        var finCases = new (string name, object v)[]
        {
            ("3", 3.0), ("4.5", "4.5"), (" 3 ", " 3 "), ("", ""), ("null", null), ("undefined", null),
            ("NaN", double.NaN), ("Infinity", double.PositiveInfinity), ("x", "x"), ("-2", -2.0), ("true", true),
        };
        foreach (var (nm, v) in finCases) Add("fin." + nm, BattleUtil.Fin(v, 7));
        Add("clone.{\"a\":1,\"b\":[2,{\"c\":3}]}", BattleUtil.Clone(D("a", 1.0, "b", L(2.0, D("c", 3.0)))));
        Add("clone.[1,[2]]", BattleUtil.Clone(L(1.0, L(2.0))));
        Add("clone.5", BattleUtil.Clone(5.0));
        Add("clone.\"s\"", BattleUtil.Clone("s"));
        Add("clone.null", BattleUtil.Clone(null));

        // ---- 2. hook 总线 ----
        {
            var b = new Battle();
            var log = new List<object>();
            b.On("x", (c, bb) => log.Add("a"));
            b.On("x", (c, bb) => log.Add("b"), 5);
            b.On("x", (c, bb) => log.Add("c"), 3);
            b.Emit("x", new Dictionary<string, object>());
            Add("hooks.priority", log);
            Add("hooks.hasHook", L(b.HasHook("x"), b.HasHook("y")));
        }
        {
            var b = new Battle();
            int cnt = 0;
            b.On("x", (c, bb) => cnt++, 0, null, null, true);
            b.Emit("x", new Dictionary<string, object>());
            b.Emit("x", new Dictionary<string, object>());
            Add("hooks.once", L((double)cnt, b.HasHook("x")));
        }
        {
            var b = new Battle();
            var log = new List<object>();
            var h = b.On("x", (c, bb) => log.Add("h"));
            b.On("x", (c, bb) => log.Add("k"));
            b.Off(h);
            b.Emit("x", new Dictionary<string, object>());
            Add("hooks.off-handle", log);
            Action<object, Battle> fn = (c, bb) => log.Add("f");
            b.On("y", fn);
            b.On("y", (c, bb) => log.Add("g"));
            b.Off("y", fn);
            b.Emit("y", new Dictionary<string, object>());
            Add("hooks.off-fn", log);
        }
        {
            var b = new Battle();
            var log = new List<object>();
            var u = BUnit(9);
            b.On("x", (c, bb) => log.Add("o1"), 0, u);
            b.On("x", (c, bb) => log.Add("o2"), 0, "lpMeter");
            b.After(5, (bb, s) => log.Add("late"), u);
            b.OffOwner(u);
            b.Emit("x", new Dictionary<string, object>());
            Add("hooks.offOwner", L(log, b._sched.Select(s => (object)s.cancelled).ToList()));
        }
        {
            var b = new Battle();
            b.On("deep", (c, bb) => bb.Emit("deep", new Dictionary<string, object>()));
            b.Emit("deep", new Dictionary<string, object>());
            Add("hooks.depth", L(b.errorCount, b.errors.Select(e => e["label"]).ToList(), b._emitDepth));
        }
        {
            var b = new Battle();
            b.On("x", (c, bb) => ((Dictionary<string, object>)c)["stopPropagation"] = true);
            b.On("x", (c, bb) => throw new Exception("never"));
            var ctx = (Dictionary<string, object>)b.Emit("x", new Dictionary<string, object>());
            Add("hooks.stop", L(ctx["stopPropagation"], b.errorCount));
        }

        // ---- 3. 计时器 ----
        {
            var b = new Battle();
            var log = new List<object>();
            b.After(2, (bb, s) => log.Add("a2"));
            b.After(1, (bb, s) => log.Add("a1"));
            b.Every(1, (bb, s) => log.Add("e" + s.count));
            b.Every(1, (bb, s) => log.Add("i" + s.count), null, null, true);
            b.RunScheduled();
            Add("sched.t0", log);
            b.time = 1;
            b.RunScheduled();
            Add("sched.t1", new List<object>(log));
            b.time = 2;
            b.RunScheduled();
            Add("sched.t2", new List<object>(log));
            Add("sched.left", b._sched.Select(s => (object)L(s.interval, s.cancelled)).ToList());
        }
        {
            var b = new Battle();
            int cnt = 0;
            var s = b.Every(1, (bb, ss) => cnt++);
            b.time = 100;
            b.RunScheduled();
            Add("sched.cap8", L((double)cnt, s.due, s.count));
        }
        {
            var b = new Battle();
            int cnt = 0;
            var s = b.Every(0, (bb, ss) => cnt++);
            b.RunScheduled();
            Add("sched.min-tick", L((double)cnt, s.interval));
        }
        {
            var b = new Battle();
            int cnt = 0;
            var s = b.After(1, (bb, ss) => cnt++);
            s.Cancel();
            b.time = 5;
            b.RunScheduled();
            Add("sched.cancel", L((double)cnt, (double)b._sched.Count));
        }

        // ---- 4. _safe / 错误 ----
        {
            var b = new Battle();
            Add("safe.value", b.Safe(() => 5.0, "v"));
            Add("safe.throw", b.Safe(() => throw new Exception("boom"), "k", BUnit(3)));
            Add("safe.err", L(b.errorCount,
                b.errors.Select(e => (object)L(e["label"], e["who"], e["message"])).ToList()));
            b.Safe(() => throw new Exception("boom"), "k", BUnit(3));
            Add("safe.dedup", L(b.errorCount, (double)b.errors.Count));
        }
        {
            var b = new Battle();
            b.InternalError("x", new Exception("i"));
            Add("safe.internal", L(b.errorCount, b.internalErrorCount, b.errors.Select(e => e["label"]).ToList()));
        }

        // ---- 5. events._ev / removeBuffAt ----
        {
            var b = new Battle();
            b.Ev(L("a", 1.0, "x"));
            b.Ev(L("b"));
            Add("ev.drain", L(b.DrainEvents(), b.DrainEvents()));
            b.recordEvents = false;
            b.Ev(L("c"));
            Add("ev.off", b.DrainEvents());
        }
        {
            var b = new Battle();
            var u = BUnit(4);
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "k", ["status"] = "stun", ["visible"] = true }));
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "k2", ["status"] = "stun", ["visible"] = true }));
            b.RemoveBuffAt(u, 0, true);
            Add("buff.remove-one", L((double)u.buffs.Count, b.DrainEvents()));
            b.RemoveBuffAt(u, 0, true);
            Add("buff.remove-last", L((double)u.buffs.Count, b.DrainEvents()));
        }
        {
            var b = new Battle();
            var u = BUnit(5);
            int removed = 0;
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
            {
                ["key"] = "k", ["onRemove"] = (BuffHook)((bf, bt, un) => removed++),
            }));
            b.RemoveBuffAt(u, 0, false);
            Add("buff.no-onRemove", (double)removed);
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object>
            {
                ["key"] = "k2", ["onRemove"] = (BuffHook)((bf, bt, un) => throw new Exception("rm")),
            }));
            b.RemoveBuffAt(u, 0, true);
            Add("buff.onRemove-error", L((double)removed, b.errorCount, b.errors.Select(e => e["label"]).ToList()));
        }

        Console.WriteLine("battle 基础层对拍 " + n + " 项");
    }

    static Dictionary<string, object> RectDict(int r0, int r1, int c0, int c1)
        => new Dictionary<string, object> { ["r0"] = (double)r0, ["r1"] = (double)r1, ["c0"] = (double)c0, ["c1"] = (double)c1 };

    static List<object> ElementViewList(object[] view) => view == null ? null : new List<object>(view);

    static double DamageOnlyMitigate(double amount, string type, UnitStats ts, double pct, double flat, double rpct, double rflat, double eres)
    {
        // 通过 Damage.Mitigate 的公开入口无法带穿透；这里按同一公式复算（与 damage.js mitigateIgn 相同）
        if (type == "phys")
        {
            double D = ts.def;
            double eff = Math.Max(0, D * (1 - Math.Min(1, Math.Max(0, pct))) - flat);
            return Math.Max(amount - eff, Constants.MIN_DAMAGE_RATIO * amount);
        }
        if (type == "arts")
        {
            double R = ts.res;
            double eff = Math.Max(0, R * (1 - Math.Min(1, Math.Max(0, rpct))) - rflat);
            return Math.Max(amount * (1 - Math.Min(100, eff) / 100), Constants.MIN_DAMAGE_RATIO * amount);
        }
        if (type == "elemental")
        {
            double D = Math.Max(0, Math.Min(100, eres));
            return Math.Max(amount * (1 - D / 100), Constants.MIN_DAMAGE_RATIO * amount);
        }
        return amount;
    }

    static Dictionary<string, object> DamageInfoDict(DamageInfo d)
    {
        var o = new Dictionary<string, object>
        {
            ["_norm"] = d._norm,
            ["amount"] = d.amount, ["type"] = d.type, ["element"] = d.element, ["atkScale"] = d.atkScale,
            ["defIgnoreFlat"] = d.defIgnoreFlat, ["defIgnorePct"] = d.defIgnorePct,
            ["resIgnoreFlat"] = d.resIgnoreFlat, ["resIgnorePct"] = d.resIgnorePct,
            ["mul"] = d.mul, ["canDodge"] = d.canDodge, ["isSkill"] = d.isSkill, ["isSplash"] = d.isSplash,
            ["isAttack"] = d.isAttack, ["isProjectile"] = d.isProjectile,
            ["tags"] = d.tags.Cast<object>().ToList(),
            ["cancel"] = d.cancel, ["noSp"] = d.noSp, ["ignoreSleep"] = d.ignoreSleep, ["ignoreSelect"] = d.ignoreSelect,
            ["sourceless"] = d.sourceless, ["attackId"] = d.attackId, ["traitAlly"] = d.traitAlly,
            ["attackType"] = d.attackType, ["applyWay"] = d.applyWay,
        };
        if (d.origin != null) o["origin"] = d.origin;
        if (d.dodgeMode != null) o["dodgeMode"] = d.dodgeMode;
        if (d.calculation != null) o["calculation"] = d.calculation;
        if (d.ignoreCancelReasons != null) o["ignoreCancelReasons"] = d.ignoreCancelReasons.Cast<object>().ToList();
        return o;
    }

    // ---- buffs.js / units.js ----
    static Dictionary<string, object> BuffDesc(string key, int stacks, Dictionary<string, double> mods,
        Dictionary<string, bool> flags = null, double? duration = null, double shield = 0, bool persist = false)
        => new Dictionary<string, object>
        {
            ["key"] = key, ["stacks"] = (double)stacks,
            ["mods"] = mods?.ToDictionary(x => x.Key, x => (object)x.Value),
            ["flags"] = flags?.ToDictionary(x => x.Key, x => (object)x.Value),
            ["duration"] = duration.HasValue ? (object)duration.Value : null,
            ["shield"] = shield,
            ["persist"] = persist,
        };

    static void CompareUnits(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("units." + what + " got=" + got + " want=" + want); n++; }

        string keys = string.Join(",", Buffs.ADD_KEYS) + "|" + string.Join(",", Buffs.MUL_KEYS) + "|" + string.Join(",", Buffs.FLAG_KEYS);
        var kEl = r.GetProperty("keys");
        Eq("keys", keys,
            string.Join(",", kEl.GetProperty("ADD").EnumerateArray().Select(x => x.GetString())) + "|" +
            string.Join(",", kEl.GetProperty("MUL").EnumerateArray().Select(x => x.GetString())) + "|" +
            string.Join(",", kEl.GetProperty("FLAG").EnumerateArray().Select(x => x.GetString())));
        var resist = kEl.GetProperty("RESIST").EnumerateArray().Select(x => x.GetString()).ToList();
        resist.Sort(StringComparer.Ordinal);
        Eq("RESIST", string.Join(",", Buffs.RESIST_STATUSES.OrderBy(x => x, StringComparer.Ordinal)), string.Join(",", resist));
        var vis = kEl.GetProperty("VISIBLE").EnumerateArray().Select(x => x.GetString()).ToList();
        vis.Sort(StringComparer.Ordinal);
        Eq("VISIBLE", string.Join(",", Buffs.VISIBLE_STATUS.OrderBy(x => x, StringComparer.Ordinal)), string.Join(",", vis));

        // aggregateMods：与 dump 相同的 buff 列表
        var descs = new List<Dictionary<string, object>>
        {
            BuffDesc("a", 2, new Dictionary<string, double> { ["atkFlat"] = 10, ["atkPct"] = 0.2, ["atkFinal"] = 5, ["aspd"] = 15, ["batPct"] = -0.2, ["defPct"] = 0.3, ["resFlat"] = 8, ["hpPct"] = 0.5 }),
            BuffDesc("b", 3, new Dictionary<string, double> { ["atkMul"] = 1.1, ["defMul"] = 2, ["hpMul"] = 1.05, ["moveMul"] = 0.5, ["dmgDealtMul"] = 1.2, ["physTakenMul"] = 0.8 }),
            BuffDesc("c", 1, new Dictionary<string, double> { ["dodgePhys"] = 0.3, ["dodgeArts"] = 0.2 }, new Dictionary<string, bool> { ["stealth"] = true, ["taunt"] = true }),
            BuffDesc("d", 2, new Dictionary<string, double> { ["dodgePhys"] = 0.5 }, null, null, 120),
            BuffDesc("e", 2, new Dictionary<string, double> { ["rangeExtend"] = 2, ["blockCnt"] = 1, ["massFlat"] = -1, ["taunt"] = 2 }, null, double.PositiveInfinity, 0, true),
            BuffDesc("f", 1, new Dictionary<string, double> { ["rangeExtend"] = 1 }, null, 5, 0, true),
            BuffDesc("g", 1, new Dictionary<string, double> { ["spRecoveryFlat"] = 0.5, ["spRecoveryMul"] = 2, ["spCostFlat"] = -3, ["redeployMul"] = 0.7, ["hpRegenRatio"] = 0.01, ["maxTargets"] = 3 }),
        };
        var buffList = descs.Select(Buffs.MakeBuff).ToList();
        var agg = Buffs.AggregateMods(buffList);
        var aggDict = new Dictionary<string, object>
        {
            ["add"] = agg.add.ToDictionary(x => x.Key, x => (object)x.Value),
            ["mul"] = agg.mul.ToDictionary(x => x.Key, x => (object)x.Value),
            ["flags"] = agg.flags.ToDictionary(x => x.Key, x => (object)x.Value),
            ["shield"] = agg.shield,
            ["permRangeExtend"] = agg.permRangeExtend,
        };
        Eq("aggregateMods", Canon(aggDict), r.GetProperty("agg").GetString());

        // STATUS 表
        var statusDict = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in Buffs.STATUS)
        {
            var t = kv.Value;
            object mods;
            if (t.staticMods != null) mods = t.staticMods.ToDictionary(x => x.Key, x => (object)x.Value);
            else if (t.mods != null)
                mods = new List<object>
                {
                    t.mods(null)?.ToDictionary(x => x.Key, x => (object)x.Value),
                    t.mods(0.7)?.ToDictionary(x => x.Key, x => (object)x.Value),
                    t.mods(-1)?.ToDictionary(x => x.Key, x => (object)x.Value),
                };
            else mods = null;
            statusDict[kv.Key] = new Dictionary<string, object>
            {
                ["flags"] = t.flags?.ToDictionary(x => x.Key, x => (object)x.Value),
                ["mods"] = mods,
                ["enemyOnlyMods"] = t.enemyOnlyMods ? true : (object)null,
                ["immune"] = t.immune,
                ["valued"] = t.valued.HasValue ? (object)t.valued.Value : null,
                ["palsy"] = t.palsy,
                ["resist"] = t.resist,
                ["attract"] = t.attract,
                ["buffInterval"] = t.buffInterval > 0 ? (object)t.buffInterval : null,
            };
        }
        Eq("STATUS", Canon(statusDict), r.GetProperty("statuses").GetString());

        // makeBuff 归一化
        var makeIns = new List<Dictionary<string, object>>
        {
            new Dictionary<string, object> { ["key"] = "x", ["duration"] = 5.0, ["stacks"] = 2.0, ["maxStacks"] = 4.0, ["refresh"] = "extend",
                ["mods"] = new Dictionary<string, object> { ["atkFlat"] = 3.0 }, ["flags"] = new Dictionary<string, object> { ["stun"] = true }, ["tags"] = new List<object> { "t" } },
            new Dictionary<string, object> { ["key"] = "y" },
            new Dictionary<string, object> { ["key"] = "z", ["duration"] = "7", ["shield"] = 50.0, ["shieldHits"] = 1.0, ["persist"] = 1.0, ["visible"] = 1.0, ["status"] = "stun" },
            new Dictionary<string, object>(),
        };
        var makeOut = new List<object>();
        foreach (var b in makeIns)
        {
            var m = Buffs.MakeBuff(b);
            makeOut.Add(new Dictionary<string, object>
            {
                ["key"] = m.key, ["duration"] = m.duration, ["timeLeft"] = m.timeLeft, ["stacks"] = (double)m.stacks,
                ["maxStacks"] = (double)m.maxStacks, ["refresh"] = m.refresh,
                ["mods"] = m.mods?.ToDictionary(x => x.Key, x => (object)x.Value),
                ["flags"] = m.flags?.ToDictionary(x => x.Key, x => (object)x.Value),
                ["interval"] = m.interval, ["shield"] = m.shield, ["shieldHits"] = m.shieldHits,
                ["persist"] = m.persist, ["status"] = m.status, ["visible"] = m.visible,            });
        }
        Eq("makeBuff", Canon(makeOut), r.GetProperty("makeBuff").GetString());

        // Unit
        UnitInit BaseUnit() => new UnitInit
        {
            id = 7, side = "ally", kind = "op",
            def = new Dictionary<string, object> { ["id"] = "chess_x", ["name"] = "X", ["dmgType"] = "arts", ["rank"] = "NORMAL" },
            defId = "chess_x", name = "X", x = 3.5, y = 4.25, dir = "UP",
            baseStats = new Dictionary<string, double>
            {
                ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
                ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1, ["tauntLevel"] = 0, ["hpRecoveryPerSec"] = 0,
            },
        };
        Dictionary<string, object> UnitDump(Unit u) => new Dictionary<string, object>
        {
            ["s"] = StatsDict(u.s),
            ["facing"] = (double)u.facing,
            ["fwd"] = new List<object> { (double)u.fwd.r, (double)u.fwd.c },
            ["canAct"] = u.canAct,
            ["isFlying"] = u.isFlying,
            ["hpRatio"] = u.hpRatio,
            ["statusFlags"] = (double)u.statusFlags,
            ["gaugeMax"] = u.gaugeMax,
            ["dmgType"] = u.dmgType,
            ["weight"] = u.weight,
            ["spMax"] = u.spMax,
            ["sp"] = u.sp,
            ["kindFlags"] = new List<object> { u.isOp, u.isEnemy, u.isAlly },
            ["tile"] = new List<object> { (double)u.tileR, (double)u.tileC, (double)u.homeR, (double)u.homeC },
            ["dir"] = u.dir,
        };

        var unitsEl = r.GetProperty("units");
        int ui = 0;
        // plain
        {
            var u = new Unit(BaseUnit());
            Eq("unit.plain", Canon(UnitDump(u)), unitsEl[ui++].GetProperty("out").GetString());
        }
        // buffed
        {
            var u = new Unit(BaseUnit());
            foreach (var d in descs) u.buffs.Add(Buffs.MakeBuff(d));
            u.MarkDirty();
            var el = unitsEl[ui++];
            Eq("unit.buffed", Canon(UnitDump(u)), el.GetProperty("out").GetString());
            Eq("unit.buffed.hp", u.hp.ToString("R", CultureInfo.InvariantCulture), el.GetProperty("hpAfter").GetDouble().ToString("R", CultureInfo.InvariantCulture));
        }
        // ratio
        {
            var u = new Unit(BaseUnit());
            foreach (var d in descs) u.buffs.Add(Buffs.MakeBuff(d));
            u.MarkDirty();
            u.hp = u.s.maxHp * 0.5;
            u.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "hp2", ["mods"] = new Dictionary<string, object> { ["hpPct"] = 0.5 } }));
            u.MarkDirty();
            var el = unitsEl[ui++];
            Eq("unit.ratio.s", Canon(StatsDict(u.s)), el.GetProperty("s").GetString());
            Eq("unit.ratio.hp", u.hp.ToString("R", CultureInfo.InvariantCulture), el.GetProperty("hp").GetDouble().ToString("R", CultureInfo.InvariantCulture));
        }
        // enemy
        {
            var e = new Unit(new UnitInit
            {
                id = 7, side = "enemy", kind = "enemy",
                def = new Dictionary<string, object> { ["id"] = "enemy_x", ["rank"] = "BOSS", ["dmgType"] = "phys" },
                defId = "enemy_x", name = "X", x = 3.5, y = 4.25, motion = "FLY", dir = "UP",
                baseStats = new Dictionary<string, double>
                {
                    ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2,
                    ["blockCnt"] = 1, ["moveSpeed"] = 1, ["massLevel"] = 2, ["spRecovery"] = 1, ["tauntLevel"] = 0, ["hpRecoveryPerSec"] = 0,
                },
            });
            Eq("unit.enemy", Canon(UnitDump(e)), unitsEl[ui++].GetProperty("out").GetString());
            e.buffs.Add(Buffs.MakeBuff(new Dictionary<string, object> { ["key"] = "s", ["flags"] = new Dictionary<string, object> { ["stealth"] = true } }));
            e.MarkDirty();
            Eq("unit.enemyStealth", ((double)e.statusFlags).ToString(), unitsEl[ui++].GetProperty("flags").GetDouble().ToString());
            e.blockedBy = new Unit(BaseUnit());
            Eq("unit.enemyBlocked", ((double)e.statusFlags).ToString(), unitsEl[ui++].GetProperty("flags").GetDouble().ToString());
        }
        // facing
        {
            var u = new Unit(new UnitInit
            {
                id = 7, side = "ally", kind = "op",
                def = new Dictionary<string, object> { ["id"] = "chess_x", ["name"] = "X", ["dmgType"] = "arts", ["rank"] = "NORMAL" },
                defId = "chess_x", name = "X", x = 3.5, y = 4.25, facing = -1, tileR = 9, tileC = 2,
                baseStats = new Dictionary<string, double> { ["maxHp"] = 1000, ["atk"] = 100, ["def"] = 50, ["res"] = 10, ["aspd"] = 100, ["bat"] = 1.2 },
            });
            var el = unitsEl[ui++];
            Eq("unit.facing.dir", u.dir, el.GetProperty("dir").GetString());
            Eq("unit.facing.facing", u.facing.ToString(), el.GetProperty("facing").GetInt32().ToString());
            Eq("unit.facing.tile", u.tileR + "," + u.tileC, el.GetProperty("tile")[0].GetInt32() + "," + el.GetProperty("tile")[1].GetInt32());
        }

        Console.WriteLine("units 对拍 " + n + " 项");
    }

    static Dictionary<string, object> StatsDict(UnitStats s) => new Dictionary<string, object>
    {
        ["maxHp"] = s.maxHp, ["atk"] = s.atk, ["def"] = s.def, ["res"] = s.res, ["aspd"] = s.aspd, ["bat"] = s.bat,
        ["interval"] = s.interval, ["blockCnt"] = s.blockCnt, ["moveSpeed"] = s.moveSpeed, ["rangeExtend"] = s.rangeExtend,
        ["blockRadiusScale"] = s.blockRadiusScale, ["baseRangeExtend"] = s.baseRangeExtend, ["massLevel"] = s.massLevel,
        ["maxTargets"] = s.maxTargets, ["taunt"] = s.taunt, ["dodgePhys"] = s.dodgePhys, ["dodgeArts"] = s.dodgeArts,
        ["defIgnoreFlat"] = s.defIgnoreFlat, ["defIgnorePct"] = s.defIgnorePct, ["resIgnoreFlat"] = s.resIgnoreFlat,
        ["resIgnorePct"] = s.resIgnorePct, ["dmgDealtMul"] = s.dmgDealtMul, ["physDealtMul"] = s.physDealtMul,
        ["artsDealtMul"] = s.artsDealtMul, ["dmgTakenMul"] = s.dmgTakenMul, ["physTakenMul"] = s.physTakenMul,
        ["artsTakenMul"] = s.artsTakenMul, ["trueTakenMul"] = s.trueTakenMul, ["elemTakenMul"] = s.elemTakenMul,
        ["elementalTakenMul"] = s.elementalTakenMul, ["healingDealtMul"] = s.healingDealtMul, ["healingTakenMul"] = s.healingTakenMul,
        ["atkScaleMul"] = s.atkScaleMul, ["spRecovery"] = s.spRecovery, ["spCostFlat"] = s.spCostFlat,
        ["redeployMul"] = s.redeployMul, ["costMul"] = s.costMul, ["hpRegen"] = s.hpRegen, ["shield"] = s.shield,
        ["artsAttackAddition"] = s.artsAttackAddition,
        ["flags"] = s.flags.ToDictionary(x => x.Key, x => (object)x.Value),
    };

    // ---- server/sim/simdata.js ----
    static void CompareSimData(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("simdata." + what + " got=" + got + " want=" + want); n++; }

        string dir = Path.Combine(root, "reference", "app", "data");
        Dictionary<string, object> Read(string f) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Read("chess.json"),
            ["enemies"] = Read("enemies.json"),
            ["tokens"] = Read("tokens.json"),
            ["stages"] = Read("stages.json"),
            ["waves"] = Read("waves.json"),
            ["backups"] = Read("backups.json"),
            ["effects"] = Read("effects.json"),
        };
        var ds = new SimData.DataSource(data, null);

        var nm = r.GetProperty("norm");
        int i0 = 0;
        foreach (var b in nm.GetProperty("flatten").EnumerateArray())
        {
            object inp = new object[] { null, new Dictionary<string, object> { ["a"] = 1.0 },
                new List<object>
                {
                    new Dictionary<string, object> { ["key"] = "x", ["value"] = 3.0 },
                    new Dictionary<string, object> { ["key"] = "y", ["value"] = 0.0, ["valueStr"] = "4" },
                    new Dictionary<string, object> { ["key"] = "z", ["valueStr"] = "" },
                } }[i0++];
            Eq("flattenBlackboard[" + (i0 - 1) + "]", Canon(SimData.FlattenBlackboard(inp)), b.GetString());
        }
        i0 = 0;
        object[] dmgIns = { "PHYSICAL", "Arts", "MAGIC", "heal", "TRUE", "NONE", "ELEMENT", "x", null, new List<object> { "PHYS" } };
        foreach (var b in nm.GetProperty("dmg").EnumerateArray()) Eq("normDmgType", SimData.NormDmgType(dmgIns[i0++]), b.GetString());
        i0 = 0;
        object[] spIns = { "TIME", "ATTACK", "HURT", "DAMAGE", "", null, "x" };
        foreach (var b in nm.GetProperty("sp").EnumerateArray()) Eq("normSpType", SimData.NormSpType(spIns[i0++]), b.GetString());
        i0 = 0;
        object[] ruleIns = { "ALWAYS", "SP_FULL", "CUSTOM_RANGE_A", "default", null };
        foreach (var b in nm.GetProperty("rule").EnumerateArray()) Eq("normTriggerRule", SimData.NormTriggerRule(ruleIns[i0++]), b.GetString());

        var immuneIns = new object[]
        {
            null, new List<object> { "stun", "fearImmune" },
            new Dictionary<string, object> { ["stun"] = true, ["fear"] = false },
            new Dictionary<string, object> { ["sleep"] = 1.0 }, new List<object> { "a", "b" },
        };
        i0 = 0;
        foreach (var b in nm.GetProperty("immune").EnumerateArray()) Eq("immuneSet", Canon(SimData.ImmuneSet(immuneIns[i0++])), b.GetString());

        var shopIns = new[]
        {
            new Dictionary<string, object> { ["itemType"] = "EQUIP", ["tier"] = 1.0 },
            new Dictionary<string, object> { ["itemType"] = "EQUIP", ["tier"] = 1.0, ["hideInShop"] = true },
            new Dictionary<string, object> { ["itemType"] = "CHIP", ["tier"] = 1.0 },
            new Dictionary<string, object> { ["itemType"] = "EQUIP" },
        };
        i0 = 0;
        foreach (var b in nm.GetProperty("shopItem").EnumerateArray()) Eq("isShopItem", SimData.IsShopItem(shopIns[i0++]).ToString(), b.GetBoolean().ToString());

        var chess = (Dictionary<string, object>)data["chess"];
        foreach (var c in r.GetProperty("chess").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            Eq("normalizeChess(" + id + ")", Canon(SimData.NormalizeChess((Dictionary<string, object>)chess[id])), c.GetProperty("def").GetString());
        }
        var enemies = (Dictionary<string, object>)data["enemies"];
        foreach (var c in r.GetProperty("enemy").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            Eq("normalizeEnemy(" + id + ")", Canon(SimData.NormalizeEnemy(id, (Dictionary<string, object>)enemies[id])), c.GetProperty("def").GetString());
        }
        var tokens = (Dictionary<string, object>)data["tokens"];
        foreach (var c in r.GetProperty("token").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            Eq("normalizeToken(" + id + ")", Canon(SimData.NormalizeToken(id, (Dictionary<string, object>)tokens[id])), c.GetProperty("def").GetString());
        }
        var stages = (Dictionary<string, object>)data["stages"];
        foreach (var c in r.GetProperty("stage").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            Eq("normalizeStage(" + id + ")", Canon(SimData.NormalizeStage(id, (Dictionary<string, object>)stages[id])), c.GetProperty("def").GetString());
        }
        var waves = (Dictionary<string, object>)data["waves"];
        foreach (var c in r.GetProperty("wave").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            Eq("spawnsFromTemplate(" + id + ")", Canon(SimData.SpawnsFromTemplate((Dictionary<string, object>)waves[id])), c.GetProperty("def").GetString());
        }

        var routeIns = new[]
        {
            new Dictionary<string, object> { ["motion"] = "W", ["start"] = new List<object> { 1.0, 2.0 }, ["end"] = new List<object> { 3.0, 4.0 }, ["checkpoints"] = new List<object> { new List<object> { 1.0, 2.0 }, new List<object> { 3.0, 4.0 } } },
            new Dictionary<string, object>
            {
                ["m"] = "F", ["s"] = new List<object> { 0.0, 0.0 }, ["e"] = new List<object> { 5.0, 5.0 },
                ["steps"] = new List<object>
                {
                    new Dictionary<string, object> { ["t"] = "move", ["p"] = new List<object> { 1.0, 1.0 } },
                    new Dictionary<string, object> { ["t"] = "disappear" },
                    new Dictionary<string, object> { ["t"] = "wait", ["s"] = 2.0 },
                    new Dictionary<string, object> { ["t"] = "move", ["p"] = new List<object> { 4.0, 4.0 } },
                },
            },
            new Dictionary<string, object>
            {
                ["motion"] = "walk",
                ["startPosition"] = new Dictionary<string, object> { ["row"] = 0.0, ["col"] = 0.0 },
                ["endPosition"] = new Dictionary<string, object> { ["r"] = 9.0, ["c"] = 9.0 },
                ["cp"] = new List<object>
                {
                    new Dictionary<string, object> { ["type"] = "appear", ["pos"] = new List<object> { 8.0, 8.0 }, ["time"] = 1.0 },
                    new List<object> { "WAIT", 1.0, 2.0, 3.0 },
                },
            },
        };
        i0 = 0;
        foreach (var c in r.GetProperty("route").EnumerateArray())
            Eq("normalizeRoute[" + (i0++) + "]", Canon(SimData.NormalizeRoute(routeIns[i0 - 1])), c.GetString());

        foreach (var c in r.GetProperty("getChess").EnumerateArray())
            Eq("getChess(" + c.GetProperty("id").GetString() + ")", Canon(ds.GetChess(c.GetProperty("id").GetString())), c.GetProperty("def").GetString());

        foreach (var c in r.GetProperty("loadouts").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            var loEl = c.GetProperty("lo");
            var lo = new BattleLoadout();
            if (loEl.TryGetProperty("skillIndex", out var si)) lo.skillIndex = si.GetDouble();
            if (loEl.TryGetProperty("moduleId", out var mi)) lo.moduleId = mi.GetString();
            if (loEl.TryGetProperty("potential", out var po)) lo.potential = po.GetDouble();
            Eq("getChess(" + id + "," + loEl.GetRawText() + ")", Canon(ds.GetChess(id, lo)), c.GetProperty("def").GetString());
        }

        foreach (var c in r.GetProperty("standIn").EnumerateArray())
            Eq("standIn(" + c.GetProperty("id").GetString() + ")", Canon(ds.GetChess(c.GetProperty("id").GetString(), new BattleLoadout { standIn = true })), c.GetProperty("def").GetString());

        foreach (var c in r.GetProperty("diy").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            var pick = (Dictionary<string, object>)Json.Parse(c.GetProperty("pick").GetRawText());
            Eq("diy(" + id + ")", Canon(ds.GetChess(id, new BattleLoadout { diy = pick })), c.GetProperty("def").GetString());
        }

        foreach (var c in r.GetProperty("getEnemy").EnumerateArray())
            Eq("getEnemy(" + c.GetProperty("id").GetString() + ")", Canon(ds.GetEnemy(c.GetProperty("id").GetString())), c.GetProperty("def").GetString());

        foreach (var c in r.GetProperty("getToken").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            var ownerEl = c.GetProperty("owner");
            string owner = ownerEl.ValueKind == JsonValueKind.Null ? null : ownerEl.GetString();
            Eq("getToken(" + id + "," + (owner ?? "null") + ")", Canon(ds.GetToken(id, owner)), c.GetProperty("def").GetString());
        }

        foreach (var c in r.GetProperty("stages").EnumerateArray())
            Eq("getStage(" + c.GetProperty("id").GetString() + ")", Canon(ds.GetStage(c.GetProperty("id").GetString())), c.GetProperty("def").GetString());

        Eq("ids.chess", ds.ChessIds().Count.ToString(), r.GetProperty("ids").GetProperty("chess").GetInt32().ToString());
        Eq("ids.stages", ds.StageIds().Count.ToString(), r.GetProperty("ids").GetProperty("stages").GetInt32().ToString());
        Eq("ids.waves", ds.WaveIds().Count.ToString(), r.GetProperty("ids").GetProperty("waves").GetInt32().ToString());

        foreach (var c in r.GetProperty("cultivate").EnumerateArray())
        {
            var got = ds.CultivateMul(c.GetProperty("c").GetDouble());
            string gs = got.HasValue ? got.Value.atk + "," + got.Value.def + "," + got.Value.hp : "null";
            var o = c.GetProperty("out");
            string ws = o.ValueKind == JsonValueKind.Null ? "null" : o.GetProperty("atk").GetDouble() + "," + o.GetProperty("def").GetDouble() + "," + o.GetProperty("hp").GetDouble();
            Eq("cultivateMul(" + c.GetProperty("c").GetDouble() + ")", gs, ws);
        }

        Console.WriteLine("simdata 对拍 " + n + " 项");
    }

    // ---- shared/diy.js ----
    static Dictionary<string, object> SlotDict(DiySlotInfo s)
    {
        if (s == null) return null;
        return new Dictionary<string, object>
        {
            ["baseId"] = s.baseId,
            ["goldenId"] = s.goldenId,
            ["tier"] = s.tier,
            ["shopLevel"] = s.shopLevel,
            ["elite"] = s.elite,
            ["normal"] = s.normal,
            ["golden"] = s.golden,
        };
    }

    static Dictionary<string, object> CheckDict(DiyCheck c)
    {
        if (c.ok)
            return new Dictionary<string, object>
            {
                ["ok"] = true,
                ["pick"] = new Dictionary<string, object>
                {
                    ["charId"] = c.pick.charId,
                    ["skillIndex"] = c.pick.skillIndex,
                    ["uniEquipId"] = c.pick.uniEquipId,
                },
            };
        return new Dictionary<string, object> { ["error"] = c.error };
    }

    static void CompareDiy(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("diy." + what + " got=" + got + " want=" + want); n++; }

        string dataDir = Path.Combine(root, "reference", "app", "data");
        var data = new DiyData
        {
            chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dataDir, "chess.json"))),
            backups = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dataDir, "backups.json"))),
        };

        Eq("slotIds", string.Join(",", Diy.DiySlotIds(data)),
            string.Join(",", r.GetProperty("slotIds").EnumerateArray().Select(x => x.GetString())));

        foreach (var s in r.GetProperty("slots").EnumerateArray())
        {
            string id = s.GetProperty("id").GetString();
            var sl = Diy.DiySlot(id, data);
            Eq("slot(" + id + ")", Canon(SlotDict(sl)), s.GetProperty("out").GetString());
            var gold = sl != null ? Diy.DiySlot(sl.goldenId, data) : null;
            Eq("slotGolden(" + id + ")", Canon(SlotDict(gold)), s.GetProperty("golden").GetString());
        }

        foreach (var l in r.GetProperty("locked").EnumerateArray())
        {
            double tier = l.GetProperty("tier").GetDouble();
            string cid = l.GetProperty("cid").GetString();
            var got = Diy.LockedSelection(data, tier, cid);
            var want = l.GetProperty("out");
            string gs = got.HasValue ? got.Value.skillIndex + "|" + (got.Value.uniEquipId ?? "null") : "null";
            string ws = want.ValueKind == JsonValueKind.Null ? "null"
                : (want.GetProperty("skillIndex").GetDouble() + "|" +
                   (want.GetProperty("uniEquipId").ValueKind == JsonValueKind.Null ? "null" : want.GetProperty("uniEquipId").GetString()));
            Eq("lockedSelection(" + tier + "," + cid + ")", gs, ws);
        }

        foreach (var p in r.GetProperty("pools").EnumerateArray())
        {
            double t = p.GetProperty("t").GetDouble();
            Eq("pool(" + t + ")", string.Join(",", Diy.DiyPool(t, data)),
                string.Join(",", p.GetProperty("all").EnumerateArray().Select(x => x.GetString())));
            Eq("poolKitted(" + t + ")", string.Join(",", Diy.DiyPool(t, data, id => id != "char_017_huang")),
                string.Join(",", p.GetProperty("kitted").EnumerateArray().Select(x => x.GetString())));
        }

        foreach (var c in r.GetProperty("checks").EnumerateArray())
        {
            string slotId = c.GetProperty("slot").GetString();
            var pickEl = c.GetProperty("pick");
            var pick = pickEl.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)Json.Parse(pickEl.GetRawText());
            Eq("check(" + slotId + ")", Canon(CheckDict(Diy.CheckDiyPick(slotId, pick, data))), c.GetProperty("out").GetString());
        }

        foreach (var rec in r.GetProperty("records").EnumerateArray())
        {
            string id = rec.GetProperty("id").GetString();
            var pick = (Dictionary<string, object>)Json.Parse(rec.GetProperty("pick").GetRawText());
            bool elite = rec.GetProperty("elite").GetBoolean();
            var potEl = rec.GetProperty("pot");
            double? pot = potEl.ValueKind == JsonValueKind.Null ? (double?)null : potEl.GetDouble();
            var got = Diy.DiyRecord(id, pick, data, elite, pot);
            Eq("record(" + id + "," + elite + ")", got != null ? Canon(got) : "null", rec.GetProperty("out").GetString());
        }

        foreach (var ro in r.GetProperty("rosters").EnumerateArray())
        {
            var picks = (Dictionary<string, object>)Json.Parse(ro.GetProperty("picks").GetRawText());
            var got = Diy.ValidateDiyPicks(picks, data);
            string gs;
            if (got.ok)
            {
                var d = new Dictionary<string, object>();
                foreach (var kv in got.picks)
                    d[kv.Key] = new Dictionary<string, object>
                    {
                        ["charId"] = kv.Value.charId, ["skillIndex"] = kv.Value.skillIndex, ["uniEquipId"] = kv.Value.uniEquipId,
                    };
                gs = Canon(new Dictionary<string, object> { ["ok"] = true, ["picks"] = d });
            }
            else gs = Canon(new Dictionary<string, object> { ["error"] = got.error, ["detail"] = got.detail });
            Eq("roster", gs, ro.GetProperty("out").GetString());
        }

        foreach (var m in r.GetProperty("mods").EnumerateArray())
        {
            var md = (Dictionary<string, object>)Json.Parse(m.GetProperty("m").GetRawText());
            Eq("isDiyModule(" + (md.ContainsKey("uniEquipId") ? md["uniEquipId"] : null) + ")",
                Diy.IsDiyModule(md).ToString(), m.GetProperty("out").GetBoolean().ToString());
        }

        Console.WriteLine("diy 对拍 " + n + " 项");
    }

    // ---- shared/standIn.js ----
    static void CompareStandIn(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("standIn." + what + " got=" + got + " want=" + want); n++; }

        string dataDir = Path.Combine(root, "reference", "app", "data");
        var chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dataDir, "chess.json")));
        var backups = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dataDir, "backups.json")));

        foreach (var s in r.GetProperty("statusKeys").EnumerateArray())
        {
            var st = s.GetProperty("s").ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)Json.Parse(s.GetProperty("s").GetRawText());
            Eq("statusKey", StandIn.StatusKey(st), s.GetProperty("out").GetString());
        }

        foreach (var d in r.GetProperty("isDroppable").EnumerateArray())
        {
            string id = d.GetProperty("id").GetString();
            Eq("isDroppable(" + id + ")", StandIn.IsDroppableChess((Dictionary<string, object>)chess[id]).ToString(),
                d.GetProperty("out").GetBoolean().ToString());
        }

        foreach (var u in r.GetProperty("unitForms").EnumerateArray())
        {
            string id = u.GetProperty("id").GetString();
            var rec = (Dictionary<string, object>)chess[id];
            var b = (Dictionary<string, object>)rec["backup"];
            string cid = (string)b["charId"];
            var form = StandIn.UnitForm(backups, cid, rec.TryGetValue("status", out var stv) ? stv as Dictionary<string, object> : null);
            Eq("unitForm(" + id + ")", form != null ? Canon(form) : "null", u.GetProperty("out").GetString());
        }

        foreach (var si in r.GetProperty("standIn").EnumerateArray())
        {
            string id = si.GetProperty("id").GetString();
            var got = StandIn.StandInRecord((Dictionary<string, object>)chess[id], backups);
            Eq("standInRecord(" + id + ")", got != null ? Canon(got) : "null", si.GetProperty("out").GetString());
        }

        foreach (var c in r.GetProperty("compose").EnumerateArray())
        {
            string id = c.GetProperty("id").GetString();
            var rec = (Dictionary<string, object>)chess[id];
            var b = (Dictionary<string, object>)rec["backup"];
            string cid = (string)b["charId"];
            var units = (Dictionary<string, object>)backups["units"];
            var unit = (Dictionary<string, object>)units[cid];
            var form = StandIn.UnitForm(backups, cid, rec.TryGetValue("status", out var stv2) ? stv2 as Dictionary<string, object> : null);
            var sel = (Dictionary<string, object>)Json.Parse(c.GetProperty("sel").GetRawText());
            double? si = sel.ContainsKey("skillIndex") && sel["skillIndex"] is double d0 ? d0 : (double?)null;
            string mid = sel.ContainsKey("moduleId") ? sel["moduleId"] as string : null;
            string sif = sel.ContainsKey("standInFor") ? sel["standInFor"] as string : null;
            var bonds = sel.ContainsKey("bonds") ? sel["bonds"] as List<object> : null;
            var got = StandIn.ComposeUnitRecord(rec, unit, form, si, mid, sif, bonds);
            Eq("composeUnitRecord(" + id + ")", got != null ? Canon(got) : "null", c.GetProperty("out").GetString());
        }

        Console.WriteLine("standIn 对拍 " + n + " 项");
    }

    // ---- shared/diyBring.js（上游 0.4）----
    static void CompareDiyBring(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, object got, string want)
        {
            string g = Canon(got);
            if (g != want) Fail("diybring." + what + " got=" + g + " want=" + want);
            n++;
        }
        static List<string> Strs(JsonElement el)
            => el.EnumerateArray().Select(x => x.GetString()).ToList();
        static Dictionary<string, object> Dict(JsonElement el)
            => (Dictionary<string, object>)Json.Parse(el.GetRawText());

        var roster = Dict(r.GetProperty("roster"));
        var counts = Dict(r.GetProperty("counts"));
        var tierMap = Dict(r.GetProperty("tierMap"));
        Func<string, double?> tierOf = id => tierMap.TryGetValue(id, out var v) && v is double d ? d : (double?)null;
        Func<string, (int count, string charId)> rank = id =>
        {
            int c = counts.TryGetValue(id, out var cv) && cv is double d ? (int)d : 0;
            string charId = KitShared.Get(KitShared.Get(roster, id), "charId") as string ?? "";
            return (c, charId);
        };
        static Dictionary<int, double> LimitsOf(JsonElement el)
        {
            var outp = new Dictionary<int, double>();
            foreach (var p in el.EnumerateObject())
                if (int.TryParse(p.Name, out var k)) outp[k] = p.Value.GetDouble();
            return outp;
        }
        static object LimitsView(Dictionary<int, double> limits)
        {
            if (limits == null) return null;
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in limits) o[kv.Key.ToString(CultureInfo.InvariantCulture)] = kv.Value;
            return o;
        }

        foreach (var row in r.GetProperty("limitRows").EnumerateArray())
        {
            var config = Dict(row.GetProperty("config"));
            Eq("limits", LimitsView(DiyBring.LimitsOf(config)), row.GetProperty("out").GetString());
        }

        var limits = LimitsOf(r.GetProperty("limits"));
        static double? NumOrNull(JsonElement el)
        {
            if (el.ValueKind == JsonValueKind.Null) return null;
            if (el.ValueKind == JsonValueKind.String)
                return double.TryParse(el.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var sv) ? sv : (double?)null;
            return el.GetDouble();
        }
        foreach (var row in r.GetProperty("capRows").EnumerateArray())
        {
            double? tier = NumOrNull(row.GetProperty("tier"));
            Eq("cap", DiyBring.Cap(limits, tier), row.GetProperty("out").GetString());
        }
        foreach (var row in r.GetProperty("capNullRows").EnumerateArray())
        {
            var lEl = row.GetProperty("limits");
            var lim = lEl.ValueKind == JsonValueKind.Null ? null : LimitsOf(lEl);
            double? tier = NumOrNull(row.GetProperty("tier"));
            Eq("capNull", DiyBring.Cap(lim, tier), row.GetProperty("out").GetString());
        }

        foreach (var row in r.GetProperty("checkRows").EnumerateArray())
        {
            var slots = Json.Parse(row.GetProperty("slots").GetRawText()) as List<object>;
            var banned = new HashSet<string>(Strs(r.GetProperty("banned")), StringComparer.Ordinal);
            var res = DiyBring.Check(slots, roster, banned, limits, tierOf);
            var o = new Dictionary<string, object>(StringComparer.Ordinal);
            if (res.ok)
            {
                o["ok"] = true;
                o["slots"] = res.slots.Cast<object>().ToList();
            }
            else
            {
                o["error"] = res.error;
                o["detail"] = res.detail;
            }
            Eq("check", o, row.GetProperty("out").GetString());
        }

        foreach (var row in r.GetProperty("defaultRows").EnumerateArray())
        {
            var slotIds = Strs(row.GetProperty("slotIds"));
            var banned = new HashSet<string>(Strs(row.GetProperty("banned")), StringComparer.Ordinal);
            var lim = LimitsOf(row.GetProperty("limits"));
            Eq("default", DiyBring.Default(slotIds, roster, banned, lim, tierOf).Cast<object>().ToList(),
                row.GetProperty("out").GetString());
        }

        foreach (var row in r.GetProperty("botRows").EnumerateArray())
        {
            var slotIds = Strs(row.GetProperty("slotIds"));
            var banned = new HashSet<string>(Strs(row.GetProperty("banned")), StringComparer.Ordinal);
            var lim = LimitsOf(row.GetProperty("limits"));
            Eq("bot", DiyBring.BotPick(slotIds, roster, banned, lim, tierOf, rank).Cast<object>().ToList(),
                row.GetProperty("out").GetString());
        }

        Console.WriteLine("diybring 对拍 " + n + " 项");
    }

    // ---- shared/loadoutRecord.js ----
    static List<object> CellsJson(List<Cell> cells)
    {
        var outp = new List<object>();
        foreach (var c in cells) outp.Add(new List<object> { (double)c.r, (double)c.c });
        return outp;
    }

    static void CompareLoadout(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("loadout." + what + " got=" + got + " want=" + want); n++; }

        var chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "chess.json")));

        foreach (var c in r.GetProperty("cases").EnumerateArray())
        {
            var rec = (Dictionary<string, object>)chess[c.GetProperty("id").GetString()];
            var loEl = c.GetProperty("lo");
            Dictionary<string, object> loIn = loEl.ValueKind == JsonValueKind.Null ? null : (Dictionary<string, object>)Json.Parse(loEl.GetRawText());

            var lo = LoadoutRecord.Resolve(rec, loIn);
            var dict = new Dictionary<string, object>
            {
                ["skillIndex"] = lo.skillIndex.HasValue ? (object)lo.skillIndex.Value : null,
                ["moduleId"] = lo.moduleId,
                ["potential"] = lo.potential,
                ["skillIsDefault"] = lo.skillIsDefault,
                ["moduleIsDefault"] = lo.moduleIsDefault,
                ["potentialIsDefault"] = lo.potentialIsDefault,
                ["isDefault"] = lo.isDefault,
            };
            Eq("resolve", Canon(dict), c.GetProperty("resolved").GetString());

            var applied = LoadoutRecord.Apply(rec, lo);
            Eq("apply", Canon(applied), c.GetProperty("applied").GetString());

            var rg = LoadoutRecord.AttackRangeGrid(applied);
            string rgs = rg != null ? Canon(CellsJson(rg)) : "null";
            Eq("range", rgs, c.GetProperty("range").GetString());
            Eq("traitRangeExtend", LoadoutRecord.TraitRangeExtend(applied).ToString("R", CultureInfo.InvariantCulture),
                c.GetProperty("ext").GetDouble().ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (var e in r.GetProperty("extended").EnumerateArray())
        {
            var grid = Json.Parse(e.GetProperty("g").GetRawText());
            double ext = e.GetProperty("e").GetDouble();
            Eq("extendedGrid", Canon(CellsJson(LoadoutRecord.ExtendedGrid(grid, ext))), e.GetProperty("out").GetString());
        }

        Console.WriteLine("loadout 对拍 " + n + " 项");
    }

    // ---- shared/potential.js ----
    static string Canon(object v)
    {
        if (v == null) return "null";
        if (ReferenceEquals(v, JsJson.Undefined)) return "null";   // JS 的 canon(undefined) = 'null'
        if (v is double d) return double.IsNaN(d) ? "0x7ff8000000000000" : "0x" + Bits(d).ToString("x16");
        if (v is bool b) return b ? "true" : "false";
        if (v is string s) return Quote(s);
        if (v is Delegate) return "\"fn\"";
        if (v is Professions.InstallRef) return "\"fn\"";
        if (v is HashSet<string> set)
            return "{\"__set\":[" + string.Join(",", set.OrderBy(x => x, StringComparer.Ordinal).Select(Quote)) + "]}";
        if (v is List<object> arr) return "[" + string.Join(",", arr.Select(Canon)) + "]";
        if (v is Dictionary<string, object> o)
        {
            var keys = o.Keys.Where(k => k != "raw").ToList();
            keys.Sort(StringComparer.Ordinal);
            return "{" + string.Join(",", keys.Select(k => Quote(k) + ":" + Canon(o[k]))) + "}";
        }
        return "<" + v.GetType().Name + ">";
    }

    /// <summary>把 JSON 值按 canon 口径渲染（与 JS 侧 canon 对齐）。</summary>
    static string JE(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.True: return "true";
            case JsonValueKind.False: return "false";
            case JsonValueKind.String: return Quote(e.GetString());
            case JsonValueKind.Number: return "0x" + Bits(e.GetDouble()).ToString("x16");
            case JsonValueKind.Array: return "[" + string.Join(",", e.EnumerateArray().Select(JE)) + "]";
            case JsonValueKind.Object:
                return "{" + string.Join(",", e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)
                    .Select(p => Quote(p.Name) + ":" + JE(p.Value))) + "}";
            default: return "null";
        }
    }

    static string Quote(string s)
    {        var sb = new System.Text.StringBuilder("\"");
        foreach (char ch in s)
        {
            switch (ch)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (ch < 0x20) sb.Append("\\u").Append(((int)ch).ToString("x4"));
                    else sb.Append(ch);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    static void ComparePotential(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("potential." + what + " got=" + got + " want=" + want); n++; }

        var chess = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "chess.json")));
        var effects = (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(root, "reference", "app", "data", "effects.json")));

        var c = r.GetProperty("constants");
        Eq("POTENTIAL_MIN", Potential.POTENTIAL_MIN.ToString(), c.GetProperty("POTENTIAL_MIN").GetInt32().ToString());
        Eq("POTENTIAL_MAX", Potential.POTENTIAL_MAX.ToString(), c.GetProperty("POTENTIAL_MAX").GetInt32().ToString());
        Eq("POTENTIAL_DEFAULT", Potential.POTENTIAL_DEFAULT.ToString(), c.GetProperty("POTENTIAL_DEFAULT").GetInt32().ToString());
        Eq("FULL_RANK", Potential.FULL_RANK.ToString(), c.GetProperty("FULL_RANK").GetInt32().ToString());
        Eq("CULTIVATE_MAX", Potential.CULTIVATE_MAX.ToString(), c.GetProperty("CULTIVATE_MAX").GetInt32().ToString());
        Eq("CULTIVATE_DEFAULT", Potential.CULTIVATE_DEFAULT.ToString(), c.GetProperty("CULTIVATE_DEFAULT").GetInt32().ToString());
        Eq("CULTIVATE_EFFECTS", string.Join(",", Potential.CULTIVATE_EFFECTS),
            string.Join(",", c.GetProperty("CULTIVATE_EFFECTS").EnumerateArray().Select(x => x.GetString())));

        foreach (var h in r.GetProperty("hasPotentialData").EnumerateArray())
        {
            string id = h.GetProperty("id").GetString();
            Eq("hasPotentialData(" + id + ")", Potential.HasPotentialData(chess[id]).ToString(), h.GetProperty("out").GetBoolean().ToString());
        }

        foreach (var a in r.GetProperty("atRankCases").EnumerateArray())
        {
            var rec = (Dictionary<string, object>)chess[a.GetProperty("id").GetString()];
            string got;
            string what;
            if (a.TryGetProperty("rank", out var rk)) { what = "rank" + rk.GetInt32(); got = Canon(Potential.AtRank(rec, rk.GetInt32())); }
            else if (a.TryGetProperty("potential", out var pq))
            {
                double? p = pq.ValueKind == JsonValueKind.Null ? (double?)null : pq.GetDouble();
                what = "potential" + (p.HasValue ? p.Value.ToString(CultureInfo.InvariantCulture) : "null");
                got = Canon(Potential.AtPotential(rec, p));
            }
            else { what = "strip"; got = Canon(Potential.StripPotential(rec)); }
            Eq(a.GetProperty("id").GetString() + "." + what, got, a.GetProperty("out").GetString());
        }

        foreach (var tc in r.GetProperty("talentCases").EnumerateArray())
        {
            var t = Json.Parse(tc.GetProperty("t").GetRawText());
            int rank = tc.GetProperty("rank").GetInt32();
            Eq("talentAtRank", Canon(Potential.TalentAtRank(t, rank)), tc.GetProperty("out").GetString());
        }

        Func<string, object> fx = id => effects.TryGetValue(id, out var v) ? v : null;
        foreach (var cc in r.GetProperty("cultivate").EnumerateArray())
        {
            var cv = cc.GetProperty("c").ValueKind == JsonValueKind.Null ? double.NaN : cc.GetProperty("c").GetDouble();
            var got = Potential.CultivateMul(fx, cv);
            string gs = got.HasValue ? got.Value.atk + "," + got.Value.def + "," + got.Value.hp : "null";
            var wantEl = cc.GetProperty("out");
            string ws = wantEl.ValueKind == JsonValueKind.Null ? "null"
                : wantEl.GetProperty("atk").GetDouble() + "," + wantEl.GetProperty("def").GetDouble() + "," + wantEl.GetProperty("hp").GetDouble();
            Eq("cultivateMul(" + cv + ")", gs, ws);
        }

        foreach (var cs in r.GetProperty("cultivated").EnumerateArray())
        {
            var mulEl = cs.GetProperty("mul");
            (double, double, double)? mul = mulEl.ValueKind == JsonValueKind.Null
                ? ((double, double, double)?)null
                : (mulEl.GetProperty("atk").GetDouble(), mulEl.GetProperty("def").GetDouble(), mulEl.GetProperty("hp").GetDouble());
            var stats = new Dictionary<string, object> { ["atk"] = 100.0, ["def"] = 50.0, ["maxHp"] = 1000.0, ["extra"] = "x" };
            Eq("cultivatedStats(" + cs.GetProperty("c").GetInt32() + ")", Canon(Potential.CultivatedStats(stats, mul)), cs.GetProperty("out").GetString());
        }

        foreach (var oc in r.GetProperty("opsCases").EnumerateArray())
        {
            var rec0 = (Dictionary<string, object>)chess[r.GetProperty("pick")[0].GetString()];
            var ops = oc.GetProperty("ops").ValueKind == JsonValueKind.Null ? null : Json.Parse(oc.GetProperty("ops").GetRawText());
            var got = Potential.CultivationOf(rec0, ops);
            var wantEl = oc.GetProperty("out");
            string gs = got.HasValue ? got.Value.potential + "," + got.Value.cultivate : "null";
            string ws = wantEl.ValueKind == JsonValueKind.Null ? "null"
                : wantEl.GetProperty("potential").GetDouble() + "," + wantEl.GetProperty("cultivate").GetDouble();
            Eq("cultivationOf", gs, ws);
        }

        Console.WriteLine("potential 对拍 " + n + " 项");
    }

    // ---- body.js ----
    sealed class FakeUnit : IBodyUnit
    {
        public double _x, _y;
        public HitArea? _hit;
        public string _side;
        public double x => _x;
        public double y => _y;
        public HitArea? hitArea => _hit;
        public string side => _side;
    }

    static HitArea? ParseHitArea(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null) return null;
        double w = e.GetProperty("w").GetDouble(), h = e.GetProperty("h").GetDouble();
        // JS 的 hitRect 直接读 a.dx / a.dy：字段缺失 ⇒ undefined ⇒ NaN（与 normHitArea 的 ?? 0 不同）
        double dx = e.TryGetProperty("dx", out var dxe) ? dxe.GetDouble() : double.NaN;
        double dy = e.TryGetProperty("dy", out var dye) ? dye.GetDouble() : double.NaN;
        return new HitArea(w, h, dx, dy);
    }

    static void CompareBody(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("body." + what + " got=" + got + " want=" + want); n++; }

        foreach (var c in r.GetProperty("normHitArea").EnumerateArray())
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(c.GetProperty("a").GetString());
            var got = Body.NormHitArea(dict);
            var want = ParseHitArea(c.GetProperty("out"));
            string gs = got.HasValue ? got.Value.w + "," + got.Value.h + "," + got.Value.dx + "," + got.Value.dy : "null";
            string ws = want.HasValue ? want.Value.w + "," + want.Value.h + "," + want.Value.dx + "," + want.Value.dy : "null";
            Eq("normHitArea(" + c.GetProperty("a").GetString() + ")", gs, ws);
        }

        var keySet = new HashSet<int>(r.GetProperty("keySet").EnumerateArray().Select(x => x.GetInt32()));

        int ui = 0;
        foreach (var ue in r.GetProperty("units").EnumerateArray())
        {
            var u = new FakeUnit
            {
                _x = ue.GetProperty("x").GetDouble(),
                _y = ue.GetProperty("y").GetDouble(),
                _side = ue.GetProperty("side").GetString(),
                _hit = ParseHitArea(ue.GetProperty("hitArea")),
            };
            string tag = "u" + ui + "(" + u._x + "," + u._y + "," + u._side + ")";
            ui++;
            Eq(tag + ".keys", string.Join(",", Body.BodyKeys(u)), string.Join(",", ue.GetProperty("keys").EnumerateArray().Select(x => x.GetInt32())));
            Eq(tag + ".coll", string.Join(",", Body.ColliderKeys(u)), string.Join(",", ue.GetProperty("coll").EnumerateArray().Select(x => x.GetInt32())));
            int ti = 0;
            foreach (var b in ue.GetProperty("onTile").EnumerateArray())
            {
                var (rr, cc) = TileAt(u, ti++);
                Eq(tag + ".onTile[" + (ti - 1) + "]", Body.BodyOnTile(u, rr, cc).ToString(), b.GetBoolean().ToString());
            }
            Eq(tag + ".inKeys", Body.BodyInKeys(u, keySet).ToString(), ue.GetProperty("inKeys").GetBoolean().ToString());
            Eq(tag + ".inRange", Body.BodyInRange(u, keySet).ToString(), ue.GetProperty("inRange").GetBoolean().ToString());
            ti = 0;
            foreach (var b in ue.GetProperty("inRangeTile").EnumerateArray())
            {
                var (rr, cc) = TileAt(u, ti++);
                Eq(tag + ".inRangeTile[" + (ti - 1) + "]", Body.BodyInRangeTile(u, rr, cc).ToString(), b.GetBoolean().ToString());
            }
            int di = 0;
            foreach (var d in ue.GetProperty("dist").EnumerateArray())
            {
                var (px, py) = PointAt(u, di);
                Eq(tag + ".dist[" + di + "]", Bits(Body.BodyDist(u, px, py)).ToString("x16"), Bits(d.GetDouble()).ToString("x16"));
                di++;
            }
            int ri = 0;
            foreach (var b in ue.GetProperty("inRadius").EnumerateArray())
            {
                var (px, py, rad) = RadiusAt(u, ri++);
                Eq(tag + ".inRadius[" + (ri - 1) + "]", Body.BodyInRadius(u, px, py, rad).ToString(), b.GetBoolean().ToString());
            }
            int hi = 0;
            foreach (var h in ue.GetProperty("reach").EnumerateArray())
            {
                var (rr, cc) = ReachAt(u, hi++);
                double got = Body.BodyTileReach(u, rr, cc);
                double want = h.ValueKind == JsonValueKind.Null ? double.PositiveInfinity : h.GetDouble();
                Eq(tag + ".reach[" + (hi - 1) + "]",
                    double.IsPositiveInfinity(got) ? "inf" : got.ToString("R", CultureInfo.InvariantCulture),
                    double.IsPositiveInfinity(want) ? "inf" : want.ToString("R", CultureInfo.InvariantCulture));
            }
        }
        Console.WriteLine("body 对拍 " + n + " 项");
    }

    // 与 tools/dump-body.mjs 的取样顺序一致
    static (int, int) TileAt(FakeUnit u, int i)
    {
        switch (i)
        {
            case 0: return ((int)Math.Floor(u._y + 0.5), (int)Math.Floor(u._x + 0.5));
            case 1: return (0, 0);
            case 2: return (20, 20);
            case 3: return (44, 59);
            default: return (-1, 0);
        }
    }

    static (double, double) PointAt(FakeUnit u, int i)
    {
        switch (i)
        {
            case 0: return (0, 0);
            case 1: return (10.5, 10.5);
            case 2: return (u._x + 1.5, u._y - 2.5);
            default: return (44, 59);
        }
    }

    static (double, double, double) RadiusAt(FakeUnit u, int i)
    {
        switch (i)
        {
            case 0: return (0, 0, 3);
            case 1: return (10.5, 10.5, 5);
            case 2: return (u._x + 1.5, u._y - 2.5, 1);
            default: return (44, 59, 10);
        }
    }

    static (int, int) ReachAt(FakeUnit u, int i)
    {
        switch (i)
        {
            case 0: return (0, 0);
            case 1: return (20, 20);
            default: return ((int)Math.Floor(u._y + 0.5), (int)Math.Floor(u._x + 0.5));
        }
    }

    // ---- grid.js ----
    static void CompareGrid(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("grid." + what + " got=" + got + " want=" + want); n++; }

        var rows = r.GetProperty("rows").EnumerateArray().Select(x => x.GetString()).ToArray();
        var rect = r.GetProperty("rect");
        var g = new Grid(rows, null,
            rect.GetProperty("r0").GetInt32(), rect.GetProperty("r1").GetInt32(),
            rect.GetProperty("c0").GetInt32(), rect.GetProperty("c1").GetInt32());

        foreach (var o in r.GetProperty("obstacles").GetProperty("blocks").EnumerateArray())
            g.SetObstacle(o[0].GetInt32(), o[1].GetInt32(), true);
        foreach (var o in r.GetProperty("obstacles").GetProperty("crates").EnumerateArray())
            g.SetObstacle(o[0].GetInt32(), o[1].GetInt32(), true, "crate");

        // tiles
        foreach (var t in r.GetProperty("tiles").EnumerateArray())
        {
            int rr = t[0].GetInt32(), cc = t[1].GetInt32();
            var got = g.Tile(rr, cc);
            Eq("tile(" + rr + "," + cc + ")",
                got.glyph + "|" + got.key + "|" + got.height + "|" + got.build + "|" + got.pass + "|" + (got.terrain ?? "-") + "|" + (got.special ?? "-"),
                t[2].GetString() + "|" + t[3].GetString() + "|" + t[4].GetString() + "|" + t[5].GetString() + "|" + t[6].GetString() + "|" +
                (t[7].ValueKind == JsonValueKind.Null ? "-" : t[7].GetString()) + "|" + (t[8].ValueKind == JsonValueKind.Null ? "-" : t[8].GetString()));
        }

        foreach (var f in r.GetProperty("flags").EnumerateArray())
        {
            int rr = f.GetProperty("r").GetInt32(), cc = f.GetProperty("c").GetInt32();
            string key = "flags(" + rr + "," + cc + ")";
            Eq(key, string.Join(",", new[]
            {
                g.GroundPassable(rr, cc).ToString(), g.GroundPassable(rr, cc, true).ToString(),
                g.Walkable(rr, cc).ToString(), g.Walkable(rr, cc, true).ToString(),
                g.FlyPassable(rr, cc).ToString(), g.CanStand(rr, cc).ToString(), g.CanStand(rr, cc, true).ToString(),
                g.IsLow(rr, cc).ToString(), g.Blockable(rr, cc).ToString(),
                g.IsObstacle(rr, cc).ToString(), g.IsCrate(rr, cc).ToString(), g.IsBlocked(rr, cc).ToString(),
            }), string.Join(",", new[]
            {
                f.GetProperty("gp").GetBoolean(), f.GetProperty("gpi").GetBoolean(), f.GetProperty("wk").GetBoolean(),
                f.GetProperty("wki").GetBoolean(), f.GetProperty("fp").GetBoolean(), f.GetProperty("cs").GetBoolean(),
                f.GetProperty("csr").GetBoolean(), f.GetProperty("low").GetBoolean(), f.GetProperty("blk").GetBoolean(),
                f.GetProperty("obs").GetBoolean(), f.GetProperty("crate").GetBoolean(), f.GetProperty("hard").GetBoolean(),
            }.Select(x => x.ToString())));
        }

        foreach (var fld in r.GetProperty("fields").EnumerateArray())
        {
            int er = fld.GetProperty("er").GetInt32(), ec = fld.GetProperty("ec").GetInt32();
            var f = g.FlowField(er, ec);
            Eq("field(" + er + "," + ec + ").dist", JoinInts(f.dist), JoinInts(fld.GetProperty("dist").EnumerateArray().Select(x => x.GetInt32())));
            Eq("field(" + er + "," + ec + ").next", JoinInts(f.next), JoinInts(fld.GetProperty("next").EnumerateArray().Select(x => x.GetInt32())));
            Eq("field(" + er + "," + ec + ").cost", JoinInts(f.cost), JoinInts(fld.GetProperty("cost").EnumerateArray().Select(x => x.GetInt32())));
            Eq("field(" + er + "," + ec + ").deep", JoinInts(f.deep), JoinInts(fld.GetProperty("deep").EnumerateArray().Select(x => x.GetInt32())));
            Eq("field(" + er + "," + ec + ").official", JoinInts(f.official), JoinInts(fld.GetProperty("official").EnumerateArray().Select(x => x.GetInt32())));
            Eq("field(" + er + "," + ec + ").pen", JoinInts(f.pen), JoinInts(fld.GetProperty("pen").EnumerateArray().Select(x => x.GetInt32())));
            int idx = 0;
            for (int rr = rect.GetProperty("r0").GetInt32(); rr <= rect.GetProperty("r1").GetInt32(); rr++)
            for (int cc = rect.GetProperty("c0").GetInt32(); cc <= rect.GetProperty("c1").GetInt32(); cc++)
            {
                double want = fld.GetProperty("len")[idx].ValueKind == JsonValueKind.Null
                    ? double.PositiveInfinity : fld.GetProperty("len")[idx].GetDouble();
                double got = g.FieldLength(f, rr * Constants.COLS + cc);
                if (!(double.IsPositiveInfinity(want) && double.IsPositiveInfinity(got)) && got != want)
                    Fail("field(" + er + "," + ec + ").len[" + idx + "] got=" + got + " want=" + want);
                idx++; n++;
            }
        }

        foreach (var p in r.GetProperty("paths").EnumerateArray())
        {
            int sr = p.GetProperty("sr").GetInt32(), sc = p.GetProperty("sc").GetInt32();
            int er = p.GetProperty("er").GetInt32(), ec = p.GetProperty("ec").GetInt32();
            var wp = g.Waypoints(sr, sc, er, ec);
            Eq("waypoints(" + sr + "," + sc + "→" + er + "," + ec + ")", ws(wp), ws(ParseCells(p.GetProperty("wp"))));
            var fp = g.FindPath(sr, sc, er, ec);
            Eq("findPath(" + sr + "," + sc + "→" + er + "," + ec + ")", ws(fp), ws(ParseCells(p.GetProperty("fp"))));
        }

        foreach (var bp in r.GetProperty("bres").EnumerateArray())
        {
            var a = bp.GetProperty("a"); var b = bp.GetProperty("b");
            var ca = new Cell(a[0].GetInt32(), a[1].GetInt32());
            var cb = new Cell(b[0].GetInt32(), b[1].GetInt32());
            Eq("bresenhamTiles", ws(Grid.BresenhamTiles(ca, cb)),
                ws(bp.GetProperty("out").EnumerateArray().Select(x => new Cell(x[0].GetInt32(), x[1].GetInt32())).ToList()));
            Eq("segmentTiles", ws(Grid.SegmentTiles(ca, cb)),
                ws(bp.GetProperty("seg").EnumerateArray().Select(x => new Cell(x[0].GetInt32(), x[1].GetInt32())).ToList()));
        }

        foreach (var cl in r.GetProperty("clears").EnumerateArray())
        {
            var pp = cl.GetProperty("p");
            bool got = g.StraightClear(cl.GetProperty("x").GetDouble(), cl.GetProperty("y").GetDouble(),
                new Cell(pp[0].GetInt32(), pp[1].GetInt32()));
            Eq("straightClear", got.ToString(), cl.GetProperty("out").GetBoolean().ToString());
        }

        foreach (var kind in new[] { "start", "end", "telin", "telout" })
            Eq("specialTiles(" + kind + ")", ws(g.SpecialTiles(kind)),
                ws(r.GetProperty("specials").GetProperty(kind).EnumerateArray().Select(x => new Cell(x[0].GetInt32(), x[1].GetInt32())).ToList()));

        Eq("OBSTACLE_COST", Grid.OBSTACLE_COST.ToString(), r.GetProperty("depthCode").GetProperty("OBSTACLE_COST").GetInt32().ToString());
        Eq("OB_BLOCK", Grid.OB_BLOCK.ToString(), r.GetProperty("depthCode").GetProperty("OB_BLOCK").GetInt32().ToString());
        Eq("OB_CRATE", Grid.OB_CRATE.ToString(), r.GetProperty("depthCode").GetProperty("OB_CRATE").GetInt32().ToString());

        Console.WriteLine("grid 对拍 " + n + " 项");
    }

    static string JoinInts(IEnumerable<int> xs) => string.Join(",", xs);
    static string ws(List<Cell> cells) => cells == null ? "null" : string.Join(";", cells.Select(c => c.r + "," + c.c));
    static List<Cell> ParseCells(JsonElement e) => e.ValueKind == JsonValueKind.Null
        ? null
        : e.EnumerateArray().Select(x => new Cell(x[0].GetInt32(), x[1].GetInt32())).ToList();

    // ---- dir.js ----
    static string DirStr(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.Null) return null;
        string s = e.GetString();
        return s == "__undef" ? null : s;
    }

    static string CellStr(JsonElement e)
    {
        if (e.ValueKind == JsonValueKind.String) return e.GetString();
        if (e.ValueKind != JsonValueKind.Array) return "<non-cell>";
        return e[0].GetInt32() + "," + e[1].GetInt32();
    }

    static string ToStr(Cell v) => v.r + "," + v.c;

    static void CompareDir(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;
        int n = 0;
        void Eq(string what, string got, string want) { if (got != want) Fail("dir." + what + " got=" + got + " want=" + want); n++; }

        var dirs = new List<string> { "UP", "RIGHT", "DOWN", "LEFT" };
        _ = dirs;

        Eq("DIRS", string.Join(",", Dir.DIRS), string.Join(",", r.GetProperty("DIRS").EnumerateArray().Select(x => x.GetString())));
        Eq("DEFAULT_DIR", Dir.DEFAULT, r.GetProperty("DEFAULT_DIR").GetString());

        foreach (var c in r.GetProperty("isDir").EnumerateArray())
            Eq("isDir(" + DirStr(c.GetProperty("d")) + ")", Dir.IsDir(DirStr(c.GetProperty("d"))).ToString(),
                c.GetProperty("out").GetBoolean().ToString());

        foreach (var c in r.GetProperty("normDir").EnumerateArray())
            Eq("normDir(" + DirStr(c.GetProperty("d")) + ")", Dir.Norm(DirStr(c.GetProperty("d"))), c.GetProperty("out").GetString());

        foreach (var c in r.GetProperty("normDirFallback").EnumerateArray())
        {
            string f = DirStr(c.GetProperty("f"));
            Eq("normDir(junk," + f + ")", Dir.Norm("junk", f), c.GetProperty("out").GetString());
        }

        foreach (var c in r.GetProperty("normDirNum").EnumerateArray())
        {
            string ns = c.GetProperty("n").GetString();
            double v = ns == "NaN" ? double.NaN : ns == "Infinity" ? double.PositiveInfinity : ns == "-Infinity" ? double.NegativeInfinity : double.Parse(ns, CultureInfo.InvariantCulture);
            Eq("normDirNum(" + ns + ")", Dir.Norm(v), c.GetProperty("out").GetString());
        }

        foreach (var c in r.GetProperty("dirVec").EnumerateArray())
            Eq("dirVec", ToStr(Dir.Vec(DirStr(c.GetProperty("d")))), CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("rotate").EnumerateArray())
            Eq("rotate", ToStr(Dir.RotateOffset(c.GetProperty("dr").GetInt32(), c.GetProperty("dc").GetInt32(), DirStr(c.GetProperty("d")))),
                CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("toLocal").EnumerateArray())
            Eq("toLocal", ToStr(Dir.ToLocal(c.GetProperty("ar").GetInt32(), c.GetProperty("ac").GetInt32(), DirStr(c.GetProperty("d")))),
                CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("hSign").EnumerateArray())
            Eq("hSign", Dir.HSign(DirStr(c.GetProperty("d"))).ToString(), c.GetProperty("out").GetInt32().ToString());

        foreach (var c in r.GetProperty("mirror").EnumerateArray())
            Eq("mirror", Dir.Mirror(DirStr(c.GetProperty("d"))), c.GetProperty("out").GetString());

        foreach (var c in r.GetProperty("opposite").EnumerateArray())
            Eq("opposite", Dir.Opposite(DirStr(c.GetProperty("d"))), c.GetProperty("out").GetString());

        foreach (var c in r.GetProperty("perpendicular").EnumerateArray())
            Eq("perpendicular", Dir.Perpendicular(DirStr(c.GetProperty("a")), DirStr(c.GetProperty("b"))).ToString(),
                c.GetProperty("out").GetBoolean().ToString());

        foreach (var c in r.GetProperty("fromDelta").EnumerateArray())
            Eq("fromDelta", Dir.FromDelta(c.GetProperty("r").GetInt32(), c.GetProperty("c").GetInt32()), c.GetProperty("out").GetString());

        foreach (var c in r.GetProperty("fromDeltaFallback").EnumerateArray())
            Eq("fromDeltaFallback", Dir.FromDelta(c.GetProperty("r").GetInt32() * 0, c.GetProperty("c").GetInt32() * 0, "UP"), c.GetProperty("out").GetString());

        foreach (var c in r.GetProperty("offsetTile").EnumerateArray())
            Eq("offsetTile", ToStr(Dir.OffsetTile(5, 7, c.GetProperty("dr").GetInt32(), c.GetProperty("dc").GetInt32(), DirStr(c.GetProperty("d")))),
                CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("frontOf").EnumerateArray())
            Eq("frontOf", ToStr(Dir.FrontOf(5, 7, DirStr(c.GetProperty("d")), c.GetProperty("k").GetInt32())), CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("localOrder").EnumerateArray())
            Eq("localOrder", ToStr(Dir.LocalOrder(c.GetProperty("r").GetInt32(), c.GetProperty("c").GetInt32(), DirStr(c.GetProperty("d")))),
                CellStr(c.GetProperty("out")));

        foreach (var c in r.GetProperty("localBefore").EnumerateArray())
        {
            var a = c.GetProperty("a"); var b = c.GetProperty("b");
            Cell av = new Cell(a[0].GetInt32(), a[1].GetInt32());
            Cell? bv = b.ValueKind == JsonValueKind.Null ? (Cell?)null : new Cell(b[0].GetInt32(), b[1].GetInt32());
            Eq("localBefore", Dir.LocalBefore(av, bv).ToString(), c.GetProperty("out").GetBoolean().ToString());
        }

        Console.WriteLine("dir 对拍 " + n + " 项");
    }

    // ---- detmath / rng：按 64 位位模式比较 ----
    static ulong Bits(double x) => unchecked((ulong)BitConverter.DoubleToInt64Bits(x));
    static double FromBits(string hex) => BitConverter.Int64BitsToDouble(unchecked((long)ulong.Parse(hex.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)));

    static void CompareMath(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var r = doc.RootElement;

        int n = 0;
        foreach (var c in r.GetProperty("hypot").EnumerateArray())
        {
            double got = DetMath.Hypot(FromBits(c.GetProperty("x").GetString()), FromBits(c.GetProperty("y").GetString()));
            CheckBits("hypot", got, c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("roundHalfEven").EnumerateArray())
        {
            CheckBits("roundHalfEven", DetMath.RoundHalfEven(FromBits(c.GetProperty("x").GetString())), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("powi").EnumerateArray())
        {
            CheckBits("powi", DetMath.Powi(FromBits(c.GetProperty("x").GetString()), c.GetProperty("n").GetDouble()), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("sin").EnumerateArray())
        {
            CheckBits("sin", DetMath.Sin(FromBits(c.GetProperty("x").GetString())), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("cos").EnumerateArray())
        {
            CheckBits("cos", DetMath.Cos(FromBits(c.GetProperty("x").GetString())), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("atan2").EnumerateArray())
        {
            CheckBits("atan2", DetMath.Atan2(FromBits(c.GetProperty("y").GetString()), FromBits(c.GetProperty("x").GetString())), c.GetProperty("out").GetString());
            n++;
        }
        foreach (var c in r.GetProperty("rng").EnumerateArray())
        {
            var rng = Rng.Create(c.GetProperty("seed").GetDouble());
            int i = 0;
            foreach (var b in c.GetProperty("seq").EnumerateArray())
            {
                CheckBits("rng[" + i + "]", rng.Next(), b.GetString());
                i++; n++;
            }
            Check("rng.state", rng.State(), c.GetProperty("state").GetDouble());
            n++;
        }
        foreach (var c in r.GetProperty("deriveSeed").EnumerateArray())
        {
            Check("deriveSeed", Rng.DeriveSeed(c.GetProperty("seed").GetDouble(), c.GetProperty("salt").GetString()),
                c.GetProperty("out").GetDouble());
            n++;
        }
        Console.WriteLine("math 对拍 " + n + " 项");
    }

    static void CheckBits(string path, double got, string wantHex)
    {
        ulong want = ulong.Parse(wantHex.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        ulong g = Bits(got);
        if (g == want) return;
        Fail(path + " got=0x" + g.ToString("x16") + " want=" + wantHex);
    }

    static void CompareType(Type t, JsonElement obj, string path)
    {
        foreach (var p in obj.EnumerateObject())
        {
            if (p.Name.StartsWith("__", StringComparison.Ordinal)) continue;
            string here = path + "." + p.Name;
            if (p.Value.ValueKind == JsonValueKind.Object)
            {
                var nested = t.GetNestedType(p.Name, BindingFlags.Public | BindingFlags.Static);
                if (nested != null) { CompareType(nested, p.Value, here); continue; }
                var dictField = t.GetField(p.Name, BindingFlags.Public | BindingFlags.Static);
                if (dictField != null && dictField.GetValue(null) is IDictionary<string, double> d)
                {
                    foreach (var kv in p.Value.EnumerateObject())
                    {
                        if (!d.TryGetValue(kv.Name, out double got)) { Fail(here + "[" + kv.Name + "] 缺失"); continue; }
                        Check(here + "[" + kv.Name + "]", got, kv.Value.GetDouble());
                    }
                    continue;
                }
                Console.WriteLine("跳过 " + here + "（C# 无对应成员）");
                continue;
            }
            if (p.Value.ValueKind == JsonValueKind.Array)
            {
                var f = t.GetField(p.Name, BindingFlags.Public | BindingFlags.Static);
                if (f == null) { Fail(here + " 缺失数组"); continue; }
                var arr = (Array)f.GetValue(null);
                var items = new List<JsonElement>(p.Value.EnumerateArray());
                if (arr == null || arr.Length != items.Count) { Fail(here + " 长度不一致"); continue; }
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].ValueKind == JsonValueKind.String)
                        CheckStr(here + "[" + i + "]", (string)arr.GetValue(i), items[i].GetString());
                    else
                        Check(here + "[" + i + "]", Convert.ToDouble(arr.GetValue(i), CultureInfo.InvariantCulture), items[i].GetDouble());
                }
                continue;
            }
            if (p.Value.ValueKind == JsonValueKind.String)
            {
                var f = t.GetField(p.Name, BindingFlags.Public | BindingFlags.Static);
                if (f == null) { Fail(here + " 缺失"); continue; }
                CheckStr(here, (string)f.GetValue(null), p.Value.GetString());
                continue;
            }
            {
                var f = t.GetField(p.Name, BindingFlags.Public | BindingFlags.Static);
                if (f == null) { Fail(here + " 缺失"); continue; }
                Check(here, Convert.ToDouble(f.GetValue(null), CultureInfo.InvariantCulture), p.Value.GetDouble());
            }
        }
    }

    // ---- professions.js ----
    /// <summary>JSON → JS 形状的 object（数字 = double，对象 = Dictionary，数组 = List&lt;object&gt;）。</summary>
    static object J(JsonElement e)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Null:
            case JsonValueKind.Undefined: return null;
            case JsonValueKind.True: return true;
            case JsonValueKind.False: return false;
            case JsonValueKind.Number: return e.GetDouble();
            case JsonValueKind.String: return e.GetString();
            case JsonValueKind.Array:
            {
                var arr = new List<object>();
                foreach (var x in e.EnumerateArray()) arr.Add(J(x));
                return arr;
            }
            case JsonValueKind.Object:
            {
                var d = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var p in e.EnumerateObject()) d[p.Name] = J(p.Value);
                return d;
            }
            default: return null;
        }
    }

    static void CompareProfessions(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;

        var known = root.GetProperty("known").EnumerateArray().Select(x => x.GetString()).ToList();
        if (!known.SequenceEqual(Professions.KNOWN_SUBPROFESSIONS))
            Fail("professions.known got=" + string.Join(",", Professions.KNOWN_SUBPROFESSIONS) + " want=" + string.Join(",", known));

        int n = 0;
        foreach (var c in root.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var def = J(c.GetProperty("def")) as Dictionary<string, object> ?? new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, object> kit = null;
            if (c.TryGetProperty("kit", out var ke) && ke.ValueKind == JsonValueKind.Object)
                kit = J(ke) as Dictionary<string, object>;
            string want = c.GetProperty("out").GetString();
            var prof = Professions.ResolveProfile(def, kit);
            string got = Canon(prof);
            if (got != want) Fail("professions." + name + "\n  got=" + got + "\n want=" + want);
            // ToProfile 是运行时的读面：只校验它把扁平表照原样装进 UnitProfile 的那几个关键字段
            var up = Professions.ToProfile(prof);
            CheckStr("professions." + name + ".attack", up.attack, prof.TryGetValue("attack", out var av) ? av as string : null);
            CheckStr("professions." + name + ".dmgType", up.dmgType, prof.TryGetValue("dmgType", out var dv) ? dv as string : null);
            CheckStr("professions." + name + ".projectile", up.projectile, prof.TryGetValue("projectile", out var pv) ? pv as string : null);
            Check("professions." + name + ".canHitFly", up.canHitFly ? 1 : 0, Json.Truthy(prof.TryGetValue("canHitFly", out var fv) ? fv : null) ? 1 : 0);
            CheckStr("professions." + name + ".installName", up.installName, prof.TryGetValue("install", out var iv) && iv is Professions.InstallRef ir ? ir.name : null);
            n++;
        }
        Console.WriteLine("professions: " + n + " checks");
    }

    // ---- battle/players.js ----
    static Dictionary<string, object> PlayersDataTables(string root)
    {
        var dir = Path.Combine(root, "reference", "app", "data");
        object Load(string f) => Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Load("chess.json"),
            ["enemies"] = Load("enemies.json"),
            ["tokens"] = Load("tokens.json"),
            ["stages"] = Load("stages.json"),
            ["waves"] = Load("waves.json"),
            ["backups"] = Load("backups.json"),
            ["effects"] = Load("effects.json"),
            ["bonds"] = Load("bonds.json"),
            ["items"] = Load("items.json"),
            ["garrisons"] = Load("garrisons.json"),
            ["bands"] = Load("bands.json"),
        };
    }

    static List<object> L2(params object[] xs) => new List<object>(xs);

    static List<object> NumPair(double a, double b) => L2(a, b);

    static Dictionary<string, object> PlayerUnitSnap(Unit u)
    {
        var b = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var k in new[] { "maxHp", "atk", "def", "res", "aspd", "bat", "blockCnt", "spRecovery",
                     "tauntLevel", "massLevel", "hpRecoveryPerSec", "cost", "respawnTime" })
            b[k] = u.@base.TryGetValue(k, out var v) ? v : 0.0;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = (double)u.id, ["side"] = u.side, ["kind"] = u.kind, ["defId"] = u.defId, ["name"] = u.name,
            ["ownerId"] = u.ownerId, ["uid"] = u.uid, ["skin"] = u.skin,
            ["x"] = u.x, ["y"] = u.y, ["tileR"] = (double)u.tileR, ["tileC"] = (double)u.tileC, ["dir"] = u.dir,
            ["alive"] = u.alive, ["deployed"] = u.deployed, ["hp"] = u.hp,
            ["base"] = b,
            ["rangeGrid"] = u.rangeGrid,
            ["items"] = u.items ?? new List<object>(),
            ["carry"] = u.carry,
        };
    }

    static Dictionary<string, object> PlayerSnap(Battle b, PlayerState ps)
    {
        var per = b._perPlayer.TryGetValue(ps.playerId == null ? "" : Convert.ToString(ps.playerId, CultureInfo.InvariantCulture), out var st)
            ? new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = st.killed, ["total"] = st.total, ["leaked"] = st.leaked, ["perfect"] = st.perfect,
                ["killedInTotal"] = st.killedInTotal, ["leakedInTotal"] = st.leakedInTotal,
                ["layerGains"] = st.layerGains, ["coins"] = st.coins, ["damageDealt"] = st.damageDealt,
                ["bossDamage"] = st.bossDamage, ["healingDone"] = st.healingDone, ["deaths"] = st.deaths,
                ["unitsEnd"] = st.unitsEnd, ["unitStats"] = st.unitStats,
            }
            : null;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["playerId"] = ps.playerId, ["seat"] = ps.seat, ["side"] = ps.side, ["colOffset"] = ps.colOffset,
            ["rowOffset"] = ps.rowOffset.HasValue ? (object)ps.rowOffset.Value : null,
            ["coords"] = ps.coords, ["mirror"] = ps.mirror, ["facing"] = ps.facing, ["dir"] = ps.dir, ["half"] = ps.half,
            ["dp"] = ps.dp, ["bandId"] = ps.bandId, ["lpForBoss"] = ps.lpForBoss,
            ["morphPairing"] = ps.morphPairing,
            ["bonds"] = ps.bonds ?? new Dictionary<string, object>(StringComparer.Ordinal),
            ["playerEffects"] = ps.playerEffects ?? new List<object>(),
            ["units"] = ps.units.Select(x => (object)PlayerUnitSnap(x)).ToList(),
            ["per"] = per,
            ["totals"] = new Dictionary<string, object>
            {
                ["units"] = (double)b.units.Count, ["allies"] = (double)b.allyUnits.Count, ["idSeq"] = (double)b._idSeq,
            },
        };
    }

    static Battle PlayersBattle(string kind, SimData.DataSource ds)
    {
        var b = new Battle { kind = kind, rect = null, data = ds };
        b.flags["dpInit"] = 10.0;
        return b;
    }

    static Dictionary<string, object> MapProbe(Battle b, PlayerState ps)
    {
        var tiles = new List<object>();
        foreach (var row in new[] { -1.0, 0.0, 1.0, 2.0, 7.0, 8.0, 9.0, 10.0, 12.0, 13.0, 18.0 })
            foreach (var col in new[] { 0.0, 2.0, 5.0, 10.0, 18.0, 20.0 })
                tiles.Add(NumPair(b.MapTile(ps, row, col)[0], b.MapTile(ps, row, col)[1]));
        { var t = b.MapTile(ps, 10, 4, true); tiles.Add(NumPair(t[0], t[1])); }
        var dirs = new List<object>();
        foreach (var d in new[] { null, "UP", "RIGHT", "DOWN", "LEFT", "nope" }) dirs.Add(b.MapDir(ps, d));
        dirs.Add(b.MapDir(ps, "RIGHT", true));
        var own = new List<object>();
        var field = new List<object>();
        for (int r = 0; r < 19; r++)
            for (int c = 0; c < 21; c++)
            {
                if (b.OnOwnBoard(ps, r, c)) own.Add(NumPair(r, c));
                if (b.OnFieldBoard(r, c)) field.Add(NumPair(r, c));
            }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["tiles"] = tiles, ["dirs"] = dirs, ["own"] = own, ["field"] = field,
        };
    }

    static void ComparePlayers(string root, string path)
    {
        var ds = new SimData.DataSource(PlayersDataTables(root), null);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rootEl = doc.RootElement;
        int n = 0;
        foreach (var c in rootEl.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            string kindOf = c.GetProperty("kindOf").GetString();
            string kind = c.GetProperty("battleKind").GetString();
            string want = c.GetProperty("out").GetString();
            var b = PlayersBattle(kind, ds);
            object got;
            switch (kindOf)
            {
                case "add":
                {
                    var input = J(c.GetProperty("input")) as Dictionary<string, object>;
                    if (c.TryGetProperty("extra", out var ex) && ex.ValueKind == JsonValueKind.Object)
                    {
                        var exObj = J(ex) as Dictionary<string, object>;
                        if (exObj != null && exObj.TryGetValue("opts", out var oo) && oo is Dictionary<string, object> opts
                            && opts.TryGetValue("morphPairing", out var mp))
                            b.opts["morphPairing"] = mp;
                    }
                    b.AddPlayer(input);
                    got = PlayerSnap(b, b.players[0]);
                    break;
                }
                case "multi":
                {
                    foreach (var input in c.GetProperty("inputs").EnumerateArray())
                        b.AddPlayer(J(input) as Dictionary<string, object>);
                    got = new Dictionary<string, object>
                    {
                        ["players"] = b.players.Select(ps => (object)PlayerSnap(b, ps)).ToList(),
                    };
                    break;
                }
                case "map":
                {
                    b.AddPlayer(J(c.GetProperty("input")) as Dictionary<string, object>);
                    got = MapProbe(b, b.players[0]);
                    break;
                }
                default:
                {
                    b.AddPlayer(new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p1", ["side"] = "L" });
                    b.AddPlayer(new Dictionary<string, object>(StringComparer.Ordinal) { ["playerId"] = "p2", ["side"] = "R" });
                    var both = new List<object>();
                    for (int r = 7; r < 15; r++)
                        for (int cc = 0; cc < 21; cc++)
                            if (b.OnFieldBoard(r, cc)) both.Add(NumPair(r, cc));
                    got = both;
                    break;
                }
            }
            string gotStr = Canon(got);
            if (gotStr != want) Fail("players." + name + "\n  got=" + gotStr + "\n want=" + want);
            n++;
        }
        Console.WriteLine("players: " + n + " checks");
    }

    // ---- battle/status.js + blocking.js ----
    static Grid StatusGrid()
    {
        var legend = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["."] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["height"] = "LOW", ["build"] = "ALL", ["pass"] = "ALL",
            },
            ["#"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["height"] = "LOW", ["build"] = "NONE", ["pass"] = "NONE",
            },
        };
        var rows = new string[Constants.ROWS];
        for (int i = 0; i < rows.Length; i++) rows[i] = new string('.', Constants.COLS);
        // 围墙格 (9, 5)：换成另一种字形，才不会与别的格共用同一份 TileInfo
        var fenced = rows[9].ToCharArray();
        fenced[5] = '#';
        rows[9] = new string(fenced);
        return new Grid(rows, legend, 0, 18, 0, 20);
    }

    static double SpecNum(Dictionary<string, object> spec, string k, double d)
        => spec != null && spec.TryGetValue(k, out var v) && v is double x ? x : d;

    static Unit MakeStatusUnit(Battle b, Dictionary<string, object> spec)
    {
        int id = ++b._idSeq;
        var immune = new HashSet<string>(StringComparer.Ordinal);
        if (spec != null && spec.TryGetValue("immune", out var im) && im is List<object> il)
            foreach (var x in il) immune.Add(Convert.ToString(x, CultureInfo.InvariantCulture));
        var def = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["immune"] = immune,
            ["stats"] = new Dictionary<string, object>(StringComparer.Ordinal),
        };
        var baseStats = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["maxHp"] = SpecNum(spec, "maxHp", 100), ["atk"] = 10, ["def"] = 0, ["res"] = 0, ["aspd"] = 100, ["bat"] = 1,
            ["blockCnt"] = SpecNum(spec, "blockCnt", 1), ["moveSpeed"] = 1, ["spRecovery"] = 1, ["tauntLevel"] = 0,
            ["massLevel"] = SpecNum(spec, "massLevel", 0), ["hpRecoveryPerSec"] = 0, ["cost"] = 0, ["respawnTime"] = 0,
        };
        string side = spec != null && spec.TryGetValue("side", out var sv) ? sv as string : null;
        string kind = spec != null && spec.TryGetValue("kind", out var kv) ? kv as string : null;
        string motion = spec != null && spec.TryGetValue("motion", out var mv) ? mv as string : null;
        var u = new Unit(new UnitInit
        {
            id = id, side = side ?? "enemy", kind = kind ?? "enemy", def = def, defId = "d" + id, name = "u",
            x = SpecNum(spec, "x", 5), y = SpecNum(spec, "y", 5),
            tileR = (int)SpecNum(spec, "tileR", 5), tileC = (int)SpecNum(spec, "tileC", 5),
            dir = "RIGHT", baseStats = baseStats, motion = motion ?? "WALK",
        });
        u.alive = !(spec != null && spec.TryGetValue("alive", out var al) && al is bool alb && !alb);
        u.deployed = !(spec != null && spec.TryGetValue("deployed", out var dp) && dp is bool dpb && !dpb);
        u.ground = !(spec != null && spec.TryGetValue("ground", out var gr) && gr is bool grb && !grb);
        u.profile = new UnitProfile { dmgType = "phys" };
        u.hp = SpecNum(spec, "hp", u.s.maxHp);
        if (spec != null && spec.TryGetValue("flags", out var fl) && fl is Dictionary<string, object> fd)
            b.AddBuff(u, new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["key"] = "unitflags", ["flags"] = fd, ["persist"] = true, ["allowDead"] = true,
            });
        b.units.Add(u);
        return u;
    }

    static Dictionary<string, object> StatusBuffSnap(Buff x)
    {
        object mods = null;
        if (x.mods != null)
        {
            var md = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in x.mods) md[kv.Key] = kv.Value;
            mods = md;
        }
        object flags = null;
        if (x.flags != null)
        {
            var fd = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in x.flags) fd[kv.Key] = kv.Value;
            flags = fd;
        }
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["key"] = x.key, ["stacks"] = (double)x.stacks, ["maxStacks"] = (double)x.maxStacks,
            ["timeLeft"] = x.timeLeft, ["duration"] = x.duration, ["refresh"] = x.refresh,
            ["status"] = x.status, ["visible"] = x.Visible, ["mods"] = mods, ["flags"] = flags,
            ["shield"] = x.shield, ["shieldHits"] = x.shieldHits, ["data"] = x.data ?? new Dictionary<string, object>(),
            ["interval"] = x.interval, ["persist"] = x.persist,
        };
    }

    static Dictionary<string, object> StatusUnitSnap(Unit u)
    {
        var flags = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in u.s.flags) flags[kv.Key] = kv.Value;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = (double)u.id, ["side"] = u.side, ["kind"] = u.kind, ["hp"] = u.hp,
            ["alive"] = u.alive, ["deployed"] = u.deployed, ["flags"] = flags,
            ["massLevel"] = u.s.massLevel, ["blockCnt"] = u.s.blockCnt, ["blockRadiusScale"] = u.s.blockRadiusScale,
            ["blockedBy"] = u.blockedBy != null ? (object)(double)u.blockedBy.id : null,
            ["blocking"] = u.blocking.Select(x => (object)(double)x.id).ToList(),
            ["buffs"] = u.buffs.Select(x => (object)StatusBuffSnap(x)).ToList(),
        };
    }

    static Dictionary<string, object> StatusDesc(Dictionary<string, object> d)
    {
        if (d == null) return null;
        var o = new Dictionary<string, object>(d, StringComparer.Ordinal);
        if (o.TryGetValue("onTick", out var ot) && ot is string ots && ots == "count")
            o["onTick"] = (BuffHook)((buff, battle, unit) =>
                ((Battle)battle).Ev(new List<object> { "tick", buff.key, buff.tickDt }));
        if (o.TryGetValue("onExpire", out var oe) && oe is string oes && oes == "count")
            o["onExpire"] = (BuffHook)((buff, battle, unit) =>
                ((Battle)battle).Ev(new List<object> { "expire", buff.key }));
        return o;
    }

    static void CompareStatus(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var rootEl = doc.RootElement;
        int n = 0;
        foreach (var c in rootEl.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var b = new Battle { time = 10, rect = new Rect(0, 18, 0, 20), grid = StatusGrid() };
            foreach (var s in c.GetProperty("unitSpecs").EnumerateArray())
                MakeStatusUnit(b, J(s) as Dictionary<string, object>);
            foreach (var u in b.units)
                if (u.side != "enemy" && u.deployed) b._occ[u.tileR * Constants.COLS + u.tileC] = u;
            if (c.GetProperty("setup").ValueKind == JsonValueKind.String && c.GetProperty("setup").GetString() == "status.beforeHook")
            {
                b.On("beforeStatus", (ctx, _) =>
                {
                    var cd = ctx as Dictionary<string, object>;
                    string st = cd != null && cd.TryGetValue("status", out var sv) ? sv as string : null;
                    if (st == "slow") { cd["duration"] = 2.5; cd["value"] = 0.7; }
                    if (st == "fear") cd["cancel"] = true;
                });
            }
            var outs = new List<object>();
            foreach (var op in c.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object res = null;
                switch (kind)
                {
                    case "add":
                    {
                        var r = b.AddBuff(b.units[op.GetProperty("u").GetInt32()],
                            StatusDesc(J(op.GetProperty("desc")) as Dictionary<string, object>));
                        res = r == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["key"] = r.key, ["timeLeft"] = r.timeLeft, ["duration"] = r.duration,
                            ["stacks"] = (double)r.stacks, ["status"] = r.status,
                        };
                        break;
                    }
                    case "remove":
                    {
                        var u = b.units[op.GetProperty("u").GetInt32()];
                        res = op.TryGetProperty("index", out var ix)
                            ? b.RemoveBuff(u, u.buffs[ix.GetInt32()])
                            : b.RemoveBuff(u, op.GetProperty("key").GetString());
                        break;
                    }
                    case "status":
                    {
                        var u = b.units[op.GetProperty("u").GetInt32()];
                        var opts = new StatusOpts();
                        if (op.TryGetProperty("opts", out var oe) && oe.ValueKind == JsonValueKind.Object)
                        {
                            var od = J(oe) as Dictionary<string, object>;
                            if (od.TryGetValue("duration", out var du) && du is double dud) opts.duration = dud;
                            if (od.TryGetValue("value", out var va) && va is double vad) opts.value = vad;
                            if (od.TryGetValue("force", out var fo)) opts.force = Json.Truthy(fo);
                            if (od.TryGetValue("refresh", out var rf)) opts.refresh = rf as string;
                            if (od.TryGetValue("point", out var pt)) opts.point = pt;
                            if (od.TryGetValue("resistApplied", out var ra)) opts.resistApplied = Json.Truthy(ra);
                            if (od.TryGetValue("stackAs", out var sa) && sa is double sad) opts.stackAs = sad;
                            if (od.TryGetValue("reenter", out var re)) opts.reenter = Json.Truthy(re);
                            if (od.TryGetValue("ignoreSelect", out var ig)) opts.ignoreSelect = Json.Truthy(ig);
                            if (od.TryGetValue("source", out var so) && so is double sod) opts.source = b.units[(int)sod];
                        }
                        res = b.ApplyStatus(u, op.GetProperty("key").GetString(), opts);
                        break;
                    }
                    case "strongest":
                        res = b.ApplyStrongest(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("key").GetString(),
                            op.GetProperty("duration").GetDouble(), op.GetProperty("value").GetDouble(),
                            v => new Dictionary<string, double>(StringComparer.Ordinal) { ["atkPct"] = v ?? 0 });
                        break;
                    case "resist": res = b.ResistOf(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "tick": b.TickBuffs(op.GetProperty("dt").GetDouble()); break;
                    case "block": res = b.CheckBlock(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "unblock": b.Unblock(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "release": b.ReleaseBlocked(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "blockerFor":
                        res = b.BlockerFor(b.units[op.GetProperty("a").GetInt32()], b.units[op.GetProperty("b").GetInt32()],
                            op.TryGetProperty("w", out var wv) ? wv.GetDouble() : 1);
                        break;
                    case "blockedTargets":
                    {
                        var u = b.units[op.GetProperty("u").GetInt32()];
                        res = b.BlockedTargets(u, u.profile).Select(x => (object)(double)x.id).ToList();
                        break;
                    }
                    case "stealth": b.StealthSwitch(b.units[op.GetProperty("u").GetInt32()]); break;
                    default: Fail("status." + name + " unknown op " + kind); break;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = kind, ["res"] = res });
            }
            var snap = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = outs,
                ["units"] = b.units.Select(x => (object)StatusUnitSnap(x)).ToList(),
                ["events"] = b._evq,
            };
            string want = c.GetProperty("out").GetString();
            string got = Canon(snap);
            if (got != want) Fail("status." + name + "\n  got=" + got + "\n want=" + want);
            n++;
        }
        Console.WriteLine("status: " + n + " checks");
    }

    // ---- battle/queries.js ----
    static Grid QueryGrid()
    {
        var legend = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal)
        {
            ["."] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["height"] = "LOW", ["build"] = "ALL", ["pass"] = "ALL", ["terrain"] = "normal",
            },
        };
        var rows = new string[Constants.ROWS];
        for (int i = 0; i < rows.Length; i++) rows[i] = new string('.', Constants.COLS);
        return new Grid(rows, legend, 0, 18, 0, 20);
    }

    static List<object> IntList(IEnumerable<int> xs) => xs == null ? null : xs.Select(x => (object)(double)x).ToList();

    static object GridObj(object g)
    {
        if (g is List<Cell> cells) return cells.Select(c => (object)new List<object> { (double)c.r, (double)c.c }).ToList();
        return g;
    }

    static Unit MakeQueryUnit(Battle b, Dictionary<string, object> spec)
    {
        var u = MakeStatusUnit(b, spec);
        if (spec == null || !spec.ContainsKey("kind")) u.kind = "op";
        if (u.side == "enemy") b.enemies.Add(u); else b.allyUnits.Add(u);
        u.dir = Dir.Norm(spec != null && spec.TryGetValue("dir", out var dv) ? dv as string : "RIGHT");
        u.hidden = spec != null && spec.TryGetValue("hidden", out var hi) && Json.Truthy(hi);
        u.deploySeq = (int)SpecNum(spec, "deploySeq", u.id);
        u.ownerId = spec != null && spec.TryGetValue("ownerId", out var oi) ? oi : null;
        u.profile = new UnitProfile
        {
            dmgType = "phys",
            rangeTiles = spec != null && spec.TryGetValue("rangeTiles", out var rt) && Json.Truthy(rt),
            noHeal = spec != null && spec.TryGetValue("profileNoHeal", out var nh) && Json.Truthy(nh),
        };
        if (spec != null && spec.TryGetValue("hitArea", out var ha) && ha is Dictionary<string, object> had)
            u.def["hitArea"] = had;
        if (spec != null && spec.TryGetValue("rangeGrid", out var rg)) u.rangeGrid = rg;
        if (spec != null && spec.TryGetValue("extraRangeKeys", out var ex) && ex is List<object> exl)
            u.extraRangeKeys = exl.Where(x => x is double).Select(x => (int)(double)x).ToList();
        if (spec != null && spec.TryGetValue("elem", out var el) && el is Dictionary<string, object> eld)
            foreach (var kv in eld) if (kv.Value is double ev) u.elem[kv.Key] = ev;
        if (spec != null && spec.TryGetValue("skill", out var sk) && sk is Dictionary<string, object> skd)
        {
            var targeting = new TargetingSpec();
            if (skd.TryGetValue("targeting", out var tg) && tg is Dictionary<string, object> tgd)
            {
                if (tgd.TryGetValue("rangeGrid", out var tgg)) targeting.rangeGrid = tgg;
                if (tgd.TryGetValue("rangeExtend", out var tge)) targeting.rangeExtend = tge;
                if (tgd.TryGetValue("noRangeExtend", out var tnr)) targeting.noRangeExtend = Json.Truthy(tnr);
                if (tgd.TryGetValue("showOwnRange", out var tsr)) targeting.showOwnRange = Json.Truthy(tsr);
            }
            var runtime = new SkillRuntime(new FakeSkillBattle(), u, new Dictionary<string, object>(StringComparer.Ordinal),
                new SkillSpec { targeting = targeting }, new Dictionary<string, object>(StringComparer.Ordinal));
            runtime.active = !(skd.TryGetValue("active", out var act) && act is bool ab && !ab);
            u.skill = runtime;
        }
        return u;
    }

    static Dictionary<string, object> QueryBucketSnap(Battle b)
    {
        // JS 侧是对象（数字键按字符串排序）；这里同样输出对象
        var eb = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var k in b._ebUsed.Distinct().OrderBy(x => x).ToList())
            eb[k.ToString(CultureInfo.InvariantCulture)] = b._eb.TryGetValue(k, out var l)
                ? l.Select(e => (object)(double)e.id).ToList() : new List<object>();
        var et = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var k in b._etUsed.Distinct().OrderBy(x => x).ToList())
            et[k.ToString(CultureInfo.InvariantCulture)] = b._et.TryGetValue(k, out var l2)
                ? l2.Select(e => (object)(double)e.id).ToList() : new List<object>();
        return new Dictionary<string, object>(StringComparer.Ordinal) { ["eb"] = eb, ["et"] = et };
    }

    static Dictionary<string, object> QueryUnitSnap(Unit u)
    {
        var flags = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in u.s.flags) flags[kv.Key] = kv.Value;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = (double)u.id, ["side"] = u.side, ["kind"] = u.kind, ["hp"] = u.hp,
            ["alive"] = u.alive, ["deployed"] = u.deployed, ["hidden"] = u.hidden,
            ["flags"] = flags, ["ebMulti"] = u._ebMulti,
            ["rangeKeys"] = IntList(u.rangeKeys), ["baseRangeKeys"] = IntList(u.baseRangeKeys),
            ["liveRangeGrid"] = GridObj(u.liveRangeGrid),
            ["rangeExtend"] = u._rangeExtend.HasValue ? (object)u._rangeExtend.Value : null,
            ["baseExtend"] = u._baseExtend.HasValue ? (object)u._baseExtend.Value : null,
            ["rangeChanged"] = u._rangeExtend.HasValue
                && (u._rangeExtend.Value != u.s.rangeExtend || u._baseExtend != u.s.baseRangeExtend),
        };
    }

    static void CompareQueries(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var b = new Battle { grid = QueryGrid() };
            var specs = new List<Dictionary<string, object>>();
            foreach (var s in c.GetProperty("specs").EnumerateArray())
                specs.Add(J(s) as Dictionary<string, object>);
            foreach (var spec in specs) MakeQueryUnit(b, spec);
            foreach (var u in b.units)
                if (u.side != "enemy" && u.deployed) b._occ[u.tileR * Constants.COLS + u.tileC] = u;
            if (name == "misc")
            {
                b.players.Add(new PlayerState { playerId = "p1" });
                b.players.Add(new PlayerState { playerId = "p2" });
                b._perPlayer["p1"] = new PlayerBattleStats { killed = 2, total = 5, coins = 3, killedInTotal = 1 };
            }
            var outs = new List<object>();
            foreach (var op in c.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object res = null;
                switch (kind)
                {
                    case "index": b.BuildEnemyIndex(); res = QueryBucketSnap(b); break;
                    case "enemiesInKeys":
                        res = b.EnemiesInKeys(KeysOf(op), Idx(b, op, "attacker"), ProfileOf(op)).Select(e => (object)(double)e.id).ToList();
                        break;
                    case "enemiesOnTiles":
                        res = b.EnemiesOnTiles(KeysOf(op), Idx(b, op, "attacker"), ProfileOf(op)).Select(e => (object)(double)e.id).ToList();
                        break;
                    case "anyEnemy": res = b.AnyEnemyInKeys(KeysOf(op), Idx(b, op, "unit")); break;
                    case "allyTargetsInKeys":
                        res = b.AllyTargetsInKeys(KeysOf(op), b.units[op.GetProperty("attacker").GetInt32()])
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "allyTargetsInRadius":
                        res = b.AllyTargetsInRadius(op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(),
                                op.GetProperty("r").GetDouble(), b.units[op.GetProperty("attacker").GetInt32()])
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "setAllyTarget":
                        res = b.SetAllyTarget(b.units[op.GetProperty("u").GetInt32()],
                            !(op.TryGetProperty("on", out var onv) && onv.ValueKind == JsonValueKind.False));
                        break;
                    case "isAllyTarget": res = b.IsAllyTarget(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "injured":
                        res = b.InjuredAlliesInKeys(KeysOf(op), Idx(b, op, "healer"),
                                op.TryGetProperty("includeElement", out var ie) && Json.Truthy(J(ie)))
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "lowest":
                    {
                        var u = b.LowestHpAllyInRange(b.units[op.GetProperty("u").GetInt32()]);
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "unitsInGrid":
                        res = b.UnitsInGrid(b.units[op.GetProperty("u").GetInt32()],
                                op.TryGetProperty("grid", out var gg) ? J(gg) : null,
                                op.TryGetProperty("side", out var sv) ? sv.GetString() : null,
                                op.TryGetProperty("extend", out var ev) ? ev.GetDouble() : 0)
                            .Select(x => (object)(double)x.id).ToList();
                        break;
                    case "alliesInGrid":
                        res = b.AlliesInGrid(b.units[op.GetProperty("u").GetInt32()]).Select(x => (object)(double)x.id).ToList();
                        break;
                    case "enemiesInRadius":
                        res = b.EnemiesInRadius(op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(),
                                op.GetProperty("r").GetDouble(), op.TryGetProperty("centre", out var ce) && Json.Truthy(J(ce)))
                            .Select(e => (object)(double)e.id).ToList();
                        break;
                    case "foesInRadius":
                        res = b.FoesInRadius(op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(),
                                op.GetProperty("r").GetDouble(), op.TryGetProperty("centre", out var ce2) && Json.Truthy(J(ce2)))
                            .Select(e => (object)(double)e.id).ToList();
                        break;
                    case "foesCollider":
                        res = b.FoesInColliderRadius(op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(),
                                op.GetProperty("r").GetDouble()).Select(e => (object)(double)e.id).ToList();
                        break;
                    case "alliesInRadius":
                        res = b.AlliesInRadius(op.GetProperty("x").GetDouble(), op.GetProperty("y").GetDouble(),
                                op.GetProperty("r").GetDouble(),
                                op.TryGetProperty("ownerId", out var ow) ? J(ow) : null,
                                op.TryGetProperty("includeDevices", out var idv) && Json.Truthy(J(idv)))
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "allies":
                        res = b.Allies(op.TryGetProperty("ownerId", out var ow2) ? J(ow2) : null)
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "alliesFor":
                        res = b.AlliesFor(b.units[op.GetProperty("u").GetInt32()],
                                op.TryGetProperty("ownerId", out var ow3) ? J(ow3) : null)
                            .Select(a => (object)(double)a.id).ToList();
                        break;
                    case "aliveEnemies": res = b.AliveEnemies().Select(e => (object)(double)e.id).ToList(); break;
                    case "unitAt":
                    {
                        var u = b.UnitAt(op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32());
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "unitById":
                    {
                        var u = b.UnitById(op.GetProperty("id").GetInt32());
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "tileInfo":
                    {
                        var t = b.TileInfo(op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32());
                        res = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["glyph"] = t.glyph, ["key"] = t.key, ["height"] = t.height, ["build"] = t.build,
                            ["pass"] = t.pass, ["terrain"] = t.terrain, ["special"] = t.special,
                        };
                        break;
                    }
                    case "getPlayer":
                    {
                        var p = b.GetPlayer(op.GetProperty("playerId").GetString());
                        res = p?.playerId;
                        break;
                    }
                    case "pp":
                    {
                        var p = b.PP(op.TryGetProperty("playerId", out var pid) && pid.ValueKind == JsonValueKind.String ? pid.GetString() : null);
                        res = p == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["playerId"] = op.GetProperty("playerId").GetString(), ["killed"] = p.killed,
                            ["total"] = p.total, ["coins"] = p.coins,
                        };
                        break;
                    }
                    case "range": b.RefreshRangeUnchecked(b.units[op.GetProperty("u").GetInt32()]); res = null; break;
                    case "refreshRange": res = b.RefreshRange(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "setExtraRange":
                        res = b.SetExtraRange(b.units[op.GetProperty("u").GetInt32()],
                            op.TryGetProperty("keys", out var kk) && kk.ValueKind == JsonValueKind.Array
                                ? J(kk) as List<object> != null ? (J(kk) as List<object>).OfType<double>().Select(x => (int)x).ToList() : null
                                : null);
                        break;
                    default: Fail("queries." + name + " unknown op " + kind); break;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = kind, ["res"] = res });
            }
            var snap = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = outs,
                ["units"] = b.units.Select(x => (object)QueryUnitSnap(x)).ToList(),
            };
            string want = c.GetProperty("out").GetString();
            string got = Canon(snap);
            if (got != want) Fail("queries." + name + "\n  got=" + got + "\n want=" + want);
            n++;
        }
        Console.WriteLine("queries: " + n + " checks");
    }

    static List<int> KeysOf(JsonElement op)
    {
        if (!op.TryGetProperty("keys", out var k) || k.ValueKind != JsonValueKind.Array) return null;
        return (J(k) as List<object>)?.OfType<double>().Select(x => (int)x).ToList() ?? new List<int>();
    }

    static Unit Idx(Battle b, JsonElement op, string key)
        => op.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? b.units[v.GetInt32()] : null;

    static UnitProfile ProfileOf(JsonElement op) => null;

    // ---- battle/deploy.js + tiles.js + economy.js + spawns.js ----
    static Battle MakeDeployBattle(string root, SimData.DataSource ds)
    {
        var b = new Battle
        {
            kind = "normal", grid = QueryGrid(), rect = new Rect(0, 18, 0, 20), time = 10, data = ds,
        };
        b.flags["dpInit"] = 10.0;
        b.flags["dpMax"] = 99.0;
        b.flags["startOpCooldown"] = 3.0;
        b.flags["layerGainsEnabled"] = true;
        return b;
    }

    static Unit MakeDeployUnit(Battle b, Dictionary<string, object> spec)
    {
        var u = MakeStatusUnit(b, spec);
        if (spec == null || !spec.ContainsKey("side")) u.side = "ally";
        if (spec == null || !spec.ContainsKey("kind")) u.kind = "op";
        if (u.side == "enemy") b.enemies.Add(u); else b.allyUnits.Add(u);
        u.homeR = (int)SpecNum(spec, "homeR", u.tileR);
        u.homeC = (int)SpecNum(spec, "homeC", u.tileC);
        u.alive = !(spec != null && spec.TryGetValue("alive", out var al) && al is bool alb && !alb);
        u.deployed = spec != null && spec.TryGetValue("deployed", out var dp) && Json.Truthy(dp);
        u.hidden = spec != null && spec.TryGetValue("hidden", out var hi2) && Json.Truthy(hi2);
        u.removed = spec != null && spec.TryGetValue("removed", out var rm) && Json.Truthy(rm);
        u.deploySeq = (int)SpecNum(spec, "deploySeq", 0);
        u.ownerId = spec != null && spec.TryGetValue("ownerId", out var oi) ? oi : null;
        u.uid = spec != null && spec.TryGetValue("uid", out var ui) ? ui : null;
        u.ground = spec != null && spec.TryGetValue("ground", out var gr) && Json.Truthy(gr);
        u.hp = SpecNum(spec, "hp", u.s.maxHp);
        u.@base["cost"] = SpecNum(spec, "cost", 10);
        u.@base["respawnTime"] = SpecNum(spec, "respawnTime", 20);
        u.MarkDirty();
        u.respawnAt = spec != null && spec.TryGetValue("respawnAt", out var ra) && ra is double rad ? rad : double.PositiveInfinity;
        u.deathAt = spec != null && spec.TryGetValue("deathAt", out var dth) && dth is double dthd ? dthd : double.NegativeInfinity;
        u.removeReason = spec != null && spec.TryGetValue("removeReason", out var rr) ? rr as string : null;
        u.rangeGrid = spec != null && spec.TryGetValue("rangeGrid", out var rg) ? rg
            : new List<object> { new List<object> { 0.0, 0.0 } };
        u.profile = new UnitProfile { dmgType = "phys" };
        u.counted = spec != null && spec.TryGetValue("counted", out var co) && Json.Truthy(co);
        u.inTotal = spec != null && spec.TryGetValue("inTotal", out var it) && Json.Truthy(it);
        if (spec != null && spec.TryGetValue("body", out var bd) && bd is List<object> body)
            u.body = new[] { (int)BattleUtil.Fin(body[0], 0), (int)BattleUtil.Fin(body[1], 0) };
        if (spec != null && spec.TryGetValue("bounty", out var bo) && bo is Dictionary<string, object> bod) u.bounty = bod;
        if (!(spec != null && spec.TryGetValue("skill", out var sk) && sk is bool sb && !sb))
        {
            var specObj = new SkillSpec { kind = "instant", spCost = 0.0 };
            u.skill = new SkillRuntime(b, u, new Dictionary<string, object>(StringComparer.Ordinal), specObj,
                new Dictionary<string, object>(StringComparer.Ordinal));
            u.skill.active = false;
        }
        if (u.alive && u.deployed) b._occ[u.tileR * Constants.COLS + u.tileC] = u;
        return u;
    }

    static Dictionary<string, object> DeployUnitSnap(Unit u)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = (double)u.id, ["side"] = u.side, ["kind"] = u.kind, ["alive"] = u.alive,
            ["deployed"] = u.deployed, ["removed"] = u.removed, ["hidden"] = u.hidden,
            ["x"] = u.x, ["y"] = u.y, ["tileR"] = (double)u.tileR, ["tileC"] = (double)u.tileC,
            ["homeR"] = (double)u.homeR, ["homeC"] = (double)u.homeC, ["hp"] = u.hp,
            ["deploySeq"] = (double)u.deploySeq, ["aggroSeq"] = (double)u.aggroSeq, ["respawnAt"] = u.respawnAt,
            ["removeReason"] = u.removeReason, ["body"] = u.body == null ? null : new List<object> { (double)u.body[0], (double)u.body[1] },
            ["ground"] = u.ground, ["counted"] = u.counted, ["inTotal"] = u.inTotal, ["isBoss"] = u.isBoss,
            ["uniteRuntime"] = u.uniteRuntime, ["persistRedeployMul"] = u.persist.redeployMul,
            ["downState"] = u.side == "ally" && !u.alive ? (object)0.0 : null,
        };

    static Dictionary<string, object> DeploySnap(Battle b)
    {
        var occ = b._occ.Where(kv => kv.Value != null).OrderBy(kv => kv.Key)
            .Select(kv => (object)new List<object> { (double)kv.Key, (double)kv.Value.id }).ToList();
        var per = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var kv in b._perPlayer)
            per[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["killed"] = kv.Value.killed, ["total"] = kv.Value.total, ["coins"] = kv.Value.coins,
                ["deaths"] = kv.Value.deaths, ["perfect"] = kv.Value.perfect,
                ["killedInTotal"] = kv.Value.killedInTotal, ["leakedInTotal"] = kv.Value.leakedInTotal,
                ["leaked"] = kv.Value.leaked, ["layerGains"] = kv.Value.layerGains,
                ["damageDealt"] = kv.Value.damageDealt, ["bossDamage"] = kv.Value.bossDamage,
                ["healingDone"] = kv.Value.healingDone,
            };
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["units"] = b.units.Select(x => (object)DeployUnitSnap(x)).ToList(),
            ["events"] = b._evq,
            ["occ"] = occ,
            ["per"] = per,
            ["totals"] = new Dictionary<string, object>
            {
                ["killed"] = b.killed, ["killedInTotal"] = b.killedInTotal, ["total"] = b.total,
                ["leakedCount"] = b.leakedCount, ["leakedInTotal"] = b.leakedInTotal,
            },
            ["release"] = b._toRelease.Select(x => (object)(double)x.id).ToList(),
            ["dps"] = b.players.Select(p => (object)new List<object> { p.playerId, p.dp }).ToList(),
        };
    }

    static DeployOpts DeployOptsOf(JsonElement op)
    {
        var o = new DeployOpts();
        if (!op.TryGetProperty("opts", out var oe) || oe.ValueKind != JsonValueKind.Object) return o;
        var d = J(oe) as Dictionary<string, object>;
        o.initial = d.TryGetValue("initial", out var iv) && Json.Truthy(iv);
        o.tile = d.TryGetValue("tile", out var tv) ? tv as List<object> : null;
        o.carry = d.TryGetValue("carry", out var cv) ? cv as Dictionary<string, object> : null;
        o.keepSp = d.TryGetValue("keepSp", out var kv) ? kv as Dictionary<string, object> : null;
        return o;
    }

    static void CompareDeploy(string root, string path)
    {
        var ds = new SimData.DataSource(PlayersDataTables(root), null);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var b = MakeDeployBattle(root, ds);
            var spec = c.GetProperty("spec");
            if (spec.TryGetProperty("players", out var pl) && pl.ValueKind == JsonValueKind.Array)
                foreach (var pe in pl.EnumerateArray())
                {
                    var pd = J(pe) as Dictionary<string, object>;
                    var ps = new PlayerState
                    {
                        playerId = pd["playerId"],
                        dp = pd.TryGetValue("dp", out var dpv) && dpv is double dpd ? dpd : 10,
                        bonds = pd.TryGetValue("bonds", out var bd) ? bd as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal),
                    };
                    b.players.Add(ps);
                    var per = pd.TryGetValue("per", out var pv) && pv is Dictionary<string, object> perd ? perd
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    b._perPlayer[Convert.ToString(ps.playerId, CultureInfo.InvariantCulture)] = new PlayerBattleStats
                    {
                        killed = per.TryGetValue("killed", out var k) && k is double kd ? kd : 0,
                        total = per.TryGetValue("total", out var t) && t is double td ? td : 0,
                        perfect = !(per.TryGetValue("perfect", out var pf) && pf is bool pfb && !pfb),
                        killedInTotal = per.TryGetValue("killedInTotal", out var k2) && k2 is double k2d ? k2d : 0,
                        leakedInTotal = per.TryGetValue("leakedInTotal", out var l2) && l2 is double l2d ? l2d : 0,
                        coins = per.TryGetValue("coins", out var c2) && c2 is double c2d ? c2d : 0,
                        deaths = per.TryGetValue("deaths", out var d2) && d2 is double d2d ? d2d : 0,
                        leaked = per.TryGetValue("leaked", out var lk) && lk is List<object> lkl ? lkl : new List<object>(),
                        layerGains = per.TryGetValue("layerGains", out var lg) && lg is Dictionary<string, object> lgd
                            ? lgd : new Dictionary<string, object>(StringComparer.Ordinal),
                    };
                }
            if (spec.TryGetProperty("units", out var un) && un.ValueKind == JsonValueKind.Array)
                foreach (var ue in un.EnumerateArray()) MakeDeployUnit(b, J(ue) as Dictionary<string, object>);
            if (spec.TryGetProperty("routes", out var rts) && rts.ValueKind == JsonValueKind.Array)
                foreach (var re in rts.EnumerateArray()) b.routes.Add(J(re) as Dictionary<string, object>);
            var outs = new List<object>();
            foreach (var op in c.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object res = null;
                switch (kind)
                {
                    case "deploy": res = b.Deploy(b.units[op.GetProperty("u").GetInt32()], DeployOptsOf(op)); break;
                    case "kill":
                        res = null;
                        b.Kill(b.units[op.GetProperty("u").GetInt32()],
                            op.TryGetProperty("killer", out var kl) ? b.units[kl.GetInt32()] : null);
                        break;
                    case "retreat":
                    {
                        var od = op.TryGetProperty("opts", out var ro) ? J(ro) as Dictionary<string, object> : new Dictionary<string, object>();
                        b.Retreat(b.units[op.GetProperty("u").GetInt32()],
                            od.TryGetValue("reason", out var rea) ? rea as string : "retreat",
                            od.TryGetValue("permanent", out var pm) && Json.Truthy(pm),
                            od.TryGetValue("dying", out var dy) && Json.Truthy(dy));
                        break;
                    }
                    case "redeploy":
                    {
                        var od = op.TryGetProperty("opts", out var ro) ? J(ro) as Dictionary<string, object> : new Dictionary<string, object>();
                        res = b.Redeploy(b.units[op.GetProperty("u").GetInt32()],
                            !(od.TryGetValue("free", out var fr) && fr is bool frb && !frb),
                            od.TryGetValue("tile", out var tv) ? tv as List<object> : null,
                            od.TryGetValue("keepSp", out var ks) && Json.Truthy(ks));
                        break;
                    }
                    case "checkRedeploys": b.CheckRedeploys(); break;
                    case "leak": b.Leak(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "relocate": res = b.Relocate(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32()); break;
                    case "move":
                    {
                        var od = op.TryGetProperty("opts", out var mo) ? J(mo) as Dictionary<string, object> : new Dictionary<string, object>();
                        res = b.MoveRedeploy(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32(),
                            od.TryGetValue("clearSp", out var cs) && Json.Truthy(cs));
                        break;
                    }
                    case "isReserved": res = b.IsReservedTile(op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32()); break;
                    case "downOn":
                    {
                        var u = b.DownOn(op.GetProperty("r").GetInt32(), op.GetProperty("c").GetInt32());
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "restTile":
                    {
                        var rest = b.RestTile(b.units[op.GetProperty("u").GetInt32()]);
                        res = new List<object> { (double)rest[0], (double)rest[1] };
                        break;
                    }
                    case "downState": res = (double)b.DownState(b.units[op.GetProperty("u").GetInt32()]); break;
                    case "addDp": res = b.AddDp(op.GetProperty("playerId").GetString(), op.GetProperty("n").GetDouble()); break;
                    case "addLayers":
                        res = b.AddLayers(op.GetProperty("playerId").GetString(), op.GetProperty("bondId").GetString(),
                            op.GetProperty("n").GetDouble(),
                            op.TryGetProperty("reason", out var rsn) ? rsn.GetString() : "",
                            op.TryGetProperty("opts", out var lo) ? J(lo) as Dictionary<string, object> : null);
                        break;
                    case "addCoins": res = b.AddCoins(op.GetProperty("playerId").GetString(), op.GetProperty("n").GetDouble()); break;
                    case "spawn":
                    {
                        var u = b.SpawnEnemy(op.GetProperty("key").GetString(),
                            op.TryGetProperty("opts", out var so) ? J(so) as Dictionary<string, object> : null);
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "queue":
                        b.QueueSpawn(J(op.GetProperty("row")) as Dictionary<string, object>,
                            op.TryGetProperty("precount", out var pc) && Json.Truthy(pc));
                        break;
                    case "process": b.ProcessSpawns(); break;
                    case "release": b.ReleaseRemoved(); break;
                    case "combatTool":
                        res = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["pts"] = b.FindTacticalPoint(b.units[op.GetProperty("u").GetInt32()]) != null,
                            ["path"] = (double)b.GroundPathTiles().Count,
                        };
                        break;
                    case "damage":
                    {
                        var di = new DamageInfo
                        {
                            amount = op.GetProperty("amount").GetDouble(),
                            type = op.TryGetProperty("type", out var ty) ? ty.GetString() : "phys",
                            isAttack = true,
                            tags = op.TryGetProperty("tags", out var tg) && J(tg) is List<object> tgl
                                ? tgl.Select(Convert.ToString).ToList() : new List<string>(),
                            isSkill = op.TryGetProperty("isSkill", out var isk) && Json.Truthy(J(isk)),
                        };
                        res = b.DealDamage(b.units[op.GetProperty("src").GetInt32()], b.units[op.GetProperty("dst").GetInt32()], di);
                        break;
                    }
                    case "heal":
                        res = b.Heal(b.units[op.GetProperty("src").GetInt32()], b.units[op.GetProperty("dst").GetInt32()],
                            op.GetProperty("amount").GetDouble(), new HealOpts());
                        break;
                    case "loseHp":
                        res = b.LoseHp(b.units[op.GetProperty("dst").GetInt32()], op.GetProperty("amount").GetDouble(),
                            new LoseHpOpts
                            {
                                source = op.TryGetProperty("src", out var ls) && ls.ValueKind == JsonValueKind.Number
                                    ? b.units[ls.GetInt32()] : null,
                            });
                        break;
                    default: Fail("deploy." + name + " unknown op " + kind); break;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = kind, ["res"] = res });
            }
            var snap = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = outs,
                ["state"] = DeploySnap(b),
            };
            string want = c.GetProperty("out").GetString();
            string got = Canon(snap);
            if (got != want) Fail("deploy." + name + "\n  got=" + got + "\n want=" + want);
            n++;
        }
        Console.WriteLine("deploy: " + n + " checks");
    }

    // ---- battle/lifecycle.js + projectiles.js ----
    static Battle MakeLifecycleBattle()
    {
        var b = new Battle
        {
            kind = "normal", grid = QueryGrid(), rect = new Rect(0, 18, 0, 20),
            time = 0, dt = Constants.TICK, tickCount = 0, timeLimit = 3600, autoFinish = true,
            data = new SimData.DataSource(new Dictionary<string, object>(StringComparer.Ordinal), null),
        };
        b.flags["dpInit"] = 10.0;
        b.flags["dpMax"] = 99.0;
        b.flags["dpPerSec"] = 1.0;
        b.flags["startOpCooldown"] = 3.0;
        b.flags["layerGainsEnabled"] = true;
        return b;
    }

    static Dictionary<string, object> LifecycleUnitSnap(Unit u)
        => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = (double)u.id, ["side"] = u.side, ["kind"] = u.kind, ["alive"] = u.alive,
            ["deployed"] = u.deployed, ["hidden"] = u.hidden, ["tileR"] = (double)u.tileR, ["tileC"] = (double)u.tileC,
            ["homeR"] = (double)u.homeR, ["homeC"] = (double)u.homeC, ["hp"] = u.hp,
            ["deploySeq"] = (double)u.deploySeq, ["aggroSeq"] = (double)u.aggroSeq,
            ["removeReason"] = u.removeReason, ["respawnAt"] = u.respawnAt,
        };

    static void CompareLifecycle(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var b = MakeLifecycleBattle();
            var spec = c.GetProperty("spec");
            var playerList = new List<PlayerState>();
            if (spec.TryGetProperty("players", out var pl) && pl.ValueKind == JsonValueKind.Array)
                foreach (var pe in pl.EnumerateArray())
                {
                    var pd = J(pe) as Dictionary<string, object>;
                    var ps = new PlayerState
                    {
                        playerId = pd["playerId"],
                        dp = pd.TryGetValue("dp", out var dpv) && dpv is double dpd ? dpd : 10,
                        bonds = new Dictionary<string, object>(StringComparer.Ordinal),
                        mirror = pd.TryGetValue("mirror", out var mi) && Json.Truthy(mi),
                        half = pd.TryGetValue("half", out var ha) ? ha as string ?? "L" : "L",
                    };
                    b.players.Add(ps);
                    playerList.Add(ps);
                    var per = pd.TryGetValue("per", out var pv) && pv is Dictionary<string, object> perd ? perd
                        : new Dictionary<string, object>(StringComparer.Ordinal);
                    b._perPlayer[Convert.ToString(ps.playerId, CultureInfo.InvariantCulture)] = new PlayerBattleStats
                    {
                        killed = per.TryGetValue("killed", out var k) && k is double kd ? kd : 0,
                        total = per.TryGetValue("total", out var t) && t is double td ? td : 0,
                        killedInTotal = per.TryGetValue("killedInTotal", out var k2) && k2 is double k2d ? k2d : 0,
                        leakedInTotal = per.TryGetValue("leakedInTotal", out var l2) && l2 is double l2d ? l2d : 0,
                    };
                }
            if (spec.TryGetProperty("units", out var un) && un.ValueKind == JsonValueKind.Array)
                foreach (var ue in un.EnumerateArray())
                {
                    var us = J(ue) as Dictionary<string, object>;
                    var u = MakeDeployUnit(b, us);
                    int pi = us.TryGetValue("player", out var pj) && pj is double pjd ? (int)pjd : 0;
                    if (pi >= 0 && pi < playerList.Count)
                    {
                        u.player = playerList[pi];
                        playerList[pi].units.Add(u);
                        if (u.ownerId == null) u.ownerId = playerList[pi].playerId;
                    }
                    if (us.TryGetValue("carry", out var cy)) u.carry = cy;
                }
            if (spec.TryGetProperty("stage", out var stg) && stg.ValueKind == JsonValueKind.Object)
                b.stage = J(stg) as Dictionary<string, object>;
            var outs = new List<object>();
            foreach (var op in c.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                object res = null;
                switch (kind)
                {
                    case "start": b.Start(); break;
                    case "step":
                        for (int i = 0; i < (op.TryGetProperty("n", out var nn) ? nn.GetInt32() : 1); i++) b.Step();
                        break;
                    case "result":
                    {
                        var r = b.Result();
                        res = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["time"] = r["time"], ["reason"] = r["reason"], ["killed"] = r["killed"],
                            ["total"] = r["total"], ["resolved"] = r["resolved"],
                        };
                        break;
                    }
                    case "forceEnd": b.ForceEnd(op.TryGetProperty("reason", out var rs) ? rs.GetString() : "forced"); break;
                    case "finish": b.Finish(op.TryGetProperty("reason", out var fr) ? fr.GetString() : "cleared"); break;
                    case "spawnToken":
                    {
                        var u = b.SpawnToken(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("token").GetString(),
                            op.GetProperty("row").GetDouble(), op.GetProperty("col").GetDouble(),
                            op.TryGetProperty("opts", out var to) ? J(to) as Dictionary<string, object> : null);
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "spawnDevice":
                    {
                        var u = b.SpawnDevice(op.GetProperty("key").GetString(),
                            op.GetProperty("row").GetDouble(), op.GetProperty("col").GetDouble(),
                            op.TryGetProperty("opts", out var do2) ? J(do2) as Dictionary<string, object> : null);
                        res = u != null ? (object)(double)u.id : null;
                        break;
                    }
                    case "stageDevices": b.SpawnStageDevices(); break;
                    case "snapshot": res = b.SnapshotAll(); break;
                    case "fieldMeta": res = b.FieldMeta(); break;
                    case "projectile":
                    {
                        var p = b.AddProjectile(new Projectile
                        {
                            fromX = op.GetProperty("x").GetDouble(), fromY = op.GetProperty("y").GetDouble(),
                            toX = op.GetProperty("tx").GetDouble(), toY = op.GetProperty("ty").GetDouble(),
                            speed = op.TryGetProperty("speed", out var sp) ? sp.GetDouble() : 2,
                            visual = "arrow",
                        });
                        int pid = p.id;
                        p.onHit = hit => b.Ev(new List<object> { "hit", (double)pid });
                        res = (double)p.id;
                        break;
                    }
                    case "advanceProjectiles":
                        for (int i = 0; i < (op.TryGetProperty("n", out var an) ? an.GetInt32() : 1); i++)
                            b.projectiles.Update(op.TryGetProperty("dt", out var dv2) ? dv2.GetDouble() : 0.5);
                        break;
                    default: Fail("lifecycle." + name + " unknown op " + kind); break;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = kind, ["res"] = res });
            }
            var perSnap = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var kv in b._perPlayer)
            {
                var st = kv.Value;
                perSnap[kv.Key] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["killed"] = st.killed, ["total"] = st.total, ["killedInTotal"] = st.killedInTotal,
                    ["leakedInTotal"] = st.leakedInTotal, ["perfect"] = st.perfect, ["coins"] = st.coins,
                    ["deaths"] = st.deaths, ["leaked"] = st.leaked, ["layerGains"] = st.layerGains,
                    ["damageDealt"] = st.damageDealt, ["bossDamage"] = st.bossDamage, ["healingDone"] = st.healingDone,
                    ["resolved"] = st.resolved, ["creditedKills"] = st.creditedKills,
                    ["unitsEnd"] = st.unitsEnd, ["unitStats"] = st.unitStats,
                };
            }
            var state = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["started"] = b.started, ["time"] = b.time, ["tickCount"] = (double)b.tickCount,
                ["finished"] = b.finished, ["reason"] = b.reason,
                ["units"] = b.units.Select(x => (object)LifecycleUnitSnap(x)).ToList(),
                ["events"] = b._evq, ["per"] = perSnap,
            };
            if (b._result != null)
                state["result"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = b._result["time"], ["reason"] = b._result["reason"], ["killed"] = b._result["killed"],
                    ["total"] = b._result["total"], ["resolved"] = b._result["resolved"], ["errors"] = b._result["errors"],
                    ["unspawned"] = b._result.TryGetValue("unspawned", out var usp) ? usp : null,
                };
            else state["result"] = null;
            state["projectiles"] = b.projectiles.list.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["id"] = (double)p.id, ["x"] = p.x, ["y"] = p.y, ["tx"] = p.tx, ["ty"] = p.ty, ["age"] = p.age,
            }).ToList();
            state["elevated"] = b._elevated.OrderBy(x => x).Select(x => (object)(double)x).ToList();
            state["occ"] = b._occ.Where(kv => kv.Value != null).OrderBy(kv => kv.Key)
                .Select(kv => (object)new List<object> { (double)kv.Key, (double)kv.Value.id }).ToList();
            var snap = new Dictionary<string, object>(StringComparer.Ordinal) { ["ops"] = outs, ["state"] = state };
            string want = c.GetProperty("out").GetString();
            string got = Canon(snap);
            if (got != want) Fail("lifecycle." + name + "\n  got=" + got + "\n want=" + want);
            n++;
        }
        Console.WriteLine("lifecycle: " + n + " checks");
    }

    // ---- battle/displacement.js ----
    static object RoutePtsOf(Unit u)
        => u.route == null || u.route.pts == null ? null
            : u.route.pts.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["x"] = p.x, ["y"] = p.y,
            }).ToList();

    static void CompareDisplacement(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var b = MakeLifecycleBattle();
            b.time = 10; // 与 dump harness 的 b.time 一致
            var spec = c.GetProperty("spec");
            if (spec.TryGetProperty("wall", out var wall) && wall.ValueKind == JsonValueKind.Array)
                foreach (var cell in wall.EnumerateArray())
                    b.grid.SetObstacle(cell[0].GetInt32(), cell[1].GetInt32(), true);
            if (spec.TryGetProperty("units", out var un) && un.ValueKind == JsonValueKind.Array)
                foreach (var ue in un.EnumerateArray())
                {
                    var us = J(ue) as Dictionary<string, object>;
                    var u = MakeStatusUnit(b, us);
                    u.isBoss = us != null && us.TryGetValue("isBoss", out var ib) && Json.Truthy(ib);
                    if (us != null && us.TryGetValue("staticBody", out var sb) && Json.Truthy(sb))
                        u.def["staticBody"] = true;
                    u.route = new Route
                    {
                        legs = new List<Leg>(), legIdx = 0,
                        pts = new List<PointD> { new PointD { x = 1, y = 1 } }, ptIdx = 0,
                    };
                }
            var outs = new List<object>();
            foreach (var op in c.GetProperty("ops").EnumerateArray())
            {
                string kind = op.GetProperty("op").GetString();
                var opts = op.TryGetProperty("opts", out var oo) ? J(oo) as Dictionary<string, object>
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                object res;
                switch (kind)
                {
                    case "pushTiles":
                        res = DisplacementMath.PushTiles(op.GetProperty("level").GetDouble(),
                            op.TryGetProperty("effect", out var ef) && Json.Truthy(ef));
                        break;
                    case "pushUnbalance":
                        res = DisplacementMath.PushUnbalance(op.GetProperty("level").GetDouble());
                        break;
                    case "pullUnbalance":
                        res = DisplacementMath.PullUnbalance(op.GetProperty("level").GetDouble());
                        break;
                    case "forceLevel":
                        res = b.ForceLevel(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("force").GetDouble());
                        break;
                    case "pushDistance":
                        res = b.PushDistance(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("force").GetDouble(), opts);
                        break;
                    case "push":
                        res = b.Push(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("force").GetDouble(), opts);
                        break;
                    case "pull":
                        res = b.Pull(b.units[op.GetProperty("u").GetInt32()], op.GetProperty("force").GetDouble(), opts);
                        break;
                    case "pullToFront":
                        res = b.PullToFront(b.units[op.GetProperty("u").GetInt32()],
                            b.units[op.GetProperty("unit").GetInt32()], op.GetProperty("force").GetDouble());
                        break;
                    case "displace":
                        res = b.Displace(b.units[op.GetProperty("u").GetInt32()],
                            J(op.GetProperty("dir")) as Dictionary<string, object>, op.GetProperty("distance").GetDouble(), opts);
                        break;
                    default: Fail("displacement." + name + " unknown op " + kind); res = null; break;
                }
                outs.Add(new Dictionary<string, object>(StringComparer.Ordinal) { ["op"] = kind, ["res"] = res });
            }
            var snap = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["ops"] = outs,
                ["units"] = b.units.Select(u => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = (double)u.id, ["x"] = u.x, ["y"] = u.y, ["alive"] = u.alive,
                    ["unbalanceUntil"] = u.unbalanceUntil, ["atkStandUntil"] = u.atkStandUntil,
                    ["routePts"] = RoutePtsOf(u),
                }).ToList(),
                ["events"] = b._evq,
            };
            string want = c.GetProperty("out").GetString();
            string got = Canon(snap);
            if (got != want) Fail("displacement." + name + "\n  got=" + got + "\n want=" + want);
            n++;
        }
        Console.WriteLine("displacement: " + n + " checks");
    }

    // ---- content/traitMods.js ----
    static Dictionary<string, object> TraitRuleSnap(TraitAspdRule r)
        => r == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["value"] = r.value, ["clause"] = r.clause, ["source"] = r.source,
            ["reason"] = r.reason, ["hasCondition"] = r.condition != null,
        };

    static void CompareTraitMods(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            if (name == "plainText" || name == "conditionClause")
            {
                var texts = spec.GetProperty("texts").EnumerateArray().Select(x => J(x)).ToList();
                got = texts.Select(t => (object)(name == "plainText"
                    ? TraitMods.PlainText(t) : TraitMods.ConditionClause(t))).ToList();
            }
            else if (name == "rules")
            {
                got = spec.GetProperty("defs").EnumerateArray()
                    .Select(x => (object)TraitRuleSnap(TraitMods.TraitAttackSpeedRule(J(x) as Dictionary<string, object>)))
                    .ToList();
            }
            else
            {
                var b = MakeLifecycleBattle();
                b.time = 0;
                var def = J(spec.GetProperty("def")) as Dictionary<string, object>;
                string kind = spec.GetProperty("kind").GetString();
                var hero = MakeStatusUnit(b, new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["side"] = "ally", ["kind"] = kind, ["x"] = 5.0, ["y"] = 5.0,
                });
                hero.def["raw"] = def != null && def.TryGetValue("raw", out var rw) ? rw
                    : new Dictionary<string, object>(StringComparer.Ordinal);
                hero.rangeKeys = spec.GetProperty("keys").EnumerateArray().Select(x => x.GetInt32()).ToList();
                var enemies = new List<Unit>();
                foreach (var xi in spec.GetProperty("initial").EnumerateArray())
                {
                    var e = MakeStatusUnit(b, new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["x"] = xi.GetDouble(), ["y"] = 5.0,
                    });
                    enemies.Add(e);
                    b.enemies.Add(e);
                }
                var rule = TraitMods.InstallTraitAttackSpeed(b, hero);
                var steps = new List<object>();
                void Snap() => steps.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["buffs"] = hero.buffs.Select(x => (object)x.key).ToList(),
                    ["installed"] = hero._traitAspdInstalled,
                    ["aspd"] = hero.s.aspd,
                    ["rule"] = TraitRuleSnap(rule),
                });
                void Tick()
                {
                    b.BuildEnemyIndex();
                    b.Emit("tick", new Dictionary<string, object>(StringComparer.Ordinal) { ["dt"] = Constants.TICK });
                }
                Snap();
                Tick();
                Snap();
                foreach (var e in enemies) e.alive = false;
                Tick();
                Snap();
                foreach (var e in enemies) e.alive = true;
                b.BuildEnemyIndex();
                b.Emit("deploy", new Dictionary<string, object>(StringComparer.Ordinal) { ["unit"] = hero });
                Snap();
                hero.alive = false;
                Tick();
                Snap();
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["steps"] = steps,
                    ["buffKeys"] = hero.buffs.Select(x => (object)x.key).ToList(),
                    ["key"] = TraitMods.TRAIT_ASPD_BUFF,
                    ["aspd"] = hero.s.aspd,
                };
            }
            string want = c.GetProperty("out").GetString();
            string gotS = Canon(got);
            if (gotS != want) Fail("traitmods." + name + "\n  got=" + gotS + "\n want=" + want);
            n++;
        }
        Console.WriteLine("traitmods: " + n + " checks");
    }

    // ---- content/index.js 结构层 + simdata.withUnitLoadouts ----
    static Dictionary<string, object> DefSig(Dictionary<string, object> def)
    {
        if (def == null) return null;
        var lo = SimData.Get(def, "loadout") as Dictionary<string, object>;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["id"] = SimData.Get(def, "id"),
            ["skill"] = SimData.Get(SimData.Get(def, "skill") as Dictionary<string, object>, "id"),
            ["loadout"] = lo == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["skillIsDefault"] = SimData.Get(lo, "skillIsDefault"),
                ["moduleId"] = SimData.Get(lo, "moduleId"),
            },
        };
    }

    static Unit MakeContentUnit(string kind, Dictionary<string, object> def, object uid, List<object> entries)
    {
        var ps = new PlayerState
        {
            input = new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = entries },
        };
        var baseStats = new Dictionary<string, double>(StringComparer.Ordinal)
        {
            ["maxHp"] = 0, ["atk"] = 0, ["def"] = 0, ["res"] = 0, ["aspd"] = 0, ["bat"] = 0, ["blockCnt"] = 0,
            ["spRecovery"] = 0, ["tauntLevel"] = 0, ["massLevel"] = 0, ["hpRecoveryPerSec"] = 0,
            ["cost"] = 0, ["respawnTime"] = 0,
        };
        var u = new Unit(new UnitInit
        {
            id = 1, side = "ally", kind = kind, def = def,
            defId = SimData.Get(def, "id") as string, name = SimData.Get(def, "name") as string,
            uid = uid, baseStats = baseStats, dir = "RIGHT", motion = "WALK", x = 0, y = 0,
        });
        u.hp = 0;
        u.deployed = false;
        u.rangeGrid = SimData.Get(def, "rangeGrid");
        u.player = ps;
        return u;
    }

    static Dictionary<string, object> ContentUnitSnap(Unit u, Dictionary<string, object> before)
    {
        double B(string k) => u.@base.TryGetValue(k, out var v) ? v : 0;
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["defId"] = u.defId, ["name"] = u.name,
            ["id"] = SimData.Get(u.def, "id"),
            ["skill"] = SimData.Get(SimData.Get(u.def, "skill") as Dictionary<string, object>, "id"),
            ["swapped"] = !ReferenceEquals(u.def, before), ["hp"] = u.hp,
            ["base"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["maxHp"] = B("maxHp"), ["atk"] = B("atk"), ["def"] = B("def"), ["res"] = B("res"),
                ["aspd"] = B("aspd"), ["blockCnt"] = B("blockCnt"), ["cost"] = B("cost"),
            },
        };
    }

    static (string id, string kind) SpecPair(object sp)
    {
        if (sp is SkillSpec ss) return (ss.id, ss.kind);
        var d = sp as Dictionary<string, object>;
        return (SimData.Get(d, "id") as string, SimData.Get(d, "kind") as string);
    }

    static Dictionary<string, object> KitSnap(Dictionary<string, object> k)
    {
        if (k == null) return null;
        var sp = k.TryGetValue("skill", out var sv) ? sv : null;
        var (sid, skind) = SpecPair(sp);
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["hasSkill"] = sp != null,
            ["skillId"] = sid,
            ["skillKind"] = skind,
            ["skillSource"] = k.TryGetValue("skillSource", out var ss) ? ss as string : null,
            ["talentCount"] = (double)((k.TryGetValue("talents", out var tl) ? tl as List<object> : null)?.Count ?? 0),
            ["hasInstall"] = k.TryGetValue("install", out var ins) && ins is Delegate,
            ["generic"] = Json.Truthy(k.TryGetValue("generic", out var gv) ? gv : null),
        };
    }

    /// <summary>真实 chess 记录 + 覆盖字段（dump 里的合成 def）。</summary>
    static Dictionary<string, object> ContentDef(Dictionary<string, object> chess, string chessId, Dictionary<string, object> ov)
    {
        var def = SimData.NormalizeChess(chess[chessId] as Dictionary<string, object>);
        if (def == null) return null;
        if (ov != null) foreach (var kv in ov) def[kv.Key] = kv.Value;
        return def;
    }

    static void CompareContent(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        string dir = Path.Combine(root, "reference", "app", "data");
        Dictionary<string, object> Read(string f) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Read("chess.json"), ["enemies"] = Read("enemies.json"), ["tokens"] = Read("tokens.json"),
            ["stages"] = Read("stages.json"), ["waves"] = Read("waves.json"), ["backups"] = Read("backups.json"),
            ["effects"] = Read("effects.json"),
        };
        var ds = new SimData.DataSource(data, null);
        var chess = (Dictionary<string, object>)data["chess"];
        var byName = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
            byName[c.GetProperty("name").GetString()] = c;

        var wul = byName["withUnitLoadouts"];
        var players = wul.GetProperty("spec").GetProperty("players").EnumerateArray()
            .Select(x => J(x) as Dictionary<string, object>).ToList();
        var view = SimData.DataSource.WithUnitLoadouts(ds, players);

        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            if (name == "predicates")
            {
                var defs = spec.GetProperty("defs").EnumerateArray().Select(x => J(x) as Dictionary<string, object>).ToList();
                var regs = spec.GetProperty("regs").EnumerateArray().Select(x => J(x) as Dictionary<string, object>).ToList();
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["standIn"] = defs.Select(d => (object)Content.IsStandInDef(d)).ToList(),
                    ["diy"] = defs.Select(d => (object)Content.IsDiyDef(d)).ToList(),
                    ["keys"] = defs.Select(d => (object)regs.Select(r => (object)Content.KitKeyOf(d, r)).ToList()).ToList(),
                };
            }
            else if (name == "withUnitLoadouts")
            {
                var ids = spec.GetProperty("ids").EnumerateArray().Select(x => x.GetString()).ToList();
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["isView"] = !ReferenceEquals(view, ds),
                    ["loadoutConflicts"] = view.loadoutConflicts?.Cast<object>().ToList(),
                    ["view"] = ids.Select(id => (object)DefSig(view.GetChess(id))).ToList(),
                    ["plain"] = ids.Select(id => (object)DefSig(ds.GetChess(id))).ToList(),
                };
            }
            else if (name == "withUnitLoadouts.plain")
            {
                var pp = spec.GetProperty("players").EnumerateArray()
                    .Select(x => J(x) as Dictionary<string, object>).ToList();
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["same"] = ReferenceEquals(SimData.DataSource.WithUnitLoadouts(ds, pp), ds),
                };
            }
            else if (name == "kitOf")
            {
                string chessId = spec.GetProperty("chessId").GetString();
                var defs = spec.GetProperty("defs").EnumerateArray()
                    .Select(x => ContentDef(chess, chessId, J(x) as Dictionary<string, object>)).ToList();
                Content.KitBuilder dummy = (bb, ch, d) => null;
                var reg = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["chess_test_hit_a"] = dummy, ["chess_test_hit"] = dummy, ["char_test_stand"] = dummy,
                };
                var defA2 = defs[0];
                var defS2 = defs[3];
                var defBase = new Dictionary<string, object>(defA2, StringComparer.Ordinal) { ["id"] = "zzz", ["baseId"] = "chess_test_hit_a" };
                var bareDef = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = "chess_test_hit", ["charId"] = "x",
                };
                var standMiss = new Dictionary<string, object>(defS2, StringComparer.Ordinal) { ["charId"] = "char_none" };
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["hit"] = Content.KitOf(defA2, reg) != null,
                    ["hitBase"] = Content.KitOf(defBase, reg) != null,
                    ["hitBare"] = Content.KitOf(bareDef, reg) != null,
                    ["standIn"] = Content.KitOf(defS2, reg) != null,
                    ["standInMiss"] = Content.KitOf(standMiss, reg) == null ? null : "fn",
                    ["miss"] = Content.KitOf(defA2, new Dictionary<string, object>(StringComparer.Ordinal)) == null ? null : "fn",
                };
            }
            else if (name == "selectSkillSpec")
            {
                string chessId = spec.GetProperty("chessId").GetString();
                var dv = spec.GetProperty("defs");
                var defB = ContentDef(chess, chessId, J(dv.GetProperty("B")) as Dictionary<string, object>);
                var defC = ContentDef(chess, chessId, J(dv.GetProperty("C")) as Dictionary<string, object>);
                var defS2 = ContentDef(chess, chessId, J(dv.GetProperty("S")) as Dictionary<string, object>);
                string selId = spec.GetProperty("selSkillId").GetString();
                Dictionary<string, object> BaseKit() => new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skill"] = new SkillSpec { id = "default" },
                    ["skills"] = new Dictionary<string, object>(StringComparer.Ordinal),
                };
                var kitSkills = BaseKit();
                ((Dictionary<string, object>)kitSkills["skills"])[selId] = new SkillSpec { id = "sel", kind = "duration" };
                var kitGen = BaseKit();
                kitGen["install"] = (Action<Battle, Unit>)((b, u) => { });
                Dictionary<string, object> Sel(Dictionary<string, object> kit, Dictionary<string, object> def)
                {
                    var raw = SimData.Get(def, "raw") as Dictionary<string, object> ?? def;
                    var bb = SimData.Get(SimData.Get(def, "skill") as Dictionary<string, object>, "bb") as Dictionary<string, object>;
                    var outp = Content.SelectSkillSpec(kit, bb, raw, def);
                    var snap = KitSnap(outp);
                    snap["same"] = ReferenceEquals(outp, kit);
                    return snap;
                }
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["skillsHit"] = Sel(kitSkills, defC),
                    ["defaultHit"] = Sel(BaseKit(), defB),
                    ["genericFallback"] = Sel(kitGen, defC),
                    ["standInGeneric"] = Sel(BaseKit(), defS2),
                };
            }
            else if (name == "setupUnitKit")
            {
                string chessId = spec.GetProperty("chessId").GetString();
                var dv = spec.GetProperty("defs");
                var hitDef = ContentDef(chess, chessId, J(dv.GetProperty("hit")) as Dictionary<string, object>);
                var standDef = ContentDef(chess, chessId, J(dv.GetProperty("stand")) as Dictionary<string, object>);
                Dictionary<string, object> Run(string mode, Dictionary<string, object> def)
                {
                    var battle = new Battle
                    {
                        started = false, data = view,
                        opts = new Dictionary<string, object>(StringComparer.Ordinal),
                    };
                    var baseStats = new Dictionary<string, double>(StringComparer.Ordinal)
                    {
                        ["maxHp"] = 0, ["atk"] = 0, ["def"] = 0, ["res"] = 0, ["aspd"] = 0, ["bat"] = 0, ["blockCnt"] = 0,
                        ["spRecovery"] = 0, ["tauntLevel"] = 0, ["massLevel"] = 0, ["hpRecoveryPerSec"] = 0,
                        ["cost"] = 0, ["respawnTime"] = 0,
                    };
                    var u = new Unit(new UnitInit
                    {
                        id = 1, side = "ally", kind = "op", def = def,
                        defId = SimData.Get(def, "id") as string, name = SimData.Get(def, "name") as string,
                        uid = "u1", baseStats = baseStats, dir = "RIGHT", motion = "WALK", x = 0, y = 0,
                    });
                    u.deployed = true;
                    u.hp = 0;
                    u.player = new PlayerState
                    {
                        input = new Dictionary<string, object>(StringComparer.Ordinal) { ["units"] = new List<object>() },
                    };
                    return KitSnap(Content.SetupUnitKit(battle, u, mode));
                }
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["full"] = Run("full", hitDef),
                    ["genericMode"] = Run("generic", hitDef),
                    ["none"] = Run("none", hitDef),
                    ["standIn"] = Run("full", standDef),
                };
            }
            else
            {
                var battle = new Battle { data = view, started = false };
                bool isToken = name.StartsWith("sync.token", StringComparison.Ordinal);
                Unit unit;
                Unit owner = null;
                if (!isToken)
                {
                    string chessId = spec.GetProperty("chessId").GetString();
                    var def = ds.GetChess(chessId);
                    var entries = spec.GetProperty("entries").EnumerateArray().Select(x => J(x)).ToList();
                    unit = MakeContentUnit(spec.TryGetProperty("kind", out var kd) ? kd.GetString() : "op", def, "u1", entries);
                }
                else
                {
                    string ownerChess = spec.GetProperty("ownerChessId").GetString();
                    string tokenId = spec.GetProperty("tokenId").GetString();
                    double ownerSkill = spec.GetProperty("ownerSkill").GetDouble();
                    var ownerDef = ds.GetChess(ownerChess);
                    var ownerEntries = new List<object>
                    {
                        new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["uid"] = "o1", ["chessId"] = ownerChess, ["skillIndex"] = ownerSkill,
                        },
                    };
                    owner = MakeContentUnit("op", ownerDef, "o1", ownerEntries);
                    var tdef = ds.GetToken(tokenId, ownerChess, null);
                    var tokenEntries = spec.TryGetProperty("tokenEntry", out var te) && te.ValueKind != JsonValueKind.Null
                        ? new List<object> { J(te) } : new List<object>();
                    unit = MakeContentUnit("token", tdef, "t1", tokenEntries);
                    unit.ownerUnit = owner;
                }
                var before = unit.def;
                Content.SyncUnitLoadout(battle, unit);
                var snap = ContentUnitSnap(unit, before);
                if (isToken)
                    snap["ownerSkill"] = SimData.Get(SimData.Get(owner.def, "skill") as Dictionary<string, object>, "id");
                got = snap;
            }
            string want = c.GetProperty("out").GetString();
            string gotS = Canon(got);
            if (gotS != want) Fail("content." + name + "\n  got=" + gotS + "\n want=" + want);
            n++;
        }
        Console.WriteLine("content: " + n + " checks");
    }

    // ---- content/generic.js ----
    static double? NumOrNull(object v) => v is double d && !double.IsNaN(d) && !double.IsInfinity(d) ? d : (double?)null;

    static Dictionary<string, object> GenericSpecSnap(SkillSpec sp)
    {
        if (sp == null) return null;
        var outp = new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = sp.kind };
        outp["duration"] = NumOrNull(sp.duration);
        outp["ammo"] = NumOrNull(sp.ammo);
        outp["spCost"] = NumOrNull(sp.spCost);
        outp["spType"] = sp.spType;
        outp["activateOnDeploy"] = sp.activateOnDeploy;
        outp["trigger"] = sp.trigger as string;
        outp["mods"] = sp.mods == null ? null : new Dictionary<string, object>(sp.mods, StringComparer.Ordinal);
        if (sp.targeting != null)
        {
            var tg = new Dictionary<string, object>(StringComparer.Ordinal);
            if (sp.targeting.rangeGrid != null) tg["rangeGrid"] = sp.targeting.rangeGrid;
            if (sp.targeting.rangeExtend != null) tg["rangeExtend"] = sp.targeting.rangeExtend;
            if (sp.targeting.maxTargets != null) tg["maxTargets"] = sp.targeting.maxTargets;
            outp["targeting"] = tg.Count > 0 ? tg : null;
        }
        else outp["targeting"] = null;
        if (sp.attack != null)
        {
            var at = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in new[] { "atkScale", "healScale", "hits", "splashRadius", "noAttack", "dmgType" })
                if (sp.attack.TryGetValue(k, out var v) && v != null) at[k] = v;
            at["onHit"] = sp.attack.TryGetValue("onHit", out var oh) && oh is Delegate;
            at["onEachHit"] = sp.attack.TryGetValue("onEachHit", out var oeh) && oeh is Delegate;
            outp["attack"] = at;
        }
        else outp["attack"] = null;
        outp["onStart"] = sp.onStart != null;
        outp["onEnd"] = sp.onEnd != null;
        outp["onTick"] = sp.onTick != null;
        outp["counter"] = sp.counter == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["scale"] = sp.counter.scale, ["stat"] = sp.counter.stat, ["type"] = sp.counter.type,
            ["around"] = sp.counter.around, ["groundOnly"] = sp.counter.groundOnly,
            ["cooldown"] = sp.counter.cooldown, ["applyElement"] = sp.counter.applyElement != null,
        };
        return outp;
    }

    static void CompareGeneric(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        string dir = Path.Combine(root, "reference", "app", "data");
        Dictionary<string, object> Read(string f) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        var chess = Read("chess.json");
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            if (name == "chess")
            {
                var specs = new Dictionary<string, object>(StringComparer.Ordinal);
                var kinds = new Dictionary<string, object>(StringComparer.Ordinal);
                var talents = new Dictionary<string, object>(StringComparer.Ordinal);
                foreach (var ide in spec.GetProperty("ids").EnumerateArray())
                {
                    string id = ide.GetString();
                    var def = SimData.NormalizeChess(chess.TryGetValue(id, out var rec) ? rec as Dictionary<string, object> : null);
                    var sk = SimData.Get(def, "skill") as Dictionary<string, object>;
                    if (def == null || sk == null) continue;
                    var bb = SimData.Get(sk, "bb") as Dictionary<string, object>;
                    specs[id] = GenericSpecSnap(Generic.SkillSpecOf(sk, bb, def));
                    kinds[id] = Generic.Kind(sk, bb);
                    if (SimData.Get(def, "talents") is List<object> tl)
                    {
                        var rows = new List<object>();
                        for (int i = 0; i < tl.Count; i++)
                        {
                            var mods = Generic.StatTalentMods(tl[i] as Dictionary<string, object>);
                            rows.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["i"] = (double)i,
                                ["mods"] = mods == null ? null : new Dictionary<string, object>(mods.ToDictionary(x => x.Key, x => (object)x.Value), StringComparer.Ordinal),
                            });
                        }
                        if (rows.Count > 0) talents[id] = rows;
                    }
                }
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["specs"] = specs, ["kinds"] = kinds, ["talents"] = talents,
                };
            }
            else if (name == "cases")
            {
                var outs = new List<object>();
                foreach (var ce in spec.GetProperty("cases").EnumerateArray())
                {
                    var sk = J(ce.GetProperty("sk")) as Dictionary<string, object>;
                    var def = J(ce.GetProperty("def")) as Dictionary<string, object>;
                    outs.Add(GenericSpecSnap(Generic.SkillSpecOf(sk, SimData.Get(sk, "bb") as Dictionary<string, object>, def)));
                }
                got = outs;
            }
            else if (name == "talents.stats")
            {
                got = spec.GetProperty("talents").EnumerateArray()
                    .Select(t => (object)(Generic.StatTalentMods(J(t) as Dictionary<string, object>) is Dictionary<string, double> m
                        ? new Dictionary<string, object>(m.ToDictionary(x => x.Key, x => (object)x.Value), StringComparer.Ordinal)
                        : null)).ToList();
            }
            else if (name == "talents.kit")
            {
                var list = spec.GetProperty("talents").EnumerateArray().Select(t => (object)J(t)).ToList();
                var kit = Generic.Talents(new Dictionary<string, object>(StringComparer.Ordinal) { ["talents"] = list });
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["count"] = (double)kit.Count,
                    ["keys"] = kit.Select(t => (object)(SimData.Get(t as Dictionary<string, object>, "install") is Delegate ? "function" : "none")).ToList(),
                };
            }
            else
            {
                // kit.shape
                string firstId = spec.GetProperty("firstId").GetString();
                var def = SimData.NormalizeChess(chess[firstId] as Dictionary<string, object>);
                var sk = SimData.Get(def, "skill") as Dictionary<string, object>;
                Dictionary<string, object> Shape(Dictionary<string, object> k)
                    => new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["generic"] = Json.Truthy(SimData.Get(k, "generic")),
                        ["hasSkill"] = SimData.Get(k, "skill") != null,
                        ["talentCount"] = (double)((SimData.Get(k, "talents") as List<object>)?.Count ?? 0),
                        ["hasInstall"] = SimData.Get(k, "install") is Delegate,
                        ["kind"] = (SimData.Get(k, "skill") as SkillSpec)?.kind,
                    };
                got = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["withDef"] = Shape(Generic.Kit(SimData.Get(sk, "bb") as Dictionary<string, object>,
                        chess[firstId] as Dictionary<string, object>, def)),
                    ["noSkill"] = Shape(Generic.Kit(new Dictionary<string, object>(StringComparer.Ordinal),
                        new Dictionary<string, object>(StringComparer.Ordinal) { ["skills"] = new List<object>() }, null)),
                };
            }
            string want = c.GetProperty("out").GetString();
            string gotS = Canon(got);
            if (gotS != want) Fail("generic." + name + "\n  got=" + gotS + "\n want=" + want);
            n++;
        }
        Console.WriteLine("generic: " + n + " checks");
    }

    // ---- Battle.js 构造器 ----
    static void CompareBattleInit(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        string dir = Path.Combine(root, "reference", "app", "data");
        Dictionary<string, object> Read(string f) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Read("chess.json"), ["enemies"] = Read("enemies.json"), ["tokens"] = Read("tokens.json"),
            ["stages"] = Read("stages.json"), ["waves"] = Read("waves.json"), ["backups"] = Read("backups.json"),
            ["effects"] = Read("effects.json"),
        };
        var ds = new SimData.DataSource(data, null);

        static Dictionary<string, object> RouteSnap(Dictionary<string, object> r) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["motion"] = SimData.Get(r, "motion"),
            ["start"] = SimData.Get(r, "start"),
            ["end"] = SimData.Get(r, "end"),
            ["cps"] = (double)((SimData.Get(r, "checkpoints") as List<object>)?.Count ?? 0),
        };

        static Dictionary<string, object> TileSnap(TileInfo t) => new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["key"] = t.key, ["height"] = t.height, ["build"] = t.build, ["pass"] = t.pass, ["terrain"] = t.terrain,
        };

        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec").GetProperty("opts");
            var o = new BattleOpts
            {
                data = ds,
                seed = spec.TryGetProperty("seed", out var sd) ? sd.GetDouble() : 1,
                kind = spec.TryGetProperty("kind", out var kd) ? kd.GetString() : "normal",
                modeId = spec.TryGetProperty("modeId", out var mi) && mi.ValueKind == JsonValueKind.String ? mi.GetString() : null,
                round = spec.TryGetProperty("round", out var rd) ? rd.GetInt32() : 0,
                fieldId = spec.TryGetProperty("fieldId", out var fi) && fi.ValueKind == JsonValueKind.String ? fi.GetString() : null,
                stageId = spec.TryGetProperty("stageId", out var si) ? si.GetString() : null,
                timeLimit = spec.TryGetProperty("timeLimit", out var tl) ? tl.GetDouble() : (double?)null,
                flags = spec.TryGetProperty("flags", out var fl) ? J(fl) as Dictionary<string, object> : new Dictionary<string, object>(StringComparer.Ordinal),
                players = spec.TryGetProperty("players", out var pl)
                    ? pl.EnumerateArray().Select(x => J(x) as Dictionary<string, object>).ToList() : new List<Dictionary<string, object>>(),
                routes = spec.TryGetProperty("routes", out var rt)
                    ? rt.EnumerateArray().Select(x => J(x) as Dictionary<string, object>).ToList() : new List<Dictionary<string, object>>(),
                spawns = spec.TryGetProperty("spawns", out var sp)
                    ? sp.EnumerateArray().Select(x => J(x) as Dictionary<string, object>).ToList() : new List<Dictionary<string, object>>(),
            };
            if (spec.TryGetProperty("enemyOverrides", out var eo) && eo.ValueKind == JsonValueKind.Object)
            {
                o.enemyOverrides = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
                foreach (var p in eo.EnumerateObject())
                    if (J(p.Value) is Dictionary<string, object> d) o.enemyOverrides[p.Name] = d;
            }
            var b = new Battle(o);
            var flags = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var k in new[] { "layerGainsEnabled", "dpInit", "dpPerSec", "dpMax", "startOpCooldown" })
                flags[k] = b.flags.TryGetValue(k, out var fv) ? fv : null;
            var snap = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["seed"] = b.seed, ["kind"] = b.kind, ["modeId"] = b.modeId, ["round"] = (double)b.round,
                ["fieldId"] = b.fieldId, ["stageId"] = b.stageId,
                ["rect"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["r0"] = (double)b.rect.r0, ["r1"] = (double)b.rect.r1,
                    ["c0"] = (double)b.rect.c0, ["c1"] = (double)b.rect.c1,
                },
                ["timeLimit"] = b.timeLimit, ["dt"] = b.dt, ["time"] = b.time, ["tickCount"] = (double)b.tickCount,
                ["contentMode"] = b.contentMode, ["flags"] = flags,
                ["players"] = b.players.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["playerId"] = p.playerId, ["dp"] = p.dp,
                }).ToList(),
                ["routes"] = b.routes.Select(r => (object)RouteSnap(r)).ToList(),
                ["pending"] = b._pending.Select(p => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["time"] = p.TryGetValue("time", out var pt) ? pt : null,
                    ["seq"] = p.TryGetValue("seq", out var ps) ? ps : null,
                    ["key"] = p.TryGetValue("key", out var pk) ? pk : null,
                }).ToList(),
                ["counts"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["units"] = (double)b.units.Count, ["enemies"] = (double)b.enemies.Count,
                    ["allies"] = (double)b.allyUnits.Count,
                    ["occ"] = (double)b._occ.Values.Count(x => x != null),
                },
                ["seqs"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["id"] = (double)b._idSeq, ["attack"] = (double)b._attackSeq,
                    ["deploy"] = (double)b._deploySeq, ["spawn"] = (double)b._spawnSeq,
                },
                ["totals"] = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["killed"] = b.killed, ["total"] = b.total, ["killedInTotal"] = b.killedInTotal,
                    ["leakedInTotal"] = b.leakedInTotal, ["leaked"] = b.leakedCount,
                },
                ["tiles"] = new List<object>
                {
                    TileSnap(b.grid.Tile(0, 0)), TileSnap(b.grid.Tile(5, 5)),
                    TileSnap(b.grid.Tile(10, 10)), TileSnap(b.grid.Tile(18, 20)),
                },
                ["started"] = b.started, ["finished"] = b.finished, ["reason"] = b.reason,
            };
            string want = c.GetProperty("out").GetString();
            string gotS = Canon(snap);
            if (gotS != want) Fail("battleinit." + name + "\n  got=" + gotS + "\n want=" + want);
            n++;
        }
        Console.WriteLine("battleinit: " + n + " checks");
    }

    // ---- spec.js（BattleSpec / LP / 联防 / 进度）----
    static Dictionary<string, object> SpecBattleSnap(Battle b, bool withBoss = false)
    {
        var snap = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["seed"] = b.seed, ["kind"] = b.kind, ["stageId"] = b.stageId, ["timeLimit"] = b.timeLimit,
            ["rect"] = b.rect == null ? null : new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["r0"] = (double)b.rect.r0, ["r1"] = (double)b.rect.r1,
                ["c0"] = (double)b.rect.c0, ["c1"] = (double)b.rect.c1,
            },
            ["contentMode"] = b.contentMode, ["pending"] = (double)b._pending.Count,
            ["flags"] = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["dpInit"] = b.flags.TryGetValue("dpInit", out var dpi) ? dpi : null,
                ["layerGainsEnabled"] = b.flags.TryGetValue("layerGainsEnabled", out var lge) ? lge : null,
            },
            ["tiles"] = new List<object>
            {
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["key"] = b.grid.Tile(5, 5).key, ["build"] = b.grid.Tile(5, 5).build, ["pass"] = b.grid.Tile(5, 5).pass,
                },
            },
            ["killed"] = b.killed, ["total"] = b.total, ["resolved"] = b.Resolved,
        };
        if (withBoss)
            snap["boss"] = b.sharedBoss is LocalBossPool lbp
                ? new Dictionary<string, object>(StringComparer.Ordinal) { ["maxHp"] = lbp.maxHp, ["hp"] = lbp.hp }
                : null;
        return snap;
    }

    static void CompareSpec(string root, string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        string dir = Path.Combine(root, "reference", "app", "data");
        Dictionary<string, object> Read(string f) => (Dictionary<string, object>)Json.Parse(File.ReadAllText(Path.Combine(dir, f)));
        var data = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["chess"] = Read("chess.json"), ["enemies"] = Read("enemies.json"), ["tokens"] = Read("tokens.json"),
            ["stages"] = Read("stages.json"), ["waves"] = Read("waves.json"), ["backups"] = Read("backups.json"),
            ["effects"] = Read("effects.json"),
        };
        var ds = new SimData.DataSource(data, null);
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString();
            var spec = c.GetProperty("spec");
            object got;
            if (name == "sanitize")
            {
                got = spec.GetProperty("units").EnumerateArray()
                    .Select(u => (object)Spec.SanitizeUnitLoadout(J(u) as Dictionary<string, object>)).ToList();
            }
            else if (name == "build")
            {
                got = spec.GetProperty("cases").EnumerateArray()
                    .Select(x => (object)Spec.BuildBattleSpec(J(x) as Dictionary<string, object>)).ToList();
            }
            else if (name == "build.version")
            {
                var list = new List<object>();
                foreach (var x in spec.GetProperty("cases").EnumerateArray())
                {
                    var o = J(x) as Dictionary<string, object>;
                    object outp = null;
                    object err = null;
                    try { outp = Spec.BuildBattleSpec(o); }
                    catch (Exception e)
                    {
                        err = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["name"] = "RangeError", ["message"] = e.Message,
                        };
                    }
                    list.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["spec"] = J(x), ["out"] = outp, ["error"] = err,
                    });
                }
                got = list;
            }
            else if (name == "create.normal" || name == "create.boss")
            {
                var s = J(spec.GetProperty("spec")) as Dictionary<string, object>;
                var b = Spec.CreateBattleFromSpec(s, ds);
                got = SpecBattleSnap(b, name == "create.boss");
            }
            else if (name == "uniteLeft" || name == "progress.unite" || name == "progress.boss")
            {
                // 复用 dump 里 create.* 之外的构造参数：直接从 spec 里读不到时按用例名重建
                var s = name == "uniteLeft" || name == "progress.unite"
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v"] = 1.0, ["kind"] = "unite", ["seed"] = 5.0, ["stageId"] = spec.GetProperty("stageId").GetString(),
                        ["players"] = new List<object>(), ["routes"] = new List<object>(), ["flags"] = new Dictionary<string, object>(),
                        ["enemyOverrides"] = new Dictionary<string, object>(), ["timeLimit"] = null,
                        ["spawns"] = new List<object>
                        {
                            new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["time"] = 2.0, ["key"] = "k", ["route"] = 0.0, ["row"] = 1.0, ["col"] = 1.0,
                                ["sourcePlayerId"] = "p1", ["enemyKey"] = "enemy_x",
                            },
                            new Dictionary<string, object>(StringComparer.Ordinal)
                            {
                                ["time"] = 3.0, ["key"] = "k", ["route"] = 0.0, ["row"] = 2.0, ["col"] = 1.0,
                                ["sourcePlayerId"] = "p2", ["enemyKey"] = "enemy_x",
                            },
                        },
                    }
                    : new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["v"] = 1.0, ["kind"] = "boss", ["seed"] = 5.0, ["stageId"] = spec.GetProperty("stageId").GetString(),
                        ["players"] = new List<object>(), ["spawns"] = new List<object>(), ["routes"] = new List<object>(),
                        ["flags"] = new Dictionary<string, object>(), ["enemyOverrides"] = new Dictionary<string, object>(),
                        ["timeLimit"] = null,
                        ["boss"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["poolHp"] = 100.0, ["poolMax"] = 200.0 },
                    };
                var b = Spec.CreateBattleFromSpec(s, ds);
                got = name == "uniteLeft" ? (object)Spec.UniteLeft(b) : Spec.BattleProgress(b);
            }
            else if (name == "lpMeter")
            {
                var s = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["v"] = 1.0, ["kind"] = "normal", ["seed"] = 5.0, ["stageId"] = spec.GetProperty("stageId").GetString(),
                    ["players"] = new List<object>(), ["spawns"] = new List<object>(), ["routes"] = new List<object>(),
                    ["flags"] = new Dictionary<string, object>(), ["enemyOverrides"] = new Dictionary<string, object>(),
                    ["timeLimit"] = 60.0,
                };
                var b = Spec.CreateBattleFromSpec(s, ds);
                var meter = Spec.AttachLpMeter(b);
                b.Emit("enemyLeak", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemy"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["lpr"] = 2.0 },
                });
                b.Emit("enemyLeak", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemy"] = new Dictionary<string, object>(StringComparer.Ordinal),
                });
                b.Emit("lpLoss", new Dictionary<string, object>(StringComparer.Ordinal) { ["amount"] = 3.0 });
                b.Emit("lpLoss", new Dictionary<string, object>(StringComparer.Ordinal) { ["amount"] = -1.0 });
                double lp = meter.lp;
                meter.detach();
                b.Emit("enemyLeak", new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["enemy"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["lpr"] = 5.0 },
                });
                got = new Dictionary<string, object>(StringComparer.Ordinal) { ["lp"] = lp, ["afterDetach"] = meter.lp };
            }
            else { Fail("spec unknown " + name); got = null; }
            string want = c.GetProperty("out").GetString();
            string gotS = Canon(got);
            if (gotS != want) Fail("spec." + name + "\n  got=" + gotS + "\n want=" + want);
            n++;
        }
        Console.WriteLine("spec: " + n + " checks");
    }

    static void Check(string path, double got, double want)
    {
        if (double.IsNaN(want) ? double.IsNaN(got) : got.Equals(want)) return;
        Fail(path + " got=" + got.ToString("R", CultureInfo.InvariantCulture) + " want=" + want.ToString("R", CultureInfo.InvariantCulture));
    }

    static void CheckStr(string path, string got, string want)
    {
        if (string.Equals(got, want, StringComparison.Ordinal)) return;
        Fail(path + " got=" + got + " want=" + want);
    }

    static void Fail(string msg)
    {
        _fail++;
        Console.WriteLine("FAIL " + msg);
    }
}
