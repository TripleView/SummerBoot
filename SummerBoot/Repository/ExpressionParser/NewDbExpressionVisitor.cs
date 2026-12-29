using SqlParser.Net;
using SqlParser.Net.Ast;
using SqlParser.Net.Ast.Expression;
using SummerBoot.Core;
using SummerBoot.Repository.Attributes;
using SummerBoot.Repository.Core;
using SummerBoot.Repository.ExpressionParser.Base;
using SummerBoot.Repository.ExpressionParser.Parser;
using SummerBoot.Repository.ExpressionParser.Util;
using SummerBoot.Repository.MultiQuery;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

namespace SummerBoot.Repository.ExpressionParser;

public class NewDbExpressionVisitor : ExpressionVisitor
{
    private DbType dbType;

    private static ConcurrentDictionary<string, SqlUpdateExpression> sqlUpdateExpressionDic =
        new ConcurrentDictionary<string, SqlUpdateExpression>();

    private static ConcurrentDictionary<string, List<ColumnInfo>> sqlExpressionKeyColumnDic =
        new ConcurrentDictionary<string, List<ColumnInfo>>();

    private static ConcurrentDictionary<string, SqlDeleteExpression> sqlDeleteExpressionDic =
        new ConcurrentDictionary<string, SqlDeleteExpression>();

    public static ConcurrentDictionary<string, DbQueryResult> DbQueryResultDic =
        new ConcurrentDictionary<string, DbQueryResult>();

    private bool isMysql;
    private bool isSqlServer;
    private bool isOracle;
    private bool isSqlite;
    private bool isPgsql;

    private bool useBareColumn;

    //keyed by table expression reference: several entity types may map to the same table name
    private readonly Dictionary<SqlTableExpression, Type> tableExpressionToEntityTypeMap = new Dictionary<SqlTableExpression, Type>();


    public NewDbExpressionVisitor(DatabaseUnit databaseUnit)
    {
        this.databaseUnit = databaseUnit;
        var databaseType = databaseUnit.DatabaseType;
        leftQualifiers = databaseUnit.LeftQualifiers;
        rightQualifiers = databaseUnit.RightQualifiers;
        prefix = databaseUnit.ParameterNamePrefix;

        switch (databaseType)
        {
            case DatabaseType.SqlServer:
                dbType = DbType.SqlServer;
                isSqlServer = true;
                lengthName = "len";
                break;
            case DatabaseType.Mysql:
                dbType = DbType.MySql;
                isMysql = true;
                lengthName = "length";
                break;
            case DatabaseType.Oracle:
                dbType = DbType.Oracle;
                isOracle = true;
                lengthName = "length";
                break;
            case DatabaseType.Sqlite:
                dbType = DbType.Sqlite;
                isSqlite = true;
                lengthName = "length";
                break;
            case DatabaseType.Pgsql:
                dbType = DbType.Pgsql;
                isPgsql = true;
                lengthName = "length";
                break;
        }
    }

    private Stack<VisitorScope> scopes = new Stack<VisitorScope>();

    private VisitorContext context = new VisitorContext();

    private static readonly ConcurrentDictionary<ExpressionType, string> nodeTypeMappings =
        new ConcurrentDictionary<ExpressionType, string>
        {
            [ExpressionType.Add] = "+",
            [ExpressionType.And] = "AND",
            [ExpressionType.AndAlso] = "AND",
            [ExpressionType.Divide] = "/",
            [ExpressionType.Equal] = "=",
            [ExpressionType.ExclusiveOr] = "^",
            [ExpressionType.GreaterThan] = ">",
            [ExpressionType.GreaterThanOrEqual] = ">=",
            [ExpressionType.LessThan] = "<",
            [ExpressionType.LessThanOrEqual] = "<=",
            [ExpressionType.Modulo] = "%",
            [ExpressionType.Multiply] = "*",
            [ExpressionType.Negate] = "-",
            [ExpressionType.Not] = "NOT",
            [ExpressionType.NotEqual] = "<>",
            [ExpressionType.Or] = "OR",
            [ExpressionType.OrElse] = "OR",
            [ExpressionType.Subtract] = "-"
        };

    private static readonly ConcurrentDictionary<ExpressionType, SqlBinaryOperator> nodeTypeSqlBinaryOperatorsMappings =
        new ConcurrentDictionary<ExpressionType, SqlBinaryOperator>
        {
            [ExpressionType.Add] = SqlBinaryOperator.Add,
            [ExpressionType.And] = SqlBinaryOperator.And,
            [ExpressionType.AndAlso] = SqlBinaryOperator.And,
            [ExpressionType.Divide] = SqlBinaryOperator.Divide,
            [ExpressionType.Equal] = SqlBinaryOperator.EqualTo,
            [ExpressionType.ExclusiveOr] = SqlBinaryOperator.BitwiseXor,
            [ExpressionType.GreaterThan] = SqlBinaryOperator.GreaterThen,
            [ExpressionType.GreaterThanOrEqual] = SqlBinaryOperator.GreaterThenOrEqualTo,
            [ExpressionType.LessThan] = SqlBinaryOperator.LessThen,
            [ExpressionType.LessThanOrEqual] = SqlBinaryOperator.LessThenOrEqualTo,
            [ExpressionType.Modulo] = SqlBinaryOperator.Mod,
            [ExpressionType.Multiply] = SqlBinaryOperator.Multiply,
            [ExpressionType.Negate] = SqlBinaryOperator.Sub,
            [ExpressionType.Not] = SqlBinaryOperator.IsNot,
            [ExpressionType.NotEqual] = SqlBinaryOperator.NotEqualTo,
            [ExpressionType.Or] = SqlBinaryOperator.Or,
            [ExpressionType.OrElse] = SqlBinaryOperator.Or,
            [ExpressionType.Subtract] = SqlBinaryOperator.Sub
        };

    private Stack<string> methodCallStack = new Stack<string>();
    private List<string> lastMethodCalls = new List<string>();

    /// <summary>
    /// 当前处理的方法名称，比如select，where
    /// </summary>
    private string MethodName => methodCallStack.Count > 0 ? methodCallStack.Peek() : "";

    private bool SearchFromTop(string functionName)
    {
        if (methodCallStack.Count > 0)
        {
            foreach (var se in methodCallStack)
            {
                if (se == functionName)
                {
                    return true;
                }
            }
        }

        return false;
    }


    private bool CheckTopItem(string functionName)
    {
        if (methodCallStack.Count > 0)
        {
            return methodCallStack.Last() == functionName;
        }

        return false;
    }

    #region 本次新增

    protected DatabaseUnit databaseUnit;
    private readonly DynamicParameters parameters = new DynamicParameters();

    /// <summary>
    /// Mapping of Table Names to Table Information
    /// 表名到表信息的映射
    /// </summary>
    private ConcurrentDictionary<string, TableInfo> tableNameToTableInfoMap =
        new ConcurrentDictionary<string, TableInfo>();

    /// <summary>
    /// 类型限定名到表信息的映射
    /// Mapping of type qualified names to table information
    /// </summary>
    private static ConcurrentDictionary<string, TableInfo> classNameToTableInfoMap =
        new ConcurrentDictionary<string, TableInfo>();

    /// <summary>
    /// 表名到表别名的映射
    /// Mapping from table name to table alias
    /// </summary>
    private ConcurrentDictionary<string, string> tableNameToTableAliasMap = new ConcurrentDictionary<string, string>();

    private ConcurrentDictionary<Guid, string> sqlExpressionIdToAliasMap = new ConcurrentDictionary<Guid, string>();

    /// <summary>
    /// 类型限定名到SqlTableExpression的映射
    /// Mapping of type qualified names to SqlTableExpression
    /// </summary>
    private static ConcurrentDictionary<string, SqlTableExpression> classNameToSqlTableExpressionMap =
        new ConcurrentDictionary<string, SqlTableExpression>();

    /// <summary>
    /// Qualifiers for identifiers
    /// 标识符的限定符
    /// </summary>
    private string leftQualifiers;

    /// <summary>
    /// Qualifiers for identifiers
    /// 标识符的限定符
    /// </summary>
    private string rightQualifiers;

    /// <summary>
    /// Parameter prefix
    /// 参数前缀，如@,:
    /// </summary>
    private string prefix;

    /// <summary>
    /// Database method name mapped to string length
    /// 字符串length映射的数据库方法名
    /// </summary>
    private string lengthName;

    #endregion

    /// <summary>
    /// 上一次处理的方法名称
    /// </summary>
    private string LastMethodName => lastMethodCalls.LastOrDefault();

    private int index = -1;

    #region 表名参数名生成管理

    private int tableIndex = -1;
    private int parameterIndex = -1;

    /// <summary>
    /// Get table alias
    /// 获取表别名
    /// </summary>
    public string GetTableAlias()
    {
        tableIndex++;
        return "p" + tableIndex;
    }

    /// <summary>
    /// Get parameter alias
    /// 获取参数别名
    /// </summary>
    /// <returns></returns>
    public string GetParameterAlias()
    {
        parameterIndex++;
        return "y" + parameterIndex;
    }

    #endregion

    public override Expression Visit(Expression exp)
    {
        index++;
        var tempIndex = index;
        var result = base.Visit(exp);

        if (tempIndex == 0)
        {
            if (result is WrapperExpression wrapperExpression)
            {
                //在没有选择字段的情况下，默认所有字段
                AddDefaultColumns(wrapperExpression.SqlExpression);
                wrapperExpression.Parameters = this.parameters;
            }
        }

        return result;
    }

    protected override Expression VisitLambda<T>(Expression<T> node)
    {
        try
        {
            var kind = GetVisitorScopeKind(node.Parameters[0].Type);
            scopes.Push(new VisitorScope()
            {
                ScopeKind = kind,
                ParameterExpression = node.Parameters[0]
            });
            // 仅访问 lambda 的体（Body），不访问参数（Parameters）
            var newBody = Visit(node.Body);
            return newBody; // 保留原参数
        }
        finally
        {
            scopes.Pop();
        }
    }

    /// <summary>
    /// 获取作用域类型
    /// </summary>
    /// <param name="parameterType"></param>
    /// <returns></returns>
    private VisitorScopeKind GetVisitorScopeKind(Type parameterType)
    {
        if (this.context.GroupKeyType != null && this.context.GroupKeyType == parameterType)
        {
            return VisitorScopeKind.GroupBy;
        }

        //groupBy里的select、having的lambda参数为IGroupContext<,>或IGrouping<,>，比如x=>x.Sum(y=>y.Id)>0
        if (this.context.GroupKeyType != null && parameterType.IsGenericType)
        {
            var genericTypeDefinition = parameterType.GetGenericTypeDefinition();
            var isGroupContextType = genericTypeDefinition == typeof(IGroupContext<,>) ||
                                     genericTypeDefinition.FullName == "System.Linq.IGrouping`2";
            if (isGroupContextType && parameterType.GetGenericArguments()[0] == this.context.GroupKeyType)
            {
                return VisitorScopeKind.GroupBy;
            }
        }

        return VisitorScopeKind.Table;
    }

    /// <summary>
    /// 判断是否为group by里的聚合函数，比如x.Sum(y=>y.Id)、x.Count()、x.Max(y=>y.T1.CustomerId)
    /// </summary>
    private bool TryVisitGroupAggregate(MethodCallExpression node, out Expression result)
    {
        result = null;
        //实例方法形式，比如x.Sum(y => y.Id)，接收者在node.Object上
        Expression receiver = node.Object;
        //扩展方法形式，比如Enumerable.Max(x, y => y.T1.CustomerId)，接收者在第一个参数上
        if (receiver == null && node.Arguments.Count > 0)
        {
            receiver = node.Arguments[0];
        }

        if (receiver is not ParameterExpression parameterExpression)
        {
            return false;
        }

        if (!scopes.Any(x => x.ScopeKind == VisitorScopeKind.GroupBy && x.ParameterExpression == parameterExpression))
        {
            return false;
        }

        var methodName = node.Method.Name;
        var functionName = methodName;
        if (methodName == nameof(Queryable.Average))
        {
            functionName = "Avg";
        }

        SqlExpression body;
        var selectorArgument = node.Arguments.LastOrDefault(x => this.StripQuotes(x) is LambdaExpression);
        if (selectorArgument != null)
        {
            var lambda = (LambdaExpression)this.StripQuotes(selectorArgument);
            var columnExpression = this.Visit(lambda);
            var columnSqlExpression = GetSqlExpression(columnExpression);
            //count(y => y.T2.Id > 0)这种谓词形式，翻译为count(case when <条件> then 1 end)
            if (methodName == nameof(Queryable.Count) && lambda.ReturnType == typeof(bool))
            {
                body = new SqlCaseExpression()
                {
                    DbType = dbType,
                    Items = new List<SqlCaseItemExpression>()
                    {
                        new SqlCaseItemExpression()
                        {
                            DbType = dbType,
                            Condition = ConvertBooleanValueToSqlBinaryExpression(columnSqlExpression),
                            Value = GetSqlNumberExpression(1)
                        }
                    }
                };
            }
            else
            {
                body = columnSqlExpression;
            }
        }
        else if (methodName == nameof(Queryable.Count))
        {
            //比如x.Count()，没有选择器时，取group by的最后一列
            body = this.context.GroupByColumns.Last();
        }
        else
        {
            return false;
        }

        var sqlFunctionCallExpression = new SqlFunctionCallExpression()
        {
            Name = new SqlIdentifierExpression()
            {
                Value = functionName
            },
            Arguments = new List<SqlExpression>()
            {
                body
            }
        };
        result = GetWrapperExpression(sqlFunctionCallExpression);
        return true;
    }

    /// <summary>
    /// 取查询链的源：标记方法形态取Arguments[0]，实例调用形态（表达式树里直接调用仓储接口方法）取Object
    /// </summary>
    private Expression GetQuerySourceArgument(MethodCallExpression node)
    {
        return node.Object ?? node.Arguments[0];
    }

    /// <summary>
    /// 取查询链源之外的实参（lambda、常量参数等）
    /// </summary>
    private List<Expression> GetQueryExtraArguments(MethodCallExpression node)
    {
        return node.Object != null ? node.Arguments.ToList() : node.Arguments.Skip(1).ToList();
    }

    /// <summary>
    /// 子查询算子翻译：Any→EXISTS、All→NOT EXISTS(条件取反)、Contains→IN(子查询)。
    /// 仅当调用目标是"仓储链"（链根是仓储）时生效，内存集合的Any/Contains不受影响
    /// </summary>
    private bool TryVisitSubQueryOperator(MethodCallExpression node, out Expression result)
    {
        result = null;
        var methodName = node.Method.Name;
        if (methodName != "Any" && methodName != "All" && methodName != "Contains")
        {
            return false;
        }

        //实例调用取Object，扩展调用取第一个参数
        var sourceChain = node.Object ?? node.Arguments.FirstOrDefault();
        if (sourceChain == null || !IsQueryChainRooted(sourceChain))
        {
            return false;
        }

        if (this.Visit(sourceChain) is not WrapperExpression subWrapper ||
            subWrapper.SqlExpression is not SqlSelectExpression subSelectExpression)
        {
            return false;
        }

        if (methodName == "Contains")
        {
            //item IN (SELECT ...)：要求子查询是单列投影
            if (node.Arguments.Count < 2 ||
                subSelectExpression.Query is not SqlSelectQueryExpression { Columns.Count: 1 })
            {
                throw new NotSupportedException(
                    "Contains子查询要求单列投影，如 orderDetailRepository.Select(d => d.OrderHeaderId).Contains(x.Id)");
            }

            var itemSql = ConvertFixedValueExpressionToSqlVariableExpression(
                GetSqlExpression(this.Visit(node.Arguments[node.Arguments.Count - 1])));
            result = GetWrapperExpression(new SqlInExpression()
            {
                DbType = dbType,
                Body = itemSql,
                SubQuery = subSelectExpression
            });
            return true;
        }

        //Any / All：谓词合并进子查询的where
        var predicateArgument = node.Object != null
            ? node.Arguments.FirstOrDefault()
            : node.Arguments.Skip(1).FirstOrDefault();
        if (predicateArgument != null)
        {
            var lambda = (LambdaExpression)this.StripQuotes(predicateArgument);
            var predSql = ConvertBooleanValueToSqlBinaryExpression(GetSqlExpression(this.Visit(lambda)));
            if (methodName == "All")
            {
                //All(predicate) ≡ NOT EXISTS(... WHERE NOT predicate)
                predSql = new SqlNotExpression()
                {
                    DbType = dbType,
                    Body = predSql
                };
            }

            subSelectExpression = (SqlSelectExpression)MergeWhereIntoMainSqlExpression(subSelectExpression, predSql);
        }

        EnsureSubQueryColumns(subSelectExpression);
        result = GetWrapperExpression(new SqlExistsExpression()
        {
            DbType = dbType,
            Body = subSelectExpression,
            IsNot = methodName == "All"
        });
        return true;
    }

