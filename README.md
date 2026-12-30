<h1 align="center"><img src="docs/img/social.png" alt="Dimmer: brightness for every screen, even the ones without it"></h1>

<p align="center">
<a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/NotKazuma/Dimmer?label=download&color=ee7a1a&labelColor=26292b" alt="Latest release"></a>
<a href="../../actions/workflows/build.yml"><img src="https://img.shields.io/github/actions/workflow/status/NotKazuma/Dimmer/build.yml?branch=main&label=build&labelColor=26292b" alt="Build status"></a>
<img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-d9dedf?labelColor=26292b" alt="Windows 10 or 11, x64">
<a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-d9dedf?labelColor=26292b" alt="MIT license"></a>
</p>

Some monitors ignore every brightness command, especially cheap ones and anything on a USB display adapter. Dimmer gives them a
slider anyway. Screens that do have a real brightness control get that instead, all in one small Windows app.

![The Dimmer window, with sliders for a laptop, an HDMI and a USB screen next to three settings](docs/img/window.png)

## Using it

<img src="docs/img/popup.png" width="300" align="right" alt="The tray popup with one slider per screen">

- **Click the tray icon** for the sliders. Drag one, scroll over it, or use the arrow keys.
- **Press Ctrl+Alt+Page Up / Page Down** in any app to change the screen your mouse is on.
- **Open the window** for the settings: start with Windows, stay in the tray, and the shortcut keys.

Plug in or unplug a screen and the sliders follow. Dimmer remembers the level of each screen it dims by software.

It uses next to no processor time while it sits in the tray.

<br clear="right">

## How each screen is dimmed

Dimmer picks the best method a screen accepts. The word under each slider tells you which one it got.

| Screen | Slider says | What moves |
|---|---|---|
| Laptop panel | Backlight | The real backlight, through Windows |
| Monitor that takes commands (DDC/CI) | Backlight | The real backlight, over the video cable |
| Anything else, such as USB display adapters | Software | A black, see-through layer that clicks pass straight through |

**Why 50 looks like 50 on both.** Halving a pixel's value doesn't halve its light: on a typical monitor only about 22% is left. Dimmer
corrects for that, so a software-dimmed screen at 50 gives off about half its light, much like a backlight at 50.

## Install

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64), if you don't have it.
2. Download `Dimmer-Setup.exe` from the [latest release](../../releases/latest) and run it. It doesn't need administrator rights.

Windows SmartScreen may warn you, because the setup isn't signed. Choose *More info*, then *Run anyway*, or
[build it yourself](#build-from-source). Each release is built by GitHub from the code here, and lists a SHA-256 checksum.

To update, run a newer setup. To remove it, use *Windows Settings > Apps*. Dimmer never goes online.

## Known limits

Software dimming darkens the picture, not the lamp behind it. On those screens:

- Black still looks as grey as before, and you don't save any power.
- Screenshots come out darker too.
- Games in exclusive fullscreen aren't dimmed. Borderless window mode should work.
- The Start menu and a few other parts of Windows can appear above the dimming.
- It stops at 90% dark, so you can't lose the screen.

Real backlight control has been tested on an HDMI monitor. The laptop panel hasn't been tried on real hardware yet, so
[tell me](../../issues) if it does or doesn't work on yours.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet publish src -c Release -o publish
Rename-Item publish\Dimmer.exe Dimmer-Setup.exe
```

The app and its setup are the same file: it opens the installer when its name contains `Setup`.

```powershell
dotnet run --project tests                # check the logic
dotnet run --project tests -- screens     # list your screens and how each is dimmed
dotnet run --project tests -- hardware    # also nudge each backlight and put it back
```

To try the installer without touching your real copy, set `DIMMER_TEST` to an empty folder first. All files go there, and the registry
entries are named `Dimmer.Test`.

## License

[MIT](LICENSE)
