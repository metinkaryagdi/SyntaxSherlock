using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace AnalysisAggregator.Data;

public sealed class AnalysisDbContextFactory : IDesignTimeDbContextFactory<AnalysisDbContext>
{
    public AnalysisDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AnalysisDbContext>();
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=syntaxsherlock_analysis;Username=ssuser;Password=sspass");
        return new AnalysisDbContext(optionsBuilder.Options);
    }
}
