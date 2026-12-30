using MySqlConnector;
using SummerBoot.Core;
using SummerBoot.Repository;
using SummerBoot.Repository.ExpressionParser.Parser;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace SummerBoot.Mysql;

public class MysqlDatabaseSpecificProvider : DefaultDatabaseSpecificProvider, IDatabaseSpecificProvider
{
    public MysqlDatabaseSpecificProvider(IUnitOfWork uow) : base(uow)
    {
    }
    public override void FastBatchInsert<T>(List<T> list)
    {
        try
        {
            this.OpenDb();
            var (mySqlBulkCopy, insertData) = GetCommand(list);
            mySqlBulkCopy.WriteToServer(insertData);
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
            var (mySqlBulkCopy, insertData) = GetCommand(list);
            await mySqlBulkCopy.WriteToServerAsync(insertData);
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

    //mysql: UPDATE dst JOIN (SELECT ... UNION ALL ...) src ON ... SET ... , one statement per chunk
    private Func<int, string> BuildBatchUpdateSql(string tableName, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> setColumns, List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo> keyColumns)
    {
        return rowCount =>
        {
            var selectParts = new List<string>();
            for (var row = 0; row < rowCount; row++)
            {
                var values = new List<string>();
                var columnIndex = 0;
                foreach (var column in setColumns.Concat(keyColumns))
                {
                    values.Add(parameterPrefix + "p" + row + "c" + columnIndex + " as " + BoxColumnName(column.Name));
                    columnIndex++;
                }
                selectParts.Add("select " + string.Join(",", values));
            }

            var onClause = string.Join(" and ", keyColumns.Select(it => "dst." + BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            var setClause = string.Join(", ", setColumns.Select(it => "dst." + BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            return $"update {tableName} as dst inner join ({string.Join(" union all ", selectParts)}) as src on {onClause} set {setClause}";
        };
    }

    private (MySqlBulkCopy, DataTable) GetCommand<T>(List<T> list)
    {
        var mySqlBulkCopy = new MySqlBulkCopy((MySqlConnection)this.dbConnection, (MySqlTransaction)this.dbTransaction);
        var internalResult = GetBatchQueryCondition(list);
        mySqlBulkCopy.DestinationTableName = internalResult.Sql;
        for (int i = 0; i < internalResult.PropertyInfoMappings.Count; i++)
        {
            var property = internalResult.PropertyInfoMappings[i].PropertyInfo;
            var columnName = internalResult.PropertyInfoMappings[i].ColumnName;
            MySqlBulkCopyColumnMapping mapping;
            if (property.PropertyType.GetUnderlyingType() == typeof(Guid))
            {
                if (!databaseUnit.GuidToString)
                {
                    mapping = new MySqlBulkCopyColumnMapping(i, "@tmp", $"{columnName} = unhex(@tmp)");
                }
                else
                {
                    mapping = new MySqlBulkCopyColumnMapping(i, columnName, null);
                }
            }
            else
            {
                mapping = new MySqlBulkCopyColumnMapping(i, columnName, null);
            }

            mySqlBulkCopy.ColumnMappings.Add(mapping);
        }
        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
        if (!databaseUnit.GuidToString)
        {
            SbUtil.ReplaceDataTableColumnType<Guid, byte[]>(insertData, guid1 => guid1.ToByteArray());
        }

        return (mySqlBulkCopy, insertData);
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