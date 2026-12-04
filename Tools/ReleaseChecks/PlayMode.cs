using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenGameCore;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

public sealed class ReleaseCheckPlayMode
{
    private const string QuestId = "gatehouse.pass-through-gate";
    private const string QuestInitial = "Find a way past the guard.";
    private const string QuestPermit = "Show the travel permit to the guard.";
    private const string QuestPeace = "Completed: the guard accepted the permit.";
    private const string QuestCombat = "Completed: you defeated the guard.";

    [UnityTest]
    public IEnumerator GatehouseProgressAndEndingsWorkWithPackagesFromTheSelectedRevision()
    {
        string phase = Environment.GetEnvironmentVariable("OGC_CHECK_PHASE");
        string path = Path.Combine(Application.persistentDataPath, "OpenGameCore", "Saves",
            "slot-gatehouse-demo", "state-opengamecore.variables.json");
        string previousSlots = Path.Combine(Application.dataPath, "..", "previous-gatehouse-slots");
        try
        {
            yield return SceneManager.LoadSceneAsync("Gatehouse");
            yield return null;
            var root = Root();
            bool hasAI = RuleRegistry.Runtime.TryGet("ai.start-patrol", RuleBlockKind.Action, out _);
            bool hasQuests = RuleRegistry.Runtime.TryGet("quests.start", RuleBlockKind.Action, out _);
            bool hasInteractions = RuleRegistry.Runtime.TryGet("interactions.configure-target", RuleBlockKind.Action, out _);
            if (hasInteractions && phase != "restore")
            {
                yield return VerifyNearbyInteractions();
                yield return SceneManager.LoadSceneAsync("Gatehouse");
                yield return null;
                root = Root();
            }
            if (hasQuests)
            {
                AssertQuest(root, QuestInitial);
                VerifyQuestRules();
            }
            if (hasAI)
            {
                var guard = GameObject.Find("Gatekeeper Target");
                yield return Until(() => guard.transform.position.x > 0.1f, "Guard did not patrol.");
                Click(root.Q<Button>("approach-guard"));
                yield return Until(() => root.Q<Label>("guard-state").text == "Guard: Alert", "Guard did not detect the visitor.");
                Assert.That(root.Q<Label>(className: "ogc-dialogue__line").text, Does.Contain("Who sent you"));
            }
            else
            {
                Speak(root);
                yield return null;
            }

            Assert.That(Peace(root).enabledSelf, Is.False);
            if (phase != "restore")
            {
                Click(root.Q<Button>("find-permit"));
                yield return null;
                Assert.That(Peace(root).enabledSelf, Is.True);
                Assert.That(File.ReadAllText(path), Does.Contain("opengamecore.inventory"));
                if (hasQuests)
                {
                    AssertQuest(root, QuestPermit);
                    Assert.That(File.ReadAllText(path), Does.Contain("opengamecore.quests"));
                }
            }

            if (phase == "seed")
            {
                if (hasQuests)
                {
                    var active = File.ReadAllBytes(path);
                    Directory.CreateDirectory(previousSlots);
                    Click(Peace(root));
                    yield return null;
                    AssertQuest(root, QuestPeace);
                    if (hasInteractions)
                        OpenGate(root);
                    File.Copy(path, Path.Combine(previousSlots, "peaceful.json"));
                    yield return CompleteManualFight();
                    if (hasInteractions)
                        OpenGate(Root());
                    File.Copy(path, Path.Combine(previousSlots, "combat.json"));
                    File.WriteAllBytes(path, active);
                }
                yield break;
            }

            yield return SceneManager.LoadSceneAsync("Gatehouse");
            yield return null;
            root = Root();
            Speak(root);
            yield return null;
            Assert.That(Peace(root).enabledSelf, Is.False);
            Click(root.Q<Button>("load-outcome"));
            yield return null;
            Assert.That(root.Q<Label>("load-status").text, Is.EqualTo("Saved state loaded."));
            Assert.That(Peace(root).enabledSelf, Is.True);
            if (hasQuests)
                AssertQuest(root, QuestPermit);
            var game = Object.FindFirstObjectByType<GameContext>();
            var condition = new RuleBlock("inventory.has-item", VariableValue.From("gatehouse.travel-permit"), VariableValue.From(1));
            Assert.That(RuleEngine.EvaluateConditions(new[] { condition }, game.CreateRuleContext(game.gameObject),
                RuleRegistry.Runtime), Is.EqualTo(RuleResult.Succeeded));
            Click(Peace(root));
            yield return null;
            Assert.That(root.Q<Label>("outcome").text, Does.Contain("Passage granted"));

            if (hasQuests)
            {
                AssertQuest(root, QuestPeace);
                if (hasInteractions)
                    OpenGate(root);
                yield return VerifyRestoredEnding(QuestPeace, "Passage granted", hasInteractions);

                yield return CompleteManualFight();
                if (hasInteractions)
                    OpenGate(Root());
                yield return VerifyRestoredEnding(QuestCombat, "Guard defeated", hasInteractions);

                if (phase == "restore" && Directory.Exists(previousSlots))
                {
                    File.Copy(Path.Combine(previousSlots, "peaceful.json"), path, overwrite: true);
                    yield return VerifyRestoredEnding(QuestPeace, "Passage granted", hasInteractions);
                    File.Copy(Path.Combine(previousSlots, "combat.json"), path, overwrite: true);
                    yield return VerifyRestoredEnding(QuestCombat, "Guard defeated", hasInteractions);
                }
            }

            if (hasAI)
            {
                if (hasQuests)
                {
                    yield return SceneManager.LoadSceneAsync("Gatehouse");
                    yield return null;
                    root = Root();
                }
                Click(root.Q<Button>("charge-guard"));
                yield return Until(() => root.Q<Label>("outcome").text.Contains("Guard defeated"),
                    "Detection did not route a charge to combat.");
                if (hasQuests)
                {
                    AssertQuest(root, QuestCombat);
                    yield return VerifyRestoredEnding(QuestCombat, "Guard defeated");
                }
            }
        }
        finally
        {
            if (phase != "seed" && File.Exists(path))
                File.Delete(path);
        }
    }

