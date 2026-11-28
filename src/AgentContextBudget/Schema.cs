namespace AgentContextBudget;

/// <summary>The JSON Schema of the report, embedded from schemas/report-v1.schema.json.</summary>
internal static class Schema
{
    public const string ResourceName = "report-v1.schema.json";

    public static string Text { get; } = Load();

    private static string Load()
    {
        using var stream = typeof(Schema).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"embedded resource {ResourceName} is missing");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
