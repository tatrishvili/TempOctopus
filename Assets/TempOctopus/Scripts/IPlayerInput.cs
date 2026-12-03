namespace TempOctopus
{
    /// <summary>
    /// Abstraction d'entrée : 4 joueurs x 3 boutons (lignes 0..2).
    /// Le proto utilise le clavier (KeyboardPlayerInput) ; un futur
    /// HardwarePlayerInput (Arduino / Makey Makey / manettes) implémentera
    /// la même interface sans toucher au reste du jeu.
    /// </summary>
    public interface IPlayerInput
    {
        /// <summary>Vrai uniquement la frame où le bouton (player 0..3, lane 0..2) vient d'être pressé.</summary>
        bool GetLaneDown(int player, int lane);

        /// <summary>Vrai tant que le bouton est maintenu (bulles longues).</summary>
        bool GetLane(int player, int lane);
    }
}
