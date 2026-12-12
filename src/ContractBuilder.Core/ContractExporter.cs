using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ContractBuilder.Core
{
    /// <summary>Writes a converted contract (and its craft files) to disk.</summary>
    public static class ContractExporter
    {
        public const string GroupFileName = "CB_ContractGroup.cfg";

        /// <summary>Default agency for the group's contracts (a contract's own agent overrides it).</summary>
        public const string GroupAgent = "Jebediah Kerman's Junkyard and Spacecraft Parts Co";

        /// <summary>
        /// Converts the mission and, if nothing blocks it, writes
        /// &lt;gameDataPath&gt;/&lt;GameDataFolder&gt;/&lt;FolderName&gt;/&lt;FolderName&gt;.cfg plus any craft files, where
        /// GameDataFolder comes from the Contract Group node (default ContractBuilder/Contracts).
        /// An export-report.txt is written next to it. Nothing is written when the export is blocked.
        /// </summary>
        public static ExportResult Export(MissionFile mission, ExportOptions options, string gameDataPath)
        {
            var result = MissionConverter.Convert(mission, options);
            if (result.Success)
            {
                string contractsRoot = ContractsRoot(gameDataPath, result);
                WarnAboutOldCopies(gameDataPath, result);
                Directory.CreateDirectory(contractsRoot);
                string folder = Path.Combine(contractsRoot, result.FolderName);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, result.FolderName + ".cfg"), result.ToConfigText(), new UTF8Encoding(false));
                foreach (var craft in result.Crafts)
                {
                    string dest = Path.Combine(folder, craft.RelativeDestination.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Copy(craft.SourcePath, dest, true);
                }
                WriteGroups(contractsRoot, result);
                File.WriteAllText(Path.Combine(folder, "export-report.txt"), result.Report.ToText(), new UTF8Encoding(false));
            }
            return result;
        }

        /// <summary>The folder the contract's folder and its group file are written to.</summary>
        public static string ContractsRoot(string gameDataPath, ExportResult result)
        {
            string relative = result.GameDataFolder ?? ContractNodes.DefaultExportFolder;
            return Path.Combine(gameDataPath, relative.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// When a contract is exported somewhere other than the default folder, an earlier export of it (or of its
        /// group) may still be in the default folder. KSP would load both, so the player is told to delete the old one.
        /// Nothing is deleted here.
        /// </summary>
        private static void WarnAboutOldCopies(string gameDataPath, ExportResult result)
        {
            if (string.Equals(result.GameDataFolder ?? ContractNodes.DefaultExportFolder, ContractNodes.DefaultExportFolder,
                              StringComparison.OrdinalIgnoreCase)) return;
            string defaultRoot = Path.Combine(gameDataPath, ContractNodes.DefaultExportFolder.Replace('/', Path.DirectorySeparatorChar));
            string oldFolder = Path.Combine(defaultRoot, result.FolderName);
            if (Directory.Exists(oldFolder))
            {
                result.Report.Warn(null, "An earlier export of this contract is still in GameData/" + ContractNodes.DefaultExportFolder +
                                         "/" + result.FolderName + ". Delete that folder, or KSP will load the contract twice.");
            }
            string groupName = result.GroupName;
            if (groupName != null && groupName != DefaultGroupName && File.Exists(Path.Combine(defaultRoot, GroupFileFor(groupName))))
            {
                result.Report.Warn(null, "An earlier copy of the group file " + GroupFileFor(groupName) + " is still in GameData/" +
                                         ContractNodes.DefaultExportFolder + ". Delete it, or KSP will load the group twice.");
            }
        }

        /// <summary>
        /// File (in the contracts folder) that defines a contract group: CB_ContractGroup.cfg for the Contract Builder's
        /// default group, CB_Group_&lt;name&gt;.cfg for groups set with a Contract Group node.
        /// </summary>
        public static string GroupFileFor(string groupName)
        {
            return groupName == DefaultGroupName ? GroupFileName : "CB_Group_" + groupName + ".cfg";
        }

        public const string DefaultGroupName = "ContractBuilder";

        /// <summary>Value in a group part naming its parent group (never written to a group file).</summary>
        public const string ParentKey = "cbParentGroup";

        private const string PartPrefix = "CB_GroupPart_";
        private const string PartExtension = ".cbpart";

        /// <summary>
        /// Writes the contract's groups. Every export leaves a "part" next to the contract folders
        /// (CB_GroupPart_&lt;group&gt;__&lt;contract&gt;.cbpart, which KSP doesn't load) holding its group's settings, parent
        /// and group variables. The group files are then rebuilt from all the parts in the folder: one file per
        /// outermost group (CB_Group_&lt;name&gt;.cfg), with its child groups inside it. The latest export of a group
        /// sets its display name, agency and limits; group variables are collected from every contract of the group.
        /// </summary>
        public static void WriteGroups(string contractsRoot, ExportResult result)
        {
            if (result.Group == null) return;
            string group = result.GroupName;
            var part = result.Group.Copy();
            foreach (var data in result.GroupData) part.AddNode(data.Copy());
            string partPath = Path.Combine(contractsRoot, PartFile(group, result.ContractName));
            var sb = new StringBuilder();
            sb.Append("// Contract Builder working file for the group '").Append(group).Append("' from the contract '")
              .Append(result.ContractName).Append("'.\r\n// KSP doesn't load it; Contract Builder rebuilds the group files from these. Keep it with the contract.\r\n");
            part.Write(sb, 0);
            File.WriteAllText(partPath, sb.ToString(), new UTF8Encoding(false));

            // The same contract in another group earlier: its old part would keep adding to that group
            foreach (var old in Directory.GetFiles(contractsRoot, PartPrefix + "*__" + Safe(result.ContractName) + PartExtension))
            {
                if (!string.Equals(Path.GetFullPath(old), Path.GetFullPath(partPath), StringComparison.OrdinalIgnoreCase))
                {
                    File.WriteAllText(old, "// No longer used: '" + result.ContractName + "' is now in the group '" + group + "'.\r\n", new UTF8Encoding(false));
                }
            }

            result.RootGroupName = ComposeGroups(contractsRoot, group, partPath, result.Report);
        }

        private static string Safe(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "") sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
            return sb.ToString();
        }

        private static string PartFile(string group, string contract)
        {
            return PartPrefix + Safe(group) + "__" + Safe(contract) + PartExtension;
        }

        private sealed class GroupInfo
        {
            public string Name;
            public CfgNode Settings;
            public DateTime Newest = DateTime.MinValue;
            public string Parent;
            /// <summary>Group variables by name, with the contract (part) that wrote them.</summary>
            public readonly Dictionary<string, KeyValuePair<CfgNode, DateTime>> Data = new Dictionary<string, KeyValuePair<CfgNode, DateTime>>();
        }

        private static readonly string[] DataMetaKeys = { "type", "hidden", "requiredValue", "title", "uniquenessCheck" };

        private static string DataName(CfgNode data)
        {
            foreach (var kv in data.Values)
            {
                if (Array.IndexOf(DataMetaKeys, kv.Key) < 0) return kv.Key;
            }
            return null;
        }

        /// <summary>
        /// Rebuilds every group file in the folder from the parts. Returns the outermost group of currentGroup's tree.
        /// </summary>
        private static string ComposeGroups(string contractsRoot, string currentGroup, string currentPart, ExportReport report)
        {
            var groups = new Dictionary<string, GroupInfo>();
            foreach (var file in Directory.GetFiles(contractsRoot, PartPrefix + "*" + PartExtension))
            {
                CfgNode node = null;
                try
                {
                    var root = CfgNode.Load(file);
                    foreach (var n in root.Nodes) if (n.Name == "CONTRACT_GROUP") { node = n; break; }
                }
                catch (Exception)
                {
                    report.Warn(null, "Couldn't read the group working file " + Path.GetFileName(file) + "; it was skipped.");
                }
                if (node == null) continue;
                string name = node.GetValue("name");
                if (string.IsNullOrEmpty(name)) continue;
                bool current = string.Equals(Path.GetFullPath(file), Path.GetFullPath(currentPart), StringComparison.OrdinalIgnoreCase);
                // The export being made is always the newest
                DateTime when = current ? DateTime.MaxValue : File.GetLastWriteTimeUtc(file);

                GroupInfo info;
                if (!groups.TryGetValue(name, out info)) groups[name] = info = new GroupInfo { Name = name };
                if (when >= info.Newest)
                {
                    info.Newest = when;
                    info.Settings = node;
                    info.Parent = node.GetValue(ParentKey);
                }
                foreach (var data in node.Nodes)
                {
                    if (data.Name != "DATA") continue;
                    string key = DataName(data);
                    if (key == null) continue;
                    KeyValuePair<CfgNode, DateTime> existing;
                    if (info.Data.TryGetValue(key, out existing))
                    {
                        if (!SameNode(existing.Key, data) && (current || existing.Value == DateTime.MaxValue))
                        {
                            report.Warn(null, "Group variable '" + key + "' of the group '" + name + "' is set differently by another contract " +
                                              "of the group; this export's version is used. Keep it the same in every contract.");
                        }
                        if (when < existing.Value) continue;
                    }
                    info.Data[key] = new KeyValuePair<CfgNode, DateTime>(data, when);
                }
            }
            if (!groups.ContainsKey(currentGroup)) return currentGroup;

            // Parents that no contract defines yet: an existing group file's settings, or just the name
            var missing = new List<string>();
            foreach (var g in groups.Values)
            {
                if (!string.IsNullOrEmpty(g.Parent) && !groups.ContainsKey(g.Parent) && !missing.Contains(g.Parent)) missing.Add(g.Parent);
            }
            foreach (var name in missing)
            {
                var placeholder = ExistingGroupFile(contractsRoot, name);
                if (placeholder == null)
                {
                    placeholder = new CfgNode("CONTRACT_GROUP");
                    placeholder.AddValue("name", name);
                    placeholder.AddValue("displayName", name);
                    placeholder.AddValue("minVersion", "2.0.0");
                    placeholder.AddValue("agent", GroupAgent);
                    report.Note(null, "No contract defines the parent group '" + name + "' yet, so it's written with just its name. " +
                                      "Give one contract a Contract Group called '" + name + "' to set its display name, agency and limits.");
                }
                groups[name] = new GroupInfo { Name = name, Settings = placeholder, Parent = null };
            }

            // Loops (A inside B inside A) can't be nested: those groups become outermost groups
            foreach (var g in groups.Values)
            {
                var seen = new HashSet<string> { g.Name };
                for (string p = g.Parent; !string.IsNullOrEmpty(p); p = groups[p].Parent)
                {
                    if (!seen.Add(p))
                    {
                        report.Warn(null, "The groups '" + g.Name + "' and '" + p + "' are each other's parent (through Parent group), " +
                                          "so '" + g.Name + "' is written as an outermost group.");
                        g.Parent = null;
                        break;
                    }
                }
            }

            string currentRoot = currentGroup;
            while (!string.IsNullOrEmpty(groups[currentRoot].Parent)) currentRoot = groups[currentRoot].Parent;

            foreach (var g in groups.Values)
            {
                if (!string.IsNullOrEmpty(g.Parent)) continue;
                var tips = new List<string>();
                var node = BuildTree(g, groups, tips, true);
                foreach (var tip in tips) node.AddValue("tip", tip);
                WriteGroupFile(contractsRoot, g.Name, node);
            }

            // Groups that are now inside another one: an old file of their own would load them twice
            foreach (var g in groups.Values)
            {
                if (string.IsNullOrEmpty(g.Parent)) continue;
                string path = Path.Combine(contractsRoot, GroupFileFor(g.Name));
                if (!File.Exists(path)) continue;
                string root = g.Name;
                while (!string.IsNullOrEmpty(groups[root].Parent)) root = groups[root].Parent;
                string stub = "// The contract group '" + g.Name + "' is now inside " + GroupFileFor(root) + ".\r\n" +
                              "// This file is left empty so KSP doesn't load the group twice. It can be deleted.\r\n";
                if (File.ReadAllText(path) == stub) continue;
                File.WriteAllText(path, stub, new UTF8Encoding(false));
                report.Note(null, GroupFileFor(g.Name) + " was emptied: the group '" + g.Name + "' is now inside " + GroupFileFor(root) + ".");
            }
            return currentRoot;
        }

        private static CfgNode BuildTree(GroupInfo g, Dictionary<string, GroupInfo> groups, List<string> tips, bool outermost)
        {
            var node = new CfgNode("CONTRACT_GROUP");
            foreach (var kv in g.Settings.Values)
            {
                if (kv.Key == ParentKey) continue;
                // Contract Configurator only reads loading-screen tips from outermost groups
                if (kv.Key == "tip") { if (!tips.Contains(kv.Value)) tips.Add(kv.Value); continue; }
                node.AddValue(kv.Key, kv.Value);
            }
            var names = new List<string>(g.Data.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (var key in names) node.AddNode(g.Data[key].Key.Copy());
            var children = new List<string>();
            foreach (var other in groups.Values) if (other.Parent == g.Name) children.Add(other.Name);
            children.Sort(StringComparer.Ordinal);
            foreach (var child in children) node.AddNode(BuildTree(groups[child], groups, tips, false));
            return node;
        }

        private static CfgNode ExistingGroupFile(string contractsRoot, string name)
        {
            string path = Path.Combine(contractsRoot, GroupFileFor(name));
            if (!File.Exists(path)) return null;
            try
            {
                foreach (var n in CfgNode.Load(path).Nodes)
                {
                    if (n.Name != "CONTRACT_GROUP" || n.GetValue("name") != name) continue;
                    var settings = new CfgNode("CONTRACT_GROUP");
                    settings.Values.AddRange(n.Values);
                    return settings;
                }
            }
            catch (Exception)
            {
                // Unreadable: use a placeholder
            }
            return null;
        }

        private static bool SameNode(CfgNode a, CfgNode b)
        {
            var sa = new StringBuilder();
            var sb = new StringBuilder();
            a.Write(sa, 0);
            b.Write(sb, 0);
            return sa.ToString() == sb.ToString();
        }

        /// <summary>Writes a group file (rewritten only when its content changes).</summary>
        private static void WriteGroupFile(string contractsRoot, string name, CfgNode group)
        {
            string path = Path.Combine(contractsRoot, GroupFileFor(name));
            var sb = new StringBuilder();
            sb.Append("// Contract group for contracts created with Contract Builder.\r\n");
            sb.Append("// Contracts in this group need this file to load: share it along with them.\r\n");
            group.Write(sb, 0);
            string text = sb.ToString();
            if (File.Exists(path) && File.ReadAllText(path) == text) return;
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
