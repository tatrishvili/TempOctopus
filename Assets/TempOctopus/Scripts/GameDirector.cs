using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using TableCocktail;

namespace TempOctopus
{
    /// <summary>
    /// Pilote du jeu TempOctopus.
    /// Début : chacun appuie sur un bouton de sa place pour la rejoindre (n'importe quelles places, sans retour
    ///   en arrière), puis un inscrit maintient un bouton (launchHoldTime) pour lancer, 2 joueurs minimum.
    ///   Les places non inscrites restent grisées (« APPUYER POUR REJOINDRE ») : on peut rejoindre en retard,
    ///   avec 0 point (tout de suite pendant l'intro / le rythme, sinon au niveau suivant).
    ///   Chaque place a son personnage fixe (Playfield.CharacterName). Chacun pour soi, pas d'équipes.
    /// Partie = 5 niveaux (plus de manches), un morceau différent par niveau (MusicTrack). Un niveau :
    ///   intro -> rythme -> fin du niveau -> boutique des cartes malus -> révélation des malus.
    /// La table tourne 2 fois par partie (GameDirector.TableTurn.cs) : chacun change de place, son jeu le suit.
    /// Règle spéciale par niveau (GameDirector.LevelRules.cs) : 1 découverte (1 appui = 1 bulle),
    ///   2 bulles longues + accords de 2, 3 cœurs + défi de la pieuvre, 4 bulles fantômes + accords de 3 + mémoire,
    ///   5 colère de la pieuvre (bulles qui changent de ligne, malus gratuit au premier, points x2).
    /// Animations de la refonte (maquette Figma « Propositions de Claude ») : GameDirector.Refonte.cs.
    /// Les malus achetés s'appliquent pendant le niveau suivant du joueur visé (un malus au plus par joueur).
    /// Bulles : simples, accords (2 ou 3 boutons en même temps) et bulles longues (bouton à maintenir).
    /// Combo = PARFAIT d'affilée : paliers 5 / 10 / 20 -> x2 / x3 / x4 sur les 100 pts du PARFAIT.
    ///   Un BIEN (50 pts, non multipliés), un RATÉ, une pénalité ou un hold lâché trop tôt le remet à 0.
    ///   Une bulle longue compte dans le combo : PARFAIT à la frappe = +1, tenue jusqu'au bout = +1 de plus.
    /// Appuyer sans bulle à frapper (trop tôt, ou à vide) = « RATÉ ! » : combo perdu et points en moins,
    /// pour qu'on ne gagne pas en tapant sans arrêt sur les boutons.
    /// Joueurs : 0=Haut (hippocampe) 1=Bas (poisson-clown) 2=Gauche (tortue) 3=Droite (dauphin).
    ///
    /// Fichiers :
    ///   GameDirector.cs        état de la partie, rythme, score (logique de bulles de Naomi conservée)
    ///   GameDirector.Board.cs  construction du plateau et du HUD au style du site
    ///   GameDirector.Malus.cs  boutique, révélation et effets des 4 cartes malus
    ///   GameDirector.TableTurn.cs  « la table tourne » : changements de place pendant la partie
    ///   GameDirector.LevelRules.cs règles spéciales des niveaux 1 à 4
    /// </summary>
    public partial class GameDirector : MonoBehaviour
    {
        [Header("Références")]
        public Camera cam;
        [Tooltip("Pieuvre 3D de la scène (Octopus.blend). Masquée quand l'illustration du site est utilisée.")]
        public Transform octopus;
        [Tooltip("Ancien clavier du proto. Utilisé seulement si « Use Table Input » est décoché.")]
        public KeyboardPlayerInput input;

        [Header("Entrées")]
        [Tooltip("Boutons de la table cocktail (Table Cocktail Toolkit). Sans table, clavier : bas 1 2 3, gauche A Z E (Q W E en QWERTY), haut V B N, droite U I O.")]
        public bool useTableInput = true;

        [Header("Début de partie")]
        [Tooltip("Temps (s) pendant lequel un joueur inscrit maintient un bouton pour lancer la partie.")]
        public float launchHoldTime = 1.5f;

        [Header("Partie : 5 niveaux, sans manches")]
        public int levelCount = 5;
        [Tooltip("Durée du rythme par niveau (s).")]
        public float levelDuration = 40f;
        [Tooltip("Trajet pieuvre -> boule, par niveau (s). Plus petit = bulles plus rapides.")]
        public float[] travelTimeByLevel = (float[])DefaultTravelTimes.Clone();
        public float firstNoteLead = 1.0f;
        [Range(0.05f, 0.4f)] public float hitWindow = 0.18f;
        [Tooltip("Écart max (s) pour afficher PARFAIT au lieu de BIEN.")]
        public float perfectWindow = 0.07f;
        public float despawnAfter = 1.1f;
        public int pointsPerHit = 100;
        [Tooltip("Points d'un coup BIEN (dans hitWindow mais hors perfectWindow).")]
        public int goodPoints = 50;
        [Tooltip("Série de PARFAIT d'affilée : paliers (nombre de parfaits) donnant x2, x3, x4…")]
        public int[] perfectStreakSteps = { 5, 10, 20 };
        [Tooltip("Pièces gagnées par note réussie (servent à acheter les cartes malus).")]
        public int coinsPerHit = 1;

