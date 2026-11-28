using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AgentContextBudget.Tests;

public class SchemaTests
{
    private static string SchemaFile => File.ReadAllText(Path.Combine(Repo.Root, "schemas", "report-v1.schema.json")).Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void EmbeddedSchemaMatchesFile() => Assert.Equal(SchemaFile, Schema.Text);

    [Fact]
    public void SchemaVersionPatternAcceptsCurrentVersion()
    {
        using var doc = JsonDocument.Parse(SchemaFile);
        var pattern = doc.RootElement.GetProperty("properties").GetProperty("schema_version").GetProperty("pattern").GetString()!;
        Assert.Matches(pattern, Report.SchemaVersion);
    }

    /// <summary>
    /// Report schema 1.0 is published. Changing the file must be deliberate: compatible additions
    /// bump Report.SchemaVersion to 1.x and update this hash and docs/json-schema.md; anything else
    /// needs a new schema file (report-v2.schema.json).
    /// </summary>
    [Fact]
    public void PublishedSchemaIsFrozen()
    {
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(SchemaFile)));
        Assert.Equal((Report.SchemaVersion, FrozenSha256), (Report.SchemaVersion, hash));
    }

    private const string FrozenSha256 = "4a16709ef21a9915b2533029b1c789b1037be8071d20bc13ee543d4e6bc0ea2d";
}
