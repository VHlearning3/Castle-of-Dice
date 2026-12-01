using CastleOfTheD20.Editor;
using CastleOfTheD20.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// 2026-12-01: tavern guests on chairs must have their seated clips. The game's tavern prefabs play the state
    /// their TavernPatron names on an animator that has it; the guests' own UBC animators carry the same four states.
    /// </summary>
    public class TavernPatronSitTests
    {
        [Test]
        public void TavernPrefabs_PlayAStateTheirAnimatorHas()
        {
            foreach (string name in new[] { "Patron_Farmer", "Patron_Elder", "Patron_Lass", "Patron_Sellsword" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/PREFABS/NPCs/Tavern/" + name + ".prefab");
                Assert.IsNotNull(go, name);
                TavernPatron p = go.GetComponent<TavernPatron>();
                Animator a = go.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(p, name + " TavernPatron");
                Assert.IsNotNull(a, name + " Animator");
                Assert.IsTrue(a.avatar != null && a.avatar.isHuman, name + " human avatar");
                AnimationClip clip = TavernPatronSit.ClipFor(a.runtimeAnimatorController as AnimatorController, p.State);
                Assert.IsNotNull(clip, name + " animator has " + p.State);
                Assert.IsTrue(clip.isLooping, name + " " + p.State + " loops");
            }
        }

        /// <summary>Vili 2026-12-01: the tavern grew to 30 x 22.5 so the guests fit; seated guests stay on a chair
        /// (a chair centre is 1.55 from its table's centre) and the door stands in the new south wall.</summary>
        [Test]
        public void BiggerTavern_SeatedGuestsStillAtTheirTables()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(TavernEnlarge.ScenePath);
            Renderer floor = null;
            var tables = new System.Collections.Generic.List<Transform>();
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Floor" && t.GetComponent<Renderer>()) floor = t.GetComponent<Renderer>();
                    if (t.name.StartsWith("Table_") && !t.name.StartsWith("Table_Upper")) tables.Add(t);
                }
            Assert.IsNotNull(floor, "Floor");
            Assert.GreaterOrEqual(floor.bounds.size.x, 30f, "room width");
            Assert.GreaterOrEqual(floor.bounds.size.z, 22.5f, "room depth");
            Assert.AreEqual(7, tables.Count, "ground-floor tables");

            GameObject door = GameObject.Find("Door_Tavern_Village");
            Assert.AreEqual(-7.5f, door.transform.position.x, 0.05f, "door in the middle of the south-west run");
            Assert.AreEqual(-11.3f, door.transform.position.z, 0.1f, "door on the south wall");

            int seated = 0;
            foreach (TavernPatron p in Object.FindObjectsByType<TavernPatron>(FindObjectsSortMode.None))
            {
                if (!p.State.StartsWith("Sit")) continue;
                seated++;
                float best = float.MaxValue;
                foreach (Transform t in tables)
                {
                    Vector3 d = TavernEnlarge.TableCentre(t) - p.transform.position; d.y = 0f;
                    best = Mathf.Min(best, d.magnitude);
                }
                Assert.That(best, Is.InRange(1.3f, 1.7f), p.name + " sits on a chair at a table");
            }
            Assert.GreaterOrEqual(seated, 2);
        }

        [Test]
        public void UbcPatronAnimators_HaveTheTavernStates()
        {
            foreach (string path in TavernPatronSit.UbcControllers)
            {
                var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                Assert.IsNotNull(ac, path);
                foreach (string state in TavernPatronSit.TavernStates)
                    Assert.IsNotNull(TavernPatronSit.ClipFor(ac, state), ac.name + " has " + state);
                Assert.AreEqual("Idle", ac.layers[0].stateMachine.defaultState.name, ac.name + " still starts in Idle");
            }
        }
    }
}
