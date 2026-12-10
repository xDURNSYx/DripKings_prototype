# Agent queue

Ordered work list for unattended runs. Take the **topmost unchecked item**, do only
that item, verify, commit, append to `AGENT_LOG.md`, stop. One item per run is a
good run. Do not start an item you cannot verify in the same run.

Design spec for all of this: the DripKings NPC customer demand model doc.
Scope rule: in-game credits only. No token, no convertibility, no real-world value.

## Queue

- [ ] **Separate shop inventory from player ownership.** Player parts stay boolean
      flags in `ClassifiedsMarket`. Shop stock becomes an integer quantity per
      catalog entry. Different concepts, currently sharing one representation.
- [ ] **Add a credit verb.** `Receive(int)` on `ClassifiedsMarket`, mirroring
      `TrySpend`. Until money can flow in, nothing downstream is measurable.
- [ ] **Add a day tick.** Something to advance the in-game day. A method call is
      enough; no real-time clock, no scene work.
- [ ] **Add customers with identity.** Arrivals per day from a site traffic figure,
      each carrying a need drawn from the catalog and a persistent `customer_id`.
      Identity is what makes a repeat visit distinguishable from a new one.
- [ ] **Add scoring and lost-sale logging.** Price, stock, traffic, turnaround,
      reputation. Weights in one serializable settings object. Write a row whether
      or not the sale happens.
- [ ] **Add the CSV writer and the four metrics.** Payback days, repeat-visit rate,
      capture rate, revenue per day. At this point the question is answerable.
- [ ] **Tune, and accept a negative answer.** If repeat visits decay however the
      weights move, that is a finding about the design, not a bug to code around.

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
