# Agent queue

> **UNBLOCKED, 2026-12-27.** The owner answered the tablet topology question directly in this file and
> in the scheduled task's own stored prompt — the two channels a run can authenticate, per the previous
> version of this banner. The earlier doc comment (`#b6933527-c01b`) was `via: mcp` and still carries no
> weight on its own; it is superseded, not confirmed. See the head item below for the decision, and the
> new section after it for the larger hub redesign that came with it. Do not re-open the topology
> question or re-litigate the twenty-four blocked-run history; the log entries from 2026-12-21 through
> 2026-12-27 carry that and nothing here changes.

Ordered work list for unattended runs. Take the **topmost unchecked item**, do only
that item, verify, commit, append to `AGENT_LOG.md`, stop. One item per run is a
good run. Do not start an item you cannot verify in the same run.

Design spec for all of this: the DripKings NPC customer demand model doc.
Scope rule: in-game credits only. No token, no convertibility, no real-world value.

## Queue

- [x] **Separate shop inventory from player ownership.** Player parts stay boolean
      flags in `ClassifiedsMarket`. Shop stock becomes an integer quantity per
      catalog entry. Different concepts, currently sharing one representation.
- [x] **Add a credit verb.** `Receive(int)` on `ClassifiedsMarket`, mirroring
      `TrySpend`. Until money can flow in, nothing downstream is measurable.
- [x] **Add a day tick.** Something to advance the in-game day. A method call is
      enough; no real-time clock, no scene work.
- [x] **Add customers with identity.** Arrivals per day from a site traffic figure,
      each carrying a need drawn from the catalog and a persistent `customer_id`.
      Identity is what makes a repeat visit distinguishable from a new one.
- [x] **Add scoring and lost-sale logging.** Price, stock, traffic, turnaround,
      reputation. Weights in one serializable settings object. Write a row whether
      or not the sale happens.
- [x] **Add the CSV writer and the four metrics.** Payback days, repeat-visit rate,
      capture rate, revenue per day. At this point the question is answerable.
- [x] **Tune, and accept a negative answer.** If repeat visits decay however the
      weights move, that is a finding about the design, not a bug to code around.
      Answered negative on 2026-12-11: repeat visits decay in every configuration
      swept, the five weights are inert, and the capture rate fails at 25%. See the
      log entry for the numbers and the cause. The NPC demand model needs a design
      change before any further item leans on it.

## Rules for a run

1. Never work on `main`. Work on `feature/npc-demand`.
2. Verify with `Tools/agent-verify.ps1` before committing. Commit only on a PASS.
3. If verification fails and two fix attempts do not clear it, discard **only the files
   that run itself touched** - `git checkout -- <those paths>` and delete the new files it
   added - then log the failure with the compiler errors and stop. Never `git checkout -- .`
   or any other whole-tree discard: the owner works in chat sessions while scheduled runs
   fire, so the tree routinely holds uncommitted work a run did not create and must not
   delete. A run knows its own paths; it does not know whose the others are.
4. If `agent-verify.ps1` reports `SKIP_EDITOR_OPEN`, write that to the log and stop.
   Never fight the Editor for the project lock.
5. Append to `AGENT_LOG.md` on every run, including skips and failures. A run that
   leaves no log entry is indistinguishable from a run that never happened.
6. Push the branch at the end of every run, so the remote holds the work.

# Beta one items

Scope and reasoning for everything below live in the DripKings beta one scope and checklist doc. Same rules as above: topmost unchecked item only, one item per run.
## Fix the instrument first

- [x] **Make `agent-verify.ps1` actually judge the run.** Three separate runs have
      reported that it does not. It returns PASS on the first marker it finds, which is
      the clock suite's, logged before the seven suites behind it have run. It never
      greps for `DRIP_KINGS_\w+_FAIL`, never checks the Unity exit code, and discards
      Unity's output. Every PASS on this queue since the gate was written rests on it.
      Require all eight markers, fail on any `_FAIL`, fail on a non-zero exit code.
      Keep the `SKIP_EDITOR_OPEN` behaviour. Remember that shell variables are stripped
      when a command is sent through the bridge, which is why this logic lives in a file.
- [x] **Give each customer its own return interval.** The negative answer from item 7:
      repeat visits decay in every configuration because `CustomerFlow.Arrive` draws a
      returning customer uniformly from the whole roster of everyone ever served, so a
      growing roster dilutes the chance of seeing anyone twice. Reputation decides which
      ticket wins a lottery nobody is likely to win twice. Replace the lottery: a
      customer comes back every N days while its reputation holds and drops out of the
      pool when it does not, which bounds the active clientele. Re-run the item 7 sweep
      afterwards and log the new table. Until this lands, no item should lean on the
      demand model's numbers.
      Done on 2026-12-11. The decay was the draw, not the design: 15 of 18 swept
      configurations now hold or rise where every one of 14 decayed before, and 3 pass all
      four criteria against 0 before. The binding constraint is now the capture rate, and
      what sets it is the bay count. See the log entry for the table.
- [x] **Add a release build path.** `MvpWindowsBuild.cs` hardcodes
      `BuildOptions.Development | BuildOptions.AllowDebugging` on every build, including
      the coast run preview, so there is no way to produce a player that is not a
      development build. A development player runs slower, ships Burst debug symbols
      (`lib_burst_generated.pdb`, 4 MB) and the D3D12 debug layer, and is the wrong
      thing to hand a beta tester. Keep the development build as its own menu item and
      add a release one beside it with no debug flags. Note while in here: `Builds/`
      holds 3.05 GB across 20 folders on a machine with 8 GB of RAM. It is gitignored,
      so nothing is lost by pruning the old ones, but ask the owner before deleting.
      Done on 2026-12-12. Flavour is now declared per build plan, not hardcoded in the one
      build routine: a release Windows player and a release coast run beside the four
      development builds, which are unchanged. Release output is timestamped because
      `BuildTo` refuses an existing folder, so a fixed release path would build once and
      throw for good. Not deleted, as instructed: 20 folders, 3.05 GB, 19 Burst pdbs at
      72.6 MB. **A release player here is still a Mono player** — `scriptingBackend` is
      unset, so the flags are the only thing that changed. If the beta needs IL2CPP that is
      an owner decision and a separate item. See the log entry.
- [x] **Give the simulation a store it is not sharing with the player.** The 180-day sweep
      now takes 866 seconds for 18 plans, about 48 seconds a plan against roughly 21
      before the return schedule landed. Almost none of that is arithmetic: every
      simulation verb writes through `PlayerPrefs`, which on Windows is the registry, and
      a clientele that churns means thousands of per-customer keys created and deleted
      over a run. Two parts, in order of value. The real one is a store seam — an
      interface with a `PlayerPrefs` implementation for the game and an in-memory one for
      a run — which would make the sweep seconds rather than minutes and would also end
      the business of capturing and restoring the player's save around every run, which
      is the most dangerous code in the harness. The cheap one, worth doing on the way
      past: `TryGenerateArrivals` snapshots the roster twice a day, once to prune and once
      to pick who is due, and the prune already computes exactly the list the pick needs.
      Do not start the cheap one on its own; it saves a few minutes and leaves the cause
      in place.
      Done on 2026-12-12, both parts. `ISimulationStore` with a `PlayerPrefs` implementation
      and an in-memory one; the four simulation classes write through whichever is in force;
      `DemandTuning` isolates a run onto its own store and the capture-and-restore of the
      player's save is gone. The sweep went from 866 seconds to **3.1 seconds** for the same
      18 plans, and the table it produces is identical line for line, which is the regression
      test for a refactor meant to change nothing but where the keys live. The binding
      constraint on the model is still the capture rate and still the bay count. Next cost in
      line is `ShopDemand.LoadSettings`, which parses the settings JSON on nearly every call;
      it does not matter at 3 seconds and will be the dominant cost if a sweep ever grows.
      See the log entry.

## Housekeeping

- [x] **Prune builds on the way out of a build.** Every build mints a new timestamped
      folder under `Builds/` and nothing removes the old ones, so the folder reached
      3.05 GB across 20 builds on an 8 GB machine before it was pruned by hand. Call
      `Tools/prune-builds.ps1` from the end of a successful build, or do the same
      keep-the-newest-N walk in C# in `MvpWindowsBuild`. Builds are gitignored and
      remade from source, so this is safe; keep at least two.
      Done on 2026-12-12, as the C# walk rather than a call out to the script: in-process,
      no execution-policy or path fragility, and testable inside the gate, which a shelled
      script is not. Policy and delete are separate so the gate checks both — the selection
      without touching a disk, the recursive delete against a throwaway folder under the
      temp path. The keep count is now stated in two places, the script and
      `MvpWindowsBuild.BuildsKept`, which is the one thing here that can drift.
      **Two judgement calls worth an owner's eye.** The folder just built is kept by name
      rather than by timestamp, and it spends one of the two places rather than getting a
      bonus one. Fixed-path folders (`Builds/MVP`, `Builds/MVPMenu`) are held back from the
      prune entirely: they cannot be what grew, since `BuildTo` refuses a folder that
      already exists, and `Builds/MVP` is the verified player the preview plans exist to
      keep intact, so auto-deleting it would undo the reason those plans are there. Say so
      if you would rather the prune treated every folder alike. See the log entry.

## Cheap wins first

- [x] **Track selection in the menu.** RACE currently hardcodes
      `DripKings_MVP_Test`. Let the player choose between it and the coast run.
      Roughly twenty lines in `DripKingsMenuController`; makes PanamaCityBeach
      reachable without a bespoke build.
      Done on 2026-12-13. **The premise was stale**: the hub already carried COAST RUN and
      STREET TRACK buttons and every build plan already included the coast run scene, so
      PanamaCityBeach was reachable before this run started. What was missing was what the
      choice was made of — a private field on a `MonoBehaviour`, lost on quit and
      unreachable by the batch gate, so a player's pick was forgotten at every launch and
      nothing had ever covered it. The choice now lives in `TrackCatalog`: one entry per
      track, persisted under `DripKings.MVP.Track`, refusing an unknown track and reading a
      corrupt save as the default. The hub lays its row out from the catalogue and marks
      the chosen track, so a third track is one entry rather than edits in two files. 45
      assertions in a new `TRACK` suite, one of which fails if a track the hub offers is
      not an enabled scene in the build. Two judgement calls: the default is now the coast
      run where the field defaulted to the street track, and `OpenRace` falls back to a
      loadable track rather than throwing. See the log entry.
- [x] **Starting allowance on a fresh save.** A small opening balance, deliberately
      thin. Nothing fantastic.
      Done on 2026-12-13. **There was already an opening balance, and it was 1000 credits** —
      not as a grant but as the default value of three separate reads of the balance key, so
      the game showed money that was nowhere in the save, a cleared key sprang back to 1000,
      and every isolated simulation run opened the shop with 1000 credits no verb had paid in.
      A default is not a grant. A fresh save is now granted `LocalGarage.StartingAllowance`
      (150) once, written into the save under its own versioned key; the three reads default
      to nought; and the automatic 1000-credit testing grant no longer fires at launch —
      `AddDeveloperTestCredits` still hands it over on a deliberate click in the Editor.
      **150 is a judgement call the spec does not make**: it says only "enough to get into a
      cheap car and no further", and no car has a price yet, so this number is what "cheap
      car" will have to mean. One const to turn. 24 assertions in a new `ALLOWANCE` suite.
      See the log entry.
