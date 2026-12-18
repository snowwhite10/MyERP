using MyERP.Modules.Finance.Application;
using MyERP.Modules.MasterData.Contracts;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetAccountResolverTests
{
    [Fact]
    public async Task ValidMappingReadsBothMdAccountsBySavedId()
    {
        var chart = new StubChart(Account(11, AccountType.Asset), Account(22, AccountType.Liability));
        var result = await new FixedAssetAccountResolver(chart).ResolveAsync(1, 11, 22, TestContext.Current.CancellationToken);

        Assert.Null(result.RejectionReason);
        Assert.Equal(new long[] { 11, 22 }, chart.ReadIds);
        Assert.Equal(11, result.AssetAccount?.Id);
        Assert.Equal(22, result.ClearingAccount?.Id);
    }

    [Theory]
    [InlineData(0, "AssetAccountMissing")]
    [InlineData(11, "ClearingAccountMissing")]
    public async Task MissingAccountGivesNamedReason(long presentId, string reason)
    {
        var chart = new StubChart(presentId == 11 ? Account(11, AccountType.Asset) : null);
        var result = await new FixedAssetAccountResolver(chart).ResolveAsync(1, 11, 22, TestContext.Current.CancellationToken);
        Assert.Equal(reason, result.RejectionReason);
    }

    [Theory]
    [InlineData(false, true, 1, AccountType.Asset, "AssetAccountInactive")]
    [InlineData(true, false, 1, AccountType.Asset, "AssetAccountNotPostable")]
    [InlineData(true, true, 2, AccountType.Asset, "AssetAccountCompanyMismatch")]
    [InlineData(true, true, 1, AccountType.Expense, "AssetAccountWrongType")]
    public async Task UnusableAssetAccountIsRejected(bool active, bool postable, long company,
        AccountType type, string reason)
    {
        var chart = new StubChart(Account(11, type, company, active, postable),
            Account(22, AccountType.Liability));
        var result = await new FixedAssetAccountResolver(chart).ResolveAsync(1, 11, 22, TestContext.Current.CancellationToken);
        Assert.Equal(reason, result.RejectionReason);
    }

    [Theory]
    [InlineData(false, true, 1, AccountType.Liability, "ClearingAccountInactive")]
    [InlineData(true, false, 1, AccountType.Liability, "ClearingAccountNotPostable")]
    [InlineData(true, true, 2, AccountType.Liability, "ClearingAccountCompanyMismatch")]
    [InlineData(true, true, 1, AccountType.Asset, "ClearingAccountWrongType")]
    public async Task UnusableClearingAccountIsRejected(bool active, bool postable, long company,
        AccountType type, string reason)
    {
        var chart = new StubChart(Account(11, AccountType.Asset),
            Account(22, type, company, active, postable));
        var result = await new FixedAssetAccountResolver(chart).ResolveAsync(1, 11, 22, TestContext.Current.CancellationToken);
        Assert.Equal(reason, result.RejectionReason);
    }

    private static AccountInfo Account(long id, AccountType type, long company = 1,
        bool active = true, bool postable = true) =>
        new(id, company, 1, $"A{id}", $"Account {id}", null, type,
            type == AccountType.Liability ? BalanceDirection.Credit : BalanceDirection.Debit,
            active, postable);

    private sealed class StubChart(params AccountInfo?[] items) : IChartOfAccounts
    {
        public List<long> ReadIds { get; } = [];

        public Task<AccountInfo?> FindByIdAsync(long id, CancellationToken token = default)
        {
            ReadIds.Add(id);
            return Task.FromResult(items.FirstOrDefault(x => x?.Id == id));
        }

        public Task<AccountInfo?> FindAsync(string code, CancellationToken token = default) =>
            throw new NotSupportedException();

        public Task<AccountInfo> RequirePostableAsync(string code, CancellationToken token = default) =>
            throw new NotSupportedException();
    }
}
