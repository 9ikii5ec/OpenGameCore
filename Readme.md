# OpenGameCore

OpenGameCore is a modular gameplay toolkit for Unity 6.3. Use named signals, conditions, and actions to build gameplay rules in the Inspector. Presets give you a starting selection of packages, and you can combine modules for games that span several genres.

## Get started

1. Clone this repository and open it in Unity `6000.3.22f1`. The project includes the Base package.
2. Open **Tools → Game Core → Setup**. Pick **Base only**, **Story** (Saves), **2D Action** (Combat), or **RPG** (Saves and Combat). You can edit the selection before clicking **Apply**.
3. Add a **Game Context** and a **Rule Runner** to a GameObject. Assign the context in the runner. Runners that share a context share its variables and signals.

In the checkout, Setup installs the local UPM packages from `Modules/`. Removing a module removes its package dependency from the Unity project. Its source stays in the checkout for reinstallation. For Git distribution in a separate Unity project, add Base from `https://github.com/9ikii5ec/OpenGameCore.git?path=/Packages/com.opengamecore.base#<tag-or-commit>` after the chosen revision has been published. Setup resolves the optional packages from the same commit.

## Make a rule

In **Game Context**, add a Boolean initial variable named `chapterOpen` and enable it. In **Rule Runner**, click **Add Rule** and set **Trigger signal** to `choice.accept`. Add **Base / Variable equals** with key `chapterOpen` and Boolean expected value `true`. Add **Base / Set variable** with key `choiceAccepted` and Boolean value `true`.

Enter Play Mode. In **Game Context**, set **Signal** to `choice.accept` and click **Raise Signal**. The **Runtime variables** list shows `choiceAccepted` when the condition passes. You can also connect a Unity UI button's **On Click** to `GameContext.RaiseSignal(string)` with the same signal name.

| Package | Rule blocks and components |
| --- | --- |
| **Base** | Named signals, Boolean/integer/float/string variables, variable equality, and variable assignment |
| **Saves** | Save and load the context's variables in a named slot under `Application.persistentDataPath/OpenGameCore/Saves`. Game code can persist additional state by implementing `ISaveParticipant` and using `SlotStore`. |
| **Combat** | Health, apply damage, match target tag, and emit a signal when a 2D or 3D trigger is entered. Add **Contact Signal** to the trigger object and **Health** to the target. A rule triggered by `combat.contact` can check **Target tag equals** and run **Apply damage**. |

Conditions must all pass before actions run in order. The runner stops on the first failed action. A rule with an unavailable block pauses, and its serialized settings remain available after reinstalling the package. If you remove a package that supplied components to your scenes or prefabs, Unity shows those components as missing until the package returns.

Dialogue, Inventory, and AI are planned. Presets will include them as those packages become available.

## Add a module or integration

Give each module its own UPM package and assembly definition. Declare Base as a dependency and communicate with other systems through Base contracts or signals. Implement `IRuleBlockProvider` to expose blocks in the Inspector, then register the same provider with `RuleRegistry.Runtime` in an `AfterAssembliesLoaded` runtime initializer. Use `AlwaysLinkAssembly` so Unity can discover that initializer in a player build. Give every block a stable, namespaced ID and keep its serialized argument order stable.

Keep third-party library references in the package that uses them. Declare registry dependencies in that package's `package.json` and pin Git dependencies in the project's `Packages/manifest.json`. A VContainer integration can reuse a compatible installation or offer installation through UPM. A DOTween integration can guide users through the vendor's import and setup before enabling its rule blocks. Removing an integration leaves third-party packages available to the rest of the project.

Commit source files, Unity `.meta` files, both project package manifests, and the code for integrations. Keep locally imported vendor assets, generated files, and personal editor settings out of the public repository. Use focused commits with a short subject and a body that explains the change.
