# Changelog

## 1.1.0 (2026-12-21)

**Feedback wanted.** The item breakdown is new and its judgements come from rules tuned on a small set of matches. If a rating, power spike, pro or con, or counter-item suggestion looks wrong for your game, please [open an issue](https://github.com/itzlunar97/Deadlock-Match-Report/issues/new/choose) with a screenshot and the hero you played. That feedback is how these rules get better.

- **Build & items tab** (renamed from Build & graph) with a full breakdown of your items:
  - How your build played: souls by slot against the lobby, damage dealt and taken by type, and build-wide pros and cons.
  - Power over time: your damage against the lobby in each stretch, with every purchase on the timeline and your biggest power spike marked.
  - How the enemies answered your build: damage both ways, damage their defences blocked, healing their healing reduction cut, kills, and counter items to consider.
  - A card for each item: output, output per 1,000 souls, the change after buying it, your record with it, output in each stretch, Strong / Typical / Low output against your other saved matches, buy timing, the same item elsewhere in the lobby, stats and drawbacks.
- Match overview: a "Your build" summary with best item, biggest power spike and the main thing to fix.
- Home page: "Items you build" table with games, record, win rate, buy time and output against everyone else's builds.
- Item impact can also go in the shared image (Customize > Sections in the shared image).
- Match files are now read for their damage matrix (per-source damage, healing, mitigation and healing reduction, over time).
- `tools/update-assets.ps1` keeps each item's cost, tier, class name, stats, description and upgrade parts.

## 1.0.0 (2026-12-20)

First release.

- Reads Deadlock match files from Steam's cache and keeps its own copy of every match.
- Overview home page: record, win rate, average grade, playstyle chart, win/loss history with streaks, activity calendar, results by hero, stat tables, impact per match and repeated habits.
- Match reports in four tabs (Overview, Scoreboard, Tips, Build & graph) with S to D grades, comparisons with the lobby and hover help for every stat.
- Sharing to Discord: copy the image, post through a webhook, or copy a text summary.
- Customize: eleven themes, nine editable colors, spacing, corners, font, sidebar position, scoreboard columns and shared-image sections, with undo and shareable theme codes.
- Optional download of missing matches from deadlock-api.com, sending only the match number.
- Window and taskbar icon from your Steam profile picture, and a desktop shortcut command.
