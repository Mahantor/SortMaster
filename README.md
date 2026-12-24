# Fluent Sort Master

**English** | [فارسی](README.fa.md)

A WinUI 3 file organizer for Windows. Point it at a folder, let the rule engine classify everything inside it (subfolders included), preview the full plan before a single file moves, and optionally detect duplicates by SHA-256 and collect everything into the root folder.

![Fluent Sort Master](docs/screenshots/home.png)

## Features

- **Target folder + recent locations** — browse, drag-and-drop a folder, or pick one of your recent locations; the scan always covers the folder and all of its subfolders.
- **Rule-based categories** — a dedicated Categories page defines which extensions and patterns belong to which folder; "Configure Rules" jumps straight there from the home screen.
- **Preview mode** — build the complete plan without moving a single file, then review it on the Preview page before running it for real.
- **Duplicate detection** — SHA-256 checksum based, so copies with different names but identical contents are found.
- **Collect to root** — file everything under the target folder and send emptied folders to the Recycle Bin (nothing is permanently deleted by the engine).
- **Live statistics** — files, categories, duplicates and elapsed time update while the engine runs, plus a standby/ready status and version badge in the sidebar.
- **Three languages, RTL aware** — English, Persian and Arabic strings (`Loc`), with right-to-left layout support.
- **Appearance page** — Dark ("graphite night"), Light ("cool day") or Auto (follow system), plus typography settings; changes apply instantly and are persisted.
- **Fluent look** — custom palettes, Fluent icons, stat cards, a bundled **MiSans** typeface so the UI renders identically on any machine.

## Tech stack

| Part | Technology |
| --- | --- |
| UI | WinUI 3 / Windows App SDK 2.4 (unpackaged, self-contained) + WinUIEx |
| Runtime | .NET 10, C# latest |
| Libraries | CommunityToolkit.Mvvm, CommunityToolkit.WinUI Extensions / Converters / Helpers, FluentIcons.WinUI, Microsoft.Extensions.DependencyInjection |
| Platform | Windows 10 19041+ / Windows 11, x64 and ARM64 targets |

## Repository layout

```text
FluentSortMaster.csproj   Project file (assembly name FluentSortMaster, version 11.0.0)
App.xaml / MainWindow.*   Application shell and navigation
Views/                    HomePage, CategoriesPage, PreviewPage, AppearancePage, AboutPage
Controls/                 Reusable controls (stat cards, setting tiles, chip wrap panel)
Services/                 OrganizerEngine, PreviewPlan, FontService, ThemeService, Loc, folder browser
Models/                   Data models shared by the engine and the views
Styles/                   Light and dark palettes, control styles
Assets/                   App icons and the bundled MiSans font
docs/screenshots/         Preview images used in this README
```

## Build

Requirements: .NET 10 SDK on Windows.

```powershell
dotnet publish FluentSortMaster.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -o out
```

The published folder is self-contained; start it with `out\FluentSortMaster.exe`. For ARM64 use `-r win-arm64 -p:Platform=ARM64`.

## Releases & CI

**Actions → Build & Release** publishes the app on every push and pull request and uploads `FluentSortMaster-win-x64.zip` as an artifact. A `v*` tag additionally creates a GitHub Release with the ZIP attached:

```bash
git tag v11.0.0
git push origin v11.0.0
```

## License

No license file is included in this repository yet.
