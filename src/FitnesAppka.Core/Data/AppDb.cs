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
    public DbSet<Notatka> Notatki => Set<Notatka>();
    public DbSet<DzienDiety> Dieta => Set<DzienDiety>();
    public DbSet<Aktywnosc> Aktywnosci => Set<Aktywnosc>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite($"Data Source={Sciezka}");

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Pomiar>().HasIndex(p => p.Czas);
        // Zwykłe zapytania widzą tylko przyjęte ważenia. Pozostałe: IgnoreQueryFilters().
        model.Entity<Pomiar>().HasQueryFilter(p => p.Stan == StanPomiaru.Przyjety);
        model.Entity<Notatka>().HasIndex(n => n.Dzien);
        model.Entity<Aktywnosc>().HasIndex(a => a.Dzien).IsUnique();
        model.Entity<DzienDiety>().HasIndex(d => d.Dzien).IsUnique();
    }
}

/// <summary>Używane tylko przez narzędzie "dotnet ef" przy tworzeniu migracji.</summary>
public class AppDbFactory : IDesignTimeDbContextFactory<AppDb>
{
    public AppDb CreateDbContext(string[] args) => new("design.db3");
}
