using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Hands;

namespace XrealSamples.HandTracking
{
    internal sealed class RiggedCameraHand
    {
        internal static readonly int JointCount = XRHandJointID.EndMarker.ToIndex();
        internal static readonly int[] LandmarkJoints =
        {
            XRHandJointID.Wrist.ToIndex(),
            XRHandJointID.ThumbMetacarpal.ToIndex(), XRHandJointID.ThumbProximal.ToIndex(), XRHandJointID.ThumbDistal.ToIndex(), XRHandJointID.ThumbTip.ToIndex(),
            XRHandJointID.IndexProximal.ToIndex(), XRHandJointID.IndexIntermediate.ToIndex(), XRHandJointID.IndexDistal.ToIndex(), XRHandJointID.IndexTip.ToIndex(),
            XRHandJointID.MiddleProximal.ToIndex(), XRHandJointID.MiddleIntermediate.ToIndex(), XRHandJointID.MiddleDistal.ToIndex(), XRHandJointID.MiddleTip.ToIndex(),
            XRHandJointID.RingProximal.ToIndex(), XRHandJointID.RingIntermediate.ToIndex(), XRHandJointID.RingDistal.ToIndex(), XRHandJointID.RingTip.ToIndex(),
            XRHandJointID.LittleProximal.ToIndex(), XRHandJointID.LittleIntermediate.ToIndex(), XRHandJointID.LittleDistal.ToIndex(), XRHandJointID.LittleTip.ToIndex()
        };

        private static readonly int Wrist = XRHandJointID.Wrist.ToIndex();
        private static readonly int Palm = XRHandJointID.Palm.ToIndex();
        private static readonly int IndexBase = XRHandJointID.IndexProximal.ToIndex();
        private static readonly int MiddleBase = XRHandJointID.MiddleProximal.ToIndex();
        private static readonly int LittleBase = XRHandJointID.LittleProximal.ToIndex();
        private static readonly int[] Metacarpals =
        {
            XRHandJointID.IndexMetacarpal.ToIndex(), XRHandJointID.MiddleMetacarpal.ToIndex(),
            XRHandJointID.RingMetacarpal.ToIndex(), XRHandJointID.LittleMetacarpal.ToIndex()
        };
        private static readonly int[] Tips =
        {
            XRHandJointID.ThumbTip.ToIndex(), XRHandJointID.IndexTip.ToIndex(), XRHandJointID.MiddleTip.ToIndex(),
            XRHandJointID.RingTip.ToIndex(), XRHandJointID.LittleTip.ToIndex()
        };
        private static readonly Vector3 Light = new Vector3(0.3f, 0.6f, -1f).normalized;

        private readonly GameObject model;
        private readonly SkinnedMeshRenderer renderer;
        private readonly Mesh bakedMesh = new Mesh();
        private readonly Transform origin;
        private readonly Transform[] bones = new Transform[JointCount];
        private readonly Color color;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly Quaternion[] bindCorrection = new Quaternion[JointCount];
        private readonly float[] metacarpalFraction = new float[Metacarpals.Length];
        private readonly MaterialPropertyBlock roomTint = new MaterialPropertyBlock();
        private int[] triangles;
        private int[] triangleOrder;
        private float[] triangleDepth;

        internal readonly Vector3[] Positions = new Vector3[JointCount];
        internal readonly Pose[] Poses = new Pose[JointCount];
        internal Material Material => renderer.sharedMaterial;

        internal RiggedCameraHand(GameObject prefab, Transform origin, Color color)
        {
            this.origin = origin;
            this.color = color;
            model = Object.Instantiate(prefab, origin, false);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            renderer.forceRenderingOff = true;

            var driver = model.GetComponent<XRHandSkeletonDriver>();
            // The camera landmarks drive the rig directly.
            model.GetComponent<XRHandMeshController>().enabled = false;
            driver.enabled = false;
            model.GetComponent<XRHandTrackingEvents>().enabled = false;
            // The mesh controller hides the mesh as soon as it starts, because no XR hand is tracked yet.
            // forceRenderingOff decides visibility from here on.
            renderer.enabled = true;
            var restPositions = new Vector3[JointCount];
            var restRotations = new Quaternion[JointCount];
            foreach (var joint in driver.jointTransformReferences)
            {
                int index = joint.xrHandJointID.ToIndex();
                bones[index] = joint.jointTransform;
                restPositions[index] = origin.InverseTransformPoint(joint.jointTransform.position);
                restRotations[index] = Quaternion.Inverse(origin.rotation) * joint.jointTransform.rotation;
            }

            Vector3 normal = PalmNormal(restPositions);
            for (int i = 0; i < bindCorrection.Length; i++)
                bindCorrection[i] = Quaternion.Inverse(JointFrame(restPositions, i, normal, Quaternion.identity)) * restRotations[i];

            for (int i = 0; i < Metacarpals.Length; i++)
            {
                int index = Metacarpals[i];
                Vector3 wristToKnuckle = restPositions[index + 1] - restPositions[Wrist];
                Vector3 wristToBone = restPositions[index] - restPositions[Wrist];
                metacarpalFraction[i] = wristToKnuckle.sqrMagnitude > 0.000001f
                    ? Mathf.Clamp(Vector3.Dot(wristToBone, wristToKnuckle) / wristToKnuckle.sqrMagnitude, 0.1f, 0.9f)
                    : 0.3f;
            }
        }

