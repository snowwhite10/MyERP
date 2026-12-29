using Microsoft.EntityFrameworkCore;
using MyERP.Shared.Auditing;
using MyERP.Shared.Domain;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.IntegrationTests.Database;

/// <summary>測試用單據（tst_order）：具備全部必備欄位，用於驗證 interceptor、樂觀鎖與公司篩選對真實資料庫生效。</summary>
public sealed class TestOrder : BusinessEntity
{
    public string DocNo { get; set; } = "";

    public decimal Amount { get; set; }
}

/// <summary>測試用主檔（tst_customer）：另有軟刪除。</summary>
public sealed class TestCustomer : MasterEntity
{
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>敏感欄位：稽核日誌只記錄有變更，值遮蔽。</summary>
    [SensitiveData]
    public string? Secret { get; set; }
}

/// <summary>測試用報表快照（tst_report_manifest）：名稱符合 AuditExclusions 的報表快照命名，不寫稽核日誌（SYS-AUDIT-015）。</summary>
public sealed class TestReportManifest : BusinessEntity
{
    public string RowsJson { get; set; } = "[]";
}

/// <summary>測試模組模型；資料表由 <see cref="TestDatabase"/> 建立，不屬於 migration。</summary>
public sealed class TestModuleDbModel : IModuleDbModel
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestOrder>(b =>
        {
            b.ToTable("tst_order");
            b.Property(e => e.DocNo).HasMaxLength(30);
        });
        modelBuilder.Entity<TestCustomer>(b =>
        {
            b.ToTable("tst_customer");
            b.Property(e => e.Code).HasMaxLength(30);
            b.Property(e => e.Name).HasMaxLength(100);
            b.Property(e => e.Secret).HasMaxLength(100);
        });
        modelBuilder.Entity<TestReportManifest>(b => b.ToTable("tst_report_manifest"));
    }
}

public sealed class FixedCompany(long? companyId) : ICurrentCompany
{
    public long? CompanyId { get; set; } = companyId;
}

public sealed class FixedUser(long? userId) : ICurrentUser
{
    public long? UserId { get; } = userId;

    public bool IsAuthenticated => UserId is not null;
}

public sealed class FixedClock(DateTime localNow) : IClock
{
    public DateTimeOffset Now => new(LocalNow, Offset);

    public DateTime LocalNow { get; } = localNow;

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public TimeSpan Offset => TimeSpan.FromHours(8);
}

/// <summary>
/// WU-P0-CLOCK-PRECISION：正式 <see cref="SystemClock"/> 配固定時間來源；來源帶 100ns 尾數（.1234567），
/// 用來證明首次回應的時間等於 <c>datetime2(6)</c> 保存值，而不是只在測試替身的整秒時間下成立。
/// </summary>
public static class PreciseClock
{
    /// <summary>欄位 <c>datetime2(6)</c> 保存的值：不含最後一位 100ns。</summary>
    public static DateTime Saved(DateTime wholeSecond) => wholeSecond.AddTicks(1234560);

    public static IClock At(DateTime wholeSecond) => new SystemClock(
        new FixedTimeProvider(new DateTimeOffset(wholeSecond.AddTicks(1234567), TimeSpan.FromHours(8))),
        TimeSpan.FromHours(8));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}

/// <summary>每個測試用不同的公司 Id，令共用的 tst_* 表內資料互不干擾。</summary>
public static class TestCompanies
{
    private static long _next = 1000;

    public static long Next() => Interlocked.Increment(ref _next);
}
