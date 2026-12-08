DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'life_backup') THEN
        CREATE ROLE life_backup LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS;
    END IF;
END
$$;

GRANT pg_read_all_settings TO life_backup;
GRANT EXECUTE ON FUNCTION pg_backup_start(text, boolean) TO life_backup;
GRANT EXECUTE ON FUNCTION pg_backup_stop(boolean) TO life_backup;
GRANT EXECUTE ON FUNCTION pg_create_restore_point(text) TO life_backup;
GRANT EXECUTE ON FUNCTION pg_switch_wal() TO life_backup;
