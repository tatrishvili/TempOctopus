using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Musique générée en code, « pour le fun » en attendant la vraie musique du jeu.
    /// Batterie + basse + nappe sous-marine + mélodie « bulles », en la mineur.
    /// Chaque note de la mélodie devient une bulle : note grave -> ligne de gauche,
    /// médium -> milieu, aiguë -> droite. Plus le niveau monte, plus le tempo et la mélodie s'accélèrent.
    /// </summary>
    public static class MusicTrack
    {
        public const int SampleRate = 44100;

        public struct MelodyNote
        {
            public float time;   // secondes depuis le début du morceau
            public int lane;     // 0 = grave (gauche), 1 = médium, 2 = aigu (droite)
            public float length; // > 0 : bulle longue, bouton à maintenir pendant ce temps (s)
        }

        // par niveau : tempo, probabilité d'une note sur chaque temps, croches en plus
        static readonly float[] Bpm = { 96f, 108f, 120f };
        static readonly float[] NoteChance = { 0.45f, 0.42f, 0.48f };
        static readonly float[] EighthChance = { 0f, 0.03f, 0.07f };
        // bulles longues (quand la note suivante est assez loin) et accords (2 ou 3 boutons en même temps)
        static readonly float[] HoldChance = { 0.25f, 0.3f, 0.3f };
        static readonly float[] ChordChance = { 0.12f, 0.18f, 0.24f };
        static readonly float[] TripleShare = { 0.2f, 0.3f, 0.4f }; // part des accords à 3 boutons

        // la mineur : Am - F - C - G (une mesure chacun)
        static readonly int[] BassRoot = { 45, 41, 48, 43 };
        static readonly int[][] PadChord = { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 } };
        // pentatonique de la mineur sur 1,5 octave : 8 degrés -> 3 lignes
        static readonly int[] Scale = { 69, 72, 74, 76, 79, 81, 84, 86 };

        public static float BeatLength(int level) => 60f / Bpm[Mathf.Clamp(level - 1, 0, 2)];

        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        // grave {0,1,2} -> gauche, médium {3,4} -> milieu, aigu {5,6,7} -> droite
        static int LaneOf(int degree) => degree < 3 ? 0 : degree < 5 ? 1 : 2;
        static readonly int[] LaneLow = { 0, 3, 5 }, LaneHigh = { 2, 4, 7 };

        /// <summary>
        /// Choisit la note suivante en équilibrant les 3 lignes (sinon presque tout tombait au milieu)
        /// et en évitant plus de 2 notes de suite sur la même ligne.
        /// </summary>
        static int NextDegree(System.Random rng, int prevDeg, int[] laneCount, ref int lastLane, ref int run)
        {
            var w = new float[3];
            float sum = 0f;
            for (int l = 0; l < 3; l++)
            {
                w[l] = 1f / (1f + laneCount[l]);
                if (l == lastLane && run >= 2) w[l] = 0f;
                sum += w[l];
            }
            float pick = (float)rng.NextDouble() * sum;
            int lane = 2;
            for (int l = 0; l < 3; l++) { if (pick < w[l]) { lane = l; break; } pick -= w[l]; }
            // dans la ligne choisie, la hauteur la plus proche de la note précédente (mélodie qui chante), parfois une voisine
            int deg = Mathf.Clamp(prevDeg, LaneLow[lane], LaneHigh[lane]);
            if (rng.NextDouble() < 0.4) deg = Mathf.Clamp(deg + rng.Next(-1, 2), LaneLow[lane], LaneHigh[lane]);
            laneCount[lane]++;
            run = lane == lastLane ? run + 1 : 1;
            lastLane = lane;
            return deg;
        }

        /// <summary>Compose et synthétise un morceau d'environ <paramref name="duration"/> secondes.</summary>
        public static AudioClip Build(int level, int seed, float duration, out List<MelodyNote> notes)
        {
            int li = Mathf.Clamp(level - 1, 0, 2);
            float beat = 60f / Bpm[li];
            float bar = beat * 4f;
            int bars = Mathf.CeilToInt(duration / bar);
            var rng = new System.Random(seed);

            // ---- composition : un motif de 4 mesures, rejoué avec variations ----
            var motif = new int[16];         // degré de la note sur chaque temps, -1 = silence
            int deg = 3, lastLane = -1, run = 0;
            var laneCount = new int[3];
            for (int i = 0; i < 16; i++)
            {
                bool strong = i % 4 == 0;
                if (strong || rng.NextDouble() < NoteChance[li])
                {
                    deg = NextDegree(rng, deg, laneCount, ref lastLane, ref run);
                    motif[i] = deg;
                }
                else motif[i] = -1;
            }

            var events = new List<(float t, int deg)>();
            for (int b = 0; b < bars; b++)
            {
                for (int q = 0; q < 4; q++)
                {
                    int i = (b % 4) * 4 + q;
                    int d = motif[i];
                    if (b >= 4 && d >= 0 && rng.NextDouble() < 0.3) // variation au 2e passage : autre hauteur (même ligne), ou un silence
                        d = rng.NextDouble() < 0.25 ? -1 : Mathf.Clamp(d + rng.Next(-1, 2), LaneLow[LaneOf(d)], LaneHigh[LaneOf(d)]);
                    float t = b * bar + q * beat;
                    if (t < 0.6f || t > duration) continue;
                    if (d >= 0)
                    {
                        events.Add((t, d));
                        // petite croche juste après (niveaux 2 et 3)
                        if (rng.NextDouble() < EighthChance[li] && t + beat * 0.5f <= duration)
                            events.Add((t + beat * 0.5f, Mathf.Clamp(d + (rng.Next(0, 2) == 0 ? -1 : 1), 0, Scale.Length - 1)));
                    }
                }
            }
            events.Sort((a, c) => a.t.CompareTo(c.t));

            // bulles longues et accords
            notes = new List<MelodyNote>();
            var melody = new List<(float t, int midi)>();
            var holds = new List<(float t, int midi, float len)>();
            for (int e = 0; e < events.Count; e++)
            {
                var (t, d) = events[e];
                int lane = LaneOf(d);
                float gap = (e + 1 < events.Count ? events[e + 1].t : duration + beat) - t;

                // assez de place avant la note suivante : on la tient (au plus 2 temps)
                if (gap >= 1.5f * beat && rng.NextDouble() < HoldChance[li])
                {
                    float len = Mathf.Min(gap - 0.5f * beat, 2f * beat);
                    notes.Add(new MelodyNote { time = t, lane = lane, length = len });
                    holds.Add((t, Scale[d], len));
                    continue;
                }

                notes.Add(new MelodyNote { time = t, lane = lane });
                melody.Add((t, Scale[d]));

                // accord sur un temps : 1 ou 2 autres lignes en même temps
                bool onBeat = Mathf.Abs(t / beat - Mathf.Round(t / beat)) < 0.01f;
                if (onBeat && rng.NextDouble() < ChordChance[li])
                {
                    int extra = rng.NextDouble() < TripleShare[li] ? 2 : 1;
                    var others = new List<int> { 0, 1, 2 };
                    others.Remove(lane);
                    if (extra == 1 && rng.Next(0, 2) == 0) others.Reverse();
                    for (int k = 0; k < extra; k++)
                    {
                        int l2 = others[k];
                        int d2 = Mathf.Clamp(d, LaneLow[l2], LaneHigh[l2]);
                        notes.Add(new MelodyNote { time = t, lane = l2 });
                        melody.Add((t, Scale[d2]));
                    }
                }
            }

            // ---- synthèse ----
            float length = bars * bar + 2.5f;
            var buf = new float[Mathf.CeilToInt(length * SampleRate)];
            var noise = new System.Random(seed * 7 + 1);

            for (int b = 0; b < bars; b++)
            {
                float t0 = b * bar;
                int chord = b % 4;
                Pad(buf, t0, bar, PadChord[chord]);
                for (int e = 0; e < 8; e++) // croches
                {
                    float t = t0 + e * beat * 0.5f;
                    Bass(buf, t, Hz(BassRoot[chord] + (e % 2 == 1 ? 12 : 0)), e % 2 == 0 ? 0.32f : 0.2f);
                    Hat(buf, t, noise, e % 2 == 1 ? 0.07f : 0.035f);
                }
                Kick(buf, t0);
                Kick(buf, t0 + 2f * beat);
                if (li >= 1) Kick(buf, t0 + 2.5f * beat, 0.6f);
                Clap(buf, t0 + beat, noise);
                Clap(buf, t0 + 3f * beat, noise);
            }
            foreach (var (t, midi) in melody) Bloop(buf, t, Hz(midi));
            foreach (var (t, midi, len) in holds) Sustain(buf, t, Hz(midi), len);

            // mixage : saturation douce + fondus
            int fadeOut = (int)(1.8f * SampleRate);
            for (int i = 0; i < buf.Length; i++)
            {
                float s = (float)System.Math.Tanh(buf[i] * 1.1f) * 0.85f;
                if (i > buf.Length - fadeOut) s *= (buf.Length - i) / (float)fadeOut;
                buf[i] = s;
            }

            var clip = AudioClip.Create($"TempOctopus_Niveau{level}", buf.Length, 1, SampleRate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        // ------------------------------------------------------------------ instruments

        static void Kick(float[] buf, float t, float amp = 1f)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.32f * SampleRate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float f = 45f + 85f * Mathf.Exp(-x * 30f);
                phase += 2 * System.Math.PI * f / SampleRate;
                buf[s0 + i] += (float)System.Math.Sin(phase) * Mathf.Exp(-x * 9f) * 0.75f * amp;
            }
        }

        static void Clap(float[] buf, float t, System.Random rng)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.18f * SampleRate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;   // bruit plus clair
                float tone = Mathf.Sin(2 * Mathf.PI * 190f * x);
                buf[s0 + i] += (hp * 0.22f + tone * 0.12f) * Mathf.Exp(-x * 22f);
            }
        }

        static void Hat(float[] buf, float t, System.Random rng, float amp)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.05f * SampleRate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;
                buf[s0 + i] += hp * amp * Mathf.Exp(-x * 70f);
            }
        }

        static void Bass(float[] buf, float t, float hz, float amp)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.24f * SampleRate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float ph = hz * x;
                float tri = 1f - 4f * Mathf.Abs(ph - Mathf.Floor(ph + 0.5f)); // triangle
                float env = Mathf.Min(1f, x * 200f) * Mathf.Exp(-x * 9f);
                buf[s0 + i] += (tri * 0.6f + Mathf.Sin(2 * Mathf.PI * hz * x) * 0.4f) * env * amp;
            }
        }

        static void Pad(float[] buf, float t, float dur, int[] chord)
        {
            int s0 = (int)(t * SampleRate), n = (int)((dur + 0.4f) * SampleRate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float env = Mathf.Min(1f, x / 0.35f) * Mathf.Clamp01((dur + 0.4f - x) / 0.5f);
                float wob = 1f + 0.004f * Mathf.Sin(2 * Mathf.PI * 4.5f * x); // ondulation « sous l'eau »
                float s = 0f;
                foreach (int m in chord) s += Mathf.Sin(2 * Mathf.PI * Hz(m) * wob * x);
                buf[s0 + i] += s * 0.035f * env;
            }
        }

        /// <summary>Note tenue (bulle longue) : même attaque que la bulle, puis le son reste jusqu'au bout.</summary>
        static void Sustain(float[] buf, float t, float hz, float len)
        {
            int s0 = (int)(t * SampleRate), n = (int)((len + 0.3f) * SampleRate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float vib = 1f + 0.006f * Mathf.Sin(2 * Mathf.PI * 5.5f * x) * Mathf.Min(1f, x * 4f);
                float f = hz * vib * (1f - 0.18f * Mathf.Exp(-x * 60f));
                phase += 2 * System.Math.PI * f / SampleRate;
                float env = Mathf.Min(1f, x * 300f) * (x < len ? 0.75f + 0.25f * Mathf.Exp(-x * 6f) : Mathf.Exp(-(x - len) * 14f));
                buf[s0 + i] += ((float)System.Math.Sin(phase) * 0.8f + (float)System.Math.Sin(2 * phase) * 0.15f) * env * 0.22f;
            }
        }

        /// <summary>Note « bulle » : sinus qui glisse vers le haut à l'attaque, avec une harmonique.</summary>
        static void Bloop(float[] buf, float t, float hz)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.42f * SampleRate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float f = hz * (1f - 0.18f * Mathf.Exp(-x * 60f));
                phase += 2 * System.Math.PI * f / SampleRate;
                float env = Mathf.Min(1f, x * 300f) * Mathf.Exp(-x * 7f);
                buf[s0 + i] += ((float)System.Math.Sin(phase) * 0.8f + (float)System.Math.Sin(2 * phase) * 0.2f) * env * 0.26f;
            }
        }
    }
}
