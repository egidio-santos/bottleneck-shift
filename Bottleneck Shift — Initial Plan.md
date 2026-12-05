# Bottleneck Shift — Initial Plan

Dec 5, 2026 · @Egidio

Revised on Dec 5, 2026 after a design session of 45 questions. Everything under "Game rules" was decided in that session.

## Start here next session

1. **Quantum spike, one week at most.** Work through Photon's Sports Arena Brawler sample, and end by changing it from one camera per local player to one shared camera for all local players. No game code before this is done.
2. **Core simulation sketch for the first prototype.** Stations, Machines, Totes, Part states, Setup and Run timers, the Order schedule and the money counters as Quantum ECS components and systems, using the words in `GLOSSARY.md`.
3. **First prototype** in a clean Quantum project, not in the sample's code. Its scope is under "Roadmap".

Whether step 2 comes before or after step 1 was not decided. Step 2 is paper work and needs no Unity.

Quantum support and all Quantum samples are available. Use support for what the sample does not answer, for example how to model a Tote held by a Worker.

## Where things are written

| File | Holds |
| --- | --- |
| `GLOSSARY.md` | The 32 terms of the game. Use these words in code, docs and conversation, and none of the words listed under "Avoid". |
| `docs/adr/0001-quantum-from-first-prototype.md` | Why all gameplay is in Photon Quantum 3 from the first prototype. |
| `docs/adr/0002-costs-come-from-the-simulation.md` | Why no rule subtracts money as a penalty. |
| This plan | Concept, game rules, tech stack, roadmap, open items. |

Nothing is committed yet. `GLOSSARY.md`, `docs/adr/` and this plan are untracked files.

## Concept

Bottleneck Shift is an Overcooked-style co-op game set on a factory floor. Players release raw material, do Setups, start Runs and carry Totes between Machines to ship Orders and reach each Shift's Profit target.

- **Name:** Bottleneck Shift. It means a work shift, and the Bottleneck shifting to a new Machine once the old one is fixed.
- **Players:** 1 to 4, in any mix of local and online, for example 2 on one couch plus 2 online. Solo play is one Worker.
- **Local play:** all local players share one screen and one camera. This must work from the first prototype, for test sessions at home. One viewport per player stays an optional extra for floors too large for one camera. No such floor is planned.
- **Online play:** a hard requirement at launch.
- **Platform:** PC through Steam. Xbox is parked, see "Parked: Xbox".
- **Team:** solo developer, working as an individual.
- **Theme:** teaches ideas from Eliyahu Goldratt's *The Goal* (Theory of Constraints) through play.
- **Audience:** co-op party players who have never heard of Goldratt come first. People who work in manufacturing, and trainers running workshops, come second. Every mechanic stays true to TOC so the game holds up in front of a plant manager.

## Game rules

The core lesson: shipped Throughput is what scores, and keeping every Machine busy only piles up Inventory.

**Core loop:** read the upcoming Orders → Release raw material into a Tote → carry the Tote along its Route → do a Setup when the Part type changes → start the Run → carry the finished Tote on → ship before the due time.

### What limits output

- The Machine is always the designed Bottleneck. The players' hands never are.
- A Run continues on its own once started. Setups and carrying need a Worker.
- Every Shift gives the team more total labor than the Bottleneck needs, so a busy Worker is a choice. Peak moments can still be frantic.
- The Bottleneck is never labelled on the floor. The team finds it by watching where Totes pile up, and the Shift report names it afterwards.

### Shifts and Chapters

- A Shift runs on a fixed clock and ends when the clock does. There is no early finish. Starting value: 5 minutes.
- Each Shift has three Profit targets worth 1, 2 and 3 stars. One star passes the Shift and is reachable by hard work. Three stars need the Shift's lesson.
- The four Chapters are Identify, Exploit, Subordinate and Elevate, in that order.
- Chapters 1 to 3 have fixed floors. From the Elevate Chapter on, the team buys Upgrades during the Shift and the Bottleneck moves while they play. That covers the fifth focusing step, Repeat.
- A straight-chain tutorial Shift early in Chapter 1 shows delays piling up down a line of Machines.
- The number of Shifts per Chapter is decided after the first playtests.

### Workers

- Workers block each other. No walking through a teammate.
- A Worker has a short dash.
- A Worker carries one Tote and can set it down anywhere on the floor.
- No throwing in the first prototype.

### Totes, Batches and Release

