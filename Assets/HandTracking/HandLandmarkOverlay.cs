using UnityEngine;
using UnityEngine.UI;

namespace XrealSamples.HandTracking
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class HandLandmarkOverlay : MaskableGraphic
    {
        private static readonly int[] Fingers = { 1, 5, 9, 13, 17 };
        internal static readonly Color32 LeftTint = new Color32(180, 136, 255, 160);
        internal static readonly Color32 RightTint = new Color32(90, 225, 255, 160);
        internal static readonly Color32 PinchTint = new Color32(255, 211, 91, 200);
        private readonly Vector2[] points = new Vector2[21];
        private Vector2[] left;
        private Vector2[] right;
        private RiggedCameraHand unityLeft;
        private RiggedCameraHand unityRight;
        private Transform view;
        private bool leftPinch;
        private bool rightPinch;

        internal void Show(Vector2[] leftHand, bool leftPinching, Vector2[] rightHand, bool rightPinching)
        {
            left = leftHand;
            right = rightHand;
            unityLeft = unityRight = null;
            leftPinch = leftPinching;
            rightPinch = rightPinching;
            SetVerticesDirty();
        }

        internal void ShowUnity(Transform cameraView, RiggedCameraHand leftHand, bool leftPinching,
            RiggedCameraHand rightHand, bool rightPinching)
        {
            view = cameraView;
            unityLeft = leftHand;
            unityRight = rightHand;
            left = right = null;
            leftPinch = leftPinching;
            rightPinch = rightPinching;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (left != null)
                AddHand(mesh, left, leftPinch ? PinchTint : LeftTint);
            if (right != null)
                AddHand(mesh, right, rightPinch ? PinchTint : RightTint);
            unityLeft?.AddToOverlay(mesh, rectTransform, view, leftPinch);
            unityRight?.AddToOverlay(mesh, rectTransform, view, rightPinch);
        }

        private void AddHand(VertexHelper mesh, Vector2[] landmarks, Color32 tint)
        {
            for (int i = 0; i < points.Length; i++)
                points[i] = ToLocal(landmarks[i]);

            Vector2 across = points[5] - points[17];
            float palmWidth = Mathf.Max(across.magnitude, Vector2.Distance(points[0], points[9]) * 0.55f);
            Vector2 wristOffset = across.normalized * (palmWidth * 0.26f);
            Vector2 center = (points[0] + points[5] + points[9] + points[13] + points[17]) * 0.2f;
            int palm = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            mesh.AddVert(points[0] - wristOffset, tint, Vector2.zero);
            mesh.AddVert(points[17], tint, Vector2.zero);
            mesh.AddVert(points[13], tint, Vector2.zero);
            mesh.AddVert(points[9], tint, Vector2.zero);
            mesh.AddVert(points[5], tint, Vector2.zero);
            mesh.AddVert(points[1], tint, Vector2.zero);
            mesh.AddVert(points[0] + wristOffset, tint, Vector2.zero);
            for (int i = 1; i < 7; i++)
                mesh.AddTriangle(palm, palm + i, palm + i + 1);
            mesh.AddTriangle(palm, palm + 7, palm + 1);

            foreach (int finger in Fingers)
                AddFinger(mesh, finger, palmWidth, tint);
        }

        private void AddFinger(VertexHelper mesh, int finger, float palmWidth, Color32 tint)
        {
            int first = mesh.currentVertCount;
            Vector2 endDirection = Vector2.up;
            float radius = 0;
            for (int joint = 0; joint < 4; joint++)
            {
                int index = finger + joint;
                Vector2 direction = points[finger + Mathf.Min(joint + 1, 3)] -
                                    points[finger + Mathf.Max(joint - 1, 0)];
                if (direction.sqrMagnitude > 0.001f)
                    endDirection = direction.normalized;

                float baseRadius = palmWidth * (finger == 1 ? 0.16f : finger == 17 ? 0.10f : 0.125f);
                radius = Mathf.Max(1.5f, baseRadius * (1f - joint * 0.15f));
                Vector2 normal = new Vector2(-endDirection.y, endDirection.x) * radius;
                mesh.AddVert(points[index] - normal, tint, Vector2.zero);
                mesh.AddVert(points[index] + normal, tint, Vector2.zero);
            }
            for (int i = 0; i < 6; i += 2)
            {
                mesh.AddTriangle(first + i, first + i + 1, first + i + 2);
                mesh.AddTriangle(first + i + 1, first + i + 3, first + i + 2);
            }
            mesh.AddVert(points[finger + 3] + endDirection * radius * 0.8f, tint, Vector2.zero);
            mesh.AddTriangle(first + 6, first + 7, first + 8);
        }

        internal Vector2 ToLocal(Vector2 point)
        {
            Rect bounds = rectTransform.rect;
            return new Vector2(bounds.xMin + point.x * bounds.width, bounds.yMax - point.y * bounds.height);
        }
    }
}
