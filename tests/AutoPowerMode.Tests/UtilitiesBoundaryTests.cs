using System.Collections.Generic;
using System.Linq;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class UtilitiesBoundaryTests
    {
        // "AutoPowerMode - " is 16 chars -> 47 chars status hits exact 63-char NotifyIcon limit
        [Theory]
        [InlineData(null, 16)]
        [InlineData("", 16)]
        [InlineData("A", 17)]
        [InlineData("1234567890123456789012345678901234567890123456", 62)]  // 16 + 46 = 62 (under limit)
        [InlineData("12345678901234567890123456789012345678901234567", 63)] // 16 + 47 = 63 (exact boundary)
        [InlineData("123456789012345678901234567890123456789012345678", 63)]// 16 + 48 = 64 -> clamped to 63
        public void FormatTooltip_RespectsWindowsNotifyIcon63CharBoundary(string status, int expectedLength)
        {
            string tip = TrayFormatter.FormatTooltip(status);

            Assert.Equal(expectedLength, tip.Length);
            Assert.True(tip.Length <= TrayFormatter.MaxNotifyIconTextLength);
            Assert.StartsWith("AutoPowerMode - ", tip);
        }

        [Fact]
        public void FormatTooltip_VeryLongMultiGameList_NeverExceeds63Chars()
        {
            string huge = "Auto: Gaming (" + new string('X', 300) + ")";
            string tip = TrayFormatter.FormatTooltip(huge);
            Assert.Equal(63, tip.Length);
        }

        [Theory]
        [InlineData(0, 100, 1)]
        [InlineData(99, 100, 100)]  // exact boundary -> no trim
        [InlineData(100, 100, 100)] // 101 -> trimmed to 100 (drops oldest)
        [InlineData(250, 100, 100)] // oversized existing log -> trimmed to 100
        [InlineData(5, 1, 1)]       // maxLines = 1 -> keeps only newest
        [InlineData(5, 0, 0)]       // maxLines = 0 -> empty
        [InlineData(5, -10, 0)]     // negative maxLines -> empty
        public void LogRotator_AppendAndTrim_BoundaryLineCounts(int existingCount, int maxLines, int expectedCount)
        {
            var existing = Enumerable.Range(1, existingCount).Select(i => "line-" + i).ToList();
            var result = LogRotator.AppendAndTrim(existing, "newest", maxLines);

            Assert.Equal(expectedCount, result.Count);
            if (expectedCount > 0)
            {
                Assert.Equal("newest", result[result.Count - 1]);
            }
            if (existingCount == 100 && maxLines == 100)
            {
                Assert.Equal("line-2", result[0]); // line-1 dropped
            }
        }

        [Fact]
        public void LogRotator_NullInputs_HandledSafely()
        {
            var r1 = LogRotator.AppendAndTrim(null, "first", 100);
            Assert.Equal(new[] { "first" }, r1);

            var r2 = LogRotator.AppendAndTrim(new[] { "a", "b" }, null, 100);
            Assert.Equal(new[] { "a", "b" }, r2);
        }
    }
}
