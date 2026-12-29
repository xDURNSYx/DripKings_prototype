# Drip Kings Tablet | Player-facing app hub

**Decision made:** 2026-11-26 (America/Chicago)
**Last revised:** 2026-12-29, by the run that put the rental counter behind FREE ROAM's RENTAL CARS
row (the hire and the fee; the damage settlement is the next piece).
**Scope:** Offline MVP in Unity 6000.3.2f1 and C#. Work now happens on `feature/npc-demand`; the
`feature/mvp-driving-sprint` branch this doc was written against is history.

## What changed

The old **NEWSPAPER** launcher on the player hub became a **TABLET**: a device-style launcher where
players pick an app to interact with the automotive economy.

**It is no longer a flat list of five apps.** The owner's decision of 2026-12-20, confirmed and
expanded 2026-12-27, is that **CLASSIFIEDS absorbs D-BAY, DAUTO ZONE and DK JOBS**: those three
names are retired as launcher entries and their listings become CLASSIFIEDS subsections. That landed
in three pieces — the nav tree (`7cb6ae2`), paging for every list (`17a9ce3`), and retiring the three
launcher tiles, which is what this revision records.

### The launcher today

Four tiles, drawn from `DripKingsTabletView.LauncherApps()` rather than typed into the screen, plus
the beta tester's credit panel (or "MORE APPS COMING" in a build without it) in the first slot the
tiles leave free. The grid states six and really holds **five apps plus the panel** — see the known
gaps below; the `ROAM` suite now fails a sixth app rather than letting it be drawn underneath the
panel.

| Tile | Purpose | What works in the offline prototype |
| --- | --- | --- |
| **CLASSIFIEDS** | Jobs, help wanted and the marketplace, in one place | The nav tree: five sections, three categories under FOR SALE. **FOR SALE / BUSINESS is a real listings page** — the businesses that are for sale on today's date, each with its price, how many days it stays, and the one BUY button in the game that buys a business. The other six leaves are still skeletons that open the apps holding their listings. |
| **DEP BOYS** | Auto service, repairs, installation, custom paint | Three pages. FITTING: purchase saved Garage paint, or fit a previously purchased part, for local game-credit labor; mechanic shop owners have zero labor cost. BODY: a bodywork quote against the car you drive. BOOTH: the spray booth as a business — buy it, and a respray costs you the paint rather than the job. |
| **FREE ROAM** | Your own cars, a hire, or a ride out of the garage | A tree of three. **MY CARS is live**: the loaner plus every car you own, each with its shape and condition, DRIVE THIS behind the row and the one you are actually in marked DRIVING. DRIVE OUT, in the tab row, leaves the tablet for the course the hub last chose. **RENTAL CARS is live too**: three cars by the day, a fee that runs from the day after, SETTLE and RETURN in the tab row, and no damage charge yet. TAXI / UBER is an honest skeleton naming the queue piece that fills it. |
| **DK GAZETTE** | Game newspaper, news, race/event announcements | Static offline bulletin and future event placeholder. No live server feed. The owner's hub redesign renames this **NEWS**; not done yet. |

### The FREE ROAM tree

The second tree on the slate, and a tree for the same reason CLASSIFIEDS is one: the owner's redesign
names three things under it and `TabCapacity` is 3, so tabs would fill exactly and leave the heading
nothing to grow into. `NavRowCapacity` is 5 and derived, so a fourth section still fits and a sixth
fails the gate.

| Section | What goes there | State |
| --- | --- | --- |
| **MY CARS** | The loaner and every car you own | Live. `TryDrive` behind each row; the pager is the first in the game whose length is the player's own property |
| **RENTAL CARS** | Hire a car you do not own | Live. A three-car counter, a fee a day, SETTLE and RETURN in the tab row. **Damage on a car brought back bent is not charged yet** — that is the back half of FREE ROAM piece 3 |
| **TAXI / UBER** | A fare rather than a car | Skeleton. FREE ROAM piece 4 |

