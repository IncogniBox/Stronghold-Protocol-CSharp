// Stronghold.Sim.Parity / UiShortcutsParity.cs
//
// public/js/ui/gameLogic/shortcuts.js 的纯逻辑对拍。
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stronghold.Sim;

static partial class Program
{
    static int CompareUiShortcuts(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("checks").EnumerateArray())
        {
            var spec = c.GetProperty("spec");

            var labels = new List<object>();
            foreach (var code in new object[] { "KeyQ", "Digit1", "Comma", "Space", "Delete", "Escape", "Backquote", 5.0 })
                labels.Add(UiShortcuts.HotkeyLabel(code));
            var bindable = new List<object>();
            foreach (var code in new object[] { "KeyQ", "Escape", "Cancel", "Comma", "", 5.0 })
                bindable.Add(UiShortcuts.IsBindableCode(code));

            var sanitize = spec.GetProperty("sanitize").EnumerateArray()
                .Select(r => (object)UiShortcuts.SanitizeHotkeys(FromJson(r))).ToList();
            var isDefault = new List<object>
            {
                UiShortcuts.IsDefaultHotkeys(null), UiShortcuts.IsDefaultHotkeys(new Dictionary<string, object>()),
                UiShortcuts.IsDefaultHotkeys(new Dictionary<string, object>(StringComparer.Ordinal) { ["refresh"] = "KeyG" }),
            };
            var rebind = new List<object>
            {
                UiShortcuts.RebindHotkey(null, "refresh", "KeyG"),
                UiShortcuts.RebindHotkey(null, "refresh", "KeyQ"),
                UiShortcuts.RebindHotkey(null, "buy", "KeyW"),
                UiShortcuts.RebindHotkey(null, "nope", "KeyG"),
                UiShortcuts.RebindHotkey(null, "refresh", "Escape"),
            };

            var events = spec.GetProperty("events").EnumerateArray()
                .Select(e => FromJson(e) as Dictionary<string, object>).ToList();
            var custom = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["buy"] = "KeyA", ["refresh"] = "KeyG", ["freeze"] = "KeyF", ["levelUp"] = "KeyD",
                ["retreat"] = "KeyQ", ["sell"] = "KeyX", ["ready"] = "Space",
            };
            var action = events.Select(e => (object)UiShortcuts.ActionForKey(e)).ToList();
            var actionCustom = events.Select(e => (object)UiShortcuts.ActionForKey(e, custom)).ToList();
            var hotkeyOf = events.Select(e => (object)UiShortcuts.HotkeyOf(e)).ToList();

            var capture = spec.GetProperty("capture").EnumerateArray()
                .Select(e => (object)UiShortcuts.CaptureHotkey(FromJson(e) as Dictionary<string, object>)).ToList();
            var shortcut = spec.GetProperty("shortcut").EnumerateArray()
                .Select(e => (object)UiShortcuts.ShortcutFor(FromJson(e) as Dictionary<string, object>)).ToList();

            var swallow = new List<object>
            {
                UiShortcuts.FacingSwallows(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = " " }),
                UiShortcuts.FacingSwallows(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "r" }),
                UiShortcuts.FacingSwallows(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "z" }),
            };

            var enter = new List<object>
            {
                UiShortcuts.FacingEnter(EnterEv(), true, sel => sel == ".fwheel__cancel"),
                UiShortcuts.FacingEnter(EnterEv(), true, sel => sel != ".fwheel__cancel"),
                UiShortcuts.FacingEnter(EnterEv(), true, sel => false),
                UiShortcuts.FacingEnter(EnterEv(), false, sel => false),
                UiShortcuts.FacingEnter(new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "Escape" }, true),
                UiShortcuts.FacingEnter(EnterEv(), true),
            };

            var closes = new List<object>
            {
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "piece" }),
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "unit" }),
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "terrain" }),
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "device" }),
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>(StringComparer.Ordinal) { ["kind"] = "shop" }),
                UiShortcuts.ClosesOnFieldPress(null),
                UiShortcuts.ClosesOnFieldPress(new Dictionary<string, object>()),
            };
            var blocked = new List<object>
            {
                UiShortcuts.ShortcutBlocked(null), UiShortcuts.ShortcutBlocked("buy"),
                UiShortcuts.ShortcutBlocked("buy", true), UiShortcuts.ShortcutBlocked("escape", false, true),
                UiShortcuts.ShortcutBlocked("buy", false, true),
            };
            var suspend = spec.GetProperty("suspend").EnumerateArray()
                .Select(s => (object)UiShortcuts.PrepShortcutsSuspended(FromJson(s) as Dictionary<string, object>)).ToList();

            var outs = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["actions"] = UiShortcuts.HOTKEY_ACTIONS.Cast<object>().ToList(),
                ["defaults"] = UiShortcuts.DEFAULT_HOTKEYS,
                ["labels"] = labels, ["bindable"] = bindable, ["sanitize"] = sanitize, ["isDefault"] = isDefault,
                ["rebind"] = rebind, ["action"] = action, ["actionCustom"] = actionCustom, ["hotkeyOf"] = hotkeyOf,
                ["capture"] = capture, ["shortcut"] = shortcut, ["swallow"] = swallow, ["enter"] = enter,
                ["closes"] = closes, ["blocked"] = blocked, ["suspend"] = suspend,
            };
            CheckStr("uishortcuts", Canon(outs), c.GetProperty("out").GetString());
            n++;
        }
        Console.WriteLine("ui shortcuts pure: " + n + " 项");
        return n;
    }

    static Dictionary<string, object> EnterEv()
        => new Dictionary<string, object>(StringComparer.Ordinal) { ["key"] = "Enter" };
}
