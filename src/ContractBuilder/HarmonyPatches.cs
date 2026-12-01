using System;
using System.Collections.Generic;
using ContractBuilder.Core;
using Expansions.Missions.Editor;
using HarmonyLib;
using UnityEngine;

namespace ContractBuilder
{
    /// <summary>Applies all of the plugin's Harmony patches once, at game start.</summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class HarmonyPatcher : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                var harmony = new Harmony("com.contractbuilder.ksp");
                harmony.PatchAll(typeof(HarmonyPatcher).Assembly);
                ProjectPathPatcher.Apply(harmony);
                ContractBuilderMode.Log("Harmony patches applied.");
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Harmony patching failed: " + e);
            }
        }
    }

    /// <summary>
    /// In contract mode, removes node types from the editor's node list that can't become
    /// part of a contract, so they can't be added in the first place. Runs right after the
    /// editor reads every MEBASICNODE and before its node sidebar is built from that list.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "LoadBasicNodes")]
    internal static class LoadBasicNodesPatch
    {
        public const string ContractNodeCategory = "Contract";

        /// <summary>Stock nodes shown under a different name in the Contract Builder (by MEBASICNODE name).</summary>
        private static readonly Dictionary<string, string> SidebarNames = new Dictionary<string, string>
        {
            { "Orbit", "Specific Orbit" },
            // The stock "Vessel Destroyed" only works as a failure condition; the Contract Builder's own
            // "Vessel Destroyed" is the objective.
            { "Crashed", "Vessel Lost (Fail)" },
        };

        /// <summary>Stock nodes shown with a different short description and tooltip in the Contract Builder.</summary>
        private static readonly Dictionary<string, string[]> SidebarTexts = new Dictionary<string, string[]>
        {
            { "Crashed", new[] { "Fail the contract if a vessel is destroyed",
                "A failure condition: connect it from the Start node to a Fail End node, and the contract fails if the " +
                "chosen vessel is destroyed. To make destroying a vessel an objective, use Vessel Destroyed." } },
        };

        /// <summary>True if any of the modules is one of the Contract Builder's own node modules.</summary>
        private static bool UsesOwnModule(IEnumerable<string> modules)
        {
            if (modules == null) return false;
            var assembly = typeof(LoadBasicNodesPatch).Assembly;
            foreach (var name in modules)
            {
                if (!string.IsNullOrEmpty(name) && assembly.GetType("ContractBuilder.Nodes." + name, false) != null) return true;
            }
            return false;
        }

        /// <summary>The first mod one of the modules needs that isn't installed, or null.</summary>
        private static string MissingMod(IEnumerable<string> modules)
        {
            if (modules == null) return null;
            var assembly = typeof(LoadBasicNodesPatch).Assembly;
            foreach (var name in modules)
            {
                if (string.IsNullOrEmpty(name)) continue;
                string mod = ModSupport.RequiredMod(assembly.GetType("ContractBuilder.Nodes." + name, false));
                if (mod != null && !ModSupport.IsInstalled(mod)) return mod;
            }
            return null;
        }

        private static void Postfix(MissionEditorLogic __instance)
        {
            if (__instance.basicNodes == null) return;

            // The stock Mission Builder never sees the Contract Builder's own nodes (the Contract
            // category, plus objective nodes placed in stock categories).
            if (!ContractBuilderMode.Active)
            {
                __instance.basicNodes.RemoveAll(node => node.category == ContractNodeCategory ||
                                                         UsesOwnModule(node.tests) || UsesOwnModule(node.actions));
                return;
            }

            var hidden = new List<string>();
            var needMods = new List<string>();
            __instance.basicNodes.RemoveAll(node =>
            {
                bool allowed = NodeSupport.IsAllowedInContractBuilder(node.tests, node.actions);
                if (!allowed) hidden.Add(node.name);
                else if ((MissingMod(node.tests) ?? MissingMod(node.actions)) != null)
                {
                    // Nodes for SCANsat, RemoteTech... only when that mod is installed
                    needMods.Add(node.name);
                    allowed = false;
                }
                return !allowed;
            });

            // Node names/descriptions were translated when the game loaded, so the tag swap can't reach them.
            foreach (var node in __instance.basicNodes)
            {
                node.displayName = ContractBuilderEnvironment.Rephrase(node.displayName);
                string renamed;
                if (node.name != null && SidebarNames.TryGetValue(node.name, out renamed)) node.displayName = renamed;
                node.description = ContractBuilderEnvironment.Rephrase(node.description);
                node.tooltipDescription = ContractBuilderEnvironment.Rephrase(node.tooltipDescription);
                string[] texts;
                if (node.name != null && SidebarTexts.TryGetValue(node.name, out texts))
                {
                    node.description = texts[0];
                    node.tooltipDescription = texts[1];
                }
            }

            ContractBuilderMode.Log("Node list filtered for contracts: " + __instance.basicNodes.Count + " available, " +
                                    hidden.Count + " hidden (" + string.Join(", ", hidden.ToArray()) + ")" +
                                    (needMods.Count > 0 ? "; " + needMods.Count + " need a mod that isn't installed (" +
                                                          string.Join(", ", needMods.ToArray()) + ")" : "") + ".");
        }
    }
}

