# PlayerController — Test Log

## Campaign header

| Field | Value |
|---|---|
| Module | Player / PlayerController |
| Phase | Code Review (fresh function-based campaign) |
| Review date | 2026-12-16 |
| Source | `Assets/_EcoQuest/Scripts/Player/PlayerController.cs` |
| Source version | HEAD `be0ec03346192e4b42ae18e149c55e1b42c56aef`; controller SHA-256 `6939212EE560623D3DC05F48B4B7A9AEE613AA12908920BDD653B7343F3353B5` |
| Scope | All 17 explicit methods; state properties and relevant callers as dependencies |
| Status | Static review completed for this source snapshot; no new tests executed; no newly confirmed defects |

Use the six review dimensions from `Testing_Workflow.md`: responsibility, inputs/preconditions, internal logic, output/state, dependencies, exceptional/repeated operations. The inventory in `PlayerController_Review.md` documents identities and dependencies. The following log records the second-pass review judgments and test obligations. A clean static review means no specific additional risk identified, not that the method passed testing. Risk IDs from the initial review are retained for traceability; new ones are added only when distinct. Historical manual bug replay is not part of this campaign's entry criteria.

## Configuration evidence (read from current serialized assets, not runtime measurements)

| Setting | Player prefab | L1 | L2 | L3 | L4 |
|---|---:|---:|---:|---:|---:|
| moveSpeed | 4 | 6.5 | 6.5 | 6.5 | 6.5 |
| jumpForce | 11 | 11.78 | 11.78 | 11.78 | 11.78 |
| coyoteTime | 0.10 | 0.10 | 0.10 | 0.10 | 0.10 |
| jumpBufferTime | 0.10 | 0.12 | 0.12 | 0.12 | 0.12 |
| solidLadderOpening | not explicitly serialized in inspected prefab block | true | true | true | true |
| second ladder/top refs | not explicitly serialized in inspected prefab block | absent | assigned | absent | assigned |
| cratePlatform | not explicitly serialized in inspected prefab block | absent | assigned | absent | assigned |
| cloudLift | not explicitly serialized in inspected prefab block | absent | absent | assigned | absent |

All four scene controllers have nonzero groundCheck and levelLadderTop references; L2/L4 both specify a second ladder and a second top. TagManager includes Player, Ground and Ladder layers. Nonzero references alone are not proof of correct runtime geometry or attached components. The fresh test campaign must use actual instance values rather than assuming the prefab or old spreadsheet configuration represents all levels.

Caller check: repository script search found `FloatingCrate.Interact()` L26 calling `ToggleCrate(this)` and `Level1Game` L101/L204 calling `ReturnTo(checkpoint)`. `PlayerInteractor.Interact()` L43–47 releases the held crate before handling the next interaction, which limits the normal reachability of both PC-R01 and PC-R02. `FloatingCrate.Push()` L40–46 intentionally retains horizontal launch speed when releasing a falling dry crate; retaining this motion alone is not a bug.

## Code Review — per-function results

