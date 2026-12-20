# Step Plaza

Small multiplayer walking game for the OctoLabs task. Players join a shared plaza, walk around and
collect coins. Steps are tracked per player and synced live, with a weekly leaderboard, a team step bar
that levels up, a daily Top Walker and a weekly champion.

Built with Unity 6000.3.11f1 (URP), Netcode for GameObjects 2.14.0, Unity Transport 2.7.5, Multiplayer Services 2.6.0 (Lobby + Relay),
the Input System and UI Toolkit.

## Demo video

I recorded the demo on one laptop with one keyboard, so only one player moves at a time. The two windows
are separate clients in the same online room: while one player walks, the other window shows it live, and
each player walks up to the other so the position sync is visible on both screens. Midway one player leaves
(shown as offline on the other screen) and rejoins. F9, the demo time skip (see below), is used to show the
daily Top Walker and the weekly champion without waiting for midnight.

## Setup

### Running the build (no Unity needed)

The Windows build is in `Builds/Windows`. There are a few batch files in `Builds/` to make testing easier:

- `StartDemo.bat` starts a server and two clients (Alice and Bob). This is the quickest way to see it working.
  The server has the demo time skip turned on (F9, see below).
- `StartServer.bat` starts a dedicated server only (headless, logs to the console).
- `StartClient.bat Sam` opens another client called Sam. Add an IP to join a server on another PC,
  e.g. `StartClient.bat Sam 192.168.1.20`.
- `ResetProgress.bat` wipes the saved progress, useful before recording a demo.

### Playing with friends (rooms)

1. Send your friends the `Builds/Windows` folder (zipped).
2. Run `StepPlaza.exe` and open the **Host a room** tab. Type your name, a room name (e.g. `Sam's Plaza`)
   and a password (or leave it empty for an open room), then click **Create room**.
3. Tell your friends the room name and password. They open **Join a room**, type their own name,
   the room name and the password, and click **Join room**.

Room names aren't case sensitive and only one open room can have a name. A wrong or missing password is
turned away with a message. The top bar shows the host the room name with a **Copy** button.

Rooms work over the internet with no IP address, port forwarding or firewall setup (Unity Lobby + Relay,
see Connecting below). Without internet, **Create room** falls back to a local game and the top bar shows
the host's IP instead; on the same network (or the same PC, `127.0.0.1`) type that IP in the room box.
The password still applies.

**Server only** (Host tab) runs the room without a player in it.

Command line flags: `-server`, `-host`, `-client`, `-name <name>`, `-ip <address>`, `-port <port>`
(default 7777), `-room <room name>` (a `-server` / `-host` opens that room, a `-client` joins it instead
of using the IP), `-password <password>`, `-devtools` (allows the F9 time skip on that server / host).
For example `StepPlaza.exe -server -batchmode -nographics -room "Night Walkers" -password walk123`.
The batch files use IPs, so they also work offline.

Every client needs a different name. For LAN play by IP, allow `StepPlaza.exe` through the Windows firewall
on the server PC (UDP 7777).

### Running in the Editor

1. Open the project in Unity 6000.3.11f1 and open `Assets/_Project/Scenes/Plaza.unity`.
2. Press Play and click **Host** (or **Join** if a build is already running as the server).
3. For a second client in the Editor use Window > Multiplayer > Multiplayer Play Mode.

`StepPlaza > Build Plaza Scene` rebuilds the scene, prefabs, materials and settings from code if anything
gets messed up.

## Controls

- **WASD / arrows / left stick**: move
- **Space / gamepad south button / orange on-screen button**: add one simulated step
- **Leave** (top left): disconnect and go back to the menu
- **F9**: demo time skip, moves the server to the next day (only if the server / host was started with
  `-devtools`, or in the Editor). Used to show the daily and weekly awards without waiting for midnight.

## Features

- **Multiplayer**: any number of players in the same plaza. Each one gets their own colour and a name tag,
  and you see everyone move in real time.
