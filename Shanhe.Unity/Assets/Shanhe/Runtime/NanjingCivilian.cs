using UnityEngine;
using UnityEngine.AI;

namespace Shanhe.Prototype
{
    public sealed class NanjingCivilian : MonoBehaviour
    {
        private NavMeshAgent agent;
        private CapsuleCollider hitbox;
        private Transform outfit;
        private Transform[] limbs;
        private Vector3 destination, cityDestination;
        private Vector3 previousPosition;
        private float gait;
        private float nextPath;

        public int Id { get; private set; }
        public int Health { get; private set; } = 100;
        public bool CrossedRiver { get; private set; }
        public bool EnteredCity { get; private set; }
        internal Collider Hitbox => hitbox;

        internal void Initialize(int id, Vector3 gateExit, Vector3 goal, CharacterController player, PrototypeArt art)
        {
            Id = id;
            destination = gateExit;
            cityDestination = goal;
            gameObject.layer = 8;
            outfit = art.CreateNanjingCivilian(transform, id, out limbs);
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.30f;
            agent.height = 1.65f;
            agent.speed = 2.15f + (id * 17 % 13) * 0.055f;
            agent.acceleration = 8f;
            agent.stoppingDistance = 0.24f;
            agent.angularSpeed = 420f;
            agent.avoidancePriority = 36 + id % 28;
            agent.autoTraverseOffMeshLink = false;
            hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.height = agent.height;
            hitbox.radius = 0.25f;
            hitbox.center = Vector3.up * 0.825f;
            Physics.IgnoreCollision(player, hitbox);
            previousPosition = transform.position;
            gait = id * 1.7f;
            nextPath = id * 0.023f;
            SetPaused(true);
        }

        internal void SetPaused(bool paused)
        {
            if (!agent.isActiveAndEnabled || !agent.isOnNavMesh) return;
            agent.isStopped = paused;
            if (paused) agent.velocity = Vector3.zero;
        }

        internal void Step(float now)
        {
            if (Health == 0 || !agent.isOnNavMesh) return;
            Vector3 position = transform.position;
            CrossedRiver |= position.z < 38f;
            if (!EnteredCity && previousPosition.z > NanjingRouteLayout.GateNorth &&
                position.z <= NanjingRouteLayout.GateNorth)
            {
                float fraction = (previousPosition.z - NanjingRouteLayout.GateNorth) / (previousPosition.z - position.z);
                Vector3 crossing = Vector3.Lerp(previousPosition, position, fraction);
                if (crossing.y < 2f && Mathf.Abs(crossing.x) <= 1.6f)
                {
                    EnteredCity = true;
                    destination = cityDestination;
                    agent.ResetPath();
                    nextPath = now + Id % 5 * 0.03f;
                }
            }
            if (now >= nextPath && !agent.pathPending && (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete) &&
                (position - destination).sqrMagnitude > 0.42f * 0.42f)
            {
                nextPath = now + 1.5f;
                agent.SetDestination(destination);
            }
            float distance = Vector3.Distance(previousPosition, position);
            previousPosition = position;
            gait += distance * 10f;
            float angle = distance > 0.0005f ? Mathf.Sin(gait) * 29f : 0f;
            limbs[0].localRotation = Quaternion.Euler(angle, 0, 0);
            limbs[1].localRotation = Quaternion.Euler(-angle, 0, 0);
            limbs[2].localRotation = Quaternion.Euler(-angle * 0.64f, 0, 0);
            limbs[3].localRotation = Quaternion.Euler(angle * 0.64f, 0, 0);
        }

        internal void Damage(int amount)
        {
            if (Health == 0) return;
            Health = Mathf.Max(0, Health - amount);
            if (Health != 0) return;
            hitbox.enabled = false;
            agent.enabled = false;
            outfit.localPosition = Vector3.up * 0.18f;
            outfit.localRotation = Quaternion.Euler(-90f, 0, 6f);
        }
    }
}
