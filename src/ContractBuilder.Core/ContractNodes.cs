using System;
using System.Collections.Generic;
using System.Globalization;

namespace ContractBuilder.Core
{
    /// <summary>
    /// The Contract Builder's own node types (Contract Settings and Requirements). They aren't
    /// objectives: the converter collects them from anywhere on the canvas, connected or not,
    /// and turns them into contract-level settings and REQUIREMENT nodes.
    ///
    /// Module names and value keys here must match the plugin's ActionModule classes
    /// (src/ContractBuilder/Nodes/ContractNodeModules.cs).
    /// </summary>
    public static class ContractNodes
    {
        public const string SettingsModule = "ActionContractSettings";

        /// <summary>Names a vessel the contract tracks (defined here, or by an earlier contract).</summary>
        public const string ContractVessel = "ActionContractVessel";
        /// <summary>A Contract Configurator waypoint that Visit Waypoint objectives pick (and other waypoints can be near).</summary>
        public const string Waypoint = "ActionCBWaypoint";

        /// <summary>Extra settings for a Spawn Vessel or Spawn Kerbal node (owner, type, single part, place, orientation...).</summary>
        public const string SpawnOptions = "ActionCBSpawnOptions";

        /// <summary>
        /// The id a Contract Vessel node has in vessel pickers: a stable hash of its node id (so copies of the
        /// node get their own), with the top bit set to keep it apart from real vessel persistent ids.
        /// The plugin and the converter must agree on this.
        /// </summary>
        public static uint ContractVesselKey(string nodeId)
        {
            uint h = 2166136261;
            foreach (char c in (nodeId ?? "").ToLowerInvariant())
            {
                h ^= c;
                h *= 16777619;
            }
            return h | 0x80000000u;
        }

        /// <summary>Docked onto an objective node: per-parameter options.</summary>
        public const string ObjectiveOptions = "ActionObjectiveOptions";

        /// <summary>Variables: a contract variable (DATA), and a node docked onto an objective that makes it use them.</summary>
        public const string ContractVariable = "ActionContractVariable";
        /// <summary>The CONTRACT_GROUP the contract belongs to (name, display name, agency, limits).</summary>
        public const string ContractGroup = "ActionContractGroup";
        public const string UseVariables = "ActionUseVariables";
        /// <summary>Docked onto an objective: repeat it for each body or biome in a list (CC ITERATOR).</summary>
        public const string RepeatForEach = "ActionCBRepeatForEach";
        /// <summary>Contract Configurator config typed in (or imported), added to the contract unchanged.</summary>
        public const string CustomConfig = "ActionCBCustomConfig";
        /// <summary>Objective: one Contract Configurator PARAMETER typed in (or imported).</summary>
        public const string CustomParameter = "TestCBCustomParameter";
        /// <summary>Where Custom Config / Custom Objective keep their config (a child node of the module).</summary>
        public const string RawConfigNode = "CONFIG";
        public const string RawConfigText = "configText";
        /// <summary>Objective Options' "Contract Configurator values": key = value lines set on the objective's parameter.</summary>
        public const string CcValuesNode = "CCVALUES";
        public const string CcValuesText = "ccValuesText";

        private static readonly System.Text.RegularExpressions.Regex DurationToken =
            new System.Text.RegularExpressions.Regex(@"(\d+(?:\.\d+)?)\s*([a-z]*)");

