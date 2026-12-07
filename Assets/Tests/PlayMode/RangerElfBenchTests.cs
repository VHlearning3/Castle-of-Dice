using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CastleOfTheD20.DevTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// Kestrel Thornwood with the ranger elf model (2026-12-07) on the animation bench: every controller state is frozen at several moments
    /// (animator.speed 0 + Play(state, 0, t), two frames), measured and, with RANGER_BENCH_DIR set, drawn into
    /// one sheet per state (columns = time, rows = front / side / back three-quarter).
    /// </summary>
    public class RangerElfBenchTests
    {
        private const string ScenePath = "Assets/Scenes/Test/AnimationTest.unity";
        private const string Who = "Kestrel Thornwood";
        private const int Layer = 31;
        private static int CellW = 360, CellH = 420;

        [UnityTest]
        public IEnumerator EveryStatePlays_FeetStayOnTheGround_BowStaysInTheHand()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            AnimationTestBench bench = null;
            for (int f = 0; f < 600 && (bench == null || !bench.Ready); f++)
            {
                bench = Object.FindAnyObjectByType<AnimationTestBench>();
                yield return null;
            }
            Assert.IsNotNull(bench, "No AnimationTestBench in the scene.");
            int idx = -1;
            for (int i = 0; i < bench.Stations.Count; i++)
                if (bench.Stations[i].entry.displayName == Who) idx = i;
            Assert.GreaterOrEqual(idx, 0, Who + " is not on the bench (run AnimationTestSceneBuilder.UpdateEntries).");
            bench.Select(idx);
            AnimationTestBench.Station s = bench.Stations[idx];
            Animator an = s.animator;
            Assert.IsNotNull(an);

            Transform head = Find(s.root, "Head"), handR = Find(s.root, "hand_r"), handL = Find(s.root, "hand_l");
            Transform footL = Find(s.root, "foot_l"), footR = Find(s.root, "foot_r"), pelvis = Find(s.root, "pelvis");
            Transform bow = Find(s.root, "Kestrel_Bow");
            Assert.IsNotNull(bow, "the bow under the hand");
            Assert.IsTrue(bow.gameObject.activeInHierarchy, "her own bow is the one shown");
            Assert.AreEqual("hand_l", bow.parent.name, "the bow sits in the left hand");
            CastleOfTheD20.Combat.BowString bowString = bow.GetComponentInChildren<CastleOfTheD20.Combat.BowString>();
            Assert.IsNotNull(bowString, "the bow has its string");
            float maxDraw = 0f;
            int tris = 0;
            foreach (SkinnedMeshRenderer smr in s.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.gameObject.activeInHierarchy) tris += (int)(smr.sharedMesh.GetIndexCount(0) / 3);
            Assert.Less(tris, 13000, "web model budget");

            string dir = Environment.GetEnvironmentVariable("RANGER_BENCH_DIR");
            string only = Environment.GetEnvironmentVariable("RANGER_BENCH_STATES");   // optional: "Attack,Idle"
            int n = 7;
            int.TryParse(Environment.GetEnvironmentVariable("RANGER_BENCH_SAMPLES"), out int nEnv);
            if (nEnv > 1) n = nEnv;
            bool shots = !string.IsNullOrEmpty(dir);
            // close-ups: RANGER_BENCH_VIEW = "<size>,<centre>,<cell width>,<cell height>" in body heights / pixels, e.g. "0.35,0.80,720,720"
            float viewSize = 0.80f, viewCentre = 0.55f;
            string view = Environment.GetEnvironmentVariable("RANGER_BENCH_VIEW");
            CellW = 360; CellH = 420;
            if (!string.IsNullOrEmpty(view))
            {
                string[] v = view.Split(',');
                viewSize = float.Parse(v[0], CultureInfo.InvariantCulture); viewCentre = float.Parse(v[1], CultureInfo.InvariantCulture);
                if (v.Length > 3) { CellW = int.Parse(v[2]); CellH = int.Parse(v[3]); }
            }
            Camera cam = null;
            RenderTexture rt = null;
            if (shots)
            {
                Directory.CreateDirectory(dir);
                foreach (Transform t in s.root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
                GameObject cg = new GameObject("RangerBenchCam");
                cam = cg.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.55f, 0.58f, 0.62f);
                cam.cullingMask = 1 << Layer;
                cam.orthographic = true;
                cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f;
                rt = new RenderTexture(CellW, CellH, 24);
                cam.targetTexture = rt;
            }

            // body height from the idle pose (station bounds include the bow)
            int idleIdx = Array.IndexOf(s.entry.stateNames, "Idle");
            Assert.GreaterOrEqual(idleIdx, 0);
            yield return Freeze(an, s.stateHashes[idleIdx], 0f);
            float ground = s.root.position.y;
            float bodyH = head.position.y - ground;
            Assert.Greater(bodyH, 2.4f, "she stands hero-sized");
            Assert.Less(bodyH, 3.4f, "she stands hero-sized");
            Vector3 idleHead = head.position, idleHand = handR.position;
            float gripLocal = bow.localPosition.magnitude;

            StringBuilder rep = new StringBuilder("[RangerBench] bodyH " + F(bodyH) + " tris " + tris + "\n");
            for (int j = 0; j < s.stateHashes.Length; j++)
            {
                string state = s.entry.stateNames[j];
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), state) < 0) continue;
                Texture2D sheet = shots ? new Texture2D(CellW * n, CellH * 3, TextureFormat.RGB24, false) : null;
                Vector3 h0 = Vector3.zero, l0 = Vector3.zero, hd0 = Vector3.zero;
                float handTravel = 0f, lhandTravel = 0f, headTravel = 0f, minFoot = 99f, maxFoot = -99f, minHead = 99f;
                for (int k = 0; k < n; k++)
                {
                    float t = 0.97f * k / (n - 1);
                    yield return Freeze(an, s.stateHashes[j], t);
                    AnimatorStateInfo info = an.GetCurrentAnimatorStateInfo(0);
                    Assert.AreEqual(s.stateHashes[j], info.fullPathHash, state + " did not hold at t=" + F(t));
                    if (k == 0) { h0 = handR.position; l0 = handL.position; hd0 = head.position; }
                    handTravel = Mathf.Max(handTravel, (handR.position - h0).magnitude);
                    lhandTravel = Mathf.Max(lhandTravel, (handL.position - l0).magnitude);
                    headTravel = Mathf.Max(headTravel, (head.position - hd0).magnitude);
                    float lowFoot = Mathf.Min(footL.position.y, footR.position.y) - ground;
                    minFoot = Mathf.Min(minFoot, lowFoot); maxFoot = Mathf.Max(maxFoot, lowFoot);
                    minHead = Mathf.Min(minHead, head.position.y - ground);
                    Assert.AreEqual(gripLocal, bow.localPosition.magnitude, 1e-4f, "the bow moved in the hand");
                    yield return null;   // BowString.LateUpdate reads the BowDraw curve of this frame
                    if (state == "Attack") maxDraw = Mathf.Max(maxDraw, bowString.Draw);
                    else Assert.AreEqual(0f, bowString.Draw, 1e-3f, "the string is only drawn in the shot (" + state + ")");
                    if (shots)
                    {
                        Vector3 c = new Vector3(s.root.position.x, ground + bodyH * viewCentre, s.root.position.z);
                        float size = bodyH * viewSize;
                        // the bench turns the line-up to face -Z
                        Shot(cam, rt, sheet, k, 2, c, new Vector3(0f, 0f, -1f), size);            // front
                        Shot(cam, rt, sheet, k, 1, c, new Vector3(-1f, 0f, 0f), size);            // his right side
                        Shot(cam, rt, sheet, k, 0, c, new Vector3(-0.62f, 0.25f, 0.75f), size);   // back three-quarter
                    }
                }
                rep.AppendLine($"  {state}: rHand {F(handTravel / bodyH * 100)} %  lHand {F(lhandTravel / bodyH * 100)} %  head {F(headTravel / bodyH * 100)} %  " +
                               $"lowFoot {F(minFoot)}..{F(maxFoot)}  minHead {F(minHead / bodyH * 100)} %");
                if (shots)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "Ranger_" + state + ".png"), sheet.EncodeToPNG());
                    Object.Destroy(sheet);
                }
                if (state == "Attack") Assert.Greater(handTravel / bodyH, 0.10f, "the attack should draw the string hand");
                if (state == "Die") Assert.Less(minHead / bodyH, 0.45f, "she should end up on the ground");
                if (state != "Die") Assert.Greater(minFoot, -0.12f * bodyH, state + ": a foot sinks through the ground");
            }

            // controls: the same state and time gives the same pose after other states were shown; Idle differs from Die
            yield return Freeze(an, s.stateHashes[idleIdx], 0f);
            float again = (head.position - idleHead).magnitude + (handR.position - idleHand).magnitude;
            rep.AppendLine("  control Idle t0 again: " + F(again));
            Assert.Less(again, 0.01f, "control: Idle t=0 should repeat exactly");
            rep.AppendLine("  string max draw in Attack: " + F(maxDraw));
            Debug.Log(rep.ToString());
            if (string.IsNullOrEmpty(only) || Array.IndexOf(only.Split(','), "Attack") >= 0)
                Assert.Greater(maxDraw, 0.9f, "the shot pulls the string to the draw hand");
            if (shots) File.WriteAllText(Path.Combine(dir, "report.txt"), rep.ToString());

            an.speed = 1f;
            if (cam != null) { cam.targetTexture = null; Object.Destroy(cam.gameObject); rt.Release(); Object.Destroy(rt); }
#else
            Assert.Ignore("Editor only.");
            yield break;
#endif
        }

        private static IEnumerator Freeze(Animator an, int stateHash, float t)
        {
            an.speed = 0f;
            an.Play(stateHash, 0, t);
            yield return null;
            yield return null;
        }

        private static void Shot(Camera cam, RenderTexture rt, Texture2D sheet, int col, int row, Vector3 centre, Vector3 from, float size)
        {
            cam.orthographicSize = size;
            cam.transform.position = centre + from.normalized * 20f;
            cam.transform.rotation = Quaternion.LookRotation(-from.normalized, Vector3.up);
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, CellW, CellH), col * CellW, row * CellH);
            RenderTexture.active = prev;
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    }
}



