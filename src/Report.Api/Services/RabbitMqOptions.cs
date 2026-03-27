namespace Report.Api.Services;

public class RabbitMqOptions
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "guest";
    public string Password { get; set; } = "guest";
    public string VirtualHost { get; set; } = "/";
    public string ClientProvidedName { get; set; } = "report-service";

    public string AnalysisExchange { get; set; } = "analysis.events";
    public string AnalysisQueue { get; set; } = "report.analysis.completed";
    public string AnalysisRoutingKey { get; set; } = "analysis.completed";

    public ushort PrefetchCount { get; set; } = 10;
    public bool Durable { get; set; } = true;
}
