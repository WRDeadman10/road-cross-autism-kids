using UnityEngine;

namespace RoadCross.Core
{
    public enum CrossingZoneKind
    {
        Road = 0,
        SidewalkStart = 1,
        Goal = 2
    }

    /// <summary>
    /// Trigger zone for RoadZone, SidewalkStartZone, and GoalZone.
    /// Filtered strictly to the "Player" layer so only the player's body triggers it.
    /// RoadZone also auto-resumes on OnTriggerExit toward the start sidewalk side.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CrossingZoneTrigger : MonoBehaviour
    {
        [SerializeField] private CrossingZoneKind zoneKind;
        [SerializeField] private CrossingSessionController sessionController;
        [SerializeField] private string playerLayerName = "Player";

        private int _playerLayer = -1;
        private BoxCollider _boxCollider;

        private void Awake()
        {
            _playerLayer = LayerMask.NameToLayer(playerLayerName);
            _boxCollider = GetComponent<BoxCollider>();
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<CrossingSessionController>();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (sessionController == null) return;
            if (_playerLayer >= 0 && other.gameObject.layer != _playerLayer) return;

            switch (zoneKind)
            {
                case CrossingZoneKind.Road:
                    sessionController.OnPlayerEnteredRoad();
                    break;
                case CrossingZoneKind.SidewalkStart:
                    if (sessionController.State == CrossingState.Completed)
                    {
                        sessionController.Restart();
                    }
                    else
                    {
                        sessionController.OnPlayerReturnedToSidewalk();
                    }
                    break;
                case CrossingZoneKind.Goal:
                    sessionController.OnPlayerReachedGoal();
                    break;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (sessionController == null || zoneKind != CrossingZoneKind.Road) return;
            if (_playerLayer >= 0 && other.gameObject.layer != _playerLayer) return;
            if (_boxCollider == null) _boxCollider = GetComponent<BoxCollider>();

            // Resume when the player exits the road back onto the start sidewalk (-Z side).
            float playerZ = other.bounds.center.z;
            if (playerZ <= _boxCollider.bounds.min.z + 0.05f)
            {
                sessionController.OnPlayerReturnedToSidewalk();
            }
        }
    }
}
