using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Json.Export;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Json.Export.Tests;

public class JsonCatalogPluginTests
{
    [Fact]
    public void SupportedFormat_ExposesJsonExportMetadata()
    {
        var format = new JsonCatalogPlugin().SupportedFormat;

        Assert.Equal("skycd-json", format.FormatId);
        Assert.Contains(".json", format.Extensions);
        Assert.False(format.CanRead);
        Assert.True(format.CanWrite);
    }

    [Fact]
    public async Task ReadAsync_RejectsInput()
    {
        var result = await new JsonCatalogPlugin().ReadAsync(new FileFormatReadRequest
        {
            FormatId = "skycd-json",
            Source = Stream.Null
        });

        Assert.False(result.Success);
        Assert.Null(result.Payload);
    }

    [Fact]
    public async Task WriteAsync_PreservesTheSchemaAndPayload()
    {
        await using var target = new MemoryStream();
        var rows = new[] { new { Id = "123", Name = "Música.mp3" } };
        var write = await new JsonCatalogPlugin().WriteAsync(new FileFormatWriteRequest
        {
            FormatId = "skycd-json",
            Target = target,
            Payload = rows
        });
        Assert.True(write.Success, write.Error);

        target.Position = 0;
        using var document = await JsonDocument.ParseAsync(target);
        var root = document.RootElement;
        Assert.Equal("skycd.catalog.v1", root.GetProperty("schemaVersion").GetString());
        var row = Assert.Single(root.GetProperty("payload").EnumerateArray());
        Assert.Equal("123", row.GetProperty("id").GetString());
        Assert.Equal("Música.mp3", row.GetProperty("name").GetString());
    }
}
