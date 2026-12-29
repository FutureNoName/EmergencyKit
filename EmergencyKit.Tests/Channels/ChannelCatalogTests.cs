using EmergencyKit.Analysis;
using EmergencyKit.Channels.Catalog;

namespace EmergencyKit.Tests.Channels;

public class ChannelCatalogTests
{
    [Fact]
    public void ShippedCatalogIsValid()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "channels.json");

        var catalog = ChannelCatalog.Parse(File.ReadAllText(path));

        Assert.Contains(catalog.Channels, c => c.Id == "matrix");
    }

    [Fact]
    public void AcceptsCommentsAndTrailingCommas()
    {
        var catalog = ChannelCatalog.Parse("""
            // comment
            { "channels": [ { "id": "x", "displayName": "X", "summary": "s",
                              "paths": [ { "name": "n", "requires": ["internet"] } ], } ] }
            """);

        Assert.Equal("x", Assert.Single(catalog.Channels).Id);
    }

    [Fact]
    public void RejectsUnknownProperty() =>
        Assert.ThrowsAny<Exception>(() => ChannelCatalog.Parse("""{ "channels": [], "extra": 1 }"""));

    [Theory]
    [InlineData("""{ "id": "x", "displayName": "X", "summary": "s", "paths": [ { "name": "n", "requires": ["wifi"] } ] }""", "unknown requirement")]
    [InlineData("""{ "id": "X", "displayName": "X", "summary": "s", "paths": [ { "name": "n", "requires": [] } ] }""", "lower-case")]
    [InlineData("""{ "id": "x", "displayName": "X", "summary": "s", "paths": [] }""", "at least one path")]
    [InlineData("""{ "id": "x", "displayName": "X", "summary": "s", "paths": [ { "name": "n", "requires": ["endpoint"] } ] }""", "endpoints")]
    [InlineData("""{ "id": "x", "displayName": "X", "summary": "s", "paths": [ { "name": "n", "requires": [] } ], "endpoints": ["no-port"] }""", "x:")]
    public void RejectsInvalidEntry(string entry, string expected)
    {
        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => ChannelCatalog.Parse($$"""{ "channels": [ {{entry}} ] }"""));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void RejectsDuplicateIds()
    {
        const string entry = """{ "id": "x", "displayName": "X", "summary": "s", "paths": [ { "name": "n", "requires": [] } ] }""";

        InvalidDataException ex = Assert.Throws<InvalidDataException>(() => ChannelCatalog.Parse($$"""{ "channels": [ {{entry}}, {{entry}} ] }"""));

        Assert.Contains("more than once", ex.Message, StringComparison.Ordinal);
    }
}
