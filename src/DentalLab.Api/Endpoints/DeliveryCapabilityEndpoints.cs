// Delivery capability discovery. The installed production profile may have no
// email transport at all; the UI must learn that once instead of offering an
// "invite" or "email code" action that can only answer 503. Reads the existing
// IDeliveryGate and caches the immutable answer (configuration changes require
// a restart), so this endpoint never touches provider I/O or exposes config.

using DentalLab.Application.Delivery;

namespace DentalLab.Api.Endpoints;

/// <summary>Process-wide cache of the capability snapshot. Registered as a
/// singleton: one config read per process, not one per page render.</summary>
public sealed class DeliveryCapabilityCache(IDeliveryGate gate)
{
    private readonly object sync = new();
    private DeliveryCapabilitiesView? cached;

    public DeliveryCapabilitiesView Read()
    {
        var snapshot = Volatile.Read(ref cached);
        if (snapshot is not null) return snapshot;
        lock (sync)
        {
            return cached ??= DeliveryCapabilityPolicy.Read(gate);
        }
    }
}

public static class DeliveryCapabilityEndpoints
{
    public static IEndpointRouteBuilder MapDeliveryCapabilities(this IEndpointRouteBuilder app)
    {
        // Anonymous on purpose: the sign-in screen needs the same answer before
        // a session exists. The payload is two booleans/strings and no config.
        app.MapGet("/api/v1/delivery/capabilities", (DeliveryCapabilityCache cache, HttpContext http) =>
            {
                http.Response.Headers.CacheControl = "private, max-age=60";
                return Results.Ok(cache.Read());
            })
            .WithName("GetDeliveryCapabilities")
            .WithTags("Delivery")
            .AllowAnonymous();

        return app;
    }
}
