using Microsoft.Data.SqlClient;
using SummerBoot.Core;
using SummerBoot.Repository;
using SummerBoot.Repository.ExpressionParser.Parser;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace SummerBoot.SqlServer;

public class SqlServerDatabaseSpecificProvider : DefaultDatabaseSpecificProvider, IDatabaseSpecificProvider
{
    public SqlServerDatabaseSpecificProvider(IUnitOfWork uow) : base(uow)
    {
    }
    public override void FastBatchInsert<T>(List<T> list)
    {
        try
        {
            this.OpenDb();
            var (sqlBulkCopy, insertData) = GetCommand(list);
            using (sqlBulkCopy)
            {
                sqlBulkCopy.WriteToServer(insertData);
            }
        }
        finally
        {
            this.CloseDb();
        }
    }

    public override async Task FastBatchInsertAsync<T>(List<T> list)
    {
        try
        {
            this.OpenDb();
            var (sqlBulkCopy, insertData) = GetCommand(list);
            using (sqlBulkCopy)
            {
                await sqlBulkCopy.WriteToServerAsync(insertData);
            }
        }
        finally
        {
            this.CloseDb();
        }
    }

    public override void FastBatchUpdate<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();
        ExecuteChunkedBatchUpdate(list, setColumns, keyColumns, BuildBatchUpdateSql(tableName, setColumns, keyColumns));
    }

    public override async Task FastBatchUpdateAsync<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();
        await ExecuteChunkedBatchUpdateAsync(list, setColumns, keyColumns, BuildBatchUpdateSql(tableName, setColumns, keyColumns));
    }

    //sqlserver: UPDATE ... FROM (VALUES ...) JOIN, one set-based statement per chunk
    private Func<int, string> BuildBatchUpdateSql(string tableName, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> setColumns, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> keyColumns)
    {
        return rowCount =>
        {
            var rows = new List<string>();
            for (var row = 0; row < rowCount; row++)
            {
                var values = new List<string>();
                var columnIndex = 0;
                foreach (var column in setColumns.Concat(keyColumns))
                {
                    values.Add(parameterPrefix + "p" + row + "c" + columnIndex);
                    columnIndex++;
                }
                rows.Add("(" + string.Join(",", values) + ")");
            }

            var srcColumns = string.Join(",", setColumns.Concat(keyColumns).Select(it => BoxColumnName(it.Name)));
            var onClause = string.Join(" and ", keyColumns.Select(it => "dst." + BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            var setClause = string.Join(", ", setColumns.Select(it => BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            return $"update dst set {setClause} from {tableName} as dst inner join (values {string.Join(",", rows)}) as src({srcColumns}) on {onClause}";
        };
    }

    private (SqlBulkCopy, DataTable) GetCommand<T>(List<T> list)
    {
        var sqlBulkCopy = this.dbTransaction == null ?
            new SqlBulkCopy((SqlConnection)this.dbConnection) :
            new SqlBulkCopy((SqlConnection)this.dbConnection, SqlBulkCopyOptions.KeepIdentity, (SqlTransaction)this.dbTransaction);
        var internalResult = GetBatchQueryCondition(list);
        sqlBulkCopy.DestinationTableName = internalResult.Sql;
        sqlBulkCopy.BatchSize = 1000;
        foreach (var mapping in internalResult.PropertyInfoMappings)
        {
            sqlBulkCopy.ColumnMappings.Add(mapping.PropertyInfo.Name, mapping.ColumnName);
        }
        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
        return (sqlBulkCopy, insertData);
    }

    public override FastBatchQueryCondition GetBatchQueryCondition<T>(List<T> insertEntities)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);

        var result = new FastBatchQueryCondition()
        {
            Sql = tableName,
            PropertyInfoMappings = table.Columns.Where(it => !(it.IsKey && it.IsDatabaseGeneratedIdentity)).Select(it => new DbQueryResultPropertyInfoMapping() { ColumnName = it.Name, PropertyInfo = it.Property }).ToList()
        };

        return result;
    }
}