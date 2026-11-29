# DRIP KINGS — November 29 Operator Playtest & Next Visual Slice
Project: Unity 6000.3.2f1, C#, Windows, branch feature/mvp-driving-sprint

## Actual user feedback — observed, not guessed
- Local parts purchasing works and correct amounts are charged. Owner has purchased several items.
- Applying for the mechanic job works, but the job application is not a paid position yet.
- Shop ownership COULD NOT BE TESTED: operator had 47 credits after buying parts; shop price is 500 credits.
- Previous automatic 1,000 test grant is intentionally a one-time grant, so it will not refill spent funds.
- Paint purchasing is BLIND: cannot see chosen color before being charged; operator wants explicit visible color preview.
- E-brake feels similar to foot brake; with a cube car, no skid marks, no sound and empty world, operator cannot assess rotation/sliding.
- Need paved roads, recognizable buildings/structures, clear speed/turn cues, car-shaped racing vehicle; target art references are neon-purple urban street racing with wet asphalt, high-detail tuning/business stores.

## Authorized minimal local iteration
1. Development-build-only `DEV +1000 CR` button on Tablet HOME. Adds 1,000 local no-value credits per click for test purchases, preserving existing balance and ownership; absent in non-development builds. The 500-credit mechanic shop should be affordable after one refill. The initial once-only starter grant remains unchanged.
2. Garage now has five named color swatches and a rotating 3D vehicle preview of the selected color. A purchase costs 25 credits for the SPECIFIC selected paint; the already-applied color and invalid colors cannot be charged. Dep Boys provides the same named swatch selector and credit-aware purchase confirmation; the blind G keyboard purchase has been disabled.
3. On entering the race, a 4-section temporary asphalt district appears over the existing ground, with dashed lane lines, commercial buildings, sidewalks and streetlights. Checkpoint gates and the tested physics scene are NOT rewritten. These are basic procedural prototypes, not production-quality environment assets.
4. A procedural car silhouette overlays the existing cube collider (wheels, roof, windows, lights, spoiler and saved paint); the original tested Rigidbody/collision/body remains untouched. This is a visual stepping stone; high-quality licensed 3D car model and consistent Garage/race vehicle are still required.
5. Prototype brake feedback: engine audio tone, sideways-slip-based skid noise, rear tire skid trails, smoke and an E-BRAKE/SLIDING HUD indicator. Sound and smoke follow real horizontal/lateral velocity + Space key, not a scripted drift animation. Physics needs hands-on tuning and proper wheel-grip model later.
6. Existing speedometer, restart and fall recovery from previous commit remain intact.

## Validation plan
- Unity Editor: OperatorPlaytestSmokeTests.Run tests refill constraints, named/selected paint charge/persistence, skid detection and district coordinate alignment, plus all existing Tablet/Classifieds/Race tests, with preserved original PlayerPrefs save. Record exact PASS counts and Unity exit code.
- Timestamped Windows dev preview: verify START > hub, Garage preview swatches, Tablet Home > DEV +1000, Dep Boys paint colors, DK Jobs > BUY SHOP, then RACE for roads, buildings, car shape and brake smoke/sound. Check saved amounts after purchases and restart.
- IMPORTANT: batch tests do NOT prove correct runtime graphics, engine audio quality or sliding feel. Operator must visually test new build before claiming complete or realistic graphics.
- Avoid modifying/committing unrelated untracked recovery/editor scripts and four externally deleted PerformanceTest resource files; preserve old Windows builds.
- No AWS spending, live crypto/tokens/real money, or production marketplace transactions.

## Next tasks after playtest
- Replace procedural cars and buildings with appropriately licensed quality models matching the operator's neon-night references.
- Create real road collision/sidewalk barriers, wall/curb correctness, a minimap and player route indicators.
- E-brake/physics tuning using a proper wheel/tire traction model, speed-dependent friction, wheel turn/rotation and camera effects; record operator's specific feedback.
- Business shop ownership UX: show 25% wholesale pricing, self-install skill and stored property after purchase; jobs/wages and actual property income remain planned only.