- Parts move only in Totes. A Tote holds Parts of one type in one state, up to a fixed limit. Starting value: 6.
- The raw material rack is unlimited. Each button press adds one raw Part to the carried Tote and pays for it.
- Totes are not split or merged after filling. The Batch size is chosen at the rack.
- No rule stops over-release. Pacing Release to the Bottleneck is the team's own discipline.
- Later Shifts mark a Buffer zone on the floor in front of the Bottleneck as a visual cue for when to Release more.

### Machines

- A Machine holds one Tote. A Worker sets the Tote on it and starts the Run with a button press.
- A Run processes every Part in the Tote, one Process time per Part.
- Process time is rolled for each Part within a range shown on the Machine, for example 4 to 8 s.
- The finished Tote stays on the Machine and leaves it Blocked until a Worker carries the Tote away.
- A Setup is needed only when the Machine changes from one Part type to another.
- A Setup is one Worker holding the interact button at the Machine for the Setup time. Progress pauses when the Worker lets go. A second Worker gives no speed-up in the first prototype.
- Each Part type has a Route, for example saw → mill → oven. In the first Shifts every Route passes the Bottleneck. Later Shifts add Part types whose Route skips it.

### Defective Parts

- Each Machine has a fixed chance of making a Defective Part.
- The flaw is hidden until Inspection at the inspection bench.
- A Defective Part can still be run through later Machines, which wastes their time.
- The shipping dock rejects Defective Parts.
- Inspection is optional and costs Worker time.

### Orders

- An Order is a quantity of one Part type with a due time, for example "6 × flange, due 3:00".
- Each Shift has a fixed Order schedule, the same on every attempt. The team sees the next Orders before they arrive.
- The team cannot decline an Order.
- The shipping dock takes any Tote of finished Parts and counts the good ones toward the oldest open Order of that Part type. An Order of 6 can arrive as two Totes of 3.
- An Order pays when it is complete. Extra Parts stay at the dock as Inventory for the next Order of that type.
- An Order pays full price until its due time. After that the price falls steadily to zero, and at zero the Order is cancelled.
- The Order schedule scales with player count. The floor layout does not.

### Money

The score is money, not points.

- **Net profit** = Throughput − Operating expense − Write-off.
- **Throughput** = sales price of shipped Parts − their raw material cost.
- **Operating expense** = a wage per Worker per second + power per second + Carrying cost per second for each Part in Inventory.
- **Write-off** = the raw material cost of everything still on the floor when the Shift ends. The Shift report shows it as its own line, for example "Material left on the floor: −€340".
- Raw material is paid for at Release. The team's balance may go negative.
- No rule subtracts money for an idle Bottleneck, for over-release or for clutter. Those costs come from lost sales, Carrying cost, the Write-off and Totes blocking Workers. See ADR 0002.

### Upgrades

- Available in the Elevate Chapter.
- Each Machine offers one Upgrade per Shift at a price shown on the Machine.
- An Upgrade shortens that Machine's Process time range by a fixed share.
- The team can Upgrade any Machine. The game says nothing when the money goes to a Machine that is not the Bottleneck.
- An Upgrade can be bought only when the balance covers its price. The price counts against Net profit.
- A floor is tuned so the second-slowest Machine sits inside one Upgrade step of the slowest. That is what makes the Bottleneck move.

### Utilization, Shift report and Mentor

- The HUD shows a Utilization figure over each Machine during the Shift. It is bait: players chase a visible number.
- The Shift report shows Net profit line by line, Utilization per Machine, how long the Bottleneck stood idle or Blocked, and which Machine was the Bottleneck.
- The Mentor appears only between Shifts and asks one question chosen from that Shift's report, for example "Which Machine had Totes waiting in front of it the longest?" The Mentor never gives the answer.
- The Mentor is an original character. Characters, names and text stay original, with an "Inspired by Eliyahu Goldratt's *The Goal*" credit. The concepts are free to use.

### How each Theory of Constraints idea is taught

| Idea | In the game |
| --- | --- |
| One constraint limits output | Each Shift has one Bottleneck. An Upgrade on any other Machine leaves shipments flat. |
| Five focusing steps | The four Chapters, with Repeat as the Bottleneck moving inside an Elevate Shift. |
| Exploit the constraint | An idle or Blocked Bottleneck ships less. Inspection just before the Bottleneck saves its time. A Worker stationed there keeps it from waiting on a Setup. |
| Drum-buffer-rope | Release has no rule. Over-release costs Carrying cost, Write-off and floor space. The Buffer zone is the cue. |
| Throughput, Inventory, Operating expense | The Net profit formula. Utilization on the HUD against Net profit in the Shift report. |
| Dependent events and fluctuations | Process time rolled per Part. The straight-chain tutorial Shift. |
| Setups and batch size | Setup on a change of Part type. Batch size chosen at the rack. |
| Parts that skip the bottleneck | Routes that skip the Bottleneck are easy to overproduce while paying Orders wait behind it. |
| Socratic mentor | The Mentor's one question per Shift. |

