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

        /// <summary>
        /// Projects saved before RedockPatch can list a node as docked onto its old parent as well as its new one. Each
        /// node saves its own parent, so a node is taken out of any other node's list of docked nodes.
        /// </summary>
        private static void RemoveStaleDocking(Expansions.Missions.Mission mission)
        {
            try
            {
                for (int i = 0; i < mission.nodes.Count; i++)
                {
                    var node = mission.nodes.At(i);
                    if (node == null || node.dockedNodes == null) continue;
                    int removed = node.dockedNodes.RemoveAll(d => d != null && d.dockParentNode != null && d.dockParentNode != node);
                    if (removed > 0) ContractBuilderMode.Log("Removed " + removed + " stale docked node reference(s) from '" + node.Title + "'.");
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check the docked nodes: " + e.Message);
            }
        }

        private static void Prefix(MissionEditorLogic __instance, Expansions.Missions.Mission mission)
        {
            if (!ContractBuilderMode.Active || mission == null || mission.nodes == null || mission.startNode == null) return;
            if (CreateEmptyMissionPatch.Creating) RemoveDefaultVessel(mission);
            RemoveStaleDocking(mission);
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
    /// The stock validator fails every node with no arrow out that isn't an End node ("No out connector and node is
    /// not an End node"). In a contract that's normal for requirements, setup and variable nodes, nodes docked onto
    /// objectives (Objective Options, actions) and unconnected objectives, so in the Contract Builder that stock check
    /// is skipped; the converter checks the flow itself and reports what it can't use.
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorValidator), "AddNodeFail")]
    internal static class SkipNoOutConnectorFailPatch
    {
        private static string noOutConnector;

        private static bool Prefix(string message)
        {
            if (!ContractBuilderMode.Active || message == null) return true;
            if (noOutConnector == null) noOutConnector = KSP.Localization.Localizer.Format("#autoLOC_8006040");
            return message != noOutConnector;
        }
    }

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
    /// Adds a "Copy Text" button to the Validation Report dialog, next to OK: it copies every result (the
    /// stock checks and the Contract Builder's) to the clipboard, to paste into a forum post or a bug report.
    /// </summary>
    [HarmonyPatch(typeof(MissionValidationDialog), "Display")]
    internal static class ValidationCopyButtonPatch
    {
        private const string ButtonName = "ContractBuilderCopyText";
        private static readonly System.Reflection.FieldInfo OkButton = AccessTools.Field(typeof(MissionValidationDialog), "btnOK");

        private static void Postfix(MissionValidationDialog __result)
        {
            if (!ContractBuilderMode.Active || __result == null || OkButton == null) return;
            try
            {
                var ok = OkButton.GetValue(__result) as UnityEngine.UI.Button;
                if (ok == null || ok.transform.parent == null || ok.transform.parent.Find(ButtonName) != null) return;
                var go = UnityEngine.Object.Instantiate(ok.gameObject, ok.transform.parent, false);
                go.name = ButtonName;
                var button = go.GetComponent<UnityEngine.UI.Button>();
                button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                button.onClick.AddListener(Copy);
                foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.text = "Copy Text";
                foreach (var t in go.GetComponentsInChildren<UnityEngine.UI.Text>(true)) t.text = "Copy Text";
                go.transform.SetSiblingIndex(ok.transform.GetSiblingIndex());
                if (ok.transform.parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null)
                {
                    // Not laid out automatically: put it to the left of OK
                    var rect = go.transform as RectTransform;
                    var okRect = ok.transform as RectTransform;
                    if (rect != null && okRect != null) rect.anchoredPosition = okRect.anchoredPosition - new Vector2(okRect.rect.width + 10f, 0f);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the Copy Text button to the Validation Report: " + e.Message);
            }
        }

        private static void Copy()
        {
            var validator = MissionEditorValidator.Instance;
            var mission = EditorBridge.CurrentMission;
            var sb = new System.Text.StringBuilder();
            sb.Append("Validation Report: ").Append(mission != null ? KSP.Localization.Localizer.Format(mission.title) : "").Append('\n');
            if (validator != null && validator.Results != null)
            {
                foreach (var status in new[] { ValidationStatus.Fail, ValidationStatus.Warn, ValidationStatus.Pass })
                {
                    foreach (var r in validator.Results)
                    {
                        if (r == null || r.status != status) continue;
                        sb.Append(status == ValidationStatus.Fail ? "[Error] " : status == ValidationStatus.Warn ? "[Warning] " : "[OK] ");
                        if (!string.IsNullOrEmpty(r.nodeName)) sb.Append(KSP.Localization.Localizer.Format(r.nodeName)).Append(": ");
                        sb.Append(r.message).Append('\n');
                    }
                }
            }
            GUIUtility.systemCopyBuffer = sb.ToString();
            ScreenMessages.PostScreenMessage("Validation Report copied to the clipboard.", 3f, ScreenMessageStyle.UPPER_CENTER);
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
    ///   Objective Options                  -> an objective, or a logic group (All Of, Any Of...)
    ///   Repeat for Each                    -> an objective, or a logic group (All Of, Any Of...)
    ///   Use Variables                      -> an objective, Spawn Vessel or Spawn Kerbal
    ///   Everything else (objectives and stock tests included) -> nothing; connect it with arrows
    ///
    /// As in the stock editor, nothing docks onto a node that is itself docked.
    /// </summary>
    internal static class DockingRules
    {
        internal enum Kind { Other, Start, Settings, Group, ObjectiveOptions, RepeatForEach, UseVariables, Spawn, Action, Objective, Logic }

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
                    if (a is Nodes.ActionCBRepeatForEach) return Kind.RepeatForEach;
                    if (a is Nodes.ActionUseVariables) return Kind.UseVariables;
                    // Logic groups use arrows, but can take Objective Options (their text, rewards...).
                    if (a is Nodes.LogicGroupEffect) return Kind.Logic;
                    // Requirements, Contract Variables and Contract Vessels stay on their own.
                    if (a is Nodes.ContractNodeModule) return Kind.Other;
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
                case Kind.RepeatForEach:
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
                    return t == Kind.Objective || t == Kind.Logic;
                case Kind.RepeatForEach:
                    return t == Kind.Objective || t == Kind.Logic;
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
    /// Fixes a stock editor bug: a docked node dragged straight onto another node is docked there, but stays in its old
    /// parent's list of docked nodes. Deleting the old parent then undocks it from its new one. So before a node docks
    /// onto a new parent, it's taken out of its old parent's list, as undocking does.
    /// </summary>
    [HarmonyPatch(typeof(MEGUINode), "DockNode", new[] { typeof(MEGUINode), typeof(int), typeof(bool) })]
    internal static class RedockPatch
    {
        private static void Prefix(MEGUINode __instance, MEGUINode parentNode)
        {
            if (!ContractBuilderMode.Active || __instance == null || __instance.Node == null || parentNode == null) return;
            try
            {
                var old = __instance.Node.dockParentNode;
                if (old == null || old == parentNode.Node || old.dockedNodes == null) return;
                old.dockedNodes.Remove(__instance.Node);
                foreach (var docked in old.dockedNodes)
                    if (docked != null && docked.guiNode != null) docked.guiNode.UpdateDockedIndex();
                if (old.guiNode != null)
                {
                    var rect = old.guiNode.GetComponent<RectTransform>();
                    if (rect != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                    old.guiNode.UpdateConnectors();
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't take the node off its old parent while docking: " + e.Message);
            }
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
    /// Which nodes can be End nodes: only steps of the flow (objectives and actions on a path). Not docked nodes,
    /// setup/requirement/variable nodes, logic groups, or whole-contract rules (Mission Clock, Countdown, Flight
    /// Conditions with "Fail the contract if not met"). The converter's NotAnEndNodeReason mirrors this.
    /// </summary>
    internal static class EndNodeRules
    {
        internal static bool CanBeEnd(Expansions.Missions.MENode node)
        {
            if (node == null) return true;
            if (node.IsDocked) return false;
            if (node.actionModules != null)
            {
                foreach (var a in node.actionModules)
                {
                    if (a is Nodes.ContractNodeModule || a is Nodes.LogicGroupEffect) return false;
                }
            }
            if (node.testGroups != null)
            {
                foreach (var group in node.testGroups)
                {
                    if (group == null || group.testModules == null) continue;
                    foreach (var t in group.testModules)
                    {
                        if (t is Nodes.TestCBMissionTimer || t is Nodes.TestCBCountdown) return false;
                        var flight = t as Nodes.TestCBFlightConditions;
                        if (flight != null && flight.failWhenUnmet) return false;
                    }
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Hides the "End node" checkbox on nodes that can't end a contract (EndNodeRules). If it's already ticked (an
    /// older project), it stays visible so it can be unticked; the export reports it as an error. Their Contract End
    /// section is removed by HideContractEndSectionPatch.
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameter), "DisplayParameterObject")]
    internal static class HideEndNodeCheckboxPatch
    {
        private static void Postfix(MEGUIParameter __instance, BaseAPField ___field)
        {
            if (!ContractBuilderMode.Active || ___field == null || ___field.name != "isEndNode") return;
            try
            {
                var node = ___field.host as Expansions.Missions.MENode;
                if (node == null || node.isEndNode || EndNodeRules.CanBeEnd(node)) return;
                __instance.gameObject.SetActive(false);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check the End node option: " + e.Message);
            }
        }
    }

    /// <summary>
    /// Leaves the "Contract End" section (stock group "MissionEnd") out of the settings of nodes that can't end a
    /// contract (EndNodeRules). The stock editor builds the node settings with a list of groups to leave out (it adds
    /// MissionEnd for nodes with arrows out); while it builds them for such a node, MissionEnd is added to that list.
    /// </summary>
    [HarmonyPatch(typeof(MEActionPane), "DisplayNodeSettingsSection")]
    internal static class HideContractEndSectionPatch
    {
        /// <summary>The node whose settings are being built, if it can't end a contract.</summary>
        internal static Expansions.Missions.MENode NotEndable;

        private static void Prefix(Expansions.Missions.MENode node)
        {
            NotEndable = null;
            if (!ContractBuilderMode.Active || node == null || (node.mission != null && node.mission.startNode == node)) return;
            try
            {
                if (!EndNodeRules.CanBeEnd(node)) NotEndable = node;
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check the Contract End section: " + e.Message);
            }
        }

        private static void Finalizer()
        {
            NotEndable = null;
        }
    }

    [HarmonyPatch(typeof(MEActionPane), "AddParameterBlock")]
    internal static class HideContractEndSectionBlockPatch
    {
        private static void Prefix(List<string> invalidGroups)
        {
            if (HideContractEndSectionPatch.NotEndable == null || invalidGroups == null) return;
            if (!invalidGroups.Contains("MissionEnd")) invalidGroups.Add("MissionEnd");
        }
    }

    /// <summary>
    /// The node settings' "Contract End" section (stock group "MissionEnd") starts collapsed in the stock editor. In the
    /// Contract Builder it only appears once "End node" is ticked, so it's shown expanded.
    /// </summary>
    [HarmonyPatch(typeof(BaseAPField), "get_GroupStartCollapsed")]
    internal static class ExpandContractEndGroupPatch
    {
        private static void Postfix(BaseAPField __instance, ref bool __result)
        {
            if (__result && ContractBuilderMode.Active && __instance.Group == "MissionEnd") __result = false;
        }
    }

    /// <summary>
    /// Stock nodes that a Contract Builder node replaces (NodeSupport.IsSupersededInSidebar) aren't shown in the
    /// sidebar. They stay in the editor's node list, because placed nodes look up their definition there when a
    /// project is loaded, so older projects and the example templates still open and export.
    /// </summary>
    [HarmonyPatch]
    internal static class HideSupersededNodesPatch
    {
        private static readonly System.Reflection.FieldInfo StoredIcons = AccessTools.Field(typeof(MENodeCategorizer), "storedNodeIcons");

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var byIcon = AccessTools.Method(typeof(MENodeCategorizer), "DisplayStoredIcon", new[] { typeof(MEGUINodeIcon) });
            if (byIcon != null) yield return byIcon;
            var byIndex = AccessTools.Method(typeof(MENodeCategorizer), "DisplayStoredIcon", new[] { typeof(int) });
            if (byIndex != null) yield return byIndex;
        }

        private static bool Prefix(MENodeCategorizer __instance, object[] __args)
        {
            if (!ContractBuilderMode.Active || __args == null || __args.Length == 0) return true;
            try
            {
                var icon = __args[0] as MEGUINodeIcon;
                if (icon == null && __args[0] is int && StoredIcons != null)
                {
                    var list = StoredIcons.GetValue(__instance) as System.Collections.IList;
                    int index = (int)__args[0];
                    if (list != null && index >= 0 && index < list.Count) icon = list[index] as MEGUINodeIcon;
                }
                if (icon == null || icon.IsCanvasNode || icon.basicNode == null) return true;
                // Leave it hidden (stored icons are inactive until displayed).
                return !NodeSupport.IsSupersededInSidebar(icon.basicNode.tests);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check a sidebar node: " + e.Message);
                return true;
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

namespace ContractBuilder
{
    /// <summary>
    /// The text areas of Custom Objective and Custom Config hold whole blocks of config, so they're made much taller
    /// than the stock text area, with the text starting at the top and scrolling inside the box (mouse wheel or caret).
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameterTextArea), "Setup")]
    internal static class TallConfigTextAreaPatch
    {
        private const float BoxHeight = 380f;
        private static readonly System.Reflection.MethodInfo HostGetter = AccessTools.PropertyGetter(typeof(MEGUIParameter), "FieldHost");
        private const float ValuesBoxHeight = 160f;
        private static readonly System.Reflection.FieldInfo InputField = AccessTools.Field(typeof(MEGUIParameterTextArea), "inputField");
        private static readonly System.Reflection.FieldInfo FieldField = AccessTools.Field(typeof(MEGUIParameter), "field");

        private static void Postfix(MEGUIParameterTextArea __instance)
        {
            if (!ContractBuilderMode.Active || __instance == null) return;
            try
            {
                object host = HostGetter != null ? HostGetter.Invoke(__instance, null) : null;
                float height;
                if (host is Nodes.TestCBCustomParameter || host is Nodes.ActionCBCustomConfig)
                {
                    height = BoxHeight;
                }
                else if (host is Nodes.ActionObjectiveOptions)
                {
                    // Only the Contract Configurator values box, not Notes or Message when completed
                    var field = FieldField != null ? FieldField.GetValue(__instance) as BaseAPField : null;
                    if (field == null || field.name != "ccValues") return;
                    height = ValuesBoxHeight;
                }
                else
                {
                    return;
                }
                var input = InputField != null ? InputField.GetValue(__instance) as TMPro.TMP_InputField : null;
                if (input == null) return;

                input.lineType = TMPro.TMP_InputField.LineType.MultiLineNewline;
                Tall(input.gameObject, height);
                Tall(__instance.gameObject, height + 40f);

                var text = input.textComponent;
                if (text != null)
                {
                    text.alignment = TMPro.TextAlignmentOptions.TopLeft;
                    text.enableWordWrapping = false;
                    text.overflowMode = TMPro.TextOverflowModes.Overflow;
                    var viewport = input.textViewport != null ? input.textViewport : text.rectTransform.parent as RectTransform;
                    if (viewport != null && viewport.GetComponent<UnityEngine.UI.RectMask2D>() == null)
                        viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
                    if (input.textViewport == null && viewport != null) input.textViewport = viewport;
                }
                var parentRect = __instance.transform.parent as RectTransform;
                if (parentRect != null) UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(parentRect);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't enlarge the config text box: " + e.Message);
            }
        }

        private static void Tall(GameObject go, float height)
        {
            var layout = go.GetComponent<UnityEngine.UI.LayoutElement>();
            if (layout == null) layout = go.AddComponent<UnityEngine.UI.LayoutElement>();
            layout.minHeight = height;
            layout.preferredHeight = height;
            var rect = go.transform as RectTransform;
            if (rect != null) rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
        }
    }
}

namespace ContractBuilder
{
    /// <summary>
    /// The editor jumps to its node search box on the ` key, even while you're typing in another box. On UK and other
    /// keyboards that key is the one for @, so typing a variable (@/name) lost the text box. The Contract Builder has
    /// no node search, so in contract mode the key does nothing to the editor (the text still gets the @).
    /// </summary>
    [HarmonyPatch(typeof(MissionEditorLogic), "InputUpdate")]
    internal static class NoSearchKeyPatch
    {
        private static bool Prefix()
        {
            return !(ContractBuilderMode.Active && Input.GetKeyDown(KeyCode.BackQuote));
        }
    }
}
