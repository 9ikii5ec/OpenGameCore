using OpenGameCore;
using UnityEngine;

public sealed class ReleaseCheckSaveParticipant : MonoBehaviour, ISaveParticipant
{
    public string SaveKey => "release-check.optional";
    public string State { get; set; } = string.Empty;

    public string CaptureState() => State;

    public bool TryRestoreState(string state)
    {
        State = state;
        return true;
    }
}
