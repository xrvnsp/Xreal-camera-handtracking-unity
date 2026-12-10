using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Hands;
using XrealSamples.HandTracking;

internal sealed class CameraHandTrackingBuild : IPostGenerateGradleAndroidProject
{
    private const string Scene = "Assets/Scenes/XrealCameraHands.unity";
    private const string Apk = "Builds/Android/XrealCameraHands.apk";
    private const string Package = "com.xr.samples.camerahands";
    private const string GradleSource = "Android/HandTracking";
    private const string HandPrefabs = "Assets/Samples/XR Hands/1.5.0/HandVisualizer/Prefabs";
    private const string BlockStart = "// Begin XREAL camera hands dependencies";
    private const string BlockEnd = "// End XREAL camera hands dependencies";

    public int callbackOrder => 10;

    [MenuItem("Build/XREAL Camera Hand Tracking APK")]
    public static void BuildAndroid()
    {
        if (!File.Exists(Path.Combine(GradleSource, "assets", "hand_landmarker.task")))
            throw new FileNotFoundException("The MediaPipe Hand Landmarker model is missing.");

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
            CreateScene();

        if (Application.isBatchMode)
            ValidateHandVisuals();

        string version = PlayerSettings.bundleVersion;
        int versionCode = PlayerSettings.Android.bundleVersionCode;
        try
        {
            PlayerSettings.bundleVersion = "0.3";
            PlayerSettings.Android.bundleVersionCode = 3;
            RGBCameraBuild.BuildCameraScene(Scene, Apk, "XREAL Camera Hands", Package);
        }
        finally
        {
            PlayerSettings.bundleVersion = version;
            PlayerSettings.Android.bundleVersionCode = versionCode;
        }
    }

    private static void ValidateHandVisuals()
    {
        var scene = EditorSceneManager.OpenScene(Scene);
        var preview = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<CameraHandTrackingPreview>(true)).Single();
        var bindings = new SerializedObject(preview);
        foreach (string property in new[] { "leftHandPrefab", "rightHandPrefab" })
        {
            var prefab = bindings.FindProperty(property).objectReferenceValue as GameObject;
            var driver = prefab != null ? prefab.GetComponent<XRHandSkeletonDriver>() : null;
            var mesh = prefab != null ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true)?.sharedMesh : null;
            if (driver == null || mesh == null || mesh.vertexCount == 0 ||
                driver.jointTransformReferences.Where(joint => joint.jointTransform != null)
                    .Select(joint => joint.xrHandJointID).Distinct().Count() != XRHandJointID.EndMarker.ToIndex())
                throw new BuildFailedException($"The scene's {property} needs a skinned mesh and all XR Hands joints.");
        }
    }

    private static void CreateScene()
    {
        bool additive = !Application.isBatchMode;
        var scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        try
        {
            const string rigPath = "Packages/com.xreal.xr/Runtime/Prefabs/XR Interaction Setup.prefab";
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(rigPath);
            if (rig == null)
                throw new FileNotFoundException("The XREAL XR rig prefab is missing.", rigPath);

            PrefabUtility.InstantiatePrefab(rig, scene);
            var controller = new GameObject("Camera Hand Tracking", typeof(CameraHandTrackingPreview));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(controller, scene);
            var bindings = new SerializedObject(controller.GetComponent<CameraHandTrackingPreview>());
            bindings.FindProperty("leftHandPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>($"{HandPrefabs}/Left Hand Tracking.prefab");
            bindings.FindProperty("rightHandPrefab").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<GameObject>($"{HandPrefabs}/Right Hand Tracking.prefab");
            bindings.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, Scene))
                throw new InvalidOperationException("Could not save the hand tracking scene.");
        }
        finally
        {
            if (additive)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        string gradleFile = Path.Combine(path, "build.gradle");
        string original = File.ReadAllText(gradleFile);
        string markerBlock = $@"\r?\n{Regex.Escape(BlockStart)}[\s\S]*?{Regex.Escape(BlockEnd)}\r?\n";
        string content = Regex.Replace(original, markerBlock, "");
        if (PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) == Package)
        {
            string source = Path.GetFullPath(GradleSource).Replace('\\', '/').Replace("'", "\\'");
            content += $"\n{BlockStart}\next.xrealHandTrackingSource = file('{source}')\n" +
                       $"apply from: new File(xrealHandTrackingSource, 'dependencies.gradle')\n{BlockEnd}\n";
        }

        if (content != original)
            File.WriteAllText(gradleFile, content);
    }
}
