/*
    crear-cicanalyticsDB.sql
    ------------------------
    Crea la BD cicanalyticsDB (si no existe) y le aplica todas las migraciones
    de EF del proyecto (18, hasta AgregarSolicitudesYNotificaciones).

    Es idempotente: cada migración se salta si ya está en __EFMigrationsHistory,
    así que se puede ejecutar varias veces, sobre una BD vacía o una a medias.
    Cada migración va en su propia transacción: si una falla, se deshace solo esa.

    Uso (SSMS conectado al servidor con F5, o):
        sqlcmd -S 192.168.60.30 -U sa -P <clave> -C -I -i backend/DashboardApi/Scripts/crear-cicanalyticsDB.sql

    Prueba local (crea una cicanalyticsDB aparte, no toca DashboardDb):
        sqlcmd -S localhost -E -C -I -i backend/DashboardApi/Scripts/crear-cicanalyticsDB.sql

    -I es obligatorio con sqlcmd: activa QUOTED_IDENTIFIER, requerido por la
    columna computada de PhysicalChemistries. En SSMS ya viene activado.

    Cuando haya migraciones nuevas, regenerar la sección MIGRACIONES con
    (desde backend/DashboardApi):
        dotnet ef migrations script --idempotent -o migraciones.sql
    y reemplazar todo lo que está debajo de esa marca.
*/

-- -------------------------------------------- PRUEBA LOCAL
-- Crea la BD cicanalyticsDB (si no existe) y le aplica todas las migraciones
--   de EF del proyecto (18, hasta AgregarSolicitudesYNotificaciones).
--Uso (SSMS conectado al servidor con F5, o):
-- sqlcmd -S 192.168.60.30 -U sa -P <clave> -C -I -i backend/DashboardApi/Scripts/crear-cicanalyticsDB.sql

-- Prueba local (crea una cicanalyticsDB aparte, no toca DashboardDb):
-- sqlcmd -S localhost -E -C -I -i backend/DashboardApi/Scripts/crear-cicanalyticsDB.sql

--    -I es obligatorio con sqlcmd: activa QUOTED_IDENTIFIER, requerido por la
--    columna computada de PhysicalChemistries. En SSMS ya viene activado.

--    Cuando haya migraciones nuevas, regenerar la sección MIGRACIONES con
--    (desde backend/DashboardApi):
--        dotnet ef migrations script --idempotent -o migraciones.sql
--    y reemplazar todo lo que está debajo de esa marca.

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID('cicanalyticsDB') IS NULL
BEGIN
    PRINT 'Creando BD cicanalyticsDB...';
    CREATE DATABASE [cicanalyticsDB];
END
GO

USE [cicanalyticsDB];
GO

