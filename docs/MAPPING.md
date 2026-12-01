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
| Action nodes docked onto an objective | Actions fire when that objective is completed (`PARAMETER_COMPLETED`), like actions connected after it |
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
| Everything else, including objectives and the stock "logic" tests (Reach Altitude, Crew Count, Always True, Time Since Node...) | Nothing |

As in the stock editor, nothing docks onto a node that is itself docked. A node docked in the Contract Builder loses its outgoing arrows. The node list's search box is hidden, because it searched every Mission Builder node.

## Tests

Nodes marked dropped or blocked below are hidden in the Contract Builder's sidebar; they can only turn up in a project first made in the Mission Builder.

| Stock test node | Exported as | Notes |
|---|---|---|
| Landed / Splashed / Flying | `ReachState` situation | Any, body, biome, or area (area adds a waypoint + `VisitWaypoint`). Launch site option not yet supported. |
| Orbit (shown as "Specific Orbit") | `Orbit` | Ap/Pe/inclination ranges derived from the accuracy %. Approximate. |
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
| Docking (docked) | `Docking` | |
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
| Funds (add/subtract) | `rewardFunds` on the objective that completes just before it (End node payouts go on the last objective of that path), `advanceFunds` at start, `failureFunds` on failure |
| Spawn Vessel (landed/splashed/orbiting) | `SpawnVessel` behaviour; craft copied into the contract folder |
| Spawn Vessel (player-built) | Nothing - the player builds it |
| Spawn Kerbal (at start) | `SpawnKerbal` behaviour. A stranded Kerbal gets `kerbalType = Unowned`, `owned = false` (like stock rescues: not controllable until picked up, joins the roster once recovered) |
| Mission Score, Score Modifier, Set Camera | dropped with warning |
| Everything else | blocks export |

## Known limitations (v0.1)

