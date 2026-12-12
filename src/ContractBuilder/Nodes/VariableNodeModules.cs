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

    public enum VariableType { Body, Biome, Number, WholeNumber, Text, Kerbal, Vessel, Other }

    public enum VariableGender { Random, Male, Female }

    public enum VariableVesselType { Any, Station, Base, Ship, Lander, Rover, Probe, Relay, Plane }

    public enum VariableVesselSituation { Any, Orbiting, Landed, Splashed, LandedOrSplashed }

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

    public enum VariableUniqueness { None, NotWhileActive, NeverRepeat, NotWhileActiveInGroup, NeverRepeatInGroup }

    public enum VariableScope { ThisContract, Group }

    /// <summary>
    /// Repeat for Each: what the objective is repeated over. Bodies and Biomes set the objective's body or biome;
    /// the others give a value (@name) its settings can use. (MissionConverter.RepeatTypes has the
    /// Contract Configurator types.)
    /// </summary>
    public enum RepeatOver { Bodies, Biomes, ScienceSubjects, Kerbals, Vessels, Numbers, Situations }

    /// <summary>Repeat for Each: where the bodies come from (MissionConverter.RepeatList).</summary>
    public enum RepeatBodies { List, MoonsOf, Planets, WithSurface, WithAtmosphere, Orbited, LandedOn, OrbitedNotLanded, ReachedNotOrbited, Expression }

    /// <summary>Repeat for Each: where the biomes come from.</summary>
    public enum RepeatBiomes { AllOf, WithScienceLeft, KscBiomes, Expression }

    /// <summary>Repeat for Each: whether one vessel must do every copy, or any vessel may do each.</summary>
    public enum RepeatEachBy { AnyVessel, SameVessel }

    public enum CounterOperation { Add, Subtract, Set }

    /// <summary>When a Change Counter node changes the counter: where it's placed, or whenever the contract is offered.</summary>
    public enum CounterWhen { WherePlaced, ContractOffered }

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

        [MEGUI_InputField(guiName = "Contract Configurator type", Tooltip = "Type Other: the Contract Configurator type of the value, e.g. List<CelestialBody> (a list of bodies), List<string>, ScienceSubject, Duration or bool. Its value is an Expression. Pickers don't offer these; use them in expressions and texts as @/name.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "List<CelestialBody>")]
        public string otherType = "List<CelestialBody>";

        [MEGUI_Dropdown(guiName = "Value", canBePinned = false, Tooltip = "Preset: a ready-made choice (bodies, biomes, a new Kerbal, one of the player's vessels). One of: a random pick from the list each time the contract is offered. One contract each: a separate contract for every value in the list. Range: a random number. Fixed: one value. Expression: a Contract Configurator expression.", resetValue = "Preset")]
        public VariableValueMode valueMode = VariableValueMode.Preset;

        [MEGUI_Dropdown(guiName = "Body preset", canBePinned = false, Tooltip = "Worked out from the player's progress when the contract is offered.", resetValue = "OrbitedNotLanded")]
        public VariableBodyPreset bodyPreset = VariableBodyPreset.OrbitedNotLanded;

        [MEGUI_Dropdown(guiName = "Biome preset", canBePinned = false, resetValue = "WithScienceLeft")]
        public VariableBiomePreset biomePreset = VariableBiomePreset.WithScienceLeft;

        [MEGUI_Dropdown(guiName = "Biome on body", canBePinned = false, SetDropDownItems = "BiomeBodyItems", Tooltip = "The body whose biomes a biome preset picks from: a fixed body or a body variable.", resetValue = "Kerbin")]
        public string biomeBody = "Kerbin";

        [MEGUI_Dropdown(guiName = "Kerbal: gender", canBePinned = false, Tooltip = "A new made-up Kerbal of this gender each time the contract is offered.", resetValue = "Random")]
        public VariableGender kerbalGender = VariableGender.Random;

        [MEGUI_Dropdown(guiName = "Kerbal: trait", canBePinned = false, Tooltip = "The made-up Kerbal's trait.", resetValue = "Any")]
        public KerbalTrait kerbalTrait = KerbalTrait.Any;

        [MEGUI_Dropdown(guiName = "Vessel: type", canBePinned = false, Tooltip = "One of the player's vessels of this type (Any: any type except debris, asteroids, flags and Kerbals on EVA).", resetValue = "Any")]
        public VariableVesselType vesselKind = VariableVesselType.Any;

        [MEGUI_Dropdown(guiName = "Vessel: situation", canBePinned = false, resetValue = "Any")]
        public VariableVesselSituation vesselSituation = VariableVesselSituation.Any;

        [MEGUI_Dropdown(guiName = "Vessel: at body", canBePinned = false, SetDropDownItems = "VesselBodyItems", Tooltip = "The body it's orbiting, landed on or near (its sphere of influence): a body, a body variable, or Any.", resetValue = "Any")]
        public string vesselBody = "";

        [MEGUI_InputField(guiName = "Vessel: at least this many empty seats", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int vesselEmptySeats = 0;

        [MEGUI_InputField(guiName = "Vessel: at least this many free docking ports", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int vesselFreePorts = 0;

        [MEGUI_InputField(guiName = "Values (comma separated)", Tooltip = "e.g. 'Mun, Minmus' or '10000, 25000'.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string values = "";

        [MEGUI_InputField(guiName = "Range: minimum", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float min = 0;

        [MEGUI_InputField(guiName = "Range: maximum", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "100")]
        public float max = 100;

        [MEGUI_InputField(guiName = "Expression", Tooltip = "Contract Configurator expression, e.g. HomeWorld().Children().Random()", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string expression = "";

        [MEGUI_Dropdown(guiName = "Belongs to", canBePinned = false, Tooltip = "ThisContract: the contract's own variable. Group: shared by every contract in this contract's group (Contract Group node), worked out once when KSP loads, so it can't use the player's progress. Contracts of the group use it as @/name too.", resetValue = "ThisContract")]
        public VariableScope scope = VariableScope.ThisContract;

        [MEGUI_Dropdown(guiName = "Repeat values", canBePinned = false, Tooltip = "None: any value. NotWhileActive: not the value of an accepted copy of this contract. NeverRepeat: never a value this contract had before. ...InGroup: the same, across every contract in the group that has a variable of this name (e.g. no two Mun Program contracts on the same biome at once).", resetValue = "None")]
        public VariableUniqueness uniqueness = VariableUniqueness.None;

        [MEGUI_InputField(guiName = "Wording when unknown (optional)", Tooltip = "Used in place of @/name in the generic title and description, shown before the value is worked out (e.g. 'an uncharted world'). Empty: 'a celestial body', 'a biome', 'a set amount'...", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string genericText = "";

        [MEGUI_InputField(guiName = "Requirement text (optional)", Tooltip = "The contract is only offered if the variable gets a value. With text, Mission Control shows it as a requirement; without, it's hidden.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string requirementText = "";

        [MEGUI_Checkbox(guiName = "Must have a value", Tooltip = "On: the contract is only offered once the variable gets a value (Contract Configurator's requiredValue). Off: it's offered anyway, e.g. for a list that may be empty.", resetValue = "true")]
        public bool required = true;

        public List<MEGUIDropDownItem> VesselBodyItems() { return BodyChoices.ItemsWithAny(); }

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
            node.AddValue("kerbalGender", kerbalGender.ToString());
            node.AddValue("kerbalTrait", kerbalTrait.ToString());
            node.AddValue("vesselKind", vesselKind.ToString());
            node.AddValue("vesselSituation", vesselSituation.ToString());
            node.AddValue("vesselBody", vesselBody ?? "");
            node.AddValue("vesselEmptySeats", vesselEmptySeats.ToString(CultureInfo.InvariantCulture));
            node.AddValue("vesselFreePorts", vesselFreePorts.ToString(CultureInfo.InvariantCulture));
            node.AddValue("values", values ?? "");
            Write(node, "min", min);
            Write(node, "max", max);
            node.AddValue("expression", expression ?? "");
            node.AddValue("scope", scope.ToString());
            node.AddValue("uniqueness", uniqueness.ToString());
            node.AddValue("genericText", genericText ?? "");
            node.AddValue("requirementText", requirementText ?? "");
            node.AddValue("otherType", otherType ?? "");
            node.AddValue("required", required);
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
            node.TryGetEnum<VariableGender>("kerbalGender", ref kerbalGender, VariableGender.Random);
            node.TryGetEnum<KerbalTrait>("kerbalTrait", ref kerbalTrait, KerbalTrait.Any);
            node.TryGetEnum<VariableVesselType>("vesselKind", ref vesselKind, VariableVesselType.Any);
            node.TryGetEnum<VariableVesselSituation>("vesselSituation", ref vesselSituation, VariableVesselSituation.Any);
            ReadText(node, "vesselBody", ref vesselBody);
            Read(node, "vesselEmptySeats", ref vesselEmptySeats);
            Read(node, "vesselFreePorts", ref vesselFreePorts);
            ReadText(node, "values", ref values);
            Read(node, "min", ref min);
            Read(node, "max", ref max);
            ReadText(node, "expression", ref expression);
            node.TryGetEnum<VariableScope>("scope", ref scope, VariableScope.ThisContract);
            node.TryGetEnum<VariableUniqueness>("uniqueness", ref uniqueness, VariableUniqueness.None);
            ReadText(node, "genericText", ref genericText);
            ReadText(node, "requirementText", ref requirementText);
            ReadText(node, "otherType", ref otherType);
            node.TryGetValue("required", ref required);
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
    // Repeat for Each (docked onto an objective: Contract Configurator's ITERATOR)
    // -------------------------------------------------------------------------------------

    public class ActionCBRepeatForEach : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Name", Tooltip = "Letters, digits and _ (start with a letter). @name is the item of each copy: use it in 'Title for each' (e.g. 'Orbit @moon') and in the settings of the objective, or of the objectives in the group, e.g. @subject.Biome(). If it's the name of one of the objective's own Contract Configurator settings (e.g. kerbal, vessel, targetBody), the repeat sets that setting.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "each")]
        public string eachName = "each";

        [MEGUI_Dropdown(guiName = "Repeat for each", canBePinned = false, Tooltip = "Bodies: the objective's celestial body becomes each body in turn. Biomes: its biome becomes each biome in turn (science and situation objectives). ScienceSubjects, Kerbals, Vessels, Numbers, Situations (experiment situations): each copy gets one from the expression below, as @name. Docked onto a logic group (All Of, Any Of...), the whole group is repeated, and its objectives can use @name.", resetValue = "Bodies")]
        public RepeatOver over = RepeatOver.Bodies;

        [MEGUI_Dropdown(guiName = "Bodies", canBePinned = false, Tooltip = "List: the bodies typed below. MoonsOf: the moons of the body below. Planets, WithSurface, WithAtmosphere: every such body. Orbited, LandedOn, OrbitedNotLanded, ReachedNotOrbited: worked out from the player's progress when the contract is offered. Expression: a Contract Configurator list expression.", resetValue = "List")]
        public RepeatBodies bodies = RepeatBodies.List;

        [MEGUI_Dropdown(guiName = "Biomes", canBePinned = false, Tooltip = "AllOf: every biome of the body below. WithScienceLeft: the ones that still have science left when the contract is offered. KscBiomes: the KSC's own small biomes. Expression: a Contract Configurator list expression.", resetValue = "AllOf")]
        public RepeatBiomes biomes = RepeatBiomes.AllOf;

        [MEGUI_Dropdown(guiName = "Of body", canBePinned = false, SetDropDownItems = "BodyItems", Tooltip = "The body (or a body variable) whose moons or biomes are used.", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_InputField(guiName = "List (comma separated)", Tooltip = "e.g. 'Mun, Minmus'. Body variables (@/name) can be listed too.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string values = "";

        [MEGUI_InputField(guiName = "Expression", Tooltip = "A Contract Configurator list, e.g. AllBodies().Where(cb => cb.IsPlanet() && cb.HaveReached()) for bodies, @/subjects (a list variable) for science subjects or Kerbals, [0, 1, 2] for numbers, [ SrfLanded, FlyingLow ] for situations.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string expression = "";

        [MEGUI_Dropdown(guiName = "Each copy done by", canBePinned = false, Tooltip = "AnyVessel: each copy can be done by any vessel, separately. SameVessel: one vessel must do them all. An objective for a particular vessel (your vessel, a Contract Vessel) is always done by that vessel. (On a logic group, its own Same vessel setting decides.)", resetValue = "AnyVessel")]
        public RepeatEachBy eachBy = RepeatEachBy.AnyVessel;

        [MEGUI_InputField(guiName = "Title for each (optional)", Tooltip = "The title of each copy, e.g. 'Orbit @moon' with Name 'moon'. Empty: Contract Configurator's own title for the objective, which names the body.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string eachTitle = "";

        public override void Awake() { base.Awake(); title = "Repeat for Each"; }
        public override string GetInfo() { return "Repeats the objective (or logic group) it's docked onto for each item in a list: bodies, biomes, science subjects, Kerbals, vessels, numbers or situations."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("eachName", eachName ?? "");
            node.AddValue("over", over.ToString());
            node.AddValue("bodies", bodies.ToString());
            node.AddValue("biomes", biomes.ToString());
            node.AddValue("body", body ?? "");
            node.AddValue("values", values ?? "");
            node.AddValue("expression", expression ?? "");
            node.AddValue("eachBy", eachBy.ToString());
            node.AddValue("eachTitle", eachTitle ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "eachName", ref eachName);
            node.TryGetEnum<RepeatOver>("over", ref over, RepeatOver.Bodies);
            node.TryGetEnum<RepeatBodies>("bodies", ref bodies, RepeatBodies.List);
            node.TryGetEnum<RepeatBiomes>("biomes", ref biomes, RepeatBiomes.AllOf);
            ReadText(node, "body", ref body);
            ReadText(node, "values", ref values);
            ReadText(node, "expression", ref expression);
            node.TryGetEnum<RepeatEachBy>("eachBy", ref eachBy, RepeatEachBy.AnyVessel);
            ReadText(node, "eachTitle", ref eachTitle);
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

        [MEGUI_InputField(guiName = "Amount", Tooltip = "A number, or an expression worked out when the counter changes, e.g. @/touristCount or @/payload * 2.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "1")]
        public string amount = "1";

        [MEGUI_Dropdown(guiName = "When", canBePinned = false, Tooltip = "WherePlaced: when its place in the graph says (docked to Start = on acceptance, after an objective, on an End node). ContractOffered: every time the contract is offered (dock it to Start).", resetValue = "WherePlaced")]
        public CounterWhen when = CounterWhen.WherePlaced;

        protected override string NodeTitle { get { return "Change Counter"; } }
        public override string GetInfo() { return "Adds to, subtracts from or sets a counter kept between contracts."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("counterName", counterName ?? "");
            node.AddValue("operation", operation.ToString());
            node.AddValue("amount", amount ?? "1");
            node.AddValue("when", when.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "counterName", ref counterName);
            node.TryGetEnum<CounterOperation>("operation", ref operation, CounterOperation.Add);
            node.TryGetEnum<CounterWhen>("when", ref when, CounterWhen.WherePlaced);
            Num.ReadText(node, "amount", ref amount);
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
