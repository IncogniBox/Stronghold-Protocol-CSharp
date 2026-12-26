// Stronghold.Sim.Parity / OffersParity.cs
//
// shared/plugins/offers.js 的对拍：常量 / readRounds / roundsMatch / roundsText / effectProblem /
// readOfferCards / readOfferFile / offerAt / offersAt / offerProblem。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareOffers(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { MaxDepth = 256 });
        var spec = doc.RootElement.GetProperty("checks")[0].GetProperty("spec");
        int n = 0;

        var constants = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["OFFERS_PART"] = Offers.OFFERS_PART,
            ["OFFERS_PERMISSION"] = Offers.OFFERS_PERMISSION,
            ["OFFER_FILE_VERSION"] = Offers.OFFER_FILE_VERSION,
            ["OFFER_WHEN"] = Offers.OFFER_WHEN,
            ["OFFER_QUORUM"] = Offers.OFFER_QUORUM,
            ["OFFER_TIMEOUT"] = Offers.OFFER_TIMEOUT,
            ["OFFER_DEFER"] = Offers.OFFER_DEFER,
            ["OFFER_EFFECTS"] = Offers.OFFER_EFFECTS,
            ["OFFER_ICONS"] = Offers.OFFER_ICONS,
            ["OFFER_CARDS_MAX"] = Offers.OFFER_CARDS_MAX,
            ["OFFER_NAMES"] = Offers.OFFER_NAMES,
            ["OFFER_ROUND_MAX"] = Offers.OFFER_ROUND_MAX,
        };
        CheckStr("offers.constants", Canon(constants), spec.GetProperty("constants").GetString());
        n++;

        foreach (var c in spec.GetProperty("rounds").EnumerateArray())
        {
            var got = Offers.ReadRounds(FromJson(c.GetProperty("v")));
            CheckStr("offers.readRounds", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("match").EnumerateArray())
        {
            var expr = FromJson(c.GetProperty("expr")) as Dictionary<string, object>;
            var got = Offers.RoundsMatch(expr, FromJson(c.GetProperty("round")));
            CheckStr("offers.roundsMatch", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("text").EnumerateArray())
        {
            var expr = FromJson(c.GetProperty("expr")) as Dictionary<string, object>;
            CheckStr("offers.roundsText", Canon(Offers.RoundsText(expr)), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("effects").EnumerateArray())
        {
            var got = Offers.EffectProblem(FromJson(c.GetProperty("effect")), c.GetProperty("at").GetString());
            CheckStr("offers.effectProblem", Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("cards").EnumerateArray())
        {
            var offer = (Dictionary<string, object>)FromJson(c.GetProperty("offer"));
            var got = Offers.ReadOfferCards(FromJson(c.GetProperty("raw")), offer);
            CheckStr("offers.readOfferCards[" + c.GetProperty("name").GetString() + "]",
                Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("files").EnumerateArray())
        {
            var got = Offers.ReadOfferFile(FromJson(c.GetProperty("raw")),
                c.GetProperty("pluginId").GetString(), c.GetProperty("rel").GetString());
            CheckStr("offers.readOfferFile[" + c.GetProperty("name").GetString() + "]",
                Canon(got), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("at").EnumerateArray())
        {
            var offer = FromJson(c.GetProperty("offer")) as Dictionary<string, object>;
            var q = (Dictionary<string, object>)FromJson(c.GetProperty("q"));
            CheckStr("offers.offerAt", Canon(Offers.OfferAt(offer, q)), c.GetProperty("out").GetString());
            n++;
        }

        foreach (var c in spec.GetProperty("ats").EnumerateArray())
        {
            var plugins = FromJson(c.GetProperty("plugins")) as List<object>;
            var q = (Dictionary<string, object>)FromJson(c.GetProperty("q"));
            CheckStr("offers.offersAt", Canon(Offers.OffersAt(plugins, q)), c.GetProperty("out").GetString());
            n++;
        }

        CheckStr("offers.offerProblem",
            Canon(Offers.OfferProblem("PLUGIN_OFFER_SHAPE", "p", "m")),
            spec.GetProperty("problem")[0].GetString());
        n++;

        Console.WriteLine("offers pure: " + n + " 项");
        return n;
    }
}
