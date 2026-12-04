using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace TableCocktail
{
    /// <summary>Place d'un joueur autour de la table. Le numéro donne aussi ses boutons (place x 3).</summary>
    public enum Seat
    {
        /// <summary>Côté du logo de l'écran, devant le joystick. Boutons B0 B1 B2, rouges.</summary>
        Bottom = 0,
        /// <summary>Boutons B3 B4 B5, bleus.</summary>
        Left = 1,
        /// <summary>En face du joueur du bas. Boutons B6 B7 B8, rouges.</summary>
        Top = 2,
        /// <summary>Boutons B9 B10 B11, bleus.</summary>
        Right = 3,
    }

    /// <summary>
    /// Lecture de la table cocktail, pour n'importe quel jeu.
    ///
    /// La table est un encodeur USB vu comme un joystick : 12 boutons et un joystick de façade.
    /// Numérotation identique à hardwaretester.com/gamepad, de B0 à B11.
    /// Chaque joueur a 3 boutons, numérotés de gauche à droite depuis SA place (slot 0, 1, 2).
    ///
    ///   Table.GetButtonDown(4)                  // le bouton B4 vient d'être pressé
    ///   Table.GetSeatButtonDown(Seat.Top, 0)    // bouton de gauche du joueur du haut (B6)
    ///   Table.JoystickPressed                   // joystick de façade poussé (AXIS 0 = -1)
    ///
    /// Sans table branchée, le clavier peut la remplacer (KeyboardFallback, activé par défaut) :
    ///   bas 1 2 3 · gauche Q W E (A Z E en AZERTY) · haut 7 8 9 · droite U I O · joystick Retour arrière
    /// </summary>
    public static class Table
    {
        public const int ButtonCount = 12;
        public const int SeatCount = 4;
        public const int ButtonsPerSeat = 3;

        /// <summary>Seuil à partir duquel le joystick compte comme poussé.</summary>
        public const float AxisThreshold = 0.5f;

        /// <summary>Le clavier remplace la table (en plus d'elle) pour tester sans la table.</summary>
        public static bool KeyboardFallback = true;

        /// <summary>Touches de secours, dans l'ordre B0 à B11 (positions physiques, comme un clavier QWERTY).</summary>
        public static readonly Key[] FallbackKeys =
        {
            Key.Digit1, Key.Digit2, Key.Digit3,   // bas
            Key.Q, Key.W, Key.E,                  // gauche
            Key.Digit7, Key.Digit8, Key.Digit9,   // haut
            Key.U, Key.I, Key.O,                  // droite
        };

        /// <summary>Touche de secours du joystick de façade.</summary>
        public static Key FallbackJoystickKey = Key.Backspace;

        // ------------------------------------------------------------------ boutons

        /// <summary>Au moins une table (joystick USB) est branchée.</summary>
        public static bool IsConnected => Joystick.all.Count > 0;

        /// <summary>Numéro de bouton (0..11) d'un slot (0 = gauche, 1 = milieu, 2 = droite) d'une place.</summary>
        public static int ButtonOf(Seat seat, int slot) => (int)seat * ButtonsPerSeat + Mathf.Clamp(slot, 0, 2);

        /// <summary>Place qui possède le bouton (0..11).</summary>
        public static Seat SeatOf(int button) => (Seat)(Mathf.Clamp(button, 0, ButtonCount - 1) / ButtonsPerSeat);

        /// <summary>Slot du bouton depuis la place du joueur : 0 = gauche, 1 = milieu, 2 = droite.</summary>
        public static int SlotOf(int button) => Mathf.Clamp(button, 0, ButtonCount - 1) % ButtonsPerSeat;

        public static bool GetButton(int button) => Read(button, 0);
        public static bool GetButtonDown(int button) => Read(button, 1);
        public static bool GetButtonUp(int button) => Read(button, 2);

        public static bool GetSeatButton(Seat seat, int slot) => GetButton(ButtonOf(seat, slot));
        public static bool GetSeatButtonDown(Seat seat, int slot) => GetButtonDown(ButtonOf(seat, slot));
        public static bool GetSeatButtonUp(Seat seat, int slot) => GetButtonUp(ButtonOf(seat, slot));

        /// <summary>Un bouton quelconque vient d'être pressé ; renvoie son numéro, ou -1.</summary>
        public static int AnyButtonDown()
        {
            for (int b = 0; b < ButtonCount; b++) if (GetButtonDown(b)) return b;
            return -1;
        }

        /// <summary>Un bouton quelconque de cette place vient d'être pressé.</summary>
        public static bool AnySeatButtonDown(Seat seat)
        {
            for (int s = 0; s < ButtonsPerSeat; s++) if (GetSeatButtonDown(seat, s)) return true;
            return false;
        }

        // mode : 0 = enfoncé, 1 = vient d'être pressé, 2 = vient d'être relâché
        static bool Read(int button, int mode)
        {
            if (button < 0 || button >= ButtonCount) return false;
            foreach (var j in Joystick.all)
                if (Check(GetControl(j, button), mode)) return true;
            if (KeyboardFallback && Keyboard.current != null)
                return Check(Keyboard.current[FallbackKeys[button]], mode);
            return false;
        }

        static bool Check(ButtonControl c, int mode) =>
            c != null && (mode == 0 ? c.isPressed : mode == 1 ? c.wasPressedThisFrame : c.wasReleasedThisFrame);

        static readonly Dictionary<int, ButtonControl[]> cache = new();

        /// <summary>Contrôle Unity qui correspond au bouton Bx sur un appareil (null si absent).</summary>
        public static ButtonControl GetControl(InputDevice device, int button)
        {
            if (device == null || button < 0 || button >= ButtonCount) return null;
            if (!cache.TryGetValue(device.deviceId, out var arr))
            {
                arr = new ButtonControl[ButtonCount];
                // Boutons nommés "button2", "button3"... (joystick HID) ou "Button 1", "Button 2"... (WebGL).
                foreach (var c in device.allControls)
                {
                    if (c is not ButtonControl bc || c.synthetic || c is AnyKeyControl) continue;
                    var n = c.name.Replace(" ", "").ToLowerInvariant();
                    if (!n.StartsWith("button") || !int.TryParse(n.Substring(6), out int k)) continue;
                    if (k >= 1 && k <= ButtonCount && arr[k - 1] == null) arr[k - 1] = bc;
                }
                // Joystick HID générique : le 1er bouton s'appelle "trigger".
                // En WebGL, "Trigger" est un contrôle synthétique « n'importe quel bouton » (AnyKey) :
                // le prendre pour B0 ferait réagir le bouton gauche du joueur du bas à chaque appui sur la table.
                if (arr[0] == null)
                {
                    var t = device.TryGetChildControl<ButtonControl>("trigger");
                    if (t != null && !t.synthetic && t is not AnyKeyControl) arr[0] = t;
                }
                cache[device.deviceId] = arr;
            }
            return arr[button];
        }

        // ------------------------------------------------------------------ joystick de façade

        /// <summary>Axe du joystick de -1 à 1 (0 = AXIS 0 horizontal, 1 = AXIS 1 vertical).</summary>
        public static float GetAxis(int axis)
        {
            foreach (var j in Joystick.all)
            {
                if (j.stick != null) return axis == 0 ? j.stick.x.ReadValue() : j.stick.y.ReadValue();
                var a = j.TryGetChildControl<AxisControl>(axis == 0 ? "x" : "y");
                if (a != null) return a.ReadValue();
            }
            return 0f;
        }

        static int lastFrame = -1;
        static bool prevJoy, curJoy;

        static void Refresh()
        {
            if (Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            prevJoy = curJoy;
            curJoy = GetAxis(0) <= -AxisThreshold;
            if (!curJoy && KeyboardFallback && Keyboard.current != null)
                curJoy = Keyboard.current[FallbackJoystickKey].isPressed;
        }

        /// <summary>Le joystick de façade est poussé (AXIS 0 = -1).</summary>
        public static bool JoystickHeld { get { Refresh(); return curJoy; } }

        /// <summary>Le joystick vient d'être poussé. Pour un résultat fiable, le lire à chaque frame.</summary>
        public static bool JoystickPressed { get { Refresh(); return curJoy && !prevJoy; } }

        /// <summary>Le joystick vient d'être relâché. Pour un résultat fiable, le lire à chaque frame.</summary>
        public static bool JoystickReleased { get { Refresh(); return !curJoy && prevJoy; } }

        // ------------------------------------------------------------------ infos

        /// <summary>Couleur physique des boutons de la place : rouge (bas, haut) ou bleu (gauche, droite).</summary>
        public static bool IsRed(Seat seat) => seat == Seat.Bottom || seat == Seat.Top;

        public static string SeatName(Seat seat) => seat switch
        {
            Seat.Bottom => "bas",
            Seat.Left => "gauche",
            Seat.Top => "haut",
            _ => "droite",
        };

        public static string SlotName(int slot) => slot switch { 0 => "gauche", 1 => "milieu", _ => "droite" };

        /// <summary>
        /// Rotation (degrés, axe Z) pour qu'un élément affiché soit lisible depuis une place,
        /// l'écran étant posé à plat avec son bas côté joueur du bas.
        /// </summary>
        public static float ReadingRotation(Seat seat) => seat switch
        {
            Seat.Bottom => 0f,
            Seat.Left => -90f,
            Seat.Top => 180f,
            _ => 90f,
        };
    }
}