| Function / source | Responsibility and inputs | Logic, output and dependencies | Risk assessment including exceptions | Testable expectation / next verification |
|---|---|---|---|---|
| PC-F01 `ToggleCrate` L48–54 | Toggle requested crate; target, current crate, grounded, ladder, push geometry | Same target releases; reject unsuitable state; assign target and face it; `FloatingCrate`, `ReleaseCrate` | PC-R01 null while holding a different crate; PC-R02 directly switching crate leaves old one unstopped. Normal callers constrain both; contract/robustness only unless reachable. | Valid target acquires; same target releases; invalid state unchanged; left/right direction; repeated E; reachable switching only. |
| PC-F02 `ReleaseCrate` L56–60 | Release active crate, or no-op if none | Calls `Push(0)` only when held; clears reference regardless | No distinct new risk. Falling dry crate may continue intentionally; repeated release should be safe. | `IsPushing` false; stationary/grounded crate follows stop contract; falling crate retains intended trajectory and settles; no crate safe. |
| PC-F03 `IgnoreLadderTop` L62–68 | Ignore exactly the chosen ladder top | Restore prior different top; store target; enable ignore | PC-R04 wrong/missing selected top; PC-R08 old collision must be restored correctly | First, repeated and different valid top; actual ignore flags correct, no null target via valid scene flow. |
| PC-F04 `RestoreLadderCollision` L70–75 | Restore ignored collision | Return if no valid ignored top; restore and clear ref | PC-R08 repeated/forced restoration; destroyed reference is optional low-priority robustness check if destruction is feasible | Restore actual collision flag; no-op when none; repeat safe. |
| PC-F05 `Awake` L91–139 | Initialize rb, collider, scale, gravity, layers, ground check and optional lift | Valid/missing component and layer paths; logs for missing named layer/check; recursive layer assignment; use `RailMotion.TravelSpeed` | PC-R09 configuration dependence partly checked statically; collider/actual lift component and runtime config remain verification items. Do not fabricate missing production configuration. | Actual player instances initialize without relevant errors, proper gravity/rotation, collision layer and configuration. |
| PC-F06 `Update` L141–148 | Translate keys to normalized horizontal/vertical and key-down jump | Opposing directions cancel; aliases equivalent; Space key-down forwarded to ApplyInput | No distinct new risk. Aliases/holding/conflicting inputs are normal coverage requirements, not bugs. | No input, each axis ±1, opposite direction cancellation, aliases combined, held Space not repeated. Check real input, separate from reflection on ApplyInput. |
| PC-F07 `ApplyInput` L150–241 | Apply input, release crate, face direction, enter ladder, update jump timers, jump | Releases on jump/invalid range/opposite direction; ±/0 facing; ladder geometry/overlap gating; timer clamping; ladder jump and normal jump | PC-R03 frame/physics timing can leave grounded stale after jump; PC-R04 second ladder selection and geometry; PC-R11 simultaneous climb/jump ordering and stale transition. PC-S01/S03 structure only. | Jump only when allowed; timer thresholds using scene 0.10/0.12; blocked/clear mount; climb+jump together; crate release reasons; stable facing when zero input. |
| PC-F08 `RestoreClearedEdges` L245–263 | Restore applicable edge colliders given player bounds/force | Reverse traversal; null removal; force/above/clear restore; still overlapping retained | PC-R08/PC-R05 restoration/list consistency across edge boundaries, return/re-enter/force | Empty/one/multiple entries; cleared versus overlapping; just inside/equal/outside thresholds; repeat, force restore leaves no ignored live edge. |
| PC-F09 `FixedUpdate` L265–383 | Physics step: ground state, ladder exit, crate push, velocity | Restore ladder when no longer approaching/intersecting; cast/probe or legacy circle; filter surfaces; lift/edge grace; ladder bounds; crate valid/release | PC-R03/04/05/08, plus PC-R10 fallback probe lacks explicit ladder/ignored-collision checks. PC-R12 fixed query arrays cap results at four; risk only where geometry reaches saturation. PC-S02/S03 structure. | Ground state matches physical support; airborne/ignored surfaces do not create false jump eligibility; lift carries player; edge crossings restore collision; climb top/bottom and stop mid-ladder; crate speed/release correct. |
| PC-F10 `OnTriggerEnter2D` L385–392 | Register ladder trigger | Match ladder layer, store collider; auto-start only without configured top | PC-R07 overlapping ladder triggers can replace current ref; test only if geometry permits (or controlled robustness) | Non-ladder ignored; correct ladder stored; correct configured/non-configured mode; entering second trigger not corrupt current climbing state. |
| PC-F11 `OnTriggerExit2D` L394–402 | Unregister current ladder | Filter layer; ignore different ladder; clear current, stop climbing | PC-R07 interaction with entry order; a remaining overlapping ladder may no longer be tracked | Wrong trigger does not stop climb; exit correct trigger restores appropriate state; overlap sequence if reachable. |
| PC-F12 `ReturnTo` L404–416 | Reset to checkpoint | Clear ladder/crate; restore collisions; zero velocity/edge/jump timers; assign position | PC-R06 horizontal/vertical inputs and grounded state not explicitly reset; verify immediately and after frame/physics ordering without assuming held input should be suppressed | Position restored, appropriate gravity, no stale momentum/unwanted jump, collisions restored; pressing vs releasing input after reset; safe repeated reset. |
| PC-F13 `StartClimbing` L418–424 | Start ladder state | Release crate; set climb gravity; zero vertical speed; preserve horizontal velocity until later physics | PC-R11 transition ordering; retained horizontal velocity before FixedUpdate may matter in some frame sequences. No distinct defect confirmed. | Correct gravity/state, crate released, vertical motion stopped; next physics step no sideways climb drift; repeated call safe. |
| PC-F14 `StopClimbing` L426–432 | Leave ladder | Clear state; restore collision unless solid opening still intersected; normal gravity | PC-R08 deferred restoration depends on FixedUpdate/ReturnTo; repeat while overlapping versus clear | Standard gravity; no unintended permanent ignored collision; safe exit/re-exit. |
| PC-F15 `SetFacingDirection` L434–440 | Set facing and sprite scale | bool selects ±abs(initialScale.x), preserves y/z; changes property | No distinct new risk in configured player; zero X scale would be invalid configuration, not necessarily gameplay input | Both directions, repeated flips, scale magnitude and other axes unchanged; no flip when zero movement at ApplyInput level. |
| PC-F16 `SetLayerRecursively` L442–449 | Assign layer throughout hierarchy | Set current, loop recursively through children; Awake passes valid named layer only | No distinct new risk for actual caller; invalid layer/null not exposed by normal flow. | Root only, multiple children, nested children all receive correct layer. |
| PC-F17 `OnDrawGizmosSelected` L451–460 | Draw editor visualization | No-op if missing groundCheck; draw at bounds radius when assigned | No gameplay risk identified; editor-only scope. | Static/editor visual check if useful; no PlayMode gameplay case required solely for gizmo. |

## Risk register (verification pending unless stated)

