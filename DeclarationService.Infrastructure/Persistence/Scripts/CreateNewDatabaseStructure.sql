-- ============================================
-- Скрипт создания новой структуры базы данных
-- Declaration Service
-- ============================================
-- Выполните этот скрипт в SQL Server Management Studio
-- для создания всех необходимых таблиц

USE DeclarationServiceDb;
GO

-- ============================================
-- ТАБЛИЦА COUNTRIES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Countries]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Countries] (
        [CountryId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [CountryName] nvarchar(200) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [Currency] nvarchar(10) NOT NULL,
        [TaxSystemType] nvarchar(100) NOT NULL,
        [IncomeTaxRates] decimal(5,2) NULL
    );

    CREATE UNIQUE INDEX [IX_Countries_CountryCode] ON [dbo].[Countries] ([CountryCode]);

    PRINT 'Таблица Countries создана успешно';
END
ELSE
BEGIN
    PRINT 'Таблица Countries уже существует';
END
GO

-- ============================================
-- ТАБЛИЦА USERS (обновленная)
-- ============================================
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
BEGIN
    -- Добавляем новые поля, если их нет
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'CountryCode')
    BEGIN
        ALTER TABLE [dbo].[Users] ADD [CountryCode] nvarchar(2) NOT NULL DEFAULT 'PL';
        PRINT 'Поле CountryCode добавлено в таблицу Users';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'DateOfBirth')
    BEGIN
        ALTER TABLE [dbo].[Users] ADD [DateOfBirth] datetime2 NULL;
        PRINT 'Поле DateOfBirth добавлено в таблицу Users';
    END

    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'RegistrationDate')
    BEGIN
        ALTER TABLE [dbo].[Users] ADD [RegistrationDate] datetime2 NOT NULL DEFAULT GETUTCDATE();
        PRINT 'Поле RegistrationDate добавлено в таблицу Users';
    END

    -- Переименовываем Id в UserId, если нужно
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'Id')
        AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'UserId')
    BEGIN
        EXEC sp_rename 'Users.Id', 'UserId', 'COLUMN';
        PRINT 'Поле Id переименовано в UserId';
    END

    -- Удаляем старое поле CreatedAtUtc, если есть RegistrationDate
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'CreatedAtUtc')
        AND EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND name = 'RegistrationDate')
    BEGIN
        -- Копируем данные
        UPDATE [dbo].[Users] SET [RegistrationDate] = [CreatedAtUtc] WHERE [RegistrationDate] IS NULL;
        -- ALTER TABLE [dbo].[Users] DROP COLUMN [CreatedAtUtc];
        PRINT 'Данные из CreatedAtUtc скопированы в RegistrationDate';
    END
END
ELSE
BEGIN
    -- Создаем таблицу Users с нуля
    CREATE TABLE [dbo].[Users] (
        [UserId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Email] nvarchar(255) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [DateOfBirth] datetime2 NULL,
        [RegistrationDate] datetime2 NOT NULL DEFAULT GETUTCDATE(),
        [Role] nvarchar(20) NOT NULL DEFAULT 'User',
        [LastLoginAtUtc] datetime2 NULL,
        [IsActive] bit NOT NULL DEFAULT 1,
        [EmailConfirmed] bit NOT NULL DEFAULT 0
    );

    CREATE UNIQUE INDEX [IX_Users_Email] ON [dbo].[Users] ([Email]);
    CREATE INDEX [IX_Users_CountryCode] ON [dbo].[Users] ([CountryCode]);
    CREATE INDEX [IX_Users_Role] ON [dbo].[Users] ([Role]);
    CREATE INDEX [IX_Users_IsActive] ON [dbo].[Users] ([IsActive]);

    PRINT 'Таблица Users создана успешно';
END
GO

-- Связь Users -> Countries
IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Users_Countries')
BEGIN
    ALTER TABLE [dbo].[Users]
    ADD CONSTRAINT [FK_Users_Countries]
        FOREIGN KEY ([CountryCode])
        REFERENCES [dbo].[Countries] ([CountryCode])
        ON DELETE NO ACTION;
    PRINT 'Связь FK_Users_Countries создана';
END
GO

