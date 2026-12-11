using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.FileFormat.Json.Export.Tests;

internal sealed class RecordingTranslationRegistry : ITranslationRegistry
{
    public EmbeddedTranslationCatalog? Catalog { get; private set; }

    public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;
}
