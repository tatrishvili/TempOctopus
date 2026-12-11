using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Règle spéciale de chaque niveau (en plus de la vitesse, des malus et de la table qui tourne) :
    ///  1. Double appui : 1er appui quand la bulle est sur la boule (il décide PARFAIT / BIEN), 2e appui sur le même
    ///     bouton dans les doubleTapWindow secondes. Sans 2e appui à temps : RATÉ. La bulle reste posée sur la boule
    ///     entre les deux. Bulle longue : double appui puis on garde le 2e appui enfoncé.
    ///  2. Cœurs : 3 cœurs chacun, 3 RATÉ = 1 cœur perdu, plus de cœur = plus de bulles jusqu'à la fin du niveau
    ///     (on garde ses points, on rejoue au niveau 3). Défi de la pieuvre, une fois par niveau, quand plus aucun
    ///     joueur encore en jeu n'a tous ses cœurs : 10 s sans aucun RATÉ = +1 cœur.
    ///  3. Bulle éclatée pour tous : un appui trop tôt / à vide fait éclater, chez tous les joueurs, la prochaine
    ///     bulle de cette ligne. Pour les autres c'est juste une note perdue (pas un raté, combo gardé).
    ///  4. Motif à mémoriser en fin de niveau : montré (bulles + son), décompte 4-3-2-1, puis rejoué à l'aveugle
    ///     (bulles invisibles, mélodie muette). Bonus pour qui le rejoue en entier sans erreur.
    ///  5. Rien de spécial pour l'instant (à décider après les tests).
    /// Un « RATÉ » (RegisterMiss) = bulle laissée passer, appui à vide ou trop tôt, bulle longue lâchée trop tôt,
    /// sardine touchée, 2e appui manquant.
    /// </summary>
    public partial class GameDirector
    {
        [Header("Règles spéciales des niveaux")]
        [Tooltip("Niveau 1 : temps (s) pour faire le 2e appui après le 1er.")]
        public float doubleTapWindow = 0.25f;
        [Tooltip("Niveau 2 : cœurs de chaque joueur.")]
        public int heartsPerPlayer = 3;
        [Tooltip("Niveau 2 : nombre de RATÉ qui font perdre un cœur.")]
        public int missesPerHeart = 3;
        [Tooltip("Niveau 2 : durée du défi de la pieuvre (s).")]
        public float challengeDuration = 10f;
        [Tooltip("Niveau 2 : temps d'annonce du défi avant qu'il commence (s).")]
        public float challengeAnnounce = 2f;
        [Tooltip("Niveau 4 : bonus pour qui rejoue tout le motif sans erreur.")]
        public int memoryPerfectBonus = 500;

        bool DoubleTapLevel => Level == 1;
        bool HeartsLevel => Level == 2;
        bool SharedBurstLevel => Level == 3;
        bool MemoryLevel => Level == 4;

        /// <summary>Règle affichée à l'intro du niveau (null : pas de règle, on affiche l'humeur de la pieuvre).</summary>
        static string LevelRule(int level) => level switch
        {
            1 => "APPUIE 2 FOIS\nSUR CHAQUE BULLE !",
            2 => "3 CŒURS · 3 RATÉS = 1 CŒUR EN MOINS\nPLUS DE CŒUR = OUT POUR CE NIVEAU",
            3 => "UN APPUI RATÉ FAIT ÉCLATER\nLA BULLE DE TOUT LE MONDE !",
            4 => "À LA FIN, RETIENS LE MOTIF\nET REJOUE-LE SANS LES BULLES !",
            _ => null
        };

        /// <summary>L'intro dure plus longtemps quand il y a une règle à lire.</summary>
        float IntroDuration => LevelRule(Level) != null ? 4.5f : 2.5f;

        /// <summary>Joue en ce moment : inscrit dans la partie et pas éliminé du niveau 2.</summary>
        bool Playing(int p) => inGame[p] && !knockedOut[p];

        /// <summary>Remise à zéro au début du rythme de chaque niveau.</summary>
        void ResetLevelRules()
        {
            pendingTaps.Clear();
            challengeOn = challengeDone = false;
            memoryResolved = false;
            for (int p = 0; p < 4; p++)
            {
                knockedOut[p] = false;
                hearts[p] = heartsPerPlayer;
                heartMisses[p] = 0;
                memoryHits[p] = memoryErrors[p] = 0;
                RefreshHearts(p);
            }
            SetHeartsVisible(HeartsLevel);
        }

        /// <summary>Un joueur arrive en cours de niveau (inscription en retard) : il a tous ses cœurs.</summary>
        void OnPlayerStartsPlaying(int p)
        {
            hearts[p] = heartsPerPlayer;
            heartMisses[p] = 0;
            RefreshHearts(p);
        }

        /// <summary>Appelé à chaque frame du rythme, après les entrées.</summary>
        void UpdateLevelRules()
        {
            UpdateDoubleTaps();
            UpdateChallenge();
            UpdateMemory();
        }

        /// <summary>Fin du niveau : les éliminés reviennent, les messages et le décompte disparaissent.</summary>
        void EndLevelRules()
        {
            pendingTaps.Clear();
            for (int p = 0; p < 4; p++)
            {
                if (knockedOut[p]) { knockedOut[p] = false; SetSeatGreyed(p, false); }
                if (joined[p]) SetJoinMessage(p, null);
            }
            challengeOn = false;
            if (!TurningNow) ShowCountdown(false);
            SetHeartsVisible(false);   // les cœurs n'existent que pendant le niveau 2
        }

        /// <summary>Tout le monde est éliminé (niveau 2) : le niveau s'arrête tout de suite.</summary>
        bool EveryoneKnockedOut()
        {
            if (!HeartsLevel) return false;
            for (int p = 0; p < 4; p++) if (inGame[p] && !knockedOut[p]) return false;
            return true;
        }

        /// <summary>Une erreur du joueur : compte pour les cœurs (niveau 2), le défi et le motif (niveau 4).</summary>
        void RegisterMiss(int p)
        {
            if (p < 0 || p >= 4 || !inGame[p]) return;
            if (challengeOn && songTime >= challengeStart && challengeIn[p] && !challengeFailed[p])
                challengeFailed[p] = true;
            if (MemoryPlayWindow) memoryErrors[p]++;
            if (!HeartsLevel || knockedOut[p]) return;

            heartMisses[p]++;
            if (heartMisses[p] >= missesPerHeart)
            {
                heartMisses[p] = 0;
                hearts[p] = Mathf.Max(0, hearts[p] - 1);
                SpawnFloater(p, 1, hearts[p] > 0 ? "CŒUR PERDU !" : "PLUS DE CŒUR !", Theme.Corail);
                if (hearts[p] == 0) KnockOut(p);
            }
            RefreshHearts(p);
        }

        // ================================================================ niveau 1 : double appui
        class PendingTap { public InkBubble bubble; public int player, lane; public float at; public bool perfect; }
        readonly List<PendingTap> pendingTaps = new();

        /// <summary>1er appui réussi : la bulle reste sur la boule, on attend le 2e appui sur le même bouton.</summary>
        void StartDoubleTap(InkBubble b, int player, int lane, bool perfect)
        {
            b.pinned = true;
            pendingTaps.Add(new PendingTap { bubble = b, player = player, lane = lane, at = songTime, perfect = perfect });
            FlashTarget(player, lane);
            SpawnFloater(player, lane, "ENCORE !", Theme.Lila);
        }

        /// <summary>2e appui : s'il y a un 1er appui en attente sur cette ligne, la note est validée (points du 1er appui).</summary>
        bool TryCompleteDoubleTap(int player, int lane, int button)
        {
            for (int i = 0; i < pendingTaps.Count; i++)
            {
                var pt = pendingTaps[i];
                if (pt.player != player || pt.lane != lane) continue;
                pendingTaps.RemoveAt(i);
                if (pt.bubble != null && !pt.bubble.Bursting)
                {
                    pt.bubble.pinned = false;
                    ScoreHit(player, lane, button, pt.bubble, pt.perfect);
                }
                return true;
            }
            return false;
        }

        /// <summary>2e appui pas fait à temps : la note est ratée.</summary>
        void UpdateDoubleTaps()
        {
            for (int i = pendingTaps.Count - 1; i >= 0; i--)
            {
                var pt = pendingTaps[i];
                if (songTime - pt.at <= doubleTapWindow) continue;
                pendingTaps.RemoveAt(i);
                if (pt.bubble != null && !pt.bubble.Bursting) pt.bubble.Burst();
                comboCount[pt.player] = 0;
                RefreshPanel(pt.player);
                LookAt(pt.player);
                SpawnFloater(pt.player, pt.lane, "2 FOIS !", Theme.Corail);
                RegisterMiss(pt.player);
            }
        }

        // ================================================================ niveau 2 : cœurs et défi
        readonly int[] hearts = new int[4];
        readonly int[] heartMisses = new int[4];   // RATÉ depuis le dernier cœur perdu
        readonly bool[] knockedOut = new bool[4];

        const float HeartSize = 0.34f;

        /// <summary>3 cœurs juste au-dessus du panneau (côté centre de l'écran) + « RATÉS 1/3 ».</summary>
        void BuildHearts(PlayerView v)
        {
            v.heartsRoot = new GameObject("Hearts").transform;
            v.heartsRoot.SetParent(v.panelRoot, false);
            v.heartsRoot.localPosition = new Vector3(-PanelHalfW + 0.3f, PanelHalfH + 0.26f, -0.02f);
            var tex = Gfx.Heart(Color.white);
            v.heartIcons = new MeshRenderer[Mathf.Max(1, heartsPerPlayer)];
            for (int i = 0; i < v.heartIcons.Length; i++)
            {
                var h = Gfx.Quad($"Heart_{i}", v.heartsRoot, tex, Vector2.one * HeartSize, Sort.PanelText, Theme.Corail);
                h.transform.localPosition = new Vector3(i * (HeartSize + 0.06f), 0f, 0f);
                v.heartIcons[i] = h;
            }
            v.heartInfo = Gfx.Label("HeartInfo", v.heartsRoot, new Vector3(v.heartIcons.Length * (HeartSize + 0.06f) + 0.05f, 0f, 0f),
                                    Theme.Bold, 0.17f, Theme.Blanc, Sort.PanelText, TextAnchor.MiddleLeft);
            v.heartsRoot.gameObject.SetActive(false);
        }

        void SetHeartsVisible(bool show)
        {
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                if (v?.heartsRoot != null) v.heartsRoot.gameObject.SetActive(show && inGame[p]);
            }
        }

        void RefreshHearts(int p)
        {
            var v = views[p];
            if (v?.heartIcons == null) return;
            for (int i = 0; i < v.heartIcons.Length; i++)
                v.heartIcons[i].material.color = i < hearts[p] ? Theme.Corail : new Color(0.55f, 0.55f, 0.62f, 0.35f);
            v.heartInfo.text = hearts[p] > 0 ? $"RATÉS {heartMisses[p]}/{missesPerHeart}" : "OUT";
            v.heartInfo.color = hearts[p] > 0 ? Theme.Blanc : Theme.Corail;
            if (HeartsLevel && inGame[p] && !v.heartsRoot.gameObject.activeSelf) v.heartsRoot.gameObject.SetActive(true);
        }

        /// <summary>Plus de cœur : plus de bulles ni de boutons jusqu'à la fin du niveau, place grisée.</summary>
        void KnockOut(int p)
        {
            knockedOut[p] = true;
            foreach (var b in new List<InkBubble>(active)) if (b != null && b.player == p && !b.Bursting) b.Burst();
            pendingTaps.RemoveAll(t => t.player == p);
            SetSeatGreyed(p, true);
            SetJoinMessage(p, "PLUS DE CŒUR ! TU REVIENS AU NIVEAU SUIVANT");
            views[p].heartsRoot.gameObject.SetActive(true);   // les cœurs vides restent visibles
            Debug.Log($"[TempOctopus] {Playfield.ShortName(Sides[p])} n'a plus de cœur (niveau {Level}).");
        }

        bool challengeOn, challengeDone;
        float challengeStart, challengeEnd;
        readonly bool[] challengeIn = new bool[4], challengeFailed = new bool[4];
        int challengeShownSecond = -1;

        /// <summary>
        /// Défi de la pieuvre : se lance (une fois par niveau) dès que plus aucun joueur en jeu n'a tous ses cœurs,
        /// s'il reste assez de bulles et qu'aucune rotation de table ne tombe pendant.
        /// </summary>
        void UpdateChallenge()
        {
            if (!HeartsLevel || challengeDone) return;
            if (!challengeOn)
            {
                bool any = false;
                for (int p = 0; p < 4; p++)
                {
                    if (!Playing(p)) continue;
                    any = true;
                    if (hearts[p] >= heartsPerPlayer) return;   // quelqu'un a encore tous ses cœurs
                }
                if (!any) return;
                float start = songTime + challengeAnnounce, end = start + challengeDuration;
                if (lastHitTime < end) { challengeDone = true; return; }        // plus assez de bulles : pas de défi
                if (TurningNow || TurnOverlaps(songTime, end + 0.5f)) return;   // on attend la fin de la rotation
                if (NotesBetween(start, end) < 5) return;                       // trop peu de bulles pendant : on attend

                challengeOn = true;
                challengeStart = start;
                challengeEnd = end;
                challengeShownSecond = -1;
                for (int p = 0; p < 4; p++) { challengeIn[p] = Playing(p); challengeFailed[p] = false; }
                ShowBanner("DÉFI DE LA PIEUVRE !", $"{Mathf.RoundToInt(challengeDuration)} S SANS RATER\n= +1 CŒUR");
                Debug.Log($"[TempOctopus] Défi de la pieuvre (niveau {Level}).");
                return;
            }

            if (songTime < challengeStart) return;   // annonce
            if (songTime < challengeEnd)
            {
                int left = Mathf.CeilToInt(challengeEnd - songTime);
                if (left == challengeShownSecond) { RefreshChallengeFailures(); return; }
                if (challengeShownSecond < 0) HideBanner();   // le défi commence : la bannière ne doit pas cacher les bulles
                challengeShownSecond = left;
                for (int p = 0; p < 4; p++)
                    if (challengeIn[p] && Playing(p))
                        SetJoinMessage(p, challengeFailed[p] ? "DÉFI RATÉ... CONTINUE QUAND MÊME !" : $"DÉFI : ENCORE {left} S SANS RATER !");
                return;
            }

            // fin du défi
            challengeOn = false;
            challengeDone = true;
            for (int p = 0; p < 4; p++)
            {
                if (!challengeIn[p] || !Playing(p)) continue;
                SetJoinMessage(p, null);
                if (!challengeFailed[p])
                {
                    hearts[p] = Mathf.Min(heartsPerPlayer, hearts[p] + 1);
                    RefreshHearts(p);
                    SpawnFloater(p, 1, "DÉFI RÉUSSI ! +1 CŒUR", Theme.Or);
                }
                else SpawnFloater(p, 1, "DÉFI RATÉ", Theme.Corail);
            }
        }

        /// <summary>Un joueur vient de rater pendant le défi : son message change tout de suite.</summary>
        void RefreshChallengeFailures()
        {
            for (int p = 0; p < 4; p++)
                if (challengeIn[p] && Playing(p) && challengeFailed[p] && views[p].joinPrompt.text.StartsWith("DÉFI :"))
                    SetJoinMessage(p, "DÉFI RATÉ... CONTINUE QUAND MÊME !");
        }

        int NotesBetween(float from, float to)
        {
            int n = 0;
            foreach (var note in beatmap) if (note.hitTime >= from && note.hitTime <= to) n++;
            return n;
        }

        /// <summary>Une rotation de table (avec sa pause de bulles) tombe-t-elle entre ces deux moments du niveau ?</summary>
        bool TurnOverlaps(float from, float to)
        {
            foreach (var t in turns)
            {
                if (t.done || t.level != Level) continue;
                float a = musicLeadIn + t.start - beatLength, b = musicLeadIn + t.resume;
                if (a < to && b > from) return true;
            }
            return false;
        }

        // ================================================================ niveau 3 : bulle éclatée pour tous
        /// <summary>
        /// Appui raté : la prochaine bulle de cette ligne éclate chez tout le monde en même temps
        /// (celle du joueur qui a raté d'abord ; sinon la prochaine déjà partie chez quelqu'un).
        /// </summary>
        void BurstForEveryone(int player, int lane)
        {
            float target = float.MaxValue;
            foreach (var b in active)
                if (b != null && !b.resolved && !b.fake && b.Launched && b.player == player && b.lane == lane && b.hitTime > songTime)
                    target = Mathf.Min(target, b.hitTime);
            if (target == float.MaxValue)
                foreach (var b in active)
                    if (b != null && !b.resolved && !b.fake && b.Launched && b.lane == lane && b.hitTime > songTime)
                        target = Mathf.Min(target, b.hitTime);
            if (target == float.MaxValue) return;

            string culprit = Playfield.ShortName(Sides[player]);
            foreach (var b in new List<InkBubble>(active))
            {
                if (b == null || b.resolved || b.fake || b.lane != lane || Mathf.Abs(b.hitTime - target) > 0.01f) continue;
                b.Burst();
                if (b.player != player) SpawnFloater(b.player, lane, $"ÉCLATÉE PAR {culprit}", Theme.Corail);
            }
        }

        // ================================================================ niveau 4 : motif à mémoriser
        MusicTrack.MemoryInfo memoryInfo;   // composé avec la musique du niveau (null hors niveau 4)
        bool memoryResolved;
        readonly int[] memoryHits = new int[4], memoryErrors = new int[4];
        int memoryPhase = -1;               // 0 montrer, 1 décompte, 2 rejouer (pour ne changer les messages qu'une fois)

        float MemShow => musicLeadIn + memoryInfo.showStart;
        float MemCount => musicLeadIn + memoryInfo.countStart;
        float MemPlay => musicLeadIn + memoryInfo.playStart;
        float MemEnd => musicLeadIn + memoryInfo.playEnd;

        /// <summary>Pendant qu'on rejoue le motif (avec la marge de frappe) : les erreurs comptent contre le bonus.</summary>
        bool MemoryPlayWindow => MemoryLevel && memoryInfo != null && memoryInfo.noteCount > 0
                                 && songTime >= MemPlay - hitWindow && songTime <= MemEnd + hitWindow;

        void UpdateMemory()
        {
            if (!MemoryLevel || memoryInfo == null || memoryInfo.noteCount == 0 || memoryResolved) return;
            if (songTime < MemShow - 0.3f) { memoryPhase = -1; return; }

            int phase = songTime < MemCount ? 0 : songTime < MemPlay ? 1 : 2;
            if (phase != memoryPhase)
            {
                memoryPhase = phase;
                string msg = phase == 0 ? "MÉMORISE LE MOTIF !" : phase == 1 ? "PRÊT ? REJOUE-LE APRÈS LE DÉCOMPTE" : "À TOI ! REJOUE LE MOTIF DE MÉMOIRE";
                for (int p = 0; p < 4; p++) if (Playing(p)) SetJoinMessage(p, msg);
                ShowCountdown(phase == 1);
            }
            if (phase == 1)
            {
                // décompte 4-3-2-1 au centre, sur les tics (même horloge que la musique)
                float e = (songTime - MemCount) / memoryInfo.beat;
                int done = Mathf.Clamp(Mathf.FloorToInt(e), 0, 3);
                DrawCountdown(4 - done, Mathf.Clamp01(e - done));
            }
            if (songTime <= MemEnd + hitWindow + 0.15f) return;

            // fin du motif : bonus pour qui l'a rejoué en entier sans erreur
            memoryResolved = true;
            ShowCountdown(false);
            for (int p = 0; p < 4; p++)
            {
                if (!Playing(p)) continue;
                SetJoinMessage(p, null);
                bool perfect = memoryErrors[p] == 0 && memoryHits[p] >= memoryInfo.noteCount;
                if (perfect)
                {
                    playerScore[p] += memoryPerfectBonus;
                    RefreshPanel(p);
                    SpawnFloater(p, 1, $"MOTIF PARFAIT ! +{memoryPerfectBonus}", Theme.Or);
                }
                else SpawnFloater(p, 1, $"MOTIF : {memoryHits[p]}/{memoryInfo.noteCount}", Theme.Lila);
            }
        }
    }
}
