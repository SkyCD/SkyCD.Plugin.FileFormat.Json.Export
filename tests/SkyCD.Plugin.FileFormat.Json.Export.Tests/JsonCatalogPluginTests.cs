using SkyCD.Testing;
using SkyCD.Plugin.FileFormat.Json.Export.Exceptions;
using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.FileFormat.Json.Export;
using SkyCD.SDK.Capabilities.Catalog;
using SkyCD.SDK.Capabilities.FileFormats;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Json.Export.Tests;

public sealed class JsonCatalogPluginTests : IDisposable
{
    private readonly DirectoryInfo workspace = Directory.CreateTempSubdirectory("skycd-json-export-");

    public void Dispose() => workspace.Delete(recursive: true);

    [Fact]
    public void SupportedFormat_ExposesOnlyTheExporterRole()
    {
        var plugin = new JsonCatalogPlugin(new RecordingTranslationService());
        Assert.IsAssignableFrom<IFileExporter>(plugin);
        Assert.IsNotAssignableFrom<IFileReader>(plugin);
        Assert.Equal("skycd-json", plugin.SupportedFormat.FormatId);
        Assert.Contains(".json", plugin.SupportedFormat.Extensions);
        Assert.False(plugin.SupportedFormat.CanRead);
        Assert.True(plugin.SupportedFormat.CanWrite);
    }

    [Fact]
    public async Task AssessDataLossAsync_PreservesEntryData()
    {
        IFileWriter plugin = new JsonCatalogPlugin(new RecordingTranslationService());
        var entry = new CatalogRecord("track", "Track", CatalogRecordKind.File);

        var assessment = await plugin.AssessDataLossAsync("catalog.json", new InMemoryCatalogRepository(new[] { entry }));

        Assert.Collection(assessment, tags =>
        {
            Assert.Equal(("tags", "tagDefinitions", 0), (tags.Category, tags.Name, tags.AffectedCount));
        }, locations =>
        {
            Assert.Equal(("locations", "locationDefinitions", 0),
                (locations.Category, locations.Name, locations.AffectedCount));
        });
    }

