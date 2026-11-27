// M35: EF OTP challenge store (thin wrapper; guards live in OtpService).

using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Identity.Stores;

public sealed class EfOtpChallengeStore(OperationsDbContext db) : IOtpChallengeStore
{
    public async Task AddAsync(OtpChallenge challenge, CancellationToken ct = default)
    {
        await db.OtpChallenges.AddAsync(challenge, ct);
    }

    public Task<OtpChallenge?> FindLatestAsync(string mobileE164, string purpose, CancellationToken ct = default) =>
        db.OtpChallenges
            .Where(c => c.MobileE164 == mobileE164 && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task<OtpChallenge?> FindLatestByEmailAsync(string email, string purpose, CancellationToken ct = default) =>
        db.OtpChallenges
            .Where(c => c.Email == email && c.Purpose == purpose)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task UpdateAsync(OtpChallenge challenge, CancellationToken ct = default)
    {
        db.OtpChallenges.Update(challenge);
        return Task.CompletedTask;
    }
}
