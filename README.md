# XREAL Camera Hands

A Unity Android sample that overlays both hands on the RGB preview from XREAL One Pro with the XREAL Eye accessory. Switch between the original landmark overlay and rigged Unity hands on the same preview. Tracking runs on the Android host with MediaPipe.

## App screenshots

| Original hand overlay | Unity hand overlay |
| --- | --- |
| ![Original purple and cyan landmark overlays on the preview](docs/appshots/old-hand-overlay.png) | ![Skinned purple and cyan Unity hand meshes on the same preview](docs/appshots/unity-hand-overlay.png) |

Both screenshots were rendered in Unity using the app’s actual preview panel, a test image, and simulated hand poses.

## Build and run

1. Install **Unity 6000.0.60f1** with **Android Build Support**, including Android SDK, NDK, and OpenJDK. Use XREAL One Pro with XREAL Eye and a compatible Android host. [XREAL device compatibility](https://docs.xreal.com/XREALDevices/Compatibility)
2. Download **XREAL SDK 3.1.9 Preview**. Extract the Unity package archive and put it in the repository root as `com.xreal.xr.tar.gz`, next to the `Assets` folder. The package manifest resolves that local file. [XREAL SDK and Control Glasses preview downloads](https://docs.xreal.com/release-notes/xreal-sdk-3-1-9-preview)
3. Download the **HandLandmarker (full)** model as `hand_landmarker.task` and place it in `Android/HandTracking/assets/`. Gradle fetches the MediaPipe Tasks Vision Android library during the build. [MediaPipe Hand Landmarker models](https://developers.google.com/edge/mediapipe/solutions/vision/hand_landmarker#models)
4. Open the project in Unity Hub. In **Window → Package Manager**, choose **XR Hands 1.5.0 → Samples → HandVisualizer → Import** so the camera scene can resolve both rigged hand prefabs. Import **TMP Essential Resources** from **Window → TextMeshPro** for the panel labels.
5. Switch the build target to **Android** in **File → Build Profiles**. Choose **Build → XREAL Camera Hand Tracking APK**. This builds the scene at `Assets/Scenes/XrealCameraHands.unity` and writes `Builds/Android/XrealCameraHands.apk` for ARM64.
6. Install the APK with the command below. Attach XREAL Eye, connect the glasses, open **XREAL Camera Hands** in **Control Glasses** or **MyGlasses** on Beam Pro, and grant camera access.

```sh
adb install -r Builds/Android/XrealCameraHands.apk
```

## Try both overlays

- Hold both hands in view. The left hand appears purple and the right hand cyan. Pinch your thumb and index finger to turn the corresponding overlay yellow and show **PINCH**.
- Select **Use Unity Hand Overlay** to draw the skinned hands over the camera image. Select **Use Old Hand Overlay** to restore the landmark-based drawing.
- Move one hand out of view to check that its overlay clears independently. **Hide camera view** hides the image and the selected overlay while tracking continues. **Show camera view** restores them.

## Tracking pipeline

```text
XREAL Eye RGB frames → MediaPipe Hand Landmarker (Android) → Unity C#
                                                       ├─ Original landmark overlay
                                                       ├─ Skinned Unity hand overlay
                                                       └─ XR Hands subsystem (26 poses per tracked hand)
```

MediaPipe returns 21 landmarks per hand. The Unity rig estimates the remaining joints and rotations and publishes a 26-joint pose set for each tracked hand. Depth is estimated relative to the camera preview. The pinch indicator measures thumb-to-index distance.

| Code | Location |
| --- | --- |
| Camera preview, hand overlays, and XR Hands provider | [`Assets/HandTracking/`](Assets/HandTracking/) |
| MediaPipe Android bridge and Gradle integration | [`Android/HandTracking/`](Android/HandTracking/) |
| Camera Hands scene | [`Assets/Scenes/XrealCameraHands.unity`](Assets/Scenes/XrealCameraHands.unity) |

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
