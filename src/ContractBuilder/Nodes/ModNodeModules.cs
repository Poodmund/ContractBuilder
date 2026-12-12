using ContractBuilder.Core;
using Expansions.Missions;
using Expansions.Missions.Editor;
using Expansions.Missions.Tests;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Nodes for Contract Configurator features that need another mod (SCANsat, RemoteTech).
    // [RequiresMod] keeps them out of the sidebar when that mod isn't installed; projects that
    // already use them still open. Exported contracts that use them get CONTRACT_TYPE:NEEDS[...],
    // so games without the mod skip them quietly.
    //
    // Value keys are read by MissionConverter.MapTest (objectives) and ContractNodes.BuildRequirement.
    // =====================================================================================

    /// <summary>SCANsat scan types (SCANsat's own names, as Contract Configurator expects them).</summary>
    public enum ScanType
    {
        AltimetryLoRes, AltimetryHiRes, Biome, Anomaly, AnomalyDetail,
        VisualLoRes, VisualHiRes, ResourceLoRes, ResourceHiRes,
    }

    public enum RTAntennaKind { Any, Dish, Omni }
    public enum RTReach { Anything, ActiveVessel, CelestialBody }

    // ---------------------------------------------------------------- SCANsat

    [RequiresMod(ModDependencies.SCANsat)]
    public class TestCBSCANsatCoverage : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        [MEGUI_Dropdown(guiName = "Scan type", canBePinned = false, resetValue = "AltimetryLoRes")]
        public ScanType scanType = ScanType.AltimetryLoRes;

        [MEGUI_InputField(guiName = "Coverage (%)", Tooltip = "How much of the body must be scanned (above 0, up to 100).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "80")]
        public float coverage = 80;

        protected override string NodeTitle { get { return "SCANsat: Scan Coverage"; } }
        public override string GetInfo() { return "A body is scanned with SCANsat to a given coverage (any vessel's scans count)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); node.AddValue("scanType", scanType.ToString()); node.AddValue("coverage", Num.S(coverage)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "body", ref body); node.TryGetEnum<ScanType>("scanType", ref scanType, ScanType.AltimetryLoRes); Num.Read(node, "coverage", ref coverage); }
    }

    [RequiresMod(ModDependencies.SCANsat)]
    public class ActionRequireSCANsatCoverage : RequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        [MEGUI_Dropdown(guiName = "Scan type", canBePinned = false, resetValue = "AltimetryLoRes")]
        public ScanType scanType = ScanType.AltimetryLoRes;

        [MEGUI_InputField(guiName = "Minimum coverage (%)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minCoverage = 0;

        [MEGUI_InputField(guiName = "Maximum coverage (%)", Tooltip = "e.g. 0 to 50: only offer the contract while less than half the body is scanned.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "100")]
        public float maxCoverage = 100;

        public override void Awake() { base.Awake(); title = "Requires: SCANsat Coverage"; }
        public override string GetInfo() { return "Only offer this contract while a body's SCANsat coverage is within a range. Contract Configurator only checks this when offering the contract."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); node.AddValue("scanType", scanType.ToString()); Write(node, "minCoverage", minCoverage); Write(node, "maxCoverage", maxCoverage); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "body", ref body); node.TryGetEnum<ScanType>("scanType", ref scanType, ScanType.AltimetryLoRes); Read(node, "minCoverage", ref minCoverage); Read(node, "maxCoverage", ref maxCoverage); }
    }

    [RequiresMod(ModDependencies.SCANsat)]
    public class ActionRequireSCANsatLocation : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        [MEGUI_Dropdown(guiName = "Scan type", canBePinned = false, resetValue = "Anomaly")]
        public ScanType scanType = ScanType.Anomaly;

        [MEGUI_InputField(guiName = "Latitude", Tooltip = "-90 to 90", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float latitude = 0;

        [MEGUI_InputField(guiName = "Longitude", Tooltip = "-180 to 180", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float longitude = 0;

        public override void Awake() { base.Awake(); title = "Requires: SCANsat Location Scanned"; }
        public override string GetInfo() { return "Only offer this contract once a spot on a body has been scanned with SCANsat (e.g. an anomaly)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); node.AddValue("scanType", scanType.ToString()); Write(node, "latitude", latitude); Write(node, "longitude", longitude); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "body", ref body); node.TryGetEnum<ScanType>("scanType", ref scanType, ScanType.Anomaly); Read(node, "latitude", ref latitude); Read(node, "longitude", ref longitude); }
    }

    // ---------------------------------------------------------------- RemoteTech

    [RequiresMod(ModDependencies.RemoteTech)]
    public class TestCBRTHasAntenna : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Antenna type", canBePinned = false, resetValue = "Any")]
        public RTAntennaKind antennaType = RTAntennaKind.Any;

        [MEGUI_InputField(guiName = "At least this many", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "At most this many (0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        [MEGUI_InputField(guiName = "Minimum range (km)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minRangeKm = 0;

        [MEGUI_InputField(guiName = "Maximum range (km, 0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxRangeKm = 0;

        [MEGUI_Dropdown(guiName = "Range must reach", canBePinned = false, Tooltip = "Anything: no target check. Active vessel: the antennas can reach the active vessel. Celestial body: they can reach the body below.", resetValue = "Anything")]
        public RTReach mustReach = RTReach.Anything;

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, Tooltip = "The body the antennas' range must reach.", SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        protected override string NodeTitle { get { return "RemoteTech: Has Antenna"; } }
        public override string GetInfo() { return "The vessel has RemoteTech antennas of a type, count and range."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("antennaType", antennaType.ToString());
            node.AddValue("minCount", Num.S(minCount));
            node.AddValue("maxCount", Num.S(maxCount));
            node.AddValue("minRangeKm", Num.S(minRangeKm));
            node.AddValue("maxRangeKm", Num.S(maxRangeKm));
            node.AddValue("mustReach", mustReach.ToString());
            node.AddValue("body", body ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<RTAntennaKind>("antennaType", ref antennaType, RTAntennaKind.Any);
            Num.Read(node, "minCount", ref minCount);
            Num.Read(node, "maxCount", ref maxCount);
            Num.Read(node, "minRangeKm", ref minRangeKm);
            Num.Read(node, "maxRangeKm", ref maxRangeKm);
            node.TryGetEnum<RTReach>("mustReach", ref mustReach, RTReach.Anything);
            Num.ReadText(node, "body", ref body);
        }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class TestCBRTKSCConnection : ContractVesselObjective
    {
        [MEGUI_Checkbox(guiName = "Connected", Tooltip = "On: the vessel must have a connection to the KSC. Off: it must NOT have one.", resetValue = "true")]
        public bool connected = true;

        protected override string NodeTitle { get { return "RemoteTech: KSC Connection"; } }
        public override string GetInfo() { return "The vessel has (or doesn't have) a RemoteTech connection to the KSC."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("connected", connected); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("connected", ref connected); }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class TestCBRTSignalDelay : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Minimum delay (seconds)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minDelay = 0;

        [MEGUI_InputField(guiName = "Maximum delay (seconds, 0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxDelay = 0;

        protected override string NodeTitle { get { return "RemoteTech: Signal Delay"; } }
        public override string GetInfo() { return "The vessel's signal delay to the KSC is within a range."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("minDelay", Num.S(minDelay)); node.AddValue("maxDelay", Num.S(maxDelay)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "minDelay", ref minDelay); Num.Read(node, "maxDelay", ref maxDelay); }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class TestCBRTVesselConnection : ContractVesselObjective
    {
        [MEGUI_VesselSelect(guiName = "Connected to", resetValue = "0")]
        public uint otherVesselID;

        [MEGUI_Checkbox(guiName = "Connected", Tooltip = "On: the vessels must have a connection. Off: they must NOT have one.", resetValue = "true")]
        public bool connected = true;

        protected override string NodeTitle { get { return "RemoteTech: Connected to Vessel"; } }
        public override string GetInfo() { return "The vessel has (or doesn't have) a RemoteTech connection to another vessel."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("otherVesselID", otherVesselID); node.AddValue("connected", connected); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("otherVesselID", ref otherVesselID); node.TryGetValue("connected", ref connected); }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class TestCBRTCoverage : ContractObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_InputField(guiName = "Coverage (%)", Tooltip = "How much of the body the RemoteTech network must cover (above 0, up to 100).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "100")]
        public float coverage = 100;

        protected override string NodeTitle { get { return "RemoteTech: Network Coverage"; } }
        public override string GetInfo() { return "The RemoteTech network covers a body to a given percentage."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); node.AddValue("coverage", Num.S(coverage)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "body", ref body); Num.Read(node, "coverage", ref coverage); }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class ActionRequireRTCoverage : RequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_InputField(guiName = "Minimum coverage (%)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minCoverage = 0;

        [MEGUI_InputField(guiName = "Maximum coverage (%)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "100")]
        public float maxCoverage = 100;

        public override void Awake() { base.Awake(); title = "Requires: RemoteTech Coverage"; }
        public override string GetInfo() { return "Only offer this contract while the RemoteTech network's coverage of a body is within a range."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); Write(node, "minCoverage", minCoverage); Write(node, "maxCoverage", maxCoverage); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "body", ref body); Read(node, "minCoverage", ref minCoverage); Read(node, "maxCoverage", ref maxCoverage); }
    }

    [RequiresMod(ModDependencies.RemoteTech)]
    public class ActionRequireRTActiveRange : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        [MEGUI_InputField(guiName = "Range (km)", Tooltip = "The network's active antennas must reach further than this at the body.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
        public float rangeKm = 1000;

        public override void Awake() { base.Awake(); title = "Requires: RemoteTech Active Range"; }
        public override string GetInfo() { return "Only offer this contract once the RemoteTech network's active antenna range at a body is above a value."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); Write(node, "rangeKm", rangeKm); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "body", ref body); Read(node, "rangeKm", ref rangeKm); }
    }

    // ---------------------------------------------------------------- Kerbalism
    // Kerbalism has no Contract Configurator parameters of its own; these are exported with stock CC parameters
    // (resources, part modules, orbits, crew) using Kerbalism's numbers, and the contract gets NEEDS[Kerbalism].

    /// <summary>Kerbalism part modules (their class names, which Contract Configurator's PartValidation checks for).</summary>
    public enum KerbalismFacility
    {
        Greenhouse, Laboratory, Sickbay, Habitat, GravityRing, Harvester, PassiveShield, Emitter, HardDrive,
        Experiment, ProcessController,
    }

    public enum KerbalismZone { KerbinInnerBelt, KerbinOuterBelt, Heliopause }

    public enum KerbalismStaySituation { Orbiting, Landed, Anywhere }

    [RequiresMod(ModDependencies.Kerbalism)]
    public class TestCBKerbalismSupplies : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Crew", Tooltip = "How many kerbals the supplies are for.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int crew = 1;

        [MEGUI_InputField(guiName = "Days", Tooltip = "How long the supplies must last (game days).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "30")]
        public float days = 30;

        [MEGUI_Checkbox(guiName = "Food", resetValue = "true")]
        public bool Food = true;

        [MEGUI_Checkbox(guiName = "Water", resetValue = "true")]
        public bool Water = true;

        [MEGUI_Checkbox(guiName = "Oxygen", resetValue = "true")]
        public bool Oxygen = true;

        protected override string NodeTitle { get { return "Kerbalism: Supplies"; } }
        public override string GetInfo() { return "The vessel carries enough Food, Water and Oxygen for a crew for a number of days."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("crew", Num.S(crew));
            node.AddValue("days", Num.S(days));
            node.AddValue("Food", Food);
            node.AddValue("Water", Water);
            node.AddValue("Oxygen", Oxygen);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.Read(node, "crew", ref crew);
            Num.Read(node, "days", ref days);
            node.TryGetValue("Food", ref Food);
            node.TryGetValue("Water", ref Water);
            node.TryGetValue("Oxygen", ref Oxygen);
        }
    }

    [RequiresMod(ModDependencies.Kerbalism)]
    public class TestCBKerbalismFacility : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Facility", canBePinned = false, Tooltip = "Kerbalism part module: Greenhouse, Laboratory (sample analysis), Sickbay, Habitat, GravityRing, Harvester, PassiveShield / Emitter (radiation shields), HardDrive, Experiment, ProcessController (life support processes).", resetValue = "Greenhouse")]
        public KerbalismFacility facility = KerbalismFacility.Greenhouse;

        [MEGUI_InputField(guiName = "At least this many", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        protected override string NodeTitle { get { return "Kerbalism: Has Facility"; } }
        public override string GetInfo() { return "The vessel has parts with a Kerbalism facility, e.g. a greenhouse or laboratory."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("facility", facility.ToString());
            node.AddValue("minCount", Num.S(minCount));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<KerbalismFacility>("facility", ref facility, KerbalismFacility.Greenhouse);
            Num.Read(node, "minCount", ref minCount);
        }
    }

    [RequiresMod(ModDependencies.Kerbalism)]
    public class TestCBKerbalismRadiation : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Zone", canBePinned = false, Tooltip = "Kerbin's inner or outer radiation belt (an orbit that stays inside it), or beyond the Sun's heliopause.", resetValue = "KerbinInnerBelt")]
        public KerbalismZone zone = KerbalismZone.KerbinInnerBelt;

        protected override string NodeTitle { get { return "Kerbalism: Radiation Zone"; } }
        public override string GetInfo() { return "The vessel is inside one of Kerbalism's radiation zones."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("zone", zone.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<KerbalismZone>("zone", ref zone, KerbalismZone.KerbinInnerBelt); }
    }

    [RequiresMod(ModDependencies.Kerbalism)]
    public class TestCBKerbalismCrewedStay : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Situation", canBePinned = false, resetValue = "Orbiting")]
        public KerbalismStaySituation situation = KerbalismStaySituation.Orbiting;

        [MEGUI_InputField(guiName = "Crew (at least)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCrew = 1;

        [MEGUI_InputField(guiName = "Days", Tooltip = "How long the crew must stay without a break (game days).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "30")]
        public float days = 30;

        protected override string NodeTitle { get { return "Kerbalism: Crewed Stay"; } }
        public override string GetInfo() { return "A crew stays in orbit of (or landed on) a body for a number of days."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("situation", situation.ToString());
            node.AddValue("minCrew", Num.S(minCrew));
            node.AddValue("days", Num.S(days));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<KerbalismStaySituation>("situation", ref situation, KerbalismStaySituation.Orbiting);
            Num.Read(node, "minCrew", ref minCrew);
            Num.Read(node, "days", ref days);
        }
    }
}