| Risk ID | Function(s) | Concrete evidence / possible consequence | Priority and reachability | Verification objective | Disposition |
|---|---|---|---|---|---|
| PC-R01 | F01 | L51 calls value.CanPushFrom without guard if value differs from held crate. Null argument could fail. | Low/deferred; normal caller passes this | Check exposed call contract; non-gameplay null test only if required | Constrained by caller; not a confirmed gameplay risk |
| PC-R02 | F01 | L52 replaces stored crate without releasing old one | Low/deferred; PlayerInteractor releases first | Check if legitimate interaction can switch active targets directly | Constrained by caller; not a confirmed gameplay risk |
| PC-R03 | F07, F09 | L209–239 resets timers but grounded is updated in FixedUpdate; stale true may reopen jump eligibility | P1, ordinary input/physics timing | Distinct rapid key-down events before/after ground refresh, verify no unsupported jump | Pending |
| PC-R04 | F03, F07, F09 | L44–45 selected ladder top, L179/L359 access selected bounds; entry/exit geometry thresholds | P1, L2/L4 second ladder assigned; references partially checked | Verify correct selected top and mount/exit near boundaries on both ladders | Pending |
| PC-R05 | F08, F09 | L281–344 contact filtering, asymmetrical right-edge grace, clearance/list logic may misclassify support or retain ignored collision | P1, L2/L4 cratePlatform; L3 lift | Compare both directions and support surfaces; verify eligibility and collision state after edge return/clear | Pending |
| PC-R06 | F12 | L404–416 does not explicitly reset input/grounded state; stale state may affect first post-return physics frame | P1, checkpoint return caller | Check post-return frame order with input held and released, no unintended movement/jump | Pending |
| PC-R07 | F10, F11 | L389 replaces single nearbyLadder; L399 clears it on current exit | P1 if overlap exists; otherwise deferred | Inspect trigger overlap; if possible exercise enter A, enter B, exit B while still inside A | Pending reachability |
| PC-R08 | F03, F04, F08, F09, F14 | Ignore collision state may persist until clearance (L267–272, L429–430); edge restoration list | P1, climbing and crate edge flow | Compare actual Physics2D ignore flags before/after exit, return, repeat; distinguish expected temporary ignore | Pending |
| PC-R09 | F05 | L94–95 assumes collider and lift RailMotion; L135 checks groundCheck; named layers and reference presence now statically checked | P1 configuration check, not malformed artificial setup by default | Verify actual scene components, no initialization errors, correct layers and gravity | Pending runtime check |
| PC-R10 | F09 | L328–340 fallback checks only overlap bounds/speed, unlike L287–288 cast loop; no explicit isOnLadder or ignored-collision filtering | P1 where fallback detects nearby ignored surfaces | Compare grounded/jump eligibility while climbing or alongside an ignored edge versus a valid support surface | Pending |
| PC-R11 | F07, F13 | L168–205 ladder mounting precedes jump at L227; L423 preserves horizontal velocity until physics. Combined input may produce unexpected transitional state | P1, simultaneous W/S/A/D/Space | Establish intended combined input behavior, check no stuck state, drift, residual gravity or collision ignore | Pending requirement/verification |
| PC-R12 | F07, F09 | L28–30 fixed four-slot arrays; casts/probes/overlaps L191, L281, L332 may truncate results if more than four colliders qualify | P1 conditional; first inspect actual scene contact density | Confirm saturation feasibility; if reachable, check a valid support/obstruction is not lost; otherwise defer | Pending reachability |

No new issue meets the Bug classification yet. Do not create a new BugLog row or mark a test Fail until expected behavior and reproducible evidence are established.

## Code Smell / future work

| ID | Location | Observation | Disposition |
|---|---|---|---|
| PC-S01 | F07 L150–241 | Multiple input-handling responsibilities in one long method | Future Work |
| PC-S02 | F09 L265–383 | Multiple physics decisions in one long method | Future Work |
| PC-S03 | F07/F08/F09 | Inline tolerances and duplicated jump assignment/reset | Future Work |

## Execution log (next phase)

No cases executed in this review. Once test design is approved, append rows with Test ID, Function ID(s), linked Risk ID(s) (if any), expected behavior, precondition, input/steps, actual result, status, evidence and tested version. Retain a separate row per test case; mark risks confirmed/rejected/deferred only with evidence. A normal functional expectation is testable even when it is not linked to a risk.

## Systematic Test Design — review draft

See `PlayerController_TestDesign.md` Revision 2 for the latest design: 37 active groups (39 original IDs, T14 merged into T13-BVA and T31 into T30-BVA), all 17 functions and all 12 risk IDs mapped. Thirty A/I candidates (including two P2 internal probes), three manual/editor groups, three conditional reachability/contract gates (T21/T28/T36), one exploratory group (T18). Gates and exploratory observations are excluded from pass-rate calculations; record Deferred separately. Each group records inputs, preconditions, expected result, techniques, function/risk links and Oracle Source. The revision includes the implementation constant register and provisional quantitative tolerances. T25 compares matched left/right platform-edge behavior and records any asymmetry as a risk observation for developer clarification rather than a confirmed bug. Existing PM01/PM02 remain candidates for reuse. This is a final review draft, not a test result or measured code coverage. No production or test source changes have been made.

Execution rows must identify the expanded variant (e.g. PC-T13-BVA-upper-equal), oracle source per assertion, chosen profile, tested version, expected/actual result, status and evidence; use only Pass/Fail for agreed executable assertions and do not count exploratory observations or deferred gates as passing tests.

## Draft implementation checkpoint (review requested; not executed)

- Files: `Assets/Tests/PlayMode/Player/PlayerTests.cs` (existing fixture + PM01/PM02) and `PlayerTests.CoreMechanics.cs` (same partial PlayerTests class, function-specific test methods).
- 45 UnityTest methods map to the 30 A/I candidate groups. This is a first implementation of core fixture variants, not full completion of all scene/variant requirements. Looped variants are not independent Test Runner entries yet. All statuses remain Not Run; the seven M/E/C groups remain separate pending checks, not dummy passing methods.
- Independent C# compiler check: exit 0 using installed Unity 2022.3.62f1's Mono/C# compiler, Unity managed references, Unity TestRunner and NUnit assemblies. Output in temporary directory only. No Unity test execution or asset/scene/project-setting edits.
- Controller SHA-256 verified unchanged: 6939212EE560623D3DC05F48B4B7A9AEE613AA12908920BDD653B7343F3353B5. No Git commit, no replacement of game scripts.
- The fixture operates in temporary runtime scene; uses default Physics2D queries, disables independent controller/animation updates and refuses to simulate when live non-static simulated bodies or a live player already exist. Open an empty scene for tests, not a live level. TearDown unloads fixture and restores simulation mode even on assertion failure. Do not run while developers are actively editing/playing.
- Runtime/actual-scene integration still needs validation; a compile success is not a test pass. An intentionally risk-targeted assertion may reveal a bug (e.g., T23 ignored-only support), but any failure must first be checked for correct fixture and real-world reachability.

