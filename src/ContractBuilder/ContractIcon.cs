using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace ContractBuilder
{
    /// <summary>
    /// The stock Contracts app icon (bottom-right of the Space Center), used for the Export button
    /// and the Contract node category.
    ///
    /// The icon is packed in the game's own assets (as "applist_contracts_icon_anim1"), so it isn't
    /// shipped with this mod. In order of preference it comes from:
    ///   1. the stock texture, found by name among the textures the game has loaded;
    ///   2. a PNG cached in GameData/ContractBuilder/PluginData (a folder KSP doesn't load as game data);
    ///   3. a copy taken from the live Contracts app button in the Space Center (then cached for next time).
    /// </summary>
    public static class ContractIcon
    {
        /// <summary>The icon's asset name inside the game's own resources.</summary>
        public const string StockTextureName = "applist_contracts_icon_anim1";

        private static Texture2D texture;
        private static Sprite sprite;
        private static bool triedCache;
        private static int lastLookupFrame = -1000;

        private static string CachePath
        {
            get { return Path.Combine(EditorBridge.PluginDataPath, "contracts-icon.png"); }
        }

        /// <summary>The icon, or null if it hasn't been captured yet (visit the Space Center once).</summary>
        public static Texture2D Texture
        {
            get
            {
                // 1. The stock texture itself, if the game has it loaded (searched by name, at most every ~2s).
                if (texture == null && Time.frameCount - lastLookupFrame > 120)
                {
                    lastLookupFrame = Time.frameCount;
                    FindLoadedStockTexture();
                }
                // 2. A copy cached on an earlier run (captured in the Space Center).
                if (texture == null && !triedCache)
                {
                    triedCache = true;
                    LoadCache();
                }
                return texture;
            }
        }

        public static Sprite Sprite
        {
            get
            {
                if (sprite == null && Texture != null)
                {
                    sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                }
                return sprite;
            }
        }

        private static void FindLoadedStockTexture()
        {
            try
            {
                foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                {
                    if (t != null && t.name == StockTextureName)
                    {
                        texture = t;
                        sprite = null;
                        ContractBuilderMode.Log("Using the stock Contracts icon '" + StockTextureName + "' (" + t.width + "x" + t.height + ").");
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Searching for the stock Contracts icon failed: " + e.Message);
            }
        }

        private static void LoadCache()
        {
            try
            {
                if (!File.Exists(CachePath)) return;
                var t = new Texture2D(2, 2, TextureFormat.ARGB32, false);
                if (t.LoadImage(File.ReadAllBytes(CachePath)))
                {
                    t.name = "ContractBuilder_ContractsIcon";
                    texture = t;
                }
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't load the cached Contracts icon: " + e.Message);
            }
        }

        /// <summary>Stores a captured icon in memory and on disk.</summary>
        internal static void Store(Texture source)
        {
            var readable = MakeReadable(source);
            if (readable == null) return;
            texture = readable;
            sprite = null;
            try
            {
                Directory.CreateDirectory(EditorBridge.PluginDataPath);
                File.WriteAllBytes(CachePath, readable.EncodeToPNG());
                ContractBuilderMode.Log("Captured the Contracts app icon ('" + source.name + "', " + source.width + "x" + source.height + ").");
            }
            catch (Exception e)
            {
                ContractBuilderMode.LogWarning("Couldn't cache the Contracts icon: " + e.Message);
            }
        }

        /// <summary>GPU textures often aren't CPU-readable; copy through a RenderTexture so it can be saved.</summary>
        private static Texture2D MakeReadable(Texture source)
        {
            if (source == null || source.width <= 0 || source.height <= 0) return null;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(source.width, source.height, TextureFormat.ARGB32, false);
                copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
                copy.Apply();
                copy.name = "ContractBuilder_ContractsIcon";
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }

    /// <summary>In the Space Center, copies the Contracts app's launcher icon once (if it isn't cached yet).</summary>
    [KSPAddon(KSPAddon.Startup.SpaceCentre, false)]
    public class ContractIconCapture : MonoBehaviour
    {
        private void Start()
        {
            if (ContractIcon.Texture != null) return;
            StartCoroutine(Capture());
        }

        private IEnumerator Capture()
        {
            Type appType = typeof(MainMenu).Assembly.GetType("KSP.UI.Screens.ContractsApp");
            if (appType == null)
            {
                ContractBuilderMode.LogWarning("KSP.UI.Screens.ContractsApp not found; can't capture the Contracts icon.");
                yield break;
            }

            // The app launcher builds its buttons a little after the scene loads.
            for (int attempt = 0; attempt < 30; attempt++)
            {
                yield return new WaitForSeconds(1f);
                var app = FindObjectOfType(appType);
                if (app == null) continue;

                var icon = FindLauncherIcon(app);
                if (icon != null)
                {
                    ContractIcon.Store(icon);
                    yield break;
                }
            }
            ContractBuilderMode.LogWarning("Couldn't find the Contracts app button's icon in the Space Center.");
        }

        /// <summary>Finds the app's ApplicationLauncherButton (by reflection) and returns the texture it displays.</summary>
        private static Texture FindLauncherIcon(object app)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (var type = app.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            {
                foreach (var field in type.GetFields(flags | BindingFlags.DeclaredOnly))
                {
                    if (field.FieldType.Name != "ApplicationLauncherButton") continue;
                    var button = field.GetValue(app) as Component;
                    var tex = TextureOf(button);
                    if (tex != null) return tex;
                }
                foreach (var prop in type.GetProperties(flags | BindingFlags.DeclaredOnly))
                {
                    if (prop.PropertyType.Name != "ApplicationLauncherButton" || prop.GetIndexParameters().Length > 0) continue;
                    Component button = null;
                    try { button = prop.GetValue(app, null) as Component; } catch (Exception) { }
                    var tex = TextureOf(button);
                    if (tex != null) return tex;
                }
            }
            return null;
        }

        private static Texture TextureOf(Component button)
        {
            if (button == null) return null;
            foreach (var raw in button.GetComponentsInChildren<RawImage>(true))
            {
                if (raw.texture != null) return raw.texture;
            }
            foreach (var image in button.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null && image.sprite.texture != null) return image.sprite.texture;
            }
            return null;
        }
    }
}
