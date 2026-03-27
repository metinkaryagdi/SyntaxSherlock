namespace AnalysisAggregator.Services;

public sealed class RabbitMqOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public string ClientProvidedName { get; set; } = "analysis-aggregator";

    public string CodeExchange { get; set; } = "code.events";
    public string CodeSubmittedRoutingKey { get; set; } = "code.submitted";

    public string AnalysisExchange { get; set; } = "analysis.events";
    public string LintCompletedRoutingKey { get; set; } = "lint.completed";
    public string LintFailedRoutingKey { get; set; } = "lint.failed";
    public string RuntimeCompletedRoutingKey { get; set; } = "runtime.completed";
    public string RuntimeFailedRoutingKey { get; set; } = "runtime.failed";
    public string RuntimeSkippedRoutingKey { get; set; } = "runtime.skipped";
    public string AnalysisCompletedRoutingKey { get; set; } = "analysis.completed";
    public string QueueName { get; set; } = "analysis.aggregator.queue";

    public ushort PrefetchCount { get; set; } = 10;
    public bool Durable { get; set; } = true;
    public int AnalyzerTimeoutSeconds { get; set; } = 45;
    public int TimeoutSweepSeconds { get; set; } = 10;
}
