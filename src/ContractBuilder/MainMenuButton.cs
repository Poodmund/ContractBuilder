using System;
using System.Collections;
using System.Collections.Generic;
using Expansions;
using Expansions.Missions;
using UnityEngine;

namespace ContractBuilder
{
    /// <summary>
    /// Adds a "Contract Builder" entry to the main menu, directly under "Mission Builder",
    /// by cloning the stock button. Clicking it opens the Mission Builder scene in contract mode.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, false)]
    public class MainMenuButton : MonoBehaviour
    {
        private const string ButtonName = "ContractBuilderBtn";
        private const string Label = "Contract Builder";

        private TextProButton3D addedButton;

        private void Start()
        {
            // Back on the main menu: whatever we open next starts in stock mode unless our button is used.
            ContractBuilderMode.Active = false;
            ContractBuilderEnvironment.RestoreWording();
            GameEvents.onInputLocksModified.Add(OnInputLocksModified);
            StartCoroutine(AddButtonWhenReady());
        }

        private void OnDestroy()
        {
            GameEvents.onInputLocksModified.Remove(OnInputLocksModified);
        }

        /// <summary>
        /// While a main menu window is open (Start New, Load Game, Quit...), the menu greys out and disables a fixed
        /// list of its own buttons (MainMenu.lockEverything), which ours isn't in. So follow the same locks here.
        /// </summary>
        private void OnInputLocksModified(GameEvents.FromToAction<ControlTypes, ControlTypes> locks)
        {
            if (addedButton == null) return;
            if (InputLockManager.IsLocking(ControlTypes.MAIN_MENU, locks)) addedButton.Lock();
            if (InputLockManager.IsUnlocking(ControlTypes.MAIN_MENU, locks)) addedButton.Unlock();
        }

        private IEnumerator AddButtonWhenReady()
        {
            // Wait for MainMenu.Start to finish setting up its own buttons.
            MainMenu menu = null;
            for (int i = 0; i < 120 && menu == null; i++)
            {
                menu = FindObjectOfType<MainMenu>();
                if (menu == null) yield return null;
            }
            yield return null;

            if (menu == null || menu.missionBuilderBtn == null)
            {
                ContractBuilderMode.LogWarning("Main menu or its Mission Builder button wasn't found; no Contract Builder button added.");
                yield break;
            }
            if (!ExpansionsLoader.IsExpansionInstalled("MakingHistory"))
            {
                ContractBuilderMode.Log("Making History isn't installed, so the Contract Builder isn't available.");
                yield break;
            }

            try
            {
                AddButton(menu);
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the main menu button: " + e);
            }
        }

