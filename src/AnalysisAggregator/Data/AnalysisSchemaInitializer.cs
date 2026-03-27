using Microsoft.EntityFrameworkCore;

namespace AnalysisAggregator.Data;

public static class AnalysisSchemaInitializer
{
    public static async Task InitializeAsync(AnalysisDbContext db, CancellationToken cancellationToken = default)
    {
        const string createAnalysisRuns = """
            CREATE TABLE IF NOT EXISTS "AnalysisRuns" (
                "SubmissionId" character varying(64) PRIMARY KEY,
                "Language" character varying(50) NOT NULL,
                "LintStatus" character varying(20) NOT NULL,
                "RuntimeStatus" character varying(20) NOT NULL,
                "LintSummaryJson" text NULL,
                "RuntimeSummaryJson" text NULL,
                "LintIssuesJson" text NULL,
                "RuntimeIssuesJson" text NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                "UpdatedAt" timestamp with time zone NOT NULL,
                "CompletedAt" timestamp with time zone NULL,
                "FinalPublishedAt" timestamp with time zone NULL
            );
            """;

        await db.Database.ExecuteSqlRawAsync(createAnalysisRuns, cancellationToken);
    }
}
