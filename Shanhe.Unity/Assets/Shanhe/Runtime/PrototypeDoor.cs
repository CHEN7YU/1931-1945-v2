using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Shanhe.Prototype
{
    public sealed class PrototypeDoor : MonoBehaviour
    {
        private bool open = true;
        private float angle = 90;
        private float openingAngle = 90;
        private float closeGrace;
        private Transform hinge;
        private Transform panel;
        private NavMeshLink passage;
        private readonly Collider[] occupants = new Collider[16];
        private readonly Collider[] retreatOccupants = new Collider[16];
        private readonly Dictionary<SoldierActor, float> retreats = new Dictionary<SoldierActor, float>();
        private int blockedCount;
        private bool motionAnnounced = true;

        public bool OpenRequested => open;
        public event Action<PrototypeDoor, bool> MotionStarted;

        public void Initialize(Material material)
        {
            hinge = new GameObject("Door hinge").transform;
            hinge.SetParent(transform, false);
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "Door panel";
            leaf.transform.SetParent(hinge, false);
            leaf.transform.localPosition = new Vector3(1.05f, 1.1f, 0);
            leaf.transform.localScale = new Vector3(2.1f, 2.2f, 0.16f);
            leaf.GetComponent<Renderer>().sharedMaterial = material;
            panel = leaf.transform;
            var obstacle = leaf.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            hinge.localRotation = Quaternion.Euler(0, angle, 0);
            passage = gameObject.AddComponent<NavMeshLink>();
            passage.enabled = false;
            passage.startPoint = new Vector3(1.05f, 0, -1.7f);
            passage.endPoint = new Vector3(1.05f, 0, 1.7f);
            passage.width = 0.9f;
            passage.bidirectional = true;
            passage.costModifier = 1;
        }

        public void Toggle() => Toggle(transform.position - transform.forward);

        public void Toggle(Vector3 operatorPosition)
        {
            if (open)
            {
                open = false;
                motionAnnounced = false;
                closeGrace = 1;
                retreats.Clear();
            }
            else
            {
                OpenAwayFrom(operatorPosition);
                closeGrace = 0;
            }
            passage.enabled = true;
        }

        public bool WaitForPassage(SoldierActor actor, NavMeshAgent agent, NavMeshPath path,
            float seconds, out string status)
        {
            status = null;
            if (open && Mathf.Abs(angle - openingAngle) < 0.1f) return false;
            Vector3 local = transform.InverseTransformPoint(actor.transform.position);
            if (Mathf.Abs(local.z) > 3.2f || local.x < -0.5f || local.x > 2.6f ||
                Mathf.Abs(local.y) > 0.6f) return false;
            Vector3[] corners = path.corners;
            if (corners.Length < 2 ||
                local.z * transform.InverseTransformPoint(corners[corners.Length - 1]).z > 0) return false;
            Vector3 previous = local;
            bool crossesDoor = false;
            foreach (Vector3 corner in corners)
            {
                Vector3 next = transform.InverseTransformPoint(corner);
                if (previous.z * next.z <= 0 && Mathf.Abs(next.z - previous.z) > 0.001f)
                {
                    float fraction = -previous.z / (next.z - previous.z);
                    Vector3 crossing = Vector3.Lerp(previous, next, fraction);
                    if (crossing.x > 0 && crossing.x < 2.1f && Mathf.Abs(crossing.y) < 0.6f)
                    {
                        crossesDoor = true;
                        break;
                    }
                }
                previous = next;
            }
            if (!crossesDoor) return false;
            actor.StopMoving();
            status = "WAITING FOR DOOR";
            if (!open && (Mathf.Abs(angle) > 0.1f || closeGrace > 0)) return true;
            if (!open) OpenAwayFrom(actor.transform.position);
            status = "OPENING DOOR";
            if (Mathf.Abs(angle) >= 60)
                for (int i = 0; i < blockedCount; i++)
                    if (occupants[i] != null && occupants[i].GetComponentInParent<SoldierActor>() == actor)
                    {
                        status = TryRetreat(actor, agent, local, seconds) ? "YIELDING AT DOOR" : "DOOR BLOCKED";
                        break;
                    }
            return true;
        }

        private bool TryRetreat(SoldierActor actor, NavMeshAgent agent, Vector3 local, float seconds)
        {
            retreats.TryGetValue(actor, out float used);
            float distance = Mathf.Min(Mathf.Min(seconds, 0.05f), Mathf.Max(0, 0.9f - used));
            if (distance <= 0) return false;
            Vector3 direction = transform.forward * Mathf.Sign(local.z);
            Vector3 movement = direction * distance;
            if (NavMesh.Raycast(agent.nextPosition, agent.nextPosition + movement, out _, agent.areaMask))
                return false;
            CapsuleCollider body = actor.GetComponent<CapsuleCollider>();
            Vector3 center = actor.transform.TransformPoint(body.center);
            float stem = Mathf.Max(0, body.height * 0.5f - body.radius);
            Vector3 top = center + Vector3.up * stem;
            Vector3 bottom = center - Vector3.up * stem;
            if (Physics.CapsuleCast(bottom, top, body.radius - 0.01f, direction, out _,
                distance + 0.01f, 1, QueryTriggerInteraction.Ignore)) return false;
            int count = Physics.OverlapCapsuleNonAlloc(bottom + movement, top + movement,
                body.radius - 0.01f, retreatOccupants, 1 << 8, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (retreatOccupants[i] != body) return false;
            Vector3 before = agent.nextPosition;
            agent.Move(movement);
            float moved = Vector3.Distance(before, agent.nextPosition);
            if (moved <= 0.00001f) return false;
            retreats[actor] = used + moved;
            actor.State.IsMoving = true;
            return true;
        }

        private void OpenAwayFrom(Vector3 operatorPosition)
        {
            open = true;
            motionAnnounced = false;
            retreats.Clear();
            openingAngle = transform.InverseTransformPoint(operatorPosition).z < 0 ? -90 : 90;
        }

        public void Step(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            float target = open ? openingAngle : 0;
            float remaining = seconds;
            blockedCount = 0;
            bool moved = false;
            if (remaining > 0 && !Mathf.Approximately(angle, target))
                Physics.SyncTransforms();
            while (remaining > 0 && !Mathf.Approximately(angle, target))
            {
                float travel = Mathf.Min(Mathf.Abs(target - angle), Mathf.Min(2, 103 * remaining));
                float next = Mathf.MoveTowards(angle, target, travel);
                Quaternion localRotation = Quaternion.Euler(0, next, 0);
                Quaternion rotation = transform.rotation * localRotation;
                Vector3 center = transform.TransformPoint(localRotation * new Vector3(1.05f, 1.1f, 0));
                // Small swept increments cannot jump over an occupant during a long frame.
                blockedCount = Physics.OverlapBoxNonAlloc(center, new Vector3(1.12f, 1.15f, 0.22f),
                    occupants, rotation, 1 << 8, QueryTriggerInteraction.Ignore);
                if (blockedCount > 0) break;
                angle = next;
                hinge.localRotation = localRotation;
                moved = true;
                remaining = Mathf.Max(0, remaining - travel / 103);
            }
            if (moved)
            {
                Physics.SyncTransforms();
                if (!motionAnnounced)
                {
                    motionAnnounced = true;
                    MotionStarted?.Invoke(this, open);
                }
            }
            if (!open && Mathf.Approximately(angle, 0))
                closeGrace = Mathf.Max(0, closeGrace - remaining);
            // The link only permits planning across a shut leaf; walking resumes on the real floor.
            if (open && Mathf.Abs(angle - openingAngle) < 0.1f) passage.enabled = false;
        }
    }
}
