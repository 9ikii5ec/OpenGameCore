using System.Collections;
using UnityEngine.TestTools;

namespace OpenGameCore.ReleaseChecks
{
    public sealed class Action2DPlayMode
    {
        [UnityTest]
        public IEnumerator MotorMovesAndStopsAtColliders()
        {
            using var scenario = new Action2DScenario();
            yield return scenario.Move();
        }

        [UnityTest]
        public IEnumerator PatrolDetectsAndReturnsWithWorldModeStillAvailable()
        {
            using var scenario = new Action2DScenario();
            yield return scenario.Patrol();
        }

        [UnityTest]
        public IEnumerator MeleeRoutesDamageToTheCorrectTargetAndEnforcesCooldown()
        {
            using var scenario = new Action2DScenario();
            yield return scenario.Melee();
        }
    }
}
