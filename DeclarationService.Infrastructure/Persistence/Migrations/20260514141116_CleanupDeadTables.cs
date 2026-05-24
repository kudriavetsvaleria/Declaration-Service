using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CleanupDeadTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Users_Countries",
                table: "Users");

            migrationBuilder.DropTable(
                name: "TaxCalculations");

            migrationBuilder.DropTable(
                name: "TaxRates");

            migrationBuilder.DropTable(
                name: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_Users_CountryCode",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "DateOfBirth",
                table: "Users");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Users",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "",
                comment: "Код страны проживания");

            migrationBuilder.AddColumn<DateTime>(
                name: "DateOfBirth",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true,
                comment: "Дата рождения");

            migrationBuilder.CreateTable(
                name: "Countries",
                columns: table => new
                {
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, comment: "Код страны (ISO 3166-1 alpha-2)"),
                    CountryName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Название страны"),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Валюта (например, PLN, EUR, USD)"),
                    IncomeTaxRates = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true, comment: "Базовая ставка налога"),
                    TaxSystemType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, comment: "Тип налогообложения")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Countries", x => x.CountryId);
                    table.UniqueConstraint("AK_Countries_CountryCode", x => x.CountryCode);
                });

            migrationBuilder.CreateTable(
                name: "TaxCalculations",
                columns: table => new
                {
                    CalculationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID пользователя"),
                    CalculationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()", comment: "Дата расчёта"),
                    CalculationSnapshot = table.Column<string>(type: "jsonb", nullable: true, comment: "Full JSON snapshot of the backend tax calculation result"),
                    EffectiveRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Ставка налога"),
                    Income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Доход"),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Сумма налога"),
                    TaxYear = table.Column<int>(type: "integer", nullable: false, comment: "Налоговый год")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxCalculations", x => x.CalculationId);
                    table.ForeignKey(
                        name: "FK_TaxCalculations_Countries",
                        column: x => x.CountryId,
                        principalTable: "Countries",
                        principalColumn: "CountryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCalculations_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxRates",
                columns: table => new
                {
                    TaxRateId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны"),
                    Rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Ставка налога"),
                    TaxBracket = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Налоговый диапазон (например, до 30,000 EUR, выше 30,000 EUR)"),
                    TaxYear = table.Column<int>(type: "integer", nullable: false, comment: "Год налоговой ставки")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxRates", x => x.TaxRateId);
                    table.ForeignKey(
                        name: "FK_TaxRates_Countries",
                        column: x => x.CountryId,
                        principalTable: "Countries",
                        principalColumn: "CountryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_CountryCode",
                table: "Users",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_Countries_CountryCode",
                table: "Countries",
                column: "CountryCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_CalculationDate",
                table: "TaxCalculations",
                column: "CalculationDate");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_CountryId",
                table: "TaxCalculations",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_TaxYear",
                table: "TaxCalculations",
                column: "TaxYear");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_UserId",
                table: "TaxCalculations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_CountryId",
                table: "TaxRates",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_CountryId_TaxYear",
                table: "TaxRates",
                columns: new[] { "CountryId", "TaxYear" });

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Countries",
                table: "Users",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "CountryCode",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