- [x] **First-launch help cue.** One line pointing the way without doing the work:
      you need a car to race, try the paper. Repeat the pattern wherever a player
      could stall.
      Done on 2026-12-13. Built as a rule table, `PlayerCues`, rather than a line typed into
      a screen, because "repeat the pattern wherever a player could stall" is a row per stall,
      not a string per page. Three cues — broke, a part owned but not fitted, and a first
      launch — each a pure read of the save, so a cue is on screen exactly while the state
      that earns it holds and nothing is ever marked as seen; a seen-once flag would make
      these tutorial steps, which the spec rules out. The hub, the garage and the tablet each
      ask what they should be saying. **The spec's example line is not true of this build**:
      you do not need a car to race, there are no cars to buy, and the paper sells parts. That
      line is written for the car items further down this queue, so the car cue is the row to
      add when they land and was deliberately not written now. **A real dead end was found and
      fixed on the way**: the garage told a player with too few credits to use DEV REFILL,
      which is compiled out of a release player, so the beta's own build pointed a stalled
      player at a button that is not there. 66 assertions in a new `CUES` suite, one of which
      fails on any cue naming a development-only route again. See the log entry.
- [x] **Fitment field on parts.** Add the field to the catalogue with every value
      reading "fits anything". No behaviour change. Cheap now, expensive later.
      Done on 2026-12-13. Typed, not a sentence: `ClassifiedsMarket.PartFitment` with
      `Anything`, stated by every catalogue entry rather than defaulted by the constructor, so a
      later entry cannot say nothing and be read as fitting everything. `Unknown` is the zero
      value on purpose — `GetPart` returns `default(Part)` for an index that is not a listing,
      and with `Anything` at zero that non-listing would have claimed to fit every car. No
      screen draws it, as instructed; the wording lives in `FitmentLabel`, once, so the paper
      and the tablet cannot spell it two ways when they do. 14 assertions added to the
      `CLASSIFIEDS` suite, 39 to 53, no new suite for a field that changes no behaviour.
      **A worse problem sits right beside this one**: part ownership is saved under the
      catalogue index, and the items below grow the catalogue, so inserting or reordering an
      entry silently rewrites what every existing player owns. Parts need a stable id before
      the catalogue grows, not after. See the log entry.
- [x] **Free credits button for testers.** Beta only, with on-screen text saying
      credits have no real-world value and the button goes at launch.
      Done on 2026-12-14. **The existing refill could not have served the beta**: it is
      compiled out unless `UNITY_EDITOR` or `DEVELOPMENT_BUILD`, and a tester is handed a
      release player, so the one credit tap in the game is absent from the only build that
      needs it — the same dead end the cue run found from the other end. `TesterCredits` is a
      second tap on its own channel: a `DRIPKINGS_BETA` define declared per build plan and
      compiled in per build rather than written into ProjectSettings, carried by one new
      release-flavoured `MVP-beta` plan and asserted absent from every other, so *beta only*
      and *goes at launch* are facts about the build rather than things to remember. Both
      notices sit beside the button on the tablet, in the slot "MORE APPS COMING" holds in
      every other build, so the slot comes back with nothing left behind when the define
      goes. The grant goes in through `Receive`, the one credit verb, and the save counts
      what it has been handed — a counter, not a ceiling. 51 assertions in a new `TESTER`
      suite and 35 more in `BUILD_FLAVOUR`.
      **Two judgement calls for the owner.** 250 a press is a figure neither doc names. And
      the button goes at launch but the credits do not: a save is a save, so a tester who
      installs a launch build over a beta keeps whatever they granted themselves, and that
      new counter is the only thing that can say so. See the log entry.
- [x] **Feedback button.** So bug reports arrive with context instead of scattered
      messages.
      Done on 2026-12-14. REPORT A BUG sits in the tablet header, on every page in every
      build, and puts a filled-in context block on the clipboard with a copy saved under the
      save path. The clipboard is the primary route because that is what ends the scatter:
      the context travels inside the message the tester was already going to send. The header
      rather than a home-screen tile because a report names the screen it was filed from,
      which it cannot do if the tester has to walk back to the launcher first.
      **Deliberately not beta-only**, unlike the tester top-up: twice now a run has found a
      tester-facing feature compiled out of the build the testers are handed, and gating this
      one would have set up the third. **The context was unusable without a build id** — every
      beta build mints another timestamped folder and the version string is never bumped, so
      "it broke in the beta" is true of all of them; the report now carries
      `Application.buildGUID` and the build log prints the same GUID beside the output folder.
      85 assertions in a new `FEEDBACK` suite. **Two judgement calls**: there is no form, no
      endpoint and no mail — where a report should be sent is an owner decision, not a run's —
      and a report carries the player's log path but not the log itself. See the log entry.

## Cars as property

- [x] **Car valuation.** One number per car, used by pink slips, selling a car back
      and part resale. Build it once and properly; three systems depend on it.
      Done on 2026-12-14. `CarValuation` is pure arithmetic over a whole car description plus
      one state-reading verb, because a pink slip compares two cars and a valuation that reads
      the save cannot help being worth different numbers to the two sides. Whole credits held
      in `long` and rounded down, fractions per mille, no floats.
      **The item's real content is money that must not exist.** One number used for both buying
      and selling is a money printer, so the spreads are most of what the suite checks, swept
      rather than sampled: a dealer pays 70% of value, a part fetches 50% of the lowest price
      the game sells it at, and a fitted part 60% of that again.
      **A live loophole was closed on the way.** `PartPrice` worked the 25% wholesale discount
      out inline, so a resale priced off retail would have paid a shop owner 50 for a part they
      had bought at 45 — buy, sell, repeat. The discount is now `WholesalePartPrice`, worked
      out without asking who is at the counter, and every resale is priced off it, so no buyer
      in the game can sell a part back for more than they paid, whatever discounts they hold.
      The depreciation floor the scope doc asks for lives in the valuation rather than in the
      damage system that will produce the damage: the save records a wreck honestly, down to
      nought, and the valuation refuses to price a body below a quarter. Fitted parts are added
      at resale and are not scaled by condition, so pulling a part off and selling it pays the
      same as selling the car with it on. 78 assertions in a new `VALUATION` suite, which
      writes entirely inside an isolated store and so has nothing to snapshot or restore.
      **Two judgement calls.** The three spreads are figures neither doc names. And the one
      car's body value is the starting allowance (150) by reference, because that allowance is
      defined as "enough to get into a cheap car" — turning one turns both.
      **The exposure the next three items walk into is unchanged and now costs money**: part
      ownership, and so part resale value, is keyed off the catalogue index. See the log entry.
- [x] **Cars listed in the paper.** Pre-built cars for sale in the classifieds.
      Done on 2026-12-14. Three cars in `CarCatalog`, drawn on a new CARS page in D-BAY.
      **The paper a run would have reached for is dead code**: `DripKingsNewspaperView.cs`
      is referenced by no script, scene or prefab — the live classifieds is the tablet's
      D-BAY app — so listings written into the newspaper view would have been invisible in
      the game, which is the fourth tester-facing feature this queue has found built into
      something nobody reaches. Not deleted; it is not this item and not a run's call.
      **An asking price is derived from the valuation, not typed beside it.** A listed price
      and a valuation are two numbers for one car, and a listed price below the dealer's
      offer makes the paper a money printer. What a seller declares is a markup that cannot
      go below nought, so the loop cannot be written rather than merely being tested for;
      the suite sweeps the property across cars no listing uses yet, because the listings
      the next items add are the ones nobody will check.
      **Listings carry a stable `Id` from birth** and `IndexOf` is the only bridge back to a
      position. Part ownership is still keyed off the catalogue index, which three runs have
      now flagged; cars become property in the very next item, so whatever records an owned
      car must key off the id.
      113 assertions in a new `CARS` suite. **Two judgement calls.** The cheapest car asks
      exactly the opening allowance (150, by reference, not a second 150), which the gate
      pins — a credit either way and "enough to get into a cheap car and no further" stops
      being true. And D-BAY still opens on PARTS, because a page of cars nothing can buy yet
      is a worse first screen than the one that works. See the log entry.
- [x] **Buying a car.** Ownership as a concept, not one fixed race car.
      Done on 2026-12-15. `CarOwnership` holds the record: cars keyed by their listing id,
      a roster in purchase order, a car being driven, and `TryBuy` paying the paper's asking
      price out through `ClassifiedsMarket.TrySpend`, which is now public as the one debit
      verb beside `Receive`. **A bought car is written down, not looked up** — body value and
      condition are copied into the save at purchase, so the catalogue is an advertisement
      from that moment and a listing re-priced, re-ordered or withdrawn cannot reach back
      into what somebody already owns. That is the catalogue-index exposure four runs have
      flagged on parts, met rather than inherited; parts still have it.
      **The item creates a money printer if fitted parts are left alone.** Part fitting is a
      flag on the save, not on a car, which cost nothing while there was one car: with two,
      `FittedPartsValue` counted against every car values one brake kit once per car and
      pays for it again on every sale. Until parts are keyed per car, the parts go on the
      car being driven and the suite prices the whole fleet to hold it.
      **Two judgement calls.** The starter car stayed outside the record — not property,
      not sellable, still there for a player who owns nothing — because granting it would
      open a fresh save with the allowance *and* a car the dealer pays for, which is more
      than "enough to get into a cheap car and no further". And a first purchase takes the
      wheel while a later one only joins the fleet. Condition is now per car, through the
      same `CarValuation.SetCondition` the damage item will call. 98 assertions in a new
      `OWNERSHIP` suite. **Owning a different car does not yet change what you drive**: no
      handling, no stats, no visuals. See the log entry.
- [x] **Selling a car back.** The escape hatch when a player is broke and stuck.
      Done on 2026-12-15. `CarOwnership.TrySell` pays `SellBackPriceOf` in through `Receive`,
      tears up the car's three keys and its roster entry, and lands a player who sold the car
      they were in into their newest remaining car, or the starter car when the fleet is empty.
      Selling the last car is allowed — it is the case the item exists for — because the starter
      car sits outside the record and catches them.
      **The item's real content is the fitted parts.** Fitting is a flag on the save, not on a
      car, so a sale of the car being driven is paid for the parts bolted to it; leaving those
      flags alone pays for the same brake kit on the next car and the car after that. A sale
      that was paid for parts now releases them, **ownership included** — clearing the fitting
      alone would leave the part refittable for the labour charge and sellable again, a printer
      with an extra click in it. Selling a car you are not sitting in is priced without parts and
      takes none, so keeping a part costs 9 credits of offer: a choice, not a loophole.
      116 assertions in a new `SELLING` suite, including the buy-and-sell-back round trip run as
      a loop until the balance refuses the next purchase, rather than reasoned about once.
      **Two judgement calls.** Landing in the newest remaining car rather than the loaner, where
      the buying item deliberately moves nobody. And `SELL` lives on the D-BAY listing row,
      because that row doubles as the only place a car appears — so a car whose listing left the
      paper would have no row and no way out. Nothing withdraws a listing today; the day
      something does, that screen needs a fleet of its own. See the log entry.
- [x] **Wrong-part purchase and resale.** Listings weighted toward what fits, not
      filtered to it, so the mistake stays possible and recoverable.
      Done on 2026-12-15. Parts declare a body, cars declare the body they are, and
      `PartFitting` is the join above both catalogues: one mapping, a drawing order that is
      always a permutation of every listing, never a subset. Buying a wrong part is allowed
      and costs full price; **fitting it is refused**, which is where fitment stops being a
      label; `ClassifiedsMarket.SellPart` is the way out, priced so no buyer in the game can
      sell a part back for more than the cheapest the game sells it for.
      **The parts catalogue was deliberately not grown, and that is this run's main judgement
      call.** `CustomerFlow.NeedFor` is a modulus over `PartCount`, so a fourth listing would
      have quietly turned the 180-day sweep into a different table and taken the demand
      finding with it; `CatalogRowCapacity` is three and pinned by the gate; and part
      ownership is still keyed off the catalogue index, which this is the item that would
      have detonated. Fitment mattering needs two fitments among the listings that exist, not
      more listings. **A car's body is written into the save at purchase**, like its body
      value, so a re-classed listing cannot reach into a car somebody already owns. 193
      assertions in a new `FITMENT` suite.
      **Three judgement calls for the owner.** The starter car is a coupe, so a new player's
      first purchase cannot be the mistake. A part stranded by changing cars stays fitted and
      merely reads as wrong. And the haircut is steep: 110 out, 41 back. See the log entry.

