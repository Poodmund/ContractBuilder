# Contract Builder

A KSP 1.12+ mod that adds a Contract Builder to the main menu: a node-based editor, built on the Making History Mission Builder's environment and tooling, for designing Contract Configurator contracts and exporting them straight into the game.

Status: v0.2.0. The Contract Builder editor, the converter and the export are working in-game. Exported contracts need only Contract Configurator (and HarmonyKSP and ModuleManager as dependencies of Contract Configurator); the Contract Builder itself isn't needed to play them.

## Requirements

- KSP 1.12+ with the Making History expansion
- Contract Configurator 2.x (KSP-RO), which needs ModuleManager
- Harmony (HarmonyKSP)
- Optional supported mods: SCANsat, RemoteTech and/or Kerbalism, for their contract nodes

## Layout

```
ContractBuilder.sln
src/ContractBuilder/        the KSP plugin (main menu button, editor changes, Contract Builder nodes)
src/ContractBuilder.Core/   graph → contract converter (no KSP/Unity references)
GameData/ContractBuilder/   node definitions (Nodes/) and example contracts (ExampleTemplates/)
docs/MAPPING.md             what each node becomes in Contract Configurator
CHANGELOG.md                release notes
```

## Building

1. Copy `ContractBuilder.user.props.example` to `ContractBuilder.user.props` (repo root) and set `KSPDir` to your KSP install. That file is ignored by git, so your path stays on your machine.
2. Open `ContractBuilder.sln` in Visual Studio and choose Build → Build Solution.

The plugin references the game's DLLs from that KSP install (nothing from the game is copied into the repo) and, after each build, installs itself into `<KSP>\GameData\ContractBuilder\`: the DLLs in `Plugins\`, plus the node definitions and example contracts.

## Installing (without building)

Copy `GameData\ContractBuilder` from a release into your KSP `GameData` folder, alongside Contract Configurator, ModuleManager and Harmony.

## Using the Contract Builder

Main menu → Start Game → Contract Builder opens the Mission Builder's editor in contract mode:

