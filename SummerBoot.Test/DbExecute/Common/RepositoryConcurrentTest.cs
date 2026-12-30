using Microsoft.Extensions.DependencyInjection;
using SummerBoot.Repository;
using SummerBoot.Test.DbExecute.Common.Models;
using SummerBoot.Test.DbExecute.Common.Repository;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using DbType = SqlParser.Net.DbType;

namespace SummerBoot.Test.DbExecute.Common;

public partial class RepositoryTest
{
    /// <summary>
    /// 获取mysql当前连接数，用于连接泄漏检测
    /// </summary>
    private async Task<int> GetMySqlConnectionCountAsync()
    {
        var repository = serviceProvider.GetService<IOrderHeaderRepository>();
        return await repository.QueryFirstOrDefaultAsync<int>("SELECT COUNT(*) FROM information_schema.processlist");
    }

    /// <summary>
    /// 高并发混合读写：insert/query/update/delete。
    /// 极限压测：3波 × 300并发（900任务、4500次DB操作），并发数超过连接池上限(200)，
    /// 压连接池排队/回收行为。波与波之间连接数不得持续增长（连接池泄漏信号），内存不得持续增长（内存泄漏信号）。
    /// </summary>
    [Theory]
    [InlineData(DbType.MySql)]
    [InlineData(DbType.SqlServer)]
    public async Task TestConcurrentMixedOperationsNoLeakAsync(DbType dbType)
    {
        ChangeDb(dbType);
        //极限并发下先抬高线程池下限，避免任务排队等线程时长期占用连接造成假性池饥饿
        ThreadPool.SetMinThreads(300, 300);
        const int taskCount = 300;

        //预热波：让连接池、表达式缓存、EF模型等爬升起来
        await RunMixedOperationWaveAsync(taskCount);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var memoryBefore = GC.GetTotalMemory(true);

        var errors = new List<Exception>();
        //稳态两波：泄漏看"波与波之间"的增量（真实泄漏每波持续增长，
        //而连接池供给的尾巴只在首波体现），不受并行测试类残留连接池的水位干扰
        errors.AddRange(await RunMixedOperationWaveAsync(taskCount));
        var connectionsAfterWave1 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        errors.AddRange(await RunMixedOperationWaveAsync(taskCount));

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var memoryAfter = GC.GetTotalMemory(true);
        var connectionsAfterWave2 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        Assert.Empty(errors);
        //内存增长不应超过60MB，超过则疑似每次操作泄漏
        Assert.True(memoryAfter - memoryBefore < 60 * 1024 * 1024,
            $"memory leak suspected: {memoryBefore} -> {memoryAfter}");
        if (dbType == DbType.MySql)
        {
            //稳态波之间的连接增量应接近0；阈值25容忍并行波动，
            //真实泄漏会按任务数线性增长（300任务/波，泄漏会远超25）
            Assert.True(connectionsAfterWave2 - connectionsAfterWave1 <= 25,
                $"connection leak suspected: {connectionsAfterWave1} -> {connectionsAfterWave2}");
            //sanity ceiling for runaway connection creation only; the precise leak signal is the
            //wave-to-wave growth check above (absolute count includes other drivers/tests pools)
            Assert.True(connectionsAfterWave2 < 800,
                $"connection count too high: {connectionsAfterWave2}");
        }
    }

