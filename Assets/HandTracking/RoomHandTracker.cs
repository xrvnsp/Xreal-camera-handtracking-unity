using Unity.XR.XREAL;
using UnityEngine;

namespace XrealSamples.HandTracking
{
    // Places both hands in the room and draws them in the old or new style.
    internal sealed class RoomHandTracker
    {
        private const int LandmarkCount = 21;
        private const float Smoothing = 22f;
        private const float SnapDistance = 0.15f;

        private sealed class Hand
        {
            internal readonly Vector3[] CameraPoints = new Vector3[LandmarkCount];
            internal readonly Vector3[] Target = new Vector3[LandmarkCount];
            internal readonly Vector3[] Shown = new Vector3[LandmarkCount];
            internal RoomLandmarkHand OldStyle;
            internal bool Placed;
            internal bool Snap;
        }

        private readonly Transform head;
        private readonly Transform trackingSpace;
        private readonly Hand[] hands = new Hand[2];
        private readonly float[] rawHeadPose = new float[16];
        private readonly GameObject light;
        private Pose frameCamera;
        private Pose cameraFromHead = Pose.identity;
        private Vector2 focalLength;
        private Vector2 principalPoint;
        private Vector2Int imageSize;

        internal bool Calibrated { get; private set; }

        internal RoomHandTracker(Transform head, Transform trackingSpace)
        {
            this.head = head;
            this.trackingSpace = trackingSpace;
            hands[0] = new Hand { OldStyle = new RoomLandmarkHand(trackingSpace, false) };
            hands[1] = new Hand { OldStyle = new RoomLandmarkHand(trackingSpace, true) };

            // The new hand models use a lit material.
            light = new GameObject("Hand light", typeof(Light));
            light.transform.SetParent(head, false);
            light.transform.localRotation = Quaternion.Euler(30f, -20f, 0f);
            var source = light.GetComponent<Light>();
            source.type = LightType.Directional;
            source.intensity = 1.1f;
        }

        // Remember where the camera was when this frame was taken, so a head turn during detection
        // does not drag the hands with it.
        internal void CaptureFrame(ulong timestamp)
        {
            if (!Calibrated)
                Calibrated = TryReadCalibration();

            var headPose = new Pose(head.localPosition, head.localRotation);
            if (XREALPlugin.GetHeadPoseAtTime(timestamp, rawHeadPose) &&
                HandPlacement.TryReadHeadPose(rawHeadPose, out Pose atCapture) &&
                Vector3.Distance(atCapture.position, headPose.position) < 0.5f)
                headPose = atCapture;

            frameCamera = new Pose(headPose.position + headPose.rotation * cameraFromHead.position,
                headPose.rotation * cameraFromHead.rotation);
        }

        // side is 0 for the left hand and 1 for the right.
        internal void Place(int side, bool present, Vector2[] image, Vector3[] model)
        {
            Hand hand = hands[side];
            if (!present || !Calibrated || !HandPlacement.TryPlace(
                    image, model, focalLength, principalPoint, imageSize, hand.CameraPoints))
            {
                hand.Placed = false;
                return;
            }

            for (int i = 0; i < LandmarkCount; i++)
                hand.Target[i] = frameCamera.position + frameCamera.rotation * hand.CameraPoints[i];
            hand.Snap |= !hand.Placed;
            hand.Placed = true;
        }

        // Returns true when the hand has a position, and so has joint poses worth publishing.
        internal bool Draw(int side, RiggedCameraHand rigged, bool present, bool pinching, bool newStyle)
        {
            Hand hand = hands[side];
            hand.Placed &= present;
            if (hand.Placed)
            {
                bool snap = hand.Snap || Vector3.Distance(hand.Shown[0], hand.Target[0]) > SnapDistance;
                float blend = snap ? 1f : 1f - Mathf.Exp(-Smoothing * Time.unscaledDeltaTime);
                hand.Snap = false;
                for (int i = 0; i < LandmarkCount; i++)
                {
                    hand.Shown[i] = Vector3.Lerp(hand.Shown[i], hand.Target[i], blend);
                    rigged.Positions[RiggedCameraHand.LandmarkJoints[i]] = hand.Shown[i];
                }
                rigged.EstimateJointPoses();
            }

            rigged.ShowInRoom(hand.Placed && newStyle, pinching);
            hand.OldStyle.Show(hand.Placed && !newStyle ? hand.Shown : null, head.localPosition, pinching);
            return hand.Placed;
        }

        // World position of the index fingertip, or null when that hand is not placed.
        internal Vector3? IndexTip(int side) =>
            hands[side].Placed ? trackingSpace.TransformPoint(hands[side].Shown[8]) : (Vector3?)null;

        internal void Destroy()
        {
            foreach (Hand hand in hands)
                hand.OldStyle.Destroy();
            Object.Destroy(light);
        }

        private bool TryReadCalibration()
        {
            const XREALComponent camera = XREALComponent.XREAL_COMPONENT_RGB_CAMERA;
            Vector2Int size = Vector2Int.zero;
            Vector2 focal = Vector2.zero;
            Vector2 principal = Vector2.zero;
            Pose offset = Pose.identity;
            if (!XREALPlugin.GetDeviceResolution(camera, ref size) ||
                !XREALPlugin.GetCameraIntrinsic(camera, ref focal, ref principal) ||
                !XREALPlugin.GetDevicePoseFromHead(camera, ref offset) ||
                size.x <= 0 || size.y <= 0 || focal.x <= 0 || focal.y <= 0)
                return false;

            imageSize = size;
            focalLength = focal;
            principalPoint = principal;
            cameraFromHead = offset;
            Debug.Log($"XREAL RGB camera calibration: size={size} focal={focal} principal={principal} " +
                      $"position={offset.position.ToString("F4")} rotation={offset.rotation.eulerAngles}");
            return true;
        }
    }
}
