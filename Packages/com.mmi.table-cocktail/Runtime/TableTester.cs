using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace TableCocktail
{
    /// <summary>
    /// Testeur des boutons de la table : la table vue de dessus avec les 12 boutons (B0 à B11)
    /// et le joystick de façade. Chaque bouton s'allume quand on appuie, compte ses appuis,
    /// et le compteur du haut monte jusqu'à 12/12.
    /// Fonctionne seul (aucune scène ni image à préparer) : il suffit de l'ajouter à un objet.
    /// Quitter : Échap, ou maintenir le joystick 5 secondes. R remet à zéro.
    /// </summary>
    public class TableTester : MonoBehaviour
    {
        [Tooltip("Durée de maintien du joystick (s) pour fermer le testeur.")]
        public float quitHoldSeconds = 5f;

        static readonly Color Red = new(0.95f, 0.25f, 0.28f);
        static readonly Color Blue = new(0.20f, 0.50f, 1f);
        static readonly Color Gold = new(0.96f, 0.73f, 0.19f);
        static readonly Color Bg = new(0.04f, 0.10f, 0.16f);
        static readonly Color Wood = new(0.23f, 0.16f, 0.11f);
        static readonly Color ScreenCol = new(0.02f, 0.27f, 0.32f);

        readonly int[] pressCount = new int[Table.ButtonCount];
        int joystickCount;
        float joystickHeld;
        readonly List<string> log = new();
        Texture2D circle;
        GUIStyle big, mid, small, mono, centered;

        void OnEnable() => TableShortcuts.Suspended = true;
        void OnDisable() => TableShortcuts.Suspended = false;

        void Start()
        {
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Bg; }
            circle = MakeCircle(128);
            Log("Testeur prêt. Appuie sur chaque bouton.");
        }

        void Update()
        {
            for (int b = 0; b < Table.ButtonCount; b++)
            {
                if (!Table.GetButtonDown(b)) continue;
                pressCount[b]++;
                Log($"B{b} : joueur {Table.SeatName(Table.SeatOf(b))}, bouton {Table.SlotName(Table.SlotOf(b))}");
            }

            if (Table.JoystickPressed) { joystickCount++; Log("Joystick poussé (AXIS 0 = -1)"); }
            joystickHeld = Table.JoystickHeld ? joystickHeld + Time.unscaledDeltaTime : 0f;
            if (joystickHeld >= quitHoldSeconds) TableShortcuts.Quit();

            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.rKey.wasPressedThisFrame)
            {
                System.Array.Clear(pressCount, 0, pressCount.Length);
                joystickCount = 0;
                log.Clear();
                Log("Compteurs remis à zéro.");
            }
            if (kb.escapeKey.wasPressedThisFrame) TableShortcuts.Quit();
        }

        void Log(string line)
        {
            log.Insert(0, $"{Time.time,6:0.0}s  {line}");
            if (log.Count > 12) log.RemoveAt(log.Count - 1);
        }

        // ------------------------------------------------------------------ dessin

        void OnGUI()
        {
            if (big == null) BuildStyles();
            // Tout est dessiné dans un repère 1920 x 1080, mis à l'échelle de l'écran.
            float s = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1920 * s) / 2f, (Screen.height - 1080 * s) / 2f, 0),
                                       Quaternion.identity, Vector3.one * s);

            int ok = 0;
            foreach (var c in pressCount) if (c > 0) ok++;
            GUI.Label(new Rect(60, 20, 1100, 60), $"Test des boutons de la table   {ok}/12", big);

            DrawTable(new Rect(60, 90, 1100, 930));
            DrawSidePanel(new Rect(1210, 90, 650, 930));
        }

        void DrawTable(Rect r)
        {
            Fill(r, Wood);
            var scr = new Rect(r.x + 230, r.y + 200, r.width - 460, r.height - 400);
            Fill(scr, ScreenCol);
            GUI.Label(new Rect(scr.x, scr.yMax - 40, scr.width, 30), "bas de l'écran", centered);

            float step = 150f, size = 110f, cx = r.center.x, cy = r.center.y;
            // Placement vu de dessus, joueur du bas en bas de l'image.
            for (int i = 0; i < 3; i++) DrawButton(i, new Vector2(cx + (i - 1) * step, r.yMax - 120), size);   // B0 B1 B2
            for (int i = 0; i < 3; i++) DrawButton(3 + i, new Vector2(r.x + 110, cy + (i - 1) * step), size);  // B3 en haut
            for (int i = 0; i < 3; i++) DrawButton(8 - i, new Vector2(cx + (i - 1) * step, r.y + 100), size);  // B8 B7 B6
            for (int i = 0; i < 3; i++) DrawButton(11 - i, new Vector2(r.xMax - 110, cy + (i - 1) * step), size); // B11 en haut

            DrawJoystick(new Rect(cx - 220, r.yMax - 62, 440, 56));
        }

        void DrawButton(int b, Vector2 c, float size)
        {
            bool down = Table.GetButton(b);
            var col = Table.IsRed(Table.SeatOf(b)) ? Red : Blue;
            var rect = new Rect(c.x - size / 2, c.y - size / 2, size, size);

            if (down) GUI.DrawTexture(new Rect(rect.x - 10, rect.y - 10, size + 20, size + 20), circle);
            GUI.color = down ? col : Color.Lerp(col, Wood, 0.55f);
            GUI.DrawTexture(rect, circle);
            GUI.color = Color.white;

            GUI.Label(new Rect(rect.x, rect.y + size * 0.2f, size, 40), "B" + b, mid);
            GUI.Label(new Rect(rect.x, rect.y + size * 0.55f, size, 30), pressCount[b] > 0 ? $"OK x{pressCount[b]}" : "-", centered);
        }

        void DrawJoystick(Rect box)
        {
            float v = Table.GetAxis(0);
            Fill(box, Table.JoystickHeld ? Gold : new Color(0, 0, 0, 0.35f));
            GUI.Label(new Rect(box.x, box.y + 2, box.width, 26), $"Joystick de façade   AXIS 0 = {v:+0.00;-0.00;0.00}", centered);
            GUI.Label(new Rect(box.x, box.y + 28, box.width, 26),
                joystickCount > 0 ? $"OK, poussé {joystickCount} fois" : "pousse-le vers -1", centered);
        }

        void DrawSidePanel(Rect r)
        {
            Fill(r, new Color(0, 0, 0, 0.35f));
            float x = r.x + 20, w = r.width - 40, y = r.y + 16;

            GUI.Label(new Rect(x, y, w, 34), "Table détectée", mid); y += 40;
            if (Joystick.all.Count == 0)
            {
                GUI.color = Red;
                GUI.Label(new Rect(x, y, w, 60), "Aucune table : branche le câble USB de la table, puis attends 2 secondes.", small);
                GUI.color = Color.white;
                y += 64;
                if (Table.KeyboardFallback)
                {
                    GUI.Label(new Rect(x, y, w, 60), "En attendant, le clavier remplace la table :\nbas 1 2 3 · gauche A Z E · haut 7 8 9 · droite U I O · joystick Retour arrière", mono);
                    y += 56;
                }
                foreach (var d in InputSystem.devices)
                {
                    if (d is Keyboard || d is Mouse) continue;
                    GUI.Label(new Rect(x, y, w, 26), $"Autre appareil : {d.displayName} ({d.layout})", mono); y += 26;
                }
                y += 10;
            }
            foreach (var j in Joystick.all)
            {
                GUI.Label(new Rect(x, y, w, 26), j.displayName, small); y += 28;
                int found = 0;
                for (int b = 0; b < Table.ButtonCount; b++) if (Table.GetControl(j, b) != null) found++;
                GUI.Label(new Rect(x, y, w, 26), $"{found}/12 boutons reconnus · layout {j.layout}", mono); y += 28;

                // Noms Unity des contrôles enfoncés : utile si un bouton ne répond pas.
                var pressed = new List<string>();
                foreach (var c in j.allControls)
                    if (c is ButtonControl bc && bc.isPressed && !(c.parent is StickControl) && !(c.parent is DpadControl))
                        pressed.Add(c.name);
                GUI.Label(new Rect(x, y, w, 26), "Enfoncé maintenant : " + (pressed.Count > 0 ? string.Join(", ", pressed) : "rien"), mono);
                y += 40;
            }

            GUI.Label(new Rect(x, y, w, 34), "Journal", mid); y += 40;
            foreach (var line in log) { GUI.Label(new Rect(x, y, w, 26), line, mono); y += 26; }

            GUI.Label(new Rect(x, r.yMax - 64, w, 56),
                $"R = remettre à zéro · Échap = quitter\nou maintenir le joystick {quitHoldSeconds:0} s pour quitter", small);
        }

        // ------------------------------------------------------------------ utilitaires

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void BuildStyles()
        {
            big = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold };
            mid = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            small = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            mono = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            centered = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            foreach (var st in new[] { big, mid, small, mono, centered }) st.normal.textColor = Color.white;
        }

        static Texture2D MakeCircle(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            float r = n / 2f - 1;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
            t.Apply();
            return t;
        }
    }
}
