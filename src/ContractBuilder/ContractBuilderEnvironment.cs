using System;
using System.Collections.Generic;
using System.IO;
using Expansions.Missions.Editor;
using UnityEngine;

namespace ContractBuilder
{
    /// <summary>
    /// Everything that makes the Mission Builder look and behave like the Contract Builder:
    /// where projects are saved, "Mission" wording, and controls that don't apply to contracts.
    /// </summary>
    public static class ContractBuilderEnvironment
    {
        /// <summary>Folder (next to "Missions") where Contract Builder projects are saved.</summary>
        public static string ProjectsPath
        {
            get { return KSPUtil.ApplicationRootPath + "ContractBuilder/"; }
        }

        private static string StockUsersMissionsPath
        {
            get { return KSPUtil.ApplicationRootPath + "Missions/"; }
        }

        /// <summary>Example contracts shipped with the mod: the Open dialog's "Example Templates" tab.</summary>
        public static string ExampleTemplatesPath
        {
            get { return KSPUtil.ApplicationRootPath + "GameData/ContractBuilder/ExampleTemplates/"; }
        }

        /// <summary>
        /// Replacement for MissionsUtils.StockMissionsPath: in contract mode the "Stock" tab lists the
        /// Contract Builder's example contracts instead of Making History's missions.
        /// </summary>
        public static string StockMissionsPath()
        {
            if (!ContractBuilderMode.Active) return Expansions.Missions.MissionsUtils.ExpansionRootPath + "Missions/";
            return ExampleTemplatesPath;
        }

        /// <summary>
        /// Replacement for MissionsUtils.UsersMissionsPath. The Mission Builder's code is patched
        /// to call this instead, so in contract mode every save, load, rename and delete uses the
        /// Contract Builder folder, while the stock Mission Builder keeps using "Missions".
        /// </summary>
        public static string UsersMissionsPath()
        {
            if (!ContractBuilderMode.Active) return StockUsersMissionsPath;
            string path = ProjectsPath;
            try
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't create " + path + ": " + e.Message);
            }
            return path;
        }

        // ------------------------------------------------------------------
        // Wording: swap the English text of the editor's translation tags while in contract mode
        // ------------------------------------------------------------------

        private static readonly Dictionary<string, string> Wording = new Dictionary<string, string>
        {
            { "#autoLOC_8200060", "Contract Builder" },            // Mission Builder
            { "#autoLOC_8100009", "Leave Contract Builder" },      // Leave Mission Builder
            { "#autoLOC_8003053", "Return to Contract Builder" },  // Return to Mission Builder
            { "#autoLOC_8100014", "New Contract" },                // New Mission (dialog)
            { "#autoLOC_8100018", "New Contract" },                // New Mission (default title)
            { "#autoLOC_8006018", "Create new contract" },
            { "#autoLOC_8200099", "New Contract Name" },
            { "#autoLOC_8200071", "No Contract Name Provided" },
            { "#autoLOC_8002002", "Save Contract" },
            { "#autoLOC_8100033", "Load Contract" },
            { "#autoLOC_8200122", "Select a Contract to Open" },
            { "#autoLOC_8200123", "My Contracts" },                // Community Created (Open dialog tab)
            { "#autoLOC_8200124", "Example Templates" },           // Stock Mission (Open dialog tab)
            { "#autoLOC_8007223", "Delete Contract" },
            { "#autoLOC_8002028", "Contract Briefing" },
            { "#autoLOC_8003102", "Contract Briefing" },
            { "#autoLOC_8014003", "Contract Briefing" },
            { "#autoLOC_8014121", "Contract Briefing" },
            { "#autoLOC_8014122", "Contract Briefing" },
            { "#autoLOC_8014129", "Contract Briefing" },
            { "#autoLOC_8400092", "Contract Briefing" },
            { "#autoLOC_8002029", "Show Contract Briefing" },
            { "#autoLOC_8100002", "Opening Contract Briefing Dialog" },
            { "#autoLOC_8200073", "Contract Briefing Information" },
            { "#autoLOC_8200085", "Enter the contract description..." },
            { "#autoLOC_8006100", "Contract brief" },
            { "#autoLOC_8200074", "Contract Validation Report" },
            { "#autoLOC_8200086", "No objectives in the current contract" },
            { "#autoLOC_8004153", "Contract Kerbals" },            // Mission Settings (start node): only the roster is shown
            { "#autoLOC_8004154", "Contract Kerbals" },
            { "#autoLOC_8100052", "Contract End Options" },
            { "#autoLOC_8100053", "Contract End Text" },
            { "#autoLOC_8100304", "Contract End" },
            { "#autoLOC_8000080", "Time Since Accepted" },          // Time of Mission (node)
            { "#autoLOC_8004037", "Check time since the contract was accepted" },
        };

        private static readonly Dictionary<string, string> originalWording = new Dictionary<string, string>();

        /// <summary>Original English text -> hand-written contract text, for strings that arrive already translated.</summary>
        private static readonly Dictionary<string, string> literalWording = new Dictionary<string, string>();

        /// <summary>
        /// Contract wording for text the game translated before the Contract Builder opened
        /// (e.g. node names and descriptions, translated when the game loaded its node files).
        /// </summary>
        public static string Rephrase(string text)
        {
            if (string.IsNullOrEmpty(text) || text.StartsWith("#")) return text;
            string mapped;
            if (literalWording.TryGetValue(text, out mapped)) return mapped;
            return ToContractWording(text);
        }

