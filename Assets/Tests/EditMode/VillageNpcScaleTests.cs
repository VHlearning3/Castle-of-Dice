using System.Collections.Generic;
using CastleOfTheD20.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// Vili 2026-11-30: the Oakhaven villagers (Baldur, Barnaby, Mirabel, Othelia) and the tavern folk stood ~2.4-2.8
    /// next to ~3.2 heroes. Each prefab must stand 2.9-3.1 in its idle pose, with its soles on its root (the ground)
    /// and its click capsule reaching the head.
    /// </summary>
    public class VillageNpcScaleTests
    {
        static IEnumerable<string> All()
        {
            foreach (var k in VillageNpcScale.PrefabTargets.Keys) yield return k;
            yield return "Assets/Characters/BlondeElf/BlondeElf.prefab";
        }

        [Test]
        public void VillageNpcs_StandNearHeroHeight_WithFeetOnTheGround()
        {
            foreach (var path in All())
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(asset, path);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                try
                {
                    foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
                    go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    EnemyVisualAudit.SampleIdle(go);
                    var b = EnemyVisualAudit.VisualBounds(go, out bool any);
                    Assert.IsTrue(any, path + " has no mesh");
                    Assert.That(b.size.y, Is.InRange(2.85f, 3.15f), path + " height");
                    // the waitress and the sellsword keep their own small offset (NavMesh walker / already on the floor)
                    bool own = path.Contains("Waitress") || path.Contains("Sellsword");
                    Assert.That(b.min.y, Is.InRange(-0.06f, own ? 0.2f : 0.05f), path + " feet");
                    var cap = go.GetComponent<CapsuleCollider>();
                    if (cap != null) Assert.GreaterOrEqual(cap.center.y + cap.height * 0.5f, b.size.y - 0.2f, path + " click capsule top");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        [Test]
        public void VillageNpcTargets_AreWithinTheAskedRange()
        {
            foreach (var kv in VillageNpcScale.PrefabTargets)
                Assert.That(kv.Value, Is.InRange(2.9f, 3.1f), kv.Key);
        }
    }
}
