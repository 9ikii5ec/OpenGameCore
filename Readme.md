# OpenGameCore

OpenGameCore is a modular gameplay toolkit for Unity 6.3. Use named signals, conditions, and actions to build gameplay rules in the Inspector. Presets give you a starting selection of packages, and you can combine modules for games that span several genres.

[OpenGameCore 1.x compatibility](COMPATIBILITY.md) · [Project status and roadmap (Russian)](ROADMAP.md)

## Get started

1. Clone this repository and open it in Unity `6000.3.22f1`. The project includes the Base package.
2. Open **Tools → Game Core → Setup**. Pick **Base only**, **Story** (Dialogue, Quests, and Saves), **2D Action** (Movement, Combat, and AI), or **RPG** (all gameplay modules). Check **Input** to add the Unity Input System integration. You can edit the selection before clicking **Apply**.
3. Add a **Game Context** and a **Rule Runner** to a GameObject. Assign the context in the runner. Runners that share a context share its variables and signals.

In the checkout, Setup installs the local UPM packages from `Modules/`. Removing a module removes its package dependency from the Unity project. Its source stays in the checkout for reinstallation. For Git distribution in a separate Unity project, add Base from `https://github.com/9ikii5ec/OpenGameCore.git?path=/Packages/com.opengamecore.base#<tag-or-commit>` after the chosen revision has been published. Setup resolves the optional packages from the same commit.

To update an existing Git installation, change the Base Git URL to the desired tag in the Unity Package Manager, then open **Tools → Game Core → Setup**. Starting with 0.5, Setup previews the updates for selected, directly installed modules from the official OpenGameCore repository. **Apply** moves those modules to the Base revision in one operation. Your module selection and save files are kept. Embedded, local, and third-party packages keep their configured sources. Setup in 0.4 and earlier uses the remove-and-reinstall workflow.

## Make a rule

In **Game Context**, add a Boolean initial variable named `chapterOpen` and enable it. In **Rule Runner**, click **Add Rule** and set **Trigger signal** to `choice.accept`. Add **Base / Variable equals** with key `chapterOpen` and Boolean expected value `true`. Add **Base / Set variable** with key `choiceAccepted` and Boolean value `true`.

Enter Play Mode. In **Game Context**, set **Signal** to `choice.accept` and click **Raise Signal**. The **Runtime variables** list shows `choiceAccepted` when the condition passes. You can also connect a Unity UI button's **On Click** to `GameContext.RaiseSignal(string)` with the same signal name.

| Package | Rule blocks and components |
| --- | --- |
| **Base** | Named signals, Boolean/integer/float/string variables, variable equality, and variable assignment |
| **Dialogue** | Branching conversations, a UI Toolkit dialogue panel, choice signals, and **Start dialogue** and **End dialogue** actions |
| **Saves** | Save and load variables and `ISaveParticipant` components on the Game Context in a named slot under `Application.persistentDataPath/OpenGameCore/Saves`. Existing variable-only saves load in 0.3. |
| **Inventory** | Stackable items with stable IDs, item catalogs, pickups, and rule actions for giving or taking items. |
| **Quests** | A journal of quest stages and outcomes, with rule blocks and optional slot persistence. |
| **Interactions** | Nearby targets, prompts, and named signals for interacting with scene objects. |
| **Movement** | Top-down movement with `Rigidbody2D`, facing direction, and a rule action for setting movement input |
| **Input** | Optional Unity Input System integration that forwards action values and button events to gameplay components or Base rules |
| **Combat** | Health, damage, target tags, 2D melee attacks, and 2D/3D contact signals |
| **AI** | World-space and XY patrols, proximity detection, return to route, and rule blocks for starting a patrol or checking its state |

Conditions must all pass before actions run in order. The runner stops on the first failed action. A rule with an unavailable block pauses, and its serialized settings remain available after reinstalling the package. The inspector names the required OpenGameCore package for a missing built-in block and points to Setup. If the package is installed, check the block ID and whether it is an action or a condition. If you remove a package that supplied components to your scenes or prefabs, Unity shows those components as missing until the package returns.

