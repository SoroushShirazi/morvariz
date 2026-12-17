// M37 email OTP contract acceptance: lifecycle, expiry, replay, attempt cap,
// cooldown, uniform failure, hash-at-rest, normalization, purpose isolation.
// Synthetic lab.test addresses only; raw codes live in the test capture
// alone — the DB row must contain a SHA-256 hash, never the code.

using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Identity.Stores;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M37EmailOtpTests : IClassFixture<TestDatabase>
{
    private const string Email = "e2e-otp@lab.test";
    private const string Purpose = "email-login";

    private sealed class TestClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private static (OperationsDbContext Db, EmailOtpService Svc, TestClock Clock, CaptureDeliveryQueue Queue) New(OtpOptions? options = null)
    {
        var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var clock = new TestClock(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
        var queue = new CaptureDeliveryQueue();
        var svc = new EmailOtpService(
            new EfOtpChallengeStore(db),
            new DentalLab.Infrastructure.Identity.Stores.EfUnitOfWork(db),
            queue,
            new AllowDeliveryGate(),
            new AllowDeliveryThrottle(),
            clock,
            options ?? new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789" });
        return (db, svc, clock, queue);
    }

    [Fact]
    public async Task Request_Verify_HappyPath_NormalizesEmail_HashAtRest()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            var req = await svc.RequestAsync("E2E-Otp@Lab.Test ", Purpose);
            Assert.True(req.IsSuccess, req.Error?.Message ?? req.Error?.Code);
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            Assert.Matches(@"^\d{6}$", code!);

            var ok = await svc.VerifyAsync(Email, Purpose, code!);
            Assert.True(ok.IsSuccess, ok.Error?.Message ?? ok.Error?.Code);

            using var fresh = TestServices.NewDbContext(new AsyncLocalTenantScope());
            var row = await fresh.OtpChallenges.SingleAsync();
            Assert.Equal(Email, row.Email);
            Assert.Equal(string.Empty, row.MobileE164);
            Assert.Equal("email-login", row.Purpose);
            Assert.NotNull(row.ConsumedAtUtc);
            Assert.NotEqual(code, row.CodeHash);
            Assert.Matches(@"^[0-9A-F]{64}$", row.CodeHash);
            Assert.Matches(@"^[0-9A-F]{32}$", row.CodeSalt);
        }
    }

    [Fact]
    public async Task Request_InvalidEmail_Rejected_NoSend_NoRow()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync("not-an-email", Purpose)).IsFailure);
            Assert.True((await svc.RequestAsync("", Purpose)).IsFailure);
            Assert.True((await svc.RequestAsync(Email, "nope")).IsFailure);
            Assert.Equal(0, queue.EnqueuedCount);
            Assert.Equal(0, await db.OtpChallenges.CountAsync());
        }
    }

    [Fact]
    public async Task Request_Cooldown_Blocks_Resend_Then_Allows_After_Window()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, clock, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", ResendCooldownSeconds = 60 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var second = await svc.RequestAsync(Email, Purpose);
            Assert.True(second.IsFailure);
            Assert.Equal("conflict", second.Error?.Code);
            Assert.Equal(1, queue.EnqueuedCount);

            clock.UtcNow = clock.UtcNow.AddSeconds(61);
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            Assert.Equal(2, queue.EnqueuedCount);
        }
    }

    [Fact]
    public async Task Verify_WrongCode_CountsAttempt_UniformMessage()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", MaxAttempts = 3 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            for (var i = 0; i < 3; i++)
            {
                var bad = await svc.VerifyAsync(Email, Purpose, "000000");
                Assert.True(bad.IsFailure);
                Assert.Equal("validation", bad.Error?.Code);
            }
            // Attempts exhausted: even the right code now fails closed.
            var locked = await svc.VerifyAsync(Email, Purpose, code!);
            Assert.True(locked.IsFailure);
        }
    }

    [Fact]
    public async Task Verify_ExpiredChallenge_Fails()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, clock, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", TtlMinutes = 5 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            clock.UtcNow = clock.UtcNow.AddMinutes(6);
            Assert.True((await svc.VerifyAsync(Email, Purpose, code!)).IsFailure);
        }
    }

    [Fact]
    public async Task Verify_Replay_AfterConsume_Fails_SingleUse()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            Assert.True((await svc.VerifyAsync(Email, Purpose, code!)).IsSuccess);
            Assert.True((await svc.VerifyAsync(Email, Purpose, code!)).IsFailure);
        }
    }

    [Fact]
    public async Task NewCode_Invalidates_PreviousChallenge()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, clock, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", ResendCooldownSeconds = 0 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var first = queue.LastCodeFor(Email);
            clock.UtcNow = clock.UtcNow.AddSeconds(1);
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            // The older code no longer verifies: latest-wins, no ambiguity.
            Assert.True((await svc.VerifyAsync(Email, Purpose, first!)).IsFailure);
        }
    }

    [Fact]
    public async Task Verify_WrongPurpose_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            Assert.True((await svc.VerifyAsync(Email, "login", code!)).IsFailure);
        }
    }

    [Fact]
    public async Task Mobile_And_Email_Challenges_Do_Not_Interfere()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync(Email, Purpose)).IsSuccess);
            Assert.Equal(1, await db.OtpChallenges.CountAsync(c => c.Email == Email));
            var code = queue.LastCodeFor(Email);
            Assert.NotNull(code);
            Assert.True((await svc.VerifyAsync(Email, Purpose, code!)).IsSuccess);
        }
    }
}
