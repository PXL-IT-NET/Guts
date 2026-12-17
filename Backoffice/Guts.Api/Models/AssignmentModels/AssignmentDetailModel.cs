using System;
using System.Collections.Generic;

namespace Guts.Api.Models.AssignmentModels;

public class AssignmentDetailModel
{
    public int AssignmentId { get; set; }
    public string Code { get; set; }
    public string TopicCode { get; set; }
    public string CourseName { get; set; }
    public int CourseId { get; set; }
    public IList<TestModel> Tests { get; set; }
    public IList<TestResultModel> TestResults { get; set; }
    public DateTime? FirstRun { get; set; }
    public DateTime? LastRun { get; set; }
    public int NumberOfRuns { get; set; }
    public IList<SolutionFileOutputModel> SolutionFiles { get; set; }
    public AssignmentAuthenticityModel Authenticity { get; set; }
}

public class AssignmentAuthenticityModel
{
    public bool IsCompleted { get; set; }
    public bool IsAuthentic { get; set; }
    public int? CodeChangeRunsCount { get; set; }
    public int? ProgressRunsCount { get; set; }
    public int? ElapsedMinutes { get; set; }
    public bool? UsedFallbackProgressCount { get; set; }
    public int? RequiredProgressRunsCount { get; set; }
    public int? RequiredElapsedMinutes { get; set; }
    public int? SolutionFileLocDelta { get; set; }
    public bool? HasSolutionFiles { get; set; }
    public bool? HasHighBaselinePassRate { get; set; }
    public bool? HasBulkProgressPacingViolation { get; set; }
}