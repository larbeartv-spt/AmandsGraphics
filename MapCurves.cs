using UnityEngine;

namespace AmandsGraphics;

/// <summary>Amands' own numbers for each map, from version 1.8.0 of the original.</summary>
internal static class MapCurves
{
    /// <summary>The two sets of numbers the contrast curve takes. An unknown map gets the ones most maps share.</summary>
    internal static (Vector3 Tone, Vector3 Second) For(string map, Curve curve)
    {
        map = (map ?? "").ToLowerInvariant();
        if (curve == Curve.AmandsACES)
            return map switch
            {
                "sandbox" or "sandbox_high" or "tarkovstreets" => (new(25f, 0.2f, 25f), new(0f, 1.1f, 0f)),
                "laboratory" => (new(20f, 0.4f, 20f), new(0f, 1f, 0f)),
                "factory4_day" or "factory4_night" => (new(25f, 0.6f, 25f), new(0f, 1f, 0f)),
                "interchange" => (new(20f, 0.2f, 18f), new(0f, 1f, 0f)),
                "rezervbase" => (new(20f, 0.2f, 20f), new(0f, 0.85f, 0f)),
                "hideout" => (new(8f, -0.1f, 8f), new(0f, 0.85f, 0f)),
                _ => (new(20f, 0.2f, 20f), new(0f, 1f, 0f)),
            };
        return map switch
        {
            "laboratory" => (new(8f, 2f, 1.75f), new(0f, 0.4f, 0f)),
            "factory4_day" => (new(5f, 2f, 1.75f), new(0f, 0.3f, 0f)),
            "factory4_night" => (new(5f, 2f, 1.75f), new(0f, 0.26f, 0f)),
            "hideout" => (new(4f, 2.1f, 1.75f), new(0f, 0.65f, 0f)),
            _ => (new(10f, 2f, 1.75f), new(0f, 0.4f, 0f)),
        };
    }
}