        internal void EstimateJointPoses()
        {
            Positions[Palm] = (Positions[Wrist] + Positions[IndexBase] + Positions[MiddleBase] + Positions[LittleBase]) * 0.25f;
            for (int i = 0; i < Metacarpals.Length; i++)
            {
                int index = Metacarpals[i];
                Positions[index] = Vector3.Lerp(Positions[Wrist], Positions[index + 1], metacarpalFraction[i]);
            }

            Vector3 normal = PalmNormal(Positions);
            Quaternion wristFrame = JointFrame(Positions, Wrist, normal, Quaternion.identity);
            for (int i = 0; i < Poses.Length; i++)
            {
                Quaternion frame = JointFrame(Positions, i, normal, wristFrame);
                Poses[i] = new Pose(Positions[i], frame * bindCorrection[i]);
            }
        }

        // Draws the skinned model itself at its joint poses, instead of onto the preview panel.
        internal void ShowInRoom(bool visible, bool isPinching)
        {
            renderer.forceRenderingOff = !visible;
            if (!visible)
                return;

            ApplyPoses();
            renderer.updateWhenOffscreen = true;
            roomTint.SetColor("_Color", isPinching ? new Color(1f, 0.78f, 0.2f) : color);
            renderer.SetPropertyBlock(roomTint);
        }

        internal void AddToOverlay(VertexHelper overlay, Transform preview, Transform view, bool isPinching)
        {
            ApplyPoses();
            renderer.BakeMesh(bakedMesh);
            bakedMesh.GetVertices(vertices);
            bakedMesh.GetNormals(normals);
            if (triangles == null)
            {
                triangles = bakedMesh.triangles;
                triangleOrder = new int[triangles.Length / 3];
                triangleDepth = new float[triangleOrder.Length];
            }

            Matrix4x4 meshToView = view.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Matrix4x4 viewToPreview = preview.worldToLocalMatrix * view.localToWorldMatrix;
            float previewDepth = view.InverseTransformPoint(preview.position).z;
            Color tint = isPinching ? new Color(1f, 0.78f, 0.2f) : color;
            int start = overlay.currentVertCount;
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 vertex = meshToView.MultiplyPoint3x4(vertices[i]);
                vertices[i] = vertex;
                Vector3 projected = viewToPreview.MultiplyPoint3x4(vertex * (previewDepth / Mathf.Max(vertex.z, 0.01f)));
                Vector3 normal = meshToView.MultiplyVector(normals[i]).normalized;
                Color shaded = tint * (0.45f + 0.55f * Mathf.Abs(Vector3.Dot(normal, Light)));
                shaded.a = 1f;
                overlay.AddVert(new Vector3(projected.x, projected.y, 0), shaded, Vector2.zero);
            }

            // Draw far triangles first because UI vertices share the preview plane.
            for (int face = 0; face < triangleOrder.Length; face++)
            {
                int index = face * 3;
                triangleOrder[face] = index;
                triangleDepth[face] = -(vertices[triangles[index]].z + vertices[triangles[index + 1]].z +
                    vertices[triangles[index + 2]].z);
            }
            System.Array.Sort(triangleDepth, triangleOrder);
            foreach (int index in triangleOrder)
                overlay.AddTriangle(start + triangles[index], start + triangles[index + 1], start + triangles[index + 2]);
        }

        private void ApplyPoses()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                Pose pose = Poses[i];
                bones[i].SetPositionAndRotation(origin.TransformPoint(pose.position), origin.rotation * pose.rotation);
            }
        }

        internal void Destroy()
        {
            Object.Destroy(bakedMesh);
            Object.Destroy(model);
        }

        private static Vector3 PalmNormal(Vector3[] joints) =>
            Vector3.Cross(joints[IndexBase] - joints[Wrist], joints[LittleBase] - joints[Wrist]);

        private static Quaternion JointFrame(Vector3[] joints, int index, Vector3 normal, Quaternion fallback)
        {
            Vector3 direction;
            if (index == Wrist || index == Palm)
                direction = joints[MiddleBase] - joints[Wrist];
            else if (System.Array.IndexOf(Tips, index) >= 0)
                direction = joints[index] - joints[index - 1];
            else
                direction = joints[index + 1] - joints[index];

            if (direction.sqrMagnitude < 0.0000001f)
                return fallback;

            Vector3 up = Vector3.ProjectOnPlane(normal, direction);
            if (up.sqrMagnitude < 0.0000001f)
                up = Vector3.ProjectOnPlane(fallback * Vector3.up, direction);
            return up.sqrMagnitude < 0.0000001f ? fallback : Quaternion.LookRotation(direction, up);
        }
    }
}
