# Step Plaza

A small multiplayer walking game. Players join a shared plaza, walk around and collect coins. Steps are tracked per player and synced live to everyone, with a weekly leaderboard, a team step bar that levels up, a daily Top Walker and a weekly champion.

Built with Unity 6000.3.11f1 (URP), Netcode for GameObjects 2.14, Unity Transport, Multiplayer Services (Lobby + Relay), the Input System and UI Toolkit.

## Demo video

The demo was recorded on one laptop with one keyboard, so only one player moves at a time. The two windows are separate clients in the same online room: while one player walks, the other window shows it live, and each player walks up to the other so the position sync is visible on both screens. Midway one player leaves (shown as offline on the other screen) and rejoins. F9, the demo time skip, is used to show the daily Top Walker and the weekly champion without waiting for midnight.

## Running it (Windows, no Unity needed)

Unzip the folder. Inside it:

- **StartDemo.bat** starts a server and two players (Alice and Bob) on one PC. This is the quickest way to see it working, and F9 day skip is turned on.
- **Play (F9 day skip).bat** starts the game with the day skip allowed. `Windows\StepPlaza.exe` starts it without.
- **StartServer.bat** starts a dedicated server only (no window, logs to the console).
- **StartClient.bat Sam** opens another player called Sam. Add an IP to join a server on another PC, e.g. `StartClient.bat Sam 192.168.1.20`.
- **ResetProgress.bat** wipes the saved progress for a clean start.

If Windows shows "Windows protected your PC", click **More info → Run anyway** (the game isn't signed).

## Playing online (rooms)

1. One player opens **Host a room**, types their name, a room name and a password (or leaves it empty for an open room), and clicks **Create room**.
2. The others open **Join a room**, type their own name, the same room name and password, and click **Join room**.

Rooms work over the internet with no IP address, port forwarding or firewall setup, using Unity Lobby + Relay. Room names aren't case sensitive, a wrong or missing password is turned away with a message, and every player needs a different name. Without internet, Create room falls back to a local game and shows the host's IP to join with instead.

## Controls

| Key | Action |
|---|---|
| WASD / arrows / left stick | Walk (0.7 m = 1 step) |
| Space / orange button | Add one simulated step |
| ? | Help panel |
| Hide / Show | Hide or show the leaderboard |
| Leave (top left) | Disconnect and go back to the menu |
| F9 | Skip to the next day (only when started with `-devtools`) |

## Features

- **Multiplayer:** any number of players in the same plaza. Each one gets their own colour and name tag, and everyone sees everyone move in real time.
- **Online / offline:** the leaderboard shows a green or grey dot and a "last seen" time for offline players. The activity feed shows when people join, leave or come back.
- **Steps:** counted on the server and synced to everyone. The leaderboard shows each player's steps this week and all time, with team totals at the bottom.
- **Points:** 1 point per step, +50 per gold coin, and +100 for everyone online when the team bar levels up. The leaderboard is ranked by points this week. A coin is worth about 7 seconds of walking, so going after coins beats walking in circles.
- **Team step bar:** everyone fills it together. When it fills, the team levels up and the next goal gets bigger. It resets every day.
- **Daily Top Walker:** at midnight UTC, whoever walked the most that day is announced and earns the Top Walker badge.
- **Weekly Champion:** at the end of Sunday, the player with the most points that week gets the Weekly Champion badge, a gold crown on their avatar for the next week and a 500 point head start.
- **Weekly reset:** every Monday everyone's points and steps this week go back to 0. All-time steps, coins, streaks and badges are kept.
- **Badges and streaks:** first 100 steps, coin collector, 1,000 steps, 3-day streak, Top Walker and Weekly Champion, plus a "welcome back" card when you rejoin.
- **Saved progress:** steps, coins, colour, last position, team level and the crown are saved, so leaving and rejoining with the same name brings everything back.
- **Reconnecting:** if a client loses connection it retries on its own. If a client crashes, the others see it go offline after about 10 seconds.

## About the steps

There's no real step sensor, so all steps are simulated. They come from two places:

1. **Walking in game.** The server checks how far each avatar moved: 0.7 m = 1 step. It's capped near walking speed, so teleporting or speed hacks don't earn anything.
2. **The step button (Space).** Each press asks the server for +1 step. The server only accepts it from the player who owns the avatar, with a short cooldown.

The two are kept separate all the way through. Each leaderboard row shows "N moved · N button", and the HUD and leaderboard say the data is simulated. A real phone pedometer could report through the same server path without changing the sync or the UI.

## Architecture

- **The server owns all shared state.** Clients only own their own movement (owner-authority `NetworkTransform`), so walking feels responsive.
- **Server rules:** the server turns movement into steps, checks coin pickups, and runs the team bar, the daily and weekly awards and saving.
- **Syncing:** shared state uses `NetworkList` / `NetworkVariable`, and one-off events (badges, level ups, awards) use RPCs. The UI reacts to change events, so nothing is polled and nothing needs a manual refresh.
- **Coin pooling:** coins are never created or destroyed during play. A pool registered as Netcode's prefab handler reuses the same objects on the server and every client.
- **Connecting:** a small state machine (Offline, Connecting, Online, Reconnecting, Failed) drives the menu and HUD. Rooms use Unity Relay and Lobby; the password is never stored online and is checked by the server when a player connects.
- **Saving:** the server saves progress to a JSON file on join, leave, every few seconds when something changed, and on shutdown. It writes to a temp file first so a crash can't corrupt the save.
- **Code structure:** scripts are split into assemblies: Core (plain C# game rules, no netcode), Networking, Persistence, Presentation and Bootstrap. Each one only depends on the ones below it.

## Testing

The game rules in Core are covered by EditMode unit tests: step counting (including speed hack and jitter cases), roster join / leave / rejoin, leaderboard order, points, badges, streaks, team levels, Top Walker and Weekly Champion picks, the Monday reset, room names and passwords, and saving / loading.

Tested by hand with the Windows build:

- A server with two clients: colours, live movement, steps, coins and badges all sync.
- Closing a client shows it as offline on the other one. Rejoining brings back the same colour, stats and position.
- Restarting the server: both clients reconnect by themselves and progress is still there.
- Rooms with passwords: the right password gets in, and a wrong or missing password, an unknown room, or a room name already in use each get a clear message.

## Limitations

- The player name is the identity (no accounts). The room password keeps strangers out.
- One server with one JSON save file. A real version would need a database or cloud save.
- In online rooms the host's machine is the server, so the game ends if the host leaves.
- Days and weeks use UTC. Without `-devtools` the awards only happen at real midnight.
- Movement is owner-authoritative, so a cheater could walk through walls (but can't earn steps faster).
- The F9 time skip is for demos only.

## Tools used

I used **MCP for Unity** with **Claude** (an AI assistant) to help with repetitive tasks during development, such as running the unit tests, making builds, and debugging (for example tracking down why players sometimes spawned inside the fountain). The MCP for Unity editor package was only used during development and is not part of the final project or build.
