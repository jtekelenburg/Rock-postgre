-- Native PostgreSQL connection; no persistent objects or application rows.
\set ON_ERROR_STOP on
BEGIN;
-- Fail if PostGIS is missing and use the actual extension schema.
SELECT set_config('search_path', format('pg_catalog, pg_temp, %I', n.nspname), true)
FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace
WHERE e.extname = 'postgis';
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'postgis') THEN
        RAISE EXCEPTION 'PostGIS is required; run enable-postgis.sql as administrator';
    END IF;
END $$;
CREATE TEMP TABLE rock_spatial_probe (
    id integer PRIMARY KEY,
    geopoint geography(Point,4326),
    geofence geography(MultiPolygon,4326)
) ON COMMIT DROP;
CREATE INDEX ON rock_spatial_probe USING gist (geopoint);
CREATE INDEX ON rock_spatial_probe USING gist (geofence);
INSERT INTO rock_spatial_probe VALUES
(1, ST_SetSRID(ST_MakePoint(-123,49),4326)::geography,
    ST_GeogFromText('SRID=4326;MULTIPOLYGON(((-123.1 48.9,-122.9 48.9,-122.9 49.1,-123.1 49.1,-123.1 48.9)))')),
(2, ST_SetSRID(ST_MakePoint(-122,49),4326)::geography, NULL),
(3, NULL, NULL);
DO $$
DECLARE p geography; fence geography; distance_m double precision;
BEGIN
    SELECT geopoint, geofence INTO STRICT p, fence FROM rock_spatial_probe WHERE id = 1;
    IF ST_SRID(p::geometry) <> 4326 OR ST_X(p::geometry) <> -123 OR ST_Y(p::geometry) <> 49 THEN
        RAISE EXCEPTION 'SRID/coordinate order incorrect';
    END IF;
    IF ST_Intersects(p, fence) IS DISTINCT FROM true THEN
        RAISE EXCEPTION 'Inside geofence failed';
    END IF;
    IF ST_Intersects((SELECT geopoint FROM rock_spatial_probe WHERE id=2), fence) IS DISTINCT FROM false THEN
        RAISE EXCEPTION 'Outside geofence failed';
    END IF;
    SELECT ST_Distance(p, geopoint) INTO distance_m FROM rock_spatial_probe WHERE id=2;
    IF distance_m IS NULL OR distance_m NOT BETWEEN 72000 AND 75000 THEN
        RAISE EXCEPTION 'Expected geographic distance in meters; received %', distance_m;
    END IF;
    IF (SELECT count(*) FROM rock_spatial_probe WHERE ST_DWithin(geopoint, p, 1000)) <> 1 THEN
        RAISE EXCEPTION 'Radius search/null semantics failed';
    END IF;
    IF ST_Equals(ST_GeomFromWKB(ST_AsBinary(p::geometry), 4326), p::geometry) IS DISTINCT FROM true THEN
        RAISE EXCEPTION 'WKB round-trip failed';
    END IF;
END $$;
SELECT PostGIS_Full_Version();
ROLLBACK;