## The clock and earning

- [x] **Day/night cycle.** Drive what is available rather than just the lighting.
      `SimulationClock` already ticks days.
      Done on 2026-12-15. Three parts, because the item is not a cycle without all three.
      `SimulationClock` gains a phase on its own key — **one clock, not two**: the rollover is
      the only verb that moves the date as time passes, and `AdvanceDay` leaves the phase
      exactly where it was, which is the property that keeps the 180-day sweep's table
      identical (TUNING unchanged at 139). `DayNightCycle` is the rule table: a row per
      activity, the hours it keeps, and whether this build reaches it. And the hub got the
      only thing in the game that moves the day on — **nothing did**, so a phase that gated
      anything would have locked a save into whichever half it was in, permanently.
      **Today's checkpoint race is deliberately not a row**: it is neither the legal circuit
      nor a street wager, and declaring it night-only to make the table look busy would have
      stranded every save sitting in daytime. The two rows that exist keep no hours, the
      tablet's because D-BAY is where a broke player sells a car or a wrong part back and an
      escape hatch with opening hours is not one. The hub offers every reachable row and no
      planned one, asserted **both ways**, which is the bug class this project has now met
      five times. 562 assertions in a new `CYCLE` suite.
      **Two judgement calls.** A player passes time by pressing a button rather than by a
      timer, which follows the clock's own design but means a night costs nothing and earns
      nothing until the next four items land. And no activity that exists keeps hours, so the
      table governs nothing yet — this is the mechanism, not a behaviour change. See the log.
- [x] **Daytime jobs from the paper.** Errands and deliveries. This is the floor
      under the economy: always available, covers fuel and repairs, never funds a
      shop. Keep it generous for beginners.
      Done on 2026-12-16. `DayWork` is three rounds off the paper, one each a day, in
      daylight, drawn on a new DAY WORK page in DK JOBS and paid in through `Receive`.
      **"Always available" and "never funds a shop" cannot both be facts while time is
      free** — a player passes a day by pressing a button, so any unrefused wage buys a
      shop eventually. The board is therefore *relief* work with a ceiling: open below the
      cheapest car in the paper plus the dearest part fitted to it, derived from those
      prices rather than typed, and lower for a shop owner because their parts are
      wholesale and their labour free — which is the spec's own "save the squeeze for
      players who already own a shop". `HighestReachableBalance` states the most the board
      can ever leave in a balance; the gate pins it under the shop price, then grinds 200
      days to prove it and 60 more, spending everything, to prove the floor still pays.
      **Day work is the first lane the clock actually governs**, so a night finally costs
      something: the board refills in the morning. Rounds are keyed by a stable id from
      birth, unlike part ownership. 868 assertions in a new `DAYWORK` suite.
      **Three judgement calls for the owner**: the ceiling qualifies the item's word
      "always"; 18/28/40 a round is a figure neither doc names; and the real fix for a free
      day is a cost of living, which arrives with the Risk items. See the log entry.
- [x] **Legal circuit races.** Daytime racing, no police, known payout.
      Done on 2026-12-16. `CircuitRacing` is a card of two sanctioned events, one per course,
      each stating its entry fee and its purse before a credit moves; the CIRCUIT button on the
      hub opens the card, an entry is paid through `TrySpend` and a finish is paid through
      `Receive`, in daylight only, once per event per day.
      **The payout this replaces was neither known nor bounded, and that was the item.**
      `CheckpointRace` carried `finishReward = 50` and handed it over through
      `LocalGarage.AwardCredits` on every crossing of the last gate — undeclared to the player,
      unrecorded in the save, round the outside of the one credit verb — and `R` resets the
      race, so a finished course paid 50 credits again on every lap. Fifty a lap, no day spent,
      no ceiling: the mechanic shop was ten laps away, and every balance in every playtest of
      this build rests on it. A purse now needs an entry taken today **for the course actually
      finished**, which is checked rather than assumed: without it an entry into the long coast
      event could be collected by driving the four-gate district.
      **Practice is still free and now says so.** The hub's track buttons load a course with no
      entry and no purse; both finish lines read "PRACTICE RUN - NO PURSE" instead of
      "+0 CREDITS", which would have told a player their winnings went missing. 1326 assertions
      in a new `CIRCUIT` suite, including a hundred finishes on one spent entry and a 120-day
      season walked day by day against what the card could possibly have paid.
      **Three judgement calls for the owner.** 10/60 and 25/150 are figures neither doc names,
      pinned only by properties: a day of racing out-earns a day of relief work and cannot buy
      the shop. There is no par time — a purse that depended on a lap time no batch gate can
      drive would be a number nobody believes, so finishing is the achievement. And the entry
      is charged at sign-up and not refunded, so a player who enters and abandons has paid for
      a place they did not take. See the log entry.
- [x] **The hangout.** A place to drive to at night where NPC racers turn up.
      Done on 2026-12-16. `StreetHangout` is the yard off the south connector, behind the
      warehouse in the test district: a fixed spot in a scene that already exists, placed in
      the 7.5-metre gap between the road's asphalt and the warehouse's north face and clear of
      all four checkpoint gates, so driving out is arriving somewhere rather than opening a
      screen that calls itself a location. THE HANGOUT on the hub is its door, and the lane in
      `DayNightCycle` flipped from planned to open — **the first lane that opens at night
      rather than shutting at sunset**, which is what finally makes the clock worth moving in
      both directions: until now every governed lane was a daylight one, so the hub's own
      caption read "NIGHT OPENS NOTHING NEW YET".
      **Who turns up is a cadence, not a lottery**, and that is the one real design decision
      here. Each racer comes out every N nights from a first night of their own, so a date
      always draws the same crowd and a player can learn that ORTIZ is a five-night regular.
      Drawing a face at random is the exact defect item 7 found in the demand model — a
      returning customer drawn uniformly from a growing roster meant nobody was ever seen
      twice — and learning the regulars is the entire content of a hangout before wagers
      exist. The host keeps a cadence of one, so the yard is never empty after dark; the gate
      holds that floor over 400 nights rather than trusting five cadences to overlap.
      **No wager, no tell, no priced opponent car**, deliberately: those are the next two
      items, and the cars item set the precedent that inventing an attribute before the item
      that reads it is a guess later code has to honour. What this item does leave them is the
      identity they need — a stable id per racer and a met-record per save, keyed by id and not
      by cast position, which is the exposure eight runs have now flagged on parts.
      2766 assertions in a new `HANGOUT` suite. **Three judgement calls for the owner**: the
      yard is in the test district rather than on the coast run, five racers and their cadences
      are figures neither doc names, and the cars parked out there are primitive blocks in the
      district's own visual language rather than real models, which is an owner decision further
      down this queue. See the log entry.
- [x] **Wager negotiation.** Each opponent has a private accept band; too high is
      refused, too low is laughed at. Needs a per-opponent profile and a readable
      tell, or naming a number is a coin flip.
      Done on 2026-12-16. `StreetWager` is the haggle: a band closed at both ends, derived
      rather than typed from the two numbers the cast row now carries — the share of the paper's
      dearest car the man turned up in, and how much he rates himself. The tell is those same
      two halves in words and never a figure: no digit appears in either line, so no screen can
      print the answer the item exists to make a player read. **The spec's own two numbers are
      pinned by the gate** — somebody out there laughs at 100 and calls 200 dreaming — which is
      what holds a band narrow enough that it has to be read.
      **The real answer to "a coin flip" is not the tell alone.** A coarse read makes a first
      guess good and does nothing about the tenth, which is the spec's own worry about spamming
      until something sticks. So every refusal is written down per racer, keyed by id, narrowed
      rather than overwritten and surviving the night it was learned in, and a racer hears three
      offers a night. A player who reads the car and the man lands it tonight; one guessing
      blindly closes in over several nights; nobody binary-searches a band in one standing.
      **No credits move, and that is this run's finding.** A wager is settled by racing and
      nothing in this build can beat you: the yard's cars are parked blocks, and the circuit
      item already ruled out par times as a payout nobody would believe. Paying out on a
      handshake would rebuild the unbounded finish reward that item closed. **There is no queue
      item for the street race itself** — this queue runs wager, pink slips, damage, police — so
      both wager items have nothing to settle them. That needs an owner decision; see the log.
      1118 assertions in a new `WAGER` suite. **Three judgement calls**: three offers a night
      and a ten-credit step are figures neither doc names; the cast's five ride values and
      nerves are mine; and walking away from a handshake costs nothing, because nothing was
      staked.
- [x] **Pink slips.** Car against car. Needs valuation, and a rule for what happens
      when a player stakes their only car and loses.
      Done on 2026-12-17. **The dead-end rule was already answered, by something built three runs
      ago.** The scope doc offers two ways out — refuse the stake when it is the player's last
      car, or guarantee a way back in — and the starter car plus the day-work board is the second:
      a fleet down to nothing lands the player in a loaner nobody can take off them, and relief
      work pays in the morning whatever the balance. So the last car **may** be staked, and the
      page says what losing it costs before they do it. Refusing would have made the item
      unreachable for most of the beta, since a player owns exactly one car for a long time, and
      would have protected a hatch that is already open. The gate checks the guarantee as a
      property — no cars, no credits, still a car to drive and a round that pays — rather than
      trusting the comment.
      **What is refused is the starter car itself**, and that refusal is load-bearing rather than
      tidy: the loaner is worth more than the lowest bar in the yard, so without it a player with
      no property could stake the one thing that catches them.
      **A slip is one-ended where a cash wager is closed at both ends.** He cannot be asked for
      more than the one car he turned up in, so too little car is a refusal and too much is a
      gift; the other end is closed by the player, with arithmetic they can see. **Which is why
      this page prints both valuations while the haggle's tells still carry no digit** — that
      asymmetry is the difference between weighing a trade and reading an opponent, and the gate
      asserts it from both directions in one place. How much car he wants comes off the same nerve
      the cash band uses, so one tell stays true of both stakes.
      **No car changes hands, and that matters more here than it did for cash**: nothing settles a
      street race in this build, and handing over property on a handshake would be worse than
      paying a purse for merely finishing. 286 assertions in a new `SLIPS` suite.
      **A real defect was found on the way and fixed at the cause.** A stake on a car that was
      sold read as void but was never cleared, and a listing goes back in the paper when its car
      is sold — so buying the same car back the same night brought the stake back to life against
      a car the man never looked at. **A car id is not unique over time**, which anything
      remembering a car across a sale now has to know; `TrySell` clears the stake the way it
      already releases the parts.
      **Three judgement calls.** 700 to 1100 per mille is a figure neither doc names. A slip is
      priced at full value rather than at the dealer's 70%, because there is no dealer in a dark
      yard. And `CarOwnership.TrySell` now names `PinkSlip`, pointing a low-level record at a
      high-level feature — the same mutual reference `CarValuation` and `CarOwnership` already
      have, and the alternative was leaving the resurrection in. See the log entry.

## Risk

