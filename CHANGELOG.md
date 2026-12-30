# Changelog

## 1.0.1

### Fixes

- The Contract Builder button on the main menu is now greyed out and can't be clicked while a main menu window (e.g. Start New or Load Game) is open, like the other buttons.

## 1.0.0

### New Features

- Import Contract (button between Validation Report and Export Contract): turns a Contract Configurator contract (any loaded contract type, from your exports or installed packs, or one in a .cfg file) into a new project. Contract settings, Contract Variables (DATA), requirements, the common objectives (Reach Orbit, Flight Conditions, Collect Science, crew, resources, antenna, vessel type, Reach Space, Return Home, New Vessel), their vessels and their options become nodes; everything else is kept as Custom Objective / Custom Config nodes. A summary lists what went where.
- Settings that only matter for some choices are hidden until they do, and appear as soon as a choice makes them matter (values in hidden fields are kept). Visit Location (Known place, Celestial body, Near vessel, distances, number of waypoints, altitude, water, equator and Show after objective follow Location, Altitude, Each one near the last and Show the waypoint), Contract Variable (the preset settings for its type; values, range or expression for its kind of value), Dialog Box (the settings for the picture chosen), Repeat for Each (the list's settings), Orbit Slot (period or altitude), Reach Generated Orbit (the fields its orbit type uses), Carry Passengers (number, trait and names hidden while the Kerbals come from a variable), Mission Clock (start/stop objective), Requires: Contract (counts and wait only for Completed), Requires: Career Record (altitude only for the altitude record), Requirement Group (count or invert), Contract Vessel (docking objective), Contract Settings (repeat limit only when repeatable) and RemoteTech: Has Antenna (body only when the range must reach one). Docked nodes show the settings for the node they're docked onto, updated as soon as they're docked or undocked: Objective Options (timer fields on timers, Hide the vessel line on vessel objectives, Hidden until it's the next step on later steps, Must NOT be true and Docked actions happen when it on objectives) and Use Variables (latitude/longitude on Go To, Fly Through and spawn nodes; body/biome on objectives) and Repeat for Each (Each copy done by only on objectives). Spawn Options shows the settings for the kind of spawn node picked, and Offset once a known place is picked. A docked-node field that's set stays visible so it can be cleared.
- "Copy Text" buttons on the Validation Report and on the export result, to copy the whole report (errors, warnings and notes) to the clipboard.
- Four new example templates showing the newer nodes: Kerbin Moons Tour (Repeat for Each over a list variable), Minmus Prospecting Survey (waypoints, At Least N, Countdown, Mission Clock), Orbital Salvage (Spawn Options, Docking, Change Vessel Ownership, Destroy Target, Experimental Part) and KSC Air Race (a course of gates, None Of, No Staging, Flight Conditions, Any Of).
- Group variables: a Contract Variable can belong to the contract's group (Belongs to: Group). It's written into the group file and shared by every contract of the group (`@<group>:name` in the contract).
- Kerbal variables: a new made-up Kerbal (gender, trait) each time the contract is offered. Spawn Options' *Kerbal from a variable* spawns it instead of the Spawn Kerbal's picked Kerbal, and every mention of that stand-in (Kerbal Recovery, texts...) uses the variable: repeatable rescue contracts.
- Nested groups: Contract Group has a Parent group. Child groups are written inside their outermost group's file, and the parent's limits cover them. Group files are now rebuilt from per-contract working files (`CB_GroupPart_*.cbpart`, ignored by KSP), so settings, group variables and child groups from every contract are kept; a child group's old file is emptied.
- New Astronauts Hired objective (Kerbal): the Astronaut Complex has Kerbals of a trait and experience level (for hire or training contracts).
- New Collect Science objective (Resources and Science): experiment, body and biome dropdowns filled from your game (modded experiments, planets and biomes included; the biome list follows the body; Breaking Ground's surface features are listed after the other experiments), situation, surface or space, and whether the data must be recovered, transmitted, either, or the ideal way.
- New Custom Config node (Contract): BEHAVIOUR, REQUIREMENT, DATA, DATA_EXPAND and PARAMETER blocks and contract values typed in, added to the contract unchanged.
- New Custom Objective node (Utility): one Contract Configurator PARAMETER typed in, exported unchanged at its place in the flow.
- New Dialog Box action (Utility): title and colours, position and size, a picture beside the text (an animated instructor, a Kerbal's portrait by name, a crew member of the vessel in flight, a made-up Kerbal, or an image from GameData), and more text below. Line breaks are kept.
- New Docking objective (Vessel): pick the two vessels, not docking ports, so it works with Contract Vessels. The stock Part Docking / Undocking node is no longer offered in the sidebar (its part pickers need a craft); projects that use it still export.
- New Flight Conditions objective (Vessel): body, situation, altitude (sea level or terrain), speed, rate of climb, acceleration (g) and delta-v, all optional and checked together.
- New None Of logic group (Utility): a rule; completing any of its branches fails the contract.
- New Reach Space objective (Location): the vessel gets above the atmosphere.
- New Recover Passengers objective (Kerbal): a Carry Passengers node's passengers are recovered at home (e.g. at the end of a tour).
- New Repeat for Each node (Utility): docked onto an objective, repeats it for each body or biome in a list: typed in, the moons of a body, every planet, bodies from the player's progress, the biomes of a body (all, or with science left), the KSC's biomes, or an expression. Each copy by any vessel, or all by one vessel; *Title for each* names each copy (e.g. `Orbit @moon`). Exported as Contract Configurator's ITERATOR.
- New Spawn Options node (Contract): picks a Spawn Vessel or Spawn Kerbal and adds what the stock nodes can't: a vessel the player doesn't own (derelicts, wrecks), vessel type, a single part instead of a craft, a flag, extra crew with random names, spawning at a known place (with an offset), height above the ground, heading, pitch and roll, and a vessel name. With a single part, the Spawn Vessel node needs no craft.
- New Visit Waypoint objective (Location) and Specify Waypoint node (Location): a waypoint made once (a latitude and longitude, a known place with an offset, a random spot, or a random spot near another waypoint; shown always, after an objective, never or while an expression says so), that several objectives can visit, other waypoints can be near, or that only marks a spot.
- Vessel variables: one of the player's existing vessels (type, situation, body, empty seats, free docking ports), picked when the contract is offered. Vessel pickers list them as "Variable: name".

### Enhancements

- Carry Passengers: passenger types Applicant and Unowned; "Kerbals from a variable" (a Kerbal variable, or a list of Kerbals in Custom Config DATA, e.g. `@/tourists`) as the passengers; the number of tourists can be an expression (e.g. `@/touristCount`).
- Change Counter: new "When" option, ContractOffered, changes the counter every time the contract is offered.
- Change Counter: the amount can be an expression (e.g. `@/touristCount`), not just a number.
- Contract Group: loading-screen tips, "Turn off all stock contracts", and "Also turn off" for other contract types, while the group is installed.
- Contract Settings rewards accept any Contract Configurator expression, such as `Random(1, 5)` or `@/station.CrewCount() * 10000` (only a lone word that isn't a variable, or a variable that isn't a number used as the amount itself, is an error).
- Contract Settings rewards and penalties take a number, a Number variable's name, or an expression (e.g. `payment * 2`).
- Contract Settings: "Generated story" theme and topic, for the story KSP writes (like stock contracts) when a contract has no description.
- Contract Settings: "Show steps one at a time" hides every step of a chain until it's next.
- Contract Settings: new "Contract name", the contract type's name (exported as CB_name) instead of one made from the project's title.
- Contract Variable: new type Other, for any Contract Configurator type (lists such as List<CelestialBody>, ScienceSubject, Duration, bool...) from an expression, and "Must have a value", to offer the contract even when the variable has none (e.g. an empty list).
- Contract Vessel: "Identified by Docking" makes it the vessel two vessels make when they dock in a chosen Docking objective, so later objectives can be about the docked vessel.
- Destroy Vessel and Change Vessel Ownership can be about a Contract Vessel or a Vessel variable's vessel, not only one spawned by a Spawn Vessel node.
- Destroy Vessel, Change Vessel Ownership, Change Kerbal Type and Give Craft File: new "Whenever the contract ends" option, for actions that happen however the contract ends (completed, failed, cancelled or expired), e.g. removing marker vessels.
- Export error when a Contract Vessel is only ever the other vessel of a two-vessel test (Docking, Test Distance, Connected to Vessel): no objective identifies it, so the test could never be completed.
- Export warns when `@/targetBody` is used but Contract Settings has no Target body (Contract Configurator then treats it as nothing, so a number worked out from it is 0).
- Expressions in Custom Config can use a behaviour's results by its name (e.g. `@/SpawnKerbal.Kerbals()`) without an export error.
- Fail branches can start with any objective, not just Kerbal Killed, Vessel Lost or a time test: "Start, Landed Vessel (Kerbin), Fail" fails the contract if the vessel lands on Kerbin.
- Fail branches can watch a vessel that any objective identifies (e.g. the aircraft the first objective is flown with), not only one identified before the branch.
- Fail branches: Objective Options docked onto the failure test give it its own text, hide it, or set Contract Configurator values (e.g. `vessel = @/craft` on Kerbal Killed, so only that vessel's crew count).
- Flight Conditions: "Fail the contract if not met" makes an unconnected Flight Conditions node a rule for the whole contract (e.g. never faster than 300 m/s).
- Flight Conditions: new "Speed relative to" choice, Automatic (Contract Configurator's own default: surface speed while landed, splashed or flying, orbital otherwise). Imported ReachStates without a speedMode use it; before, they were exported with surface speed.
- Import turns much more of a contract pack's contracts into nodes: vessel groups with several objectives (All Of, same vessel), All / Any / AtLeast / AtMost / None (logic groups), Sequence and completeInSequence (chains), Not (Must NOT be true), PartValidation, Docking, Rendezvous, VesselDestroyed, IsNotVessel, Duration (Time Since Node), RemoteTech connectivity, nested requirements (Requirement Group), ValidVessel, DATA_EXPAND lists, more DATA types, vessels named by a variable, and dialog boxes (Dialog Box nodes docked where they show). Settings a node has no field for, such as expressions, go into Objective Options' new Contract Configurator values instead of keeping the whole objective as config. Only the objective a node can't hold becomes a Custom Objective, not the whole group around it.
- Import: DestroyVessel, ChangeVesselOwnership, ChangeKerbalType, RemoveKerbal, AwardExperience, ExperimentalPart and Message behaviours become their action nodes, docked where they happen (Start, the objectives they wait for, or End). Ones a node can't hold exactly (expressions where a node takes a number, failure triggers...) stay as config.
- Import: Expression behaviours that add to, take from or set numbers kept between contracts (e.g. Tourism's TouristCount) become Change Counter nodes.
- Import: HasPassengers and the contract's SpawnPassengers become a Carry Passengers node, and a RecoverKerbal for the passengers a Recover Passengers node (Tourism, Tourism Expanded, Field Research's Scientist, Bases and Stations' Payload Specialist). Like generated orbits, they're linked, so if the HasPassengers can't become a node they all stay as config.
- Import: ITERATOR (Contract Configurator's repeat) becomes a Repeat for Each node docked onto its objective or group (Tourism's moon tours, Field Research's and RAD's science subjects, GAP's passengers, Constellations' relays...), with references to the item from objectives further in written `@name`. A setting that's just the item, when nothing else uses the item (e.g. GrandTour's `targetBody = @targetLanding`), names the repeat instead, so the repeat sets it. A repeated parameter that can't become a node of its own keeps its ITERATOR as config.
- Import: ReachSpecificOrbit objectives and their OrbitGenerator orbits become Reach Generated Orbit nodes (a RANDOM_ORBIT's type and settings, or a FIXED_ORBIT's orbit expression). They're linked by number, so if one of them can't become a node, all of them stay as config.
- Import: SpawnVessel vessels become Spawn Vessel nodes with Spawn Options (pack parts and craft files, names, orbits and bodies from expressions), and objectives about them pick those nodes.
- Import: WaypointGenerator waypoints become Specify Waypoint nodes and VisitWaypoint objectives Visit Waypoint nodes, keeping each waypoint's number, its expressions and pack icons, and showing waypoints after the objectives they wait for.
- Import: a chain's last "safely" step of VesselNotDestroyed and KerbalDeaths becomes failure branches from Start (Vessel Lost, Kerbal Killed), with their texts and settings.
- Import: a contract from the game's list gets its DATA_EXPAND back from its .cfg file (Contract Configurator takes it out when it loads the contract); body milestone requirements and objectives without a body use the contract's target body when that's a Body variable made from an expression; the dialog animation true_thumbUp is read as thumbs up.
- Import: a vessel group's `defineList` (e.g. CleverSat's and Constellations' satellite lists) goes into Objective Options' Contract Configurator values, so the group becomes nodes instead of staying as config.
- Import: every DATA becomes a Contract Variable: types without one of their own (lists, ScienceSubject, Duration...) as type Other, and `requiredValue = false` as "Must have a value" off.
- Import: the contract keeps its name, a requirement on the contract itself refers to its export, a target body that's an expression (e.g. HomeWorld()) becomes a Body variable, Kerbal DATA with a uniqueness check becomes a Kerbal variable, and several objectives before the first one with completeInSequence start the chain as an All Of (any order).
- Import: values a contract takes from its pack's contract group (`@Group:name`) are copied into the project as the contract's own variables, with everything they depend on, so the export loads without the pack's group (before, most Tourism, RAD, Unmanned Contracts and Bases and Stations contracts failed to load after export). The group's agent is used when the contract has none.
- Inside a same-vessel logic group, Docking and Distance with the vessel set to Any use the group's vessel.
- Kerbal variables with Value: Expression can use Repeat values (only a made-up Kerbal from a preset can't).
- Mission Clock can start or stop when a chosen objective is completed.
- Node bodies show vessel names for Docking's "Docks with", Not That Vessel's "Must not be" and Destroy Target, instead of a number.
- Node pickers (Spawn Options' spawn node, Contract Vessel's docking objective, Mission Clock's start/stop objectives, Visit Location's 'Show after') show the picked node's title on the node instead of its id.
- Objective Options and Use Variables are now in the Utility category, with Repeat for Each and the other nodes you dock onto something.
- Objective Options can be docked onto logic groups (All Of, Any Of...) to set the group's text, rewards and options.
- Objective Options: "Docked actions happen when it" can be set to Fails, so docked actions happen if the objective fails (e.g. "Out of time!" on a Countdown, or a message when an optional objective is missed).
- Objective Options: "Must NOT be true" turns an objective around (e.g. not landed), and "Hidden until it's the next step" hides a step of a chain until it's next.
- Objective Options: new "Contract Configurator values (advanced)" box, `key = value` lines set straight on the exported parameter (e.g. `minPeA = @/targetBody.AtmosphereAltitude() + 5000`, `VesselParameterGroup.duration = 2d`).
- Objective Options: new "Hide the vessel line", and texts for Time Since Node / Time Since Accepted timers.
- Objective Options: new "Timer: duration" for Time Since Node and Time Since Accepted, typed in: a plain number is seconds, or whole numbers with units (10d, 1y, 1d 6h, 2h 30m). Days and years follow the game's calendar (Kerbin or Earth time), where the node's own time is a fixed number of seconds. Import fills it in when a Duration is in days or years.
- Reach Generated Orbit: new orbit type EXPRESSION, an orbit worked out from an expression (e.g. `@/relay.Orbit()` or `CreateOrbit(...)`). The spreads, eccentricity and allowed deviation take an expression as well as a number (e.g. `Prestige() == Trivial ? 10 : 5`).
- Repeat for Each: new lists ScienceSubjects, Kerbals, Vessels, Numbers and Situations (experiment situations), from an expression, with the objective's settings using the item as `@name`; it docks onto logic groups too, repeating the whole group, and `@name` works in the objectives inside (the export writes the `@../name` Contract Configurator needs at each level). Named after one of the objective's own settings (e.g. `kerbal`), it sets that setting for each copy. Several repeats can share a name (each copy's item only exists in its own objective); their hidden lists are numbered.
- Repeat values: NotWhileActiveInGroup and NeverRepeatInGroup, so contracts of a group don't pick the same value (a variable of the same name) at once, or ever.
- Requires: Tech Researched: new PartModulePurchased and PartModuleTypePurchased checks (a part with the module, or of the type, researched and purchased).
- Spawn Options moved to the Spawnable category.
- Spawn Options: new "Craft file from another mod" (a .craft in GameData, referenced rather than copied), "Contract Configurator values (advanced)" for anything the nodes can't hold (e.g. an orbit worked out from an expression), and vessel types DroppedPart and Unknown.
- Specific Orbit now exports the exact orbit drawn, like stock satellite contracts: it's shown in the player's map view and must be matched within 100 − accuracy % (it used to become approximate Ap/Pe/inclination ranges). Use Reach Orbit for loose limits.
- Texts can use @/targetBody (the contract's target body) without a variable of that name.
- The Contract End section of a node's settings opens expanded when End node is ticked.
- The End node checkbox and the Contract End section are no longer offered on nodes that can't end a contract (docked nodes, setup, requirement, variable and logic-group nodes, Mission Clock, Countdown, Flight Conditions rules). Older projects with it ticked there get an export error and can untick it.
- The example templates with science objectives (Biome Field Report, Kerbin Beach Biome Study, Mun Site Survey, Mun Surface Science, Mun Rescue Expedition) now use Collect Science. Biome Field Report sets the biome variable on Collect Science directly, so it no longer needs Use Variables.
- The stock Science Experiment, Reach Altitude and Test Velocity nodes are no longer offered in the sidebar (Collect Science and Flight Conditions do more). Projects and templates that use them still open and export.
- Vessel Has Astronauts: "Specific Kerbals aboard" and "Kerbals that don't count" (names separated by commas).
- Vessel Type: new EVA type (a Kerbal on EVA).
- Visit Location: Near a vessel (random spots near a Contract Vessel or spawned vessel), several waypoints from one node, "Each one near the last" for routes, comma-separated names, and "Show the waypoint" Always, after an objective, or never (hidden).
- Visit Location: new "Show entering/leaving messages" option.

### Fixes

- A Contract Vessel that a SpawnVessel in Custom Config spawns (e.g. in an imported contract) no longer gets a "must already exist" requirement, which kept the contract from ever being offered.
- A Reach Orbit with no limits of its own but one set in Objective Options' Contract Configurator values (e.g. `maxInclination = 5` or an expression) is exported as an Orbit parameter, not a ReachState.
- A contract setting used as `@/name` (e.g. an objective's reward of `@/advanceFunds`) is no longer reported as a missing Contract Variable.
- A docked node dragged straight from one node onto another stayed listed on the first, so deleting the first undocked it from the second (a stock editor bug). Projects saved with such a stale entry are cleaned up when opened.
- A same-vessel logic group inside another one for the same vessel made a vessel group of its own, and the inner group, not the outer one, identified (defined) the vessel. It's now part of the outer group, which defines the vessel.
- A title, description or other text that starts with a variable (e.g. "@/stranded is stuck in orbit.") made Contract Configurator refuse the contract. Such texts are now exported in quotes.
- Actions on a Fail branch now happen only when that failure happens (e.g. a "Jeb died" message no longer also shows when time runs out), and Change Funds there becomes that failure's own penalty.
- Carry Passengers: a passenger type other than Tourist, or a trait without names, now works. Contract Configurator makes passengers it generates from a number tourists with a random trait, so each passenger is now its own new Kerbal of that type and trait.
- Carry Passengers: a number of passengers higher than the names given, or several Carry Passengers nodes with more than one passenger, no longer leave HasPassengers waiting for passengers that don't exist. Contract Configurator creates one passenger per name, and finds each node's passengers by their position among all the Kerbals the contract spawns, which the export now works out.
- Destroy Vessel and Change Vessel Ownership show the vessel's name on the node instead of a number.
- Export: a Contract Settings target body that's a Body variable always holding the same body (a body's name, `HomeWorld()` or `Sun()`) is written out directly. Contract Configurator reads targetBody before the contract's DATA, so a Spawn Kerbal at the KSC failed to load with `@/variable`.
- Export: a description (or title) that's an expression using variables, e.g. `"Add " + @/ordinal + " relay"`, no longer gets a generic description made by swapping its variables for wording, which broke the expression and stopped the contract loading (Constellations' LowTechRelay). The export report says to set one in Contract Settings if Contract Configurator asks for it.
- Export: a waypoint name or text that is a whole expression (with a comparison, `? :` or `&&`/`||`, e.g. `@/n >= 2 ? @/a2 : "N/A"`) is no longer put in quotes.
- Import: Contract Vessels are no longer Distinct, so the export no longer adds hidden "not that vessel" checks between a pack contract's vessels that the original didn't have.
- Import: a Duration that counts from the step before it becomes a Time Since Node linked to that step (an empty link was an error in the editor).
- Import: a Duration that restarts when something before it stops being true is kept as config (Time Since Node can't restart); an `Any`/`AtLeast`/`AtMost` with `completeInSequence` inside is kept as config; several vessel groups without `define` become Contract Vessels of their own instead of all being "your vessel" (an Any between two tours could only be done with the first one).
- Import: a deadline or expiry that's an expression is kept (in Custom Config) instead of being dropped; a contract without a description no longer gets "Imported from the contract..." as one (it keeps its generated story).
- Import: a logic group with only one branch gets a second, empty one (an Always True node), so the export can tell where its branches rejoin; All/Any of a single objective with no text or options of its own becomes just that objective; the values Contract Configurator adds to a parameter with an ITERATOR are no longer exported twice.
- Import: a parameter setting given more than once (a list) is only mapped where the node takes a list; ReachState with LANDED and SPLASHED becomes the new Flight Conditions situation *Landed or splashed*.
- Import: line breaks in a contract's texts (`\n` in the pack's .cfg) are kept as `\n` instead of becoming spaces.
- Import: steps of a chain that Contract Configurator keeps checking in the original (most vessel objectives) get Keep Updating, so e.g. "be at the landing site" must still be true when "landed" completes, as in the original.
- Import: the `targetBody = @/targetBody` that Contract Configurator adds to every parameter, requirement and behaviour of a loaded contract no longer stops them becoming nodes.
- Import: when a dialog box waits for the last objective on the path, the path ends on a Done node, so the box still shows when that objective is completed (not only when the whole contract is).
- Import: whole numbers of type long (e.g. Constellations' rounded apoapsis) keep their type instead of becoming Number variables, which showed decimals in texts.
- Node pickers on the Contract Builder's own nodes say "None" when nothing is picked, instead of the stock "Node Missing" (e.g. an imported Visit Waypoint that uses a typed waypoint number).
- Number fields saved in a project keep their value exactly (Has Antenna's 2.5E+10 had become 24999999488, and 0.1 became 0.100000001490116); a project needs saving again for it to apply.
- Texts that are one expression, such as `title = @kerbal.First()`, are no longer put in quotes on export.
- The example templates had setup, requirement and docked nodes (Contract Settings, Contract Variable...) marked as End nodes, which blocked exporting them. Collect Science reads a biome, body or experiment saved as "Any" as Any.
- The validation report no longer fails requirement, setup and variable nodes, docked nodes (Objective Options, actions docked onto objectives) and unconnected objectives for having "No out connector and node is not an End node": they don't need End node ticked.
- Unlock Part and Unlock Tech on a failure path are now left out with a warning (they could only ever happen on success).
- Use Variables' body on Reach Generated Orbit now changes the body the orbit is generated around; before, it only changed the objective's own body, which Contract Configurator ignores.
- Vessel Lost (Fail) exports `VesselNotDestroyed` naming its vessel, instead of putting it inside a vessel group (Contract Configurator's own way to watch one vessel).

## 0.2.0

### New Features

- Contract Group: new "Folder in GameData" setting, to export a group's contracts (and the group file) to your own folder, with spawned craft paths to match. The export warns about an older copy left in the default folder.

### Enhancements

- Docking nodes together follows contract rules: Contract Settings (which can no longer be undocked) and Contract Group dock onto Start; action nodes dock onto Start (on acceptance) or onto an objective (when it's completed); Objective Options dock onto objectives only; Use Variables onto objectives, Spawn Vessel and Spawn Kerbal. Objectives and the stock test nodes (Reach Altitude, Crew Count, Always True, Time Since Node...) can no longer be docked.
- The stock "Vessel Destroyed" node is shown as "Vessel Lost (Fail)", to tell it apart from the Vessel Destroyed objective.
- The node list's search box is hidden in the Contract Builder (it also found Mission Builder nodes a contract can't use).
- Use Variables can set the position of a landed Spawn Vessel.
- Contract Variables with "Repeat values" use Contract Configurator's SelectUnique() instead of Random().
- Text boxes in node settings scroll as you type, instead of cutting long text off with "...".
- Long tooltips wrap onto several lines instead of running off the screen.

### Fixes

- Countdown: the "Running out fails the contract" option was removed; running out always fails the contract (with the option off, the contract could never be completed).

## 0.1.0 (first release)

### New Features

- Contract Builder on the main menu: the Making History Mission Builder's editor in a contract mode, saving projects to `<KSP>\ContractBuilder\` and exporting Contract Configurator contracts that load straight into the running game. Exported contracts need only Contract Configurator.
- Stock Mission Builder nodes converted to Contract Configurator parameters and behaviours, with a validation report for anything that can't be exported.
- Contract nodes: Contract Settings, Contract Group, Objective Options, Requires: nodes and Requirement Group, Contract Vessel, Contract Variable and Use Variables, Change Counter, Requires: Counter, Requires: Expression.
- Logic groups: All Of, Any Of, At Least N, At Most N.
- Objectives and effects for Contract Configurator features: orbits, antennas, crew, resources, parts, passengers, generated orbits, waypoints (Visit Location, Go To, Fly Through), Orbit Slot, part tests, unlocking parts and tech, mail, cut scenes and more.
- Optional SCANsat, RemoteTech and Kerbalism categories, shown only when the mod is installed; contracts using them are only loaded in games that have the mod.
- 48 example templates: stock contract types, contracts based on community packs, contract vessels and waypoints, variables and counters, SCANsat, RemoteTech, Kerbalism and the Mun Rescue Expedition showcase.
