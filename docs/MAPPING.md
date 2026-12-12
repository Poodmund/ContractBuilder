# Contract Builder node → Contract Configurator mapping

This is the reference for what the exporter does with each node in the Contract Builder: the stock nodes it shares with the Mission Builder (named as they appear in the Contract Builder) and its own nodes. The single source of truth in code is `src/ContractBuilder.Core/NodeSupport.cs` (what is allowed) and `src/ContractBuilder.Core/MissionConverter.cs` (how it is converted).

## How the node graph becomes a contract

The editor's graph works the way it does in the Mission Builder: a state machine where one node is active, and the first connected node whose tests pass becomes the next active node. A contract is a tree of parameters. The converter walks the graph from the Start node:

| Graph structure | Contract Configurator |
|---|---|
| Chain of nodes A → B → C | `Sequence` of the nodes' parameters |
| Node with several outgoing branches that can each reach success | `Any`, one `Sequence` per branch |
| Node with several test groups | `Any` of the groups |
| Several tests in one group | `All` (or one `VesselParameterGroup` if they watch the same vessel) |
| Branch that can only end in a Fail End node | Contract-wide failure parameter (see below) |
| Catch-all node leading to Fail | Contract-wide failure parameter |
| Node with no tests (actions only) | No parameter; its actions fire when the previous step completes |
| Start node / action nodes docked to Start | Actions fire on contract acceptance |
| Action nodes docked onto an objective | Actions fire when that objective is completed (`PARAMETER_COMPLETED`), like actions connected after it; with Objective Options' *Docked actions happen when it* = Fails, when it fails (`PARAMETER_FAILED`) |
| Action nodes on a Fail branch | Actions fire when that branch's failure parameter fails (`PARAMETER_FAILED` with its name), not on any contract failure |
| Objective nodes with no arrows in or out | Each becomes its own top-level `PARAMETER`, active from acceptance and completable at any time, by any vessel |
| Success End node | Contract completes; its messages show on success |

