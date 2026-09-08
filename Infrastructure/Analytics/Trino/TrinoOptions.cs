namespace ArquicExagonal.Infrastructure.Analytics.Trino;

public class TrinoOptions
{
    public const string SectionName = "Analytics:Trino";

    public string Server { get; set; } = string.Empty;
    public string Catalog { get; set; } = string.Empty;
    public string Schema { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
}
