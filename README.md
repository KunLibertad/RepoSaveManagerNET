# RepoSaveManagerNET

RepoSaveManagerNET is an independent Windows save manager and editor for R.E.P.O. by [semiwork](https://store.steampowered.com/app/3241660/REPO/).

## Install

Download the Windows x64 installer from [GitHub Releases](https://github.com/KunLibertad/RepoSaveManagerNET/releases). The installer includes the .NET Desktop Runtime and installs for the current Windows user. Launch **RepoSaveManagerNET** from the Start menu.

## Features

- Discover local R.E.P.O. saves in both supported file layouts, or open an ES3 file directly.
- Hover over a save or backup to view its saved stats. Use **Alias** on a selected row to give the slot and its backups a shared display name.
- Inspect and edit gameplay values, with translated names and descriptions. Informational and technical fields are displayed separately.
- Browse the 62-item shop catalog and add items to a save with the supported Steam build of R.E.P.O. v0.5.4.
- Create manual backups, recover saves from backups, and delete individual saves or backups after confirmation.
- Optionally keep up to four readable revisions of each local save while the manager is open.
- Launch R.E.P.O. through Steam.
- Use **Live Edit** to change money in the shop or a level, and health of living players and charges of active items during a level, with the companion plugin.
- Switch among Spanish, English, Japanese, Russian, German, Swedish and Simplified Chinese.

R.E.P.O. stores saves under `%USERPROFILE%\AppData\LocalLow\semiwork\Repo\saves`. The manager keeps manual and automatic backups under `%LOCALAPPDATA%\RepoSaveManagerNET`. Uninstalling the manager leaves those backups and the game's saves on disk.

## Automatic backups

Monitoring is off by default. To opt in, open the **Automatic backup off** menu in the status bar and select **Enable automatic backup**. The manager remembers your preference when you reopen it. With monitoring off, use **Refresh** to reload the list from disk. Existing automatic backups remain available to restore or delete.

In multiplayer, enable monitoring on the host's computer. After a wipe, close R.E.P.O. and check the saved health and battery charges under **Automatic backups** before choosing a revision to restore.

## Live Edit

1. Install [BepInEx 5 for R.E.P.O.](https://thunderstore.io/c/repo/p/BepInEx/BepInExPack/) in a mod profile. Download `RepoSaveManagerNET.LiveEdit.dll` from [GitHub Releases](https://github.com/KunLibertad/RepoSaveManagerNET/releases) and place it in that profile's `BepInEx/plugins` folder.
2. Launch the modded game from that profile and load a single-player run or host a private lobby. Enter a level or the shop.
3. Open **Live Edit** in the manager on the same PC. Select a value, enter a number, and select **Apply**.

The plugin uses the game's existing synchronization methods. Changes reach disk when R.E.P.O. saves the run. The companion plugin targets the Steam v0.5.4 game assemblies.

## Build from source

Use Windows with the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From the repository root:

```powershell
dotnet build RepoSaveManagerNET.slnx -c Release
dotnet run --project RepoSaveManagerNET/RepoSaveManagerNET.csproj
```

To build the optional Live Edit plugin, pass the game's managed assembly directory and the BepInEx core directory from your mod profile:

```powershell
dotnet build LiveEditPlugin/LiveEditPlugin.csproj -c Release `
  "-p:RepoManaged=C:/Program Files (x86)/Steam/steamapps/common/REPO/REPO_Data/Managed" `
  "-p:BepInExCore=C:/Path/To/Profile/BepInEx/core"
```

The plugin DLL is in `LiveEditPlugin/bin/Release/netstandard2.1`.

To reproduce the x64 installer, install [Inno Setup 6](https://jrsoftware.org/inno-setup/downloads) and run:

```powershell
.\installer\Build-Installer.ps1
```

Pass `-InnoCompiler 'C:\path\to\ISCC.exe'` if the compiler is installed in a custom location. The installer is written to `artifacts\installer\`.

## License and credits

Copyright © 2026 Marco Antonio Guerrero Lopez (A.K.A. KunLibertad). The application source is licensed under the [GNU General Public License, version 2 only](LICENSE).

R.E.P.O. belongs to semiwork, its developer and publisher. This project is independent and has no affiliation with semiwork.

Some icons are from [Fugue Icons by Yusuke Kamiyamane](https://p.yusukekamiyamane.com/icon/search/fugue/) under the [Creative Commons Attribution 3.0 Unported license](https://creativecommons.org/licenses/by/3.0/).
