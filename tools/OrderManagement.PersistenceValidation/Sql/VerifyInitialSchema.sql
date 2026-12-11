/* OrderManagement physical schema verification — Phase 09.3.2
   Baseline: bb11d73979d6bccb63c01554cb8ee3ecbc579f16
   Migration: 20261210193112_InitialCreate (EF Core 10.0.15)
   Run as one batch in SSMS, connected to the intended development database.
   Reads catalog metadata and migration history only. Table variables are local.
   No application data writes, DDL, migration execution or automatic repairs.
   Run with database metadata visibility and SELECT on migration history.
   REVIEW means manual comparison is required; it is not a passing assertion.
*/
USE [OrderManagement];

SET NOCOUNT ON;
IF DB_NAME() COLLATE Latin1_General_100_BIN2 <> N'OrderManagement'
    THROW 51000, 'Connect to the intended OrderManagement development database first.', 1;
IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
    THROW 51001, 'Database VIEW DEFINITION permission is required for complete metadata visibility.', 1;

SELECT SERVERPROPERTY('ServerName') AS ServerName, DB_NAME() AS DatabaseName,
       SERVERPROPERTY('ProductVersion') AS SqlServerVersion;

DECLARE @Results TABLE (
    Area nvarchar(50), ObjectName nvarchar(300), Result varchar(6),
    Expected nvarchar(max), Actual nvarchar(max)
);
DECLARE @Tables TABLE (SchemaName sysname, TableName sysname);
INSERT @Tables VALUES (N'dbo',N'Orders'),(N'dbo',N'OrderItems'),(N'dbo',N'__EFMigrationsHistory');
DECLARE @ActualTables TABLE (SchemaName sysname, TableName sysname, ObjectId int);
INSERT @ActualTables
SELECT s.name,t.name,t.object_id FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
WHERE t.is_ms_shipped=0;
INSERT @Results
SELECT N'Tables', CONCAT(COALESCE(e.SchemaName,a.SchemaName),N'.',COALESCE(e.TableName,a.TableName)),
       CASE WHEN e.TableName IS NOT NULL AND a.TableName IS NOT NULL THEN 'PASS' ELSE 'FAIL' END,
       CASE WHEN e.TableName IS NULL THEN N'Not present' ELSE N'Present' END,
       CASE WHEN a.TableName IS NULL THEN N'Missing' ELSE N'Present' END
FROM @Tables e FULL JOIN @ActualTables a ON e.SchemaName=a.SchemaName AND e.TableName=a.TableName;

-- All expected physical columns, including the EF migration-history table.
-- Length is in bytes, so nvarchar(150) = 300; rowversion appears as timestamp.
DECLARE @Columns TABLE (TableName sysname, ColumnName sysname, TypeName sysname,
    ByteLength smallint, ExpectedPrecision tinyint NULL, ExpectedScale tinyint NULL);
INSERT @Columns VALUES
(N'Orders',N'Id',N'uniqueidentifier',16,NULL,NULL),
(N'Orders',N'CustomerId',N'uniqueidentifier',16,NULL,NULL),
(N'Orders',N'Currency',N'char',3,NULL,NULL),
(N'Orders',N'Status',N'int',4,NULL,NULL),
(N'Orders',N'CreatedAtUtc',N'datetimeoffset',10,NULL,7),
(N'Orders',N'UpdatedAtUtc',N'datetimeoffset',10,NULL,7),
(N'Orders',N'RowVersion',N'timestamp',8,NULL,NULL),
(N'OrderItems',N'Id',N'uniqueidentifier',16,NULL,NULL),
(N'OrderItems',N'OrderId',N'uniqueidentifier',16,NULL,NULL),
(N'OrderItems',N'ProductId',N'uniqueidentifier',16,NULL,NULL),
(N'OrderItems',N'Quantity',N'int',4,NULL,NULL),
(N'OrderItems',N'UnitPriceAmount',N'decimal',9,19,4),
(N'OrderItems',N'UnitPriceCurrency',N'char',3,NULL,NULL),
(N'__EFMigrationsHistory',N'MigrationId',N'nvarchar',300,NULL,NULL),
(N'__EFMigrationsHistory',N'ProductVersion',N'nvarchar',64,NULL,NULL);

