using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using CastleOfTheD20.Core;
using CastleOfTheD20.UI;
using CastleOfTheD20.World;

namespace CastleOfTheD20.Tests
{
    /// <summary>
    /// The pirate's cannon (2026-12-03): the ballistic impact, the solved muzzle speed, the aim-to-DC mapping,
    /// the spotter's calls, the solved firing solution of a primitive gun, and the breach opening the cove.
    /// </summary>
    [TestFixture]
    public class PirateQuestTests
    {
        private readonly List<Object> spawned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            StoryFlags.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null) Object.DestroyImmediate(spawned[i]);
            }
            spawned.Clear();
            if (LockpickMinigameUI.Instance != null) Object.DestroyImmediate(LockpickMinigameUI.Instance.gameObject);
            StoryFlags.Clear();
        }

        [Test]
        public void LaunchDirection_YawIsClockwiseFromZ_ElevationRaises()
        {
            Vector3 east = CannonBallistics.LaunchDirection(90f, 0f);
            Assert.AreEqual(1f, east.x, 1e-4f);
            Assert.AreEqual(0f, east.z, 1e-4f);
            Vector3 up = CannonBallistics.LaunchDirection(0f, 30f);
            Assert.AreEqual(0.5f, up.y, 1e-4f);
            Assert.Greater(up.z, 0f);
        }

        [Test]
        public void Impact_OnFlatGround_MatchesTheRangeFormula()
        {
            const float v = 14f;
            Vector3 hit45 = CannonBallistics.Impact(Vector3.zero, 0f, 45f, v, 0f);
            Assert.AreEqual(v * v / CannonBallistics.Gravity, hit45.z, 0.01f);
            Assert.AreEqual(0f, hit45.x, 0.01f);

            Vector3 hit20 = CannonBallistics.Impact(Vector3.zero, 0f, 20f, v, 0f);
            Assert.AreEqual(v * v * Mathf.Sin(40f * Mathf.Deg2Rad) / CannonBallistics.Gravity, hit20.z, 0.01f);
            Assert.Less(hit20.z, hit45.z);
        }

        [Test]
        public void Impact_FromABluff_LandsFartherThanOnTheFlat()
        {
            Vector3 flat = CannonBallistics.Impact(Vector3.zero, 0f, 15f, 12f, 0f);
            Vector3 bluff = CannonBallistics.Impact(new Vector3(0f, 2f, 0f), 0f, 15f, 12f, 0f);
            Assert.Greater(bluff.z, flat.z);
            Assert.AreEqual(0f, bluff.y, 1e-4f);
        }

        [Test]
        public void SpeedFor_PutsTheBallOnTheTarget()
        {
            Vector3 muzzle = new Vector3(-6f, 2.3f, -1f);
            Vector3 target = new Vector3(6f, 1.2f, 9f);
            float yaw = CannonBallistics.YawTo(muzzle, target);
            foreach (float e in new[] { 12f, 18f, 25f, 35f })
            {
                float v = CannonBallistics.SpeedFor(muzzle, target, e);
                Assert.Greater(v, 0f);
                Vector3 hit = CannonBallistics.Impact(muzzle, yaw, e, v, target.y);
                Assert.Less(CannonBallistics.FlatDistance(hit, target), 0.01f, $"elevation {e}");
            }
            Assert.Less(CannonBallistics.SpeedFor(Vector3.zero, new Vector3(0f, 10f, 5f), 10f), 0f, "too flat to climb that high");
        }

        [Test]
        public void AimError_MapsToDc()
        {
            Assert.AreEqual(8, CannonBallistics.DcForAim(0f));
            Assert.AreEqual(8, CannonBallistics.DcForAim(1.5f));
            Assert.AreEqual(14, CannonBallistics.DcForAim(1.6f));
            Assert.AreEqual(14, CannonBallistics.DcForAim(4f));
            Assert.AreEqual(CannonBallistics.SureMiss, CannonBallistics.DcForAim(4.1f));
        }

        [Test]
        public void MissCall_SaysLongShortOrWide()
        {
            Vector3 gun = Vector3.zero;
            Vector3 target = new Vector3(0f, 0f, 15f);
            Assert.AreEqual("Long!", CannonBallistics.MissCall(gun, target, new Vector3(0.5f, 0f, 21f)));
            Assert.AreEqual("Short!", CannonBallistics.MissCall(gun, target, new Vector3(-0.5f, 0f, 9f)));
            Assert.AreEqual("Wide!", CannonBallistics.MissCall(gun, target, new Vector3(6f, 0f, 16f)));
        }

        [Test]
        public void SolvedGun_LaidOnTheSolution_IsSpotOn_AndFarOffIsASureMiss()
        {
            PowderbeardCannon gun = MakeGun(out _, out _);
            gun.SolveForTarget();
            Assert.IsTrue(gun.IsSolved);
            Assert.AreEqual(Mathf.Round(gun.TargetElevation), gun.TargetElevation, 1e-4f, "whole-degree elevation");

            gun.SetAim(gun.TargetYaw, gun.TargetElevation);
            Assert.Less(gun.AimError, 0.05f);
            Assert.AreEqual(CannonBallistics.SpotOnDc, gun.AimDc);

            gun.SetAim(Mathf.Round(gun.TargetYaw), gun.TargetElevation);
            Assert.AreEqual(CannonBallistics.SpotOnDc, gun.AimDc, "the slider's whole degrees still hit");

            gun.SetAim(gun.TargetYaw + 30f, gun.TargetElevation);
            Assert.AreEqual(CannonBallistics.SureMiss, gun.AimDc);
            gun.SetAim(gun.TargetYaw, gun.TargetElevation + 15f);
            Assert.AreEqual(CannonBallistics.SureMiss, gun.AimDc);
        }

        [Test]
        public void Riddle_NamesTheLeaningPost_InHands()
        {
            PowderbeardCannon gun = MakeGun(out _, out _);
            GameObject post = Track(new GameObject("Mark_LeaningPost"));
            post.transform.position = new Vector3(2f, 0f, 14f);
            gun.LeaningPost = post.transform;
            gun.SolveForTarget();
            string riddle = gun.BuildRiddle();
            StringAssert.Contains("leaning post", riddle);
            StringAssert.Contains("hand", riddle);

            // Laying the gun as the riddle says (post + whole hands) lands within the spot-on ring
            int hands = Mathf.RoundToInt((gun.TargetYaw - gun.BearingOf(post.transform)) / PowderbeardCannon.HandDegrees);
            gun.SetAim(Mathf.Round(gun.BearingOf(post.transform)) + hands * PowderbeardCannon.HandDegrees, gun.TargetElevation);
            Assert.AreEqual(CannonBallistics.SpotOnDc, gun.AimDc);
        }

        [Test]
        public void Breach_SetsFlag_ClearsTheWall_ShowsChest()
        {
            PowderbeardCannon gun = MakeGun(out GameObject wall, out GameObject chest);
            chest.SetActive(false);
            gun.Breach();
            Assert.IsTrue(StoryFlags.Has(PowderbeardCannon.CoveOpenedFlag));
            Assert.IsTrue(gun.IsOpened);
            Assert.IsFalse(wall.activeSelf);
            Assert.IsFalse(wall.GetComponent<Collider>().enabled);
            Assert.IsTrue(chest.activeSelf);
        }

        private PowderbeardCannon MakeGun(out GameObject wall, out GameObject chest)
        {
            GameObject root = Track(new GameObject("Cannon"));
            root.transform.position = new Vector3(-6f, 1.5f, -1f);
            root.transform.rotation = Quaternion.Euler(0f, 30f, 0f);
            Transform pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, 0.6f, 0f);
            Transform barrel = new GameObject("Barrel").transform;
            barrel.SetParent(pivot, false);
            Transform muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(barrel, false);
            muzzle.localPosition = new Vector3(0f, 0f, 1.4f);

            wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.name = "SeaWall";
            wall.transform.position = new Vector3(6f, 1.2f, 9f);
            wall.transform.localScale = new Vector3(4f, 2.4f, 1f);
            chest = Track(new GameObject("Chest"));

            PowderbeardCannon gun = root.AddComponent<PowderbeardCannon>();
            gun.Pivot = pivot;
            gun.Barrel = barrel;
            gun.Muzzle = muzzle;
            gun.SeaWall = wall.transform;
            gun.WallPieces = new[] { wall.transform };
            gun.Blockers = new Collider[] { wall.GetComponent<Collider>() };
            gun.RewardChest = chest;
            return gun;
        }

        private GameObject Track(GameObject go)
        {
            spawned.Add(go);
            return go;
        }
    }
}
