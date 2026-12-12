using System.Collections.Generic;

namespace ContractBuilder.Core
{
    public enum SupportLevel
    {
        /// <summary>Converted to Contract Configurator config.</summary>
        Supported,
        /// <summary>Only meaningful inside a mission (score, camera). Removed with a warning.</summary>
        Dropped,
        /// <summary>Has a possible Contract Configurator equivalent, but not implemented yet. Blocks export.</summary>
        NotYetSupported,
        /// <summary>No Contract Configurator equivalent exists. Blocks export.</summary>
        NoEquivalent,
    }

    /// <summary>The single table of which Mission Builder modules the exporter understands.</summary>
    public static class NodeSupport
    {
        private static readonly Dictionary<string, SupportLevel> Tests = new Dictionary<string, SupportLevel>
        {
            { "TestVesselSituationLanded", SupportLevel.Supported },
            { "TestVesselSituationSplashed", SupportLevel.Supported },
            { "TestVesselSituationFlying", SupportLevel.Supported },
            { "TestOrbit", SupportLevel.Supported },
            { "TestSOIReached", SupportLevel.Supported },
            { "TestScienceExperiment", SupportLevel.Supported },
            { "TestVesselCrewCount", SupportLevel.Supported },
            { "TestKerbalRecovery", SupportLevel.Supported },
            { "TestVesselRecovery", SupportLevel.Supported },
            { "TestPlantFlag", SupportLevel.Supported },
            { "TestVesselAltitude", SupportLevel.Supported },
            { "TestVesselVelocity", SupportLevel.Supported },
            { "TestVesselMass", SupportLevel.Supported },
            { "TestTimeSinceNode", SupportLevel.Supported },
            { "TestMissionTime", SupportLevel.Supported },
            { "TestEmptyTrue", SupportLevel.Supported },
            { "TestEmptyFalse", SupportLevel.Supported },
            { "TestVesselStateCrashed", SupportLevel.Supported },
            { "TestKerbalKilled", SupportLevel.Supported },
            { "TestDistance", SupportLevel.Supported },
            { "TestPartDocking", SupportLevel.Supported },
            // Contract Builder objective nodes
            { "TestCBHasAntenna", SupportLevel.Supported },
            { "TestCBCrewCapacity", SupportLevel.Supported },
            { "TestCBVesselAstronauts", SupportLevel.Supported },
            { "TestCBHasResource", SupportLevel.Supported },
            { "TestCBResourceConsumption", SupportLevel.Supported },
            { "TestCBHasParts", SupportLevel.Supported },
            { "TestCBVesselType", SupportLevel.Supported },
            { "TestCBNoStaging", SupportLevel.Supported },
            { "TestCBNewVessel", SupportLevel.Supported },
            { "TestCBReachSpace", SupportLevel.Supported },
            { "TestCBAstronautsHired", SupportLevel.Supported },
            { "TestCBReturnHome", SupportLevel.Supported },
            { "TestCBVesselDestroyed", SupportLevel.Supported },
            { "TestCBNotVessel", SupportLevel.Supported },
            { "TestCBDocking", SupportLevel.Supported },
            { "TestCBOrbitalSurvey", SupportLevel.Supported },
            { "TestCBTargetDestroyed", SupportLevel.Supported },
            { "TestCBCountdown", SupportLevel.Supported },
            { ContractNodes.CustomParameter, SupportLevel.Supported },
            { "TestCBVisitLocation", SupportLevel.Supported },
            { "TestCBOrbitSlot", SupportLevel.Supported },
            // Nodes for other mods (hidden by the plugin when the mod isn't installed)
            { "TestCBSCANsatCoverage", SupportLevel.Supported },
            { "TestCBRTCoverage", SupportLevel.Supported },
            { "TestCBKerbalismSupplies", SupportLevel.Supported },
            { "TestCBKerbalismFacility", SupportLevel.Supported },
            { "TestCBKerbalismRadiation", SupportLevel.Supported },
            { "TestCBKerbalismCrewedStay", SupportLevel.Supported },
            { "TestCBRTHasAntenna", SupportLevel.Supported },
            { "TestCBRTKSCConnection", SupportLevel.Supported },
            { "TestCBRTSignalDelay", SupportLevel.Supported },
            { "TestCBRTVesselConnection", SupportLevel.Supported },
            { "TestCBMissionTimer", SupportLevel.Supported },
            { "TestCBReachOrbit", SupportLevel.Supported },
            { "TestCBFlightConditions", SupportLevel.Supported },
            { "TestCBCollectScience", SupportLevel.Supported },
            { "TestCBPartTest", SupportLevel.Supported },
            { "TestCBCarryPassengers", SupportLevel.Supported },
            { "TestCBRecoverPassengers", SupportLevel.Supported },
            { "TestCBVisitWaypoint", SupportLevel.Supported },
            { "TestCBGeneratedOrbit", SupportLevel.Supported },

            { "TestAccuracy", SupportLevel.Dropped },
            { "TestMissionScore", SupportLevel.Dropped },

            { "TestGoTo", SupportLevel.Supported },
            { "TestFlyThrough", SupportLevel.Supported },
            { "TestVesselResource", SupportLevel.NotYetSupported },
            { "TestCrewAssignment", SupportLevel.NotYetSupported },
            { "TestKerbalEVA", SupportLevel.NotYetSupported },
            { "TestKerbalBoarded", SupportLevel.NotYetSupported },
            { "TestKerbalRescue", SupportLevel.NotYetSupported },
            { "TestTakeKerbal", SupportLevel.NotYetSupported },
            { "TestSOILeft", SupportLevel.NotYetSupported },
            { "TestOrbitParams", SupportLevel.NotYetSupported },
            { "TestMETTime", SupportLevel.NotYetSupported },
            { "TestVesselPartCount", SupportLevel.NotYetSupported },
            { "TestVesselStage", SupportLevel.NotYetSupported },
            { "TestVesselStageActivated", SupportLevel.NotYetSupported },
            { "TestResourcesRecovery", SupportLevel.NotYetSupported },
            { "TestFundsRecovery", SupportLevel.NotYetSupported },

            { "TestVesselActive", SupportLevel.NoEquivalent },
            { "TestVesselActiveCount", SupportLevel.NoEquivalent },
            { "TestMissionFunds", SupportLevel.NoEquivalent },
            { "TestGrapple", SupportLevel.NoEquivalent },
            { "TestGameEvent", SupportLevel.NoEquivalent },
        };