;WITH ActualColumns AS (
    SELECT a.TableName,c.name AS ColumnName, ty.name AS TypeName,
           c.max_length,c.precision,c.scale,c.is_nullable,c.is_identity,c.is_computed,
           c.default_object_id,c.rule_object_id,c.generated_always_type,c.is_hidden,
           ty.is_user_defined,dc.definition AS DefaultDefinition
    FROM @ActualTables a JOIN @Tables e ON e.SchemaName=a.SchemaName AND e.TableName=a.TableName
    JOIN sys.columns c ON c.object_id=a.ObjectId
    JOIN sys.types ty ON ty.user_type_id=c.user_type_id
    LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
)
INSERT @Results
SELECT N'Columns', CONCAT(N'dbo.',COALESCE(e.TableName,a.TableName),N'.',COALESCE(e.ColumnName,a.ColumnName)),
    CASE WHEN e.ColumnName IS NOT NULL AND a.ColumnName IS NOT NULL
        AND a.TypeName=e.TypeName AND a.max_length=e.ByteLength
        AND (e.ExpectedPrecision IS NULL OR a.precision=e.ExpectedPrecision)
        AND (e.ExpectedScale IS NULL OR a.scale=e.ExpectedScale)
        AND a.is_nullable=0 AND a.is_identity=0 AND a.is_computed=0
        AND a.default_object_id=0 AND a.rule_object_id=0 AND a.generated_always_type=0
        AND a.is_hidden=0 AND a.is_user_defined=0 THEN 'PASS' ELSE 'FAIL' END,
    CASE WHEN e.ColumnName IS NULL THEN N'Not present' ELSE CONCAT(e.TypeName,N'; bytes=',e.ByteLength,
        CASE WHEN e.ExpectedPrecision IS NOT NULL THEN CONCAT(N'; precision=',e.ExpectedPrecision) ELSE N'' END,
        CASE WHEN e.ExpectedScale IS NOT NULL THEN CONCAT(N'; scale=',e.ExpectedScale) ELSE N'' END,
        N'; NOT NULL; no identity, computed expression, default or special generation flag') END,
    CASE WHEN a.ColumnName IS NULL THEN N'Missing' ELSE CONCAT(a.TypeName,N'; bytes=',a.max_length,
        N'; precision=',a.precision,N'; scale=',a.scale,N'; nullable=',a.is_nullable,N'; identity=',a.is_identity,
        N'; computed=',a.is_computed,N'; default=',COALESCE(a.DefaultDefinition,CONVERT(nvarchar(20),a.default_object_id)),
        N'; rule=',a.rule_object_id,N'; generated_always=',a.generated_always_type,N'; hidden=',a.is_hidden,
        N'; user_defined=',a.is_user_defined) END
FROM @Columns e FULL JOIN ActualColumns a ON a.TableName=e.TableName AND a.ColumnName=e.ColumnName;

