using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>The title screen painted from the concept art (2026-11-30).</summary>
    public class MainMenuArtTests
    {
        [Test]
        public void ConceptArt_IsASpriteInResources()
        {
            Sprite art = Resources.Load<Sprite>(MainMenuController.MenuArtResource);
            Assert.IsNotNull(art, "Resources/" + MainMenuController.MenuArtResource + " must import as a Sprite");
            Assert.AreEqual(MainMenuController.MenuArtAspect, art.rect.width / art.rect.height, 0.01f);
            Assert.AreEqual(0, art.texture.width % 4, "width must be a multiple of 4 for WebGL compression");
            Assert.AreEqual(0, art.texture.height % 4, "height must be a multiple of 4 for WebGL compression");
        }

        [Test]
        public void ButtonAreas_AreInsideThePicture_AndDoNotOverlap()
        {
            Rect[] areas =
            {
                MainMenuController.NewAdventureArea, MainMenuController.ContinueArea, MainMenuController.RulesArea,
                MainMenuController.OptionsArea, MainMenuController.QuitArea
            };
            for (int i = 0; i < areas.Length; i++)
            {
                Assert.That(areas[i].xMin, Is.GreaterThan(0f).And.LessThan(areas[i].xMax));
                Assert.That(areas[i].yMin, Is.GreaterThan(0f).And.LessThan(areas[i].yMax));
                Assert.That(areas[i].xMax, Is.LessThan(1f));
                Assert.That(areas[i].yMax, Is.LessThan(1f));
                for (int j = i + 1; j < areas.Length; j++)
                {
                    Assert.IsFalse(areas[i].Overlaps(areas[j]), $"button areas {i} and {j} overlap");
                }
            }
            // Top to bottom as painted: New Adventure, Continue, Rules, then Options | Quit side by side
            Assert.Greater(MainMenuController.NewAdventureArea.yMin, MainMenuController.ContinueArea.yMax);
            Assert.Greater(MainMenuController.ContinueArea.yMin, MainMenuController.RulesArea.yMax);
            Assert.Greater(MainMenuController.RulesArea.yMin, MainMenuController.OptionsArea.yMax);
            Assert.Less(MainMenuController.OptionsArea.xMax, MainMenuController.QuitArea.xMin);
        }

        [Test]
        public void ArtMenu_BuildsAllFiveButtons_WiredToTheirActions()
        {
            GameObject canvasObj = new GameObject("Test_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            GameObject menuObj = new GameObject("MainMenu");
            menuObj.transform.SetParent(canvasObj.transform, false);
            try
            {
                MainMenuController menu = menuObj.AddComponent<MainMenuController>();
                menu.EnsureMenuBuilt();   // Awake does not run in Edit Mode
                Transform panel = canvasObj.transform.Find("MainMenuPanel");
                Assert.IsNotNull(panel, "menu panel");
                Assert.IsNotNull(panel.Find("Menu_Art"), "concept art layer");
                Assert.IsNull(panel.Find("Title_Text"), "the painted title replaces the text title");

                string[] names = { "NewGame_Btn", "Continue_Btn", "Rules_Btn", "Options_Btn", "Quit_Btn" };
                foreach (string n in names)
                {
                    Transform t = panel.Find("Menu_Art/Menu_Buttons/" + n);
                    Assert.IsNotNull(t, n);
                    Button b = t.GetComponent<Button>();
                    Assert.IsNotNull(b, n + " button");
                }

                // Options opens and closes the volume window
                Assert.IsNotNull(menu.OptionsPanel);
                Assert.IsFalse(menu.OptionsPanel.activeSelf);
                panel.Find("Menu_Art/Menu_Buttons/Options_Btn").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(menu.OptionsPanel.activeSelf, "Options opens the volume window");
                Assert.IsNotNull(menu.OptionsPanel.transform.Find("OptionsModal_Box/Music_Slider"));
                Assert.IsNotNull(menu.OptionsPanel.transform.Find("OptionsModal_Box/Sound Effects_Slider"));
                menu.CloseOptions();
                Assert.IsFalse(menu.OptionsPanel.activeSelf);

                // In the Editor (as in the browser) Quit explains how to leave instead of closing
                Assert.IsFalse(MainMenuController.QuitClosesApplication);
                panel.Find("Menu_Art/Menu_Buttons/Quit_Btn").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(menu.QuitNotePanel.activeSelf, "Quit shows the close-the-tab note");
                menu.CloseQuitNote();
                Assert.IsFalse(menu.QuitNotePanel.activeSelf);

                // Rules still opens the rules window
                panel.Find("Menu_Art/Menu_Buttons/Rules_Btn").GetComponent<Button>().onClick.Invoke();
                Assert.IsTrue(panel.Find("RulesModal").gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(canvasObj);
                GameObject es = GameObject.Find("EventSystem");
                if (es != null) Object.DestroyImmediate(es);
            }
        }

    }
}

