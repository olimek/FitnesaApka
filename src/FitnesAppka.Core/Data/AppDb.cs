using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FitnesAppka.Data;

/// <summary>Baza SQLite lokalnie na telefonie. Zmiany schematu tylko przez migracje.</summary>
public class AppDb : DbContext
{
    public string Sciezka { get; }

    public AppDb(string sciezka) => Sciezka = sciezka;

    public DbSet<Pomiar> Pomiary => Set<Pomiar>();
    public DbSet<Obwod> Obwody => Set<Obwod>();
    public DbSet<Zdjecie> Zdjecia => Set<Zdjecie>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite($"Data Source={Sciezka}");

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Pomiar>().HasIndex(p => p.Czas);
    }
}

/// <summary>Używane tylko przez narzędzie "dotnet ef" przy tworzeniu migracji.</summary>
public class AppDbFactory : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args) => new("design.db3");
}
