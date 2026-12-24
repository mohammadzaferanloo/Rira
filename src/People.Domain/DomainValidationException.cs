namespace People.Domain;

public sealed class DomainValidationException(string message) : Exception(message)
{
}
