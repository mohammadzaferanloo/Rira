using People.Domain;
using Xunit;

namespace People.Tests;

public sealed class DomainTests
{
    private static readonly DateOnly Today = new(2025, 1, 1);
    private static readonly DateOnly BirthDate = new(2000, 2, 29);

    [Fact]
    public void NationalCode_UsesNormalizedDigitsForEqualityAndPreservesLeadingZeros()
    {
        var expected = NationalCode.Parse("0012345678");
        var equivalent = NationalCode.Parse(" ۰۰١٢۳4۵۶٧8 ");

        Assert.Equal("0012345678", equivalent.Value);
        Assert.Equal(expected, equivalent);
        Assert.NotEqual(expected, NationalCode.Parse("0012345679"));
    }

    [Fact]
    public void NationalCode_CastsPreserveNormalizedDigitsAndLeadingZeros()
    {
        var code = (NationalCode)" ۰۰١٢۳4۵۶٧8 ";
        var storedValue = (string)code;

        Assert.Equal("0012345678", storedValue);
        Assert.Equal(code, (NationalCode)storedValue);
    }

    [Theory]
    [InlineData("")]
    [InlineData("123456789")]
    [InlineData("12345678900")]
    [InlineData("12345 6789")]
    [InlineData("123456789X")]
    public void NationalCode_RejectsInvalidInput(string value)
    {
        void ParseInvalidCode()
        {
            NationalCode.Parse(value);
        }

        var error = Assert.Throws<DomainValidationException>(ParseInvalidCode);
        Assert.Contains("national_code", error.Message);
    }

    [Fact]
    public void Create_TrimsNamesAndAcceptsBoundaryValues()
    {
        var longestName = new string('A', 100);
        var person = Person.Create($" {longestName} ", "  علی  ", "0123456789", Today, Today);

        Assert.Equal(longestName, person.FirstName);
        Assert.Equal("علی", person.LastName);
        Assert.Equal(Today, person.BirthDate);
    }

    [Theory]
    [InlineData("  ", "Doe", "first_name")]
    [InlineData("S\0am", "Doe", "first_name")]
    [InlineData("Sam", "D\noe", "last_name")]
    [InlineData("Sam", "", "last_name")]
    public void Create_IdentifiesInvalidNameField(string first, string last, string field)
    {
        void CreateWithInvalidName()
        {
            Person.Create(first, last, "0123456789", BirthDate, Today);
        }

        var error = Assert.Throws<DomainValidationException>(CreateWithInvalidName);
        Assert.Contains(field, error.Message);
    }

    [Fact]
    public void Create_RejectsFutureBirthDate()
    {
        void CreateWithFutureBirthDate()
        {
            Person.Create("Sam", "Doe", "0123456789", Today.AddDays(1), Today);
        }

        var error = Assert.Throws<DomainValidationException>(CreateWithFutureBirthDate);
        Assert.Contains("birth_date", error.Message);
    }

    [Fact]
    public void InvalidUpdate_LeavesEveryFieldUnchanged()
    {
        var person = Person.Create("Sara", "Ahmadi", "0123456789", BirthDate, Today);

        void UpdateWithInvalidCode()
        {
            person.Update("New", "Name", "123456789X", Today, Today);
        }

        var error = Assert.Throws<DomainValidationException>(UpdateWithInvalidCode);
        Assert.DoesNotContain("123456789X", error.Message);
        Assert.Equal("Sara", person.FirstName);
        Assert.Equal("Ahmadi", person.LastName);
        Assert.Equal("0123456789", person.NationalCode.Value);
        Assert.Equal(BirthDate, person.BirthDate);
    }

    [Fact]
    public void Update_ReplacesAllEditableFieldsAndNormalizesThem()
    {
        var person = Person.Create("Sara", "Ahmadi", "0123456789", BirthDate, Today);
        person.Update("  Ali ", "  Karimi ", "٩٨٧٦٥٤٣٢١٠", Today, Today);

        Assert.Equal("Ali", person.FirstName);
        Assert.Equal("Karimi", person.LastName);
        Assert.Equal("9876543210", person.NationalCode.Value);
        Assert.Equal(Today, person.BirthDate);
    }
}
