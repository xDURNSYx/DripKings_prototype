# Agent log

Newest first. One entry per run, including skips and failures.
Format: date, queue item, verdict, commit or reason.

## 2026-12-10 — queue item 1: separate shop inventory from player ownership

Scheduled run. Branch `feature/npc-demand`.

- Baseline gate before any edit: PASS, 128 seconds.
- Added shop shelf stock to `ClassifiedsMarket`: an integer quantity per catalog
  entry, stored under `DripKings.Classifieds.ShopStock.<index>`, with `ShopStock`,
  `Restock`, `TryTakeFromStock`, `ClearShopStock` and a 999 per-listing cap. Player
  part ownership and installation stay boolean flags and were not touched.
- No credits move through the new verbs. A sale cannot be wired until money can flow
  in, which is the next queue item. In-game credits only; no token, no convertibility.
- `ClassifiedsSmokeTests` now snapshots and restores the stock keys, so repeat runs
  stay hermetic, and carries twelve new assertions on the separation.
- Gate after the change: PASS. `DRIP_KINGS_CLASSIFIEDS_PASS` 32 assertions (was 20),
  `DRIP_KINGS_MVP_SMOKE_PASS` 25, `DRIP_KINGS_TABLET_PASS` 14. No `error CS` lines.

Verdict: PASS. Commit `620d6fa`.

For the owner: the design spec, the NPC customer demand model doc, is not in the
repository. Searched `Docs/` and every tracked markdown file. This item needed only
the queue text, but the later items that name a site traffic figure and scoring
weights will need that doc; a copy under `Docs/` would let an unattended run use it.

## 2026-12-10 — setup (interactive, not a scheduled run)

Groundwork before the queue starts. No queue items taken.

- Committed a half-finished state/UI split of the menu and tablet that was sitting
  uncommitted; its extracted files were untracked, which made the diff read as a
  mass deletion. Verified first: 0 errors, `DRIP_KINGS_TABLET_PASS` 14 assertions.
- Removed the eleven `com.ivanmurzak.*` MCP packages. The AI Game Dev trial has
  expired, so the CLI returns Unauthorized and the plugin cannot connect; it was
  writing authorization-failure stack traces into every Unity log. Smoke log fell
  from 193 KB to 73 KB. `com.unity.probuilder` and `com.unity.2d.tilemap.extras`
  dropped out as transitive dependencies; those were the two Unity 6 flagged with
  an invalid signature.
- Completed the Unity 6 TextMeshPro resource migration that was pending in the tree.
- Split scripts into `DripKings.MVP`, `DripKings.NetcodeBootstrap` and
  `DripKings.EditorTools` assemblies. Verified batch run: 57 seconds.
- Added `Tools/agent-verify.ps1` as the verification gate and this queue and log.

Verdict: PASS. Tree clean apart from five untracked items left for the owner to
judge: `Assets/_Recovery/` (one scene from March), `build.ps1`, `openapi.json`, and
stale `ProjectSettings/Packages/com.unity.probuilder/`.

Quarantined, not deleted, in `_dead-ai-game-dev-20261210/`: the dead `.mcp.json`,
29 generated skill folders, the plugin config with its stale token, and three files
with mangled names left by malformed shell redirects.
