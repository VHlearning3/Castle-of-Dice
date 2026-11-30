using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.EditorTools
{
    /// <summary>
    /// Renders the concept-art Choose Your Hero screen to PNGs without entering play mode (batch:
    /// -executeMethod CastleOfTheD20.EditorTools.HeroSelectShots.Capture -shotDir &lt;folder&gt;).
    /// </summary>
    public static class HeroSelectShots
    {
        public static void Capture()
        {
            string dir = ArgValue("-shotDir") ?? "D:/Unity/_shots/hero-select";
            Directory.CreateDirectory(dir);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Shot(dir, "01_choose_hero_1920x1080", 1920, 1080, null, null);
            Shot(dir, "02_party_picked_hard", 1920, 1080, null, m => PickThree(m, DifficultyLevel.Hard));
            Shot(dir, "03_hover_card_and_begin", 1920, 1080, "Ranger_Card", m => PickThree(m, DifficultyLevel.Easy));
            Shot(dir, "04_one_picked_1440x1080_4x3", 1440, 1080, null, m => { PickThree(m, DifficultyLevel.Normal); m.PickHero(m.PartyPicks[1]); m.PickHero(m.PartyPicks[1]); });
            Shot(dir, "05_ultrawide_2560x1080", 2560, 1080, null, m => PickThree(m, DifficultyLevel.Normal));
            Shot(dir, "06_concept_size_2752x1536", 2752, 1536, null, null);
            Debug.Log("[HeroSelectShots] wrote shots to " + dir);
        }

        private static void PickThree(MainMenuController m, DifficultyLevel level)
        {
            HeroRosterSO roster = HeroRosterSO.Instance;
            m.PickHero(roster.ClassFor(CharacterClassType.Cleric));
            m.PickHero(roster.ClassFor(CharacterClassType.Pirate));
            m.PickHero(roster.ClassFor(CharacterClassType.Warlock));
            m.SelectDifficulty(level);
        }

        private static void Shot(string dir, string name, int w, int h, string hover, System.Action<MainMenuController> action)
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
            menu.OpenClassSelection();
            action?.Invoke(menu);
            foreach (Button b in canvasObj.GetComponentsInChildren<Button>(true))
            {
                if (b.targetGraphic == null) continue;
                Color c = b.interactable ? b.colors.normalColor : b.colors.disabledColor;
                if (b.name == hover) c = b.colors.highlightedColor;
                b.targetGraphic.canvasRenderer.SetColor(c);
            }

            // Let the scaler and aspect fitter lay the canvas out for this size
            for (int i = 0; i < 3; i++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (AspectRatioFitter f in canvasObj.GetComponentsInChildren<AspectRatioFitter>(true)) f.SendMessage("UpdateRect", SendMessageOptions.DontRequireReceiver);
                LayoutRebuilder.ForceRebuildLayoutImmediate(cr);
                foreach (ArtSpaceScaler sc in canvasObj.GetComponentsInChildren<ArtSpaceScaler>(true)) sc.Apply();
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
