using SummerBoot.Core;
using SummerBoot.Repository;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SummerBoot.Sqlite;

public class SqliteDatabaseSpecificProvider : DefaultDatabaseSpecificProvider, IDatabaseSpecificProvider
{
    public SqliteDatabaseSpecificProvider(IUnitOfWork uow) : base(uow)
    {
    }
    public override void FastBatchInsert<T>(List<T> list)
    {
        throw new System.NotImplementedException();
    }

    public override async Task FastBatchInsertAsync<T>(List<T> list)
    {
       
    }

    public override void FastBatchUpdate<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();
        //sqlite has no set-based bulk update: run one parameterized statement per row in a single transaction
        ExecuteChunkedBatchUpdate(list, setColumns, keyColumns, BuildBatchUpdateSql(tableName, setColumns, keyColumns), maxRowsPerBatch: 1);
    }

    public override async Task FastBatchUpdateAsync<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();
        await ExecuteChunkedBatchUpdateAsync(list, setColumns, keyColumns, BuildBatchUpdateSql(tableName, setColumns, keyColumns), maxRowsPerBatch: 1);
    }

    private Func<int, string> BuildBatchUpdateSql(string tableName, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> setColumns, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> keyColumns)
    {
        return rowCount =>
        {
            var setParts = new List<string>();
            var whereParts = new List<string>();
            var columnIndex = 0;
            foreach (var column in setColumns)
            {
                setParts.Add(BoxColumnName(column.Name) + " = " + parameterPrefix + "p0c" + columnIndex);
                columnIndex++;
            }
            foreach (var column in keyColumns)
            {
                whereParts.Add(BoxColumnName(column.Name) + " = " + parameterPrefix + "p0c" + columnIndex);
                columnIndex++;
            }
            return $"update {tableName} set {string.Join(", ", setParts)} where {string.Join(" and ", whereParts)}";
        };
    }
}