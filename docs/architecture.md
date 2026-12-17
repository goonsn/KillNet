# KillNet Architecture & Protocol Reference

KillNet is the multiplayer layer of Killcraft. It shares the same C# codebase (`Killcraft.csproj`) and runs either standalone (`-p:KillNetOnly=true`) or bundled alongside Minecraft integration.

## Multiplayer mod selection

The BepInEx 5 preloader loads `selector/` from `BepInEx/patchers/`. Its Cecil patch inserts the installer just before BepInEx's call to `Chainloader.Start` in `UnityEngine.Application`. Preparing the Harmony patch during preloader finalization can bind Unity native calls prematurely and break startup on Proton. With a custom entry point the plugin's incompatibility declarations still apply.

The Harmony transpiler filters discovery results after caching and before dependency and incompatibility checks. A plugin's `Awake` would be too late. The selector compares exact plugin GUIDs, preserves unrelated entries in the same assembly and changes only this launch. The Win32 dialog runs before Unity's frame loop. Esc, close or a dialog failure leaves all listed mods out for this launch.

## Networking Topology

### 1. Discovery & Lobbies (`src/Net/ServerList.cs`)
- Parties are **Steam Lobbies** created via Facepunch.Steamworks (`SteamMatchmaking.CreateLobbyAsync`), tagged with metadata keys (`killcraft = "5"`, `title`, `max`, `cheats`, `listed`, `code`, `name`, `level`, `players`, `pvp`, `mc`, `link`). Version 5 uses SDR. Version 4 peers use an incompatible legacy Steam transport.
- Lobby privacy (`Plugin.ListWorld`): `0` invisible/private (joinable via 8-char `code` or invite), `1` Steam friends, `2` public server list.
- `Rejoin.cs` monitors lobby membership and `SteamNet.OwnerHeardAt` / `SteamNet.ConnectionFailed` to automatically rejoin after transient drops or crashes (`InPartyNow` flag).
- `SteamPresence.cs` postfixes `SteamController.FetchSceneActivity` and watches party state in `ServerList.Frame()` to publish `steam_player_group`, `steam_player_group_size`, and level + slot count to Steam Friends Rich Presence (disabled for private lobbies).

### 2. Star Transport over Steam SDR Relays (`src/Net/SteamNet.cs`)
- Traffic uses a **star topology** through the Steam lobby owner over **`SteamNetworkingSockets`** (`VirtualPort = 41`) routed through Valve's SDR relays (no raw IP exposure):
  - Lobby owner runs `HostSocket : ISocketManager` (`SteamNetworkingSockets.CreateRelaySocket`).
  - Non-owner peers run `PeerConnection : IConnectionManager` (`SteamNetworkingSockets.ConnectRelay`).
  - On host migration (`Lobby.Owner` changes), `SyncTransport()` tears down the old role and spins up the new server socket or reconnects to the new owner automatically.
- **Framing & Delivery:**
  - Client → Owner frame: `[type:1][route:1][optional toPlayer:4][payload...]` (max 30,000 bytes).
  - Owner → Client frame: `[fromPlayerId:4][type:1][route:1][optional toPlayer:4][payload...]` (`fromPlayerId == -1` for server-originated messages `100`, `101`, `103`).
  - High-frequency state messages (`PlayerState`, `V1Body.Moves`, `EnemySync.Snapshot`, `VoiceMessage`, `MinosMode.StateMessage`) ≤ 1100 bytes use `SendType.Unreliable | SendType.NoDelay`; all others use `SendType.Reliable`.
- **Player IDs:** `SteamNet.IdOf(steamId)` hashes the 64-bit Steam ID with FNV-1a into `1..900000`, so player IDs remain stable even if lobby ownership migrates.