        private static readonly Dictionary<string, SupportLevel> Actions = new Dictionary<string, SupportLevel>
        {
            { "ActionCreateVessel", SupportLevel.Supported },
            { "ActionCreateKerbal", SupportLevel.Supported },
            { "ActionMessage", SupportLevel.Supported },
            { "ActionDialogMessage", SupportLevel.Supported },
            { "ActionModifierFunds", SupportLevel.Supported },
            // Contract Builder effect nodes
            { "ActionCBUnlockPart", SupportLevel.Supported },
            { "ActionCBUnlockTech", SupportLevel.Supported },
            { "ActionCBExperimentalPart", SupportLevel.Supported },
            { "ActionCBAwardExperience", SupportLevel.Supported },
            { "ActionCBChangeKerbalType", SupportLevel.Supported },
            { "ActionCBRemoveKerbal", SupportLevel.Supported },
            { "ActionCBDestroyVessel", SupportLevel.Supported },
            { "ActionCBVesselOwnership", SupportLevel.Supported },
            { "ActionCBCopyCraft", SupportLevel.Supported },
            { "ActionCBMail", SupportLevel.Supported },
            { "ActionCBDialogBox", SupportLevel.Supported },
            { "ActionCBCutScene", SupportLevel.Supported },

            // Contract Builder's own nodes (handled by ContractNodes, not as actions)
            { ContractNodes.SettingsModule, SupportLevel.Supported },
            { ContractNodes.ObjectiveOptions, SupportLevel.Supported },
            { ContractNodes.ContractVessel, SupportLevel.Supported },
            { ContractNodes.SpawnOptions, SupportLevel.Supported },
            { ContractNodes.Waypoint, SupportLevel.Supported },
            { ContractNodes.ContractVariable, SupportLevel.Supported },
            { ContractNodes.ContractGroup, SupportLevel.Supported },
            { ContractNodes.UseVariables, SupportLevel.Supported },
            { ContractNodes.RepeatForEach, SupportLevel.Supported },
            { ContractNodes.CustomConfig, SupportLevel.Supported },
            { ContractNodes.ChangeCounter, SupportLevel.Supported },
            { ContractNodes.RequireCounter, SupportLevel.Supported },
            { ContractNodes.RequireExpression, SupportLevel.Supported },
            { ContractNodes.AnyOrder, SupportLevel.Supported },
            { ContractNodes.AnyOf, SupportLevel.Supported },
            { ContractNodes.AtLeast, SupportLevel.Supported },
            { ContractNodes.AtMost, SupportLevel.Supported },
            { ContractNodes.NoneOf, SupportLevel.Supported },
            { ContractNodes.RequireSCANsatCoverage, SupportLevel.Supported },
            { ContractNodes.RequireSCANsatLocation, SupportLevel.Supported },
            { ContractNodes.RequireRTCoverage, SupportLevel.Supported },
            { ContractNodes.RequireRTActiveRange, SupportLevel.Supported },
            { ContractNodes.RequireTech, SupportLevel.Supported },
            { ContractNodes.RequireContract, SupportLevel.Supported },
            { ContractNodes.RequireBodyProgress, SupportLevel.Supported },
            { ContractNodes.RequireReputation, SupportLevel.Supported },
            { ContractNodes.RequireFunds, SupportLevel.Supported },
            { ContractNodes.RequireScience, SupportLevel.Supported },
            { ContractNodes.RequireAstronaut, SupportLevel.Supported },
            { ContractNodes.RequireExpansion, SupportLevel.Supported },
            { ContractNodes.RequireCanResearch, SupportLevel.Supported },
            { ContractNodes.RequireRecord, SupportLevel.Supported },
            { ContractNodes.RequireOrbitalSurvey, SupportLevel.Supported },
            { ContractNodes.RequireValidVessel, SupportLevel.Supported },
            { ContractNodes.RequirementGroup, SupportLevel.Supported },
            { ContractNodes.RequireFacility, SupportLevel.Supported },

            { "ActionMissionScore", SupportLevel.Dropped },
            { "ActionModifierScore", SupportLevel.Dropped },
            { "ActionSetCamera", SupportLevel.Dropped },

            { "ActionCreateFlag", SupportLevel.NoEquivalent },
            { "ActionCreateAsteroid", SupportLevel.NoEquivalent },
            { "ActionCreateComet", SupportLevel.NoEquivalent },
            { "ActionCreateLaunchSite", SupportLevel.NoEquivalent },
            { "ActionPartFailure", SupportLevel.NoEquivalent },
            { "ActionPartRepair", SupportLevel.NoEquivalent },
            { "ActionPartExplode", SupportLevel.NoEquivalent },
            { "ActionVesselExplode", SupportLevel.NotYetSupported },
            { "ActionVesselActionGroup", SupportLevel.NoEquivalent },
            { "ActionVesselStage", SupportLevel.NoEquivalent },
            { "ActionPartResourceAmount", SupportLevel.NoEquivalent },
            { "ActionPartResourceDrain", SupportLevel.NoEquivalent },
        };

