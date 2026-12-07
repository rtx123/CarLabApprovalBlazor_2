/* =====================================================================
   CarLabsDB - test data: users from the USA, China, Kuwait and Egypt
   Adds 12 users (3 per country) with varied roles, branches, browsers and
   devices, and the activity they generate:
     - CarLabRequests across all 6 branches over the last ~45 days:
       pending, warn window, overdue, approved and rejected.
     - ApprovalDecisions made by the new approvers (branch-authorized).
     - ActivityLogs: sign-ins, page visits, sign-outs and browser locations
       in each user's own city (shows on the logs map), failed sign-ins.
     - AppLogs: approval entries plus warnings / errors for some users
       (red markers on the logs map).
   Run SeedInspectionData.sql afterwards to fill the vehicle details and
   checklist of the new requests.

   IP addresses are from the documentation ranges (RFC 5737).
   Safe to re-run: skips when these users already exist.
   Run with UTF-8 input:
     sqlcmd -S <server> -E -C -d CarLabsDB -f 65001 -i SeedInternationalUsers.sql
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'james.carter@example.test')
BEGIN
    RAISERROR('International test users already exist - seed skipped.', 10, 1);
    RETURN;
END

BEGIN TRAN;

DECLARE @now datetime2 = SYSUTCDATETIME();

/* ---------------------------- Users ---------------------------- */
DECLARE @u TABLE (
    k int PRIMARY KEY, Id int NULL, UserName nvarchar(250), Email nvarchar(256), BranchId int, IsActive bit,
    Country nvarchar(20), City nvarchar(50), Lat decimal(9,6), Lon decimal(9,6), TimeZone nvarchar(64), Lang nvarchar(100),
    Ip nvarchar(64), Browser nvarchar(50), BrowserVersion nvarchar(30), OS nvarchar(50), Device nvarchar(20), Screen nvarchar(20),
    UserAgent nvarchar(512));

