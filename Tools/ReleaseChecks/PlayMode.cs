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
    [UnityTest]
    public IEnumerator PatrolAndPermitWorkWithPackagesFromTheSelectedRevision()
    {
        string phase = Environment.GetEnvironmentVariable("OGC_CHECK_PHASE");
        string path = Path.Combine(Application.persistentDataPath, "OpenGameCore", "Saves",
            "slot-gatehouse-demo", "state-opengamecore.variables.json");
        try
        {
            yield return SceneManager.LoadSceneAsync("Gatehouse");
            yield return null;
            var root = Root();
            bool hasAI = RuleRegistry.Runtime.TryGet("ai.start-patrol", RuleBlockKind.Action, out _);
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
            }

            if (phase == "seed")
                yield break;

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
            var game = Object.FindFirstObjectByType<GameContext>();
            var condition = new RuleBlock("inventory.has-item", VariableValue.From("gatehouse.travel-permit"), VariableValue.From(1));
            Assert.That(RuleEngine.EvaluateConditions(new[] { condition }, game.CreateRuleContext(game.gameObject),
                RuleRegistry.Runtime), Is.EqualTo(RuleResult.Succeeded));
            Click(Peace(root));
            yield return null;
            Assert.That(root.Q<Label>("outcome").text, Does.Contain("Passage granted"));

            if (hasAI)
            {
                Click(root.Q<Button>("charge-guard"));
                yield return Until(() => root.Q<Label>("outcome").text.Contains("Guard defeated"),
                    "Detection did not route a charge to combat.");
            }
        }
        finally
        {
            if (phase != "seed" && File.Exists(path))
                File.Delete(path);
        }
    }

    private static IEnumerator Until(Func<bool> condition, string message)
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!condition() && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(condition(), Is.True, message);
    }

    private static VisualElement Root() => Object.FindFirstObjectByType<UIDocument>().rootVisualElement;
    private static Button Peace(VisualElement root) => root.Query<Button>().ToList().Single(button => Equals(button.userData, "peace"));
    private static void Speak(VisualElement root) => Click(root.Query<Button>().ToList().Single(button => button.text == "Speak to the guard"));

    private static void Click(Button button)
    {
        Assert.That(button.enabledInHierarchy, Is.True, button.text);
        using var submit = NavigationSubmitEvent.GetPooled();
        submit.target = button;
        button.SendEvent(submit);
    }
}
