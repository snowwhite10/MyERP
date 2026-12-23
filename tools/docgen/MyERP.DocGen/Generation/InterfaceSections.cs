using MyERP.DocGen.Sources;
using MyERP.DocGen.Word;

namespace MyERP.DocGen.Generation;

/// <summary>
/// SRS 4.4、4.5 與 SDS 4.2 共用的介面清單寫法：三處以同一份 <see cref="RequirementSet.OrderedInterfaces"/>
/// 產生，保證名稱、編號與次序一致（BlueWhale 原文兩處次序不同，MyERP 不得沿用）。
/// </summary>
public static class InterfaceSections
{
    /// <param name="prefix">章節前綴，例如 <c>4.4.1</c>、<c>4.5.1</c>、<c>4.2.1</c>。</param>
    /// <param name="body">每個介面標題之後的內容。</param>
    /// <param name="writer">Destination document.</param>
    /// <param name="requirements">Requirement source.</param>
    public static void Write(WordDocumentWriter writer, RequirementSet requirements, string prefix, Action<InterfaceDefinition> body)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(requirements);
        ArgumentNullException.ThrowIfNull(body);
        var interfaces = requirements.OrderedInterfaces.ToList();
        if (interfaces.Count == 0)
        {
            writer.Paragraph("[Pending] No user interfaces have been defined yet.", italic: true);
            return;
        }

        foreach (var module in interfaces.GroupBy(i => i.Module))
        {
            writer.Heading(4, $"{prefix}.{module.Key} {ModuleCatalog.NameOf(module.Key)} Module");
            foreach (var definition in module)
            {
                writer.Heading(5, $"{prefix}.{definition.Module}.{definition.Number} {definition.Name}");
                body(definition);
            }
        }
    }

    /// <summary>
    /// SDS 4.2：每個介面都內嵌圖片（WU-DOC-P1-SDS-ALL-SHOTS）。有實際亮色截圖就用（有暗色者另附 Dark mode 圖）；
    /// 未實作的介面（planned-interfaces.md）嵌入另行渲染、標明未實作的線框圖（不與 SRS 4.5 同圖，ADR-295），圖說註明「Wireframe – planned interface」；
    /// 已實作但未擷取的介面只寫 Missing 說明、不放圖，由 OutputTextChecker 報 OUTPUT_UI_IMAGE_MISSING。
    /// </summary>
    /// <returns>The kind of image embedded.</returns>
    public static InterfaceImage SystemScreenshots(WordDocumentWriter writer, InterfaceDefinition definition, string? lightPng, string? darkPng, string prefix,
        string? plannedWireframePng = null)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(definition);
        if (lightPng is null)
        {
            if (plannedWireframePng is not null)
            {
                if (!File.Exists(plannedWireframePng))
                {
                    throw new FileNotFoundException($"Wireframe of planned interface {definition.Key} is missing: {plannedWireframePng}", plannedWireframePng);
                }

                writer.Image(File.ReadAllBytes(plannedWireframePng));
                writer.Caption($"Figure {prefix}.{definition.Key} {definition.Name} ({PlannedCaption})");
                return InterfaceImage.Wireframe;
            }

            writer.Paragraph($"Missing: the system screenshot of {definition.Name} has not been captured yet.", italic: true, center: true);
            return InterfaceImage.None;
        }

        writer.Image(File.ReadAllBytes(lightPng));
        writer.Caption($"Figure {prefix}.{definition.Key} {definition.Name}");
        if (darkPng is not null)
        {
            writer.Image(File.ReadAllBytes(darkPng));
            writer.Caption($"Figure {prefix}.{definition.Key} {definition.Name} (Dark mode)");
        }

        return InterfaceImage.Screenshot;
    }

    /// <summary>Caption suffix of a planned (not implemented) interface in SDS 4.2.</summary>
    public const string PlannedCaption = "Wireframe \u2013 planned interface";
}

/// <summary>Image embedded for one SDS 4.2 interface.</summary>
public enum InterfaceImage
{
    None,
    Screenshot,
    Wireframe,
}
