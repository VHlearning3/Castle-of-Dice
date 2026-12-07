using System;
using System.Collections;
using System.IO;
using System.Linq;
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
    /// Fennick's web model (2026-12-06) on the animation bench, with the real controller running: the lute rides on his
    /// back (spine_03) in every state but the lute clips, which swing it to the front where both hands meet it, and Write
    /// Defaults puts it back afterwards. Set FENNICK_SHOT_DIR to also save one frame per state.
    /// </summary>
    public class FennickLuteBenchTests
    {
        private const string ScenePath = "Assets/Scenes/Test/AnimationTest.unity";

        [UnityTest]
        public IEnumerator Lute_OnBackWhenWalking_InBothHandsWhenPlaying()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            AnimationTestBench bench = null;
            for (int f = 0; f < 300 && (bench == null || !bench.Ready); f++) { bench = Object.FindAnyObjectByType<AnimationTestBench>(); yield return null; }
            Assert.IsNotNull(bench); Assert.IsTrue(bench.Ready);
            int idx = Enumerable.Range(0, bench.Stations.Count).First(i => bench.Stations[i].entry.displayName == "Fennick Larkspur");
            bench.Select(idx);
            bench.SnapCamera();
            Animator anim = bench.Stations[idx].animator;
            Transform root = anim.transform;
            Transform lute = root.GetComponentsInChildren<Transform>(true).First(t => t.name == "Bard_Lute");
            Transform handL = Find(root, "middle_01_l"), handR = Find(root, "middle_01_r"),   // knuckles: what touches the lute
                      head = Find(root, "Head"), foot = Find(root, "foot_l");
            Vector3 backPos = lute.localPosition;
            float body = (head.position - foot.position).magnitude;
            string dir = Environment.GetEnvironmentVariable("FENNICK_SHOT_DIR");
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var log = new StringBuilder("[FennickLute] body " + body.ToString("F2") + "\n");

            string[] states = { "Idle", "Walk", "Run", "CastSpell", "Attack", "Victory", "TakeHit", "DrinkPotion", "Die", "Idle" };
            anim.speed = 0f;
            foreach (string st in states)
            {
                int hash = Animator.StringToHash("Base Layer." + st);
                Assert.IsTrue(anim.HasState(0, hash), "no state " + st);
                float t = st == "Die" ? 0.95f : 0.5f;
                anim.Play(hash, 0, t);
                yield return null; yield return null;
                float fromBack = (lute.localPosition - backPos).magnitude * lute.parent.lossyScale.x / body;
                Vector3 neck = lute.position + lute.up * (0.5f * lute.lossyScale.y);
                Vector3 bellyCentre = lute.position + lute.up * (0.2f * lute.lossyScale.y);
                float lGap = (handL.position - neck).magnitude / body, rGap = (handR.position - bellyCentre).magnitude / body;
                log.AppendLine($"  {st} t{t:F2}: lute from back {fromBack:F2} body, left hand-neck {lGap:F2}, right hand-belly {rGap:F2}");
                Debug.Log("[FennickLute] " + st + $" back {fromBack:F2} L {lGap:F2} R {rGap:F2}");
                bool playing = st == "CastSpell" || st == "Attack" || st == "Victory";
                if (playing)
                {
                    Assert.Greater(fromBack, 0.15f, st + ": lute did not come round to the front");
                    Assert.Less(lGap, 0.08f, st + ": left hand not on the neck");
                    Assert.Less(rGap, 0.1f, st + ": right hand not over the strings");
                }
                else Assert.Less(fromBack, 0.01f, st + ": lute left his back");
                if (!string.IsNullOrEmpty(dir)) yield return Capture(bench, Path.Combine(dir, $"bench_{st}.png"));
            }
            anim.speed = 1f;
            Debug.Log(log.ToString());
#else
            Assert.Ignore("Editor only.");
            yield break;
#endif
        }

        private static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        private static IEnumerator Capture(AnimationTestBench bench, string path)
        {
            Camera cam = bench.viewCamera;
            var rt = new RenderTexture(1280, 960, 24);
            cam.targetTexture = rt;
            yield return null;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 960, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
        }
    }
}
