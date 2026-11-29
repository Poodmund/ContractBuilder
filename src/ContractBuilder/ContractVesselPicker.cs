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
                    if (cv == null) continue;
                    string name = string.IsNullOrEmpty(cv.vesselName) ? "(unnamed)" : cv.vesselName;
                    list.Add(new Entry { Key = ContractNodes.ContractVesselKey(node.id.ToString()), Name = name });
                }
            }
            return list;
        }

        public static bool IsContractVesselKey(uint key)
        {
            foreach (var e in InEditor()) if (e.Key == key) return true;
            return false;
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
                    labels.Add(Prefix + v.Name);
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
