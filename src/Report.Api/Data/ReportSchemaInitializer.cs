using Microsoft.EntityFrameworkCore;

namespace Report.Api.Data;

public static class ReportSchemaInitializer
{
    public static async Task InitializeAsync(ReportDbContext db, CancellationToken cancellationToken = default)
    {
        const string createAnalysisReports = """
            CREATE TABLE IF NOT EXISTS "AnalysisReports" (
                "Id" uuid PRIMARY KEY,
                "SubmissionId" character varying(64) NOT NULL,
                "Language" character varying(50) NOT NULL,
                "OverallStatus" character varying(20) NOT NULL,
                "LintStatus" character varying(20) NOT NULL,
                "RuntimeStatus" character varying(20) NOT NULL,
                "LintScore" integer NOT NULL,
                "RuntimeRiskScore" integer NOT NULL,
                "OverallScore" integer NULL,
                "LintErrorCount" integer NOT NULL,
                "LintWarningCount" integer NOT NULL,
                "LintInfoCount" integer NOT NULL,
                "LintIssueCount" integer NOT NULL,
                "LintFileCount" integer NOT NULL,
                "RuntimeFindingCount" integer NOT NULL,
                "RuntimeDefiniteErrorCount" integer NOT NULL,
                "RuntimeSuspiciousCount" integer NOT NULL,
                "HighestRuntimeRiskScore" double precision NOT NULL,
                "CalculatedAt" timestamp with time zone NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_AnalysisReports_SubmissionId"
                ON "AnalysisReports" ("SubmissionId");
            """;

        const string createAnalysisIssues = """
            CREATE TABLE IF NOT EXISTS "AnalysisIssues" (
                "Id" uuid PRIMARY KEY,
                "SubmissionId" character varying(64) NOT NULL,
                "Analyzer" character varying(20) NOT NULL,
                "Category" character varying(50) NOT NULL,
                "Code" text NOT NULL,
                "Message" text NOT NULL,
                "Line" integer NOT NULL,
                "Column" integer NOT NULL,
                "Severity" character varying(20) NOT NULL,
                "RiskScore" double precision NULL,
                "DefiniteError" boolean NULL,
                "ReportSubmissionId" character varying(64) NOT NULL,
                CONSTRAINT "FK_AnalysisIssues_AnalysisReports_ReportSubmissionId"
                    FOREIGN KEY ("ReportSubmissionId")
                    REFERENCES "AnalysisReports" ("SubmissionId")
                    ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS "IX_AnalysisIssues_SubmissionId"
                ON "AnalysisIssues" ("SubmissionId");

            CREATE INDEX IF NOT EXISTS "IX_AnalysisIssues_ReportSubmissionId"
                ON "AnalysisIssues" ("ReportSubmissionId");
            """;

        await db.Database.ExecuteSqlRawAsync(createAnalysisReports, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(createAnalysisIssues, cancellationToken);
    }
}