### Online sessions

- The host opens a room. Friends join by Steam invite or a room code.
- Joining is allowed only between Shifts.
- If a player drops during a Shift, their Worker stands still, the Order schedule stays as it started, and the player can reconnect to the same Worker.
- Steam Remote Play Together is the fallback for playing couch co-op over the internet while Quantum online play matures.
- Bots are a testing tool only. There are no bot teammates at launch.

### Look and language

- 3D low-poly with a fixed angled overhead camera.
- The simulation runs on a 2D plane with Quantum 2D physics. Height is visual only.
- A cartoon version of a real shop: exaggerated Workers and animations, Machines that are recognisable and follow the simulation's rules. No slapstick that breaks a Machine.
- On screen, use real shop words (setup, run, scrap). Keep jargon such as "DBR" and "T/I/OE" off the screen.
- English only until phase 4. All on-screen text sits in string tables from the first day so German can be added without touching code.

## Design rules for couch play

- [ ] **Controller first:** Unity Input System, controls designed for a gamepad. Mouse and keyboard are an extra.
- [ ] **TV-readable UI:** size text and UI for a TV at about 3 m.
- [ ] **One controller per player:** track local players by input device from the start.
- [ ] **One shared camera** for all local players.

## Tech stack

The game is built in **Unity 6 with Photon Quantum 3**. Quantum's deterministic rollback suits fast fights over shared items and stations.

| Part | Choice | Why |
| --- | --- | --- |
| Engine | Unity 6 | Only engine Quantum supports; built-in console builds |
| Netcode | Photon Quantum 3 | Instant local prediction for contested pickups; input-only bandwidth; deterministic across PC and Xbox |
| Local co-op | Quantum local players | Several local players per client, so couch and online can mix in one match |
| Offline play | Quantum Local Mode | Couch sessions need no server and use no CCU |
| Extras | Quantum replays, Bot SDK | Bots for testing levels and filling empty slots |

**What it costs:**

- **Learning curve:** all gameplay lives in Quantum's ECS with fixed-point math (`FP`). Unity is only the view layer.
- **Physics:** Quantum's deterministic physics replaces Unity physics.
- **Photon:** free plan of 100 CCU, licensed for commercial launch, limited to one Fusion or Quantum app per account.
- **Unity:** Personal is free up to USD 200,000 revenue and funding. Console builds need Unity Pro at USD 2,310 per seat per year, needed only when the Xbox port starts.

**Godot 4.6 was considered.** It is lighter: about 164 MB installed against about 21 GB for Unity in one developer's test, with faster compiles and exports. It lost because Quantum is Unity-only, Photon Fusion for Godot is still a preview with no console target, and Xbox console builds need a third party such as W4 Games.

## Roadmap

Each phase starts only when the gate of the phase before it is met.

| Phase | Contents | Gate |
| --- | --- | --- |
| 1. Local prototype | The Quantum spike, then the first prototype below. One online smoke test with one remote friend, to catch code that only works locally. | In two home sessions, friends ask to replay the Shift, and at least one team changes its Batch size or its Release pace after reading the Shift report, without being told to. |
| 2. The lessons | Defective Parts and Inspection, Process time variation, Utilization on the HUD, the Buffer zone, Upgrades, the Mentor. One Shift per Chapter. | Testers who have not read *The Goal* can say which Machine limited the floor and why. |
| 3. Online | Rooms, Steam invites, couch and online mixed. | 2 players on one couch plus 2 remote finish a Shift at 150 ms ping without a desync. |
| 4. Content and art | The full campaign, final art, German text, a Steam page and a demo. | The median demo player finishes at least 3 Shifts. |
| 5. Steam launch | | |

### First prototype

**In:**

- One Shift.
- A raw material rack, three Machines on one Route (saw → mill → oven, with the oven as Bottleneck) and a shipping dock.
- Two Part types sharing that Route, so Setups and Batch size matter.
- Totes, Setups, Runs and an Order schedule.
- Net profit with Carrying cost and Write-off, and one Profit target.
- A text-only Shift report that includes Utilization per Machine.
- 1 to 4 local players on gamepads in Quantum Local Mode.
- Grey-box art.

**Out:** Defective Parts and Inspection, Upgrades, Process time variation, Utilization on the HUD, the Buffer zone, the Mentor, stars, online play, menus.

**What it must show:** a team that keeps all three Machines busy earns less than a team that paces Release to the oven.

