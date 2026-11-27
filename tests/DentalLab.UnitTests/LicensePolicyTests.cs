// Licensing unit acceptance: every row of the master brief's access-mode table,
// the 72-hour warning window, clock-tamper tolerance, device binding and the
// "no row = unmanaged" default. A change to the mapping fails here first.

using DentalLab.Domain.Licensing;

namespace DentalLab.UnitTests;

public sealed class LicensePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);

    private static License Row(
        string status = LicenseStatus.Active,
        DateTimeOffset? expiresAt = null,
        string? deviceId = "lab-pc-1") => new()
    {
        LicenseId = Guid.NewGuid(),
        OrgId = Guid.NewGuid(),
        DeviceId = deviceId,
        PlanCode = LicensePlans.Lab1y,
        Seats = 25,
        IssuedAtUtc = Now.AddDays(-30),
        ExpiresAtUtc = expiresAt ?? Now.AddDays(30),
        Status = status,
        Source = LicenseSource.Online
    };

    [Fact]
    public void Active_license_allows_writes()
    {
        var evaluation = LicensePolicy.Evaluate(Row(), Now, "lab-pc-1", Now.AddMinutes(-1));
        Assert.Equal(LicenseMode.Active, evaluation.Mode);
        Assert.Equal(LicenseCodes.Active, evaluation.Code);
        Assert.True(evaluation.AllowsWrites);
    }

    [Fact]
    public void Within_72_hours_is_ExpiringSoon_but_still_Active()
    {
        var row = Row(expiresAt: Now.AddHours(71));
        var evaluation = LicensePolicy.Evaluate(row, Now, "lab-pc-1", Now.AddMinutes(-1));
        Assert.Equal(LicenseMode.Active, evaluation.Mode);
        Assert.Equal(LicenseCodes.ExpiringSoon, evaluation.Code);
        Assert.True(evaluation.AllowsWrites);
        Assert.Equal(LicenseStates.ExpiringSoon,
            LicensePolicy.DisplayStatus(row, Now, "lab-pc-1", Now.AddMinutes(-1)));
    }

    [Fact]
    public void Exactly_72_hours_is_still_ExpiringSoon_and_73_is_not()
    {
        Assert.Equal(LicenseCodes.ExpiringSoon,
            LicensePolicy.Evaluate(Row(expiresAt: Now.AddHours(72)), Now, "lab-pc-1", null).Code);
        Assert.Equal(LicenseCodes.Active,
            LicensePolicy.Evaluate(Row(expiresAt: Now.AddHours(73)), Now, "lab-pc-1", null).Code);
    }

    [Fact]
    public void Expired_license_is_ReadOnly_with_license_read_only()
    {
        var row = Row(expiresAt: Now.AddMinutes(-1));
        var evaluation = LicensePolicy.Evaluate(row, Now, "lab-pc-1", Now.AddHours(-2));
        Assert.Equal(LicenseMode.ReadOnly, evaluation.Mode);
        Assert.Equal(LicenseCodes.ReadOnly, evaluation.Code);
        Assert.False(evaluation.AllowsWrites);
        Assert.Equal(LicenseStates.Expired,
            LicensePolicy.DisplayStatus(row, Now, "lab-pc-1", Now.AddHours(-2)));
    }

    [Fact]
    public void Expiry_instant_itself_is_read_only()
    {
        var row = Row(expiresAt: Now);
        Assert.Equal(LicenseCodes.ReadOnly,
            LicensePolicy.Evaluate(row, Now, "lab-pc-1", Now.AddHours(-1)).Code);
    }

    [Fact]
    public void Revoked_license_is_Blocked_with_license_revoked()
    {
        var row = Row(status: LicenseStatus.Revoked, expiresAt: Now.AddDays(30));
        row.RevokedAtUtc = Now.AddHours(-1);
        row.RevokeReason = "payment reversed";
        var evaluation = LicensePolicy.Evaluate(row, Now, "lab-pc-1", Now.AddMinutes(-5));
        Assert.Equal(LicenseMode.Blocked, evaluation.Mode);
        Assert.Equal(LicenseCodes.Revoked, evaluation.Code);
        Assert.False(evaluation.AllowsWrites);
    }

    [Fact]
    public void Revocation_outranks_device_mismatch_and_expiry()
    {
        var row = Row(status: LicenseStatus.Revoked, expiresAt: Now.AddDays(-10), deviceId: "other");
        Assert.Equal(LicenseCodes.Revoked, LicensePolicy.Evaluate(row, Now, "lab-pc-1", null).Code);
    }

    [Fact]
    public void Device_mismatch_is_ReadOnly_with_license_device_mismatch()
    {
        var row = Row(deviceId: "other-device");
        var evaluation = LicensePolicy.Evaluate(row, Now, "lab-pc-1", Now.AddMinutes(-1));
        Assert.Equal(LicenseMode.ReadOnly, evaluation.Mode);
        Assert.Equal(LicenseCodes.DeviceMismatch, evaluation.Code);
        Assert.Equal(LicenseStates.DeviceMismatch,
            LicensePolicy.DisplayStatus(row, Now, "lab-pc-1", Now.AddMinutes(-1)));
    }

    [Fact]
    public void Unbound_license_matches_any_device()
    {
        var row = Row(deviceId: null);
        Assert.Equal(LicenseCodes.Active, LicensePolicy.Evaluate(row, Now, "anything", null).Code);
        Assert.True(LicensePolicy.DeviceMatches(null, null));
    }

    [Fact]
    public void Device_id_comparison_ignores_case_and_padding()
    {
        Assert.True(LicensePolicy.DeviceMatches(" Lab-PC-1 ", "lab-pc-1"));
        Assert.False(LicensePolicy.DeviceMatches("lab-pc-1", null));
        Assert.False(LicensePolicy.DeviceMatches("lab-pc-1", " "));
    }

    [Fact]
    public void Clock_moved_back_more_than_an_hour_is_tampered()
    {
        var lastSeen = Now.AddHours(2);
        var evaluation = LicensePolicy.Evaluate(Row(deviceId: null), Now, "lab-pc-1", lastSeen);
        Assert.Equal(LicenseMode.ReadOnly, evaluation.Mode);
        Assert.Equal(LicenseCodes.ClockTampered, evaluation.Code);
        Assert.Equal(LicenseStates.Tampered, LicensePolicy.DisplayStatus(Row(deviceId: null), Now, "lab-pc-1", lastSeen));
    }

    [Fact]
    public void Clock_within_one_hour_of_last_seen_is_not_tampered()
    {
        var evaluation = LicensePolicy.Evaluate(Row(deviceId: null), Now, "lab-pc-1", Now.AddMinutes(59));
        Assert.Equal(LicenseMode.Active, evaluation.Mode);
        Assert.NotEqual(LicenseCodes.ClockTampered, evaluation.Code);
    }

    [Fact]
    public void Clock_tamper_outranks_expiry_but_not_revocation()
    {
        var tampered = Row(expiresAt: Now.AddDays(-1), deviceId: null);
        Assert.Equal(LicenseCodes.ClockTampered,
            LicensePolicy.Evaluate(tampered, Now, "lab-pc-1", Now.AddHours(3)).Code);
    }

    [Fact]
    public void No_license_row_is_unmanaged_and_allows_writes()
    {
        var evaluation = LicensePolicy.Evaluate(null, Now, "lab-pc-1", null);
        Assert.Equal(LicenseMode.Active, evaluation.Mode);
        Assert.Equal(LicenseCodes.NotRequired, evaluation.Code);
        Assert.True(evaluation.AllowsWrites);
        Assert.Equal(0, LicensePolicy.RemainingSeconds(null, Now));
    }

    [Fact]
    public void Remaining_seconds_never_go_negative()
    {
        var future = Row(expiresAt: Now.AddHours(1));
        Assert.Equal(3600, LicensePolicy.RemainingSeconds(future, Now));
        Assert.Equal(0, LicensePolicy.RemainingSeconds(future, Now.AddHours(2)));
    }

    [Theory]
    [InlineData(LicensePlans.Demo24h, 3)]
    [InlineData(LicensePlans.Demo7d, 3)]
    [InlineData(LicensePlans.Trial30d, 10)]
    [InlineData(LicensePlans.Lab1y, 25)]
    public void Plan_presets_carry_the_documented_seat_limits(string code, int seats)
    {
        var plan = LicensePlans.Find(code);
        Assert.NotNull(plan);
        Assert.Equal(seats, plan!.Seats);
    }

    [Fact]
    public void Demo24h_is_one_day_and_Enterprise_is_unlimited()
    {
        Assert.Equal(TimeSpan.FromHours(24), LicensePlans.Find(LicensePlans.Demo24h)!.Duration);
        Assert.Null(LicensePlans.Find(LicensePlans.Enterprise)!.Seats);
        Assert.True(LicensePlans.Find(LicensePlans.Enterprise)!.Unlimited);
    }

    [Fact]
    public void Plan_lookup_is_case_insensitive_and_rejects_unknown_codes()
    {
        Assert.Equal(LicensePlans.Demo24h, LicensePlans.Find("demo24H")!.Code);
        Assert.Null(LicensePlans.Find("Unknown"));
        Assert.Null(LicensePlans.Find(null));
    }
}
