using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnesAppka.Data.Migracje
{
    /// <inheritdoc />
    public partial class Wersja13 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Szyja",
                table: "Obwody",
                type: "REAL",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Aktywnosci",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Dzien = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Kroki = table.Column<int>(type: "INTEGER", nullable: true),
                    SenMin = table.Column<int>(type: "INTEGER", nullable: true),
                    TreningMin = table.Column<int>(type: "INTEGER", nullable: true),
                    Treningi = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aktywnosci", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notatki",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Dzien = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Powod = table.Column<int>(type: "INTEGER", nullable: false),
                    Tekst = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notatki", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Aktywnosci_Dzien",
                table: "Aktywnosci",
                column: "Dzien",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notatki_Dzien",
                table: "Notatki",
                column: "Dzien");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Aktywnosci");

            migrationBuilder.DropTable(
                name: "Notatki");

            migrationBuilder.DropColumn(
                name: "Szyja",
                table: "Obwody");
        }
    }
}
