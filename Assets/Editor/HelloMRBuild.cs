using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

internal static class HelloMRBuild
{
    private const string Scene = "Assets/Samples/XREAL XR Plugin/3.1.9/Interaction Basics/HelloMR/HelloMR.unity";
    private const string Apk = "Builds/Android/XrealHelloMR6DoF.apk";

    [MenuItem("Build/XREAL HelloMR Android APK")]
    public static void BuildAndroid()
    {
        if (!EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == Scene))
            throw new InvalidOperationException("Enable the XREAL HelloMR scene in the build scene list.");

        BuildScene(Scene, Apk);
    }

    internal static void BuildScene(string scene, string apk)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new InvalidOperationException("Switch the active build target to Android before building.");

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
            throw new FileNotFoundException("The XREAL sample scene could not be found.", scene);

        Directory.CreateDirectory(Path.GetDirectoryName(apk));
        BuildReport report = BuildPipeline.BuildPlayer(
            new[] { scene }, apk, BuildTarget.Android, BuildOptions.None);

        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Android build {report.summary.result}. See the Unity log for details.");

        UnityEngine.Debug.Log($"Android APK built at {report.summary.outputPath}.");
    }
}
