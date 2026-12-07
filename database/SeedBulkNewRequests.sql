/* Adds 1000 NEW car lab requests (pending: no approval decision yet) for load / live-dashboard testing.
   - Spread over all branches and over the last 36 hours, so none is overdue yet (target 48 h): they turn
     "close to the deadline" and then "overdue" over the next 1-2 days, like real incoming work.
   - ~15% non-conforming lab results; vehicle details filled like the demo data.
   - Every row has RequestNo 'BULK-…' and CertificateNo 2026/<branch>/5xxxxx, so the script can be run again
     (it adds nothing if they are already there) and removed with:
         DELETE FROM dbo.CarLabRequests WHERE RequestNo LIKE 'BULK-%';
   Run:  sqlcmd -S <server> -d CarLabsDB -E -C -f 65001 -i database\SeedBulkNewRequests.sql */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @count int = 1000;

IF EXISTS (SELECT 1 FROM dbo.CarLabRequests WHERE RequestNo LIKE 'BULK-%')
BEGIN
    PRINT 'Bulk requests already exist - nothing added. Delete them first (see the header) to add them again.';
    RETURN;
END

BEGIN TRANSACTION;

DECLARE @now datetime2 = SYSUTCDATETIME();

DECLARE @branches TABLE (k int PRIMARY KEY, id int);
INSERT INTO @branches SELECT ROW_NUMBER() OVER (ORDER BY Id) - 1, Id FROM dbo.Branches;
DECLARE @nb int = (SELECT COUNT(*) FROM @branches);

DECLARE @importers TABLE (k int PRIMARY KEY, name nvarchar(250), bid nvarchar(30), mobile nvarchar(20));
INSERT INTO @importers VALUES
 (0, N'Al-Salam Trading Co.',   N'1010123456', N'0501234567'),
 (1, N'Gulf Motors',            N'4030987654', N'0559876543'),
 (2, N'Najd Auto Est.',         N'1010555777', N'0533334444'),
 (3, N'Red Sea Imports',        N'4030111222', N'0544445555'),
 (4, N'Eastern Cars Co.',       N'2050333444', N'0566667777'),
 (5, N'Tabuk Motors',           N'3550222111', N'0577778888'),
 (6, N'شركة الجزيرة للسيارات',  N'1010999000', N'0588889999'),
 (7, N'مؤسسة النخبة للاستيراد', N'4030444555', NULL);

DECLARE @cars TABLE (k int PRIMARY KEY, vin nvarchar(11), maker decimal(18,0), brand nvarchar(100), model nvarchar(100),
                     category int, vtype nvarchar(50));
INSERT INTO @cars VALUES
 (0, N'WDB9630201', 101, N'Mercedes-Benz', N'Actros',       3, N'شاحنة'),
 (1, N'JTMHV05J60', 102, N'Toyota',        N'Land Cruiser', 1, N'سيارة ركاب'),
 (2, N'KMHD841CAM', 103, N'Hyundai',       N'Elantra',      1, N'سيارة ركاب'),
 (3, N'1FTFW1E50N', 104, N'Ford',          N'F-150',        2, N'نقل خفيف'),
 (4, N'WBA5R1C05L', 105, N'BMW',           N'X5',           1, N'سيارة ركاب'),
 (5, N'SALGA2BE1K', 106, N'Land Rover',    N'Range Rover',  1, N'سيارة ركاب'),
 (6, N'JN1TANT31U', 107, N'Nissan',        N'Patrol',       1, N'سيارة ركاب'),
 (7, N'JTDKN3DU0A', 108, N'Toyota',        N'Coaster',      4, N'حافلة');

DECLARE @colors TABLE (k int PRIMARY KEY, name nvarchar(50));
INSERT INTO @colors VALUES (0, N'أبيض'), (1, N'أسود'), (2, N'فضي'), (3, N'رمادي'), (4, N'أحمر'), (5, N'أزرق');

WITH n AS (
    SELECT TOP (@count) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects a CROSS JOIN sys.all_objects b
), r AS (
    SELECT n.i,
           b.id AS branch,
           CASE WHEN n.i % 7 = 0 OR n.i % 13 = 0 THEN 0 ELSE 1 END AS passed,     -- ~15% non-conforming
           DATEADD(MINUTE, -(5 + ABS(CHECKSUM(NEWID())) % (36 * 60)), @now) AS created   -- 5 min - 36 h ago
    FROM n JOIN @branches b ON b.k = n.i % @nb
)
INSERT INTO dbo.CarLabRequests
    (CertificateNo, DocRefNo, ChassisNo, RequestNo, ApplicationNo, ApplicationYear, CarSerialNo,
     ImporterName, BusinessId, MobileNo, VehicleCardNo, VehicleCardDate,
     MakerCode, ModelCode, ManufactureYear, ColorCode, VehicleStatus, ImportTypeCode,
     PortCode, DeclarationNo, DeclarationDate, SampleNo, ResultStatus,
     Remarks, RequestDate, CertificateDateGreg, BranchId, CreatedUtc,
     BrandName, ModelName, Category, VehicleType, ColorName, Condition, DamageTypes, CertificateExpiryDate)
SELECT
    CONCAT('2026/', RIGHT('0' + CAST(r.branch AS varchar(2)), 2), '/', 500000 + r.i),
    CONCAT('DOC-', 90000 + r.i),
    c.vin + RIGHT('0000000' + CAST(500000 + r.i AS nvarchar(10)), 7),
    CONCAT('BULK-', 500000 + r.i),
    CONCAT('APP-', 50000 + r.i),
    2026,
    CAST(1 + r.i % 20 AS smallint),
    imp.name, imp.bid, imp.mobile,
    CONCAT('VC', 950000 + r.i),
    CAST(DATEADD(DAY, -10, r.created) AS date),
    c.maker,
    CAST(200 + r.i % 15 AS decimal(18,0)),
    CAST(2020 + r.i % 7 AS smallint),
    CAST(1 + r.i % 6 AS smallint),
    CAST(1 + r.i % 2 AS smallint),                       -- 1 = new, 2 = used
    CAST(1 + r.i % 3 AS smallint),
    CAST(10 + r.i % 6 AS decimal(18,0)),
    CAST(9500000000 + r.i AS bigint),
    CAST(DATEADD(DAY, -5, r.created) AS date),
    6000 + r.i,
    CASE WHEN r.passed = 1 THEN 1 ELSE 3 END,
    CASE WHEN r.passed = 0 THEN N'Emission test exceeded limits / تجاوز حدود اختبار الانبعاثات' END,
    CAST(DATEADD(DAY, -2, r.created) AS date),
    CAST(r.created AS date),
    r.branch,
    r.created,
    c.brand, c.model, c.category, c.vtype, col.name,
    CASE WHEN r.passed = 1 THEN 1 ELSE 3 END,            -- Conforming / NonConforming
    CASE WHEN r.passed = 1 THEN 0 WHEN r.i % 2 = 0 THEN 16 ELSE 4 END,   -- none / Crashed / Flooded
    CAST(DATEADD(YEAR, 1, r.created) AS date)
FROM r
JOIN @cars c        ON c.k   = r.i % 8
JOIN @importers imp ON imp.k = (r.i / 8) % 8
JOIN @colors col    ON col.k = r.i % 6;

COMMIT;

SELECT COUNT(*) AS AddedRequests,
       SUM(CASE WHEN ResultStatus = 1 THEN 1 ELSE 0 END) AS Conforming,
       SUM(CASE WHEN ResultStatus = 3 THEN 1 ELSE 0 END) AS NonConforming
FROM dbo.CarLabRequests WHERE RequestNo LIKE 'BULK-%';
