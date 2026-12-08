using System.Collections.Generic;
using System.Threading.Tasks;
using Guts.Application.Dtos.Gamification;
using Guts.Domain.GamificationAggregate;
using Guts.Domain.GamificationAggregate.Competitions;
using Guts.Domain.GamificationAggregate.Profiles;
using Guts.Domain.TestRunAggregate;

namespace Guts.Application.Services;

public interface IGamificationService
{
    Task ProcessTestRunAsync(TestRun testRun);
    Task<StudentGamificationProfileDto> GetStudentCourseProfileAsync(
        int userId,
        int courseId,
        int? periodId = null,
        bool isLector = false,
        int? perspectiveUserId = null,
        bool isImpersonating = false);
    Task<StudentGamificationProfileDto> EnrollStudentAsync(int userId, int courseId, EnrollStudentDto enrollDto, int? periodId = null);
    Task<IReadOnlyList<LeaderboardEntryDto>> GetWeeklySprintLeaderboardAsync(int courseId, int currentUserId, int? periodId = null, bool isLector = false);
    Task<HallOfFameLeaderboardDto> GetHallOfFameLeaderboardAsync(
        int courseId,
        int currentUserId,
        int? periodId = null,
        bool isLector = false,
        int? perspectiveUserId = null,
        HallOfFameTier? selectedTier = null);
    Task<IReadOnlyList<ClassGroupLeaderboardEntryDto>> GetClassGroupLeaderboardAsync(
        int courseId,
        int? periodId = null,
        int? currentUserId = null);
    Task<CourseGamificationConfigDto> GetCourseConfigAsync(int courseId);
    Task<CourseGamificationConfigDto> UpdateCourseConfigAsync(int courseId, CourseGamificationConfigDto configDto);
    Task<IReadOnlyList<CourseClassGroupDto>> GetCourseClassGroupsAsync(int courseId, int? periodId = null);
    Task<CourseClassGroupDto> AddCourseClassGroupAsync(int courseId, string name, int? periodId = null);
    Task DeleteCourseClassGroupAsync(int courseId, int classGroupId);
    Task AwardWeeklySprintBadgesAsync(int year, int weekNumber, int? periodId = null);
    Task<RetroactiveAuthenticityReclaimPreviewDto> PreviewRetroactiveAuthenticityReclaimAsync(int courseId, int? periodId = null);
    Task<RetroactiveAuthenticityReclaimPreviewDto> ApplyRetroactiveAuthenticityReclaimAsync(int courseId, int? periodId = null);
    IReadOnlyList<Badge> GetBadgeMetadata();
}
