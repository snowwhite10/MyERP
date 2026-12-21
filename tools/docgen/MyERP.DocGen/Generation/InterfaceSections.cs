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
    /// SDS 4.2：嵌入實際系統截圖（亮色；有暗色者另附 Dark mode 圖）。未擷取的介面寫 Planned 說明並指向 SRS 4.5 原型，
    /// 不留 [Pending]（OUTPUT_PENDING_SCREENSHOT）。
    /// </summary>
    /// <returns>true when the light-theme screenshot was embedded.</returns>
    public static bool SystemScreenshots(WordDocumentWriter writer, InterfaceDefinition definition, string? lightPng, string? darkPng, string prefix)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(definition);
        if (lightPng is null)
        {
            writer.Paragraph(
                $"Planned: the system screenshot of {definition.Name} will be added once the screen is captured with demonstration data. See the prototype in Figure 4.5.1.{definition.Key}.",
                italic: true, center: true);
            return false;
        }

        writer.Image(File.ReadAllBytes(lightPng));
        writer.Caption($"Figure {prefix}.{definition.Key} {definition.Name}");
        if (darkPng is not null)
        {
            writer.Image(File.ReadAllBytes(darkPng));
            writer.Caption($"Figure {prefix}.{definition.Key} {definition.Name} (Dark mode)");
        }

        return true;
    }
}
