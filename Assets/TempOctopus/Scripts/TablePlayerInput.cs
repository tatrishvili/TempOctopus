using TableCocktail;

namespace TempOctopus
{
    /// <summary>
    /// Entrées de la vraie table cocktail, via le Table Cocktail Toolkit (com.mmi.table-cocktail).
    /// Le slot 0 est le bouton de GAUCHE vu depuis la place du joueur, comme les lignes à l'écran.
    /// Sans table branchée, le clavier du toolkit la remplace :
    ///   bas 1 2 3 · gauche Q W E (A Z E en AZERTY) · haut 7 8 9 · droite U I O.
    /// </summary>
    public class TablePlayerInput : IPlayerInput
    {
        static readonly PlayerSide[] Order = { PlayerSide.Top, PlayerSide.Bottom, PlayerSide.Left, PlayerSide.Right };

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
