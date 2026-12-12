using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ContractBuilder.Core;
using Expansions.Missions.Editor;
using HarmonyLib;
using UnityEngine;

namespace ContractBuilder
{
    /// <summary>
    /// The editor's Import window: every contract type KSP loaded (Contract Builder exports and installed contract
    /// packs), grouped by contract group, or the contract types in a .cfg file. Picking one turns it into a new project
    /// under My Contracts (ContractImporter) and offers to open it.
    /// </summary>
    public class ImportWindow : MonoBehaviour
    {
        private const string LockId = "ContractBuilderImport";
        private static ImportWindow instance;

        private sealed class Entry
        {
            public string Group, Name, Title;
            public ConfigNode Node;
            /// <summary>The .cfg file a contract loaded by the game came from (null when read from a file here).</summary>
            public string SourceFile;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private Rect rect;
        private Vector2 scroll;
        private string filter = "";
        private string path = "";
        private string message;
        private bool fromFile;
        private GUIStyle groupStyle, entryStyle, noteStyle;
        private Entry pending;
        private GameObject blocker;

        public static void Open()
        {
            if (instance != null) return;
            var go = new GameObject("ContractBuilderImportWindow");
            instance = go.AddComponent<ImportWindow>();
        }

        private void Start()
        {
            rect = new Rect(Screen.width / 2f - 320, Screen.height / 2f - 280, 640, 560);
            LoadFromGame();
            var editor = MissionEditorLogic.Instance;
            if (editor != null) editor.Lock(true, true, true, true, true, LockId);
            blocker = CreateBlocker();
        }

        /// <summary>
        /// A full-screen shade over the editor while the window is open. The window is drawn with Unity's immediate-mode
        /// GUI, which the editor's own UI can't see, so without the shade clicks on the window also reach the editor.
        /// The window is drawn on top of the shade.
        /// </summary>
        private static GameObject CreateBlocker()
        {
            var go = new GameObject("ContractBuilderImportBlocker");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 30000;
            go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var shade = new GameObject("Shade");
            shade.transform.SetParent(go.transform, false);
            var image = shade.AddComponent<UnityEngine.UI.Image>();
            image.color = new Color(0f, 0f, 0f, 0.35f);
            image.raycastTarget = true;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go;
        }

        private void OnDestroy()
        {
            var editor = MissionEditorLogic.Instance;
            if (editor != null) editor.Unlock(LockId);
            if (blocker != null) Destroy(blocker);
            if (instance == this) instance = null;
        }

        private void Close()
        {
            Destroy(gameObject);
        }

        private void Update()
        {
            // Leaving the editor closes the window
            if (!ContractBuilderMode.Active || HighLogic.LoadedScene != GameScenes.MISSIONBUILDER) { Close(); return; }
            if (pending != null)
            {
                var e = pending;
                pending = null;
                Import(e);
            }
        }

        // ------------------------------------------------------------------
        // Contract lists
        // ------------------------------------------------------------------

        private void LoadFromGame()
        {
            entries.Clear();
            fromFile = false;
            message = null;
            if (GameDatabase.Instance == null) return;
            foreach (var url in GameDatabase.Instance.GetConfigs("CONTRACT_TYPE"))
            {
                Add(url.config, null);
                entries[entries.Count - 1].SourceFile = url.parent != null ? url.parent.fullPath : null;
            }
            Sort();
        }

        private void ReadFile()
        {
            string file = (path ?? "").Trim().Trim('"');
            if (file.Length == 0) { message = "Type the path of a .cfg file."; return; }
            if (!Path.IsPathRooted(file)) file = Path.Combine(KSPUtil.ApplicationRootPath, file);
            if (!File.Exists(file)) { message = "There's no file at " + file + "."; return; }
            ConfigNode root;
            try
            {
                root = ConfigNode.Load(file);
            }
            catch (Exception e)
            {
                message = "Couldn't read " + Path.GetFileName(file) + ": " + e.Message;
                return;
            }
            var found = new List<ConfigNode>();
            if (root != null) Collect(root, found);
            if (found.Count == 0) { message = Path.GetFileName(file) + " has no CONTRACT_TYPE."; return; }
            entries.Clear();
            foreach (var node in found) Add(node, Path.GetFileName(file));
            Sort();
            fromFile = true;
            message = Path.GetFileName(file) + ": " + found.Count + " contract type(s).";
        }

        /// <summary>CONTRACT_TYPE nodes anywhere in a file (ModuleManager patches aside, they're top-level).</summary>
        private static void Collect(ConfigNode node, List<ConfigNode> found)
        {
            foreach (ConfigNode child in node.nodes)
            {
                if (child.name == "CONTRACT_TYPE") found.Add(child);
                else Collect(child, found);
            }
        }

