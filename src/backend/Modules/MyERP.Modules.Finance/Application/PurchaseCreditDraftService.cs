using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.Finance.Application;

public sealed record PurchaseCreditDraftInput(long SupplierId, DateOnly BusinessDate,
    [property: System.Text.Json.Serialization.JsonNumberHandling(System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString)]
    decimal TotalAmount, IReadOnlyList<PurchaseCreditAllocation> Lines, string? Remark);

public sealed record PurchaseCreditDraftDetail(long Id, string DocumentNo, long SupplierId, DateOnly BusinessDate,
    string Currency, decimal TotalAmount, IReadOnlyList<PurchaseCreditAllocation> Lines, string? Remark,
    PurchaseCreditDocumentStatus Status, int Version);

/// <summary>Company-scoped Draft entry only. Approved posting belongs to WU-FI-003e3.</summary>
public sealed class PurchaseCreditDraftService(MyErpDbContext db, ICurrentCompany currentCompany,
    ICurrentAuthorization authorization, INumberGenerator numbers, ICurrencyLookup currencies,
    ISupplierLookup suppliers, IClock clock)
{
    public const string DocumentType = "AP.CREDIT";
    public const string ViewPermission = "AP.CREDIT.VIEW";
    public const string CreatePermission = "AP.CREDIT.CREATE";
    public const string EditPermission = "AP.CREDIT.EDIT";
    public const string DeletePermission = "AP.CREDIT.DELETE";
    public const string SubmitPermission = "AP.CREDIT.SUBMIT";
    private const decimal MoneyLimit = 1_000_000_000_000_000m;

    public static PurchaseCreditDraftInput Validate(PurchaseCreditDraftInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        void Fail(string field, string reason) => errors.TryAdd(field, [reason]);
        if (input.SupplierId <= 0) Fail("supplierId", "Supplier is required.");
        if (input.BusinessDate == default) Fail("businessDate", "Business date is required.");
        if (!ValidAmount(input.TotalAmount)) Fail("totalAmount", "Use positive DECIMAL(19,4).");
        if (input.Lines is null || input.Lines.Count is < 1 or > 1000)
            Fail("lines", "Provide 1 to 1000 allocations.");
        var seen = new HashSet<long>();
        decimal sum = 0;
        if (input.Lines is not null)
            for (var i = 0; i < input.Lines.Count; i++)
            {
                var line = input.Lines[i];
                if (line is null || line.PayableId <= 0 || !seen.Add(line.PayableId))
                    Fail($"lines[{i}].payableId", "Payable must be positive and unique.");
                if (line is null || !ValidAmount(line.Amount))
                    Fail($"lines[{i}].amount", "Use positive DECIMAL(19,4).");
                if (line is not null)
                    try { sum = checked(sum + line.Amount); }
                    catch (OverflowException) { Fail("totalAmount", "Allocation total overflows."); }
            }
        var remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
        if (remark is { Length: > 500 }) Fail("remark", "Remark must be at most 500 characters.");
        if (errors.Count == 0 && sum != input.TotalAmount) Fail("totalAmount", "Must equal allocation sum.");
        if (errors.Count > 0) throw new RequestValidationException(errors);
        return input with { Lines = input.Lines!.OrderBy(x => x.PayableId).ToArray(), Remark = remark };
    }

    public async Task<PurchaseCreditDraftDetail> CreateAsync(PurchaseCreditDraftInput input, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, CreatePermission, token);
        var clean = Validate(input);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var currency = await ValidateTargetsAsync(companyId, clean, token);
            var row = new PurchaseCreditDocument
            {
                CompanyId = companyId, DocumentNo = await numbers.NextAsync(DocumentType, clean.BusinessDate, token),
                SupplierId = clean.SupplierId, BusinessDate = clean.BusinessDate, Currency = currency,
                TotalAmount = clean.TotalAmount, Remark = clean.Remark
            };
            db.Add(row);
            await db.SaveChangesAsync(token);
            AddLines(companyId, row.Id, clean.Lines);
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return await ReadAsync(row.Id, token);
        }
        catch (Exception ex)
        {
            await RollbackAsync(tx);
            throw Translate(ex);
        }
    }

    public async Task<PurchaseCreditDraftDetail> ReplaceAsync(long id, int version, PurchaseCreditDraftInput input,
        CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, EditPermission, token);
        var clean = Validate(input);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var row = await LoadEditableAsync(companyId, id, version, token);
            var currency = await ValidateTargetsAsync(companyId, clean, token);
            var oldLines = await db.Set<PurchaseCreditDocumentLine>()
                .Where(x => x.CreditDocumentId == id).ToListAsync(token);
            db.RemoveRange(oldLines);
            await db.SaveChangesAsync(token);
            row.SupplierId = clean.SupplierId;
            row.BusinessDate = clean.BusinessDate;
            row.Currency = currency;
            row.TotalAmount = clean.TotalAmount;
            row.Remark = clean.Remark;
            row.Status = PurchaseCreditDocumentStatus.Draft;
            db.Entry(row).Property(x => x.Remark).IsModified = true;
            AddLines(companyId, id, clean.Lines);
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            return await ReadAsync(id, token);
        }
        catch (Exception ex)
        {
            await RollbackAsync(tx);
            throw Translate(ex);
        }
    }

    public async Task DeleteAsync(long id, int version, CancellationToken token = default)
    {
        var companyId = await FinanceAccess.RequireAsync(currentCompany, authorization, DeletePermission, token);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
        try
        {
            var row = await LoadEditableAsync(companyId, id, version, token);
            row.IsDeleted = true;
            row.DeletedAt = clock.LocalNow;
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
        }
        catch (Exception ex)
        {
            await RollbackAsync(tx);
            throw Translate(ex);
        }
    }

    public async Task<PurchaseCreditDraftDetail> GetAsync(long id, CancellationToken token = default)
    {
        await FinanceAccess.RequireAsync(currentCompany, authorization, ViewPermission, token);
        return await ReadAsync(id, token);
    }

    private async Task<string> ValidateTargetsAsync(long companyId, PurchaseCreditDraftInput input,
        CancellationToken token)
    {
        var currency = (await currencies.GetBaseCurrencyAsync(token))?.Code
            ?? throw new BusinessRuleException("FI.PURCHASE_CREDIT.BASE_CURRENCY_MISSING", "Company base currency is required.");
        await suppliers.RequireApprovedAsync(input.SupplierId, token);
        var ids = input.Lines.Select(x => x.PayableId).ToArray();
        var payables = await db.Set<PostedPayable>().AsNoTracking()
            .Where(x => ids.Contains(x.Id)).ToListAsync(token);
        var evidence = payables.Select(x => new PurchaseCreditPayable(x.Id, x.CompanyId, x.SupplierId,
            x.Currency, x.PostingDate, x.OriginalBaseAmount, x.OpenBaseAmount)).ToArray();
        var decision = PurchaseCreditAllocationRules.Check(companyId, input.SupplierId, currency,
            input.BusinessDate, input.TotalAmount, input.Lines, evidence);
        if (decision.Errors.Count > 0)
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.TARGET_INVALID",
                string.Join("; ", decision.Errors.Select(x => $"{x.Field}: {x.Reason}")));
        return currency;
    }

    /// <summary>Recheck saved Draft targets before submission; final posting checks again under locks.</summary>
    public Task<string> PrepareAsync(long companyId, PurchaseCreditDraftInput input, CancellationToken token) =>
        ValidateTargetsAsync(companyId, Validate(input), token);

    private async Task<PurchaseCreditDocument> LoadEditableAsync(long companyId, long id, int version,
        CancellationToken token)
    {
        await db.Database.SqlQueryRaw<long>(
            "SELECT [id] AS [Value] FROM dbo.ap_purchase_credit_doc WITH (UPDLOCK, HOLDLOCK) " +
            "WHERE [id] = {0} AND [company_id] = {1} AND [is_deleted] = 0", id, companyId).ToListAsync(token);
        var row = await db.Set<PurchaseCreditDocument>().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException("FI.PURCHASE_CREDIT.NOT_FOUND", "Purchase credit", id);
        if (version < 1 || row.Version != version) throw new ConflictException();
        if (row.Status is not (PurchaseCreditDocumentStatus.Draft or PurchaseCreditDocumentStatus.Rejected))
            throw new BusinessRuleException("FI.PURCHASE_CREDIT.INVALID_STATUS",
                "Only Draft or Rejected purchase credit can be changed or deleted.");
        return row;
    }

    private async Task<PurchaseCreditDraftDetail> ReadAsync(long id, CancellationToken token)
    {
        var row = await db.Set<PurchaseCreditDocument>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, token)
            ?? throw new NotFoundException("FI.PURCHASE_CREDIT.NOT_FOUND", "Purchase credit", id);
        var lines = await db.Set<PurchaseCreditDocumentLine>().AsNoTracking()
            .Where(x => x.CreditDocumentId == id).OrderBy(x => x.LineNo)
            .Select(x => new PurchaseCreditAllocation(x.PayableId, x.Amount)).ToArrayAsync(token);
        return new(row.Id, row.DocumentNo, row.SupplierId, row.BusinessDate, row.Currency,
            row.TotalAmount, lines, row.Remark, row.Status, row.Version);
    }

    private void AddLines(long companyId, long id, IReadOnlyList<PurchaseCreditAllocation> lines)
    {
        for (var i = 0; i < lines.Count; i++)
            db.Add(new PurchaseCreditDocumentLine
            {
                CompanyId = companyId, CreditDocumentId = id, LineNo = i + 1,
                PayableId = lines[i].PayableId, Amount = lines[i].Amount
            });
    }

    private static bool ValidAmount(decimal amount) => amount > 0 && amount < MoneyLimit &&
        decimal.Round(amount, 4) == amount;

    private static Exception Translate(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException => new ConflictException(),
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } =>
            new ConflictException("FI.PURCHASE_CREDIT.DUPLICATE", "Purchase credit number or target is already used."),
        _ => ex
    };

    private async Task RollbackAsync(IDbContextTransaction tx)
    {
        try { await tx.RollbackAsync(CancellationToken.None); }
        catch (InvalidOperationException) { /* SQL may have aborted the transaction. */ }
        db.ChangeTracker.Clear();
    }
}
