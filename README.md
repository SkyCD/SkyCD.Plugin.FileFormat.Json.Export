[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.FileFormat.Json.Export?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.FileFormat.Json.Export?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# JSON Catalog Export

JSON is a plain-text format that almost every programming language and data tool can read, which makes it a good choice for handing a catalog to scripts, spreadsheets, or other software. This plugin adds a SkyCD JSON option to SkyCD's export: it writes the whole catalog, every folder, file, and recorded property, into a single `.json` file. The format is one-way; SkyCD never opens JSON catalogs through this plugin.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "JSON Catalog Export" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.FileFormat.Json.Export.<version>.nupkg` from the [releases page](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/releases). A `.nupkg` file is a ZIP archive.
2. Extract it and copy the plugin files into a new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

1. Open the catalog you want to export.
2. Choose **File → Export...** and pick **SkyCD JSON catalog export** as the file type in the save dialog. SkyCD remembers this choice for later exports.
3. Choose a destination and save. SkyCD writes the file where you chose it and reports "Exported catalog to ..." when it finishes.

Every entry becomes one object in the file. A file entry looks like this:

```json
{
  "id": "a1",
  "nodeId": "a1",
  "parentId": "b2",
  "name": "Música.mp3",
  "type": "File",
  "kind": "file",
  "size": 5242880,
  "sizeBytes": 5242880,
  "status": "tracked",
  "path": "/Music/Música.mp3",
  "modified": "2026-12-10T02:45:37+02:00",
  "properties": {
    "Tag": "case-sensitive",
    "CapturePaused": true
  }
}
```

- `type` is `Folder` or `File`; `kind` repeats it in lowercase. Folders also carry `childrenCount`.
- `path` appears when the path is known, and `modified` when the file has a last-write time.
- `properties` holds all your custom properties, with the original property names preserved. Entries that come from an online source also carry `skycd.live_source_type` inside `properties`.
- When the catalog uses tags or locations, their definitions are written next to the entries in the `tagDefinitions` and `locationDefinitions` sections.
- The whole file starts with `schemaVersion: "skycd.catalog.v1"` so readers can tell which layout they received.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.FileFormat.Json.Export/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: install the current .NET SDK (the repository pins a starting version in `global.json`). This project builds purely from the published SkyCD.SDK package, so no SkyCD checkout is needed; restore requires access to the SkyCD GitHub Packages feed with a credential that has `read:packages` access.
- Build: `dotnet build src/SkyCD.Plugin.FileFormat.Json.Export/SkyCD.Plugin.FileFormat.Json.Export.csproj -c Release`.
- Test: `dotnet test tests/SkyCD.Plugin.FileFormat.Json.Export.Tests/SkyCD.Plugin.FileFormat.Json.Export.Tests.csproj -c Release`.