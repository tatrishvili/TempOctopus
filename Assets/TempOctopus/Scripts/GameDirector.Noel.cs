using UnityEngine;

namespace TempOctopus
{
    /// <summary>
    /// Mode Noël (maquette Figma « christmas ») : 3 niveaux au lieu de 5.
    ///  1. Snowglobe Reef : boules de Noël, « Jingle Bells ».
    ///  2. Gift Tide : cadeaux, « Deck the Halls ».
    ///  3. Tinsel Kelp Forest : sapins, « Joy to the World ».
    /// La pieuvre bleue porte un bonnet de Père Noël, la neige tombe, les cartes malus arrivent emballées en cadeau.
    ///
    /// Choix du mode : un vote, sur l'écran d'inscription. Chaque inscrit appuie à gauche (« Normal ») ou à droite
    /// (« Noël ») et peut changer d'avis ; chaque pastille affiche le nombre de voix. Au lancement (un bouton
    /// maintenu), le mode qui a le plus de voix gagne ; en cas d'égalité, la pieuvre tire au sort.
    /// Si tout le monde appuie en même temps, aucun problème : ce sont les voix qui comptent, pas le premier appui.
    /// </summary>
    public partial class GameDirector
    {
        bool christmas;                                   // mode de la partie en cours
        readonly int[] modeVote = { -1, -1, -1, -1 };     // -1 : pas de vote, 0 : normal, 1 : Noël
        readonly Transform[] voteRoot = new Transform[4];
        readonly MeshRenderer[,] votePill = new MeshRenderer[4, 2];
        readonly TextMesh[,] voteText = new TextMesh[4, 2];
        string modeAnnounce, modeAnnounceSub;             // annonce au début du niveau 1

        static readonly string[] NoelKinds = { "boule", "cadeau", "sapin" };
        static readonly Color NoelGlow = Theme.Hex("#9fd8ff");

        /// <summary>Couleur des boules / cadeaux / sapins du personnage (maquette : dauphin or, tortue vert, hippocampe violet, crabe rouge).</summary>
        static string NoelColor(PlayerSide s) => s switch
        {
            PlayerSide.Top => "or",
            PlayerSide.Right => "vert",
            PlayerSide.Left => "violet",
            _ => "rouge",
        };

        static Color NoelTint(PlayerSide s) => s switch
        {
            PlayerSide.Top => Theme.Hex("#f7c95a"),
            PlayerSide.Right => Theme.Hex("#4fd1a1"),
            PlayerSide.Left => Theme.Hex("#b98af2"),
            _ => Theme.Hex("#ee5a78"),
        };

        Texture2D giftBackTex, normalBackTex, hatTex;
        readonly Texture2D[] noelBg = new Texture2D[3];
        MeshRenderer octoHat;

        // ---------------------------------------------------------------- construction
        void InitNoel()
        {
            hatTex = Gfx.Load("Noel/bonnet");
            giftBackTex = Gfx.Load("Noel/dos-carte-cadeau");
            normalBackTex = cardBackTex;
            for (int i = 0; i < 3; i++) noelBg[i] = Gfx.Load($"Noel/fond-noel-{i + 1}");
            if (octoArt != null && hatTex != null)
            {
                // bonnet posé sur la tête (le corps rond au centre), il tourne et respire avec la pieuvre
                octoHat = Gfx.Quad("SantaHat", octoArt.transform, hatTex, new Vector2(0.46f, 0.46f * hatTex.height / hatTex.width), Sort.Octopus);
                octoHat.transform.localPosition = new Vector3(0.03f, 0.05f, -0.01f);
                octoHat.gameObject.SetActive(false);
            }
            foreach (var v in views)
            {
                v.normalBubbleTex = v.bubbleTex;
                v.normalRingTex = v.ringTex;
                v.normalRingFillTex = v.ringFillTex;
                v.ringTint = v.light;
                BuildVote(v);
            }
            BuildSnow();
            noelReady = true;
        }

        /// <summary>Décor du mode : appelé par ApplyLevelLook à chaque niveau.</summary>
        bool noelReady;

