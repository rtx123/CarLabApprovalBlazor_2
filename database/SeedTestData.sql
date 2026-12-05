/* =====================================================================
   CarLabsDB - test data
   Covers every model: Branches (already seeded by migration), Users,
   UserBranchAuthorizations, CarLabRequests, ApprovalDecisions, VehicleCcrs.

   Scenarios included:
     - Users: heads, a delegate, view-only staff, an inactive user,
       a head authorized for all branches, users with/without signature.
     - Requests across all 6 branches, Passed/Failed lab results,
       states Pending / Warn window / Overdue / Approved / Rejected,
       with and without optional fields, remarks and attachments.
     - Decisions with and without notes, fast and slow decision times.
     - VehicleCcrs linked by VIN = ChassisNo, compliant / non-compliant.

   Safe to re-run: it refuses to run if Users already has rows.
   Run with UTF-8 input so the Arabic values are stored correctly:
     sqlcmd -S <server> -E -C -d CarLabsDB -f 65001 -i SeedTestData.sql
   Test e-mails use the "example.test" domain (Ad:Mode = "Dev").
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    RAISERROR('Users table already has data - seed skipped.', 10, 1);
    RETURN;
END

BEGIN TRAN;

DECLARE @sig varbinary(max) = 0x89504E470D0A1A0A0000000D49484452000000010000000108060000001F15C4890000000D49444154789C6360000002000001E221BC330000000049454E44AE426082; -- 1x1 PNG

/* ---------------------------- Users ---------------------------- */
SET IDENTITY_INSERT dbo.Users ON;
INSERT INTO dbo.Users (Id, UserName, Email, BranchId, DigitalSignature, IsActive) VALUES
 (1, N'Head - Riyadh & Jeddah',   N'head.riyadh@example.test',   1, @sig, 1),
 (2, N'Head - Eastern & Haditha', N'head.eastern@example.test',  4, @sig, 1),
 (3, N'Delegate - Jeddah',        N'delegate.jeddah@example.test', 3, NULL, 1),
 (4, N'Head - All branches',      N'head.all@example.test',      1, @sig, 1),
 (5, N'Staff - Riyadh (view only)', N'staff.riyadh@example.test', 1, NULL, 1),
 (6, N'Staff - Tabuk & Jazan (view only)', N'staff.north@example.test', 6, NULL, 1),
 (7, N'Inactive - former head',   N'inactive.head@example.test', 1, @sig, 0),
 (8, N'Delegate - Tabuk & Jazan', N'delegate.north@example.test', 6, NULL, 1);
SET IDENTITY_INSERT dbo.Users OFF;

-- Roles are assigned by name (Roles table is seeded by the migration).
-- User 1 holds two roles: head of Riyadh and delegate for Jeddah.
INSERT INTO dbo.UserRoles (UserId, RoleId)
SELECT v.UserId, r.Id FROM (VALUES
 (1, N'BranchHead'), (1, N'DelegatedApprover'), (2, N'BranchHead'), (3, N'DelegatedApprover'), (4, N'GeneralSupervisor'),
 (5, N'Viewer'), (6, N'Viewer'), (7, N'BranchHead'),
 (8, N'DelegatedApprover')
) v(UserId, RoleName) JOIN dbo.Roles r ON r.Name = v.RoleName;

INSERT INTO dbo.UserBranchAuthorizations (UserId, BranchId) VALUES
 (1,1),(1,3),
 (2,4),(2,5),
 (3,3),
 (4,1),(4,3),(4,4),(4,5),(4,6),(4,7),
 (5,1),
 (6,6),(6,7),
 (7,1),
 (8,6),(8,7);

/* ------------------------ CarLabRequests ----------------------- */
DECLARE @now datetime2 = SYSUTCDATETIME();
DECLARE @i int = 1, @n int = 180;
DECLARE @branch int, @created datetime2, @passed bit, @state int, @rnd float, @id int, @hours float, @decider int, @vin nvarchar(30);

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