    /// <summary>
    /// 判断表达式是否是"仓储链"（沿方法链下探到仓储根，支持常量仓储与闭包变量仓储）
    /// </summary>
    private bool IsQueryChainRooted(Expression source)
    {
        var current = source;
        while (current is MethodCallExpression methodCallExpression)
        {
            current = methodCallExpression.Object ?? methodCallExpression.Arguments.FirstOrDefault();
            if (current == null)
            {
                return false;
            }
        }

        if (current is ConstantExpression { Value: IBaseLambdaRepository })
        {
            return true;
        }

        if (GetMemberExpressionLastExpression(current) is not ConstantExpression)
        {
            return false;
        }

        try
        {
            return GetValue(current) is IBaseLambdaRepository;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// EXISTS子查询允许无投影（按SELECT *处理），IN子查询要求单列投影
    /// </summary>
    private void EnsureSubQueryColumns(SqlSelectExpression selectExpression)
    {
        if (selectExpression.Query is SqlSelectQueryExpression query && query.Columns.Count == 0)
        {
            query.Columns.Add(new SqlSelectItemExpression()
            {
                Body = new SqlAllColumnExpression()
            });
        }
    }

    /// <summary>
    /// 解析group by里的key，比如x.Key、x.Key.OrderNo
    /// </summary>
    private bool TryVisitGroupKey(MemberExpression memberExpression, out Expression result)
    {
        result = null;

        //x.Key这种形式，取group by的最后一列
        if (memberExpression.Member.Name == "Key" &&
            memberExpression.Expression is ParameterExpression parameterExpression)
        {
            if (!scopes.Any(x => x.ScopeKind == VisitorScopeKind.GroupBy && x.ParameterExpression == parameterExpression))
            {
                return false;
            }

            result = GetWrapperExpression(this.context.GroupByColumns.Last());
            return true;
        }

        //x.Key.OrderNo这种形式，多列key时按成员名取对应的group by列
        if (memberExpression.Expression is MemberExpression parentMemberExpression &&
            parentMemberExpression.Member.Name == "Key" &&
            parentMemberExpression.Expression is ParameterExpression parameterExpression2)
        {
            if (!scopes.Any(x => x.ScopeKind == VisitorScopeKind.GroupBy && x.ParameterExpression == parameterExpression2))
            {
                return false;
            }

            var memberName = memberExpression.Member.Name;
            var keyProperties = this.context.GroupKeyType?.GetProperties() ?? Array.Empty<PropertyInfo>();
            var index = -1;
            for (var i = 0; i < keyProperties.Length; i++)
            {
                if (keyProperties[i].Name == memberName)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0 || index >= this.context.GroupByColumns.Count)
            {
                throw new NotSupportedException($"can not find group by key member {memberName}");
            }

            result = GetWrapperExpression(this.context.GroupByColumns[index]);
            return true;
        }

        return false;
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var method = node.Method;
        var methodName = method.Name;
        var lastMethodCallName = "";
        Expression result = null;
        methodCallStack.Push(methodName);

        //子查询算子：Any/All/Contains 作用在"仓储链"上时翻译为 EXISTS / IN(子查询)，
        //作用在内存集合上时返回false走原有路径
        if (TryVisitSubQueryOperator(node, out var subQueryResult))
        {
            lastMethodCallName = methodCallStack.Pop();
            lastMethodCalls.Add(lastMethodCallName);
            return subQueryResult;
        }

        switch (methodName)
        {
            case nameof(RepositoryMethodsCache.SetValue):
                result = this.VisitSetValue(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(RepositoryMethodsCache.ToUpdate):
                result = this.VisitToUpdate(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(RepositoryMethodsCache.ToPage):
                result = this.VisitToPage(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.Select):
                result = this.VisitSelectCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            //get_Item方法的意思是从list里取数，比如list[0]
            case "get_Item":
                if (node.Arguments.Count == 1 && node.Arguments[0] is ConstantExpression constantExpression)
                {
                    var obj = GetValue(node.Object);
                    var value = method.Invoke(obj, new[] { constantExpression.Value });
                    var r1 = GetSqlVariableExpressionWithValueAndDynamicName(value);
                    return GetWrapperExpression(r1);
                }
                else
                {
                    throw new NotSupportedException("get_Item");
                }

                break;
            case nameof(Queryable.Where):
                //case nameof(QueryableMethodsExtension.OrWhere):
                result = this.VisitWhereCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(RepositoryMethodsCache.Having):
                //case nameof(QueryableMethodsExtension.OrWhere):
                result = this.VisitHavingCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.GroupBy):

                result = this.VisitGroupByCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                
                return result;
            case nameof(Queryable.OrderBy):
            case nameof(Queryable.OrderByDescending):
            case nameof(Queryable.ThenBy):
            case nameof(Queryable.ThenByDescending):

                result = this.VisitOrderByCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.First):
            case nameof(Queryable.FirstOrDefault):
                result = this.VisitFirstOrDefault(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(RepositoryMethods.Delete):
                result = this.VisitDeleteCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.Distinct):
                //针对group by里的count单独处理
                if (methodName == nameof(Queryable.Count) && LastMethodName == nameof(Queryable.GroupBy))
                {
                    break;
                }

                result = this.VisitDistinctCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.Count):
                //group by里的聚合函数，比如x.Count(y => y.CreateTime)
                if (TryVisitGroupAggregate(node, out var groupCountResult))
                {
                    lastMethodCallName = methodCallStack.Pop();
                    lastMethodCalls.Add(lastMethodCallName);
                    return groupCountResult;
                }
                //针对group by里的count单独处理
                if (methodName == nameof(Queryable.Count) && LastMethodName == nameof(Queryable.GroupBy))
                {
                    break;
                }

                result = this.VisitCount(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.Skip):
            case nameof(Queryable.Take):
                result = this.VisitSkipTakeCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(Queryable.Max):
            case nameof(Queryable.Min):
            case nameof(Queryable.Sum):
            case nameof(Queryable.Average):
                //group by里的聚合函数，比如x.Sum(y => y.Id)
                if (TryVisitGroupAggregate(node, out var groupAggregateResult))
                {
                    lastMethodCallName = methodCallStack.Pop();
                    lastMethodCalls.Add(lastMethodCallName);
                    return groupAggregateResult;
                }
                //针对group by里的count单独处理
                //if (LastMethodName == nameof(Queryable.GroupBy))
                //{
                //    break;
                //}

                result = this.VisitMaxMinSumAvgCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
            case nameof(RepositoryExtension.LeftJoin):
            case nameof(RepositoryExtension.RightJoin):
            case nameof(RepositoryExtension.InnerJoin):
                result = this.VisitJoinCall(node);
                lastMethodCallName = methodCallStack.Pop();
                lastMethodCalls.Add(lastMethodCallName);
                return result;
                break;
        }

        //针对groupBy进行单独处理
        if (LastMethodName == nameof(Queryable.GroupBy))
        {
            SqlExpression body = null;
            switch (methodName)
            {
                case nameof(Queryable.Count):
                    body = this.context.GroupByColumns.Last();
                    break;
                case nameof(Queryable.Max):
                case nameof(Queryable.Min):
                case nameof(Queryable.Sum):
                case nameof(Queryable.Average):
                    if (methodName == nameof(Queryable.Average))
                    {
                        methodName = "Avg";
                    }

                    var lambda = (LambdaExpression)this.StripQuotes(node.Arguments[1]);
                    var value = this.Visit(lambda);
                    body = GetSqlExpression(value);
                    break;
            }

            var sqlFunctionCallExpression = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = methodName
                },
                Arguments = new List<SqlExpression>()
                {
                    body
                }
            };
            lastMethodCallName = methodCallStack.Pop();
            lastMethodCalls.Add(lastMethodCallName);
            return GetWrapperExpression(sqlFunctionCallExpression);
        }

        if (method.DeclaringType == null)
        {
            throw new NotSupportedException(methodName);
        }

        if (databaseUnit.SqlFunctionMappings.TryGetValue(method, out var callbackFunc))
        {
            var methodBodyExpression = this.Visit(node.Object);
            var methodBody = GetSqlExpression(methodBodyExpression);
            var parameterSqlExpressions = new List<SqlExpression>();
            if (node.Arguments.Count > 0)
            {
                foreach (var nodeArgument in node.Arguments)
                {
                    var nodeArgumentExpression = this.Visit(nodeArgument);
                    var parameterSqlExpression = GetSqlExpression(nodeArgumentExpression);
                    parameterSqlExpression = ConvertFixedValueExpressionToSqlVariableExpression(parameterSqlExpression);

                    parameterSqlExpressions.Add(parameterSqlExpression);
                }
            }

            var callResult = callbackFunc(new FunctionCallInfo()
            {
                Body = methodBody,
                DynamicParameters = this.parameters,
                FunctionParameters = parameterSqlExpressions,
                AddParameter = this.GetSqlVariableExpressionWithValueAndDynamicName
            });
            lastMethodCallName = methodCallStack.Pop();
            //lastMethodCalls.Add(lastMethodCallName);
            return GetWrapperExpression(callResult);
        }
        //list.
        else
        {
            if (methodName == nameof(List<BaseEntity>.Contains))
            {
                var isIEnumerable = method.DeclaringType != null &&
                                    typeof(IEnumerable).IsAssignableFrom(method.DeclaringType) &&
                                    node.Arguments.Count == 1;

                var isArray = method.DeclaringType == typeof(Enumerable) &&
                              method.IsDefined(typeof(ExtensionAttribute), false) &&
                              node.Arguments.Count == 2;
                if (isIEnumerable || isArray)
                {
                    Expression collection;
                    Expression property;
                    if (isIEnumerable)
                    {
                        collection = node.Object;
                        property = node.Arguments[0];
                    }
                    else
                    {
                        collection = node.Arguments[0];
                        property = node.Arguments[1];
                    }

                    var values = (IEnumerable)GetValue(collection);
                    var count = 0;
                    if (values != null)
                    {
                        if (values is ICollection collectionValues)
                        {
                            count = collectionValues.Count;
                        }
                        else
                        {
                            count = values.Cast<object>().Count();
                        }
                    }

                    //如果参数个数为0,直接赋值为false
                    if (count == 0)
                    {
                        var falseResult = new SqlBinaryExpression()
                        {
                            Left = GetSqlNumberExpression(0),
                            Right = GetSqlNumberExpression(1),
                            Operator = SqlBinaryOperator.EqualTo
                        };
                        return GetWrapperExpression(falseResult);
                    }

                    var propertyExpression = this.Visit(property);
                    var body = GetSqlExpression(propertyExpression);

                    var i = 1;
                    var sqlInExpressions = new List<SqlInExpression>();
                    var sqlVariableExpressions = new List<SqlVariableExpression>();
                    foreach (var value in values)
                    {
                        var sqlVariableExpression = GetSqlVariableExpressionWithValueAndDynamicName(value);

                        sqlVariableExpressions.Add(sqlVariableExpression);
                        if ((i >= 500 && i % 500 == 0) || i == count)
                        {
                            var targetList = new List<SqlExpression>();
                            targetList.AddRange(sqlVariableExpressions);

                            var sqlInExpression = new SqlInExpression()
                            {
                                Body = body,
                                TargetList = targetList
                            };
                            sqlInExpressions.Add(sqlInExpression);

                            sqlVariableExpressions.Clear();
                        }

                        i++;
                    }

                    if (sqlInExpressions.Count > 1)
                    {
                        SqlExpression first = sqlInExpressions.First();
                        sqlInExpressions.RemoveAt(0);
                        foreach (var sqlInExpression in sqlInExpressions)
                        {
                            first = new SqlBinaryExpression()
                            {
                                Left = first,
                                Right = sqlInExpression,
                                Operator = SqlBinaryOperator.Or
                            };
                        }

                        lastMethodCallName = methodCallStack.Pop();
                        lastMethodCalls.Add(lastMethodCallName);
                        return GetWrapperExpression(first);
                    }

                    lastMethodCallName = methodCallStack.Pop();
                    lastMethodCalls.Add(lastMethodCallName);
                    return GetWrapperExpression(sqlInExpressions.First());
                }
            }

            var date = this.GetValue(node);
            var r1 = GetSqlVariableExpressionWithValueAndDynamicName(date);
            lastMethodCallName = methodCallStack.Pop();
            lastMethodCalls.Add(lastMethodCallName);
            return GetWrapperExpression(r1);
        }

