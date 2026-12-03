using System;
using UnityEngine.Scripting;

[assembly: AlwaysLinkAssembly]

namespace OpenGameCore.Quests
{
    public sealed class QuestBlocks : IRuleBlockProvider
    {
        public void Register(RuleRegistry registry)
        {
            var id = new RuleParameter("Quest ID", VariableValue.From(string.Empty));
            var stage = new RuleParameter("Stage ID", VariableValue.From(string.Empty));
            var outcome = new RuleParameter("Outcome ID", VariableValue.From(string.Empty));

            registry.RegisterAction("quests.start", "Quests / Start quest", Start, id, stage);
            registry.RegisterAction("quests.advance", "Quests / Advance quest",
                (context, block) => GetJournal(context.Game)?.TryAdvance(
                    block.GetArgument(0).Text, block.GetArgument(1).Text, block.GetArgument(2).Text) == true,
                id, new RuleParameter("Expected stage ID", VariableValue.From(string.Empty)), stage);
            registry.RegisterAction("quests.complete", "Quests / Complete quest",
                (context, block) => GetJournal(context.Game)?.TryComplete(block.GetArgument(0).Text, block.GetArgument(1).Text) == true,
                id, outcome);
            registry.RegisterCondition("quests.is-active", "Quests / Is active",
                (context, block) => TryGetProgress(context, block, out QuestProgress progress) && !progress.IsCompleted, id);
            registry.RegisterCondition("quests.stage-equals", "Quests / Stage equals",
                (context, block) => TryGetProgress(context, block, out QuestProgress progress) && !progress.IsCompleted
                    && string.Equals(progress.StageId, block.GetArgument(1).Text, StringComparison.Ordinal), id, stage);
            registry.RegisterCondition("quests.outcome-equals", "Quests / Outcome equals",
                (context, block) => TryGetProgress(context, block, out QuestProgress progress) && progress.IsCompleted
                    && string.Equals(progress.OutcomeId, block.GetArgument(1).Text, StringComparison.Ordinal), id, outcome);
        }

        private static bool Start(RuleContext context, RuleBlock block)
        {
            string id = block.GetArgument(0).Text;
            string initialStage = block.GetArgument(1).Text;
            if (context.Game == null || string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(initialStage))
                return false;

            var journal = GetJournal(context.Game) ?? context.Game.gameObject.AddComponent<QuestJournal>();
            return journal.TryStart(id, initialStage);
        }

        private static bool TryGetProgress(RuleContext context, RuleBlock block, out QuestProgress progress)
        {
            progress = default;
            return GetJournal(context.Game)?.TryGetProgress(block.GetArgument(0).Text, out progress) == true;
        }

        private static QuestJournal GetJournal(GameContext game) =>
            game != null && game.TryGetComponent(out QuestJournal journal) ? journal : null;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterRuntime() => new QuestBlocks().Register(RuleRegistry.Runtime);
    }
}
