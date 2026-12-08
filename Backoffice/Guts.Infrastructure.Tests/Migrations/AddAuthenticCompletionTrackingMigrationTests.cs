using System.Linq;
using System.Threading.Tasks;
using Guts.Infrastructure.Migrations;
using Guts.Infrastructure.Tests.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NUnit.Framework;

namespace Guts.Infrastructure.Tests.Migrations;

[TestFixture]
public class AddAuthenticCompletionTrackingMigrationTests
{
    private class TestAddAuthenticCompletionTracking : AddAuthenticCompletionTracking
    {
        public void ApplyUp(MigrationBuilder builder) => Up(builder);
        public void ApplyDown(MigrationBuilder builder) => Down(builder);
    }

    private SqliteConnection _connection;

    [SetUp]
    public void SetUp()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    [TearDown]
    public void TearDown()
    {
        _connection?.Close();
        _connection?.Dispose();
    }

    private GutsContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<GutsContext>()
            .UseSqlite(_connection)
            .Options;

        return new GutsContext(options);
    }

    [Test]
    public async Task Up_ShouldAddAuthenticityColumnsWithExpectedDefaults()
    {
        await using (var initContext = CreateDbContext())
        {
            await initContext.Database.EnsureCreatedAsync();
        }

        // Seed course/period/user then reset the two altered tables to their pre-migration schema
        var seeder = new TestDataSeeder(CreateDbContext);
        var (course, period) = await seeder.SeedCourseAndActivePeriodAsync("NET-AUTH");
        var user = await seeder.SeedUserAsync("Test", "Student");

        await using (var preContext = CreateDbContext())
        {
            await preContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF;");
            await preContext.Database.ExecuteSqlRawAsync("DROP TABLE CourseGamificationConfigs;");
            await preContext.Database.ExecuteSqlRawAsync("DROP TABLE StudentCourseProfiles;");
            await preContext.Database.ExecuteSqlRawAsync("""
                CREATE TABLE CourseGamificationConfigs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    CourseId INTEGER NOT NULL,
                    IsGamificationEnabled INTEGER NOT NULL,
                    IsWeeklyStreakEnabled INTEGER NOT NULL,
                    IsLeaderboardEnabled INTEGER NOT NULL,
                    IsClassCompetitionEnabled INTEGER NOT NULL,
                    IsTeamSynergyEnabled INTEGER NOT NULL,
                    IsBadgesEnabled INTEGER NOT NULL
                );
                """);
            await preContext.Database.ExecuteSqlRawAsync("""
                CREATE TABLE StudentCourseProfiles (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER NOT NULL,
                    CourseId INTEGER NOT NULL,
                    PeriodId INTEGER NOT NULL,
                    ClassGroupId INTEGER NULL,
                    ShowInLeaderBoard INTEGER NOT NULL,
                    UsePseudonym INTEGER NOT NULL,
                    Pseudonym TEXT NULL,
                    Avatar TEXT NULL,
                    TotalXp INTEGER NOT NULL,
                    LastActiveDate TEXT NULL,
                    LastLeaderboardVisitDate TEXT NULL,
                    BestHallOfFameRank INTEGER NULL,
                    BestHallOfFameTier INTEGER NOT NULL DEFAULT 0,
                    TotalGreenTests INTEGER NOT NULL DEFAULT 0,
                    LastXpEarnedAt TEXT NULL,
                    CurrentWeeklyStreak INTEGER NOT NULL DEFAULT 0,
                    BestWeeklyStreak INTEGER NOT NULL DEFAULT 0,
                    StreakLastActiveYear INTEGER NULL,
                    StreakLastActiveWeek INTEGER NULL
                );
                """);
            await preContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");

            await preContext.Database.ExecuteSqlRawAsync(
                "INSERT INTO CourseGamificationConfigs (CourseId, IsGamificationEnabled, IsWeeklyStreakEnabled, IsLeaderboardEnabled, IsClassCompetitionEnabled, IsTeamSynergyEnabled, IsBadgesEnabled) VALUES ({0}, 1, 1, 1, 1, 1, 1);",
                course.Id);
            await preContext.Database.ExecuteSqlRawAsync(
                "INSERT INTO StudentCourseProfiles (UserId, CourseId, PeriodId, ShowInLeaderBoard, UsePseudonym, Pseudonym, Avatar, TotalXp, TotalGreenTests, LastActiveDate) VALUES ({0}, {1}, {2}, 1, 1, 'Alias', 'CodeCat', 50, 5, '2026-12-01T00:00:00Z');",
                user.Id, course.Id, period.Id);

            var sqlGenerator = preContext.GetService<IMigrationsSqlGenerator>();
            var upOps = BuildOps(b => new TestAddAuthenticCompletionTracking().ApplyUp(b), preContext.Database.ProviderName);
            foreach (var cmd in sqlGenerator.Generate(upOps))
            {
                await preContext.Database.ExecuteSqlRawAsync(cmd.CommandText);
            }
        }

        // Verify defaults on existing rows via EF
        await using var verifyContext = CreateDbContext();
        var config = await verifyContext.CourseGamificationConfigs.FirstOrDefaultAsync(c => c.CourseId == course.Id);
        var profile = await verifyContext.StudentCourseProfiles.FirstOrDefaultAsync(p => p.UserId == user.Id);

        Assert.That(config, Is.Not.Null);
        Assert.That(config.RequireAuthenticCompletion, Is.True);
        Assert.That(profile, Is.Not.Null);
        Assert.That(profile.NonAuthenticCompletionsCount, Is.EqualTo(0));
        Assert.That(profile.LastRetroactiveXpAdjustmentAmount, Is.Null);
        Assert.That(profile.LastRetroactiveXpAdjustmentDate, Is.Null);
    }

    [Test]
    public void Down_ShouldDropAllFourAuthenticityColumns()
    {
        var downBuilder = new MigrationBuilder("Microsoft.EntityFrameworkCore.SqlServer");
        new TestAddAuthenticCompletionTracking().ApplyDown(downBuilder);

        var dropped = downBuilder.Operations.OfType<DropColumnOperation>().Select(o => $"{o.Table}.{o.Name}").ToList();
        Assert.That(dropped, Is.EquivalentTo(new[]
        {
            "StudentCourseProfiles.LastRetroactiveXpAdjustmentAmount",
            "StudentCourseProfiles.LastRetroactiveXpAdjustmentDate",
            "StudentCourseProfiles.NonAuthenticCompletionsCount",
            "CourseGamificationConfigs.RequireAuthenticCompletion"
        }));
    }

    private static System.Collections.Generic.IReadOnlyList<MigrationOperation> BuildOps(
        System.Action<MigrationBuilder> action,
        string providerName)
    {
        var builder = new MigrationBuilder(providerName);
        action(builder);
        return builder.Operations;
    }

    [Test]
    public void Context_ShouldNotHavePendingModelChanges()
    {
        var options = new DbContextOptionsBuilder<GutsContext>()
            .UseSqlServer("Server=(localdb)\\mssqllocaldb;Database=dummy;Trusted_Connection=True;")
            .Options;
        using var context = new GutsContext(options);
        Assert.That(context.Database.HasPendingModelChanges(), Is.False);
    }
}
