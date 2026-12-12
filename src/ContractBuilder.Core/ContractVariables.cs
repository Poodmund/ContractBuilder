using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ContractBuilder.Core
{
    /// <summary>
    /// Contract variables (Contract Variable nodes), exported as Contract Configurator DATA / DATA_EXPAND nodes.
    /// Fields and texts use them as "@/name"; CC works the values out when it offers the contract.
    ///
    /// Value keys must match the plugin's ActionContractVariable (src/ContractBuilder/Nodes/VariableNodeModules.cs).
    /// </summary>
    public static class ContractVariables
    {
        public sealed class Variable
        {
            public string Name;
            /// <summary>The plugin's type name: Body, Biome, Number, WholeNumber, Text.</summary>
            public string Kind;
            /// <summary>The DATA or DATA_EXPAND node.</summary>
            public CfgNode Data;
            /// <summary>Hidden helper DATA nodes this variable needs (e.g. a fixed body for a biome preset).</summary>
            public readonly List<CfgNode> Helpers = new List<CfgNode>();
            public bool Expands { get { return Data != null && Data.Name == "DATA_EXPAND"; } }
            /// <summary>Wording used in place of the variable where its value isn't known yet (e.g. "a celestial body").</summary>
            public string GenericText;
            public string Reference { get { return "@/" + Name; } }
            /// <summary>Shared by the contract group (DATA in the CONTRACT_GROUP), not the contract's own.</summary>
            public bool Group;
        }

        private static readonly Regex Identifier = new Regex("^[A-Za-z][A-Za-z0-9_]*$");
        private static readonly Regex References = new Regex("@/([A-Za-z][A-Za-z0-9_]*)");

        public static bool IsValidName(string name) { return name != null && Identifier.IsMatch(name); }

        /// <summary>Names of every "@/name" in a text.</summary>
        public static IEnumerable<string> ReferencedNames(string text)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            foreach (Match m in References.Matches(text)) yield return m.Groups[1].Value;
        }

        /// <summary>The variable name of a "@/name" field value, or null if the value isn't a variable.</summary>
        public static string ReferenceName(string value)
        {
            if (string.IsNullOrEmpty(value) || !value.StartsWith("@/")) return null;
            string name = value.Substring(2).Trim();
            return IsValidName(name) ? name : null;
        }

        private static readonly Regex OtherType = new Regex(@"^[A-Za-z][A-Za-z0-9_]*(<[A-Za-z][A-Za-z0-9_]*>)?$");

        private static string CcType(string kind)
        {
            switch (kind)
            {
                case "Body": return "CelestialBody";
                case "Biome": return "Biome";
                case "WholeNumber": return "int";
                case "Text": return "string";
                case "Kerbal": return "Kerbal";
                case "Vessel": return "Vessel";
                default: return "double";
            }
        }

        /// <summary>A new made-up Kerbal (Contract Configurator's NewKerbal functions).</summary>
        public static string KerbalPreset(string gender, string trait)
        {
            bool anyGender = gender != "Male" && gender != "Female";
            bool anyTrait = string.IsNullOrEmpty(trait) || trait == "Any";
            if (anyGender && anyTrait) return "NewKerbal()";
            if (anyTrait) return "NewKerbal(" + gender + ")";
            if (anyGender) return "NewKerbalWithTrait(\"" + trait + "\")";
            return "NewKerbal(" + gender + ", RandomKerbalName(" + gender + "), \"" + trait + "\")";
        }

        private static readonly string[] PlayerVesselTypes = { "Station", "Base", "Ship", "Lander", "Rover", "Probe", "Relay", "Plane" };

        /// <summary>One of the player's vessels matching the filters (AllVessels() with Where).</summary>
        public static string VesselPreset(CfgNode m, string name, string pick, IBodyInfo bodies, List<CfgNode> helpers, out string error)
        {
            error = null;
            var conditions = new List<string>();
            string type = m.GetValue("vesselKind", "Any");
            if (type == "Any")
            {
                var any = new List<string>();
                foreach (var t in PlayerVesselTypes) any.Add("v.VesselType() == " + t);
                conditions.Add("(" + string.Join(" || ", any.ToArray()) + ")");
            }
            else conditions.Add("v.VesselType() == " + type);
            switch (m.GetValue("vesselSituation", "Any"))
            {
                case "Orbiting": conditions.Add("v.IsOrbiting()"); break;
                case "Landed": conditions.Add("v.IsLanded()"); break;
                case "Splashed": conditions.Add("v.IsSplashed()"); break;
                case "LandedOrSplashed": conditions.Add("(v.IsLanded() || v.IsSplashed())"); break;
            }
            string body = (m.GetValue("vesselBody") ?? "").Trim();
            if (body.Length > 0)
            {
                string bodyRef = ReferenceName(body);
                if (bodyRef == null)
                {
                    if (bodies != null && !bodies.Exists(body)) { error = "'" + body + "' isn't a known celestial body."; return null; }
                    // A bare body name can't be used in an expression; a hidden helper variable holds it
                    bodyRef = name + "_vesselBody";
                    var helper = new CfgNode("DATA");
                    helper.AddValue("type", "CelestialBody");
                    helper.AddValue("hidden", true);
                    helper.AddValue(bodyRef, body);
                    helpers.Add(helper);
                }
                conditions.Add("v.CelestialBody() == @/" + bodyRef);
            }
            int seats = (int)Math.Round(m.GetDouble("vesselEmptySeats", 0));
            int ports = (int)Math.Round(m.GetDouble("vesselFreePorts", 0));
            if (seats < 0 || ports < 0) { error = "empty seats and free docking ports can't be negative."; return null; }
            if (seats > 0) conditions.Add("v.EmptyCrewSpace() >= " + seats.ToString(CultureInfo.InvariantCulture));
            if (ports > 0) conditions.Add("v.FreeDockingPorts() >= " + ports.ToString(CultureInfo.InvariantCulture));
            return "AllVessels().Where(v => " + string.Join(" && ", conditions.ToArray()) + ")" + pick;
        }

        /// <summary>Contract Configurator expressions for the body presets (checked against CC 2.x's expression functions).</summary>
        public static string BodyPreset(string preset)
        {
            switch (preset)
            {
                case "HomeWorld": return "HomeWorld()";
                case "HomeMoon": return "HomeWorld().Children().Random()";
                case "OrbitedNotLanded": return "OrbitedBodies().Where(cb => cb.HasSurface() && !cb.HaveLandedOn()).Random()";
                case "ReachedNotOrbited": return "ReachedBodies().Where(cb => !cb.IsSun() && !cb.HaveOrbited()).Random()";
                case "NextUnreached": return "NextUnreachedBodies(1).Random()";
                case "AnyOrbited": return "OrbitedBodies().Where(cb => !cb.IsSun()).Random()";
                case "AnyLandedOn": return "LandedBodies().Random()";
                case "AnyWithSurface": return "AllBodies().Where(cb => cb.HasSurface()).Random()";
                case "AnyWithAtmosphere": return "AllBodies().Where(cb => cb.HasAtmosphere() && !cb.IsSun()).Random()";
                default: return null;
            }
        }

        /// <summary>
        /// Biome presets work on a body variable ("@/name"). For a fixed body, bodyRef is the name of a hidden
        /// helper variable holding it (the caller adds it), since methods can't be called on a bare body name.
        /// </summary>
        public static string BiomePreset(string preset, string bodyRef)
        {
            string b = "@/" + bodyRef;
            switch (preset)
            {
                case "WithScienceLeft": return b + ".Biomes().Where(bi => bi.RemainingScience() > 0).Random()";
                case "Any": return b + ".Biomes().Random()";
                case "KscBiome": return "MainKSCBiomes().Random()";
                default: return null;
            }
        }

        private static string Literal(string kind, string value, IBodyInfo bodies, List<string> problems)
        {
            value = value.Trim();
            switch (kind)
            {
                case "Body":
                    if (bodies != null && !bodies.Exists(value)) problems.Add("'" + value + "' isn't a known celestial body");
                    return value;
                case "Number":
                case "WholeNumber":
                    double d;
                    if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    {
                        problems.Add("'" + value + "' isn't a number");
                        return "0";
                    }
                    return kind == "WholeNumber" ? Math.Round(d).ToString(CultureInfo.InvariantCulture) : CfgNode.FormatNumber(d);
                case "Biome":
                    problems.Add("biomes can't be listed by name; use a preset");
                    return value;
                default:
                    return "\"" + value.Replace("\"", "'") + "\"";
            }
        }

        private static List<string> SplitValues(string text)
        {
            var list = new List<string>();
            foreach (var part in (text ?? "").Split(','))
            {
                if (part.Trim().Length > 0) list.Add(part.Trim());
            }
            return list;
        }

        /// <summary>Builds a variable from a Contract Variable node's module. Returns null and sets error if it isn't filled in properly.</summary>
        public static Variable Build(CfgNode m, IBodyInfo bodies, out string error)
        {
            error = null;
            string name = (m.GetValue("variableName") ?? "").Trim();
            if (!IsValidName(name))
            {
                error = "Contract Variable: the name must start with a letter and use only letters, digits and _ (e.g. target or targetBody).";
                return null;
            }
            string kind = m.GetValue("type", "Body");
            string mode = m.GetValue("valueMode", "Preset");
            string ccType = CcType(kind);
            if (kind == "Other")
            {
                // Any Contract Configurator type (a list, ScienceSubject, Duration, bool...), from an expression
                ccType = (m.GetValue("otherType") ?? "").Trim();
                if (!OtherType.IsMatch(ccType))
                {
                    error = "Contract Variable '" + name + "': type the Contract Configurator type, e.g. List<CelestialBody>, ScienceSubject or bool.";
                    return null;
                }
                if (mode != "Expression")
                {
                    error = "Contract Variable '" + name + "': a variable of type Other is an Expression.";
                    return null;
                }
            }
            var problems = new List<string>();
            var helpersPending = new List<CfgNode>();
            string expression = null;
            List<string> listed = null;
            // With "Repeat values" set, picks use SelectUnique() rather than Random(): Contract Configurator then
            // chooses among the values not already used, instead of picking at random and possibly failing the check.
            string uniqueness = m.GetValue("uniqueness", "None");
            bool unique = uniqueness != "None";
            bool group = m.GetValue("scope", "ThisContract") == "Group";
            if (group)
            {
                // Worked out once when KSP loads (before any game), so nothing that needs the player's progress
                if (mode == "Preset")
                {
                    error = "Contract Variable '" + name + "': a group variable can't use a preset (presets need the player's progress, " +
                            "and group variables are worked out when KSP loads). Use Fixed, One of, Range or Expression.";
                    return null;
                }
                if (mode == "OneContractEach")
                {
                    error = "Contract Variable '" + name + "': 'One contract each' makes several contracts, so it can only belong to this contract.";
                    return null;
                }
                if (unique)
                {
                    error = "Contract Variable '" + name + "': a group variable has one value for the whole group, so 'Repeat values' " +
                            "doesn't apply. To keep contracts apart, give each contract its own variable with a ...InGroup setting.";
                    return null;
                }
            }
            string pick = unique ? ".SelectUnique()" : ".Random()";

            if (kind == "Kerbal" || kind == "Vessel")
            {
                if (group)
                {
                    error = "Contract Variable '" + name + "': a " + kind + " variable can only belong to this contract (group variables are " +
                            "worked out when KSP loads, before there are any Kerbals or vessels).";
                    return null;
                }
                if (mode != "Preset" && mode != "Expression")
                {
                    error = "Contract Variable '" + name + "': a " + kind + " variable is a Preset or an Expression.";
                    return null;
                }
                if (kind == "Kerbal" && unique && mode == "Preset")
                {
                    error = "Contract Variable '" + name + "': a made-up Kerbal is new every time, so 'Repeat values' doesn't apply.";
                    return null;
                }
            }

            switch (mode)
            {
                case "Preset":
                    if (kind == "Kerbal") expression = KerbalPreset(m.GetValue("kerbalGender", "Random"), m.GetValue("kerbalTrait", "Any"));
                    else if (kind == "Vessel")
                    {
                        string vesselError;
                        expression = VesselPreset(m, name, pick, bodies, helpersPending, out vesselError);
                        if (expression == null) { error = "Contract Variable '" + name + "': " + vesselError; return null; }
                        break;
                    }
                    else if (kind == "Body") expression = BodyPreset(m.GetValue("bodyPreset", "OrbitedNotLanded"));
                    else if (kind == "Biome")
                    {
                        string body = (m.GetValue("biomeBody") ?? "").Trim();
                        if (body.Length == 0) body = "Kerbin";
                        string bodyRef = ReferenceName(body);
                        if (bodyRef == null)
                        {
                            if (bodies != null && !bodies.Exists(body)) { error = "Contract Variable '" + name + "': '" + body + "' isn't a known celestial body."; return null; }
                            bodyRef = name + "_fixedBody";
                            var helper = new CfgNode("DATA");
                            helper.AddValue("type", "CelestialBody");
                            helper.AddValue("hidden", true);
                            helper.AddValue(bodyRef, body);
                            helpersPending.Add(helper);
                        }
                        expression = BiomePreset(m.GetValue("biomePreset", "WithScienceLeft"), bodyRef);
                    }
                    if (expression == null) { error = "Contract Variable '" + name + "': presets are only for body, biome, Kerbal and vessel variables."; return null; }
                    if (unique && expression.EndsWith(".Random()"))
                    {
                        expression = expression.Substring(0, expression.Length - ".Random()".Length) + pick;
                    }
                    break;
                case "OneOf":
                case "OneContractEach":
                    listed = SplitValues(m.GetValue("values"));
                    if (listed.Count == 0) { error = "Contract Variable '" + name + "': list at least one value (separate them with commas)."; return null; }
                    break;
                case "Range":
                {
                    if (kind != "Number" && kind != "WholeNumber") { error = "Contract Variable '" + name + "': a range is only for number variables."; return null; }
                    double min = m.GetDouble("min", 0), max = m.GetDouble("max", 0);
                    if (max < min) { error = "Contract Variable '" + name + "': the maximum is lower than the minimum."; return null; }
                    expression = kind == "WholeNumber"
                        ? "Random(" + Math.Round(min).ToString(CultureInfo.InvariantCulture) + ", " + Math.Round(max).ToString(CultureInfo.InvariantCulture) + ")"
                        : "Random(" + CfgNode.FormatNumber(min) + ", " + CfgNode.FormatNumber(max) + ")";
                    break;
                }
                case "Fixed":
                {
                    var one = SplitValues(m.GetValue("values"));
                    if (one.Count != 1) { error = "Contract Variable '" + name + "': enter exactly one value."; return null; }
                    expression = Literal(kind, one[0], bodies, problems);
                    break;
                }
                default: // Expression
                    expression = CfgNode.SanitizeText(m.GetValue("expression", "")).Trim();
                    if (expression.Length == 0) { error = "Contract Variable '" + name + "': enter a Contract Configurator expression."; return null; }
                    break;
            }

            CfgNode data;
            if (listed != null)
            {
                var sb = new StringBuilder("[ ");
                for (int i = 0; i < listed.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(Literal(kind, listed[i], bodies, problems));
                }
                sb.Append(" ]");
                if (mode == "OneContractEach")
                {
                    data = new CfgNode("DATA_EXPAND");
                    data.AddValue("type", ccType);
                    data.AddValue(name, sb.ToString());
                }
                else
                {
                    data = new CfgNode("DATA");
                    data.AddValue("type", ccType);
                    data.AddValue(name, sb + pick);
                }
            }
            else
            {
                data = new CfgNode("DATA");
                data.AddValue("type", ccType);
                data.AddValue(name, expression);
            }

            if (problems.Count > 0)
            {
                error = "Contract Variable '" + name + "': " + string.Join("; ", problems.ToArray()) + ".";
                return null;
            }

            if (data.Name == "DATA")
            {
                data.AddValue("requiredValue", m.GetBool("required", true));
                string title = CfgNode.SanitizeText(m.GetValue("requirementText", "")).Trim();
                if (title.Length > 0) data.AddValue("title", title);
                else data.AddValue("hidden", true);
                switch (uniqueness)
                {
                    case "NotWhileActive": data.AddValue("uniquenessCheck", "CONTRACT_ACTIVE"); break;
                    case "NeverRepeat": data.AddValue("uniquenessCheck", "CONTRACT_ALL"); break;
                    case "NotWhileActiveInGroup": data.AddValue("uniquenessCheck", "GROUP_ACTIVE"); break;
                    case "NeverRepeatInGroup": data.AddValue("uniquenessCheck", "GROUP_ALL"); break;
                }
            }
            string generic = CfgNode.SanitizeText(m.GetValue("genericText", "")).Trim();
            var variable = new Variable { Name = name, Kind = kind, Data = data, GenericText = generic.Length > 0 ? generic : DefaultGenericText(kind), Group = group };
            variable.Helpers.AddRange(helpersPending);
            return variable;
        }

        public static string DefaultGenericText(string kind)
        {
            switch (kind)
            {
                case "Body": return "a celestial body";
                case "Biome": return "a biome";
                case "Number":
                case "WholeNumber": return "a set amount";
                case "Kerbal": return "a Kerbal";
                case "Vessel": return "one of your vessels";
                default: return "a set value";
            }
        }

        /// <summary>
        /// The text with every variable that isn't known in advance replaced by wording, for Contract Configurator's
        /// genericTitle / genericDescription. "One contract each" variables stay: their values are fixed per contract.
        /// Returns null if the text uses no such variable.
        /// </summary>
        public static string Genericize(string text, IDictionary<string, Variable> variables)
        {
            if (string.IsNullOrEmpty(text)) return null;
            bool changed = false;
            string result = References.Replace(text, match =>
            {
                Variable v;
                if (!variables.TryGetValue(match.Groups[1].Value, out v) || v.Expands) return match.Value;
                changed = true;
                return v.GenericText;
            });
            return changed ? result : null;
        }

        /// <summary>Names of the variables in a text that aren't known in advance (so the text can't be a generic one).</summary>
        public static List<string> NonDeterministic(string text, IDictionary<string, Variable> variables)
        {
            var list = new List<string>();
            foreach (var name in ReferencedNames(text))
            {
                Variable v;
                if (variables.TryGetValue(name, out v) && !v.Expands && !list.Contains(name)) list.Add(name);
            }
            return list;
        }

        /// <summary>Contract Configurator's Expression assignment for a counter change.</summary>
        public static string CounterAssignment(string counter, string operation, double amount)
        {
            return CounterAssignment(counter, operation, CfgNode.FormatNumber(amount));
        }

        /// <summary>The counter's new value: <paramref name="amount"/> is a number or an expression (put in brackets when it's added or taken away).</summary>
        public static string CounterAssignment(string counter, string operation, string amount)
        {
            string a = (amount ?? "").Trim();
            double d;
            bool number = double.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
            if (number) a = CfgNode.FormatNumber(d);
            else if (operation != "Set") a = "(" + a + ")";
            switch (operation)
            {
                case "Subtract": return "$" + counter + " - " + a;
                case "Set": return a;
                default: return "$" + counter + " + " + a;
            }
        }

        public static string CounterComparison(string counter, string comparison, double value, out string text)
        {
            string v = CfgNode.FormatNumber(value);
            string op;
            switch (comparison)
            {
                case "AtMost": op = "<="; text = "at most " + v; break;
                case "Exactly": op = "=="; text = "exactly " + v; break;
                case "Below": op = "<"; text = "below " + v; break;
                case "Above": op = ">"; text = "above " + v; break;
                default: op = ">="; text = "at least " + v; break;
            }
            return "$" + counter + " " + op + " " + v;
        }
    }

    /// <summary>
    /// Body lookup that also accepts body variables ("@/name"): they exist, and might have an atmosphere or ocean
    /// (only Contract Configurator knows the actual body). Size-dependent things can't be worked out for them.
    /// </summary>
    public sealed class VariableAwareBodies : IBodyInfo
    {
        private readonly IBodyInfo inner;
        private readonly HashSet<string> bodyVariables;

        public VariableAwareBodies(IBodyInfo inner, IEnumerable<string> bodyVariableNames)
        {
            this.inner = inner;
            bodyVariables = new HashSet<string>(bodyVariableNames);
        }

        private bool IsVariable(string body)
        {
            string name = ContractVariables.ReferenceName(body);
            return name != null && bodyVariables.Contains(name);
        }

        public string NameFromIndex(int index) { return inner.NameFromIndex(index); }
        public double Radius(string bodyName) { return IsVariable(bodyName) ? -1 : inner.Radius(bodyName); }
        public bool Exists(string bodyName) { return IsVariable(bodyName) || inner.Exists(bodyName); }
        public bool HasAtmosphere(string bodyName) { return IsVariable(bodyName) || inner.HasAtmosphere(bodyName); }
        public bool HasOcean(string bodyName) { return IsVariable(bodyName) || inner.HasOcean(bodyName); }
        public double TerrainHeight(string bodyName, double latitude, double longitude) { return IsVariable(bodyName) ? double.NaN : inner.TerrainHeight(bodyName, latitude, longitude); }
        public double GravParameter(string bodyName) { return IsVariable(bodyName) ? -1 : inner.GravParameter(bodyName); }
        public int IndexOf(string bodyName) { return IsVariable(bodyName) ? -1 : inner.IndexOf(bodyName); }
    }
}
