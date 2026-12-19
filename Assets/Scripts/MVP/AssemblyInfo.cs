using System.Runtime.CompilerServices;

// The batch gate is allowed to see this assembly's internals.
//
// Why, and why this rather than widening an API: the recurring complaint in this project's
// log is that things a player can see are unreachable from batch mode - a choice in a
// private field, a screen that can only be checked in a screenshot - so the gate asserts
// about constants while the drawing goes unmeasured. The tablet's Render is internal
// because exactly one screen calls it, and it should stay that way; making it public to
// get a test at it would widen a shipping class's surface for a test's sake, which is the
// wrong trade. DripKings.EditorTools is Editor-only, ships in no player, and is the gate
// itself, so the narrower change is to let that one assembly in.
[assembly: InternalsVisibleTo("DripKings.EditorTools")]
