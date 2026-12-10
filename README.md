# XREAL Camera Hands

XREAL One Pro can capture RGB video through XREAL Eye. The XREAL SDK lists hand tracking as unsupported on the One series, even with the RGB camera. I wanted to use my hands in Unity, so I built this sample to add hand tracking with Google’s MediaPipe Hand Landmarker running on the Android host. [XREAL SDK compatibility](https://docs.xreal.com/XREALDevices/Compatibility)

Track both hands, switch between the original landmark overlay and skinned Unity hand meshes on the same camera preview, and use the custom XR Hands provider to read 26 estimated joint poses per hand.

Original author · [xrvn](https://github.com/xrvnsp)

## App screenshots

| Original hand overlay | Unity hand overlay |
| --- | --- |
| ![Original purple and cyan landmark overlays on the preview](docs/appshots/old-hand-overlay.png) | ![Skinned purple and cyan Unity hand meshes on the same preview](docs/appshots/unity-hand-overlay.png) |

Both screenshots were rendered in Unity using the app’s actual preview panel, a test image, and simulated hand poses.

## Build and run

**Build the APK from source.** The build creates `Builds/Android/XrealCameraHands.apk` on your machine. Git ignores `Builds/` and `*.apk`, so a GitHub clone includes the Unity project and screenshots. Run the build before using the install command below.

1. Install **Unity 6000.0.60f1** with **Android Build Support**, including Android SDK, NDK, and OpenJDK. Use XREAL One Pro with XREAL Eye and a compatible Android host. [XREAL device compatibility](https://docs.xreal.com/XREALDevices/Compatibility)
2. Download **XREAL SDK 3.1.9 Preview**. Extract the Unity package archive and put it in the repository root as `com.xreal.xr.tar.gz`, next to the `Assets` folder. The package manifest resolves that local file. [XREAL SDK and Control Glasses preview downloads](https://docs.xreal.com/release-notes/xreal-sdk-3-1-9-preview)
3. Download the **HandLandmarker (full)** model as `hand_landmarker.task` and place it in `Android/HandTracking/assets/`. Gradle fetches the MediaPipe Tasks Vision Android library during the build. [MediaPipe Hand Landmarker models](https://developers.google.com/edge/mediapipe/solutions/vision/hand_landmarker#models)
4. Open the project in Unity Hub. In **Window → Package Manager**, choose **XR Hands 1.5.0 → Samples → HandVisualizer → Import** so the camera scene can resolve both rigged hand prefabs. Import **TMP Essential Resources** from **Window → TextMeshPro** for the panel labels.
5. Switch the build target to **Android** in **File → Build Profiles**. Choose **Build → XREAL Camera Hand Tracking APK**. This builds the scene at `Assets/Scenes/XrealCameraHands.unity` and writes `Builds/Android/XrealCameraHands.apk` for ARM64.
6. Install the APK with the command below. Attach XREAL Eye, connect the glasses, open **XREAL Camera Hands** in **Control Glasses** or **MyGlasses** on Beam Pro, and grant camera access.

```sh
adb install -r Builds/Android/XrealCameraHands.apk
```

Once the dependencies and samples are imported, you can also build from the repository root with the Unity executable on your PATH.

```sh
Unity -batchmode -nographics -quit -projectPath "$PWD" -buildTarget Android \
  -executeMethod CameraHandTrackingBuild.BuildAndroid -logFile CameraHandsBuild.log
```

## Try both overlays

- Hold both hands in view. The left hand appears purple and the right hand cyan. Pinch your thumb and index finger to turn the corresponding overlay yellow and show **PINCH**.
- Select **Use Unity Hand Overlay** to draw the skinned hands over the camera image. Select **Use Old Hand Overlay** to restore the landmark-based drawing.
- Move one hand out of view to check that its overlay clears independently. **Hide camera view** hides the image and the selected overlay while tracking continues. **Show camera view** restores them.

## Developer guide

```text
XREAL Eye RGB frames
  → Unity preview and frame sampling
  → Android Java bridge and MediaPipe Hand Landmarker
  → 21 landmarks per detected hand, with left/right labels
      ├─ Original overlay from normalized image coordinates
      └─ Estimated 26-joint hand poses
          ├─ Skinned Unity hands projected onto the camera preview
          └─ XR Hands subsystem
```

**Why MediaPipe.** The XREAL SDK already delivers RGB frames. The app needs a trained hand-pose model to turn those frames into wrist, knuckle, and fingertip positions. MediaPipe Tasks Vision supplies that model and its Android video inference API. OpenCV is a general-purpose vision library that can prepare images or run a supplied model. This project uses the MediaPipe Android dependency directly. [MediaPipe Hand Landmarker](https://developers.google.com/edge/mediapipe/solutions/vision/hand_landmarker) · [OpenCV](https://opencv.org/about/)

**Frame processing.** Unity passes frames up to 640 pixels wide through the Android Java bridge at intervals of at least 80 ms. A single background worker runs `detectForVideo`. Unity skips submissions while that worker is busy and polls the latest result. The bridge returns one slot per hand with a presence flag and five values per landmark, consisting of image-space X/Y and model-space X/Y/Z.

**Pose and gesture calculation.** The original overlay uses image-space X/Y. The Unity rig uses those coordinates and wrist-relative depth to estimate joint positions near the preview. It adds the palm and four finger metacarpals to the 21 landmarks and derives bone rotations from the joint directions. The rig drives the skinned overlay and supplies 26 poses per hand to the custom XR Hands provider. These poses are relative to the camera preview. Pinch uses the thumb-to-index fingertip distance divided by wrist-to-middle-knuckle distance, with separate thresholds for starting and ending the gesture.

| Entry point | Responsibility |
| --- | --- |
| [`CameraHandTrackingPreview.cs`](Assets/HandTracking/CameraHandTrackingPreview.cs) | Camera input, frame sampling, gesture detection, and overlay selection |
| [`HandLandmarkerBridge.java`](Android/HandTracking/java/com/xreal/samples/handtracking/HandLandmarkerBridge.java) | Android inference and landmark packet encoding |
| [`HandLandmarkOverlay.cs`](Assets/HandTracking/HandLandmarkOverlay.cs) and [`RiggedCameraHand.cs`](Assets/HandTracking/RiggedCameraHand.cs) | Preview drawing, pose estimation, and mesh projection |
| [`CameraHandsSubsystem.cs`](Assets/HandTracking/CameraHandsSubsystem.cs) | Custom XR Hands provider |
| [`CameraHandTrackingBuild.cs`](Assets/Editor/CameraHandTrackingBuild.cs) | Android build entry point and Gradle hook |

## Troubleshooting

- **SDK initialization failed on Samsung Android 16** · Use the matching SDK and Control Glasses previews. Select **Mirrored** under **Settings → Connected devices → Samsung DeX → Connected display**. **Support Multi Resume** is disabled in the included XREAL settings. [XREAL’s Android 16 compatibility instructions](https://docs.xreal.com/release-notes/xreal-sdk-3-1-9-preview#required-samsung-settings)
- **Camera unavailable** · Check that XREAL Eye is attached and camera permission is enabled, then relaunch from Control Glasses.
- **A hand prefab is missing** · Import **HandVisualizer** from XR Hands 1.5.0 and confirm both prefabs resolve in the Camera Hands scene.

## Other build menus

Import **Interaction Basics** or **Camera Features** from the XREAL XR Plugin in Package Manager to use the optional vendor samples. For HelloMR, enable its scene in **Build Profiles → Scene List**. Select the 6DoF mode in the running sample to check positional tracking.

| Build menu | Output |
| --- | --- |
| **XREAL HelloMR Android APK** | `Builds/Android/XrealHelloMR6DoF.apk` |
| **XREAL RGB Camera Capture APK** | `Builds/Android/XrealRGBCameraCapture.apk` |

[XREAL sample catalog](https://docs.xreal.com/Sample%20Code) · [Unity XR Hands provider documentation](https://docs.unity3d.com/Packages/com.unity.xr.hands@1.5/manual/implement-a-provider.html)