## Configure movement and combat in a 2D project

- Add **Top Down Motor 2D** to the player. Use a dynamic `Rigidbody2D` with zero gravity and a `Collider2D` for collisions. Feed movement from your controller through `SetMoveInput(Vector2)` or use **Movement / Set 2D input** on a rule targeting the player. Send zero when input ends. `Facing` gives the last nonzero direction.
- Add **Melee Attack 2D** to the attacker and assign the **Game Context**. Configure reach, hit radius, cooldown, and target layers. Give each damageable object **Health** and a `Collider2D` on the same object or a child. Call `SetAim(Vector2)` and `Attack()` from your input code, or use **Combat / Request melee attack 2D** on a rule targeting the attacker. Zero aim uses the last direction.
- An attack picks one target per swing and raises `combat.attack-hit` with that object's **Health** GameObject as the rule target. Add **Combat / Apply damage** to a rule listening for that signal on the same Game Context. For contact damage, use **Contact Signal** and a rule listening for `combat.contact`.
- Use **Patrol Agent** with **Plane** set to **XY**, or use **AI / Start patrol 2D** on a rule targeting the agent. XY mode ignores Z for detection and supports movement with a kinematic `Rigidbody2D`.

## Connect keyboard and gamepad input

1. In Setup, check **Input** and click **Apply**. The module declares Unity Input System as a package dependency. Use **Input System Package (New)** or **Both** under **Project Settings → Player → Active Input Handling**.
2. Add Unity's **Player Input** to the player. Assign your Input Actions asset and its default gameplay action map, then set **Behavior** to **Invoke Unity Events**. In the asset, use **Value** actions with control type **Vector2** for movement and aim and **Button** actions for attack and interaction. Add the keyboard and gamepad bindings you want to support.
3. Add an **Input Vector2 Relay** for each vector action. In **Player Input → Events**, connect the action to the relay's dynamic **Read Input** method. Connect **Value Changed** to the dynamic `TopDownMotor2D.SetMoveInput` for movement or `MeleeAttack2D.SetAim` for aiming. A canceled action or disabled relay clears its last vector.
4. Add an **Input Button Relay** for each button action and connect it to that action's dynamic **Read Input** method. Connect **Performed** to a method such as `MeleeAttack2D.Attack`, or assign a **Context** and **Signal Name** to drive a rule. For example, an `input.interact` signal can run **Interactions / Use nearby target**. The rule receives the relay's GameObject as its target unless you assign **Signal Target**.

The relays use the bindings and action maps configured on **Player Input**. Your project can supply input directly to Movement, Combat, and Base when the Input module is removed.

## Play the Gatehouse sample

1. Apply the **RPG** preset, then open **Window → Package Management → Package Manager**. On the **OpenGameCore Dialogue** package, import **Gatehouse** from the **Samples** tab.
2. Open `Gatehouse.unity` in the imported sample folder under `Assets/Samples/OpenGameCore Dialogue/` and enter Play Mode. When reimporting, replace any earlier Gatehouse import so the project has one copy of the sample assembly.
3. Choose **Speak to the guard**. **Search for the travel permit** unlocks the peaceful choice and saves the item when Saves is installed. You can also challenge the guard and strike. Restart Play Mode and use **Load saved state** to recover the permit, the available choice, and the last outcome from the `gatehouse-demo` slot.

With Interactions installed, use **WASD** or the arrow keys to walk through the courtyard. Press **E** or click the nearby prompt to collect the gold permit, talk to the red guard, or open the gate. The gate opens after either ending. When Saves is installed, loading the slot restores the opened gate along with the outcome.

Apply **Story** to use Dialogue, Quests, and Saves. The peaceful choice is immediately available without Inventory, and the battle choice needs Combat. Keep Inventory checked if you want the permit requirement without combat. Saving with Inventory removed retains its data in the slot for the next time Inventory is installed.