        throw new NotSupportedException(
            $"not support method {methodName},You can call the function AddSqlFunctionMapping in DatabaseUnit to add mapping");
    }

    /// <summary>
    /// Remove parameter reference wrappers from expressions
    /// 去除表达式中的参数引用包装
    /// </summary>
    public Expression StripQuotes(Expression e)
    {
        //如果为参数应用表达式
        while (e.NodeType == ExpressionType.Quote)

        {
            //将其转为一元表达式即可获取真正的值
            e = ((UnaryExpression)e).Operand;
        }

        return e;
    }

    /// <summary>
    /// 将固定值转化为参数，比如字符串，数字等
    /// </summary>
    /// <param name="sqlExpression"></param>
    /// <returns></returns>
    private SqlExpression ConvertFixedValueExpressionToSqlVariableExpression(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlStringExpression sqlStringExpression)
        {
            return GetSqlVariableExpressionWithValueAndDynamicName(sqlStringExpression.Value);
        }
        else if (sqlExpression is SqlNumberExpression sqlNumberExpression)
        {
            return GetSqlVariableExpressionWithValueAndDynamicName(sqlNumberExpression.Value);
        }
        else if (sqlExpression is SqlBoolExpression sqlBoolExpression)
        {
            return isPgsql
                ? GetSqlVariableExpressionWithValueAndDynamicName(sqlBoolExpression.Value)
                : GetSqlVariableExpressionWithValueAndDynamicName(sqlBoolExpression.Value ? 1 : 0);
        }

        return sqlExpression;
    }

    private SqlExpression ConvertSqlPropertyExpressionToSqlIdentifierExpression(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlPropertyExpression sqlPropertyExpression)
        {
            return sqlPropertyExpression.Name;
        }

        return sqlExpression;
    }

    protected override Expression VisitBinary(BinaryExpression binaryExpression)
    {
        //a ?? b → COALESCE(a, b)（Coalesce是二元节点，ExpressionVisitor没有独立的VisitCoalesce）
        if (binaryExpression.NodeType == ExpressionType.Coalesce)
        {
            var coalesceLeft = GetSqlOperandExpression(binaryExpression.Left);
            var coalesceRight = GetSqlOperandExpression(binaryExpression.Right);
            return GetWrapperExpression(new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = "COALESCE"
                },
                Arguments = new List<SqlExpression>()
                {
                    coalesceLeft,
                    coalesceRight
                }
            });
        }

        //Select??????/??????Where???????
        //(??Select????????????,?? Select(x => x.State * 2) ?????????)
        {
            if (!nodeTypeSqlBinaryOperatorsMappings.TryGetValue(binaryExpression.NodeType, out var sqlBinaryOperator))
            {
                throw new NotSupportedException(nameof(binaryExpression.NodeType));
            }

            var rightExpression = this.Visit(binaryExpression.Right);
            var leftExpression = this.Visit(binaryExpression.Left);
            AdaptingBooleanProperties(leftExpression, rightExpression);

            var left = GetSqlExpression(leftExpression);
            var right = GetSqlExpression(rightExpression);
            left = ConvertFixedValueExpressionToSqlVariableExpression(left);
            right = ConvertFixedValueExpressionToSqlVariableExpression(right);

            //update/delete statements are single-table, their where must reference bare columns
            //(soft delete turns a chain delete into an update, same rule applies)
            if (CheckTopItem(nameof(RepositoryMethods.ToUpdate)) ||
                CheckTopItem(nameof(RepositoryMethods.Delete)))
            {
                if (SearchFromTop(nameof(RepositoryMethods.Where)))
                {
                    left = ConvertSqlPropertyExpressionToSqlIdentifierExpression(left);
                    right = ConvertSqlPropertyExpressionToSqlIdentifierExpression(right);
                }
            }

            var tempResult = new SqlBinaryExpression()
            {
                Left = left,
                Right = right,
                Operator = sqlBinaryOperator
            };

            var leftIsNull = left is SqlNullExpression;
            var rightIsNull = right is SqlNullExpression;
            //左右任何一边为null,则转换为sql的时候不能用=号，而是转换为is null/is not null
            if (leftIsNull || rightIsNull)
            {
                if (sqlBinaryOperator.Equals(SqlBinaryOperator.EqualTo))
                {
                    sqlBinaryOperator = SqlBinaryOperator.Is;
                }

                if (sqlBinaryOperator.Equals(SqlBinaryOperator.NotEqualTo))
                {
                    sqlBinaryOperator = SqlBinaryOperator.IsNot;
                }

                //如果左边值为Null，属性在右边,则左右要调换一下
                if (leftIsNull)
                {
                    (left, right) = (right, left);
                }

                tempResult = new SqlBinaryExpression()
                {
                    Left = left,
                    Right = right,
                    Operator = sqlBinaryOperator
                };

                return GetWrapperExpression(tempResult);
            }

            tempResult = TransformSqlBinaryExpressionForMysqlFloat(tempResult,
                binaryExpression.Right?.Type?.GetNullableUnderlyingType());

            return GetWrapperExpression(tempResult);
        }
    }

    /// <summary>
    /// COALESCE/CASE ??????:?????????
    /// (?????pgsql????COALESCE???????Oracle??????),???????
    /// </summary>
    private SqlExpression GetSqlOperandExpression(Expression operand)
    {
        switch (operand)
        {
            case ConstantExpression { Value: null }:
                return new SqlNullExpression() { DbType = dbType };
            case ConstantExpression { Value: string strValue }:
                //????????:SQL???????????VARCHAR,?NVARCHAR??Oracle????????
                return WrapOracleStringOperand(operand, GetSqlVariableExpressionWithValueAndDynamicName(strValue));
            case ConstantExpression numericConstant when numericConstant.Value.IsNumeric():
                return GetSqlNumberExpression(Convert.ToDecimal(numericConstant.Value));
            case ConstantExpression { Value: bool boolValue }:
                return new SqlBoolExpression() { Value = boolValue };
        }

        var operandSqlExpression = ConvertFixedValueExpressionToSqlVariableExpression(GetSqlExpression(this.Visit(operand)));
        return WrapOracleStringOperand(operand, operandSqlExpression);
    }

    /// <summary>
    /// Oracle???????VARCHAR2????,?EF???NVARCHAR2??CASE/COALESCE?
    /// ????????(ORA-12704),???TO_NCHAR????????
    /// </summary>
    private SqlExpression WrapOracleStringOperand(Expression operand, SqlExpression operandSqlExpression)
    {
        if (isOracle && operand.Type == typeof(string))
        {
            return new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = "TO_NCHAR"
                },
                Arguments = new List<SqlExpression>()
                {
                    operandSqlExpression
                }
            };
        }

        return operandSqlExpression;
    }

    protected override Expression VisitConditional(ConditionalExpression node)
    {
        //三元表达式 a ? b : c → CASE WHEN a THEN b ELSE c END
        var test = GetSqlExpression(this.Visit(node.Test));
        test = ConvertBooleanValueToSqlBinaryExpression(test);
        //裸布尔列作条件时补 = 1，保证在SqlServer等库上合法
        if (test is SqlPropertyExpression || test is SqlIdentifierExpression)
        {
            test = new SqlBinaryExpression()
            {
                Left = test,
                Operator = SqlBinaryOperator.EqualTo,
                Right = GetSqlNumberExpression(1)
            };
        }

        var ifTrue = GetSqlOperandExpression(node.IfTrue);
        var ifFalse = GetSqlOperandExpression(node.IfFalse);
        return GetWrapperExpression(new SqlCaseExpression()
        {
            DbType = dbType,
            Items = new List<SqlCaseItemExpression>()
            {
                new SqlCaseItemExpression()
                {
                    DbType = dbType,
                    Condition = test,
                    Value = ifTrue
                }
            },
            Else = ifFalse
        });
    }

    /// <summary>
    /// MySQL中float是单精度浮点数，存储时会有微小误差，所以要改造成ABS(`Float2` - 1.1) < 0.0001这种方式
    /// </summary>
    /// <returns></returns>
    private SqlBinaryExpression TransformSqlBinaryExpressionForMysqlFloat(SqlBinaryExpression originBinaryExpression,
        Type? type)
    {
        if ((isMysql || isPgsql || isSqlite) && originBinaryExpression.Operator.Equals(SqlBinaryOperator.EqualTo) &&
            type?.GetNullableUnderlyingType() == typeof(Single))
        {
            var left = originBinaryExpression.Left;
            var right = originBinaryExpression.Right;
            var sqlFunctionCallExpression = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = "ABS"
                },
                Arguments = new List<SqlExpression>()
                {
                    new SqlBinaryExpression()
                    {
                        Left = left,
                        Right = right,
                        Operator = SqlBinaryOperator.Sub
                    }
                }
            };
            var tempResult = new SqlBinaryExpression()
            {
                Left = sqlFunctionCallExpression,
                Right = new SqlNumberExpression()
                {
                    Value = 0.0001m
                },
                Operator = SqlBinaryOperator.LessThen
            };
            return tempResult;
        }

        return originBinaryExpression;
    }

    /// <summary>
    /// 适配布尔属性
    /// Adapting Boolean properties
    /// </summary>
    /// <param name="leftExpression"></param>
    /// <param name="rightExpression"></param>
    /// <exception cref="NotSupportedException"></exception>
    private void AdaptingBooleanProperties(Expression leftExpression, Expression rightExpression)
    {
        if (leftExpression is WrapperExpression left && rightExpression is WrapperExpression right)
        {
            //it.HaveChildren && it.HaveChildren 
            if (right.PropertyType == typeof(bool) && left.PropertyType == typeof(bool))
            {
                right.SqlExpression = new SqlBinaryExpression()
                {
                    Left = right.SqlExpression,
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = GetSqlNumberExpression(1)
                };
                left.SqlExpression = new SqlBinaryExpression()
                {
                    Left = left.SqlExpression,
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = GetSqlNumberExpression(1)
                };
            }
            //it.HaveChildren && it.Name == "hzp"
            else if (left.PropertyType == typeof(bool) && right.SqlExpression is not SqlBoolExpression)
            {
                left.SqlExpression = new SqlBinaryExpression()
                {
                    Left = left.SqlExpression,
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = GetSqlNumberExpression(1)
                };
            }
            //it.Name == "hzp" && it.HaveChildren 
            else if (right.PropertyType == typeof(bool) && left.SqlExpression is not SqlBoolExpression)
            {
                right.SqlExpression = new SqlBinaryExpression()
                {
                    Left = right.SqlExpression,
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = GetSqlNumberExpression(1)
                };
            }
            //false ==  it.HaveChildren 
            else if (right.PropertyType == typeof(bool) && left.SqlExpression is SqlBoolExpression sqlBoolExpression)
            {
                left.SqlExpression = GetSqlNumberExpression(sqlBoolExpression.Value ? 1 : 0);
            }
            //it.HaveChildren == false 
            else if (left.PropertyType == typeof(bool) && right.SqlExpression is SqlBoolExpression sqlBoolExpression2)
            {
                right.SqlExpression = GetSqlNumberExpression(sqlBoolExpression2.Value ? 1 : 0);
            }
            //it.Name == "hzp" && true
            else if (left.SqlExpression is SqlBinaryExpression && left.PropertyType == null &&
                     right.SqlExpression is SqlBoolExpression sqlBoolExpression3)
            {
                right.SqlExpression = ConvertBooleanValueToSqlBinaryExpression(sqlBoolExpression3);
            }
            //true && it.Name == "hzp"
            else if (right.SqlExpression is SqlBinaryExpression && right.PropertyType == null &&
                     left.SqlExpression is SqlBoolExpression sqlBoolExpression4)
            {
                left.SqlExpression = ConvertBooleanValueToSqlBinaryExpression(sqlBoolExpression4);
            }
        }
    }

    /// <summary>
    /// Convert Boolean values to sql binary expressions
    /// 把布尔值转为sql二元表达式
    /// </summary>
    /// <param name="wrapperExpression"></param>
    private SqlExpression ConvertBooleanValueToSqlBinaryExpression(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlBoolExpression sqlBoolExpression4)
        {
            var mResult = new SqlBinaryExpression()
            {
                Left = GetSqlNumberExpression(1),
                Operator = SqlBinaryOperator.EqualTo,
                Right = GetSqlNumberExpression(sqlBoolExpression4.Value ? 1 : 0),
            };
            return mResult;
        }

        return sqlExpression;
    }

    public virtual Expression VisitFirstOrDefault(MethodCallExpression firstOrDefaultCall)
    {
        var sourceExpression = this.Visit(firstOrDefaultCall.Arguments[0]);
        var sqlExpression = GetSqlExpression(sourceExpression);
        if (firstOrDefaultCall.Arguments.Count == 2)
        {
            var lambda = (LambdaExpression)this.StripQuotes(firstOrDefaultCall.Arguments[1]);
            var where = GetSqlExpression(this.Visit(lambda));
            var sqlSelectExpression = MergeWhereIntoMainSqlExpression(sqlExpression, where) as SqlSelectExpression;
            AddDefaultColumns(sqlSelectExpression);
            var r1 = ParsingPage(sqlSelectExpression, 0, 1);
            return GetWrapperExpression(r1);
        }
        else if (firstOrDefaultCall.Arguments.Count == 1 && sqlExpression is SqlSelectExpression sqlSelectExpression)
        {
            AddDefaultColumns(sqlSelectExpression);
            var r1 = ParsingPage(sqlSelectExpression, 0, 1);
            return GetWrapperExpression(r1);
        }
        else
        {
            throw new NotSupportedException();
        }
    }

    public virtual Expression VisitDeleteCall(MethodCallExpression deleteCall)
    {
        var sourceExpression = this.Visit(deleteCall.Arguments[0]);
        var sqlExpression = GetSqlExpression(sourceExpression);
        if (deleteCall.Arguments.Count == 2)
        {
            var lambda = (LambdaExpression)this.StripQuotes(deleteCall.Arguments[1]);
            //push a synthetic Where scope so the predicate translates exactly like a Where predicate
            //(single-table delete/update targets need bare columns)
            methodCallStack.Push(nameof(RepositoryMethods.Where));
            SqlExpression where;
            try
            {
                where = GetSqlExpression(this.Visit(lambda));
            }
            finally
            {
                methodCallStack.Pop();
            }
            //soft delete turns the node into an update, plain delete keeps SqlDeleteExpression;
            //both merge the predicate into the where (auto filters may already be there)
            if (sqlExpression is IWhereExpression)
            {
                MergeWhereIntoMainSqlExpression(sqlExpression, where);
            }
            else
            {
                throw new NotSupportedException(nameof(sqlExpression));
            }

            return GetWrapperExpression(sqlExpression);
        }
        else
        {
            throw new NotSupportedException();
        }
    }

    private AddParentSqlSelectExpressionResult AddParentSqlSelectExpression(SqlSelectExpression sqlSelectExpression,
        SqlOrderByExpression orderBy)
    {
        if (sqlSelectExpression.Query is SqlSelectQueryExpression sqlSelectQueryExpression)
        {
            var tableAlias = GetTableAlias();
            var tableAliasSqlIdentifierExpression = GetSqlIdentifierExpression(tableAlias);
            var columns = sqlSelectQueryExpression.Columns.Select(x => x.Clone()).ToList();
            //先处理外层
            foreach (var sqlSelectItemExpression in columns)
            {
                if (sqlSelectItemExpression.Body is SqlPropertyExpression sqlPropertyExpression)
                {
                    sqlPropertyExpression.Table = tableAliasSqlIdentifierExpression;
                    sqlPropertyExpression.Name = sqlSelectItemExpression.Alias ?? sqlPropertyExpression.Name;
                }
                else if (sqlSelectItemExpression.Body is SqlIdentifierExpression sqlIdentifierExpression)
                {
                    var tempSqlPropertyExpression = new SqlPropertyExpression()
                    {
                        Table = tableAliasSqlIdentifierExpression
                    };
                    sqlSelectItemExpression.Body = tempSqlPropertyExpression;
                    tempSqlPropertyExpression.Name = sqlSelectItemExpression.Alias ?? sqlIdentifierExpression.Clone();
                }
                //聚合函数列，比如count(p0.CreateTime) as b，在外层直接引用内层的别名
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

                sqlSelectItemExpression.Alias = null;
            }

            //再处理内层
            ProcessChildrenSqlSelectExpression(sqlSelectQueryExpression, orderBy);

            sqlSelectExpression.Alias = tableAliasSqlIdentifierExpression;
            var sqlExpression = new SqlSelectExpression()
            {
                DbType = dbType,
                Query = new SqlSelectQueryExpression()
                {
                    Columns = columns,
                    From = sqlSelectExpression
                }
            };
            return new AddParentSqlSelectExpressionResult()
            {
                SqlSelectExpression = sqlExpression,
                TableAlias = tableAlias
            };
        }

        return new AddParentSqlSelectExpressionResult()
        {
            SqlSelectExpression = sqlSelectExpression,
            TableAlias = ""
        };
    }

    private void ProcessChildrenSqlSelectExpression(SqlSelectQueryExpression x, SqlOrderByExpression orderBy)
    {
        if (x.Columns.Count == 1 && x.Columns[0].Body is SqlAllColumnExpression sqlAllColumnExpression &&
            x.From is IAliasExpression aliasExpression)
        {
            var tempSqlPropertyExpression = new SqlPropertyExpression()
            {
                Table = aliasExpression.Alias
            };
            x.Columns[0].Body = tempSqlPropertyExpression;
            tempSqlPropertyExpression.Name = new SqlIdentifierExpression()
            {
                Value = "*"
            };
        }

        x.Columns.Add(new SqlSelectItemExpression()
        {
            Body = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = "ROW_NUMBER"
                },
                Over = new SqlOverExpression()
                {
                    OrderBy = orderBy
                },
            },
            Alias = GetSqlIdentifierExpression("sbRowNo")
        });
    }

    private SqlOrderByExpression BuildSqlOrderByExpression(SqlSelectQueryExpression sqlSelectQueryExpression)
    {
        var orderBy = new SqlOrderByExpression();
        //group by的查询，排序列必须是group by里的列，否则SqlServer/Oracle会报错，比如ROW_NUMBER() over(order by p0.Id)
        if (sqlSelectQueryExpression.GroupBy?.Items.HasValue() == true)
        {
            return new SqlOrderByExpression()
            {
                Items = new List<SqlOrderByItemExpression>()
                {
                    new SqlOrderByItemExpression()
                    {
                        Body = sqlSelectQueryExpression.GroupBy.Items.First().Clone()
                    },
                }
            };
        }

        TableInfo sqlInfo = null;
        var fromExpression = sqlSelectQueryExpression.From;
        //join查询取最左边的表，保证排序列一定在查询范围内
        while (fromExpression is SqlJoinTableExpression sqlJoinTableExpression)
        {
            fromExpression = sqlJoinTableExpression.Left;
        }
        if (fromExpression is SqlTableExpression sqlTableExpression &&
            tableNameToTableInfoMap.TryGetValue(GetCacheKey(sqlTableExpression.Name.Value), out sqlInfo) &&
            sqlInfo.Columns.Any(x => x.Name != "*"))
        {
        }
        //兜底：优先带主键的表，其次任意有列的表（存在无主键的映射表）
        else
        {
            sqlInfo = tableNameToTableInfoMap.Values.FirstOrDefault(x => x.Columns.Any(c => c.IsKey))
                      ?? tableNameToTableInfoMap.Values.FirstOrDefault(x => x.Columns.Any(c => c.Name != "*"));
        }
        if (sqlInfo == null)
        {
            throw new NotSupportedException(nameof(BuildSqlOrderByExpression));
        }

        var orderByColumn = sqlInfo.Columns.FirstOrDefault(x => x.IsKey) ?? sqlInfo.Columns.First(x => x.Name != "*");
        var tableNameKey = GetCacheKey(sqlInfo.Name);
        tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias);
        orderBy = new SqlOrderByExpression()
        {
            Items = new List<SqlOrderByItemExpression>()
            {
                new SqlOrderByItemExpression()
                {
                    Body = GetSqlPropertyExpression(tableAlias, orderByColumn.Name)
                },
            },
        };
        return orderBy;
    }

    public virtual SqlSelectExpression ParsingPage(SqlSelectExpression sqlSelectExpression, int offset, int take)
    {
        var isRowNumber = databaseUnit.IsSqlServer && databaseUnit.SqlServerVersion < 11 || databaseUnit.IsOracle;

        if (sqlSelectExpression is SqlSelectExpression { Query: SqlSelectQueryExpression sqlSelectQueryExpression })
        {
            if (isRowNumber)
            {
                //在row_number中，如果原来有order by，那就转移到row_number()over()里；
                var orderBy = new SqlOrderByExpression();
                if (sqlSelectQueryExpression.OrderBy?.Items.Any() == true)
                {
                    orderBy = sqlSelectQueryExpression.OrderBy.Clone();
                    sqlSelectQueryExpression.OrderBy = null;
                }
                //没有order by，那就取主键
                else
                {
                    orderBy = BuildSqlOrderByExpression(sqlSelectQueryExpression);
                }

                var pageTarget = sqlSelectExpression;
                if (sqlSelectQueryExpression.ResultSetReturnOption == SqlResultSetReturnOption.Distinct)
                {
                    //窗口函数先于DISTINCT求值，两者不能同层：
                    //先包一层去重子查询，ROW_NUMBER在外层对其求值，排序项改写为引用子查询输出列
                    pageTarget = WrapDistinctForPaging(sqlSelectExpression, orderBy, out orderBy);
                }

                var tempResult = AddParentSqlSelectExpression(pageTarget, orderBy);

                sqlSelectExpression = tempResult.SqlSelectExpression;
                var pageColumnExpression = GetSqlPropertyExpression(tempResult.TableAlias, "sbRowNo");

                var where = new SqlBinaryExpression()
                {
                    Left = new SqlBinaryExpression()
                    {
                        Left = pageColumnExpression,
                        Operator = SqlBinaryOperator.GreaterThen,
                        Right = GetSqlVariableExpressionWithValueAndDynamicName(offset)
                    },
                    Operator = SqlBinaryOperator.And,
                    Right = new SqlBinaryExpression()
                    {
                        Left = pageColumnExpression,
                        Operator = SqlBinaryOperator.LessThenOrEqualTo,
                        Right = GetSqlVariableExpressionWithValueAndDynamicName(offset + take)
                    },
                };
                if (sqlSelectExpression.Query is SqlSelectQueryExpression tempSqlSelectQueryExpression)
                {
                    tempSqlSelectQueryExpression.Where = where;
                }

                return sqlSelectExpression;
            }
            //OFFSET 1 ROWS FETCH NEXT 1 ROWS ONLY need order by
            else if (databaseUnit.IsSqlServer)
            {
                sqlSelectQueryExpression.OrderBy ??= BuildSqlOrderByExpression(sqlSelectQueryExpression);
            }

            if (take <= 0)
            {
                take = int.MaxValue;
            }

            sqlSelectQueryExpression.Limit = new SqlLimitExpression()
            {
                Offset = GetSqlVariableExpressionWithValueAndDynamicName(offset),
                RowCount = GetSqlVariableExpressionWithValueAndDynamicName(take)
            };
        }
        else
        {
            throw new NotSupportedException();
        }

        return sqlSelectExpression;
    }

    private SqlPropertyExpression GetSqlPropertyExpression(string tableName, string propertyName)
    {
        var name = propertyName == "*"
            ? new SqlIdentifierExpression()
            {
                Value = "*",
                DbType = dbType
            }
            : GetSqlIdentifierExpression(propertyName);
        return new SqlPropertyExpression()
        {
            Name = name,
            Table = GetSqlIdentifierExpression(tableName),
            DbType = dbType
        };
    }

    private SqlIdentifierExpression GetSqlIdentifierExpression(string value)
    {
        return AppendQualifier(new SqlIdentifierExpression()
        {
            Value = value,
            DbType = dbType
        });
    }

    private SqlVariableExpression GetSqlVariableExpressionWithSpecifiedName(string variableName)
    {
        return new SqlVariableExpression()
        {
            DbType = dbType,
            Prefix = this.prefix,
            Name = variableName
        };
    }

    private SqlVariableExpression GetSqlVariableExpressionWithValueAndDynamicName(object value, Type? valueType = null)
    {
        var parameterAlias = GetParameterAlias();
        if (isSqlite && value is decimal)
        {
            this.parameters.Add(parameterAlias, Convert.ToDouble(value), valueType: typeof(double));
        }
        else
        {
            this.parameters.Add(parameterAlias, value, valueType: valueType);
        }

        return new SqlVariableExpression()
        {
            Name = parameterAlias,
            Prefix = prefix,
            DbType = dbType
        };
    }

    public virtual Expression VisitDistinctCall(MethodCallExpression firstOrDefaultCall)
    {
        var methodName = firstOrDefaultCall.Method.Name;
        var sourceExpression = this.Visit(GetQuerySourceArgument(firstOrDefaultCall));
        var sqlSourceExpression = GetSqlExpression(sourceExpression);
        if (sqlSourceExpression is SqlSelectExpression
            {
                Query: SqlSelectQueryExpression sqlSelectQueryExpression
            } sqlSelectExpression)
        {
            sqlSelectQueryExpression.ResultSetReturnOption = SqlResultSetReturnOption.Distinct;

            return sourceExpression;
        }
        else
        {
            throw new NotSupportedException(nameof(firstOrDefaultCall));
        }
    }

    public virtual Expression VisitCount(MethodCallExpression countCall)
    {
        var sourceExpression = this.Visit(GetQuerySourceArgument(countCall));
        var sqlSourceExpression = GetSqlExpression(sourceExpression);
        SqlExpression where = null;
        var hasWhere = false;
        var countExtraArguments = GetQueryExtraArguments(countCall);
        if (countExtraArguments.Count == 1)
        {
            var lambda = (LambdaExpression)this.StripQuotes(countExtraArguments[0]);
            var whereExpression = this.Visit(lambda);
            where = GetSqlExpression(whereExpression);
            hasWhere = true;
        }

        if (sqlSourceExpression is SqlSelectExpression
            {
                Query: SqlSelectQueryExpression sqlSelectQueryExpression
            } sqlSelectExpression)
        {
            //distinct参与计数时包子查询，得到去重后的真实行数
            if (sqlSelectQueryExpression.ResultSetReturnOption == SqlResultSetReturnOption.Distinct)
            {
                //行级谓词过滤在内层：既保证列引用作用域正确，又与"先过滤再去重计数"等价
                if (hasWhere)
                {
                    sqlSelectQueryExpression.Where = where;
                }

                return GetWrapperExpression(BuildCountOverDistinct(sqlSelectExpression));
            }

            ProcessCountCall(sqlSelectQueryExpression);
            if (hasWhere)
            {
                sqlSelectQueryExpression.Where = where;
            }

            return sourceExpression;
        }
        else
        {
            throw new NotSupportedException(nameof(countCall));
        }
    }


    /// <summary>
    /// 在PostgreSQL（pgsql）和sqlserver中，使用聚合函数（如count）时，不能和order by一起用，除非你有group by。因为count(*)只会返回一行结果，order by没有意义，所以会报错
    /// </summary>
    /// <param name="countSqlSelectQueryExpression"></param>
    private void ProcessCountCall(SqlSelectQueryExpression countSqlSelectQueryExpression)
    {
        if (countSqlSelectQueryExpression.Columns == null)
        {
            countSqlSelectQueryExpression.Columns = new List<SqlSelectItemExpression>();
        }
        else
        {
            countSqlSelectQueryExpression.Columns.Clear();
        }

        var d = countSqlSelectQueryExpression.ToFormat();
        countSqlSelectQueryExpression.Columns.Add(BuildCountStarItem());
        countSqlSelectQueryExpression.OrderBy = null;
    }

    private static SqlSelectItemExpression BuildCountStarItem()
    {
        return new SqlSelectItemExpression()
        {
            Body = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = "count"
                },
                Arguments = new List<SqlExpression>()
                {
                    new SqlAllColumnExpression()
                }
            }
        };
    }

    /// <summary>
    /// distinct查询参与计数时必须包子查询：SELECT count(*) FROM (SELECT DISTINCT ...) sb_distinct，
    /// 否则会得到语义错误的 SELECT DISTINCT count(*)（永远只返回1行）
    /// </summary>
    private SqlSelectExpression BuildCountOverDistinct(SqlSelectExpression innerSqlSelectExpression)
    {
        var innerClone = new SqlSelectExpression()
        {
            DbType = dbType,
            Query = innerSqlSelectExpression.Query.Clone(),
            Alias = GetSqlIdentifierExpression("sb_distinct")
        };
        //派生表里带 order by 在SqlServer等库非法，计数也不需要排序
        if (innerClone.Query is SqlSelectQueryExpression innerCloneQuery)
        {
            innerCloneQuery.OrderBy = null;
        }
        EnsureDistinctInnerColumns(innerClone);
        var countQuery = new SqlSelectQueryExpression()
        {
            DbType = dbType,
            Columns = new List<SqlSelectItemExpression>() { BuildCountStarItem() },
            From = innerClone
        };
        return new SqlSelectExpression() { DbType = dbType, Query = countQuery };
    }

    /// <summary>
    /// distinct子查询的内层必须有投影列，否则 SELECT DISTINCT 后无列：
    /// 优先补实体默认列（外层聚合列可按列名引用）；join等场景把各表列展开为
    /// 表别名_列名 的唯一别名（子查询列名必须唯一），供外层引用
    /// </summary>
    private void EnsureDistinctInnerColumns(SqlSelectExpression innerSqlSelectExpression)
    {
        if (innerSqlSelectExpression.Query is not SqlSelectQueryExpression innerQuery || innerQuery.Columns.Count > 0)
        {
            return;
        }

        AddDefaultColumns(innerSqlSelectExpression);
        if (innerQuery.Columns.Count > 0)
        {
            return;
        }

        var tableExpressions = new List<SqlTableExpression>();
        CollectFromTableExpressions(innerQuery.From, tableExpressions);
        foreach (var tableExpression in tableExpressions)
        {
            if (!tableNameToTableInfoMap.TryGetValue(GetCacheKey(tableExpression.Name.Value), out var tableInfo))
            {
                continue;
            }

            tableNameToTableAliasMap.TryGetValue(GetCacheKey(tableInfo.Name), out var tableAlias);
            foreach (var columnInfo in tableInfo.Columns)
            {
                innerQuery.Columns.Add(new SqlSelectItemExpression()
                {
                    Body = new SqlPropertyExpression()
                    {
                        DbType = dbType,
                        Table = GetSqlIdentifierExpression(tableAlias),
                        Name = GetSqlIdentifierExpression(columnInfo.Name)
                    },
                    Alias = GetSqlIdentifierExpression(tableAlias + "_" + columnInfo.Name)
                });
            }
        }
    }

    private void CollectFromTableExpressions(SqlExpression fromExpression, List<SqlTableExpression> result)
    {
        if (fromExpression is SqlJoinTableExpression sqlJoinTableExpression)
        {
            CollectFromTableExpressions(sqlJoinTableExpression.Left, result);
            CollectFromTableExpressions(sqlJoinTableExpression.Right, result);
        }
        else if (fromExpression is SqlTableExpression sqlTableExpression)
        {
            result.Add(sqlTableExpression);
        }
    }

    /// <summary>
    /// 把列引用改写为可在外层子查询别名下解析的形式：列名对齐内层输出别名。
    /// 解决跨层引用的列名大小写/别名不一致（如Oracle下 STATE 与 State）以及展开重名列的问题
    /// </summary>
    private SqlExpression RewriteColumnRefForDistinctWrap(SqlExpression columnExpression,
        SqlSelectQueryExpression innerQuery, string innerAlias)
    {
        if (columnExpression is not SqlPropertyExpression sqlPropertyExpression)
        {
            return columnExpression;
        }

        foreach (var item in innerQuery.Columns)
        {
            if (item.Body is SqlPropertyExpression itemPropertyExpression &&
                itemPropertyExpression.Name?.Value != null &&
                sqlPropertyExpression.Name?.Value != null &&
                string.Equals(itemPropertyExpression.Name.Value, sqlPropertyExpression.Name.Value, StringComparison.OrdinalIgnoreCase) &&
                (itemPropertyExpression.Table as SqlIdentifierExpression)?.Value ==
                (sqlPropertyExpression.Table as SqlIdentifierExpression)?.Value)
            {
                return new SqlPropertyExpression()
                {
                    DbType = dbType,
                    Table = GetSqlIdentifierExpression(innerAlias),
                    Name = item.Alias ?? sqlPropertyExpression.Name
                };
            }
        }

        return sqlPropertyExpression;
    }

    /// <summary>
    /// distinct分页在row_number路径下的两层包裹：
    /// 内层 SELECT DISTINCT ...，外层对其求 ROW_NUMBER()，排序项与投影列都改写为引用子查询输出列
    /// </summary>
    private SqlSelectExpression WrapDistinctForPaging(SqlSelectExpression distinctSqlSelectExpression,
        SqlOrderByExpression orderBy, out SqlOrderByExpression rewrittenOrderBy)
    {
        EnsureDistinctInnerColumns(distinctSqlSelectExpression);
        var innerQuery = (SqlSelectQueryExpression)distinctSqlSelectExpression.Query;

        //子查询别名沿用排序列引用的表别名，改写后的引用即可在外层解析到子查询输出列
        var firstOrderItem = orderBy.Items.FirstOrDefault();
        var aliasValue = ((firstOrderItem?.Body as SqlPropertyExpression)?.Table as SqlIdentifierExpression)?.Value ?? "sb_distinct_page";
        distinctSqlSelectExpression.Alias = GetSqlIdentifierExpression(aliasValue);

        rewrittenOrderBy = new SqlOrderByExpression()
        {
            Items = orderBy.Items.Select(item => new SqlOrderByItemExpression()
            {
                Body = RewriteColumnRefForDistinctWrap(item.Body, innerQuery, aliasValue),
                OrderByType = item.OrderByType
            }).ToList()
        };

        var middleQuery = new SqlSelectQueryExpression()
        {
            DbType = dbType,
            Columns = innerQuery.Columns.Select(x => new SqlSelectItemExpression()
            {
                Body = RewriteColumnRefForDistinctWrap(x.Body, innerQuery, aliasValue),
                Alias = x.Alias?.Clone()
            }).ToList(),
            From = distinctSqlSelectExpression
        };
        return new SqlSelectExpression() { DbType = dbType, Query = middleQuery };
    }

    public virtual Expression VisitToUpdate(MethodCallExpression toUpdateCall)
    {
        var sourceExpression = this.Visit(toUpdateCall.Arguments[0]);
        return sourceExpression;
    }

    public virtual Expression VisitSetValue(MethodCallExpression setValueCall)
    {
        var sourceExpression = this.Visit(setValueCall.Arguments[0]);
        var sourceConditionExpression = StripQuotes(setValueCall.Arguments[1]);
        var conditionExpression = this.Visit(sourceConditionExpression);
        if (conditionExpression is WrapperExpression { IsIgnoreWhenUpdate: true })
        {
            return sourceExpression;
        }

        var leftSqlCondition = GetSqlExpression(conditionExpression);

        leftSqlCondition = ConvertSqlPropertyExpressionToSqlIdentifierExpression(leftSqlCondition);


        var sqlSourceExpression = GetSqlExpression(sourceExpression);
        var valueExpression = this.Visit(setValueCall.Arguments[2]);
        var rightSqlCondition = GetSqlExpression(valueExpression);
        if (sqlSourceExpression is SqlUpdateExpression sqlUpdateExpression)
        {
            sqlUpdateExpression.Items.Add(new SqlBinaryExpression()
            {
                Left = leftSqlCondition,
                Operator = SqlBinaryOperator.EqualTo,
                Right = rightSqlCondition
            });
            return GetWrapperExpression(sqlUpdateExpression);
        }

        throw new NotSupportedException(nameof(VisitSetValue));
    }

    public virtual Expression VisitToPage(MethodCallExpression toPageCall)
    {
        var sourceExpression = this.Visit(toPageCall.Arguments[0]);
        var sqlSourceExpression = GetSqlExpression(sourceExpression);
        IPageable pageable = new Pageable(1, 1);
        if (toPageCall.Arguments.Count == 2)
        {
            pageable = (IPageable)((ConstantExpression)toPageCall.Arguments[1]).Value;

            var pageOutputDto = SqlSelectExpressionToPage(sqlSourceExpression, pageable);
            return GetWrapperExpression(pageOutputDto.PageSqlSelectExpression,
                countSqlExpression: pageOutputDto.CountSqlSelectExpression, pageable: pageable);
        }
        else if (toPageCall.Arguments.Count == 1)
        {
            if (sqlSourceExpression is SqlSelectExpression
                {
                    Query: SqlSelectQueryExpression sqlSelectQueryExpression
                } sqlSelectExpression)
            {
                var internalPageable = ((WrapperExpression)sourceExpression).InternalPageable;
                AddDefaultColumns(sqlSelectExpression);
                SqlExpression countSqlExpression;
                if (sqlSelectQueryExpression.ResultSetReturnOption == SqlResultSetReturnOption.Distinct)
                {
                    //distinct的分页计数要数去重后的真实行数
                    countSqlExpression = BuildCountOverDistinct(sqlSelectExpression);
                }
                else
                {
                    var countSqlSelectQueryExpression = sqlSelectQueryExpression.Clone();
                    ProcessCountCall(countSqlSelectQueryExpression);
                    countSqlExpression = GetSqlSelectExpression(countSqlSelectQueryExpression);
                }

                var pageSqlSelectExpression =
                    ParsingPage(sqlSelectExpression, internalPageable.Skip, internalPageable.Take);
                return GetWrapperExpression(pageSqlSelectExpression, countSqlExpression: countSqlExpression,
                    internalPageable: internalPageable);
            }
        }

        throw new NotSupportedException(nameof(VisitToPage));
    }

    public virtual SqlSelectExpressionToPageOutputDto SqlSelectExpressionToPage(SqlExpression sourceSqlExpression,
        IPageable pageable)
    {
        if (sourceSqlExpression is SqlSelectExpression
            {
                Query: SqlSelectQueryExpression sqlSelectQueryExpression
            } sqlSelectExpression)
        {
            var offset = (pageable.PageNumber - 1) * pageable.PageSize;
            AddDefaultColumns(sqlSelectExpression);
            SqlSelectExpression countSqlExpression;
            if (sqlSelectQueryExpression.ResultSetReturnOption == SqlResultSetReturnOption.Distinct)
            {
                //distinct的分页计数要数去重后的真实行数
                countSqlExpression = BuildCountOverDistinct(sqlSelectExpression);
            }
            else
            {
                var countSqlSelectQueryExpression = sqlSelectQueryExpression.Clone();
                ProcessCountCall(countSqlSelectQueryExpression);
                countSqlExpression = GetSqlSelectExpression(countSqlSelectQueryExpression);
            }
            var pageSqlSelectExpression = ParsingPage(sqlSelectExpression, offset, pageable.PageSize);
            return new SqlSelectExpressionToPageOutputDto()
            {
                PageSqlSelectExpression = pageSqlSelectExpression,
                CountSqlSelectExpression = countSqlExpression,
                DynamicParameters = this.parameters
            };
        }

        throw new NotSupportedException("The following SQL cannot be paginated," + sourceSqlExpression.ToSql(dbType));
    }

    public virtual Expression VisitMaxMinSumAvgCall(MethodCallExpression methodCall)
    {
        var methodName = methodCall.Method.Name;
        Expression sourceExpression = null;
        SqlExpression sourceSqlExpression = null;

        SqlExpression columnSqlExpression = null;
        if (methodCall.Arguments.Count == 2)
        {
            sourceExpression = this.Visit(methodCall.Arguments[0]);
            sourceSqlExpression = GetSqlExpression(sourceExpression);
            var lambda = (LambdaExpression)this.StripQuotes(methodCall.Arguments[1]);
            var columnExpression = this.Visit(lambda);
            columnSqlExpression = GetSqlExpression(columnExpression);
        }
        else
        {
            var lambda = (LambdaExpression)this.StripQuotes(methodCall.Arguments[0]);
            var columnExpression = this.Visit(lambda);
            columnSqlExpression = GetSqlExpression(columnExpression);
        }

        var functionName = methodName;
        if (methodName == nameof(Queryable.Average))
        {
            functionName = "AVG";
        }

        var sqlFunctionCallExpression = new SqlFunctionCallExpression()
        {
            Name = new SqlIdentifierExpression()
            {
                Value = functionName
            },
            Arguments = new List<SqlExpression>()
            {
                columnSqlExpression
            }
        };
        var sqlSelectQueryExpression = GetSqlSelectQueryExpression(sourceSqlExpression);
        //distinct参与聚合时必须包子查询：SELECT Sum(p0.State) FROM (SELECT DISTINCT ...) p0
        //（把内层结果集以聚合列引用的表别名做别名，外层函数列无需改写即可解析到内层投影列）
        if (sqlSelectQueryExpression.ResultSetReturnOption == SqlResultSetReturnOption.Distinct &&
            sourceSqlExpression is SqlSelectExpression innerDistinctSelectExpression)
        {
            EnsureDistinctInnerColumns(innerDistinctSelectExpression);

            var aliasValue = ((columnSqlExpression as SqlPropertyExpression)?.Table as SqlIdentifierExpression)?.Value ?? "sb_distinct";
            innerDistinctSelectExpression.Alias = GetSqlIdentifierExpression(aliasValue);
            var outerColumn = RewriteColumnRefForDistinctWrap(columnSqlExpression, sqlSelectQueryExpression, aliasValue);
            var outerFunctionCallExpression = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = functionName
                },
                Arguments = new List<SqlExpression>()
                {
                    outerColumn
                }
            };
            var outerQuery = new SqlSelectQueryExpression()
            {
                DbType = dbType,
                Columns = new List<SqlSelectItemExpression>()
                {
                    new SqlSelectItemExpression() { Body = outerFunctionCallExpression }
                },
                From = innerDistinctSelectExpression
            };
            return GetWrapperExpression(new SqlSelectExpression() { DbType = dbType, Query = outerQuery });
        }

        sqlSelectQueryExpression.Columns.Add(new SqlSelectItemExpression()
        {
            Body = sqlFunctionCallExpression
        });
        return sourceExpression;
    }

    public virtual Expression VisitJoinCall(MethodCallExpression joinExpression)
    {
        var methodName = joinExpression.Method.Name;
        var joinType = SqlJoinType.LeftJoin;
        switch (methodName)
        {
            case nameof(RepositoryExtension.LeftJoin):
                joinType = SqlJoinType.LeftJoin;
                break;
            case nameof(RepositoryExtension.RightJoin):
                joinType = SqlJoinType.RightJoin;
                break;
            case nameof(RepositoryExtension.InnerJoin):
                joinType = SqlJoinType.InnerJoin;
                break;
        }

        var arg0 = this.Visit(joinExpression.Arguments[0]);
        var arg1 = this.Visit(joinExpression.Arguments[1]);
        var lambda = (LambdaExpression)this.StripQuotes(joinExpression.Arguments[2]);
        var arg2 = this.Visit(lambda);
        var r = GetSqlJoinExpression(GetSqlExpression(arg0), GetSqlExpression(arg1), joinType,
            GetSqlExpression(arg2) as SqlBinaryExpression);
        return GetWrapperExpression(r);
    }

    private SqlExpression GetSqlJoinExpression(SqlExpression left, SqlExpression right, SqlJoinType joinType,
        SqlBinaryExpression on)
    {
        if (left is SqlSelectExpression sqlSelectExpression)
        {
            if (sqlSelectExpression.Alias == null &&
                sqlExpressionIdToAliasMap.TryGetValue(sqlSelectExpression.Id, out var aliasValue))
            {
                sqlSelectExpression.Alias = GetSqlIdentifierExpression(aliasValue);
            }

            if (IsJoinMethod(LastMethodName) &&
                sqlSelectExpression.Query is SqlSelectQueryExpression sqlSelectQueryExpression)
            {
                sqlSelectQueryExpression.From = new SqlJoinTableExpression()
                {
                    Left = sqlSelectQueryExpression.From,
                    JoinType = joinType,
                    Right = right,
                    Conditions = on
                };
                return sqlSelectExpression;
            }
        }

        var expect = new SqlSelectExpression()
        {
            Query = new SqlSelectQueryExpression()
            {
                Columns = new List<SqlSelectItemExpression>()
                {
                },
                From = new SqlJoinTableExpression()
                {
                    Left = left,
                    JoinType = joinType,
                    Right = right,
                    Conditions = on
                },
            },
        };
        return expect;
    }

    public virtual Expression VisitSkipTakeCall(MethodCallExpression skipTakeExpression)
    {
        var methodName = skipTakeExpression.Method.Name;
        var arg0 = GetQuerySourceArgument(skipTakeExpression);
        var skipTakeExtraArguments = GetQueryExtraArguments(skipTakeExpression);
        Expression sourceExpression = null;
        var offset = 0;
        var pageSize = -1;
        if (methodName == nameof(Queryable.Take))
        {
            var takeSqlExpression = this.Visit(skipTakeExtraArguments[0]);
            var pageSizeSqlExpression = GetSqlNumberExpression(takeSqlExpression);
            pageSize = (int)pageSizeSqlExpression.Value;
            if (arg0 is MethodCallExpression { Method: { Name: nameof(Queryable.Skip) } } leftMethodCallExpression)
            {
                sourceExpression = this.Visit(GetQuerySourceArgument(leftMethodCallExpression));
                var skipExpression = this.Visit(GetQueryExtraArguments(leftMethodCallExpression)[0]);
                var offsetSqlNumberExpression = GetSqlNumberExpression(skipExpression);
                offset = (int)offsetSqlNumberExpression.Value;
            }
            else
            {
                sourceExpression = this.Visit(arg0);
            }
        }
        else if (methodName == nameof(Queryable.Skip))
        {
            sourceExpression = this.Visit(arg0);
            var skipExpression = this.Visit(skipTakeExtraArguments[0]);
            var offsetSqlNumberExpression = GetSqlNumberExpression(skipExpression);
            offset = (int)offsetSqlNumberExpression.Value;
        }

        var sqlExpression = GetSqlExpression(sourceExpression);
        var sqlSelectExpression = GetSqlSelectExpression(sqlExpression);
        AddDefaultColumns(sqlSelectExpression);
        var methodCallList = methodCallStack.ToList();
        if (methodCallList.ElementAtOrDefault(1) == nameof(RepositoryMethods.ToPage))
        {
            var internalPageable = new InternalPageable(offset, pageSize);
            return GetWrapperExpression(sqlSelectExpression, internalPageable: internalPageable);
        }
        else
        {
            var r1 = ParsingPage(sqlSelectExpression, offset, pageSize);

            return GetWrapperExpression(r1);
        }
    }

    public virtual Expression VisitWhereCall(MethodCallExpression whereCall)
    {
        if (MethodName == nameof(Queryable.GroupBy))
        {
            return whereCall;
        }
        else
        {
            var tempResult = this.Visit(GetQuerySourceArgument(whereCall));
            var sourceExpression = GetSqlExpression(tempResult);
            var lambda = (LambdaExpression)this.StripQuotes(GetQueryExtraArguments(whereCall)[0]);
            var bodyExpression = this.Visit(lambda);
            var tempBodyExpression = GetSqlExpression(bodyExpression);

            tempBodyExpression = ConvertBooleanValueToSqlBinaryExpression(tempBodyExpression);

            var r1 = MergeWhereIntoMainSqlExpression(sourceExpression, tempBodyExpression);

            return GetWrapperExpression(r1);
        }
    }

    public virtual Expression VisitHavingCall(MethodCallExpression havingCall)
    {
        if (!havingCall.Method.IsGenericMethod)
        {
            throw new Exception("Having must be generic method");
        }

        var tempResult = this.Visit(GetQuerySourceArgument(havingCall));

        //参数类型为IGroupContext<TKey,T>或IGrouping<TKey,...>，取出key类型做校验
        var predicateParameterType = ((LambdaExpression)this.StripQuotes(GetQueryExtraArguments(havingCall)[0])).Parameters[0].Type;
        var predicateKeyType = predicateParameterType.IsGenericType
            ? predicateParameterType.GetGenericArguments()[0]
            : predicateParameterType;

        if (this.context.GroupKeyType != null && this.context.GroupKeyType != predicateKeyType)
        {
            throw new InvalidOperationException("Having 的参数类型与 GroupBy 的 key 类型不一致");
        }

        var sourceExpression = GetSqlExpression(tempResult);
        var lambda = (LambdaExpression)this.StripQuotes(GetQueryExtraArguments(havingCall)[0]);
        var bodyExpression = this.Visit(lambda);
        var tempBodyExpression = GetSqlExpression(bodyExpression);

        tempBodyExpression = ConvertBooleanValueToSqlBinaryExpression(tempBodyExpression);

        var r1 = MergeHavingIntoMainSqlExpression(sourceExpression, tempBodyExpression);

        return GetWrapperExpression(r1);
    }

    /// <summary>
    /// 把having合并到主sqlExpression的group by里
    /// </summary>
    /// <param name="mainSqlExpression"></param>
    /// <param name="having"></param>
    /// <returns></returns>
    /// <exception cref="NotSupportedException"></exception>
    private SqlExpression MergeHavingIntoMainSqlExpression(SqlExpression mainSqlExpression, SqlExpression having)
    {
        if (mainSqlExpression is SqlSelectExpression
        {
            Query: SqlSelectQueryExpression sqlSelectQueryExpression
        })
        {
            var groupBy = sqlSelectQueryExpression.GroupBy;
            if (groupBy == null)
            {
                groupBy = new SqlGroupByExpression()
                {
                    DbType = this.dbType,
                    Items = new List<SqlExpression>()
                };
                sqlSelectQueryExpression.GroupBy = groupBy;
            }

            if (groupBy.Having == null)
            {
                groupBy.Having = having;
            }
            else
            {
                groupBy.Having = new SqlBinaryExpression()
                {
                    Left = groupBy.Having,
                    Operator = SqlBinaryOperator.And,
                    Right = having
                };
            }
        }
        else
        {
            throw new NotSupportedException(nameof(MergeHavingIntoMainSqlExpression));
        }

        return mainSqlExpression;
    }

    /// <summary>
    /// 把where合并到主sqlExpression里
    /// </summary>
    /// <param name="mainSqlExpression"></param>
    /// <param name="where"></param>
    /// <returns></returns>
    /// <exception cref="NotSupportedException"></exception>
    /// <summary>
    /// Find the optimistic-lock version column of an entity type, or null when absent.
    /// The property lookup is cached in ConcurrencyCheckCache (shared with the repository).
    /// </summary>
    private ColumnInfo GetConcurrencyVersionColumn(Type entityType, TableInfo table)
    {
        var versionProperty = databaseUnit.GetConcurrencyProperty(entityType);
        return versionProperty == null ? null : table.GetColumnInfo(versionProperty);
    }

    /// <summary>
    /// Translate a filter lambda to a sql predicate. bareColumn=true renders columns without
    /// table qualifier (single-table UPDATE/DELETE/GET sql), false keeps the normal table alias.
    /// Pushes a synthetic Where scope so constants and variables resolve like a real Where predicate,
    /// and restores all visitor state afterwards.
    /// </summary>
    /// <summary>
    /// Value-carrying variables created during translation live in this.parameters; CRUD paths
    /// execute with their own DynamicParameters, so merge the visitor parameters in.
    /// </summary>
    private void MergeVisitorParameters(DynamicParameters target)
    {
        foreach (var item in this.parameters.GetParamInfos)
        {
            target.GetParamInfos[item.Key] = item.Value;
        }
    }

    private SqlExpression VisitFilterLambda(LambdaExpression filter, bool bareColumn)
    {
        var oldUseBareColumn = useBareColumn;
        var oldIndex = index;
        var oldLastMethodCallsCount = lastMethodCalls.Count;
        useBareColumn = bareColumn;
        methodCallStack.Push(nameof(Queryable.Where));
        try
        {
            var bodyResult = this.Visit(filter);
            var sql = GetSqlExpression(bodyResult);
            return ConvertBooleanValueToSqlBinaryExpression(sql);
        }
        finally
        {
            methodCallStack.Pop();
            useBareColumn = oldUseBareColumn;
            index = oldIndex;
            while (lastMethodCalls.Count > oldLastMethodCallsCount)
            {
                lastMethodCalls.RemoveAt(lastMethodCalls.Count - 1);
            }
        }
    }

    /// <summary>
    /// Auto filter conditions of an entity: soft-delete IsDeleted = false plus registered global filters.
    /// </summary>
    private List<SqlExpression> GetEntityFilterConditions(Type entityType, bool bareColumn)
    {
        var result = new List<SqlExpression>();
        var softDeleteProperty = databaseUnit.GetSoftDeleteProperty(entityType);
        if (softDeleteProperty != null)
        {
            var parameter = Expression.Parameter(entityType, "x");
            var body = Expression.Equal(Expression.Property(parameter, softDeleteProperty), Expression.Constant(false));
            result.Add(VisitFilterLambda(Expression.Lambda(body, parameter), bareColumn));
        }

        foreach (var globalFilter in databaseUnit.GetGlobalFilters(entityType))
        {
            result.Add(VisitFilterLambda(globalFilter.Filter, bareColumn));
        }

        return result;
    }

    /// <summary>
    /// Merge the auto filters (soft delete, global filters) into a where holder (select/update/delete).
    /// </summary>
    private void ApplyEntityFilters(SqlExpression target, Type entityType, bool bareColumn)
    {
        foreach (var condition in GetEntityFilterConditions(entityType, bareColumn))
        {
            MergeWhereIntoMainSqlExpression(target, condition);
        }
    }
    private SqlExpression MergeWhereIntoMainSqlExpression(SqlExpression mainSqlExpression, SqlExpression where)
    {
        if (mainSqlExpression is IWhereExpression whereExpression)
        {
            if (whereExpression.Where == null)
            {
                whereExpression.Where = where;
            }
            else
            {
                whereExpression.Where = new SqlBinaryExpression()
                {
                    Left = whereExpression.Where,
                    Operator = SqlBinaryOperator.And,
                    Right = where
                };
            }
        }
        else if (mainSqlExpression is SqlSelectExpression
        {
            Query: SqlSelectQueryExpression sqlSelectQueryExpression
        } sqlSelectExpression)
        {
            MergeWhereIntoMainSqlExpression(sqlSelectQueryExpression, where);
        }

        return mainSqlExpression;
    }

    public virtual Expression VisitOrderByCall(MethodCallExpression whereCall)
    {
        var sourceExpression = this.Visit(GetQuerySourceArgument(whereCall));
        var lambda = (LambdaExpression)this.StripQuotes(GetQueryExtraArguments(whereCall)[0]);
        var bodyExpression = this.Visit(lambda);
        var bodySqlExpression = GetSqlExpression(bodyExpression);
        SqlOrderByType orderByType;
        switch (whereCall.Method.Name)
        {
            case nameof(Queryable.ThenBy):
            case nameof(Queryable.OrderBy):
                orderByType = SqlOrderByType.Asc;
                break;
            case nameof(Queryable.OrderByDescending):
            case nameof(Queryable.ThenByDescending):
                orderByType = SqlOrderByType.Desc;
                break;
            default:
                orderByType = SqlOrderByType.Asc;
                break;
        }

        SqlOrderByItemExpression sqlOrderByItemExpression = new SqlOrderByItemExpression()
        {
            Body = bodySqlExpression,
            OrderByType = orderByType
        };
        var sourceSqlExpression = GetSqlSelectQueryExpression(GetSqlExpression(sourceExpression));

        sourceSqlExpression.OrderBy ??= new SqlOrderByExpression()
        {
            Items = new List<SqlOrderByItemExpression>()
        };
        sourceSqlExpression.OrderBy.Items.Add(sqlOrderByItemExpression);

        return GetWrapperExpression(GetSqlSelectExpression(sourceSqlExpression));
    }

    public virtual Expression VisitSelectCall(MethodCallExpression selectCall)
    {
        var sourceExpression = this.Visit(GetQuerySourceArgument(selectCall));
        var lambda = (LambdaExpression)this.StripQuotes(GetQueryExtraArguments(selectCall)[0]);
        var bodyResult = this.Visit(lambda);
        var tableInfo = GetTableInfo(lambda.Body.Type);
        var sqlSelectItemExpressions = new List<SqlSelectItemExpression>();
        if (lambda.Body is ParameterExpression && bodyResult is WrapperExpression
            {
                SqlExpression: SqlIdentifierExpression sqlIdentifierExpression
            })
        {
            sqlSelectItemExpressions.Add(new SqlSelectItemExpression()
            {
                Body = new SqlIdentifierExpression()
                {
                    Value = "*"
                }
            });
        }
        else if (bodyResult is WrapperExpression { SqlExpression: SqlPropertyExpression tempSqlPropertyExpression })
        {
            sqlSelectItemExpressions.Add(new SqlSelectItemExpression() { Body = tempSqlPropertyExpression });
        }
        else if (bodyResult is WrapperExpression { SqlExpression: SqlIdentifierExpression tempSqlIdentifierExpression })
        {
            sqlSelectItemExpressions.Add(new SqlSelectItemExpression() { Body = tempSqlIdentifierExpression });
        }

        else if (bodyResult is WrapperExpression { SqlExpressions: List<SqlExpression> list })
        {
            sqlSelectItemExpressions.AddRange(list.Select(x => (SqlSelectItemExpression)x).ToList());
        }
        else if (bodyResult is WrapperExpression { SqlExpression: { } scalarSqlExpression })
        {
            //标量表达式投影，如 Select(x => x.State * 10)、Select(x => "常量")
            sqlSelectItemExpressions.Add(scalarSqlExpression is SqlSelectItemExpression scalarItem
                ? scalarItem
                : new SqlSelectItemExpression() { Body = scalarSqlExpression });
        }
        else
        {
            throw new NotSupportedException();
        }

        var sourceSqlExpression = GetSqlExpression(sourceExpression);
        var sqlSelectExpression = AppendSqlSelectItems(sourceSqlExpression, sqlSelectItemExpressions);
        var tableNameKey = GetCacheKey(tableInfo.Name);
        tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias);
        sqlExpressionIdToAliasMap.TryAdd(sqlSelectExpression.Id, tableAlias);
        return GetWrapperExpression(sqlSelectExpression);
    }

    private SqlSelectExpression AppendSqlSelectItems(SqlExpression source, List<SqlSelectItemExpression> columns)
    {
        if (source is SqlSelectExpression
            {
                Query: SqlSelectQueryExpression sqlSelectQueryExpression
            } sqlSelectExpression)
        {
            sqlSelectQueryExpression.Columns.AddRange(columns);
            return sqlSelectExpression;
        }

        var result = new SqlSelectExpression()
        {
            DbType = dbType,
            Query = new SqlSelectQueryExpression()
            {
                DbType = dbType,
                Columns = columns,
                From = source,
            }
        };
        return result;
    }

    public virtual Expression VisitGroupByCall(MethodCallExpression groupByCall)
    {
        if (!groupByCall.Method.IsGenericMethod)
        {
            throw new Exception("group by must be generic method");
        }
        var sourceExpression = this.Visit(GetQuerySourceArgument(groupByCall));
        var lambda = (LambdaExpression)this.StripQuotes(GetQueryExtraArguments(groupByCall)[0]);
        //用keySelector的返回类型作为key类型，兼容GroupBy<T, TKey>和GroupBy<T1, T2, TKey>等多种形态
        this.context.GroupKeyType = lambda.ReturnType;
        var bodyExpression = this.Visit(lambda);
        if (CheckIsHandled(bodyExpression))
        {
            return bodyExpression;
        }

        var sourceSqlExpression = GetSqlSelectQueryExpression(GetSqlExpression(sourceExpression));
        if (sourceSqlExpression.GroupBy == null)
        {
            sourceSqlExpression.GroupBy = new SqlGroupByExpression()
            {
                DbType = this.dbType,
                Items = new List<SqlExpression>()
            };
        }
        if (bodyExpression is WrapperExpression wrapperExpression)
        {
            if (wrapperExpression.SqlExpression != null)
            {
                var bodySqlExpression = GetSqlExpression(bodyExpression);
                this.context.GroupByColumns.Add(bodySqlExpression);


                sourceSqlExpression.GroupBy.Items.Add(bodySqlExpression);
            }
            else if (wrapperExpression.SqlExpressions.HasValue())
            {
                this.context.GroupByColumns.AddRange(wrapperExpression.SqlExpressions);
                sourceSqlExpression?.GroupBy.Items.AddRange(wrapperExpression.SqlExpressions);
            }
        }

        return GetWrapperExpression(GetSqlSelectExpression(sourceSqlExpression));
    }

    private bool CheckIsHandled(Expression expression)
    {
        if (expression is WrapperExpression wrapperExpression)
        {
            return wrapperExpression.IsHandled;
        }

        throw new NotSupportedException(nameof(expression));
    }

    protected override Expression VisitUnary(UnaryExpression unaryExpression)
    {
        if (unaryExpression.NodeType == ExpressionType.Convert)
        {
            return Visit(unaryExpression.Operand);
        }

        //兼容active?可空类型=1这种情况
        if (unaryExpression.NodeType == ExpressionType.Convert &&
            unaryExpression.Operand is ConstantExpression constantExpression)
        {
            return constantExpression;
        }

        var operatorString = nodeTypeMappings[unaryExpression.NodeType];


        var operand = unaryExpression.Operand;
        var middleResult = this.Visit(operand);

        if (middleResult is WrapperExpression wrapperExpression)
        {
            SqlExpression body = wrapperExpression.SqlExpression;
            if (unaryExpression.NodeType == ExpressionType.Not)
            {
                if (wrapperExpression.PropertyType == typeof(bool))
                {
                    body = new SqlBinaryExpression()
                    {
                        Left = wrapperExpression.SqlExpression,
                        Operator = SqlBinaryOperator.EqualTo,
                        Right = GetSqlNumberExpression(1)
                    };
                }

                var result = new SqlNotExpression()
                {
                    Body = body
                };
                return GetWrapperExpression(result);
            }
            else
            {
                throw new NotSupportedException("");
            }
        }
        else
        {
            throw new NotSupportedException(nameof(unaryExpression));
        }
    }

    private TableInfo GetTableInfo(Type type)
    {
        var key = GetCacheKey(type.FullName);
        if (!classNameToTableInfoMap.TryGetValue(key, out TableInfo tableInfo))
        {
            tableInfo = new TableInfo(type);
            if (databaseUnit.TableNameMapping != null)
            {
                var tableName = databaseUnit.TableNameMapping(tableInfo.Name);
                tableInfo.Name = tableName;
            }

            if (databaseUnit.ColumnNameMapping != null)
            {
                foreach (var tableInfoColumn in tableInfo.Columns)
                {
                    tableInfoColumn.Name = databaseUnit.ColumnNameMapping(tableInfoColumn.Name);
                }
            }

            classNameToTableInfoMap.TryAdd(key, tableInfo);
        }

        var tableNameKey = GetCacheKey(tableInfo.Name);
        tableNameToTableInfoMap.TryAdd(tableNameKey, tableInfo);

        if (!tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias))
        {
            tableAlias = GetTableAlias();
            tableNameToTableAliasMap.TryAdd(tableNameKey, tableAlias);
        }

        return tableInfo;
    }

    private string GetCacheKey(string key)
    {
        key = $"{databaseUnit.Id}:{key}";
        return key;
    }

    private SqlTableExpression GetSqlTableExpression(Type type)
    {
        var key = GetCacheKey(type.FullName);
        var tableInfo = GetTableInfo(type);
        classNameToSqlTableExpressionMap.TryGetOrAdd(key, out var sqlTableExpression, () =>
        {
            var table = new SqlTableExpression()
            {
                DbType = dbType,
                Name = GetSqlIdentifierExpression(tableInfo.Name),
            };
            return table;
        });
        var tableNameKey = GetCacheKey(tableInfo.Name);
        tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias);
        sqlTableExpression.Alias = GetSqlIdentifierExpression(tableAlias);
        tableExpressionToEntityTypeMap[sqlTableExpression] = type;
        return sqlTableExpression;
    }

    private bool IsJoinMethod(string methodName)
    {
        return methodName is nameof(JoinRepository2Methods.LeftJoin) or
            nameof(JoinRepository2Methods.RightJoin) or
            nameof(JoinRepository2Methods.InnerJoin);
    }

    protected override Expression VisitConstant(ConstantExpression constant)
    {
        if (constant.Value is IBaseLambdaRepository baseRepository)
        {
            SqlExpression r1 = GetSqlTableExpression(baseRepository.ElementType);

            if (methodCallStack.TryPeek(out var methodName) && IsJoinMethod(methodName))
            {
                return GetWrapperExpression(r1);
            }

            //repository.ToListAsync()
            if (methodCallStack.Count == 0)
            {
                r1 = GetSqlSelectExpression(r1);
            }
            //如果是方法解析的最底层，即repository仓库本身，则开始构建最基础的增删改查sqlExpression，比如repository.where.orderby.tolist
            else if (index >= methodCallStack.Count)
            {
                var lastMethodName = methodCallStack.Last();
                if (lastMethodName == nameof(RepositoryMethods.Delete))
                {
                    var chainSoftDeleteProperty = databaseUnit.GetSoftDeleteProperty(baseRepository.ElementType);
                    if (chainSoftDeleteProperty != null)
                    {
                        //soft delete: UPDATE ... SET flag = true, the chain where merges afterwards
                        if (r1 is SqlTableExpression softDeleteTableExpressionNode)
                        {
                            //UPDATE target must not carry an alias (SqlServer rejects "update t as t0")
                            softDeleteTableExpressionNode.Alias = null;
                        }

                        var softDeleteUpdateExpression = new SqlUpdateExpression()
                        {
                            DbType = dbType,
                            Table = r1
                        };
                        var softDeleteTable = this.GetTableInfo(baseRepository.ElementType);
                        var isDeletedColumn = softDeleteTable.Columns.FirstOrDefault(x => x.PropertyName == chainSoftDeleteProperty.Name);
                        softDeleteUpdateExpression.Items.Add(new SqlBinaryExpression()
                        {
                            Left = GetSqlIdentifierExpression(isDeletedColumn.Name),
                            Operator = SqlBinaryOperator.EqualTo,
                            Right = GetSqlVariableExpressionWithValueAndDynamicName(true)
                        });
                        r1 = softDeleteUpdateExpression;
                    }
                    else
                    {
                        r1 = new SqlDeleteExpression()
                        {
                            DbType = dbType,
                            Table = r1
                        };
                    }

                    ApplyEntityFilters(r1, baseRepository.ElementType, true);
                }
                else if (lastMethodName == nameof(RepositoryMethods.ToUpdate))
                {
                    if (r1 is SqlTableExpression sqlTableExpression)
                    {
                        sqlTableExpression.Alias = null;
                    }

                    r1 = new SqlUpdateExpression()
                    {
                        DbType = dbType,
                        Table = r1
                    };
                    ApplyEntityFilters(r1, baseRepository.ElementType, true);
                }
                else
                {
                    r1 = GetSqlSelectExpression(r1);
                }
            }

            return GetWrapperExpression(r1);
        }
        else if (constant.Value is string strValue)
        {
            if (MethodName == nameof(Queryable.Select))
            {
                var sqlSelectItemExpression = new SqlSelectItemExpression()
                {
                    Body = new SqlStringExpression()
                    {
                        Value = strValue
                    }
                };
                return GetWrapperExpression(sqlSelectItemExpression);
            }
            else if (MethodName == nameof(RepositoryMethodsCache.SetValue) ||
                     MethodName == nameof(Queryable.Where) ||
                     MethodName == nameof(RepositoryMethodsCache.Having)||
                     MethodName == nameof(Queryable.FirstOrDefault) || MethodName == nameof(Queryable.First) ||
                     MethodName == nameof(Queryable.Count))
            {
                //在Oracle中,空字符串''会被当作 NULL 处理
                if (isOracle && MethodName == nameof(Queryable.Where) && strValue.IsNullOrWhiteSpace())
                {
                    var sqlNullExpression = GetSqlNullExpression();
                    return GetWrapperExpression(sqlNullExpression);
                }

                var r1 = GetSqlVariableExpressionWithValueAndDynamicName(strValue);

                return GetWrapperExpression(r1);
            }
            else
            {
                //其它方法上下文（Contains/EndsWith/ToUpper等映射函数的参数）统一参数化，
                //字符串字面量不再是"只有白名单方法才能用"的特例
                var r1 = GetSqlVariableExpressionWithValueAndDynamicName(strValue);

                return GetWrapperExpression(r1);
            }
        }
        else if (constant.Value.IsNumeric())
        {
            return GetWrapperExpression(GetSqlNumberExpression(Convert.ToDecimal(constant.Value)));
        }
        else if (constant.Value is bool boolValue)
        {
            return GetWrapperExpression(new SqlBoolExpression()
            {
                Value = boolValue
            });
        }

        return base.VisitConstant(constant);
    }

    private SqlNullExpression GetSqlNullExpression()
    {
        return new SqlNullExpression()
        {
            DbType = dbType
        };
    }

    protected override Expression VisitParameter(ParameterExpression param)
    {
        var tableName = DbQueryUtil.GetTableName(param.Type);
        var tableExpression = GetSqlIdentifierExpression(tableName);
        return GetWrapperExpression(tableExpression);
    }

    private object GetValue(Expression member)
    {
        var objectMember = Expression.Convert(member, typeof(object));
        var getterLambda = Expression.Lambda<Func<object>>(objectMember);
        var getter = getterLambda.Compile();
        var value = getter();
        if (member is MethodCallExpression { Method: { Name: nameof(Enumerable.Distinct) } } &&
            value is IEnumerable enumerable and not string)
        {
            var list = new List<object>();
            foreach (var o in enumerable)
            {
                list.Add(o);
            }

            return list;
        }

        return value;
    }

    private Expression GetConstExpression(Expression member)
    {
        var tempResult = GetValue(member);
        var tempR = new SqlExpression();
        if (tempResult.IsNumeric())
        {
            tempR = GetSqlNumberExpression(Convert.ToDecimal(tempResult));
        }
        else if (tempResult is bool boolValue)
        {
            tempR = new SqlBoolExpression()
            {
                Value = boolValue
            };
        }
        else if (tempResult is string str)
        {
            tempR = new SqlStringExpression()
            {
                Value = str
            };
        }
        else if (tempResult is null)
        {
            if (member is MemberExpression memberExpression)
            {
                tempR = GetSqlVariableExpressionWithValueAndDynamicName(tempResult, valueType: memberExpression.Type);
            }
            else
            {
                throw new NotSupportedException(nameof(member));
            }
        }
        else
        {
            tempR = GetSqlVariableExpressionWithValueAndDynamicName(tempResult);
        }

        return GetWrapperExpression(tempR);
    }

    private Expression GetWrapperExpression(SqlExpression sqlExpression, Type propertyType = null,
        SqlExpression countSqlExpression = null, IPageable pageable = null, InternalPageable internalPageable = null,
        bool? isIgnoreWhenUpdate = null)
    {
        return new WrapperExpression()
        {
            SqlExpression = sqlExpression,
            PropertyType = propertyType,
            CountSqlExpression = countSqlExpression,
            Pageable = pageable,
            InternalPageable = internalPageable,
            IsIgnoreWhenUpdate = isIgnoreWhenUpdate
        };
    }

    private SqlPropertyExpression GetSqlPropertyExpression(Type type, PropertyInfo propertyInfo)
    {
        var tableInfo = GetTableInfo(type);
        var columnInfo = tableInfo.GetColumnInfo(propertyInfo);
        var tableNameKey = GetCacheKey(tableInfo.Name);
        tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias);
        var sqlPropertyExpression = new SqlPropertyExpression()
        {
            DbType = dbType,
            Table = useBareColumn ? null : GetSqlIdentifierExpression(tableAlias),
            Name = GetSqlIdentifierExpression(columnInfo.Name)
        };
        return sqlPropertyExpression;
    }

    protected override Expression VisitMember(MemberExpression memberExpression)
    {
        if (memberExpression.Expression == null)
        {
            return base.VisitMember(memberExpression);
        }

        //group by里的key，比如x.Key、x.Key.OrderNo
        if (TryVisitGroupKey(memberExpression, out var groupKeyResult))
        {
            return groupKeyResult;
        }

        //闭包变量持有的仓储（表达式树里表现为成员访问）：语义上等价于常量仓储，
        //交给常量分支构建查询源，支撑 Where(x => otherRepo.Where(...).Any()) 这类子查询
        if (GetMemberExpressionLastExpression(memberExpression) is ConstantExpression &&
            GetValue(memberExpression) is IBaseLambdaRepository closureRepository)
        {
            return this.Visit(Expression.Constant(closureRepository));
        }

        //可空类型 HasValue → col IS NOT NULL（三元判断可空字段时用）
        if (memberExpression.Member.Name == "HasValue" &&
            memberExpression.Member.DeclaringType?.IsNullable() == true &&
            memberExpression.Expression != null)
        {
            var innerExpression = GetSqlExpression(this.Visit(memberExpression.Expression));
            return GetWrapperExpression(new SqlBinaryExpression()
            {
                Left = innerExpression,
                Operator = SqlBinaryOperator.IsNot,
                Right = new SqlNullExpression() { DbType = dbType }
            });
        }

        if (scopes.Any())
        {
            var top = scopes.Peek();
            if (top.ParameterExpression == memberExpression.Expression)
            {
                switch (top.ScopeKind)
                {
                    case VisitorScopeKind.GroupBy:
                        break;
                    case VisitorScopeKind.Table:
                        if (memberExpression.Expression is ParameterExpression parameterExpression &&
                            memberExpression.Member is PropertyInfo p2)
                        {
                            if (parameterExpression.Type?.Name.Contains("JoinCondition`") == true)
                            {
                                var tableInfo = GetTableInfo(p2.PropertyType);
                                var tableNameKey = GetCacheKey(tableInfo.Name);
                                tableNameToTableAliasMap.TryGetValue(tableNameKey, out var tableAlias);
                                var sqlPropertyExpression =
                                    GetSqlPropertyExpression(tableAlias, "*");
                                return GetWrapperExpression(sqlPropertyExpression);
                            }
                            else
                            {
                                var sqlPropertyExpression =
                                    GetSqlPropertyExpression(parameterExpression.Type, p2);
                                var isIgnoreWhenUpdate = p2.GetCustomAttribute<IgnoreWhenUpdateAttribute>() != null;
                                return GetWrapperExpression(sqlPropertyExpression, isIgnoreWhenUpdate: isIgnoreWhenUpdate);
                            }
                        }
                        break;
                    default:
                        throw new Exception("not support");
                }
            }
        }
        //区分groupBy,单独提取列名，已迁移到TryVisitGroupKey方法里

        //解析静态值,例如dto里的参数，dto.Name
        if (IsNullableGetValue(memberExpression))
        {
            return Visit(memberExpression.Expression);
        }
        else if (GetNumberOfMemberExpressionLayers(memberExpression) > 0 &&
                 GetMemberExpressionLastExpression(memberExpression) is ConstantExpression constantExpression)
        {
            var value = GetConstExpression(memberExpression);
            return value;
        }
        else if (GetNumberOfMemberExpressionLayers(memberExpression) > 0
                 && memberExpression.Member == SbUtil.StringLengthPropertyInfo)
        {
            var middleExpression = this.Visit(memberExpression.Expression);
            var sqlExpression = GetSqlExpression(middleExpression);
            var r1 = new SqlFunctionCallExpression()
            {
                Name = new SqlIdentifierExpression()
                {
                    Value = lengthName
                },
                Arguments = new List<SqlExpression>()
                {
                    sqlExpression
                }
            };
            return GetWrapperExpression(r1);
        }
        //解析类似于it.T1.Name这种
        else if (GetNumberOfMemberExpressionLayers(memberExpression) == 2 &&
                 memberExpression.Expression is MemberExpression rightSecondMemberExpression &&
                 memberExpression.Member is PropertyInfo propertyInfo)
        {
            var sqlPropertyExpression =
                GetSqlPropertyExpression(rightSecondMemberExpression.Member.GetMemberType(), propertyInfo);
            return GetWrapperExpression(sqlPropertyExpression);
        }
        else if (GetNumberOfMemberExpressionLayers(memberExpression) == 3 && memberExpression.Member.Name == "Length" &&
                 memberExpression.Member.DeclaringType == typeof(string))
        {
            throw new Exception("not support");
        }
        //如果是匿名类
        else if (GetNumberOfMemberExpressionLayers(memberExpression) > 0 &&
                 GetMemberExpressionLastExpression(memberExpression) is NewExpression newExpression &&
                 newExpression.Arguments.Any() && newExpression.Arguments[0] is ConstantExpression)
        {
            var value = GetValue(memberExpression);
            var r1 = GetSqlVariableExpressionWithValueAndDynamicName(value);
            return GetWrapperExpression(r1);
        }
        //如果是可以直接获取值得
        else if (memberExpression.Expression is MemberExpression parentExpression)
        {
            //判断是否为可空类型
            if (IsNullableGetValue(memberExpression))
            {
                var middleExpression = this.Visit(parentExpression);
                return middleExpression;
            }
            else
            {
                var value = GetConstExpression(memberExpression);
                return value;
            }
        }
        //如果是it.name这种形式或者it.T1
        else if (memberExpression.Expression is ParameterExpression parameterExpression &&
                 memberExpression.Member is PropertyInfo p2)
        {
            if (parameterExpression.Type?.Name.Contains("JoinCondition`") == true)
            {
                var tableInfo = GetTableInfo(p2.PropertyType);
                var tableNameKey = GetCacheKey(tableInfo.Name);
                tableNameToTableAliasMap.TryGetValue(tableNameKey, out var tableAlias);
                var sqlPropertyExpression =
                    GetSqlPropertyExpression(tableAlias, "*");
                return GetWrapperExpression(sqlPropertyExpression);
            }
            else
            {
                var sqlPropertyExpression =
                    GetSqlPropertyExpression(parameterExpression.Type, p2);
                var isIgnoreWhenUpdate = p2.GetCustomAttribute<IgnoreWhenUpdateAttribute>() != null;
                return GetWrapperExpression(sqlPropertyExpression, isIgnoreWhenUpdate: isIgnoreWhenUpdate);
            }
        }
        //如果是constant
        else if (memberExpression.Expression is ConstantExpression c2)
        {
            var value = GetConstExpression(c2);
            return value;
        }
        //如果是匿名类
        else if (memberExpression.Expression is NewExpression ne2 && ne2.Arguments.Any() &&
                 ne2.Arguments[0] is ConstantExpression)
        {
            var value = GetConstExpression(memberExpression);
            return value;
        }
        //如果是new一个实例，如it.Time == new TestWhereNewDatetime().Time
        else if (memberExpression.Expression is NewExpression newExpression2)
        {
            var value = GetConstExpression(memberExpression);
            return value;
        }
        else
        {
            throw new NotSupportedException(this.MethodName);
        }
    }


    private T AppendQualifier<T>(T t) where T : IQualifierExpression
    {
        t.LeftQualifiers = leftQualifiers;
        t.RightQualifiers = rightQualifiers;
        return t;
    }

    /// <summary>
    /// 判断是否可空类型
    /// </summary>
    /// <param name="memberExpression"></param>
    /// <returns></returns>
    private bool IsNullableGetValue(MemberExpression memberExpression)
    {
        return memberExpression.Member != null && memberExpression.Member.Name == nameof(Nullable<int>.Value) &&
               memberExpression.Member.DeclaringType?.IsNullable() == true;
    }

    /// <summary>
    /// 获取嵌套的member的层数
    /// </summary>
    /// <param name="expression"></param>
    /// <returns></returns>
    private int GetNumberOfMemberExpressionLayers(Expression expression)
    {
        var result = 0;
        if (expression is MemberExpression memberExpression)
        {
            result++;
            result += GetNumberOfMemberExpressionLayers(memberExpression.Expression);
        }

        return result;
    }

    /// <summary>
    /// 获取memberexpression嵌套的最后一个expression,例如it.T1.Name
    /// </summary>
    /// <param name="expression"></param>
    /// <returns></returns>
    private Expression GetMemberExpressionLastExpression(Expression expression)
    {
        if (expression is MemberExpression memberExpression)
        {
            return GetMemberExpressionLastExpression(memberExpression.Expression);
        }
        else
        {
            return expression;
        }
    }

    /// <summary>
    /// 获取嵌套的指定层数的memberExpression,比如it.T1.Name这种，获取第二层，即.Name这层
    /// </summary>
    /// <param name="expression"></param>
    /// <param name="numberOfLayers">嵌套的层数</param>
    /// <returns></returns>
    private MemberExpression GetNestedMemberExpression(Expression expression, int numberOfLayers, int currentLayer = 0)
    {
        if (expression is MemberExpression memberExpression)
        {
            currentLayer++;
            if (currentLayer == numberOfLayers)
            {
                return memberExpression;
            }

            var next = GetNestedMemberExpression(memberExpression.Expression, numberOfLayers, currentLayer);
            if (next == null)
            {
                throw new NotSupportedException($"can not find {numberOfLayers} memberExpression");
            }

            return next;
        }
        else
        {
            return null;
        }
    }

    protected override Expression VisitMemberInit(MemberInitExpression memberInitExpression)
    {
        var list = new List<SqlExpression>();

        for (int i = 0; i < memberInitExpression.Bindings.Count; i++)
        {
            var binding = memberInitExpression.Bindings[i];
            var memberInfo = binding.Member;
            if (!(memberInfo is PropertyInfo))
            {
                throw new NotSupportedException(memberInfo.ToString());
            }

            if (binding is MemberAssignment memberAssignment)
            {
                var columnExpression = this.Visit(memberAssignment.Expression);
                var sqlExpression = GetSqlExpression(columnExpression);
                var aliasName = memberAssignment.Member.Name;
                var sqlSelectItemExpression = sqlExpression is SqlSelectItemExpression exp
                    ? exp
                    : new SqlSelectItemExpression()
                    {
                        Body = sqlExpression,
                    };
                sqlSelectItemExpression.Alias = GetSqlIdentifierExpression(DbQueryUtil.GetColumnName(memberInfo));
                list.Add(sqlSelectItemExpression);
            }
            else
            {
                throw new NotSupportedException("argument can not parse");
            }
        }

        if (list.Any())
        {
            return new WrapperExpression()
            {
                SqlExpressions = list
            };
        }

        return new WrapperExpression() { IsHandled = true };
    }

    protected override Expression VisitNew(NewExpression newExpression)
    {
        //it.Time == new DateTime(2024, 7, 23)
        if (newExpression.Members == null)
        {
            var value = GetConstExpression(newExpression);
            return value;
        }

        var list = new List<SqlExpression>();

        for (int i = 0; i < newExpression.Members.Count; i++)
        {
            var argument = newExpression.Arguments[i];
            var memberInfo = newExpression.Members[i];
            var middleResult = this.Visit(argument);
            var bodySqlExpression = GetSqlExpression(middleResult);
            if (MethodName == nameof(Queryable.Select))
            {
                var sqlSelectItemExpression = bodySqlExpression is SqlSelectItemExpression exp
                    ? exp
                    : new SqlSelectItemExpression()
                    {
                        Body = bodySqlExpression,
                    };
                sqlSelectItemExpression.Alias = GetSqlIdentifierExpression(DbQueryUtil.GetColumnName(memberInfo));

                list.Add(sqlSelectItemExpression);
            }
            else if (MethodName == nameof(Queryable.GroupBy))
            {
                list.Add(bodySqlExpression);
            }
            else
            {
                throw new NotSupportedException("parse error");
            }
        }

        if (list.Any())
        {
            return new WrapperExpression()
            {
                SqlExpressions = list
            };
        }

        return new WrapperExpression() { IsHandled = true };
    }

    /// <summary>
    /// 增加默认列
    /// </summary>
    private void AddDefaultColumns(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlSelectExpression
            {
                Query: SqlSelectQueryExpression sqlSelectQueryExpression
            } sqlSelectExpression)
        {
            if (sqlSelectQueryExpression.Columns.Count == 0 &&
                sqlSelectQueryExpression.From is SqlTableExpression sqlTableExpression &&
                tableNameToTableInfoMap.TryGetValue(GetCacheKey(sqlTableExpression.Name.Value), out var sqlInfo))
            {
                if (sqlSelectQueryExpression.GroupBy?.Items.HasValue() == true)
                {
                    sqlSelectQueryExpression.OrderBy.Items.AddRange(sqlSelectQueryExpression.GroupBy.Items.Select(x =>
                        new SqlOrderByItemExpression()
                        {
                            Body = x
                        }));
                    sqlSelectQueryExpression.GroupBy = null;
                }

                var tableNameKey = GetCacheKey(sqlInfo.Name);
                tableNameToTableAliasMap.TryGetValue(tableNameKey, out string tableAlias);
                foreach (var sqlInfoColumnInfo in sqlInfo.Columns)
                {
                    sqlSelectQueryExpression.Columns.Add(new SqlSelectItemExpression()
                    {
                        Body = GetSqlPropertyExpression(tableAlias, sqlInfoColumnInfo.Name),
                        Alias = GetSqlIdentifierExpression(sqlInfoColumnInfo.PropertyName)
                    });
                }
            }
        }
    }

    private SqlExpression GetSqlExpression(Expression expression)
    {
        if (expression is WrapperExpression wrapperExpression)
        {
            wrapperExpression.SqlExpression.DbType = dbType;
            return wrapperExpression.SqlExpression;
        }
        else if (expression is ConstantExpression { Value: null } constantExpression)
        {
            return new SqlNullExpression();
        }

        throw new NotSupportedException(nameof(expression));
    }

    private SqlSelectExpression GetSqlSelectExpression(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlSelectExpression s1)
        {
            return s1;
        }
        else if (sqlExpression is SqlSelectQueryExpression s3)
        {
            return new SqlSelectExpression()
            {
                DbType = this.dbType,
                Query = s3
            };
        }
        else if (sqlExpression is SqlTableExpression s2)
        {
            var query = GetSqlSelectQueryExpression(sqlExpression);
            var selectExpression = new SqlSelectExpression()
            {
                DbType = this.dbType,
                Query = query
            };
            //soft-delete/global filters: applied exactly once when a base table is wrapped into a select
            if (tableExpressionToEntityTypeMap.TryGetValue(s2, out var filterEntityType))
            {
                ApplyEntityFilters(selectExpression, filterEntityType, false);
            }

            return selectExpression;
        }

        throw new NotSupportedException(nameof(GetSqlSelectExpression));
    }

    private SqlSelectQueryExpression GetSqlSelectQueryExpression(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlSelectExpression { Query: SqlSelectQueryExpression s4 })
        {
            return s4;
        }
        else if (sqlExpression is SqlSelectQueryExpression s1)
        {
            return s1;
        }
        else if (sqlExpression is SqlTableExpression s2)
        {
            var tempR = new SqlSelectQueryExpression()
            {
                DbType = dbType,
                Columns = new List<SqlSelectItemExpression>(),
                From = s2,
            };
            return tempR;
        }

        throw new NotSupportedException(nameof(GetSqlSelectQueryExpression));
    }

    private SqlNumberExpression GetSqlNumberExpression(Expression expression)
    {
        if (expression is WrapperExpression
            {
                SqlExpression: SqlNumberExpression sqlNumberExpression
            } wrapperExpression)
        {
            return sqlNumberExpression;
        }

        throw new NotSupportedException(nameof(expression));
    }

    private SqlNumberExpression GetSqlNumberExpression(decimal value)
    {
        return new SqlNumberExpression()
        {
            Value = value,
            DbType = dbType
        };
    }

    public virtual DbQueryResult Insert<T>(T insertEntity)
    {
        var key = $"GetSqlInsertExpression:{GetCacheKey(typeof(T).FullName)}";
        var cacheResult = DbQueryResultDic.GetOrAdd(key, x =>
        {
            var table = this.GetTableInfo(typeof(T));
            var dbType = this.dbType;
            var tableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(table.Name),
            };
            if (table.Schema.HasText())
            {
                tableExpression.Schema = GetSqlIdentifierExpression(table.Schema);
            }

            var insertExpression = new SqlInsertExpression()
            {
                DbType = dbType,
                Table = tableExpression
            };
            var valueExpressions = new List<SqlExpression>();
            foreach (var column in table.Columns)
            {
                var columnName = column.Name;
                if (column.IsKey && column.IsDatabaseGeneratedIdentity && !databaseUnit.IsDataMigrateMode)
                {
                    continue;
                }

                insertExpression.Columns.Add(GetSqlIdentifierExpression(columnName));

                valueExpressions.Add(new SqlVariableExpression()
                {
                    DbType = dbType,
                    Prefix = this.prefix,
                    Name = columnName
                });
            }

            insertExpression.ValuesList.Add(valueExpressions);

            var result = new DbQueryResult()
            {
                ExecuteSqlExpression = insertExpression,
            };

            var keyColumn = table.Columns.FirstOrDefault(it =>
                it.IsKey && it.IsDatabaseGeneratedIdentity && it.Name.ToLower() == "id");
            if (keyColumn != null)
            {
                switch (dbType)
                {
                    case DbType.SqlServer:
                        result.LastInsertIdSql = "select SCOPE_IDENTITY() id";
                        break;
                    case DbType.MySql:
                        result.LastInsertIdSql = "select LAST_INSERT_ID()";
                        break;
                    case DbType.Pgsql:
                        insertExpression.Returning = new SqlReturningExpression()
                        {
                            DbType = this.dbType,
                            Items = new List<SqlExpression>()
                            {
                                new SqlSelectItemExpression()
                                {
                                    Body = GetSqlIdentifierExpression(keyColumn.Name)
                                }
                            }
                        };
                        break;
                    case DbType.Sqlite:
                        result.LastInsertIdSql = "SELECT last_insert_rowid() id";
                        break;
                    case DbType.Oracle:
                        insertExpression.Returning = new SqlReturningExpression()
                        {
                            DbType = this.dbType,
                            Items = new List<SqlExpression>()
                            {
                                new SqlSelectItemExpression()
                                {
                                    Body = GetSqlIdentifierExpression(keyColumn.Name)
                                },
                            },
                            IntoVariables = new List<SqlExpression>()
                            {
                                new SqlVariableExpression()
                                {
                                    Name = keyColumn.Name,
                                    Prefix = prefix,
                                    DbType = dbType
                                }
                            }
                        };

                        break;
                }

                result.IdKeyPropertyInfo = keyColumn.Property;
                result.IdName = keyColumn.Name;
            }

            return result;
        });
        cacheResult = cacheResult.Clone();
        cacheResult.DynamicParameters = new DynamicParameters(insertEntity);

        return cacheResult;
    }

    public DbQueryResult Update<T>(T updateEntity)
    {
        var typeName = typeof(T).FullName;
        var key = $"GetSqlUpdateExpression:{GetCacheKey(typeName)}";
        var sqlUpdateExpression = sqlUpdateExpressionDic.GetOrAdd(key, x =>
        {
            var table = this.GetTableInfo(typeof(T));
            var dbType = this.dbType;

            var keyColumns = table.Columns.Where(it => it.IsKey).ToList();
            sqlExpressionKeyColumnDic.TryAdd(key, keyColumns);
            if (!keyColumns.Any())
            {
                throw new Exception("Please set the primary key");
            }

            var tableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(table.Name)
            };
            if (table.Schema.HasText())
            {
                tableExpression.Schema = GetSqlIdentifierExpression(table.Schema);
            }

            var updateExpression = new SqlUpdateExpression()
            {
                DbType = dbType,
                Table = tableExpression
            };

            var versionColumn = GetConcurrencyVersionColumn(typeof(T), table);
            var columns = table.Columns.Where(it => !it.IsKey && !it.IsIgnoreWhenUpdate && !it.IsIgnore).ToList();

            foreach (var column in columns)
            {
                if (versionColumn != null && column.Name == versionColumn.Name)
                {
                    continue;
                }

                var columnName = column.Name;

                updateExpression.Items.Add(new SqlBinaryExpression()
                {
                    Left = GetSqlIdentifierExpression(columnName),
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = GetSqlVariableExpressionWithSpecifiedName(columnName)
                });
            }

            //optimistic lock: SET Version = @Version + 1
            if (versionColumn != null)
            {
                updateExpression.Items.Add(new SqlBinaryExpression()
                {
                    Left = GetSqlIdentifierExpression(versionColumn.Name),
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = new SqlBinaryExpression()
                    {
                        Left = GetSqlVariableExpressionWithSpecifiedName(versionColumn.Name),
                        Operator = SqlBinaryOperator.Add,
                        Right = GetSqlNumberExpression(1)
                    }
                });
            }

            return updateExpression;
        });

        sqlExpressionKeyColumnDic.TryGetValue(key, out var keyColumns);
        sqlUpdateExpression = sqlUpdateExpression.Clone();
        sqlUpdateExpression.Where = BuildWhereExpression(updateEntity, keyColumns);
        //optimistic lock: AND Version = @Version (bound from the entity at execution time)
        var updateVersionColumn = GetConcurrencyVersionColumn(typeof(T), this.GetTableInfo(typeof(T)));
        if (updateVersionColumn != null)
        {
            MergeWhereIntoMainSqlExpression(sqlUpdateExpression, new SqlBinaryExpression()
            {
                Left = GetSqlIdentifierExpression(updateVersionColumn.Name),
                Operator = SqlBinaryOperator.EqualTo,
                Right = GetSqlVariableExpressionWithSpecifiedName(updateVersionColumn.Name)
            });
        }

        ApplyEntityFilters(sqlUpdateExpression, typeof(T), true);
        var cacheResult = new DbQueryResult
        {
            ExecuteSqlExpression = sqlUpdateExpression,
            DynamicParameters = new DynamicParameters(updateEntity)
        };
        MergeVisitorParameters(cacheResult.DynamicParameters);
        return cacheResult;
    }

    private SqlBinaryExpression BuildWhereExpression<T>(T entity, List<ColumnInfo> columnInfos)
    {
        SqlBinaryExpression where = null;
        foreach (var column in columnInfos)
        {
            var columnName = column.Name;
            var propertyName = column.PropertyName;

            if (entity.GetPropertyValue(propertyName) is null)
            {
                var condition = new SqlBinaryExpression()
                {
                    Left = GetSqlIdentifierExpression(columnName),
                    Operator = SqlBinaryOperator.Is,
                    Right = new SqlNullExpression()
                    {
                        DbType = dbType
                    }
                };
                where = CombineWhereSqlExpression(where, condition);
            }
            else
            {
                var condition = new SqlBinaryExpression()
                {
                    Left = GetSqlIdentifierExpression(columnName),
                    Operator = SqlBinaryOperator.EqualTo,
                    Right = new SqlVariableExpression()
                    {
                        DbType = dbType,
                        Prefix = this.prefix,
                        Name = columnName
                    }
                };

                condition = TransformSqlBinaryExpressionForMysqlFloat(condition,
                    column.Property.PropertyType);
                where = CombineWhereSqlExpression(where, condition);
            }
        }

        return where;
    }

    private SqlBinaryExpression CombineWhereSqlExpression(SqlBinaryExpression where, SqlBinaryExpression condition)
    {
        if (where == null)
        {
            where = condition;
        }
        else
        {
            where =
                new SqlBinaryExpression()
                {
                    Left = where,
                    Operator = SqlBinaryOperator.And,
                    Right = condition
                };
        }

        return where;
    }

    public DbQueryResult Get<T>(object id)
    {
        var key = $"GetSqlSelectExpressionById:{GetCacheKey(typeof(T).FullName)}";
        var cacheResult = DbQueryResultDic.GetOrAdd(key, x =>
        {
            var table = this.GetTableInfo(typeof(T));
            var dbType = this.dbType;

            var idColumn = table.Columns.FirstOrDefault(it => it.IsKey && it.Name.ToLower() == "id");

            if (idColumn == null)
            {
                throw new Exception("the id column is required");
            }

            var tableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(table.Name)
            };
            if (table.Schema.HasText())
            {
                tableExpression.Schema = GetSqlIdentifierExpression(table.Schema);
            }

            var sqlSelectQueryExpression = new SqlSelectQueryExpression()
            {
                From = tableExpression
            };
            var sqlSelectExpression = new SqlSelectExpression()
            {
                DbType = dbType,
                Query = sqlSelectQueryExpression
            };

            var columns = table.Columns.Where(it => !it.IsIgnore).ToList();

            foreach (var column in columns)
            {
                var columnName = column.Name;

                sqlSelectQueryExpression.Columns.Add(new SqlSelectItemExpression()
                {
                    Body = GetSqlIdentifierExpression(columnName)
                });
            }

            sqlSelectQueryExpression.Where = new SqlBinaryExpression()
            {
                Left = GetSqlIdentifierExpression(idColumn.Name),
                Operator = SqlBinaryOperator.EqualTo,
                Right = GetSqlVariableExpressionWithSpecifiedName(idColumn.Name.ToLower())
            };

            var r = new DbQueryResult()
            {
                ExecuteSqlExpression = sqlSelectExpression
            };

            return r;
        });
        var dp = new DynamicParameters();
        dp.Add("id", id);
        cacheResult = cacheResult.Clone();
        //deep clone the sql: DbQueryResult.Clone shares the expression, filters must not leak into the cached template
        cacheResult.ExecuteSqlExpression = cacheResult.ExecuteSqlExpression.InternalClone();
        ApplyEntityFilters(cacheResult.ExecuteSqlExpression, typeof(T), true);
        MergeVisitorParameters(dp);
        cacheResult.DynamicParameters = dp;
        return cacheResult;
    }

    public DbQueryResult GetAll<T>()
    {
        var key = $"GetSqlSelectExpression:{GetCacheKey(typeof(T).FullName)}";
        var cacheResult = DbQueryResultDic.GetOrAdd(key, x =>
        {
            var table = this.GetTableInfo(typeof(T));
            var dbType = this.dbType;

            var tableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(table.Name)
            };
            if (table.Schema.HasText())
            {
                tableExpression.Schema = GetSqlIdentifierExpression(table.Schema);
            }

            var sqlSelectQueryExpression = new SqlSelectQueryExpression()
            {
                From = tableExpression
            };
            var sqlSelectExpression = new SqlSelectExpression()
            {
                DbType = dbType,
                Query = sqlSelectQueryExpression
            };

            var columns = table.Columns;

            foreach (var column in columns)
            {
                var columnName = column.Name;

                sqlSelectQueryExpression.Columns.Add(new SqlSelectItemExpression()
                {
                    Body = GetSqlIdentifierExpression(columnName)
                });
            }

            var r = new DbQueryResult()
            {
                ExecuteSqlExpression = sqlSelectExpression
            };

            return r;
        });

        cacheResult = cacheResult.Clone();
        //deep clone the sql: DbQueryResult.Clone shares the expression, filters must not leak into the cached template
        cacheResult.ExecuteSqlExpression = cacheResult.ExecuteSqlExpression.InternalClone();
        ApplyEntityFilters(cacheResult.ExecuteSqlExpression, typeof(T), true);
        var getAllParameters = new DynamicParameters();
        MergeVisitorParameters(getAllParameters);
        cacheResult.DynamicParameters = getAllParameters;
        return cacheResult;
    }

    public DbQueryResult Delete<T>(T deleteEntity)
    {
        var typeName = typeof(T).FullName;
        var key = $"GetSqlDeleteExpression:{GetCacheKey(typeof(T).FullName)}";
        var sqlDeleteExpression = sqlDeleteExpressionDic.GetOrAdd(key, x =>
        {
            var table = this.GetTableInfo(typeof(T));
            var dbType = this.dbType;

            var tableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(table.Name)
            };
            if (table.Schema.HasText())
            {
                tableExpression.Schema = GetSqlIdentifierExpression(table.Schema);
            }

            var sqlDeleteExpression = new SqlDeleteExpression()
            {
                DbType = dbType,
                Table = tableExpression
            };

            var columns = table.Columns.Where(it => !it.IsIgnore).ToList();
            sqlExpressionKeyColumnDic.TryAdd(key, columns);
            return sqlDeleteExpression;
        });

        sqlExpressionKeyColumnDic.TryGetValue(key, out var keyColumns);
        sqlDeleteExpression = sqlDeleteExpression.Clone();
        var deleteSoftDeleteProperty = databaseUnit.GetSoftDeleteProperty(typeof(T));
        if (deleteSoftDeleteProperty != null)
        {
            //soft delete: UPDATE ... SET IsDeleted = true WHERE keys
            var softDeleteTable = this.GetTableInfo(typeof(T));
            var softDeleteTableExpression = new SqlTableExpression()
            {
                Name = GetSqlIdentifierExpression(softDeleteTable.Name)
            };
            if (softDeleteTable.Schema.HasText())
            {
                softDeleteTableExpression.Schema = GetSqlIdentifierExpression(softDeleteTable.Schema);
            }

            var isDeletedColumn = softDeleteTable.Columns.FirstOrDefault(x => x.PropertyName == deleteSoftDeleteProperty.Name);
            var softDeleteUpdateExpression = new SqlUpdateExpression()
            {
                DbType = dbType,
                Table = softDeleteTableExpression
            };
            //value-carried variable: the entity still holds IsDeleted = false and must not be mutated
            softDeleteUpdateExpression.Items.Add(new SqlBinaryExpression()
            {
                Left = GetSqlIdentifierExpression(isDeletedColumn.Name),
                Operator = SqlBinaryOperator.EqualTo,
                Right = GetSqlVariableExpressionWithValueAndDynamicName(true)
            });
            softDeleteUpdateExpression.Where = BuildWhereExpression(deleteEntity, keyColumns);
            ApplyEntityFilters(softDeleteUpdateExpression, typeof(T), true);
            var softDeleteResult = new DbQueryResult
            {
                ExecuteSqlExpression = softDeleteUpdateExpression,
                DynamicParameters = new DynamicParameters(deleteEntity)
            };
            MergeVisitorParameters(softDeleteResult.DynamicParameters);
            return softDeleteResult;
        }

        sqlDeleteExpression.Where = BuildWhereExpression(deleteEntity, keyColumns);
        ApplyEntityFilters(sqlDeleteExpression, typeof(T), true);
        var cacheResult = new DbQueryResult
        {
            ExecuteSqlExpression = sqlDeleteExpression,
            DynamicParameters = new DynamicParameters(deleteEntity)
        };
        MergeVisitorParameters(cacheResult.DynamicParameters);
        return cacheResult;
    }
}