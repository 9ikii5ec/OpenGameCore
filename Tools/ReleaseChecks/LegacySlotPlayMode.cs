using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using OpenGameCore;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class ReleaseCheckLegacySlots
{
    [Test]
    public void ReadsVariableOnlySlotWrittenByVersion010()
    {
        var host = new GameObject("Legacy variable slot check");
        var game = host.AddComponent<GameContext>();
        string slot = NewSlot();
        string path = SlotPath(slot);
        string fixture = Path.Combine(Application.dataPath, "..", "Fixtures", "v0.1.0-variables.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        try
        {
            File.Copy(fixture, path);
            Assert.That(Run(game, "saves.load-slot", slot), Is.EqualTo(RuleResult.Succeeded));
            AssertValue(game, "legacy.has-permit", VariableValue.From(true));
            AssertValue(game, "legacy.coins", VariableValue.From(7));
            AssertValue(game, "legacy.speed", VariableValue.From(2.5f));
            AssertValue(game, "legacy.chapter", VariableValue.From("Gatehouse"));

            var unknownVersion = File.ReadAllText(fixture).Replace("\"version\":1", "\"version\":99");
            Assert.That(unknownVersion, Does.Contain("\"version\":99"));
            File.WriteAllText(path, unknownVersion);
            game.Variables.TrySet("legacy.coins", VariableValue.From(9));
            Assert.That(Run(game, "saves.load-slot", slot), Is.EqualTo(RuleResult.ActionFailed));
            AssertValue(game, "legacy.coins", VariableValue.From(9));
        }
        finally
        {
            RemoveSlot(path);
            Object.Destroy(host);
        }
    }

    [UnityTest]
    public IEnumerator SavesKeepSectionsFromTemporarilyUnavailableParticipants()
    {
        var host = new GameObject("Optional save participant check");
        var game = host.AddComponent<GameContext>();
        var participant = host.AddComponent<ReleaseCheckSaveParticipant>();
        string slot = NewSlot();
        string path = SlotPath(slot);
        participant.State = "progress before module removal";

        try
        {
            Assert.That(Run(game, "saves.save-slot", slot), Is.EqualTo(RuleResult.Succeeded));
            Object.Destroy(participant);
            yield return null;
            game.Variables.TrySet("coins", VariableValue.From(12));
            Assert.That(Run(game, "saves.save-slot", slot), Is.EqualTo(RuleResult.Succeeded));

            var restoredParticipant = host.AddComponent<ReleaseCheckSaveParticipant>();
            game.Variables.TrySet("coins", VariableValue.From(0));
            Assert.That(Run(game, "saves.load-slot", slot), Is.EqualTo(RuleResult.Succeeded));
            AssertValue(game, "coins", VariableValue.From(12));
            Assert.That(restoredParticipant.State, Is.EqualTo("progress before module removal"));
        }
        finally
        {
            RemoveSlot(path);
            Object.Destroy(host);
        }
    }

    private static RuleResult Run(GameContext game, string block, string slot)
    {
        var rule = new GameRule("release-check", Array.Empty<RuleBlock>(), new[] { new RuleBlock(block, VariableValue.From(slot)) });
        return RuleEngine.Execute(rule, game.CreateRuleContext(game.gameObject), RuleRegistry.Runtime);
    }

    private static void AssertValue(GameContext game, string key, VariableValue expected)
    {
        Assert.That(game.Variables.TryGet(key, out VariableValue actual), Is.True, key);
        Assert.That(actual, Is.EqualTo(expected), key);
    }

    private static string NewSlot() => "release-check-" + Guid.NewGuid().ToString("N");

    private static string SlotPath(string slot) => Path.Combine(Application.persistentDataPath,
        "OpenGameCore", "Saves", "slot-" + slot, "state-opengamecore.variables.json");

    private static void RemoveSlot(string path)
    {
        File.Delete(path);
        string directory = Path.GetDirectoryName(path);
        if (Directory.Exists(directory))
            Directory.Delete(directory);
    }
}
