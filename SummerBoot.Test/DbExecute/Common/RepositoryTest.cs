using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SummerBoot.Core;
using SummerBoot.Mysql;
using SummerBoot.Oracle;
using SummerBoot.Pgsql;
using SummerBoot.Repository;
using SummerBoot.Repository.Generator;
using SummerBoot.Repository.TypeHandler.Dialect.Mysql;
using SummerBoot.Sqlite;
using SummerBoot.SqlServer;
using SummerBoot.Test.Common;
using SummerBoot.Test.Common.Dto;
using SummerBoot.Test.DbExecute.Common.Db;
using SummerBoot.Test.DbExecute.Common.Models;
using SummerBoot.Test.DbExecute.Common.Repository;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using DbType = SqlParser.Net.DbType;

namespace SummerBoot.Test.DbExecute.Common
{
    /// <summary>
    /// 禁用并行的测试集合：RepositoryTest（含并发/泄漏检测）在其它测试类跑完后单独执行，
    /// 避免并行测试类的连接池爬坡/内存抖动污染泄漏测量窗口
    /// </summary>
    [CollectionDefinition("RepositoryTestCollection", DisableParallelization = true)]
    public class RepositoryTestCollection
    {
    }

    [Collection("RepositoryTestCollection")]
    public partial class RepositoryTest : IClassFixture<DatabaseInitFixture>
    {
        private readonly DatabaseInitFixture databaseInitFixture;
        private readonly ITestOutputHelper output;

        public RepositoryTest(DatabaseInitFixture databaseInitFixture, ITestOutputHelper output)
        {
            this.databaseInitFixture = databaseInitFixture;
            this.output = output;
        }

