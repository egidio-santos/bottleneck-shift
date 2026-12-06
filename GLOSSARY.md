# Bottleneck Shift

A co-op factory-floor game that teaches the Theory of Constraints from Eliyahu Goldratt's *The Goal* through play. This glossary fixes the words used for the floor, the orders and the money.

## Language

### Play

**Shift**:
One level played from start to finish on a fixed clock, scored against its Profit targets.
_Avoid_: Level, round, stage

**Chapter**:
A group of Shifts that teaches one focusing step. The four Chapters are Identify, Exploit, Subordinate and Elevate, in that order.
_Avoid_: World, act, stage

**Worker**:
The character one player controls on the floor.
_Avoid_: Chef, operator, avatar

**Profit target**:
A Net profit figure a Shift is scored against. Each Shift has three, worth 1, 2 and 3 stars, and reaching the first passes the Shift.
_Avoid_: Point target, score goal

**Shift report**:
The summary shown when a Shift ends: Net profit line by line, Utilization per Machine, and which Machine was the Bottleneck.
_Avoid_: Results screen, scoreboard

**Mentor**:
The character who appears between Shifts and asks one question drawn from the Shift report, never giving the answer.
_Avoid_: Tutor, narrator, Jonah

### Floor

**Station**:
Any fixed spot a Worker interacts with, such as the raw material rack, the inspection bench or the shipping dock.
_Avoid_: Workstation, post

**Machine**:
A Station that processes Parts through Setups and Runs, holding one Tote at a time. A Machine is either hand-operated or automatic. Every Machine is a Station; not every Station is a Machine.

**Blocked**:
The state of a Machine whose Run has finished while the Tote is still on it. It cannot start another Run until a Worker carries the Tote away.
_Avoid_: Jammed, full, waiting

**Bottleneck**:
The Machine whose capacity is below demand, so it limits what the whole floor can ship. It is never labelled on the floor during a Shift.
_Avoid_: Constraint (in TOC a constraint can also be a market or a policy)

**Setup**:
The work a Worker does at a Machine to switch it from one Part type to another. A Machine needs no Setup between two Batches of the same Part type.
_Avoid_: Changeover, tooling, prep

**Run**:
A Machine processing the Batch in a loaded Tote one Part after another. On a hand-operated Machine the Run moves only while a Worker holds the button and pauses, keeping its progress, when they let go; two Workers holding the button together work it twice as fast, and a third is turned away. On an automatic Machine one press starts the Run and it goes on its own until it finishes.
_Avoid_: Cycle, job

**Process time**:
The time a Machine needs for one Part, shown on the Machine; on a hand-operated Machine, the time with one Worker holding the button. It is fixed at the start of a Shift from the number of Workers, and may be rolled for each Part within a range.
_Avoid_: Cycle time, duration

**Utilization**:
The share of a Shift a Machine spends processing Parts. A paused Run on a hand-operated Machine does not count.
_Avoid_: Efficiency, uptime

**Upgrade**:
A purchase, offered once per Machine per Shift, that shortens that Machine's Process time, whether or not it is the Bottleneck. Its price counts against Net profit.
_Avoid_: Power-up, Elevate (Elevate is the focusing step, an Upgrade is the purchase)

**Shelf**:
A Station that holds one Tote off the floor until a Worker takes it again. It has no rules and no cost of its own: a Tote on a Shelf is Inventory, pays Carrying cost while it sits there and is written off if it is still there when the Shift ends.
_Avoid_: Buffer (a Buffer is the zone in front of the Bottleneck, and a Shelf can stand anywhere), rack (a rack is where raw Parts are Released), storage, bench

**Buffer**:
The marked floor zone in front of the Bottleneck where Totes wait for it. How full it is tells the team when to Release more.
_Avoid_: Queue, staging area

### Parts

**Part**:
One physical item moving across the floor, from raw material to shipped product.
_Avoid_: Item, piece, workpiece

**Route**:
The fixed ordered list of Machines a Part type must pass, for example saw → mill → oven. A Route may skip the Bottleneck.
_Avoid_: Recipe, path, process plan

**Tote**:
The container a Worker carries. It holds up to a fixed number of Parts of one type in one state.
_Avoid_: Bin, crate, box, pallet

**Batch**:
The Parts in one Tote, processed together in one Run. The team sets its size when filling the Tote at the raw material rack.
_Avoid_: Lot, load

**Release**:
Taking raw material from the rack onto the floor. Its cost is paid at that moment and it becomes Inventory.
_Avoid_: Spawn, pull, order material

**Defective Part**:
A Part with a flaw made by a Machine. The flaw stays hidden until Inspection or until the shipping dock rejects the Part.
_Avoid_: Bad part, reject

**Inspection**:
The check a Worker performs at the inspection bench that reveals Defective Parts.
_Avoid_: QA, quality check

**Scrap**:
A Defective Part that has been found and thrown away.
_Avoid_: Waste, trash

### Orders

**Order**:
A customer request for a quantity of one Part type with a due time, for example "6 × flange, due 3:00". It ships once complete, pays full price until the due time, then loses value steadily and is cancelled when the price reaches zero.
_Avoid_: Job, ticket, work order

**Order schedule**:
The fixed list of Orders for a Shift and the times they arrive. It is the same on every attempt, and the team sees the next Orders before they arrive.
_Avoid_: Spawn table, order queue, demand

### Money

**Throughput**:
The sales price of shipped Parts minus their raw material cost.
_Avoid_: Output, revenue, points

**Inventory**:
All raw material and Parts that have been paid for and not yet shipped.
_Avoid_: Stock, WIP (WIP is only one portion of Inventory)

**Operating expense**:
The money spent to turn Inventory into Throughput: a wage for each Worker, power and Carrying cost.
_Avoid_: Overhead, costs

**Carrying cost**:
The portion of Operating expense charged over time for each Part held in Inventory.
_Avoid_: Inventory penalty, clutter penalty

**Write-off**:
The raw material cost of all Inventory still on the floor when a Shift ends.
_Avoid_: Leftover penalty, waste

**Breakage**:
The raw material cost of Parts lost when a thrown Tote breaks.
_Avoid_: Breakage penalty, Scrap (Scrap is a Defective Part found and thrown away)

**Net profit**:
Throughput minus Operating expense minus the Write-off minus Breakage over one Shift. It is the score.
_Avoid_: Score, points
