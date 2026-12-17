# HandsFree 1.8.2

[Documentation française](README.fr.md) · Windows 11 x64 · MIT · Nexko

HandsFree turns speech into text at the cursor. It is an independent Windows application inspired by [Handy](https://handy.computer/). It dictates in about a hundred languages with 75 downloadable models. Speech processing runs on the PC with [transcribe.cpp](https://github.com/handy-computer/transcribe.cpp), on CPU or any Vulkan graphics card.

Developer documentation in French includes the [handoff](docs/HANDOFF.md), [architecture](docs/ARCHITECTURE.md), [roadmap](docs/ROADMAP.md) and [changelog](CHANGELOG.md).

## Install and dictate

**[Download HandsFree for Windows 11](https://github.com/Nexkoo/HandsFree/releases/latest/download/HandsFree-Setup.exe)**

> **Smart App Control.** HandsFree is not signed yet. If this Windows 11 protection is on, it can block the installer or the app, and Windows offers no exception for a single app. To check, open Windows Security → App & browser control → Smart App Control. Turning it off lowers the protection of the whole PC, so we do not recommend doing it just for HandsFree.

1. Run `HandsFree-Setup.exe`, then select **Install**. The file is unsigned, so Windows may show a warning first. The logo is drawn while the files are copied, then HandsFree opens. It includes .NET, Silero VAD and multilingual Whisper Tiny. No account or network is needed for dictation.
2. Follow the four steps. **Microphone**: speak, the line follows your voice live and nothing is recorded. **Model**: the suggested model downloads in the background; a lighter one and a start with **No download** are also offered. **First dictation**: press the shortcut, speak, press again: the text is transcribed on the PC and appears in the window. Like Handy, this step waits for the chosen model to finish downloading, with its progress at the bottom of the window. With **No download**, Whisper Tiny is used. **End**: start with Windows and updates. The downloaded model then takes over. Upgrades keep your preferences and skip these steps.
3. Focus an editable field in a regular desktop app. Press **Ctrl + Space**, speak, then press it again. Keep the same field focused. **Esc** cancels while recording or processing.
4. Use Settings to choose the spoken language among those the active model knows, or automatic detection. Toggle, the default, uses the shortcut once to start and once to stop. Hold listens while the keys are down. Auto mode combines both: a press longer than 0.4 seconds ends on release, a short tap waits for the next one. To change the shortcut, click the field, press the keys and select **Set**. Ctrl, Alt or Windows is required, except for F1 to F24.
5. Closing the window keeps the app in the system tray. Right-click the icon to copy the last dictation, change the model or microphone, or check for updates. The last dictation stays in memory only, until the next one. To uninstall, use Windows Settings → Apps → Installed apps: HandsFree closes by itself.

## Settings added in 1.3.1

- **Send automatically** presses Enter or Ctrl+Enter after the text is written. The message is sent without review. Off by default.
- **Add a trailing space** helps with consecutive dictations. It is ignored when sending automatically.
- **Keep the text in the clipboard** replaces its content with the last dictation, excluded from Windows clipboard history.
- **Mute the PC while recording** restores the sound at the end, unless it was already muted. If HandsFree is killed during a dictation, unmute in Windows.
- **Hidden overlay**, model unloading after 5 minutes, 15 minutes or 1 hour, hidden start and optional tray icon. Without the icon, launch HandsFree again from Start to reopen its window.

## Real-time transcription (1.3.0)

Enable **Settings → Transcription → Transcribe while I speak**. It is off by default. Dictation is split at pauses and processed as you speak, so only the end remains after release. Dictations shorter than about 8 seconds still need one full pass.

**Show the text in the overlay** displays the text while you speak. White text is already transcribed, gray text may still change. Dictionary corrections apply to the final text only. While this is on, Windows hides the overlay from screenshots and screen sharing. Slow engines skip the gray draft and show text block by block.

The field receives the text once, at the end. If the engine fails during the recording, the remaining audio is processed after release. With automatic language in Whisper, the language found in the first pass is kept for the whole dictation. The option uses more CPU or GPU power, especially with the text display.

Models marked **continuous text** write without splitting, about every 250 ms. They keep the whole dictation in memory and start over from the beginning if they fail. The dictionary applies to their final text only.

## Version 1.2.0

**Dictionary** only needs the expected word or name, such as `MC Mindlab`. HandsFree finds it by sound, including acronyms spelled in French or English, and gives the list to Whisper, Parakeet, Qwen3-ASR, Granite and Fun-ASR before they listen. Words of three sounds or fewer must be recognized exactly. A short name can replace a near homophone, so check it with a short dictation. Fill in **Heard as** for an exact replacement, which takes priority. The longest matching phrase wins, ignoring case. Personal entries override matching technical vocabulary. Three independent opt-in switches restore technical terms, remove fillers and adjust French punctuation spacing. They apply across languages after recognition, before insertion and history. Rules are stored in plain text in the local config.json file.

**Compare the installed models**, in **Models**, runs each installed model on CPU and on the selected Vulkan GPU, with raw transcripts. Models that do not know English need your own WAV file. Use the included English sample or import 1–30 seconds of mono PCM WAV at 16 kHz, 16 bits. Optionally enter the expected transcript. Timings are the median of three warm runs, excluding model load. Word error rate divides substitutions, insertions and deletions by reference word count, ignoring case and punctuation. It may exceed 100%. A dash means no reference. Results are discarded when navigating away. Set `$env:HF_COMPARE_TEST='1'` before building to exercise the comparator on installed models.

## Model selection

**Models** lists 75 models from the [Handy](https://github.com/cjpais/Handy) catalog, 31 of them featured, plus the bundled Whisper Tiny. Search for a name or a language, or filter by language to sort by word error rate. Error rates and speeds are published by the Handy project, not measured on your PC.

| Need | Suggested model | Size |
| --- | --- | ---: |
| English, French and 12 other languages with a graphics card | Cohere Transcribe 2 | 2.2 GiB |
| The same languages on any PC | Cohere Transcribe 2 Nano | 503 MiB |
| 25 European languages | Parakeet Ultra | 706 MiB |
| Continuous English | Parakeet Unified English | 697 MiB |
| Chinese, Cantonese, Asian languages | Qwen3-ASR | 0.8 or 2 GiB |
| Russian | GigaAM v3 E2E-RNN-T | 261 MiB |
| Less common languages | Whisper Large v3 or Turbo | 1.6 or 0.8 GiB |

**Install** fetches one file from Hugging Face, checks its SHA-256 and activates the model, unless you chose another one meanwhile. Dictation stays available. A strip at the bottom of the window shows the progress and remaining time. **Pause** keeps the received part and the place in the queue, **Cancel** deletes it. Lost connections retry by themselves, and **Resume** continues after a restart. **Import** accepts the same GGUF file. Voxtral models need a powerful graphics card with about 5 GiB of free memory.

Models that cannot detect the language, such as Canary, use a quick pass of Whisper Tiny in automatic mode. Choosing the language avoids that step and its mistakes. If the active model does not know the chosen language, HandsFree says so and switches to automatic.

Whisper and Parakeet Ultra files from earlier versions keep working with their original engine and are marked "old engine". Their catalog versions are usually faster, and Parakeet Ultra then uses the graphics card.

Models whose license forbids commercial use are excluded. The Moonshine Community license limits commercial use of the non-English Moonshine models, and MedASR follows Google's Health AI terms. Check the link of each model. Voxtral Small 24B is excluded because it exceeds 25 GiB.

The benchmark compares the CPU with every Vulkan adapter on the active model and reports memory. After the first launch or a model change, it runs once the window is closed to the notification area, so it never blocks the window. The first load on a graphics card can take about ten seconds while the driver prepares. The recommendation considers the language, RAM, graphics memory and published measurements.

## Data and limitations

Audio stays in memory. The app does not send audio or text to a service. The optional history stores the latest 100 entries as plain text in `%LOCALAPPDATA%\HandsFree\history.json`. Turning history off stops new entries. Use **Clear all** to remove existing entries. This folder also holds config.json and downloaded models. Uninstalling keeps all of it, unless you choose to delete the models, or the settings, dictionary and history.

Dictation stops after one hour. Audio takes about 110 MiB per hour in RAM. Without the real-time option, segments split at a pause after two minutes, at 150 seconds at the latest. With it, segments last 8 to 28 seconds. Without a pause the cut happens at the quietest point and can affect a word. A different foreground window blocks insertion and leaves the text in HandsFree for manual recovery. Native fields with separate Windows handles are checked too. Browser fields can share a handle. Recovered text remains in memory until dismissed or the app exits. Apps running as administrator or using custom editors may refuse simulated typing. **Settings → Text entry** offers three modes. **Progressive** aims for a maximum time, 0.4 seconds by default and adjustable from 0.1 to 3 seconds: short text is typed, long text is typed at first and then pasted. Esc stops the writing. **Instant paste** pastes everything. **Typing only** never uses the clipboard, and its duration depends on length and on the app. Pasting temporarily uses the system clipboard. Choose Typing only for apps that do not accept Ctrl+V, such as some terminals. Other clipboard tools can observe it and complex clipboard formats may not restore. Avoid dictating secrets. Text sent to another application is subject to that application's data policies.

## Version 1.1.0

From 1.7.0, HandsFree asks GitHub for a new version at startup and once a day, downloads it and checks its SHA-256. Nothing about you or your dictations is sent. GitHub counts the downloads of each file, without any identifier added by HandsFree. **Install** replaces the files and opens the app again. Turn the automatic check off in **Settings → Application**. To upgrade from an older version, run the new installer directly. Settings include system, light and dark themes, optional start and stop sounds and three overlay positions. The overlay displays live audio levels, elapsed time and a cancel button. Windows animation preferences are respected. Microphone names are tracked across device changes. Identically named devices may be indistinguishable.

Automatic memory mode preloads the current model and unloads it after five idle minutes. Select unload after use for lower idle memory. Use **Measure** on the home page to refresh the hardware comparison.

## Build and test

On Windows x64 install .NET 10 SDK and Visual Studio 2022 Build Tools with the x64 C++ runtime redistributable files. From the repository root in PowerShell run

```powershell
.\build.ps1
.\scripts\smoke.ps1
```

The build downloads pinned assets, restores locked NuGet packages, publishes a self-contained executable, runs CPU recognition and a silence check, then builds NSIS. The smoke test needs a clean Windows account without HandsFree installed. It exercises setup, reinstall, CPU transcription, WPF screens in both languages, hotkey registration and uninstall. It temporarily creates a Start menu shortcut and a Windows uninstall entry.

For interactive verification, run `.cache\release\HandsFree.exe --test-insertion` on an unlocked desktop, focusing the test field. Run `.cache\release\HandsFree.exe --test gpu` to check Vulkan. Pipe output to `Out-Host` in PowerShell to wait for this GUI executable. Test real dictation separately with Notepad and a microphone.

## Architecture

- **MainWindow.cs** builds the bilingual WPF interface. **TrayMenu.cs** builds the tray menu.
- **Updates.cs** finds, checks and installs new versions from GitHub releases.
- **Presentation.cs** and **Buttons.xaml** define the home page, setup, styles and overlay. **Theme.cs** holds colors, fonts, the title bar and shared page elements. **Logo.cs** draws the logo.
- **Capture.cs** meters and splits microphone audio in memory.
- **Live.cs** transcribes segments one at a time during or after the recording. **LiveBench.cs** holds its checks and the real-time replay benchmark.
- **Dictation.cs** handles global hotkey events, NAudio PCM capture at 16 kHz, cancellation, model selection and CPU fallback.
- **Transcribe.cs** binds transcribe.cpp, which runs every catalog model. **Catalog.json** lists them and **Languages.cs** unifies language codes.
- **Downloads.cs** runs the background download queue, with pause, resume and retries.
- **ModelsPage.cs** searches and filters the catalog.
- **Parakeet.cs** keeps the ONNX model of earlier versions working with Sherpa-ONNX. When the distribution folder contains the model, the build tests import, speech, silence and long audio.
- **Engine.cs** isolates native inference in a child process. Anonymous pipes carry PCM and results. Silero trims leading and trailing silence before recognition.
- **Desktop.cs** registers Windows hotkeys and inserts Unicode or pastes into the target window.
- **Models.cs** manages hardware estimates, configuration, downloads and integrity checks.
- **installer/setup.nsi** installs per user and removes only packaged files by manifest.

See [third-party notices](licenses/THIRD-PARTY.md) and [license](LICENSE). Keep model files, private recordings, signing material and build outputs outside Git.

## Code signing policy

The GitHub releases are not signed yet. HandsFree Voice, the Microsoft Store version published by MCMinelab, is signed by Microsoft. HandsFree is preparing its application to the SignPath Foundation program for open source projects. Once accepted: free code signing provided by [SignPath.io](https://signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Nexko](https://github.com/Nexkoo)
- Approvers: [Nexko](https://github.com/Nexkoo)

### Privacy policy

HandsFree has no account, no telemetry and no server of its own. Your voice, your dictations and your settings are never sent anywhere. The application connects to the internet in two cases only:

- **Updates.** It asks [GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) for a new version at startup and once a day, and downloads it. This is on by default. The last step of the first launch and **Settings → Application** turn it off. HandsFree Voice never does this: the Microsoft Store updates it.
- **Models.** It downloads a model from [Hugging Face](https://huggingface.co/privacy) when you ask for it.

Like any website, these services receive your IP address. HandsFree adds no identifier to the requests.