DECLARE @branches TABLE (k int PRIMARY KEY, id int);
INSERT INTO @branches VALUES (0,1),(1,3),(2,4),(3,5),(4,6),(5,7);

DECLARE @vinPrefix TABLE (k int PRIMARY KEY, p nvarchar(11), maker decimal(18,0));
INSERT INTO @vinPrefix VALUES (0,N'WDB9630201',101),(1,N'JTMHV05J60',102),(2,N'KMHD841CAM',103),(3,N'1FTFW1E50N',104),(4,N'WBA5R1C05L',105),(5,N'SALGA2BE1K',106);

WHILE @i <= @n
BEGIN
    SET @branch  = (SELECT id FROM @branches WHERE k = @i % 6);
    SET @rnd     = (ABS(CHECKSUM(NEWID())) % 10000) / 10000.0;
    SET @passed  = CASE WHEN @i % 7 = 0 THEN 0 ELSE 1 END;          -- ~14% failed lab results
    SET @vin     = (SELECT p FROM @vinPrefix WHERE k = @i % 6) + RIGHT('000000' + CAST(300000 + @i AS nvarchar(10)), 7);

    -- State plan: 0 = recent pending, 1 = warn window (36-47h), 2 = overdue, 3 = approved, 4 = rejected
    SET @state = CASE
        WHEN @i <= 15  THEN 0
        WHEN @i <= 25  THEN 1
        WHEN @i <= 45  THEN 2
        WHEN @i % 9 = 0 OR @i % 11 = 0 THEN 4
        ELSE 3 END;

    SET @created = CASE @state
        WHEN 0 THEN DATEADD(MINUTE, -(30 + ABS(CHECKSUM(NEWID())) % (30*60)), @now)       -- 0.5 - 30h ago
        WHEN 1 THEN DATEADD(MINUTE, -(36*60 + ABS(CHECKSUM(NEWID())) % (11*60)), @now)    -- 36 - 47h ago
        WHEN 2 THEN DATEADD(HOUR,   -(50 + ABS(CHECKSUM(NEWID())) % (24*20)), @now)       -- 2 - 22 days ago
        ELSE        DATEADD(HOUR,   -(24 + ABS(CHECKSUM(NEWID())) % (24*90)), @now)       -- 1 - 91 days ago
    END;

    INSERT INTO dbo.CarLabRequests
        (CertificateNo, DocRefNo, ChassisNo, RequestNo, ApplicationNo, ApplicationYear, CarSerialNo,
         ImporterName, BusinessId, MobileNo, VehicleCardNo, VehicleCardDate,
         MakerCode, ModelCode, ManufactureYear, ColorCode, VehicleStatus, ImportTypeCode,
         PortCode, DeclarationNo, DeclarationDate, SampleNo, ResultStatus, ResultAttachment,
         Remarks, RequestDate, CertificateDate, BranchId, CreatedUtc)
    SELECT
        CONCAT('2026/', RIGHT('0' + CAST(@branch AS varchar(2)), 2), '/', 300000 + @i),
        CASE WHEN @i % 4 = 0 THEN NULL ELSE CONCAT('DOC-', 50000 + @i) END,
        @vin,
        CONCAT('REQ-', 70000 + @i),
        CASE WHEN @i % 5 = 0 THEN NULL ELSE CONCAT('APP-', 1000 + @i) END,
        2026,
        CAST(1 + @i % 20 AS smallint),
        imp.name,
        CASE WHEN @i % 11 = 0 THEN NULL ELSE imp.bid END,
        imp.mobile,
        CONCAT('VC', 880000 + @i),
        CAST(DATEADD(DAY, -10, @created) AS date),
        (SELECT maker FROM @vinPrefix WHERE k = @i % 6),
        CAST(200 + @i % 15 AS decimal(18,0)),
        CAST(2021 + @i % 6 AS smallint),
        CAST(1 + @i % 12 AS smallint),
        CAST(1 + @i % 2 AS smallint),          -- 1 = new, 2 = used
        CAST(1 + @i % 3 AS smallint),
        CAST(10 + @i % 6 AS decimal(18,0)),
        CAST(9100000000 + @i AS bigint),
        CAST(DATEADD(DAY, -5, @created) AS date),
        CASE WHEN @i % 6 = 0 THEN NULL ELSE 4000 + @i END,
        CASE WHEN @passed = 1 THEN 1 ELSE 3 END,
        CASE WHEN @i % 10 = 0 THEN 0x255044462D312E340A25E2E3CFD30A747261696C65720A3C3C3E3E0A2525454F460A ELSE NULL END, -- tiny PDF stub
        CASE WHEN @passed = 0 THEN N'Emission test exceeded limits / تجاوز حدود اختبار الانبعاثات'
             WHEN @i % 8 = 0 THEN N'Minor paint defects noted, within tolerance.'
             ELSE NULL END,
        CAST(DATEADD(DAY, -2, @created) AS date),
        CAST(@created AS date),
        @branch,
        @created
    FROM @importers imp WHERE imp.k = @i % 8;

    SET @id = SCOPE_IDENTITY();

    /* --------------------- ApprovalDecisions --------------------- */
    IF @state IN (3, 4)
    BEGIN
        -- decider must be an active approver authorized for the branch
        SET @decider = CASE
            WHEN @branch = 1 THEN CASE WHEN @i % 2 = 0 THEN 1 ELSE 4 END
            WHEN @branch = 3 THEN CASE @i % 3 WHEN 0 THEN 1 WHEN 1 THEN 3 ELSE 4 END
            WHEN @branch IN (4,5) THEN CASE WHEN @i % 2 = 0 THEN 2 ELSE 4 END
            ELSE CASE WHEN @i % 2 = 0 THEN 8 ELSE 4 END END;

        -- 60% fast (1-40h), 25% slow (40-96h), 15% very slow (96-216h)
        SET @hours = CASE WHEN @rnd < 0.60 THEN 1 + @rnd * 65
                          WHEN @rnd < 0.85 THEN 40 + (@rnd - 0.60) * 224
                          ELSE 96 + (@rnd - 0.85) * 800 END;
        IF DATEADD(MINUTE, CAST(@hours * 60 AS int), @created) > @now
            SET @hours = DATEDIFF(MINUTE, @created, @now) / 60.0 - 0.5;

        INSERT INTO dbo.ApprovalDecisions (CarLabRequestId, UserId, Decision, Notes, DecidedUtc)
        VALUES (@id, @decider,
                CASE WHEN @state = 4 THEN 2 ELSE 1 END,
                CASE WHEN @state = 4 THEN N'Rejected: documents incomplete - resubmit with customs declaration.'
                     WHEN @i % 5 = 0 THEN N'Approved after review.'
                     ELSE NULL END,
                DATEADD(MINUTE, CAST(@hours * 60 AS int), @created));
    END

    /* ------------------------- VehicleCcrs ------------------------ */
    IF @i % 3 <> 0   -- ~2/3 of vehicles have a CCR record
    BEGIN
        INSERT INTO dbo.VehicleCcrs
            (CcrNo, CcrIssueDate, Vin, ModelYear, ManufacturerNameEn, ManufacturerNameAr, BrandNameEn, BrandNameAr,
             ModelNameEn, ModelNameAr, BodyStyleEn, TransmissionEn, FuelTypeEn, OriginCountryEn,
             EngineSize, EnginePower, CylinderCount, FuelEconomy, CurbWeight, MaxCarWeight,
             FuelEconomyCompliance, CarModelCompliance, IsLimitedEdition, IsPassed, CreatedBy, RecordedOn)
        SELECT CONCAT('CCR-', 600000 + @i), CONVERT(nvarchar(10), DATEADD(DAY, -20, @created), 23), @vin,
               CAST(2021 + @i % 6 AS nvarchar(4)),
               m.mEn, m.mAr, m.bEn, m.bAr, m.modEn, m.modAr, m.body,
               CASE WHEN @i % 4 = 0 THEN N'Manual' ELSE N'Automatic' END,
               CASE WHEN @i % 9 = 0 THEN N'Hybrid' WHEN @i % 13 = 0 THEN N'Diesel' ELSE N'Gasoline' END,
               m.origin, m.eng, m.pow, m.cyl,
               CAST(9 + @i % 8 AS nvarchar(5)), CAST(1400 + @i % 600 AS nvarchar(6)), CAST(2000 + @i % 900 AS nvarchar(6)),
               CASE WHEN @i % 11 = 0 THEN 0 ELSE 1 END,
               CASE WHEN @passed = 0 THEN 0 ELSE 1 END,
               CASE WHEN @i % 25 = 0 THEN 1 ELSE 0 END,
               @passed,
               N'seed-script',
               DATEADD(DAY, -15, @created)
        FROM (VALUES
            (0, N'Mercedes-Benz', N'مرسيدس بنز', N'Mercedes-Benz', N'مرسيدس', N'Actros', N'أكتروس', N'Truck', N'Germany', N'12.8', N'450', N'6'),
            (1, N'Toyota', N'تويوتا', N'Toyota', N'تويوتا', N'Land Cruiser', N'لاند كروزر', N'SUV', N'Japan', N'3.5', N'409', N'6'),
            (2, N'Hyundai', N'هيونداي', N'Hyundai', N'هيونداي', N'Elantra', N'النترا', N'Sedan', N'South Korea', N'2.0', N'147', N'4'),
            (3, N'Ford', N'فورد', N'Ford', N'فورد', N'F-150', N'إف-150', N'Pickup', N'United States', N'5.0', N'400', N'8'),
            (4, N'BMW', N'بي إم دبليو', N'BMW', N'بي إم دبليو', N'X5', N'إكس 5', N'SUV', N'Germany', N'3.0', N'335', N'6'),
            (5, N'Jaguar Land Rover', N'جاكوار لاند روفر', N'Land Rover', N'لاند روفر', N'Range Rover', N'رينج روفر', N'SUV', N'United Kingdom', N'3.0', N'395', N'6')
        ) m(k, mEn, mAr, bEn, bAr, modEn, modAr, body, origin, eng, pow, cyl)
        WHERE m.k = @i % 6;
    END

    SET @i += 1;
