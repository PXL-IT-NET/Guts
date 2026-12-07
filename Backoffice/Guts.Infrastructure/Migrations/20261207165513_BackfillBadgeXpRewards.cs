using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Guts.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class BackfillBadgeXpRewards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
INSERT INTO [GamificationEvents] ([StudentCourseProfileId], [EventType], [TargetId], [XpEarned], [CreatedAt])
SELECT
    sb.[StudentCourseProfileId],
    9,
    sb.[BadgeType],
    CASE sb.[BadgeType]
        WHEN 1 THEN 20
        WHEN 5 THEN 20
        WHEN 6 THEN 20
        WHEN 7 THEN 20
        WHEN 21 THEN 20
        WHEN 12 THEN 40
        WHEN 15 THEN 40
        WHEN 16 THEN 40
        WHEN 17 THEN 40
        WHEN 19 THEN 40
        WHEN 20 THEN 40
        WHEN 2 THEN 60
        WHEN 4 THEN 60
        WHEN 8 THEN 60
        WHEN 9 THEN 60
        WHEN 14 THEN 60
        WHEN 22 THEN 60
        WHEN 13 THEN 80
        WHEN 18 THEN 80
        WHEN 23 THEN 80
        WHEN 10 THEN 100
        WHEN 11 THEN 100
        ELSE 0
    END,
    sb.[EarnedAt]
FROM [StudentBadges] sb
WHERE sb.[BadgeType] IN (1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23)
  AND NOT EXISTS (
      SELECT 1
      FROM [GamificationEvents] ge
      WHERE ge.[StudentCourseProfileId] = sb.[StudentCourseProfileId]
        AND ge.[EventType] = 9
        AND ge.[TargetId] = sb.[BadgeType]
  );
");

            migrationBuilder.Sql(@"
UPDATE [StudentCourseProfiles]
SET
    [TotalXp] = COALESCE((
        SELECT SUM(ge.[XpEarned])
        FROM [GamificationEvents] ge
        WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
    ), 0),
    [LastXpEarnedAt] = (
        SELECT MAX(ge.[CreatedAt])
        FROM [GamificationEvents] ge
        WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
          AND ge.[XpEarned] > 0
    )
WHERE EXISTS (
    SELECT 1
    FROM [GamificationEvents] ge
    WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
      AND ge.[EventType] = 9
);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
UPDATE [StudentCourseProfiles]
SET
    [TotalXp] = COALESCE((
        SELECT SUM(ge.[XpEarned])
        FROM [GamificationEvents] ge
        WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
          AND ge.[EventType] <> 9
    ), 0),
    [LastXpEarnedAt] = (
        SELECT MAX(ge.[CreatedAt])
        FROM [GamificationEvents] ge
        WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
          AND ge.[EventType] <> 9
          AND ge.[XpEarned] > 0
    )
WHERE EXISTS (
    SELECT 1
    FROM [GamificationEvents] ge
    WHERE ge.[StudentCourseProfileId] = [StudentCourseProfiles].[Id]
      AND ge.[EventType] = 9
);
");

            migrationBuilder.Sql(@"
DELETE FROM [GamificationEvents]
WHERE [EventType] = 9;
");
        }
    }
}
