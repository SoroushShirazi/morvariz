// G27 (fazes 261-270): procurement lifecycle (REQ-PUR).
// Suppliers + requests: procurement.request; approvals: procurement.approve;
// orders/lines/receipt-matching/close: procurement.order. Reads: procurement
// sub-perms fall back to inventory.read? No — procurement reads need
// procurement.request (requestors see their pipeline). Cross-org/unknown ids
// are blind 404s. Receipt MATCHING never posts stock: it links an already
// posted inventory receipt movement, so double-counting is impossible;
// over-receive races are serialized (serializable transaction).

using DentalLab.Application.Audit;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement;

public sealed class ProcurementService(
    ISupplierStore suppliers,
    IPurchaseRequestStore requests,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IPurchaseOrderReceiptStore receipts,
    IInventoryItemStore items,
    IStockMovementStore movements,
    DentalLab.Application.Inventory.Ports.IStockLocationStore locations,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    // ----- suppliers -----

    public async Task<Result<SupplierDetails>> CreateSupplierAsync(
        MembershipContext ctx, string name, string? contactName, string? email,
        string? phone, string? address, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierDetails>.Fail(writable.Error);
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<SupplierDetails>.Fail(Errors.Validation("Supplier name is required (2-200 characters)."));
        var contact = CheckContact(contactName, email, phone, address);
        if (contact is not null) return Result<SupplierDetails>.Fail(contact);
        if (await suppliers.NameExistsAsync(ctx.OrgId, name, null, ct))
            return Result<SupplierDetails>.Fail(Errors.Conflict($"Supplier '{name}' already exists."));
        var supplier = new Supplier
        {
            OrgId = ctx.OrgId, Name = name,
            ContactName = BlankToNull(contactName), Email = BlankToNull(email),
            Phone = BlankToNull(phone), Address = BlankToNull(address),
            IsActive = true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
        };
        await suppliers.AddAsync(supplier, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supplier.created",
            "supplier", supplier.SupplierId.ToString(), "success", detail: name, ct: ct);
        return Result<SupplierDetails>.Ok(ToSupplierDetails(supplier));
    }

    public async Task<Result<SupplierDetails>> UpdateSupplierAsync(
        MembershipContext ctx, Guid supplierId, string name, string? contactName, string? email,
        string? phone, string? address, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierDetails>.Fail(writable.Error);
        var supplier = await suppliers.GetAsync(supplierId, ct);
        if (supplier is null || supplier.OrgId != ctx.OrgId)
            return Result<SupplierDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 200)
            return Result<SupplierDetails>.Fail(Errors.Validation("Supplier name is required (2-200 characters)."));
        var contact = CheckContact(contactName, email, phone, address);
        if (contact is not null) return Result<SupplierDetails>.Fail(contact);
        if (await suppliers.NameExistsAsync(ctx.OrgId, name, supplierId, ct))
            return Result<SupplierDetails>.Fail(Errors.Conflict($"Supplier '{name}' already exists."));
        supplier.Name = name;
        supplier.ContactName = BlankToNull(contactName);
        supplier.Email = BlankToNull(email);
        supplier.Phone = BlankToNull(phone);
        supplier.Address = BlankToNull(address);
        supplier.UpdatedAtUtc = clock.UtcNow;
        await suppliers.UpdateAsync(supplier, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SupplierDetails>.Fail(Errors.Conflict("Supplier was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supplier.updated",
            "supplier", supplier.SupplierId.ToString(), "success", detail: name, ct: ct);
        return Result<SupplierDetails>.Ok(ToSupplierDetails(supplier));
    }

    public async Task<Result<SupplierDetails>> DeactivateSupplierAsync(
        MembershipContext ctx, Guid supplierId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SupplierDetails>.Fail(writable.Error);
        var supplier = await suppliers.GetAsync(supplierId, ct);
        if (supplier is null || supplier.OrgId != ctx.OrgId)
            return Result<SupplierDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        if (!supplier.IsActive) return Result<SupplierDetails>.Ok(ToSupplierDetails(supplier));
        // Open orders keep their history: deactivation is refused while live.
        var open = await orders.SearchAsync(ctx.OrgId, null, supplierId, 1, 200, ct);
        if (open.Items.Any(o => o.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Sent
            or PurchaseOrderStatus.PartiallyReceived))
            return Result<SupplierDetails>.Fail(Errors.Conflict(
                "Supplier has open purchase orders; close or cancel them first."));
        supplier.IsActive = false;
        supplier.UpdatedAtUtc = clock.UtcNow;
        await suppliers.UpdateAsync(supplier, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SupplierDetails>.Fail(Errors.Conflict("Supplier was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "supplier.deactivated",
            "supplier", supplier.SupplierId.ToString(), "success", detail: supplier.Name, ct: ct);
        return Result<SupplierDetails>.Ok(ToSupplierDetails(supplier));
    }

    public async Task<Result<SupplierDetailsPage>> SearchSuppliersAsync(
        MembershipContext ctx, string? query, bool includeInactive, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierDetailsPage>.Fail(Errors.Forbidden());
        var found = await suppliers.SearchAsync(ctx.OrgId,
            string.IsNullOrWhiteSpace(query) ? null : query.Trim(), includeInactive, page, pageSize, ct);
        return Result<SupplierDetailsPage>.Ok(new SupplierDetailsPage(
            found.Items.Select(ToSupplierDetails).ToList(), found.Total));
    }

    // ----- purchase requests -----

    public async Task<Result<PurchaseRequestDetails>> CreateRequestAsync(
        MembershipContext ctx, Guid itemId, decimal quantity, string? reason,
        Guid? branchId = null, Guid? locationId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseRequestDetails>.Fail(writable.Error);
        var item = await RequireActiveItemAsync(ctx.OrgId, itemId, ct);
        if (item is null) return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (quantity <= 0)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Requested quantity must be positive."));
        if (reason is not null && reason.Trim().Length > 1000)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Reason is at most 1000 characters."));
        var scopeDenied = BranchScope.RequireBranchAccess(ctx, branchId);
        if (scopeDenied is not null) return Result<PurchaseRequestDetails>.Fail(scopeDenied);
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Purchase requests cannot target an inactive branch."));
        }
        if (locationId.HasValue)
        {
            var location = await locations.GetAsync(locationId.Value, ct);
            if (location is null || location.OrgId != ctx.OrgId)
                return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("location", locationId.Value.ToString()));
            if (!location.IsActive)
                return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Purchase requests cannot target an inactive location."));
            var locScope = BranchScope.RequireBranchAccess(ctx, location.BranchId);
            if (locScope is not null) return Result<PurchaseRequestDetails>.Fail(locScope);
        }
        var request = new PurchaseRequest
        {
            OrgId = ctx.OrgId, ItemId = itemId, Quantity = quantity,
            Reason = BlankToNull(reason), Status = PurchaseRequestStatus.Draft,
            BranchId = branchId, LocationId = locationId,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
        };
        await requests.AddAsync(request, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-request.created",
            "purchase-request", request.RequestId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
    }

    public async Task<Result<PurchaseRequestDetails>> UpdateRequestAsync(
        MembershipContext ctx, Guid requestId, Guid itemId, decimal quantity, string? reason,
        Guid? branchId = null, Guid? locationId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseRequestDetails>.Fail(writable.Error);
        var request = await requests.GetAsync(requestId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("purchase-request", requestId.ToString()));
        // Editing is draft-only; submitted requests are a review artefact and must
        // go through reject/cancel instead of silent rewrites.
        if (request.Status != PurchaseRequestStatus.Draft)
            return Result<PurchaseRequestDetails>.Fail(Errors.Conflict(
                $"Purchase request is {request.Status}; only draft requests can be edited."));
        var existingScope = BranchScope.RequireBranchAccess(ctx, request.BranchId);
        if (existingScope is not null) return Result<PurchaseRequestDetails>.Fail(existingScope);
        var item = await RequireActiveItemAsync(ctx.OrgId, itemId, ct);
        if (item is null) return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (quantity <= 0)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Requested quantity must be positive."));
        if (reason is not null && reason.Trim().Length > 1000)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Reason is at most 1000 characters."));
        var targetScope = BranchScope.RequireBranchAccess(ctx, branchId);
        if (targetScope is not null) return Result<PurchaseRequestDetails>.Fail(targetScope);
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Purchase requests cannot target an inactive branch."));
        }
        if (locationId.HasValue)
        {
            var location = await locations.GetAsync(locationId.Value, ct);
            if (location is null || location.OrgId != ctx.OrgId)
                return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("location", locationId.Value.ToString()));
            if (!location.IsActive)
                return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Purchase requests cannot target an inactive location."));
            var locScope = BranchScope.RequireBranchAccess(ctx, location.BranchId);
            if (locScope is not null) return Result<PurchaseRequestDetails>.Fail(locScope);
        }
        request.ItemId = itemId;
        request.Quantity = quantity;
        request.Reason = BlankToNull(reason);
        request.BranchId = branchId;
        request.LocationId = locationId;
        request.UpdatedAtUtc = clock.UtcNow;
        await requests.UpdateAsync(request, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseRequestDetails>.Fail(Errors.Conflict("Request was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-request.updated",
            "purchase-request", request.RequestId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
    }

    public async Task<Result<PurchaseRequestDetails>> SubmitRequestAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct = default)
        => await RequestTransitionAsync(ctx, requestId, "procurement.request", "purchase-request.submitted",
            PurchaseRequestStatus.Draft, PurchaseRequestStatus.Submitted, null, ct);

    public async Task<Result<PurchaseRequestDetails>> ApproveRequestAsync(
        MembershipContext ctx, Guid requestId, string? note, CancellationToken ct = default)
    {
        if (note is not null && note.Trim().Length > 1000)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation("Review note is at most 1000 characters."));
        return await RequestTransitionAsync(ctx, requestId, "procurement.approve", "purchase-request.approved",
            PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Approved, note, ct);
    }

    public async Task<Result<PurchaseRequestDetails>> RejectRequestAsync(
        MembershipContext ctx, Guid requestId, string note, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(note) || note.Trim().Length is < 3 or > 1000)
            return Result<PurchaseRequestDetails>.Fail(Errors.Validation(
                "Rejection note is required (3-1000 characters)."));
        return await RequestTransitionAsync(ctx, requestId, "procurement.approve", "purchase-request.rejected",
            PurchaseRequestStatus.Submitted, PurchaseRequestStatus.Rejected, note, ct);
    }

    public async Task<Result<PurchaseRequestDetails>> CancelRequestAsync(
        MembershipContext ctx, Guid requestId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseRequestDetails>.Fail(writable.Error);
        var request = await requests.GetAsync(requestId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("purchase-request", requestId.ToString()));
        if (request.Status == PurchaseRequestStatus.Cancelled)
            return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
        if (request.Status is not (PurchaseRequestStatus.Draft or PurchaseRequestStatus.Submitted))
            return Result<PurchaseRequestDetails>.Fail(Errors.Conflict(
                $"Only draft or submitted requests can be cancelled (current: {request.Status})."));
        request.Status = PurchaseRequestStatus.Cancelled;
        request.UpdatedAtUtc = clock.UtcNow;
        await requests.UpdateAsync(request, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseRequestDetails>.Fail(Errors.Conflict("Request was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-request.cancelled",
            "purchase-request", request.RequestId.ToString(), "success", ct: ct);
        return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
    }

    public async Task<Result<PurchaseRequestDetailsPage>> SearchRequestsAsync(
        MembershipContext ctx, string? status, Guid? itemId, int page, int pageSize,
        CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseRequestDetailsPage>.Fail(Errors.Forbidden());
        var found = await requests.SearchAsync(ctx.OrgId, status, itemId, page, pageSize, ct);
        var details = new List<PurchaseRequestDetails>();
        foreach (var r in found.Items)
            details.Add(await ToRequestDetailsAsync(ctx.OrgId, r, ct));
        return Result<PurchaseRequestDetailsPage>.Ok(new PurchaseRequestDetailsPage(details, found.Total));
    }

    // ----- purchase orders -----

    public async Task<Result<PurchaseOrderDetails>> CreateOrderAsync(
        MembershipContext ctx, Guid supplierId, Guid? requestId, string? notes,
        CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderDetails>.Fail(writable.Error);
        var supplier = await suppliers.GetAsync(supplierId, ct);
        if (supplier is null || supplier.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        if (!supplier.IsActive)
            return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Retired suppliers cannot take new orders."));
        if (notes is not null && notes.Trim().Length > 1000)
            return Result<PurchaseOrderDetails>.Fail(Errors.Validation("Notes are at most 1000 characters."));

        PurchaseRequest? request = null;
        if (requestId.HasValue)
        {
            request = await requests.GetAsync(requestId.Value, ct);
            if (request is null || request.OrgId != ctx.OrgId)
                return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-request", requestId.Value.ToString()));
            if (request.Status != PurchaseRequestStatus.Approved)
                return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                    $"Only approved requests can order (current: {request.Status})."));
            if (await orders.FindByRequestAsync(ctx.OrgId, requestId.Value, ct) is not null)
                return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                    "This request already has a purchase order."));
        }

        var order = new PurchaseOrder
        {
            OrgId = ctx.OrgId,
            OrderNumber = await NextOrderNumberAsync(ctx.OrgId, ct),
            SupplierId = supplierId, RequestId = requestId,
            Status = PurchaseOrderStatus.Draft,
            Notes = BlankToNull(notes),
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow, UpdatedAtUtc = clock.UtcNow
        };
        await orders.AddAsync(order, ct);
        if (request is not null)
        {
            var item = await items.GetAsync(request.ItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId || !item.IsActive)
                return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                    "The requested item is no longer orderable."));
            await lines.AddAsync(new PurchaseOrderLine
            {
                OrgId = ctx.OrgId, OrderId = order.OrderId, ItemId = request.ItemId,
                QuantityOrdered = request.Quantity, QuantityReceived = 0,
                CreatedAtUtc = clock.UtcNow
            }, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            order.OrderNumber = await NextOrderNumberAsync(ctx.OrgId, ct, retry: true);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException)
            { return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Order number collided concurrently; retry.")); }
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-order.created",
            "purchase-order", order.OrderId.ToString(), "success", detail: order.OrderNumber, ct: ct);
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    public async Task<Result<PurchaseOrderLineDetails>> AddLineAsync(
        MembershipContext ctx, Guid orderId, Guid itemId, decimal quantity,
        decimal? unitPrice, string? currency, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderLineDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderLineDetails>.Fail(writable.Error);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderLineDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        if (order.Status != PurchaseOrderStatus.Draft)
            return Result<PurchaseOrderLineDetails>.Fail(Errors.Conflict(
                $"Lines can only change on draft orders (current: {order.Status})."));
        var item = await RequireActiveItemAsync(ctx.OrgId, itemId, ct);
        if (item is null) return Result<PurchaseOrderLineDetails>.Fail(Errors.NotFound("inventory-item", itemId.ToString()));
        if (quantity <= 0)
            return Result<PurchaseOrderLineDetails>.Fail(Errors.Validation("Ordered quantity must be positive."));
        if (unitPrice.HasValue && unitPrice.Value < 0)
            return Result<PurchaseOrderLineDetails>.Fail(Errors.Validation("Unit price cannot be negative."));
        currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
        if (unitPrice.HasValue != (currency is not null))
            return Result<PurchaseOrderLineDetails>.Fail(Errors.Validation(
                "Unit price and currency travel together (record both or neither)."));
        if (currency is not null && currency.Length != 3)
            return Result<PurchaseOrderLineDetails>.Fail(Errors.Validation("Currency must be a 3-letter code."));
        var line = new PurchaseOrderLine
        {
            OrgId = ctx.OrgId, OrderId = orderId, ItemId = itemId,
            QuantityOrdered = quantity, QuantityReceived = 0,
            UnitPrice = unitPrice, Currency = currency,
            CreatedAtUtc = clock.UtcNow
        };
        await lines.AddAsync(line, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-order.line-added",
            "purchase-order", order.OrderId.ToString(), "success",
            detail: $"{quantity:0.####} {item.Unit} {item.Sku}", ct: ct);
        return Result<PurchaseOrderLineDetails>.Ok(await ToLineDetailsAsync(ctx.OrgId, line, ct));
    }

    public async Task<Result<PurchaseOrderDetails>> SendOrderAsync(
        MembershipContext ctx, Guid orderId, CancellationToken ct = default)
        => await OrderTransitionAsync(ctx, orderId, "purchase-order.sent",
            PurchaseOrderStatus.Draft, PurchaseOrderStatus.Sent, null, ct);

    public async Task<Result<PurchaseOrderDetails>> CancelOrderAsync(
        MembershipContext ctx, Guid orderId, string? reason, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderDetails>.Fail(writable.Error);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        if (order.Status == PurchaseOrderStatus.Cancelled)
            return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
        if (order.Status == PurchaseOrderStatus.Draft)
        {
            if (reason is not null && reason.Trim().Length > 1000)
                return Result<PurchaseOrderDetails>.Fail(Errors.Validation("Cancel reason is at most 1000 characters."));
        }
        else if (order.Status == PurchaseOrderStatus.Sent)
        {
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length is < 3 or > 1000)
                return Result<PurchaseOrderDetails>.Fail(Errors.Validation(
                    "Cancelling a sent order needs a reason (3-1000 characters)."));
        }
        else
            return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                $"Only draft or sent orders can be cancelled (current: {order.Status})."));
        order.Status = PurchaseOrderStatus.Cancelled;
        order.CancelReason = BlankToNull(reason);
        order.UpdatedAtUtc = clock.UtcNow;
        await orders.UpdateAsync(order, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Order was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-order.cancelled",
            "purchase-order", order.OrderId.ToString(), "success", detail: order.OrderNumber, ct: ct);
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    public async Task<Result<PurchaseOrderDetails>> CloseOrderAsync(
        MembershipContext ctx, Guid orderId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderDetails>.Fail(writable.Error);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        if (order.Status == PurchaseOrderStatus.Closed)
            return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
        if (order.Status is not (PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived
            or PurchaseOrderStatus.Received))
            return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                $"Only sent or receiving orders can close (current: {order.Status})."));
        order.Status = PurchaseOrderStatus.Closed;
        order.UpdatedAtUtc = clock.UtcNow;
        await orders.UpdateAsync(order, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Order was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-order.closed",
            "purchase-order", order.OrderId.ToString(), "success", detail: order.OrderNumber, ct: ct);
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    /// <summary>
    /// Links an already-posted inventory receipt movement to a PO line (match only).
    /// No stock is posted here: over-receiving is rejected against remaining quantity,
    /// and the MovementId unique index makes double-matching impossible.
    /// </summary>
    public async Task<Result<PurchaseOrderDetails>> MatchReceiptAsync(
        MembershipContext ctx, Guid orderId, Guid lineId, Guid movementId, string? note,
        CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderDetails>.Fail(writable.Error);
        if (note is not null && note.Trim().Length > 500)
            return Result<PurchaseOrderDetails>.Fail(Errors.Validation("Match note is at most 500 characters."));

        await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        if (order.Status is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Cancelled
            or PurchaseOrderStatus.Closed or PurchaseOrderStatus.Received)
            return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                $"Receipts can only match sent or partially-received orders (current: {order.Status})."));
        var line = await lines.GetAsync(lineId, ct);
        if (line is null || line.OrgId != ctx.OrgId || line.OrderId != orderId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order-line", lineId.ToString()));
        var movement = await movements.GetAsync(movementId, ct);
        if (movement is null || movement.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("stock-movement", movementId.ToString()));
        if (movement.Type != StockMovementType.Receipt)
            return Result<PurchaseOrderDetails>.Fail(Errors.Validation(
                $"Only receipt movements can match a purchase order (got {movement.Type})."));
        if (movement.ItemId != line.ItemId)
            return Result<PurchaseOrderDetails>.Fail(Errors.Validation(
                "Receipt item does not match the order line item."));
        if (await receipts.FindByMovementAsync(ctx.OrgId, movementId, ct) is not null)
            return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
        var remaining = line.QuantityOrdered - line.QuantityReceived;
        if (movement.Quantity <= 0 || movement.Quantity > remaining)
            return Result<PurchaseOrderDetails>.Fail(Errors.Validation(
                $"Receipt quantity {movement.Quantity:0.####} exceeds the remaining {remaining:0.####}."));

        await receipts.AddAsync(new PurchaseOrderReceipt
        {
            OrgId = ctx.OrgId, LineId = lineId, MovementId = movementId,
            Quantity = movement.Quantity, Note = BlankToNull(note),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        line.QuantityReceived += movement.Quantity;
        await lines.UpdateAsync(line, ct);

        var orderLines = await lines.ListByOrderAsync(ctx.OrgId, orderId, ct);
        // The matched line's update is not flushed yet: evaluate with its new value.
        foreach (var l in orderLines.Where(l => l.LineId == line.LineId))
            l.QuantityReceived = line.QuantityReceived;
        var fullyReceived = orderLines.All(l => l.QuantityReceived >= l.QuantityOrdered);
        var anyReceived = orderLines.Any(l => l.QuantityReceived > 0);
        order.Status = fullyReceived ? PurchaseOrderStatus.Received
            : anyReceived ? PurchaseOrderStatus.PartiallyReceived : PurchaseOrderStatus.Sent;
        order.UpdatedAtUtc = clock.UtcNow;
        await orders.UpdateAsync(order, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Order was modified concurrently; reload and retry.")); }
        await tx.CommitAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "purchase-order.receipt-matched",
            "purchase-order", order.OrderId.ToString(), "success",
            detail: $"{movement.Quantity:0.####} matched to {order.OrderNumber}", ct: ct);
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    public async Task<Result<PurchaseOrderDetails>> GetOrderAsync(
        MembershipContext ctx, Guid orderId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    public async Task<Result<PurchaseOrderDetailsPage>> SearchOrdersAsync(
        MembershipContext ctx, string? status, Guid? supplierId, int page, int pageSize,
        CancellationToken ct = default, Guid? itemId = null)
    {
        if (!ctx.Has("procurement.request")) return Result<PurchaseOrderDetailsPage>.Fail(Errors.Forbidden());
        var found = await orders.SearchAsync(ctx.OrgId, status, supplierId, page, pageSize, ct, itemId);
        var details = new List<PurchaseOrderDetails>();
        foreach (var o in found.Items)
            details.Add(await ToOrderDetailsAsync(ctx.OrgId, o, ct));
        return Result<PurchaseOrderDetailsPage>.Ok(new PurchaseOrderDetailsPage(details, found.Total));
    }

    private async Task<Result<PurchaseRequestDetails>> RequestTransitionAsync(
        MembershipContext ctx, Guid requestId, string permission, string auditAction,
        PurchaseRequestStatus from, PurchaseRequestStatus to, string? note, CancellationToken ct)
    {
        if (!ctx.Has(permission)) return Result<PurchaseRequestDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseRequestDetails>.Fail(writable.Error);
        var request = await requests.GetAsync(requestId, ct);
        if (request is null || request.OrgId != ctx.OrgId)
            return Result<PurchaseRequestDetails>.Fail(Errors.NotFound("purchase-request", requestId.ToString()));
        if (request.Status == to)
            return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
        if (request.Status != from)
            return Result<PurchaseRequestDetails>.Fail(Errors.Conflict(
                $"Request is {request.Status}; this action needs {from}."));
        request.Status = to;
        request.ReviewedByMembershipId = ctx.MembershipId;
        request.ReviewNote = BlankToNull(note);
        request.UpdatedAtUtc = clock.UtcNow;
        await requests.UpdateAsync(request, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseRequestDetails>.Fail(Errors.Conflict("Request was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "purchase-request", request.RequestId.ToString(), "success", ct: ct);
        return Result<PurchaseRequestDetails>.Ok(await ToRequestDetailsAsync(ctx.OrgId, request, ct));
    }

    private async Task<Result<PurchaseOrderDetails>> OrderTransitionAsync(
        MembershipContext ctx, Guid orderId, string auditAction,
        PurchaseOrderStatus from, PurchaseOrderStatus to, string? note, CancellationToken ct)
    {
        if (!ctx.Has("procurement.order")) return Result<PurchaseOrderDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<PurchaseOrderDetails>.Fail(writable.Error);
        var order = await orders.GetAsync(orderId, ct);
        if (order is null || order.OrgId != ctx.OrgId)
            return Result<PurchaseOrderDetails>.Fail(Errors.NotFound("purchase-order", orderId.ToString()));
        if (order.Status == to)
            return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
        if (order.Status != from)
            return Result<PurchaseOrderDetails>.Fail(Errors.Conflict(
                $"Order is {order.Status}; this action needs {from}."));
        if (to == PurchaseOrderStatus.Sent)
        {
            var orderLines = await lines.ListByOrderAsync(ctx.OrgId, orderId, ct);
            if (orderLines.Count == 0)
                return Result<PurchaseOrderDetails>.Fail(Errors.Validation(
                    "Orders without lines cannot be sent."));
        }
        order.Status = to;
        order.UpdatedAtUtc = clock.UtcNow;
        await orders.UpdateAsync(order, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<PurchaseOrderDetails>.Fail(Errors.Conflict("Order was modified concurrently; reload and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), auditAction,
            "purchase-order", order.OrderId.ToString(), "success", detail: order.OrderNumber, ct: ct);
        return Result<PurchaseOrderDetails>.Ok(await ToOrderDetailsAsync(ctx.OrgId, order, ct));
    }

    private static SupplierDetails ToSupplierDetails(Supplier s) => new(
        s.SupplierId, s.Name, s.ContactName, s.Email, s.Phone, s.Address, s.IsActive, s.CreatedAtUtc,
        s.Code, s.Category, s.ApprovalStatus);

    private async Task<PurchaseRequestDetails> ToRequestDetailsAsync(Guid orgId, PurchaseRequest r, CancellationToken ct)
    {
        var item = await items.GetAsync(r.ItemId, ct);
        return new PurchaseRequestDetails(r.RequestId, r.ItemId, item?.Sku ?? "?",
            item?.Name ?? "?", r.Quantity, r.Reason, r.Status.ToString(), r.ReviewNote, r.CreatedAtUtc,
            r.BranchId, r.LocationId);
    }

    private async Task<PurchaseOrderLineDetails> ToLineDetailsAsync(Guid orgId, PurchaseOrderLine l, CancellationToken ct)
    {
        var item = await items.GetAsync(l.ItemId, ct);
        return new PurchaseOrderLineDetails(l.LineId, l.ItemId, item?.Sku ?? "?",
            item?.Name ?? "?", l.QuantityOrdered, l.QuantityReceived, l.UnitPrice, l.Currency);
    }

    private async Task<PurchaseOrderDetails> ToOrderDetailsAsync(Guid orgId, PurchaseOrder o, CancellationToken ct)
    {
        var supplier = await suppliers.GetAsync(o.SupplierId, ct);
        var orderLines = await lines.ListByOrderAsync(orgId, o.OrderId, ct);
        var details = new List<PurchaseOrderLineDetails>();
        foreach (var l in orderLines)
            details.Add(await ToLineDetailsAsync(orgId, l, ct));
        return new PurchaseOrderDetails(o.OrderId, o.OrderNumber, o.SupplierId,
            supplier?.Name ?? "?", o.RequestId, o.Status.ToString(), o.Notes, o.CancelReason,
            details, o.CreatedAtUtc);
    }

    private async Task<string> NextOrderNumberAsync(Guid orgId, CancellationToken ct, bool retry = false)
    {
        var prefix = $"PO-{clock.UtcNow:yyyy}-";
        var seq = await orders.CountForNumberPrefixAsync(orgId, prefix, ct) + (retry ? 2 : 1);
        var candidate = $"{prefix}{seq:D4}";
        return await orders.NumberExistsAsync(orgId, candidate, ct)
            ? $"{prefix}{seq + 1:D4}"
            : candidate;
    }

    private async Task<DentalLab.Domain.Inventory.InventoryItem?> RequireActiveItemAsync(
        Guid orgId, Guid itemId, CancellationToken ct)
    {
        var item = await items.GetAsync(itemId, ct);
        return item is null || item.OrgId != orgId || !item.IsActive ? null : item;
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static Error? CheckContact(string? contactName, string? email, string? phone, string? address)
    {
        if (contactName is not null && contactName.Trim().Length > 200)
            return Errors.Validation("Contact name is at most 200 characters.");
        if (email is not null && (email.Trim().Length > 200 || !email.Contains('@')))
            return Errors.Validation("Contact email must look like name@domain (max 200 characters).");
        if (phone is not null && phone.Trim().Length > 50)
            return Errors.Validation("Phone is at most 50 characters.");
        if (address is not null && address.Trim().Length > 500)
            return Errors.Validation("Address is at most 500 characters.");
        return null;
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