    private static IEnumerator CompleteManualFight()
    {
        yield return SceneManager.LoadSceneAsync("Gatehouse");
        yield return null;
        var root = Root();
        AssertQuest(root, QuestInitial);
        Speak(root);
        yield return null;
        Click(Choice(root, "challenge"));
        yield return null;
        Click(Choice(root, "strike"));
        yield return null;
        AssertQuest(root, QuestCombat);
        Assert.That(root.Q<Label>("outcome").text, Does.Contain("Guard defeated"));
    }

    private static IEnumerator VerifyNearbyInteractions()
    {
        var root = Root();
        var visitor = GameObject.Find("Gatehouse Visitor").transform;
        var guard = GameObject.Find("Gatekeeper Target");
        yield return Until(() => GameObject.Find("Gatehouse Permit") != null, "The nearby permit was not initialized.");
        var permit = GameObject.Find("Gatehouse Permit");
        var gate = GameObject.Find("Gatehouse Door");
        var component = Type.GetType("OpenGameCore.Interactions.Interactable, OpenGameCore.Interactions", true);
        foreach (var target in new[] { guard, permit, gate })
            Assert.That(target.GetComponent(component), Is.Not.Null, target.name);

        var use = root.Q<Button>("world-use");
        Assert.That(use.enabledSelf, Is.False);
        Key(root, KeyCode.E);
        Assert.That(permit.activeSelf, Is.True, "An interaction at a distance has no effect.");
        for (int step = 0; step < 4; step++)
        {
            Key(root, KeyCode.A);
            Key(root, KeyCode.W);
        }
        Assert.That(Vector3.Distance(visitor.position, permit.transform.position), Is.LessThan(0.01f));
        Assert.That(use.text, Does.Contain("Pick up the travel permit"));
        Key(root, KeyCode.E);
        Assert.That(permit.activeSelf, Is.False);

        visitor.position = guard.transform.position + Vector3.forward;
        yield return Until(() => use.text.Contains("Talk to the guard"), "The guard's nearby prompt was missing.");
        Key(root, KeyCode.E);
        yield return null;
        Assert.That(Peace(root).enabledSelf, Is.True);

        visitor.position = gate.transform.position + Vector3.right;
        yield return Until(() => use.text.Contains("Open the gate"), "The gate's nearby prompt was missing.");
        Key(root, KeyCode.E);
        Assert.That(root.Q<Label>("world-feedback").text, Is.EqualTo("The gate is still locked."));
        Assert.That(gate.transform.Find("Door leaf").localPosition.z, Is.EqualTo(0f));
    }

