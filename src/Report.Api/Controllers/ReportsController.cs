using Microsoft.AspNetCore.Mvc;
using Report.Api.Repositories;

namespace Report.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportRepository _repo;

    public ReportsController(IReportRepository repo)
    {
        _repo = repo;
    }

    // Tüm submission analiz özetlerini döner.
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var all = await _repo.GetAllAsync();

        var summaries = all.Select(x => new
        {
            x.SubmissionId,
            x.Language,
            overallStatus = x.OverallStatus,
            lintScore = x.LintScore,
            runtimeRiskScore = x.RuntimeRiskScore,
            overallScore = x.OverallScore,
            errors = x.LintErrorCount,
            warnings = x.LintWarningCount,
            infos = x.LintInfoCount,
            x.CalculatedAt
        });

        return Ok(summaries);
    }

    // Belirli bir submission'a ait birleşik lint + runtime raporunu döner.
    [HttpGet("{submissionId}")]
    public async Task<IActionResult> GetBySubmission(string submissionId)
    {
        var report = await _repo.GetBySubmissionIdAsync(submissionId);
        if (report == null)
            return NotFound(new { message = $"No analysis report found for submission {submissionId}" });

        var issues = await _repo.GetIssuesBySubmissionIdAsync(submissionId);
        var totalIssues = issues.Count();

        var response = new
        {
            submissionId = report.SubmissionId,
            language = report.Language,
            analysisStatus = report.OverallStatus,
            calculatedAt = report.CalculatedAt,
            summary = new
            {
                errors = report.LintErrorCount,
                warnings = report.LintWarningCount,
                infos = report.LintInfoCount,
                totalIssues,
                codeQuality = $"{report.LintScore}/100",
                grade = GetGrade(report.LintScore),
                evaluation = GetEvaluation(report.LintScore),
                lint = new
                {
                    status = report.LintStatus,
                    score = report.LintScore,
                    errorCount = report.LintErrorCount,
                    warningCount = report.LintWarningCount,
                    infoCount = report.LintInfoCount,
                    issueCount = report.LintIssueCount,
                    fileCount = report.LintFileCount
                },
                runtime = new
                {
                    status = report.RuntimeStatus,
                    runtimeRiskScore = report.RuntimeRiskScore,
                    highestRiskScore = report.HighestRuntimeRiskScore,
                    findingCount = report.RuntimeFindingCount,
                    definiteErrorCount = report.RuntimeDefiniteErrorCount,
                    suspiciousCount = report.RuntimeSuspiciousCount
                },
                overall = new
                {
                    status = report.OverallStatus,
                    score = report.OverallScore
                }
            },
            issues = issues.Select(i => new
            {
                i.Analyzer,
                i.Category,
                i.Code,
                i.Message,
                i.Line,
                i.Column,
                i.Severity,
                i.RiskScore,
                i.DefiniteError
            })
        };

        return Ok(response);
    }

    // Skora göre harf notu (grade)
    private static string GetGrade(int score) =>
        score switch
        {
            >= 90 => "A+",
            >= 80 => "A",
            >= 70 => "B+",
            >= 60 => "B",
            >= 50 => "C",
            >= 40 => "D",
            _ => "F"
        };

    // Skora göre yorum
    private static string GetEvaluation(int score) =>
        score switch
        {
            >= 90 => "Excellent code quality 🟢",
            >= 80 => "Very good 🟢",
            >= 70 => "Good 🟡",
            >= 60 => "Satisfactory 🟡",
            >= 50 => "Needs improvement 🟠",
            >= 40 => "Poor quality 🔴",
            _ => "Critical issues ❌"
        };
}
