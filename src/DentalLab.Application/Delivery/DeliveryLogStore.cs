// Delivery log store port (Application-owned). The log is the terminal
// record of every delivery: recipient HASH (never the address), outcome,
// timestamps. It backs SMS/email throttling and the status API.

using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery;

public enum DeliveryOutcome
{
    Sent = 0,
    Expired = 1
}
