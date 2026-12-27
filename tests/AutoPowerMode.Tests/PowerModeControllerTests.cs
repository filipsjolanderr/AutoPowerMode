using System.Collections.Generic;
using System.Linq;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class PowerModeControllerTests
    {
        private sealed class SpyPowerBackend : IPowerBackend
        {
            public bool Succeed = true;
            public List<PowerProfile> Applied = new List<PowerProfile>();

            public bool ApplyProfile(PowerProfile profile, out string detail)
            {
                Applied.Add(profile);
                detail = PowerProfileSpec.ForProfile(profile).Description;
                return Succeed;
            }
        }

        private sealed class SpyDisplayBackend : IDisplayBackend
        {
            public List<(uint Primary, uint Secondary)> Calls = new List<(uint, uint)>();

            public string ApplyRefreshRates(uint primaryHz, uint secondaryHz)
            {
                Calls.Add((primaryHz, secondaryHz));
                return "Primary->" + primaryHz + "Hz, Secondary->" + secondaryHz + "Hz";
            }
        }

        private static (PowerModeController ctrl, SpyPowerBackend power, SpyDisplayBackend display, List<string> logs) CreateSut(
            bool refreshEnabled = true)
        {
            var cfg = new AutoPowerConfig
            {
                RefreshSwitchEnabled = refreshEnabled,
                PrimaryIdleHz = 144,
                PrimaryGamingHz = 280,
                SecondaryIdleHz = 120,
                SecondaryGamingHz = 360
            };
            var power = new SpyPowerBackend();
            var display = new SpyDisplayBackend();
            var logs = new List<string>();
            var ctrl = new PowerModeController(cfg, power, display, logs.Add);
            return (ctrl, power, display, logs);
        }

        [Fact]
        public void Startup_NoGamesRunning_AppliesEfficiencyAndIdleRefreshRates()
        {
            var (ctrl, power, display, _) = CreateSut();

            ctrl.Initialize();

            Assert.Equal(PowerProfile.Efficiency, ctrl.CurrentProfile);
            Assert.Equal(new[] { PowerProfile.Efficiency }, power.Applied);
            Assert.Equal(new[] { (144u, 120u) }, display.Calls);
        }

        [Fact]
        public void MultiGameOverlap_StaysPeakUntilAllGamesExit()
        {
            var (ctrl, power, display, _) = CreateSut();
            ctrl.Initialize();

            // Game 1 starts -> flips to Performance + Gaming Hz
            Assert.True(ctrl.OnGameDetected(1001, "cs2.exe"));
            Assert.Equal(PowerProfile.Performance, ctrl.CurrentProfile);
            Assert.Equal(2, power.Applied.Count);
            Assert.Equal((280u, 360u), display.Calls.Last());

            // Duplicate PID ignored (no extra backend calls)
            Assert.False(ctrl.OnGameDetected(1001, "cs2.exe"));
            Assert.Equal(2, power.Applied.Count);

            // Game 2 starts while Game 1 active -> stays Performance, no redundant apply!
            Assert.True(ctrl.OnGameDetected(2002, "FortniteClient-Win64-Shipping.exe"));
            Assert.Equal(2, ctrl.ActiveGameCount);
            Assert.Equal(2, power.Applied.Count);
            Assert.Equal(2, display.Calls.Count);

            // Game 1 exits -> STILL Performance because Game 2 is running!
            Assert.True(ctrl.OnGameExited(1001));
            Assert.Equal(PowerProfile.Performance, ctrl.CurrentProfile);
            Assert.Equal(1, ctrl.ActiveGameCount);
            Assert.Equal(2, power.Applied.Count);

            // Unknown PID exit -> false & no-op
            Assert.False(ctrl.OnGameExited(9999));

            // Game 2 exits -> returns to Efficiency + Idle Hz
            Assert.True(ctrl.OnGameExited(2002));
            Assert.Equal(PowerProfile.Efficiency, ctrl.CurrentProfile);
            Assert.Equal(0, ctrl.ActiveGameCount);
            Assert.Equal(3, power.Applied.Count);
            Assert.Equal((144u, 120u), display.Calls.Last());
        }

        [Theory]
        [InlineData(0u, "cs2.exe")]
        [InlineData(100u, null)]
        [InlineData(100u, "")]
        public void OnGameDetected_InvalidInputs_IgnoredSafely(uint pid, string exe)
        {
            var (ctrl, power, _, _) = CreateSut();
            ctrl.Initialize();

            Assert.False(ctrl.OnGameDetected(pid, exe));
            Assert.Equal(0, ctrl.ActiveGameCount);
            Assert.Single(power.Applied);
        }

        [Theory]
        [InlineData(PowerProfile.UltraEco, 144u, 120u)]
        [InlineData(PowerProfile.Efficiency, 144u, 120u)]
        [InlineData(PowerProfile.Balanced, 144u, 120u)]
        [InlineData(PowerProfile.Performance, 280u, 360u)]
        public void ManualOverride_SuppressesAutoTransitionsUntilAutoRestored(
            PowerProfile manualProfile, uint expectedPrimaryHz, uint expectedSecondaryHz)
        {
            var (ctrl, power, display, _) = CreateSut();
            ctrl.Initialize();

            ctrl.SetManualMode(manualProfile);
            Assert.False(ctrl.AutoMode);
            Assert.Equal(manualProfile, ctrl.CurrentProfile);
            Assert.Equal((expectedPrimaryHz, expectedSecondaryHz), display.Calls.Last());

            int callsBeforeGame = power.Applied.Count;
            ctrl.OnGameDetected(555, "cs2.exe");
            ctrl.OnGameExited(555);
            Assert.Equal(callsBeforeGame, power.Applied.Count); // Manual mode stays locked!
            Assert.Equal(manualProfile, ctrl.CurrentProfile);

            // Switch back to Auto Ultra-Eco -> immediately applies UltraEco
            ctrl.SetAutoMode(ultraEco: true);
            Assert.True(ctrl.AutoMode);
            Assert.True(ctrl.AutoUseUltraEco);
            Assert.Equal(PowerProfile.UltraEco, ctrl.CurrentProfile);
        }

        [Fact]
        public void FastUserSwitching_PausesWhileDisconnectedAndRestoresOnReconnect()
        {
            var (ctrl, power, display, _) = CreateSut();
            ctrl.Initialize();

            ctrl.OnSessionDisconnected();
            Assert.False(ctrl.SessionActive);

            int powerCalls = power.Applied.Count;
            int dispCalls = display.Calls.Count;

            // Events while disconnected must NOT touch OS power or display settings!
            ctrl.OnGameDetected(777, "cs2.exe");
            ctrl.OnWakeFromSleep();
            ctrl.ToggleRefreshSwitching();
            Assert.Equal(powerCalls, power.Applied.Count);
            Assert.Equal(dispCalls, display.Calls.Count);

            // Re-enable refresh switching & reconnect -> now applies Performance for active game!
            ctrl.ToggleRefreshSwitching();
            ctrl.OnSessionConnected();
            Assert.True(ctrl.SessionActive);
            Assert.Equal(PowerProfile.Performance, ctrl.CurrentProfile);
            Assert.Equal(powerCalls + 1, power.Applied.Count);
            Assert.Equal((280u, 360u), display.Calls.Last());
        }

        [Fact]
        public void ToggleRefreshSwitching_OffRestoresGamingHz_OnReappliesCurrentProfileHz()
        {
            var (ctrl, _, display, _) = CreateSut(refreshEnabled: true);
            ctrl.Initialize();
            Assert.Equal((144u, 120u), display.Calls.Last());

            // Disable -> restores full gaming Hz (280/360)
            ctrl.ToggleRefreshSwitching();
            Assert.False(ctrl.RefreshSwitchEnabled);
            Assert.Equal((280u, 360u), display.Calls.Last());

            // Game start/exit while disabled does NOT change refresh rate
            int countBefore = display.Calls.Count;
            ctrl.OnGameDetected(42, "eldenring.exe");
            ctrl.OnGameExited(42);
            Assert.Equal(countBefore, display.Calls.Count);

            // Re-enable -> immediately drops back to idle Hz (144/120)
            ctrl.ToggleRefreshSwitching();
            Assert.True(ctrl.RefreshSwitchEnabled);
            Assert.Equal((144u, 120u), display.Calls.Last());
        }

        [Fact]
        public void BackendFailure_LogsPartialErrorWithoutThrowing()
        {
            var (ctrl, power, _, logs) = CreateSut();
            power.Succeed = false;

            ctrl.Initialize();

            Assert.Contains(logs, l => l.Contains("Partial/Error"));
        }
    }
}
