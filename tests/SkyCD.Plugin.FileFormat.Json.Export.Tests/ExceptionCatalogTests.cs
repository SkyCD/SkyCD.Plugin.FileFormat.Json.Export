using SkyCD.Plugin.FileFormat.Json.Export.Exceptions;
using SkyCD.SDK.Localization;
using Xunit;

namespace SkyCD.Plugin.FileFormat.Json.Export.Tests;

public sealed class ExceptionCatalogTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("lt")]
    public void RegistersValidationErrorTranslations(string culture)
    {
        Assert.Single(typeof(JsonCatalogPlugin).GetConstructors());
        var registry = new RecordingTranslationRegistry();
        _ = new JsonCatalogPlugin(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        var key = ExceptionTranslationKey.FromType(typeof(JsonReservedSectionException));
        Assert.Contains($"              {key[(key.LastIndexOf('.') + 1)..]}: \"", yaml);
    }
}