### 3. Room Membership & Authority Election (`src/Net/Room.cs`, `SteamNet.cs`)
- Every client periodically sends `Presence` (`1`) to `ToServer` with its current scene hash (`level`), flags (in-level, Nether, ULTRAKILL mode), scene name, and optional Minecraft UUID.
- The lobby owner groups players sharing the same `Room` key (`(level, nether)`), assigns each room an **Authority**, and broadcasts `Room` (`100`) and `Party` (`101`):
  - **Authority election (`SteamNet.Authority`):** If the lobby owner is in the room, the owner is always authority; otherwise, the member with the smallest arrival counter `Since` (tie-breaker: lowest `IdOf`) runs that room's enemies and Deathcatchers.
  - In **Co-op** (`Room.Shared == true`), enemies run on the authority and act as synchronized puppets on peers.
  - In **Versus** (`Versus.On == true`), `Room.Shared` is `false` and `Room.Ghosts` is `true`: everyone plays their own enemies while only V1 positions/actions replicate (`Versus.GhostType`).

## KillNet Message & Packet IDs

### Routes (`src/Net/KillNet.cs`)
| Route | Value | Meaning |
| --- | --- | --- |
| `ToRoom` | `0` | Broadcast to other peers in the same level |
| `ToAuthority` | `1` | Send to the current room's elected authority |
| `ToPlayer` | `2` | Unicast to a specific `int32` player ID (placed after route byte) |
| `ToServer` | `3` | Handled by the lobby owner (`SteamNet.Server`) |
| `ToEveryone` | `4` | Broadcast to all party members regardless of level |
| `ToMinecraft` | `255` | Localhost TCP link to Minecraft (full Killcraft build only) |