-- ============================================
-- ТАБЛИЦА TAX DECLARATIONS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TaxDeclarations]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TaxDeclarations] (
        [DeclarationId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] uniqueidentifier NOT NULL,
        [CountryId] uniqueidentifier NOT NULL,
        [Income] decimal(18,2) NOT NULL,
        [TaxAmount] decimal(18,2) NOT NULL,
        [EffectiveRate] decimal(5,2) NOT NULL,
        [SubmissionDate] datetime2 NOT NULL DEFAULT GETUTCDATE(),
        [Status] nvarchar(50) NOT NULL DEFAULT 'Не подана'
    );

    -- Связи
    ALTER TABLE [dbo].[TaxDeclarations]
    ADD CONSTRAINT [FK_TaxDeclarations_Users]
        FOREIGN KEY ([UserId])
        REFERENCES [dbo].[Users] ([UserId])
        ON DELETE CASCADE;

    ALTER TABLE [dbo].[TaxDeclarations]
    ADD CONSTRAINT [FK_TaxDeclarations_Countries]
        FOREIGN KEY ([CountryId])
        REFERENCES [dbo].[Countries] ([CountryId])
        ON DELETE NO ACTION;

    -- Индексы
    CREATE INDEX [IX_TaxDeclarations_UserId] ON [dbo].[TaxDeclarations] ([UserId]);
    CREATE INDEX [IX_TaxDeclarations_CountryId] ON [dbo].[TaxDeclarations] ([CountryId]);
    CREATE INDEX [IX_TaxDeclarations_Status] ON [dbo].[TaxDeclarations] ([Status]);
    CREATE INDEX [IX_TaxDeclarations_SubmissionDate] ON [dbo].[TaxDeclarations] ([SubmissionDate]);

    PRINT 'Таблица TaxDeclarations создана успешно';
END
ELSE
BEGIN
    PRINT 'Таблица TaxDeclarations уже существует';
END
GO

-- ============================================
-- ТАБЛИЦА TAX CALCULATIONS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TaxCalculations]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TaxCalculations] (
        [CalculationId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] uniqueidentifier NOT NULL,
        [CountryId] uniqueidentifier NOT NULL,
        [DeclarationId] uniqueidentifier NULL,
        [Income] decimal(18,2) NOT NULL,
        [TaxAmount] decimal(18,2) NOT NULL,
        [EffectiveRate] decimal(5,2) NOT NULL,
        [CalculationDate] datetime2 NOT NULL DEFAULT GETUTCDATE(),
        [TaxYear] int NOT NULL
    );

    -- Связи
    ALTER TABLE [dbo].[TaxCalculations]
    ADD CONSTRAINT [FK_TaxCalculations_Users]
        FOREIGN KEY ([UserId])
        REFERENCES [dbo].[Users] ([UserId])
        ON DELETE CASCADE;

    ALTER TABLE [dbo].[TaxCalculations]
    ADD CONSTRAINT [FK_TaxCalculations_Countries]
        FOREIGN KEY ([CountryId])
        REFERENCES [dbo].[Countries] ([CountryId])
        ON DELETE NO ACTION;

    ALTER TABLE [dbo].[TaxCalculations]
    ADD CONSTRAINT [FK_TaxCalculations_TaxDeclarations]
        FOREIGN KEY ([DeclarationId])
        REFERENCES [dbo].[TaxDeclarations] ([DeclarationId])
        ON DELETE SET NULL;

    -- Индексы
    CREATE INDEX [IX_TaxCalculations_UserId] ON [dbo].[TaxCalculations] ([UserId]);
    CREATE INDEX [IX_TaxCalculations_CountryId] ON [dbo].[TaxCalculations] ([CountryId]);
    CREATE INDEX [IX_TaxCalculations_DeclarationId] ON [dbo].[TaxCalculations] ([DeclarationId]);
    CREATE INDEX [IX_TaxCalculations_TaxYear] ON [dbo].[TaxCalculations] ([TaxYear]);
    CREATE INDEX [IX_TaxCalculations_CalculationDate] ON [dbo].[TaxCalculations] ([CalculationDate]);

    PRINT 'Таблица TaxCalculations создана успешно';
END
ELSE
BEGIN
    PRINT 'Таблица TaxCalculations уже существует';
END
GO

