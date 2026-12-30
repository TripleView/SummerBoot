using SummerBoot.Core;
using SummerBoot.Repository;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Oracle.ManagedDataAccess.Client;

namespace SummerBoot.Oracle;

public class OracleDatabaseSpecificProvider : DefaultDatabaseSpecificProvider, IDatabaseSpecificProvider
{
    public OracleDatabaseSpecificProvider(IUnitOfWork uow) : base(uow)
    {
    }
    public override void FastBatchInsert<T>(List<T> list)
    {
        uow.BeginTransaction();
        try
        {
            OpenDb();
            list.BatchExecution(OracleFastBatchInsert, 100000);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
    }

    public override async Task FastBatchInsertAsync<T>(List<T> list)
    {
        uow.BeginTransaction();
        try
        {
            OpenDb();
            await list.BatchExecutionAsync(async (tempList) =>
            {
                await OracleFastBatchInsertAsync(tempList);
            }, 100000);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
    }

    public override void FastBatchUpdate<T>(List<T> list)
    {
        uow.BeginTransaction();
        try
        {
            OpenDb();
            list.BatchExecution(OracleFastBatchUpdate, 100000);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
    }

    public override async Task FastBatchUpdateAsync<T>(List<T> list)
    {
        uow.BeginTransaction();
        try
        {
            OpenDb();
            await list.BatchExecutionAsync(async (tempList) =>
            {
                await OracleFastBatchUpdateAsync(tempList);
            }, 100000);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
    }

    private void OracleFastBatchUpdate<T>(List<T> list)
    {
        using var cmd = GetUpdateCommand(list);
        var resultCount = cmd.ExecuteNonQuery();
    }

    private OracleCommand GetUpdateCommand<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();

        var allColumns = new List<SummerBoot.Repository.ExpressionParser.Base.ColumnInfo>();
        allColumns.AddRange(setColumns);
        allColumns.AddRange(keyColumns);

        var setClauseList = new List<string>();
        var whereList = new List<string>();
        var j = 1;
        foreach (var column in setColumns)
        {
            setClauseList.Add(BoxColumnName(column.Name) + "=" + parameterPrefix + j);
            j++;
        }
        foreach (var column in keyColumns)
        {
            whereList.Add(BoxColumnName(column.Name) + "=" + parameterPrefix + j);
            j++;
        }

        var sql = $"update {tableName} set {string.Join(",", setClauseList)} where {string.Join(" and ", whereList)}";

        var cmd = (OracleCommand)dbConnection.CreateCommand();
        cmd.CommandText = sql.Trim();
        cmd.ArrayBindCount = list.Count;

        if (dbTransaction != null)
        {
            cmd.Transaction = dbTransaction as OracleTransaction;
        }

        var allCount = list.Count;
        foreach (var column in allColumns)
        {
            var propertyName = column.PropertyName;
            var propertyType = column.Property.PropertyType;

            System.Data.DbType dbType;
            if (databaseUnit.ParameterTypeMaps.TryGetValue(propertyType, out dbType))
            {
            }
            else
            {
                //Determine whether it is an enumeration
                if (propertyType.IsEnum || (propertyType.GetUnderlyingType()?.IsEnum == true))
                {
                    dbType = System.Data.DbType.Byte;
                }
                else
                {
                    throw new NotSupportedException(propertyType.Name);
                }
            }

            var arrayType = propertyType.MakeArrayType(1);
            var array = (Array)Activator.CreateInstance(arrayType, new object[1] { allCount });
            var k = 0;
            foreach (var entity in list)
            {
                array!.SetValue(entity.GetPropertyValue(propertyName), k);
                k++;
            }

            var param = cmd.CreateParameter();
            if (dbType == System.Data.DbType.Time)
            {
                param.OracleDbType = OracleDbType.IntervalDS;
                param.Value = array;
            }
            else if (dbType == System.Data.DbType.DateTime)
            {
                param.OracleDbType = OracleDbType.TimeStamp;
                param.Value = array;
            }
            else
            {
                param.DbType = dbType;
                param.Value = array;
            }

            cmd.Parameters.Add(param);
        }

        return cmd;
    }

    private async Task OracleFastBatchUpdateAsync<T>(List<T> list)
    {
        using var cmd = GetUpdateCommand(list);
        await cmd.ExecuteNonQueryAsync(new CancellationToken());
    }

    private OracleCommand GetCommand<T>(List<T> list)
    {
        var internalResult = GetBatchQueryCondition(list);
        var cmd = (OracleCommand)dbConnection.CreateCommand();
        cmd.CommandText = internalResult.Sql;
        cmd.ArrayBindCount = list.Count;

        if (dbTransaction != null)
        {
            cmd.Transaction = dbTransaction as OracleTransaction;
        }

        foreach (var parameter in internalResult.FastBatchSqlParameters)
        {
            var param = cmd.CreateParameter();
            if (parameter.DbType == System.Data.DbType.Time)
            {
                param.OracleDbType = OracleDbType.IntervalDS;
                param.Value = parameter.Value;
            }
            else if (parameter.DbType == System.Data.DbType.DateTime)
            {
                param.OracleDbType = OracleDbType.TimeStamp;
                param.Value = parameter.Value;
                
            }
            else
            {
                param.DbType = parameter.DbType;
                param.Value = parameter.Value;
            }

            cmd.Parameters.Add(param);
        }

        return cmd;
    }

    private async Task OracleFastBatchInsertAsync<T>(List<T> list)
    {
        using var cmd = GetCommand(list);
        var resultCount = await cmd.ExecuteNonQueryAsync(new CancellationToken());
    }
    private void OracleFastBatchInsert<T>(List<T> list)
    {
        using var cmd = GetCommand(list);
        var resultCount = cmd.ExecuteNonQuery();
    }
    public override FastBatchQueryCondition GetBatchQueryCondition<T>(List<T> insertEntities)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);

        var parameterNameList = new List<string>();
        var columnNameList = new List<string>();
        var propertyNames = new List<string>();
        var propertyTypes = new List<Type>();
        var j = 1;

        foreach (var column in table.Columns)
        {

            if (column.IsKey && column.IsDatabaseGeneratedIdentity)
            {
                continue;
            }

            propertyNames.Add(column.Property.Name);
            var type = column.Property.PropertyType;
            propertyTypes.Add(type);
            var columnName = BoxColumnName(column.Name);
            columnNameList.Add(columnName);
            var parameterName = this.parameterPrefix + j;
            j++;
            parameterNameList.Add(parameterName);
        }

        var allCount = insertEntities.Count;
        var fastBatchSqlParameters = new List<FastBatchSqlParameter>();
        for (int i = 0; i < propertyNames.Count; i++)
        {
            var propertyName = propertyNames[i];
            var propertyType = propertyTypes[i];

            if (databaseUnit.ParameterTypeMaps.TryGetValue(propertyType, out var dbType))
            {

            }
            else
            {
                //Determine whether it is an enumeration;ÅÐ¶ÏÊÇ·ñÎªÃ¶¾Ù 
                if (propertyType.IsEnum || (propertyType.GetUnderlyingType()?.IsEnum == true))
                {
                    dbType = System.Data.DbType.Byte;
                }
                else
                {
                    throw new NotSupportedException(propertyType.Name);
                }
            }
            //if (dbType == DbType.Time|| dbType == DbType.DateTime)
            //{
            //    continue;
            //}
            var arrayType = propertyType.MakeArrayType(1);
            var array = (Array)Activator.CreateInstance(arrayType, new object[1] { allCount });
            var k = 0;
            foreach (var insertEntity in insertEntities)
            {
                var propertyValue = insertEntity.GetPropertyValue(propertyName);
                array!.SetValue(propertyValue, k);
                k++;
            }

            fastBatchSqlParameters.Add(new FastBatchSqlParameter() { Value = array, DbType = dbType });
        }

        var sql =
            $"insert into {tableName} ({string.Join(",", columnNameList)}) values ({string.Join(",", parameterNameList)})";

        var result = new FastBatchQueryCondition()
        {
            Sql = sql.Trim(),
            FastBatchSqlParameters = fastBatchSqlParameters,
        };

        return result;
    }
}