### Message Types
| ID | Constant / Source | Route | Purpose |
| --- | --- | --- | --- |
| `1` | `KillNet.Presence` | `ToServer` | Player level hash, scene name, flags, optional MC UUID |
| `2` | `KillNet.PlayerState` | `ToRoom` | Local V1 transform, velocity, crouch/slide/dash/slam/hook flags, active weapon |
| `3` | `V1Body.Moves` | `ToRoom` | Shoot, punch, coin toss, jump, land animation triggers |
| `4` | `Party.Kick` (`SteamNet.Kick`) | `ToServer` | Host request to kick a player ID |
| `5` | `Party.Lead` (`SteamNet.Lead`) | `ToServer` | Host request to transfer lobby ownership |
| `6` | `Party.Go` (`SteamNet.Go`) | `ToServer` | Host command to send all party members to a scene |
| `10` | `EnemySync.Snapshot` | `ToRoom` | Authority enemy positions, states, health, buffs |
| `11` | `EnemySync.Damage` | `ToAuthority` | Peer damage/hit forwarded to the room authority |
| `12` | `EnemySync.Died` | `ToRoom` | Authority enemy death + killer attribution |
| `13` | `EnemySync.Woken` | `ToRoom` / `ToAuthority` | Enemy wake/activation sync |
| `14` | `EnemySync.Reset` | `ToRoom` | Enemy/checkpoint reset sync |
| `20` | `Shots.Fired` | `ToRoom` | Projectiles, beams, coins, explosions (`KindBeam..KindBoom`) |
| `21` | `WorldSync.Broke` | `ToRoom` | Level objects & mechanics (sub-kinds `0..8`, see below) |
| `22` | `Pvp.HitMessage` | `ToPlayer` | PvP hit event (beam, melee, shot, blast, rail) |
| `23` | `Pvp.ParriedMessage` | `ToPlayer` | PvP projectile parry notification |
| `24` | `Pvp.BledMessage` | `ToRoom` | PvP blood splatter sync |
| `25` | `Pvp.ShotParriedMessage` | `ToRoom` | PvP parried shot sync |
| `30` | `Voice.VoiceMessage` | `ToEveryone` | Compressed Steam Voice audio frame |
| `31` | `Profiles.ProfileMessage` | `ToEveryone` | Steam ID, name, color, V1 body/lights/wings/metal/shininess, gun paints, code, hat |
| `32` | `Profiles.StatusMessage` | `ToEveryone` | State, HP, flags, scene, seconds, rank, difficulty, optional Int32 death ID |
| `33` | `PartyChat.ChatMessage` | `ToEveryone` | Text chat line |
| `34` | `Profiles.PingMessage` | `ToEveryone` | Latency probe timestamp |
| `35` | `Profiles.PongMessage` | `ToPlayer` | Latency probe echo |
| `36` | `Spectate.CheckpointMessage` | `ToEveryone` | Checkpoint reached notification (respawns downed teammates in the same scene) |
| `37` | `Spectate.ReviveMessage` | `ToPlayer` | Float progress, optionally followed by the target's Int32 death ID and a confirmation boolean. Only the target confirms a successful revive. Peers without a death ID use the original progress-only semantics. |
| `38` | `Spectate.LetInMessage` | `ToRoom` | Locked arena entry helper sync |
| `39` | `PvpSetting.Message` | `ToEveryone` | Host PvP toggle & damage multiplier broadcast |
| `40` | `ReplayPlayer.ControlMessage` | `ToEveryone` | Party replay playback play/pause/seek control |
| `41` | `ReplayPlayer.OfferMessage` | `ToEveryone` | Host replay metadata offer |
| `42` | `ReplayPlayer.ChunkMessage` | `ToEveryone` / `ToPlayer` | Replay `.kcr` data chunks for party watchalong |
| `43` | `ReplayPlayer.WantMessage` | `ToPlayer` | Peer request for replay chunks |
| `44` | `RemotePlayers.HeldMessage` | `ToRoom` | Held item (skull/torch/book) visibility sync |
| `45`–`50` | `SandboxSync` (`Placed..Changed`) | `ToRoom` / `ToAuthority` | Sandbox spawned blocks, props, and enemies |
| `51` | `PartyWake.WakeMessage` | `ToEveryone` | Synchronized party level start countdown/ready |
| `52`–`56` | `MinosMode` (`Settings..Attack`) | `ToEveryone` / `ToRoom` | Minos Prime asymmetric mode state and attacks |
| `57` | `LevelEvents.Message` | `ToRoom` | Trams, switches, fire, boss intro skips, cutscene votes |
| `60` | `PartyRules.Message` | `ToEveryone` | Host party rules (mode, Versus rules, level vote, HP scaling) |
| `61` | `LevelVote.Message` | `ToEveryone` | Player's level vote selection |
| `62` | `Score.Message` | `ToEveryone` | Scoreboard stats (kills, style, deaths, revives, rank) |
| `63` | `Pings.Message` | `ToRoom` | World / enemy ping marker |
| `64` | `Versus.Message` | `ToEveryone` | Versus finish time / rank / layer results |
| `65`–`66` | `PartyStyle` (`Points`, `State`) | `ToRoom` | Co-op shared party style meter events & state |
| `100` | `KillNet.Room` | Server → Peer | Assigned player ID, room authority ID, peer UUIDs, host PvP/collision/MC flags |
| `101` | `Party.PartyMessage` | Server → All | Full party member list (IDs, names, scenes, host/Nether flags) |
| `102` | `Party.GoingMessage` | Server → Peer | Host forced level change notification |
| `103` | `SteamNet.KickedMessage` | Server → Peer | Kicked-from-party notice |
| `200`–`204` | `HidePlayers`, `ChatLines.Line`, `HandLight`, `WorldMessage`, `Party.Action` | `ToMinecraft` / local | Full Killcraft ↔ Minecraft local TCP bridge only |
| `248`–`253` | `Replay` (`Input`, `Hit`, `Authority`, `Restart`, `Checkpoint`, `Mark`) | `.kcr` file only | Internal replay timeline events (not sent on wire) |

