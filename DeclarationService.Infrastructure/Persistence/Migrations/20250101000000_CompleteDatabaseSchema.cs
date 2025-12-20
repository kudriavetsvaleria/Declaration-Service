using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompleteDatabaseSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // =======================
            // CREATE USERS TABLE
            // =======================
            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Email = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Role = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "User"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastLoginAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            // Унікальний індекс для Email
            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            // Індекси для оптимізації запитів
            migrationBuilder.CreateIndex(
                name: "IX_Users_Role",
                table: "Users",
                column: "Role");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IsActive",
                table: "Users",
                column: "IsActive");

            // =======================
            // CREATE DECLARATIONS TABLE
            // =======================
            migrationBuilder.CreateTable(
                name: "Declarations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TaxYear = table.Column<int>(type: "int", nullable: false),
                    CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, defaultValue: "Draft"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Declarations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Declarations_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Індекси для оптимізації запитів
            migrationBuilder.CreateIndex(
                name: "IX_Declarations_UserId",
                table: "Declarations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_UserId_Status",
                table: "Declarations",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_TaxYear",
                table: "Declarations",
                column: "TaxYear");

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_CreatedAtUtc",
                table: "Declarations",
                column: "CreatedAtUtc");

            // =======================
            // ADD COMMENTS (SQL Server specific)
            // =======================
            migrationBuilder.Sql(@"
                EXEC sp_addextendedproperty 
                    @name = N'MS_Description', 
                    @value = N'Таблиця користувачів системи', 
                    @level0type = N'SCHEMA', @level0name = 'dbo', 
                    @level1type = N'TABLE', @level1name = 'Users';

                EXEC sp_addextendedproperty 
                    @name = N'MS_Description', 
                    @value = N'Email користувача (унікальний)', 
                    @level0type = N'SCHEMA', @level0name = 'dbo', 
                    @level1type = N'TABLE', @level1name = 'Users', 
                    @level2type = N'COLUMN', @level2name = 'Email';

                EXEC sp_addextendedproperty 
                    @name = N'MS_Description', 
                    @value = N'Хеш пароля (PBKDF2)', 
                    @level0type = N'SCHEMA', @level0name = 'dbo', 
                    @level1type = N'TABLE', @level1name = 'Users', 
                    @level2type = N'COLUMN', @level2name = 'PasswordHash';

                EXEC sp_addextendedproperty 
                    @name = N'MS_Description', 
                    @value = N'Таблиця декларацій', 
                    @level0type = N'SCHEMA', @level0name = 'dbo', 
                    @level1type = N'TABLE', @level1name = 'Declarations';

                EXEC sp_addextendedproperty 
                    @name = N'MS_Description', 
                    @value = N'ID користувача-власника декларації', 
                    @level0type = N'SCHEMA', @level0name = 'dbo', 
                    @level1type = N'TABLE', @level1name = 'Declarations', 
                    @level2type = N'COLUMN', @level2name = 'UserId';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Declarations");

            migrationBuilder.DropTable(
                name: "Users");
        }
    }
}

