// M35 OTP contract acceptance: lifecycle, expiry, replay, attempt cap,
// cooldown, uniform failure, hash-at-rest, gate fail-fast. Synthetic mobiles
// only (0912xxxxxx range); raw codes live in the QUEUE payload alone — the
// DB row must contain a SHA-256 hash, never the code.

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
public sealed class M35OtpTests : IClassFixture<TestDatabase>
{
    private const string Mobile = "09120000001";
    private const string MobileE164 = "+989120000001";
    private const string Purpose = "login";

    private sealed class TestClock(DateTimeOffset now) : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    private static (OperationsDbContext Db, OtpService Svc, TestClock Clock, CaptureDeliveryQueue Queue) New(OtpOptions? options = null)
    {
        var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var clock = new TestClock(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));
        var queue = new CaptureDeliveryQueue();
        var svc = new OtpService(
            new EfOtpChallengeStore(db),
            new EfUnitOfWork(db),
            queue,
            new AllowDeliveryGate(),
            new AllowDeliveryThrottle(),
            clock,
            options ?? new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789" });
        return (db, svc, clock, queue);
    }

    [Fact]
    public async Task Request_Verify_HappyPath_PersianDigits_HashAtRest()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            var req = await svc.RequestAsync("۰۹۱۲۰۰۰۰۰۰۱", Purpose);
            Assert.True(req.IsSuccess, req.Error?.Message ?? req.Error?.Code);
            var code = queue.LastCodeFor(MobileE164);
            Assert.NotNull(code);
            Assert.Matches(@"^\d{6}$", code!);

            var ok = await svc.VerifyAsync(Mobile, Purpose, code!);
            Assert.True(ok.IsSuccess, ok.Error?.Message ?? ok.Error?.Code);

