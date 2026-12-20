-- Run explicitly as database administrator against the physical Babelfish
-- PostgreSQL database, not the logical TDS Rock catalog. Do not auto-run in Rock.
\set ON_ERROR_STOP on
CREATE EXTENSION IF NOT EXISTS postgis;
SELECT extname, extversion FROM pg_extension WHERE extname = 'postgis';
