-- Dispose this sqlcmd session after running; no application data accessed.
SET NOCOUNT ON;
DECLARE @result int;
EXEC @result = sp_getapplock @Resource='RockBabelfishCompatibilityProbe', @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=1000;
IF @result IS NULL OR @result < 0
    THROW 51007, 'sp_getapplock failed', 1;
EXEC @result = sp_releaseapplock @Resource='RockBabelfishCompatibilityProbe', @LockOwner='Session';
IF @result IS NULL OR @result < 0
    THROW 51008, 'sp_releaseapplock failed', 1;
PRINT 'Single-session migration lock probe passed';