        private void AddButton(MainMenu menu)
        {
            var source = menu.missionBuilderBtn;
            Transform parent = source.transform.parent;
            if (parent.Find(ButtonName) != null) return;

            LogLayout(parent, source);

            GameObject go = Instantiate(source.gameObject, parent, false);
            go.name = ButtonName;
            go.SetActive(true);

            var button = go.GetComponent<TextProButton3D>();
            button.Text.text = Label;
            button.onTap = OpenContractBuilder;
            // Delegates aren't copied by Instantiate, but reset the others to be safe.
            button.onPressed = delegate { };
            button.onReleased = delegate { };

            // The stock button may carry a "NEW" badge; ours shouldn't.
            foreach (Transform child in go.transform)
            {
                if (child.name.IndexOf("badge", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    child.name.IndexOf("new", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    child.gameObject.SetActive(false);
                }
            }

            var rect = go.transform as RectTransform;
            if (rect != null)
            {
                rect.sizeDelta = new Vector2(button.Text.GetPreferredValues().x, rect.sizeDelta.y);
            }

            go.transform.SetSiblingIndex(source.transform.GetSiblingIndex() + 1);

            // If a layout group positions the buttons, the sibling index is enough.
            if (parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null)
            {
                Vector3 step = RowStep(menu, source);
                Vector3 sourcePos = source.transform.localPosition;
                go.transform.localPosition = sourcePos + step;

                // Push every button that sits after "Mission Builder" down by one row.
                float direction = Mathf.Sign(step.y == 0 ? -1f : step.y);
                foreach (Transform sibling in parent)
                {
                    if (sibling == source.transform || sibling == go.transform) continue;
                    float delta = (sibling.localPosition.y - sourcePos.y) * direction;
                    if (delta > 0.001f) sibling.localPosition += step;
                }
            }

            RegisterWithMenu(menu, source, button);

            // The menu may already be locked (a window is open, or the game isn't in focus)
            addedButton = button;
            if (InputLockManager.IsLocked(ControlTypes.MAIN_MENU)) button.Lock();

            ContractBuilderMode.Log("Added main menu button at " + go.transform.localPosition);
        }

        /// <summary>
        /// The menu "flies in" because the camera moves between stages and MainMenuEnvLogic fades each
        /// registered text/mesh by its distance to the camera. A clone isn't registered, so it would stay
        /// fully visible (appearing before everything else). Register it like the stock buttons, and add
        /// it to the stage's keyboard navigation list right after "Mission Builder".
        /// </summary>
        private static void RegisterWithMenu(MainMenu menu, TextProButton3D source, TextProButton3D clone)
        {
            var env = menu.envLogic;
            if (env != null)
            {
                var texts = new List<TMPro.TextMeshPro>(env.uiTexts ?? new TMPro.TextMeshPro[0]);
                foreach (var t in clone.GetComponentsInChildren<TMPro.TextMeshPro>(true))
                {
                    if (!texts.Contains(t)) texts.Add(t);
                }
                env.uiTexts = texts.ToArray();

                // Any meshes the stock button has registered (e.g. a backing plate) get the clone's equivalents.
                var renderers = new List<MeshRenderer>(env.uiRenderers ?? new MeshRenderer[0]);
                var sourceRenderers = source.GetComponentsInChildren<MeshRenderer>(true);
                var cloneRenderers = clone.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < sourceRenderers.Length && i < cloneRenderers.Length; i++)
                {
                    if (renderers.Contains(sourceRenderers[i]) && !renderers.Contains(cloneRenderers[i]))
                    {
                        renderers.Add(cloneRenderers[i]);
                    }
                }
                env.uiRenderers = renderers.ToArray();
            }

            try
            {
                var field = typeof(MainMenu).GetField("stageTwoBtn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var list = field != null ? field.GetValue(menu) as List<TextProButton3D> : null;
                if (list != null && !list.Contains(clone))
                {
                    int index = list.IndexOf(source);
                    if (index >= 0) list.Insert(index + 1, clone);
                    else list.Add(clone);
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't add the button to keyboard navigation: " + e.Message);
            }
        }

        /// <summary>The offset between two consecutive menu rows.</summary>
        private static Vector3 RowStep(MainMenu menu, TextProButton3D source)
        {
            // Mission Builder normally sits directly below "Play Missions" in the same menu.
            var above = menu.playMissionsBtn;
            if (above != null && above.transform.parent == source.transform.parent)
            {
                Vector3 step = source.transform.localPosition - above.transform.localPosition;
                if (step.sqrMagnitude > 0.0001f) return step;
            }

            // Fallback: the closest sibling above the source.
            Transform best = null;
            float bestDist = float.MaxValue;
            foreach (Transform sibling in source.transform.parent)
            {
                if (sibling == source.transform || sibling.GetComponent<TextProButton3D>() == null) continue;
                float dy = sibling.localPosition.y - source.transform.localPosition.y;
                if (dy > 0.001f && dy < bestDist)
                {
                    bestDist = dy;
                    best = sibling;
                }
            }
            if (best != null) return source.transform.localPosition - best.localPosition;

            var rect = source.transform as RectTransform;
            float height = rect != null && rect.rect.height > 0 ? rect.rect.height : 1f;
            return new Vector3(0, -height, 0);
        }

        private static void LogLayout(Transform parent, TextProButton3D source)
        {
            var lines = new List<string>();
            foreach (Transform t in parent)
            {
                var b = t.GetComponent<TextProButton3D>();
                lines.Add(string.Format("  {0} active={1} pos={2}{3}", t.name, t.gameObject.activeSelf, t.localPosition,
                    b != null && b.Text != null ? " text='" + b.Text.text + "'" : ""));
            }
            ContractBuilderMode.Log("Main menu layout under '" + parent.name + "' (layout group: " +
                                    (parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null) + "):\n" + string.Join("\n", lines.ToArray()));
        }

        private static void OpenContractBuilder()
        {
            ContractBuilderMode.Active = true;
            // Before the editor scene loads, so all of its text picks up the contract wording.
            ContractBuilderEnvironment.ApplyWording();
            ContractBuilderMode.Log("Opening the Contract Builder.");
            MissionsUtils.OpenMissionBuilder();
        }
    }
}
