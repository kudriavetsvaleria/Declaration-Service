-- ============================================
-- ДИАГНОСТИКА И ИСПРАВЛЕНИЕ БАЗЫ ДАННЫХ
-- ============================================
-- Этот скрипт проверяет текущее состояние БД и исправляет проблемы

USE DeclarationServiceDb;
GO

PRINT '========================================';
PRINT 'НАЧАЛО ДИАГНОСТИКИ';
PRINT '========================================';
PRINT '';

-- Проверка существующих таблиц
PRINT 'Существующие таблицы:';
SELECT name as TableName 
FROM sys.tables 
WHERE name NOT LIKE 'sys%'
ORDER BY name;
PRINT '';

-- ============================================
-- 1. COUNTRIES
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'Countries')
BEGIN
    PRINT 'Создаю таблицу Countries...';
    CREATE TABLE Countries (
        CountryId uniqueidentifier PRIMARY KEY DEFAULT NEWID(),
        CountryName nvarchar(200) NOT NULL,
        CountryCode nvarchar(2) NOT NULL UNIQUE,
        Currency nvarchar(10) NOT NULL,
        TaxSystemType nvarchar(100) NOT NULL,
        IncomeTaxRates decimal(5,2) NULL
    );
    PRINT '✓ Таблица Countries создана';
END
ELSE
    PRINT '✓ Таблица Countries уже существует';

-- Заполнение Countries
IF NOT EXISTS (SELECT * FROM Countries)
BEGIN
    PRINT 'Заполняю таблицу Countries...';
    INSERT INTO Countries (CountryId, CountryName, CountryCode, Currency, TaxSystemType, IncomeTaxRates)
    VALUES 
        (NEWID(), 'Poland', 'PL', 'PLN', 'Progressive', 19.00),
        (NEWID(), 'Germany', 'DE', 'EUR', 'Progressive', 14.00),
        (NEWID(), 'Ukraine', 'UA', 'UAH', 'Flat', 18.00);
    PRINT '✓ Таблица Countries заполнена';
END
ELSE
    PRINT '✓ Таблица Countries уже содержит данные';
PRINT '';

-- ============================================
-- 2. USERS - Проверка и исправление
-- ============================================
IF EXISTS (SELECT * FROM sys.tables WHERE name = 'Users')
BEGIN
    PRINT 'Таблица Users существует. Проверяю структуру...';
    
    -- Проверяем, какое поле используется как PK
    DECLARE @PKColumnName NVARCHAR(128);
    SELECT @PKColumnName = c.name
    FROM sys.indexes i
    INNER JOIN sys.index_columns ic ON i.object_id = ic.object_id AND i.index_id = ic.index_id
    INNER JOIN sys.columns c ON ic.object_id = c.object_id AND ic.column_id = c.column_id
    WHERE i.is_primary_key = 1 AND i.object_id = OBJECT_ID('Users');
    
    PRINT 'Первичный ключ: ' + @PKColumnName;
    
    -- Если PK называется Id, переименовываем в UserId
    IF @PKColumnName = 'Id' AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'UserId')
    BEGIN
        PRINT 'Переименовываю Id в UserId...';
        EXEC sp_rename 'Users.Id', 'UserId', 'COLUMN';
        PRINT '✓ Поле переименовано';
    END
    
    -- Добавляем недостающие поля
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'CountryCode')
    BEGIN
        ALTER TABLE Users ADD CountryCode nvarchar(2) NOT NULL DEFAULT 'PL';
        PRINT '✓ Добавлено поле CountryCode';
    END
    
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'DateOfBirth')
    BEGIN
        ALTER TABLE Users ADD DateOfBirth datetime2 NULL;
        PRINT '✓ Добавлено поле DateOfBirth';
    END
    
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('Users') AND name = 'RegistrationDate')
    BEGIN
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
        PRINT '✓ Добавлено поле RegistrationDate';
    END
    
    -- Создаем индекс на Email, если нет
    IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID('Users'))
    BEGIN
        CREATE UNIQUE INDEX IX_Users_Email ON Users(Email);
        PRINT '✓ Создан индекс IX_Users_Email';
    END
    
    PRINT '✓ Таблица Users готова';
END
ELSE
BEGIN
    PRINT 'Создаю таблицу Users...';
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
    PRINT '✓ Таблица Users создана';
END
PRINT '';

-- Связь Users -> Countries
IF NOT EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Users_Countries')
BEGIN
    ALTER TABLE Users
    ADD CONSTRAINT FK_Users_Countries
        FOREIGN KEY (CountryCode) REFERENCES Countries(CountryCode);
    PRINT '✓ Связь FK_Users_Countries создана';
END
PRINT '';

-- ============================================
-- Остальные таблицы (создаем только если нужны)
-- ============================================
PRINT 'Создаю остальные таблицы...';

-- TaxDeclarations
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
    PRINT '✓ Таблица TaxDeclarations создана';
END

-- TaxCalculations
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
    
    IF EXISTS (SELECT * FROM sys.tables WHERE name = 'TaxDeclarations')
    BEGIN
        ALTER TABLE TaxCalculations
        ADD CONSTRAINT FK_TaxCalculations_TaxDeclarations
            FOREIGN KEY (DeclarationId) REFERENCES TaxDeclarations(DeclarationId) ON DELETE NO ACTION;
    END
    
    CREATE INDEX IX_TaxCalculations_UserId ON TaxCalculations(UserId);
    PRINT '✓ Таблица TaxCalculations создана';
END

-- LanguagePreferences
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
    PRINT '✓ Таблица LanguagePreferences создана';
END

-- TaxRates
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
    PRINT '✓ Таблица TaxRates создана';
END
PRINT '';

-- ============================================
-- ФИНАЛЬНАЯ ПРОВЕРКА
-- ============================================
PRINT '========================================';
PRINT 'ФИНАЛЬНАЯ ПРОВЕРКА';
PRINT '========================================';

SELECT 
    t.name AS TableName,
    CASE WHEN t.name IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates') 
         THEN '✓' 
         ELSE '?' 
    END AS Status
FROM sys.tables t
WHERE t.name IN ('Users', 'Countries', 'TaxDeclarations', 'TaxCalculations', 'LanguagePreferences', 'TaxRates')
ORDER BY t.name;

PRINT '';
PRINT 'Проверка данных в Countries:';
SELECT COUNT(*) as CountryCount FROM Countries;
SELECT CountryCode, CountryName FROM Countries;

PRINT '';
PRINT 'Проверка структуры Users:';
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE 
FROM INFORMATION_SCHEMA.COLUMNS 
WHERE TABLE_NAME = 'Users'
ORDER BY ORDINAL_POSITION;

PRINT '';
PRINT '========================================';
PRINT 'ГОТОВО! База данных настроена.';
PRINT '========================================';
GO

