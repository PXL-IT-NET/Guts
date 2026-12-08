using Guts.Application.Communication;
using Guts.Application.Repositories;
using Guts.Domain.CourseAggregate;
using Guts.Domain.UserAggregate;
using System.Collections.Generic;
using System.Threading.Tasks;
using Guts.Api.Controllers;
using Guts.Api.Tests.Builders;
using Guts.Application.Dtos.Gamification;
using Guts.Application.Security;
using Guts.Application.Services;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.GamificationAggregate.Competitions;
using Guts.Domain.GamificationAggregate.Profiles;
using Guts.Domain.RoleAggregate;
using Microsoft.AspNetCore.Mvc;
using Moq;
using NUnit.Framework;

namespace Guts.Api.Tests.Controllers;

[TestFixture]
public class GamificationControllerTests
{
    private GamificationController _controller;
    private Mock<IGamificationService> _gamificationServiceMock;
    private Mock<IMailSender> _mailSenderMock;
    private Mock<ICourseRepository> _courseRepositoryMock;
    private const int UserId = 123;
    private const int CourseId = 456;
    private const int PeriodId = 789;

    [SetUp]
    public void Setup()
    {
        _gamificationServiceMock = new();
        _mailSenderMock = new();
        _courseRepositoryMock = new();
        _controller = new(
            _gamificationServiceMock.Object,
            _mailSenderMock.Object,
            _courseRepositoryMock.Object)
        {
            ControllerContext = new ControllerContextBuilder().WithUser(UserId.ToString()).Build()
        };
    }

    [Test]
    public async Task GetProfile_ShouldReturnProfileFromService()
    {
        var profileDto = new StudentGamificationProfileDto
        {
            UserId = UserId,
            CourseId = CourseId,
            PeriodId = PeriodId,
            TotalXp = 150,
            ShowInLeaderBoard = true
        };
        _gamificationServiceMock.Setup(s => s.GetStudentCourseProfileAsync(UserId, CourseId, PeriodId, false, null)).ReturnsAsync(profileDto);

        var actionResult = await _controller.GetProfile(CourseId, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(profileDto));
    }

    [Test]
    public async Task GetProfile_WhenCalledByLectorWithPerspectiveUserId_ShouldPassPerspectiveUserIdAndLectorFlagToService()
    {
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Lector)
            .Build();

        const int perspectiveUserId = 77;
        var profileDto = new StudentGamificationProfileDto
        {
            UserId = perspectiveUserId,
            CourseId = CourseId,
            PeriodId = PeriodId,
            TotalXp = 300
        };
        _gamificationServiceMock.Setup(s => s.GetStudentCourseProfileAsync(UserId, CourseId, PeriodId, true, perspectiveUserId))
            .ReturnsAsync(profileDto);

