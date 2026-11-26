using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Pilote du jeu TempOctopus (1re passe : squelette + 1 manche rythme jouable).
    /// - Construit le plateau procéduralement (caméra top-down, cibles, lignes guides, HUD).
    /// - State machine : Boot -> (Rhythm -> Powers)* -> GameEnd, sur 3 manches.
    /// - La phase rythme est complète ; la phase Powers est un stub (log + pause) à étoffer.
    /// Les 4 joueurs sont dans l'ordre : 0=Haut(Rouge) 1=Bas(Rouge) 2=Gauche(Bleu) 3=Droite(Bleu).
    /// </summary>
    public class GameDirector : MonoBehaviour
    {
        [Header("Références")]
        public Camera cam;
        public Transform octopus;
        public KeyboardPlayerInput input;

        [Header("Match")]
        public int totalRounds = 3;

        [Header("Rythme")]
        public float rhythmDuration = 15f;   // durée de jeu demandée
        public float travelTime = 2f;        // temps bulle centre -> ligne de frappe (vitesse fixe)
        public float noteInterval = 0.6f;    // cadence des bulles
        public float firstNoteLead = 1.0f;   // délai avant la 1re bulle
        [Range(0.05f, 0.4f)] public float hitWindow = 0.18f;
        public float despawnAfter = 1.1f;    // temps avant disparition après la ligne de frappe
        public int pointsPerHit = 100;

        [Header("Géométrie (unités monde, caméra ortho = 5.4)")]
        public float spawnDist = 1.3f;       // sortie, juste autour de la pieuvre
        public float hitDist = 4.3f;         // ligne de frappe, côté joueur
        public float overshoot = 2.5f;       // au-delà de la ligne, vers le joueur
        public float laneSpacing = 1.35f;    // écart entre les 3 lignes
        public float bubbleSize = 0.7f;

        [Header("Couleurs")]
        public Color waterColor = new Color(0.03f, 0.09f, 0.16f);
        public Color redTeam = new Color(0.95f, 0.30f, 0.33f);
        public Color blueTeam = new Color(0.30f, 0.55f, 0.97f);
        public Color inkColor = new Color(0.05f, 0.04f, 0.09f);

        [Header("Fond & centre (style maquette)")]
        [Tooltip("Nom du PNG de fond placé dans un dossier Resources (sans extension).")]
        public string backgroundResource = "Bioluminescent_lagoon";
        [Tooltip("Couleur de la pieuvre au centre (placeholder si aucune pieuvre n'est branchée).")]
        public Color octopusColor = new Color(0.72f, 0.45f, 0.95f);

        // ---- état ----
        public enum State { Boot, Rhythm, Powers, GameEnd }
        State state = State.Boot;
        int round = 1;
        float stateTimer;

        static readonly PlayerSide[] Sides = { PlayerSide.Top, PlayerSide.Bottom, PlayerSide.Left, PlayerSide.Right };
        readonly int[] playerScore = new int[4];
        readonly int[] teamScore = new int[2]; // [Red, Blue]

        // ---- runtime rythme ----
        float songTime;
        struct Note { public float hitTime; public int lane; }
        readonly List<Note> beatmap = new();
        int nextNote;
        float lastHitTime;
        readonly List<InkBubble> active = new();

        // ---- visuels / HUD ----
        Material inkMat, redMat, blueMat, targetMat;
        TextMesh centerLabel;

        // Panneaux de score dans les coins (PLAYER / score / TEAM / COMBO), façon maquette.
        class ScorePanel { public TextMesh score, team, combo; }
        readonly ScorePanel[] panels = new ScorePanel[4];
        readonly int[] comboCount = new int[4];

        // Libellé affiché par panneau (numéros/équipes repris de la maquette).
        static string PlayerLabel(PlayerSide s) => s switch
        {
            PlayerSide.Top => "PLAYER 03 / RED",
            PlayerSide.Bottom => "PLAYER 04 / RED",
            PlayerSide.Left => "PLAYER 01 / BLUE",
            PlayerSide.Right => "PLAYER 02 / BLUE",
            _ => "PLAYER"
        };

        static string Thousands(int v) => v.ToString("#,0"); // 12100 -> 12,100

        // Cibles fixes (disque de frappe) par [joueur, ligne], pour l'effet d'allumage au contact.
        readonly MeshRenderer[,] targetRenderers = new MeshRenderer[4, 3];
        readonly Color[,] targetBaseColor = new Color[4, 3];
        readonly Vector3[,] targetBaseScale = new Vector3[4, 3];
        // Minuteur d'allumage par cible : rempli à flashDuration au coup, décrémenté chaque frame.
        readonly float[,] flashTimer = new float[4, 3];
        [Tooltip("Durée (s) du retour à la normale après l'allumage de la cible. L'éclat est instantané.")]
        public float flashDuration = 0.25f;

        public float SongTime => songTime;
        public float HitWindow => hitWindow;
        public float DespawnAfter => despawnAfter;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            if (input == null) input = FindFirstObjectByType<KeyboardPlayerInput>();
            if (input == null) input = gameObject.AddComponent<KeyboardPlayerInput>();
            if (input.players == null || input.players.Length != 4) input.SetDefaults();
        }

        void Start()
        {
            SetupCamera();
            BuildMaterials();
            BuildBackground();
            BuildCenterOctopus();
            BuildField();
            BuildHud();
            EnterState(State.Boot);
        }

        // --------------------------------------------------------------- setup
        void SetupCamera()
        {
            if (cam == null) return;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;              // 1920x1080 -> demi-hauteur
            cam.transform.position = new Vector3(0, 0, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = waterColor;
        }

        /// <summary>Grand quad texturé derrière tout le jeu, étiré pour remplir l'écran.</summary>
        void BuildBackground()
        {
            var tex = Resources.Load<Texture2D>(backgroundResource);
            if (tex == null)
            {
                Debug.LogWarning($"[TempOctopus] Fond '{backgroundResource}' introuvable dans un dossier Resources ; couleur unie conservée.");
                return;
            }
            float halfH = cam != null ? cam.orthographicSize : 5.4f;
            float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Background";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, 2f);   // z le plus grand = derrière tout le reste
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(halfW * 2f, halfH * 2f, 1f);

            var mat = MakeUnlit(Color.white);
            mat.mainTexture = tex;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>Pieuvre au centre. Si aucune n'est branchée, pose un disque violet (placeholder).</summary>
        void BuildCenterOctopus()
        {
            if (octopus != null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "OctopusPlaceholder";
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, -0.1f);
            go.transform.localScale = Vector3.one * 1.7f;
            go.GetComponent<MeshRenderer>().sharedMaterial = MakeUnlit(octopusColor);
            octopus = go.transform;
        }

        void BuildMaterials()
        {
            inkMat = MakeUnlit(inkColor);
            redMat = MakeUnlit(redTeam);
            blueMat = MakeUnlit(blueTeam);
            targetMat = MakeUnlit(new Color(1f, 1f, 1f, 1f));
        }

        static Material MakeUnlit(Color c)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            var m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        Material TeamMat(PlayerSide s) => Playfield.TeamOf(s) == Team.Red ? redMat : blueMat;

        /// <summary>Position monde d'une ligne pour un côté donné, à une distance du centre.</summary>
        Vector3 LanePos(PlayerSide s, int lane, float dist, float z = 0f)
        {
            Vector2 d = Playfield.Dir(s);
            Vector2 p = Playfield.Perp(s);
            Vector2 xy = d * dist + p * ((lane - 1) * laneSpacing);
            return new Vector3(xy.x, xy.y, z);
        }

        void BuildField()
        {
            var root = new GameObject("Playfield").transform;
            root.SetParent(transform);

            foreach (var s in Sides)
            {
                for (int lane = 0; lane < 3; lane++)
                {
                    // ligne guide (centre -> au-delà de la frappe)
                    var start = LanePos(s, lane, spawnDist, 0.1f);
                    var end = LanePos(s, lane, hitDist + overshoot, 0.1f);
                    var lineGo = new GameObject($"Guide_{s}_{lane}");
                    lineGo.transform.SetParent(root);
                    var lr = lineGo.AddComponent<LineRenderer>();
                    lr.material = targetMat;
                    lr.startColor = lr.endColor = new Color(1, 1, 1, 0.08f);
                    lr.widthMultiplier = 0.06f;
                    lr.positionCount = 2;
                    lr.useWorldSpace = true;
                    lr.numCapVertices = 2;
                    lr.SetPosition(0, start);
                    lr.SetPosition(1, end);

                    // cible (ligne de frappe) : disque fin teinté équipe
                    var target = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    target.name = $"Target_{s}_{lane}";
                    DestroyImmediate(target.GetComponent<Collider>());
                    target.transform.SetParent(root);
                    target.transform.position = LanePos(s, lane, hitDist, 0.15f);
                    target.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // disque face caméra
                    target.transform.localScale = new Vector3(bubbleSize * 1.25f, 0.02f, bubbleSize * 1.25f);
                    var mr = target.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = TeamMat(s);
                    var baseCol = new Color(TeamMat(s).color.r, TeamMat(s).color.g, TeamMat(s).color.b, 1f);
                    mr.material.color = baseCol;
                    // mémorise la cible pour l'effet d'allumage lors d'un coup réussi
                    targetRenderers[(int)s, lane] = mr;
                    targetBaseColor[(int)s, lane] = baseCol;
                    targetBaseScale[(int)s, lane] = target.transform.localScale;

                    // numéro de la ligne (touche 1..3), lisible depuis la place du joueur
                    var num = MakeLabel($"Num_{s}_{lane}", LanePos(s, lane, hitDist, -0.3f),
                                        Playfield.ZRotation(s), 0.14f, Color.white);
                    num.text = (lane + 1).ToString();
                }
            }
        }

        /// <summary>
        /// Coin (vu de dessus) attribué à chaque joueur : le coin proche situé à SA droite
        /// quand il est assis à son bord, face au centre. Les 4 coins sont utilisés.
        ///   Haut   -> haut-gauche    Droite -> haut-droit
        ///   Gauche -> bas-gauche     Bas    -> bas-droit
        /// </summary>
        static Vector2 CornerDir(PlayerSide s) => s switch
        {
            PlayerSide.Top => new Vector2(-1f, 1f),    // haut-gauche
            PlayerSide.Right => new Vector2(1f, 1f),   // haut-droit
            PlayerSide.Left => new Vector2(-1f, -1f),  // bas-gauche
            PlayerSide.Bottom => new Vector2(1f, -1f), // bas-droit
            _ => new Vector2(1f, 1f)
        };

        void BuildHud()
        {
            BuildScorePanels();
            centerLabel = MakeLabel("CenterLabel", new Vector3(0, 0, -1f), 0f, 0.22f, Color.white);
            centerLabel.text = "";
        }

        /// <summary>
        /// Panneau de score dans chaque coin : fond sombre + PLAYER / score / TEAM / COMBO,
        /// le tout pivoté pour être lu à l'endroit depuis la place du joueur (écran posé à plat).
        /// </summary>
        void BuildScorePanels()
        {
            // extents visibles de la caméra ortho : demi-hauteur = orthographicSize,
            // demi-largeur = orthographicSize * aspect (sur un écran large, Y < X).
            float halfH = cam != null ? cam.orthographicSize : 5.4f;
            float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);

            // demi-dimensions du panneau (local) : large horizontalement, plus court en hauteur
            const float panelHalfW = 1.6f;   // -> largeur 3.2
            const float panelHalfH = 0.85f;  // -> hauteur 1.7
            const float edgePad = 0.15f;

            foreach (var s in Sides)
            {
                int i = (int)s;
                Vector2 c = CornerDir(s);
                var col = Playfield.TeamOf(s) == Team.Red ? redTeam : blueTeam;
                bool horizontal = s == PlayerSide.Top || s == PlayerSide.Bottom;

                // empreinte à l'écran après rotation (les côtés sont pivotés de 90°)
                float footW = horizontal ? panelHalfW : panelHalfH;
                float footH = horizontal ? panelHalfH : panelHalfW;

                // racine posée dans le coin, juste assez à l'intérieur pour ne rien rogner, pivotée vers le joueur
                var root = new GameObject($"Panel_{s}").transform;
                root.SetParent(transform);
                root.position = new Vector3(c.x * (halfW - footW - edgePad),
                                            c.y * (halfH - footH - edgePad), -0.5f);
                root.rotation = Quaternion.Euler(0f, 0f, Playfield.ZRotation(s));

                // fond translucide sombre (légèrement derrière le texte)
                var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                bg.name = "PanelBG";
                DestroyImmediate(bg.GetComponent<Collider>());
                bg.transform.SetParent(root, false);
                bg.transform.localPosition = new Vector3(0f, 0f, 0.6f);
                bg.transform.localScale = new Vector3(panelHalfW * 2f, panelHalfH * 2f, 1f);
                var bgMat = MakeUnlit(new Color(0.02f, 0.06f, 0.11f, 0.82f));
                MakeTransparent(bgMat);
                bg.GetComponent<MeshRenderer>().sharedMaterial = bgMat;

                // textes (coordonnées locales, lisibles quand la racine n'est pas pivotée).
                // Tailles calibrées sur la largeur réelle du TextMesh pour tenir dans les 3,2 du panneau.
                var title = MakeChildLabel(root, "Title", new Vector3(0f, 0.60f, 0f), 0.05f, col);
                title.text = PlayerLabel(s);
                var score = MakeChildLabel(root, "Score", new Vector3(0f, 0.10f, 0f), 0.16f, Color.white);
                score.text = "0";
                var team = MakeChildLabel(root, "Team", new Vector3(0f, -0.45f, 0f), 0.058f, col);
                team.text = "TEAM 0";
                var combo = MakeChildLabel(root, "Combo", new Vector3(0f, -0.70f, 0f), 0.058f, new Color(0.78f, 0.85f, 0.96f));
                combo.text = "0 COMBO";

                panels[i] = new ScorePanel { score = score, team = team, combo = combo };
            }
        }

        void RefreshPanel(int player)
        {
            var p = panels[player];
            if (p == null) return;
            int team = (int)Playfield.TeamOf(Sides[player]);
            if (p.score) p.score.text = Thousands(playerScore[player]);
            if (p.team) p.team.text = "TEAM " + Thousands(teamScore[team]);
            if (p.combo) p.combo.text = comboCount[player] + " COMBO";
        }

        /// <summary>Rend un matériau URP/Unlit translucide (fallback silencieux si propriétés absentes).</summary>
        static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        /// <summary>Comme MakeLabel mais enfant d'une racine (position/rotation locales).</summary>
        TextMesh MakeChildLabel(Transform parent, string name, Vector3 localPos, float size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>();
            tm.characterSize = size;
            tm.fontSize = 72;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        TextMesh MakeLabel(string name, Vector3 pos, float zRot, float size, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, 0, zRot);
            var tm = go.AddComponent<TextMesh>();
            tm.characterSize = size;
            tm.fontSize = 72;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = col;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        // --------------------------------------------------------------- state machine
        void EnterState(State s)
        {
            state = s;
            stateTimer = 0f;
            switch (s)
            {
                case State.Boot:
                    centerLabel.text = "TempOctopus\nManche 1";
                    break;
                case State.Rhythm:
                    StartRhythm();
                    break;
                case State.Powers:
                    RunPowersStub();
                    break;
                case State.GameEnd:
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
                    if (stateTimer > 1.5f) EnterState(State.Rhythm);
                    break;
                case State.Rhythm:
                    TickRhythm();
                    break;
                case State.Powers:
                    if (stateTimer > 3f)
                    {
                        if (round >= totalRounds) EnterState(State.GameEnd);
                        else { round++; EnterState(State.Rhythm); }
                    }
                    break;
                case State.GameEnd:
                    break;
            }
            UpdateFlashes(); // anime l'allumage des cibles dans tous les états
        }

        // --------------------------------------------------------------- rythme
        void StartRhythm()
        {
            // nettoyage
            foreach (var b in active) if (b) Destroy(b.gameObject);
            active.Clear();

            songTime = 0f;
            nextNote = 0;
            BuildBeatmap();
            centerLabel.text = "";
        }

        void BuildBeatmap()
        {
            beatmap.Clear();
            int prev = -1;
            float t = firstNoteLead + travelTime; // 1re frappe
            float end = rhythmDuration + travelTime + firstNoteLead;
            var rng = new System.Random(1234 + round); // reproductible par manche, identique pour les 4 joueurs (équitable)
            while (t <= end)
            {
                int lane = rng.Next(0, 3);
                if (lane == prev && rng.Next(0, 2) == 0) lane = (lane + 1) % 3; // évite trop de répétitions
                prev = lane;
                beatmap.Add(new Note { hitTime = t, lane = lane });
                t += noteInterval;
            }
            lastHitTime = beatmap.Count > 0 ? beatmap[^1].hitTime : end;
        }

        void TickRhythm()
        {
            songTime += Time.deltaTime;

            // spawn des colonnes (même note pour les 4 joueurs)
            while (nextNote < beatmap.Count && songTime >= beatmap[nextNote].hitTime - travelTime)
            {
                SpawnColumn(beatmap[nextNote]);
                nextNote++;
            }

            // entrées
            for (int p = 0; p < 4; p++)
                for (int l = 0; l < 3; l++)
                    if (input.GetLaneDown(p, l))
                        TryHit(p, l);

            // HUD timer (compte à rebours sur les 15 s de jeu)
            float remaining = Mathf.Max(0f, (firstNoteLead + rhythmDuration) - songTime);
            centerLabel.text = Mathf.CeilToInt(remaining).ToString();

            // fin de phase : toutes les notes émises ET toutes les bulles arrivées au bord du carré
            if (nextNote >= beatmap.Count && active.Count == 0 && songTime > lastHitTime + despawnAfter)
            {
                centerLabel.text = $"Manche {round}\nRouge {teamScore[0]}  -  Bleu {teamScore[1]}";
                EnterState(State.Powers);
            }
        }

        void SpawnColumn(Note n)
        {
            foreach (var s in Sides)
            {
                int p = (int)s;
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"Bubble_{s}_{n.lane}";
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(transform);
                go.transform.localScale = new Vector3(bubbleSize, bubbleSize, bubbleSize * 0.5f);
                var mr = go.GetComponent<MeshRenderer>();
                // encre teintée équipe, assez claire pour rester lisible sur le fond sombre
                var c = Color.Lerp(inkColor, TeamMat(s).color, 0.8f);
                mr.sharedMaterial = TeamMat(s);
                mr.material.color = c;

                var spawn = LanePos(s, n.lane, spawnDist, -0.2f);
                var hit = LanePos(s, n.lane, hitDist, -0.2f);                 // pile sur la boule, au hitTime
                var end = LanePos(s, n.lane, hitDist + overshoot, -0.2f);     // bout de la ligne = bord du carré
                var bubble = go.AddComponent<InkBubble>();
                bubble.Init(this, p, n.lane, n.hitTime - travelTime, n.hitTime, spawn, hit, end);
                active.Add(bubble);
            }
        }

        void TryHit(int player, int lane)
        {
            InkBubble best = null;
            float bestDelta = float.MaxValue;
            foreach (var b in active)
            {
                if (b == null || b.resolved || b.player != player || b.lane != lane) continue;
                float delta = Mathf.Abs(b.hitTime - songTime);
                if (delta < bestDelta) { bestDelta = delta; best = b; }
            }
            if (best != null && bestDelta <= hitWindow)
            {
                best.resolved = true;        // marquée réussie : ne comptera pas comme ratée, pas de re-coup
                AddScore(player, pointsPerHit);
                FlashTarget(player, lane);   // flash au passage : seule la boule s'allume, la bulle continue
            }
        }

        /// <summary>
        /// Allume la cible touchée : plein éclat appliqué IMMÉDIATEMENT (dès cette frame),
        /// puis estompé par UpdateFlashes. Rappelé à chaque coup, il relance l'éclat proprement.
        /// </summary>
        void FlashTarget(int player, int lane)
        {
            if (player < 0 || player >= 4 || lane < 0 || lane >= 3) return;
            if (targetRenderers[player, lane] == null) return;
            flashTimer[player, lane] = flashDuration;
            ApplyFlashVisual(player, lane, 1f); // éclat instantané, sans attendre la frame suivante
        }

        /// <summary>Estompe l'allumage de chaque cible active, et la remet à l'état de base à la fin.</summary>
        void UpdateFlashes()
        {
            if (flashDuration <= 0f) return;
            for (int p = 0; p < 4; p++)
                for (int l = 0; l < 3; l++)
                {
                    if (flashTimer[p, l] <= 0f) continue;
                    flashTimer[p, l] -= Time.deltaTime;
                    if (flashTimer[p, l] <= 0f)
                    {
                        flashTimer[p, l] = 0f;
                        ApplyFlashVisual(p, l, 0f); // retour exact à la couleur/taille de base
                    }
                    else
                    {
                        ApplyFlashVisual(p, l, flashTimer[p, l] / flashDuration);
                    }
                }
        }

        /// <summary>glow = 1 -> cible pleinement allumée (vif + grossie), 0 -> état de base.</summary>
        void ApplyFlashVisual(int p, int l, float glow)
        {
            var mr = targetRenderers[p, l];
            if (mr == null) return;
            Color baseCol = targetBaseColor[p, l];
            Color bright = Color.Lerp(baseCol, Color.white, 0.8f); // couleur d'équipe poussée vers le blanc
            SetTargetColor(mr, Color.Lerp(baseCol, bright, glow));
            mr.transform.localScale = Vector3.Lerp(targetBaseScale[p, l], targetBaseScale[p, l] * 1.4f, glow);
        }

        static void SetTargetColor(MeshRenderer mr, Color c)
        {
            var m = mr.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
        }

        public void NotifyMissed(InkBubble b)
        {
            if (b == null || b.resolved) return;
            b.resolved = true; // raté, ne rapporte rien
            comboCount[b.player] = 0; // le combo retombe à zéro
            RefreshPanel(b.player);
        }

        public void Forget(InkBubble b) => active.Remove(b);

        void AddScore(int player, int pts)
        {
            playerScore[player] += pts;
            var side = Sides[player];
            teamScore[(int)Playfield.TeamOf(side)] += pts;
            comboCount[player]++;
            RefreshPanel(player);
        }

        // --------------------------------------------------------------- powers (stub)
        void RunPowersStub()
        {
            var rng = new System.Random(99 + round);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Powers - stub] Manche {round} : distribution selon les points");
            foreach (var s in Sides)
            {
                int p = (int)s;
                var card = PowerCards.All[rng.Next(PowerCards.All.Count)];
                sb.AppendLine($"  {s} ({Playfield.TeamOf(s)}) {playerScore[p]}pts -> {card.Title} : {card.Description}");
            }
            Debug.Log(sb.ToString());
            centerLabel.text = round < totalRounds ? $"Manche {round}\nterminée…" : "Dernière manche finie…";
        }

        // --------------------------------------------------------------- fin
        void ShowFinal()
        {
            string winner = teamScore[0] == teamScore[1] ? "Égalité"
                          : teamScore[0] > teamScore[1] ? "ROUGE gagne" : "BLEU gagne";
            centerLabel.text = $"{winner}\nRouge {teamScore[0]}  -  Bleu {teamScore[1]}";
            Debug.Log($"[TempOctopus] Fin de partie. Rouge={teamScore[0]} Bleu={teamScore[1]} -> {winner}");
        }
    }
}
