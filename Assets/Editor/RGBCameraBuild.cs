using System;
using System.Collections.Generic;
using System.Linq;
using Unity.XR.XREAL;
using UnityEditor;
using UnityEditor.Build;

internal static class RGBCameraBuild
{
    private const string Scene = "Assets/Samples/XREAL XR Plugin/3.1.9/Camera Features/RGBCameraAndCapture/RGBCameraAndCapture.unity";
    private const string Apk = "Builds/Android/XrealRGBCameraCapture.apk";

    [MenuItem("Build/XREAL RGB Camera Capture APK")]
    public static void BuildAndroid()
    {
        BuildCameraScene(Scene, Apk, "XREAL RGB Camera Capture", "com.xr.samples.rgbcameracapture", "RECORD_AUDIO");
    }

    internal static void BuildCameraScene(
        string scene, string apk, string label, string packageName, params string[] extraPermissions)
    {
#if UNITY_ANDROID
        XREALSettings settings = XREALSettings.GetSettings();
        if (settings == null)
            throw new InvalidOperationException("The XREAL settings asset is missing.");

        string productName = PlayerSettings.productName;
        string applicationId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
        List<string> permissions = settings.AddtionalPermissions;

        try
        {
            PlayerSettings.productName = label;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, packageName);
            settings.AddtionalPermissions = permissions.Union(new[] { "CAMERA" }).Union(extraPermissions).ToList();
            HelloMRBuild.BuildScene(scene, apk);
        }
        finally
        {
            settings.AddtionalPermissions = permissions;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, applicationId);
            PlayerSettings.productName = productName;
            AssetDatabase.SaveAssets();
        }
#else
        throw new InvalidOperationException("Switch the active build target to Android before building.");
#endif
    }
}
