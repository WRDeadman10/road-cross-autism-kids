using UnityEngine;

namespace RoadCross.Rigs
{
    /// <summary>
    /// Keeps a small trigger-friendly body collider at the player's physical XZ position (0.9m height)
    /// so RoadZone, SidewalkStartZone, and GoalZone fire from where the child's body actually is in VR.
    /// </summary>
    [RequireComponent(typeof(SphereCollider))]
    [RequireComponent(typeof(Rigidbody))]
    public sealed class BodyTriggerFollower : MonoBehaviour
    {
        [SerializeField] private Transform headTransform;
        [SerializeField] private Transform originTransform;
        [SerializeField] private float bodyHeight = 0.9f;

        private void Reset()
        {
            var col = GetComponent<SphereCollider>();
            col.radius = 0.15f;
            col.isTrigger = false;

            var rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        public void Initialize(Transform head, Transform origin)
        {
            headTransform = head;
            originTransform = origin;
        }

        private void LateUpdate()
        {
            if (headTransform == null) return;
            float baseY = originTransform != null ? originTransform.position.y : 0f;
            transform.position = new Vector3(headTransform.position.x, baseY + bodyHeight, headTransform.position.z);
        }
    }
}
