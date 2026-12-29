# Dimmer

Tray app that gives every screen a brightness slider, including screens that have no brightness control.

Run `dist/Dimmer-Setup.exe` from File Explorer to install it. To update, run a newer setup; it keeps your settings.
To remove it, use Windows Settings > Apps.

- The window has a slider per screen and the settings. Closing it leaves Dimmer in the tray, unless you turn that off.
- Click the tray icon for just the sliders. Right-click it to open the window or exit.
- **Ctrl+Alt+Page Up / Page Down** changes the screen the mouse is on.

It needs the .NET 10 Desktop Runtime. Settings are in `%APPDATA%\Dimmer\settings.json`.

## How each screen is dimmed

| Screen | Method |
| --- | --- |
| Laptop panel | Its backlight, through Windows (WMI) |
| Monitor that takes commands | Its backlight, over the video cable (DDC/CI) |
| Anything else, such as USB display adapters | A black, click-through overlay |

The overlay can't lower the backlight, so blacks stay as grey as before. It also darkens screenshots of that screen, doesn't cover
exclusive-fullscreen games, and never goes past 90% so the screen stays readable. The curve is in `src/Curve.cs`.

## Build and test

    dotnet publish src -c Release -o src/bin/setup
    copy src\bin\setup\Dimmer.exe dist\Dimmer-Setup.exe
    dotnet run --project tests                # logic
    dotnet run --project tests -- screens     # list the connected screens
    dotnet run --project tests -- hardware    # also nudge each backlight and put it back

The app and its setup are the same exe: it opens the installer when its file name contains `Setup`.

To try installing without touching the real app, set `DIMMER_TEST` to an empty folder first. Everything then goes into that
folder, and the registry entries are called `Dimmer.Test`.
