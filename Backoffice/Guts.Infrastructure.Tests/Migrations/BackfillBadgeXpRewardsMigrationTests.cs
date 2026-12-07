using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Domain.GamificationAggregate.Profiles;
using Guts.Infrastructure.Migrations;
using Guts.Infrastructure.Tests.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;

namespace Guts.Infrastructure.Tests.Migrations;

[TestFixture]
internal class BackfillBadgeXpRewardsMigrationTests : RepositoryTestsBase
{
    private class TestBackfillBadgeXpRewards : BackfillBadgeXpRewards
    {
        public void ApplyUp(MigrationBuilder builder) => Up(builder);
        public void ApplyDown(MigrationBuilder builder) => Down(builder);
    }

    private async Task ExecuteMigrationAsync(Action<TestBackfillBadgeXpRewards, MigrationBuilder> applyAction)
    {
        await using var context = CreateDbContext();
        var builder = new MigrationBuilder(context.Database.ProviderName);
        applyAction(new TestBackfillBadgeXpRewards(), builder);

        var sqlGenerator = context.GetService<IMigrationsSqlGenerator>();
        foreach (var command in sqlGenerator.Generate(builder.Operations))
        {
            await context.Database.ExecuteSqlRawAsync(command.CommandText);
        }
    }

    private static async Task InsertRawStudentBadgeAsync(GutsContext context, int profileId, int badgeType, DateTime earnedAt)
    {
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [StudentBadges] ([StudentCourseProfileId], [BadgeType], [EarnedAt]) VALUES ({profileId}, {badgeType}, {earnedAt})");
    }

    [Test]
    public async Task Up_ShouldBackfillBadgeEarnedEventsAndTotalXpForAll22BadgesMatchingDomainModel()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync("NET1");
        var user = await Seeder.SeedUserAsync("Alice", "Badges");
        var t1 = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        int profileId;
        var expectedBadgeTimestamps = new Dictionary<int, DateTime>();

        await using (var seedContext = CreateDbContext())
        {
            var profile = new StudentCourseProfile(user.Id, course.Id, period.Id);
            profile.AwardPassedTestXp(101, t1, isStreakEnabled: false, isBadgesEnabled: false); // 10 XP
            seedContext.StudentCourseProfiles.Add(profile);
            await seedContext.SaveChangesAsync();
            profileId = profile.Id;

            // Insert pre-migration StudentBadges rows spanning timestamps before and after t1
            for (int i = 0; i < Badge.All.Count; i++)
            {
                var badge = Badge.All[i];
                var earnedAt = t1.AddDays(i - 5);
                expectedBadgeTimestamps[badge.Value] = earnedAt;
                await InsertRawStudentBadgeAsync(seedContext, profileId, badge.Value, earnedAt);
            }

            // Unknown BadgeType should be safely skipped (0 XP, no event)
            await InsertRawStudentBadgeAsync(seedContext, profileId, 999, t1.AddDays(30));
        }

        await ExecuteMigrationAsync((m, b) => m.ApplyUp(b));

        await using var verifyContext = CreateDbContext();
        var updatedProfile = await verifyContext.StudentCourseProfiles
            .Include(p => p.Events)
            .SingleAsync(p => p.Id == profileId);

        var badgeEvents = updatedProfile.Events
            .Where(e => e.EventType == GamificationEventType.BadgeEarned)
            .ToList();

        Assert.That(badgeEvents, Has.Count.EqualTo(Badge.All.Count));
        Assert.That(badgeEvents.Any(e => e.TargetId == 999), Is.False);

        foreach (var badge in Badge.All)
        {
            var evt = badgeEvents.SingleOrDefault(e => e.TargetId == badge.Value);
            Assert.That(evt, Is.Not.Null, $"Expected BadgeEarned event for {badge.Name} ({badge.Value}).");
            Assert.That(evt.XpEarned, Is.EqualTo(badge.XpReward), $"XP mismatch for {badge.Name}.");
            Assert.That(evt.CreatedAt, Is.EqualTo(expectedBadgeTimestamps[badge.Value]), $"CreatedAt mismatch for {badge.Name}.");
        }