    private async Task<List<Exception>> RunMixedOperationWaveAsync(int taskCount)
    {
        var errors = new System.Collections.Concurrent.ConcurrentBag<Exception>();
        var tasks = Enumerable.Range(1, taskCount).Select(_ => Task.Run(async () =>
        {
            try
            {
                using var scope = rootServiceProvider.CreateScope();
                var repository = scope.ServiceProvider.GetService<IOrderHeaderRepository>();
                var name = GetRandomName();

                var orderHeader = new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1 };
                await repository.InsertAsync(orderHeader);

                var dbOrder = await repository.Where(it => it.OrderNo == name).FirstOrDefaultAsync();
                Assert.NotNull(dbOrder);
                Assert.Equal(orderHeader.Id, dbOrder.Id);

                dbOrder.State = 2;
                await repository.UpdateAsync(dbOrder);

                var count = await repository.Where(it => it.OrderNo == name).CountAsync();
                Assert.Equal(1, count);

                await repository.DeleteAsync(dbOrder);
                Assert.Null(await repository.Where(it => it.OrderNo == name).FirstOrDefaultAsync());
            }
            catch (Exception e)
            {
                errors.Add(e);
            }
        })).ToArray();
        await Task.WhenAll(tasks);
        return errors.ToList();
    }

    /// <summary>
    /// 高并发事务：一半任务走批量+事务成功路径，一半任务中途失败触发回滚。
    /// 极限压测：300并发任务同时抢连接池，全部完成后连接池必须恢复正常（后续操作可用、连接数不持续增长）。
    /// </summary>
    [Theory]
    [InlineData(DbType.MySql)]
    [InlineData(DbType.SqlServer)]
    public async Task TestConcurrentTransactionRollbackNoLeakAsync(DbType dbType)
    {
        ChangeDb(dbType);
        ThreadPool.SetMinThreads(300, 300);
        const int taskCount = 300;
        var successName = GetRandomName();
        var failName = GetRandomName();

        //预热（使用独立名字，避免污染主断言的数据计数）
        await RunTransactionWaveAsync(taskCount, GetRandomName(), GetRandomName());

        var errors = await RunTransactionWaveAsync(taskCount, successName, failName);
        var connectionsAfterWave1 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        //稳态第二波：泄漏看波与波之间的连接增量
        errors.AddRange(await RunTransactionWaveAsync(taskCount, GetRandomName(), GetRandomName()));
        var connectionsAfterWave2 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        Assert.Empty(errors);

        //失败回滚的任务不应落库
        using (var scope = rootServiceProvider.CreateScope())
        {
            var repository = scope.ServiceProvider.GetService<IOrderHeaderRepository>();
            Assert.Empty(await repository.Where(it => it.OrderNo == failName).ToListAsync());
            //成功批量的任务必须全部落库（每任务2条）
            Assert.Equal(taskCount / 2 * 2, await repository.Where(it => it.OrderNo == successName).CountAsync());
        }

        if (dbType == DbType.MySql)
        {
            Assert.True(connectionsAfterWave2 - connectionsAfterWave1 <= 25,
                $"connection leak suspected: {connectionsAfterWave1} -> {connectionsAfterWave2}");
        }
    }

    private async Task<List<Exception>> RunTransactionWaveAsync(int taskCount, string successName, string failName)
    {
        var errors = new System.Collections.Concurrent.ConcurrentBag<Exception>();
        var tasks = Enumerable.Range(0, taskCount).Select(index => Task.Run(async () =>
        {
            try
            {
                using var scope = rootServiceProvider.CreateScope();
                var repository = scope.ServiceProvider.GetService<IOrderHeaderRepository>();
                if (index % 2 == 0)
                {
                    //成功批量：内部事务应正常提交
                    var list = new List<OrderHeader>()
                    {
                        new OrderHeader() { CreateTime = DateTime.Now, OrderNo = successName, State = 1 },
                        new OrderHeader() { CreateTime = DateTime.Now, OrderNo = successName, State = 2 },
                    };
                    await repository.InsertAsync(list);
                }
                else
                {
                    //批量中途失败：内部事务应自动回滚并释放连接
                    var list = new List<OrderHeader>()
                    {
                        new OrderHeader() { CreateTime = DateTime.Now, OrderNo = failName, State = 1 },
                        null,
                    };
                    try
                    {
                        await repository.InsertAsync(list);
                        errors.Add(new Exception("expected batch insert to fail but it succeeded"));
                    }
                    catch (Exception)
                    {
                        //预期异常，验证回滚路径
                    }
                }
            }
            catch (Exception e)
            {
                errors.Add(e);
            }
        })).ToArray();
        await Task.WhenAll(tasks);
        return errors.ToList();
    }

    /// <summary>
    /// 高并发多表join+group by+having，极限压测：200并发任务同时做连接池+表达式翻译+聚合查询，
    /// 验证并发下查询翻译与执行的正确性和连接回收
    /// </summary>
    [Theory]
    [InlineData(DbType.MySql)]
    [InlineData(DbType.SqlServer)]
    public async Task TestConcurrentJoinGroupByNoLeakAsync(DbType dbType)
    {
        ChangeDb(dbType);
        ThreadPool.SetMinThreads(200, 200);
        const int taskCount = 200;

        //预热波
        await RunJoinGroupByWaveAsync(taskCount);

        var errors = await RunJoinGroupByWaveAsync(taskCount);
        var connectionsAfterWave1 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        //稳态第二波：泄漏看波与波之间的连接增量
        errors.AddRange(await RunJoinGroupByWaveAsync(taskCount));
        var connectionsAfterWave2 = dbType == DbType.MySql ? await GetMySqlConnectionCountAsync() : 0;

        Assert.Empty(errors);
        if (dbType == DbType.MySql)
        {
            Assert.True(connectionsAfterWave2 - connectionsAfterWave1 <= 25,
                $"connection leak suspected: {connectionsAfterWave1} -> {connectionsAfterWave2}");
        }
    }

    private async Task<List<Exception>> RunJoinGroupByWaveAsync(int taskCount)
    {
        var errors = new System.Collections.Concurrent.ConcurrentBag<Exception>();
        var tasks = Enumerable.Range(1, taskCount).Select(_ => Task.Run(async () =>
        {
            try
            {
                using var scope = rootServiceProvider.CreateScope();
                var orderHeaderRepository = scope.ServiceProvider.GetService<IOrderHeaderRepository>();
                var orderDetailRepository = scope.ServiceProvider.GetService<IOrderDetailRepository>();

                var name = GetRandomName();
                var orderHeader = new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1 };
                await orderHeaderRepository.InsertAsync(orderHeader);
                await orderDetailRepository.InsertAsync(new OrderDetail() { OrderHeaderId = orderHeader.Id, ProductName = "A", Quantity = 1, State = 1 });
                await orderDetailRepository.InsertAsync(new OrderDetail() { OrderHeaderId = orderHeader.Id, ProductName = "B", Quantity = 1, State = 1 });
                await orderDetailRepository.InsertAsync(new OrderDetail() { OrderHeaderId = orderHeader.Id, ProductName = "C", Quantity = 1, State = 1 });

                var r1 = await orderHeaderRepository
                    .LeftJoin(orderDetailRepository, x => x.T1.Id == x.T2.OrderHeaderId)
                    .Where(x => x.T1.OrderNo == name)
                    .GroupBy(x => x.T1.OrderNo)
                    .Having(x => x.Sum(y => y.T2.Quantity) > 0)
                    .Select(x => new { a = x.Key, b = x.Count() })
                    .FirstOrDefaultAsync();
                Assert.Equal(name, r1.a);
                Assert.Equal(3, r1.b);
            }
            catch (Exception e)
            {
                errors.Add(e);
            }
        })).ToArray();
        await Task.WhenAll(tasks);
        return errors.ToList();
    }
}
