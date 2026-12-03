using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore.Quests
{
    public readonly struct QuestProgress
    {
        public string StageId { get; }
        public string OutcomeId { get; }
        public bool IsCompleted => !string.IsNullOrEmpty(OutcomeId);

        internal QuestProgress(string stageId, string outcomeId)
        {
            StageId = stageId;
            OutcomeId = outcomeId;
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameContext))]
    [AddComponentMenu("OpenGameCore/Quests/Quest Journal")]
    public sealed class QuestJournal : MonoBehaviour, ISaveParticipant
    {
        [Serializable]
        private sealed class Entry
        {
            public string questId;
            public string stageId;
            public string outcomeId;
        }

        [Serializable]
        private sealed class Snapshot
        {
            public List<Entry> quests;
        }

        private Dictionary<string, Entry> quests = new(StringComparer.Ordinal);
        private RuleRegistry session;

        public string SaveKey => "opengamecore.quests";

        public bool TryGetProgress(string questId, out QuestProgress progress)
        {
            Entry entry = Find(questId);
            progress = entry != null ? new QuestProgress(entry.stageId, entry.outcomeId) : default;
            return entry != null;
        }

        public bool TryStart(string questId, string initialStageId)
        {
            if (string.IsNullOrWhiteSpace(questId) || string.IsNullOrWhiteSpace(initialStageId))
                return false;

            EnsureSession();
            quests.TryAdd(questId, new Entry { questId = questId, stageId = initialStageId });
            return true;
        }

        public bool TryAdvance(string questId, string expectedStageId, string nextStageId)
        {
            Entry entry = Find(questId);
            if (entry == null || !string.IsNullOrEmpty(entry.outcomeId) || string.IsNullOrWhiteSpace(nextStageId)
                || !string.Equals(entry.stageId, expectedStageId, StringComparison.Ordinal))
                return false;

            entry.stageId = nextStageId;
            return true;
        }

        public bool TryComplete(string questId, string outcomeId)
        {
            Entry entry = Find(questId);
            if (entry == null || string.IsNullOrWhiteSpace(outcomeId))
                return false;

            if (!string.IsNullOrEmpty(entry.outcomeId))
                return string.Equals(entry.outcomeId, outcomeId, StringComparison.Ordinal);

            entry.outcomeId = outcomeId;
            return true;
        }

        public string CaptureState()
        {
            EnsureSession();
            var sorted = new List<Entry>(quests.Values);
            sorted.Sort((left, right) => StringComparer.Ordinal.Compare(left.questId, right.questId));
            return JsonUtility.ToJson(new Snapshot { quests = sorted });
        }

        public bool TryRestoreState(string state)
        {
            if (string.IsNullOrWhiteSpace(state))
                return false;

            Snapshot snapshot;
            try
            {
                snapshot = JsonUtility.FromJson<Snapshot>(state);
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (snapshot?.quests == null)
                return false;

            var restored = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (Entry entry in snapshot.quests)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.questId) || string.IsNullOrWhiteSpace(entry.stageId)
                    || (!string.IsNullOrEmpty(entry.outcomeId) && string.IsNullOrWhiteSpace(entry.outcomeId))
                    || !restored.TryAdd(entry.questId, entry))
                    return false;
            }

            EnsureSession();
            quests = restored;
            return true;
        }

        private Entry Find(string questId)
        {
            EnsureSession();
            return !string.IsNullOrWhiteSpace(questId) && quests.TryGetValue(questId, out Entry entry) ? entry : null;
        }

        private void EnsureSession()
        {
            if (session == RuleRegistry.Runtime)
                return;

            session = RuleRegistry.Runtime;
            quests.Clear();
        }
    }
}
