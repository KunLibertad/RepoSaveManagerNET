# RepoSaveManagerNET

RepoSaveManagerNET is an independent Windows save manager and editor for R.E.P.O. by [semiwork](https://store.steampowered.com/app/3241660/REPO/).

## Install

Download `RepoSaveManagerNET-1.0-win-x64-Setup.exe` from [GitHub Releases](https://github.com/KunLibertad/RepoSaveManagerNET/releases). The x64 installer includes the .NET Desktop Runtime and installs for the current Windows user. Launch **RepoSaveManagerNET** from the Start menu.

## Features

- Discover local R.E.P.O. saves in both supported file layouts, or open an ES3 file directly.
- Inspect and edit gameplay values, with translated names and descriptions. Informational and technical fields are displayed separately.
- Browse the 62-item shop catalog and add items to a save with the supported Steam build of R.E.P.O. v0.5.4.
- Create manual backups, recover saves from backups, and delete individual saves or backups after confirmation.
- Keep the latest readable revision of each local save in a separate automatic backup folder while the manager is open. In multiplayer, run the manager on the computer that owns the local save.
- Launch R.E.P.O. through Steam.
- Switch among Spanish, English, Japanese, Russian, German, Swedish and Simplified Chinese.

R.E.P.O. stores saves under `%USERPROFILE%\AppData\LocalLow\semiwork\Repo\saves`. The manager keeps manual and automatic backups under `%LOCALAPPDATA%\RepoSaveManagerNET`. Uninstalling the manager leaves those backups and the game's saves on disk.

## Build from source

Use Windows with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the repository root:

```powershell
dotnet build RepoSaveManagerNET.slnx -c Release
dotnet run --project RepoSaveManagerNET/RepoSaveManagerNET.csproj
```

To reproduce the x64 installer, install [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads) and run:

```powershell
.\installer\Build-Installer.ps1
```

Pass `-InnoCompiler 'C:\path\to\ISCC.exe'` if the compiler is installed in a custom location. The installer is written to `artifacts\installer\`.

## License and credits

Copyright © 2026 Marco Antonio Guerrero Lopez (A.K.A. KunLibertad). The application source is licensed under the [GNU General Public License, version 2 only](LICENSE).

R.E.P.O. belongs to semiwork, its developer and publisher. This project is independent and has no affiliation with semiwork.

Some icons are from [Fugue Icons by Yusuke Kamiyamane](https://p.yusukekamiyamane.com/icon/search/fugue/) under the [Creative Commons Attribution 3.0 Unported license](https://creativecommons.org/licenses/by/3.0/).
