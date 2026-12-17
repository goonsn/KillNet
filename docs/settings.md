# KillNet Settings & Feature Reference

All settings are stored in `ULTRAKILL/BepInEx/config/dev.killcraft.cfg` (or `dev.killcraft.p2.cfg` when running a second local instance with `-killcraftPlayer 2`) and can be edited live through:
- **In a level:** `Esc` → **KILLNET** (tabs: `PARTY`, `RULES`, `GAME`, `VOICE`, `LOOK`, `REPLAY`)
- **Options menu:** ULTRAKILL **OPTIONS** → **KILLNET**
- **Main menu:** **PARTY** and **REPLAYS**

Settings marked **(Host)** are controlled by the party host and synchronized to everyone in the party.

---

## Config File Reference (`dev.killcraft.cfg`)

### `[Multiplayer]`
| Key | Default | Description |
| --- | --- | --- |
| `PvP` | `false` | **(Host)** Allow players to damage each other. |
| `PvpDamage` | `1.0` | **(Host)** PvP damage multiplier (`0.1` to `3.0`). |
| `PlayerCollision` | `true` | **(Host)** Players collide with each other instead of walking through. |
| `OutOfMapRescue` | `true` | Teleport back to last solid ground if you fall out of bounds. |
| `FollowPartyHost` | `true` | Automatically load levels picked by the party host. |
| `ListWorld` | `1` | Lobby visibility (`0` invite/code only, `1` Steam friends, `2` public). |
| `PartyName` | `""` | Custom lobby name in the server list (defaults to `<SteamName>'s Lobby`). |
| `PartyMaxPlayers` | `10` | Max players allowed when hosting (`2` to `10`). |
| `PartyCheats` | `false` | Allow ULTRAKILL cheats inside a hosted party (Sandbox always allows cheats). |
| `LastParty` | `""` | Last joined Steam lobby ID and name (used by **REJOIN**). |
| `AutoRejoin` | `true` | Automatically rejoin after a connection drop or crash. |
| `InPartyNow` | `false` | Internal crash-recovery marker (true while inside a party). |
| `BossHealthPerPlayer` | `0.5` | **(Host)** Extra boss HP per additional player (`0.5` = `+50%` each; `0` = off). |
| `EnemyHealthPerPlayer` | `0.25` | **(Host)** Extra regular enemy HP per additional player (`0.25` = `+25%` each; `0` = off). |
| `GameMode` | `0` | **(Host)** Party game mode (`0` Co-op, `1` Versus). Minos Prime is toggled via the party/rules UI. |
| `VersusWinByScore` | `true` | **(Host)** Versus win condition (`true` rank → style → time; `false` fastest clear time). |
| `VersusWholeLayer` | `false` | **(Host)** Versus across an entire layer (`true`) vs single-level races (`false`). |
| `LevelVote` | `false` | **(Host)** Let party members vote on the next level from the party screen. |
| `SpectateOnDeath` | `true` | Spectate surviving teammates on death and respawn when one hits a checkpoint. |
| `SpectateThirdPerson` | `false` | Allow toggling third-person spectating with `F`. |
| `Revive` | `false` | Allow living teammates to revive dead teammates by standing near their death spot. |
| `ReviveSeconds` | `3.0` | Seconds required to revive a teammate (`1.0` to `10.0`). |
| `VariantGuns` | `true` | Render other players' weapons with exact variant models instead of recolored defaults. |
| `HostForSecondPlayer` | `false` | Full Killcraft build only: open local MC world on port `25565` for `second-player.bat`. |