        void ApplyModeLook()
        {
            if (!noelReady) return;
            if (octoHat != null) octoHat.gameObject.SetActive(christmas);
            cardBackTex = christmas && giftBackTex != null ? giftBackTex : normalBackTex;
            if (christmas)
            {
                int li = Mathf.Clamp(Level - 1, 0, 2);
                if (octoArt != null && octoTex[2] != null) octoArt.material.mainTexture = octoTex[2];   // la pieuvre bleue de la maquette
                if (bgQuad != null && noelBg[li] != null) bgQuad.material.mainTexture = noelBg[li];
                if (levelGlow != null) levelGlow.material.color = Theme.WithAlpha(NoelGlow, 0.22f);
            }
            foreach (var v in views) ApplyBubbleLook(v);
        }

        /// <summary>Bulles et cibles du joueur : boules, cadeaux ou sapins à sa couleur en mode Noël.</summary>
        void ApplyBubbleLook(PlayerView v)
        {
            var side = Sides[v.index];   // le personnage (et donc sa couleur) ne change pas quand la table tourne
            Texture2D bub = v.normalBubbleTex, ring = v.normalRingTex, fill = v.normalRingFillTex;
            Color tint = v.light;
            if (christmas)
            {
                string k = NoelKinds[Mathf.Clamp(Level - 1, 0, 2)], c = NoelColor(side);
                bub = Gfx.Load($"Noel/{k}-{c}") ?? bub;
                ring = Gfx.Load($"Noel/cible-{k}-{c}") ?? ring;
                fill = Gfx.Load($"Noel/cible-plein-{k}-{c}") ?? fill;
                tint = NoelTint(side);
            }
            v.bubbleTex = bub;
            v.ringTex = ring;
            v.ringFillTex = fill;
            v.ringTint = tint;
            for (int l = 0; l < 3; l++)
            {
                if (v.ring[l] == null) continue;
                if (ring != null) v.ring[l].material.mainTexture = ring;
                v.ring[l].material.color = tint;
                if (fill != null && v.glow[l] != null) v.glow[l].material.mainTexture = fill;
            }
        }

        // ---------------------------------------------------------------- vote du mode (écran d'inscription)
        void BuildVote(PlayerView v)
        {
            var root = new GameObject("ModeVote").transform;
            root.SetParent(v.root, false);
            root.localPosition = new Vector3(0f, -(v.hit - 1.15f), -0.6f);
            var pill = Gfx.RoundedRect(300, 96, 48f, Color.white, Color.white, 0f);
            string[] labels = { "Normal", "Noël" };
            for (int i = 0; i < 2; i++)
            {
                // pastille au-dessus du bouton de gauche (normal) ou de droite (Noël)
                float x = (i == 0 ? -1f : 1f) * laneSpacing * 0.62f;   // vers le centre : ne touche pas les coquillages
                var q = Gfx.Quad($"Pill_{i}", root, pill, new Vector2(1.3f, 0.46f), Sort.Banner, Theme.WithAlpha(Color.white, 0.12f));
                q.transform.localPosition = new Vector3(x, 0f, 0f);
                votePill[v.index, i] = q;
                var t = Gfx.Label($"Label_{i}", root, new Vector3(x, 0f, -0.01f), Theme.Bold, 0.2f, Theme.Blanc, Sort.Banner + 1);
                t.text = labels[i];
                voteText[v.index, i] = t;
            }
            voteRoot[v.index] = root;
            root.gameObject.SetActive(false);
        }

        void ResetVotes()
        {
            for (int p = 0; p < 4; p++) modeVote[p] = -1;
            SetChristmas(false);
            RefreshVotes();
        }

        void SetVote(int p, int mode)
        {
            if (modeVote[p] == mode) return;
            modeVote[p] = mode;
            RefreshVotes();
        }

