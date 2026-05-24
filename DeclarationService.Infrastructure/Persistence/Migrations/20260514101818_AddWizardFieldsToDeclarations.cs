using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWizardFieldsToDeclarations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "Declarations",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                comment: "User-facing draft name");

            migrationBuilder.AddColumn<string>(
                name: "ProfileSnapshot",
                table: "Declarations",
                type: "jsonb",
                nullable: true,
                comment: "Full TaxProfile JSON snapshot for wizard drafts");

            migrationBuilder.AddColumn<string>(
                name: "VisitedSteps",
                table: "Declarations",
                type: "jsonb",
                nullable: true,
                comment: "JSON array of visited wizard step IDs");

            migrationBuilder.AddColumn<string>(
                name: "WizardStepId",
                table: "Declarations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true,
                comment: "The wizard step the user was on when last saved");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Name",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "ProfileSnapshot",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "VisitedSteps",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "WizardStepId",
                table: "Declarations");
        }
    }
}