        [Header("Anti-spam et bulles longues")]
        [Tooltip("Points perdus pour un appui raté (trop tôt ou sans bulle).")]
        public int missPenalty = 20;
        [Tooltip("Bulle longue : on peut lâcher le bouton jusqu'à ce temps (s) avant la fin sans la rater.")]
        public float holdReleaseGrace = 0.12f;

        [Header("Musique (générée en code, pour le fun)")]
        [Tooltip("Joue la musique générée ; les bulles suivent sa mélodie dans tous les cas.")]
        public bool playMusic = true;
        [Range(0f, 1f)] public float musicVolume = 0.7f;

        [Header("Géométrie (unités monde, caméra ortho = 5.4)")]
        public float spawnDist = 1.3f;       // sortie, juste autour de la pieuvre
        public float hitDist = 4.3f;         // boule fixe, côté joueur (même distance pour les 4)
        public float overshoot = 2.5f;       // au-delà de la boule, jusqu'au bord du carré
        public float laneSpacing = 1.35f;    // écart entre les 3 lignes
        public float bubbleSize = 0.7f;

        [Header("Style (site tempoctopus.jeandon.fr)")]
        [Tooltip("Pieuvre vue du dessus de la maquette Figma (violette, orange puis rouge selon le niveau) au lieu du modèle 3D.")]
        public bool useWebsiteOctopus = true;
        [Tooltip("Image de fond dans Resources (sans extension).")]
        public string boardBackground = "Background_Abyss";
        public float octopusWidth = 3.1f;
        [Tooltip("Durée (s) du retour à la normale après l'allumage d'une boule.")]
        public float flashDuration = 0.25f;

        [Header("Cartes malus")]
        // Boutique : pas de limite de temps, on attend le choix de chaque joueur de la partie.
        // Révélation : pas de limite de temps non plus, chaque joueur qui a reçu un malus valide avec le bouton du milieu.
        [Tooltip("Durée minimale de la révélation (s), même si personne n'a de malus à lire.")]
        public float revealMinDuration = 2.5f;
        [Tooltip("Début du 1er malus reçu, en s après le début du niveau.")]
        public float malusFirstStart = 4f;
        [Tooltip("Écart entre deux malus reçus par le même joueur (s).")]
        public float malusStagger = 8f;
        [Tooltip("Courant marin : part du temps de trajet normal (0.55 = 45 % plus rapide).")]
        [Range(0.3f, 0.9f)] public float courantFactor = 0.55f;

        // ---- état ----
        public enum State { Boot, Join, RoundIntro, Rhythm, RoundEnd, Shop, Reveal, GameEnd }
        State state = State.Boot;
        float stateTimer;
        int gameSeed = 1234;   // tiré au lancement de chaque partie
        int round = 1; // numéro du niveau en cours (1 .. levelCount) : une seule partie de rythme par niveau

        public int Level => Mathf.Clamp(round, 1, Mathf.Max(1, levelCount));
        int TotalRounds => Mathf.Max(1, levelCount);

        static readonly PlayerSide[] Sides = { PlayerSide.Top, PlayerSide.Bottom, PlayerSide.Left, PlayerSide.Right };
        readonly int[] playerScore = new int[4];
        readonly int[] coins = new int[4];
        readonly int[] comboCount = new int[4]; // PARFAIT d'affilée : un BIEN, un RATÉ ou une pénalité le remet à 0
        // Nombre de joueurs inscrits au début (2 à 4), chacun à la place où il a appuyé.
        int playerCount = 4;
        readonly bool[] inGame = { true, true, true, true }; // place utilisée dans cette partie (index = Sides)

        IPlayerInput activeInput;

        // ---- runtime rythme ----
        float songTime;
        float travelTime, beatLength;
        float musicLeadIn;              // songTime auquel la musique démarre
        double rhythmStartDsp;          // horloge audio au début du niveau (synchro bulles / musique)
        AudioSource music;
        AudioClip preparedClip;
        List<MusicTrack.MelodyNote> preparedNotes;
        int preparedRound = -1;
        struct Note { public float hitTime; public int lane; public float length; public int kind; }
        readonly List<Note> beatmap = new();
        int nextNote;
        float lastHitTime;
        readonly List<InkBubble> active = new();
        System.Random sardineRng;

        public float SongTime => songTime;
        public float HitWindow => hitWindow;
        public float DespawnAfter => despawnAfter;

        static readonly float[] DefaultTravelTimes = { 1.5f, 1.35f, 1.2f, 1.05f, 0.95f };

        /// <summary>
        /// La scène a pu garder les anciens réglages à 3 niveaux (objet chargé avant le passage à 5 niveaux) :
        /// on passe à un niveau par morceau, avec un temps de trajet pour chacun.
        /// </summary>
        void UpgradeLevelSettings()
        {
            if (levelCount < MusicTrack.SongCount) levelCount = MusicTrack.SongCount;
            if (travelTimeByLevel == null || travelTimeByLevel.Length < levelCount)
                travelTimeByLevel = (float[])DefaultTravelTimes.Clone();
        }