        public static SupportLevel ForTest(string moduleName)
        {
            SupportLevel s;
            // Unknown modules (e.g. from other mods) can't be converted
            return moduleName != null && Tests.TryGetValue(moduleName, out s) ? s : SupportLevel.NoEquivalent;
        }

        public static SupportLevel ForAction(string moduleName)
        {
            SupportLevel s;
            return moduleName != null && Actions.TryGetValue(moduleName, out s) ? s : SupportLevel.NoEquivalent;
        }

        /// <summary>
        /// Whether a node type (its test and action modules) should be offered in the Contract
        /// Builder's node list: every module must be convertible. Score/camera-only modules and
        /// "Always False" are hidden too, since they'd only be dropped on export.
        /// </summary>
        /// <summary>
        /// Stock nodes replaced by a Contract Builder node with more options. They're still exported (projects and
        /// example templates use them), but the sidebar no longer offers them.
        /// </summary>
        private static readonly HashSet<string> Superseded = new HashSet<string>
        {
            "TestScienceExperiment",   // Collect Science
            "TestVesselAltitude",      // Flight Conditions
            "TestVesselVelocity",      // Flight Conditions
            "TestPartDocking",         // Docking (picks vessels, not parts, so it works with Contract Vessels)
        };

        /// <summary>True if the sidebar shouldn't offer a node with these test modules (see Superseded).</summary>
        public static bool IsSupersededInSidebar(IEnumerable<string> tests)
        {
            if (tests == null) return false;
            foreach (var t in tests)
            {
                if (t != null && Superseded.Contains(t)) return true;
            }
            return false;
        }

        public static bool IsAllowedInContractBuilder(IEnumerable<string> tests, IEnumerable<string> actions)
        {
            if (tests != null)
            {
                foreach (var t in tests)
                {
                    if (t == "TestEmptyFalse") return false;
                    if (ForTest(t) != SupportLevel.Supported) return false;
                }
            }
            if (actions != null)
            {
                foreach (var a in actions)
                {
                    if (ForAction(a) != SupportLevel.Supported) return false;
                }
            }
            return true;
        }

        public static string Describe(SupportLevel level)
        {
            switch (level)
            {
                case SupportLevel.Dropped: return "only affects mission scoring/presentation and was left out";
                case SupportLevel.NotYetSupported: return "isn't supported by the exporter yet";
                case SupportLevel.NoEquivalent: return "has no Contract Configurator equivalent";
                default: return "is supported";
            }
        }

        /// <summary>Friendly name for a module (title if present, otherwise class name).</summary>
        public static string FriendlyName(CfgNode module)
        {
            string name = module.GetValue("name", "?");
            string title = module.GetValue("title", "");
            if (string.IsNullOrEmpty(title) || title.StartsWith("#")) return name;
            return title + " (" + name + ")";
        }
    }
}
