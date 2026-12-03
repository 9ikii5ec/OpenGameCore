using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace OpenGameCore.Editor
{
    internal sealed class SetupWindow : EditorWindow
    {
        private static readonly string[] Presets = { "Custom", "Base only", "Story", "2D Action", "RPG" };
        private readonly Dictionary<string, Toggle> toggles = new(StringComparer.Ordinal);
        private readonly Dictionary<string, PackageInfo> installed = new(StringComparer.Ordinal);

        private PopupField<string> preset;
        private Button apply;
        private Button refresh;
        private HelpBox status;

        private static ListRequest listRequest;
        private static AddAndRemoveRequest applyRequest;
        private bool hasPackageList;

        [MenuItem("Tools/Game Core/Setup")]
        private static void Open()
        {
            var window = GetWindow<SetupWindow>("OpenGameCore Setup");
            window.minSize = new Vector2(380, 285);
            window.Show();
        }

        [InitializeOnLoadMethod]
        private static void OfferFirstSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                string preference = "OpenGameCore.SetupOpened." + Hash128.Compute(Application.dataPath);
                if (EditorPrefs.GetBool(preference))
                    return;

                EditorPrefs.SetBool(preference, true);
                Open();
            };
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.style.paddingLeft = 14;
            rootVisualElement.style.paddingRight = 14;
            rootVisualElement.style.paddingTop = 12;
            rootVisualElement.style.paddingBottom = 12;

            var content = new ScrollView();
            content.style.flexGrow = 1;
            rootVisualElement.Add(content);
            var heading = new Label("OpenGameCore modules");
            heading.style.unityFontStyleAndWeight = FontStyle.Bold;
            heading.style.fontSize = 16;
            content.Add(heading);
            content.Add(new Label("Choose modules to install, update, or remove."));

            preset = new PopupField<string>("Preset", Presets.ToList(), 0);
            preset.style.marginTop = 10;
            preset.RegisterValueChangedCallback(change => SelectPreset(change.newValue));
            content.Add(preset);

            toggles.Clear();
            foreach (GameCoreModule module in ModuleCatalog.Modules)
            {
                var toggle = new Toggle(module.Name) { tooltip = module.Description };
                toggle.RegisterValueChangedCallback(_ =>
                {
                    preset.SetValueWithoutNotify(Presets[0]);
                    PreviewSelection();
                });
                toggles.Add(module.PackageName, toggle);
                content.Add(toggle);
            }

            status = new HelpBox { style = { marginTop = 10 } };
            content.Add(status);

            var controls = new VisualElement();
            controls.style.flexDirection = FlexDirection.Row;
            controls.style.marginTop = 8;
            controls.style.flexShrink = 0;
            apply = new Button(ApplySelection) { text = "Apply" };
            refresh = new Button(() => ReadPackages()) { text = "Refresh" };
            controls.Add(apply);
            controls.Add(refresh);
            rootVisualElement.Add(controls);

            EditorApplication.update -= CheckRequests;
            EditorApplication.update += CheckRequests;
            Events.registeredPackages -= OnPackagesChanged;
            Events.registeredPackages += OnPackagesChanged;
            SetControlsEnabled(false);
            if (applyRequest != null)
                ShowStatus("Applying package changes…");
            else if (listRequest == null)
                ReadPackages();
        }

        private void OnDisable()
        {
            EditorApplication.update -= CheckRequests;
            Events.registeredPackages -= OnPackagesChanged;
        }

        private void OnPackagesChanged(PackageRegistrationEventArgs changes)
        {
            if (listRequest == null && applyRequest == null)
                ReadPackages();
        }

        private void SelectPreset(string selection)
        {
            if (selection == Presets[0])
                return;

            bool changedAll = true;
            foreach (GameCoreModule module in ModuleCatalog.Modules)
            {
                Toggle toggle = toggles[module.PackageName];
                bool desired = module.Presets.Contains(selection);
                if (toggle.enabledSelf)
                    toggle.SetValueWithoutNotify(desired);
                else if (toggle.value != desired)
                    changedAll = false;
            }

            if (!changedAll)
                preset.SetValueWithoutNotify(Presets[0]);

            PreviewSelection();
        }

        private IEnumerable<(string Addition, string Removal, string Summary)> GetChanges()
        {
            foreach (GameCoreModule module in ModuleCatalog.Modules)
            {
                Toggle toggle = toggles[module.PackageName];
                if (!toggle.enabledSelf)
                    continue;

                if (!installed.TryGetValue(module.PackageName, out PackageInfo package))
                {
                    if (toggle.value && ModuleCatalog.GetInstallIdentifier(module) is string identifier)
                        yield return (identifier, null, $"Install {module.Name}");
                }
                else if (!toggle.value)
                {
                    yield return (null, module.PackageName, $"Remove {module.Name}");
                }
                else if (ModuleCatalog.TryGetUpdate(module, package, out string update, out string summary))
                {
                    yield return (update, null, summary);
                }
            }
        }

        private void PreviewSelection()
        {
            var changes = GetChanges().ToArray();
            apply.SetEnabled(changes.Length > 0);
            if (changes.Length == 0)
            {
                ShowStatus(string.Empty);
                return;
            }

            string summary = string.Join("\n", changes.Select(change => change.Summary));
            bool removesPackage = changes.Any(change => change.Removal != null);
            if (removesPackage)
                summary += "\nComponents from removed packages will be unavailable until reinstalled.";

            ShowStatus(summary, removesPackage ? HelpBoxMessageType.Warning : HelpBoxMessageType.Info);
        }

        private void ReadPackages(string message = "Checking installed modules…", HelpBoxMessageType type = HelpBoxMessageType.Info)
        {
            hasPackageList = false;
            ShowStatus(message, type);
            SetControlsEnabled(false);
            listRequest = Client.List(offlineMode: true, includeIndirectDependencies: true);
        }

        private void ApplySelection()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ShowStatus("Exit Play Mode before changing packages.", HelpBoxMessageType.Warning);
                return;
            }

            var changes = GetChanges().ToArray();
            if (changes.Length == 0)
            {
                ShowStatus("The selected modules are already up to date.");
                return;
            }

            string[] additions = changes.Select(change => change.Addition).Where(value => value != null).ToArray();
            string[] removals = changes.Select(change => change.Removal).Where(value => value != null).ToArray();
            applyRequest = Client.AddAndRemove(additions, removals);
            SetControlsEnabled(false);
            ShowStatus(string.Join("\n", changes.Select(change => change.Summary)) + "\nApplying package changes…");
        }

        private void CheckRequests()
        {
            if (applyRequest?.IsCompleted == true)
            {
                bool succeeded = applyRequest.Status == StatusCode.Success;
                string message = succeeded ? "Package changes applied." : applyRequest.Error?.message ?? "Package changes failed.";
                applyRequest = null;
                ReadPackages(message, succeeded ? HelpBoxMessageType.Info : HelpBoxMessageType.Error);
                return;
            }

            if (listRequest?.IsCompleted != true)
                return;

            ListRequest completed = listRequest;
            listRequest = null;
            refresh.SetEnabled(true);
            if (completed.Status != StatusCode.Success)
            {
                ShowStatus(completed.Error?.message ?? "Could not read installed packages.", HelpBoxMessageType.Error);
                return;
            }

            installed.Clear();
            foreach (PackageInfo package in completed.Result)
                installed[package.name] = package;

            hasPackageList = true;
            preset.SetValueWithoutNotify(Presets[0]);
            foreach (GameCoreModule module in ModuleCatalog.Modules)
            {
                bool isInstalled = installed.TryGetValue(module.PackageName, out PackageInfo package);
                Toggle toggle = toggles[module.PackageName];
                toggle.SetValueWithoutNotify(isInstalled);
                toggle.tooltip = isInstalled && !ModuleCatalog.CanRemove(package)
                    ? module.Description + " Managed by the project or another package."
                    : module.Description;
            }

            SetControlsEnabled(true);
            if (status.text == "Checking installed modules…")
                PreviewSelection();
        }

        private void SetControlsEnabled(bool enabled)
        {
            refresh.SetEnabled(enabled);
            preset.SetEnabled(enabled && hasPackageList);
            foreach (GameCoreModule module in ModuleCatalog.Modules)
            {
                bool canChange = installed.TryGetValue(module.PackageName, out PackageInfo package)
                    ? ModuleCatalog.CanRemove(package) : ModuleCatalog.GetInstallIdentifier(module) != null;
                toggles[module.PackageName].SetEnabled(enabled && canChange);
            }

            apply.SetEnabled(enabled && hasPackageList && GetChanges().Any());
        }

        private void ShowStatus(string message, HelpBoxMessageType type = HelpBoxMessageType.Info)
        {
            status.text = message;
            status.messageType = type;
            status.style.display = string.IsNullOrEmpty(message) ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
