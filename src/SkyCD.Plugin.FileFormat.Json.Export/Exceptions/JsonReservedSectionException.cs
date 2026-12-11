using System;

namespace SkyCD.Plugin.FileFormat.Json.Export.Exceptions;

public sealed class JsonReservedSectionException(string sectionName)
    : ArgumentException($"Reserved JSON catalog section '{sectionName}'.", "metadata")
{
    public string SectionName { get; } = sectionName;
}