-- ============================================
-- ТАБЛИЦА LANGUAGE PREFERENCES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[LanguagePreferences]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[LanguagePreferences] (
        [LanguageId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] uniqueidentifier NOT NULL,
        [LanguageCode] nvarchar(10) NOT NULL,
        [IsDefault] bit NOT NULL DEFAULT 0
    );

    -- Связь
    ALTER TABLE [dbo].[LanguagePreferences]
    ADD CONSTRAINT [FK_LanguagePreferences_Users]
        FOREIGN KEY ([UserId])
        REFERENCES [dbo].[Users] ([UserId])
        ON DELETE CASCADE;

    -- Индексы
    CREATE INDEX [IX_LanguagePreferences_UserId] ON [dbo].[LanguagePreferences] ([UserId]);
    CREATE INDEX [IX_LanguagePreferences_UserId_IsDefault] ON [dbo].[LanguagePreferences] ([UserId], [IsDefault]);

    PRINT 'Таблица LanguagePreferences создана успешно';
END
ELSE
BEGIN
    PRINT 'Таблица LanguagePreferences уже существует';
END
GO

-- ============================================
-- ТАБЛИЦА TAX RATES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[TaxRates]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[TaxRates] (
        [TaxRateId] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [CountryId] uniqueidentifier NOT NULL,
        [Rate] decimal(5,2) NOT NULL,
        [TaxYear] int NOT NULL,
        [TaxBracket] nvarchar(200) NOT NULL
    );

    -- Связь
    ALTER TABLE [dbo].[TaxRates]
    ADD CONSTRAINT [FK_TaxRates_Countries]
        FOREIGN KEY ([CountryId])
        REFERENCES [dbo].[Countries] ([CountryId])
        ON DELETE CASCADE;

    -- Индексы
    CREATE INDEX [IX_TaxRates_CountryId] ON [dbo].[TaxRates] ([CountryId]);
    CREATE INDEX [IX_TaxRates_CountryId_TaxYear] ON [dbo].[TaxRates] ([CountryId], [TaxYear]);

    PRINT 'Таблица TaxRates создана успешно';
END
ELSE
BEGIN
    PRINT 'Таблица TaxRates уже существует';
END
GO

-- ============================================
-- ЗАПОЛНЕНИЕ ТАБЛИЦЫ COUNTRIES (примеры)
-- ============================================
IF NOT EXISTS (SELECT * FROM [dbo].[Countries])
BEGIN
    INSERT INTO [dbo].[Countries] (CountryId, CountryName, CountryCode, Currency, TaxSystemType, IncomeTaxRates)
    VALUES 
        (NEWID(), 'Poland', 'PL', 'PLN', 'Progressive', 19.00),
        (NEWID(), 'Germany', 'DE', 'EUR', 'Progressive', 14.00),
        (NEWID(), 'Ukraine', 'UA', 'UAH', 'Flat', 18.00),
        (NEWID(), 'United States', 'US', 'USD', 'Progressive', 22.00),
        (NEWID(), 'United Kingdom', 'GB', 'GBP', 'Progressive', 20.00);

    PRINT 'Таблица Countries заполнена примерами данных';
END
GO

-- ============================================
-- ПРОВЕРКА СТРУКТУРЫ
-- ============================================
PRINT '';
PRINT '========================================';
PRINT 'Проверка структуры базы данных:';
PRINT '========================================';

DECLARE @TableCount INT;
SELECT @TableCount = COUNT(*) 
FROM INFORMATION_SCHEMA.TABLES 
WHERE TABLE_SCHEMA = 'dbo' 
AND TABLE_NAME IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates');

IF @TableCount = 6
    PRINT '✓ Все 6 таблиц созданы успешно';
ELSE
    PRINT '✗ Создано только ' + CAST(@TableCount AS VARCHAR) + ' из 6 таблиц';

-- Проверка внешних ключей
DECLARE @FKCount INT;
SELECT @FKCount = COUNT(*) 
FROM sys.foreign_keys 
WHERE name LIKE 'FK_%';

PRINT '✓ Создано внешних ключей: ' + CAST(@FKCount AS VARCHAR);

PRINT '========================================';
PRINT 'Структура базы данных готова!';
PRINT '========================================';
GO

