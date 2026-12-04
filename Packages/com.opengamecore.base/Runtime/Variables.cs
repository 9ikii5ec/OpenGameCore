using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenGameCore
{
    public enum VariableKind
    {
        Boolean = 0,
        Integer = 1,
        Float = 2,
        String = 3
    }

    [Serializable]
    public struct VariableValue : IEquatable<VariableValue>
    {
        [SerializeField] private VariableKind kind;
        [SerializeField] private bool booleanValue;
        [SerializeField] private int integerValue;
        [SerializeField] private float floatValue;
        [SerializeField] private string stringValue;

        public VariableKind Kind => kind;
        public bool Boolean => booleanValue;
        public int Integer => integerValue;
        public float Float => floatValue;
        public string Text => stringValue ?? string.Empty;

        public static VariableValue From(bool value) => new() { kind = VariableKind.Boolean, booleanValue = value };
        public static VariableValue From(int value) => new() { kind = VariableKind.Integer, integerValue = value };
        public static VariableValue From(float value) => new() { kind = VariableKind.Float, floatValue = value };
        public static VariableValue From(string value) => new() { kind = VariableKind.String, stringValue = value };

        public bool Equals(VariableValue other)
        {
            if (kind != other.kind)
                return false;

            return kind switch
            {
                VariableKind.Boolean => Boolean == other.Boolean,
                VariableKind.Integer => Integer == other.Integer,
                VariableKind.Float => Float.Equals(other.Float),
                VariableKind.String => string.Equals(Text, other.Text, StringComparison.Ordinal),
                _ => false
            };
        }

        public override bool Equals(object obj) => obj is VariableValue other && Equals(other);

        public override int GetHashCode()
        {
            return kind switch
            {
                VariableKind.Boolean => HashCode.Combine(kind, Boolean),
                VariableKind.Integer => HashCode.Combine(kind, Integer),
                VariableKind.Float => HashCode.Combine(kind, Float),
                VariableKind.String => HashCode.Combine(kind, Text),
                _ => (int)kind
            };
        }
    }

    [Serializable]
    public sealed class VariableEntry
    {
        [SerializeField] private string key;
        [SerializeField] private VariableValue value;

        public string Key => key;
        public VariableValue Value => value;

        public VariableEntry(string key, VariableValue value)
        {
            this.key = key;
            this.value = value;
        }
    }

    public interface ISaveParticipant
    {
        string SaveKey { get; }
        string CaptureState();
        bool TryRestoreState(string state);
    }

    public sealed class GlobalVariables : ISaveParticipant
    {
        [Serializable]
        private sealed class Snapshot
        {
            public List<VariableEntry> entries;
        }

        private Dictionary<string, VariableValue> values = new(StringComparer.Ordinal);

        public GlobalVariables(IEnumerable<VariableEntry> defaults)
        {
            foreach (VariableEntry entry in defaults)
            {
                if (entry != null)
                    TrySet(entry.Key, entry.Value);
            }
        }

        public string SaveKey => "opengamecore.variables";

        public IEnumerable<KeyValuePair<string, VariableValue>> GetEntries()
        {
            foreach (var entry in values)
                yield return entry;
        }

        public bool TryGet(string key, out VariableValue value)
        {
            value = default;
            return !string.IsNullOrWhiteSpace(key) && values.TryGetValue(key, out value);
        }

        public bool TrySet(string key, VariableValue value)
        {
            if (!IsValid(key, value) || HasDifferentKind(key, value))
                return false;

            values[key] = value;
            return true;
        }

        public string CaptureState()
        {
            var entries = new List<VariableEntry>(values.Count);
            foreach (var entry in values)
                entries.Add(new VariableEntry(entry.Key, entry.Value));

            entries.Sort((left, right) => StringComparer.Ordinal.Compare(left.Key, right.Key));
            return JsonUtility.ToJson(new Snapshot { entries = entries });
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

            if (snapshot?.entries == null)
                return false;

            var restored = new Dictionary<string, VariableValue>(StringComparer.Ordinal);
            foreach (VariableEntry entry in snapshot.entries)
            {
                if (entry == null || !IsValid(entry.Key, entry.Value) ||
                    HasDifferentKind(entry.Key, entry.Value) || !restored.TryAdd(entry.Key, entry.Value))
                    return false;
            }

            values = restored;
            return true;
        }

        private bool HasDifferentKind(string key, VariableValue value) =>
            values.TryGetValue(key, out VariableValue existing) && existing.Kind != value.Kind;

        private static bool IsValid(string key, VariableValue value) =>
            !string.IsNullOrWhiteSpace(key) && Enum.IsDefined(typeof(VariableKind), value.Kind) &&
            (value.Kind != VariableKind.Float || (!float.IsNaN(value.Float) && !float.IsInfinity(value.Float)));
    }
}
