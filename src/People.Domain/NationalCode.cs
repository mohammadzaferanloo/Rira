namespace People.Domain;

public sealed record NationalCode
{
    public string Value { get; }

    private NationalCode(string value) => Value = value;

    public static NationalCode Parse(string value)
    {
        const string message = "national_code must contain 10 digits.";
        var code = value?.Trim();
        if (code is not { Length: 10 })
            throw new DomainValidationException(message);

        var digits = code.ToCharArray();
        for (var i = 0; i < digits.Length; i++)
        {
            digits[i] = digits[i] switch
            {
                >= '0' and <= '9' => digits[i],
                >= '۰' and <= '۹' => (char)('0' + digits[i] - '۰'),
                >= '٠' and <= '٩' => (char)('0' + digits[i] - '٠'),
                _ => throw new DomainValidationException(message)
            };
        }

        return new NationalCode(new string(digits));
    }
}