        void OnValidate() => UpgradeLevelSettings();   // corrige aussi l'Inspector (et donc la scène sauvegardée)

        void Awake()
        {
            UpgradeLevelSettings();
            if (cam == null) cam = Camera.main;
            if (useTableInput)
            {
                activeInput = new TablePlayerInput();
            }
            else
            {
                if (input == null) input = FindFirstObjectByType<KeyboardPlayerInput>();
                if (input == null) input = gameObject.AddComponent<KeyboardPlayerInput>();
                if (input.players == null || input.players.Length != 4) input.SetDefaults();
                activeInput = input;
            }
            // chaque joueur lit les boutons de la place où il est assis (elle change quand la table tourne)
            activeInput = new SeatInput(activeInput, seatOf);
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.loop = false;
            music.spatialBlend = 0f;
        }

        void Start()
        {
            SetupCamera();
            BuildBoard();
            for (int p = 0; p < 4; p++) SetSeatGreyed(p, true);   // grisé dès l'ouverture, avant l'inscription
            EnterState(State.Boot);
        }

        // --------------------------------------------------------------- state machine
        void EnterState(State s)
        {
            state = s;
            stateTimer = 0f;
            HideShopViews();
            switch (s)
            {
                case State.Boot:
                    HideBanner();
                    StartGameIntro();   // la pieuvre arrive en tournant, TEMPOCTOPUS, BIENVENUE !
                    break;
                case State.Join:
                    HideBanner();
                    StartJoin();
                    break;
                case State.RoundIntro:
                    StartPendingPlayers();
                    PrepareMusic();
                    ResetLevelRules();
                    HideBanner();
                    // la pieuvre saute au coquillage du niveau, puis la carte « règle » devant chaque joueur
                    StartLevelTransition();
                    break;
                case State.Rhythm:
                    HideBanner();
                    EndLevelTransition();
                    ApplyLevelLook();
                    StartRhythm();
                    break;
                case State.RoundEnd:
                    FinishTableTurn();   // sécurité : une rotation en cours se termine avec le niveau
                    EndLevelRules();
                    EndRhythmVisuals();
                    if (music != null) music.Stop();
                    for (int p = 0; p < 4; p++)
                        ShowBannerFor(p, round < TotalRounds ? $"FIN DU NIVEAU {Level}" : "FIN DE PARTIE",
                            round < TotalRounds && inGame[p] ? $"{coins[p]} PIÈCES" : "");
                    break;
                case State.Shop:
                    HideBanner();
                    StartShop();
                    break;
                case State.Reveal:
                    StartReveal();
                    break;
                case State.GameEnd:
                    for (int p = 0; p < 4; p++) SetJoinMessage(p, null);   // fin : plus d'inscription, un appui = rejouer
                    ShowFinal();
                    break;
            }
        }

        void Update()
        {
            stateTimer += Time.deltaTime;
            switch (state)
            {
                case State.Boot:
                    if (TickGameIntro()) EnterState(State.Join);
                    break;
                case State.Join:
                    TickJoin();
                    break;
                case State.RoundIntro:
                    if (TickLevelTransition()) EnterState(State.Rhythm);
                    break;
                case State.Rhythm:
                    TickRhythm();
                    break;
                case State.RoundEnd:
                    if (stateTimer > 2.2f) EnterState(round >= TotalRounds ? State.GameEnd : State.Shop);
                    break;
                case State.Shop:
                    TickShop();
                    break;
                case State.Reveal:
                    TickReveal();
                    break;
                case State.GameEnd:
                    TickGameEnd();
                    break;
            }
            CheckLateJoins();  // après le tick : l'appui qui inscrit en retard ne compte pas comme un coup
            UpdateJoinPrompts();
            UpdateFlashes();   // anime l'allumage des boules dans tous les états
            UpdateOctopus();
            UpdateFloaters();
            UpdateRefonte();   // projecteur, cœur de la pieuvre, tourbillon, cartes qui volent
        }

        static string LevelTagline(int level) => level switch
        {
            2 => "ELLE DÉPLIE SES TENTACULES...",
            3 => "ELLE S'AGACE, ÇA ACCÉLÈRE.",
            4 => "ÇA BOUILLONNE DANS LES ABYSSES.",
            5 => "COLÈRE ROUGE. BONNE CHANCE.",
            _ => "ELLE EST CALME. POUR L'INSTANT."
        };

        // --------------------------------------------------------------- rythme
        void StartRhythm()
        {
            // nettoyage
            foreach (var b in active) if (b) Destroy(b.gameObject);
            active.Clear();

            int li = Level - 1;
            travelTime = travelTimeByLevel[Mathf.Clamp(li, 0, travelTimeByLevel.Length - 1)];
            beatLength = MusicTrack.BeatLength(Level);
            songTime = 0f;
            nextNote = 0;
            sardineRng = new System.Random(gameSeed + 777 + round);
            PrepareMusic();
            // la musique démarre quand la 1re bulle possible a eu le temps d'arriver
            musicLeadIn = firstNoteLead + travelTime;
            BuildBeatmap();
            ScheduleMalusForRound();

            rhythmStartDsp = AudioSettings.dspTime;
            if (playMusic && preparedClip != null)
            {
                music.clip = preparedClip;
                music.volume = musicVolume;
                music.PlayScheduled(rhythmStartDsp + musicLeadIn);
            }
        }