**The page asks two different questions, and that is what the piece before it made possible.** Which
rows exist is property — `CarOwnership.Count` and `IdAt` — and which row is marked DRIVING is the
vehicle under the player, `CarOwnership.DrivenVehicleId`. While a hire is out those two disagree on
purpose: `ActiveCarId` still names the owned car the player will land back in, so a page reading it
would tell somebody sitting in a hired sedan that they are in their own coupe. All three tenures are
driven in the `ROAM` suite — owned, hired, on foot — rather than reasoned about.

**The loaner is a row.** It is a vehicle: it has a body, takes parts, bends and mends, and
`TryDrive("")` is the verb that hands it back. Without it a save that owns nothing would draw an
empty page on the one screen whose job is to say what you are driving.

**The page states that choosing a car does not change the car in the scene**, because it does not.
`RaceCarVisuals`, `ArcadeCarController`, `RaceHandlingFeedback`, `GarageVehiclePreview` and
`CarBodyMesh` name neither `CarOwnership` nor `CarCatalog`, so a row moves a saved id and every
screen that reads it — fitment, the repair bill, the valuation, the fine, both bodywork counters —
and leaves the shape in the scene alone. A row that silently changed nothing visible is the dead-end
control `CUES` exists to catch, so the heading, the notice and the row note all say so. The fix is a
prefab per body: *Source real car art*, the owner's own section.

**DRIVE OUT is a tab, and that is a measurement rather than a taste.** Every other action on a list
page sits in the column at `PagerX`, which is also where the pager strip goes. This is the first list
in the game that can reach a second page from what a player owns — the loaner and three bought cars
is four rows against a capacity of three — so a button in that column would be drawn on top of the
pager in exactly the save that can afford it, and **nothing in this project checks that two widgets
are not in the same place**. The tab row is the one strip on this page no list can grow into. The
route itself goes through `DripKingsMenuController.DriveOutFromTablet`, which calls `OpenRace`: the
hub is still the only screen that loads a scene, and the build check, the time scale and the page
all happen there. It drives the course `TrackCatalog` already holds — no new course, no new `Page`,
no world work.

#### RENTAL CARS, the counter

Three cars at 6, 10 and 16 CR a day, cheapest first, in `RentalCars`. **Nothing is spent at the
counter and the fee runs from the day after the keys change hands** — both are `PropertyLeases`'
rules, kept so the two read the same way. What is checked at the counter is only that the balance
could cover one day, because a hire taken on an empty balance is a control that works once.

**The fee is arithmetic over `SimulationClock.Day`, not a key per day.** One key says which day the
hire is settled to; what is owed is the days since, capped at `MaxCatchUpDays` of 365. The `RENTAL`
suite takes fifty cars out and hands them back and asserts the store's key count did not move — the
per-record shape is the one that cost this project 866 seconds a sweep once, and a hire is exactly
the thing that invites it.

**`RentalCars.SettleDueDays` is called by the hub when a player lets the clock run on, last of
three.** Takings first (`GasStation`), then rent (`PropertyLeases`), then the hire. The order is
load-bearing for the same reason the first two are: a lease that goes unpaid ends in eviction and
costs a player a business, while a hire that goes unpaid merely stands owed, so a balance that
cannot meet both spends itself on the business.

**A hire in arrears is not repossessed, and the keys will not go back until it is cleared.** That is
not a corner, and the suite drives the way out rather than claiming it: the loaner is always in the
yard, one round of day work pays more than the dearest day on this counter costs, so a player with
nothing can work their way out. `DearestDailyFee < the cheapest day-work round` is asserted, walked
off the board rather than written down, because a fee that outran earning would be a dead end no
gate could see.

**A hire is a liability and never an asset**, enforced in `CarOwnership` rather than here, and swept
in the suite rather than trusted: a car taken through this counter stays out of the roster, the
count, `FleetValue`, `TrySell` and `PinkSlip`. The counter's ids are also asserted disjoint from
`CarCatalog`'s — an id the player could come to own would make `HiredVehicleId` read the hire as no
hire at all.

**SETTLE and RETURN are tabs, for DRIVE OUT's reason one page over.** The action column is the
pager's column, and this list pages so that a fourth car is a data change rather than a screen
change. With the walk back up the row now holds exactly `TabCapacity`, and the suite renders the
page and counts the tab widgets — including that no two share an x, which is the only place in this
project where a widget is measured against another widget rather than against the footer rule.

