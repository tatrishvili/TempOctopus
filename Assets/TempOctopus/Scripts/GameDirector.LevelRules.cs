using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Règle spéciale de chaque niveau (en plus de la vitesse, des malus et de la table qui tourne) :
    ///  1. Découverte : 1 appui = 1 bulle, que des bulles simples, aucun texte à lire.
    ///  2. Bulles longues + accords de 2 bulles (composés par MusicTrack).
    ///  3. Cœurs : 3 cœurs chacun, 3 RATÉ = 1 cœur perdu, plus de cœur = plus de bulles jusqu'à la fin du niveau.
    ///     Défi de la pieuvre, personnel : quand un joueur tombe à 1 cœur, la pieuvre le regarde (projecteur) et
    ///     lui propose « 5 bulles dorées sans rater = +1 cœur ». Il accepte avec le bouton du milieu (5 s pour décider).
    ///  4. Bulles fantômes (invisibles au milieu de la ligne) + accords de 3, et motif à mémoriser en fin de niveau.
    ///  5. Colère de la pieuvre : des bulles changent de ligne en route, elle lance un malus gratuit au premier,
    ///     points x2.
    /// (L'ancienne règle « un appui raté fait éclater la bulle de tout le monde » est retirée : les joueurs
    ///  s'en servaient pour s'embêter entre eux. Le double appui du niveau 1 est retiré aussi.)
    /// Un « RATÉ » (RegisterMiss) = bulle laissée passer, appui à vide ou trop tôt, bulle longue lâchée trop tôt,
    /// sardine touchée.
    /// </summary>
    public partial class GameDirector
    {
        [Header("Règles spéciales des niveaux")]
        [Tooltip("Niveau 1 : temps (s) pour faire le 2e appui après le 1er.")]
        public float doubleTapWindow = 0.25f;
        [Tooltip("Niveau 2 : cœurs de chaque joueur.")]
        public int heartsPerPlayer = 3;
        [Tooltip("Niveau 2 : nombre de RATÉ qui font perdre un cœur.")]
        public int missesPerHeart = 5;   // 5 bulles ratées = 1 cœur (les appuis à vide ne comptent pas)
        [Tooltip("Niveau 2 : durée du défi de la pieuvre (s).")]
        public float challengeDuration = 10f;
        [Tooltip("Niveau 2 : temps d'annonce du défi avant qu'il commence (s).")]
        public float challengeAnnounce = 2f;
        [Tooltip("Niveau 4 : bonus pour qui rejoue tout le motif sans erreur.")]
        public int memoryPerfectBonus = 500;

        bool DoubleTapLevel => false;   // retiré : 1 appui = 1 bulle partout
        bool HeartsLevel => Level == 3;
        // l'ancien motif joué à la fin du morceau du niveau 4 est remplacé par le jeu de mémoire
        // « écoute la pieuvre et répète » entre les niveaux (GameDirector.Refonte.cs)
        bool MemoryLevel => false;

        /// <summary>Règle affichée à l'intro du niveau (null : pas de règle, on affiche l'humeur de la pieuvre).</summary>
        static string LevelRule(int level) => level switch
        {
            2 => "Bulle longue : garde le bouton appuyé.\nBulle à anneau ×2 : appuie 2 fois.",
            3 => "3 cœurs chacun : 5 bulles ratées = 1 cœur en moins.\nÀ 1 cœur, la pieuvre te lance un défi.",
            4 => "Attention aux bulles fantômes :\nelles disparaissent au milieu de la ligne !",
            5 => "La pieuvre est en colère : des bulles\nchangent de ligne. Points ×2 !",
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
            memoryResolved = false;
            for (int p = 0; p < 4; p++)
            {
                chalState[p] = ChalNone;
                chalHits[p] = chalMarked[p] = 0;
                missStreak[p] = 0;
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
            UpdateMemoryDots();
        }

        /// <summary>Fin du niveau : les éliminés reviennent, les messages et le décompte disparaissent.</summary>
        void EndLevelRules()
        {
            pendingTaps.Clear();
            for (int p = 0; p < 4; p++)
            {
                if (knockedOut[p]) { knockedOut[p] = false; SetSeatGreyed(p, false); HideLostCard(p); }
                if (joined[p]) SetJoinMessage(p, null);
            }
            for (int p = 0; p < 4; p++) { chalState[p] = ChalNone; HideChallenge(p); }
            HideMemoryDots();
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
        void RegisterMiss(int p, bool emptyPress = false)
        {
            if (p < 0 || p >= 4 || !inGame[p]) return;
            // défi : une bulle ratée remet le compteur à zéro (il faut 5 bulles de suite), sans annuler le défi
            if (chalState[p] == ChalActive && !emptyPress && chalHits[p] > 0)
            {
                chalHits[p] = 0;
                ShowChallengeProgress(p);
                SpawnFloater(p, 1, "ENCORE ! 5 DE SUITE", Theme.Or);
            }
            if (MemoryPlayWindow) memoryErrors[p]++;
            // 3 ratés de suite : la pieuvre se tourne vers lui et l'éclaire (projecteur)
            if (++missStreak[p] >= 3 && state == State.Rhythm) { missStreak[p] = 0; Spotlight(p, "LA PIEUVRE T'A À L'ŒIL..."); }
            if (!HeartsLevel || knockedOut[p] || emptyPress) return;   // seules les bulles ratées coûtent des cœurs

            heartMisses[p]++;
            if (heartMisses[p] >= missesPerHeart)
            {
                heartMisses[p] = 0;
                hearts[p] = Mathf.Max(0, hearts[p] - 1);
                SpawnFloater(p, 1, hearts[p] > 0 ? "CŒUR PERDU !" : "PLUS DE CŒUR !", Theme.Corail);
                if (hearts[p] == 0) KnockOut(p);
                else if (hearts[p] == 1) OfferChallenge(p);   // plus qu'1 cœur : la pieuvre propose son défi
            }
            RefreshHearts(p);
        }

        // ================================================================ niveau 1 : double appui
        const float DoubleTapBubbleWindow = 0.5f;   // temps pour le 2e appui d'une bulle à anneau
        class PendingTap { public InkBubble bubble; public int player, lane; public float at; public bool perfect; }
        readonly List<PendingTap> pendingTaps = new();

        /// <summary>1er appui réussi : la bulle reste sur la boule, on attend le 2e appui sur le même bouton.</summary>
        void StartDoubleTap(InkBubble b, int player, int lane, bool perfect)
        {
            b.pinned = true;
            pendingTaps.Add(new PendingTap { bubble = b, player = player, lane = lane, at = songTime, perfect = perfect });
            FlashTarget(player, lane);
            if (b.doubleTapFx != null) b.doubleTapFx.SetActive(false);   // l'anneau se brise
            SpawnFloater(player, lane, "×2 !", Theme.Or);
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
                if (songTime - pt.at <= (pt.bubble != null && pt.bubble.doubleTap ? DoubleTapBubbleWindow : doubleTapWindow)) continue;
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
            SetJoinMessage(p, "");
            ShowLostCard(p);   // message clair devant lui jusqu'à la fin du niveau
            views[p].heartsRoot.gameObject.SetActive(true);   // les cœurs vides restent visibles
            Debug.Log($"[TempOctopus] {Playfield.ShortName(Sides[p])} n'a plus de cœur (niveau {Level}).");
        }

        // ---------------------------------------------------------------- défi de la pieuvre (personnel)
        const int ChalNone = 0, ChalOffered = 1, ChalActive = 2, ChalDone = 3;
        const int ChalGoal = 5;              // bulles dorées à attraper
        const float ChalOfferTime = 5f;      // temps pour accepter (s)
        readonly int[] chalState = new int[4], chalHits = new int[4], chalMarked = new int[4];
        readonly float[] chalOfferedAt = new float[4];
        readonly int[] missStreak = new int[4];

        /// <summary>Plus qu'un cœur : projecteur sur lui, cœur sur la tête de la pieuvre, pop-up « accepte le défi ».</summary>
        void OfferChallenge(int p)
        {
            if (!HeartsLevel || chalState[p] != ChalNone || !Playing(p) || state != State.Rhythm) return;
            // pas assez de bulles avant la fin du niveau : pas de défi
            if (NotesBetween(songTime + 1f, lastHitTime) < ChalGoal + 2) return;
            chalState[p] = ChalOffered;
            chalOfferedAt[p] = songTime;
            Spotlight(p, null);
            ShowChallengePopup(p, "Défi de la pieuvre !", $"Attrape {ChalGoal} bulles de suite\net gagne +1 cœur",
                               "Appuie au milieu pour accepter");
            Debug.Log($"[TempOctopus] Défi proposé à {Playfield.ShortName(Sides[p])} (1 cœur).");
        }

        /// <summary>Bouton du milieu pendant l'offre : le défi commence (l'appui ne compte pas comme un coup).</summary>
        bool TryAcceptChallenge(int p)
        {
            if (chalState[p] != ChalOffered) return false;
            chalState[p] = ChalActive;
            chalHits[p] = chalMarked[p] = 0;
            ShowChallengePopup(p, null, null, null);
            ShowChallengeProgress(p);
            SpawnFloater(p, 1, "DÉFI ACCEPTÉ !", Theme.Or);
            return true;
        }

        /// <summary>Une bulle dorée attrapée.</summary>
        void ChallengeHit(int p)
        {
            if (chalState[p] != ChalActive) return;
            chalHits[p]++;
            ShowChallengeProgress(p);
            if (chalHits[p] < ChalGoal) return;
            chalState[p] = ChalDone;
            hearts[p] = Mathf.Min(heartsPerPlayer, hearts[p] + 1);
            heartMisses[p] = 0;
            RefreshHearts(p);
            HeartFlyTo(p);   // le cœur quitte la tête de la pieuvre et rejoint ses cœurs
            SpawnFloater(p, 1, "DÉFI RÉUSSI ! +1 CŒUR", Theme.Or);
            HideChallenge(p);
        }

        void ChallengeFailed(int p)
        {
            chalState[p] = ChalDone;
            foreach (var b in active) if (b != null && b.player == p) b.golden = false;
            SpawnFloater(p, 1, "DÉFI RATÉ...", Theme.Corail);
            HideChallenge(p);
        }

        /// <summary>Offre expirée sans réponse : rien de perdu, pas de défi.</summary>
        void UpdateChallenge()
        {
            if (!HeartsLevel) return;
            for (int p = 0; p < 4; p++)
            {
                if (chalState[p] == ChalOffered)
                {
                    float left = ChalOfferTime - (songTime - chalOfferedAt[p]);
                    if (left <= 0f || !Playing(p)) { chalState[p] = ChalDone; HideChallenge(p); continue; }
                    UpdateChallengeTimer(p, left / ChalOfferTime);
                }
                else if (chalState[p] == ChalActive && !Playing(p)) { chalState[p] = ChalDone; HideChallenge(p); }
            }
        }

        /// <summary>Le défi est-il en cours pour ce joueur et faut-il encore dorer des bulles ?</summary>
        bool NeedsGolden(int p) => chalState[p] == ChalActive;   // toutes ses bulles sont dorées pendant le défi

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
