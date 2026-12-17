using System.Collections.Generic;

namespace TempOctopus
{
    /// <summary>
    /// Les 4 cartes malus du jeu (mêmes cartes que le site tempoctopus.jeandon.fr et le Canva).
    /// Achetées avec les pièces gagnées pendant le rythme, envoyées à un adversaire,
    /// elles s'appliquent pendant son niveau suivant.
    /// </summary>
    public enum MalusType
    {
        EncreNoire,        // la piste de l'adversaire est à moitié cachée
        CourantMarin,      // ses notes arrivent beaucoup plus vite
        MeduseElectrique,  // deux de ses touches sont interchangées
        BancDeSardines,    // de fausses bulles tombent, en toucher une fait perdre 50 points
    }

    public sealed class MalusCard
    {
        public readonly MalusType Type;
        public readonly string Title;
        public readonly string Description;
        /// <summary>Prix en pièces (1 pièce par note réussie).</summary>
        public readonly int Cost;
        /// <summary>Durée de l'effet pendant le niveau suivant (secondes).</summary>
        public readonly float Duration;
        /// <summary>Image de la carte dans Resources (ancienne version, gardée en secours).</summary>
        public readonly string Image;
        /// <summary>Version « je la donne » (« sa piste », « ses bulles »…) : boutique et choix de la cible.</summary>
        public string ImageGive => Image + "-ses";
        /// <summary>Version « je la reçois » (« ta piste », « tes bulles »…) : révélation et petite carte près du score.</summary>
        public string ImageReceive => Image + "-tes";

        public MalusCard(MalusType type, string title, string description, int cost, float duration, string image)
        {
            Type = type; Title = title; Description = description; Cost = cost; Duration = duration; Image = image;
        }
    }

    public static class MalusCards
    {
        /// <summary>Points perdus en touchant une fausse bulle (banc de sardines).</summary>
        public const int SardinePenalty = 50;

        public static readonly List<MalusCard> All = new()
        {
            new(MalusType.EncreNoire,       "Encre noire",       "La piste de l'adversaire est à moitié cachée pendant 6 secondes.",       10, 6f,  "Cards/carte-encre-noire"),
            new(MalusType.CourantMarin,     "Courant marin",     "Ses notes tombent beaucoup plus vite pendant un temps limité.",          15, 8f,  "Cards/carte-courant-marin"),
            new(MalusType.MeduseElectrique, "Méduse électrique", "Deux touches de l'adversaire sont interchangées.",                       20, 10f, "Cards/carte-meduse-electrique"),
            new(MalusType.BancDeSardines,   "Banc de sardines",  "De fausses bulles tombent, en toucher une fait perdre 50 points.",       25, 6f,  "Cards/carte-banc-de-sardines"),
        };

        public static MalusCard Get(MalusType t) => All[(int)t];
    }
}
