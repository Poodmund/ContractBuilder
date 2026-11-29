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
    public enum VesselKindChoice { Ship, Station, Base, Lander, Probe, Relay, Rover, Plane }
    public enum CountdownStart { ContractAccepted, NextLaunch }
    public enum OrbitSituation { Orbiting, SubOrbital, Escaping }

    internal static class Num
    {
        public static string S(double v) { return v.ToString("R", CultureInfo.InvariantCulture); }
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

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("targetVesselID", targetVesselID); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("targetVesselID", ref targetVesselID); }
    }

    public class TestCBCountdown : ContractObjective
    {
        [MEGUI_InputField(guiName = "Time limit (days)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10")]
        public float days = 10;

        [MEGUI_Dropdown(guiName = "Starts", canBePinned = false, resetValue = "ContractAccepted")]
        public CountdownStart start = CountdownStart.ContractAccepted;

        [MEGUI_Checkbox(guiName = "Running out fails the contract", Tooltip = "Off: only this objective fails.", resetValue = "true")]
        public bool failContract = true;

        protected override string NodeTitle { get { return "Countdown"; } }
        public override string GetInfo() { return "A countdown: the other objectives must be done before it runs out. Leave it unconnected."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("days", Num.S(days));
            node.AddValue("start", start.ToString());
            node.AddValue("failContract", failContract);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.Read(node, "days", ref days);
            node.TryGetEnum<CountdownStart>("start", ref start, CountdownStart.ContractAccepted);
            node.TryGetValue("failContract", ref failContract);
        }
    }

    public class TestCBMissionTimer : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Starts", canBePinned = false, resetValue = "ContractAccepted")]
        public CountdownStart start = CountdownStart.ContractAccepted;

        protected override string NodeTitle { get { return "Mission Clock"; } }
        public override string GetInfo() { return "Shows the elapsed mission time in the contract (always complete). Leave it unconnected."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("start", start.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<CountdownStart>("start", ref start, CountdownStart.ContractAccepted); }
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
