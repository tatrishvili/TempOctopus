using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// « La table tourne » : 2 fois par partie, à des moments tirés au hasard (à partir du niveau 2),
    /// chacun a environ 5 secondes pour changer de place, et son jeu (lignes, panneau, score, pièces,
    /// combo, malus) le suit. La 1re fois tout le monde va sur la place à sa gauche ; la 2e fois,
    /// au hasard, soit on revient à sa place (vers la droite), soit on continue vers la gauche.
    /// Les deux rotations sont séparées d'au moins tableTurnMinGap secondes, dans le même niveau ou pas.
    ///
    /// Pendant la rotation, la musique continue mais la mélodie se tait (aucune bulle) ; un tic-tac
    /// sur les temps compte le temps qui reste (MusicTrack.Break). Le plateau tourne d'un quart de tour
    /// à l'écran pendant le compte à rebours, puis les boutons de la nouvelle place commandent le jeu du joueur.
    ///
    /// Le numéro d'un joueur (0..3) est son personnage, il ne change jamais ; seule sa place (seatOf) change.
    /// </summary>
    public partial class GameDirector
    {
        [Header("La table tourne")]
        [Tooltip("Temps (s) pour changer de place ; arrondi au nombre de temps de la musique le plus proche.")]
        public float tableTurnDuration = 5f;
        [Tooltip("Premier niveau où la table peut tourner.")]
        public int tableTurnFromLevel = 2;
        [Tooltip("Écart minimum (s) entre la fin de la 1re rotation et le début de la 2e, quand elles tombent dans le même niveau.")]
        public float tableTurnMinGap = 15f;
        [Tooltip("Pas de rotation avant ce moment du niveau (s), le temps que le niveau démarre.")]
        public float tableTurnEarliest = 8f;

        /// <summary>Place où est assis chaque joueur en ce moment (index = joueur / personnage).</summary>
        readonly PlayerSide[] seatOf = { PlayerSide.Top, PlayerSide.Bottom, PlayerSide.Left, PlayerSide.Right };

        /// <summary>Joueur assis à cette place.</summary>
        int PlayerAt(PlayerSide seat)
        {
            for (int p = 0; p < 4; p++) if (seatOf[p] == seat) return p;
            return (int)seat;
        }

        /// <summary>Lit les boutons de la place où est assis le joueur, pas ceux de sa place de départ.</summary>
        sealed class SeatInput : IPlayerInput
        {
            readonly IPlayerInput raw;
            readonly PlayerSide[] seatOf;
            public SeatInput(IPlayerInput raw, PlayerSide[] seatOf) { this.raw = raw; this.seatOf = seatOf; }
            public bool GetLaneDown(int player, int lane) => player >= 0 && player < 4 && raw.GetLaneDown((int)seatOf[player], lane);
            public bool GetLane(int player, int lane) => player >= 0 && player < 4 && raw.GetLane((int)seatOf[player], lane);
        }

        /// <summary>Une rotation prévue : niveau, moment (secondes depuis le début du morceau) et sens.</summary>
        class TableTurn
        {
            public int level, bar;
            public bool toLeft;
            public float start, window, resume;
            public bool done;
        }

        readonly List<TableTurn> turns = new();
        TableTurn turning;                            // rotation en cours (null sinon)
        readonly PlayerSide[] turnTo = new PlayerSide[4];
        readonly float[] turnFromAngle = new float[4];
        readonly Vector3[] turnPanelFrom = new Vector3[4], turnPanelTo = new Vector3[4];
        int turnShownCount = -1;

        bool TurningNow => turning != null;

        float TravelTimeFor(int level) => travelTimeByLevel[Mathf.Clamp(level - 1, 0, travelTimeByLevel.Length - 1)];

        /// <summary>
        /// Rotation qui commence au début de la mesure <paramref name="bar"/> : le tic-tac dure le nombre de temps
        /// le plus proche de tableTurnDuration ; les bulles reviennent quand elles ont eu le temps de faire le trajet
        /// depuis la pieuvre, sur un temps de la musique.
        /// </summary>
        TableTurn MakeTurn(int level, int bar, bool toLeft)
        {
            float beat = MusicTrack.BeatLength(level);
            float start = bar * MusicTrack.BarLength(level);
            float window = Mathf.Max(4, Mathf.RoundToInt(tableTurnDuration / beat)) * beat;
            float resume = Mathf.Ceil((start + window + TravelTimeFor(level) + 0.25f) / beat) * beat;
            return new TableTurn { level = level, bar = bar, toLeft = toLeft, start = start, window = window, resume = resume };
        }

        /// <summary>Tire au hasard les 2 rotations de la partie (au lancement).</summary>
        void ScheduleTableTurns()
        {
            turns.Clear();
            turning = null;
            var slots = new List<(int level, int bar)>();
            for (int level = Mathf.Max(1, tableTurnFromLevel); level <= TotalRounds; level++)
            {
                float barLen = MusicTrack.BarLength(level);
                int bars = MusicTrack.BarCount(level, levelDuration);
                for (int b = Mathf.CeilToInt(tableTurnEarliest / barLen); b < bars; b++)
                    // les bulles doivent revenir au moins 2 mesures avant la fin du morceau
                    if (MakeTurn(level, b, true).resume <= (bars - 2) * barLen) slots.Add((level, b));
            }
            if (slots.Count == 0) { Debug.LogWarning("[TempOctopus] Pas de place pour faire tourner la table."); return; }

            for (int attempt = 0; attempt < 500; attempt++)
            {
                var a = slots[Random.Range(0, slots.Count)];
                var b = slots[Random.Range(0, slots.Count)];
                if (a.level > b.level || (a.level == b.level && a.bar > b.bar)) (a, b) = (b, a);
                var first = MakeTurn(a.level, a.bar, true);                    // la 1re fois : à gauche
                var second = MakeTurn(b.level, b.bar, Random.value < 0.5f);    // la 2e : à gauche encore, ou retour à droite
                if (a.level == b.level && second.start < first.start + first.window + tableTurnMinGap) continue;
                turns.Add(first);
                turns.Add(second);
                foreach (var t in turns)
                    Debug.Log($"[TempOctopus] La table tournera au niveau {t.level}, à {t.start:0.0} s du morceau, vers la {(t.toLeft ? "gauche" : "droite")}.");
                return;
            }
            // presque impossible : une seule rotation
            var s = slots[Random.Range(0, slots.Count)];
            turns.Add(MakeTurn(s.level, s.bar, true));
        }

        /// <summary>Pauses de mélodie à composer dans le morceau de ce niveau.</summary>
        List<MusicTrack.Break> BreaksFor(int level)
        {
            var res = new List<MusicTrack.Break>();
            foreach (var t in turns)
                if (t.level == level) res.Add(new MusicTrack.Break { start = t.start, window = t.window, resume = t.resume });
            return res;
        }

        /// <summary>Pendant le rythme : déclenche, anime et termine les rotations prévues pour ce niveau.</summary>
        void UpdateTableTurn()
        {
            if (turning == null)
            {
                foreach (var t in turns)
                    if (!t.done && t.level == Level && songTime >= musicLeadIn + t.start) { BeginTableTurn(t); break; }
                if (turning == null) return;
            }

            float elapsed = songTime - (musicLeadIn + turning.start);
            if (elapsed >= turning.window) { FinishTableTurn(); return; }

            // le plateau tourne doucement d'un quart de tour, et a fini un peu avant la fin du compte à rebours
            float k = Mathf.Clamp01(elapsed / (turning.window * 0.85f));
            float e = k * k * (3f - 2f * k);
            float delta = turning.toLeft ? -90f : 90f;
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                v.root.localRotation = Quaternion.Euler(0f, 0f, turnFromAngle[p] + delta * e);
                var pos = Vector3.Lerp(turnPanelFrom[p], turnPanelTo[p], e);
                v.panelRoot.localPosition = pos;
                v.badge.transform.localPosition = pos + BadgeOffset;
            }

            int left = Mathf.Max(1, Mathf.CeilToInt(turning.window - elapsed));
            if (left != turnShownCount)
            {
                turnShownCount = left;
                for (int p = 0; p < 4; p++)
                {
                    bool home = turnTo[p] == Sides[p];
                    string where = turning.toLeft ? "VA SUR LA PLACE À TA GAUCHE"
                                 : home ? "RETOUR À TA PLACE, À TA DROITE"
                                 : "VA SUR LA PLACE À TA DROITE";
                    ShowBannerFor(p, $"LA TABLE TOURNE ! {left}", where);
                }
            }
        }

        void BeginTableTurn(TableTurn t)
        {
            turning = t;
            turnShownCount = -1;
            // normalement plus aucune bulle (la mélodie s'est tue) : par sécurité, on vide le plateau
            foreach (var b in new List<InkBubble>(active)) if (b != null && !b.Bursting) b.Burst();
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                turnTo[p] = Playfield.TargetForSlot(v.side, t.toLeft ? 0 : 2);
                turnFromAngle[p] = Playfield.ZRotation(v.side);
                turnPanelFrom[p] = v.panelPos;
                turnPanelTo[p] = PanelPosFor(ExtFor(turnTo[p]));
            }
            octoTargetAngle += t.toLeft ? -90f : 90f;   // la pieuvre tourne avec la table
            Debug.Log($"[TempOctopus] La table tourne vers la {(t.toLeft ? "gauche" : "droite")} (niveau {Level}).");
        }

        /// <summary>Fin du compte à rebours : chacun est à sa nouvelle place, ses boutons commandent son jeu.</summary>
        void FinishTableTurn()
        {
            if (turning == null) return;
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                seatOf[p] = turnTo[p];
                v.side = turnTo[p];
                v.root.localRotation = Quaternion.Euler(0f, 0f, Playfield.ZRotation(v.side));
                LayoutSeat(v);
            }
            turning.done = true;
            turning = null;
            HideBanner();
            for (int p = 0; p < 4; p++)
                if (inGame[p]) SpawnFloater(p, 1, seatOf[p] == Sides[p] ? "DE RETOUR CHEZ TOI !" : "NOUVELLE PLACE !", Theme.Or);
            Debug.Log("[TempOctopus] Places : " + string.Join(" ", System.Array.ConvertAll(Sides, s => $"{Playfield.ShortName(s)}={seatOf[(int)s]}")));
        }
    }
}
