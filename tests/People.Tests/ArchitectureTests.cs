using People.Application;
using People.Domain;
using People.Infrastructure;
using Xunit;

namespace People.Tests;

public sealed class ArchitectureTests
{
    [Theory]
    [InlineData(typeof(Person))]
    [InlineData(typeof(IPersonRepository))]
    public void CoreLayers_DoNotReferenceTransportOrStorage(Type marker)
    {
        var references = marker.Assembly.GetReferencedAssemblies().Select(a => a.Name);
        foreach (var name in references)
        {
            bool standardLibrary = name is "System" or "netstandard" || name!.StartsWith("System.");
            bool domain = marker == typeof(IPersonRepository) && name == "People.Domain";
            Assert.True(standardLibrary || domain, $"Unexpected dependency {marker.Assembly.GetName().Name} -> {name}");
        }
    }

    [Fact]
    public void Infrastructure_DoesNotReferenceApi()
    {
        Assert.DoesNotContain(typeof(PeopleDbContext).Assembly.GetReferencedAssemblies(), a => a.Name == "People.Api");
    }
}