    private static void OpenGate(VisualElement root)
    {
        var gate = GameObject.Find("Gatehouse Door");
        GameObject.Find("Gatehouse Visitor").transform.position = gate.transform.position + Vector3.right;
        Key(root, KeyCode.E);
        Assert.That(root.Q<Label>("world-feedback").text, Is.EqualTo("The gate is open."));
        Assert.That(gate.transform.Find("Door leaf").localPosition.z, Is.GreaterThan(2f));
    }

    private static IEnumerator VerifyRestoredEnding(string journal, string outcome, bool gateOpen = false)
    {
        yield return SceneManager.LoadSceneAsync("Gatehouse");
        yield return null;
        var root = Root();
        AssertQuest(root, QuestInitial);
        Click(root.Q<Button>("load-outcome"));
        yield return null;
        Assert.That(root.Q<Label>("load-status").text, Is.EqualTo("Saved state loaded."));
        Assert.That(root.Q<Label>("outcome").text, Does.Contain(outcome));
        AssertQuest(root, journal);
        if (gateOpen)
        {
            var leaf = GameObject.Find("Gatehouse Door").transform.Find("Door leaf");
            yield return Until(() => leaf.localPosition.z > 2f, "The saved gate state was not restored.");
        }
        Speak(root);
        yield return null;
        Assert.That(Peace(root).enabledSelf, Is.False);
        Assert.That(Choice(root, "challenge").enabledSelf, Is.False);
    }

    private static void VerifyQuestRules()
    {
        var fixture = new GameObject("Quest rule verification");
        try
        {
            var game = fixture.AddComponent<GameContext>();
            RuleContext context = game.CreateRuleContext(fixture);
            Assert.That(RunQuestAction(context, "quests.start", "first"), Is.EqualTo(RuleResult.Succeeded));
            Assert.That(RunQuestAction(context, "quests.advance", "wrong", "second"), Is.EqualTo(RuleResult.ActionFailed));
            Assert.That(RunQuestAction(context, "quests.advance", "first", "second"), Is.EqualTo(RuleResult.Succeeded));
            Assert.That(RunQuestAction(context, "quests.start", "first"), Is.EqualTo(RuleResult.Succeeded));
            var stage = new RuleBlock("quests.stage-equals", VariableValue.From(QuestId), VariableValue.From("second"));
            Assert.That(RuleEngine.EvaluateConditions(new[] { stage }, context, RuleRegistry.Runtime), Is.EqualTo(RuleResult.Succeeded));
            Assert.That(RunQuestAction(context, "quests.complete", "peaceful"), Is.EqualTo(RuleResult.Succeeded));
            Assert.That(RunQuestAction(context, "quests.complete", "combat"), Is.EqualTo(RuleResult.ActionFailed));
        }
        finally
        {
            Object.DestroyImmediate(fixture);
        }
    }

    private static RuleResult RunQuestAction(RuleContext context, string id, params string[] arguments)
    {
        VariableValue[] values = new[] { QuestId }.Concat(arguments).Select(value => VariableValue.From(value)).ToArray();
        var rule = new GameRule("test", Array.Empty<RuleBlock>(), new[] { new RuleBlock(id, values) });
        return RuleEngine.Execute(rule, context, RuleRegistry.Runtime);
    }

    private static void AssertQuest(VisualElement root, string progress) =>
        Assert.That(root.Q<Label>("gatehouse-quest-progress").text, Is.EqualTo(progress));

    private static IEnumerator Until(Func<bool> condition, string message)
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!condition() && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(condition(), Is.True, message);
    }

    private static VisualElement Root() => Object.FindFirstObjectByType<UIDocument>().rootVisualElement;
    private static Button Peace(VisualElement root) => Choice(root, "peace");
    private static Button Choice(VisualElement root, string id) => root.Query<Button>().ToList().Single(button => Equals(button.userData, id));
    private static void Speak(VisualElement root) => Click(root.Query<Button>().ToList().Single(button => button.text == "Speak to the guard"));

    private static void Click(Button button)
    {
        Assert.That(button.enabledInHierarchy, Is.True, button.text);
        using var submit = NavigationSubmitEvent.GetPooled();
        submit.target = button;
        button.SendEvent(submit);
    }

    private static void Key(VisualElement root, KeyCode key)
    {
        var world = root.Q("gatehouse-world");
        using var input = KeyDownEvent.GetPooled('\0', key, EventModifiers.None);
        input.target = world;
        world.SendEvent(input);
    }
}