        /// <summary>Compose la musique du niveau (pendant l'intro, pour ne pas saccader au départ).</summary>
        void PrepareMusic()
        {
            if (preparedRound == round && preparedClip != null) return;
            if (preparedClip != null) Destroy(preparedClip);
            memoryInfo = MemoryLevel ? new MusicTrack.MemoryInfo() : null;   // niveau 4 : motif à mémoriser en fin de morceau
            preparedClip = MusicTrack.Build(Level, gameSeed + round * 101, levelDuration, out preparedNotes, BreaksFor(Level), memoryInfo);
            preparedRound = round;
        }

        /// <summary>Une bulle par note de la mélodie, identique pour les 4 joueurs (équitable).</summary>
        void BuildBeatmap()
        {
            beatmap.Clear();
            foreach (var n in preparedNotes)
                beatmap.Add(new Note { hitTime = musicLeadIn + n.time, lane = n.lane, length = n.length, kind = n.kind });
            beatmap.Sort((a, b) => a.hitTime.CompareTo(b.hitTime));
            // fin du rythme : la dernière bulle (fin de la traînée pour une bulle longue)
            lastHitTime = beatmap.Count > 0 ? 0f : musicLeadIn + levelDuration;
            foreach (var n in beatmap) lastHitTime = Mathf.Max(lastHitTime, n.hitTime + n.length);
        }

        void TickRhythm()
        {
            // horloge audio : les bulles restent calées sur la musique même si une image est en retard
            songTime = (float)(AudioSettings.dspTime - rhythmStartDsp);

            // spawn des colonnes (même note pour les 4 joueurs)
            while (nextNote < beatmap.Count && songTime >= beatmap[nextNote].hitTime - travelTime)
            {
                SpawnColumn(beatmap[nextNote]);
                nextNote++;
            }

            // la table tourne : pendant le compte à rebours, on change de place, les boutons ne comptent pas
            UpdateTableTurn();

            // entrées : bouton physique -> ligne (la méduse électrique peut en échanger deux)
            for (int p = 0; p < 4; p++)
            {
                if (!Playing(p) || TurningNow) continue;   // hors partie, sans cœur, ou en train de changer de place
                for (int b = 0; b < 3; b++)
                    if (activeInput.GetLaneDown(p, b))
                    {
                        // niveau 3 : le bouton du milieu accepte le défi proposé par la pieuvre
                        if (b == 1 && TryAcceptChallenge(p)) continue;
                        TryHit(p, MapButton(p, b), b);
                    }
            }

            UpdateHolds();
            UpdateLevelRules();
            UpdateMalusEffects();

            // fin de phase : toutes les notes émises ET toutes les bulles arrivées au bord du carré
            // (ou plus personne en jeu au niveau des cœurs)
            if ((nextNote >= beatmap.Count && active.Count == 0 && songTime > lastHitTime + despawnAfter && !TurningNow)
                || EveryoneKnockedOut())
                EnterState(State.RoundEnd);
        }

        void SpawnColumn(Note n)
        {
            foreach (var s in Sides)
            {
                int p = (int)s;
                if (!Playing(p)) continue;   // pas de bulles sur une place hors partie (ou sans cœur)
                // Courant marin : la bulle part plus tard et va plus vite, mais arrive sur la boule au même moment.
                float travel = travelTime * (HasMalusAt(p, MalusType.CourantMarin, n.hitTime) ? courantFactor : 1f);
                // niveau 4 : les bulles du motif à rejouer de mémoire sont invisibles
                spawnKind = n.kind;
                SpawnBubble(p, n.lane, n.hitTime, travel, false, n.length, n.kind == MusicTrack.KindMemoryPlay);
                if (n.kind != MusicTrack.KindNormal) continue;   // pas de sardines pendant le motif

                // Banc de sardines : une fausse bulle sur le contretemps, sur une ligne au hasard
                // (jamais sur une ligne où une vraie bulle arrive au même moment : on ne pourrait pas les distinguer).
                float fakeTime = n.hitTime + beatLength * 0.5f;
                if (HasMalusAt(p, MalusType.BancDeSardines, fakeTime))
                {
                    int start = sardineRng.Next(0, 3);
                    for (int k = 0; k < 3; k++)
                    {
                        int lane = (start + k) % 3;
                        if (RealNoteNear(lane, fakeTime)) continue;
                        SpawnBubble(p, lane, fakeTime, travelTime, true);
                        break;
                    }
                }
            }
        }