### `WorldSync.Broke` (`21`) Sub-kinds
| Sub-kind | Constant | Synced Action |
| --- | --- | --- |
| `0` | `KindGlass` | `Glass.Shatter` |
| `1` | `KindBreakable` | `Breakable.Break` |
| `2` | `KindPlaced` | Skull placed on `ItemPlaceZone` |
| `3` | `KindTaken` | Skull taken from `ItemPlaceZone` |
| `4` | `KindWave` | `ActivateNextWave` arena wave cleared |
| `5` | `KindHook` | `HookPoint` grabbed / unhooked / reached / switch pulled |
| `6` | `KindLift` | `Elevator.MoveToFloor` |
| `7` | `KindLiftTeleport` | `Elevator.TeleportToFloor` |
| `8` | `KindDeathcatcher` | `Deathcatcher.RespawnPuppets` (authority drives `Deathcatcher.Update`) |

## `KillNetOnly` (`KILLNET_ONLY`) vs Full `Killcraft` Builds

In `Killcraft.csproj`:
- Setting `-p:KillNetOnly=true` defines `KILLNET_ONLY`, sets `AssemblyName` to `KillNet`, outputs to `bin/$(Configuration)/killnet/`, and removes Minecraft-only source files (`Collision.cs`, `Combat.cs`, `Destruction.cs`, `HeldItems.cs`, `InputForward.cs`, `Launcher.cs`, `Link.cs`, `Lockout.cs`, `McAudio.cs`, `McCommand.cs`, `McSave.cs`, `MobHits.cs`, `ModeChoice.cs`, `Nether.cs`, `NetherWorld.cs`, `Overlay.cs`, `Proto.cs`, `SmileOs.cs`, `WorldRender.cs`, `OwnFolders.cs`, `DiscordRpc.cs`, `LocalLink.cs`).
- `src/KillNetOnly.cs` provides lightweight no-op stand-ins for those removed classes under `#if KILLNET_ONLY`, plus the one active helper `NetherWorld.PrefabFor(EnemyType)` (used by Minos Mode and V2 fallback skins).
- Both builds embed `design/hats/hats.bin` (`Killcraft.hats.bin`) and `design/ranks/*.png` (`Killcraft.ranks.*.png`) as assembly resources.

## `EnemySync.PathId`, Scene Caches, and Checkpoints

- **Deterministic IDs (`EnemySync.PathId`):** ULTRAKILL does not guarantee identical Unity instance IDs across clients, so `EnemySync.PathId(Transform t)` hashes `scene + "/" + PathOf(t, null)` using 32-bit FNV-1a.
- **Handling checkpoint clones:** When a `CheckPoint` resets a room, ULTRAKILL instantiates cloned rooms with `(Clone)` suffixes and keeps original templates in `CheckPoint.defaultRooms`.
  - `EnemySync.Clean(name)` strips `(Clone)` suffixes so paths match regardless of how many times each client died.
  - `EnemySync.RefreshTemplates()` records `CheckPoint.defaultRooms` GameObjects so `PathOf` appends `~kept` to template copies and keeps sibling indices stable.
  - `CheckpointsChanged()` invalidates `ids` / `byId` / `templatesAt` / `rescanAt` whenever checkpoints initialize or activate.
- **WorldSync cache (`WorldSync.Lookup`):** Caches scene `Glass`, `Breakable`, `HookPoint`, `Elevator`, and `Deathcatcher` components by `PathId` and clears caches in `LevelChanged()`, rescanning at most once per second on misses.
- **V1 Body Skinning (`src/Net/Skins.cs`):** Loads ULTRAKILL's native custom-color shaders (`ULTRAKILL-vertexlit-customcolors`, `ULTRAKILL-vertexlit-customcolors-emissive`, `ULTRAKILL-unlit-customcolors`) via Addressables, builds one cached `_IDTex` mask + neutralized `_MainTex` per source texture, and applies body, lights, wings, metal, and shininess via per-submesh `MaterialPropertyBlock` (`_CustomColor1..3`, `_EmissiveColor`).
