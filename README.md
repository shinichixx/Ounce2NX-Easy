<p align="center">
  <img src="https://raw.githubusercontent.com/shinichixx/Ounce2NX-Easy/main/docs/icon.png" width="112" alt="Ounce2NX Easy icon">
</p>

<h1 align="center">Ounce2NX Easy</h1>

<p align="center">
  <b>A one-window Windows app for <a href="https://github.com/traumzip/Ounce2NX">Ounce2NX</a>. No WSL commands, no Linux, no terminal.</b><br>
  <a href="https://github.com/shinichixx/Ounce2NX-Easy/releases/latest"><img src="https://img.shields.io/github/v/release/shinichixx/Ounce2NX-Easy?label=download&color=e60012" alt="Download"></a>
  <a href="https://github.com/shinichixx/Ounce2NX-Easy/actions/workflows/build.yml"><img src="https://github.com/shinichixx/Ounce2NX-Easy/actions/workflows/build.yml/badge.svg" alt="Build"></a>
</p>

---

> **All the real work is done by [Ounce2NX](https://github.com/traumzip/Ounce2NX), made by [traumzip](https://github.com/traumzip).**
> Ounce2NX runs Switch 2 games natively on a Switch 1, from your own game dumps.
> Ounce2NX Easy is an **unofficial** helper. It is not made or endorsed by traumzip, and it doesn't change Ounce2NX at all.
> It just does the setup and runs Ounce2NX's own steps for you, so people who aren't comfortable with Linux can use it too.
> If Ounce2NX is useful to you, please ⭐ **[traumzip/Ounce2NX](https://github.com/traumzip/Ounce2NX)**.

## Why this exists

Ounce2NX is a Linux program. On Windows, the official way to use it is through **WSL2**
(Windows Subsystem for Linux). That means installing WSL and Ubuntu, typing Linux commands,
installing packages, keeping your files inside Linux, and copying everything to the SD card yourself.
That's easy for developers and confusing for almost everyone else.

**Ounce2NX Easy turns all of that into buttons:**

| Without this app | With Ounce2NX Easy |
|---|---|
| Install WSL and Ubuntu from the command line | One button (*Install WSL + Ubuntu*) |
| `apt install` packages, download and run the AppImage | One button (*Set up / Update*) |
| Copy your dump into Linux, run each step, watch the progress | Pick your `.nup` file, press **Convert** |
| Find the files and copy them to the SD card | Done for you: SD card, any folder, or Wi-Fi (FTP) |
| Make a 256×256 JPEG icon in the right format | Done for you: the game's own icon, or any picture |

Behind the scenes it still uses WSL. You just never have to touch it.

## What you need

These are Ounce2NX's own requirements, plus a Windows PC:

- **A Windows 10 (version 2004 or newer) or Windows 11 PC**, 64-bit. 16 GB of memory is recommended. Building shaders needs a lot.
- **Free space on C:** about twice the size of your game dump, plus around 10 GB.
- **A Switch 1 on firmware 23.5.0 or newer**, with **Atmosphère**, **signature patches** and an **NSP installer** (DBI, Tinfoil, Goldleaf…).
- **Your own dump** of a supported game, as a **`.nup` file**. Updates and DLC inside the NUP are used too.
- **Your console's keys** (`prod.keys`).
- A way to get files onto the SD card: a **card reader**, or an **FTP app** on the Switch.

Which games are supported, and which update each one needs, is up to Ounce2NX. See
[its game list](https://github.com/traumzip/Ounce2NX#games-work-in-progress). The app's
**Game** menu always shows the list from the Ounce2NX version you have installed.

> This app does **not** provide or help you get games, keys or dumps, and questions about that will be closed.
> Only use dumps of games you own, on a console you own.

## How to use it

### 1. Download

Get **`Ounce2NX-Easy.exe`** from **[Releases](https://github.com/shinichixx/Ounce2NX-Easy/releases/latest)**.
It's a single file, about 100 KB, with nothing to install. It runs on the .NET Framework that comes with Windows.

> **"Windows protected your PC"?** The app isn't code-signed (that costs money), so Windows SmartScreen warns about it.
> Click **More info → Run anyway**. You can check the [source code](src/), or build the exe yourself (see [Building from source](#building-from-source)).

### 2. PC setup (first time only)

Open the app. Section **1 · PC setup** shows what your PC still needs.

1. **No WSL yet?** Press **Install WSL + Ubuntu** and approve the admin prompt. This runs Microsoft's own installer.
   - Restart the PC when Windows asks.
   - After the restart, an **Ubuntu** window opens. Pick a user name and password (anything you like; just remember the password).
   - Open Ounce2NX Easy again.
2. Press **Set up / Update**. It installs a few Linux packages (curl, ffmpeg) and downloads the **latest Ounce2NX release** straight from [traumzip's releases](https://github.com/traumzip/Ounce2NX/releases), about 110 MB.
   When it's done, the setup section shows ✔ next to the Ounce2NX version.
3. *(Recommended)* WSL only gets half your PC's memory by default. If the app shows less than 16 GB, press **More memory for WSL**.

Press **Set up / Update** again any time to update to a newer Ounce2NX release.

### 3. Convert a game

1. **Your files**
   - **Game**: pick the game.
   - **NUP file**: your dump. It has to contain the game update shown under the Game menu.
   - **prod.keys**: your console's keys. They're copied into WSL on your own PC and never leave it.
   - **Icon** *(optional)*: leave it empty to use the game's own icon from the NUP, or pick any picture.
2. **Send to the Switch**: choose one:
   - **SD card in a card reader**: put the card in and press *Refresh*.
   - **A folder**: copy that folder's contents to the root of the SD card yourself later.
   - **Wi-Fi (FTP app on Switch)**: type the address the FTP app shows, e.g. `192.168.1.50:5000`.
3. Press **Convert** and wait. The first time takes **an hour or more**, mostly building shaders.
   You can press **Stop** or close the app at any time. Pressing **Convert** again **continues where it stopped**, and steps that are already done are skipped.

### 4. On the Switch

1. Install **`sdmc:/switch/ounce2nx/install/<Game>.nsp`** with your NSP installer.
2. Start the game from the HOME menu.
3. *Optional:* the **Ounce2NX** app in the homebrew menu has the game's graphics settings.

> The NSP is only a small **launcher**. The game's code, data, shader pack and movies live in
> `sdmc:/switch/ounce2nx/games/`. Keep them there. A copy of the NSP is also saved in `Documents\Ounce2NX` on your PC.

## What happens when you press Convert

Each step runs Ounce2NX's own engine, the same code the official Ounce2NX app runs:

| Step | What it does | How long |
|---|---|---|
| 1. Check your files | Copies your keys into WSL, checks free space and the destination | seconds |
| 2. Read the NUP | Lists the game, its update and DLC | seconds |
| 3. Extract the dump | Unpacks the NUP inside WSL (only once per NUP) | a few minutes |
| 4. HOME menu icon | The game's own icon from the NUP, or your picture, as a 256×256 JPEG | seconds |
| 5. Build the title | Packs the launcher NSP with your keys | seconds |
| 6. Shader pack | Converts the game's shaders for the Switch 1 GPU | **an hour or more** |
| 7. Movie pack | Re-encodes the game's movies with ffmpeg (can be turned off) | minutes |
| 8. Copy | Copies everything that changed to the SD card, folder or FTP | minutes |

## Troubleshooting

| Problem | Fix |
|---|---|
| The app closes or shows an error box | Details are saved in `%LOCALAPPDATA%\Ounce2NX-Easy\crash.txt`. Please [open an issue](https://github.com/shinichixx/Ounce2NX-Easy/issues) and attach it. |
| Something failed during Convert | Press **Copy log** (Activity section) and paste it in an issue. A full log is also in `%LOCALAPPDATA%\Ounce2NX-Easy\activity.log`. |
| An error about an unsupported version or update | Ounce2NX supports specific game updates. Dump the game again with the update shown under the Game menu. |
| The game shows a **"?"** icon, or an old one | The HOME menu keeps the old icon even after you reinstall. Open the **Ounce2NX** app in the homebrew menu → **System → HOME menu cache → Check cache**, empty it, and restart the console. |
| Shader build is very slow or fails | Press **More memory for WSL** (16 GB+ recommended) and close other heavy apps. |
| "Ubuntu did not answer" | Open **Ubuntu** from the Start menu once to finish its first-time setup (user name and password), then reopen the app. |
| The app is blocked or deleted by antivirus | Unsigned apps that start other programs (here WSL) sometimes trigger it. Check *Windows Security → Protection history*, or build the exe yourself. |
| The SD card isn't listed | Put it in, wait for it to show in Explorer, then press **Refresh**. |

Problems with **how a game runs on the Switch** come from Ounce2NX, not this app. Please check
[Ounce2NX's FAQ](https://github.com/traumzip/Ounce2NX/blob/main/docs/faq.md) and issues first.
Only report a problem there if it also happens with Ounce2NX's own app.

## Where things are stored

| Where | What |
|---|---|
| `%LOCALAPPDATA%\Ounce2NX-Easy\` (Windows) | The app's settings, `activity.log`, `crash.txt` |
| `Documents\Ounce2NX\` (Windows) | A copy of each built NSP |
| `~/ounce2nx-easy/` (in Ubuntu) | Extracted dumps, work files, built packs, icons |
| `~/.local/share/ounce2nx/` (in Ubuntu) | Ounce2NX itself (the same place its official app uses) |
| `~/.switch/prod.keys` (in Ubuntu) | The copy of your keys |

You can open Ubuntu's files in Explorer by typing `\\wsl$\Ubuntu\home` in the address bar.

**To remove everything:** delete the exe and `%LOCALAPPDATA%\Ounce2NX-Easy`, then in Explorer delete the folders
`ounce2nx-easy`, `.ounce2nx-easy`, `.local\share\ounce2nx` and `.switch` from `\\wsl$\Ubuntu\home\<your user>`.
If you don't use WSL for anything else, you can also uninstall **Ubuntu** from Windows *Settings → Apps*.

> What you build from your dump (titles, shader packs, movie packs) contains game data. **Don't share it.**

## How it works (for the curious)

- [`src/Ounce2NXEasy.cs`](src/Ounce2NXEasy.cs): the Windows app (WinForms, .NET Framework 4.8, one file).
- [`src/o2n-easy.sh`](src/o2n-easy.sh): a bash script built into the exe. The app runs it inside WSL with `wsl.exe`.
  It downloads the official Ounce2NX AppImage, unpacks and installs it with Ounce2NX's own installer (`o2n_fetch.py bundled`),
  then runs Ounce2NX's headless engine (`o2n_engine.py`). That's the same engine the official app uses, and it reports progress
  as JSON lines, which the Windows app turns into the progress bars and the Activity log.
- Ounce2NX is **downloaded at setup time from traumzip's releases. It is never copied into this repo or the exe.**

## Building from source

On Linux (or WSL) with Mono:

```bash
sudo apt-get install mono-devel
./build.sh            # → dist/Ounce2NX-Easy.exe
```

Every push is built by [GitHub Actions](.github/workflows/build.yml). To release a version, publish a GitHub
release with a tag such as `v1.2.0` (*Releases → Draft a new release*). The workflow builds the exe and attaches it,
along with its SHA-256 checksum. The tag must match `AssemblyVersion` in `src/Ounce2NXEasy.cs`.

## Credits

- **[Ounce2NX](https://github.com/traumzip/Ounce2NX) by [traumzip](https://github.com/traumzip)**: everything that makes the games run.
  See its [credits](https://github.com/traumzip/Ounce2NX#credits) for the many projects it builds on.
- [WSL](https://learn.microsoft.com/windows/wsl/) by Microsoft, [Ubuntu](https://ubuntu.com/), and [FFmpeg](https://ffmpeg.org/) (icons and movies).
- Ounce2NX Easy by [shinichixx](https://github.com/shinichixx).

## Legal

Ounce2NX Easy is released under the [MIT License](LICENSE). Ounce2NX has its own license.

Ounce2NX Easy contains no game files, keys or Nintendo code, and it does not download any.
Only use dumps of games you own, on a console you own.

Not affiliated with Nintendo, or with traumzip or the Ounce2NX project.
Nintendo Switch is a trademark of Nintendo. Game names belong to their owners.
