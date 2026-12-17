using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Construction du plateau et du HUD, au style du site / de la charte Canva / de la maquette Figma.
    /// Tout ce qui appartient à un joueur vit dans son repère (PlayerView.root) :
    /// -y pointe vers lui, +x vers sa droite. Ses textes sont donc lisibles depuis sa place.
    /// </summary>
    public partial class GameDirector
    {
        /// <summary>Ordre d'affichage (du fond vers l'avant).</summary>
        static class Sort
        {
            public const int Background = 0, LevelGlow = 1, Lines = 2, Targets = 3, TargetGlow = 4, Octopus = 5,
                             Bubble = 6, Ink = 7, Spot = 8, LaneNumber = 9, Floater = 10, Panel = 11, PanelText = 12,
                             Badge = 13, Banner = 14, Card = 15, CardText = 16,
                             Overlay = 17, OverlayArt = 18, OverlayText = 19;
        }

        /// <summary>
        /// Le jeu d'un joueur (index = son personnage, fixe). Il est posé devant la place <see cref="side"/>,
        /// qui change quand la table tourne : tout le repère (lignes, panneau, boutique) suit le joueur.
        /// </summary>
        class PlayerView
        {
            public PlayerSide side;            // place où il est assis en ce moment
            public int index;
            public Color color, light;
            public Transform root;
            public Vector2 ext;                // demi-étendue de l'écran dans le repère du joueur
            public float hit;                  // distance centre -> boule de ce joueur (près du bord de l'écran)
            public float end;                  // fin de la ligne : bord de l'écran
            public Texture2D bubbleTex;
            public Texture2D trailTex;         // traînée des bulles longues

            // plateau
            public readonly Transform[] target = new Transform[3];
            public readonly MeshRenderer[] ring = new MeshRenderer[3];
            public readonly MeshRenderer[] glow = new MeshRenderer[3];
            public readonly TextMesh[] laneNum = new TextMesh[3];
            public readonly float[] flash = new float[3];
            public readonly Color[] flashColor = new Color[3];   // couleur d'allumage imposée (mémoire), alpha 0 = couleur du joueur
            public Vector3 ringScale;
            public MeshRenderer ink;

            // HUD
            public TextMesh nameLabel, score, combo, coinsLine, bannerTitle, bannerSub;
            public TextMesh joinPrompt;        // « APPUYER POUR REJOINDRE » sur une place non inscrite
            public bool greyed;
            public Vector3 panelPos;
            public Transform panelRoot;
            public MeshRenderer panelBg, coinIcon;
            public MeshRenderer badge;

            // niveau 2 : cœurs au-dessus du panneau
            public Transform heartsRoot;
            public MeshRenderer[] heartIcons;
            public TextMesh heartInfo;

            // boutique / révélation
            public TextMesh shopHeader, shopSub, shopReady;
            public Transform shopRoot, revealRoot;
            public readonly MeshRenderer[] card = new MeshRenderer[3];
            public readonly TextMesh[] cardCost = new TextMesh[3];
            public readonly GameObject[] cardKey = new GameObject[3];
            public readonly MeshRenderer[] tile = new MeshRenderer[3];
            public readonly TextMesh[] tileText = new TextMesh[3];
            public readonly MeshRenderer[] tileArt = new MeshRenderer[3];   // personnage visé (icône)
            public MeshRenderer readBar, readBarBg;                          // temps de lecture avant de pouvoir choisir

            // refonte : animations des malus, défi, mémoire
            public MeshRenderer inkJet, jelly, bolt, wave, streams;
            public Texture2D ringTex, ringFillTex;
            public Vector3 inkBase, inkScale;
            public Texture2D normalBubbleTex, normalRingTex, normalRingFillTex;   // mode normal (le mode Noël les remplace)
            public Color ringTint;                                               // couleur du contour des cibles

            public bool SideSeat => side == PlayerSide.Left || side == PlayerSide.Right;
            /// <summary>Distance du centre où commence la rangée de cartes (les côtés ont plus de place).</summary>
            public float CardNear => SideSeat ? 4.0f : 2.6f;
        }

        readonly PlayerView[] views = new PlayerView[4];
        MeshRenderer octoArt, levelGlow, bgQuad;
        readonly Texture2D[] octoTex = new Texture2D[5];      // pieuvre de chaque niveau (maquette Figma)
        readonly Texture2D[] levelBg = new Texture2D[5];      // fond de chaque niveau (maquette Figma)
        Texture2D sardineTex;
        float octoAngle, octoTargetAngle;
        [Tooltip("Vitesse (°/s) à laquelle la pieuvre se tourne vers le joueur qui vient de rater.")]
        public float octopusTurnSpeed = 35f;

        const float PanelHalfW = 1.6f, PanelHalfH = 0.85f, EdgePad = 0.12f;
        const float PanelScale = 1.28f;   // coquillages plus grands, comme sur la maquette Figma
        public const float CardW = 1.75f, CardH = 1.75f * 535f / 347f; // ratio des cartes du site (347 x 535)

        // --------------------------------------------------------------- setup
        void SetupCamera()
        {
            if (cam == null) return;
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;              // 1920x1080 -> demi-hauteur
            cam.transform.position = new Vector3(0, 0, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Theme.Encre;
        }

        void BuildBoard()
        {
            float halfH = cam != null ? cam.orthographicSize : 5.4f;
            float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);

            // fond (style des cartes malus) + halo de couleur du niveau derrière la pieuvre
            for (int i = 0; i < 5; i++) levelBg[i] = Gfx.Load($"Refonte/fond-niveau-{i + 1}");
            var bg = levelBg[0] != null ? levelBg[0] : Gfx.Load(boardBackground);
            if (bg != null)
            {
                bgQuad = Gfx.Quad("Background", transform, bg, new Vector2(halfW * 2f, halfH * 2f), Sort.Background);
                bgQuad.transform.localPosition = new Vector3(0f, 0f, 2f);
            }
            levelGlow = Gfx.Quad("LevelGlow", transform, Gfx.Glow(), new Vector2(7.5f, 7.5f), Sort.LevelGlow,
                                 Theme.WithAlpha(Theme.Violet, 0.3f));
            levelGlow.transform.localPosition = new Vector3(0f, 0f, 1.5f);

            BuildOctopus();
            sardineTex = Gfx.Note(Theme.Sardine); // fausse bulle : argentée, comme un poisson

            foreach (var s in Sides) BuildPlayer(s, halfW, halfH);
            InitRefonte();
            BuildTurnCountdown();
            ApplyLevelLook();
        }

        void BuildOctopus()
        {
            // pieuvre vue du dessus (maquette Figma « Pieuvre violette vue du dessus ») : violette, orange, rouge
            // une pieuvre par niveau : violette, orange, bleue, dorée, rouge (maquette Figma « Pour Claude »)
            for (int i = 0; i < 5; i++) octoTex[i] = Gfx.Load($"Refonte/octo-{i + 1}");
            if (octoTex[0] == null) for (int i = 0; i < 3; i++) octoTex[i] = Gfx.Load($"Octopus/pieuvre-dessus-{i + 1}");
            else octopusWidth = 2.5f;
            if (!useWebsiteOctopus || octoTex[0] == null)
            {
                if (octopus == null) Debug.LogWarning("[TempOctopus] Aucune pieuvre : ni modèle 3D branché, ni illustration trouvée.");
                return;
            }
            if (octopus != null) octopus.gameObject.SetActive(false); // le modèle 3D reste dans la scène, juste masqué
            float h = octopusWidth * octoTex[0].height / (float)octoTex[0].width;
            octoArt = Gfx.Quad("Octopus", transform, octoTex[0], new Vector2(octopusWidth, h), Sort.Octopus);
            octoArt.transform.localPosition = new Vector3(0f, 0f, -0.1f);
            BuildOctopusRing();
        }

        /// <summary>Double cercle autour de la pieuvre (maquette) : les lignes partent juste après.</summary>
        void BuildOctopusRing()
        {
            float outer = spawnDist - 0.06f;
            var inner = Gfx.Quad("OctopusRingInner", transform, Gfx.Ring(Theme.WithAlpha(Theme.Lila, 0.75f), 4f, 0.1f, 256),
                                 Vector2.one * (outer - 0.14f) * 2f, Sort.Lines);
            inner.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            var ring = Gfx.Quad("OctopusRingOuter", transform, Gfx.Ring(Theme.WithAlpha(Theme.Lila, 0.45f), 2.5f, 0f, 256),
                                Vector2.one * outer * 2f, Sort.Lines);
            ring.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        }

        void BuildPlayer(PlayerSide s, float halfW, float halfH)
        {
            var v = new PlayerView { side = s, index = (int)s };
            v.color = Theme.PlayerColor(s);
            v.light = Color.Lerp(v.color, Color.white, 0.3f);
            v.ext = ExtFor(s);
            // même distance pour les 4 joueurs : la zone de jeu reste un carré, personne n'est avantagé
            v.hit = hitDist;
            v.end = hitDist + overshoot;   // fin de la ligne = bord du carré (la bulle continue jusque-là)
            v.root = new GameObject($"Player_{s}").transform;
            v.root.SetParent(transform, false);
            v.root.localRotation = Quaternion.Euler(0f, 0f, Playfield.ZRotation(s));
            // bulles et cibles de la maquette : chaque joueur a sa forme de bulle, la cible en est le contour
            v.bubbleTex = Gfx.Load("Refonte/bulle-" + Playfield.BubbleKey(s)) ?? Gfx.Note(v.color);
            v.ringTex = Gfx.Load("Refonte/cible-" + Playfield.BubbleKey(s));
            v.ringFillTex = Gfx.Load("Refonte/cible-plein-" + Playfield.BubbleKey(s));
            v.trailTex = Gfx.RoundedRect(64, 256, 30f, Theme.WithAlpha(v.color, 0.45f), Theme.WithAlpha(v.light, 0.95f), 4f);
            views[v.index] = v;

            BuildLanes(v);
            BuildPanel(v);
            BuildHearts(v);
            BuildEffects(v);
            BuildBannerAndTimer(v);
            BuildShopView(v);
            BuildJoinPrompt(v);
        }

        // --------------------------------------------------------------- mise en page selon la place
        static readonly Vector3 BadgeOffset = new(-PanelHalfW * PanelScale - 0.55f, 0f, 0f);

        /// <summary>Demi-étendue de l'écran vue depuis une place (les côtés voient l'écran « en hauteur »).</summary>
        Vector2 ExtFor(PlayerSide s)
        {
            float halfH = cam != null ? cam.orthographicSize : 5.4f;
            float halfW = halfH * (cam != null ? cam.aspect : 16f / 9f);
            return s == PlayerSide.Left || s == PlayerSide.Right ? new Vector2(halfH, halfW) : new Vector2(halfW, halfH);
        }

        /// <summary>Panneau de score dans le coin à droite du joueur.</summary>
        static Vector3 PanelPosFor(Vector2 ext) => new(ext.x - PanelHalfW * PanelScale - EdgePad, -(ext.y - PanelHalfH * PanelScale - EdgePad), -0.5f);

        /// <summary>Replace le panneau, la carte malus et la boutique pour la place actuelle du joueur (après une rotation).</summary>
        void LayoutSeat(PlayerView v)
        {
            v.ext = ExtFor(v.side);
            v.panelPos = PanelPosFor(v.ext);
            v.panelRoot.localPosition = v.panelPos;
            v.badge.transform.localPosition = v.panelPos + BadgeOffset;
            LayoutShop(v);
        }

        // --------------------------------------------------------------- place non inscrite
        const string JoinPromptText = "APPUYER POUR REJOINDRE";

        /// <summary>Message sous les boules, côté joueur (loin des titres de la boutique et des bannières).</summary>
        void BuildJoinPrompt(PlayerView v)
        {
            v.joinPrompt = Gfx.Label("JoinPrompt", v.root, new Vector3(0f, -(hitDist + 0.65f), -0.7f), Theme.Title, 0.26f, Theme.Blanc, Sort.Banner);
            v.joinPrompt.text = JoinPromptText;
            v.joinPrompt.gameObject.SetActive(false);
        }

        static readonly int GreyId = Shader.PropertyToID("_Grey");
        static readonly Color GreyText = new(0.55f, 0.55f, 0.6f, 0.8f);

        /// <summary>
        /// Place non inscrite : lignes, boules, panneau et personnage en gris, avec « APPUYER POUR REJOINDRE ».
        /// Le gris passe par un MaterialPropertyBlock : il ne touche ni les teintes réglées par le jeu, ni les matériaux partagés.
        /// </summary>
        void SetSeatGreyed(int player, bool greyed)
        {
            var v = views[player];
            v.greyed = greyed;
            var block = new MaterialPropertyBlock();
            foreach (var r in v.root.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.GetPropertyBlock(block);
                block.SetFloat(GreyId, greyed ? 1f : 0f);
                r.SetPropertyBlock(block);
            }
            v.nameLabel.color = greyed ? GreyText : Theme.Blanc;
            v.score.color = greyed ? GreyText : Theme.Blanc;
            v.combo.color = greyed ? GreyText : Theme.Blanc;
            v.coinsLine.color = greyed ? GreyText : Theme.Blanc;
            v.joinPrompt.text = JoinPromptText;
            v.joinPrompt.gameObject.SetActive(greyed);
        }

        /// <summary>Message d'une place inscrite qui attend son tour (« TU JOUES AU PROCHAIN NIVEAU »), ou rien.</summary>
        void SetJoinMessage(int player, string text)
        {
            var v = views[player];
            v.joinPrompt.text = text ?? "";
            v.joinPrompt.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        /// <summary>Le message des places libres pulse doucement pour attirer l'œil.</summary>
        void UpdateJoinPrompts()
        {
            float a = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.time * 3f));
            foreach (var v in views)
                if (v?.joinPrompt != null && v.joinPrompt.gameObject.activeSelf)
                    v.joinPrompt.color = v.greyed ? Theme.WithAlpha(Theme.Blanc, a) : Theme.Or;
        }

        /// <summary>Position locale (repère du joueur) d'une ligne à une distance du centre. Ligne 0 = à sa gauche.</summary>
        Vector3 LaneLocal(int lane, float dist, float z = 0f) => new((lane - 1) * laneSpacing, -dist, z);
        Vector3 LaneWorld(PlayerView v, int lane, float dist, float z = 0f) => v.root.TransformPoint(LaneLocal(lane, dist, z));

        void BuildLanes(PlayerView v)
        {
            // style maquette : lignes très fines et discrètes qui s'estompent aux deux bouts, cibles = simples cercles
            bool shaped = v.ringTex != null;
            Texture ringTex = shaped ? v.ringTex : Gfx.Ring(v.color, 5f, 0.015f);
            var lineCol = Theme.WithAlpha(v.color, 0.85f);   // maquette Figma : 3 lignes de la couleur du joueur
            float lineStart = spawnDist + 0.2f;            // petit espace après le cercle de la pieuvre
            float lineLen = v.end - lineStart;
            for (int lane = 0; lane < 3; lane++)
            {
                var line = Gfx.Quad($"Guide_{lane}", v.root, Gfx.FadeLine(), new Vector2(0.06f, lineLen), Sort.Lines, lineCol);
                line.transform.localPosition = LaneLocal(lane, lineStart + lineLen * 0.5f, 0.1f);

                // boule fixe (cible) + halo d'allumage
                var ring = Gfx.Quad($"Target_{lane}", v.root, ringTex, Vector2.one * bubbleSize * (shaped ? 1.18f : 1.12f), Sort.Targets,
                                    shaped ? v.light : (Color?)null);
                ring.transform.localPosition = LaneLocal(lane, v.hit, 0f);
                v.ring[lane] = ring;
                v.target[lane] = ring.transform;
                v.ringScale = ring.transform.localScale;
                // allumage : le contour se remplit de la couleur du joueur (+ halo doux)
                var glow = shaped
                    ? Gfx.Quad($"TargetGlow_{lane}", v.root, v.ringFillTex, Vector2.one * bubbleSize * 1.18f, Sort.TargetGlow, Theme.WithAlpha(v.light, 0f))
                    : Gfx.Quad($"TargetGlow_{lane}", v.root, Gfx.Glow(), Vector2.one * 1.9f, Sort.TargetGlow, Theme.WithAlpha(v.light, 0f));
                ring.transform.localRotation = Quaternion.identity;
                glow.transform.localPosition = LaneLocal(lane, v.hit, -0.05f);
                v.glow[lane] = glow;

                // numéro du bouton : caché, affiché seulement quand la méduse électrique échange deux touches
                var num = Gfx.Label($"Num_{lane}", v.root, LaneLocal(lane, v.hit, -0.3f), Theme.Bold, 0.3f, v.light, Sort.LaneNumber);
                num.text = (lane + 1).ToString();
                num.gameObject.SetActive(false);
                v.laneNum[lane] = num;
            }
        }

        /// <summary>
        /// Panneau de score dans le coin à la droite du joueur (maquette Figma) :
        /// nom du personnage / score / COMBO, le personnage à droite, plus les pièces pour la boutique.
        /// </summary>
        void BuildPanel(PlayerView v)
        {
            v.panelPos = PanelPosFor(v.ext);
            var root = new GameObject("Panel").transform;
            root.SetParent(v.root, false);
            root.localPosition = v.panelPos;
            root.localScale = Vector3.one * PanelScale;
            v.panelRoot = root;

            // coquillage coloré de la maquette Figma (repli : l'ancien panneau sombre)
            var shell = Gfx.Load(Playfield.ShellImage(v.side));
            if (shell != null)
            {
                // tout le coquillage reste dans l'écran : il tient dans le cadre du panneau, légèrement penché
                float h = PanelHalfH * 2f + 0.25f, w = h * shell.width / shell.height;
                if (w > PanelHalfW * 2f + 0.1f) { w = PanelHalfW * 2f + 0.1f; h = w * shell.height / shell.width; }
                v.panelBg = Gfx.Quad("PanelShell", root, shell, new Vector2(w, h), Sort.Panel);
                v.panelBg.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            }
            else v.panelBg = Gfx.Quad("PanelBG", root, PanelTexture(false), new Vector2(PanelHalfW * 2f, PanelHalfH * 2f), Sort.Panel);

            // icône blanche du personnage, à droite (comme le crabe de la maquette)
            var art = Gfx.Load(Playfield.CharacterImage(v.side));
            if (art != null)
            {
                const float box = 0.95f;
                float aspect = art.width / (float)art.height;
                var size = aspect >= 1f ? new Vector2(box, box / aspect) : new Vector2(box * aspect, box);
                var portrait = Gfx.Quad("Character", root, art, size, Sort.PanelText);
                portrait.transform.localPosition = new Vector3(0.88f, 0.12f, -0.01f);
            }

            // nom, score, combo et pièces à gauche, centrés (comme la maquette)
            // colonne de textes centrée dans la partie gauche du coquillage (maquette : nom, gros score, combo | pièces)
            const float x = -0.42f;
            var title = Gfx.Label("Title", root, new Vector3(x, 0.66f, 0f), Theme.Title, 0.17f, Theme.Blanc, Sort.PanelText);
            title.text = Playfield.CharacterName(v.side);
            v.nameLabel = title;
            v.score = Gfx.Label("Score", root, new Vector3(x, 0.24f, 0f), Theme.Title, 0.5f, Theme.Blanc, Sort.PanelText);
            v.combo = Gfx.Label("Combo", root, new Vector3(x - 0.36f, -0.3f, 0f), Theme.Bold, 0.13f, Theme.Blanc, Sort.PanelText);
            v.coinsLine = Gfx.Label("Coins", root, new Vector3(x + 0.4f, -0.3f, 0f), Theme.Bold, 0.13f, Theme.Blanc, Sort.PanelText);
            // coquillage nacré = pièces (maquette Figma), devant le nombre de pièces
            var coinTex = Gfx.Load("Refonte/piece");
            if (coinTex != null)
                v.coinIcon = Gfx.Quad("CoinIcon", root, coinTex, new Vector2(0.2f, 0.2f * coinTex.height / coinTex.width), Sort.PanelText);
            RefreshPanel(v.index);
        }

        static Texture2D PanelTexture(bool winner) => winner
            ? Gfx.RoundedRect(320, 170, 22f, Theme.WithAlpha(Theme.Encre, 0.88f), Theme.Or, 5f)
            : Gfx.RoundedRect(320, 170, 22f, Theme.WithAlpha(Theme.Encre, 0.8f), Theme.WithAlpha(Theme.Lila, 0.35f), 2f);

        /// <summary>Bordure dorée autour du panneau du gagnant.</summary>
        void SetPanelWinner(int player, bool winner)
        {
            var v = views[player];
            if (v?.panelBg == null) return;
            if (v.panelBg.name == "PanelShell") v.panelBg.material.color = winner ? new Color(1f, 0.92f, 0.6f) : Color.white;   // coquillage doré
            else v.panelBg.material.mainTexture = PanelTexture(winner);
        }

        void RefreshPanel(int player)
        {
            var v = views[player];
            if (v == null || v.score == null) return;
            v.score.text = Thousands(playerScore[player]);
            // le score rétrécit quand il s'allonge, pour ne jamais passer sous l'icône du personnage
            int len = v.score.text.Length;
            v.score.characterSize = (len <= 3 ? 0.5f : len <= 5 ? 0.38f : 0.31f) / 9.6f;
            int mult = PerfectMultiplier(player);
            v.combo.text = comboCount[player] + (mult > 1 ? $" x{mult}" : "") + "\nCOMBO";
            v.coinsLine.text = coins[player] + "\nPIÈCES";
            if (v.coinIcon != null)   // le coquillage nacré se colle à gauche du nombre de pièces
            {
                var c = v.coinsLine.transform.localPosition;
                v.coinIcon.transform.localPosition = new Vector3(c.x - 0.08f - 0.045f * coins[player].ToString().Length, c.y + 0.075f, -0.01f);
            }
        }

        void BuildEffects(PlayerView v)
        {
            // Encre noire : nuage qui couvre la moitié de la piste côté pieuvre
            float near = spawnDist - 0.25f, far = spawnDist + (v.hit - spawnDist) * 0.55f;
            var splash = Gfx.Load("Refonte/encre-splash");
            v.ink = splash != null
                ? Gfx.Quad("InkCloud", v.root, splash, new Vector2(2f * (laneSpacing + 0.9f), 2f * (laneSpacing + 0.9f) * splash.height / splash.width), Sort.Ink, new Color(1, 1, 1, 0f))
                : Gfx.Quad("InkCloud", v.root, Gfx.InkCloud(), new Vector2(2f * (laneSpacing + 0.75f), far - near + 0.6f), Sort.Ink, new Color(1, 1, 1, 0f));
            v.ink.transform.localPosition = new Vector3(0f, -(near + far) * 0.5f, -0.4f);
            v.ink.gameObject.SetActive(false);

            // petite carte à côté du panneau quand un malus est actif (maquette Figma)
            v.badge = Gfx.Quad("MalusBadge", v.root, (Texture)null, new Vector2(0.78f, 0.78f * CardH / CardW), Sort.Badge);
            v.badge.transform.localPosition = v.panelPos + BadgeOffset;
            v.badge.gameObject.SetActive(false);
        }

        void BuildBannerAndTimer(PlayerView v)
        {
            // textes volontairement petits : ils ne doivent pas se croiser entre les 4 côtés
            v.bannerTitle = Gfx.Label("BannerTitle", v.root, new Vector3(0f, -2.55f, -0.6f), Theme.Title, 0.34f, Theme.Blanc, Sort.Banner);
            v.bannerSub = Gfx.Label("BannerSub", v.root, new Vector3(0f, -2.95f, -0.6f), Theme.Body, 0.19f, Theme.Lila, Sort.Banner);
        }

        void ShowBanner(string title, string sub)
        {
            for (int p = 0; p < 4; p++) ShowBannerFor(p, title, sub);
        }

        void ShowBannerFor(int p, string title, string sub)
        {
            var v = views[p];
            v.bannerTitle.text = title;
            v.bannerSub.text = sub;
            v.bannerTitle.gameObject.SetActive(true);
            v.bannerSub.gameObject.SetActive(true);
        }

        void HideBanner()
        {
            foreach (var v in views) { v.bannerTitle.gameObject.SetActive(false); v.bannerSub.gameObject.SetActive(false); }
        }

        // --------------------------------------------------------------- niveaux & pieuvre
        /// <summary>Pieuvre violette (niveaux 1-2), orange (3-4), rouge (5) + halo assorti à chaque niveau.</summary>
        void ApplyLevelLook()
        {
            int li = octoTex[3] != null ? Level - 1 : Theme.OctopusArt(Level);
            if (octoArt != null && octoTex[li] != null) octoArt.material.mainTexture = octoTex[li];
            if (bgQuad != null && levelBg[Level - 1] != null) bgQuad.material.mainTexture = levelBg[Level - 1];
            ApplyModeLook();   // mode Noël : fond, pieuvre au bonnet, boules / cadeaux / sapins
            if (levelGlow != null) levelGlow.material.color = Theme.WithAlpha(Theme.LevelGlow(Level), 0.22f);
        }

        /// <summary>La pieuvre se tourne doucement vers le joueur qui vient de rater.</summary>
        void LookAt(int player) => octoTargetAngle = Playfield.ZRotation(views[player].side);

        void UpdateOctopus()
        {
            if (octoArt == null) return;
            octoAngle = Mathf.MoveTowardsAngle(octoAngle, octoTargetAngle, octopusTurnSpeed * Time.deltaTime);
            float sway = 3f * Mathf.Sin(Time.time * 0.8f); // léger balancement, comme dans l'eau
            octoArt.transform.localRotation = Quaternion.Euler(0f, 0f, octoAngle + sway);
            float breathe = (1f + 0.025f * Mathf.Sin(Time.time * 2.2f)) * OctoPuff;   // se gonfle quand elle lance un malus
            float h = octopusWidth * octoArt.material.mainTexture.height / (float)octoArt.material.mainTexture.width;
            octoArt.transform.localScale = new Vector3(octopusWidth * breathe, h * breathe, 1f);
        }

        // --------------------------------------------------------------- allumage des boules
        /// <summary>
        /// Allume la boule touchée : plein éclat appliqué IMMÉDIATEMENT (dès cette frame),
        /// puis estompé par UpdateFlashes. Rappelé à chaque coup, il relance l'éclat proprement.
        /// </summary>
        void FlashTarget(int player, int lane)
        {
            if (player < 0 || player >= 4 || lane < 0 || lane >= 3) return;
            var v = views[player];
            v.flash[lane] = flashDuration;
            ApplyFlashVisual(v, lane, 1f); // éclat instantané, sans attendre la frame suivante
        }

        void UpdateFlashes()
        {
            if (flashDuration <= 0f) return;
            foreach (var v in views)
            {
                if (v == null) continue;
                for (int l = 0; l < 3; l++)
                {
                    if (v.flash[l] <= 0f) continue;
                    v.flash[l] -= Time.deltaTime;
                    if (v.flash[l] <= 0f) { v.flash[l] = 0f; ApplyFlashVisual(v, l, 0f); }
                    else ApplyFlashVisual(v, l, v.flash[l] / flashDuration);
                }
            }
        }

        /// <summary>glow = 1 -> boule pleinement allumée (halo + grossie), 0 -> état de base.</summary>
        void ApplyFlashVisual(PlayerView v, int l, float glow)
        {
            v.glow[l].material.color = Theme.WithAlpha(v.flashColor[l].a > 0f ? v.flashColor[l] : v.light, (v.ringTex != null ? 0.7f : 0.95f) * glow);
            v.target[l].localScale = Vector3.Lerp(v.ringScale, v.ringScale * 1.35f, glow);
        }

        // --------------------------------------------------------------- textes flottants
        class Floater { public TextMesh tm; public float t; public Vector3 start; public Color col; }
        readonly List<Floater> floaters = new();

        /// <summary>« PARFAIT », « BIEN », « -50 »… qui montent depuis la boule, lisibles par le joueur.</summary>
        void SpawnFloater(int player, int lane, string text, Color col)
        {
            var v = views[player];
            var tm = Gfx.Label("Floater", v.root, LaneLocal(lane, v.hit - 0.75f, -0.7f), Theme.Title, 0.18f, col, Sort.Floater);
            tm.text = text;
            floaters.Add(new Floater { tm = tm, start = tm.transform.localPosition, col = col });
        }

        void UpdateFloaters()
        {
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                f.t += Time.deltaTime;
                if (f.tm == null || f.t > 0.6f)
                {
                    if (f.tm) Destroy(f.tm.gameObject);
                    floaters.RemoveAt(i);
                    continue;
                }
                f.tm.transform.localPosition = f.start + new Vector3(0f, 0.7f * f.t, 0f);
                f.tm.color = Theme.WithAlpha(f.col, 1f - f.t / 0.6f);
            }
        }
    }
}
