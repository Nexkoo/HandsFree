# HandsFree 1.1.0

[Documentation française](README.fr.md) · Windows 11 x64 · MIT · Nexko

HandsFree turns speech into text at the cursor. It is an independent Windows application inspired by [Handy](https://handy.computer/). Speech processing runs on the PC with [whisper.cpp](https://github.com/ggml-org/whisper.cpp) via [Whisper.net](https://github.com/sandrohanea/whisper.net).

## Install and dictate

1. Run `dist/HandsFree-1.1.0-x64-setup.exe`. The local build is unsigned. It includes .NET, Silero VAD and multilingual Whisper Tiny. No account or network is needed for dictation.
2. Open HandsFree from Start. Select the language and microphone, then run or skip the hardware test. Upgrades keep your preferences and may repeat the benchmark. They use a bundled speech sample, without listening to the microphone.
3. Focus an editable field in a regular desktop app. Hold **Ctrl + Alt + Space**, speak, then release all keys. Keep the same field focused. **Esc** cancels while recording or processing.
4. In Settings choose English, French or automatic speech recognition. Toggle mode uses the shortcut once to start and once to stop. Enter a shortcut such as `Ctrl+Shift+F9` and select **Set shortcut**.
5. Closing the window keeps the app in the system tray. Quit there before upgrading or uninstalling from Windows Settings → Apps → Installed apps.

## Model selection

| Profile | Multilingual model | Approximate size |
| --- | --- | ---: |
| Fast | Tiny, bundled | 75 MiB |
| Balanced | Small | 466 MiB |
| Ultra | Large V3 | 2.9 GiB |
| Turbo | Large V3 Turbo | 1.5 GiB |

This local delivery includes Small and Large V3 under `dist/models`. Import the matching binary from the Models screen. Import creates a per-user copy. The build script only bundles Tiny.

Models can be downloaded on demand or imported as the matching [GGML binary](https://huggingface.co/ggerganov/whisper.cpp/tree/main). Downloads can resume when supported by the server. SHA-256 verification precedes activation. Tiny remains available as a fallback. The recommendation considers logical processors, RAM, reported graphics memory and the measured Vulkan result. The benchmark compares the CPU with every adapter visible to Vulkan. It times a second pass after warm-up and reports resident memory plus dedicated GPU process memory when Windows counters are available. First use can take longer. The model stays loaded for five minutes by default.

## Data and limitations

Audio stays in memory. The app does not send audio or text to a service. The optional history stores the latest 100 entries as plain text in `%LOCALAPPDATA%\HandsFree\history.json`. Turning history off stops new entries. Use Clear history to remove existing entries. This folder also holds config.json and downloaded models. Uninstall offers independent removal choices.

Dictation stops after one hour. Audio takes about 110 MiB per hour in RAM. Segments split near pauses after two minutes or at 150 seconds, which can cut through a word. A different foreground window blocks insertion and leaves the text in HandsFree for manual recovery. Native fields with separate Windows handles are checked too. Browser fields can share a handle. Recovered text remains in memory until dismissed or the app exits. Apps running as administrator or using custom editors may refuse simulated typing. Optional Ctrl+V mode temporarily uses the system clipboard. Other clipboard tools can observe it and complex clipboard formats may not restore. Avoid dictating secrets. Text sent to another application is subject to that application's data policies.

## Version 1.1.0

Quit the previous version from the tray and run the new installer directly. Settings include system, light and dark themes, optional start and stop sounds and three overlay positions. The overlay displays live audio levels, elapsed time and a cancel button. Windows animation preferences are respected. Microphone names are tracked across device changes. Identically named devices may be indistinguishable.

Automatic memory mode preloads the current model and unloads it after five idle minutes. Select unload after use for lower idle memory. Use **Test CPU and GPU** to refresh the hardware comparison.

## Build and test

On Windows x64 install .NET 10 SDK and Visual Studio 2022 Build Tools with the x64 C++ runtime redistributable files. From the repository root in PowerShell run

```powershell
.\build.ps1
.\smoke.ps1
```

The build downloads pinned assets, restores locked NuGet packages, publishes a self-contained executable, runs CPU recognition and a silence check, then builds NSIS. The smoke test needs a clean Windows account without HandsFree installed. It exercises setup, reinstall, CPU transcription, WPF screens in both languages, hotkey registration and uninstall. It temporarily creates a Start menu shortcut and a Windows uninstall entry.

For interactive verification, run `.cache\release\HandsFree.exe --test-insertion` on an unlocked desktop, focusing the test field. Run `.cache\release\HandsFree.exe --test gpu` to check Vulkan. Pipe output to `Out-Host` in PowerShell to wait for this GUI executable. Test real dictation separately with Notepad and a microphone.

## Architecture

- **MainWindow.cs** builds the bilingual WPF interface and tray controls.
- **Presentation.cs** and **Buttons.xaml** define the dashboard, setup, styles and overlay.
- **Capture.cs** meters and splits microphone audio in memory.
- **Dictation.cs** handles global hotkey events, NAudio PCM capture at 16 kHz, cancellation, model selection and CPU fallback.
- **Engine.cs** isolates native inference in a child process. Anonymous pipes carry PCM and results. Silero trims leading and trailing silence before Whisper.
- **Desktop.cs** registers Windows hotkeys and inserts Unicode or pastes into the target window.
- **Models.cs** manages hardware estimates, configuration, downloads and integrity checks.
- **setup.nsi** installs per user and removes only packaged files by manifest.

See [third-party notices](THIRD-PARTY.md) and [license](LICENSE). Keep model files, private recordings, signing material and build outputs outside Git.
