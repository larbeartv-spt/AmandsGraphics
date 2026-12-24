// Amands Graphics for SPT 5.0. Original mod by Amands2Mello, kept going by ArchangelWTF (MIT).
// 5.0 draws its picture with a new system (RenderStack), so this is a rewrite: same idea, same per-map curves, new way in.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using BepInEx.Unity.IL2CPP.Configuration;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace AmandsGraphics;

public enum Preset { Natural, Clear, Vivid, Classic, Custom }

public enum Curve { Game, AmandsACES, AmandsFilmic }

/// <summary>One full set of slider positions.</summary>
public readonly record struct Look(int Brightness, int Color, int Clarity, int Sharpness, int Bloom, int DarkEdges, bool GameFilter, Curve Curve);

/// <summary>Read by the F12 settings window by name.</summary>
internal sealed class ConfigurationManagerAttributes
{
    public int? Order;
}

[BepInPlugin("local.amandsgraphics", "Amands Graphics", "1.8.0")]
public class Plugin : BasePlugin
{
    internal static ManualLogSource Logger;
    internal static ConfigEntry<bool> Enabled, GameFilter, SkipNightVision, Label;
    internal static ConfigEntry<Preset> Chosen;
    internal static ConfigEntry<KeyboardShortcut> ToggleKey, PresetKey;
    internal static ConfigEntry<int> Brightness, Color, Clarity, Sharpness, Bloom, DarkEdges;
    internal static ConfigEntry<Curve> ToneCurve;
    internal static ConfigEntry<float> CurveBrightness;
    internal static int Version;  // goes up with every change, so the picture is only touched when needed

    internal static readonly Dictionary<Preset, Look> Presets = new()
    {
        [Preset.Natural] = new(50, 55, 15, 55, 50, 50, true, Curve.Game),
        [Preset.Clear] = new(56, 55, 35, 65, 30, 20, true, Curve.Game),
        [Preset.Vivid] = new(52, 72, 45, 60, 60, 50, true, Curve.Game),
        [Preset.Classic] = new(50, 50, 0, 0, 25, 50, false, Curve.AmandsACES),
    };

    private static bool _filling;

    public override void Load()
    {
        Logger = Log;
        RuntimeHelpers.RunClassConstructor(typeof(KeyboardShortcut).TypeHandle);  // lets the settings file store keys
        const string main = "1. Start here", look = "2. Fine tuning", more = "3. More";
        var start = Presets[Preset.Natural];

        Enabled = Config.Bind(main, "Enabled", true, Text("Off gives you the game's own picture, untouched.", 10));
        Chosen = Config.Bind(main, "Preset", Preset.Natural, Text(
            "Picking one fills in the sliders below.\n" +
            "Natural: the game's look, a little crisper.\n" +
            "Clear: easier to see. Less glow and darkness at the edges, more detail.\n" +
            "Vivid: strong color and detail.\n" +
            "Classic: Amands' original contrast curves, one per map.\n" +
            "Custom: your own. Moving any slider switches to this by itself.", 9));
        ToggleKey = Config.Bind(main, "On/off key", new KeyboardShortcut(KeyCode.Insert), Text("Flips between the game's picture and yours, to compare.", 8));
        PresetKey = Config.Bind(main, "Next preset key", new KeyboardShortcut(KeyCode.Insert, KeyCode.LeftShift), Text("Goes to the next preset while you look at the picture.", 7));

        Brightness = Slider(look, "Brightness", start.Brightness, "50 is the game's own.", 10);
        Color = Slider(look, "Color", start.Color, "50 is the game's own. Lower is grayer, higher is richer.", 9);
        Clarity = Slider(look, "Clarity", start.Clarity, "Brings out detail and shadows. 0 is the game's own.", 8);
        Sharpness = Slider(look, "Sharpness", start.Sharpness, "50 is the game's own. Lower is softer, higher is sharper.", 7);
        Bloom = Slider(look, "Bloom", start.Bloom, "Glow around bright things. 50 is the game's own, 0 is none.", 6);
        DarkEdges = Slider(look, "Dark edges", start.DarkEdges, "Darkness at the edges of the screen. 50 is the game's own, 0 is none.", 5);
        GameFilter = Config.Bind(look, "Game color filter", start.GameFilter, Text("The color tint the game puts over everything. Amands' original turned it off.", 4));
        ToneCurve = Config.Bind(look, "Contrast curve", start.Curve, Text("How bright and dark are spread out. Game is the game's own. The other two are Amands' original curves, one per map.", 3));
        CurveBrightness = Config.Bind(look, "Curve brightness", 0f, new ConfigDescription("Only for Amands' curves: lower this if they are too bright, raise it if too dark.",
            new AcceptableValueRange<float>(-1f, 1f), new ConfigurationManagerAttributes { Order = 2 }));

        SkipNightVision = Config.Bind(more, "Leave night vision alone", true, Text("Gives you the game's own picture while night vision is on.", 3));
        Label = Config.Bind(more, "Show a label", true, Text("Shows what is on for a few seconds when you press a key.", 2));

        Chosen.SettingChanged += (_, _) => Guard(FillFromPreset);
        foreach (var slider in new ConfigEntryBase[] { Brightness, Color, Clarity, Sharpness, Bloom, DarkEdges, GameFilter, ToneCurve }) Watch(slider);
        Config.SettingChanged += (_, _) => Version++;

        // a preset wins over old slider values, also after an update that changed it
        if (Chosen.Value != Preset.Custom && Current() != Presets[Chosen.Value]) Guard(FillFromPreset);

        ClassInjector.RegisterTypeInIl2Cpp<Runner>();
        AddComponent<Runner>();
        Logger.LogInfo($"Loaded. {(Enabled.Value ? "On" : "Off")}, preset {Chosen.Value}, keys {ToggleKey.Value} and {PresetKey.Value}");
    }

    internal static Look Current() => new(Brightness.Value, Color.Value, Clarity.Value, Sharpness.Value, Bloom.Value, DarkEdges.Value, GameFilter.Value, ToneCurve.Value);

    internal static void NextPreset()
    {
        // Custom is skipped: going there and back would lose nothing, but it looks the same as the one before it
        var all = Presets.Keys.ToList();
        Chosen.Value = all[(all.IndexOf(Chosen.Value) + 1) % all.Count];
    }

    private static ConfigDescription Text(string text, int order) => new(text, null, new ConfigurationManagerAttributes { Order = order });

    private ConfigEntry<int> Slider(string section, string name, int value, string text, int order) =>
        Config.Bind(section, name, value, new ConfigDescription(text, new AcceptableValueRange<int>(0, 100), new ConfigurationManagerAttributes { Order = order }));

    private static void Watch(ConfigEntryBase entry)
    {
        entry.ConfigFile.SettingChanged += (_, args) =>
        {
            if (!_filling && args.ChangedSetting == entry && Chosen.Value != Preset.Custom) Guard(() => Chosen.Value = Preset.Custom);
        };
    }

    private static void FillFromPreset()
    {
        if (!Presets.TryGetValue(Chosen.Value, out var look)) return;
        (Brightness.Value, Color.Value, Clarity.Value, Sharpness.Value) = (look.Brightness, look.Color, look.Clarity, look.Sharpness);
        (Bloom.Value, DarkEdges.Value, GameFilter.Value, ToneCurve.Value) = (look.Bloom, look.DarkEdges, look.GameFilter, look.Curve);
    }

    private static void Guard(Action change)
    {
        if (_filling) return;
        _filling = true;
        try { change(); }
        finally { _filling = false; }
    }
}
