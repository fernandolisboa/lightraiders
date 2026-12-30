using LightRaiders.Core;
using NUnit.Framework;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Holds the core's view constants to the real camera, and the Choir layer number to its name.</summary>
    public sealed class ViewRectangleCameraTests
    {
        private const float ChestHeight = 1f;
        /// <summary>How far inside the real screen edge the constants may stay, in metres.</summary>
        private const float Slack = 0.3f;

        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("TestCamera").AddComponent<Camera>();
            _camera.transform.SetPositionAndRotation(
                RaiderCameraRig.FollowOffset, Quaternion.Euler(RaiderCameraRig.PitchDegrees, 0f, 0f));
            _camera.aspect = 16f / 9f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_camera.gameObject);

        [Test]
        public void ViewRectangle_MatchesTheCamera()
        {
            AssertEdge(new Vector3(0f, ChestHeight, ViewRectangle.Up), Vector3.forward);
            AssertEdge(new Vector3(0f, 0f, -ViewRectangle.Down), Vector3.back);

            foreach (float up in new[] { -ViewRectangle.Down, 0f, ViewRectangle.Up })
            {
                float halfWidth = ViewRectangle.HalfWidth + ViewRectangle.WideningPerMeterUp * up;
                AssertEdge(new Vector3(halfWidth, ChestHeight, up), Vector3.right);
                AssertEdge(new Vector3(-halfWidth, ChestHeight, up), Vector3.left);
            }
        }

        [Test]
        public void ChoirPhysicsLayer_IsNamed()
        {
            Assert.That(LayerMask.LayerToName(PhysicsLayers.Choir), Is.EqualTo("Choir"));
        }

        private void AssertEdge(Vector3 point, Vector3 outward)
        {
            Assert.That(IsOnScreen(point), Is.True, point + " must be on screen.");
            Assert.That(IsOnScreen(point + outward * Slack), Is.False, point + " must be at the screen edge.");
        }

        private bool IsOnScreen(Vector3 point)
        {
            Vector3 viewport = _camera.WorldToViewportPoint(point);
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }
    }
}
