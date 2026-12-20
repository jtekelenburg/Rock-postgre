-- Run sqlcmd -b against a DISPOSABLE logical Rock database.
-- Only synthetic rows; all DDL/DML is in a transaction that rolls back.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SELECT @@VERSION AS ServerVersion;
IF OBJECT_ID(N'dbo.RockBabelfishSpatialProbe', N'U') IS NOT NULL
    THROW 51000, 'Probe table already exists; refusing to touch it', 1;
BEGIN TRANSACTION;
CREATE TABLE dbo.RockBabelfishSpatialProbe (
    Id int NOT NULL PRIMARY KEY,
    GeoPoint geography NULL,
    GeoFence geography NULL
);
INSERT INTO dbo.RockBabelfishSpatialProbe VALUES
(1, geography::Point(49, -123, 4326),
 geography::STGeomFromText('POLYGON((-123.1 48.9,-122.9 48.9,-122.9 49.1,-123.1 49.1,-123.1 48.9))',4326)),
(2, geography::Point(49, -122, 4326), NULL),
(3, NULL, NULL);
DECLARE @p geography, @q geography, @f geography, @d float;
SELECT @p=GeoPoint, @f=GeoFence FROM dbo.RockBabelfishSpatialProbe WHERE Id=1;
SELECT @q=GeoPoint FROM dbo.RockBabelfishSpatialProbe WHERE Id=2;
IF @p.STSrid <> 4326 OR @p.Lat <> 49 OR @p.Long <> -123
    THROW 51001, 'SRID or coordinate ordering failed', 1;
IF ISNULL(@p.STIntersects(@f), 0) <> 1 OR ISNULL(@q.STIntersects(@f), 1) <> 0
    THROW 51002, 'Geofence intersection failed', 1;
SET @d = @p.STDistance(@q);
IF @d IS NULL OR @d NOT BETWEEN 72000 AND 75000
    THROW 51003, 'Geographic distance not in expected meters', 1;
IF ISNULL(@p.STEquals(geography::STGeomFromText(@p.STAsText(), 4326)), 0) <> 1
    THROW 51004, 'Spatial WKT round trip failed', 1;
IF @p.STAsBinary() IS NULL OR DATALENGTH(@p.STAsBinary()) = 0
    THROW 51005, 'Spatial WKB export failed', 1;
IF EXISTS (SELECT 1 FROM dbo.RockBabelfishSpatialProbe WHERE Id=3 AND GeoPoint IS NOT NULL)
    THROW 51006, 'Null geography not preserved', 1;
SELECT @d AS DistanceMeters;
ROLLBACK TRANSACTION;
PRINT 'TDS point/polygon spatial queries passed';