| IDs | Implemented initial coverage | Still to verify/expand |
|---|---|---|
| T01,T02 | Prefab initialization and recursive hierarchy | Real L1–L4 initialization, real RailMotion reference, other configuration variants |
| T05,T06,T07,T08 | Prefab and synthetic level profile movement, stop/reverse, jump/land, expired airborne | Real scene movement, leftward/other jump profiles and precise shifted states |
| T09,T10,T11 | Controlled remaining-timer gates and distinct second press after grounded refresh | Actual elapsed timing, before-refresh actionable behavior, real key sequence; no claim of full timing coverage |
| T12,T13,T15,T16,T17 | Explicit trigger callbacks, foot point hit/miss/no input, mount blocked/ineligible and upper margin variants, mid-ladder motion/facing, zero-input top exit, bottom exit, ladder jump | Real triggers and both ladder routes, exact geometry equality and lower/adjustment variants, normal gameplay integration |
| T19,T20 | Approach/overlap/clear, direct collision pair switch/restore | Real L2/L4 ladder-switch paths, geometry in real scenes |
| T22,T23,T24 | Controlled support/air/landing, ignored-only support risk, vertical tolerance | Real legacy/profile/side support, probe geometry and contact-normal BVA, actual jump eligibility ladder/no support |
| T25,T26,T27 | Matched edge observation (no symmetry assertion), reset safety, force restore multiple entries, synthetic lift speed gate | Real L2/L4 crate platform edges before/during/after grace, reversal and falling variants, partial restoration geometry, real L3 lift motion/jump return |
| T29,T30,T32,T33,T34,T35 | Actual FloatingCrate class on fixture, basic acquire/reject, side range, dry falling release, movement, reversal/range/jump release, climb release | Full vertical and water thresholds, release on lost support, actual gameplay E interaction and real levels |
| T37,T38 | Controlled collision/state reset, repeat and held crate, fresh released/held input | Actual checkpoint triggers, multiple permissible frame orders, stale-before-input risk verification |
| T03,T04,T39 | Not implemented | Real keyboard and editor verification (manual) |
| T18 | Not implemented | Exploratory precedence observation; do not score as exact outcome |
| T21,T28,T36 | Not implemented | Reachability/contract gates; Deferred unless relevant |

## Second implementation checkpoint (review revision; Not Run)

The initial checkpoint above is historical. Added `Assets/Tests/PlayMode/Player/PlayerTests.BoundaryCases.cs`, a supplemental partial PlayerTests class. It adds 26 UnityTest methods; total 71 (2 baseline + 43 first implementation + 26 supplemental). The same 30 A/I groups are represented, with 7 separate M/E/C groups. Method count is not variant count, code coverage, or pass count. All remain Not Run. The prefab fixture is still used; no production script, actual level scene, prefab, or project setting was modified. No new BugLog entries.

| Group | New executable fixture coverage | Remaining / intentionally deferred |
|---|---|---|
| T07 | Sustained left/right movement through jump, descent, landing | Actual scene profiles |
| T09 | Walk off and request jump within remaining coyote window; walk off, wait real elapsed time, request after expiry | Exact time equality and real keyboard cadence; timing trials can be Inconclusive |
| T10 | Falling press before ground support, short drop within buffer and longer drop after expiry; no artificial positive timer injection | Real input cadence, exact frame-boundary equality; timing trials can be Inconclusive |
| T11 | Second request before grounded refresh; buffer consumption recorded; equal vertical speed asserted | An identical velocity cannot prove a second jump was rejected. Consumed second request is Inconclusive in this controlled ordering, pending real input/physics reachability (R03); after-refresh test retained |
| T12/T13 | Legacy no-top enter/exit; descending entry and mount correction; lower entry threshold on both sides | Real trigger path; exact equality, .10 adjustment boundary and .97 overlap box geometry / own-top-only contact variants remain partial |
| T16/T19 | Bottom with zero input; two configured fixture ladders and selected top collision flags | Actual L2/L4 routes and trigger reachability |
| T22/T23 | Legacy prefab ground path, adjacent wall not support; unsupported ladder with ignored-only surface risk | Real ladder geometry and actual jump/animation integration |
| T25 | Matched left/right support and jump eligibility asserted at matched inside/outside distances; separate left/right jump inward, regain deck support, walk off, fall and return-to-checkpoint checks | Exact .08 s grace/.045 vertical characterization and physical edge reversal; actual L2/L4 decks. Requirement oracle for matched behavior, not a requirement to preserve existing asymmetrical internal implementation |
| T26 | Non-force retain overlapping edge and restore clear edge, then restore after clearance | Additional offset/equality subtleties (P2 InternalProbe/Characterization) |
| T27 | Jump from a stationary registered lift surface, support false after jump and regained on return; existing speed-threshold fixture retained | Actual moving L3 RailMotion ascent/descent and transport: integration pending |
| T30/T32 | Both strict vertical overlap limits and waterline +/-/nominal equality; dry falling release at vy -0.105/-0.1/-0.095 | Implementation Characterization; actual E/PlayerInteractor remains T29 integration |
| T34/T37/T38 | Crate still in range on loss of ground; reset from airborne; post-reset FixedUpdate before fresh input, then fresh zero input | Actual checkpoint/caller order. Cached movement observation is Inconclusive pending real frame ordering (R06) |
| T01/T02/T05/T29 | Existing fixture methods retained | Real L1-L4 player initialization/profiles, actual player interaction (E) |
| T24 | Existing velocity threshold retained | Cast distance .075, contact normal .55 and precise fallback-probe geometry (deferred detailed characterization) |
| T03/T04/T39, T18, T21/T28/T36 | No scored automated test added | Manual/editor, exploratory, and reachability gates stay separate |

