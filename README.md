# Memzerro

<img src="Assets/logo-256.png" alt="Memzerro logo" width="96">

Shows and cleans Windows' standby memory: files that Windows keeps in memory after use. A lot of it is normal, because Windows gives it away when a program needs memory. Some games stutter when little memory is free; then cleaning can help. What was cleaned loads more slowly once. Nothing is deleted from the drive, and no program loses memory it uses.

**Not yet tried on real Windows.** The cleaning during a game is experimental.

![Memzerro's Home page: how much standby memory there is, Clean now, and how the memory of the PC is used](docs/screenshots/home.png)

*The pictures show the real window, filled with made-up readings and a pretend game (`SampleGame`).*

## What it does
- **Clean now**, in the window and in the tray menu.
- **After a game closes** (on at first): two minutes later, that game's files leave the memory. Everything goes only if Windows does not say which files are the game's, or keeps them.
- **When the PC is not in use** or **during a game** (both off at first), when little memory is free.
- **During a game** only big files that clearly belong to something else go: other games, closed programs, downloads, videos. The game's folder, anti-cheat programs, Windows, drivers, saves, mods and shaders stay. The game's process is only asked for its path.
- **What is in standby memory**: the games, programs and folders the memory is kept for. It reads data that Microsoft does not document, so a Windows update can break it.

It needs 64-bit Windows 10 or 11 and administrator rights. Settings and the log are in `%ProgramData%\Memzerro`.

Cleaning while the PC is not in use waits while the processor is at 25% or more, or a full-screen program runs. Unlike RogControl, this app does not look at the GPU load.

![The Contents page: the games, programs and folders the memory is kept for](docs/screenshots/contents.png)

## Shared with RogControl
[RogControl](https://github.com/RileyRean/RogControl) has the same cleaner. The only copy is there, in `StandbyCore/`; this app compiles it from the git submodule `External/RogControl`, which stays on one RogControl version until it is moved. To change the cleaner, change it in RogControl, then run `git submodule update --remote` here and commit.

| Folder | What it is |
|---|---|
| `External/RogControl/StandbyCore/` | Reads, decides and cleans, with its tests. |
| `App/` | This app: window, tray, settings, game detection, start with Windows. |
| `Assets/` | The logo (`logo.svg` is the source of the other two) and the window's font. |
| `Autostart/` | The small program the logon task starts. |
| `Installer/` | Inno Setup script. |

## Build
```
git submodule update --init
dotnet test Tests -c Release
dotnet publish App -c Release -r win-x64 --self-contained true -o publish
```
The name is in `Directory.Build.props`, and in this file.

Made by [RileyRean](https://github.com/RileyRean) with Claude.

GPL-3.0-or-later, see [LICENSE](LICENSE). Sources of the methods: [CREDITS.md](CREDITS.md).