- Only node types that can become contract objectives are offered, and mission-only controls (test flight, briefing, tracking station, scoring options) are hidden.
- Projects are saved in `<KSP>\ContractBuilder\` (separate from `Missions\`). Open shows them under My Contracts; Example Templates holds the example contracts (see below).
- Name a contract in the title field at the top of the editor. Saving goes straight ahead: the Mission Builder's briefing window (objectives, score, awards, banners) isn't shown, as none of it applies to contracts.
- The Start node's mission settings don't apply to contracts, so only its roster of Kerbals (for Spawn Kerbal, Kerbal Recovery and Kerbal Killed nodes) is shown, under Contract Kerbals. The contract group is set with the Contract Group node.
- Contract settings (description, rewards, penalties, repeatable, prestige, deadline, texts...) live on the Contract Settings node, docked to Start. Requires: nodes in the Contract category (and Requirement Group) control when the contract is offered; Objective Options docked onto an objective gives it its own text, rewards or flags.
- Arrows mean "in order". The logic groups in Utility split the flow into branches that rejoin at one node: All Of (every branch, any order), Any Of (one branch), At Least N, and At Most N (a limit: doing more than N fails the contract). Objectives with no arrows can be done at any time.
- Contract Vessel nodes name separate vessels (e.g. the three satellites of a network, or a station a later contract refers to); they appear in every vessel picker.
- Variables: a Contract Variable node (Contract category) is a body, biome, number or text that Contract Configurator picks when it offers the contract (e.g. a body the player has orbited but not landed on, a biome with science left, or a random pick from a list). Use it in texts as `@/name`; body variables appear in the Contract Builder's body dropdowns, and a Use Variables node docked onto any objective (stock ones too) makes it use a body or biome variable; docked onto a Go To, Fly Through or landed Spawn Kerbal node, it sets the position from Number variables (e.g. a random spot near a site). "One contract each" makes a separate contract for every value in a list.
- Counters: Change Counter (Utility) adds to or sets a number kept between contracts, and Requires: Counter offers a contract only once it reaches a value, so contracts can unlock each other without naming each other. Requires: Expression takes any Contract Configurator expression.
- Orbit Slot: a set position in a circular orbit (e.g. three satellites 120 degrees apart), checked against a marker spawned at the slot.
- Waypoints: Visit Location (a named place like the Island Airfield, a random spot near one, or a random spot on a body), plus the stock Go To and Fly Through nodes for spots picked on the map.
- Extra objective and effect nodes for Contract Configurator features (antennas, resources, passengers, generated orbits, unlocking parts...) sit in the stock Vessel, Kerbal, Location, Resources and Utility categories.
- With SCANsat, RemoteTech or Kerbalism installed, a sidebar category for each appears, with nodes for their Contract Configurator features (scan coverage, antennas, KSC connection, signal delay, network coverage...) or, for Kerbalism, its life support, facilities, radiation zones and long crewed stays. Contracts using them are only loaded in games that have the mod.
- The stock Contract Validation Report also lists everything that would stop or change the export, highlighted on the nodes concerned.
- The Export Contract button (right of the Validation Report button) writes the contract to `GameData\ContractBuilder\Contracts\` (or the folder set on a Contract Group node) and loads it into the running game (no restart needed).
- Docking follows contract rules: Contract Settings and Contract Group dock onto Start, actions dock onto Start (on acceptance) or an objective (when it's completed), Objective Options onto an objective, and Use Variables onto an objective, Spawn Vessel or Spawn Kerbal. Objectives are connected with arrows.
- The Export button and Contract category use the stock Contracts app icon, read from the game's loaded textures.

## Exported contracts

- Each contract goes to `GameData\ContractBuilder\Contracts\<Name>\<Name>.cfg`, with spawned craft in `Ships\` and an `export-report.txt` explaining anything dropped or approximated. A Contract Group node's "Folder in GameData" exports to another folder instead (e.g. `GameData\MyContractPack\Contracts\`), which suits contract packs.
- Contracts are named `CB_<Name>`. Every contract belongs to a Contract Configurator contract group:
  - by default the Contract Builder's own group, `ContractBuilder`, defined in `CB_ContractGroup.cfg`;
  - or the group set with a Contract Group node (Contract category, dock it to Start): a name, a display name, a default agency, and limits shared by all the group's contracts. It's defined in `CB_Group_<name>.cfg`.
  - Group files sit next to the contract folders. The default agency is Jebediah Kerman's Junkyard and Spacecraft Parts Co; a contract's own Agent setting overrides it.
- Contract Configurator's debug window (Alt+F10) shows load errors for any contract.

## Sharing contracts

Exported contracts need only Contract Configurator (plus SCANsat, RemoteTech or Kerbalism if they use their nodes), not the Contract Builder. To share one, give people:

1. the contract's folder (`Contracts\<Name>\`, including any `Ships\` inside it), and
2. its group file (`CB_ContractGroup.cfg`, or `CB_Group_<name>.cfg` if you used a Contract Group node).

The group file is required: Contract Configurator won't load a contract whose group isn't defined. Keep the folder layout you exported, from `GameData` down: a contract that spawns vessels finds their craft by their path in GameData, so its folder must stay where it was exported. (Contracts without Spawn Vessel nodes can go anywhere under `GameData`.) For a contract pack, set "Folder in GameData" on your Contract Group node to your pack's own folder and share that folder as it is. If you share several contracts of the same group, include the group file once; two copies of the same group would clash.

## Export rules

- Nodes with no Contract Configurator equivalent block the export and are listed in the report.
- Score and camera nodes are dropped with a warning.
- Contracts are one-off by default; repeatable is an option.

See `docs/MAPPING.md` for the full table.

## Example templates

In the Contract Builder, Open has two tabs: My Contracts (your projects, saved in `<KSP>/ContractBuilder/`) and Example Templates, shipped in `GameData/ContractBuilder/ExampleTemplates/`. Open one to see how it's put together; saving it creates your own copy (`<title>_Copy`) under My Contracts, and the template isn't changed.

Many of the contracts these are based on pick bodies, biomes or kerbals at random each time they're offered. The templates based on them are mostly one representative version; the Variables and counters templates show how to make your own vary.

- Stock contract types: Explore Kerbin, Explore the Mun, Plant a Flag on Minmus, Mun Surface Science, Kerbin Molniya Satellite, Mun Orbital Station, Minmus Outpost, Mun Flyby Tour, Rescue from Kerbin Orbit, Minmus Ore Delivery, Grand Tour, Recover a Lost Probe, Part Test - Flea. (Not represented: Survey, asteroid/comet capture and Breaking Ground's deployed science.)
- Community contract packs, each based on one contract from the pack named, with the wording rewritten. They use the default agency and don't need the pack installed:
  - First Tourist Orbit, Space Hotel (Tourism)
  - Keostationary Orbit, Buoyancy Test (KSP2 Exploration)
  - First Flight, Coast Guard Rescue (GAP, Giving Aircraft a Purpose)
  - Crewed Mun Exploration (Exploration Plus)
  - Kerbin Beach Biome Study (Field Research)
  - Inner Planets Landing Tour (Spacetux Grand Tours)
- Contract vessels and waypoints: Kerbin CommSat Network, Kerbin Station Core, Kerbin Station Resupply (follows on from Kerbin Station Core), Island Airfield Landing, Mun Site Survey, KSC Aerial Survey, KSC Flyover.
- Variables and counters: Uncharted Landing (a body picked from the player's progress), Biome Field Report (a biome with science left), Moon Flyby (one contract each for the Mun and Minmus), Weather Satellite and Weather Network Bonus (a counter that unlocks the second contract).
- Showcase: Mun Rescue Expedition, a complex contract using most of the Contract Builder's features: random positions, a stranded Kerbal, All Of groups with chained branches, per-objective rewards, an optional bonus, a failure condition, a counter, a mail message, requirements and a deadline.
- SCANsat (only listed when SCANsat is installed), based on SCANsat's own bundled survey contracts: Kerbin Altimetry Survey, Duna Survey, Eve High-Res Survey.
- RemoteTech (only listed when RemoteTech is installed): Kerbin Relay Network, Mun Relay Satellite, Duna Probe Uplink, Three-Satellite Network.
- Kerbalism (only listed when Kerbalism is installed), based on Kerbalism's own contracts: Thirty Days in Orbit, Radiation Belt, Beyond the Heliopause, Orbital Greenhouse, Orbital Laboratory, plus Mun Expedition.

Credit for the original contract designs goes to the authors of those packs and mods.

## Known issues

- The very first export in a game needs one KSP restart so Contract Configurator sees the Contract Builder's contract group if it doesn't already exist; after that, exports (including new contract groups) load straight into the running game.
- Contract Configurator logs a harmless "unexpected attribute 'vessel' found, ignored" warning for Not That Vessel objectives (its `IsNotVessel` reads the value itself). The check works.
- Contracts made with the Kerbalism nodes use Kerbalism's default profile and radiation config for the stock system; other profiles or planet packs change the real numbers.

## Licence

MIT; see [LICENSE](LICENSE). Kerbal Space Program and its assets belong to their owners; none are included in this repository.
