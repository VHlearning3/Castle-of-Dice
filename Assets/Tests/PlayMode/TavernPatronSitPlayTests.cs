using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Tavern guests on chairs really sit when the game runs (2026-12-01): each seated guest plays its Sit_ state
    /// on a human avatar, the pelvis rests at chair height (well below standing hip height) and the feet stay on the floor.
    /// </summary>
    public class TavernPatronSitPlayTests
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator SeatedGuests_SitOnTheirChairs()
        {
            LogAssert.ignoreFailingMessages = true;
            SceneManager.LoadScene(TavernEntrance.SceneName);
            for (int i = 0; i < 40; i++) yield return null;

            var seated = new List<TavernPatron>();
            foreach (TavernPatron p in Object.FindObjectsByType<TavernPatron>(FindObjectsSortMode.None))
                if (p.State.StartsWith("Sit")) seated.Add(p);
            Assert.GreaterOrEqual(seated.Count, 2, "the farmer and the elder sit at their tables");

            foreach (TavernPatron p in seated)
            {
                Animator a = p.GetComponentInChildren<Animator>();
                Assert.IsNotNull(a, p.name + " animator");
                Assert.IsTrue(a.avatar != null && a.avatar.isHuman, p.name + " has a human avatar");
                Assert.IsTrue(a.HasState(0, Animator.StringToHash(p.State)), p.name + " animator has " + p.State);
                Assert.IsTrue(a.GetCurrentAnimatorStateInfo(0).IsName(p.State), p.name + " plays " + p.State);

                float floor = p.transform.position.y;
                float hips = a.GetBoneTransform(HumanBodyBones.Hips).position.y - floor;
                float lFoot = a.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - floor;
                float rFoot = a.GetBoneTransform(HumanBodyBones.RightFoot).position.y - floor;
                float head = a.GetBoneTransform(HumanBodyBones.Head).position.y - floor;
                Debug.Log($"[TavernPatronSit] {p.name} hips={hips:F2} feet={lFoot:F2}/{rFoot:F2} head={head:F2}");
                // chair seats in the tavern are ~0.75 high; a standing 3.0 guest has hips at ~1.5
                Assert.That(hips, Is.InRange(0.6f, 1.05f), p.name + " pelvis at chair height");
                Assert.Less(Mathf.Min(lFoot, rFoot), 0.3f, p.name + " feet on the floor");
                Assert.That(head, Is.InRange(1.6f, 2.6f), p.name + " seated head height");
            }
        }
    }
}
