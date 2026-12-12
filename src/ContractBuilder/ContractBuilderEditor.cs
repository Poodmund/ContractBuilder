using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ContractBuilder.Core;
using Expansions.Missions;
using Expansions.Missions.Editor;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ContractBuilder
{
    /// <summary>
    /// Contract mode in the editor: adds an "Export Contract" button next to the stock Validation Report
    /// button and tweaks the editor UI. (Checking is done by the stock Validation Report - see
    /// ValidationPatch in HarmonyPatches.cs.)
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class ContractBuilderEditor : MonoBehaviour
    {
        private bool wasActive;
        private int setupFrames;
        private bool setupDone;
        private MissionEditorLogic setupEditor;
        private GameObject exportButton;
        private GameObject importButton;

        private void Start()
        {
            // Lives for the whole session and only acts in the editor in contract mode.
            DontDestroyOnLoad(gameObject);
        }

        private static bool InContractEditor
        {
            get { return ContractBuilderMode.Active && HighLogic.LoadedScene == GameScenes.MISSIONBUILDER; }
        }

        private void Update()
        {
            bool active = InContractEditor;
            if (active != wasActive)
            {
                wasActive = active;
                setupDone = false;
                setupFrames = 0;
                setupEditor = null;
                exportButton = null;
                importButton = null;
                if (active) ContractBuilderMode.Log("Contract Builder editor active.");
            }
            if (!active) return;
            GapPanel.Update();

            // The scene switch happens before the editor has loaded, so wait for MissionEditorLogic to
            // exist and then give its Start() a few frames to wire up the buttons.
            var editor = MissionEditorLogic.Instance;
            if (editor == null) { setupFrames = 0; return; }
            if (setupDone && editor == setupEditor) return;
            if (editor != setupEditor) { setupEditor = editor; setupDone = false; setupFrames = 0; exportButton = null; importButton = null; }
            if (++setupFrames < 5) return;
            setupDone = true;

            try
            {
                ContractBuilderEnvironment.AdjustEditorUI();
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't adjust the editor UI: " + e);
            }
            try
            {
                if (exportButton == null) exportButton = CreateExportButton();
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the Export Contract button: " + e);
            }
            try
            {
                if (importButton == null && exportButton != null) importButton = CreateImportButton(exportButton);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the Import Contract button: " + e);
            }
        }

        /// <summary>The Import button: a copy of the Export button, with the stock Load button's icon. Import comes first (left), then Export.</summary>
        private static GameObject CreateImportButton(GameObject export)
        {
            var editor = MissionEditorLogic.Instance;
            if (editor == null) return null;
            Transform parent = export.transform.parent;
            GameObject go = Instantiate(export, parent, false);
            go.name = "ContractBuilderImportButton";
            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(ImportWindow.Open);
            button.interactable = true;

            // Icon: the stock Load button's (the last image with a sprite under it), on the clone's icon image
            Sprite loadIcon = null;
            if (editor.buttonLoad != null)
            {
                foreach (var image in editor.buttonLoad.GetComponentsInChildren<Image>(true))
                {
                    if (image.sprite != null && image.gameObject != editor.buttonLoad.gameObject) loadIcon = image.sprite;
                }
            }
            // The clone's icon is the one showing the Contracts icon (the Export button's); otherwise its last image.
            Image icon = null, last = null;
            foreach (var image in go.GetComponentsInChildren<Image>(true))
            {
                last = image;
                if (ContractIcon.Sprite != null && image.sprite == ContractIcon.Sprite) icon = image;
            }
            if (icon == null) icon = last;
            if (icon != null && loadIcon != null)
            {
                icon.sprite = loadIcon;
                icon.color = Color.white;
                icon.preserveAspect = true;
            }
            SetTooltip(go, "Import Contract");

            // Import takes the Export button's place, and Export moves one place to the right
            go.transform.SetSiblingIndex(export.transform.GetSiblingIndex());
            if (parent.GetComponent<LayoutGroup>() == null)
            {
                var exportRect = export.transform as RectTransform;
                var rect = go.transform as RectTransform;
                if (exportRect != null && rect != null)
                {
                    rect.anchoredPosition = exportRect.anchoredPosition;
                    exportRect.anchoredPosition += new Vector2(exportRect.rect.width + 4f, 0f);
                }
            }
            ContractBuilderMode.Log("Added the Import Contract button.");
            return go;
        }

        // ------------------------------------------------------------------
        // Export button (a clone of the Validation Report button)
        // ------------------------------------------------------------------

        private static GameObject CreateExportButton()
        {
            var editor = MissionEditorLogic.Instance;
            if (editor == null) return null;

            var report = AccessTools.Field(typeof(MissionEditorLogic), "validationReport").GetValue(editor) as Button;
            var run = AccessTools.Field(typeof(MissionEditorLogic), "validationRun").GetValue(editor) as Button;
            var reportIcon = AccessTools.Field(typeof(MissionEditorLogic), "validationButtonImage").GetValue(editor) as Image;
            if (report == null)
            {
                ContractBuilderMode.LogWarning("Validation Report button not found; no Export button added.");
                return null;
            }

            Transform parent = report.transform.parent;
            GameObject go = Instantiate(report.gameObject, parent, false);
            go.name = "ContractBuilderExportButton";

            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(ExportFromEditor);
            button.interactable = true;

            // Icon: the clone of the validation icon image, re-skinned with the Contracts icon.
            Image icon = FindMatchingImage(report.transform, reportIcon, go.transform);
            if (icon != null)
            {
                icon.color = Color.white; // the validation icon is tinted with the validation status
                if (ContractIcon.Sprite != null)
                {
                    icon.sprite = ContractIcon.Sprite;
                    icon.preserveAspect = true;
                }
            }
            if (ContractIcon.Sprite == null)
            {
                ContractBuilderMode.Log("Contracts icon not available yet; the Export button uses the validation icon for now.");
            }

            SetTooltip(go, "Export Contract");

            // Place it to the right of the Validation Report button.
            go.transform.SetSiblingIndex(report.transform.GetSiblingIndex() + 1);
            if (parent.GetComponent<LayoutGroup>() == null)
            {
                var reportRect = report.transform as RectTransform;
                var runRect = run != null ? run.transform as RectTransform : null;
                var rect = go.transform as RectTransform;
                if (reportRect != null && rect != null)
                {
                    Vector2 step = runRect != null && runRect.parent == reportRect.parent
                        ? reportRect.anchoredPosition - runRect.anchoredPosition
                        : new Vector2(reportRect.rect.width + 4f, 0f);
                    if (step.x < 0) step = -step; // always to the right
                    rect.anchoredPosition = reportRect.anchoredPosition + step;
                }
            }

            ContractBuilderMode.Log("Added the Export Contract button.");
            return go;
        }

        /// <summary>Finds, in the clone, the Image at the same place in the hierarchy as <paramref name="original"/>.</summary>
        private static Image FindMatchingImage(Transform sourceRoot, Image original, Transform cloneRoot)
        {
            if (original != null)
            {
                var path = new List<int>();
                for (var t = original.transform; t != null && t != sourceRoot; t = t.parent) path.Insert(0, t.GetSiblingIndex());
                Transform match = cloneRoot;
                bool ok = original.transform.IsChildOf(sourceRoot);
                foreach (int index in path)
                {
                    if (!ok || index >= match.childCount) { ok = false; break; }
                    match = match.GetChild(index);
                }
                if (ok)
                {
                    var image = match.GetComponent<Image>();
                    if (image != null) return image;
                }
            }
            // Fallback: the deepest Image under the button
            Image best = null;
            foreach (var image in cloneRoot.GetComponentsInChildren<Image>(true)) best = image;
            return best;
        }

        /// <summary>Sets the text of KSP's tooltip component (if the button has one).</summary>
        private static void SetTooltip(GameObject go, string text)
        {
            foreach (var component in go.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component.GetType().Name.IndexOf("Tooltip", StringComparison.Ordinal) < 0) continue;
                var type = component.GetType();
                var setText = type.GetMethod("SetText", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(string) }, null);
                if (setText != null)
                {
                    setText.Invoke(component, new object[] { text });
                    continue;
                }
                var field = type.GetField("textString", BindingFlags.Instance | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(string)) field.SetValue(component, text);
            }
        }

        // ------------------------------------------------------------------
        // Check / export
        // ------------------------------------------------------------------

        /// <summary>Converts the graph currently in the editor (saved or not).</summary>
        public static ExportResult Convert(Mission mission, bool export)
        {
            var file = EditorBridge.Snapshot(mission);
            // Defaults; the project's Contract Settings node overrides them.
            var options = ContractSettings.DefaultExportOptions();
            return export
                ? ContractExporter.Export(file, options, EditorBridge.GameDataPath)
                : MissionConverter.Convert(file, options);
        }

        private static void ExportFromEditor()
        {
            var mission = EditorBridge.CurrentMission;
            if (mission == null) return;

            string title;
            var message = new StringBuilder();
            string reportText = null;
            try
            {
                var result = Convert(mission, true);
                var report = result.Report;
                reportText = report.ToText();
                ContractBuilderMode.Log("Export of '" + mission.title + "':\n" + report.ToText());

                if (!result.Success)
                {
                    title = "Contract Not Exported";
                    message.Append("<color=#ff6666>This contract can't be exported yet: ")
                           .Append(report.Count(IssueSeverity.Error)).Append(" problem(s) to fix.</color>\n\n")
                           .Append("They're listed in the Contract Validation Report and highlighted on the nodes.");
                    MissionEditorValidator.RunValidation(mission);
                }
                else
                {
                    string contractsRoot = ContractExporter.ContractsRoot(EditorBridge.GameDataPath, result);
                    string cfgPath = System.IO.Path.Combine(System.IO.Path.Combine(contractsRoot, result.FolderName),
                                                            result.FolderName + ".cfg");
                    // Nested groups live in the file of their outermost group, which is reloaded as a whole
                    string groupName = result.RootGroupName ?? result.GroupName ?? ContractSettings.GroupName;
                    string groupPath = System.IO.Path.Combine(contractsRoot, ContractExporter.GroupFileFor(groupName));
                    var load = ContractReloader.LoadIntoGame(cfgPath, result.ContractName, groupName, result.Needs, groupPath);
                    title = "Contract Exported";
                    message.Append("<color=#88ff88>Exported as <b>").Append(result.ContractName).Append("</b>.</color>\n")
                           .Append("Folder: GameData/").Append(result.GameDataFolder).Append("/").Append(result.FolderName).Append("\n")
                           .Append(load.Loaded ? load.Message : "<color=#ffcc44>" + load.Message + "</color>");
                    AppendIssues(message, report, IssueSeverity.Warning, "#ffcc44", "Warnings");
                }
            }
            catch (Exception e)
            {
                title = "Contract Not Exported";
                message.Append("<color=#ff6666>Something went wrong: ").Append(e.Message).Append("</color>\n(See KSP.log for details.)");
                ContractBuilderMode.LogWarning("Error while exporting: " + e);
            }

            var buttons = new List<DialogGUIBase>();
            if (reportText != null)
            {
                // The whole export report (errors, warnings and notes), to paste elsewhere
                buttons.Add(new DialogGUIButton("Copy Text", () =>
                {
                    GUIUtility.systemCopyBuffer = reportText;
                    ScreenMessages.PostScreenMessage("Export report copied to the clipboard.", 3f, ScreenMessageStyle.UPPER_CENTER);
                }, false));
            }
            buttons.Add(new DialogGUIButton("OK", () => { }, true));
            PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new MultiOptionDialog("ContractBuilderExport", message.ToString(), title, HighLogic.UISkin, 420f, buttons.ToArray()),
                false, HighLogic.UISkin, true, "");
        }

        private static void AppendIssues(StringBuilder sb, ExportReport report, IssueSeverity severity, string color, string heading)
        {
            int count = report.Count(severity);
            if (count == 0) return;
            sb.Append("\n\n<color=").Append(color).Append(">").Append(heading).Append(":</color>");
            int shown = 0;
            foreach (var issue in report.Issues)
            {
                if (issue.Severity != severity) continue;
                if (++shown > 8) { sb.Append("\n... and ").Append(count - 8).Append(" more (see the Validation Report)."); break; }
                sb.Append("\n• ");
                if (!string.IsNullOrEmpty(issue.NodeTitle)) sb.Append(KSP.Localization.Localizer.Format(issue.NodeTitle)).Append(": ");
                sb.Append(issue.Message);
            }
        }
    }

    /// <summary>
    /// The 3D view at the bottom of the right-hand panel (the editor's "GAP") is only needed while a
    /// node setting that uses it is selected (orbits, locations, spawn positions). The rest of the time
    /// the Contract Builder makes it invisible and takes it out of the layout so Node Settings fills
    /// the space. It stays active, so the editor can set up a 3D view inside it at any moment.
    /// </summary>
    internal static class GapPanel
    {
        private static bool? shown;
        private static MEActionPane shownFor;
        private static bool logged;

        public static void Update()
        {
            var pane = MEActionPane.fetch;
            if (pane == null || pane.GAPPanel == null) { shown = null; return; }
            bool show = pane.CurrentGapDisplay != null || pane.IsGAPLocked;
            if (shown == show && shownFor == pane) return;
            shown = show;
            shownFor = pane;

            var panel = pane.GAPPanel.gameObject;
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            group.alpha = show ? 1f : 0f;
            group.interactable = show;
            group.blocksRaycasts = show;
            var layout = panel.GetComponent<LayoutElement>();
            if (layout == null) layout = panel.AddComponent<LayoutElement>();
            layout.ignoreLayout = !show;

            // Its Lock and Maximise/Restore buttons, if they live outside the panel itself
            SetOutside(pane.gapLockToggle != null ? pane.gapLockToggle.gameObject : null, panel, show);
            var editor = MissionEditorLogic.Instance;
            SetOutside(editor != null && editor.buttonMaximizeGAP != null ? editor.buttonMaximizeGAP.gameObject : null, panel, show);

            var parent = panel.transform.parent as RectTransform;
            if (parent != null) LayoutRebuilder.MarkLayoutForRebuild(parent);

            if (!logged)
            {
                logged = true;
                ContractBuilderMode.Log("3D view panel '" + panel.name + "' under '" + (parent != null ? parent.name : "?") +
                                        "' is now shown only while a setting uses it.");
            }
        }

        private static void SetOutside(GameObject go, GameObject panel, bool show)
        {
            if (go == null || go.transform.IsChildOf(panel.transform)) return;
            go.SetActive(show);
        }
    }
}
