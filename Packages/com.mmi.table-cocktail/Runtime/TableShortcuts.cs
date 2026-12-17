using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace TableCocktail
{
    /// <summary>
    /// Raccourcis du joystick de façade, communs à tous les jeux de la table :
    ///   - maintenir le joystick (2 s par défaut) : quitter le jeu
    ///   - pousser puis relâcher : déclenche onJoystickPush (lancer, pause, retour menu...)
    ///
    /// Un exemplaire est créé automatiquement au démarrage de chaque jeu, pour que l'on puisse
    /// toujours quitter. Pour régler les options, ajoute ce composant dans ta première scène :
    /// celui de la scène est alors utilisé à la place.
    /// </summary>
    public class TableShortcuts : MonoBehaviour
    {
        /// <summary>Mettre à faux dans le code (avant le chargement) pour ne pas créer l'exemplaire automatique.</summary>
        public static bool AutoInstall = true;

        /// <summary>Désactive les raccourcis (ex. : pendant le testeur de boutons).</summary>
        public static bool Suspended;

        [Tooltip("Maintenir le joystick pour quitter le jeu.")]
        public bool quitOnHold = true;

        [Tooltip("Durée de maintien (secondes) pour quitter.")]
        public float holdSeconds = 2f;

        [Tooltip("Scène chargée quand on pousse puis relâche le joystick (vide = aucune).")]
        public string sceneOnPush = "";

        [Tooltip("Appelé quand on pousse puis relâche le joystick (avant le maintien).")]
        public UnityEvent onJoystickPush = new();

        float heldTime;
        bool holdTriggered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (!AutoInstall || FindFirstObjectByType<TableShortcuts>() != null) return;
            var go = new GameObject("TableShortcuts (auto)");
            go.AddComponent<TableShortcuts>();
        }

        void Awake()
        {
            // Un seul exemplaire, gardé d'une scène à l'autre.
            var all = FindObjectsByType<TableShortcuts>(FindObjectsSortMode.None);
            if (all.Length > 1) { Destroy(gameObject); return; }
            DontDestroyOnLoad(gameObject);
        }

        // Une coupure plus courte que ça ne compte pas comme un relâchement :
        // certains navigateurs (Firefox) font clignoter l'axe pendant l'appui (build WebGL).
        const float ReleaseGap = 0.3f;
        float lastHeldAt = -1f;

        void Update()
        {
            if (Table.JoystickHeld) lastHeldAt = Time.unscaledTime;
            bool held = lastHeldAt >= 0f && Time.unscaledTime - lastHeldAt < ReleaseGap;
            if (Suspended) { heldTime = 0f; holdTriggered = false; return; }

            if (held)
            {
                heldTime += Time.unscaledDeltaTime;
                if (quitOnHold && !holdTriggered && heldTime >= holdSeconds)
                {
                    holdTriggered = true;
                    Quit();
                }
            }
            else
            {
                if (heldTime > 0f && !holdTriggered)
                {
                    onJoystickPush.Invoke();
                    if (!string.IsNullOrEmpty(sceneOnPush)) SceneManager.LoadScene(sceneOnPush);
                }
                heldTime = 0f;
                holdTriggered = false;
            }
        }

        /// <summary>Quitte le jeu (ou arrête le mode Play dans l'éditeur).</summary>
        public static void Quit()
        {
            Debug.Log("[Table] Joystick maintenu : fermeture du jeu");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
            // Dans un navigateur, Application.Quit() ne fait rien : on demande au lanceur de revenir au menu.
            TableCocktail_BackToMenu();
#else
            Application.Quit();
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // Plugins/WebGL/TableCocktail.jslib
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void TableCocktail_BackToMenu();
#endif
    }
}
