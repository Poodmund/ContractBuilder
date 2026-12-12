using System.Collections.Generic;
using Expansions.Missions.Editor;

namespace ContractBuilder.Nodes
{
    /// <summary>
    /// Celestial body choices for the nodes' body dropdowns (MEGUI_Dropdown SetDropDownItems). Uses the
    /// bodies the game loaded, so planet packs are included; the value stored is the body's name.
    /// The project's body variables follow, stored as "@/name".
    /// </summary>
    internal static class BodyChoices
    {
        private static readonly string[] Stock =
        {
            "Sun", "Moho", "Eve", "Gilly", "Kerbin", "Mun", "Minmus", "Duna", "Ike", "Dres",
            "Jool", "Laythe", "Vall", "Tylo", "Bop", "Pol", "Eeloo",
        };

        public static List<MEGUIDropDownItem> Items(bool includeNone)
        {
            var list = new List<MEGUIDropDownItem>();
            if (includeNone) list.Add(new MEGUIDropDownItem("None", null, "None"));
            var seen = new HashSet<string>();
            if (FlightGlobals.Bodies != null)
            {
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body == null || string.IsNullOrEmpty(body.name) || !seen.Add(body.name)) continue;
                    list.Add(new MEGUIDropDownItem(body.name, body.name, body.name));
                }
            }
            if (seen.Count == 0)
            {
                foreach (var name in Stock) list.Add(new MEGUIDropDownItem(name, name, name));
            }
            list.AddRange(EditorVariables.Items(VariableType.Body, false));
            return list;
        }

        /// <summary>"Any" (no value, saved as empty), then the bodies and body variables.</summary>
        public static List<MEGUIDropDownItem> ItemsWithAny()
        {
            var list = new List<MEGUIDropDownItem> { new MEGUIDropDownItem("Any", null, "Any") };
            list.AddRange(Items(false));
            return list;
        }
    }
}