- [x] **Damage and repair cost.** A bill paid at a shop with labour, so damage feeds
      the garage economy.
      Done on 2026-12-17. `CarRepair` is the knock and the bill: a pure impact rule, damage
      written onto the car being driven, and a quote itemised into parts and labour on a new
      BODYWORK page in DEP BOYS, paid through `TrySpend`. Labour is the half owning the shop
      removes, which is the garage economy the item names and the payoff the code already gives
      for fitting a part.
      **The materials figure is the only one here that is not a judgement call, and it is the
      whole item.** A repair raises what a car is worth, so a bill cheaper than the value it
      restores turns a damaged car into something to buy, mend and sell: a flipper pays at
      least a car's damaged worth, since an asking price can never go below it, and is paid 70%
      of its mended worth. Pricing the materials at exactly what they put back cancels those two
      and leaves every flip in the game losing the dealer's 30%, for any car, any markup and any
      condition — proved rather than sampled, the way `WholesalePartPrice` closed the part-resale
      printer. Price them any lower and that proof fails the day somebody lists a wreck.
      **Which leaves repair a cost of racing rather than an investment, and that is the honest
      answer rather than a gap.** Nothing in this build makes a damaged car drive differently,
      so mending one can never pay for itself. What makes it a decision is when a player pays it
      and whether they own the shop.
      **The kindness rule is held as a property rather than a number**: a loaner wrecked as far
      as the save can record is still mendable on the opening allowance, and because the
      loaner's body value *is* that allowance the whole bill works out at a fixed share of it —
      975 per mille as these numbers stand. That ceiling is what sizes the labour share.
      **The ground is not a wall**, which is the defect this run avoided rather than found: a car
      rests on the road and re-contacts it over every bump, so the rule asks which way a surface
      faces before it asks how hard, and a rule reading speed alone would have billed a player
      for driving. 1459 assertions in a new `REPAIR` suite, CUES 91 to 105, TUNING unchanged.
      **Three judgement calls.** 300 per mille of labour, 180 per mille as the worst one hit can
      do, and 6 to 28 metres a second as the band a hit is read off are figures neither doc
      names. And a repair restores to mint and leaves no history, deliberately — the history is
      the very next item. See the log entry.
- [x] **Value loss on repair, with a floor.** A repaired car is worth less, but
      depreciation must bottom out or a well-driven car becomes worthless.
      Done on 2026-12-17. A repair now puts a rebuild on the car's record, and the record is the
      half no repair takes off: the count is per car in `CarOwnership`, what it costs the car is
      `CarValuation.HistoryPermille`, compounding so the first rebuilds cost most, and where it
      stops is `CarValuation.HistoryFloor` — in the valuation beside the condition floor, for the
      reason that one gives. **The two floors multiply rather than replacing each other**, which
      is deliberate: condition is what is wrong with a car today and history is what has been
      done about it, so the worst a body can ever book is a quarter of three-fifths of itself,
      and still never nothing.
      **The bill had to be re-priced or the repair item would have started lying.** A repair
      raises what a car is worth and lowers it in the same movement, so the materials are quoted
      against what the work actually leaves behind. Priced against a history the car will not
      have, the no-profit guard reads backwards as a charge for value the player never receives.
      **A scratch is now refused rather than sold**, which is the one new refusal this needed: a
      rebuild costs standing value whatever it mends, so mending a showroom-fresh car would
      destroy more than it restores. The band where the shop says no is not typed beside the
      rule — it falls out of the loss rate, which is the showroom grade's own complement — and it
      lifts by itself once a car reaches the floor, because a rebuild then costs nothing.
      **A real exposure was closed on the way**: a history is cleared when a car is sold and
      again when one is bought. A car id is not unique over time, so without that a brand-new car
      inherits an earlier car's rebuilds and is charged a price the paper no longer justifies;
      the gate holds that washing a history is never cheaper than keeping the car. 1597
      assertions in a new `HISTORY` suite.
      **Three judgement calls.** 50 per mille a rebuild and a floor at the paper's Used grade are
      figures neither doc names, though both are written as references rather than as numbers.
      And the loaner carries a record like anything else. See the log entry.
- [x] **Police in street races.** Not every race. Pull over or run.
      Done on 2026-12-17. `StreetPolice` is whether they turn up and what the player picks.
      **"Not every race" is a rule rather than a dice roll**, which is the one real design
      decision here: three terms decide it, two of which the player steers — what is on the line
      as a share of the dearest car in the paper, how known the face is out there (the yard's own
      `NightsAttended`, so no counter was added), and the heat the law already has on the car. A
      small handshake draws nobody however known the player; the biggest draws them; **a whole
      car on the line is most of the way there on its own**, which is the right shape — the
      biggest stake in the game is the one that brings the law. The scope doc's own cheap first
      pass is a heat timer and a dice roll; the timer is taken and the roll is not, for the reason
      the demand model and the yard's cadence both give.
      **Running is a gamble, and the gamble is in the night.** How much heat it takes to be caught
      moves with a per-night figure that is fixed for a date and unreadable across dates, so there
      are three honest bands: cold and you always get away, hot and you never do, in between it
      depends on the night. The gate walks all three across 400 nights. `HeatTell` carries no
      digit, asserted, because a player who can read the exact bar has an inequality rather than a
      choice.
      **Nothing is charged, suspended or damaged** — that is the next item, and a season of stops
      is asserted to move no credits, no cars, no condition and no rebuild. What the two picks
      already differ by is the night: pulling over calls the race off and cools the law, running
      keeps the stake standing and heats it. **That makes this the first thing in the build that
      can take a night away from a player out there.**
      **A stake is recorded by the verb that strikes it**, not read off the standing handshake,
      because a handshake can be walked away from and a player who calls the race off as the
      lights come on has not called off the police. 1460 assertions in a new `POLICE` suite.
      **Three judgement calls, and one problem that is not mine to fix.** The grace is three
      nights and the heat figures are mine; neither doc names any of them. The beginner grace is
      filed by this queue under the item below, but it is a rule about whether they turn up, so it
      landed here. And **there is still no street race**: four runs have now said it, so a stop
      interrupts a stake rather than a race, and "keep the winnings if you get away" keeps a night
      that pays nothing. See the log entry.
- [x] **Fines and licence suspension.** Running and getting caught costs more than
      pulling over: heavier fines, suspension, worse wreck. Decide what suspension
      actually blocks. Keep police away from a beginner's first races.
      Done on 2026-12-18. `PolicePenalty` prices what `StreetPolice` decided.
      **The two picks are different kinds of thing rather than two sizes of one**: pulling over
      is a roadside fine and nothing else, being caught is a heavier fine plus the licence plus
      a wreck worse than anything a course can do, and getting away still costs only the heat.
      **Every fine is capped in days of the day-work board** rather than at a figure, because
      the stake can be a whole car and a punishment the economy cannot pay off is the end of a
      save rather than a punishment. A pull-over is capped a second time at what is on you, so
      only a catch can leave a debt - which is what keeps a suspension out of the pick that is
      not meant to carry one.
      **What suspension blocks is the sanctioned circuit and nothing else**, which is this
      item's one real decision: blocking everything bricks the save, blocking the yard would
      mean the punishment for street racing is that you may not street race, and the circuit is
      both the best legal income and the one thing a licence is actually for. The board, the
      tablet and the yard stay open, and the way back out is walked in the gate on the board
      inside a bounded number of days rather than asserted as a figure.
      The ban is a date read against the clock, so nothing ticks it, and both picks call the
      price from inside the verb that resolves them so no stop can go round it. The beginner
      grace this item asked for was already filed under the item above. 681 assertions in a new
      `PENALTY` suite, and the police suite's old "nothing is charged" section was rewritten
      rather than deleted: it now holds the join.
      **Three judgement calls, and the same missing thing.** The two fine shares, the day caps
      and the seven nights are mine; neither doc names any of them. And **there is still no
      street race**: five runs have said it, so a fine is charged for an interrupted handshake
      and the ban takes away a circuit the player could have entered rather than one they were
      going to. See the log entry.

## Skills and businesses

- [x] **Skill system.** Simple installs unlock as miles accumulate. Heavier jobs stay
      with the shops until the player owns one.
      Done on 2026-12-18. `MechanicSkill` carries the odometer and grades every listing.
      **Nothing in this project counted a mile**, which is the thing the item's first
      sentence named and the build did not have: the only "miles" in the codebase was a
      speed readout that accumulates nothing. So the miles are added from inside the two
      verbs that resolve having driven somewhere, `DayWork.Take` and `CircuitRacing.Settle`,
      each round and each event stating its own distance, because miles a caller has to
      remember to add are miles that get forgotten.
      **Simple and heavy are derived from the catalogue's own labour charges** rather than
      flagged per entry, so a job is heavy relative to the hardest job in the book and
      re-pricing labour moves the line with it. The suite holds the property the item's
      second sentence rests on - that the book carries at least one of each.
      **A shop buys the job, it does not teach it**: the two questions are answered
      separately, so a shop owner reads as having paid their way out of a heavy job rather
      than as having learned it.
      123 assertions in a new `SKILL` suite, and one existing assertion in `DAYWORK` was
      rewritten rather than deleted: the relief ceiling now falls when a player learns to
      fit the simple parts, so the grind's bound is read before the loop instead of after.
      **Three judgement calls, and two problems that are not this item's to fix.** The ten
      miles per credit of labour, the per-round distances and the per-event distances are
      mine; neither doc names any of them. And the two holes are named in the log: the board
      grants miles for errands the player never actually drives, and the only heavy listing
      in the book is coupe-only, so a sedan player never meets the second half of this item.
      See the log entry.
- [x] **Gas station as a business.** Purchasable, with its own demand.
      Done on 2026-12-18. `GasStation` is a forecourt and the motorists who fill up at it, and
      what makes it a second business rather than a second copy of the garage is that
      **its stock costs money**: the shop stocks its shelf for nothing, a forecourt buys its
      fuel before it sells it, so this is the first thing in the build that has to be funded as
      well as bought. The price says so — the garage's price plus a full tank at wholesale, 950
      CR as these numbers stand — and a bought station arrives with that tank, because an owner
      who could not afford to fill it would be standing in the dead end this queue keeps
      reaching from new directions.
      **The demand is the model's own, not a second one.** The five weights, the buy threshold,
      the reputation deltas and the loyalty floor come out of `DemandSettings`, which the spec
      insists is one object; what is new there is only what a forecourt has and a parts shop
      does not. Two factors are made of different things and both are argued in the code: stock
      is read against the tank's capacity rather than per unit, and turnaround is the day's
      pumps rather than a queue in days.
      **Nothing here draws a need and nothing here borrows the shop's clientele.** Every car
      wants the one thing sold, so `CustomerFlow.NeedFor` is untouched and the 180-day table is
      the same table — TUNING unchanged at 139. And the catchment is a fixed population of
      motorists with their own refuel intervals, which bounds the clientele the way the shop
      needed a ring and an eviction cursor to, because **a tank empties on its own: the return
      edge is structural here where the shop had to engineer it.** A motorist who gives up on
      the place is replaced rather than lost, or the catchment could only shrink and revenue
      would decay however the weights moved — the exact false finding two runs went to unpick.
      **Answered positive, with real figures.** Payback on day 30 at 3 CR a fill; 96% of trade
      captured over 150 days with 59 of 60 motorists repeating. Run dry for sixty days instead:
      18% captured and 175 motorists lost against 10. So **the tank is what binds, not the
      pumps**, and the one thing the business asks of its owner is the one thing it cannot do
      for itself. 132 assertions in a new `STATION` suite, 13913 in all, none lost.
      **Three things for the owner.** The pump price, the pump throughput and the lapse delay
      are figures neither doc names. Nothing in this build burns fuel, so the player's own car
      never buys a tankful — this demand is NPC-only until needs regenerate. And this is the
      **first passive income in the game**: 33 CR a day for pressing nothing, which the scope
      doc's runaway-wealth warning is about. See the log entry.
