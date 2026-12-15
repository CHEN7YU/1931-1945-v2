using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class NanjingFirefight
    {
        private const float GroundReleaseInterval = 3f;
        private const float WipedSectionCooldown = 17f;
        private const float BlockedRallyRetry = 2f;
        private const float RallySafetyRadius = 18f;

        private sealed class GateSection
        {
            public Transform Root;
            public Vector3 Rally;
            public Vector3[] OpeningRallies;
            public bool Released, WaitingForRally;
            public float ReadyAt = float.PositiveInfinity;
            public float LastReplacementAttempt = float.NegativeInfinity;
            public readonly List<Combatant> Members = new List<Combatant>(NanjingInfantry.SectionSize);
        }

        private readonly GateSection[] gateAttack = new GateSection[8];
        private readonly Plane[] entryFrustum = new Plane[6];
        private Encounter gate;
        private Vector3 bridgeHead;
        private List<Vector3> innerGatePosts;
        private float nextGroundRelease;
        private int lastGroundAttemptFrame;
        private bool regrouping, gateRetired;

        private void ResetGateFormations()
        {
            gate = Area("Zhonghua Gate");
            gate.ActiveStage = NanjingStage.GateDefense;
            bridgeHead = Ground(BridgeX, 70f);
            innerGatePosts = Formation(Ground(-6.2f, 0f));
            nextGroundRelease = 0f;
            lastGroundAttemptFrame = -1;
            regrouping = gateRetired = false;
            for (int i = 0; i < gateAttack.Length; i++)
            {
                Vector3 rally = FromSource(new Vector3(-62f + 21f * i, 0, i % 2 == 0 ? 84f : 94f));
                gateAttack[i] = new GateSection
                {
                    Root = GateGroup($"enemy-{i}"),
                    Rally = rally,
                    OpeningRallies = OpeningRallies(rally),
                    ReadyAt = 0f
                };
            }

            DeployGateDefenders(0, -4f, -9f, 1f);
            DeployGateDefenders(1, -16f, -21f, -11f);
            DeployGateDefenders(2, 11f, 5f, 18f);
        }

        private Transform GateGroup(string id)
        {
            Transform root = new GameObject(id).transform;
            root.SetParent(gate.Root, false);
            return root;
        }

        private void DeployGateDefenders(int index, float x, float minX, float maxX)
        {
            string id = $"friendly-{index}";
            Transform root = gate.Root.Find(id) ?? GateGroup(id);
            Vector3 center = Ground(x, 27f);
            var positions = FindFormation(center, p => -p.x >= minX && -p.x <= maxX && p.z >= 23f && p.z <= 30f)
                ?? throw new InvalidOperationException($"Nanjing defenders cannot fit in {root.name}.");
            // The first squad includes the first-person character at the rally center.
            bool playerSection = index == 0;
            bool assignedPlayer = false;
            for (int slot = 0, position = playerSection ? 1 : 0; slot < NanjingInfantry.SectionSize; slot++)
            {
                NanjingRole role = NanjingInfantry.RoleAt(true, slot);
                if (playerSection && !assignedPlayer && role == PlayerRole)
                {
                    assignedPlayer = true;
                    continue;
                }
                Spawn(gate, true, positions[position], playerSection ? innerGatePosts[position] : positions[position], role, root);
                position++;
            }
        }

        internal void ChangePreviewDeployment(NanjingRole role)
        {
            ConfigurePlayer(role);
            Transform root = gate.Root.Find("friendly-0");
            for (int i = gate.Team.Count - 1; i >= 0; i--)
            {
                Combatant unit = gate.Team[i];
                if (unit.Actor.transform.parent != root) continue;
                HideAndDestroy(unit.Actor.gameObject);
                gate.Team.RemoveAt(i);
            }
            DeployGateDefenders(0, -4f, -9f, 1f);
            Physics.SyncTransforms();
        }

        private static Vector3[] OpeningRallies(Vector3 assigned)
        {
            var candidates = new List<Vector3>();
            foreach (float z in new[] { 78f, 86f, 92f })
                for (int x = -120; x <= 90; x += 10)
                    candidates.Add(FromSource(new Vector3(x, 0, z)));
            candidates.Sort((a, b) => (a - assigned).sqrMagnitude.CompareTo((b - assigned).sqrMagnitude));
            candidates.Insert(0, assigned);
            return candidates.ToArray();
        }

        private void StepGateFormations()
        {
            if (CampaignStage != NanjingStage.GateDefense || !GateAssaultStarted) return;
            GateSection replacement = null, opening = null;
            foreach (GateSection section in gateAttack)
            {
                if (!section.Released)
                {
                    if (opening == null && clock >= section.ReadyAt) opening = section;
                    continue;
                }
                if (section.Members.Exists(unit => unit.Actor.State.Health > 0)) continue;
                if (float.IsPositiveInfinity(section.ReadyAt))
                    section.ReadyAt = clock + WipedSectionCooldown;
                if (clock >= section.ReadyAt &&
                    (replacement == null || section.LastReplacementAttempt < replacement.LastReplacementAttempt))
                    replacement = section;
            }

            if (lastGroundAttemptFrame == Time.frameCount || clock < nextGroundRelease) return;
            GateSection selected = replacement ?? opening;
            if (selected == null) return;
            lastGroundAttemptFrame = Time.frameCount;
            if (replacement != null) replacement.LastReplacementAttempt = clock;
            if (TryDeployGateAttack(selected))
            {
                selected.Released = true;
                selected.WaitingForRally = false;
                selected.ReadyAt = float.PositiveInfinity;
                nextGroundRelease = clock + GroundReleaseInterval;
            }
            else
            {
                selected.ReadyAt = clock + BlockedRallyRetry;
                if (!selected.WaitingForRally)
                    Debug.Log($"Nanjing {selected.Root.name} is waiting for a clear south-bank rally.");
                selected.WaitingForRally = true;
            }
        }

        private bool TryDeployGateAttack(GateSection section)
        {
            bool initial = !section.Released;
            if (initial) GeometryUtility.CalculateFrustumPlanes(view, entryFrustum);
            var path = new NavMeshPath();
            int count = initial ? section.OpeningRallies.Length : 1;
            for (int i = 0; i < count; i++)
            {
                Vector3 rally = initial ? section.OpeningRallies[i] : section.Rally;
                if (!NavMesh.SamplePosition(rally, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) ||
                    !IsSafe(hit.position) || initial && Visible(hit.position) ||
                    !NavMesh.CalculatePath(hit.position, bridgeHead, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete) continue;

                var positions = FindFormation(hit.position, feet =>
                    feet.x >= -96f && feet.x <= 128f && feet.z >= 70f && feet.z <= 96f &&
                    IsSafe(feet) && (!initial || !Visible(feet)) &&
                    !Physics.CheckCapsule(feet + Vector3.up * 0.35f, feet + Vector3.up * 1.55f,
                        0.30f, ShotMask, QueryTriggerInteraction.Ignore));
                if (positions == null) continue;
                RetireGateSection(section);
                for (int slot = 0; slot < positions.Count; slot++)
                    section.Members.Add(Spawn(gate, false, positions[slot], innerGatePosts[slot],
                        NanjingInfantry.RoleAt(false, slot), section.Root));
                Physics.SyncTransforms();
                return true;
            }
            return false;

            bool Visible(Vector3 feet) => GeometryUtility.TestPlanesAABB(entryFrustum,
                new Bounds(feet + Vector3.up * 0.9f, new Vector3(1f, 1.8f, 1f)));

            bool IsSafe(Vector3 feet)
            {
                if (player.enabled && WithinHorizontal(feet, player.transform.position, RallySafetyRadius)) return false;
                foreach (Encounter area in encounters)
                    foreach (Combatant unit in area.Team)
                        if (unit.Actor.Friendly && unit.Actor.State.Health > 0 && unit.Actor.isActiveAndEnabled &&
                            WithinHorizontal(feet, unit.Actor.transform.position, RallySafetyRadius)) return false;
                return true;
            }
        }

        private void RetireGateSection(GateSection section)
        {
            foreach (Combatant unit in section.Members)
            {
                if (unit.SupportModel != null) HideAndDestroy(unit.SupportModel.gameObject);
                HideAndDestroy(unit.Actor.gameObject);
                gate.Team.Remove(unit);
            }
            section.Members.Clear();
        }

        private void StepGateWithdrawal(float seconds)
        {
            if (CampaignStage == NanjingStage.DockDefense || CampaignStage == NanjingStage.Boarding)
            {
                if (gateRetired) return;
                foreach (GateSection section in gateAttack) RetireGateSection(section);
                gateRetired = true;
                return;
            }
            if (CampaignStage != NanjingStage.Withdrawal) return;
            NavMeshPath regroupPath = regrouping ? null : new NavMeshPath();
            int slot = 0;
            foreach (GateSection section in gateAttack)
                foreach (Combatant unit in section.Members)
                {
                    if (unit.Actor.State.Health == 0 || !unit.Actor.NavigationReady) continue;
                    if (!regrouping)
                    {
                        Vector3 post = FromSource(new Vector3(-16f + slot % 11 * 3.2f, 0, 23f + slot / 11 * 1.15f));
                        slot++;
                        unit.Actor.StopMoving();
                        unit.Target = null;
                        HideSupport(unit);
                        if (NavMesh.SamplePosition(post, out NavMeshHit hit, 1.2f, NavMesh.AllAreas) &&
                            unit.Agent.CalculatePath(hit.position, regroupPath) &&
                            regroupPath.status == NavMeshPathStatus.PathComplete && unit.Agent.SetPath(regroupPath))
                        {
                            unit.Advance = hit.position;
                            unit.Agent.isStopped = false;
                        }
                        else
                        {
                            unit.Advance = unit.Actor.transform.position;
                            Debug.LogWarning($"Nanjing {unit.Actor.State.Name} cannot reach regroup post {post}.");
                        }
                    }
                    AdvanceCombatant(unit, seconds);
                }
            regrouping = true;
        }
    }
}