Oracle and reporting: the paired T25 fixture assertions follow the agreed symmetric support/jump requirement; any mismatch is a candidate for investigation and real-scene reproduction, not automatic confirmation of a gameplay bug. Characterization assertions on internal thresholds are not new game requirements. Test Runner loops cover multiple input values but stop at first assertion failure; do not claim independent execution of remaining variants. Inconclusive timing/scheduling cases and deferred gates must not be counted as Pass. 

Verification: independent C# compilation against Unity 2022.3.62f1 managed, TestRunner and NUnit assemblies completed with exit code 0 for all 71 methods. No PlayMode execution performed. Controller SHA-256 unchanged: 6939212EE560623D3DC05F48B4B7A9AEE613AA12908920BDD653B7343F3353B5.

## Test execution blocker: invalid NUnit category names

The first execution attempt reported "Category name must not contain ',', '!', '+' or '-'". The 71 UnityTest methods used category labels of the form PC-Txx. Renamed only the NUnit category attributes to PC_Txx in all three PlayerTests source files; the documentation IDs PC-Txx, test method names, assertions and production code are unchanged. Static scan found zero remaining forbidden characters in Category attributes under Assets/Tests; independent compilation exit code 0. This is a test infrastructure correction, not a confirmed gameplay defect or a successful PlayMode run. Re-run after Unity recompiles; report the actual results separately.

## First PlayMode execution and gameplay triage (2026-12-16/17)

Run evidence: user Test Runner screenshot reported 71 methods, 63 pass and 8 non-pass. The user supplied all eight method outputs; no exported XML was available. Of the eight, five had failed assertions (T13, T19, two T23 variants, T22), and three explicitly returned Inconclusive (T10, T11, T38). This is a reconstruction from the submitted outputs, not a new run or confirmation that the remaining integration coverage passed.

| Test / risk | Evidence and gameplay impact | Disposition |
|---|---|---|
| T10 / timing | Actual frame 0.060581 s exceeded fixture maximum .04 s. | Test infrastructure; revise timing measurement. No gameplay bug. |
| T11 / R03 | stale grounded=true, vy=11.78, buffer and coyote consumed after second request. User confirms occasional unintended second jump during gameplay. Extra jump may defeat platform, crate and ladder puzzles. | Confirmed gameplay defect by tester observation; targeted fix priority P1. Record formal BugLog reproduction (level/location and input sequence) when available; regression must preserve first jump, coyote, buffer and ladder jump. |
| T13 / R04 | Foot point located ladder but Climbing assertion false. User reports no noticeable difficulty in actual gameplay. | Deferred; no confirmed gameplay defect. Keep failed fixture result as evidence, do not relabel Pass. |
| T19 / R04 | Two-ladder synthetic fixture assertion false; user reports this scenario is no longer present in current game content. | Deferred configuration gate per tester report; current scene reachability not independently rechecked. |
| T23 / R10 | Both variants reported grounded=true with ignored-only surfaces; user reports recurring visible unsupported standing and supplied screenshot at crate edge. A visibly unsupported standing character is a confirmed observed gameplay symptom; the precise physical-support/ground-state cause of that screenshot still requires verification. | P1 targeted investigation/fix. The two assertions share a fallback filtering defect; do not count as two separate bugs. Check actual body collider, true support, ignored collision flags, edge clearance and fallback probe width separately. |
| T22 / legacy | Airborne helper still reported grounded=true, before intended legacy assertions; user has not seen this in formal levels. | Deferred legacy/prefab configuration check; retain original failure. |
| T38 / R06 | Cached horizontal velocity 6.5 before fresh input, fresh zero input stops movement. User reports Ashi appearing in front of the player / facing the player following reset, rather than confirming unintended player displacement. | Player input residual remains low priority/inconclusive. Separate companion integration observation (not established as a consequence of R06). |

Companion observation: Level1Game calls Player.ReturnTo(checkpoint) followed by Ashi.ResetToStart(). AshiCompanion.ResetToStart clears smoothing velocity and celebration and sets flipX false, but does not synchronize lastPlayerX, followDir, lastPosition or stillTime with the teleported player. LateUpdate derives followDir from the position delta, so a teleport can be interpreted as normal movement and can choose a wrong following side/facing. This is a plausible independent explanation, not a confirmed root cause without a reproducible reset sequence. Investigate in Ashi module/integration; do not change PlayerController to fix the dog without evidence.

Proposed prioritization: (1) investigate and repair actual no-support standing / false grounded, with regression at both crate edges and normal floor, ladder top, lift; (2) repair repeat jump eligibility, retaining legitimate coyote/buffer and ladder jumps; (3) retest both defects together, then run full PlayerTests regression; (4) inspect Ashi reset/facing as a separate companion issue; (5) defer T13/T19/T22 and R06 unless actual gameplay impact is reproduced. T10 fixture reliability can be fixed before regression without changing game code. The order is a proposed repair plan, not completed fixes or pass results. No gameplay files modified; formal BugLog workbook entries and exact repro locations remain pending.

## Targeted fix 1: false grounded and persistent crate-corner standing (2026-12-17)