- [x] **Let the owner price the pumps.** The station ships at 100% of the pump baseline and
      has no control surface, so the one number the demand model scores a forecourt on is the
      one number a player cannot touch. Add the markup, defaulted to standard, with a cue
      saying what the asking price is as a share of the baseline — what is true, never which
      to pick, in the `PlayerCues` style. Owner's words: set standard with help cues, but they
      can change the markup and be told what percentage over it is.
      Two things to settle while in here. **The baseline is the only average that exists**
      until a second station does, so the cue compares against `GasStation.PumpPricePerFill`
      and says so, rather than implying a market that is not there. And **the optimum is
      static**: a fixed catchment and fixed weights mean there is one best markup, which a
      player finds once and never touches again — a dial with a right answer is a lookup, not
      a decision, and it is the opposite of what the wager haggle earns its keep by. Either
      accept that for beta one and say so on the page, or give the right answer a reason to
      move: a wholesale price that changes week to week, a catchment that grows when it is
      undercut, or a second station. Do not build the second station as part of this item.
      Done on 2026-12-18. The markup is a dial on the save and not a figure in `DemandSettings`,
      which is the decision the rest follows from: a tuning set is a designer's input and an
      asking price is a player's state, so a sweep goes on reading the set it was handed while
      a forecourt reads the dial, and an untouched dial falls back to the set's own share —
      standard is whatever the tuning says standard is, spelled once. **Both ends of the band
      are derived, not chosen**: the floor is what the fuel costs, where the forecourt still
      serves its catchment and keeps nothing, and the ceiling is the share past which nobody
      fills up at all, so the dial stops where the slope does and the cliff stays reachable
      from a tuning set. **The static optimum was accepted and measured rather than asserted.**
      Swept across the band: 5940 CR at 150% against 1989 CR at standard, best share the top of
      the band, 95% of trade captured there — so the right answer is "ask the most you can",
      the page says in as many words that this is a dial you set rather than watch, and the
      remedies the item lists are the owner's to choose. 228 assertions in `STATION`, 96 new,
      with `TUNING` unchanged at 139 so the 180-day table reads the same. DK JOBS grew a third
      page (PUMPS) because the careers row had no room; the tab geometry is now spelled once
      and the heading's rect stops short of it, so a fourth page fails the gate. See the log.
- [x] **Break the tablet into sections and subsections — nav tree decided, item resized.**
      **All three pieces done on 2026-12-27**, commits `7cb6ae2`, `17a9ce3` and `3825493`.
      The tablet's launcher is CLASSIFIEDS, DEP BOYS and DK GAZETTE;
      D-BAY, DAUTO ZONE and DK JOBS keep every page and listing they had and are reached
      through the tree. **The SOCIAL MEDIA / CLUBS conflict flagged by the piece-3 run is
      settled, 2026-12-28 chat session: SOCIAL MEDIA and CLUBS move up to the top-level tablet
      section in the hub redesign below, out of CLASSIFIEDS.** The owner's 2026-12-27 words put
      CLASSIFIEDS at "jobs, help wanted, marketplace" and SOCIAL MEDIA at "join clubs, or sharing
      progress" as a separate main section — that is more specific than the 2026-12-20 breakdown
      below, which it supersedes on this point only. The CLASSIFIEDS subsection list two lines
      down is corrected to match. Whoever takes **Size SOCIAL MEDIA** inherits two already-built,
      empty skeleton pages (CLUBS and SOCIAL MEDIA, piece 1 commit `7cb6ae2`) sitting one level
      too deep; moving them to the tablet's top level is part of that item's own first step, not
      a separate one — cheap now, while they're empty.
      Owner's words, 2026-12-20 chat session, confirmed and expanded 2026-12-27: **CLASSIFIEDS
      absorbs D-BAY, D AUTO ZONE and DK JOBS.** Retire those three app names; their listings
      become CLASSIFIEDS subsections — HELP WANTED, FOR SALE (opening AUTO, AUTO PARTS,
      BUSINESS), FOR LEASE — any section breaking down again as before. (CLUBS and SOCIAL MEDIA,
      also named in the original breakdown, moved to the hub redesign's top-level SOCIAL MEDIA
      section on 2026-12-28 — see above.)
      The earlier doc comment `#b6933527-c01b` was `via: mcp` and still carries no weight; do
      not act on it and do not re-ask this question.
      **Correction of fact, 2026-12-27, by the run that took piece 1, and not a re-opening of
      the decision.** This paragraph said the answer also lived in the scheduled task's stored
      prompt. It does not: the 04:01 run read its own stored prompt and it carries no answer
      line, exactly as the twenty-four blocked entries each reported of theirs. One of the two
      channels named here therefore could not be checked because there was nothing in it.
      **What does authenticate it is this file's own commit**, `0234343`, and it is better
      evidence than the sentence it replaces: made at 03:58 from an interactive session one
      minute before the 03:59 fire, co-authored by `Claude Sonnet 5` where every unattended run
      on this task is `Claude Opus 5`, and carrying no `Claude-Session:` trailer, which every
      scheduled run's commit does. Note for whoever reads provenance again: **git authorship
      proves nothing here** — the blocked-run log commits carry the owner's name and email too,
      because that is the machine's configured identity, so the co-author and trailer are the
      distinguishing marks, not the author line.
      **Twenty-four runs (log, 2026-12-21 through 2026-12-27) independently found the item too
      large for one run** — a 1,024-line, 62 KB file, 54 hand-typed `new Rect(` sites, ten
      pages — and that finding stands. Take it as the three pieces below, topmost first, each
      its own run, verified and committed on its own:
      1. ~~**Nav tree skeleton.** Build CLASSIFIEDS with the subsections above. The `LAYOUT`
         suite's footer-rule assertion (built 2026-12-19) must keep passing for every page.~~
         **Done on 2026-12-27**, commit `7cb6ae2`. The tree is five sections, three categories
         under FOR SALE, a page for each and a way back up from every one. The shape decision:
         **a menu of rows, not a tab row** — `TabCapacity` is 3, the gate fails a fourth tab,
         and this app has five sections with one breaking down again, so tabs could never have
         carried it. `NavRowCapacity` is 5 and derived, so a sixth section fails the gate
         rather than drawing through the footer rule. LAYOUT went 127 assertions over 10 pages
         to 238 over 19; TABLET's navigation assertions 14 to 50.
         **One judgement call for the owner's eye: CLASSIFIEDS took D-BAY's home tile**, because
         the launcher has no seventh slot (two rows of three, and the third slot of row two is
         the beta tester's credit panel). D-BAY is *not* retired — its app, pages and listings
         are untouched and FOR SALE / AUTO and AUTO PARTS open it — but if you would rather the
         launcher kept a D-BAY tile until piece 3, say so and it goes back with a four-column
         grid instead. **And a finding for piece 3:** retiring DK JOBS from the `App` enum will
         fail `DayNightCycleSmokeTests`, which requires every open lane's display name to be a
         route a player can press and `PaperJobs` is named "DK JOBS". That lane has to be
         renamed or re-pointed in the same run that retires the app.
      2. ~~**Paging or scrolling list.** Replace the fixed-row-count pages (`CatalogRowCapacity`
         and its siblings) with real paging or scrolling, so a fourth listing does not need a
         fourth hand-laid screen. The parts lists on three screens already draw every listing
         with no clamp — checked by the twelfth-ish run and tripwired in `LAYOUT` rather than
         a `Mathf.Min`, because clamping would hide a part a player owns.~~
         **Done on 2026-12-27**, commit `17a9ce3`. Paging, not scrolling, and the reason is the
         gate: `LAYOUT` measures the world rect of every widget under the page node, and a
         widget scrolled out of a viewport still has a rect below the footer rule. Scrolling
         would have forced this project's one real layout check to learn about masks — to carry
         a list of widgets to excuse, which is the drift it was built to stop. A paged page
         draws only the rows on it, so every widget is a real widget and the walk keeps its
         meaning unchanged.
         `ListPaging` is the window arithmetic, in its own file, with no Unity types, so it can
         be swept against counts no catalogue has. `CatalogRowCapacity` was a literal 3 with its
         own arithmetic written out in the comment beside it and is now derived; `RowCeilingY`
         is derived from the pager strip, which is derived against the footer rule.
         **A page index is per screen, not per catalogue.** Parts are drawn on three screens off
         one catalogue, so one index would have turned D-BAY, DAUTO ZONE and the fitting counter
         together — right on each screen alone and wrong the moment a player walked between them.
         Nothing on screen tells the two apart; a `TABLET` assertion does.
         **Three suites carried the same tripwire, not one**, and the item was not done until all
         three inverted: `LAYOUT`, `CarCatalogSmokeTests.FitsTheScreen` and
         `DayWorkSmokeTests.BoardShape` each asserted a catalogue was no longer than one screen.
         Had only `LAYOUT` been changed, a fourth car would still have failed the gate for a
         reason that no longer existed, and this piece would have delivered nothing. They now ask
         that paging reaches every listing.
         **Two judgement calls.** The fitting counter's rows moved (404→392, step 54→48, height
         49→44) because its old third row ran to 561 — clear of the footer rule at 572 but
         straight through the pager strip; the alternative was two rows a page, splitting today's
         three parts to buy a control nothing needs yet. And the notice lines keep their full
         width while a list has one page, narrowing only when a pager appears, because these
         labels are drawn with wrapping off and the day-work notice already overflows its rect.
         **A finding the gate cannot see, and the root cause of it.** Those notices are `NoWrap`
         labels in fixed rects, so a line longer than its rect spills past it silently and the
         `LAYOUT` walk measures the rect rather than the glyphs — `DayWork.BoardNotice` is roughly
         1,070 pixels of text in a 950-wide rect today. That is the same hole piece 1 reported
         from the other end, and it is one bug, not two: nothing in this project measures text.
         Not fixed here — the band is 23 high and a second line needs 34, so the fix is either a
         taller band or shorter copy that belongs to `DayWork`, and both are their own item.
         LAYOUT 238 → 540 assertions, TABLET 50 → 81, CARS 115 → 122, DAYWORK 872 → 873; every
         other suite identical. See the log entry.
      3. ~~**Retire the D-BAY / D AUTO ZONE / DK JOBS tablet-home entries** once their listings
         live under CLASSIFIEDS, and update `Docs/TABLET_APPS.md` to match — it is stale since
         2026-11-26 and still describes the old five-app layout.~~
         **Done on 2026-12-27.** The launcher is CLASSIFIEDS, DEP BOYS and DK GAZETTE, drawn from
         `LauncherApps()` rather than typed per tile; the three retired names keep every page and
         listing and are reached only through the tree. `TABLET_APPS.md` is rewritten against what
         the build does today.
         **The precondition was read as the item's own pattern, not waited on.** "Once their
         listings live under CLASSIFIEDS" is not true yet — the leaves are skeletons that open the
         holding app, which is what piece 1 built and what piece 1 did for D-BAY when CLASSIFIEDS
         took its slot. Retiring the tiles on that footing moves where a player presses without
         moving a listing; waiting for the listings themselves would have left piece 3 blocked on
         work no piece of this item covers.
         **Two bugs the retirement created and this run had to fix, both of them the same bug.**
         `DayNightCycleSmokeTests.PlayerRoutes` walked the `App` enum, so an app counted as a
         route a player could press whether or not any screen offered one — D-BAY lost its tile in
         piece 1 and nothing failed. And three `PlayerCues` lines said "D-BAY in the TABLET" and
         "DK JOBS in the TABLET", which the moment those tiles went became the DEV REFILL failure
         in different words: a nudge naming a control that is not on the screen it names. The
         route list now reads `ReachableApps()`, the cues name the walk as well as the shop, and a
         cue naming a tile-less app without naming CLASSIFIEDS fails `CUES`.
         **AUTO PARTS now names two holders.** Parts are listed in D-BAY and DAUTO ZONE; the leaf
         named only D-BAY, which cost nothing while DAUTO ZONE had a tile and would have cost the
         whole app once it did not. `HoldersOf` returns a list and the leaf draws a button each.
         **The launcher squeeze piece 1 wrote about is over**, and that is the one thing here an
         owner might want back: three tiles fit one row where six did not fit two, so the tester
         credit panel takes the first free slot rather than a slot bought off an app, and a
         seventh app has room. If you would rather the launcher kept a D-BAY tile after all, it
         is one entry in `LauncherApps()`.
         The DK JOBS lane in `DayNightCycle` is untouched and still honest: the app exists and
         the name is still its heading. Piece 1's finding applies to retiring the enum member,
         which this piece did not do. See the log entry.
      No further reasoning about why this was blocked belongs in a future log entry; the
      history is settled and the log entries carrying it should not be re-argued.

