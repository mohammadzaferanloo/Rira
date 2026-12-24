namespace People.Application;

internal static class RequestValidation
{
    internal static void RequireId(long id)
    {
        if (id <= 0)
            throw new InvalidRequestException("id must be positive.");
    }
}

public sealed class InvalidRequestException(string message) : Exception(message);

public sealed class PersonNotFoundException() : Exception("Person not found.");

public sealed class DuplicateNationalCodeException(Exception cause)
    : Exception("national_code is already registered.", cause);

public sealed class ConcurrentChangeException(Exception cause)
    : Exception("Person changed during this operation. Reload and retry.", cause);

public sealed class StoreUnavailableException(Exception cause)
    : Exception("Database temporarily unavailable.", cause);
