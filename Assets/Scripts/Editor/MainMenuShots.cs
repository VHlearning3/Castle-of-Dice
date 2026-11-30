using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.EditorTools
{
    /// <summary>
    /// Renders the concept-art title screen to PNGs without entering play mode (batch:
    /// -executeMethod CastleOfTheD20.EditorTools.MainMenuShots.Capture -shotDir &lt;folder&gt;).
    /// Shots: 16:9 normal, New Adventure hovered, Continue disabled, Options window, Quit note, and a 4:3 window.
    /// </summary>
    public static class MainMenuShots
    {
        public static void Capture()
        {
            string dir = ArgValue("-shotDir") ?? "D:/Unity/_shots/main-menu";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Shot(dir, "01_menu_1920x1080", 1920, 1080, null, null, false);
            Shot(dir, "02_hover_new_adventure", 1920, 1080, "NewGame_Btn", null, false);
            Shot(dir, "03_continue_disabled_no_save", 1920, 1080, "Rules_Btn", null, true);
            Shot(dir, "04_options", 1920, 1080, null, m => m.OpenOptions(), false);
            Shot(dir, "05_quit_webgl_note", 1920, 1080, null, m => m.QuitGame(), false);
            Shot(dir, "06_menu_1440x1080_4x3", 1440, 1080, null, null, false);
            Shot(dir, "07_menu_2560x1080_ultrawide", 2560, 1080, null, null, false);
            Debug.Log("[MainMenuShots] wrote shots to " + dir);
        }

        private static void Shot(string dir, string name, int w, int h, string hover, System.Action<MainMenuController> action, bool continueDisabled)
        {
            GameObject camObj = new GameObject("ShotCam", typeof(Camera));
            Camera cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            GameObject canvasObj = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform cr = (RectTransform)canvasObj.transform;
            cr.sizeDelta = new Vector2(w, h);

            GameObject menuObj = new GameObject("MainMenu");
            menuObj.transform.SetParent(canvasObj.transform, false);
            MainMenuController menu = menuObj.AddComponent<MainMenuController>();
            menu.EnsureMenuBuilt();
            Transform buttons = canvasObj.transform.Find("MainMenuPanel/Menu_Art/Menu_Buttons");
            foreach (Button b in buttons.GetComponentsInChildren<Button>(true))
            {
                Color c = b.colors.normalColor;
                if (b.name == hover) c = b.colors.highlightedColor;
                if (continueDisabled && b.name == "Continue_Btn") c = b.colors.disabledColor;
                b.targetGraphic.canvasRenderer.SetColor(c);
            }
            action?.Invoke(menu);

            // Let the scaler and aspect fitter lay the canvas out for this size
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (AspectRatioFitter f in canvasObj.GetComponentsInChildren<AspectRatioFitter>(true)) f.SendMessage("UpdateRect", SendMessageOptions.DontRequireReceiver);
                LayoutRebuilder.ForceRebuildLayoutImmediate(cr);
            }
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());

            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(canvasObj);
            Object.DestroyImmediate(camObj);
            rt.Release();
            Object.DestroyImmediate(rt);
            GameObject es = GameObject.Find("EventSystem");
            if (es != null) Object.DestroyImmediate(es);
        }

        private static string ArgValue(string key)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
