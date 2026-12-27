using System.Collections.Generic;
using System.IO;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class ConfigParserTests
    {
        [Fact]
        public void Parse_NullOrEmpty_ReturnsSafeDefaults()
        {
            var cfgNull = ConfigParser.Parse(null);
            var cfgEmpty = ConfigParser.Parse(new string[0]);

            foreach (var cfg in new[] { cfgNull, cfgEmpty })
            {
                Assert.True(cfg.RefreshSwitchEnabled);
                Assert.Equal(144u, cfg.PrimaryIdleHz);
                Assert.Equal(280u, cfg.PrimaryGamingHz);
                Assert.Equal(120u, cfg.SecondaryIdleHz);
                Assert.Equal(360u, cfg.SecondaryGamingHz);
                Assert.Empty(cfg.GameFolders);
                Assert.Empty(cfg.GameExes);
                Assert.Empty(cfg.IgnoreExes);
            }
        }

        [Theory]
        [InlineData("true", true)]
        [InlineData("TRUE", true)]
        [InlineData("1", true)]
        [InlineData("false", false)]
        [InlineData("FALSE", false)]
        [InlineData("0", false)]
        [InlineData("invalid", true)] // Keeps default true on malformed value
        [InlineData("", true)]
        public void Parse_DisplayRefreshEnabled_ParameterizedValues(string rawValue, bool expected)
        {
            var cfg = ConfigParser.Parse(new[]
            {
                "[DisplayRefresh]",
                "Enabled=" + rawValue
            });

            Assert.Equal(expected, cfg.RefreshSwitchEnabled);
        }

        [Theory]
        [InlineData("PrimaryIdleHz", "1", 1u)]
        [InlineData("PrimaryIdleHz", "60", 60u)]
        [InlineData("PrimaryIdleHz", "144", 144u)]
        [InlineData("PrimaryIdleHz", "4294967295", uint.MaxValue)]
        [InlineData("PrimaryIdleHz", "0", 144u)]          // 0 rejected -> default
        [InlineData("PrimaryIdleHz", "-1", 144u)]         // negative rejected -> default
        [InlineData("PrimaryIdleHz", "4294967296", 144u)] // uint overflow rejected -> default
        [InlineData("PrimaryIdleHz", "abc", 144u)]        // non-numeric rejected -> default
        [InlineData("PrimaryIdleHz", "", 144u)]
        [InlineData("PrimaryGamingHz", "280", 280u)]
        [InlineData("PrimaryGamingHz", "0", 280u)]
        [InlineData("SecondaryIdleHz", "120", 120u)]
        [InlineData("SecondaryIdleHz", "0", 120u)]
        [InlineData("SecondaryGamingHz", "360", 360u)]
        [InlineData("SecondaryGamingHz", "-120", 360u)]
        public void Parse_DisplayRefreshHz_BoundaryValues(string key, string rawVal, uint expected)
        {
            var cfg = ConfigParser.Parse(new[]
            {
                "[displayrefresh]", // case-insensitive section header
                "  " + key.ToUpperInvariant() + " = " + rawVal + "  "
            });

            uint actual = key == "PrimaryIdleHz" ? cfg.PrimaryIdleHz
                        : key == "PrimaryGamingHz" ? cfg.PrimaryGamingHz
                        : key == "SecondaryIdleHz" ? cfg.SecondaryIdleHz
                        : cfg.SecondaryGamingHz;

            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData(@"C:\Games", @"C:\Games\")]
        [InlineData(@"C:\Games\", @"C:\Games\")]
        [InlineData(@"C:\Games\\\", @"C:\Games\")]
        [InlineData(@"C:/Games/Steam/", @"C:\Games\Steam\")]
        [InlineData(@"  G:\  ", @"G:\")]
        public void Parse_GameFolders_NormalizesTrailingBackslash(string rawFolder, string expectedFolder)
        {
            var cfg = ConfigParser.Parse(new[]
            {
                "[GameFolders]",
                rawFolder
            });

            Assert.Single(cfg.GameFolders);
            Assert.Equal(expectedFolder, cfg.GameFolders[0]);
        }

        [Fact]
        public void Parse_HandlesCommentsWhitespaceMalformedAndDuplicates()
        {
            var cfg = ConfigParser.Parse(new[]
            {
                null,
                "",
                "   ",
                "# hash comment",
                "; semicolon comment",
                "orphan_line_outside_section",
                "[UnknownSection]",
                "foo=bar",
                "[DisplayRefresh]",
                "no_equals_sign",
                "=missing_key",
                "[GameFolders]",
                @"\\\",            // empty after TrimEnd -> skipped
                @"C:\Games",
                @"c:\games\",      // duplicate case-insensitive -> skipped
                "[GameExes]",
                "cs2.exe",
                "CS2.EXE",
                "[IgnoreExes]",
                "steam.exe",
                "STEAM.EXE"
            });

            Assert.Single(cfg.GameFolders);
            Assert.Single(cfg.GameExes);
            Assert.Contains("cs2.exe", cfg.GameExes);
            Assert.Single(cfg.IgnoreExes);
            Assert.Contains("steam.exe", cfg.IgnoreExes);
        }

        [Fact]
        public void Parse_ExampleConfigFile_LoadsExpectedSettings()
        {
            string exampleConfig = Path.GetFullPath(Path.Combine(System.AppContext.BaseDirectory, "..", "..", "..", "..", "..", "config.example.txt"));
            Assert.True(File.Exists(exampleConfig), "Expected config.example.txt at: " + exampleConfig);

            var cfg = ConfigParser.Parse(File.ReadAllLines(exampleConfig));

            Assert.True(cfg.RefreshSwitchEnabled);
            Assert.Equal(144u, cfg.PrimaryIdleHz);
            Assert.Equal(280u, cfg.PrimaryGamingHz);
            Assert.Equal(120u, cfg.SecondaryIdleHz);
            Assert.Equal(360u, cfg.SecondaryGamingHz);
            Assert.NotEmpty(cfg.GameFolders);
            Assert.Contains("cs2.exe", cfg.GameExes);
            Assert.Contains("RiotClientCrashHandler.exe", cfg.IgnoreExes);
            Assert.Contains("LeagueClientUx.exe", cfg.IgnoreExes);
        }
    }
}