With Quests installed, **Pass through the gate** tracks the permit and the ending. Showing the permit or defeating the guard completes the quest and saves its outcome when Saves is available. Load the slot after restarting the scene to see the quest's saved stage or ending. Each playthrough ends with one outcome. Restart the scene for another route. The manual dialogue and combat routes remain playable if you remove Quests.

The watch controls demonstrate what happens when the guard spots a visitor. **Approach** starts the conversation, **Step away** lets the guard return to patrol, and **Charge** sends the same detection signal down a combat rule. Turning off AI hides these controls. **Speak to the guard** and the conversation's combat choice still work with their respective modules installed.

To author a conversation, create an **OpenGameCore → Dialogue** asset and assign it to a **Dialogue Runner**. Give nodes and choices unique IDs, set the starting node, and specify each choice's destination. An empty destination ends the conversation. A choice raises its explicit signal or `dialogue.choice.<ID>`. It can require a registered action and a list of rule conditions. For example, add `inventory.has-item` with a String item ID and an Integer count. Enable **Skip Unavailable Conditions** only for choices that should stay available when an optional module is removed. Mount a **Dialogue Panel** on a UI Document for the default controls, or use the runner's current node and change event to render your own view.

### Use Inventory in another scene

Add an **Inventory Bag** to the **Game Context** object, or run **Inventory / Initialize bag** before loading a slot. **Give item** also creates a missing bag. Use the same case-sensitive item ID and stack limit each time you grant that item. Taking items requires the full requested count. Query amounts with `InventoryBag.GetCount` and enumerate stacks with `InventoryBag.GetStacks`. With Saves installed, the standard slot actions include the bag through `ISaveParticipant`.

#### Configure an item catalog and a pickup

1. Create **OpenGameCore → Inventory → Item Definition** assets. Set a case-sensitive ID, display name, icon, and stack limit for each item. Use the existing ID if the item is already in a rule or a saved slot. The inspectors flag duplicate IDs before Play Mode.
2. Create an **Item Catalog** in the same asset menu, add the definitions, and assign it to the **Inventory Bag** on the rule's Game Context. Use **Inventory / Give catalog item** or **Inventory / Take catalog item** to select an ID from that catalog and set its amount. Use `InventoryBag.TryGetDefinition` to resolve a saved stack's ID to its display metadata.
3. Add **Item Pickup** to the object in the scene and assign a definition from the bag's catalog and the quantity to grant. On the same object, configure **Interactable** on the same Game Context with a signal such as `world.pickup`. Set a rule's trigger to that signal and add **Inventory / Collect pickup**. The rule receives the pickup as its target. The object deactivates after the whole quantity is granted.

Existing string-ID rules and saved slots keep their format. A saved item keeps its stack limit while any of it remains in the bag. After the last one is spent, the next grant through the catalog uses the definition's limit. A project-specific save participant can capture the pickup's active state if it needs to persist across scene reloads.

### Interact with a scene object

Add **Interactable** to the object and set its **Game Context**, **Signal Name**, **Prompt**, and **Radius**. **Interactions / Configure target** can add the same component from a scene rule. Call **Read nearby prompt** and **Use nearby target** from rules that receive the player's GameObject as their target. An interaction sends the configured Base signal with the object as its target, so the same setup works with keyboard, on-screen controls, or your own controller.

### Set up a patrol with AI and Base

Add **Patrol Agent** to a GameObject. Assign the **Game Context** and a target Transform, then set the waypoint offsets from the guard's starting position, movement speed, detection radius, alert radius, and alert delay. In Play Mode the agent moves along straight segments, stops when the target enters the detection radius, and rejoins its route after the target stays outside the alert radius for the configured delay.

