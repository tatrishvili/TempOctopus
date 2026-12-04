using UnityEngine;
using TableCocktail;

namespace TempOctopus
{
    /// <summary>Couleur des boutons de la table (rouge : haut et bas, bleu : gauche et droite). Le jeu se joue chacun pour soi.</summary>
    public enum Team { Red, Blue }

    /// <summary>Le côté de la table/écran où est assis un joueur.</summary>
    public enum PlayerSide { Top, Bottom, Left, Right }

    /// <summary>
    /// Géométrie du plateau, écran posé à plat sur la table cocktail.
    /// Chaque joueur a un repère local : -y pointe vers lui, +x vers SA droite.
    /// Le bouton de gauche (slot 0) correspond donc à la ligne de gauche vue depuis sa place.
    /// Boutons rouges = Haut + Bas, boutons bleus = Gauche + Droite (pas d'équipes : chacun pour soi).
    /// </summary>
    public static class Playfield
    {
        /// <summary>Direction (plan XY) du centre vers le joueur.</summary>
        public static Vector2 Dir(PlayerSide s) => s switch
        {
            PlayerSide.Top => Vector2.up,
            PlayerSide.Bottom => Vector2.down,
            PlayerSide.Right => Vector2.right,
            PlayerSide.Left => Vector2.left,
            _ => Vector2.down
        };

        /// <summary>
        /// Rotation Z (degrés) du repère du joueur, pour qu'un élément soit lisible depuis sa place.
        /// Identique à TableCocktail.Table.ReadingRotation : gauche -90°, droite +90°.
        /// </summary>
        public static float ZRotation(PlayerSide s) => s switch
        {
            PlayerSide.Top => 180f,
            PlayerSide.Bottom => 0f,
            PlayerSide.Left => -90f,
            PlayerSide.Right => 90f,
            _ => 0f
        };

        public static Team TeamOf(PlayerSide s) =>
            (s == PlayerSide.Top || s == PlayerSide.Bottom) ? Team.Red : Team.Blue;

        /// <summary>Place correspondante sur la table cocktail (boutons B0..B11).</summary>
        public static Seat SeatOf(PlayerSide s) => s switch
        {
            PlayerSide.Top => Seat.Top,
            PlayerSide.Bottom => Seat.Bottom,
            PlayerSide.Left => Seat.Left,
            _ => Seat.Right
        };

        /// <summary>
        /// Adversaire visé avec un bouton, vu depuis la place du joueur :
        /// gauche = le voisin de gauche, milieu = celui d'en face, droite = le voisin de droite.
        /// </summary>
        public static PlayerSide TargetForSlot(PlayerSide s, int slot)
        {
            if (slot == 1) return Opposite(s);
            bool left = slot == 0;
            return s switch
            {
                PlayerSide.Bottom => left ? PlayerSide.Left : PlayerSide.Right,
                PlayerSide.Top => left ? PlayerSide.Right : PlayerSide.Left,
                PlayerSide.Left => left ? PlayerSide.Top : PlayerSide.Bottom,
                _ => left ? PlayerSide.Bottom : PlayerSide.Top, // Right
            };
        }

        public static PlayerSide Opposite(PlayerSide s) => s switch
        {
            PlayerSide.Top => PlayerSide.Bottom,
            PlayerSide.Bottom => PlayerSide.Top,
            PlayerSide.Left => PlayerSide.Right,
            _ => PlayerSide.Left
        };

        /// <summary>
        /// Personnage attaché à chaque place (il ne bouge pas), choisi selon la couleur de la place :
        /// bas (or) = poisson-clown, gauche (turquoise) = tortue, droite (rose) = dauphin, haut (lila) = hippocampe.
        /// </summary>
        public static string CharacterName(PlayerSide s) => s switch
        {
            PlayerSide.Bottom => "POISSON-CLOWN",
            PlayerSide.Left => "TORTUE",
            PlayerSide.Right => "DAUPHIN",
            _ => "HIPPOCAMPE",
        };

        /// <summary>Image du personnage dans Resources (sans extension).</summary>
        public static string CharacterImage(PlayerSide s) => s switch
        {
            PlayerSide.Bottom => "Personnages/poisson-clown",
            PlayerSide.Left => "Personnages/tortue",
            PlayerSide.Right => "Personnages/dauphin",
            _ => "Personnages/hippocampe",
        };

        /// <summary>Nom affiché du joueur (panneau, boutique, révélation, fin de partie) : son personnage.</summary>
        public static string ShortName(PlayerSide s) => CharacterName(s);

        /// <summary>
        /// Places utilisées selon le mode : 2 joueurs = gauche + droite (face à face),
        /// 3 joueurs = + bas, 4 joueurs = tout le monde.
        /// </summary>
        public static bool InMode(PlayerSide s, int playerCount) => s switch
        {
            PlayerSide.Left or PlayerSide.Right => true,
            PlayerSide.Bottom => playerCount >= 3,
            _ => playerCount >= 4,
        };
    }

    /// <summary>
    /// Charte graphique du site tempoctopus.jeandon.fr (mêmes couleurs que la charte Canva) :
    /// titres en Archivo Black, textes en Outfit.
    /// </summary>
    public static class Theme
    {
        public static readonly Color Encre = Hex("#1b1630");
        public static readonly Color Prune = Hex("#2c1458");
        public static readonly Color Violet = Hex("#8b5cf6");
        public static readonly Color Lila = Hex("#b99cf5");
        public static readonly Color Corail = Hex("#ff7a68");
        public static readonly Color Or = Hex("#f5b930");
        public static readonly Color Lagon = Hex("#1aa3c0");
        public static readonly Color Blanc = Color.white;

        public static readonly Color RedTeam = Corail;
        public static readonly Color RedTeamLight = Hex("#ffc2b9");
        public static readonly Color BlueTeam = Lagon;
        public static readonly Color BlueTeamLight = Hex("#9be6f4");
        public static readonly Color Sardine = Hex("#c9d2e3");

        /// <summary>Couleur de la pieuvre et du halo central par niveau (violet, orange, rouge).</summary>
        public static Color LevelGlow(int level) => level switch
        {
            2 => Hex("#f59e0b"),
            3 => Hex("#ef4444"),
            _ => Violet
        };

        /// <summary>Une couleur par joueur pour ses bulles et ses lignes (Canva : « chaque joueur a des bulles d'une couleur différente »).</summary>
        public static Color PlayerColor(PlayerSide s) => s switch
        {
            PlayerSide.Top => Lila,
            PlayerSide.Bottom => Or,
            PlayerSide.Left => Hex("#4fd8c8"),
            _ => Hex("#ff8fa3"),
        };

        public static Color TeamColor(Team t) => t == Team.Red ? RedTeam : BlueTeam;
        public static Color TeamLight(Team t) => t == Team.Red ? RedTeamLight : BlueTeamLight;

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        public static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        static Font title, body, bold;
        public static Font Title => title ??= LoadFont("Fonts/ArchivoBlack-400");
        public static Font Body => body ??= LoadFont("Fonts/Outfit-600");
        public static Font Bold => bold ??= LoadFont("Fonts/Outfit-700");

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f == null)
            {
                Debug.LogWarning($"[TempOctopus] Police '{path}' introuvable, police par défaut utilisée.");
                f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return f;
        }
    }
}
