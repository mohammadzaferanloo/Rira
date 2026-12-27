using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using People.Domain;

namespace People.Infrastructure;

public sealed class PeopleDbContext(DbContextOptions<PeopleDbContext> options) : DbContext(options)
{
    public DbSet<Person> People
    {
        get
        {
            return Set<Person>();
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var person = modelBuilder.Entity<Person>();
        person.ToTable("People", "dbo");
        person.HasKey(nameof(Person.Id));
        person.Property<long>(nameof(Person.Id)).UseIdentityColumn();
        person.Property<string>(nameof(Person.FirstName)).HasMaxLength(100).IsRequired();
        person.Property<string>(nameof(Person.LastName)).HasMaxLength(100).IsRequired();
        person.Property<NationalCode>(nameof(Person.NationalCode))
            .HasConversion<CastingConverter<NationalCode, string>>()
            .HasColumnType("char(10)")
            .IsRequired();
        person.HasIndex(nameof(Person.NationalCode)).IsUnique();
        person.Property<DateOnly>(nameof(Person.BirthDate)).HasColumnType("date");
        person.Property<byte[]>("RowVersion").IsRequired().IsRowVersion();
        person.SplitToTable("PersonNationalCodes", "dbo", ConfigureNationalCodes);
    }

    private static void ConfigureNationalCodes(SplitTableBuilder<Person> table)
    {
        table.Property(nameof(Person.Id)).HasColumnName("PersonId");
        table.Property(nameof(Person.NationalCode));
    }
}