namespace ContractBuilder
{
    /// <summary>
    /// Every contract project gets a Contract Settings node, docked to its Start node (the same way
    /// the stock editor docks the starting vessel). Runs just before the editor builds the canvas,
    /// for new projects and for older projects that don't have one yet.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "SetupMission")]
    internal static class SetupMissionPatch
    {
        private const string SettingsNodeName = "ContractSettings";

        /// <summary>
        /// A new mission gets a Spawn Vessel node docked to its Start node. Contracts are flown with the
        /// player's own craft, so a new contract starts without it (it can still be added from the sidebar).
        /// </summary>
        private static void RemoveDefaultVessel(Expansions.Missions.Mission mission)
        {
            try
            {
                var start = mission.startNode;
                for (int i = start.dockedNodes.Count - 1; i >= 0; i--)
                {
                    var docked = start.dockedNodes[i];
                    if (docked == null || docked.actionModules == null) continue;
                    bool isVessel = false;
                    foreach (var action in docked.actionModules)
                    {
                        if (action != null && action.GetType().Name == "ActionCreateVessel") isVessel = true;
                    }
                    if (!isVessel) continue;
                    start.dockedNodes.RemoveAt(i);
                    mission.nodes.Remove(docked.id);
                    ContractBuilderMode.Log("Removed the default Spawn Vessel node from the new contract.");
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't remove the default Spawn Vessel node: " + e);
            }
        }

        private static void Prefix(MissionEditorLogic __instance, Expansions.Missions.Mission mission)
        {
            if (!ContractBuilderMode.Active || mission == null || mission.nodes == null || mission.startNode == null) return;
            if (CreateEmptyMissionPatch.Creating) RemoveDefaultVessel(mission);
            try
            {
                for (int i = 0; i < mission.nodes.Count; i++)
                {
                    var node = mission.nodes.At(i);
                    if (node.actionModules == null) continue;
                    foreach (var action in node.actionModules)
                    {
                        if (action != null && action.GetType() == typeof(Nodes.ActionContractSettings)) return;
                    }
                }

                MEBasicNode basic = null;
                foreach (var b in __instance.basicNodes)
                {
                    if (b.name == SettingsNodeName) { basic = b; break; }
                }
                if (basic == null)
                {
                    ContractBuilderMode.LogWarning("The ContractSettings node definition wasn't found in GameData/ContractBuilder/Nodes.");
                    return;
                }

                var settings = Expansions.Missions.MENode.Spawn(mission, basic);
                mission.nodes.Add(settings.id, settings);
                settings.dockParentNode = mission.startNode;
                mission.startNode.dockedNodes.Add(settings);
                ContractBuilderMode.Log("Added a Contract Settings node to '" + mission.title + "'.");
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the Contract Settings node: " + e);
            }
        }
    }

