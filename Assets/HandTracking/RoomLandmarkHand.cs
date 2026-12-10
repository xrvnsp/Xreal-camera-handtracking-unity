using System.Collections.Generic;
using UnityEngine;

namespace XrealSamples.HandTracking
{
    // The old flat purple and cyan hand, rebuilt from 3D landmarks.
    internal sealed class RoomLandmarkHand
    {
        private static readonly int[] Fingers = { 1, 5, 9, 13, 17 };
        private readonly GameObject host;
        private readonly Mesh mesh = new Mesh();
        private readonly Material material;
        private readonly Color32 color;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();

        internal RoomLandmarkHand(Transform trackingSpace, bool rightHand)
        {
            color = rightHand ? HandLandmarkOverlay.RightTint : HandLandmarkOverlay.LeftTint;
            host = new GameObject(rightHand ? "Old right hand" : "Old left hand", typeof(MeshFilter), typeof(MeshRenderer));
            host.transform.SetParent(trackingSpace, false);
            mesh.MarkDynamic();
            host.GetComponent<MeshFilter>().sharedMesh = mesh;
            // Draw after the panel, which the hands are normally in front of.
            material = new Material(Shader.Find("Sprites/Default")) { renderQueue = 3100 };
            host.GetComponent<MeshRenderer>().sharedMaterial = material;
            host.SetActive(false);
        }

        // points and eye are in tracking space. Pass null to hide the hand.
        internal void Show(Vector3[] points, Vector3 eye, bool pinching)
        {
            host.SetActive(points != null);
            if (points == null)
                return;

            vertices.Clear();
            colors.Clear();
            triangles.Clear();
            Color32 tint = pinching ? HandLandmarkOverlay.PinchTint : color;

            Vector3 across = points[5] - points[17];
            float palmWidth = Mathf.Max(across.magnitude, Vector3.Distance(points[0], points[9]) * 0.55f);
            Vector3 wristOffset = across.normalized * (palmWidth * 0.26f);
            Vector3 center = (points[0] + points[5] + points[9] + points[13] + points[17]) * 0.2f;
            Add(center, tint);
            Add(points[0] - wristOffset, tint);
            Add(points[17], tint);
            Add(points[13], tint);
            Add(points[9], tint);
            Add(points[5], tint);
            Add(points[1], tint);
            Add(points[0] + wristOffset, tint);
            for (int i = 1; i < 7; i++)
                AddTriangle(0, i, i + 1);
            AddTriangle(0, 7, 1);

            foreach (int finger in Fingers)
                AddFinger(points, finger, palmWidth, eye, tint);

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        internal void Destroy()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(host);
        }

        private void AddFinger(Vector3[] points, int finger, float palmWidth, Vector3 eye, Color32 tint)
        {
            int first = vertices.Count;
            Vector3 direction = Vector3.up;
            Vector3 side = Vector3.right;
            float radius = 0;
            for (int joint = 0; joint < 4; joint++)
            {
                Vector3 point = points[finger + joint];
                Vector3 along = points[finger + Mathf.Min(joint + 1, 3)] - points[finger + Mathf.Max(joint - 1, 0)];
                if (along.sqrMagnitude > 0.000001f)
                    direction = along.normalized;
                // Turn each strip to face the viewer so it never looks edge-on.
                Vector3 facing = Vector3.Cross(direction, eye - point);
                if (facing.sqrMagnitude > 0.000001f)
                    side = facing.normalized;

                float baseRadius = palmWidth * (finger == 1 ? 0.16f : finger == 17 ? 0.10f : 0.125f);
                radius = Mathf.Max(0.003f, baseRadius * (1f - joint * 0.15f));
                Add(point - side * radius, tint);
                Add(point + side * radius, tint);
            }
            for (int i = 0; i < 6; i += 2)
            {
                AddTriangle(first + i, first + i + 1, first + i + 2);
                AddTriangle(first + i + 1, first + i + 3, first + i + 2);
            }
            Add(points[finger + 3] + direction * radius * 0.8f, tint);
            AddTriangle(first + 6, first + 7, first + 8);
        }

        private void Add(Vector3 position, Color32 tint)
        {
            vertices.Add(position);
            colors.Add(tint);
        }

        private void AddTriangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
    }
}
