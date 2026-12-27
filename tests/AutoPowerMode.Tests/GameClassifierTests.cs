using System;
using System.Collections.Generic;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class GameClassifierTests
    {
        private static AutoPowerConfig BuildSampleConfig()
        {
            return ConfigParser.Parse(new[]
            {
                "[GameFolders]",
                @"C:\Games",
                @"C:\Riot Games",
                @"G:\SteamLibrary\steamapps\common",
                @"G:\Cyberpunk 2077",
                "[GameExes]",
                "cs2.exe",
                "SpecialUpdaterGame.exe",
                "ConflictBoth.exe",
                "[IgnoreExes]",
                "ConflictBoth.exe",
                "RiotClientServices.exe",
                "LeagueClientUx.exe",
                "steam.exe",
                "zen.exe"
            });
        }

        [Theory]
        // Exact [GameExes] matches (case-insensitive)
        [InlineData(@"D:\Anywhere\cs2.exe", true)]
        [InlineData(@"D:\Anywhere\CS2.EXE", true)]
        // [GameExes] beats IgnoredSubstrings ("updater" in name)
        [InlineData(@"C:\Random\SpecialUpdaterGame.exe", true)]
        // [IgnoreExes] ALWAYS beats [GameExes] and [GameFolders]
        [InlineData(@"C:\Games\ConflictBoth.exe", false)]
        [InlineData(@"C:\Riot Games\Riot Client\RiotClientServices.exe", false)]
        [InlineData(@"C:\Riot Games\League of Legends\LeagueClientUx.exe", false)]
        [InlineData(@"C:\Riot Games\League of Legends\Game\League of Legends.exe", true)]
        // Folder boundary tests (prevent prefix collision!)
        [InlineData(@"C:\Games\Elden Ring\eldenring.exe", true)]
        [InlineData(@"C:\GamesBackup\not_a_game.exe", false)]
        [InlineData(@"C:\Games2\not_a_game.exe", false)]
        [InlineData(@"c:/games/Portal/hl2.exe", true)]
        [InlineData(@"G:\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe", true)]
        [InlineData(@"G:\Cyberpunk 2077 ModManager\tool.exe", false)]
        // Non-game desktop apps
        [InlineData(@"C:\Program Files\Zen Browser\zen.exe", false)]
        [InlineData(@"C:\Windows\explorer.exe", false)]
        // Null / empty / whitespace / directory-only boundaries
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData(@"C:\Games\", false)]
        public void IsGameExecutable_PrecedenceAndBoundaryPaths(string fullPath, bool expected)
        {
            var cfg = BuildSampleConfig();
            var tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            bool actual = GameClassifier.IsGameExecutable(fullPath, cfg, tracked);

            Assert.Equal(expected, actual);
        }

        [Theory]
        [InlineData("RiotClientCrashHandler.exe")]
        [InlineData("UnrealCrashReportClient.exe")]
        [InlineData("EpicWebHelper.exe")]
        [InlineData("EACefSubProcess.exe")]
        [InlineData("RiotClientElectron.exe")]
        [InlineData("Riot Client.exe")]
        [InlineData("LeagueClientUxRender.exe")]
        [InlineData("GameUpdater.exe")]
        [InlineData("SetupInstaller.exe")]
        [InlineData("vcredist_x64.exe")]
        [InlineData("DXSETUP.exe")]
        [InlineData("unins000.exe")]
        [InlineData("EasyAntiCheat_EOS.exe")]
        [InlineData("BEService.exe")]
        [InlineData("CustomAntiCheat.exe")]
        public void IsGameExecutable_IgnoredSubstringsBlockedInsideGameFolders(string helperExe)
        {
            var cfg = BuildSampleConfig();
            string pathInsideGameFolder = @"C:\Games\SomeGame\" + helperExe;

            Assert.False(GameClassifier.IsGameExecutable(pathInsideGameFolder, cfg, null));
            Assert.False(GameClassifier.IsGameExecutable(pathInsideGameFolder.ToUpperInvariant(), cfg, null));
        }

        [Fact]
        public void IsGameExecutable_WindowsTrackedPaths_MatchesExactPathOnly()
        {
            var cfg = BuildSampleConfig();
            string minecraftJavaw = @"C:\Users\Player\AppData\Local\Packages\Microsoft.4297127D64EC6\javaw.exe";
            string devJavaw = @"C:\Program Files\Java\jdk-21\bin\javaw.exe";

            var tracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                minecraftJavaw,
                @"C:\Riot Games\League of Legends\LeagueClientUx.exe" // Ignored exe still blocked even if in GameConfigStore!
            };

            Assert.True(GameClassifier.IsGameExecutable(minecraftJavaw, cfg, tracked));
            Assert.True(GameClassifier.IsGameExecutable(minecraftJavaw.ToUpperInvariant(), cfg, tracked));
            Assert.False(GameClassifier.IsGameExecutable(devJavaw, cfg, tracked));
            Assert.False(GameClassifier.IsGameExecutable(@"C:\Riot Games\League of Legends\LeagueClientUx.exe", cfg, tracked));
        }

        [Fact]
        public void IsGameExecutable_NullConfig_ReturnsFalse()
        {
            Assert.False(GameClassifier.IsGameExecutable(@"C:\Games\cs2.exe", null, null));
        }
    }
}
