using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;
using UnityEngine.AI;

namespace Shanhe.Prototype
{
    public sealed class SoldierActor : MonoBehaviour
    {
        private NavMeshAgent agent;
        private CapsuleCollider hitbox;
        private Transform body;
        private readonly Dictionary<Stance, Transform> bodyPoses = new Dictionary<Stance, Transform>();
        private readonly Dictionary<Stance, Renderer[]> poseVisuals = new Dictionary<Stance, Renderer[]>();
        private Stance bodyStance;
        private Renderer[] refinedRenderers;
        private KevinSkirmishStudy kevinStudy;
        private Vector3 lastVisualPosition;
        private Transform head;
        private Transform rifle;
        private Renderer[] visuals;
        private float nextPathUpdate;
        private float nextShot;
        private float nextObservation;
        private float stalledFor;
        private int navigationPriority;
        private bool followingActive;
        private bool hasDestination;
        private bool brakingForTurn;
        private bool pathPending;
        private Vector3 lastDestination;
        private SoldierActor observedTarget;
        private SoldierActor requestedFocus;
        private Vector3 lastSeenEye;
        private float lastSeenUntil;
        private float stableAimFor;
        private bool hasFiredAiShot;
        private Vector3 lastAiPosition;
        private bool hasAiPosition;
        private NavMeshPath movementPath;
        private bool wasDead;
        private bool fallenRemoved;
        private double fallenAge;
        private Vector3 incomingFallDirection;
        private PrototypeArt actorArt;
        private Material actorUniform;
        private Material actorEquipment;
        private Vector3 playerVelocity;
        private const float PlayerAcceleration = 8;
        private const float PlayerBraking = 12;
        private const float AiSightRange = 75;
        private const float AiRifleTurnSpeed = 240;
        private static readonly Quaternion AiLowCarry = Quaternion.Euler(25, 0, 0);

        public SoldierState State { get; private set; }
        public NraRifleman RefinedVisual { get; private set; }
        public bool Friendly { get; private set; }
        public float Pitch { get; set; }
        public Vector3 Eye => transform.position + Vector3.up * EyeHeight;
        private Transform WorldServiceRifle => kevinStudy != null ? kevinStudy.Rifle : RefinedVisual?.Rifle;
        internal ServiceRifleAction WorldRifleAction => WorldServiceRifle?.GetComponent<ServiceRifleAction>();
        internal bool WorldModelVisible { get; private set; }
        public Vector3 Muzzle => !wasDead && WorldServiceRifle != null ?
            WorldServiceRifle.TransformPoint(PrototypeArt.ServiceRifleMuzzle) :
            rifle.TransformPoint(PrototypeArt.PrototypeRifleMuzzle);
        public float EyeHeight => State.Stance == Stance.Prone ? 0.43f :
            State.Stance == Stance.Crouching ? 1.03f : 1.62f;
        public bool NavigationReady => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        public string NavigationStatus { get; private set; } = "IDLE";
        public bool HasFallenVisual => wasDead && !fallenRemoved;
        public double FallenAge => fallenAge;
        public const float MinimumFallenLifetime = 180;

        public void Initialize(string soldierName, bool friendly, Material uniform, Material dark, PrototypeArt art)
        {
            movementPath = new NavMeshPath();
            State = new SoldierState(soldierName);
            actorArt = art;
            actorUniform = uniform;
            actorEquipment = dark;
            Friendly = friendly;
            gameObject.layer = 8;
            hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.radius = 0.32f;
            hitbox.height = 1.8f;
            hitbox.center = Vector3.up * 0.9f;
            body = art.CreateBody(transform, uniform, dark);
            bodyPoses.Add(Stance.Standing, body);
            head = Visual("Head", PrimitiveType.Sphere, art.Skin);
            Transform helmet = Visual("Steel helmet", PrimitiveType.Sphere, dark);
            helmet.SetParent(head, false);
            helmet.localPosition = new Vector3(0, 0.3f, -0.02f);
            helmet.localScale = new Vector3(1.3f, 0.65f, 1.4f);
            rifle = art.CreateRifle(transform, false);
            rifle.localPosition = new Vector3(0.25f, 1.22f, 0.45f);
            rifle.localRotation = AiLowCarry;
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.speed = 2.7f;
            agent.acceleration = 8;
            agent.angularSpeed = 360;
            agent.stoppingDistance = 0.35f;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            agent.avoidancePriority = friendly ? 35 : 60;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            var visible = new List<Renderer>();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
                if (renderer.enabled) visible.Add(renderer);
            visuals = visible.ToArray();
            poseVisuals.Add(Stance.Standing, VisibleBodyRenderers(body));
            RefreshVisuals(false);
            if (!NavigationReady)
                throw new InvalidOperationException($"Soldier {soldierName} did not spawn on the NavMesh.");
        }

