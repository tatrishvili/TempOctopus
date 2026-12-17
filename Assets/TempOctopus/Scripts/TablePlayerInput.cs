using TableCocktail;
using UnityEngine.InputSystem;

namespace TempOctopus
{
    /// <summary>
    /// Entrées de la vraie table cocktail, via le Table Cocktail Toolkit (com.mmi.table-cocktail).
    /// Le slot 0 est le bouton de GAUCHE vu depuis la place du joueur, comme les lignes à l'écran.
    /// Sans table branchée, le clavier la remplace (touches lues par position, AZERTY ou QWERTY) :
    ///   bas 1 2 3 · gauche A Z E (Q W E en QWERTY) · haut V B N · droite U I O.
    /// </summary>
    public class TablePlayerInput : IPlayerInput
    {
        static readonly PlayerSide[] Order = { PlayerSide.Top, PlayerSide.Bottom, PlayerSide.Left, PlayerSide.Right };

        /// <summary>
        /// Le toolkit met le joueur du haut sur 7 8 9 : on le passe sur V B N, plus facile à trouver
        /// sur un clavier sans pavé numérique et bien séparé des autres joueurs (boutons B6 à B8).
        /// </summary>
        static TablePlayerInput()
        {
            Table.FallbackKeys[6] = Key.V;
            Table.FallbackKeys[7] = Key.B;
            Table.FallbackKeys[8] = Key.N;
        }

        public bool GetLaneDown(int player, int lane)
        {
            if (player < 0 || player >= Order.Length || lane < 0 || lane > 2) return false;
            return Table.GetSeatButtonDown(Playfield.SeatOf(Order[player]), lane);
        }

        public bool GetLane(int player, int lane)
        {
            if (player < 0 || player >= Order.Length || lane < 0 || lane > 2) return false;
            return Table.GetSeatButton(Playfield.SeatOf(Order[player]), lane);
        }
    }
}
