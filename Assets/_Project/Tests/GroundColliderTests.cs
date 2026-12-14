using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadCross.Tests
{
    public sealed class GroundColliderTests
    {
        [Test]
        public void WalkCorridor_HasContinuousNonTriggerGroundCollider()
        {
            const string scenePath = "Assets/_Project/Scenes/Crossing.unity";
            if (SceneManager.GetActiveScene().path != scenePath)
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }

            Physics.SyncTransforms();

            float[] xCoords = { -1.5f, 0f, 1.5f };
            foreach (float x in xCoords)
            {
                for (float z = 0f; z <= 6.601f; z += 0.25f)
                {
                    var origin = new Vector3(x, 2.0f, z);
                    bool hitGround = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 4.0f, ~0, QueryTriggerInteraction.Ignore);
                    Assert.IsTrue(hitGround, $"Missing ground collider at X={x:F2}, Z={z:F2}");
                    Assert.LessOrEqual(Mathf.Abs(hit.point.y), 0.5f,
                        $"Ground hit at X={x:F2}, Z={z:F2} was at y={hit.point.y:F3} (expected within 0.5m of y=0)");
                }
            }
        }
    }
}
