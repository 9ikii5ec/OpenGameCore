using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.PackageManager;

namespace OpenGameCore.Editor
{
    internal sealed class GameCoreModule
    {
        public string Name { get; }
        public string BlockPrefix { get; }
        public string PackageName { get; }
        public string Description { get; }
        public IReadOnlyList<string> Presets { get; }

        public GameCoreModule(string name, string suffix, string description, params string[] presets)
            : this(name, suffix, description, providesRuleBlocks: true, presets)
        {
        }

        public GameCoreModule(string name, string suffix, string description, bool providesRuleBlocks, params string[] presets)
        {
            Name = name;
            BlockPrefix = providesRuleBlocks ? suffix + "." : null;
            PackageName = $"com.opengamecore.{suffix}";
            Description = description;
            Presets = presets;
        }
    }

    internal static class ModuleCatalog
    {
        private const string Repository = "https://github.com/9ikii5ec/OpenGameCore.git";

        internal static IReadOnlyList<GameCoreModule> Modules { get; } = new[]
        {
            new GameCoreModule("Dialogue", "dialogue", "Branching conversations and choice signals.", "Story", "RPG"),
            new GameCoreModule("Saves", "saves", "Save and load global variables by slot.", "Story", "RPG"),
            new GameCoreModule("Quests", "quests", "Quest stages, outcomes, and slot persistence.", "Story", "RPG"),
            new GameCoreModule("Interactions", "interactions", "Nearby scene objects, interaction prompts, and gameplay signals.", "RPG"),
            new GameCoreModule("Inventory", "inventory", "Stackable items, item catalogs, pickups, and slot persistence.", "RPG"),
            new GameCoreModule("Movement", "movement", "Top-down 2D movement with Rigidbody2D.", "2D Action", "RPG"),
            new GameCoreModule("Input", "input", "Optional Unity Input System bindings for gameplay events and signals.",
                providesRuleBlocks: false),
            new GameCoreModule("AI", "ai", "Waypoint patrols, proximity detection, and gameplay signals.", "2D Action", "RPG"),
            new GameCoreModule("Combat", "combat", "Health, damage rules, and 2D/3D contact signals.", "2D Action", "RPG")
        };

        internal static GameCoreModule FindBlockModule(string blockId)
        {
            foreach (GameCoreModule module in Modules)
            {
                if (module.BlockPrefix != null && blockId.StartsWith(module.BlockPrefix, StringComparison.Ordinal))
                    return module;
            }

            return null;
        }

        internal static string GetInstallIdentifier(GameCoreModule module)
        {
            PackageInfo core = PackageInfo.FindForAssembly(typeof(GameContext).Assembly);
            if (core == null)
                return null;

            if (core.source is PackageSource.Embedded or PackageSource.Local)
            {
                string path = Path.GetFullPath(Path.Combine(core.resolvedPath, "..", "..", "Modules", module.PackageName));
                return File.Exists(Path.Combine(path, "package.json")) ? "file:" + path.Replace('\\', '/') : null;
            }

            // A Git checkout of Base and its optional modules must come from the same release revision.
            if (core.source == PackageSource.Git && !string.IsNullOrEmpty(core.git?.hash))
                return $"{Repository}?path=/Modules/{module.PackageName}#{core.git.hash}";

            return null;
        }

        internal static bool CanRemove(PackageInfo package) =>
            package.isDirectDependency && package.source != PackageSource.Embedded;

        internal static bool TryGetUpdate(GameCoreModule module, PackageInfo installed,
            out string identifier, out string summary)
        {
            identifier = null;
            summary = null;
            PackageInfo core = PackageInfo.FindForAssembly(typeof(GameContext).Assembly);
            if (!installed.isDirectDependency || !IsOfficialGitPackage(core, $"Packages/{core?.name}")
                || !IsOfficialGitPackage(installed, $"Modules/{module.PackageName}") || installed.git.hash == core.git.hash)
                return false;

            identifier = GetInstallIdentifier(module);
            string from = installed.version;
            string to = core.version;
            if (from == to)
            {
                from = installed.git.hash.Substring(0, Math.Min(7, installed.git.hash.Length));
                to = core.git.hash.Substring(0, Math.Min(7, core.git.hash.Length));
            }

            summary = $"Update {module.Name} ({from} → {to})";
            return true;
        }

        private static bool IsOfficialGitPackage(PackageInfo package, string path)
        {
            if (package == null || package.source != PackageSource.Git || string.IsNullOrEmpty(package.git?.hash))
                return false;

            string prefix = $"{package.name}@{Repository}?path=";
            if (!package.packageId.StartsWith(prefix, StringComparison.Ordinal))
                return false;

            string packagePath = package.packageId.Substring(prefix.Length).Split('#')[0].TrimStart('/');
            return string.Equals(packagePath, path, StringComparison.Ordinal);
        }
    }
}