Each state transition sends a named Base signal with the guard as its target. Use `ai.detected` on entering Alert, `ai.lost-target` on starting the return, and `ai.patrol-resumed` on reaching the route. **AI / Start patrol** sets up a straight-line route on the rule target and tracks the active GameObject tagged `Player`. **AI / Patrol state equals** checks `Patrolling`, `Alert`, or `Returning`.

### Track a quest with Quests and Base

1. Create an **OpenGameCore → Quest Definition** asset. Give the quest, each stage, and each outcome a stable ID. Titles and labels can change independently of their IDs.
2. In **Rule Runner**, use **Quests / Start quest** and select the quest and initial stage. **Advance quest** takes the expected current stage and the next stage. **Complete quest** selects an outcome.
3. Use **Is active**, **Stage equals**, or **Outcome equals** in rules or in the **Choice conditions** section of the Dialogue inspector.

The inspectors flag duplicate definitions and unknown quest, stage, and outcome IDs in Edit Mode. The **Gatehouse Quest** asset declares the IDs used by the demo's peaceful and combat rules. Saves stores the original IDs through `ISaveParticipant`, so existing slots continue to load when those IDs stay the same. Run the quest's start rule before loading the slot to initialize the journal.

## Add a module or integration

Give each module its own UPM package and assembly definition. Declare Base as a dependency and communicate with other systems through Base contracts or signals. Implement `IRuleBlockProvider` to expose blocks in the Inspector, then register the same provider with `RuleRegistry.Runtime` in an `AfterAssembliesLoaded` runtime initializer. Use `AlwaysLinkAssembly` so Unity can discover that initializer in a player build. Give every block a stable, namespaced ID and keep its serialized argument order stable.

Keep third-party library references in the package that uses them. Declare registry dependencies in that package's `package.json` and pin Git dependencies in the project's `Packages/manifest.json`. A VContainer integration can reuse a compatible installation or offer installation through UPM. A DOTween integration can guide users through the vendor's import and setup before enabling its rule blocks. Removing an integration leaves third-party packages available to the rest of the project.

Commit source files, Unity `.meta` files, both project package manifests, and the code for integrations. Keep locally imported vendor assets, generated files, and personal editor settings out of the public repository. Use focused commits with a short subject and a body that explains the change.

## Verify a release

Run the release check from PowerShell 7 with Git, Unity CLI, and the project’s Unity Editor installed.

```powershell
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -Revision v0.5.0
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -FromRevision v0.3.0 -Revision v0.5.0
```

The second command first saves a travel permit with the old packages, then updates Base and applies the module updates in Setup. Play Mode verifies that the permit and the peaceful choice survive. Upgrades between versions with Quests also load the source version's active quest and both saved endings. Starting with 0.7, the check exercises the quest inspector's validation in Edit Mode. With Interactions installed, the check exercises the courtyard controls and reloads the gate after both endings. For a target tag before 0.5, add `-LegacyUpgrade` to exercise the old remove-and-reinstall workflow. The script writes logs and JUnit results under `Artifacts/ReleaseChecks/`. It keeps the isolated project for investigation if a check fails.

On Windows with Unity's Windows Build Support installed, run the compatibility suite for the published release tag. The suite can also capture the public API and block schema from `v0.12.0`.

```powershell
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -Revision v1.0.0 -Compatibility
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -FromRevision v0.3.0 -Revision v1.0.0
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -FromRevision v0.7.0 -Revision v1.0.0
pwsh -File Tools/ReleaseChecks/Invoke-ReleaseCheck.ps1 -FromRevision v0.12.0 -Revision v1.0.0
```

The compatibility suite starts with Base in an isolated project, applies each preset in Setup, then removes and restores Movement while checking a saved rule and its inspector warning. With all modules installed, it compares public signatures and block schemas to the [1.x baseline](COMPATIBILITY.md). It exercises movement, patrol, and melee in Play Mode and repeats the same checks in a Windows standalone build. The upgrade suite also loads the original variable-only format and checks that resaving preserves data for unavailable participants.
