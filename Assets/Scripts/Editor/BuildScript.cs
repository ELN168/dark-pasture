#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DarkPasture.Editor
{
    /// <summary>
    /// Custom build entry point for GameCI (headless CI builds).
    /// First generates the gray-box scene from code (BootstrapGrayBox),
    /// then builds the WebGL player. Used via game-ci/unity-builder's
    /// buildMethod input: DarkPasture.Editor.BuildScript.BuildWebGL
    /// </summary>
    public static class BuildScript
    {
        public static void BuildWebGL()
        {
            // Generate Assets/Prefabs + Assets/Scenes/Main.unity from code + register it in Build Settings.
            BootstrapGrayBox.BuildGrayBoxScene();

            // GitHub Pages does not serve .gz files with Content-Encoding: gzip, causing browsers to fail
            // with "Unable to parse Build/WebGL.framework.js.gz"; disable WebGL compression so static hosts serve raw assets.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;

            string[] scenes = { "Assets/Scenes/Main.unity" };
            string outputPath = "build/WebGL";

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception("WebGL build failed: " + report.summary.result);
            }

            Debug.Log("[DarkPasture] WebGL build succeeded: " + outputPath);
        }
    }
}
#endif
