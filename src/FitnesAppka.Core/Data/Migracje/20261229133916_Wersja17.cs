using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitnesAppka.Data.Migracje
{
    /// <inheritdoc />
    public partial class Wersja17 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Dieta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Dzien = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Kcal = table.Column<double>(type: "REAL", nullable: true),
                    Bialko = table.Column<double>(type: "REAL", nullable: true),
                    Tluszcz = table.Column<double>(type: "REAL", nullable: true),
                    Weglowodany = table.Column<double>(type: "REAL", nullable: true),
                    Blonnik = table.Column<double>(type: "REAL", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dieta", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dieta_Dzien",
                table: "Dieta",
                column: "Dzien",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Dieta");
        }
    }
}