    [Fact]
    public async Task AssessDataLossAsync_WarnsAboutOlderReadersWithoutCollapsingNames()
    {
        var writer = new JsonCatalogPlugin(new RecordingTranslationService());
        var record = new CatalogRecord("track", "Track", CatalogRecordKind.File)
        {
            Properties = new Dictionary<string, object?> { ["Rating"] = 3, ["rating"] = 4 }
        };
        var records = new[] { record };
        var target = Path.Combine(workspace.FullName, "compatibility.json");

        var warning = Assert.Single(await writer.AssessDataLossAsync(target, new InMemoryCatalogRepository(records)),
            item => item.AffectedCount > 0);
        Assert.Equal("propertyNameOlderReaderCompatibility", warning.Name);
        Assert.Equal("Track (Rating / rating)", warning.Sample);

        await writer.WriteAsync(target, new InMemoryCatalogRepository(records));
        using var output = JsonDocument.Parse(await File.ReadAllTextAsync(target));
        var properties = output.RootElement.GetProperty("payload")[0].GetProperty("properties");
        Assert.Equal(3, properties.GetProperty("Rating").GetInt32());
        Assert.Equal(4, properties.GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task WriteAsync_StreamsRowsInInputOrderWithTheExistingEnvelope()
    {
        var target = Path.Combine(workspace.FullName, "catalog.json");
        var lastWriteTime = new DateTimeOffset(2026, 12, 10, 2, 45, 37, TimeSpan.FromHours(2));
        CatalogRecord[] records =
        [
            new("b", "Folder", CatalogRecordKind.Folder)
            {
                Path = "/Folder",
                SourceType = "internet-source",
                ChildrenCount = 1,
                ContentsState = CatalogRecordContentsState.Incomplete
            },
            new("a", "Música.mp3", CatalogRecordKind.File)
            {
                ParentId = "b",
                Size = 512,
                Status = "tracked",
                Properties = new Dictionary<string, object?>
                {
                    ["Tag"] = "case-sensitive",
                    ["tag"] = 42,
                    ["CapturePaused"] = true,
                    [KnownPropertyKeys.LastWriteTime] = lastWriteTime
                }
            }
        ];
        var bytesWritten = await new JsonCatalogPlugin(new RecordingTranslationService()).WriteAsync(target, new InMemoryCatalogRepository(records));

        await using var stream = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(stream.Length, bytesWritten);
        using var output = await JsonDocument.ParseAsync(stream);
        var root = output.RootElement;
        Assert.Equal("skycd.catalog.v1", root.GetProperty("schemaVersion").GetString());
        Assert.Collection(root.GetProperty("payload").EnumerateArray(), folder =>
        {
            Assert.Equal("b", folder.GetProperty("nodeId").GetString());
            Assert.Equal("Folder", folder.GetProperty("type").GetString());
            Assert.Equal("folder", folder.GetProperty("kind").GetString());
            Assert.Equal("/Folder", folder.GetProperty("path").GetString());
            Assert.Equal(1, folder.GetProperty("childrenCount").GetInt64());
            Assert.Equal("Incomplete", folder.GetProperty("contentsState").GetString());
            Assert.False(folder.TryGetProperty("modified", out _));
            Assert.Equal("internet-source", folder.GetProperty("properties").GetProperty("skycd.live_source_type").GetString());
        }, file =>
        {
            Assert.Equal("a", file.GetProperty("id").GetString());
            Assert.Equal("b", file.GetProperty("parentId").GetString());
            Assert.Equal("Música.mp3", file.GetProperty("name").GetString());
            Assert.Equal(512, file.GetProperty("sizeBytes").GetInt64());
            Assert.Equal("tracked", file.GetProperty("status").GetString());
            var properties = file.GetProperty("properties");
            Assert.Equal("case-sensitive", properties.GetProperty("Tag").GetString());
            Assert.Equal(42, properties.GetProperty("tag").GetInt32());
            Assert.True(properties.GetProperty("CapturePaused").GetBoolean());
            var modified = file.GetProperty("modified");
            Assert.Equal(lastWriteTime, modified.GetDateTimeOffset());
            Assert.True(JsonElement.DeepEquals(properties.GetProperty(KnownPropertyKeys.LastWriteTime), modified));
        });
    }

    [Fact]
    public async Task WriteAsync_EmbedsNamedSectionsNextToNodes()
    {
        var target = Path.Combine(workspace.FullName, "catalog.json");
        using var tags = JsonDocument.Parse("""[{"id":"favorite","name":"Favorite"}]""");
        var entry = new CatalogRecord("track", "Track", CatalogRecordKind.Folder)
        {
            SourceType = "magix.account",
            Properties = new Dictionary<string, object?>
            {
                ["Tags"] = new[] { "favorite" },
                [KnownPropertyKeys.LiveSourceConfiguration] = new Dictionary<string, object?>
                {
                    [SkyCD.SDK.Capabilities.Sources.LiveSourceConfiguration.IsEnabledProperty] = true,
                    ["skycd.magix_account_id"] = "b11328c61b1a402a9d88778d75816b10"
                }
            }
        };
        await new JsonCatalogPlugin(new RecordingTranslationService()).WriteAsync(target, new InMemoryCatalogRepository(new[] { entry }),
            new Dictionary<string, object?>
            {
                ["tagDefinitions"] = tags.RootElement,
                ["locationDefinitions"] = new[] { new { Id = "basement", Name = "Basement" } }
            });

        await using var stream = File.OpenRead(target);
        using var output = await JsonDocument.ParseAsync(stream);
        var payload = output.RootElement.GetProperty("payload");
        var properties = Assert.Single(payload.GetProperty("nodes").EnumerateArray()).GetProperty("properties");
        Assert.Equal("favorite", Assert.Single(properties.GetProperty("Tags").EnumerateArray()).GetString());
        Assert.Equal("magix.account", properties.GetProperty(KnownPropertyKeys.LiveSourceType).GetString());
        var configuration = properties.GetProperty(KnownPropertyKeys.LiveSourceConfiguration);
        Assert.True(configuration.GetProperty(SkyCD.SDK.Capabilities.Sources.LiveSourceConfiguration.IsEnabledProperty).GetBoolean());
        Assert.Equal("b11328c61b1a402a9d88778d75816b10", configuration.GetProperty("skycd.magix_account_id").GetString());
        Assert.False(properties.TryGetProperty("skycd.magix_account_id", out _));
        Assert.Equal("favorite", payload.GetProperty("tagDefinitions")[0].GetProperty("id").GetString());
        Assert.Equal("basement", payload.GetProperty("locationDefinitions")[0].GetProperty("id").GetString());
    }

    [Fact]
    public async Task WriteAsync_RejectsReservedSectionsBeforeWriting()
    {
        var target = Path.Combine(workspace.FullName, "catalog.json");
        using var section = JsonDocument.Parse("[]");
        var plugin = new JsonCatalogPlugin(new RecordingTranslationService());
        var exception = await Assert.ThrowsAsync<JsonReservedSectionException>(() => plugin.WriteAsync(
            target, new InMemoryCatalogRepository(),
            new Dictionary<string, object?> { ["nodes"] = section.RootElement }));
        Assert.Equal("nodes", exception.SectionName);
        Assert.Contains("'nodes'", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task WriteAsync_ObservesCancellationBeforeWriting()
    {
        var target = Path.Combine(workspace.FullName, "catalog.json");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new JsonCatalogPlugin(new RecordingTranslationService()).WriteAsync(
            target, new InMemoryCatalogRepository(), cancellationToken: cancellation.Token));
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task WriteAsync_DoesNotReplaceAnExistingFile()
    {
        var target = Path.Combine(workspace.FullName, "catalog.json");
        await File.WriteAllTextAsync(target, "previous export");

        await Assert.ThrowsAsync<IOException>(() => new JsonCatalogPlugin(new RecordingTranslationService()).WriteAsync(target, new InMemoryCatalogRepository()));

        Assert.Equal("previous export", await File.ReadAllTextAsync(target));
    }
}
