using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using static Shanhe.Prototype.NanjingRouteLayout;

namespace Shanhe.Prototype
{
    public sealed partial class NanjingFirefight
    {
        public const int OpeningCivilianCount = 60;
        private readonly List<NanjingCivilian> civilians = new List<NanjingCivilian>(OpeningCivilianCount);
        private Transform openingCrowd;
        public int CiviliansAcrossRiver { get; private set; }
        public int CiviliansInsideCity { get; private set; }
        public int CivilianCasualties { get; private set; }
        internal bool OpeningCrowdResolved { get; private set; }

        internal void ResetOpeningCrowd()
        {
            if (openingCrowd != null) HideAndDestroy(openingCrowd.gameObject);
            openingCrowd = new GameObject("Nanjing civilians: opening wave").transform;
            openingCrowd.SetParent(transform, false);
            civilians.Clear();
            CiviliansAcrossRiver = CiviliansInsideCity = CivilianCasualties = 0;
            OpeningCrowdResolved = false;
            Vector3 gateExit = Sample(0, GateNorth - 1f, 0, 0.6f);
            for (int id = 0; id < OpeningCivilianCount; id++)
            {
                int lane = id % 4;
                int row = id / 4;
                Vector3 start = Sample(BridgeX + (lane - 1.5f) * 1.15f, 39.5f + row * 1.65f, BridgeDeck, 0.72f);
                Vector3 finish = Sample((lane - 1.5f) * 1.18f, GateNorth - 4.2f - row * 0.82f, 0, 1.4f);
                var civilian = new GameObject($"南京百姓 {id + 1:00}").AddComponent<NanjingCivilian>();
                civilian.transform.SetParent(openingCrowd, false);
                civilian.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.back));
                civilian.Initialize(id, gateExit, finish, player, art);
                civilians.Add(civilian);
            }

            static Vector3 Sample(float x, float z, float y, float radius)
            {
                Vector3 point = FromSource(new Vector3(x, y, z));
                if (!NavMesh.SamplePosition(point, out NavMeshHit hit, radius, NavMesh.AllAreas))
                    throw new InvalidOperationException($"Nanjing civilian route is not walkable at {point}.");
                return hit.position;
            }
        }

        private void StepCivilians()
        {
            int crossed = 0, entered = 0, dead = 0, unresolved = 0;
            foreach (NanjingCivilian civilian in civilians)
            {
                civilian.Step(clock);
                if (civilian.CrossedRiver) crossed++;
                if (civilian.EnteredCity) entered++;
                if (civilian.Health == 0) dead++;
                else if (!civilian.CrossedRiver) unresolved++;
            }
            CiviliansAcrossRiver = crossed;
            CiviliansInsideCity = entered;
            CivilianCasualties = dead;
            OpeningCrowdResolved = civilians.Count == OpeningCivilianCount && unresolved == 0;
        }
    }
}
