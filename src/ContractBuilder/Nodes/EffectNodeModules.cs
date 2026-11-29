using System.Collections.Generic;
using System.Collections;
using Expansions.Missions;
using Expansions.Missions.Editor;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Contract Builder effect nodes (Contract Configurator behaviours) and the two objectives
    // that come with a behaviour (Carry Passengers, Reach Generated Orbit).
    //
    // Effect nodes work like stock action nodes: they happen where they sit in the graph - on
    // acceptance (Start node), when the objective before them completes, or at a success or
    // failure End node. Paired with the Effect*.cfg / objective cfgs; read by MissionConverter.
    // =====================================================================================

    public enum CraftKind { VAB, SPH, SubAssembly }
    public enum KerbalTypeChoice { Crew, Tourist, Applicant, Unowned }
    public enum PassengerType { Tourist, Crew }
    public enum ExperimentalUntil { ContractEnds, Never }
    public enum GeneratedOrbitType { EQUATORIAL, POLAR, STATIONARY, SYNCHRONOUS, KOLNIYA, TUNDRA, RANDOM }

    /// <summary>An effect: no mission behaviour, export only.</summary>
    public abstract class ContractEffect : ActionModule
    {
        protected abstract string NodeTitle { get; }
        public override void Awake() { base.Awake(); title = NodeTitle; }
        public override IEnumerator Fire() { yield break; }
    }

    public class ActionCBUnlockPart : ContractEffect
    {
        [MEGUI_InputField(guiName = "Part name(s)", Tooltip = "e.g. mk1pod.v2; separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string parts = "";

        [MEGUI_Checkbox(guiName = "Also research its tech", resetValue = "true")]
        public bool unlockTech = true;

        protected override string NodeTitle { get { return "Unlock Part"; } }
        public override string GetInfo() { return "Gives the player parts when the contract is completed."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("parts", parts ?? ""); node.AddValue("unlockTech", unlockTech); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "parts", ref parts); node.TryGetValue("unlockTech", ref unlockTech); }
    }

    public class ActionCBUnlockTech : ContractEffect
    {
        [MEGUI_InputField(guiName = "Tech node ID(s)", Tooltip = "e.g. advRocketry; separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string techs = "";

        protected override string NodeTitle { get { return "Unlock Tech"; } }
        public override string GetInfo() { return "Researches tech nodes for free when the contract is completed."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("techs", techs ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "techs", ref techs); }
    }

    public class ActionCBExperimentalPart : ContractEffect
    {
        [MEGUI_InputField(guiName = "Part name(s)", Tooltip = "Lent to the player as an experimental part; separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string parts = "";

        [MEGUI_Dropdown(guiName = "Taken back", canBePinned = false, resetValue = "ContractEnds")]
        public ExperimentalUntil until = ExperimentalUntil.ContractEnds;

        protected override string NodeTitle { get { return "Experimental Part"; } }
        public override string GetInfo() { return "Lends the player a part they haven't researched, from this point until the contract ends."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("parts", parts ?? ""); node.AddValue("until", until.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "parts", ref parts); node.TryGetEnum<ExperimentalUntil>("until", ref until, ExperimentalUntil.ContractEnds); }
    }

    public class ActionCBAwardExperience : ContractEffect
    {
        [MEGUI_InputField(guiName = "Experience points", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int experience = 1;

        [MEGUI_InputField(guiName = "Kerbal name(s) (optional)", Tooltip = "Leave empty to award the crew of the vessel that completed the objective before this node.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbals = "";

        [MEGUI_Checkbox(guiName = "Award immediately", Tooltip = "Off: awarded when the contract is completed.", resetValue = "false")]
        public bool awardImmediately = false;

        protected override string NodeTitle { get { return "Award Experience"; } }
        public override string GetInfo() { return "Gives kerbals experience points."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("experience", Num.S(experience));
            node.AddValue("kerbals", kerbals ?? "");
            node.AddValue("awardImmediately", awardImmediately);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.Read(node, "experience", ref experience);
            Num.ReadText(node, "kerbals", ref kerbals);
            node.TryGetValue("awardImmediately", ref awardImmediately);
        }
    }

    public class ActionCBChangeKerbalType : ContractEffect
    {
        [MEGUI_InputField(guiName = "Kerbal name(s)", Tooltip = "Separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbals = "";

        [MEGUI_Dropdown(guiName = "New type", canBePinned = false, resetValue = "Crew")]
        public KerbalTypeChoice kerbalType = KerbalTypeChoice.Crew;

        [MEGUI_Dropdown(guiName = "New trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        protected override string NodeTitle { get { return "Change Kerbal Type"; } }
        public override string GetInfo() { return "Turns kerbals into crew, tourists or applicants, or changes their trait (e.g. a rescued tourist joins the crew)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("kerbals", kerbals ?? "");
            node.AddValue("kerbalType", kerbalType.ToString());
            node.AddValue("trait", trait.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "kerbals", ref kerbals);
            node.TryGetEnum<KerbalTypeChoice>("kerbalType", ref kerbalType, KerbalTypeChoice.Crew);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
        }
    }

    public class ActionCBRemoveKerbal : ContractEffect
    {
        [MEGUI_InputField(guiName = "Kerbal name(s)", Tooltip = "Separate several with commas.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbals = "";

        protected override string NodeTitle { get { return "Remove Kerbal"; } }
        public override string GetInfo() { return "Removes kerbals from the game when the contract ends (e.g. kerbals spawned for it)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("kerbals", kerbals ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "kerbals", ref kerbals); }
    }

    public class ActionCBDestroyVessel : ContractEffect
    {
        [MEGUI_VesselSelect(guiName = "Vessel", resetValue = "0")]
        public uint vesselID;

        protected override string NodeTitle { get { return "Destroy Vessel"; } }
        public override string GetInfo() { return "Removes a vessel spawned by the contract."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vesselID", vesselID); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("vesselID", ref vesselID); }
    }

    public class ActionCBVesselOwnership : ContractEffect
    {
        [MEGUI_VesselSelect(guiName = "Vessel", resetValue = "0")]
        public uint vesselID;

        [MEGUI_Checkbox(guiName = "Player owns it", Tooltip = "On: the vessel becomes the player's. Off: it becomes an unowned vessel.", resetValue = "true")]
        public bool owned = true;

        protected override string NodeTitle { get { return "Change Vessel Ownership"; } }
        public override string GetInfo() { return "Gives a vessel to the player, or takes it away."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vesselID", vesselID); node.AddValue("owned", owned); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("vesselID", ref vesselID); node.TryGetValue("owned", ref owned); }
    }

    public class ActionCBCopyCraft : ContractEffect
    {
        [MEGUI_InputField(guiName = "Craft file", Tooltip = "Path inside GameData, e.g. MyMod/Ships/Probe.craft", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string url = "";

        [MEGUI_Dropdown(guiName = "Copy to", canBePinned = false, resetValue = "VAB")]
        public CraftKind craftType = CraftKind.VAB;

        protected override string NodeTitle { get { return "Give Craft File"; } }
        public override string GetInfo() { return "Copies a craft file into the player's save, so they can launch it."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("url", url ?? ""); node.AddValue("craftType", craftType.ToString()); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "url", ref url); node.TryGetEnum<CraftKind>("craftType", ref craftType, CraftKind.VAB); }
    }

    public class ActionCBMail : ContractEffect
    {
        [MEGUI_InputField(guiName = "Subject", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string subject = "";

        [MEGUI_TextArea(guiName = "Message", resetValue = "")]
        public string message = "";

        protected override string NodeTitle { get { return "Message Inbox"; } }
        public override string GetInfo() { return "Puts a message in the player's message inbox (instead of a pop-up dialog)."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("subject", subject ?? ""); node.AddValue("message", message ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "subject", ref subject); Num.ReadText(node, "message", ref message); }
    }

    public class ActionCBCutScene : ContractEffect
    {
        [MEGUI_InputField(guiName = "Cut scene file", Tooltip = "Path inside GameData to a Contract Configurator cut scene definition (.cfg).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string url = "";

        protected override string NodeTitle { get { return "Play Cut Scene"; } }
        public override string GetInfo() { return "Plays a Contract Configurator cut scene."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("url", url ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "url", ref url); }
    }

    // ---------------------------------------------------------------- objectives with a behaviour

    public class TestCBCarryPassengers : ContractVesselObjective
    {
        [MEGUI_InputField(guiName = "Number of passengers", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "2")]
        public int count = 2;

        [MEGUI_Dropdown(guiName = "Passenger type", canBePinned = false, resetValue = "Tourist")]
        public PassengerType kerbalType = PassengerType.Tourist;

        [MEGUI_Dropdown(guiName = "Trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        [MEGUI_InputField(guiName = "Names (optional)", Tooltip = "Separate several with commas. Empty = random names.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string names = "";

        [MEGUI_Checkbox(guiName = "Remove them afterwards", Tooltip = "The passengers leave the roster when the contract ends.", resetValue = "true")]
        public bool removePassengers = true;

        protected override string NodeTitle { get { return "Carry Passengers"; } }
        public override string GetInfo() { return "The contract creates passengers when accepted; this objective is met when they are on board the vessel."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("count", Num.S(count));
            node.AddValue("kerbalType", kerbalType.ToString());
            node.AddValue("trait", trait.ToString());
            node.AddValue("names", names ?? "");
            node.AddValue("removePassengers", removePassengers);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.Read(node, "count", ref count);
            node.TryGetEnum<PassengerType>("kerbalType", ref kerbalType, PassengerType.Tourist);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            Num.ReadText(node, "names", ref names);
            node.TryGetValue("removePassengers", ref removePassengers);
        }
    }

    public class TestCBGeneratedOrbit : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Orbit type", canBePinned = false, resetValue = "EQUATORIAL")]
        public GeneratedOrbitType orbitType = GeneratedOrbitType.EQUATORIAL;

        [MEGUI_InputField(guiName = "Altitude spread (0-1)", Tooltip = "How far the generated altitude can vary (Contract Configurator's altitudeFactor).", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0.8")]
        public float altitudeFactor = 0.8f;

        [MEGUI_InputField(guiName = "Inclination spread (0-1)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0.8")]
        public float inclinationFactor = 0.8f;

        [MEGUI_InputField(guiName = "Eccentricity", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float eccentricity = 0;

        [MEGUI_InputField(guiName = "Allowed deviation (%)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "10")]
        public float deviationWindow = 10;

        protected override string NodeTitle { get { return "Reach Generated Orbit"; } }
        public override string GetInfo() { return "Contract Configurator generates an orbit of a type (equatorial, polar, Molniya...) for each contract offer; the vessel must reach it."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("orbitType", orbitType.ToString());
            node.AddValue("altitudeFactor", Num.S(altitudeFactor));
            node.AddValue("inclinationFactor", Num.S(inclinationFactor));
            node.AddValue("eccentricity", Num.S(eccentricity));
            node.AddValue("deviationWindow", Num.S(deviationWindow));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<GeneratedOrbitType>("orbitType", ref orbitType, GeneratedOrbitType.EQUATORIAL);
            Num.Read(node, "altitudeFactor", ref altitudeFactor);
            Num.Read(node, "inclinationFactor", ref inclinationFactor);
            Num.Read(node, "eccentricity", ref eccentricity);
            Num.Read(node, "deviationWindow", ref deviationWindow);
        }
    }

    /// <summary>
    /// Base for the logic-group flow nodes: every arrow out of the node starts a branch, the branches must all
    /// lead to the same next node, and that node (with everything after it) is in order again.
    /// </summary>
    public abstract class LogicGroupEffect : ContractEffect
    {
        [MEGUI_InputField(guiName = "Text in the contract (optional)", Tooltip = "Replaces the group's default line in the contract.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string blockTitle = "";

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("blockTitle", blockTitle ?? ""); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "blockTitle", ref blockTitle); }
    }

    /// <summary>Logic group whose branches can be required to be done by one vessel.</summary>
    public abstract class VesselLogicGroupEffect : LogicGroupEffect
    {
        [MEGUI_Checkbox(guiName = "Same vessel for all", Tooltip = "On: one vessel must complete the branches (e.g. a Grand Tour), and later steps continue with that vessel. Off: any vessel can complete each branch.", resetValue = "true")]
        public bool sameVessel = true;

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("sameVessel", sameVessel); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("sameVessel", ref sameVessel); }
    }

    /// <summary>All Of: every branch must be completed, in any order (CC: All, or one VesselParameterGroup).</summary>
    public class ActionCBAllAnyOrder : VesselLogicGroupEffect
    {
        protected override string NodeTitle { get { return "All Of"; } }
        public override string GetInfo() { return "Every branch after this node must be completed, in any order, before the node they all lead to."; }
    }

    /// <summary>Any Of: completing one branch is enough (CC: Any).</summary>
    public class ActionCBAnyOf : VesselLogicGroupEffect
    {
        protected override string NodeTitle { get { return "Any Of"; } }
        public override string GetInfo() { return "Completing any one branch after this node is enough to move on to the node they all lead to."; }
    }

    /// <summary>At Least N: N branches must be completed, in any order (CC: AtLeast).</summary>
    public class ActionCBAtLeast : VesselLogicGroupEffect
    {
        [MEGUI_InputField(guiName = "How many branches", Tooltip = "Branches that must be completed (at least 1, and no more than the number of branches).", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "2")]
        public int count = 2;

        protected override string NodeTitle { get { return "At Least N"; } }
        public override string GetInfo() { return "At least N of the branches after this node must be completed, in any order."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("count", count); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "count", ref count); }
    }

    /// <summary>
    /// At Most N: a limit, not a step. It counts as done straight away and fails the contract if more than
    /// N branches are completed (CC: AtMost).
    /// </summary>
    public class ActionCBAtMost : LogicGroupEffect
    {
        [MEGUI_InputField(guiName = "Most branches allowed", Tooltip = "Completing more branches than this fails the contract (0 = none of them may happen).", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int count = 1;

        protected override string NodeTitle { get { return "At Most N"; } }
        public override string GetInfo() { return "Fails the contract if more than N of the branches after this node are completed. The node they lead to follows straight away."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("count", count); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "count", ref count); }
    }
}