-- Index key definitions. Clustering is not a Domain invariant; record actual type.
DECLARE @Indexes TABLE (TableName sysname, IndexName sysname, IsUnique bit, IsPrimaryKey bit, KeyColumns nvarchar(300));
INSERT @Indexes VALUES
(N'Orders',N'PK_Orders',1,1,N'Id ASC'),
(N'Orders',N'IX_Orders_CustomerId',0,0,N'CustomerId ASC'),
(N'OrderItems',N'PK_OrderItems',1,1,N'Id ASC'),
(N'OrderItems',N'UX_OrderItems_OrderId_ProductId',1,0,N'OrderId ASC, ProductId ASC'),
(N'__EFMigrationsHistory',N'PK___EFMigrationsHistory',1,1,N'MigrationId ASC');
;WITH ActualIndexes AS (
    SELECT a.TableName,i.name AS IndexName,i.is_unique,i.is_primary_key,i.type,i.type_desc,
           i.is_disabled,i.is_hypothetical,i.has_filter,i.ignore_dup_key,i.is_unique_constraint,
           kc.name AS ConstraintName,
           keys.KeyColumns,inc.IncludedCount
    FROM @ActualTables a JOIN @Tables e ON e.SchemaName=a.SchemaName AND e.TableName=a.TableName
    JOIN sys.indexes i ON i.object_id=a.ObjectId AND i.index_id>0
    LEFT JOIN sys.key_constraints kc ON kc.parent_object_id=i.object_id AND kc.unique_index_id=i.index_id
    OUTER APPLY (
        SELECT STRING_AGG(CONVERT(nvarchar(max),CONCAT(c.name,CASE WHEN ic.is_descending_key=1 THEN N' DESC' ELSE N' ASC' END)),N', ')
            WITHIN GROUP (ORDER BY ic.key_ordinal) AS KeyColumns
        FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
        WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
    ) keys
    OUTER APPLY (SELECT COUNT(*) AS IncludedCount FROM sys.index_columns ic
        WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.is_included_column=1) inc
)
INSERT @Results
SELECT N'Keys and indexes', CONCAT(N'dbo.',COALESCE(e.TableName,a.TableName),N'.',COALESCE(e.IndexName,a.IndexName)),
    CASE WHEN e.IndexName IS NOT NULL AND a.IndexName IS NOT NULL AND a.is_unique=e.IsUnique
        AND a.is_primary_key=e.IsPrimaryKey AND a.KeyColumns=e.KeyColumns AND a.type IN (1,2)
        AND a.is_disabled=0 AND a.is_hypothetical=0 AND a.has_filter=0 AND a.ignore_dup_key=0
        AND a.is_unique_constraint=0 AND a.IncludedCount=0
        AND ((e.IsPrimaryKey=1 AND a.ConstraintName=e.IndexName) OR (e.IsPrimaryKey=0 AND a.ConstraintName IS NULL))
        THEN 'PASS' ELSE 'FAIL' END,
    CASE WHEN e.IndexName IS NULL THEN N'Not present' ELSE CONCAT(e.KeyColumns,N'; unique=',e.IsUnique,N'; PK=',e.IsPrimaryKey,N'; enabled, unfiltered') END,
    CASE WHEN a.IndexName IS NULL THEN N'Missing' ELSE CONCAT(a.KeyColumns,N'; unique=',a.is_unique,N'; PK=',a.is_primary_key,
        N'; type=',a.type_desc,N'; constraint=',a.ConstraintName,N'; disabled=',a.is_disabled,N'; hypothetical=',a.is_hypothetical,
        N'; filtered=',a.has_filter,N'; ignore_dup_key=',a.ignore_dup_key,N'; unique_constraint=',a.is_unique_constraint,
        N'; includes=',a.IncludedCount) END
FROM @Indexes e FULL JOIN ActualIndexes a ON e.TableName=a.TableName AND e.IndexName=a.IndexName;

-- Exactly one FK involving application tables; check its complete column mapping.
DECLARE @ForeignKeys TABLE (ForeignKeyName sysname, Details nvarchar(max), IsExpected bit);
INSERT @ForeignKeys
SELECT fk.name, CONCAT(OBJECT_SCHEMA_NAME(fk.parent_object_id),N'.',OBJECT_NAME(fk.parent_object_id),N'.',pc.name,
    N' -> ',OBJECT_SCHEMA_NAME(fk.referenced_object_id),N'.',OBJECT_NAME(fk.referenced_object_id),N'.',rc.name,
    N'; delete=',fk.delete_referential_action_desc,N'; update=',fk.update_referential_action_desc,
    N'; disabled=',fk.is_disabled,N'; untrusted=',fk.is_not_trusted,N'; not_for_replication=',fk.is_not_for_replication),
    CASE WHEN fk.name=N'FK_OrderItems_Orders_OrderId' AND fk.parent_object_id=OBJECT_ID(N'dbo.OrderItems',N'U')
        AND fk.referenced_object_id=OBJECT_ID(N'dbo.Orders',N'U') AND pc.name=N'OrderId' AND rc.name=N'Id'
        AND fkc.constraint_column_id=1 AND pc.is_nullable=0 AND fk.delete_referential_action=1
        AND fk.update_referential_action=0 AND fk.is_disabled=0 AND fk.is_not_trusted=0 AND fk.is_not_for_replication=0
        THEN 1 ELSE 0 END
FROM sys.foreign_keys fk JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id=fk.object_id
JOIN sys.columns pc ON pc.object_id=fkc.parent_object_id AND pc.column_id=fkc.parent_column_id
JOIN sys.columns rc ON rc.object_id=fkc.referenced_object_id AND rc.column_id=fkc.referenced_column_id
WHERE fk.parent_object_id IN (OBJECT_ID(N'dbo.Orders'),OBJECT_ID(N'dbo.OrderItems'),OBJECT_ID(N'dbo.__EFMigrationsHistory'))
   OR fk.referenced_object_id IN (OBJECT_ID(N'dbo.Orders'),OBJECT_ID(N'dbo.OrderItems'),OBJECT_ID(N'dbo.__EFMigrationsHistory'));