        public void SetControlled(bool controlled)
        {
            playerVelocity = Vector3.zero;
            if (NavigationReady)
            {
                agent.ResetPath();
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                agent.avoidancePriority = controlled ? 0 : navigationPriority;
            }
            followingActive = false;
            hasDestination = false;
            brakingForTurn = false;
            pathPending = false;
            stalledFor = 0;
            nextPathUpdate = 0;
            observedTarget = null;
            requestedFocus = null;
            lastSeenUntil = 0;
            stableAimFor = 0;
            hasAiPosition = false;
            if (!wasDead) rifle.localRotation = controlled ? Quaternion.identity : AiLowCarry;
            NavigationStatus = controlled ? "PLAYER" : "IDLE";
            RefreshVisuals(controlled);
        }

        public void SetNavigationPriority(int priority)
        {
            navigationPriority = priority;
            agent.avoidancePriority = State.IsPlayerControlled ? 0 : priority;
        }

        public void EnableRefinedVisual(bool skirmishAppearance = false, int skirmishUniformSlot = 0)
        {
            if (RefinedVisual != null) return;
            if (!State.IsAlive) throw new InvalidOperationException("A refined visual must be attached to a living actor.");
            string path = Friendly ? (skirmishAppearance ? "Characters/NraRifleman AOAI projection" :
                "Characters/NraRifleman") : "Characters/OpposingRifleman";
            GameObject prefab = Resources.Load<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("The licensed rifleman prefab is missing: " + path);
            GameObject model = Instantiate(prefab, transform);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            RefinedVisual = model.GetComponent<NraRifleman>();
            if (RefinedVisual == null) throw new InvalidOperationException("The licensed rifleman prefab has no animation driver.");
            uint phaseSeed = 2166136261;
            foreach (char character in State.Name)
                phaseSeed = unchecked((phaseSeed ^ character) * 16777619);
            RefinedVisual.Initialize(actorArt, (phaseSeed >> 8) / 16777216f);
            refinedRenderers = VisibleBodyRenderers(model.transform);
            foreach (Transform part in model.GetComponentsInChildren<Transform>()) part.gameObject.layer = 8;
            if (skirmishAppearance)
            {
                GameObject studyPrefab = Resources.Load<GameObject>("KevinSkirmishPilot");
                if (studyPrefab == null) throw new InvalidOperationException(
                    "The local Kevin 3v3 rig is missing. See the 3v3 setup in README.md.");
                GameObject studyObject = Instantiate(studyPrefab, transform);
                studyObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                kevinStudy = studyObject.AddComponent<KevinSkirmishStudy>();
                kevinStudy.Initialize(actorArt, RefinedVisual, skirmishUniformSlot,
                    nativeAppearancePrefab: Friendly ? null : prefab);
                foreach (Renderer sourceRenderer in model.GetComponentsInChildren<Renderer>(true))
                    sourceRenderer.forceRenderingOff = true;
                foreach (Transform part in studyObject.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = 8;
            }
            lastVisualPosition = transform.position;
            StepVisuals(0);
            RefreshVisuals(State.IsPlayerControlled);
        }

        public void StepVisuals(float seconds, bool playerAiming = false)
        {
            if (RefinedVisual == null || !State.IsAlive) return;
            Vector3 displacement = Vector3.ProjectOnPlane(transform.position - lastVisualPosition, Vector3.up);
            Vector3 velocity = seconds > 0 ? displacement / seconds : Vector3.zero;
            lastVisualPosition = transform.position;
            bool aiming = playerAiming || NavigationStatus == "AIMING" || NavigationStatus == "ENGAGING";
            Quaternion? aimHeading = State.IsPlayerControlled
                ? transform.rotation * Quaternion.Euler(Pitch, 0, 0) : (Quaternion?)null;
            RefinedVisual.DriveCombat(seconds, velocity, aiming && !State.Weapon.IsReloading, rifle,
                State.Stance, State.Weapon, aimHeading, kevinStudy == null && State.IsPlayerControlled && State.IsSprinting,
                kevinStudy == null && State.IsPlayerControlled);
            if (kevinStudy != null) kevinStudy.Step(velocity, State.Stance, State.Weapon);
        }

        public void RefreshVisuals(bool controlled)
        {
            bool visible = !controlled && State.IsAlive;
            bool visibilityChanged = WorldModelVisible != visible;
            WorldModelVisible = visible;
            if (!State.IsAlive)
            {
                if (visibilityChanged) WorldRifleAction?.SetShotEffectsVisible(false);
                if (!wasDead)
                {
                    wasDead = true;
                    if (NavigationReady) agent.ResetPath();
                    agent.enabled = false;
                    hitbox.enabled = false;
                    ShowFallenVisual();
                }
                return;
            }
            float height = State.Stance == Stance.Prone ? 0.65f :
                State.Stance == Stance.Crouching ? 1.2f : 1.8f;
            if (bodyStance != State.Stance)
            {
                body.gameObject.SetActive(false);
                if (!bodyPoses.TryGetValue(State.Stance, out body))
                {
                    body = actorArt.CreateBody(transform, actorUniform, actorEquipment, stance: State.Stance);
                    bodyPoses.Add(State.Stance, body);
                    poseVisuals.Add(State.Stance, VisibleBodyRenderers(body));
                }
                body.gameObject.SetActive(true);
                bodyStance = State.Stance;
            }
            head.localPosition = Vector3.up * (height - 0.12f);
            head.localScale = Vector3.one * 0.32f;
            rifle.localPosition = new Vector3(0.25f, height * 0.7f, 0.45f);
            hitbox.height = height;
            hitbox.center = Vector3.up * (height * 0.5f);
            agent.height = height;
            foreach (Renderer visual in visuals) visual.enabled = !controlled && State.IsAlive;
            foreach (Renderer visual in poseVisuals[bodyStance]) visual.enabled = !controlled;
            if (RefinedVisual != null)
            {
                foreach (Renderer visual in visuals) visual.enabled = false;
                foreach (Renderer visual in poseVisuals[bodyStance]) visual.enabled = false;
                foreach (Renderer visual in refinedRenderers) visual.enabled = kevinStudy == null && !controlled;
                if (kevinStudy != null)
                    kevinStudy.SetVisible(!controlled);
                if (visibilityChanged) WorldRifleAction?.SetShotEffectsVisible(visible);
            }
        }

        private static Renderer[] VisibleBodyRenderers(Transform root)
        {
            var renderers = new List<Renderer>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled) renderers.Add(renderer);
            return renderers.ToArray();
        }

