using UnityEngine;

namespace CastleOfTheD20.World
{
    /// <summary>
    /// The bard's stone song on its own (no Unity objects), so it can be tested (2026-12-03): three rounds of
    /// 3, 4 and 5 notes over five stones. Each round's phrase is drawn from a fixed seed, so it is the same on
    /// every try and never repeats a note twice in a row. A wrong note sends the hero back to the start of the
    /// round; finishing the last round finishes the song.
    /// </summary>
    public sealed class StoneMelody
    {
        /// <summary>What a played note did.</summary>
        public enum PressResult { Ignored, Correct, Wrong, RoundComplete, Finished }

        /// <summary>Notes in each round's phrase.</summary>
        public static readonly int[] RoundLengths = { 3, 4, 5 };

        /// <summary>Number of stones (and strings).</summary>
        public const int NoteCount = 5;

        /// <summary>Seed the station uses.</summary>
        public const int DefaultSeed = 1207;

        private readonly int[][] phrases;
        private int round;
        private int progress;

        public StoneMelody(int seed = DefaultSeed)
        {
            phrases = new int[RoundLengths.Length][];
            for (int r = 0; r < RoundLengths.Length; r++) phrases[r] = MakePhrase(seed, r, RoundLengths[r]);
        }

        /// <summary>Rounds in the song.</summary>
        public int RoundCount => phrases.Length;

        /// <summary>The round being played (0-based); equals <see cref="RoundCount"/> when the song is done.</summary>
        public int Round => round;

        /// <summary>Notes already played right in this round.</summary>
        public int Progress => progress;

        /// <summary>Whether every round has been sung back.</summary>
        public bool IsFinished => round >= phrases.Length;

        /// <summary>The phrase of a round (the stored array; do not change it).</summary>
        public int[] Phrase(int r) => r >= 0 && r < phrases.Length ? phrases[r] : System.Array.Empty<int>();

        /// <summary>The phrase of the current round (empty when finished).</summary>
        public int[] CurrentPhrase => Phrase(round);

        /// <summary>The note expected next, or -1 when the song is done.</summary>
        public int Expected => IsFinished ? -1 : phrases[round][progress];

        /// <summary>Plays one note.</summary>
        public PressResult Press(int note)
        {
            if (IsFinished || note < 0 || note >= NoteCount) return PressResult.Ignored;
            if (phrases[round][progress] != note)
            {
                progress = 0;
                return PressResult.Wrong;
            }
            progress++;
            if (progress < phrases[round].Length) return PressResult.Correct;
            progress = 0;
            round++;
            return IsFinished ? PressResult.Finished : PressResult.RoundComplete;
        }

        /// <summary>Starts the current round over (the panel was closed mid-phrase).</summary>
        public void RestartRound() => progress = 0;

        /// <summary>A round's phrase: notes 0..4 from a seed per round, no note twice in a row.</summary>
        public static int[] MakePhrase(int seed, int round, int length)
        {
            System.Random rng = new System.Random(unchecked(seed * 31 + round * 7919 + 17));
            int[] notes = new int[Mathf.Max(0, length)];
            int last = -1;
            for (int i = 0; i < notes.Length; i++)
            {
                int n = rng.Next(NoteCount - (last >= 0 ? 1 : 0));
                if (last >= 0 && n >= last) n++;
                notes[i] = n;
                last = n;
            }
            return notes;
        }
    }

    /// <summary>
    /// The five stones' notes (2026-12-03): plucked-string tones on a major pentatonic (C D E G A), synthesised
    /// once (Karplus-Strong plus a little sine) and kept, so playing a note never allocates.
    /// </summary>
    public static class StoneNotes
    {
        /// <summary>Pitch of each stone, in Hz.</summary>
        public static readonly float[] Frequencies = { 523.25f, 587.33f, 659.25f, 783.99f, 880.00f };

        /// <summary>Letter name of each stone's note.</summary>
        public static readonly string[] Names = { "C", "D", "E", "G", "A" };

        private const int SampleRate = 22050;
        private const float Seconds = 1.4f;

        private static readonly AudioClip[] cache = new AudioClip[5];

        /// <summary>The clip of a note (built on first use).</summary>
        public static AudioClip Get(int note)
        {
            if (note < 0 || note >= cache.Length) return null;
            if (cache[note] == null) cache[note] = Build(note);
            return cache[note];
        }

        private static AudioClip Build(int note)
        {
            float freq = Frequencies[note];
            int samples = Mathf.RoundToInt(SampleRate * Seconds);
            float[] data = new float[samples];

            // Karplus-Strong: a burst of noise in a delay line, averaged each pass, rings like a plucked string
            int period = Mathf.Max(2, Mathf.RoundToInt(SampleRate / freq));
            float[] line = new float[period];
            System.Random rng = new System.Random(4021 + note);
            for (int i = 0; i < period; i++) line[i] = (float)(rng.NextDouble() * 2.0 - 1.0);

            float phase = 0f;
            float step = 2f * Mathf.PI * freq / SampleRate;
            int idx = 0;
            for (int i = 0; i < samples; i++)
            {
                int next = (idx + 1) % period;
                float pluck = line[idx];
                line[idx] = 0.5f * (line[idx] + line[next]) * 0.996f;
                idx = next;

                float t = (float)i / SampleRate;
                float bell = Mathf.Sin(phase) * Mathf.Exp(-t * 3.2f);
                phase += step;

                float attack = Mathf.Min(1f, t * 400f);
                float tail = Mathf.Min(1f, (Seconds - t) * 10f);
                data[i] = (pluck * 0.55f + bell * 0.35f) * attack * tail * 0.6f;
            }

            AudioClip clip = AudioClip.Create("SFX_StoneNote_" + Names[note], samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
