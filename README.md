# Deadlock Match Report

A small Windows app that turns the Deadlock match files Steam already keeps on your PC into a clear report: a grade for every player, how you did against the lobby, what went well, what to work on, and a profile page across all your matches. Reports copy or post straight to Discord.

**[Download the latest version](https://github.com/itzlunar97/Deadlock-Match-Report/releases/latest)**: one 3 MB `.exe`, nothing to install.

![A match report: grade, key stats against the lobby, top tips and both teams](docs/images/match-overview.png)

## Contents

- [Getting started](#getting-started)
- [Your overview](#your-overview)
- [Match reports](#match-reports)
- [Sharing to Discord](#sharing-to-discord)
- [Make it yours](#make-it-yours)
- [How players are judged](#how-players-are-judged)
- [Privacy](#privacy)
- [Building from source](#building-from-source)

## Getting started

1. Download `DeadlockMatchReport.exe` from [Releases](https://github.com/itzlunar97/Deadlock-Match-Report/releases/latest) and run it. Windows may say the app is from an unknown publisher, because it isn't signed: choose **More info > Run anyway**.
2. In Deadlock, open your profile and click a match in your match history. Steam saves that match's stats on your PC.
3. Switch back to the app. The match appears in the list on the left.

The app keeps its own copy of every match, so they stay after Steam clears its cache. Matches you played but never opened show up as **Get missing matches**, which can fetch them from [deadlock-api.com](https://deadlock-api.com) if you allow it (see [Privacy](#privacy)).

**More > Create desktop shortcut** adds a desktop shortcut that uses your Steam profile picture as its icon. Right-click it and choose **Pin to taskbar** to keep it there.

## Your overview

The home page sums up every match you have saved. Filter it by mode at the top.

![Overview: record, playstyle, win/loss history, activity calendar and results by hero](docs/images/home.png)

- **Record, win rate, average grade and KDA ratio** at a glance.
- **Playstyle:** six roles, each your average against the rest of the lobby. The dashed ring is the lobby average; your strongest role is highlighted.
- **Win / loss history:** a running net-wins line with your best win streak and worst loss streak marked. Click any point to open that match.
- **Activity calendar:** one square per day. The dot grows with the games you played and shows whether the day went mostly wins, mostly losses or even.
- **Results by hero:** sort by net wins, win rate, grade or games played.

<details>
<summary>Further down the page: stat tables, impact per match and repeated habits</summary>

![The full overview page](docs/images/home-full.png)

</details>

## Match reports

Every match has four tabs. `Ctrl+Tab` switches between them, and hovering over any stat, heading or chart point explains it.

| Overview | Scoreboard |
| --- | --- |
| ![Match overview tab](docs/images/match-overview.png) | ![Scoreboard tab](docs/images/scoreboard.png) |
| A grade from S to D, eight key stats each compared with the lobby ("44% above avg"), the top tips and both teams. | Both teams with impact, K/D/A, kill participation, damage, objectives, healing and more. The best value in each column is underlined. Click any player to see the match from their side. |

| Tips | Build & graph |
| --- | --- |
| ![Tips tab](docs/images/tips.png) | ![Build and graph tab](docs/images/build-graph.png) |
| What went well and what to work on, with the numbers behind each point: getting burst down, dying to the same enemy, no healing reduction against a big healer, quiet stretches worth rewatching, and lane and farm advice in Standard matches. | Hero damage over time against the lobby (souls against your lane opponents in Standard), and your final build in the order you bought it. |

## Sharing to Discord

![The image the app shares](docs/images/discord-image.png)

- **Copy image** (`Ctrl+C`), then paste into any channel or DM with `Ctrl+V`.
- **Post to Discord** sends the image straight to a channel through a webhook. Set one up under **More > Discord webhook**: in Discord, open channel settings > Integrations > Webhooks > New Webhook > Copy Webhook URL. Anyone with that URL can post to the channel, so keep it private; the app stores it encrypted for your Windows account.
- **More > Copy as text** gives a short summary in Discord formatting, and **Save as PNG** saves the image.

The shared image is one page with everything on it. Choose which sections it includes, and in what order, under Customize. Players who aren't your Steam friends are shown by hero only.

## Make it yours

**Customize** opens a panel that changes the app and the shared image together, live.

![Customize panel with the Neon theme](docs/images/customize.png)

- Eleven themes, including two light ones and a color-blind-friendly one, or set any of the nine colors yourself with a picker or hex code. The panel warns you when a color gets hard to read.
- Spacing, corner style, font, and where the match list sits (left, right or hidden).
- Which scoreboard columns to show, and which sections go into the shared image.
- **Undo** (`Ctrl+Z`) steps back through changes; **Reset all** can itself be undone.
- **Copy theme code** gives a line of text a friend can paste into their own Customize panel.

## How players are judged

Everything is measured against the other players in the same match.

- **Impact** is 50 for an average player in that lobby. It weighs damage, kill participation, staying alive, objective damage, ally healing and, in Standard, souls; the exact weights are printed under the scoreboard.
- **Grades:** S is 72 and up, A 60, B 48, C 38, D below that.
- **MVP, 2nd and 3rd** are Valve's own awards from the match file.
- Street Brawl skips farm and lane advice, because everyone gets the same souls.

Heroes have different jobs, so treat a low number as a prompt to look, not a verdict.

## Privacy

- The app reads Deadlock match files from Steam's cache and your Steam friends' names from Steam's own files, all on your PC. It never writes to the Steam folder.
- **Get missing matches** and **Add match by ID** are the only things that go online. They ask first, then send only the match number to deadlock-api.com, a community site not run by Valve.
- Settings, saved matches and the encrypted webhook live in `%LOCALAPPDATA%\DeadlockMatchReport`. Delete that folder to reset the app.

## Building from source

`build.ps1` compiles the app with the C# compiler that ships with Windows; there is nothing to install. `build.ps1 -Test` also builds and runs the tests.

The first build downloads hero and item names and icons from deadlock-api.com into `assets\pack.zip`. After a patch adds heroes or items, run `tools\update-assets.ps1` and build again.

---

Not affiliated with or endorsed by Valve. Deadlock and its hero and item artwork belong to Valve. Released under the [MIT License](LICENSE).
