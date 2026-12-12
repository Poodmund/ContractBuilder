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

    public enum LocationChoice { KnownPlace, NearKnownPlace, RandomOnBody, NearVessel }
    public enum WaypointReveal { Always, AfterObjective, Never }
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
        [MEGUI_Dropdown(guiName = "Location", canBePinned = false, Tooltip = "KnownPlace: a named site (the KSC, Island Airfield, an anomaly...). NearKnownPlace: a random spot within a distance of it. RandomOnBody: anywhere on a body. NearVessel: a random spot within a distance of a vessel (e.g. a crashed probe the contract spawns), on the body below.", resetValue = "KnownPlace")]
        public LocationChoice location = LocationChoice.KnownPlace;

        [MEGUI_Dropdown(guiName = "Known place", canBePinned = false, SetDropDownItems = "PlaceItems", resetValue = "Kerbin|KSC")]
        public string place = "Kerbin|KSC";

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", Tooltip = "The body to pick a spot on. Near a vessel: the body the vessel is on, or above.", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_VesselSelect(guiName = "Near vessel", Tooltip = "A Contract Vessel or a vessel the contract spawns. The spot is picked once that vessel exists.", resetValue = "0")]
        public uint nearVesselID;

        [MEGUI_InputField(guiName = "Min. distance (km)", Tooltip = "From the place or vessel; with 'Each one near the last', also between one waypoint and the next.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minDistanceKm = 0;

        [MEGUI_InputField(guiName = "Max. distance (km)", Tooltip = "From the place or vessel; with 'Each one near the last', also between one waypoint and the next.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10")]
        public float maxDistanceKm = 10;

        [MEGUI_InputField(guiName = "Number of waypoints", Tooltip = "Visit this many random spots, in any order.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int count = 1;

        [MEGUI_Checkbox(guiName = "Each one near the last", Tooltip = "With several waypoints: each is within the min./max. distance of the one before it, making a route.", resetValue = "false")]
        public bool chained = false;

        [MEGUI_Dropdown(guiName = "Altitude", canBePinned = false, Tooltip = "On the ground, at a height above the terrain, or a random height (within the atmosphere, if there is one).", resetValue = "Ground")]
        public WaypointAltitude altitudeMode = WaypointAltitude.Ground;

        [MEGUI_InputField(guiName = "Height above the terrain (m)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
        public float altitude = 1000;

        [MEGUI_Checkbox(guiName = "Allow spots on water", resetValue = "true")]
        public bool waterAllowed = true;

        [MEGUI_Checkbox(guiName = "Near the equator", Tooltip = "Keep the spot near the equator.", resetValue = "false")]
        public bool nearEquator = false;

        [MEGUI_Checkbox(guiName = "Must be landed there", resetValue = "false")]
        public bool mustBeLanded = false;

        [MEGUI_InputField(guiName = "How close (m, 0 = automatic)", Tooltip = "Automatic: 500 m on the ground, more for high waypoints.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float distance = 0;

        [MEGUI_InputField(guiName = "Waypoint name(s) (optional)", Tooltip = "Empty: Contract Configurator makes one up. With several waypoints, separate names with commas (one name is used for all).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string waypointName = "";

        [MEGUI_Dropdown(guiName = "Show the waypoint", canBePinned = false, Tooltip = "Always: from when the contract is offered. AfterObjective: only once the objective picked below is completed. Never: hidden; the player has to find it.", resetValue = "Always")]
        public WaypointReveal reveal = WaypointReveal.Always;

        [MEGUI_NodeSelect(guiName = "Show after objective", Tooltip = "The waypoint appears once this objective is completed.")]
        public System.Guid revealNode = System.Guid.Empty;

        [MEGUI_Dropdown(guiName = "Map icon", canBePinned = false, resetValue = "marker")]
        public WaypointIcon icon = WaypointIcon.marker;

        [MEGUI_Checkbox(guiName = "Show entering/leaving messages", Tooltip = "Show a message on screen when the vessel comes within range of the waypoint, and when it leaves.", resetValue = "false")]
        public bool showMessages = false;

        public List<MEGUIDropDownItem> PlaceItems() { return PlaceChoices.Items(); }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "nearVesselID") return "Near vessel: " + ContractVessels.Label(nearVesselID);
            if (field != null && field.name == "revealNode") return "Show after: " + NodeLabels.Title(revealNode);
            return base.GetNodeBodyParameterString(field);
        }

        protected override string NodeTitle { get { return "Visit Location"; } }
        public override string GetInfo() { return "The vessel reaches a named place, or a random spot on a body, marked with a waypoint."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("location", location.ToString());
            node.AddValue("place", place ?? "");
            node.AddValue("body", body ?? "");
            node.AddValue("nearVesselID", nearVesselID);
            node.AddValue("count", Num.S(count));
            node.AddValue("chained", chained);
            node.AddValue("reveal", reveal.ToString());
            node.AddValue("revealNode", revealNode.ToString());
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
            node.AddValue("showMessages", showMessages);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<LocationChoice>("location", ref location, LocationChoice.KnownPlace);
            Num.ReadText(node, "place", ref place);
            Num.ReadText(node, "body", ref body);
            node.TryGetValue("nearVesselID", ref nearVesselID);
            Num.Read(node, "count", ref count);
            node.TryGetValue("chained", ref chained);
            node.TryGetEnum<WaypointReveal>("reveal", ref reveal, WaypointReveal.Always);
            revealNode = Num.ReadGuid(node, "revealNode");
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
            node.TryGetValue("showMessages", ref showMessages);
        }
    }

    public enum WaypointKind { Fixed, KnownPlace, Random, RandomNear }
    public enum WaypointVisibility { Always, AfterObjective, Never, Expression }

    /// <summary>
    /// One Contract Configurator waypoint (a WaypointGenerator entry), for Visit Waypoint objectives to pick and other
    /// waypoints to be near. Waypoints can be shared (several objectives visiting one waypoint), or just mark a spot
    /// on the map. The export lists them first, in the order of the nodes, so their numbers stay the same.
    /// </summary>
    public class ActionCBWaypoint : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Waypoint name", Tooltip = "Shown on the map and in objectives. Empty: Contract Configurator makes one up. Can use variables, e.g. Site @/siteName.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string waypointName = "";

        [MEGUI_Dropdown(guiName = "Kind", canBePinned = false, Tooltip = "Fixed: a latitude and longitude. KnownPlace: a named site (the KSC, Island Airfield...), optionally offset from it. Random: a random spot on the body. RandomNear: a random spot within a distance of another waypoint.", resetValue = "Fixed")]
        public WaypointKind kind = WaypointKind.Fixed;

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItemsWithNone", Tooltip = "None: the contract's target body.", resetValue = "")]
        public string body = "";

        [MEGUI_InputField(guiName = "Body (expression, optional)", Tooltip = "Instead of the body above, e.g. @/base.CelestialBody() or HomeWorld().", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string bodyExpression = "";

        [MEGUI_InputField(guiName = "Latitude", Tooltip = "Degrees, or an expression, e.g. @/site.Latitude().", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string latitude = "0";

        [MEGUI_InputField(guiName = "Longitude", Tooltip = "Degrees, or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string longitude = "0";

        [MEGUI_Dropdown(guiName = "Known place", canBePinned = false, SetDropDownItems = "PlaceItems", resetValue = "Kerbin|KSC")]
        public string place = "Kerbin|KSC";

        [MEGUI_InputField(guiName = "Offset from it (x, y, z m, optional)", Tooltip = "Contract Configurator's pqsOffset: metres from the place's centre, e.g. a building at the KSC.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string offset = "";

        [MEGUI_NodeSelect(guiName = "Near waypoint", Tooltip = "The Specify Waypoint node this one is picked near.")]
        public System.Guid nearWaypoint = System.Guid.Empty;

        [MEGUI_InputField(guiName = "Near waypoint number (expression, optional)", Tooltip = "Instead of the node above: the waypoint's number (0 = the first Specify Waypoint node), e.g. @/zone.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string nearIndex = "";

        [MEGUI_InputField(guiName = "Min. distance (m)", Tooltip = "A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string minDistance = "0";

        [MEGUI_InputField(guiName = "Max. distance (m)", Tooltip = "A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "10000")]
        public string maxDistance = "10000";

        [MEGUI_InputField(guiName = "Altitude (m)", Tooltip = "Height above the terrain: a number (0 = on the ground) or an expression, e.g. Random(1000, 5000). Empty: a random height (not for known places).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string altitude = "0";

        [MEGUI_Checkbox(guiName = "Allow spots on water", resetValue = "true")]
        public bool waterAllowed = true;

        [MEGUI_Checkbox(guiName = "Near the equator", resetValue = "false")]
        public bool forceEquatorial = false;

        [MEGUI_Checkbox(guiName = "Underwater", Tooltip = "The spot is under the water (Contract Configurator's underwater).", resetValue = "false")]
        public bool underwater = false;

        [MEGUI_Dropdown(guiName = "Map icon", canBePinned = false, resetValue = "marker")]
        public WaypointIcon icon = WaypointIcon.marker;

        [MEGUI_InputField(guiName = "Icon file (optional)", Tooltip = "Instead of the icon above: a texture's path in GameData, without the extension, e.g. ContractPacks/AnomalySurveyor/Icons/unknown. The mod it's from becomes a dependency of the contract.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string iconPath = "";

        [MEGUI_Dropdown(guiName = "Show the waypoint", canBePinned = false, Tooltip = "Always. AfterObjective: once the objective picked below is completed. Never: hidden (e.g. a spot other waypoints are near). Expression: hidden while the expression below is true.", resetValue = "Always")]
        public WaypointVisibility reveal = WaypointVisibility.Always;

        [MEGUI_NodeSelect(guiName = "Show after objective", Tooltip = "The waypoint appears once this objective is completed.")]
        public System.Guid revealNode = System.Guid.Empty;

        [MEGUI_InputField(guiName = "Hidden while", Tooltip = "An expression that's true while the waypoint is hidden, e.g. @/stops < 3.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string hiddenExpression = "";

        [MEGUI_InputField(guiName = "Waypoint list name (optional)", Tooltip = "A name for the contract's list of waypoints (Contract Configurator's WaypointGenerator), for expressions such as @/Sites.Waypoints().First().Latitude(). Letters, digits and _ only. Every Specify Waypoint node that gives one must give the same.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string listName = "";

        public List<MEGUIDropDownItem> PlaceItems() { return PlaceChoices.Items(); }

        public override void Awake() { base.Awake(); title = "Specify Waypoint"; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "nearWaypoint") return "Near: " + NodeLabels.Title(nearWaypoint);
            if (field != null && field.name == "revealNode") return "Show after: " + NodeLabels.Title(revealNode);
            return base.GetNodeBodyParameterString(field);
        }

        public override string GetInfo() { return "A waypoint for Visit Waypoint objectives to pick (several can visit the same one), or just to mark a spot on the map."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("waypointName", waypointName ?? "");
            node.AddValue("kind", kind.ToString());
            node.AddValue("body", body ?? "");
            node.AddValue("bodyExpression", bodyExpression ?? "");
            node.AddValue("latitude", latitude ?? "");
            node.AddValue("longitude", longitude ?? "");
            node.AddValue("place", place ?? "");
            node.AddValue("offset", offset ?? "");
            node.AddValue("nearWaypoint", nearWaypoint.ToString());
            node.AddValue("nearIndex", nearIndex ?? "");
            node.AddValue("minDistance", minDistance ?? "");
            node.AddValue("maxDistance", maxDistance ?? "");
            node.AddValue("altitude", altitude ?? "");
            node.AddValue("waterAllowed", waterAllowed);
            node.AddValue("forceEquatorial", forceEquatorial);
            node.AddValue("underwater", underwater);
            node.AddValue("icon", icon.ToString());
            node.AddValue("iconPath", iconPath ?? "");
            node.AddValue("reveal", reveal.ToString());
            node.AddValue("revealNode", revealNode.ToString());
            node.AddValue("hiddenExpression", hiddenExpression ?? "");
            node.AddValue("listName", listName ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "waypointName", ref waypointName);
            node.TryGetEnum<WaypointKind>("kind", ref kind, WaypointKind.Fixed);
            ReadText(node, "body", ref body);
            ReadText(node, "bodyExpression", ref bodyExpression);
            ReadText(node, "latitude", ref latitude);
            ReadText(node, "longitude", ref longitude);
            ReadText(node, "place", ref place);
            ReadText(node, "offset", ref offset);
            nearWaypoint = Num.ReadGuid(node, "nearWaypoint");
            ReadText(node, "nearIndex", ref nearIndex);
            ReadText(node, "minDistance", ref minDistance);
            ReadText(node, "maxDistance", ref maxDistance);
            ReadText(node, "altitude", ref altitude);
            node.TryGetValue("waterAllowed", ref waterAllowed);
            node.TryGetValue("forceEquatorial", ref forceEquatorial);
            node.TryGetValue("underwater", ref underwater);
            node.TryGetEnum<WaypointIcon>("icon", ref icon, WaypointIcon.marker);
            ReadText(node, "iconPath", ref iconPath);
            node.TryGetEnum<WaypointVisibility>("reveal", ref reveal, WaypointVisibility.Always);
            revealNode = Num.ReadGuid(node, "revealNode");
            ReadText(node, "hiddenExpression", ref hiddenExpression);
            ReadText(node, "listName", ref listName);
        }
    }

    /// <summary>The vessel reaches a waypoint of a Specify Waypoint node (Contract Configurator's VisitWaypoint).</summary>
    public class TestCBVisitWaypoint : ContractVesselObjective
    {
        [MEGUI_NodeSelect(guiName = "Waypoint", Tooltip = "The Specify Waypoint node to reach.")]
        public System.Guid waypointNode = System.Guid.Empty;

        [MEGUI_InputField(guiName = "Waypoint number (expression, optional)", Tooltip = "Instead of the node above: the waypoint's number (0 = the first Specify Waypoint node), e.g. @/stop or @idx + 1 in a Repeat for Each.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string indexExpression = "";

        [MEGUI_InputField(guiName = "How close (m, optional)", Tooltip = "A number or an expression. Empty: automatic (500 m on the ground, more for high waypoints).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string distance = "";

        [MEGUI_InputField(guiName = "How close across the ground (m, optional)", Tooltip = "Only the horizontal distance counts, at any height: a number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string horizontalDistance = "";

        [MEGUI_Checkbox(guiName = "Show entering/leaving messages", resetValue = "false")]
        public bool showMessages = false;

        [MEGUI_Checkbox(guiName = "Hide the waypoint once reached", resetValue = "true")]
        public bool hideOnCompletion = true;

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "waypointNode")
                return "Waypoint: " + (waypointNode == System.Guid.Empty && !string.IsNullOrEmpty(indexExpression) ? "number " + indexExpression : NodeLabels.Title(waypointNode));
            return base.GetNodeBodyParameterString(field);
        }

        protected override string NodeTitle { get { return "Visit Waypoint"; } }
        public override string GetInfo() { return "The vessel reaches the waypoint of a Specify Waypoint node."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("waypointNode", waypointNode.ToString());
            node.AddValue("indexExpression", indexExpression ?? "");
            node.AddValue("distance", distance ?? "");
            node.AddValue("horizontalDistance", horizontalDistance ?? "");
            node.AddValue("showMessages", showMessages);
            node.AddValue("hideOnCompletion", hideOnCompletion);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            waypointNode = Num.ReadGuid(node, "waypointNode");
            Num.ReadText(node, "indexExpression", ref indexExpression);
            Num.ReadText(node, "distance", ref distance);
            Num.ReadText(node, "horizontalDistance", ref horizontalDistance);
            node.TryGetValue("showMessages", ref showMessages);
            node.TryGetValue("hideOnCompletion", ref hideOnCompletion);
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

        [MEGUI_InputField(guiName = "Orbital period (minutes)", Tooltip = "e.g. 180 for a 3-hour orbit.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "180")]
        public float periodMinutes = 180;

        [MEGUI_InputField(guiName = "Altitude (km)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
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
