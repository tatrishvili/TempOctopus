using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Musique générée en code, « pour le fun » en attendant la vraie musique du jeu.
    /// Un morceau différent par niveau (tonalité, accords, instruments, batterie, rythme), difficulté qui monte doucement :
    ///   1. « Lagon »             : do majeur, 88 BPM, kalimba sous l'eau, notes sur les temps et longues tenues.
    ///   2. « Récif funky »       : mi mineur, 104 BPM, lead carré « wah », rythmes syncopés (contretemps).
    ///   3. « Épave fantôme »     : la mineur harmonique, 116 BPM, cloches, rythme « swing » (ternaire).
    ///   4. « Abysses en colère » : ré mineur harmonique, 126 BPM, lead en dents de scie, croches.
    ///   5. « Tempête finale »    : do mineur harmonique, 140 BPM, lead doublé à l'octave, basse en doubles-croches.
    /// Chaque note de la mélodie devient une bulle : note grave -> ligne de gauche,
    /// médium -> milieu, aiguë -> droite. Les bulles suivent donc le rythme propre à chaque morceau.
    /// Pauses « la table tourne » : la mélodie (donc les bulles) se tait, la musique continue avec un tic par seconde.
    /// </summary>
    public static class MusicTrack
    {
        public const int SampleRate = 44100;

        public struct MelodyNote
        {
            public float time;   // secondes depuis le début du morceau
            public int lane;     // 0 = grave (gauche), 1 = médium, 2 = aigu (droite)
            public float length; // > 0 : bulle longue, bouton à maintenir pendant ce temps (s)
            public int kind;     // 0 = normale, 1 = motif montré (niveau 4), 2 = motif à rejouer de mémoire (invisible, muet)
        }

        public const int KindNormal = 0, KindMemoryShow = 1, KindMemoryPlay = 2;

        /// <summary>
        /// Niveau 4 : section « motif à mémoriser » ajoutée après le morceau (secondes depuis son début).
        /// 2 mesures où le motif est montré, 1 mesure de décompte (4 tics), 2 mesures pour le rejouer à l'aveugle.
        /// </summary>
        public sealed class MemoryInfo
        {
            public float showStart, countStart, playStart, playEnd, beat;
            public int noteCount;
        }

        /// <summary>Mesures ajoutées par la section mémoire : montrer 2, décompte 1, rejouer 2, conclusion 1.</summary>
        public const int MemoryBars = 6;

        /// <summary>
        /// « La table tourne » (secondes depuis le début du morceau) : <see cref="ticks"/> tics régulièrement espacés
        /// de start à start + window (un par seconde du compte à rebours affiché), puis un « ding » ;
        /// aucune note de mélodie (donc aucune bulle) d'un temps avant start jusqu'à resume.
        /// </summary>
        public struct Break { public float start, window, resume; public int ticks; }

        enum Lead { Bloop, Pluck, Saw, Bell }

        /// <summary>Tout ce qui distingue un morceau d'un autre.</summary>
        sealed class Style
        {
            public string name;
            public float bpm;
            public float swing;      // 0 = croches droites ; 0.33 = croches ternaires (le contretemps arrive plus tard)
            public int[] bassRoot;   // une fondamentale par mesure (4 mesures)
            public int[][] chords;   // nappe : un accord par mesure
            public int[] scale;      // 8 degrés : {0,1,2} -> gauche, {3,4} -> milieu, {5,6,7} -> droite

            // Rythme de la mélodie (= des bulles), une mesure par motif, en croches :
            // 'x' = une note, '-' = la note précédente est tenue, '.' = silence.
            // Une note tenue sur 3 croches ou plus devient une bulle longue.
            public string[] cellsA;  // couplet
            public string[] cellsB;  // pont (changement de rythme au 3e passage)
            public string endCell;   // dernière mesure du morceau
            public int tonic;        // degré de la note finale (la tonique)
            public float chordChance, tripleShare; // accords à 2 ou 3 boutons, sur les temps forts

            // Batterie et basse : 16 doubles-croches par mesure.
            // kick/clap : 'x' fort, 'o' léger ; hat : 'x' fermé, 'o' léger, 'O' ouvert ;
            // basse : 'r' fondamentale, 'o' octave, 'f' quinte, '.' silence.
            public string kick, clap, hat, bass;
            public float bassNote;   // durée d'une note de basse (s)
            public float hatDecay;   // plus petit = charleston plus long (shaker)
            public float padGain;
            public bool crash;       // cymbale au début de chaque phrase
            public Lead lead;
            public float leadGain;
            public bool leadDouble;  // mélodie doublée une octave plus bas (son plus épais)
            public float sameLaneGap = 0.3f; // écart minimum (s) entre deux bulles d'affilée sur la même ligne
        }

        static readonly Style[] Styles =
        {
            new Style
            {
                name = "Lagon", bpm = 88f,
                sameLaneGap = 0.6f, // niveau 1 = double appui : deux bulles d'une même ligne au moins à un temps d'écart
                // C - Am - F - G
                bassRoot = new[] { 48, 45, 41, 43 },
                chords = new[] { new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 57, 60, 65 }, new[] { 55, 59, 62 } },
                scale = new[] { 72, 74, 76, 79, 81, 84, 86, 88 }, // pentatonique de do
                // niveau 1 = découverte : bulles simples et quelques bulles longues, pas d'accord
                cellsA = new[] { "x...x.x.", "x---x.x.", "x.x.x---", "x...x---", "x.x.x...", "x-----x." },
                cellsB = new[] { "x.x.x...", "x---x---", "x.x.x.x.", "x...x.x." },
                endCell = "x.x.x---", tonic = 5,
                chordChance = 0f, tripleShare = 0f,
                kick = "x.......x.......",
                clap = "....o.......o...",
                hat  = "x.o.x.o.x.o.x.o.",
                bass = "r.......f...o...",
                bassNote = 0.5f, hatDecay = 35f, padGain = 0.045f, crash = false,
                lead = Lead.Bloop, leadGain = 0.26f,
            },
            new Style
            {
                name = "Récif funky", bpm = 104f,
                // Em7 - A7 - G - D
                bassRoot = new[] { 40, 45, 43, 38 },
                chords = new[] { new[] { 55, 59, 62, 64 }, new[] { 55, 57, 61, 64 }, new[] { 55, 59, 62, 67 }, new[] { 54, 57, 62, 66 } },
                scale = new[] { 64, 67, 69, 71, 74, 76, 79, 81 }, // pentatonique de mi mineur
                cellsA = new[] { "x..x..x.", "x..x....", "x..x.x--", "x--x..x.", ".x.x....", "x..x...x" },
                cellsB = new[] { "x.xx..x.", ".xx.x...", "x----.x.", "x..xx..." },
                endCell = "x..x.x--", tonic = 5,
                chordChance = 0.12f, tripleShare = 0f,   // niveau 2 : accords de 2 bulles seulement (3 au niveau 4)
                kick = "x.....x...x..o..",
                clap = "....x..o....x...",
                hat  = "xoxoxoxoxoxoxoxo",
                bass = "r..r..o.r.f.r.o.",
                bassNote = 0.16f, hatDecay = 80f, padGain = 0.03f, crash = false,
                lead = Lead.Pluck, leadGain = 0.2f,
            },
            new Style
            {
                name = "Épave fantôme", bpm = 116f, swing = 0.33f,
                // Am - Dm - G - E
                bassRoot = new[] { 45, 50, 43, 40 },
                chords = new[] { new[] { 57, 60, 64 }, new[] { 57, 62, 65 }, new[] { 55, 59, 62 }, new[] { 56, 59, 64 } },
                scale = new[] { 69, 71, 72, 76, 77, 80, 81, 84 }, // la mineur harmonique (sol dièse)
                // jamais un contretemps (retardé par le swing) juste avant un temps : ce serait trop serré
                cellsA = new[] { "x...x.x.", "x.xx.x..", "x---x.x.", "x.x.x---", "xx..x...", "x..x.x.." },
                cellsB = new[] { "x.x.x...", "x---x---", "xx.x.x..", "x.x.xx.." },
                endCell = "x.x.x---", tonic = 6,
                chordChance = 0.12f, tripleShare = 0.3f,
                // grille en croches seulement (le swing décale les contretemps)
                kick = "x.....x.x.......",
                clap = "....x.......x...",
                hat  = "x.o.x.o.x.o.x.o.",
                bass = "r...f...o...f...",
                bassNote = 0.4f, hatDecay = 25f, padGain = 0.035f, crash = false,
                lead = Lead.Bell, leadGain = 0.24f,
            },
            new Style
            {
                name = "Abysses en colère", bpm = 126f,
                // Dm - Bb - Gm - A
                bassRoot = new[] { 38, 46, 43, 45 },
                chords = new[] { new[] { 57, 62, 65 }, new[] { 58, 62, 65 }, new[] { 55, 58, 62 }, new[] { 57, 61, 64 } },
                scale = new[] { 62, 65, 67, 69, 70, 73, 74, 77 }, // ré mineur harmonique (do dièse)
                cellsA = new[] { "x.x.x.x.", "x.xx.x..", "x---x.x.", "x...x.x.", "x..xx.x.", "x.x.x..." },
                cellsB = new[] { "x.x.x.xx", "xx.xx.x.", "x---xx..", "x.xx.xx." },
                endCell = "x.x.x---", tonic = 6,
                chordChance = 0.18f, tripleShare = 0.4f,
                kick = "x...x...x...x...",
                clap = "....x.......x..o",
                hat  = "o.O.o.O.o.O.o.O.",
                bass = "r.r.o.r.r.r.o.r.",
                bassNote = 0.12f, hatDecay = 70f, padGain = 0.028f, crash = true,
                lead = Lead.Saw, leadGain = 0.15f,
            },
            new Style
            {
                name = "Tempête finale", bpm = 140f,
                // Cm - Ab - Bb - G
                bassRoot = new[] { 48, 44, 46, 43 },
                chords = new[] { new[] { 60, 63, 67 }, new[] { 60, 63, 68 }, new[] { 58, 62, 65 }, new[] { 59, 62, 67 } },
                scale = new[] { 72, 74, 75, 79, 80, 83, 84, 86 }, // do mineur harmonique (si bécarre)
                cellsA = new[] { "x.x.x.x.", "x.xx.x.x", "x---x.x.", "xx.xx.x.", "x...x.x.", "x..xx.x." },
                cellsB = new[] { "x.x.x.xx", "xx.xx.x.", "x---xx..", "x.xx.xx." },
                endCell = "x.x.x---", tonic = 6,
                chordChance = 0.22f, tripleShare = 0.45f,
                kick = "x...x...x...x.x.",
                clap = "....x.......x...",
                hat  = "x.O.x.O.x.O.xoOo",
                bass = "rrorrrorrrorrrof",
                bassNote = 0.09f, hatDecay = 75f, padGain = 0.03f, crash = true,
                lead = Lead.Saw, leadGain = 0.13f, leadDouble = true,
            },
        };

        /// <summary>Nombre de niveaux qui ont leur propre morceau.</summary>
        public static int SongCount => Styles.Length;

        static Style StyleOf(int level) => Styles[Mathf.Clamp(level - 1, 0, Styles.Length - 1)];

        public static float BeatLength(int level) => 60f / (Christmas ? CarolOf(level).bpm : StyleOf(level).bpm);

        public static float BarLength(int level) => 4f * BeatLength(level);

        /// <summary>Nom du morceau du niveau.</summary>
        public static string SongName(int level) => Christmas ? CarolOf(level).name : StyleOf(level).name;

        /// <summary>Nombre de mesures du morceau : un nombre entier de phrases de 4 mesures, au plus près de la durée voulue.</summary>
        public static int BarCount(int level, float duration) =>
            4 * Mathf.Max(1, Mathf.RoundToInt(duration / (BarLength(level) * 4f)));

        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        static int LaneOf(int degree) => degree < 3 ? 0 : degree < 5 ? 1 : 2;
        static readonly int[] LaneLow = { 0, 3, 5 }, LaneHigh = { 2, 4, 7 };

        /// <summary>Une note de la phrase : position (croches dans la mesure), durée (croches), degré.</summary>
        struct Ev { public int pos, len, deg; }

        // ------------------------------------------------------------------ composition

        /// <summary>
        /// Choisit la note suivante : d'abord la ligne, en équilibrant les 3 lignes et en évitant
        /// plus de 2 notes de suite sur la même ; puis, dans la ligne, la hauteur qui chante le mieux
        /// (proche de la précédente, de préférence une note de l'accord sur les temps forts).
        /// </summary>
        static int NextDegree(System.Random rng, Style st, int prevDeg, int[] chord, bool strong,
                              int[] laneCount, ref int lastLane, ref int run)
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

            int deg = BestInLane(rng, st, lane, prevDeg, chord, strong);
            laneCount[lane]++;
            run = lane == lastLane ? run + 1 : 1;
            lastLane = lane;
            return deg;
        }

        static int BestInLane(System.Random rng, Style st, int lane, int prevDeg, int[] chord, bool strong)
        {
            int best = LaneLow[lane];
            float bestScore = float.MaxValue;
            for (int d = LaneLow[lane]; d <= LaneHigh[lane]; d++)
            {
                bool chordTone = false;
                foreach (int m in chord) if ((st.scale[d] - m) % 12 == 0) chordTone = true;
                float score = Mathf.Abs(d - prevDeg) + (chordTone ? 0f : strong ? 2.5f : 0.6f) + (float)rng.NextDouble() * 1.2f;
                if (score < bestScore) { bestScore = score; best = d; }
            }
            return best;
        }

        /// <summary>Lit un motif "x--x..x." : position et durée (en croches) de chaque note.</summary>
        static List<(int pos, int len)> ParseCell(string cell)
        {
            var res = new List<(int, int)>();
            for (int i = 0; i < cell.Length; i++)
            {
                if (cell[i] != 'x') continue;
                int len = 1;
                while (i + len < cell.Length && cell[i + len] == '-') len++;
                res.Add((i, len));
            }
            return res;
        }

        /// <summary>Compose une phrase de 4 mesures à partir des motifs rythmiques du style.</summary>
        static List<Ev>[] ComposePhrase(System.Random rng, Style st, string[] pool, bool ending,
                                        int[] laneCount, ref int deg, ref int lastLane, ref int run)
        {
            var phrase = new List<Ev>[4];
            string prevCell = null;
            for (int b = 0; b < 4; b++)
            {
                string cell;
                if (ending && b == 3) cell = st.endCell;
                else
                {
                    do cell = pool[rng.Next(pool.Length)]; while (cell == prevCell && pool.Length > 1);
                }
                prevCell = cell;
                phrase[b] = new List<Ev>();
                foreach (var (pos, len) in ParseCell(cell))
                {
                    deg = NextDegree(rng, st, deg, st.chords[b], pos % 4 == 0, laneCount, ref lastLane, ref run);
                    phrase[b].Add(new Ev { pos = pos, len = len, deg = deg });
                }
            }
            return phrase;
        }

        /// <summary>Rejoue une phrase avec des variations : autre hauteur dans la même ligne (les bulles restent reconnaissables), ou un silence.</summary>
        static List<Ev>[] Vary(System.Random rng, List<Ev>[] src)
        {
            var res = new List<Ev>[4];
            for (int b = 0; b < 4; b++)
            {
                res[b] = new List<Ev>();
                for (int i = 0; i < src[b].Count; i++)
                {
                    var e = src[b][i];
                    if (i > 0 && e.len < 3 && rng.NextDouble() < 0.08) continue; // un silence (jamais le 1er temps)
                    if (rng.NextDouble() < 0.3)
                    {
                        int l = LaneOf(e.deg);
                        e.deg = Mathf.Clamp(e.deg + rng.Next(-1, 2), LaneLow[l], LaneHigh[l]);
                    }
                    res[b].Add(e);
                }
            }
            return res;
        }

        /// <summary>
        /// Motif à mémoriser : 2 mesures tirées des motifs du couplet, sans tenue ni accord, 6 à 8 notes ;
        /// lignes équilibrées, jamais deux notes rapprochées sur la même ligne. Renvoie (mesure 0/1, croche, degré).
        /// </summary>
        static List<(int bar, int pos, int deg)> ComposeMemoryPattern(System.Random rng, Style st, float eighth, ref int deg)
        {
            var cells = new List<List<(int pos, int len)>>();
            foreach (var c in st.cellsA) cells.Add(ParseCell(c.Replace('-', '.')));
            List<(int pos, int len)> c0 = cells[0], c1 = cells[0];
            int bestDiff = int.MaxValue;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var a = cells[rng.Next(cells.Count)];
                var b = cells[rng.Next(cells.Count)];
                int n = a.Count + b.Count;
                int diff = n < 6 ? 6 - n : n > 8 ? n - 8 : 0;
                if (diff < bestDiff) { bestDiff = diff; c0 = a; c1 = b; }
                if (diff == 0) break;
            }

            var res = new List<(int, int, int)>();
            int lastLane = -1, run = 0, prevAbs = -99;
            var laneCount = new int[3];
            for (int b = 0; b < 2; b++)
                foreach (var (pos, _) in b == 0 ? c0 : c1)
                {
                    deg = NextDegree(rng, st, deg, st.chords[b], pos % 4 == 0, laneCount, ref lastLane, ref run);
                    int abs = b * 8 + pos;
                    if ((abs - prevAbs) * eighth < Mathf.Max(0.3f, st.sameLaneGap) && res.Count > 0 && LaneOf(deg) == LaneOf(res[res.Count - 1].Item3))
                    {
                        int lane = (LaneOf(deg) + 1 + rng.Next(0, 2)) % 3;   // trop serré : une autre ligne
                        deg = BestInLane(rng, st, lane, deg, st.chords[b], false);
                        lastLane = lane; run = 1;
                    }
                    res.Add((b, pos, deg));
                    prevAbs = abs;
                }
            return res;
        }

        // ------------------------------------------------------------------ mode Noël : chants traditionnels
        // Mélodies du domaine public (XIXe siècle et plus anciennes), jouées par notre propre synthé :
        //  niveau 1 « Jingle Bells » (J. Pierpont, 1857), niveau 2 « Deck the Halls » (air gallois traditionnel),
        //  niveau 3 « Joy to the World » (L. Mason d'après Haendel, 1839). Aucun enregistrement : libres de droits.

        /// <summary>Mode Noël : les 3 niveaux jouent les chants de Noël.</summary>
        public static bool Christmas;

        sealed class Carol
        {
            public string name;
            public float bpm;
            public float[] tune;      // paires (note MIDI, durée en temps) ; 0 = silence
            public int[][] bars;      // un accord par mesure (4 temps)
            public float chordChance, tripleShare;
            public string kick, clap;
        }

        static readonly int[] cC = { 60, 64, 67 }, cF = { 60, 65, 69 }, cG = { 59, 62, 67 }, cD = { 62, 66, 69 }, cD7 = { 60, 62, 66 };

        static readonly Carol[] Carols =
        {
            new Carol
            {
                name = "Jingle Bells", bpm = 112f, chordChance = 0f, tripleShare = 0f,
                kick = "x.......x.......", clap = "....x.......x...",
                tune = new float[]
                {
                    76,1, 76,1, 76,2,   76,1, 76,1, 76,2,   76,1, 79,1, 72,1.5f, 74,0.5f,   76,4,
                    77,1, 77,1, 77,1.5f, 77,0.5f,   77,1, 76,1, 76,1, 76,0.5f, 76,0.5f,   76,1, 74,1, 74,1, 76,1,   74,2, 79,2,
                    76,1, 76,1, 76,2,   76,1, 76,1, 76,2,   76,1, 79,1, 72,1.5f, 74,0.5f,   76,4,
                    77,1, 77,1, 77,1.5f, 77,0.5f,   77,1, 76,1, 76,1, 76,0.5f, 76,0.5f,   79,1, 79,1, 77,1, 74,1,   72,4,
                },
                bars = new[] { cC, cC, cC, cC, cF, cC, cD7, cG, cC, cC, cC, cC, cF, cC, cG, cC },
            },
            new Carol
            {
                name = "Deck the Halls", bpm = 116f, chordChance = 0.14f, tripleShare = 0f,
                kick = "x.......x...x...", clap = "....x.......x...",
                tune = new float[]
                {
                    79,1.5f, 77,0.5f, 76,1, 74,1,   72,1, 74,1, 76,1, 72,1,
                    74,0.5f, 76,0.5f, 77,0.5f, 74,0.5f, 76,1.5f, 74,0.5f,   72,1, 71,1, 72,2,
                    79,1.5f, 77,0.5f, 76,1, 74,1,   72,1, 74,1, 76,1, 72,1,
                    74,0.5f, 76,0.5f, 77,0.5f, 74,0.5f, 76,1.5f, 74,0.5f,   72,1, 71,1, 72,2,
                    74,1.5f, 76,0.5f, 77,1, 74,1,   76,1.5f, 77,0.5f, 79,1, 74,1,
                    76,0.5f, 78,0.5f, 79,1, 81,0.5f, 83,0.5f, 84,1,   83,1, 81,1, 79,2,
                    79,1.5f, 77,0.5f, 76,1, 74,1,   72,1, 74,1, 76,1, 72,1,
                    81,0.5f, 81,0.5f, 81,0.5f, 81,0.5f, 79,1.5f, 77,0.5f,   76,1, 74,1, 72,2,
                },
                bars = new[] { cC, cC, cG, cC, cC, cC, cG, cC, cG, cG, cD, cG, cC, cC, cF, cC },
            },
            new Carol
            {
                name = "Joy to the World", bpm = 100f, chordChance = 0.18f, tripleShare = 0.3f,
                kick = "x.....x...x.....", clap = "....x.......x...",
                tune = new float[]
                {
                    84,1, 83,0.75f, 81,0.25f, 79,1.5f, 77,0.5f,   76,1, 74,1, 72,1.5f, 79,0.5f,
                    81,1.5f, 81,0.5f, 83,1.5f, 83,0.5f,   84,3.5f, 84,0.5f,
                    84,0.5f, 83,0.5f, 81,0.5f, 79,0.5f, 79,0.75f, 77,0.25f, 76,0.5f, 84,0.5f,
                    84,0.5f, 83,0.5f, 81,0.5f, 79,0.5f, 79,0.75f, 77,0.25f, 76,1,
                    76,0.5f, 76,0.5f, 76,0.5f, 76,0.5f, 76,0.25f, 77,0.25f, 79,1.5f,
                    77,0.25f, 76,0.25f, 74,0.5f, 74,0.5f, 74,0.25f, 76,0.25f, 77,2,
                    76,0.25f, 74,0.25f, 72,0.5f, 84,1, 81,0.5f, 79,0.75f, 77,0.25f, 76,0.5f,
                    76,1, 74,1, 72,2,
                    84,0.5f, 83,0.5f, 81,0.5f, 79,0.5f, 79,0.75f, 77,0.25f, 76,0.5f, 84,0.5f,
                    84,0.5f, 83,0.5f, 81,0.5f, 79,0.5f, 79,0.75f, 77,0.25f, 76,1,
                    76,0.5f, 76,0.5f, 76,0.5f, 76,0.5f, 76,0.25f, 77,0.25f, 79,1.5f,
                    77,0.25f, 76,0.25f, 74,0.5f, 74,0.5f, 74,0.25f, 76,0.25f, 77,2,
                    76,0.25f, 74,0.25f, 72,0.5f, 84,1, 81,0.5f, 79,0.75f, 77,0.25f, 76,0.5f,
                    76,1, 74,1, 72,2,
                },
                bars = new[] { cC, cG, cF, cC, cC, cC, cC, cG, cC, cC, cC, cC, cC, cG, cC, cC },
            },
        };

        static Carol CarolOf(int level) => Carols[Mathf.Clamp(level - 1, 0, Carols.Length - 1)];

        /// <summary>Chant de Noël du niveau, en boucle sur environ <paramref name="duration"/> secondes.</summary>
        static AudioClip BuildCarol(int level, int seed, float duration, out List<MelodyNote> notes, IList<Break> breaks)
        {
            var ca = CarolOf(level);
            float beat = 60f / ca.bpm, bar = beat * 4f;
            int songBars = BarCount(level, duration);
            var rng = new System.Random(seed);
            bool Silenced(float t, float len)
            {
                if (breaks == null) return false;
                foreach (var br in breaks)
                    if (t + len > br.start - beat && t < br.resume) return true;
                return false;
            }

            // hauteur -> ligne : le tiers grave à gauche, le médium au milieu, l'aigu à droite
            var pitches = new List<int>();
            for (int i = 0; i < ca.tune.Length; i += 2) { int m = (int)ca.tune[i]; if (m > 0 && !pitches.Contains(m)) pitches.Add(m); }
            pitches.Sort();
            int LaneFor(int midi) => Mathf.Clamp(pitches.IndexOf(midi) * 3 / Mathf.Max(1, pitches.Count), 0, 2);

            notes = new List<MelodyNote>();
            var melody = new List<(float t, int midi, float len)>();
            float tuneBeats = 0f;
            for (int i = 1; i < ca.tune.Length; i += 2) tuneBeats += ca.tune[i];
            float pos = 0f, totalBeats = songBars * 4f;
            int lastLane = -1, run = 0;
            float lastT = -10f;
            while (pos < totalBeats - 0.01f)
            {
                for (int i = 0; i < ca.tune.Length && pos < totalBeats - 0.01f; i += 2)
                {
                    int midi = (int)ca.tune[i];
                    float beats = ca.tune[i + 1];
                    float t = pos * beat;
                    pos += beats;
                    if (midi <= 0 || t < 0.6f) continue;
                    // notes tenues (2 temps ou plus) : bulle longue, relâchée un demi-temps avant la suivante
                    float len = beats >= 2f ? (beats - 0.5f) * beat : 0f;
                    if (Silenced(t, len)) continue;
                    int lane = LaneFor(midi);
                    // notes répétées rapprochées : pas plus de 2 de suite sur le même bouton (ça devient pénible)
                    if (lane == lastLane && t - lastT < 0.6f && ++run >= 2) { lane = lane == 1 ? (rng.Next(2) == 0 ? 0 : 2) : 1; run = 0; }
                    else if (lane != lastLane) run = 0;
                    lastLane = lane; lastT = t;
                    notes.Add(new MelodyNote { time = t, lane = lane, length = len });
                    melody.Add((t, midi, len));

                    // accord sur un temps fort, s'il y a de la place
                    bool downbeat = Mathf.Abs(pos - beats - Mathf.Round(pos - beats)) < 0.01f && ((int)Mathf.Round(pos - beats)) % 2 == 0;
                    if (len > 0f || !downbeat || beats < 1f || rng.NextDouble() >= ca.chordChance) continue;
                    int extra = rng.NextDouble() < ca.tripleShare ? 2 : 1;
                    var others = new List<int> { 0, 1, 2 };
                    others.Remove(lane);
                    if (extra == 1 && rng.Next(0, 2) == 0) others.Reverse();
                    var chord = ca.bars[Mathf.FloorToInt((t / bar) + 0.01f) % ca.bars.Length];
                    for (int k = 0; k < extra; k++)
                    {
                        notes.Add(new MelodyNote { time = t, lane = others[k] });
                        melody.Add((t, chord[k % chord.Length] + 12, 0f));
                    }
                }
            }

            // ---- synthèse : clochettes de traîneau, grosse caisse douce, basse, nappe, mélodie en cloches ----
            float length = songBars * bar + 2.5f;
            var buf = new float[Mathf.CeilToInt(length * SampleRate)];
            var noise = new System.Random(seed * 7 + 1);
            float step = beat * 0.25f;
            for (int b = 0; b < songBars; b++)
            {
                float t0 = b * bar;
                var chord = ca.bars[b % ca.bars.Length];
                Pad(buf, t0, bar, chord, 0.04f);
                for (int s = 0; s < 16; s++)
                {
                    float t = t0 + s * step;
                    if (ca.kick[s] != '.') Kick(buf, t, 0.7f);
                    if (ca.clap[s] != '.') Clap(buf, t, noise, 0.35f);
                    // clochettes de traîneau sur chaque croche
                    if (s % 2 == 0) Hat(buf, t, noise, s % 4 == 0 ? 0.05f : 0.035f, 22f);
                    if (s % 8 == 0) Bass(buf, t, Hz(chord[0] - 24), 0.3f, 0.5f);
                    else if (s % 8 == 4) Bass(buf, t, Hz(chord[2] - 24), 0.22f, 0.4f);
                }
            }
            foreach (var (t, midi, len) in melody)
            {
                Voice(buf, t, Hz(midi), len, Lead.Bell, 0.22f);
                Voice(buf, t, Hz(midi + 12), len, Lead.Bell, 0.06f);   // petit scintillement à l'octave
            }
            if (breaks != null)
                foreach (var br in breaks)
                {
                    int n = Mathf.Max(1, br.ticks);
                    Alarm(buf, br.start);
                    for (int k = 0; k < n; k++) Tick(buf, br.start + k * br.window / n, k >= n - 3);
                    Ding(buf, br.start + br.window);
                }
            int fadeOut = (int)(1.8f * SampleRate);
            for (int i = 0; i < buf.Length; i++)
            {
                float s = (float)System.Math.Tanh(buf[i] * 1.1f) * 0.85f;
                if (i > buf.Length - fadeOut) s *= (buf.Length - i) / (float)fadeOut;
                buf[i] = s;
            }
            var clip = AudioClip.Create($"TempOctopus_Noel{level}_{ca.name}", buf.Length, 1, SampleRate, false);
            clip.SetData(buf, 0);
            return clip;
        }

        /// <summary>Compose et synthétise le morceau du niveau, d'environ <paramref name="duration"/> secondes.</summary>
        public static AudioClip Build(int level, int seed, float duration, out List<MelodyNote> notes, IList<Break> breaks = null,
                                      MemoryInfo memory = null)
        {
            if (Christmas) return BuildCarol(level, seed, duration, out notes, breaks);
            var st = StyleOf(level);
            float beat = 60f / st.bpm, eighth = beat * 0.5f, step = beat * 0.25f, bar = beat * 4f;
            // un nombre entier de phrases de 4 mesures, le plus proche de la durée voulue
            int songBars = BarCount(level, duration);
            int phrases = songBars / 4;
            int bars = songBars + (memory != null ? MemoryBars : 0);   // + section « motif à mémoriser »
            var rng = new System.Random(seed);
            // la fin du morceau revient sur l'accord du début (résolution) ; section mémoire : mêmes accords
            // quand on montre le motif et quand on le rejoue (I - II), décompte sur l'accord de la 4e mesure, fin sur I
            int ChordIndex(int b)
            {
                if (b >= songBars) return (b - songBars) switch { 1 => 1, 2 => 3, 4 => 1, _ => 0 };
                return b == songBars - 1 ? 0 : b % 4;
            }
            // temps d'une croche de la mesure (swing : les contretemps arrivent un peu plus tard)
            float At(int barIndex, int pos) => barIndex * bar + pos * eighth + (pos % 2 == 1 ? st.swing * eighth : 0f);
            // pendant « la table tourne », la mélodie se tait : pas de note, donc pas de bulle
            bool Silenced(float t, float len)
            {
                if (breaks == null) return false;
                foreach (var br in breaks)
                    if (t + len > br.start - beat && t < br.resume) return true;
                return false;
            }

            // ---- structure : A A' B A' B' ... (la dernière phrase se termine sur une note tenue) ----
            int deg = 3, lastLane = -1, run = 0;
            var laneCount = new int[3];
            var phraseA = ComposePhrase(rng, st, st.cellsA, false, laneCount, ref deg, ref lastLane, ref run);
            var phraseB = ComposePhrase(rng, st, st.cellsB, false, laneCount, ref deg, ref lastLane, ref run);
            var song = new List<List<Ev>[]>();
            for (int p = 0; p < phrases; p++)
            {
                var src = p % 4 == 2 ? phraseB : phraseA;
                var ph = p == 0 ? phraseA : Vary(rng, src);
                if (p == phrases - 1)
                {
                    // fin : la dernière mesure est remplacée par le motif de fin, qui retombe sur la tonique
                    var end = new List<Ev>();
                    var cells = ParseCell(st.endCell);
                    for (int i = 0; i < cells.Count; i++)
                    {
                        bool last = i == cells.Count - 1;
                        int d = last ? st.tonic : BestInLane(rng, st, i % 3, deg, st.chords[0], cells[i].pos % 4 == 0);
                        end.Add(new Ev { pos = cells[i].pos, len = cells[i].len, deg = d });
                    }
                    ph = new[] { ph[0], ph[1], ph[2], end };
                }
                song.Add(ph);
            }

            // ---- événements : temps, degré, durée ----
            var events = new List<(float t, int deg, float len)>();
            for (int p = 0; p < song.Count; p++)
                for (int b = 0; b < 4; b++)
                    foreach (var e in song[p][b])
                    {
                        float t = At(p * 4 + b, e.pos);
                        // tenue de 3 croches ou plus : bulle longue, relâchée une croche avant la note suivante
                        float len = e.len >= 3 ? At(p * 4 + b, e.pos + e.len - 1) - t : 0f;
                        if (t < 0.6f || Silenced(t, len)) continue;
                        events.Add((t, e.deg, len));
                    }
            events.Sort((a, c) => a.t.CompareTo(c.t));

            // deux notes trop rapprochées ne tombent jamais sur la même ligne
            for (int e = 1; e < events.Count; e++)
            {
                if (events[e].t - events[e - 1].t >= st.sameLaneGap || LaneOf(events[e].deg) != LaneOf(events[e - 1].deg)) continue;
                int avoid = LaneOf(events[e - 1].deg);
                int next = e + 1 < events.Count && events[e + 1].t - events[e].t < st.sameLaneGap ? LaneOf(events[e + 1].deg) : -1;
                int lane = 0;
                while (lane == avoid || lane == next) lane++;
                int bi = ChordIndex(Mathf.FloorToInt(events[e].t / bar));
                events[e] = (events[e].t, BestInLane(rng, st, lane, events[e].deg, st.chords[bi], false), events[e].len);
            }

            // ---- bulles : une par note, plus les accords (2 ou 3 boutons en même temps) ----
            notes = new List<MelodyNote>();
            var melody = new List<(float t, int midi, float len)>();
            for (int e = 0; e < events.Count; e++)
            {
                var (t, d, len) = events[e];
                int lane = LaneOf(d);
                notes.Add(new MelodyNote { time = t, lane = lane, length = len });
                melody.Add((t, st.scale[d], len));
                if (len > 0f) continue;

                // accord seulement sur un temps, et si aucune note ne suit de trop près
                float beatPos = t / beat;
                bool onBeat = Mathf.Abs(beatPos - Mathf.Round(beatPos)) < 0.01f;
                bool roomy = (e + 1 >= events.Count || events[e + 1].t - t >= beat * 0.9f)
                          && (e == 0 || t - events[e - 1].t >= st.sameLaneGap);
                bool downbeat = Mathf.Abs(t / bar - Mathf.Round(t / bar)) < 0.01f;
                float chance = st.chordChance * (downbeat ? 1.6f : 1f);
                if (!onBeat || !roomy || rng.NextDouble() >= chance) continue;

                int extra = rng.NextDouble() < st.tripleShare ? 2 : 1;
                var others = new List<int> { 0, 1, 2 };
                others.Remove(lane);
                if (extra == 1 && rng.Next(0, 2) == 0) others.Reverse();
                int bi = ChordIndex(Mathf.FloorToInt(t / bar + 0.01f));
                for (int k = 0; k < extra; k++)
                {
                    int l2 = others[k];
                    int d2 = BestInLane(rng, st, l2, d, st.chords[bi], true);
                    notes.Add(new MelodyNote { time = t, lane = l2 });
                    melody.Add((t, st.scale[d2], 0f));
                }
            }

            // ---- niveau 4 : motif à mémoriser, montré puis rejoué à l'aveugle ----
            if (memory != null)
            {
                int mb = songBars;
                var pattern = ComposeMemoryPattern(rng, st, eighth, ref deg);
                foreach (var (b, pos, d) in pattern)
                {
                    float t = At(mb + b, pos);
                    notes.Add(new MelodyNote { time = t, lane = LaneOf(d), kind = KindMemoryShow });
                    melody.Add((t, st.scale[d], 0f));
                    // même motif 3 mesures plus tard : bulle invisible, et la mélodie se tait (c'est au joueur)
                    notes.Add(new MelodyNote { time = At(mb + 3 + b, pos), lane = LaneOf(d), kind = KindMemoryPlay });
                }
                memory.showStart = mb * bar;
                memory.countStart = (mb + 2) * bar;
                memory.playStart = (mb + 3) * bar;
                memory.playEnd = (mb + 5) * bar;
                memory.beat = beat;
                memory.noteCount = pattern.Count;
            }

            // ---- synthèse ----
            float length = bars * bar + 2.5f;
            var buf = new float[Mathf.CeilToInt(length * SampleRate)];
            var noise = new System.Random(seed * 7 + 1);

            for (int b = 0; b < bars; b++)
            {
                float t0 = b * bar;
                int ci = ChordIndex(b);
                Pad(buf, t0, bar, st.chords[ci], st.padGain);
                if (st.crash && b % 4 == 0) Crash(buf, t0, noise);
                for (int s = 0; s < 16; s++)
                {
                    float t = t0 + s * step + (s % 4 == 2 ? st.swing * eighth : 0f);
                    char k = st.kick[s], c = st.clap[s], h = st.hat[s], ba = st.bass[s];
                    if (k != '.') Kick(buf, t, k == 'x' ? 1f : 0.55f);
                    if (c != '.') Clap(buf, t, noise, c == 'x' ? 1f : 0.4f);
                    if (h == 'O') Hat(buf, t, noise, 0.06f, 14f);
                    else if (h != '.') Hat(buf, t, noise, h == 'x' ? 0.06f : 0.03f, st.hatDecay);
                    if (ba != '.')
                    {
                        int midi = st.bassRoot[ci] + (ba == 'o' ? 12 : ba == 'f' ? 7 : 0);
                        Bass(buf, t, Hz(midi), s % 4 == 0 ? 0.32f : 0.24f, st.bassNote);
                    }
                }
            }
            foreach (var (t, midi, len) in melody)
            {
                Voice(buf, t, Hz(midi), len, st.lead, st.leadGain);
                if (st.leadDouble) Voice(buf, t, Hz(midi - 12), len, st.lead, st.leadGain * 0.6f);
            }

            // motif à mémoriser : alarme au début, 4 tics de décompte (le dernier aigu), « ding » à la fin
            if (memory != null)
            {
                Alarm(buf, memory.showStart);
                for (int k = 0; k < 4; k++) Tick(buf, memory.countStart + k * beat, k == 3);
                Ding(buf, memory.playEnd);
            }

            // « la table tourne » : alarme, un tic par seconde du compte à rebours (3, 2, 1 plus aigus), puis « ding »
            if (breaks != null)
                foreach (var br in breaks)
                {
                    int n = Mathf.Max(1, br.ticks);
                    Alarm(buf, br.start);
                    for (int k = 0; k < n; k++) Tick(buf, br.start + k * br.window / n, k >= n - 3);
                    Ding(buf, br.start + br.window);
                }

            // mixage : saturation douce + fondu de fin
            int fadeOut = (int)(1.8f * SampleRate);
            for (int i = 0; i < buf.Length; i++)
            {
                float s = (float)System.Math.Tanh(buf[i] * 1.1f) * 0.85f;
                if (i > buf.Length - fadeOut) s *= (buf.Length - i) / (float)fadeOut;
                buf[i] = s;
            }

            var clip = AudioClip.Create($"TempOctopus_Niveau{level}_{st.name}", buf.Length, 1, SampleRate, false);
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

        static void Clap(float[] buf, float t, System.Random rng, float amp = 1f)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.18f * SampleRate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;   // bruit plus clair
                float tone = Mathf.Sin(2 * Mathf.PI * 190f * x);
                buf[s0 + i] += (hp * 0.22f + tone * 0.12f) * Mathf.Exp(-x * 22f) * amp;
            }
        }

        static void Hat(float[] buf, float t, System.Random rng, float amp, float decay)
        {
            int s0 = (int)(t * SampleRate), n = (int)(Mathf.Min(0.4f, 5f / decay) * SampleRate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;
                buf[s0 + i] += hp * amp * Mathf.Exp(-x * decay);
            }
        }

        /// <summary>Cymbale : bruit clair qui s'éteint lentement (début de phrase, niveau 3).</summary>
        static void Crash(float[] buf, float t, System.Random rng)
        {
            int s0 = (int)(t * SampleRate), n = (int)(1.4f * SampleRate);
            float prev = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float w = (float)(rng.NextDouble() * 2 - 1);
                float hp = w - prev; prev = w;
                buf[s0 + i] += hp * 0.08f * Mathf.Exp(-x * 3.2f);
            }
        }

        static void Bass(float[] buf, float t, float hz, float amp, float dur)
        {
            int s0 = (int)(t * SampleRate), n = (int)((dur + 0.05f) * SampleRate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float ph = hz * x;
                float tri = 1f - 4f * Mathf.Abs(ph - Mathf.Floor(ph + 0.5f)); // triangle
                float env = Mathf.Min(1f, x * 200f) * Mathf.Exp(-x * 4f / dur) * Mathf.Clamp01((dur + 0.05f - x) / 0.05f);
                buf[s0 + i] += (tri * 0.6f + Mathf.Sin(2 * Mathf.PI * hz * x) * 0.4f) * env * amp;
            }
        }

        static void Pad(float[] buf, float t, float dur, int[] chord, float gain)
        {
            int s0 = (int)(t * SampleRate), n = (int)((dur + 0.4f) * SampleRate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float env = Mathf.Min(1f, x / 0.35f) * Mathf.Clamp01((dur + 0.4f - x) / 0.5f);
                float wob = 1f + 0.004f * Mathf.Sin(2 * Mathf.PI * 4.5f * x); // ondulation « sous l'eau »
                float s = 0f;
                foreach (int m in chord) s += Mathf.Sin(2 * Mathf.PI * Hz(m) * wob * x);
                buf[s0 + i] += s * gain * env;
            }
        }

        /// <summary>Tic-tac de « la table tourne » : petit bloc de bois, plus aigu et plus fort pour les derniers.</summary>
        static void Tick(float[] buf, float t, bool accent)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.09f * SampleRate);
            float hz = accent ? 1760f : 1175f, amp = accent ? 0.32f : 0.24f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float s = Mathf.Sin(2f * Mathf.PI * hz * x) * 0.7f + Mathf.Sin(2f * Mathf.PI * hz * 2.4f * x) * 0.3f;
                buf[s0 + i] += s * Mathf.Exp(-x * 45f) * amp;
            }
        }

        /// <summary>Alarme au début de « la table tourne » : deux glissandos qui montent.</summary>
        static void Alarm(float[] buf, float t)
        {
            int s0 = (int)(t * SampleRate), n = (int)(0.5f * SampleRate);
            double phase = 0;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float k = (x % 0.25f) / 0.25f;               // deux « whoop » de 0,25 s
                float f = 500f + 600f * k;
                phase += 2 * System.Math.PI * f / SampleRate;
                float env = Mathf.Min(1f, k * 30f) * (1f - k * 0.6f);
                buf[s0 + i] += ((float)System.Math.Sin(phase) * 0.7f + (float)System.Math.Sin(2 * phase) * 0.3f) * env * 0.16f;
            }
        }

        /// <summary>« Ding » de fin de rotation : tout le monde est à sa nouvelle place.</summary>
        static void Ding(float[] buf, float t)
        {
            int s0 = (int)(t * SampleRate), n = (int)(1.2f * SampleRate);
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float s = Mathf.Sin(2f * Mathf.PI * 1568f * x) * 0.7f + Mathf.Sin(2f * Mathf.PI * 1568f * 2.76f * x) * 0.25f * Mathf.Exp(-x * 6f);
                buf[s0 + i] += s * Mathf.Min(1f, x * 400f) * Mathf.Exp(-x * 3.5f) * 0.22f;
            }
        }

        /// <summary>
        /// Note de la mélodie (= une bulle). <paramref name="hold"/> = 0 : note courte ;
        /// sinon le son tient pendant toute la bulle longue, puis s'éteint.
        /// Bloop : sinus qui glisse vers le haut (kalimba sous l'eau) ;
        /// Pluck : onde carrée filtrée qui s'ouvre puis se ferme (« wah ») ;
        /// Saw : deux dents de scie désaccordées, brillantes.
        /// </summary>
        static void Voice(float[] buf, float t, float hz, float hold, Lead kind, float gain)
        {
            bool held = hold > 0f;
            float tail = kind == Lead.Bell ? 0.7f : kind == Lead.Bloop ? 0.42f : 0.3f;
            int s0 = (int)(t * SampleRate), n = (int)(((held ? hold : 0f) + tail) * SampleRate);
            double ph1 = 0, ph2 = 0, ph3 = 0;
            float lp = 0f;
            for (int i = 0; i < n && s0 + i < buf.Length; i++)
            {
                float x = i / (float)SampleRate;
                float vib = held ? 1f + 0.006f * Mathf.Sin(2 * Mathf.PI * 5.5f * x) * Mathf.Min(1f, x * 4f) : 1f;
                float glide = kind == Lead.Bloop ? 1f - 0.18f * Mathf.Exp(-x * 60f) : 1f;
                float f = hz * vib * glide;
                ph1 += f / SampleRate; ph1 -= System.Math.Floor(ph1);
                ph2 += f * 1.006 / SampleRate; ph2 -= System.Math.Floor(ph2);
                ph3 += f * 2.76 / SampleRate; ph3 -= System.Math.Floor(ph3);   // partiel inharmonique (cloche)

                float s, decay;
                switch (kind)
                {
                    case Lead.Pluck:
                    {
                        float sq = ph1 < 0.5 ? 1f : -1f;
                        float cutoff = 500f + 3500f * Mathf.Exp(-x * (held ? 4f : 16f));
                        lp += (1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate)) * (sq - lp);
                        s = lp; decay = 9f;
                        break;
                    }
                    case Lead.Saw:
                    {
                        float saw = (float)(ph1 * 2 - 1) + (float)(ph2 * 2 - 1);
                        float cutoff = 1800f + 3000f * Mathf.Exp(-x * 10f);
                        lp += (1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate)) * (saw * 0.5f - lp);
                        s = lp; decay = 6f;
                        break;
                    }
                    case Lead.Bell:
                        s = Mathf.Sin(2f * Mathf.PI * (float)ph1) * 0.75f + Mathf.Sin(2f * Mathf.PI * (float)ph3) * 0.3f * Mathf.Exp(-x * 9f);
                        decay = 5f;
                        break;
                    default:
                        s = Mathf.Sin(2f * Mathf.PI * (float)ph1) * 0.8f + Mathf.Sin(4f * Mathf.PI * (float)ph1) * 0.2f;
                        decay = 7f;
                        break;
                }

                float env = Mathf.Min(1f, x * 300f) * (!held ? Mathf.Exp(-x * decay)
                          : x < hold ? 0.75f + 0.25f * Mathf.Exp(-x * 6f)
                          : 0.75f * Mathf.Exp(-(x - hold) * 14f));
                buf[s0 + i] += s * env * gain;
            }
        }
    }
}
