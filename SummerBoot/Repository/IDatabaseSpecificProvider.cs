using SummerBoot.Core;
using SummerBoot.Repository.Core;
using SummerBoot.Repository.ExpressionParser.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Data.Common;
using System.Threading.Tasks;

namespace SummerBoot.Repository;

public interface IDatabaseSpecificProvider
{
    /// <summary>
    /// Fast bulk insert
    /// 快速批量插入
    /// </summary>
    /// <param name="list"></param>
    void FastBatchInsert<T>(List<T> list);

    /// <summary>
    /// Fast bulk insert
    /// 快速批量插入
    /// </summary>
    /// <param name="list"></param>
    Task FastBatchInsertAsync<T>(List<T> list);

    /// <summary>
    /// Fast bulk update by primary key
    /// ???????
    /// </summary>
    /// <param name="list"></param>
    void FastBatchUpdate<T>(List<T> list);

    /// <summary>
    /// Fast bulk update by primary key
    /// </summary>
    /// <param name="list"></param>
    Task FastBatchUpdateAsync<T>(List<T> list);
}

public class DefaultDatabaseSpecificProvider : IDatabaseSpecificProvider
{
    protected IUnitOfWork uow;
    protected IDbConnection dbConnection;
    protected IDbTransaction dbTransaction;
    protected IDbFactory dbFactory;
    protected DatabaseUnit databaseUnit;
    protected string parameterPrefix;

    /// <summary>
    /// Left Qualifiers
    /// 左限定符
    /// </summary>
    protected string LeftQualifiers { get; set; }
    /// <summary>
    /// right Qualifiers
    /// 右限定符
    /// </summary>
    protected string RightQualifiers { get; set; }

    public DefaultDatabaseSpecificProvider(IUnitOfWork uow)
    {
        this.uow = uow;
        this.dbFactory = uow.DbFactory;
        this.databaseUnit = dbFactory.DatabaseUnit;
        switch (databaseUnit.DatabaseType)
        {
            case DatabaseType.Pgsql:
            case DatabaseType.Oracle:
                this.parameterPrefix = ":";
                this.LeftQualifiers = "\"";
                this.RightQualifiers = "\"";
                break;
            case DatabaseType.Mysql:
                this.parameterPrefix = "@";
                this.LeftQualifiers = "`";
                this.RightQualifiers = "`";
                break;
            case DatabaseType.SqlServer:
                this.parameterPrefix = "@";
                this.LeftQualifiers = "[";
                this.RightQualifiers = "]";
                break;
            case DatabaseType.Sqlite:
                this.parameterPrefix = ":"; 
                this.LeftQualifiers = "`";
                this.RightQualifiers = "`";
                break;
        }

        
    }

    protected void OpenDb()
    {
        dbConnection = uow.ActiveNumber == 0 ? dbFactory.GetDbConnection() : dbFactory.GetDbTransaction().Connection;
        dbTransaction = uow.ActiveNumber == 0 ? null : dbFactory.GetDbTransaction();
    }

    protected void CloseDb()
    {
        if (uow.ActiveNumber == 0 && dbConnection != null)
        {
            var tempConnection = dbConnection;
            dbConnection = null;
            tempConnection.Close();
            tempConnection.Dispose();
        }
    }
    protected string BoxColumnName(string columnName)
    {
        if (columnName == "*")
        {
            return columnName;
        }

        if (databaseUnit.ColumnNameMapping != null)
        {
            columnName = databaseUnit.ColumnNameMapping(columnName);
        }

        return CombineQuoteAndName(columnName);
    }

    protected string BoxTableName(string tableName)
    {
        if (databaseUnit.TableNameMapping != null)
        {
            tableName = databaseUnit.TableNameMapping(tableName);
        }
        return CombineQuoteAndName(tableName);
    }

    private string CombineQuoteAndName(string name)
    {
        return LeftQualifiers + name + RightQualifiers;
    }

    protected string GetSchemaTableName(string schema, string tableName)
    {
        tableName = BoxTableName(tableName);
        tableName = schema.HasText() ? schema + "." + tableName : tableName;
        return tableName;
    }
    public virtual void FastBatchInsert<T>(List<T> list)
    {
        throw new System.NotImplementedException();
    }

    public virtual async Task FastBatchInsertAsync<T>(List<T> list)
    {
        throw new System.NotImplementedException();
    }

    /// <summary>
    /// Fast bulk update by primary key; providers without an implementation throw here.
    /// </summary>
    public virtual void FastBatchUpdate<T>(List<T> list)
    {
        throw new NotSupportedException("fast batch update is not supported by database provider: " + GetType().Name);
    }

    /// <summary>
    /// Fast bulk update by primary key; providers without an implementation throw here.
    /// </summary>
    public virtual Task FastBatchUpdateAsync<T>(List<T> list)
    {
        throw new NotSupportedException("fast batch update is not supported by database provider: " + GetType().Name);
    }

