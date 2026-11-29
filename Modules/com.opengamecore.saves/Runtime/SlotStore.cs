using System;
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
        }

        private const int FormatVersion = 1;
        private readonly string directory;

        public SlotStore(string directory)
        {
            this.directory = directory;
        }

        public bool TrySave(string slot, ISaveParticipant participant)
        {
            if (!TryGetPath(slot, participant, out string path))
                return false;

            string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string state = participant.CaptureState();
                if (state == null)
                    return false;

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var file = new SaveFile { version = FormatVersion, state = state };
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

        public bool TryLoad(string slot, ISaveParticipant participant)
        {
            if (!TryGetPath(slot, participant, out string path))
                return false;

            try
            {
                SaveFile file = JsonUtility.FromJson<SaveFile>(File.ReadAllText(path));
                return file != null && file.version == FormatVersion && file.state != null
                    && participant.TryRestoreState(file.state);
            }
            catch (Exception error) when (IsFileError(error))
            {
                return false;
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
