-- Known capability gap on some Babelfish versions; run independently.
DECLARE @f geography = geography::STGeomFromText(
    'MULTIPOLYGON(((-123.1 48.9,-122.9 48.9,-122.9 49.1,-123.1 49.1,-123.1 48.9)))',4326);
DECLARE @p geography = geography::Point(49,-123,4326);
IF ISNULL(@p.STIntersects(@f), 0) <> 1
    THROW 51010, 'Multipolygon intersection failed', 1;
PRINT 'TDS multipolygon passed';
