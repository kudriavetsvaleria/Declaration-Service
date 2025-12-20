-- ============================================
-- Скрипт создания базы данных Declaration Service
-- ============================================
-- Этот скрипт создает полную структуру БД с нуля
-- Используйте его для первоначальной настройки или восстановления БД

USE master;
GO

-- Создание базы данных (если не существует)
IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'DeclarationServiceDb')
BEGIN
    CREATE DATABASE DeclarationServiceDb;
END
GO

USE DeclarationServiceDb;
GO

-- ============================================
-- ТАБЛИЦА USERS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Users] (
        [Id] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [Email] nvarchar(255) NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [Role] nvarchar(20) NOT NULL DEFAULT 'User',
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT GETUTCDATE(),
        [LastLoginAtUtc] datetime2 NULL,
        [IsActive] bit NOT NULL DEFAULT 1,
        [EmailConfirmed] bit NOT NULL DEFAULT 0
    );

    -- Уникальный индекс на Email
    CREATE UNIQUE INDEX [IX_Users_Email] ON [dbo].[Users] ([Email]);
    
    -- Индексы для оптимизации
    CREATE INDEX [IX_Users_Role] ON [dbo].[Users] ([Role]);
    CREATE INDEX [IX_Users_IsActive] ON [dbo].[Users] ([IsActive]);

    -- Комментарии к таблице и полям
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
        @value = N'Хеш пароля (PBKDF2, формат: salt:hash)', 
        @level0type = N'SCHEMA', @level0name = 'dbo', 
        @level1type = N'TABLE', @level1name = 'Users', 
        @level2type = N'COLUMN', @level2name = 'PasswordHash';

    PRINT 'Таблиця Users створена успішно';
END
ELSE
BEGIN
    PRINT 'Таблиця Users вже існує';
END
GO

-- ============================================
-- ТАБЛИЦА DECLARATIONS
-- ============================================
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Declarations]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Declarations] (
        [Id] uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
        [UserId] uniqueidentifier NOT NULL,
        [TaxYear] int NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [Status] nvarchar(32) NOT NULL DEFAULT 'Draft',
        [CreatedAtUtc] datetime2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAtUtc] datetime2 NULL,
        [SubmittedAtUtc] datetime2 NULL
    );

    -- Внешний ключ к Users с каскадным удалением
    ALTER TABLE [dbo].[Declarations]
    ADD CONSTRAINT [FK_Declarations_Users]
        FOREIGN KEY ([UserId])
        REFERENCES [dbo].[Users] ([Id])
        ON DELETE CASCADE;

    -- Индексы для оптимизации
    CREATE INDEX [IX_Declarations_UserId] ON [dbo].[Declarations] ([UserId]);
    CREATE INDEX [IX_Declarations_UserId_Status] ON [dbo].[Declarations] ([UserId], [Status]);
    CREATE INDEX [IX_Declarations_TaxYear] ON [dbo].[Declarations] ([TaxYear]);
    CREATE INDEX [IX_Declarations_CreatedAtUtc] ON [dbo].[Declarations] ([CreatedAtUtc]);

    -- Комментарии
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

    PRINT 'Таблиця Declarations створена успішно';
END
ELSE
BEGIN
    PRINT 'Таблиця Declarations вже існує';
    
    -- Проверка наличия UserId
    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID(N'[dbo].[Declarations]') AND name = 'UserId')
    BEGIN
        ALTER TABLE [dbo].[Declarations]
        ADD [UserId] uniqueidentifier NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
        
        ALTER TABLE [dbo].[Declarations]
        ADD CONSTRAINT [FK_Declarations_Users]
            FOREIGN KEY ([UserId])
            REFERENCES [dbo].[Users] ([Id])
            ON DELETE CASCADE;
            
        CREATE INDEX [IX_Declarations_UserId] ON [dbo].[Declarations] ([UserId]);
        
        PRINT 'Поле UserId додано до таблиці Declarations';
    END
END
GO

-- ============================================
-- ПРОВЕРКА СТРУКТУРЫ
-- ============================================
PRINT '';
PRINT '========================================';
PRINT 'Перевірка структури бази даних:';
PRINT '========================================';

-- Проверка таблиц
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Users]') AND type in (N'U'))
    PRINT '✓ Таблиця Users існує';
ELSE
    PRINT '✗ Таблиця Users НЕ існує';

IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Declarations]') AND type in (N'U'))
    PRINT '✓ Таблиця Declarations існує';
ELSE
    PRINT '✗ Таблиця Declarations НЕ існує';

-- Проверка внешнего ключа
IF EXISTS (SELECT * FROM sys.foreign_keys WHERE name = 'FK_Declarations_Users')
    PRINT '✓ Зовнішній ключ FK_Declarations_Users існує';
ELSE
    PRINT '✗ Зовнішній ключ FK_Declarations_Users НЕ існує';

-- Проверка индексов
IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID(N'[dbo].[Users]'))
    PRINT '✓ Індекс IX_Users_Email існує';
ELSE
    PRINT '✗ Індекс IX_Users_Email НЕ існує';

IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_Declarations_UserId' AND object_id = OBJECT_ID(N'[dbo].[Declarations]'))
    PRINT '✓ Індекс IX_Declarations_UserId існує';
ELSE
    PRINT '✗ Індекс IX_Declarations_UserId НЕ існує';

PRINT '========================================';
PRINT 'Структура бази даних готова!';
PRINT '========================================';
GO