        /// <summary>Une vraie bulle (ou la traînée d'une bulle longue) passe-t-elle sur cette ligne vers ce moment ?</summary>
        bool RealNoteNear(int lane, float time)
        {
            float margin = hitWindow * 1.5f;
            foreach (var n in beatmap)
            {
                if (n.lane != lane) continue;
                if (time > n.hitTime - margin && time < n.hitTime + n.length + margin) return true;
            }
            return false;
        }

        void SpawnBubble(int p, int lane, float hitTime, float travel, bool fake, float length = 0f, bool hidden = false)
        {
            var v = views[p];
            bool fish = fake && sardineFish != null;   // banc de sardines : de vrais petits poissons
            var size = fish ? new Vector2(bubbleSize * 1.45f, bubbleSize * 1.45f * sardineFish.height / sardineFish.width) : Vector2.one * bubbleSize;
            var mr = Gfx.Quad($"Bubble_{v.side}_{lane}{(fake ? "_sardine" : "")}", transform,
                              Gfx.SharedMat(fish ? sardineFish : fake ? sardineTex : v.bubbleTex), size, Sort.Bubble);
            mr.transform.rotation = v.root.rotation; // reflet toujours en haut à gauche, vu du joueur
            if (fish) mr.transform.rotation = v.root.rotation * Quaternion.Euler(0f, 0f, 90f);   // la tête vers le joueur
            // courant marin : bulle étirée (effet vitesse)
            if (!fake && travel < travelTime * 0.99f) mr.transform.localScale = new Vector3(size.x * 0.85f, size.y * 1.4f, 1f);

            var spawn = LaneWorld(v, lane, spawnDist, -0.2f);
            var hit = LaneWorld(v, lane, v.hit, -0.2f);                   // pile sur la boule, au hitTime
            var end = LaneWorld(v, lane, v.end, -0.2f);                   // bout de la ligne = bord de l'écran
            var bubble = mr.gameObject.AddComponent<InkBubble>();
            bubble.fake = fake;
            bubble.hidden = hidden;
            bubble.burstColor = fake ? Theme.Sardine : v.light;
            float len = fake ? 0f : length;
            bubble.Init(this, p, lane, hitTime - travel, hitTime, spawn, hit, end,
                        len, len > 0f ? v.trailTex : null, bubbleSize * 0.55f);
            if (fish) bubble.wobble = v.root.right * 0.22f;
            if (!fake && !hidden) DecorateBubble(bubble, mr, p, lane, len);   // dorée (défi), fantôme (niv. 4), change de ligne (niv. 5)
            active.Add(bubble);
        }

        void TryHit(int player, int lane, int button)
        {
            // 2e appui d'une bulle « double appui » déjà frappée une fois (prioritaire sur la bulle suivante)
            if (TryCompleteDoubleTap(player, lane, button)) return;

            InkBubble best = null;
            float bestDelta = float.MaxValue;
            foreach (var b in active)
            {
                if (b == null || b.resolved || b.player != player || b.lane != lane) continue;
                float delta = Mathf.Abs(b.hitTime - songTime);
                if (delta < bestDelta) { bestDelta = delta; best = b; }
            }

            if (best == null || bestDelta > hitWindow)
            {
                // Appui au mauvais moment : la prochaine vraie bulle de cette ligne (déjà partie de la pieuvre)
                // est perdue, où qu'elle soit sur la ligne.
                InkBubble early = null;
                float earlyDelta = float.MaxValue;
                foreach (var b in active)
                {
                    if (b == null || b.resolved || b.fake || !b.Launched || b.player != player || b.lane != lane) continue;
                    float ahead = b.hitTime - songTime;
                    if (ahead > 0f && ahead < earlyDelta) { earlyDelta = ahead; early = b; }
                }
                if (early != null)
                {
                    early.Burst();   // bulle perdue : elle éclate là où elle est au moment de l'appui
                }
                MissPress(player, lane);  // trop tôt ou à vide : RATÉ !
                return;
            }

            best.resolved = true;        // marquée : ne comptera pas comme ratée, pas de re-coup
            if (best.fake)
            {
                // fausse bulle touchée : -50 points, elle vire au rouge corail
                AddPenalty(player, MalusCards.SardinePenalty);
                best.GetComponent<Renderer>().material.color = Theme.WithAlpha(Theme.Corail, 0.95f);
                best.burstColor = Theme.Corail;
                best.Burst();   // éclate là où elle est, en rouge corail
                SpawnFloater(player, lane, $"-{MalusCards.SardinePenalty}", Theme.Corail);
                RegisterMiss(player);
                return;
            }
            // Tolérance : pile sur la bulle = PARFAIT, dans la fenêtre = BIEN (au-delà : RATÉ, plus haut).
            bool perfect = bestDelta <= perfectWindow;
            // niveau 1 : il faudra un 2e appui ; la bulle reste sur la boule en attendant
            if (DoubleTapLevel || best.doubleTap) { StartDoubleTap(best, player, lane, perfect); return; }
            ScoreHit(player, lane, button, best, perfect);
        }

