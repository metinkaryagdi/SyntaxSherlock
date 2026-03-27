using System.Text;
using System.Text.Json;
using AnalysisAggregator.Data;
using AnalysisAggregator.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AnalysisAggregator.Services;

public sealed class AggregationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AggregationWorker> _logger;
    private readonly RabbitMqOptions _options;

    private IConnection? _connection;
    private IChannel? _channel;

    private static readonly HashSet<string> TerminalStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "completed",
        "failed",
        "skipped"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AggregationWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<AggregationWorker> logger,
        IOptions<RabbitMqOptions> options)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var timeoutTask = MonitorTimeoutsAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EnsureChannelAsync(stoppingToken);
                await ConsumeAsync(stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Aggregator consume loop failed. Retrying in 5 seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }

        await timeoutTask;
    }

    private async Task EnsureChannelAsync(CancellationToken ct)
    {
        if (_connection is { IsOpen: true } && _channel is { IsOpen: true })
        {
            return;
        }

        var factory = new ConnectionFactory
        {
            HostName = _options.HostName,
            Port = _options.Port,
            UserName = _options.UserName,
            Password = _options.Password,
            VirtualHost = _options.VirtualHost,
            AutomaticRecoveryEnabled = true,
            TopologyRecoveryEnabled = true,
            ClientProvidedName = _options.ClientProvidedName
        };

        _connection = await factory.CreateConnectionAsync();
        _channel = await _connection.CreateChannelAsync(cancellationToken: ct);

        await _channel.ExchangeDeclareAsync(_options.CodeExchange, ExchangeType.Topic, _options.Durable, cancellationToken: ct);
        await _channel.ExchangeDeclareAsync(_options.AnalysisExchange, ExchangeType.Topic, _options.Durable, cancellationToken: ct);
        await _channel.QueueDeclareAsync(_options.QueueName, _options.Durable, false, false, cancellationToken: ct);

        await _channel.QueueBindAsync(_options.QueueName, _options.CodeExchange, _options.CodeSubmittedRoutingKey, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.QueueName, _options.AnalysisExchange, _options.LintCompletedRoutingKey, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.QueueName, _options.AnalysisExchange, _options.LintFailedRoutingKey, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.QueueName, _options.AnalysisExchange, _options.RuntimeCompletedRoutingKey, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.QueueName, _options.AnalysisExchange, _options.RuntimeFailedRoutingKey, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.QueueName, _options.AnalysisExchange, _options.RuntimeSkippedRoutingKey, cancellationToken: ct);
        await _channel.BasicQosAsync(0, _options.PrefetchCount, false, ct);

        _logger.LogInformation("Aggregator connected. Queue={Queue}", _options.QueueName);
    }

    private async Task ConsumeAsync(CancellationToken ct)
    {
        var consumer = new AsyncEventingBasicConsumer(_channel!);

        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                var payload = Encoding.UTF8.GetString(ea.Body.ToArray());
                await ProcessMessageAsync(ea.RoutingKey, payload, ct);
                await _channel!.BasicAckAsync(ea.DeliveryTag, false, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Aggregator failed to process routing key {RoutingKey}", ea.RoutingKey);
                await _channel!.BasicNackAsync(ea.DeliveryTag, false, true, ct);
            }
        };

        await _channel!.BasicConsumeAsync(_options.QueueName, false, "analysis-aggregator", consumer, cancellationToken: ct);
    }

    private async Task ProcessMessageAsync(string routingKey, string payload, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;

        if (routingKey.Equals(_options.CodeSubmittedRoutingKey, StringComparison.OrdinalIgnoreCase))
        {
            await HandleCodeSubmittedAsync(root, ct);
            return;
        }

        await HandleAnalyzerEventAsync(routingKey, root, ct);
    }

    private async Task HandleCodeSubmittedAsync(JsonElement root, CancellationToken ct)
    {
        var submissionId = GetString(root, "submissionId", "SubmissionId");
        if (string.IsNullOrWhiteSpace(submissionId))
        {
            return;
        }

        var language = GetString(root, "language", "Language") ?? "unknown";

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalysisDbContext>();

        var run = await db.AnalysisRuns.FirstOrDefaultAsync(x => x.SubmissionId == submissionId, ct);
        if (run == null)
        {
            run = new AnalysisRun
            {
                SubmissionId = submissionId,
                Language = language,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            await db.AnalysisRuns.AddAsync(run, ct);
        }
        else
        {
            run.Language = language;
            run.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task HandleAnalyzerEventAsync(string routingKey, JsonElement root, CancellationToken ct)
    {
        var submissionId = GetString(root, "submissionId", "SubmissionId");
        if (string.IsNullOrWhiteSpace(submissionId))
        {
            return;
        }

        var analyzer = GetString(root, "analyzer") ?? routingKey.Split('.')[0];
        var status = GetString(root, "status") ?? routingKey.Split('.').Last();
        var language = GetString(root, "language", "Language") ?? "unknown";

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnalysisDbContext>();
        var run = await db.AnalysisRuns.FirstOrDefaultAsync(x => x.SubmissionId == submissionId, ct);

        if (run == null)
        {
            run = new AnalysisRun
            {
                SubmissionId = submissionId,
                Language = language,
                CreatedAt = DateTimeOffset.UtcNow
            };
            await db.AnalysisRuns.AddAsync(run, ct);
        }

        run.Language = language;
        run.UpdatedAt = DateTimeOffset.UtcNow;

        var summaryJson = root.TryGetProperty("summary", out var summary) ? summary.GetRawText() : "{}";
        var issuesJson = root.TryGetProperty("issues", out var issues) ? issues.GetRawText() : "[]";

        ApplyAnalyzerState(run, analyzer, status, summaryJson, issuesJson);

        var finalEvent = BuildFinalEvent(run);
        if (finalEvent is not null && run.FinalPublishedAt is null)
        {
            await PublishAsync(_options.AnalysisCompletedRoutingKey, finalEvent, ct);
            run.CompletedAt = DateTimeOffset.UtcNow;
            run.FinalPublishedAt = run.CompletedAt;
        }

        await db.SaveChangesAsync(ct);
    }

    private void ApplyAnalyzerState(AnalysisRun run, string analyzer, string status, string summaryJson, string issuesJson)
    {
        if (analyzer.Equals("lint", StringComparison.OrdinalIgnoreCase))
        {
            if (!IsDuplicateTerminal(run.LintStatus, status))
            {
                run.LintStatus = status;
                run.LintSummaryJson = summaryJson;
                run.LintIssuesJson = issuesJson;
            }

            return;
        }

        if (!IsDuplicateTerminal(run.RuntimeStatus, status))
        {
            run.RuntimeStatus = status;
            run.RuntimeSummaryJson = summaryJson;
            run.RuntimeIssuesJson = issuesJson;
        }
    }

    private static bool IsDuplicateTerminal(string currentStatus, string newStatus) =>
        TerminalStatuses.Contains(currentStatus) &&
        currentStatus.Equals(newStatus, StringComparison.OrdinalIgnoreCase);

    private async Task MonitorTimeoutsAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSweepSeconds)));

        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AnalysisDbContext>();
                var threshold = DateTimeOffset.UtcNow.AddSeconds(-Math.Max(10, _options.AnalyzerTimeoutSeconds));

                var staleRuns = await db.AnalysisRuns
                    .Where(x => x.FinalPublishedAt == null && x.CreatedAt <= threshold &&
                                (!TerminalStatuses.Contains(x.LintStatus) || !TerminalStatuses.Contains(x.RuntimeStatus)))
                    .ToListAsync(ct);

                if (staleRuns.Count == 0)
                {
                    continue;
                }

                foreach (var run in staleRuns)
                {
                    if (!TerminalStatuses.Contains(run.LintStatus))
                    {
                        run.LintStatus = "failed";
                        run.LintSummaryJson = BuildLintTimeoutSummary();
                        run.LintIssuesJson = "[]";
                    }

                    if (!TerminalStatuses.Contains(run.RuntimeStatus))
                    {
                        run.RuntimeStatus = "failed";
                        run.RuntimeSummaryJson = BuildRuntimeTimeoutSummary();
                        run.RuntimeIssuesJson = "[]";
                    }

                    run.UpdatedAt = DateTimeOffset.UtcNow;

                    var finalEvent = BuildFinalEvent(run);
                    if (finalEvent is not null && run.FinalPublishedAt is null)
                    {
                        await PublishAsync(_options.AnalysisCompletedRoutingKey, finalEvent, ct);
                        run.CompletedAt = DateTimeOffset.UtcNow;
                        run.FinalPublishedAt = run.CompletedAt;
                    }
                }

                await db.SaveChangesAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Aggregator timeout sweep failed.");
            }
        }
    }

    private object? BuildFinalEvent(AnalysisRun run)
    {
        if (!TerminalStatuses.Contains(run.LintStatus) || !TerminalStatuses.Contains(run.RuntimeStatus))
        {
            return null;
        }

        var lintSummary = ParseLintSummary(run.LintSummaryJson);
        var runtimeSummary = ParseRuntimeSummary(run.RuntimeSummaryJson);
        var issues = MergeIssues(run);
        var analysisStatus = ComputeOverallStatus(run.LintStatus, run.RuntimeStatus);

        return new
        {
            submissionId = run.SubmissionId,
            language = run.Language,
            analysisStatus,
            lintStatus = run.LintStatus,
            runtimeStatus = run.RuntimeStatus,
            lintSummary,
            runtimeSummary,
            overallScore = (int?)null,
            issues,
            calculatedAt = DateTimeOffset.UtcNow
        };
    }

    private static string ComputeOverallStatus(string lintStatus, string runtimeStatus)
    {
        var lintFailed = lintStatus.Equals("failed", StringComparison.OrdinalIgnoreCase);
        var runtimeFailed = runtimeStatus.Equals("failed", StringComparison.OrdinalIgnoreCase);

        if (lintFailed && runtimeFailed)
        {
            return "failed";
        }

        if (lintFailed || runtimeFailed)
        {
            return "partial";
        }

        return "completed";
    }

    private static LintSummary ParseLintSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new LintSummary();
        }

        try
        {
            return JsonSerializer.Deserialize<LintSummary>(json, JsonOptions) ?? new LintSummary();
        }
        catch
        {
            return new LintSummary();
        }
    }

    private static RuntimeSummary ParseRuntimeSummary(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new RuntimeSummary();
        }

        try
        {
            return JsonSerializer.Deserialize<RuntimeSummary>(json, JsonOptions) ?? new RuntimeSummary();
        }
        catch
        {
            return new RuntimeSummary();
        }
    }

    private static List<UnifiedIssue> MergeIssues(AnalysisRun run)
    {
        var issues = new List<UnifiedIssue>();
        issues.AddRange(ParseIssues(run.LintIssuesJson));
        issues.AddRange(ParseIssues(run.RuntimeIssuesJson));

        return issues
            .OrderByDescending(x => SeverityRank(x.Severity))
            .ThenBy(x => x.Line)
            .ThenBy(x => x.Column)
            .ThenBy(x => x.Analyzer)
            .ToList();
    }

    private static List<UnifiedIssue> ParseIssues(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<UnifiedIssue>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<UnifiedIssue>>(json, JsonOptions) ?? new List<UnifiedIssue>();
        }
        catch
        {
            return new List<UnifiedIssue>();
        }
    }

    private static int SeverityRank(string? severity) => severity?.ToLowerInvariant() switch
    {
        "error" => 3,
        "warning" => 2,
        _ => 1
    };

    private async Task PublishAsync(string routingKey, object payload, CancellationToken ct)
    {
        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        await _channel!.BasicPublishAsync(
            _options.AnalysisExchange,
            routingKey,
            false,
            props,
            body,
            ct);

        _logger.LogInformation("Published {RoutingKey}", routingKey);
    }

    private static string BuildLintTimeoutSummary() => JsonSerializer.Serialize(new LintSummary());
    private static string BuildRuntimeTimeoutSummary() => JsonSerializer.Serialize(new RuntimeSummary());

    private static string? GetString(JsonElement root, params string[] propertyNames)
    {
        foreach (var name in propertyNames)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString()
                        : property.Value.GetRawText().Trim('"');
                }
            }
        }

        return null;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_channel is not null)
        {
            await _channel.CloseAsync(cancellationToken: cancellationToken);
            await _channel.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.CloseAsync(cancellationToken: cancellationToken);
            await _connection.DisposeAsync();
        }

        await base.StopAsync(cancellationToken);
    }

    private sealed class LintSummary
    {
        public int ErrorCount { get; set; }
        public int WarningCount { get; set; }
        public int InfoCount { get; set; }
        public int IssueCount { get; set; }
        public int FileCount { get; set; }
        public int LintScore { get; set; }
    }

    private sealed class RuntimeSummary
    {
        public int TotalFindings { get; set; }
        public int DefiniteErrorCount { get; set; }
        public int SuspiciousCount { get; set; }
        public double HighestRiskScore { get; set; }
        public int RuntimeRiskScore { get; set; }
    }

    private sealed class UnifiedIssue
    {
        public string Analyzer { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public int Line { get; set; }
        public int Column { get; set; }
        public string Severity { get; set; } = "info";
        public double? RiskScore { get; set; }
        public bool? DefiniteError { get; set; }
    }
}
