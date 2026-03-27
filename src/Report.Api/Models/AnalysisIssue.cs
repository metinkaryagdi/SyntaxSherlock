using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Report.Api.Models;

public class AnalysisIssue
{
    [Key]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required, MaxLength(64)]
    public string SubmissionId { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Analyzer { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string Category { get; set; } = string.Empty;

    [Required]
    public string Code { get; set; } = string.Empty;

    [Required]
    public string Message { get; set; } = string.Empty;

    public int Line { get; set; }
    public int Column { get; set; }

    [Required, MaxLength(20)]
    public string Severity { get; set; } = "info";

    public double? RiskScore { get; set; }
    public bool? DefiniteError { get; set; }

    [ForeignKey(nameof(Report))]
    [MaxLength(64)]
    public string ReportSubmissionId { get; set; } = string.Empty;

    public AnalysisReport Report { get; set; } = default!;
}
