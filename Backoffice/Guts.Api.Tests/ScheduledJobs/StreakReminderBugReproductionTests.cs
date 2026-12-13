using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;
using Guts.Api.ScheduledJobs;
using Guts.Application.Communication;
using Guts.Application.Repositories;
using Guts.Application.Services;
using Guts.Bootstrapper;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.CourseAggregate;
using Guts.Domain.GamificationAggregate.Configuration;
using Guts.Domain.GamificationAggregate.Profiles;
using Guts.Domain.MessageTrackerAggregate;
using Guts.Domain.PeriodAggregate;
using Guts.Domain.TestAggregate;
using Guts.Domain.TopicAggregate;
using Guts.Domain.UserAggregate;
using Guts.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;

namespace Guts.Api.Tests.ScheduledJobs;

[TestFixture]
public class StreakReminderBugReproductionTests
{
    [Test]
    public void StagingConfiguration_ShouldDisableReminderJobsInScheduledJobsOptions()
    {
        IConfiguration legacyConfiguration = new ConfigurationBuilder()
            .SetBasePath(TestContext.CurrentContext.TestDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["StreakReminders:Enabled"] = "false",
                ["PeerAssessmentReminders:Enabled"] = "false"
            })
            .Build();

        var legacyOptions = new ScheduledJobsOptions();
        legacyConfiguration.GetSection(ScheduledJobsOptions.SectionName).Bind(legacyOptions);
        Assert.That(legacyOptions.Jobs["StreakReminder"].Enabled, Is.True,
            "Legacy 'StreakReminders' section must not override ScheduledJobs:Jobs:StreakReminder.");
        Assert.That(legacyOptions.Jobs["PeerAssessmentReminder"].Enabled, Is.True,
            "Legacy 'PeerAssessmentReminders' section must not override ScheduledJobs:Jobs:PeerAssessmentReminder.");

