using UnityEngine;

namespace TempOctopus
{
    /// <summary>Les deux équipes du jeu.</summary>
    public enum Team { Red, Blue }

    /// <summary>Le côté de la table/écran où est assis un joueur.</summary>
    public enum PlayerSide { Top, Bottom, Left, Right }

    /// <summary>
    /// Helpers de géométrie du plateau : direction vers le joueur, axe des lignes,
    /// rotation de la zone (écran posé à plat) et équipe associée à chaque côté.
    /// Équipe ROUGE = Haut + Bas (face à face). Équipe BLEUE = Gauche + Droite (face à face).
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
            _ => Vector2.up
        };

        /// <summary>Axe perpendiculaire le long duquel sont réparties les 3 lignes.</summary>
        public static Vector2 Perp(PlayerSide s) =>
            (s == PlayerSide.Top || s == PlayerSide.Bottom) ? Vector2.right : Vector2.up;

        /// <summary>
        /// Rotation Z (degrés) de la zone pour qu'elle soit lisible depuis la place du joueur,
        /// écran posé à plat sur la table : le joueur du bas lit à l'endroit (0°),
        /// celui d'en face (haut) à l'envers (180°), les côtés à ±90°.
        /// </summary>
        public static float ZRotation(PlayerSide s) => s switch
        {
            PlayerSide.Top => 180f,
            PlayerSide.Bottom => 0f,
            PlayerSide.Right => -90f,
            PlayerSide.Left => 90f,
            _ => 0f
        };

        public static Team TeamOf(PlayerSide s) =>
            (s == PlayerSide.Top || s == PlayerSide.Bottom) ? Team.Red : Team.Blue;
    }
}
