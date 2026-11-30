using System.Text.RegularExpressions;
using UnityEngine;
using CastleOfTheD20.Bosses;
using CastleOfTheD20.Combat;
using CastleOfTheD20.Core;
using CastleOfTheD20.Dialogue;

namespace CastleOfTheD20.Audio
{
    /// <summary>
    /// Voice acting. Two kinds of clips, both under <c>Resources/Audio/Voice</c>:
    /// <list type="bullet">
    /// <item>Dialogue: one clip per conversation node, found by a hash of the node's text (<see cref="Key"/>), so the
    /// conversations themselves need no audio references. A node without a clip is simply silent. The clips and the
    /// list they were made from come from <c>Tools/Audio</c>; a line whose text changes needs a new clip.</item>
    /// <item>Barks: short shouts of the heroes and bosses (<c>Barks/&lt;who&gt;/&lt;event&gt;_&lt;n&gt;</c>), played by
    /// <see cref="GameAudioHooks"/>.</item>
    /// </list>
    /// Speech has its own two AudioSources (a line is longer than the SFX pool should hold a channel for).
    /// </summary>
    public class VoiceLines : MonoBehaviour
    {
        /// <summary>Volume of all speech, on top of the SFX volume.</summary>
        public static float Volume = 1f;

        /// <summary>Turns all speech off (tests, a future settings toggle).</summary>
        public static bool Enabled = true;

        private static VoiceLines host;
        private static readonly Regex richText = new Regex("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        private AudioSource dialogueSource;
        private AudioSource barkSource;
        private AudioClip pendingBark;
        private float pendingBarkAt;
        private int barkPriority;
        private float nextBarkAllowedAt;

        #region Keys

        /// <summary>The text as it is hashed: no rich text tags, whitespace runs as one space, trimmed.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return whitespace.Replace(richText.Replace(text, string.Empty), " ").Trim();
        }

        /// <summary>The clip name of a dialogue text: 32-bit FNV-1a over its normalized UTF-16 code units, as 8 hex digits.</summary>
        public static string Key(string text)
        {
            string normalized = Normalize(text);
            unchecked
            {
                uint hash = 0x811C9DC5;
                for (int i = 0; i < normalized.Length; i++)
                {
                    char c = normalized[i];
                    hash = (hash ^ (byte)(c & 0xFF)) * 0x01000193;
                    hash = (hash ^ (byte)(c >> 8)) * 0x01000193;
                }
                return hash.ToString("x8");
            }
        }

        /// <summary>
        /// The clip for a dialogue text, or null. Tries the whole text first and then its first paragraph: several
        /// lines get a rules note or a reward added after a blank line ("...\n\n(She presses a purse...)").
        /// </summary>
        public static AudioClip FindDialogueClip(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            AudioClip clip = Resources.Load<AudioClip>(AudioLibrary.DialogueRoot + Key(text));
            if (clip != null) return clip;

            int paragraphEnd = text.IndexOf('\n');
            if (paragraphEnd <= 0) return null;
            return Resources.Load<AudioClip>(AudioLibrary.DialogueRoot + Key(text.Substring(0, paragraphEnd)));
        }

        #endregion

        #region Who speaks

        public const string Roland = "roland";
        public const string Elisa = "elisa";
        public const string Sylvaine = "sylvaine";
        public const string Narrator = "narrator";
        public const string Bram = "bram";
        public const string Maren = "maren";
        public const string Kestrel = "kestrel";
        public const string Grisa = "grisa";
        public const string Fennick = "fennick";
        public const string Wren = "wren";
        public const string Vesper = "vesper";

        /// <summary>The bark folder of a combatant, or null when it has no voice.</summary>
        public static string SlugFor(CombatUnit unit)
        {
            if (unit == null) return null;
            if (unit is PlayerUnit hero)
            {
                if (hero.CharacterClass == null) return Roland;
                switch (hero.CharacterClass.ClassType)
                {
                    case CharacterClassType.Mage: return Elisa;
                    case CharacterClassType.Rogue: return Sylvaine;
                    case CharacterClassType.Warrior: return Roland;
                }
                // The heroes added on 2026-11-30 are matched by the class name, so their barks work as soon as the
                // class exists (CharacterClassType.Pirate / Cleric / ...), without another change here.
                string slug = SlugForClassName(hero.CharacterClass.ClassType.ToString());
                return slug ?? Roland;
            }
            if (unit is CursedCommanderBoss) return "commander";
            if (unit is ShadowMageMalakorBoss) return "witch";
            if (unit is GargoyleKingBoss) return "king";
            if (unit is MirrorTwinBoss) return "twin";
            if (unit is CultistCaster) return "cultist";

            string name = unit.UnitName ?? string.Empty;
            if (Has(name, "Mother Hollow")) return "hollow";
            if (Has(name, "Aldous")) return "aldous";
            if (Has(name, "Cultist") || Has(name, "Acolyte")) return "cultist";
            return null;
        }

