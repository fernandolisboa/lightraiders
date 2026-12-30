using LightRaiders.Core;
using NUnit.Framework;

namespace LightRaiders.Tests
{
    public sealed class ViewRectangleTests
    {
        [TestCase(0f, 14f, true, TestName = "ViewRectangle_UpScreen_Inside")]
        [TestCase(0f, 14.5f, false, TestName = "ViewRectangle_UpScreen_Outside")]
        [TestCase(0f, -6f, true, TestName = "ViewRectangle_DownScreen_Inside")]
        [TestCase(0f, -7f, false, TestName = "ViewRectangle_DownScreen_Outside")]
        [TestCase(13f, 0f, true, TestName = "ViewRectangle_Right_Inside")]
        [TestCase(14.5f, 0f, false, TestName = "ViewRectangle_Right_Outside")]
        [TestCase(-13f, 0f, true, TestName = "ViewRectangle_Left_Inside")]
        [TestCase(-14.5f, 0f, false, TestName = "ViewRectangle_Left_Outside")]
        public void ViewRectangle_EndsAtTheScreenEdge(float right, float up, bool visible)
        {
            Assert.That(ViewRectangle.Contains(right, up), Is.EqualTo(visible));
        }

        [TestCase(12f, 0f, true)]
        [TestCase(12f, -6f, false)]
        [TestCase(18f, 0f, false)]
        [TestCase(18f, 10f, true)]
        public void ViewRectangle_IsNarrowerDownScreenAndWiderUpScreen(float right, float up, bool visible)
        {
            Assert.That(ViewRectangle.Contains(right, up), Is.EqualTo(visible));
            Assert.That(ViewRectangle.Contains(-right, up), Is.EqualTo(visible));
        }
    }
}
