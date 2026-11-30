using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CastleOfTheD20.Core;
using CastleOfTheD20.Data;
using CastleOfTheD20.UI;

namespace CastleOfTheD20.Tests.EditMode
{
    /// <summary>Choose Your Hero painted from the concept art (Vili, 2026-11-30).</summary>
    public class HeroSelectArtTests
    {
        [Test]
        public void ArtPieces_AreSpritesInResources()
        {
            foreach (string res in new[]
            {
                MainMenuController.HeroSelectArtResource, MainMenuController.HeroSelectCardResource,
                MainMenuController.HeroSelectPickResource, MainMenuController.HeroSelectLeaderResource,
                MainMenuController.HeroSelectCompanionResource, MainMenuController.HeroSelectDifficultyResource
            })
            {
                Assert.IsNotNull(Resources.Load<Sprite>(res), "Resources/" + res + " must import as a Sprite");
            }
            Sprite bg = Resources.Load<Sprite>(MainMenuController.HeroSelectArtResource);
            Assert.AreEqual(MainMenuController.HeroSelectArtSize.x / MainMenuController.HeroSelectArtSize.y, bg.rect.width / bg.rect.height, 0.01f);
            Assert.AreEqual(0, bg.texture.width % 4);
            Assert.AreEqual(0, bg.texture.height % 4);
        }

        [Test]
        public void EveryRosterHero_HasAPortraitFile_AndThereIsASlotForEach()
        {
            HeroRosterSO roster = HeroRosterSO.Instance;
            Assert.IsNotNull(roster);
            Assert.LessOrEqual(roster.Heroes.Count, MainMenuController.HeroSelectArtSlots, "the painted background has room for ten cards");
            var slots = new List<Rect>();
            for (int i = 0; i < roster.Heroes.Count; i++)
            {
                Assert.IsNotNull(MainMenuController.CroppedPortrait(roster.Heroes[i].ClassType.ToString(), 152f / 159f),
                    "Resources/HeroPortraits/" + roster.Heroes[i].ClassType + ".png");
                Rect s = MainMenuController.ArtCardSlot(i);
                foreach (Rect o in slots) Assert.IsFalse(s.Overlaps(o), "card slots overlap");
                slots.Add(s);
            }
        }

        [Test]
        public void ChooseYourHero_BuildsCardsFromTheRoster_AndButtonsWork()
        {
            GameObject canvasObj = new GameObject("Test_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            GameObject menuObj = new GameObject("MainMenu");
            menuObj.transform.SetParent(canvasObj.transform, false);
            try
            {
                MainMenuController menu = menuObj.AddComponent<MainMenuController>();
                menu.EnsureMenuBuilt();
                menu.OpenClassSelection();
                Assert.IsTrue(menu.HeroSelectUsesArt, "the painted screen is used");
                RectTransform space = menu.HeroSelectArtSpace;
                HeroRosterSO roster = HeroRosterSO.Instance;
                Assert.AreEqual(roster.Heroes.Count, menu.PickerCards.Count);

                for (int i = 0; i < roster.Heroes.Count; i++)
                {
                    Transform card = menu.PickerCards[i];
                    Assert.AreSame(space, card.parent);
                    Assert.AreEqual((i + 1).ToString(), card.Find("Number").GetComponent<TextMeshProUGUI>().text);
                    Assert.AreEqual(roster.Heroes[i].CharacterName, card.Find("HeroName").GetComponent<TextMeshProUGUI>().text);
                    Assert.IsNotNull(card.Find("Hero_Portrait").GetComponent<Image>().sprite, card.name + " shows a portrait");
                }

                // Only the art layer is visible: no old layout left on top
                Transform panel = space.parent.parent;
                for (int i = 0; i < panel.childCount; i++)
                    Assert.AreEqual(panel.GetChild(i).name == "HeroSelect_Art", panel.GetChild(i).gameObject.activeSelf, panel.GetChild(i).name);

                Button begin = space.Find("Begin_Btn").GetComponent<Button>();
                Assert.IsFalse(begin.interactable);

                // PICK on the plate: leader, companion, companion; again drops
                Click(menu.PickerCards[4].Find("SelectBtn"));
                Click(menu.PickerCards[0].Find("SelectBtn"));
                Click(menu.PickerCards[9]);
                Assert.AreEqual(roster.Heroes[4], menu.PartyPicks[0]);
                Assert.AreEqual(3, menu.PartyPicks.Count);
                Assert.IsTrue(begin.interactable);
                Assert.AreEqual("LEADER", Label(menu.PickerCards[4]));
                Assert.AreEqual("COMPANION", Label(menu.PickerCards[0]));
                Assert.AreEqual("PICK", Label(menu.PickerCards[1]));
                StringAssert.Contains(roster.Heroes[4].CharacterName + " (leader)", space.Find("Party_Status").GetComponent<TextMeshProUGUI>().text);
                Click(menu.PickerCards[0].Find("SelectBtn"));
                Assert.AreEqual(2, menu.PartyPicks.Count);
                Assert.AreEqual("PICK", Label(menu.PickerCards[0]));
                Assert.IsFalse(begin.interactable);

                // Difficulty plates
                Click(space.Find("Difficulty_Hard"));
                Assert.AreEqual(DifficultyLevel.Hard, menu.SelectedDifficulty);
                Assert.IsTrue(space.Find("Difficulty_Hard/Selected").gameObject.activeSelf);
                Assert.IsFalse(space.Find("Difficulty_Normal/Selected").gameObject.activeSelf);
                StringAssert.StartsWith("Hard:", space.Find("Difficulty_Description").GetComponent<TextMeshProUGUI>().text);
                Click(space.Find("Difficulty_Easy"));
                Assert.AreEqual(DifficultyLevel.Easy, menu.SelectedDifficulty);

                // Back closes, opening again starts with no picks
                Click(space.Find("Back_Btn"));
                Assert.IsFalse(space.gameObject.activeInHierarchy);
                menu.OpenClassSelection();
                Assert.AreEqual(0, menu.PartyPicks.Count);
                Assert.AreEqual(roster.Heroes.Count, menu.PickerCards.Count);
                Assert.IsNotNull(menu.PickerCards[0]);
            }
            finally
            {
                Object.DestroyImmediate(canvasObj);
                GameObject es = GameObject.Find("EventSystem");
                if (es != null) Object.DestroyImmediate(es);
            }
        }

        private static void Click(Transform t)
        {
            Assert.IsNotNull(t);
            t.GetComponent<Button>().onClick.Invoke();
        }

        private static string Label(Transform card) => card.Find("SelectBtn/Label").GetComponent<TextMeshProUGUI>().text;
    }
}
