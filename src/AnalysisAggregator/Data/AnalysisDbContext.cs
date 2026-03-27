using AnalysisAggregator.Models;
using Microsoft.EntityFrameworkCore;

namespace AnalysisAggregator.Data;

public sealed class AnalysisDbContext : DbContext
{
    public DbSet<AnalysisRun> AnalysisRuns => Set<AnalysisRun>();

    public AnalysisDbContext(DbContextOptions<AnalysisDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AnalysisRun>(e =>
        {
            e.ToTable("AnalysisRuns");
            e.HasKey(x => x.SubmissionId);
            e.Property(x => x.SubmissionId).HasMaxLength(64);
            e.Property(x => x.Language).HasMaxLength(50);
            e.Property(x => x.LintStatus).HasMaxLength(20);
            e.Property(x => x.RuntimeStatus).HasMaxLength(20);
        });
    }
}
