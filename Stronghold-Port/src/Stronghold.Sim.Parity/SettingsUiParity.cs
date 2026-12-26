// Stronghold.Sim.Parity / SettingsUiParity.cs
//
// public/js/ui/settings.js 的界面常量表对拍（QUALITY / OFFICIAL_FX / TEXT_SCALES / FRAME_RATE_LABELS /
// VOICE_LANG_TAGS / HOTKEY_NAMES / ISSUES_URL / DIAG_NOTES）。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareSettingsUi(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["quality"] = UiSettings.QUALITY_OPTIONS,
                ["officialFx"] = UiSettings.OFFICIAL_FX_OPTIONS,
                ["textScales"] = UiSettings.TEXT_SCALE_OPTIONS,
                ["voiceLangTags"] = UiSettings.VOICE_LANG_TAGS,
                ["hotkeyNames"] = UiSettings.HOTKEY_NAMES,
                ["issuesUrl"] = UiSettings.ISSUES_URL,
                ["diagNotes"] = UiSettings.DIAG_NOTES,
            };
            CheckStr("settingsui", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("settings ui 对拍 " + n + " 项");
        return n;
    }
}
