using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ContractBuilder.Core
{
    /// <summary>A node type from the Contract Builder's MEBASICNODE cfgs (what the editor needs to show it).</summary>
    public sealed class NodeInfo
    {
        public string Name, DisplayName, Description, Category, Icon, Module;
        public bool IsObjective, IsLogic;
        public readonly List<string> Sap = new List<string>();
        public readonly List<string> Body = new List<string>();
    }

    /// <summary>The Contract Builder's node types, by module name (TestCB..., ActionCB...).</summary>
    public sealed class NodeCatalog
    {
        public readonly Dictionary<string, NodeInfo> ByModule = new Dictionary<string, NodeInfo>(StringComparer.Ordinal);

        /// <summary>Reads every MEBASICNODE in the .cfg files of folders, later ones winning (e.g. the stock nodes, then GameData/ContractBuilder/Nodes).</summary>
        public static NodeCatalog Load(params string[] directories)
        {
            var catalog = new NodeCatalog();
            foreach (var directory in directories)
            {
                if (!Directory.Exists(directory)) continue;
                foreach (var file in Directory.GetFiles(directory, "*.cfg"))
                {
                    CfgNode root;
                    try { root = CfgNode.Load(file); }
                    catch (Exception) { continue; }
                    foreach (var n in root.GetNodes("MEBASICNODE")) catalog.Add(n);
                }
            }
            return catalog;
        }

        public void Add(CfgNode n)
        {
            string module = n.GetValue("tests") ?? n.GetValue("actions");
            if (string.IsNullOrEmpty(module)) return;
            var info = new NodeInfo
            {
                Name = n.GetValue("name", ""),
                DisplayName = n.GetValue("displayName", ""),
                Description = n.GetValue("description", ""),
                Category = n.GetValue("category", "Contract"),
                Icon = n.GetValue("iconURL", ""),
                Module = module,
                IsObjective = n.GetBool("isObjective"),
                IsLogic = n.GetBool("isLogicNode"),
            };
            var sap = n.GetNode("SAP_PARAMETERS");
            if (sap != null) foreach (var p in sap.GetNodes("MODULE_PARAMETER")) info.Sap.Add(p.GetValue("parameter", ""));
            var body = n.GetNode("NODEBODY_PARAMETERS");
            if (body != null) foreach (var p in body.GetNodes("MODULE_PARAMETER")) info.Body.Add(p.GetValue("parameter", ""));
            ByModule[module] = info;
        }
    }

    public sealed class ImportResult
    {
        /// <summary>The contract's title (the project's name).</summary>
        public string Title;
        /// <summary>The .mission file to save as the project's persistent.mission.</summary>
        public string MissionText;
        /// <summary>What became Contract Builder nodes.</summary>
        public readonly List<string> Mapped = new List<string>();
        /// <summary>What was kept as Custom Objective / Custom Config (exported unchanged).</summary>
        public readonly List<string> Kept = new List<string>();
        public readonly List<string> Notes = new List<string>();
        public string Error;
    }

    /// <summary>
    /// Turns a Contract Configurator CONTRACT_TYPE into a Contract Builder project (.mission). Everything the
    /// Contract Builder has a node for becomes that node; the rest goes into Custom Objective / Custom Config
    /// nodes, which export it unchanged, so nothing is lost.
    /// </summary>
    public sealed class ContractImporter
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly CfgNode contract;
        private readonly NodeCatalog catalog;
        private readonly ImportResult result = new ImportResult();
        private readonly List<INode> nodes = new List<INode>();
        private INode start, settings, customConfig;
        private readonly CfgNode customCfg = new CfgNode(ContractNodes.RawConfigNode);
        private readonly Dictionary<string, INode> contractVessels = new Dictionary<string, INode>(StringComparer.Ordinal);
        private readonly HashSet<string> variableNames = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>The Contract Variables made, by name: their kind (Body, Vessel...).</summary>
        private readonly Dictionary<string, string> variableKinds = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>Vessel variables, by name: their node (vessel pickers can pick them).</summary>
        private readonly Dictionary<string, INode> vesselVariables = new Dictionary<string, INode>(StringComparer.Ordinal);
        private int setupRow;

        private readonly IList<CfgNode> groups;

        /// <summary>
        /// Features whose behaviour and parameters are linked (by index or position), so they become nodes all together
        /// or not at all: generated orbits (OrbitGenerator + ReachSpecificOrbit) and passengers (SpawnPassengers +
        /// HasPassengers). If one of the parameters has to stay as config, the contract is imported again without it.
        /// </summary>
        [Flags]
        private enum Linked { None = 0, Orbits = 1, Passengers = 2, Waypoints = 4 }

        private readonly Linked allowed;
        private bool allowGeneratedOrbits { get { return (allowed & Linked.Orbits) != 0; } }
        private bool allowPassengers { get { return (allowed & Linked.Passengers) != 0; } }
        private bool allowWaypoints { get { return (allowed & Linked.Waypoints) != 0; } }

        private ContractImporter(CfgNode contract, NodeCatalog catalog, IList<CfgNode> groups, Linked allowed, HashSet<string> rawIterators)
        {
            this.contract = WithoutInheritedTargetBody(contract);
            this.catalog = catalog;
            this.groups = groups ?? new List<CfgNode>();
            this.allowed = allowed;
            this.rawIterators = rawIterators ?? new HashSet<string>();
        }

        /// <summary>The linked features that only partly became nodes.</summary>
        private Linked PartlyMapped
        {
            get
            {
                var failed = Linked.None;
                if (OrbitsPartlyMapped) failed |= Linked.Orbits;
                if (PassengersPartlyMapped) failed |= Linked.Passengers;
                if (waypointsPartlyMapped) failed |= Linked.Waypoints;
                return failed;
            }
        }

        /// <summary>
        /// A copy of the contract without what Contract Configurator adds when it loads a contract: "targetBody =
        /// @/targetBody" in every parameter, requirement and behaviour (it's what no targetBody means anyway), and
        /// the values an ITERATOR fills in. Left in, no node would take the block, and the export would have them twice.
        /// </summary>
        private static CfgNode WithoutInheritedTargetBody(CfgNode contract)
        {
            var copy = contract.Copy();
            foreach (var child in copy.Nodes)
            {
                if (child.Name == "PARAMETER" || child.Name == "REQUIREMENT" || child.Name == "BEHAVIOUR") RemoveInheritedTargetBody(child);
            }
            return copy;
        }

        private static void RemoveInheritedTargetBody(CfgNode node)
        {
            node.Values.RemoveAll(kv => kv.Key == "targetBody" && (kv.Value ?? "").Trim() == "@/targetBody");
            // Contract Configurator also adds "key = @ITERATOR/key.ElementAt(IteratorCurrentIndex())" and an
            // iteratorCount to a parameter with an ITERATOR; it adds them again when it loads the export.
            if (node.GetNode("ITERATOR") != null)
            {
                node.Values.RemoveAll(kv => kv.Key == "iteratorCount" || (kv.Value ?? "").Trim().StartsWith("@ITERATOR/", StringComparison.Ordinal));
            }
            foreach (var child in node.Nodes) if (child.Name != "DATA") RemoveInheritedTargetBody(child);
        }

        /// <summary>The mission nodes being built.</summary>
        private sealed class INode
        {
            public readonly string Id = Guid.NewGuid().ToString();
            public string Title, Module;
            public bool Start, End;
            /// <summary>An End node that fails the contract; CatchAll: watched all the time, without arrows (a fail rule).</summary>
            public bool Fail, CatchAll;
            public float X, Y;
            public readonly CfgNode Values = new CfgNode("MODULE");
            public readonly List<INode> To = new List<INode>();
            public INode Dock;
            public readonly List<INode> Docked = new List<INode>();
        }

        /// <param name="contract">The CONTRACT_TYPE node.</param>
        /// <param name="catalog">The Contract Builder's node types.</param>
        /// <param name="missionBase">A config holding the SITUATION and AWARDMODULES every project starts with.</param>
        /// <param name="groups">The game's CONTRACT_GROUP nodes (for the group DATA the contract uses), or null.</param>
        public static ImportResult Import(CfgNode contract, NodeCatalog catalog, CfgNode missionBase, IList<CfgNode> groups = null)
        {
            var allowed = Linked.Orbits | Linked.Passengers | Linked.Waypoints;
            var rawIterators = new HashSet<string>();
            var importer = Attempt(contract, catalog, missionBase, groups, allowed, rawIterators);
            var dropped = Linked.None;
            for (int i = 0; i < 6 && importer.result.Error == null &&
                            (importer.PartlyMapped != Linked.None || importer.unmappedIterators.Count > 0); i++)
            {
                dropped |= importer.PartlyMapped;
                allowed &= ~importer.PartlyMapped;
                rawIterators.UnionWith(importer.unmappedIterators);
                importer = Attempt(contract, catalog, missionBase, groups, allowed, rawIterators);
            }
            if (rawIterators.Count > 0)
                importer.result.Notes.Add("An ITERATOR (repeat) stays as config with its objective: the objective it repeats couldn't become " +
                                          "a node of its own for a Repeat for Each to dock onto.");
            if ((dropped & Linked.Orbits) != 0)
                importer.result.Notes.Add("The generated orbits (OrbitGenerator and ReachSpecificOrbit) stay as config: not every " +
                                          "ReachSpecificOrbit could become a Reach Generated Orbit node, and they're linked by index.");
            if ((dropped & Linked.Waypoints) != 0)
                importer.result.Notes.Add("The waypoints (WaypointGenerator and VisitWaypoint) stay as config: a waypoint is shown after " +
                                          "an objective that didn't become a node of its own.");
            if ((dropped & Linked.Passengers) != 0)
                importer.result.Notes.Add("The passengers (SpawnPassengers and HasPassengers) stay as config: the HasPassengers objective " +
                                          "couldn't become a Carry Passengers node, and they're linked.");
            return importer.result;
        }

        private static ContractImporter Attempt(CfgNode contract, NodeCatalog catalog, CfgNode missionBase, IList<CfgNode> groups, Linked allowed,
                                                HashSet<string> rawIterators)
        {
            var importer = new ContractImporter(contract, catalog, groups, allowed, rawIterators);
            try
            {
                importer.Run(missionBase);
            }
            catch (Exception e)
            {
                importer.result.Error = e.Message;
            }
            return importer;
        }

        // ------------------------------------------------------------------
        // The contract
        // ------------------------------------------------------------------

        private void Run(CfgNode missionBase)
        {
            string name = contract.GetValue("name", "Imported");
            // First, as it changes the contract's texts too (the title is the project's title)
            InlineGroupData(name);
            result.Title = Clean(contract.GetValue("title")) ?? name;

            start = new INode { Start = true, Title = "Start Node" };
            nodes.Add(start);
            settings = NewNode("ActionContractSettings", "Contract Settings", 0, 0);
            Dock(settings, start);

            ImportSettings();
            ImportGroup(name);
            foreach (var d in contract.GetNodes("DATA")) ImportData(d);
            foreach (var d in contract.GetNodes("DATA_EXPAND")) ImportDataExpand(d);
            ImportTargetBody();
            foreach (var r in contract.GetNodes("REQUIREMENT")) ImportRequirement(r);
            ImportParameters();   // (behaviours too: they're docked onto the objectives)

            foreach (var n in contract.Nodes)
            {
                switch (n.Name)
                {
                    case "DATA": case "DATA_EXPAND": case "REQUIREMENT": case "BEHAVIOUR": case "PARAMETER": break;
                    default: result.Notes.Add("'" + n.Name + "' block left out (it isn't part of a contract type)."); break;
                }
            }

            if (customCfg.Values.Count > 0 || customCfg.Nodes.Count > 0)
            {
                customConfig = NewNode(ContractNodes.CustomConfig, "Custom Config", -300, SetupY());
                customConfig.Values.Nodes.Add(customCfg);
            }

            result.MissionText = Write(missionBase);
        }

        private static readonly HashSet<string> HandledContractKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "name", "group", "title", "description", "synopsis", "completedMessage", "notes", "topic", "subject",
            "genericTitle", "genericDescription", "agent", "targetBody", "tag", "sortKey", "rewardFunds", "rewardScience",
            "rewardReputation", "advanceFunds", "failureFunds", "failureReputation", "maxCompletions", "maxSimultaneous",
            "prestige", "minExpiry", "maxExpiry", "deadline", "cancellable", "declinable", "autoAccept",
        };

        private void ImportSettings()
        {
            var v = settings.Values;
            foreach (var key in new[] { "rewardFunds", "rewardScience", "rewardReputation", "advanceFunds", "failureFunds", "failureReputation" })
            {
                v.AddValue(key, contract.GetValue(key, "0"));
            }

            double maxCompletions = Number(contract.GetValue("maxCompletions"), 0);
            bool repeatable = maxCompletions != 1;
            v.AddValue("repeatable", repeatable ? "True" : "False");
            v.AddValue("maxCompletions", Whole(repeatable ? maxCompletions : 0));
            double maxSimultaneous = contract.HasValue("maxSimultaneous")
                ? Number(contract.GetValue("maxSimultaneous"), 0)
                : (maxCompletions > 0 ? maxCompletions : 4);
            v.AddValue("maxSimultaneous", Whole(maxSimultaneous));

            var prestige = contract.GetValues("prestige");
            bool t = prestige.Contains("Trivial"), s = prestige.Contains("Significant"), e = prestige.Contains("Exceptional");
            string choice = "Any";
            if (t && s && !e) choice = "TrivialOrSignificant";
            else if (s && e && !t) choice = "SignificantOrExceptional";
            else if (t && !s && !e) choice = "Trivial";
            else if (s && !t && !e) choice = "Significant";
            else if (e && !t && !s) choice = "Exceptional";
            else if (prestige.Count > 0 && !(t && s && e)) result.Notes.Add("The prestige levels (" + string.Join(", ", prestige.ToArray()) + ") became Any.");
            v.AddValue("prestige", choice);

            v.AddValue("minExpiryDays", Num(Days(KeepIfExpression("minExpiry"), 0)));
            v.AddValue("maxExpiryDays", Num(Days(KeepIfExpression("maxExpiry"), 0)));
            v.AddValue("declinable", contract.GetBool("declinable", true) ? "True" : "False");
            v.AddValue("autoAccept", contract.GetBool("autoAccept", false) ? "True" : "False");
            v.AddValue("oneStepAtATime", "False");
            v.AddValue("deadlineDays", Num(Days(KeepIfExpression("deadline"), 0)));
            v.AddValue("cancellable", contract.GetBool("cancellable", true) ? "True" : "False");
            // The contract type keeps its name (exported as CB_name)
            string contractName = contract.GetValue("name", "");
            if (contractName.StartsWith("CB_", StringComparison.Ordinal)) contractName = contractName.Substring(3);
            v.AddValue("contractName", MissionConverter.SafeIdentifier(contractName, ""));
            v.AddValue("agent", Text("agent"));
            v.AddValue("targetBody", Text("targetBody"));
            v.AddValue("description", Text("description"));
            v.AddValue("genericTitle", Text("genericTitle"));
            v.AddValue("genericDescription", Text("genericDescription"));
            v.AddValue("synopsis", Text("synopsis"));
            v.AddValue("topic", Text("topic"));
            v.AddValue("subject", Text("subject"));
            v.AddValue("completedMessage", Text("completedMessage"));
            v.AddValue("notes", Text("notes"));
            v.AddValue("tag", Text("tag"));
            v.AddValue("sortKey", Text("sortKey"));
            result.Mapped.Add("Contract Settings: texts, rewards, limits and expiry");

            foreach (var kv in contract.Values)
            {
                if (HandledContractKeys.Contains(kv.Key)) continue;
                customCfg.Values.Add(kv);
                result.Kept.Add("contract setting " + kv.Key + " = " + kv.Value);
            }
        }

        /// <summary>
        /// A number of days (or a duration like "2d") for Contract Settings; an expression (e.g. "@/travelTime * 10")
        /// goes into the Custom Config as it is, and Contract Settings gets none.
        /// </summary>
        private string KeepIfExpression(string key)
        {
            string raw = contract.GetValue(key);
            if (string.IsNullOrEmpty(raw) || Days(raw, -1) >= 0) return raw;
            customCfg.Values.Add(Pair(key, raw.Trim()));
            result.Kept.Add("contract setting " + key + " = " + raw.Trim());
            return null;
        }

        /// <summary>
        /// A target body that's an expression (e.g. HomeWorld()) can't be picked in Contract Settings' body list, so it
        /// becomes a hidden Body variable that Contract Settings picks instead.
        /// </summary>
        /// <summary>The contract's target body as a body field takes it (a name or a Body variable), or null if none.</summary>
        private string contractTargetBody;

        private void ImportTargetBody()
        {
            string raw = (contract.GetValue("targetBody") ?? "").Trim();
            if (raw.Length == 0 || raw == "@/targetBody") return;
            contractTargetBody = Body(raw);
            if (contractTargetBody != null) return;
            string name = "contractBody";
            for (int i = 2; variableNames.Contains(name); i++) name = "contractBody" + i.ToString(Inv);
            var n = NewNode(ContractNodes.ContractVariable, "Contract Variable", -300, SetupY());
            var v = n.Values;
            v.AddValue("variableName", name);
            v.AddValue("type", "Body");
            v.AddValue("valueMode", "Expression");
            v.AddValue("expression", raw);
            v.AddValue("scope", "ThisContract");
            v.AddValue("uniqueness", "None");
            v.AddValue("genericText", "");
            v.AddValue("requirementText", "");
            variableNames.Add(name);
            variableKinds[name] = "Body";
            settings.Values.SetValue("targetBody", "@/" + name);
            contractTargetBody = "@/" + name;
            result.Mapped.Add("Contract Variable " + name + " (Body): the target body " + raw);
        }

        private string Text(string key)
        {
            return Clean(contract.GetValue(key)) ?? "";
        }

        private void ImportGroup(string name)
        {
            string group = contract.GetValue("group");
            if (string.IsNullOrEmpty(group) || group == "ContractBuilder") return;
            if (name.StartsWith("CB_", StringComparison.Ordinal))
            {
                // A Contract Builder export: its group file is the Contract Builder's own, so the project keeps the group.
                var g = NewNode("ActionContractGroup", "Contract Group", 0, 0);
                g.Values.AddValue("groupName", group);
                Dock(g, start);
                result.Mapped.Add("Contract Group: " + group);
            }
            else
            {
                result.Notes.Add("It was in the contract group '" + group + "' of the pack it came from. The project exports into " +
                                 "the Contract Builder's own group (a group of the same name would clash with that pack's); add a " +
                                 "Contract Group node to put it in a group of your own.");
            }
        }

        // ------------------------------------------------------------------
        // The contract group's DATA
        // ------------------------------------------------------------------

        private static readonly Regex GroupReference = new Regex(@"@([A-Za-z_][A-Za-z0-9_]*):([A-Za-z_][A-Za-z0-9_]*)");
        private static readonly Regex LocalReference = new Regex(@"@(/?)([A-Za-z_][A-Za-z0-9_]*)(?![A-Za-z0-9_:])");

        private static readonly HashSet<string> GroupDataOptionKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "type", "requiredValue", "uniquenessCheck", "activeUniquenessCheck", "uniqueValue", "hidden", "title",
        };

        private sealed class GroupValue
        {
            public string Group, Name, Value, NewName;
            public CfgNode Data;
        }

        /// <summary>
        /// "@Group:name" reads a value from the DATA of a contract group the contract is in, which only works while the
        /// contract is in that group. An export goes into the Contract Builder's group (or one of your own), so the
        /// group's values the contract uses, and the ones those use in turn, are copied into the contract as its own
        /// DATA (Contract Configurator works group DATA out for each contract anyway), and the references point at them.
        /// </summary>
        private void InlineGroupData(string contractName)
        {
            if (contractName.StartsWith("CB_", StringComparison.Ordinal)) return;   // a Contract Builder export keeps its group

            // Every group by name, with the values its DATA defines
            var parents = new Dictionary<string, string>(StringComparer.Ordinal);
            var defined = new Dictionary<string, Dictionary<string, GroupValue>>(StringComparer.Ordinal);
            var stack = new List<KeyValuePair<CfgNode, string>>();
            foreach (var g in groups) stack.Add(new KeyValuePair<CfgNode, string>(g, null));
            while (stack.Count > 0)
            {
                var top = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                string gName = top.Key.GetValue("name");
                if (string.IsNullOrEmpty(gName) || defined.ContainsKey(gName)) continue;
                parents[gName] = top.Value;
                var values = new Dictionary<string, GroupValue>(StringComparer.Ordinal);
                foreach (var d in top.Key.GetNodes("DATA"))
                {
                    foreach (var kv in d.Values)
                    {
                        if (GroupDataOptionKeys.Contains(kv.Key) || values.ContainsKey(kv.Key)) continue;
                        values[kv.Key] = new GroupValue { Group = gName, Name = kv.Key, Value = kv.Value ?? "", Data = d };
                    }
                }
                defined[gName] = values;
                foreach (var child in top.Key.GetNodes("CONTRACT_GROUP")) stack.Add(new KeyValuePair<CfgNode, string>(child, gName));
            }

            // The group values the contract uses, and those they use
            var needed = new List<GroupValue>();
            var queue = new List<GroupValue>();
            Func<string, string, GroupValue> find = (g, n) =>
            {
                Dictionary<string, GroupValue> values;
                GroupValue gv;
                return g != null && defined.TryGetValue(g, out values) && values.TryGetValue(n, out gv) ? gv : null;
            };
            Action<GroupValue> need = gv =>
            {
                if (gv == null || needed.Contains(gv)) return;
                needed.Add(gv);
                queue.Add(gv);
            };
            ForEachValue(contract, (key, value) =>
            {
                foreach (Match m in GroupReference.Matches(value)) need(find(m.Groups[1].Value, m.Groups[2].Value));
            });
            if (needed.Count == 0) return;
            while (queue.Count > 0)
            {
                var gv = queue[0];
                queue.RemoveAt(0);
                foreach (Match m in GroupReference.Matches(gv.Value)) need(find(m.Groups[1].Value, m.Groups[2].Value));
                foreach (Match m in LocalReference.Matches(gv.Value)) need(find(gv.Group, m.Groups[2].Value));
            }

            // Their names in the contract: their own, unless the contract (or another group) already has that name
            var taken = new HashSet<string>(StringComparer.Ordinal);
            foreach (var d in contract.Nodes)
            {
                if (d.Name != "DATA" && d.Name != "DATA_EXPAND") continue;
                foreach (var kv in d.Values) if (!GroupDataOptionKeys.Contains(kv.Key)) taken.Add(kv.Key);
            }
            foreach (var gv in needed)
            {
                bool clash = taken.Contains(gv.Name) || needed.Exists(o => o != gv && o.Name == gv.Name);
                string name = clash ? MissionConverter.SafeIdentifier(gv.Group, "Group") + "_" + gv.Name : gv.Name;
                for (int i = 2; taken.Contains(name); i++) name = gv.Name + i.ToString(Inv);
                taken.Add(name);
                gv.NewName = name;
            }

            // The references point at the copies
            RewriteValues(contract, value => GroupReference.Replace(value, m =>
            {
                var gv = find(m.Groups[1].Value, m.Groups[2].Value);
                return gv != null && gv.NewName != null ? "@/" + gv.NewName : m.Value;
            }));
            var copies = new List<CfgNode>();
            foreach (var gv in needed)
            {
                string value = GroupReference.Replace(gv.Value, m =>
                {
                    var other = find(m.Groups[1].Value, m.Groups[2].Value);
                    return other != null && other.NewName != null ? "@/" + other.NewName : m.Value;
                });
                value = LocalReference.Replace(value, m =>
                {
                    var other = find(gv.Group, m.Groups[2].Value);
                    return other != null && other.NewName != null ? "@/" + other.NewName : m.Value;
                });
                var d = new CfgNode("DATA");
                foreach (var kv in gv.Data.Values) if (GroupDataOptionKeys.Contains(kv.Key)) d.AddValue(kv.Key, kv.Value);
                d.AddValue(gv.NewName, value);
                copies.Add(d);
            }
            contract.Nodes.InsertRange(0, copies);

            var byGroup = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var gv in needed)
            {
                List<string> list;
                if (!byGroup.TryGetValue(gv.Group, out list)) byGroup[gv.Group] = list = new List<string>();
                list.Add(gv.Name == gv.NewName ? gv.Name : gv.Name + " (as " + gv.NewName + ")");
            }
            foreach (var kv in byGroup)
            {
                result.Notes.Add("It used values from its contract group '" + kv.Key + "' (" + string.Join(", ", kv.Value.ToArray()) +
                                 "). They're copied into the project as the contract's own variables, so the export doesn't need that group.");
            }

            // The group's agent, if the contract has none of its own
            if (!contract.HasValue("agent"))
            {
                for (string g = contract.GetValue("group"); g != null && parents.ContainsKey(g); g = parents[g])
                {
                    var groupNode = FindGroup(g);
                    string agent = groupNode != null ? groupNode.GetValue("agent") : null;
                    if (string.IsNullOrEmpty(agent)) continue;
                    contract.AddValue("agent", agent);
                    result.Notes.Add("The agent '" + agent + "' comes from its contract group.");
                    break;
                }
            }
        }

        private CfgNode FindGroup(string name)
        {
            var stack = new List<CfgNode>(groups);
            while (stack.Count > 0)
            {
                var g = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                if (g.GetValue("name") == name) return g;
                stack.AddRange(g.GetNodes("CONTRACT_GROUP"));
            }
            return null;
        }

        private static void ForEachValue(CfgNode node, Action<string, string> action)
        {
            foreach (var kv in node.Values) if (!string.IsNullOrEmpty(kv.Value)) action(kv.Key, kv.Value);
            foreach (var child in node.Nodes) ForEachValue(child, action);
        }

        private static void RewriteValues(CfgNode node, Func<string, string> rewrite)
        {
            for (int i = 0; i < node.Values.Count; i++)
            {
                var kv = node.Values[i];
                if (string.IsNullOrEmpty(kv.Value)) continue;
                string value = rewrite(kv.Value);
                if (value != kv.Value) node.Values[i] = new KeyValuePair<string, string>(kv.Key, value);
            }
            foreach (var child in node.Nodes) RewriteValues(child, rewrite);
        }

        // ------------------------------------------------------------------
        // DATA -> Contract Variables
        // ------------------------------------------------------------------

        private static readonly Dictionary<string, string> VariableKinds = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "CelestialBody", "Body" }, { "Biome", "Biome" }, { "int", "WholeNumber" }, { "double", "Number" },
            { "float", "Number" }, { "string", "Text" }, { "Kerbal", "Kerbal" }, { "Vessel", "Vessel" },
            { "Double", "Number" }, { "Single", "Number" }, { "Int32", "WholeNumber" }, { "String", "Text" },
            // (long and Int64 stay themselves, type Other: as a Number they'd show decimals in texts, e.g. an apoapsis
            // of 120000.53 m, and too big for a WholeNumber's int)
        };

        private static readonly Regex OtherDataType = new Regex(@"^[A-Za-z][A-Za-z0-9_]*(<[A-Za-z][A-Za-z0-9_]*>)?$");

        private static readonly HashSet<string> DataOptionKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "type", "requiredValue", "uniquenessCheck", "hidden", "title",
        };

        private void ImportData(CfgNode d)
        {
            string type = d.GetValue("type", "");
            string kind;
            string unique = d.GetValue("uniquenessCheck");
            string uniqueness;
            switch (unique ?? "")
            {
                case "": case "NONE": uniqueness = "None"; break;
                case "CONTRACT_ACTIVE": uniqueness = "NotWhileActive"; break;
                case "CONTRACT_ALL": uniqueness = "NeverRepeat"; break;
                case "GROUP_ACTIVE": uniqueness = "NotWhileActiveInGroup"; break;
                case "GROUP_ALL": uniqueness = "NeverRepeatInGroup"; break;
                default: uniqueness = null; break;
            }
            // Types with no kind of their own (lists, ScienceSubject, Duration, bool...): type Other, with the type as it is
            string otherType = null;
            if (!VariableKinds.TryGetValue(type, out kind) && OtherDataType.IsMatch(type))
            {
                kind = "Other";
                otherType = type;
            }
            string required = (d.GetValue("requiredValue") ?? "true").Trim();
            bool ok = kind != null && uniqueness != null && IsBool(required) && d.Nodes.Count == 0 && Representable(d.Values) &&
                      !d.HasValue("activeUniquenessCheck") && !d.HasValue("uniqueValue");
            foreach (var kv in d.Values)
            {
                if (DataOptionKeys.Contains(kv.Key)) continue;
                if (!ContractVariables.IsValidName(kv.Key) || variableNames.Contains(kv.Key)) ok = false;
            }
            if (!ok)
            {
                KeepBlock(d, "DATA (" + type + ")");
                return;
            }
            bool hidden = d.GetBool("hidden", false);
            string title = Clean(d.GetValue("title"));
            foreach (var kv in d.Values)
            {
                if (DataOptionKeys.Contains(kv.Key)) continue;
                var n = NewNode(ContractNodes.ContractVariable, "Contract Variable", -300, SetupY());
                var v = n.Values;
                v.AddValue("variableName", kv.Key);
                v.AddValue("type", kind);
                v.AddValue("valueMode", "Expression");
                v.AddValue("expression", kv.Value);
                v.AddValue("scope", "ThisContract");
                v.AddValue("uniqueness", uniqueness);
                v.AddValue("genericText", "");
                v.AddValue("requirementText", !hidden && title != null ? title : "");
                v.AddValue("required", ParseBool(required) ? "True" : "False");
                if (otherType != null) v.AddValue("otherType", otherType);
                variableNames.Add(kv.Key);
                variableKinds[kv.Key] = kind;
                if (kind == "Vessel") vesselVariables[kv.Key] = n;
                result.Mapped.Add("Contract Variable " + kv.Key + " (" + kind + ")");
            }
        }

        private static readonly Regex LiteralList = new Regex(@"^\[([^\[\]]*)\]$");

        /// <summary>DATA_EXPAND with one list of plain values: a Contract Variable set to 'One contract each'.</summary>
        private void ImportDataExpand(CfgNode d)
        {
            string type = d.GetValue("type", "");
            string kind;
            string key = null, list = null;
            bool ok = VariableKinds.TryGetValue(type, out kind) && (kind == "Number" || kind == "WholeNumber" || kind == "Body" || kind == "Text") &&
                      d.Nodes.Count == 0;
            foreach (var kv in d.Values)
            {
                if (kv.Key == "type") continue;
                if (key != null || !ContractVariables.IsValidName(kv.Key) || variableNames.Contains(kv.Key)) ok = false;
                key = kv.Key;
                list = kv.Value;
            }
            var items = new List<string>();
            var match = ok && key != null ? LiteralList.Match(list.Trim()) : null;
            if (match == null || !match.Success) ok = false;
            else
            {
                foreach (var part in match.Groups[1].Value.Split(','))
                {
                    string item = part.Trim();
                    if (kind == "Text" && item.Length >= 2 && item.StartsWith("\"") && item.EndsWith("\"")) item = item.Substring(1, item.Length - 2);
                    bool literal = kind == "Body" ? IsPlainName(item) : kind == "Text" ? item.Length > 0 && item.IndexOf('"') < 0 && item.IndexOf(',') < 0 : IsNumber(item);
                    if (!literal) ok = false;
                    items.Add(item);
                }
                if (items.Count == 0) ok = false;
            }
            if (!ok)
            {
                KeepBlock(d, "DATA_EXPAND (" + type + ", one contract per value)");
                return;
            }
            var n = NewNode(ContractNodes.ContractVariable, "Contract Variable", -300, SetupY());
            var v = n.Values;
            v.AddValue("variableName", key);
            v.AddValue("type", kind);
            v.AddValue("valueMode", "OneContractEach");
            v.AddValue("values", string.Join(", ", items.ToArray()));
            v.AddValue("scope", "ThisContract");
            v.AddValue("uniqueness", "None");
            v.AddValue("genericText", "");
            v.AddValue("requirementText", "");
            variableNames.Add(key);
            variableKinds[key] = kind;
            result.Mapped.Add("Contract Variable " + key + " (" + kind + ", one contract each)");
        }

        // ------------------------------------------------------------------
        // REQUIREMENT -> requirement nodes
        // ------------------------------------------------------------------

        private static readonly HashSet<string> BodyMilestones = new HashSet<string>(StringComparer.Ordinal)
        {
            "Orbit", "Landing", "FlyBy", "Escape", "SplashDown", "SurfaceEVA", "Rendezvous", "Docking",
            "ReturnFromFlyBy", "ReturnFromOrbit", "ReturnFromSurface", "BaseConstruction",
        };

        private static readonly HashSet<string> CareerRecords = new HashSet<string>(StringComparer.Ordinal)
        {
            "FirstLaunch", "ReachSpace", "AltitudeRecord", "Spacewalk", "RunwayLanding", "KSCLanding", "FirstCrewToSurvive",
        };

        private static readonly HashSet<string> Facilities = new HashSet<string>(StringComparer.Ordinal)
        {
            "LaunchPad", "Runway", "VehicleAssemblyBuilding", "SpaceplaneHangar", "TrackingStation",
            "AstronautComplex", "MissionControl", "ResearchAndDevelopment", "Administration",
        };

        private static readonly Dictionary<string, string> RequirementGroupModes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "All", "AllOf" }, { "Any", "AnyOf" }, { "AtLeast", "AtLeast" }, { "AtMost", "AtMost" },
        };

        private readonly HashSet<string> requirementGroupNames = new HashSet<string>(StringComparer.Ordinal);

        private void ImportRequirement(CfgNode r)
        {
            if (!CanMapRequirement(r))
            {
                KeepBlock(r, "requirement " + Describe(r));
                return;
            }
            AddRequirement(r, "");
        }

        /// <summary>Whether a requirement (and, for a group, everything in it) has a node.</summary>
        private bool CanMapRequirement(CfgNode r)
        {
            string module;
            if (GroupValues(r) != null)
            {
                foreach (var c in r.Nodes) if (c.Name != "REQUIREMENT" || !CanMapRequirement(c)) return false;
                return true;
            }
            return MapRequirement(r, out module) != null;
        }

        private void AddRequirement(CfgNode r, string inGroup)
        {
            string module;
            CfgNode values = GroupValues(r);
            string groupName = null;
            if (values != null)
            {
                module = ContractNodes.RequirementGroup;
                groupName = UniqueGroupName(r.GetValue("name"));
                values.Values.Insert(0, Pair("groupName", groupName));
            }
            else
            {
                values = MapRequirement(r, out module);
            }
            var n = NewNode(module, NodeTitle(module, "Requirement"), 0, SetupY());
            n.Values.AddValue("requirementTitle", Clean(r.GetValue("title")) ?? "");
            n.Values.AddValue("inGroup", inGroup);
            string check = "Default";
            if (r.HasValue("checkOnActiveContract")) check = r.GetBool("checkOnActiveContract", false) ? "KeepChecking" : "OnlyWhenOffered";
            n.Values.AddValue("checkWhileActive", check);
            foreach (var kv in values.Values) n.Values.Values.Add(kv);
            result.Mapped.Add(NodeTitle(module, "Requirement") + " (" + r.GetValue("type") + ")" + (inGroup.Length > 0 ? " in group " + inGroup : ""));
            if (groupName != null) foreach (var c in r.Nodes) AddRequirement(c, groupName);
        }

        /// <summary>A Requirement Group's values for All/Any/AtLeast/AtMost, or null if it isn't one a group node can hold.</summary>
        private static CfgNode GroupValues(CfgNode r)
        {
            string mode;
            if (!RequirementGroupModes.TryGetValue(r.GetValue("type", ""), out mode) || r.Nodes.Count == 0) return null;
            bool counted = mode == "AtLeast" || mode == "AtMost";
            foreach (var kv in r.Values)
            {
                switch (kv.Key)
                {
                    case "name": case "type": case "title": case "checkOnActiveContract": case "invertRequirement": case "hideChildren":
                        break;
                    case "count":
                        if (!counted) return null;
                        break;
                    default:
                        return null;
                }
            }
            bool invert = r.GetBool("invertRequirement", false);
            if (invert && counted) return null;
            if (!IsBool(r.GetValue("invertRequirement") ?? "false") || !NumberOrMissing(r, "count")) return null;
            var v = new CfgNode("V");
            v.AddValue("mode", mode);
            v.AddValue("count", Whole(Number(r.GetValue("count"), 1)));
            v.AddValue("invert", invert ? "True" : "False");
            return v;
        }

        private string UniqueGroupName(string name)
        {
            string baseName = MissionConverter.SafeIdentifier(name ?? "", "Group");
            string unique = baseName;
            for (int i = 2; !requirementGroupNames.Add(unique); i++) unique = baseName + i.ToString(Inv);
            return unique;
        }

        /// <summary>The requirement node's values for a REQUIREMENT, or null if no node can hold it exactly.</summary>
        private CfgNode MapRequirement(CfgNode r, out string module)
        {
            module = null;
            if (r.Nodes.Count > 0) return null;   // nested requirements (All, Any...) stay as config
            string type = r.GetValue("type", "");
            bool invertible = true;
            var v = new CfgNode("V");
            var known = new HashSet<string>(StringComparer.Ordinal) { "name", "type", "title", "checkOnActiveContract", "invertRequirement" };

            if (type == "TechResearched" || type == "PartUnlocked" || type == "PartModuleUnlocked" || type == "PartModuleTypeUnlocked")
            {
                module = ContractNodes.RequireTech;
                string key = null, check = null;
                foreach (var k in new[] { "tech", "part", "partModule", "partModuleType" })
                {
                    if (!r.HasValue(k)) continue;
                    if (key != null) return null;
                    key = k;
                }
                if (key == null) return null;
                if (type == "TechResearched") check = key == "tech" ? "TechNode" : key == "part" ? "PartResearched" : key == "partModule" ? "PartModule" : "PartModuleType";
                else if (type == "PartUnlocked" && key == "part") check = "PartPurchased";
                else if (type == "PartModuleUnlocked" && key == "partModule") check = "PartModulePurchased";
                else if (type == "PartModuleTypeUnlocked" && key == "partModuleType") check = "PartModuleTypePurchased";
                if (check == null) return null;
                known.Add(key);
                v.AddValue("check", check);
                v.AddValue("tech", string.Join(", ", r.GetValues(key).ToArray()));
            }
            else if (type == "CompleteContract" || type == "AcceptContract")
            {
                module = ContractNodes.RequireContract;
                bool byTag = r.HasValue("tag");
                if (byTag == r.HasValue("contractType")) return null;
                known.Add(byTag ? "tag" : "contractType");
                string other = r.GetValue(byTag ? "tag" : "contractType");
                // This contract itself (e.g. a cooldown): its export is CB_name
                string own = contract.GetValue("name", "");
                if (!byTag && other == own && !own.StartsWith("CB_", StringComparison.Ordinal)) other = "CB_" + MissionConverter.SafeIdentifier(own, own);
                v.AddValue("contractType", other);
                v.AddValue("matchBy", byTag ? "ByTag" : "ByName");
                v.AddValue("state", type == "AcceptContract" ? "CurrentlyActive" : "Completed");
                if (type == "CompleteContract")
                {
                    known.Add("minCount"); known.Add("maxCount"); known.Add("cooldownDuration");
                    if (!NumberOrMissing(r, "minCount") || !NumberOrMissing(r, "maxCount")) return null;
                    v.AddValue("minCount", Whole(Number(r.GetValue("minCount"), 1)));
                    v.AddValue("maxCount", Whole(Number(r.GetValue("maxCount"), 0)));
                    double cooldown = Days(r.GetValue("cooldownDuration"), -1);
                    if (r.HasValue("cooldownDuration") && cooldown < 0) return null;
                    v.AddValue("cooldownDays", Num(Math.Max(0, cooldown)));
                }
            }
            else if (BodyMilestones.Contains(type))
            {
                module = ContractNodes.RequireBodyProgress;
                // No targetBody: the contract's own (when that's a plain name or a Body variable)
                string body = Body(r.GetValue("targetBody"));
                if (body == "") body = contractTargetBody;
                if (string.IsNullOrEmpty(body)) return null;
                known.Add("targetBody"); known.Add("checkType");
                string crew = r.GetValue("checkType", "");
                v.AddValue("progress", type);
                v.AddValue("body", body);
                v.AddValue("crew", crew == "MANNED" ? "Manned" : crew == "UNMANNED" ? "Unmanned" : "Any");
            }
            else if (type == "Reputation" || type == "Funds" || type == "Science")
            {
                module = type == "Reputation" ? ContractNodes.RequireReputation : type == "Funds" ? ContractNodes.RequireFunds : ContractNodes.RequireScience;
                invertible = type == "Science";
                string min = "min" + type, max = "max" + type;
                known.Add(min); known.Add(max);
                if (!NumberOrMissing(r, min) || !NumberOrMissing(r, max)) return null;
                if (type == "Reputation")
                {
                    v.AddValue(min, Num(Number(r.GetValue(min), -1000)));
                    v.AddValue(max, Num(Number(r.GetValue(max), 1000)));
                }
                else
                {
                    v.AddValue(min, Num(Number(r.GetValue(min), 0)));
                    v.AddValue(max, Num(Number(r.GetValue(max), 0)));
                }
            }
            else if (type == "Facility")
            {
                module = ContractNodes.RequireFacility;
                invertible = false;
                string facility = r.GetValue("facility", "");
                if (!Facilities.Contains(facility) || !NumberOrMissing(r, "minLevel") || !NumberOrMissing(r, "maxLevel")) return null;
                known.Add("facility"); known.Add("minLevel"); known.Add("maxLevel");
                v.AddValue("facility", facility);
                v.AddValue("minLevel", Whole(Number(r.GetValue("minLevel"), 1)));
                v.AddValue("maxLevel", Whole(Number(r.GetValue("maxLevel"), 0)));
            }
            else if (type == "HasAstronaut")
            {
                module = ContractNodes.RequireAstronaut;
                foreach (var k in new[] { "minExperience", "maxExperience", "minCount", "maxCount" })
                {
                    known.Add(k);
                    if (!NumberOrMissing(r, k)) return null;
                }
                known.Add("trait");
                string trait = r.GetValue("trait", "Any");
                if (trait != "Any" && trait != "Pilot" && trait != "Engineer" && trait != "Scientist" && trait != "Tourist") return null;
                v.AddValue("trait", trait);
                v.AddValue("minExperience", Whole(Number(r.GetValue("minExperience"), 0)));
                v.AddValue("maxExperience", Whole(Number(r.GetValue("maxExperience"), 5)));
                v.AddValue("minCount", Whole(Number(r.GetValue("minCount"), 1)));
                v.AddValue("maxCount", Whole(Number(r.GetValue("maxCount"), 0)));
            }
            else if (type == "Expansion")
            {
                module = ContractNodes.RequireExpansion;
                invertible = false;
                string expansion = r.GetValue("expansion", "");
                if (expansion != "MakingHistory" && expansion != "Serenity") return null;
                known.Add("expansion");
                v.AddValue("expansion", expansion == "Serenity" ? "BreakingGround" : "MakingHistory");
            }
            else if (type == "CanResearchTech")
            {
                module = ContractNodes.RequireCanResearch;
                bool part = r.HasValue("part");
                if (part == r.HasValue("tech")) return null;
                known.Add(part ? "part" : "tech");
                v.AddValue("check", part ? "Part" : "TechNode");
                v.AddValue("ids", string.Join(", ", r.GetValues(part ? "part" : "tech").ToArray()));
            }
            else if (CareerRecords.Contains(type))
            {
                module = ContractNodes.RequireRecord;
                v.AddValue("record", type);
                if (type == "AltitudeRecord")
                {
                    known.Add("minAltitude");
                    if (!NumberOrMissing(r, "minAltitude")) return null;
                    v.AddValue("minAltitude", Num(Number(r.GetValue("minAltitude"), 0)));
                }
            }
            else if (type == "PerformOrbitalSurvey")
            {
                module = ContractNodes.RequireOrbitalSurvey;
                string body = r.GetValue("targetBody");
                if (!IsPlainName(body)) return null;
                known.Add("targetBody");
                v.AddValue("body", body);
            }
            else if (type == "ValidVessel")
            {
                module = ContractNodes.RequireValidVessel;
                known.Add("vessel");
                string vessel = (r.GetValue("vessel") ?? "").Trim();
                if (vessel.Length == 0 || r.GetValues("vessel").Count > 1) return null;
                v.AddValue("vessel", vessel);
            }
            else if (type == "Expression")
            {
                module = ContractNodes.RequireExpression;
                known.Add("expression");
                string expression = r.GetValue("expression");
                if (string.IsNullOrEmpty(expression)) return null;
                v.AddValue("expression", expression);
            }
            else
            {
                return null;
            }

            foreach (var kv in r.Values) if (!known.Contains(kv.Key)) return null;
            bool invert = r.GetBool("invertRequirement", false);
            if (invert && !invertible) return null;
            if (invertible) v.AddValue("invert", invert ? "True" : "False");
            return v;
        }

        // ------------------------------------------------------------------
        // PARAMETER -> objectives
        // ------------------------------------------------------------------

        /// <summary>A parameter turned into a node: the test module, its values, and options for an Objective Options node.</summary>
        private sealed class Mapped
        {
            public string Module, Title;
            public readonly CfgNode Values = new CfgNode("V");
            /// <summary>Objective Options values (null = none).</summary>
            public CfgNode Options;
            /// <summary>Settings the node's fields can't hold (expressions...), for Objective Options' Contract Configurator values.</summary>
            public readonly List<KeyValuePair<string, string>> CcValues = new List<KeyValuePair<string, string>>();
            /// <summary>The other vessel of Docking, Not That Vessel... as the parameter names it (null = none).</summary>
            public string OtherVessel;
            /// <summary>Time Since Node: the original parameter name it counts from (null = the previous step).</summary>
            public string TimerFrom;
            public bool TimerFromStart;
        }

        /// <summary>A piece of the flow: one node, pieces done in order, or a logic group whose branches rejoin.</summary>
        private abstract class Piece { }

        private sealed class LeafPiece : Piece
        {
            public INode Node;
        }

        private sealed class ChainPiece : Piece
        {
            public readonly List<Piece> Items = new List<Piece>();
        }

        private sealed class BlockPiece : Piece
        {
            public INode Logic;
            public readonly List<Piece> Branches = new List<Piece>();
        }

        /// <summary>The node each original parameter name became (Time Since Node and behaviours refer to them).</summary>
        private readonly Dictionary<string, INode> nodeByParamName = new Dictionary<string, INode>(StringComparer.Ordinal);

        /// <summary>Time Since Node nodes still to point at the node they count from.</summary>
        private readonly List<KeyValuePair<INode, Mapped>> timerLinks = new List<KeyValuePair<INode, Mapped>>();

        private static readonly Dictionary<string, string> LogicModules = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "All", ContractNodes.AnyOrder }, { "Any", ContractNodes.AnyOf }, { "AtLeast", ContractNodes.AtLeast },
            { "AtMost", ContractNodes.AtMost }, { "None", ContractNodes.NoneOf },
        };

        private void ImportParameters()
        {
            var parameters = contract.GetNodes("PARAMETER");
            if (parameters.Count == 0)
            {
                result.Notes.Add("The contract has no objectives (PARAMETER), so the project has none either.");
                ImportBehaviours(null);
                return;
            }

            PrepareIterators(contract, "");
            PlanDurations(contract, "Contract");
            PlanVesselNames();
            PlanGeneratedOrbits();
            PlanPassengers();
            PlanWaypoints();
            PlanSpawnVessels();
            var failRules = TakeFailRules(parameters);

            // Contract Configurator's top-level parameters are all needed, in any order, except that one with
            // completeInSequence waits for those before it. So everything up to the last such parameter is one chain
            // from Start to the End; the rest are separate objectives, done whenever.
            var pieces = new List<Piece>();
            foreach (var p in parameters) pieces.Add(MapPiece(p, null));
            int lastInSequence = LastInSequence(parameters);
            int chainEnd = Math.Max(0, lastInSequence);

            var chain = InOrder(pieces, parameters, chainEnd, null);
            var freeLeaves = new List<INode>();
            var freeGroups = new List<Piece>();
            for (int i = chainEnd + 1; i < pieces.Count; i++)
            {
                var leaf = pieces[i] as LeafPiece;
                if (leaf != null) freeLeaves.Add(leaf.Node);
                else freeGroups.Add(pieces[i]);
            }

            ChainPiece root = chain;
            if (freeGroups.Count > 0)
            {
                // Separate objectives that are groups of nodes can't float free; they become branches of an All Of
                // (any vessel for each) next to the main chain.
                var all = NewBlock(ContractNodes.AnyOrder, false, "", "All of these, in any order");
                all.Branches.Add(OnePiece(chain));
                foreach (var g in freeGroups) all.Branches.Add(g);
                root = new ChainPiece();
                root.Items.Add(all);
                result.Notes.Add("The objectives are branches of an All Of node, as some of them are groups of objectives (done in any order).");
            }
            else if (pieces.Count > 1)
            {
                result.Notes.Add(lastInSequence > 0
                    ? "The objectives up to the last one with completeInSequence are one chain (in order); any after it are " +
                      "unconnected objectives (done whenever, as in the original)."
                    : "The first objective leads from Start to the End; the others are unconnected objectives (done whenever, " +
                      "as in the original). Connect them differently if you like.");
            }

            // A path can't end on a logic group (its branches need a node to rejoin at), so it ends on a Done node.
            // So does one whose last objective has a dialog box waiting for it: what's docked onto the End node
            // happens when the whole contract is completed, which isn't the same moment if there's anything else to do.
            var lastLeaf = LastPiece(root) as LeafPiece;
            if (lastLeaf == null || DialogWaitsFor(lastLeaf.Node)) root.Items.Add(new LeafPiece { Node = DoneNode() });

            AddEmptyBranches(root);
            start.To.Add(Entry(root));
            Connect(root, null);
            ResolveWaypointReveals();
            ImportBehaviours(nodes.Find(n => n.End && !n.Fail));
            Place(root, 300, 0);
            PlaceDocked(start);

            // The separate objectives below, four to a row
            float y = Height(root) + 100;
            for (int row = 0; row * 4 < freeLeaves.Count; row++)
            {
                float rowHeight = 0;
                for (int i = row * 4; i < Math.Min(freeLeaves.Count, row * 4 + 4); i++)
                {
                    freeLeaves[i].X = 300 + Column * (i % 4);
                    freeLeaves[i].Y = y;
                    PlaceDocked(freeLeaves[i]);
                    rowHeight = Math.Max(rowHeight, NodeHeight + DockedHeight * freeLeaves[i].Docked.Count);
                }
                y += rowHeight + 50;
            }

            // The fail rules below them
            for (int i = 0; i < failRules.Count; i++)
            {
                failRules[i].X = 300 + Column * (i % 4);
                failRules[i].Y = y + (NodeHeight + DockedHeight + 50) * (i / 4);
                PlaceDocked(failRules[i]);
            }

            ResolveTimerLinks();
            AttachRepeats();
            foreach (var r in passengerRecoveryNodes)
                if (passengerNode != null) r.Values.SetValue("passengersNode", passengerNode.Id);
        }

        // ---- repeats (ITERATOR)

        /// <summary>Parameters (by their place in the contract, e.g. "0/2") whose ITERATOR stays as config.</summary>
        private readonly HashSet<string> rawIterators;
        /// <summary>Repeated parameters and their ITERATOR (taken out of them, for a Repeat for Each node).</summary>
        private readonly Dictionary<CfgNode, CfgNode> iterators = new Dictionary<CfgNode, CfgNode>();
        private readonly Dictionary<CfgNode, string> iteratorPaths = new Dictionary<CfgNode, string>();
        /// <summary>The ITERATORs whose parameter didn't become a node of its own (the import is done again, keeping them).</summary>
        private readonly List<string> unmappedIterators = new List<string>();
        private readonly Dictionary<CfgNode, INode> nodeByParam = new Dictionary<CfgNode, INode>();
        private readonly HashSet<INode> logicNodes = new HashSet<INode>();

        /// <summary>Repeat for Each's list for each ITERATOR type.</summary>
        private static readonly Dictionary<string, string> RepeatOverTypes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "CelestialBody", "Bodies" }, { "Biome", "Biomes" }, { "ScienceSubject", "ScienceSubjects" }, { "Kerbal", "Kerbals" },
            { "VesselIdentifier", "Vessels" }, { "int", "Numbers" }, { "ExperimentSituations", "Situations" },
        };

        /// <summary>Settings a repeat can't be named after (as in MissionConverter).</summary>
        private static readonly HashSet<string> RepeatReserved = new HashSet<string>(StringComparer.Ordinal)
        {
            "name", "type", "title", "notes", "define", "optional", "hidden", "completedMessage", "disableOnStateChange",
            "iteratorCount", "rewardFunds", "rewardScience", "rewardReputation", "failureFunds", "failureReputation",
            "completeInSequence", "hideChildren",
        };

        private static readonly HashSet<string> GroupTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "VesselParameterGroup", "All", "Any", "AtLeast", "AtMost", "None", "Sequence",
        };

        /// <summary>
        /// Takes each ITERATOR (one item list, of a type Repeat for Each has) out of its parameter, to become a Repeat for
        /// Each node docked onto the parameter's node. The item is @name in the parameter, @../name one parameter further
        /// in and so on; the export works the levels out again, so they're all written @name.
        /// </summary>
        private void PrepareIterators(CfgNode parent, string path)
        {
            var children = parent.GetNodes("PARAMETER");
            for (int i = 0; i < children.Count; i++)
            {
                var p = children[i];
                string here = path.Length == 0 ? i.ToString(Inv) : path + "/" + i.ToString(Inv);
                var its = p.GetNodes("ITERATOR");
                if (its.Count == 1 && !rawIterators.Contains(here))
                {
                    var it = its[0];
                    string key = null;
                    bool ok = it.Nodes.Count == 0 && RepeatOverTypes.ContainsKey((it.GetValue("type") ?? "").Trim());
                    foreach (var kv in it.Values)
                    {
                        if (kv.Key == "type") continue;
                        if (key != null) ok = false;
                        key = kv.Key;
                    }
                    if (ok && key != null && ContractVariables.IsValidName(key) && Representable(it.Values))
                    {
                        p.Nodes.Remove(it);
                        // A setting that's just the item (e.g. targetBody = @targetLanding), and nothing else uses the item:
                        // the repeat is named after the setting instead, so it sets it (as the export does for a repeat
                        // named after a setting), and the node doesn't need to hold @targetLanding. (When something else
                        // uses it, e.g. maxAltitude = @targetFlyby.SpaceAltitudeThreshold(), the name stays: @targetBody
                        // there would be ReachState's own targetBody setting, a list.)
                        var uses = new Regex(@"(?<![\w/@.])@(?:\.\./)*" + Regex.Escape(key) + @"(?![\w/:])");
                        string setting = null;
                        foreach (var kv in p.Values)
                        {
                            if (kv.Key != key && (kv.Value ?? "").Trim() == "@" + key && ContractVariables.IsValidName(kv.Key) &&
                                !RepeatReserved.Contains(kv.Key) && p.GetValues(kv.Key).Count == 1)
                            {
                                setting = kv.Key;
                                break;
                            }
                        }
                        if (setting != null && CountUses(p, uses) > 1) setting = null;
                        var reference = new Regex(@"(?<![\w/@.])@(?:\.\./)" + (setting != null ? "*" : "+") + Regex.Escape(key) + @"(?![\w/:])");
                        if (setting != null)
                        {
                            p.Values.RemoveAll(x => x.Key == setting);
                            var renamed = new CfgNode("ITERATOR");
                            foreach (var kv in it.Values) renamed.AddValue(kv.Key == key ? setting : kv.Key, kv.Value);
                            it = renamed;
                            key = setting;
                        }
                        NormaliseRepeatReferences(p, reference, "@" + key);
                        iterators[p] = it;
                        iteratorPaths[p] = here;
                    }
                }
                PrepareIterators(p, here);
            }
        }

        private static int CountUses(CfgNode n, Regex uses)
        {
            int count = 0;
            foreach (var kv in n.Values) if (kv.Value != null) count += uses.Matches(kv.Value).Count;
            foreach (var c in n.Nodes) count += CountUses(c, uses);
            return count;
        }

        private static void NormaliseRepeatReferences(CfgNode n, Regex reference, string to)
        {
            for (int i = 0; i < n.Values.Count; i++)
            {
                var kv = n.Values[i];
                if (kv.Value == null || kv.Value.IndexOf('@') < 0) continue;
                string v = reference.Replace(kv.Value, to);
                if (v != kv.Value) n.Values[i] = new KeyValuePair<string, string>(kv.Key, v);
            }
            foreach (var c in n.Nodes) NormaliseRepeatReferences(c, reference, to);
        }

        /// <summary>
        /// A Repeat for Each node for each ITERATOR taken out, docked onto its parameter's node: a group's logic node, or
        /// the objective's own node. Any other outcome (the parameter is part of another node) can't hold it, so the
        /// contract is imported again with that ITERATOR left in its parameter, as config.
        /// </summary>
        private void AttachRepeats()
        {
            foreach (var kv in iterators)
            {
                var p = kv.Key;
                var it = kv.Value;
                INode n;
                nodeByParam.TryGetValue(p, out n);
                bool group = GroupTypes.Contains(p.GetValue("type", ""));
                // (a Custom Objective holds the parameter as written, group or not)
                bool custom = n != null && n.Module == ContractNodes.CustomParameter;
                if (n == null || (!custom && (group ? !logicNodes.Contains(n) : logicNodes.Contains(n))))
                {
                    unmappedIterators.Add(iteratorPaths[p]);
                    continue;
                }
                string itemType = it.GetValue("type").Trim();
                string over = RepeatOverTypes[itemType];
                string key = null, list = null;
                foreach (var v in it.Values) if (v.Key != "type") { key = v.Key; list = (v.Value ?? "").Trim(); }

                var r = NewNode(ContractNodes.RepeatForEach, "Repeat for Each", 0, 0);
                var d = r.Values;
                d.AddValue("eachName", key);
                d.AddValue("over", over);
                d.AddValue("bodies", "Expression");
                d.AddValue("biomes", "Expression");
                d.AddValue("body", "Kerbin");
                d.AddValue("values", "");
                d.AddValue("expression", list);
                // A repeated objective in a vessel group: one vessel does every copy (the group's)
                d.AddValue("eachBy", (!group || custom) && IsInVesselGroup(p) ? "SameVessel" : "AnyVessel");
                d.AddValue("eachTitle", "");
                Dock(r, n);
                if (!group || custom) KeepUpdatingLikeOriginal(new LeafPiece { Node = n }, p);
                result.Mapped.Add("Repeat for Each " + key + " (" + itemType + ") on " + Describe(p));
            }
        }

        private bool IsInVesselGroup(CfgNode p)
        {
            var parent = FindParent(contract, p);
            return parent != null && parent.GetValue("type") == "VesselParameterGroup";
        }

        private static CfgNode FindParent(CfgNode n, CfgNode child)
        {
            foreach (var c in n.Nodes)
            {
                if (c == child) return n;
                var found = FindParent(c, child);
                if (found != null) return found;
            }
            return null;
        }

        // ---- passengers

        /// <summary>The Carry Passengers settings for the contract's SpawnPassengers (null = not mapped).</summary>
        private CfgNode passengerValues;
        private CfgNode passengerBehaviour;
        /// <summary>The Kerbals SpawnPassengers names (its kerbal value), or null for a number of them.</summary>
        private string passengerKerbals;
        private int passengerParameterCount;
        private readonly HashSet<CfgNode> mappedPassengerParameters = new HashSet<CfgNode>();
        private INode passengerNode;
        private readonly List<INode> passengerRecoveryNodes = new List<INode>();

        private bool PassengersPartlyMapped
        {
            get { return passengerValues != null && mappedPassengerParameters.Count != passengerParameterCount; }
        }

        private static readonly HashSet<string> PassengerTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "Tourist", "Crew", "Applicant", "Unowned",
        };

        /// <summary>
        /// A Carry Passengers node is a SpawnPassengers and the HasPassengers for its passengers. HasPassengers and
        /// RecoverKerbal without Kerbals of their own mean every Kerbal the contract spawns, so the passengers become a
        /// node only when the contract has one SpawnPassengers, nothing else that spawns Kerbals (SpawnKerbal,
        /// SpawnVessel), and one HasPassengers.
        /// </summary>
        private void PlanPassengers()
        {
            if (!allowPassengers) return;
            var behaviours = contract.GetNodes("BEHAVIOUR");
            var spawns = behaviours.FindAll(b => b.GetValue("type") == "SpawnPassengers");
            if (spawns.Count != 1) return;
            if (behaviours.Exists(b => b.GetValue("type") == "SpawnKerbal" || b.GetValue("type") == "SpawnVessel")) return;
            var spawn = spawns[0];
            if (spawn.Nodes.Count > 0) return;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in spawn.Values)
            {
                if (!seen.Add(kv.Key)) return;
                switch (kv.Key)
                {
                    case "name": case "type": case "count": case "kerbal": case "kerbalType": case "removePassengers": break;
                    default: return;
                }
            }
            var reaching = new List<CfgNode>();
            FindParameters(contract, "HasPassengers", reaching);
            if (reaching.Count != 1) return;

            string type = (spawn.GetValue("kerbalType") ?? "Tourist").Trim();
            string remove = (spawn.GetValue("removePassengers") ?? "true").Trim();
            if (!PassengerTypes.Contains(type) || !IsBool(remove)) return;
            var v = new CfgNode("V");
            string kerbal = (spawn.GetValue("kerbal") ?? "").Trim();
            if (kerbal.Length > 0)
            {
                // The Kerbals named: a variable as it is; an expression (e.g. NewKerbal(Male, "Tito Kerman")) in a Kerbal variable
                string reference = ContractVariables.ReferenceName(kerbal);
                string kerbals;
                if (reference != null && kerbal == "@/" + reference) kerbals = kerbal;
                else
                {
                    if (!Representable(new List<KeyValuePair<string, string>> { Pair("kerbal", kerbal) })) return;
                    string name = "passengers";
                    for (int i = 2; variableNames.Contains(name); i++) name = "passengers" + i.ToString(Inv);
                    var n = NewNode(ContractNodes.ContractVariable, "Contract Variable", -300, SetupY());
                    var d = n.Values;
                    d.AddValue("variableName", name);
                    d.AddValue("type", "Kerbal");
                    d.AddValue("valueMode", "Expression");
                    d.AddValue("expression", kerbal);
                    d.AddValue("scope", "ThisContract");
                    d.AddValue("uniqueness", "None");
                    d.AddValue("genericText", "");
                    d.AddValue("requirementText", "");
                    variableNames.Add(name);
                    variableKinds[name] = "Kerbal";
                    kerbals = "@/" + name;
                    result.Mapped.Add("Contract Variable " + name + " (Kerbal): the passengers " + kerbal);
                }
                v.AddValue("count", "1");
                v.AddValue("kerbalType", type);
                v.AddValue("kerbals", kerbals);
                passengerKerbals = kerbal;
            }
            else
            {
                // A number of them. Contract Configurator makes passengers it generates tourists, whatever kerbalType says.
                string count = (spawn.GetValue("count") ?? "1").Trim();
                if (!Representable(new List<KeyValuePair<string, string>> { Pair("count", count) })) return;
                v.AddValue("count", count);
                v.AddValue("kerbalType", "Tourist");
                if (type != "Tourist")
                    result.Notes.Add("Carry Passengers: the passengers are tourists, as in the original (Contract Configurator makes passengers " +
                                     "it generates from a number tourists; its kerbalType = " + type + " only applies to Kerbals it's given).");
            }
            v.AddValue("trait", "Any");
            v.AddValue("names", "");
            v.AddValue("removePassengers", ParseBool(remove) ? "True" : "False");
            passengerValues = v;
            passengerBehaviour = spawn;
            passengerParameterCount = reaching.Count;
        }

        /// <summary>
        /// Whether a HasPassengers or RecoverKerbal is about all the passengers: no Kerbals of its own (or the same ones
        /// SpawnPassengers names), from the first one, all of them.
        /// </summary>
        private bool CountsAllPassengers(CfgNode p, HashSet<string> known)
        {
            known.Add("index"); known.Add("count"); known.Add("kerbal");
            var kerbals = p.GetValues("kerbal");
            if (kerbals.Count > 1) return false;
            if (kerbals.Count == 1 && (passengerKerbals == null || kerbals[0].Trim() != passengerKerbals)) return false;
            if ((p.GetValue("index") ?? "0").Trim() != "0") return false;
            string count = (p.GetValue("count") ?? "0").Trim();
            return count == "0" || (passengerKerbals == null && count == passengerValues.GetValue("count"));
        }

        // ---- fail rules (KerbalDeaths, VesselNotDestroyed)

        private static readonly HashSet<string> FailRuleGroupKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "name", "type", "title", "completeInSequence", "disableOnStateChange", "hideChildren",
        };

        /// <summary>
        /// Contract packs often end with a group like "safely": an All holding only VesselNotDestroyed and KerbalDeaths,
        /// with completeInSequence, as the last objective. Those are met from the start and fail the contract if the
        /// vessel is lost or someone dies before the end, which is what the Contract Builder's fail rules do: a Vessel
        /// Lost or Kerbal Killed node on a branch from Start that ends the contract in failure, watched the whole time. So such
        /// a group becomes one such node per rule (its own title, and the settings the node has no field for, in a
        /// docked Objective Options), and is taken out of the objectives.
        /// </summary>
        private List<INode> TakeFailRules(List<CfgNode> parameters)
        {
            var made = new List<INode>();
            if (parameters.Count < 2) return made;
            // (the last step of the chain; objectives after it without completeInSequence are done whenever)
            int index = parameters.FindLastIndex(p => (p.GetValue("completeInSequence") ?? "").Trim().ToLowerInvariant() == "true");
            if (index < 1) return made;
            var last = parameters[index];
            var rules = new List<CfgNode>();
            if (!FailRuleLeaves(last, rules) || rules.Count == 0) return made;

            parameters.RemoveAt(index);
            if (index < parameters.Count)
                result.Notes.Add("The fail rules (VesselNotDestroyed, KerbalDeaths) were the chain's last step, so in the original they stop " +
                                 "being watched once the steps before them are done, while the objectives after the chain may still be " +
                                 "open. As failure branches they're watched until the contract is completed.");
            foreach (var rule in rules)
            {
                bool vesselRule = rule.GetValue("type") == "VesselNotDestroyed";
                string title = Clean(rule.GetValue("title"));
                var n = NewNode(vesselRule ? "TestVesselStateCrashed" : "TestKerbalKilled", title ?? (vesselRule ? "Vessel Lost" : "Kerbal Killed"), 0, 0);
                n.End = true;
                n.Fail = true;
                // (a failure branch from Start: watched from acceptance)
                start.To.Add(n);
                var cc = new List<KeyValuePair<string, string>>();
                if (vesselRule)
                {
                    string vessel = (rule.GetValue("vessel") ?? "").Trim();
                    n.Values.AddValue("vesselID", vessel.Length > 0 ? ResolveVessel(vessel, false) : "0");
                    n.Values.AddValue("locationChoice", "anyData");
                }
                else
                {
                    n.Values.AddValue("kerbalName", "");
                    // (whose deaths count: the Kerbals named, or those who were aboard the vessel; how many may die)
                    foreach (var kv in rule.Values)
                        if (kv.Key == "vessel" || kv.Key == "kerbal" || kv.Key == "countMax") cc.Add(Pair(kv.Key, kv.Value.Trim()));
                }
                CfgNode options;
                AddOptions(rule, out options, cc);
                DockOptions(n, options, cc);
                Remember(rule, n);
                made.Add(n);
                result.Mapped.Add((vesselRule ? "Vessel Lost" : "Kerbal Killed") + " fail rule (" + Describe(rule) + ")");
            }
            string groupTitle = Clean(last.GetValue("title"));
            if (last.GetValue("type") == "All")
                result.Notes.Add("The last objective" + (groupTitle != null ? " ('" + groupTitle + "')" : "") + " only held fail rules (VesselNotDestroyed, " +
                                 "KerbalDeaths), so it became failure branches from Start (Vessel Lost / Kerbal Killed, Fail end): they're " +
                                 "watched from acceptance to completion, as in the original.");
            return made;
        }

        /// <summary>The fail rules of a parameter that is one (or an All of only them), or false if it holds anything else.</summary>
        private bool FailRuleLeaves(CfgNode p, List<CfgNode> rules)
        {
            if (iterators.ContainsKey(p) || p.GetNode("ITERATOR") != null || !Representable(p.Values)) return false;
            string type = p.GetValue("type") ?? "";
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (type == "All")
            {
                foreach (var kv in p.Values) if (!FailRuleGroupKeys.Contains(kv.Key) || !seen.Add(kv.Key)) return false;
                if (p.Nodes.Count == 0) return false;
                foreach (var c in p.Nodes) if (c.Name != "PARAMETER" || !FailRuleLeaves(c, rules)) return false;
                return true;
            }
            if (p.Nodes.Count > 0) return false;
            if (type == "VesselNotDestroyed")
            {
                foreach (var kv in p.Values)
                {
                    switch (kv.Key)
                    {
                        case "name": case "type": case "title": case "hidden": case "hideChildren": case "completeInSequence": break;
                        case "vessel": if (!CanResolveVessel(kv.Value.Trim(), false)) return false; break;
                        default: return false;
                    }
                    if (!seen.Add(kv.Key)) return false;
                }
            }
            else if (type == "KerbalDeaths")
            {
                foreach (var kv in p.Values)
                {
                    switch (kv.Key)
                    {
                        case "name": case "type": case "title": case "hidden": case "hideChildren": case "completeInSequence":
                        case "vessel": case "countMax": break;
                        case "kerbal": continue;
                        default: return false;
                    }
                    if (!seen.Add(kv.Key)) return false;
                }
            }
            else return false;
            foreach (var key in new[] { "hidden", "hideChildren" })
                if (p.HasValue(key) && !IsBool(p.GetValue(key))) return false;
            rules.Add(p);
            return true;
        }

        // ---- spawned vessels

        /// <summary>Vessels the Spawn Vessel nodes spawn, by their name in the contract: the vessel picker id (persistentId).</summary>
        private readonly Dictionary<string, string> spawnedVessels = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<CfgNode> mappedSpawnBehaviours = new HashSet<CfgNode>();
        private readonly Random persistentIds = new Random();

        private static readonly Regex PartOrPath = new Regex(@"^[A-Za-z0-9_.\-/ ]+$");
        private static readonly HashSet<string> SpawnVesselTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "Ship", "Station", "Base", "Lander", "Rover", "Probe", "Relay", "Plane", "Debris", "SpaceObject", "DroppedPart", "Unknown",
        };
        private static readonly string[] OrbitKeys = { "SMA", "ECC", "INC", "LPE", "LAN", "MNA", "EPH", "REF" };

        /// <summary>
        /// Each VESSEL of a SpawnVessel behaviour becomes a stock Spawn Vessel node docked onto Start (Player Built, so it
        /// needs no craft in the project) and a Spawn Options node with the part or the other mod's craft file, the
        /// name, owner, type and flag; what neither node holds (a body or orbit worked out from an expression, an
        /// orbit block of expressions, other keys) goes into Spawn Options' Contract Configurator values. Objectives
        /// naming the vessel then pick the Spawn Vessel node. A behaviour stays as config if it spawns at another time
        /// (a CONDITION), has a VESSEL with crew or other blocks, or expressions use it by name.
        /// </summary>
        private void PlanSpawnVessels()
        {
            foreach (var b in contract.GetNodes("BEHAVIOUR"))
            {
                if (b.GetValue("type") != "SpawnVessel") continue;
                var planned = PlanSpawnVessel(b);
                if (planned == null) continue;
                mappedSpawnBehaviours.Add(b);
                foreach (var v in planned)
                {
                    string name = v.Key;
                    var spawn = v.Value[0];
                    var options = v.Value[1];
                    var n = NewNode("ActionCreateVessel", IsPlainVesselName(name) ? name : "Spawn Vessel", 0, 0);
                    string id;
                    do id = ((uint)persistentIds.Next(1, int.MaxValue)).ToString(Inv); while (spawnedVessels.ContainsValue(id));
                    spawn.SetValue("persistentId", id);
                    n.Values.Nodes.Add(spawn);
                    Dock(n, start);
                    var o = NewNode(ContractNodes.SpawnOptions, "Spawn Options", -300, SetupY());
                    o.Values.AddValue("spawnNode", n.Id);
                    foreach (var kv in options.Values) o.Values.AddValue(kv.Key, kv.Value);
                    foreach (var c in options.Nodes) o.Values.Nodes.Add(c);
                    if (!spawnedVessels.ContainsKey(name)) spawnedVessels[name] = id;
                    result.Mapped.Add("Spawn Vessel " + name + " (with Spawn Options)");
                }
            }
        }

        /// <summary>A SpawnVessel's vessels: name → [VESSELSITUATION, Spawn Options values], or null to keep it as config.</summary>
        private List<KeyValuePair<string, CfgNode[]>> PlanSpawnVessel(CfgNode b)
        {
            string behaviourName = (b.GetValue("name") ?? "").Trim();
            if (behaviourName.Length > 0 && UsesName(contract, b, behaviourName)) return null;
            string defer = null;
            foreach (var kv in b.Values)
            {
                if (kv.Key == "name" || kv.Key == "type") continue;
                if (kv.Key != "deferVesselCreation" || defer != null) return null;
                defer = (kv.Value ?? "").Trim();
            }
            var result = new List<KeyValuePair<string, CfgNode[]>>();
            foreach (var vessel in b.Nodes)
            {
                if (vessel.Name != "VESSEL") return null;
                var planned = PlanSpawnedVessel(vessel, defer);
                if (planned == null) return null;
                result.Add(planned.Value);
            }
            return result.Count > 0 ? result : null;
        }

        private KeyValuePair<string, CfgNode[]>? PlanSpawnedVessel(CfgNode vessel, string defer)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in vessel.Values) if (!seen.Add(kv.Key)) return null;
            if (!Representable(vessel.Values)) return null;
            CfgNode orbitBlock = null;
            foreach (var c in vessel.Nodes)
            {
                if (c.Name != "ORBIT" || orbitBlock != null || c.Nodes.Count > 0 || !Representable(c.Values)) return null;
                orbitBlock = c;
            }
            Func<string, string> get = key => vessel.HasValue(key) ? (vessel.GetValue(key) ?? "").Trim() : null;
            string name = get("name");
            if (string.IsNullOrEmpty(name)) return null;
            string part = get("craftPart"), craft = get("craftURL");
            if ((part == null) == (craft == null)) return null;
            if (!PartOrPath.IsMatch(part ?? craft)) return null;

            var options = new CfgNode("O");
            var cc = new CfgNode(ContractNodes.CcValuesNode);
            var used = new HashSet<string>(StringComparer.Ordinal) { "name", "craftPart", "craftURL" };
            options.AddValue("kerbalVariable", "");
            options.AddValue("vesselName", name);

            // Owner: Contract Configurator's default is not the player's
            string owned = get("owned") ?? "false";
            used.Add("owned");
            if (IsBool(owned)) options.AddValue("owner", ParseBool(owned) ? "Player" : "NotPlayer");
            else { options.AddValue("owner", "Player"); cc.AddValue("owned", owned); }
            string type = get("vesselType");
            used.Add("vesselType");
            if (type != null && !SpawnVesselTypes.Contains(type)) { cc.AddValue("vesselType", type); type = null; }
            options.AddValue("vesselType", type ?? "Default");
            options.AddValue("singlePart", part ?? "");
            options.AddValue("craftFile", craft ?? "");
            string flag = get("flagURL");
            used.Add("flagURL");
            if (flag != null && !PartOrPath.IsMatch(flag)) { cc.AddValue("flagURL", flag); flag = null; }
            options.AddValue("flag", flag ?? "");
            options.AddValue("randomCrew", "0");
            foreach (var key in new[] { "height", "heading", "pitch", "roll" })
            {
                used.Add(key);
                string value = get(key);
                double d;
                if (value == null) options.AddValue(key, "0");
                else if (double.TryParse(value, NumberStyles.Float, Inv, out d)) options.AddValue(key, Num(d));
                else { options.AddValue(key, "0"); cc.AddValue(key, value); }
            }

            // Where: an orbit (a block of numbers, a block of expressions, or an expression), or landed
            string body = get("targetBody");
            used.Add("targetBody");
            bool plainBody = body != null && PlainBodyName.IsMatch(body);
            var situation = new CfgNode("VESSELSITUATION");
            situation.AddValue("ship", name);
            situation.AddValue("vesselDescription", "");
            situation.AddValue("playerCreated", "True");
            situation.AddValue("persistentId", "0");
            situation.AddValue("craftFile", "");
            situation.AddValue("focusonSpawn", "False");
            situation.AddValue("launched", "False");
            situation.AddValue("readyToLaunch", "False");
            situation.AddValue("autoGenerateCrew", "False");
            var location = situation.AddNode("LOCATION");
            var ground = new CfgNode("GROUNDPOINT");
            ground.AddValue("bodyName", "Kerbin");
            ground.AddValue("gizmoIcon", "Rocket");
            ground.AddValue("lat", "0");
            ground.AddValue("lon", "0");
            ground.AddValue("alt", "0");
            ground.AddValue("rot", "0,0,0");
            ground.AddValue("splashed", "False");
            var orbit = new CfgNode("ORBIT");
            foreach (var key in OrbitKeys) orbit.AddValue(key, key == "SMA" ? "700000" : key == "REF" ? "1" : "0");
            orbit.AddValue("editorRotation", "230");
            options.AddValue("place", "");
            options.AddValue("offset", "0, 0, 0");

            string orbitExpression = get("ORBIT");
            used.Add("ORBIT");
            if (orbitBlock != null || orbitExpression != null)
            {
                if (orbitBlock != null && orbitExpression != null) return null;
                location.AddValue("sit", "ORBITING");
                if (orbitBlock != null)
                {
                    foreach (var kv in orbitBlock.Values) if (Array.IndexOf(OrbitKeys, kv.Key) < 0) return null;
                    var values = new List<string>();
                    bool numbers = true;
                    foreach (var key in OrbitKeys)
                    {
                        string value = (orbitBlock.GetValue(key) ?? "").Trim();
                        if (value.Length == 0) return null;
                        double d;
                        if (!double.TryParse(value, NumberStyles.Float, Inv, out d)) numbers = false;
                        values.Add(value);
                    }
                    if (numbers) for (int i = 0; i < OrbitKeys.Length; i++) orbit.SetValue(OrbitKeys[i], values[i]);
                    // (each value of the block as it is: in one CreateOrbit([...]) list, Contract Configurator can't
                    // read some expressions, e.g. a ? : inside it)
                    else for (int i = 0; i < OrbitKeys.Length; i++) cc.AddValue("ORBIT." + OrbitKeys[i], values[i]);
                }
                else cc.AddValue("ORBIT", orbitExpression);
                // (its own body overrides the orbit's REF; none means the contract's target body)
                cc.AddValue("targetBody", body ?? "@/targetBody");
            }
            else
            {
                location.AddValue("sit", "LANDED");
                string city = get("pqsCity");
                used.Add("pqsCity");
                if (city != null)
                {
                    if (!PartOrPath.IsMatch(city) || city.Contains("/")) return null;
                    options.SetValue("place", (plainBody ? body : "Kerbin") + "|" + city);
                    string offset = get("pqsOffset");
                    used.Add("pqsOffset");
                    if (offset != null)
                    {
                        var parts = offset.Split(',');
                        double d;
                        bool numbers = parts.Length == 3;
                        foreach (var x in parts) if (!double.TryParse(x.Trim(), NumberStyles.Float, Inv, out d)) numbers = false;
                        if (numbers) options.SetValue("offset", offset);
                        else cc.AddValue("pqsOffset", offset);
                    }
                }
                else
                {
                    string lat = get("lat"), lon = get("lon");
                    used.Add("lat"); used.Add("lon");
                    if (lat == null || lon == null) return null;
                    double d;
                    if (double.TryParse(lat, NumberStyles.Float, Inv, out d)) ground.SetValue("lat", Num(d)); else cc.AddValue("lat", lat);
                    if (double.TryParse(lon, NumberStyles.Float, Inv, out d)) ground.SetValue("lon", Num(d)); else cc.AddValue("lon", lon);
                    if (plainBody) ground.SetValue("bodyName", body);
                }
                if (body == null) cc.AddValue("targetBody", "@/targetBody");
                else if (!plainBody) cc.AddValue("targetBody", body);
            }
            location.AddValue("launchSite", "LaunchPad");
            location.AddValue("facility", "VAB");
            location.AddValue("brakesOn", "True");
            location.AddNode(ground);
            location.AddNode(orbit);
            situation.AddNode("MODULES");

            // Anything else as it is
            foreach (var kv in vessel.Values) if (!used.Contains(kv.Key)) cc.AddValue(kv.Key, kv.Value.Trim());
            if (defer != null) cc.AddValue("deferVesselCreation", defer);
            if (cc.Values.Count > 0) options.AddNode(cc);
            return new KeyValuePair<string, CfgNode[]>(name, new[] { situation, options });
        }

        // ---- waypoints

        /// <summary>The Specify Waypoint nodes, by the waypoint's number (VisitWaypoint's index), or null if the waypoints stay as config.</summary>
        private List<INode> waypointNodeList;
        /// <summary>Waypoints shown after an objective: the parameter's name, resolved once the objectives are nodes.</summary>
        private readonly List<KeyValuePair<INode, string>> waypointReveals = new List<KeyValuePair<INode, string>>();
        /// <summary>A waypoint is shown after an objective that didn't become a node, so the import is done again without them.</summary>
        private bool waypointsPartlyMapped;

        private static readonly HashSet<string> WaypointIcons = new HashSet<string>(StringComparer.Ordinal)
        {
            "marker", "custom", "report", "thermometer", "pressure", "seismic", "gravity", "sample", "eva", "balloon", "dish",
            "vessel", "runway", "launchsite", "ksc", "default",
        };

        private static readonly Regex PlainBodyName = new Regex(@"^[A-Za-z][A-Za-z0-9_' -]*$");

        /// <summary>
        /// The WaypointGenerators' waypoints become Specify Waypoint nodes, made in order so they keep their numbers: VisitWaypoint
        /// (and RANDOM_WAYPOINT_NEAR) find waypoints by their place in all the WaypointGenerators' waypoints together, and
        /// the export lists the Specify Waypoint nodes' waypoints first, in node order. A waypoint with a count becomes that many
        /// nodes, which is what Contract Configurator makes of it. All of them become nodes, or none do.
        /// </summary>
        private void PlanWaypoints()
        {
            if (!allowWaypoints) return;
            var generators = contract.GetNodes("BEHAVIOUR").FindAll(b => b.GetValue("type") == "WaypointGenerator");
            if (generators.Count == 0) return;

            // Expressions can use a WaypointGenerator by its name (@/Sites.Waypoints()): the export has one list of
            // waypoints, which can have that name, so only one such name can be kept.
            string listName = "";
            foreach (var generator in generators)
            {
                string name = (generator.GetValue("name") ?? "").Trim();
                if (name.Length == 0 || !UsesName(contract, generator, name)) continue;
                if (generators.Count > 1 || !Regex.IsMatch(name, "^[A-Za-z_][A-Za-z0-9_]*$")) return;
                listName = name;
            }

            var planned = new List<CfgNode>();
            var nears = new List<int>();
            var reveals = new List<string>();
            foreach (var generator in generators)
            {
                foreach (var kv in generator.Values) if (kv.Key != "name" && kv.Key != "type") return;
                int first = planned.Count;
                foreach (var w in generator.Nodes)
                {
                    int count, near;
                    string reveal;
                    var v = PlanWaypoint(w, first, out count, out near, out reveal);
                    if (v == null) return;
                    for (int i = 0; i < count; i++)
                    {
                        planned.Add(v);
                        nears.Add(near);
                        reveals.Add(reveal);
                    }
                }
            }
            for (int i = 0; i < nears.Count; i++) if (nears[i] >= planned.Count || nears[i] == i) return;

            waypointNodeList = new List<INode>();
            for (int i = 0; i < planned.Count; i++)
            {
                string name = planned[i].GetValue("waypointName");
                var n = NewNode(ContractNodes.Waypoint, string.IsNullOrEmpty(name) || name.IndexOf('@') >= 0 ? "Specify Waypoint" : name, -300, SetupY());
                foreach (var kv in planned[i].Values) n.Values.AddValue(kv.Key, kv.Value);
                n.Values.AddValue("listName", listName);
                waypointNodeList.Add(n);
                if (reveals[i] != null) waypointReveals.Add(new KeyValuePair<INode, string>(n, reveals[i]));
            }
            for (int i = 0; i < nears.Count; i++)
                if (nears[i] >= 0) waypointNodeList[i].Values.SetValue("nearWaypoint", waypointNodeList[nears[i]].Id);
            result.Mapped.Add(planned.Count == 1 ? "1 waypoint (a Specify Waypoint node)" : planned.Count.ToString(Inv) + " waypoints (Specify Waypoint nodes)");
        }

        /// <summary>
        /// A waypoint's Specify Waypoint node settings, or null if it can't be one. <paramref name="near"/>: the number of the
        /// waypoint it's near (in all the waypoints), or -1.
        /// </summary>
        private CfgNode PlanWaypoint(CfgNode w, int generatorStart, out int count, out int near, out string reveal)
        {
            count = 1; near = -1; reveal = null;
            if (w.Nodes.Count > 0) return null;
            var keys = new HashSet<string>(StringComparer.Ordinal) { "name", "targetBody", "altitude", "icon", "hidden", "parameter" };
            string kind;
            switch (w.Name)
            {
                case "WAYPOINT": kind = "Fixed"; keys.UnionWith(new[] { "latitude", "longitude", "underwater" }); break;
                case "PQS_CITY": kind = "KnownPlace"; keys.UnionWith(new[] { "pqsCity", "pqsOffset" }); break;
                case "RANDOM_WAYPOINT": kind = "Random"; keys.UnionWith(new[] { "waterAllowed", "forceEquatorial", "count" }); break;
                case "RANDOM_WAYPOINT_NEAR": kind = "RandomNear"; keys.UnionWith(new[] { "nearIndex", "minDistance", "maxDistance", "waterAllowed", "count" }); break;
                default: return null;
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in w.Values) if (!keys.Contains(kv.Key) || !seen.Add(kv.Key)) return null;
            if (!Representable(w.Values)) return null;
            Func<string, string, string> get = (key, fallback) => (w.GetValue(key) ?? fallback).Trim();

            string countText = get("count", "1");
            if (!int.TryParse(countText, NumberStyles.Integer, Inv, out count) || count < 1 || count > 20) return null;
            foreach (var key in new[] { "underwater", "waterAllowed", "forceEquatorial" }) if (!IsBool(get(key, "false"))) return null;

            var v = new CfgNode("V");
            v.AddValue("waypointName", get("name", ""));
            v.AddValue("kind", kind);

            // The body: a name, an expression, or (none) the contract's target body
            string body = get("targetBody", "");
            string place = "";
            if (kind == "KnownPlace")
            {
                string city = get("pqsCity", "");
                if (city.Length == 0 || city.IndexOf('@') >= 0 || city.IndexOf('|') >= 0) return null;
                bool plain = body.Length > 0 && PlainBodyName.IsMatch(body);
                place = (plain ? body : "Kerbin") + "|" + city;
                v.AddValue("body", "");
                v.AddValue("bodyExpression", plain ? "" : body.Length > 0 ? body : "@/targetBody");
            }
            else
            {
                bool plain = body.Length == 0 || PlainBodyName.IsMatch(body);
                v.AddValue("body", plain ? body : "");
                v.AddValue("bodyExpression", plain ? "" : body);
            }

            if (kind == "Fixed" && (!w.HasValue("latitude") || !w.HasValue("longitude"))) return null;
            v.AddValue("latitude", get("latitude", "0"));
            v.AddValue("longitude", get("longitude", "0"));
            v.AddValue("place", place.Length > 0 ? place : "Kerbin|KSC");
            v.AddValue("offset", get("pqsOffset", ""));

            v.AddValue("nearWaypoint", Guid.Empty.ToString());
            v.AddValue("nearIndex", "");
            if (kind == "RandomNear")
            {
                int index;
                string nearText = get("nearIndex", "");
                if (int.TryParse(nearText, NumberStyles.Integer, Inv, out index))
                {
                    if (index < 0) return null;
                    // (its number in its own WaypointGenerator)
                    near = generatorStart + index;
                }
                else
                {
                    // An expression: the same number in the export only if its WaypointGenerator is the first
                    if (nearText.Length == 0 || generatorStart > 0) return null;
                    v.SetValue("nearIndex", nearText);
                }
                if (!w.HasValue("maxDistance")) return null;
            }
            v.AddValue("minDistance", get("minDistance", "0"));
            v.AddValue("maxDistance", get("maxDistance", "10000"));
            // (none: a random height)
            v.AddValue("altitude", get("altitude", ""));
            v.AddValue("waterAllowed", ParseBool(get("waterAllowed", "true")) ? "True" : "False");
            v.AddValue("forceEquatorial", ParseBool(get("forceEquatorial", "false")) ? "True" : "False");
            v.AddValue("underwater", ParseBool(get("underwater", "false")) ? "True" : "False");

            string icon = get("icon", "marker");
            bool named = WaypointIcons.Contains(icon);
            v.AddValue("icon", named ? icon : "marker");
            v.AddValue("iconPath", named ? "" : icon);

            // Shown: always, after an objective (resolved once it's a node), never, or while an expression is false
            string hidden = get("hidden", "false");
            string parameter = get("parameter", "");
            string visibility = "Always";
            string hiddenExpression = "";
            if (IsBool(hidden))
            {
                if (ParseBool(hidden)) visibility = "Never";
                else if (parameter.Length > 0) { visibility = "AfterObjective"; reveal = parameter; }
            }
            else
            {
                if (parameter.Length > 0) return null;
                visibility = "Expression";
                hiddenExpression = hidden;
            }
            v.AddValue("reveal", visibility);
            v.AddValue("revealNode", Guid.Empty.ToString());
            v.AddValue("hiddenExpression", hiddenExpression);
            return v;
        }

        /// <summary>Whether an expression anywhere in the contract (outside <paramref name="except"/>) uses @name or @/name.</summary>
        private static bool UsesName(CfgNode node, CfgNode except, string name)
        {
            var pattern = new Regex(@"@/?" + Regex.Escape(name) + @"\b");
            return UsesPattern(node, except, pattern);
        }

        private static bool UsesPattern(CfgNode node, CfgNode except, Regex pattern)
        {
            foreach (var kv in node.Values) if (kv.Value != null && pattern.IsMatch(kv.Value)) return true;
            foreach (var c in node.Nodes) if (c != except && UsesPattern(c, except, pattern)) return true;
            return false;
        }

        /// <summary>Points each waypoint shown after an objective at that objective's node.</summary>
        private void ResolveWaypointReveals()
        {
            foreach (var kv in waypointReveals)
            {
                INode target;
                if (nodeByParamName.TryGetValue(kv.Value, out target)) kv.Key.Values.SetValue("revealNode", target.Id);
                else waypointsPartlyMapped = true;
            }
        }

        // ---- generated orbits

        /// <summary>The Reach Generated Orbit settings of each orbit the OrbitGenerator makes, by index (null = not mapped).</summary>
        private List<CfgNode> generatedOrbits;
        private CfgNode orbitBehaviour;
        private int orbitParameterCount;
        private readonly HashSet<CfgNode> mappedOrbitParameters = new HashSet<CfgNode>();

        /// <summary>Some ReachSpecificOrbit became a node and some didn't, so the import is done again without them.</summary>
        private bool OrbitsPartlyMapped
        {
            get { return generatedOrbits != null && mappedOrbitParameters.Count != orbitParameterCount; }
        }

        private static readonly HashSet<string> RandomOrbitTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "EQUATORIAL", "POLAR", "STATIONARY", "SYNCHRONOUS", "KOLNIYA", "TUNDRA", "RANDOM",
        };

        /// <summary>
        /// A Reach Generated Orbit node is one orbit in the OrbitGenerator and the ReachSpecificOrbit for it. So the
        /// orbits become nodes only when the contract has one OrbitGenerator whose orbits the nodes can hold, and each
        /// of its orbits is reached by exactly one ReachSpecificOrbit.
        /// </summary>
        private void PlanGeneratedOrbits()
        {
            if (!allowGeneratedOrbits) return;
            var generators = contract.GetNodes("BEHAVIOUR").FindAll(b => b.GetValue("type") == "OrbitGenerator");
            if (generators.Count != 1) return;
            var generator = generators[0];
            foreach (var kv in generator.Values) if (kv.Key != "name" && kv.Key != "type") return;

            var orbits = new List<CfgNode>();
            foreach (var child in generator.Nodes)
            {
                var v = new CfgNode("V");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var kv in child.Values) if (!seen.Add(kv.Key)) return;
                if (child.Name == "FIXED_ORBIT")
                {
                    // An orbit expression (an ORBIT block of numbers is left as config)
                    string expression = (child.GetValue("ORBIT") ?? "").Trim();
                    if (expression.Length == 0 || child.Nodes.Count > 0) return;
                    foreach (var kv in child.Values) if (kv.Key != "ORBIT" && kv.Key != "targetBody") return;
                    v.AddValue("orbitType", "EXPRESSION");
                    v.AddValue("orbitExpression", expression);
                }
                else if (child.Name == "RANDOM_ORBIT")
                {
                    if (child.Nodes.Count > 0) return;
                    foreach (var kv in child.Values)
                    {
                        switch (kv.Key)
                        {
                            case "type": case "targetBody": case "altitudeFactor": case "inclinationFactor": case "eccentricity": break;
                            // (ReachSpecificOrbit has its own deviationWindow; this one isn't used)
                            case "deviationWindow": break;
                            case "count": if ((kv.Value ?? "").Trim() != "1") return; break;
                            default: return;
                        }
                    }
                    string type = (child.GetValue("type") ?? "").Trim().ToUpperInvariant();
                    if (!RandomOrbitTypes.Contains(type)) return;
                    v.AddValue("orbitType", type);
                    v.AddValue("altitudeFactor", (child.GetValue("altitudeFactor") ?? "0.8").Trim());
                    v.AddValue("inclinationFactor", (child.GetValue("inclinationFactor") ?? "0.8").Trim());
                    v.AddValue("eccentricity", (child.GetValue("eccentricity") ?? "0").Trim());
                }
                else return;

                // The body: its own, else the contract's (a name or a Body variable)
                string raw = child.GetValue("targetBody");
                string body = raw == null ? "" : Body(raw);
                if (body == null) return;
                if (body.Length == 0) body = contractTargetBody;
                if (string.IsNullOrEmpty(body)) return;
                v.Values.Insert(0, new KeyValuePair<string, string>("body", body));
                if (!Representable(v.Values)) return;
                orbits.Add(v);
            }
            if (orbits.Count == 0) return;

            // Each orbit reached by exactly one ReachSpecificOrbit
            var reaching = new List<CfgNode>();
            FindParameters(contract, "ReachSpecificOrbit", reaching);
            var used = new HashSet<int>();
            foreach (var p in reaching)
            {
                int index;
                if (!int.TryParse(p.GetValue("index", "0").Trim(), NumberStyles.Integer, Inv, out index) || index < 0 ||
                    index >= orbits.Count || !used.Add(index)) return;
            }
            if (used.Count != orbits.Count) return;

            generatedOrbits = orbits;
            orbitBehaviour = generator;
            orbitParameterCount = reaching.Count;
        }

        private static void FindParameters(CfgNode parent, string type, List<CfgNode> found)
        {
            foreach (var p in parent.GetNodes("PARAMETER"))
            {
                if (p.GetValue("type") == type) found.Add(p);
                FindParameters(p, type, found);
            }
        }

        /// <summary>
        /// For each Duration counting from acceptance (no parameter to count from): "start", the name of the objective
        /// it counts from, or "custom".
        /// </summary>
        private readonly Dictionary<CfgNode, string> durationStarts = new Dictionary<CfgNode, string>();

        /// <summary>
        /// Contract Configurator's Duration without a parameter to count from counts while every objective before it in
        /// its group is complete, and starts again if one stops being complete. That's Time Since Node from the start
        /// when nothing is before it, and from the objective just before it when that's the step before it in a chain
        /// and everything before it stays complete once complete. Anything else is kept as it is.
        /// </summary>
        private void PlanDurations(CfgNode parent, string parentType)
        {
            var children = parent.GetNodes("PARAMETER");
            bool sequence = parentType == "Sequence";
            int chainEnd = sequence ? children.Count - 1
                         : parentType == "Contract" || parentType == "All" || parentType == "VesselParameterGroup" ? LastInSequence(children) : -1;
            // (as InOrder: the objectives before the first one done in sequence are an All Of at the chain's start)
            int first = -1;
            for (int i = 1; i <= chainEnd && first < 0 && !sequence; i++) if (children[i].GetBool("completeInSequence", false)) first = i;
            for (int i = 0; i < children.Count; i++)
            {
                var c = children[i];
                string type = c.GetValue("type", "");
                if (type == "Duration")
                {
                    var before = children.GetRange(0, i).FindAll(b => !b.GetBool("optional", false));
                    bool locked = before.TrueForAll(b => b.HasValue("disableOnStateChange")
                        ? b.GetBool("disableOnStateChange", false) : !UpdatingByDefault.Contains(b.GetValue("type", "")));
                    var previous = i > 0 ? children[i - 1] : null;
                    bool stepAfterIt = i <= chainEnd && (first <= 1 ? i >= 1 : i > first) && previous != null &&
                                       !previous.GetBool("optional", false) && previous.GetNodes("PARAMETER").Count == 0 &&
                                       !string.IsNullOrEmpty(previous.GetValue("name"));
                    durationStarts[c] = before.Count == 0 ? "start" : stepAfterIt && locked ? previous.GetValue("name") : "custom";
                }
                PlanDurations(c, type);
            }
        }

        private static int LastInSequence(List<CfgNode> parameters)
        {
            int last = -1;
            for (int i = 0; i < parameters.Count; i++) if (parameters[i].GetBool("completeInSequence", false)) last = i;
            return last;
        }

        /// <summary>The child parameters of a group as branches: those up to the last one done in sequence form one chain.</summary>
        private List<Piece> Branches(List<CfgNode> children, string vesselId)
        {
            var pieces = new List<Piece>();
            foreach (var c in children) pieces.Add(MapPiece(c, vesselId));
            int last = LastInSequence(children);
            if (last <= 0) return pieces;
            var branches = new List<Piece> { InOrder(pieces, children, last, vesselId) };
            for (int i = last + 1; i < pieces.Count; i++) branches.Add(pieces[i]);
            return branches;
        }

        /// <summary>
        /// The pieces up to <paramref name="last"/> as a chain. One with completeInSequence waits for all those before
        /// it, which may be done in any order, so several before the first such one become an All Of at the chain's
        /// start (same vessel inside a vessel group). Later ones without it are kept in their order.
        /// </summary>
        private ChainPiece InOrder(List<Piece> pieces, List<CfgNode> parameters, int last, string vesselId)
        {
            int first = -1;
            for (int i = 1; i <= last && first < 0; i++) if (parameters[i].GetBool("completeInSequence", false)) first = i;
            var chain = new ChainPiece();
            int from = 0;
            if (first > 1)
            {
                var lead = NewBlock(ContractNodes.AnyOrder, vesselId != null, "", "In any order");
                for (int i = 0; i < first; i++) lead.Branches.Add(pieces[i]);
                chain.Items.Add(lead);
                from = first;
            }
            for (int i = from; i <= last; i++) chain.Items.Add(pieces[i]);
            // The export locks every step but the last of a chain; keep the ones the original left updating
            for (int i = 0; i < last; i++) KeepUpdatingLikeOriginal(pieces[i], parameters[i]);
            return chain;
        }

        /// <summary>
        /// Parameter types Contract Configurator keeps checking after they're complete unless disableOnStateChange is
        /// set (the ones about a vessel); the rest (groups, Collect Science, Duration...) are locked once complete.
        /// </summary>
        private static readonly HashSet<string> UpdatingByDefault = new HashSet<string>(StringComparer.Ordinal)
        {
            "ReachState", "Orbit", "ReachSpecificOrbit", "HasCrew", "HasCrewCapacity", "HasPassengers", "HasResource",
            "HasResourceCapacity", "HasAntenna", "VesselIsType", "PartValidation", "Docking", "IsNotVessel", "Rendezvous",
            "VisitWaypoint", "ReturnHome", "VesselMass", "VesselNotDestroyed", "NewVessel", "VesselDestroyed",
            "VesselConnectivity", "KSCConnectivity", "KerbalDeaths", "Timer", "MissionTimer",
        };

        /// <summary>
        /// A chain step (not the last) the export would lock when complete, where the original kept checking it (so
        /// e.g. "be at the waypoint" must still be true when "land" is done): Objective Options' Keep Updating.
        /// </summary>
        private void KeepUpdatingLikeOriginal(Piece piece, CfgNode p)
        {
            var leaf = piece as LeafPiece;
            if (leaf == null || p.HasValue("disableOnStateChange") || !UpdatingByDefault.Contains(p.GetValue("type", ""))) return;
            if (leaf.Node.Module == ContractNodes.CustomParameter)
            {
                foreach (var raw in leaf.Node.Values.Nodes)
                    if (raw.Name == ContractNodes.RawConfigNode && raw.Nodes.Count > 0) raw.Nodes[0].SetValue("disableOnStateChange", "false");
                return;
            }
            var o = leaf.Node.Docked.Find(d => d.Module == ContractNodes.ObjectiveOptions);
            if (o == null)
            {
                o = NewNode(ContractNodes.ObjectiveOptions, "Objective Options", 0, 0);
                Dock(o, leaf.Node);
            }
            o.Values.SetValue("lockWhenComplete", "KeepUpdating");
        }

        private static Piece OnePiece(ChainPiece chain)
        {
            return chain.Items.Count == 1 ? chain.Items[0] : chain;
        }

        // ---- the flow's arrows and layout

        private static INode Entry(Piece piece)
        {
            var leaf = piece as LeafPiece;
            if (leaf != null) return leaf.Node;
            var block = piece as BlockPiece;
            if (block != null) return block.Logic;
            return Entry(((ChainPiece)piece).Items[0]);
        }

        private static Piece LastPiece(Piece piece)
        {
            var chain = piece as ChainPiece;
            return chain != null ? LastPiece(chain.Items[chain.Items.Count - 1]) : piece;
        }

        /// <summary>Arrows from the end(s) of a piece to the next node; with no next node, its last node is an End node.</summary>
        private static void Connect(Piece piece, INode next)
        {
            var leaf = piece as LeafPiece;
            if (leaf != null)
            {
                if (next == null) leaf.Node.End = true;
                else leaf.Node.To.Add(next);
                return;
            }
            var block = piece as BlockPiece;
            if (block != null)
            {
                foreach (var b in block.Branches)
                {
                    block.Logic.To.Add(Entry(b));
                    Connect(b, next);
                }
                return;
            }
            var items = ((ChainPiece)piece).Items;
            for (int i = 0; i < items.Count; i++) Connect(items[i], i + 1 < items.Count ? Entry(items[i + 1]) : next);
        }

        private const float Column = 300, NodeHeight = 175, DockedHeight = 150;

        private static float Width(Piece piece)
        {
            if (piece is LeafPiece) return Column;
            var block = piece as BlockPiece;
            if (block != null)
            {
                float widest = 0;
                foreach (var b in block.Branches) widest = Math.Max(widest, Width(b));
                return Column + widest;
            }
            float sum = 0;
            foreach (var i in ((ChainPiece)piece).Items) sum += Width(i);
            return sum;
        }

        private static float Height(Piece piece)
        {
            var leaf = piece as LeafPiece;
            if (leaf != null) return NodeHeight + DockedHeight * leaf.Node.Docked.Count;
            var block = piece as BlockPiece;
            if (block != null)
            {
                float sum = 0;
                foreach (var b in block.Branches) sum += Height(b);
                return Math.Max(sum, NodeHeight + DockedHeight * block.Logic.Docked.Count);
            }
            float tallest = 0;
            foreach (var i in ((ChainPiece)piece).Items) tallest = Math.Max(tallest, Height(i));
            return tallest;
        }

        private static void Place(Piece piece, float x, float y)
        {
            var leaf = piece as LeafPiece;
            if (leaf != null)
            {
                leaf.Node.X = x;
                leaf.Node.Y = y;
                PlaceDocked(leaf.Node);
                return;
            }
            var block = piece as BlockPiece;
            if (block != null)
            {
                block.Logic.X = x;
                block.Logic.Y = y;
                PlaceDocked(block.Logic);
                float by = y;
                foreach (var b in block.Branches)
                {
                    Place(b, x + Column, by);
                    by += Height(b);
                }
                return;
            }
            foreach (var i in ((ChainPiece)piece).Items)
            {
                Place(i, x, y);
                x += Width(i);
            }
        }

        /// <summary>
        /// A logic group with one branch gets a second, empty one (an Always True node): the export finds where the
        /// branches rejoin from where they meet, which one branch alone can't show.
        /// </summary>
        private void AddEmptyBranches(Piece piece)
        {
            var block = piece as BlockPiece;
            if (block != null)
            {
                foreach (var b in block.Branches) AddEmptyBranches(b);
                if (block.Branches.Count == 1) block.Branches.Add(new LeafPiece { Node = NewNode("TestEmptyTrue", "(no other branch)", 0, 0) });
                return;
            }
            var chain = piece as ChainPiece;
            if (chain != null) foreach (var i in chain.Items) AddEmptyBranches(i);
        }

        /// <summary>An Always True node the branches of a logic group rejoin at, as the End node.</summary>
        private INode DoneNode()
        {
            return NewNode("TestEmptyTrue", "Done", 0, 0);
        }

        // ---- parameters -> pieces

        /// <summary>
        /// The piece for a PARAMETER. <paramref name="vesselId"/> is the vessel picker value for objectives inside a
        /// vessel group (null outside one). Anything no node can hold becomes a Custom Objective, so nothing is lost.
        /// </summary>
        private Piece MapPiece(CfgNode p, string vesselId)
        {
            Piece piece = null;
            string type = p.GetValue("type", "");
            bool onlyParameters = true;
            bool resources = type == "HasResource" || type == "HasResourceCapacity";
            foreach (var c in p.Nodes) if (c.Name != "PARAMETER" && !(resources && c.Name == "RESOURCE")) onlyParameters = false;
            if (onlyParameters)
            {
                if (type == "VesselParameterGroup") piece = MapVesselGroupPiece(p, vesselId);
                else if (LogicModules.ContainsKey(type)) piece = MapLogicPiece(p, type, vesselId);
                else if (type == "Sequence") piece = MapSequencePiece(p, vesselId);
                else if (type == "Not") piece = MapNotPiece(p, vesselId);
                else
                {
                    var m = MapParameter(p);
                    if (m != null && HasNeededVessel(m, vesselId)) piece = new LeafPiece { Node = MakeNode(m, p, vesselId) };
                }
            }
            return piece ?? CustomPiece(p, vesselId);
        }

        private Piece CustomPiece(CfgNode p, string vesselId)
        {
            var custom = NewNode(ContractNodes.CustomParameter, Clean(p.GetValue("title")) ?? ("Custom: " + Describe(p)), 0, 0);
            custom.Values.AddValue("vesselID", vesselId ?? "0");
            var cfg = new CfgNode(ContractNodes.RawConfigNode);
            cfg.Nodes.Add(p.Copy());
            custom.Values.Nodes.Add(cfg);
            result.Kept.Add("objective " + Describe(p) + " (Custom Objective)");
            Remember(p, custom);
            return new LeafPiece { Node = custom };
        }

        private void Remember(CfgNode p, INode n)
        {
            nodeByParam[p] = n;
            string name = p.GetValue("name");
            if (!string.IsNullOrEmpty(name) && !nodeByParamName.ContainsKey(name)) nodeByParamName[name] = n;
        }

        /// <summary>The node for a mapped parameter, with an Objective Options node docked onto it if it needs one.</summary>
        private INode MakeNode(Mapped m, CfgNode p, string vesselId)
        {
            var n = NewNode(m.Module, m.Title ?? NodeTitle(m.Module, "Objective"), 0, 0);
            if (UsesVessel(m.Module)) n.Values.AddValue("vesselID", vesselId ?? "0");
            foreach (var kv in m.Values.Values) n.Values.Values.Add(kv);
            foreach (var c in m.Values.Nodes) n.Values.Nodes.Add(c);
            if (m.Module == "TestDistance")
            {
                // Distance names both vessels itself
                n.Values.AddValue("distanceFromVesselID", vesselId ?? "0");
                n.Values.AddValue("distanceToVesselID", ResolveVessel(m.OtherVessel, false));
            }
            else if (m.OtherVessel != null)
            {
                n.Values.AddValue("otherVesselID", ResolveVessel(m.OtherVessel, false));
            }
            DockOptions(n, m.Options, m.CcValues);
            if (m.Module == "TestTimeSinceNode") timerLinks.Add(new KeyValuePair<INode, Mapped>(n, m));
            if (m.Module == "TestCBGeneratedOrbit") mappedOrbitParameters.Add(p);
            if (m.Module == "TestCBCarryPassengers") { mappedPassengerParameters.Add(p); passengerNode = n; }
            if (m.Module == "TestCBRecoverPassengers") passengerRecoveryNodes.Add(n);
            Remember(p, n);
            result.Mapped.Add(NodeTitle(m.Module, "Objective") + " (" + Describe(p) + ")");
            return n;
        }

        private void DockOptions(INode n, CfgNode options, List<KeyValuePair<string, string>> ccValues)
        {
            if (options == null && ccValues.Count == 0) return;
            var o = NewNode(ContractNodes.ObjectiveOptions, "Objective Options", 0, 0);
            if (options != null) foreach (var kv in options.Values) o.Values.Values.Add(kv);
            if (ccValues.Count > 0)
            {
                var cc = new CfgNode(ContractNodes.CcValuesNode);
                foreach (var kv in ccValues) cc.AddValue(kv.Key, kv.Value);
                o.Values.Nodes.Add(cc);
            }
            Dock(o, n);
        }

        private BlockPiece NewBlock(string module, bool sameVessel, string blockTitle, string nodeTitle)
        {
            var logic = NewNode(module, nodeTitle, 0, 0);
            if (module == ContractNodes.AnyOrder || module == ContractNodes.AnyOf || module == ContractNodes.AtLeast)
                logic.Values.AddValue("sameVessel", sameVessel ? "True" : "False");
            logic.Values.AddValue("blockTitle", blockTitle ?? "");
            logicNodes.Add(logic);
            return new BlockPiece { Logic = logic };
        }

        /// <summary>The keys a group's own settings may have (the rest of it is its objectives).</summary>
        private static bool OnlyKeys(CfgNode p, params string[] extra)
        {
            foreach (var kv in p.Values)
            {
                if (kv.Key == "name" || kv.Key == "type" || kv.Key == "title" || OptionKeys.Contains(kv.Key)) continue;
                if (Array.IndexOf(extra, kv.Key) < 0) return false;
            }
            return true;
        }

        /// <summary>
        /// A VesselParameterGroup: with one objective inside, that objective for the group's vessel; otherwise an
        /// All Of node with 'Same vessel for all' on, its objectives as branches.
        /// </summary>
        /// <summary>Names given to vessel groups that had none (see PlanVesselNames).</summary>
        private readonly Dictionary<CfgNode, string> namedVesselGroups = new Dictionary<CfgNode, string>();

        /// <summary>
        /// A VesselParameterGroup without define or vessel tracks a vessel of its own, whichever vessel it is. On its
        /// own it becomes a same-vessel group for "your vessel", but two or more such groups would then all have to be
        /// the same vessel (or, as alternatives in an Any, only the first could ever be done). So when there are
        /// several, each gets a Contract Vessel of its own, which may be the same craft as another or not.
        /// </summary>
        private void PlanVesselNames()
        {
            var unnamed = new List<CfgNode>();
            var usedNames = new HashSet<string>(variableNames, StringComparer.Ordinal);
            FindUnnamedGroups(contract, false, unnamed, usedNames);
            if (unnamed.Count < 2) return;
            int n = 1;
            foreach (var g in unnamed)
            {
                string name;
                do { name = "Vessel" + (n++).ToString(Inv); } while (usedNames.Contains(name));
                usedNames.Add(name);
                namedVesselGroups[g] = name;
            }
            result.Notes.Add("The contract has " + unnamed.Count + " vessel groups that each track a vessel of their own; they became " +
                             "the Contract Vessels " + string.Join(", ", new List<string>(namedVesselGroups.Values).ToArray()) +
                             " (which may be the same craft or not), rather than all being your one vessel.");
        }

        private static void FindUnnamedGroups(CfgNode parent, bool insideGroup, List<CfgNode> unnamed, HashSet<string> usedNames)
        {
            foreach (var c in parent.GetNodes("PARAMETER"))
            {
                foreach (var key in new[] { "define", "vessel" }) foreach (var v in c.GetValues(key)) usedNames.Add(v.Trim());
                bool group = c.GetValue("type") == "VesselParameterGroup";
                // (one with a single objective inside becomes that objective, for any vessel, so it needs no name)
                if (group && !insideGroup && !c.HasValue("define") && !c.HasValue("vessel") &&
                    (c.GetNodes("PARAMETER").Count > 1 || c.HasValue("duration") || c.HasValue("dissassociateVesselsOnContractCompletion")))
                {
                    unnamed.Add(c);
                }
                FindUnnamedGroups(c, insideGroup || group, unnamed, usedNames);
            }
        }

        private Piece MapVesselGroupPiece(CfgNode g, string outerVesselId)
        {
            var children = g.GetNodes("PARAMETER");
            if (children.Count == 0) return null;
            if (!OnlyKeys(g, "define", "vessel", "duration", "dissassociateVesselsOnContractCompletion", "defineList")) return null;
            string synthetic;
            namedVesselGroups.TryGetValue(g, out synthetic);
            string define = g.GetValue("define") ?? synthetic, vessel = g.GetValue("vessel");
            if (define != null && vessel != null) return null;
            string vesselName = define ?? vessel;
            if (vesselName != null && !CanResolveVessel(vesselName, define != null)) return null;

            var groupValues = new List<KeyValuePair<string, string>>();
            // (defineList adds the vessel to a list other contracts use, e.g. $SatList)
            foreach (var key in new[] { "duration", "dissassociateVesselsOnContractCompletion", "defineList" })
            {
                string value = g.GetValue(key);
                if (value != null) groupValues.Add(new KeyValuePair<string, string>("VesselParameterGroup." + key, value));
            }

            // One objective, nothing only a group can do: the objective itself, for that vessel. (A repeated group stays a
            // group: each copy is the whole group, with its own vessel.)
            if (children.Count == 1 && groupValues.Count == 0 && !iterators.ContainsKey(g))
            {
                var child = children[0];
                string childType = child.GetValue("type", "");
                if (child.Nodes.Count == 0 || childType == "HasResource" || childType == "HasResourceCapacity")
                {
                    var m = MapLeafWithOptions(child, g);
                    if (m != null && UsesVessel(m.Module) && HasNeededVessel(m, vesselName ?? outerVesselId))
                    {
                        string id = vesselName != null ? ResolveVessel(vesselName, define != null) : outerVesselId;
                        var node = MakeNode(m, child, id);
                        Remember(g, node);
                        return new LeafPiece { Node = node };
                    }
                }
            }

            var options = new List<KeyValuePair<string, string>>(groupValues);
            CfgNode o;
            AddOptions(g, out o, options);
            if (!Representable(options) || (o != null && !Representable(o.Values))) return null;
            string vesselId = vesselName != null ? ResolveVessel(vesselName, define != null) : (outerVesselId ?? "0");
            INode madeVessel;
            if (synthetic != null && contractVessels.TryGetValue(synthetic, out madeVessel)) madeVessel.Values.SetValue("distinct", "False");
            string title = Clean(g.GetValue("title"));
            var block = NewBlock(ContractNodes.AnyOrder, true, "", title ?? (vesselName != null ? "With " + vesselName : "With one vessel"));
            DockOptions(block.Logic, o, options);
            Remember(g, block.Logic);
            foreach (var b in Branches(children, vesselId)) block.Branches.Add(b);
            result.Mapped.Add("All Of, same vessel (" + Describe(g) + ")");
            return block;
        }

        /// <summary>All, Any, AtLeast, AtMost and None: the logic group node, its objectives as branches.</summary>
        private Piece MapLogicPiece(CfgNode p, string type, string vesselId)
        {
            var children = p.GetNodes("PARAMETER");
            if (children.Count == 0) return null;
            // In an Any (At Least...), a child that waits for those before it isn't a step in a chain: the group may be
            // satisfied without it. No node does that, so the group is kept as it is.
            if (type != "All" && LastInSequence(children) > 0) return null;
            bool counted = type == "AtLeast" || type == "AtMost";
            if (!OnlyKeys(p, counted ? new[] { "count" } : new string[0])) return null;
            double count = 0;
            if (counted)
            {
                string raw = p.GetValue("count");
                if (raw == null) count = 1;
                else if (!double.TryParse(raw.Trim(), NumberStyles.Float, Inv, out count) || count < 0) return null;
            }

            var options = new List<KeyValuePair<string, string>>();
            CfgNode o;
            AddOptions(p, out o, options);
            if (!Representable(options) || (o != null && !Representable(o.Values))) return null;
            // All or Any of one objective, with nothing of its own, is just that objective
            if (children.Count == 1 && (type == "All" || type == "Any") && o == null && options.Count == 0 && !iterators.ContainsKey(p))
            {
                var only = MapPiece(children[0], vesselId);
                var onlyLeaf = only as LeafPiece;
                var onlyBlock = only as BlockPiece;
                if (onlyLeaf != null) Remember(p, onlyLeaf.Node);
                else if (onlyBlock != null) Remember(p, onlyBlock.Logic);
                return only;
            }
            string module = LogicModules[type];
            // Inside a vessel group, the objectives are still about that group's vessel
            var block = NewBlock(module, vesselId != null, "", Clean(p.GetValue("title")) ?? NodeTitle(module, type));
            if (counted) block.Logic.Values.AddValue("count", Whole(count));
            DockOptions(block.Logic, o, options);
            Remember(p, block.Logic);
            foreach (var b in Branches(children, vesselId)) block.Branches.Add(b);
            result.Mapped.Add(NodeTitle(module, type) + " (" + Describe(p) + ")");
            return block;
        }

        /// <summary>Sequence: its objectives as a chain (inside an All Of when it has its own text or options).</summary>
        private Piece MapSequencePiece(CfgNode p, string vesselId)
        {
            var children = p.GetNodes("PARAMETER");
            if (children.Count == 0 || !OnlyKeys(p)) return null;
            var options = new List<KeyValuePair<string, string>>();
            CfgNode o;
            AddOptions(p, out o, options);
            if (!Representable(options) || (o != null && !Representable(o.Values))) return null;
            var chain = new ChainPiece();
            foreach (var c in children) chain.Items.Add(MapPiece(c, vesselId));
            for (int i = 0; i < children.Count - 1; i++) KeepUpdatingLikeOriginal(chain.Items[i], children[i]);

            bool hasOwn = p.HasValue("title") || iterators.ContainsKey(p);
            foreach (var kv in p.Values) if (OptionKeys.Contains(kv.Key) && kv.Key != "completeInSequence") hasOwn = true;
            if (!hasOwn)
            {
                result.Mapped.Add("objectives in order (" + Describe(p) + ")");
                return OnePiece(chain);
            }
            var block = NewBlock(ContractNodes.AnyOrder, vesselId != null, "", Clean(p.GetValue("title")) ?? "In order");
            DockOptions(block.Logic, o, options);
            Remember(p, block.Logic);
            block.Branches.Add(OnePiece(chain));
            result.Mapped.Add("All Of with the objectives in order (" + Describe(p) + ")");
            return block;
        }

        /// <summary>Not, around one objective: that objective with Objective Options' 'Must NOT be true'.</summary>
        private Piece MapNotPiece(CfgNode p, string vesselId)
        {
            var children = p.GetNodes("PARAMETER");
            if (children.Count != 1 || !OnlyKeys(p)) return null;
            var child = children[0];
            if (child.Nodes.Count > 0) return null;
            var m = MapLeafWithOptions(child, p);
            if (m == null || !HasNeededVessel(m, vesselId)) return null;
            if (m.Options == null) m.Options = new CfgNode("O");
            m.Options.SetValue("invert", "True");
            var node = MakeNode(m, child, vesselId);
            Remember(p, node);
            return new LeafPiece { Node = node };
        }

        // ---- vessels

        /// <summary>
        /// Whether a define/vessel value can be picked in a vessel picker: a plain name, a Vessel variable, or a Text
        /// variable holding the name (a Contract Vessel called "@/name", which Contract Configurator fills in).
        /// </summary>
        private bool CanResolveVessel(string value, bool define)
        {
            if (!define && spawnedVessels.ContainsKey(value)) return true;
            if (IsPlainVesselName(value)) return true;
            string variable = ContractVariables.ReferenceName(value);
            string kind;
            if (variable == null || value != "@/" + variable || !variableKinds.TryGetValue(variable, out kind)) return false;
            return kind == "Text" || (kind == "Vessel" && !define);
        }

        /// <summary>The vessel picker value for a define/vessel value (check CanResolveVessel first).</summary>
        private string ResolveVessel(string value, bool define)
        {
            string spawned;
            if (!define && spawnedVessels.TryGetValue(value, out spawned)) return spawned;
            string variable = ContractVariables.ReferenceName(value);
            INode v;
            if (variable != null && vesselVariables.TryGetValue(variable, out v)) return ContractNodes.ContractVesselKey(v.Id).ToString(Inv);
            return VesselKey(value, define || contractVessels.ContainsKey(value) || DefinedLater(value));
        }

        /// <summary>
        /// Docking and Distance need a specific vessel: a group's (its define or vessel, or, with neither, the vessel
        /// the same-vessel group tracks), so not outside a vessel group (<paramref name="vessel"/> null).
        /// </summary>
        private static bool HasNeededVessel(Mapped m, string vessel)
        {
            if (m.Module != "TestCBDocking" && m.Module != "TestDistance") return true;
            return vessel != null;
        }

        private static bool UsesVessel(string module)
        {
            return module != "TestCBCollectScience" && module != "TestEmptyTrue" && module != "TestTimeSinceNode" && module != "TestDistance" &&
                   module != "TestCBRecoverPassengers";
        }

        /// <summary>The vessel picker id of a Contract Vessel (made on first use).</summary>
        private string VesselKey(string name, bool defined)
        {
            INode cv;
            if (!contractVessels.TryGetValue(name, out cv))
            {
                cv = NewNode(ContractNodes.ContractVessel, "Contract Vessel", -300, SetupY());
                cv.Values.AddValue("vesselName", name);
                cv.Values.AddValue("source", defined ? "ThisContract" : "EarlierContract");
                cv.Values.AddValue("dockingNode", Guid.Empty.ToString());
                // (a contract pack's vessels aren't kept apart from each other unless it says so, with IsNotVessel)
                cv.Values.AddValue("distinct", "False");
                contractVessels[name] = cv;
                result.Mapped.Add("Contract Vessel " + name + (defined ? "" : " (from an earlier contract)"));
            }
            return ContractNodes.ContractVesselKey(cv.Id).ToString(Inv);
        }

        /// <summary>Whether a vessel name is defined anywhere in this contract (define = name).</summary>
        private bool DefinedLater(string name)
        {
            return Defines(contract, name);
        }

        private static bool Defines(CfgNode node, string name)
        {
            if (node.GetValue("define") == name) return true;
            foreach (var c in node.Nodes) if (Defines(c, name)) return true;
            return false;
        }

        // ---- behaviours

        /// <summary>
        /// Behaviours that have a node become that node, docked onto Start (when the contract is accepted), onto the
        /// objective they wait for, or onto the End node (when the contract is completed). The rest stay as config.
        /// </summary>
        private void ImportBehaviours(INode end)
        {
            foreach (var b in contract.GetNodes("BEHAVIOUR"))
            {
                bool mapped;
                switch (b.GetValue("type"))
                {
                    case "DialogBox": mapped = ImportDialogBoxes(b, end); break;
                    case "DestroyVessel": case "ChangeVesselOwnership": mapped = ImportVesselEffect(b, end); break;
                    case "ChangeKerbalType": mapped = ImportKerbalType(b, end); break;
                    case "RemoveKerbal": mapped = ImportRemoveKerbal(b, end); break;
                    case "AwardExperience": mapped = ImportAwardExperience(b, end); break;
                    case "ExperimentalPart": mapped = ImportExperimentalPart(b, end); break;
                    case "Message": mapped = ImportMessage(b, end); break;
                    case "Expression": mapped = ImportCounters(b, end); break;
                    case "SpawnPassengers":
                        // (its settings are in the Carry Passengers node)
                        mapped = b == passengerBehaviour && !PassengersPartlyMapped;
                        if (mapped) result.Mapped.Add("the SpawnPassengers behaviour (in the Carry Passengers node)");
                        break;
                    case "SpawnVessel":
                        // (its vessels are Spawn Vessel nodes, see PlanSpawnVessels)
                        mapped = mappedSpawnBehaviours.Contains(b);
                        break;
                    case "WaypointGenerator":
                        // (its waypoints are the Specify Waypoint nodes)
                        mapped = waypointNodeList != null && !waypointsPartlyMapped;
                        if (mapped) result.Mapped.Add("the WaypointGenerator's waypoints (as Specify Waypoint nodes)");
                        break;
                    case "OrbitGenerator":
                        // (its orbits are in the Reach Generated Orbit nodes)
                        mapped = b == orbitBehaviour && !OrbitsPartlyMapped;
                        if (mapped) result.Mapped.Add("the OrbitGenerator's orbits (in the Reach Generated Orbit nodes)");
                        break;
                    default: mapped = false; break;
                }
                if (!mapped) KeepBlock(b, "behaviour " + Describe(b));
            }
        }

        // ---- behaviours that become action nodes

        /// <summary>Whether a behaviour has only these values (besides its name and type) and no child nodes but <paramref name="child"/>.</summary>
        private static bool BehaviourHas(CfgNode b, string child, params string[] keys)
        {
            foreach (var kv in b.Values) if (kv.Key != "name" && kv.Key != "type" && Array.IndexOf(keys, kv.Key) < 0) return false;
            foreach (var n in b.Nodes) if (n.Name != child) return false;
            return true;
        }

        /// <summary>
        /// The nodes a triggered behaviour's actions are docked onto for its onState (and parameters), or null if
        /// they can't be: Start (accepted), End (success), the objectives it waits for (one action each), or End
        /// with <paramref name="whenContractEnds"/> for CONTRACT_COMPLETED (when the contract ends in any way).
        /// </summary>
        private List<INode> TriggerTargets(CfgNode b, string defaultState, INode end, out bool whenContractEnds)
        {
            whenContractEnds = false;
            string state = (b.GetValue("onState") ?? defaultState).Trim();
            var targets = new List<INode>();
            switch (state)
            {
                case "CONTRACT_COMPLETED":
                    whenContractEnds = true;
                    if (end != null) targets.Add(end);
                    break;
                case "CONTRACT_ACCEPTED":
                case "CONTRACT_SUCCESS":
                {
                    var target = DockTarget(state, null, end);
                    if (target != null) targets.Add(target);
                    break;
                }
                case "PARAMETER_COMPLETED":
                    foreach (var parameter in b.GetValues("parameter"))
                    {
                        var target = DockTarget(state, parameter.Trim(), end);
                        if (target == null) return null;
                        if (!targets.Contains(target)) targets.Add(target);
                    }
                    break;
            }
            return targets.Count > 0 ? targets : null;
        }

        /// <summary>Names for a "names separated by commas" field, or null if one has a comma of its own (an expression).</summary>
        private static string NameList(List<string> names)
        {
            if (names.Count == 0) return null;
            var clean = new List<string>();
            foreach (var n in names)
            {
                string t = n.Trim();
                if (t.Length == 0 || t.IndexOf(',') >= 0) return null;
                clean.Add(t);
            }
            return string.Join(", ", clean.ToArray());
        }

        private string EffectTitle(CfgNode b, string fallback)
        {
            string name = Clean(b.GetValue("name"));
            return name != null && name != b.GetValue("type") ? name : fallback;
        }

        /// <summary>DestroyVessel / ChangeVesselOwnership: a node for each vessel, docked where it happens.</summary>
        private bool ImportVesselEffect(CfgNode b, INode end)
        {
            bool destroy = b.GetValue("type") == "DestroyVessel";
            if (!BehaviourHas(b, null, "onState", "parameter", "vessel", "owned") || (destroy && b.HasValue("owned"))) return false;
            bool ends;
            var targets = TriggerTargets(b, destroy ? "CONTRACT_SUCCESS" : "PARAMETER_COMPLETED", end, out ends);
            var vessels = b.GetValues("vessel");
            if (targets == null || vessels.Count == 0) return false;
            bool owned = true;
            if (b.HasValue("owned") && !bool.TryParse(b.GetValue("owned").Trim(), out owned)) return false;
            foreach (var v in vessels) if (!CanResolveVessel(v.Trim(), false)) return false;

            string module = destroy ? "ActionCBDestroyVessel" : "ActionCBVesselOwnership";
            string title = EffectTitle(b, destroy ? "Destroy Vessel" : "Change Vessel Ownership");
            foreach (var raw in vessels)
            {
                string v = raw.Trim();
                string id = ResolveVessel(v, false);
                foreach (var target in targets)
                {
                    var n = NewNode(module, title, 0, 0);
                    n.Values.AddValue("vesselID", id);
                    if (!destroy) n.Values.AddValue("owned", owned ? "True" : "False");
                    n.Values.AddValue("whenContractEnds", ends ? "True" : "False");
                    Dock(n, target);
                }
            }
            result.Mapped.Add(title + " (" + string.Join(", ", vessels.ToArray()) + ")");
            return true;
        }

        /// <summary>ChangeKerbalType: a node for each new type and trait, docked where it happens.</summary>
        private bool ImportKerbalType(CfgNode b, INode end)
        {
            if (!BehaviourHas(b, "KERBAL_INFO", "onState", "parameter") || b.Nodes.Count == 0) return false;
            bool ends;
            var targets = TriggerTargets(b, "CONTRACT_SUCCESS", end, out ends);
            if (targets == null) return false;
            // Kerbals grouped by their new type and trait (each node has one of each)
            var byType = new List<KeyValuePair<string, List<string>>>();
            foreach (var info in b.Nodes)
            {
                foreach (var kv in info.Values) if (kv.Key != "kerbal" && kv.Key != "kerbalType" && kv.Key != "trait") return false;
                string kerbal = info.GetValue("kerbal");
                string type = info.GetValue("kerbalType");
                string trait = info.GetValue("trait", "").Trim();
                KerbalTypeName(ref type);
                // (without a type the Kerbal keeps theirs; the node always sets one)
                if (string.IsNullOrEmpty(kerbal) || type == null) return false;
                if (trait.Length == 0) trait = "Any";
                else if (trait != "Pilot" && trait != "Engineer" && trait != "Scientist" && trait != "Tourist") return false;
                string key = type + "|" + trait;
                var group = byType.Find(g => g.Key == key);
                if (group.Key == null) byType.Add(group = new KeyValuePair<string, List<string>>(key, new List<string>()));
                group.Value.Add(kerbal);
            }
            var lists = new List<string>();
            foreach (var g in byType)
            {
                string kerbals = NameList(g.Value);
                if (kerbals == null) return false;
                lists.Add(kerbals);
            }
            for (int i = 0; i < byType.Count; i++)
            {
                string[] typeTrait = byType[i].Key.Split('|');
                foreach (var target in targets)
                {
                    var n = NewNode("ActionCBChangeKerbalType", EffectTitle(b, "Change Kerbal Type"), 0, 0);
                    n.Values.AddValue("kerbals", lists[i]);
                    n.Values.AddValue("kerbalType", typeTrait[0]);
                    n.Values.AddValue("trait", typeTrait[1]);
                    n.Values.AddValue("whenContractEnds", ends ? "True" : "False");
                    Dock(n, target);
                }
            }
            result.Mapped.Add("Change Kerbal Type (" + string.Join("; ", lists.ToArray()) + ")");
            return true;
        }

        /// <summary>Contract Configurator's Kerbal type as the node's choice (null if the node has none like it).</summary>
        private static void KerbalTypeName(ref string type)
        {
            switch ((type ?? "").Trim())
            {
                case "Crew": type = "Crew"; break;
                case "Tourist": type = "Tourist"; break;
                case "Applicant": type = "Applicant"; break;
                case "Unowned": type = "Unowned"; break;
                default: type = null; break;
            }
        }

        /// <summary>RemoveKerbal: removes the Kerbals when the contract ends, wherever the node is; docked on End.</summary>
        private bool ImportRemoveKerbal(CfgNode b, INode end)
        {
            if (end == null || !BehaviourHas(b, null, "kerbal")) return false;
            string kerbals = NameList(b.GetValues("kerbal"));
            if (kerbals == null) return false;
            var n = NewNode("ActionCBRemoveKerbal", EffectTitle(b, "Remove Kerbal"), 0, 0);
            n.Values.AddValue("kerbals", kerbals);
            Dock(n, end);
            result.Mapped.Add("Remove Kerbal (" + kerbals + ")");
            return true;
        }

        /// <summary>
        /// AwardExperience: for named Kerbals, a node on End (they're awarded when the contract is completed); for the
        /// crew of the vessel that completed an objective, a node docked onto each of those objectives.
        /// </summary>
        private bool ImportAwardExperience(CfgNode b, INode end)
        {
            if (!BehaviourHas(b, null, "kerbal", "parameter", "experience", "awardImmediately")) return false;
            int xp = 1;
            if (b.HasValue("experience") && (!int.TryParse(b.GetValue("experience").Trim(), NumberStyles.Integer, Inv, out xp) || xp < 1)) return false;
            bool immediately = false;
            if (b.HasValue("awardImmediately") && !bool.TryParse(b.GetValue("awardImmediately").Trim(), out immediately)) return false;
            var parameters = b.GetValues("parameter");
            var kerbalValues = b.GetValues("kerbal");
            if ((parameters.Count == 0) == (kerbalValues.Count == 0)) return false;   // one or the other

            var targets = new List<INode>();
            string kerbals = "";
            if (kerbalValues.Count > 0)
            {
                kerbals = NameList(kerbalValues);
                if (kerbals == null || end == null) return false;
                targets.Add(end);
            }
            else
            {
                foreach (var parameter in parameters)
                {
                    var target = DockTarget("PARAMETER_COMPLETED", parameter.Trim(), end);
                    if (target == null) return false;
                    if (!targets.Contains(target)) targets.Add(target);
                }
            }
            foreach (var target in targets)
            {
                var n = NewNode("ActionCBAwardExperience", EffectTitle(b, "Award Experience"), 0, 0);
                n.Values.AddValue("experience", xp.ToString(Inv));
                n.Values.AddValue("kerbals", kerbals);
                n.Values.AddValue("awardImmediately", immediately ? "True" : "False");
                Dock(n, target);
            }
            result.Mapped.Add("Award Experience (" + (kerbals.Length > 0 ? kerbals : string.Join(", ", parameters.ToArray())) + ")");
            return true;
        }

        /// <summary>ExperimentalPart: docked where the parts are lent; taken back when the contract ends, or never.</summary>
        private bool ImportExperimentalPart(CfgNode b, INode end)
        {
            if (!BehaviourHas(b, null, "part", "unlockCriteria", "unlockParameter", "lockCriteria")) return false;
            string parts = NameList(b.GetValues("part"));
            if (parts == null) return false;
            string unlock = b.GetValue("unlockCriteria", "CONTRACT_ACCEPTANCE").Trim();
            string lockCriteria = b.GetValue("lockCriteria", "CONTRACT_COMPLETION").Trim();
            if (lockCriteria != "CONTRACT_COMPLETION" && lockCriteria != "DO_NOT_LOCK") return false;
            INode target;
            switch (unlock)
            {
                case "CONTRACT_ACCEPTANCE": target = start; break;
                case "PARAMETER_COMPLETION": target = DockTarget("PARAMETER_COMPLETED", (b.GetValue("unlockParameter") ?? "").Trim(), end); break;
                // (lent at completion and taken back at completion makes no sense; the node keeps it instead)
                case "CONTRACT_COMPLETION": target = lockCriteria == "DO_NOT_LOCK" ? end : null; break;
                default: target = null; break;
            }
            if (target == null) return false;
            var n = NewNode("ActionCBExperimentalPart", EffectTitle(b, "Experimental Part"), 0, 0);
            n.Values.AddValue("parts", parts);
            n.Values.AddValue("until", lockCriteria == "DO_NOT_LOCK" ? "Never" : "ContractEnds");
            Dock(n, target);
            result.Mapped.Add("Experimental Part (" + parts + ")");
            return true;
        }

        /// <summary>Message: a Message Inbox node for each CONDITION, docked where it happens.</summary>
        private bool ImportMessage(CfgNode b, INode end)
        {
            if (!BehaviourHas(b, "CONDITION", "title", "message") || b.Nodes.Count == 0) return false;
            string message = Single(b.GetValue("message"));
            if (string.IsNullOrEmpty(message)) return false;
            var targets = new List<INode>();
            foreach (var condition in b.Nodes)
            {
                foreach (var kv in condition.Values) if (kv.Key != "condition" && kv.Key != "parameter") return false;
                var target = DockTarget(condition.GetValue("condition", "").Trim(), condition.GetValue("parameter"), end);
                if (target == null) return false;
                targets.Add(target);
            }
            foreach (var target in targets)
            {
                var n = NewNode("ActionCBMail", EffectTitle(b, "Message Inbox"), 0, 0);
                n.Values.AddValue("subject", Single(b.GetValue("title")));
                n.Values.AddValue("message", message);
                Dock(n, target);
            }
            result.Mapped.Add("Message Inbox (" + Single(b.GetValue("title")) + ")");
            return true;
        }

        /// <summary>
        /// An Expression behaviour that changes numbers kept between contracts (e.g. TouristCount = TouristCount +
        /// @Tourism:touristCount when the contract is completed): a Change Counter node per value, docked where it
        /// happens. In a number expression a stored value's bare name reads the same as $name, which is what Change
        /// Counter writes. Anything else (true/false flags, lists, other types) keeps the behaviour as config.
        /// </summary>
        private bool ImportCounters(CfgNode b, INode end)
        {
            foreach (var kv in b.Values) if (kv.Key != "name" && kv.Key != "type") return false;
            if (b.Nodes.Count == 0) return false;
            var planned = new List<KeyValuePair<INode, CfgNode>>();
            foreach (var condition in b.Nodes)
            {
                INode target;
                string when = "WherePlaced";
                switch (condition.Name)
                {
                    case "CONTRACT_OFFERED": target = start; when = "ContractOffered"; break;
                    case "CONTRACT_ACCEPTED": target = start; break;
                    case "CONTRACT_COMPLETED_SUCCESS": target = end; break;
                    case "PARAMETER_COMPLETED":
                        var parameters = condition.GetValues("parameter");
                        if (parameters.Count != 1) return false;
                        target = DockTarget("PARAMETER_COMPLETED", parameters[0].Trim(), end);
                        break;
                    default: return false;
                }
                if (target == null || condition.Nodes.Count > 0) return false;
                string type = (condition.GetValue("type") ?? "double").Trim();
                if (type != "double" && type != "Double") return false;
                foreach (var kv in condition.Values)
                {
                    if (kv.Key == "type" || kv.Key == "parameter") continue;
                    var v = CounterValues(kv.Key, (kv.Value ?? "").Trim());
                    if (v == null) return false;
                    v.AddValue("when", when);
                    planned.Add(new KeyValuePair<INode, CfgNode>(target, v));
                }
            }
            if (planned.Count == 0) return false;
            foreach (var p in planned)
            {
                var n = NewNode(ContractNodes.ChangeCounter, EffectTitle(b, "Change Counter"), 0, 0);
                foreach (var kv in p.Value.Values) n.Values.AddValue(kv.Key, kv.Value);
                Dock(n, p.Key);
                result.Mapped.Add("Change Counter (" + p.Value.GetValue("counterName") + ")");
            }
            return true;
        }

        private static readonly Regex CounterOperators = new Regex(@"[<>=!&|?]");

        /// <summary>A Change Counter's values for "name = value", or null if it isn't adding to, taking from or setting a number.</summary>
        private static CfgNode CounterValues(string name, string value)
        {
            if (!ContractVariables.IsValidName(name) || value.Length == 0 || !Representable(new List<KeyValuePair<string, string>> { Pair(name, value) })) return null;
            // (no comparisons or conditions: "X + a > b ? ..." isn't adding to X)
            if (CounterOperators.IsMatch(value)) return null;
            var m = Regex.Match(value, @"^\$?" + Regex.Escape(name) + @"\s*([+-])\s*(.+)$");
            string operation, amount;
            if (m.Success)
            {
                operation = m.Groups[1].Value == "+" ? "Add" : "Subtract";
                amount = m.Groups[2].Value.Trim();
                // X - a + b isn't X - (a + b): taking away only works for one number or name
                double d;
                if (operation == "Subtract" && !double.TryParse(amount, NumberStyles.Float, Inv, out d) &&
                    !Regex.IsMatch(amount, @"^@?[/A-Za-z_:.][A-Za-z0-9_:./]*$")) return null;
            }
            else
            {
                operation = "Set";
                amount = value;
            }
            // The counter itself can't come up anywhere else in it
            if (Regex.IsMatch(amount, @"(^|[^@/:\w$])\$?" + Regex.Escape(name) + @"\b")) return null;
            var v = new CfgNode("V");
            v.AddValue("counterName", name);
            v.AddValue("operation", operation);
            v.AddValue("amount", amount);
            return v;
        }

        /// <summary>Whether a dialog box shows when a node's objective is completed (PARAMETER_COMPLETED).</summary>
        private bool DialogWaitsFor(INode node)
        {
            foreach (var b in contract.GetNodes("BEHAVIOUR"))
            {
                if (b.GetValue("type") != "DialogBox") continue;
                foreach (var box in b.GetNodes("DIALOG_BOX"))
                {
                    INode target;
                    string parameter = box.GetValue("parameter");
                    if (box.GetValue("condition") == "PARAMETER_COMPLETED" && parameter != null &&
                        nodeByParamName.TryGetValue(parameter, out target) && target == node) return true;
                }
            }
            return false;
        }

        /// <summary>The node a behaviour's actions are docked onto for a condition, or null if none can wait for it.</summary>
        private INode DockTarget(string condition, string parameter, INode end)
        {
            switch (condition)
            {
                case "CONTRACT_ACCEPTED":
                    return start;
                case "CONTRACT_SUCCESS":
                case "CONTRACT_COMPLETED_SUCCESS":
                    return end;
                case "PARAMETER_COMPLETED":
                {
                    INode target;
                    if (parameter == null || !nodeByParamName.TryGetValue(parameter, out target)) return null;
                    // Actions dock onto objectives (not logic groups or nodes that are themselves docked)
                    return target.Dock == null && target.Module != null && target.Module.StartsWith("Test", StringComparison.Ordinal) ? target : null;
                }
                default:
                    return null;
            }
        }

        private static readonly Dictionary<string, string> DialogColours = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "#FFFFFF", "White" }, { "#A0A0A0", "Grey" }, { "#FFE84C", "Yellow" }, { "#FFA500", "Orange" }, { "#FF4C4C", "Red" },
            { "#4CD94C", "Green" }, { "#BADA55", "KSPGreen" }, { "#5A9BFF", "Blue" }, { "#40E0E0", "Cyan" },
            { "#FFFFFFFF", "White" }, { "#BADA55FF", "KSPGreen" },
        };

        private static readonly Dictionary<string, string> InstructorNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Instructor_Gene", "Gene" }, { "Instructor_Wernher", "Wernher" }, { "Strategy_MechanicGuy", "Gus" },
            { "Strategy_Mortimer", "Mortimer" }, { "Strategy_PRGuy", "Walt" }, { "Strategy_ScienceGuy", "Linus" },
            { "Instructor_Jeb_MaleVeteran", "Jeb" }, { "Instructor_Bill_MaleVeteran", "Bill" },
            { "Instructor_Bob_MaleVeteran", "Bob" }, { "Instructor_Val_FemaleVeteran", "Val" },
        };

        private static readonly Dictionary<string, string> InstructorAnimationNames = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "idle", "Idle" }, { "idle_lookAround", "LookAround" }, { "idle_sigh", "Sigh" }, { "idle_wonder", "Wonder" },
            { "true_thumbsUp", "ThumbsUp" }, { "true_thumbUp", "ThumbsUp" }, { "true_nodA", "NodA" }, { "true_nodB", "NodB" }, { "true_smileA", "SmileA" },
            { "true_smileB", "SmileB" }, { "false_disappointed", "Disappointed" }, { "false_disagreeA", "DisagreeA" },
            { "false_disagreeB", "DisagreeB" }, { "false_disagreeC", "DisagreeC" }, { "false_sadA", "Sad" },
        };

        /// <summary>Each DIALOG_BOX of a DialogBox behaviour that a Dialog Box node can show; the rest stay as config.</summary>
        private bool ImportDialogBoxes(CfgNode b, INode end)
        {
            foreach (var kv in b.Values) if (kv.Key != "name" && kv.Key != "type") return false;
            var rest = new CfgNode("BEHAVIOUR");
            foreach (var kv in b.Values) rest.Values.Add(kv);
            int mapped = 0;
            foreach (var box in b.Nodes)
            {
                INode target = box.Name == "DIALOG_BOX" ? DockTarget(box.GetValue("condition", ""), box.GetValue("parameter"), end) : null;
                var values = target != null ? DialogBoxValues(box) : null;
                if (values == null)
                {
                    rest.Nodes.Add(box.Copy());
                    continue;
                }
                var n = NewNode("ActionCBDialogBox", Clean(box.GetValue("title")) ?? "Dialog Box", 0, 0);
                foreach (var kv in values.Values) n.Values.Values.Add(kv);
                Dock(n, target);
                mapped++;
                result.Mapped.Add("Dialog Box (" + box.GetValue("condition", "") + (box.HasValue("parameter") ? " " + box.GetValue("parameter") : "") + ")");
            }
            if (rest.Nodes.Count > 0) KeepBlock(rest, "behaviour " + Describe(b) + (mapped > 0 ? " (the dialog boxes no node can show)" : ""));
            return true;
        }

        /// <summary>A Dialog Box node's values for a DIALOG_BOX, or null if it has something the node can't show.</summary>
        private CfgNode DialogBoxValues(CfgNode box)
        {
            var v = new CfgNode("V");
            foreach (var kv in box.Values)
            {
                switch (kv.Key)
                {
                    case "condition": case "parameter": case "position": case "title": case "titleColor": case "width": case "height": break;
                    default: return null;
                }
            }
            string position = box.GetValue("position", "LEFT").Trim().ToUpperInvariant();
            if (position != "LEFT" && position != "CENTER" && position != "RIGHT") return null;
            if (!NumberOrMissing(box, "width") || !NumberOrMissing(box, "height")) return null;
            string titleColour = "Default";
            if (box.HasValue("titleColor") && !DialogColours.TryGetValue(box.GetValue("titleColor").Trim(), out titleColour)) titleColour = "Default";

            string picture = "None", instructor = "Gene", animation = "None", kerbalName = "", imageUrl = "", characterName = "", gender = "Male";
            int crewMember = 1;
            bool showName = true;
            var texts = new List<string>();
            string textColour = "Default";
            int fontSize = 20;
            foreach (var section in box.Nodes)
            {
                switch (section.Name)
                {
                    case "TEXT":
                    {
                        foreach (var kv in section.Values) if (kv.Key != "text" && kv.Key != "textColor" && kv.Key != "fontSize") return null;
                        if (texts.Count == 2 || !NumberOrMissing(section, "fontSize")) return null;
                        texts.Add(section.GetValue("text", ""));
                        if (texts.Count == 1)
                        {
                            if (section.HasValue("textColor") && !DialogColours.TryGetValue(section.GetValue("textColor").Trim(), out textColour)) textColour = "Default";
                            if (section.HasValue("fontSize")) fontSize = (int)Math.Round(Number(section.GetValue("fontSize"), 20));
                        }
                        break;
                    }
                    case "BREAK":
                        break;
                    case "INSTRUCTOR":
                    {
                        if (picture != "None") return null;
                        foreach (var kv in section.Values)
                            if (kv.Key != "name" && kv.Key != "animation" && kv.Key != "characterName" && kv.Key != "showName" && kv.Key != "textColor") return null;
                        if (!InstructorNames.TryGetValue(section.GetValue("name", "Instructor_Gene"), out instructor)) return null;
                        if (section.HasValue("animation") && !InstructorAnimationNames.TryGetValue(section.GetValue("animation"), out animation)) return null;
                        characterName = Clean(section.GetValue("characterName")) ?? "";
                        showName = section.GetBool("showName", true);
                        picture = "Instructor";
                        break;
                    }
                    case "KERBAL":
                    {
                        if (picture != "None") return null;
                        foreach (var kv in section.Values)
                            if (kv.Key != "characterName" && kv.Key != "crewIndex" && kv.Key != "gender" && kv.Key != "showName" && kv.Key != "textColor") return null;
                        showName = section.GetBool("showName", true);
                        if (section.HasValue("characterName")) { picture = "NamedKerbal"; kerbalName = Clean(section.GetValue("characterName")) ?? ""; }
                        else if (section.HasValue("crewIndex"))
                        {
                            if (!NumberOrMissing(section, "crewIndex")) return null;
                            picture = "CrewMember";
                            crewMember = (int)Math.Round(Number(section.GetValue("crewIndex"), 0)) + 1;
                        }
                        else
                        {
                            picture = "RandomKerbal";
                            gender = section.GetValue("gender", "Male") == "Female" ? "Female" : "Male";
                        }
                        break;
                    }
                    case "IMAGE":
                    {
                        if (picture != "None") return null;
                        foreach (var kv in section.Values) if (kv.Key != "url" && kv.Key != "characterName") return null;
                        imageUrl = (section.GetValue("url") ?? "").Trim();
                        if (imageUrl.Length == 0) return null;
                        characterName = Clean(section.GetValue("characterName")) ?? "";
                        picture = "Image";
                        break;
                    }
                    default:
                        return null;
                }
            }
            if (texts.Count == 0) return null;

            v.AddValue("boxTitle", Clean(box.GetValue("title")) ?? "");
            v.AddValue("titleColour", titleColour);
            v.AddValue("position", position == "LEFT" ? "Left" : position == "RIGHT" ? "Right" : "Center");
            v.AddValue("width", Num(Number(box.GetValue("width"), 0.8)));
            v.AddValue("height", Num(Number(box.GetValue("height"), 0)));
            v.AddValue("picture", picture);
            v.AddValue("instructor", instructor);
            v.AddValue("animation", animation);
            v.AddValue("kerbalName", kerbalName);
            v.AddValue("crewMember", crewMember.ToString(Inv));
            v.AddValue("gender", gender);
            v.AddValue("imageUrl", imageUrl);
            v.AddValue("characterName", characterName);
            v.AddValue("showName", showName ? "True" : "False");
            v.AddValue("text", DialogFieldText(texts[0]));
            v.AddValue("textColour", textColour);
            v.AddValue("fontSize", fontSize.ToString(Inv));
            v.AddValue("moreText", texts.Count > 1 ? DialogFieldText(texts[1]) : "");
            return v;
        }

        /// <summary>Dialog text as the node keeps it: line breaks (&amp;br; or \n) as "\n".</summary>
        private static string DialogFieldText(string text)
        {
            return (Clean(text) ?? "").Replace("&br;", "\\n");
        }

        // ---- Time Since Node links

        private void ResolveTimerLinks()
        {
            foreach (var link in timerLinks)
            {
                string from;
                INode target;
                if (link.Value.TimerFromStart)
                {
                    from = start.Id;
                }
                else if (link.Value.TimerFrom != null && nodeByParamName.TryGetValue(link.Value.TimerFrom, out target) && target != link.Key)
                {
                    from = target.Id;
                }
                else
                {
                    if (link.Value.TimerFrom != null)
                        result.Notes.Add("'" + link.Key.Title + "' counts from '" + link.Value.TimerFrom + "', which isn't an objective of its own here, " +
                                         "so it counts from the step before it.");
                    // The node must name one (the editor reports an empty link as missing)
                    from = StepBefore(link.Key).Id;
                }
                link.Key.Values.SetValue("nodeID", from);
            }
        }

        /// <summary>
        /// The step a node comes after: the node with the arrow to it, or, past a logic group's node, the step before
        /// the group (the group is only done after its branches). Start for the first step or one with no arrow to it.
        /// </summary>
        private INode StepBefore(INode node)
        {
            for (int guard = 0; guard < 100; guard++)
            {
                INode before = null;
                int count = 0;
                foreach (var n in nodes) if (n.To.Contains(node)) { before = n; count++; }
                if (count != 1 || before.Start) return start;
                bool logic = before.Module != null && !before.Module.StartsWith("Test", StringComparison.Ordinal);
                if (!logic) return before;
                node = before;
            }
            return start;
        }

        // ---- objective settings

        /// <summary>Keys every parameter may have, which go to an Objective Options node.</summary>
        private static readonly HashSet<string> OptionKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            "notes", "completedMessage", "rewardFunds", "rewardScience", "rewardReputation", "failureFunds", "failureReputation",
            "optional", "hidden", "hideChildren", "disableOnStateChange", "completeInSequence", "hideVesselName",
        };

        /// <summary>Whether the node for a parameter type reads every value of a key given more than once.</summary>
        private static bool ListKeyMapped(string type, string key)
        {
            switch (type)
            {
                case "ReachState": return key == "situation";   // (LANDED + SPLASHED only; anything else isn't mapped)
                case "HasCrew": return key == "kerbal" || key == "excludeKerbal";
                case "PartValidation": return key == "part" || key == "partModule" || key == "partModuleType";
                case "Docking": case "IsNotVessel": case "VesselConnectivity": case "Rendezvous": return key == "vessel";
                case "Duration": return key == "parameter";
                default: return false;
            }
        }

        /// <summary>The node for a PARAMETER with no parameters inside, or null if no Contract Builder node can hold it.</summary>
        private Mapped MapParameter(CfgNode p)
        {
            if (p.Nodes.Count > 0 && p.GetValue("type") != "HasResource" && p.GetValue("type") != "HasResourceCapacity") return null;
            return MapLeafWithOptions(p, null);
        }

        /// <summary>
        /// A leaf parameter and its options. <paramref name="group"/> is a group around it whose text and options it takes
        /// (a VesselParameterGroup with only this objective, or a Not), or null.
        /// </summary>
        private Mapped MapLeafWithOptions(CfgNode p, CfgNode group)
        {
            var known = new HashSet<string>(StringComparer.Ordinal) { "name", "type", "title" };
            var m = MapLeaf(p, p.GetValue("type", ""), known);
            if (m == null) return null;
            foreach (var kv in p.Values) if (!known.Contains(kv.Key) && !OptionKeys.Contains(kv.Key)) return null;
            // A key given more than once is a list in Contract Configurator; only the ones the node reads as lists can be mapped
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in p.Values)
            {
                if (!seen.Add(kv.Key) && !ListKeyMapped(p.GetValue("type", ""), kv.Key)) return null;
            }
            var own = m.Options;   // options the leaf itself set (a timer's texts)

            CfgNode options;
            if (group == null)
            {
                AddOptions(p, out options, m.CcValues);
                m.Title = Clean(p.GetValue("title"));
            }
            else
            {
                // The group's text and options are the objective's (on the outer parameter); the objective's own go
                // onto its parameter by type.
                AddOptions(group, out options, m.CcValues);
                string childType = CcTypeOf(m.Module);
                bool childOptions = false;
                foreach (var kv in p.Values) if (OptionKeys.Contains(kv.Key) && kv.Key != "completeInSequence") childOptions = true;
                if (childOptions || (p.HasValue("title") && group.HasValue("title")))
                {
                    if (childType == null) return null;
                    CfgNode childOwn;
                    var childValues = new List<KeyValuePair<string, string>>();
                    AddOptions(p, out childOwn, childValues);
                    if (childOwn != null)
                    {
                        foreach (var kv in childOwn.Values)
                        {
                            string key = kv.Key == "objectiveTitle" ? "title" : kv.Key;
                            string value = kv.Value;
                            if (key == "lockWhenComplete") { key = "disableOnStateChange"; value = value == "LockWhenComplete" ? "true" : "false"; }
                            else if (value == "True" || value == "False") value = value.ToLowerInvariant();
                            m.CcValues.Add(new KeyValuePair<string, string>(childType + "." + key, value));
                        }
                    }
                    foreach (var kv in childValues) m.CcValues.Add(new KeyValuePair<string, string>(childType + "." + kv.Key, kv.Value));
                }
                else if (Clean(p.GetValue("title")) != null)
                {
                    if (options == null) options = new CfgNode("O");
                    options.Values.Insert(0, Pair("objectiveTitle", Clean(p.GetValue("title"))));
                }
                m.Title = Clean(group.GetValue("title")) ?? Clean(p.GetValue("title"));
            }
            if (own != null)
            {
                if (options == null) options = new CfgNode("O");
                foreach (var kv in own.Values) options.SetValue(kv.Key, kv.Value);
            }
            m.Options = options;
            if (!Representable(m.Values.Values) || !Representable(m.CcValues) || (options != null && !Representable(options.Values))) return null;
            return m;
        }

        /// <summary>
        /// Whether values can be kept in the project as they are: a brace or // would end up changed (a .mission value
        /// can't hold them), so the parameter stays as config instead.
        /// </summary>
        private static bool Representable(List<KeyValuePair<string, string>> values)
        {
            foreach (var kv in values)
            {
                string v = kv.Value ?? "";
                if (v.IndexOf('{') >= 0 || v.IndexOf('}') >= 0 || v.Contains("//")) return false;
            }
            return true;
        }

        /// <summary>The Contract Configurator parameter type a node makes (for "Type.key" values), or null if it varies.</summary>
        private static string CcTypeOf(string module)
        {
            switch (module)
            {
                case "TestCBReachSpace": return "ReachSpace";
                case "TestCBReturnHome": return "ReturnHome";
                case "TestCBNewVessel": return "NewVessel";
                case "TestCBReachOrbit": return "Orbit";
                case "TestCBFlightConditions": return "ReachState";
                case "TestCBCollectScience": return "CollectScience";
                case "TestCBVesselAstronauts": return "HasCrew";
                case "TestCBCrewCapacity": return "HasCrewCapacity";
                case "TestCBHasAntenna": return "HasAntenna";
                case "TestCBVesselType": return "VesselIsType";
                case "TestCBHasParts": return "PartValidation";
                case "TestCBDocking": return "Docking";
                case "TestCBVesselDestroyed": return "VesselDestroyed";
                case "TestCBNotVessel": return "IsNotVessel";
                case "TestCBRTKSCConnection": return "KSCConnectivity";
                case "TestCBRTVesselConnection": return "VesselConnectivity";
                case "TestTimeSinceNode": return "Duration";
                case "TestDistance": return "Rendezvous";
                case "TestCBGeneratedOrbit": return "ReachSpecificOrbit";
                case "TestCBCarryPassengers": return "HasPassengers";
                case "TestCBRecoverPassengers": return "RecoverKerbal";
                case "TestCBVisitWaypoint": return "VisitWaypoint";
                default: return null;
            }
        }

        /// <summary>
        /// Puts a parameter's common settings (text, rewards, notes, optional...) into Objective Options values. Settings
        /// that are expressions go to <paramref name="ccValues"/>. completeInSequence is left out: the arrows do that.
        /// </summary>
        private static void AddOptions(CfgNode p, out CfgNode options, List<KeyValuePair<string, string>> ccValues)
        {
            var o = new CfgNode("O");
            foreach (var kv in p.Values)
            {
                if (!OptionKeys.Contains(kv.Key) || kv.Key == "completeInSequence") continue;
                string value = (kv.Value ?? "").Trim();
                switch (kv.Key)
                {
                    case "rewardFunds": case "rewardScience": case "rewardReputation": case "failureFunds": case "failureReputation":
                        double d;
                        if (double.TryParse(value, NumberStyles.Float, Inv, out d) && d >= 0) o.AddValue(kv.Key, Num(d));
                        else ccValues.Add(new KeyValuePair<string, string>(kv.Key, value));
                        break;
                    case "notes": case "completedMessage":
                        o.AddValue(kv.Key, Clean(value) ?? "");
                        break;
                    case "disableOnStateChange":
                        if (IsBool(value)) o.AddValue("lockWhenComplete", ParseBool(value) ? "LockWhenComplete" : "KeepUpdating");
                        else ccValues.Add(new KeyValuePair<string, string>(kv.Key, value));
                        break;
                    default:
                        if (IsBool(value)) o.AddValue(kv.Key, ParseBool(value) ? "True" : "False");
                        else ccValues.Add(new KeyValuePair<string, string>(kv.Key, value));
                        break;
                }
            }
            string title = Clean(p.GetValue("title"));
            if (title != null) o.Values.Insert(0, new KeyValuePair<string, string>("objectiveTitle", title));
            options = o.Values.Count > 0 ? o : null;
        }

        private static bool IsBool(string s)
        {
            bool b;
            return s != null && bool.TryParse(s.Trim(), out b);
        }

        private static bool IsNumber(string s)
        {
            double d;
            return s != null && double.TryParse(s.Trim(), NumberStyles.Float, Inv, out d);
        }

        private static KeyValuePair<string, string> Pair(string key, string value)
        {
            return new KeyValuePair<string, string>(key, value);
        }

        /// <summary>
        /// A number setting: the node's field gets it when it's a plain number (formatted by <paramref name="format"/>);
        /// an expression goes to the Contract Configurator values, and the field gets <paramref name="fallback"/>.
        /// </summary>
        private static void NumberField(CfgNode p, string key, Mapped m, HashSet<string> known, string field, string fallback, Func<double, string> format)
        {
            known.Add(key);
            string raw = p.GetValue(key);
            double d;
            if (raw == null) m.Values.AddValue(field, fallback);
            else if (double.TryParse(raw.Trim(), NumberStyles.Float, Inv, out d)) m.Values.AddValue(field, format(d));
            else
            {
                m.Values.AddValue(field, fallback);
                m.CcValues.Add(Pair(key, raw.Trim()));
            }
        }

        /// <summary>A min/max pair as the node's text fields (blank = no limit); expressions go to the Contract Configurator values.</summary>
        private static void RangeText(CfgNode p, Mapped m, HashSet<string> known, string minKey, string maxKey, string minField, string maxField)
        {
            NumberField(p, minKey, m, known, minField, "", Num);
            NumberField(p, maxKey, m, known, maxField, "", Num);
        }

        /// <summary>
        /// A body for a body field: the name, a Body variable, or "" for the contract's own (no targetBody, or @/targetBody).
        /// An expression no field can hold goes to the Contract Configurator values, and the field gets
        /// <paramref name="placeholder"/>.
        /// </summary>
        private string BodyField(CfgNode p, Mapped m, HashSet<string> known, string placeholder)
        {
            known.Add("targetBody");
            string raw = p.GetValue("targetBody");
            string body = Body(raw);
            if (body != null) return body;
            m.CcValues.Add(Pair("targetBody", raw.Trim()));
            return placeholder;
        }

        /// <summary>
        /// The body for a field that must name one: the parameter's own, else the contract's target body. When neither is
        /// a plain name or a Body variable, the placeholder (Kerbin), with the real one in the Contract Configurator values.
        /// </summary>
        private string RequiredBody(CfgNode p, Mapped m, HashSet<string> known)
        {
            string body = BodyField(p, m, known, "Kerbin");
            if (body.Length > 0) return body;
            if (!string.IsNullOrEmpty(contractTargetBody)) return contractTargetBody;
            m.CcValues.Add(Pair("targetBody", "@/targetBody"));
            return "Kerbin";
        }

        /// <summary>The test module for one parameter type; adds the keys it understands to <paramref name="known"/>.</summary>
        private Mapped MapLeaf(CfgNode p, string type, HashSet<string> known)
        {
            var m = new Mapped();
            var v = m.Values;
            switch (type)
            {
                case "ReachSpace": m.Module = "TestCBReachSpace"; return m;
                case "ReturnHome": m.Module = "TestCBReturnHome"; return m;
                case "NewVessel": m.Module = "TestCBNewVessel"; return m;

                case "ReachState":
                {
                    known.Add("situation");
                    string body = BodyField(p, m, known, "");
                    var sits = p.GetValues("situation");
                    string sit = sits.Count == 1 ? sits[0].Trim() : null;
                    if (sits.Count == 2 && sits.Contains("LANDED") && sits.Contains("SPLASHED")) sit = "LANDED_OR_SPLASHED";
                    else if (sits.Count > 1) return null;
                    bool onlyOrbit = body.Length > 0 && m.CcValues.Count == 0 && (sit == "ORBITING" || sit == "SUB_ORBITAL" || sit == "ESCAPING");
                    foreach (var kv in p.Values)
                        if (kv.Key != "name" && kv.Key != "type" && kv.Key != "title" && kv.Key != "targetBody" && kv.Key != "situation" && !OptionKeys.Contains(kv.Key))
                            onlyOrbit = false;
                    if (onlyOrbit)
                    {
                        m.Module = "TestCBReachOrbit";
                        v.AddValue("body", body);
                        v.AddValue("situation", sit == "SUB_ORBITAL" ? "SubOrbital" : sit == "ESCAPING" ? "Escaping" : "Orbiting");
                        return m;
                    }
                    m.Module = "TestCBFlightConditions";
                    v.AddValue("body", body);
                    string situation;
                    switch (sit ?? "")
                    {
                        case "": situation = "Any"; break;
                        case "LANDED": situation = "Landed"; break;
                        case "SPLASHED": situation = "Splashed"; break;
                        case "LANDED_OR_SPLASHED": situation = "LandedOrSplashed"; break;
                        case "PRELAUNCH": situation = "PreLaunch"; break;
                        case "FLYING": situation = "Flying"; break;
                        case "SUB_ORBITAL": situation = "SubOrbital"; break;
                        case "ORBITING": situation = "Orbiting"; break;
                        case "ESCAPING": situation = "Escaping"; break;
                        default: return null;
                    }
                    v.AddValue("situation", situation);
                    bool sea = p.HasValue("minAltitude") || p.HasValue("maxAltitude");
                    bool terrain = p.HasValue("minTerrainAltitude") || p.HasValue("maxTerrainAltitude");
                    if (sea && terrain) return null;
                    bool vac = p.HasValue("minDeltaVeeVacuum") || p.HasValue("maxDeltaVeeVacuum");
                    bool act = p.HasValue("minDeltaVeeActual") || p.HasValue("maxDeltaVeeActual");
                    if (vac && act) return null;
                    RangeText(p, m, known, terrain ? "minTerrainAltitude" : "minAltitude", terrain ? "maxTerrainAltitude" : "maxAltitude", "minAltitude", "maxAltitude");
                    v.AddValue("altitudeFrom", terrain ? "Terrain" : "SeaLevel");
                    RangeText(p, m, known, "minSpeed", "maxSpeed", "minSpeed", "maxSpeed");
                    known.Add("speedMode");
                    // No speedMode in Contract Configurator: surface speed while landed, splashed or flying, orbital otherwise
                    string speedMode = (p.GetValue("speedMode") ?? "").Trim().ToUpperInvariant();
                    if (speedMode != "" && speedMode != "ORBIT" && speedMode != "SURFACE") return null;
                    v.AddValue("speedMode", speedMode == "ORBIT" ? "Orbit" : speedMode == "SURFACE" ? "Surface" : "Automatic");
                    RangeText(p, m, known, "minRateOfClimb", "maxRateOfClimb", "minRateOfClimb", "maxRateOfClimb");
                    RangeText(p, m, known, "minAcceleration", "maxAcceleration", "minAcceleration", "maxAcceleration");
                    RangeText(p, m, known, vac ? "minDeltaVeeVacuum" : "minDeltaVeeActual", vac ? "maxDeltaVeeVacuum" : "maxDeltaVeeActual", "minDeltaV", "maxDeltaV");
                    v.AddValue("deltaVMode", vac ? "Vacuum" : "Actual");
                    known.Add("failWhenUnmet");
                    if (!IsBool(p.GetValue("failWhenUnmet") ?? "false")) return null;
                    v.AddValue("failWhenUnmet", p.GetBool("failWhenUnmet", false) ? "True" : "False");
                    // The biome (and anything else ReachState has but the node doesn't) as Contract Configurator values
                    known.Add("biome");
                    if (p.HasValue("biome")) m.CcValues.Add(Pair("biome", p.GetValue("biome").Trim()));
                    // The node needs something of its own to check
                    bool any = body.Length > 0 || situation != "Any";
                    foreach (var kv in v.Values)
                        if ((kv.Key.StartsWith("min", StringComparison.Ordinal) || kv.Key.StartsWith("max", StringComparison.Ordinal)) && kv.Value.Length > 0) any = true;
                    if (!any) return null;
                    return m;
                }

                case "HasPassengers":
                {
                    // The passengers of the contract's one SpawnPassengers (see PlanPassengers)
                    if (passengerValues == null || !CountsAllPassengers(p, known)) return null;
                    m.Module = "TestCBCarryPassengers";
                    foreach (var kv in passengerValues.Values) v.AddValue(kv.Key, kv.Value);
                    return m;
                }

                case "RecoverKerbal":
                {
                    // Without Kerbals of its own, the Kerbals the contract spawns: here, its passengers
                    if (passengerValues == null || !CountsAllPassengers(p, known)) return null;
                    m.Module = "TestCBRecoverPassengers";
                    // (the Carry Passengers node is picked once it's made, see ImportParameters)
                    v.AddValue("passengersNode", Guid.Empty.ToString());
                    return m;
                }

                case "VisitWaypoint":
                {
                    // A waypoint of the WaypointGenerator(s), which became Specify Waypoint nodes in the same order (see PlanWaypoints)
                    if (waypointNodeList == null) return null;
                    foreach (var key in new[] { "index", "distance", "horizontalDistance", "showMessages", "hideOnCompletion" }) known.Add(key);
                    m.Module = "TestCBVisitWaypoint";
                    string index = (p.GetValue("index") ?? "0").Trim();
                    int i;
                    if (int.TryParse(index, NumberStyles.Integer, Inv, out i))
                    {
                        if (i < 0 || i >= waypointNodeList.Count) return null;
                        v.AddValue("waypointNode", waypointNodeList[i].Id);
                        v.AddValue("indexExpression", "");
                    }
                    else
                    {
                        v.AddValue("waypointNode", Guid.Empty.ToString());
                        v.AddValue("indexExpression", index);
                    }
                    v.AddValue("distance", (p.GetValue("distance") ?? "").Trim());
                    v.AddValue("horizontalDistance", (p.GetValue("horizontalDistance") ?? "").Trim());
                    string messages = (p.GetValue("showMessages") ?? "false").Trim();
                    string hide = (p.GetValue("hideOnCompletion") ?? "true").Trim();
                    if (!IsBool(messages) || !IsBool(hide)) return null;
                    v.AddValue("showMessages", ParseBool(messages) ? "True" : "False");
                    v.AddValue("hideOnCompletion", ParseBool(hide) ? "True" : "False");
                    return m;
                }

                case "ReachSpecificOrbit":
                {
                    // The orbit it must reach, from the OrbitGenerator (see PlanGeneratedOrbits)
                    if (generatedOrbits == null) return null;
                    known.Add("index"); known.Add("deviationWindow");
                    // (Contract Configurator doesn't read a targetBody here: the orbit has its own)
                    known.Add("targetBody");
                    int index;
                    if (!int.TryParse(p.GetValue("index", "0").Trim(), NumberStyles.Integer, Inv, out index) || index < 0 || index >= generatedOrbits.Count) return null;
                    m.Module = "TestCBGeneratedOrbit";
                    foreach (var kv in generatedOrbits[index].Values) v.AddValue(kv.Key, kv.Value);
                    v.AddValue("deviationWindow", (p.GetValue("deviationWindow") ?? "10").Trim());
                    return m;
                }

                case "Orbit":
                {
                    m.Module = "TestCBReachOrbit";
                    known.Add("situation");
                    string body = RequiredBody(p, m, known);
                    string sit = p.GetValue("situation", "ORBITING");
                    if (sit != "ORBITING" && sit != "SUB_ORBITAL" && sit != "ESCAPING") return null;
                    v.AddValue("body", body);
                    v.AddValue("situation", sit == "SUB_ORBITAL" ? "SubOrbital" : sit == "ESCAPING" ? "Escaping" : "Orbiting");
                    foreach (var pair in new[] { "ApA", "PeA", "Altitude", "Inclination", "Eccentricity", "ArgumentOfPeriapsis" })
                    {
                        foreach (var key in new[] { "min" + pair, "max" + pair })
                        {
                            known.Add(key);
                            string raw = p.GetValue(key);
                            double d;
                            if (raw == null) v.AddValue(key, "0");
                            else if (double.TryParse(raw.Trim(), NumberStyles.Float, Inv, out d) && d >= 0) v.AddValue(key, Num(d));
                            else { v.AddValue(key, "0"); m.CcValues.Add(Pair(key, raw.Trim())); }
                        }
                    }
                    foreach (var key in new[] { "minPeriod", "maxPeriod" })
                    {
                        known.Add(key);
                        string raw = p.GetValue(key);
                        double seconds = Seconds(raw, 0);
                        if (seconds < 0) { v.AddValue(key + "Minutes", "0"); m.CcValues.Add(Pair(key, raw.Trim())); }
                        else v.AddValue(key + "Minutes", Num(seconds / 60.0));
                    }
                    return m;
                }

                case "CollectScience":
                {
                    m.Module = "TestCBCollectScience";
                    known.Add("biome"); known.Add("situation"); known.Add("location"); known.Add("experiment"); known.Add("recoveryMethod");
                    if (p.GetValues("experiment").Count > 1 || p.HasValue("subject")) return null;
                    string body = BodyField(p, m, known, "");
                    // A biome needs its body in the node; expressions are kept as they are
                    string biome = (p.GetValue("biome") ?? "").Trim();
                    bool biomeExpression = biome.Length > 0 && !IsPlainName(biome);
                    if (biome.Length > 0 && !biomeExpression && (body.Length == 0 || body.StartsWith("@/", StringComparison.Ordinal))) biomeExpression = true;
                    if (biomeExpression) { m.CcValues.Add(Pair("biome", biome)); biome = ""; }
                    string situation = (p.GetValue("situation") ?? "Any").Trim();
                    if (Array.IndexOf(new[] { "Any", "SrfLanded", "SrfSplashed", "FlyingLow", "FlyingHigh", "InSpaceLow", "InSpaceHigh" }, situation) < 0)
                    {
                        m.CcValues.Add(Pair("situation", situation));
                        situation = "Any";
                    }
                    string location = p.GetValue("location", "Any");
                    if (location != "Any" && location != "Surface" && location != "Space") return null;
                    string recovery = (p.GetValue("recoveryMethod") ?? "None").Trim();
                    string data;
                    switch (recovery)
                    {
                        case "None": data = "CollectOnly"; break;
                        case "Recover": case "Transmit": case "RecoverOrTransmit": case "Ideal": data = recovery; break;
                        default: data = "CollectOnly"; m.CcValues.Add(Pair("recoveryMethod", recovery)); break;
                    }
                    // The experiment is a text field, so an expression can stay in it
                    v.AddValue("experiment", (p.GetValue("experiment") ?? "").Trim());
                    v.AddValue("body", body);
                    v.AddValue("biome", biome);
                    v.AddValue("situation", situation);
                    v.AddValue("location", location);
                    v.AddValue("data", data);
                    return m;
                }

                case "HasCrew":
                {
                    m.Module = "TestCBVesselAstronauts";
                    known.Add("trait"); known.Add("kerbal"); known.Add("excludeKerbal");
                    string trait = (p.GetValue("trait") ?? "Any").Trim();
                    if (trait != "Any" && trait != "Pilot" && trait != "Engineer" && trait != "Scientist" && trait != "Tourist")
                    {
                        m.CcValues.Add(Pair("trait", trait));
                        trait = "Any";
                    }
                    v.AddValue("trait", trait);
                    NumberField(p, "minExperience", m, known, "minExperience", "0", Whole);
                    NumberField(p, "maxExperience", m, known, "maxExperience", "5", Whole);
                    NumberField(p, "minCrew", m, known, "minCount", "1", Whole);
                    NumberField(p, "maxCrew", m, known, "maxCount", "0", d => Whole(d > 1000 ? 0 : d));
                    // Kerbal names are text, so expressions (e.g. @/crew) can stay in them
                    v.AddValue("kerbals", string.Join(", ", p.GetValues("kerbal").ToArray()));
                    v.AddValue("excludeKerbals", string.Join(", ", p.GetValues("excludeKerbal").ToArray()));
                    // CC's maxCrew = 0 means none (the node's 0 means no limit), and with no maxCrew, minCrew = 0
                    // means any crew (the node's "at least 0" means none)
                    if (p.GetValue("maxCrew") != null && Number(p.GetValue("maxCrew"), -1) == 0) m.CcValues.Add(Pair("maxCrew", "0"));
                    else if (p.GetValue("maxCrew") == null && Number(p.GetValue("minCrew"), 1) == 0) m.CcValues.Add(Pair("maxCrew", ""));
                    return m;
                }

                case "HasCrewCapacity":
                {
                    m.Module = "TestCBCrewCapacity";
                    NumberField(p, "minCapacity", m, known, "minCapacity", "1", Whole);
                    NumberField(p, "maxCapacity", m, known, "maxCapacity", "0", d => Whole(d > 1000 ? 0 : d));
                    if (p.GetValue("maxCapacity") != null && Number(p.GetValue("maxCapacity"), -1) == 0) m.CcValues.Add(Pair("maxCapacity", "0"));
                    return m;
                }

                case "HasResource":
                case "HasResourceCapacity":
                {
                    m.Module = "TestCBHasResource";
                    var resources = p.GetNodes("RESOURCE");
                    if (resources.Count != 1 || p.Nodes.Count != 1) return null;
                    var r = resources[0];
                    foreach (var kv in r.Values) if (kv.Key != "resource" && kv.Key != "minQuantity" && kv.Key != "maxQuantity") return null;
                    if (!IsPlainName(r.GetValue("resource")) || !NumberOrMissing(r, "minQuantity") || !NumberOrMissing(r, "maxQuantity")) return null;
                    v.AddValue("measure", type == "HasResourceCapacity" ? "Capacity" : "Amount");
                    v.AddValue("resource", r.GetValue("resource"));
                    v.AddValue("minQuantity", Num(Number(r.GetValue("minQuantity"), 0.01)));
                    double max = Number(r.GetValue("maxQuantity"), 0);
                    v.AddValue("maxQuantity", Num(max > 1e30 ? 0 : max));
                    return m;
                }

                case "HasAntenna":
                {
                    m.Module = "TestCBHasAntenna";
                    known.Add("antennaType");
                    string kind = p.GetValue("antennaType", "TRANSMIT");
                    string antenna = kind == "RELAY" ? "Relay" : kind == "EITHER" ? "Either" : kind == "TRANSMIT" ? "Transmit" : null;
                    if (antenna == null) return null;
                    v.AddValue("antennaType", antenna);
                    NumberField(p, "minAntennaPower", m, known, "minAntennaPower", "0", Num);
                    NumberField(p, "maxAntennaPower", m, known, "maxAntennaPower", "0", d => Num(d > 1e30 ? 0 : d));
                    return m;
                }

                case "VesselIsType":
                {
                    m.Module = "TestCBVesselType";
                    known.Add("vesselType");
                    string vt = p.GetValue("vesselType", "");
                    if (Array.IndexOf(new[] { "Ship", "Station", "Base", "Lander", "Probe", "Relay", "Rover", "Plane", "EVA" }, vt) < 0) return null;
                    v.AddValue("vesselType", vt);
                    return m;
                }

                case "PartValidation":
                {
                    m.Module = "TestCBHasParts";
                    string key = null;
                    foreach (var k in new[] { "part", "partModule", "partModuleType", "category", "manufacturer" })
                    {
                        known.Add(k);
                        if (!p.HasValue(k)) continue;
                        if (key != null) return null;
                        key = k;
                    }
                    if (key == null) return null;
                    var values = p.GetValues(key);
                    if ((key == "category" || key == "manufacturer") && values.Count > 1) return null;
                    v.AddValue("check", key == "part" ? "Part" : key == "partModule" ? "PartModule" : key == "partModuleType" ? "PartModuleType"
                                        : key == "category" ? "Category" : "Manufacturer");
                    v.AddValue("value", string.Join(", ", values.ToArray()));
                    NumberField(p, "minCount", m, known, "minCount", "1", Whole);
                    NumberField(p, "maxCount", m, known, "maxCount", "0", d => Whole(d > 1e6 ? 0 : d));
                    // "At least 0" with no maximum is always met in Contract Configurator, but means "none" on the node
                    if (Number(p.GetValue("minCount"), 1) == 0 && !p.HasValue("maxCount")) return null;
                    return m;
                }

                case "Docking":
                case "IsNotVessel":
                case "VesselConnectivity":
                {
                    known.Add("vessel");
                    var vessels = p.GetValues("vessel");
                    if (vessels.Count != 1 || !CanResolveVessel(vessels[0], false)) return null;
                    if (type == "Docking")
                    {
                        // Docking needs a vessel group for the first vessel, and no docked vessel to name
                        if (p.HasValue("defineDockedVessel")) return null;
                        m.Module = "TestCBDocking";
                    }
                    else if (type == "IsNotVessel")
                    {
                        m.Module = "TestCBNotVessel";
                    }
                    else
                    {
                        m.Module = "TestCBRTVesselConnection";
                        known.Add("hasConnectivity");
                        if (!IsBool(p.GetValue("hasConnectivity") ?? "true")) return null;
                        v.AddValue("connected", p.GetBool("hasConnectivity", true) ? "True" : "False");
                    }
                    m.OtherVessel = vessels[0];
                    return m;
                }

                case "Rendezvous":
                {
                    // Stock Distance node, from the group's vessel to the other one
                    if (!catalog.ByModule.ContainsKey("TestDistance")) return null;
                    known.Add("vessel");
                    var vessels = p.GetValues("vessel");
                    if (vessels.Count != 1 || !CanResolveVessel(vessels[0], false)) return null;
                    m.Module = "TestDistance";
                    m.OtherVessel = vessels[0];
                    v.AddValue("distanceFromTarget", "Vessel");
                    v.AddValue("distanceToTarget", "Vessel");
                    v.AddValue("calculationType", "StraightLine");
                    v.AddValue("comparisonOperator", "LessThan");
                    NumberField(p, "distance", m, known, "distance", "2000", Num);
                    return m;
                }

                case "KSCConnectivity":
                {
                    m.Module = "TestCBRTKSCConnection";
                    known.Add("hasConnectivity");
                    if (!IsBool(p.GetValue("hasConnectivity") ?? "true")) return null;
                    v.AddValue("connected", p.GetBool("hasConnectivity", true) ? "True" : "False");
                    return m;
                }

                case "VesselDestroyed":
                {
                    m.Module = "TestCBVesselDestroyed";
                    known.Add("mustImpactTerrain");
                    if (!IsBool(p.GetValue("mustImpactTerrain") ?? "false")) return null;
                    v.AddValue("mustImpactTerrain", p.GetBool("mustImpactTerrain", false) ? "True" : "False");
                    return m;
                }

                case "Duration":
                {
                    // Time Since Node: from the step before it, from acceptance, or from a named objective
                    if (!catalog.ByModule.ContainsKey("TestTimeSinceNode")) return null;
                    m.Module = "TestTimeSinceNode";
                    known.Add("duration"); known.Add("startCriteria"); known.Add("parameter");
                    known.Add("preWaitText"); known.Add("waitingText"); known.Add("completionText");
                    double seconds = Seconds(p.GetValue("duration"), -1);
                    if (seconds <= 0) return null;
                    string criteria = p.GetValue("startCriteria", "");
                    if (criteria == "" || criteria == "CONTRACT_ACCEPTANCE")
                    {
                        // Counts while everything before it is complete: from the start if nothing is, from the step
                        // before if those are locked once complete; otherwise no node does that
                        string plan;
                        durationStarts.TryGetValue(p, out plan);
                        if (plan == null || plan == "custom") return null;
                        if (plan == "start") m.TimerFromStart = true;
                        else m.TimerFrom = plan;
                    }
                    else if (criteria == "PARAMETER_COMPLETION")
                    {
                        var from = p.GetValues("parameter");
                        if (from.Count != 1) return null;
                        m.TimerFrom = from[0];
                    }
                    else if (criteria.Length > 0) return null;
                    v.AddValue("time", Num(seconds));
                    v.AddValue("comparisonOperator", "GreaterThan");
                    // Days and years depend on the game's calendar (Kerbin or Earth time), so they're kept as written
                    string durationText = p.GetValue("duration").Trim();
                    if (durationText.IndexOfAny(new[] { 'd', 'y', 'D', 'Y' }) >= 0)
                    {
                        string error;
                        string cc = ContractNodes.CcDuration(durationText, out error);
                        if (cc != null)
                        {
                            if (m.Options == null) m.Options = new CfgNode("O");
                            m.Options.AddValue("timerDuration", cc);
                        }
                    }
                    v.AddValue("nodeID", Guid.Empty.ToString());   // (none: the step before it)
                    // Its texts go to Objective Options
                    foreach (var pair in new[] { new[] { "preWaitText", "timerWaitText" }, new[] { "waitingText", "timerCountingText" }, new[] { "completionText", "timerDoneText" } })
                    {
                        string text = Clean(p.GetValue(pair[0]));
                        if (text == null || text == "\"\"") continue;
                        if (m.Options == null) m.Options = new CfgNode("O");
                        m.Options.AddValue(pair[1], text);
                    }
                    return m;
                }

                default:
                    return null;
            }
        }

        /// <summary>
        /// A parameter's targetBody for a body field: "" when it has none (or uses the contract's, @/targetBody, which
        /// is what no body means), the name, a Body variable of this contract, or null if it's an expression no field can hold.
        /// </summary>
        private string Body(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Trim() == "@/targetBody") return "";
            value = value.Trim();
            if (IsPlainName(value)) return value;
            string name = ContractVariables.ReferenceName(value);
            string kind;
            if (name != null && value == "@/" + name && variableKinds.TryGetValue(name, out kind) && kind == "Body") return value;
            return null;
        }

        // ------------------------------------------------------------------
        // Kept config
        // ------------------------------------------------------------------

        private void KeepBlock(CfgNode block, string what)
        {
            customCfg.Nodes.Add(block.Copy());
            result.Kept.Add(what);
        }

        private static string Describe(CfgNode n)
        {
            string type = n.GetValue("type", "");
            string name = n.GetValue("name", "");
            return name.Length > 0 && name != type ? type + " '" + name + "'" : type;
        }

        // ------------------------------------------------------------------
        // Nodes and layout
        // ------------------------------------------------------------------

        private INode NewNode(string module, string title, float x, float y)
        {
            var n = new INode { Module = module, Title = title, X = x, Y = y };
            nodes.Add(n);
            return n;
        }

        private static void Dock(INode child, INode parent)
        {
            child.Dock = parent;
            parent.Docked.Add(child);
        }

        private float SetupY()
        {
            return 300 + 175 * setupRow++;
        }

        private static void PlaceDocked(INode n)
        {
            for (int i = 0; i < n.Docked.Count; i++)
            {
                n.Docked[i].X = n.X;
                n.Docked[i].Y = n.Y + 150 * (i + 1);
            }
        }

        private string NodeTitle(string module, string fallback)
        {
            NodeInfo info;
            return catalog.ByModule.TryGetValue(module, out info) && !string.IsNullOrEmpty(info.DisplayName) ? info.DisplayName : fallback;
        }

        // ------------------------------------------------------------------
        // Writing the .mission file
        // ------------------------------------------------------------------

        private static readonly Dictionary<string, string> Colors = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Location", "#73D2D6" }, { "Vessel", "#3475F0" }, { "Kerbal", "#08AE55" }, { "Spawnable", "#E19D31" },
            { "ResourcesAndScience", "#C3F948" }, { "Utility", "#F68834" }, { "Contract", "#7F7F7F" }, { "Start", "#B2BBC5" },
        };

        private string Write(CfgNode missionBase)
        {
            var root = new CfgNode("");
            var mission = root.AddNode("MISSION");
            var rng = new Random();
            mission.AddValue("id", Guid.NewGuid().ToString());
            mission.AddValue("expansionVersion", "1.12.1");
            mission.AddValue("title", Single(result.Title));
            // The converter uses the briefing as the description when Contract Settings has none, and a contract without a
            // description gets one made up from its topic and subject, so only the contract's own description goes here.
            mission.AddValue("briefing", Single(Clean(contract.GetValue("description")) ?? ""));
            mission.AddValue("author", "Contract Builder import");
            mission.AddValue("modsBriefing", "");
            mission.AddValue("hardIcon", "False");
            mission.AddValue("difficulty", "Intermediate");
            mission.AddValue("isBriefingSet", "True");
            mission.AddValue("seed", rng.Next(1, int.MaxValue).ToString(Inv));
            mission.AddValue("flag", "Squad/Flags/default");
            mission.AddValue("bannerMenu", "default.png");
            mission.AddValue("bannerSuccess", "default.png");
            mission.AddValue("bannerFail", "default.png");
            mission.AddValue("isScoreEnabled", "False");
            mission.AddValue("maxScore", "0");
            mission.AddValue("steamPublishedFileId", "0");
            mission.AddValue("historyId", Guid.NewGuid().ToString());
            mission.AddValue("activeNodeID", start.Id);
            mission.AddValue("currentScore", "0");
            mission.AddValue("exportName", "");
            mission.AddValue("missionNameAtLastExport", "");
            mission.AddValue("isStarted", "False");
            mission.AddValue("isEnded", "False");
            mission.AddValue("isSuccesful", "False");
            mission.AddValue("briefingNodeActive", "False");
            mission.AddValue("cameraLockMode", "Flight");
            mission.AddValue("cameraLockOptions", "Unlock");

            var situation = missionBase != null ? missionBase.GetNode("SITUATION") : null;
            if (situation == null) throw new InvalidDataException("The import base (SITUATION) is missing.");
            mission.AddNode(situation.Copy());
            mission.AddNode("SCOREMODULES");
            var awards = missionBase.GetNode("AWARDMODULES");
            mission.AddNode(awards != null ? awards.Copy() : new CfgNode("AWARDMODULES"));

            var nodesRoot = mission.AddNode("NODES");
            foreach (var n in nodes) nodesRoot.AddNode(WriteNode(n));
            mission.AddNode("TAGS");

            var editor = root.AddNode("EDITOR_STATUS");
            editor.AddValue("canvasPosition", "600,-100,0");
            editor.AddValue("zoomLevel", "0.8");

            var sb = new StringBuilder();
            foreach (var n in root.Nodes) n.Write(sb, 0);
            return sb.ToString();
        }

        private CfgNode WriteNode(INode n)
        {
            var node = new CfgNode("NODE");
            NodeInfo info = null;
            if (!n.Start && !catalog.ByModule.TryGetValue(n.Module, out info))
                throw new InvalidDataException("The Contract Builder's node for " + n.Module + " wasn't found.");
            bool test = info != null && info.Module.StartsWith("Test", StringComparison.Ordinal);
            string category = n.Start ? "Start" : info.Category;

            node.AddValue("title", Single(n.Title));
            node.AddValue("id", n.Id);
            node.AddValue("description", n.Start ? "" : Single(info.Description));
            node.AddValue("category", category);
            node.AddValue("showScreenMessage", "False");
            node.AddValue("msgTime", "5");
            node.AddValue("editorPosition", Num(n.X) + "," + Num(n.Y));
            node.AddValue("isStartNode", n.Start ? "True" : "False");
            node.AddValue("isEndNode", n.End ? "True" : "False");
            node.AddValue("message", "");
            node.AddValue("dockedIndex", "0");
            node.AddValue("isObjective", info != null && info.IsObjective ? "True" : "False");
            node.AddValue("isCatchAll", n.CatchAll ? "True" : "False");
            node.AddValue("isEvent", "False");
            node.AddValue("activateOnceOnly", "True");
            node.AddValue("activatedUT", "0");
            node.AddValue("isLogicNode", info != null && info.IsLogic ? "True" : "False");
            node.AddValue("basicNodeSource", n.Start ? "" : info.Name);
            node.AddValue("basicNodeIconURL", n.Start ? "" : info.Icon);
            string color;
            node.AddValue("nodeColor", Colors.TryGetValue(category, out color) ? color : "#7F7F7F");
            if (n.Dock != null) node.AddValue("dockParentNodeID", n.Dock.Id);
            node.AddValue("missionEndOptions", n.Fail ? "Fail" : "Success");

            var from = new List<INode>();
            foreach (var other in nodes) if (other.To.Contains(n)) from.Add(other);
            if (from.Count > 0)
            {
                var fromNodes = node.AddNode("FROMNODES");
                foreach (var f in from)
                {
                    var fn = fromNodes.AddNode("FROMNODE");
                    fn.AddValue("nodeID", f.Id);
                    fn.AddValue("connectorColor", "#FFFFFF");
                }
            }
            if (n.To.Count > 0)
            {
                var to = node.AddNode("TONODEIDS");
                foreach (var t in n.To) to.AddValue("nodeID", t.Id);
            }

            if (n.Start)
            {
                var body = node.AddNode("NODEBODY_PARAMETERS");
                var mp = body.AddNode("MODULE_PARAMETER");
                mp.AddValue("module", "MissionSituation");
                mp.AddValue("parameter", "startUT");
            }
            else
            {
                var module = new CfgNode(test ? "TESTMODULE" : "ACTIONMODULE");
                module.AddValue("name", info.Module);
                module.AddValue("title", Single(n.Title));
                foreach (var p in info.Sap) module.AddValue("parametersDisplayedInSAP", p);
                if (!test)
                {
                    module.AddValue("restartOnSceneLoad", "False");
                    module.AddValue("isRunning", "False");
                }
                foreach (var kv in n.Values.Values) module.AddValue(kv.Key, Single(kv.Value));
                foreach (var c in n.Values.Nodes) module.AddNode(c.Copy());

                var groups = node.AddNode("TESTGROUPS");
                var group = groups.AddNode("TESTGROUP");
                group.AddValue("title", "");
                if (test) group.AddNode(module);
                else node.AddNode("ACTIONS").AddNode(module);

                var body = node.AddNode("NODEBODY_PARAMETERS");
                foreach (var p in info.Body)
                {
                    var mp = body.AddNode("MODULE_PARAMETER");
                    mp.AddValue("module", info.Module);
                    mp.AddValue("parameter", p);
                }
            }
            if (n.Docked.Count > 0)
            {
                var docked = node.AddNode("DOCKEDNODEIDS");
                foreach (var d in n.Docked) docked.AddValue("nodeID", d.Id);
            }
            return node;
        }

        // ------------------------------------------------------------------
        // Values
        // ------------------------------------------------------------------

        /// <summary>Text for a one-line config value (no line breaks, braces or //; a line break is kept as \n).</summary>
        private static string Single(string text)
        {
            return CfgNode.SanitizeText(EscapeLineBreaks(text ?? ""));
        }

        /// <summary>Contract Configurator text with its line breaks kept (as \n), or null if empty.</summary>
        private static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string s = CfgNode.SanitizeText(EscapeLineBreaks(text));
            return s.Length > 0 ? s : null;
        }

        /// <summary>
        /// KSP turns "\n" in a config value into a real line break when it loads it, and a config value can't hold
        /// one, so it's written back as "\n" (which KSP turns into a line break again) rather than a space.
        /// </summary>
        private static string EscapeLineBreaks(string text)
        {
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\\n");
        }

        private static readonly Regex PlainName = new Regex(@"^[A-Za-z][A-Za-z0-9_ .\-']*$");
        private static bool IsPlainName(string s) { return !string.IsNullOrEmpty(s) && PlainName.IsMatch(s); }

        private static readonly Regex VesselNamePattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9_ .\-']*$");
        private static bool IsPlainVesselName(string s) { return !string.IsNullOrEmpty(s) && VesselNamePattern.IsMatch(s); }

        private static bool ParseBool(string s)
        {
            bool b;
            return s != null && bool.TryParse(s.Trim(), out b) && b;
        }

        private static bool NumberOrMissing(CfgNode n, string key)
        {
            string s = n.GetValue(key);
            double d;
            return s == null || double.TryParse(s.Trim(), NumberStyles.Float, Inv, out d);
        }

        private static double Number(string s, double fallback)
        {
            double d;
            return s != null && double.TryParse(s.Trim(), NumberStyles.Float, Inv, out d) ? d : fallback;
        }

        private static string Num(double d) { return CfgNode.FormatNumber(d); }
        private static string Whole(double d) { return Math.Round(d).ToString(Inv); }

        private static readonly Regex DurationPart = new Regex(@"(\d+(?:\.\d+)?)\s*([ydhms])", RegexOptions.IgnoreCase);

        /// <summary>
        /// A duration in seconds: "5d 3h", "1y", or a plain number (seconds). Kerbin time: 6-hour days, 426-day years.
        /// Returns fallback if missing, -1 if it can't be read.
        /// </summary>
        private static double Seconds(string s, double fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            double plain;
            if (double.TryParse(s.Trim(), NumberStyles.Float, Inv, out plain)) return plain;
            double total = 0;
            int matched = 0;
            foreach (Match m in DurationPart.Matches(s))
            {
                double n = double.Parse(m.Groups[1].Value, Inv);
                switch (char.ToLowerInvariant(m.Groups[2].Value[0]))
                {
                    case 'y': total += n * 426 * 21600; break;
                    case 'd': total += n * 21600; break;
                    case 'h': total += n * 3600; break;
                    case 'm': total += n * 60; break;
                    default: total += n; break;
                }
                matched += m.Length;
            }
            // Every part of the text must be a number with a unit ("2d 3h"), or it's an expression
            if (matched == 0 || DurationPart.Replace(s, "").Trim().Length > 0) return -1;
            return total;
        }

        /// <summary>Days for expiry, deadlines and cooldowns: a plain number is days, a duration ("10d", "1y 5d") is converted.</summary>
        private static double Days(string s, double fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            double plain;
            if (double.TryParse(s.Trim(), NumberStyles.Float, Inv, out plain)) return plain;
            double seconds = Seconds(s, -1);
            return seconds < 0 ? fallback : seconds / 21600.0;
        }
    }
}
