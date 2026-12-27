using People.Domain;
using Xunit;

namespace People.Tests;

public sealed class DomainTests
{
    private static readonly DateOnly Today = new(2025, 1, 1);
    private static readonly DateOnly BirthDate = new(2000, 2, 29);

    [Fact]
    public void Create_TrimsNamesAndAcceptsBoundaryValues()
    {
        var longestName = new string('A', 100);
        var person = Person.Create($" {longestName} ", "  علی  ", Today, Today);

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
            Person.Create(first, last, BirthDate, Today);
        }

        var error = Assert.Throws<DomainValidationException>(CreateWithInvalidName);
        Assert.Contains(field, error.Message);
    }

    [Fact]
    public void Create_RejectsFutureBirthDate()
    {
        void CreateWithFutureBirthDate()
        {
            Person.Create("Sam", "Doe", Today.AddDays(1), Today);
        }

        var error = Assert.Throws<DomainValidationException>(CreateWithFutureBirthDate);
        Assert.Contains("birth_date", error.Message);
    }

    [Fact]
    public void InvalidUpdate_LeavesEveryFieldUnchanged()
    {
        var person = Person.Create("Sara", "Ahmadi", BirthDate, Today);

        void UpdateWithFutureBirthDate()
        {
            person.Update("New", "Name", Today.AddDays(1), Today);
        }

        var error = Assert.Throws<DomainValidationException>(UpdateWithFutureBirthDate);
        Assert.Contains("birth_date", error.Message);
        Assert.Equal("Sara", person.FirstName);
        Assert.Equal("Ahmadi", person.LastName);
        Assert.Equal(BirthDate, person.BirthDate);
    }

    [Fact]
    public void Update_TrimsNamesAndReplacesBirthDate()
    {
        var person = Person.Create("Sara", "Ahmadi", BirthDate, Today);
        person.Update("  Ali ", "  Karimi ", Today, Today);

        Assert.Equal("Ali", person.FirstName);
        Assert.Equal("Karimi", person.LastName);
        Assert.Equal(Today, person.BirthDate);
    }
}