        int expectedTotalXp = 10 + Badge.All.Sum(b => b.XpReward);
        Assert.That(updatedProfile.TotalXp, Is.EqualTo(expectedTotalXp));
        Assert.That(updatedProfile.LastXpEarnedAt, Is.EqualTo(expectedBadgeTimestamps.Values.Max()));
    }

    [Test]
    public async Task Up_ShouldBeIdempotent_SkipExistingBadgeEvents_PreserveNewerLastXpEarnedAt_AndLeaveProfilesWithoutBadgesUntouched()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync("NET1");
        var user1 = await Seeder.SeedUserAsync("Bob", "Existing");
        var user2 = await Seeder.SeedUserAsync("Charlie", "NoBadges");

        var t1 = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        int profile1Id;
        int profile2Id;

        await using (var seedContext = CreateDbContext())
        {
            // Student 1: already has FirstSpark badge + BadgeEarned event (20 XP at t1), PassedTest (10 XP at t2),
            // and a historical CleanSweep badge (at t1) missing its BadgeEarned event -> TotalXp starts at 30, LastXpEarnedAt = t2
            var profile1 = new StudentCourseProfile(user1.Id, course.Id, period.Id);
            profile1.AwardBadge(Badge.FirstSpark, t1); // +20 XP
            profile1.AwardPassedTestXp(101, t2, isStreakEnabled: false, isBadgesEnabled: false); // +10 XP
            seedContext.StudentCourseProfiles.Add(profile1);

            // Student 2: PassedTest (10 XP at t1), no badges
            var profile2 = new StudentCourseProfile(user2.Id, course.Id, period.Id);
            profile2.AwardPassedTestXp(101, t1, isStreakEnabled: false, isBadgesEnabled: false);
            seedContext.StudentCourseProfiles.Add(profile2);

            await seedContext.SaveChangesAsync();
            profile1Id = profile1.Id;
            profile2Id = profile2.Id;

            await InsertRawStudentBadgeAsync(seedContext, profile1Id, Badge.CleanSweep.Value, t1);
        }

        // Run Up twice to verify idempotency
        await ExecuteMigrationAsync((m, b) => m.ApplyUp(b));
        await ExecuteMigrationAsync((m, b) => m.ApplyUp(b));

        await using var verifyContext = CreateDbContext();
        var loaded1 = await verifyContext.StudentCourseProfiles
            .Include(p => p.Events)
            .SingleAsync(p => p.Id == profile1Id);

        var p1BadgeEvents = loaded1.Events.Where(e => e.EventType == GamificationEventType.BadgeEarned).ToList();
        Assert.That(p1BadgeEvents, Has.Count.EqualTo(2));
        Assert.That(p1BadgeEvents.Single(e => e.TargetId == Badge.FirstSpark.Value).XpEarned, Is.EqualTo(20));
        Assert.That(p1BadgeEvents.Single(e => e.TargetId == Badge.CleanSweep.Value).XpEarned, Is.EqualTo(60));
        Assert.That(loaded1.TotalXp, Is.EqualTo(90)); // 20 + 10 + 60
        Assert.That(loaded1.LastXpEarnedAt, Is.EqualTo(t2)); // Preserves newer t2 over older t1 badge timestamp

        var loaded2 = await verifyContext.StudentCourseProfiles
            .Include(p => p.Events)
            .SingleAsync(p => p.Id == profile2Id);

        Assert.That(loaded2.Events.Any(e => e.EventType == GamificationEventType.BadgeEarned), Is.False);
        Assert.That(loaded2.TotalXp, Is.EqualTo(10));
        Assert.That(loaded2.LastXpEarnedAt, Is.EqualTo(t1));
    }

    [Test]
    public async Task Down_ShouldRemoveBadgeEarnedEventsAndRestoreTotalXpAndLastXpEarnedAt()
    {
        var (course, period) = await Seeder.SeedCourseAndActivePeriodAsync("NET1");
        var user1 = await Seeder.SeedUserAsync("Dana", "WithTest");
        var user2 = await Seeder.SeedUserAsync("Eve", "BadgeOnly");

        var t1 = new DateTime(2026, 10, 10, 12, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        int profile1Id;
        int profile2Id;

        await using (var seedContext = CreateDbContext())
        {
            var profile1 = new StudentCourseProfile(user1.Id, course.Id, period.Id);
            profile1.AwardPassedTestXp(101, t1, isStreakEnabled: false, isBadgesEnabled: false); // 10 XP at t1
            seedContext.StudentCourseProfiles.Add(profile1);

            var profile2 = new StudentCourseProfile(user2.Id, course.Id, period.Id); // 0 XP, null LastXpEarnedAt
            seedContext.StudentCourseProfiles.Add(profile2);

            await seedContext.SaveChangesAsync();
            profile1Id = profile1.Id;
            profile2Id = profile2.Id;

            await InsertRawStudentBadgeAsync(seedContext, profile1Id, Badge.CleanSweep.Value, t2);
            await InsertRawStudentBadgeAsync(seedContext, profile2Id, Badge.SprintGold.Value, t2);
        }

        await ExecuteMigrationAsync((m, b) => m.ApplyUp(b));

        await using (var midContext = CreateDbContext())
        {
            var p1AfterUp = await midContext.StudentCourseProfiles.SingleAsync(p => p.Id == profile1Id);
            var p2AfterUp = await midContext.StudentCourseProfiles.SingleAsync(p => p.Id == profile2Id);
            Assert.That(p1AfterUp.TotalXp, Is.EqualTo(70));
            Assert.That(p1AfterUp.LastXpEarnedAt, Is.EqualTo(t2));
            Assert.That(p2AfterUp.TotalXp, Is.EqualTo(100));
            Assert.That(p2AfterUp.LastXpEarnedAt, Is.EqualTo(t2));
        }

        await ExecuteMigrationAsync((m, b) => m.ApplyDown(b));

        await using var verifyContext = CreateDbContext();
        var badgeEventsRemaining = await verifyContext.GamificationEvents
            .CountAsync(e => e.EventType == GamificationEventType.BadgeEarned);
        Assert.That(badgeEventsRemaining, Is.Zero);

        var p1AfterDown = await verifyContext.StudentCourseProfiles
            .Include(p => p.Badges)
            .SingleAsync(p => p.Id == profile1Id);
        Assert.That(p1AfterDown.Badges, Has.Count.EqualTo(1));
        Assert.That(p1AfterDown.TotalXp, Is.EqualTo(10));
        Assert.That(p1AfterDown.LastXpEarnedAt, Is.EqualTo(t1));

        var p2AfterDown = await verifyContext.StudentCourseProfiles
            .Include(p => p.Badges)
            .SingleAsync(p => p.Id == profile2Id);
        Assert.That(p2AfterDown.Badges, Has.Count.EqualTo(1));
        Assert.That(p2AfterDown.TotalXp, Is.Zero);
        Assert.That(p2AfterDown.LastXpEarnedAt, Is.Null);
    }
}