**Damage is not charged.** A car brought back bent costs nothing today. `CarRepair.TotalBill` would
price it and the hire's condition is already on its own key, so what the next piece adds is the
charge and the refusal, not the arithmetic. Every row says so in words and the suite checks the
words, because a counter implying a damage bill no verb takes would be the dead-end control `CUES`
exists to stop.

### The CLASSIFIEDS tree

| Section | Category | What goes there | Which app holds it today |
| --- | --- | --- | --- |
| **HELP WANTED** | | Day work and standing positions | DK JOBS (day-work board) |
| **FOR SALE** | **AUTO** | Cars from local sellers | D-BAY (cars page) |
| | **AUTO PARTS** | Parts and upgrades | D-BAY and DAUTO ZONE |
| | **BUSINESS** | **The property board itself** — whatever is for sale today | Here. DK JOBS (careers) and DEP BOYS (BOOTH) still draw a row each, but what decides whether a BUY appears is this board, not the balance |
| **FOR LEASE** | | **The lease board** — rent one instead of buying, or let out one of yours | Here |
| **CLUBS** | | Not built yet | — |
| **SOCIAL MEDIA** | | Not built yet | — |

A menu of rows rather than a tab row, because `TabCapacity` is 3 and there are five sections with one
breaking down again. `NavRowCapacity` is 5 and derived, so a sixth section fails the gate.

### The property board (FOR SALE / BUSINESS)

`PropertyListings` holds the three ownable businesses and the days each is for sale on. A listing is
on the board for a run of days, comes off, and comes back:

| Listing | For sale | First listed |
| --- | --- | --- |
| **MECHANIC SHOP** | every day | day 1 |
| **GAS STATION** | 3 days in every 7 | day 3 |
| **SPRAY BOOTH** | 4 days in every 11 | day 5 |

**The garage is listed every day on purpose.** It is the business the day-work ceiling and the skill
ladder are both measured against, so the board's floor is a row rather than an accident of three
cycles — the same reason the yard keeps its host on a cadence of one night.

**What a player does about a listing that is off the board:** turn the day. The hub's clock control
moves a half-day a press, so two presses is a day, and every line the board draws names a **day
number** rather than a wait. That is also the reason the board can exist at all: `SimulationClock`
has no tick, and the hub's clock is the only thing in a shipped build that advances the date.

**The board saves nothing.** No key, no per-listing key, no per-day key — the schedule is arithmetic
over `SimulationClock.Day`, so the same board appears on every save and a suite can check what a
player sees against what it computes. Ownership is still saved by the three businesses themselves.

**One door, two places it is drawn.** `PropertyListings.TryBuy` is the only route a player's press
takes; DK JOBS / CAREERS and DEP BOYS / BOOTH draw their own rows off the same board and the same
verb. The businesses' own purchase verbs are deliberately **not** gated by the window — that is the
simulation's door, which the sweep and every suite's setup use on any date.

### The lease board (FOR LEASE)

`PropertyLeases` reads the same board, the same ids and the same window, and holds the tenure, the
rent and the two verbs. A listing still has no kind field: what the lease needed from the sale was
the window arithmetic, not a second table.

**One page, and the row decides which verb it carries.** A business on the board and not yours gets a
LEASE; one that is yours gets a LET; one already on your lease or already let gets the way out. Two
pages would have been empty at different times — nothing to rent once all three are owned, nothing
to let until one is.

**Rent is priced off the asset, not off its takings, and the agent's cut is the wedge.** A day costs
the purchase price over a 100-day term, rounded up, so a term covers the price: 5 CR a day for the
garage, 10 for the forecourt, 5 for the booth. Letting your own place out pays 60% of that — 3, 6, 3
— so taking a lease always costs more than granting one earns. Without the wedge a player could take
a lease, let it straight back out, and stand still.

**Why not off takings: only the forecourt earns anything per in-game day.** Its settle is the one the
hub calls. The booth's upsell has no caller outside its own suite and the garage's shelf is served
only by the offline sweep, so what those two return is a discount on the player's own spending. The
`LEASES` suite therefore measures the queue's balance rule three ways and prints all three.

