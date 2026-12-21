using SkyCD.SDK.FileFormats.DataLoss;
using SkyCD.SDK.Localization;
using SkyCD.Plugin.FileFormat.Json.Export.Export;
using SkyCD.Plugin.FileFormat.Json.Export.Exceptions;
using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using SkyCD.SDK.Database.Catalog;
using SkyCD.SDK.Database.Catalog.Items;
using SkyCD.SDK.FileFormats;
using SkyCD.SDK.FileFormats.Writing;

namespace SkyCD.Plugin.FileFormat.Json.Export;

public sealed class JsonCatalogPlugin : IFileExporterCapability
{
    public JsonCatalogPlugin(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(JsonCatalogPlugin).Assembly,
            "SkyCD.Plugin.FileFormat.Json.Export.Translations."));
    }

    private const string SchemaVersion = "skycd.catalog.v1";
    private const string LiveSourceTypeProperty = "skycd.live_source_type";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public FileFormatDescriptor SupportedFormat =>
        new(
            FormatId: "skycd-json",
            DisplayName: "SkyCD JSON catalog export",
            Extensions: [".json"],
            MimeTypes: ["application/json"],
            CanRead: false,
            CanWrite: true);

    public int ExactPropertyNamesVersion => 1;

    public async Task<FileFormatDataLossCollection> AssessDataLossAsync(string fileName,
        ICatalog catalog, CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var olderReaders = new OlderReaderPropertyNameAssessment();
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            olderReaders.Add(record);
        }

        var losses = olderReaders.GetLosses();
        losses.Add(FileFormatDataLossCategories.CatalogMetadata, 0);
        losses.Add(FileFormatDataLossCategories.Statuses, 0);
        return losses;
    }

    public async Task<long> WriteAsync(string destinationPath, ICatalog catalog,
        CancellationToken cancellationToken = default)
    {
        var records = catalog.Items.GetAll(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = ProjectRowsAsync(records, cancellationToken);
        var metadata = catalog.Properties;
        object payload = rows;
        if (metadata.Count > 0)
        {
            var fields = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["nodes"] = rows
            };
            foreach (var (name, value) in metadata)
            {
                if (!fields.TryAdd(name, value))
                {
                    throw new JsonReservedSectionException(name);
                }
            }

            payload = fields;
        }

        var envelope = new Dictionary<string, object?>
        {
            ["schemaVersion"] = SchemaVersion,
            ["payload"] = payload
        };

        long bytesWritten;
        await using (var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write,
                         FileShare.None, bufferSize: 4096, useAsync: true))
        {
            await JsonSerializer.SerializeAsync(output, envelope, SerializerOptions, cancellationToken);
            await output.FlushAsync(cancellationToken);
            bytesWritten = output.Length;
        }

        return bytesWritten;
    }

    private static async IAsyncEnumerable<Dictionary<string, object?>> ProjectRowsAsync(
        IAsyncEnumerable<CatalogItem> records, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var record in records.WithCancellation(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var properties = new Dictionary<string, object?>(record.Properties, StringComparer.Ordinal);
            if (record.SourceType is not null)
            {
                properties[LiveSourceTypeProperty] = record.SourceType;
            }

            var kind = record.Kind.ToString();
            var row = new Dictionary<string, object?>
            {
                ["id"] = record.Id,
                ["nodeId"] = record.Id,
                ["parentId"] = record.ParentId,
                ["name"] = record.Name,
                ["type"] = kind,
                ["kind"] = kind.ToLowerInvariant(),
                ["size"] = record.Size,
                ["sizeBytes"] = record.Size,
                ["childrenCount"] = record.ChildrenCount,
                ["contentsState"] = record.ContentsState.ToString(),
                ["status"] = record.Status,
                ["properties"] = properties
            };

            var path = record.Path ?? properties.GetValueOrDefault("Path")?.ToString();
            if (!string.IsNullOrEmpty(path))
            {
                row["path"] = path;
            }

            if (properties.GetValueOrDefault(KnownPropertyKeys.LastWriteTime) is { } modified)
            {
                row["modified"] = modified;
            }

            yield return row;
        }
    }
}