        /// <summary>The bark folder of a hero class by its <see cref="CharacterClassType"/> name, or null.</summary>
        public static string SlugForClassName(string className)
        {
            switch (className)
            {
                case "Pirate": return Bram;
                case "Cleric": return Maren;
                case "Ranger": return Kestrel;
                case "Barbarian": return Grisa;
                case "Bard": return Fennick;
                case "Druid": return Wren;
                case "Warlock": return Vesper;
                default: return null;
            }
        }

        private static bool Has(string text, string part)
        {
            return text.IndexOf(part, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        #endregion

        #region Playback

        private static VoiceLines Host()
        {
            if (host != null) return host;
            if (!Application.isPlaying) return null;

            GameObject go = new GameObject("VoiceLines");
            DontDestroyOnLoad(go);
            host = go.AddComponent<VoiceLines>();
            host.dialogueSource = NewSource(go, "Dialogue_Voice");
            host.barkSource = NewSource(go, "Bark_Voice");
            return host;
        }

        private static AudioSource NewSource(GameObject parent, string name)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent.transform);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            return source;
        }

        private static float CurrentVolume()
        {
            float sfx = SFXManager.Instance != null ? SFXManager.Instance.SFXVolume : 0.9f;
            return Mathf.Clamp01(sfx * Volume * 1.1f);
        }

        /// <summary>Whether a dialogue line is being spoken right now.</summary>
        public static bool IsSpeakingDialogue => host != null && host.dialogueSource != null && host.dialogueSource.isPlaying;

        /// <summary>Speaks a conversation node (replacing the previous line). False when the node has no clip.</summary>
        public static bool PlayDialogue(DialogueNodeSO node)
        {
            StopDialogue();
            if (!Enabled || node == null) return false;
            AudioClip clip = FindDialogueClip(node.DialogueText);
            if (clip == null) return false;

            VoiceLines h = Host();
            if (h == null) return false;
            h.pendingBark = null;
            h.barkSource.Stop();
            h.dialogueSource.clip = clip;
            h.dialogueSource.volume = CurrentVolume();
            h.dialogueSource.Play();
            return true;
        }

        public static void StopDialogue()
        {
            if (host != null && host.dialogueSource != null) host.dialogueSource.Stop();
        }

        /// <summary>
        /// A short shout: <paramref name="who"/> is the bark folder, <paramref name="what"/> the event. Barks never talk
        /// over a conversation, and a bark only cuts off another one of lower <paramref name="priority"/>.
        /// </summary>
        /// <param name="chance">0..1, so common events (a hit, a kill) are not voiced every time.</param>
        /// <param name="delay">Seconds to wait, e.g. until the blow has landed.</param>
        public static bool Bark(string who, string what, float chance = 1f, float delay = 0f, int priority = 0)
        {
            if (!Enabled || string.IsNullOrEmpty(who) || string.IsNullOrEmpty(what)) return false;
            if (chance < 1f && Random.value > chance) return false;

            VoiceLines h = Host();
            if (h == null || IsSpeakingDialogue) return false;

            bool busy = h.barkSource.isPlaying || h.pendingBark != null;
            if (busy && priority <= h.barkPriority) return false;
            if (!busy && priority == 0 && Time.unscaledTime < h.nextBarkAllowedAt) return false;

            AudioClip clip = AudioLibrary.Pick(AudioLibrary.BarkRoot + who + "/" + what);
            if (clip == null) return false;

            h.barkPriority = priority;
            h.pendingBark = clip;
            h.pendingBarkAt = Time.unscaledTime + Mathf.Max(0f, delay);
            if (delay <= 0f) h.PlayPending();
            return true;
        }

        /// <summary>Whether <paramref name="who"/> has a recorded bark for <paramref name="what"/>.</summary>
        public static bool HasBark(string who, string what)
        {
            return AudioLibrary.Takes(AudioLibrary.BarkRoot + who + "/" + what).Length > 0;
        }

        private void PlayPending()
        {
            AudioClip clip = pendingBark;
            pendingBark = null;
            if (clip == null || IsSpeakingDialogue) return;
            barkSource.Stop();
            barkSource.clip = clip;
            barkSource.volume = CurrentVolume();
            barkSource.Play();
            // A little air between shouts, so a flurry of hits is not a wall of voices
            nextBarkAllowedAt = Time.unscaledTime + clip.length + 1.2f;
        }

        private void Update()
        {
            if (pendingBark != null && Time.unscaledTime >= pendingBarkAt) PlayPending();
            else if (pendingBark == null && barkPriority != 0 && !barkSource.isPlaying) barkPriority = 0;
        }

        private void OnDestroy()
        {
            if (host == this) host = null;
        }

        #endregion

        #region Conversation hook

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            host = null;
            DialogueController.OnDialogueStarted -= HandleNode;
            DialogueController.OnDialogueStarted += HandleNode;
            DialogueController.OnDialogueUpdated -= HandleNode;
            DialogueController.OnDialogueUpdated += HandleNode;
            DialogueController.OnDialogueEnded -= StopDialogue;
            DialogueController.OnDialogueEnded += StopDialogue;
        }

        private static void HandleNode(DialogueNodeSO node)
        {
            if (!Application.isPlaying) return;
            PlayDialogue(node);
        }

        #endregion
    }
}
