using SummerBoot.Core;
using SummerBoot.Repository.Core;
using SummerBoot.Repository.ExpressionParser;
using SummerBoot.Repository.ExpressionParser.Parser;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using DbType = SqlParser.Net.DbType;

namespace SummerBoot.Repository;

public class CustomBaseRepository<T> : LambdaRepository<T>, IBaseRepository<T>
{
    public CustomBaseRepository(IUnitOfWork uow, IDatabaseSpecificProvider databaseSpecificProvider) : base(null, null)
    {
        this.uow = uow;
        this.dbFactory = uow.DbFactory;
        this.databaseUnit = dbFactory.DatabaseUnit;
        this.databaseType = databaseUnit.DatabaseType;
        this.entityClassHandler = uow.EntityClassHandler;
        this.databaseSpecificProvider = databaseSpecificProvider;
        Init(databaseUnit);
    }

    protected IUnitOfWork uow;
    protected IDbFactory dbFactory;
    protected IDbConnection dbConnection;
    protected IDbTransaction dbTransaction;
    protected DatabaseType databaseType;
    protected int cmdTimeOut = 1200;
    protected DatabaseUnit databaseUnit;
    protected IEntityClassHandler entityClassHandler;
    protected IDatabaseSpecificProvider databaseSpecificProvider;
    private DbType dbType;
    protected bool IsOracle => this.dbType == DbType.Oracle;
    protected bool IsSqlServer => this.dbType == DbType.SqlServer;
    protected bool IsPgsql => this.dbType == DbType.Pgsql;

