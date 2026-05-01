using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DeclarationService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEmailVerificationAndPasswordReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Declarations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Draft",
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32);

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "Declarations",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "NOW()",
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAtUtc",
                table: "Declarations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "Declarations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "UserId",
                table: "Declarations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Countries",
                columns: table => new
                {
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Название страны"),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, comment: "Код страны (ISO 3166-1 alpha-2)"),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Валюта (например, PLN, EUR, USD)"),
                    TaxSystemType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, comment: "Тип налогообложения"),
                    IncomeTaxRates = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true, comment: "Базовая ставка налога")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Countries", x => x.CountryId);
                    table.UniqueConstraint("AK_Countries_CountryCode", x => x.CountryCode);
                });

            migrationBuilder.CreateTable(
                name: "TaxRates",
                columns: table => new
                {
                    TaxRateId = table.Column<Guid>(type: "uuid", nullable: false),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны"),
                    Rate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Ставка налога"),
                    TaxYear = table.Column<int>(type: "integer", nullable: false, comment: "Год налоговой ставки"),
                    TaxBracket = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false, comment: "Налоговый диапазон (например, до 30,000 EUR, выше 30,000 EUR)")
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

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, comment: "Имя пользователя"),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, comment: "Фамилия пользователя"),
                    Email = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false, comment: "Email адрес (уникальный)"),
                    PasswordHash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false, comment: "Хеш пароля (PBKDF2)"),
                    CountryCode = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, comment: "Код страны проживания"),
                    DateOfBirth = table.Column<DateTime>(type: "timestamp with time zone", nullable: true, comment: "Дата рождения"),
                    RegistrationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()", comment: "Дата регистрации"),
                    Role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "User", comment: "Роль пользователя (User/Admin)"),
                    LastLoginAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true, comment: "Дата последнего входа"),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true, comment: "Активен ли аккаунт"),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false, comment: "Подтвержден ли email"),
                    EmailVerificationToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "Токен подтверждения email (hex)"),
                    EmailVerificationExpires = table.Column<DateTime>(type: "timestamp with time zone", nullable: true, comment: "Дата истечения токена подтверждения email"),
                    PasswordResetToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "Токен сброса пароля (hex)"),
                    PasswordResetExpires = table.Column<DateTime>(type: "timestamp with time zone", nullable: true, comment: "Дата истечения токена сброса пароля")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_Users_Countries",
                        column: x => x.CountryCode,
                        principalTable: "Countries",
                        principalColumn: "CountryCode",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LanguagePreferences",
                columns: table => new
                {
                    LanguageId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID пользователя"),
                    LanguageCode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "Код языка (например, en, uk, pl)"),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false, comment: "Язык по умолчанию")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LanguagePreferences", x => x.LanguageId);
                    table.ForeignKey(
                        name: "FK_LanguagePreferences_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RefreshTokens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RefreshTokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RefreshTokens_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TaxDeclarations",
                columns: table => new
                {
                    DeclarationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID пользователя-владельца декларации"),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны, для которой подана декларация"),
                    Income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Годовой доход"),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Сумма налога"),
                    EffectiveRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Эффективная ставка налога"),
                    SubmissionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()", comment: "Дата подачи декларации"),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "Не подана", comment: "Статус декларации (Подана/Не подана)")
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

            migrationBuilder.CreateTable(
                name: "TaxCalculations",
                columns: table => new
                {
                    CalculationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID пользователя"),
                    CountryId = table.Column<Guid>(type: "uuid", nullable: false, comment: "ID страны"),
                    DeclarationId = table.Column<Guid>(type: "uuid", nullable: true, comment: "ID декларации (опционально)"),
                    Income = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Доход"),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, comment: "Сумма налога"),
                    EffectiveRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false, comment: "Ставка налога"),
                    CalculationDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()", comment: "Дата расчёта"),
                    TaxYear = table.Column<int>(type: "integer", nullable: false, comment: "Налоговый год"),
                    CalculationSnapshot = table.Column<string>(type: "jsonb", nullable: true, comment: "Full JSON snapshot of the backend tax calculation result")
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
                        name: "FK_TaxCalculations_TaxDeclarations",
                        column: x => x.DeclarationId,
                        principalTable: "TaxDeclarations",
                        principalColumn: "DeclarationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaxCalculations_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_CreatedAtUtc",
                table: "Declarations",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_TaxYear",
                table: "Declarations",
                column: "TaxYear");

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_UserId",
                table: "Declarations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Declarations_UserId_Status",
                table: "Declarations",
                columns: new[] { "UserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Countries_CountryCode",
                table: "Countries",
                column: "CountryCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LanguagePreferences_UserId",
                table: "LanguagePreferences",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_LanguagePreferences_UserId_IsDefault",
                table: "LanguagePreferences",
                columns: new[] { "UserId", "IsDefault" });

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_Token",
                table: "RefreshTokens",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_UserId",
                table: "RefreshTokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_CalculationDate",
                table: "TaxCalculations",
                column: "CalculationDate");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_CountryId",
                table: "TaxCalculations",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_DeclarationId",
                table: "TaxCalculations",
                column: "DeclarationId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_TaxYear",
                table: "TaxCalculations",
                column: "TaxYear");

            migrationBuilder.CreateIndex(
                name: "IX_TaxCalculations_UserId",
                table: "TaxCalculations",
                column: "UserId");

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

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_CountryId",
                table: "TaxRates",
                column: "CountryId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxRates_CountryId_TaxYear",
                table: "TaxRates",
                columns: new[] { "CountryId", "TaxYear" });

            migrationBuilder.CreateIndex(
                name: "IX_Users_CountryCode",
                table: "Users",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_EmailVerificationToken",
                table: "Users",
                column: "EmailVerificationToken");

            migrationBuilder.CreateIndex(
                name: "IX_Users_IsActive",
                table: "Users",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_Users_PasswordResetToken",
                table: "Users",
                column: "PasswordResetToken");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Role",
                table: "Users",
                column: "Role");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LanguagePreferences");

            migrationBuilder.DropTable(
                name: "RefreshTokens");

            migrationBuilder.DropTable(
                name: "TaxCalculations");

            migrationBuilder.DropTable(
                name: "TaxRates");

            migrationBuilder.DropTable(
                name: "TaxDeclarations");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_Declarations_CreatedAtUtc",
                table: "Declarations");

            migrationBuilder.DropIndex(
                name: "IX_Declarations_TaxYear",
                table: "Declarations");

            migrationBuilder.DropIndex(
                name: "IX_Declarations_UserId",
                table: "Declarations");

            migrationBuilder.DropIndex(
                name: "IX_Declarations_UserId_Status",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "SubmittedAtUtc",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "Declarations");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Declarations");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Declarations",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(32)",
                oldMaxLength: 32,
                oldDefaultValue: "Draft");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedAtUtc",
                table: "Declarations",
                type: "timestamp with time zone",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "timestamp with time zone",
                oldDefaultValueSql: "NOW()");
        }
    }
}
