using Npgsql;
using NpgsqlTypes;
using SummerBoot.Core;
using SummerBoot.Repository;
using SummerBoot.Repository.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Threading.Tasks;

namespace SummerBoot.Pgsql;

public class PgsqlDatabaseSpecificProvider : DefaultDatabaseSpecificProvider, IDatabaseSpecificProvider
{
    public PgsqlDatabaseSpecificProvider(IUnitOfWork uow) : base(uow)
    {
    }
    public override void FastBatchInsert<T>(List<T> list)
    {
        throw new System.NotImplementedException();
    }

    public override async Task FastBatchInsertAsync<T>(List<T> list)
    {
        try
        {
            this.OpenDb();
            var (sql, propertyNames, propertyTypes) = GetCommand(list);
            using (var writer = await ((NpgsqlConnection)dbConnection).BeginBinaryImportAsync(sql))
            {
    
                foreach (var p in list)
                {
                    await writer.StartRowAsync();
                    for (var i = 0; i < propertyNames.Count; i++)
                    {
                        var propertyName = propertyNames[i];
                        var propertyType = propertyTypes[i];
                        var value = p.GetPropertyValue(propertyName);
                        if (value is null)
                        {
                            await writer.WriteAsync(value);
                        }
                        else
                        {
                            var underlyingType = propertyType;
                            var isNullable = propertyType.IsNullable();
                            if (isNullable)
                            {
                                underlyingType = propertyType.GetUnderlyingType();
                            }
    
                            //如果是枚举类型，统一转为int
                            if (underlyingType.IsEnum)
                            {
                                var enumUnderlyingType = Enum.GetUnderlyingType(underlyingType);
    
                                value = Convert.ChangeType(value, enumUnderlyingType);
                            }
                            await writer.WriteAsync(value);
                        }
                          
                        
                    }
    
                }
                await writer.CompleteAsync();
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
        var allColumns = setColumns.Concat(keyColumns).ToList();
        var tmpTableName = "_sb_batch_update_tmp";

        uow.BeginTransaction();
        try
        {
            OpenDb();
            var columnList = string.Join(",", allColumns.Select(it => BoxColumnName(it.Name)));
            dbConnection.Execute(databaseUnit, $"create temp table {tmpTableName} (like {tableName})", transaction: dbTransaction);

            var copySql = $"copy {tmpTableName} ({columnList}) from stdin (format binary)";
            using (var writer = ((NpgsqlConnection)dbConnection).BeginBinaryImport(copySql))
            {
                foreach (var entity in list)
                {
                    writer.StartRow();
                    foreach (var column in allColumns)
                    {
                        var value = entity.GetPropertyValue(column.PropertyName);
                        if (value is null)
                        {
                            writer.Write(value);
                        }
                        else
                        {
                            var propertyType = column.Property.PropertyType;
                            var underlyingType = propertyType.IsNullable() ? propertyType.GetUnderlyingType() : propertyType;
                            if (underlyingType.IsEnum)
                            {
                                value = Convert.ChangeType(value, Enum.GetUnderlyingType(underlyingType));
                            }

                            writer.Write(value);
                        }
                    }
                }

                writer.Complete();
            }

            var setClause = string.Join(", ", setColumns.Select(it => BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            var whereClause = string.Join(" and ", keyColumns.Select(it => "dst." + BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            dbConnection.Execute(databaseUnit, $"update {tableName} as dst set {setClause} from {tmpTableName} as src where {whereClause}", transaction: dbTransaction);
            dbConnection.Execute(databaseUnit, $"drop table {tmpTableName}", transaction: dbTransaction);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    public override async Task FastBatchUpdateAsync<T>(List<T> list)
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var tableName = GetSchemaTableName(table.Schema, table.Name);
        var (setColumns, keyColumns) = GetBatchUpdateColumns<T>();
        var allColumns = setColumns.Concat(keyColumns).ToList();
        var tmpTableName = "_sb_batch_update_tmp";

        uow.BeginTransaction();
        try
        {
            OpenDb();
            //pgsql fast path: typed staging table + binary copy, then one set-based UPDATE.
            //(a plain VALUES list cannot infer parameter types like interval/uuid reliably)
            var columnList = string.Join(",", allColumns.Select(it => BoxColumnName(it.Name)));
            await dbConnection.ExecuteAsync(databaseUnit, $"create temp table {tmpTableName} (like {tableName})", transaction: dbTransaction);

            var copySql = $"copy {tmpTableName} ({columnList}) from stdin (format binary)";
            using (var writer = await ((NpgsqlConnection)dbConnection).BeginBinaryImportAsync(copySql))
            {
                foreach (var entity in list)
                {
                    await writer.StartRowAsync();
                    foreach (var column in allColumns)
                    {
                        var value = entity.GetPropertyValue(column.PropertyName);
                        if (value is null)
                        {
                            await writer.WriteAsync(value);
                        }
                        else
                        {
                            var propertyType = column.Property.PropertyType;
                            var underlyingType = propertyType.IsNullable() ? propertyType.GetUnderlyingType() : propertyType;

                            //enum values are written as their underlying type
                            if (underlyingType.IsEnum)
                            {
                                value = Convert.ChangeType(value, Enum.GetUnderlyingType(underlyingType));
                            }

                            await writer.WriteAsync(value);
                        }
                    }
                }

                await writer.CompleteAsync();
            }

            var setClause = string.Join(", ", setColumns.Select(it => BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            var whereClause = string.Join(" and ", keyColumns.Select(it => "dst." + BoxColumnName(it.Name) + " = src." + BoxColumnName(it.Name)));
            await dbConnection.ExecuteAsync(databaseUnit, $"update {tableName} as dst set {setClause} from {tmpTableName} as src where {whereClause}", transaction: dbTransaction);
            await dbConnection.ExecuteAsync(databaseUnit, $"drop table {tmpTableName}", transaction: dbTransaction);
            uow.Commit();
        }
        catch
        {
            uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    private (string, List<string>, List<Type>) GetCommand<T>(List<T> list)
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

        var sql = $"copy {tableName} ({string.Join(",", columnNameList)}) from stdin (format binary)";

        return (sql, propertyNames, propertyTypes);
    }
}