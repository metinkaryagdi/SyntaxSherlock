using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Report.Api.Models;
using Report.Api.Repositories;

namespace Report.Api.Services;

public sealed class AnalysisCompletedConsumer : BackgroundService
{
    private readonly ILogger<AnalysisCompletedConsumer> _logger;
    private readonly RabbitMqOptions _options;
    private readonly IServiceScopeFactory _scopeFactory;

    private IConnection? _connection;
    private IChannel? _channel;

    public AnalysisCompletedConsumer(
        ILogger<AnalysisCompletedConsumer> logger,
        IOptions<RabbitMqOptions> options,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _options = options.Value;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EnsureConnectedAsync(stoppingToken);
                await ConsumeAsync(stoppingToken);
                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AnalysisCompletedConsumer failed. Retrying in 5 seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task EnsureConnectedAsync(CancellationToken ct)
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

        await _channel.ExchangeDeclareAsync(_options.AnalysisExchange, ExchangeType.Topic, _options.Durable, cancellationToken: ct);
        await _channel.QueueDeclareAsync(_options.AnalysisQueue, _options.Durable, false, false, cancellationToken: ct);
        await _channel.QueueBindAsync(_options.AnalysisQueue, _options.AnalysisExchange, _options.AnalysisRoutingKey, cancellationToken: ct);
        await _channel.BasicQosAsync(0, _options.PrefetchCount, false, ct);
    }

    private async Task ConsumeAsync(CancellationToken ct)
    {
        var consumer = new AsyncEventingBasicConsumer(_channel!);

        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            try
            {
                await SaveReportAsync(json, ct);
                await _channel!.BasicAckAsync(ea.DeliveryTag, false, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process analysis.completed message: {Json}", json);
                await _channel!.BasicNackAsync(ea.DeliveryTag, false, true, ct);
            }
        };

        await _channel!.BasicConsumeAsync(_options.AnalysisQueue, false, "report-analysis-consumer", consumer, cancellationToken: ct);
    }

    private async Task SaveReportAsync(string json, CancellationToken ct)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var lintSummary = TryGetObject(root, "lintSummary");
        var runtimeSummary = TryGetObject(root, "runtimeSummary");

        var report = new AnalysisReport
        {
            SubmissionId = GetString(root, "submissionId") ?? string.Empty,
            Language = GetString(root, "language") ?? "unknown",
            OverallStatus = GetString(root, "analysisStatus") ?? "completed",
            LintStatus = GetString(root, "lintStatus") ?? "pending",
            RuntimeStatus = GetString(root, "runtimeStatus") ?? "pending",
            LintScore = GetInt(lintSummary, "lintScore"),
            RuntimeRiskScore = GetInt(runtimeSummary, "runtimeRiskScore"),
            OverallScore = GetNullableInt(root, "overallScore"),
            LintErrorCount = GetInt(lintSummary, "errorCount"),
            LintWarningCount = GetInt(lintSummary, "warningCount"),
            LintInfoCount = GetInt(lintSummary, "infoCount"),
            LintIssueCount = GetInt(lintSummary, "issueCount"),
            LintFileCount = GetInt(lintSummary, "fileCount"),
            RuntimeFindingCount = GetInt(runtimeSummary, "totalFindings"),
            RuntimeDefiniteErrorCount = GetInt(runtimeSummary, "definiteErrorCount"),
            RuntimeSuspiciousCount = GetInt(runtimeSummary, "suspiciousCount"),
            HighestRuntimeRiskScore = GetDouble(runtimeSummary, "highestRiskScore"),
            CalculatedAt = GetDateTimeOffset(root, "calculatedAt")
        };

        var issues = new List<AnalysisIssue>();
        if (TryGetObject(root, "issues") is JsonElement issuesNode && issuesNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var issue in issuesNode.EnumerateArray())
            {
                issues.Add(new AnalysisIssue
                {
                    SubmissionId = report.SubmissionId,
                    ReportSubmissionId = report.SubmissionId,
                    Analyzer = GetString(issue, "analyzer") ?? "lint",
                    Category = GetString(issue, "category") ?? "lint",
                    Code = GetString(issue, "code") ?? string.Empty,
                    Message = GetString(issue, "message") ?? string.Empty,
                    Line = GetInt(issue, "line"),
                    Column = GetInt(issue, "column"),
                    Severity = GetString(issue, "severity") ?? "info",
                    RiskScore = GetNullableDouble(issue, "riskScore"),
                    DefiniteError = GetNullableBool(issue, "definiteError")
                });
            }
        }

        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReportRepository>();
        await repository.SaveAsync(report, issues, ct);
    }

    private static JsonElement? TryGetObject(JsonElement element, string propertyName)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
            {
                return property.Value;
            }
        }

        return null;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (TryGetObject(element, propertyName) is not JsonElement property)
        {
            return null;
        }

        return property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : property.GetRawText().Trim('"');
    }

    private static int GetInt(JsonElement? element, string propertyName)
    {
        if (element is not JsonElement node || TryGetObject(node, propertyName) is not JsonElement property)
        {
            return 0;
        }

        return property.TryGetInt32(out var value) ? value : 0;
    }

    private static int GetInt(JsonElement element, string propertyName) =>
        GetInt((JsonElement?)element, propertyName);

    private static int? GetNullableInt(JsonElement element, string propertyName)
    {
        if (TryGetObject(element, propertyName) is not JsonElement property)
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return property.TryGetInt32(out var value) ? value : null;
    }

    private static double GetDouble(JsonElement? element, string propertyName)
    {
        if (element is not JsonElement node || TryGetObject(node, propertyName) is not JsonElement property)
        {
            return 0;
        }

        return property.TryGetDouble(out var value) ? value : 0;
    }

    private static double? GetNullableDouble(JsonElement element, string propertyName)
    {
        if (TryGetObject(element, propertyName) is not JsonElement property)
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return property.TryGetDouble(out var value) ? value : null;
    }

    private static bool? GetNullableBool(JsonElement element, string propertyName)
    {
        if (TryGetObject(element, propertyName) is not JsonElement property)
        {
            return null;
        }

        if (property.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private static DateTimeOffset GetDateTimeOffset(JsonElement element, string propertyName)
    {
        if (TryGetObject(element, propertyName) is JsonElement property &&
            property.TryGetDateTimeOffset(out var value))
        {
            return value;
        }

        return DateTimeOffset.UtcNow;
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
}
