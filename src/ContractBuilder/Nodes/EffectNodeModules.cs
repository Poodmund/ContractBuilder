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
    public enum PassengerType { Tourist, Crew, Applicant, Unowned }
    public enum ExperimentalUntil { ContractEnds, Never }
    public enum DialogPosition { Left, Center, Right }
    public enum DialogPicture { None, Instructor, NamedKerbal, CrewMember, RandomKerbal, Image }
    public enum DialogInstructor { Gene, Wernher, Gus, Mortimer, Walt, Linus, Jeb, Bill, Bob, Val }
    public enum DialogAnimation { None, Idle, LookAround, Sigh, Wonder, ThumbsUp, NodA, NodB, SmileA, SmileB, Disappointed, DisagreeA, DisagreeB, DisagreeC, Sad }
    public enum DialogColour { Default, White, Grey, Yellow, Orange, Red, Green, KSPGreen, Blue, Cyan }
    public enum KerbalGender { Male, Female }
    public enum GeneratedOrbitType { EQUATORIAL, POLAR, STATIONARY, SYNCHRONOUS, KOLNIYA, TUNDRA, RANDOM, EXPRESSION }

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

        [MEGUI_Checkbox(guiName = "Whenever the contract ends", Tooltip = "On: happens when the contract ends in any way (completed, failed, cancelled or expired), wherever the node is placed. Off: happens where it's placed.", resetValue = "false")]
        public bool whenContractEnds = false;

        protected override string NodeTitle { get { return "Change Kerbal Type"; } }
        public override string GetInfo() { return "Turns kerbals into crew, tourists or applicants, or changes their trait (e.g. a rescued tourist joins the crew)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("kerbals", kerbals ?? "");
            node.AddValue("kerbalType", kerbalType.ToString());
            node.AddValue("trait", trait.ToString());
            node.AddValue("whenContractEnds", whenContractEnds);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "kerbals", ref kerbals);
            node.TryGetEnum<KerbalTypeChoice>("kerbalType", ref kerbalType, KerbalTypeChoice.Crew);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            node.TryGetValue("whenContractEnds", ref whenContractEnds);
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

        [MEGUI_Checkbox(guiName = "Whenever the contract ends", Tooltip = "On: happens when the contract ends in any way (completed, failed, cancelled or expired), wherever the node is placed. Off: happens where it's placed.", resetValue = "false")]
        public bool whenContractEnds = false;

        protected override string NodeTitle { get { return "Destroy Vessel"; } }
        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "vesselID") return "Vessel: " + ContractVessels.Label(vesselID);
            return base.GetNodeBodyParameterString(field);
        }
        public override string GetInfo() { return "Removes a vessel spawned by the contract, a Contract Vessel or a Vessel variable's vessel."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vesselID", vesselID); node.AddValue("whenContractEnds", whenContractEnds); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("vesselID", ref vesselID); node.TryGetValue("whenContractEnds", ref whenContractEnds); }
    }

    public class ActionCBVesselOwnership : ContractEffect
    {
        [MEGUI_VesselSelect(guiName = "Vessel", resetValue = "0")]
        public uint vesselID;

        [MEGUI_Checkbox(guiName = "Player owns it", Tooltip = "On: the vessel becomes the player's. Off: it becomes an unowned vessel.", resetValue = "true")]
        public bool owned = true;

        [MEGUI_Checkbox(guiName = "Whenever the contract ends", Tooltip = "On: happens when the contract ends in any way (completed, failed, cancelled or expired), wherever the node is placed. Off: happens where it's placed.", resetValue = "false")]
        public bool whenContractEnds = false;

        protected override string NodeTitle { get { return "Change Vessel Ownership"; } }
        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "vesselID") return "Vessel: " + ContractVessels.Label(vesselID);
            return base.GetNodeBodyParameterString(field);
        }
        public override string GetInfo() { return "Gives a vessel to the player, or takes it away."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("vesselID", vesselID); node.AddValue("owned", owned); node.AddValue("whenContractEnds", whenContractEnds); }
        public override void Load(ConfigNode node) { base.Load(node); node.TryGetValue("vesselID", ref vesselID); node.TryGetValue("owned", ref owned); node.TryGetValue("whenContractEnds", ref whenContractEnds); }
    }

    public class ActionCBCopyCraft : ContractEffect
    {
        [MEGUI_InputField(guiName = "Craft file", Tooltip = "Path inside GameData, e.g. MyMod/Ships/Probe.craft", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string url = "";

        [MEGUI_Dropdown(guiName = "Copy to", canBePinned = false, resetValue = "VAB")]
        public CraftKind craftType = CraftKind.VAB;

        [MEGUI_Checkbox(guiName = "Whenever the contract ends", Tooltip = "On: happens when the contract ends in any way (completed, failed, cancelled or expired), wherever the node is placed. Off: happens where it's placed.", resetValue = "false")]
        public bool whenContractEnds = false;

        protected override string NodeTitle { get { return "Give Craft File"; } }
        public override string GetInfo() { return "Copies a craft file into the player's save, so they can launch it."; }

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("url", url ?? ""); node.AddValue("craftType", craftType.ToString()); node.AddValue("whenContractEnds", whenContractEnds); }
        public override void Load(ConfigNode node) { base.Load(node); Num.ReadText(node, "url", ref url); node.TryGetEnum<CraftKind>("craftType", ref craftType, CraftKind.VAB); node.TryGetValue("whenContractEnds", ref whenContractEnds); }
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

    /// <summary>
    /// A Contract Configurator dialog box: title, position and size, a picture (an instructor, a Kerbal's portrait or an
    /// image) beside the text, and an optional second block of text below.
    /// </summary>
    public class ActionCBDialogBox : ContractEffect
    {
        [MEGUI_InputField(guiName = "Title", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string boxTitle = "";

        [MEGUI_Dropdown(guiName = "Title colour", canBePinned = false, Tooltip = "Also used for the name under the picture.", resetValue = "Default")]
        public DialogColour titleColour = DialogColour.Default;

        [MEGUI_Dropdown(guiName = "Position", canBePinned = false, resetValue = "Center")]
        public DialogPosition position = DialogPosition.Center;

        [MEGUI_InputField(guiName = "Width (0.1-1 of the screen)", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0.5")]
        public float width = 0.5f;

        [MEGUI_InputField(guiName = "Height (0 = fit the text)", Tooltip = "0.1-1 of the screen, or 0 to fit the contents.", ContentType = MEGUI_Control.InputContentType.DecimalNumber, resetValue = "0")]
        public float height = 0f;

        [MEGUI_Dropdown(guiName = "Picture", canBePinned = false, Tooltip = "Shown beside the text. Instructor: Gene, Wernher... animated. NamedKerbal: a Kerbal's portrait by name. CrewMember: one of the crew of the vessel in flight. RandomKerbal: a made-up Kerbal. Image: a picture file in GameData.", resetValue = "None")]
        public DialogPicture picture = DialogPicture.None;

        [MEGUI_Dropdown(guiName = "Instructor", canBePinned = false, resetValue = "Gene")]
        public DialogInstructor instructor = DialogInstructor.Gene;

        [MEGUI_Dropdown(guiName = "Instructor animation", canBePinned = false, Tooltip = "None: the instructor's usual idle animations.", resetValue = "None")]
        public DialogAnimation animation = DialogAnimation.None;

        [MEGUI_InputField(guiName = "Kerbal name", Tooltip = "e.g. Jebediah Kerman, or a Kerbal the contract spawns.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbalName = "";

        [MEGUI_InputField(guiName = "Crew member (1 = first)", Tooltip = "Which of the active vessel's crew.", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "1")]
        public int crewMember = 1;

        [MEGUI_Dropdown(guiName = "Random Kerbal's gender", canBePinned = false, resetValue = "Male")]
        public KerbalGender gender = KerbalGender.Male;

        [MEGUI_InputField(guiName = "Image file", Tooltip = "Path inside GameData without the extension, e.g. MyPack/Images/station.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string imageUrl = "";

        [MEGUI_InputField(guiName = "Name under the picture", Tooltip = "Optional. Instructor: replaces the instructor's name. Image: a caption. Kerbals show their own name.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string characterName = "";

        [MEGUI_Checkbox(guiName = "Show the name", Tooltip = "Show the instructor's or Kerbal's name under the picture.", resetValue = "true")]
        public bool showName = true;

        [MEGUI_TextArea(guiName = "Text", resetValue = "")]
        public string text = "";

        [MEGUI_Dropdown(guiName = "Text colour", canBePinned = false, resetValue = "Default")]
        public DialogColour textColour = DialogColour.Default;

        [MEGUI_InputField(guiName = "Font size", ContentType = MEGUI_Control.InputContentType.IntegerNumber, resetValue = "20")]
        public int fontSize = 20;

        [MEGUI_TextArea(guiName = "More text (below, full width)", Tooltip = "Optional: a second block of text under the picture and text.", resetValue = "")]
        public string moreText = "";

        protected override string NodeTitle { get { return "Dialog Box"; } }
        public override string GetInfo() { return "Shows a dialog box: a title, a picture (instructor, Kerbal or image) and text, positioned and sized as you like."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("boxTitle", boxTitle ?? "");
            node.AddValue("titleColour", titleColour.ToString());
            node.AddValue("position", position.ToString());
            node.AddValue("width", Num.S(width));
            node.AddValue("height", Num.S(height));
            node.AddValue("picture", picture.ToString());
            node.AddValue("instructor", instructor.ToString());
            node.AddValue("animation", animation.ToString());
            node.AddValue("kerbalName", kerbalName ?? "");
            node.AddValue("crewMember", Num.S(crewMember));
            node.AddValue("gender", gender.ToString());
            node.AddValue("imageUrl", imageUrl ?? "");
            node.AddValue("characterName", characterName ?? "");
            node.AddValue("showName", showName);
            // Line breaks as \n, like the stock Dialog Message (a config value can't hold a line break)
            node.AddValue("text", (text ?? "").Replace("\n", "\\n"));
            node.AddValue("textColour", textColour.ToString());
            node.AddValue("fontSize", Num.S(fontSize));
            node.AddValue("moreText", (moreText ?? "").Replace("\n", "\\n"));
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "boxTitle", ref boxTitle);
            node.TryGetEnum<DialogColour>("titleColour", ref titleColour, DialogColour.Default);
            node.TryGetEnum<DialogPosition>("position", ref position, DialogPosition.Center);
            Num.Read(node, "width", ref width);
            Num.Read(node, "height", ref height);
            node.TryGetEnum<DialogPicture>("picture", ref picture, DialogPicture.None);
            node.TryGetEnum<DialogInstructor>("instructor", ref instructor, DialogInstructor.Gene);
            node.TryGetEnum<DialogAnimation>("animation", ref animation, DialogAnimation.None);
            Num.ReadText(node, "kerbalName", ref kerbalName);
            Num.Read(node, "crewMember", ref crewMember);
            node.TryGetEnum<KerbalGender>("gender", ref gender, KerbalGender.Male);
            Num.ReadText(node, "imageUrl", ref imageUrl);
            Num.ReadText(node, "characterName", ref characterName);
            node.TryGetValue("showName", ref showName);
            Num.ReadText(node, "text", ref text);
            text = text.Replace("\\n", "\n");
            node.TryGetEnum<DialogColour>("textColour", ref textColour, DialogColour.Default);
            Num.Read(node, "fontSize", ref fontSize);
            Num.ReadText(node, "moreText", ref moreText);
            moreText = moreText.Replace("\\n", "\n");
        }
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
        [MEGUI_InputField(guiName = "Number of passengers", Tooltip = "A whole number. For tourists with no trait or names, an expression works too, e.g. Random(1, 4).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "2")]
        public string count = "2";

        [MEGUI_Dropdown(guiName = "Passenger type", canBePinned = false, Tooltip = "Tourist, Crew (they can fly), Applicant (in the Astronaut Complex's applicants) or Unowned.", resetValue = "Tourist")]
        public PassengerType kerbalType = PassengerType.Tourist;

        [MEGUI_Dropdown(guiName = "Trait", canBePinned = false, resetValue = "Any")]
        public KerbalTrait trait = KerbalTrait.Any;

        [MEGUI_InputField(guiName = "Names (optional)", Tooltip = "Separate several with commas. Empty = random names.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string names = "";

        [MEGUI_InputField(guiName = "Kerbals from a variable (optional)", Tooltip = "A Kerbal variable, or a list of Kerbals in Custom Config DATA, e.g. @/tourists. Its Kerbals are the passengers, instead of the number, trait and names above.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string kerbals = "";

        [MEGUI_Checkbox(guiName = "Remove them afterwards", Tooltip = "The passengers leave the roster when the contract ends.", resetValue = "true")]
        public bool removePassengers = true;

        protected override string NodeTitle { get { return "Carry Passengers"; } }
        public override string GetInfo() { return "The contract creates passengers when accepted; this objective is met when they are on board the vessel."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("count", count ?? "");
            node.AddValue("kerbalType", kerbalType.ToString());
            node.AddValue("trait", trait.ToString());
            node.AddValue("names", names ?? "");
            node.AddValue("kerbals", kerbals ?? "");
            node.AddValue("removePassengers", removePassengers);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "count", ref count);
            node.TryGetEnum<PassengerType>("kerbalType", ref kerbalType, PassengerType.Tourist);
            node.TryGetEnum<KerbalTrait>("trait", ref trait, KerbalTrait.Any);
            Num.ReadText(node, "names", ref names);
            Num.ReadText(node, "kerbals", ref kerbals);
            node.TryGetValue("removePassengers", ref removePassengers);
        }
    }

    /// <summary>Contract Configurator's RecoverKerbal for the passengers of a Carry Passengers node.</summary>
    public class TestCBRecoverPassengers : ContractObjective
    {
        [MEGUI_NodeSelect(guiName = "Passengers of", Tooltip = "The Carry Passengers node whose passengers must be recovered.")]
        public System.Guid passengersNode = System.Guid.Empty;

        public override string GetNodeBodyParameterString(BaseAPField field)
        {
            if (field != null && field.name == "passengersNode") return "Passengers of: " + NodeLabels.Title(passengersNode);
            return base.GetNodeBodyParameterString(field);
        }

        protected override string NodeTitle { get { return "Recover Passengers"; } }
        public override string GetInfo() { return "The passengers of a Carry Passengers node are recovered at home (e.g. at the end of a tour)."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("passengersNode", passengersNode.ToString());
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            passengersNode = Num.ReadGuid(node, "passengersNode");
        }
    }

    public class TestCBGeneratedOrbit : ContractVesselObjective
    {
        [MEGUI_Dropdown(guiName = "Celestial body", canBePinned = false, SetDropDownItems = "BodyItems", resetValue = "Kerbin")]
        public string body = "Kerbin";

        [MEGUI_Dropdown(guiName = "Orbit type", canBePinned = false, Tooltip = "EQUATORIAL to RANDOM: Contract Configurator generates an orbit of that type for each offer. EXPRESSION: the orbit is worked out from the expression below.", resetValue = "EQUATORIAL")]
        public GeneratedOrbitType orbitType = GeneratedOrbitType.EQUATORIAL;

        [MEGUI_InputField(guiName = "Orbit (expression)", Tooltip = "A Contract Configurator expression that gives an orbit, e.g. @/relay.Orbit() for a vessel variable's orbit, or CreateOrbit([sma, eccentricity, inclination, LAN, argument of periapsis, mean anomaly, epoch], body).", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "")]
        public string orbitExpression = "";

        [MEGUI_InputField(guiName = "Altitude spread (0-1)", Tooltip = "How far the generated altitude can vary (Contract Configurator's altitudeFactor). A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0.8")]
        public string altitudeFactor = "0.8";

        [MEGUI_InputField(guiName = "Inclination spread (0-1)", Tooltip = "How far the generated inclination can vary (Contract Configurator's inclinationFactor). A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0.8")]
        public string inclinationFactor = "0.8";

        [MEGUI_InputField(guiName = "Eccentricity", Tooltip = "The generated orbit's eccentricity. A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "0")]
        public string eccentricity = "0";

        [MEGUI_InputField(guiName = "Allowed deviation (%)", Tooltip = "How far the vessel's orbit may be from the one it must reach. A number or an expression.", ContentType = MEGUI_Control.InputContentType.Standard, resetValue = "10")]
        public string deviationWindow = "10";

        protected override string NodeTitle { get { return "Reach Generated Orbit"; } }
        public override string GetInfo() { return "Contract Configurator generates an orbit of a type (equatorial, polar, Molniya...) for each contract offer, or works it out from an expression; the vessel must reach it."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            node.AddValue("body", body ?? "");
            node.AddValue("orbitType", orbitType.ToString());
            node.AddValue("orbitExpression", orbitExpression ?? "");
            node.AddValue("altitudeFactor", altitudeFactor ?? "");
            node.AddValue("inclinationFactor", inclinationFactor ?? "");
            node.AddValue("eccentricity", eccentricity ?? "");
            node.AddValue("deviationWindow", deviationWindow ?? "");
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            Num.ReadText(node, "body", ref body);
            node.TryGetEnum<GeneratedOrbitType>("orbitType", ref orbitType, GeneratedOrbitType.EQUATORIAL);
            Num.ReadText(node, "orbitExpression", ref orbitExpression);
            ReadNumberOrExpression(node, "altitudeFactor", ref altitudeFactor);
            ReadNumberOrExpression(node, "inclinationFactor", ref inclinationFactor);
            ReadNumberOrExpression(node, "eccentricity", ref eccentricity);
            ReadNumberOrExpression(node, "deviationWindow", ref deviationWindow);
        }

        /// <summary>A number or an expression; numbers saved by older versions (e.g. 0.800000011920929) are tidied.</summary>
        private static void ReadNumberOrExpression(ConfigNode node, string key, ref string value)
        {
            string s = node.GetValue(key);
            if (s == null) return;
            float f;
            value = float.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)
                ? f.ToString(System.Globalization.CultureInfo.InvariantCulture) : s;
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

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("count", Num.S(count)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "count", ref count); }
    }

    /// <summary>
    /// None Of: a rule, not a step. It counts as done straight away and fails the contract if any branch is
    /// completed (CC: None).
    /// </summary>
    public class ActionCBNoneOf : LogicGroupEffect
    {
        protected override string NodeTitle { get { return "None Of"; } }
        public override string GetInfo() { return "Fails the contract if any of the branches after this node is completed. The node they lead to follows straight away."; }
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

        public override void Save(ConfigNode node) { base.Save(node); node.AddValue("count", Num.S(count)); }
        public override void Load(ConfigNode node) { base.Load(node); Num.Read(node, "count", ref count); }
    }
}
