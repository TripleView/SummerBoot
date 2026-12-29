# SummerBoot Bug 修复记录

本文记录开发过程中发现并修复的 bug，每个条目包含：**问题位置**、**触发原因**（什么场景下产生什么错误行为）、**原写法**、**修复写法**。

---

## 目录

- [一、连接与事务泄漏](#一连接与事务泄漏)
  - [1. 批量插入每次调用泄漏一条连接](#1-批量插入每次调用泄漏一条连接)
  - [2. SQL 执行异常时连接不回收（OpenDb/CloseDb 无 try/finally）](#2-sql-执行异常时连接不回收opendbclosedb-无-tryfinally)
  - [3. 事务提交失败静默丢数据](#3-事务提交失败静默丢数据)
  - [4. CloseDb 空引用掩盖真实数据库错误](#4-closedb-空引用掩盖真实数据库错误)
  - [5. 异步查询泄漏 IDbCommand（懒迭代器所有权）](#5-异步查询泄漏-idbcommand懒迭代器所有权)
  - [6. SetUpDbCommand / QueryMultiple 错误路径泄漏](#6-setupdbcommand--querymultiple-错误路径泄漏)
  - [7. 连接工厂打开失败泄漏连接对象](#7-连接工厂打开失败泄漏连接对象)
  - [8. 裸连接成功也不关闭（DbGenerator 与方言文件）](#8-裸连接成功也不关闭dbgenerator-与方言文件)
  - [9. GridReader 多结果集未释放](#9-gridreader-多结果集未释放)
  - [10. 批量命令对象（OracleCommand / SqlBulkCopy）未释放](#10-批量命令对象oraclecommand--sqlbulkcopy未释放)
- [二、进程崩溃](#二进程崩溃)
  - [11. Nacos 终结器空引用炸进程（测试随机截断的根因）](#11-nacos-终结器空引用炸进程测试随机截断的根因)
  - [12. async void 定时回调未捕获异常](#12-async-void-定时回调未捕获异常)
  - [13. Nacos 心跳一次失败永久停止](#13-nacos-心跳一次失败永久停止)
- [三、并发竞态](#三并发竞态)
  - [14. 静态缓存 DataReaderIndex 并发读错列](#14-静态缓存-datareaderindex-并发读错列)
- [四、数据正确性](#四数据正确性)
  - [15. TotalPages 把行数当页数](#15-totalpages-把行数当页数)
  - [16. First() 不抛异常且 FirstOrDefault 反向委托 First](#16-first-不抛异常且-firstordefault-反向委托-first)
  - [17. Having 条件被拼进 WHERE](#17-having-条件被拼进-where)
  - [18. 多表分页外层改写丢失聚合列别名](#18-多表分页外层改写丢失聚合列别名)
  - [19. ROW_NUMBER 排序列取自任意表](#19-row_number-排序列取自任意表)
  - [20. SetTypeHandler 注册到查不到的键](#20-settypehandler-注册到查不到的键)
  - [21. CompareTwoParameterType 泛型参数比较](#21-comparetwoparametertype-泛型参数比较)
- [五、功能缺陷](#五功能缺陷)
  - [22. 分组聚合表达式翻译崩溃](#22-分组聚合表达式翻译崩溃)
  - [23. 分组 Key 成员无法解析](#23-分组-key-成员无法解析)
  - [24. Join 版 Having 泛型元数错误](#24-join-版-having-泛型元数错误)
  - [25. ThenByDescending 误用 ThenBy 缓存](#25-thenbydescending-误用-thenby-缓存)
  - [26. 同步分页 API 半成品](#26-同步分页-api-半成品)
  - [27. 参数为 null 时 NRE](#27-参数为-null-时-nre)
  - [28. 私有 setter 属性反序列化崩溃](#28-私有-setter-属性反序列化崩溃)
- [六、配置问题](#六配置问题)
  - [29. MySQL 连接池 Min Pool Size 打爆 max_connections](#29-mysql-连接池-min-pool-size-打爆-max_connections)

---

## 一、连接与事务泄漏

### 1. 批量插入每次调用泄漏一条连接

**位置**：`SummerBoot/Repository/CustomBaseRepository.cs` — `Insert(List<T>)`、`InsertAsync(List<T>)`、`FastBatchInsertAsync` 的 Sqlite 分支

**触发原因**：`OpenDb()` 在 `uow.ActiveNumber == 0` 时会**新建并打开**连接 A；紧接着 `BeginTransaction()` 创建事务共享连接 B；循环内每个 `Insert(item)` 的 `OpenDb()` 把字段 `dbConnection` **覆盖**为 B。外层 `finally { CloseDb(); }` 关闭的是 B，**连接 A 无人持有、永不关闭**。批量插入接口每调用一次泄漏一条连接，高并发下连接池耗尽。对比同文件 `Update(List)`/`Delete(List)` 是先 Begin 再 OpenDb，无此问题——只有 Insert 系列顺序写反。

**原写法**：
```csharp
try
{
    OpenDb();                      // ActiveNumber==0 → 新建连接 A，存入字段
    this.uow.BeginTransaction();   // 创建事务共享连接 B
    try
    {
        foreach (var item in list)
        {
            Insert(item);          // 内部 OpenDb() → 字段被覆盖为 B
        }
        this.uow.Commit();
    }
    catch { this.uow.RollBack(); throw; }
    return list;
}
finally
{
    CloseDb();                     // 关闭的是 B，A 泄漏
}
```

**修复写法**：事务先开启，`OpenDb()` 取到的就是事务共享连接，不再产生游离连接：
```csharp
try
{
    this.uow.BeginTransaction();   // 先开事务
    try
    {
        OpenDb();                  // ActiveNumber>0 → 直接用事务连接 B
        foreach (var item in list)
        {
            Insert(item);
        }
        this.uow.Commit();
    }
    catch { this.uow.RollBack(); throw; }
    return list;
}
finally
{
    CloseDb();
}
```

---

### 2. SQL 执行异常时连接不回收（OpenDb/CloseDb 无 try/finally）

**位置**：`CustomBaseRepository.cs` 等约 100 处（`OpenDb(); ... 执行SQL ... CloseDb();` 模式）

**触发原因**：`OpenDb()` 与 `CloseDb()` 之间任何 SQL 抛异常（死锁、约束冲突、超时），`CloseDb()` 都不会执行，连接直接泄漏回不了连接池，只能等 GC 终结器。这是"执行 SQL 报错导致连接池泄露"最普遍的形态。

**原写法**：
```csharp
OpenDb();
var result = dbConnection.QueryFirstOrDefault<T>(databaseUnit, sql, param, transaction: dbTransaction);
CloseDb();
return result;
```

**修复写法**：
```csharp
try
{
    OpenDb();
    var result = dbConnection.QueryFirstOrDefault<T>(databaseUnit, sql, param, transaction: dbTransaction);
    return result;
}
finally
{
    CloseDb();
}
```

---

### 3. 事务提交失败静默丢数据

**位置**：`SummerBoot/Core/UnitOfWork.cs` — `Commit()`

**触发原因**：`Commit()` 内部 `DbFactory.GetDbTransaction().Commit()` 抛异常（死锁、连接断开等）时，catch 块只回滚 + 记日志，**不重新抛出**。调用方（如批量方法的 `try { ...; uow.Commit(); } catch { ... }`）收不到异常，认为数据已入库，实际已被回滚——**静默数据丢失**。另外 `RollBack()` 无下限保护，重复回滚会把 `ActiveNumber` 减成负数，之后所有 `OpenDb()` 永远误入事务分支。

**原写法**：
```csharp
public void Commit()
{
    this.ActiveNumber--;
    if (this.ActiveNumber == 0 && EnableUnitOfWork)
    {
        var isCommitSuccess = false;
        try
        {
            DbFactory.GetDbTransaction().Commit();
            isCommitSuccess = true;
        }
        catch (Exception e)
        {
            DbFactory.GetDbTransaction().Rollback();
            isCommitSuccess = false;
            Logger.LogError("提交事务失败", e);   // 吞掉异常，调用方无感知
        }
        finally { DbFactory.ReleaseResources(); ... }
    }
}
```

**修复写法**：提交失败回滚后重新抛出；计数器加下限保护：
```csharp
public void Commit()
{
    if (this.ActiveNumber <= 0) { return; }   // 未开启事务的提交是空操作
    this.ActiveNumber--;
    if (this.ActiveNumber == 0 && EnableUnitOfWork)
    {
        ...
        catch (Exception e)
        {
            try { DbFactory.GetDbTransaction().Rollback(); }
            catch (Exception innerException) { Logger.LogError("rollback failed", innerException); }
            isCommitSuccess = false;
            Logger.LogError("commit failed", e);
            throw;   // 提交失败必须让调用方感知
        }
        ...
    }
}

public void RollBack()
{
    if (this.ActiveNumber <= 0) { return; }   // 防止下溢
    this.ActiveNumber--;
    ...
}
```

---

### 4. CloseDb 空引用掩盖真实数据库错误

**位置**：`CustomBaseRepository.cs`、`RepositoryAspectSupport.cs`、`IDatabaseSpecificProvider.cs` 等 5 处 `CloseDb()`

**触发原因**：`OpenDb()` 是 `dbConnection = dbFactory.GetDbConnection();`——`GetDbConnection()` 抛异常（连接串错误、数据库宕机、连接池耗尽）时赋值不发生，字段保持 `null`；`finally` 里的 `CloseDb()` 执行 `dbConnection.Close()` → **NullReferenceException**。用户看到的不是 `SqlException: connection refused`，而是"未将对象引用设置到对象的实例"，排障方向完全被误导。

**原写法**：
```csharp
protected void CloseDb()
{
    if (uow.ActiveNumber == 0)
    {
        dbConnection.Close();
        dbConnection.Dispose();
    }
}
```

**修复写法**：
```csharp
protected void CloseDb()
{
    //OpenDb 失败时 dbConnection 可能为 null，finally 里不能再抛异常
    if (uow.ActiveNumber == 0 && dbConnection != null)
    {
        var tempConnection = dbConnection;
        dbConnection = null;
        tempConnection.Close();
        tempConnection.Dispose();
    }
}
```

---

### 5. 异步查询泄漏 IDbCommand（懒迭代器所有权）

**位置**：`SummerBoot/Repository/Core/DatabaseContext.cs` — `QueryAsync<T>`

**触发原因**：同步版 `Query`/`QueryFirstOrDefault` 的 finally 会释放 cmd，异步版**漏掉**，每次查询泄漏一个 command（含参数集合与对连接的引用，OracleCommand 还持有原生资源）。修复时有个坑：`QueryAsync` 返回的是 **`yield return` 懒迭代器** `ExecuteReaderSync`，cmd 的所有权实际在迭代器手里——如果简单在 finally 里 Dispose，会在调用方 `.ToList()` 枚举**之前**关闭 reader（Sqlite 关命令即关 reader，直接报 "Invalid attempt to call Read when reader is closed"）。

**原写法**：
```csharp
public static async Task<IEnumerable<T>> QueryAsync<T>(...)
{
    ...
    reader = await cmd.ExecuteReaderWithCommandBehaviorAsync(...);
    var func = GetDeserializer(typeof(T), reader, databaseUnit);
    var result = ExecuteReaderSync<T>(reader, func);   // 懒迭代器，尚未枚举
    reader = null;
    return result;
    ...
    finally { reader?.Dispose(); }   // cmd 从来不释放（泄漏）
}
```

**修复写法**：成功路径把 cmd 所有权移交给迭代器（迭代结束释放）；finally 只负责出错路径：
```csharp
    var result = ExecuteReaderSync<T>(reader, func, cmd);
    reader = null;
    cmd = null;   // 所有权移交给懒迭代器
    return result;
    ...
    finally
    {
        //出错路径：迭代器尚未创建，这里释放
        reader?.Dispose();
        cmd?.Parameters.Clear();
        cmd?.Dispose();
    }
}

private static IEnumerable<T> ExecuteReaderSync<T>(IDataReader reader, Func<IDataReader, object> func, IDbCommand cmd = null)
{
    try
    {
        using (reader)
        {
            while (reader.Read()) { ... yield return ...; }
        }
    }
    finally
    {
        cmd?.Parameters.Clear();   // 迭代结束（或调用方提前放弃）时释放
        cmd?.Dispose();
    }
}
```

---

### 6. SetUpDbCommand / QueryMultiple 错误路径泄漏

**位置**：`DatabaseContext.cs` — `SetUpDbCommand`、`QueryMultiple`、`QueryMultipleAsync`

**触发原因**：
1. `SetUpDbCommand` 里 `CreateCommand()` 后若 `SetUpParameter` 抛 `NotSupportedException`（用户映射了不支持的属性类型，开发期高频错误），cmd 无人释放且调用方拿不到引用；
2. `QueryMultiple(-Async)` 的 `finally` 是**空的**——`SetUpDbCommand` 或 `ExecuteReader` 抛异常时 reader/cmd 全部泄漏，带 `CommandBehavior.CloseConnection` 时连接也不回收。

**原写法**：
```csharp
// QueryMultiple / QueryMultipleAsync 的 finally：
finally
{
                // 空的！
}
```

**修复写法**：
```csharp
finally
{
    //出错时 GridReader 尚未接管，必须释放 reader 和 cmd，否则泄漏连接
    if (cmd != null)
    {
        reader?.Dispose();
        cmd.Parameters.Clear();
        cmd.Dispose();
    }
}
```
（`SetUpDbCommand` 整体包 try/catch，失败时 `cmd.Dispose(); throw;`；成功路径 `cmd = null` 表示已移交 GridReader。）

---

### 7. 连接工厂打开失败泄漏连接对象

**位置**：`SummerBoot/Repository/CustomDbFactory.cs` — `GetDbConnection()`、`GetDbTransaction()`

**触发原因**：`GetDbConnection()` 里 `dbConnection.Open()` 抛异常时，已创建的连接对象无人 Dispose；`GetDbTransaction()` 里 `BeginTransaction()` 抛异常时，已打开的共享连接 `shareDbTransactionLinkDbConnection` 无人回收——连接池直接被吃掉。

**原写法**：
```csharp
public IDbConnection GetDbConnection()
{
    var dbConnection = (IDbConnection)DatabaseUnit.DbConnectionType.CreateInstance(null);
    dbConnection.ConnectionString = DatabaseUnit.ConnectionString;
    dbConnection.Open();      // 抛异常时 dbConnection 泄漏
    return dbConnection;
}
```

**修复写法**：
```csharp
public IDbConnection GetDbConnection()
{
    var dbConnection = (IDbConnection)DatabaseUnit.DbConnectionType.CreateInstance(null);
    try
    {
        dbConnection.ConnectionString = DatabaseUnit.ConnectionString;
        dbConnection.Open();
    }
    catch (Exception)
    {
        dbConnection.Dispose();   // 打开失败立即回收连接对象
        throw;
    }
    return dbConnection;
}
// GetDbTransaction 同理：BeginTransaction 失败时 ReleaseResources() 回收共享连接
```

---

### 8. 裸连接成功也不关闭（DbGenerator 与方言文件）

**位置**：`Repository/Generator/DbGenerator.cs`、`Generator/Dialect/{Mysql,Pgsql,Oracle,SqlServer,Sqlite}/*DatabaseInfo.cs` 共 9 处

**触发原因**：`GetDefaultSchema`/`GetAllTableNames`/`ExecuteGenerateSql` 里 `var dbConnection = dbFactory.GetDbConnection();` 后**没有任何关闭路径**——不仅异常泄漏，**成功也泄漏**（连 finally 都没有）。这些方法在建表/生成代码时调用，每次都留下一条打开的连接。

**原写法**：
```csharp
public override List<string> GetAllTableNames()
{
    var dbConnection = dbFactory.GetDbConnection();   // 打开后再无下文
    var sql = @"SELECT table_name FROM information_schema.tables ...";
    var tableNames = dbConnection.Query<string>(databaseUnit, sql).ToList();
    return tableNames;
}
```

**修复写法**：
```csharp
public override List<string> GetAllTableNames()
{
    using var dbConnection = dbFactory.GetDbConnection();
    ...
}
```

---

### 9. GridReader 多结果集未释放

**位置**：`CustomBaseRepository.cs` 的 `Insert`/`InsertAsync` 等 8 处 `QueryMultiple(...)`

**触发原因**：`var multiResult = dbConnection.QueryMultiple(...); var id = multiResult.Read<int>()...` —— 执行 SQL 或 Read 抛异常时 GridReader（持有 reader+command+连接）挂住不放。

**原写法**：
```csharp
var multiResult = dbConnection.QueryMultiple(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
var id = multiResult.Read<int>().FirstOrDefault();
```

**修复写法**：
```csharp
using var multiResult = dbConnection.QueryMultiple(databaseUnit, sql, dynamicParameters, transaction: dbTransaction);
var id = multiResult.Read<int>().FirstOrDefault();
```

---

### 10. 批量命令对象（OracleCommand / SqlBulkCopy）未释放

**位置**：`SummerBoot.Oracle/OracleDatabaseSpecificProvider.cs`、`SummerBoot.Sqlserver/SqlServerDatabaseSpecificProvider.cs`

**触发原因**：Oracle 批量插入每 10 万行 `GetCommand()` 新建 `OracleCommand`+参数，执行后从不 Dispose；`SqlBulkCopy` 同理。大批量导入时资源随批次累积，只能等 GC。

**原写法**：
```csharp
private void OracleFastBatchInsert<T>(List<T> list)
{
    var cmd = GetCommand(list);
    var resultCount = cmd.ExecuteNonQuery();
}
```

**修复写法**：
```csharp
private void OracleFastBatchInsert<T>(List<T> list)
{
    using var cmd = GetCommand(list);
    var resultCount = cmd.ExecuteNonQuery();
}
// SqlServer 的 SqlBulkCopy 用 using (sqlBulkCopy) { ... } 包住写入
```

---

## 二、进程崩溃

### 11. Nacos 终结器空引用炸进程（测试随机截断的根因）

**位置**：`SummerBoot/Feign/Nacos/NacosConfigurationProvider.cs`

**触发原因**：`Load()` 先调 `GetConfigInternal()` 再创建 `timer`。当 Nacos 不可达时 `GetConfigInternal` 抛异常 → `timer` 永远是 null → 这个半构造的对象成为垃圾后被 GC 终结，终结器执行 `timer.Dispose()` → **终结器线程抛 NullReferenceException = .NET 直接终止整个进程**。表现为：全量测试跑到中途宿主随机死亡、trx 只记录部分结果（每次截断位置不同，"在飞"的用例都是无辜路人），单独跑各类却都正常。这就是"整套测试随机截断"的根因。

**原写法**：
```csharp
public override void Load()
{
    GetConfigInternal(new CancellationToken()).GetAwaiter().GetResult();  // Nacos 不可达时抛异常
    timer = new Timer(GetConfig, new CancellationToken(), 0, -1);          // 永远到不了 → timer 为 null
}

~NacosConfigurationProvider()
{
    timer.Dispose();   // timer 为 null → 终结器抛 NRE → 进程终止
}
public void Dispose() { }   // 空实现，也没 GC.SuppressFinalize
```

**修复写法**：
```csharp
~NacosConfigurationProvider()
{
    //终结器里绝不能抛异常，否则会直接终止进程
    try { timer?.Dispose(); }
    catch { /* ignored */ }
}
public void Dispose()
{
    timer?.Dispose();
    timer = null;
    semaphoreSlim?.Dispose();
    GC.SuppressFinalize(this);
}
```

---

### 12. async void 定时回调未捕获异常

**位置**：`NacosConfigurationProvider.GetConfig`、`NacosBackgroundService.SendHeartBeats`

**触发原因**：`async void` 方法里未观察的异常会**直接终止进程**。`GetConfig` 的 finally 无条件执行 `semaphoreSlim.Release()` / `timer?.Change()`——宿主关闭时信号量/定时器已 Dispose，Release/Change 抛 `ObjectDisposedException` 从 async void 逃逸 → 进程崩溃。`SendHeartBeats` 的 `ThrowIfCancellationRequested`、`Port!.Value` 等在 try 外，同样能炸进程。

**原写法**：
```csharp
private async void GetConfig(object state)
{
    try
    {
        await semaphoreSlim.WaitAsync();
        await GetConfigInternal(state);
    }
    finally
    {
        semaphoreSlim.Release();      // 已释放时抛 ObjectDisposedException
        timer?.Change(0, -1);          // 同上
    }
}
```

**修复写法**：
```csharp
private async void GetConfig(object state)
{
    try
    {
        await semaphoreSlim.WaitAsync();
        await GetConfigInternal(state);
    }
    catch (Exception) { /* async void 未捕获异常会终止进程，刷新失败静默忽略，下一轮重试 */ }
    finally
    {
        try { semaphoreSlim.Release(); } catch (Exception) { }
        try { timer?.Change(0, -1); } catch (Exception) { }
    }
}
```

---

### 13. Nacos 心跳一次失败永久停止

**位置**：`SummerBoot/Feign/Nacos/NacosBackgroundService.cs` — `SendHeartBeats`

**触发原因**：Timer 是 one-shot（`new Timer(..., 1000, -1)`），只有成功路径 `timer.Change(result.ClientBeatInterval, -1)` 会重新装填；catch 只打印不重排——**Nacos 瞬断一次，心跳循环永久死亡**，实例被注册中心摘除且无提示。

**原写法**：
```csharp
private async void SendHeartBeats(object state)
{
    var cancellationToken = (CancellationToken)state;
    cancellationToken.ThrowIfCancellationRequested();   // try 外 → async void 炸进程
    ...构造请求...
    try
    {
        var result = await nacosService.SendInstanceHeartBeat(...);
        timer.Change(result.ClientBeatInterval, -1);   // 只有成功才续期
    }
    catch (Exception e)
    {
        Console.WriteLine(e);                          // 失败后心跳永久停止
    }
}
```

**修复写法**：全方法兜底 + finally 必定重装定时器（失败用默认间隔重试）：
```csharp
private async void SendHeartBeats(object state)
{
    const int defaultBeatInterval = 30000;
    var nextBeatInterval = defaultBeatInterval;
    try
    {
        cancellationToken.ThrowIfCancellationRequested();
        ...
        var result = await nacosService.SendInstanceHeartBeat(...);
        nextBeatInterval = result.ClientBeatInterval;
    }
    catch (Exception e) { Console.WriteLine(e); }   // 用默认间隔重试，心跳循环存活
    finally
    {
        try { timer?.Change(nextBeatInterval, -1); }
        catch (Exception) { /* 宿主关闭时定时器已释放 */ }
    }
}
```

---

## 三、并发竞态

### 14. 静态缓存 DataReaderIndex 并发读错列

**位置**：`SummerBoot/Repository/Core/DatabaseContext.cs` — `GetQueryMemberCacheInfos`（缓存本体在 `Core/Utils/Reflection/SbUtil.cs` 按 Type 全局共享）

**触发原因**：`settingMemberInfoCaches` 缓存的 **元素对象** 是全局共享且可变的，每个查询把列下标写到共享的 `MemberInfoCache.DataReaderIndex` 上，IL 生成又读同一字段。场景（典型 Web 并发）：线程 A 查 `SELECT name, age`（name→0, age→1），线程 B 同时查 `SELECT age, name`（age→0, name→1）；A 在写入与生成反序列化委托之间被 B 覆盖，A 按错误下标读列——两列类型相同时**静默返回张冠李戴的数据**，类型不同时抛莫名转换异常。

**原写法**：
```csharp
foreach (var info in memberCacheInfos)   // 全局共享的缓存对象
{
    ...
    info.DataReaderIndex = tableColName.index;   // 原地改写共享缓存 → 竞态
    result.Add(info);
}
```

**修复写法**：查询私有状态克隆到本地副本：
```csharp
//克隆缓存对象：DataReaderIndex 是单次查询的私有状态，
//直接写回全局共享缓存会导致并发查询同一实体时互相覆盖列下标、读错列
result.Add(new MemberInfoCache()
{
    Name = info.Name,
    PropertyName = info.PropertyName,
    PropertyInfo = info.PropertyInfo,
    DataReaderIndex = tableColName.index
});
```

---

## 四、数据正确性

### 15. TotalPages 把行数当页数

**位置**：`CustomBaseRepository.QueryPageWithFullSql(Async)`、`RepositoryAspectSupport`（属性分页）

**触发原因**：`Page<T>.TotalPages` 的注释是"总页数"，但实现 `TotalPages = count`（count 是 count SQL 的**行数**）。2 行、每页 10 条时 `TotalPages` 返回 2（应为 1）。同时 `PageNumber`/`PageSize` 从不赋值（恒为 0）。

**原写法**：
```csharp
var result = new Page<TResult>()
{
    Data = item,
    TotalPages = count      // 行数当页数
};
```

**修复写法**：执行层保留行数语义（新增 `TotalCount`），Provider 层根据分页上下文补全页信息：
```csharp
// 执行层
var result = new Page<TResult>()
{
    Data = item,
    TotalCount = count,     // 新增：总记录数
    TotalPages = count
};

// RepositoryProvider.FillPageInfo（wrapper 现在携带 Pageable/InternalPageable）
page.PageSize = pageSize;
page.PageNumber = ...;
page.TotalCount = page.TotalCount == 0 ? page.TotalPages : page.TotalCount;
page.TotalPages = (int)Math.Ceiling(page.TotalCount * 1.0 / pageSize);
```
（附带修复：`VisitToPage` 返回的 wrapper 之前**不携带分页信息**，导致无法计算页数——现已传出 `Pageable`/`InternalPageable`。）

---

### 16. First() 不抛异常且 FirstOrDefault 反向委托 First

**位置**：`SummerBoot/Repository/IBaseRepository.cs` — `LambdaRepository<T>`

**触发原因**：LINQ 语义里 `First()` 查不到数据应抛 `InvalidOperationException`，`FirstOrDefault()` 返回 null。原实现 `FirstOrDefault()` 直接 `return this.First()`，而 `First()` 内部用的是 `QueryFirstOrDefault`（永不抛）——两个语义互相颠倒、且都与带谓词版本（`First(predicate)` 查不到会抛）不一致。空结果集时调用方拿到 null 后续以 NRE 崩溃，错误现场离原因很远。

**原写法**：
```csharp
public T First()
{
    var callExpr = GetFirstMethodCallExpression();
    var result = Provider.QueryFirstOrDefault<T>(callExpr);
    return result;                       // 查不到返回 null，不抛
}
public T FirstOrDefault()
{
    return this.First();                 // 反向委托
}
```

**修复写法**：
```csharp
public T First()
{
    var result = this.FirstOrDefault();
    if (result == null)
    {
        throw new Exception("Sequence contains no matching element");
    }
    return result;
}
public T FirstOrDefault()
{
    var callExpr = GetFirstMethodCallExpression();
    var result = Provider.QueryFirstOrDefault<T>(callExpr);
    return result;
}
```

---

### 17. Having 条件被拼进 WHERE

**位置**：`NewDbExpressionVisitor.VisitHavingCall`

**触发原因**：`Having(x => x.Sum(y => y.Id) > 0)` 翻译出的 `SUM(...) > 0` 被 `MergeWhereIntoMainSqlExpression` 合并进 **WHERE** 子句。聚合函数不能出现在 WHERE 里，`WHERE SUM(...) > 0` 在全部 5 个数据库上都是非法 SQL（执行即报错）。

**原写法**：
```csharp
var r1 = MergeWhereIntoMainSqlExpression(sourceExpression, tempBodyExpression);
```

**修复写法**：写入 `GroupBy.Having`（SqlParser.Net 的 `SqlGroupByExpression.Having` 会渲染为 `having ...`）：
```csharp
var r1 = MergeHavingIntoMainSqlExpression(sourceExpression, tempBodyExpression);
// MergeHavingIntoMainSqlExpression：取主查询的 GroupBy，已有条件则 AND 合并
```

---

### 18. 多表分页外层改写丢失聚合列别名

**位置**：`NewDbExpressionVisitor.AddParentSqlSelectExpression`（Oracle/SqlServer 的 ROW_NUMBER 分页包装）

**触发原因**：ROW_NUMBER 分页会把分组/聚合查询包一层外层查询。改写外层列时只处理了普通列和标识符列，**聚合列 `count(p0.CreateTime) as b` 原样带到外层**——外层 `p0` 已脱域（内层才可见）、且别名被清掉，导致外层 SQL 非法或列名丢失（结果映射不到 `b`）。

**原写法**：
```csharp
if (sqlSelectItemExpression.Body is SqlPropertyExpression sqlPropertyExpression)
{
    sqlPropertyExpression.Table = tableAliasSqlIdentifierExpression;
    sqlPropertyExpression.Name = sqlSelectItemExpression.Alias ?? sqlPropertyExpression.Name;
}
else if (sqlSelectItemExpression.Body is SqlIdentifierExpression sqlIdentifierExpression) { ... }
// SqlFunctionCallExpression（聚合列）：没有任何分支 → 原样带出
```

**修复写法**：
```csharp
//聚合函数列，比如 count(p0.CreateTime) as b，在外层直接引用内层的别名
else if (sqlSelectItemExpression.Body is SqlFunctionCallExpression &&
         sqlSelectItemExpression.Alias != null)
{
    sqlSelectItemExpression.Body = new SqlPropertyExpression()
    {
        DbType = dbType,
        Table = tableAliasSqlIdentifierExpression,
        Name = sqlSelectItemExpression.Alias
    };
}
```

---

### 19. ROW_NUMBER 排序列取自任意表

**位置**：`NewDbExpressionVisitor.BuildSqlOrderByExpression`

**触发原因**：join 查询没有显式 order by 时，ROW_NUMBER 需要一个排序列。原代码从 `ConcurrentDictionary` 的**任意一项**挑表（"随便找个表"）：可能挑到不在 FROM 里的表（生成的列引用脱域 → 坏 SQL）、或没有列的缓存类型（直接抛异常），且 `ConcurrentDictionary` 枚举无序导致**偶发**失败。另外排序列若取自 group by 之外的列，SqlServer/Oracle 会报 "not a GROUP BY expression"。

**原写法**：
```csharp
//随便找个表
else if (tableNameToTableInfoMap.Count > 0)
{
    sqlInfo = tableNameToTableInfoMap.First().Value;
}
```

**修复写法**：优先 join 最左表（保证在查询范围内），group by 查询用分组列；兜底优先带主键的表、其次任意有列的表：
```csharp
var fromExpression = sqlSelectQueryExpression.From;
while (fromExpression is SqlJoinTableExpression sqlJoinTableExpression)
{
    fromExpression = sqlJoinTableExpression.Left;   // join 取最左表
}
...
sqlInfo = tableNameToTableInfoMap.Values.FirstOrDefault(x => x.Columns.Any(c => c.IsKey))
          ?? tableNameToTableInfoMap.Values.FirstOrDefault(x => x.Columns.Any(c => c.Name != "*"));
```

---

### 20. SetTypeHandler 注册到查不到的键

**位置**：`SummerBoot/Repository/DatabaseUnit.cs` — `SetTypeHandler`

**触发原因**：`SetTypeHandler(typeof(int?), h)` 时用 `type`（`Nullable<int>`）注册，而所有查询路径查找的都是**底层非空类型** `int` → 配置了类型转换器却永远不生效，数据仍按默认方式转换。

**原写法**：
```csharp
public void SetTypeHandler(Type type, ITypeHandler t)
{
    var nullableUnderlyingType = Nullable.GetUnderlyingType(type);
    var realType = nullableUnderlyingType ?? type;
    var nullableType = typeof(Nullable<>).MakeGenericType(realType);
    this.InternalSetTypeHandler(type, t);        // 用 type 而非 realType
    this.InternalSetTypeHandler(nullableType, t);
}
```

**修复写法**：
```csharp
    this.InternalSetTypeHandler(realType, t);    // 与同文件 SetParameterTypeMap 的写法一致
    this.InternalSetTypeHandler(nullableType, t);
```

---

### 21. CompareTwoParameterType 泛型参数比较

**位置**：`SummerBoot/Repository/RepositoryProxyBuilder.cs`（代理方法匹配）

**触发原因**（分两层）：
1. **原"bug"**：`var secondItem = first.GetGenericArguments()[i];` 拿 `first` 自己和自己比——看起来是笔误，但**实际是载重行为**：接口方法与实现方法的泛型参数（如 `TResult`）属于不同方法定义、对象身份不同，任何"正确"的相等比较都会判 false，从而**所有方法都匹配不上**；
2. **错误修复引发的事故**：直接改成 `second.GetGenericArguments()[i]` 后，代理把几乎所有方法错误路由到 AOP 切面，全量测试 767 个失败（报错特征：`Max:need selectAttribute or updateAttribute or deleteAttribute`）。
最终修法：泛型参数**按名字对齐**比较——既保持原宽松匹配的兼容性，又能真正区分 `List<int>` vs `List<string>`。

**原写法**：
```csharp
var firstItem = first.GetGenericArguments()[i];
var secondItem = first.GetGenericArguments()[i];   // 自己比自己，恒相等（载重）
if (!CompareTwoParameterType(firstItem, secondItem)) { return false; }
```

**修复写法**：
```csharp
var firstItem = first.GetGenericArguments()[i];
var secondItem = second.GetGenericArguments()[i];
//泛型参数(如TResult)在不同方法定义里是不同的对象，不能用 == 比较，按名字对齐
if (firstItem.IsGenericParameter && secondItem.IsGenericParameter)
{
    if (firstItem.Name != secondItem.Name) { return false; }
    continue;
}
if (!CompareTwoParameterType(firstItem, secondItem)) { return false; }
```

---

## 五、功能缺陷

### 22. 分组聚合表达式翻译崩溃

**位置**：`NewDbExpressionVisitor.VisitMaxMinSumAvgCall` / `VisitMethodCall`

**触发原因**：`Having(x => x.Sum(y => y.Id) > 0)` 里的 `x.Sum(...)` 是分组上下文的**实例方法**（1 个参数），走 else 分支后 `sourceSqlExpression` 为 null → `GetSqlSelectQueryExpression(null)` 抛 `NotSupportedException: GetSqlSelectQueryExpression`。分组聚合应翻译为 `Sum(p0.Id)` 这样的函数调用，而不是子查询。同理 `x.Count(y => ...)` 谓词形式需要 `count(case when ... then 1 end)`。

**原写法**：
```csharp
else
{
    var lambda = (LambdaExpression)this.StripQuotes(methodCall.Arguments[0]);
    var columnExpression = this.Visit(lambda);
    columnSqlExpression = GetSqlExpression(columnExpression);
}
...
var sqlSelectQueryExpression = GetSqlSelectQueryExpression(sourceSqlExpression);  // sourceSqlExpression 为 null → 抛异常
```

**修复写法**：分发处先拦截分组聚合，直接生成函数调用：
```csharp
// 分组聚合（接收者是 GroupBy 作用域参数）→ Sum(p0.Id) / count(case when ... then 1 end)
if (TryVisitGroupAggregate(node, out var groupAggregateResult))
{
    return groupAggregateResult;
}
```

---

### 23. 分组 Key 成员无法解析

**位置**：`NewDbExpressionVisitor.VisitMember`

**触发原因**：`Select(x => new { a = x.Key.OrderNo })` 中 `x.Key` 的处理只认 `System.Linq.IGrouping`2` 且要求 `LastMethodName == GroupBy`——单表版的 `IGroupContext` 参数、以及 Having 之后的 Select（LastMethodName 是 "Having"）都不满足 → 掉到 `GetTableInfo(IGroupContext<,>)` 抛 "Generics are not supported"。多列 key 的 `x.Key.成员` 更是完全没有支持。

**原写法**：
```csharp
if (MethodName == nameof(Queryable.Select) && LastMethodName == nameof(Queryable.GroupBy) &&
    memberExpression.Expression is ParameterExpression groupByParameterExpression &&
    groupByParameterExpression.Type.GetGenericTypeDefinition().FullName == "System.Linq.IGrouping`2")
{
    if (memberExpression.Member.Name == "Key") { ... }
}
```

**修复写法**：按**作用域**识别分组参数（`IGroupContext<,>` / `IGrouping<,>` 都支持），`x.Key` 取末列、`x.Key.成员` 按 key 成员名匹配分组列：
```csharp
if (TryVisitGroupKey(memberExpression, out var groupKeyResult))
{
    return groupKeyResult;
}
// x.Key → GroupByColumns.Last()
// x.Key.OrderNo → GroupByColumns[索引]（按 GroupKeyType 的属性名定位）
```

---

### 24. Join 版 Having 泛型元数错误

**位置**：`SummerBoot/Repository/MultiQuery/JoinRepository2Methods.cs` + `JoinRepository2.cs`

**触发原因**：标记方法声明为 `Having<T1, T2, TKey, TResult>`（4 个泛型参数、谓词返回 `TResult`），但调用处 `JoinRepository2MethodsCache.Having.MakeGenericMethod(typeof(T1), typeof(T2), typeof(TKey))` 只传 3 个 → **运行时必抛 ArgumentException**（泛型实参数量不匹配）。

**原写法**：
```csharp
public static IHavingStage<T1, T2, TKey> Having<T1, T2, TKey, TResult>(
    IHavingProvider<T1, T2, TKey> source,
    Expression<Func<IGrouping<TKey, JoinCondition<T1, T2>>, TResult>> predicate)
...
.Single(m => m.Name == "Having" && ... GetGenericArguments().Length == 4);
```

**修复写法**（与接口 `IHavingProvider.Having` 的 `bool` 谓词一致）：
```csharp
public static IHavingStage<T1, T2, TKey> Having<T1, T2, TKey>(
    IHavingProvider<T1, T2, TKey> source,
    Expression<Func<IGrouping<TKey, JoinCondition<T1, T2>>, bool>> predicate)
...
.Single(m => m.Name == "Having" && ... GetGenericArguments().Length == 3);
```

---

### 25. ThenByDescending 误用 ThenBy 缓存

**位置**：`SummerBoot/Repository/MultiQuery/JoinRepository2.cs`

**触发原因**：`ThenByDescending` 生成表达式时用了 `JoinRepository2MethodsCache.ThenBy` → 降序排序实际生成升序 SQL，排序语义悄悄错误（行数少的测试不报错，行数多时顺序错乱）。

**原写法**：
```csharp
public IThenByStage<T1, T2> ThenByDescending<TKey>(...)
{
    var result = InternalOrderBy(keySelector, JoinRepository2MethodsCache.ThenBy);   // 应为 ThenByDescending
    return result;
}
```

**修复写法**：
```csharp
    var result = InternalOrderBy(keySelector, JoinRepository2MethodsCache.ThenByDescending);
```

---

### 26. 同步分页 API 半成品

**位置**：`CustomBaseRepository.QueryPage` / `QueryPageWithFullSql` / `QueryPageAsync`

**触发原因**：
1. 同步 `ToPage()` 链路的 `QueryPage`/`QueryPageWithFullSql` 直接 `throw new NotImplementedException()`，而异步孪生已实现——用户按接口调用同步版必踩坑；
2. `QueryPageAsync(sql, pageParameter)` 用 `""` 作 count SQL → 必抛 `ArgumentNullException("sql cannot be empty")`。

**原写法**：
```csharp
public Page<TResult> QueryPage<TResult>(string sql, Pageable pageParameter, object param = null)
{
    throw new NotImplementedException();
}
...
var count = await dbConnection.QueryFirstOrDefaultAsync<int>(databaseUnit, "", param, dbTransaction);  // 空 SQL
```

**修复写法**：四个方法全部实现（跨库 count 子查询 + 按页切片）：
```csharp
public Page<TResult> QueryPage<TResult>(string sql, Pageable pageParameter, object param = null)
{
    try
    {
        OpenDb();
        var count = dbConnection.QueryFirstOrDefault<int>(databaseUnit, $"SELECT COUNT(*) FROM ({sql}) sb_page_count", param, dbTransaction);
        var item = dbConnection.Query<TResult>(databaseUnit, sql, param, dbTransaction).ToList();
        return BuildPage(item, count, pageParameter);
    }
    finally { CloseDb(); }
}
```

---

### 27. 参数为 null 时 NRE

**位置**：`DatabaseContext.SetUpSingleParameter`

**触发原因**：`DynamicParameters.Add("name", null)` 绑定 NULL 参数时，`paramInfo.ValueType ?? paramInfo.Value.GetType()` 中 `Value` 为 null → **NullReferenceException**（且不带参数名，无法定位）。下方本有 `Value is null → DBNull` 的分支永远到不了。

**原写法**：
```csharp
var propertyType = paramInfo.ValueType ?? paramInfo.Value.GetType();
```

**修复写法**：
```csharp
var propertyType = paramInfo.ValueType ?? paramInfo.Value?.GetType()
    ?? throw new NotSupportedException($"parameter {paramInfo.Name} has null value, please specify its dbType or valueType");
```

---

### 28. 私有 setter 属性反序列化崩溃

**位置**：`DatabaseContext.GetTypeDeserializer`（IL 生成）+ `SbUtil.GetMemberInfoCachesForSetting` 过滤条件

**触发原因**：过滤条件只检查 `it.CanWrite`——`{ get; private set; }` 的 `CanWrite` 为 true 会进入映射列表，但 IL 里 `il.Emit(OpCodes.Call, PropertyInfo.GetSetMethod())`（无参重载只返回 public setter）拿到 null → **ArgumentNullException**，报错与真正原因毫无关联。实体用私有 setter 封装属性（DDD 风格）时查询直接在 IL 生成阶段崩溃。

**原写法**：
```csharp
.Where(it => it.GetCustomAttribute<NotMappedAttribute>() == null && it.CanWrite && (it.PropertyType.IsValueType || ...))
```

**修复写法**：要求 public setter：
```csharp
.Where(it => it.GetCustomAttribute<NotMappedAttribute>() == null && it.CanWrite && it.GetSetMethod(false) != null && (...))
```

---

## 六、配置问题

### 29. MySQL 连接池 Min Pool Size 打爆 max_connections

**位置**：`SummerBoot.Test/app.json`（及 `app.json.default`）

**触发原因**：连接串配置 `Min Pool Size=50; Max Pool Size=100`，而 MySQL 走**两个驱动两个池**（MySqlConnector + MySql.Data 各预留 ≥50、上限 100），服务端 `max_connections` 实测只有 **151**——100~200 的池容量需求必然打爆服务端，全量跑时出现成片 `Too many connections`（IlGenerator、批量插入等用例随机失败）。

**原写法**：
```
"mysqlDbConnectionString": "...;Min Pool Size=50;Max Pool Size=100;"
```

**修复写法**：
```
"mysqlDbConnectionString": "...;Min Pool Size=0;Max Pool Size=100;"
```

---

## 七、表达式完备性与数据治理

### 30. ExpressionVisitor 没有 VisitCoalesce 可重写

**位置**：`NewDbExpressionVisitor.cs`
**触发原因**：`??` 的表达式树节点是 `BinaryExpression{NodeType=Coalesce}`，不是独立节点，`ExpressionVisitor` 没有 `VisitCoalesce` 钩子，override 编译报 CS0115。
**修复写法**：在 `VisitBinary` 开头特判 `binaryExpression.NodeType == ExpressionType.Coalesce` 翻译为 `COALESCE(left, right)`。

### 31. COALESCE 函数名带限定符被解析成用户自定义函数

**位置**：`NewDbExpressionVisitor.VisitBinary`（Coalesce 分支）
**触发原因**：函数名用 `GetSqlIdentifierExpression("COALESCE")` 会套上表限定符（`test.COALESCE`），MySQL 报 `FUNCTION test.COALESCE does not exist`。
**修复写法**：函数名用裸 `SqlIdentifierExpression{Value="COALESCE"}`（不带限定符）。

### 32. COALESCE/CASE 分支常量参数化引发 Pgsql 类型推断失败与 Oracle 字符集不匹配

**位置**：`GetSqlOperandExpression`
**触发原因**：分支常量统一参数化后，pgsql 对 `COALESCE(integer, numeric)` 推断不出函数签名（42883）；Oracle 上字符串参数按 VARCHAR2 绑定与 NVARCHAR2 列在 CASE/COALESCE 里报 ORA-12704 字符集不匹配。
**原写法**：`ConvertFixedValueExpressionToSqlVariableExpression(...)` 一刀切参数化。
**修复写法**：数字常量走字面量 `SqlNumberExpression`（修 pgsql 推断）；字符串走参数 + Oracle 下套 `TO_NCHAR` 归一国家字符集。

### 33. 表达式树里仓储实例调用与标记方法形态混淆

**位置**：`NewDbExpressionVisitor` 各 `Visit*Call`
**触发原因**：子查询写 `otherRepo.Where(...)` 时是实例调用（`Object=仓储`、`Arguments[0]=谓词`），而各处理器按标记方法形态（`Arguments[0]=源`）取参，把 `Quote(selector)` 当查询源访问，抛 `KeyNotFoundException: 'Quote'`。
**原写法**：`this.Visit(whereCall.Arguments[0])`。
**修复写法**：`GetQuerySourceArgument`（`node.Object ?? Arguments[0]`）/`GetQueryExtraArguments` 双形态归一，全部处理器改用。

### 34. DbQueryResult.Clone 是浅拷贝——过滤条件合并污染静态 SQL 模板

**位置**：`Get<T>/GetAll<T>` 的 SQL 模板缓存
**触发原因**：`DbQueryResult.Clone()` 只复制引用，`ExecuteSqlExpression` 共享同一 AST；把全局过滤器合并进克隆体 = 直接改了 `DbQueryResultDic` 里的缓存模板，第二次调用过滤器翻倍（`IsDeleted=0 AND IsDeleted=0 AND ...`）。
**修复写法**：合并过滤器前 `ExecuteSqlExpression = ExecuteSqlExpression.InternalClone()` 深拷贝 AST；过滤器永远在克隆后的副本上求值（也顺带解决捕获值陈旧问题）。

### 35. 值携带变量（@y0）不进 CRUD 执行参数

**位置**：`Get/GetAll/Update/Delete` 执行链
**触发原因**：翻译器把过滤器里的常量收进 `this.parameters`（动态名 @y0），但 CRUD 执行只传 `DynamicParameters(entity)`，@y0 无人绑定，报 `Parameter '@y0' must be defined`。
**修复写法**：`MergeVisitorParameters` 把 `this.parameters` 合并进执行参数；Update 执行改传 `internalResult.DynamicParameters` 而非裸实体。

### 36. 链式软删除 UPDATE 目标表带别名（SqlServer 语法错误）

**位置**：`VisitConstant` 链式 Delete 分支
**触发原因**：软删除把节点换成 `SqlUpdateExpression` 但沿用了带别名的表节点，SqlServer 报 `Incorrect syntax near 'as'`（`update t as t0 ...` 非法）。
**修复写法**：照 `ToUpdate` 分支先 `Alias = null` 再包 UPDATE。

### 37. 链式 Delete 谓词渲染出带别名列，UPDATE/DELETE 的 WHERE 无法绑定

**位置**：`VisitBinary` 裸列降级逻辑 + `VisitDeleteCall`
**触发原因**：单表 UPDATE/DELETE 的 WHERE 必须裸列引用；ToUpdate 链有"Where 谓词属性降级为裸标识符"的逻辑（`CheckTopItem(ToUpdate)`），但 Delete 链没有——`DeleteAsync(predicate)` 生成 `where p0.Id = @y2`，报 `multi-part identifier p0.Id could not be bound`。
**原写法**：降级条件只覆盖 `CheckTopItem(nameof(RepositoryMethods.ToUpdate))`。
**修复写法**：条件扩展到 `Delete`；且 `VisitDeleteCall` 翻译谓词时压入合成 `Where` 作用域（否则 `SearchFromTop(Where)` 不命中，降级不触发）。

### 38. VisitDeleteCall 只认 SqlDeleteExpression，软删除替换节点后抛 NotSupported

**位置**：`VisitDeleteCall`
**触发原因**：软删除把源节点换成了 `SqlUpdateExpression`，`is SqlDeleteExpression` 断言失败；且原逻辑 `Where = where` 直接覆盖，会抹掉已合并的自动过滤器。
**修复写法**：按 `IWhereExpression` 判定并用 `MergeWhereIntoMainSqlExpression` 合并谓词。

### 39. [ConcurrencyCheck] 与 DataAnnotations 标准特性重名

**位置**：测试实体 + 特性识别逻辑
**触发原因**：`System.ComponentModel.DataAnnotations` 已有同名 `ConcurrencyCheckAttribute`，自建同名特性导致 `[ConcurrencyCheck]` 引用歧义（CS0104/CS1614）。
**原写法**：自建 `SummerBoot.Repository.Attributes.ConcurrencyCheckAttribute`。
**修复写法**：不再自建——直接使用 BCL 的 `System.ComponentModel.DataAnnotations.ConcurrencyCheckAttribute`（EF 同款），识别逻辑只认这一个。

---

## 附：经验教训

1. **"看起来是笔误"的代码可能承担着意外的载重语义**（见 #21）——修改反射/匹配类逻辑前，必须先确认现有行为是否被其它机制依赖，改完要跑全量回归而非局部；
2. **资源释放要看清所有权**（见 #5）——返回 `yield return` 懒迭代器的方法，资源所有权已移交给迭代器，外层 finally 提前释放会破坏求值时序；
3. **终结器里抛异常 = 进程直接终止**（见 #11）——终结器必须 try/catch 兜底，`async void` 同理；
4. **并发测试的价值**（见 #14、#1）——本次的连接泄漏与空引用问题都是由新加的并发/泄漏检测用例实战抓出的：`TestConcurrentMixedOperationsNoLeakAsync` 等用例以"内存增长 < 60MB、连接数不持续增长、90 并发全成功"作为泄漏信号；
5. **全量测试随机截断 ≠ 测试不稳定**，可能是宿主进程被杀（见 #11）——用 `dotnet test --blame` 生成 Sequence XML 可以直接定位崩溃时刻"在飞"的用例与退出原因；
6. **SQL 模板缓存 × 按调用变化的值 = 陈旧数据**（见 #34/35）——静态缓存的 SQL 模板只能含"类型级"内容（列、结构），凡带值的东西（过滤器捕获值、软删除标记）必须在每次调用的克隆体上求值并把参数合并进执行参数；
7. **新增 SQL 节点时先数清楚执行路径**（见 #35）——链式查询的参数从 AST 值携带变量收集，CRUD 的参数从实体/显式 DynamicParameters 来，两条路的绑定机制不同，只改一条必炸另一条；
8. **同一物理表的多实体映射要按引用区分**（见 #34 同篇）——表名→类型/表信息的映射按表名键会互相覆盖，按 AST 节点引用做键才能消歧。