        /// <summary>Note validée : points (PARFAIT multiplié par le combo, BIEN à 50), allumage, éclatement ou maintien.</summary>
        void ScoreHit(int player, int lane, int button, InkBubble best, bool perfect)
        {
            if (best.hidden) memoryHits[player]++;   // niveau 4 : note du motif retrouvée de mémoire
            missStreak[player] = 0;
            ChallengeHit(player);   // niveau 3 : chaque bulle attrapée pendant le défi compte (5 de suite = +1 cœur)
            int mult = 1;
            if (perfect)
            {
                comboCount[player]++;
                mult = PerfectMultiplier(player);
                AddScore(player, pointsPerHit * mult);
            }
            else
            {
                comboCount[player] = 0;      // un BIEN casse le combo
                AddScore(player, goodPoints);
            }
            FlashTarget(player, lane);
            if (best.IsHold)
            {
                best.holding = true;     // bulle longue : il faut maintenir le bouton (elle éclatera au bout)
                best.holdButton = button;
                SpawnFloater(player, lane, perfect ? "PARFAIT · TIENS !" : "BIEN · TIENS !", Theme.Lila);
                return;
            }
            best.BurstOnLine();          // réussie : elle éclate sur la boule fixe
            if (perfect) SpawnFloater(player, lane, mult > 1 ? $"PARFAIT x{mult}" : "PARFAIT", Theme.Or);
            else SpawnFloater(player, lane, "BIEN", Theme.Lila);
        }

        /// <summary>Multiplicateur de la série de PARFAIT : x1, puis +1 à chaque palier atteint.</summary>
        int PerfectMultiplier(int player)
        {
            int m = 1;
            foreach (var step in perfectStreakSteps) if (comboCount[player] >= step) m++;
            return m;
        }

        readonly float[] lastMissFloater = new float[12];

        /// <summary>Appui sans bulle à frapper : combo perdu, quelques points en moins, « RATÉ ! ».</summary>
        void MissPress(int player, int lane)
        {
            AddPenalty(player, missPenalty);
            RegisterMiss(player, true);
            LookAt(player);
            // un seul « RATÉ ! » à la fois par ligne, même si on tape très vite
            int k = player * 3 + lane;
            if (Time.time - lastMissFloater[k] > 0.3f)
            {
                lastMissFloater[k] = Time.time;
                SpawnFloater(player, lane, "RATÉ !", Theme.Corail);
            }
        }

        /// <summary>Bulle longue tenue jusqu'au bout : elle compte dans le combo et profite du multiplicateur.</summary>
        void HoldSuccess(InkBubble b)
        {
            comboCount[b.player]++;
            int mult = PerfectMultiplier(b.player);
            AddScore(b.player, pointsPerHit * mult);
            SpawnFloater(b.player, b.lane, mult > 1 ? $"TENU ! x{mult}" : "TENU !", Theme.Or);
        }

