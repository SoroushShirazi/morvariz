// FIN-1: billing mappings. Schema `billing`. No cross-schema FKs (ADR-0008):
// case/clinic links are Guid references checked by FinanceService (ref-check pattern).
//
// SQL-SERVER-ONLY FILTERED UNIQUES: the two filtered unique indexes below use
// T-SQL filter syntax with bracket-quoted identifiers (`[Status]`, `[IdempotencyKey]`).
// They are created by the M16_Billing migration against SQL Server / LocalDB and are
// NOT portable to SQLite or PostgreSQL. The integration suite therefore runs billing
// persistence against the real SQL Server Test DB so these constraints are exercised
// for real; every filtered guarantee ALSO has a service-level guard (A5 live-invoice
// check, A10 idempotency-key lookup) so behavior fails safe even where the provider
// cannot enforce partial uniques.

using DentalLab.Domain.Finance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DentalLab.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> b)
    {
        b.ToTable("Invoices", "billing");
        b.HasKey(x => x.InvoiceId);
        b.Property(x => x.InvoiceNumber).HasMaxLength(32).IsRequired();
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Subtotal).HasColumnType("decimal(19,4)");
        b.Property(x => x.DiscountAmount).HasColumnType("decimal(19,4)");
        b.Property(x => x.Total).HasColumnType("decimal(19,4)");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
        b.Property(x => x.CancelReason).HasMaxLength(1000);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        // A10: idempotency keys are per-org unique (nulls excluded — keyless invoices repeat freely).
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_Invoice_Org_Key");
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.OrgId, x.InvoiceNumber }).IsUnique().HasDatabaseName("UX_Invoice_Org_Number");
        // A5: one live invoice per case — cancelled rows may repeat the case, live ones may not.
        b.HasIndex(x => new { x.OrgId, x.CaseId })
            .IsUnique()
            .HasFilter("[Status] <> 'Cancelled'")
            .HasDatabaseName("UX_Invoice_Org_Case_Active");
        b.HasIndex(x => new { x.OrgId, x.Status }).HasDatabaseName("IX_Invoice_Org_Status");
        b.HasIndex(x => new { x.OrgId, x.ClinicId }).HasDatabaseName("IX_Invoice_Org_Clinic");
    }
}

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> b)
    {
        b.ToTable("InvoiceLines", "billing");
        b.HasKey(x => x.InvoiceLineId);
        b.Property(x => x.Description).HasMaxLength(500).IsRequired();
        b.Property(x => x.UnitPrice).HasColumnType("decimal(19,4)");
        b.Property(x => x.LineTotal).HasColumnType("decimal(19,4)");
        // Feature 42: commercial provenance snapshot (JSON). Append-only once written.
        b.Property(x => x.CommercialSnapshotJson).HasColumnType("nvarchar(max)");
        b.HasIndex(x => new { x.OrgId, x.InvoiceId }).HasDatabaseName("IX_InvoiceLine_Org_Invoice");
    }
}

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> b)
    {
        b.ToTable("Payments", "billing");
        b.HasKey(x => x.PaymentId);
        b.Property(x => x.Amount).HasColumnType("decimal(19,4)");
        b.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        b.Property(x => x.Method).HasMaxLength(50);
        b.Property(x => x.Reference).HasMaxLength(100);
        b.Property(x => x.IdempotencyKey).HasMaxLength(100);
        // A10: idempotency keys are per-org unique (nulls excluded — keyless payments repeat freely).
        // Keys are case-sensitive (Ordinal) at the app layer; the unique index follows
        // the database collation (default SQL Server CI collations conflate case), so a
        // future migration may pin a BIN2 collation here — the service Ordinal check
        // stays authoritative either way.
        b.HasIndex(x => new { x.OrgId, x.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL")
            .HasDatabaseName("UX_Payment_Org_Key");
        b.HasIndex(x => new { x.OrgId, x.InvoiceId }).HasDatabaseName("IX_Payment_Org_Invoice");
    }
}
