using System;
using System.Collections.Generic;
using System.IO;

namespace ContractBuilder.Core
{
    /// <summary>A Mission Builder node (one box on the canvas).</summary>
    public sealed class MissionNode
    {
        public string Id;
        public string Title;
        public bool IsStart;
        public bool IsEnd;
        public bool EndIsSuccess;
        public bool IsCatchAll;
        public string DockParentId;
        public readonly List<string> ToIds = new List<string>();
        public readonly List<string> DockedIds = new List<string>();

        /// <summary>Test groups: the node passes when ANY group passes; a group passes when ALL its modules pass.</summary>
        public readonly List<List<CfgNode>> TestGroups = new List<List<CfgNode>>();

        /// <summary>Every test module of the node, across its test groups.</summary>
        public IEnumerable<CfgNode> AllTests
        {
            get { foreach (var g in TestGroups) foreach (var t in g) yield return t; }
        }
        public readonly List<CfgNode> Actions = new List<CfgNode>();
        public CfgNode Raw;

        public bool HasTests
        {
            get
            {
                foreach (var g in TestGroups) if (g.Count > 0) return true;
                return false;
            }
        }

        public string DisplayName
        {
            get { return string.IsNullOrEmpty(Title) ? Id : Title; }
        }
    }

    /// <summary>A vessel declared by the mission (start vessel choices or "Spawn Vessel" actions).</summary>
    public sealed class MissionVessel
    {
        public string PersistentId;
        public string Name;
        public bool PlayerCreated;
        public string CraftFile;
        public string Facility;

        /// <summary>
        /// A Spawn Vessel's vessel name. With no craft picked the editor stores a localisation tag
        /// (shown as "Unnamed Vessel"), which would end up as the vessel's name in the contract.
        /// </summary>
        public static string ShipName(CfgNode vs)
        {
            string name = vs != null ? vs.GetValue("ship", "Vessel") : "Vessel";
            if (string.IsNullOrEmpty(name) || name.StartsWith("#")) return "Unnamed Vessel";
            return name;
        }
    }

    /// <summary>A parsed .mission file plus the graph built from it.</summary>
    public sealed class MissionFile
    {
        public string SourcePath;
        public string SourceDirectory;
        public CfgNode Mission;

        public string Id;
        public string Title;
        public string Briefing;
        public string StartType;
        public string StartVesselId;

        public readonly Dictionary<string, MissionNode> Nodes = new Dictionary<string, MissionNode>();
        public readonly List<MissionNode> NodeOrder = new List<MissionNode>();
        public readonly Dictionary<string, MissionVessel> Vessels = new Dictionary<string, MissionVessel>();

        /// <summary>
        /// Vessels that come into existence mid-flight (e.g. a stage that separates) get a
        /// "mapped" id that points back at the vessel they came from.
        /// </summary>
        public readonly Dictionary<string, string> MappedVesselIds = new Dictionary<string, string>();
        public MissionNode StartNode;

        public static MissionFile Load(string path)
        {
            if (Directory.Exists(path)) path = Path.Combine(path, "persistent.mission");
            var root = CfgNode.Load(path);
            var mf = FromConfig(root);
            mf.SourcePath = Path.GetFullPath(path);
            mf.SourceDirectory = Path.GetDirectoryName(mf.SourcePath);
            return mf;
        }

