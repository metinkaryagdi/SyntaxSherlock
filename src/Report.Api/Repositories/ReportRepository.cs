using Microsoft.EntityFrameworkCore;
using Report.Api.Data;
using Report.Api.Models;

namespace Report.Api.Repositories;

public class ReportRepository : IReportRepository
{
    private readonly ReportDbContext _db;

    public ReportRepository(ReportDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<AnalysisReport>> GetAllAsync() =>
        await _db.AnalysisReports.AsNoTracking()
            .OrderByDescending(x => x.CalculatedAt)
            .ToListAsync();

    public async Task<AnalysisReport?> GetBySubmissionIdAsync(string submissionId) =>
        await _db.AnalysisReports
            .Include(x => x.Issues)
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.SubmissionId == submissionId);

    public async Task SaveAsync(AnalysisReport report, IEnumerable<AnalysisIssue> issues, CancellationToken ct = default)
    {
        var existingReport = await _db.AnalysisReports
            .FirstOrDefaultAsync(x => x.SubmissionId == report.SubmissionId, ct);

        var existingIssues = await _db.AnalysisIssues
            .Where(x => x.SubmissionId == report.SubmissionId)
            .ToListAsync(ct);

        if (existingIssues.Count > 0)
        {
            _db.AnalysisIssues.RemoveRange(existingIssues);
        }

        if (existingReport != null)
        {
            _db.AnalysisReports.Remove(existingReport);
        }

        await _db.AnalysisReports.AddAsync(report, ct);

        var issueList = issues.ToList();
        if (issueList.Count > 0)
        {
            foreach (var issue in issueList)
            {
                issue.SubmissionId = report.SubmissionId;
                issue.ReportSubmissionId = report.SubmissionId;
                issue.Report = report;
            }

            await _db.AnalysisIssues.AddRangeAsync(issueList, ct);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IEnumerable<AnalysisIssue>> GetIssuesBySubmissionIdAsync(string submissionId) =>
        await _db.AnalysisIssues
            .Where(x => x.SubmissionId == submissionId)
            .OrderByDescending(x => x.Severity == "error")
            .ThenByDescending(x => x.Severity == "warning")
            .ThenBy(x => x.Line)
            .ThenBy(x => x.Column)
            .ThenBy(x => x.Analyzer)
            .AsNoTracking()
            .ToListAsync();
}
