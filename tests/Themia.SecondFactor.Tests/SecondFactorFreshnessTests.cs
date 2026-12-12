using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Themia.SecondFactor.DependencyInjection;
using Xunit;

namespace Themia.SecondFactor.Tests;

public sealed class SecondFactorFreshnessTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(7);

    private static ISecondFactorFreshness Build(DateTimeOffset now, TimeSpan? maxAge = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FakeTimeProvider(now));
        services.AddThemiaSecondFactor(
            new byte[32],
            o => { o.Issuer = "Test"; o.StrongAuthMaxAge = maxAge ?? MaxAge; },
            w => { w.ServerDomain = "localhost"; w.ServerName = "Test"; w.Origins.Add("https://localhost"); });
        return services.BuildServiceProvider().GetRequiredService<ISecondFactorFreshness>();
    }

    private static MfaProof Strong(TimeSpan age, bool recoveryOnly = false) =>
        new(MfaStrength.Strong, Now - age, recoveryOnly);

    [Fact]
    public void IsFreshStrong_ShouldBeFalse_WhenThereIsNoProof() =>
        Assert.False(Build(Now).IsFreshStrong(null));

    [Fact]
    public void IsFreshStrong_ShouldBeFalse_WhenTheProofIsWeak() =>
        Assert.False(Build(Now).IsFreshStrong(Strong(TimeSpan.Zero) with { Strength = MfaStrength.Weak }));

    [Fact]
    public void IsFreshStrong_ShouldBeFalse_WhenTheProofCameFromARecoveryCodeOnly() =>
        Assert.False(Build(Now).IsFreshStrong(Strong(TimeSpan.Zero, recoveryOnly: true)));

    [Fact]
    public void IsFreshStrong_ShouldBeTrue_UpToTheConfiguredMaxAge_AndFalseJustPastIt()
    {
        var sut = Build(Now);

        Assert.True(sut.IsFreshStrong(Strong(MaxAge)));
        Assert.False(sut.IsFreshStrong(Strong(MaxAge + TimeSpan.FromTicks(1))));
    }

    [Fact]
    public void IsFreshStrong_ShouldAllowTwoMinutesOfFutureSkew_AndNoMore()
    {
        var sut = Build(Now);

        Assert.True(sut.IsFreshStrong(Strong(-TimeSpan.FromMinutes(2))));
        Assert.False(sut.IsFreshStrong(Strong(-TimeSpan.FromMinutes(2) - TimeSpan.FromTicks(1))));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("weak", false)]
    [InlineData("recovery", false)]
    [InlineData("edge", true)]
    [InlineData("past-edge", false)]
    [InlineData("skew", true)]
    public async Task IsFreshStrong_ShouldAgreeWithWhatTheAdminResetEnforces(string? kind, bool fresh)
    {
        MfaProof? proof = kind switch
        {
            "weak" => Strong(TimeSpan.Zero) with { Strength = MfaStrength.Weak },
            "recovery" => Strong(TimeSpan.Zero, recoveryOnly: true),
            "edge" => Strong(MaxAge),
            "past-edge" => Strong(MaxAge + TimeSpan.FromTicks(1)),
            "skew" => Strong(-TimeSpan.FromMinutes(2)),
            _ => null,
        };
        var admin = new SecondFactorAdminService(
            new NoopResetStore(), new AllowAll(), [], Options.Create(new SecondFactorOptions { StrongAuthMaxAge = MaxAge }),
            new FakeTimeProvider(Now), Microsoft.Extensions.Logging.Abstractions.NullLogger<SecondFactorAdminService>.Instance);

        var outcome = await admin.ResetAsync(new MfaSubject("actor", "t", new HashSet<string>()), proof, "target", "reason");

        Assert.Equal(fresh, Build(Now).IsFreshStrong(proof));
        Assert.Equal(!fresh, outcome == MfaAdminResetOutcome.StepUpRequired);
    }

    private sealed class NoopResetStore : IMfaResetStore
    {
        public Task<int> ResetAsync(string? tenantId, string userId, string actor, string action, string reason, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(1);
    }

    private sealed class AllowAll : IMfaActOnPolicy
    {
        public Task<bool> CanActOnAsync(MfaSubject actor, string targetUserId, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
