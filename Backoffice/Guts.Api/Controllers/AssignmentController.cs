using Guts.Api.Models.Converters;
using Guts.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Guts.Api.Models;
using Guts.Application.Dtos;
using Guts.Application.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using Guts.Api.Models.AssignmentModels;
using Guts.Domain.AssignmentAggregate;
using Guts.Domain.GamificationAggregate;

namespace Guts.Api.Controllers;

[Produces("application/json")]
[Route("api/assignments")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[method: SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters", Justification = "Controller orchestrates assignment dependencies; preserving backward compatibility.")]
public class AssignmentController(
    IAssignmentService assignmentService,
    IAssignmentRepository assignmentRepository,
    IAssignmentConverter assignmentConverter,
    IProjectTeamRepository projectTeamRepository,
    ITopicService topicService,
    ISolutionFileRepository solutionFileRepository,
    ISolutionFileService solutionFileService,
    IMapper mapper)
    : ControllerBase
{
    [HttpGet("{assignmentId}")]
    public async Task<IActionResult> GetAssignmentResults(int assignmentId, [FromQuery] DateTime? date)
    {
        return await GetAssignmentResultsForUser(assignmentId, GetUserId(), date);
    }

    [HttpGet("ofcourse/{courseId}")]
    public async Task<IActionResult> GetAssignmentsOfCourse(int courseId)
    {
        var topics = await topicService.GetTopicsByCourseWithAssignmentsAndTestsAsync(courseId);
        var models = topics.SelectMany(t => t.Assignments).Select(a => mapper.MapToTopicAssignmentModel(a));
        return Ok(models);
    }

    [HttpGet("{assignmentId}/foruser/{userId}")]
    public async Task<IActionResult> GetAssignmentResultsForUser(int assignmentId, int userId, [FromQuery] DateTime? date)
    {
        if (IsStudent())
        {
            //students can only see their own assignment results
            if (!IsOwnUserId(userId)) return Forbid();
        }
        else if (!IsLector())
        {
            return Forbid();
        }

        var assignment = await assignmentRepository.GetSingleWithTestsAndCourseAsync(assignmentId);

        var dateUtc = date?.ToUniversalTime();

        var testRunInfo = await assignmentService.GetUserTestRunInfoForAssignment(assignmentId, userId, dateUtc);

        var results = await assignmentService.GetResultsForUserAsync(assignmentId, userId, dateUtc);

        var solutionFiles =
            await solutionFileRepository.GetAllLatestOfAssignmentForUserAsync(assignmentId, userId, dateUtc);

        var model = assignmentConverter.ToAssignmentDetailModel(assignment, testRunInfo, results.TestResults, solutionFiles);
        model.Authenticity = await BuildAuthenticityModelAsync(
            assignment,
            results.TestResults,
            dateUtc,
            (testIds, utc) => assignmentService.EvaluateAuthenticityForUserAsync(assignmentId, userId, testIds, utc));

        return Ok(model);
    }

    [HttpGet("{assignmentId}/forteam/{teamId}")]
    public async Task<IActionResult> GetAssignmentResultsForTeam(int assignmentId, int teamId, [FromQuery] DateTime? date)
    {
        var team = await projectTeamRepository.LoadByIdAsync(teamId);
        if (IsStudent())
        {
            if (!team.HasMember(GetUserId()))
            {
                return Forbid();
            }
        }
        else if (!IsLector())
        {
            return Forbid();
        }

        var assignment = await assignmentRepository.GetSingleWithTestsAndCourseAsync(assignmentId);
        team.EnsureOwnsAssignment(assignment);
        var dateUtc = date?.ToUniversalTime();

        var testRunInfo = await assignmentService.GetTeamTestRunInfoForAssignment(assignmentId, teamId, dateUtc);

        var results = await assignmentService.GetResultsForTeamAsync(team.ProjectId, assignmentId, teamId, dateUtc);

        var solutionFiles =
            await solutionFileRepository.GetAllLatestOfAssignmentForTeamAsync(assignmentId, teamId, dateUtc);

        var model = assignmentConverter.ToAssignmentDetailModel(assignment, testRunInfo, results.TestResults, solutionFiles);
        model.Authenticity = await BuildAuthenticityModelAsync(
            assignment,
            results.TestResults,
            dateUtc,
            (testIds, utc) => assignmentService.EvaluateAuthenticityForTeamAsync(assignmentId, teamId, testIds, utc));

        return Ok(model);
    }

    private async Task<AssignmentAuthenticityModel> BuildAuthenticityModelAsync(
        Assignment assignment,
        IList<Domain.TestRunAggregate.TestResult> testResults,
        DateTime? dateUtc,
        Func<HashSet<int>, DateTime?, Task<AssignmentAuthenticityAssessment>> evaluateAsync)
    {
        if (assignment == null || !assignment.AreAllTestsPassed(testResults))
        {
            return null;
        }

        HashSet<int> assignmentTestIds = assignment.GetTestIds();
        AssignmentAuthenticityAssessment assessment = await evaluateAsync(assignmentTestIds, dateUtc);
        if (!assessment.IsCompleted)
        {
            return null;
        }

        bool includeDiagnostics = IsLector();
        return new AssignmentAuthenticityModel
        {
            IsCompleted = true,
            IsAuthentic = assessment.IsAuthentic,
            CodeChangeRunsCount = includeDiagnostics ? assessment.CodeChangeRunsCount : null,
            ProgressRunsCount = includeDiagnostics ? assessment.ProgressRunsCount : null,
            ElapsedMinutes = includeDiagnostics ? (int)Math.Round(assessment.ElapsedTime.TotalMinutes) : null,
            UsedFallbackProgressCount = includeDiagnostics ? assessment.UsedFallbackProgressCount : null,
            RequiredProgressRunsCount = includeDiagnostics ? assessment.RequiredProgressRuns : null,
            RequiredElapsedMinutes = includeDiagnostics
                ? (int)Math.Round(assessment.RequiredElapsedTime.TotalMinutes, MidpointRounding.AwayFromZero)
                : null,
            SolutionFileLocDelta = includeDiagnostics ? assessment.SolutionFileLocDelta : null,
            HasSolutionFiles = includeDiagnostics ? assessment.HasSolutionFiles : null,
            HasHighBaselinePassRate = includeDiagnostics ? assessment.HasHighBaselinePassRate : null,
            HasBulkProgressPacingViolation = includeDiagnostics ? assessment.HasBulkProgressPacingViolation : null
        };
    }

    [HttpGet("{assignmentId}/foruser/{userId}/timeline")]
    [ProducesResponseType(typeof(AssignmentTimelineModel), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    public async Task<IActionResult> GetAssignmentTimelineForUser(int assignmentId, int userId, [FromQuery] DateTime? date)
    {
        if (IsStudent())
        {
            if (!IsOwnUserId(userId)) return Forbid();
        }
        else if (!IsLector())
        {
            return Forbid();
        }

        var assignment = await assignmentRepository.GetSingleWithTestsAndCourseAsync(assignmentId);
        var dateUtc = date?.ToUniversalTime();
        var timelineDto = await assignmentService.GetTimelineForUserAsync(assignmentId, userId, assignment.Tests.Count, dateUtc);

        return Ok(MapToTimelineModel(timelineDto));
    }

    [HttpGet("{assignmentId}/forteam/{teamId}/timeline")]
    [ProducesResponseType(typeof(AssignmentTimelineModel), (int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.Forbidden)]
    public async Task<IActionResult> GetAssignmentTimelineForTeam(int assignmentId, int teamId, [FromQuery] DateTime? date)
    {
        var team = await projectTeamRepository.LoadByIdAsync(teamId);
        if (IsStudent())
        {
            if (!team.HasMember(GetUserId()))
            {
                return Forbid();
            }
        }
        else if (!IsLector())
        {
            return Forbid();
        }

        var assignment = await assignmentRepository.GetSingleWithTestsAndCourseAsync(assignmentId);
        team.EnsureOwnsAssignment(assignment);
        var dateUtc = date?.ToUniversalTime();
        var timelineDto = await assignmentService.GetTimelineForTeamAsync(assignmentId, teamId, assignment.Tests.Count, dateUtc);

        return Ok(MapToTimelineModel(timelineDto));
    }

    private static AssignmentTimelineModel MapToTimelineModel(AssignmentTimelineDto dto)
    {
        return new AssignmentTimelineModel
        {
            AssignmentId = dto.AssignmentId,
            TotalTestsCount = dto.TotalTestsCount,
            Runs = dto.Runs.Select(r => new AssignmentTimelinePointModel
            {
                TestRunId = r.TestRunId,
                RunNumber = r.RunNumber,
                CreateDateTimeUtc = r.CreateDateTimeUtc,
                PassedTestsCount = r.PassedTestsCount,
                FailedTestsCount = r.FailedTestsCount,
                TotalTestsCount = r.TotalTestsCount,
                TestResultsChanged = r.TestResultsChanged,
                SolutionFilesChanged = r.SolutionFilesChanged,
                TestResultsDelta = r.TestResultsDelta
            }).ToList()
        };
    }

    [HttpGet("{assignmentId}/getsourcecodezip")]
    [Authorize(Policy = ApiConstants.LectorsOnlyPolicy)]
    public async Task<IActionResult> DownloadSourceCodesAsZip(int assignmentId)
    {
        IReadOnlyList<SolutionDto> solutions = await assignmentService.GetAllSolutions(assignmentId);
        byte[] bytes = await solutionFileService.CreateZipFromFiles(solutions);
        var result = new FileContentResult(bytes, "application/zip")
        {
            FileDownloadName = $"Assignment_{assignmentId}_sources.zip"
        };
        return result;
    }

    [HttpDelete("{assignmentId}")]
    [Authorize(Policy = ApiConstants.LectorsOnlyPolicy)]
    [ProducesResponseType((int)HttpStatusCode.OK)]
    [ProducesResponseType((int)HttpStatusCode.BadRequest)]
    [ProducesResponseType((int)HttpStatusCode.NotFound)]
    [ProducesResponseType((int)HttpStatusCode.Unauthorized)]
    public async Task<IActionResult> Delete(int assignmentId)
    {
        Assignment assignmentToDelete = await assignmentRepository.GetByIdAsync(assignmentId);
        if (assignmentToDelete is null)
        {
            return NotFound();
        }

        await assignmentRepository.DeleteAsync(assignmentToDelete);
        return Ok();
    }
}