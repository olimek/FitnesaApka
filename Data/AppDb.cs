using FitnesAppka.Models;
using Microsoft.EntityFrameworkCore;

namespace FitnesAppka.Data;

/// <summary>Baza SQLite lokalnie na telefonie (EF Core).</summary>
public class AppDb : DbContext
{
    readonly string _sciezka;

    public AppDb(string sciezka) => _sciezka = sciezka;

    public DbSet<Pomiar> Pomiary => Set<Pomiar>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlite($"Data Source={_sciezka}");
}
