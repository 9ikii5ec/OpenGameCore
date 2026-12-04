# OpenGameCore 1.x compatibility

The packages declare Unity 6.3 as their minimum editor version. The release checks use Unity `6000.3.22f1`, including a Windows standalone build. Install Base from a published Git tag and use **Tools → Game Core → Setup** to select modules. See the [installation and update guide](Readme.md#get-started).

## Public C# contracts

The [public API baseline](Tools/ReleaseChecks/Contracts/public-api.txt) records shipped assembly and type names, public signatures, named and optional parameters, and enum values. It includes runtime APIs and public editor extensions. Within 1.x, existing signatures and serialized identities stay compatible. New APIs and new rule IDs can be added.

| Area | Entry points |
| --- | --- |
| Game state and signals | `GameContext.Variables`, `GameContext.Signals`, `GameContext.RaiseSignal`, `GameSignal.Target`, and `GlobalVariables.TryGet` / `TrySet` |
| Rule execution and extensions | `GameRule`, `RuleBlock`, `RuleContext`, `RuleEngine`, `RuleRegistry`, `RuleParameter`, `IRuleBlockProvider`, and `IRuleBlockAuthoring` |
| Save participants | Base's `ISaveParticipant` and the optional Saves package's `SlotStore` |
| Inventory and quests | `InventoryBag`, `ItemDefinition`, `ItemCatalog`, `ItemPickup`, `QuestJournal`, and `QuestProgress` |
| Gameplay components | `DialogueRunner`, `DialoguePanel`, `Interactable`, `TopDownMotor2D`, `PatrolAgent`, `Health`, `MeleeAttack2D`, and the Input relays |

## Serialized rules

The [rule block baseline](Tools/ReleaseChecks/Contracts/rule-blocks.txt) lists every built-in block ID, its action or condition kind, and its parameter schema in order. Unity scenes and assets store the ID and ordered values. Existing values retain their types and positions. A block with a different signature needs a new ID so the old block can keep executing existing rules.

A rule with a missing block is skipped before any of its actions run. Its ID and settings are retained for reinstallation. Use Base signals to connect independently installable modules.

## Save slots

Saves reads format version `1`, including the original variable-only layout from `v0.1.0` and later layouts with module sections. The standard location is `Application.persistentDataPath/OpenGameCore/Saves/slot-<name>/state-opengamecore.variables.json`. Slot names and save keys are normalized to lowercase for file paths. Save keys are compared case-insensitively. IDs inside payloads, such as inventory item and quest stage IDs, keep their original spelling.

The outer JSON contains `version`, `state` (the primary participant's serialized data), and optional `sections` (keyed payloads for additional participants). The built-in keys include `opengamecore.variables`, `opengamecore.inventory`, and `opengamecore.quests`. Saves keeps a missing participant's section when a slot is loaded and resaved. A file with an unsupported format version fails to load and leaves the current state intact.

For custom data, implement Base's `ISaveParticipant` on a component on the Game Context GameObject. Give it a unique, stable `SaveKey`, return its data from `CaptureState`, and accept previously written payloads in `TryRestoreState`. Keep payload migrations inside the participant that owns the data.

## Add your own module

1. Create a UPM package and an assembly definition that reference `com.opengamecore.base` and `OpenGameCore.Base`, respectively. Keep the module's third-party references in its own package.
2. Implement `IRuleBlockProvider`. Register each action or condition with a prefix unique to your project, and define its parameters in their serialized order. Unity's editor discovers the public provider. In a player, register the provider with `RuleRegistry.Runtime` from an `AfterAssembliesLoaded` runtime initializer and mark the assembly with `AlwaysLinkAssembly`.
3. Use `GameContext.RaiseSignal` or Base interfaces to connect to other installed modules. Use `IRuleBlockAuthoring` in an editor assembly referencing `OpenGameCore.Base.Editor` to supply optional inspector choices and validation.

## Check an upgrade

In Unity Package Manager, update Base's Git URL to the target tag. Open **Setup**, review the selected module updates, and click **Apply**. The official modules installed from Git resolve to the same commit as Base while retaining the existing selection.

The release checks exercise Gatehouse upgrades from `v0.3.0`, `v0.7.0`, and `v0.12.0`, including inventory, quest progress, and both saved endings with the gate state where supported by the source version. They also load the [slot written by v0.1.0](Tools/ReleaseChecks/Fixtures/v0.1.0-variables.json), reject an unsupported format, and verify that an unavailable participant's data survives resaving. The compatibility suite checks the public baselines with all shipped packages installed, including the optional Input integration. [Commands and report locations](Readme.md#verify-a-release)