    protected bool IsMySql => this.dbType == DbType.MySql;
    protected bool IsSqlite => this.dbType == DbType.Sqlite;
    protected void Init(DatabaseUnit databaseUnit)
    {
        Provider = new RepositoryProvider(databaseUnit, this);
        //最后一个表达式将是第一个IQueryable对象的引用。 
        Expression = Expression.Constant(this);
        var databaseType = databaseUnit.DatabaseType;
        this.databaseUnit = databaseUnit;
        switch (databaseType)
        {
            case DatabaseType.SqlServer:
                dbType = DbType.SqlServer;
                break;
            case DatabaseType.Mysql:
                dbType = DbType.MySql;
                break;
            case DatabaseType.Oracle:
                dbType = DbType.Oracle;
                break;
            case DatabaseType.Sqlite:
                dbType = DbType.Sqlite;
                break;
            case DatabaseType.Pgsql:
                dbType = DbType.Pgsql;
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
        //OpenDb???dbConnection???null,finally???????
        if (uow.ActiveNumber == 0 && dbConnection != null)
        {
            var tempConnection = dbConnection;
            dbConnection = null;
            tempConnection.Close();
            tempConnection.Dispose();
        }
    }


    protected DbQueryResult InternalGet(object id)
    {
        var result = new NewDbExpressionVisitor(databaseUnit).Get<T>(id);
        return result;
    }
    #region sync
    private void LogSql(DbQueryResult internalResult)
    {
        databaseUnit.OnLogSqlInfo(new SqlLogContext() { Sql = internalResult.Sql, CountSql = internalResult.CountSql, Parameters = internalResult.DynamicParameters });
    }
    public T Get(object id)
    {
        DbQueryResult internalResult = InternalGet(id);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = dbConnection.QueryFirstOrDefault<T>(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public List<T> GetAll()
    {
        var internalResult = InternalGetAll();
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = dbConnection.Query<T>(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction).ToList();
            return result;
        }
        finally
        {
            CloseDb();
        }
    }
    /// <summary>
    /// 判断是否有并发列
    /// </summary>
    private bool HasConcurrencyCheckColumn()
    {
        //instance method now: fluent registrations live on the database unit
        return databaseUnit.GetConcurrencyProperty(typeof(T)) != null;
    }

    protected DbQueryResult InternalUpdate(T updateEntity)
    {
        var result = new NewDbExpressionVisitor(databaseUnit).Update(updateEntity);
        return result;
    }
    public int Update(T t)
    {
        if (t is IBaseEntity baseEntity)
        {
            entityClassHandler.ProcessingEntity(baseEntity, true);
        }
        databaseUnit.OnBeforeUpdate(t);
        var internalResult = InternalUpdate(t);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = dbConnection.Execute(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction);
            if (result == 0 && HasConcurrencyCheckColumn())
            {
                throw new ConcurrencyException("optimistic concurrency check failed: the row was modified or deleted by another transaction");
            }

            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public void Update(List<T> list)
    {
        this.uow.BeginTransaction();
        try
        {
            OpenDb();
            foreach (var item in list)
            {
                Update(item);
            }
            this.uow.Commit();
        }
        catch
        {
            this.uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    public int Delete(T t)
    {
        var internalResult = InternalDelete(t);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = dbConnection.Execute(databaseUnit, internalResult.Sql, t, transaction: dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public void Delete(List<T> list)
    {
        this.uow.BeginTransaction();
        try
        {
            OpenDb();
            foreach (var item in list)
            {
                Delete(item);
            }
            this.uow.Commit();
        }
        catch
        {
            this.uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    public int Delete(Expression<Func<T, bool>> predicate)
    {
        var methodInfo = RepositoryMethodsCache.DeleteWithPredicate.MakeGenericMethod(typeof(T));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(predicate)
        );

        var result = Provider.Execute(callExpr);
        return result;
    }

    protected DbQueryResult InternalInsert(T insertEntity)
    {
        var result = new NewDbExpressionVisitor(databaseUnit).Insert(insertEntity);
        return result;
    }

    public T Insert(T t)
    {
        if (t is IBaseEntity baseEntity)
        {
            entityClassHandler.ProcessingEntity(baseEntity);
        }
        databaseUnit.OnBeforeInsert(t);
        var internalResult = InternalInsert(t);
        LogSql(internalResult);
        try
        {
            OpenDb();

            if (databaseType == DatabaseType.Oracle)
            {
                var dynamicParameters = internalResult.DynamicParameters;
                if (internalResult.IdKeyPropertyInfo != null && !databaseUnit.IsDataMigrateMode)
                {
                    dynamicParameters.Add(internalResult.IdName, 0, dbType: System.Data.DbType.Int32, direction: ParameterDirection.Output);
                }

                var sql = internalResult.Sql;

                dbConnection.Execute(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);

                if (internalResult.IdKeyPropertyInfo != null)
                {
                    var id = dynamicParameters.Get<int>(internalResult.IdName);
                    internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                }
            }
            else if (databaseType == DatabaseType.Pgsql)
            {
                var dynamicParameters = internalResult.DynamicParameters;
                foreach (var dynamicParametersGetParamInfo in dynamicParameters.GetParamInfos)
                {
                    if (dynamicParametersGetParamInfo.Value != null && dynamicParametersGetParamInfo.Value.ValueType != null && (dynamicParametersGetParamInfo.Value.ValueType.IsEnum || (dynamicParametersGetParamInfo.Value.ValueType.IsNullable() && Nullable.GetUnderlyingType(dynamicParametersGetParamInfo.Value.ValueType).IsEnum)))
                    {
                        var enumType = dynamicParametersGetParamInfo.Value.ValueType.IsEnum ? dynamicParametersGetParamInfo.Value.ValueType : Nullable.GetUnderlyingType(dynamicParametersGetParamInfo.Value.ValueType);
                        var enumUnderlyingType = Enum.GetUnderlyingType(enumType);
                        if (dynamicParametersGetParamInfo.Value.Value != null)
                        {
                            if (enumUnderlyingType == typeof(int))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(int);
                            }
                            else if (enumUnderlyingType == typeof(uint))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToUInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(uint);
                            }
                            else if (enumUnderlyingType == typeof(long))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt64(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(long);
                            }
                            else if (enumUnderlyingType == typeof(ulong))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToUInt64(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(ulong);
                            }
                            else
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(int);
                            }

                        }
                    }
                }
                var sql = internalResult.Sql;
                var id = dbConnection.QueryFirstOrDefault<int>(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
                if (internalResult.IdKeyPropertyInfo != null)
                {
                    internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                }
            }
            else if (databaseType == DatabaseType.SqlServer || databaseType == DatabaseType.Mysql || databaseType == DatabaseType.Sqlite)
            {
                if (internalResult.IdKeyPropertyInfo != null)
                {
                    var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                    var dynamicParameters = new DynamicParameters(t);

                    using var multiResult = dbConnection.QueryMultiple(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
                    var id = multiResult.Read<int>().FirstOrDefault();

                    if (id != null)
                    {
                        internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                    }
                }
                else
                {
                    dbConnection.Execute(databaseUnit, internalResult.Sql, t, transaction: dbTransaction);
                }
            }

            return t;
        }
        finally
        {
            CloseDb();
        }
    }

    public List<T> Insert(List<T> list)
    {
        try
        {
            this.uow.BeginTransaction();
            try
            {
                OpenDb();
                foreach (var item in list)
                {
                    Insert(item);
                }
                this.uow.Commit();
            }
            catch
            {
                this.uow.RollBack();
                throw;
            }
            return list;
        }
        finally
        {
            CloseDb();
        }
    }

    public void FastBatchInsert(List<T> list)
    {
        if (list.Count == 0)
        {
            return;
        }
        foreach (var t in list)
        {
            if (t is IBaseEntity baseEntity)
            {
                entityClassHandler.ProcessingEntity(baseEntity);
            }
            databaseUnit.OnBeforeInsert(t);
        }

        //LogSql(internalResult);
        try
        {
            OpenDb();
            databaseSpecificProvider.FastBatchInsert(list);
        }
        finally
        {
            CloseDb();
        }
    }

    #endregion sync

    #region async

    public async Task<T> GetAsync(object id)
    {
        DbQueryResult internalResult = InternalGet(id);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = await dbConnection.QueryFirstOrDefaultAsync<T>(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }
    protected DbQueryResult InternalGetAll()
    {
        var result = new NewDbExpressionVisitor(databaseUnit).GetAll<T>();
        return result;
    }
    public async Task<List<T>> GetAllAsync()
    {
        var internalResult = InternalGetAll();
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = (await dbConnection.QueryAsync<T>(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction)).ToList();
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<int> UpdateAsync(T t)
    {
        if (t is IBaseEntity baseEntity)
        {
            await entityClassHandler.ProcessingEntityAsync(baseEntity, true);
        }
        databaseUnit.OnBeforeUpdate(t);
        var internalResult = InternalUpdate(t);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = await dbConnection.ExecuteAsync(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction);
            if (result == 0 && HasConcurrencyCheckColumn())
            {
                throw new ConcurrencyException("optimistic concurrency check failed: the row was modified or deleted by another transaction");
            }

            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task UpdateAsync(List<T> list)
    {
        this.uow.BeginTransaction();
        try
        {
            OpenDb();
            foreach (var item in list)
            {
                await UpdateAsync(item);
            }
            this.uow.Commit();
        }
        catch
        {
            this.uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    protected DbQueryResult InternalDelete(T deleteEntity)
    {
        var result = new NewDbExpressionVisitor(databaseUnit).Delete(deleteEntity);
        return result;
    }

    public async Task<int> DeleteAsync(T t)
    {
        var internalResult = InternalDelete(t);
        LogSql(internalResult);
        try
        {
            OpenDb();
            var result = await dbConnection.ExecuteAsync(databaseUnit, internalResult.Sql, internalResult.DynamicParameters, transaction: dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<int> DeleteAsync(Expression<Func<T, bool>> predicate)
    {
        var methodInfo = RepositoryMethodsCache.DeleteWithPredicate.MakeGenericMethod(typeof(T));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(predicate)
        );

        var result = await Provider.ExecuteAsync(callExpr);
        return result;
    }

    public async Task DeleteAsync(List<T> list)
    {
        this.uow.BeginTransaction();
        try
        {
            OpenDb();
            foreach (var item in list)
            {
                await DeleteAsync(item);
            }
            this.uow.Commit();
        }
        catch
        {
            this.uow.RollBack();
            throw;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<T> InsertAsync(T t)
    {
        if (t is IBaseEntity baseEntity)
        {
            await entityClassHandler.ProcessingEntityAsync(baseEntity);
        }
        databaseUnit.OnBeforeInsert(t);
        var internalResult = InternalInsert(t);
        LogSql(internalResult);
        try
        {
            OpenDb();

            if (databaseType == DatabaseType.Oracle)
            {
                var dynamicParameters = internalResult.DynamicParameters;
                if (internalResult.IdKeyPropertyInfo != null && !databaseUnit.IsDataMigrateMode)
                {
                    dynamicParameters.Add(internalResult.IdName, 0, dbType: System.Data.DbType.Int32, direction: ParameterDirection.Output);
                }

                var sql = internalResult.Sql;

                await dbConnection.ExecuteAsync(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);

                if (internalResult.IdKeyPropertyInfo != null)
                {
                    var id = dynamicParameters.Get<int>(internalResult.IdName);
                    internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                }
            }
            else if (databaseType == DatabaseType.Pgsql)
            {
                var dynamicParameters = internalResult.DynamicParameters;
                foreach (var dynamicParametersGetParamInfo in dynamicParameters.GetParamInfos)
                {
                    if (dynamicParametersGetParamInfo.Value != null && dynamicParametersGetParamInfo.Value.ValueType != null && (dynamicParametersGetParamInfo.Value.ValueType.IsEnum || (dynamicParametersGetParamInfo.Value.ValueType.IsNullable() && Nullable.GetUnderlyingType(dynamicParametersGetParamInfo.Value.ValueType).IsEnum)))
                    {
                        var enumType = dynamicParametersGetParamInfo.Value.ValueType.IsEnum ? dynamicParametersGetParamInfo.Value.ValueType : Nullable.GetUnderlyingType(dynamicParametersGetParamInfo.Value.ValueType);
                        var enumUnderlyingType = Enum.GetUnderlyingType(enumType);
                        if (dynamicParametersGetParamInfo.Value.Value != null)
                        {
                            if (enumUnderlyingType == typeof(int))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(int);
                            }
                            else if (enumUnderlyingType == typeof(uint))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToUInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(uint);
                            }
                            else if (enumUnderlyingType == typeof(long))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt64(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(long);
                            }
                            else if (enumUnderlyingType == typeof(ulong))
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToUInt64(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(ulong);
                            }
                            else
                            {
                                dynamicParametersGetParamInfo.Value.Value =
                                    Convert.ToInt32(dynamicParametersGetParamInfo.Value.Value);
                                dynamicParametersGetParamInfo.Value.ValueType = typeof(int);
                            }

                        }
                    }
                }
                var sql = internalResult.Sql;
                var id = await dbConnection.QueryFirstOrDefaultAsync<int>(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
                if (internalResult.IdKeyPropertyInfo != null)
                {
                    internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                }
            }
            else if (databaseType == DatabaseType.SqlServer || databaseType == DatabaseType.Mysql || databaseType == DatabaseType.Sqlite)
            {
                if (internalResult.IdKeyPropertyInfo != null)
                {
                    var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                    var dynamicParameters = new DynamicParameters(t);

                    using var multiResult = await dbConnection.QueryMultipleAsync(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
                    var id = multiResult.Read<int>().FirstOrDefault();

                    if (id != null)
                    {
                        internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                    }
                }
                else
                {
                    await dbConnection.ExecuteAsync(databaseUnit, internalResult.Sql, t, transaction: dbTransaction);
                }
            }

            return t;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<List<T>> InsertAsync(List<T> list)
    {
        try
        {
            this.uow.BeginTransaction();
            try
            {
                OpenDb();
                foreach (var item in list)
                {
                    await InsertAsync(item);
                }
                this.uow.Commit();
            }
            catch
            {
                this.uow.RollBack();
                throw;
            }
            return list;
        }
        finally
        {
            CloseDb();
        }
    }

    public void FastBatchUpdate(List<T> list)
    {
        if (list.Count == 0)
        {
            return;
        }
        foreach (var t in list)
        {
            if (t is IBaseEntity baseEntity)
            {
                entityClassHandler.ProcessingEntity(baseEntity, true);
            }
            databaseUnit.OnBeforeUpdate(t);
        }

        try
        {
            OpenDb();
            databaseSpecificProvider.FastBatchUpdate(list);
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task FastBatchUpdateAsync(List<T> list)
    {
        if (list.Count == 0)
        {
            return;
        }
        foreach (var t in list)
        {
            if (t is IBaseEntity baseEntity)
            {
                await entityClassHandler.ProcessingEntityAsync(baseEntity, true);
            }
            databaseUnit.OnBeforeUpdate(t);
        }

        try
        {
            OpenDb();
            await databaseSpecificProvider.FastBatchUpdateAsync(list);
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task FastBatchInsertAsync(List<T> list)
    {
        if (list.Count == 0)
        {
            return;
        }
        foreach (var t in list)
        {
            if (t is IBaseEntity baseEntity)
            {
                await entityClassHandler.ProcessingEntityAsync(baseEntity);
            }
            databaseUnit.OnBeforeInsert(t);
        }

        //LogSql(internalResult);
        try
        {
            if (IsSqlite)
            {
                uow.BeginTransaction();
                try
                {
                    await InsertAsync(list);
                    uow.Commit();
                }
                catch
                {
                    uow.RollBack();
                    throw;
                }
            }
            else
            {
                OpenDb();
                await databaseSpecificProvider.FastBatchInsertAsync(list);
            }

        }
        finally
        {
            CloseDb();
        }
    }

    #endregion async

    #region sync

    public List<TResult> QueryList<TResult>(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = dbConnection.Query<TResult>(databaseUnit, sql, param, dbTransaction).ToList();
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public TResult QueryFirstOrDefault<TResult>(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = dbConnection.QueryFirstOrDefault<TResult>(databaseUnit, sql, param, dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public int Execute(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = dbConnection.Execute(databaseUnit, sql, param, dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public Page<TResult> QueryPage<TResult>(string sql, Pageable pageParameter, object param = null)
    {
        try
        {
            OpenDb();
            var count = dbConnection.QueryFirstOrDefault<int>(databaseUnit, $"SELECT COUNT(*) FROM ({sql}) sb_page_count", param, dbTransaction);
            var item = dbConnection.Query<TResult>(databaseUnit, sql, param, dbTransaction).ToList();
            return BuildPage(item, count, pageParameter);
        }
        finally
        {
            CloseDb();
        }
    }
    public Page<TResult> QueryPageWithFullSql<TResult>(string pageSql, string countSql, object param = null)
    {
        try
        {
            OpenDb();
            var count = dbConnection.QueryFirstOrDefault<int>(databaseUnit, countSql, param, dbTransaction);
            var item = dbConnection.Query<TResult>(databaseUnit, pageSql, param, dbTransaction).ToList();
            var result = new Page<TResult>()
            {
                Data = item,
                TotalCount = count,
                TotalPages = count
            };
            return result;
        }
        finally
        {
            CloseDb();
        }
    }
    private static Page<TResult> BuildPage<TResult>(List<TResult> item, int count, Pageable pageParameter)
    {
        var pageSize = pageParameter?.PageSize ?? item.Count;
        var pageNumber = pageParameter?.PageNumber ?? 1;
        var data = item;
        if (pageParameter != null && pageSize > 0)
        {
            data = item.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        }
        return new Page<TResult>()
        {
            Data = data,
            TotalCount = count,
            PageSize = pageSize,
            PageNumber = pageNumber,
            TotalPages = pageSize > 0 ? (int)Math.Ceiling(count * 1.0 / pageSize) : 1
        };
    }
    #endregion

    #region async

    public async Task<List<TResult>> QueryListAsync<TResult>(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = (await dbConnection.QueryAsync<TResult>(databaseUnit, sql, param, dbTransaction)).ToList();
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<TResult> QueryFirstOrDefaultAsync<TResult>(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = await dbConnection.QueryFirstOrDefaultAsync<TResult>(databaseUnit, sql, param, dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<int> ExecuteAsync(string sql, object param = null)
    {
        try
        {
            OpenDb();
            var result = await dbConnection.ExecuteAsync(databaseUnit, sql, param, dbTransaction);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }

    public async Task<Page<TResult>> QueryPageAsync<TResult>(string sql, Pageable pageParameter, object param = null)
    {
        try
        {
            OpenDb();
            var count = await dbConnection.QueryFirstOrDefaultAsync<int>(databaseUnit, $"SELECT COUNT(*) FROM ({sql}) sb_page_count", param, dbTransaction);
            var item = (await dbConnection.QueryAsync<TResult>(databaseUnit, sql, param, dbTransaction)).ToList();
            var result = BuildPage(item, count, pageParameter);
            return result;
        }
        finally
        {
            CloseDb();
        }
    }
    public async Task<Page<TResult>> QueryPageWithFullSqlAsync<TResult>(string pageSql, string countSql, object param = null)
    {
        try
        {
            OpenDb();
            var count = await dbConnection.QueryFirstOrDefaultAsync<int>(databaseUnit, countSql, param, dbTransaction);
            var item = (await dbConnection.QueryAsync<TResult>(databaseUnit, pageSql, param, dbTransaction)).ToList();
            var result = new Page<TResult>()
            {
                Data = item,
                TotalCount = count,
                TotalPages = count
            };
            return result;
        }
        finally
        {
            CloseDb();
        }
    }
    #endregion
}