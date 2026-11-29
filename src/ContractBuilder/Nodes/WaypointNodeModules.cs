using System.Collections.Generic;
using Expansions.Missions;
using Expansions.Missions.Editor;
using Expansions.Missions.Tests;
using UnityEngine;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Waypoint objectives, exported as Contract Configurator WaypointGenerator waypoints plus a
    // VisitWaypoint parameter (so the contract needs only Contract Configurator). Fixed spots use the
    // stock Go To and Fly Through nodes, whose map picker is better than anything we could add here.
    // =====================================================================================

    public enum LocationChoice { KnownPlace, NearKnownPlace, RandomOnBody }
    public enum WaypointAltitude { Ground, Altitude, RandomAltitude }
    public enum WaypointIcon { marker, custom, report, thermometer, pressure, seismic, gravity, sample, eva, balloon, dish, vessel, runway, launchsite, ksc, @default }

    /// <summary>
    /// Named places on each body (the game's PQS cities: the KSC, Island Airfield, anomalies...), for the
    /// "Known place" dropdown. The value stored is "Body|PQSCity".
    /// </summary>
    internal static class PlaceChoices
    {
        private static List<MEGUIDropDownItem> cached;

        public static List<MEGUIDropDownItem> Items()
        {
            if (cached != null && cached.Count > 0) return new List<MEGUIDropDownItem>(cached);
            var list = new List<MEGUIDropDownItem>();
            var seen = new HashSet<string>();
            if (FlightGlobals.Bodies != null)
            {
                foreach (var body in FlightGlobals.Bodies)
                {
                    if (body == null) continue;
                    PQSCity[] cities;
                    try { cities = body.GetComponentsInChildren<PQSCity>(true); }
                    catch (System.Exception) { continue; }
                    foreach (var city in cities)
                    {
                        if (city == null || string.IsNullOrEmpty(city.name)) continue;
                        string value = body.name + "|" + city.name;
                        if (!seen.Add(value)) continue;
                        list.Add(new MEGUIDropDownItem(value, value, body.name + ": " + city.name));
                    }
                }
            }
            if (list.Count == 0)
            {
                // Before the bodies are available: the two everyone needs
                list.Add(new MEGUIDropDownItem("Kerbin|KSC", "Kerbin|KSC", "Kerbin: KSC"));
                list.Add(new MEGUIDropDownItem("Kerbin|IslandAirfield", "Kerbin|IslandAirfield", "Kerbin: IslandAirfield"));
            }
            else
            {
                cached = list;
            }
            return new List<MEGUIDropDownItem>(list);
        }
    }

    /// <summary>
    /// Go to a named place, a random spot near one, or a random spot on a body. Contract Configurator picks
    /// random spots when the contract is offered and shows them as waypoints.
    /// </summary>
    public class TestCBVisitLocation : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Location", canBePinned = false, Tooltip = "Known place: a named site (the KSC, Island Airfield, an anomaly...). Near a known place: a random spot within a distance of it. Random on a body: anywhere on it.", resetValue = "KnownPlace")]
        public LocationChoice location = LocationChoice.KnownPlace;

        [MEGUI_Dropdown(guiName = "Known place", canBePinned = false, SetDropDownItems = "PlaceItems", resetValue = "Kerbin|KSC")]
        public string place = "Kerbin|KSC";

        [MEGUI_Dropdown(guiName = "Celestial body (for Random on a body)", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_InputField(guiName = "Min. distance from the place (km)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minDistanceKm = 0;

        [MEGUI_InputField(guiName = "Max. distance from the place (km)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10")]
        public float maxDistanceKm = 10;

        [MEGUI_Dropdown(guiName = "Altitude", canBePinned = false, Tooltip = "On the ground, at a height above the terrain, or a random height (within the atmosphere, if there is one).", resetValue = "Ground")]
        public WaypointAltitude altitudeMode = WaypointAltitude.Ground;

        [MEGUI_InputField(guiName = "Height above the terrain (m)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
        public float altitude = 1000;

        [MEGUI_Checkbox(guiName = "Allow spots on water", resetValue = "true")]
        public bool waterAllowed = true;

        [MEGUI_Checkbox(guiName = "Near the equator", Tooltip = "Random on a body only: keep the spot near the equator.", resetValue = "false")]
        public bool nearEquator = false;

        [MEGUI_Checkbox(guiName = "Must be landed there", resetValue = "false")]
        public bool mustBeLanded = false;

        [MEGUI_InputField(guiName = "How close (m, 0 = automatic)", Tooltip = "Automatic: 500 m on the ground, more for high waypoints.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float distance = 0;

        [MEGUI_InputField(guiName = "Waypoint name (optional)", Tooltip = "Empty: Contract Configurator makes one up.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string waypointName = "";

        [MEGUI_Dropdown(guiName = "Map icon", canBePinned = false, resetValue = "marker")]
        public WaypointIcon icon = WaypointIcon.marker;

        public List<MEGUIDropDownItem> PlaceItems() { return PlaceChoices.Items(); }

        protected override string NodeTitle { get { return "Visit Location"; } }
        public override string GetInfo() { return "The vessel reaches a named place, or a random spot on a body, marked with a waypoint."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("location", location.ToString());
            node.AddValue("place", place ?? "");
            node.AddValue("body", body ?? "");
            node.AddValue("minDistanceKm", Num.S(minDistanceKm));
            node.AddValue("maxDistanceKm", Num.S(maxDistanceKm));
            node.AddValue("altitudeMode", altitudeMode.ToString());
            node.AddValue("altitude", Num.S(altitude));
            node.AddValue("waterAllowed", waterAllowed);
            node.AddValue("nearEquator", nearEquator);
            node.AddValue("mustBeLanded", mustBeLanded);
            node.AddValue("distance", Num.S(distance));
            node.AddValue("waypointName", waypointName ?? "");
            node.AddValue("icon", icon.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<LocationChoice>("location", ref location, LocationChoice.KnownPlace);
            Num.ReadText(node, "place", ref place);
            Num.ReadText(node, "body", ref body);
            Num.Read(node, "minDistanceKm", ref minDistanceKm);
            Num.Read(node, "maxDistanceKm", ref maxDistanceKm);
            node.TryGetEnum<WaypointAltitude>("altitudeMode", ref altitudeMode, WaypointAltitude.Ground);
            Num.Read(node, "altitude", ref altitude);
            node.TryGetValue("waterAllowed", ref waterAllowed);
            node.TryGetValue("nearEquator", ref nearEquator);
            node.TryGetValue("mustBeLanded", ref mustBeLanded);
            Num.Read(node, "distance", ref distance);
            Num.ReadText(node, "waypointName", ref waypointName);
            node.TryGetEnum<WaypointIcon>("icon", ref icon, WaypointIcon.marker);
        }
    }

    public enum OrbitSize { Period, Altitude }

    /// <summary>
    /// A position in a circular orbit, e.g. one of three evenly spaced relay satellites. Exported as an Orbit check plus a
    /// small unowned marker spawned at that spot of the orbit, which the vessel must be near (Rendezvous); the marker is
    /// removed when the contract ends. Slots in the same orbit keep their spacing, since they share the same period.
    /// </summary>
    public class TestCBOrbitSlot : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Orbit size set by", canBePinned = false, Tooltip = "Period: the orbit's height is worked out from the orbital period. Altitude: set the height directly.", resetValue = "Period")]
        public OrbitSize sizeBy = OrbitSize.Period;

        [MEGUI_InputField(guiName = "Orbital period (minutes)", Tooltip = "Used when the size is set by period, e.g. 180 for a 3-hour orbit.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "180")]
        public float periodMinutes = 180;

        [MEGUI_InputField(guiName = "Altitude (km)", Tooltip = "Used when the size is set by altitude.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
        public float altitudeKm = 1000;

        [MEGUI_InputField(guiName = "Altitude tolerance (± km)", Tooltip = "How far periapsis and apoapsis may be from the target altitude. Also sets the allowed period range.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "25")]
        public float altitudeToleranceKm = 25;

        [MEGUI_InputField(guiName = "Inclination (°)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float inclination = 0;

        [MEGUI_InputField(guiName = "Inclination tolerance (± °)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1")]
        public float inclinationTolerance = 1;

        [MEGUI_InputField(guiName = "Longitude of ascending node (°)", Tooltip = "Only matters for inclined orbits.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float ascendingNode = 0;

        [MEGUI_InputField(guiName = "Position in orbit (°)", Tooltip = "Where in the orbit the slot is. Space slots evenly by giving them positions 360/N apart, e.g. 0, 120 and 240 for three satellites.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float phase = 0;

        [MEGUI_InputField(guiName = "Position tolerance (± °)", Tooltip = "How far ahead of or behind the slot still counts.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "5")]
        public float phaseTolerance = 5;

        [MEGUI_InputField(guiName = "Slot marker name", Tooltip = "The marker vessel the player can target in the map view. Each slot needs its own name.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Orbit Slot A")]
        public string slotName = "Orbit Slot A";

        protected override string NodeTitle { get { return "Orbit Slot"; } }
        public override string GetInfo() { return "The vessel is in a circular orbit at a given position in it (e.g. evenly spaced satellites)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("sizeBy", sizeBy.ToString());
            node.AddValue("periodMinutes", Num.S(periodMinutes));
            node.AddValue("altitudeKm", Num.S(altitudeKm));
            node.AddValue("altitudeToleranceKm", Num.S(altitudeToleranceKm));
            node.AddValue("inclination", Num.S(inclination));
            node.AddValue("inclinationTolerance", Num.S(inclinationTolerance));
            node.AddValue("ascendingNode", Num.S(ascendingNode));
            node.AddValue("phase", Num.S(phase));
            node.AddValue("phaseTolerance", Num.S(phaseTolerance));
            node.AddValue("slotName", slotName ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<OrbitSize>("sizeBy", ref sizeBy, OrbitSize.Period);
            Num.Read(node, "periodMinutes", ref periodMinutes);
            Num.Read(node, "altitudeKm", ref altitudeKm);
            Num.Read(node, "altitudeToleranceKm", ref altitudeToleranceKm);
            Num.Read(node, "inclination", ref inclination);
            Num.Read(node, "inclinationTolerance", ref inclinationTolerance);
            Num.Read(node, "ascendingNode", ref ascendingNode);
            Num.Read(node, "phase", ref phase);
            Num.Read(node, "phaseTolerance", ref phaseTolerance);
            Num.ReadText(node, "slotName", ref slotName);
        }
    }
}
