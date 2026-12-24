using System;
using RenderStackStructure.ImageEffects.GradingPostFxStructure;
using RenderStackStructure.ImageEffects.SharpenStructure;
using RenderStackStructure.ImageEffects.UltimateBloomStructure;
using RenderStackStructure.ImageEffects.VignetteStructure;

namespace AmandsGraphics;

/// <summary>
/// A value of the game that we change and can put back. It remembers what the game had, and notices when the game
/// sets a new value itself, so a change is always worked out from the game's own number and never from ours.
/// </summary>
internal sealed class Held<T>(string name, Func<T> read, Action<T> write, Func<T, T, bool> same, Func<T, T> change) : IHeld
{
    private T _game, _ours;
    private bool _holding;

    public string Name => name;

    public int Overruled { get; private set; }

    public void Apply(bool settingsChanged)
    {
        var now = read();
        if (_holding && same(now, _ours) && !settingsChanged) return;
        if (_holding && !same(now, _ours)) Overruled++;
        if (!_holding || !same(now, _ours)) _game = now;
        var wanted = change(_game);
        if (!same(now, wanted)) write(wanted);
        _ours = read();  // the game may have limited it
        _holding = true;
    }

    public void PutBack()
    {
        if (!_holding) return;
        _holding = false;
        if (same(read(), _ours) && !same(_game, _ours)) write(_game);
    }

    // the game's own settings types only print their type name
    private static string Numbers(T value) => value switch
    {
        GradingPostFxSettings g => $"{g.Enabled}, brightness {g.Brightness:0.00}, color {g.Saturation:0.00}, clarity {g.Clarity:0.00}, sharpen {g.LumaSharpen:0.00}",
        SharpenSettings s => $"{s.Enabled}, {s.Strength:0.00}",
        UltimateBloomSettings b => $"{b.Enabled}, {b.Intensity:0.000}",
        VignetteSettings v => $"{v.Enabled}, {v.Intensity:0.00}",
        _ => value.ToString(),
    };

    public string Describe() => $"{name}: game {Numbers(_game)}, ours {Numbers(_ours)}";
}

internal interface IHeld
{
    string Name { get; }
    int Overruled { get; }  // how often the game replaced our value; many times means the picture may flicker
    void Apply(bool settingsChanged);
    void PutBack();
    string Describe();
}