## Hub and tablet as the main menu

Owner's words, 2026-12-27 chat session (not a doc comment). The tablet is reached from the
garage and becomes the game's main menu, titled with the game's main sections:
- **FREE ROAM** — choose one of your owned cars, rent a car, or call a taxi/Uber.
- **CIRCUIT RACES** — pick a race to sign up for from upcoming events. Wraps the existing
  `CircuitRacing` card; this is a tablet page onto it, not new race logic.
- **SOCIAL MEDIA** — join clubs, or share progress (Facebook-style). Nothing like this exists
  in the codebase yet, beyond two empty skeleton pages built as CLASSIFIEDS subsections before
  this was settled (see below) and still waiting to move up a level.
- **NEWS** — upcoming changes, bug fixes and updates. Renamed from DK GAZETTE; mostly static.
- **CLASSIFIEDS** — jobs, help wanted, marketplace. This is the item above, already decided
  and sized.

**Settled, 2026-12-28 chat session: SOCIAL MEDIA, with CLUBS under it, is this top-level
section, not a CLASSIFIEDS subsection.** See the correction in the item above.

Whether the hub's existing GARAGE / CIRCUIT / THE HANGOUT lanes stay as direct shortcuts
alongside the tablet, or fold entirely into it, is left to whoever builds the nav tree skeleton
above — the owner's words only commit to the tablet being reachable from the garage and
carrying these five sections, not to deleting the hub's other lanes.

**FREE ROAM and SOCIAL MEDIA were not sized, and were not to be started blind.** Unlike CIRCUIT
RACES and NEWS, which wrap something that already exists, a rental car, a taxi/Uber call, and
a social-media/clubs system have no existing code to wrap. Before a run took either, it was to
size it the way the tenth-through-twenty-fourth runs sized the tablet item above: find what
already exists, state the business in insertions-and-files terms the way the gas station's
two-commit, 3,026-insertion history does for "X as a business," and split it into run-sized
pieces rather than taking it whole. **Both are now sized** — FREE ROAM on 2026-12-28 into four
pieces, SOCIAL MEDIA on 2026-12-28 into three — and both sets of pieces sit below paint shop,
property listings and leasing in run order, which is where this paragraph put them unsized and
where sizing does not earn them a jump.

