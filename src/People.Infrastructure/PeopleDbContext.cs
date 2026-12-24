using Microsoft.EntityFrameworkCore;
using People.Domain;

namespace People.Infrastructure;

public sealed class PeopleDbContext(DbContextOptions<PeopleDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var person = modelBuilder.Entity<Person>();
        person.ToTable("People", "dbo");
        person.HasKey(p => p.Id);
        person.Property(p => p.Id).UseIdentityColumn();
        person.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
        person.Property(p => p.LastName).HasMaxLength(100).IsRequired();
        person.Property(p => p.NationalCode)
            .HasConversion(code => code.Value, value => NationalCode.Parse(value))
            .HasColumnType("char(10)")
            .IsRequired();
        person.HasIndex(p => p.NationalCode).IsUnique();
        person.Property(p => p.BirthDate).HasColumnType("date");
        person.Property<byte[]>("RowVersion").IsRequired().IsRowVersion();
    }
}