-- ===== MIGRACIONES (generado con dotnet ef, no editar a mano) =====

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE TABLE [Companies] (
        [Id] bigint NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Companies] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE TABLE [Tanks] (
        [Id] bigint NOT NULL IDENTITY,
        [Name] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Tanks] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE TABLE [Uploads] (
        [Id] int NOT NULL IDENTITY,
        [LoteId] uniqueidentifier NOT NULL,
        [FileName] nvarchar(max) NOT NULL,
        [UploadedAt] datetime2 NOT NULL,
        [DateRanges] nvarchar(max) NULL,
        CONSTRAINT [PK_Uploads] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE TABLE [Measurements] (
        [Id] bigint NOT NULL IDENTITY,
        [CompanyId] bigint NOT NULL,
        [TankId] bigint NOT NULL,
        [Date] datetime2 NOT NULL,
        [BSR_planct] decimal(18,4) NULL,
        [BPA_planct] decimal(18,4) NULL,
        [BHT_planct] decimal(18,4) NULL,
        [BAnT_planct] decimal(18,4) NULL,
        [Biocida_percent] decimal(18,4) NULL,
        [THPS_percent] decimal(18,4) NULL,
        [Sampling_Point] nvarchar(max) NOT NULL,
        [Injection_date] datetime2 NULL,
        [Residual_THPS] decimal(18,4) NULL,
        [Last_Biocida_Injection] decimal(18,4) NULL,
        [GSV_bls] decimal(18,4) NULL,
        [Estimated_FWV] decimal(18,4) NULL,
        [Reported_FWV] decimal(18,4) NULL,
        [Calculated_FWV] decimal(18,4) NULL,
        [Increased_FWV] decimal(18,4) NULL,
        [API] decimal(18,4) NULL,
        [Scheduled_Dose] decimal(18,4) NULL,
        [Actual_Injected_Dose] decimal(18,4) NULL,
        [Programmed_volume] decimal(18,4) NULL,
        [Actual_volume] decimal(18,4) NULL,
        [Standard_Sampling_Type] nvarchar(max) NOT NULL,
        [Category_Nace] nvarchar(max) NOT NULL,
        [Level_Alarm] nvarchar(max) NOT NULL,
        [UploadId] int NOT NULL,
        CONSTRAINT [PK_Measurements] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Measurements_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [Companies] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Measurements_Tanks_TankId] FOREIGN KEY ([TankId]) REFERENCES [Tanks] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Measurements_Uploads_UploadId] FOREIGN KEY ([UploadId]) REFERENCES [Uploads] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE TABLE [PhysicalChemistries] (
        [Id] bigint NOT NULL IDENTITY,
        [MeasurementId] bigint NOT NULL,
        [Temperature_C] decimal(18,4) NULL,
        [H2S_mgL] decimal(18,4) NULL,
        [pH] decimal(18,4) NULL,
        [Conductivity_uScm] decimal(18,4) NULL,
        [Alkalinity_mgL] decimal(18,4) NULL,
        [calcium_mgL] decimal(18,4) NULL,
        [BSW_percent] decimal(18,4) NULL,
        [General_Corrosion_Rate_ppm] decimal(18,4) NULL,
        [Maximum_Sting_Speed_ppm] decimal(18,4) NULL,
        CONSTRAINT [PK_PhysicalChemistries] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PhysicalChemistries_Measurements_MeasurementId] FOREIGN KEY ([MeasurementId]) REFERENCES [Measurements] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE INDEX [IX_Measurements_CompanyId_TankId_Date] ON [Measurements] ([CompanyId], [TankId], [Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE INDEX [IX_Measurements_TankId] ON [Measurements] ([TankId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE INDEX [IX_Measurements_UploadId] ON [Measurements] ([UploadId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    CREATE INDEX [IX_PhysicalChemistries_MeasurementId] ON [PhysicalChemistries] ([MeasurementId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260810225422_EstructuraInicial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260810225422_EstructuraInicial', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    EXEC sp_rename N'[Measurements].[Actual_volume]', N'Real_Volume', N'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE TABLE [TargetScenarios] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_TargetScenarios] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE TABLE [TankMonthlyTargets] (
        [Id] bigint NOT NULL IDENTITY,
        [CompanyId] bigint NOT NULL,
        [TankId] bigint NOT NULL,
        [ScenarioId] int NOT NULL,
        [Period] date NOT NULL,
        [EstimatedWaterMin_bbl] decimal(18,4) NULL,
        [EstimatedWaterMax_bbl] decimal(18,4) NULL,
        [Periodicity_BatchesPerMonth] int NULL,
        [Dose_ppm] decimal(18,4) NULL,
        [EstimatedGallons_Month] decimal(18,4) NULL,
        [Tolerance_percent] decimal(18,4) NULL,
        CONSTRAINT [PK_TankMonthlyTargets] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TankMonthlyTargets_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [Companies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TankMonthlyTargets_Tanks_TankId] FOREIGN KEY ([TankId]) REFERENCES [Tanks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TankMonthlyTargets_TargetScenarios_ScenarioId] FOREIGN KEY ([ScenarioId]) REFERENCES [TargetScenarios] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TankMonthlyTargets_CompanyId_TankId_ScenarioId_Period] ON [TankMonthlyTargets] ([CompanyId], [TankId], [ScenarioId], [Period]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE INDEX [IX_TankMonthlyTargets_ScenarioId] ON [TankMonthlyTargets] ([ScenarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE INDEX [IX_TankMonthlyTargets_TankId] ON [TankMonthlyTargets] ([TankId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TargetScenarios_Name] ON [TargetScenarios] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909212936_AgregarMetasMensualesTanque'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260909212936_AgregarMetasMensualesTanque', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260909224658_AddTankMonthlyTargets'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260909224658_AddTankMonthlyTargets', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910044531_CrearLimitsValue'
)
BEGIN
    CREATE TABLE [Limits_Values] (
        [Id] bigint NOT NULL IDENTITY,
        [VariableName] nvarchar(max) NOT NULL,
        [MinValue] decimal(18,4) NULL,
        [MaxValue] decimal(18,4) NULL,
        [DateRegistered] datetime2 NOT NULL,
        CONSTRAINT [PK_Limits_Values] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910044531_CrearLimitsValue'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910044531_CrearLimitsValue', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910052942_Limits'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910052942_Limits', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DELETE FROM [PhysicalChemistries];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DELETE FROM [Measurements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DELETE FROM [Uploads];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DBCC CHECKIDENT ('[PhysicalChemistries]', RESEED, 0) WITH NO_INFOMSGS;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DBCC CHECKIDENT ('[Measurements]', RESEED, 0) WITH NO_INFOMSGS;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DBCC CHECKIDENT ('[Uploads]', RESEED, 0) WITH NO_INFOMSGS;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    DROP TABLE [TankMonthlyTargets];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    ALTER TABLE [Measurements] ADD [RowHash] binary(32) NOT NULL DEFAULT 0x;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE TABLE [MeasurementTargetSamples] (
        [Id] bigint NOT NULL IDENTITY,
        [MeasurementId] bigint NOT NULL,
        [TankId] bigint NOT NULL,
        [CompanyId] bigint NOT NULL,
        [Date] datetime2 NOT NULL,
        [WaterContractualMin_bbl] decimal(18,4) NULL,
        [WaterContractualMax_bbl] decimal(18,4) NULL,
        [PeriodicityContractual] decimal(18,4) NULL,
        [DoseContractual_ppm] decimal(18,4) NULL,
        [GallonsContractual_Month] decimal(18,4) NULL,
        [WaterBaseline_bbl] decimal(18,4) NULL,
        [PeriodicityBaseline] decimal(18,4) NULL,
        [DoseBaseline_ppm] decimal(18,4) NULL,
        [GallonsBaseline_Month] decimal(18,4) NULL,
        [WaterActual_bbl] decimal(18,4) NULL,
        [DoseActual_ppm] decimal(18,4) NULL,
        [GallonsActual_Month] decimal(18,4) NULL,
        [NominalCapacity_bbl] decimal(18,4) NULL,
        [FluidType] nvarchar(200) NULL,
        CONSTRAINT [PK_MeasurementTargetSamples] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MeasurementTargetSamples_Measurements_MeasurementId] FOREIGN KEY ([MeasurementId]) REFERENCES [Measurements] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE TABLE [TankProfilePeriods] (
        [Id] bigint NOT NULL IDENTITY,
        [TankId] bigint NOT NULL,
        [ValidFrom] date NOT NULL,
        [ValidTo] date NULL,
        [NominalCapacity_bbl] decimal(18,4) NULL,
        [FluidType] nvarchar(200) NULL,
        CONSTRAINT [PK_TankProfilePeriods] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TankProfilePeriods_Tanks_TankId] FOREIGN KEY ([TankId]) REFERENCES [Tanks] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE TABLE [TankTargetPeriods] (
        [Id] bigint NOT NULL IDENTITY,
        [CompanyId] bigint NOT NULL,
        [TankId] bigint NOT NULL,
        [ScenarioId] int NOT NULL,
        [ValidFrom] date NOT NULL,
        [ValidTo] date NULL,
        [EstimatedWaterMin_bbl] decimal(18,4) NULL,
        [EstimatedWaterMax_bbl] decimal(18,4) NULL,
        [Periodicity_BatchesPerMonth] int NULL,
        [Dose_ppm] decimal(18,4) NULL,
        [EstimatedGallons_Month] decimal(18,4) NULL,
        CONSTRAINT [PK_TankTargetPeriods] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TankTargetPeriods_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [Companies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TankTargetPeriods_Tanks_TankId] FOREIGN KEY ([TankId]) REFERENCES [Tanks] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TankTargetPeriods_TargetScenarios_ScenarioId] FOREIGN KEY ([ScenarioId]) REFERENCES [TargetScenarios] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Measurements_RowHash] ON [Measurements] ([RowHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MeasurementTargetSamples_MeasurementId] ON [MeasurementTargetSamples] ([MeasurementId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE INDEX [IX_MeasurementTargetSamples_TankId_Date] ON [MeasurementTargetSamples] ([TankId], [Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TankProfilePeriods_TankId_ValidFrom] ON [TankProfilePeriods] ([TankId], [ValidFrom]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TankTargetPeriods_CompanyId_TankId_ScenarioId_ValidFrom] ON [TankTargetPeriods] ([CompanyId], [TankId], [ScenarioId], [ValidFrom]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE INDEX [IX_TankTargetPeriods_ScenarioId] ON [TankTargetPeriods] ([ScenarioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    CREATE INDEX [IX_TankTargetPeriods_TankId] ON [TankTargetPeriods] ([TankId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910181907_ReestructurarMetasComoPeriodos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910181907_ReestructurarMetasComoPeriodos', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    DROP TABLE [MeasurementTargetSamples];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    DROP TABLE [TankProfilePeriods];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    DROP INDEX [IX_Measurements_RowHash] ON [Measurements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'RowHash');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [RowHash];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    ALTER TABLE [TankTargetPeriods] ADD [FluidType] nvarchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    ALTER TABLE [TankTargetPeriods] ADD [NominalCapacity_bbl] decimal(18,4) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910185637_SimplificarTargetPeriods'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910185637_SimplificarTargetPeriods', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910213214_LimitarTextoMeasurement'
)
BEGIN
    DECLARE @var1 sysname;
    SELECT @var1 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Standard_Sampling_Type');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var1 + '];');
    ALTER TABLE [Measurements] ALTER COLUMN [Standard_Sampling_Type] nvarchar(30) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910213214_LimitarTextoMeasurement'
)
BEGIN
    DECLARE @var2 sysname;
    SELECT @var2 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Sampling_Point');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var2 + '];');
    ALTER TABLE [Measurements] ALTER COLUMN [Sampling_Point] nvarchar(30) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910213214_LimitarTextoMeasurement'
)
BEGIN
    DECLARE @var3 sysname;
    SELECT @var3 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Level_Alarm');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var3 + '];');
    ALTER TABLE [Measurements] ALTER COLUMN [Level_Alarm] nvarchar(30) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910213214_LimitarTextoMeasurement'
)
BEGIN
    DECLARE @var4 sysname;
    SELECT @var4 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Category_Nace');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var4 + '];');
    ALTER TABLE [Measurements] ALTER COLUMN [Category_Nace] nvarchar(30) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910213214_LimitarTextoMeasurement'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910213214_LimitarTextoMeasurement', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    ALTER TABLE [Measurements] DROP CONSTRAINT [FK_Measurements_Companies_CompanyId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    ALTER TABLE [Measurements] DROP CONSTRAINT [FK_Measurements_Tanks_TankId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    ALTER TABLE [Measurements] DROP CONSTRAINT [FK_Measurements_Uploads_UploadId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DROP INDEX [IX_Measurements_CompanyId_TankId_Date] ON [Measurements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DROP INDEX [IX_Measurements_TankId] ON [Measurements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DROP INDEX [IX_Measurements_UploadId] ON [Measurements];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var5 sysname;
    SELECT @var5 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'API');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var5 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [API];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var6 sysname;
    SELECT @var6 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Actual_Injected_Dose');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var6 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Actual_Injected_Dose];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var7 sysname;
    SELECT @var7 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Calculated_FWV');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var7 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Calculated_FWV];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var8 sysname;
    SELECT @var8 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Category_Nace');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var8 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Category_Nace];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var9 sysname;
    SELECT @var9 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'CompanyId');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var9 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [CompanyId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var10 sysname;
    SELECT @var10 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Date');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var10 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Date];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var11 sysname;
    SELECT @var11 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Estimated_FWV');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var11 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Estimated_FWV];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var12 sysname;
    SELECT @var12 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'GSV_bls');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var12 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [GSV_bls];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var13 sysname;
    SELECT @var13 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Increased_FWV');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var13 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Increased_FWV];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var14 sysname;
    SELECT @var14 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Injection_date');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var14 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Injection_date];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var15 sysname;
    SELECT @var15 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Last_Biocida_Injection');
    IF @var15 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var15 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Last_Biocida_Injection];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var16 sysname;
    SELECT @var16 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Level_Alarm');
    IF @var16 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var16 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Level_Alarm];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var17 sysname;
    SELECT @var17 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Programmed_volume');
    IF @var17 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var17 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Programmed_volume];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var18 sysname;
    SELECT @var18 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Real_Volume');
    IF @var18 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var18 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Real_Volume];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var19 sysname;
    SELECT @var19 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Reported_FWV');
    IF @var19 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var19 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Reported_FWV];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var20 sysname;
    SELECT @var20 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Scheduled_Dose');
    IF @var20 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var20 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [Scheduled_Dose];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var21 sysname;
    SELECT @var21 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'UploadId');
    IF @var21 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var21 + '];');
    ALTER TABLE [Measurements] DROP COLUMN [UploadId];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    EXEC sp_rename N'[Measurements].[TankId]', N'OperationId', N'COLUMN';
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    DECLARE @var22 sysname;
    SELECT @var22 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Measurements]') AND [c].[name] = N'Sampling_Point');
    IF @var22 IS NOT NULL EXEC(N'ALTER TABLE [Measurements] DROP CONSTRAINT [' + @var22 + '];');
    ALTER TABLE [Measurements] ALTER COLUMN [Sampling_Point] nvarchar(10) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    CREATE TABLE [TankDailyOperations] (
        [Id] bigint NOT NULL IDENTITY,
        [CompanyId] bigint NOT NULL,
        [TankId] bigint NOT NULL,
        [Date] datetime2 NOT NULL,
        [Injection_date] datetime2 NULL,
        [Last_Biocida_Injection] decimal(18,4) NULL,
        [Scheduled_Dose] decimal(18,4) NULL,
        [Actual_Injected_Dose] decimal(18,4) NULL,
        [Programmed_volume] decimal(18,4) NULL,
        [Real_Volume] decimal(18,4) NULL,
        [GSV_bls] decimal(18,4) NULL,
        [API] decimal(18,4) NULL,
        [Estimated_FWV] decimal(18,4) NULL,
        [Reported_FWV] decimal(18,4) NULL,
        [Calculated_FWV] decimal(18,4) NULL,
        [Increased_FWV] decimal(18,4) NULL,
        [Category_Nace] nvarchar(30) NOT NULL,
        [Level_Alarm] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_TankDailyOperations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TankDailyOperations_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [Companies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TankDailyOperations_Tanks_TankId] FOREIGN KEY ([TankId]) REFERENCES [Tanks] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Measurements_OperationId_Sampling_Point] ON [Measurements] ([OperationId], [Sampling_Point]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TankDailyOperations_CompanyId_TankId_Date] ON [TankDailyOperations] ([CompanyId], [TankId], [Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    CREATE INDEX [IX_TankDailyOperations_TankId] ON [TankDailyOperations] ([TankId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    ALTER TABLE [Measurements] ADD CONSTRAINT [FK_Measurements_TankDailyOperations_OperationId] FOREIGN KEY ([OperationId]) REFERENCES [TankDailyOperations] ([Id]) ON DELETE CASCADE;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260910225645_ReestructurarMeasurementsYOperaciones'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260910225645_ReestructurarMeasurementsYOperaciones', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911202549_MoverCapacidadYFluidoATanks'
)
BEGIN
    DECLARE @var23 sysname;
    SELECT @var23 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TankTargetPeriods]') AND [c].[name] = N'FluidType');
    IF @var23 IS NOT NULL EXEC(N'ALTER TABLE [TankTargetPeriods] DROP CONSTRAINT [' + @var23 + '];');
    ALTER TABLE [TankTargetPeriods] DROP COLUMN [FluidType];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911202549_MoverCapacidadYFluidoATanks'
)
BEGIN
    DECLARE @var24 sysname;
    SELECT @var24 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TankTargetPeriods]') AND [c].[name] = N'NominalCapacity_bbl');
    IF @var24 IS NOT NULL EXEC(N'ALTER TABLE [TankTargetPeriods] DROP CONSTRAINT [' + @var24 + '];');
    ALTER TABLE [TankTargetPeriods] DROP COLUMN [NominalCapacity_bbl];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911202549_MoverCapacidadYFluidoATanks'
)
BEGIN
    ALTER TABLE [Tanks] ADD [FluidType] nvarchar(200) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911202549_MoverCapacidadYFluidoATanks'
)
BEGIN
    ALTER TABLE [Tanks] ADD [NominalCapacity_bbl] decimal(18,4) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911202549_MoverCapacidadYFluidoATanks'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260911202549_MoverCapacidadYFluidoATanks', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911215001_EliminarLevelAlarmYCalcularCategoryNace'
)
BEGIN
    DECLARE @var25 sysname;
    SELECT @var25 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TankDailyOperations]') AND [c].[name] = N'Category_Nace');
    IF @var25 IS NOT NULL EXEC(N'ALTER TABLE [TankDailyOperations] DROP CONSTRAINT [' + @var25 + '];');
    ALTER TABLE [TankDailyOperations] DROP COLUMN [Category_Nace];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911215001_EliminarLevelAlarmYCalcularCategoryNace'
)
BEGIN
    DECLARE @var26 sysname;
    SELECT @var26 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[TankDailyOperations]') AND [c].[name] = N'Level_Alarm');
    IF @var26 IS NOT NULL EXEC(N'ALTER TABLE [TankDailyOperations] DROP CONSTRAINT [' + @var26 + '];');
    ALTER TABLE [TankDailyOperations] DROP COLUMN [Level_Alarm];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911215001_EliminarLevelAlarmYCalcularCategoryNace'
)
BEGIN
    EXEC(N'ALTER TABLE [PhysicalChemistries] ADD [Category_Nace] AS CASE WHEN [General_Corrosion_Rate_ppm] IS NULL THEN NULL WHEN [General_Corrosion_Rate_ppm] < 0.025 THEN ''BAJA'' WHEN [General_Corrosion_Rate_ppm] <= 0.12 THEN ''MODERADA'' WHEN [General_Corrosion_Rate_ppm] <= 0.25 THEN ''ALTA'' ELSE ''SEVERA'' END PERSISTED');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260911215001_EliminarLevelAlarmYCalcularCategoryNace'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260911215001_EliminarLevelAlarmYCalcularCategoryNace', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008214502_AgregarEstacionYVelCorrosionElectroquimica'
)
BEGIN
    DECLARE @var27 sysname;
    SELECT @var27 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PhysicalChemistries]') AND [c].[name] = N'Category_Nace');
    IF @var27 IS NOT NULL EXEC(N'ALTER TABLE [PhysicalChemistries] DROP CONSTRAINT [' + @var27 + '];');
    ALTER TABLE [PhysicalChemistries] DROP COLUMN [Category_Nace];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008214502_AgregarEstacionYVelCorrosionElectroquimica'
)
BEGIN
    ALTER TABLE [TankDailyOperations] ADD [Station] nvarchar(100) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008214502_AgregarEstacionYVelCorrosionElectroquimica'
)
BEGIN
    ALTER TABLE [PhysicalChemistries] ADD [electrochemical_corrosion_rate] decimal(18,4) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008214502_AgregarEstacionYVelCorrosionElectroquimica'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008214502_AgregarEstacionYVelCorrosionElectroquimica', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE TABLE [Roles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(50) NOT NULL,
        [Description] nvarchar(200) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        CONSTRAINT [PK_Roles] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] bigint NOT NULL IDENTITY,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Email] nvarchar(150) NOT NULL,
        [CompanyId] bigint NOT NULL,
        [RoleId] int NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [LastAccessAt] datetime2 NULL,
        [CreatedBy] nvarchar(150) NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Users_Companies_CompanyId] FOREIGN KEY ([CompanyId]) REFERENCES [Companies] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Users_Roles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [Roles] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] ON;
    EXEC(N'INSERT INTO [Roles] ([Id], [Description], [IsActive], [Name])
    VALUES (1, NULL, CAST(1 AS bit), N''Admin''),
    (2, NULL, CAST(1 AS bit), N''Operador''),
    (3, NULL, CAST(1 AS bit), N''Solo lectura'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Roles]'))
        SET IDENTITY_INSERT [Roles] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Roles_Name] ON [Roles] ([Name]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE INDEX [IX_Users_CompanyId] ON [Users] ([CompanyId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Users_Email] ON [Users] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    CREATE INDEX [IX_Users_RoleId] ON [Users] ([RoleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130185110_AgregarUsuariosYRoles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130185110_AgregarUsuariosYRoles', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130204510_AgregarInvitacionesUsuario'
)
BEGIN
    CREATE TABLE [UserInvitations] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CreatedBy] nvarchar(150) NULL,
        CONSTRAINT [PK_UserInvitations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserInvitations_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130204510_AgregarInvitacionesUsuario'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserInvitations_TokenHash] ON [UserInvitations] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130204510_AgregarInvitacionesUsuario'
)
BEGIN
    CREATE INDEX [IX_UserInvitations_UserId] ON [UserInvitations] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130204510_AgregarInvitacionesUsuario'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130204510_AgregarInvitacionesUsuario', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    DECLARE @var28 sysname;
    SELECT @var28 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Limits_Values]') AND [c].[name] = N'VariableName');
    IF @var28 IS NOT NULL EXEC(N'ALTER TABLE [Limits_Values] DROP CONSTRAINT [' + @var28 + '];');
    ALTER TABLE [Limits_Values] ALTER COLUMN [VariableName] nvarchar(100) NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    ALTER TABLE [Limits_Values] ADD [VariableKey] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'DateRegistered', N'MaxValue', N'MinValue', N'VariableKey', N'VariableName') AND [object_id] = OBJECT_ID(N'[Limits_Values]'))
        SET IDENTITY_INSERT [Limits_Values] ON;
    EXEC(N'INSERT INTO [Limits_Values] ([Id], [DateRegistered], [MaxValue], [MinValue], [VariableKey], [VariableName])
    VALUES (CAST(1 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 35.0, -35.0, N''temperatureC'', N''Temperatura''),
    (CAST(2 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 0.5, 0.0, N''h2S'', N''H2S''),
    (CAST(3 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 7.5, 5.0, N''ph'', N''pH''),
    (CAST(4 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 5000.0, 0.0, N''conductivity'', N''Conductividad''),
    (CAST(5 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 500.0, 0.0, N''alkalinity'', N''Alcalinidad''),
    (CAST(6 AS bigint), ''2026-12-16T12:00:00.0000000Z'', 150.0, 0.0, N''calcium'', N''Calcio'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'DateRegistered', N'MaxValue', N'MinValue', N'VariableKey', N'VariableName') AND [object_id] = OBJECT_ID(N'[Limits_Values]'))
        SET IDENTITY_INSERT [Limits_Values] OFF;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Limits_Values_VariableKey] ON [Limits_Values] ([VariableKey]) WHERE [VariableKey] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Limits_Values_VariableName] ON [Limits_Values] ([VariableName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216193551_LimitesOperacionales'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216193551_LimitesOperacionales', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222185212_AgregarHistorialAccesos'
)
BEGIN
    CREATE TABLE [UserAccessLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [AccessedAt] datetime2 NOT NULL,
        [IpAddress] nvarchar(45) NULL,
        [UserAgent] nvarchar(512) NULL,
        CONSTRAINT [PK_UserAccessLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserAccessLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222185212_AgregarHistorialAccesos'
)
BEGIN
    CREATE INDEX [IX_UserAccessLogs_UserId_AccessedAt] ON [UserAccessLogs] ([UserId], [AccessedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222185212_AgregarHistorialAccesos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222185212_AgregarHistorialAccesos', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222192539_AgregarRecuperacionContrasena'
)
BEGIN
    CREATE TABLE [PasswordResetTokens] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [TokenHash] nvarchar(64) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [UsedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [RequestedFromIp] nvarchar(45) NULL,
        CONSTRAINT [PK_PasswordResetTokens] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PasswordResetTokens_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222192539_AgregarRecuperacionContrasena'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PasswordResetTokens_TokenHash] ON [PasswordResetTokens] ([TokenHash]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222192539_AgregarRecuperacionContrasena'
)
BEGIN
    CREATE INDEX [IX_PasswordResetTokens_UserId_CreatedAt] ON [PasswordResetTokens] ([UserId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222192539_AgregarRecuperacionContrasena'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222192539_AgregarRecuperacionContrasena', N'8.0.6');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE TABLE [DataChangeRequests] (
        [Id] bigint NOT NULL IDENTITY,
        [RequestedByUserId] bigint NOT NULL,
        [RequestedAt] datetime2 NOT NULL,
        [FileName] nvarchar(260) NOT NULL,
        [FileContent] varbinary(max) NOT NULL,
        [Summary] nvarchar(300) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [ReviewedByUserId] bigint NULL,
        [ReviewedAt] datetime2 NULL,
        [ReviewComment] nvarchar(500) NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DataChangeRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DataChangeRequests_Users_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DataChangeRequests_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] bigint NOT NULL,
        [Message] nvarchar(500) NOT NULL,
        [DataChangeRequestId] bigint NULL,
        [CreatedAt] datetime2 NOT NULL,
        [ReadAt] datetime2 NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notifications_DataChangeRequests_DataChangeRequestId] FOREIGN KEY ([DataChangeRequestId]) REFERENCES [DataChangeRequests] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Notifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE INDEX [IX_DataChangeRequests_RequestedByUserId] ON [DataChangeRequests] ([RequestedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE INDEX [IX_DataChangeRequests_ReviewedByUserId] ON [DataChangeRequests] ([ReviewedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE INDEX [IX_DataChangeRequests_Status] ON [DataChangeRequests] ([Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE INDEX [IX_Notifications_DataChangeRequestId] ON [Notifications] ([DataChangeRequestId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_CreatedAt] ON [Notifications] ([UserId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181011_AgregarSolicitudesYNotificaciones'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224181011_AgregarSolicitudesYNotificaciones', N'8.0.6');
END;
GO

COMMIT;
GO

