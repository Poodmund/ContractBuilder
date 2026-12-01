using System;
using System.IO;
using ContractBuilder.Core;
using Expansions.Missions;
using Expansions.Missions.Editor;

namespace ContractBuilder
{
    /// <summary>Reads the graph currently open in the Mission Builder editor.</summary>
    public static class EditorBridge
    {
        public static string PluginDataPath
        {
            get { return Path.Combine(KSPUtil.ApplicationRootPath, "GameData/ContractBuilder/PluginData"); }
        }

        public static string GameDataPath
        {
            get { return Path.Combine(KSPUtil.ApplicationRootPath, "GameData"); }
        }

        /// <summary>The default export folder (a Contract Group node can choose another one).</summary>
        public static string ContractsPath
        {
            get { return Path.Combine(KSPUtil.ApplicationRootPath, "GameData/ContractBuilder/Contracts"); }
        }

        public static Mission CurrentMission
        {
            get { return MissionEditorLogic.Instance != null ? MissionEditorLogic.Instance.EditorMission : null; }
        }

        /// <summary>The folder the project was last saved to, or null if it hasn't been saved yet.</summary>
        public static string SavedFolder(Mission mission)
        {
            try
            {
                if (mission == null || mission.MissionInfo == null) return null;
                string folder = mission.MissionInfo.FolderPath;
                return !string.IsNullOrEmpty(folder) && Directory.Exists(folder) ? folder : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Takes a snapshot of the graph as it is in the editor right now (saved or not),
        /// in the same format the Mission Builder writes to disk.
        /// </summary>
        public static MissionFile Snapshot(Mission mission)
        {
            var root = new ConfigNode();
            var node = root.AddNode("MISSION");
            mission.Save(node);

            Directory.CreateDirectory(PluginDataPath);
            string path = Path.Combine(PluginDataPath, "editor_snapshot.mission");
            root.Save(path);

            var file = MissionFile.FromConfig(CfgNode.Load(path));
            file.SourcePath = path;
            // Craft files for spawned vessels live in the saved project's Ships folder.
            file.SourceDirectory = SavedFolder(mission);
            return file;
        }
    }
}