- Loops in the graph block export (contracts can't repeat objectives).
- Objective nodes docked onto other nodes block export (unless they are score-only). The Contract Builder's editor doesn't let objectives dock; they only turn up in projects made in the Mission Builder or with an earlier version.
- Failure branches must be a single failure test followed only by action nodes.
- Contract-wide failure conditions (vessel destroyed, Kerbal killed) apply from acceptance,
  even if in the graph they only hang off a later step.
- Orbit tolerance is an approximation of the stock Orbit node's accuracy setting.
- Spawning vessels on a launch pad/runway, and spawning Kerbals part-way through a contract, aren't supported yet.

## Logic groups: All Of, Any Of, At Least N, At Most N (Utility category)

Arrows out of a logic-group node start branches; every branch must lead to the same next node (the join). A branch can be a chain of objectives (exported as a `Sequence`). The join and everything after it continue in order. Groups can be nested inside branches and repeated along the chain, so any mix of "in order" and "any order" sections is possible.

| Node | Contract Configurator | Notes |
|---|---|---|
| All Of | `All` (or the vessel group itself) | Every branch, in any order |
| Any Of | `Any` | One branch is enough |
| At Least N | `AtLeast` with `count` | N branches, in any order. N must be 1 to the number of branches |
| At Most N | `AtMost` with `count` | A limit, not a step: counts as done at once, so the join follows straight away; completing more than N branches fails the contract. 0 = none may happen (like CC's `None`). Always any vessel |

- Same vessel for all (default; All Of, Any Of, At Least N): the group is wrapped in one `VesselParameterGroup` (defining or reusing the player's vessel), so one vessel must complete the branches, e.g. a Grand Tour. Later objectives that pick "your vessel" (a player-built Spawn Vessel) refer to it; objectives on Active Vessel after the group can be done by any vessel. For All Of the vessel group itself is the "all".
- Off: each branch can be completed by any vessel.
- Text in the contract replaces the group's default line.

Elsewhere, several arrows out of a node still mean "one of these paths" (`Any`), without a shared next node.

## Contract vessels (Contract category)

A Contract Vessel node names a vessel the contract tracks (e.g. "CommSat I"). It appears in every vessel picker, stock nodes included, after the vessels the contract spawns. Objectives about it are grouped under that name using Contract Configurator's vessel keys:

- The first vessel group about it gets `define = <name>`; later ones (and failure conditions) get `vessel = <name>`.
- Different from the other contract vessels (default on): the defining group also gets a hidden `IsNotVessel` for each other such contract vessel, so one craft can't count as two of them.
- Identified by an earlier contract: never defined here, always `vessel = <name>`, and a `ValidVessel` requirement is added so the contract is only offered while that vessel exists. Contract Configurator shares vessel names between contracts, so this is how follow-up contracts (resupply, crew rotation...) refer to a station or satellite another contract created.
- All Of / Any Of / At Least N with "Same vessel for all": if the objectives in its branches name exactly one contract vessel (and never your vessel), the group tracks that contract vessel instead of your vessel. That's how one satellite's objectives are kept together in a network: an outer All Of (any vessel) holding one inner All Of (same vessel) per satellite.
- Vessel-to-vessel tests (Distance, Connected to Vessel, Not That Vessel) can point at contract vessels.

## Visit Location (Location category)

Exported as one Contract Configurator `WaypointGenerator` behaviour (shared by all the contract's waypoints) and a `VisitWaypoint` with that waypoint's `index`:

| Location | Waypoint |
|---|---|
| Known place | `PQS_CITY` (`targetBody`, `pqsCity`): the KSC, Island Airfield, anomalies... listed from the game's bodies |
| Near a known place | a hidden `PQS_CITY` plus `RANDOM_WAYPOINT_NEAR` (`nearIndex`, `minDistance`/`maxDistance` from km) |
| Random on a body | `RANDOM_WAYPOINT` (`waterAllowed`, `forceEquatorial`) |

Altitude: on the ground (`altitude = 0`), a height above the terrain, or random (no `altitude`, so Contract Configurator picks one within the atmosphere). "How close" sets `distance` (0 = Contract Configurator's default: 500 m near the ground). "Must be landed there" adds `ReachState` LANDED/SPLASHED in the same vessel group. Random spots are picked when the contract is offered. For a spot picked on the map, use the stock Go To or Fly Through nodes (above).

## Orbit Slot (Location category)

A set position in a circular orbit, e.g. evenly spaced satellites (slots at 0, 120 and 240 degrees). It's exported the way the Constellations contract pack does it, using only Contract Configurator:

- `Orbit` with `minPeA`/`maxApA` (target altitude ± tolerance), the matching `minPeriod`/`maxPeriod`, and the inclination window. The size is set by orbital period (the altitude is worked out from the body's GM) or by altitude.
- A `SpawnVessel` behaviour spawning a small unowned marker (a stock thermometer part, `vesselType = DroppedPart`) at the slot when the contract is accepted: `ORBIT` with that semi-major axis, `ECC = 0`, the inclination and ascending node, and `MNA` = the position in the orbit. Markers in the same orbit share its period, so they keep their spacing.
- `Rendezvous` with the marker, `distance` = the chord for the position tolerance (5° at 1,586 km ≈ 190 km).
- `DestroyVessel` on `CONTRACT_COMPLETED` (success or failure) removes the markers.

The player can target a slot's marker in the map view to plan the approach. Each slot needs its own marker name.

## Variables (Contract category)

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
- Any `@/name` in the contract that isn't a variable stops the export.
- Generic title and description. When the title or description uses a variable that's only worked out when the contract is offered, Contract Configurator also needs `genericTitle` / `genericDescription` without it (shown, for example, in Mission Control's list of contracts you can't take yet); without them the contract doesn't load. Contract Settings has optional Generic title / Generic description fields; if they're empty, the export makes them from the title and description, replacing each such `@/name` with the variable's "Wording when unknown" (default "a celestial body", "a biome", "a set amount", "a set value"). "One contract each" variables are fixed per contract, so they stay.

## Counters

Counters are Contract Configurator's persistent data: one value per name, shared by every contract and saved with the game (0 until changed).

- Change Counter → `BEHAVIOUR { type = Expression }` with a `CONTRACT_ACCEPTED`, `PARAMETER_COMPLETED { parameter = ... }`, `CONTRACT_COMPLETED_SUCCESS` or `CONTRACT_COMPLETED_FAILURE` child (from where the node is placed) setting `name = $name + amount` (or `- amount`, or `amount`).
- Requires: Counter → `REQUIREMENT { type = Expression; expression = $name >= value }` (with a generated title).
- Requires: Expression → `REQUIREMENT { type = Expression; expression = ... }` as typed; it can use `@/name` and `$name`.

## Contract Builder nodes (Contract category)

Contract Group sets the contract's `group` and writes the `CONTRACT_GROUP` to `CB_Group_<name>.cfg` (`name`, `displayName`, `minVersion = 2.0.0`, `agent`, and `maxCompletions` / `maxSimultaneous` when set). Without one, the contract is in the default `ContractBuilder` group (`CB_ContractGroup.cfg`). The last export using a group sets its display name, agency and limits. Its "Folder in GameData" (`exportFolder`, default `ContractBuilder/Contracts`) is where the contract folders and the group file are written, and Spawn Vessel `craftURL`s are built from it. When it isn't the default, the export warns about an older copy of the contract or group file left in the default folder (nothing is deleted).

These aren't objectives. They can sit anywhere on the canvas, connected or not.

| Node | Exported as |
|---|---|
| Contract Settings (auto-added, docked to Start) | `description` (else the project's briefing), `rewardFunds/Science/Reputation`, `advanceFunds`, `failureFunds/Reputation`, `maxCompletions` (1, or the repeat limit when repeatable), `maxSimultaneous`, `prestige` (one or two levels), `minExpiry`/`maxExpiry`, `declinable`, `autoAccept`, `deadline`, `cancellable`, `agent` (else the group's: Jebediah Kerman's Junkyard and Spacecraft Parts Co), `targetBody`, `synopsis` and `completedMessage` (overrides), `notes`, `tag`, `sortKey` |
| Requires: Tech Researched | `REQUIREMENT` type `TechResearched` (`tech`, `part` or `partModule`/`partModuleType`), or `PartUnlocked` (`part`) for "part purchased" |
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

## Objective Options (Contract category)

Dock an Objective Options node onto an objective node to set that objective's own `title`, `notes`, `completedMessage`, rewards (`rewardFunds`/`Science`/`Reputation`, merged with any Change Funds payouts) and penalties (`failureFunds`/`Reputation`), and the flags `optional`, `hidden`, `hideChildren`, `disableOnStateChange` ("Once complete") and `completeInSequence`.

Per-objective funds must be positive in Contract Configurator, so a Change Funds node that *removes* funds after an objective is left out with a warning.

## Contract Builder objective nodes (stock categories)

These sit in the stock Vessel, Kerbal, Location, Resources and Utility categories, but only in the Contract Builder. Vessel objectives use the stock vessel picker, like the stock nodes.

| Node | Exported as |
|---|---|
| Reach Orbit | `Orbit` with only the limits that are set (`minApA`/`maxApA`, `minPeA`/`maxPeA`, `minAltitude`/`maxAltitude`, inclination, eccentricity, argument of periapsis, `minPeriod`/`maxPeriod`; `situation`). With no limits set: `ReachState` with `situation = ORBITING` (or SUB_ORBITAL/ESCAPING) |
| Part Test | `PartTest` (`part`, `targetBody`, `notes`); CC adds the "Run Test" handler |
| Vessel Has Antenna | `HasAntenna` (`antennaType`, `minAntennaPower`, `maxAntennaPower`) |
| Vessel Crew Capacity | `HasCrewCapacity` (`minCapacity`, `maxCapacity`) |
| Vessel Has Astronauts | `HasCrew` (`trait`, `minExperience`/`maxExperience`, `minCrew`/`maxCrew`; at least 0 and at most 0 = no crew). With a maximum, Contract Configurator counts only crew (not tourists or Kerbals being rescued); with only a minimum it counts everyone aboard |
| Vessel Has Resource | `HasResource` or `HasResourceCapacity` with a `RESOURCE` (`resource`, `minQuantity`, `maxQuantity`) |
| Resource Use Rate | `ResourceConsumption` (`resource`, `minRate`, `maxRate`) |
| Vessel Has Parts | `PartValidation` (`part`, `partModule`, `partModuleType`, `category` or `manufacturer`; `minCount`, `maxCount`) |
| Vessel Type | `VesselIsType` (`vesselType`) |
| No Staging | `NoStaging` (`failContract`) |
| New Vessel | `NewVessel` |
| Return Home | `ReturnHome` |
| Vessel Destroyed | `VesselDestroyed` (`mustImpactTerrain`) |
| Not That Vessel | `IsNotVessel` (`vessel`) |
| Orbital Survey | `PerformOrbitalSurvey` (`targetBody`) |
| Destroy Target | `TargetDestroyed` (`vessel`, a vessel the contract spawns) |
| Countdown | `Timer` (`duration`, `timerType`, `failContract = true`) - leave unconnected. Always fails the contract: a Timer with `failContract = false` can't be completed once it expires, so the contract couldn't be either. Older projects with the option off export with a warning. |
| Mission Clock | `MissionTimer` (`startCriteria`, `endCriteria`) - leave unconnected |
| Carry Passengers | `BEHAVIOUR SpawnPassengers` (`count`, `kerbalType`, `experienceTrait`, `passengerName`, `removePassengers`) + `PARAMETER HasPassengers` (`index`, `count`) |
| Reach Generated Orbit | `RANDOM_ORBIT` in a shared `BEHAVIOUR OrbitGenerator` (`type`, `targetBody`, factors, `eccentricity`, `deviationWindow`) + `PARAMETER ReachSpecificOrbit` (`index`) |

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

## Contract Configurator features without a node

- `Not` parameter (and `None`, beyond At Most N with 0): the graph already gives failure branches for "must not happen".
- Expressions inside numeric fields (e.g. a reward worked out from a variable); variables are used in texts, body and biome fields only. Kerbal variables and vessel variables aren't offered.
- Waypoints from launch sites (`LAUNCH_SITE`), several random waypoints from one node (`count`), and chained random waypoints.
