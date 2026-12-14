// M04: maps Infrastructure persistence races to a persistence-agnostic signal so Application
// never references EF. Thrown by IUnitOfWork implementations on optimistic-concurrency loss.

namespace DentalLab.Domain.Common;

public class ConcurrencyConflictException(string message) : Exception(message);
