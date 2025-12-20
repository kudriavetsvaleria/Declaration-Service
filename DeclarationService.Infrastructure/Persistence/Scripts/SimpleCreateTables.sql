-- ============================================
-- ПРОСТОЙ СКРИПТ СОЗДАНИЯ ТАБЛИЦ
-- Выполните этот скрипт в SQL Server Management Studio
-- ============================================

USE DeclarationServiceDb;
GO

-- Удаляем старые таблицы, если нужно (ОСТОРОЖНО: удалит данные!)
-- DROP TABLE IF EXISTS TaxCalculations;
-- DROP TABLE IF EXISTS TaxDeclarations;
-- DROP TABLE IF EXISTS LanguagePreferences;
-- DROP TABLE IF EXISTS TaxRates;
-- DROP TABLE IF EXISTS Users;
-- DROP TABLE IF EXISTS Countries;
-- GO

-- ============================================
-- 1. COUNTRIES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Countries')
BEGIN
    CREATE TABLE Countries (
        CountryId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        CountryName nvarchar(200) NOT NULL,
        CountryCode nvarchar(2) NOT NULL UNIQUE,
        Currency nvarchar(10) NOT NULL,
        TaxSystemType nvarchar(100) NOT NULL,
        IncomeTaxRates decimal(5,2) NULL
    );
    PRINT 'Таблица Countries создана';
END
ELSE
    PRINT 'Таблица Countries уже существует';
GO

-- ============================================
-- 2. USERS (обновляем существующую или создаем новую)
-- ============================================
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    -- Добавляем новые поля
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'CountryCode')
    BEGIN
        ALTER TABLE Users ADD CountryCode nvarchar(2) NOT NULL DEFAULT 'PL';
        PRINT 'Добавлено поле CountryCode в Users';
    END
    
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'DateOfBirth')
    BEGIN
        ALTER TABLE Users ADD DateOfBirth datetime2 NULL;
        PRINT 'Добавлено поле DateOfBirth в Users';
    END
    
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'RegistrationDate')
    BEGIN
        -- Если есть CreatedAtUtc, копируем данные
        IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'CreatedAtUtc')
        BEGIN
            ALTER TABLE Users ADD RegistrationDate datetime2 NULL;
            UPDATE Users SET RegistrationDate = CreatedAtUtc WHERE RegistrationDate IS NULL;
            ALTER TABLE Users ALTER COLUMN RegistrationDate datetime2 NOT NULL;
            ALTER TABLE Users ADD DEFAULT GETUTCDATE() FOR RegistrationDate;
        END
        ELSE
        BEGIN
            ALTER TABLE Users ADD RegistrationDate datetime2 NOT NULL DEFAULT GETUTCDATE();
        END
        PRINT 'Добавлено поле RegistrationDate в Users';
    END
    
    -- Переименовываем Id в UserId, если нужно
    IF EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'Id')
        AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'UserId')
    BEGIN
        EXEC sp_rename 'Users.Id', 'UserId', 'COLUMN';
        PRINT 'Поле Id переименовано в UserId';
    END
END
ELSE
BEGIN
    -- Создаем таблицу Users с нуля
    CREATE TABLE Users (
        UserId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        FirstName nvarchar(100) NOT NULL,
        LastName nvarchar(100) NOT NULL,
        Email nvarchar(255) NOT NULL UNIQUE,
        PasswordHash nvarchar(500) NOT NULL,
        CountryCode nvarchar(2) NOT NULL DEFAULT 'PL',
        DateOfBirth datetime2 NULL,
        RegistrationDate datetime2 NOT NULL DEFAULT GETUTCDATE(),
        Role nvarchar(20) NOT NULL DEFAULT 'User',
        LastLoginAtUtc datetime2 NULL,
        IsActive bit NOT NULL DEFAULT 1,
        EmailConfirmed bit NOT NULL DEFAULT 0
    );
    
    CREATE INDEX IX_Users_Email ON Users(Email);
    CREATE INDEX IX_Users_CountryCode ON Users(CountryCode);
    PRINT 'Таблица Users создана';
END
GO

-- Связь Users -> Countries
IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Users_Countries')
BEGIN
    ALTER TABLE Users
    ADD CONSTRAINT FK_Users_Countries
        FOREIGN KEY (CountryCode) REFERENCES Countries(CountryCode);
    PRINT 'Связь FK_Users_Countries создана';
END
GO

