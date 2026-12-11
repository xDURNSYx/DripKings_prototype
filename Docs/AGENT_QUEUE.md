# Agent queue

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
3. If verification fails and two fix attempts do not clear it, `git checkout -- .`
   to discard that run's changes, log the failure with the compiler errors, stop.
4. If `agent-verify.ps1` reports `SKIP_EDITOR_OPEN`, write that to the log and stop.
   Never fight the Editor for the project lock.
5. Append to `AGENT_LOG.md` on every run, including skips and failures. A run that
   leaves no log entry is indistinguishable from a run that never happened.
6. Push the branch at the end of every run, so the remote holds the work.

# Beta one items

Scope and reasoning for everything below live in the DripKings beta one scope and checklist doc. Same rules as above: topmost unchecked item only, one item per run.
## Cheap wins first

- [ ] **Track selection in the menu.** RACE currently hardcodes
      `DripKings_MVP_Test`. Let the player choose between it and the coast run.
      Roughly twenty lines in `DripKingsMenuController`; makes PanamaCityBeach
      reachable without a bespoke build.
- [ ] **Starting allowance on a fresh save.** A small opening balance, deliberately
      thin. Nothing fantastic.
- [ ] **First-launch help cue.** One line pointing the way without doing the work:
      you need a car to race, try the paper. Repeat the pattern wherever a player
      could stall.
- [ ] **Fitment field on parts.** Add the field to the catalogue with every value
      reading "fits anything". No behaviour change. Cheap now, expensive later.
- [ ] **Free credits button for testers.** Beta only, with on-screen text saying
      credits have no real-world value and the button goes at launch.
- [ ] **Feedback button.** So bug reports arrive with context instead of scattered
      messages.

## Cars as property

- [ ] **Car valuation.** One number per car, used by pink slips, selling a car back
      and part resale. Build it once and properly; three systems depend on it.
- [ ] **Cars listed in the paper.** Pre-built cars for sale in the classifieds.
- [ ] **Buying a car.** Ownership as a concept, not one fixed race car.
- [ ] **Selling a car back.** The escape hatch when a player is broke and stuck.
- [ ] **Wrong-part purchase and resale.** Listings weighted toward what fits, not
      filtered to it, so the mistake stays possible and recoverable.

## The clock and earning

- [ ] **Day/night cycle.** Drive what is available rather than just the lighting.
      `SimulationClock` already ticks days.
- [ ] **Daytime jobs from the paper.** Errands and deliveries. This is the floor
      under the economy: always available, covers fuel and repairs, never funds a
      shop. Keep it generous for beginners.
- [ ] **Legal circuit races.** Daytime racing, no police, known payout.
- [ ] **The hangout.** A place to drive to at night where NPC racers turn up.
- [ ] **Wager negotiation.** Each opponent has a private accept band; too high is
      refused, too low is laughed at. Needs a per-opponent profile and a readable
      tell, or naming a number is a coin flip.
- [ ] **Pink slips.** Car against car. Needs valuation, and a rule for what happens
      when a player stakes their only car and loses.

## Risk

- [ ] **Damage and repair cost.** A bill paid at a shop with labour, so damage feeds
      the garage economy.
- [ ] **Value loss on repair, with a floor.** A repaired car is worth less, but
      depreciation must bottom out or a well-driven car becomes worthless.
- [ ] **Police in street races.** Not every race. Pull over or run.
- [ ] **Fines and licence suspension.** Running and getting caught costs more than
      pulling over: heavier fines, suspension, worse wreck. Decide what suspension
      actually blocks. Keep police away from a beginner's first races.

## Skills and businesses

- [ ] **Skill system.** Simple installs unlock as miles accumulate. Heavier jobs stay
      with the shops until the player owns one.
- [ ] **Gas station as a business.** Purchasable, with its own demand.
- [ ] **Paint shop as a business.** Purchasable; the garage already has paint pricing.
- [ ] **Property listings.** For sale and for lease, appearing and disappearing over
      time, so property is watched for rather than unlocked by a balance.
- [ ] **Leasing.** Lease one instead of buying, and lease out one you own. Watch the
      balance: lease income must stay well under what running the place earns, or
      nobody runs anything.
