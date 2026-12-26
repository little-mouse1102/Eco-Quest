# L4 narrow-wall support correction

Actual blocked snapshot: player centre x=1.1514, bounds x=[.7085,1.5943], feet=2.465; wall x=[1.17,1.71], top=2.45. Upward wall contacts exist, with about .4243 horizontal overlap, but Grounded=false because the centre lies .0186 left of the wall. Crate side blocks leftward movement. Interactor already selects the crate and CanPushFrom=true, while ToggleCrate rejects ungrounded players. Jump qualification also fails.

Local fix adds a contact-based fallback only for the rightWall referenced by the CrateRunway on the assigned cratePlatform. It requires non-rising motion, no climbing, physical upward contact, feet within [-.045,+.04] of wall top, collision enabled, and overlap at least min(25% player width, 50% wall width). These tolerances are implementation choices requiring regression, not newly confirmed user requirements. When recovered, Grounded=true and that frame's automatic edge slide is canceled. No crate movement, collider shape, map transform or floating-crate logic changed.

CrateRunway exposes its existing wall reference through a read-only internal property. Added four PC_RunwayWall tests using snapshot geometry: support and grab qualification, jump/no second impulse, stationary foothold/no slide, and rejected rising/ignored contact. Grab test calls ToggleCrate directly, so actual E-key dispatch remains manual.

Production and test C# compilation passed. Runtime results pending. Manual checks: reproduce original blockage, jump out, re-grab/push crate via E, wait on stone, enter from both sides, and recheck ordinary side-wall collisions. Retest PC_FloatingCrate, PC_FixedEdges and normal jump regression. No commit/push.
## Second actual snapshot and refinement

User's second position x=.9295 yields wall overlap .20242, below the initial .22145 ratio threshold. supportFixLoaded=true/supportNow=false, while actual upward wall contacts and all control gates remain valid. Thus the first candidate's arbitrary minimum width prevented recovery in this position.

Removed the width-ratio gate for this assigned wall only. Positive overlap and actual upward contact now establish support, with original foot-height, no rising/no climbing and collision-enabled guards retained. Box corner support and other platforms remain unchanged. Added the second snapshot geometry to regression (five cases total). Production/test/probe compilation passed. Manual/runtime verification remains pending; no commit/push.## Short step-down grip continuity

PlayerController previously released every held crate as soon as Grounded became false. For an already-held crate with CrateRunway only, retain grip during descending motion for up to 0.4 seconds while CanPushFrom remains true. The duration is an implementation tuning value pending manual route verification. Landing resets the timer. Jump, E, loss of reach, climbing, rising motion or timeout release normally. Non-runway crates keep immediate airborne release.

During retained airborne grip, pushing force is paused; grounded pushing resumes without a second E press. PlayerAnimator only overlays the pushing pose while grounded so airborne action remains visible. No collider, collision-ignore, support or map changes in this addition.

Added three controlled regression cases under PC_RunwayWall: short airborne interval/real wall support recovery/resumed crate speed, E release/timeout, and jump/ordinary-crate release. These isolate grip transitions and do not establish actual full L4 falling-route coverage or animated sprite output. Production and all PlayMode test sources compile successfully; Unity runtime and manual verification pending. Run PC_RunwayWall, existing PlayerAnimator and crate regressions, then manually hold push through the reported L4 step down, check landing continuation, E/jump release and L2 floating crate. No commit/push.
## Crate-corner candidate withdrawn

Manual testing showed player/crate penetration after the corner collision-ignore change. Reverted that entire candidate, its restoration changes, probe change and three new tests. Previous wall support and short-drop grip changes remain. Crate-corner suspension remains unresolved/deferred. No commit/push.