        /// <summary>The game's tag -> text table, fetched by reflection so a type mismatch can't break the build.</summary>
        private static IDictionary<string, string> Tags
        {
            get
            {
                try
                {
                    const System.Reflection.BindingFlags flags =
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
                    var type = typeof(KSP.Localization.Localizer);
                    object value = null;
                    var prop = type.GetProperty("Tags", flags);
                    if (prop != null) value = prop.GetValue(null, null);
                    else
                    {
                        var field = type.GetField("Tags", flags);
                        if (field != null) value = field.GetValue(null);
                    }
                    var tags = value as IDictionary<string, string>;
                    if (tags == null) ContractBuilderMode.LogWarning("Localizer.Tags isn't available; wording left unchanged.");
                    return tags;
                }
                catch (Exception e)
                {
                    ContractBuilderMode.LogWarning("Couldn't read Localizer.Tags: " + e.Message);
                    return null;
                }
            }
        }

        /// <summary>"mission" in any form, except "Mission Control" (the KSC building keeps its name).</summary>
        private static readonly System.Text.RegularExpressions.Regex MissionWord =
            new System.Text.RegularExpressions.Regex(@"\b([Mm])ission(s?)\b(?! Control)");

        /// <summary>Making History's own text lives in tags #autoLOC_8000000 to #autoLOC_8499999.</summary>
        private static bool IsMakingHistoryTag(string tag)
        {
            int number;
            return tag != null && tag.StartsWith("#autoLOC_") &&
                   int.TryParse(tag.Substring(9), out number) && number >= 8000000 && number < 8500000;
        }

        private static string ToContractWording(string text)
        {
            return MissionWord.Replace(text, m =>
                (m.Groups[1].Value == "M" ? "Contract" : "contract") + m.Groups[2].Value);
        }

        public static void ApplyWording()
        {
            var tags = Tags;
            if (tags == null) return;

            // 1. Every Making History string: Mission -> Contract
            var keys = new List<string>(tags.Keys);
            int changed = 0;
            foreach (var key in keys)
            {
                if (!IsMakingHistoryTag(key)) continue;
                string value = tags[key];
                if (string.IsNullOrEmpty(value) || value.IndexOf("ission", StringComparison.Ordinal) < 0) continue;
                string replaced = ToContractWording(value);
                if (replaced == value) continue;
                if (!originalWording.ContainsKey(key)) originalWording[key] = value;
                tags[key] = replaced;
                changed++;
            }

            // 2. Hand-written versions where a plain word swap doesn't read well
            foreach (var kv in Wording)
            {
                string original;
                if (!tags.TryGetValue(kv.Key, out original)) continue;
                if (!originalWording.ContainsKey(kv.Key)) originalWording[kv.Key] = original;
                tags[kv.Key] = kv.Value;
                literalWording[originalWording[kv.Key]] = kv.Value;
            }
            ContractBuilderMode.Log("Contract wording applied to " + changed + " Making History strings (+" + Wording.Count + " hand-written).");
        }

        public static void RestoreWording()
        {
            if (originalWording.Count == 0) return;
            var tags = Tags;
            if (tags != null)
            {
                foreach (var kv in originalWording) tags[kv.Key] = kv.Value;
            }
            originalWording.Clear();
            literalWording.Clear();
        }

        // ------------------------------------------------------------------
        // Editor UI
        // ------------------------------------------------------------------

        /// <summary>Hides mission-only controls and fixes any text baked into the scene. Call once the editor is up.</summary>
        public static void AdjustEditorUI()
        {
            var editor = MissionEditorLogic.Instance;
            if (editor == null) return;

            // Mission-only buttons: test flight, mission briefing/export, and launching the mission into
            // the Tracking Station. None of these apply to a contract.
            var hidden = new List<string>();
            foreach (var pair in new[]
            {
                new KeyValuePair<string, UnityEngine.UI.Button>("Test", editor.buttonTest),
                new KeyValuePair<string, UnityEngine.UI.Button>("Export", editor.buttonExport),
                new KeyValuePair<string, UnityEngine.UI.Button>("Briefing", editor.buttonBrief),
                new KeyValuePair<string, UnityEngine.UI.Button>("Tracking Station", editor.buttonTS),
            })
            {
                if (pair.Value == null) continue;
                pair.Value.gameObject.SetActive(false);
                hidden.Add(pair.Key);
            }
            ContractBuilderMode.Log("Hid mission-only editor buttons: " + string.Join(", ", hidden.ToArray()) + ".");

            var leftover = new List<string>();
            foreach (var text in UnityEngine.Object.FindObjectsOfType<TMPro.TMP_Text>())
            {
                if (text == null || string.IsNullOrEmpty(text.text)) continue;
                if (text.text.Contains("Mission Builder"))
                {
                    text.text = text.text.Replace("Mission Builder", "Contract Builder");
                }
                else if (text.text.IndexOf("mission", StringComparison.OrdinalIgnoreCase) >= 0 && text.text.Length < 60)
                {
                    leftover.Add("'" + text.text + "' (" + text.gameObject.name + ")");
                }
            }
            if (leftover.Count > 0)
            {
                ContractBuilderMode.Log("Editor text still mentioning 'mission': " + string.Join(", ", leftover.ToArray()));
            }
        }
    }
}
