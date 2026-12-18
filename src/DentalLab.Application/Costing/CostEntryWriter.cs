// Module 09: idempotent cost-entry writer. Resolves configured cost categories
// and historical reporting-currency conversion; unresolved conversion stays
// provisional with an explicit data issue (never a guessed rate).

using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing;

public sealed class CostEntryWriter(
    ICostingStore store,
    ICostingSourceReader reader,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<(CostEntry Entry, bool Replayed)>> CreateAsync(
        Guid orgId, Guid? actorMembershipId, CostEntry seed, CostingSettings settings,
        IReadOnlyList<CostCategory> categories, bool autoVerify, CancellationToken ct = default)
    {
        var key = CostingSupport.Trim(seed.IdempotencyKey);
        if (key.Length is < 1 or > 200)
            return Result<(CostEntry, bool)>.Fail(Errors.Validation("Cost entry idempotency key is required (1-200 characters)."));
        seed.IdempotencyKey = key;
        var existing = await store.FindCostEntryByIdempotencyKeyAsync(orgId, key, ct);
        if (existing is not null) return Result<(CostEntry, bool)>.Ok((existing, true));

        var category = categories.FirstOrDefault(c => c.OrgId == orgId && c.IsActive
            && string.Equals(c.Code, seed.CategoryCode, StringComparison.OrdinalIgnoreCase));
        if (seed.CostCategoryId != Guid.Empty)
        {
            category = categories.FirstOrDefault(c => c.OrgId == orgId && c.CategoryId == seed.CostCategoryId) ?? category;
        }
        if (category is null)
            return Result<(CostEntry, bool)>.Fail(Errors.Validation($"Cost category '{seed.CategoryCode}' is not active in this organization."));
        seed.CostCategoryId = category.CategoryId;
        seed.CategoryCode = category.Code;
        seed.Classification = category.Classification;
        seed.CostKind = category.Kind;

        var currency = CostingSupport.NormalizeCurrency(seed.OriginalCurrency);
        if (!CostingSupport.IsValidCurrency(currency))
            return Result<(CostEntry, bool)>.Fail(Errors.Validation("Cost entry currency must be a 3-letter ISO code."));
        seed.OriginalCurrency = currency;
        seed.ReportingCurrency = settings.ReportingCurrency;
        if (seed.EntryId == Guid.Empty) seed.EntryId = Guid.NewGuid();
        seed.OrgId = orgId;
        seed.OriginalAmount = CostingSupport.Round4(seed.OriginalAmount);
        seed.Quantity = CostingSupport.Round6(seed.Quantity);
        seed.UnitRate = seed.UnitRate.HasValue ? CostingSupport.Round6(seed.UnitRate.Value) : null;
        seed.RecordedAtUtc = clock.UtcNow;
        seed.RecordedByMembershipId = actorMembershipId;
        if (seed.EffectiveDate == default) seed.EffectiveDate = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (string.IsNullOrWhiteSpace(seed.Unit)) seed.Unit = "unit";

        decimal? converted;
        decimal? appliedRate;
        Guid? fxId = null;
        if (string.Equals(currency, settings.ReportingCurrency, StringComparison.Ordinal))
        {
            appliedRate = 1m;
            converted = CostingSupport.Round4(seed.OriginalAmount);
            seed.ExchangeRateDate = seed.EffectiveDate;
        }
        else
        {
            var fx = await store.FindEffectiveExchangeRateAsync(orgId, currency, settings.ReportingCurrency, seed.EffectiveDate, ct);
            if (fx is null)
            {
                converted = null; appliedRate = null;
                await CostingSupport.RecordIssueAsync(store, uow, clock, orgId, seed.CaseId,
                    seed.SourceModule, seed.SourceRecordType, seed.SourceRecordId,
                    CostIssueCategories.MissingExchangeRate,
                    $"No approved exchange rate from {currency} to {settings.ReportingCurrency} effective on or before {seed.EffectiveDate:yyyy-MM-dd}; {seed.OriginalAmount:0.####} {currency} remains unconverted.",
                    CostingSupport.Serialize(new { from = currency, to = settings.ReportingCurrency, effectiveDate = seed.EffectiveDate, entryKey = key }),
                    ct);
            }
            else
            {
                fxId = fx.ExchangeRateId; appliedRate = fx.Rate; seed.ExchangeRateDate = fx.EffectiveDate;
                converted = CostingSupport.Round4(seed.OriginalAmount * fx.Rate);
            }
        }
        seed.ExchangeRate = appliedRate;
        seed.ExchangeRateId = fxId;
        seed.ConvertedAmount = converted;
        seed.EntryState = autoVerify && converted.HasValue ? CostEntryStates.Verified : CostEntryStates.Provisional;
        seed.CalculationSnapshotJson = CostingSupport.Serialize(new
        {
            source = new { module = seed.SourceModule, recordType = seed.SourceRecordType, recordId = seed.SourceRecordId },
            category = new { code = seed.CategoryCode, classification = seed.Classification, kind = seed.CostKind },
            quantity = seed.Quantity, unit = seed.Unit, unitRate = seed.UnitRate,
            originalAmount = seed.OriginalAmount, originalCurrency = seed.OriginalCurrency,
            reportingCurrency = seed.ReportingCurrency, exchangeRate = appliedRate,
            exchangeRateId = fxId, exchangeRateDate = seed.ExchangeRateDate,
            convertedAmount = converted, effectiveDate = seed.EffectiveDate,
            roundingPolicy = "AwayFromZero4", calculationVersion = 1,
            capturedAtUtc = seed.RecordedAtUtc
        });
        await store.AddCostEntryAsync(seed, ct);
        await store.AddEntryHistoryAsync(new CostEntryHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = orgId, EntryId = seed.EntryId, Action = "Created",
            ActorMembershipId = actorMembershipId, OccurredAtUtc = seed.RecordedAtUtc,
            Reason = seed.Notes,
            DetailsJson = CostingSupport.Serialize(new
            {
                amount = seed.OriginalAmount, currency = seed.OriginalCurrency,
                convertedAmount = seed.ConvertedAmount, reportingCurrency = seed.ReportingCurrency,
                state = seed.EntryState, sourceModule = seed.SourceModule,
                sourceRecordType = seed.SourceRecordType, sourceRecordId = seed.SourceRecordId
            })
        }, ct);
        return Result<(CostEntry, bool)>.Ok((seed, false));
    }
}