        private void Add(ConfigNode node, string groupOverride)
        {
            string name = node.GetValue("name") ?? "(no name)";
            string title = node.GetValue("title") ?? name;
            string group = groupOverride ?? node.GetValue("group") ?? "(no group)";
            entries.Add(new Entry { Group = group, Name = name, Title = title, Node = node });
        }

        private void Sort()
        {
            entries.Sort((a, b) =>
            {
                int g = string.Compare(a.Group, b.Group, StringComparison.OrdinalIgnoreCase);
                return g != 0 ? g : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
            });
        }

        // ------------------------------------------------------------------
        // Drawing
        // ------------------------------------------------------------------

        private void OnGUI()
        {
            GUI.skin = HighLogic.Skin;
            if (groupStyle == null)
            {
                groupStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
                groupStyle.normal.textColor = new Color(1f, 0.8f, 0.3f);
                entryStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
                noteStyle = new GUIStyle(GUI.skin.label) { wordWrap = true };
            }
            rect = GUILayout.Window(GetInstanceID(), rect, Draw, "Import a Contract");
        }

        private void Draw(int id)
        {
            GUILayout.Label(fromFile
                ? "Contract types in the file. Pick one to make a new project from it."
                : "Every contract type KSP loaded, by contract group. Pick one to make a new project from it, or read a .cfg file below.",
                noteStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", GUILayout.Width(60));
            filter = GUILayout.TextField(filter ?? "");
            GUILayout.EndHorizontal();

            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(330));
            string lastGroup = null;
            int shown = 0;
            string f = (filter ?? "").Trim();
            foreach (var e in entries)
            {
                if (f.Length > 0 && e.Title.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0 &&
                    e.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0 &&
                    e.Group.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (e.Group != lastGroup)
                {
                    GUILayout.Label(e.Group, groupStyle);
                    lastGroup = e.Group;
                }
                if (GUILayout.Button(e.Title + (e.Title != e.Name ? "   (" + e.Name + ")" : ""), entryStyle)) pending = e;
                shown++;
            }
            if (shown == 0) GUILayout.Label(entries.Count == 0 ? "No contract types." : "Nothing matches the search.");
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            GUILayout.Label(".cfg file", GUILayout.Width(60));
            path = GUILayout.TextField(path ?? "");
            if (GUILayout.Button("Read", GUILayout.Width(70))) ReadFile();
            if (fromFile && GUILayout.Button("Loaded", GUILayout.Width(70))) LoadFromGame();
            GUILayout.EndHorizontal();
            if (!string.IsNullOrEmpty(message)) GUILayout.Label(message, noteStyle);

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Cancel", GUILayout.Width(100))) Close();
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        // ------------------------------------------------------------------
        // Importing
        // ------------------------------------------------------------------

        private void Import(Entry e)
        {
            ImportResult result;
            string file;
            try
            {
                // The stock nodes too (Always True, Time Since Node), then the Contract Builder's own
                var catalog = NodeCatalog.Load(Path.Combine(EditorBridge.GameDataPath, "SquadExpansion/MakingHistory/Nodes"),
                                               Path.Combine(EditorBridge.GameDataPath, "ContractBuilder/Nodes"));
                var missionBase = CfgNode.Load(Path.Combine(EditorBridge.GameDataPath, "ContractBuilder/Import/MissionBase.mission"));
                var contract = ToCfg(e.Node);
                RestoreDataExpand(contract, e);
                // The contract groups, for any group DATA the contract uses (it's copied into the project)
                var groups = new List<CfgNode>();
                foreach (ConfigNode g in GameDatabase.Instance.GetConfigNodes("CONTRACT_GROUP")) groups.Add(ToCfg(g));
                result = ContractImporter.Import(contract, catalog, missionBase, groups);
                if (result.Error != null)
                {
                    message = "Couldn't import " + e.Name + ": " + result.Error;
                    return;
                }
                string folder = UniqueFolder(result.Title);
                Directory.CreateDirectory(folder);
                file = Path.Combine(folder, "persistent.mission");
                File.WriteAllText(file, result.MissionText, new UTF8Encoding(false));
                ContractBuilderMode.Log("Imported " + e.Name + " into " + file);
            }
            catch (Exception ex)
            {
                message = "Couldn't import " + e.Name + ": " + ex.Message;
                ContractBuilderMode.LogWarning("Import of " + e.Name + " failed: " + ex);
                return;
            }
            Close();
            ShowResult(e, result, file);
        }

        /// <summary>
        /// Contract Configurator takes DATA_EXPAND out of a contract when it loads it (it makes one contract per
        /// value instead), so for a contract from the game, it's read back from the contract's own .cfg file.
        /// </summary>
        private static void RestoreDataExpand(CfgNode contract, Entry e)
        {
            if (string.IsNullOrEmpty(e.SourceFile) || contract.GetNode("DATA_EXPAND") != null) return;
            try
            {
                if (!File.Exists(e.SourceFile)) return;
                var found = new List<ConfigNode>();
                Collect(ConfigNode.Load(e.SourceFile), found);
                foreach (var original in found)
                {
                    if (original.GetValue("name") != e.Name) continue;
                    foreach (ConfigNode expand in original.GetNodes("DATA_EXPAND")) contract.AddNode(ToCfg(expand));
                    break;
                }
            }
            catch (Exception ex)
            {
                ContractBuilderMode.LogWarning("Couldn't read " + e.SourceFile + " for its DATA_EXPAND: " + ex.Message);
            }
        }

        private static CfgNode ToCfg(ConfigNode node)
        {
            var c = new CfgNode(node.name);
            foreach (ConfigNode.Value v in node.values) c.AddValue(v.name, v.value);
            foreach (ConfigNode child in node.nodes) c.AddNode(ToCfg(child));
            return c;
        }

        /// <summary>A new project folder under My Contracts, named after the contract.</summary>
        private static string UniqueFolder(string title)
        {
            var sb = new StringBuilder();
            foreach (char ch in title ?? "")
            {
                if (char.IsLetterOrDigit(ch) || ch == ' ' || ch == '-' || ch == '_') sb.Append(ch);
            }
            string baseName = sb.ToString().Trim();
            if (baseName.Length == 0) baseName = "Imported Contract";
            if (baseName.Length > 60) baseName = baseName.Substring(0, 60).Trim();
            string root = ContractBuilderEnvironment.UsersMissionsPath();
            string folder = Path.Combine(root, baseName);
            for (int i = 2; Directory.Exists(folder); i++) folder = Path.Combine(root, baseName + " " + i);
            return folder;
        }

        private static void ShowResult(Entry e, ImportResult result, string file)
        {
            var sb = new StringBuilder();
            sb.Append("<color=#88ff88>Imported <b>").Append(e.Title).Append("</b> as a new project: ")
              .Append(Path.GetFileName(Path.GetDirectoryName(file))).Append(" (My Contracts).</color>");
            AppendList(sb, "Made into nodes", "#ffffff", result.Mapped);
            AppendList(sb, "Kept as Custom Objective / Custom Config (exported unchanged)", "#ffcc44", result.Kept);
            AppendList(sb, "Notes", "#aaccff", result.Notes);

            bool unsaved = HasUnsavedChanges();
            if (unsaved) sb.Append("\n\n<color=#ff8866>The contract open now has unsaved changes. Save it first if you want to keep them.</color>");

            var buttons = new List<DialogGUIBase>
            {
                new DialogGUIButton(unsaved ? "Open it (lose changes)" : "Open it now", () => OpenProject(file), true),
                new DialogGUIButton("Later", () => { }, true),
            };
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("ContractBuilderImport", sb.ToString(), "Contract Imported", HighLogic.UISkin, 480f, buttons.ToArray()),
                false, HighLogic.UISkin, true, "");
        }

        private static void AppendList(StringBuilder sb, string heading, string color, List<string> items)
        {
            if (items.Count == 0) return;
            sb.Append("\n\n<color=").Append(color).Append(">").Append(heading).Append(":</color>");
            for (int i = 0; i < items.Count; i++)
            {
                if (i == 12) { sb.Append("\n... and ").Append(items.Count - 12).Append(" more."); break; }
                sb.Append("\n• ").Append(items[i]);
            }
        }

        private static bool HasUnsavedChanges()
        {
            try
            {
                var editor = MissionEditorLogic.Instance;
                var getter = AccessTools.PropertyGetter(typeof(MissionEditorLogic), "HasUnsavedChanges");
                return editor != null && getter != null && (bool)getter.Invoke(editor, null);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Opens a project file in the editor, as the Load dialog does.</summary>
        private static void OpenProject(string file)
        {
            try
            {
                var editor = MissionEditorLogic.Instance;
                var load = AccessTools.Method(typeof(MissionEditorLogic), "MissionToLoadSelected", new[] { typeof(string) });
                if (editor == null || load == null)
                {
                    ScreenMessages.PostScreenMessage("Open the imported contract from Load, under My Contracts.", 6f);
                    return;
                }
                load.Invoke(editor, new object[] { file });
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't open the imported project: " + e);
                ScreenMessages.PostScreenMessage("Couldn't open it here; open it from Load, under My Contracts.", 6f);
            }
        }
    }
}
