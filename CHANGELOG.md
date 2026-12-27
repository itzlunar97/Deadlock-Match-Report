# Changelog

## 1.7.3 (2026-12-26)

Deadlock gets an update every few days, and the app has to keep up. This version is about the time in between: what you see when the game has something new and the app doesn't know it yet. We tried it on 83 real matches with 8 heroes, 40 items and 44 abilities taken out of the app's list, as if they had just come out. A real update can still surprise us. **If something new looks wrong in one of your matches, tell us** with **More > Send feedback**, with the hero or the item and the time in the match.

New:

- **New items, abilities and heroes show up right away.** An item that came with an update used to be missing from your build, with its damage put down to "an ability", and the app said that a new hero's abilities did nothing. Now they have their proper names, which the app finds in the match and in the Deadlock on your PC, and everything they did counts. Only pictures, prices and descriptions wait for the next version of the app, and the card says so.
- **No guesses about a build with something new in it.** The app doesn't say you had no resist or no healing reduction when there's an item it doesn't know.
- **A new match that can't be read is no longer just missing.** The app says so, and that it may need an update after one of Deadlock. That also goes for a match file that lost something central, such as all damage or all deaths. The app would have shown it with made-up praise like "You didn't die at all".
- **The coach notices when the map has changed.** It knows by heart where Guardians, Walkers and Shrines stand. If an update moves them, the Macro tab now says so and gives no advice for those matches, instead of wrong advice. We tried this on 151 matches played since May 2025: with today's map there was no false alarm, and with everything 100 m off it noticed every time. It also gives no advice when what the file says about where everyone was doesn't fit the list of deaths.

Fixed:

- **Items are judged by what they do once you have them.** What an item did per minute was counted from when you bought its first part, so a cheap part bought early made a good item look weak. In our test matches, four out of ten **Low output** marks on upgraded items were only there because of that.
- **A lost connection doesn't confuse the coach any more.** When somebody loses the connection, the match file leaves that time out and goes straight on. For the app, everything after it had happened too early, and it could no longer find the deaths. One player who had died six times was told "You didn't die at all". Now everything is back at its own time, and the Macro tab says how long the file doesn't show you and how many of your deaths it can't explain.
- **A match that was called off isn't a win or a loss.** Sometimes Deadlock ends a match after about two minutes, before anyone got to fight, for example because somebody never got in. The app still gave it a result and a grade, and could even say that you carried the damage. Now it says **Called off**, and the match stays out of your record, your averages and what goes to Discord by itself.
- **Two upgrades at once aren't a sale.** With enough souls you can go from Extra Spirit straight to Boundless Spirit. The app said you had sold Extra Spirit and lost souls by it.
- **Get missing matches** and **Get new matches online for this** only work if Deadlock keeps a log, which it does with `-condebug` in its launch options. The app never told you. The Discord window and the README do now.

The Christmas event ended on 25 December. Your matches from it keep their holiday items, with names, pictures and what they do.

## 1.7.2 (2026-12-23)

For Deadlock's Christmas update, which brought 67 free items and longer breaks in Street Brawl. We tried this version on 76 matches played since then, but an event changes a lot at once. **If an item or a round looks wrong in one of yours, tell us** with **More > Send feedback**, with the hero and the time in the match.

Fixed:

- **Street Brawl rounds are back in the right place.** The break before a round used to be about 50 seconds. Since the update it can be more than a minute and a half, but the app still expected the old length. In most new matches the rounds were off, often by a minute or more. That showed on the timeline and in the macro coach, and in the round your ability upgrades were listed under. The app now works out every break from the match itself, however long it is.
- **Longer breaks don't make you look weaker.** Nobody can fight between the rounds of Street Brawl, but the app divided by the whole match. So with the new breaks the same play came out 10 to 15% lower than before, and more items were marked **Low output**. What's per minute, the time you spent dead, and how your items and abilities did now count the rounds only. Your older Street Brawl matches are counted the same way, which makes most of these numbers about a quarter higher, so old and new ones compare fairly. Only **Against everyone** still counts the whole match, because the match site does. Most of its last 30 days are from before the update, so new Street Brawl matches come out a little low there for now.
- **Free items don't count as bought.** The Broker's items cost nothing. The app still added their shop price to the souls in your build, judged when you "bought" them, and counted a loss when one made way for another.
- **An item that an enemy's White Elephant took** no longer counts as sold, and it keeps its place in your build.
- In a match that started slowly, the timeline could show objectives taken at 0:08. Those were only the ones the match didn't use, so they're gone from it.
- **The sidebar stays open when you close Customize.** In a window of the usual size it shrank to icons and stayed that way until the next start. It also comes back in full when a window that started narrow gets wider.

