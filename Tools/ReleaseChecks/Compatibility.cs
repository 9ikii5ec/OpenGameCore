using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenGameCore;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static class ReleaseCheckCompatibility
{
    private const string Prefix = "com.opengamecore.";
    private const string StepKey = "OpenGameCore.ReleaseCheck.CompatibilityStep";
    private const string ScenePath = "Assets/CompatibilityCheck.unity";
    private const string MoveBlock = "movement.set-input-2d";
    private static readonly string[] ActionModules = { "ai", "combat", "movement" };
    private static readonly string[] RpgModules = { "ai", "combat", "dialogue", "interactions", "inventory", "movement", "quests", "saves" };
    private static readonly (string Preset, string Label, string[] Modules)[] Configurations =
    {
        ("Base only", "Base only", Array.Empty<string>()),
        ("Story", "Story", new[] { "dialogue", "quests", "saves" }),
        ("2D Action", "2D Action", ActionModules),
        ("2D Action", "Movement removed", new[] { "ai", "combat" }),
        ("2D Action", "Movement restored", ActionModules),
        ("RPG", "RPG", RpgModules),
        ("RPG", "RPG with optional Input", RpgModules.Append("input").ToArray()),
        ("2D Action", "2D Action retained for runtime checks", ActionModules)
    };

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetInt(StepKey, -1) >= 0)
            EditorApplication.update += Tick;
    }

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var runner = new GameObject("Serialized rule").AddComponent<RuleRunner>();
        typeof(RuleRunner).GetField("rules", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(runner, new List<GameRule>
        {
            new("release-check.move", Array.Empty<RuleBlock>(), new[]
            {
                new RuleBlock(MoveBlock, VariableValue.From(0.75f), VariableValue.From(-0.25f))
            })
        });
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new InvalidOperationException("The compatibility scene could not be saved.");
        SessionState.SetInt(StepKey, 0);
        Resume();
    }

    private static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        try
        {
            var installed = PackageInfo.GetAllRegisteredPackages()
                .Where(package => package.name.StartsWith(Prefix, StringComparison.Ordinal))
                .ToDictionary(package => package.name, StringComparer.Ordinal);
            string revision = Environment.GetEnvironmentVariable("OGC_CHECK_COMMIT");
            if (!installed.TryGetValue(Prefix + "base", out var core) || core.git?.hash != revision)
                throw new InvalidOperationException("Base did not resolve to the requested Git revision.");

            int step = SessionState.GetInt(StepKey, -1);
            var current = Configurations[step];
            var expected = new HashSet<string>(current.Modules.Select(module => Prefix + module), StringComparer.Ordinal);
            if (!expected.SetEquals(installed.Keys.Where(name => name != core.name)))
                return;
            if (installed.Values.Any(package => package.git?.hash != revision))
                throw new InvalidOperationException("An installed module resolved to a different revision than Base.");

            if (!ReleaseCheckInstall.TryGetSetup(out var window, out var type))
                return;
            VerifySerializedRule(expected.Contains(Prefix + "movement"));
            if (expected.Contains(Prefix + "input"))
                ReleaseContractCheck.Verify(new Version(core.version.Split('-')[0]));
            Debug.Log($"OGC_COMPAT_CONFIGURATION_PASS: {current.Label}.");
            if (step == Configurations.Length - 1)
            {
                Debug.Log($"OGC_COMPAT_INSTALL_PASS: {core.version} / {revision}.");
                Finish(0);
                return;
            }

            var next = Configurations[step + 1];
            ReleaseCheckInstall.SelectPreset(window, type, next.Preset);
            var toggles = window.rootVisualElement.Query<Toggle>().ToList();
            if (next.Label == "Movement removed")
                toggles.Single(toggle => toggle.label == "Movement").value = false;
            if (next.Modules.Contains("input"))
                toggles.Single(toggle => toggle.label == "Input").value = true;
            var selected = toggles.Where(toggle => toggle.value).Select(toggle => toggle.label.ToLowerInvariant());
            if (!new HashSet<string>(selected, StringComparer.Ordinal).SetEquals(next.Modules))
                throw new InvalidOperationException($"Setup selected unexpected modules for {next.Label}.");
            SessionState.SetInt(StepKey, step + 1);
            ReleaseCheckInstall.Apply(window, type);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    private static void VerifySerializedRule(bool movementInstalled)
    {
        EditorSceneManager.OpenScene(ScenePath);
        var runner = UnityEngine.Object.FindFirstObjectByType<RuleRunner>();
        var serialized = new SerializedObject(runner);
        var action = serialized.FindProperty("rules").GetArrayElementAtIndex(0)
            .FindPropertyRelative("actions").GetArrayElementAtIndex(0);
        var id = action.FindPropertyRelative("typeId");
        var arguments = action.FindPropertyRelative("arguments");
        if (id.stringValue != MoveBlock || arguments.arraySize != 2
            || arguments.GetArrayElementAtIndex(0).FindPropertyRelative("floatValue").floatValue != 0.75f
            || arguments.GetArrayElementAtIndex(1).FindPropertyRelative("floatValue").floatValue != -0.25f)
            throw new InvalidOperationException("Package changes did not retain the serialized rule.");

        var inspector = Type.GetType("OpenGameCore.Editor.RuleBlockInspector, OpenGameCore.Base.Editor", true);
        var getIssue = inspector.GetMethod("GetIssue");
        string Issue(RuleBlockKind kind) => (string)getIssue.Invoke(null, new object[] { action, kind });
        string movementIssue = Issue(RuleBlockKind.Action);
        if (movementInstalled)
        {
            if (movementIssue != null)
                throw new InvalidOperationException($"The inspector rejected the installed movement action: {movementIssue}");
            string wrongKindIssue = Issue(RuleBlockKind.Condition);
            if (wrongKindIssue?.Contains("registered as an action") != true)
                throw new InvalidOperationException($"The inspector did not identify an action used as a condition: {wrongKindIssue}");
            id.stringValue = "movement.unknown-block";
            if (Issue(RuleBlockKind.Action)?.Contains("Check the block ID in OpenGameCore Movement (com.opengamecore.movement)") != true)
                throw new InvalidOperationException("The inspector did not distinguish an invalid ID from a missing package.");
        }
        else if (movementIssue?.Contains("Install OpenGameCore Movement (com.opengamecore.movement)") != true)
        {
            throw new InvalidOperationException("The missing-block warning did not name the package to install.");
        }

        id.stringValue = "external.unknown-block";
        if (Issue(RuleBlockKind.Action) != "Block 'external.unknown-block' is unavailable. Its settings are retained.")
            throw new InvalidOperationException("The inspector should not attribute a third-party block to an OpenGameCore module.");
        id.stringValue = "input.interact";
        if (Issue(RuleBlockKind.Action) != "Block 'input.interact' is unavailable. Its settings are retained.")
            throw new InvalidOperationException("The Input integration does not provide rule blocks.");
    }

    public static void BuildPlayer()
    {
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Environment.GetEnvironmentVariable("OGC_CHECK_PLAYER"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        });
        if (build.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException($"Player build failed with {build.summary.totalErrors} errors.");
        Debug.Log("OGC_COMPAT_BUILD_PASS");
    }

    private static void Finish(int exitCode)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseInt(StepKey);
        EditorApplication.Exit(exitCode);
    }
}
