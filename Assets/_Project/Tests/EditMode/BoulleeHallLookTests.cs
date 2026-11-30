using NUnit.Framework;
using NullSpace.EditorTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>c5-look3: H1's coffer depth runs over every row, deepest at the open dome, plain at the springing.</summary>
    public class BoulleeHallLookTests
    {
        [Test]
        public void CofferDepth_DeepestAtTheOpening_FadingOutward()
        {
            Assert.That(BoulleeHallLook.CofferRings, Is.EquivalentTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }));
            Assert.That(BoulleeHallLook.CofferAmount(0), Is.EqualTo(0f).Within(1e-6f), "the springing row stays the plain stone");
            for (int i = BoulleeHallLook.CofferDeepestRow; i <= 8; i++)
                Assert.That(BoulleeHallLook.CofferAmount(i), Is.EqualTo(1f).Within(1e-6f), $"row {i}");
            for (int i = 1; i <= BoulleeHallLook.CofferDeepestRow; i++)
            {
                float step = BoulleeHallLook.CofferAmount(i) - BoulleeHallLook.CofferAmount(i - 1);
                Assert.That(step, Is.GreaterThan(0f), $"row {i} deeper than row {i - 1}");
                Assert.That(step, Is.LessThan(0.3f), $"row {i}: no single dark band (step {step:F2})");
            }
        }
    }
}
