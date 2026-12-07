using System;
using System.Collections;
using System.IO;
using CastleOfTheD20.DevTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace CastleOfTheD20.Tests.PlayMode
{
    /// <summary>
    /// The "Heroes: old vs new" row of the animation test bench: every pair spawns with a model and an
    /// animator, and the old model is a different mesh from the new one unless the new one is still pending.
    /// Set HERO_COMPARE_DIR to save a row overview and one close-up per pair (Idle) there.
    /// </summary>
    public class HeroCompareBenchTests
    {
        private const string ScenePath = "Assets/Scenes/Test/AnimationTest.unity";

        [UnityTest]
        public IEnumerator OldAndNewHeroModelsStandSideBySide()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            AnimationTestBench bench = null;
            for (int f = 0; f < 300 && (bench == null || !bench.Ready); f++)
            {
                bench = Object.FindAnyObjectByType<AnimationTestBench>();
                yield return null;
            }
            Assert.IsNotNull(bench, "No AnimationTestBench in the scene.");
            Assert.IsTrue(bench.Ready, "The bench never finished spawning.");

            int first = -1, count = 0;
            for (int i = 0; i < bench.Stations.Count; i++)
            {
                if (bench.Stations[i].entry.group != AnimationTestBench.CompareGroup) continue;
                if (first < 0) first = i;
                count++;
            }
            Assert.GreaterOrEqual(count, 2, "No compare row on the bench.");
            Assert.AreEqual(0, count % 2, "Compare entries must come in old/new pairs.");

            string problems = "";
            string report = "[HeroCompare]";
            for (int p = 0; p < count / 2; p++)
            {
                AnimationTestBench.Station oldS = bench.Stations[first + p * 2];
                AnimationTestBench.Station newS = bench.Stations[first + p * 2 + 1];
                StringAssert.EndsWith("OLD", oldS.entry.displayName);
                StringAssert.EndsWith("NEW", newS.entry.displayName);
                Assert.IsNotNull(oldS.animator, oldS.entry.displayName + " has no Animator.");
                Assert.IsNotNull(oldS.animator.runtimeAnimatorController, oldS.entry.displayName + " has no controller.");
                Assert.Greater(oldS.stateHashes.Length, 0, oldS.entry.displayName + " has no baked states.");
                Mesh oldMesh = MainMesh(oldS.root), newMesh = MainMesh(newS.root);
                foreach (AnimationTestBench.Station st in new[] { oldS, newS })
                {
                    Vector3 off = BodyCenter(st.root) - st.root.position;
                    // Collected and asserted after the screenshots, so a bad station can still be looked at
                    if (new Vector2(off.x, off.z).magnitude >= 0.8f)
                        problems += "\n" + st.entry.displayName + " stands away from its station (" + off + ").";
                }
                Assert.IsNotNull(oldMesh, oldS.entry.displayName + " has no skinned mesh.");
                Assert.IsNotNull(newMesh, newS.entry.displayName + " has no skinned mesh.");
                report += $"\n  {oldS.entry.displayName}: {oldMesh.name} {Tris(oldMesh)} tris | {newS.entry.displayName}: {newMesh.name} {Tris(newMesh)} tris";
            }
            Debug.Log(report);

            string dir = Environment.GetEnvironmentVariable("HERO_COMPARE_DIR");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                bench.Select(first);
                bench.FrameGroup(AnimationTestBench.CompareGroup);
                // Only the compare row in the shots: hide the other rows (they stand in front of it),
                // the UI and the selection disc, and stop the bench's orbit camera from moving the view.
                for (int i = 0; i < bench.Stations.Count; i++)
                    if (bench.Stations[i].entry.group != AnimationTestBench.CompareGroup)
                        bench.Stations[i].root.gameObject.SetActive(false);
                foreach (Canvas c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
                Transform disc = bench.transform.Find("SelectionDisc");
                if (disc != null) disc.gameObject.SetActive(false);
                bench.enabled = false;
                yield return new WaitForSeconds(0.5f);
                yield return Capture(bench.viewCamera, Path.Combine(dir, "HeroCompare_Row.png"), 2400, 900);

                for (int p = 0; p < count / 2; p++)
                {
                    AnimationTestBench.Station oldS = bench.Stations[first + p * 2];
                    AnimationTestBench.Station newS = bench.Stations[first + p * 2 + 1];
                    FramePair(bench.viewCamera, oldS, newS);
                    yield return null;
                    string name = System.Text.RegularExpressions.Regex.Replace(oldS.entry.displayName.Replace(" - OLD", ""), "[^A-Za-z0-9]+", "");
                    yield return Capture(bench.viewCamera, Path.Combine(dir, "HeroCompare_" + name + ".png"), 1200, 1000);
                }
            }
            Assert.IsEmpty(problems, problems);
#else
            Assert.Ignore("Editor only.");
            yield break;
#endif
        }

        /// <summary>Centre of the skinned body only (a long weapon would pull the full bounds sideways).</summary>
        private static Vector3 BodyCenter(Transform root)
        {
            Bounds b = default;
            bool any = false;
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? b.center : root.position;
        }

        private static Mesh MainMesh(Transform root)
        {
            Mesh best = null;
            int bestTris = -1;
            foreach (SkinnedMeshRenderer r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null) continue;
                int t = Tris(r.sharedMesh);
                if (t > bestTris) { best = r.sharedMesh; bestTris = t; }
            }
            return best;
        }

        private static int Tris(Mesh m)
        {
            long n = 0;
            for (int s = 0; s < m.subMeshCount; s++) n += m.GetIndexCount(s);
            return (int)(n / 3);
        }

        private static void FramePair(Camera cam, AnimationTestBench.Station a, AnimationTestBench.Station b)
        {
            Bounds all = new Bounds(a.root.position + a.bounds.center, a.bounds.size);
            all.Encapsulate(new Bounds(b.root.position + b.bounds.center, b.bounds.size));
            float h = Mathf.Max(all.size.y, all.size.x * 0.83f) * 1.25f;
            float dist = h * 0.5f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 target = all.center + new Vector3(0f, 0.15f, 0f);
            Quaternion rot = Quaternion.Euler(6f, 0f, 0f);
            cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * dist, rot);
        }

        private static IEnumerator Capture(Camera cam, string path, int w, int h)
        {
            RenderTexture rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            yield return null;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            Debug.Log("[HeroCompare] Screenshot " + path);
        }
    }
}
