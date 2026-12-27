namespace People.Domain;

public sealed record NationalCode
{
    public string Value { get; }

    private NationalCode(string value)
    {
        Value = value;
    }

    public static explicit operator string(NationalCode code)
    {
        return code.Value;
    }

    public static explicit operator NationalCode(string value)
    {
        return Parse(value);
    }

    public static NationalCode Parse(string value)
    {
        const string message = "national_code must contain 10 digits.";
        var code = value?.Trim();
        if (code is not { Length: 10 })
            throw new DomainValidationException(message);

        var digits = code.ToCharArray();
        for (var i = 0; i < digits.Length; i++)
        {
            char digit = digits[i];
            if (digit >= '۰' && digit <= '۹')
            {
                digits[i] = (char)('0' + digit - '۰');
            }
            else if (digit >= '٠' && digit <= '٩')
            {
                digits[i] = (char)('0' + digit - '٠');
            }
            else if (!char.IsAsciiDigit(digit))
            {
                throw new DomainValidationException(message);
            }
        }

        return new NationalCode(new string(digits));
    }
}