            using var fresh = TestServices.NewDbContext(new AsyncLocalTenantScope());
            var row = await fresh.OtpChallenges.SingleAsync();
            Assert.Equal(MobileE164, row.MobileE164);
            Assert.NotNull(row.ConsumedAtUtc);
            Assert.NotEqual(code, row.CodeHash);
            Assert.Matches(@"^[0-9A-F]{64}$", row.CodeHash);
            Assert.Matches(@"^[0-9A-F]{32}$", row.CodeSalt);
            Assert.NotEqual(code, row.CodeSalt);
        }
    }

    [Fact]
    public async Task Request_InvalidMobile_Rejected_NoSms_NoRow()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync("not-a-number", Purpose)).IsFailure);
            Assert.True((await svc.RequestAsync("", Purpose)).IsFailure);
            Assert.True((await svc.RequestAsync(Mobile, "")).IsFailure);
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
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var second = await svc.RequestAsync(Mobile, Purpose);
            Assert.True(second.IsFailure);
            Assert.Equal("conflict", second.Error?.Code);
            Assert.Equal(1, queue.EnqueuedCount);

            clock.UtcNow = clock.UtcNow.AddSeconds(61);
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            Assert.Equal(2, queue.EnqueuedCount);
        }
    }

    [Fact]
    public async Task Verify_WrongCode_UniformFailure_And_AttemptCap_Locks()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", MaxAttempts = 3 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var real = queue.LastCodeFor(MobileE164);
            Assert.NotNull(real);

            for (var i = 0; i < 3; i++)
            {
                var bad = await svc.VerifyAsync(Mobile, Purpose, "000000");
                Assert.True(bad.IsFailure);
                Assert.Equal("validation", bad.Error?.Code);
                Assert.Equal("Code is invalid or expired.", bad.Error?.Message);
            }
            using var fresh = TestServices.NewDbContext(new AsyncLocalTenantScope());
            Assert.Equal(3, (await fresh.OtpChallenges.SingleAsync()).AttemptCount);

            // Even the correct code is now rejected with the SAME uniform message.
            var locked = await svc.VerifyAsync(Mobile, Purpose, real!);
            Assert.True(locked.IsFailure);
            Assert.Equal("Code is invalid or expired.", locked.Error?.Message);
        }
    }

    [Fact]
    public async Task Verify_Expired_Challenge_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, clock, queue) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", TtlMinutes = 5 });
        using (db)
        {
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(MobileE164);
            Assert.NotNull(code);
            clock.UtcNow = clock.UtcNow.AddMinutes(6);
            var expired = await svc.VerifyAsync(Mobile, Purpose, code!);
            Assert.True(expired.IsFailure);
            Assert.Equal("Code is invalid or expired.", expired.Error?.Message);
        }
    }

    [Fact]
    public async Task Verify_Expired_RowEdit_Rejected_WhiteBox()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(MobileE164);
            Assert.NotNull(code);
            var row = await db.OtpChallenges.SingleAsync();
            row.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
            // Fresh service+context so the edited row is re-read from the DB.
            using var db2 = TestServices.NewDbContext(new AsyncLocalTenantScope());
            var svc2 = new OtpService(
                new EfOtpChallengeStore(db2), new EfUnitOfWork(db2), queue,
                new AllowDeliveryGate(), new AllowDeliveryThrottle(), new TestClock(DateTimeOffset.UtcNow), new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789" });
            var expired = await svc2.VerifyAsync(Mobile, Purpose, code!);
            Assert.True(expired.IsFailure);
            Assert.Equal("Code is invalid or expired.", expired.Error?.Message);
        }
    }

    [Fact]
    public async Task Verify_Replay_After_Consume_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, queue) = New();
        using (db)
        {
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var code = queue.LastCodeFor(MobileE164);
            Assert.NotNull(code);
            Assert.True((await svc.VerifyAsync(Mobile, Purpose, code!)).IsSuccess);
            var replay = await svc.VerifyAsync(Mobile, Purpose, code!);
            Assert.True(replay.IsFailure);
            Assert.Equal("Code is invalid or expired.", replay.Error?.Message);
        }
    }

    [Fact]
    public async Task Verify_UniformFailure_UnknownMobile_Matches_WrongCode()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, _, _) = New();
        using (db)
        {
            var unknown = await svc.VerifyAsync("09120000002", Purpose, "123456");
            Assert.True(unknown.IsFailure);
            Assert.True((await svc.RequestAsync(Mobile, Purpose)).IsSuccess);
            var wrong = await svc.VerifyAsync(Mobile, Purpose, "123456");
            Assert.True(wrong.IsFailure);
            Assert.Equal(unknown.Error?.Code, wrong.Error?.Code);
            Assert.Equal(unknown.Error?.Message, wrong.Error?.Message);
        }
    }

    [Fact]
    public async Task DeniedProvider_FailFast_NoSilentDelivery()
    {
        await TestDatabaseSetup.ResetAsync();
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        var svc = new OtpService(
            new EfOtpChallengeStore(db), new EfUnitOfWork(db),
            new CaptureDeliveryQueue(), new DenyDeliveryGate(),
            new AllowDeliveryThrottle(), new TestClock(DateTimeOffset.UtcNow), new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.RequestAsync(Mobile, Purpose));
    }

    [Fact]
    public async Task Salts_Are_PerChallenge_Random()
    {
        await TestDatabaseSetup.ResetAsync();
        var (db, svc, clock, _) = New(new OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", ResendCooldownSeconds = 0 });
        using (db)
        {
            Assert.True((await svc.RequestAsync("09120000003", Purpose)).IsSuccess);
            clock.UtcNow = clock.UtcNow.AddSeconds(61);
            Assert.True((await svc.RequestAsync("09120000004", Purpose)).IsSuccess);
            using var fresh = TestServices.NewDbContext(new AsyncLocalTenantScope());
            var rows = await fresh.OtpChallenges.OrderBy(c => c.CreatedAtUtc).ToListAsync();
            Assert.Equal(2, rows.Count);
            Assert.NotEqual(rows[0].CodeSalt, rows[1].CodeSalt);
            Assert.NotEqual(rows[0].CodeHash, rows[1].CodeHash);
        }
    }
}