END

/* Edge case: a request with only required fields (all optional columns NULL). */
INSERT INTO dbo.CarLabRequests (CertificateNo, ChassisNo, ResultStatus, BranchId, CreatedUtc)
VALUES (N'2026/01/399999', N'MINIMAL0000000001', 1, 1, DATEADD(HOUR, -3, @now));

/* Edge case: a VIN with a CCR record but no lab request. */
INSERT INTO dbo.VehicleCcrs (CcrNo, Vin, ModelYear, BrandNameEn, ModelNameEn, IsPassed, CreatedBy, RecordedOn)
VALUES (N'CCR-699999', N'ORPHANVIN00000001', N'2025', N'Kia', N'Sportage', NULL, N'seed-script', @now);

COMMIT;

SELECT 'Users' AS [Table], COUNT(*) AS [Rows] FROM dbo.Users
UNION ALL SELECT 'UserRoles', COUNT(*) FROM dbo.UserRoles
UNION ALL SELECT 'UserBranchAuthorizations', COUNT(*) FROM dbo.UserBranchAuthorizations
UNION ALL SELECT 'CarLabRequests', COUNT(*) FROM dbo.CarLabRequests
UNION ALL SELECT 'ApprovalDecisions', COUNT(*) FROM dbo.ApprovalDecisions
UNION ALL SELECT 'VehicleCcrs', COUNT(*) FROM dbo.VehicleCcrs;
