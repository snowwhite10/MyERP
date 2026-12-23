using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Modules.MasterData.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Infrastructure.Seeding;

namespace MyERP.Modules.MasterData.Application.Seeding;

/// <summary>新增的筆數；重複執行應全部為 0。</summary>
public sealed record MasterDataSeedResult(int Currencies, int Accounts);

/// <summary>
/// WU-FI-004c4a（MASTER_PROMPT 第 12 節、ADR-105）：每間種子公司的幣別（本位幣 + USD／CNY／JPY 與另一公司本位幣）
/// 與基本會計科目表。經 <see cref="CurrencyService"/>／<see cref="AccountService"/> 的正常規則寫入（代碼、上層、類別檢查），
/// 每間公司在自己的 DI scope 與 <see cref="SeedCompanyContext"/> 內執行。冪等：以代碼比對（含已軟刪除），只新增缺少的資料，
/// 不改既有資料（含用戶改過的本位幣）。
/// </summary>
public sealed class MasterDataDemoSeeder(IServiceScopeFactory scopes, ISeedCompanyDirectory companies) : IDataSeeder
{
    public int Order => 200;

    public string Name => "MD";

    /// <summary>幣別代碼、名稱、符號、小數位（TWD／JPY 0 位，見 Money.Round）。</summary>
    internal static readonly (string Code, string Name, string Symbol, int Decimals, string EnglishName)[] Currencies =
    [
        ("TWD", "新台幣", "NT$", 0, "New Taiwan Dollar"),
        ("HKD", "港幣", "HK$", 2, "Hong Kong Dollar"),
        ("USD", "美元", "US$", 2, "US Dollar"),
        ("CNY", "人民幣", "¥", 2, "Chinese Yuan"),
        ("JPY", "日圓", "JP¥", 0, "Japanese Yen"),
    ];

    /// <summary>英文示範資料（馬來西亞公司，ADR-294）的幣別：MYR 取代 TWD，其餘相同。</summary>
    internal static readonly (string Code, string Name, string Symbol, int Decimals, string EnglishName)[] EnglishCurrencies =
    [
        ("MYR", "馬來西亞令吉", "RM", 2, "Malaysian Ringgit"),
        ("HKD", "港幣", "HK$", 2, "Hong Kong Dollar"),
        ("USD", "美元", "US$", 2, "US Dollar"),
        ("CNY", "人民幣", "¥", 2, "Chinese Yuan"),
        ("JPY", "日圓", "JP¥", 0, "Japanese Yen"),
    ];

    /// <summary>科目代碼、名稱、上層代碼；第一層帶類別，下層承繼上層類別。</summary>
    internal static readonly (string Code, string Name, string? Parent, AccountType? Type, string EnglishName)[] Accounts =
    [
        ("1", "資產", null, AccountType.Asset, "Assets"),
        ("1101", "現金", "1", null, "Cash on Hand"),
        ("1102", "銀行存款", "1", null, "Cash in Bank"),
        ("1131", "應收帳款", "1", null, "Accounts Receivable"),
        ("1141", "存貨", "1", null, "Inventory"),
        ("1151", "進項稅額", "1", null, "Input Tax"),
        ("1191", "暫付款", "1", null, "Advance Payments"),
        ("2", "負債", null, AccountType.Liability, "Liabilities"),
        ("2101", "應付帳款", "2", null, "Accounts Payable"),
        ("2141", "銷項稅額", "2", null, "Output Tax"),
        ("2171", "應付費用", "2", null, "Accrued Expenses"),
        ("2181", "暫收款", "2", null, "Unapplied Receipts"),
        ("3", "權益", null, AccountType.Equity, "Equity"),
        ("3101", "股本", "3", null, "Share Capital"),
        ("4", "收入", null, AccountType.Revenue, "Revenue"),
        ("4101", "銷貨收入", "4", null, "Sales Revenue"),
        ("5", "成本", null, AccountType.Cost, "Cost"),
        ("5101", "銷貨成本", "5", null, "Cost of Goods Sold"),
        ("5111", "進貨", "5", null, "Purchases"),
        ("6", "費用", null, AccountType.Expense, "Expenses"),
        ("6101", "薪資支出", "6", null, "Salaries Expense"),
        ("6102", "租金支出", "6", null, "Rent Expense"),
    ];

    Task IDataSeeder.SeedAsync(CancellationToken cancellationToken) => SeedAsync(cancellationToken);

    public async Task<MasterDataSeedResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        var currencies = 0;
        var accounts = 0;
        foreach (var company in await companies.ListAsync(cancellationToken))
        {
            using var context = SeedCompanyContext.Enter(company.Id);
            await using var scope = scopes.CreateAsyncScope();
            var services = scope.ServiceProvider;
            currencies += await EnsureCurrenciesAsync(services, company, cancellationToken);
            accounts += await EnsureAccountsAsync(services, company, cancellationToken);
        }
        return new(currencies, accounts);
    }

    private static async Task<int> EnsureCurrenciesAsync(IServiceProvider services, SeedCompanyRef company,
        CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<MyErpDbContext>();
        var existing = await db.Set<Currency>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == company.Id).Select(x => x.Code).ToListAsync(cancellationToken);
        var hasBase = await db.Set<Currency>().AsNoTracking().AnyAsync(x => x.IsBase, cancellationToken);
        var service = services.GetRequiredService<CurrencyService>();
        var created = 0;
        var configuration = services.GetService<IConfiguration>();
        foreach (var (code, name, symbol, decimals, englishName) in SeedLanguage.IsEnglish(configuration) ? EnglishCurrencies : Currencies)
        {
            if (existing.Contains(code, StringComparer.OrdinalIgnoreCase)) continue;
            var isBase = !hasBase && string.Equals(code, company.BaseCurrency, StringComparison.Ordinal);
            await service.CreateAsync(code, SeedLanguage.Pick(configuration, name, englishName), symbol, decimals, isBase,
                cancellationToken);
            created++;
        }
        return created;
    }

    private static async Task<int> EnsureAccountsAsync(IServiceProvider services, SeedCompanyRef company,
        CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<MyErpDbContext>();
        var ids = await db.Set<Account>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == company.Id && !x.IsDeleted)
            .ToDictionaryAsync(x => x.Code, x => x.Id, cancellationToken);
        var deleted = await db.Set<Account>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.CompanyId == company.Id && x.IsDeleted).Select(x => x.Code).ToListAsync(cancellationToken);
        var service = services.GetRequiredService<AccountService>();
        var created = 0;
        var configuration = services.GetService<IConfiguration>();
        foreach (var (code, name, parent, type, englishName) in Accounts)
        {
            if (ids.ContainsKey(code) || deleted.Contains(code)) continue;
            long? parentId = null;
            if (parent is not null)
            {
                // 上層被用戶刪除時不重建下層，保留用戶的決定。
                if (!ids.TryGetValue(parent, out var id)) continue;
                parentId = id;
            }
            var account = await service.CreateAsync(code, SeedLanguage.Pick(configuration, name, englishName), parentId, type, null,
                cancellationToken);
            ids[code] = account.Id;
            created++;
        }
        return created;
    }
}
