using System;
using System.Collections.Generic;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class PrototypeBootstrap
    {
        private sealed class ThrownGrenade
        {
            public GameObject Object;
            public SoldierActor Thrower;
            public float Remaining;
        }

        private readonly List<ThrownGrenade> grenades = new List<ThrownGrenade>();
        private const float GrenadeRadius = 0.1f;

        public void StartSkirmish()
        {
            if (!IsReady) throw new InvalidOperationException("The prototype must initialize before starting a skirmish.");
            ResetCombatEncounter(skirmishAppearance: true);
            Skirmish = new SkirmishRound();
            CombatEnabled = true;
            for (int i = 0; i < SkirmishRound.TeamSize; i++)
            {
                Vector3 position = StreetCombat ? new Vector3(-6 + i * 0.8f, 0, 24 + i % 2 * 1.5f) :
                    new Vector3(-12 + 12 * i, 0, 25 - i % 2 * 1.5f);
                SoldierActor enemy = Spawn($"敌军{i + 1}", false, position, enemyUniform, equipment,
                    skirmishAppearance: true);
                Vector3 facing = MissionPoint - enemy.transform.position;
                facing.y = 0;
                if (facing.sqrMagnitude > 0.001f)
                    enemy.transform.rotation = Quaternion.LookRotation(facing);
            }
            SynchronizeControl();
            Physics.SyncTransforms();
            SetPause(false);
            Report("三对三开始：消灭敌军。G 投手雷，爆炸会伤害自己和队友。");
        }

        public bool TryThrowGrenade()
        {
            if (!IsReady || Skirmish == null || Skirmish.Finished || Simulation.Paused ||
                Simulation.InputLocked || controlled == null || controlled.State.IsDying)
                return false;
            if (controlled.State.GrenadesRemaining == 0)
            {
                Report("手雷已用尽。");
                return false;
            }

            Vector3 direction = controlled.transform.rotation * Quaternion.Euler(controlled.Pitch, 0, 0) * Vector3.forward;
            Vector3 position = controlled.Eye + direction * 0.55f;
            if (BarrelBlocked(controlled, controlled.Eye, position))
            {
                Report("投掷空间受阻。");
                return false;
            }
            foreach (Collider obstacle in Physics.OverlapSphere(position, GrenadeRadius, ~(1 << 9),
                QueryTriggerInteraction.Ignore))
            {
                if (obstacle.GetComponentInParent<SoldierActor>() == controlled) continue;
                Report("投掷空间受阻。");
                return false;
            }
            if (!controlled.State.TryUseGrenade())
                throw new InvalidOperationException("The controlled soldier could not use the prepared grenade.");

            GameObject grenade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            grenade.name = "Armed grenade";
            grenade.transform.SetParent(transform);
            grenade.transform.position = position;
            grenade.transform.localScale = Vector3.one * (GrenadeRadius * 2);
            grenade.GetComponent<Renderer>().sharedMaterial = equipment;
            Collider grenadeCollider = grenade.GetComponent<Collider>();
            Physics.IgnoreCollision(grenadeCollider, controlled.GetComponent<CapsuleCollider>());
            Rigidbody body = grenade.AddComponent<Rigidbody>();
            body.mass = 0.4f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.linearVelocity = direction * 12 + Vector3.up * 2;
            body.angularVelocity = controlled.transform.right * 12;
            grenades.Add(new ThrownGrenade
            {
                Object = grenade,
                Thrower = controlled,
                Remaining = GrenadeRules.FuseSeconds
            });
            Report($"手雷已投出，剩余 {controlled.State.GrenadesRemaining} 枚。");
            return true;
        }

        private void StepGrenades(float seconds)
        {
            for (int i = grenades.Count - 1; i >= 0; i--)
            {
                ThrownGrenade grenade = grenades[i];
                grenade.Remaining -= seconds;
                if (grenade.Remaining > 0) continue;
                Vector3 position = grenade.Object.transform.position;
                grenade.Object.SetActive(false);
                Destroy(grenade.Object);
                grenades.RemoveAt(i);
                ResolveGrenadeBlast(grenade.Thrower, position);
            }
        }

        private void ResolveGrenadeBlast(SoldierActor thrower, Vector3 position)
        {
            feedback.Explosion();
            GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "Grenade explosion flash";
            flash.transform.SetParent(transform);
            flash.transform.position = position;
            flash.transform.localScale = Vector3.one * 1.5f;
            flash.GetComponent<Collider>().enabled = false;
            flash.GetComponent<Renderer>().sharedMaterial = tracerMaterial;
            Destroy(flash, 0.2f);

            foreach (SoldierActor victim in actors)
            {
                if (!victim.State.IsAlive) continue;
                Vector3 point = victim.GetComponent<CapsuleCollider>().ClosestPoint(position);
                float distance = Vector3.Distance(position, point);
                int damage = GrenadeRules.DamageAtDistance(distance);
                if (damage == 0 || distance > 0.001f &&
                    Physics.Linecast(position, point, 1, QueryTriggerInteraction.Ignore)) continue;
                Vector3 direction = victim.Eye - position;
                if (direction.sqrMagnitude < 0.000001f) direction = Vector3.up;
                if (!victim.TakeShotDamage(damage, direction)) continue;
                if (thrower == controlled && victim.Friendly != thrower.Friendly) feedback.Hit();
                if (victim == controlled) feedback.Damage();
                if (victim.State.Health == 0)
                    KillFeed.Record(thrower.State.Name, victim.State.Name, thrower.Friendly,
                        Simulation.Elapsed, victim.Friendly, true);
                Report($"手雷击中 {victim.State.Name}。");
            }
        }

        private void ClearGrenades()
        {
            foreach (ThrownGrenade grenade in grenades)
            {
                grenade.Object.SetActive(false);
                Destroy(grenade.Object);
            }
            grenades.Clear();
        }

        private void StepSkirmish(float seconds)
        {
            foreach (SoldierActor actor in actors)
                if (!actor.State.IsAlive) actor.RefreshVisuals(false);
            Skirmish.Tick(seconds, LivingFriends, LivingEnemies, Simulation.IsCasualtyActive || grenades.Count > 0);
            if (!Skirmish.Finished) return;
            SetPause(true);
            Report(Skirmish.Result == SkirmishResult.Victory ? "三对三获胜。" :
                Skirmish.Result == SkirmishResult.Defeat ? "三对三失败。" : "三对三平局。");
        }
    }
}