        /// <summary>
        /// A timer duration typed in (Objective Options' "Timer: duration"): a number of seconds ("90"), or whole numbers
        /// with units y, d, h, m, s ("10d", "1y 30d", "2h 30m"). Returns it the way Contract Configurator reads it (units in
        /// the order y d h m s, which it needs; days and years follow the game's calendar), or null and an error.
        /// </summary>
        public static string CcDuration(string text, out string error)
        {
            error = null;
            string s = (text ?? "").Trim().ToLowerInvariant();
            if (s.Length == 0) { error = "it's empty"; return null; }
            double plain;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out plain))
            {
                long seconds = (long)Math.Round(plain);
                if (seconds <= 0) { error = "it must be at least 1 second"; return null; }
                if (seconds > int.MaxValue) { error = "it's too long"; return null; }
                return seconds.ToString(CultureInfo.InvariantCulture) + "s";
            }
            const string units = "ydhms";
            var totals = new long[units.Length];
            int pos = 0;
            bool any = false;
            foreach (System.Text.RegularExpressions.Match m in DurationToken.Matches(s))
            {
                if (s.Substring(pos, m.Index - pos).Replace(",", " ").Trim().Length > 0) { error = "use numbers with units, e.g. 10d or 2h 30m"; return null; }
                pos = m.Index + m.Length;
                string unit = m.Groups[2].Value;
                if (unit.Length != 1 || units.IndexOf(unit[0]) < 0)
                {
                    error = unit.Length == 0 ? "give every number a unit (y, d, h, m or s), e.g. 1d 6h"
                                             : "'" + unit + "' isn't a unit; use y, d, h, m (minutes) or s";
                    return null;
                }
                if (m.Groups[1].Value.IndexOf('.') >= 0) { error = "use whole numbers, e.g. 1d 3h instead of 1.5d"; return null; }
                long n;
                if (!long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out n) || n > int.MaxValue) { error = "a number is too big"; return null; }
                totals[units.IndexOf(unit[0])] += n;
                any = true;
            }
            if (!any || s.Substring(pos).Replace(",", " ").Trim().Length > 0) { error = "use a number of seconds, or numbers with units, e.g. 10d or 2h 30m"; return null; }
            var parts = new List<string>();
            for (int i = 0; i < units.Length; i++)
            {
                if (totals[i] > int.MaxValue) { error = "a number is too big"; return null; }
                if (totals[i] > 0) parts.Add(totals[i].ToString(CultureInfo.InvariantCulture) + units[i]);
            }
            if (parts.Count == 0) { error = "it must be more than 0"; return null; }
            return string.Join(" ", parts.ToArray());
        }
        /// <summary>Effect: change a counter kept between contracts (Contract Configurator's persistent data).</summary>
        public const string ChangeCounter = "ActionCBCounter";

        /// <summary>Logic-group flow nodes: arrows out start branches that rejoin at one node.</summary>
        public const string AnyOrder = "ActionCBAllAnyOrder";   // All Of (any order)
        public const string AnyOf = "ActionCBAnyOf";
        public const string AtLeast = "ActionCBAtLeast";
        public const string AtMost = "ActionCBAtMost";
        public const string NoneOf = "ActionCBNoneOf";

        public const string RequireTech = "ActionRequireTech";
        public const string RequireContract = "ActionRequireContract"; // completed or currently active
        public const string RequireBodyProgress = "ActionRequireBodyProgress";
        public const string RequireReputation = "ActionRequireReputation";
        public const string RequireFunds = "ActionRequireFunds";
        public const string RequireScience = "ActionRequireScience";
        public const string RequireFacility = "ActionRequireFacility";
        public const string RequireAstronaut = "ActionRequireAstronaut";
        public const string RequireExpansion = "ActionRequireExpansion";
        public const string RequireCanResearch = "ActionRequireCanResearch";
        public const string RequireRecord = "ActionRequireRecord";
        public const string RequireOrbitalSurvey = "ActionRequireOrbitalSurvey";
        public const string RequireValidVessel = "ActionRequireValidVessel";
        public const string RequirementGroup = "ActionRequirementGroup";
        public const string RequireCounter = "ActionRequireCounter";
        public const string RequireExpression = "ActionRequireExpression";

        // Need other mods (the plugin only offers these nodes when the mod is installed)
        public const string RequireSCANsatCoverage = "ActionRequireSCANsatCoverage";
        public const string RequireSCANsatLocation = "ActionRequireSCANsatLocation";
        public const string RequireRTCoverage = "ActionRequireRTCoverage";
        public const string RequireRTActiveRange = "ActionRequireRTActiveRange";


        private static readonly HashSet<string> RequirementModules = new HashSet<string>
        {
            RequireTech, RequireContract, RequireBodyProgress, RequireReputation,
            RequireFunds, RequireScience, RequireFacility, RequireAstronaut, RequireExpansion,
            RequireCanResearch, RequireRecord, RequireOrbitalSurvey, RequireValidVessel, RequirementGroup,
            RequireSCANsatCoverage, RequireSCANsatLocation, RequireRTCoverage, RequireRTActiveRange,
            RequireCounter, RequireExpression,
        };

        public static bool IsRequirementModule(string moduleName)
        {
            return moduleName != null && RequirementModules.Contains(moduleName);
        }

        private static double Reward(CfgNode m, string key, double fallback, Dictionary<string, string> expressions)
        {
            string raw = (m.GetValue(key) ?? "").Trim();
            if (raw.Length == 0) return 0;
            double d;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return d;
            expressions[key] = CfgNode.SanitizeText(raw);
            return 0;
        }

        /// <summary>Copies the Contract Settings node's values over the export options.</summary>
        public static void ApplySettings(CfgNode m, ExportOptions o)
        {
            // Each reward is a number, or a variable / expression (kept as text for the converter)
            var expressions = new Dictionary<string, string>();
            o.RewardFunds = Reward(m, "rewardFunds", o.RewardFunds, expressions);
            o.RewardScience = Reward(m, "rewardScience", o.RewardScience, expressions);
            o.RewardReputation = Reward(m, "rewardReputation", o.RewardReputation, expressions);
            o.AdvanceFunds = Reward(m, "advanceFunds", o.AdvanceFunds, expressions);
            o.FailureFunds = Reward(m, "failureFunds", o.FailureFunds, expressions);
            o.FailureReputation = Reward(m, "failureReputation", o.FailureReputation, expressions);
            o.RewardExpressions = expressions;
            o.Repeatable = m.GetBool("repeatable", o.Repeatable);
            o.MaxCompletions = (int)Math.Max(0, Math.Round(m.GetDouble("maxCompletions", o.MaxCompletions)));
            o.MaxSimultaneous = (int)Math.Max(0, Math.Round(m.GetDouble("maxSimultaneous", o.MaxSimultaneous)));
            o.Deadline = m.GetDouble("deadlineDays", o.Deadline);
            o.MinExpiry = m.GetDouble("minExpiryDays", o.MinExpiry);
            o.MaxExpiry = m.GetDouble("maxExpiryDays", o.MaxExpiry);
            o.Declinable = m.GetBool("declinable", o.Declinable);
            o.Cancellable = m.GetBool("cancellable", o.Cancellable);
            o.AutoAccept = m.GetBool("autoAccept", o.AutoAccept);
            o.OneStepAtATime = m.GetBool("oneStepAtATime", o.OneStepAtATime);

            switch (m.GetValue("prestige", "Any"))
            {
                case "Trivial": o.Prestige = new[] { "Trivial" }; break;
                case "Significant": o.Prestige = new[] { "Significant" }; break;
                case "Exceptional": o.Prestige = new[] { "Exceptional" }; break;
                case "TrivialOrSignificant": o.Prestige = new[] { "Trivial", "Significant" }; break;
                case "SignificantOrExceptional": o.Prestige = new[] { "Significant", "Exceptional" }; break;
                default: o.Prestige = null; break;
            }

            o.Agent = Text(m, "agent");
            o.TargetBody = Text(m, "targetBody");
            o.Description = Text(m, "description");
            o.Synopsis = Text(m, "synopsis");
            o.Topic = Text(m, "topic");
            o.Subject = Text(m, "subject");
            o.CompletedMessage = Text(m, "completedMessage");
            o.Notes = Text(m, "notes");
            o.GenericTitle = Text(m, "genericTitle");
            o.GenericDescription = Text(m, "genericDescription");
            o.Tag = Text(m, "tag");
            o.SortKey = Text(m, "sortKey");
        }

        /// <summary>
        /// The CONTRACT_GROUP for a Contract Group node, or the default group (defaultName, the Contract Builder's own)
        /// when there's no node. Returns null and sets error if the node isn't filled in properly.
        /// </summary>
        public static CfgNode BuildGroup(CfgNode m, string defaultName, out string error)
        {
            error = null;
            var g = new CfgNode("CONTRACT_GROUP");
            if (m == null)
            {
                g.AddValue("name", defaultName);
                g.AddValue("displayName", "Contract Builder");
                g.AddValue("minVersion", "2.0.0");
                g.AddValue("agent", ContractExporter.GroupAgent);
                return g;
            }
            string name = (m.GetValue("groupName") ?? "").Trim();
            if (!ContractVariables.IsValidName(name))
            {
                error = "Contract Group: the group name must start with a letter and use only letters, digits and _ (e.g. MunProgram).";
                return null;
            }
            g.AddValue("name", name);
            string parent = (m.GetValue("parentGroup") ?? "").Trim();
            if (parent.Length > 0)
            {
                if (!ContractVariables.IsValidName(parent))
                {
                    error = "Contract Group: the parent group name must start with a letter and use only letters, digits and _.";
                    return null;
                }
                if (parent == name) { error = "Contract Group: a group can't be its own parent."; return null; }
                // Only for the Contract Builder's group file composer (ContractExporter); never written to the cfg
                g.AddValue(ContractExporter.ParentKey, parent);
            }
            g.AddValue("displayName", Text(m, "displayName") ?? name);
            g.AddValue("minVersion", "2.0.0");
            g.AddValue("agent", Text(m, "agent") ?? ContractExporter.GroupAgent);
            int maxCompletions = (int)Math.Round(m.GetDouble("maxCompletions", 0));
            int maxSimultaneous = (int)Math.Round(m.GetDouble("maxSimultaneous", 0));
            if (maxCompletions < 0 || maxSimultaneous < 0) { error = "Contract Group: the limits can't be negative."; return null; }
            if (maxCompletions > 0) g.AddValue("maxCompletions", maxCompletions);
            if (maxSimultaneous > 0) g.AddValue("maxSimultaneous", maxSimultaneous);

            // Loading-screen tips (Contract Configurator reads them from the root CONTRACT_GROUP nodes)
            foreach (string tip in (m.GetValue("tips") ?? "").Split('|'))
            {
                string t = CfgNode.SanitizeText(tip);
                if (t.Length > 0) g.AddValue("tip", t);
            }

            // Contract types turned off while the group is installed
            var disabled = new List<string>();
            if (m.GetBool("disableStockContracts", false)) disabled.AddRange(StockContractTypes);
            foreach (string part in (m.GetValue("disabledContractTypes") ?? "").Split(',', ';', ' '))
            {
                string type = part.Trim();
                if (type.Length == 0) continue;
                if (!IsTypeName(type))
                {
                    error = "Contract Group: '" + type + "' isn't a contract type name (letters, digits, _ and . only). " +
                            "Separate several with commas.";
                    return null;
                }
                if (!disabled.Contains(type)) disabled.Add(type);
            }
            foreach (string type in disabled) g.AddValue("disabledContractType", type);
            return g;
        }

        /// <summary>KSP's own contract types (base game, Making History, Breaking Ground), as Contract Configurator names them.</summary>
        public static readonly string[] StockContractTypes =
        {
            "ARMContract", "BaseContract", "CollectScience", "CometSampleContract", "ExplorationContract", "GrandTour",
            "ISRUContract", "PartTest", "PlantFlag", "RecoverAsset", "SatelliteContract", "StationContract", "SurveyContract",
            "TourismContract", "OrbitalConstructionContract", "RoverConstructionContract", "VesselRepairContract",
            "CometDetectionContract", "SentinelContract", "DeployedScienceContract", "ROCScienceArmContract",
            "ROCScienceRetrievalContract",
        };

        private static bool IsTypeName(string s)
        {
            if (string.IsNullOrEmpty(s) || !(char.IsLetter(s[0]) || s[0] == '_')) return false;
            foreach (char c in s)
            {
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '.')) return false;
            }
            return true;
        }

        /// <summary>The default folder in GameData that contracts are exported to.</summary>
        public const string DefaultExportFolder = "ContractBuilder/Contracts";

        /// <summary>
        /// The folder in GameData a Contract Group node exports its contracts to ("Folder in GameData"), as a
        /// GameData-relative path with forward slashes and no leading or trailing slash. The default folder when the
        /// field is empty or there's no node. Returns null and sets error if the path can't be used.
        /// </summary>
        public static string ExportFolder(CfgNode groupModule, out string error)
        {
            error = null;
            string folder = groupModule != null ? (groupModule.GetValue("exportFolder") ?? "").Trim() : "";
            folder = folder.Replace('\\', '/').Trim('/');
            if (folder.StartsWith("GameData/", StringComparison.OrdinalIgnoreCase)) folder = folder.Substring("GameData/".Length).Trim('/');
            if (folder.Length == 0) return DefaultExportFolder;
            foreach (string part in folder.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == "..")
                {
                    error = "Contract Group: 'Folder in GameData' must be a folder inside GameData, like MyContractPack/Contracts.";
                    return null;
                }
                foreach (char c in part)
                {
                    if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == ' '))
                    {
                        error = "Contract Group: 'Folder in GameData' can only use letters, digits, spaces, _ - . and / " +
                                "(e.g. MyContractPack/Contracts).";
                        return null;
                    }
                }
            }
            string top = folder.Split('/')[0];
            if (top.Equals("Squad", StringComparison.OrdinalIgnoreCase) || top.Equals("SquadExpansion", StringComparison.OrdinalIgnoreCase))
            {
                error = "Contract Group: export to your own folder in GameData, not the game's " + top + " folder.";
                return null;
            }
            return folder;
        }

        private static string Text(CfgNode m, string key)
        {
            string s = CfgNode.SanitizeText(m.GetValue(key, ""));
            return string.IsNullOrEmpty(s) ? null : s.Trim();
        }

        /// <summary>
        /// Applies an Objective Options module to a PARAMETER. Funds rewards are returned separately so the
        /// converter can merge them with any Change Funds payouts on the same objective.
        /// </summary>
        public static void ApplyObjectiveOptions(CfgNode m, CfgNode param, out double rewardFunds)
        {
            rewardFunds = Math.Max(0, m.GetDouble("rewardFunds", 0));
            string title = Text(m, "objectiveTitle");
            if (title != null) param.SetValue("title", title);
            string notes = Text(m, "notes");
            if (notes != null) param.SetValue("notes", notes);
            string done = Text(m, "completedMessage");
            if (done != null) param.SetValue("completedMessage", done);
            AddPositive(param, "rewardScience", m.GetDouble("rewardScience", 0));
            AddPositive(param, "rewardReputation", m.GetDouble("rewardReputation", 0));
            AddPositive(param, "failureFunds", m.GetDouble("failureFunds", 0));
            AddPositive(param, "failureReputation", m.GetDouble("failureReputation", 0));
            if (m.GetBool("optional")) param.SetValue("optional", "true");
            if (m.GetBool("hidden")) param.SetValue("hidden", "true");
            if (m.GetBool("hideChildren")) param.SetValue("hideChildren", "true");
            if (m.GetBool("completeInSequence")) param.SetValue("completeInSequence", "true");
            switch (m.GetValue("lockWhenComplete", "Default"))
            {
                case "LockWhenComplete": param.SetValue("disableOnStateChange", "true"); break;
                case "KeepUpdating": param.SetValue("disableOnStateChange", "false"); break;
            }
        }

        private static void AddPositive(CfgNode param, string key, double value)
        {
            if (value > 0) param.SetValue(key, CfgNode.FormatNumber(value));
        }

        /// <summary>
        /// Builds a Contract Configurator REQUIREMENT from a requirement node's module.
        /// Returns null and sets <paramref name="error"/> if the node isn't filled in properly.
        /// </summary>
        public static CfgNode BuildRequirement(CfgNode m, int index, IBodyInfo bodies, out string error)
        {
            error = null;
            string module = m.GetValue("name");
            var r = new CfgNode("REQUIREMENT");
            bool invertible = true;

            switch (module)
            {
                case RequireTech:
                {
                    string ids = (m.GetValue("tech") ?? "").Trim();
                    string check = m.GetValue("check", "TechNode");
                    string type, key, example;
                    switch (check)
                    {
                        case "PartResearched": type = "TechResearched"; key = "part"; example = "a part name, e.g. mk1pod.v2"; break;
                        case "PartPurchased": type = "PartUnlocked"; key = "part"; example = "a part name, e.g. mk1pod.v2"; break;
                        case "PartModule": type = "TechResearched"; key = "partModule"; example = "a module name, e.g. ModuleDockingNode"; break;
                        case "PartModuleType": type = "TechResearched"; key = "partModuleType"; example = "a module type, e.g. Antenna"; break;
                        case "PartModulePurchased": type = "PartModuleUnlocked"; key = "partModule"; example = "a module name, e.g. ModuleDockingNode"; break;
                        case "PartModuleTypePurchased": type = "PartModuleTypeUnlocked"; key = "partModuleType"; example = "a module type, e.g. Antenna"; break;
                        default: type = "TechResearched"; key = "tech"; example = "a tech node ID, e.g. basicRocketry"; break;
                    }
                    if (ids.Length == 0) { error = "Tech Researched: enter " + example + "."; return null; }
                    Start(r, type, index);
                    foreach (var t in ids.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (t.Trim().Length > 0) r.AddValue(key, t.Trim());
                    }
                    break;
                }

                case RequireContract:
                {
                    string contract = (m.GetValue("contractType") ?? "").Trim();
                    bool byTag = m.GetValue("matchBy", "ByName") == "ByTag";
                    bool active = m.GetValue("state", "Completed") == "CurrentlyActive";
                    if (contract.Length == 0)
                    {
                        error = "Contract: enter the other contract's " + (byTag ? "tag." : "name (e.g. CB_FirstOrbit).");
                        return null;
                    }
                    Start(r, active ? "AcceptContract" : "CompleteContract", index);
                    r.AddValue(byTag ? "tag" : "contractType", contract);
                    if (!active)
                    {
                        int min = (int)Math.Max(0, Math.Round(m.GetDouble("minCount", 1)));
                        int max = (int)Math.Max(0, Math.Round(m.GetDouble("maxCount", 0)));
                        if (max > 0 && max < min) { error = "Contract: 'at most' is lower than 'at least'."; return null; }
                        if (min != 1) r.AddValue("minCount", min);
                        if (max > 0) r.AddValue("maxCount", max);
                        double cooldown = m.GetDouble("cooldownDays", 0);
                        if (cooldown > 0) r.AddValue("cooldownDuration", Days(cooldown));
                    }
                    break;
                }

                case RequireBodyProgress:
                {
                    string type = m.GetValue("progress", "Orbit");
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0) { error = "Body Milestone: enter a celestial body (e.g. Mun)."; return null; }
                    if (bodies != null && !bodies.Exists(body)) { error = "Body Milestone: unknown celestial body '" + body + "'."; return null; }
                    if (body == "Kerbin" && (type == "FlyBy" || type == "ReturnFromFlyBy" || type == "ReturnFromSurface"))
                    {
                        error = "Body Milestone: '" + type + "' can't be used with Kerbin (Contract Configurator doesn't allow it).";
                        return null;
                    }
                    Start(r, type, index);
                    r.AddValue("targetBody", body);
                    string crew = m.GetValue("crew", "Any");
                    if (crew == "Manned") r.AddValue("checkType", "MANNED");
                    else if (crew == "Unmanned") r.AddValue("checkType", "UNMANNED");
                    break;
                }

                case RequireReputation:
                {
                    invertible = false;
                    double min = m.GetDouble("minReputation", -1000);
                    double max = m.GetDouble("maxReputation", 1000);
                    if (min > max) { error = "Reputation: the minimum is higher than the maximum."; return null; }
                    Start(r, "Reputation", index);
                    // Contract Configurator needs at least one of the two.
                    if (min > -1000 || max >= 1000) r.AddValue("minReputation", Clamp(min, -1000, 1000));
                    if (max < 1000) r.AddValue("maxReputation", Clamp(max, -1000, 1000));
                    break;
                }

                case RequireFunds:
                {
                    invertible = false;
                    double min = Math.Max(0, m.GetDouble("minFunds", 0));
                    double max = m.GetDouble("maxFunds", 0);
                    if (max > 0 && max < min) { error = "Funds: the maximum is lower than the minimum."; return null; }
                    Start(r, "Funds", index);
                    r.AddValue("minFunds", min);
                    if (max > 0) r.AddValue("maxFunds", max);
                    break;
                }

                case RequireScience:
                {
                    double min = Math.Max(0, m.GetDouble("minScience", 0));
                    double max = m.GetDouble("maxScience", 0);
                    if (max > 0 && max < min) { error = "Science: the maximum is lower than the minimum."; return null; }
                    Start(r, "Science", index);
                    r.AddValue("minScience", min);
                    if (max > 0) r.AddValue("maxScience", max);
                    break;
                }

                case RequireFacility:
                {
                    invertible = false;
                    string facility = m.GetValue("facility", "LaunchPad");
                    int min = (int)Math.Round(m.GetDouble("minLevel", 2));
                    int max = (int)Math.Round(m.GetDouble("maxLevel", 0));
                    if (min < 1 || min > 3) { error = "Facility Level: the minimum level must be 1, 2 or 3."; return null; }
                    if (max != 0 && (max < min || max > 3)) { error = "Facility Level: the maximum level must be between the minimum and 3 (or 0 for no limit)."; return null; }
                    Start(r, "Facility", index);
                    r.AddValue("facility", facility);
                    r.AddValue("minLevel", min);
                    if (max != 0) r.AddValue("maxLevel", max);
                    break;
                }


                case RequireAstronaut:
                {
                    string trait = m.GetValue("trait", "Any");
                    int minXp = (int)Math.Round(m.GetDouble("minExperience", 0));
                    int maxXp = (int)Math.Round(m.GetDouble("maxExperience", 5));
                    int min = (int)Math.Max(0, Math.Round(m.GetDouble("minCount", 1)));
                    int max = (int)Math.Max(0, Math.Round(m.GetDouble("maxCount", 0)));
                    if (minXp < 0 || maxXp > 5 || minXp > maxXp) { error = "Astronauts: experience levels must be 0-5, minimum not above maximum."; return null; }
                    if (max > 0 && max < min) { error = "Astronauts: 'at most' is lower than 'at least'."; return null; }
                    Start(r, "HasAstronaut", index);
                    if (trait != "Any") r.AddValue("trait", trait);
                    if (minXp > 0) r.AddValue("minExperience", minXp);
                    if (maxXp < 5) r.AddValue("maxExperience", maxXp);
                    r.AddValue("minCount", min);
                    if (max > 0) r.AddValue("maxCount", max);
                    break;
                }

                case RequireExpansion:
                {
                    invertible = false;
                    Start(r, "Expansion", index);
                    r.AddValue("expansion", m.GetValue("expansion", "MakingHistory") == "BreakingGround" ? "Serenity" : "MakingHistory");
                    break;
                }

                case RequireCanResearch:
                {
                    string ids = (m.GetValue("ids") ?? "").Trim();
                    bool part = m.GetValue("check", "TechNode") == "Part";
                    if (ids.Length == 0) { error = "Can Research: enter " + (part ? "a part name." : "a tech node ID (e.g. basicRocketry)."); return null; }
                    Start(r, "CanResearchTech", index);
                    foreach (var t in ids.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (t.Trim().Length > 0) r.AddValue(part ? "part" : "tech", t.Trim());
                    }
                    break;
                }

                case RequireRecord:
                {
                    string record = m.GetValue("record", "FirstLaunch");
                    Start(r, record, index);
                    if (record == "AltitudeRecord")
                    {
                        double alt = m.GetDouble("minAltitude", 0);
                        if (alt <= 0) { error = "Career Record: the altitude must be above 0."; return null; }
                        r.AddValue("minAltitude", alt);
                    }
                    break;
                }

                case RequireOrbitalSurvey:
                {
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0 || (bodies != null && !bodies.Exists(body))) { error = "Orbital Survey: enter a valid celestial body (e.g. Mun)."; return null; }
                    Start(r, "PerformOrbitalSurvey", index);
                    r.AddValue("targetBody", body);
                    break;
                }

                case RequireSCANsatCoverage:
                {
                    invertible = false;
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0 || (bodies != null && !bodies.Exists(body))) { error = "SCANsat Coverage: pick a celestial body."; return null; }
                    double min = m.GetDouble("minCoverage", 0), max = m.GetDouble("maxCoverage", 100);
                    if (min < 0 || max > 100 || max < min) { error = "SCANsat Coverage: the range must be within 0-100%, with the maximum at least the minimum."; return null; }
                    Start(r, "SCANsatCoverage", index);
                    r.AddValue("targetBody", body);
                    r.AddValue("scanType", m.GetValue("scanType", "AltimetryLoRes"));
                    r.AddValue("minCoverage", min);
                    r.AddValue("maxCoverage", max);
                    break;
                }

                case RequireSCANsatLocation:
                {
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0 || (bodies != null && !bodies.Exists(body))) { error = "SCANsat Location Scanned: pick a celestial body."; return null; }
                    double lat = m.GetDouble("latitude", 0), lon = m.GetDouble("longitude", 0);
                    if (lat < -90 || lat > 90 || lon < -180 || lon > 360) { error = "SCANsat Location Scanned: latitude must be -90 to 90 and longitude -180 to 180."; return null; }
                    Start(r, "SCANsatLocationCoverage", index);
                    r.AddValue("targetBody", body);
                    r.AddValue("scanType", m.GetValue("scanType", "Anomaly"));
                    r.AddValue("latitude", lat);
                    r.AddValue("longitude", lon);
                    break;
                }

                case RequireRTCoverage:
                {
                    invertible = false;
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0 || (bodies != null && !bodies.Exists(body))) { error = "RemoteTech Coverage: pick a celestial body."; return null; }
                    double min = m.GetDouble("minCoverage", 0), max = m.GetDouble("maxCoverage", 100);
                    if (min < 0 || max > 100 || max < min) { error = "RemoteTech Coverage: the range must be within 0-100%, with the maximum at least the minimum."; return null; }
                    Start(r, "CelestialBodyCoverage", index);
                    r.AddValue("targetBody", body);
                    r.AddValue("minCoverage", min / 100.0);
                    r.AddValue("maxCoverage", max / 100.0);
                    break;
                }

                case RequireRTActiveRange:
                {
                    string body = (m.GetValue("body") ?? "").Trim();
                    if (body.Length == 0 || (bodies != null && !bodies.Exists(body))) { error = "RemoteTech Active Range: pick a celestial body."; return null; }
                    double km = m.GetDouble("rangeKm", 0);
                    if (km <= 0) { error = "RemoteTech Active Range: the range must be above 0 km."; return null; }
                    Start(r, "ActiveVesselRange", index);
                    r.AddValue("targetBody", body);
                    r.AddValue("range", km * 1000.0);
                    break;
                }

                case RequireValidVessel:
                {
                    string vessel = (m.GetValue("vessel") ?? "").Trim();
                    if (vessel.Length == 0) { error = "Vessel Exists: enter the vessel's key."; return null; }
                    Start(r, "ValidVessel", index);
                    r.AddValue("vessel", vessel);
                    break;
                }

                case RequireCounter:
                {
                    invertible = false;
                    string counter = (m.GetValue("counterName") ?? "").Trim();
                    if (!ContractVariables.IsValidName(counter)) { error = "Requires: Counter: the counter name must start with a letter and use only letters, digits and _."; return null; }
                    string text;
                    string expression = ContractVariables.CounterComparison(counter, m.GetValue("comparison", "AtLeast"), m.GetDouble("value", 1), out text);
                    Start(r, "Expression", index);
                    r.AddValue("expression", expression);
                    // Contract Configurator needs a title for Expression requirements
                    if (Text(m, "requirementTitle") == null) r.AddValue("title", counter + " " + text);
                    break;
                }

                case RequireExpression:
                {
                    string expression = CfgNode.SanitizeText(m.GetValue("expression", "")).Trim();
                    if (expression.Length == 0) { error = "Requires: Expression: enter a Contract Configurator expression (true or false)."; return null; }
                    Start(r, "Expression", index);
                    r.AddValue("expression", expression);
                    if (Text(m, "requirementTitle") == null) r.AddValue("title", "Special conditions are met");
                    break;
                }

                case RequirementGroup:
                {
                    string mode = m.GetValue("mode", "AnyOf");
                    string type = mode == "AllOf" ? "All" : mode == "AtLeast" ? "AtLeast" : mode == "AtMost" ? "AtMost" : "Any";
                    invertible = type == "All" || type == "Any";
                    Start(r, type, index);
                    if (type == "AtLeast" || type == "AtMost")
                    {
                        int count = (int)Math.Round(m.GetDouble("count", 1));
                        if (count < 0) { error = "Requirement Group: the count can't be negative."; return null; }
                        r.AddValue("count", count);
                    }
                    break;
                }

                default:
                    error = "Unknown requirement node '" + module + "'.";
                    return null;
            }

            // Options every requirement has
            string title = Text(m, "requirementTitle");
            if (title != null) r.AddValue("title", title);
            if (invertible && m.GetBool("invert", false)) r.AddValue("invertRequirement", true);
            switch (m.GetValue("checkWhileActive", "Default"))
            {
                case "KeepChecking": r.AddValue("checkOnActiveContract", true); break;
                case "OnlyWhenOffered": r.AddValue("checkOnActiveContract", false); break;
            }
            return r;
        }

        /// <summary>A Contract Configurator duration in whole days ("5d"); CC converts days with the game's day length.</summary>
        private static string Days(double days)
        {
            long d = Math.Max(1, (long)Math.Round(days));
            return d.ToString(CultureInfo.InvariantCulture) + "d";
        }

        private static void Start(CfgNode r, string type, int index)
        {
            r.AddValue("name", "R" + index.ToString("00", CultureInfo.InvariantCulture) + "_" + type);
            r.AddValue("type", type);
        }

        private static double Clamp(double v, double min, double max)
        {
            return Math.Max(min, Math.Min(max, v));
        }
    }
}
