using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DropTaxDeclarations_CleanupSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TaxCalculations_TaxDeclarations",
                table: "TaxCalculations");

            migrationBuilder.DropTable(
                name: "TaxDeclarations");

            migrationBuilder.DropIndex(
                name: "IX_TaxCalculations_DeclarationId",
                table: "TaxCalculations");

            migrationBuilder.DropColumn(
                name: "DeclarationId",
                table: "TaxCalculations");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DeclarationId",
                table: "TaxCalculations",
                type: "uuid",
                nullable: true,
                comment: "ID декларации (опционально)");

            migrationBuilder.CreateTable(
                name: "TaxDeclarations",
                columns: table => new
                {
                    DeclarationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны, для которой подана декларация"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID пользователя-владельца декларации"),
                    EffectiveRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Эффективная ставка налога"),
                    Income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Годовой доход"),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "Не подана", comment: "Статус декларации (Подана/Не подана)"),
                    SubmissionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()", comment: "Дата подачи декларации"),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Сумма налога")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxDeclarations", x => x.DeclarationId);
                    table.ForeignKey(
                        name: "FK_TaxDeclarations_Countries",
                        column: x => x.CountryId,
                        principalTable: "Countries",
                        principalColumn: "CountryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxDeclarations_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_DeclarationId",
                table: "TaxCalculations",
                column: "DeclarationId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxDeclarations_CountryId",
                table: "TaxDeclarations",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxDeclarations_Status",
                table: "TaxDeclarations",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TaxDeclarations_SubmissionDate",
                table: "TaxDeclarations",
                column: "SubmissionDate");

            migrationBuilder.CreateIndex(
                name: "IX_TaxDeclarations_UserId",
                table: "TaxDeclarations",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_TaxCalculations_TaxDeclarations",
                table: "TaxCalculations",
                column: "DeclarationId",
                principalTable: "TaxDeclarations",
                principalColumn: "DeclarationId",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
