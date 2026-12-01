using System;
using System.IO;
using System.Text;

namespace ContractBuilder.Core
{
    /// <summary>Writes a converted contract (and its craft files) to disk.</summary>
    public static class ContractExporter
    {
        public const string GroupFileName = "CB_ContractGroup.cfg";

        /// <summary>Default agency for the group's contracts (a contract's own agent overrides it).</summary>
        public const string GroupAgent = "Jebediah Kerman's Junkyard and Spacecraft Parts Co";

        /// <summary>
        /// Converts the mission and, if nothing blocks it, writes
        /// &lt;gameDataPath&gt;/&lt;GameDataFolder&gt;/&lt;FolderName&gt;/&lt;FolderName&gt;.cfg plus any craft files, where
        /// GameDataFolder comes from the Contract Group node (default ContractBuilder/Contracts).
        /// An export-report.txt is written next to it. Nothing is written when the export is blocked.
        /// </summary>
        public static ExportResult Export(MissionFile mission, ExportOptions options, string gameDataPath)
        {
            var result = MissionConverter.Convert(mission, options);
            if (result.Success)
            {
                string contractsRoot = ContractsRoot(gameDataPath, result);
                WarnAboutOldCopies(gameDataPath, result);
                Directory.CreateDirectory(contractsRoot);
                string folder = Path.Combine(contractsRoot, result.FolderName);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, result.FolderName + ".cfg"), result.ToConfigText(), new UTF8Encoding(false));
                foreach (var craft in result.Crafts)
                {
                    string dest = Path.Combine(folder, craft.RelativeDestination.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Copy(craft.SourcePath, dest, true);
                }
                File.WriteAllText(Path.Combine(folder, "export-report.txt"), result.Report.ToText(), new UTF8Encoding(false));
                EnsureGroupFile(contractsRoot, result.Group);
            }
            return result;
        }

        /// <summary>The folder the contract's folder and its group file are written to.</summary>
        public static string ContractsRoot(string gameDataPath, ExportResult result)
        {
            string relative = result.GameDataFolder ?? ContractNodes.DefaultExportFolder;
            return Path.Combine(gameDataPath, relative.Replace('/', Path.DirectorySeparatorChar));
        }

        /// <summary>
        /// When a contract is exported somewhere other than the default folder, an earlier export of it (or of its
        /// group) may still be in the default folder. KSP would load both, so the player is told to delete the old one.
        /// Nothing is deleted here.
        /// </summary>
        private static void WarnAboutOldCopies(string gameDataPath, ExportResult result)
        {
            if (string.Equals(result.GameDataFolder ?? ContractNodes.DefaultExportFolder, ContractNodes.DefaultExportFolder,
                              StringComparison.OrdinalIgnoreCase)) return;
            string defaultRoot = Path.Combine(gameDataPath, ContractNodes.DefaultExportFolder.Replace('/', Path.DirectorySeparatorChar));
            string oldFolder = Path.Combine(defaultRoot, result.FolderName);
            if (Directory.Exists(oldFolder))
            {
                result.Report.Warn(null, "An earlier export of this contract is still in GameData/" + ContractNodes.DefaultExportFolder +
                                         "/" + result.FolderName + ". Delete that folder, or KSP will load the contract twice.");
            }
            string groupName = result.GroupName;
            if (groupName != null && groupName != DefaultGroupName && File.Exists(Path.Combine(defaultRoot, GroupFileFor(groupName))))
            {
                result.Report.Warn(null, "An earlier copy of the group file " + GroupFileFor(groupName) + " is still in GameData/" +
                                         ContractNodes.DefaultExportFolder + ". Delete it, or KSP will load the group twice.");
            }
        }

        /// <summary>
        /// File (in the contracts folder) that defines a contract group: CB_ContractGroup.cfg for the Contract Builder's
        /// default group, CB_Group_&lt;name&gt;.cfg for groups set with a Contract Group node.
        /// </summary>
        public static string GroupFileFor(string groupName)
        {
            return groupName == DefaultGroupName ? GroupFileName : "CB_Group_" + groupName + ".cfg";
        }

        public const string DefaultGroupName = "ContractBuilder";

        /// <summary>
        /// Writes the CONTRACT_GROUP a contract belongs to, in its own file next to the contract folders. The file is
        /// rewritten whenever its content changes (the last export using a group sets its display name, agency and limits).
        /// A contract can only be loaded where its group is defined, so share this file along with the contract.
        /// </summary>
        public static void EnsureGroupFile(string contractsRoot, CfgNode group)
        {
            if (group == null) return;
            string path = Path.Combine(contractsRoot, GroupFileFor(group.GetValue("name")));
            var sb = new StringBuilder();
            sb.Append("// Contract group for contracts created with Contract Builder.\r\n");
            sb.Append("// Contracts in this group need this file to load: share it along with them.\r\n");
            group.Write(sb, 0);
            string text = sb.ToString();
            if (File.Exists(path) && File.ReadAllText(path) == text) return;
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
