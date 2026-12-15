SELECT
    SUM(CASE WHEN LastLoginDate >= DATEADD(DAY, -7, GETDATE()) THEN 1 ELSE 0 END) AS UsersLast7Days,
    SUM(CASE WHEN LastLoginDate >= DATEADD(DAY, -3, GETDATE()) THEN 1 ELSE 0 END) AS UsersLast3Days
FROM dbo.SectorumUser
WHERE Active = 1;