    /// <summary>
    /// Column selection for fast bulk update, matching Update&lt;T&gt; semantics:
    /// set columns exclude keys/ignored columns, where columns are the primary keys.
    /// Optimistic-lock versioning is not applied in the fast path.
    /// </summary>
    protected (List<ColumnInfo> SetColumns, List<ColumnInfo> KeyColumns) GetBatchUpdateColumns<T>()
    {
        var table = SbUtil.GetTableInfo(typeof(T));
        var setColumns = table.Columns.Where(it => !it.IsKey && !it.IsIgnoreWhenUpdate && !it.IsIgnore).ToList();
        var keyColumns = table.Columns.Where(it => it.IsKey).ToList();
        if (keyColumns.Count == 0)
        {
            throw new Exception("Please set the primary key");
        }

        return (setColumns, keyColumns);
    }

    /// <summary>
    /// Sync twin of ExecuteChunkedBatchUpdateAsync.
    /// </summary>
    protected void ExecuteChunkedBatchUpdate<T>(List<T> list, List<ColumnInfo> setColumns,
        List<ColumnInfo> keyColumns, Func<int, string> buildSql, int? maxRowsPerBatch = null)
    {
        if (setColumns.Count == 0)
        {
            return;
        }

        var parameterCountPerRow = setColumns.Count + keyColumns.Count;
        var rowsPerBatch = Math.Max(1, 2000 / parameterCountPerRow);
        if (maxRowsPerBatch.HasValue)
        {
            rowsPerBatch = Math.Min(rowsPerBatch, maxRowsPerBatch.Value);
        }

        uow.BeginTransaction();
        try
        {
            OpenDb();
            for (var start = 0; start < list.Count; start += rowsPerBatch)
            {
                var rowCount = Math.Min(rowsPerBatch, list.Count - start);
                var sql = buildSql(rowCount);
                var parameters = new DynamicParameters();
                for (var row = 0; row < rowCount; row++)
                {
                    var entity = list[start + row];
                    var columnIndex = 0;
                    foreach (var column in setColumns.Concat(keyColumns))
                    {
                        //valueType is required so null values still resolve to a parameter type
                        var value = entity.GetPropertyValue(column.PropertyName);
                        if (value != null && value.GetType().IsEnum)
                        {
                            //drivers like npgsql refuse to write enum objects, normalize to the underlying type
                            value = Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()));
                        }
                        parameters.Add("p" + row + "c" + columnIndex, value, valueType: column.Property.PropertyType);
                        columnIndex++;
                    }
                }

                dbConnection.Execute(databaseUnit, sql, parameters, transaction: dbTransaction);
            }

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

    /// <summary>
    /// Shared runner for statement-based fast bulk updates: chunks the entities and executes one
    /// set-based statement per chunk inside a transaction. Parameter names are p{row}c{columnIndex}
    /// with column order (set columns..., key columns...). Pass maxRowsPerBatch=1 for per-row statements.
    /// </summary>
    protected async Task ExecuteChunkedBatchUpdateAsync<T>(List<T> list, List<ColumnInfo> setColumns,
        List<ColumnInfo> keyColumns, Func<int, string> buildSql, int? maxRowsPerBatch = null)
    {
        if (setColumns.Count == 0)
        {
            return;
        }

        var parameterCountPerRow = setColumns.Count + keyColumns.Count;
        var rowsPerBatch = Math.Max(1, 2000 / parameterCountPerRow);
        if (maxRowsPerBatch.HasValue)
        {
            rowsPerBatch = Math.Min(rowsPerBatch, maxRowsPerBatch.Value);
        }

        uow.BeginTransaction();
        try
        {
            OpenDb();
            for (var start = 0; start < list.Count; start += rowsPerBatch)
            {
                var rowCount = Math.Min(rowsPerBatch, list.Count - start);
                var sql = buildSql(rowCount);
                var parameters = new DynamicParameters();
                for (var row = 0; row < rowCount; row++)
                {
                    var entity = list[start + row];
                    var columnIndex = 0;
                    foreach (var column in setColumns.Concat(keyColumns))
                    {
                        //valueType is required so null values still resolve to a parameter type
                        var value = entity.GetPropertyValue(column.PropertyName);
                        if (value != null && value.GetType().IsEnum)
                        {
                            //drivers like npgsql refuse to write enum objects, normalize to the underlying type
                            value = Convert.ChangeType(value, Enum.GetUnderlyingType(value.GetType()));
                        }
                        parameters.Add("p" + row + "c" + columnIndex, value, valueType: column.Property.PropertyType);
                        columnIndex++;
                    }
                }

                await dbConnection.ExecuteAsync(databaseUnit, sql, parameters, transaction: dbTransaction);
            }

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

    public virtual FastBatchQueryCondition GetBatchQueryCondition<T>(List<T> insertEntities)
    {
        throw new System.NotImplementedException();
    }
}