New:

- **All 67 holiday items have their proper names, and their cards say what they do.** They also say how each one came into your build, such as "free from the Broker at 7:05", or "came from Letter to Santa at 14:12" for the item you wished for. Every Broker item has a random downside too, but match files don't say which.
- In Standard, **Where your souls came from** includes what Scrooge's Ledger, Charity Kettle, Six Geese A-Laying and Naughty List earned.
- The Guide explains **From the Broker**.

## 1.7.1 (2026-12-23)

A small repair after another round of checks on 1.7.0, with updates from every older version, many window sizes and other regions. If something looks wrong on yours, **your report is what gets it fixed**: tell us with **More > Send feedback**, with the size of your screen if it's about the layout.

Fixed:

- **Room for your matches in a low window.** The new Weekly recap page made the sidebar longer, and in a low window, such as on a small laptop with a large display scale, there was hardly any room left for the list of matches. The pages now move closer together there. In a normal window nothing changes.
- The two dates of a week in the weekly recap now always come from the same calendar, also in regions that use another one.
- "worth about 1,0 kills" now says "kill" where a comma is the decimal sign.

## 1.7.0 (2026-12-23)

**Feedback wanted.** The app now looks at your abilities and your aim, picks out your best plays and, if you like, compares you with everyone on your hero. What an ability was worth, what counts as a highlight and which distance suits you come from new rules, and they will miss sometimes. When they do, tell us with **More > Send feedback**, with the hero and the time in the match.

New:

- **Abilities tab on every match.** What your four abilities did, and what that was worth to your team.
  - **Worth in kills:** every enemy death is shared out by who did the damage in the fight that ended it. You see which ability decided fights, not just which one had the last hit.
  - **A card for each ability** with its damage, healing and how it did over the match, and whether that was **Strong**, **Typical** or **Low output** next to your other matches.
  - **Against each enemy:** who each ability hit, and who stopped the most of it.
  - **Also there:** your part in your team's total, both teams' abilities, when you upgraded them, the enemy abilities that hurt you most, stuns and other control both ways, and everyone in the lobby side by side.
  - Your abilities are in brief on the match overview and in the shared image, and over many matches on the home page and each hero's page. There are new tips about them.
- **Aim & range tab on every match.**
  - **How well your shots land:** shots that hit heroes, headshots, accuracy, and how often the enemy hit you, next to the lobby.
  - **Where the damage happens:** what you dealt and took at each distance, so you can see where you come out ahead and where you lose.
  - **Damage lost to distance**, your **parries**, and everyone in the lobby side by side.
  - The home page and each hero's page show the same over many matches, and there are tips about parries. Aim isn't part of your grade, because guns differ too much.
- **Highlights:** double and triple kills, runs of kills without dying, fights won against more players, narrow escapes, team wipes, and coming back from 0–2. Click one in a match to watch it on the map. The best ones are on the home page, in the shared image and in the Discord text.
- **You against everyone.** Each hero's page and every match can show how you compare with everyone who played that hero in the same mode in the last 30 days. It's off until you say yes, because the numbers come from deadlock-api.com. The app sends the hero and the mode, and nothing about you.
- **Weekly recap:** a new page with your week from Monday to Sunday. Record, days, heroes, best match, highlights, habits and new personal bests, next to the week before.
- **Discord posts by themselves.** Under **More > Discord**, the app can post every new match, and a recap once a week. Both are off until you turn them on, and the app has to be open for it. **Send a test** shows whether your webhook works.
- **Matches someone left early are marked** and no longer count in your averages, personal bests and comparisons, because they say little about how you play. **Count it** brings them back with one click. The coach no longer blames you for fighting a player short after a teammate has left.

Better:

