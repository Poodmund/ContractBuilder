using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using Expansions.Missions;
using Expansions.Missions.Editor;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // The Contract Builder's own node types. They hold contract-level data (rewards, offer
    // requirements...) for the converter and do nothing when a graph runs as a mission.
    //
    // Each class is paired with an MEBASICNODE in GameData/ContractBuilder/Nodes, and the value
    // keys written in Save() are read by ContractBuilder.Core.ContractNodes.
    // Every field must also be listed under SAP_PARAMETERS in that cfg to appear in the editor.
    // =====================================================================================

    /// <summary>Contract prestige. Contract Configurator accepts a list, so the combined choices write two values.</summary>
    public enum PrestigeChoice { Any, Trivial, Significant, Exceptional, TrivialOrSignificant, SignificantOrExceptional }

    /// <summary>Contract Configurator's body-progress requirement types (class names minus "Requirement").</summary>
    public enum BodyMilestone
    {
        Orbit, Landing, FlyBy, Escape, SplashDown, SurfaceEVA, Rendezvous, Docking,
        ReturnFromFlyBy, ReturnFromOrbit, ReturnFromSurface, BaseConstruction,
    }

    /// <summary>KSC facilities, named as KSP's SpaceCenterFacility enum (which Contract Configurator parses).</summary>
    public enum KscFacility
    {
        LaunchPad, Runway, VehicleAssemblyBuilding, SpaceplaneHangar, TrackingStation,
        AstronautComplex, MissionControl, ResearchAndDevelopment, Administration,
    }

    /// <summary>Whether a body milestone must have been reached with or without crew (CC's checkType).</summary>
    public enum CrewCheck { Any, Manned, Unmanned }

    /// <summary>What the "Tech Researched" node checks.</summary>
    public enum TechCheck { TechNode, PartResearched, PartPurchased, PartModule, PartModuleType }

    /// <summary>What the contract node checks: completed (CompleteContract) or currently active (AcceptContract).</summary>
    public enum OtherContractState { Completed, CurrentlyActive }

    /// <summary>How "Contract" requirement identifies the other contract(s).</summary>
    public enum ContractMatch { ByName, ByTag }

    /// <summary>
    /// Contract Configurator's checkOnActiveContract. "Default" writes nothing and keeps CC's default for
    /// that requirement type (on for Contract and Facility requirements, off for the rest).
    /// </summary>
    public enum ActiveCheck { Default, KeepChecking, OnlyWhenOffered }

    /// <summary>Kerbal traits (Any = no trait filter).</summary>
    public enum KerbalTrait { Any, Pilot, Engineer, Scientist, Tourist }

    /// <summary>Contract Configurator's Expansion requirement values (Serenity = Breaking Ground).</summary>
    public enum ExpansionChoice { MakingHistory, BreakingGround }

    /// <summary>What the "Can Research Tech" node checks.</summary>
    public enum ResearchCheck { TechNode, Part }

    /// <summary>One-off career records Contract Configurator can require.</summary>
    public enum CareerRecord { FirstLaunch, ReachSpace, AltitudeRecord, Spacewalk, RunwayLanding, KSCLanding, FirstCrewToSurvive }

    /// <summary>Contract Configurator's disableOnStateChange for one objective.</summary>
    public enum LockChoice { Default, LockWhenComplete, KeepUpdating }

    /// <summary>How a Requirement Group combines its members.</summary>
    public enum GroupMode { AllOf, AnyOf, AtLeast, AtMost }

    /// <summary>Shared behaviour: no effect when fired, invariant-culture number storage.</summary>
    public abstract class ContractNodeModule : ActionModule
    {
        /// <summary>Items for body dropdowns (see BodyChoices).</summary>
        public List<MEGUIDropDownItem> BodyItems() { return BodyChoices.Items(false); }
        public List<MEGUIDropDownItem> BodyItemsWithNone() { return BodyChoices.Items(true); }

        public override IEnumerator Fire()
        {
            yield break;
        }

        protected static void Write(ConfigNode node, string key, double value)
        {
            node.AddValue(key, value.ToString("R", CultureInfo.InvariantCulture));
        }

        protected static void Read(ConfigNode node, string key, ref float value)
        {
            string s = node.GetValue(key);
            float parsed;
            if (s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed)) value = parsed;
        }

        protected static void Read(ConfigNode node, string key, ref int value)
        {
            string s = node.GetValue(key);
            int parsed;
            if (s != null && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) value = parsed;
        }

        protected static void ReadText(ConfigNode node, string key, ref string value)
        {
            string s = node.GetValue(key);
            if (s != null) value = s;
        }
    }

    // -------------------------------------------------------------------------------------
    // Contract Settings
    // -------------------------------------------------------------------------------------

    /// <summary>
    /// The Contract Configurator contract group the contract belongs to. Without this node, contracts go in the
    /// Contract Builder's own group.
    /// </summary>
    public class ActionContractGroup : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Group name", Tooltip = "Letters, digits and _ (e.g. MunProgram). Contracts with the same group name share the group.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "ContractBuilder")]
        public string groupName = "ContractBuilder";

        [MEGUI_InputField(guiName = "Display name", Tooltip = "The group's name in Contract Configurator's windows (empty = the group name).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Contract Builder")]
        public string displayName = "Contract Builder";

        [MEGUI_InputField(guiName = "Agency (optional)", Tooltip = "Default agency for the group's contracts, as in Agents.cfg. Empty: Jebediah Kerman's Junkyard and Spacecraft Parts Co. A contract's own agency (Contract Settings) overrides it.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string agent = "";

        [MEGUI_InputField(guiName = "Max. completions (0 = no limit)", Tooltip = "How many contracts of the whole group can ever be completed.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCompletions = 0;

        [MEGUI_InputField(guiName = "Max. at once (0 = no limit)", Tooltip = "How many contracts of the whole group can be offered or active at the same time.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxSimultaneous = 0;

        [MEGUI_InputField(guiName = "Folder in GameData", Tooltip = "Where the group's contracts are exported, inside GameData (e.g. MyContractPack/Contracts). Each contract gets its own folder in it, and the group file goes there too. Use your pack's own folder when you plan to share the contracts, and keep this layout when you do: vessels spawned by the contract are found by their path. Default: ContractBuilder/Contracts.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "ContractBuilder/Contracts")]
        public string exportFolder = "ContractBuilder/Contracts";

        public override void Awake() { base.Awake(); title = "Contract Group"; }
        public override string GetInfo() { return "The contract group this contract belongs to. Share the group's file along with the contract."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("groupName", groupName ?? "");
            node.AddValue("displayName", displayName ?? "");
            node.AddValue("agent", agent ?? "");
            node.AddValue("maxCompletions", maxCompletions.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxSimultaneous", maxSimultaneous.ToString(CultureInfo.InvariantCulture));
            node.AddValue("exportFolder", exportFolder ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "exportFolder", ref exportFolder);
            ReadText(node, "groupName", ref groupName);
            ReadText(node, "displayName", ref displayName);
            ReadText(node, "agent", ref agent);
            Read(node, "maxCompletions", ref maxCompletions);
            Read(node, "maxSimultaneous", ref maxSimultaneous);
        }
    }

    public class ActionContractSettings : ContractNodeModule
    {
        // --- Rewards and penalties ---
        [MEGUI_InputField(guiName = "Reward: funds", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10000")]
        public float rewardFunds = 10000;

        [MEGUI_InputField(guiName = "Reward: science", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float rewardScience = 0;

        [MEGUI_InputField(guiName = "Reward: reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "5")]
        public float rewardReputation = 5;

        [MEGUI_InputField(guiName = "Advance funds (on accept)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float advanceFunds = 0;

        [MEGUI_InputField(guiName = "Penalty: funds", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float failureFunds = 0;

        [MEGUI_InputField(guiName = "Penalty: reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "5")]
        public float failureReputation = 5;

        // --- Offering ---
        [MEGUI_Checkbox(guiName = "Repeatable", Tooltip = "Off: the contract can be completed once. On: it can be offered again after completion.", resetValue = "false")]
        public bool repeatable = false;

        [MEGUI_InputField(guiName = "Repeat limit (0 = unlimited)", Tooltip = "Only used when Repeatable is on: how many times the contract can be completed in total.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCompletions = 0;

        [MEGUI_InputField(guiName = "Max offered/active at once", Tooltip = "How many copies of this contract can be offered or active at the same time (0 = no limit).", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int maxSimultaneous = 1;

        [MEGUI_Dropdown(guiName = "Prestige", canBePinned = false, resetValue = "Any")]
        public PrestigeChoice prestige = PrestigeChoice.Any;

        [MEGUI_InputField(guiName = "Offer expires after at least (days)", Tooltip = "0 = Contract Configurator's default (5 days).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minExpiryDays = 0;

        [MEGUI_InputField(guiName = "Offer expires after at most (days)", Tooltip = "0 = Contract Configurator's default (100 days).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxExpiryDays = 0;

        [MEGUI_Checkbox(guiName = "Can be declined", resetValue = "true")]
        public bool declinable = true;

        [MEGUI_Checkbox(guiName = "Accept automatically", Tooltip = "The contract is accepted as soon as it is offered (it never shows up as an offer).", resetValue = "false")]
        public bool autoAccept = false;

        // --- Once accepted ---
        [MEGUI_InputField(guiName = "Deadline (days, 0 = none)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float deadlineDays = 0;

        [MEGUI_Checkbox(guiName = "Can be cancelled", resetValue = "true")]
        public bool cancellable = true;

        // --- Presentation ---
        [MEGUI_InputField(guiName = "Agency (optional)", Tooltip = "Agency name as in Agents.cfg. Empty: Jebediah Kerman's Junkyard and Spacecraft Parts Co.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string agent = "";

        [MEGUI_Dropdown(guiName = "Target body (optional)", Tooltip = "The contract's main celestial body. Affects reward scaling and how the contract is grouped.", canBePinned = false, SetDropDownItems = "BodyItemsWithNone", resetValue = "None")]
        public string targetBody = "";

        [MEGUI_TextArea(guiName = "Description", Tooltip = "The contract's main text in Mission Control (empty = the project's briefing, if any).", resetValue = "")]
        public string contractDescription = "";

        [MEGUI_InputField(guiName = "Generic title (optional)", Tooltip = "Only for titles that use variables (@/name): the title shown before the variables are worked out, e.g. in Mission Control's list of contracts you can't take yet. Empty: the title with each variable replaced by its 'wording when unknown'.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string genericTitle = "";

        [MEGUI_TextArea(guiName = "Generic description (optional)", Tooltip = "As Generic title, for the description.", resetValue = "")]
        public string genericDescription = "";

        [MEGUI_InputField(guiName = "Synopsis (empty = automatic)", Tooltip = "The one-line summary shown under the title.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string synopsis = "";

        [MEGUI_TextArea(guiName = "Completion message (empty = automatic)", resetValue = "")]
        public string completedMessage = "";

        [MEGUI_TextArea(guiName = "Notes", Tooltip = "Extra text shown in the contract's details.", resetValue = "")]
        public string notes = "";

        [MEGUI_InputField(guiName = "Tag (optional)", Tooltip = "A label other contracts can check for with the 'Contract' requirement (by tag).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string contractTag = ""; // saved as "tag" (a field named tag would hide Unity's Component.tag)

        [MEGUI_InputField(guiName = "Sort key (optional)", Tooltip = "Mission Control lists contracts by this instead of their title.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string sortKey = "";

        public override void Awake()
        {
            base.Awake();
            title = "Contract Settings";
        }

        public override string GetInfo()
        {
            return "Rewards, penalties, offering and text settings for this contract.";
        }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            Write(node, "rewardFunds", rewardFunds);
            Write(node, "rewardScience", rewardScience);
            Write(node, "rewardReputation", rewardReputation);
            Write(node, "advanceFunds", advanceFunds);
            Write(node, "failureFunds", failureFunds);
            Write(node, "failureReputation", failureReputation);
            node.AddValue("repeatable", repeatable);
            node.AddValue("maxCompletions", maxCompletions.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxSimultaneous", maxSimultaneous.ToString(CultureInfo.InvariantCulture));
            node.AddValue("prestige", prestige.ToString());
            Write(node, "minExpiryDays", minExpiryDays);
            Write(node, "maxExpiryDays", maxExpiryDays);
            node.AddValue("declinable", declinable);
            node.AddValue("autoAccept", autoAccept);
            Write(node, "deadlineDays", deadlineDays);
            node.AddValue("cancellable", cancellable);
            node.AddValue("agent", agent ?? "");
            node.AddValue("targetBody", targetBody ?? "");
            node.AddValue("description", contractDescription ?? "");
            node.AddValue("genericTitle", genericTitle ?? "");
            node.AddValue("genericDescription", genericDescription ?? "");
            node.AddValue("synopsis", synopsis ?? "");
            node.AddValue("completedMessage", completedMessage ?? "");
            node.AddValue("notes", notes ?? "");
            node.AddValue("tag", contractTag ?? "");
            node.AddValue("sortKey", sortKey ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Read(node, "rewardFunds", ref rewardFunds);
            Read(node, "rewardScience", ref rewardScience);
            Read(node, "rewardReputation", ref rewardReputation);
            Read(node, "advanceFunds", ref advanceFunds);
            Read(node, "failureFunds", ref failureFunds);
            Read(node, "failureReputation", ref failureReputation);
            node.TryGetValue("repeatable", ref repeatable);
            Read(node, "maxCompletions", ref maxCompletions);
            Read(node, "maxSimultaneous", ref maxSimultaneous);
            node.TryGetEnum<PrestigeChoice>("prestige", ref prestige, PrestigeChoice.Any);
            Read(node, "minExpiryDays", ref minExpiryDays);
            Read(node, "maxExpiryDays", ref maxExpiryDays);
            node.TryGetValue("declinable", ref declinable);
            node.TryGetValue("autoAccept", ref autoAccept);
            Read(node, "deadlineDays", ref deadlineDays);
            node.TryGetValue("cancellable", ref cancellable);
            ReadText(node, "agent", ref agent);
            ReadText(node, "targetBody", ref targetBody);
            ReadText(node, "description", ref contractDescription);
            ReadText(node, "genericTitle", ref genericTitle);
            ReadText(node, "genericDescription", ref genericDescription);
            ReadText(node, "synopsis", ref synopsis);
            ReadText(node, "completedMessage", ref completedMessage);
            ReadText(node, "notes", ref notes);
            ReadText(node, "tag", ref contractTag);
            ReadText(node, "sortKey", ref sortKey);
        }
    }

    // -------------------------------------------------------------------------------------
    // Requirements (when the contract may be offered)
    // -------------------------------------------------------------------------------------

    /// <summary>Options every Contract Configurator requirement has: a custom title and checkOnActiveContract.</summary>
    public abstract class RequirementNodeModule : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Custom text (optional)", Tooltip = "Replaces the requirement's text in Mission Control.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string requirementTitle = "";

        [MEGUI_InputField(guiName = "Part of group (optional)", Tooltip = "The name of a Requirement Group node. Leave empty for a normal requirement (all of them must be met).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string inGroup = "";

        [MEGUI_Dropdown(guiName = "Check while active", Tooltip = "Keep checking after the contract is accepted (the contract fails if the requirement stops being met), or only when it is offered.", canBePinned = false, resetValue = "Default")]
        public ActiveCheck checkWhileActive = ActiveCheck.Default;

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("requirementTitle", requirementTitle ?? "");
            node.AddValue("inGroup", inGroup ?? "");
            node.AddValue("checkWhileActive", checkWhileActive.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "requirementTitle", ref requirementTitle);
            ReadText(node, "inGroup", ref inGroup);
            node.TryGetEnum<ActiveCheck>("checkWhileActive", ref checkWhileActive, ActiveCheck.Default);
        }
    }

    /// <summary>A requirement type Contract Configurator lets you invert ("offer only when this is NOT met").</summary>
    public abstract class InvertibleRequirementNodeModule : RequirementNodeModule
    {
        [MEGUI_Checkbox(guiName = "Invert (offer only when NOT met)", resetValue = "false")]
        public bool invert = false;

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("invert", invert);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetValue("invert", ref invert);
        }
    }

    public class ActionRequireTech : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Check", canBePinned = false, Tooltip = "Tech node researched, a part's tech researched, a part purchased, or any part with a module (type) researched.", resetValue = "TechNode")]
        public TechCheck check = TechCheck.TechNode;

        [MEGUI_InputField(guiName = "ID(s)", Tooltip = "Tech node ID (e.g. basicRocketry), part name (e.g. mk1pod.v2) or module name (e.g. ModuleDockingNode). Separate several with commas: all must be met.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string tech = "";

        public override void Awake() { base.Awake(); title = "Requires: Tech Researched"; }
        public override string GetInfo() { return "Only offer this contract once a tech node, part or part module has been researched."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("check", check.ToString());
            node.AddValue("tech", tech ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<TechCheck>("check", ref check, TechCheck.TechNode);
            ReadText(node, "tech", ref tech);
        }
    }

    public class ActionRequireContract : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Contract must be", canBePinned = false, resetValue = "Completed")]
        public OtherContractState state = OtherContractState.Completed;

        [MEGUI_Dropdown(guiName = "Find contract", canBePinned = false, Tooltip = "By its internal name, or by the tag set in its Contract Settings (any contract with that tag counts).", resetValue = "ByName")]
        public ContractMatch matchBy = ContractMatch.ByName;

        [MEGUI_InputField(guiName = "Contract name / tag", Tooltip = "The contract's internal name, e.g. CB_FirstOrbit, or a tag.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string contractType = "";

        [MEGUI_InputField(guiName = "Times completed (at least)", Tooltip = "Only for 'Completed'.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "Times completed (at most, 0 = no limit)", Tooltip = "Only for 'Completed'.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        [MEGUI_InputField(guiName = "Wait after completion (days)", Tooltip = "Only for 'Completed': offer this contract only once this many days have passed since that contract was completed.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float cooldownDays = 0;

        public override void Awake() { base.Awake(); title = "Requires: Contract"; }
        public override string GetInfo() { return "Only offer this contract after another contract has been completed, or while one is active."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("state", state.ToString());
            node.AddValue("matchBy", matchBy.ToString());
            node.AddValue("contractType", contractType ?? "");
            node.AddValue("minCount", minCount.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxCount", maxCount.ToString(CultureInfo.InvariantCulture));
            Write(node, "cooldownDays", cooldownDays);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<OtherContractState>("state", ref state, OtherContractState.Completed);
            node.TryGetEnum<ContractMatch>("matchBy", ref matchBy, ContractMatch.ByName);
            ReadText(node, "contractType", ref contractType);
            Read(node, "minCount", ref minCount);
            Read(node, "maxCount", ref maxCount);
            Read(node, "cooldownDays", ref cooldownDays);
        }
    }

    public class ActionRequireBodyProgress : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Milestone", canBePinned = false, resetValue = "Orbit")]
        public BodyMilestone progress = BodyMilestone.Orbit;

        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Crew", canBePinned = false, Tooltip = "Whether the milestone must have been reached by a crewed or uncrewed vessel.", resetValue = "Any")]
        public CrewCheck crew = CrewCheck.Any;

        public override void Awake() { base.Awake(); title = "Requires: Body Milestone"; }
        public override string GetInfo() { return "Only offer this contract once a milestone (orbit, landing...) has been reached at a body."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("progress", progress.ToString());
            node.AddValue("body", body ?? "");
            node.AddValue("crew", crew.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<BodyMilestone>("progress", ref progress, BodyMilestone.Orbit);
            ReadText(node, "body", ref body);
            node.TryGetEnum<CrewCheck>("crew", ref crew, CrewCheck.Any);
        }
    }

    // Contract Configurator doesn't allow inverting the Reputation, Funds or Facility requirements.

    public class ActionRequireReputation : RequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Minimum reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "-1000")]
        public float minReputation = -1000;

        [MEGUI_InputField(guiName = "Maximum reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "1000")]
        public float maxReputation = 1000;

        public override void Awake() { base.Awake(); title = "Requires: Reputation"; }
        public override string GetInfo() { return "Only offer this contract while reputation is within a range."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            Write(node, "minReputation", minReputation);
            Write(node, "maxReputation", maxReputation);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Read(node, "minReputation", ref minReputation);
            Read(node, "maxReputation", ref maxReputation);
        }
    }

    public class ActionRequireFunds : RequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Minimum funds", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minFunds = 0;

        [MEGUI_InputField(guiName = "Maximum funds (0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxFunds = 0;

        public override void Awake() { base.Awake(); title = "Requires: Funds"; }
        public override string GetInfo() { return "Only offer this contract while the player's funds are within a range."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            Write(node, "minFunds", minFunds);
            Write(node, "maxFunds", maxFunds);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Read(node, "minFunds", ref minFunds);
            Read(node, "maxFunds", ref maxFunds);
        }
    }

    public class ActionRequireScience : InvertibleRequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Minimum science", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float minScience = 0;

        [MEGUI_InputField(guiName = "Maximum science (0 = no limit)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float maxScience = 0;

        public override void Awake() { base.Awake(); title = "Requires: Science"; }
        public override string GetInfo() { return "Only offer this contract while the player's science is within a range."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            Write(node, "minScience", minScience);
            Write(node, "maxScience", maxScience);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Read(node, "minScience", ref minScience);
            Read(node, "maxScience", ref maxScience);
        }
    }

    public class ActionRequireFacility : RequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Facility", canBePinned = false, resetValue = "LaunchPad")]
        public KscFacility facility = KscFacility.LaunchPad;

        [MEGUI_InputField(guiName = "Minimum level (1-3)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "2")]
        public int minLevel = 2;

        [MEGUI_InputField(guiName = "Maximum level (1-3, 0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxLevel = 0;

        public override void Awake() { base.Awake(); title = "Requires: Facility Level"; }
        public override string GetInfo() { return "Only offer this contract while a KSC facility's level is within a range."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("facility", facility.ToString());
            node.AddValue("minLevel", minLevel.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxLevel", maxLevel.ToString(CultureInfo.InvariantCulture));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<KscFacility>("facility", ref facility, KscFacility.LaunchPad);
            Read(node, "minLevel", ref minLevel);
            Read(node, "maxLevel", ref maxLevel);
        }
    }

    public class ActionRequireAstronaut : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        [MEGUI_InputField(guiName = "Minimum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int minExperience = 0;

        [MEGUI_InputField(guiName = "Maximum experience level (0-5)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "5")]
        public int maxExperience = 5;

        [MEGUI_InputField(guiName = "At least this many kerbals", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "At most this many (0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        public override void Awake() { base.Awake(); title = "Requires: Astronauts"; }
        public override string GetInfo() { return "Only offer this contract when the Astronaut Complex has enough kerbals of a trait and experience level."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("trait", trait.ToString());
            node.AddValue("minExperience", minExperience.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxExperience", maxExperience.ToString(CultureInfo.InvariantCulture));
            node.AddValue("minCount", minCount.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxCount", maxCount.ToString(CultureInfo.InvariantCulture));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            Read(node, "minExperience", ref minExperience);
            Read(node, "maxExperience", ref maxExperience);
            Read(node, "minCount", ref minCount);
            Read(node, "maxCount", ref maxCount);
        }
    }

    public class ActionRequireExpansion : RequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Expansion", canBePinned = false, resetValue = "MakingHistory")]
        public ExpansionChoice expansion = ExpansionChoice.MakingHistory;

        public override void Awake() { base.Awake(); title = "Requires: Expansion"; }
        public override string GetInfo() { return "Only offer this contract to players who own a DLC."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("expansion", expansion.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<ExpansionChoice>("expansion", ref expansion, ExpansionChoice.MakingHistory); }
    }

    public class ActionRequireCanResearch : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Check", canBePinned = false, resetValue = "TechNode")]
        public ResearchCheck check = ResearchCheck.TechNode;

        [MEGUI_InputField(guiName = "ID(s)", Tooltip = "Tech node ID(s) or part name(s), separated by commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string ids = "";

        public override void Awake() { base.Awake(); title = "Requires: Can Research"; }
        public override string GetInfo() { return "Only offer this contract when a tech node (or a part's tech) is available to research next, i.e. its prerequisites are done."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("check", check.ToString()); node.AddValue("ids", ids ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<ResearchCheck>("check", ref check, ResearchCheck.TechNode); ReadText(node, "ids", ref ids); }
    }

    public class ActionRequireRecord : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Record", canBePinned = false, resetValue = "FirstLaunch")]
        public CareerRecord record = CareerRecord.FirstLaunch;

        [MEGUI_InputField(guiName = "Altitude (m, Altitude Record only)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10000")]
        public float minAltitude = 10000;

        public override void Awake() { base.Awake(); title = "Requires: Career Record"; }
        public override string GetInfo() { return "Only offer this contract once a career milestone (first launch, reaching space, an altitude record...) has been achieved."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("record", record.ToString()); Write(node, "minAltitude", minAltitude); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetEnum<CareerRecord>("record", ref record, CareerRecord.FirstLaunch); Read(node, "minAltitude", ref minAltitude); }
    }

    public class ActionRequireOrbitalSurvey : InvertibleRequirementNodeModule
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Mun")]
        public string body = "Mun";

        public override void Awake() { base.Awake(); title = "Requires: Orbital Survey"; }
        public override string GetInfo() { return "Only offer this contract once an orbital (resource) survey of a body has been done."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("body", body ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "body", ref body); }
    }

    public class ActionRequireValidVessel : InvertibleRequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Vessel key", Tooltip = "The key another contract stored a vessel under (its 'define' name), e.g. a station built by an earlier contract.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string vessel = "";

        public override void Awake() { base.Awake(); title = "Requires: Vessel Exists"; }
        public override string GetInfo() { return "Only offer this contract while a vessel stored by another contract still exists."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vessel", vessel ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); ReadText(node, "vessel", ref vessel); }
    }

    public enum VesselSource { ThisContract, EarlierContract }

    /// <summary>
    /// Names a vessel the contract tracks, e.g. one satellite of a network or a station. It then appears in
    /// every vessel picker; objectives about it are grouped under that name (Contract Configurator's
    /// define/vessel), so several separate vessels can be told apart.
    /// </summary>
    public class ActionContractVessel : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Vessel name", Tooltip = "Shown in vessel pickers and the contract. Contract Configurator shares vessel names between contracts, so a later contract can refer to this vessel by the same name.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Vessel 1")]
        public string vesselName = "Vessel 1";

        [MEGUI_Dropdown(guiName = "Identified by", canBePinned = false, Tooltip = "This contract: the first vessel to complete an objective about it becomes this vessel. An earlier contract: a vessel another contract already named (the contract is only offered while it exists).", resetValue = "ThisContract")]
        public VesselSource source = VesselSource.ThisContract;

        [MEGUI_Checkbox(guiName = "Different from the other contract vessels", Tooltip = "On: one craft can't count as two of this contract's vessels.", resetValue = "true")]
        public bool distinct = true;

        public override void Awake() { base.Awake(); title = "Contract Vessel"; }
        public override string GetInfo() { return "A vessel this contract tracks by name. Pick it in any objective's vessel picker."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("vesselName", vesselName ?? "");
            node.AddValue("source", source.ToString());
            node.AddValue("distinct", distinct);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "vesselName", ref vesselName);
            node.TryGetEnum<VesselSource>("source", ref source, VesselSource.ThisContract);
            node.TryGetValue("distinct", ref distinct);
        }
    }

    /// <summary>Combines requirements whose "Part of group" names this group (and can itself be part of another group).</summary>
    public class ActionRequirementGroup : RequirementNodeModule
    {
        [MEGUI_InputField(guiName = "Group name", Tooltip = "Type this name into the 'Part of group' field of each requirement that belongs to this group.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Group1")]
        public string groupName = "Group1";

        [MEGUI_Dropdown(guiName = "Met when", canBePinned = false, resetValue = "AnyOf")]
        public GroupMode mode = GroupMode.AnyOf;

        [MEGUI_InputField(guiName = "Count (At least / At most)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int count = 1;

        [MEGUI_Checkbox(guiName = "Invert (All of / Any of only)", resetValue = "false")]
        public bool invert = false;

        public override void Awake() { base.Awake(); title = "Requirement Group"; }
        public override string GetInfo() { return "Groups requirements: offer when all, any, at least or at most N of them are met."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("groupName", groupName ?? "");
            node.AddValue("mode", mode.ToString());
            node.AddValue("count", count.ToString(CultureInfo.InvariantCulture));
            node.AddValue("invert", invert);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "groupName", ref groupName);
            node.TryGetEnum<GroupMode>("mode", ref mode, GroupMode.AnyOf);
            Read(node, "count", ref count);
            node.TryGetValue("invert", ref invert);
        }
    }

    // -------------------------------------------------------------------------------------
    // Objective Options (docked onto an objective node)
    // -------------------------------------------------------------------------------------

    public class ActionObjectiveOptions : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Objective text (optional)", Tooltip = "Replaces the objective's text in the contract.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string objectiveTitle = "";

        [MEGUI_TextArea(guiName = "Notes", Tooltip = "Extra text shown under the objective.", resetValue = "")]
        public string notes = "";

        [MEGUI_TextArea(guiName = "Message when completed", resetValue = "")]
        public string completedMessage = "";

        [MEGUI_InputField(guiName = "Reward: funds", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float rewardFunds = 0;

        [MEGUI_InputField(guiName = "Reward: science", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float rewardScience = 0;

        [MEGUI_InputField(guiName = "Reward: reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float rewardReputation = 0;

        [MEGUI_InputField(guiName = "Penalty: funds", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float failureFunds = 0;

        [MEGUI_InputField(guiName = "Penalty: reputation", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float failureReputation = 0;

        [MEGUI_Checkbox(guiName = "Optional", Tooltip = "The contract can be completed without this objective (it still pays its own rewards).", resetValue = "false")]
        public bool optional = false;

        [MEGUI_Checkbox(guiName = "Hidden until completed", resetValue = "false")]
        public bool hidden = false;

        [MEGUI_Checkbox(guiName = "Hide sub-objectives", Tooltip = "Show only this objective's text, not the details inside it.", resetValue = "false")]
        public bool hideChildren = false;

        [MEGUI_Dropdown(guiName = "Once complete", canBePinned = false, Tooltip = "Lock the objective when it completes, or keep re-checking it (it can become incomplete again). Default uses Contract Configurator's choice for that objective type.", resetValue = "Default")]
        public LockChoice lockWhenComplete = LockChoice.Default;

        [MEGUI_Checkbox(guiName = "Sub-objectives in order", Tooltip = "The objectives inside this one must be completed in order.", resetValue = "false")]
        public bool completeInSequence = false;

        public override void Awake() { base.Awake(); title = "Objective Options"; }
        public override string GetInfo() { return "Dock onto an objective to give it its own text, rewards and penalties, or make it optional or hidden."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("objectiveTitle", objectiveTitle ?? "");
            node.AddValue("notes", notes ?? "");
            node.AddValue("completedMessage", completedMessage ?? "");
            Write(node, "rewardFunds", rewardFunds);
            Write(node, "rewardScience", rewardScience);
            Write(node, "rewardReputation", rewardReputation);
            Write(node, "failureFunds", failureFunds);
            Write(node, "failureReputation", failureReputation);
            node.AddValue("optional", optional);
            node.AddValue("hidden", hidden);
            node.AddValue("hideChildren", hideChildren);
            node.AddValue("lockWhenComplete", lockWhenComplete.ToString());
            node.AddValue("completeInSequence", completeInSequence);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "objectiveTitle", ref objectiveTitle);
            ReadText(node, "notes", ref notes);
            ReadText(node, "completedMessage", ref completedMessage);
            Read(node, "rewardFunds", ref rewardFunds);
            Read(node, "rewardScience", ref rewardScience);
            Read(node, "rewardReputation", ref rewardReputation);
            Read(node, "failureFunds", ref failureFunds);
            Read(node, "failureReputation", ref failureReputation);
            node.TryGetValue("optional", ref optional);
            node.TryGetValue("hidden", ref hidden);
            node.TryGetValue("hideChildren", ref hideChildren);
            node.TryGetEnum<LockChoice>("lockWhenComplete", ref lockWhenComplete, LockChoice.Default);
            node.TryGetValue("completeInSequence", ref completeInSequence);
        }
    }
}