        public bool TakeShotDamage(int damage, Vector3 direction)
        {
            if (float.IsNaN(direction.sqrMagnitude) || float.IsInfinity(direction.sqrMagnitude) ||
                direction.sqrMagnitude <= 0)
                throw new ArgumentOutOfRangeException(nameof(direction));
            if (!State.TakeDamage(damage)) return false;
            incomingFallDirection = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            return true;
        }

        public void AdvanceFallenAge(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (HasFallenVisual) fallenAge += seconds;
        }

        public void RemoveExpiredFallenVisual()
        {
            if (!HasFallenVisual || fallenAge < MinimumFallenLifetime)
                throw new InvalidOperationException("Only a fallen visual past its minimum lifetime can be removed.");
            fallenRemoved = true;
            Transform fallen = transform.Find("Fallen soldier");
            fallen.gameObject.SetActive(false);
            Destroy(fallen.gameObject);
            rifle.gameObject.SetActive(false);
            Destroy(rifle.gameObject);
        }

        private void ShowFallenVisual()
        {
            Transform fallen = new GameObject("Fallen soldier").transform;
            fallen.SetParent(transform, false);
            if (RefinedVisual != null)
            {
                foreach (Renderer renderer in refinedRenderers) renderer.enabled = kevinStudy == null;
                RefinedVisual.Animator.enabled = false;
                RefinedVisual.enabled = false;
                Transform corpse = RefinedVisual.transform;
                Transform dropped = RefinedVisual.Rifle;
                if (kevinStudy != null)
                {
                    kevinStudy.SetVisible(true);
                    kevinStudy.Animator.enabled = false;
                    kevinStudy.enabled = false;
                    corpse = kevinStudy.transform;
                    dropped = kevinStudy.Rifle;
                }
                dropped.SetParent(transform, true);
                corpse.SetParent(fallen, false);
                dropped.GetComponent<ServiceRifleAction>().Refresh(State.Weapon);
                if (!TryRestFallenPose(fallen, false))
                    Debug.LogWarning($"Fallen rifleman {State.Name} has no clear resting pose at {transform.position}.");
                rifle.gameObject.SetActive(false);
                Destroy(rifle.gameObject);
                rifle = dropped;
                RestDroppedRifle(fallen);
                return;
            }
            foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            Destroy(body.gameObject);
            body = actorArt.CreateBody(fallen, actorUniform, actorEquipment, relaxedArms: true);
            head.SetParent(fallen, false);
            head.localPosition = Vector3.up * 1.68f;
            foreach (Renderer renderer in visuals)
                if (renderer != null && (renderer.transform.IsChildOf(head) || renderer.transform.IsChildOf(rifle)))
                    renderer.enabled = true;
            bool fitted = TryRestFallenPose(fallen, false);
            if (!fitted)
            {
                foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                Destroy(body.gameObject);
                body = actorArt.CreateBody(fallen, actorUniform, actorEquipment, relaxedArms: true, foldedLegs: true);
                fitted = TryRestFallenPose(fallen, true);
            }
            if (!fitted)
                Debug.LogWarning($"Fallen placeholder {State.Name} has no clear extended or folded pose at {transform.position}.");
            RestDroppedRifle(fallen);
        }