INSERT @Results SELECT N'Foreign keys',N'FK_OrderItems_Orders_OrderId',
    CASE WHEN COUNT(*)=1 AND COALESCE(SUM(CONVERT(int,IsExpected)),0)=1 THEN 'PASS' ELSE 'FAIL' END,
    N'One required OrderItems.OrderId -> Orders.Id; CASCADE delete; NO ACTION update; enabled and trusted',
    CONCAT(COUNT(*),N' FK column mappings; ',COALESCE(STRING_AGG(Details,N' | '),N'none')) FROM @ForeignKeys;

-- Exact baseline expressions from the committed migration. SQL Server rewrites
-- expression formatting, so normalize superficial differences for screening only.
-- Always review the raw expressions below; normalization is not a semantic proof.
DECLARE @Checks TABLE (TableName sysname, ConstraintName sysname, ExpectedDefinition nvarchar(max));
INSERT @Checks VALUES
(N'Orders',N'CK_Orders_Id',N'[Id] <> ''00000000-0000-0000-0000-000000000000'''),
(N'Orders',N'CK_Orders_CustomerId',N'[CustomerId] <> ''00000000-0000-0000-0000-000000000000'''),
(N'Orders',N'CK_Orders_Currency',N'[Currency] COLLATE Latin1_General_100_BIN2 LIKE ''[A-Z][A-Z][A-Z]'''),
(N'Orders',N'CK_Orders_Status',N'[Status] IN (1, 2, 3, 4, 5, 6)'),
(N'Orders',N'CK_Orders_CreatedAtUtc',N'DATEPART(TZOFFSET, [CreatedAtUtc]) = 0 AND [CreatedAtUtc] > ''0001-01-01T00:00:00+00:00'''),
(N'Orders',N'CK_Orders_UpdatedAtUtc',N'DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0 AND [UpdatedAtUtc] >= [CreatedAtUtc]'),
(N'OrderItems',N'CK_OrderItems_Id',N'[Id] <> ''00000000-0000-0000-0000-000000000000'''),
(N'OrderItems',N'CK_OrderItems_OrderId',N'[OrderId] <> ''00000000-0000-0000-0000-000000000000'''),
(N'OrderItems',N'CK_OrderItems_ProductId',N'[ProductId] <> ''00000000-0000-0000-0000-000000000000'''),
(N'OrderItems',N'CK_OrderItems_Quantity',N'[Quantity] > 0'),
(N'OrderItems',N'CK_OrderItems_UnitPriceAmount',N'[UnitPriceAmount] >= 0'),
(N'OrderItems',N'CK_OrderItems_UnitPriceCurrency',N'[UnitPriceCurrency] COLLATE Latin1_General_100_BIN2 LIKE ''[A-Z][A-Z][A-Z]'''),
(N'OrderItems',N'CK_OrderItems_Subtotal',N'[UnitPriceAmount] * [Quantity] <= 999999999999999.9999');
;WITH ActualChecks AS (
    SELECT a.TableName,c.name AS ConstraintName,c.definition,c.is_disabled,c.is_not_trusted,c.is_not_for_replication
    FROM @ActualTables a JOIN @Tables e ON e.SchemaName=a.SchemaName AND e.TableName=a.TableName
    JOIN sys.check_constraints c ON c.parent_object_id=a.ObjectId
)
INSERT @Results
SELECT N'Check constraints',CONCAT(N'dbo.',COALESCE(e.TableName,a.TableName),N'.',COALESCE(e.ConstraintName,a.ConstraintName)),
    CASE WHEN e.ConstraintName IS NULL OR a.ConstraintName IS NULL OR a.is_disabled<>0 OR a.is_not_trusted<>0 OR a.is_not_for_replication<>0 THEN 'FAIL'
         WHEN n.ExpectedNormalized COLLATE Latin1_General_100_CI_AS=n.ActualNormalized COLLATE Latin1_General_100_CI_AS
              AND (e.ConstraintName NOT IN (N'CK_Orders_Currency',N'CK_OrderItems_UnitPriceCurrency')
                   OR CHARINDEX(N'''[A-Z][A-Z][A-Z]''',a.definition COLLATE Latin1_General_100_BIN2)>0) THEN 'PASS'
         ELSE 'REVIEW' END,
    COALESCE(e.ExpectedDefinition,N'Not present'),
    CASE WHEN a.ConstraintName IS NULL THEN N'Missing' ELSE CONCAT(a.definition,N'; disabled=',a.is_disabled,N'; untrusted=',a.is_not_trusted,N'; not_for_replication=',a.is_not_for_replication) END
