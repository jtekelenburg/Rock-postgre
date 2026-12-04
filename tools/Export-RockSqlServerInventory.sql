-- Run against a representative, fully migrated Rock SQL Server database.
-- Read-only inventory; definitions may contain sensitive application logic.
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName, SERVERPROPERTY('ProductVersion') AS ServerVersion,
       DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS DatabaseCollation;
SELECT s.name AS SchemaName,t.name AS TableName,c.column_id,c.name AS ColumnName,
       ty.name AS TypeName,c.max_length,c.precision,c.scale,c.is_nullable,c.collation_name,
       dc.definition AS DefaultExpression,cc.definition AS ComputedExpression,cc.is_persisted,
       ic.seed_value,ic.increment_value
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.columns c ON c.object_id=t.object_id
JOIN sys.types ty ON ty.user_type_id=c.user_type_id
LEFT JOIN sys.default_constraints dc ON dc.object_id=c.default_object_id
LEFT JOIN sys.computed_columns cc ON cc.object_id=c.object_id AND cc.column_id=c.column_id
LEFT JOIN sys.identity_columns ic ON ic.object_id=c.object_id AND ic.column_id=c.column_id
WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name,c.column_id;
SELECT s.name AS SchemaName,t.name AS TableName,i.name AS IndexName,i.type_desc,
       i.is_unique,i.is_primary_key,i.is_unique_constraint,i.is_disabled,i.filter_definition,
       ic.index_column_id,ic.key_ordinal,ic.is_descending_key,ic.is_included_column,c.name AS ColumnName
FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id
JOIN sys.indexes i ON i.object_id=t.object_id AND i.index_id>0
LEFT JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id
LEFT JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id
WHERE t.is_ms_shipped=0 ORDER BY s.name,t.name,i.name,ic.index_column_id;
SELECT OBJECT_SCHEMA_NAME(f.parent_object_id) AS SourceSchema,OBJECT_NAME(f.parent_object_id) AS SourceTable,
       f.name,f.delete_referential_action_desc,f.update_referential_action_desc,f.is_disabled,f.is_not_trusted,
       fc.constraint_column_id,COL_NAME(fc.parent_object_id,fc.parent_column_id) AS SourceColumn,
       OBJECT_SCHEMA_NAME(f.referenced_object_id) AS TargetSchema,OBJECT_NAME(f.referenced_object_id) AS TargetTable,
       COL_NAME(fc.referenced_object_id,fc.referenced_column_id) AS TargetColumn
FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
ORDER BY SourceSchema,SourceTable,f.name,fc.constraint_column_id;
SELECT OBJECT_SCHEMA_NAME(parent_object_id) AS SchemaName,OBJECT_NAME(parent_object_id) AS TableName,
       name,definition,is_disabled,is_not_trusted FROM sys.check_constraints ORDER BY SchemaName,TableName,name;
SELECT s.name AS SchemaName,o.name,o.type_desc,m.definition,m.uses_ansi_nulls,m.uses_quoted_identifier
FROM sys.objects o JOIN sys.schemas s ON s.schema_id=o.schema_id
LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
WHERE o.is_ms_shipped=0 AND o.type IN ('V','P','PC','FN','IF','TF','FS','FT','TR','TA')
ORDER BY s.name,o.type,o.name;
SELECT OBJECT_SCHEMA_NAME(parent_id) AS ParentSchema,OBJECT_NAME(parent_id) AS ParentName,
       name,parent_class_desc,is_disabled,OBJECT_DEFINITION(object_id) AS Definition
FROM sys.triggers WHERE is_ms_shipped=0 ORDER BY ParentSchema,ParentName,name;
SELECT s.name AS SchemaName,q.name,q.start_value,q.increment,q.minimum_value,q.maximum_value,q.is_cycling
FROM sys.sequences q JOIN sys.schemas s ON s.schema_id=q.schema_id ORDER BY s.name,q.name;
SELECT OBJECT_SCHEMA_NAME(referencing_id) AS ReferencingSchema,OBJECT_NAME(referencing_id) AS ReferencingObject,
       referenced_server_name,referenced_database_name,referenced_schema_name,referenced_entity_name,
       is_ambiguous FROM sys.sql_expression_dependencies
ORDER BY ReferencingSchema,ReferencingObject,referenced_entity_name;
