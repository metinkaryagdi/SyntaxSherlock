using Microsoft.EntityFrameworkCore;
using Report.Api.Models;

namespace Report.Api.Data
{
    public class ReportDbContext : DbContext
    {
        public ReportDbContext(DbContextOptions<ReportDbContext> options)
            : base(options) { }

        public DbSet<AnalysisReport> AnalysisReports => Set<AnalysisReport>();
        public DbSet<AnalysisIssue> AnalysisIssues => Set<AnalysisIssue>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<AnalysisReport>(e =>
            {
                e.ToTable("AnalysisReports");
                e.HasKey(x => x.Id);
                e.Property(x => x.SubmissionId).HasMaxLength(64).IsRequired();
                e.HasIndex(x => x.SubmissionId).IsUnique();
            });

            modelBuilder.Entity<AnalysisIssue>(e =>
            {
                e.ToTable("AnalysisIssues");
                e.HasKey(x => x.Id);
                e.Property(x => x.SubmissionId).HasMaxLength(64).IsRequired();
                e.Property(x => x.ReportSubmissionId).HasMaxLength(64).IsRequired();

                e.HasOne(i => i.Report)
                    .WithMany(r => r.Issues)
                    .HasForeignKey(i => i.ReportSubmissionId)
                    .HasPrincipalKey(r => r.SubmissionId);

                e.HasIndex(x => x.SubmissionId);
            });
        }
    }
}
