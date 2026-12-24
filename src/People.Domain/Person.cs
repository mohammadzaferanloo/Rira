namespace People.Domain;

public sealed class Person
{
    public long Id { get; private set; }
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public NationalCode NationalCode { get; private set; } = null!;
    public DateOnly BirthDate { get; private set; }

    private Person() { }

    public static Person Create(string firstName, string lastName, string nationalCode, DateOnly birthDate, DateOnly today)
    {
        var person = new Person();
        person.Update(firstName, lastName, nationalCode, birthDate, today);
        return person;
    }

    public void Update(string firstName, string lastName, string nationalCode, DateOnly birthDate, DateOnly today)
    {
        var first = ValidateName(firstName, "first_name");
        var last = ValidateName(lastName, "last_name");
        if (birthDate > today)
            throw new DomainValidationException("birth_date cannot be in the future.");

        var code = NationalCode.Parse(nationalCode);

        FirstName = first;
        LastName = last;
        NationalCode = code;
        BirthDate = birthDate;
    }

    private static string ValidateName(string value, string field)
    {
        var name = value?.Trim();
        if (name is null || name.Length is < 1 or > 100 || name.Any(char.IsControl))
            throw new DomainValidationException($"{field} must contain 1 to 100 characters without control characters.");
        return name;
    }
}