        public static MissionFile FromConfig(CfgNode root)
        {
            var mission = root.Name == "MISSION" ? root : root.GetNode("MISSION");
            if (mission == null) throw new InvalidDataException("No MISSION node found - is this a .mission file?");

            var mf = new MissionFile();
            mf.Mission = mission;
            mf.Id = mission.GetValue("id", "");
            mf.Title = mission.GetValue("title", mission.GetValue("idName", "Untitled Mission"));
            mf.Briefing = mission.GetValue("briefing", "");

            var situation = mission.GetNode("SITUATION");
            if (situation != null)
            {
                mf.StartType = situation.GetValue("startType", "");
                mf.StartVesselId = situation.GetValue("startVessel", "");
            }

            var nodesRoot = mission.GetNode("NODES");
            if (nodesRoot == null) throw new InvalidDataException("Mission has no NODES section.");

            foreach (var cn in nodesRoot.GetNodes("NODE"))
            {
                var n = new MissionNode
                {
                    Raw = cn,
                    Id = cn.GetValue("id", ""),
                    Title = cn.GetValue("title", ""),
                    IsStart = cn.GetBool("isStartNode"),
                    IsEnd = cn.GetBool("isEndNode"),
                    EndIsSuccess = !string.Equals(cn.GetValue("missionEndOptions", "Success"), "Fail", StringComparison.OrdinalIgnoreCase),
                    IsCatchAll = cn.GetBool("isCatchAll"),
                    DockParentId = cn.GetValue("dockParentNodeID", null),
                };

                var to = cn.GetNode("TONODEIDS");
                if (to != null) n.ToIds.AddRange(to.GetValues("nodeID"));
                var docked = cn.GetNode("DOCKEDNODEIDS");
                if (docked != null) n.DockedIds.AddRange(docked.GetValues("nodeID"));

                var groups = cn.GetNode("TESTGROUPS");
                if (groups != null)
                {
                    foreach (var g in groups.GetNodes("TESTGROUP"))
                    {
                        n.TestGroups.Add(g.GetNodes("TESTMODULE"));
                    }
                }
                var actions = cn.GetNode("ACTIONS");
                if (actions != null) n.Actions.AddRange(actions.GetNodes("ACTIONMODULE"));

                if (!string.IsNullOrEmpty(n.Id) && !mf.Nodes.ContainsKey(n.Id))
                {
                    mf.Nodes.Add(n.Id, n);
                    mf.NodeOrder.Add(n);
                }
                if (n.IsStart && mf.StartNode == null) mf.StartNode = n;

                foreach (var action in n.Actions)
                {
                    if (action.GetValue("name") != "ActionCreateVessel") continue;
                    var vs = action.GetNode("VESSELSITUATION");
                    if (vs == null) continue;
                    var loc = vs.GetNode("LOCATION");
                    var v = new MissionVessel
                    {
                        PersistentId = vs.GetValue("persistentId", ""),
                        Name = MissionVessel.ShipName(vs),
                        PlayerCreated = vs.GetBool("playerCreated"),
                        CraftFile = vs.GetValue("craftFile", ""),
                        Facility = loc != null ? loc.GetValue("facility", "VAB") : "VAB",
                    };
                    if (!string.IsNullOrEmpty(v.PersistentId) && !mf.Vessels.ContainsKey(v.PersistentId))
                    {
                        mf.Vessels.Add(v.PersistentId, v);
                    }
                }
            }

            CollectMappedVessels(mission, mf.MappedVesselIds);

            // Docked nodes refer to their parent; make sure the parent's list is complete
            foreach (var n in mf.NodeOrder)
            {
                if (string.IsNullOrEmpty(n.DockParentId)) continue;
                MissionNode parent;
                if (mf.Nodes.TryGetValue(n.DockParentId, out parent) && !parent.DockedIds.Contains(n.Id))
                {
                    parent.DockedIds.Add(n.Id);
                }
            }
            return mf;
        }

        private static void CollectMappedVessels(CfgNode node, Dictionary<string, string> into)
        {
            foreach (var child in node.Nodes)
            {
                if (child.Name == "MAPPEDVESSEL")
                {
                    string mapped = child.GetValue("mappedId");
                    string original = child.GetValue("originalId");
                    if (!string.IsNullOrEmpty(mapped) && !string.IsNullOrEmpty(original) && !into.ContainsKey(mapped))
                    {
                        into.Add(mapped, original);
                    }
                }
                else
                {
                    CollectMappedVessels(child, into);
                }
            }
        }

        public MissionNode Get(string id)
        {
            MissionNode n;
            return id != null && Nodes.TryGetValue(id, out n) ? n : null;
        }
    }
}
