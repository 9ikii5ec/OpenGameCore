using System.Collections;
using UnityEngine;

namespace OpenGameCore.ReleaseChecks
{
    public sealed class Action2DPlayer : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartPlayerCheck()
        {
            if (!Application.isEditor)
                new GameObject("Player compatibility check").AddComponent<Action2DPlayer>();
        }

        private IEnumerator Start()
        {
            using (var movement = new Action2DScenario())
                yield return movement.Move();
            yield return null;
            using (var patrol = new Action2DScenario())
                yield return patrol.Patrol();
            yield return null;
            using (var combat = new Action2DScenario())
                yield return combat.Melee();

            Debug.Log("OGC_COMPAT_PLAYER_PASS");
            Application.Quit(0);
        }

        private void OnEnable() => Application.logMessageReceived += OnLog;

        private void OnDisable() => Application.logMessageReceived -= OnLog;

        private static void OnLog(string message, string stackTrace, LogType type)
        {
            if (type is LogType.Exception or LogType.Error or LogType.Assert)
                Application.Quit(1);
        }
    }
}
