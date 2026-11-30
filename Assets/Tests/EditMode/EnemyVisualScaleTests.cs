using CastleOfTheD20.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The NPC-kit characters swapped in on 2026-11-30 were half the heroes' size and turned their backs once their
    /// idle played (Vili: Curse Cultist and the marsh pumpkin-head tiny in combat). Every fixed visual must stand at
    /// its target height with its animated body facing the unit's forward, the way FaceTowards turns it.
    /// </summary>
    public class EnemyVisualScaleTests
    {
        [Test]
        public void KitVisuals_HaveHeroScaleAndFaceForwardWhenAnimated()
        {
            foreach (var kv in EnemyVisualFix.PrefabTargets)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(kv.Key);
                Assert.IsNotNull(asset, kv.Key);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                try
                {
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    EnemyVisualAudit.SampleIdle(go);
                    var b = EnemyVisualAudit.VisualBounds(go, out bool any);
                    Assert.IsTrue(any, kv.Key + " has no mesh");
                    Assert.AreEqual(kv.Value, b.size.y, 0.15f, kv.Key + " height");
                    Vector3 f = EnemyVisualAudit.ModelForward(go, out string how);
                    Assert.AreEqual("human", how, kv.Key + " should have a humanoid rig");
                    Assert.Greater(Vector3.Dot(f, Vector3.forward), 0.5f, kv.Key + " faces backwards when animated");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void KitVisuals_AreNotSmallerThanHalfAHero()
        {
            // heroes stand about 3.1-3.3 units tall (Maren, Kestrel, Elisa); the smallest kit fighter is the Gourdling
            foreach (var kv in EnemyVisualFix.PrefabTargets)
                Assert.GreaterOrEqual(kv.Value, 2.0f, kv.Key);
        }
    }
}
