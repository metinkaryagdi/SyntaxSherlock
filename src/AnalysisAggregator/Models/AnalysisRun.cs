using System.ComponentModel.DataAnnotations;

namespace AnalysisAggregator.Models;

public sealed class AnalysisRun
{
    [Key]
    [MaxLength(64)]
    public string SubmissionId { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Language { get; set; } = "unknown";

    [MaxLength(20)]
    public string LintStatus { get; set; } = "pending";

    [MaxLength(20)]
    public string RuntimeStatus { get; set; } = "pending";

    public string? LintSummaryJson { get; set; }
    public string? RuntimeSummaryJson { get; set; }
    public string? LintIssuesJson { get; set; }
    public string? RuntimeIssuesJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? FinalPublishedAt { get; set; }
}
