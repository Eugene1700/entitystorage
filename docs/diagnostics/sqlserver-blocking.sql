-- Run in the affected application database while SaveChanges is waiting, before its timeout.
-- Read-only. Server-level visibility requires VIEW SERVER STATE or, on SQL Server 2022+,
-- VIEW SERVER PERFORMANCE STATE. Text can contain application data; share selectively.
SELECT
    s.session_id,
    s.status AS session_status,
    s.host_name,
    s.program_name,
    s.open_transaction_count,
    CASE s.transaction_isolation_level
        WHEN 0 THEN 'Unspecified' WHEN 1 THEN 'ReadUncommitted'
        WHEN 2 THEN 'ReadCommitted' WHEN 3 THEN 'RepeatableRead'
        WHEN 4 THEN 'Serializable' WHEN 5 THEN 'Snapshot'
    END AS isolation_level,
    r.status AS request_status,
    r.command,
    r.blocking_session_id,
    r.wait_type,
    r.wait_resource,
    r.wait_time,
    r.total_elapsed_time,
    r.cpu_time,
    r.logical_reads,
    DB_NAME(r.database_id) AS request_database,
    c.connection_id,
    sql_text.text AS current_or_last_batch
FROM sys.dm_exec_sessions AS s
LEFT JOIN sys.dm_exec_requests AS r ON r.session_id = s.session_id
LEFT JOIN sys.dm_exec_connections AS c ON c.session_id = s.session_id
OUTER APPLY sys.dm_exec_sql_text(COALESCE(r.sql_handle, c.most_recent_sql_handle)) AS sql_text
WHERE s.is_user_process = 1
  AND s.session_id <> @@SPID
  AND (r.session_id IS NOT NULL OR s.open_transaction_count > 0)
ORDER BY r.blocking_session_id DESC, s.session_id;

-- Verify actual indexes, not merely the checked-in migration scripts.
SELECT
    SCHEMA_NAME(t.schema_id) AS schema_name,
    t.name AS table_name,
    i.name AS index_name,
    i.type_desc,
    i.is_unique,
    i.is_disabled,
    i.has_filter,
    i.filter_definition,
    ic.key_ordinal,
    ic.is_included_column,
    col.name AS column_name
FROM sys.tables AS t
JOIN sys.indexes AS i ON i.object_id = t.object_id
JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
JOIN sys.columns AS col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
WHERE t.name IN ('DEMAND', 'GUARANTEE_TAKE', 'GUARANTEE_TAKE_PERIOD', 'GUARANTEE_TAKE_LOG')
ORDER BY t.name, i.index_id, ic.key_ordinal, ic.index_column_id;
