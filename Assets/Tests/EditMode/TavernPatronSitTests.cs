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