        private IServiceProvider serviceProvider;
        private IServiceProvider rootServiceProvider;
        private void InitMysqlService()
        {
            var build = new ConfigurationBuilder();
            build.SetBasePath(Directory.GetCurrentDirectory());  // 获取当前程序执行目录
            build.AddJsonFile(TestConstValue.CONFIG_FILE, true, true);
            var sqlConfigFile = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "mysqlSql.json");
            build.AddJsonFile(sqlConfigFile, true, true);
            var configurationRoot = build.Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configurationRoot);
            services.AddSummerBoot();
            var connectionString = MyConfiguration.GetConfiguration("mysqlDbConnectionString");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentNullException("mysql connectionString must not be null");
            }

            services.AddSummerBootRepository(it =>
            {
                it.AddMysql<IUnitOfWork1>(connectionString,
                    x =>
                    {
                        x.BindRepositoriesWithAttribute<AutoRepositoryAttribute>();
                        x.BindDbGeneratorType<IDbGenerator1>();
                        x.BeforeInsert += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "abc";
                            }
                        });
                        x.BeforeUpdate += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "ppp";
                            }
                        });
                        x.GuidToString = true;
                    });
            });

            rootServiceProvider = services.BuildServiceProvider();
            serviceProvider = rootServiceProvider.CreateScope().ServiceProvider;
        }

        private void InitOracleService(Action<string, SummerBoot.Repository.Core.DynamicParameters> debugSqlAction = null)
        {
            var build = new ConfigurationBuilder();
            build.SetBasePath(Directory.GetCurrentDirectory());  // 获取当前程序执行目录
            build.AddJsonFile(TestConstValue.CONFIG_FILE, true, true);
            var sqlConfigFile = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "oracleSql.json");
            build.AddJsonFile(sqlConfigFile, true, true);
            var configurationRoot = build.Build();
            var services = new ServiceCollection();

            services.AddSummerBoot();
            services.AddSingleton<IConfiguration>(configurationRoot);

            var connectionString = MyConfiguration.GetConfiguration("oracleDbConnectionString");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentNullException("oracle connectionString must not be null");
            }

            services.AddSummerBootRepository(it =>
            {
                it.AddOracle<IUnitOfWork1>(connectionString,
                    x =>
                    {
                        x.DebugSqlAction = debugSqlAction;
                        x.TableNameMapping = a => a.ToUpper();
                        x.ColumnNameMapping = a => a.ToUpper();
                        x.BindRepositoriesWithAttribute<AutoRepositoryAttribute>();
                        x.BindManualRepositoriesWithAttribute<ManualRepositoryAttribute>();
                        x.BindDbGeneratorType<IDbGenerator1>();
                        x.BeforeInsert += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "abc";
                            }
                        });
                        x.BeforeUpdate += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "ppp";
                            }
                        });
                    });
            });

            rootServiceProvider = services.BuildServiceProvider();
            serviceProvider = rootServiceProvider.CreateScope().ServiceProvider;
        }

        private void InitPgsqlService()
        {
            var build = new ConfigurationBuilder();
            build.SetBasePath(Directory.GetCurrentDirectory());  // 获取当前程序执行目录
            build.AddJsonFile(TestConstValue.CONFIG_FILE, true, true);
            var sqlConfigFile = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "pgsqlSql.json");
            build.AddJsonFile(sqlConfigFile, true, true);
            var configurationRoot = build.Build();

            var services = new ServiceCollection();
            services.AddSingleton<IConfiguration>(configurationRoot);
            services.AddSummerBoot();
            var connectionString = MyConfiguration.GetConfiguration("pgsqlDbConnectionString");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentNullException("pgsql connectionString must not be null");
            }

            services.AddSummerBootRepository(it =>
            {
                it.AddPgsql<IUnitOfWork1>(connectionString,
                    x =>
                    {
                        x.BindRepositoriesWithAttribute<AutoRepositoryAttribute>();
                        x.BindDbGeneratorType<IDbGenerator1>();
                        x.BeforeInsert += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "abc";
                            }
                        });
                        x.BeforeUpdate += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "ppp";
                            }
                        });
                    });
            });

            rootServiceProvider = services.BuildServiceProvider();
            serviceProvider = rootServiceProvider.CreateScope().ServiceProvider;
        }

        private void InitSqlServerService()
        {
            var build = new ConfigurationBuilder();
            build.SetBasePath(Directory.GetCurrentDirectory());  // 获取当前程序执行目录
            build.AddJsonFile(TestConstValue.CONFIG_FILE, true, true);
            var sqlConfigFile = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "sqlserverSql.json");
            build.AddJsonFile(sqlConfigFile, true, true);
            var configurationRoot = build.Build();

            var services = new ServiceCollection();

            services.AddSummerBoot();
            services.AddSingleton<IConfiguration>(configurationRoot);
            var connectionString = MyConfiguration.GetConfiguration("sqlServerDbConnectionString");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentNullException("Sqlserver connectionString must not be null");
            }

            services.AddSummerBootRepository(it =>
            {
                it.AddSqlServer<IUnitOfWork1>(connectionString,
                    x =>
                    {
                        x.BindRepositoriesWithAttribute<AutoRepositoryAttribute>();
                        x.BindDbGeneratorType<IDbGenerator1>();
                        x.BeforeInsert += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "abc";
                            }
                        });
                        x.BeforeUpdate += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "ppp";
                            }
                        });
                    });
            });

            rootServiceProvider = services.BuildServiceProvider();
            serviceProvider = rootServiceProvider.CreateScope().ServiceProvider;
        }

        private void InitSqliteDatabase(string databaseString)
        {
            //初始化数据库
            using (var database = new SqliteDb(databaseString))    //新增
            {
                database.Database.EnsureDeleted();
                database.Database.EnsureCreated();
            }
        }

        private void InitSqliteServices(string databaseString)
        {
            var build = new ConfigurationBuilder();
            build.SetBasePath(Directory.GetCurrentDirectory());  // 获取当前程序执行目录
            build.AddJsonFile(TestConstValue.CONFIG_FILE, true, true);
            var sqlConfigFile = Path.Combine(AppContext.BaseDirectory, "ConfigFile", "sqliteSql.json");
            build.AddJsonFile(sqlConfigFile, true, true);
            var configurationRoot = build.Build();
            var services = new ServiceCollection();

            services.AddSummerBoot();
            services.AddSingleton<IConfiguration>(configurationRoot);

            if (string.IsNullOrWhiteSpace(databaseString))
            {
                throw new ArgumentNullException("sqlite connectionString must not be null");
            }

            services.AddSummerBootRepository(it =>
            {
                it.AddSqlite<IUnitOfWork1>(databaseString,
                    x =>
                    {
                        x.BindRepositoriesWithAttribute<AutoRepositoryAttribute>();
                        x.BindDbGeneratorType<IDbGenerator1>();
                        x.BeforeInsert += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "abc";
                            }
                        });
                        x.BeforeUpdate += new RepositoryEvent(entity =>
                        {
                            if (entity is GuidModel guidModel)
                            {
                                guidModel.Address = "ppp";
                            }
                        });
                    });
            });

            rootServiceProvider = services.BuildServiceProvider();
            serviceProvider = rootServiceProvider.CreateScope().ServiceProvider;
        }


        private void ChangeDb(DbType dbType)
        {
            switch (dbType)
            {
                case DbType.MySql:
                    InitMysqlService();
                    break;
                case DbType.Pgsql:
                    InitPgsqlService();
                    break;
                case DbType.Oracle:
                    InitOracleService();
                    break;
                case DbType.SqlServer:
                    InitSqlServerService();
                    break;
                case DbType.Sqlite:
                    var conn = $"Data Source=./{GetRandomName()}.db";
                    InitSqliteDatabase(conn);
                    InitSqliteServices(conn);
                    break;
            }
        }
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestInsertAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = GetRandomName(),
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder = await orderHeaderRepository.FirstOrDefaultAsync(x => x.OrderNo == orderHeader.OrderNo);
            Assert.Equal(dbOrder.Id, orderHeader.Id);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGetAllAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = GetRandomName(),
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrders = await orderHeaderRepository.GetAllAsync();
            Assert.True(dbOrders.Count > 0);
            Assert.True(dbOrders.Any(x => x.Id == orderHeader.Id));
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestSumAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).SumAsync(x => x.State);
            Assert.Equal(101, r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestMaxAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).MaxAsync(x => x.State);
            Assert.Equal(100, r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestMinAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).MinAsync(x => x.State);
            Assert.Equal(1, r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestAverageAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).AverageAsync(x => x.State);
            Assert.Equal(50, r1);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGetAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = GetRandomName(),
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder = await orderHeaderRepository.GetAsync(orderHeader.Id);
            Assert.Equal(dbOrder.OrderNo, orderHeader.OrderNo);
            Assert.Equal(dbOrder.State, orderHeader.State);
            Assert.True(TestUtils.CompareTwoDate(dbOrder.CreateTime, orderHeader.CreateTime));
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestStringLength(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var name = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = name,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder2 = await orderHeaderRepository.FirstOrDefaultAsync(x => x.Id == orderHeader.Id && x.OrderNo.Length > 0);

            var dbOrder = await orderHeaderRepository.FirstOrDefaultAsync(x => x.Id == orderHeader.Id && x.OrderNo.Length == name.Length);
            TestUtils.CompareTwoModel(dbOrder2, orderHeader);
            TestUtils.CompareTwoModel(dbOrder, orderHeader);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestOrderByFirstOrDefaultAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 2,
                CustomerId = 2
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var dbOrder = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).OrderBy(x => x.State)
                .FirstOrDefaultAsync();
            Assert.Equal(dbOrder.CustomerId, orderHeader.CustomerId);
            Assert.Equal(dbOrder.State, orderHeader.State);
            Assert.True(TestUtils.CompareTwoDate(dbOrder.CreateTime, orderHeader.CreateTime));

        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestUpdateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var guid = Guid.NewGuid();
            var dateNow = new DateTime(2023, 10, 24, 17, 0, 0, DateTimeKind.Local);
            var a = new NullableTable()
            {
                Int2 = 1,
                Bool2 = true,
                Byte2 = 1,
                DateTime2 = dateNow.AddMinutes(1),
                Decimal2 = 1m,
                Decimal3 = 1.1m,
                Double2 = 1.1,
                Float2 = (float)1.1,
                Guid2 = guid,
                Short2 = 1,
                TimeSpan2 = TimeSpan.FromHours(1),
                String2 = "sb",
                String3 = "sb",
                Long2 = 2
            };

            await nullableTableRepository.InsertAsync(a);
            var dbModel = await nullableTableRepository.FirstOrDefaultAsync(x => x.Guid2 == guid);
            Assert.NotNull(dbModel);
            var updateGuid = Guid.NewGuid();
            dbModel.Int2 = 2;
            dbModel.Bool2 = false;
            dbModel.Byte2 = 2;
            dbModel.DateTime2 = dateNow.AddMinutes(3);
            dbModel.Decimal2 = 2m;
            dbModel.Decimal3 = 2.2m;
            dbModel.Double2 = 2.2;
            dbModel.Float2 = (float)2.2;
            dbModel.Guid2 = updateGuid;
            dbModel.Short2 = 2;
            dbModel.TimeSpan2 = TimeSpan.FromHours(2);
            dbModel.String2 = "sb2";
            dbModel.String3 = "sb2";
            dbModel.Long2 = 2;
            await nullableTableRepository.UpdateAsync(dbModel);
            var dbModel2 = await nullableTableRepository.GetAsync(dbModel.Id);
            Assert.NotNull(dbModel2);
            Assert.Equal(dbModel2.Int2, 2);
            Assert.Equal(dbModel2.Bool2, false);
            Assert.Equal(dbModel2.Byte2, (byte)2);
            Assert.Equal(dbModel2.DateTime2, dateNow.AddMinutes(3));
            Assert.Equal(dbModel2.Decimal2, 2m);
            Assert.Equal(dbModel2.Decimal3, 2.2m);
            Assert.Equal(dbModel2.Double2, 2.2);
            Assert.Equal(dbModel2.Float2, (float)2.2);
            Assert.Equal(dbModel2.Guid2, updateGuid);
            Assert.Equal(dbModel2.Short2, (short)2);
            Assert.Equal(dbModel2.TimeSpan2, TimeSpan.FromHours(2));
            Assert.Equal(dbModel2.String2, "sb2");
            Assert.Equal(dbModel2.String3, "sb2");
            Assert.Equal(dbModel2.Long2, 2);
            Assert.Equal(dbModel2.Id, dbModel.Id);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestDeleteAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var guid = Guid.NewGuid();
            var dateNow = new DateTime(2023, 10, 24, 17, 0, 0);
            var a = new NullableTable()
            {
                Int2 = 1,
                Bool2 = true,
                Byte2 = 1,
                DateTime2 = dateNow.AddMinutes(1),
                Decimal2 = 1m,
                Decimal3 = 1.1m,
                Double2 = 1.1,
                Float2 = (float)1.1,
                Guid2 = guid,
                Short2 = 1,
                TimeSpan2 = TimeSpan.FromHours(1),
                String2 = "sb",
                String3 = "sb",
                Long2 = 2
            };

            await nullableTableRepository.InsertAsync(a);
            var dbModel = await nullableTableRepository.GetAsync(a.Id);
            Assert.NotNull(dbModel);
            await nullableTableRepository.DeleteAsync(a);
            var dbModel2 = await nullableTableRepository.GetAsync(a.Id);
            Assert.Null(dbModel2);
        }

        /// <summary>
        /// 测试带事务的快速批量插入
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFastBatchInsertWithDbTransactionAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var guid = Guid.NewGuid();
            var now = DateTime.Now;
            var now2 = now;
            var total = 20000;
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var unitOfWork = serviceProvider.GetService<IUnitOfWork1>();

            var nullableTableList = new List<NullableTable>();
            var name = GetRandomName();
            for (int i = 0; i < total; i++)
            {
                var a = new NullableTable()
                {
                    Int2 = 2,
                    Bool2 = true,
                    Byte2 = 1,
                    DateTime2 = now,
                    Decimal2 = 1m,
                    Decimal3 = 1.1m,
                    Double2 = 1.1,
                    Float2 = (float)1.1,
                    Guid2 = Guid.NewGuid(),
                    Id = 1,
                    Short2 = 1,
                    TimeSpan2 = TimeSpan.FromHours(1),
                    String2 = name,
                    String3 = "sb",
                    Long2 = 2,
                    Enum2 = Model.Enum2.y,
                    Int3 = 4
                };
                if (i == 0)
                {
                    a.Guid2 = guid;
                }
                nullableTableList.Add(a);
            }

            try
            {
                unitOfWork.BeginTransaction();
                await nullableTableRepository.FastBatchInsertAsync(nullableTableList);
                throw new Exception("test");
                unitOfWork.Commit();
            }
            catch (Exception e)
            {
                unitOfWork.RollBack();
            }
            var count = await nullableTableRepository.CountAsync(x => x.String2 == name);
            Assert.Equal(0, count);

            try
            {
                var sw = Stopwatch.StartNew();
                unitOfWork.BeginTransaction();
                await nullableTableRepository.FastBatchInsertAsync(nullableTableList);
                unitOfWork.Commit();
                sw.Stop();
                output.WriteLine(dbType.ToString() + ":" + sw.ElapsedMilliseconds);
            }
            catch (Exception e)
            {
                unitOfWork.RollBack();
            }

            var count2 = await nullableTableRepository.CountAsync(x => x.String2 == name);
            Assert.Equal(total, count2);
            var dbModel = await nullableTableRepository.FirstOrDefaultAsync(x => x.String2 == name && x.Guid2 == guid);
            TestUtils.CompareTwoModel(dbModel, nullableTableList[0], new List<string>() { "Id" });
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFirstOrDefaultByExpressionAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var guid = Guid.NewGuid();
            var dateNow = new DateTime(2023, 10, 24, 17, 0, 0);
            var dbModel = new NullableTable()
            {
                Int2 = 1,
                Bool2 = true,
                Byte2 = 1,
                DateTime2 = dateNow.AddMinutes(1),
                Decimal2 = 1m,
                Decimal3 = 1.1m,
                Double2 = 1.1,
                Float2 = (float)1.1,
                Guid2 = guid,
                Short2 = 1,
                TimeSpan2 = TimeSpan.FromHours(1),
                String2 = "sb",
                String3 = "sb",
                Long2 = 2
            };

            await nullableTableRepository.InsertAsync(dbModel);
            var dbModel12 = await nullableTableRepository.FirstOrDefaultAsync(x => x.Id == dbModel.Id
                && x.Int2 == dbModel.Int2
                && x.Bool2 == dbModel.Bool2
                && x.Byte2 == dbModel.Byte2
                && x.DateTime2 == dbModel.DateTime2
                && x.Decimal2 == dbModel.Decimal2
                && x.Decimal3 == dbModel.Decimal3
                && x.Float2 == dbModel.Float2
                && x.Guid2 == dbModel.Guid2
                && x.Short2 == dbModel.Short2
                && x.TimeSpan2 == dbModel.TimeSpan2
                && x.String2 == dbModel.String2
                && x.String3 == dbModel.String3
                && x.Long2 == dbModel.Long2
                && x.Double2 == dbModel.Double2);
            Assert.NotNull(dbModel12);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestDeleteByExpressionAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var guid = Guid.NewGuid();
            var dateNow = new DateTime(2023, 10, 24, 17, 0, 0);
            var a = new NullableTable()
            {
                Int2 = 1,
                Bool2 = true,
                Byte2 = 1,
                DateTime2 = dateNow.AddMinutes(1),
                Decimal2 = 1m,
                Decimal3 = 1.1m,
                Double2 = 1.1,
                Float2 = (float)1.1,
                Guid2 = guid,
                Short2 = 1,
                TimeSpan2 = TimeSpan.FromHours(1),
                String2 = "sb",
                String3 = "sb",
                Long2 = 2
            };

            await nullableTableRepository.InsertAsync(a);
            var dbModel = await nullableTableRepository.GetAsync(a.Id);

            Assert.NotNull(dbModel);

            var affectedRow = await nullableTableRepository.DeleteAsync(x => x.Id == dbModel.Id && x.Double2 == dbModel.Double2 && x.Float2 == dbModel.Float2);
            Assert.Equal(1, affectedRow);
            var dbModel2 = await nullableTableRepository.GetAsync(a.Id);
            Assert.Null(dbModel2);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestPageAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };

            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 2,
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var pageResult = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).ToPageAsync(new Pageable(1, 10));
            Assert.Equal(2, pageResult.TotalCount);
            Assert.Equal(1, pageResult.TotalPages);
            Assert.Equal(orderNo, pageResult.Data[0].OrderNo);
            Assert.Equal(orderNo, pageResult.Data[1].OrderNo);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestWhereToListAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };

            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 2,
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).ToListAsync();
            Assert.Equal(2, r1.Count);
            Assert.Equal(orderNo, r1[0].OrderNo);
            Assert.Equal(orderNo, r1[1].OrderNo);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestPage2Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };

            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 2,
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var pageResult = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).Skip(1).Take(1).ToPageAsync();
            Assert.Equal(2, pageResult.TotalCount);
            Assert.Equal(2, pageResult.TotalPages);
            Assert.Equal(orderNo, pageResult.Data[0].OrderNo);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestPageOrderByAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };

            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 2,
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var pageResult = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).OrderBy(x => x.CustomerId).ToPageAsync(new Pageable(1, 10));
            Assert.Equal(2, pageResult.TotalCount);
            Assert.Equal(1, pageResult.TotalPages);
            Assert.Equal(1, pageResult.Data[0].CustomerId);
            Assert.Equal(2, pageResult.Data[1].CustomerId);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestCountAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).CountAsync();
            Assert.Equal(1, r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestOrderByCountAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 1,
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).OrderBy(x => x.OrderNo).CountAsync();
            Assert.Equal(1, r1);
        }



        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestWhereConditionContainOtherMethod(DbType dbType)
        {

            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var nullableTableList = new List<NullableTable>();
            var dateNow = new DateTime(2023, 10, 24, 17, 0, 0);
            var name = GetRandomName();
            for (int i = 0; i < 5; i++)
            {
                var a = new NullableTable()
                {
                    Int2 = i,
                    Bool2 = true,
                    Byte2 = 1,
                    DateTime2 = dateNow.AddMinutes(i),
                    Decimal2 = 1m,
                    Decimal3 = 1.1m,
                    Double2 = 1.1,
                    Float2 = (float)1.1,
                    Guid2 = Guid.NewGuid(),
                    Short2 = 1,
                    TimeSpan2 = TimeSpan.FromHours(1),
                    String2 = name,
                    String3 = "sb",
                    Long2 = 2
                };

                nullableTableList.Add(a);
            }

            await nullableTableRepository.InsertAsync(nullableTableList);

            var result = await nullableTableRepository.Where(it => it.String2 == TestWhereConditionContainStringMethodItem(name) && it.DateTime2 >= dateNow.AddMinutes(3)).ToListAsync();
            Assert.Equal(2, result.Count);

            var result2 = await nullableTableRepository.Where(it => it.String2 == TestWhereConditionContainStringMethodItem(name) && it.DateTime2 >= TestWhereConditionContainDateTimeMethodItem(dateNow)).ToListAsync();
            Assert.Equal(2, result2.Count);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestWhereConditionHaveNullableValue(DbType dbType)
        {

            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var nullableTableList = new List<NullableTable>();
            var name = GetRandomName();
            for (int i = 0; i < 5; i++)
            {
                var a = new NullableTable()
                {
                    Int2 = i,
                    Bool2 = true,
                    Byte2 = 1,
                    DateTime2 = DateTime.Now,
                    Decimal2 = 1m,
                    Decimal3 = 1.1m,
                    Double2 = 1.1,
                    Float2 = (float)1.1,
                    Guid2 = Guid.NewGuid(),
                    Short2 = 1,
                    TimeSpan2 = TimeSpan.FromHours(1),
                    String2 = name,
                    String3 = "sb",
                    Long2 = 2,
                    Enum2 = Model.Enum2.y,
                    Int3 = 4
                };

                nullableTableList.Add(a);
            }

            await nullableTableRepository.InsertAsync(nullableTableList);
            var list = new List<int>() { 1, 11, 111 };
            var result = await nullableTableRepository.Where(it => it.String2 == TestWhereConditionContainStringMethodItem(name) && list.Contains(it.Int2.Value)).ToListAsync();
            Assert.Equal(1, result.Count);
            Assert.Equal(1, result[0].Int2);
            var result2 = await nullableTableRepository.Where(it => it.String2 == TestWhereConditionContainStringMethodItem(name) && it.Int2.Value == new { value = 2 }.value).ToListAsync();
            Assert.Equal(1, result2.Count);
            Assert.Equal(2, result2[0].Int2);
        }

        /// <summary>
        /// 测试where条件中右边的值为dto的属性，并且同时测试从list里获取索引为0或者1的值
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestParameterWithListPropertyDtoAndGetItem(DbType dbType)
        {

            ChangeDb(dbType);
            var addressRepository = serviceProvider.GetService<IAddressRepository>();

            var baseTime = new DateTime(2023, 10, 24, 17, 0, 0);
            var date1 = baseTime.AddMinutes(-10);
            var date2 = baseTime.AddMinutes(-5);
            var date3 = baseTime.AddMinutes(-7);
            var date4 = baseTime.AddMinutes(-12);
            var city = GetRandomName();
            var address1 = new Address()
            {
                CustomerId = 1,
                City = city,
                CreateOn = date3
            };
            var address2 = new Address()
            {
                CustomerId = 2,
                City = city,
                CreateOn = date4
            };

            await addressRepository.InsertAsync(address1);
            await addressRepository.InsertAsync(address2);

            var p = new ParameterWithListPropertyDto()
            {
                DateTimes = new List<DateTime>() { date1, date2 }
            };

            var addressList = await addressRepository.Where(it => it.City == city && it.CreateOn > p.DateTimes[0] && it.CreateOn < p.DateTimes[1]).ToListAsync();

            Assert.Equal(1, addressList.Count);
            Assert.True(TestUtils.CompareTwoDate(date3, addressList[0].CreateOn));
            Assert.Equal(city, addressList[0].City);
        }

        /// <summary>
        ///测试插入实体和更新实体前的自定义函数
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestBeforeInsertAndUpdateEvent(DbType dbType)
        {

            ChangeDb(dbType);
            var guidModelRepository = serviceProvider.GetService<IGuidModelRepository>();
            var dbGenerator1 = serviceProvider.GetService<IDbGenerator1>();
            //dbGenerator1.GenerateSql(new List<Type>() { typeof(GuidModel) });
            var id = Guid.NewGuid();
            var guidModel = new GuidModel()
            {
                Id = id,
                Name = "sb"
            };
            await guidModelRepository.InsertAsync(guidModel);
            Assert.Equal("abc", guidModel.Address);
            guidModel.Name = "ccd";
            await guidModelRepository.UpdateAsync(guidModel);
            Assert.Equal("ppp", guidModel.Address);

            id = Guid.NewGuid();
            var guidModel2 = new GuidModel()
            {
                Id = id,
                Name = "sb"
            };
            await guidModelRepository.InsertAsync(guidModel2);
            Assert.Equal("abc", guidModel2.Address);
            guidModel2.Name = "ccd";
            await guidModelRepository.UpdateAsync(guidModel2);
            Assert.Equal("ppp", guidModel2.Address);
        }


        /// <summary>
        ///测试id类型为guid的model的增删改查
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestModelUseGuidAsId(DbType dbType)
        {
            ChangeDb(dbType);
            var guidModelRepository = serviceProvider.GetService<IGuidModelRepository>();
            var unitOfWork = serviceProvider.GetService<IUnitOfWork1>();
            var id = Guid.NewGuid();
            var guidModel = new GuidModel()
            {
                Id = id,
                Name = "sb"
            };
            await guidModelRepository.InsertAsync(guidModel);
            var dbGuidModel = await guidModelRepository.GetAsync(id);
            Assert.Equal(guidModel, dbGuidModel);
            var dbGuidModel2 = await guidModelRepository.FirstOrDefaultAsync(it => it.Id == id);
            Assert.Equal(guidModel, dbGuidModel2);
            dbGuidModel2.Name = "sb2";
            await guidModelRepository.UpdateAsync(dbGuidModel2);
            var dbGuidModel3 = await guidModelRepository.Where(it => it.Name == "sb2").ToListAsync();
            Assert.Equal(id, dbGuidModel3.FirstOrDefault()?.Id);
            await guidModelRepository.DeleteAsync(dbGuidModel3.FirstOrDefault());
            var nullDbGuidModel = await guidModelRepository.GetAsync(id);
            Assert.Null(nullDbGuidModel);
        }


        /// <summary>
        ///测试根据实体类创建数据库表和进行插入查询对照
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestCreateTableFromEntityAndCrud(DbType dbType)
        {
            ChangeDb(dbType);
            var dbGenerator = serviceProvider.GetService<IDbGenerator1>();
            var nullableTable2Repository = serviceProvider.GetService<INullableTable2Repository>();
            var sqls = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable2) });
            foreach (var sql in sqls)
            {
                dbGenerator.ExecuteGenerateSql(sql);
            }

            var now = DateTime.Now;
            var name = GetRandomName();
            var entity = new NullableTable2()
            {
                Bool2 = true,
                Byte2 = 1,
                DateTime2 = now,
                Decimal2 = 1,
                Decimal3 = 1,
                Double2 = 1,
                Float2 = 1,
                Guid2 = Guid.NewGuid(),
                Int2 = 1,
                Long2 = 1,
                Short2 = 1,
                String2 = name,
                String3 = "sb",
                TimeSpan2 = TimeSpan.FromHours(1)
            };
            await nullableTable2Repository.InsertAsync(entity);

            var dbEntity = await nullableTable2Repository.FirstOrDefaultAsync(it => it.String2 == name);

            CompareTwoNullable(entity, dbEntity);
            var name2 = GetRandomName();
            var entity2 = new NullableTable2()
            {
                Bool2 = null,
                Byte2 = null,
                DateTime2 = null,
                Decimal2 = null,
                Decimal3 = null,
                Double2 = null,
                Float2 = null,
                Guid2 = null,
                Int2 = null,
                Long2 = null,
                Short2 = null,
                String2 = name2,
                String3 = null,
                TimeSpan2 = null
            };
            await nullableTable2Repository.InsertAsync(entity2);

            var dbEntity2 = await nullableTable2Repository.FirstOrDefaultAsync(it => it.String2 == name2);

            CompareTwoNullable(entity2, dbEntity2);
        }



        /// <summary>
        ///测试表名字段名映射
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestTableColumnMap(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var tableColumnMapRepository = serviceProvider.GetService<ITableColumnMapRepository>();
            var name = GetRandomName();
            await customerRepository.InsertAsync(new Customer() { Name = name });
            var customer = await tableColumnMapRepository.FirstOrDefaultAsync(it => it.CustomerName == name);
            Assert.NotNull(customer);
            Assert.Equal(name, customer.CustomerName);
        }

        /// <summary>
        ///测试根据数据库表生成c#类
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGenerateCsharpClassByDatabaseInfo(DbType dbType)
        {
            ChangeDb(dbType);
            var dbGenerator = serviceProvider.GetService<IDbGenerator1>();

            var result = dbGenerator.GenerateCsharpClass(new List<string>() { "Customer", "NullableTable", "NotNullableTable" }, "abc");
            Assert.Equal(3, result.Count);

            if (dbType == DbType.SqlServer)
            {
                var sb = new StringBuilder();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"Customer\")]");
                sb.AppendLine("   public class Customer");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      [Column(\"Name\")]");
                sb.AppendLine("      public string Name { get; set; }");
                sb.AppendLine("      [Column(\"Age\")]");
                sb.AppendLine("      public int Age { get; set; }");
                sb.AppendLine("      [Column(\"CustomerNo\")]");
                sb.AppendLine("      public string CustomerNo { get; set; }");
                sb.AppendLine("      [Column(\"TotalConsumptionAmount\")]");
                sb.AppendLine("      public decimal TotalConsumptionAmount { get; set; }");
                sb.AppendLine("      [Column(\"BirthDay\")]");
                sb.AppendLine("      public DateTime? BirthDay { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NullableTable\")]");
                sb.AppendLine("   public class NullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int? Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long? Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float? Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double? Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal? Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal? Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public Guid? Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short? Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime? DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool? Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan? TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public byte? Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("      [Column(\"Enum2\")]");
                sb.AppendLine("      public int? Enum2 { get; set; }");
                sb.AppendLine("      [Column(\"TestInt3\")]");
                sb.AppendLine("      public int? TestInt3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NotNullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NotNullableTable\")]");
                sb.AppendLine("   public class NotNullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public Guid Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public byte Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[2]);
            }
            else if ((dbType == DbType.MySql))
            {
                var sb = new StringBuilder();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"Customer\")]");
                sb.AppendLine("   public class Customer");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      [Column(\"Name\")]");
                sb.AppendLine("      public string Name { get; set; }");
                sb.AppendLine("      [Column(\"Age\")]");
                sb.AppendLine("      public int Age { get; set; }");
                sb.AppendLine("      [Column(\"CustomerNo\")]");
                sb.AppendLine("      public string CustomerNo { get; set; }");
                sb.AppendLine("      [Column(\"TotalConsumptionAmount\")]");
                sb.AppendLine("      public decimal TotalConsumptionAmount { get; set; }");
                sb.AppendLine("      [Column(\"BirthDay\")]");
                sb.AppendLine("      public DateTime? BirthDay { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NullableTable\")]");
                sb.AppendLine("   public class NullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int? Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long? Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float? Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double? Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal? Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal? Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public string Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short? Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime? DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool? Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan? TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public byte? Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("      [Column(\"Enum2\")]");
                sb.AppendLine("      public int? Enum2 { get; set; }");
                sb.AppendLine("      [Column(\"TestInt3\")]");
                sb.AppendLine("      public int? TestInt3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NotNullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NotNullableTable\")]");
                sb.AppendLine("   public class NotNullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public string Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public byte Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[2]);
            }
            else if (dbType == DbType.Oracle)
            {
                var sb = new StringBuilder();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"CUSTOMER\")]");
                sb.AppendLine("   public class CUSTOMER");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [Column(\"ID\")]");
                sb.AppendLine("      public int ID { get; set; }");
                sb.AppendLine("      [Column(\"NAME\")]");
                sb.AppendLine("      public string NAME { get; set; }");
                sb.AppendLine("      [Column(\"AGE\")]");
                sb.AppendLine("      public int AGE { get; set; }");
                sb.AppendLine("      [Column(\"CUSTOMERNO\")]");
                sb.AppendLine("      public string CUSTOMERNO { get; set; }");
                sb.AppendLine("      [Column(\"TOTALCONSUMPTIONAMOUNT\")]");
                sb.AppendLine("      public decimal TOTALCONSUMPTIONAMOUNT { get; set; }");
                sb.AppendLine("      [Column(\"BIRTHDAY\")]");
                sb.AppendLine("      public DateTime? BIRTHDAY { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NULLABLETABLE\")]");
                sb.AppendLine("   public class NULLABLETABLE");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [Column(\"ID\")]");
                sb.AppendLine("      public int ID { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"INT2\")]");
                sb.AppendLine("      public int? INT2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"LONG2\")]");
                sb.AppendLine("      public long? LONG2 { get; set; }");
                sb.AppendLine("      [Column(\"FLOAT2\")]");
                sb.AppendLine("      public float? FLOAT2 { get; set; }");
                sb.AppendLine("      [Column(\"DOUBLE2\")]");
                sb.AppendLine("      public double? DOUBLE2 { get; set; }");
                sb.AppendLine("      [Column(\"DECIMAL2\")]");
                sb.AppendLine("      public decimal? DECIMAL2 { get; set; }");
                sb.AppendLine("      [Column(\"DECIMAL3\")]");
                sb.AppendLine("      public decimal? DECIMAL3 { get; set; }");
                sb.AppendLine("      [Column(\"GUID2\")]");
                sb.AppendLine("      public Guid? GUID2 { get; set; }");
                sb.AppendLine("      [Column(\"SHORT2\")]");
                sb.AppendLine("      public short? SHORT2 { get; set; }");
                sb.AppendLine("      [Column(\"DATETIME2\")]");
                sb.AppendLine("      public DateTime? DATETIME2 { get; set; }");
                sb.AppendLine("      [Column(\"BOOL2\")]");
                sb.AppendLine("      public bool? BOOL2 { get; set; }");
                sb.AppendLine("      [Column(\"TIMESPAN2\")]");
                sb.AppendLine("      public TimeSpan? TIMESPAN2 { get; set; }");
                sb.AppendLine("      [Column(\"BYTE2\")]");
                sb.AppendLine("      public byte? BYTE2 { get; set; }");
                sb.AppendLine("      [Column(\"STRING2\")]");
                sb.AppendLine("      public string STRING2 { get; set; }");
                sb.AppendLine("      [Column(\"STRING3\")]");
                sb.AppendLine("      public string STRING3 { get; set; }");
                sb.AppendLine("      [Column(\"ENUM2\")]");
                sb.AppendLine("      public int? ENUM2 { get; set; }");
                sb.AppendLine("      [Column(\"TESTINT3\")]");
                sb.AppendLine("      public int? TESTINT3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NotNullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NOTNULLABLETABLE\")]");
                sb.AppendLine("   public class NOTNULLABLETABLE");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [Column(\"ID\")]");
                sb.AppendLine("      public int ID { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"INT2\")]");
                sb.AppendLine("      public int INT2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"LONG2\")]");
                sb.AppendLine("      public long LONG2 { get; set; }");
                sb.AppendLine("      [Column(\"FLOAT2\")]");
                sb.AppendLine("      public float FLOAT2 { get; set; }");
                sb.AppendLine("      [Column(\"DOUBLE2\")]");
                sb.AppendLine("      public double DOUBLE2 { get; set; }");
                sb.AppendLine("      [Column(\"DECIMAL2\")]");
                sb.AppendLine("      public decimal DECIMAL2 { get; set; }");
                sb.AppendLine("      [Column(\"DECIMAL3\")]");
                sb.AppendLine("      public decimal DECIMAL3 { get; set; }");
                sb.AppendLine("      [Column(\"GUID2\")]");
                sb.AppendLine("      public Guid GUID2 { get; set; }");
                sb.AppendLine("      [Column(\"SHORT2\")]");
                sb.AppendLine("      public short SHORT2 { get; set; }");
                sb.AppendLine("      [Column(\"DATETIME2\")]");
                sb.AppendLine("      public DateTime DATETIME2 { get; set; }");
                sb.AppendLine("      [Column(\"BOOL2\")]");
                sb.AppendLine("      public bool BOOL2 { get; set; }");
                sb.AppendLine("      [Column(\"TIMESPAN2\")]");
                sb.AppendLine("      public TimeSpan TIMESPAN2 { get; set; }");
                sb.AppendLine("      [Column(\"BYTE2\")]");
                sb.AppendLine("      public byte BYTE2 { get; set; }");
                sb.AppendLine("      [Column(\"STRING2\")]");
                sb.AppendLine("      public string STRING2 { get; set; }");
                sb.AppendLine("      [Column(\"STRING3\")]");
                sb.AppendLine("      public string STRING3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[2]);

            }
            else if (dbType == DbType.Sqlite)
            {
                var sb = new StringBuilder();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"Customer\")]");
                sb.AppendLine("   public class Customer");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public long Id { get; set; }");
                sb.AppendLine("      [Column(\"Name\")]");
                sb.AppendLine("      public string Name { get; set; }");
                sb.AppendLine("      [Column(\"Age\")]");
                sb.AppendLine("      public long Age { get; set; }");
                sb.AppendLine("      [Column(\"CustomerNo\")]");
                sb.AppendLine("      public string CustomerNo { get; set; }");
                sb.AppendLine("      [Column(\"TotalConsumptionAmount\")]");
                sb.AppendLine("      public string TotalConsumptionAmount { get; set; }");
                sb.AppendLine("      [Column(\"BirthDay\")]");
                sb.AppendLine("      public string BirthDay { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"NullableTable\")]");
                sb.AppendLine("   public class NullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public long Id { get; set; }");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public long? Int2 { get; set; }");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long? Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public double? Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double? Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public string Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public string Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public string Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public long? Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public string DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public long? Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public string TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public long? Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("      [Column(\"Enum2\")]");
                sb.AppendLine("      public long? Enum2 { get; set; }");
                sb.AppendLine("      [Column(\"TestInt3\")]");
                sb.AppendLine("      public long? TestInt3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"NotNullableTable\")]");
                sb.AppendLine("   public class NotNullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public long Id { get; set; }");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public long Int2 { get; set; }");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public double Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public string Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public string Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public string Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public long Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public string DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public long Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public string TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public long Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[2]);
            }
            else if (dbType == DbType.Pgsql)
            {
                var sb = new StringBuilder();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   [Table(\"Customer\")]");
                sb.AppendLine("   public class Customer");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      [Column(\"Name\")]");
                sb.AppendLine("      public string Name { get; set; }");
                sb.AppendLine("      [Column(\"Age\")]");
                sb.AppendLine("      public int Age { get; set; }");
                sb.AppendLine("      [Column(\"CustomerNo\")]");
                sb.AppendLine("      public string CustomerNo { get; set; }");
                sb.AppendLine("      [Column(\"TotalConsumptionAmount\")]");
                sb.AppendLine("      public decimal TotalConsumptionAmount { get; set; }");
                sb.AppendLine("      [Column(\"BirthDay\")]");
                sb.AppendLine("      public DateTime? BirthDay { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NullableTable\")]");
                sb.AppendLine("   public class NullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int? Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long? Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float? Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double? Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal? Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal? Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public Guid? Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short? Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime? DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool? Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan? TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public short? Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("      [Column(\"Enum2\")]");
                sb.AppendLine("      public int? Enum2 { get; set; }");
                sb.AppendLine("      [Column(\"TestInt3\")]");
                sb.AppendLine("      public int? TestInt3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1]);

                sb.Clear();
                sb.AppendLine("using System;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations;");
                sb.AppendLine("using System.ComponentModel.DataAnnotations.Schema;");
                sb.AppendLine("namespace abc");
                sb.AppendLine("{");
                sb.AppendLine("   /// <summary>");
                sb.AppendLine("   ///NotNullableTable");
                sb.AppendLine("   /// </summary>");
                sb.AppendLine("   [Table(\"NotNullableTable\")]");
                sb.AppendLine("   public class NotNullableTable");
                sb.AppendLine("   {");
                sb.AppendLine("      [Key]");
                sb.AppendLine("      [DatabaseGenerated(DatabaseGeneratedOption.Identity)]");
                sb.AppendLine("      [Column(\"Id\")]");
                sb.AppendLine("      public int Id { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Int2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Int2\")]");
                sb.AppendLine("      public int Int2 { get; set; }");
                sb.AppendLine("      /// <summary>");
                sb.AppendLine("      ///Long2");
                sb.AppendLine("      /// </summary>");
                sb.AppendLine("      [Column(\"Long2\")]");
                sb.AppendLine("      public long Long2 { get; set; }");
                sb.AppendLine("      [Column(\"Float2\")]");
                sb.AppendLine("      public float Float2 { get; set; }");
                sb.AppendLine("      [Column(\"Double2\")]");
                sb.AppendLine("      public double Double2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal2\")]");
                sb.AppendLine("      public decimal Decimal2 { get; set; }");
                sb.AppendLine("      [Column(\"Decimal3\")]");
                sb.AppendLine("      public decimal Decimal3 { get; set; }");
                sb.AppendLine("      [Column(\"Guid2\")]");
                sb.AppendLine("      public Guid Guid2 { get; set; }");
                sb.AppendLine("      [Column(\"Short2\")]");
                sb.AppendLine("      public short Short2 { get; set; }");
                sb.AppendLine("      [Column(\"DateTime2\")]");
                sb.AppendLine("      public DateTime DateTime2 { get; set; }");
                sb.AppendLine("      [Column(\"Bool2\")]");
                sb.AppendLine("      public bool Bool2 { get; set; }");
                sb.AppendLine("      [Column(\"TimeSpan2\")]");
                sb.AppendLine("      public TimeSpan TimeSpan2 { get; set; }");
                sb.AppendLine("      [Column(\"Byte2\")]");
                sb.AppendLine("      public short Byte2 { get; set; }");
                sb.AppendLine("      [Column(\"String2\")]");
                sb.AppendLine("      public string String2 { get; set; }");
                sb.AppendLine("      [Column(\"String3\")]");
                sb.AppendLine("      public string String3 { get; set; }");
                sb.AppendLine("   }");
                sb.AppendLine("}");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[2]);
            }
        }

        /// <summary>
        ///测试根据c#类生成数据库表
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGenerateDatabaseTableByCsharpClass(DbType dbType)
        {
            ChangeDb(dbType);
            var dbGenerator = serviceProvider.GetService<IDbGenerator1>();
            var result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable2), typeof(NotNullableTable2) }, isForce: true);
            Assert.Equal(2, result.Count());

            if (dbType == DbType.MySql)
            {
                var sb = new StringBuilder();
                sb.AppendLine("CREATE TABLE test.`NullableTable2` (");
                sb.AppendLine("    `Id` int NOT NULL AUTO_INCREMENT,");
                sb.AppendLine("    `Int2` int NULL,");
                sb.AppendLine("    `Long2` bigint NULL,");
                sb.AppendLine("    `Float2` float NULL,");
                sb.AppendLine("    `Double2` double NULL,");
                sb.AppendLine("    `Decimal2` decimal(18,2) NULL,");
                sb.AppendLine("    `Decimal3` decimal(20,4) NULL,");
                sb.AppendLine("    `Guid2` char(36) NULL,");
                sb.AppendLine("    `Short2` smallint NULL,");
                sb.AppendLine("    `DateTime2` datetime NULL,");
                sb.AppendLine("    `Bool2` tinyint(1) NULL,");
                sb.AppendLine("    `TimeSpan2` time NULL,");
                sb.AppendLine("    `Byte2` tinyint unsigned NULL,");
                sb.AppendLine("    `String2` varchar(100) NULL,");
                sb.AppendLine("    `String3` varchar(50) NULL,");
                sb.AppendLine("    `Enum2` int NULL,");
                sb.AppendLine("    `TestInt3` int NULL,");
                sb.AppendLine("    PRIMARY KEY (`Id`)");
                sb.AppendLine(")");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

                Assert.Equal(4, result[0].Descriptions.Count);
                Assert.Equal("ALTER TABLE test.`NullableTable2` COMMENT = 'NullableTable2'", result[0].Descriptions[0]);
                Assert.Equal("ALTER TABLE test.`NullableTable2` MODIFY `Int2` int NULL COMMENT 'Int2'", result[0].Descriptions[1]);
                Assert.Equal("ALTER TABLE test.`NullableTable2` MODIFY `Long2` bigint NULL COMMENT 'Long2'", result[0].Descriptions[2]);
                Assert.Equal("ALTER TABLE test.`NullableTable2` MODIFY `TestInt3` int NULL COMMENT 'Int2'", result[0].Descriptions[3]);

                sb.Clear();
                sb.AppendLine("CREATE TABLE test.`NotNullableTable2` (");
                sb.AppendLine("    `Id` int NOT NULL AUTO_INCREMENT,");
                sb.AppendLine("    `Int2` int NOT NULL,");
                sb.AppendLine("    `Long2` bigint NOT NULL,");
                sb.AppendLine("    `Float2` float NOT NULL,");
                sb.AppendLine("    `Double2` double NOT NULL,");
                sb.AppendLine("    `Decimal2` decimal(18,2) NOT NULL,");
                sb.AppendLine("    `Decimal3` decimal(20,4) NOT NULL,");
                sb.AppendLine("    `Guid2` char(36) NOT NULL,");
                sb.AppendLine("    `Short2` smallint NOT NULL,");
                sb.AppendLine("    `DateTime2` datetime NOT NULL,");
                sb.AppendLine("    `Bool2` tinyint(1) NOT NULL,");
                sb.AppendLine("    `TimeSpan2` time NOT NULL,");
                sb.AppendLine("    `Byte2` tinyint unsigned NOT NULL,");
                sb.AppendLine("    `String2` varchar(100) NOT NULL,");
                sb.AppendLine("    `String3` varchar(50) NOT NULL,");
                sb.AppendLine("    PRIMARY KEY (`Id`)");
                sb.AppendLine(")");

                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1].Body);

                sb.Clear();
                result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable3) });
                Assert.Equal(1, result.Count());
                Assert.Equal(1, result[0].Descriptions.Count);
                Assert.Equal("ALTER TABLE test.`NullableTable` MODIFY `int3` int NULL COMMENT 'test add column'", result[0].Descriptions[0]);
                Assert.Equal(1, result[0].FieldModifySqls.Count);
                Assert.Equal("ALTER TABLE test.`NullableTable` ADD `int3` int NULL", result[0].FieldModifySqls[0]);

                result = dbGenerator.GenerateSql(new List<Type>() { typeof(SpecifiedMapTestTable) });
                Assert.Equal(1, result.Count());
                sb.Clear();
                sb.AppendLine("CREATE TABLE test.`SpecifiedMapTestTable` (");
                sb.AppendLine("    `NormalTxt` varchar(50) NULL,");
                sb.AppendLine("    `SpecifiedTxt` text NULL");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

            }
            else if (dbType == DbType.SqlServer)
            {
                var sb = new StringBuilder();
                sb.AppendLine("CREATE TABLE dbo.[NullableTable2] (");
                sb.AppendLine("    [Id] int IDENTITY(1,1) NOT NULL,");
                sb.AppendLine("    [Int2] int NULL,");
                sb.AppendLine("    [Long2] bigint NULL,");
                sb.AppendLine("    [Float2] real NULL,");
                sb.AppendLine("    [Double2] float NULL,");
                sb.AppendLine("    [Decimal2] decimal(18,2) NULL,");
                sb.AppendLine("    [Decimal3] decimal(20,4) NULL,");
                sb.AppendLine("    [Guid2] uniqueidentifier NULL,");
                sb.AppendLine("    [Short2] smallint NULL,");
                sb.AppendLine("    [DateTime2] datetime2 NULL,");
                sb.AppendLine("    [Bool2] bit NULL,");
                sb.AppendLine("    [TimeSpan2] time NULL,");
                sb.AppendLine("    [Byte2] tinyint NULL,");
                sb.AppendLine("    [String2] nvarchar(100) NULL,");
                sb.AppendLine("    [String3] nvarchar(50) NULL,");
                sb.AppendLine("    [Enum2] int NULL,");
                sb.AppendLine("    [TestInt3] int NULL,");
                sb.AppendLine("    CONSTRAINT PK_NullableTable2 PRIMARY KEY (Id)");
                sb.AppendLine(")");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

                Assert.Equal(4, result[0].Descriptions.Count);
                Assert.Equal("EXEC sp_addextendedproperty 'MS_Description', N'NullableTable2', 'schema', N'dbo', 'table', N'NullableTable2'", result[0].Descriptions[0]);
                Assert.Equal("EXEC sp_addextendedproperty 'MS_Description', N'Int2', 'schema', N'dbo', 'table', N'NullableTable2', 'column', N'Int2'", result[0].Descriptions[1]);
                Assert.Equal("EXEC sp_addextendedproperty 'MS_Description', N'Long2', 'schema', N'dbo', 'table', N'NullableTable2', 'column', N'Long2'", result[0].Descriptions[2]);
                Assert.Equal("EXEC sp_addextendedproperty 'MS_Description', N'Int2', 'schema', N'dbo', 'table', N'NullableTable2', 'column', N'TestInt3'", result[0].Descriptions[3]);

                sb.Clear();
                sb.AppendLine("CREATE TABLE dbo.[NotNullableTable2] (");
                sb.AppendLine("    [Id] int IDENTITY(1,1) NOT NULL,");
                sb.AppendLine("    [Int2] int NOT NULL,");
                sb.AppendLine("    [Long2] bigint NOT NULL,");
                sb.AppendLine("    [Float2] real NOT NULL,");
                sb.AppendLine("    [Double2] float NOT NULL,");
                sb.AppendLine("    [Decimal2] decimal(18,2) NOT NULL,");
                sb.AppendLine("    [Decimal3] decimal(20,4) NOT NULL,");
                sb.AppendLine("    [Guid2] uniqueidentifier NOT NULL,");
                sb.AppendLine("    [Short2] smallint NOT NULL,");
                sb.AppendLine("    [DateTime2] datetime2 NOT NULL,");
                sb.AppendLine("    [Bool2] bit NOT NULL,");
                sb.AppendLine("    [TimeSpan2] time NOT NULL,");
                sb.AppendLine("    [Byte2] tinyint NOT NULL,");
                sb.AppendLine("    [String2] nvarchar(100) NOT NULL,");
                sb.AppendLine("    [String3] nvarchar(50) NOT NULL,");
                sb.AppendLine("    CONSTRAINT PK_NotNullableTable2 PRIMARY KEY (Id)");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1].Body);

                sb.Clear();
                result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable3) });
                Assert.Equal(1, result.Count());
                Assert.Equal(1, result[0].Descriptions.Count);
                Assert.Equal("EXEC sp_addextendedproperty 'MS_Description', N'test add column', 'schema', N'dbo', 'table', N'NullableTable', 'column', N'int3'", result[0].Descriptions[0]);
                Assert.Equal(1, result[0].FieldModifySqls.Count);
                Assert.Equal("ALTER TABLE dbo.[NullableTable] ADD [int3] int NULL", result[0].FieldModifySqls[0]);

                result = dbGenerator.GenerateSql(new List<Type>() { typeof(SpecifiedMapTestTable) });
                Assert.Equal(1, result.Count());
                sb.Clear();
                sb.AppendLine("CREATE TABLE dbo.[SpecifiedMapTestTable] (");
                sb.AppendLine("    [NormalTxt] nvarchar(50) NULL,");
                sb.AppendLine("    [SpecifiedTxt] text NULL");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);
            }
            else if (dbType == DbType.Oracle)
            {
                var sb = new StringBuilder();
                sb.AppendLine("CREATE TABLE TEST.\"NULLABLETABLE2\" (");
                sb.AppendLine("    \"ID\" NUMBER(10,0) GENERATED BY DEFAULT ON NULL AS IDENTITY MINVALUE 1 MAXVALUE 9999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER  NOCYCLE  NOKEEP  NOSCALE NOT NULL,");
                sb.AppendLine("    \"INT2\" NUMBER(10,0),");
                sb.AppendLine("    \"LONG2\" NUMBER(19,0),");
                sb.AppendLine("    \"FLOAT2\" BINARY_FLOAT,");
                sb.AppendLine("    \"DOUBLE2\" BINARY_DOUBLE,");
                sb.AppendLine("    \"DECIMAL2\" NUMBER(18,2),");
                sb.AppendLine("    \"DECIMAL3\" NUMBER(20,4),");
                sb.AppendLine("    \"GUID2\" RAW(16),");
                sb.AppendLine("    \"SHORT2\" NUMBER(5,0),");
                sb.AppendLine("    \"DATETIME2\" TIMESTAMP(7),");
                sb.AppendLine("    \"BOOL2\" NUMBER(1,0),");
                sb.AppendLine("    \"TIMESPAN2\" INTERVAL DAY(8) TO SECOND(7),");
                sb.AppendLine("    \"BYTE2\" NUMBER(3,0),");
                sb.AppendLine("    \"STRING2\" NVARCHAR2(100),");
                sb.AppendLine("    \"STRING3\" NVARCHAR2(50),");
                sb.AppendLine("    \"ENUM2\" NUMBER(18,2),");
                sb.AppendLine("    \"TESTINT3\" NUMBER(10,0),");
                sb.AppendLine("    CONSTRAINT \"PK_NULLABLETABLE2\" PRIMARY KEY (\"ID\")");
                sb.AppendLine(")");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

                Assert.Equal(4, result[0].Descriptions.Count);
                Assert.Equal("COMMENT ON TABLE TEST.\"NULLABLETABLE2\" IS 'NullableTable2'", result[0].Descriptions[0]);
                Assert.Equal("COMMENT ON COLUMN TEST.\"NULLABLETABLE2\".\"INT2\" IS 'Int2'", result[0].Descriptions[1]);
                Assert.Equal("COMMENT ON COLUMN TEST.\"NULLABLETABLE2\".\"LONG2\" IS 'Long2'", result[0].Descriptions[2]);
                Assert.Equal("COMMENT ON COLUMN TEST.\"NULLABLETABLE2\".\"TESTINT3\" IS 'Int2'", result[0].Descriptions[3]);

                sb.Clear();
                sb.AppendLine("CREATE TABLE TEST.\"NOTNULLABLETABLE2\" (");
                sb.AppendLine("    \"ID\" NUMBER(10,0) GENERATED BY DEFAULT ON NULL AS IDENTITY MINVALUE 1 MAXVALUE 9999999999999999999999999999 INCREMENT BY 1 START WITH 1 CACHE 20 NOORDER  NOCYCLE  NOKEEP  NOSCALE NOT NULL,");
                sb.AppendLine("    \"INT2\" NUMBER(10,0) NOT NULL,");
                sb.AppendLine("    \"LONG2\" NUMBER(19,0) NOT NULL,");
                sb.AppendLine("    \"FLOAT2\" BINARY_FLOAT NOT NULL,");
                sb.AppendLine("    \"DOUBLE2\" BINARY_DOUBLE NOT NULL,");
                sb.AppendLine("    \"DECIMAL2\" NUMBER(18,2) NOT NULL,");
                sb.AppendLine("    \"DECIMAL3\" NUMBER(20,4) NOT NULL,");
                sb.AppendLine("    \"GUID2\" RAW(16) NOT NULL,");
                sb.AppendLine("    \"SHORT2\" NUMBER(5,0) NOT NULL,");
                sb.AppendLine("    \"DATETIME2\" TIMESTAMP(7) NOT NULL,");
                sb.AppendLine("    \"BOOL2\" NUMBER(1,0) NOT NULL,");
                sb.AppendLine("    \"TIMESPAN2\" INTERVAL DAY(8) TO SECOND(7) NOT NULL,");
                sb.AppendLine("    \"BYTE2\" NUMBER(3,0) NOT NULL,");
                sb.AppendLine("    \"STRING2\" NVARCHAR2(100) NOT NULL,");
                sb.AppendLine("    \"STRING3\" NVARCHAR2(50) NOT NULL,");
                sb.AppendLine("    CONSTRAINT \"PK_NOTNULLABLETABLE2\" PRIMARY KEY (\"ID\")");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1].Body);

                sb.Clear();
                result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable3) });
                Assert.Equal(1, result.Count());
                Assert.Equal(1, result[0].Descriptions.Count);
                Assert.Equal("COMMENT ON COLUMN TEST.\"NULLABLETABLE\".\"INT3\" IS 'test add column'", result[0].Descriptions[0]);
                Assert.Equal(1, result[0].FieldModifySqls.Count);
                Assert.Equal("ALTER TABLE TEST.\"NULLABLETABLE\" ADD \"INT3\" NUMBER(10,0)", result[0].FieldModifySqls[0]);

                result = dbGenerator.GenerateSql(new List<Type>() { typeof(SpecifiedMapTestTable) });
                Assert.Equal(1, result.Count());
                sb.Clear();
                sb.AppendLine("CREATE TABLE TEST.\"SPECIFIEDMAPTESTTABLE\" (");
                sb.AppendLine("    \"NORMALTXT\" NVARCHAR2(50),");
                sb.AppendLine("    \"SPECIFIEDTXT\" text");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);
            }
            else if (dbType == DbType.Sqlite)
            {
                var sb = new StringBuilder();
                sb.AppendLine("CREATE TABLE `NullableTable2` (");
                sb.AppendLine("    `Id` INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,");
                sb.AppendLine("    `Int2` INTEGER NULL,");
                sb.AppendLine("    `Long2` INTEGER NULL,");
                sb.AppendLine("    `Float2` REAL NULL,");
                sb.AppendLine("    `Double2` REAL NULL,");
                sb.AppendLine("    `Decimal2` TEXT NULL,");
                sb.AppendLine("    `Decimal3` TEXT NULL,");
                sb.AppendLine("    `Guid2` TEXT NULL,");
                sb.AppendLine("    `Short2` INTEGER NULL,");
                sb.AppendLine("    `DateTime2` TEXT NULL,");
                sb.AppendLine("    `Bool2` INTEGER NULL,");
                sb.AppendLine("    `TimeSpan2` TEXT NULL,");
                sb.AppendLine("    `Byte2` INTEGER NULL,");
                sb.AppendLine("    `String2` TEXT NULL,");
                sb.AppendLine("    `String3` TEXT NULL,");
                sb.AppendLine("    `Enum2` INTEGER NULL,");
                sb.AppendLine("    `TestInt3` INTEGER NULL");
                sb.AppendLine(")");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

                Assert.Equal(0, result[0].Descriptions.Count);

                sb.Clear();
                sb.AppendLine("CREATE TABLE `NotNullableTable2` (");
                sb.AppendLine("    `Id` INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,");
                sb.AppendLine("    `Int2` INTEGER NOT NULL,");
                sb.AppendLine("    `Long2` INTEGER NOT NULL,");
                sb.AppendLine("    `Float2` REAL NOT NULL,");
                sb.AppendLine("    `Double2` REAL NOT NULL,");
                sb.AppendLine("    `Decimal2` TEXT NOT NULL,");
                sb.AppendLine("    `Decimal3` TEXT NOT NULL,");
                sb.AppendLine("    `Guid2` TEXT NOT NULL,");
                sb.AppendLine("    `Short2` INTEGER NOT NULL,");
                sb.AppendLine("    `DateTime2` TEXT NOT NULL,");
                sb.AppendLine("    `Bool2` INTEGER NOT NULL,");
                sb.AppendLine("    `TimeSpan2` TEXT NOT NULL,");
                sb.AppendLine("    `Byte2` INTEGER NOT NULL,");
                sb.AppendLine("    `String2` TEXT NOT NULL,");
                sb.AppendLine("    `String3` TEXT NOT NULL");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1].Body);

                sb.Clear();
                result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable3) });
                Assert.Equal(1, result.Count());
                Assert.Equal(0, result[0].Descriptions.Count);
                Assert.Equal(1, result[0].FieldModifySqls.Count);
                Assert.Equal("ALTER TABLE NullableTable ADD `int3` INTEGER NULL", result[0].FieldModifySqls[0]);

                result = dbGenerator.GenerateSql(new List<Type>() { typeof(SpecifiedMapTestTable) });
                Assert.Equal(1, result.Count());
                sb.Clear();
                sb.AppendLine("CREATE TABLE `SpecifiedMapTestTable` (");
                sb.AppendLine("    `NormalTxt` TEXT NULL,");
                sb.AppendLine("    `SpecifiedTxt` text NULL");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);
            }
            else if (dbType == DbType.Pgsql)
            {
                var sb = new StringBuilder();
                sb.AppendLine("CREATE TABLE public.\"NullableTable2\" (");
                sb.AppendLine("    \"Id\" int4 NOT NULL GENERATED BY DEFAULT AS IDENTITY,");
                sb.AppendLine("    \"Int2\" int4 NULL,");
                sb.AppendLine("    \"Long2\" int8 NULL,");
                sb.AppendLine("    \"Float2\" float4 NULL,");
                sb.AppendLine("    \"Double2\" float8 NULL,");
                sb.AppendLine("    \"Decimal2\" numeric(18,2) NULL,");
                sb.AppendLine("    \"Decimal3\" numeric(20,4) NULL,");
                sb.AppendLine("    \"Guid2\" uuid NULL,");
                sb.AppendLine("    \"Short2\" int2 NULL,");
                sb.AppendLine("    \"DateTime2\" timestamp NULL,");
                sb.AppendLine("    \"Bool2\" bool NULL,");
                sb.AppendLine("    \"TimeSpan2\" interval NULL,");
                sb.AppendLine("    \"Byte2\" int2 NULL,");
                sb.AppendLine("    \"String2\" varchar(100) NULL,");
                sb.AppendLine("    \"String3\" varchar(50) NULL,");
                sb.AppendLine("    \"Enum2\" int4 NULL,");
                sb.AppendLine("    \"TestInt3\" int4 NULL,");
                sb.AppendLine(" CONSTRAINT NullableTable2_pk PRIMARY KEY (\"Id\")");
                sb.AppendLine(")");
                var exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);

                Assert.Equal(4, result[0].Descriptions.Count);
                Assert.Equal("COMMENT ON TABLE public.\"NullableTable2\" IS 'NullableTable2'", result[0].Descriptions[0]);
                Assert.Equal("COMMENT ON COLUMN public.\"NullableTable2\".\"Int2\" IS 'Int2'", result[0].Descriptions[1]);
                Assert.Equal("COMMENT ON COLUMN public.\"NullableTable2\".\"Long2\" IS 'Long2'", result[0].Descriptions[2]);
                Assert.Equal("COMMENT ON COLUMN public.\"NullableTable2\".\"TestInt3\" IS 'Int2'", result[0].Descriptions[3]);

                sb.Clear();
                sb.AppendLine("CREATE TABLE public.\"NotNullableTable2\" (");
                sb.AppendLine("    \"Id\" int4 NOT NULL GENERATED BY DEFAULT AS IDENTITY,");
                sb.AppendLine("    \"Int2\" int4 NOT NULL,");
                sb.AppendLine("    \"Long2\" int8 NOT NULL,");
                sb.AppendLine("    \"Float2\" float4 NOT NULL,");
                sb.AppendLine("    \"Double2\" float8 NOT NULL,");
                sb.AppendLine("    \"Decimal2\" numeric(18,2) NOT NULL,");
                sb.AppendLine("    \"Decimal3\" numeric(20,4) NOT NULL,");
                sb.AppendLine("    \"Guid2\" uuid NOT NULL,");
                sb.AppendLine("    \"Short2\" int2 NOT NULL,");
                sb.AppendLine("    \"DateTime2\" timestamp NOT NULL,");
                sb.AppendLine("    \"Bool2\" bool NOT NULL,");
                sb.AppendLine("    \"TimeSpan2\" interval NOT NULL,");
                sb.AppendLine("    \"Byte2\" int2 NOT NULL,");
                sb.AppendLine("    \"String2\" varchar(100) NOT NULL,");
                sb.AppendLine("    \"String3\" varchar(50) NOT NULL,");
                sb.AppendLine(" CONSTRAINT NotNullableTable2_pk PRIMARY KEY (\"Id\")");
                sb.AppendLine(")");

                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[1].Body);

                sb.Clear();
                result = dbGenerator.GenerateSql(new List<Type>() { typeof(NullableTable3) });
                Assert.Equal(1, result.Count());
                Assert.Equal(1, result[0].Descriptions.Count);
                Assert.Equal("COMMENT ON COLUMN public.\"NullableTable\".\"int3\" IS 'test add column'", result[0].Descriptions[0]);
                Assert.Equal(1, result[0].FieldModifySqls.Count);
                Assert.Equal("ALTER TABLE public.\"NullableTable\" ADD \"int3\" int4 NULL", result[0].FieldModifySqls[0]);

                result = dbGenerator.GenerateSql(new List<Type>() { typeof(SpecifiedMapTestTable) });
                Assert.Equal(1, result.Count());
                sb.Clear();
                sb.AppendLine("CREATE TABLE public.\"SpecifiedMapTestTable\" (");
                sb.AppendLine("    \"NormalTxt\" varchar(50) NULL,");
                sb.AppendLine("    \"SpecifiedTxt\" text NULL");
                sb.AppendLine(")");
                exceptStr = sb.ToString();
                Assert.Equal(exceptStr
                    , result[0].Body);
            }
        }


        /// <summary>
        ///测试事务
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestTransaction(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var unitOfWork = serviceProvider.GetService<IUnitOfWork1>();
            var name = GetRandomName();
            try
            {
                unitOfWork.BeginTransaction();
                await customerRepository.InsertAsync(new Customer() { Name = name });
                await customerRepository.InsertAsync(new Customer() { Name = name });
                unitOfWork.Commit();
            }
            catch (Exception e)
            {
                unitOfWork.RollBack();
            }

            var customers = await customerRepository.Where(it => it.Name == name).ToListAsync();
            Assert.Equal(2, customers.Count);
            Assert.Equal(name, customers[0].Name);
        }

        /// <summary>
        ///测试事务回滚
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestTransactionRollBack(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var unitOfWork = serviceProvider.GetService<IUnitOfWork1>();
            var name = GetRandomName();
            try
            {
                unitOfWork.BeginTransaction();
                await customerRepository.InsertAsync(new Customer() { Name = name });
                throw new Exception("test");
                await customerRepository.InsertAsync(new Customer() { Name = name });
                unitOfWork.Commit();
            }
            catch (Exception e)
            {
                unitOfWork.RollBack();
            }

            var customers = await customerRepository.Where(it => it.Name == name).ToListAsync();
            Assert.Equal(0, customers.Count);
        }

        /// <summary>
        ///测试事务回滚
        /// </summary>
        /// <param name="dbType"></param>
        /// <returns></returns>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFastBatchInsert(DbType dbType)
        {
            ChangeDb(dbType);
            var guid = Guid.NewGuid();
            var now = DateTime.Now;
            var name = GetRandomName();
            var total = 20000;
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var nullableTableList = new List<NullableTable>();
            for (int i = 0; i < total; i++)
            {
                var a = new NullableTable()
                {
                    Int2 = 2,
                    Bool2 = true,
                    Byte2 = 1,
                    DateTime2 = now,
                    Decimal2 = 1m,
                    Decimal3 = 1.1m,
                    Double2 = 1.1,
                    Float2 = (float)1.1,
                    Guid2 = guid,
                    Id = 0,
                    Short2 = 1,
                    TimeSpan2 = TimeSpan.FromHours(1),
                    String2 = name,
                    String3 = "sb",
                    Long2 = 2,
                    Enum2 = Model.Enum2.y,
                    Int3 = 4
                };
                if (i == 0)
                {
                    a.Guid2 = guid;
                    a.Int2 = 1;
                }
                nullableTableList.Add(a);
            }

            var sw = Stopwatch.StartNew();
            await nullableTableRepository.FastBatchInsertAsync(nullableTableList);
            sw.Stop();
            var s = sw.ElapsedMilliseconds;
            output.WriteLine($"cost {s}ms");
            var count = await nullableTableRepository.CountAsync(x => x.String2 == name);
            Assert.Equal(total, count);
        }

        private void CompareTwoNullable(NullableTable2 entity, NullableTable2 dbEntity)
        {
            Assert.NotNull(dbEntity);
            Assert.Equal(entity.Bool2, dbEntity.Bool2);
            Assert.Equal(entity.Byte2, dbEntity.Byte2);
            Assert.True((dbEntity.DateTime2.GetValueOrDefault() - entity.DateTime2.GetValueOrDefault()).TotalSeconds < 2);
            Assert.Equal(entity.Decimal2, dbEntity.Decimal2);
            Assert.Equal(entity.Decimal3, dbEntity.Decimal3);
            Assert.Equal(entity.Double2, dbEntity.Double2);
            Assert.Equal(entity.Guid2, dbEntity.Guid2);
            Assert.Equal(entity.Int2, dbEntity.Int2);
            Assert.Equal(entity.Long2, dbEntity.Long2);
            Assert.Equal(entity.Short2, dbEntity.Short2);
            Assert.Equal(entity.String2, dbEntity.String2);
            Assert.Equal(entity.String3, dbEntity.String3);
            Assert.Equal(entity.TimeSpan2, dbEntity.TimeSpan2);
        }
        private string TestWhereConditionContainStringMethodItem(string name)
        {
            return name;
        }

        private DateTime TestWhereConditionContainDateTimeMethodItem(DateTime dateTime)
        {
            return dateTime.AddMinutes(3);
        }

        private string GetRandomName()
        {
            return Guid.NewGuid().ToString("N");
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestJoinGroupAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var orderNo = Guid.NewGuid().ToString();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var orderDetail1 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "A",
                Quantity = 1,
                State = 1
            };

            var orderDetail2 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "B",
                Quantity = 2,
                State = 1
            };
            await orderDetailRepository.InsertAsync(orderDetail1);
            await orderDetailRepository.InsertAsync(orderDetail2);

            var r1 = await orderHeaderRepository
                .LeftJoin(orderDetailRepository, x => x.T1.Id == x.T2.OrderHeaderId)
                .Where(x => x.T1.OrderNo == orderNo)
                .GroupBy(x => x.T1.Id)
                .Select(x => new { x.Key, Count2 = x.Max(y => y.T1.CustomerId) })
                .ToListAsync();
            Assert.Equal(1, r1.Count);
            Assert.Equal(orderHeader.Id, r1.First().Key);
            Assert.Equal(orderHeader.CustomerId, r1.First().Count2);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestQueryFirstOrDefaultAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);

            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var dbModel = await orderHeaderRepository.QueryFirstOrDefaultAsync<OrderHeader>($"select * from {tableName} where {columnName}={databaseUnit.ParameterNamePrefix + parameterName}", parameter);
            TestUtils.CompareTwoModel(dbModel, orderHeader);
        }

        private string GetColumnName(DatabaseUnit databaseUnit, string columnName)
        {
            columnName = databaseUnit.LeftQualifiers + columnName + databaseUnit.RightQualifiers;
            if (databaseUnit.ColumnNameMapping != null)
            {
                columnName = databaseUnit.ColumnNameMapping(columnName);
            }

            return columnName;
        }

        private string GetTableName(DatabaseUnit databaseUnit, string tableName)
        {
            tableName = databaseUnit.LeftQualifiers + tableName + databaseUnit.RightQualifiers;
            if (databaseUnit.TableNameMapping != null)
            {
                tableName = databaseUnit.TableNameMapping(tableName);
            }

            return tableName;
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestQueryListAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var name = GetRandomName();
            var orderDetail1 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "A",
                Quantity = 1,
                State = 1
            };

            var orderDetail2 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "B",
                Quantity = 2,
                State = 1
            };
            await orderDetailRepository.InsertAsync(orderDetail1);
            await orderDetailRepository.InsertAsync(orderDetail2);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);
            var orderDetailTableName = GetTableName(databaseUnit, nameof(OrderDetail));

            var idColumnName = GetColumnName(databaseUnit, nameof(OrderHeader.Id));
            var orderHeaderIdColumnName = GetColumnName(databaseUnit, nameof(OrderDetail.OrderHeaderId));
            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var dbModels = await orderDetailRepository.QueryListAsync<OrderDetail>($"select b.* from {tableName} a left join {orderDetailTableName} b on a.{idColumnName}=b.{orderHeaderIdColumnName} where {columnName}={databaseUnit.ParameterNamePrefix + parameterName}", parameter);
            TestUtils.CompareTwoModel(dbModels.First(x => x.ProductName == "A"), orderDetail1);
            TestUtils.CompareTwoModel(dbModels.First(x => x.ProductName == "B"), orderDetail2);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestExecuteAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);
            var stateColumnName = GetColumnName(databaseUnit, nameof(OrderHeader.State));
            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var affectRowCount = await orderHeaderRepository.ExecuteAsync($"update {tableName} set {stateColumnName}=2 where {columnName}={databaseUnit.ParameterNamePrefix + parameterName}", parameter);
            Assert.Equal(1, affectRowCount);
            var dbModel = await orderHeaderRepository.FirstOrDefaultAsync(x => x.OrderNo == orderNo);
            Assert.Equal(2, dbModel.State);
            orderHeader.State = 2;
            TestUtils.CompareTwoModel(dbModel, orderHeader);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestSelectAttributeAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);
            var stateColumnName = GetColumnName(databaseUnit, nameof(OrderHeader.State));
            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var dbOrderHeader = await orderHeaderRepository.TestSelectAttributeAsync(orderNo, 100);
            TestUtils.CompareTwoModel(orderHeader, dbOrderHeader);

        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestSelectAttributePageAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeaders = new List<OrderHeader>();
            for (int i = 0; i < 100; i++)
            {
                var orderHeader = new OrderHeader()
                {
                    CreateTime = DateTime.Now,
                    OrderNo = orderNo,
                    State = 1,
                    CustomerId = i
                };
                orderHeaders.Add(orderHeader);
            }

            await orderHeaderRepository.FastBatchInsertAsync(orderHeaders);

            var dbOrderHeaders = await orderHeaderRepository.TestSelectAttributePageAsync(orderNo, new Pageable(1, 50));
            Assert.Equal(50, dbOrderHeaders.Data.Count);

            //TestUtils.CompareTwoModel(orderHeader, dbOrderHeader);

        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestUpdateAttributeAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);
            var stateColumnName = GetColumnName(databaseUnit, nameof(OrderHeader.State));
            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var affectRow = await orderHeaderRepository.TestUpdateAttributeAsync(orderNo, 200);
            var dbModel = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).FirstOrDefaultAsync();
            Assert.Equal(1, affectRow);
            orderHeader.CustomerId = 200;
            TestUtils.CompareTwoModel(orderHeader, dbModel);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestDeleteAttributeAsync(DbType dbType)
        {
            ChangeDb(dbType);

            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1,
                CustomerId = 100
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var tableName = GetTableName(databaseUnit, nameof(OrderHeader));
            var parameterName = nameof(OrderHeader.OrderNo);
            var columnName = GetColumnName(databaseUnit, parameterName);
            var stateColumnName = GetColumnName(databaseUnit, nameof(OrderHeader.State));
            var parameter = new SummerBoot.Repository.Core.DynamicParameters();
            parameter.Add(parameterName, orderNo);
            var affectRow = await orderHeaderRepository.TestDeleteAttributeAsync(orderNo, 100);
            var dbModel = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).FirstOrDefaultAsync();
            Assert.Equal(1, affectRow);
            Assert.Null(dbModel);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestListContainAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var orderNo = Guid.NewGuid().ToString();

            var dt = DateTime.Now;
            var list = Enumerable.Range(1, 50).Select(x => new OrderHeader()
            {
                CreateTime = dt,
                OrderNo = orderNo + x,
                State = 1,
                CustomerId = x
            }).ToList();

            await orderHeaderRepository.InsertAsync(list);


            var r1 = await orderHeaderRepository
                .LeftJoin(orderDetailRepository, x => x.T1.Id == x.T2.OrderHeaderId)
                .Where(x => list.Select(y => y.OrderNo).Contains(x.T1.OrderNo))
                .Select(x => x.T1.OrderNo)
                .ToListAsync();
            Assert.Equal(50, r1.Count);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestListContain2Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var orderNo = Guid.NewGuid().ToString();

            var dt = DateTime.Now;
            var list = Enumerable.Range(1, 50).Select(x => new OrderHeader()
            {
                CreateTime = dt,
                OrderNo = orderNo + x,
                State = 1,
                CustomerId = x
            }).ToList();

            await orderHeaderRepository.InsertAsync(list);
            var tempList = list.Select(y => y.OrderNo).ToList();

            var r1 = await orderHeaderRepository
                .Where(x => tempList.Contains(x.OrderNo))
                .Select(x => x.OrderNo)
                .ToListAsync();
            Assert.Equal(50, r1.Count);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestListContain3Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = Guid.NewGuid().ToString();

            var dt = DateTime.Now;
            var list = Enumerable.Range(1, 50).Select(x => new OrderHeader()
            {
                CreateTime = dt,
                OrderNo = orderNo + x,
                State = 1,
                CustomerId = x
            }).ToList();

            await orderHeaderRepository.InsertAsync(list);
            var tempList = new List<string>();

            var r1 = await orderHeaderRepository
                .Where(x => tempList.Contains(x.OrderNo))
                .Select(x => x.OrderNo)
                .ToListAsync();
            Assert.Empty(r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestListContain4Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = Guid.NewGuid().ToString();

            var dt = DateTime.Now;
            var list = Enumerable.Range(1, 50).Select(x => new OrderHeader()
            {
                CreateTime = dt,
                OrderNo = orderNo + x,
                State = 1,
                CustomerId = x
            }).ToList();

            await orderHeaderRepository.InsertAsync(list);
            var tempList = new List<string>();
            tempList = null;
            var r1 = await orderHeaderRepository
                .Where(x => tempList.Contains(x.OrderNo))
                .Select(x => x.OrderNo)
                .ToListAsync();
            Assert.Empty(r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestListContain5Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = Guid.NewGuid().ToString();

            var dt = DateTime.Now;
            var list = Enumerable.Range(1, 50).Select(x => new OrderHeader()
            {
                CreateTime = dt,
                OrderNo = orderNo + x,
                State = x,
                CustomerId = x
            }).ToList();

            await orderHeaderRepository.InsertAsync(list);
            var tempList = list.Take(3).Select(x => x.OrderNo).ToList();

            var r1 = await orderHeaderRepository
                .Where(x => tempList.Distinct().Contains(x.OrderNo))
                .OrderBy(x => x.State)
                .Select(x => x.OrderNo)
                .ToListAsync();
            Assert.Equal(3, r1.Count);
            Assert.Equal(list.First().OrderNo, r1.First());
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestSetValueUpdateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo).SetValue(x => x.State, 2).SetValue(x => x.CustomerId, 1).ToUpdateAsync();
            Assert.Equal(1, r1);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestSetValueUpdateWithIgnoreUpdateAttributeAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var setValueUpdateWithIgnoreUpdateAttributeRepository = serviceProvider.GetService<ISetValueUpdateWithIgnoreUpdateAttributeRepository>();
            var customerNo = GetRandomName();
            var model = new SetValueUpdateWithIgnoreUpdateAttribute()
            {
                Name = "abc",
                CustomerNo = customerNo
            };
            await setValueUpdateWithIgnoreUpdateAttributeRepository.InsertAsync(model);

            var r1 = await setValueUpdateWithIgnoreUpdateAttributeRepository.Where(x => x.CustomerNo == customerNo).SetValue(x => x.Name, "xx").SetValue(x => x.CustomerNo, "yy").ToUpdateAsync();
            Assert.Equal(1, r1);
            var dbModel = await setValueUpdateWithIgnoreUpdateAttributeRepository.GetAsync(model.Id);
            Assert.Equal("xx", dbModel.Name);
            Assert.Equal(customerNo, dbModel.CustomerNo);

            dbModel.CustomerNo = "ccc";
            dbModel.Name = "ddd";
            var r2 = await setValueUpdateWithIgnoreUpdateAttributeRepository.UpdateAsync(dbModel);
            Assert.Equal(1, r2);
            var dbModel2 = await setValueUpdateWithIgnoreUpdateAttributeRepository.GetAsync(dbModel.Id);
            Assert.Equal("ddd", dbModel2.Name);
            Assert.Equal(customerNo, dbModel2.CustomerNo);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestToListAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var r1 = await orderHeaderRepository.ToListAsync();

            Assert.True(r1.Count > 0);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestJoinSelectTAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = "ABC",
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var orderDetail1 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "A",
                Quantity = 1,
                State = 1
            };

            var orderDetail2 = new OrderDetail()
            {
                OrderHeaderId = orderHeader.Id,
                ProductName = "B",
                Quantity = 2,
                State = 1
            };
            await orderDetailRepository.InsertAsync(orderDetail1);
            await orderDetailRepository.InsertAsync(orderDetail2);

            var dbOrderHeader = await orderHeaderRepository
                .LeftJoin(orderDetailRepository, x => x.T1.Id == x.T2.OrderHeaderId)
                .Where(x => x.T1.Id == orderHeader.Id)
                .Select(x => x.T1)
                .FirstOrDefaultAsync();
            Assert.NotNull(dbOrderHeader);
            Assert.Equal("ABC", dbOrderHeader.OrderNo);
            var dbOrderDetail = await orderHeaderRepository
                .LeftJoin(orderDetailRepository, x => x.T1.Id == x.T2.OrderHeaderId)
                .Where(x => x.T1.Id == orderHeader.Id)
                .OrderBy(x => x.T2.Id)
                .Select(x => x.T2)
                .FirstOrDefaultAsync();
            Assert.NotNull(dbOrderDetail);
            Assert.Equal("A", dbOrderDetail.ProductName);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFieldIsNullAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = null,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder = await orderHeaderRepository.Where(x => x.Id == orderHeader.Id && x.OrderNo == null).FirstOrDefaultAsync();
            Assert.Equal(dbOrder.OrderNo, orderHeader.OrderNo);
            Assert.Equal(dbOrder.State, orderHeader.State);
            Assert.True(TestUtils.CompareTwoDate(dbOrder.CreateTime, orderHeader.CreateTime));
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFieldIsNull2Async(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = "",
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder = await orderHeaderRepository.Where(x => x.Id == orderHeader.Id && x.OrderNo == "").FirstOrDefaultAsync();
            Assert.Equal(dbOrder.OrderNo.IsNullOrWhiteSpace(), orderHeader.OrderNo.IsNullOrWhiteSpace());
            Assert.Equal(dbOrder.State, orderHeader.State);
            Assert.True(TestUtils.CompareTwoDate(dbOrder.CreateTime, orderHeader.CreateTime));
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFieldIsNotNullAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();

            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = GetRandomName(),
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var dbOrder = await orderHeaderRepository.Where(x => x.Id == orderHeader.Id && x.OrderNo != null && x.OrderNo != "").FirstOrDefaultAsync();
            Assert.Equal(dbOrder.OrderNo, orderHeader.OrderNo);
            Assert.Equal(dbOrder.State, orderHeader.State);
            Assert.True(TestUtils.CompareTwoDate(dbOrder.CreateTime, orderHeader.CreateTime));
        }
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestMultiWhereAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);
            var orderHeader2 = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 2
            };
            await orderHeaderRepository.InsertAsync(orderHeader2);
            var dbOrders = await orderHeaderRepository.Where(x => x.Id == orderHeader.Id).Where(x => x.OrderNo == orderNo).ToListAsync();
            Assert.Equal(1, dbOrders.Count);
            Assert.Equal(dbOrders[0].State, orderHeader.State);
        }
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFloatAbsAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var nullableTable1 = new NullableTable()
            {
                Float2 = 1.35f
            };
            await nullableTableRepository.InsertAsync(nullableTable1);

            var dbModel = await nullableTableRepository.Where(x => x.Id == nullableTable1.Id && nullableTable1.Float2 == x.Float2).FirstOrDefaultAsync();
            Assert.Equal(dbModel.Float2, nullableTable1.Float2);
            var dbModel2 = await nullableTableRepository.Where(x => x.Id == nullableTable1.Id && x.Float2 > 1.34f).FirstOrDefaultAsync();
            Assert.Equal(dbModel2.Float2, nullableTable1.Float2);
        }


        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestHavingAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderNo = GetRandomName();
            var orderHeader = new OrderHeader()
            {
                CreateTime = DateTime.Now,
                OrderNo = orderNo,
                State = 1
            };
            await orderHeaderRepository.InsertAsync(orderHeader);

            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == orderNo)
                .GroupBy(x => new { x.OrderNo, x.State })
                .Having(x => x.Sum(y => y.Id) > 0 && x.Key.OrderNo == orderNo)
                .Select(x => new { a = x.Key.OrderNo, b = x.Count(y => y.CreateTime) })
                .FirstOrDefaultAsync();

            Assert.Equal(orderNo, r1.a);
            Assert.Equal(1L, r1.b);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestBatchInsertUpdateDeleteAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var name1 = GetRandomName();
            var name2 = GetRandomName();
            var list = new List<Customer>()
            {
                new Customer() { Name = name1 },
                new Customer() { Name = name2 },
                new Customer() { Name = GetRandomName() },
            };
            var insertResult = await customerRepository.InsertAsync(list);
            Assert.Equal(3, insertResult.Count);
            var dbList = await customerRepository.Where(it => it.Name == name1 || it.Name == name2).ToListAsync();
            Assert.Equal(2, dbList.Count);

            var name1New = GetRandomName();
            foreach (var customer in dbList)
            {
                customer.Name = customer.Name == name1 ? name1New : customer.Name;
            }
            await customerRepository.UpdateAsync(dbList);
            Assert.Equal(1, (await customerRepository.Where(it => it.Name == name1New).ToListAsync()).Count);

            await customerRepository.DeleteAsync(dbList);
            Assert.Empty(await customerRepository.Where(it => it.Name == name1New || it.Name == name2).ToListAsync());
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public void TestBatchInsertUpdateDelete(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var name1 = GetRandomName();
            var name2 = GetRandomName();
            var list = new List<Customer>()
            {
                new Customer() { Name = name1 },
                new Customer() { Name = name2 },
            };
            var insertResult = customerRepository.Insert(list);
            Assert.Equal(2, insertResult.Count);
            Assert.Equal(2, customerRepository.Where(it => it.Name == name1 || it.Name == name2).ToList().Count);

            var name1New = GetRandomName();
            foreach (var customer in list)
            {
                customer.Name = customer.Name == name1 ? name1New : customer.Name;
            }
            customerRepository.Update(list);
            Assert.Equal(1, customerRepository.Where(it => it.Name == name1New).ToList().Count);

            customerRepository.Delete(list);
            Assert.Empty(customerRepository.Where(it => it.Name == name1New || it.Name == name2).ToList());
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestBatchEmptyListAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var emptyList = new List<Customer>();
            var countBefore = await customerRepository.CountAsync();

            //空列表是无操作，不应抛异常也不应产生数据
            await customerRepository.InsertAsync(emptyList);
            await customerRepository.UpdateAsync(emptyList);
            await customerRepository.DeleteAsync(emptyList);
            customerRepository.Insert(emptyList);
            customerRepository.Update(emptyList);
            customerRepository.Delete(emptyList);

            Assert.Equal(countBefore, await customerRepository.CountAsync());
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestBatchErrorRollBackAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var name = GetRandomName();
            var list = new List<Customer>()
            {
                new Customer() { Name = name },
                null,
            };

            //批量中途抛异常时应回滚事务（第一行的插入被撤销）并释放连接
            await Assert.ThrowsAnyAsync<Exception>(async () => await customerRepository.InsertAsync(list));

            Assert.Empty(await customerRepository.Where(it => it.Name == name).ToListAsync());

            //连接不能被泄漏：后续操作必须正常
            var customer = new Customer() { Name = name };
            await customerRepository.InsertAsync(customer);
            var dbList = await customerRepository.Where(it => it.Name == name).ToListAsync();
            Assert.Single(dbList);
            Assert.Equal(customer.Id, dbList[0].Id);
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestTransactionErrorRollBackAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();
            var unitOfWork = serviceProvider.GetService<IUnitOfWork1>();
            var name = GetRandomName();

            try
            {
                unitOfWork.BeginTransaction();
                await customerRepository.InsertAsync(new Customer() { Name = name });
                await customerRepository.ExecuteAsync("this is not a valid sql");
                unitOfWork.Commit();
            }
            catch (Exception)
            {
                unitOfWork.RollBack();
            }

            Assert.Empty(await customerRepository.Where(it => it.Name == name).ToListAsync());

            //出错后连接必须已归还，事务内操作也要能正常提交
            unitOfWork.BeginTransaction();
            await customerRepository.InsertAsync(new Customer() { Name = name });
            unitOfWork.Commit();
            Assert.Single(await customerRepository.Where(it => it.Name == name).ToListAsync());
        }

        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGetByIdNotFoundAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var customerRepository = serviceProvider.GetService<ICustomerRepository>();

            //不存在的id返回null
            var notExist = await customerRepository.GetAsync(-123456);
            Assert.Null(notExist);

            //FirstAsync在没有数据时抛异常，FirstOrDefaultAsync返回null
            var name = GetRandomName();
            await Assert.ThrowsAnyAsync<Exception>(async () => await customerRepository.Where(it => it.Name == name).FirstAsync());
            Assert.Null(await customerRepository.Where(it => it.Name == name).FirstOrDefaultAsync());
        }

        /// <summary>
        /// lambda链式查询：多条件Where + WhereIf开关 + OrderBy + ThenByDescending + Select标量投影
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainWhereOrderAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 9, CustomerId = 3 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 4 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 7, CustomerId = 5 },
            });

            //WhereIf(true)拼进条件，WhereIf(false)被忽略；按State升序、State相同按CustomerId降序
            var states = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .WhereIf(true, x => x.State >= 3)
                .WhereIf(false, x => x.State > 100)
                .OrderBy(x => x.State)
                .ThenByDescending(x => x.CustomerId)
                .Select(x => x.State)
                .ToListAsync();

            Assert.Equal(new List<int>() { 3, 5, 7, 9 }, states);
        }

        /// <summary>
        /// lambda链式查询：OrderBy + Skip/Take 手工分页走查，验证不重不漏。
        /// 注意链式文法：Skip/Take 之后直接进执行器（ToListAsync 等），投影 Select 在实体列表上完成
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainSkipTakeAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            for (var i = 1; i <= 5; i++)
            {
                await orderHeaderRepository.InsertAsync(new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = i, CustomerId = i });
            }

            var page1 = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).Take(2).ToListAsync();
            var page2 = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).Skip(2).Take(2).ToListAsync();
            var page3 = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).Skip(4).Take(2).ToListAsync();

            Assert.Equal(new List<int>() { 1, 2 }, page1.Select(x => x.State).ToList());
            Assert.Equal(new List<int>() { 3, 4 }, page2.Select(x => x.State).ToList());
            Assert.Equal(new List<int>() { 5 }, page3.Select(x => x.State).ToList());

            //分页拼接后应与整表有序结果完全一致（不重不漏）
            var all = page1.Concat(page2).Concat(page3).Select(x => x.State).ToList();
            Assert.Equal(new List<int>() { 1, 2, 3, 4, 5 }, all);
        }

        /// <summary>
        /// lambda链式查询：链式条件过滤后做聚合（Count/Sum/Min/Max/Average）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainAggregateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 4, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 6, CustomerId = 3 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 8, CustomerId = 4 },
            });

            var query = orderHeaderRepository.Where(x => x.OrderNo == name).Where(x => x.State > 2);

            Assert.Equal(3, await query.CountAsync());
            Assert.Equal(2, await query.CountAsync(x => x.State > 4));
            Assert.Equal(18, await query.SumAsync(x => x.State));
            Assert.Equal(4, await query.MinAsync(x => x.State));
            Assert.Equal(8, await query.MaxAsync(x => x.State));
            Assert.Equal(6, await query.AverageAsync(x => x.State));
        }

        /// <summary>
        /// lambda链式查询：First/FirstOrDefault 与排序、过滤组合的取数语义
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainFirstAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 3 },
            });

            //排序后取第一个
            var first = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).FirstAsync();
            Assert.Equal(1, first.State);

            //带谓词的 FirstOrDefault 命中
            var hit = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderByDescending(x => x.State)
                .FirstOrDefaultAsync(x => x.State == 3);
            Assert.NotNull(hit);
            Assert.Equal(3, hit.State);

            //无匹配：First 抛异常、FirstOrDefault 返回 null
            var emptyName = GetRandomName();
            await Assert.ThrowsAnyAsync<Exception>(async () =>
                await orderHeaderRepository.Where(x => x.OrderNo == emptyName).OrderBy(x => x.State).FirstAsync());
            Assert.Null(await orderHeaderRepository.Where(x => x.OrderNo == emptyName).OrderBy(x => x.State).FirstOrDefaultAsync());
        }

        /// <summary>
        /// lambda链式查询：Select 投影（含 ToPage 分页与查询对象复用）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainPageAndReuseAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 4, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 9 },
            });

            //查询对象可复用：同一链式条件先取整表、再取第2页
            var query = orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .WhereIf(true, x => x.State > 0)
                .OrderBy(x => x.State);

            var allStates = await query.Select(x => x.State).ToListAsync();
            Assert.Equal(new List<int>() { 1, 2, 3, 4, 5 }, allStates);

            var page2 = await query.ToPageAsync(new Pageable(2, 2));
            Assert.Equal(5, page2.TotalCount);
            Assert.Equal(3, page2.TotalPages);
            Assert.Equal(2, page2.PageNumber);
            Assert.Equal(new List<int>() { 3, 4 }, page2.Data.Select(x => x.State).ToList());
        }

        /// <summary>
        /// lambda链式查询：超长链（多Where + WhereIf + OrderBy/ThenBy/ThenByDescending + Skip/Take + 匿名投影）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainDeepAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            //State=1..6，CustomerId=State%3
            for (var i = 1; i <= 6; i++)
            {
                await orderHeaderRepository.InsertAsync(new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = i, CustomerId = i % 3 });
            }

            //过滤State>1后剩 2,3,4,5,6；按(State%3)升序、State升序排：3,6 | 4 | 2,5；Skip(1).Take(2) → 6,4
            //注意链式文法：Skip/Take 收尾进执行器，匿名投影在实体列表上完成
            var result = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => x.State > 1)
                .WhereIf(true, x => x.CustomerId != 99)
                .OrderBy(x => x.CustomerId)
                .ThenBy(x => x.State)
                .ThenByDescending(x => x.Id)
                .Skip(1)
                .Take(2)
                .ToListAsync();

            var projections = result.Select(x => new { x.Id, x.State }).ToList();
            Assert.Equal(2, projections.Count);
            Assert.Equal(6, projections[0].State);
            Assert.Equal(4, projections[1].State);
        }

        /// <summary>
        /// lambda链式查询：Select投影去重（SELECT DISTINCT）与去重计数（count作用在去重后的行上）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainDistinctAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 4, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 9 },
            });

            //数值投影去重
            var customerIds = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .Select(x => x.CustomerId).Distinct().ToListAsync();
            Assert.Equal(2, customerIds.Count);
            Assert.Contains(7, customerIds);
            Assert.Contains(9, customerIds);

            //去重计数：应为去重后的行数2，而不是物理行数5
            Assert.Equal(2, await orderHeaderRepository.Where(x => x.OrderNo == name)
                .Select(x => x.CustomerId).Distinct().CountAsync());

            //字符串投影去重
            var orderNos = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .Select(x => x.OrderNo).Distinct().ToListAsync();
            Assert.Single(orderNos);
            Assert.Equal(name, orderNos[0]);
        }

        /// <summary>
        /// lambda链式查询：Distinct之后分页——Skip/Take按去重结果翻页，TotalCount为去重后行数
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainDistinctPageAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            //CustomerId去重后为 3,7,9
            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 7 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 4, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 9 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 6, CustomerId = 3 },
            });

            //分页元数据基于去重后的行数
            var page = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.CustomerId)
                .Select(x => x.CustomerId)
                .Distinct()
                .ToPageAsync(new Pageable(1, 2));
            Assert.Equal(3, page.TotalCount);
            Assert.Equal(2, page.TotalPages);
            Assert.Equal(new List<int>() { 3, 7 }, page.Data);

            //Distinct之后Skip/Take
            var tail = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.CustomerId)
                .Select(x => x.CustomerId)
                .Distinct()
                .Skip(2)
                .Take(2)
                .ToListAsync();
            Assert.Equal(new List<int>() { 9 }, tail);
        }

        /// <summary>
        /// lambda链式查询：Distinct之后执行聚合（整行去重语义，聚合值作用在去重后的行上）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainDistinctAggregateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 5, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 3 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 9, CustomerId = 4 },
            });

            //整行去重：各行列值不同（含Id），去重后仍为4行；聚合值作用于去重结果
            var query = orderHeaderRepository.Where(x => x.OrderNo == name).Distinct();
            Assert.Equal(4, await query.CountAsync());
            Assert.Equal(9, await query.MaxAsync(x => x.State));
            Assert.Equal(22, await query.SumAsync(x => x.State));

            //与投影去重组合：State去重后为 5,3,9，max仍是9但count是3
            var projected = orderHeaderRepository.Where(x => x.OrderNo == name)
                .Select(x => x.State).Distinct();
            Assert.Equal(3, await projected.CountAsync());
        }

        /// <summary>
        /// lambda链式查询：动态条件拼接——查询对象随可选筛选器逐段累加（业务筛选器/高级搜索的典型模式）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainDynamicFilterAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            for (var i = 1; i <= 5; i++)
            {
                await orderHeaderRepository.InsertAsync(new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = i, CustomerId = i });
            }

            int? minState = 3;
            int? maxState = null;
            bool onlyVip = false;

            //查询对象逐段累加可选条件
            IWhereStage<OrderHeader> query = orderHeaderRepository.Where(x => x.OrderNo == name);
            query = query.WhereIf(minState.HasValue, x => x.State >= minState.Value);
            query = query.WhereIf(maxState.HasValue, x => x.State <= maxState.Value);
            query = query.WhereIf(onlyVip, x => x.CustomerId > 1000);

            var states = await query.OrderBy(x => x.State).Select(x => x.State).ToListAsync();
            Assert.Equal(new List<int>() { 3, 4, 5 }, states);

            //同一个查询对象继续收紧条件
            query = query.WhereIf(true, x => x.State <= 4);
            states = await query.OrderBy(x => x.State).Select(x => x.State).ToListAsync();
            Assert.Equal(new List<int>() { 3, 4 }, states);

            //打开全部可选条件
            maxState = 4;
            onlyVip = true;
            var strict = orderHeaderRepository.Where(x => x.OrderNo == name)
                .WhereIf(minState.HasValue, x => x.State >= minState.Value)
                .WhereIf(maxState.HasValue, x => x.State <= maxState.Value)
                .WhereIf(onlyVip, x => x.CustomerId > 2);
            Assert.Equal(new List<int>() { 3, 4 }, await strict.OrderBy(x => x.State).Select(x => x.State).ToListAsync());
        }

        /// <summary>
        /// lambda链式查询：取最新模式——OrderByDescending + ThenBy(升降混合) + First/Take
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainLatestAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();
            var baseTime = DateTime.Now;

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = baseTime, OrderNo = name, State = 10, CustomerId = 1 },
                new OrderHeader() { CreateTime = baseTime.AddMinutes(-1), OrderNo = name, State = 20, CustomerId = 1 },
                new OrderHeader() { CreateTime = baseTime.AddMinutes(-2), OrderNo = name, State = 30, CustomerId = 2 },
            });

            //取最新一条（时间倒序，同刻按Id倒序兜底）
            var latest = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderByDescending(x => x.CreateTime)
                .ThenByDescending(x => x.Id)
                .FirstAsync();
            Assert.Equal(10, latest.State);

            //倒序+升序混合排序
            var mixed = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderByDescending(x => x.State)
                .ThenBy(x => x.CustomerId)
                .FirstOrDefaultAsync();
            Assert.Equal(30, mixed.State);

            //取最新两条
            var top2 = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderByDescending(x => x.CreateTime)
                .Take(2)
                .ToListAsync();
            Assert.Equal(2, top2.Count);
            Assert.Equal(10, top2[0].State);
            Assert.Equal(20, top2[1].State);
        }

        /// <summary>
        /// lambda链式查询：字符串方法（StartsWith/Contains）与DateTime区间谓词组合进链
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainPredicateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name + "-alpha", State = 1, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name + "-beta", State = 2, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name + "-alphabet", State = 3, CustomerId = 3 },
            });

            var start = DateTime.Now.AddMinutes(-10);
            var end = DateTime.Now.AddMinutes(10);
            //StartsWith限定数据域，Contains过滤，DateTime区间兜住时间窗
            var states = await orderHeaderRepository
                .Where(x => x.OrderNo.StartsWith(name))
                .Where(x => x.OrderNo.Contains("bet"))
                .WhereIf(true, x => x.CreateTime >= start && x.CreateTime <= end)
                .OrderBy(x => x.State)
                .Select(x => x.State)
                .ToListAsync();
            Assert.Equal(new List<int>() { 2, 3 }, states);

            //字符串方法与数值条件在同一条Where里组合（OR）
            var combined = await orderHeaderRepository
                .Where(x => x.OrderNo.StartsWith(name) && (x.State == 1 || x.OrderNo.EndsWith("beta")))
                .OrderBy(x => x.State)
                .Select(x => x.State)
                .ToListAsync();
            Assert.Equal(new List<int>() { 1, 2 }, combined);
        }

        /// <summary>
        /// lambda链式查询：投影算术、投影计数、聚合表达式
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainProjectionExecuteAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 2 },
            });

            //投影里的算术表达式
            var scaled = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State)
                .Select(x => x.State * 10)
                .ToListAsync();
            Assert.Equal(new List<int>() { 10, 20, 30 }, scaled);

            //投影后计数
            Assert.Equal(3, await orderHeaderRepository.Where(x => x.OrderNo == name)
                .Select(x => x.State).CountAsync());

            //聚合选择器里的算术表达式
            Assert.Equal(12, await orderHeaderRepository.Where(x => x.OrderNo == name)
                .SumAsync(x => x.State * 2));
            Assert.Equal(30, await orderHeaderRepository.Where(x => x.OrderNo == name)
                .MaxAsync(x => x.State * 10));
        }

        /// <summary>
        /// lambda链式查询：边界情况——超出范围的Skip、Take(1)、可选条件全关
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainEdgeAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            for (var i = 1; i <= 3; i++)
            {
                await orderHeaderRepository.InsertAsync(new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = i, CustomerId = i });
            }

            //Skip超出范围返回空
            Assert.Empty(await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).Skip(100).Take(5).ToListAsync());

            //Take(1)只取一条（Skip/Take收尾直通执行器，投影在实体上取）
            var one = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State).Take(1).ToListAsync();
            Assert.Single(one);
            Assert.Equal(1, one[0].State);

            //可选条件全部关闭时不过滤
            var all = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .WhereIf(false, x => x.State > 100)
                .WhereIf(false, x => x.State < 0)
                .Select(x => x.State).ToListAsync();
            Assert.Equal(3, all.Count);
        }

        /// <summary>
        /// lambda链式查询：单表GroupBy + Having多条件 + 组内Min/Max/Average组合投影
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaChainHavingMultiAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 2 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 3 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 1 },
            });

            //State=1的组：count=3、sum(CustomerId)=6，两个条件都满足；State=2的组count=1被过滤
            var r1 = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .GroupBy(x => x.State)
                .Having(x => x.Count() > 1 && x.Sum(y => y.CustomerId) > 5)
                .Select(x => new
                {
                    a = x.Key,
                    b = x.Count(),
                    c = x.Min(y => y.State),
                    d = x.Max(y => y.State),
                    e = x.Average(y => y.CustomerId)
                })
                .ToListAsync();
            Assert.Single(r1);
            Assert.Equal(1, r1[0].a);
            Assert.Equal(3, r1[0].b);
            Assert.Equal(1, r1[0].c);
            Assert.Equal(1, r1[0].d);
            Assert.Equal(2, r1[0].e);
        }

        /// <summary>
        /// 表达式能力：?? 空合并（COALESCE）
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaExprCoalesceAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();

            var rowNull = new NullableTable() { String2 = null, Int2 = null };
            var rowValue = new NullableTable() { String2 = GetRandomName(), Int2 = 10 };
            await nullableTableRepository.InsertAsync(rowNull);
            await nullableTableRepository.InsertAsync(rowValue);

            //?? 用在where条件里
            var hit = await nullableTableRepository
                .Where(x => x.Id == rowNull.Id || x.Id == rowValue.Id)
                .Where(x => (x.Int2 ?? 0) > 5)
                .ToListAsync();
            Assert.Single(hit);
            Assert.Equal(rowValue.Id, hit[0].Id);

            //?? 用在投影里
            var projections = await nullableTableRepository
                .Where(x => x.Id == rowNull.Id || x.Id == rowValue.Id)
                .OrderBy(x => x.Id)
                .Select(x => x.String2 ?? "none")
                .ToListAsync();
            Assert.Equal(2, projections.Count);
            Assert.Equal("none", projections[0]);
            Assert.Equal(rowValue.String2, projections[1]);
        }

        /// <summary>
        /// 表达式能力：三元表达式（CASE WHEN），含 HasValue / == null 判断
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaExprConditionalAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var name = GetRandomName();

            await orderHeaderRepository.InsertAsync(new List<OrderHeader>()
            {
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 1 },
                new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 2 },
            });

            //三元投影
            var mapped = await orderHeaderRepository.Where(x => x.OrderNo == name)
                .OrderBy(x => x.State)
                .Select(x => x.State > 2 ? 100 : 200)
                .ToListAsync();
            Assert.Equal(new List<int>() { 200, 100 }, mapped);

            //可空字段：HasValue 判断 + Value 取值
            var rowNull = new NullableTable() { Int2 = null };
            var rowValue = new NullableTable() { Int2 = 10 };
            await nullableTableRepository.InsertAsync(rowNull);
            await nullableTableRepository.InsertAsync(rowValue);
            var nullMapped = await nullableTableRepository
                .Where(x => x.Id == rowNull.Id || x.Id == rowValue.Id)
                .OrderBy(x => x.Id)
                .Select(x => x.Int2.HasValue ? x.Int2.Value : -1)
                .ToListAsync();
            Assert.Equal(new List<int>() { -1, 10 }, nullMapped);

            //字符串 == null 判断
            var strMapped = await nullableTableRepository
                .Where(x => x.Id == rowNull.Id || x.Id == rowValue.Id)
                .OrderBy(x => x.Id)
                .Select(x => x.String2 == null ? "none" : x.String2)
                .ToListAsync();
            Assert.Equal("none", strMapped[0]);
        }

        /// <summary>
        /// 表达式能力：子查询——Any/All/Exists、IN(子查询)、NOT IN
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestLambdaSubQueryAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var orderHeaderRepository = serviceProvider.GetService<IOrderHeaderRepository>();
            var orderDetailRepository = serviceProvider.GetService<IOrderDetailRepository>();
            var name = GetRandomName();

            //h1有2个明细(1,2)、h2无明细、h3有1个明细(数量0)
            var h1 = new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 1, CustomerId = 1 };
            var h2 = new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 2, CustomerId = 2 };
            var h3 = new OrderHeader() { CreateTime = DateTime.Now, OrderNo = name, State = 3, CustomerId = 3 };
            await orderHeaderRepository.InsertAsync(new List<OrderHeader>() { h1, h2, h3 });
            await orderDetailRepository.InsertAsync(new List<OrderDetail>()
            {
                new OrderDetail() { OrderHeaderId = h1.Id, ProductName = "A", Quantity = 1, State = 1 },
                new OrderDetail() { OrderHeaderId = h1.Id, ProductName = "B", Quantity = 2, State = 1 },
                new OrderDetail() { OrderHeaderId = h3.Id, ProductName = "C", Quantity = 0, State = 1 },
            });

            //IN(子查询)：存在明细的订单 → h1、h3
            var hasDetail = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => orderDetailRepository.Select(d => d.OrderHeaderId).Contains(x.Id))
                .OrderBy(x => x.State)
                .ToListAsync();
            Assert.Equal(new List<int>() { 1, 3 }, hasDetail.Select(x => x.State).ToList());

            //NOT IN：没有明细的订单 → h2
            var noDetail = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => !orderDetailRepository.Select(d => d.OrderHeaderId).Contains(x.Id))
                .ToListAsync();
            Assert.Single(noDetail);
            Assert.Equal(h2.Id, noDetail[0].Id);

            //EXISTS(带谓词)：存在数量>1明细的订单 → h1
            var anyBig = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => orderDetailRepository.Where(d => d.OrderHeaderId == x.Id).Any(d => d.Quantity > 1))
                .ToListAsync();
            Assert.Single(anyBig);
            Assert.Equal(h1.Id, anyBig[0].Id);

            //EXISTS(无谓词)：有任意明细 → h1、h3
            var anyDetail = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => orderDetailRepository.Where(d => d.OrderHeaderId == x.Id).Any())
                .OrderBy(x => x.State)
                .ToListAsync();
            Assert.Equal(new List<int>() { 1, 3 }, anyDetail.Select(x => x.State).ToList());

            //全称量词：所有明细数量>0 → h1、h2（h2无明细，空集上All为真）
            var allPositive = await orderHeaderRepository
                .Where(x => x.OrderNo == name)
                .Where(x => orderDetailRepository.Where(d => d.OrderHeaderId == x.Id).All(d => d.Quantity > 0))
                .OrderBy(x => x.State)
                .ToListAsync();
            Assert.Equal(new List<int>() { 1, 2 }, allPositive.Select(x => x.State).ToList());
        }

        private void InitGovernanceTable()
        {
            var dbGenerator = serviceProvider.GetService<IDbGenerator1>();
            var sqls = dbGenerator.GenerateSql(new List<Type>() { typeof(GovernanceTable) });
            foreach (var sql in sqls)
            {
                dbGenerator.ExecuteGenerateSql(sql);
            }
        }

        /// <summary>
        /// 数据治理：软删除——Delete打IsDeleted标而非物理删，查询自动过滤，裸视角可见物理行
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceSoftDeleteAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceTable();
            var repository = serviceProvider.GetService<IGovernanceTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceTableRawRepository>();
            var name = GetRandomName();

            var h1 = new GovernanceTable() { Name = name, TenantId = 1, Version = 0 };
            var h2 = new GovernanceTable() { Name = name, TenantId = 1, Version = 0 };
            var h3 = new GovernanceTable() { Name = name, TenantId = 1, Version = 0 };
            await repository.InsertAsync(new List<GovernanceTable>() { h1, h2, h3 });

            //实体删除：软删除打标
            var deleted = await repository.DeleteAsync(h2);
            Assert.Equal(1, deleted);

            //链式查询自动过滤软删除行
            var visible = await repository.Where(x => x.Name == name).OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(2, visible.Count);
            Assert.Equal(h1.Id, visible[0].Id);
            Assert.Equal(h3.Id, visible[1].Id);

            //Get按id也过滤
            var ghost = await repository.GetAsync(h2.Id);
            Assert.Null(ghost);

            //裸视角：物理行还在，只是IsDeleted=true、版本未变
            var raw = await rawRepository.GetAsync(h2.Id);
            Assert.NotNull(raw);
            Assert.True(raw.IsDeleted);
            Assert.Equal(0, raw.Version);

            //重复删除：0行
            var deletedAgain = await repository.DeleteAsync(h2);
            Assert.Equal(0, deletedAgain);

            //条件删除（链式Delete）：也是软删除
            var deletedByPredicate = await repository.DeleteAsync(x => x.Id == h3.Id);
            Assert.Equal(1, deletedByPredicate);
            var rawH3 = await rawRepository.GetAsync(h3.Id);
            Assert.NotNull(rawH3);
            Assert.True(rawH3.IsDeleted);

            //对软删除行更新：乐观锁实体下0行并抛并发异常（行已被修改/删除）
            await Assert.ThrowsAsync<ConcurrencyException>(async () => await repository.UpdateAsync(h2));

            //最终只剩h1可见
            var final = await repository.Where(x => x.Name == name).ToListAsync();
            Assert.Single(final);
            Assert.Equal(h1.Id, final[0].Id);
        }

        /// <summary>
        /// 数据治理：全局过滤器（多租户）——按注册类型自动过滤、捕获值每次翻译重新求值、只影响注册类型
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceGlobalFilterAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceTable();
            var repository = serviceProvider.GetService<IGovernanceTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceTableRawRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            var name = GetRandomName();

            var t1 = new GovernanceTable() { Name = name, TenantId = 1, Version = 0 };
            var t2 = new GovernanceTable() { Name = name, TenantId = 2, Version = 0 };
            var t3 = new GovernanceTable() { Name = name, TenantId = 3, Version = 0 };
            await repository.InsertAsync(new List<GovernanceTable>() { t1, t2, t3 });

            //注册租户过滤器（捕获局部变量）
            var currentTenantId = 2;
            databaseUnit.AddGlobalFilter<GovernanceTable>(x => x.TenantId == currentTenantId);

            //链式查询只看到当前租户
            var tenantRows = await repository.Where(x => x.Name == name).ToListAsync();
            Assert.Single(tenantRows);
            Assert.Equal(t2.Id, tenantRows[0].Id);

            //Get按id同样过滤
            Assert.Null(await repository.GetAsync(t1.Id));
            Assert.NotNull(await repository.GetAsync(t2.Id));

            //捕获值变化后重新求值（防止SQL模板缓存导致租户陈旧）
            currentTenantId = 3;
            var movedRows = await repository.Where(x => x.Name == name).ToListAsync();
            Assert.Single(movedRows);
            Assert.Equal(t3.Id, movedRows[0].Id);
            Assert.Null(await repository.GetAsync(t2.Id));

            //被过滤掉的行更新/删除不生效（更新0行抛并发异常、条件删除0行）
            await Assert.ThrowsAsync<ConcurrencyException>(async () => await repository.UpdateAsync(t1));
            var deleted = await repository.DeleteAsync(x => x.Id == t1.Id);
            Assert.Equal(0, deleted);

            //过滤器只作用于注册类型：裸视角仍看到全部3行
            var rawRows = await rawRepository.Where(x => x.Name == name).ToListAsync();
            Assert.Equal(3, rawRows.Count);
        }

        /// <summary>
        /// 数据治理：乐观锁——Update自动版本+1，携带旧版本更新0行并抛ConcurrencyException
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceConcurrencyAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceTable();
            var repository = serviceProvider.GetService<IGovernanceTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceTableRawRepository>();
            var name = GetRandomName();

            var entity = new GovernanceTable() { Name = name, TenantId = 1, Version = 0 };
            await repository.InsertAsync(entity);

            //正常更新：版本+1
            var read = await repository.GetAsync(entity.Id);
            Assert.NotNull(read);
            Assert.Equal(0, read.Version);
            read.Name = name + "-u1";
            var updated = await repository.UpdateAsync(read);
            Assert.Equal(1, updated);

            var afterFirst = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(1, afterFirst.Version);
            Assert.Equal(name + "-u1", afterFirst.Name);

            //携带旧版本（0）更新：并发冲突
            var stale = new GovernanceTable()
            {
                Id = entity.Id,
                Name = name + "-stale",
                TenantId = 1,
                IsDeleted = false,
                Version = 0
            };
            await Assert.ThrowsAsync<ConcurrencyException>(async () => await repository.UpdateAsync(stale));

            //冲突后数据不变
            var unchanged = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(1, unchanged.Version);
            Assert.Equal(name + "-u1", unchanged.Name);

            //携带新版本（1）更新：成功并再+1
            stale.Version = 1;
            var updatedAgain = await repository.UpdateAsync(stale);
            Assert.Equal(1, updatedAgain);
            var afterSecond = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(2, afterSecond.Version);
            Assert.Equal(name + "-stale", afterSecond.Name);
        }

        private void InitGovernanceFluentTable()
        {
            var dbGenerator = serviceProvider.GetService<IDbGenerator1>();
            var sqls = dbGenerator.GenerateSql(new List<Type>() { typeof(GovernanceFluentTable) });
            foreach (var sql in sqls)
            {
                dbGenerator.ExecuteGenerateSql(sql);
            }
        }

        /// <summary>
        /// 数据治理：fluent 注册软删除——EnableSoftDelete 指定自定义标记属性（DeletedFlag），
        /// 不实现 ISoftDelete 的实体同样获得软删除语义，未注册类型不受影响
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceFluentSoftDeleteAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceFluentTable();
            var repository = serviceProvider.GetService<IGovernanceFluentTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceFluentTableRawRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            //fluent 注册：软删除标记属性为 DeletedFlag（非 IsDeleted，验证选择器通用性）
            databaseUnit.EnableSoftDelete<GovernanceFluentTable>(x => x.DeletedFlag);
            var name = GetRandomName();

            var h1 = new GovernanceFluentTable() { Name = name, Version = 0 };
            var h2 = new GovernanceFluentTable() { Name = name, Version = 0 };
            await repository.InsertAsync(new List<GovernanceFluentTable>() { h1, h2 });

            //实体删除：软删除打标
            var deleted = await repository.DeleteAsync(h2);
            Assert.Equal(1, deleted);

            //自动过滤 + Get过滤
            var visible = await repository.Where(x => x.Name == name).ToListAsync();
            Assert.Single(visible);
            Assert.Equal(h1.Id, visible[0].Id);
            Assert.Null(await repository.GetAsync(h2.Id));

            //裸视角：物理行还在，DeletedFlag=true
            var raw = await rawRepository.GetAsync(h2.Id);
            Assert.NotNull(raw);
            Assert.True(raw.DeletedFlag);

            //重复删除0行；条件删除（链式Delete）同样软删除
            Assert.Equal(0, await repository.DeleteAsync(h2));
            Assert.Equal(1, await repository.DeleteAsync(x => x.Id == h1.Id));
            var rawH1 = await rawRepository.GetAsync(h1.Id);
            Assert.NotNull(rawH1);
            Assert.True(rawH1.DeletedFlag);
            Assert.Empty(await repository.Where(x => x.Name == name).ToListAsync());
        }

        /// <summary>
        /// 数据治理：fluent 注册乐观锁——EnableConcurrencyCheck 指定版本属性，
        /// 版本自动+1、携带旧版本更新抛 ConcurrencyException
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceFluentConcurrencyAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceFluentTable();
            var repository = serviceProvider.GetService<IGovernanceFluentTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceFluentTableRawRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;
            databaseUnit.EnableConcurrencyCheck<GovernanceFluentTable>(x => x.Version);
            var name = GetRandomName();

            var entity = new GovernanceFluentTable() { Name = name, Version = 0 };
            await repository.InsertAsync(entity);

            //正常更新：版本+1
            var read = await repository.GetAsync(entity.Id);
            Assert.Equal(0, read.Version);
            read.Name = name + "-u1";
            Assert.Equal(1, await repository.UpdateAsync(read));
            var afterFirst = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(1, afterFirst.Version);

            //携带旧版本更新：并发冲突
            var stale = new GovernanceFluentTable()
            {
                Id = entity.Id,
                Name = name + "-stale",
                DeletedFlag = false,
                Version = 0
            };
            await Assert.ThrowsAsync<ConcurrencyException>(async () => await repository.UpdateAsync(stale));
            var unchanged = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(1, unchanged.Version);

            //携带新版本更新：成功并再+1
            stale.Version = 1;
            Assert.Equal(1, await repository.UpdateAsync(stale));
            var afterSecond = await rawRepository.GetAsync(entity.Id);
            Assert.Equal(2, afterSecond.Version);
            Assert.Equal(name + "-stale", afterSecond.Name);
        }

        /// <summary>
        /// 数据治理：批量注册——按属性名约定扫描程序集一次注册全部实体，
        /// 类型过滤器可排除不需要的类型（如裸视角实体），显式单类型注册优先
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestGovernanceBatchRegistrationAsync(DbType dbType)
        {
            ChangeDb(dbType);
            InitGovernanceFluentTable();
            var repository = serviceProvider.GetService<IGovernanceFluentTableRepository>();
            var rawRepository = serviceProvider.GetService<IGovernanceFluentTableRawRepository>();
            var repositoryOption = serviceProvider.GetService<RepositoryOption>();
            var databaseUnit = repositoryOption.DatabaseUnits.First().Value;

            //批量注册：扫描测试程序集，属性名约定 + 过滤器排除裸视角实体（名字以Raw结尾）
            var assembly = typeof(GovernanceFluentTable).Assembly;
            Func<Type, bool> typeFilter = t => !t.Name.EndsWith("Raw");
            databaseUnit.EnableSoftDelete(assembly, "DeletedFlag", typeFilter);
            databaseUnit.EnableConcurrencyCheck(assembly, "Version", typeFilter);
            var name = GetRandomName();

            var h1 = new GovernanceFluentTable() { Name = name, Version = 0 };
            var h2 = new GovernanceFluentTable() { Name = name, Version = 0 };
            await repository.InsertAsync(new List<GovernanceFluentTable>() { h1, h2 });

            //软删除语义（批量注册生效）
            Assert.Equal(1, await repository.DeleteAsync(h2));
            var visible = await repository.Where(x => x.Name == name).ToListAsync();
            Assert.Single(visible);
            Assert.Equal(h1.Id, visible[0].Id);
            Assert.Null(await repository.GetAsync(h2.Id));

            //过滤器排除的类型不受影响：裸视角能看到全部2行，删除只打标
            var rawRows = await rawRepository.Where(x => x.Name == name).ToListAsync();
            Assert.Equal(2, rawRows.Count);
            var rawH2 = await rawRepository.GetAsync(h2.Id);
            Assert.True(rawH2.DeletedFlag);

            //乐观锁语义（批量注册生效）
            var read = await repository.GetAsync(h1.Id);
            read.Name = name + "-u1";
            Assert.Equal(1, await repository.UpdateAsync(read));
            var afterFirst = await rawRepository.GetAsync(h1.Id);
            Assert.Equal(1, afterFirst.Version);

            var stale = new GovernanceFluentTable()
            {
                Id = h1.Id,
                Name = name + "-stale",
                DeletedFlag = false,
                Version = 0
            };
            await Assert.ThrowsAsync<ConcurrencyException>(async () => await repository.UpdateAsync(stale));
            stale.Version = 1;
            Assert.Equal(1, await repository.UpdateAsync(stale));
            var afterSecond = await rawRepository.GetAsync(h1.Id);
            Assert.Equal(2, afterSecond.Version);
        }

        /// <summary>
        /// 快速批量更新：按主键批量更新非键列（不走乐观锁版本语义），类型覆盖Guid/枚举/可空列，空列表为no-op
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public async Task TestFastBatchUpdateAsync(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var name = GetRandomName();

            //3行覆盖可空/枚举/Guid/小数等类型（普通插入回填id，快速插入不回填）
            var list = new List<NullableTable>()
            {
                new NullableTable() { String2 = name + "1", Int2 = 1, Bool2 = true, Guid2 = Guid.NewGuid(), Enum2 = SummerBoot.Test.Model.Enum2.x },
                new NullableTable() { String2 = name + "2", Int2 = 2, Decimal2 = 2.5m, DateTime2 = DateTime.Now },
                new NullableTable() { String2 = name + "3", Int2 = 3 },
            };
            await nullableTableRepository.InsertAsync(list);

            //批量更新：只改String2/Int2，其余列原样写回
            foreach (var item in list)
            {
                item.String2 = item.String2 + "-updated";
                item.Int2 = item.Int2 + 100;
            }
            await nullableTableRepository.FastBatchUpdateAsync(list);

            var result = await nullableTableRepository.Where(x => x.String2 != null && x.String2.StartsWith(name))
                .OrderBy(x => x.Int2).ToListAsync();
            Assert.Equal(3, result.Count);
            Assert.Equal(101, result[0].Int2);
            Assert.Equal(name + "1-updated", result[0].String2);
            Assert.Equal(102, result[1].Int2);
            Assert.Equal(name + "2-updated", result[1].String2);
            Assert.Equal(103, result[2].Int2);

            //未赋值的列保持null、Guid/枚举/小数round-trip
            Assert.Null(result[2].Bool2);
            Assert.Equal(list[0].Guid2, result[0].Guid2);
            Assert.Equal(list[0].Enum2, result[0].Enum2);
            Assert.Equal(list[1].Decimal2, result[1].Decimal2);

            //空列表为no-op
            await nullableTableRepository.FastBatchUpdateAsync(new List<NullableTable>());
        }

        /// <summary>
        /// 快速批量更新（同步版）：与FastBatchUpdateAsync语义一致
        /// </summary>
        [Theory]
        [InlineData(DbType.MySql)]
        [InlineData(DbType.Pgsql)]
        [InlineData(DbType.Oracle)]
        [InlineData(DbType.SqlServer)]
        [InlineData(DbType.Sqlite)]
        public void TestFastBatchUpdate(DbType dbType)
        {
            ChangeDb(dbType);
            var nullableTableRepository = serviceProvider.GetService<INullableTableRepository>();
            var name = GetRandomName();

            var list = new List<NullableTable>()
            {
                new NullableTable() { String2 = name + "1", Int2 = 1, Bool2 = true, Guid2 = Guid.NewGuid(), Enum2 = SummerBoot.Test.Model.Enum2.x },
                new NullableTable() { String2 = name + "2", Int2 = 2, Decimal2 = 2.5m, DateTime2 = DateTime.Now },
                new NullableTable() { String2 = name + "3", Int2 = 3 },
            };
            nullableTableRepository.Insert(list);

            foreach (var item in list)
            {
                item.String2 = item.String2 + "-updated";
                item.Int2 = item.Int2 + 100;
            }
            nullableTableRepository.FastBatchUpdate(list);

            var result = nullableTableRepository.GetAll().Where(x => x.String2 != null && x.String2.StartsWith(name))
                .OrderBy(x => x.Int2).ToList();
            Assert.Equal(3, result.Count);
            Assert.Equal(101, result[0].Int2);
            Assert.Equal(name + "1-updated", result[0].String2);
            Assert.Equal(103, result[2].Int2);
            Assert.Null(result[2].Bool2);
            Assert.Equal(list[0].Guid2, result[0].Guid2);
            Assert.Equal(list[0].Enum2, result[0].Enum2);

            //空列表为no-op
            nullableTableRepository.FastBatchUpdate(new List<NullableTable>());
        }
    }
}
