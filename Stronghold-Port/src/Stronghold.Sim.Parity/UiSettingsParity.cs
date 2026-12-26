// Stronghold.Sim.Parity / UiSettingsParity.cs
//
// public/js/ui/gameLogic/settings.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiSettings(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var voiceRaw = spec.GetProperty("voiceRaw").EnumerateArray()
                .Select(r => (object)UiSettings.SanitizeVoiceOverrides(FromJson(r))).ToList();
            var voiceFor = new List<object>();
            foreach (var fc in spec.GetProperty("forCases").EnumerateArray())
                voiceFor.Add(UiSettings.VoiceLangFor(FromJson(fc[0]), FromJson(fc[1]), FromJson(fc[2]), FromJson(fc[3])));

            var sanitize = spec.GetProperty("settingsRaw").EnumerateArray()
                .Select(r => (object)UiSettings.SanitizeSettings(FromJson(r))).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["textSizes"] = UiSettings.TEXT_SIZES.Cast<object>().ToList(),
                ["fxModes"] = UiSettings.OFFICIAL_FX_MODES.Cast<object>().ToList(),
                ["voiceLangs"] = UiSettings.VOICE_LANGS.Cast<object>().ToList(),
                ["defaults"] = UiSettings.DEFAULT_SETTINGS,
                ["voiceRaw"] = voiceRaw, ["for"] = voiceFor, ["sanitize"] = sanitize,
            };
            CheckStr("uisettings", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui settings pure: " + n + " 项");
        return n;
    }
}
