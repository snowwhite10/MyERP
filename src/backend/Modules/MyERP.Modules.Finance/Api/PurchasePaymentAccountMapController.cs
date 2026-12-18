using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MyERP.Modules.Finance.Application;
using MyERP.Shared.Infrastructure.Security;

namespace MyERP.Modules.Finance.Api;

/// <summary>
/// Current-company purchase payment account map (WU-FI-006a4d, ADR-254). One map per company; it is never deleted, so
/// the resource has only read and create-or-update. The map version is the GL <c>FI/PurchasePayment</c> and
/// <c>FI/PaymentWriteOff</c> mapping version and is independent of the purchase invoice map.
/// </summary>
[ApiController]
[Route("api/v1/gl/purchase-payment-account-map")]
[Produces("application/json")]
[Tags("FI - GL purchase payment account map")]
public sealed class PurchasePaymentAccountMapController(PurchasePaymentAccountMapService maps) : ControllerBase
{
    /// <summary>
    /// Read the map with current MD account labels and the purchase invoice map's payable code; an unconfigured company
    /// returns configured=false, version 0. <c>warnings</c> contains FI.PAYMENT_MAP.PAYABLE_DIFFERS_FROM_PURCHASE_MAP
    /// when the AP control account differs from the purchase invoice map's payable account.
    /// </summary>
    [HttpGet]
    [RequirePermission(PurchasePaymentAccountMapService.ViewPermission)]
    [ProducesResponseType<PurchasePaymentAccountMapRead>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<PurchasePaymentAccountMapRead> Get(CancellationToken token) => maps.GetAsync(token);

    /// <summary>
    /// Create (version 0) or update (saved version) the unapplied-payment clearing and AP control accounts. Unchanged
    /// accounts return changed=false without a new version; a stale version is 409 FI.PAYMENT_MAP.VERSION_CONFLICT;
    /// a code that is missing, inactive or not postable in MD, or an AP code equal to the unapplied-payment code, is 422
    /// FI.PAYMENT_MAP.ACCOUNT_INVALID with <c>accountErrors</c> keyed by field.
    /// </summary>
    [HttpPut]
    [RequirePermission(PurchasePaymentAccountMapService.EditPermission)]
    [ProducesResponseType<PurchasePaymentAccountMapWriteResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<PurchasePaymentAccountMapWriteResult> Save(PurchasePaymentAccountMapInput request,
        CancellationToken token) => maps.SaveAsync(request, token);
}
