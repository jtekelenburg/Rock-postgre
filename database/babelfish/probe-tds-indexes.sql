-- Separate capability test: older Babelfish releases may reject this syntax.
-- Run on a disposable logical database; transaction rolls back.
SET XACT_ABORT ON;
IF OBJECT_ID(N'dbo.RockBabelfishIndexProbe', N'U') IS NOT NULL
    THROW 51009, 'Probe table already exists', 1;
BEGIN TRANSACTION;
CREATE TABLE dbo.RockBabelfishIndexProbe (
    Id int NOT NULL PRIMARY KEY,
    GeoPoint geography NULL,
    GeoFence geography NULL
);
CREATE SPATIAL INDEX IX_RockBabelfishProbePoint ON dbo.RockBabelfishIndexProbe(GeoPoint);
CREATE SPATIAL INDEX IX_RockBabelfishProbeFence ON dbo.RockBabelfishIndexProbe(GeoFence);
ROLLBACK TRANSACTION;
PRINT 'Basic TDS spatial indexes passed';
