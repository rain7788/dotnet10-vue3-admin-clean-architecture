using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Art.Tests.TestSupport;

/// <summary>
/// 在第一次开启事务前执行一次回调，用于在“已读取、未写入”之间插入并发操作
/// </summary>
public sealed class OnceBeforeTransaction(Func<Task> callback) : DbTransactionInterceptor
{
    public bool Fired { get; private set; }

    public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
        DbConnection connection, TransactionStartingEventData eventData, InterceptionResult<DbTransaction> result,
        CancellationToken cancellationToken = default)
    {
        if (!Fired)
        {
            Fired = true;
            await callback();
        }

        return result;
    }
}

/// <summary>
/// 在第一条 UPDATE 语句执行后执行一次回调，用于在两条写语句之间插入并发操作
/// </summary>
public sealed class OnceAfterUpdate(Func<Task> callback) : DbCommandInterceptor
{
    public bool Fired { get; private set; }

    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (!Fired && command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase))
        {
            Fired = true;
            await callback();
        }

        return result;
    }
}

/// <summary>
/// 在第一条写语句（INSERT/UPDATE）执行前执行一次回调，用于在“已读取、未写入”之间插入并发操作
/// </summary>
public sealed class OnceBeforeWrite(Func<Task> callback) : DbCommandInterceptor
{
    public bool Fired { get; private set; }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await FireBeforeWriteAsync(command);
        return result;
    }

    // EF 保存实体时通过 Reader 执行写语句（同时读取影响行数）
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await FireBeforeWriteAsync(command);
        return result;
    }

    private async Task FireBeforeWriteAsync(DbCommand command)
    {
        var sql = command.CommandText.TrimStart();
        if (Fired || !(sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase) || sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)))
            return;

        Fired = true;
        await callback();
    }
}

/// <summary>
/// 在第一次查询指定表之前执行一次回调，用于在两次查询之间插入并发操作
/// </summary>
public sealed class OnceBeforeQuery(string table, Func<Task> callback) : DbCommandInterceptor
{
    public bool Fired { get; private set; }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (!Fired && command.CommandText.Contains($"\"{table}\"", StringComparison.Ordinal))
        {
            Fired = true;
            await callback();
        }

        return result;
    }
}