FROM @Checks e FULL JOIN ActualChecks a ON e.TableName=a.TableName AND e.ConstraintName=a.ConstraintName
CROSS APPLY (SELECT
    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(e.ExpectedDefinition,N' ',N''),CHAR(9),N''),CHAR(10),N''),CHAR(13),N''),N'(',N''),N')',N'') AS ExpectedNormalized,
    REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(a.definition,N' ',N''),CHAR(9),N''),CHAR(10),N''),CHAR(13),N''),N'(',N''),N')',N'') AS ActualNormalized) n;

-- No table-level DML triggers are defined by InitialCreate.
INSERT @Results
SELECT N'Triggers',N'Expected tables',CASE WHEN COUNT(*)=0 THEN 'PASS' ELSE 'FAIL' END,
    N'No triggers',CONCAT(COUNT(*),N' triggers: ',COALESCE(STRING_AGG(CONVERT(nvarchar(max),tr.name),N', '),N'none'))
FROM sys.triggers tr JOIN @ActualTables a ON tr.parent_id=a.ObjectId
JOIN @Tables e ON e.SchemaName=a.SchemaName AND e.TableName=a.TableName;

-- History is read dynamically after checking table/column presence, so missing
-- history objects do not stop the catalog report with a binding error.
IF OBJECT_ID(N'dbo.__EFMigrationsHistory',N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.__EFMigrationsHistory',N'MigrationId') IS NOT NULL
   AND COL_LENGTH(N'dbo.__EFMigrationsHistory',N'ProductVersion') IS NOT NULL
   AND HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory',N'OBJECT',N'SELECT')=1
BEGIN
    DECLARE @HistoryCount bigint, @MatchingCount bigint, @HistoryDetails nvarchar(max);
    EXEC sys.sp_executesql N'SELECT @total=COUNT_BIG(*), @matched=COUNT_BIG(CASE WHEN [MigrationId]=N''20261210193112_InitialCreate'' AND [ProductVersion]=N''10.0.15'' THEN 1 END), @details=STRING_AGG(CONVERT(nvarchar(max),CONCAT([MigrationId],N'' ('',[ProductVersion],N'')'')),N'' | '') FROM [dbo].[__EFMigrationsHistory];',
        N'@total bigint OUTPUT,@matched bigint OUTPUT,@details nvarchar(max) OUTPUT', @total=@HistoryCount OUTPUT,@matched=@MatchingCount OUTPUT,@details=@HistoryDetails OUTPUT;
    INSERT @Results VALUES (N'Migration history',N'dbo.__EFMigrationsHistory',
        CASE WHEN @HistoryCount=1 AND @MatchingCount=1 THEN 'PASS' ELSE 'FAIL' END,
        N'Exactly one row: 20261210193112_InitialCreate (10.0.15)',COALESCE(@HistoryDetails,N'No rows'));
END
ELSE
    INSERT @Results VALUES (N'Migration history',N'dbo.__EFMigrationsHistory','FAIL',N'Readable migration history with expected columns',N'Missing table/columns or SELECT permission');

SELECT Area,ObjectName,Result,Expected,Actual FROM @Results ORDER BY Area,ObjectName;
SELECT Result,COUNT(*) AS CheckCount FROM @Results GROUP BY Result ORDER BY Result;
IF EXISTS (SELECT 1 FROM @Results WHERE Result='FAIL')
    THROW 51002, 'Schema validation failed. Inspect FAIL rows; no repairs were made.', 1;
IF EXISTS (SELECT 1 FROM @Results WHERE Result='REVIEW')
    THROW 51003, 'Constraint expressions require manual review. Inspect REVIEW rows.', 1;
PRINT 'Catalog checks passed. Review raw check expressions and confirm the development server before accepting the schema.';
