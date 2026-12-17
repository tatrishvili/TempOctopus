using System.Collections.Generic;
using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Cartes malus (site + Canva) :
    ///  1. Boutique : la pieuvre propose 3 cartes à chaque joueur (grisées s'il n'a pas assez de pièces).
    ///     Il en choisit une avec ses 3 boutons, puis choisit sa cible avec les mêmes boutons :
    ///     gauche = voisin de gauche, milieu = joueur d'en face, droite = voisin de droite.
    ///     Un seul malus par joueur visé : le plus rapide prend la cible qu'il veut, elle devient « PRIS »
    ///     (grisée, sans numéro de bouton) pour les autres, comme une place vide. Chacun choisit toujours
    ///     lui-même sa cible, il n'y a pas d'attribution automatique ; s'il ne reste plus personne
    ///     à viser, le joueur garde ses pièces.
    ///  2. Révélation : chaque joueur découvre le malus qu'il a reçu et valide avec le bouton du milieu
    ///     (pas de chrono) ; tout le monde voit qui est prêt.
    ///  3. Niveau suivant : les effets s'appliquent pendant quelques secondes.
    /// </summary>
    public partial class GameDirector
    {
        enum ShopStep { Choose, Target, Done }

        class ShopSeat
        {
            public ShopStep step;
            public readonly MalusCard[] offer = new MalusCard[3];
            public int chosen = -1;
            public float chosenAt;   // moment où la carte a été choisie (stateTimer)
        }

        // Révélation : qui a lu sa carte et appuyé sur le bouton du milieu
        readonly bool[] revealReady = new bool[4];
        float revealDoneAt = -1f;
        const float RevealInputDelay = 1f;   // le temps de voir la carte avant de pouvoir la passer

        // Protections contre un malus envoyé sans le vouloir :
        //  - la boutique n'écoute pas les boutons tout de suite (on tapait encore à la fin du niveau) ;
        //  - après le choix de la carte, un court délai avant le choix de la cible
        //    (double appui, ou rebond d'un bouton de la table qui compte deux fois).
        // Temps de lecture : la pieuvre distribue les cartes, puis une barre se remplit ; on choisit ensuite.
        const float ShopInputDelay = 3f;
        const float TargetInputDelay = 0.8f;

        struct PendingMalus { public int from, to; public MalusType type; }

        class ActiveMalus
        {
            public int from, to;
            public MalusType type;
            public float start, end;
            public int swapA, swapB; // méduse électrique : lignes échangées
            public bool announced;   // l'animation de départ a été jouée
        }

        readonly ShopSeat[] seats = { new(), new(), new(), new() };
        readonly int[] targetTakenBy = { -1, -1, -1, -1 };    // joueur visé -> qui lui envoie un malus (-1 = libre)

        /// <summary>On peut viser ce joueur : il joue (place non vide) et personne ne l'a déjà pris.</summary>
        bool TargetFree(int target) => inGame[target] && targetTakenBy[target] < 0;

        /// <summary>
        /// Joueur visé par un bouton, d'après les places actuelles (la table a pu tourner) :
        /// gauche = celui assis à sa gauche, milieu = celui d'en face, droite = celui à sa droite.
        /// </summary>
        int TargetOf(int p, int slot) => PlayerAt(Playfield.TargetForSlot(views[p].side, slot));

        /// <summary>Nom du joueur (son personnage) coloré à sa couleur, pour les textes de la boutique.</summary>
        static string ColoredName(int p) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(Theme.PlayerColor(Sides[p]))}>{Playfield.ShortName(Sides[p])}</color>";

        /// <summary>Boutons (0..2) du joueur qui visent encore une cible libre.</summary>
        List<int> FreeSlots(int p)
        {
            var free = new List<int>();
            for (int b = 0; b < 3; b++)
                if (TargetFree(TargetOf(p, b))) free.Add(b);
            return free;
        }
        readonly List<PendingMalus> pending = new();   // achetés en boutique, appliqués au niveau suivant
        readonly List<ActiveMalus> roundMalus = new();  // malus du niveau en cours
        readonly Dictionary<MalusType, Texture2D> cardTex = new(), cardTexReceive = new();

        /// <summary>Carte version « je la donne » (« sa piste », « ses bulles »…) : boutique.</summary>
        Texture2D CardTexture(MalusType t)
        {
            if (!cardTex.TryGetValue(t, out var tex) || tex == null)
                cardTex[t] = tex = Gfx.Load(MalusCards.Get(t).ImageGive) ?? Gfx.Load(MalusCards.Get(t).Image);
            return tex;
        }

        /// <summary>Carte version « je la reçois » (« ta piste », « tes bulles »…) : révélation et petite carte près du score.</summary>
        Texture2D CardTextureReceive(MalusType t)
        {
            if (!cardTexReceive.TryGetValue(t, out var tex) || tex == null)
                cardTexReceive[t] = tex = Gfx.Load(MalusCards.Get(t).ImageReceive) ?? Gfx.Load(MalusCards.Get(t).Image);
            return tex;
        }

        static string SlotWord(int slot) => slot == 0 ? "À GAUCHE" : slot == 1 ? "EN FACE" : "À DROITE";

        // --------------------------------------------------------------- construction
        void BuildShopView(PlayerView v)
        {
            float near = v.CardNear;
            float cardY = -(near + CardH * 0.5f);

            // titres courts : ceux des 4 joueurs ne doivent pas se croiser au centre
            v.shopHeader = Gfx.Label("ShopHeader", v.root, new Vector3(0f, -(near - 0.62f), -0.6f), Theme.Title, 0.28f, Theme.Blanc, Sort.Banner);
            v.shopSub = Gfx.Label("ShopSub", v.root, new Vector3(0f, -(near - 0.27f), -0.6f), Theme.Body, 0.18f, Theme.Lila, Sort.Banner);
            // révélation : consigne + liste des joueurs prêts (2 lignes, au-dessus du titre)
            v.shopReady = Gfx.Label("ShopReady", v.root, new Vector3(0f, -(near - 1.08f), -0.6f), Theme.Body, 0.15f, Theme.Blanc, Sort.Banner);

            v.shopRoot = new GameObject("Shop").transform;
            v.shopRoot.SetParent(v.root, false);
            var keyTex = Gfx.Bubble(v.color, Theme.Encre, false, 96, 8f);
            var costTex = Gfx.RoundedRect(150, 34, 17f, Theme.Or, Theme.Or, 0f);
            var tileTex = Gfx.RoundedRect(170, 210, 18f, Theme.WithAlpha(Theme.Encre, 0.85f), Theme.WithAlpha(Theme.Lila, 0.5f), 3f);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * (CardW + 0.15f);
                var card = Gfx.Quad($"Card_{i}", v.shopRoot, (Texture)null, new Vector2(CardW, CardH), Sort.Card);
                card.transform.localPosition = new Vector3(x, cardY, -0.8f);
                v.card[i] = card;

                // prix en pièces (pastille dorée en bas de la carte)
                var pill = Gfx.Quad($"CostPill_{i}", card.transform, costTex, new Vector2(0.9f / CardW, 0.2f / CardH), Sort.CardText);
                pill.transform.localPosition = new Vector3(0f, -0.43f, -0.01f);
                var cost = Gfx.Label($"Cost_{i}", v.shopRoot, new Vector3(x, cardY - CardH * 0.43f, -0.9f), Theme.Bold, 0.17f, Theme.Encre, Sort.CardText + 1);
                v.cardCost[i] = cost;

                // numéro du bouton (1 = gauche) dans le coin de la carte
                var key = new GameObject($"Key_{i}");
                key.transform.SetParent(v.shopRoot, false);
                key.transform.localPosition = new Vector3(x - CardW * 0.5f + 0.12f, cardY + CardH * 0.5f - 0.12f, -0.9f);
                Gfx.Quad("KeyRing", key.transform, keyTex, new Vector2(0.42f, 0.42f), Sort.CardText);
                var kl = Gfx.Label("KeyNum", key.transform, Vector3.zero, Theme.Bold, 0.26f, v.light, Sort.CardText + 1);
                kl.text = (i + 1).ToString();
                v.cardKey[i] = key;

                // tuile « qui attaquer ? » : le personnage visé (icône), son nom et la direction
                var tile = Gfx.Quad($"Tile_{i}", v.shopRoot, tileTex, new Vector2(CardW, TileH), Sort.Card);
                tile.transform.localPosition = new Vector3(x, -(near + TileH * 0.5f), -0.8f);
                v.tile[i] = tile;
                v.tileArt[i] = Gfx.Quad($"TileArt_{i}", v.shopRoot, (Texture)null, new Vector2(1.2f, 1.2f), Sort.CardText);
                v.tileText[i] = Gfx.Label($"TileText_{i}", v.shopRoot, new Vector3(x, -(near + TileH - 0.42f), -0.9f), Theme.Bold, 0.2f, Theme.Blanc, Sort.CardText);
            }

            // barre de lecture (sous les titres) : quand elle est pleine, on peut choisir
            v.readBarBg = Gfx.Quad("ReadBarBg", v.shopRoot, Gfx.RoundedRect(64, 16, 8f, Theme.WithAlpha(Theme.Blanc, 0.18f), Theme.WithAlpha(Theme.Blanc, 0.18f), 0f), new Vector2(3.6f, 0.12f), Sort.Banner);
            v.readBar = Gfx.Quad("ReadBar", v.shopRoot, Gfx.RoundedRect(64, 16, 8f, Theme.Or, Theme.Or, 0f), new Vector2(3.6f, 0.12f), Sort.Banner);

            v.revealRoot = new GameObject("Reveal").transform;
            v.revealRoot.SetParent(v.root, false);
            LayoutShop(v);
            HideShopView(v);
        }

        /// <summary>Positions de la boutique selon la place du joueur (les côtés ont plus de place) : rappelé quand la table tourne.</summary>
        void LayoutShop(PlayerView v)
        {
            float near = v.CardNear;
            float cardY = -(near + CardH * 0.5f);
            v.shopHeader.transform.localPosition = new Vector3(0f, -(near - 0.62f), -0.6f);
            v.shopSub.transform.localPosition = new Vector3(0f, -(near - 0.27f), -0.6f);
            v.shopReady.transform.localPosition = new Vector3(0f, -(near - 1.08f), -0.6f);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * (CardW + 0.15f);
                v.card[i].transform.localPosition = new Vector3(x, cardY, -0.8f);
                v.cardCost[i].transform.localPosition = new Vector3(x, cardY - CardH * 0.43f, -0.9f);
                v.cardKey[i].transform.localPosition = new Vector3(x - CardW * 0.5f + 0.12f, cardY + CardH * 0.5f - 0.12f, -0.9f);
                v.tile[i].transform.localPosition = new Vector3(x, -(near + TileH * 0.5f), -0.8f);
                v.tileArt[i].transform.localPosition = new Vector3(x, -(near + 0.95f), -0.9f);
                v.tileText[i].transform.localPosition = new Vector3(x, -(near + TileH - 0.42f), -0.9f);
            }
            if (v.readBarBg != null)
            {
                v.readBarBg.transform.localPosition = new Vector3(0f, -(near - 0.02f), -0.9f);
                v.readBar.transform.localPosition = new Vector3(0f, -(near - 0.02f), -0.91f);
            }
        }

        void HideShopView(PlayerView v)
        {
            v.shopHeader.gameObject.SetActive(false);
            v.shopSub.gameObject.SetActive(false);
            v.shopReady.gameObject.SetActive(false);
            v.shopRoot.gameObject.SetActive(false);
            for (int i = v.revealRoot.childCount - 1; i >= 0; i--) Destroy(v.revealRoot.GetChild(i).gameObject);
        }

        void HideShopViews()
        {
            foreach (var v in views) if (v != null) HideShopView(v);
        }

        void SetHeader(PlayerView v, string header, string sub)
        {
            v.shopHeader.text = header;
            v.shopSub.text = sub;
            v.shopHeader.gameObject.SetActive(true);
            v.shopSub.gameObject.SetActive(true);
        }

        // --------------------------------------------------------------- boutique
        void StartShop()
        {
            for (int t = 0; t < 4; t++) targetTakenBy[t] = -1;
            var rng = new System.Random(gameSeed + 900 + round);
            for (int p = 0; p < 4; p++)
            {
                var seat = seats[p];
                seat.chosen = -1;
                // 3 cartes différentes parmi les 4, tirées au hasard
                // (pas de méduse électrique pour le niveau 5 : avec les bulles qui changent de ligne, c'est injouable)
                var pool = new List<MalusCard>(MalusCards.All);
                if (Level + 1 >= 5) pool.RemoveAll(c => c.Type == MalusType.MeduseElectrique);
                for (int i = 0; i < 3; i++)
                {
                    int k = rng.Next(pool.Count);
                    seat.offer[i] = pool[k];
                    pool.RemoveAt(k);
                }
                bool canBuy = false;
                foreach (var c in seat.offer) if (coins[p] >= c.Cost) canBuy = true;
                // place hors partie (personne ne s'y est inscrit) : on ne l'attend pas
                if (!inGame[p]) { seat.step = ShopStep.Done; continue; }
                seat.step = canBuy ? ShopStep.Choose : ShopStep.Done;
                ShowOffer(p, canBuy);
                // seul joueur à la table : personne à viser
                if (canBuy && FreeSlots(p).Count == 0) NoTargetLeft(p);
            }
            shopDoneAt = -1f;
        }

        /// <summary>Plus aucune cible libre pour ce joueur : il garde ses pièces.</summary>
        void NoTargetLeft(int p)
        {
            seats[p].step = ShopStep.Done;
            SetHeader(views[p], "PLUS PERSONNE À VISER", "TU GARDES TES PIÈCES");
            views[p].shopRoot.gameObject.SetActive(false);
        }

        // Carte trop chère : grisée et transparente, pastille de prix grise, pas de numéro de bouton.
        static readonly Color GreyCard = new(0.5f, 0.5f, 0.56f, 0.4f);
        static readonly Color GreyPill = new(0.45f, 0.45f, 0.5f, 0.55f);

        void ShowOffer(int p, bool canBuy)
        {
            var v = views[p];
            var seat = seats[p];
            SetHeader(v, canBuy ? "LIS TES CARTES..." : "PAS ASSEZ DE PIÈCES",
                canBuy ? $"TU AS {coins[p]} PIÈCES · TU POURRAS CHOISIR QUAND LA BARRE SERA PLEINE" : $"TU AS {coins[p]} PIÈCES · À LA PROCHAINE !");
            v.shopRoot.gameObject.SetActive(true);
            for (int i = 0; i < 3; i++)
            {
                var c = seat.offer[i];
                bool affordable = coins[p] >= c.Cost;
                v.card[i].gameObject.SetActive(true);
                v.card[i].material.mainTexture = CardTexture(c.Type);
                v.card[i].material.color = affordable ? Color.white : GreyCard;
                var pill = v.card[i].transform.Find($"CostPill_{i}");
                if (pill != null) Gfx.SetTint(pill.GetComponent<Renderer>(), affordable ? Color.white : GreyPill);
                v.cardCost[i].gameObject.SetActive(true);
                v.cardCost[i].text = $"{c.Cost} PIÈCES";
                v.cardCost[i].color = affordable ? Theme.Encre : Theme.WithAlpha(Theme.Blanc, 0.6f);
                v.cardKey[i].SetActive(affordable);
                float x = (i - 1) * (CardW + 0.15f), cardY = -(v.CardNear + CardH * 0.5f);
                v.cardKey[i].transform.localPosition = new Vector3(x - CardW * 0.5f + 0.12f, cardY + CardH * 0.5f - 0.12f, -0.9f);
                v.tile[i].gameObject.SetActive(false);
                v.tileArt[i].gameObject.SetActive(false);
                v.tileText[i].gameObject.SetActive(false);
            }
            // la pieuvre distribue : les cartes arrivent face cachée puis se retournent
            StartDeal(p);
            v0ReadBar(p, canBuy);
        }

        void ShowTargets(int p)
        {
            var v = views[p];
            var card = seats[p].offer[seats[p].chosen];
            SetHeader(v, "QUI ATTAQUER ?", $"{card.Title.ToUpperInvariant()} · APPUIE SOUS LE JOUEUR");
            v0ReadBar(p, false);
            RefreshTargetTiles(p);
        }

        /// <summary>Tuiles « qui attaquer ? » : une cible déjà prise (ou une place vide) est grisée, sans numéro.</summary>
        void RefreshTargetTiles(int p)
        {
            var v = views[p];
            for (int i = 0; i < 3; i++)
            {
                v.card[i].gameObject.SetActive(false);
                v.cardCost[i].gameObject.SetActive(false);
                int target = TargetOf(p, i);
                bool free = TargetFree(target);
                v.cardKey[i].SetActive(free);
                v.tile[i].gameObject.SetActive(true);
                v.tile[i].material.color = free ? Color.white : GreyCard;
                // icône du personnage visé (grisée s'il est déjà pris, absente pour une place vide)
                var art = inGame[target] ? Gfx.Load(Playfield.CharacterImage(Sides[target])) : null;
                v.tileArt[i].gameObject.SetActive(art != null);
                if (art != null)
                {
                    v.tileArt[i].material.mainTexture = art;
                    float asp = art.width / (float)art.height;
                    v.tileArt[i].transform.localScale = asp >= 1f ? new Vector3(1.25f, 1.25f / asp, 1f) : new Vector3(1.25f * asp, 1.25f, 1f);
                    v.tileArt[i].material.color = free ? Color.white : new Color(0.45f, 0.45f, 0.5f, 0.4f);
                }
                v.tileText[i].gameObject.SetActive(true);
                string who = free ? ColoredName(target) : (inGame[target] ? "PRIS" : "PLACE VIDE");
                v.tileText[i].text = $"{who}\n{SlotWord(i)}";
                v.tileText[i].color = free ? Theme.Blanc : Theme.WithAlpha(Theme.Blanc, 0.45f);
                PlaceKeyOnTile(v, i);
            }
        }

        /// <summary>Le numéro du bouton passe dans le coin de la tuile.</summary>
        void PlaceKeyOnTile(PlayerView v, int i) =>
            v.cardKey[i].transform.localPosition = new Vector3((i - 1) * (CardW + 0.15f) - CardW * 0.5f + 0.12f, -(v.CardNear) - 0.12f, -0.9f);

        const float TileH = 2.1f;

        void ShowSent(int p, MalusCard card, int target)
        {
            var v = views[p];
            SetHeader(v, "MALUS ENVOYÉ !", $"{card.Title.ToUpperInvariant()} POUR {Playfield.ShortName(Sides[target])}");
            v.shopRoot.gameObject.SetActive(false);
        }

        float shopDoneAt = -1f;

        void TickShop()
        {
            // Pas de chrono : les cartes restent affichées jusqu'au choix de chaque joueur présent.
            for (int p = 0; p < 4; p++)
            {
                if (stateTimer < ShopInputDelay) break;   // le temps de voir les cartes
                if (seats[p].step == ShopStep.Target && stateTimer - seats[p].chosenAt < TargetInputDelay) continue;
                for (int b = 0; b < 3; b++)
                    if (activeInput.GetLaneDown(p, b)) { OnShopButton(p, b); break; }
            }

            // Plus aucune cible libre (toutes prises ou places vides) -> on garde ses pièces.
            for (int p = 0; p < 4; p++)
            {
                if (seats[p].step == ShopStep.Done) continue;
                if (FreeSlots(p).Count == 0) NoTargetLeft(p);
            }

            bool allDone = true;
            for (int p = 0; p < 4; p++)
                if (seats[p].step != ShopStep.Done) allDone = false;
            if (!allDone) { shopDoneAt = -1f; return; }
            if (shopDoneAt < 0f) shopDoneAt = stateTimer;
            // Tout le monde a choisi : on laisse lire « MALUS ENVOYÉ ! » (ou les cartes grisées
            // si personne ne pouvait acheter) avant la révélation.
            if (stateTimer - shopDoneAt > 1.5f && stateTimer > 3.5f) EnterState(State.Reveal);
        }

        void OnShopButton(int p, int b)
        {
            var seat = seats[p];
            var v = views[p];
            if (seat.step == ShopStep.Choose)
            {
                var card = seat.offer[b];
                if (coins[p] < card.Cost)
                {
                    // carte grisée : on l'explique, les cartes restent affichées
                    SetHeader(v, "TROP CHÈRE !", $"IL FAUT {card.Cost} PIÈCES, TU EN AS {coins[p]}");
                    return;
                }
                seat.chosen = b;
                seat.chosenAt = stateTimer;
                seat.step = ShopStep.Target;
                ShowTargets(p);
            }
            else if (seat.step == ShopStep.Target)
            {
                int target = TargetOf(p, b);
                if (!TargetFree(target))
                {
                    // cible grisée : déjà prise par un plus rapide, ou place vide -> il faut en choisir une autre
                    SetHeader(v, inGame[target] ? "DÉJÀ PRIS !" : "PLACE VIDE !", "CHOISIS UN AUTRE JOUEUR");
                    return;
                }
                SendMalus(p, b);
            }
        }

        /// <summary>Envoie le malus choisi au joueur visé par ce bouton (un seul malus par joueur visé).</summary>
        void SendMalus(int p, int slot)
        {
            var seat = seats[p];
            var card = seat.offer[seat.chosen];
            int target = TargetOf(p, slot);
            coins[p] -= card.Cost;
            RefreshPanel(p);
            pending.Add(new PendingMalus { from = p, to = target, type = card.Type });
            targetTakenBy[target] = p;
            seat.step = ShopStep.Done;
            ShowSent(p, card, target);
            // les autres joueurs qui choisissent leur cible voient la tuile passer à « PRIS »
            for (int o = 0; o < 4; o++)
                if (o != p && seats[o].step == ShopStep.Target) RefreshTargetTiles(o);
            Debug.Log($"[TempOctopus] Malus {card.Type} : {Playfield.ShortName(Sides[p])} (place {views[p].side}, bouton {slot}) -> {Playfield.ShortName(Sides[target])} (place {views[target].side})");
        }

        // --------------------------------------------------------------- révélation
        void StartReveal()
        {
            revealDoneAt = -1f;
            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                var received = pending.FindAll(m => m.to == p);
                // rien à lire (pas de malus, ou place vide) : prêt d'office
                revealReady[p] = received.Count == 0 || !inGame[p];
                if (received.Count == 0)
                {
                    SetHeader(v, "AUCUN MALUS", "PROFITES-EN !");
                    continue;
                }
                var from = new List<string>();
                foreach (var m in received) from.Add(Playfield.ShortName(Sides[m.from]));
                SetHeader(v, received.Count == 1 ? "MALUS REÇU !" : $"{received.Count} MALUS REÇUS !", "DE " + string.Join(" · ", from));

                float w = received.Count == 1 ? 1.9f : CardW;
                float h = w * CardH / CardW;
                for (int i = 0; i < received.Count; i++)
                {
                    float x = (i - (received.Count - 1) * 0.5f) * (w + 0.15f);
                    var c = Gfx.Quad($"Received_{i}", v.revealRoot, CardTextureReceive(received[i].type), new Vector2(w, h), Sort.Card);
                    c.transform.localPosition = new Vector3(x, -(v.CardNear + h * 0.5f), -0.8f);
                }
            }
            RefreshReveal();
        }

        void TickReveal()
        {
            bool changed = false;
            // Seuls ceux qui ont une carte malus à lire peuvent valider (les autres sont prêts d'office,
            // leurs boutons ne font rien). Le jeu continue quand tous les joueurs concernés ont validé.
            if (stateTimer >= RevealInputDelay)
                for (int p = 0; p < 4; p++)
                    if (!revealReady[p] && activeInput.GetLaneDown(p, 1)) { revealReady[p] = true; changed = true; }
            if (changed) RefreshReveal();

            for (int p = 0; p < 4; p++)
                if (!revealReady[p]) { revealDoneAt = -1f; return; }
            if (revealDoneAt < 0f) revealDoneAt = stateTimer;
            // tout le monde est prêt : on laisse voir « C'EST PARTI ! » un instant
            if (stateTimer - revealDoneAt > 0.8f && stateTimer > revealMinDuration) { round++; EnterState(State.RoundIntro); }
        }

        /// <summary>
        /// Seuls les joueurs qui ont reçu une carte malus valident (bouton du milieu) ; les autres n'ont rien à faire.
        /// Chacun voit la consigne ou son statut, et la liste des joueurs concernés qui ont déjà validé.
        /// </summary>
        void RefreshReveal()
        {
            var readyNames = new List<string>();
            bool all = true;
            for (int p = 0; p < 4; p++)
            {
                if (!revealReady[p]) all = false;
                // liste des prêts : uniquement les joueurs concernés par une carte malus qui ont validé
                else if (inGame[p] && pending.Exists(m => m.to == p))
                    readyNames.Add(ColoredName(p));
            }
            string list = readyNames.Count > 0 ? "PRÊTS : " + string.Join(" · ", readyNames) : "";

            for (int p = 0; p < 4; p++)
            {
                var v = views[p];
                if (!inGame[p]) { v.shopReady.gameObject.SetActive(false); continue; }
                bool hasMalus = pending.Exists(m => m.to == p);
                string line;
                if (!revealReady[p]) line = "<color=#f5b930>APPUIE AU MILIEU POUR CONTINUER</color>";
                else if (all) line = "C'EST PARTI !";
                else line = hasMalus ? "ON ATTEND LES AUTRES..." : "RIEN À VALIDER · ON ATTEND LES AUTRES...";
                if (hasMalus && revealReady[p])
                {
                    var from = pending.FindAll(m => m.to == p).ConvertAll(m => Playfield.ShortName(Sides[m.from]));
                    SetHeader(v, "PRÊT !", "MALUS DE " + string.Join(" · ", from));
                }
                v.shopReady.text = list.Length > 0 ? line + "\n" + list : line;
                v.shopReady.gameObject.SetActive(true);
            }
        }

        // --------------------------------------------------------------- effets pendant le niveau
        void ScheduleMalusForRound()
        {
            roundMalus.Clear();
            var perTarget = new int[4];
            var rng = new System.Random(gameSeed + 4242 + round);
            foreach (var pm in pending)
            {
                var card = MalusCards.Get(pm.type);
                int k = perTarget[pm.to]++;
                float start = malusFirstStart + k * malusStagger + pm.to * 0.4f;
                int a = rng.Next(0, 3);
                int b = (a + 1 + rng.Next(0, 2)) % 3;
                roundMalus.Add(new ActiveMalus { from = pm.from, to = pm.to, type = pm.type, start = start, end = start + card.Duration, swapA = a, swapB = b });
            }
            pending.Clear();
            AddOctopusMalus();   // niveau 5 : la pieuvre attaque elle-même le joueur en tête
        }

        ActiveMalus ActiveAt(int p, MalusType t, float time)
        {
            foreach (var m in roundMalus)
                if (m.to == p && m.type == t && time >= m.start && time <= m.end) return m;
            return null;
        }

        bool HasMalusAt(int p, MalusType t, float time) => ActiveAt(p, t, time) != null;

        /// <summary>Bouton physique -> ligne. Méduse électrique : deux lignes échangées.</summary>
        int MapButton(int p, int button)
        {
            var m = ActiveAt(p, MalusType.MeduseElectrique, songTime);
            if (m == null) return button;
            if (button == m.swapA) return m.swapB;
            if (button == m.swapB) return m.swapA;
            return button;
        }

        void UpdateMalusEffects()
        {
            foreach (var v in views)
            {
                int p = v.index;

                // Encre noire, méduse, courant marin : animations (GameDirector.Refonte.cs)
                UpdateMalusFx(v);

                // Méduse électrique : chaque boule affiche le bouton qui la frappe ; les deux échangées sont dorées
                // (les numéros ne s'affichent que pendant ce malus)
                var med = ActiveAt(p, MalusType.MeduseElectrique, songTime);
                for (int l = 0; l < 3; l++)
                {
                    bool show = med != null;
                    if (v.laneNum[l].gameObject.activeSelf != show) v.laneNum[l].gameObject.SetActive(show);
                    if (!show) continue;
                    bool swapped = l == med.swapA || l == med.swapB;
                    v.laneNum[l].text = (MapButton(p, l) + 1).ToString();
                    v.laneNum[l].color = swapped ? Theme.Or : v.light;
                }

                // carte du malus en cours à côté du panneau
                ActiveMalus shown = null;
                foreach (var m in roundMalus)
                    if (m.to == p && songTime >= m.start && songTime <= m.end) { shown = m; break; }
                if (v.badge.gameObject.activeSelf != (shown != null)) v.badge.gameObject.SetActive(shown != null);
                if (shown != null && v.badge.material.mainTexture != CardTextureReceive(shown.type))
                    v.badge.material.mainTexture = CardTextureReceive(shown.type);
            }
        }

        void EndRhythmVisuals()
        {
            roundMalus.Clear();
            foreach (var v in views)
            {
                v.ink.gameObject.SetActive(false);
                v.badge.gameObject.SetActive(false);
                HideMalusFx(v);
                for (int l = 0; l < 3; l++) { v.laneNum[l].text = (l + 1).ToString(); v.laneNum[l].gameObject.SetActive(false); }
            }
        }
    }
}
