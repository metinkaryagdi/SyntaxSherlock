using Report.Api.Models;

namespace Report.Api.Repositories;

public interface IReportRepository
{
    Task<IEnumerable<AnalysisReport>> GetAllAsync();
    Task<AnalysisReport?> GetBySubmissionIdAsync(string submissionId);
    Task SaveAsync(AnalysisReport report, IEnumerable<AnalysisIssue> issues, CancellationToken ct = default);
    Task<IEnumerable<AnalysisIssue>> GetIssuesBySubmissionIdAsync(string submissionId);
}
