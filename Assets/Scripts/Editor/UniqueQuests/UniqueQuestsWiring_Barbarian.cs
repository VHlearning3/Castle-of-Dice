using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// The barbarian's station (The Collapsed Shaft, 2026-12-03): each of Boulder_1..3 gets a click box with a
    /// <see cref="BoulderHeave"/> (the rock's own colliders are switched off so they neither take clicks nor shape the
    /// NavMesh), a solid blocker closes the mine mouth until all three have rolled aside, and the reward chest
    /// waits at ChestSpot inside the Mine. Anchors: Mine, Boulder_1..3, ChestSpot.
    /// </summary>
    public static partial class UniqueQuestsWiring
    {
        private const string BarbarianRootName = "Barbarian_Quest";

        /// <summary>Where each boulder rolls to (station-local), clear of the mine mouth and of each other.</summary>
        public static readonly Vector3[] BarbarianSideSpots =
        {
            new Vector3(-5.0f, 0f, 6.4f),
            new Vector3(5.0f, 0f, 6.4f),
            new Vector3(-3.2f, 0f, 4.0f)
        };

        /// <summary>The blocker over the mine mouth (station-local centre and size).</summary>
        public static readonly Vector3 BarbarianBlockerCentre = new Vector3(0f, 1.5f, 7.7f);
        public static readonly Vector3 BarbarianBlockerSize = new Vector3(5.6f, 3f, 3.2f);

        static partial void Barbarian(Transform station)
        {
            if (station == null) return;
            Transform chestSpot = RbKit.Find(station, "ChestSpot");
            RbKit.Find(station, "Mine");
            Transform[] rocks = new Transform[RageMeterMath.BoulderCount];
            for (int i = 0; i < rocks.Length; i++)
            {
                rocks[i] = RbKit.Find(station, "Boulder_" + (i + 1));
                if (rocks[i] == null)
                {
                    Debug.LogWarning("[UniqueQuestsWiring] Barbarian station is missing boulder anchors; skipped.");
                    return;
                }
            }

            RbKit.RemoveOld(station, BarbarianRootName);
            for (int i = 0; i < rocks.Length; i++) RbKit.RemoveOld(rocks[i], "Heave_Click");
            GameObject root = new GameObject(BarbarianRootName);
            root.transform.SetParent(station, false);
            Physics.SyncTransforms();

            BoulderShaft shaft = root.AddComponent<BoulderShaft>();

            // Solid blocker (Default layer, so the NavMesh stops at the boulders)
            GameObject blocker = new GameObject("Shaft_Blocker");
            blocker.transform.SetParent(root.transform, false);
            blocker.transform.localPosition = BarbarianBlockerCentre;
            BoxCollider blockerBox = blocker.AddComponent<BoxCollider>();
            blockerBox.size = BarbarianBlockerSize;

            BoulderHeave[] heaves = new BoulderHeave[rocks.Length];
            for (int i = 0; i < rocks.Length; i++)
            {
                Transform rock = rocks[i];
                Bounds bounds;
                bool hasBounds = RbKit.RendererBounds(rock.gameObject, out bounds);
                if (!hasBounds) bounds = new Bounds(rock.position + Vector3.up, new Vector3(2f, 2f, 2f));

                // The rock itself: layer 8, own colliders off (the blocker shapes the NavMesh instead)
                RbKit.SetLayer(rock.gameObject, 8);
                foreach (Collider c in rock.GetComponentsInChildren<Collider>(true)) c.enabled = false;

                // Click box: a child of the rock, so it rolls with it (world-aligned, unscaled)
                GameObject click = new GameObject("Heave_Click");
                click.layer = 8;
                click.transform.SetParent(rock, true);
                click.transform.position = bounds.center;
                click.transform.rotation = Quaternion.identity;
                Vector3 parentScale = rock.lossyScale;
                if (parentScale.x < 0f || parentScale.y < 0f || parentScale.z < 0f)
                {
                    // No BoxCollider under a negative scale: keep the click box beside the rock instead
                    click.transform.SetParent(root.transform, true);
                    Debug.LogWarning($"[UniqueQuestsWiring] {rock.name} has a negative scale; its click box won't roll with it.");
                }
                Vector3 s = click.transform.lossyScale;
                BoxCollider box = click.AddComponent<BoxCollider>();
                box.size = new Vector3(bounds.size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)),
                    bounds.size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)),
                    bounds.size.z / Mathf.Max(0.0001f, Mathf.Abs(s.z)));

                Vector3 side = station.TransformPoint(BarbarianSideSpots[i]);
                side.y = RbKit.GroundY(side, rock.position.y) + (rock.position.y - RbKit.GroundY(rock.position, rock.position.y));
                float radius = Mathf.Max(0.5f, Mathf.Max(bounds.extents.x, bounds.extents.z));

                heaves[i] = click.AddComponent<BoulderHeave>();
                heaves[i].Configure(shaft, i + 1, rock, side, radius);
            }
            shaft.Configure(heaves, new Collider[] { blockerBox });

            // The reward inside the mine, facing the entrance
            if (chestSpot != null)
            {
                Vector3 pos = chestSpot.position;
                pos.y = RbKit.GroundY(pos, chestSpot.position.y);
                RbKit.Chest(root.transform, "Barbarian_Shaft_Chest", pos, station.rotation * Quaternion.Euler(0f, 180f, 0f), CharacterClassType.Barbarian, 40);
            }

            Debug.Log("[UniqueQuestsWiring] Barbarian: 3 boulders, shaft blocker, chest in the mine.");
        }
    }
}
