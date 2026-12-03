using UnityEditor;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Editor
{
    /// <summary>
    /// Pirate station wiring (2026-12-03), "Powderbeard's Buried Hoard": <see cref="PowderbeardCannon"/> on the
    /// Cannon (Pivot / Barrel / Muzzle, the SeaWall and its pieces, the three landmarks, the chest at ChestSpot),
    /// solved for the wall, and <see cref="PowderbeardChart"/> on the Chart board. Both on layer 8.
    /// </summary>
    public static partial class UniqueQuestsWiring
    {
        static partial void Pirate(Transform station)
        {
            Transform cannonT = Anchor(station, "Cannon");
            Transform chartT = Anchor(station, "Chart");
            Transform wall = Anchor(station, "SeaWall");
            if (cannonT == null || wall == null) return;

            Transform pivot = Anchor(station, "Cannon/Pivot");
            Transform barrel = Anchor(station, "Cannon/Pivot/Barrel");
            Transform muzzle = Anchor(station, "Cannon/Pivot/Barrel/Muzzle");

            // The wall's pieces: its children, or the wall itself when it is one mesh
            Transform[] pieces;
            if (wall.childCount == 0 || wall.GetComponent<Renderer>() != null)
            {
                pieces = new[] { wall };
            }
            else
            {
                pieces = new Transform[wall.childCount];
                for (int i = 0; i < pieces.Length; i++) pieces[i] = wall.GetChild(i);
            }
            Collider[] all = wall.GetComponentsInChildren<Collider>(true);
            int solid = 0;
            for (int i = 0; i < all.Length; i++) if (!all[i].isTrigger) solid++;
            Collider[] blockers = new Collider[solid];
            for (int i = 0, n = 0; i < all.Length; i++) if (!all[i].isTrigger) blockers[n++] = all[i];

            cannonT.gameObject.layer = 8;
            BardPirateKit.EnsureCollider(cannonT);
            PowderbeardCannon cannon = cannonT.GetComponent<PowderbeardCannon>();
            if (cannon == null) cannon = cannonT.gameObject.AddComponent<PowderbeardCannon>();
            cannon.Pivot = pivot;
            cannon.Barrel = barrel;
            cannon.Muzzle = muzzle;
            cannon.SeaWall = wall;
            cannon.WallPieces = pieces;
            cannon.Blockers = blockers;
            cannon.LeaningPost = Anchor(station, "Mark_LeaningPost");
            cannon.CrowsNest = Anchor(station, "Mark_CrowsNest");
            cannon.Rock = Anchor(station, "Mark_Rock");

            Transform spot = Anchor(station, "ChestSpot");
            cannon.RewardChest = spot != null ? BardPirateKit.Chest(station, "Pirate_Cove_Chest", spot, CharacterClassType.Pirate, 60) : null;

            cannon.SolveForTarget();
            EditorUtility.SetDirty(cannon);
            if (pivot != null) EditorUtility.SetDirty(pivot);
            if (barrel != null) EditorUtility.SetDirty(barrel);
            if (cannon.IsSolved)
            {
                Debug.Log($"[UniqueQuestsWiring] Pirate: solution yaw {cannon.TargetYaw:F1}, elevation {cannon.TargetElevation:F0}, " +
                          $"speed {cannon.MuzzleSpeed:F2} m/s, leaning post at {cannon.BearingOf(cannon.LeaningPost):F1}.");
            }
            else
            {
                Debug.LogWarning("[UniqueQuestsWiring] Pirate: no firing solution found for the sea wall (check the Cannon and SeaWall anchors).");
            }

            if (chartT != null)
            {
                chartT.gameObject.layer = 8;
                BardPirateKit.EnsureCollider(chartT);
                PowderbeardChart chart = chartT.GetComponent<PowderbeardChart>();
                if (chart == null) chart = chartT.gameObject.AddComponent<PowderbeardChart>();
                chart.Cannon = cannon;
                EditorUtility.SetDirty(chart);
            }
        }
    }
}
