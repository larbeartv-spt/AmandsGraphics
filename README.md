# Amands Graphics: unofficial SPT 5.0 port

> ✅ **There is an official SPT 5.0 version now:** [Amands Graphics 2.0.0](https://github.com/ArchangelWTF/AmandsGraphics/releases/tag/v2.0.0) by ArchangelWTF, who keeps the mod going, released on 25 December 2026. Please use that one. This port stays here for anyone who still needs it.

An unofficial port of **[Amands Graphics](https://github.com/Amands2Mello/AmandsGraphics)** by **Amands2Mello**. All credit for the idea and design goes to them. They did not make or check this port, so please don't ask them for support. If they release their own 5.0 version, use that instead.

> **SPT 5.0.0** (EFT 1.3.5.1.48982). Back up your profile (`SPT_Runtime\user\profiles`) before installing.

## What it does

Lets you change how the game looks: brightness, color, clarity, sharpness, bloom, dark edges and contrast.

- **Insert** switches between the game's picture and yours.
- **Shift + Insert** goes through the presets: Natural, Clear, Vivid and Classic.
- Every slider is in F12. Moving one switches you to Custom.

This port is based on version 1.8.0, which [ArchangelWTF](https://github.com/ArchangelWTF/AmandsGraphics) kept going for SPT 4.1.

## Different from the original

- SPT 5.0 draws its picture in a new way, so the code is a rewrite. Amands' contrast curves for each map are kept, in the Classic preset.
- The presets and simple sliders are new.
- Not in this port: all blur effects (scope, weapon, surroundings, menus, motion), ambient occlusion (HBAO), hit and painkiller effects, and the separate settings for lighting, fog, sky, night vision and flashlights.
- While night vision is on, you get the game's own picture. You can change that in F12.

Hazeofdream has made [a separate 5.0 port](https://github.com/Hazeofdream/AmandsGraphics/releases). I have not tried it. Use only one of the two.

## Install

Close the game, then extract the zip from Releases into your SPT folder (the one with `EscapeFromTarkov.exe`). To remove it, delete the same files.

## Testing and help

I played one full raid with it on SPT 5.0.0 (Lighthouse) and used every preset without problems. Only the log messages changed since then. **Night vision has not been tried yet**, and neither have the other maps.

The code was written by Claude, Anthropic's AI model, at my direction. Report bugs under Issues with your `BepInEx\LogOutput.log`, and check it for your Windows username first.

## Build

Needs the .NET 10 SDK and an SPT 5.0 install that has been started once.

```
dotnet build -c Release -p:SPTPath="C:\SPT"
```

## License

MIT, the same as the original. See `LICENSE`.