- **Online / offline**: the leaderboard shows a green or grey dot and "last seen" time for offline players.
  The activity feed shows when people join, leave or come back.
- **Steps**: counted on the server and synced to everyone (see below). The leaderboard shows each
  player's steps this week and all time, with the team totals at the bottom.
- **Points**: the weekly score. 1 point per step, +50 per gold coin, and +100 for everyone online when the
  team levels up. The leaderboard is ranked by points this week (then steps this week, all-time steps,
  name). A coin is worth about 7 seconds of walking, so going after coins beats just walking in circles.
- **Weekly reset**: every Monday (UTC) everyone's points and steps this week go back to 0. All-time
  steps, coins collected, streaks and badges are kept.
- **Game mechanic**: gold coins (they respawn somewhere else) and a team step bar everyone fills
  together. When it fills the team levels up and the next goal is bigger (500, then 1,000, then
  1,500...). It goes back to level 1 every day.
- **Daily Top Walker**: at midnight UTC, whoever walked the most steps that day gets announced and earns
  the Top Walker badge (the badge once, the win count every time).
- **Weekly Champion**: at the end of Sunday (UTC), whoever has the most points that week gets the Weekly
  Champion badge and a gold crown on their avatar for the next week, and starts that week with
  500 points. Their nameplate and leaderboard row also say Champion. If nobody plays the next week the
  crown just goes away.
- **Progress is saved**: lifetime / daily / weekly steps, coins, colour, last position, the team level
  and who has the crown. There's also a daily streak, badges (first 100 steps, coin collector,
  1,000 steps, 3-day streak, Top Walker, Weekly Champion) and a "welcome back" card when you rejoin.
- **Disconnect / rejoin**: if a client loses connection it retries on its own (10 tries, 3 s apart).
  Rejoining with the same name gives you back your stats, colour and position. If a client crashes,
  others see it go offline after about 10 s.

### About the steps

There's no real step sensor, so **all steps are simulated** (the brief allows this). They come from two places:

1. **Walking in game.** The server checks how far each avatar moved: 0.7 m = 1 step. It's capped at about
   1.3x walking speed, so teleporting or speed hacks don't really earn anything.
2. **The step button** (Space). Each press asks the server for +1 step. The server only accepts it from the
   player who owns the avatar, with a 0.15 s cooldown.

These are kept separate all the way through. Each leaderboard row shows "N moved · N button", and the
leaderboard header and the HUD both say the data is simulated. The total, team total and daily goal use the sum.

For a real phone pedometer you would read the Input System `StepCounter` sensor and report it through the
same server path (`IPlayerActivitySink.ReportWalkedSteps`). Sync and UI wouldn't need to change.

## Architecture

The scripts are split into assemblies, and each one only depends on the ones below it:

- **Bootstrap**: `GameBootstrap` creates the services and views and wires up their events.
- **Presentation**: UI Toolkit views, camera, avatar animation, coin animation, sounds and particles.
  These only listen to events and never change game state.
- **Networking**: `SessionService` (start / stop / reconnect), `WorldServer` (server rules),
  `PlayerRegistry`, `WorldChannel`, `PlayerAvatar`, `CoinField` and `NetworkObjectPool`.
- **Persistence**: `JsonProgressRepository` saves progress to a JSON file.
- **Core**: plain C# with no netcode: `PlayerRoster`, `StepCounter`, `LeaderboardRanker`, badges, streaks,
  `DailyChallenge` and `GameConfig`. This is the part covered by the unit tests.

### Client vs server

The server owns all shared state. Clients only own their own movement.

