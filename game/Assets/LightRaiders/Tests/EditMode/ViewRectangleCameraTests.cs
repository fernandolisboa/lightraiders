using LightRaiders.Core;
using LightRaiders.Editor;
using NUnit.Framework;
using UnityEngine;

namespace LightRaiders.Tests
{
    /// <summary>Holds the core's view constants to the real camera and the real wind-up light.</summary>
    public sealed class ViewRectangleCameraTests
    {
        /// <summary>How much farther out a unit would have to stand for its wind-up to leave the screen.</summary>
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
            AssertWindUpEdge(new Vector3(0f, 0f, ViewRectangle.Up), Vector3.forward);

            // The last row has its corners just within a bolt's range.
            foreach (float up in new[] { -ViewRectangle.Down, 0f, 3f })
            {
                float halfWidth = ViewRectangle.HalfWidth + ViewRectangle.WideningPerMeterUp * up;
                AssertWindUpEdge(new Vector3(halfWidth, 0f, up), Vector3.right);
                AssertWindUpEdge(new Vector3(-halfWidth, 0f, up), Vector3.left);
            }

            // Down-screen the feet leave the screen first.
            Vector3 lowest = new Vector3(0f, 0f, -ViewRectangle.Down);
            Assert.That(IsOnScreen(lowest), Is.True);
            Assert.That(IsOnScreen(lowest + Vector3.back * Slack), Is.False);
        }

        [Test]
        public void WhateverTheCameraShows_MayShow_AndLittleElse()
        {
            for (float right = -45f; right <= 45f; right += 0.5f)
            {
                for (float up = -20f; up <= 40f; up += 0.5f)
                {
                    foreach (float height in new[] { 0f, 1f, 2.5f })
                    {
                        if (IsOnScreen(new Vector3(right, height, up)))
                            Assert.That(ViewRectangle.MayShow(right, up, 0f), Is.True, right + ", " + up + " at height " + height + " is on screen.");
                    }

                    // The ground half a meter inside what may show is shown.
                    if (ViewRectangle.MayShow(right, up, -0.5f))
                        Assert.That(IsOnScreen(new Vector3(right, 0f, up)), Is.True, right + ", " + up + " is off screen.");
                }
            }
        }

        private void AssertWindUpEdge(Vector3 unit, Vector3 outward)
        {
            Assert.That(IsOnScreen(WindUpLight(unit)), Is.True, "The wind-up must be on screen at " + unit + ".");
            Assert.That(IsOnScreen(WindUpLight(unit + outward * Slack)), Is.False, unit + " must be at the edge.");
        }

        /// <summary>The light of a Power that faces the Raider at the origin.</summary>
        private static Vector3 WindUpLight(Vector3 unit)
            => unit + Quaternion.LookRotation(-unit) * PowerPrefabGenerator.GlowPosition;

        private bool IsOnScreen(Vector3 point)
        {
            Vector3 viewport = _camera.WorldToViewportPoint(point);
            return viewport.z > 0f && viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f;
        }
    }
}
