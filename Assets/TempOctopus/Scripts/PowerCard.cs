using System.Collections.Generic;

namespace TempOctopus
{
    /// <summary>
    /// Catalogue des cartes pouvoir distribuées après la phase rythme, selon les points.
    /// (Pour l'instant : données + stub de distribution dans GameDirector. L'effet jouable
    ///  des cartes sera implémenté dans une passe ultérieure.)
    /// </summary>
    public enum PowerCardType
    {
        DoubleFinalScore,      // "Double le score final de ton équipe"
        FloodEnemyPlayer,      // "Rajoute plus de bulles à un membre de l'équipe adverse"
        TeamPlusSix,           // "+6 points pour ton équipe"
        StealThreePoints,      // "Vole 3 points à l'équipe adverse"
        ShieldRound,           // "Bouclier : annule la prochaine carte adverse"
        SlowEnemyBubbles,      // "Ralentit les bulles de l'équipe adverse ce tour"
        SpeedOwnBubbles,       // "Accélère tes bulles mais vaut double points"
        ExtraLaneBonus,        // "Une ligne bonus qui rapporte x2 ce tour"
    }

    public readonly struct PowerCard
    {
        public readonly PowerCardType Type;
        public readonly string Title;
        public readonly string Description;

        public PowerCard(PowerCardType type, string title, string description)
        {
            Type = type; Title = title; Description = description;
        }
    }

    public static class PowerCards
    {
        public static readonly List<PowerCard> All = new()
        {
            new(PowerCardType.DoubleFinalScore, "Double Score",      "Double le score final de ton équipe."),
            new(PowerCardType.FloodEnemyPlayer, "Marée Noire",       "Rajoute plus de bulles à un membre de l'équipe adverse."),
            new(PowerCardType.TeamPlusSix,      "+6 Points",         "+6 points pour ton équipe."),
            new(PowerCardType.StealThreePoints, "Vol d'Encre",       "Vole 3 points à l'équipe adverse."),
            new(PowerCardType.ShieldRound,      "Bouclier",          "Annule la prochaine carte adverse."),
            new(PowerCardType.SlowEnemyBubbles, "Eaux Troubles",     "Ralentit les bulles de l'équipe adverse ce tour."),
            new(PowerCardType.SpeedOwnBubbles,  "Jet d'Encre",       "Accélère tes bulles mais rapporte le double."),
            new(PowerCardType.ExtraLaneBonus,   "Ligne Bonus",       "Une ligne bonus qui rapporte x2 ce tour."),
        };
    }
}
