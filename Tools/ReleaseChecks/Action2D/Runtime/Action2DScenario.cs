using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenGameCore.AI;
using OpenGameCore.Combat;
using OpenGameCore.Movement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenGameCore.ReleaseChecks
{
    public sealed class Action2DScenario : IDisposable
    {
        private readonly List<GameObject> objects = new();

        public IEnumerator Move()
        {
            var game = NewObject("game").AddComponent<GameContext>();
            var player = NewObject("player");
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.25f;
            var motor = player.AddComponent<TopDownMotor2D>();

            Execute(game, player, "movement.set-input-2d", F(1), F(1));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Require(Mathf.Abs(body.linearVelocity.magnitude - 5f) < 0.01f
                && Vector2.Distance(motor.Facing, Vector2.one.normalized) < 0.01f, "Diagonal movement was not normalized.");

            body.position = Vector2.zero;
            var wall = NewObject("wall");
            wall.transform.position = Vector2.right;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 4f);
            Physics2D.SyncTransforms();
            Execute(game, player, "movement.set-input-2d", F(1), F(0));
            yield return new WaitForSeconds(0.4f);
            Require(body.position.x > 0.5f && body.position.x < 0.8f, "The motor did not stop at the wall.");

            motor.enabled = false;
            yield return new WaitForFixedUpdate();
            Require(body.linearVelocity == Vector2.zero, "The disabled motor left the body moving.");
        }

        public IEnumerator Patrol()
        {
            var game = NewObject("game").AddComponent<GameContext>();
            var player = NewObject("player");
            player.tag = "Player";
            player.transform.position = new Vector3(-6, 0, 8);
            var guard = NewObject("guard");
            var body = guard.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            var signals = new List<string>();
            game.Signals.Raised += signal => { if (signal.Target == guard) signals.Add(signal.Name); };

            Execute(game, guard, "ai.start-patrol-2d", F(2), F(2), F(1), F(0.1f));
            yield return Await(() => body.position.x > 0.2f, "The 2D guard did not patrol.");
            player.transform.position = new Vector3(body.position.x, 0, 8);
            yield return Await(() => guard.GetComponent<PatrolAgent>().State == PatrolState.Alert,
                "The 2D guard did not detect the player across Z.");
            float alertPosition = body.position.x;
            yield return new WaitForSeconds(0.1f);
            Require(Mathf.Abs(body.position.x - alertPosition) < 0.05f, "The alerted guard kept patrolling.");

            player.transform.position = new Vector3(-6, 0, 8);
            yield return Await(() => signals.Contains(PatrolAgent.PatrolResumedSignal), "The guard did not resume its route.");
            Require(signals.SequenceEqual(new[]
            {
                PatrolAgent.DetectedSignal, PatrolAgent.LostTargetSignal, PatrolAgent.PatrolResumedSignal
            }), "Patrol signals arrived in the wrong order.");

            player.transform.position = new Vector3(0, 0, 8);
            var worldGuard = NewObject("world guard");
            Execute(game, worldGuard, "ai.start-patrol", F(2), F(2), F(1), F(0.1f));
            yield return Await(() => worldGuard.transform.position.x > 0.2f, "The world patrol did not move.");
            Require(worldGuard.GetComponent<PatrolAgent>().State == PatrolState.Patrolling,
                "The world patrol should consider depth when detecting the player.");
        }

        public IEnumerator Melee()
        {
            var game = NewObject("game").AddComponent<GameContext>();
            var listener = NewObject("rule listener");
            listener.SetActive(false);
            var runner = listener.AddComponent<RuleRunner>();
            SetField(runner, "context", game);
            SetField(runner, "rules", new List<GameRule>
            {
                new("combat.attack-hit", Array.Empty<RuleBlock>(), new[]
                {
                    new RuleBlock("combat.apply-damage", VariableValue.From(10))
                })
            });
            listener.SetActive(true);

            var attacker = NewObject("attacker");
            var attack = attacker.AddComponent<MeleeAttack2D>();
            SetField(attack, "context", game);
            SetField(attack, "targetLayers", (LayerMask)1);
            var attackerHealth = AddHurtbox(game, attacker, new Vector2(0.75f, 0f));
            var nearest = AddTarget(game, "nearest", 0.8f);
            var farther = AddTarget(game, "farther", 1.11f);
            var excluded = AddTarget(game, "excluded", 0.75f, layer: 2);
            Physics2D.SyncTransforms();

            var hitTargets = new List<GameObject>();
            game.Signals.Raised += signal => { if (signal.Name == "combat.attack-hit") hitTargets.Add(signal.Target); };
            Execute(game, attacker, "combat.attack-2d", F(1), F(0));
            Execute(game, attacker, "combat.attack-2d", F(0), F(0));
            Require(hitTargets.SequenceEqual(new[] { nearest.gameObject }) && nearest.CurrentHealth == 10
                && farther.CurrentHealth == 20 && excluded.CurrentHealth == 20 && attackerHealth.CurrentHealth == 20,
                "The attack hit the wrong target or bypassed cooldown.");

            yield return new WaitForSeconds(0.4f);
            Execute(game, attacker, "combat.attack-2d", F(0), F(0));
            Require(nearest.CurrentHealth == 0 && hitTargets.Count == 2, "The second swing did not defeat the target.");

            yield return new WaitForSeconds(0.4f);
            Execute(game, attacker, "combat.attack-2d", F(0), F(0));
            Require(farther.CurrentHealth == 10 && hitTargets.Last() == farther.gameObject, "A defeated target intercepted a hit.");

            yield return new WaitForSeconds(0.4f);
            Execute(game, attacker, "combat.attack-2d", F(-1), F(0));
            Require(hitTargets.Count == 3, "A missed swing emitted a hit signal.");
        }

        private Health AddTarget(GameContext game, string label, float x, int layer = 0)
        {
            var target = NewObject(label);
            target.transform.position = Vector2.right * x;
            target.layer = layer;
            return AddHurtbox(game, target, Vector2.zero);
        }

        private Health AddHurtbox(GameContext game, GameObject target, Vector2 offset)
        {
            Execute(game, target, "combat.initialize-health", VariableValue.From(20));
            var child = new GameObject("hurtbox") { layer = target.layer };
            child.transform.SetParent(target.transform, false);
            child.transform.localPosition = offset;
            child.AddComponent<CircleCollider2D>().radius = 0.1f;
            return target.GetComponent<Health>();
        }

        private static IEnumerator Await(Func<bool> condition, string message)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Require(condition(), message);
        }

        private static VariableValue F(float value) => VariableValue.From(value);

        private static void Execute(GameContext game, GameObject target, string id, params VariableValue[] args)
        {
            var rule = new GameRule("release-check", Array.Empty<RuleBlock>(), new[] { new RuleBlock(id, args) });
            var result = RuleEngine.Execute(rule, game.CreateRuleContext(target), RuleRegistry.Runtime);
            Require(result == RuleResult.Succeeded, $"Rule '{id}' returned {result}.");
        }

        private static void SetField(object instance, string name, object value) =>
            instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(instance, value);

        private static void Require(bool expected, string message)
        {
            if (!expected)
                throw new InvalidOperationException(message);
        }

        private GameObject NewObject(string label)
        {
            var result = new GameObject(label);
            objects.Add(result);
            return result;
        }

        public void Dispose()
        {
            foreach (GameObject item in objects)
                Object.Destroy(item);
            objects.Clear();
        }
    }
}
