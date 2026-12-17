using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build WebGL de TempOctopus, prêt pour le lanceur de la table cocktail.
///   Menu : TempOctopus > Build WebGL
///   Ligne de commande :
///     Unity.exe -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod WebGLBuilder.Build
/// Résultat dans Builds/WebGL (index.html + Build/ + TemplateData/).
/// </summary>
public static class WebGLBuilder
{
    public const string OutputDir = "Builds/WebGL";

    [MenuItem("TempOctopus/Build WebGL")]
    public static void Build()
    {
        // Gzip + décompression dans le navigateur : marche sur n'importe quel serveur
        // (lanceur Python, GitHub Pages...) sans en-têtes HTTP spéciaux.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.template = "PROJECT:TableCocktail";

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });

        var s = report.summary;
        Debug.Log($"[WebGLBuilder] {s.result} : {s.outputPath}, {s.totalSize / (1024 * 1024)} Mo, {s.totalErrors} erreurs, {s.totalTime}");
        if (Application.isBatchMode)
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }
}
