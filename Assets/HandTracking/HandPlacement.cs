using UnityEngine;

namespace XrealSamples.HandTracking
{
    // The maths that turns flat camera landmarks into 3D positions.
    internal static class HandPlacement
    {
        private const float NearestHand = 0.08f;
        private const float FarthestHand = 1.5f;

        // image: landmarks from 0 to 1, measured from the top left of the camera frame.
        // model: MediaPipe's hand shape in metres around the hand centre (x right, y down, z away).
        // Finds how far away that shape must be for the camera to see it at those image positions.
        // cameraPoints receives positions relative to the camera, in Unity axes.
        internal static bool TryPlace(Vector2[] image, Vector3[] model, Vector2 focalLength, Vector2 principalPoint,
            Vector2 imageSize, Vector3[] cameraPoints)
        {
            int count = image.Length;
            float sumA = 0, sumB = 0, sumSquares = 0, sumX = 0, sumY = 0, sumZ = 0;
            for (int i = 0; i < count; i++)
            {
                Vector2 ray = Ray(image[i], focalLength, principalPoint, imageSize);
                float x = ray.x * model[i].z - model[i].x;
                float y = ray.y * model[i].z - model[i].y;
                sumA += ray.x;
                sumB += ray.y;
                sumSquares += ray.sqrMagnitude;
                sumX += x;
                sumY += y;
                sumZ += ray.x * x + ray.y * y;
            }

            // Least squares fit of the translation, solved for its depth.
            float spread = sumSquares - (sumA * sumA + sumB * sumB) / count;
            if (spread < 0.00001f)
                return false;

            float distance = ((sumA * sumX + sumB * sumY) / count - sumZ) / spread;
            if (!(distance >= NearestHand && distance <= FarthestHand))
                return false;

            for (int i = 0; i < count; i++)
            {
                // Follow each landmark's own camera ray so the hand lines up with what the camera sees.
                Vector2 ray = Ray(image[i], focalLength, principalPoint, imageSize);
                float depth = distance + model[i].z;
                cameraPoints[i] = new Vector3(ray.x * depth, -ray.y * depth, depth);
            }
            return true;
        }

        // The XREAL SDK returns a column-major matrix with the OpenGL z direction.
        internal static bool TryReadHeadPose(float[] raw, out Pose pose)
        {
            var matrix = new Matrix4x4();
            for (int i = 0; i < 16; i++)
                matrix[i] = raw[i];

            if (Mathf.Abs(matrix.m33 - 1f) > 0.01f)
            {
                pose = Pose.identity;
                return false;
            }

            var flip = Matrix4x4.Scale(new Vector3(1, 1, -1));
            Matrix4x4 converted = flip * matrix * flip;
            pose = new Pose(converted.GetPosition(), converted.rotation);
            return true;
        }

        private static Vector2 Ray(Vector2 point, Vector2 focalLength, Vector2 principalPoint, Vector2 imageSize) =>
            new Vector2((point.x * imageSize.x - principalPoint.x) / focalLength.x,
                (point.y * imageSize.y - principalPoint.y) / focalLength.y);
    }
}
