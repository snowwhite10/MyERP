using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Diagnostics;
using MyERP.Modules.Finance.Domain;
using MyERP.Modules.Finance.Application;
using MyERP.Modules.Finance.Infrastructure;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Modules.MasterData.Contracts;
using MyERP.Shared.Security;
using Moq;

namespace MyERP.IntegrationTests.Database;

public sealed class FiStatementStoreTests(TestDatabase database)
{
    [Fact]
    public async Task FI_STMT_024_SingleSettlementWithTwoThousandTwoHundredFiveReceivablesIsAtomicAndBounded()
    {
        const int lineCount = 2205;
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 4);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var commands = new StatementCommandCounter();
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).AddInterceptors(commands).Options,
            [new FiStatementManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()],
            new FixedCompany(companyId));
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId, CustomerId = 42,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        var keys = Enumerable.Range(1, lineCount).Select(i => new GlSourceKey {
            CompanyId = companyId, SourceModule = "SD", SourceType = "Invoice",
            SourceId = 120000 + i, SourceVersion = 1, Fingerprint = $"bulk-{i}",
            CreatedAt = now, CreatedBy = 7, Version = 1 }).ToArray();
        db.Set<GlSourceKey>().AddRange(keys);
        await db.SaveChangesAsync(token);
        var journals = keys.Select(key => new GlJournal { CompanyId = companyId,
            PeriodId = period.Id, SourceKeyId = key.Id, BusinessDate = day,
            BaseCurrency = "CNY", TotalDebit = 1m, TotalCredit = 1m,
            CreatedAt = now, CreatedBy = 7, Version = 1 }).ToArray();
        db.Set<GlJournal>().AddRange(journals);
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().AddRange(keys.Zip(journals, (key, journal) => new SalesSource {
            CompanyId = companyId, CustomerId = 42, SourceType = SalesSourceType.Invoice,
            SourceId = key.SourceId, SourceVersion = 1, Fingerprint = key.Fingerprint,
            GlJournalId = journal.Id, BusinessDate = day, Currency = "CNY", BaseCurrency = "CNY",
            ExchangeRate = 1m, NetAmount = 1m, GrossAmount = 1m,
            BaseNetAmount = 1m, BaseGrossAmount = 1m, CreatedAt = now, CreatedBy = 7, Version = 1 }));
        db.Set<PostedReceivable>().AddRange(keys.Select(key => new PostedReceivable {
            CompanyId = companyId, CustomerId = 42, SourceType = "Invoice", SourceId = key.SourceId,
            BaseCurrency = "CNY", OriginalBaseAmount = 1m, OpenBaseAmount = 1m,
            PostingDate = day, CreatedAt = now, CreatedBy = 7, Version = 1 }));
        await db.SaveChangesAsync(token);
        var receivableIds = await db.Set<PostedReceivable>().AsNoTracking()
            .Where(x => x.CompanyId == companyId).OrderBy(x => x.Id).Select(x => x.Id).ToArrayAsync(token);
        Assert.Equal(lineCount, receivableIds.Length);
        var receiptKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI",
            SourceType = "SalesCollection", SourceId = 130001, SourceVersion = 1,
            Fingerprint = "bulk-receipt", CreatedAt = now, CreatedBy = 7, Version = 1 };
        var settlementKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI",
            SourceType = CollectionSettlement.CollectionWriteOffType, SourceId = 130002,
            SourceVersion = 1, Fingerprint = "bulk-settlement", CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().AddRange(receiptKey, settlementKey);
        await db.SaveChangesAsync(token);
        var receiptJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = receiptKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = lineCount, TotalCredit = lineCount,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        var settlementJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = settlementKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = lineCount, TotalCredit = lineCount,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().AddRange(receiptJournal, settlementJournal);
        await db.SaveChangesAsync(token);
        var receipt = new CollectionReceipt { CompanyId = companyId, CustomerId = 42,
            SourceId = 130001, SourceVersion = 1, Fingerprint = "bulk-receipt",
            GlJournalId = receiptJournal.Id, BusinessDate = day, BankAccountId = 1,
            BankReference = $"STMT-BULK-{companyId}", BaseCurrency = "CNY",
            // BR-FI-033: a posted receipt starts fully unapplied; settlement reduces it below.
            Amount = lineCount, UnappliedAmount = lineCount, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<CollectionReceipt>().Add(receipt);
        await db.SaveChangesAsync(token);
        var settlement = new CollectionSettlement { CompanyId = companyId, CustomerId = 42,
            SourceId = 130002, SourceVersion = 1, Fingerprint = "bulk-settlement",
            GlJournalId = settlementJournal.Id, ReceiptId = receipt.Id, BusinessDate = day,
            BaseCurrency = "CNY", TotalAmount = lineCount,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<CollectionSettlement>().Add(settlement);
        await db.SaveChangesAsync(token);
        db.Set<CollectionAllocation>().AddRange(receivableIds.Select(id => new CollectionAllocation {
            CompanyId = companyId, SettlementId = settlement.Id, ReceiptId = receipt.Id,
            ReceivableId = id, Amount = 1m, CreatedAt = now, CreatedBy = 7, Version = 1 }));
        receipt.UnappliedAmount = 0m;
        await db.SaveChangesAsync(token);
        db.ChangeTracker.Clear();

        var owner = NewOwner(db, companyId);
        commands.Reset();
        GC.Collect();
        var baseline = GC.GetTotalMemory(true);
        var peak = baseline;
        using var sampling = new CancellationTokenSource();
        var sampler = Task.Run(async () => {
            while (!sampling.IsCancellationRequested) {
                peak = Math.Max(peak, GC.GetTotalMemory(false));
                try { await Task.Delay(10, sampling.Token); }
                catch (OperationCanceledException) { break; }
            }
        }, token);
        var timer = Stopwatch.StartNew();
        var capture = await owner.CaptureAsync(42, day, day, token);
        timer.Stop();
        sampling.Cancel();
        await sampler;
        peak = Math.Max(peak, GC.GetTotalMemory(false));
        Assert.Equal(lineCount * 2, capture.TotalLines);
        Assert.Equal(0m, capture.Closing);
        Assert.Equal(50, capture.Lines.Count);
        Assert.InRange(commands.MaxParameterCount, 1, 2100);
        Assert.InRange(peak - baseline, 0, 128L * 1024 * 1024);
        Console.WriteLine($"FI-STMT-024: peak managed delta={peak - baseline:N0} bytes; SQL parameters max={commands.MaxParameterCount}; capture={timer.ElapsedMilliseconds} ms");

        // A later incomplete source must invalidate the whole company capture, not save a partial set.
        var brokenKey = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 140001, SourceVersion = 1,
            Fingerprint = "bulk-missing", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(brokenKey);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = brokenKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 1m, TotalCredit = 1m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => owner.CaptureAsync(42, day, day, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
        Assert.Equal(1, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
        Assert.Equal(0m, (await owner.ReadAsync(capture.ManifestId, 42, day, day, 1, 50, token)).Closing);
    }

    private sealed class StatementCommandCounter : DbCommandInterceptor
    {
        public int MaxParameterCount { get; private set; }
        public void Reset() => MaxParameterCount = 0;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            MaxParameterCount = Math.Max(MaxParameterCount, command.Parameters.Count);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    [Fact]
    public void FI_STMT_023_LargeAllocationReceivableIdsStayWithinSqlParameterBudget()
    {
        var ids = Enumerable.Range(1, 2205).Select(x => (long)x).Concat([1L, 2205L]);
        var batches = FiCustomerStatementSourceReader.BatchReceivableIds(ids).ToArray();
        Assert.Equal(23, batches.Length);
        Assert.All(batches, batch => Assert.InRange(batch.Length, 1, 100));
        Assert.Equal(Enumerable.Range(1, 2205).Select(x => (long)x), batches.SelectMany(x => x));
    }

    [Fact]
    public async Task FI_STMT_018_TwoHundredFivePostedRowsPageWithoutLosingBalance()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 4);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        await using var db = NewSourceDb(companyId);
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId, CustomerId = 42,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId, CustomerId = 43,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        var keys = Enumerable.Range(1, 1205).Select(i => new GlSourceKey {
            CompanyId = companyId, SourceModule = "SD", SourceType = "Invoice",
            SourceId = 99000 + i, SourceVersion = 1, Fingerprint = $"page-{i}",
            CreatedAt = now, CreatedBy = 7, Version = 1 }).ToArray();
        db.Set<GlSourceKey>().AddRange(keys);
        await db.SaveChangesAsync(token);
        var journals = keys.Select(key => new GlJournal { CompanyId = companyId,
            PeriodId = period.Id, SourceKeyId = key.Id, BusinessDate = day,
            BaseCurrency = "CNY", TotalDebit = 1m, TotalCredit = 1m,
            CreatedAt = now, CreatedBy = 7, Version = 1 }).ToArray();
        db.Set<GlJournal>().AddRange(journals);
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().AddRange(keys.Zip(journals, (key, journal) => new SalesSource {
            CompanyId = companyId, CustomerId = key.SourceId <= 99205 ? 42 : 43,
            SourceType = SalesSourceType.Invoice,
            SourceId = key.SourceId, SourceVersion = 1, Fingerprint = key.Fingerprint,
            GlJournalId = journal.Id, BusinessDate = day, Currency = "CNY",
            BaseCurrency = "CNY", ExchangeRate = 1m, NetAmount = 1m,
            GrossAmount = 1m, BaseNetAmount = 1m, BaseGrossAmount = 1m,
            CreatedAt = now, CreatedBy = 7, Version = 1 }));
        db.Set<PostedReceivable>().AddRange(keys.Select(key => new PostedReceivable {
            CompanyId = companyId, CustomerId = key.SourceId <= 99205 ? 42 : 43,
            SourceType = "Invoice",
            SourceId = key.SourceId, BaseCurrency = "CNY", OriginalBaseAmount = 1m,
            OpenBaseAmount = 1m, PostingDate = day, CreatedAt = now,
            CreatedBy = 7, Version = 1 }));
        await db.SaveChangesAsync(token);
        db.ChangeTracker.Clear();

        var owner = NewOwner(db, companyId);
        var capture = await owner.CaptureAsync(42, day, day, token);
        var first = await owner.ReadAsync(capture.ManifestId, 42, day, day, 1, 200, token);
        var second = await owner.ReadAsync(capture.ManifestId, 42, day, day, 2, 200, token);
        Assert.Equal(205, capture.TotalLines);
        Assert.Equal(50, capture.Lines.Count);
        Assert.Equal(200, first.Lines.Count);
        Assert.Equal(5, second.Lines.Count);
        Assert.Equal(205m, first.Closing);
        Assert.Equal(200m, first.Lines[^1].RunningBalance);
        Assert.Equal(201m, second.Lines[0].RunningBalance);
        Assert.Equal(205m, second.Lines[^1].RunningBalance);
        Assert.Equal(Enumerable.Range(99001, 205).Select(i => (long)i),
            first.Lines.Concat(second.Lines).Select(x => x.Movement.SourceId));
        var saved = await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.Id == capture.ManifestId, token);
        Assert.InRange(saved.RowsJson.Length, 1, 250_000);

        // A later page must still be verified for the whole company before any new manifest is saved.
        var missingKey = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 110500, SourceVersion = 1,
            Fingerprint = "missing-page-source", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(missingKey);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = missingKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 1m, TotalCredit = 1m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        await Assert.ThrowsAsync<BusinessRuleException>(() => owner.CaptureAsync(42, day, day, token));
        Assert.Equal(1, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }

    [Fact]
    public async Task FI_STMT_004_010_EmptyCaptureAndRolledBackPostingDoNotInventBalance()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 4);
        await using var readerDb = NewSourceDb(companyId);
        await using var writerDb = NewSourceDb(companyId);
        var owner = NewOwner(readerDb, companyId);

        var empty = await owner.CaptureAsync(42, day, day, token);
        Assert.Equal(0m, empty.Opening);
        Assert.Equal(0m, empty.Closing);
        Assert.Equal(0, empty.TotalLines);
        Assert.Empty(empty.Lines);
        Assert.Empty((await owner.ReadAsync(empty.ManifestId, 42, day, day, 2, 1, token)).Lines);

        await using (var failedPosting = await writerDb.Database.BeginTransactionAsync(token))
        {
            await AddInvoiceAsync(writerDb, companyId, 42, 98201, day, 19m, token);
            await failedPosting.RollbackAsync(token);
        }
        // EF retains tracked entities after SQL rollback; the next posting is a new unit of work.
        writerDb.ChangeTracker.Clear();
        var afterRollback = await owner.CaptureAsync(42, day, day, token);
        Assert.Equal(0m, afterRollback.Closing);
        Assert.Empty(afterRollback.Lines);
        Assert.NotEqual(empty.ManifestId, afterRollback.ManifestId);
        Assert.Equal(2, await readerDb.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));

        await AddInvoiceAsync(writerDb, companyId, 42, 98202, day, 19m, token);
        var committed = await owner.CaptureAsync(42, day, day, token);
        Assert.Equal(19m, committed.Closing);
        Assert.Single(committed.Lines);
        Assert.Equal(0m, (await owner.ReadAsync(afterRollback.ManifestId, 42,
            day, day, 1, 1, token)).Closing);
    }

    [Fact]
    public async Task FI_STMT_010_IncompletePostedEvidenceNeverPersistsPartialManifest()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 4);
        await using var db = NewSourceDb(companyId);
        await AddInvoiceAsync(db, companyId, 42, 98211, day, 11m, token);
        var owner = NewOwner(db, companyId);
        var valid = await owner.CaptureAsync(42, day, day, token);
        Assert.Equal(11m, valid.Closing);

        var broken = await db.Set<PostedReceivable>().SingleAsync(x => x.SourceId == 98211, token);
        db.Set<PostedReceivable>().Remove(broken);
        await db.SaveChangesAsync(token);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            owner.CaptureAsync(42, day, day, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
        Assert.Equal(1, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
        Assert.Equal(11m, (await owner.ReadAsync(valid.ManifestId, 42,
            day, day, 1, 1, token)).Closing);
    }

    [Fact]
    public async Task FI_STMT_009_MissingManifestIsRefusedWithoutSavingOrRecapturing()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 4);
        await using var db = NewSourceDb(companyId);
        await AddInvoiceAsync(db, companyId, 42, 98221, day, 11m, token);
        var owner = NewOwner(db, companyId);

        var absent = await Assert.ThrowsAsync<ConflictException>(() =>
            owner.ReadAsync(long.MaxValue, 42, day, day, 1, 50, token));
        Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", absent.ErrorCode);
        Assert.Equal(0, await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));

        var saved = await owner.CaptureAsync(42, day, day, token);
        await Assert.ThrowsAsync<ConflictException>(() =>
            owner.ReadAsync(long.MaxValue, 42, day, day, 1, 50, token));
        Assert.Equal(saved.ManifestId, (await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .SingleAsync(x => x.CompanyId == companyId, token)).Id);
        Assert.Equal(11m, (await owner.ReadAsync(saved.ManifestId, 42, day, day, 1, 50, token)).Closing);
    }

    [Fact]
    public async Task FI_STMT_008_InFlightBackdatedPostingEntersOnlyLaterCapture()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var from = new DateOnly(2026, 12, 2);
        await using var readerDb = NewSourceDb(companyId);
        await using var writerDb = NewSourceDb(companyId);
        var company = new FixedCompany(companyId);
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }));
        var labels = new Mock<ICustomerLabels>();
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [42] = new(42, "C42", "Customer 42", true, false) });
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var clock = new FixedClock(new DateTime(2026, 12, 4, 8, 0, 0));
        var reader = new FiCustomerStatementOwner(readerDb, company, auth.Object, labels.Object,
            currencies.Object, clock);

        await AddInvoiceAsync(readerDb, companyId, 42, 98101, from, 10m, token);
        await using var pending = await writerDb.Database.BeginTransactionAsync(token);
        await AddInvoiceAsync(writerDb, companyId, 42, 98102, from, 20m, token);
        var beforeCommit = await reader.CaptureAsync(42, from, from, token);
        Assert.Equal(10m, beforeCommit.Closing);
        Assert.Equal([98101L], beforeCommit.Lines.Select(x => x.Movement.SourceId));

        await pending.CommitAsync(token);
        var oldPage = await reader.ReadAsync(beforeCommit.ManifestId, 42, from, from, 1, 1, token);
        var oldBeyondPage = await reader.ReadAsync(beforeCommit.ManifestId, 42, from, from, 2, 1, token);
        var afterCommit = await reader.CaptureAsync(42, from, from, token);
        Assert.Equal(10m, oldPage.Closing);
        Assert.Equal(10m, oldBeyondPage.Closing);
        Assert.Empty(oldBeyondPage.Lines);
        Assert.Equal(30m, afterCommit.Closing);
        Assert.Equal([98101L, 98102L], afterCommit.Lines.Select(x => x.Movement.SourceId));
    }

    [Fact]
    public async Task FI_STMT_008_OwnerCaptureFreezesPostedRowsAcrossTwoConnections()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var firstDay = new DateOnly(2026, 12, 1);
        var secondDay = firstDay.AddDays(1);
        await using var firstDb = NewSourceDb(companyId);
        await using var secondDb = NewSourceDb(companyId);
        await AddInvoiceAsync(firstDb, companyId, 42, 98001, firstDay, 100m, token);
        var current = new FixedCompany(companyId);
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }));
        var labels = new Mock<ICustomerLabels>();
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [42] = new(42, "C42", "Customer 42", true, false) });
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        var clock = new FixedClock(new DateTime(2026, 12, 4, 8, 0, 0));
        var first = new FiCustomerStatementOwner(firstDb, current, auth.Object, labels.Object,
            currencies.Object, clock);
        var second = new FiCustomerStatementOwner(secondDb, current, auth.Object, labels.Object,
            currencies.Object, clock);
        var old = await first.CaptureAsync(42, secondDay, secondDay, token);
        Assert.Equal(100m, old.Opening);
        Assert.Empty(old.Lines);
        await AddInvoiceAsync(secondDb, companyId, 42, 98002, secondDay, 25m, token);
        var oldAgain = await second.ReadAsync(old.ManifestId, 42, secondDay, secondDay, 1, 1, token);
        var fresh = await second.CaptureAsync(42, secondDay, secondDay, token);
        Assert.Equal(100m, oldAgain.Opening);
        Assert.Empty(oldAgain.Lines);
        Assert.Equal(125m, fresh.Closing);
        Assert.Single(fresh.Lines);
        Assert.NotEqual(old.ManifestId, fresh.ManifestId);
        await AddInvoiceAsync(firstDb, companyId, 42, 98003, secondDay, 5m, token);
        var paged = await first.CaptureAsync(42, secondDay, secondDay, token);
        var firstPage = await second.ReadAsync(paged.ManifestId, 42, secondDay, secondDay, 1, 1, token);
        var secondPage = await second.ReadAsync(paged.ManifestId, 42, secondDay, secondDay, 2, 1, token);
        Assert.Equal(2, firstPage.TotalLines);
        Assert.Equal(2, secondPage.TotalLines);
        Assert.Equal(125m, firstPage.Lines[0].RunningBalance);
        Assert.Equal(130m, secondPage.Lines[0].RunningBalance);
        Assert.Equal(130m, secondPage.Closing);
        Assert.Equal(100m, (await first.ReadAsync(old.ManifestId, 42,
            secondDay, secondDay, 2, 1, token)).Closing);
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel>());
        await Assert.ThrowsAsync<NotFoundException>(() => second.ReadAsync(
            paged.ManifestId, 42, secondDay, secondDay, 1, 1, token));
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [42] = new(42, "C42", "Customer 42", true, false) });
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company },
                [901]));
        await Assert.ThrowsAsync<ConflictException>(() => second.ReadAsync(
            paged.ManifestId, 42, secondDay, secondDay, 1, 1, token));
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Self }));
        await Assert.ThrowsAsync<ForbiddenException>(() => second.ReadAsync(
            paged.ManifestId, 42, secondDay, secondDay, 1, 1, token));
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope>()));
        await Assert.ThrowsAsync<ForbiddenException>(() => second.ReadAsync(
            old.ManifestId, 42, secondDay, secondDay, 1, 1, token));
    }
    [Fact]
    public async Task FI_STMT_015_ReaderRejectsPostedGlWithoutFiSource()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 3);
        await using var db = NewSourceDb(companyId);
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = day.ToDateTime(TimeOnly.MinValue), CreatedBy = 7, Version = 1 };
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 7001, SourceVersion = 1,
            Fingerprint = "missing-source", CreatedAt = day.ToDateTime(TimeOnly.MinValue),
            CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = key.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 1m, TotalCredit = 1m,
            CreatedAt = day.ToDateTime(TimeOnly.MinValue), CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new FiCustomerStatementSourceReader(db).ReadVerifiedAsync(companyId, 42, "CNY", day, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
    }

    [Fact]
    public async Task FI_STMT_015_ReaderRejectsInvoiceWithoutPostedReceivable()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 3);
        await using var db = NewSourceDb(companyId);
        await AddInvoiceAsync(db, companyId, 42, 7002, day, 9m, token);
        var ar = await db.Set<PostedReceivable>().SingleAsync(x => x.SourceId == 7002, token);
        db.Set<PostedReceivable>().Remove(ar);
        await db.SaveChangesAsync(token);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new FiCustomerStatementSourceReader(db).ReadVerifiedAsync(companyId, 42, "CNY", day, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
    }

    [Fact]
    public async Task FI_STMT_014_UnpostedAndDeletedCollectionDocumentsCannotChangePostedBalance()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2024, 2, 29);
        var now = day.ToDateTime(new TimeOnly(12, 0));
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new CollectionReceiptDocumentDbModel(),
                new CollectionSettlementDocumentDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()],
            new FixedCompany(companyId));
        await AddInvoiceAsync(db, companyId, 42, 98701, day, 100m, token);
        var states = new[] { CollectionReceiptDocumentStatus.Draft,
            CollectionReceiptDocumentStatus.Pending, CollectionReceiptDocumentStatus.Rejected };
        for (var index = 0; index < states.Length; index++)
        {
            db.Set<CollectionReceiptDocument>().Add(new CollectionReceiptDocument
            {
                CompanyId = companyId, CustomerId = 42, DocumentNo = $"STMT-UNPOSTED-{index}",
                BusinessDate = day, Currency = "CNY", Amount = 10m, BankAccountId = 1,
                BankReference = $"STMT-UNPOSTED-{index}", Status = states[index],
                IsDeleted = index == 2, DeletedAt = index == 2 ? now : null,
                CreatedAt = now, CreatedBy = 7, Version = 1
            });
            db.Set<CollectionSettlementDocument>().Add(new CollectionSettlementDocument
            {
                CompanyId = companyId, CustomerId = 42, DocumentNo = $"STMT-ALLOC-{index}",
                BusinessDate = day, Currency = "CNY", ReceiptId = 100 + index,
                TotalAmount = 10m, Status = (CollectionSettlementDocumentStatus)index,
                IsDeleted = index == 2, DeletedAt = index == 2 ? now : null,
                CreatedAt = now, CreatedBy = 7, Version = 1
            });
        }
        await db.SaveChangesAsync(token);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token);
        var rows = await new FiCustomerStatementSourceReader(db)
            .ReadVerifiedAsync(companyId, 42, "CNY", day, token);
        Assert.Equal([98701L], rows.Select(x => x.SourceId));
        var statement = FiStatementRules.Calculate(companyId, 42, "CNY", day, day, rows);
        Assert.Equal(100m, statement.Closing);
        Assert.Single(statement.Lines);
    }

    [Fact]
    public async Task FI_STMT_005_013_ReaderIsolatesCompanyAndIncludesOnlyThroughDate()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var foreignCompanyId = TestCompanies.Next();
        var firstDay = new DateOnly(2024, 2, 28);
        var leapDay = firstDay.AddDays(1);
        var nextDay = leapDay.AddDays(1);
        await using var db = NewSourceDb(companyId);
        await using var foreignDb = NewSourceDb(foreignCompanyId);
        await AddInvoiceAsync(db, companyId, 42, 901, firstDay, 11m, token);
        await AddInvoiceAsync(db, companyId, 42, 902, leapDay, 13m, token);
        await AddInvoiceAsync(db, companyId, 42, 903, nextDay, 17m, token);
        // The foreign company's Posted GL key has no AR source. It must not make this company's read fail.
        var foreignKey = new GlSourceKey { CompanyId = foreignCompanyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 904, SourceVersion = 1,
            Fingerprint = "foreign", CreatedAt = new DateTime(2024, 2, 29),
            CreatedBy = 7, Version = 1 };
        foreignDb.Set<GlSourceKey>().Add(foreignKey);
        await foreignDb.SaveChangesAsync(token);
        var foreignPeriod = new GlPeriod { CompanyId = foreignCompanyId,
            StartDate = firstDay, EndDate = nextDay, CreatedAt = new DateTime(2024, 2, 29),
            CreatedBy = 7, Version = 1 };
        foreignDb.Set<GlPeriod>().Add(foreignPeriod);
        await foreignDb.SaveChangesAsync(token);
        foreignDb.Set<GlJournal>().Add(new GlJournal { CompanyId = foreignCompanyId,
            PeriodId = foreignPeriod.Id, SourceKeyId = foreignKey.Id, BusinessDate = leapDay,
            BaseCurrency = "CNY", TotalDebit = 1m, TotalCredit = 1m,
            CreatedAt = new DateTime(2024, 2, 29), CreatedBy = 7, Version = 1 });
        await foreignDb.SaveChangesAsync(token);

        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token);
        var reader = new FiCustomerStatementSourceReader(db);
        var beforeLeap = await reader.ReadVerifiedAsync(companyId, 42, "CNY", firstDay, token);
        var onLeap = await reader.ReadVerifiedAsync(companyId, 42, "CNY", leapDay, token);
        var afterLeap = await reader.ReadVerifiedAsync(companyId, 42, "CNY", nextDay, token);
        Assert.Equal([901L], beforeLeap.Select(x => x.SourceId));
        Assert.Equal([901L, 902L], onLeap.OrderBy(x => x.BusinessDate).Select(x => x.SourceId));
        Assert.Equal([901L, 902L, 903L], afterLeap.OrderBy(x => x.BusinessDate).Select(x => x.SourceId));
        Assert.Equal(11m, FiStatementRules.Calculate(companyId, 42, "CNY", leapDay,
            leapDay, onLeap).Opening);
        Assert.Equal(24m, FiStatementRules.Calculate(companyId, 42, "CNY", leapDay,
            leapDay, onLeap).Closing);
    }

    [Fact]
    public async Task FI_STMT_001_014_015_PostedInvoiceRequiresGlAndUnappliedReceiptIsExcluded()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var day = new DateOnly(2026, 12, 2);
        var now = new DateTime(2026, 12, 2, 16, 0, 0);
        await using var db = new MyErpDbContext(new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
            [new FiStatementManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
                new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()],
            new FixedCompany(companyId));
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        await db.SaveChangesAsync(token);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "SD", SourceType = "Invoice",
            SourceId = 101, SourceVersion = 1, Fingerprint = "invoice", CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        await db.SaveChangesAsync(token);
        var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = key.Id, BusinessDate = day, BaseCurrency = "CNY", TotalDebit = 100m,
            TotalCredit = 100m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(journal);
        await db.SaveChangesAsync(token);
        db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId,
            CustomerId = 42, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().Add(new SalesSource { CompanyId = companyId, CustomerId = 42,
            SourceType = SalesSourceType.Invoice, SourceId = 101, SourceVersion = 1,
            Fingerprint = "invoice", GlJournalId = journal.Id, BusinessDate = day,
            Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 100m, GrossAmount = 100m, BaseNetAmount = 100m,
            BaseGrossAmount = 100m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = companyId,
            CustomerId = 42, SourceType = "Invoice", SourceId = 101, BaseCurrency = "CNY",
            OriginalBaseAmount = 100m, OpenBaseAmount = 100m, PostingDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var receiptKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI",
            SourceType = "SalesCollection", SourceId = 201, SourceVersion = 1,
            Fingerprint = "receipt", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(receiptKey);
        await db.SaveChangesAsync(token);
        var receiptJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = receiptKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 25m, TotalCredit = 25m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(receiptJournal);
        await db.SaveChangesAsync(token);
        db.Set<CollectionReceipt>().Add(new CollectionReceipt { CompanyId = companyId,
            CustomerId = 42, SourceId = 201, SourceVersion = 1, Fingerprint = "receipt",
            GlJournalId = receiptJournal.Id, BusinessDate = day, BankAccountId = 1,
            BankReference = "STMT-UNAPPLIED-201", BaseCurrency = "CNY",
            Amount = 25m, UnappliedAmount = 25m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var reader = new FiCustomerStatementSourceReader(db);
        await using (var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token))
        {
            var rows = await reader.ReadVerifiedAsync(companyId, 42, "CNY", day, token);
            Assert.Single(rows);
            Assert.Equal(FiStatementMovementKind.Charge, rows[0].Kind);
            Assert.Equal(100m, rows[0].BaseAmount);
            await tx.CommitAsync(token);
        }
        var invoiceAr = await db.Set<PostedReceivable>().SingleAsync(x => x.SourceId == 101, token);
        var receipt = await db.Set<CollectionReceipt>().SingleAsync(x => x.SourceId == 201, token);
        var creditKey = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Return", SourceId = 301, SourceVersion = 1,
            Fingerprint = "credit", CreatedAt = now, CreatedBy = 7, Version = 1 };
        var settlementKey = new GlSourceKey { CompanyId = companyId, SourceModule = "FI",
            SourceType = CollectionSettlement.CollectionWriteOffType, SourceId = 401,
            SourceVersion = 1, Fingerprint = "allocation", CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().AddRange(creditKey, settlementKey);
        await db.SaveChangesAsync(token);
        var creditJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = creditKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 30m, TotalCredit = 30m, CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        var settlementJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = settlementKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 10m, TotalCredit = 10m, CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().AddRange(creditJournal, settlementJournal);
        await db.SaveChangesAsync(token);
        var credit = new SalesSource { CompanyId = companyId, CustomerId = 42,
            SourceType = SalesSourceType.Return, SourceId = 301, SourceVersion = 1,
            Fingerprint = "credit", GlJournalId = creditJournal.Id, BusinessDate = day,
            Currency = "CNY", BaseCurrency = "CNY", ExchangeRate = 1m,
            NetAmount = 30m, GrossAmount = 30m, BaseNetAmount = 30m,
            BaseGrossAmount = 30m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<SalesSource>().Add(credit);
        var settlement = new CollectionSettlement { CompanyId = companyId, CustomerId = 42,
            SourceId = 401, SourceVersion = 1, Fingerprint = "allocation",
            GlJournalId = settlementJournal.Id, ReceiptId = receipt.Id, BusinessDate = day,
            BaseCurrency = "CNY", TotalAmount = 10m, CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<CollectionSettlement>().Add(settlement);
        await db.SaveChangesAsync(token);
        db.Set<CreditAllocation>().Add(new CreditAllocation { CompanyId = companyId,
            CreditSourceId = credit.Id, ReceivableId = invoiceAr.Id, InvoiceLineId = 1,
            Quantity = 1m, NetAmount = 30m, GrossAmount = 30m,
            BaseNetAmount = 30m, BaseGrossAmount = 30m, CreatedAt = now,
            CreatedBy = 7, Version = 1 });
        db.Set<CollectionAllocation>().Add(new CollectionAllocation { CompanyId = companyId,
            SettlementId = settlement.Id, ReceiptId = receipt.Id, ReceivableId = invoiceAr.Id,
            Amount = 10m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        await using (var complete = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token))
        {
            var rows = await reader.ReadVerifiedAsync(companyId, 42, "CNY", day, token);
            Assert.Equal(3, rows.Count);
            Assert.Equal(100m, rows.Single(x => x.Kind == FiStatementMovementKind.Charge).BaseAmount);
            Assert.Equal(30m, rows.Single(x => x.Kind == FiStatementMovementKind.Credit).BaseAmount);
            Assert.Equal(10m, rows.Single(x => x.Kind == FiStatementMovementKind.Allocation).BaseAmount);
            Assert.Equal(60m, FiStatementRules.Calculate(companyId, 42, "CNY", day, day, rows).Closing);
            await complete.CommitAsync(token);
        }
        var foreignCurrencyKey = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 501, SourceVersion = 1,
            Fingerprint = "usd-invoice", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(foreignCurrencyKey);
        await db.SaveChangesAsync(token);
        var foreignCurrencyJournal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = foreignCurrencyKey.Id, BusinessDate = day, BaseCurrency = "USD",
            TotalDebit = 7m, TotalCredit = 7m, CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(foreignCurrencyJournal);
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().Add(new SalesSource { CompanyId = companyId, CustomerId = 42,
            SourceType = SalesSourceType.Invoice, SourceId = 501, SourceVersion = 1,
            Fingerprint = "usd-invoice", GlJournalId = foreignCurrencyJournal.Id,
            BusinessDate = day, Currency = "USD", BaseCurrency = "USD", ExchangeRate = 1m,
            NetAmount = 7m, GrossAmount = 7m, BaseNetAmount = 7m,
            BaseGrossAmount = 7m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = companyId,
            CustomerId = 42, SourceType = "Invoice", SourceId = 501, BaseCurrency = "USD",
            OriginalBaseAmount = 7m, OpenBaseAmount = 7m, PostingDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        await using (var isolated = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token))
        {
            var rows = await reader.ReadVerifiedAsync(companyId, 42, "CNY", day, token);
            Assert.Equal(3, rows.Count);
            await isolated.CommitAsync(token);
        }
        var orphanKey = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = 102, SourceVersion = 1,
            Fingerprint = "missing-ar", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(orphanKey);
        await db.SaveChangesAsync(token);
        db.Set<GlJournal>().Add(new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = orphanKey.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = 1m, TotalCredit = 1m, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        await using var broken = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Snapshot, token);
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            reader.ReadVerifiedAsync(companyId, 42, "CNY", day, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", error.ErrorCode);
    }
    [Fact]
    public async Task FI_STMT_008_TwoConnectionsKeepEarlierSavedSetAfterBackdatedInsert()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var from = new DateOnly(2026, 12, 2);
        var through = from.AddDays(1);
        var capturedAt = new DateTimeOffset(2026, 12, 4, 3, 0, 0, TimeSpan.FromHours(8));
        var first = new FiStatementMovement(101, companyId, 42, "CNY", from.AddDays(-1),
            capturedAt.DateTime.AddDays(-1), 1, FiStatementMovementKind.Charge, 100m,
            true, "SD", 501, 601);
        var second = new FiStatementMovement(102, companyId, 42, "CNY", from,
            capturedAt.DateTime, 2, FiStatementMovementKind.Allocation, 25m,
            true, "FI", 502, 602);

        await using var firstDb = NewDb(companyId);
        await using var secondDb = NewDb(companyId);
        var firstStore = new FiStatementManifestStore(firstDb);
        var secondStore = new FiStatementManifestStore(secondDb);
        var initial = await firstStore.SaveVerifiedAsync(FiStatementManifestCodec.Create(
            companyId, 42, "CNY", from, through, [first], 7, capturedAt,
            new string('a', 64)), token);
        var oldRead = await secondStore.ReadAsync(initial.Id, companyId, 42, 7,
            new string('a', 64), capturedAt, token);
        Assert.Equal(100m, oldRead.Opening);
        Assert.Empty(oldRead.Lines);

        // A second committed capture with a backdated line must not rewrite the earlier set.
        var fresh = await secondStore.SaveVerifiedAsync(FiStatementManifestCodec.Create(
            companyId, 42, "CNY", from, through, [first, second], 7,
            capturedAt.AddSeconds(1), new string('a', 64)), token);
        var oldAgain = await firstStore.ReadAsync(initial.Id, companyId, 42, 7,
            new string('a', 64), capturedAt.AddSeconds(1), token);
        var freshRead = await firstStore.ReadAsync(fresh.Id, companyId, 42, 7,
            new string('a', 64), capturedAt.AddSeconds(1), token);
        Assert.Equal(100m, oldAgain.Opening);
        Assert.Empty(oldAgain.Lines);
        Assert.Equal(75m, freshRead.Closing);
        Assert.Single(freshRead.Lines);
        Assert.Equal(25m, freshRead.Allocations);
        Assert.Equal(2, await firstDb.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 43, 7, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId + 1, 42, 7, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 8, new string('a', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 7, new string('b', 64), capturedAt, token));
        await Assert.ThrowsAsync<ConflictException>(() => secondStore.ReadAsync(
            initial.Id, companyId, 42, 7, new string('a', 64), capturedAt.AddMinutes(10), token));

        var corrupted = FiStatementManifestCodec.Create(companyId, 42, "CNY", from,
            through, [first], 7, capturedAt, new string('a', 64));
        corrupted.RowsSha256 = new string('0', 64);
        await Assert.ThrowsAsync<BusinessRuleException>(() => secondStore.SaveVerifiedAsync(
            corrupted, token));
        Assert.Equal(2, await secondDb.Set<FiStatementManifestRecord>().AsNoTracking()
            .CountAsync(x => x.CompanyId == companyId, token));
    }

    /// <summary>Damaged saved captures are inserted past the store guard and must fail by name without any write.</summary>
    [Fact]
    public async Task FI_STMT_009_DamagedSavedManifestFailsByNameWithoutMutation()
    {
        var token = TestContext.Current.CancellationToken;
        var companyId = TestCompanies.Next();
        var from = new DateOnly(2026, 12, 2);
        var capturedAt = new DateTimeOffset(2026, 12, 4, 3, 0, 0, TimeSpan.FromHours(8));
        var digest = new string('a', 64);
        var malformed = new string('g', 64);
        FiStatementManifestRecord NewRecord() => FiStatementManifestCodec.Create(companyId, 42, "CNY", from,
            from, [new FiStatementMovement(101, companyId, 42, "CNY", from, capturedAt.DateTime, 1,
                FiStatementMovementKind.Charge, 100m, true, "SD", 501, 601)], 7, capturedAt, digest);
        var valid = NewRecord();
        var nullRow = NewRecord();
        nullRow.RowsJson = "[null]";
        nullRow.RowsSha256 = FiStatementManifestCodec.Hash(nullRow.RowsJson);
        var badScope = NewRecord();
        badScope.ActorScopeDigest = malformed;
        var emptyScope = NewRecord();
        emptyScope.ActorScopeDigest = "";

        await using var db = NewDb(companyId);
        db.AddRange(valid, nullRow, badScope, emptyScope);
        await db.SaveChangesAsync(token);
        db.ChangeTracker.Clear();
        async Task<string> SnapshotAsync() => System.Text.Json.JsonSerializer.Serialize(
            await db.Set<FiStatementManifestRecord>().AsNoTracking()
                .Where(x => x.CompanyId == companyId).OrderBy(x => x.Id).ToListAsync(token));
        var before = await SnapshotAsync();
        var store = new FiStatementManifestStore(db);

        Assert.Equal(100m, (await store.ReadAsync(valid.Id, companyId, 42, 7, digest, capturedAt, token)).Closing);
        var incomplete = await Assert.ThrowsAsync<BusinessRuleException>(() => store.ReadAsync(
            nullRow.Id, companyId, 42, 7, digest, capturedAt, token));
        Assert.Equal("FI.STATEMENT.SOURCE_INCOMPLETE", incomplete.ErrorCode);
        foreach (var (id, scope) in new[] { (badScope.Id, digest), (badScope.Id, malformed), (emptyScope.Id, digest) })
        {
            var conflict = await Assert.ThrowsAsync<ConflictException>(() => store.ReadAsync(
                id, companyId, 42, 7, scope, capturedAt, token));
            Assert.Equal("FI.STATEMENT.MANIFEST_INVALID", conflict.ErrorCode);
        }
        Assert.Empty(db.ChangeTracker.Entries());
        Assert.Equal(before, await SnapshotAsync());
    }

    private MyErpDbContext NewDb(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiStatementManifestDbModel()], new FixedCompany(companyId));

    private static FiCustomerStatementOwner NewOwner(MyErpDbContext db, long companyId)
    {
        var auth = new Mock<ICurrentAuthorization>();
        auth.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new UserCompanyAuthorization(7, companyId, null, null, false,
                new Dictionary<string, DataScope> { [FiCustomerStatementOwner.ViewPermission] = DataScope.Company }));
        var labels = new Mock<ICustomerLabels>();
        labels.Setup(x => x.GetLabelsAsync(It.IsAny<IReadOnlyCollection<long>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<long, CustomerLabel> { [42] = new(42, "C42", "Customer 42", true, false) });
        var currencies = new Mock<ICurrencyLookup>();
        currencies.Setup(x => x.GetBaseCurrencyAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            new CurrencyInfo("CNY", "Yuan", null, 2, true, true));
        return new FiCustomerStatementOwner(db, new FixedCompany(companyId), auth.Object,
            labels.Object, currencies.Object, new FixedClock(new DateTime(2026, 12, 4, 8, 0, 0)));
    }

    private MyErpDbContext NewSourceDb(long companyId) => new(
        new DbContextOptionsBuilder<MyErpDbContext>()
            .UseMyErpSqlServer(database.ConnectionString).Options,
        [new FiStatementManifestDbModel(), new CustomerCreditDbModel(), new SalesSourceDbModel(),
            new CollectionDbModel(), new GlPeriodDbModel(), new GlJournalDbModel()],
        new FixedCompany(companyId));

    private static async Task AddInvoiceAsync(MyErpDbContext db, long companyId,
        long customerId, long sourceId, DateOnly day, decimal amount, CancellationToken token)
    {
        var now = day.ToDateTime(new TimeOnly(12, 0));
        var period = new GlPeriod { CompanyId = companyId, StartDate = day, EndDate = day,
            CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlPeriod>().Add(period);
        var key = new GlSourceKey { CompanyId = companyId, SourceModule = "SD",
            SourceType = "Invoice", SourceId = sourceId, SourceVersion = 1,
            Fingerprint = $"invoice-{sourceId}", CreatedAt = now, CreatedBy = 7, Version = 1 };
        db.Set<GlSourceKey>().Add(key);
        if (!await db.Set<CreditKey>().AnyAsync(x => x.CompanyId == companyId
            && x.CustomerId == customerId, token))
            db.Set<CreditKey>().Add(new CreditKey { CompanyId = companyId,
                CustomerId = customerId, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
        var journal = new GlJournal { CompanyId = companyId, PeriodId = period.Id,
            SourceKeyId = key.Id, BusinessDate = day, BaseCurrency = "CNY",
            TotalDebit = amount, TotalCredit = amount, CreatedAt = now,
            CreatedBy = 7, Version = 1 };
        db.Set<GlJournal>().Add(journal);
        await db.SaveChangesAsync(token);
        db.Set<SalesSource>().Add(new SalesSource { CompanyId = companyId,
            CustomerId = customerId, SourceType = SalesSourceType.Invoice,
            SourceId = sourceId, SourceVersion = 1, Fingerprint = key.Fingerprint,
            GlJournalId = journal.Id, BusinessDate = day, Currency = "CNY",
            BaseCurrency = "CNY", ExchangeRate = 1m, NetAmount = amount,
            GrossAmount = amount, BaseNetAmount = amount, BaseGrossAmount = amount,
            CreatedAt = now, CreatedBy = 7, Version = 1 });
        db.Set<PostedReceivable>().Add(new PostedReceivable { CompanyId = companyId,
            CustomerId = customerId, SourceType = "Invoice", SourceId = sourceId,
            BaseCurrency = "CNY", OriginalBaseAmount = amount, OpenBaseAmount = amount,
            PostingDate = day, CreatedAt = now, CreatedBy = 7, Version = 1 });
        await db.SaveChangesAsync(token);
    }
}
