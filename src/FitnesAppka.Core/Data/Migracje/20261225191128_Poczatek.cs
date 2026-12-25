using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnesAppka.Data.Migracje
{
    /// <inheritdoc />
    public partial class Poczatek : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Obwody",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Czas = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Talia = table.Column<double>(type: "REAL", nullable: true),
                    Klatka = table.Column<double>(type: "REAL", nullable: true),
                    Biodra = table.Column<double>(type: "REAL", nullable: true),
                    Ramie = table.Column<double>(type: "REAL", nullable: true),
                    Udo = table.Column<double>(type: "REAL", nullable: true),
                    Lydka = table.Column<double>(type: "REAL", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Obwody", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Pomiary",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Czas = table.Column<DateTime>(type: "TEXT", nullable: false),
                    MasaKg = table.Column<double>(type: "REAL", nullable: false),
                    TluszczProc = table.Column<double>(type: "REAL", nullable: true),
                    Bmi = table.Column<double>(type: "REAL", nullable: true),
                    Dodatkowe = table.Column<string>(type: "TEXT", nullable: true),
                    Zrodlo = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pomiary", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Zdjecia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Czas = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Ujecie = table.Column<int>(type: "INTEGER", nullable: false),
                    Plik = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zdjecia", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pomiary_Czas",
                table: "Pomiary",
                column: "Czas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Obwody");

            migrationBuilder.DropTable(
                name: "Pomiary");

            migrationBuilder.DropTable(
                name: "Zdjecia");
        }
    }
}
