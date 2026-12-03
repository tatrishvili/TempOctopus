using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TempOctopus
{
    /// <summary>
    /// Implémentation clavier de l'abstraction d'entrée (proto, en attendant le hardware).
    /// Mapping par défaut (modifiable dans l'Inspector) :
    ///   P0 Haut  (Rouge) : 1 2 3
    ///   P1 Bas   (Rouge) : Numpad 1 2 3
    ///   P2 Gauche(Bleue) : Q W E
    ///   P3 Droite(Bleue) : U I O
    /// Les touches sont lues par position physique (Input System), donc indépendantes de la langue du clavier.
    /// </summary>
    public class KeyboardPlayerInput : MonoBehaviour, IPlayerInput
    {
        [Serializable]
        public struct PlayerKeys
        {
            public Key lane0;
            public Key lane1;
            public Key lane2;
            public Key Get(int lane) => lane == 0 ? lane0 : lane == 1 ? lane1 : lane2;
        }

        [Tooltip("Index 0=Haut, 1=Bas, 2=Gauche, 3=Droite")]
        public PlayerKeys[] players = new PlayerKeys[4];

        void Reset() => SetDefaults();

        public void SetDefaults()
        {
            players = new PlayerKeys[4];
            players[0] = new PlayerKeys { lane0 = Key.Digit1, lane1 = Key.Digit2, lane2 = Key.Digit3 };   // Haut / Rouge
            players[1] = new PlayerKeys { lane0 = Key.Numpad1, lane1 = Key.Numpad2, lane2 = Key.Numpad3 }; // Bas / Rouge
            players[2] = new PlayerKeys { lane0 = Key.Q, lane1 = Key.W, lane2 = Key.E };                   // Gauche / Bleue
            players[3] = new PlayerKeys { lane0 = Key.U, lane1 = Key.I, lane2 = Key.O };                   // Droite / Bleue
        }

        public bool GetLaneDown(int player, int lane)
        {
            if (player < 0 || player >= players.Length) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = players[player].Get(lane);
            if (key == Key.None) return false;
            var ctrl = kb[key];
            return ctrl != null && ctrl.wasPressedThisFrame;
        }

        public bool GetLane(int player, int lane)
        {
            if (player < 0 || player >= players.Length) return false;
            var kb = Keyboard.current;
            if (kb == null) return false;
            var key = players[player].Get(lane);
            if (key == Key.None) return false;
            var ctrl = kb[key];
            return ctrl != null && ctrl.isPressed;
        }
    }
}