        /// <summary>Bulles longues en cours : bouton maintenu jusqu'au bout = réussie, lâché trop tôt = ratée.</summary>
        void UpdateHolds()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var b = active[i];
                if (b == null || !b.holding) continue;
                if (songTime >= b.EndTime)
                {
                    b.holding = false;
                    FlashTarget(b.player, b.lane);
                    HoldSuccess(b);
                    b.Burst();   // traînée vidée sur la boule : la bulle éclate
                    continue;
                }
                if (!activeInput.GetLane(b.player, b.holdButton))
                {
                    b.holding = false;
                    if (songTime >= b.EndTime - holdReleaseGrace)
                    {
                        HoldSuccess(b);
                        b.Burst();
                    }
                    else
                    {
                        // lâchée trop tôt : pas de bonus, le combo retombe
                        comboCount[b.player] = 0;
                        RefreshPanel(b.player);
                        RegisterMiss(b.player);
                        b.Burst();   // éclate là où elle est (sur la boule) au moment où on lâche
                        SpawnFloater(b.player, b.lane, "RATÉ !", Theme.Corail);
                    }
                    continue;
                }
                // maintenue : la boule reste allumée
                views[b.player].flash[b.lane] = flashDuration;
                ApplyFlashVisual(views[b.player], b.lane, 1f);
            }
        }

        public void NotifyMissed(InkBubble b)
        {
            if (b == null || b.resolved) return;
            b.resolved = true;           // raté, ne rapporte rien
            b.Burst();                   // fenêtre de frappe passée : éclate juste après la boule fixe
            if (b.fake) return;          // laisser passer une fausse bulle, c'est bien joué
            comboCount[b.player] = 0;    // le combo retombe à zéro
            RefreshPanel(b.player);
            LookAt(b.player);            // la pieuvre tourne les yeux vers le dernier joueur qui s'est trompé
            RegisterMiss(b.player);
        }

        public void Forget(InkBubble b) => active.Remove(b);

        void AddScore(int player, int pts)
        {
            if (Level == 5 && state == State.Rhythm) pts *= 2;   // niveau 5 : points x2, rien n'est joué avant la fin
            playerScore[player] += pts;
            coins[player] += coinsPerHit;
            RefreshPanel(player);
        }

        void AddPenalty(int player, int pts)
        {
            int lost = Mathf.Min(pts, playerScore[player]);
            playerScore[player] -= lost;
            comboCount[player] = 0;
            RefreshPanel(player);
        }

        // --------------------------------------------------------------- fin de partie
        void ShowFinal()
        {
            var order = new List<int>();
            for (int p = 0; p < 4; p++) if (inGame[p]) order.Add(p);   // seulement les joueurs de la partie
            order.Sort((a, b) => playerScore[b].CompareTo(playerScore[a]));
            var ranks = new int[4];
            for (int i = 0; i < order.Count; i++)
                ranks[order[i]] = (i > 0 && playerScore[order[i]] == playerScore[order[i - 1]]) ? ranks[order[i - 1]] : i + 1; // égalité = même place

            var winners = order.FindAll(p => ranks[p] == 1);
            string winnerLine = winners.Count == 1
                ? $"{Playfield.ShortName(Sides[winners[0]])} GAGNE !"
                : "ÉGALITÉ : " + string.Join(" · ", winners.ConvertAll(p => Playfield.ShortName(Sides[p])));

            // le même gagnant affiché de chaque côté de la table, puis la place de chacun
            foreach (int p in order)
            {
                bool won = ranks[p] == 1;
                string place = ranks[p] == 1 ? "1ER" : $"{ranks[p]}E";
                ShowBannerFor(p, $"<color=#f5b930>{(won && winners.Count == 1 ? "TU GAGNES !" : winnerLine)}</color>",
                    $"TOI : {place} · {Thousands(playerScore[p])} POINTS");
                SetPanelWinner(p, won);
                RefreshPanel(p);
            }
            Debug.Log($"[TempOctopus] Fin de partie ({playerCount} joueurs). Scores : " + string.Join(" ", order.ConvertAll(p => $"{Playfield.ShortName(Sides[p])}={playerScore[p]}")));
        }

        bool replayPromptShown;

        void TickGameEnd()
        {
            if (stateTimer < 4f) return;
            if (!replayPromptShown)
            {
                replayPromptShown = true;
                foreach (var v in views) if (v.bannerSub) v.bannerSub.text += "\nAPPUIE SUR UN BOUTON POUR REJOUER";
            }
            // rejouer = recharger la scène : on revient à l'inscription des joueurs
            for (int p = 0; p < 4; p++)
                for (int b = 0; b < 3; b++)
                    if (activeInput.GetLaneDown(p, b))
                    {
                        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                        return;
                    }
        }

        // --------------------------------------------------------------- inscription des joueurs
        // Chacun appuie sur un bouton de SA place pour la rejoindre (n'importe quelle combinaison de places).
        // Une fois inscrit, on ne peut plus se retirer. Un inscrit maintient un bouton pour lancer (2 joueurs minimum).
        const int MinPlayers = 2;
        const float JoinInputDelay = 0.6f;      // ignore un appui encore en cours (ex. celui qui a relancé la partie)

        readonly bool[] joined = new bool[4];
        readonly int[] launchButton = { -1, -1, -1, -1 }; // bouton maintenu pour lancer (-1 = aucun)
        readonly float[] launchHeld = new float[4];        // depuis combien de temps (s)

        int JoinedCount()
        {
            int n = 0;
            for (int p = 0; p < 4; p++) if (joined[p]) n++;
            return n;
        }

        void StartJoin()
        {
            for (int p = 0; p < 4; p++)
            {
                joined[p] = false;
                inGame[p] = false;
                launchButton[p] = -1;
                launchHeld[p] = 0f;
                views[p].root.gameObject.SetActive(true);
                SetSeatGreyed(p, true);     // tout le monde commence grisé : on appuie pour rejoindre
            }
            ResetVotes();
            ApplyLevelLook();
            RefreshJoin();
        }

        void TickJoin()
        {
            if (stateTimer < JoinInputDelay) return;
            bool changed = false;
            for (int p = 0; p < 4; p++)
            {
                for (int b = 0; b < 3; b++)
                {
                    if (!activeInput.GetLaneDown(p, b)) continue;
                    if (!joined[p])
                    {
                        // l'appui qui inscrit ne compte pas pour lancer : il faudra réappuyer
                        joined[p] = true;
                        SetSeatGreyed(p, false);
                        FlashTarget(p, b);
                        SpawnFloater(p, b, "PRÊT !", Theme.Or);
                    }
                    else
                    {
                        // gauche = vote « Normal », droite = vote « Noël » (on peut changer d'avis)
                        if (b != 1) SetVote(p, b == 0 ? 0 : 1);
                        if (launchButton[p] < 0)
                        {
                            launchButton[p] = b;
                            launchHeld[p] = 0f;
                        }
                    }
                    changed = true;
                    break;
                }

                // bouton de lancement relâché : on repart de zéro
                if (launchButton[p] >= 0)
                {
                    if (!activeInput.GetLane(p, launchButton[p])) { launchButton[p] = -1; changed = true; }
                    else
                    {
                        // seul inscrit : le maintien ne compte pas encore (sinon départ immédiat à l'arrivée du 2e)
                        launchHeld[p] = JoinedCount() >= MinPlayers ? launchHeld[p] + Time.deltaTime : 0f;
                        views[p].flash[launchButton[p]] = flashDuration;  // la boule reste allumée pendant l'appui
                        ApplyFlashVisual(views[p], launchButton[p], 1f);
                        changed = true;
                    }
                }
            }

            if (JoinedCount() >= MinPlayers)
                for (int p = 0; p < 4; p++)
                    if (launchButton[p] >= 0 && launchHeld[p] >= launchHoldTime) { LaunchGame(); return; }

            if (changed) RefreshJoin();
        }

        /// <summary>Consigne de chaque place : rejoindre, attendre un 2e joueur, maintenir pour lancer, lancement en cours.</summary>
        void RefreshJoin()
        {
            int count = JoinedCount();
            // lancement en cours : celui qui maintient depuis le plus longtemps
            int launcher = -1;
            for (int p = 0; p < 4; p++)
                if (launchButton[p] >= 0 && (launcher < 0 || launchHeld[p] > launchHeld[launcher])) launcher = p;
            bool launching = launcher >= 0 && count >= MinPlayers;
            string left = launching
                ? Mathf.Max(0f, launchHoldTime - launchHeld[launcher]).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',')
                : "";

            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                if (!joined[p])
                {
                    // place grisée : « APPUYER POUR REJOINDRE » suffit, sauf pendant le compte à rebours
                    if (launching) SetHeader(v, $"DÉPART DANS {left} S", "APPUIE VITE POUR JOUER !");
                    else HideHeader(v);
                }
                else if (launching) SetHeader(v, $"DÉPART DANS {left} S", p == launcher ? "GARDE LE BOUTON APPUYÉ" : $"{count} JOUEURS");
                else if (count < MinPlayers) SetHeader(v, $"{Playfield.ShortName(Sides[p])} · PRÊT !", "EN ATTENTE D'UN AUTRE JOUEUR");
                else SetHeader(v, $"{count} JOUEURS PRÊTS", "VOTE : GAUCHE NORMAL · DROITE NOËL · MAINTIENS POUR LANCER");
            }
            RefreshVotes();
        }

        void HideHeader(PlayerView v)
        {
            v.shopHeader.gameObject.SetActive(false);
            v.shopSub.gameObject.SetActive(false);
        }

        /// <summary>Lance la partie avec les places inscrites ; les autres restent grisées et peuvent rejoindre en retard.</summary>
        void LaunchGame()
        {
            playerCount = JoinedCount();
            var names = new List<string>();
            for (int p = 0; p < 4; p++)
            {
                inGame[p] = joined[p];
                if (inGame[p]) names.Add(Playfield.ShortName(Sides[p]));
            }
            Debug.Log($"[TempOctopus] Partie à {playerCount} joueurs : {string.Join(", ", names)}");
            ChooseMode();   // le mode le plus voté (égalité : la pieuvre tire au sort)
            gameSeed = System.Environment.TickCount & 0xFFFFF;   // morceaux, motifs et cartes différents à chaque partie
            ScheduleTableTurns();
            EnterState(State.RoundIntro);
        }

        // --------------------------------------------------------------- arrivée en retard
        // Une place grisée peut rejoindre à tout moment de la partie, avec 0 point et 0 pièce.
        // Intro ou rythme : elle joue tout de suite (bulles dès la note suivante).
        // Fin de niveau, boutique, révélation : inscrite tout de suite, elle joue au niveau suivant.

        bool LateJoinOpen => (state is State.RoundIntro or State.Rhythm or State.RoundEnd or State.Shop or State.Reveal) && !TurningNow;
        bool PlaysNow => state is State.RoundIntro or State.Rhythm;

        /// <summary>Appelé après le tick de l'état : l'appui qui inscrit ne compte donc pas comme un coup raté.</summary>
        void CheckLateJoins()
        {
            if (!LateJoinOpen) return;
            for (int p = 0; p < 4; p++)
            {
                if (joined[p]) continue;
                for (int b = 0; b < 3; b++)
                {
                    if (!activeInput.GetLaneDown(p, b)) continue;
                    joined[p] = true;
                    SetSeatGreyed(p, false);
                    FlashTarget(p, b);
                    if (PlaysNow)
                    {
                        StartPlaying(p);
                        SpawnFloater(p, b, "C'EST PARTI !", Theme.Or);
                    }
                    else SetJoinMessage(p, "TU JOUES AU PROCHAIN NIVEAU");
                    break;
                }
            }
        }

        void StartPlaying(int p)
        {
            if (inGame[p]) return;
            inGame[p] = true;
            playerCount++;
            SetJoinMessage(p, null);
            RefreshPanel(p);
            OnPlayerStartsPlaying(p);
            Debug.Log($"[TempOctopus] {Playfield.ShortName(Sides[p])} rejoint la partie (niveau {Level}) : {playerCount} joueurs");
        }

        /// <summary>Début d'un niveau : ceux qui se sont inscrits pendant la boutique ou la révélation entrent en jeu.</summary>
        void StartPendingPlayers()
        {
            for (int p = 0; p < 4; p++)
                if (joined[p] && !inGame[p]) StartPlaying(p);
        }

        static string Thousands(int v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture); // 12100 -> 12,100
    }
}
