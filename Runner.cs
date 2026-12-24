using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Unity.IL2CPP.Configuration;
using Comfort.Common;
using EFT;
using RenderStackStructure.Core;
using RenderStackStructure.ImageEffects.GradingPostFxStructure;
using RenderStackStructure.ImageEffects.NightVisionStructure;
using RenderStackStructure.ImageEffects.SharpenStructure;
using RenderStackStructure.ImageEffects.TonemappingStructure;
using RenderStackStructure.ImageEffects.UltimateBloomStructure;
using RenderStackStructure.ImageEffects.VignetteStructure;
using RenderStackStructure.ImageEffects.VintageStructure;
using UnityEngine;

namespace AmandsGraphics;

// The game still has its old effects too, some with the same names. Without these lines the old ones would be picked.
using GradingPostFx = RenderStackStructure.ImageEffects.GradingPostFxStructure.GradingPostFx;
using NightVision = RenderStackStructure.ImageEffects.NightVisionStructure.NightVision;
using Sharpen = RenderStackStructure.ImageEffects.SharpenStructure.Sharpen;
using Tonemapping = RenderStackStructure.ImageEffects.TonemappingStructure.Tonemapping;
using UltimateBloom = RenderStackStructure.ImageEffects.UltimateBloomStructure.UltimateBloom;
using Vignette = RenderStackStructure.ImageEffects.VignetteStructure.Vignette;
using Vintage = RenderStackStructure.ImageEffects.VintageStructure.Vintage;

/// <summary>Finds the game's effects on the main camera, holds our values on them, and puts everything back when off.</summary>
public class Runner(IntPtr pointer) : MonoBehaviour(pointer)
{
    private const float LookEvery = 0.25f;

    private static readonly List<IHeld> Values = new();
    private static readonly HashSet<string> Broken = new();
    private static readonly Dictionary<IntPtr, (TonemappingProfile Profile, TonemapType Type, Vector3 Second)> Profiles = new();
    private static IntPtr _effects;
    private static NightVision _nightVision;
    private static Tonemapping _tone;
    private static string _map, _label = "", _state = "";
    private static int _version = -1, _errors;
    private static float _next, _labelUntil, _reportAt;

