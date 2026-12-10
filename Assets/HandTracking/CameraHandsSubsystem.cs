using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.ProviderImplementation;

namespace XrealSamples.HandTracking
{
    public sealed class CameraHandsSubsystem : XRHandSubsystem
    {
        internal const string Id = "XREAL-Camera-Hands-Preview";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            XRHandSubsystemDescriptor.Register(new XRHandSubsystemDescriptor.Cinfo
            {
                id = Id,
                providerType = typeof(CameraHandsProvider),
                subsystemTypeOverride = typeof(CameraHandsSubsystem)
            });
        }

        internal void SetPreviewHands(Pose[] left, Pose[] right)
        {
            ((CameraHandsProvider)provider).SetHands(left, right);
        }
    }

    public sealed class CameraHandsProvider : XRHandSubsystemProvider
    {
        private Pose[] leftPoses;
        private Pose[] rightPoses;

        public override void Start() { }
        public override void Stop() => SetHands(null, null);
        public override void Destroy() => Stop();

        internal void SetHands(Pose[] left, Pose[] right)
        {
            leftPoses = left;
            rightPoses = right;
        }

        public override void GetHandLayout(NativeArray<bool> layout)
        {
            for (int i = 0; i < layout.Length; i++)
                layout[i] = true;
        }

        public override XRHandSubsystem.UpdateSuccessFlags TryUpdateHands(
            XRHandSubsystem.UpdateType updateType,
            ref Pose leftHandRootPose,
            NativeArray<XRHandJoint> leftHandJoints,
            ref Pose rightHandRootPose,
            NativeArray<XRHandJoint> rightHandJoints)
        {
            var flags = XRHandSubsystem.UpdateSuccessFlags.None;
            if (leftPoses != null)
            {
                leftHandRootPose = FillHand(leftPoses, leftHandJoints, Handedness.Left);
                flags |= XRHandSubsystem.UpdateSuccessFlags.LeftHandRootPose |
                         XRHandSubsystem.UpdateSuccessFlags.LeftHandJoints;
            }
            if (rightPoses != null)
            {
                rightHandRootPose = FillHand(rightPoses, rightHandJoints, Handedness.Right);
                flags |= XRHandSubsystem.UpdateSuccessFlags.RightHandRootPose |
                         XRHandSubsystem.UpdateSuccessFlags.RightHandJoints;
            }
            return flags;
        }

        private static Pose FillHand(Pose[] poses, NativeArray<XRHandJoint> joints, Handedness side)
        {
            for (int i = 0; i < poses.Length; i++)
            {
                var id = XRHandJointIDUtility.FromIndex(i);
                joints[i] = XRHandProviderUtility.CreateJoint(side, XRHandJointTrackingState.Pose, id, poses[i]);
            }
            return poses[XRHandJointID.Wrist.ToIndex()];
        }
    }
}