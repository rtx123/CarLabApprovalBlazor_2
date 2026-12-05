/* =====================================================================
   CarLabsDB - inspection test data (run after SeedTestData.sql)
   Fills the vehicle details and lab checklist that the result
   certificate prints: brand, model, colour, vehicle type and class,
   condition (conforming / repaired / non-conforming + damage types)
   and one InspectionResults row per applicable checklist item.

   Scenarios:
     - Passed requests: every item accepted; ~1 in 12 marked "repaired".
     - Failed requests: non-conforming, emission items rejected, and
       damage-specific items rejected (body, chassis, paint, airbags...).
     - Warning lamps carry audible / visual results; a few are left
       unchecked (NULL) as on legacy certificates.
     - Tyre speed rating: only the row for the vehicle's class.
     - The "MINIMAL..." request is left empty on purpose.

   Safe to re-run: only touches requests that have no checklist yet.
   Run with UTF-8 input: sqlcmd ... -f 65001 -i SeedInspectionData.sql
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRAN;

DECLARE @todo TABLE (Id int PRIMARY KEY);
INSERT INTO @todo
SELECT r.Id FROM dbo.CarLabRequests r
WHERE r.ChassisNo NOT LIKE N'MINIMAL%'
  AND NOT EXISTS (SELECT 1 FROM dbo.InspectionResults x WHERE x.CarLabRequestId = r.Id);

/* ------------------------ Vehicle details ------------------------ */
UPDATE r SET
    BrandName   = m.brand,
    ModelName   = m.model,
    VehicleType = m.vtype,
    Category    = m.cat,
    ColorName   = CHOOSE(1 + ISNULL(r.ColorCode, 1) % 12,
                    N'أبيض', N'أسود', N'فضي', N'رمادي', N'أحمر', N'أزرق',
                    N'بني', N'بيج', N'أخضر', N'ذهبي', N'برتقالي', N'كحلي'),
    Condition   = CASE WHEN r.ResultStatus = 3 THEN 3            -- non-conforming
                       WHEN r.Id % 12 = 0 THEN 2                 -- repaired
                       ELSE 1 END,                               -- conforming
    DamageTypes = CASE WHEN r.ResultStatus <> 3 THEN 0
                       ELSE CHOOSE(1 + r.Id % 5, 64, 16, 4, 32, 80) END,   -- Salvage, Crashed, Flooded, Modified, Salvage+Crashed
    RepairFaultType = CASE WHEN r.ResultStatus <> 3 AND r.Id % 12 = 0
                           THEN CHOOSE(1 + r.Id % 3, N'إصلاح صدمة أمامية', N'استبدال باب خلفي', N'إصلاح رفرف أيسر') END,
    ConditionNotes  = CASE WHEN r.ResultStatus <> 3 THEN NULL
                           ELSE CHOOSE(1 + r.Id % 5,
                                N'تعرضت لأضرار هيكلية جسيمة',
                                N'آثار حادث في الجهة الأمامية',
                                N'آثار غرق في المقصورة والمحرك',
                                N'تعديل في نظام المقود',
                                N'أضرار هيكلية وآثار حادث') END
FROM dbo.CarLabRequests r
JOIN @todo t ON t.Id = r.Id
JOIN (VALUES
    (101, N'Mercedes-Benz', N'Actros',       N'نقل',   3),
    (102, N'Toyota',        N'Land Cruiser', N'خصوصي', 1),
    (103, N'Hyundai',       N'Elantra',      N'خصوصي', 1),
    (104, N'Ford',          N'F-150',        N'خصوصي', 2),
    (105, N'BMW',           N'X5',           N'خصوصي', 1),
    (106, N'Land Rover',    N'Range Rover',  N'خصوصي', 1)
) m(maker, brand, model, vtype, cat) ON m.maker = r.MakerCode;

/* --------------------------- Checklist --------------------------- */
INSERT INTO dbo.InspectionResults (CarLabRequestId, InspectionItemId, Passed, AudibleOk, VisualOk)
SELECT r.Id, i.Id,
    CASE
        WHEN r.ResultStatus <> 3 THEN 1
        WHEN i.Id IN (501, 502) THEN 0                                       -- emissions over limit
        WHEN r.DamageTypes & 64 = 64 AND i.Id IN (310, 311) THEN 0           -- salvage: body + chassis
        WHEN r.DamageTypes & 16 = 16 AND i.Id IN (309, 310, 405) THEN 0      -- crashed: paint, body, turn signal
        WHEN r.DamageTypes & 4  = 4  AND i.Id IN (108, 205, 503) THEN 0      -- flooded: airbags, oil leak
        WHEN r.DamageTypes & 32 = 32 AND i.Id IN (101, 114) THEN 0           -- modified: steering
        ELSE 1 END,
    CASE WHEN i.HasSignalModes = 0 THEN NULL
         WHEN r.Id % 9 = 0 THEN NULL                                         -- not checked
         WHEN r.DamageTypes & 4 = 4 AND i.Id = 205 THEN 0
         ELSE 1 END,
    CASE WHEN i.HasSignalModes = 0 THEN NULL
         WHEN r.Id % 9 = 0 THEN NULL
         WHEN r.DamageTypes & 4 = 4 AND i.Id = 205 THEN 0
         ELSE 1 END
FROM dbo.CarLabRequests r
JOIN @todo t ON t.Id = r.Id
JOIN dbo.InspectionItems i ON i.AppliesTo IS NULL OR i.AppliesTo = r.Category;

COMMIT;

SELECT COUNT(DISTINCT CarLabRequestId) AS RequestsWithChecklist,
       COUNT(*)                        AS ResultRows,
       SUM(CASE WHEN Passed = 0 THEN 1 ELSE 0 END) AS RejectedItems
FROM dbo.InspectionResults;