Status: local implementation, pending tester PlayMode and actual level reproduction; no commit or push. This change addresses R10/R05; R03 repeat-jump repair is intentionally separate. Scene inspection: L2 cratePlatform refers to the left middle platform; the movable FloatingCrate solid is a separate collider on a child of its rigidbody. L4 cratePlatform points to Plank crate solid; L1/L3 are unassigned, and L3 has a separate cloudLift reference. The screenshot alone does not identify which exact collider held the player.

Root causes in source: the supplemental foot overlap ignored the main cast's ladder/ignored-pair filters and accepted a laterally overhanging probe. The crate-edge response only ran for qualifying cast normals, the dedicated .08 s grace was right-only, and the release depended on continuing outward horizontal velocity. A stationary capsule can remain perched on a corner. These explain plausible paths to false grounded and visible hanging; exact live-level root cause is pending manual validation.

Changes in PlayerController.cs:
- Fallback support rejects ladder state, ignored pairs and out-of-deck-center matches; ordinary inboard support and cloud lift special velocity logic retained.
- Crate corner handling covers both the existing configured deck and actual FloatingCrate solids; considers cast side normals and fallback candidates. Preserves .08 s grace symmetrically, tied to the last actually supported crate deck; no grace when the real collider is horizontally clear.
- After grace, a stationary or outward-input character without other valid support releases the corner contact; retain inward-input recovery. Restore after corner clearance using the collider's rounded-foot depth, or when back above deck/reset; no gravity, input, prefab, scene, or jump changes. The old fixed .12 lower clearance is now a minimum, with the actual capsule-derived depth used as needed. Coyote and jump buffer values unchanged.
- Regression additions in PlayerTests.BoundaryCases.cs: T23_ProbeOverhangWithoutBodyOverlap, T25_StopOutsideRegisteredDeck, T25_StopOutsideUnregisteredFloatingCrate (mirrored sides; actual gravity/drop and restoration assertions; fixture frozen movable crate rather than actual moving level crate). Existing T23 and T25 tests retained. Total 74 UnityTest methods, not executed in this revision.

Verification: independent controller and test C# compile exit 0 using Unity 2022.3.62f1 references; controller standalone compiler reported only serialized-field assignment warnings. This is not a Unity import/PlayMode pass. Manual acceptance: in L2/L4 stand on box/platform, move to each edge and stop, verify the player drops naturally once support is lost, can walk off or jump back, and can still push the crate from the side; verify normal ground, ladder entries/exits, L3 lift and respawn. Run T23/T25 first, then all tests. Do not upload until tester confirmation.

## Targeted fix 1, follow-up: ordinary platform corners (2026-12-17)

Manual retest by user: after the crate-specific fix, character still remains visibly suspended for a long time after releasing movement on ordinary grassy platform edges; occurs in multiple levels (screenshot supplied). Previous fix was incomplete: only configured crate decks and FloatingCrate solids were eligible for temporary corner collision release. Ordinary deck center-outside support was rejected but its real capsule contact could still hold the body.

Local revision: extend the same release path to flat, wider-than-tall, static BoxCollider2D ground surfaces. Ordinary ledges do not receive crate grace; existing coyote time remains unchanged. Vertical walls and non-static moving/rotating mechanisms (including the cloud lift) are excluded; configured crate behavior unchanged. The collision is disabled only on near-top unsupported edge contacts and only when no other valid support is found. Restore after corner clearance, valid return above deck or checkpoint reset. Added T25_StopOutsideOrdinaryPlatform and T25_VerticalWallCollisionNotDisabled. Total 76 UnityTest methods; independent C# compile of controller and tests exit 0; no PlayMode run, commit or push. Multi-level manual and automated regression still pending.

Separate observation: user reports incorrect player facing upon respawn. Diff inspection confirms the first fix did not change SetFacingDirection or input sampling; ReturnTo already retained facing/horizontal/vertical input before these edits. New edge handling can increase the occasions on which respawn is reached; no causal link established. Preserve facing behavior until expected respawn orientation is clarified; do not silently bundle a separate fix.

## Repair rollback / scope decision (2026-12-17)

User requested rollback of both iterations of targeted fix 1 after the continuing multi-level platform-edge issue and concern about respawn facing. Restored PlayerController.cs byte-for-byte to the pre-fix working version (SHA-256 6939212EE560623D3DC05F48B4B7A9AEE613AA12908920BDD653B7343F3353B5); removed only the five supplemental methods added for these two iterations (and their helper), retaining the original 71 tests and all historical execution evidence above. Both ground/edge patches are withdrawn, not accepted fixes. R05/R10 remain open/deferred for later investigation in the actual level with collision evidence. Player respawn facing remains a separate unresolved behavior decision. R03 unintended second jump is the next proposed targeted repair. No other game source, project settings, scenes or prefab changed; no commit or push. Previous 74/76-method counts and compile checks are historical, not the current baseline.

## Targeted fix 2: unintended repeated jump (R03, 2026-12-17)

User approved the minimal patch after rollback of the separate edge fixes. In PlayerController.ApplyInput, both successful jump paths (normal/coyote/buffer and ladder jump) now immediately set isGrounded=false after clearing jumpBufferTimer and coyoteTimer. Exactly two production lines added; no ground detection, movement, collision, reset, scene, prefab or parameter changes. This prevents stale grounded eligibility from rearming coyote time between input and physics steps; does not resolve independently false support (R10).

