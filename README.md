# RunBar

RunBar is a small Windows command palette for opening apps without reaching for the Start menu. Press **Ctrl+]**, type an app name, and hit **Enter**.

![RunBar command palette showing a Hermes suggestion, recent commands, and quick access](docs/runbar.png)

*The preview shows demo entries, not a real command history.*

## Get started

1. Download the ZIP from [Releases](https://github.com/davins526/runbar/releases), then extract the whole folder.
2. Open **RunBar.exe**. It runs in the notification area without administrator rights.
3. Press **Ctrl+]** (the **Ъ** key on the Russian keyboard). If that shortcut is already registered, check the RunBar tray tooltip for the fallback.

| Input | Result |
| --- | --- |
| `chatgpt`, `hermes`, `vscode`, `1c` | Open an installed app |
| `herm` + **Tab** | Complete the suggested name |
| **↑** / **↓** | Browse the last 10 launch commands |
| `list` | See supported names |
| **Esc** or `exit` | Hide the palette |
| `shutdown` | Ask for confirmation before a normal Windows shutdown |

RunBar finds apps by name from the Windows Start menu (supported local executable shortcuts and packaged apps). The palette stays open with a cleared field after launch and briefly restores typing focus if an app takes it, unless you interact with another window. The palette shows up to six matching suggestions. Choose **Show all** to browse the full app list. Use **Up/Down** to select and **Tab** to complete without launching. The CLI can list discovered apps with run.exe --apps.

**Recent** lists up to 10 distinct destinations. **Quick Access** ranks frequent commands and marks suggestions separately. The ZIP also includes `run.exe` for PowerShell: `.\run.exe list` or `.\run.exe vscode`.

RunBar expects supported apps to be installed separately. App discovery intentionally skips installers and shortcuts that need custom arguments. Coverage may differ by install location. A launch request is not proof that the destination app is ready. Windows may show a warning for the unsigned release.

To start at sign-in, place a shortcut to `RunBar.exe --background` in your own Startup folder. Nothing is added automatically. To stop RunBar completely, choose **Exit** on its tray menu.

## Privacy and safety

RunBar does not open websites for analytics, collect telemetry, capture the screen, or read Windows or browser history. It stores only launched app aliases/names and usage data on the local machine under `%LOCALAPPDATA%\RunBar\History`. Arbitrary input is not passed to a shell. Shutdown is never added to the histories or executed without confirmation.

## Build

On Windows x64 with the Windows .NET Framework 4.8 runtime and PowerShell, run:

```powershell
.\scripts\build.ps1
```

Build output is in `dist\RunBar`. The build compiles the GUI and CLI and runs a small self-test; it does not launch third-party apps or shut down Windows.

## По-русски

RunBar открывает программы с клавиатуры: **Ctrl+Ъ** → название программы → **Enter**. **Tab** дополняет команду, **↑/↓** листают историю, **Esc** прячет панель. История остаётся на компьютере. Для запуска не нужны админ-права.

RunBar is licensed under [MIT](LICENSE). JetBrains Mono is bundled under its own [SIL Open Font License](assets/fonts/OFL.txt).