- [x] **Size FREE ROAM** (own car / rental car / taxi-Uber) and add its run-sized pieces to
      this queue. Do not implement anything in the same run that does the sizing.
      **Done on 2026-12-28**, commit `cd60521`. Nothing was implemented. The pieces
      are the four below leasing, where the paragraph above puts them; the findings are here.
      **What exists: nothing by that name, and more than nothing underneath it.** No file,
      type, key or string under `Assets` matches free roam, rental, rent-a, taxi, Uber,
      ride-hail or fare — the only hits in the repository are this queue, `AGENT_LOG.md` and
      `TABLET_APPS.md`. But the first third is nearly built: `CarOwnership` has `Roster()`,
      `Count`, `IdAt`, `ActiveCarId` and `TryDrive(id)`, and D-BAY's car page already draws a
      DRIVE button per owned car. "Choose one of your owned cars" is a second route to a
      control that is in the build, not a new one.
      **And the reason that third cannot be finished: what it chooses never reaches the
      world.** `RaceCarVisuals`, `ArcadeCarController`, `RaceHandlingFeedback`,
      `GarageVehiclePreview` and `CarBodyMesh` name neither `CarOwnership` nor `CarCatalog` —
      grep returns nothing in all five. The ownership run wrote this down ("owning a different
      car does not yet change what you drive") and it is still true, so a FREE ROAM pick-a-car
      page built today would move a label and nothing else: the dead-end control `CUES` exists
      to stop. Wiring it up needs per-body geometry or a prefab, which is **Source real car
      art** in the owner-decisions section. **So FREE ROAM's own-car third is blocked on the
      art decision rather than on code**, and piece 2 below has to say so on the page.
      **The root cause that makes the rest bigger than three pages: the car you drive and a
      car you own are one field, and the getter enforces it.** `CarOwnership.ActiveCarId`
      reads `Owns(id) ? id : StarterCar`. Eight files outside `CarOwnership` read it as "the
      car I am driving": `PartFitting` (fitment, `OrderForDrivenCar`, the wrong-part count),
      `CarRepair.TryRepairDrivenCar`, `CarValuation.CurrentCar` / `RecordedCondition` /
      `RecordedRepairs` / `RecordedHistory`, `PolicePenalty`,
      `ClassifiedsMarket.PayToInstall` (which refuses a part that does not fit the driven
      car), both tablet files, and `PlayerCues`. A rental therefore cannot be written with
      today's field at all: an id that is not owned reads back as the starter car, silently,
      with nothing failing. The consequence is specific and checkable — `StarterCarBody` is
      `Coupe`, so a rented sedan would take coupe parts and refuse sedan ones, and both its
      repair bill and its fine would be assessed against the starter car. **The obvious way
      out is worse:** making a rental an owned car so the field works puts it in `Roster()`,
      where `FleetValue` counts it, `TrySell` sells it and `PinkSlip` wagers it — a car minted
      out of a hire, which is the sort of thing the scope rule exists to stop. Hence piece 1,
      which carries no rental and no page.
      **Not a bug today**, and the sizing should not dress it as one: nothing in this build
      drives a car it does not own, so the conflation costs nothing until a rental exists. It
      is a precondition, not a defect, and that is why it is not being jumped up the queue.
      **No new world is needed.** Driving a scene already exists —
      `DripKingsMenuController.OpenRace()` loads `TrackCatalog.SelectedScene`, and both the
      circuit and the hangout arrive by loading a course. There are two courses, COAST RUN and
      STREET TRACK. What is missing is a drive route with no race objective: `Page` is
      `Title, Hub, Race, Garage, Newspaper, Circuit, Hangout, Wager, PinkSlip`, and every one
      of those that drives is a race.
      **The launcher is not the squeeze for FREE ROAM, but it is about to be, and piece 3's own
      count of it is one too many.** FREE ROAM as a top-level section is one entry in
      `LauncherApps()`, and a section of three rows sits inside `NavRowCapacity` of 5. But
      `TileCapacity` is 6 and the tester / MORE APPS panel takes a slot of its own —
      `slot = Mathf.Min(apps.Length, TileCapacity - 1)` — so the launcher holds **five apps plus
      the panel, not six apps**. At six apps the sixth tile and the panel are both drawn at slot
      5, on top of each other. Piece 3 recorded "room for three more apps"; it is room for two.
      The hub redesign names five sections, and with the 2026-12-28 resolution SOCIAL MEDIA is
      one of them: CLASSIFIEDS, DEP BOYS and DK GAZETTE are on the launcher today, FREE ROAM and
      SOCIAL MEDIA take the two free slots, and **CIRCUIT RACES is then the sixth app with
      nowhere to go.** FREE ROAM is not blocked by this — it takes the first of the two — but
      whoever takes CIRCUIT RACES or SOCIAL MEDIA second meets it, and the choices are a
      four-column grid, DEP BOYS moving under the tree the way D-BAY did, or the panel sharing a
      slot deliberately rather than by collision.
      **And the gate cannot see it.** `TileCapacity` fails a seventh app, but a sixth draws
      inside the rule, and the `LAYOUT` walk measures each widget's rect against the footer rule
      rather than against the other widgets' rects — two widgets in one slot both pass. This is
      the same family as the text-measuring hole: nothing in this project checks that two things
      are not in the same place. Whoever adds the sixth app should add that assertion first.
      **Sizes, against this repository's own history rather than a guess.** A run-sized piece
      here has been 673, 678 and 838 insertions over 4 to 10 files (the three tablet pieces);
      an item taken whole in one run has been 1,174 (day work), 1,491 (circuit), 1,539 (the
      hangout) and 2,135 (the gas station's first commit, 3,026 across both). The four pieces
      below are placed against those numbers, and piece 3 is the one that may need splitting
      again — the run that takes it should check that before it starts, not after.
- [x] **Size SOCIAL MEDIA** (clubs / share progress) and add its run-sized pieces to this
      queue. Do not implement anything in the same run that does the sizing.
      **Done on 2026-12-28**, commit `991bd39`. Nothing was implemented. The pieces are the
      three in their own section below FREE ROAM's, where the paragraph above puts them; the
      findings are here.
      **What exists is two pages and an enum, one level too deep — less than a system and more
      than nothing.** `ClassifiedsSection` carries `Clubs` and `SocialMedia`, and each draws a
      leaf whose row reads NOTHING LISTED HERE YET over "Clubs are not built yet. Nothing here
      can be joined." and "Sharing progress is not built yet. Nothing here posts anywhere."
      `HoldersOf` returns an empty array for both, so **these are the only two leaves in the
      tree with no button out** — every other one hands a player on to the app still holding
      its listings. Moving them up a level is a nav edit rather than a build: the titles, row
      notes and notices are written, and the two pages the LAYOUT walk already measures move
      rather than appear. Beyond those, nothing under `Assets` matches social, club, feed,
      post, follower or friend except one hub caption string, `"Clubs · GPS · Racing events"`
      at `DripKingsTabletView.Ui.cs:184`, and a `CarPaintLibrary` comment about club line-ups.
      **The headline finding, and the one that decides whether piece 3 can ship honestly: the
      only economic hook SOCIAL MEDIA has is a figure that feeds a model the player's game
      never runs.** "Share progress" means custom arriving, and the one number in the project
      that means custom arriving is `CustomerFlow.TrafficPerDay` — saved, settable through
      `SetTrafficPerDay`, default 8, and already instrumented, since `DemandTuning` sweeps it
      and `DemandMetrics` reports capture rate and revenue per day against it. But **nothing
      in a build ever serves a demand day.** `ShopDemand.TryServeToday` is called from exactly
      two places, `DemandTuning.Sweep` and the Editor suites; `GasStation.TryServe` only from
      `GasStationSmokeTests`; `ClassifiedsMarket.Receive` from suites alone. The only day
      advance in shipped code is `DripKingsMenuController:594`, the hub clock button, and
      nothing hangs a day of trade off it. Checked by grep across `Assets`, not assumed.
      **So both businesses the player can already buy have no customers in the build**, and
      the forecourt page proves it: `DripKingsTabletView.Ui.cs:1150` draws
      `GasStation.ServedOn(SimulationClock.Day)` as "0 of N" on every day of every save,
      because the only thing that could make it non-zero lives in a test. A dead-end *readout*
      rather than a dead-end control, which is why `CUES` never caught it.
      **Not a bug, and the sizing should not dress it as one.** Every one of those classes was
      built to answer a design question off-line, which it did — the demand model is a tuning
      instrument and the queue says so. What it means for this item is narrow and specific: a
      post that claims to bring customers in would be claiming an effect no player can observe,
      which is the dead-end control the `CUES` tripwire exists to stop, one level deeper.
      **Wiring a trading day into the player's game is not in this queue and not in the
      owner-decisions section.** It is the precondition piece 3 leans on and it does not exist
      as an item anywhere; naming it is for the owner, not for a sizing run to invent.
      **And the second trap behind it: more traffic cannot become more revenue at today's
      numbers.** `DemandSettings.BayCount` is 2, queueing is jobs against bays, and the log of
      2026-12-11 recorded the binding constraint as the capture rate with the bay count setting
      it. `BayCount` lives in the tuning settings, so there is no in-game way to add a bay.
      A run that wires posting to traffic and then measures will find revenue flat and lost
      sales up, and will be tempted to read that as a bug in its own work. It is the bay
      ceiling, and it is written here so nobody spends a run rediscovering it.
      **What SOCIAL MEDIA needs no building for.** It is a tablet app, and the tablet lane in
      `DayNightCycle` keeps `PhaseWindow.AnyHour`, so there is no new `Activity` row, no hours
      and no route-to-lane work — unlike FREE ROAM, which drives. A club roster also has a
      precedent to copy rather than invent: `StreetHangout.cast` is five NPCs with a spelled id
      each, a name, a line, a day cadence and two numbers, held honest by a suite, with the
      met-record keyed off the id and never the index. A club table is that shape.
      A post, likewise, has `FeedbackReport.Collect`, which already assembles a cross-system
      snapshot of exactly the progress a post would carry — day, credits, parts owned and
      fitted, shop ownership, track — from seven systems in one place.
      **The one thing that is genuinely new, and where a run will hurt itself: a feed is the
      project's first unbounded saved list.** Every paged list on the tablet today windows a
      fixed catalogue through `ListPaging` with a `Count` that cannot grow — parts, cars,
      day-work, events. A post history grows for as long as a save lives, and this project has
      been burned by an unbounded per-id collection once already: the churning customer roster
      put thousands of `PlayerPrefs` keys through the Windows registry and cost 866 seconds a
      sweep until the store seam landed. The player's save is still `PlayerPrefsStore`. So a
      feed is bounded to the last N posts in one key, not a key per post, and piece 3 says so.
      **Sizes, against this repository's own commits rather than a guess.** A run-sized piece
      here has been 673, 678 and 838 insertions over 4 to 10 files (the three tablet pieces);
      an item taken whole has been 1,174 (day work), 1,491 (circuit), 1,539 (the hangout) and
      2,135 (the gas station's first commit, 3,026 across both). Three pieces, not four: there
      is no tenure-split precondition here of the kind FREE ROAM needed, because moving two
      empty pages breaks nothing that reads them.
      **A note for whichever piece adds a suite:** the roster lives in `TabletSmokeTests.Suites`
      and is logged as `DRIP_KINGS_SUITES_EXPECTED`, which the gate unions with its own floor
      list. A suite added in C# is gated without `Tools/agent-verify.ps1` being edited. Do not
      edit the gate for it.

- [x] **Paint shop as a business.** Purchasable; the garage already has paint pricing.
      Done on 2026-12-28. `PaintShop` is the third ownable business: bought through
      `ClassifiedsMarket.TrySpend`, saved through `SimulationStore`, sold and run on a new
      DEP BOYS / BOOTH page, with a 71-assertion `PAINTSHOP` suite.
      **The shape decision, and it is not the forecourt's.** A booth has no stock — paint is
      consumed by the job and never sits in the ground — so there is no tank, no wholesale
      delivery and no stock verb here, and the margin is credited the way `ShopDemand` credits
      the shelf's. What the booth has instead is the thing neither other business has: **its
      service is one the player was already buying from somebody else.** A respray has cost
      `ClassifiedsMarket.CustomPaintPrice` since the garage had a swatch row; owning the booth
      turns that into a margin, so an owner pays 18 CR for the paint rather than 25 CR for the
      job. Both paint buttons in the build read `PaintShop.ResprayPrice`, which makes this the
      first of the three businesses whose purchase a player can see the effect of **without a
      trading day existing**.
      **No clientele of its own, deliberately.** The booth is an upsell on whoever the garage
      served — `TryUpsell` takes `ShopDemand.Row`s and nothing else — rather than a third
      catchment. Two reasons already written down here: the registry lesson (it adds **no
      per-customer key at all**, and a suite bills 50 customers inside a `MemoryStore` and
      asserts the key count did not move), and the tuning lesson (it adds **no field to
      `DemandSettings`** and does not touch `PartCount`, so the 180-day table is untouched).
      One scoring factor, not five: with no stock, no queue of its own and no price dial, four
      of the five would be constants dressed as factors, which is the inert-weight finding of
      2026-12-11 repeated on purpose.
      **Priced at the garage's own price, 500 CR, and that is a floor rather than a valuation.**
      A booth sized off what it saves its owner comes to about 180 CR, which would have made it
      the first business relief work alone could buy — a line `DAYWORK`, `SKILL` and `CIRCUIT`
      all hold against `MechanicShopPrice`, and not one a paint item gets to quietly move. The
      suite asserts it against `DayWork.HighestReachableBalance` rather than trusting it.
      **The page is on DEP BOYS and not beside the other two businesses, for a measured
      reason.** DK JOBS / CAREERS already draws three rows running 330 to 562 against a footer
      rule at 572 — no fourth row to have — and DK JOBS already draws `TabCapacity` tabs, so it
      cannot grow a page either. DEP BOYS had the free tab and already owned the paint. That is
      the same "a listed business has nowhere to be listed" constraint the property-listings
      item names, met from the other side; the listing moving to a FOR SALE → BUSINESS page is
      still that item's business.
      **One bug found and fixed inside the run, and how.** The booth's day counter carried over
      instead of resetting, because the day key was written before the new count was read — so
      the booth turned round one car a day for ever after its first. The capacity assertion
      could not see it (inside one day the counter is right); the **capture rate in the payback
      run** did, reading 34% where it should read 100%. That number is in the suite because the
      demand doc calls it the honesty check, and it earned its place first time out. The
      assertion that missed it now serves a whole day's worth on the second day.
      See the log entry for the figures.
- [x] **Property listings.** For sale and for lease, appearing and disappearing over
      time, so property is watched for rather than unlocked by a balance.
      Done on 2026-12-28, **for sale only**. `PropertyListings` is the board: the three ownable
      businesses, the days each is for sale on, and the one door a player's press goes through.
      The garage is listed every day, the forecourt 3 days in 7 from day 3, the booth 4 in 11
      from day 5; FOR SALE → BUSINESS draws whatever is up today, and DK JOBS / CAREERS and DEP
      BOYS / BOOTH now draw a BUY only on the days the board says so. 7,160 assertions in a new
      `PROPERTY` suite.
      **Lease is not in this run, and that is the split rather than a shortfall.** There is no
      kind field on a listing and FOR LEASE still says leasing is further down the queue: a
      kind with one value is a constant dressed as a factor, and a lease listing with no lease
      verb behind it is the dead-end control `CUES` exists to catch. The window arithmetic is
      the half of this the leasing item needs and it is written to be read, not copied.
      **The trap this item sits over, and the reason it works: nothing in a shipped build
      advances `SimulationClock.Day` except the hub's own clock control.** `AdvanceDay` has
      exactly one non-Editor caller, `DemandTuning.Sweep`, which is the offline sweep — but
      `AdvanceToNextPhase` rolls the date at the end of a night and the hub calls it, a
      half-day a press. Had that control not existed, a schedule keyed to the day counter
      would have frozen the board on day one and made the forecourt and the booth
      **permanently unbuyable**, which is a worse dead end than the balance unlock it
      replaces. Every line the board draws names a day number for that reason. A later run
      that moves the clock's only player-facing caller breaks this item, and the `PROPERTY`
      suite will say so rather than the board quietly going still.
      **The three businesses' own purchase verbs are deliberately not gated.** The window is
      on the route a player takes, not on the mechanics — the same arrangement
      `ShopDemand.TryServeToday` has. Gating the verbs would have made every suite's setup
      depend on today's date and would have left `TabletLayoutSmokeTests.StockUp` buying one
      business instead of three on day one, so the second sweep would have measured the first
      sweep's slate. Both halves of that are asserted, in both files, so they cannot drift.
      See the log entry.
- [x] **Leasing.** Lease one instead of buying, and lease out one you own. Watch the
      balance: lease income must stay well under what running the place earns, or
      nobody runs anything.
      Done on 2026-12-28. `PropertyLeases` reads the sale board - same ids, same prices, same
      window - and holds the tenure, the rent and the two verbs. FOR LEASE is a real page: a
      LEASE on a listing that is not yours, a LET on one that is, and the way out of either.
      150 assertions in a new `LEASES` suite.
      **The balance rule could not be read off daily income, and that is this item's finding.**
      Only the forecourt earns anything per in-game day in a shipped build, because its settle
      is the one the hub calls; `PaintShop.TryUpsell` has no caller outside its own suite and
      `ShopDemand.TryServeToday` only the offline sweep, so the booth and the garage return a
      **discount on the player's own spending** and nothing per day. A rent priced as a share of
      that would have been a share of nothing, and letting a garage out would have been strictly
      better than running one - the queue's own "nobody runs anything", arriving from the
      opposite direction. So rent is the purchase price over a 100-day term (5 / 10 / 5 CR a
      day) and letting out pays 60% of it (3 / 6 / 3). Measured: forecourt 32 CR/day run against
      6 let, booth 21 capacity against 3, garage nothing per day against 52 CR of discount on
      one part. All three printed in the marker line.
      **What a lease changes is who runs the place, and that needed a seam rather than a flag.**
      Each business now answers the deed and the keys separately - `OwnsShop` and `RunsShop`,
      and the same pair on the other two - with every operational read moved to the keys. A
      landlord who kept the wholesale counter while collecting rent on the shop would have been
      running it twice, which is asserted rather than noted.
      **And the invisible one: the hub settles rent after the forecourt's takings.** The other
      order evicts a tenant on a thin balance at dawn for want of credits that arrive at noon.
      The suite runs both orders from the same opening state and asserts the two outcomes, so a
      later run tidying two adjacent lines in `AdvanceClock` fails rather than quietly evicting
      everybody. See the log entry.

## FREE ROAM, sized 2026-12-28 — four pieces, topmost first; piece 3 split in two on 2026-12-29

The findings are in the ticked sizing item above; these are only the pieces. Each is its own
run, verified and committed on its own. They sit here, below leasing, because the hub-redesign
paragraph puts unsized FREE ROAM below paint shop, property listings and leasing in run order,
and sizing it does not earn it a jump.

- [x] **FREE ROAM piece 1: separate the car you are driving from the cars you own.** A tenure
      behind `CarOwnership` — owned, hired, or no vehicle at all — with `ActiveCarId` left as
      the owned-car accessor it already is and a driven-vehicle read that the eight reading
      files go through instead. **No rental, no taxi, no page, no catalogue in this piece**:
      it is finished when a driven vehicle that is not owned can be set, when fitment, the
      repair bill, the valuation reads, the fine and the two tablet counters all answer about
      *that* vehicle rather than about the starter coupe, and when a suite says so for each of
      them. The sweep that matters is the one no screen can show: an unowned driven vehicle
      must stay out of `Roster()`, `Count`, `FleetValue`, `TrySell` and `PinkSlip`, and a
      suite should assert that rather than a comment claim it. Expect roughly 600–800
      insertions over `CarOwnership.cs`, `PartFitting.cs`, `CarRepair.cs`, `CarValuation.cs`,
      `PolicePenalty.cs`, `ClassifiedsMarket.cs` and the ownership suite — smaller than the
      ownership item's own 1,174 because the catalogue, the save convention and the valuation
      arithmetic all exist and none of them moves. **Both later pieces write through this
      one**, so it is first whatever else changes.
- [x] **FREE ROAM piece 2: the section and the pick-a-car list, own cars only.** One entry in
      `LauncherApps()`, a section page, and the owned-car list drawn through `ListPaging` the
      way every other list on the tablet now is, with `TryDrive` behind the rows and a route
      out to a course. Reads piece 1's driven-vehicle read; adds no rental and no fare.
      **The page must state that the choice does not yet change the car in the scene**, for
      the reason in the sizing item above — `RaceCarVisuals` reads nothing about the car, the
      fix is blocked on *Source real car art*, and a row that silently changes nothing is the
      dead-end control `CUES` was built to catch. The `CUES` tripwire added by tablet piece 3
      applies here: a cue may name this section only if a player can press it. Sized against
      tablet piece 1 — 673 insertions, 4 files, LAYOUT 127→238 assertions over 10 pages; this
      one adds about four pages to today's nineteen. Do not grow `NavRowCapacity` for it.
      Done on 2026-12-29. `App.FreeRoam` is the fourth launcher tile and a tree of three -
      MY CARS live, RENTAL CARS and TAXI / UBER as honest skeletons naming pieces 3 and 4.
      MY CARS draws the loaner plus the roster through `ListPaging`, `TryDrive` behind each
      row, and a 136-assertion `ROAM` suite. `NavRowCapacity` unchanged at 5; LAYOUT went
      570 → 623 assertions over 20 → 24 pages, four more as sized.
      **The loaner is a row**, because it is a vehicle and because without it a save that owns
      nothing draws an empty page on the one screen whose job is to say what you are driving.
      **DRIVE OUT is a tab rather than a button in the action column**, and that is a
      measurement: this is the first list in the game that reaches a second page from what the
      player owns - loaner plus three cars is four rows against a capacity of three - so a
      control in the `PagerX` column would be drawn on top of the pager in exactly the save
      that can afford it, and nothing here checks that two widgets share a place.
      **One thing was closed that this item did not ask for and the launcher needed**: the
      `ROAM` suite holds `LauncherApps().Length <= TileCapacity - 1`, so the sixth app fails a
      suite rather than being drawn underneath the tester panel. The general pairwise-overlap
      walk is still owed and still belongs to SOCIAL MEDIA piece 1, which fills the last slot.
      See the log entry.
- [x] **FREE ROAM piece 3a: rental cars — the hire and the fee.** Sized first, as the item
      asked, and **split at the seam the item itself named**: the catalogue, the daily fee and
      the hand-back here, the damage settlement as 3b below. The hire and the fee came to 1,684
      insertions over 13 files against the 2,135 the whole piece was sized at, which is the
      evidence the split was needed rather than tidy — the settlement's own page state, refusal
      and suite would have carried it past the top of what one run has ever done.
      Done on 2026-12-29. `RentalCars` is a three-car counter at 6, 10 and 16 CR a day behind
      FREE ROAM's RENTAL CARS row, with SETTLE and RETURN in the tab row and a 315-assertion
      `RENTAL` suite. Nothing is spent at the counter and the fee runs from the day after the
      keys change hands, both `PropertyLeases`' rules; the fee is arithmetic over
      `SimulationClock.Day` rather than a key per day, and fifty hires are asserted to leave the
      store no extra keys. The hub settles it on a clock roll, last of three — takings, rent,
      then the hire, because a lease that goes unpaid costs a business and a hire that goes
      unpaid only stands owed. A hire is swept against `Roster()`, `Count`, `FleetValue`,
      `TrySell` and `PinkSlip` as the item required, for a car taken through the counter rather
      than one made by hand.
      **Two faults found by writing the test rather than by reading the code.** A hire had no
      name — `CarOwnership.NameOf` reads `CarCatalog`, which is the cars for sale, so it fell
      through to the id and every screen naming the driven vehicle read "Driving rental-sport"
      at the player. And the lease's catch-up cap, copied straight, would have built a dead end:
      a capped *bill* leaves a save that sat out over a year holding a car it can never return,
      so the debt is now the truth and the cap is on what one settle charges. See the log entry.
- [ ] **FREE ROAM piece 3b: the bill for a hire brought back bent.** The back half of piece 3,
      left where its own sizing note put it. `CarRepair` already prices a knock, `CarValuation`
      already holds the repaired-value floor, and the hire's condition is already on its own
      key — so what this adds is the charge and the refusal, not the arithmetic. **Three things
      3a left standing that this one must settle.** `RentalCars.TryReturn` takes a bent car back
      for nothing today, and every row on the counter says so in words that the `RENTAL` suite
      checks, so the page and the suite both move with this item. A hire that this counter did
      not let still goes back free, and must keep doing so — see `HasUnknownHire`: refusing it
      is the dead end that rule exists to avoid, and a damage charge must not quietly reintroduce
      it. And the way out has to stay walkable: arrears already hold the keys, so a damage bill
      stacked on top of them needs the same test 3a wrote — that a player with nothing can work
      out of it on the day-work board — rather than a new assumption that they can. Expect 700-900
      insertions over `RentalCars.cs`, the two tablet files, `RentalCarsSmokeTests.cs` and
      `Docs/TABLET_APPS.md`. In-game credits only.
- [ ] **FREE ROAM piece 4: taxi / Uber.** A ride rather than a car — no vehicle, a fare, and
      arriving somewhere. Its dependency is not piece 1 but a list of places: a taxi means
      nothing without addresses, and today the only destinations in the game are two course
      scenes and the hub's own lanes. So the run that takes it spends the fare against
      `DayNightCycle.OpenLanes()` and the two courses **and invents no new destination** —
      a place to be driven to that a player cannot otherwise reach is its own item and
      probably its own world work. Small on the economics (a fare table and a `TrySpend`),
      unbounded on the destinations, which is why the bound is written here rather than left
      to the run. Expect 400–600 insertions if the bound holds.

## SOCIAL MEDIA, sized 2026-12-28 — three pieces, topmost first

The findings are in the ticked sizing item above; these are only the pieces. Each is its own
run, verified and committed on its own. They sit here, below FREE ROAM's, for the reason the
hub-redesign paragraph gives: an unsized section sat below paint shop, property listings and
leasing, and being sized does not move it up.

- [ ] **SOCIAL MEDIA piece 1: the section and CLUBS, moved up a level. Nav only, nothing new.**
      `App.Social` with a tile in `LauncherApps()`, a section index of rows the way CLASSIFIEDS
      draws its own, CLUBS and SHARE PROGRESS as its two rows, and `Clubs` and `SocialMedia`
      taken off `ClassifiedsSection` — which drops CLASSIFIEDS from five sections to three and
      takes with it the only two leaves in the tree that hand a player nowhere. **No club, no
      post, no roster, no key in this piece**: it is finished when the two pages a player can
      already reach are reached from the launcher instead, when `ReachableApps()` still covers
      every app but `Home`, and when the LAYOUT walk draws the new section's pages in both
      saves. The pages keep saying they are not built yet, because they are not, and a page
      that says so is the honest version of what is there today rather than a regression.
      Expect roughly 550–750 insertions over `DripKingsTabletView.cs`,
      `DripKingsTabletView.Ui.cs`, `TabletSmokeTests.cs`, `TabletLayoutSmokeTests.cs`,
      `DayNightCycleSmokeTests.cs` and `Docs/TABLET_APPS.md` — tablet piece 1 was 673 over 4
      files for a bigger tree than this. Do not grow `NavRowCapacity` or `TabCapacity` for it.
      **This piece or FREE ROAM piece 2 fills the launcher's last free slot, whichever lands
      second, and the one that does must add the overlap assertion before it adds its tile.**
      `TileCapacity` is 6 and the tester / MORE APPS panel takes a slot of its own —
      `slot = Mathf.Min(apps.Length, TileCapacity - 1)` — so the launcher holds five apps plus
      the panel. Today's three plus these two is five; CIRCUIT RACES would be the sixth and
      would be drawn underneath the panel with every suite still green, because the `LAYOUT`
      walk measures each widget's rect against the footer rule and never against another
      widget's rect. The assertion is cheap and belongs with the launcher's own measurements:
      compare every widget rect drawn on the launcher page pairwise and fail on an overlap. If
      the FREE ROAM run got there first and added it, check it covers this tile and move on.
- [ ] **SOCIAL MEDIA piece 2: CLUBS — a roster that can actually be joined.** A static club
      table in its own class, shaped like `StreetHangout.cast`: a spelled id per club that a
      save keys off and that is never derived from the name or the index, a name, a line of
      what it is about, and a joining requirement that reads something that already exists —
      `MechanicSkill.Miles`, `CarOwnership.Count` or `FleetValue`, `CircuitRacing.Earned`,
      `ClassifiedsMarket.OwnsShop`. Membership is one saved flag per club id through
      `SimulationStore`, with `Keys()` and `ClearRecord()` like every other system here, and
      the page is drawn through `ListPaging` the way every tablet list now is.
      **The decision inside the piece, and it is the whole of it: joining has to do something
      a player can see, and what it must not do is move the demand model.** See the sizing
      item — nothing in a build serves a demand day, so a club that promised custom would be
      promising an effect no save can show. Two honest options, and the run picks one and says
      why in its log: a membership that unlocks something already in the build (a hangout
      racer, a circuit event, DEP BOYS labour), or a membership that changes only what the
      page says and admits as much on the page. **Do not invent a third system to give it
      meaning**, and do not reach for a reputation number: the only reputations in this project
      are per-NPC-customer, toward a shop, inside the simulation.
      Expect roughly 700–900 insertions over a new club class, the two tablet files, a new
      suite with its own marker, and `Docs/TABLET_APPS.md` — the hangout's cast cost 1,539 as a
      whole item, and this is that item's roster half without a venue, a wager or a night.
- [ ] **SOCIAL MEDIA piece 3: SHARE PROGRESS — the post and the feed. Read the blocker before
      starting it.** A post composed from player state, a bounded feed of the last N posts, and
      a page that draws them. `FeedbackReport.Collect` already assembles the snapshot a post
      would carry across seven systems, so composing one is a read rather than an invention.
      **Two bounds the run does not get to relax.** First, the feed is **one key holding the
      last N posts, never a key per post**: the player's save is `PlayerPrefsStore`, which on
      Windows is the registry, and the churning customer roster already cost this project 866
      seconds a sweep for exactly that shape. Second, **a post claims nothing about custom.**
      The one hook is `CustomerFlow.SetTrafficPerDay`, nothing in a build serves a demand day,
      and even in the simulation the capture rate is bay-bound at a `BayCount` of 2 — so a post
      that said it brought customers in would be a dead-end control with a sentence on it.
      **So this piece ships either as a feed that posts and says plainly that it posts, or it
      waits on an item that does not exist yet: serve a trading day in the player's game.**
      That item is the owner's to want, not a run's to add — see the sizing item above. Expect
      400–600 insertions as a feed that only posts, and do not take it as more than that
      without the trading-day item landing first.

# Owner decisions — runs must skip this section

A run must never work on an item below. These need the owner, not code. If every item
above is ticked, log that the queue is clear and stop; do not start on these.

- [ ] **Source real car art.** The car is procedural geometry generated by
      `CarBodyMesh.cs`, which lofts vertex rings. No car model exists in the project:
      254 of the 255 FBX/OBJ files under `Assets` are Unity URP sample content and the
      only filenames matching "car" are carpets. Owner's words: no one wants to play a
      boxcar. Models are being made in Meshy, and are not in the connected Google Drive
      account (`Chris@durns.info`) — likely the other account. Two requirements when
      they land: **the wheels must be separate objects** or the car cannot be driven,
      and `RaceCarVisuals.cs` has to be switched from the procedural mesh to a prefab.
      Drop models in `Assets/_DripKings/Models/`.
- [ ] **Source real building art.** Same decision, same pipeline, for the garage, gas
      station, paint shop and the hangout. Property is a business the player buys and
      watches, so the buildings get looked at more than anything except the car.