Regression: existing T11_SecondRequestBeforeGroundRefresh now asserts immediate Grounded=false, zero timers after the first jump, no coyote refresh on another Update, pending (unconsumed) second request and unchanged velocity, then advances physics and checks another request cannot reset the reduced upward speed. Existing T17_LadderJump also asserts consumed ground eligibility and no stale coyote refresh. Existing after-refresh, coyote, buffer and other movement tests retained. Total remains 71 UnityTest methods. Independent C# compile exit 0 for controller and tests (controller serialized-field warnings only); PlayMode and gameplay verification pending. No commit or push. Test manual rapid Space presses both on ground and immediately after jumping, see normal fall and ability to jump again after landing, and verify ladder jumps and legitimate walking-off-platform coyote jump.

## R03 change-impact analysis and targeted regression plan (2026-12-17)

Tester reports initial manual checks generally successful; individual cases/results and full PlayMode results not yet supplied. Source diff is exactly two additions of isGrounded=false upon successful jumps. All four scene profiles have jumpForce=11.78, coyoteTime=.10, jumpBufferTime=.12, solidLadderOpening=true. Search for IsGrounded readers in game source identified PlayerController, PlayerAnimator, AshiCompanion, RailPressurePlate, TidalCavern and RopeBalance. No other direct gameplay readers found in the inspected C# source. Ordinary non-jump ground detection and reset behavior remain unchanged; indirect effects are possible via the companion and gameplay consumers.

| ID | Scene | Impact path / targeted manual regression | Expected |
|---|---|---|---|
| R03-RG01 | L1 (shared logic) | Grounded jump, rapid second press before/after physics, running jump left/right, land and jump again; try ordinary coyote and pre-landing buffer | No unintended second jump; normal first/next jump, horizontal control and valid coyote/buffer preserved |
| R03-RG02 | L1 (shared) | Jump and land standing/moving; climb, pause and jump off ladder | PlayerAnimator uses IsGrounded; correct jump/fall/idle/walk and ladder poses, no persistent air/ground pose |
| R03-RG03 | L1 (shared) | Observe Ashi during standing jump, running jump, landing and ladder jump near safe platforms | Dog follows and changes pose normally; no abnormal separation or unexpected fall/reset |
| R03-RG04 | L2 and L4 | Grab/push crate, jump while holding, try E+Space, land and reacquire from both sides | Jump releases crate; no airborne grab, stuck pushing or changed legal reacquisition |
| R03-RG05 | L2 | Stand still near unsearched configured bush for 3 sec; jump before threshold, land and wait again | Ashi sniffs only after continuous still supported time; jump resets the timer |
| R03-RG06 | L3 | Stand on RailPressurePlate, jump off and land; use cloud lift and jump from lift, return to it | Pad activates while standing, releases when leaving, retains designed 3 sec hold after lift reaches bottom; lift operates and boarding/jump/landing remain possible |
| R03-RG07 | L3 and L4 | In quiet tide phase stand near hidden rock for 3 sec, interrupt with jump, land/repeat; verify tide warnings/respawn normally | Sniff requires supported stillness again; tide scheduling and warning/recovery remain functional |
| R03-RG08 | L4 | Stand with Ashi on rope balance platform, jump and land back, traverse to next deck | No excessive or persistent tilt, dog load resumes when supported; player can progress |
| R03-RG09 | L2 or L3 | Jump/fall into water, respawn, move and jump | Respawn and controls still work; pre-existing facing/edge issues tracked separately, not automatically attributed to R03 |

Automation: prioritize PC_T07/T08/T09/T10/T11/T17/T25/T27/T29/T30/T33/T34/T35/T37/T38, then full 71-method run. Manual cases above cover actual scene consumers absent from prefab fixture. Existing deferred T13/T19/T22, earlier T23 false-ground failures and T38 timing observation are pre-existing; report any remaining or new failures accurately, not as R03 regressions by default. No production or test edits performed for this impact analysis; no execution or commit.

## R03 manual regression execution results (tester report, 2026-12-17)

| Case | Level | Feature | Reported result |
|---|---|---|---|
| RG01 | L1 | Normal jump / no unintended double jump | Pass |
| RG02 | L1 | Player animation | Pass |
| RG03 | L1 | Ashi following | Pass |
| RG04 | L2 | Crate interaction | Pass |
| RG05 | L2 | Bush sniffing | Fail |
| RG06 | L3 | Pressure plate and cloud lift | Pass |
| RG07 | L3 | Hidden rock sniffing | Fail |
| RG09 | L3 | Water respawn | Pass |
| RG08 | L4 | Rope balance platform | Pass |
| RG04b | L4 | Crate interaction | Pass |
| RG07b | L4 | Hidden rock sniffing | Fail |

Summary: 11 reported manual regression checks, 8 Pass (72.73%), 3 Fail (27.27%). This is the targeted manual suite only; no new automated-run result supplied. R03 direct gameplay acceptance passed (RG01); wider regression remains open. Do not count the three sniffing failures as three confirmed new game defects or attribute them to the jump patch until compared with baseline.

Failure triage: L2 uses AshiCompanion.CheckBushes (requires grounded, not climbing, per-frame position change <= .001 world units, a live unsearched configured bush within horizontal 1.25 and vertical .9, continuous still time >= 3 seconds). L3/L4 use TidalCavern.Advance (active hidden rock in same distance bounds, grounded, position delta <= .001, velocity magnitude <= .1, not waiting, >= 3 seconds); they share the sniff-pose display path in AshiCompanion, where tide warning bark takes precedence over sniff. Immediately after a real jump, isGrounded=false is intentional and should reset stillness. Ground detection after landing is unmodified. Potential causes include configuration/proximity, tiny continuous movements, stale ground state after landing, warning masking sniff, or missing visual pose; exact failed phase and pre-patch baseline not yet known. These are hypotheses, not diagnosed root causes.

