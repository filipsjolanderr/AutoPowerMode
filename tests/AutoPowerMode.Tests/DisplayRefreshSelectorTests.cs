using System.Collections.Generic;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class DisplayRefreshSelectorTests
    {
        // Real hardware supported modes from MO27Q28G and Odyssey G60SD
        public static IEnumerable<object[]> RealDisplayCases()
        {
            var mo27 = new uint[] { 60, 120, 144, 240, 250, 280 };
            var g60sd = new uint[] { 48, 60, 75, 100, 120, 240, 360 };

            // Exact match transitions
            yield return new object[] { 280u, 144u, mo27, 144u };
            yield return new object[] { 144u, 280u, mo27, 280u };
            yield return new object[] { 360u, 120u, g60sd, 120u };
            yield return new object[] { 120u, 360u, g60sd, 360u };

            // Already at target -> null (no screen blink)
            yield return new object[] { 144u, 144u, mo27, null };
            yield return new object[] { 280u, 280u, mo27, null };
            yield return new object[] { 120u, 120u, g60sd, null };
            yield return new object[] { 360u, 360u, g60sd, null };

            // Closest match when exact Hz unsupported (144 Hz on G60SD -> 120 Hz)
            yield return new object[] { 360u, 144u, g60sd, 120u };
            yield return new object[] { 120u, 144u, g60sd, null }; // already at closest (120) -> no-op!
            yield return new object[] { 60u, 200u, g60sd, 240u };

            // Exact equidistant tie-breaker: 180 is 60 away from both 120 and 240 -> prefers lower (120 Hz)
            yield return new object[] { 360u, 180u, new uint[] { 120, 240 }, 120u };
            yield return new object[] { 360u, 180u, new uint[] { 240, 120 }, 120u }; // order-independent!

            // Extreme boundary values (overflow / underflow safety)
            yield return new object[] { 280u, 0u, mo27, null };           // 0 = disabled/no-op
            yield return new object[] { 280u, 1u, mo27, 60u };            // below min -> picks min
            yield return new object[] { 60u, uint.MaxValue, mo27, 280u }; // uint.MaxValue -> picks max, no overflow
            yield return new object[] { 280u, uint.MaxValue, mo27, null };// already at max -> no-op

            // Empty / degenerate lists
            yield return new object[] { 144u, 280u, new uint[0], null };
            yield return new object[] { 144u, 280u, null, null };
            yield return new object[] { 144u, 280u, new uint[] { 0, 0 }, null };
            yield return new object[] { 60u, 144u, new uint[] { 144 }, 144u };
            yield return new object[] { 144u, 144u, new uint[] { 144 }, null };
        }

        [Theory]
        [MemberData(nameof(RealDisplayCases))]
        public void SelectTargetHz_ParameterizedAndBoundaryCases(
            uint currentHz, uint desiredHz, uint[] supportedHz, uint? expectedHz)
        {
            uint? result = DisplayRefreshSelector.SelectTargetHz(currentHz, desiredHz, supportedHz);
            Assert.Equal(expectedHz, result);
        }
    }
}