        IConfiguration configuration = new ConfigurationBuilder()
            .SetBasePath(TestContext.CurrentContext.TestDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["ScheduledJobs:Jobs:StreakReminder:Enabled"] = "false",
                ["ScheduledJobs:Jobs:PeerAssessmentReminder:Enabled"] = "false"
            })
            .Build();

        var options = new ScheduledJobsOptions();
        configuration.GetSection(ScheduledJobsOptions.SectionName).Bind(options);

        Assert.That(options.Jobs.ContainsKey("StreakReminder"), Is.True);
        Assert.That(options.Jobs["StreakReminder"].Enabled, Is.False,
            "Staging should disable StreakReminder under ScheduledJobs:Jobs:StreakReminder:Enabled (legacy 'StreakReminders' section is ignored).");

        Assert.That(options.Jobs.ContainsKey("PeerAssessmentReminder"), Is.True);
        Assert.That(options.Jobs["PeerAssessmentReminder"].Enabled, Is.False,
            "Staging should disable PeerAssessmentReminder under ScheduledJobs:Jobs:PeerAssessmentReminder:Enabled (legacy 'PeerAssessmentReminders' section is ignored).");
        Assert.That(options.Jobs["SprintLeaderboard"].Enabled, Is.True);
        Assert.That(options.Jobs["TestRunPruning"].Enabled, Is.True);

        if (File.Exists(Path.Combine(TestContext.CurrentContext.TestDirectory, "appsettings.Staging.json")))
        {
            IConfiguration fileConfiguration = new ConfigurationBuilder()
                .SetBasePath(TestContext.CurrentContext.TestDirectory)
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile("appsettings.Staging.json", optional: false)
                .Build();

            var fileOptions = new ScheduledJobsOptions();
            fileConfiguration.GetSection(ScheduledJobsOptions.SectionName).Bind(fileOptions);
            Assert.That(fileOptions.Jobs["StreakReminder"].Enabled, Is.False);
            Assert.That(fileOptions.Jobs["PeerAssessmentReminder"].Enabled, Is.False);
        }
    }

    [Test]
    public void DevelopmentConfiguration_ShouldDisableAllScheduledJobsInScheduledJobsOptions()
    {
        string[] allJobNames = ["SprintLeaderboard", "StreakReminder", "PeerAssessmentReminder", "TestRunPruning"];

        var overrides = allJobNames.ToDictionary(
            jobName => $"ScheduledJobs:Jobs:{jobName}:Enabled",
            _ => "false");

        IConfiguration configuration = new ConfigurationBuilder()
            .SetBasePath(TestContext.CurrentContext.TestDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddInMemoryCollection(overrides)
            .Build();

        var options = new ScheduledJobsOptions();
        configuration.GetSection(ScheduledJobsOptions.SectionName).Bind(options);

        foreach (string jobName in allJobNames)
        {
            Assert.That(options.Jobs.ContainsKey(jobName), Is.True, $"Missing configuration for job '{jobName}'.");
            Assert.That(options.Jobs[jobName].Enabled, Is.False,
                $"Development should disable '{jobName}' so local restored DB backups never trigger background jobs or emails.");
        }

        if (File.Exists(Path.Combine(TestContext.CurrentContext.TestDirectory, "appsettings.Development.json")))
        {
            IConfiguration fileConfiguration = new ConfigurationBuilder()
                .SetBasePath(TestContext.CurrentContext.TestDirectory)
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile("appsettings.Development.json", optional: false)
                .Build();

            var fileOptions = new ScheduledJobsOptions();
            fileConfiguration.GetSection(ScheduledJobsOptions.SectionName).Bind(fileOptions);

            foreach (string jobName in allJobNames)
            {
                Assert.That(fileOptions.Jobs.ContainsKey(jobName), Is.True, $"Missing configuration for job '{jobName}'.");
                Assert.That(fileOptions.Jobs[jobName].Enabled, Is.False,
                    $"Development should disable '{jobName}' so local restored DB backups never trigger background jobs or emails.");
            }
        }
    }

    [Test]
    public void AddScheduledJobs_ShouldRegisterSyncHostedServiceBeforeQuartzHostedService()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>())
            .Build();

        var services = new ServiceCollection();
        services.AddScheduledJobs(configuration);

        var hostedServices = services
            .Where(sd => sd.ServiceType == typeof(IHostedService))
            .ToList();

        int syncIndex = hostedServices.FindIndex(sd => sd.ImplementationType == typeof(ScheduledJobsSyncHostedService));
        int quartzIndex = hostedServices.FindIndex(sd => sd.ImplementationType?.Name == "QuartzHostedService");

        Assert.That(syncIndex, Is.GreaterThanOrEqualTo(0), "ScheduledJobsSyncHostedService must be registered.");
        Assert.That(quartzIndex, Is.GreaterThanOrEqualTo(0), "QuartzHostedService must be registered.");
        Assert.That(syncIndex, Is.LessThan(quartzIndex),
            "ScheduledJobsSyncHostedService must start before QuartzHostedService so disabled or updated jobs are synced/paused before Quartz fires misfired triggers.");
    }

    [Test]
    public void DockerComposeOverride_ShouldDisableScheduledJobsWhenUsingLocalhostMailUrl()
    {
        string overrideFilePath = FindUpwards("docker-compose.override.yml", TestContext.CurrentContext.TestDirectory);
        Assert.That(overrideFilePath, Is.Not.Null, "Could not locate docker-compose.override.yml from test directory.");

        string content = File.ReadAllText(overrideFilePath!);
        Assert.That(content, Does.Contain("Mail__webappbaseurl=http://localhost:4200/"));
        Assert.That(content, Does.Contain("ScheduledJobs__Jobs__StreakReminder__Enabled=false"),
            "Local docker-compose.override.yml uses http://localhost:4200/ for Mail__webappbaseurl and must disable StreakReminder so local restored DB backups do not email students.");
    }

    [Test]
    public async Task SendStreakRemindersAsync_WhenUpToDateProfileVsStaleBackupSnapshot_ReproducesStudentReportEmail()
    {
        // Arrange shared course & assignments matching the student's report:
        // Course 2, Lab 07 - Routing - Route98 (12 tests), Lab 08 - Views and Forms - SmurfApp (10 tests)
        var period = Mock.Of<IPeriod>(p => p.Id == 1);
        var course = new Course { Id = 2, Code = "DOTNET", Name = ".NET Advanced" };
        var config = new CourseGamificationConfig(2)
        {
            IsGamificationEnabled = true,
            IsWeeklyStreakEnabled = true
        };

        List<Test> lab07Tests = Enumerable.Range(7001, 12)
            .Select(id => new Test { Id = id, TestName = $"Route98Test{id}" })
            .ToList();
        var lab07Assignment = new Assignment
        {
            Id = 70,
            Code = "07",
            Description = "Routing - Route98",
            Tests = lab07Tests
        };
        var lab07TopicMock = new Mock<ITopic>();
        lab07TopicMock.SetupGet(t => t.Id).Returns(7);
        lab07TopicMock.SetupGet(t => t.Code).Returns((Code)"Lab07");
        lab07TopicMock.SetupGet(t => t.Description).Returns("Lab 07");
        lab07TopicMock.SetupGet(t => t.Assignments).Returns(new List<Assignment> { lab07Assignment });

        List<Test> lab08Tests = Enumerable.Range(8001, 10)
            .Select(id => new Test { Id = id, TestName = $"SmurfAppTest{id}" })
            .ToList();
        var lab08Assignment = new Assignment
        {
            Id = 80,
            Code = "08",
            Description = "Views and Forms - SmurfApp",
            Tests = lab08Tests
        };
        var lab08TopicMock = new Mock<ITopic>();
        lab08TopicMock.SetupGet(t => t.Id).Returns(8);
        lab08TopicMock.SetupGet(t => t.Code).Returns((Code)"Lab08");
        lab08TopicMock.SetupGet(t => t.Description).Returns("Lab 08");
        lab08TopicMock.SetupGet(t => t.Assignments).Returns(new List<Assignment> { lab08Assignment });

        var topics = new List<ITopic> { lab07TopicMock.Object, lab08TopicMock.Object };

        // Execution time: Thursday 2026-12-10 11:00 UTC (12:00 Europe/Brussels, ISO Week 50)
        var thursdayExecutionUtc = new DateTime(2026, 12, 10, 11, 0, 0, DateTimeKind.Utc);
        var week46Date = thursdayExecutionUtc.AddDays(-28);
        var week47Date = thursdayExecutionUtc.AddDays(-21);
        var week48Date = thursdayExecutionUtc.AddDays(-14);
        var week49Date = thursdayExecutionUtc.AddDays(-7);
        var week50Date = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc); // Tuesday of W50

        var studentUser = new User
        {
            Id = 42,
            FirstName = "Student",
            Email = "student@student.pxl.be"
        };

        // Case A: Up-to-date production profile (5-week streak, 12/12 tests on Lab 07)
        var upToDateProfile = new StudentCourseProfile(42, 2, 1) { User = studentUser };
        upToDateProfile.AwardPassedTestXp(7001, week46Date); // W46 -> streak 1
        upToDateProfile.AwardPassedTestXp(7002, week47Date); // W47 -> streak 2
        upToDateProfile.AwardPassedTestXp(7003, week48Date); // W48 -> streak 3 (3/12 in Lab 07)
        upToDateProfile.RecordWeeklyActivity(week49Date);    // W49 -> streak 4 (or passed a test in an earlier lab)
        foreach (int testId in Enumerable.Range(7004, 9))
        {
            upToDateProfile.AwardPassedTestXp(testId, week50Date); // W50 -> streak 5, Lab 07 is 12/12
        }
        Assert.That(upToDateProfile.WeeklyStreak.CurrentStreak, Is.EqualTo(5));

        // Case B: Stale backup snapshot taken before W50 progress (4-week streak, 3/12 tests on Lab 07)
        var staleSnapshotProfile = new StudentCourseProfile(42, 2, 1) { User = studentUser };
        staleSnapshotProfile.AwardPassedTestXp(7001, week46Date); // W46 -> streak 1
        staleSnapshotProfile.AwardPassedTestXp(7002, week47Date); // W47 -> streak 2
        staleSnapshotProfile.AwardPassedTestXp(7003, week48Date); // W48 -> streak 3 (3/12 in Lab 07)
        staleSnapshotProfile.RecordWeeklyActivity(week49Date);    // W49 -> streak 4
        Assert.That(staleSnapshotProfile.WeeklyStreak.CurrentStreak, Is.EqualTo(4));

        var sentMessages = new List<MailMessage>();
        var smtpClientMock = new Mock<ISmtpClient>();
        smtpClientMock
            .Setup(c => c.SendMailAsync(It.IsAny<MailMessage>()))
            .Callback<MailMessage>(m => sentMessages.Add(m))
            .Returns(Task.CompletedTask);

        IConfiguration mailConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                ["Mail:from"] = "guts.pxl@gmail.com",
                ["Mail:webappbaseurl"] = "http://localhost:4200/",
                ["Mail:ThrottleDelayInSeconds"] = "0"
            })
            .Build();

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddDomainLayerServices();
        serviceCollection.AddApplicationLayerServices(mailConfig);
        serviceCollection.AddScoped<ISmtpClient>(_ => smtpClientMock.Object);

        using ServiceProvider provider = serviceCollection.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();
        IMailSender realMailSender = scope.ServiceProvider.GetRequiredService<IMailSender>();
        IMessageTrackerFactory realTrackerFactory = scope.ServiceProvider.GetRequiredService<IMessageTrackerFactory>();

        var periodRepoMock = new Mock<IPeriodRepository>();
        periodRepoMock.Setup(r => r.GetPeriodAsync(null)).ReturnsAsync(period);

        var courseRepoMock = new Mock<ICourseRepository>();
        courseRepoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Course> { course });

        var configRepoMock = new Mock<ICourseGamificationConfigRepository>();
        configRepoMock.Setup(r => r.GetByCourseIdAsync(2)).ReturnsAsync(config);

        var topicRepoMock = new Mock<ITopicRepository>();
        topicRepoMock.Setup(r => r.GetByCourseWithAssignmentsAndTestsAsync(2, 1)).ReturnsAsync(topics);

        var profileRepoMock = new Mock<IStudentCourseProfileRepository>();
        profileRepoMock.Setup(r => r.IsUserLectorAsync(It.IsAny<int>())).ReturnsAsync(false);

        var userRepoMock = new Mock<IUserRepository>();
        userRepoMock.Setup(r => r.GetByIdAsync(42)).ReturnsAsync(studentUser);

        var trackerRepoMock = new Mock<IMessageTrackerRepository>();
        var loggerMock = new Mock<ILogger<StreakReminderService>>();

        var reminderService = new StreakReminderService(
            periodRepoMock.Object,
            courseRepoMock.Object,
            configRepoMock.Object,
            topicRepoMock.Object,
            profileRepoMock.Object,
            userRepoMock.Object,
            trackerRepoMock.Object,
            realTrackerFactory,
            realMailSender,
            null,
            loggerMock.Object)
        {
            ThrottleDelay = TimeSpan.Zero
        };

        // Act & Assert Case A: Up-to-date DB sends NO reminder email
        profileRepoMock.Setup(r => r.GetByCourseAndPeriodAsync(2, 1))
            .ReturnsAsync(new List<StudentCourseProfile> { upToDateProfile });

        int sentUpToDate = await reminderService.SendStreakRemindersAsync(thursdayExecutionUtc, CancellationToken.None);
        Assert.That(sentUpToDate, Is.EqualTo(0));
        Assert.That(sentMessages, Is.Empty);

        // Act & Assert Case B: Stale backup snapshot reproduces the exact reported email
        profileRepoMock.Setup(r => r.GetByCourseAndPeriodAsync(2, 1))
            .ReturnsAsync(new List<StudentCourseProfile> { staleSnapshotProfile });

        int sentStale = await reminderService.SendStreakRemindersAsync(thursdayExecutionUtc, CancellationToken.None);
        Assert.That(sentStale, Is.EqualTo(1));
        Assert.That(sentMessages.Count, Is.EqualTo(1));

        string emailBody = sentMessages[0].Body;
        Assert.That(emailBody, Does.Contain("4-week streak"));
        Assert.That(emailBody, Does.Contain("Lab 07 - Routing - Route98"));
        Assert.That(emailBody, Does.Contain("3/12 tests passed"));
        Assert.That(emailBody, Does.Contain("Lab 08 - Views and Forms - SmurfApp"));
        Assert.That(emailBody, Does.Contain("0/10 tests passed"));
        Assert.That(emailBody, Does.Contain("http://localhost:4200/courses/2/gamification"));
    }

    private static string FindUpwards(string fileName, string startDirectory)
    {
        var dir = new DirectoryInfo(startDirectory);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
