using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using Unity.XR.XREAL;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.ProviderImplementation;
using UnityEngine.XR.Interaction.Toolkit.UI;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace XrealSamples.HandTracking
{
    public sealed class CameraHandTrackingPreview : MonoBehaviour
    {
        private const int LandmarkCount = 21;
        private const int HandStride = 1 + LandmarkCount * 5;
        private const int MaxInferenceWidth = 640;
        private const float StaleAfterSeconds = 0.45f;
        private const string NoHand = "Hold both hands in view. Touch thumb and index finger to pinch.";
        [SerializeField] private GameObject leftHandPrefab;
        [SerializeField] private GameObject rightHandPrefab;

        private sealed class TrackedHand
        {
            internal readonly Vector2[] ImagePoints = new Vector2[LandmarkCount];
            internal readonly float[] ModelDepth = new float[LandmarkCount];
            internal RiggedCameraHand Rigged;
            internal bool Present;
            internal bool Pinching;
        }

        private readonly TrackedHand left = new TrackedHand();
        private readonly TrackedHand right = new TrackedHand();
        private RawImage preview;
        private HandLandmarkOverlay overlay;
        private TextMeshProUGUI status;
        private TextMeshProUGUI toggleLabel;
        private TextMeshProUGUI viewToggleLabel;
        private CanvasGroup cameraView;
        private Transform view;
        private Transform trackingOrigin;
        private CameraHandsSubsystem hands;
        private XRHandProviderUtility.SubsystemUpdater handUpdater;
        private XREALRGBCameraTexture source;
        private AndroidJavaObject detector;
        private int[] pixels;
        private float nextInference;
        private float lastResult;
        private float lastFrame;
        private bool permissionGranted;
        private bool useUnityMesh;
        private bool refreshUnityOverlay;
        private Coroutine startingCapture;
        private string fault;

        private void Start()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("The XREAL preview scene needs a MainCamera.");
                enabled = false;
                return;
            }

            var origin = camera.GetComponentInParent<XROrigin>();
            trackingOrigin = origin == null ? camera.transform.root : origin.Origin.transform;
            view = camera.transform;
            left.Rigged = new RiggedCameraHand(leftHandPrefab, trackingOrigin, new Color(0.66f, 0.45f, 1f));
            right.Rigged = new RiggedCameraHand(rightHandPrefab, trackingOrigin, new Color(0.24f, 0.83f, 1f));
            CreatePanel(camera);

#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Camera))
                GrantCameraAccess();
            else
            {
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => GrantCameraAccess();
                callbacks.PermissionDenied += _ => SetFault("Camera access was denied. Allow it in Android app settings.");
                Permission.RequestUserPermission(Permission.Camera, callbacks);
            }
#else
            status.text = "Run the Android APK with XREAL Eye attached.";
#endif
        }

        private void GrantCameraAccess()
        {
            if (this == null || !isActiveAndEnabled)
                return;

            permissionGranted = true;
            if (detector == null)
            {
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    detector = new AndroidJavaObject("com.xreal.samples.handtracking.HandLandmarkerBridge", activity);
                    StartHandSubsystem();
                }
                catch (Exception exception)
                {
                    SetFault("Hand detector failed to start. See Android logcat.");
                    Debug.LogException(exception);
                    return;
                }
            }

            if (startingCapture == null && source == null)
                startingCapture = StartCoroutine(StartCamera());
        }

        private IEnumerator StartCamera()
        {
            status.text = "Waiting for the XREAL Eye camera…";
            var cameraTexture = XREALRGBCameraTexture.CreateSingleton();
            for (int attempt = 0; attempt < 12; attempt++)
            {
                XREALPlugin.SetRGBCameraImageFormat(RGBCameraImageFormat.RGB_888);
                if (cameraTexture.StartCapture())
                {
                    source = cameraTexture;
                    source.OnRGBCameraUpdate += OnCameraFrame;
                    lastFrame = Time.unscaledTime;
                    startingCapture = null;
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }

            startingCapture = null;
            status.text = "Camera unavailable. Attach XREAL Eye and reopen through Control Glasses.";
        }

        private void OnCameraFrame()
        {
            var texture = source.GetRGBFormatTexture();
            if (texture == null)
                return;

            float now = Time.unscaledTime;
            lastFrame = now;
            if (preview.texture != texture)
            {
                preview.texture = texture;
                var fitter = preview.GetComponent<AspectRatioFitter>();
                fitter.aspectRatio = (float)texture.width / texture.height;
            }

            if (detector == null || fault != null || now < nextInference || !detector.Call<bool>("canSubmit"))
                return;

            nextInference = now + 0.08f;
            int width = Mathf.Min(texture.width, MaxInferenceWidth);
            int height = Mathf.Max(1, texture.height * width / texture.width);
            if (pixels == null || pixels.Length != width * height)
                pixels = new int[width * height];

            var rgb = texture.GetRawTextureData<byte>();
            for (int y = 0; y < height; y++)
            {
                int sourceRow = y * texture.height / height * texture.width;
                int targetRow = y * width;
                for (int x = 0; x < width; x++)
                {
                    int offset = (sourceRow + x * texture.width / width) * 3;
                    pixels[targetRow + x] = unchecked((int)0xff000000) |
                        (rgb[offset] << 16) | (rgb[offset + 1] << 8) | rgb[offset + 2];
                }
            }
            detector.Call("submit", pixels, width, height);
        }

        private void Update()
        {
            if (detector == null || fault != null || source == null)
                return;

            string failure = detector.Call<string>("getError");
            if (!string.IsNullOrEmpty(failure))
            {
                SetFault("Hand detection failed. See Android logcat.");
                Debug.LogError(failure);
                return;
            }

            float now = Time.unscaledTime;
            var result = detector.Call<float[]>("poll");
            if (result != null)
            {
                lastResult = now;
                if (result.Length == 2 * HandStride)
                {
                    ReadHand(result, 0, left);
                    ReadHand(result, HandStride, right);
                    RefreshVisuals();
                }
                else
                    ClearHands();
            }

            if (now - lastResult > StaleAfterSeconds)
                ClearHands();

            if (!left.Present && !right.Present)
            {
                status.text = now - lastFrame > 3f ? "Waiting for frames from XREAL Eye…"
                    : preview.texture == null ? "Starting camera preview…"
                    : NoHand;
            }
        }

        private void LateUpdate()
        {
            UpdateRiggedPose(left);
            UpdateRiggedPose(right);
            hands?.SetPreviewHands(left.Present ? left.Rigged.Poses : null, right.Present ? right.Rigged.Poses : null);
            if (useUnityMesh && refreshUnityOverlay)
            {
                overlay.ShowUnity(view, left.Present ? left.Rigged : null, left.Pinching,
                    right.Present ? right.Rigged : null, right.Pinching);
                refreshUnityOverlay = false;
            }
        }

        private void ReadHand(float[] result, int start, TrackedHand hand)
        {
            hand.Present = result[start] == 1f;
            if (!hand.Present)
            {
                hand.Pinching = false;
                return;
            }

            for (int i = 0; i < LandmarkCount; i++)
            {
                int offset = start + 1 + i * 5;
                hand.ImagePoints[i] = new Vector2(result[offset], result[offset + 1]);
                hand.ModelDepth[i] = result[offset + 4];
            }

            float palmLength = Vector3.Distance(ModelPoint(result, start, 0), ModelPoint(result, start, 9));
            float gap = Vector3.Distance(ModelPoint(result, start, 4), ModelPoint(result, start, 8));
            hand.Pinching = palmLength > 0.001f && gap / palmLength < (hand.Pinching ? 0.34f : 0.24f);
        }

        private static Vector3 ModelPoint(float[] result, int start, int landmark)
        {
            int offset = start + 1 + landmark * 5 + 2;
            return new Vector3(result[offset], result[offset + 1], result[offset + 2]);
        }

        private void UpdateRiggedPose(TrackedHand hand)
        {
            if (!hand.Present)
                return;

            var previewTransform = overlay.transform;
            Vector3 cameraPosition = view.position;
            for (int i = 0; i < LandmarkCount; i++)
            {
                Vector2 imagePoint = overlay.ToLocal(hand.ImagePoints[i]);
                Vector3 panelPoint = previewTransform.TransformPoint(imagePoint);
                Vector3 ray = panelPoint - cameraPosition;
                // Keep the rig in front of the preview while preserving model-relative depth.
                float depth = Mathf.Clamp((hand.ModelDepth[i] - hand.ModelDepth[0]) * 0.65f, -0.085f, 0.085f);
                float planeDepth = Vector3.Dot(view.forward, ray);
                Vector3 point = cameraPosition + ray * ((planeDepth - 0.14f + depth) / planeDepth);
                hand.Rigged.Positions[RiggedCameraHand.LandmarkJoints[i]] = trackingOrigin.InverseTransformPoint(point);
            }

            hand.Rigged.EstimateJointPoses();
        }

        private void RefreshVisuals()
        {
            status.text = $"Left: {Describe(left)}     Right: {Describe(right)}";
            refreshUnityOverlay = useUnityMesh;
            if (!useUnityMesh)
                overlay.Show(left.Present ? left.ImagePoints : null, left.Pinching,
                    right.Present ? right.ImagePoints : null, right.Pinching);
        }

        private void ToggleVisualization()
        {
            useUnityMesh = !useUnityMesh;
            toggleLabel.text = useUnityMesh ? "Use Old Hand Overlay" : "Use Unity Hand Overlay";
            RefreshVisuals();
        }

        // Hides the panel without deactivating it, so camera frames and hand poses keep updating.
        private void ToggleCameraView()
        {
            bool show = !cameraView.interactable;
            cameraView.alpha = show ? 1f : 0f;
            cameraView.interactable = show;
            cameraView.blocksRaycasts = show;
            viewToggleLabel.text = show ? "Hide camera view" : "Show camera view";
        }

        private static string Describe(TrackedHand hand) => hand.Present ? hand.Pinching ? "PINCH" : "Open" : "—";

        private void StartHandSubsystem()
        {
            var descriptors = new List<XRHandSubsystemDescriptor>();
            SubsystemManager.GetSubsystemDescriptors(descriptors);
            foreach (var descriptor in descriptors)
            {
                if (descriptor.id != CameraHandsSubsystem.Id)
                    continue;
                hands = (CameraHandsSubsystem)descriptor.Create();
                hands.Start();
                handUpdater = new XRHandProviderUtility.SubsystemUpdater(hands);
                handUpdater.Start();
                break;
            }

            if (hands == null)
                Debug.LogError("The XREAL preview XR Hands provider was not registered.");
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause)
                StopCamera();
            else if (permissionGranted && fault == null && isActiveAndEnabled)
                GrantCameraAccess();
        }

        private void StopCamera()
        {
            if (startingCapture != null)
            {
                StopCoroutine(startingCapture);
                startingCapture = null;
            }
            if (source != null)
            {
                source.OnRGBCameraUpdate -= OnCameraFrame;
                source.StopCapture();
                source = null;
            }
            ClearHands();
        }

        private void SetFault(string message)
        {
            fault = message;
            if (status != null)
                status.text = message;
            ClearHands();
        }

        private void ClearHands()
        {
            if (!left.Present && !right.Present)
                return;
            left.Present = right.Present = false;
            left.Pinching = right.Pinching = false;
            overlay?.Show(null, false, null, false);
            hands?.SetPreviewHands(null, null);
        }

        private void OnDestroy()
        {
            StopCamera();
            handUpdater?.Stop();
            hands?.Stop();
            hands?.Destroy();
            left.Rigged?.Destroy();
            right.Rigged?.Destroy();
            detector?.Call("close");
            detector?.Dispose();
        }

        private void CreatePanel(Camera camera)
        {
            var panel = new GameObject("Camera hand preview", typeof(RectTransform), typeof(Canvas),
                typeof(TrackedDeviceGraphicRaycaster), typeof(GraphicRaycaster));
            var panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(camera.transform, false);
            panelRect.localPosition = new Vector3(0, 0, 1.5f);
            panelRect.localScale = Vector3.one * 0.0012f;
            panelRect.sizeDelta = new Vector2(760, 620);

            var canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;

            var content = new GameObject("Camera view", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            Size(content.transform, panelRect, panelRect.sizeDelta, 0);
            content.GetComponent<Image>().color = new Color(0.025f, 0.075f, 0.095f);
            cameraView = content.GetComponent<CanvasGroup>();
            var rect = (RectTransform)content.transform;

            MakeLabel(rect, "XREAL Eye hand tracking", 34, 267);
            status = MakeLabel(rect, "Starting…", 24, -209);
            toggleLabel = MakeButton(rect, "Use Unity Hand Overlay", -175, ToggleVisualization);
            // Outside the camera view, so it stays visible and can bring the view back.
            viewToggleLabel = MakeButton(panelRect, "Hide camera view", 175, ToggleCameraView);

            var viewport = new GameObject("Video area", typeof(RectTransform));
            Size(viewport.transform, rect, new Vector2(700, 388), 27);
            var previewObject = new GameObject(
                "Camera image", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter), typeof(RectMask2D));
            Size(previewObject.transform, viewport.transform, new Vector2(700, 405), 0);
            var fitter = previewObject.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;
            preview = previewObject.GetComponent<RawImage>();
            preview.uvRect = new Rect(0, 1, 1, -1);

            var overlayObject = new GameObject("Hand meshes", typeof(RectTransform), typeof(HandLandmarkOverlay));
            var overlayRect = (RectTransform)overlayObject.transform;
            overlayRect.SetParent(preview.transform, false);
            overlayRect.anchorMin = Vector2.zero;
            overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = Vector2.zero;
            overlayRect.offsetMax = Vector2.zero;
            overlay = overlayObject.GetComponent<HandLandmarkOverlay>();
            overlay.raycastTarget = false;
        }

        private static TextMeshProUGUI MakeButton(Transform parent, string message, float x, UnityAction onClick)
        {
            var buttonObject = new GameObject(message, typeof(RectTransform), typeof(Image), typeof(Button));
            Size(buttonObject.transform, parent, new Vector2(330, 54), -267, x);
            var background = buttonObject.GetComponent<Image>();
            background.color = new Color(0.10f, 0.31f, 0.40f);
            var button = buttonObject.GetComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(onClick);
            var label = MakeLabel(buttonObject.transform, message, 26, 0);
            label.rectTransform.sizeDelta = new Vector2(320, 54);
            return label;
        }

        private static TextMeshProUGUI MakeLabel(Transform parent, string message, int size, float y)
        {
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            Size(label.transform, parent, new Vector2(710, 64), y);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.text = message;
            text.fontSize = size;
            text.color = new Color(0.81f, 0.97f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private static void Size(Transform child, Transform parent, Vector2 size, float y, float x = 0)
        {
            var rect = (RectTransform)child;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(x, y);
        }
    }
}
