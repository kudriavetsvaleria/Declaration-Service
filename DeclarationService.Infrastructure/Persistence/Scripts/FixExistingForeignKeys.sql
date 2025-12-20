-- ============================================
-- ИСПРАВЛЕНИЕ СУЩЕСТВУЮЩИХ ВНЕШНИХ КЛЮЧЕЙ
-- Удаляет CASCADE и заменяет на NO ACTION
-- ============================================

USE DeclarationServiceDb;
GO

PRINT '========================================';
PRINT 'ИСПРАВЛЕНИЕ ВНЕШНИХ КЛЮЧЕЙ';
PRINT '========================================';
PRINT '';

-- Проверка текущих внешних ключей
PRINT 'Текущие внешние ключи:';
SELECT 
    fk.name AS ForeignKeyName,
    OBJECT_NAME(fk.parent_object_id) AS TableName,
    OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable,
    CASE 
        WHEN fk.delete_referential_action = 0 THEN 'NO ACTION'
        WHEN fk.delete_referential_action = 1 THEN 'CASCADE'
        WHEN fk.delete_referential_action = 2 THEN 'SET NULL'
        WHEN fk.delete_referential_action = 3 THEN 'SET DEFAULT'
    END AS CurrentDeleteAction
FROM sys.foreign_keys fk
WHERE fk.name LIKE 'FK_%'
ORDER BY TableName;
PRINT '';

-- ============================================
-- 1. TAX DECLARATIONS -> USERS
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxDeclarations_Users')
BEGIN
    PRINT 'Исправляю FK_TaxDeclarations_Users...';
    ALTER TABLE TaxDeclarations DROP CONSTRAINT FK_TaxDeclarations_Users;
    ALTER TABLE TaxDeclarations
    ADD CONSTRAINT FK_TaxDeclarations_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxDeclarations_Users исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxDeclarations_Users не найден';
GO

-- ============================================
-- 2. TAX DECLARATIONS -> COUNTRIES
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxDeclarations_Countries')
BEGIN
    PRINT 'Исправляю FK_TaxDeclarations_Countries...';
    ALTER TABLE TaxDeclarations DROP CONSTRAINT FK_TaxDeclarations_Countries;
    ALTER TABLE TaxDeclarations
    ADD CONSTRAINT FK_TaxDeclarations_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxDeclarations_Countries исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxDeclarations_Countries не найден';
GO

-- ============================================
-- 3. TAX CALCULATIONS -> USERS
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxCalculations_Users')
BEGIN
    PRINT 'Исправляю FK_TaxCalculations_Users...';
    ALTER TABLE TaxCalculations DROP CONSTRAINT FK_TaxCalculations_Users;
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxCalculations_Users исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxCalculations_Users не найден';
GO

-- ============================================
-- 4. TAX CALCULATIONS -> COUNTRIES
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxCalculations_Countries')
BEGIN
    PRINT 'Исправляю FK_TaxCalculations_Countries...';
    ALTER TABLE TaxCalculations DROP CONSTRAINT FK_TaxCalculations_Countries;
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxCalculations_Countries исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxCalculations_Countries не найден';
GO

-- ============================================
-- 5. TAX CALCULATIONS -> TAX DECLARATIONS
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxCalculations_TaxDeclarations')
BEGIN
    PRINT 'Исправляю FK_TaxCalculations_TaxDeclarations...';
    ALTER TABLE TaxCalculations DROP CONSTRAINT FK_TaxCalculations_TaxDeclarations;
    ALTER TABLE TaxCalculations
    ADD CONSTRAINT FK_TaxCalculations_TaxDeclarations
        FOREIGN KEY (DeclarationId) REFERENCES TaxDeclarations(DeclarationId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxCalculations_TaxDeclarations исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxCalculations_TaxDeclarations не найден';
GO

-- ============================================
-- 6. LANGUAGE PREFERENCES -> USERS
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_LanguagePreferences_Users')
BEGIN
    PRINT 'Исправляю FK_LanguagePreferences_Users...';
    ALTER TABLE LanguagePreferences DROP CONSTRAINT FK_LanguagePreferences_Users;
    ALTER TABLE LanguagePreferences
    ADD CONSTRAINT FK_LanguagePreferences_Users
        FOREIGN KEY (UserId) REFERENCES Users(UserId) ON DELETE NO ACTION;
    PRINT '✓ FK_LanguagePreferences_Users исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_LanguagePreferences_Users не найден';
GO

-- ============================================
-- 7. TAX RATES -> COUNTRIES
-- ============================================
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_TaxRates_Countries')
BEGIN
    PRINT 'Исправляю FK_TaxRates_Countries...';
    ALTER TABLE TaxRates DROP CONSTRAINT FK_TaxRates_Countries;
    ALTER TABLE TaxRates
    ADD CONSTRAINT FK_TaxRates_Countries
        FOREIGN KEY (CountryId) REFERENCES Countries(CountryId) ON DELETE NO ACTION;
    PRINT '✓ FK_TaxRates_Countries исправлен (NO ACTION)';
END
ELSE
    PRINT 'FK_TaxRates_Countries не найден';
GO

-- ============================================
-- ФИНАЛЬНАЯ ПРОВЕРКА
-- ============================================
PRINT '';
PRINT '========================================';
PRINT 'ПРОВЕРКА РЕЗУЛЬТАТА';
PRINT '========================================';

SELECT 
    fk.name AS ForeignKeyName,
    OBJECT_NAME(fk.parent_object_id) AS TableName,
    OBJECT_NAME(fk.referenced_object_id) AS ReferencedTable,
    CASE 
        WHEN fk.delete_referential_action = 0 THEN 'NO ACTION ✓'
        WHEN fk.delete_referential_action = 1 THEN 'CASCADE ✗'
        WHEN fk.delete_referential_action = 2 THEN 'SET NULL ✗'
        WHEN fk.delete_referential_action = 3 THEN 'SET DEFAULT ✗'
    END AS DeleteAction
FROM sys.foreign_keys fk
WHERE fk.name LIKE 'FK_%'
ORDER BY TableName;

PRINT '';
PRINT '========================================';
PRINT 'ГОТОВО! Все внешние ключи исправлены.';
PRINT '========================================';
GO