Follow-up: for each failed scene, use an eligible unsearched location, stand on solid ground in a non-warning period, release input and wait at least 4–5 seconds without jumping. Record whether sniff starts; then jump, land and wait again. Compare exact same steps with pre-patch baseline if behavior differs or remains unclear; preserve current local patch and do not overwrite unreviewed user work. Check runtime isGrounded/near target/stillTime/sniffing/pose if needed. No production changes; R03 remains fixed locally, pending regression closure and user-approved Git upload.

### Tester clarification: sniff eligibility (2026-12-17)

Tester clarified that sniffing is intended only near an eligible hiding object containing undiscovered garbage and reports the behavior is normal. Source supports this conditional behavior: L2 uses the configured scentBushes list with active/CanInteract checks; L3/L4 use configured active hiddenRocks. Not every bush/stone is an eligible target, and a searched object is no longer eligible. The original RG05/RG07/RG07b Fail entries are retained as historical observations but reclassified as invalid test precondition / expected no-sniff behavior, not confirmed regression failures. Current evidence: 8 explicit passes, 3 reclassified observations with no confirmed regression; record 11/11 Pass only if positive sniffing at a valid unsearched target (including after jumping/landing) is explicitly confirmed. No gameplay code changes or upload; automated regression remains pending.

## Approved routine-suite pruning and timing-fixture adjustment (2026-12-17)

User approved the 8-method list above (see Revised execution scope in PlayerController_TestDesign.md). Added NUnit Ignore with explicit reason and Deferred/Archived category to these methods, preserving bodies and IDs. Count verified: 71 discoverable UnityTest methods; 63 runnable, 4 Deferred and 4 Archived (8 ignored total). Other variants and the R03 regression assertions remain intact. Original 63-pass/8-nonpass baseline and manual results are historical and unchanged; the new 63 runnable count is not a pass count. To reactivate a deferred method, remove Ignore after review.

T10_FallingPressExpiresBeforeLanding retained and fixture timing adjusted: allow longer positive Update frames for the expired partition and advance physics in substeps <= .02 s, while actual controller timer uses measured Update delta. Short valid-window trials still enforce the .04 s cadence and may be Inconclusive; no fabricated pass. Independent C# compiler exit 0. No new PlayMode execution performed; pending tester Run All. No production code touched in this revision (existing R03 two-line local patch retained); no commit or push.

## PlayerController phase summary and handoff (2026-12-17)

Decision: user approved moving on to the next module, while preserving the unresolved floating/edge-standing issue as Future Work. PlayerController is substantially tested and at a phase milestone, not certified defect-free. The current local R03 patch is retained; follow-up PlayMode regression/commit remain pending.

| Execution / outcome | Evidence and status |
|---|---|
| First PlayMode baseline | 71 methods: 63 Pass, 5 assertion failures, 3 Inconclusive (8 non-pass total; 88.73% raw pass proportion). T13, T19, T22, two T23 failures; T10, T11, T38 Inconclusive. User screenshot and individual messages, not exported XML. |
| R03 defect | Unintended double jump, confirmed by tester in actual gameplay. Two-line local fix sets isGrounded=false upon each successful jump; T11/T17 strengthened. Direct manual acceptance RG01 reported Pass. |
| Post-fix targeted manual regression | 11 checks across L1-L4; 8 explicit Pass (RG01, RG02, RG03, RG04, RG06, RG09, RG08, RG04b), 3 original sniff Fail observations reclassified invalid precondition / expected no sniff (RG05/RG07/RG07b). Tester reports sniff behavior normal; exact positive valid-target rechecks not explicitly reported. No confirmed new regression in reported checks; do not report 11/11 measured Pass without that confirmation. |
| Post-fix automated regression | Test code static C# compile passed. No new PlayMode result received. Current inventory 71 discoverable, 63 runnable, 4 Deferred plus 4 Archived ignored. Do not infer a pass count from runnable count. Run All and record actual results before declaring automated regression closure. |
| Scope decisions | T13 foot discovery deferred (no noticeable gameplay impact); T19 dual-ladder and T12/T22 legacy variants archived; T38 cached reset movement deferred (actual impact unconfirmed); T25 redundant observation archived; both T23 risk tests deferred, not passed. T10 timing fixture adjusted and retained. |

### Future Work / open defect

- R05/R10: visible suspended standing at box and ordinary platform edges, confirmed by user in several levels. Both targeted repair iterations were rolled back after incomplete results; defect remains OPEN / DEFERRED (Future Work), not fixed or dismissed. Retain the two T23 regression probes, screenshot/observations and attempted-fix history. Suggested next investigation: reproduce in actual scene, inspect player capsule, platform collider bounds, contact/normal, rb velocity, IgnoreCollision and Grounded independently; then decide minimal repair. Priority depends on gameplay impact and remaining time.
- Player respawn facing: separate unresolved observation; clarify intended reset direction before modifying. R06 cached-input risk remains deferred.
- Companion position/facing after reset: carry into next AshiCompanion review as a risk candidate, not a confirmed consequence of PlayerController.

### Next module

Recommended next script is Assets/_EcoQuest/Scripts/Level1/AshiCompanion.cs, with Function Inventory, evidence-led Code Review/Risk Register, focused test design against actual L1-L4 configurations, baseline/implementation, execution and targeted fixes/regression. Carry forward the known reset-following/facing observation, edge following, pose transitions and conditional sniffing requirements. Continue to distinguish bugs, risks and smells and retain actual outcomes. No other source changes, commit or upload in this phase-summary step.