        void RefreshVotes()
        {
            int n0 = 0, n1 = 0;
            for (int p = 0; p < 4; p++)
            {
                if (!joined[p]) continue;
                if (modeVote[p] == 0) n0++;
                else if (modeVote[p] == 1) n1++;
            }
            for (int p = 0; p < 4; p++)
            {
                if (voteRoot[p] == null) continue;
                bool show = state == State.Join && joined[p];
                if (voteRoot[p].gameObject.activeSelf != show) voteRoot[p].gameObject.SetActive(show);
                if (!show) continue;
                var pc = Theme.PlayerColor(Sides[p]);
                for (int i = 0; i < 2; i++)
                {
                    bool mine = modeVote[p] == i;
                    int n = i == 0 ? n0 : n1;
                    votePill[p, i].material.color = mine ? pc : Theme.WithAlpha(Color.white, 0.14f);
                    voteText[p, i].text = (i == 0 ? "Normal" : "Noël") + (n > 0 ? $"  {n}" : "");
                    voteText[p, i].color = mine ? Theme.Encre : Theme.Blanc;
                }
            }
        }

        void HideVotes()
        {
            for (int p = 0; p < 4; p++) if (voteRoot[p] != null) voteRoot[p].gameObject.SetActive(false);
        }

        /// <summary>Au lancement : le mode le plus voté ; égalité = la pieuvre tire au sort.</summary>
        void ChooseMode()
        {
            int n0 = 0, n1 = 0;
            for (int p = 0; p < 4; p++)
            {
                if (!joined[p]) continue;
                if (modeVote[p] == 0) n0++;
                else if (modeVote[p] == 1) n1++;
            }
            bool tie = n0 == n1 && n0 > 0;
            bool noel = n1 > n0 || (tie && Random.value < 0.5f);
            SetChristmas(noel);
            if (tie) { modeAnnounce = noel ? "Mode Noël !" : "Mode normal !"; modeAnnounceSub = "Égalité : la pieuvre a tiré au sort"; }
            else if (n0 + n1 > 0) { modeAnnounce = noel ? "Mode Noël !" : "Mode normal !"; modeAnnounceSub = noel ? "Joyeux Noël sous la mer !" : "Bonne chance !"; }
            else { modeAnnounce = null; modeAnnounceSub = null; }
            HideVotes();
            Debug.Log($"[TempOctopus] Mode : {(noel ? "Noël" : "normal")} (votes normal {n0}, Noël {n1}{(tie ? ", égalité tirée au sort" : "")}).");
        }

        void SetChristmas(bool on)
        {
            christmas = on;
            MusicTrack.Christmas = on;
            levelCount = on ? 3 : MusicTrack.SongCount;
            preparedClip = null;   // le morceau préparé dépend du mode
            preparedRound = -1;
        }

        // ---------------------------------------------------------------- neige
        readonly MeshRenderer[] snow = new MeshRenderer[48];
        readonly Vector3[] snowSeed = new Vector3[48];

        void BuildSnow()
        {
            var flake = Gfx.Disc(Color.white, 32);
            var rng = new System.Random(12);
            for (int i = 0; i < snow.Length; i++)
            {
                float s = 0.05f + 0.09f * (float)rng.NextDouble();
                snow[i] = Gfx.Quad($"Snow_{i}", fxRoot, flake, Vector2.one * s, Sort.LevelGlow, Theme.WithAlpha(Color.white, 0.55f));
                snowSeed[i] = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), 0.4f + (float)rng.NextDouble());
                snow[i].gameObject.SetActive(false);
            }
        }

        void UpdateSnow()
        {
            bool on = christmas && state != State.Boot && state != State.Join;
            float w = ScreenHalfW * 2f + 1f, h = ScreenHalfH * 2f + 1f;
            for (int i = 0; i < snow.Length; i++)
            {
                if (snow[i] == null) continue;
                if (snow[i].gameObject.activeSelf != on) snow[i].gameObject.SetActive(on);
                if (!on) continue;
                var sd = snowSeed[i];
                // la neige tombe doucement en diagonale et ondule (vue du dessus : elle dérive sur la table)
                float y = Mathf.Repeat(sd.y - Time.time * 0.035f * sd.z, 1f);
                float x = Mathf.Repeat(sd.x + Time.time * 0.01f * sd.z + 0.02f * Mathf.Sin(Time.time * sd.z + i), 1f);
                snow[i].transform.localPosition = new Vector3((x - 0.5f) * w, (y - 0.5f) * h, 0.5f);
            }
        }
    }
}
