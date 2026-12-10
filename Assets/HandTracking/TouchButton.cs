using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace XrealSamples.HandTracking
{
    // A round 3D button within arm's reach, pressed with either index fingertip.
    internal sealed class TouchButton
    {
        private const float Radius = 0.04f;
        // How close a fingertip must get. Distance from the camera is the least accurate
        // direction with one camera, so depth is the most forgiving.
        private const float TouchRadius = 0.05f;
        private const float TouchDepth = 0.06f;
        private const float Cooldown = 0.8f;
        private const float TooFar = 0.9f;
        private static readonly Color Idle = new Color(0.08f, 0.48f, 0.68f);
        private static readonly Color Near = new Color(0.25f, 0.75f, 0.95f);
        private static readonly Color Pressed = new Color(0.95f, 0.65f, 0.1f);

        private readonly Transform root;
        private readonly Transform cap;
        private readonly Mesh disc;
        private readonly Material baseMaterial;
        private readonly Material capMaterial;
        private readonly TextMeshPro label;
        private bool armed = true;
        private float readyAt;
        private float flashUntil;

        internal Vector3 Position => root.position;

        internal TouchButton(Transform trackingSpace, Material litMaterial)
        {
            root = new GameObject("Touch button").transform;
            root.SetParent(trackingSpace, false);
            disc = CreateDisc(40);
            baseMaterial = new Material(litMaterial) { color = new Color(0.05f, 0.16f, 0.22f), mainTexture = null };
            capMaterial = new Material(litMaterial) { color = Idle, mainTexture = null };
            CreatePart("Base", baseMaterial, 0.014f, Radius * 1.25f, 0.008f);
            cap = CreatePart("Cap", capMaterial, 0f, Radius, 0.018f);

            label = new GameObject("Label", typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            label.transform.SetParent(cap.parent, false);
            label.rectTransform.sizeDelta = new Vector2(0.075f, 0.05f);
            label.fontSize = 0.16f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            SetLabel(false);
            root.gameObject.SetActive(false);
        }

        // The label names what a press switches to.
        internal void SetLabel(bool showingNewHands) => label.text = showingNewHands ? "Old\nhands" : "New\nhands";

        // Beside the panel, to the right and above where hands usually rest, so it is not pressed by accident.
        internal void PlaceNear(Transform head)
        {
            Vector3 forward = Flat(head.forward);
            Vector3 position = head.position + forward * 0.42f + Vector3.Cross(Vector3.up, forward) * 0.17f +
                               Vector3.down * 0.02f;
            root.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position, Vector3.up));
            root.gameObject.SetActive(true);
        }

        // Fingertips are world positions, or null when that hand is not tracked.
        // Returns true on the frame the button is pressed.
        internal bool Check(Transform head, Vector3? leftTip, Vector3? rightTip)
        {
            if (!root.gameObject.activeSelf)
                return false;

            // Follow along if the viewer walks away or turns their back.
            Vector3 toButton = root.position - head.position;
            if (toButton.magnitude > TooFar || Vector3.Dot(Flat(head.forward), Flat(toButton)) < -0.2f)
                PlaceNear(head);

            float now = Time.unscaledTime;
            bool pressed = false;
            if (Within(leftTip, 1f) || Within(rightTip, 1f))
            {
                pressed = armed && now >= readyAt;
                if (pressed)
                {
                    armed = false;
                    readyAt = now + Cooldown;
                    flashUntil = now + 0.35f;
                }
            }
            else if (!Within(leftTip, 1.4f) && !Within(rightTip, 1.4f))
                armed = true; // The finger has to pull away before it can press again.

            bool flashing = now < flashUntil;
            capMaterial.color = flashing ? Pressed : Within(leftTip, 2f) || Within(rightTip, 2f) ? Near : Idle;
            float sink = flashing ? 0.008f : 0f;
            cap.localPosition = new Vector3(0, 0, sink);
            label.transform.localPosition = new Vector3(0, 0, sink - 0.0105f);
            return pressed;
        }

        internal void Destroy()
        {
            Object.Destroy(disc);
            Object.Destroy(baseMaterial);
            Object.Destroy(capMaterial);
            Object.Destroy(root.gameObject);
        }

        private bool Within(Vector3? tip, float scale)
        {
            if (!tip.HasValue)
                return false;
            Vector3 local = root.InverseTransformPoint(tip.Value);
            return new Vector2(local.x, local.y).magnitude < TouchRadius * scale &&
                   Mathf.Abs(local.z) < TouchDepth * scale;
        }

        private static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0;
            return direction.sqrMagnitude < 0.0001f ? Vector3.forward : direction.normalized;
        }

        private Transform CreatePart(string name, Material material, float z, float radius, float depth)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.GetComponent<MeshFilter>().sharedMesh = disc;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            part.transform.SetParent(root, false);
            part.transform.localPosition = new Vector3(0, 0, z);
            part.transform.localScale = new Vector3(radius, radius, depth);
            return part.transform;
        }

        // A cylinder of radius 1 and depth 1, with its front face toward negative z.
        private static Mesh CreateDisc(int segments)
        {
            var vertices = new List<Vector3> { new Vector3(0, 0, -0.5f) };
            var normals = new List<Vector3> { Vector3.back };
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var edge = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                vertices.Add(edge + Vector3.back * 0.5f);
                normals.Add(Vector3.back);
                vertices.Add(edge + Vector3.back * 0.5f);
                normals.Add(edge);
                vertices.Add(edge + Vector3.forward * 0.5f);
                normals.Add(edge);
            }
            for (int i = 0; i < segments; i++)
            {
                int here = 1 + i * 3;
                int next = here + 3;
                triangles.AddRange(new[] { 0, next, here });
                triangles.AddRange(new[] { next + 1, next + 2, here + 2 });
                triangles.AddRange(new[] { next + 1, here + 2, here + 1 });
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
