using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ContractBuilder
{
    /// <summary>
    /// Makes a freshly exported contract available without restarting KSP.
    ///
    /// KSP only reads config files from disk at startup, so the new CONTRACT_TYPE is put straight
    /// into the in-memory game database (replacing any older copy of the same contract), then
    /// Contract Configurator is asked to reload its contracts from that database. That's the same
    /// step CC runs after ModuleManager finishes, and it skips the slow full database reload.
    ///
    /// Contract Configurator is called through reflection so this plugin has no hard dependency on it.
    /// </summary>
    public static class ContractReloader
    {
        public sealed class Result
        {
            public bool Loaded;
            public string Message;
        }

        public static Result LoadIntoGame(string cfgPath, string contractName, string groupName, IList<string> needs = null,
                                          string groupFilePath = null)
        {
            try
            {
                return DoLoad(cfgPath, contractName, groupName, needs, groupFilePath);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Hot reload failed: " + e);
                return Fail("Couldn't load it into the running game (" + e.Message + "). Restart KSP to load it.");
            }
        }

        private static Result DoLoad(string cfgPath, string contractName, string groupName, IList<string> needs, string groupFilePath)
        {
            var db = GameDatabase.Instance;
            if (db == null || db.root == null) return Fail("Restart KSP to load it.");

            Type cc = FindContractConfiguratorType();
            if (cc == null) return Fail("Contract Configurator isn't installed, so the contract can't be loaded.");

            var instanceField = cc.GetField("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            var reloadMethod = cc.GetMethod("ModuleManagerPostLoad", BindingFlags.Instance | BindingFlags.Public);
            var reloadingField = cc.GetField("reloading", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            object instance = instanceField != null ? instanceField.GetValue(null) : null;
            if (instance == null || reloadMethod == null)
            {
                return Fail("This Contract Configurator version can't reload contracts on the fly. Restart KSP to load it.");
            }
            if (reloadingField != null && reloadingField.GetValue(null) is bool && (bool)reloadingField.GetValue(null))
            {
                return Fail("Contract Configurator is busy reloading. Export again in a moment.");
            }

            // The contract goes into the file of its group. A group that isn't in the database yet (a new Contract
            // Group) is added to a file that holds another Contract Builder group, so no restart is needed for it.
            UrlDir.UrlFile host = null, fallbackHost = null;
            ConfigNode groupNode = null;
            var oldCopies = new List<UrlDir.UrlConfig>();
            foreach (var cfg in db.root.AllConfigs)
            {
                if (cfg.type == "CONTRACT_GROUP" && cfg.config.GetValue("name") == groupName)
                {
                    host = cfg.parent;
                    groupNode = cfg.config;
                }
                else if (cfg.type == "CONTRACT_GROUP" && cfg.parent != null && cfg.parent.name != null && cfg.parent.name.StartsWith("CB_"))
                {
                    fallbackHost = cfg.parent;
                }
                else if (cfg.type == "CONTRACT_TYPE" && cfg.config.GetValue("name") == contractName) oldCopies.Add(cfg);
            }
            ConfigNode groupFromFile = null;
            if (!string.IsNullOrEmpty(groupFilePath) && System.IO.File.Exists(groupFilePath))
            {
                var groupFile = ConfigNode.Load(groupFilePath);
                if (groupFile != null) groupFromFile = groupFile.GetNode("CONTRACT_GROUP");
            }
            if (host == null && groupFromFile != null && fallbackHost != null)
            {
                host = fallbackHost;
                groupNode = groupFromFile.CreateCopy();
                host.AddConfig(groupNode);
            }
            if (host == null)
            {
                return Fail("This is the first Contract Builder export, so KSP needs one restart to load it. " +
                            "After that, exports load straight away.");
            }
            if (groupFromFile != null && groupNode != null)
            {
                // Pick up changes to the group's display name, agency, limits, group variables and child groups
                groupNode.ClearValues();
                foreach (ConfigNode.Value v in groupFromFile.values) groupNode.AddValue(v.name, v.value);
                groupNode.ClearNodes();
                foreach (ConfigNode n in groupFromFile.nodes) groupNode.AddNode(n.CreateCopy());

                // A group that's now inside this one may still be loaded on its own (from its old file)
                var nested = new HashSet<string>();
                CollectGroupNames(groupFromFile, nested);
                var stale = new List<UrlDir.UrlConfig>();
                foreach (var cfg in db.root.AllConfigs)
                {
                    if (cfg.type == "CONTRACT_GROUP" && cfg.config != groupNode && nested.Contains(cfg.config.GetValue("name"))) stale.Add(cfg);
                }
                foreach (var cfg in stale) cfg.parent.configs.Remove(cfg);
            }

            var file = ConfigNode.Load(cfgPath);
            ConfigNode contract = null;
            if (file != null)
            {
                foreach (ConfigNode n in file.GetNodes())
                {
                    if (n.name == "CONTRACT_TYPE" || n.name.StartsWith("CONTRACT_TYPE:")) { contract = n; break; }
                }
            }
            if (contract == null) return Fail("The exported file couldn't be read back. Restart KSP to load it.");

            // CONTRACT_TYPE:NEEDS[...] - at startup ModuleManager checks the mods and strips the suffix.
            // Here we do the same check against the game's own mods.
            string missing;
            if (!Core.ModDependencies.Satisfied(needs, ModSupport.Installed, out missing))
            {
                foreach (var old in oldCopies) old.parent.configs.Remove(old);
                if (oldCopies.Count > 0) reloadMethod.Invoke(instance, null);
                return Fail("It isn't loaded in this game: " + missing + ".");
            }
            contract.name = "CONTRACT_TYPE";

            // A group loaded from an older group file has no agent yet.
            if (!groupNode.HasValue("agent")) groupNode.AddValue("agent", Core.ContractExporter.GroupAgent);

            foreach (var old in oldCopies) old.parent.configs.Remove(old);
            host.AddConfig(contract);

            reloadMethod.Invoke(instance, null);
            ContractBuilderMode.Log("Loaded '" + contractName + "' into the running game (" +
                                    (oldCopies.Count > 0 ? "replaced the previous version" : "new contract") + ").");
            return new Result
            {
                Loaded = true,
                Message = oldCopies.Count > 0
                    ? "Updated in the running game - ready in Mission Control."
                    : "Loaded into the running game - ready in Mission Control.",
            };
        }

        private static void CollectGroupNames(ConfigNode group, HashSet<string> into)
        {
            foreach (ConfigNode child in group.GetNodes("CONTRACT_GROUP"))
            {
                string name = child.GetValue("name");
                if (!string.IsNullOrEmpty(name)) into.Add(name);
                CollectGroupNames(child, into);
            }
        }

        private static Type FindContractConfiguratorType()
        {
            foreach (var loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded.assembly == null || loaded.name != "ContractConfigurator") continue;
                var t = loaded.assembly.GetType("ContractConfigurator.ContractConfigurator");
                if (t != null) return t;
            }
            return null;
        }

        private static Result Fail(string message)
        {
            return new Result { Loaded = false, Message = message };
        }
    }
}
