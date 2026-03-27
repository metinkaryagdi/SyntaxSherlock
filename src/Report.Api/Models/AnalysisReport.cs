using System.ComponentModel.DataAnnotations;

namespace Report.Api.Models;

public class AnalysisReport
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(64)]
    public string SubmissionId { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Language { get; set; } = "unknown";

    [Required, MaxLength(20)]
    public string OverallStatus { get; set; } = "processing";

    [Required, MaxLength(20)]
    public string LintStatus { get; set; } = "pending";

    [Required, MaxLength(20)]
    public string RuntimeStatus { get; set; } = "pending";

    public int LintScore { get; set; }
    public int RuntimeRiskScore { get; set; }
    public int? OverallScore { get; set; }

    public int LintErrorCount { get; set; }
    public int LintWarningCount { get; set; }
    public int LintInfoCount { get; set; }
    public int LintIssueCount { get; set; }
    public int LintFileCount { get; set; }

    public int RuntimeFindingCount { get; set; }
    public int RuntimeDefiniteErrorCount { get; set; }
    public int RuntimeSuspiciousCount { get; set; }
    public double HighestRuntimeRiskScore { get; set; }

    public DateTimeOffset CalculatedAt { get; set; }

    public ICollection<AnalysisIssue> Issues { get; set; } = new List<AnalysisIssue>();
}
