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
    public enum TechCheck { TechNode, PartResearched, PartPurchased, PartModule, PartModuleType, PartModulePurchased, PartModuleTypePurchased }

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

    /// <summary>When the actions docked onto an objective happen.</summary>
    public enum DockedActionsWhen { Completed, Fails }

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

        // (shorthands for the Num helpers that every node uses to save and load its fields)
        protected static void Write(ConfigNode node, string key, int value) { node.AddValue(key, Num.S(value)); }
        protected static void Write(ConfigNode node, string key, float value) { node.AddValue(key, Num.S(value)); }
        protected static void Write(ConfigNode node, string key, double value) { node.AddValue(key, Num.S(value)); }
        protected static void Read(ConfigNode node, string key, ref float value) { Num.Read(node, key, ref value); }
        protected static void Read(ConfigNode node, string key, ref int value) { Num.Read(node, key, ref value); }
        protected static void ReadText(ConfigNode node, string key, ref string value) { Num.ReadText(node, key, ref value); }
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

        [MEGUI_InputField(guiName = "Parent group (optional)", Tooltip = "Put this group inside another group (letters, digits and _): the parent's limits then cover this group's contracts too, e.g. a Space Program parent over Mun and Duna groups. The parent is defined by any contract whose own Contract Group has that name, in the same Folder in GameData.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string parentGroup = "";

        [MEGUI_InputField(guiName = "Display name", Tooltip = "The group's name in Contract Configurator's windows (empty = the group name).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Contract Builder")]
        public string displayName = "Contract Builder";

        [MEGUI_InputField(guiName = "Agency (optional)", Tooltip = "Default agency for the group's contracts, as in Agents.cfg. Empty: Jebediah Kerman's Junkyard and Spacecraft Parts Co. A contract's own agency (Contract Settings) overrides it.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string agent = "";

        [MEGUI_InputField(guiName = "Max. completions (0 = no limit)", Tooltip = "How many contracts of the whole group can ever be completed.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCompletions = 0;

        [MEGUI_InputField(guiName = "Max. at once (0 = no limit)", Tooltip = "How many contracts of the whole group can be offered or active at the same time.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxSimultaneous = 0;

        [MEGUI_InputField(guiName = "Folder in GameData", Tooltip = "Where the group's contracts are exported, inside GameData (e.g. MyContractPack/Contracts). Each contract gets its own folder in it, and the group file goes there too. Use your pack's own folder when you plan to share the contracts, and keep this layout when you do: vessels spawned by the contract are found by their path. Default: ContractBuilder/Contracts.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "ContractBuilder/Contracts")]
        public string exportFolder = Core.ContractNodes.DefaultExportFolder;

        [MEGUI_InputField(guiName = "Loading-screen tips (optional)", Tooltip = "Tips shown on KSP's loading screen while this group is installed. Separate several tips with |. Stock style: Capitalised Words Followed By An Ellipsis...", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string tips = "";

        [MEGUI_Checkbox(guiName = "Turn off all stock contracts", Tooltip = "While this group is installed, KSP's own contracts (part tests, satellites, stations, tourism, world firsts...) aren't offered, and offered or active ones are withdrawn. For career packs that replace the stock contracts.", resetValue = "false")]
        public bool disableStockContracts = false;

        [MEGUI_InputField(guiName = "Also turn off (contract types)", Tooltip = "Other contract types to turn off while this group is installed, separated by commas: stock class names (e.g. PartTest, TourismContract), another mod's contract classes, or Contract Configurator contract names.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string disabledContractTypes = "";

        public override void Awake() { base.Awake(); title = "Contract Group"; }
        public override string GetInfo() { return "The contract group this contract belongs to. Share the group's file along with the contract."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("groupName", groupName ?? "");
            node.AddValue("parentGroup", parentGroup ?? "");
            node.AddValue("displayName", displayName ?? "");
            node.AddValue("agent", agent ?? "");
            node.AddValue("maxCompletions", maxCompletions.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxSimultaneous", maxSimultaneous.ToString(CultureInfo.InvariantCulture));
            node.AddValue("exportFolder", exportFolder ?? "");
            node.AddValue("tips", tips ?? "");
            node.AddValue("disableStockContracts", disableStockContracts);
            node.AddValue("disabledContractTypes", disabledContractTypes ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "exportFolder", ref exportFolder);
            ReadText(node, "groupName", ref groupName);
            ReadText(node, "parentGroup", ref parentGroup);
            ReadText(node, "displayName", ref displayName);
            ReadText(node, "agent", ref agent);
            Read(node, "maxCompletions", ref maxCompletions);
            Read(node, "maxSimultaneous", ref maxSimultaneous);
            ReadText(node, "tips", ref tips);
            node.TryGetValue("disableStockContracts", ref disableStockContracts);
            ReadText(node, "disabledContractTypes", ref disabledContractTypes);
        }
    }

    public class ActionContractSettings : ContractNodeModule
    {
        // --- Rewards and penalties ---
        [MEGUI_InputField(guiName = "Reward: funds", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "10000")]
        public string rewardFunds = "10000";

        [MEGUI_InputField(guiName = "Reward: science", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string rewardScience = "0";

        [MEGUI_InputField(guiName = "Reward: reputation", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "5")]
        public string rewardReputation = "5";

        [MEGUI_InputField(guiName = "Advance funds (on accept)", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string advanceFunds = "0";

        [MEGUI_InputField(guiName = "Penalty: funds", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string failureFunds = "0";

        [MEGUI_InputField(guiName = "Penalty: reputation", Tooltip = "A number, or a Number/WholeNumber variable's name, or an expression using variables (e.g. payment * 2).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "5")]
        public string failureReputation = "5";

        // --- Offering ---
        [MEGUI_Checkbox(guiName = "Repeatable", Tooltip = "Off: the contract can be completed once. On: it can be offered again after completion.", resetValue = "false")]
        public bool repeatable = false;

        [MEGUI_InputField(guiName = "Repeat limit (0 = unlimited)", Tooltip = "How many times the contract can be completed in total.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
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

        [MEGUI_Checkbox(guiName = "Show steps one at a time", Tooltip = "Objectives connected in order are hidden until they're the next one to do, so the player discovers the contract step by step.", resetValue = "false")]
        public bool oneStepAtATime = false;

        // --- Presentation ---
        [MEGUI_InputField(guiName = "Contract name (optional)", Tooltip = "The contract type's name in Contract Configurator, exported as CB_name (letters and digits). Other contracts' Contract requirements refer to it by this name. Empty: made from the project's title. Renaming a contract that has been played makes it a new contract type.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string contractName = "";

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

        [MEGUI_Dropdown(guiName = "Generated story: theme", canBePinned = false, SetDropDownItems = "StoryThemeItems", Tooltip = "Only used when there's no description (and no project briefing): KSP then writes a three-sentence story, like stock contracts, from the agency and this theme (CollectScience, Satellite, Station, Tourism...). None: general sentences only.", resetValue = "None")]
        public string subject = "";

        [MEGUI_InputField(guiName = "Generated story: topic", Tooltip = "Used by some themes' sentences, usually a place or project, e.g. 'the Mun' in \"the [Topic] project\" or \"send a Kerbal to [Topic]\".", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string topic = "";

        /// <summary>The story themes KSP's text generator knows (STORY_DEF entries, mods' included), for the generated description.</summary>
        public List<MEGUIDropDownItem> StoryThemeItems()
        {
            var list = new List<MEGUIDropDownItem> { new MEGUIDropDownItem("None", null, "None (general sentences)") };
            var themes = new SortedDictionary<string, bool>(System.StringComparer.OrdinalIgnoreCase);
            try
            {
                var defs = GameDatabase.Instance != null ? GameDatabase.Instance.GetConfigNodes("STORY_DEF") : null;
                if (defs != null)
                {
                    foreach (var def in defs)
                    {
                        for (int i = 0; i < def.nodes.Count; i++)
                        {
                            var section = def.nodes[i];
                            for (int j = 0; j < section.values.Count; j++)
                            {
                                string name = section.values[j].name;
                                if (!string.IsNullOrEmpty(name) && name != "Generic") themes[name] = true;
                            }
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                UnityEngine.Debug.LogWarning("[ContractBuilder] Couldn't read the story themes: " + e.Message);
            }
            if (themes.Count == 0)
            {
                foreach (var t in new[] { "ARM", "Base", "CollectScience", "CometSample", "Exploration", "ISRU", "PartTest", "PlantFlag",
                                          "RecoverAsset", "Satellite", "Station", "Survey", "Tourism" }) themes[t] = true;
            }
            if (!string.IsNullOrEmpty(subject) && !themes.ContainsKey(subject))
                list.Add(new MEGUIDropDownItem(subject, subject, subject + " (not found)"));
            foreach (var t in themes.Keys) list.Add(new MEGUIDropDownItem(t, t, t));
            return list;
        }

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
            node.AddValue("rewardFunds", rewardFunds ?? "");
            node.AddValue("rewardScience", rewardScience ?? "");
            node.AddValue("rewardReputation", rewardReputation ?? "");
            node.AddValue("advanceFunds", advanceFunds ?? "");
            node.AddValue("failureFunds", failureFunds ?? "");
            node.AddValue("failureReputation", failureReputation ?? "");
            node.AddValue("repeatable", repeatable);
            node.AddValue("maxCompletions", maxCompletions.ToString(CultureInfo.InvariantCulture));
            node.AddValue("maxSimultaneous", maxSimultaneous.ToString(CultureInfo.InvariantCulture));
            node.AddValue("prestige", prestige.ToString());
            Write(node, "minExpiryDays", minExpiryDays);
            Write(node, "maxExpiryDays", maxExpiryDays);
            node.AddValue("declinable", declinable);
            node.AddValue("autoAccept", autoAccept);
            node.AddValue("oneStepAtATime", oneStepAtATime);
            Write(node, "deadlineDays", deadlineDays);
            node.AddValue("cancellable", cancellable);
            node.AddValue("contractName", contractName ?? "");
            node.AddValue("agent", agent ?? "");
            node.AddValue("targetBody", targetBody ?? "");
            node.AddValue("description", contractDescription ?? "");
            node.AddValue("genericTitle", genericTitle ?? "");
            node.AddValue("genericDescription", genericDescription ?? "");
            node.AddValue("synopsis", synopsis ?? "");
            node.AddValue("topic", topic ?? "");
            node.AddValue("subject", subject ?? "");
            node.AddValue("completedMessage", completedMessage ?? "");
            node.AddValue("notes", notes ?? "");
            node.AddValue("tag", contractTag ?? "");
            node.AddValue("sortKey", sortKey ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "rewardFunds", ref rewardFunds);
            ReadText(node, "rewardScience", ref rewardScience);
            ReadText(node, "rewardReputation", ref rewardReputation);
            ReadText(node, "advanceFunds", ref advanceFunds);
            ReadText(node, "failureFunds", ref failureFunds);
            ReadText(node, "failureReputation", ref failureReputation);
            node.TryGetValue("repeatable", ref repeatable);
            Read(node, "maxCompletions", ref maxCompletions);
            Read(node, "maxSimultaneous", ref maxSimultaneous);
            node.TryGetEnum<PrestigeChoice>("prestige", ref prestige, PrestigeChoice.Any);
            Read(node, "minExpiryDays", ref minExpiryDays);
            Read(node, "maxExpiryDays", ref maxExpiryDays);
            node.TryGetValue("declinable", ref declinable);
            node.TryGetValue("autoAccept", ref autoAccept);
            node.TryGetValue("oneStepAtATime", ref oneStepAtATime);
            Read(node, "deadlineDays", ref deadlineDays);
            node.TryGetValue("cancellable", ref cancellable);
            ReadText(node, "contractName", ref contractName);
            ReadText(node, "agent", ref agent);
            ReadText(node, "targetBody", ref targetBody);
            ReadText(node, "description", ref contractDescription);
            ReadText(node, "genericTitle", ref genericTitle);
            ReadText(node, "genericDescription", ref genericDescription);
            ReadText(node, "synopsis", ref synopsis);
            ReadText(node, "topic", ref topic);
            ReadText(node, "subject", ref subject);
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
        [MEGUI_Dropdown(guiName = "Check", canBePinned = false, Tooltip = "Tech node researched, a part's tech researched, a part purchased, or any part with a module (type) researched, or researched and purchased.", resetValue = "TechNode")]
        public TechCheck check = TechCheck.TechNode;

        [MEGUI_InputField(guiName = "ID(s)", Tooltip = "Tech node ID (e.g. basicRocketry), part name (e.g. mk1pod.v2), module name (e.g. ModuleDockingNode) or module type (Antenna, Battery, Dock, Generator, Grapple, Wheel). Separate several with commas: all must be met.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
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

        [MEGUI_InputField(guiName = "Times completed (at least)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int minCount = 1;

        [MEGUI_InputField(guiName = "Times completed (at most, 0 = no limit)", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int maxCount = 0;

        [MEGUI_InputField(guiName = "Wait after completion (days)", Tooltip = "Offer this contract only once this many days have passed since that contract was completed.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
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

        [MEGUI_InputField(guiName = "Altitude (m)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10000")]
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

    public enum VesselSource { ThisContract, EarlierContract, Docking }
    public enum SpawnOwner { Player, NotPlayer }
    public enum SpawnVesselType { Default, Ship, Station, Base, Lander, Rover, Probe, Relay, Plane, Debris, SpaceObject, DroppedPart, Unknown }

    /// <summary>
    /// Names a vessel the contract tracks, e.g. one satellite of a network or a station. It then appears in
    /// every vessel picker; objectives about it are grouped under that name (Contract Configurator's
    /// define/vessel), so several separate vessels can be told apart.
    /// </summary>
    /// <summary>
    /// Extra settings for a Spawn Vessel or Spawn Kerbal node (which are stock nodes, so these can't go on them):
    /// ownership, vessel type, a single part instead of a craft, a flag, random crew, a known place to spawn at,
    /// and orientation. Picks its spawn node, so it works for spawns docked to Start too.
    /// </summary>
    public class ActionCBSpawnOptions : ContractNodeModule
    {
        [MEGUI_NodeSelect(guiName = "Spawn node", Tooltip = "The Spawn Vessel or Spawn Kerbal node these options change.")]
        public System.Guid spawnNode = System.Guid.Empty;

        [MEGUI_Dropdown(guiName = "Kerbal from a variable", canBePinned = false, SetDropDownItems = "KerbalVariableItems", Tooltip = "Spawn Kerbal only: spawn this Kerbal variable's made-up Kerbal (a different one each time the contract is offered) instead of the Kerbal picked on the spawn node. Everything else in the contract that names that Kerbal (Kerbal Recovery, texts...) then uses the variable too.", resetValue = "")]
        public string kerbalVariable = "";

        [MEGUI_InputField(guiName = "Vessel name (optional)", Tooltip = "Spawn Vessel only: the spawned vessel's name, replacing the one on the spawn node (needed with Just this part on a Player Built Spawn Vessel, which is otherwise Unnamed Vessel).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string vesselName = "";

        [MEGUI_Dropdown(guiName = "Vessel belongs to", canBePinned = false, Tooltip = "Spawn Vessel only. NotPlayer: a derelict or wreck the player can't control (e.g. to rescue its crew or salvage it). Change Vessel Ownership can hand it over later.", resetValue = "Player")]
        public SpawnOwner owner = SpawnOwner.Player;

        [MEGUI_Dropdown(guiName = "Vessel type", canBePinned = false, Tooltip = "Spawn Vessel only. How it shows in the map and tracking station. Default: Ship.", resetValue = "Default")]
        public SpawnVesselType vesselType = SpawnVesselType.Default;

        [MEGUI_InputField(guiName = "Just this part (instead of the craft)", Tooltip = "Spawn Vessel only, optional: spawn a single part by name (e.g. mk1pod.v2 for a lone capsule) instead of the craft file.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string singlePart = "";

        [MEGUI_InputField(guiName = "Craft file from another mod (instead of the craft)", Tooltip = "Spawn Vessel only, optional: a .craft file inside GameData, e.g. ContractPacks/AnomalySurveyor/Monolith/Monolith.craft. It isn't copied into the contract, so the contract needs that mod installed.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string craftFile = "";

        [MEGUI_InputField(guiName = "Flag", Tooltip = "Spawn Vessel only, optional: a flag image inside GameData, e.g. Squad/Flags/default.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string flag = "";

        [MEGUI_InputField(guiName = "Extra crew with random names", Tooltip = "Spawn Vessel only: add this many made-up Kerbals to its crew. They aren't the player's until recovered (like stock rescue contracts).", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "0")]
        public int randomCrew = 0;

        [MEGUI_Dropdown(guiName = "Spawn at a known place", canBePinned = false, SetDropDownItems = "PlaceItems", Tooltip = "Landed spawns only: spawn at a named place (the KSC, Island Airfield, an anomaly...) instead of the position set on the spawn node.", resetValue = "None")]
        public string place = "";

        [MEGUI_InputField(guiName = "Offset from the place (m: x, y, z)", Tooltip = "With a known place: how far from its centre, in the place's own axes (Contract Configurator's pqsOffset), e.g. 0, 50, 0. Try small values and check in game: the axes depend on how the place is rotated.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0, 0, 0")]
        public string offset = "0, 0, 0";

        [MEGUI_InputField(guiName = "Height above the ground (m)", Tooltip = "Landed vessels: lift it this far above the terrain (e.g. to avoid clipping into a slope). 0 = on the ground.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float height = 0;

        [MEGUI_InputField(guiName = "Heading (degrees)", Tooltip = "Landed spawns: which way it faces (0 = north, 90 = east).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float heading = 0;

        [MEGUI_InputField(guiName = "Pitch (degrees)", Tooltip = "Landed vessels: tilt nose up or down.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float pitch = 0;

        [MEGUI_InputField(guiName = "Roll (degrees)", Tooltip = "Landed vessels: roll it over (e.g. 90 for a wreck on its side).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float roll = 0;

        [MEGUI_TextArea(guiName = "Contract Configurator values (advanced)", Tooltip = "One per line, key = value. Set straight on the spawn's Contract Configurator VESSEL or KERBAL when exporting, replacing what the nodes set, e.g. targetBody = @/targetBody.Parent(), ORBIT = CreateOrbit([...], 1) for an orbit worked out from an expression, or ORBIT.SMA = ... for one value of the orbit. An empty value removes the key. deferVesselCreation goes on the vessel's SpawnVessel behaviour. Import puts values here that the nodes can't hold.", resetValue = "")]
        public string ccValues = "";

        public List<MEGUIDropDownItem> KerbalVariableItems() { return EditorVariables.Items(VariableType.Kerbal, true); }

        public List<MEGUIDropDownItem> PlaceItems()
        {
            var list = new List<MEGUIDropDownItem> { new MEGUIDropDownItem("None", null, "None (the spawn node's position)") };
            list.AddRange(PlaceChoices.Items());
            return list;
        }

        public override void Awake() { base.Awake(); title = "Spawn Options"; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "spawnNode") return "Spawn node: " + NodeLabels.Title(spawnNode);
            return base.GetNodeBodyParameterString(field);
        }
        public override string GetInfo() { return "More settings for a Spawn Vessel or Spawn Kerbal node: owner, type, single part, flag, random crew, known place and orientation."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("spawnNode", spawnNode.ToString());
            node.AddValue("kerbalVariable", kerbalVariable ?? "");
            node.AddValue("vesselName", vesselName ?? "");
            node.AddValue("owner", owner.ToString());
            node.AddValue("vesselType", vesselType.ToString());
            node.AddValue("singlePart", singlePart ?? "");
            node.AddValue("craftFile", craftFile ?? "");
            node.AddValue("flag", flag ?? "");
            node.AddValue("randomCrew", randomCrew.ToString(CultureInfo.InvariantCulture));
            node.AddValue("place", place ?? "");
            node.AddValue("offset", offset ?? "");
            Write(node, "height", height);
            Write(node, "heading", heading);
            Write(node, "pitch", pitch);
            Write(node, "roll", roll);
            if (!string.IsNullOrEmpty((ccValues ?? "").Trim())) RawConfig.Save(node, ccValues, Core.ContractNodes.CcValuesNode, Core.ContractNodes.CcValuesText);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            spawnNode = Num.ReadGuid(node, "spawnNode");
            ReadText(node, "kerbalVariable", ref kerbalVariable);
            ReadText(node, "vesselName", ref vesselName);
            node.TryGetEnum<SpawnOwner>("owner", ref owner, SpawnOwner.Player);
            node.TryGetEnum<SpawnVesselType>("vesselType", ref vesselType, SpawnVesselType.Default);
            ReadText(node, "singlePart", ref singlePart);
            ReadText(node, "craftFile", ref craftFile);
            ReadText(node, "flag", ref flag);
            Read(node, "randomCrew", ref randomCrew);
            ReadText(node, "place", ref place);
            ReadText(node, "offset", ref offset);
            Read(node, "height", ref height);
            Read(node, "heading", ref heading);
            Read(node, "pitch", ref pitch);
            Read(node, "roll", ref roll);
            ccValues = RawConfig.Load(node, "", Core.ContractNodes.CcValuesNode, Core.ContractNodes.CcValuesText);
        }
    }

    public class ActionContractVessel : ContractNodeModule
    {
        [MEGUI_InputField(guiName = "Vessel name", Tooltip = "Shown in vessel pickers and the contract. Contract Configurator shares vessel names between contracts, so a later contract can refer to this vessel by the same name.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "Vessel 1")]
        public string vesselName = "Vessel 1";

        [MEGUI_Dropdown(guiName = "Identified by", canBePinned = false, Tooltip = "ThisContract: the first vessel to complete an objective about it becomes this vessel. EarlierContract: a vessel another contract already named (the contract is only offered while it exists). Docking: the vessel two vessels make when they dock in the Docking objective picked below.", resetValue = "ThisContract")]
        public VesselSource source = VesselSource.ThisContract;

        [MEGUI_NodeSelect(guiName = "Docking objective", Tooltip = "The Docking objective whose docked vessel becomes this vessel (e.g. the station after its new module docks).")]
        public System.Guid dockingNode = System.Guid.Empty;

        [MEGUI_Checkbox(guiName = "Different from the other contract vessels", Tooltip = "On: one craft can't count as two of this contract's vessels.", resetValue = "true")]
        public bool distinct = true;

        public override void Awake() { base.Awake(); title = "Contract Vessel"; }

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "dockingNode") return "Docking objective: " + NodeLabels.Title(dockingNode);
            return base.GetNodeBodyParameterString(field);
        }
        public override string GetInfo() { return "A vessel this contract tracks by name. Pick it in any objective's vessel picker."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("vesselName", vesselName ?? "");
            node.AddValue("source", source.ToString());
            node.AddValue("dockingNode", dockingNode.ToString());
            node.AddValue("distinct", distinct);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            ReadText(node, "vesselName", ref vesselName);
            node.TryGetEnum<VesselSource>("source", ref source, VesselSource.ThisContract);
            dockingNode = Num.ReadGuid(node, "dockingNode");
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

        [MEGUI_InputField(guiName = "Count", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int count = 1;

        [MEGUI_Checkbox(guiName = "Invert (offer only when NOT met)", resetValue = "false")]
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

        [MEGUI_Checkbox(guiName = "Hide the vessel line", Tooltip = "For objectives about a specific vessel: don't show the extra 'Vessel: name' line under the objective.", resetValue = "false")]
        public bool hideVesselName = false;

        [MEGUI_Dropdown(guiName = "Docked actions happen when it", canBePinned = false, Tooltip = "Completed: actions docked onto this objective happen when it's completed. Fails: they happen if it fails instead, e.g. a message when a Countdown runs out or an optional objective is missed.", resetValue = "Completed")]
        public DockedActionsWhen dockedActionsWhen = DockedActionsWhen.Completed;

        [MEGUI_Checkbox(guiName = "Hidden until it's the next step", Tooltip = "For a step in a chain (objectives connected in order): hide it until the steps before it are done.", resetValue = "false")]
        public bool hiddenUntilNext = false;

        [MEGUI_Checkbox(guiName = "Must NOT be true", Tooltip = "Turns the objective around: it's met while the objective's conditions are not, e.g. a Landed Vessel objective becomes 'not landed'. To fail the contract when something happens, connect that objective to a Fail End node instead.", resetValue = "false")]
        public bool invert = false;

        [MEGUI_InputField(guiName = "Timer: duration", Tooltip = "Time Since Node and Time Since Accepted objectives only: replaces the node's time. A plain number is seconds (90); or use whole numbers with units y, d, h, m (minutes), s, e.g. 10d, 1y, 1d 6h, 2h 30m. Days and years follow the game's calendar (6-hour Kerbin days or 24-hour Earth days), so 10d is ten days either way. Empty = the node's own time.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string timerDuration = "";

        [MEGUI_InputField(guiName = "Timer: text before it starts", Tooltip = "Time Since Node and Time Since Accepted objectives only. Shown while the timer waits for the objectives before it. Empty = Contract Configurator's text.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string timerWaitText = "";

        [MEGUI_InputField(guiName = "Timer: text while counting", Tooltip = "Time Since Node and Time Since Accepted objectives only. Shown while the time counts down. Empty = Contract Configurator's text.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string timerCountingText = "";

        [MEGUI_InputField(guiName = "Timer: text when done", Tooltip = "Time Since Node and Time Since Accepted objectives only. Shown when the time is up. Empty = Contract Configurator's text.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string timerDoneText = "";

        [MEGUI_TextArea(guiName = "Contract Configurator values (advanced)", Tooltip = "One per line, key = value. Set straight on the objective's Contract Configurator parameter when exporting, replacing what the node itself sets, e.g. minPeA = @/targetBody.AtmosphereAltitude() + 5000. Put a parameter type in front to pick which parameter, e.g. VesselParameterGroup.duration = 2d. Import puts values here that the node's own fields can't hold.", resetValue = "")]
        public string ccValues = "";

        public override void Awake() { base.Awake(); title = "Objective Options"; }
        public override string GetInfo() { return "Dock onto an objective to give it its own text, rewards and penalties, or make it optional or hidden. Also has the texts for timer objectives."; }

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
            node.AddValue("hideVesselName", hideVesselName);
            node.AddValue("hiddenUntilNext", hiddenUntilNext);
            node.AddValue("dockedActionsWhen", dockedActionsWhen.ToString());
            node.AddValue("invert", invert);
            node.AddValue("timerDuration", timerDuration ?? "");
            node.AddValue("timerWaitText", timerWaitText ?? "");
            node.AddValue("timerCountingText", timerCountingText ?? "");
            node.AddValue("timerDoneText", timerDoneText ?? "");
            if (!string.IsNullOrEmpty((ccValues ?? "").Trim())) RawConfig.Save(node, ccValues, Core.ContractNodes.CcValuesNode, Core.ContractNodes.CcValuesText);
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
            node.TryGetValue("hideVesselName", ref hideVesselName);
            node.TryGetValue("hiddenUntilNext", ref hiddenUntilNext);
            node.TryGetEnum<DockedActionsWhen>("dockedActionsWhen", ref dockedActionsWhen, DockedActionsWhen.Completed);
            node.TryGetValue("invert", ref invert);
            ReadText(node, "timerDuration", ref timerDuration);
            ReadText(node, "timerWaitText", ref timerWaitText);
            ReadText(node, "timerCountingText", ref timerCountingText);
            ReadText(node, "timerDoneText", ref timerDoneText);
            ccValues = RawConfig.Load(node, "", Core.ContractNodes.CcValuesNode, Core.ContractNodes.CcValuesText);
        }
    }
}