    /// <summary>
    /// In contract mode the Open dialog lists only contract projects: the user's (My Contracts) and the
    /// examples (Example Templates). Missions from Making History's packs, the base game's ESA missions and
    /// Steam Workshop missions are removed before the list is shown, as are examples for mods
    /// (SCANsat, RemoteTech) that aren't installed.
    /// </summary>
    [HarmonyPatch(typeof(MissionsBrowserDialog), "DisplayAddedMissions")]
    internal static class OpenDialogFilterPatch
    {
        private static readonly System.Reflection.FieldInfo ItemsField = AccessTools.Field(typeof(MissionsBrowserDialog), "items");

        private static string Full(string path)
        {
            try { return System.IO.Path.GetFullPath(path).Replace('\\', '/').TrimEnd('/') + "/"; }
            catch (Exception) { return path ?? ""; }
        }

        private static void Prefix(MissionsBrowserDialog __instance)
        {
            if (!ContractBuilderMode.Active || ItemsField == null) return;
            try
            {
                var items = ItemsField.GetValue(__instance) as DictionaryValueList<DialogGUIToggleButton, Expansions.Missions.MissionFileInfo>;
                if (items == null) return;
                string mine = Full(ContractBuilderEnvironment.ProjectsPath);
                string examples = Full(ContractBuilderEnvironment.ExampleTemplatesPath);
                var remove = new List<DialogGUIToggleButton>();
                for (int i = 0; i < items.Count; i++)
                {
                    var info = items.At(i);
                    string folder = info != null ? Full(info.FolderPath) : "";
                    bool isExample = folder.StartsWith(examples, StringComparison.OrdinalIgnoreCase);
                    if (!folder.StartsWith(mine, StringComparison.OrdinalIgnoreCase) && !isExample)
                    {
                        remove.Add(items.KeyAt(i));
                    }
                    else if (isExample && ModSupport.MissingModForProject(info.FolderPath) != null)
                    {
                        // Examples for SCANsat, RemoteTech... only when that mod is installed
                        remove.Add(items.KeyAt(i));
                    }
                }
                foreach (var key in remove) items.Remove(key);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't filter the Open dialog: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Node Settings fields that mean nothing in a contract are hidden in the Contract Builder:
    /// Objective Node, Event Node (use Objective Options > Hidden instead), Show Screen Message and
    /// Message Duration (with its "Contract Message" group).
    /// </summary>
    [HarmonyPatch(typeof(MEActionPane), "DisplayNodeSettingsSection")]
    internal static class NodeSettingsPatch
    {
        private static readonly string[] HiddenFields = { ".isObjective", ".isEvent", ".showScreenMessage", ".msgTime" };
        private static readonly System.Reflection.FieldInfo CacheField = AccessTools.Field(typeof(MEActionPane), "currentParameterCache");

        private static void Postfix(MEActionPane __instance)
        {
            if (!ContractBuilderMode.Active || CacheField == null) return;
            try
            {
                var cache = CacheField.GetValue(__instance) as Dictionary<string, MEGUIParameter>;
                if (cache == null) return;
                foreach (var kv in cache)
                {
                    if (kv.Value == null) continue;
                    bool hide = kv.Key == "header_MissionMessage";
                    foreach (var suffix in HiddenFields)
                    {
                        if (kv.Key.StartsWith("Expansions.Missions.MENode") && kv.Key.EndsWith(suffix)) hide = true;
                    }
                    if (hide) kv.Value.gameObject.SetActive(false);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't hide the mission-only node settings: " + e.Message);
            }
        }
    }

    /// <summary>
    /// The Start node's mission settings (start date, game difficulty, part filter, resource seeds, briefing, instructor)
    /// mean nothing for a contract, so in the Contract Builder only the roster of Kerbals the contract uses is kept
    /// (Spawn Kerbal, Kerbal Recovery and Kerbal Killed nodes pick from it). The contract group is set with the
    /// Contract Group node instead.
    /// </summary>
    [HarmonyPatch(typeof(MEActionPane), "DisplayNodeModuleSection")]
    internal static class StartSettingsPatch
    {
        private static readonly string[] Kept = { ".missionRoster", ".autoGenerateCrew" };
        private static readonly System.Reflection.FieldInfo CacheField = AccessTools.Field(typeof(MEActionPane), "currentParameterCache");

        private static void Postfix(MEActionPane __instance, Expansions.Missions.IMENodeDisplay module)
        {
            if (!ContractBuilderMode.Active || CacheField == null || !(module is Expansions.Missions.MissionSituation)) return;
            try
            {
                var cache = CacheField.GetValue(__instance) as Dictionary<string, MEGUIParameter>;
                if (cache == null) return;
                foreach (var kv in cache)
                {
                    if (kv.Value == null || !kv.Key.StartsWith("Expansions.Missions.MissionSituation.")) continue;
                    bool keep = false;
                    foreach (var suffix in Kept) if (kv.Key.EndsWith(suffix)) keep = true;
                    if (!keep) kv.Value.gameObject.SetActive(false);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't hide the Start node's mission settings: " + e.Message);
            }
        }
    }

    /// <summary>
    /// The first save of a new project opens the Mission Builder's briefing window (description, objectives, score,
    /// awards, banners...), which doesn't apply to contracts. In the Contract Builder the project is marked as
    /// briefed so the save goes straight ahead; the contract's name is the title field at the top of the editor, and
    /// its description is set on the Contract Settings node.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "SaveMission")]
    internal static class SkipBriefingOnSavePatch
    {
        private static readonly System.Reflection.FieldInfo BriefingSet =
            AccessTools.Field(typeof(Expansions.Missions.Mission), "isBriefingSet");

        private static void Prefix(MissionEditorLogic __instance)
        {
            if (!ContractBuilderMode.Active || BriefingSet == null || __instance == null) return;
            var mission = __instance.EditorMission;
            if (mission != null) BriefingSet.SetValue(mission, true);
        }
    }

    /// <summary>Marks when the editor is creating a brand-new (empty) project, for SetupMissionPatch.</summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "CreateEmptyMission")]
    internal static class CreateEmptyMissionPatch
    {
        public static bool Creating;

        private static void Prefix() { Creating = true; }
        private static void Finalizer() { Creating = false; }
    }
}

namespace ContractBuilder
{
    /// <summary>
    /// In contract mode the stock "Contract Validation Report" also includes the converter's findings:
    /// export-blocking errors (Fail), dropped/approximated things (Warn) and notes (Pass), attached to
    /// the node they concern so the editor highlights them.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorValidator), "RunValidation")]
    internal static class ValidationPatch
    {
        private static void Postfix(Expansions.Missions.Mission mission)
        {
            var validator = MissionEditorValidator.Instance;
            if (!ContractBuilderMode.Active || mission == null || validator == null || validator.Results == null) return;
            try
            {
                var result = ContractBuilderEditor.Convert(mission, false);
                foreach (var issue in result.Report.Issues)
                {
                    var node = FindNode(mission, issue.NodeId) ?? mission.startNode;
                    if (node == null) continue;

                    var status = issue.Severity == Core.IssueSeverity.Error ? ValidationStatus.Fail
                        : issue.Severity == Core.IssueSeverity.Warning ? ValidationStatus.Warn
                        : ValidationStatus.Pass;
                    int before = validator.Results.Count;
                    validator.AddNodeResult(node, status, issue.Message);
                    if (validator.Results.Count > before) validator.Results[validator.Results.Count - 1].type = "Contract";
                }
                if (result.Success)
                {
                    validator.AddNodeResult(mission.startNode, ValidationStatus.Pass, "Ready to export as " + result.ContractName + ".");
                    validator.Results[validator.Results.Count - 1].type = "Contract";
                }
                AccessTools.Method(typeof(MissionEditorLogic), "UpdateValidationLed").Invoke(null, null);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Contract check during validation failed: " + e);
            }
        }

        private static Expansions.Missions.MENode FindNode(Expansions.Missions.Mission mission, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < mission.nodes.Count; i++)
            {
                var n = mission.nodes.At(i);
                if (n != null && n.id.ToString() == id) return n;
            }
            return null;
        }
    }

    /// <summary>
    /// Gives the Contract Builder's node categories their icons: the stock Contracts app icon for Contract
    /// (once it has been captured), and each mod's own icon, read from its folder, for SCANsat and RemoteTech.
    /// Without a texture the category's MEBASICCATEGORY fallback icon is used.
    /// </summary>
    [HarmonyPatch(typeof(MENodeCategorizer), "GetCategoryImage")]
    internal static class CategoryIconPatch
    {
        /// <summary>GameData texture URLs of the mods' icons (not shipped with the Contract Builder).</summary>
        private static readonly Dictionary<string, string> ModIcons = new Dictionary<string, string>
        {
            { ModDependencies.SCANsat, "SCANsat/Icons/SCANsat_AppLauncherLarge_Icon" },
            { ModDependencies.RemoteTech, "RemoteTech/Textures/gitpagessat" },
            { ModDependencies.Kerbalism, "Kerbalism/Textures/applauncher-vessels" },
        };

        private static Texture2D TextureFor(string category)
        {
            if (category == LoadBasicNodesPatch.ContractNodeCategory) return ContractIcon.Texture;
            string url;
            if (!ModIcons.TryGetValue(category, out url) || GameDatabase.Instance == null) return null;
            return GameDatabase.Instance.GetTexture(url, false);
        }

        private static void Prefix(MENodeCategorizer __instance, string category)
        {
            if (string.IsNullOrEmpty(category)) return;
            string iconKey = "stockIcon_" + category;
            try
            {
                var loader = AccessTools.Field(typeof(MENodeCategorizer), "categoryIconLoader").GetValue(__instance);
                var dictField = loader != null ? loader.GetType().GetField("iconDictionary") : null;
                var dict = dictField != null ? dictField.GetValue(loader) as System.Collections.IDictionary : null;
                if (dict == null || dict.Contains(iconKey)) return;

                var texture = TextureFor(category);
                if (texture == null) return;

                // The Icon class's type, taken from the dictionary, so no compile-time dependency on its namespace.
                var iconType = dictField.FieldType.GetGenericArguments()[1];
                var icon = Activator.CreateInstance(iconType, iconKey, texture, texture, true);
                dict.Add(iconKey, icon);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't set the " + category + " category icon: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Fixes a stock bug when a project is saved under a new name (including saving a copy of an example template):
    /// onSaveConfirm copies the old folder by creating each of its subfolders under the new name and then copying
    /// the files, but never creates the new folder itself. A folder with no subfolders (like the example templates,
    /// which hold only persistent.mission) therefore fails with DirectoryNotFoundException. The folder list it walks
    /// is made to include the old folder itself, so the new folder is created first.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "onSaveConfirm")]
    internal static class SaveAsNewFolderPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var stock = AccessTools.Method(typeof(System.IO.Directory), "GetDirectories",
                new[] { typeof(string), typeof(string), typeof(System.IO.SearchOption) });
            var replacement = AccessTools.Method(typeof(SaveAsNewFolderPatch), "FolderAndSubfolders");
            bool replaced = false;
            foreach (var instruction in instructions)
            {
                if (!replaced && instruction.Calls(stock))
                {
                    instruction.opcode = System.Reflection.Emit.OpCodes.Call;
                    instruction.operand = replacement;
                    replaced = true;
                }
                yield return instruction;
            }
            if (!replaced) ContractBuilderMode.LogWarning("Couldn't patch the Mission Builder's save-as-copy (a stock bug may stop copies of example templates being saved).");
        }

        public static string[] FolderAndSubfolders(string path, string pattern, System.IO.SearchOption option)
        {
            var subfolders = System.IO.Directory.GetDirectories(path, pattern, option);
            var all = new string[subfolders.Length + 1];
            all[0] = path; // path.Replace(folderPath, newFolder) is the new folder itself
            Array.Copy(subfolders, 0, all, 1, subfolders.Length);
            return all;
        }
    }
}

namespace ContractBuilder
{
    /// <summary>
    /// Which nodes can be docked onto which in the Contract Builder. The stock editor only lets "logic" nodes
    /// (Reach Altitude, Crew Count, Time Since Node... and our Objective Options and Use Variables) dock onto any
    /// node but Start, and spawning nodes dock onto Start. Contracts need different rules:
    ///
    ///   Contract Settings, Contract Group  -> Start only (Contract Settings can't be undocked)
    ///   Spawn Vessel, Spawn Kerbal         -> Start (as in the stock editor)
    ///   Action nodes                       -> Start (on acceptance) or an objective (when it's completed)
    ///   Objective Options                  -> an objective
    ///   Use Variables                      -> an objective, Spawn Vessel or Spawn Kerbal
    ///   Everything else (objectives and stock tests included) -> nothing; connect it with arrows
    ///
    /// As in the stock editor, nothing docks onto a node that is itself docked.
    /// </summary>
    internal static class DockingRules
    {
        internal enum Kind { Other, Start, Settings, Group, ObjectiveOptions, UseVariables, Spawn, Action, Objective }

        internal static Kind KindOf(Expansions.Missions.MENode node)
        {
            if (node == null) return Kind.Other;
            if (node.mission != null && node.mission.startNode == node) return Kind.Start;
            var actions = node.actionModules;
            if (actions != null)
            {
                foreach (var a in actions)
                {
                    if (a is Nodes.ActionContractSettings) return Kind.Settings;
                    if (a is Nodes.ActionContractGroup) return Kind.Group;
                    if (a is Nodes.ActionObjectiveOptions) return Kind.ObjectiveOptions;
                    if (a is Nodes.ActionUseVariables) return Kind.UseVariables;
                    // Requirements, Contract Variables and Contract Vessels stay on their own; logic groups use arrows.
                    if (a is Nodes.ContractNodeModule || a is Nodes.LogicGroupEffect) return Kind.Other;
                }
            }
            if (node.HasTestModules) return Kind.Objective;
            if (node.IsVesselNode) return Kind.Spawn;
            if (actions != null && actions.Count > 0) return Kind.Action;
            return Kind.Other;
        }

        /// <summary>Whether the node can be docked anywhere at all.</summary>
        internal static bool CanDock(Expansions.Missions.MENode node)
        {
            switch (KindOf(node))
            {
                case Kind.Settings:
                case Kind.Group:
                case Kind.Spawn:
                case Kind.Action:
                case Kind.ObjectiveOptions:
                case Kind.UseVariables:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Whether <paramref name="dragging"/> may be docked onto <paramref name="target"/>.</summary>
        internal static bool Allowed(Expansions.Missions.MENode dragging, Expansions.Missions.MENode target)
        {
            if (dragging == null || target == null || dragging == target || target.IsDocked) return false;
            Kind t = KindOf(target);
            switch (KindOf(dragging))
            {
                case Kind.Settings:
                case Kind.Group:
                case Kind.Spawn:
                    return t == Kind.Start;
                case Kind.Action:
                    return t == Kind.Start || t == Kind.Objective;
                case Kind.ObjectiveOptions:
                    return t == Kind.Objective;
                case Kind.UseVariables:
                    return t == Kind.Objective || t == Kind.Spawn;
                default:
                    return false;
            }
        }
    }

    [HarmonyPatch(typeof(MEGUINode), "CanDock")]
    internal static class CanDockPatch
    {
        private static void Postfix(MEGUINode __instance, ref bool __result)
        {
            if (!ContractBuilderMode.Active || __instance == null) return;
            try { __result = DockingRules.CanDock(__instance.Node); }
            catch (Exception e) { ContractBuilderMode.LogWarning("Docking check failed: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(MEGUINode), "WillDock")]
    internal static class WillDockPatch
    {
        private static bool Prefix(MEGUINode dragging, MEGUINode target, ref bool __result)
        {
            if (!ContractBuilderMode.Active) return true;
            try
            {
                __result = dragging != null && target != null && DockingRules.Allowed(dragging.Node, target.Node);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Docking check failed: " + e.Message);
                __result = false;
            }
            return false;
        }
    }

    /// <summary>
    /// Docked nodes in a contract don't lead anywhere: an action docked onto an objective happens when the objective
    /// is completed, and options and variables only change the node they're docked onto. So a node docked in the
    /// Contract Builder loses its outgoing arrows, as nodes docked to Start do in the stock editor.
    /// Contract Settings is put back on the Start node if it's dragged away.
    /// </summary>
    [HarmonyPatch(typeof(MEGUINode), "CheckDockStatus")]
    internal static class CheckDockStatusPatch
    {
        private static readonly System.Reflection.MethodInfo RemoveOutputs = AccessTools.Method(typeof(MEGUINode), "RemoveOutputConnections");
        private static readonly System.Reflection.MethodInfo ShowOutputButton = AccessTools.Method(typeof(MEGUINode), "ShowOutputConnectorButton");

        private static void Postfix(MEGUINode __instance)
        {
            if (!ContractBuilderMode.Active || __instance == null || __instance.Node == null) return;
            try
            {
                var node = __instance.Node;
                if (DockingRules.KindOf(node) == DockingRules.Kind.Settings && !node.IsDocked)
                {
                    var start = node.mission != null ? node.mission.startNode : null;
                    if (start != null && start.guiNode != null)
                    {
                        __instance.DockNode(start.guiNode);
                        ContractBuilderMode.Log("Contract Settings always stays docked to the Start node.");
                    }
                    return;
                }
                if (node.IsDocked)
                {
                    if (RemoveOutputs != null) RemoveOutputs.Invoke(__instance, null);
                    if (ShowOutputButton != null) ShowOutputButton.Invoke(__instance, new object[] { false });
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't finish docking the node: " + e.Message);
            }
        }
    }

    /// <summary>
    /// The node list's search box searches every node the Mission Builder knows, including ones a contract can't use,
    /// so it's hidden in the Contract Builder. The categories list every node that can be used.
    /// </summary>
    [HarmonyPatch(typeof(MENodeCategorizer), "Start")]
    internal static class HideNodeSearchPatch
    {
        private static readonly System.Reflection.FieldInfo SearchField = AccessTools.Field(typeof(MENodeCategorizer), "searchField");

        private static void Postfix(MENodeCategorizer __instance)
        {
            if (!ContractBuilderMode.Active || SearchField == null) return;
            try
            {
                var field = SearchField.GetValue(__instance) as Component;
                if (field == null) return;
                field.gameObject.SetActive(false);
                // Its frame (with the magnifying glass) goes too, as long as it holds nothing else.
                var parent = field.transform.parent;
                if (parent != null && parent != __instance.transform && parent.childCount <= 2 &&
                    parent.name.IndexOf("search", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    parent.gameObject.SetActive(false);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't hide the node search box: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(MENodeCategorizer), "SearchStart")]
    internal static class NoNodeSearchPatch
    {
        private static bool Prefix() { return !ContractBuilderMode.Active; }
    }
}

namespace ContractBuilder
{
    /// <summary>
    /// The editor's single-line text boxes cut long text off with "..." instead of scrolling, so you can't see the end of
    /// what you're typing. In the Contract Builder they scroll like ordinary text boxes: the text isn't cut off, and the
    /// box's viewport clips it.
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameterInputField), "Setup")]
    internal static class ScrollingInputFieldPatch
    {
        private static void Postfix(MEGUIParameterInputField __instance)
        {
            if (!ContractBuilderMode.Active || __instance == null) return;
            try
            {
                var input = __instance.inputField;
                if (input == null || input.textComponent == null) return;
                var text = input.textComponent;
                var box = input.transform as RectTransform;
                // The text must sit inside the box for the box to clip it; otherwise keep the stock "..." behaviour.
                if (box == null || !text.rectTransform.IsChildOf(box) || text.rectTransform == box) return;

                // The viewport the text scrolls in: the input field's own one if it's inside the box, else the text's
                // parent if that's inside the box, else the box itself.
                var viewport = input.textViewport;
                if (viewport == null || viewport == text.rectTransform || !viewport.IsChildOf(box))
                {
                    viewport = text.rectTransform.parent as RectTransform;
                    if (viewport == null || !viewport.IsChildOf(box)) viewport = box;
                    input.textViewport = viewport;
                }

                // Clip to the viewport and to the box, so nothing is drawn outside the box whatever the layout.
                Clip(viewport);
                if (viewport != box) Clip(box);

                text.enableWordWrapping = false;
                text.overflowMode = TMPro.TextOverflowModes.Overflow;
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't make a text box scroll: " + e.Message);
            }
        }

        private static void Clip(RectTransform rect)
        {
            var mask = rect.GetComponent<UnityEngine.UI.RectMask2D>();
            if (mask == null) mask = rect.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            mask.enabled = true;
        }
    }

    /// <summary>
    /// Tooltips are as wide as their text, so long ones run off the screen. In the Contract Builder a tooltip wider than
    /// MaxWidth wraps onto several lines instead.
    /// </summary>
    [HarmonyPatch(typeof(KSP.UI.TooltipTypes.TooltipController_Text), "OnTooltipSpawned")]
    internal static class WrapTooltipPatch
    {
        private const float MaxWidth = 420f;
        private static readonly System.Reflection.FieldInfo InstanceField =
            AccessTools.Field(typeof(KSP.UI.TooltipTypes.TooltipController_Text), "tooltipInstance");

        private static void Postfix(KSP.UI.TooltipTypes.TooltipController_Text __instance)
        {
            if (!ContractBuilderMode.Active || __instance == null || InstanceField == null) return;
            try
            {
                var tooltip = InstanceField.GetValue(__instance) as KSP.UI.TooltipTypes.Tooltip_Text;
                if (tooltip == null || tooltip.label == null) return;
                var label = tooltip.label;

                float width = label.GetPreferredValues(label.text ?? "", float.PositiveInfinity, float.PositiveInfinity).x;
                var layout = label.GetComponent<UnityEngine.UI.LayoutElement>();
                if (width <= MaxWidth)
                {
                    // Tooltip objects can be reused: undo the wrapping a previous long tooltip set up.
                    if (layout != null && Mathf.Approximately(layout.preferredWidth, MaxWidth)) layout.preferredWidth = -1f;
                    return;
                }

                label.enableWordWrapping = true;
                if (layout == null) layout = label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
                layout.preferredWidth = MaxWidth;

                // The label may size itself (ContentSizeFitter) or be sized by the tooltip's layout group; either way the
                // LayoutElement's width now wins over the text's one-line width. If the label is sized by hand, set it.
                var fitter = label.GetComponent<UnityEngine.UI.ContentSizeFitter>();
                if (fitter == null || fitter.horizontalFit != UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize)
                {
                    label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, MaxWidth);
                }

                var root = tooltip.transform as RectTransform;
                if (root != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(root);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't wrap a tooltip: " + e.Message);
            }
        }
    }
}