INSERT INTO @u (k, UserName, Email, BranchId, IsActive, Country, City, Lat, Lon, TimeZone, Lang, Ip,
                Browser, BrowserVersion, OS, Device, Screen, UserAgent) VALUES
 -- USA
 (1,  N'James Carter',      N'james.carter@example.test',      1, 1, N'USA',    N'New York',      40.712776, -74.005974, N'America/New_York',    N'en-US,en;q=0.9',       N'198.51.100.11',
      N'Chrome', N'131.0', N'Windows 11', N'Desktop', N'1920x1080', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36'),
 (2,  N'Emily Johnson',     N'emily.johnson@example.test',     3, 1, N'USA',    N'San Francisco', 37.774929, -122.419416, N'America/Los_Angeles', N'en-US,en;q=0.9',      N'198.51.100.27',
      N'Safari', N'18.1', N'macOS', N'Desktop', N'1512x982', N'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15'),
 (3,  N'Michael Brown',     N'michael.brown@example.test',     1, 1, N'USA',    N'Houston',       29.760427, -95.369803, N'America/Chicago',     N'en-US,en;q=0.9',       N'198.51.100.53',
      N'Edge', N'131.0', N'Windows 10', N'Desktop', N'1366x768', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0'),
 -- China
 (4,  N'Li Wei',            N'li.wei@example.test',            4, 1, N'China',  N'Beijing',       39.904211, 116.407395, N'Asia/Shanghai',       N'zh-CN,zh;q=0.9,en;q=0.8', N'203.0.113.14',
      N'Chrome', N'130.0', N'Windows 11', N'Desktop', N'2560x1440', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36'),
 (5,  N'Wang Fang',         N'wang.fang@example.test',         6, 1, N'China',  N'Shanghai',      31.230416, 121.473701, N'Asia/Shanghai',       N'zh-CN,zh;q=0.9',       N'203.0.113.36',
      N'Safari', N'18.1', N'iOS', N'Mobile', N'393x852', N'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1'),
 (6,  N'Zhang Min',         N'zhang.min@example.test',         4, 0, N'China',  N'Shenzhen',      22.543096, 114.057865, N'Asia/Shanghai',       N'zh-CN,zh;q=0.9',       N'203.0.113.58',
      N'Chrome', N'129.0', N'Android', N'Mobile', N'412x915', N'Mozilla/5.0 (Linux; Android 14; SM-S918B) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/129.0.0.0 Mobile Safari/537.36'),
 -- Kuwait
 (7,  N'فهد المطيري',       N'fahad.almutairi@example.test',   1, 1, N'Kuwait', N'Kuwait City',   29.375859, 47.977405, N'Asia/Kuwait',          N'ar-KW,ar;q=0.9,en;q=0.8', N'192.0.2.17',
      N'Chrome', N'131.0', N'Windows 11', N'Desktop', N'1920x1080', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36'),
 (8,  N'نورة الرشيدي',      N'noura.alrashidi@example.test',   5, 1, N'Kuwait', N'Hawalli',       29.332790, 48.028620, N'Asia/Kuwait',          N'ar-KW,ar;q=0.9',       N'192.0.2.44',
      N'Safari', N'18.0', N'iPadOS', N'Tablet', N'820x1180', N'Mozilla/5.0 (iPad; CPU OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1'),
 (9,  N'يوسف الكندري',      N'yousef.alkandari@example.test',  1, 1, N'Kuwait', N'Al Ahmadi',     29.076900, 48.083800, N'Asia/Kuwait',          N'ar-KW,ar;q=0.9,en;q=0.7', N'192.0.2.71',
      N'Firefox', N'132.0', N'Windows 10', N'Desktop', N'1680x1050', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:132.0) Gecko/20100101 Firefox/132.0'),
 -- Egypt
 (10, N'أحمد مصطفى',        N'ahmed.mostafa@example.test',     6, 1, N'Egypt',  N'Cairo',         30.044420, 31.235712, N'Africa/Cairo',         N'ar-EG,ar;q=0.9,en;q=0.8', N'203.0.113.201',
      N'Chrome', N'131.0', N'Windows 11', N'Desktop', N'1600x900', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36'),
 (11, N'منى حسن',           N'mona.hassan@example.test',       7, 1, N'Egypt',  N'Alexandria',    31.200092, 29.918739, N'Africa/Cairo',         N'ar-EG,ar;q=0.9',       N'203.0.113.222',
      N'Firefox', N'132.0', N'Windows 11', N'Desktop', N'1920x1080', N'Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:132.0) Gecko/20100101 Firefox/132.0'),
 (12, N'كريم عبدالرحمن',    N'karim.abdelrahman@example.test', 3, 1, N'Egypt',  N'Giza',          30.013056, 31.208853, N'Africa/Cairo',         N'ar-EG,ar;q=0.9,en;q=0.8', N'203.0.113.243',
      N'Chrome', N'131.0', N'Android', N'Mobile', N'360x800', N'Mozilla/5.0 (Linux; Android 13; Redmi Note 12) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36');

INSERT INTO dbo.Users (UserName, Email, BranchId, DigitalSignature, IsActive)
SELECT UserName, Email, BranchId,
       CASE WHEN k IN (1, 4, 7, 10) THEN 0x89504E470D0A1A0A0000000D49484452000000010000000108060000001F15C4890000000D49444154789C6360000002000001E221BC330000000049454E44AE426082 END, -- heads: 1x1 PNG signature
       IsActive
FROM @u ORDER BY k;

UPDATE x SET Id = u.Id FROM @u x JOIN dbo.Users u ON u.Email = x.Email;

-- Heads, delegates and view-only staff in every country; some hold an extra admin role.
INSERT INTO dbo.UserRoles (UserId, RoleId)
SELECT x.Id, r.Id FROM (VALUES
 (1, N'BranchHead'), (2, N'DelegatedApprover'), (3, N'Viewer'), (3, N'LogsViewer'),
 (4, N'BranchHead'), (5, N'DelegatedApprover'), (6, N'Viewer'),
 (7, N'BranchHead'), (7, N'UserStatsViewer'), (8, N'DelegatedApprover'), (9, N'Viewer'), (9, N'UserStatsViewer'),
 (10, N'BranchHead'), (11, N'DelegatedApprover'), (12, N'Viewer')
) v(k, RoleName)
JOIN @u x ON x.k = v.k
JOIN dbo.Roles r ON r.Name = v.RoleName;

INSERT INTO dbo.UserBranchAuthorizations (UserId, BranchId)
SELECT x.Id, v.BranchId FROM (VALUES
 (1,1),(1,3), (2,3), (3,1),
 (4,4),(4,5), (5,6),(5,7), (6,4),
 (7,1),(7,3),(7,4), (8,5), (9,1),
 (10,6),(10,7), (11,7), (12,3)
) v(k, BranchId) JOIN @u x ON x.k = v.k;

/* ------------------------ CarLabRequests ----------------------- */
DECLARE @importers TABLE (k int PRIMARY KEY, name nvarchar(250), bid nvarchar(30), mobile nvarchar(20));
INSERT INTO @importers VALUES
 (0, N'Pacific Auto Export LLC',     N'1010246810', N'0501112233'),
 (1, N'Shanghai Auto Trading Co.',   N'4030135791', N'0552223344'),
 (2, N'Kuwait Motors Co.',           N'2050864202', N'0533344455'),
 (3, N'Nile Cars Import',            N'1010975310', N'0544455566'),
 (4, N'Great Wall Vehicles Est.',    N'3550112358', NULL),
 (5, N'شركة الخليج العالمية للسيارات', N'1010314159', N'0566677788'),
 (6, N'مؤسسة النيل للتجارة',          N'4030271828', N'0577788899');

DECLARE @branches TABLE (k int PRIMARY KEY, id int);
INSERT INTO @branches VALUES (0,1),(1,3),(2,4),(3,5),(4,6),(5,7);

DECLARE @vinPrefix TABLE (k int PRIMARY KEY, p nvarchar(11), maker decimal(18,0));
INSERT INTO @vinPrefix VALUES (0,N'WDB9630201',101),(1,N'JTMHV05J60',102),(2,N'KMHD841CAM',103),(3,N'1FTFW1E50N',104),(4,N'WBA5R1C05L',105),(5,N'SALGA2BE1K',106);

-- Approvers per branch (new users only, each authorized for that branch).
DECLARE @approvers TABLE (BranchId int, n int, k int);
INSERT INTO @approvers VALUES
 (1,0,1),(1,1,7),
 (3,0,1),(3,1,2),(3,2,7),
 (4,0,4),(4,1,7),
 (5,0,4),(5,1,8),
 (6,0,5),(6,1,10),
 (7,0,5),(7,1,10),(7,2,11);

DECLARE @i int = 1, @n int = 72;
DECLARE @branch int, @created datetime2, @passed bit, @state int, @id int, @hours float, @decider int, @vin nvarchar(30), @cnt int;

WHILE @i <= @n
BEGIN
    SET @branch = (SELECT id FROM @branches WHERE k = @i % 6);
    SET @passed = CASE WHEN @i % 6 = 0 THEN 0 ELSE 1 END;
    SET @vin    = (SELECT p FROM @vinPrefix WHERE k = (@i + 2) % 6) + RIGHT('000000' + CAST(500000 + @i AS nvarchar(10)), 7);

    -- 0 = recent pending, 1 = warn window (36-47h), 2 = overdue, 3 = approved, 4 = rejected
    SET @state = CASE
        WHEN @i <= 10 THEN 0
        WHEN @i <= 16 THEN 1
        WHEN @i <= 24 THEN 2
        WHEN @i % 7 = 0 OR @i % 10 = 0 THEN 4
        ELSE 3 END;

    SET @created = CASE @state
        WHEN 0 THEN DATEADD(MINUTE, -(45 + (@i * 173) % (28*60)), @now)
        WHEN 1 THEN DATEADD(MINUTE, -(36*60 + (@i * 97) % (11*60)), @now)
        WHEN 2 THEN DATEADD(HOUR,   -(52 + (@i * 41) % (24*12)), @now)
        ELSE        DATEADD(HOUR,   -(26 + (@i * 59) % (24*44)), @now)
    END;

    INSERT INTO dbo.CarLabRequests
        (CertificateNo, DocRefNo, ChassisNo, RequestNo, ApplicationNo, ApplicationYear, CarSerialNo,
         ImporterName, BusinessId, MobileNo, VehicleCardNo, VehicleCardDate,
         MakerCode, ModelCode, ManufactureYear, ColorCode, VehicleStatus, ImportTypeCode,
         PortCode, DeclarationNo, DeclarationDate, SampleNo, ResultStatus,
         Remarks, RequestDate, CertificateDateGreg, BranchId, CreatedUtc)
    SELECT
        CONCAT('2026/', RIGHT('0' + CAST(@branch AS varchar(2)), 2), '/', 400000 + @i),
        CASE WHEN @i % 5 = 0 THEN NULL ELSE CONCAT('DOC-', 60000 + @i) END,
        @vin,
        CONCAT('REQ-', 80000 + @i),
        CONCAT('APP-', 2000 + @i),
        2026,
        CAST(1 + @i % 20 AS smallint),
        imp.name, imp.bid, imp.mobile,
        CONCAT('VC', 990000 + @i),
        CAST(DATEADD(DAY, -9, @created) AS date),
        (SELECT maker FROM @vinPrefix WHERE k = (@i + 2) % 6),
        CAST(300 + @i % 15 AS decimal(18,0)),
        CAST(2022 + @i % 5 AS smallint),
        CAST(1 + (@i * 5) % 12 AS smallint),
        CAST(1 + @i % 2 AS smallint),
        CAST(1 + @i % 3 AS smallint),
        CAST(10 + @i % 6 AS decimal(18,0)),
        CAST(9200000000 + @i AS bigint),
        CAST(DATEADD(DAY, -4, @created) AS date),
        5000 + @i,
        CASE WHEN @passed = 1 THEN 1 ELSE 3 END,
        CASE WHEN @passed = 0 THEN N'Emission test exceeded limits / تجاوز حدود اختبار الانبعاثات'
             WHEN @i % 9 = 0 THEN N'Imported via sea freight; documents verified.'
             ELSE NULL END,
        CAST(DATEADD(DAY, -2, @created) AS date),
        CAST(@created AS date),
        @branch,
        @created
    FROM @importers imp WHERE imp.k = @i % 7;

    SET @id = SCOPE_IDENTITY();

    IF @state IN (3, 4)
    BEGIN
        SET @cnt = (SELECT COUNT(*) FROM @approvers WHERE BranchId = @branch);
        SET @decider = (SELECT x.Id FROM @approvers a JOIN @u x ON x.k = a.k WHERE a.BranchId = @branch AND a.n = (@i / 6) % @cnt);   -- @i / 6: the branch already follows @i % 6

        -- Mostly within a day or two, some slow, a few very slow.
        SET @hours = CASE WHEN @i % 5 IN (0, 1, 2) THEN 1 + (@i * 13) % 38
                          WHEN @i % 5 = 3 THEN 40 + (@i * 7) % 50
                          ELSE 96 + (@i * 11) % 100 END;
        IF DATEADD(MINUTE, CAST(@hours * 60 AS int), @created) > @now
            SET @hours = DATEDIFF(MINUTE, @created, @now) / 60.0 - 0.5;

        INSERT INTO dbo.ApprovalDecisions (CarLabRequestId, UserId, Decision, Notes, DecidedUtc)
        VALUES (@id, @decider,
                CASE WHEN @state = 4 THEN 2 ELSE 1 END,
                CASE WHEN @state = 4 THEN N'Rejected: customs declaration does not match the chassis number.'
                     WHEN @i % 4 = 0 THEN N'Approved after reviewing the lab report.'
                     ELSE NULL END,
                DATEADD(MINUTE, CAST(@hours * 60 AS int), @created));
    END

    SET @i += 1;
END

/* -------------------------- ActivityLogs ------------------------ */
-- 8 sessions per user over the last ~12 days (the inactive user's end 20 days ago).
-- Each session: sign-in, browser location, a few page visits, and usually a sign-out.
DECLARE @sessions TABLE (k int, s int, StartUtc datetime2);
INSERT INTO @sessions
SELECT x.k, s.n,
       DATEADD(MINUTE, -((s.n - 1) * 2280 + x.k * 41 + 15 + CASE WHEN x.IsActive = 0 THEN 20 * 1440 ELSE 0 END), @now)
FROM @u x CROSS JOIN (VALUES (1),(2),(3),(4),(5),(6),(7),(8)) s(n);

INSERT INTO dbo.ActivityLogs
    (TimestampUtc, Type, UserId, UserName, Email, Path, StatusCode, IpAddress, Details,
     UserAgent, Browser, BrowserVersion, OperatingSystem, DeviceType, Language, ScreenSize, TimeZone,
     Latitude, Longitude, AccuracyMeters, LocationStatus)
SELECT DATEADD(SECOND, st.Sec, ss.StartUtc), st.Type, x.Id, x.UserName, x.Email, st.Path, st.Status, x.Ip, NULL,
       x.UserAgent, x.Browser, x.BrowserVersion, x.OS, x.Device, x.Lang,
       CASE WHEN st.Type = N'Location' THEN x.Screen END,
       CASE WHEN st.Type = N'Location' THEN x.TimeZone END,
       CASE WHEN st.Type = N'Location' THEN x.Lat + ((ss.s * 7 + x.k) % 11 - 5) * 0.0035 END,
       CASE WHEN st.Type = N'Location' THEN x.Lon + ((ss.s * 5 + x.k) % 9 - 4) * 0.0040 END,
       CASE WHEN st.Type = N'Location' THEN CASE WHEN x.Device = N'Desktop' THEN 900 + (ss.s * 137) % 1500 ELSE 8 + (ss.s * 13) % 40 END END,
       CASE WHEN st.Type = N'Location' THEN N'Granted' END
FROM @sessions ss
JOIN @u x ON x.k = ss.k
CROSS APPLY (VALUES
    (0,    N'SignIn',    N'/login',    302, 1),
    (40,   N'Location',  N'/',         NULL, 1),
    (42,   N'PageVisit', N'/',         200, 1),
    (180,  N'PageVisit', N'/requests', 200, 1),
    (900,  N'PageVisit', N'/requests', 200, CASE WHEN ss.s % 2 = 0 THEN 1 ELSE 0 END),
    (1500, N'PageVisit', N'/logs',     200, CASE WHEN x.k IN (3) THEN 1 ELSE 0 END),
    (1500, N'PageVisit', N'/access-denied', 200, CASE WHEN x.k IN (9, 12) AND ss.s IN (2, 5) THEN 1 ELSE 0 END),
    (2400, N'SignOut',   N'/logout',   302, CASE WHEN ss.s > 1 AND ss.s % 3 <> 1 THEN 1 ELSE 0 END)
) st(Sec, Type, Path, Status, Keep)
WHERE st.Keep = 1;

-- Failed sign-ins: a mistyped password before a session, and an unknown account trying from Egypt.
INSERT INTO dbo.ActivityLogs
    (TimestampUtc, Type, UserId, UserName, Email, Path, StatusCode, IpAddress, Details,
     UserAgent, Browser, BrowserVersion, OperatingSystem, DeviceType, Language)
SELECT DATEADD(SECOND, -45, ss.StartUtc), N'SignInFailed', NULL, x.Email, NULL, N'/login', 200, x.Ip,
       N'Invalid user name or password',
       x.UserAgent, x.Browser, x.BrowserVersion, x.OS, x.Device, x.Lang
FROM @sessions ss JOIN @u x ON x.k = ss.k
WHERE (x.k = 4 AND ss.s IN (2, 6)) OR (x.k = 8 AND ss.s = 3) OR (x.k = 11 AND ss.s = 1)
UNION ALL
SELECT DATEADD(MINUTE, -v.m, @now), N'SignInFailed', NULL, N'admin', NULL, N'/login', 200, N'203.0.113.250',
       N'Invalid user name or password',
       N'Mozilla/5.0 (X11; Linux x86_64; rv:128.0) Gecko/20100101 Firefox/128.0', N'Firefox', N'128.0', N'Linux', N'Desktop', N'en-US'
FROM (VALUES (95), (93), (90)) v(m)
UNION ALL  -- the inactive user still tries to sign in
SELECT DATEADD(HOUR, -5, @now), N'SignInFailed', NULL, x.Email, NULL, N'/login', 200, x.Ip,
       N'Account is inactive',
       x.UserAgent, x.Browser, x.BrowserVersion, x.OS, x.Device, x.Lang
FROM @u x WHERE x.k = 6;

/* ---------------------------- AppLogs --------------------------- */
-- One information entry per decision.
INSERT INTO dbo.AppLogs (TimestampUtc, Level, Category, EventId, Message, UserId, UserName, RequestMethod, RequestPath, IpAddress, TraceId, MachineName)
SELECT d.DecidedUtc, N'Information', N'BlazorApp.Infrastructure.Services.RequestService', 0,
       CONCAT(N'Request ', r.CertificateNo, N' ', CASE d.Decision WHEN 1 THEN N'approved' ELSE N'rejected' END, N' by ', x.UserName),
       x.Id, x.UserName, N'POST', N'/_blazor', x.Ip, LOWER(CONVERT(nvarchar(64), NEWID())), N'APP-SRV-01'
FROM dbo.ApprovalDecisions d
JOIN dbo.CarLabRequests r ON r.Id = d.CarLabRequestId
JOIN @u x ON x.Id = d.UserId;

-- Warnings and errors for some users.
INSERT INTO dbo.AppLogs (TimestampUtc, Level, Category, EventId, EventName, Message, Exception, UserId, UserName, RequestMethod, RequestPath, IpAddress, TraceId, MachineName)
SELECT DATEADD(MINUTE, -v.MinAgo, @now), v.Level, v.Category, v.EventId, v.EventName, v.Message, v.Exception,
       x.Id, x.UserName, v.Method, v.Path, x.Ip, LOWER(CONVERT(nvarchar(64), NEWID())), N'APP-SRV-01'
FROM (VALUES
 (4,  130,  N'Error',   N'BlazorApp.Infrastructure.Pdf.CertificatePdfService', 1001, N'PdfTimeout',
      N'Generating the certificate PDF for request 2026/04/400002 timed out after 30 seconds',
      N'System.TimeoutException: The operation has timed out.' + CHAR(10) + N'   at BlazorApp.Infrastructure.Pdf.CertificatePdfService.RenderAsync(Int32 requestId, CancellationToken ct)', N'GET', N'/requests'),
 (4,  2900, N'Error',   N'BlazorApp.Infrastructure.Pdf.CertificatePdfService', 1001, N'PdfTimeout',
      N'Generating the certificate PDF for request 2026/05/400009 timed out after 30 seconds',
      N'System.TimeoutException: The operation has timed out.', N'GET', N'/requests'),
 (4,  6100, N'Warning', N'Microsoft.AspNetCore.SignalR.HubConnectionHandler', 2, N'SlowConnection',
      N'Circuit latency above 2000 ms for 3 consecutive pings', NULL, N'POST', N'/_blazor'),
 (5,  410,  N'Error',   N'Microsoft.AspNetCore.Components.Server.Circuits.CircuitHost', 111, N'CircuitUnhandledException',
      N'Unhandled exception in circuit while rendering /requests',
      N'System.Threading.Tasks.TaskCanceledException: A task was canceled.', N'POST', N'/_blazor'),
 (11, 75,   N'Error',   N'BlazorApp.Infrastructure.Services.RequestService', 2001, N'DecisionConflict',
      N'Approval of request 2026/07/400005 failed: it was already decided by another user',
      N'Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException: The database operation was expected to affect 1 row(s), but actually affected 0 row(s).', N'POST', N'/_blazor'),
 (3,  220,  N'Warning', N'BlazorApp.Web.Auth.AccessGuard', 3001, N'AccessDenied',
      N'User tried to open /users without the UserAdmin role', NULL, N'GET', N'/users'),
 (3,  4100, N'Warning', N'BlazorApp.Web.Auth.AccessGuard', 3001, N'AccessDenied',
      N'User tried to open /users without the UserAdmin role', NULL, N'GET', N'/users'),
 (9,  300,  N'Warning', N'BlazorApp.Web.Auth.AccessGuard', 3001, N'AccessDenied',
      N'User tried to approve a request without an approver role', NULL, N'POST', N'/_blazor'),
 (12, 1500, N'Warning', N'BlazorApp.Web.Auth.AccessGuard', 3001, N'AccessDenied',
      N'User tried to open /logs without the LogsViewer role', NULL, N'GET', N'/logs'),
 (10, 50,   N'Information', N'BlazorApp.Infrastructure.Pdf.CertificatePdfService', 1000, N'PdfCreated',
      N'Certificate PDF created for request 2026/06/400004', NULL, N'GET', N'/requests')
) v(k, MinAgo, Level, Category, EventId, EventName, Message, Exception, Method, Path)
JOIN @u x ON x.k = v.k;

COMMIT;

SELECT x.Country, x.UserName, x.Email, x.IsActive,
       (SELECT STRING_AGG(r.Name, N', ') FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.Id = ur.RoleId WHERE ur.UserId = x.Id) AS Roles,
       (SELECT COUNT(*) FROM dbo.ApprovalDecisions d WHERE d.UserId = x.Id) AS Decisions,
       (SELECT COUNT(*) FROM dbo.ActivityLogs a WHERE a.UserId = x.Id) AS Activity
FROM @u x ORDER BY x.k;
