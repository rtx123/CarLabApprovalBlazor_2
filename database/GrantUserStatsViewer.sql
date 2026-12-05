/* =====================================================================
   CarLabsDB - give users access to the users section of the dashboard

   The UserStatsViewer role (Id 7, no approval rights) is created by the
   UserStatsViewerRole migration. This script adds it to the users below,
   keeping their existing roles. Safe to re-run.
   The user must sign out and in again for the new role to apply.

   Run: sqlcmd -S <server> -d CarLabsDB -E -f 65001 -i GrantUserStatsViewer.sql
   ===================================================================== */
SET NOCOUNT ON;

INSERT INTO dbo.UserRoles (UserId, RoleId)
SELECT u.Id, r.Id
FROM dbo.Users u
JOIN dbo.Roles r ON r.Name = N'UserStatsViewer'
WHERE u.UserName IN (N'n.enezi')
  AND NOT EXISTS (SELECT 1 FROM dbo.UserRoles x WHERE x.UserId = u.Id AND x.RoleId = r.Id);

PRINT CONCAT(@@ROWCOUNT, ' user(s) given the UserStatsViewer role.');

SELECT u.UserName, r.Name AS Role, r.CanApprove
FROM dbo.Users u
JOIN dbo.UserRoles ur ON ur.UserId = u.Id
JOIN dbo.Roles r ON r.Id = ur.RoleId
WHERE u.UserName IN (N'n.enezi')
ORDER BY u.UserName, r.Name;
