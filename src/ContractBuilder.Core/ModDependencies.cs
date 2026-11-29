using System;
using System.Collections.Generic;

namespace ContractBuilder.Core
{
    /// <summary>
    /// Other mods an exported contract depends on, worked out from the Contract Configurator types it uses.
    ///
    /// The contract is written as CONTRACT_TYPE:NEEDS[...] so ModuleManager (which Contract Configurator
    /// requires) silently skips it in games without those mods, instead of Contract Configurator
    /// reporting a broken contract.
    /// </summary>
    public static class ModDependencies
    {
        public const string SCANsat = "SCANsat";
        public const string RemoteTech = "RemoteTech";
        public const string Kerbalism = "Kerbalism";

        /// <summary>Prefix for "must NOT be installed".</summary>
        public const string Not = "!";

        private static readonly Dictionary<string, string> ModByType = new Dictionary<string, string>
        {
            { "SCANsatCoverage", SCANsat },
            { "SCANsatLocationCoverage", SCANsat },
            { "CelestialBodyCoverage", RemoteTech },
            { "KSCConnectivity", RemoteTech },
            { "SignalDelay", RemoteTech },
            { "VesselConnectivity", RemoteTech },
            { "ActiveVesselRange", RemoteTech },
        };

        /// <summary>
        /// The mods the contract needs ("SCANsat") or must not have ("!RemoteTech"), sorted.
        /// </summary>
        public static List<string> Find(CfgNode contract)
        {
            var found = new SortedSet<string>(StringComparer.Ordinal);
            if (contract != null) Collect(contract, found);
            return new List<string>(found);
        }

        private static void Collect(CfgNode node, SortedSet<string> found)
        {
            if (node.Name == "PARAMETER" || node.Name == "REQUIREMENT")
            {
                string type = node.GetValue("type");
                string mod;
                if (type != null && ModByType.TryGetValue(type, out mod)) found.Add(mod);

                // With RemoteTech installed, Contract Configurator replaces its CommNet HasAntenna with
                // RemoteTech's, which has different fields. Each version only works in its own setup.
                if (type == "HasAntenna")
                {
                    if (node.HasValue("minAntennaPower")) found.Add(Not + RemoteTech);
                    else if (node.HasValue("minCount")) found.Add(RemoteTech);
                }
            }
            foreach (var child in node.Nodes) Collect(child, found);
        }

        /// <summary>":NEEDS[A&amp;!B]" for the node name, or "" when nothing is needed.</summary>
        public static string NeedsClause(IList<string> needs)
        {
            if (needs == null || needs.Count == 0) return "";
            return ":NEEDS[" + string.Join("&", needs) + "]";
        }

        /// <summary>True if the given mod list satisfies every entry (null installed = unknown, assumed fine).</summary>
        public static bool Satisfied(IList<string> needs, ICollection<string> installed, out string missing)
        {
            missing = null;
            if (needs == null || installed == null) return true;
            foreach (var n in needs)
            {
                bool negate = n.StartsWith(Not, StringComparison.Ordinal);
                string mod = negate ? n.Substring(Not.Length) : n;
                if (installed.Contains(mod) == negate)
                {
                    missing = negate ? mod + " must not be installed" : mod + " isn't installed";
                    return false;
                }
            }
            return true;
        }
    }
}
