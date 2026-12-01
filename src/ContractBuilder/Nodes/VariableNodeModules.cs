using System.Collections.Generic;
using System.Globalization;
using ContractBuilder.Core;
using Expansions.Missions;
using Expansions.Missions.Editor;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Variables and counters. Exported as Contract Configurator DATA / DATA_EXPAND nodes and
    // Expression behaviours / requirements, so the contracts need nothing but Contract Configurator.
    // Value keys are read by ContractBuilder.Core.ContractVariables and ContractNodes.
    // =====================================================================================

    public enum VariableType { Body, Biome, Number, WholeNumber, Text }

    /// <summary>How a variable gets its value (ContractVariables.Build).</summary>
    public enum VariableValueMode { Preset, OneOf, OneContractEach, Range, Fixed, Expression }

    /// <summary>Body presets (ContractVariables.BodyPreset).</summary>
    public enum VariableBodyPreset
    {
        OrbitedNotLanded, ReachedNotOrbited, NextUnreached, AnyOrbited, AnyLandedOn,
        AnyWithSurface, AnyWithAtmosphere, HomeMoon, HomeWorld,
    }

    /// <summary>Biome presets (ContractVariables.BiomePreset).</summary>
    public enum VariableBiomePreset { WithScienceLeft, Any, KscBiome }

    public enum VariableUniqueness { None, NotWhileActive, NeverRepeat }

    public enum CounterOperation { Add, Subtract, Set }

    public enum CounterComparison { AtLeast, AtMost, Exactly, Below, Above }

    /// <summary>The project's Contract Variable nodes, for the editor's dropdowns.</summary>
    internal static class EditorVariables
    {
        public static List<ActionContractVariable> All()
        {
            var list = new List<ActionContractVariable>();
            var logic = MissionEditorLogic.Instance;
            var mission = logic != null ? logic.EditorMission : null;
            if (mission == null || mission.nodes == null) return list;
            for (int i = 0; i < mission.nodes.Count; i++)
            {
                var node = mission.nodes.At(i);
                if (node == null || node.actionModules == null) continue;
                foreach (var module in node.actionModules)
                {
                    var v = module as ActionContractVariable;
                    if (v != null && ContractVariables.IsValidName((v.variableName ?? "").Trim())) list.Add(v);
                }
            }
            return list;
        }

        /// <summary>Dropdown items for the variables of one type; the value stored is "@/name".</summary>
        public static List<MEGUIDropDownItem> Items(VariableType type, bool includeNone)
        {
            var list = new List<MEGUIDropDownItem>();
            if (includeNone) list.Add(new MEGUIDropDownItem("None", "", "None"));
            var seen = new HashSet<string>();
            foreach (var v in All())
            {
                string name = v.variableName.Trim();
                if (v.type != type || !seen.Add(name)) continue;
                list.Add(new MEGUIDropDownItem("@/" + name, "@/" + name, "Variable: " + name));
            }
            return list;
        }
    }

    // -------------------------------------------------------------------------------------
    // Contract Variable
    // -------------------------------------------------------------------------------------

    public class ActionContractVariable : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Variable name", Tooltip = "Letters, digits and _ (start with a letter). Use it in texts as @/name, e.g. 'Land on @/target'.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "target")]
        public string variableName = "target";

        [MEGUI_Dropdown(guiName = "Type", canBePinned = false, resetValue = "Body")]
        public VariableType type = VariableType.Body;

        [MEGUI_Dropdown(guiName = "Value", canBePinned = false, Tooltip = "Preset: a ready-made choice (bodies and biomes). One of: a random pick from the list each time the contract is offered. One contract each: a separate contract for every value in the list. Range: a random number. Fixed: one value. Expression: a Contract Configurator expression.", resetValue = "Preset")]
        public VariableValueMode valueMode = VariableValueMode.Preset;

        [MEGUI_Dropdown(guiName = "Body preset", canBePinned = false, Tooltip = "For Type = Body with Value = Preset. Worked out from the player's progress when the contract is offered.", resetValue = "OrbitedNotLanded")]
        public VariableBodyPreset bodyPreset = VariableBodyPreset.OrbitedNotLanded;

        [MEGUI_Dropdown(guiName = "Biome preset", canBePinned = false, Tooltip = "For Type = Biome with Value = Preset.", resetValue = "WithScienceLeft")]
        public VariableBiomePreset biomePreset = VariableBiomePreset.WithScienceLeft;

        [MEGUI_Dropdown(guiName = "Biome on body", canBePinned = false, SetDropDownItems = "BiomeBodyItems", Tooltip = "The body whose biomes a biome preset picks from: a fixed body or a body variable.", resetValue = "Kerbin")]
        public string biomeBody = "Kerbin";

        [MEGUI_InputField(guiName = "Values (comma separated)", Tooltip = "For One of, One contract each and Fixed, e.g. 'Mun, Minmus' or '10000, 25000'.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string values = "";

        [MEGUI_InputField(guiName = "Range: minimum", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float min = 0;

        [MEGUI_InputField(guiName = "Range: maximum", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "100")]
        public float max = 100;

        [MEGUI_InputField(guiName = "Expression", Tooltip = "Contract Configurator expression, e.g. HomeWorld().Children().Random()", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string expression = "";

        [MEGUI_Dropdown(guiName = "Repeat values", canBePinned = false, Tooltip = "None: any value. Not while active: not the value of an accepted copy of this contract. Never repeat: never a value this contract had before.", resetValue = "None")]
        public VariableUniqueness uniqueness = VariableUniqueness.None;

        [MEGUI_InputField(guiName = "Wording when unknown (optional)", Tooltip = "Used in place of @/name in the generic title and description, shown before the value is worked out (e.g. 'an uncharted world'). Empty: 'a celestial body', 'a biome', 'a set amount'...", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string genericText = "";

        [MEGUI_InputField(guiName = "Requirement text (optional)", Tooltip = "The contract is only offered if the variable gets a value. With text, Mission Control shows it as a requirement; without, it's hidden.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string requirementText = "";

        public List<MEGUIDropDownItem> BiomeBodyItems()
        {
            // Includes the body variables
            return BodyChoices.Items(false);
        }

        public override void Awake() { base.Awake(); title = "Contract Variable"; }
        public override string GetInfo() { return "A value Contract Configurator picks when it offers the contract. Use it as @/name."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("variableName", variableName ?? "");
            node.AddValue("type", type.ToString());
            node.AddValue("valueMode", valueMode.ToString());
            node.AddValue("bodyPreset", bodyPreset.ToString());
            node.AddValue("biomePreset", biomePreset.ToString());
            node.AddValue("biomeBody", biomeBody ?? "");
            node.AddValue("values", values ?? "");
            Write(node, "min", min);
            Write(node, "max", max);
            node.AddValue("expression", expression ?? "");
            node.AddValue("uniqueness", uniqueness.ToString());
            node.AddValue("genericText", genericText ?? "");
            node.AddValue("requirementText", requirementText ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "variableName", ref variableName);
            node.TryGetEnum<VariableType>("type", ref type, VariableType.Body);
            node.TryGetEnum<VariableValueMode>("valueMode", ref valueMode, VariableValueMode.Preset);
            node.TryGetEnum<VariableBodyPreset>("bodyPreset", ref bodyPreset, VariableBodyPreset.OrbitedNotLanded);
            node.TryGetEnum<VariableBiomePreset>("biomePreset", ref biomePreset, VariableBiomePreset.WithScienceLeft);
            ReadText(node, "biomeBody", ref biomeBody);
            ReadText(node, "values", ref values);
            Read(node, "min", ref min);
            Read(node, "max", ref max);
            ReadText(node, "expression", ref expression);
            node.TryGetEnum<VariableUniqueness>("uniqueness", ref uniqueness, VariableUniqueness.None);
            ReadText(node, "genericText", ref genericText);
            ReadText(node, "requirementText", ref requirementText);
        }
    }

    // -------------------------------------------------------------------------------------
    // Use Variables (docked onto an objective node, including stock ones)
    // -------------------------------------------------------------------------------------

    public class ActionUseVariables : ContractNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyVariableItems", Tooltip = "The objective uses this body variable instead of the body set on it.", resetValue = "")]
        public string bodyVariable = "";

        [MEGUI_Dropdown(guiName = "Biome", canBePinned = false, SetDropDownItems = "BiomeVariableItems", Tooltip = "Science and situation objectives must happen in this biome variable's biome.", resetValue = "")]
        public string biomeVariable = "";

        [MEGUI_Dropdown(guiName = "Latitude", canBePinned = false, SetDropDownItems = "NumberVariableItems", Tooltip = "Go To, Fly Through, and landed Spawn Kerbal and Spawn Vessel nodes: use this Number variable as the latitude (degrees).", resetValue = "")]
        public string latitudeVariable = "";

        [MEGUI_Dropdown(guiName = "Longitude", canBePinned = false, SetDropDownItems = "NumberVariableItems", Tooltip = "Go To, Fly Through, and landed Spawn Kerbal and Spawn Vessel nodes: use this Number variable as the longitude (degrees).", resetValue = "")]
        public string longitudeVariable = "";

        public List<MEGUIDropDownItem> NumberVariableItems()
        {
            var list = EditorVariables.Items(VariableType.Number, true);
            list.AddRange(EditorVariables.Items(VariableType.WholeNumber, false));
            return list;
        }

        public List<MEGUIDropDownItem> BodyVariableItems() { return EditorVariables.Items(VariableType.Body, true); }
        public List<MEGUIDropDownItem> BiomeVariableItems() { return EditorVariables.Items(VariableType.Biome, true); }

        public override void Awake() { base.Awake(); title = "Use Variables"; }
        public override string GetInfo() { return "Makes the node it's docked onto use variables: an objective's body or biome, or a position's latitude and longitude."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("bodyVariable", bodyVariable ?? "");
            node.AddValue("biomeVariable", biomeVariable ?? "");
            node.AddValue("latitudeVariable", latitudeVariable ?? "");
            node.AddValue("longitudeVariable", longitudeVariable ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "bodyVariable", ref bodyVariable);
            ReadText(node, "biomeVariable", ref biomeVariable);
            ReadText(node, "latitudeVariable", ref latitudeVariable);
            ReadText(node, "longitudeVariable", ref longitudeVariable);
        }
    }

    // -------------------------------------------------------------------------------------
    // Counters (Contract Configurator persistent data, shared by all contracts)
    // -------------------------------------------------------------------------------------

    public class ActionCBCounter : ContractEffect
    {
        [MEGUI_InputField(guiName = "Counter name", Tooltip = "Letters, digits and _. Shared by every contract, so a Requires: Counter node in another contract can check it. Starts at 0.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "stationsBuilt")]
        public string counterName = "stationsBuilt";

        [MEGUI_Dropdown(guiName = "Change", canBePinned = false, resetValue = "Add")]
        public CounterOperation operation = CounterOperation.Add;

        [MEGUI_InputField(guiName = "Amount", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1")]
        public float amount = 1;

        protected override string NodeTitle { get { return "Change Counter"; } }
        public override string GetInfo() { return "Adds to, subtracts from or sets a counter kept between contracts."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("counterName", counterName ?? "");
            node.AddValue("operation", operation.ToString());
            node.AddValue("amount", amount.ToString("R", CultureInfo.InvariantCulture));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "counterName", ref counterName);
            node.TryGetEnum<CounterOperation>("operation", ref operation, CounterOperation.Add);
            string s = node.GetValue("amount");
            float parsed;
            if (s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) amount = parsed;
        }
    }

    public class ActionRequireCounter : RequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Counter name", Tooltip = "A counter changed by Change Counter nodes (in this or other contracts). Never-changed counters are 0.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "stationsBuilt")]
        public string counterName = "stationsBuilt";

        [MEGUI_Dropdown(guiName = "Must be", canBePinned = false, resetValue = "AtLeast")]
        public CounterComparison comparison = CounterComparison.AtLeast;

        [MEGUI_InputField(guiName = "Value", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1")]
        public float value = 1;

        public override void Awake() { base.Awake(); title = "Requires: Counter"; }
        public override string GetInfo() { return "Offer only when a counter kept between contracts has a certain value."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("counterName", counterName ?? "");
            node.AddValue("comparison", comparison.ToString());
            Write(node, "value", value);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "counterName", ref counterName);
            node.TryGetEnum<CounterComparison>("comparison", ref comparison, CounterComparison.AtLeast);
            Read(node, "value", ref value);
        }
    }

    public class ActionRequireExpression : InvertibleRequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Expression (true / false)", Tooltip = "A Contract Configurator expression, e.g. HomeWorld().HaveLandedOn() or $stationsBuilt >= 2 && @/target.HasAtmosphere()", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string expression = "";

        public override void Awake() { base.Awake(); title = "Requires: Expression"; }
        public override string GetInfo() { return "Offer only when a Contract Configurator expression is true."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("expression", expression ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "expression", ref expression);
        }
    }
}
