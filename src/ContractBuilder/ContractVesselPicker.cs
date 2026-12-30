using System;
using System.Collections.Generic;
using System.Reflection;
using ContractBuilder.Core;
using ContractBuilder.Nodes;
using Expansions.Missions;
using Expansions.Missions.Editor;
using HarmonyLib;

namespace ContractBuilder
{
    /// <summary>The Contract Vessel nodes of the project open in the editor.</summary>
    internal static class ContractVessels
    {
        public struct Entry
        {
            public uint Key;
            public string Name;
            /// <summary>The entry in vessel pickers.</summary>
            public string Label;
        }

        public static List<Entry> InEditor()
        {
            var list = new List<Entry>();
            var logic = MissionEditorLogic.Instance;
            var mission = logic != null ? logic.EditorMission : null;
            if (mission == null || mission.nodes == null) return list;
            for (int i = 0; i < mission.nodes.Count; i++)
            {
                var node = mission.nodes.At(i);
                if (node == null || node.actionModules == null) continue;
                foreach (var module in node.actionModules)
                {
                    var cv = module as ActionContractVessel;
                    if (cv != null)
                    {
                        string name = string.IsNullOrEmpty(cv.vesselName) ? "(unnamed)" : cv.vesselName;
                        list.Add(new Entry { Key = ContractNodes.ContractVesselKey(node.id.ToString()), Name = name, Label = VesselPickerOptionsPatch.Prefix + name });
                        continue;
                    }
                    // Vessel variables (one of the player's vessels) can be picked like a Contract Vessel
                    var variable = module as Nodes.ActionContractVariable;
                    if (variable != null && variable.type == Nodes.VariableType.Vessel)
                    {
                        string name = (variable.variableName ?? "").Trim();
                        if (!ContractVariables.IsValidName(name)) continue;
                        list.Add(new Entry { Key = ContractNodes.ContractVesselKey(node.id.ToString()), Name = "@/" + name, Label = "Variable: " + name });
                    }
                }
            }
            return list;
        }

        private static readonly MethodInfo SituationById =
            AccessTools.Method(typeof(Mission), "GetVesselSituationByVesselID", new[] { typeof(uint) });
        private static readonly FieldInfo SituationName = AccessTools.Field(typeof(VesselSituation), "vesselName");

        /// <summary>
        /// A vessel picker value as a node body shows it: a contract vessel's or spawned vessel's name, or the
        /// id when neither matches. 0 is "None".
        /// </summary>
        public static string Label(uint id)
        {
            if (id == 0u) return "None";
            try
            {
                foreach (var e in InEditor()) if (e.Key == id) return e.Name;
                var logic = MissionEditorLogic.Instance;
                var mission = logic != null ? logic.EditorMission : null;
                if (mission != null && SituationById != null && SituationName != null)
                {
                    var situation = SituationById.Invoke(mission, new object[] { id });
                    var name = situation != null ? SituationName.GetValue(situation) as string : null;
                    if (!string.IsNullOrEmpty(name)) return name;
                }
            }
            catch (Exception)
            {
                // Fall back to the id
            }
            return id.ToString();
        }

        public static bool IsContractVesselKey(uint key)
        {
            foreach (var e in InEditor()) if (e.Key == key) return true;
            return false;
        }
    }

    /// <summary>Node pickers (MEGUI_NodeSelect) show the picked node's title in node bodies, not its id.</summary>
    internal static class NodeLabels
    {
        private static readonly PropertyInfo TitleProperty = AccessTools.Property(typeof(MENode), "Title");

        public static string Title(Guid id)
        {
            if (id == Guid.Empty) return "None";
            try
            {
                var logic = MissionEditorLogic.Instance;
                var mission = logic != null ? logic.EditorMission : null;
                if (mission != null && mission.nodes != null)
                {
                    for (int i = 0; i < mission.nodes.Count; i++)
                    {
                        var node = mission.nodes.At(i);
                        if (node == null || node.id != id) continue;
                        string title = TitleProperty != null ? TitleProperty.GetValue(node, null) as string : null;
                        return string.IsNullOrEmpty(title) ? "(untitled node)" : title;
                    }
                }
            }
            catch (Exception)
            {
                // Fall through
            }
            return "(missing node)";
        }
    }

