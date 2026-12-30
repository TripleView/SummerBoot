using Dapper;
using SummerBoot.Core;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DbQueryResult = SummerBoot.Repository.ExpressionParser.Parser.DbQueryResult;
using SqlParameter = SummerBoot.Repository.ExpressionParser.Parser.SqlParameter;

namespace SummerBoot.Repository
{
    public class BaseRepository<T> : ExpressionParser.Parser.Repository<T>, IBaseRepository<T> where T : class
    {
        public BaseRepository(IUnitOfWork uow, IDbFactory dbFactory, RepositoryOption repositoryOption)
        {
            this.uow = uow;
            this.dbFactory = dbFactory;
            this.repositoryOption = repositoryOption;

            databaseType = repositoryOption.DatabaseType;

            base.Init(databaseType);
        }

        protected IUnitOfWork uow;
        protected IDbFactory dbFactory;
        protected IDbConnection dbConnection;
        protected IDbTransaction dbTransaction;
        protected DatabaseType databaseType;
        protected int cmdTimeOut = 1200;
        protected RepositoryOption repositoryOption;
        public override int InternalExecute(DbQueryResult param)
        {
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
                var result = dbConnection.Execute(param.Sql, dynamicParameters, dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public override async Task<int> InternalExecuteAsync(DbQueryResult param)
        {
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
                var result = await dbConnection.ExecuteAsync(param.Sql, dynamicParameters, dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public override Page<TResult> InternalQueryPage<TResult>(DbQueryResult param)
        {
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
    
                var count = dbConnection.QueryFirst<int>(param.CountSql, dynamicParameters, dbTransaction);
                var item = dbConnection.Query<TResult>(param.Sql, dynamicParameters, dbTransaction);
            }
            finally
            {
                CloseDb();
            }
            var result = new Page<TResult>()
            {
                Data = item.ToList(),
                TotalPages = count
            };
            return result;
        }

        public override async Task<Page<TResult>> InternalQueryPageAsync<TResult>(DbQueryResult param)
        {

            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
    
                var count = await dbConnection.QueryFirstAsync<int>(param.CountSql, dynamicParameters, dbTransaction);
                var item = await dbConnection.QueryAsync<TResult>(param.Sql, dynamicParameters, dbTransaction);
            }
            finally
            {
                CloseDb();
            }
            var result = new Page<TResult>()
            {
                Data = item.ToList(),
                TotalPages = count
            };
            return result;
        }


        public override List<TResult> InternalQueryList<TResult>(DbQueryResult param)
        {
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
    
                var result = dbConnection.Query<TResult>(param.Sql, dynamicParameters, dbTransaction).ToList();
    
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 查询列表
        /// </summary>
        /// <typeparam name="TResult"></typeparam>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public List<TResult> QueryList<TResult>(string sql, object param = null)
        {
            try
            {
                OpenDb();
    
                var result = dbConnection.Query<TResult>(sql, param, dbTransaction).ToList();
    
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 查询列表
        /// </summary>
        /// <typeparam name="TResult"></typeparam>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public async Task<List<TResult>> QueryListAsync<TResult>(string sql, object param = null)
        {
            try
            {
                OpenDb();
                var result = (await dbConnection.QueryAsync<TResult>(sql, param, dbTransaction)).ToList();
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 查询单个结果
        /// </summary>
        /// <typeparam name="TResult"></typeparam>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public TResult QueryFirstOrDefault<TResult>(string sql, object param = null)
        {
            try
            {
                OpenDb();
    
                var result = dbConnection.QueryFirstOrDefault<TResult>(sql, param, dbTransaction);
    
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 查询单个结果
        /// </summary>
        /// <typeparam name="TResult"></typeparam>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public async Task<TResult> QueryFirstOrDefaultAsync<TResult>(string sql, object param = null)
        {
            try
            {
                OpenDb();
    
                var result = await dbConnection.QueryFirstOrDefaultAsync<TResult>(sql, param, dbTransaction);
    
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 执行语句
        /// </summary>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public int Execute(string sql, object param = null)
        {
            try
            {
                OpenDb();
                var result = dbConnection.Execute(sql, param, dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 执行语句
        /// </summary>
        /// <param name="sql"></param>
        /// <param name="param"></param>
        /// <returns></returns>
        public async Task<int> ExecuteAsync(string sql, object param = null)
        {
            try
            {
                OpenDb();
                var result = await dbConnection.ExecuteAsync(sql, param, dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public override TResult InternalQuery<TResult>(DbQueryResult param)
        {
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(param.SqlParameters);
    
                var result = dbConnection.QueryFirstOrDefault<TResult>(param.Sql, dynamicParameters, dbTransaction);
    
                return result;
            }
            finally
            {
                CloseDb();
            }
            //return result.FirstOrDefault();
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

        #region sync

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

        public T Insert(T t)
        {
            var internalResult = InternalInsert(t);
            if (repositoryOption.AutoAddCreateOn)
            {

                if (t is BaseEntity baseEntity)
                {
                    baseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    baseEntity.Active = 1;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    oracleBaseEntity.Active = 1;
                }
            }

            try
            {
                OpenDb();
    
                if (databaseType == DatabaseType.Oracle)
                {
                    var dynamicParameters = new DynamicParameters(t);
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        dynamicParameters.Add(internalResult.IdName, 0, dbType: DbType.Int32, direction: ParameterDirection.Output);
                    }
    
                    var sql = internalResult.Sql;
                    dbConnection.Execute(sql, dynamicParameters, transaction: dbTransaction);
    
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var id = dynamicParameters.Get<int>(internalResult.IdName);
                        internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                    }
                }
                else if (databaseType == DatabaseType.Sqlite)
                {
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                        var dynamicParameters = new DynamicParameters(t);
                        dynamicParameters.Add("id", null);
                        using var multiResult = dbConnection.QueryMultiple(sql, dynamicParameters, transaction: dbTransaction);
                        var id = multiResult.Read().FirstOrDefault()?.id;
    
                        if (id != null)
                        {
                            internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                        }
                    }
                    else
                    {
                        dbConnection.Execute(internalResult.Sql, t, transaction: dbTransaction);
                    }
                }
                else if (databaseType == DatabaseType.SqlServer || databaseType == DatabaseType.Mysql)
                {
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                        var dynamicParameters = new DynamicParameters(t);
                        //dynamicParameters.Add("id", null);
                        using var multiResult = dbConnection.QueryMultiple(sql, dynamicParameters, transaction: dbTransaction);
                        var id = multiResult.Read().FirstOrDefault()?.id;
    
                        if (id != null)
                        {
                            internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                        }
                    }
                    else
                    {
                        dbConnection.Execute(internalResult.Sql, t, transaction: dbTransaction);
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
            finally
            {
                CloseDb();
            }

            return list;
        }

        public List<T> GetAll()
        {
            var internalResult = InternalGetAll();
            var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
            try
            {
                OpenDb();
                var result = dbConnection.Query<T>(internalResult.Sql, dynamicParameters, transaction: dbTransaction).ToList();
            }
            finally
            {
                CloseDb();
            }

            return result;
        }

        public int Update(T t)
        {
            if (repositoryOption.AutoUpdateLastUpdateOn)
            {

                if (t is BaseEntity baseEntity)
                {
                    baseEntity.LastUpdateOn = repositoryOption.AutoUpdateLastUpdateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.LastUpdateOn = repositoryOption.AutoUpdateLastUpdateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                }
            }

            var internalResult = InternalUpdate(t);

            try
            {
                OpenDb();
                var result = dbConnection.Execute(internalResult.Sql, t, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public int Delete(T t)
        {
            if (t is BaseEntity baseEntity && repositoryOption.IsUseSoftDelete)
            {
                baseEntity.Active = 0;
                return this.Update(t);
            }

            var internalResult = InternalDelete(t);

            try
            {
                OpenDb();
                var result = dbConnection.Execute(internalResult.Sql, t, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public int Delete(Expression<Func<T, bool>> predicate)
        {
            var exp = this.Where(predicate).Expression;
            var internalResult = InternalDelete(exp);
            var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
            try
            {
                OpenDb();
                var result = dbConnection.Execute(internalResult.Sql, dynamicParameters, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }


        public T Get(object id)
        {
            DbQueryResult internalResult = InternalGet(id);
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
    
                var result = dbConnection.QueryFirstOrDefault<T>(internalResult.Sql, dynamicParameters, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        /// <summary>
        /// 快速批量插入
        /// </summary>
        /// <param name="list"></param>
        public void FastBatchInsert(List<T> list)
        {
            foreach (var t in list)
            {
                if (t is BaseEntity baseEntity)
                {
                    baseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    baseEntity.Active = 1;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    oracleBaseEntity.Active = 1;
                }
            }

            var internalResult = InternalFastInsert(list);

            try
            {
                OpenDb();
                if (repositoryOption.IsOracle)
                {
                    var cmd = dbConnection.CreateCommand();
                    cmd.CommandText = internalResult.Sql;
                    cmd.SetPropertyValue("ArrayBindCount", list.Count);
                    if (dbTransaction != null)
                    {
                        cmd.Transaction = dbTransaction;
                    }
    
                    foreach (var parameter in internalResult.SqlParameters)
                    {
                        var param = cmd.CreateParameter();
    
                        if (parameter.DbType == DbType.Time)
                        {
                            var oracleDbType = param!.GetType()!.GetProperty("OracleDbType")!.PropertyType;
                            var dbtype = Enum.Parse(oracleDbType, "114");
                            param.SetPropertyValue("OracleDbType", dbtype);
                            param.Value = parameter.Value;
                        }
                        else if (parameter.DbType == DbType.Time)
                        {
                            var oracleDbType = param!.GetType()!.GetProperty("OracleDbType")!.PropertyType;
                            var dbtype = Enum.Parse(oracleDbType, "123");
                            param.SetPropertyValue("OracleDbType", dbtype);
                            param.Value = parameter.Value;
                        }
                        else
                        {
                            param.DbType = parameter.DbType;
                            param.Value = parameter.Value;
                        }
    
                        cmd.Parameters.Add(param);
                    }
    
                    var resultCount = cmd.ExecuteNonQuery();
                }
                else if (repositoryOption.IsSqlServer)
                {
                    if (SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegate", out var cacheFunc)
                        && SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegate3", out var cacheFunc3)
                        && SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyOptionsType", out var sqlBulkCopyOptionsType))
                    {
    
                        object sqlBulkCopy;
                        if (dbTransaction == null)
                        {
                            sqlBulkCopy = ((Delegate)cacheFunc).DynamicInvoke(this.dbConnection);
                        }
                        else
                        {
                            var dbtype = Enum.Parse((Type)sqlBulkCopyOptionsType, "1");
                            sqlBulkCopy = ((Delegate)cacheFunc3).DynamicInvoke(this.dbConnection, dbtype, dbTransaction);
                        }
    
                        sqlBulkCopy.SetPropertyValue("BatchSize", 1000);
                        sqlBulkCopy.SetPropertyValue("DestinationTableName", internalResult.Sql);
                        var columnMappings = sqlBulkCopy.GetPropertyValue("ColumnMappings");
    
                        if (SbUtil.CacheDictionary.TryGetValue("addColumnMappingMethodInfo", out var cacheAddColumnMappingMethodInfo))
                        {
                            var addMethod = ((MethodInfo)cacheAddColumnMappingMethodInfo);
                            foreach (var mapping in internalResult.PropertyInfoMappings)
                            {
                                addMethod.Invoke(columnMappings, parameters: new object[2] { mapping.PropertyInfo.Name, mapping.ColumnName });
                            }
                        }
    
                        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("sqlBulkCopyWriteMethodDelegate",
                                out var sqlBulkCopyWriteMethodAsyncDelegate))
                        {
                            sqlBulkCopyWriteMethodAsyncDelegate.DynamicInvoke(sqlBulkCopy,
                                insertData);
                        }
    
                    }
                    else if (SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegateErr", out object cacheException))
                    {
                        throw new NotSupportedException("init error", cacheException as Exception);
                    }
                }
                else if (repositoryOption.IsMysql)
                {
    
                    if (SbUtil.CacheDictionary.TryGetValue("mysqlBulkCopyType", out var cacheFunc) &&
                        SbUtil.CacheDictionary.TryGetValue("mySqlBulkCopyColumnMappingType", out var mappingType))
                    {
    
                        object mysqlBulkCopy = ((Type)cacheFunc).CreateInstance(new object[2] { dbConnection, dbTransaction });
    
                        mysqlBulkCopy.SetPropertyValue("DestinationTableName", internalResult.Sql);
                        var columnMappings = mysqlBulkCopy.GetPropertyValue("ColumnMappings");
    
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("addColumnMappingMethodInfoDelegate",
                                out var cacheAddColumnMappingMethodInfo))
                        {
    
                            for (int i = 0; i < internalResult.PropertyInfoMappings.Count; i++)
                            {
                                var property = internalResult.PropertyInfoMappings[i].PropertyInfo;
                                var columnName = internalResult.PropertyInfoMappings[i].ColumnName;
    
                                //continue;
                                if (property.PropertyType.GetUnderlyingType() == typeof(Guid))
                                {
                                    var mappingParam = ((Type)mappingType).CreateInstance(new object[3]
                                        { i, "@tmp", $"{columnName} = unhex(@tmp)" });
                                    cacheAddColumnMappingMethodInfo.DynamicInvoke(columnMappings, mappingParam);
                                }
                                else
                                {
                                    var mappingParam = ((Type)mappingType).CreateInstance(new object[3]
                                        { i, columnName, null });
                                    cacheAddColumnMappingMethodInfo.DynamicInvoke(columnMappings, mappingParam);
                                }
                            }
                        }
    
                        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
                        SbUtil.ReplaceDataTableColumnType<Guid, byte[]>(insertData, guid1 => guid1.ToByteArray());
    
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("mysqlBulkCopyWriteMethodDelegate", out var mysqlBulkCopyWriteMethodDelete))
                        {
                            var result = mysqlBulkCopyWriteMethodDelete.DynamicInvoke(mysqlBulkCopy, insertData);
                        }
    
                    }
                    else if (SbUtil.CacheDictionary.TryGetValue("mysqlBulkCopyDelegateErr", out object cacheException))
                    {
                        throw new NotSupportedException("init error", cacheException as Exception);
                    }
                }
    
            }
            finally
            {
                CloseDb();
            }
        }


        #endregion sync

        #region async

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
            var internalResult = InternalInsert(t);

            if (repositoryOption.AutoAddCreateOn)
            {

                if (t is BaseEntity baseEntity)
                {
                    baseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    baseEntity.Active = 1;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    oracleBaseEntity.Active = 1;
                }
            }

            try
            {
                OpenDb();
    
                if (databaseType == DatabaseType.Oracle)
                {
                    var dynamicParameters = new DynamicParameters(t);
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        dynamicParameters.Add(internalResult.IdName, 0, dbType: DbType.Int32, direction: ParameterDirection.Output);
                    }
    
                    var sql = internalResult.Sql;
                    await dbConnection.ExecuteAsync(sql, dynamicParameters, transaction: dbTransaction);
    
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var id = dynamicParameters.Get<int>(internalResult.IdName);
                        internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                    }
                }
                else if (databaseType == DatabaseType.Sqlite)
                {
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                        var dynamicParameters = new DynamicParameters(t);
                        dynamicParameters.Add("id", null);
                        using var multiResult = await dbConnection.QueryMultipleAsync(sql, dynamicParameters, transaction: dbTransaction);
                        var id = multiResult.Read().FirstOrDefault()?.id;
    
                        if (id != null)
                        {
                            internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                        }
                    }
                    else
                    {
                        await dbConnection.ExecuteAsync(internalResult.Sql, t, transaction: dbTransaction);
                    }
                }
                else if (databaseType == DatabaseType.SqlServer || databaseType == DatabaseType.Mysql)
                {
                    if (internalResult.IdKeyPropertyInfo != null)
                    {
                        var sql = internalResult.Sql + ";" + internalResult.LastInsertIdSql;
                        var dynamicParameters = new DynamicParameters(t);
    
                        using var multiResult = await dbConnection.QueryMultipleAsync(sql, dynamicParameters, transaction: dbTransaction);
                        var id = multiResult.Read().FirstOrDefault()?.id;
    
                        if (id != null)
                        {
                            internalResult.IdKeyPropertyInfo.SetValue(t, Convert.ChangeType(id, internalResult.IdKeyPropertyInfo.PropertyType));
                        }
                    }
                    else
                    {
                        await dbConnection.ExecuteAsync(internalResult.Sql, t, transaction: dbTransaction);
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
            finally
            {
                CloseDb();
            }

            return list;
        }

        public async Task<List<T>> GetAllAsync()
        {
            var internalResult = InternalGetAll();
            var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
            try
            {
                OpenDb();
                var result = (await dbConnection.QueryAsync<T>(internalResult.Sql, dynamicParameters, transaction: dbTransaction)).ToList();
            }
            finally
            {
                CloseDb();
            }

            return result;
        }

        public async Task<int> UpdateAsync(T t)
        {
            if (repositoryOption.AutoUpdateLastUpdateOn)
            {

                if (t is BaseEntity baseEntity)
                {
                    baseEntity.LastUpdateOn = repositoryOption.AutoUpdateLastUpdateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.LastUpdateOn = repositoryOption.AutoUpdateLastUpdateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                }
            }

            var internalResult = InternalUpdate(t);

            try
            {
                OpenDb();
                var result = await dbConnection.ExecuteAsync(internalResult.Sql, t, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public async Task<int> DeleteAsync(Expression<Func<T, bool>> predicate)
        {
            var exp = this.Where(predicate).Expression;
            var internalResult = InternalDelete(exp);
            var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
            try
            {
                OpenDb();
                var result = await dbConnection.ExecuteAsync(internalResult.Sql, dynamicParameters, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public async Task<int> DeleteAsync(T t)
        {
            if (t is BaseEntity baseEntity && repositoryOption.IsUseSoftDelete)
            {
                baseEntity.Active = 0;
                return await this.UpdateAsync(t);
            }

            var internalResult = InternalDelete(t);

            try
            {
                OpenDb();
                var result = await dbConnection.ExecuteAsync(internalResult.Sql, t, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }

        public async Task<T> GetAsync(object id)
        {
            DbQueryResult internalResult = InternalGet(id);
            try
            {
                OpenDb();
                var dynamicParameters = ChangeDynamicParameters(internalResult.SqlParameters);
    
                var result = await dbConnection.QueryFirstOrDefaultAsync<T>(internalResult.Sql, dynamicParameters, transaction: dbTransaction);
                return result;
            }
            finally
            {
                CloseDb();
            }
        }


        #endregion async

        protected DynamicParameters ChangeDynamicParameters(List<SqlParameter> originSqlParameters)
        {
            if (originSqlParameters == null || originSqlParameters.Count == 0)
            {
                return null;
            }

            var result = new DynamicParameters();
            foreach (var parameter in originSqlParameters)
            {
                result.Add(parameter.ParameterName, parameter.Value);
            }

            return result;
        }

        public void FastBatchUpdate(List<T> list)
        {
            throw new NotSupportedException("FastBatchUpdate is not supported by BaseRepository, please use CustomBaseRepository");
        }

        public Task FastBatchUpdateAsync(List<T> list)
        {
            throw new NotSupportedException("FastBatchUpdateAsync is not supported by BaseRepository, please use CustomBaseRepository");
        }

        public async Task FastBatchInsertAsync(List<T> list)
        {
            foreach (var t in list)
            {
                if (t is BaseEntity baseEntity)
                {
                    baseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    baseEntity.Active = 1;
                }
                else if (t is OracleBaseEntity oracleBaseEntity)
                {
                    oracleBaseEntity.CreateOn = repositoryOption.AutoAddCreateOnUseUtc ? DateTime.UtcNow : DateTime.Now;
                    oracleBaseEntity.Active = 1;
                }
            }

            var internalResult = InternalFastInsert(list);

            try
            {
                OpenDb();
                if (repositoryOption.IsOracle)
                {
                    var cmd = dbConnection.CreateCommand();
                    cmd.CommandText = internalResult.Sql;
                    cmd.SetPropertyValue("ArrayBindCount", list.Count);
                    if (dbTransaction != null)
                    {
                        cmd.Transaction = dbTransaction;
                    }
    
                    foreach (var parameter in internalResult.SqlParameters)
                    {
                        var param = cmd.CreateParameter();
    
                        if (parameter.DbType == DbType.Time)
                        {
                            var oracleDbType = param!.GetType()!.GetProperty("OracleDbType")!.PropertyType;
                            var dbtype = Enum.Parse(oracleDbType, "114");
                            param.SetPropertyValue("OracleDbType", dbtype);
                            param.Value = parameter.Value;
                        }
                        else if (parameter.DbType == DbType.Time)
                        {
                            var oracleDbType = param!.GetType()!.GetProperty("OracleDbType")!.PropertyType;
                            var dbtype = Enum.Parse(oracleDbType, "123");
                            param.SetPropertyValue("OracleDbType", dbtype);
                            param.Value = parameter.Value;
                        }
                        else
                        {
                            param.DbType = parameter.DbType;
                            param.Value = parameter.Value;
                        }
    
                        cmd.Parameters.Add(param);
                    }
    
                    var resultCount = cmd.ExecuteNonQuery();
                }
                else if (repositoryOption.IsSqlServer)
                {
                    if (SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegate", out var cacheFunc)
                        && SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegate3", out var cacheFunc3)
                        && SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyOptionsType", out var sqlBulkCopyOptionsType))
                    {
                        object sqlBulkCopy;
                        if (dbTransaction == null)
                        {
                            sqlBulkCopy = ((Delegate)cacheFunc).DynamicInvoke(this.dbConnection);
                        }
                        else
                        {
                            var dbtype = Enum.Parse((Type)sqlBulkCopyOptionsType, "1");
                            sqlBulkCopy = ((Delegate)cacheFunc3).DynamicInvoke(this.dbConnection, dbtype, dbTransaction);
                        }
    
                        sqlBulkCopy.SetPropertyValue("BatchSize", 1000);
                        sqlBulkCopy.SetPropertyValue("DestinationTableName", internalResult.Sql);
                        var columnMappings = sqlBulkCopy.GetPropertyValue("ColumnMappings");
    
                        if (SbUtil.CacheDictionary.TryGetValue("addColumnMappingMethodInfo", out var cacheAddColumnMappingMethodInfo))
                        {
                            var addMethod = ((MethodInfo)cacheAddColumnMappingMethodInfo);
                            foreach (var mapping in internalResult.PropertyInfoMappings)
                            {
                                addMethod.Invoke(columnMappings, parameters: new object[2] { mapping.PropertyInfo.Name, mapping.ColumnName });
                            }
                        }
    
                        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
    
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("sqlBulkCopyWriteMethodAsyncDelegate",
                                out var sqlBulkCopyWriteMethodAsyncDelegate))
                        {
                            await (Task)sqlBulkCopyWriteMethodAsyncDelegate.DynamicInvoke(sqlBulkCopy,
                                insertData);
                        }
                    }
                    else if (SbUtil.CacheDictionary.TryGetValue("sqlBulkCopyDelegateErr", out object cacheException))
                    {
                        throw new NotSupportedException("init error", cacheException as Exception);
                    }
                }
                else if (repositoryOption.IsMysql)
                {
    
                    if (SbUtil.CacheDictionary.TryGetValue("mysqlBulkCopyType", out var cacheFunc) &&
                        SbUtil.CacheDictionary.TryGetValue("mySqlBulkCopyColumnMappingType", out var mappingType))
                    {
    
                        object mysqlBulkCopy = ((Type)cacheFunc).CreateInstance(new object[2] { dbConnection, dbTransaction });
    
                        mysqlBulkCopy.SetPropertyValue("DestinationTableName", internalResult.Sql);
                        var columnMappings = mysqlBulkCopy.GetPropertyValue("ColumnMappings");
                        var sw = new Stopwatch();
    
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("addColumnMappingMethodInfoDelegate",
                                out var cacheAddColumnMappingMethodInfo))
                        {
    
                            for (int i = 0; i < internalResult.PropertyInfoMappings.Count; i++)
                            {
                                var property = internalResult.PropertyInfoMappings[i].PropertyInfo;
                                var columnName = internalResult.PropertyInfoMappings[i].ColumnName;
    
                                //continue;
                                if (property.PropertyType.GetUnderlyingType() == typeof(Guid))
                                {
                                    var mappingParam = ((Type)mappingType).CreateInstance(new object[3]
                                        { i, "@tmp", $"{columnName} = unhex(@tmp)" });
                                    cacheAddColumnMappingMethodInfo.DynamicInvoke(columnMappings, mappingParam);
                                }
                                else
                                {
                                    var mappingParam = ((Type)mappingType).CreateInstance(new object[3]
                                        { i, columnName, null });
                                    cacheAddColumnMappingMethodInfo.DynamicInvoke(columnMappings, mappingParam);
                                }
                            }
                        }
    
                        var insertData = list.ToDataTable(internalResult.PropertyInfoMappings.Select(it => it.PropertyInfo).ToList());
                        SbUtil.ReplaceDataTableColumnType<Guid, byte[]>(insertData, guid1 => guid1.ToByteArray());
    
                        if (SbUtil.CacheDelegateDictionary.TryGetValue("mysqlBulkCopyWriteMethodAsyncDelegate", out var mysqlBulkCopyWriteMethodAsyncDelegate))
                        {
                            var result =
                                await (dynamic)mysqlBulkCopyWriteMethodAsyncDelegate.DynamicInvoke(mysqlBulkCopy,
                                    insertData, new CancellationToken());
                        }
                    }
                    else if (SbUtil.CacheDictionary.TryGetValue("mysqlBulkCopyDelegateErr", out object cacheException))
                    {
                        throw new NotSupportedException("init error", cacheException as Exception);
                    }
                }
    
            }
            finally
            {
                CloseDb();
            }
        }
    }


    
}