In a `Sequence`, every step but the last gets `disableOnStateChange = true`: as in the Mission Builder, a step once passed stays passed (landing and then taking off to fly home doesn't undo the landing). Objective Options' `Keep updating` turns this off for a step.

Vessels: tests on the player's own vessel are grouped in a `VesselParameterGroup`. The first one defines `PlayerVessel`; later ones refer to it. Spawned vessels are referred to by their name.

### Docking

The Contract Builder replaces the editor's docking rules (Harmony patches on `MEGUINode.CanDock`, `WillDock` and `CheckDockStatus`) with ones that match what the exporter understands:

| Node dragged | Can dock onto |
|---|---|
| Contract Settings | Start only; it's put back on Start if dragged away |
| Contract Group | Start only |
| Spawn Vessel, Spawn Kerbal | Start (as in the stock editor) |
| Action nodes | Start (fire on acceptance) or an objective (fire when it's completed) |
| Objective Options | An objective |
| Use Variables | An objective, Spawn Vessel or Spawn Kerbal |
| Repeat for Each | An objective, or a logic group |
| Everything else, including objectives and the stock "logic" tests (Reach Altitude, Crew Count, Always True, Time Since Node...) | Nothing |

As in the stock editor, nothing docks onto a node that is itself docked. A node docked in the Contract Builder loses its outgoing arrows. The node list's search box is hidden, because it searched every Mission Builder node.

## Tests

Nodes marked dropped or blocked below are hidden in the Contract Builder's sidebar; they can only turn up in a project first made in the Mission Builder.

| Stock test node | Exported as | Notes |
|---|---|---|
| Landed / Splashed / Flying | `ReachState` situation | Any, body, biome, or area (area adds a waypoint + `VisitWaypoint`). Launch site option not yet supported. |
| Orbit (shown as "Specific Orbit") | `FIXED_ORBIT` (`targetBody`, the drawn `ORBIT`) in the shared `OrbitGenerator` + `ReachSpecificOrbit` (`index`, `deviationWindow` = 100 − accuracy %, at least 1) | Drawn in the map view, like stock satellite contracts |
| SOI Reached | `ReachState` targetBody | |
| Science Experiment | `CollectScience` | "Received" → recoveryMethod RecoverOrTransmit |
| Crew Count | `HasCrew` | |
| Kerbal Recovery | `RecoverKerbal` | Needs a specific Kerbal |
| Vessel Recovery | `RecoverVessel` | |
| Plant Flag | `PlantFlag` | Any or body |
| Altitude | `ReachState` min/maxAltitude (or terrain altitude) | Greater/less than only |
| Velocity | `ReachState` min/maxSpeed + speedMode | Surface or orbital only |
| Vessel Mass | `VesselMass` | |
| Time Since Node / Time Since Accepted (greater than) | `Duration` | As a failure branch: `Timer` |
| Distance | vessel↔vessel: `Rendezvous`; vessel→location: waypoint + `VisitWaypoint` | "Closer than" only. Either vessel can be a Contract Vessel |
| Go To | `WAYPOINT` (altitude 0) + `VisitWaypoint` (`horizontalDistance` = the area's radius) + `ReachState` LANDED/SPLASHED (with `maxSpeed` unless the speed check is off) | |
| Fly Through | `WAYPOINT` at the volume's centre + `VisitWaypoint` (`distance` = radius) | Altitude converted to height above the terrain; a cone becomes a sphere around its centre |
| Part Docking / Undocking (docked) | `Docking` | Older projects (the sidebar offers the Contract Builder's Docking instead). A Contract Vessel *Identified by Docking* with this objective picked adds `defineDockedVessel = <name>` |
| Vessel Destroyed (shown as "Vessel Lost (Fail)") | failure only → `VesselNotDestroyed` | |
| Kerbal Killed | failure only → `KerbalDeaths` | |
| Always True | removed (passes immediately) | |
| Always False | branch removed | |
| Accuracy, Mission Score | dropped with warning, branch removed | Score only |
| Everything else | blocks export | See NodeSupport.cs |

## Actions

As for tests, dropped or blocked action nodes are hidden in the Contract Builder's sidebar.

| Stock action node | Exported as |
|---|---|
| Dialog Message, Display Message | `DialogBox` behaviour |
| Dialog Box | `DIALOG_BOX` in the `DialogBox` behaviour: `condition` (+ `parameter`) from where it's placed, `position`, `width`, `height` (when not 0), `title`, `titleColor`; a picture section (`INSTRUCTOR` `name`/`animation`, `KERBAL` `characterName`, `crewIndex` or `gender`, or `IMAGE` `url`; `characterName`, `showName`, `textColor`); `TEXT` (`text` with `&br;` line breaks, `textColor`, `fontSize`); for More text a `BREAK` and a second `TEXT` |
| Funds (add/subtract) | `rewardFunds` on the objective that completes just before it (End node payouts go on the last objective of that path), `advanceFunds` at start, `failureFunds` on the failing objective (Fail branch, or docked actions on failure), contract `failureFunds` on other Fail end nodes |

When something fails (`PARAMETER_FAILED`): DialogBox `condition`, Message `CONDITION`, SpawnVessel `CONDITION` (only for optional objectives; otherwise the contract is over), and `onState` for CopyCraftFile, DestroyVessel, ChangeVesselOwnership, ChangeKerbalType and RunCutScene. Contract Configurator's Expression behaviour has no `PARAMETER_FAILED`, so Change Counter uses `CONTRACT_COMPLETED_FAILURE` when the failure fails the contract, and is an error for an optional objective. UnlockPart, UnlockTech (completion only), ExperimentalPart and AwardExperience are left out (warning or error). Change Counter's *When = ContractOffered* writes a `CONTRACT_OFFERED` node (docked to Start only).
| Spawn Vessel (landed/splashed/orbiting) | `SpawnVessel` behaviour; craft copied into the contract folder |
| Spawn Vessel (player-built) | Nothing - the player builds it |
| Spawn Kerbal (at start) | `SpawnKerbal` behaviour. A stranded Kerbal gets `kerbalType = Unowned`, `owned = false` (like stock rescues: not controllable until picked up, joins the roster once recovered) |
| Spawn Options (Spawnable category; picks a Spawn Vessel / Spawn Kerbal) | On that spawn's `VESSEL`: `name` (Vessel name), `owned` (false for *NotPlayer*), `vesselType`, `craftPart` instead of `craftURL`, or *Craft file from another mod* as `craftURL` (no craft copied; spawned even when the Spawn Vessel node has no craft, which the editor otherwise treats as player-built), `flagURL`, `heading`/`pitch`/`roll`, `height` (landed), a `CREW` with `count` and no name (CC makes up unowned Kerbals). Landed vessel or Kerbal at a known place: `pqsCity` (+ `pqsOffset`) and its body instead of `lat`/`lon`. On a `KERBAL`: `heading` (landed) and the known place; vessel-only settings are ignored with a warning. *Contract Configurator values*: `key = value` lines set last on the `VESSEL`/`KERBAL` (first line per key replaces, an empty value removes; `ORBIT` also removes the orbit block, `ORBIT.<key>` sets one value in it; `deferVesselCreation` goes on the SpawnVessel behaviour) |
| Mission Score, Score Modifier, Set Camera | dropped with warning |
| Everything else | blocks export |

## Known limitations (v0.1)

- Loops in the graph block export (contracts can't repeat objectives).
- Objective nodes docked onto other nodes block export (unless they are score-only). The Contract Builder's editor doesn't let objectives dock; they only turn up in projects made in the Mission Builder or with an earlier version.
- End node is only allowed on steps of the flow. On a docked node, a setup, requirement, variable or Contract Vessel node, Objective Options, Use Variables, Repeat for Each, a logic group, or a whole-contract rule (Mission Clock, Countdown, Flight Conditions with `failWhenUnmet`) it's an error; the editor hides the checkbox there unless it's already ticked.
- Failure branches must be a single failure test followed only by action nodes, and are built after the objectives (so a vessel an objective identifies can be watched). Objective Options docked onto the failure test apply to its parameter. Vessel destroyed becomes `VesselNotDestroyed` (with `vessel` = the watched vessel's name, not a vessel group), Kerbal killed `KerbalDeaths`, a greater-than time test a `Timer` with `failContract = true`, and any other objective a `None` around that objective's parameters (fails when they're completed). Always True, Mission Clock and Countdown can't be failure tests.
- Failure conditions apply from acceptance, even if in the graph they only hang off a later step (except time tests, which start when that step completes). Contract Configurator has no way to start watching a parameter later.
- Spawning vessels on a launch pad/runway, and spawning Kerbals part-way through a contract, aren't supported yet.

## Logic groups: All Of, Any Of, At Least N, At Most N, None Of (Utility category)

Arrows out of a logic-group node start branches; every branch must lead to the same next node (the join). A branch can be a chain of objectives (exported as a `Sequence`). The join and everything after it continue in order. Groups can be nested inside branches and repeated along the chain, so any mix of "in order" and "any order" sections is possible.

| Node | Contract Configurator | Notes |
|---|---|---|
| All Of | `All` (or the vessel group itself) | Every branch, in any order |
| Any Of | `Any` | One branch is enough |
| At Least N | `AtLeast` with `count` | N branches, in any order. N must be 1 to the number of branches |
| At Most N | `AtMost` with `count` | A limit, not a step: counts as done at once, so the join follows straight away; completing more than N branches fails the contract. 0 = none may happen (like CC's `None`). Always any vessel |
| None Of | `None` | A rule, not a step: counts as done at once; completing any branch fails the contract. Always any vessel |

- Same vessel for all (default; All Of, Any Of, At Least N): the group is wrapped in one `VesselParameterGroup` (defining or reusing the player's vessel), so one vessel must complete the branches, e.g. a Grand Tour. Later objectives that pick "your vessel" (a player-built Spawn Vessel) refer to it; objectives on Active Vessel after the group can be done by any vessel. For All Of the vessel group itself is the "all".
- Off: each branch can be completed by any vessel.
- Text in the contract replaces the group's default line.

Elsewhere, several arrows out of a node still mean "one of these paths" (`Any`), without a shared next node.

## Contract vessels (Contract category)

A Contract Vessel node names a vessel the contract tracks (e.g. "CommSat I"). It appears in every vessel picker, stock nodes included, after the vessels the contract spawns. Objectives about it are grouped under that name using Contract Configurator's vessel keys:

- The first vessel group about it gets `define = <name>`; later ones (and failure conditions) get `vessel = <name>`.
- Different from the other contract vessels (default on): the defining group also gets a hidden `IsNotVessel` for each other such contract vessel, so one craft can't count as two of them.
- Identified by Docking: defined by the picked Docking objective's `defineDockedVessel` (the vessel the two make once docked), never by a vessel group; groups about it get `vessel = <name>` and must come after the docking. It's never kept apart from the other contract vessels (it's made of them).
- Identified by an earlier contract: never defined here, always `vessel = <name>`, and a `ValidVessel` requirement is added so the contract is only offered while that vessel exists. Contract Configurator shares vessel names between contracts, so this is how follow-up contracts (resupply, crew rotation...) refer to a station or satellite another contract created.
- All Of / Any Of / At Least N with "Same vessel for all": if the objectives in its branches name exactly one contract vessel (and never your vessel), the group tracks that contract vessel instead of your vessel. That's how one satellite's objectives are kept together in a network: an outer All Of (any vessel) holding one inner All Of (same vessel) per satellite.
- Vessel-to-vessel tests (Distance, Docking, Connected to Vessel, Not That Vessel) can point at contract vessels. A contract vessel this contract introduces that's only ever the *other* vessel of a test (never a group's own vessel) is never defined, so the test could never complete: an export error (Not That Vessel excepted).

## Visit Location (Location category)

Exported as one Contract Configurator `WaypointGenerator` behaviour (shared by all the contract's waypoints) and a `VisitWaypoint` with that waypoint's `index`:

| Location | Waypoint |
|---|---|
| Known place | `PQS_CITY` (`targetBody`, `pqsCity`): the KSC, Island Airfield, anomalies... listed from the game's bodies |
| Near a known place | a hidden `PQS_CITY` plus `RANDOM_WAYPOINT_NEAR` (`nearIndex`, `minDistance`/`maxDistance` from km) |
| Random on a body | `RANDOM_WAYPOINT` (`waterAllowed`, `forceEquatorial`) |
| Near a vessel | `RANDOM_WAYPOINT_NEAR` (`vessel` = the contract vessel's or spawned vessel's name, `minDistance`/`maxDistance`); `targetBody` = the body picked |

Several waypoints: one waypoint node per waypoint (not CC's `count`, which would shift the indexes of later waypoints), each with its own `VisitWaypoint` (`disableOnStateChange = true`, so each stays visited). *Each one near the last*: every waypoint after the first is a `RANDOM_WAYPOINT_NEAR` with `nearIndex` = the one before. Names: one `name` for all, or one each. *Show the waypoint*: AfterObjective adds `parameter` = the picked objective's parameter (CC shows the waypoint once it's complete); Never adds `hidden = true`.

Altitude: on the ground (`altitude = 0`), a height above the terrain, or random (no `altitude`, so Contract Configurator picks one within the atmosphere). "How close" sets `distance` (0 = Contract Configurator's default: 500 m near the ground). "Show entering/leaving messages" sets `showMessages = true`. "Must be landed there" adds `ReachState` LANDED/SPLASHED in the same vessel group. Random spots are picked when the contract is offered. For a spot picked on the map, use the stock Go To or Fly Through nodes (above).

## Specify Waypoint and Visit Waypoint (Location category)

A **Waypoint** node (`ActionCBWaypoint`) is one waypoint in the contract's `WaypointGenerator`; the Specify Waypoint nodes' waypoints come **first**, in node order (index 0, 1, 2...), before those of Visit Location, Go To and Fly Through, so their numbers don't depend on the rest of the contract. Kind: Fixed → `WAYPOINT` (`latitude`, `longitude`, `underwater`), KnownPlace → `PQS_CITY` (`pqsCity`, `pqsOffset`), Random → `RANDOM_WAYPOINT` (`waterAllowed`, `forceEquatorial`), RandomNear → `RANDOM_WAYPOINT_NEAR` (`nearIndex` = the picked Specify Waypoint node's index, or the typed expression; `minDistance`, `maxDistance`, `waterAllowed`). `targetBody`: the body expression, the known place's body, the body picked, or none (Contract Configurator's `@/targetBody`). `altitude` as typed (empty: none, a random height). `icon`: the icon file if given (another mod's texture: noted in the report), else the map icon. Show the waypoint: AfterObjective → `parameter` = the picked objective's parameter; Never → `hidden = true`; Expression → `hidden = <expression>`. Waypoint list name → the `WaypointGenerator`'s `name` (otherwise a generated one), for expressions such as `@/Sites.Waypoints()`; Specify Waypoint nodes that give one must agree.

**Visit Waypoint** (`TestCBVisitWaypoint`) → `VisitWaypoint` with `index` = the picked Specify Waypoint node's index (or the typed expression), `distance`/`horizontalDistance` when given (numbers or expressions), `showMessages = true` when ticked, `hideOnCompletion = false` when unticked.

## Orbit Slot (Location category)

A set position in a circular orbit, e.g. evenly spaced satellites (slots at 0, 120 and 240 degrees). It's exported the way the Constellations contract pack does it, using only Contract Configurator:

- `Orbit` with `minPeA`/`maxApA` (target altitude ± tolerance), the matching `minPeriod`/`maxPeriod`, and the inclination window. The size is set by orbital period (the altitude is worked out from the body's GM) or by altitude.
- A `SpawnVessel` behaviour spawning a small unowned marker (a stock thermometer part, `vesselType = DroppedPart`) at the slot when the contract is accepted: `ORBIT` with that semi-major axis, `ECC = 0`, the inclination and ascending node, and `MNA` = the position in the orbit. Markers in the same orbit share its period, so they keep their spacing.
- `Rendezvous` with the marker, `distance` = the chord for the position tolerance (5° at 1,586 km ≈ 190 km).
- `DestroyVessel` on `CONTRACT_COMPLETED` (success or failure) removes the markers.

The player can target a slot's marker in the map view to plan the approach. Each slot needs its own marker name.

## Variables: Contract Variable (Contract category), Use Variables and Repeat for Each (Utility category)

A Contract Variable node becomes a `DATA` node (or `DATA_EXPAND` for "One contract each") on the `CONTRACT_TYPE`. Contract Configurator works the value out when it offers the contract; everything else refers to it as `@/name`.

| Value | Exported as |
| --- | --- |
| Preset (body) | An expression from the player's progress, e.g. `OrbitedBodies().Where(cb => cb.HasSurface() && !cb.HaveLandedOn()).Random()`, `ReachedBodies().Where(cb => !cb.IsSun() && !cb.HaveOrbited()).Random()`, `NextUnreachedBodies(1).Random()`, `HomeWorld().Children().Random()` |
| Preset (biome) | `@/body.Biomes().Where(bi => bi.RemainingScience() > 0).Random()`, `@/body.Biomes().Random()` or `MainKSCBiomes().Random()`. A fixed body goes into a hidden helper variable (`<name>_fixedBody`). |
| One of | `[ a, b, c ].Random()` (`.SelectUnique()` with Repeat values set) |
| One contract each | `DATA_EXPAND { type = ...; name = [ a, b, c ] }`: one contract per value, named `CB_<Name>.<value>` |
| Range | `Random(min, max)` (whole numbers for Whole Number) |
| Fixed / Expression | The value, or the expression as typed |

Every `DATA` variable has `requiredValue = true` (the contract isn't offered if there's no value, e.g. no body left to land on) and is `hidden` unless it has requirement text (then it shows as a requirement with that `title`). "Repeat values" sets `uniquenessCheck` (`CONTRACT_ACTIVE` or `CONTRACT_ALL`), and presets and "One of" lists then end in `.SelectUnique()` instead of `.Random()`, as Contract Configurator recommends with a uniqueness check.

- Body variables are listed as "Variable: name" in the Contract Builder's own body dropdowns (objectives, requirements, Contract Settings' target body). The export can't check the body's size, so Orbit Slot needs a fixed body; situations that need an atmosphere or ocean are left for Contract Configurator to check.
- Use Variables, docked onto an objective node, replaces `targetBody` in its parameters with a body variable, and sets `biome` on its `CollectScience`/`ReachState` parameters to a biome variable. This is how stock nodes (Landed, Orbit, Science Experiment, SOI...) use variables. Docked onto a Go To, Fly Through, or landed Spawn Kerbal or Spawn Vessel node, it sets the waypoint's `latitude`/`longitude` (or the Kerbal's or vessel's `lat`/`lon`) to Number variables, e.g. `Random(-1, 5)` for a random spot within a few km of a site. (Fly Through's height above the terrain is worked out at its fixed spot.)
- Repeat for Each, docked onto an objective node, adds a hidden `DATA` list (`<name>List`, `List<CelestialBody>` or `List<Biome>`, `requiredValue = true`) and puts an `ITERATOR { type = CelestialBody/Biome; <name> = @/<name>List }` on the objective's one parameter with a `targetBody` (Bodies) or a biome (Biomes: `CollectScience`/`ReachState`), setting that field to `@<name>` and `disableOnStateChange = true`. Other lists (ScienceSubjects, Kerbals, Vessels, Numbers, Situations: `ScienceSubject`, `Kerbal`, `VesselIdentifier`, `int`, `ExperimentSituations`), a Bodies/Biomes repeat named `targetBody`/`biome` or whose objective already uses `@<name>`, and any repeat docked onto a logic group: just `ITERATOR { type = <type>; <name> = <expression> }` (Bodies/Biomes through the hidden `DATA` list) on the objective's own parameter (inside its vessel group; a Custom Objective's parameter as written), or on the logic group's parameter. A value of the parameter called `<name>` is removed (the ITERATOR sets it). `@<name>` (with any `../`) in the parameter and every parameter inside it is rewritten for its level, `@../<name>` one level in and so on, once vessel groups have been added or taken away for the repeats. Lists from a fixed body use a hidden `<name>Body` helper (for biome lists, from a body variable too, written `[ Mun ].Random()`: the same body, but not a fixed value, so Contract Configurator works the list out each time the contract is offered rather than once at load, before any game, when no biome has science left) (`.Children()`, `.Biomes()`, `.Biomes().Where(bi => bi.RemainingScience() > 0)`); a biome list sets the parameter's `targetBody` to its body if it has none. *Title for each* becomes the parameter's `title`. With *Each copy done by* AnyVessel, a `VesselParameterGroup` around it that has no `define`, no `duration`, no other children and no `vessel` other than the player's vessel is removed (the parameter takes its name and values, so rewards are per copy); otherwise the group stays and one vessel does every copy. With SameVessel and no vessel group (Vessel: Any, which has none), the parameter is put in a new `VesselParameterGroup` titled as the objective; the group takes the parameter's name, rewards, penalties and flags (`optional`, `completeInSequence`, `hidden`, `notes`, `completedMessage`), and the parameter becomes `<name>_each`. Inside a same-vessel logic group nothing is added.
- Any `@/name` in the contract that isn't a variable stops the export.
- Generic title and description. When the title or description uses a variable that's only worked out when the contract is offered, Contract Configurator also needs `genericTitle` / `genericDescription` without it (shown, for example, in Mission Control's list of contracts you can't take yet); without them the contract doesn't load. Contract Settings has optional Generic title / Generic description fields; if they're empty, the export makes them from the title and description, replacing each such `@/name` with the variable's "Wording when unknown" (default "a celestial body", "a biome", "a set amount", "a set value"). "One contract each" variables are fixed per contract, so they stay.

## Counters

Counters are Contract Configurator's persistent data: one value per name, shared by every contract and saved with the game (0 until changed).

- Change Counter → `BEHAVIOUR { type = Expression }` with a `CONTRACT_ACCEPTED`, `PARAMETER_COMPLETED { parameter = ... }`, `CONTRACT_COMPLETED_SUCCESS` or `CONTRACT_COMPLETED_FAILURE` child (from where the node is placed) setting `name = $name + amount` (or `- amount`, or `amount`); an amount that's an expression is put in brackets.
- Requires: Counter → `REQUIREMENT { type = Expression; expression = $name >= value }` (with a generated title).
- Requires: Expression → `REQUIREMENT { type = Expression; expression = ... }` as typed; it can use `@/name` and `$name`.

## Contract Builder nodes (Contract category)

Contract Group sets the contract's `group` and writes the `CONTRACT_GROUP` to `CB_Group_<name>.cfg` (`name`, `displayName`, `minVersion = 2.0.0`, `agent`, and `maxCompletions` / `maxSimultaneous` when set; one `tip` per loading-screen tip; one `disabledContractType` per type turned off, all of KSP's own contract types for *Turn off all stock contracts*). Without one, the contract is in the default `ContractBuilder` group (`CB_ContractGroup.cfg`). The last export using a group sets its display name, agency and limits. Its "Folder in GameData" (`exportFolder`, default `ContractBuilder/Contracts`) is where the contract folders and the group file are written, and Spawn Vessel `craftURL`s are built from it. When it isn't the default, the export warns about an older copy of the contract or group file left in the default folder (nothing is deleted).

Group files are rebuilt on every export from the per-contract parts in the folder (`CB_GroupPart_<group>__<contract>.cbpart`: the contract's `CONTRACT_GROUP` settings, its `cbParentGroup`, and its group variables as `DATA`). Per group: the settings of the newest part (the current export always wins), and the union of every part's `DATA` (by variable name; a conflict warns and the newest wins). *Parent group* nests a group: each outermost group gets one file with its children as nested `CONTRACT_GROUP` nodes (Contract Configurator's own nesting), the children's `tip`s moved to it. A parent no part defines is taken from its existing group file, or written with just `name`/`displayName`/`minVersion`/`agent`. Loops are broken (warning). A nested group's own old `CB_Group_<name>.cfg` is overwritten with a comment so it isn't loaded twice. The in-game reload replaces the outermost group's node (values and child nodes) and removes any now-nested group still loaded on its own.

Contract Variable Type **Other**: `type` = the typed Contract Configurator type (`Name` or `Name<Name>`), Value Expression only. *Must have a value* → `requiredValue` (all types).

Contract Variable Type **Kerbal** (`type = Kerbal`): Preset → `NewKerbal()`, `NewKerbal(<gender>)`, `NewKerbalWithTrait("<trait>")`, or `NewKerbal(<gender>, RandomKerbalName(<gender>), "<trait>")`. Spawn Options' *Kerbal from a variable* on a Spawn Kerbal → `KERBAL { kerbal = @/name ... }` (no `name`/`gender`), and every value in the contract containing the stand-in roster Kerbal's name has it replaced by `@/name`.

Contract Variable Type **Vessel** (`type = Vessel`): Preset → `AllVessels().Where(v => <type> && <situation> && v.CelestialBody() == @/<body> && v.EmptyCrewSpace() >= n && v.FreeDockingPorts() >= n).Random()` (or `.SelectUnique()` with Repeat values); *Any* type = Station, Base, Ship, Lander, Rover, Probe, Relay or Plane; a fixed body goes through a hidden helper `<name>_vesselBody`. In vessel pickers it acts as a Contract Vessel from an earlier contract named `@/name`: groups get `vessel = @/name` (never `define`), and no ValidVessel requirement (the variable's `requiredValue` does that).

Contract Settings rewards (`advanceFunds`, `rewardFunds`, `rewardScience`, `rewardReputation`, `failureFunds`, `failureReputation`): a number as before, or the text typed with bare variable names turned into `@/name`; Change Funds amounts are added as `(expression) + n`. Must use a variable, and only Number/WholeNumber ones.

Contract Variable *Belongs to: Group*: its `DATA` goes into the group (not the contract); inside it, other group variables are `@name`; in the contract every `@/name` of it becomes `@<group>:name`. Group variables can't be Preset or OneContractEach or use Repeat values (they're worked out when KSP loads). *Repeat values* `NotWhileActiveInGroup` / `NeverRepeatInGroup` → `uniquenessCheck = GROUP_ACTIVE` / `GROUP_ALL` (compared with the same variable name in the group's other contracts).

These aren't objectives. They can sit anywhere on the canvas, connected or not.

| Node | Exported as |
|---|---|
| Contract Settings (auto-added, docked to Start) | `description` (else the project's briefing), `rewardFunds/Science/Reputation`, `advanceFunds`, `failureFunds/Reputation`, `maxCompletions` (1, or the repeat limit when repeatable), `maxSimultaneous`, `prestige` (one or two levels), `minExpiry`/`maxExpiry`, `declinable`, `autoAccept`, `deadline`, `cancellable`, `agent` (else the group's: Jebediah Kerman's Junkyard and Spacecraft Parts Co), `targetBody`, `synopsis` and `completedMessage` (overrides), `notes`, `tag`, `sortKey`; *Show steps one at a time* adds `hiddenParameter` to every `Sequence`; *Generated story* writes `subject` (the theme, a STORY_DEF key) and `topic` (the [Topic] text) when there's no description |
| Requires: Tech Researched | `REQUIREMENT` type `TechResearched` (`tech`, `part` or `partModule`/`partModuleType`), or `PartUnlocked` (`part`) for "part purchased", `PartModuleUnlocked` (`partModule`) / `PartModuleTypeUnlocked` (`partModuleType`) for the module checks that need the part purchased too |
| Requires: Contract | `CompleteContract` (`contractType` or `tag`, `minCount`, `maxCount`, `cooldownDuration`) or, for "currently active", `AcceptContract` |
| Requires: Body Milestone | `REQUIREMENT` type `Orbit`, `Landing`, `FlyBy`, ... (`targetBody`, `checkType` MANNED/UNMANNED). FlyBy, ReturnFromFlyBy and ReturnFromSurface can't target Kerbin |
| Requires: Reputation | `REQUIREMENT` type `Reputation` (`minReputation`, `maxReputation`) |
| Requires: Funds | `REQUIREMENT` type `Funds` (`minFunds`, `maxFunds`) |
| Requires: Science | `REQUIREMENT` type `Science` (`minScience`, `maxScience`) |
| Requires: Facility Level | `REQUIREMENT` type `Facility` (`facility`, `minLevel`, `maxLevel`) |
| Requires: Astronauts | `HasAstronaut` (`trait`, `minExperience`/`maxExperience`, `minCount`/`maxCount`) |
| Requires: Expansion | `Expansion` (`MakingHistory`, or `Serenity` for Breaking Ground) |
| Requires: Can Research | `CanResearchTech` (`tech` or `part`) |
| Requires: Career Record | `FirstLaunch`, `ReachSpace`, `AltitudeRecord` (`minAltitude`), `Spacewalk`, `RunwayLanding`, `KSCLanding`, `FirstCrewToSurvive` |
| Requires: Orbital Survey | `PerformOrbitalSurvey` (`targetBody`) |
| Requires: Vessel Exists | `ValidVessel` (`vessel`) |
| Requirement Group | `All`, `Any`, `AtLeast` or `AtMost` (`count`) containing every requirement whose "Part of group" is the group's name. Groups can be nested |

Every requirement node also has a custom text (`title`), "Part of group" and "Check while active" (`checkOnActiveContract`; Default keeps CC's own default). Tech, Contract, Body Milestone, Science, Astronauts, Can Research, Career Record, Orbital Survey, Vessel Exists and All/Any groups also have "Invert" (`invertRequirement`); CC doesn't allow inverting Reputation, Funds, Facility, Expansion or At least/At most groups.

Not exposed on purpose: `trace` and `supportsPreview` (debugging), `weight` and `motivation` (no longer used by CC), `genericTitle`/`genericDescription` (only needed with expressions), `topic`/`subject` (not shown anywhere by CC).

All requirement nodes (and groups) outside a group must be met for the contract to be offered.

## Objective Options (Utility category)

Dock an Objective Options node onto an objective node to set that objective's own `title`, `notes`, `completedMessage`, rewards (`rewardFunds`/`Science`/`Reputation`, merged with any Change Funds payouts) and penalties (`failureFunds`/`Reputation`), and the flags `optional`, `hidden`, `hideChildren`, `disableOnStateChange` ("Once complete") and `completeInSequence`.

Hidden until it's the next step: the step's parameter name is added as `hiddenParameter` to the `Sequence` it's a step of (a warning if it isn't a step of one; ignored on a first step). Contract Settings' *Show steps one at a time* does this for every step but the first of every `Sequence`.

Objective Options can also dock onto a logic group (All Of, Any Of, At Least N, At Most N, None Of): it applies to the group's parameter (with *Same vessel for all*, its `VesselParameterGroup`).

Contract Configurator values (`ccValues`, saved as a `CCVALUES { key = value }` child node, or escaped `ccValuesText` when braces don't match): applied after everything else in `BuildContractType` (after per-step funds). `key` goes on the objective's main parameter (the first, depth first, that isn't `VesselParameterGroup`/`All`/`Any`/`Sequence`/`Not`/`None`/`AtLeast`/`AtMost`), except the shared keys (`title`, `notes`, `completedMessage`, rewards and penalties, `optional`, `hidden`, `hideChildren`, `disableOnStateChange`, `completeInSequence`), which go on the outer parameter; `Type.key` goes on the first parameter of that type inside it. The first line for a (parameter, key) removes the node's values for that key; an empty value leaves it removed; more lines add values. `name`/`type` are errors; blocks are errors.

Must NOT be true: the objective's parameter becomes a `Not` whose child holds the objective's own values and children (the outer parameter keeps its name, title, rewards and flags, so arrows and actions still refer to it; its title becomes "Not: ..." unless Objective Options sets one). For a vessel objective the conditions inside its `VesselParameterGroup` are wrapped instead (in `All` if there are several). Not offered for timers and limits.

Options for some kinds of objective only, applied to the first parameter of that type in the objective (a warning if there's none):

| Option | Parameter | Sets |
|---|---|---|
| Hide the vessel line | `VesselParameterGroup` | `hideVesselName = true` |
| Timer texts | `Duration` (Time Since Node / Time Since Accepted) | `preWaitText`, `waitingText`, `completionText` |

Per-objective funds must be positive in Contract Configurator, so a Change Funds node that *removes* funds after an objective is left out with a warning.

## Contract Builder objective nodes (stock categories)

These sit in the stock Vessel, Kerbal, Location, Resources and Utility categories, but only in the Contract Builder. Vessel objectives use the stock vessel picker, like the stock nodes.

Collect Science replaces the stock Science Experiment node, and Flight Conditions the stock Reach Altitude and Test Velocity nodes, in the sidebar (`NodeSupport.IsSupersededInSidebar`). The stock nodes stay in the editor's node list (a placed node looks up its definition there when a project loads), so older projects and the example templates still open and export as described above.

| Node | Exported as |
|---|---|
| Collect Science | `CollectScience` with only what is set: `experiment`, `targetBody`, `biome` (a fixed biome needs a fixed body; a biome variable doesn't), `situation` (FlyingLow/High become InSpaceLow/High on airless bodies), `location` (Surface/Space; an error if the situation contradicts it), `recoveryMethod` (Recover, Transmit, RecoverOrTransmit, Ideal; none for CollectOnly) |
| Flight Conditions | `ReachState` with only what is set: `targetBody`, `situation`, `minAltitude`/`maxAltitude` (or `minTerrainAltitude`/`maxTerrainAltitude`), `minSpeed`/`maxSpeed` with `speedMode` (SURFACE/ORBIT), `minRateOfClimb`/`maxRateOfClimb`, `minAcceleration`/`maxAcceleration` (g), `minDeltaVeeActual`/`maxDeltaVeeActual` (or the `Vacuum` pair). Nothing set is an error. *Fail the contract if not met*: `failWhenUnmet = true` and `disableOnStateChange = false`; only on a node with no arrows (as a step it would be checked, and fail, from acceptance) |
| Reach Orbit | `Orbit` with only the limits that are set (`minApA`/`maxApA`, `minPeA`/`maxPeA`, `minAltitude`/`maxAltitude`, inclination, eccentricity, argument of periapsis, `minPeriod`/`maxPeriod`; `situation`). With no limits set: `ReachState` with `situation = ORBITING` (or SUB_ORBITAL/ESCAPING) |
| Part Test | `PartTest` (`part`, `targetBody`, `notes`); CC adds the "Run Test" handler |
| Vessel Has Antenna | `HasAntenna` (`antennaType`, `minAntennaPower`, `maxAntennaPower`) |
| Vessel Crew Capacity | `HasCrewCapacity` (`minCapacity`, `maxCapacity`) |
| Vessel Has Astronauts | `HasCrew` (`trait`, `minExperience`/`maxExperience`, `minCrew`/`maxCrew`; at least 0 and at most 0 = no crew), plus `excludeKerbal` per Kerbal that doesn't count. With a maximum, Contract Configurator counts only crew (not tourists or Kerbals being rescued); with only a minimum it counts everyone aboard. With specific Kerbals aboard: `kerbal` per name (+ `excludeKerbal`) only, since CC can't combine `kerbal` with the others (warning if they were set) |
| Astronauts Hired | `HasAstronaut` (`trait`, `minExperience`/`maxExperience`, `minCount`/`maxCount`); not about a vessel |
| Vessel Has Resource | `HasResource` or `HasResourceCapacity` with a `RESOURCE` (`resource`, `minQuantity`, `maxQuantity`) |
| Resource Use Rate | `ResourceConsumption` (`resource`, `minRate`, `maxRate`) |
| Vessel Has Parts | `PartValidation` (`part`, `partModule`, `partModuleType`, `category` or `manufacturer`; `minCount`, `maxCount`) |
| Vessel Type | `VesselIsType` (`vesselType`) |
| No Staging | `NoStaging` (`failContract`) |
| New Vessel | `NewVessel` |
| Reach Space | `ReachSpace` |
| Return Home | `ReturnHome` |
| Vessel Destroyed | `VesselDestroyed` (`mustImpactTerrain`) |
| Not That Vessel | `IsNotVessel` (`vessel`) |
| Docking | `Docking` (`vessel` for the vessel that isn't the group's own; both `vessel`s when neither is tracked). A Contract Vessel *Identified by Docking* with this objective picked adds `defineDockedVessel = <name>` |
| Orbital Survey | `PerformOrbitalSurvey` (`targetBody`) |
| Destroy Target | `TargetDestroyed` (`vessel`, a vessel the contract spawns) |
| Countdown | `Timer` (`duration`, `timerType`, `failContract = true`) - leave unconnected. Always fails the contract: a Timer with `failContract = false` can't be completed once it expires, so the contract couldn't be either. Older projects with the option off export with a warning. |
| Mission Clock | `MissionTimer` (`startCriteria` CONTRACT_ACCEPTANCE, NEXT_LAUNCH or PARAMETER_COMPLETION with `startParameter`; `endCriteria` CONTRACT_COMPLETION or PARAMETER_COMPLETION with `endParameter`). The picked objective's parameter is looked up after the whole contract is built - leave unconnected |
| Carry Passengers | `BEHAVIOUR SpawnPassengers` + `PARAMETER HasPassengers`. Tourists with no trait or names: `count` (a number or an expression). Names: `passengerName` per name, `experienceTrait`. Other types or a trait: a `kerbal = NewKerbal()` / `NewKerbalWithTrait("trait")` per passenger (Contract Configurator makes passengers it generates from `count` tourists). A variable: `kerbal = @/name`. Then `kerbalType`, `removePassengers`. HasPassengers: `index` and `count` (the passengers' position in Contract Configurator's list of spawned Kerbals; the SpawnPassengers come first among the behaviours so nothing else is before them), or `kerbal = @/name` |
| Recover Passengers | `PARAMETER RecoverKerbal` with the picked Carry Passengers node's `index` and `count`, or `kerbal = @/name` |
| Reach Generated Orbit | `RANDOM_ORBIT` in a shared `BEHAVIOUR OrbitGenerator` (`type`, `targetBody`, factors, `eccentricity`, `deviationWindow`), or `FIXED_ORBIT` (`targetBody`, `ORBIT = <expression>`) for orbit type EXPRESSION, + `PARAMETER ReachSpecificOrbit` (`index`, `deviationWindow`). Factors and deviation are numbers or expressions; Use Variables' body sets the orbit's `targetBody` too |

## Contract Builder effect nodes (stock categories)

Effects are placed like stock action nodes. Where they sit decides when they happen: docked to Start = `CONTRACT_ACCEPTED`, after an objective = `PARAMETER_COMPLETED` for that objective, on a success or failure End node = `CONTRACT_SUCCESS` / `CONTRACT_FAILED`.

| Node | Exported as |
|---|---|
| Unlock Part | `UnlockPart` (`part`, `unlockTech`) - CC only unlocks at contract completion |
| Unlock Tech | `UnlockTech` (`techID`) - at contract completion |
| Experimental Part | `ExperimentalPart` (`part`, `unlockCriteria`/`unlockParameter` from the node's position, `lockCriteria`) |
| Award Experience | `AwardExperience` (`kerbal` names, or `parameter` = the objective before it; `experience`, `awardImmediately`) |
| Change Kerbal Type | `ChangeKerbalType` (`onState`, `KERBAL_INFO` per kerbal: `kerbalType`, `trait`) |
| Remove Kerbal | `RemoveKerbal` (`kerbal`) - when the contract ends |
| Destroy Vessel | `DestroyVessel` (`onState`, `vessel`) |
| Change Vessel Ownership | `ChangeVesselOwnership` (`onState`, `vessel`, `owned`) |
| Give Craft File | `CopyCraftFile` (`url`, `craftType`, `onState`) |
| Message Inbox | `Message` (`title`, `message`, `CONDITION`) |
| Play Cut Scene | `RunCutScene` (`onState`, `cutSceneFileURL`) |

## Nodes for other mods: SCANsat and RemoteTech

These nodes have their own SCANsat and RemoteTech sidebar categories (with the mod's own icon), which only appear when the mod is installed (RemoteTech also needs Contract Configurator's RemoteTech add-on, `CC_RemoteTech`, which comes with Contract Configurator). Projects that already use them still open without the mod.

A contract that uses them is exported as `CONTRACT_TYPE:NEEDS[SCANsat]` (or `RemoteTech`, or both), so ModuleManager quietly skips it in games without the mod instead of Contract Configurator reporting a broken contract.

| Node | Category | Contract Configurator |
|---|---|---|
| SCANsat: Scan Coverage | SCANsat | `SCANsatCoverage` (`targetBody`, `scanType`, `coverage` %) |
| Requires: SCANsat Coverage | SCANsat | `SCANsatCoverage` requirement (`targetBody`, `scanType`, `minCoverage`/`maxCoverage` %). Not invertible; CC only checks it when offering |
| Requires: SCANsat Location Scanned | SCANsat | `SCANsatLocationCoverage` (`targetBody`, `scanType`, `latitude`, `longitude`) |
| RemoteTech: Has Antenna | RemoteTech | `HasAntenna`, RemoteTech version (`minCount`/`maxCount`, `antennaType` Dish/Omni, `minRange`/`maxRange` in m from km, `activeVessel` or `targetBody`) |
| RemoteTech: KSC Connection | RemoteTech | `KSCConnectivity` (`hasConnectivity`) |
| RemoteTech: Signal Delay | RemoteTech | `SignalDelay` (`minSignalDelay`/`maxSignalDelay`, seconds) |
| RemoteTech: Connected to Vessel | RemoteTech | `VesselConnectivity` (`vessel`, `hasConnectivity`) |
| RemoteTech: Network Coverage | RemoteTech | `CelestialBodyCoverage` (`targetBody`, `coverage` as a fraction of the %) |
| Requires: RemoteTech Coverage | RemoteTech | `CelestialBodyCoverage` requirement (`minCoverage`/`maxCoverage`). Not invertible |
| Requires: RemoteTech Active Range | RemoteTech | `ActiveVesselRange` (`targetBody`, `range` in m from km) |

Scan types are SCANsat's own names: AltimetryLoRes, AltimetryHiRes, Biome, Anomaly, AnomalyDetail, VisualLoRes, VisualHiRes, ResourceLoRes, ResourceHiRes.

Vessel Has Antenna and RemoteTech: with RemoteTech installed, Contract Configurator replaces its (CommNet) `HasAntenna` with RemoteTech's, which has different fields. So a contract using the stock Vessel Has Antenna node is exported with `NEEDS[!RemoteTech]` (only loaded without RemoteTech), one using RemoteTech: Has Antenna with `NEEDS[RemoteTech]`; a contract can't use both.

## Kerbalism (Kerbalism category)

Kerbalism has no Contract Configurator parameters of its own (its five built-in contracts are coded contracts that check its internal records), so these nodes are exported with stock Contract Configurator parameters, using Kerbalism's numbers. Because the resources, modules and zones only mean something with Kerbalism, a contract using any of them is written as `CONTRACT_TYPE:NEEDS[Kerbalism]`. Detection: any loaded assembly whose name starts with `Kerbalism` (releases load `KerbalismBootstrap` and `Kerbalism1xx`, builds from source `Kerbalism`).

| Node | Exported as |
|---|---|
| Kerbalism: Supplies | One `HasResource` per ticked supply (Food, Water, Oxygen), `minQuantity` = per-kerbal rate x crew x days, from Kerbalism's Default profile rules: Food 0.1312141885 per 10800 s, Water 0.03359375 per 5400 s, Oxygen 0.00172379825 per s; the day length is the game's (6 h with Kerbin time) |
| Kerbalism: Has Facility | `PartValidation` (`partModule` = Greenhouse, Laboratory, Sickbay, Habitat, GravityRing, Harvester, PassiveShield, Emitter, HardDrive, Experiment or ProcessController; `minCount`) |
| Kerbalism: Radiation Zone | Kerbin's inner belt: `Orbit` around Kerbin, `minPeA` 260 km, `maxApA` 380 km, `maxInclination` 10. Outer belt: the same with 1,600-2,400 km. Heliopause: `ReachState` around the Sun with `minAltitude` = 1249 Sun radii |
| Kerbalism: Crewed Stay | `HasCrew` (`minCrew`) + `ReachState` (`targetBody`, `situation` ORBITING or LANDED/SPLASHED, or none for "anywhere"), in a `VesselParameterGroup` with `duration` = the days |

How the radiation zones were worked out, from Kerbalism's `RadiationModel` shapes in its default `Radiation.cfg` (distances in Kerbin radii, positions in Kerbin's magnetic frame):

- Inner belt (`earth` model): on the magnetic equator, from 1.29 to 2.0 radii (176-600 km); at 260-380 km it reaches 22-29 degrees of magnetic latitude. Kerbin's magnetic pole is tilted 9.6 degrees and offset 0.07 radii, so an orbit inclined up to 10 degrees inside 260-380 km stays in the belt all the way round.
- Outer belt: from 3.45 to 6.0 radii (1,470-3,000 km); at 1,600-2,400 km it reaches at least 25 degrees.
- Heliopause (`heliopause` model): a sphere of 1250 Sun radii, about 327 Gm from the Sun's centre.

Planet packs or other Kerbalism radiation configs move these zones. Kerbalism's own "space harvest" and "space analysis" contracts complete on its internal events (the first harvest, the first analysed sample), which Contract Configurator can't see; the Orbital Greenhouse and Orbital Laboratory templates approximate them with the facility on board plus a crewed stay in orbit. Science from Kerbalism experiments works with the ordinary Science Experiment objective: Kerbalism reports completed science to the game the usual way.

## Custom config and Import

- **Custom Objective** (`TestCBCustomParameter`, Utility): the module keeps its config as a child node (`CONFIG { PARAMETER { ... } }`; text whose braces don't match is kept as escaped `configText` and reported). Export copies the one `PARAMETER` (or the config itself, when it's written without one) into the flow like any objective, keeping its `name` if that's unique, otherwise naming it after the node. A vessel other than Any wraps it in a `VesselParameterGroup` as usual.
- **Custom Config** (`ActionCBCustomConfig`, Contract): `PARAMETER` blocks become free objectives (after the others), `BEHAVIOUR` and `REQUIREMENT` blocks are added to the contract's, `DATA`/`DATA_EXPAND` after the variables (their keys count as known variables), and values are set on the `CONTRACT_TYPE` last, replacing any the export wrote (noted in the report). `name`/`type` and other block types are errors.
- `@/targetBody` (Contract Configurator's own) is accepted in texts and expressions without a variable of that name.
- **Import** (`ContractImporter`, Core) writes a `.mission` from a `CONTRACT_TYPE`, using the node cfgs in `GameData/ContractBuilder/Nodes` for each node's module, parameters and icon, and `GameData/ContractBuilder/Import/MissionBase.mission` for the start situation:
  - Contract values → Contract Settings (`maxCompletions` 1 → not repeatable, otherwise repeatable with that limit; `maxSimultaneous` defaults to 4 as in Contract Configurator; `minExpiry`/`maxExpiry`/`deadline` and `cooldownDuration` read as days or durations like `10d`). Other values → Custom Config.
  - `group`: kept as a Contract Group node only for Contract Builder exports (`CB_` names); a pack's group would clash, so it's noted instead.
  - `DATA` with no child nodes → one Contract Variable per key (Expression): CelestialBody, Biome, int/Int32, double/float/Double/Single, string/String, Kerbal or Vessel as that type (long/Int64 too: Other, so texts keep whole numbers), any other `Name` or `Name<Name>` type as Other (`otherType`); `requiredValue` → Must have a value, `uniquenessCheck` → Repeat values, `title` (when not hidden) → Requirement text. `DATA_EXPAND` with one key holding a literal list (`[0, 1, 2]`: numbers, body names or plain text) → a Contract Variable with *One contract each*. Others → Custom Config.
  - `REQUIREMENT` → the Requires node when every key maps (title, `invertRequirement`, `checkOnActiveContract` included); `ValidVessel` → Requires: Vessel Exists; a body milestone without `targetBody` uses the contract's when that's a body name or Body variable. `All`/`Any`/`AtLeast`/`AtMost` whose requirements all map → a Requirement Group (`groupName` from its `name`, made unique) and its requirements with *Part of group*; otherwise the whole requirement → Custom Config.
  - `PARAMETER` → pieces of flow:
    - Leaves: `ReachState` (→ Reach Orbit with only a body and ORBITING/SUB_ORBITAL/ESCAPING, otherwise Flight Conditions; `biome` → ccValues), `Orbit`, `CollectScience`, `HasCrew`, `HasCrewCapacity`, `HasResource`/`HasResourceCapacity` (one RESOURCE), `HasAntenna`, `VesselIsType` (EVA included), `PartValidation` (one of part/partModule/partModuleType/category/manufacturer), `Docking`/`IsNotVessel`/`VesselConnectivity` (one `vessel` → the other vessel picker), `Rendezvous` (stock Distance, from the group's vessel), `KSCConnectivity`, `VesselDestroyed`, `ReachSpace`, `ReturnHome`, `NewVessel`, `Duration` (stock Time Since Node: `startCriteria` CONTRACT_ACCEPTANCE → from Start, PARAMETER_COMPLETION → from the node of `parameter`, none → the previous step; its texts → Objective Options' timer texts). Docking and Rendezvous only inside a vessel group.
    - A setting the node's field can't hold (an expression where it takes a number, a body expression, an unknown trait or situation...) → the field's default, and `key = value` in the docked Objective Options' ccValues. A required body that's an expression → Kerbin in the field, `targetBody` in ccValues.
    - `VesselParameterGroup` with one leaf and no `duration` → that leaf for the group's vessel (the group's title and options are the leaf's; the leaf's own go to ccValues as `Type.key`). Otherwise → All Of (same vessel), the children as branches; `duration` and `dissassociateVesselsOnContractCompletion` → ccValues `VesselParameterGroup.key` on the group's Objective Options.
    - `define`/`vessel`: a plain name → a Contract Vessel (ThisContract if defined anywhere in the contract, else EarlierContract); `vessel = @/v` with a Vessel variable → that variable; `@/t` with a Text variable → a Contract Vessel named `@/t`.
    - `All`/`Any`/`AtLeast`/`AtMost`/`None` → All Of / Any Of / At Least N / At Most N / None Of (same vessel when inside a vessel group), the children as branches. `Sequence` → a chain (wrapped in an All Of when it has a title or options). `Not` around one leaf → the leaf with Must NOT be true.
    - Children with `completeInSequence`: everything up to the last one is one chain (one branch); the rest are branches of their own.
    - `ITERATOR` (one, of type `CelestialBody`, `Biome`, `ScienceSubject`, `Kerbal`, `VesselIdentifier`, `int` or `ExperimentSituations`) → a Repeat for Each node docked onto the parameter's node (Expression list; SameVessel for an objective in a vessel group), with `@../<key>` references inside written `@<key>`. A repeated group stays a group (no one-objective shortcut). If the parameter doesn't become a node of its own (a logic group's node for a group, its own node or a Custom Objective otherwise), the contract is imported again with that `ITERATOR` left in place.
    - `VisitWaypoint` → Visit Waypoint (an integer `index` → that Specify Waypoint node; otherwise `indexExpression`), when the waypoints became Specify Waypoint nodes.
    - Anything else (unknown types, `REQUIREMENT`/`NEEDS` inside, unknown keys) → Custom Objective with the original block, in its place (inside a group, only that child).
  - Layout: the top-level parameters up to the last with `completeInSequence` are the chain from Start; the rest are unconnected objectives, or, when any of them is several nodes, all become branches of an All Of (any vessel). A path that ends on a logic group ends on a Done node (stock Always True, End). Groups lay out left to right, branches stacked.
  - `Expression` behaviours (only `name`/`type`; children CONTRACT_OFFERED, CONTRACT_ACCEPTED, CONTRACT_COMPLETED_SUCCESS or PARAMETER_COMPLETED with one `parameter` of a node; `type` absent or double; each value `[$]name + x`, `[$]name - <number or name>`, or a value not using the name; no comparisons or `?`) → a Change Counter per value docked onto Start / the objective / End, `when` ContractOffered for CONTRACT_OFFERED. A bare stored name in a number expression reads the same as `$name`.
  - Fail rules: the last top-level `PARAMETER` with `completeInSequence = true` (not the first parameter), if it is a `VesselNotDestroyed`/`KerbalDeaths` or an `All` (keys name, type, title, completeInSequence, disableOnStateChange, hideChildren) of only those (nested Alls too) → taken out of the objectives; per rule a Start → Vessel Lost (Fail) (`TestVesselStateCrashed`, the vessel's picker, anyData) or Kerbal Killed (`TestKerbalKilled`, no Kerbal) Fail end, with Objective Options for `title`, `hidden`, `hideChildren` and ccValues `vessel`/`kerbal`/`countMax` (KerbalDeaths). VesselNotDestroyed's `vessel` must be resolvable.
  - `SpawnVessel` (keys `name`, `type`, `deferVesselCreation`; only `VESSEL` blocks, each with at most one `ORBIT` block and no repeated keys; its name not used in expressions; `name` and one of `craftPart`/`craftURL` required) → per VESSEL a stock Spawn Vessel (`ActionCreateVessel`, `playerCreated = True`, no craft, new `persistentId`) docked onto Start, and a Spawn Options with `vesselName`, `singlePart`/`craftFile`, `owner` (`owned` absent or false → NotPlayer), `vesselType`, `flag`, `heading`/`pitch`/`roll`/`height`, and for landed vessels `place`/`offset` (`pqsCity`/`pqsOffset`) or the GROUNDPOINT's `lat`/`lon`/body. An all-numbers `ORBIT` block → the node's orbit; otherwise ccValues `ORBIT.SMA` ... `ORBIT.REF` (written into the orbit block on export) or the `ORBIT` expression, plus `targetBody` (`@/targetBody` when absent). Expressions and other keys → ccValues. `vessel = <name>` in objectives → that node's `persistentId`.
  - `WaypointGenerator`s: every waypoint (all the generators' in order; `count = n` → n nodes) → a Specify Waypoint node, made before the objectives so node order keeps the indexes. Keys: `name`, `targetBody` (a plain name → body, else the body expression; PQS_CITY without one → `@/targetBody`), `altitude`, `icon` (a known icon, else the icon file), `hidden` (true → Never, an expression → Expression), `parameter` (one → AfterObjective, resolved to the node of the parameter of that name after the objectives; unresolved → imported again with the waypoints as config), plus each type's own keys; `nearIndex` (an integer, offset by the waypoints of earlier generators → Near waypoint; an expression only in the first generator). All or nothing: any other key, a repeated key, child nodes, a `count` that isn't 1-20, an expression in a true/false key, or a generator name used in expressions (`@/name`) when there are several generators → all the generators stay in Custom Config, with every `VisitWaypoint`. A generator name used in expressions → Waypoint list name.
  - Behaviours: each `DIALOG_BOX` of a `DialogBox` whose condition is CONTRACT_ACCEPTED, PARAMETER_COMPLETED (of a leaf node) or CONTRACT_SUCCESS → a Dialog Box node docked onto Start, that node or the End node (title, colours as the nearest named colour, position, size, one picture section, up to two TEXT sections); the rest of the behaviour, and other behaviours → Custom Config.
  - The node catalog is read from the stock node cfgs (`SquadExpansion/MakingHistory/Nodes`) and then the Contract Builder's.

## Contract Configurator features without a node

- `Sequence`'s `failWhenCompleteOutOfOrder`: Contract Configurator never lets a step of a `Sequence` complete before the steps ahead of it, so for the Contract Builder's chains it could never trigger.
- Expressions inside numeric fields have no field of their own; Objective Options' Contract Configurator values can set them (e.g. `rewardFunds = @/pay * 2`).
- Waypoints from launch sites (`LAUNCH_SITE`), several random waypoints from one node (`count`), and chained random waypoints.