    /// <summary>
    /// A node picker (MEGUI_NodeSelect) on one of the Contract Builder's own nodes with nothing picked says "None", as its
    /// node body does. The stock picker says "Node Missing" for an empty picker too, which reads as if a picked node had
    /// been deleted (e.g. Visit Waypoint using a typed waypoint number, as imported contracts often do).
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameterNodeDropdownList), "RefreshNodeList")]
    internal static class NodePickerNonePatch
    {
        private static readonly MethodInfo HostGetter = AccessTools.PropertyGetter(typeof(MEGUIParameter), "FieldHost");

        private static void Postfix(MEGUIParameterNodeDropdownList __instance, BaseAPField ___field)
        {
            ShowNone(__instance, ___field);
        }

        internal static void ShowNone(MEGUIParameterNodeDropdownList picker, BaseAPField field)
        {
            if (!ContractBuilderMode.Active || picker == null || field == null || picker.dropdownList == null) return;
            try
            {
                object host = HostGetter != null ? HostGetter.Invoke(picker, null) : null;
                if (host == null || host.GetType().Namespace != typeof(NodeLabels).Namespace + ".Nodes") return;
                var value = field.GetValue() as Guid?;
                if (!value.HasValue || value.Value != Guid.Empty) return;
                if (picker.dropdownList.captionText != null) picker.dropdownList.captionText.text = NodeLabels.Title(Guid.Empty);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't label an empty node picker: " + e.Message);
            }
        }
    }

    /// <summary>The same when the picker refreshes after a change elsewhere in the settings pane.</summary>
    [HarmonyPatch(typeof(MEGUIParameterNodeDropdownList), "RefreshUI")]
    internal static class NodePickerNoneRefreshPatch
    {
        private static void Postfix(MEGUIParameterNodeDropdownList __instance, BaseAPField ___field)
        {
            NodePickerNonePatch.ShowNone(__instance, ___field);
        }
    }

    /// <summary>
    /// Adds the project's Contract Vessels to every vessel picker (stock nodes and the Contract Builder's own),
    /// after the vessels the contract spawns.
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameterVesselDropdownList), "SetDropdownValues")]
    internal static class VesselPickerOptionsPatch
    {
        internal static readonly FieldInfo OptionsField = AccessTools.Field(typeof(MEGUIParameterVesselDropdownList), "dropdownOptions");
        internal static readonly FieldInfo DropdownField = AccessTools.Field(typeof(MEGUIParameterVesselDropdownList), "dropdownList");
        internal const string Prefix = "Contract vessel: ";

        private static void Postfix(MEGUIParameterVesselDropdownList __instance)
        {
            if (!ContractBuilderMode.Active || OptionsField == null || DropdownField == null) return;
            try
            {
                var options = OptionsField.GetValue(__instance) as DictionaryValueList<uint, string>;
                object dropdown = DropdownField.GetValue(__instance);
                if (options == null || dropdown == null) return;

                var labels = new List<string>();
                foreach (var v in ContractVessels.InEditor())
                {
                    if (options.ContainsKey(v.Key)) continue;
                    options.Add(v.Key, v.Name);
                    labels.Add(v.Label);
                }
                if (labels.Count == 0) return;
                var add = dropdown.GetType().GetMethod("AddOptions", new[] { typeof(List<string>) });
                if (add != null) add.Invoke(dropdown, new object[] { labels });
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add contract vessels to a vessel picker: " + e.Message);
            }
        }
    }

    /// <summary>
    /// The picker's Display() resets the shown entry to the first one unless it is a spawned vessel; put a
    /// chosen contract vessel back (the stored value itself is not touched).
    /// </summary>
    [HarmonyPatch(typeof(MEGUIParameterVesselDropdownList), "Display")]
    internal static class VesselPickerDisplayPatch
    {
        private static readonly FieldInfo FieldField = AccessTools.Field(typeof(MEGUIParameter), "field");

        private static void Postfix(MEGUIParameterVesselDropdownList __instance)
        {
            if (!ContractBuilderMode.Active || FieldField == null) return;
            try
            {
                var field = FieldField.GetValue(__instance) as BaseAPField;
                var options = VesselPickerOptionsPatch.OptionsField.GetValue(__instance) as DictionaryValueList<uint, string>;
                object dropdown = VesselPickerOptionsPatch.DropdownField.GetValue(__instance);
                if (field == null || options == null || dropdown == null) return;
                object raw = field.GetValue();
                if (!(raw is uint)) return;
                uint value = (uint)raw;
                int index = -1;
                for (int i = 0; i < options.Count; i++) if (options.KeyAt(i) == value) { index = i; break; }
                if (index < 0 || !ContractVessels.IsContractVesselKey(value)) return;

                var quiet = dropdown.GetType().GetMethod("SetValueWithoutNotify", new[] { typeof(int) });
                if (quiet != null) quiet.Invoke(dropdown, new object[] { index });
                else
                {
                    var prop = dropdown.GetType().GetProperty("value");
                    if (prop != null) prop.SetValue(dropdown, index, null);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't show the chosen contract vessel: " + e.Message);
            }
        }
    }

    /// <summary>Node bodies show a chosen contract vessel's name instead of "Any vessel".</summary>
    [HarmonyPatch(typeof(Expansions.Missions.Tests.TestVessel), "GetNodeBodyParameterString")]
    internal static class VesselNodeBodyPatch
    {
        private static void Postfix(Expansions.Missions.Tests.TestVessel __instance, BaseAPField field, ref string __result)
        {
            if (!ContractBuilderMode.Active || field == null || field.name != "vesselID" || __instance.vesselID == 0u) return;
            try
            {
                foreach (var v in ContractVessels.InEditor())
                {
                    if (v.Key != __instance.vesselID) continue;
                    __result = KSP.Localization.Localizer.Format("#autoLOC_8000069", new string[] { v.Name });
                    return;
                }
            }
            catch (Exception)
            {
                // Keep the stock text
            }
        }
    }
}
