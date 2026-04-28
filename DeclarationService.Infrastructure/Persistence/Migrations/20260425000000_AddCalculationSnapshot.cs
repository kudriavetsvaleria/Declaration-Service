using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCalculationSnapshot : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CalculationSnapshot",
            table: "TaxCalculations",
            type: "jsonb",
            nullable: true,
            comment: "Full JSON snapshot of the backend tax calculation result");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CalculationSnapshot",
            table: "TaxCalculations");
    }
}
