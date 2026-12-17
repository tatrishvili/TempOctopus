using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Refonte visuelle (planches Figma « Propositions de Claude — à valider ») :
    ///  - intro du jeu : la pieuvre arrive en tournant, TEMPOCTOPUS et BIENVENUE ! face à chaque joueur ;
    ///  - entre les niveaux : 5 coquillages en cercle, la pieuvre saute au suivant et change de couleur,
    ///    puis une carte « règle » devant chaque joueur, qui appuie quand il est prêt ;
    ///  - projecteur : la pieuvre regarde et éclaire celui qui rate beaucoup (et celui à qui elle lance un défi) ;
    ///  - défi de la pieuvre (niveau 3) : pop-up, cœur sur sa tête, bulles dorées, cœur qui s'envole ;
    ///  - malus animés : jet + tache d'encre qui coule, méduse et éclair, sardines, vague du courant marin ;
    ///  - boutique : la pieuvre distribue les cartes (dos puis face), barre de lecture avant de pouvoir choisir ;
    ///  - la table tourne : tourbillon et flèche vers la nouvelle place ;
    ///  - mémoire (niveau 4) : chaque position a sa couleur, progression de chacun devant lui.
    /// </summary>
    public partial class GameDirector
    {
        // couleurs des 3 positions pour la mémoire : grave (bleu), milieu (or), aigu (rose)
        static readonly Color[] MemoryColors = { Theme.Hex("#5fa8ff"), Theme.Hex("#ffd36e"), Theme.Hex("#ff7aa8") };

        Transform fxRoot;                  // éléments plein écran (intro, transition, projecteur, tourbillon)
        Texture2D sardineFish, shellTex, swirlTex, cardBackTex, projTex, jellyTex, boltTex, waveTex, streamsTex, jetTex;
        int spawnKind;                     // genre de la note en cours de création (normale / motif)

        void InitRefonte()
        {
            fxRoot = new GameObject("Refonte").transform;
            fxRoot.SetParent(transform, false);
            sardineFish = Gfx.Load("Refonte/sardine");
            shellTex = Gfx.Load("Refonte/coquillage");
            swirlTex = Gfx.Load("Refonte/tourbillon");
            cardBackTex = Gfx.Load("Refonte/dos-carte");
            projTex = Gfx.Load("Refonte/projecteur");
            jellyTex = Gfx.Load("Refonte/meduse");
            boltTex = Gfx.Load("Refonte/eclair");
            waveTex = Gfx.Load("Refonte/vague");
            streamsTex = Gfx.Load("Refonte/filets");
            jetTex = Gfx.Load("Refonte/jet-encre");
            foreach (var v in views) BuildMalusFx(v);
            BuildSpotlight();
            BuildOctoHeart();
            BuildSwirl();
            BuildSfx();
            InitNoel();
        }

        void UpdateRefonte()
        {
            if (fxRoot == null) return;
            UpdateSpotlight();
            UpdateOctoHeart();
            UpdateSwirl();
            UpdateSnow();
            if (state == State.Shop) UpdateDeal();
        }

        // ================================================================ petits outils
        float ScreenHalfW => (cam != null ? cam.orthographicSize * cam.aspect : 9.6f);
        float ScreenHalfH => (cam != null ? cam.orthographicSize : 5.4f);

        MeshRenderer FullScreen(string name, Transform parent, Color c, int order)
        {
            return Gfx.Quad(name, parent, Texture2D.whiteTexture, new Vector2(ScreenHalfW * 2f + 1f, ScreenHalfH * 2f + 1f), order, c);
        }

        static float Ease(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }

        static void SetAlpha(Renderer r, float a)
        {
            if (r == null) return;
            var c = r.material.color; c.a = a; r.material.color = c;
        }

        static void SetAlpha(TextMesh t, float a)
        {
            if (t == null) return;
            var c = t.color; c.a = a; t.color = c;
        }

        /// <summary>Texte posé du côté d'une place, tourné vers elle (lisible depuis cette place).</summary>
        TextMesh SideLabel(string name, Transform parent, PlayerSide s, float dist, Font font, float size, Color col, int order)
        {
            float d = (s == PlayerSide.Left || s == PlayerSide.Right) ? dist * 1.55f : dist;
            var t = Gfx.Label(name, parent, (Vector3)(Playfield.Dir(s) * d) + Vector3.back * 0.1f, font, size, col, order);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, Playfield.ZRotation(s));
            return t;
        }

        // ================================================================ intro du jeu
        // La pieuvre bleue monte du fond de l'océan au milieu de bulles et d'ondes, puis TEMPOCTOPUS
        // et BIENVENUE ! face à chaque joueur. Un bouton passe l'intro.
        Transform introRoot;
        MeshRenderer introDim, introOcto, introGlow;
        readonly List<MeshRenderer> introRipples = new(), introBubbles = new();
        readonly List<Vector3> introBubbleStart = new();
        readonly List<TextMesh> introTitles = new(), introSubs = new();
        bool introSkipped;
        static readonly Color IntroBlue = Theme.Hex("#4aa8ff");

        void StartGameIntro()
        {
            if (fxRoot == null) return;
            introRoot = new GameObject("Intro").transform;
            introRoot.SetParent(fxRoot, false);
            introRoot.localPosition = new Vector3(0f, 0f, -3f);
            introDim = FullScreen("Dim", introRoot, Theme.WithAlpha(Theme.Hex("#040a1f"), 0.94f), Sort.Overlay);
            introGlow = Gfx.Quad("Glow", introRoot, Gfx.Glow(), Vector2.one * 7f, Sort.Overlay, Theme.WithAlpha(IntroBlue, 0f));
            var ring = Gfx.Ring(Color.white, 3f, 0f, 256);
            introRipples.Clear();
            for (int i = 0; i < 3; i++)
                introRipples.Add(Gfx.Quad($"Ripple_{i}", introRoot, ring, Vector2.one, Sort.OverlayArt, Theme.WithAlpha(IntroBlue, 0f)));
            var bub = Gfx.Ring(Color.white, 6f, 0.12f, 64);
            introBubbles.Clear(); introBubbleStart.Clear();
            var rng = new System.Random(7);
            for (int i = 0; i < 22; i++)
            {
                introBubbles.Add(Gfx.Quad($"Bubble_{i}", introRoot, bub, Vector2.one * (0.12f + 0.22f * (float)rng.NextDouble()), Sort.OverlayArt, Theme.WithAlpha(Color.white, 0f)));
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                introBubbleStart.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), (float)rng.NextDouble()));
            }
            var tex = octoTex[2] != null ? octoTex[2] : octoTex[0];   // la pieuvre bleue
            if (tex != null) introOcto = Gfx.Quad("Octo", introRoot, tex, Vector2.one * 2.6f, Sort.OverlayArt + 1);
            introTitles.Clear(); introSubs.Clear();
            foreach (var s in Sides)
            {
                var t = SideLabel($"Title_{s}", introRoot, s, 2.75f, Theme.Title, 0.62f, Theme.WithAlpha(Theme.Blanc, 0f), Sort.OverlayText);
                t.text = "TempOctopus";
                introTitles.Add(t);
            }
            introSkipped = false;
        }

        /// <summary>Anime l'intro ; true quand elle est finie (≈ 4 s, ou un bouton pour passer).</summary>
        bool TickGameIntro()
        {
            if (introRoot == null) return stateTimer > 0.8f;
            float t = stateTimer;
            if (t > 0.6f && !introSkipped)
                for (int p = 0; p < 4 && !introSkipped; p++)
                    for (int b = 0; b < 3; b++)
                        if (activeInput.GetLaneDown(p, b)) { introSkipped = true; break; }

            float outK = Mathf.Clamp01((t - 3.6f) / 0.5f);   // fondu de sortie
            float k = EaseOut(t / 1.4f);
            if (introOcto != null)
            {
                // elle monte du fond : petite et floue -> taille normale, avec un léger rebond
                float bounce = t > 1.4f ? 0.05f * Mathf.Sin((t - 1.4f) * 6f) * Mathf.Exp(-(t - 1.4f) * 3f) : 0f;
                float sc = Mathf.Lerp(0.3f, 1f, k) + bounce;
                introOcto.transform.localScale = new Vector3(2.6f * sc, 2.6f * sc, 1f);
                introOcto.transform.localRotation = Quaternion.Euler(0f, 0f, -180f * (1f - k) + 3f * Mathf.Sin(t * 1.8f));
                SetAlpha(introOcto, Mathf.Clamp01(t / 0.5f) * (1f - outK));
            }
            SetAlpha(introGlow, 0.55f * Mathf.Clamp01(t / 0.8f) * (1f - outK));
            for (int i = 0; i < introRipples.Count; i++)
            {
                float rt = (t - 0.9f - i * 0.45f) % 1.6f;
                if (t < 0.9f + i * 0.45f) rt = -1f;
                var r = introRipples[i];
                float rk = Mathf.Clamp01(rt / 1.6f);
                r.transform.localScale = Vector3.one * Mathf.Lerp(2.4f, 8.5f, rk);
                SetAlpha(r, rt < 0f ? 0f : 0.45f * (1f - rk) * (1f - outK));
            }
            for (int i = 0; i < introBubbles.Count; i++)
            {
                var st = introBubbleStart[i];
                float bt = (t * 0.35f + st.z) % 1f;
                float dist = Mathf.Lerp(0.8f, 6.5f, bt);
                introBubbles[i].transform.localPosition = new Vector3(st.x * dist * 1.5f, st.y * dist, 0f);
                SetAlpha(introBubbles[i], 0.5f * Mathf.Sin(Mathf.PI * bt) * Mathf.Clamp01(t / 0.6f) * (1f - outK));
            }
            float ta = Mathf.Clamp01((t - 1.1f) / 0.5f) * (1f - outK);
            float ua = Mathf.Clamp01((t - 1.9f) / 0.5f) * (1f - outK);
            foreach (var tm in introTitles) tm.color = Theme.WithAlpha(Theme.Blanc, ta);
            foreach (var tm in introSubs) tm.color = Theme.WithAlpha(IntroBlue, ua);
            SetAlpha(introDim, 0.94f * (1f - outK));

            bool done = introSkipped || t > 4.1f;
            if (!done) return false;
            Destroy(introRoot.gameObject);
            introRoot = null;
            introTitles.Clear(); introSubs.Clear(); introRipples.Clear(); introBubbles.Clear(); introBubbleStart.Clear();
            return true;
        }

        // ================================================================ entre deux niveaux
        // 1. Une tache d'encre part de la pieuvre et recouvre tout l'écran (comme la vidéo d'inspiration).
        // 2. À partir du niveau 3 : jeu de mémoire bonus « écoute la pieuvre et répète » (4 notes, motif tiré
        //    au hasard à chaque fois), avec une note de musique par position : grave / médium / aigu.
        // 3. Page des règles : une carte devant chaque joueur ; le niveau ne commence que quand TOUS ont appuyé.
        // 4. L'encre se rétracte vers la pieuvre et dévoile le décor du nouveau niveau.
        Transform transRoot;
        MeshRenderer transInk, transInkFull, transOcto, transGlow;
        readonly MeshRenderer[] inkBlobs = new MeshRenderer[3];
        readonly List<TextMesh> transTitles = new();
        readonly Transform[] ruleCards = new Transform[4];
        readonly MeshRenderer[] rulePill = new MeshRenderer[4];
        readonly TextMesh[] ruleReady = new TextMesh[4];
        readonly MeshRenderer[] readyIcons = new MeshRenderer[4];
        readonly bool[] ruleIsReady = new bool[4];
        readonly float[] readyAt = new float[4];
        static readonly Color InkPage = Theme.Hex("#130c24");

        enum TransPhase { InkIn, MemListen, MemPlay, MemResult, Rules, Go, InkOut }
        TransPhase tPhase;
        float tPhaseAt;            // stateTimer au début de la phase
        const float InkInTime = 0.7f, InkOutTime = 0.75f;

        static string LevelTitle(int level) => level switch
        {
            1 => "Découverte",
            2 => "Bulles longues",
            3 => "Les cœurs",
            4 => "Bulles fantômes",
            5 => "La colère de la pieuvre",
            _ => ""
        };

        static string NoelTitle(int level) => level switch
        {
            2 => "Pluie de cadeaux",
            3 => "Les cœurs du sapin",
            _ => "Joyeux Noël",
        };

        static string LevelPageRule(int level) => level == 1
            ? "LES BULLES PARTENT DE LA PIEUVRE :\nAPPUIE QUAND ELLE ARRIVE DANS TON CONTOUR"
            : LevelRule(level) ?? "";

        /// <summary>Jeu de mémoire bonus avant les niveaux 3, 4 et 5.</summary>
        // une seule fois par partie, avant le niveau 4 (après chaque niveau, c'était trop)
        bool HasMemoryBonus => Level == 4;

        void SetPhase(TransPhase p) { tPhase = p; tPhaseAt = stateTimer; }
        float PhaseTime => stateTimer - tPhaseAt;

        void StartLevelTransition()
        {
            EndLevelTransition();
            if (fxRoot == null) return;
            if (Level == 1)
            {
                // niveau 1 : aucune consigne, on joue tout de suite (juste l'annonce du mode choisi au vote)
                ApplyLevelLook();
                if (modeAnnounce != null)
                    for (int p = 0; p < 4; p++) if (inGame[p]) ShowBannerFor(p, modeAnnounce, modeAnnounceSub);
                return;
            }
            transRoot = new GameObject("LevelPage").transform;
            transRoot.SetParent(fxRoot, false);
            transRoot.localPosition = new Vector3(0f, 0f, -3f);

            // encre : 3 taches qui grossissent depuis la pieuvre + un fond plein qui finit de couvrir les coins
            var splash = Gfx.Load("Refonte/encre-splash");
            for (int i = 0; i < 3; i++)
            {
                if (splash == null) break;
                inkBlobs[i] = Gfx.Quad($"Ink_{i}", transRoot, splash, Vector2.one, Sort.Overlay, InkPage);
                inkBlobs[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 120f + 15f);
                inkBlobs[i].transform.localPosition = new Vector3((i - 1) * 0.6f, (i == 1 ? 0.4f : -0.3f), 0f);
            }
            transInkFull = FullScreen("InkFull", transRoot, Theme.WithAlpha(InkPage, 0f), Sort.Overlay);

            var lc = Theme.LevelGlow(Level);
            transGlow = Gfx.Quad("Glow", transRoot, Gfx.Glow(), Vector2.one * 6.5f, Sort.Overlay, Theme.WithAlpha(lc, 0f));
            var tex = christmas && octoTex[2] != null ? octoTex[2] : octoTex[3] != null ? octoTex[Level - 1] : octoTex[0];
            if (tex != null) transOcto = Gfx.Quad("Octo", transRoot, tex, Vector2.one * 2.2f, Sort.OverlayArt + 1, new Color(1, 1, 1, 0f));
            if (christmas && transOcto != null && hatTex != null)
            {
                var hat = Gfx.Quad("Hat", transOcto.transform, hatTex, new Vector2(0.46f, 0.46f * hatTex.height / hatTex.width), Sort.OverlayArt + 2);
                hat.transform.localPosition = new Vector3(0.03f, 0.05f, -0.01f);
            }
            transTitles.Clear();
            foreach (var s in Sides)
            {
                var t = SideLabel($"Level_{s}", transRoot, s, 1.75f, Theme.Title, 0.3f, Theme.WithAlpha(Theme.Blanc, 0f), Sort.OverlayText);
                t.text = $"Niveau {Level}";
                transTitles.Add(t);
            }
            for (int p = 0; p < 4; p++) { ruleIsReady[p] = !inGame[p]; readyIcons[p] = null; }
            SetPhase(TransPhase.InkIn);
        }

        /// <summary>Anime l'entre-niveaux ; true quand le niveau peut commencer.</summary>
        bool TickLevelTransition()
        {
            if (transRoot == null) return Level == 1 ? stateTimer > (modeAnnounce != null ? 2.4f : 0.6f) : stateTimer > IntroDuration;
            float t = PhaseTime;
            float diag = Mathf.Sqrt(ScreenHalfW * ScreenHalfW + ScreenHalfH * ScreenHalfH) * 2.6f;

            // ---- encre
            if (tPhase == TransPhase.InkIn)
            {
                float k = EaseOut(t / InkInTime);
                SetInk(k * diag, Mathf.Clamp01((t - InkInTime * 0.6f) / (InkInTime * 0.4f)));
                if (t >= InkInTime)
                {
                    ApplyLevelLook();   // le décor change caché sous l'encre
                    if (HasMemoryBonus) StartMemoryBonus(); else { ShowRuleCards(); SetPhase(TransPhase.Rules); }
                }
            }
            else if (tPhase == TransPhase.InkOut)
            {
                float k = Ease(t / InkOutTime);
                SetInk((1f - k) * diag, Mathf.Clamp01(1f - k * 3f));
                SetPageAlpha(1f - Mathf.Clamp01(t / 0.25f));
                if (t >= InkOutTime) return true;
                return false;
            }
            else SetInk(diag, 1f);

            // ---- page : pieuvre + « NIVEAU N »
            if (tPhase != TransPhase.InkIn)
            {
                float a = Mathf.Clamp01((stateTimer - InkInTime) / 0.35f);
                SetPageAlpha(a);
                if (transOcto != null)
                {
                    float sc = Mathf.Lerp(0.6f, 1f, EaseOut((stateTimer - InkInTime) / 0.5f)) * (1f + 0.03f * Mathf.Sin(stateTimer * 2.2f)) * MemOctoPulse;
                    transOcto.transform.localScale = Vector3.one * 2.2f * sc;
                }
            }

            switch (tPhase)
            {
                case TransPhase.MemListen:
                case TransPhase.MemPlay:
                case TransPhase.MemResult:
                    TickMemoryBonus();
                    break;
                case TransPhase.Rules:
                    TickRules(t);
                    break;
                case TransPhase.Go:
                    if (t > 0.8f) { EndRuleCards(); SetPhase(TransPhase.InkOut); }
                    break;
            }
            return false;
        }

        void SetInk(float size, float full)
        {
            for (int i = 0; i < inkBlobs.Length; i++)
                if (inkBlobs[i] != null) inkBlobs[i].transform.localScale = Vector3.one * Mathf.Max(0.001f, size * (0.8f + 0.1f * i));
            SetAlpha(transInkFull, full);
        }

        void SetPageAlpha(float a)
        {
            SetAlpha(transGlow, 0.45f * a);
            SetAlpha(transOcto, a);
            foreach (var tm in transTitles) tm.color = Theme.WithAlpha(Theme.Blanc, a);
        }

        // ---------------------------------------------------------------- page des règles
        void TickRules(float t)
        {
            for (int p = 0; p < 4; p++)
            {
                if (ruleCards[p] != null)
                {
                    float ck = EaseOut(t / 0.4f);
                    ruleCards[p].localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, ck);
                    foreach (var r in ruleCards[p].GetComponentsInChildren<MeshRenderer>())
                        if (r.GetComponent<TextMesh>() == null && r != rulePill[p]) SetAlpha(r, ck);
                    foreach (var tm in ruleCards[p].GetComponentsInChildren<TextMesh>()) SetAlpha(tm, ck);
                    if (rulePill[p] != null) SetAlpha(rulePill[p], (ruleIsReady[p] ? 1f : 0.16f + 0.08f * Mathf.Sin(stateTimer * 4f)) * ck);
                }
                if (readyIcons[p] != null)
                    readyIcons[p].material.color = ruleIsReady[p] ? Theme.PlayerColor(Sides[p]) : new Color(1f, 1f, 1f, 0.25f);
                if (ruleIsReady[p] || t < 0.8f) continue;
                for (int b = 0; b < 3; b++)
                    if (activeInput.GetLaneDown(p, b)) { MarkReady(p, b); break; }
            }
            bool all = true;
            for (int p = 0; p < 4; p++) if (!ruleIsReady[p]) all = false;
            if (all)
            {
                foreach (var tm in transTitles) tm.text = "C'est parti !";
                PlaySfx(perfectClip, 0.6f);
                SetPhase(TransPhase.Go);
            }
        }

        void MarkReady(int p, int b)
        {
            ruleIsReady[p] = true;
            readyAt[p] = Time.time;
            PlaySfx(noteClips[b], 0.5f);
            if (ruleReady[p] != null) { ruleReady[p].text = "Prêt !"; ruleReady[p].color = Theme.Encre; }
            if (rulePill[p] != null) rulePill[p].material.color = Theme.PlayerColor(Sides[p]);
        }

        void ShowRuleCards()
        {
            const float W = 5.6f, H = 2.3f;
            var card = Gfx.RoundedRect(560, 230, 40f, Theme.WithAlpha(Theme.Hex("#1c1438"), 0.96f), Theme.WithAlpha(Color.white, 0.22f), 2f);
            var pill = Gfx.RoundedRect(360, 56, 28f, Color.white, Color.white, 0f);
            for (int p = 0; p < 4; p++)
            {
                if (!inGame[p]) continue;
                var v = views[p];
                var pc = Theme.PlayerColor(Sides[p]);
                var root = new GameObject($"RuleCard_{p}").transform;
                root.SetParent(v.root, false);
                // juste sous son « Niveau N » (vu depuis sa place), pas collée au bord de l'écran
                float titleDist = v.SideSeat ? 1.75f * 1.55f : 1.75f;
                root.localPosition = new Vector3(0f, -(titleDist + 0.4f + H * 0.5f), -3.2f);
                root.localScale = Vector3.one * 0.85f;
                Gfx.Quad("Bg", root, card, new Vector2(W, H), Sort.Overlay + 1, new Color(1f, 1f, 1f, 0f));
                var accent = Gfx.Quad("Accent", root, Gfx.RoundedRect(200, 12, 6f, Color.white, Color.white, 0f), new Vector2(1.4f, 0.07f), Sort.OverlayArt, Theme.WithAlpha(pc, 0f));
                accent.transform.localPosition = new Vector3(0f, H * 0.5f - 0.02f, -0.01f);
                var title = Gfx.Label("Title", root, new Vector3(0f, 0.6f, -0.01f), Theme.Title, 0.34f, Theme.WithAlpha(Theme.Blanc, 0f), Sort.OverlayText);
                title.text = christmas ? NoelTitle(Level) : LevelTitle(Level);
                var body = Gfx.Label("Rule", root, new Vector3(0f, 0.02f, -0.01f), Theme.Body, 0.23f, Theme.WithAlpha(Theme.Blanc, 0f), Sort.OverlayText);
                body.text = LevelPageRule(Level);
                var pl = Gfx.Quad("Pill", root, pill, new Vector2(3.6f, 0.46f), Sort.OverlayArt, Theme.WithAlpha(Color.white, 0f));
                pl.transform.localPosition = new Vector3(0f, -0.72f, -0.01f);
                rulePill[p] = pl;
                ruleReady[p] = Gfx.Label("Ready", root, new Vector3(0f, -0.72f, -0.02f), Theme.Bold, 0.2f, Theme.WithAlpha(Theme.Blanc, 0f), Sort.OverlayText);
                ruleReady[p].text = "J'ai lu : appuie sur un bouton";
                ruleCards[p] = root;

                // icône du joueur autour de la pieuvre : grise tant qu'il n'a pas appuyé
                var art = Gfx.Load(Playfield.CharacterImage(Sides[p]));
                if (art != null)
                {
                    float asp = art.width / (float)art.height;
                    var ic = Gfx.Quad($"Ready_{p}", transRoot, art, asp >= 1f ? new Vector2(0.5f, 0.5f / asp) : new Vector2(0.5f * asp, 0.5f), Sort.OverlayText);
                    var d = Playfield.Dir(v.side);
                    ic.transform.localPosition = new Vector3(d.x * 1.45f + d.y * 0.9f, d.y * 1.45f - d.x * 0.9f, -0.05f);
                    ic.transform.localRotation = Quaternion.Euler(0f, 0f, Playfield.ZRotation(v.side));
                    ic.material.color = new Color(1f, 1f, 1f, 0.25f);
                    readyIcons[p] = ic;
                }
            }
        }

        void EndRuleCards()
        {
            for (int p = 0; p < 4; p++)
            {
                if (ruleCards[p] != null) Destroy(ruleCards[p].gameObject);
                if (readyIcons[p] != null) Destroy(readyIcons[p].gameObject);
                ruleCards[p] = null; ruleReady[p] = null; rulePill[p] = null; readyIcons[p] = null;
            }
        }

        void EndLevelTransition()
        {
            EndRuleCards();
            EndMemoryBonus();
            if (transRoot != null) Destroy(transRoot.gameObject);
            transRoot = null;
            transTitles.Clear();
        }

        // ---------------------------------------------------------------- jeu de mémoire bonus
        // La pieuvre joue un motif de 4 notes (une couleur + un son par bouton) ; chacun le rejoue avec ses
        // 3 boutons, à son rythme. Motif parfait : +150 points ; sinon +30 par note juste avant l'erreur.
        const int MemNotes = 4;
        const float MemNoteGap = 0.75f, MemPlayMax = 9f;
        const int MemPerfectBonus = 150, MemNoteBonus = 30;
        readonly int[] memMotif = new int[MemNotes];
        readonly int[] memProgress = new int[4];
        readonly bool[] memFailed = new bool[4];
        readonly Transform[] memPads = new Transform[4];
        readonly MeshRenderer[,] memPadFill = new MeshRenderer[4, 3];
        readonly float[,] memPadFlash = new float[4, 3];
        readonly MeshRenderer[,] memDotR = new MeshRenderer[4, MemNotes];
        readonly TextMesh[] memMsg = new TextMesh[4];
        int memShown;              // notes déjà jouées par la pieuvre
        float memOctoBeat = -10f;
        float MemOctoPulse => 1f + 0.12f * Mathf.Max(0f, 1f - (Time.time - memOctoBeat) / 0.3f);

        void StartMemoryBonus()
        {
            // motif tiré au hasard (jamais 3 fois la même note de suite) : différent à chaque passage et à chaque partie
            var rng = new System.Random(gameSeed + 313 * round + (int)(Time.realtimeSinceStartup * 10f));
            for (int i = 0; i < MemNotes; i++)
            {
                int n;
                do n = rng.Next(3); while (i >= 2 && n == memMotif[i - 1] && n == memMotif[i - 2]);
                memMotif[i] = n;
            }
            memShown = 0;
            var pad = Gfx.Disc(Color.white, 128);
            var ring = Gfx.Ring(Color.white, 6f, 0f, 128);
            var dot = Gfx.Disc(Color.white, 32);
            for (int p = 0; p < 4; p++)
            {
                memProgress[p] = 0;
                memFailed[p] = !inGame[p];
                if (!inGame[p]) continue;
                var v = views[p];
                var root = new GameObject($"MemoryPads_{p}").transform;
                root.SetParent(v.root, false);
                root.localPosition = new Vector3(0f, -(v.ext.y - 1.6f), -3.3f);
                for (int l = 0; l < 3; l++)
                {
                    var x = (l - 1) * 1.15f;
                    var fill = Gfx.Quad($"PadFill_{l}", root, pad, Vector2.one * 0.95f, Sort.OverlayArt, Theme.WithAlpha(MemoryColors[l], 0.12f));
                    fill.transform.localPosition = new Vector3(x, 0f, 0f);
                    memPadFill[p, l] = fill;
                    var rg = Gfx.Quad($"PadRing_{l}", root, ring, Vector2.one * 0.95f, Sort.OverlayArt, MemoryColors[l]);
                    rg.transform.localPosition = new Vector3(x, 0f, -0.01f);
                    var num = Gfx.Label($"PadNum_{l}", root, new Vector3(x, 0f, -0.02f), Theme.Title, 0.32f, Theme.Blanc, Sort.OverlayText);
                    num.text = (l + 1).ToString();
                    memPadFlash[p, l] = -10f;
                }
                for (int i = 0; i < MemNotes; i++)
                {
                    var d = Gfx.Quad($"Dot_{i}", root, dot, Vector2.one * 0.17f, Sort.OverlayText, Theme.WithAlpha(Color.white, 0.25f));
                    d.transform.localPosition = new Vector3((i - (MemNotes - 1) * 0.5f) * 0.32f, -0.8f, -0.01f);
                    memDotR[p, i] = d;
                }
                memMsg[p] = Gfx.Label("Msg", root, new Vector3(0f, 1.05f, -0.02f), Theme.Title, 0.3f, Theme.Blanc, Sort.OverlayText);
                memMsg[p].text = "Écoute la pieuvre...";
                memPads[p] = root;
            }
            foreach (var tm in transTitles) tm.text = "Bonus mémoire";
            SetPhase(TransPhase.MemListen);
        }

        void FlashPad(int p, int l)
        {
            memPadFlash[p, l] = Time.time;
        }

        void TickMemoryBonus()
        {
            float t = PhaseTime;
            if (tPhase == TransPhase.MemListen)
            {
                // la pieuvre joue le motif : chaque note allume le même bouton chez tout le monde
                int due = Mathf.FloorToInt((t - 1.0f) / MemNoteGap) + 1;
                while (memShown < MemNotes && memShown < due)
                {
                    int n = memMotif[memShown];
                    PlaySfx(noteClips[n], 0.8f);
                    memOctoBeat = Time.time;
                    for (int p = 0; p < 4; p++)
                    {
                        if (memPads[p] == null) continue;
                        FlashPad(p, n);
                        memDotR[p, memShown].material.color = Color.white;
                    }
                    memShown++;
                }
                if (memShown >= MemNotes && t > 1.0f + MemNotes * MemNoteGap + 0.4f)
                {
                    for (int p = 0; p < 4; p++)
                    {
                        if (memPads[p] == null) continue;
                        memMsg[p].text = "À toi ! Rejoue le motif";
                        memMsg[p].color = Theme.Or;
                        for (int i = 0; i < MemNotes; i++) memDotR[p, i].material.color = Theme.WithAlpha(Color.white, 0.25f);
                    }
                    PlaySfx(goClip, 0.5f);
                    SetPhase(TransPhase.MemPlay);
                }
            }
            else if (tPhase == TransPhase.MemPlay)
            {
                bool allDone = true;
                for (int p = 0; p < 4; p++)
                {
                    if (memPads[p] == null || memFailed[p] || memProgress[p] >= MemNotes) continue;
                    allDone = false;
                    for (int b = 0; b < 3; b++)
                    {
                        if (!activeInput.GetLaneDown(p, b)) continue;
                        FlashPad(p, b);
                        if (b == memMotif[memProgress[p]])
                        {
                            PlaySfx(noteClips[b], 0.7f);
                            memDotR[p, memProgress[p]].material.color = Theme.Hex("#5ee08a");
                            memProgress[p]++;
                            if (memProgress[p] >= MemNotes)
                            {
                                memMsg[p].text = $"Motif parfait ! +{MemPerfectBonus}";
                                memMsg[p].color = Theme.Hex("#5ee08a");
                                PlaySfx(perfectClip, 0.6f);
                            }
                        }
                        else
                        {
                            PlaySfx(errClip, 0.6f);
                            memDotR[p, memProgress[p]].material.color = Theme.Corail;
                            memFailed[p] = true;
                            memMsg[p].text = memProgress[p] > 0 ? $"Raté ! +{memProgress[p] * MemNoteBonus}" : "Raté !";
                            memMsg[p].color = Theme.Corail;
                        }
                        break;
                    }
                }
                if (allDone || t > MemPlayMax)
                {
                    for (int p = 0; p < 4; p++)
                    {
                        if (memPads[p] == null) continue;
                        if (!memFailed[p] && memProgress[p] < MemNotes)
                        {
                            memMsg[p].text = "Trop tard !";
                            memMsg[p].color = Theme.Corail;
                        }
                        int bonus = memProgress[p] >= MemNotes ? MemPerfectBonus : memProgress[p] * MemNoteBonus;
                        if (bonus > 0) { playerScore[p] += bonus; RefreshPanel(p); }
                    }
                    SetPhase(TransPhase.MemResult);
                }
            }
            else if (tPhase == TransPhase.MemResult && t > 2.0f)
            {
                EndMemoryBonus();
                foreach (var tm in transTitles) tm.text = $"Niveau {Level}";
                ShowRuleCards();
                SetPhase(TransPhase.Rules);
            }

            // boutons qui s'allument
            for (int p = 0; p < 4; p++)
            {
                if (memPads[p] == null) continue;
                for (int l = 0; l < 3; l++)
                {
                    float f = Mathf.Max(0f, 1f - (Time.time - memPadFlash[p, l]) / 0.45f);
                    memPadFill[p, l].material.color = Theme.WithAlpha(MemoryColors[l], 0.12f + 0.88f * f);
                    memPadFill[p, l].transform.localScale = Vector3.one * 0.95f * (1f + 0.15f * f);
                }
            }
        }

        void EndMemoryBonus()
        {
            for (int p = 0; p < 4; p++)
            {
                if (memPads[p] != null) Destroy(memPads[p].gameObject);
                memPads[p] = null;
                memMsg[p] = null;
            }
        }

        // ---------------------------------------------------------------- petits sons (synthétisés)
        AudioSource sfx;
        AudioClip[] noteClips;
        AudioClip errClip, perfectClip, goClip;

        void BuildSfx()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            // grave / médium / aigu : sol, do, mi (accord joyeux, faciles à distinguer)
            noteClips = new[] { Bell("note-grave", 392f), Bell("note-medium", 523.25f), Bell("note-aigu", 659.25f) };
            errClip = Buzz();
            perfectClip = Arpeggio("parfait", new[] { 523.25f, 659.25f, 783.99f, 1046.5f });
            goClip = Arpeggio("a-toi", new[] { 659.25f, 783.99f });
        }

        void PlaySfx(AudioClip c, float vol) { if (sfx != null && c != null) sfx.PlayOneShot(c, vol); }

        const int SfxRate = 44100;

        static AudioClip Bell(string name, float hz, float dur = 0.7f)
        {
            int n = (int)(dur * SfxRate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float x = i / (float)SfxRate;
                float env = Mathf.Min(1f, x / 0.005f) * Mathf.Exp(-x * 5f);
                d[i] = env * 0.5f * (Mathf.Sin(2 * Mathf.PI * hz * x) + 0.35f * Mathf.Sin(2 * Mathf.PI * hz * 2f * x) * Mathf.Exp(-x * 8f)
                                     + 0.15f * Mathf.Sin(2 * Mathf.PI * hz * 3.01f * x) * Mathf.Exp(-x * 12f));
            }
            var c = AudioClip.Create(name, n, 1, SfxRate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Buzz()
        {
            int n = (int)(0.35f * SfxRate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float x = i / (float)SfxRate;
                float env = Mathf.Min(1f, x / 0.01f) * Mathf.Exp(-x * 7f);
                d[i] = env * 0.35f * Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 140f * x)) * 0.6f;
            }
            var c = AudioClip.Create("erreur", n, 1, SfxRate, false);
            c.SetData(d, 0);
            return c;
        }

        static AudioClip Arpeggio(string name, float[] notes)
        {
            const float gap = 0.09f, tail = 0.5f;
            int n = (int)((gap * notes.Length + tail) * SfxRate);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int s0 = (int)(k * gap * SfxRate);
                for (int i = s0; i < n; i++)
                {
                    float x = (i - s0) / (float)SfxRate;
                    d[i] += Mathf.Min(1f, x / 0.004f) * Mathf.Exp(-x * 6f) * 0.3f * Mathf.Sin(2 * Mathf.PI * notes[k] * x);
                }
            }
            var c = AudioClip.Create(name, n, 1, SfxRate, false);
            c.SetData(d, 0);
            return c;
        }

        // ================================================================ projecteur
        MeshRenderer spotDim;
        Transform spotCone;
        MeshRenderer spotConeR;
        TextMesh spotLabel;
        int spotPlayer = -1;
        float spotAt = -10f;
        readonly float[] spotLast = { -99f, -99f, -99f, -99f };
        const float SpotDuration = 1.8f;

        void BuildSpotlight()
        {
            spotDim = FullScreen("SpotDim", fxRoot, Theme.WithAlpha(Color.black, 0f), Sort.Spot);
            spotDim.transform.localPosition = new Vector3(0f, 0f, -0.45f);
            spotDim.gameObject.SetActive(false);
        }

        /// <summary>La pieuvre se tourne vers ce joueur et l'éclaire ; le reste de la table s'assombrit un peu.</summary>
        void Spotlight(int p, string message)
        {
            if (fxRoot == null || p < 0 || !inGame[p]) return;
            if (Time.time - spotLast[p] < 12f && message != null) return;   // pas toutes les 2 secondes
            spotLast[p] = Time.time;
            ClearSpotlight();
            spotPlayer = p;
            spotAt = Time.time;
            LookAt(p);
            var v = views[p];
            if (projTex != null)
            {
                float len = v.hit + 0.9f;
                spotConeR = Gfx.Quad("SpotCone", v.root, projTex, new Vector2(3.9f, len), Sort.Spot, Theme.WithAlpha(Color.white, 0f));
                spotCone = spotConeR.transform;
                spotCone.localPosition = new Vector3(0f, -len * 0.5f, -0.46f);
            }
            if (!string.IsNullOrEmpty(message))
            {
                spotLabel = Gfx.Label("SpotText", v.root, new Vector3(0f, -(v.hit - 1.15f), -0.8f), Theme.Title, 0.26f, Theme.Hex("#fff6c8"), Sort.Floater);
                spotLabel.text = message;
            }
            // pas d'assombrissement de la table : ça gênait les autres joueurs
        }

        void ClearSpotlight()
        {
            if (spotCone != null) Destroy(spotCone.gameObject);
            if (spotLabel != null) Destroy(spotLabel.gameObject);
            spotCone = null; spotConeR = null; spotLabel = null;
            spotPlayer = -1;
            if (spotDim != null) spotDim.gameObject.SetActive(false);
        }

        void UpdateSpotlight()
        {
            if (spotPlayer < 0) return;
            float t = Time.time - spotAt;
            if (t > SpotDuration || state != State.Rhythm) { ClearSpotlight(); return; }
            // la pieuvre se tourne vite vers lui
            octoAngle = Mathf.MoveTowardsAngle(octoAngle, octoTargetAngle, 360f * Time.deltaTime);
            float a = Mathf.Clamp01(t / 0.25f) * (1f - Mathf.Clamp01((t - (SpotDuration - 0.4f)) / 0.4f));
            if (spotConeR != null) SetAlpha(spotConeR, 0.18f * a);   // lumière douce, seulement sur sa piste
            if (spotLabel != null) spotLabel.color = Theme.WithAlpha(Theme.Hex("#fff6c8"), a);
        }

        // ================================================================ cœur de la pieuvre (défi, niveau 3)
        MeshRenderer octoHeart, flyHeart;
        float flyAt = -10f;
        int flyTo = -1;

        void BuildOctoHeart()
        {
            octoHeart = Gfx.Quad("OctoHeart", fxRoot, Gfx.Heart(Color.white), Vector2.one * 0.95f, Sort.LaneNumber, Theme.Hex("#ff3d6b"));
            octoHeart.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            octoHeart.gameObject.SetActive(false);
            flyHeart = Gfx.Quad("FlyingHeart", fxRoot, Gfx.Heart(Color.white), Vector2.one * 0.6f, Sort.Floater, Theme.Hex("#ff3d6b"));
            flyHeart.gameObject.SetActive(false);
        }

        void UpdateOctoHeart()
        {
            bool show = false;
            if (state == State.Rhythm && HeartsLevel)
                for (int p = 0; p < 4; p++) if (chalState[p] == ChalOffered || chalState[p] == ChalActive) show = true;
            if (octoHeart.gameObject.activeSelf != show) octoHeart.gameObject.SetActive(show);
            if (show)
            {
                float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * 3.2f)), 6f);   // boum-boum
                octoHeart.transform.localScale = Vector3.one * 0.95f * (1f + 0.18f * beat);
            }
            if (flyTo >= 0)
            {
                float age = Time.time - flyAt;
                var v = views[flyTo];
                var to = v.heartsRoot != null ? v.heartsRoot.position : v.panelRoot.position;
                const float pop = 0.6f;   // le cœur bat sur place avant de partir
                float k = (age - pop) / 0.7f;
                if (k >= 1f) { flyHeart.gameObject.SetActive(false); flyTo = -1; }
                else if (age < pop)
                {
                    float beat = 1f + 0.25f * Mathf.Abs(Mathf.Sin(age * 16f)) * (1f - age / pop);
                    flyHeart.transform.position = new Vector3(flyFrom.x, flyFrom.y, -0.7f);
                    flyHeart.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.5f, EaseOut(age / 0.2f)) * beat;
                }
                else
                {
                    var pos = Vector3.Lerp(flyFrom, to, Ease(k)) + Vector3.Cross(to - flyFrom, Vector3.forward).normalized * Mathf.Sin(Mathf.PI * k) * 1.0f;
                    flyHeart.transform.position = new Vector3(pos.x, pos.y, -0.7f);
                    flyHeart.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 0.4f, Ease(k));
                }
            }
        }

        Vector3 flyFrom;

        void HeartFlyTo(int p)
        {
            // le cœur naît tout de suite devant le joueur (sur ses cibles), grossit, puis rejoint ses cœurs
            var v = views[p];
            flyFrom = v.root.TransformPoint(new Vector3(0f, -v.hit, 0f));
            flyTo = p;
            flyAt = Time.time;
            flyHeart.gameObject.SetActive(true);
        }

        // ---- pop-up du défi et progression, devant le joueur
        readonly Transform[] chalPopup = new Transform[4];
        readonly MeshRenderer[] chalTimer = new MeshRenderer[4];
        readonly Transform[] chalProgress = new Transform[4];

        Vector3 PopupPos(PlayerView v) => v.SideSeat ? new Vector3(0f, -(v.hit + 1.75f), -0.9f) : new Vector3(-4.3f, -2.9f, -0.9f);

        /// <summary>Pop-up devant le joueur (null pour le fermer).</summary>
        void ShowChallengePopup(int p, string title, string body, string foot)
        {
            if (chalPopup[p] != null) Destroy(chalPopup[p].gameObject);
            chalPopup[p] = null;
            chalTimer[p] = null;
            if (title == null) return;
            var v = views[p];
            var root = new GameObject("ChallengePopup").transform;
            root.SetParent(v.root, false);
            root.localPosition = PopupPos(v);
            var bg = Gfx.RoundedRect(420, 190, 28f, Theme.WithAlpha(Theme.Hex("#140f35"), 0.95f), Theme.Or, 5f);
            Gfx.Quad("Bg", root, bg, new Vector2(4.2f, 1.9f), Sort.Badge);
            Gfx.Label("Title", root, new Vector3(0f, 0.55f, -0.01f), Theme.Title, 0.3f, Theme.Or, Sort.Banner).text = title;
            Gfx.Label("Body", root, new Vector3(0f, 0.05f, -0.01f), Theme.Body, 0.2f, Theme.Blanc, Sort.Banner).text = body;
            Gfx.Label("Foot", root, new Vector3(0f, -0.42f, -0.01f), Theme.Bold, 0.19f, Theme.Or, Sort.Banner).text = foot;
            var bar = Gfx.Quad("Timer", root, Gfx.RoundedRect(64, 16, 8f, Theme.Or, Theme.Or, 0f), new Vector2(3.4f, 0.12f), Sort.Banner);
            bar.transform.localPosition = new Vector3(0f, -0.72f, -0.01f);
            chalTimer[p] = bar;
            chalPopup[p] = root;
        }

        void UpdateChallengeTimer(int p, float left01)
        {
            var bar = chalTimer[p];
            if (bar == null) return;
            bar.transform.localScale = new Vector3(3.4f * Mathf.Clamp01(left01), 0.12f, 1f);
            if (chalPopup[p] != null) chalPopup[p].localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 6f));
        }

        /// <summary>5 pastilles devant le joueur : une se remplit à chaque bulle dorée attrapée.</summary>
        void ShowChallengeProgress(int p)
        {
            if (chalProgress[p] != null) Destroy(chalProgress[p].gameObject);
            var v = views[p];
            var root = new GameObject("ChallengeProgress").transform;
            root.SetParent(v.root, false);
            root.localPosition = new Vector3(0f, -(v.hit + 0.75f), -0.9f);
            var dot = Gfx.Disc(Color.white, 48);
            var ring = Gfx.Ring(Theme.Or, 8f, 0f, 64);
            for (int i = 0; i < ChalGoal; i++)
            {
                bool on = i < chalHits[p];
                var q = Gfx.Quad($"Dot_{i}", root, on ? (Texture)dot : ring, Vector2.one * 0.26f, Sort.Banner, on ? Theme.Or : Color.white);
                q.transform.localPosition = new Vector3((i - (ChalGoal - 1) * 0.5f) * 0.38f, 0f, 0f);
            }
            var lbl = Gfx.Label("Label", root, new Vector3(0f, -0.36f, 0f), Theme.Bold, 0.18f, Theme.Or, Sort.Banner);
            lbl.text = $"DÉFI {chalHits[p]} / {ChalGoal}";
            chalProgress[p] = root;
        }

        void HideChallenge(int p)
        {
            ShowChallengePopup(p, null, null, null);
            if (chalProgress[p] != null) Destroy(chalProgress[p].gameObject);
            chalProgress[p] = null;
        }

        // ---- « c'est fini pour toi » : plus de cœur au niveau 3
        readonly Transform[] lostCard = new Transform[4];

        void ShowLostCard(int p)
        {
            HideLostCard(p);
            var v = views[p];
            var root = new GameObject("LostCard").transform;
            root.SetParent(v.root, false);
            root.localPosition = new Vector3(0f, -(v.hit - 0.6f), -1.2f);
            var bg = Gfx.RoundedRect(520, 220, 36f, Theme.WithAlpha(Theme.Hex("#1c1438"), 0.96f), Theme.WithAlpha(Theme.Corail, 0.8f), 4f);
            Gfx.Quad("Bg", root, bg, new Vector2(5.0f, 2.1f), Sort.Badge);
            var heart = Gfx.Quad("Heart", root, Gfx.Heart(Color.white), Vector2.one * 0.5f, Sort.Banner, Theme.WithAlpha(Theme.Corail, 0.5f));
            heart.transform.localPosition = new Vector3(0f, 0.62f, -0.01f);
            Gfx.Label("Title", root, new Vector3(0f, 0.1f, -0.01f), Theme.Title, 0.34f, Theme.Corail, Sort.Banner).text = "C'EST FINI POUR TOI !";
            Gfx.Label("Body", root, new Vector3(0f, -0.38f, -0.01f), Theme.Body, 0.19f, Theme.Blanc, Sort.Banner).text = "PLUS DE CŒURS : TU AS PERDU CE NIVEAU";
            Gfx.Label("Foot", root, new Vector3(0f, -0.72f, -0.01f), Theme.Bold, 0.17f, Theme.WithAlpha(Theme.Blanc, 0.7f), Sort.Banner).text = "ATTENDS LES AUTRES : TU REJOUES AU NIVEAU SUIVANT";
            lostCard[p] = root;
        }

        void HideLostCard(int p)
        {
            if (lostCard[p] != null) Destroy(lostCard[p].gameObject);
            lostCard[p] = null;
        }

        // ================================================================ bulles décorées
        /// <summary>Bulle dorée (défi), fantôme (niveau 4) ou qui change de ligne (niveau 5).</summary>
        void DecorateBubble(InkBubble b, MeshRenderer mr, int p, int lane, float len)
        {
            var v = views[p];
            int hash = Mathf.Abs(Mathf.RoundToInt(b.hitTime * 1000f) * 31 + lane * 7);
            if (HeartsLevel && len <= 0f && NeedsGolden(p))
            {
                b.golden = true;
                chalMarked[p]++;
                var g = Gfx.Quad("GoldGlow", mr.transform, Gfx.Glow(), Vector2.one * 2.1f, Sort.TargetGlow, Theme.WithAlpha(Theme.Or, 0.95f));
                g.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            }
            if (Level == 4 && spawnKind == MusicTrack.KindNormal && len <= 0f && hash % 3 == 0) b.ghost = true;
            // niveau 2 : bulle à anneau ×2 (option B de la planche Figma P13), à frapper 2 fois
            if (Level == 2 && spawnKind == MusicTrack.KindNormal && len <= 0f && hash % 5 == 2)
            {
                b.doubleTap = true;
                var fx = new GameObject("DoubleTap");
                fx.transform.SetParent(mr.transform, false);
                var ring = Gfx.Quad("Ring", fx.transform, DoubleRingTex, Vector2.one * 1.55f, Sort.Bubble, Color.white);
                ring.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                var badge = Gfx.Quad("Badge", fx.transform, Gfx.Disc(Color.white, 64), Vector2.one * 0.62f, Sort.Bubble, Theme.Or);
                badge.transform.localPosition = new Vector3(0.62f, 0.62f, -0.02f);
                var x2 = Gfx.Label("X2", fx.transform, new Vector3(0.62f, 0.62f, -0.03f), Theme.Title, 0.3f, Theme.Encre, Sort.LaneNumber);
                x2.text = "×2";
                b.doubleTapFx = fx;
            }
            if (Level == 5 && spawnKind == MusicTrack.KindNormal && len <= 0f && hash % 4 == 1)
            {
                int dir = lane == 0 ? 1 : lane == 2 ? -1 : ((hash / 4) % 2 == 0 ? 1 : -1);
                b.laneShift = v.root.TransformVector(new Vector3(dir * laneSpacing, 0f, 0f));
            }
        }

        Texture2D doubleRingTex;
        Texture2D DoubleRingTex => doubleRingTex != null ? doubleRingTex : (doubleRingTex = Gfx.Ring(Color.white, 11f, 0f, 128));

        // ================================================================ mémoire (niveau 4)
        readonly Transform[] memDots = new Transform[4];
        int memDotsState = -1;

        void UpdateMemoryDots()
        {
            bool inMemory = MemoryLevel && memoryInfo != null && memoryInfo.noteCount > 0 && !memoryResolved
                            && songTime >= MemShow - 0.3f;
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                // chaque position a sa couleur pendant la mémoire (bleu grave, or milieu, rose aigu)
                for (int l = 0; l < 3; l++)
                {
                    v.flashColor[l] = inMemory ? MemoryColors[l] : default;
                    if (v.ringTex != null) v.ring[l].material.color = inMemory ? MemoryColors[l] : v.ringTint;
                }
            }
            if (!inMemory) { HideMemoryDots(); return; }

            int n = memoryInfo.noteCount;
            bool play = songTime >= MemPlay - hitWindow;
            int shown = 0;
            if (!play)
                foreach (var note in beatmap)
                    if (note.kind == MusicTrack.KindMemoryShow && note.hitTime <= songTime) shown++;
            int key = (play ? 1000 : 0) + shown + memoryHits[0] * 7 + memoryHits[1] * 11 + memoryHits[2] * 13 + memoryHits[3] * 17
                      + memoryErrors[0] * 19 + memoryErrors[1] * 23 + memoryErrors[2] * 29 + memoryErrors[3] * 31;
            if (key == memDotsState && memDots[0] != null) return;
            memDotsState = key;
            HideMemoryDots(false);
            var dot = Gfx.Disc(Color.white, 48);
            var ring = Gfx.Ring(Color.white, 8f, 0f, 64);
            for (int p = 0; p < 4; p++)
            {
                if (!Playing(p)) continue;
                var v = views[p];
                var root = new GameObject("MemoryDots").transform;
                root.SetParent(v.root, false);
                root.localPosition = new Vector3(0f, -(spawnDist + 0.55f), -0.9f);
                for (int i = 0; i < n; i++)
                {
                    Color c; bool filled;
                    if (!play) { filled = i < shown; c = Color.white; }
                    else
                    {
                        bool err = memoryErrors[p] > 0 && i == memoryHits[p];
                        filled = i < memoryHits[p] || err;
                        c = err ? Theme.Corail : Theme.Hex("#5ee08a");
                        if (!filled) c = Color.white;
                    }
                    var q = Gfx.Quad($"Dot_{i}", root, filled ? (Texture)dot : ring, Vector2.one * 0.2f, Sort.Floater, c);
                    q.transform.localPosition = new Vector3((i - (n - 1) * 0.5f) * 0.3f, 0f, 0f);
                }
                memDots[p] = root;
            }
        }

        void HideMemoryDots(bool resetState = true)
        {
            for (int p = 0; p < 4; p++)
            {
                if (memDots[p] != null) Destroy(memDots[p].gameObject);
                memDots[p] = null;
            }
            if (resetState) memDotsState = -1;
        }

        // ================================================================ malus animés
        void BuildMalusFx(PlayerView v)
        {
            if (jetTex != null)
            {
                v.inkJet = Gfx.Quad("InkJet", v.root, jetTex, new Vector2(0.9f, 1f), Sort.Ink, new Color(1, 1, 1, 0f));
                v.inkJet.gameObject.SetActive(false);
            }
            if (jellyTex != null)
            {
                v.jelly = Gfx.Quad("Jellyfish", v.root, jellyTex, new Vector2(1.0f, 1.0f * jellyTex.height / jellyTex.width), Sort.Floater);
                v.jelly.gameObject.SetActive(false);
            }
            if (boltTex != null)
            {
                v.bolt = Gfx.Quad("Bolt", v.root, boltTex, new Vector2(1f, 0.5f), Sort.LaneNumber);
                v.bolt.gameObject.SetActive(false);
            }
            if (waveTex != null)
            {
                v.wave = Gfx.Quad("Wave", v.root, waveTex, new Vector2(2f * (laneSpacing + 0.9f), 1.3f), Sort.Ink, new Color(1, 1, 1, 0f));
                v.wave.gameObject.SetActive(false);
            }
            if (streamsTex != null)
            {
                v.streams = Gfx.Quad("Streams", v.root, streamsTex, new Vector2(2f * (laneSpacing + 0.6f), 2.4f), Sort.Lines, new Color(1, 1, 1, 0f));
                v.streams.gameObject.SetActive(false);
            }
            v.inkBase = v.ink.transform.localPosition;
            v.inkScale = v.ink.transform.localScale;
        }

        /// <summary>Animation des malus d'un joueur (appelée à chaque image du rythme).</summary>
        void UpdateMalusFx(PlayerView v)
        {
            int p = v.index;

            // ---- Encre noire : la pieuvre crache un jet, SPLASH, puis l'encre coule vers le joueur et s'efface
            var ink = ActiveAt(p, MalusType.EncreNoire, songTime);
            if (ink != null)
            {
                float age = songTime - ink.start, left = ink.end - songTime, dur = ink.end - ink.start;
                if (!v.ink.gameObject.activeSelf) v.ink.gameObject.SetActive(true);
                float pop = age < 0.2f ? 0f : age < 0.45f ? Mathf.Lerp(0.3f, 1.12f, EaseOut((age - 0.2f) / 0.25f)) : Mathf.Lerp(1.12f, 1f, Mathf.Clamp01((age - 0.45f) / 0.15f));
                float drip = Mathf.Clamp01((age / dur - 0.55f) / 0.45f);
                v.ink.transform.localScale = new Vector3(v.inkScale.x * pop, v.inkScale.y * pop * (1f + 0.25f * drip), 1f);
                v.ink.transform.localPosition = v.inkBase + new Vector3(0f, -0.9f * drip, 0f);
                v.ink.material.color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / 0.6f) * (1f - 0.35f * drip));
                if (v.inkJet != null)
                {
                    bool jet = age < 0.32f;
                    if (v.inkJet.gameObject.activeSelf != jet) v.inkJet.gameObject.SetActive(jet);
                    if (jet)
                    {
                        float reach = -v.inkBase.y * EaseOut(age / 0.22f);
                        v.inkJet.transform.localScale = new Vector3(0.9f, Mathf.Max(0.05f, reach - 0.8f), 1f);
                        v.inkJet.transform.localPosition = new Vector3(0f, -(0.8f + reach) * 0.5f - 0.4f, -0.41f);
                        v.inkJet.material.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((age - 0.22f) / 0.1f));
                    }
                }
                if (!ink.announced) { ink.announced = true; FlashOctopus(); }
            }
            else
            {
                if (v.ink.gameObject.activeSelf) v.ink.gameObject.SetActive(false);
                if (v.inkJet != null && v.inkJet.gameObject.activeSelf) v.inkJet.gameObject.SetActive(false);
            }

            // ---- Méduse électrique : elle monte du bord, ZAP entre les 2 cibles échangées, puis repart
            var med = ActiveAt(p, MalusType.MeduseElectrique, songTime);
            if (v.jelly != null)
            {
                bool on = med != null;
                if (v.jelly.gameObject.activeSelf != on) v.jelly.gameObject.SetActive(on);
                if (v.bolt != null && !on && v.bolt.gameObject.activeSelf) v.bolt.gameObject.SetActive(false);
                if (on)
                {
                    float age = songTime - med.start, left = med.end - songTime;
                    var home = new Vector3(laneSpacing * 2.05f, -(v.hit - 1.05f), -0.7f);
                    var away = new Vector3(laneSpacing * 2.05f, -(v.end + 1.5f), -0.7f);
                    float k = age < 0.9f ? Ease(age / 0.9f) : left < 0.7f ? 1f - Ease(1f - left / 0.7f) : 1f;
                    v.jelly.transform.localPosition = Vector3.Lerp(away, home, k) + new Vector3(0f, 0.1f * Mathf.Sin(Time.time * 2.6f), 0f);
                    v.jelly.transform.localScale = new Vector3(1f, 1f * jellyTex.height / jellyTex.width, 1f) * (1f + 0.05f * Mathf.Sin(Time.time * 5.2f));
                    if (v.bolt != null)
                    {
                        bool zap = (age > 0.8f && age < 1.8f) || (age % 2.4f < 0.18f && age > 2f && left > 0.8f);
                        if (v.bolt.gameObject.activeSelf != zap) v.bolt.gameObject.SetActive(zap);
                        if (zap)
                        {
                            var a = LaneLocal(med.swapA, v.hit, -0.6f);
                            var b = LaneLocal(med.swapB, v.hit, -0.6f);
                            v.bolt.transform.localPosition = (a + b) * 0.5f + new Vector3(0f, 0.25f, 0f);
                            v.bolt.transform.localScale = new Vector3(Mathf.Abs(b.x - a.x) + 0.5f, 0.55f * (Random.value < 0.5f ? 1f : -1f), 1f);
                            v.bolt.material.color = new Color(1f, 1f, 1f, 0.6f + 0.4f * Random.value);
                        }
                    }
                }
            }

            // ---- Courant marin : une vague part de la pieuvre le long de ses lignes, puis des filets d'eau défilent
            var cur = ActiveAt(p, MalusType.CourantMarin, songTime);
            if (v.wave != null)
            {
                float age = cur != null ? songTime - cur.start : 99f;
                bool waveOn = age < 1.0f;
                if (v.wave.gameObject.activeSelf != waveOn) v.wave.gameObject.SetActive(waveOn);
                if (waveOn)
                {
                    float k = EaseOut(age / 1.0f);
                    v.wave.transform.localPosition = new Vector3(0f, -Mathf.Lerp(spawnDist, v.end, k), -0.42f);
                    v.wave.material.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((age - 0.7f) / 0.3f));
                }
            }
            if (v.streams != null)
            {
                bool on = cur != null;
                if (v.streams.gameObject.activeSelf != on) v.streams.gameObject.SetActive(on);
                if (on)
                {
                    float age = songTime - cur.start, left = cur.end - songTime;
                    float ph = (age * 1.4f) % 1f;
                    v.streams.transform.localPosition = new Vector3(0f, -Mathf.Lerp(spawnDist + 1.1f, v.hit - 0.3f, ph), 0.05f);
                    v.streams.material.color = new Color(1f, 1f, 1f, 0.75f * Mathf.Sin(Mathf.PI * ph) * Mathf.Clamp01(left / 0.6f));
                }
            }

            // ---- carte du malus en cours (version « je la reçois ») + annonce du malus de la pieuvre (niveau 5)
            foreach (var m in roundMalus)
                if (m.to == p && !m.announced && songTime >= m.start && m.type != MalusType.EncreNoire)
                {
                    m.announced = true;
                    if (m.from < 0) SpawnFloater(p, 1, "LA PIEUVRE T'ATTAQUE !", Theme.Corail);
                    FlashOctopus();
                }
        }

        float octoFlashAt = -10f;
        /// <summary>La pieuvre se gonfle un instant quand elle lance un malus.</summary>
        void FlashOctopus() => octoFlashAt = Time.time;
        float OctoPuff => 1f + 0.22f * Mathf.Max(0f, 1f - Mathf.Abs(Time.time - octoFlashAt - 0.2f) / 0.25f);

        void HideMalusFx(PlayerView v)
        {
            if (v.inkJet != null) v.inkJet.gameObject.SetActive(false);
            if (v.jelly != null) v.jelly.gameObject.SetActive(false);
            if (v.bolt != null) v.bolt.gameObject.SetActive(false);
            if (v.wave != null) v.wave.gameObject.SetActive(false);
            if (v.streams != null) v.streams.gameObject.SetActive(false);
            v.ink.transform.localPosition = v.inkBase;
            v.ink.transform.localScale = v.inkScale;
        }

        /// <summary>Niveau 5 : la pieuvre lance elle-même un malus gratuit au joueur en tête.</summary>
        void AddOctopusMalus()
        {
            if (Level != 5 || playerCount < 2) return;
            int leader = -1;
            for (int p = 0; p < 4; p++)
                if (inGame[p] && (leader < 0 || playerScore[p] > playerScore[leader])) leader = p;
            if (leader < 0) return;
            var rng = new System.Random(gameSeed + 5150 + round);
            // jamais la méduse électrique au niveau 5
            var types = new[] { MalusType.EncreNoire, MalusType.CourantMarin, MalusType.BancDeSardines };
            var type = types[rng.Next(types.Length)];
            var card = MalusCards.Get(type);
            float start = malusFirstStart + 10f;
            foreach (var m in roundMalus) if (m.to == leader) start = Mathf.Max(start, m.end + 2f);
            int a = rng.Next(0, 3);
            roundMalus.Add(new ActiveMalus { from = -1, to = leader, type = type, start = start, end = start + card.Duration, swapA = a, swapB = (a + 1) % 3 });
            Debug.Log($"[TempOctopus] Niveau 5 : la pieuvre lance {type} à {Playfield.ShortName(Sides[leader])} (en tête).");
        }

        // ================================================================ boutique : distribution des cartes
        readonly float[,] dealAt = new float[4, 3];
        readonly bool[,] dealt = new bool[4, 3];
        bool readyAnnounced;

        /// <summary>Les 3 cartes partent de la pieuvre, face cachée, puis se retournent devant le joueur.</summary>
        void StartDeal(int p)
        {
            int order = 0;
            for (int o = 0; o < 4; o++) if (o < p && inGame[o]) order++;
            for (int i = 0; i < 3; i++)
            {
                dealAt[p, i] = 0.15f + (i * 4 + order) * 0.07f;   // en tournant : une carte à chacun, puis la suivante
                dealt[p, i] = false;
                var v = views[p];
                v.cardCost[i].gameObject.SetActive(false);
                v.cardKey[i].SetActive(false);
                SetPillVisible(v, i, false);
                if (cardBackTex != null) v.card[i].material.mainTexture = cardBackTex;
                v.card[i].material.color = Color.white;
                v.card[i].transform.localPosition = v.root.InverseTransformPoint(new Vector3(0f, 0f, -0.8f));
                v.card[i].transform.localScale = Vector3.zero;
            }
            readyAnnounced = false;
            v0ReadBar(p, true);
        }

        void SetPillVisible(PlayerView v, int i, bool on)
        {
            var pill = v.card[i].transform.Find($"CostPill_{i}");
            if (pill != null) pill.gameObject.SetActive(on);
        }

        bool v0ReadBar(int p, bool show)
        {
            var v = views[p];
            if (v.readBar == null) return false;
            v.readBar.gameObject.SetActive(show);
            v.readBarBg.gameObject.SetActive(show);
            return true;
        }

        void UpdateDeal()
        {
            for (int p = 0; p < 4; p++)
            {
                if (!inGame[p] || !views[p].shopRoot.gameObject.activeSelf) continue;
                var v = views[p];
                var seat = seats[p];
                for (int i = 0; i < 3; i++)
                {
                    if (seat.step != ShopStep.Choose && seat.step != ShopStep.Done) break;
                    if (!v.card[i].gameObject.activeSelf || dealt[p, i]) continue;
                    float t = stateTimer - dealAt[p, i];
                    var target = CardSlotPos(v, i);
                    var from = v.root.InverseTransformPoint(new Vector3(0f, 0f, 0f)); from.z = target.z;
                    if (t < 0f) { v.card[i].transform.localScale = Vector3.zero; continue; }
                    float fly = EaseOut(t / 0.45f);
                    v.card[i].transform.localPosition = Vector3.Lerp(from, target, fly);
                    v.card[i].transform.localRotation = Quaternion.Euler(0f, 0f, 200f * (1f - fly));
                    // retournement : la carte s'aplatit, change de face, se redresse
                    float flip = (t - 0.5f - i * 0.06f) / 0.3f;
                    float sx = flip <= 0f ? 1f : flip < 0.5f ? 1f - flip * 2f : flip < 1f ? (flip - 0.5f) * 2f : 1f;
                    v.card[i].transform.localScale = new Vector3(CardW * Mathf.Lerp(0.4f, 1f, fly) * sx, CardH * Mathf.Lerp(0.4f, 1f, fly), 1f);
                    if (flip >= 0.5f && v.card[i].material.mainTexture == cardBackTex)
                    {
                        var c = seat.offer[i];
                        bool affordable = coins[p] >= c.Cost;
                        v.card[i].material.mainTexture = CardTexture(c.Type);
                        v.card[i].material.color = affordable ? Color.white : GreyCard;
                        SetPillVisible(v, i, true);
                    }
                    if (flip >= 1f)
                    {
                        dealt[p, i] = true;
                        v.card[i].transform.localRotation = Quaternion.identity;
                        v.card[i].transform.localScale = new Vector3(CardW, CardH, 1f);
                        v.cardCost[i].gameObject.SetActive(true);
                    }
                }
                // barre de lecture : on a le temps de lire avant de pouvoir choisir
                if (v.readBar != null && v.readBar.gameObject.activeSelf)
                {
                    float k = Mathf.Clamp01(stateTimer / ShopInputDelay);
                    v.readBar.transform.localScale = new Vector3(3.6f * k, 0.12f, 1f);
                    v.readBar.transform.localPosition = new Vector3(-1.8f + 1.8f * k, v.readBarBg.transform.localPosition.y, -0.91f);
                }
                // clés qui battent doucement quand on peut choisir
                if (stateTimer >= ShopInputDelay && seat.step == ShopStep.Choose)
                    for (int i = 0; i < 3; i++)
                        if (v.cardKey[i].activeSelf) v.cardKey[i].transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 4f)));
            }
            // fin du temps de lecture : c'est à toi !
            if (!readyAnnounced && stateTimer >= ShopInputDelay)
            {
                readyAnnounced = true;
                for (int p = 0; p < 4; p++)
                {
                    v0ReadBar(p, false);
                    if (!inGame[p] || seats[p].step != ShopStep.Choose) continue;
                    var v = views[p];
                    SetHeader(v, "À TOI ! CHOISIS TA CARTE", "APPUIE SUR LE BOUTON SOUS LA CARTE");
                    for (int i = 0; i < 3; i++)
                    {
                        bool affordable = coins[p] >= seats[p].offer[i].Cost;
                        v.cardKey[i].SetActive(affordable);
                    }
                }
            }
        }

        Vector3 CardSlotPos(PlayerView v, int i)
        {
            float x = (i - 1) * (CardW + 0.15f), cardY = -(v.CardNear + CardH * 0.5f);
            return new Vector3(x, cardY, -0.8f);
        }

        // ================================================================ la table tourne : tourbillon
        MeshRenderer swirl;
        readonly Transform[] turnArrows = new Transform[4];
        bool swirlOn;

        void BuildSwirl()
        {
            if (swirlTex == null) return;
            swirl = Gfx.Quad("TurnSwirl", fxRoot, swirlTex, Vector2.one * 6f, Sort.Lines, Theme.WithAlpha(Theme.Hex("#7ff0ff"), 0f));
            swirl.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            swirl.gameObject.SetActive(false);
        }

        void UpdateSwirl()
        {
            bool on = TurningNow && state == State.Rhythm;
            if (on && !swirlOn) BeginSwirl();
            if (!on && swirlOn) EndSwirl();
            if (!on || swirl == null) return;
            float elapsed = songTime - (musicLeadIn + turning.start);
            float k = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, turning.window));
            swirl.transform.localRotation = Quaternion.Euler(0f, 0f, (turning.toLeft ? 1f : -1f) * 140f * elapsed);
            swirl.transform.localScale = Vector3.one * Mathf.Lerp(5f, 11f, Mathf.Sin(Mathf.PI * k));
            SetAlpha(swirl, 0.55f * Mathf.Clamp01(elapsed / 0.5f) * Mathf.Clamp01((turning.window - elapsed) / 0.6f));
            for (int p = 0; p < 4; p++)
                if (turnArrows[p] != null)
                    turnArrows[p].localPosition = new Vector3((turning.toLeft ? -1f : 1f) * 0.25f * Mathf.Sin(Time.time * 6f), turnArrows[p].localPosition.y, turnArrows[p].localPosition.z);
        }

        void BeginSwirl()
        {
            swirlOn = true;
            if (swirl != null) swirl.gameObject.SetActive(true);
            var tex = Gfx.Arrow(Theme.Or);
            for (int p = 0; p < 4; p++)
            {
                if (!inGame[p]) continue;
                var v = views[p];
                var a = Gfx.Quad("TurnArrow", v.root, tex, new Vector2(1.9f, 0.75f), Sort.Banner);
                a.transform.localPosition = new Vector3(0f, -3.55f, -0.7f);
                a.transform.localRotation = Quaternion.Euler(0f, 0f, turning.toLeft ? 180f : 0f);   // vers sa gauche (ou sa droite)
                turnArrows[p] = a.transform;
            }
        }

        void EndSwirl()
        {
            swirlOn = false;
            if (swirl != null) swirl.gameObject.SetActive(false);
            for (int p = 0; p < 4; p++)
            {
                if (turnArrows[p] != null) Destroy(turnArrows[p].gameObject);
                turnArrows[p] = null;
            }
        }
    }
}