        private void RestDroppedRifle(Transform fallen)
        {
            rifle.name = "Dropped rifle";
            rifle.SetParent(transform, false);
            Bounds corpseBounds = VisualBounds(fallen);
            bool rifleFitted = false;
            foreach (float yaw in new[] { 0f, 30f, 45f, 60f, 90f, 120f, 135f, 150f })
            {
                rifle.localRotation = Quaternion.Euler(0, yaw, 90);
                foreach (Vector3 offset in new[] { transform.right * 0.55f, -transform.right * 0.55f, Vector3.zero })
                {
                    Vector3 center = corpseBounds.center + offset;
                    rifle.position = center;
                    Bounds bounds = VisualBounds(rifle);
                    rifle.position += new Vector3(center.x - bounds.center.x, 0, center.z - bounds.center.z);
                    RestOnGround(rifle);
                    if (FitsWorld(rifle)) { rifleFitted = true; break; }
                }
                if (rifleFitted) break;
            }
            if (!rifleFitted)
                Debug.LogWarning($"Dropped placeholder rifle {State.Name} has no clear resting position.");
            NavigationStatus = "FALLEN";
        }

        private bool TryRestFallenPose(Transform fallen, bool compact)
        {
            Quaternion[] orientations =
            {
                Quaternion.Euler(90, 0, 0), Quaternion.Euler(-90, 0, 0),
                Quaternion.Euler(0, 0, 90), Quaternion.Euler(0, 0, -90)
            };
            if (compact)
                for (int i = 0; i < orientations.Length; i++)
                    orientations[i] = Quaternion.Euler(0, i * 90, 90);
            int preferred = 0;
            if (incomingFallDirection.sqrMagnitude > 0)
            {
                float bestAlignment = float.NegativeInfinity;
                for (int i = 0; i < orientations.Length; i++)
                {
                    float alignment = Vector3.Dot(transform.rotation * orientations[i] * Vector3.up,
                        incomingFallDirection);
                    if (alignment <= bestAlignment) continue;
                    bestAlignment = alignment;
                    preferred = i;
                }
            }
            for (int i = 0; i < orientations.Length; i++)
            {
                Vector3[] offsets = { Vector3.zero, Vector3.zero, Vector3.back * 0.15f,
                    Vector3.forward * 0.15f, Vector3.left * 0.15f, Vector3.right * 0.15f };
                for (int placement = compact ? 1 : 0; placement < offsets.Length; placement++)
                {
                    fallen.localPosition = Vector3.zero;
                    fallen.localRotation = orientations[(preferred + i) % orientations.Length];
                    if (placement > 0)
                    {
                        Bounds bounds = VisualBounds(fallen);
                        fallen.position += new Vector3(transform.position.x - bounds.center.x, 0,
                            transform.position.z - bounds.center.z) + offsets[placement];
                    }
                    RestOnGround(fallen);
                    if (FitsWorld(fallen)) return true;
                }
            }
            return false;
        }

        private static Bounds VisualBounds(Transform root)
        {
            Bounds bounds = new Bounds();
            bool found = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!found) throw new InvalidOperationException("A fallen visual must have visible renderers.");
            return bounds;
        }

