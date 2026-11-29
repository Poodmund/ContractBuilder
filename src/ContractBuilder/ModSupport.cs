using System;
using System.Collections.Generic;
using ContractBuilder.Core;

namespace ContractBuilder
{
    /// <summary>
    /// Marks a node module that only works with another mod installed. Nodes using it are left out
    /// of the Contract Builder's sidebar when the mod is missing.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = true)]
    public sealed class RequiresModAttribute : Attribute
    {
        public readonly string Mod;
        public RequiresModAttribute(string mod) { Mod = mod; }
    }

    /// <summary>Which supported mods are installed, judged by the assemblies KSP loaded.</summary>
    public static class ModSupport
    {
        private static HashSet<string> installed;

        /// <summary>
        /// Assemblies each mod needs. RemoteTech also needs Contract Configurator's RemoteTech add-on
        /// (CC_RemoteTech), which provides the RemoteTech contract types. A trailing * matches any assembly
        /// starting with the name: Kerbalism's releases load KerbalismBootstrap plus a version-specific
        /// Kerbalism1xx, a build from source loads Kerbalism.
        /// </summary>
        private static readonly Dictionary<string, string[]> Assemblies = new Dictionary<string, string[]>
        {
            { ModDependencies.SCANsat, new[] { "SCANsat" } },
            { ModDependencies.RemoteTech, new[] { "RemoteTech", "CC_RemoteTech" } },
            { ModDependencies.Kerbalism, new[] { "Kerbalism*" } },
        };

        public static ICollection<string> Installed
        {
            get
            {
                if (installed == null) installed = Detect();
                return installed;
            }
        }

        public static bool IsInstalled(string mod)
        {
            return Installed.Contains(mod);
        }

        private static HashSet<string> Detect()
        {
            var loaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in AssemblyLoader.loadedAssemblies)
            {
                if (a != null && a.assembly != null && !string.IsNullOrEmpty(a.name)) loaded.Add(a.name);
            }

            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (var pair in Assemblies)
            {
                bool all = true;
                foreach (var name in pair.Value) all &= IsLoaded(loaded, name);
                if (all) result.Add(pair.Key);
            }
            ContractBuilderMode.Log("Optional mods: " +
                                    (result.Count > 0 ? string.Join(", ", new List<string>(result).ToArray()) : "none") + " installed.");
            return result;
        }

        private static bool IsLoaded(HashSet<string> loaded, string name)
        {
            if (!name.EndsWith("*", StringComparison.Ordinal)) return loaded.Contains(name);
            string prefix = name.Substring(0, name.Length - 1);
            foreach (var a in loaded)
            {
                if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static readonly Dictionary<string, string> missingByFolder = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// The first mod a project (mission folder) uses nodes from that isn't installed, or null.
        /// Read from the module names in its .mission file; cached per folder.
        /// </summary>
        public static string MissingModForProject(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            string cached;
            if (missingByFolder.TryGetValue(folder, out cached)) return cached;

            string missing = null;
            try
            {
                var assembly = typeof(ModSupport).Assembly;
                foreach (var file in System.IO.Directory.GetFiles(folder, "*.mission"))
                {
                    foreach (var raw in System.IO.File.ReadAllLines(file))
                    {
                        string line = raw.Trim();
                        if (!line.StartsWith("name = ", StringComparison.Ordinal)) continue;
                        string name = line.Substring(7).Trim();
                        if (name.Length == 0 || name.IndexOf(' ') >= 0) continue;
                        string mod = RequiredMod(assembly.GetType("ContractBuilder.Nodes." + name, false));
                        if (mod != null && !IsInstalled(mod)) { missing = mod; break; }
                    }
                    if (missing != null) break;
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't check '" + folder + "' for mod nodes: " + e.Message);
            }
            missingByFolder[folder] = missing;
            return missing;
        }

        /// <summary>The mod a node module type needs, or null.</summary>
        public static string RequiredMod(Type moduleType)
        {
            if (moduleType == null) return null;
            var attrs = moduleType.GetCustomAttributes(typeof(RequiresModAttribute), true);
            return attrs.Length > 0 ? ((RequiresModAttribute)attrs[0]).Mod : null;
        }
    }
}
