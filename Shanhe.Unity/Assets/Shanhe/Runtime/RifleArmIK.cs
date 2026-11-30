using UnityEngine;

namespace Shanhe.Prototype
{
    internal static class RifleArmIK
    {
        internal static Vector3 Solve(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 hint,
            Vector3 down = default, float maximumElbowAngle = 64.8f, float extensionMargin = 0.005f,
            bool independentHand = false)
        {
            Vector3 origin = upper.position;
            Vector3 forearm = hand.position - lower.position;
            float first = Vector3.Distance(origin, lower.position);
            float second = Vector3.Distance(lower.position, hand.position);
            Vector3 direction = target - origin;
            float distance = Mathf.Clamp(direction.magnitude, 0.01f, first + second - extensionMargin);
            direction.Normalize();
            Vector3 bend = Vector3.ProjectOnPlane(hint - origin, direction).normalized;
            float along = (first * first - second * second + distance * distance) / (2 * distance);
            float height = Mathf.Sqrt(Mathf.Max(0, first * first - along * along));
            if (down.sqrMagnitude > 0 && height > 0.0001f)
            {
                float required = (first * Mathf.Cos(maximumElbowAngle * Mathf.Deg2Rad) -
                    along * Vector3.Dot(direction, down)) / height;
                Vector3 lowest = Vector3.ProjectOnPlane(down, direction);
                if (Vector3.Dot(bend, down) < required && required <= lowest.magnitude)
                {
                    float cosine = required / lowest.magnitude;
                    Vector3 axis = lowest.normalized;
                    Vector3 tangent = Vector3.ProjectOnPlane(bend, axis).normalized;
                    bend = axis * cosine + tangent * Mathf.Sqrt(Mathf.Max(0, 1 - cosine * cosine));
                }
            }
            Vector3 elbow = origin + direction * along + bend * height;
            Quaternion upperTurn = Quaternion.FromToRotation(lower.position - origin, elbow - origin);
            upper.rotation = upperTurn * upper.rotation;
            // Exported control-root wrists do not inherit the forearm's rotations.
            Vector3 from = independentHand ? upperTurn * forearm : hand.position - lower.position;
            Quaternion lowerTurn = Quaternion.FromToRotation(from, target - lower.position);
            lower.rotation = lowerTurn * lower.rotation;
            return independentHand ? lower.position + lowerTurn * from : hand.position;
        }
    }
}