        private void RestOnGround(Transform visual)
        {
            Bounds bounds = VisualBounds(visual);
            Vector3 origin = new Vector3(bounds.center.x, transform.position.y + 0.5f, bounds.center.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 2, 1, QueryTriggerInteraction.Ignore))
            {
                float highest = ground.point.y;
                float lowest = ground.point.y;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        Vector3 probe = origin + new Vector3(x * Mathf.Max(0, bounds.extents.x - 0.01f), 0,
                            z * Mathf.Max(0, bounds.extents.z - 0.01f));
                        if (!Physics.Raycast(probe, Vector3.down, out RaycastHit support, 2, 1,
                            QueryTriggerInteraction.Ignore)) continue;
                        highest = Mathf.Max(highest, support.point.y);
                        lowest = Mathf.Min(lowest, support.point.y);
                    }
                // A rigid placeholder can bridge one tread, not float above an entire staircase.
                float restHeight = highest - lowest <= 0.25f ? highest : ground.point.y;
                visual.position += Vector3.up * (restHeight + 0.025f - bounds.min.y);
            }
            else
            {
                visual.position += Vector3.up * (transform.position.y + 0.025f - bounds.min.y);
                Debug.LogWarning($"Fallen placeholder {State.Name} has no ground below its resting visual.");
            }
        }

        private static bool FitsWorld(Transform visual)
        {
            Bounds bounds = VisualBounds(visual);
            return !Physics.CheckBox(bounds.center, bounds.extents, Quaternion.identity, 1,
                QueryTriggerInteraction.Ignore);
        }

        public bool TrySetStance(Stance stance)
        {
            float newHeight = stance == Stance.Standing ? 1.8f : stance == Stance.Crouching ? 1.2f : 0.65f;
            float oldHeight = hitbox.height;
            if (newHeight > oldHeight &&
                Physics.SphereCast(transform.position + Vector3.up * (oldHeight - 0.3f),
                    0.28f, Vector3.up, out _, newHeight - oldHeight, 1, QueryTriggerInteraction.Ignore))
                return false;
            if (!State.SetStance(stance)) return false;
            StopMoving();
            RefreshVisuals(State.IsPlayerControlled);
            return true;
        }

        public void MovePlayer(Vector3 direction, float speed, float seconds, bool slowWalking = false)
        {
            if (!NavigationReady || !State.IsAlive || State.IsDying) return;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (float.IsNaN(speed) || float.IsInfinity(speed) || speed < 0)
                throw new ArgumentOutOfRangeException(nameof(speed));
            if (float.IsNaN(direction.sqrMagnitude) || float.IsInfinity(direction.sqrMagnitude))
                throw new ArgumentOutOfRangeException(nameof(direction));
            if (seconds == 0) return;
            agent.isStopped = true;
            direction.y = 0;
            Vector3 target = Vector3.ClampMagnitude(direction, 1) * speed;
            float acceleration = target.sqrMagnitude < 0.000001f ? PlayerBraking : PlayerAcceleration;
            Vector3 change = target - playerVelocity;
            float ramp = Mathf.Min(seconds, change.magnitude / acceleration);
            // Integrate the ramp and any remaining cruise exactly when the target is reached mid-frame.
            Vector3 movement = playerVelocity * ramp + change.normalized * (0.5f * acceleration * ramp * ramp) +
                target * (seconds - ramp);
            playerVelocity = Vector3.MoveTowards(playerVelocity, target, acceleration * seconds);
            Vector3 before = agent.nextPosition;
            Vector3 intended = movement;
            if (agent.Raycast(before + movement, out NavMeshHit boundary))
            {
                Vector3 toEdge = boundary.position - before;
                toEdge.y = 0;
                movement = toEdge + Vector3.ProjectOnPlane(movement - toEdge, boundary.normal);
                if (NavMesh.Raycast(before, before + movement, out NavMeshHit corner, agent.areaMask))
                    movement = corner.position - before;
                movement.y = 0;
            }
            if (movement.sqrMagnitude > 0.0000000001f) agent.Move(movement);
            Vector3 actual = agent.nextPosition - before;
            actual.y = 0;
            Vector3 blocked = intended - actual;
            blocked.y = 0;
            if (blocked.sqrMagnitude > 0.000001f)
            {
                Vector3 normal = blocked.normalized;
                playerVelocity -= normal * Mathf.Max(0, Vector3.Dot(playerVelocity, normal));
            }
            State.IsMoving = actual.sqrMagnitude / (seconds * seconds) > 0.0001f;
            State.IsSlowWalking = slowWalking && State.Stance == Stance.Standing && State.IsMoving &&
                actual.sqrMagnitude / (seconds * seconds) <= 1.76f * 1.76f;
            if (!State.IsMoving) State.IsSprinting = false;
        }

        public void StopMoving()
        {
            playerVelocity = Vector3.zero;
            State.IsMoving = false;
            State.IsSlowWalking = false;
            State.IsSprinting = false;
            if (NavigationReady)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
        }

        public void StepAi(PrototypeBootstrap world, SquadMoveOrder order, float seconds)
        {
            if (!State.IsAlive || !NavigationReady) return;
            Vector3 displacement = transform.position - lastAiPosition;
            bool stopped = agent.velocity.sqrMagnitude <= 0.01f &&
                (!hasAiPosition || seconds > 0 && displacement.sqrMagnitude <= 0.01f * seconds * seconds);
            lastAiPosition = transform.position;
            hasAiPosition = true;
            float now = (float)world.Simulation.Elapsed;
            SoldierActor focus = Friendly ? world.FocusTarget : null;
            if (!world.CombatEnabled)
            {
                observedTarget = null;
                requestedFocus = null;
                lastSeenUntil = 0;
                stableAimFor = 0;
            }
            else if (now >= nextObservation || focus != requestedFocus)
            {
                requestedFocus = focus;
                SoldierActor nextTarget = FindVisibleTarget(world.Actors, focus);
                if (nextTarget != observedTarget) stableAimFor = 0;
                if (nextTarget != null && nextTarget != observedTarget && world.AdvancingAttackers)
                    nextShot = Mathf.Max(nextShot, now + (Friendly ? 0.35f : 0.9f));
                observedTarget = nextTarget;
                if (nextTarget != null)
                {
                    lastSeenEye = nextTarget.Eye;
                    lastSeenUntil = now + 5;
                }
                nextObservation = now + 0.1f;
            }
            Vector3 aim = observedTarget == null ? Vector3.zero : observedTarget.Eye - Eye;
            bool clearSight = observedTarget != null && observedTarget.State.IsAlive &&
                aim.sqrMagnitude <= AiSightRange * AiSightRange &&
                Physics.Raycast(Eye, aim.normalized, out RaycastHit visible, aim.magnitude + 0.2f,
                    ~0, QueryTriggerInteraction.Ignore) &&
                visible.collider.GetComponentInParent<SoldierActor>() == observedTarget;
            if (observedTarget != null && !clearSight)
            {
                observedTarget = null;
                stableAimFor = 0;
            }
            float leaderDistance = world.Controlled == null ? 0 :
                Vector3.Distance(transform.position, world.Controlled.transform.position);
            bool sameFloor = world.Controlled == null ||
                Mathf.Abs(transform.position.y - world.Controlled.transform.position.y) < 0.9f;
            bool rejoining = Friendly && order.Following && (leaderDistance > 8 || !sameFloor);
            float goalDistance = Vector3.Distance(transform.position, order.Destination);
            bool movingToHold = Friendly && !order.Following && goalDistance > 2;
            bool closeThreat = observedTarget != null &&
                Vector3.Distance(transform.position, observedTarget.transform.position) < 8;
            if (observedTarget != null && observedTarget.State.IsAlive &&
                ((!rejoining && !movingToHold) || closeThreat || observedTarget == focus))
            {
                Vector3 heading = aim;
                heading.y = 0;
                bool headingReady = Vector3.Angle(transform.forward, heading) < 12;
                bool followingCoverRoute = !Friendly && world.AdvancingAttackers && goalDistance >= 0.55f &&
                    (brakingForTurn || agent.hasPath && !agent.isStopped);
                if (!followingCoverRoute) TurnToward(aim, seconds, !stopped);
                Vector3 rifleAim = observedTarget.Eye -
                    (RefinedVisual == null ? rifle.position :
                        RefinedVisual.Rifle.position + RefinedVisual.Rifle.up * PrototypeArt.ServiceRifleMuzzle.y);
                float rifleRaiseSeconds = 0;
                if (rifleAim.sqrMagnitude > 0.000001f)
                {
                    Quaternion aimRotation = Quaternion.LookRotation(rifleAim);
                    rifleRaiseSeconds = Quaternion.Angle(rifle.rotation, aimRotation) / AiRifleTurnSpeed;
                    rifle.rotation = Quaternion.RotateTowards(rifle.rotation, aimRotation, AiRifleTurnSpeed * seconds);
                    headingReady &= Quaternion.Angle(rifle.rotation, aimRotation) < 0.1f;
                }
                else headingReady = false;
                if (RefinedVisual != null)
                {
                    RefinedVisual.DriveCombat(0, 0, true, rifle, State.Stance, State.Weapon);
                    headingReady &= RefinedVisual.AimBlend >= 1;
                    if (kevinStudy != null) headingReady &= kevinStudy.WeaponAligned;
                }
                bool muzzleBlocked = world.IsMuzzleObstructed(this);
                Vector3 muzzleAim = observedTarget.Eye - Muzzle;
                bool muzzleHit = Physics.Raycast(Muzzle, muzzleAim.normalized, out RaycastHit shot,
                    muzzleAim.magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore);
                SoldierActor hitActor = muzzleHit ? shot.collider.GetComponentInParent<SoldierActor>() : null;
                bool clearMuzzleRay = hitActor == observedTarget;
                bool teammateInLane = hitActor != null && hitActor != this && hitActor.Friendly == Friendly;
                bool advancePastCover = !Friendly && world.AdvancingAttackers && order.Reachable &&
                    goalDistance >= 0.55f && !teammateInLane &&
                    (muzzleBlocked || !clearMuzzleRay || followingCoverRoute && !headingReady);
                if (!advancePastCover)
                {
                    bool settled = stopped && !State.IsSprinting;
                    StopMoving();
                    // A reset agent velocity is not proof that the actor was stationary this frame.
                    bool clearShot = !muzzleBlocked && clearMuzzleRay && clearSight;
                    bool weaponReady = State.SprintRecoveryRemaining <= 0 && !State.Weapon.IsReloading &&
                        !State.Weapon.IsCycling && !State.Weapon.ReloadQueued;
                    stableAimFor = settled && headingReady && clearShot && weaponReady
                        ? stableAimFor + Mathf.Max(0, seconds - rifleRaiseSeconds) : 0;
                    float distance = aim.magnitude;
                    float aimDuration = hasFiredAiShot && distance > 35
                        ? Mathf.Lerp(6, 10, (distance - 35) / (AiSightRange - 35))
                        : 0.45f + 0.65f * Mathf.Min(distance, AiSightRange) / AiSightRange;
                    NavigationStatus = stableAimFor >= aimDuration ? "ENGAGING" : "AIMING";
                    if (now >= nextShot && stableAimFor >= aimDuration)
                    {
                        Vector3 origin = Muzzle;
                        Vector3 direction = PlanAiShotDirection(observedTarget);
                        if (world.RaycastShot(origin, direction, out RaycastHit plannedHit) &&
                            plannedHit.collider.GetComponentInParent<SoldierActor>() is SoldierActor blocking &&
                            blocking.Friendly == Friendly)
                        {
                            stableAimFor = 0;
                            NavigationStatus = "AIMING";
                            return;
                        }
                        if (State.Weapon.Fire() == WeaponResult.Accepted)
                        {
                            hasFiredAiShot = true;
                            world.ResolveShot(this, origin, direction);
                        }
                        stableAimFor = 0;
                        nextShot = now + (world.AdvancingAttackers && !Friendly ? 2.4f : 1.4f + (Friendly ? 0 : 0.4f));
                    }
                    return;
                }
            }

            stableAimFor = 0;
            rifle.localRotation = Quaternion.RotateTowards(rifle.localRotation, AiLowCarry, AiRifleTurnSpeed * seconds);
            if (!order.Reachable)
            {
                brakingForTurn = false;
                StopMoving();
                NavigationStatus = "NO REACHABLE SLOT";
                return;
            }
            bool closeToLeader = order.Following && sameFloor &&
                leaderDistance <= (followingActive ? 3 : 4.5f);
            if (closeToLeader || goalDistance < 0.55f)
            {
                brakingForTurn = false;
                StopMoving();
                followingActive = false;
                stalledFor = 0;
                bool checkingLastSeen = now < lastSeenUntil;
                NavigationStatus = checkingLastSeen ? "CHECKING LAST SEEN" : order.Following ? "GUARDING" : "HOLDING";
                TurnToward(checkingLastSeen ? lastSeenEye - Eye : order.Facing, seconds, !stopped);
                return;
            }
            followingActive = order.Following;

            if (agent.velocity.sqrMagnitude < 0.01f) stalledFor += seconds;
            else stalledFor = 0;
            bool changed = hasDestination && lastDestination != order.Destination;
            // A replacement order must not act on an obsolete through-door plan.
            if (changed || now >= nextPathUpdate &&
                (!hasDestination || !agent.hasPath || agent.isPathStale || stalledFor > 1.5f))
            {
                nextPathUpdate = now + 0.4f;
                if (!agent.CalculatePath(order.Destination, movementPath) ||
                    movementPath.status != NavMeshPathStatus.PathComplete)
                {
                    brakingForTurn = false;
                    StopMoving();
                    agent.ResetPath();
                    hasDestination = false;
                    pathPending = false;
                    NavigationStatus = "PATH BLOCKED";
                    return;
                }
                lastDestination = order.Destination;
                hasDestination = true;
                stalledFor = 0;
                pathPending = true;
            }
            if (!hasDestination)
            {
                StopMoving();
                NavigationStatus = "WAITING FOR PATH";
                return;
            }
            if (world.WaitForDoor(this, agent, movementPath, seconds, out string doorStatus))
            {
                TurnToward(order.Destination - transform.position, seconds, !stopped || State.IsMoving);
                NavigationStatus = doorStatus;
                return;
            }
            if (pathPending)
            {
                // Carving can invalidate a native path while its exposed status still says complete.
                if (!agent.CalculatePath(order.Destination, movementPath) ||
                    movementPath.status != NavMeshPathStatus.PathComplete)
                {
                    brakingForTurn = false;
                    StopMoving();
                    agent.ResetPath();
                    hasDestination = false;
                    pathPending = false;
                    NavigationStatus = "PATH BLOCKED";
                    return;
                }
                if (world.WaitForDoor(this, agent, movementPath, seconds, out doorStatus))
                {
                    TurnToward(order.Destination - transform.position, seconds, !stopped || State.IsMoving);
                    NavigationStatus = doorStatus;
                    return;
                }
            }
            Vector3[] routeCorners = movementPath.corners;
            Vector3 routeHeading = !pathPending && agent.hasPath
                ? agent.steeringTarget - transform.position
                : routeCorners.Length > 1 ? routeCorners[1] - transform.position
                : order.Destination - transform.position;
            routeHeading.y = 0;
            float turnAngle = Vector3.Angle(transform.forward, routeHeading);
            if (turnAngle > 75) brakingForTurn = true;
            if (brakingForTurn)
            {
                State.IsSprinting = false;
                if (!stopped)
                {
                    agent.speed = Mathf.MoveTowards(agent.velocity.magnitude, 0, PlayerBraking * seconds);
                    State.IsMoving = true;
                    TurnToward(agent.velocity, seconds, true);
                    NavigationStatus = "BRAKING TO TURN";
                    return;
                }
                StopMoving();
                TurnToward(routeHeading, seconds, false);
                NavigationStatus = "TURNING TO ROUTE";
                if (Vector3.Angle(transform.forward, routeHeading) > 35) return;
                brakingForTurn = false;
                turnAngle = Vector3.Angle(transform.forward, routeHeading);
            }
            if (pathPending || !agent.hasPath)
            {
                if (!agent.SetPath(movementPath))
                {
                    StopMoving();
                    hasDestination = false;
                    pathPending = false;
                    nextPathUpdate = now;
                    NavigationStatus = "PATH BLOCKED";
                    return;
                }
                pathPending = false;
            }
            agent.isStopped = false;
            bool sprint = order.CatchUp && State.Stance == Stance.Standing && !State.IsFatigued &&
                State.Stamina > 0 && !State.Weapon.IsReloading && !State.Weapon.IsCycling &&
                !State.Weapon.ReloadQueued;
            float speed = State.Stance == Stance.Prone ? 0.55f :
                State.Stance == Stance.Crouching ? 1.35f : sprint ? 4.1f : 2.7f;
            agent.speed = speed * Mathf.Max(0.35f, Mathf.Cos(turnAngle * Mathf.Deg2Rad));
            State.IsMoving = agent.velocity.sqrMagnitude > 0.01f;
            State.IsSprinting = sprint && State.IsMoving;
            NavigationStatus = stalledFor > 0.8f ? "WAITING / REPATH" :
                State.IsSprinting ? "CATCHING UP" : order.Following ? "FOLLOWING" : "MOVING TO HOLD";
            if (State.IsMoving) TurnToward(agent.velocity, seconds, true);
        }

        private Vector3 PlanAiShotDirection(SoldierActor target)
        {
            Vector3 origin = Muzzle;
            Vector3 direction = (target.Eye - origin).normalized;
            if (UnityEngine.Random.value < RifleAccuracy.HitProbability(Vector3.Distance(Eye, target.Eye)))
                return direction;
            Vector3 axis = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            axis = Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), direction) * axis;
            float inside = 0;
            float outside = 180;
            // Find the actual posed capsule's angular edge, then send a real round beyond it.
            for (int i = 0; i < 12; i++)
            {
                float angle = (inside + outside) * 0.5f;
                Vector3 candidate = Quaternion.AngleAxis(angle, axis) * direction;
                if (target.hitbox.Raycast(new Ray(origin, candidate), out _, float.PositiveInfinity))
                    inside = angle;
                else outside = angle;
            }
            return Quaternion.AngleAxis(Mathf.Min(180, outside + UnityEngine.Random.Range(0.15f, 0.8f)), axis) *
                direction;
        }

        private SoldierActor FindVisibleTarget(System.Collections.Generic.IReadOnlyList<SoldierActor> actors,
            SoldierActor preferred)
        {
            if (CanSeeEnemy(preferred)) return preferred;
            SoldierActor nearest = null;
            float best = float.PositiveInfinity;
            foreach (SoldierActor candidate in actors)
            {
                if (candidate == this || candidate.Friendly == Friendly || !candidate.State.IsAlive) continue;
                Vector3 offset = candidate.Eye - Eye;
                if (offset.sqrMagnitude > AiSightRange * AiSightRange || offset.sqrMagnitude >= best) continue;
                if (CanSeeEnemy(candidate))
                {
                    best = offset.sqrMagnitude;
                    nearest = candidate;
                }
            }
            return nearest;
        }

        private bool CanSeeEnemy(SoldierActor candidate)
        {
            if (candidate == null || candidate == this || candidate.Friendly == Friendly || !candidate.State.IsAlive)
                return false;
            Vector3 offset = candidate.Eye - Eye;
            return offset.sqrMagnitude <= AiSightRange * AiSightRange &&
                Physics.Raycast(Eye, offset.normalized, out RaycastHit hit, offset.magnitude + 0.2f,
                    ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<SoldierActor>() == candidate;
        }

        private void TurnToward(Vector3 direction, float seconds, bool moving)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), (moving ? 3.3f : 4.2f) * Mathf.Rad2Deg * seconds);
        }

        internal void StepEncounterPose(Vector3 movement, Vector3? aimPoint, float seconds)
        {
            State.IsMoving = movement.sqrMagnitude > 0.03f;
            bool aiming = aimPoint.HasValue && !State.Weapon.IsReloading;
            TurnToward(aimPoint.HasValue ? aimPoint.Value - Eye : movement, seconds, State.IsMoving);
            Vector3 rifleAim = aimPoint.GetValueOrDefault() - rifle.position;
            Quaternion pose = aiming && rifleAim.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(rifleAim) : transform.rotation * AiLowCarry;
            rifle.rotation = Quaternion.RotateTowards(rifle.rotation, pose, AiRifleTurnSpeed * seconds);
            NavigationStatus = aiming ? "AIMING" : State.IsMoving ? "ADVANCING" : "HOLDING";
            StepVisuals(seconds);
        }

        private Transform Visual(string objectName, PrimitiveType type, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = objectName;
            part.layer = 8;
            part.transform.SetParent(transform, false);
            part.GetComponent<Collider>().enabled = false;
            Destroy(part.GetComponent<Collider>());
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }
    }
}
