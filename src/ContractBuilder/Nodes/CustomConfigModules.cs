using System.Collections.Generic;
using System.Text;
using ContractBuilder.Core;
using Expansions.Missions;
using Expansions.Missions.Editor;

namespace ContractBuilder.Nodes
{
    // =====================================================================================
    // Custom config: Contract Configurator text that the Contract Builder has no node for, typed in (or put there
    // by Import) and exported unchanged. Read by MissionConverter (TestCBCustomParameter, ActionCBCustomConfig).
    // =====================================================================================

    /// <summary>
    /// The text area's config, saved as a real config node (CONFIG { ... }) so braces survive the .mission file.
    /// Text whose braces don't match is kept as escaped text instead (configText), and the export reports it.
    /// </summary>
    internal static class RawConfig
    {
        public const string NodeName = "CONFIG";
        public const string TextKey = "configText";

        public static void Save(ConfigNode node, string text)
        {
            Save(node, text, NodeName, TextKey);
        }

        public static string Load(ConfigNode node, string fallback)
        {
            return Load(node, fallback, NodeName, TextKey);
        }

        /// <param name="nodeName">The config node to keep the text in (e.g. CONFIG).</param>
        /// <param name="textKey">The value that holds it escaped when its braces don't match.</param>
        public static void Save(ConfigNode node, string text, string nodeName, string textKey)
        {
            // The text box may end lines with \r\n or a lone \r
            text = (text ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            if (Balanced(text))
            {
                var parsed = CfgNode.Parse(text);
                var target = node.AddNode(nodeName);
                Copy(parsed, target);
            }
            else
            {
                node.AddValue(textKey, Escape(text));
            }
        }

        public static string Load(ConfigNode node, string fallback, string nodeName, string textKey)
        {
            var cfg = node.GetNode(nodeName);
            if (cfg != null)
            {
                var sb = new StringBuilder();
                Write(cfg, sb, 0);
                return sb.ToString().TrimEnd('\n');
            }
            string escaped = node.GetValue(textKey);
            return escaped != null ? Unescape(escaped) : fallback;
        }

        /// <summary>Whether every '{' has its '}' (outside // comments), so the text can be stored as config.</summary>
        private static bool Balanced(string text)
        {
            int depth = 0;
            foreach (var raw in text.Split('\n'))
            {
                string line = raw;
                int comment = line.IndexOf("//", System.StringComparison.Ordinal);
                if (comment >= 0) line = line.Substring(0, comment);
                foreach (char c in line)
                {
                    if (c == '{') depth++;
                    else if (c == '}' && --depth < 0) return false;
                }
            }
            return depth == 0;
        }

        private static void Copy(CfgNode from, ConfigNode to)
        {
            foreach (var kv in from.Values) to.AddValue(kv.Key, kv.Value);
            foreach (var child in from.Nodes) Copy(child, to.AddNode(child.Name));
        }

        private static void Write(ConfigNode node, StringBuilder sb, int indent)
        {
            string pad = new string('\t', indent);
            foreach (ConfigNode.Value v in node.values) sb.Append(pad).Append(v.name).Append(" = ").Append(v.value).Append('\n');
            foreach (ConfigNode child in node.nodes)
            {
                sb.Append(pad).Append(child.name).Append('\n');
                sb.Append(pad).Append("{\n");
                Write(child, sb, indent + 1);
                sb.Append(pad).Append("}\n");
            }
        }

        private static string Escape(string text)
        {
            return text.Replace("&", "&amp;").Replace("{", "&lbrace;").Replace("}", "&rbrace;").Replace("\n", "&nl;").Replace("//", "&sl;&sl;");
        }

        private static string Unescape(string text)
        {
            return text.Replace("&sl;", "/").Replace("&nl;", "\n").Replace("&rbrace;", "}").Replace("&lbrace;", "{").Replace("&amp;", "&");
        }
    }

    /// <summary>One Contract Configurator PARAMETER typed in, placed in the flow like any objective.</summary>
    public class TestCBCustomParameter : ContractVesselObjective
    {
        [MEGUI_TextArea(guiName = "Contract Configurator PARAMETER", Tooltip = "One PARAMETER block, exported as it is (any parameter type, including ones other mods add). Vessel above: Any leaves it as it is; a vessel puts it in a vessel group for that vessel.", resetValue = "")]
        public string config = DefaultText;

        private const string DefaultText = "PARAMETER\n{\n\ttype = ReachState\n\tsituation = ORBITING\n}";

        protected override string NodeTitle { get { return "Custom Objective"; } }
        public override string GetInfo() { return "A Contract Configurator PARAMETER typed in, exported unchanged."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            RawConfig.Save(node, config);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            config = RawConfig.Load(node, config);
        }
    }

    /// <summary>Contract Configurator blocks typed in (BEHAVIOUR, REQUIREMENT, DATA, PARAMETER, contract values), added to the contract unchanged.</summary>
    public class ActionCBCustomConfig : ContractNodeModule
    {
        [MEGUI_TextArea(guiName = "Contract Configurator config", Tooltip = "BEHAVIOUR, REQUIREMENT, DATA, DATA_EXPAND and PARAMETER blocks, and contract values (key = value), added to the CONTRACT_TYPE as they are. A PARAMETER here is a separate objective, done whenever.", resetValue = "")]
        public string config = DefaultText;

        private const string DefaultText = "BEHAVIOUR\n{\n\ttype = \n}";

        public override void Awake() { base.Awake(); title = "Custom Config"; }
        public override string GetInfo() { return "Contract Configurator config typed in, added to the contract unchanged."; }

        public override void Save(ConfigNode node)
        {
            base.Save(node);
            RawConfig.Save(node, config);
        }

        public override void Load(ConfigNode node)
        {
            base.Load(node);
            config = RawConfig.Load(node, config);
        }
    }
}