### `[Party]`
| Key | Default | Description |
| --- | --- | --- |
| `MyColor` | `-1` | Squad color (`-1` auto, `0` red, `1` orange, `2` yellow, `3` green, `4` cyan, `5` blue, `6` purple, `7` pink, `8` white). |
| `V1Body` | `""` | Hex RGB color (`7A3FD1`) for V1 body armor/arms (`""` = V1's default blue). |
| `V1Lights` | `""` | Hex RGB color for V1 lights (`""` = default yellow). |
| `V1Wings` | `""` | Hex RGB color for V1 wing glow (`""` = default orange). |
| `V1Metal` | `""` | Hex RGB color for V1 metal/chassis trim (`""` = default grey). |
| `V1Shininess` | `0.0` | Metallic shininess on V1 armor (`0.0` to `1.0`). |
| `Hat` | `0` | Cosmetic hat (`0` none, `1` halo, `2` horns, `3` crown, `4` party hat, `5` antenna, `6` top hat, `7` visor). |
| `PartyHud` | `true` | Show teammate cards at the top-left in levels. |
| `PartyStyleMeter` | `true` | Use the shared co-op party style meter (`ULTRAPARTY`). |
| `NameTags` | `true` | Show floating player names above remote V1s. |
| `HudSize` | `1.0` | Scale of party HUD cards (`0.5` to `2.0`). |
| `Chat` | `true` | Show in-level chat box at the bottom-left. |
| `Scoreboard` | `true` | Show party scoreboard at level end and while `ScoreboardKey` is held. |
| `ScoreboardKey` | `"Tab"` | Key held to show the scoreboard (`Tab`, `CapsLock`, `LeftAlt`, `Backquote`, `I`, `O`). |
| `Pings` | `true` | Enable world/enemy pings. |
| `PingKey` | `"Mouse3"` | Key/mouse button to ping (`Mouse3`, `Mouse4`, `Mouse5`, `G`, `X`, `Z`, `C`, `LeftAlt`). |
| `TalkingIcons` | `true` | Show talking indicator icons above speaking players and on party HUD cards. |
| `SteamRichPresence` | `true` | Show current level and party slot count in Steam Friends Rich Presence (disabled in private parties). |

### `[Voice]`
| Key | Default | Description |
| --- | --- | --- |
| `Mode` | `1` | Voice mode: `0` Off, `1` Push to Talk (`VoiceKey`), `2` Open Mic, `3` Toggle to Talk (`VoiceKey`). TEST MIC is local only and ends when you close the menu. |
| `PushToTalkKey` | `"V"` | Unity Input System key (`V`, `B`, `T`, `G`, `X`, `Z`, `CapsLock`, `LeftAlt`) or `Mouse4` / `Mouse5`. |
| `Volume` | `1.0` | Master playback volume for voice chat (`0.0` to `3.0`). |
| `FromTheirV1` | `true` | Spatialize teammate voices from their V1's 3D position. |
| `EchoAndUnderwater` | `true` | Apply room reverb echo and underwater low-pass muffling. |
| `ChatTts` | `0` | Lightweight SAM-style V1 robotic TTS fallback for chat messages: `0` Off, `1` Others' messages, `2` Everyone's messages. |

### `[Replays]` & `[Controls]` & `[Minos Prime]` & `[General]` & `[Debug]`
| Section | Key | Default | Description |
| --- | --- | --- | --- |
| `Replays` | `Record` | `true` | Automatically record each run from level start. |
| `Controls` | `ThirdPerson` | `"F5"` | Toggle third-person camera (`F5`). |
| `Controls` | `ToggleMinecraft` | `"F9"` | Full build only: toggle Minecraft integration on/off (`F9`). |
| `Minos Prime` | `WhoIsMinos` | `0` | `0` host picks, `1` random player, `2` random volunteer. |
| `Minos Prime` | `Rules` | `0` | `0` one life each, `1` shared V1 life pool. |
| `Minos Prime` | `LivesPerV1` | `3` | Lives contributed per V1 when using shared pool (`1` to `10`). |
| `General` | `BootScreenLine` | `true` | Show Killcraft/KillNet status line in ULTRAKILL's boot intro. |
| `Debug` | `Diagnostics` | `false` | Extra logging and `F8` in-level remote-player interpolation overlay. |
| `Debug` | `SimLatencyMs` | `0` | Simulated incoming state latency in ms (`0` = off). |
| `Debug` | `SimLossPercent` | `0.0` | Simulated incoming state packet loss percentage (`0` = off). |

### `[Shaders]`
| Key | Default | Description |
| --- | --- | --- |
| `Enabled` | `false` | Enable optional post-processing shader pass (requires `killcraft-shaders.bundle`). |
| `ToggleKey` | `"K"` | Key to toggle shaders in-game. |
| `Quality` | `"High"` | Preset tier: `Potato`, `Low`, `Standard`, `High`, `Very High`, `Ultra`. |
| *(Effect sliders)* | varies | `AmbientOcclusion`, `SunShadows`, `GodRays`, `Fog`, `LightShafts`, `Bloom`, `Exposure`, `Saturation`, `Contrast`, `Warmth`, `Vignette`, `Filmic`. |

### Full Killcraft Build Only (`[World]`, `[Combat]`, `[Minecraft]`, `[Discord]`)
Only active when built without `-p:KillNetOnly=true` and paired with Minecraft:
- `[World]`: `UnitsPerBlock` (`2.0`), `BlockBrightness` (`1.0`)
- `[Combat]`: `DamageToUltrakill` (`0.3`), `DamageToMinecraft` (`1.0`), `DamageByDifficulty` (`true`), `BossDamage` (`1.5`), `BossesPierceArmour` (`true`)
- `[Minecraft]`: `StartWithUltrakill` (`true`), `AskAtStart` (`true`), `Launcher` (`""`), `Arguments`, `TntFuseTicks` (`40`), `DigIntoLevels` (`false`), `FreshWorldEachLaunch` (`true`), `MobsFightEnemies` (`true`), `AlwaysThorns` (`true`), `MobsAttackYouInLevels` (`false`), `NetherEnemies` (`6`), `NetherMiniBosses` (`true`)
- `[Discord]`: `ApplicationId` (`""` = Killcraft app, `"0"` = off)

---

## In-Game `KILLNET` Menus

- **Main Menu → `PARTY`**: Create/join lobbies, copy party code, invite Steam friends, pick/vote on levels, chat, toggle mic mode (`OFF`, `PUSH TO TALK`, `OPEN MIC`, `TOGGLE TO TALK`), test mic, deafen, and cycle squad color.
- **Pause Menu (`Esc`) → `KILLNET`**:
  - **PARTY**: Squad list, per-player ping, mute, individual volume (`0%–200%`), kick / promote host / Minos Prime actions, party code, and leave button.
  - **RULES**: Host-controlled game mode (`CO-OP`, `VERSUS`, `MINOS PRIME`), Versus win condition & race scope, level voting, PvP, player collision, enemy/boss HP scaling, server list visibility.
  - **GAME**: Personal party preferences (follow host, auto-rejoin, out-of-map rescue, spatial voice, Steam Rich Presence), death spectate/revive, scoreboard & ping keys, replays toggle, and shader presets/sliders.
  - **VOICE**: Mic toggle, mode (`PUSH TO TALK`, `VOICE ACTIVATION`, `TOGGLE TO TALK`), mic test, deafen, master volume, environment FX (echo + underwater), Chat TTS (`OFF`, `OTHERS`, `EVERYONE`) + TTS `TEST` button, and per-player volumes.
  - **LOOK**: Color wheel & brightness picker for `V1'S COLOUR`, `LIGHTS`, `WINGS' GLOW`, and `METAL`, `Armour shininess` slider, party HUD toggles/scale, third-person spectating toggle, squad color, and hats.
  - **REPLAY**: Save current run immediately, open replays folder, and place timeline bookmarks.

---

## Party Chat Commands

Press `Enter` (or `T` when Minecraft is off) in a level—or use the chat box on the **PARTY** screen—to run local slash commands:

| Command | Who | Action |
| --- | --- | --- |
| `/help` (or `/?`) | Everyone | List available chat commands. |
| `/players` (or `/list`, `/who`) | Everyone | List party members, host badge, and current level. |
| `/code` | Everyone | Show the current party code and copy it to your clipboard. |
| `/clear` | Everyone | Clear your local chat history. |
| `/level <X-X \| name>` (or `/lvl`, `/map`) | Host | Load a level for the party (e.g. `/level 1-4`, `/level p-1`, `/level sandbox`, `/level cg`). |
| `/pvp [on \| off]` | Host (`on`/`off`) / Everyone (status) | Check PvP status or toggle PvP on/off. |
| `/kick <name>` | Host | Kick a matching player from the party. |

---

## Replay controls

The camera belongs to each viewer. In a shared replay, only the leader controls playback time. Each viewer can move independently, including while the replay is paused.

| Control | Action |
| --- | --- |
| C or the camera button on the timeline | Switch between the recorded player and free flight |
| Hold right mouse button | Look around in free flight. Release it to use the timeline |
| W / A / S / D | Fly forward, left, backward or right |
| R / F | Rise or descend |
| Hold Shift | Fly four times faster |
| Q / E | Return to a player and cycle through recorded views |
| H | Hide or restore the playback controls and the free camera hint |
| Space | Pause or resume the replay |
| Left / Right | Seek by five seconds. Rewinding reloads the level and keeps the free camera pose |
| Up / Down | Increase or decrease playback speed |

The free camera can pass through walls. Movement speed is independent of playback speed. The game pause menu and chat suspend camera input.

## Replays Storage

Replays are stored under **`ULTRAKILL/BepInEx/plugins/Killcraft/replays/`** (`Path.Combine(BepInEx.Paths.PluginPath, "Killcraft", "replays")`) for both KillNet and Killcraft builds so existing replays are preserved across updates:
- `*.kcr` — compressed recorded run stream (player movements, shots, enemy snapshots/deaths, world events, voice).
- `*.json` — Case File metadata (rank, time/kills/style ladders, HP timeline, bookmarks, weapon usage, user tags).
- `*.png` — thumbnail screenshot captured during the run.
