using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.MasterData.Application;
using MyERP.Shared.Errors;

namespace MyERP.IntegrationTests.Database;

/// <summary>
/// FI-OC-USAGE-001～003（WU-FI-007b1，ADR-259）：其他收款以 ID 保存 MD 收入類別與資金帳戶。FI 的
/// <c>IIncomeExpenseCategoryUsage</c> 依 ID 另回報「未刪除其他收款單據（任何狀態）、永久過帳來源
/// <c>ar_other_collection_source</c> 或收入類別對照 <c>gl_other_collection_account_map</c>」引用的類別，
/// <c>IFundAccountUsage</c> 另回報其他收款單據與來源引用的資金帳戶；MD 刪除回 409 IN_USE，停用仍允許。真實 SQL。
/// </summary>
public sealed partial class FinancePostingServiceTests
{
    [Fact]
    public async Task OtherCollectionDraftKeepsItsIncomeCategoryAndFundAccountFromBeingDeletedUntilTheDraftIsDeleted()
    {
        // FI-OC-USAGE-001（正常／關聯／狀態）：建立前未使用；Draft 引用 INSREF 與 CASHBOX 後兩者 MD 刪除 409 IN_USE；
        // Rejected 仍使用中；停用仍允許；Draft 軟刪除後釋放，兩者可刪除；未被引用的 COURIER 可刪。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        var cashBoxId = await FundIdAsync(provider, "CASHBOX", token);
        Assert.False(await CategoryInUseAsync(provider, setup.InsuranceId, "INSREF", token));
        Assert.False(await FundInUseAsync(provider, cashBoxId, "CASHBOX", token));

        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, categoryId: setup.InsuranceId, bankId: cashBoxId), token));

        Assert.True(await CategoryInUseAsync(provider, setup.InsuranceId, "INSREF", token));
        Assert.True(await FundInUseAsync(provider, cashBoxId, "CASHBOX", token));
        var categoryError = await Assert.ThrowsAsync<ConflictException>(() =>
            DeleteCategoryAsync(provider, setup.InsuranceId, token));
        Assert.Equal("MD.INCOME_EXPENSE_CATEGORY.IN_USE", categoryError.ErrorCode);
        var fundError = await Assert.ThrowsAsync<ConflictException>(() => DeleteFundAsync(provider, cashBoxId, token));
        Assert.Equal("MD.FUND_ACCOUNT.IN_USE", fundError.ErrorCode);
        Assert.False((await CategoryAsync(provider, setup.InsuranceId, token)).IsDeleted);
        Assert.False((await FundAsync(provider, cashBoxId, token)).IsDeleted);

        await SetOtherCollectionStatusAsync(draft.Id, "Rejected");
        Assert.True(await CategoryInUseAsync(provider, setup.InsuranceId, "INSREF", token));
        Assert.True(await FundInUseAsync(provider, cashBoxId, "CASHBOX", token));

        var insurance = await CategoryAsync(provider, setup.InsuranceId, token);
        await using (var scope = provider.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<IncomeExpenseCategoryService>()
                .UpdateAsync(insurance.Id, insurance.Name, insurance.LedgerAccountId, isActive: false, insurance.Version,
                    token);
        Assert.False((await CategoryAsync(provider, setup.InsuranceId, token)).IsActive);

        await DeleteCategoryAsync(provider, setup.CourierId, token);

        await OtherCollectionAsync(provider, s => s.DeleteAsync(draft.Id, draft.Version + 1, token));
        Assert.False(await CategoryInUseAsync(provider, setup.InsuranceId, "INSREF", token));
        Assert.False(await FundInUseAsync(provider, cashBoxId, "CASHBOX", token));
        await DeleteCategoryAsync(provider, setup.InsuranceId, token);
        await DeleteFundAsync(provider, cashBoxId, token);
    }

    [Fact]
    public async Task IncomeAccountMapAloneAndPostedOtherCollectionKeepTheCategoryAndFundAccountInUse()
    {
        // FI-OC-USAGE-002（狀態／歷史）：未有單據時，收入對照列本身即使用中；呼叫者回滾的過帳不留來源列；提交過帳後軟刪除
        // 不適用（Posted 不可刪），永久來源以 ID 保留類別與資金帳戶，MD 刪除 409。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionPostingProvider(companyId);
        var setup = await SeedOtherCollectionPostingAsync(provider, companyId, token, withMap: false);
        Assert.False(await CategoryInUseAsync(provider, setup.MiscId, "MISCINC", token));

        await SaveOtherCollectionMapAsync(provider, setup.MiscId, setup.IncomeLedgerId, token);
        Assert.True(await CategoryInUseAsync(provider, setup.MiscId, "MISCINC", token));

        var draft = await OtherCollectionAsync(provider, s => s.CreateAsync(OtherCollectionInput(setup), token));
        var claim = await OtherCollectionClaimAsync(provider, draft.Id, token);
        Assert.Equal(OtherCollectionPostingOutcomeKind.Posted,
            (await PostOtherCollectionAsync(provider, claim, commit: false, token)).Kind);
        Assert.Equal(0, (await OtherCollectionPostingCountsAsync(companyId, token)).Sources);
        Assert.Equal(OtherCollectionPostingOutcomeKind.Posted,
            (await PostOtherCollectionAsync(provider, claim, commit: true, token)).Kind);

        Assert.Equal(1, (await OtherCollectionPostingCountsAsync(companyId, token)).Sources);
        Assert.True(await CategoryInUseAsync(provider, setup.MiscId, "MISCINC", token));
        Assert.True(await FundInUseAsync(provider, setup.BankId, "BANK1", token));
        var error = await Assert.ThrowsAsync<ConflictException>(() => DeleteCategoryAsync(provider, setup.MiscId, token));
        Assert.Equal("MD.INCOME_EXPENSE_CATEGORY.IN_USE", error.ErrorCode);
        var fundError = await Assert.ThrowsAsync<ConflictException>(() => DeleteFundAsync(provider, setup.BankId, token));
        Assert.Equal("MD.FUND_ACCOUNT.IN_USE", fundError.ErrorCode);
    }

    [Fact]
    public async Task OtherCollectionUsageMatchesTheIdWithinTheCurrentCompanyOnly()
    {
        // FI-OC-USAGE-003（權限：公司／邊界）：依 ID 判斷，代碼不參與；其他類別、非正 ID、其他公司以同一 ID 詢問皆為 false。
        var token = TestContext.Current.CancellationToken;
        var companyId = NewCompany();
        await using var provider = OtherCollectionProvider(companyId, new OtherCollectionActor());
        var setup = await SeedOtherCollectionAsync(provider, companyId, token);
        await OtherCollectionAsync(provider, s => s.CreateAsync(
            OtherCollectionInput(setup, categoryId: setup.InsuranceId), token));

        Assert.True(await CategoryInUseAsync(provider, setup.InsuranceId, "renamed", token));
        Assert.False(await CategoryInUseAsync(provider, setup.MiscId, "INSREF", token));
        Assert.False(await CategoryInUseAsync(provider, 0, "INSREF", token));
        Assert.False(await CategoryInUseAsync(provider, -setup.InsuranceId, "INSREF", token));

        await using var other = OtherCollectionProvider(NewCompany(), new OtherCollectionActor());
        Assert.False(await CategoryInUseAsync(other, setup.InsuranceId, "INSREF", token));
        Assert.False(await FundInUseAsync(other, setup.BankId, "BANK1", token));
    }
}
