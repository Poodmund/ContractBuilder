# Changelog

## 0.2.0

- Docking follows contract rules: Contract Settings (which can no longer be undocked) and Contract Group dock onto Start; action nodes dock onto Start (on acceptance) or onto an objective (when it's completed); Objective Options dock onto objectives only; Use Variables onto objectives, Spawn Vessel and Spawn Kerbal. Objectives and the stock test nodes (Reach Altitude, Crew Count, Always True, Time Since Node...) can no longer be docked.
- The stock "Vessel Destroyed" node is shown as "Vessel Lost (Fail)", to tell it apart from the Vessel Destroyed objective.
- The node list's search box is hidden in the Contract Builder (it also found Mission Builder nodes a contract can't use).
- Contract Group: new "Folder in GameData" setting, to export a group's contracts (and the group file) to your own folder, with spawned craft paths to match. The export warns about an older copy left in the default folder.
- Use Variables can set the position of a landed Spawn Vessel.
- Countdown: the "Running out fails the contract" option was removed; running out always fails the contract (with the option off, the contract could never be completed).
- Contract Variables with "Repeat values" use Contract Configurator's SelectUnique() instead of Random().
- Text boxes in node settings scroll as you type, instead of cutting long text off with "...".
- Long tooltips wrap onto several lines instead of running off the screen.

## 0.1.0 (first release)

- Contract Builder on the main menu: the Making History Mission Builder's editor in a contract mode, saving projects to `<KSP>\ContractBuilder\` and exporting Contract Configurator contracts that load straight into the running game. Exported contracts need only Contract Configurator.
- Stock Mission Builder nodes converted to Contract Configurator parameters and behaviours, with a validation report for anything that can't be exported.
- Contract nodes: Contract Settings, Contract Group, Objective Options, Requires: nodes and Requirement Group, Contract Vessel, Contract Variable and Use Variables, Change Counter, Requires: Counter, Requires: Expression.
- Logic groups: All Of, Any Of, At Least N, At Most N.
- Objectives and effects for Contract Configurator features: orbits, antennas, crew, resources, parts, passengers, generated orbits, waypoints (Visit Location, Go To, Fly Through), Orbit Slot, part tests, unlocking parts and tech, mail, cut scenes and more.
- Optional SCANsat, RemoteTech and Kerbalism categories, shown only when the mod is installed; contracts using them are only loaded in games that have the mod.
- 48 example templates: stock contract types, contracts based on community packs, contract vessels and waypoints, variables and counters, SCANsat, RemoteTech, Kerbalism and the Mun Rescue Expedition showcase.
