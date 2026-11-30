using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Shanhe.Prototype
{
    public readonly struct SquadMoveOrder
    {
        public SquadMoveOrder(Vector3 destination, Vector3 facing, bool following, bool catchUp, bool reachable = true)
        {
            Destination = destination;
            Facing = facing;
            Following = following;
            CatchUp = catchUp;
            Reachable = reachable;
        }

        public Vector3 Destination { get; }
        public Vector3 Facing { get; }
        public bool Following { get; }
        public bool CatchUp { get; }
        public bool Reachable { get; }
    }

    public sealed class SquadNavigation
    {
        private readonly IReadOnlyList<SoldierActor> members;
        private readonly Dictionary<SoldierActor, SquadMoveOrder> orders = new Dictionary<SoldierActor, SquadMoveOrder>();
        private readonly List<Vector3> reserved = new List<Vector3>();
        private readonly NavMeshPath path = new NavMeshPath();
        private SoldierActor leader;
        private Vector3 anchor;
        private Vector3 facing = Vector3.forward;
        private float nextPlan;
        private bool dirty = true;
        private int aliveMask;

        public SquadNavigation(IReadOnlyList<SoldierActor> members)
        {
            this.members = members ?? throw new ArgumentNullException(nameof(members));
        }

        public bool Holding { get; private set; }
        public Vector3 HoldPoint { get; private set; }

        public void ChangeLeader(SoldierActor next)
        {
            if (next == leader) return;
            leader = next;
            if (!Holding && leader != null)
            {
                anchor = leader.transform.position;
                facing = leader.transform.forward;
            }
            dirty = true;
        }

        public bool TryHold(Vector3 point)
        {
            if (leader == null || !NavMesh.SamplePosition(point, out NavMeshHit hit, 0.8f, NavMesh.AllAreas) ||
                Mathf.Abs(hit.position.y - point.y) > 0.6f || !HasPath(leader.transform.position, hit.position))
                return false;
            Holding = true;
            HoldPoint = hit.position;
            anchor = hit.position;
            facing = leader.transform.forward;
            dirty = true;
            return true;
        }

        public void Follow()
        {
            Holding = false;
            if (leader != null)
            {
                anchor = leader.transform.position;
                facing = leader.transform.forward;
            }
            dirty = true;
        }

        public void Refresh(float now)
        {
            if (leader == null) return;
            int currentMask = 0;
            for (int i = 0; i < members.Count; i++)
                if (members[i].State.IsAlive) currentMask |= 1 << i;
            if (currentMask != aliveMask) { aliveMask = currentMask; dirty = true; }
            if (!Holding)
            {
                Vector3 movement = leader.transform.position - anchor;
                if (movement.sqrMagnitude > 0.75f * 0.75f || Mathf.Abs(movement.y) > 0.4f)
                {
                    anchor = leader.transform.position;
                    movement.y = 0;
                    if (movement.sqrMagnitude > 0.16f) facing = movement.normalized;
                    dirty = true;
                }
            }
            if (!dirty && now < nextPlan) return;
            dirty = false;
            nextPlan = now + 0.5f;
            orders.Clear();
            reserved.Clear();
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            int followSlot = 0;
            for (int i = 0; i < members.Count; i++)
            {
                SoldierActor member = members[i];
                if (member == leader || !member.State.IsAlive) continue;
                int slot = Holding ? i : followSlot++;
                float side = slot % 2 == 0 ? -1 : 1;
                Vector3 ideal = anchor + right * (side * 1.2f) -
                    facing * (Holding ? slot / 2 * 1.8f : 3);
                bool reachable = TryReserve(member, ideal, right, side, out Vector3 destination);
                float distance = Vector3.Distance(member.transform.position, leader.transform.position);
                bool catchUp = !Holding && (distance > 8 || leader.State.IsSprinting);
                orders[member] = new SquadMoveOrder(destination, facing, !Holding, catchUp, reachable);
            }
        }

        public SquadMoveOrder GetOrder(SoldierActor member)
        {
            if (!orders.TryGetValue(member, out SquadMoveOrder order))
                throw new InvalidOperationException("No movement order for this squad member.");
            return order;
        }

        private bool TryReserve(SoldierActor member, Vector3 ideal, Vector3 right, float side, out Vector3 destination)
        {
            // Narrow paths may not support two abreast. Reserve distinct points in single file instead.
            for (int attempt = 0; attempt < 7; attempt++)
            {
                Vector3 candidate = attempt == 0 ? ideal :
                    anchor - facing * (Holding ? (attempt - 1) * 1.2f : 1.2f + attempt * 0.8f) +
                    right * (attempt % 2 == 0 ? side * 0.55f : 0);
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ||
                    Mathf.Abs(hit.position.y - anchor.y) > 1.2f) continue;
                if (NavMesh.Raycast(anchor, hit.position, out _, NavMesh.AllAreas)) continue;
                bool occupied = false;
                foreach (Vector3 point in reserved)
                    if (Vector3.Distance(point, hit.position) < 1.1f) { occupied = true; break; }
                if (occupied || !HasPath(member.transform.position, hit.position)) continue;
                destination = hit.position;
                reserved.Add(destination);
                return true;
            }
            destination = member.transform.position;
            return false;
        }

        private bool HasPath(Vector3 start, Vector3 destination) =>
            NavMesh.CalculatePath(start, destination, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete;
    }
}
