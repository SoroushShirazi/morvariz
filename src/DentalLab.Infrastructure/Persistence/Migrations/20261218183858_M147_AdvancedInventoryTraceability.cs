using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DentalLab.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M147_AdvancedInventoryTraceability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "inventory",
                table: "StockMovements",
                type: "nvarchar(24)",
                maxLength: 24,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(16)",
                oldMaxLength: 16);

            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WarehouseId",
                schema: "inventory",
                table: "StockLocations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                schema: "inventory",
                table: "InventoryUnitConversions",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "OpenedAtUtc",
                schema: "inventory",
                table: "InventoryLots",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OpenedByMembershipId",
                schema: "inventory",
                table: "InventoryLots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OpenedPolicyNote",
                schema: "inventory",
                table: "InventoryLots",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentLotId",
                schema: "inventory",
                table: "InventoryLots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PostOpeningExpiryDays",
                schema: "inventory",
                table: "InventoryLots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SourceReceiptLineId",
                schema: "inventory",
                table: "InventoryLots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "UsableUntilDate",
                schema: "inventory",
                table: "InventoryLots",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VariantId",
                schema: "inventory",
                table: "InventoryLots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BatchRecallActions",
                schema: "inventory",
                columns: table => new
                {
                    ActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TargetReference = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: true),
                    DetailsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PerformedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PerformedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BatchRecallActions", x => x.ActionId);
                });

            migrationBuilder.CreateTable(
                name: "BatchRecalls",
                schema: "inventory",
                columns: table => new
                {
                    RecallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ManufacturerLotLabel = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SourceType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RequiredContainment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LinkedCapaActionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkedNonconformanceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ImpactJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ImpactGeneratedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    InitiatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InitiatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ClosedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosureNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BatchRecalls", x => x.RecallId);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceiptLines",
                schema: "inventory",
                columns: table => new
                {
                    LineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    ConversionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LotNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SupplierLot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ManufacturerLot = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ManufactureDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    UnitCost = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    DestinationLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IncomingInspectionRequired = table.Column<bool>(type: "bit", nullable: false),
                    InspectionState = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReceivedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    AcceptedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    RejectedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InspectionReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceiptLines", x => x.LineId);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReceipts",
                schema: "inventory",
                columns: table => new
                {
                    ReceiptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SupplierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SupplierReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    DeliveryReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReceiptDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SubmittedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReceivedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReceipts", x => x.ReceiptId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryItemVariants",
                schema: "inventory",
                columns: table => new
                {
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    Manufacturer = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Shade = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Diameter = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Thickness = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    AttributesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryItemVariants", x => x.VariantId);
                });

            migrationBuilder.CreateTable(
                name: "InventorySettings",
                schema: "inventory",
                columns: table => new
                {
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdvancedInventoryEnabled = table.Column<bool>(type: "bit", nullable: false),
                    RequireBatchTracking = table.Column<bool>(type: "bit", nullable: false),
                    RequireExpiryTracking = table.Column<bool>(type: "bit", nullable: false),
                    DefaultSelectionPolicy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ExpiryWarningDays = table.Column<int>(type: "int", nullable: false),
                    ExpirySafetyBufferDays = table.Column<int>(type: "int", nullable: false),
                    RequireIncomingInspection = table.Column<bool>(type: "bit", nullable: false),
                    AutoQuarantineOnStorageDeviation = table.Column<bool>(type: "bit", nullable: false),
                    AllowPartialReservations = table.Column<bool>(type: "bit", nullable: false),
                    RequireAdjustmentApproval = table.Column<bool>(type: "bit", nullable: false),
                    ValuationPolicy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ValuationCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    RecallEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ReplenishmentEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventorySettings", x => x.OrgId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryUnitDefinitions",
                schema: "inventory",
                columns: table => new
                {
                    UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Dimension = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Precision = table.Column<int>(type: "int", nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsSystemDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryUnitDefinitions", x => x.UnitId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryWarehouseMemberships",
                schema: "inventory",
                columns: table => new
                {
                    WarehouseMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryWarehouseMemberships", x => x.WarehouseMembershipId);
                });

            migrationBuilder.CreateTable(
                name: "InventoryWarehouses",
                schema: "inventory",
                columns: table => new
                {
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LocationReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    DefaultStoragePolicy = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManagerMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryWarehouses", x => x.WarehouseId);
                });

            migrationBuilder.CreateTable(
                name: "LotGenealogy",
                schema: "inventory",
                columns: table => new
                {
                    GenealogyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentLotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildLotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelationType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SourceMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChildMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LotGenealogy", x => x.GenealogyId);
                });

            migrationBuilder.CreateTable(
                name: "MaterialInventoryProfiles",
                schema: "inventory",
                columns: table => new
                {
                    ProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    PurchaseUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    IssueUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    MinStock = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    MaxStock = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    ReorderPoint = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    SafetyStock = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    LeadTimeDays = table.Column<int>(type: "int", nullable: true),
                    PreferredWarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreferredLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TempMinC = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    TempMaxC = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    HumidityMinPct = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    HumidityMaxPct = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    LightSensitive = table.Column<bool>(type: "bit", nullable: false),
                    MoistureProtected = table.Column<bool>(type: "bit", nullable: false),
                    ContainerRequirement = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SpecialHandling = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ManufacturerStorageInstructions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    StorageSourceDocument = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReturnPolicy = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReservationPolicy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    OpenedShelfLifeDays = table.Column<int>(type: "int", nullable: true),
                    RequiresOpenedExpiry = table.Column<bool>(type: "bit", nullable: false),
                    PolicyVersion = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialInventoryProfiles", x => x.ProfileId);
                });

            migrationBuilder.CreateTable(
                name: "MaterialReservationAllocations",
                schema: "inventory",
                columns: table => new
                {
                    AllocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LotNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AppliedPolicy = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    SelectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialReservationAllocations", x => x.AllocationId);
                });

            migrationBuilder.CreateTable(
                name: "MaterialReservationRequests",
                schema: "inventory",
                columns: table => new
                {
                    ReservationRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequiredQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    AllocatedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    ShortageQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    CaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TaskId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequiredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SelectionPolicy = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialReservationRequests", x => x.ReservationRequestId);
                });

            migrationBuilder.CreateTable(
                name: "StockAdjustments",
                schema: "inventory",
                columns: table => new
                {
                    AdjustmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    NewQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    QuantityDifference = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReasonCategory = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    EvidenceReference = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PostedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    MovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockAdjustments", x => x.AdjustmentId);
                });

            migrationBuilder.CreateTable(
                name: "StockQuarantines",
                schema: "inventory",
                columns: table => new
                {
                    QuarantineId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    BaseQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ReasonCategory = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    SourceEventType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SourceReference = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    QualityHoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReviewedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockQuarantines", x => x.QuarantineId);
                });

            migrationBuilder.CreateTable(
                name: "StockTransfers",
                schema: "inventory",
                columns: table => new
                {
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SourceWarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationWarehouseId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinationLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    ReceivedQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RequestedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DispatchedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DispatchedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReceivedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReceivedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DiscrepancyNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OpKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DispatchMovementId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransfers", x => x.TransferId);
                });

            migrationBuilder.CreateTable(
                name: "StorageDeviations",
                schema: "inventory",
                columns: table => new
                {
                    DeviationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReadingId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MeasurementType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ObservedValue = table.Column<decimal>(type: "decimal(12,3)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AllowedMin = table.Column<decimal>(type: "decimal(12,3)", nullable: true),
                    AllowedMax = table.Column<decimal>(type: "decimal(12,3)", nullable: true),
                    DetectedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AffectedLotsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    EvaluatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EvaluatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolutionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageDeviations", x => x.DeviationId);
                });

            migrationBuilder.CreateTable(
                name: "StorageLocationProfiles",
                schema: "inventory",
                columns: table => new
                {
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AllowedCategoriesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TempMinC = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    TempMaxC = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    HumidityMinPct = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    HumidityMaxPct = table.Column<decimal>(type: "decimal(9,3)", nullable: true),
                    LightRestricted = table.Column<bool>(type: "bit", nullable: false),
                    MoistureProtected = table.Column<bool>(type: "bit", nullable: false),
                    CapacityQuantity = table.Column<decimal>(type: "decimal(19,4)", nullable: true),
                    CapacityUnit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UpdatedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageLocationProfiles", x => x.LocationId);
                });

            migrationBuilder.CreateTable(
                name: "StorageReadings",
                schema: "inventory",
                columns: table => new
                {
                    ReadingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrgId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MeasurementType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(12,3)", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecordedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RecordedByMembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    AlertState = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DeviationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageReadings", x => x.ReadingId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockLocation_Org_Warehouse",
                schema: "inventory",
                table: "StockLocations",
                columns: new[] { "OrgId", "WarehouseId" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLot_Org_ParentLot",
                schema: "inventory",
                table: "InventoryLots",
                columns: new[] { "OrgId", "ParentLotId" });

            migrationBuilder.CreateIndex(
                name: "IX_BatchRecallAction_Org_Recall_Time",
                schema: "inventory",
                table: "BatchRecallActions",
                columns: new[] { "OrgId", "RecallId", "PerformedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BatchRecall_Org_Lot",
                schema: "inventory",
                table: "BatchRecalls",
                columns: new[] { "OrgId", "LotId" });

            migrationBuilder.CreateIndex(
                name: "IX_BatchRecall_Org_Status_Time",
                schema: "inventory",
                table: "BatchRecalls",
                columns: new[] { "OrgId", "Status", "InitiatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_BatchRecall_Org_Reference",
                schema: "inventory",
                table: "BatchRecalls",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceiptLine_Org_Lot",
                schema: "inventory",
                table: "GoodsReceiptLines",
                columns: new[] { "OrgId", "LotId" });

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceiptLine_Org_Receipt_Number",
                schema: "inventory",
                table: "GoodsReceiptLines",
                columns: new[] { "OrgId", "ReceiptId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReceipt_Org_Status_Date",
                schema: "inventory",
                table: "GoodsReceipts",
                columns: new[] { "OrgId", "Status", "ReceiptDate" });

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceipt_Org_OpKey",
                schema: "inventory",
                table: "GoodsReceipts",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReceipt_Org_Reference",
                schema: "inventory",
                table: "GoodsReceipts",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_InventoryItemVariant_Org_Item_Code",
                schema: "inventory",
                table: "InventoryItemVariants",
                columns: new[] { "OrgId", "ItemId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_InventoryUnitDefinition_Org_Code",
                schema: "inventory",
                table: "InventoryUnitDefinitions",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryWarehouseMembership_Org_Member",
                schema: "inventory",
                table: "InventoryWarehouseMemberships",
                columns: new[] { "OrgId", "MembershipId" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryWarehouseMembership_Org_Wh_Member",
                schema: "inventory",
                table: "InventoryWarehouseMemberships",
                columns: new[] { "OrgId", "WarehouseId", "MembershipId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryWarehouse_Org_Status",
                schema: "inventory",
                table: "InventoryWarehouses",
                columns: new[] { "OrgId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_InventoryWarehouse_Org_Code",
                schema: "inventory",
                table: "InventoryWarehouses",
                columns: new[] { "OrgId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LotGenealogy_Org_Child",
                schema: "inventory",
                table: "LotGenealogy",
                columns: new[] { "OrgId", "ChildLotId" });

            migrationBuilder.CreateIndex(
                name: "IX_LotGenealogy_Org_Parent",
                schema: "inventory",
                table: "LotGenealogy",
                columns: new[] { "OrgId", "ParentLotId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialInventoryProfile_Org_Class",
                schema: "inventory",
                table: "MaterialInventoryProfiles",
                columns: new[] { "OrgId", "Classification" });

            migrationBuilder.CreateIndex(
                name: "UX_MaterialInventoryProfile_Org_Item",
                schema: "inventory",
                table: "MaterialInventoryProfiles",
                columns: new[] { "OrgId", "ItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaterialReservationAlloc_Org_Request",
                schema: "inventory",
                table: "MaterialReservationAllocations",
                columns: new[] { "OrgId", "ReservationRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialReservationAlloc_Org_Reservation",
                schema: "inventory",
                table: "MaterialReservationAllocations",
                columns: new[] { "OrgId", "ReservationId" });

            migrationBuilder.CreateIndex(
                name: "IX_MaterialReservation_Org_Item_Status",
                schema: "inventory",
                table: "MaterialReservationRequests",
                columns: new[] { "OrgId", "ItemId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_MaterialReservation_Org_OpKey",
                schema: "inventory",
                table: "MaterialReservationRequests",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_MaterialReservation_Org_Reference",
                schema: "inventory",
                table: "MaterialReservationRequests",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockAdjustment_Org_Status_Time",
                schema: "inventory",
                table: "StockAdjustments",
                columns: new[] { "OrgId", "Status", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_StockAdjustment_Org_Reference",
                schema: "inventory",
                table: "StockAdjustments",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockQuarantine_Org_Item_Status_Loc",
                schema: "inventory",
                table: "StockQuarantines",
                columns: new[] { "OrgId", "ItemId", "Status", "LocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockQuarantine_Org_Lot_Status",
                schema: "inventory",
                table: "StockQuarantines",
                columns: new[] { "OrgId", "LotId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfer_Org_Status_Time",
                schema: "inventory",
                table: "StockTransfers",
                columns: new[] { "OrgId", "Status", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_StockTransfer_Org_OpKey",
                schema: "inventory",
                table: "StockTransfers",
                columns: new[] { "OrgId", "OpKey" },
                unique: true,
                filter: "[OpKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_StockTransfer_Org_Reference",
                schema: "inventory",
                table: "StockTransfers",
                columns: new[] { "OrgId", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorageDeviation_Org_Loc_Status",
                schema: "inventory",
                table: "StorageDeviations",
                columns: new[] { "OrgId", "LocationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_StorageLocationProfile_Org_Loc",
                schema: "inventory",
                table: "StorageLocationProfiles",
                columns: new[] { "OrgId", "LocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_StorageReading_Org_Loc_Time",
                schema: "inventory",
                table: "StorageReadings",
                columns: new[] { "OrgId", "LocationId", "RecordedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BatchRecallActions",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "BatchRecalls",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "GoodsReceiptLines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "GoodsReceipts",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryItemVariants",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventorySettings",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryUnitDefinitions",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryWarehouseMemberships",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "InventoryWarehouses",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "LotGenealogy",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "MaterialInventoryProfiles",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "MaterialReservationAllocations",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "MaterialReservationRequests",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockAdjustments",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockQuarantines",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockTransfers",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StorageDeviations",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StorageLocationProfiles",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StorageReadings",
                schema: "inventory");

            migrationBuilder.DropIndex(
                name: "IX_StockLocation_Org_Warehouse",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropIndex(
                name: "IX_InventoryLot_Org_ParentLot",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "GoodsReceiptLineId",
                schema: "inventory",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "WarehouseId",
                schema: "inventory",
                table: "StockLocations");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "inventory",
                table: "InventoryUnitConversions");

            migrationBuilder.DropColumn(
                name: "OpenedAtUtc",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "OpenedByMembershipId",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "OpenedPolicyNote",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "ParentLotId",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "PostOpeningExpiryDays",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "SourceReceiptLineId",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "UsableUntilDate",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.DropColumn(
                name: "VariantId",
                schema: "inventory",
                table: "InventoryLots");

            migrationBuilder.AlterColumn<string>(
                name: "Type",
                schema: "inventory",
                table: "StockMovements",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(24)",
                oldMaxLength: 24);
        }
    }
}