    public void Update()
    {
        if (_errors >= 5) return;
        try
        {
            Keys();
            if (_version == Plugin.Version && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + LookEvery;
            Look();
        }
        catch (Exception ex)
        {
            _errors++;
            Plugin.Logger.LogError($"{(_errors >= 5 ? "Stopped for this session. " : "")}{ex}");
            Release();
        }
    }

    public void OnGUI()
    {
        if (Time.realtimeSinceStartup > _labelUntil) return;
        GUI.Box(new Rect(Screen.width / 2f - 160, 40, 320, 28), _label);
    }

    private static void Keys()
    {
        if (!Input.anyKeyDown || !Singleton<GameWorld>.Instantiated) return;
        // the longer combination first: Shift + Insert must not also count as Insert
        if (Pressed(Plugin.PresetKey.Value))
        {
            Plugin.Enabled.Value = true;
            Plugin.NextPreset();
        }
        else if (Pressed(Plugin.ToggleKey.Value)) Plugin.Enabled.Value = !Plugin.Enabled.Value;
        else return;
        _label = $"Amands Graphics: {(Plugin.Enabled.Value ? Plugin.Chosen.Value : "off")}";
        if (Plugin.Label.Value) _labelUntil = Time.realtimeSinceStartup + 3;
    }

    private static bool Pressed(KeyboardShortcut key) =>
        key.MainKey != KeyCode.None && Input.GetKeyDown(key.MainKey) && key.Modifiers.All(m => Input.GetKey(m));

    private static void Look()
    {
        var changed = _version != Plugin.Version;
        _version = Plugin.Version;

        var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        var camera = world == null ? null : MainCamera();
        var effects = camera?._imageEffects;
        if (effects == null)
        {
            if (_effects == IntPtr.Zero) return;
            Release();
            Say("Not in a raid, nothing held");
            return;
        }
        var map = world.LocationId;
        if (effects.Pointer != _effects || map != _map)
        {
            Release();
            Find(camera);
            (_effects, _map, changed) = (effects.Pointer, map, true);
        }

        var night = Plugin.SkipNightVision.Value && _nightVision is { IsEnabled: true };
        if (!Plugin.Enabled.Value || night)
        {
            PutBack();
            Say(night ? "Night vision is on, the game's own picture" : "Off, the game's own picture");
            return;
        }
        foreach (var value in Values) Try(value.Name, () => value.Apply(changed));
        Say($"On. Map {_map}, {Plugin.Chosen.Value}, {Plugin.Current()}, curve brightness {Plugin.CurveBrightness.Value}");
        if (_reportAt > 0 && Time.unscaledTime > _reportAt)
        {
            _reportAt = 0;
            Report();
        }
    }

    /// <summary>Logs a state once, and the exact numbers shortly after, when the game has drawn with them.</summary>
    private static void Say(string state)
    {
        if (state == _state) return;
        _state = state;
        Plugin.Logger.LogInfo(state);
        _reportAt = Time.unscaledTime + 1;
    }

    private static void Report()
    {
        foreach (var value in Values) Plugin.Logger.LogInfo($"[diag] {value.Describe()}");
        var material = _tone?._material;
        if (material != null && material.HasProperty(Tonemapping.ToneParamsId))
            Plugin.Logger.LogInfo($"[diag] curve really used: {_tone._profile._tonemapType} {material.GetVector(Tonemapping.ToneParamsId).ToString("0.###")} {material.GetVector(Tonemapping.SecondaryToneParamsId).ToString("0.###")} {material.GetVector(Tonemapping.ShadowToneParamsId).ToString("0.###")}, {1f / Time.smoothDeltaTime:0} FPS");
    }

    private static void Try(string what, Action action)
    {
        if (Broken.Contains(what)) return;
        try { action(); }
        catch (Exception ex)
        {
            Broken.Add(what);  // the other effects keep working
            Plugin.Logger.LogError($"{what} doesn't work here and is skipped: {ex}");
        }
    }

    private static void PutBack()
    {
        foreach (var value in Values) Try(value.Name + " (putting back)", value.PutBack);
    }

    private static void Release()
    {
        foreach (var value in Values.Where(v => v.Overruled > 0)) Plugin.Logger.LogInfo($"[diag] {value.Name}: the game set its own value {value.Overruled} times");
        PutBack();
        // these belong to the game's files in memory and outlive the camera
        foreach (var (profile, type, second) in Profiles.Values)
            if (profile != null) (profile._tonemapType, profile._secondaryToneValues) = (type, second);
        Values.Clear();
        (_effects, _map, _nightVision, _tone) = (IntPtr.Zero, null, null, null);
    }

    private static CameraRenderer MainCamera()
    {
        var all = RenderStackInstance.IsInitialized ? RenderStackInstance.Instance?._renderers : null;
        for (var i = 0; all != null && i < all.Count; i++)
            if (all[i]?.CameraType?.name == "MainCamera") return all[i];
        return null;
    }

    private static void Find(CameraRenderer camera)
    {
        var list = camera._imageEffects._imageEffects;
        var found = new List<string>();
        for (var i = 0; list != null && i < list.Count; i++)
        {
            var fx = list[i];
            if (fx == null) continue;
            if (fx.TryCast<NightVision>() is { } night) _nightVision = night;
            else if (fx.TryCast<GradingPostFx>() is { } grading) Add(found, "color grading", () => Grading(grading));
            else if (fx.TryCast<Tonemapping>() is { } tone) Add(found, "contrast curve", () => Tone(tone));
            else if (fx.TryCast<Sharpen>() is { } sharpen) Add(found, "sharpness", () => Sharp(sharpen));
            else if (fx.TryCast<UltimateBloom>() is { } bloom) Add(found, "bloom", () => Glow(bloom));
            else if (fx.TryCast<Vignette>() is { } vignette) Add(found, "dark edges", () => Edges(vignette));
            else if (fx.TryCast<Vintage>() is { } vintage) Add(found, "color filter", () => Filter(vintage));
        }
        Plugin.Logger.LogInfo($"Effects found: {string.Join(", ", found)}");
    }

    private static void Add(List<string> found, string name, Action add) => Try(name, () => { add(); found.Add(name); });

    // The game's own PostFX menu works on this one too, so our sliders count from what is set there.
    private static void Grading(GradingPostFx fx)
    {
        var value = fx._value;
        Values.Add(new Held<GradingPostFxSettings>("color grading", () => value.Baseline, v => value.Baseline = v,
            (a, b) => a.Enabled == b.Enabled && Near(a.Brightness, b.Brightness) && Near(a.Saturation, b.Saturation) && Near(a.Clarity, b.Clarity) && Near(a.LumaSharpen, b.LumaSharpen),
            game =>
            {
                var (brightness, color, clarity, sharp) = (Plugin.Brightness.Value - 50, Plugin.Color.Value - 50, Plugin.Clarity.Value, Math.Max(0, Plugin.Sharpness.Value - 50));
                if (brightness == 0 && color == 0 && clarity == 0 && sharp == 0) return game;  // costs nothing when not needed
                var ours = game;
                if (!game.Enabled)
                {
                    // switched off in the game's menu: its numbers there must not suddenly count
                    (ours.Brightness, ours.Saturation, ours.Clarity, ours.LumaSharpen, ours.AdaptiveSharpen) = (0.5f, 0.5f, 0f, 0f, 0f);
                    (ours.Colourfulness, ours.FilterAmount, ours.ColorBlindAmount) = (0f, 0f, 0f);
                }
                ours.Enabled = true;
                ours.Brightness = Mathf.Clamp01(ours.Brightness + brightness / 100f);
                ours.Saturation = Mathf.Clamp01(ours.Saturation + color / 100f);
                ours.Clarity = Mathf.Clamp01(ours.Clarity + clarity / 100f);
                ours.LumaSharpen = Mathf.Clamp01(ours.LumaSharpen + sharp / 50f);
                return ours;
            }));
    }

    private static void Tone(Tonemapping fx)
    {
        _tone = fx;
        var profile = fx._profile;
        if (!Profiles.ContainsKey(profile.Pointer)) Profiles[profile.Pointer] = (profile, profile._tonemapType, profile._secondaryToneValues);
        var normal = Profiles[profile.Pointer];
        var map = Singleton<GameWorld>.Instance.LocationId;
        Values.Add(new Held<Vector3>("curve, main", () => fx.Values, v => fx.Values = v, Near, game => Curved() ? Main() : game));
        Values.Add(new Held<Vector3>("curve, second", () => profile._secondaryToneValues, v => profile._secondaryToneValues = v, Near,
            _ => Curved() ? MapCurves.For(map, Plugin.ToneCurve.Value).Second : normal.Second));
        Values.Add(new Held<TonemapType>("curve, kind", () => profile._tonemapType, v => profile._tonemapType = v, (a, b) => a == b,
            _ => Plugin.ToneCurve.Value switch { Curve.AmandsACES => TonemapType.ACES, Curve.AmandsFilmic => TonemapType.Filmic, _ => normal.Type }));

        bool Curved() => Plugin.ToneCurve.Value != Curve.Game;
        Vector3 Main()
        {
            var tone = MapCurves.For(map, Plugin.ToneCurve.Value).Tone;
            tone.y += Plugin.CurveBrightness.Value;
            return tone;
        }
    }

    // Below the middle this turns down the game's own sharpening. Above it, the grading adds some.
    private static void Sharp(Sharpen fx)
    {
        var value = fx._value;
        Values.Add(new Held<SharpenSettings>("sharpness", () => value.Baseline, v => value.Baseline = v,
            (a, b) => a.Enabled == b.Enabled && Near(a.Strength, b.Strength) && Near(a.Clamp, b.Clamp),
            game => { game.Strength *= Math.Min(1f, Plugin.Sharpness.Value / 50f); return game; }));
    }

    private static void Glow(UltimateBloom fx)
    {
        var value = fx._value;
        Values.Add(new Held<UltimateBloomSettings>("bloom", () => value.Baseline, v => value.Baseline = v,
            (a, b) => a.Enabled == b.Enabled && Near(a.Intensity, b.Intensity),
            game => { game.Intensity *= Plugin.Bloom.Value / 50f; return game; }));
    }

    private static void Edges(Vignette fx)
    {
        var value = fx._value;
        Values.Add(new Held<VignetteSettings>("dark edges", () => value.Baseline, v => value.Baseline = v,
            (a, b) => a.Enabled == b.Enabled && Near(a.Intensity, b.Intensity),
            game => { game.Intensity *= Plugin.DarkEdges.Value / 50f; return game; }));
    }

    private static void Filter(Vintage fx) =>
        Values.Add(new Held<bool>("color filter", () => fx.IsEnabled, v => fx.IsEnabled = v, (a, b) => a == b, game => game && Plugin.GameFilter.Value));

    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.0005f;

    private static bool Near(Vector3 a, Vector3 b) => Near(a.x, b.x) && Near(a.y, b.y) && Near(a.z, b.z);
}