- Six more personal bests: longest kill streak, most kills at once, most damage with one ability, longest hold on enemies, best headshot rate and most parries landed.
- Search finds highlights, such as `triple kill` or `came back`, and `left` finds matches someone left early.
- Item cards show what an item takes from enemies, and use Street Brawl's own numbers for the few items that have them.
- The Guide explains the new pages and numbers, and the [README](https://github.com/itzlunar97/Deadlock-Match-Report#street-brawl-and-standard) says what the app does for Street Brawl and for Standard. Both are fully covered.

Fixed:

- **Item cards mixed up you and the enemy.** Mystic Slow said "+24% Move Speed" as if it made you faster, and Inhibitor's cut to the enemy's damage was listed as your own drawback. They now say "Enemies: -24% Move Speed" and "Enemies: -30% Damage". More than 40 items were affected.
- Items of the holiday event have readable names. Before, some were shown as a code such as `upgrade_yule_log`.
- Distances and speeds on item cards had their unit twice, as in "+2mm Sprint Speed".

## 1.6.2 (2026-12-22)

**Feedback wanted.** This version is about safety. We tested every part of the app again, tried to break it, and closed the gaps we found. We don't know of anyone who ran into them. If a match no longer opens, a message looks odd, or the app does something you didn't ask for, tell us with **More > Send feedback**.

Safer:

- **A damaged or made-up match file can't use up your PC's memory any more.** A small file could claim to hold millions of entries, and the app believed it. Now it refuses such files at once. And a number that can't be real, such as a death a thousand years into a match, no longer stops a page from drawing.
- **The app takes Windows' own files only from the Windows folder.** Before, a file with the right name lying next to the exe, for example in Downloads, could be loaded instead.
- **Stricter connections.** They always use TLS 1.2, are never passed on to an unencrypted address, and stop when an answer is larger than it should be. A downloaded match is only accepted if it's the one you asked for.
- **Updates only come from this project's own pages,** and the update window can't lead anywhere else.
- **Steam names can't do tricks.** A name can't put a link, a mention or formatting into the Discord text, and very long names or ones with invisible characters are tidied up.

More private:

- **`errors.txt` leaves out more:** Steam account numbers, match numbers and webhook addresses, besides your Windows user name. That makes it safer to attach to a report.
- The [README](https://github.com/itzlunar97/Deadlock-Match-Report#privacy) now says exactly what Post to Discord sends and what saved match files contain.
- When you start the app with `--demo`, which replaces every name for screenshots, a saved picture no longer gets the match number as its name.

Fixed:

- Settings and matches are safely on the disk before an older file is replaced, so a power cut can't leave you with neither.
- If the app's folder was deleted while the app was open, every later check for new matches failed. Now the app makes a new folder.
- Switching back to the app reads the game's log only when it has changed.

## 1.6.1 (2026-12-22)

**Feedback wanted.** The map on the Macro tab didn't match the game, and now it does. If something on it still isn't where you know it, or a replay looks odd, tell us with **More > Send feedback** and give the time in the match.

Better:

- **The Macro tab now shows the game's own minimap.** The app reads it from your Deadlock folder and changes nothing there. Streets, buildings and walls are where you know them, and when Valve updates the picture, so does the app. The old map was drawn from footsteps as if both halves were the same, and they aren't.
- **Lanes in their colors,** yellow, blue and green, and objectives in the game's symbols: a diamond for a Guardian, a double one for a Walker or a shrine, and half a ring for the Patron. Dark ones have fallen.
- In Street Brawl, the view of a round shows more of the side lanes and less of the empty space next to them.
- Without the game on your PC, the app still draws its own map, now with both halves as they are.

Fixed:

- **Objectives stand exactly where they do in the game.** Some marks were up to 20 metres off, and the two shrines in each base were swapped.
- Time at objectives is measured from those places, so a macro grade can move by a point or two.
- In the view of a single round, an advantage that began while you were at your base drew a stray line across the page, and its replay started without you in the picture.

## 1.6.0 (2026-12-22)

**Feedback wanted.** The app now has a macro coach, and it judges decisions: where you were, who was with you, and what your team did with an advantage. Its rules were tuned on 25 matches, most of them Street Brawl, so it will sometimes call a good play bad. When it does, tell us with **More > Send feedback** and give the time it points at.

New:

- **Macro tab on every match.** Macro is everything besides aim and abilities. Match files record where every player was, second by second, and the app now reads that.
  - **A macro grade** against this lobby, and the five parts behind it: fighting with numbers, being where it happens, avoiding bad deaths, using an advantage, and staying on the map.
  - **Your coach:** what to work on first, each with what happened, one thing to try and the times to look at, plus your team's biggest missed chance and what you did well.
  - **What happened where:** your deaths and your team's advantages on a map. Pick one to replay the seconds before it, with both teams' positions and health, and read what decided it.
  - **Your fights by the numbers** (more of you, even or outnumbered), **where your time went**, and everyone in the lobby ranked by macro. Click a player for their breakdown.
  - **Street Brawl:** every round with its lane, who had more players up and when, who fell first, and how many were left at the end. The coach knows that waiting to respawn takes about twice as long once a round passes three minutes.
  - **Standard:** players up over the whole match, where your souls came from, and how many you carried unspent.
- **Macro tips** in every report: fighting outnumbered or a player down, going back in too soon, getting caught alone, starting fights hurt, falling first, dying late in a round, advantages not used, and being dead when objectives fall. **Watch again** next to a tip opens that moment on the map.
- **Your macro** and **How you die** on the home page: the same five numbers over all your matches, and what your deaths have in common.
- Any macro mistake can be your **focus**. The **Heroes** page shows how much of your fighting you do outnumbered, and the **Guide** explains every macro term.
- The shared image has a **Macro** section, which you can move or switch off under Customize. The Discord text includes the grade.
- **Back to your side:** a link next to the hero's name when you're looking at another player.

Better:

- "Missing from kills" and "Died more than most" now say whether it was about where you were or about the fights themselves.
- "Caught alone" now checks every death. Before, it skipped the ones where it had lost track of a player.
- A new section in the shared image takes a sensible place even if you've changed the order.

Fixed:

- **Your text size was forgotten when you closed the app,** and didn't travel with theme codes.
- A grade could disagree with the number next to it: an impact of 59.6 showed as "B 60". It's an A now.
- The Heroes page said late deaths always cost the most. In Street Brawl the wait to respawn starts over each round, so that's only true late in a round. The page and the Guide now say so.
- Match files with a damaged team number or a death off the map no longer break a page.

## 1.5.0 (2026-12-21)

**Feedback wanted.** The whole app looks and moves differently now, and the new Heroes page judges how you play a hero. If something is harder to find or read than before, or it calls something a weakness and you disagree, tell us with **More > Send feedback**.

A new look:

- **Redesigned from top to bottom.** Hero portraits lead every page, and in a match your hero gloats after a win and looks beaten after a loss. Color is kept for heroes, results and awards, so the numbers stand out.
- **One sidebar for everything:** the pages at the top, your matches below, grouped by day with that day's record. Make it slim to leave only icons; in a narrow window it does that by itself. This replaces the hidden match list.
- **Its own title bar, menus and dialogs** in your theme, smooth scrolling, and highlights on everything you can click.
- **New default theme, Noir, and typeface, Figtree,** which comes with the app. If you chose your own colors or font, they stay. The old default is still there as **Carbon**.
- Tooltips start with a heading, and the ones on charts are easier to read.
- The activity calendar shows the number of games on each day, and the grade sits on a dial with the lobby average marked.
- With no matches yet, the app shows three steps to get your first one.
- `Ctrl+1` to `Ctrl+5` open the pages, `Alt+Left` or the mouse's back button leaves a match, and the window opens where you left it.
- The download is larger, about 6 MB, because of the portraits.

New:

- **Heroes page** on the home page: one hero in depth, written to be understood without knowing the stats. Click a hero on the Overview, or pick one at the top of the page.
  - **In short:** what you're best and weakest at, what to fix first, what differs between your wins and losses, and whether you're improving.
  - **Your numbers, and what they mean:** every stat explained in a sentence and compared with the lobby and with other people who played the same hero. If a number is low for everyone on that hero, the page says so instead of blaming you.
  - **What keeps going wrong, and what to try:** repeated mistakes with an explanation, one thing to try, your record with and without them, and a link to the latest match. Lane and farm mistakes are counted against Standard games only.
  - When you deal your damage, when and how you die, your usual build in buying order, enemy heroes, and the main lesson from each game.
  - Every page says how far to trust it, based on how many games you have. Under three games it doesn't judge you at all.
- **Your focus:** pick one mistake to work on, from the home page or a hero's page. After every match the app tells you whether you avoided it, and keeps score of the matches since you chose it.
- **Last session:** how your latest sitting went next to your usual level, with your best match and what came up most.
- **Time filter:** see the home pages for all time, the last 30 or 7 days, or only the last session. Copy image and Post to Discord share whatever you've picked.
- **Against your usual:** the match overview compares the match with your average on the same hero and mode, once you have three other games.
- **Guide page:** every grade, number and mistake the app talks about, explained in plain words in one place.
- Copy image, Post to Discord and Copy as text work on the Heroes page too.

Better:

- **Faster with many matches.** With 600 saved, the home page draws about three times as fast, and match files are read on several processor cores at startup.
- "What keeps going wrong" (before: "Keeps coming up") no longer lists filler tips from good matches, counts lane and farm mistakes against Standard games only, and explains each mistake when you point at it.
- Healing is no longer marked good or bad on the match overview, because it mostly follows from your items.
- Page Up, Page Down, Home, End and the arrow keys scroll the page.
- Damaged match files are always skipped cleanly, tested with tens of thousands of corrupted ones.

## 1.4.0 (2026-12-21)

**Feedback wanted.** What counts as a fight, and which records are worth keeping, are our first guess. If a fight is missing from your timeline or a personal best seems wrong or pointless, tell us with **More > Send feedback**.

New:

- **Timeline tab** on every match: the kill lead from start to finish, with objectives, your kills and deaths, and your items on the same clock. In Street Brawl each round is shaded by who won it.
- **Fights:** deaths close together are grouped into fights, showing who won, whether you died first and which objective it led to.
- **Players page** on the home page: your record and grade with each Steam friend and without them, and which enemy heroes you beat or lose to.
- **Personal bests page** on the home page: your best numbers in each mode, what they beat, and the match behind each one.
- A match that sets a new personal best says so on its overview, in the shared image and in the Discord text. This starts once you have six matches in a mode.

Better:

- `Ctrl+Tab` also switches between the home pages.

Fixed:

- A long "Main thing to fix" ran into the edge of its card.

## 1.3.0 (2026-12-21)

**Feedback wanted.** The item ratings changed in this version. If one looks wrong for your game, tell us with **More > Send feedback**; the form now fills in your version for you.

New:

- **Search your matches** (`Ctrl+F`) by hero, mode, won or lost, grade, month, friend or match number. "graves won" works.
- **Copy this page as an image** (`Ctrl+Shift+C`) copies the tab you're looking at, for the item details the shared report leaves out.
- The home page can be **posted to Discord** and copied as text, like a match.
- **Right-click a match** to open it, copy its ID or remove it from the list and your totals. More > Bring back removed matches undoes it.
- `Ctrl+S` saves as PNG, and `F1` lists every shortcut.

Better:

- **Easier to read.** Small text is larger, secondary text is brighter in every theme, and letters are evenly spaced. The app now uses the Bahnschrift font that comes with Windows; your colors and layout stay as they were.
- **Text size** (Small, Medium, Large) is a new choice under Customize, next to Font. Pick Segoe UI and Small to get the old look back.
- **Shared images are about a third of the height**, so they can be read in Discord. They keep the build verdict and leave the item cards to Copy this page. Hints about hovering and clicking are gone from them.
- **Fairer item ratings.** Items whose effect isn't recorded, such as Escalating Exposure and Counterspell, are no longer called Low output. "Usual" is now the middle result instead of the average, so one huge game doesn't skew it.
- Tiny amounts of stopped healing no longer count as something your build did well.

Fixed:

- With no matches saved yet, your first one didn't appear when you switched back from Deadlock.
- Clicks on the match list were ignored while the app was checking for new matches.
- Settings and match files can no longer be left half-written by a crash or a full disk, and a damaged match file is replaced when a good copy turns up.
- Opening the app twice now brings the first window forward; two copies could overwrite each other's settings.
- Signing in to another Steam account, or a friend changing their name, is picked up without a restart.
- After an unexpected error the app keeps running when it can, and writes the details to `errors.txt` on your PC (More > Open data folder).

## 1.2.0 (2026-12-21)

**Feedback wanted.** Tell us what's wrong, confusing or missing with **More > Send feedback**, which opens the feedback form on GitHub. Every report makes the grades, tips and item ratings better.

- **Automatic updates.** The app asks once whether to check GitHub for new versions when it starts. A new version shows what's new, with Update now, Skip this version and Later. Updates are checked against GitHub's published SHA-256 checksum before they replace the exe, and the app restarts on the new version with your matches and settings untouched.
- New in the **More** menu: Check for updates, Automatic updates on or off, What's new, Send feedback, and the version you're running.
- Releases are now built, tested and published by GitHub Actions when a version tag is pushed, with a `.sha256` checksum file beside the exe.
- Version 1.1.0 and older can't update themselves: download 1.2.0 once by hand.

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
