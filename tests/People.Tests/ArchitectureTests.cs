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
        foreach (var reference in marker.Assembly.GetReferencedAssemblies())
        {
            var name = reference.Name;
            bool standardLibrary = name is "System" or "netstandard" || name!.StartsWith("System.");
            bool domain = marker == typeof(IPersonRepository) && name == "People.Domain";
            Assert.True(standardLibrary || domain, $"Unexpected dependency {marker.Assembly.GetName().Name} -> {name}");
        }
    }

    [Fact]
    public void Infrastructure_DoesNotReferenceApi()
    {
        foreach (var reference in typeof(PeopleDbContext).Assembly.GetReferencedAssemblies())
        {
            Assert.NotEqual("People.Api", reference.Name);
        }
    }
}