## Open items

- [ ] **Trademark search by hand, before the Steam page goes up.** Search "BOTTLENECK" and "BOTTLENECK SHIFT" in Nice classes 9, 28 and 41 on [EUIPO eSearch plus](https://euipo.europa.eu/eSearch/), [TMview](https://www.tmdn.org/tmview/) and DPMAregister. All three refused automated access on Dec 5, 2026.
- [ ] **Order of the spike and the simulation sketch** (see "Start here next session").
- [ ] **Shifts per Chapter**, after the first playtests.
- [ ] **Wording of the Shift report lines on screen.** The glossary terms are for the team. The rule "no jargon on screen" means the player-facing labels still need choosing.
- [ ] **Starting values to tune in playtests:** Shift length 5 minutes, Tote limit 6, Process time ranges, the Upgrade step, prices, wage and Carrying cost rates.

**Name check on Dec 5, 2026:** no game called "Bottleneck Shift" exists on Steam, itch.io, GOG, the Apple App Store or Google Play. "Bottleneck" alone is the title of four small itch.io games and part of two App Store titles. The Epic Games Store and BoardGameGeek could not be read directly. "Bottleneck shift" is an established term in lean manufacturing, so web searches for the bare phrase return manufacturing articles. The name stays.

## Parked: Xbox

Xbox is not worked on now. Nothing below is a task until this section is reopened.

- **Port plan:** port to Xbox once Steam players have validated the game.
- **Microsoft GDK:** the public GDK (`winget install Microsoft.GDK`) also covers the Xbox PC store, with no NDA or partner agreement.
- **Xbox onboarding (2026):** signup to a working dev environment takes about 30 minutes. Docs and GDK are public, partner contracts go out automatically, and PlayFab is included at no extra cost for games shipping on Xbox.
- **Xbox console:** dev kits still require an approved ID@Xbox concept. Pitch with a short clip of couch co-op gameplay.
- **Photon on Xbox:** Photon's console SDK has required your Microsoft contact to email Photon a verification. Confirm whether this still applies to Quantum.
- **Business entity:** ID@Xbox and the partner agreements are set up for businesses. Check whether individuals are accepted. In Germany a sole proprietorship (Gewerbeanmeldung) is cheap and quick; this is not legal or tax advice.
- **Certification (unverified):** Xbox online play likely needs Xbox services for sessions, invites and privacy permissions, separate from Photon.
- **Local sign-in (unverified):** on Xbox each local player usually signs in on their own controller.

Rules parked with it:

- **Platform services behind interfaces:** saves, achievements, invites and profiles in a thin layer; Steam is one implementation, Xbox comes later.
- **Performance budget:** Xbox Series S is the weakest target; check frame time on a modest PC regularly.
- **Console-safe plugins:** check console support before adding any third-party asset.

Questions parked with it:

- Does ID@Xbox accept individuals, or is a business entity needed?
- Does Photon still require Microsoft verification for Quantum on Xbox?
- Is "Bottleneck Shift" free on the Xbox store?

## Sources

- [Photon pricing](https://doc.photonengine.com/photon/current/pricing)
- [Photon Quantum product page](https://www.photonengine.com/quantum)
- [Quantum 3 is Unity Verified (Photon blog)](https://blog.photonengine.com/the-evolution-of-deterministic-multiplayer-photon-quantum-now-a-unity-verified-solution/)
- [Quantum 3 Sports Arena Brawler sample](https://doc.photonengine.com/quantum/current/game-samples/sports-arena-brawler)
- [Fusion for Godot SDK download](https://doc.photonengine.com/fusion-godot/current/getting-started/sdk-download)
- [Photon console access (PUN 2 docs)](https://doc.photonengine.com/pun/v2/consoles/overview)
- [Unity pricing updates](https://unity.com/products/pricing-updates)
- [Xbox GDC 2026: what's changed in Xbox development](https://developer.microsoft.com/en-us/games/articles/2026/03/gdc-2026-press-start-get-your-pc-game-ready-for-xbox-in-one-day/)
- [ID@Xbox publishing](https://developer.microsoft.com/en-us/games/publish)
- [Xbox Godot sample docs](https://devdocs.xbox.com/build/gdk-and-engines/godot)
- [Godot console support](https://godotengine.org/consoles/index.html)
- [Godot 4.6 release (Phoronix)](https://phoronix.com/news/godot-4.6-released)
- [Godot vs Unity test by Thomas Grové (Outlook Respawn)](https://respawn.outlookindia.com/gaming/gaming-news/godot-outpaces-unity-in-direct-engine-test-by-indie-developer)
