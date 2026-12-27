using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using System;
using System.Diagnostics;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Modules;

public class DocsExporter : Module
{
    public override string Name { get; set; } = "Docs Exporter";
    public override string Description { get; set; } = "Exports Markdown module docs per category and per addon to Magnetar Data/Docs/Modules/.";
    public override string SearchHints { get; set; } = "docs documentation markdown export dump dev developer modules wiki";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Hidden;

    private readonly BoolSetting _includeAddons;
    private readonly BoolSetting _openFolderAfterExport;
    private readonly LabelSetting _statusLabel;

    public DocsExporter()
    {
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        _includeAddons = new BoolSetting("Include Addons", true)
        {
            Tooltip = "Export a separate Markdown file for each loaded addon under Addons/."
        };

        _openFolderAfterExport = new BoolSetting("Open Folder After Export", true)
        {
            Tooltip = "Open Magnetar Data/Docs/Modules/ in File Explorer after exporting."
        };

        var exportButton = new ButtonSetting("Export Docs", ExportDocs, "Export")
        {
            Tooltip = "Generate Markdown docs for all registered modules and settings."
        };

        _statusLabel = new LabelSetting("Status", "Ready", autoTranslate: false);

        AddSettings(
            _includeAddons,
            _openFolderAfterExport,
            exportButton,
            _statusLabel
        );
    }

    private void ExportDocs()
    {
        try
        {
            DocsExportResult result = ModuleDocsExporter.ExportAll(_includeAddons.Value);
            string summary = $"Exported {result.ModuleCount} modules: {result.CategoryFiles} category file(s), {result.AddonFiles} addon file(s).";
            _statusLabel.DisplayText = summary;
            DebugLogger.Msg($"[DocsExporter] {summary}");

#if !ANDROID
            if (_openFolderAfterExport.Value)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = result.OutputDirectory,
                        UseShellExecute = true
                    });
                }
                catch (Exception openEx)
                {
                    DebugLogger.Error($"[DocsExporter] Failed to open output folder: {openEx.Message}");
                }
            }
#endif
        }
        catch (Exception ex)
        {
            _statusLabel.DisplayText = $"Export failed: {ex.Message}";
            DebugLogger.Error($"[DocsExporter] Export failed: {ex}");
        }
    }
}
