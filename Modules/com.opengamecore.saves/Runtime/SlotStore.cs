using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using UnityEngine;

namespace OpenGameCore.Saves
{
    public sealed class SlotStore
    {
        [Serializable]
        private sealed class SaveFile
        {
            public int version;
            public string state;
            public List<Section> sections;
        }

        [Serializable]
        private sealed class Section
        {
            public string key;
            public string state;
        }

        private const int FormatVersion = 1;
        private readonly string directory;

        public SlotStore(string directory)
        {
            this.directory = directory;
        }

        public bool TrySave(string slot, ISaveParticipant participant) => TrySave(slot, participant, null);

        internal bool TrySave(string slot, ISaveParticipant participant, GameContext game)
        {
            if (!TryGetPath(slot, participant, out string path))
                return false;

            string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string state = participant.CaptureState();
                if (state == null)
                    return false;

                SaveFile previous = File.Exists(path) ? ReadExisting(path) : null;
                if (!ReadSections(previous, out Dictionary<string, string> sections)
                    || !CollectParticipants(game, participant, out var participants))
                    return false;

                foreach (var entry in participants)
                {
                    string captured = entry.Value.CaptureState();
                    if (captured == null)
                        return false;
                    sections[entry.Key] = captured;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var file = new SaveFile { version = FormatVersion, state = state, sections = new List<Section>() };
                foreach (var entry in sections)
                    file.sections.Add(new Section { key = entry.Key, state = entry.Value });
                file.sections.Sort((left, right) => StringComparer.Ordinal.Compare(left.key, right.key));
                File.WriteAllText(temporaryPath, JsonUtility.ToJson(file));
                if (File.Exists(path))
                    File.Replace(temporaryPath, path, null);
                else
                    File.Move(temporaryPath, path);

                return true;
            }
            catch (Exception error) when (IsFileError(error))
            {
                return false;
            }
            finally
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception error) when (IsFileError(error))
                {
                    // Preserve the original save result if temporary-file cleanup also fails.
                }
            }
        }

        public bool TryLoad(string slot, ISaveParticipant participant) => TryLoad(slot, participant, null);

        internal bool TryLoad(string slot, ISaveParticipant participant, GameContext game)
        {
            if (!TryGetPath(slot, participant, out string path))
                return false;

            try
            {
                SaveFile file = ReadExisting(path);
                if (file == null)
                    return false;
                if (game == null)
                    return participant.TryRestoreState(file.state);

                if (!ReadSections(file, out Dictionary<string, string> sections)
                    || !CollectParticipants(game, participant, out var participants))
                    return false;

                var updates = new List<(ISaveParticipant Participant, string State)> { (participant, file.state) };
                foreach (var entry in participants)
                {
                    if (sections.TryGetValue(entry.Key, out string state))
                        updates.Add((entry.Value, state));
                }

                return Restore(updates);
            }
            catch (Exception error) when (IsFileError(error))
            {
                return false;
            }
        }

        private static SaveFile ReadExisting(string path)
        {
            string json = File.ReadAllText(path);
            try
            {
                SaveFile file = JsonUtility.FromJson<SaveFile>(json);
                return file != null && file.version == FormatVersion && file.state != null ? file : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static bool ReadSections(SaveFile file, out Dictionary<string, string> sections)
        {
            sections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (file?.sections == null)
                return true;

            foreach (Section section in file.sections)
            {
                if (section == null || !IsPathPart(section.key) || section.state == null
                    || !sections.TryAdd(section.key, section.state))
                    return false;
            }

            return true;
        }

        private static bool CollectParticipants(GameContext game, ISaveParticipant primary,
            out Dictionary<string, ISaveParticipant> participants)
        {
            participants = new Dictionary<string, ISaveParticipant>(StringComparer.OrdinalIgnoreCase);
            if (game == null)
                return true;

            foreach (MonoBehaviour component in game.GetComponents<MonoBehaviour>())
            {
                if (component is not ISaveParticipant participant)
                    continue;
                string key = participant.SaveKey;
                if (!IsPathPart(key) || string.Equals(key, primary.SaveKey, StringComparison.OrdinalIgnoreCase)
                    || !participants.TryAdd(key, participant))
                    return false;
            }

            return true;
        }

        private static bool Restore(List<(ISaveParticipant Participant, string State)> updates)
        {
            var previous = new List<string>(updates.Count);
            foreach (var update in updates)
            {
                string state = update.Participant.CaptureState();
                if (state == null)
                    return false;
                previous.Add(state);
            }

            int current = 0;
            try
            {
                for (; current < updates.Count; current++)
                {
                    var update = updates[current];
                    if (!update.Participant.TryRestoreState(update.State))
                        return false;
                }

                return true;
            }
            finally
            {
                if (current < updates.Count)
                {
                    for (int index = current; index >= 0; index--)
                    {
                        if (!updates[index].Participant.TryRestoreState(previous[index]))
                            Debug.LogError($"The save participant '{updates[index].Participant.SaveKey}' could not restore its previous state.");
                    }
                }
            }
        }

        private bool TryGetPath(string slot, ISaveParticipant participant, out string path)
        {
            path = null;
            string key = participant?.SaveKey;
            if (!IsPathPart(slot) || !IsPathPart(key))
                return false;

            path = Path.Combine(directory, "slot-" + slot.ToLowerInvariant(), "state-" + key.ToLowerInvariant() + ".json");
            return true;
        }

        private static bool IsPathPart(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > 64 || value.EndsWith(".", StringComparison.Ordinal))
                return false;

            foreach (char character in value)
            {
                if (character is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' or '.'))
                    return false;
            }

            return true;
        }

        private static bool IsFileError(Exception error) =>
            error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException;
    }
}