-- ============================================
-- 3. TAX DECLARATIONS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TaxDeclarations')
BEGIN
    CREATE TABLE TaxDeclarations (
        DeclarationId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        UserId uniqueidentifier NOT NULL,
        CountryId uniqueidentifier NOT NULL,
        Income decimal(18,2) NOT NULL,
        TaxAmount decimal(18,2) NOT NULL,
        EffectiveRate decimal(5,2) NOT NULL,
        SubmissionDate datetime2 NOT NULL DEFAULT GETUTCDATE(),
        Status nvarchar(50) NOT NULL DEFAULT 'Не подана'
    );
    
    ALTER TABLE TaxDeclarations
    ADD CONSTRAINT FK_TaxDeclarations_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    
    ALTER TABLE TaxDeclarations
    ADD CONSTRAINT FK_TaxDeclarations_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    
    CREATE INDEX IX_TaxDeclarations_UserId ON TaxDeclarations(UserId);
    CREATE INDEX IX_TaxDeclarations_CountryId ON TaxDeclarations(CountryId);
    PRINT 'Таблица TaxDeclarations создана';
END
ELSE
    PRINT 'Таблица TaxDeclarations уже существует';
GO

-- ============================================
-- 4. TAX CALCULATIONS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TaxCalculations')
BEGIN
    CREATE TABLE TaxCalculations (
        CalculationId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        UserId uniqueidentifier NOT NULL,
        CountryId uniqueidentifier NOT NULL,
        DeclarationId uniqueidentifier NULL,
        Income decimal(18,2) NOT NULL,
        TaxAmount decimal(18,2) NOT NULL,
        EffectiveRate decimal(5,2) NOT NULL,
        CalculationDate datetime2 NOT NULL DEFAULT GETUTCDATE(),
        TaxYear int NOT NULL
    );
    
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_TaxDeclarations
        FOREIGN KEY (DeclarationId) REFERENCES TaxDeclarations(DeclarationId) ON DELETE NO ACTION;
    
    CREATE INDEX IX_TaxCalculations_UserId ON TaxCalculations(UserId);
    CREATE INDEX IX_TaxCalculations_CountryId ON TaxCalculations(CountryId);
    CREATE INDEX IX_TaxCalculations_DeclarationId ON TaxCalculations(DeclarationId);
    PRINT 'Таблица TaxCalculations создана';
END
ELSE
    PRINT 'Таблица TaxCalculations уже существует';
GO

-- ============================================
-- 5. LANGUAGE PREFERENCES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LanguagePreferences')
BEGIN
    CREATE TABLE LanguagePreferences (
        LanguageId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        UserId uniqueidentifier NOT NULL,
        LanguageCode nvarchar(10) NOT NULL,
        IsDefault bit NOT NULL DEFAULT 0
    );
    
    ALTER TABLE LanguagePreferences
    ADD CONSTRAINT FK_LanguagePreferences_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    
    CREATE INDEX IX_LanguagePreferences_UserId ON LanguagePreferences(UserId);
    PRINT 'Таблица LanguagePreferences создана';
END
ELSE
    PRINT 'Таблица LanguagePreferences уже существует';
GO

-- ============================================
-- 6. TAX RATES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TaxRates')
BEGIN
    CREATE TABLE TaxRates (
        TaxRateId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        CountryId uniqueidentifier NOT NULL,
        Rate decimal(5,2) NOT NULL,
        TaxYear int NOT NULL,
        TaxBracket nvarchar(200) NOT NULL
    );
    
    ALTER TABLE TaxRates
    ADD CONSTRAINT FK_TaxRates_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    
    CREATE INDEX IX_TaxRates_CountryId ON TaxRates(CountryId);
    PRINT 'Таблица TaxRates создана';
END
ELSE
    PRINT 'Таблица TaxRates уже существует';
GO

-- ============================================
-- ЗАПОЛНЕНИЕ COUNTRIES
-- ============================================
IF NOT EXISTS (SELECT * FROM Countries)
BEGIN
    INSERT INTO Countries (CountryId, CountryName, CountryCode, Currency, TaxSystemType, IncomeTaxRates)
    VALUES 
        (NEWID(), 'Poland', 'PL', 'PLN', 'Progressive', 19.00),
        (NEWID(), 'Germany', 'DE', 'EUR', 'Progressive', 14.00),
        (NEWID(), 'Ukraine', 'UA', 'UAH', 'Flat', 18.00);
    PRINT 'Таблица Countries заполнена';
END
ELSE
    PRINT 'Таблица Countries уже содержит данные';
GO

-- ============================================
-- ПРОВЕРКА
-- ============================================
SELECT 'Проверка таблиц:' as Info;
SELECT name as TableName 
FROM sys.tables 
WHERE name IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates')
ORDER BY name;

PRINT '';
PRINT '========================================';
PRINT 'ГОТОВО! Все таблицы созданы.';
PRINT '========================================';
GO

