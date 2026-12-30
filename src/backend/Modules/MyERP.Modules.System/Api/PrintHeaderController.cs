using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.System.Contracts;

namespace MyERP.Modules.System.Api;

/// <summary>列印用圖片；<c>content</c> 為 Base64。</summary>
public sealed record PrintHeaderImage(string ContentType, int Width, int Height, byte[] Content);

/// <summary>單據列印的抬頭與頁尾。<c>logo</c>／<c>stamp</c> 只在開關開啟且已上傳時有值。</summary>
public sealed record PrintHeaderResponse(
    string CompanyName,
    string Address,
    string PostalCode,
    string Phone,
    string Fax,
    string PurchaseOrderFooter,
    string SalesDeliveryFooter,
    PrintHeaderImage? Logo,
    PrintHeaderImage? Stamp);

/// <summary>
/// 目前公司的列印抬頭（REQ_F4117.16.3、REQ_F4117.17.3、ADR-310）。列印單據的用戶通常沒有系統參數權限，
/// 所以只需登入並可存取該公司；公司存取由公司上下文中介層檢查。
/// </summary>
[ApiController]
[Route("api/v1/sys/print-header")]
[Produces("application/json")]
[Tags("SYS - Print Settings")]
public sealed class PrintHeaderController(IPrintSettingsReader settings, ICompanyImageReader images) : ControllerBase
{
    /// <summary>目前公司的列印抬頭、頁尾，以及已開啟列印的 Logo 與印章。沒有公司上下文時回 403。</summary>
    [HttpGet]
    [Authorize]
    [ProducesResponseType<PrintHeaderResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<PrintHeaderResponse> Get(CancellationToken cancellationToken)
    {
        var print = await settings.GetAsync(cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        return new PrintHeaderResponse(
            print.CompanyName,
            print.Address,
            print.PostalCode,
            print.Phone,
            print.Fax,
            print.PurchaseOrderFooter,
            print.SalesDeliveryFooter,
            print.ShowLogo ? await ReadAsync(CompanyImageKind.Logo, cancellationToken) : null,
            print.ShowStamp ? await ReadAsync(CompanyImageKind.Stamp, cancellationToken) : null);
    }

    private async Task<PrintHeaderImage?> ReadAsync(CompanyImageKind kind, CancellationToken cancellationToken) =>
        await images.GetAsync(kind, cancellationToken) is { } image
            ? new PrintHeaderImage(image.ContentType, image.Width, image.Height, image.Content)
            : null;
}
