using UnityEngine;

namespace StepPlaza.Networking
{
    // WorldServer implements this, so avatars don't touch the roster directly
    public interface IPlayerActivitySink
    {
        void ReportWalkedSteps(string playerId, int steps);
        void ReportSimulatedStep(string playerId);
        void ReportPosition(string playerId, Vector3 position);
    }
}
