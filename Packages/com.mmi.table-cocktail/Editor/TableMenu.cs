using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TableCocktail.EditorTools
{
    /// <summary>Menu « Table Cocktail » dans la barre de menus de Unity.</summary>
    public static class TableMenu
    {
        const string SceneFolder = "Assets/TableCocktail";
        const string ScenePath = SceneFolder + "/TableTester.unity";
        const string BuildPath = "Builds/TableTester/TableTester.exe";

        [MenuItem("Table Cocktail/Ouvrir le testeur de boutons", priority = 0)]
        static void OpenTester()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureTesterScene();
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Table Cocktail/Construire le testeur (.exe Windows)", priority = 1)]
        static void BuildTester()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureTesterScene();

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Table] Testeur construit : " + Path.GetFullPath(BuildPath));
                EditorUtility.RevealInFinder(BuildPath);
            }
            else
            {
                Debug.LogError("[Table] Échec de la construction du testeur : " + report.summary.result +
                               ". Vérifie que le module « Windows Build Support » est installé dans Unity Hub.");
            }
        }

        [MenuItem("Table Cocktail/Ajouter les raccourcis du joystick à la scène", priority = 20)]
        static void AddShortcuts()
        {
            if (Object.FindFirstObjectByType<TableShortcuts>() != null)
            {
                Debug.Log("[Table] La scène a déjà un TableShortcuts.");
                return;
            }
            var go = new GameObject("TableShortcuts");
            go.AddComponent<TableShortcuts>();
            Undo.RegisterCreatedObjectUndo(go, "Ajouter TableShortcuts");
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
        }

        static void EnsureTesterScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(SceneFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.10f, 0.16f);
            cam.orthographic = true;
            new GameObject("TableTester").AddComponent<TableTester>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[Table] Scène du testeur créée : " + ScenePath);
        }
    }
}
