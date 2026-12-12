using System.Collections.Generic;
using System.Globalization;
using Expansions.Missions;
using Expansions.Missions.Editor;
using Expansions.Missions.Tests;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Contract Builder objective nodes: Contract Configurator parameters that have no stock
    // Mission Builder node. They only describe the objective for the exporter; the Contract
    // Builder never flies a contract as a mission, so Test() always returns false.
    //
    // Paired with the Objective*.cfg MEBASICNODEs; value keys are read by MissionConverter.MapTest.
    // Vessel objectives inherit the stock vessel picker (vesselID) from TestVessel.
    // =====================================================================================

    public enum AntennaKind { Transmit, Relay, Either }
    public enum ResourceMeasure { Amount, Capacity }
    public enum PartCheck { Part, PartModule, PartModuleType, Category, Manufacturer }
    public enum VesselKindChoice { Ship, Station, Base, Lander, Probe, Relay, Rover, Plane, EVA }
    public enum CountdownStart { ContractAccepted, NextLaunch }
    public enum ClockStart { ContractAccepted, NextLaunch, ObjectiveCompleted }
    public enum ClockEnd { ContractCompleted, ObjectiveCompleted }
    public enum FlightSituation { Any, Landed, Splashed, PreLaunch, Flying, SubOrbital, Orbiting, Escaping, LandedOrSplashed }
    public enum AltitudeReference { SeaLevel, Terrain }
    public enum SpeedReference { Surface, Orbit, Automatic }
    public enum DeltaVReference { Actual, Vacuum }
    public enum ScienceSituation { Any, SrfLanded, SrfSplashed, FlyingLow, FlyingHigh, InSpaceLow, InSpaceHigh }
    /// <summary>Where science data must be collected (CollectScience location).</summary>
    public enum ScienceWhere { Any, Surface, Space }
    /// <summary>What must be done with the data (CollectScience recoveryMethod; CollectOnly = none).</summary>
    public enum ScienceData { CollectOnly, Recover, Transmit, RecoverOrTransmit, Ideal }
    public enum OrbitSituation { Orbiting, SubOrbital, Escaping }

    internal static class Num
    {
        public static string S(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        // (a float field written as a float: as a double, 2.5E+10 would be 24999999488 and 0.1 0.100000001490116)
        public static string S(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        public static string S(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        public static void Read(ConfigNode node, string key, ref float value)
        {
            float parsed;
            string s = node.GetValue(key);
            if (s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) value = parsed;
        }

        public static void Read(ConfigNode node, string key, ref int value)
        {
            int parsed;
            string s = node.GetValue(key);
            if (s != null && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) value = parsed;
        }

        public static void ReadText(ConfigNode node, string key, ref string value)
        {
            string s = node.GetValue(key);
            if (s != null) value = s;
        }

        public static System.Guid ReadGuid(ConfigNode node, string key)
        {
            string s = node.GetValue(key);
            if (string.IsNullOrEmpty(s)) return System.Guid.Empty;
            try { return new System.Guid(s); }
            catch (System.FormatException) { return System.Guid.Empty; }
        }
    }

    /// <summary>A vessel objective: has the stock vessel picker. Never evaluated by the Contract Builder.</summary>
    public abstract class ContractVesselObjective : TestVessel
    {
        /// <summary>Items for body dropdowns (see BodyChoices).</summary>
        public List<MEGUIDropDownItem> BodyItems() { return BodyChoices.Items(false); }

        protected abstract string NodeTitle { get; }
        public override void Awake() { base.Awake(); title = NodeTitle; }
        public override bool Test() { return false; }
    }

    /// <summary>An objective that isn't about one vessel.</summary>
    public abstract class ContractObjective : TestModule
    {
        /// <summary>Items for body dropdowns (see BodyChoices).</summary>
        public List<MEGUIDropDownItem> BodyItems() { return BodyChoices.Items(false); }

        protected abstract string NodeTitle { get; }
        public override void Awake() { base.Awake(); title = NodeTitle; }
        public override bool Test() { return false; }
    }

    // ---------------------------------------------------------------- vessel objectives

    public class TestCBHasAntenna : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Antenna type", canBePinned = false, resetValue = "Transmit")]
        public AntennaKind antennaType = AntennaKind.Transmit;

        [MEGUI_InputField(guiName = "Minimum antenna power", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minAntennaPower = 0;

        [MEGUI_InputField(guiName = "Maximum antenna power (0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxAntennaPower = 0;

        protected override string NodeTitle { get { return "Vessel Has Antenna"; } }
        public override string GetInfo() { return "The vessel has a transmitting or relay antenna of a given power."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("antennaType", antennaType.ToString());
            node.AddValue("minAntennaPower", Num.S(minAntennaPower));
            node.AddValue("maxAntennaPower", Num.S(maxAntennaPower));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<AntennaKind>("antennaType", ref antennaType, AntennaKind.Transmit);
            Num.Read(node, "minAntennaPower", ref minAntennaPower);
            Num.Read(node, "maxAntennaPower", ref maxAntennaPower);
        }
    }

    public class TestCBCrewCapacity : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Minimum crew seats", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCapacity = 1;

        [MEGUI_InputField(guiName = "Maximum crew seats (0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCapacity = 0;

        protected override string NodeTitle { get { return "Vessel Crew Capacity"; } }
        public override string GetInfo() { return "The vessel has a number of crew seats."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("minCapacity", Num.S(minCapacity)); node.AddValue("maxCapacity", Num.S(maxCapacity)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "minCapacity", ref minCapacity); Num.Read(node, "maxCapacity", ref maxCapacity); }
    }

    public class TestCBVesselAstronauts : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        [MEGUI_InputField(guiName = "Minimum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int minExperience = 0;

        [MEGUI_InputField(guiName = "Maximum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "5")]
        public int maxExperience = 5;

        [MEGUI_InputField(guiName = "At least this many", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "At most this many (0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        [MEGUI_InputField(guiName = "Specific Kerbals aboard", Tooltip = "Optional: names separated by commas, e.g. Jebediah Kerman, Valentina Kerman. All must be aboard. When used, the trait, experience and count settings above are ignored.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbals = "";

        [MEGUI_InputField(guiName = "Kerbals that don't count", Tooltip = "Optional: names separated by commas. These Kerbals aren't counted (e.g. the pilot who flew them there).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string excludeKerbals = "";

        protected override string NodeTitle { get { return "Vessel Has Astronauts"; } }
        public override string GetInfo() { return "The vessel carries kerbals of a trait and experience level."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("trait", trait.ToString());
            node.AddValue("minExperience", Num.S(minExperience));
            node.AddValue("maxExperience", Num.S(maxExperience));
            node.AddValue("minCount", Num.S(minCount));
            node.AddValue("maxCount", Num.S(maxCount));
            node.AddValue("kerbals", kerbals ?? "");
            node.AddValue("excludeKerbals", excludeKerbals ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            Num.Read(node, "minExperience", ref minExperience);
            Num.Read(node, "maxExperience", ref maxExperience);
            Num.Read(node, "minCount", ref minCount);
            Num.Read(node, "maxCount", ref maxCount);
            Num.ReadText(node, "kerbals", ref kerbals);
            Num.ReadText(node, "excludeKerbals", ref excludeKerbals);
        }
    }

    public class TestCBHasResource : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Check", canBePinned = false, Tooltip = "Amount on board, or tank capacity.", resetValue = "Amount")]
        public ResourceMeasure measure = ResourceMeasure.Amount;

        [MEGUI_InputField(guiName = "Resource", Tooltip = "Resource name, e.g. LiquidFuel, Ore, ElectricCharge.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Ore")]
        public string resource = "Ore";

        [MEGUI_InputField(guiName = "Minimum", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1")]
        public float minQuantity = 1;

        [MEGUI_InputField(guiName = "Maximum (0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxQuantity = 0;

        protected override string NodeTitle { get { return "Vessel Has Resource"; } }
        public override string GetInfo() { return "The vessel carries (or can carry) an amount of a resource."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("measure", measure.ToString());
            node.AddValue("resource", resource ?? "");
            node.AddValue("minQuantity", Num.S(minQuantity));
            node.AddValue("maxQuantity", Num.S(maxQuantity));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<ResourceMeasure>("measure", ref measure, ResourceMeasure.Amount);
            Num.ReadText(node, "resource", ref resource);
            Num.Read(node, "minQuantity", ref minQuantity);
            Num.Read(node, "maxQuantity", ref maxQuantity);
        }
    }

    public class TestCBResourceConsumption : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Resource", Tooltip = "Resource name, e.g. LiquidFuel, ElectricCharge.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "ElectricCharge")]
        public string resource = "ElectricCharge";

        [MEGUI_InputField(guiName = "Minimum use per second", Tooltip = "Negative values mean the resource is being produced.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0.1")]
        public float minRate = 0.1f;

        [MEGUI_InputField(guiName = "Maximum use per second (0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxRate = 0;

        protected override string NodeTitle { get { return "Resource Use Rate"; } }
        public override string GetInfo() { return "The vessel uses (or produces) a resource at a rate."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("resource", resource ?? "");
            node.AddValue("minRate", Num.S(minRate));
            node.AddValue("maxRate", Num.S(maxRate));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "resource", ref resource);
            Num.Read(node, "minRate", ref minRate);
            Num.Read(node, "maxRate", ref maxRate);
        }
    }

    public class TestCBHasParts : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Check", canBePinned = false, resetValue = "Part")]
        public PartCheck check = PartCheck.Part;

        [MEGUI_InputField(guiName = "Value", Tooltip = "Part name (e.g. mk1pod.v2), module name (e.g. ModuleDockingNode), module type (e.g. Antenna), category (e.g. Science) or manufacturer. Separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string value = "";

        [MEGUI_InputField(guiName = "At least this many", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "At most this many (0 = no limit)", Tooltip = "Set 'at least' to 0 and this to 0 to require that the vessel has none.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        protected override string NodeTitle { get { return "Vessel Has Parts"; } }
        public override string GetInfo() { return "The vessel includes (or doesn't include) certain parts."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("check", check.ToString());
            node.AddValue("value", value ?? "");
            node.AddValue("minCount", Num.S(minCount));
            node.AddValue("maxCount", Num.S(maxCount));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<PartCheck>("check", ref check, PartCheck.Part);
            Num.ReadText(node, "value", ref value);
            Num.Read(node, "minCount", ref minCount);
            Num.Read(node, "maxCount", ref maxCount);
        }
    }

    public class TestCBVesselType : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Vessel type", canBePinned = false, resetValue = "Station")]
        public VesselKindChoice vesselType = VesselKindChoice.Station;

        protected override string NodeTitle { get { return "Vessel Type"; } }
        public override string GetInfo() { return "The vessel is set to a type (station, base, probe...)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vesselType", vesselType.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<VesselKindChoice>("vesselType", ref vesselType, VesselKindChoice.Station); }
    }

    public class TestCBNoStaging : ContractVesselObjective
    {
        [MEGUI_Checkbox(guiName = "Staging fails the contract", Tooltip = "On: staging fails the whole contract. Off: only this objective becomes incomplete.", resetValue = "true")]
        public bool failContract = true;

        protected override string NodeTitle { get { return "No Staging"; } }
        public override string GetInfo() { return "The vessel must not stage."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("failContract", failContract); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("failContract", ref failContract); }
    }

    public class TestCBReachSpace : ContractVesselObjective
    {
        protected override string NodeTitle { get { return "Reach Space"; } }
        public override string GetInfo() { return "The vessel reaches space (above the home body's atmosphere)."; }
    }

    public class TestCBNewVessel : ContractVesselObjective
    {
        protected override string NodeTitle { get { return "New Vessel"; } }
        public override string GetInfo() { return "The vessel must have been launched after the contract was accepted."; }
    }

    public class TestCBReturnHome : ContractVesselObjective
    {
        protected override string NodeTitle { get { return "Return Home"; } }
        public override string GetInfo() { return "The vessel returns to Kerbin (landed or splashed down)."; }
    }

    public class TestCBVesselDestroyed : ContractVesselObjective
    {
        [MEGUI_Checkbox(guiName = "Must hit the ground", resetValue = "false")]
        public bool mustImpactTerrain = false;

        protected override string NodeTitle { get { return "Vessel Destroyed"; } }
        public override string GetInfo() { return "The vessel is destroyed (e.g. an impactor)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("mustImpactTerrain", mustImpactTerrain); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("mustImpactTerrain", ref mustImpactTerrain); }
    }

    public class TestCBNotVessel : ContractVesselObjective
    {
        [MEGUI_VesselSelect(guiName = "Must not be", resetValue = "0")]
        public uint otherVesselID;

        protected override string NodeTitle { get { return "Not That Vessel"; } }
        public override string GetInfo() { return "The vessel must be a different vessel from the one chosen (e.g. not the station it visits)."; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "otherVesselID") return "Must not be: " + ContractVessels.Label(otherVesselID);
            return base.GetNodeBodyParameterString(field);
        }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("otherVesselID", otherVesselID); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("otherVesselID", ref otherVesselID); }
    }

    public class TestCBDocking : ContractVesselObjective
    {
        [MEGUI_VesselSelect(guiName = "Docks with", resetValue = "0")]
        public uint otherVesselID;

        protected override string NodeTitle { get { return "Docking"; } }
        public override string GetInfo() { return "The vessel docks with another vessel. No docking ports to pick: any port will do."; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "otherVesselID") return "Docks with: " + ContractVessels.Label(otherVesselID);
            return base.GetNodeBodyParameterString(field);
        }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("otherVesselID", otherVesselID); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("otherVesselID", ref otherVesselID); }
    }

    public class TestCBOrbitalSurvey : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        protected override string NodeTitle { get { return "Orbital Survey"; } }
        public override string GetInfo() { return "The vessel performs an orbital resource survey of a body."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "body", ref body); }
    }

    // ---------------------------------------------------------------- other objectives

    public class TestCBTargetDestroyed : ContractObjective
    {
        [MEGUI_VesselSelect(guiName = "Target vessel", resetValue = "0")]
        public uint targetVesselID;

        protected override string NodeTitle { get { return "Destroy Target"; } }
        public override string GetInfo() { return "A vessel spawned by the contract is destroyed."; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "targetVesselID") return "Target vessel: " + ContractVessels.Label(targetVesselID);
            return base.GetNodeBodyParameterString(field);
        }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("targetVesselID", targetVesselID); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("targetVesselID", ref targetVesselID); }
    }

    public class TestCBAstronautsHired : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        [MEGUI_InputField(guiName = "Minimum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int minExperience = 0;

        [MEGUI_InputField(guiName = "Maximum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "5")]
        public int maxExperience = 5;

        [MEGUI_InputField(guiName = "At least this many", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "At most this many (0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        protected override string NodeTitle { get { return "Astronauts Hired"; } }
        public override string GetInfo() { return "The Astronaut Complex has Kerbals of a trait and experience level (hire or train them)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("trait", trait.ToString());
            node.AddValue("minExperience", Num.S(minExperience));
            node.AddValue("maxExperience", Num.S(maxExperience));
            node.AddValue("minCount", Num.S(minCount));
            node.AddValue("maxCount", Num.S(maxCount));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            Num.Read(node, "minExperience", ref minExperience);
            Num.Read(node, "maxExperience", ref maxExperience);
            Num.Read(node, "minCount", ref minCount);
            Num.Read(node, "maxCount", ref maxCount);
        }
    }

    public class TestCBCountdown : ContractObjective
    {
        [MEGUI_InputField(guiName = "Time limit (days)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10")]
        public float days = 10;

        [MEGUI_Dropdown(guiName = "Starts", canBePinned = false, resetValue = "ContractAccepted")]
        public CountdownStart start = CountdownStart.ContractAccepted;

        protected override string NodeTitle { get { return "Countdown"; } }
        public override string GetInfo() { return "A countdown: the other objectives must be done before it runs out. Leave it unconnected."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("days", Num.S(days));
            node.AddValue("start", start.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.Read(node, "days", ref days);
            node.TryGetEnum<CountdownStart>("start", ref start, CountdownStart.ContractAccepted);
        }
    }

    public class TestCBMissionTimer : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Starts", canBePinned = false, Tooltip = "When the clock starts: when the contract is accepted, at the next launch, or when the 'Start objective' below is completed.", resetValue = "ContractAccepted")]
        public ClockStart start = ClockStart.ContractAccepted;

        [MEGUI_NodeSelect(guiName = "Start objective", Tooltip = "The clock starts when this objective is completed.")]
        public System.Guid startNode = System.Guid.Empty;

        [MEGUI_Dropdown(guiName = "Stops", canBePinned = false, Tooltip = "When the clock stops: when the contract is completed, or when the 'Stop objective' below is completed.", resetValue = "ContractCompleted")]
        public ClockEnd end = ClockEnd.ContractCompleted;

        [MEGUI_NodeSelect(guiName = "Stop objective", Tooltip = "The clock stops when this objective is completed.")]
        public System.Guid endNode = System.Guid.Empty;

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "startNode") return "Start objective: " + NodeLabels.Title(startNode);
            if (field != null && field.name == "endNode") return "Stop objective: " + NodeLabels.Title(endNode);
            return base.GetNodeBodyParameterString(field);
        }

        protected override string NodeTitle { get { return "Mission Clock"; } }
        public override string GetInfo() { return "Shows the elapsed mission time in the contract (always complete). Leave it unconnected."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("start", start.ToString());
            node.AddValue("startNode", startNode.ToString());
            node.AddValue("end", end.ToString());
            node.AddValue("endNode", endNode.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<ClockStart>("start", ref start, ClockStart.ContractAccepted);
            node.TryGetEnum<ClockEnd>("end", ref end, ClockEnd.ContractCompleted);
            startNode = Num.ReadGuid(node, "startNode");
            endNode = Num.ReadGuid(node, "endNode");
        }
    }

    /// <summary>
    /// Contract Configurator's CollectScience. The experiment, body and biome lists come from the running game, so
    /// experiments, planets and biomes added by mods are offered. The biome list follows the body picked.
    /// </summary>
    public class TestCBCollectScience : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Experiment", canBePinned = false, SetDropDownItems = "ExperimentItems", Tooltip = "Any experiment the game knows, including ones added by mods. Any = any science counts.", resetValue = "Any")]
        public string experiment = "";

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItemsWithAny", onDropDownValueChange = "OnBodyChanged", Tooltip = "Any, a body (planet packs included), or a body variable.", resetValue = "Any")]
        public string body = "";

        [MEGUI_Dropdown(guiName = "Biome", canBePinned = false, SetDropDownItems = "BiomeItems", onControlCreated = "OnBiomeControlCreated", Tooltip = "Any, a biome of the body picked above, or a biome variable. Pick the body first.", resetValue = "Any")]
        public string biome = "";

        [MEGUI_Dropdown(guiName = "Situation", canBePinned = false, resetValue = "Any")]
        public ScienceSituation situation = ScienceSituation.Any;

        [MEGUI_Dropdown(guiName = "Collected", canBePinned = false, Tooltip = "Anywhere, only on the surface (landed or splashed), or only in space (flying in the atmosphere doesn't count).", resetValue = "Any")]
        public ScienceWhere location = ScienceWhere.Any;

        [MEGUI_Dropdown(guiName = "Data must be", canBePinned = false, Tooltip = "CollectOnly: running the experiment is enough. Recover / Transmit / RecoverOrTransmit: the data must come home. Ideal: recovered, or transmitted if that gives the full science.", resetValue = "CollectOnly")]
        public ScienceData data = ScienceData.CollectOnly;

        private MEGUIParameterDropdownList biomeControl;
        private string biomeListBody;

        protected override string NodeTitle { get { return "Collect Science"; } }
        public override string GetInfo() { return "Collect science: an experiment, optionally on a body, in a biome or situation, and optionally brought home."; }

        public List<MEGUIDropDownItem> BodyItemsWithAny() { return BodyChoices.ItemsWithAny(); }

        public List<MEGUIDropDownItem> ExperimentItems()
        {
            var list = new List<MEGUIDropDownItem> { new MEGUIDropDownItem("Any", null, "Any") };
            var found = new List<KeyValuePair<string, string>>();
            try
            {
                var ids = ResearchAndDevelopment.GetExperimentIDs();
                if (ids != null)
                {
                    foreach (var id in ids)
                    {
                        if (string.IsNullOrEmpty(id)) continue;
                        var exp = ResearchAndDevelopment.GetExperiment(id);
                        string name = exp != null && !string.IsNullOrEmpty(exp.experimentTitle) ? exp.experimentTitle : id;
                        found.Add(new KeyValuePair<string, string>(id, name));
                    }
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[ContractBuilder] Couldn't list the science experiments: " + e.Message);
            }
            // A to Z, with Breaking Ground's surface features (ROCScience_...) after the other experiments, so they
            // don't crowd the list
            found.Sort((a, b) =>
            {
                int byGroup = IsSurfaceFeature(a.Key).CompareTo(IsSurfaceFeature(b.Key));
                return byGroup != 0 ? byGroup : string.Compare(a.Value, b.Value, System.StringComparison.OrdinalIgnoreCase);
            });
            bool current = string.IsNullOrEmpty(experiment);
            foreach (var kv in found)
            {
                list.Add(new MEGUIDropDownItem(kv.Key, kv.Key, kv.Value + " (" + kv.Key + ")"));
                if (kv.Key == experiment) current = true;
            }
            // An experiment from a mod that isn't installed now stays selectable, so the project isn't changed silently.
            if (!current) list.Add(new MEGUIDropDownItem(experiment, experiment, experiment + " (not installed)"));
            return list;
        }

        /// <summary>A Breaking Ground surface feature's experiment (scanned with the ROC arm), e.g. ROCScience_MunStone.</summary>
        private static bool IsSurfaceFeature(string id)
        {
            return id.StartsWith("ROCScience", System.StringComparison.OrdinalIgnoreCase);
        }

        public List<MEGUIDropDownItem> BiomeItems()
        {
            var list = new List<MEGUIDropDownItem> { new MEGUIDropDownItem("Any", null, "Any") };
            var seen = new HashSet<string>();
            string bodyName = body ?? "";
            biomeListBody = bodyName;
            if (bodyName.Length > 0 && !bodyName.StartsWith("@/"))
            {
                try
                {
                    var cb = FlightGlobals.GetBodyByName(bodyName);
                    if (cb != null && cb.BiomeMap != null && cb.BiomeMap.Attributes != null)
                    {
                        foreach (var attribute in cb.BiomeMap.Attributes)
                        {
                            if (attribute == null || string.IsNullOrEmpty(attribute.name) || !seen.Add(attribute.name)) continue;
                            string shown = string.IsNullOrEmpty(attribute.displayname) ? attribute.name : KSP.Localization.Localizer.Format(attribute.displayname);
                            list.Add(new MEGUIDropDownItem(attribute.name, attribute.name, shown));
                        }
                    }
                    // KSC buildings and other mini-biomes, when the game has loaded them
                    if (cb != null)
                    {
                        var mini = ResearchAndDevelopment.GetMiniBiomeTags(cb);
                        if (mini != null)
                        {
                            foreach (var tag in mini)
                            {
                                if (string.IsNullOrEmpty(tag) || !seen.Add(tag)) continue;
                                list.Add(new MEGUIDropDownItem(tag, tag, tag + " (KSC area)"));
                            }
                        }
                    }
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogWarning("[ContractBuilder] Couldn't list the biomes of " + bodyName + ": " + e.Message);
                }
            }
            foreach (var item in EditorVariables.Items(VariableType.Biome, false))
            {
                list.Add(item);
                seen.Add(item.key);
            }
            // Keep a biome that isn't in the list (a mod no longer installed, or a body changed in an old project).
            if (!string.IsNullOrEmpty(biome) && !seen.Contains(biome)) list.Add(new MEGUIDropDownItem(biome, biome, biome + " (not found)"));
            return list;
        }

        /// <summary>Remembers the biome dropdown, so a new body can refresh its list.</summary>
        public void OnBiomeControlCreated(MEGUIParameter control)
        {
            biomeControl = control as MEGUIParameterDropdownList;
        }

        /// <summary>A new body: its biomes replace the list, and a fixed biome is cleared (it belonged to the old body).</summary>
        public void OnBodyChanged(MEGUIParameterDropdownList sender, int index)
        {
            if ((body ?? "") == biomeListBody) return;   // same body picked again: keep the biome
            if (!string.IsNullOrEmpty(biome) && !biome.StartsWith("@/")) biome = "";
            if (biomeControl != null) biomeControl.RebuildDropDown();
        }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("experiment", experiment ?? "");
            node.AddValue("body", body ?? "");
            node.AddValue("biome", biome ?? "");
            node.AddValue("situation", situation.ToString());
            node.AddValue("location", location.ToString());
            node.AddValue("data", data.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "experiment", ref experiment);
            Num.ReadText(node, "body", ref body);
            Num.ReadText(node, "biome", ref biome);
            // "Any" is stored as empty (the dropdown's Any item has no value); accept the word too.
            if (experiment == "Any") experiment = "";
            if (body == "Any") body = "";
            if (biome == "Any") biome = "";
            node.TryGetEnum<ScienceSituation>("situation", ref situation, ScienceSituation.Any);
            node.TryGetEnum<ScienceWhere>("location", ref location, ScienceWhere.Any);
            node.TryGetEnum<ScienceData>("data", ref data, ScienceData.CollectOnly);
        }
    }

    /// <summary>
    /// Contract Configurator's ReachState with every condition optional (blank = no limit): body, situation,
    /// altitude, speed, rate of climb, acceleration and delta-v, all checked at the same moment.
    /// </summary>
    public class TestCBFlightConditions : ContractVesselObjective
    {
        public List<MEGUIDropDownItem> BodyItemsWithAny() { return BodyChoices.ItemsWithAny(); }

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItemsWithAny", resetValue = "Any")]
        public string body = "";

        [MEGUI_Dropdown(guiName = "Situation", canBePinned = false, resetValue = "Any")]
        public FlightSituation situation = FlightSituation.Any;

        [MEGUI_InputField(guiName = "Min altitude (m)", Tooltip = "Blank = no limit. Can be negative (below sea level).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string minAltitude = "";
        [MEGUI_InputField(guiName = "Max altitude (m)", Tooltip = "Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string maxAltitude = "";
        [MEGUI_Dropdown(guiName = "Altitude measured from", canBePinned = false, Tooltip = "Sea level, or the ground below the vessel (terrain altitude can't be negative).", resetValue = "SeaLevel")]
        public AltitudeReference altitudeFrom = AltitudeReference.SeaLevel;

        [MEGUI_InputField(guiName = "Min speed (m/s)", Tooltip = "Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string minSpeed = "";
        [MEGUI_InputField(guiName = "Max speed (m/s)", Tooltip = "Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string maxSpeed = "";
        [MEGUI_Dropdown(guiName = "Speed relative to", canBePinned = false, Tooltip = "Surface speed, orbital speed, or Automatic: surface speed while landed, splashed or flying, orbital speed otherwise.", resetValue = "Surface")]
        public SpeedReference speedMode = SpeedReference.Surface;

        [MEGUI_InputField(guiName = "Min rate of climb (m/s)", Tooltip = "Vertical speed. Blank = no limit. Negative = descending, e.g. -5 means descending no faster than 5 m/s.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string minRateOfClimb = "";
        [MEGUI_InputField(guiName = "Max rate of climb (m/s)", Tooltip = "Vertical speed. Blank = no limit. Negative = must be descending.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string maxRateOfClimb = "";

        [MEGUI_InputField(guiName = "Min acceleration (g)", Tooltip = "G-force on the vessel. Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string minAcceleration = "";
        [MEGUI_InputField(guiName = "Max acceleration (g)", Tooltip = "G-force on the vessel. Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string maxAcceleration = "";

        [MEGUI_InputField(guiName = "Min delta-v (m/s)", Tooltip = "The vessel's remaining delta-v. Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string minDeltaV = "";
        [MEGUI_InputField(guiName = "Max delta-v (m/s)", Tooltip = "Blank = no limit.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string maxDeltaV = "";
        [MEGUI_Dropdown(guiName = "Delta-v measured", canBePinned = false, Tooltip = "Actual: at the vessel's current atmospheric pressure. Vacuum: as if in space.", resetValue = "Actual")]
        public DeltaVReference deltaVMode = DeltaVReference.Actual;

        [MEGUI_Checkbox(guiName = "Fail the contract if not met", Tooltip = "Makes this a rule for the whole contract: the contract fails as soon as the conditions aren't met, from the moment it's accepted. Only for a Flight Conditions node with no arrows, e.g. 'never go faster than 300 m/s'.", resetValue = "false")]
        public bool failWhenUnmet = false;

        private static readonly string[] TextKeys =
        {
            "minAltitude", "maxAltitude", "minSpeed", "maxSpeed", "minRateOfClimb", "maxRateOfClimb",
            "minAcceleration", "maxAcceleration", "minDeltaV", "maxDeltaV",
        };

        private string[] TextValues()
        {
            return new[] { minAltitude, maxAltitude, minSpeed, maxSpeed, minRateOfClimb, maxRateOfClimb,
                           minAcceleration, maxAcceleration, minDeltaV, maxDeltaV };
        }

        protected override string NodeTitle { get { return "Flight Conditions"; } }
        public override string GetInfo() { return "The vessel meets every condition set here at the same moment. Blank fields are ignored."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("situation", situation.ToString());
            node.AddValue("altitudeFrom", altitudeFrom.ToString());
            node.AddValue("speedMode", speedMode.ToString());
            node.AddValue("deltaVMode", deltaVMode.ToString());
            node.AddValue("failWhenUnmet", failWhenUnmet);
            var values = TextValues();
            for (int i = 0; i < TextKeys.Length; i++) node.AddValue(TextKeys[i], (values[i] ?? "").Trim());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<FlightSituation>("situation", ref situation, FlightSituation.Any);
            node.TryGetEnum<AltitudeReference>("altitudeFrom", ref altitudeFrom, AltitudeReference.SeaLevel);
            node.TryGetEnum<SpeedReference>("speedMode", ref speedMode, SpeedReference.Surface);
            node.TryGetEnum<DeltaVReference>("deltaVMode", ref deltaVMode, DeltaVReference.Actual);
            node.TryGetValue("failWhenUnmet", ref failWhenUnmet);
            Num.ReadText(node, "minAltitude", ref minAltitude); Num.ReadText(node, "maxAltitude", ref maxAltitude);
            Num.ReadText(node, "minSpeed", ref minSpeed); Num.ReadText(node, "maxSpeed", ref maxSpeed);
            Num.ReadText(node, "minRateOfClimb", ref minRateOfClimb); Num.ReadText(node, "maxRateOfClimb", ref maxRateOfClimb);
            Num.ReadText(node, "minAcceleration", ref minAcceleration); Num.ReadText(node, "maxAcceleration", ref maxAcceleration);
            Num.ReadText(node, "minDeltaV", ref minDeltaV); Num.ReadText(node, "maxDeltaV", ref maxDeltaV);
        }
    }

    /// <summary>Orbit with every element optional (0 = any). Nothing set = simply "in orbit around the body".</summary>
    public class TestCBReachOrbit : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Situation", canBePinned = false, resetValue = "Orbiting")]
        public OrbitSituation situation = OrbitSituation.Orbiting;

        [MEGUI_InputField(guiName = "Min apoapsis (m, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minApA = 0;
        [MEGUI_InputField(guiName = "Max apoapsis (m, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxApA = 0;
        [MEGUI_InputField(guiName = "Min periapsis (m, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minPeA = 0;
        [MEGUI_InputField(guiName = "Max periapsis (m, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxPeA = 0;
        [MEGUI_InputField(guiName = "Min altitude (m, 0 = any)", Tooltip = "The vessel's current altitude.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minAltitude = 0;
        [MEGUI_InputField(guiName = "Max altitude (m, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxAltitude = 0;
        [MEGUI_InputField(guiName = "Min inclination (°, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minInclination = 0;
        [MEGUI_InputField(guiName = "Max inclination (°, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxInclination = 0;
        [MEGUI_InputField(guiName = "Min eccentricity (0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minEccentricity = 0;
        [MEGUI_InputField(guiName = "Max eccentricity (0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxEccentricity = 0;
        [MEGUI_InputField(guiName = "Min arg. of periapsis (°, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minArgumentOfPeriapsis = 0;
        [MEGUI_InputField(guiName = "Max arg. of periapsis (°, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxArgumentOfPeriapsis = 0;
        [MEGUI_InputField(guiName = "Min period (minutes, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minPeriodMinutes = 0;
        [MEGUI_InputField(guiName = "Max period (minutes, 0 = any)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxPeriodMinutes = 0;

        private static readonly string[] Keys =
        {
            "minApA", "maxApA", "minPeA", "maxPeA", "minAltitude", "maxAltitude", "minInclination", "maxInclination",
            "minEccentricity", "maxEccentricity", "minArgumentOfPeriapsis", "maxArgumentOfPeriapsis", "minPeriodMinutes", "maxPeriodMinutes",
        };

        private float[] Values()
        {
            return new[] { minApA, maxApA, minPeA, maxPeA, minAltitude, maxAltitude, minInclination, maxInclination,
                           minEccentricity, maxEccentricity, minArgumentOfPeriapsis, maxArgumentOfPeriapsis, minPeriodMinutes, maxPeriodMinutes };
        }

        protected override string NodeTitle { get { return "Reach Orbit"; } }
        public override string GetInfo() { return "The vessel is in orbit around a body. Every orbital element is optional (0 = any)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("situation", situation.ToString());
            var values = Values();
            for (int i = 0; i < Keys.Length; i++) node.AddValue(Keys[i], Num.S(values[i]));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<OrbitSituation>("situation", ref situation, OrbitSituation.Orbiting);
            Num.Read(node, "minApA", ref minApA); Num.Read(node, "maxApA", ref maxApA);
            Num.Read(node, "minPeA", ref minPeA); Num.Read(node, "maxPeA", ref maxPeA);
            Num.Read(node, "minAltitude", ref minAltitude); Num.Read(node, "maxAltitude", ref maxAltitude);
            Num.Read(node, "minInclination", ref minInclination); Num.Read(node, "maxInclination", ref maxInclination);
            Num.Read(node, "minEccentricity", ref minEccentricity); Num.Read(node, "maxEccentricity", ref maxEccentricity);
            Num.Read(node, "minArgumentOfPeriapsis", ref minArgumentOfPeriapsis); Num.Read(node, "maxArgumentOfPeriapsis", ref maxArgumentOfPeriapsis);
            Num.Read(node, "minPeriodMinutes", ref minPeriodMinutes); Num.Read(node, "maxPeriodMinutes", ref maxPeriodMinutes);
        }
    }

    /// <summary>Contract Configurator's PartTest: the player runs "Run Test" on a part of the vessel.</summary>
    public class TestCBPartTest : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Part name", Tooltip = "The part to test, e.g. solidBooster.sm.v2", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string part = "";

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_TextArea(guiName = "Test conditions (shown to the player)", Tooltip = "e.g. 'Test while landed at the launch pad'. Combine with other objectives for the actual conditions.", resetValue = "")]
        public string notes = "";

        protected override string NodeTitle { get { return "Part Test"; } }
        public override string GetInfo() { return "The player runs a part's 'Run Test' action, like stock part test contracts."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("part", part ?? "");
            node.AddValue("body", body ?? "");
            node.AddValue("notes", notes ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "part", ref part);
            Num.ReadText(node, "body", ref body);
            Num.ReadText(node, "notes", ref notes);
        }
    }
}
