using System;
using System.Collections.Generic;
using ContractBuilder.Nodes;
using Expansions.Missions;
using Expansions.Missions.Editor;
using Expansions.Missions.Tests;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ContractBuilder
{
    /// <summary>
    /// Settings that only matter for some choices on the same node (e.g. Visit Location's "Known place" only with a known
    /// place) are hidden in the settings pane while they'd be ignored, and appear as soon as a choice makes them matter.
    /// Their values stay saved, so switching back brings them back unchanged.
    ///
    /// Each node type with such settings has one rule set below: the fields whose choice decides what's shown
    /// (dropdowns and checkboxes, so the pane can update as soon as they change), and when each other field is shown.
    /// </summary>
    internal static class FieldRelevance
    {
        private interface IRuleSet
        {
            bool Shows(object host, string field);
            bool Controls(string field);
        }

        private sealed class RuleSet<T> : IRuleSet where T : class
        {
            private readonly HashSet<string> controllers;
            private readonly Dictionary<string, Func<T, bool>> show = new Dictionary<string, Func<T, bool>>(StringComparer.Ordinal);

            public RuleSet(string[] controllers) { this.controllers = new HashSet<string>(controllers, StringComparer.Ordinal); }

            /// <summary>The field is shown only when <paramref name="when"/> is true.</summary>
            public RuleSet<T> Show(string field, Func<T, bool> test) { show[field] = test; return this; }

            public bool Shows(object host, string field)
            {
                Func<T, bool> test;
                var node = host as T;
                return node == null || !show.TryGetValue(field, out test) || test(node);
            }

            public bool Controls(string field) { return controllers.Contains(field); }
        }

        private static readonly Dictionary<Type, IRuleSet> rules = new Dictionary<Type, IRuleSet>();

        private static RuleSet<T> For<T>(params string[] controllers) where T : class
        {
            var set = new RuleSet<T>(controllers);
            rules[typeof(T)] = set;
            return set;
        }

        static FieldRelevance()
        {
            // ---- Visit Location
            For<TestCBVisitLocation>("location", "chained", "altitudeMode", "reveal")
                .Show("place", v => v.location == LocationChoice.KnownPlace || v.location == LocationChoice.NearKnownPlace)
                .Show("body", v => v.location == LocationChoice.RandomOnBody || v.location == LocationChoice.NearVessel)
                .Show("nearVesselID", v => v.location == LocationChoice.NearVessel)
                .Show("minDistanceKm", VisitDistances)
                .Show("maxDistanceKm", VisitDistances)
                // (a known place is one waypoint; still shown if it's set to more, so it can be put back to 1)
                .Show("count", v => v.location != LocationChoice.KnownPlace || v.count != 1)
                .Show("chained", v => v.location != LocationChoice.KnownPlace)
                .Show("altitudeMode", v => v.location != LocationChoice.KnownPlace)
                .Show("altitude", v => v.location != LocationChoice.KnownPlace && v.altitudeMode == WaypointAltitude.Altitude)
                .Show("waterAllowed", v => v.location != LocationChoice.KnownPlace)
                .Show("nearEquator", v => v.location == LocationChoice.RandomOnBody)
                .Show("revealNode", v => v.reveal == WaypointReveal.AfterObjective);

            // ---- Contract Variable: the preset settings for its type, and what its kind of value needs
            For<ActionContractVariable>("type", "valueMode", "biomePreset")
                .Show("bodyPreset", v => v.valueMode == VariableValueMode.Preset && v.type == VariableType.Body)
                .Show("biomePreset", v => v.valueMode == VariableValueMode.Preset && v.type == VariableType.Biome)
                .Show("biomeBody", v => v.valueMode == VariableValueMode.Preset && v.type == VariableType.Biome && v.biomePreset != VariableBiomePreset.KscBiome)
                .Show("kerbalGender", KerbalPreset)
                .Show("kerbalTrait", KerbalPreset)
                .Show("vesselKind", VesselPreset)
                .Show("vesselSituation", VesselPreset)
                .Show("vesselBody", VesselPreset)
                .Show("vesselEmptySeats", VesselPreset)
                .Show("vesselFreePorts", VesselPreset)
                .Show("values", v => v.valueMode == VariableValueMode.OneOf || v.valueMode == VariableValueMode.OneContractEach ||
                                     v.valueMode == VariableValueMode.Fixed)
                .Show("min", v => v.valueMode == VariableValueMode.Range)
                .Show("max", v => v.valueMode == VariableValueMode.Range)
                .Show("expression", v => v.valueMode == VariableValueMode.Expression)
                .Show("otherType", v => v.type == VariableType.Other)
                // (a made-up Kerbal is new every time, so repeats can't happen; still shown if set, so it can be cleared)
                .Show("uniqueness", v => !KerbalPreset(v) || v.uniqueness != VariableUniqueness.None);

            // ---- Dialog Box: the settings for the picture chosen
            For<ActionCBDialogBox>("picture")
                .Show("instructor", v => v.picture == DialogPicture.Instructor)
                .Show("animation", v => v.picture == DialogPicture.Instructor)
                .Show("kerbalName", v => v.picture == DialogPicture.NamedKerbal)
                .Show("crewMember", v => v.picture == DialogPicture.CrewMember)
                .Show("gender", v => v.picture == DialogPicture.RandomKerbal)
                .Show("imageUrl", v => v.picture == DialogPicture.Image)
                .Show("characterName", v => v.picture == DialogPicture.Instructor || v.picture == DialogPicture.Image)
                .Show("showName", v => v.picture != DialogPicture.None && v.picture != DialogPicture.Image);

            // ---- Repeat for Each: the list chosen, and what it needs
            For<ActionCBRepeatForEach>("over", "bodies", "biomes")
                .Show("bodies", v => v.over == RepeatOver.Bodies)
                .Show("biomes", v => v.over == RepeatOver.Biomes)
                .Show("values", v => v.over == RepeatOver.Bodies && v.bodies == RepeatBodies.List)
                .Show("body", v => v.over == RepeatOver.Bodies ? v.bodies == RepeatBodies.MoonsOf
                                 : v.over == RepeatOver.Biomes && (v.biomes == RepeatBiomes.AllOf || v.biomes == RepeatBiomes.WithScienceLeft))
                .Show("expression", v => v.over == RepeatOver.Bodies ? v.bodies == RepeatBodies.Expression
                                       : v.over != RepeatOver.Biomes || v.biomes == RepeatBiomes.Expression)
                // (a logic group's own Same vessel setting decides who does its copies)
                .Show("eachBy", v => DockedOnto(v, IsObjective) || v.eachBy != RepeatEachBy.AnyVessel);

            // ---- Orbit Slot: period or altitude
            For<TestCBOrbitSlot>("sizeBy")
                .Show("periodMinutes", v => v.sizeBy == OrbitSize.Period)
                .Show("altitudeKm", v => v.sizeBy == OrbitSize.Altitude);

            // ---- Reach Generated Orbit: what the orbit type uses (Contract Configurator ignores the inclination spread
            //      for equatorial, polar and stationary orbits, and the eccentricity for all but synchronous ones)
            For<TestCBGeneratedOrbit>("orbitType")
                .Show("orbitExpression", v => v.orbitType == GeneratedOrbitType.EXPRESSION)
                .Show("altitudeFactor", v => v.orbitType != GeneratedOrbitType.EXPRESSION)
                .Show("inclinationFactor", v => v.orbitType != GeneratedOrbitType.EXPRESSION && v.orbitType != GeneratedOrbitType.EQUATORIAL &&
                                                v.orbitType != GeneratedOrbitType.POLAR && v.orbitType != GeneratedOrbitType.STATIONARY)
                .Show("eccentricity", v => v.orbitType == GeneratedOrbitType.SYNCHRONOUS);

            // ---- Carry Passengers: a variable's Kerbals replace the number, trait and names
            For<TestCBCarryPassengers>("kerbals")
                .Show("count", v => !Set(v.kerbals))
                .Show("trait", v => !Set(v.kerbals))
                .Show("names", v => !Set(v.kerbals));

            // ---- Waypoint: the settings its kind uses, and the reveal's
            For<ActionCBWaypoint>("kind", "reveal")
                .Show("body", v => v.kind != WaypointKind.KnownPlace)
                .Show("latitude", v => v.kind == WaypointKind.Fixed)
                .Show("longitude", v => v.kind == WaypointKind.Fixed)
                .Show("underwater", v => v.kind == WaypointKind.Fixed)
                .Show("place", v => v.kind == WaypointKind.KnownPlace)
                .Show("offset", v => v.kind == WaypointKind.KnownPlace)
                .Show("nearWaypoint", v => v.kind == WaypointKind.RandomNear)
                .Show("nearIndex", v => v.kind == WaypointKind.RandomNear)
                .Show("minDistance", v => v.kind == WaypointKind.RandomNear)
                .Show("maxDistance", v => v.kind == WaypointKind.RandomNear)
                .Show("waterAllowed", v => v.kind == WaypointKind.Random || v.kind == WaypointKind.RandomNear)
                .Show("forceEquatorial", v => v.kind == WaypointKind.Random)
                .Show("revealNode", v => v.reveal == WaypointVisibility.AfterObjective)
                .Show("hiddenExpression", v => v.reveal == WaypointVisibility.Expression);

            // ---- Mission Clock: the objectives that start or stop it
            For<TestCBMissionTimer>("start", "end")
                .Show("startNode", v => v.start == ClockStart.ObjectiveCompleted)
                .Show("endNode", v => v.end == ClockEnd.ObjectiveCompleted);

            // ---- Requires: Contract: the counts and wait are about completed contracts
            For<ActionRequireContract>("state")
                .Show("minCount", v => v.state == OtherContractState.Completed)
                .Show("maxCount", v => v.state == OtherContractState.Completed)
                .Show("cooldownDays", v => v.state == OtherContractState.Completed);

            // ---- Requires: Career Record: the altitude is for the altitude record
            For<ActionRequireRecord>("record")
                .Show("minAltitude", v => v.record == CareerRecord.AltitudeRecord);

            // ---- Requirement Group: a count for At least / At most; invert for All of / Any of
            For<ActionRequirementGroup>("mode")
                .Show("count", v => v.mode == GroupMode.AtLeast || v.mode == GroupMode.AtMost)
                .Show("invert", v => v.mode == GroupMode.AllOf || v.mode == GroupMode.AnyOf);

            // ---- Contract Vessel: the Docking objective, when it's identified by docking
            For<ActionContractVessel>("source")
                .Show("dockingNode", v => v.source == VesselSource.Docking);

            // ---- Contract Settings: the repeat limit, when it's repeatable
            For<ActionContractSettings>("repeatable")
                .Show("maxCompletions", v => v.repeatable);

            // ---- RemoteTech: Has Antenna: the body its range must reach
            For<TestCBRTHasAntenna>("mustReach")
                .Show("body", v => v.mustReach == RTReach.CelestialBody);

            // ---- Docked nodes: what matters depends on the node they're docked onto. A field that's set stays shown
            //      wherever it's docked (it may still be exported, or warned about), so it can be cleared.
            For<ActionObjectiveOptions>()
                .Show("timerDuration", o => DockedOnto(o, IsTimer) || Set(o.timerDuration))
                .Show("timerWaitText", o => DockedOnto(o, IsTimer) || Set(o.timerWaitText))
                .Show("timerCountingText", o => DockedOnto(o, IsTimer) || Set(o.timerCountingText))
                .Show("timerDoneText", o => DockedOnto(o, IsTimer) || Set(o.timerDoneText))
                .Show("hideVesselName", o => DockedOnto(o, IsVesselObjective) || o.hideVesselName)
                .Show("hiddenUntilNext", o => DockedOnto(o, IsLaterStep) || o.hiddenUntilNext)
                .Show("invert", o => DockedOnto(o, IsObjective) || o.invert)
                .Show("dockedActionsWhen", o => DockedOnto(o, IsObjective) || o.dockedActionsWhen != DockedActionsWhen.Completed);

            For<ActionUseVariables>()
                .Show("bodyVariable", u => DockedOnto(u, IsObjective) || Set(u.bodyVariable))
                .Show("biomeVariable", u => DockedOnto(u, IsObjective) || Set(u.biomeVariable))
                .Show("latitudeVariable", u => DockedOnto(u, HasPosition) || Set(u.latitudeVariable))
                .Show("longitudeVariable", u => DockedOnto(u, HasPosition) || Set(u.longitudeVariable));

            // ---- Spawn Options: the settings for the kind of spawn node picked (any, before one is picked)
            For<ActionCBSpawnOptions>("spawnNode", "place")
                .Show("kerbalVariable", o => SpawnKind(o) != SpawnVessel || Set(o.kerbalVariable))
                .Show("vesselName", o => SpawnKind(o) != SpawnKerbal || Set(o.vesselName))
                .Show("owner", o => SpawnKind(o) != SpawnKerbal || o.owner != SpawnOwner.Player)
                .Show("vesselType", o => SpawnKind(o) != SpawnKerbal || o.vesselType != SpawnVesselType.Default)
                .Show("singlePart", o => SpawnKind(o) != SpawnKerbal || Set(o.singlePart))
                .Show("craftFile", o => SpawnKind(o) != SpawnKerbal || Set(o.craftFile))
                .Show("flag", o => SpawnKind(o) != SpawnKerbal || Set(o.flag))
                .Show("randomCrew", o => SpawnKind(o) != SpawnKerbal || o.randomCrew != 0)
                .Show("height", o => SpawnKind(o) != SpawnKerbal || o.height != 0)
                .Show("pitch", o => SpawnKind(o) != SpawnKerbal || o.pitch != 0)
                .Show("roll", o => SpawnKind(o) != SpawnKerbal || o.roll != 0)
                .Show("offset", o => Set(o.place) || (o.offset ?? "").Replace(" ", "") != "0,0,0");
        }

        // ---- what a docked node is docked onto

        private static bool Set(string value) { return !string.IsNullOrEmpty(value) && value.Trim().Length > 0; }

        private static MENode NodeOf(object module)
        {
            var display = module as IMENodeDisplay;
            return display != null ? display.GetNode() : null;
        }

        /// <summary>Whether the node the module's node is docked onto passes the test (true when it isn't docked: nothing to go by).</summary>
        private static bool DockedOnto(object module, Func<MENode, bool> test)
        {
            var node = NodeOf(module);
            var target = node != null ? node.dockParentNode : null;
            return target == null || test(target);
        }

        private static IEnumerable<object> TestModules(MENode node)
        {
            if (node == null || node.testGroups == null) yield break;
            foreach (var group in node.testGroups)
                if (group != null && group.testModules != null)
                    foreach (var test in group.testModules) if (test != null) yield return test;
        }

        private static bool HasModule(MENode node, params string[] typeNames)
        {
            foreach (var test in TestModules(node)) if (Array.IndexOf(typeNames, test.GetType().Name) >= 0) return true;
            if (node != null && node.actionModules != null)
                foreach (var action in node.actionModules) if (action != null && Array.IndexOf(typeNames, action.GetType().Name) >= 0) return true;
            return false;
        }

        /// <summary>An objective (a node with a test), not a logic group, action or setup node.</summary>
        private static bool IsObjective(MENode node)
        {
            foreach (var test in TestModules(node)) return true;
            return false;
        }

        private static bool IsVesselObjective(MENode node)
        {
            foreach (var test in TestModules(node)) if (test is TestVessel) return true;
            return false;
        }

        private static bool IsTimer(MENode node) { return HasModule(node, "TestTimeSinceNode", "TestMissionTime"); }

        /// <summary>Positions Use Variables can replace: Go To, Fly Through, Spawn Vessel and Spawn Kerbal.</summary>
        private static bool HasPosition(MENode node) { return HasModule(node, "TestGoTo", "TestFlyThrough", "ActionCreateVessel", "ActionCreateKerbal"); }

        /// <summary>A step after another objective (the first step of a chain is never hidden).</summary>
        private static bool IsLaterStep(MENode node)
        {
            if (node.fromNodes == null) return false;
            var start = node.mission != null ? node.mission.startNode : null;
            foreach (var from in node.fromNodes) if (from != null && from != start) return true;
            return false;
        }

        private const int SpawnUnknown = 0, SpawnVessel = 1, SpawnKerbal = 2;

        /// <summary>Whether Spawn Options' spawn node spawns a vessel or a Kerbal (unknown before one is picked).</summary>
        private static int SpawnKind(ActionCBSpawnOptions options)
        {
            if (options.spawnNode == Guid.Empty) return SpawnUnknown;
            var node = NodeOf(options);
            var mission = node != null ? node.mission : null;
            var spawn = mission != null ? mission.GetNodeById(options.spawnNode) : null;
            if (spawn == null) return SpawnUnknown;
            if (HasModule(spawn, "ActionCreateVessel")) return SpawnVessel;
            if (HasModule(spawn, "ActionCreateKerbal")) return SpawnKerbal;
            return SpawnUnknown;
        }

        private static bool KerbalPreset(ActionContractVariable v)
        {
            return v.valueMode == VariableValueMode.Preset && v.type == VariableType.Kerbal;
        }

        private static bool VesselPreset(ActionContractVariable v)
        {
            return v.valueMode == VariableValueMode.Preset && v.type == VariableType.Vessel;
        }

        private static bool VisitDistances(TestCBVisitLocation v)
        {
            return v.location == LocationChoice.NearKnownPlace || v.location == LocationChoice.NearVessel ||
                   (v.chained && v.location != LocationChoice.KnownPlace);
        }

        private static IRuleSet RulesFor(object host)
        {
            if (host == null) return null;
            IRuleSet set;
            for (var type = host.GetType(); type != null; type = type.BaseType)
                if (rules.TryGetValue(type, out set)) return set;
            return null;
        }

        /// <summary>Whether a node's field is shown in the settings pane (true for anything without a rule).</summary>
        public static bool Shows(object host, string field)
        {
            var set = RulesFor(host);
            return set == null || set.Shows(host, field);
        }

        /// <summary>Whether changing this field can show or hide other fields of its node.</summary>
        public static bool Controls(object host, string field)
        {
            var set = RulesFor(host);
            return set != null && set.Controls(field);
        }

        private static readonly AccessTools.FieldRef<MEGUIParameter, BaseAPField> ParameterField =
            AccessTools.FieldRefAccess<MEGUIParameter, BaseAPField>("field");
        private static readonly System.Reflection.FieldInfo CacheField = AccessTools.Field(typeof(MEActionPane), "currentParameterCache");
        private static readonly System.Reflection.MethodInfo DisplayParameterObject = AccessTools.Method(typeof(MEGUIParameter), "DisplayParameterObject");

        /// <summary>
        /// After a deciding field of <paramref name="host"/> changed: shows or hides its other fields in the open
        /// settings pane, the way the pane itself decides (so the stock rules still apply), without rebuilding the pane.
        /// </summary>
        public static void Refresh(object host)
        {
            var editor = MissionEditorLogic.Instance;
            if (editor == null || editor.actionPane == null || CacheField == null || DisplayParameterObject == null) return;
            var cache = CacheField.GetValue(editor.actionPane) as Dictionary<string, MEGUIParameter>;
            if (cache == null) return;
            var parents = new HashSet<RectTransform>();
            foreach (var parameter in cache.Values)
            {
                if (parameter == null) continue;
                var field = ParameterField(parameter);
                if (field == null || field.host != host) continue;
                bool was = parameter.gameObject.activeSelf;
                DisplayParameterObject.Invoke(parameter, null);
                if (parameter.gameObject.activeSelf != was)
                {
                    var parent = parameter.transform.parent as RectTransform;
                    if (parent != null) parents.Add(parent);
                }
            }
            foreach (var parent in parents) LayoutRebuilder.MarkLayoutForRebuild(parent);
        }

        /// <summary>After a node was docked or undocked: its settings that depend on what it's docked onto.</summary>
        public static void RefreshNode(MENode node)
        {
            if (node == null) return;
            foreach (var test in TestModules(node)) if (RulesFor(test) != null) Refresh(test);
            if (node.actionModules != null)
                foreach (var action in node.actionModules) if (RulesFor(action) != null) Refresh(action);
        }
    }

    /// <summary>Hides a field while FieldRelevance says it doesn't matter (after the pane's own show/hide rules).</summary>
    [HarmonyPatch(typeof(MEGUIParameter), "DisplayParameterObject")]
    internal static class FieldRelevanceDisplayPatch
    {
        private static void Postfix(MEGUIParameter __instance, BaseAPField ___field)
        {
            if (!ContractBuilderMode.Active || ___field == null || !__instance.gameObject.activeSelf) return;
            try
            {
                if (!FieldRelevance.Shows(___field.host, ___field.name)) __instance.gameObject.SetActive(false);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check whether '" + ___field.name + "' is shown: " + e.Message);
            }
        }
    }

    /// <summary>When a deciding field changes (a dropdown or checkbox), its node's other fields are shown or hidden straight away.</summary>
    [HarmonyPatch(typeof(BaseAPField), "SetValue", new[] { typeof(object) })]
    internal static class FieldRelevanceChangePatch
    {
        private static void Postfix(BaseAPField __instance, bool __result)
        {
            if (!ContractBuilderMode.Active || !__result || __instance == null) return;
            try
            {
                if (FieldRelevance.Controls(__instance.host, __instance.name)) FieldRelevance.Refresh(__instance.host);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't update the settings shown for '" + __instance.name + "': " + e.Message);
            }
        }
    }

    /// <summary>After a node is docked or undocked, its settings that depend on what it's docked onto are updated.</summary>
    [HarmonyPatch(typeof(MEGUINode), "CheckDockStatus")]
    internal static class FieldRelevanceDockPatch
    {
        private static void Postfix(MEGUINode __instance)
        {
            if (!ContractBuilderMode.Active || __instance == null || __instance.Node == null) return;
            try
            {
                FieldRelevance.RefreshNode(__instance.Node);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't update the settings shown after docking: " + e.Message);
            }
        }
    }
}
