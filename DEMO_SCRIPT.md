# 2–3 minute demo video: shot list

Before recording: run `Builds/ResetProgress.bat`, then `Builds/StartDemo.bat`. Put the Alice and Bob windows
side by side, with the server console visible behind them. OBS or Xbox Game Bar (Win+Alt+R) both work.

| Time | Show | Say |
|---|---|---|
| 0:00–0:15 | Both windows on the welcome card | "Step Plaza: a multiplayer walking game. A dedicated server and two players on one PC." |
| 0:15–0:45 | Walk Alice, then Bob. Point at the nameplates and the leaderboard on both screens. | "Each player has their own colour. Steps come from in-game movement, counted on the server and synced to everyone live. Here's the leaderboard and team total." |
| 0:45–1:05 | Press Space a few times. | "There's no phone sensor, so all steps here are simulated, and the leaderboard says so. Each row splits movement steps from step-button presses." |
| 1:05–1:25 | Walk Alice over coins. Show the sparkle and score on both screens. Keep walking until the team bar fills and levels up. | "Every step is a point, and coins are worth 50, so they're worth the detour. Points decide the weekly race. There's also a team step bar: when it fills the team levels up and everyone online gets 100 points." |
| 1:25–1:50 | Press F9 once: "Top Walker" toast. Keep pressing F9 until Monday: the crown appears on the winner and the leaderboard says CHAMPION. Point at "DEMO TIME" on the bar. | "Every day the top walker gets a badge, and every Monday the week's points leader wins the crown, and everyone's points (and weekly steps) reset to 0 for the new week. F9 is a demo time skip so I don't have to wait for midnight." |
| 1:50–2:10 | Close Bob's window. Wait for "Bob went offline" and the grey dot on Alice's screen. Reopen with `StartClient.bat Bob`. | "Disconnects show up for everyone. When Bob comes back he gets his colour, stats and position back, and a 'Welcome back' card." |
| 2:10–2:30 | Close the server console, then restart `StartServer.bat`. Both clients show "Reconnecting…", then come back. | "Even if the server restarts, clients reconnect on their own and all progress is saved: streaks, badges, lifetime steps." |
| 2:30–2:45 | Optional: Leave, open **Host a room**, create "Demo Room" with a password. In another window, **Join a room** with a wrong password ("Wrong password."), then the right one. | "Friends can play over the internet too: the host names a room and sets a password, others join with the room name and password. No IP or port forwarding." |
| 2:45–3:00 | Show the README architecture table (or the folder structure). | "The server owns all shared state. Clients only own their movement. Pure game rules live in a Core assembly covered by unit tests." |
