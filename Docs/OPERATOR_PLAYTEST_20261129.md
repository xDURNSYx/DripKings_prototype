# Drip Kings — Operator Playtest Feedback & Fixes
Date: November 29, 2026 | Project: Unity 6000.3.2f1 | Branch: feature/mvp-driving-sprint

## Operator findings
- Player is short of credits; cannot test all Tablet apps, job/shop/part/paint flows.
- Racing world is an untextured flat pylon field rather than a readable track with roads/buildings/curbs.
- Racing car remains a block/cube, unlike the rotating showroom car; real 3D visual target picture still expected from operator.
- Driving has no usable MPH feedback; no visual sense of speed or turn quality.
- Falling off the course can leave player falling forever.
- Hub has RESUME but not a visible RESTART option when a race is active.
- Operator requests workable mechanics PLUS increasingly realistic art, not a permanent primitive-only prototype.

## Immediate code changes in this sprint
- LocalGarage.EnsureStarterTestCredits: one-time, per-save test minimum of 1,000 ordinary game credits; no subsequent refill, preserving spent balances and ownership. This is a local/offline dev bootstrap, NOT a token or real-valued grant.
- DripKingsMenuController: call one-time grant at title boot; separate RESUME RACE and RESTART RACE entries. Restart uses existing MvpRaceRestart and does not erase purchased items or job applications.
- MvpRaceRestart: automatically return to spawn and reset lap if vehicle falls below y=-10; also R hotkey. HUD displays horizontal vehicle speed as MPH (vertical falling speed excluded).
- OperatorPlaytestSmokeTests: verify 1,000-credit grant only once; preserve any existing >1,000 credit balance; calculate horizontal MPH accurately; run pre-existing Tablet/classifieds/racing suites.
- Remaining work: visual/physics map, modern road signs and curb collisions, starter 3D car model shared between race and Garage, speed-responsive camera/tire sound/feedback, more refined brakes and handling, actual installed-part effects.

## Player test required in updated timestamped preview
1. Open START > TABLET; verify available credits 1,000 or more on first boot in this new build; buy parts and paint and check that credits do NOT refill automatically.
2. Start RACE, drive 10+ seconds; verify MPH HUD rises and changes with braking.
3. Press ESC > choose RESTART RACE; verify spawn position/checkpoint progress reset, but purchases/credits remain.
4. Drive off the edge intentionally; the car should recover to start instead of falling forever.
5. Close/relaunch the game; verify saved balance, purchases and application remain.
6. Send the promised reference image for target car/world 3D visuals, then evaluate asset/model effort, licensing, poly budget and Unity render settings.

## QA and release boundaries
A smoke-test pass does not establish driving feel, runtime UI placement or visual suitability. A fresh Windows build and hands-on review must pass before calling fixes player-accepted. Do not change a public environment, launch paid AWS services, issue crypto or expose Unity credentials.