**A lease changes who runs the place, which is a seam rather than a flag.** Each business now answers
two questions: `OwnsShop` / `OwnsStation` / `OwnsPaintShop` is the deed, and decides the for-sale
board and whether it can be let; `RunsShop` / `RunsStation` / `RunsPaintShop` is the keys, and every
operational read goes through it — the wholesale counter, the free labour, the pump dial, the tank,
the price of a respray and the day's trade. A landlord who kept the counter while collecting rent
would be running the place twice.

**Rent moves on the hub's clock, after the forecourt's takings.** `AdvanceClock` calls
`GasStation.SettleDueDays()` and then `PropertyLeases.SettleDueDays()`. That order is the difference
between a tenant on a thin balance paying the rent out of the day's takings and one evicted at dawn
for want of credits that arrive at noon; the suite runs both orders and asserts the two outcomes.

**The rent going unpaid ends the lease, and says so.** The clock only moves when a player presses for
it, so a leaseholder who goes racing for twenty days comes back to twenty days due. The lease stops
on the first day the balance will not cover it — no debt is carried — and the business, the day and
the reason are written down so `PropertyLeases.EndedNotice` can name them on the board.

### The three retired apps

**D-BAY, DAUTO ZONE and DK JOBS still exist, with every page and listing they had.** What they no
longer have is a launcher tile: each is reached through the CLASSIFIEDS leaf that names it, by a
button per holder. That is the only route, so the gate holds it —
`DripKingsTabletView.ReachableApps()` must cover every app in the `App` enum but `Home`, checked by
`DayNightCycleSmokeTests.EveryAppIsReachable` and walked verb by verb in `TabletSmokeTests`.

| Retired name | Purpose | Reached from |
| --- | --- | --- |
| **D-BAY** | Player classifieds and marketplace | FOR SALE / AUTO (cars), FOR SALE / AUTO PARTS (parts) |
| **DAUTO ZONE** | Retail automotive parts catalog | FOR SALE / AUTO PARTS |
| **DK JOBS** | Mechanics hiring, business opportunities, forecourt pumps | HELP WANTED (day work), FOR SALE / BUSINESS (careers, pumps) |

**Settled by the owner, 2026-12-28: SOCIAL MEDIA is a top-level tablet section with CLUBS under
it, not a CLASSIFIEDS subsection.** The two sections listed above are still CLASSIFIEDS subsections
in the code, as empty skeleton pages; moving them up is SOCIAL MEDIA piece 1 in the queue, and it
is cheap while they are empty and dear once anything lives in them. That move also takes CLASSIFIEDS
from five sections to three and removes the only two leaves in the tree with no button out.

The app names are **working fictional brands**. Do not import third-party logos, trade dress or
artwork. Review trademark clearance before distributing the game.

## Navigation acceptance tests

1. START -> main menu -> TABLET opens tablet home, not the old Gazette list.
2. Home displays CLASSIFIEDS, FREE ROAM, DEP BOYS and DK GAZETTE tiles, and the tester panel or
   "MORE APPS COMING" in the next free slot. It displays no D-BAY, DAUTO ZONE or DK JOBS tile.
2a. FREE ROAM opens on its index, never on the section a previous visit left it in. MY CARS lists the
   loaner and every owned car, marks the one being driven, and DRIVE THIS on any other row takes the
   wheel of it. With a vehicle on hire, no row is marked and the heading says why. DRIVE OUT loads
   the course the hub last chose, or says it cannot.
2b. RENTAL CARS lists three cars with a day rate on each, and a HIRE only on the rows a press would
   work on — none at all on a balance that cannot cover a day. One car at a time: the one that is
   out carries OUT where its button was. Letting the hub's clock run on charges a day. SETTLE
   appears only while something is owed and the balance covers a day of it, RETURN only while the
   keys could go back, and the notice says what is owed when neither does. A car brought back bent
   is not charged for.
3. OPEN enters each app, HOME returns to tablet home. ESC from an app returns home; ESC from home
   returns to the main hub.
4. CLASSIFIEDS opens on its index, never on the section a previous visit left it in. SECTIONS and
   FOR SALE walk back up one level at a time.
