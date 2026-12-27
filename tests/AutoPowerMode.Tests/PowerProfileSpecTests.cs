using System;
using AutoPowerMode;
using Xunit;

namespace AutoPowerMode.Tests
{
    public class PowerProfileSpecTests
    {
        [Theory]
        [InlineData(PowerProfile.Performance, "ded574b5-45a0-4f42-8737-46345c09c238", 0u, 0u, 100u, 2u)]
        [InlineData(PowerProfile.Balanced,    "00000000-0000-0000-0000-000000000000", 1u, 50u, 50u, 3u)]
        [InlineData(PowerProfile.Efficiency,  "961cc777-2547-4f9d-8174-7d86181b8a7a", 2u, 80u, 10u, 3u)]
        [InlineData(PowerProfile.UltraEco,    "961cc777-2547-4f9d-8174-7d86181b8a7a", 2u, 90u, 5u,  0u)]
        public void ForProfile_MatchesExpectedHardwareParameters(
            PowerProfile profile, string expectedGuid, uint expectedAspm, uint expectedEpp, uint expectedMinCores, uint expectedBoost)
        {
            var spec = PowerProfileSpec.ForProfile(profile);

            Assert.Equal(profile, spec.Profile);
            Assert.Equal(new Guid(expectedGuid), spec.OverlayGuid);
            Assert.Equal(expectedAspm, spec.Aspm);
            Assert.Equal(expectedEpp, spec.Epp);
            Assert.Equal(expectedMinCores, spec.MinCores);
            Assert.Equal(expectedBoost, spec.BoostMode);
            Assert.False(string.IsNullOrWhiteSpace(spec.Description));
        }

        [Fact]
        public void ForProfile_MonotonicEfficiencyVsPerformanceInvariants()
        {
            var perf = PowerProfileSpec.ForProfile(PowerProfile.Performance);
            var bal = PowerProfileSpec.ForProfile(PowerProfile.Balanced);
            var eff = PowerProfileSpec.ForProfile(PowerProfile.Efficiency);
            var eco = PowerProfileSpec.ForProfile(PowerProfile.UltraEco);

            // EPP: 0 (max perf) < Balanced < Efficiency < UltraEco (max efficiency)
            Assert.True(perf.Epp < bal.Epp && bal.Epp < eff.Epp && eff.Epp < eco.Epp);
            // MinCores: UltraEco < Efficiency < Balanced < Performance (100% unparked)
            Assert.True(eco.MinCores < eff.MinCores && eff.MinCores < bal.MinCores && bal.MinCores < perf.MinCores);
            // ASPM: Off (0) <= Moderate (1) <= Max Savings (2)
            Assert.True(perf.Aspm < bal.Aspm && bal.Aspm < eff.Aspm && eff.Aspm == eco.Aspm);
            // All percentage settings stay within Windows [0, 100] bounds
            foreach (var s in new[] { perf, bal, eff, eco })
            {
                Assert.InRange(s.Epp, 0u, 100u);
                Assert.InRange(s.MinCores, 0u, 100u);
                Assert.InRange(s.Aspm, 0u, 2u);
            }
        }

        [Fact]
        public void ForProfile_InvalidEnumValue_FallsBackSafelyToEfficiency()
        {
            var spec = PowerProfileSpec.ForProfile((PowerProfile)999);
            Assert.Equal(PowerProfile.Efficiency, spec.Profile);
        }
    }
}
