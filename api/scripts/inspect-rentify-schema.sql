SET NOCOUNT ON;

SELECT
    schemas.name AS schema_name,
    tables.name AS table_name,
    columns.column_id,
    columns.name AS column_name,
    types.name AS type_name,
    columns.max_length,
    columns.precision,
    columns.scale,
    columns.is_nullable
FROM sys.tables AS tables
JOIN sys.schemas AS schemas ON schemas.schema_id = tables.schema_id
JOIN sys.columns AS columns ON columns.object_id = tables.object_id
JOIN sys.types AS types ON types.user_type_id = columns.user_type_id
WHERE schemas.name NOT IN ('sys', 'INFORMATION_SCHEMA')
ORDER BY schemas.name, tables.name, columns.column_id;

SELECT
    schemas.name AS schema_name,
    tables.name AS table_name,
    indexes.name AS index_name,
    indexes.is_primary_key,
    indexes.is_unique,
    columns.name AS column_name
FROM sys.tables AS tables
JOIN sys.schemas AS schemas ON schemas.schema_id = tables.schema_id
JOIN sys.indexes AS indexes ON indexes.object_id = tables.object_id AND indexes.index_id > 0
JOIN sys.index_columns AS index_columns
    ON index_columns.object_id = indexes.object_id AND index_columns.index_id = indexes.index_id
JOIN sys.columns AS columns
    ON columns.object_id = index_columns.object_id AND columns.column_id = index_columns.column_id
WHERE schemas.name NOT IN ('sys', 'INFORMATION_SCHEMA')
ORDER BY schemas.name, tables.name, indexes.name, index_columns.key_ordinal;

SELECT
    schemas.name AS schema_name,
    tables.name AS table_name,
    foreign_keys.name AS foreign_key_name,
    parent_columns.name AS parent_column,
    referenced_schemas.name AS referenced_schema,
    referenced_tables.name AS referenced_table,
    referenced_columns.name AS referenced_column
FROM sys.foreign_keys AS foreign_keys
JOIN sys.tables AS tables ON tables.object_id = foreign_keys.parent_object_id
JOIN sys.schemas AS schemas ON schemas.schema_id = tables.schema_id
JOIN sys.foreign_key_columns AS foreign_key_columns
    ON foreign_key_columns.constraint_object_id = foreign_keys.object_id
JOIN sys.columns AS parent_columns
    ON parent_columns.object_id = foreign_key_columns.parent_object_id
    AND parent_columns.column_id = foreign_key_columns.parent_column_id
JOIN sys.tables AS referenced_tables
    ON referenced_tables.object_id = foreign_key_columns.referenced_object_id
JOIN sys.schemas AS referenced_schemas
    ON referenced_schemas.schema_id = referenced_tables.schema_id
JOIN sys.columns AS referenced_columns
    ON referenced_columns.object_id = foreign_key_columns.referenced_object_id
    AND referenced_columns.column_id = foreign_key_columns.referenced_column_id
WHERE schemas.name NOT IN ('sys', 'INFORMATION_SCHEMA')
ORDER BY schemas.name, tables.name, foreign_keys.name;
