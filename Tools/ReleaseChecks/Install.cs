using System;
using System.Linq;
using System.Reflection;
using OpenGameCore;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.PackageManager.UI;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static class ReleaseCheckInstall
{
    private const string Prefix = "com.opengamecore.";
    private const string StepKey = "OpenGameCore.ReleaseCheck.Step";
    private const string PackagesKey = "OpenGameCore.ReleaseCheck.Packages";
    private static bool Upgrading => Environment.GetEnvironmentVariable("OGC_CHECK_PHASE") == "restore";

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (SessionState.GetInt(StepKey, -1) >= 0)
            EditorApplication.update += Tick;
    }

    public static void Run()
    {
        SessionState.SetInt(StepKey, 0);
        Resume();
    }

    private static void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        try
        {
            var installed = PackageInfo.GetAllRegisteredPackages().Where(package => package.name.StartsWith(Prefix, StringComparison.Ordinal))
                .ToDictionary(package => package.name, StringComparer.Ordinal);
            var core = installed[Prefix + "base"];
            if (core.git == null || core.git.hash != Environment.GetEnvironmentVariable("OGC_CHECK_COMMIT"))
                throw new InvalidOperationException("Base did not resolve to the requested Git revision.");

            int step = SessionState.GetInt(StepKey, -1);
            if (step == 3)
            {
                if (installed.Count != 1 || !TryGetSetup(out var window, out var type))
                    return;

                string[] selection = SessionState.GetString(PackagesKey, "").Split(';');
                foreach (Toggle toggle in window.rootVisualElement.Query<Toggle>().ToList())
                    toggle.value = selection.Contains(Prefix + toggle.label.ToLowerInvariant());
                SessionState.SetInt(StepKey, 1);
                Apply(window, type);
                return;
            }

            if (step == 0)
            {
                if (!TryGetSetup(out var window, out var type))
                    return;
                var root = window.rootVisualElement;

                if (!Upgrading)
                    SelectPreset(window, type, "RPG");
                string[] selection = root.Query<Toggle>().ToList().Where(toggle => toggle.value)
                    .Select(toggle => Prefix + toggle.label.ToLowerInvariant()).ToArray();
                string[] required = { Prefix + "dialogue", Prefix + "saves", Prefix + "combat", Prefix + "inventory" };
                var version = new Version(core.version.Split('-')[0]);
                if (required.Except(selection).Any() || (!Upgrading
                    && ((version >= new Version(0, 4) && !selection.Contains(Prefix + "ai"))
                        || (version >= new Version(0, 6) && !selection.Contains(Prefix + "quests"))
                        || (version >= new Version(0, 8) && !selection.Contains(Prefix + "interactions")))))
                    throw new InvalidOperationException("Setup did not select the expected modules.");

                if (Upgrading)
                {
                    if (!selection.OrderBy(name => name).SequenceEqual(installed.Keys.Where(name => name != core.name).OrderBy(name => name))
                        || installed.Values.Where(package => package != core).Any(package => package.git?.hash == core.git.hash))
                        throw new InvalidOperationException("The update check requires selected modules from the old revision.");
                    if (Environment.GetEnvironmentVariable("OGC_CHECK_LEGACY") == "1")
                    {
                        SessionState.SetString(PackagesKey, string.Join(";", selection));
                        SessionState.SetInt(StepKey, 3);
                        SelectPreset(window, type, "Base only");
                        Apply(window, type);
                        return;
                    }

                    if (!root.Query<HelpBox>().ToList().Any(box => box.text.Contains("Update ")))
                        throw new InvalidOperationException("Setup did not preview the updates.");
                }

                SessionState.SetString(PackagesKey, string.Join(";", selection));
                SessionState.SetInt(StepKey, 1);
                Apply(window, type);
                return;
            }

            string[] expected = SessionState.GetString(PackagesKey, "").Split(';');
            if (expected.Any(name => !installed.TryGetValue(name, out var package) || package.git?.hash != core.git.hash))
                return;
            if (installed.Count != expected.Length + 1)
                throw new InvalidOperationException("Apply changed the module selection.");

            string scene = $"Assets/Samples/OpenGameCore Dialogue/{core.version}/Gatehouse/Gatehouse.unity";
            if (step == 1)
            {
                var sample = Sample.FindByPackage(Prefix + "dialogue", core.version).Single(item => item.displayName == "Gatehouse");
                SessionState.SetInt(StepKey, 2);
                if (!sample.Import(Sample.ImportOptions.OverridePreviousImports))
                    throw new InvalidOperationException("Could not import Gatehouse.");
                AssetDatabase.Refresh();
                return;
            }

            if (Type.GetType("OpenGameCore.Samples.GatehouseHud, OpenGameCore.Gatehouse.Sample") == null)
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                throw new InvalidOperationException("Gatehouse scene is unavailable.");

            if (new Version(core.version.Split('-')[0]) >= new Version(0, 7) && expected.Contains(Prefix + "quests"))
                VerifyQuestAuthoring(scene);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene, true) };
            PlayerSettings.companyName = "OpenGameCore.ReleaseChecks";
            PlayerSettings.productName = Environment.GetEnvironmentVariable("OGC_CHECK_ID");
            SessionState.EraseInt(StepKey);
            Debug.Log($"OGC_RELEASE_INSTALL_PASS: {core.version} / {core.git.hash} / {expected.Length} optional modules.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            SessionState.EraseInt(StepKey);
            EditorApplication.Exit(1);
        }
    }

    private static void VerifyQuestAuthoring(string scene)
    {
        EditorSceneManager.OpenScene(scene);
        var runner = UnityEngine.Object.FindFirstObjectByType<RuleRunner>();
        var serialized = new SerializedObject(runner);
        var inspector = Type.GetType("OpenGameCore.Editor.RuleBlockInspector, OpenGameCore.Base.Editor", true);
        var getIssue = inspector.GetMethod("GetIssue");
        var selectOption = inspector.GetMethod("SelectArgumentOption");
        var rules = serialized.FindProperty("rules");
        int checks = 0;
        for (int rule = 0; rule < rules.arraySize; rule++)
        {
            var actions = rules.GetArrayElementAtIndex(rule).FindPropertyRelative("actions");
            for (int index = 0; index < actions.arraySize; index++)
            {
                var block = actions.GetArrayElementAtIndex(index);
                string blockId = block.FindPropertyRelative("typeId").stringValue;
                if (blockId is not ("quests.start" or "quests.advance" or "quests.complete"))
                    continue;

                if (getIssue.Invoke(null, new object[] { block, RuleBlockKind.Action }) != null)
                    throw new InvalidOperationException($"Gatehouse has an invalid saved {blockId} rule.");

                var arguments = block.FindPropertyRelative("arguments");
                for (int argument = 0; argument < arguments.arraySize; argument++)
                {
                    var value = arguments.GetArrayElementAtIndex(argument).FindPropertyRelative("stringValue");
                    string original = value.stringValue;
                    const string bad = "release-check.invalid-id";
                    value.stringValue = bad;
                    string issue = (string)getIssue.Invoke(null, new object[] { block, RuleBlockKind.Action });
                    if (issue == null || !issue.Contains(bad)
                        || !(bool)selectOption.Invoke(null, new object[] { block, argument, original }))
                        throw new InvalidOperationException($"Quest inspector validation failed for {blockId}.");
                    checks++;
                }
            }
        }
        serialized.Update();
        if (checks == 0)
            throw new InvalidOperationException("No authored Gatehouse quest rules were found.");
        Debug.Log($"OGC_RELEASE_QUEST_AUTHORING_PASS: {checks} invalid IDs detected in Edit Mode.");
    }

    internal static bool TryGetSetup(out EditorWindow window, out Type type)
    {
        type = Type.GetType("OpenGameCore.Editor.SetupWindow, OpenGameCore.Base.Editor", true);
        window = EditorWindow.GetWindow(type);
        var root = window.rootVisualElement;
        if (root.Q<Button>() == null)
            type.GetMethod("CreateGUI").Invoke(window, null);
        return root.Query<Button>().ToList().Single(button => button.text == "Refresh").enabledSelf;
    }

    internal static void SelectPreset(EditorWindow window, Type type, string preset) =>
        type.GetMethod("SelectPreset", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window, new object[] { preset });

    internal static void Apply(EditorWindow window, Type type)
    {
        if (!window.rootVisualElement.Query<Button>().ToList().Single(button => button.text == "Apply").enabledSelf)
            throw new InvalidOperationException("Setup did not enable Apply.");
        type.GetMethod("ApplySelection", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window, null);
    }
}