5. Every leaf that has listings somewhere carries a button per holding app, and pressing one lands on
   the page those listings are on — AUTO on D-BAY's cars page, AUTO PARTS on a parts page, HELP
   WANTED on the day-work board, BUSINESS on careers.
6. Each app shows one shared, saved game-credit balance.
7. A part bought under AUTO PARTS is owned in both parts shops, and can be fitted through DEP BOYS;
   repeat purchases are blocked.
8. A list longer than one page carries a pager and reaches every listing; a page index is per screen,
   so paging one parts shop does not turn another.
9. Garage paint and shop/job statuses retain their existing PlayerPrefs keys. None of these features
   are real-money or cross-player.
10. Back/Close Tablet restores the hub and, when a race is active, pause/resume behavior is unchanged.
11. Run `Tools/agent-verify.ps1`, which runs `DripKings.EditorTools.TabletSmokeTests.Run` in batch and
    requires every suite's PASS marker, no `_FAIL` marker and a zero exit code.
12. Build into a **new** timestamped folder under `Builds/`; never overwrite the known-good executable
    before visual QA. A release build has its own menu item and carries no debug flags.

## Runtime architecture

- `Assets/Scripts/MVP/DripKingsTabletView.cs`: tablet state, app and section routing, the launcher
  and holder tables (`LauncherApps`, `HoldersOf`, `ReachableApps`), and app names.
- `Assets/Scripts/MVP/DripKingsTabletView.Ui.cs`: the screens, drawn from that state. Page geometry
  (tile grid, tab row, nav rows, catalogue rows, pager strip) is derived and read by the gate.
- `Assets/Scripts/MVP/ListPaging.cs`: the window arithmetic every list pages with. No Unity types.
- `Assets/Scripts/MVP/PlayerCues.cs`: the stall cues. A cue names a route a player can take; one
  naming a tile-less app without naming CLASSIFIEDS fails the gate.
- `Assets/Scripts/MVP/DripKingsMenuController.cs`: open tablet from hub, ESC navigation and return.
- `Assets/Scripts/MVP/ClassifiedsMarket.cs`: shared local catalog, credits, shop stock and
  purchase/install/job/shop operations.
- `Assets/Scripts/MVP/DripKingsNewspaperView.cs`: retained legacy view for history/rollback; no longer
  attached by the menu controller.
- `Assets/Editor/TabletSmokeTests.cs`: the suite roster, app and nav routing, the launcher and holder
  walk, and the pagers.
- `Assets/Editor/FreeRoamSmokeTests.cs`: the FREE ROAM tile, tree and pick-a-car list, with the
  driven row driven in all three tenures — owned, hired, on foot — and the launcher held to the
  five-apps-plus-panel ceiling it actually has.
- `Assets/Scripts/MVP/RentalCars.cs`: the rental counter — the fleet, the daily fee as arithmetic
  over the day counter, the settle and the hand-back. No damage charge; that is the next piece.
- `Assets/Editor/RentalCarsSmokeTests.cs`: the counter, with the hire swept against the roster, the
  fleet value, a sale and a slip; the fee ceiling measured off the day-work board; fifty hires
  asserted to leave the save no extra keys; and the page's tab row rendered and counted.
- `Assets/Editor/TabletLayoutSmokeTests.cs`: renders every page in two saves and holds every widget
  between the content ceiling and the footer rule.
- `Assets/Editor/MvpWindowsBuild.cs`: development and release build plans, with a prune of old builds.

## Next app milestones

- **CLASSIFIEDS:** move the listings themselves under the tree, so a leaf is the page rather than a
  pointer to one; then property listings that appear and disappear over time, and leasing.
- **DEP BOYS:** mechanic qualifications, labor quotes, schedules, installation choices and actual
  car-part effects.
- **Parts shops:** make/model fitment beyond "fits anything", visual thumbnails, stock levels,
  supply and distribution.
- **Day work and careers:** application review, shift completion, mechanic wages, shop property
  lifecycle.
