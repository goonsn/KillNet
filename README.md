# KillNet
<p align="center"><img src="docs/killnet-logo.png" width="200" alt="KillNet logo: a red globe" /></p>

**Multiplayer for ULTRAKILL, over Steam.** Make a party, bring your friends, and play ULTRAKILL's levels together: the same enemies, the same bosses, the same arenas, with voice chat.

KillNet is the multiplayer part of [Killcraft](https://github.com/goonsn/Killcraft) on its own, without Minecraft. KillNet and Killcraft players can be in the same party. Its source is here (`src/`, the launcher in `launcher/app`): it's the same plugin as Killcraft's, run without Minecraft.

## What it does

- **Parties over Steam.** PARTY in ULTRAKILL's main menu: HOST PARTY (name it, pick how many can join, public / friends / private, cheats on or off), JOIN BY CODE, PUBLIC LOBBIES, or a Steam invite. Party traffic goes through Valve's SDR relays (`SteamNetworkingSockets`), and non-private parties show your current level and party size in Steam Friends Rich Presence.
- **One level for everyone:** shared enemies and bosses (one health bar for all), doors, arenas, breakables, lifts (including teleports), Deathcatchers, the Cybergrind's waves, and the sandbox's spawner arm.
- **Voice chat** (push to talk `V`, toggle to talk, or open mic) heard from where each V1 is (with room echo and underwater muffling), optional **V1-style Chat TTS**, **text chat** (`Enter` in a level, plus utility/host commands like `/help` and `/level 1-4`), player colours, and a squad list with pings.
- **Spectating** when you die, players bumping into each other (the host's choice), PvP (the host's choice), and being put back on solid ground if you fall out of the map.
- **Replays:** every run is kept. REPLAYS in the main menu lists them with a CASE FILE (rank, damage, secrets, ...); watch them back alone or together with the party.
- **Co-op or VERSUS** (the host's choice): play the level together, or race each other through it on your own, each level or a whole layer, won by score (rank, then style, then time) or by time. In VERSUS the others run beside you as ghosts.
- **A party style meter** in co-op: ULTRAKILL's own style meter counts the whole party's style, with everyone's moves in their colour and the party's own ranks, up to ULTRAPARTY.
- **Scoreboard** (`Tab`: kills, style, deaths, revives, best rank), **level votes**, enemy and boss health that grows with the party (the host's choice), and a new host who keeps the party's rules.
- **MINOS PRIME mode:** one player becomes Minos Prime, the rest of the party fights him.
- **Your look:** V1's body, lights, wings' glow, metal colour, and armour shininess on a colour wheel (using ULTRAKILL's native custom-color shaders), seen by everyone and on your own arms, plus a hat.
- More of the level shared: trams, hidden switches, fire, boss intros, and cutscene skips by vote.

Since 2.0.2 KillNet's own download is **Steam only**: none of Killcraft's Minecraft side is in it (no other programs, no local ports, no Discord status). It's the same build as the one made for Thunderstore and Nexus.

## Install

**Easiest (Windows):** download `KillNet-Launcher-<version>.exe` from **Releases** and run it. It finds ULTRAKILL, installs BepInEx and KillNet, keeps them (and itself) updated, and starts the game. Leave MINECRAFT on OFF.

> **"Windows protected your PC"?** The launcher isn't code-signed (a signing certificate costs money), so Windows SmartScreen warns about any new exe like it. Click **More info**, then **Run anyway**. Its source is in this repo (`launcher/app`) if you want to check it or build it yourself.
>
> **Installed with r2modman, Gale or the Thunderstore app?** Start ULTRAKILL from there instead: the launcher is for installs in the game's own folder (it tells you if it finds one in a mod manager).

**By hand (Windows):**

1. Install **BepInEx 5** into ULTRAKILL: [BepInEx releases](https://github.com/BepInEx/BepInEx/releases) (`BepInEx_win_x64_5.4.x.zip`), unzipped into the ULTRAKILL folder. Start the game once.
2. Copy the `KillNet` folder from `KillNet-<version>.zip` into `ULTRAKILL\BepInEx\plugins\`. Copy the archive's `patchers` folder into `ULTRAKILL\BepInEx\` so the selector is at `BepInEx\patchers\KillNet.Selector.dll`. Older releases lack the selector. Updating from 2.0.1 or older: delete `BepInEx\plugins\Killcraft\Killcraft.dll`, but keep the `replays` folder next to it.
3. Start ULTRAKILL and press **PARTY** in the main menu.

**Linux / SteamOS / Proton (manual install):**

`KillNet-Launcher-<version>.exe` is **Windows-only**. On Linux or Steam Deck (Desktop Mode):

1. Open your ULTRAKILL folder (typically `~/.local/share/Steam/steamapps/common/ULTRAKILL/`).
2. Download **BepInEx 5** (`BepInEx_win_x64_5.4.x.zip` — the Windows x64 build, since ULTRAKILL runs under Proton) from [BepInEx releases](https://github.com/BepInEx/BepInEx/releases) and extract it into the ULTRAKILL folder (`winhttp.dll` and `BepInEx/` sit next to `ULTRAKILL.exe`).
3. Copy `KillNet/` from the release zip into `ULTRAKILL/BepInEx/plugins/`. Copy `patchers/KillNet.Selector.dll` into `ULTRAKILL/BepInEx/patchers/` if included.
4. In Steam, open **ULTRAKILL → Properties → General → Launch Options** and set:
   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
   This tells Wine/Proton to load BepInEx's `winhttp.dll` proxy instead of the built-in stub.
5. Launch ULTRAKILL once so BepInEx generates `BepInEx/config/BepInEx.cfg` and `dev.killcraft.cfg`.

> **Linux / Proton troubleshooting (frame-time spikes or log spam):**
> If you hit periodic stutters or heavy disk logging under Proton, edit `ULTRAKILL/BepInEx/config/BepInEx.cfg`:
> - Under `[Logging.Console]`, keep `Enabled = false`.
> - Under `[Logging.Disk]`, set `LogLevels = Fatal, Error, Warning, Message` to drop verbose `Info` log spam while keeping warnings and errors in `BepInEx/LogOutput.log`.

Everyone in a party needs the same transport. Use SDR builds of KillNet or Killcraft throughout the party. Older builds using legacy Steam P2P cannot join these lobbies.

**Choose one multiplayer mod per launch.** If KillNet shares a profile with Polarite, Testrite, [BLOODLINK](https://thunderstore.io/c/ultrakill/p/dedneves/BLOODLINK/), [Ultrakill PVP](https://thunderstore.io/c/ultrakill/p/Ultrakill_PVP/Ultrakill_PVP/) or [Jaket](https://github.com/xzxADIxzx/Join-and-kill-em-together), the selector lists the installed alternatives. Click one or use Tab and Enter. Click **PLAY WITHOUT THESE MODS**, press Esc or close the window to skip them all. The choice lasts until you quit. No files are moved or disabled.

Detection uses BepInEx plugin IDs. The selector does not install or update mods, check their game-version support or make their networks compatible. If KillNet is absent, the selector does nothing.

The startup menu and replay bar default to English and switch to French for any French display language, including Canadian French. Under Proton they also detect a French host locale when Wine reports English.

If there is no prompt, check that `KillNet.Selector.dll` is in the active profile's `BepInEx/patchers/` folder, outside `plugins/`. Without the selector, BepInEx skips this build of KillNet when it finds any listed alternative.

## Settings

Esc > KILLNET in a level (party, voice, replays, settings), the KILLNET page in ULTRAKILL's OPTIONS, or `ULTRAKILL\BepInEx\config\dev.killcraft.cfg`. See [docs/settings.md](docs/settings.md) for the full reference of config keys, menus, chat commands, and replay storage.

## Replay camera

Open **REPLAYS** from the main menu and play a recording. Press **C** or click **FREE CAM** on the timeline to detach the view. Hold the right mouse button to look around, fly with **WASD**, rise with **R**, descend with **F** and hold **Shift** for speed. **Space** pauses playback without freezing the camera. **H** hides the controls. Press **C** again to return to the player.

## Building from source

Needs the .NET SDK (6 or newer) and ULTRAKILL with BepInEx installed.

```
dotnet build -c Release
```

If ULTRAKILL isn't in `C:\Program Files (x86)\Steam\steamapps\common\ULTRAKILL` (for example on Linux), add `-p:GameDir`:

```
dotnet build -c Release -p:GameDir="$HOME/.local/share/Steam/steamapps/common/ULTRAKILL"
```

The build copies `Killcraft.dll` into `BepInEx/plugins/Killcraft/` (the plugin keeps Killcraft's name; without Minecraft it runs as KillNet).

KillNet's own Steam-only build (what the releases ship), without any of Killcraft's Minecraft side compiled in:

```
dotnet build -c Release -p:KillNetOnly=true
```

It makes `KillNet.dll`; add `-p:PluginDir="X:\path\to\ULTRAKILL\BepInEx\plugins\KillNet"` to put it where the releases do (with `killcraft-shaders.bundle`, from a release).

The launcher (`launcher/app`, .NET Framework 4.8 WinForms): `cd launcher/app` then `dotnet build -c Release`. Its pictures come from `launcher/design` (`python art.py`, `python icon.py`; Pillow).

## Documentation

- [Settings & Feature Reference](docs/settings.md) — `dev.killcraft.cfg` options, in-game menus, chat commands, and `.kcr` replays.
- [Architecture & Protocol Reference](docs/architecture.md) — Steam SDR star topology, room authority, packet IDs, `KillNetOnly` builds, and `PathId` / scene caching.
- [Contributing Guide](CONTRIBUTING.md) — building from source, local testing caveats, and PR conventions.

## Credits

- Made by goonsn. Part of [Killcraft](https://github.com/goonsn/Killcraft).
- Inspired by UltraLink
- ULTRAKILL by Arsi "Hakita" Patala / New Blood Interactive. KillNet isn't affiliated with them and contains none of their files.

## License

[MIT](LICENSE)
