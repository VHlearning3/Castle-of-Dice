using System.Collections.Generic;
using UnityEngine;

namespace CastleOfTheD20.Audio
{
    /// <summary>
    /// Recorded clips under <c>Assets/Resources/Audio</c>, looked up by name. A sound can have several takes:
    /// <c>SwordHit_1</c>, <c>SwordHit_2</c>... (or a single <c>SwordHit</c>); <see cref="Pick"/> returns one at random.
    /// A name without clips returns null, so callers keep their old fallback (the synthesized beeps).
    /// </summary>
    public static class AudioLibrary
    {
        public const string SfxRoot = "Audio/SFX/";
        public const string AmbienceRoot = "Audio/Ambience/";
        public const string BarkRoot = "Audio/Voice/Barks/";
        public const string DialogueRoot = "Audio/Voice/Dialogue/";

        /// <summary>Takes are numbered from 1 up to this.</summary>
        public const int MaxTakes = 4;

        private static readonly Dictionary<string, AudioClip[]> cache = new Dictionary<string, AudioClip[]>();
        private static readonly Dictionary<string, int> lastPick = new Dictionary<string, int>();
        private static readonly AudioClip[] none = new AudioClip[0];
        private static readonly List<AudioClip> scratch = new List<AudioClip>(MaxTakes + 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            cache.Clear();
            lastPick.Clear();
        }

        /// <summary>Every take of the sound at <paramref name="path"/> (a Resources path without extension).</summary>
        public static AudioClip[] Takes(string path)
        {
            if (string.IsNullOrEmpty(path)) return none;
            if (cache.TryGetValue(path, out AudioClip[] found)) return found;

            scratch.Clear();
            AudioClip single = Resources.Load<AudioClip>(path);
            if (single != null) scratch.Add(single);
            for (int i = 1; i <= MaxTakes; i++)
            {
                AudioClip take = Resources.Load<AudioClip>(path + "_" + i);
                if (take == null) break;
                scratch.Add(take);
            }

            found = scratch.Count == 0 ? none : scratch.ToArray();
            cache[path] = found;
            return found;
        }

        /// <summary>One take of the sound at <paramref name="path"/>, not the same one twice in a row; null when there is none.</summary>
        public static AudioClip Pick(string path)
        {
            AudioClip[] takes = Takes(path);
            if (takes.Length == 0) return null;
            if (takes.Length == 1) return takes[0];

            lastPick.TryGetValue(path, out int last);
            int index = Random.Range(0, takes.Length - 1);
            if (index >= last) index++;
            if (index >= takes.Length) index = 0;
            lastPick[path] = index;
            return takes[index];
        }

        /// <summary>A sound effect by name (<c>Resources/Audio/SFX/&lt;name&gt;</c>).</summary>
        public static AudioClip Sfx(string name)
        {
            return string.IsNullOrEmpty(name) ? null : Pick(SfxRoot + name);
        }

        /// <summary>Whether the sound effect <paramref name="name"/> has a recorded clip.</summary>
        public static bool HasSfx(string name)
        {
            return !string.IsNullOrEmpty(name) && Takes(SfxRoot + name).Length > 0;
        }
    }
}