- **NEWS:** the DK GAZETTE rename, plus upcoming changes, bug fixes and updates.
- **FREE ROAM:** sized on 2026-12-28 into four queue pieces. **Pieces 1 and 2 have landed, and the
  front half of piece 3** — the driven vehicle is split from the owned cars, the section and its
  pick-a-car list are on the launcher, and the rental counter hires and charges by the day. Piece 3
  was split on sizing: **the damage settlement on a car brought back bent is the next item**, and
  the taxi is behind it. The own-car third is still blocked on *Source real
  car art*, not on code: nothing in `RaceCarVisuals` reads which car is being driven, so choosing
  one changes every screen that asks about the car and nothing in the scene. The page says so.
- **SOCIAL MEDIA:** sized on 2026-12-28 into three queue pieces — move the section and CLUBS up
  out of CLASSIFIEDS (nav only), then a club roster that can be joined, then SHARE PROGRESS.
  Its economic third is blocked, and not on art: **nothing in a build ever serves a demand day**,
  so a post that claimed to bring customers in would claim an effect no save can show.
- **Cross-app:** alert badges, saved order history, inventory tabs, repair requests.

## Known gaps the gate cannot see

- **Nothing in this project measures text.** Notices are `NoWrap` labels in fixed rects, so a line
  longer than its rect spills past it silently and the layout walk measures the rect, never the
  glyphs. `DayWork.BoardNotice` already overflows.
- **Nothing checks that two widgets are not in the same place**, which is the same hole from the
  other side. The layout walk holds each rect against the footer rule, not against the other
  rects, so two widgets drawn in one slot both pass. It is already loaded: `TileCapacity` is 6 but
  the tester / MORE APPS panel takes a slot — `slot = Mathf.Min(apps.Length, TileCapacity - 1)` —
  so the launcher holds **five apps plus the panel**, and a sixth app is drawn underneath the
  panel with every suite still green. Piece 3's note of "room for three more apps" is one too
  many; it is two. **One of the two is now spent: FREE ROAM piece 2 landed on 2026-12-29 as the
  fourth tile, and SOCIAL MEDIA piece 1 takes the fifth and last.** That run closed half of this
  from the cheapest end rather than leaving it whole — `FreeRoamSmokeTests` holds
  `LauncherApps().Length <= TileCapacity - 1`, so **a sixth app now fails a suite** instead of
  being drawn underneath the panel with everything green. What is still owed is the general case,
  which this does not touch: **any two widgets on any page in the same place**, measured rect
  against rect rather than rect against the footer rule. That is still the run that fills the last
  slot. CIRCUIT RACES is the sixth app with nowhere to go, and now it will say so out loud.
- **No NPC customer is ever served in a build.** `ShopDemand.TryServeToday` is called only from
  `DemandTuning.Sweep` and the Editor suites, `GasStation.TryServe` only from its suite, and
  `ClassifiedsMarket.Receive` only from suites; the sole day advance in shipped code is the hub
  clock button, which hangs no trade off it. So the demand model is a tuning instrument, as the
  queue says, and **all three businesses a player can buy have no custom in the build** — the
  forecourt page draws `GasStation.ServedOn(SimulationClock.Day)` as "0 of N" on every day of
  every save, and the booth's own page draws `PaintShop.JobsOn` the same way. A dead-end
  *readout* rather than a dead-end control, which is why `CUES` does not catch it. Not a defect;
  a precondition, and the item that would fix it — serve a trading day in the player's game — is
  in neither the queue nor the owner-decisions section. **The booth is the first of the three
  whose purchase a player can see the effect of without one**, because what it changes is the
  price of their own respray on the FITTING page rather than a trade it has to attract; both
  paint buttons in the build read `PaintShop.ResprayPrice`, so the purchase moves something a
  player presses. Its takings line is the part that waits, and its page says so in its own words.
- **The day/night table's `DK JOBS` lane is still named after a retired launcher entry.** The app
  still exists and the name is still its heading, so the lane is honest; but if DK JOBS is ever
  retired from the `App` enum, that lane must be renamed or re-pointed in the same run.

## Safety

These are fiction-inspired shop names and locally simulated transactions. No actual eBay, Pep Boys or
AutoZone integration exists; do not imply a commercial affiliation. In-game credits only: no token, no
convertibility, no real-world value. **Do not** put any AWS credentials, server purchasing authority,
cryptocurrency logic, or private keys in the Unity client. Add real multi-user commerce only after a
server-authoritative ledger and explicit approval.