| Data | Who writes it | How it syncs |
|---|---|---|
| Avatar position / rotation | Owning client (so movement feels responsive) | `NetworkTransform`, owner authority, interpolated |
| Steps | Server, from the avatar's movement | `NetworkList<NetPlayerState>` in `PlayerRegistry` |
| Step button | Client asks, server checks owner + cooldown | `Rpc(SendTo.Server)` |
| Name, colour | Server (during connection approval) | `NetworkVariable<AvatarIdentity>` |
| Online / offline | Server (connect / disconnect callbacks) | `NetPlayerState.IsOnline` |
| Coins | Server spawns them and checks pickups | Pooled `NetworkObject`s, pickup effect is an RPC to everyone |
| Team bar (level, progress) | Server | `NetworkVariable<TeamChallengeState>` |
| Day / week steps, crown | Server | `NetPlayerState` (leaderboard) and `AvatarIdentity.IsChampion` (crown on the avatar) |
| Badges, level up, Top Walker, Champion | Server | One-off RPCs (toast + sound) |
| Welcome back stats | Server | `Rpc(SendTo.Owner)` to the joining player |
| Saved progress | Server | JSON file, see below |

Progress is saved to `stepplaza-progress.json` in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Step Plaza\`,
on join and leave, every 5 s if something changed, and on shutdown. It writes to a temp file first and
then swaps it in, so a crash can't corrupt it.

### Events and per-frame code

State changes are pushed, never polled: the roster, team challenge and session raise C# events,
`WorldServer` turns them into network state or RPCs, and the views redraw when `NetworkList` /
`NetworkVariable` change events or RPC events arrive. Every subscription is removed in `Dispose` /
`OnDestroy`. The only per-frame code is things that really change every frame: movement, step
sampling (every 0.2 s), the coin pickup distance check, camera, nameplates and animation. Time-based
things use timers: coin respawns (`Awaitable.WaitForSecondsAsync`), autosave and the midnight check,
and the leaderboard's "last seen" text (every 30 s).

### Coin pooling

Coins are never instantiated or destroyed during play. `NetworkObjectPool` is registered as Netcode's
prefab handler for the coin prefab at startup, on the server and on every client. When the server
despawns a picked-up coin, every machine deactivates its copy and keeps it; the respawn reuses it.
Twelve coins means twelve objects for the whole session, also across leaving and hosting again.

### How a step gets to everyone

1. `PlayerMotor` moves the avatar on the owner's machine and `NetworkTransform` sends the position.
2. On the server, `PlayerActivity` samples the position every 0.2 s and `StepCounter` turns distance into steps.
3. `WorldServer` updates the `PlayerRoster` (lifetime, today and this week) and the `DailyChallenge`.
4. `PlayerRegistry` writes the new state into the `NetworkList`.
5. On every client, `PlayerRegistry` raises `RosterChanged` / `PlayerJoined` / `PlayerLeft` and the UI redraws.

No polling and nothing needs refreshing by hand.

### Daily and weekly awards

The server checks for a new UTC day whenever steps come in and every 5 s (`WorldServer.CheckRollover`).
On a new day it gives yesterday's Top Walker award, and on Monday it also picks last week's champion. The
picking itself is plain C# in `PlayerRoster.AwardTopWalker` / `AwardWeeklyChampion`, so it's unit tested.
The last handled day is saved, so if the server was off over midnight it still hands out the missed
awards when it starts.

**Demo time skip.** Pressing F9 sends a request to the server. If the server allows it (`-devtools` or the
Editor) it adds one day to its clock offset and runs the same midnight logic straight away. The offset is
saved so the stored days stay consistent, and the team bar shows "DEMO TIME: +N days" so it's clear the
date is simulated. To show the awards: walk a bit, press F9 for Top Walker, keep pressing until it's
Monday for the Weekly Champion and the crown. `ResetProgress.bat` puts the clock back to normal.

### Connecting

`SessionService` is a small state machine: Offline, Connecting, Online, Reconnecting, Failed. The menu,
banner and HUD just react to its `StatusChanged` event. It connects either through Unity Relay or directly
by IP.

- **Rooms** (`OnlineRooms`): the host signs in anonymously (Unity Authentication, a separate profile per
  running copy so two windows on one PC are two players), gets a Relay allocation and join code, and
  lists a Lobby named after the room with the join code attached and the room name indexed for search.
  It sends a heartbeat every 15 s and deletes the lobby when the game stops. A joiner looks the room up
  by name, reads the code, and joins the Relay. Players never see the code. Only the host is a lobby
  member, players join the game itself.
- **Password**: never stored online. The client sends name + password in the connection data and the
  server's approval check (`RoomLock`) compares it, so it covers room and IP games the same way. It's
  checked before the name, so a stranger can't find out who is online.
- `JoinTarget` (Core, unit tested) decides whether what was typed is a room name or an IP.
- A room client that drops looks the room up again on every reconnect try, so it also finds a host that
  restarted the room.

Connection approval sends the player's name, and the
server rejects empty or duplicate names (or a full server) with a message shown to the player.

## Art

Everything is generated rather than hand-placed:

- Models (avatar, coin, fountain, trees, benches, lamps, etc.) come from a Blender script,
  `Tools/Blender/build_models.py`, which exports `Assets/_Project/Art/StepPlazaModels.fbx`:

  ```
  "C:\Program Files\Blender Foundation\Blender 4.5\blender.exe" --background --factory-startup --python Tools/Blender/build_models.py -- Assets/_Project/Art/StepPlazaModels.fbx
  ```

- The scene is built by `StepPlaza > Build Plaza Scene` (layout, colliders, lighting, fog, post-processing).
- The walk animation is procedural (`AvatarView`). One stride is two steps, so it matches the counter, and
  because it only uses the synced transform, remote players animate too.
- The coin / badge / goal sounds are generated in code (`FeedbackEffects`).

## Testing

The game rules have EditMode unit tests (Window > General > Test Runner > EditMode > Run All). They cover step counting (including
speed hack and jitter cases), roster join / leave / rejoin, colours, leaderboard order, launch options,
streaks, badges, team levels, week keys, points from steps and coins, the Top Walker / Weekly Champion picks, the Monday points reset,
room names and passwords, telling a room name from an IP, and saving / loading.

Things I tested by hand with the Windows build:

- Dedicated server + two clients: different colours, live movement, steps, coins and badges all sync.
- Killed a client: it showed as offline on the other one after ~10 s. Rejoined and got the same colour,
  stats and position back.
- Killed and restarted the server: both clients reconnected by themselves and progress was still there.
- Hosted a room with a password and joined from other processes: the right password got in (room name
  typed in lower case), a wrong one got "Wrong password.", no password got "That room needs a password.",
  an unknown room and a second host taking the same name both got a clear message.

## Limitations

- The player name is the identity. The room password keeps strangers out, but anyone in the room using
  your name while you're offline gets your progress. A per-player account would fix this.
- One server and one JSON file. Fine for a demo, but a real version would need a database or Cloud Save.
- Rooms need the host to stay online: Relay forwards traffic but the host's machine is still the
  server, so if the host leaves the game ends. Relay and Lobby's free tier has usage limits.
- If the host's game crashes, its room stays listed for about 30 s, until Lobby notices the missing
  heartbeat. Joining it in that time says the room has closed, and the room name can't be reused yet.
- The password is sent inside the encrypted Relay connection, but a local IP game uses plain UDP.
- No real step sensor, all steps are simulated.
- Days, streaks and weeks use UTC dates. Without `-devtools` the daily and weekly awards only happen
  at real midnight UTC.
- The time skip trusts whoever presses F9 when `-devtools` is on. It's only meant for demos, don't
  turn it on for a real server.
- Players from saves made before the weekly leaderboard start at 0 steps this week.
- Movement is owner-authoritative, so a cheater could walk through walls. They still can't get steps
  faster than walking speed.
- The Editor and the build use the same save file. Run `ResetProgress.bat` for a clean start.