        var actionResult = await _controller.GetProfile(CourseId, PeriodId, perspectiveUserId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(profileDto));
    }

    [Test]
    public async Task GetProfile_WhenCalledByStudentWithPerspectiveUserId_ShouldPassNullPerspectiveUserIdToService()
    {
        const int attemptedPerspectiveUserId = 88;
        var profileDto = new StudentGamificationProfileDto
        {
            UserId = UserId,
            CourseId = CourseId,
            PeriodId = PeriodId,
            TotalXp = 100
        };
        _gamificationServiceMock.Setup(s => s.GetStudentCourseProfileAsync(UserId, CourseId, PeriodId, false, null, false))
            .ReturnsAsync(profileDto);

        var actionResult = await _controller.GetProfile(CourseId, PeriodId, attemptedPerspectiveUserId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(profileDto));
    }

    [Test]
    public async Task GetProfile_WhenImpersonating_ShouldPassIsImpersonatingTrueToService()
    {
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Student)
            .WithClaim(GutsClaimTypes.ImpersonatorId, "999")
            .Build();

        var profileDto = new StudentGamificationProfileDto
        {
            UserId = UserId,
            CourseId = CourseId,
            PeriodId = PeriodId,
            TotalXp = 100
        };
        _gamificationServiceMock.Setup(s => s.GetStudentCourseProfileAsync(UserId, CourseId, PeriodId, false, null, true))
            .ReturnsAsync(profileDto);

        var actionResult = await _controller.GetProfile(CourseId, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(profileDto));
        _gamificationServiceMock.Verify(s => s.GetStudentCourseProfileAsync(UserId, CourseId, PeriodId, false, null, true), Times.Once);
    }

    [Test]
    public async Task Enroll_ShouldCallEnrollAndReturnUpdatedProfile()
    {
        var enrollDto = new EnrollStudentDto
        {
            ShowInLeaderBoard = true,
            UsePseudonym = true,
            Pseudonym = "BitHero",
            Avatar = "Rocket"
        };

        var updatedProfile = new StudentGamificationProfileDto
        {
            UserId = UserId,
            CourseId = CourseId,
            ShowInLeaderBoard = true,
            Pseudonym = "BitHero"
        };
        _gamificationServiceMock.Setup(s => s.EnrollStudentAsync(UserId, CourseId, enrollDto, PeriodId)).ReturnsAsync(updatedProfile);

        var actionResult = await _controller.Enroll(CourseId, enrollDto, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(updatedProfile));
    }

    [Test]
    public async Task GetWeeklySprint_ForStudent_ShouldIgnorePerspectiveUserIdAndUseCurrentUserId()
    {
        var leaderboard = new List<LeaderboardEntryDto>
        {
            new() { Rank = 1, UserId = 1, Score = 100 },
            new() { Rank = 2, UserId = UserId, Score = 50 }
        };
        _gamificationServiceMock.Setup(s => s.GetWeeklySprintLeaderboardAsync(CourseId, UserId, PeriodId)).ReturnsAsync(leaderboard);

        var actionResult = await _controller.GetWeeklySprint(CourseId, PeriodId, perspectiveUserId: 999);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(leaderboard));
    }

    [Test]
    public async Task GetWeeklySprint_ForLectorWithPerspectiveUserId_ShouldPassPerspectiveUserId()
    {
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Lector)
            .Build();

        const int perspectiveUserId = 555;
        var leaderboard = new List<LeaderboardEntryDto>
        {
            new() { Rank = 1, UserId = perspectiveUserId, Score = 100, IsCurrentUser = true }
        };
        _gamificationServiceMock.Setup(s => s.GetWeeklySprintLeaderboardAsync(CourseId, perspectiveUserId, PeriodId, true))
            .ReturnsAsync(leaderboard);

        var actionResult = await _controller.GetWeeklySprint(CourseId, PeriodId, perspectiveUserId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(leaderboard));
    }

    [Test]
    public async Task GetHallOfFame_ForStudent_ShouldIgnoreLectorQueryParametersAndReturnLeaderboard()
    {
        var leaderboard = new HallOfFameLeaderboardDto
        {
            Entries = new List<LeaderboardEntryDto>
            {
                new() { Rank = 1, UserId = 1, Score = 500 }
            }
        };
        _gamificationServiceMock
            .Setup(s => s.GetHallOfFameLeaderboardAsync(CourseId, UserId, PeriodId, false, null, null))
            .ReturnsAsync(leaderboard);

        var actionResult = await _controller.GetHallOfFame(CourseId, PeriodId, perspectiveUserId: 77, tier: HallOfFameTier.Gold);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(leaderboard));
    }

    [Test]
    public async Task GetHallOfFame_ForLector_ShouldPassIsLectorPerspectiveUserIdAndTier()
    {
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Lector)
            .Build();

        const int selectedStudentId = 88;
        var leaderboard = new HallOfFameLeaderboardDto
        {
            CurrentUserRank = 18,
            Entries = new List<LeaderboardEntryDto>
            {
                new() { Rank = 18, UserId = selectedStudentId, Score = 250, IsCurrentUser = true }
            }
        };
        _gamificationServiceMock
            .Setup(s => s.GetHallOfFameLeaderboardAsync(CourseId, UserId, PeriodId, true, selectedStudentId, HallOfFameTier.Diamond))
            .ReturnsAsync(leaderboard);

        var actionResult = await _controller.GetHallOfFame(CourseId, PeriodId, selectedStudentId, HallOfFameTier.Diamond);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(leaderboard));
    }

    [Test]
    public async Task GetClassLeaderboard_ShouldReturnClassRankingsForAuthenticatedStudent()
    {
        var rankings = new List<ClassGroupLeaderboardEntryDto>
        {
            new()
            {
                Rank = 1,
                ClassGroupName = "1TIN-A",
                ClassScore = 85,
                IsCurrentUserClass = true,
                CurrentUserContribution = 85
            }
        };
        _gamificationServiceMock.Setup(s => s.GetClassGroupLeaderboardAsync(CourseId, PeriodId, UserId)).ReturnsAsync(rankings);

        var actionResult = await _controller.GetClassLeaderboard(CourseId, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(rankings));
    }

    [Test]
    public async Task GetClassLeaderboard_WhenLectorWithPerspectiveUserId_ShouldPassPerspectiveUserId()
    {
        const int selectedStudentId = 999;
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Lector)
            .Build();

        var rankings = new List<ClassGroupLeaderboardEntryDto>
        {
            new() { Rank = 1, ClassGroupName = "1TIN-A", ClassScore = 160 }
        };
        _gamificationServiceMock.Setup(s => s.GetClassGroupLeaderboardAsync(CourseId, PeriodId, selectedStudentId)).ReturnsAsync(rankings);

        var actionResult = await _controller.GetClassLeaderboard(CourseId, PeriodId, selectedStudentId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(rankings));
    }

    [Test]
    public async Task AddClass_ShouldCallServiceAndReturnCreated()
    {
        const string className = "2AIT";
        var created = new CourseClassGroupDto { Id = 1, Name = className, CourseId = CourseId };
        _gamificationServiceMock.Setup(s => s.AddCourseClassGroupAsync(CourseId, className, PeriodId)).ReturnsAsync(created);

        var actionResult = await _controller.AddClass(CourseId, className, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(created));
    }

    [Test]
    public async Task DeleteClass_ShouldCallServiceAndReturnNoContent()
    {
        const int classGroupId = 7;
        var actionResult = await _controller.DeleteClass(CourseId, classGroupId);

        Assert.That(actionResult, Is.InstanceOf<NoContentResult>());
        _gamificationServiceMock.Verify(s => s.DeleteCourseClassGroupAsync(CourseId, classGroupId), Times.Once);
    }

    [Test]
    public void GetBadgeMetadata_ShouldCallServiceAndReturnOkWithBadges()
    {
        var badgeList = new List<Badge>
        {
            Badge.FirstSpark
        };
        _gamificationServiceMock.Setup(s => s.GetBadgeMetadata()).Returns(badgeList);

        var actionResult = _controller.GetBadgeMetadata();

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(badgeList));
    }

    [Test]
    public async Task GetConfig_ShouldReturnCourseConfigFromService()
    {
        var configDto = new CourseGamificationConfigDto
        {
            CourseId = CourseId,
            IsGamificationEnabled = true,
            IsLeaderboardEnabled = true
        };
        _gamificationServiceMock.Setup(s => s.GetCourseConfigAsync(CourseId)).ReturnsAsync(configDto);

        var actionResult = await _controller.GetConfig(CourseId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(configDto));
    }

    [Test]
    public async Task UpdateConfig_ShouldCallServiceAndReturnUpdatedConfig()
    {
        var configDto = new CourseGamificationConfigDto
        {
            CourseId = CourseId,
            IsGamificationEnabled = false
        };
        _gamificationServiceMock.Setup(s => s.UpdateCourseConfigAsync(CourseId, configDto)).ReturnsAsync(configDto);

        var actionResult = await _controller.UpdateConfig(CourseId, configDto);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(configDto));
    }

    [Test]
    public async Task GetClasses_ShouldReturnCourseClassGroupsFromService()
    {
        var classes = new List<CourseClassGroupDto>
        {
            new() { Id = 1, Name = "1TIN-A", CourseId = CourseId, PeriodId = PeriodId }
        };
        _gamificationServiceMock.Setup(s => s.GetCourseClassGroupsAsync(CourseId, PeriodId)).ReturnsAsync(classes);

        var actionResult = await _controller.GetClasses(CourseId, PeriodId);

        var okResult = actionResult as OkObjectResult;
        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(classes));
    }

    [Test]
    public async Task SendTestStreakReminderEmail_WhenCalledWithRecipientEmail_ShouldSendMailAndReturnOk()
    {
        // Arrange
        _courseRepositoryMock.Setup(r => r.GetByIdAsync(CourseId))
            .ReturnsAsync(new Course { Id = CourseId, Name = "Web Advanced" });

        // Act
        var result = await _controller.SendTestStreakReminderEmail(CourseId, "teacher@pxl.be") as OkObjectResult;

        // Assert
        Assert.That(result, Is.Not.Null);
        _mailSenderMock.Verify(m => m.SendStreakReminderEmailAsync(
            It.Is<User>(u => u.Email == "teacher@pxl.be"),
            "Web Advanced",
            CourseId,
            3,
            "CodeMaster99",
            It.Is<IReadOnlyList<StreakReminderAssignmentDto>>(list => list.Count == 2)), Times.Once);
    }

    [Test]
    public async Task SendTestStreakReminderEmail_WhenNoRecipientEmailProvidedAndNoEmailClaim_ShouldReturnBadRequest()
    {
        // Act
        var result = await _controller.SendTestStreakReminderEmail(CourseId, null) as BadRequestObjectResult;

        // Assert
        Assert.That(result, Is.Not.Null);
        _mailSenderMock.Verify(m => m.SendStreakReminderEmailAsync(
            It.IsAny<User>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<IReadOnlyList<StreakReminderAssignmentDto>>()), Times.Never);
    }

    [Test]
    public async Task GetWeeklySprint_ForLector_ShouldPassIsLectorTrueToService()
    {
        _controller.ControllerContext = new ControllerContextBuilder()
            .WithUser(UserId.ToString())
            .WithRole(Role.Constants.Lector)
            .Build();

        var leaderboard = new List<LeaderboardEntryDto>
        {
            new() { Rank = 1, UserId = 5, Score = 100, NonAuthenticCompletionsCount = 2 }
        };
        _gamificationServiceMock
            .Setup(s => s.GetWeeklySprintLeaderboardAsync(CourseId, UserId, PeriodId, true))
            .ReturnsAsync(leaderboard);

        var okResult = await _controller.GetWeeklySprint(CourseId, PeriodId) as OkObjectResult;

        Assert.That(okResult, Is.Not.Null);
        Assert.That(okResult.Value, Is.EqualTo(leaderboard));
    }

    [Test]
    public async Task PreviewAndApplyRetroactiveAuthenticityReclaim_ShouldDelegateToServiceAndBeRestrictedToLectors()
    {
        var previewDto = new RetroactiveAuthenticityReclaimPreviewDto
        {
            AffectedStudentsCount = 1,
            AffectedAssignmentsCount = 2,
            TotalXpToReclaim = 50
        };
        _gamificationServiceMock
            .Setup(s => s.PreviewRetroactiveAuthenticityReclaimAsync(CourseId, PeriodId))
            .ReturnsAsync(previewDto);
        _gamificationServiceMock
            .Setup(s => s.ApplyRetroactiveAuthenticityReclaimAsync(CourseId, PeriodId))
            .ReturnsAsync(previewDto);

        var previewResult = await _controller.PreviewRetroactiveAuthenticityReclaim(CourseId, PeriodId) as OkObjectResult;
        var applyResult = await _controller.ApplyRetroactiveAuthenticityReclaim(CourseId, PeriodId) as OkObjectResult;

        Assert.That(previewResult?.Value, Is.EqualTo(previewDto));
        Assert.That(applyResult?.Value, Is.EqualTo(previewDto));
    }
}
