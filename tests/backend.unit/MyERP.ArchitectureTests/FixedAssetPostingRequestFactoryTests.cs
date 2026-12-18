using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Errors;
using Xunit;

namespace MyERP.ArchitectureTests;

public sealed class FixedAssetPostingRequestFactoryTests
{
    [Fact]
    public void SavedCardAndCurrentMappingCreateBalancedAcquisitionRequest()
    {
        var asset = Card();
        var request = FixedAssetPostingRequestFactory.Create(asset, Mapping(),
            new FixedAssetAccountResolution(Account(11, AccountType.Asset), Account(22, AccountType.Liability), null));

        Assert.Equal(asset.CompanyId, request.CompanyId);
        Assert.Equal(asset.AcquisitionDate, request.BusinessDate);
        Assert.Equal(asset.Currency, request.BaseCurrency);
        Assert.Equal("FI", request.Source.Module);
        Assert.Equal(FixedAssetAcquisitionSource.AcquisitionType, request.Source.SourceType);
        Assert.Equal(asset.Id, request.Source.SourceId);
        Assert.Equal(asset.Version, request.Source.SourceVersion);
        Assert.Equal(FixedAssetAcquisitionFingerprint.Create(asset), request.Source.Fingerprint);
        Assert.Equal(3, request.ExpectedMappingVersion);
        Assert.Equal(GlJournalLineDraftStatus.Allowed, request.Draft!.Status);
        Assert.Equal(new[] { (11L, 1000m, 0m), (22L, 0m, 1000m) },
            request.Draft.Lines.Select(x => (x.AccountId, x.Debit, x.Credit)));
    }

    [Fact]
    public void IneligibleAccountOrWrongClassCannotBuildPostingRequest()
    {
        Assert.Throws<BusinessRuleException>(() => FixedAssetPostingRequestFactory.Create(Card(), Mapping(),
            new FixedAssetAccountResolution(null, Account(22, AccountType.Liability), "AssetAccountMissing")));
        var wrong = Mapping();
        wrong.AssetClassId++;
        Assert.Throws<BusinessRuleException>(() => FixedAssetPostingRequestFactory.Create(Card(), wrong,
            new FixedAssetAccountResolution(Account(11, AccountType.Asset), Account(22, AccountType.Liability), null)));
        Assert.Throws<BusinessRuleException>(() => FixedAssetPostingRequestFactory.Create(Card(), Mapping(),
            new FixedAssetAccountResolution(Account(11, AccountType.Expense), Account(22, AccountType.Liability), null)));
        var draft = Card();
        draft.Status = FixedAssetStatus.Draft;
        Assert.Throws<BusinessRuleException>(() => FixedAssetPostingRequestFactory.Create(draft, Mapping(),
            new FixedAssetAccountResolution(Account(11, AccountType.Asset), Account(22, AccountType.Liability), null)));
    }

    private static FixedAsset Card() => new()
    {
        Id = 51, CompanyId = 9, Version = 4, AssetCode = "FA-51", Description = "Machine",
        AssetClassId = 7, AcquisitionDate = new(2026, 12, 9), InServiceDate = new(2027, 1, 1),
        Cost = 1000m, Residual = 100m, UsefulLifeMonths = 24, Currency = "TWD", CurrencyDecimals = 0,
        Status = FixedAssetStatus.Approved
    };

    private static FixedAssetAccountMapping Mapping() => new()
    {
        CompanyId = 9, AssetClassId = 7, Version = 3, AssetAccountId = 11, ClearingAccountId = 22
    };

    private static AccountInfo Account(long id, AccountType type) => new(id, 9, 1, id.ToString(System.Globalization.CultureInfo.InvariantCulture),
        $"Account {id}", null, type, type == AccountType.Asset ? BalanceDirection.Debit : BalanceDirection.Credit,
        true, true);
}
