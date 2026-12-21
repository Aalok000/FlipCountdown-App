# FlipCountdown

FlipCountdown is a Windows 11 desktop-wallpaper countdown built with .NET 8 WinForms and Microsoft Edge WebView2. Its HTML, CSS, JavaScript, and Oswald font are bundled as embedded app resources. A small runtime copy in `%AppData%\FlipCountdown\wwwroot` lets WebView2 load the page and local wallpaper files through its virtual-host mapping.

The app places one borderless WebView2 surface per selected display in the Windows desktop `WorkerW` layer, behind the desktop icons. Its tray menu provides **Settings**, **Pause/Resume**, **Start with Windows**, and **Quit**. Settings and timer records live in `%AppData%\FlipCountdown\settings.json`. Chosen media is copied to `%AppData%\FlipCountdown\Wallpapers`.

## Separate app repository

This repository contains the Windows app source. Download the ready-to-run single-file installer from [GitHub Releases](https://github.com/Aalok000/FlipCountdown-App/releases/latest). The large executable is kept as a release asset rather than stored in Git history.

## Windows source package

The [FlipCountdown 1.0.37 source package](FlipCountdown-1.0.37-source.zip) includes the .NET 8 Windows app, bundled page assets, the 07 executable icon, third-party notices, and isolated regression tests. It includes the first-frame wallpaper gate, aspect-correct preview, WebView2 teardown guard, blur-update optimization, and desktop attachment recovery.

## Requirements

- Windows 11 x64
- .NET 8 SDK to build from source
- Microsoft Edge WebView2 Runtime to run the app. Windows 11 commonly has it already. Install the Evergreen Runtime from [Microsoft](https://developer.microsoft.com/microsoft-edge/webview2/) if WebView2 initialization reports that it is missing.

## Build and run

From this directory, restore and run the project with:

```powershell
dotnet restore .\FlipCountdown.csproj
dotnet run --project .\FlipCountdown.csproj
```

Publish a self-contained single-file executable with:

```powershell
dotnet publish .\FlipCountdown.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
```

The executable is `publish\FlipCountdown.exe`. Download builds from the GitHub Releases page for this app repository. It still uses the separately installed WebView2 Runtime. The app stores its JSON preferences and chosen wallpapers in the current Windows user's AppData folder.
If startup fails, the app shows an error dialog and appends details to `%AppData%\FlipCountdown\startup-error.log`.
On first launch, the Settings window opens automatically. It includes timer title and target controls, a wallpaper image/video picker, appearance options, and a live preview. Later, open Settings from the tray icon.

## Timer and wallpaper

Create multiple named timers with a local target date and time. The display shows calendar **months, days, hours, minutes, and seconds**. Invalid local times inside a spring clock jump move forward to the next valid minute. If a fall clock change makes a local time occur twice, the earlier occurrence is selected. Expired targets remain at zero and show their configured completion message.

The wallpaper chooser accepts JPG, PNG, and MP4. Fill, Fit, Stretch, and Center are available, along with image shade, blur, brightness, seven timer positions, and 50–100% timer scale. In the live preview, use the **Horizontal** and **Vertical** sliders to reframe the wallpaper and **Zoom** to enlarge it. **Center / reset** restores the centered 100% framing. These choices are saved and used on the desktop wallpaper. The four built-in themes are Classic Dark, Neon Green, Minimal Light, and Glass. **Export wallpaper as image** captures the current PNG frame.

The countdown is recomputed from UTC on each one-second app tick. That keeps it correct after the PC resumes from sleep. WebView2 rendering and video playback are suppressed for a detected borderless full-screen foreground app, then refreshed when the desktop is visible again. Only changed timer digits animate. With flip mode off, changed digits update immediately.

## Add a theme

1. Add its display name to the theme list in `SettingsForm.BuildAppearancePage` and the allowed theme list in `SettingsStore.Normalize`.
2. Add the default card, digit, and glow colours in `SettingsForm.ApplyThemeDefaults`.
3. Add a matching `.theme-your-name` rule in `Assets/index.html`. The CSS class uses the lowercase theme name with spaces replaced by hyphens. Set `--card-color`, `--digit-color`, and `--glow`, then add any label or glass effects for that theme.

The bundled Oswald variable font is from Google Fonts and is licensed under the [SIL Open Font License 1.1](https://github.com/google/fonts/blob/main/ofl/oswald/OFL.txt). Its complete license text is included at `Assets/OFL.txt`. Font attribution is to the Oswald Project Authors.

The app references Microsoft's `Microsoft.Web.WebView2` NuGet package version `1.0.3912.50`. Its license and notice are included under `ThirdParty`.

## Likely edge cases

| Area | Handling |
| --- | --- |
| Daylight-saving transitions | A nonexistent target time moves forward minute by minute to the next valid local time. An ambiguous target chooses the earlier of the two corresponding UTC instants. Calendar months and days use local calendar boundaries, while the remaining hours use elapsed UTC time. |
| Sleep and wake | The app does not count down by subtracting ticks. It recalculates from the UTC clock every second, so the first tick after wake reflects the actual remaining time and can complete immediately if the target passed during sleep. |
| Multiple monitors and Explorer changes | Each selected display gets a host sized to its monitor bounds. Display changes rebuild hosts, and the app periodically reattaches them to the desktop layer after Explorer restarts. Windows shell and driver changes can still alter the `WorkerW` hierarchy. If the wallpaper surface is missing, restart FlipCountdown or Explorer. |

## Project layout

- `Program.cs` starts the single-instance WinForms app.
- `Core` contains settings persistence, theme/timer models, embedded assets, startup registration, and calendar countdown calculation.
- `Interop/DesktopShell.cs` places and sizes wallpaper hosts in the desktop layer and detects fullscreen windows.
- `UI` contains the tray application context, settings/preview window, WebView2 page control, and per-monitor wallpaper forms.
- `Assets/index.html` contains the timer page and flip-card animation. `Assets/Oswald[wght].ttf` and `Assets/OFL.txt` contain the bundled font and license.


