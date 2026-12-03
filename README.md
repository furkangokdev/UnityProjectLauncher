# UnityProjectLauncher

A desktop application that automates Unity project creation, configuration and GitHub repository setup.

## Solution structure

| Project | Role |
| --- | --- |
| `UnityProjectLauncher.App` | WPF UI (MVVM), themes, navigation shell |
| `UnityProjectLauncher.Core` | Domain models and service abstractions |
| `UnityProjectLauncher.Infrastructure` | Settings persistence, theme service, DI registration |
| `UnityProjectLauncher.Tests` | Unit tests |

## Requirements

- .NET 10 SDK
- Windows (WPF)

## Getting started

```bash
dotnet restore UnityProjectLauncher.slnx
dotnet build UnityProjectLauncher.slnx
dotnet test UnityProjectLauncher.slnx
dotnet run --project src/UnityProjectLauncher.App
```

## Current foundation

- MVVM with CommunityToolkit.Mvvm
- Microsoft.Extensions.Hosting dependency injection and logging
- Sidebar navigation (Dashboard, New Project, Editors, Settings)
- Light / Dark themes with persistent selection (`%AppData%/UnityProjectLauncher/settings.json`)
- Unity Editor detection via Hub metadata, common install paths, and manual browse
- Default Unity Editor selection persisted in app settings
- New Project entry with two independent workflows: **Start from GitHub** and **Start from Unity**
- GitHub-first: authenticate, pick template / existing repo / URL, create-from-template or clone, detect Unity version, open in Unity / Rider / Cursor
- Unity-first wizard with template discovery, folder scaffolding, live creation logs
- Optional local Git initialization with Unity `.gitignore` and optional Git LFS after Unity create
- Optional GitHub repository creation/push through GitHub CLI (`gh`) browser login
- Project history persisted to `%AppData%/UnityProjectLauncher/project-history.json`

### Project creation notes

Unity projects are created with the selected Editor executable using documented/supported batch arguments:

- `-batchmode -nographics -quit -logfile -`
- `-cloneFromTemplate <template.tgz>` when a template package is available
- `-createProject <path>`

Template packages are discovered from the Editor `ProjectTemplates` folder and Unity Hub template cache.

### Git & GitHub notes

Optional Git/GitHub setup runs after the Unity project is created. Local project and local Git state are kept if remote creation or push fails; use **Retry GitHub** from the wizard or project history.

| Tool | Purpose | Install |
| --- | --- | --- |
| Git | Local repository, `.gitignore`, optional LFS | https://git-scm.com/download/win |
| Git LFS | Large binary tracking (opt-in) | https://git-lfs.com/ |
| GitHub CLI (`gh`) | Auth + remote repository create/push | https://cli.github.com/ |

Sign in with `gh auth login` (browser flow) or the wizard **Sign in with GitHub** button. The app never stores GitHub passwords or personal access tokens. Default remote visibility is **Private**.

GitHub-first projects default to `%USERPROFILE%\Documents\GitHub`. Preferences (default folder, open-after-create targets, `.gitignore` preset, Git LFS default) live in Settings and `%AppData%/UnityProjectLauncher/settings.json`.

### CI

Pull requests and pushes to `main` run `dotnet restore`, `dotnet build`, and `dotnet test` on Windows via [`.github/workflows/ci.yml`](.github/workflows/ci.yml).
