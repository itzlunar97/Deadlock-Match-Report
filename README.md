# Deadlock Match Report

A small Windows app that turns the Deadlock match files Steam already keeps on your PC into a clear report: a grade for every player, how you did against the lobby, what went well and what to work on, a macro coach that replays your deaths on the game's own map, and a profile page across all your matches. Reports copy or post straight to Discord.

**[Download the latest version](https://github.com/itzlunar97/Deadlock-Match-Report/releases/latest)**: one 6 MB `.exe`, nothing to install.

![A match report: grade, key stats against the lobby, top tips and both teams](docs/images/match-overview.png)

## Contents

- [Getting started](#getting-started)
- [Your overview](#your-overview)
- [Pick a focus](#pick-a-focus)
- [Finding a match](#finding-a-match)
- [Match reports](#match-reports)
- [The macro coach](#the-macro-coach)
- [Sharing to Discord](#sharing-to-discord)
- [Make it yours](#make-it-yours)
- [How players are judged](#how-players-are-judged)
- [Updates](#updates)
- [Feedback](#feedback)
- [Privacy](#privacy)
- [Building from source](#building-from-source)

## Getting started

1. Download `DeadlockMatchReport.exe` from [Releases](https://github.com/itzlunar97/Deadlock-Match-Report/releases/latest) and run it. Windows may say the app is from an unknown publisher, because it isn't signed: choose **More info > Run anyway**.
2. In Deadlock, open your profile and click a match in your match history. Steam saves that match's stats on your PC.
3. Switch back to the app. The match appears in the list on the left.

The app keeps its own copy of every match, so they stay after Steam clears its cache. Matches you played but never opened show up as **Get missing matches**, which can fetch them from [deadlock-api.com](https://deadlock-api.com) if you allow it (see [Privacy](#privacy)).

**More > Create desktop shortcut** adds a desktop shortcut that uses your Steam profile picture as its icon. Right-click it and choose **Pin to taskbar** to keep it there.

The app is a single portable exe. Keep it in a folder of its own rather than in Downloads: Windows lets some files change how the program next to them starts, and Downloads is where stray files end up. It updates itself (see [Updates](#updates)).

## Your overview

The sidebar holds every page and every match, grouped by day. **Overview** sums up all the matches you have saved, and the switches under the banner filter it by mode and time.

![Overview: sidebar with pages and matches, record, last session, focus, playstyle and win/loss chart](docs/images/home.png)

- **Record, win rate, average grade and KDA ratio** at a glance.
- **Playstyle:** six roles, each your average against the rest of the lobby. The dashed ring is the lobby average; your strongest role is highlighted.
- **Wins and losses:** a running net-wins line with your best win streak and worst loss streak marked. Click any point to open that match.
- **Activity:** one square per day with the number of games. The color says whether the day went mostly wins, mostly losses or even, and gets stronger the more you played.
- **Heroes:** sort by net wins, win rate, grade or games played. Click a hero for the full breakdown.
- **Your macro** and **How you die:** where and when you fight over all your matches, and what your deaths have in common.

<details>
<summary>Further down the page: macro, stat tables, impact per match and repeated habits</summary>

![The full overview page](docs/images/home-full.png)

</details>

### Heroes: one hero in depth

![Heroes page: summary, numbers with explanations and comparisons](docs/images/heroes.png)

Pick a hero to see how you play it, in plain words:

- **In short:** what you're best and weakest at, what to fix first, what differs between your wins and losses, and your trend.
- **Your numbers, and what they mean:** each stat is explained in a sentence, then compared with the lobby and with other people who played the same hero in your matches. A support's low damage is marked **Hero norm**, not a mistake.
- **What keeps going wrong, and what to try:** mistakes that come back, what they mean, one thing to try, your record with and without them, and the latest match to look at.
- **The rest:** when in a match you deal damage and die, your usual build, enemy heroes, and the main lesson from each game.

The page says how far to trust it. Under three games on a hero it shows the numbers without judging them, because one match can swing an average a lot.

<details>
<summary>The full Heroes page</summary>

![The full Heroes page](docs/images/heroes-full.png)

</details>

### Players and personal bests


| Players | Personal bests |
| --- | --- |
| ![Players page](docs/images/players.png) | ![Personal bests page](docs/images/personal-bests.png) |
| Your record and average grade with each Steam friend, next to your matches without one, and the enemy heroes you beat or lose to by kills and deaths. Only your Steam friends are named. | Your best numbers in each mode, what they beat, and the match behind each one. Click one to open it. |

A match that sets a new personal best says so on its overview, in the shared image and in the Discord text, once you have six matches in that mode.

## Pick a focus

![Last session and focus cards on the home page](docs/images/focus.png)

A report full of tips is hard to act on, so pick one. The home page suggests the mistakes that come up most in your last 20 matches; choose **Focus on this** there, on a hero's page or in "What keeps going wrong".

From then on, every match says whether you avoided it, and the focus card keeps score: a tick or a cross for each match, and how often it happened before you chose it. After five matches it tells you whether it's working.

Next to it, **Last session** sums up your latest sitting: record, grade next to your usual level, best match and what came up most. The **time filter** above the cards limits every home page to the last 30 days, 7 days or that session, and **Copy image** then shares just that.

New to the numbers? The **Guide** page explains every grade, stat and mistake in plain words.

## Finding a match

Type in the search box above the match list (`Ctrl+F`). Every word has to fit: `graves won`, `standard lost`, `december`, a friend's name or a match number.

Right-click a match to open it, copy its ID, or **remove it from the list** and your totals. **More > Bring back removed matches** undoes that.

## Match reports

The banner shows your hero gloating after a win and beaten after a loss. Every match has six tabs. `Ctrl+Tab` switches between them, **Alt+Left** goes back to the page you came from, and hovering over any stat, heading or chart point explains it.

| Overview | Scoreboard |
| --- | --- |
| ![Match overview tab](docs/images/match-overview.png) | ![Scoreboard tab](docs/images/scoreboard.png) |
| A grade from S to D, eight key stats each compared with the lobby ("44% above avg"), your macro in brief, the top tips and both teams. With three other games on the hero, it also shows the match against your usual. | Both teams with impact, K/D/A, kill participation, damage, objectives, healing and more. The best value in each column is underlined. Click any player to see the match from their side. |

| Tips | Build & items |
| --- | --- |
| ![Tips tab](docs/images/tips.png) | ![Build and items tab](docs/images/build-items.png) |
| What went well and what to work on, with the numbers behind each point: getting burst down, dying to the same enemy, no healing reduction against a big healer, quiet stretches worth rewatching, and lane and farm advice in Standard matches. **Watch again** on a macro tip replays the moment. | Hero damage over time against the lobby (souls against your lane opponents in Standard), your final build in the order you bought it, and how each item played. |

### Timeline

![Timeline tab: kill lead, objectives, deaths, items and fights](docs/images/timeline.png)

- **Kill lead** from start to finish, with objectives, your kills and deaths, and your item purchases on the same clock. Street Brawl rounds are shaded by who won them.
- **Fights:** three or more deaths close together. Each shows who won, what you did, whether you died first and the objective it led to.

Match files don't say when a Street Brawl round started, so the app works it out from when objectives fell. It can be a few seconds off.

### How your build played

The Build & items tab reads the match's own damage and healing records to show what your items actually did:

- **How your build played:** where your souls went (weapon, vitality, spirit) next to the lobby's split, what your hero damage came from, what hit you, and the build's pros and cons. For example: a weapon-heavy build when most of your damage was spirit, mostly spirit damage taken with no spirit resist, no healing reduction against a big healer, or souls lost by selling.
- **Power over time:** your hero damage in each stretch of the match against the lobby average, with every purchase placed on the same timeline, so you can see which items were power spikes.
- **How the enemies answered your build:** for each enemy, damage both ways, how much of your damage their resist, barriers and abilities stopped, how much of your healing their healing reduction cut, and kills both ways. It names the counter items that would have helped, such as resist shred when enemy spirit resist ate your damage.
- **A card for every item:**
  - **Four numbers:** total output, output per 1,000 souls (with its rank in your build), how your damage changed in the stretch after buying it, and your record in games with it.
  - **Output in each stretch** of the match, plus a comparison with the same item in your other saved matches: **Strong**, **Typical** or **Low output**.
  - **Pros and cons:** what it measurably did (damage, killing blows, healing, regen, enemy healing stopped), whether you bought it earlier or later than usual, whether you got more from it than others who built it in the same lobby, its headline stats, its built-in drawbacks, and whether it fit how the match went.

The match Overview tab shows the build in brief: best item, biggest power spike and the main thing to fix. The home page adds **Items you build**: each item's games, record, win rate, usual buy time and output compared with everyone else's builds of it.

Comparisons get better the more matches you keep. Items whose effect isn't recorded on its own (plain stat items) are judged by how the match went.

## The macro coach

Macro is everything besides aim and abilities: where you are, who is with you, and what your team does with an advantage. Match files record every player's position and health once a second. The **Macro** tab turns that into a grade, advice and replays.

![Macro tab: the grade, its five parts and the coach's advice with times to watch](docs/images/macro.png)

- **Your macro:** a grade against this lobby and the five parts behind it: fighting with numbers, being where it happens, avoiding bad deaths, using an advantage, and staying on the map.
- **Your coach:** what to work on first. Each point says what happened, gives one thing to try, and has the times to look at. Below that are your team's biggest missed chance and what you did well.
- **What happened where:** [the map](#the-map) of your deaths and your team's advantages, with a replay of each.

### The map

![A whole Standard match on the game's minimap: lanes, objectives and ten numbered moments, next to the list that explains them](docs/images/macro-map.png)

This is the game's own minimap, with your base at the bottom. It marks your deaths, and the times your team had two or more players extra. The numbers match the list, and the colors say how each one went: red for a death that came down to position or timing, grey for a fair fight, yellow for an advantage your team didn't use, and green for one it did.

- **Lanes and objectives look the way you know them.** A small diamond is a Guardian, a double one a Walker or a shrine, and half a ring the Patron. In Standard, dark ones had fallen by the end.
- **Part of the match:** the buttons above the list narrow it to the first 10 minutes, 10 to 25, or after that. In Street Brawl you pick a round, and the map zooms in on its lane.
- **Replay:** pick a moment on the map or in the list, then press play or click anywhere on the time bar. You see where both teams were, their health, how many were near you and who fell. Below the map it says what decided it, with one thing to try.

![In a Street Brawl match, round 4 is picked, then a death in it, and the 15 seconds before that death play on the map](docs/images/macro-replay.gif)

A **bad death** is one that came down to where or when you fought: outnumbered, alone, already hurt, a player down, or staying after the numbers had turned. The others are fair fights, and the coach doesn't count those against you.

### Further down the tab

- **Your fights by the numbers:** how often you fought with more players, even or outnumbered, and how those fights ended for you and for everyone in your saved matches.
- **Where your time went:** fighting, at objectives, on the move or waiting to respawn, next to the lobby's average.
- **Round by round** in Street Brawl: the lane, who had more players up and when, who fell first, and how many were left when the round ended. Three minutes into a round, waiting to respawn starts to take about twice as long, and the coach takes that into account.
- **Players up** and **Where your souls came from** in Standard: the same over the whole match, plus your income by source and the souls you carried unspent.
- **Macro in this lobby:** everyone ranked. Click a player for their breakdown.

<details>
<summary>The full Macro tab</summary>

![The full Macro tab](docs/images/macro-full.png)

</details>

The coach also shows up elsewhere: tips get a **Watch again** button, any macro mistake can be [your focus](#pick-a-focus), and the shared image and Discord text include the grade.

It has limits. It sees positions and health, not what you could see, what your team agreed on, or whether a death was worth it. Matches of one against one have no macro grade.

## Sharing to Discord

![The image the app shares](docs/images/discord-image.png)

- **Copy image** (`Ctrl+C`), then paste into any channel or DM with `Ctrl+V`.
- **Post to Discord** sends the image straight to a channel through a webhook. Set one up under **More > Discord webhook**: in Discord, open channel settings > Integrations > Webhooks > New Webhook > Copy Webhook URL. Anyone with that URL can post to the channel, so keep it private; the app stores it encrypted for your Windows account.
- **More > Copy this page as an image** (`Ctrl+Shift+C`) copies the tab you're on, such as the full item breakdown.
- **More > Copy as text** gives a short summary in Discord formatting, and **Save as PNG** (`Ctrl+S`) saves the image.
- All of these work on the home page too, to share your overview.

The shared image is one page with the scoreboard, tips, macro, chart, build and build verdict. Choose which sections it includes, and in what order, under Customize. Players who aren't your Steam friends are shown by hero only.

## Make it yours

**Customize** opens a panel that changes the app and the shared image together, live.

![Customize panel with the Neon theme](docs/images/customize.png)

![The overview in four themes: Blackout, Forest, Rose and Daylight](docs/images/themes.png)

- Twelve themes, including two light ones and a color-blind-friendly one, or set any of the nine colors yourself with a picker or hex code. The panel warns you when a color gets hard to read.
- Text size, font, spacing, corner style, and where the sidebar sits (left, right, or slim with icons only). In a narrow window it goes slim on its own.
- Which scoreboard columns to show, and which sections go into the shared image.
- **Undo** (`Ctrl+Z`) steps back through changes; **Reset all** can itself be undone.
- **Copy theme code** gives a line of text a friend can paste into their own Customize panel.

## How players are judged

Everything is measured against the other players in the same match.

- **Impact** is 50 for an average player in that lobby. It weighs damage, kill participation, staying alive, objective damage, ally healing and, in Standard, souls; the exact weights are printed under the scoreboard.
- **Grades:** S is 72 and up, A 60, B 48, C 38, D below that.
- **Macro** uses the same letters, and 50 is again this lobby's average. Fighting with numbers counts for 28%, avoiding bad deaths for 24%, and being where it happens, using an advantage and staying on the map for 16% each. In the 25 matches it was tuned on, it told winners from losers about as well as impact did.
- **MVP, 2nd and 3rd** are Valve's own awards from the match file.
- Street Brawl skips farm and lane advice, because everyone gets the same souls.

Heroes have different jobs, so treat a low number as a prompt to look, not a verdict.

## Updates

From version 1.2.0 the app keeps itself up to date:

- The first time it starts, it asks whether to **check for updates automatically**. If you say yes, it looks at this project's latest release on GitHub when it starts (at most every six hours).
- When there's a newer version it shows what's new, with **Update now**, **Skip this version** and **Later**.
- **Update now** downloads the new exe, checks it against the SHA-256 checksum GitHub publishes for the file, puts it in place of the old one and restarts. A download that doesn't match is deleted and nothing changes. Your matches and settings aren't touched.
- **More > Check for updates** checks right away, and **More > Update automatically** turns the automatic check on or off.
- If the app is in a folder it can't write to (such as Program Files), it opens the download page instead.

Version 1.1.0 and older don't have the updater, so download 1.2.0 once by hand.

## Feedback

**Your feedback decides what this app becomes.** The macro coach in 1.6.0 is new, and its judgements come from rules tuned on 25 matches, most of them Street Brawl. The item ratings (Strong / Low output, power spikes, counter-item suggestions) are built the same way. They will be wrong sometimes, and the only way to find out where is for players to say so.

Please [open an issue](https://github.com/itzlunar97/Deadlock-Match-Report/issues/new/choose) when:

- the coach calls a death bad and you know it was worth it, or misses one that wasn't,
- a pro, con or tip doesn't match what happened in the game,
- an item is rated Strong or Low output and that seems off,
- a counter-item suggestion makes no sense for your hero,
- something is hard to read, confusing or missing,
- or the app crashes or a match won't load.

A screenshot (the app's **Copy image** works), the hero you played and the time in the match help a lot. Ideas for new features are just as welcome.

## Privacy

- The app reads Deadlock match files from Steam's cache, your Steam friends' names from Steam's own files and the minimap from the Deadlock folder, all on your PC. It never writes to the Steam or Deadlock folder.
- **Get missing matches** and **Add match by ID** ask first, then send only the match number to deadlock-api.com, a community site not run by Valve.
- **Update checks** (only if you allow them, or when you choose **Check for updates**) ask GitHub for the latest release and send nothing about you. Like any website, deadlock-api.com and GitHub see your IP address.
- **Post to Discord** sends the image and a short text to the webhook you set, and nowhere else. Both can show your Steam name and those of friends who were in the match.
- Those three are the only connections the app makes. There is no sign-up, no advertising and no tracking, and it never asks for a password.
- Settings, your focus, saved matches and the encrypted webhook live in `%LOCALAPPDATA%\DeadlockMatchReport`. Close the app and delete that folder to start over (**More > Open data folder**). Saved matches are the game's own files and hold the account number of everyone who played, so think twice before you pass one on.
- If something goes wrong, the details are written to `errors.txt` in that folder. The app never sends it anywhere. It leaves out your Windows user name, Steam account numbers, match numbers and the webhook, so it can go with a report. Have a look at it first if your folders carry names you would rather not share.

## Building from source

`build.ps1` compiles the app with the C# compiler that ships with Windows; there is nothing to install. `build.ps1 -Test` also builds and runs the tests.

The first build downloads hero and item names, icons and portraits from deadlock-api.com into `assets\pack.zip`. After a patch adds heroes or items, run `tools\update-assets.ps1` and build again.

The map on the Macro tab comes from each player's own Deadlock folder (`src/GameMap.cs`), so it always matches the version of the game they play. Without the game, or for a match that doesn't fit its map, the app shows `assets\map.png` instead. That one holds no game art: `tools\make-map.ps1` draws it from where players walked in the matches saved on your PC, all added together. When Valve moves lanes or objectives, correct them in `Ground` (`src/Macro.cs`) and run it again.

**Publishing a release:** set the version in `src/AssemblyInfo.cs`, add a `## 1.2.0 (date)` section to `CHANGELOG.md`, commit, then push a tag such as `v1.2.0`. GitHub Actions checks that the tag, the version and the changelog agree, builds and tests the app, and publishes the release with the exe, its checksum and notes taken from the changelog. Every copy of the app with automatic updates turned on then offers it.

---

Not affiliated with or endorsed by Valve. Deadlock and its hero and item artwork belong to Valve. Released under the [MIT License](LICENSE). The app uses the [Figtree](https://github.com/erikdkennedy/figtree) typeface under the [SIL Open Font License](assets/fonts/OFL.txt).
