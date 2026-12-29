using System.Collections.Generic;
using System.Linq.Expressions;
using System.Linq;
using System.Reflection;
using System;
using System.Threading.Tasks;

namespace SummerBoot.Repository.MultiQuery;

public class JoinRepository<T1, T2, T3> : IJoinRepository<T1, T2, T3>
{
    public ISelectStage<TResult> Select<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var methodInfo = JoinRepository3MethodsCache.Select.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TResult));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(selector)
        );
        return new LambdaRepository<TResult>(callExpr, Provider);
    }

    public Expression Expression { get; }
    public Type ElementType { get; }
    public IRepositoryProvider Provider { get; }

    public JoinRepository(Expression expression, IRepositoryProvider provider)
    {
        Expression = expression;
        Provider = provider;
    }

    private MethodCallExpression GetCountMethodCallExpression(Expression<Func<JoinCondition<T1, T2, T3>, bool>> predicate)
    {
        var methodInfo = JoinRepository3MethodsCache.Count.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(predicate)
        );
        return callExpr;
    }

    public int Count(Expression<Func<JoinCondition<T1, T2, T3>, bool>> predicate)
    {
        var callExpr = GetCountMethodCallExpression(predicate);
        var result = Provider.QueryFirstOrDefault<int>(callExpr);
        return result;
    }

    public async Task<int> CountAsync(Expression<Func<JoinCondition<T1, T2, T3>, bool>> predicate)
    {
        var callExpr = GetCountMethodCallExpression(predicate);
        var result = await Provider.QueryFirstOrDefaultAsync<int>(callExpr);
        return result;
    }

    private MethodCallExpression GetMaxOrMinOrSumOrAverageMethodCallExpression<TResult>(
        Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector,
        MethodInfo methodInfo
    )
    {
        methodInfo = methodInfo.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TResult));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(selector)
        );
        return callExpr;
    }

    public TResult Max<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Max);
        var result = Provider.QueryFirstOrDefault<TResult>(callExpr);
        return result;
    }

    public TResult Min<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Min);
        var result = Provider.QueryFirstOrDefault<TResult>(callExpr);
        return result;
    }

    public TResult Average<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Average);
        var result = Provider.QueryFirstOrDefault<TResult>(callExpr);
        return result;
    }

    public TResult Sum<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Sum);
        var result = Provider.QueryFirstOrDefault<TResult>(callExpr);
        return result;
    }

    public async Task<TResult> MaxAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Max);
        var result = await Provider.QueryFirstOrDefaultAsync<TResult>(callExpr);
        return result;
    }

    public async Task<TResult> MinAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Min);
        var result = await Provider.QueryFirstOrDefaultAsync<TResult>(callExpr);
        return result;
    }

    public async Task<TResult> AverageAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Average);
        var result = await Provider.QueryFirstOrDefaultAsync<TResult>(callExpr);
        return result;
    }

    public async Task<TResult> SumAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3>, TResult>> selector)
    {
        var callExpr = GetMaxOrMinOrSumOrAverageMethodCallExpression(selector,
            JoinRepository3MethodsCache.Sum);
        var result = await Provider.QueryFirstOrDefaultAsync<TResult>(callExpr);
        return result;
    }

    protected JoinRepository<T1, T2, T3> InternalOrderBy<TKey>(
        Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector,
        MethodInfo methodInfo
    )
    {
        methodInfo = methodInfo.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TKey));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(keySelector)
        );

        var result = new JoinRepository<T1, T2, T3>(callExpr, Provider);
        return result;
    }

    public IThenByStage<T1, T2, T3> ThenBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector)
    {
        var result = InternalOrderBy(keySelector,
            JoinRepository3MethodsCache.ThenBy);
        return result;
    }

    public IThenByStage<T1, T2, T3> ThenByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector)
    {
        var result = InternalOrderBy(keySelector,
            JoinRepository3MethodsCache.ThenByDescending);
        return result;
    }

    public IExecuteProvider<T1, T2, T3> Distinct()
    {
        var methodInfo = JoinRepository3MethodsCache.Distinct.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression
        );
        return new JoinRepository<T1, T2, T3>(callExpr, Provider);
    }

    public IWhereStage<T1, T2, T3> Where(Expression<Func<JoinCondition<T1, T2, T3>, bool>> predicate)
    {
        var methodInfo = JoinRepository3MethodsCache.Where.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(predicate)
        );

        var result = new JoinRepository<T1, T2, T3>(callExpr, Provider);
        return result;
    }

    public IWhereStage<T1, T2, T3> WhereIf(bool condition, Expression<Func<JoinCondition<T1, T2, T3>, bool>> predicate)
    {
        if (condition)
        {
            return Where(predicate);
        }

        return this;
    }

    public IOrderByStage<T1, T2, T3> OrderBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector)
    {
        var result = InternalOrderBy(keySelector,
            JoinRepository3MethodsCache.OrderBy);
        return result;
    }

    public IOrderByStage<T1, T2, T3> OrderByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector)
    {
        var result = InternalOrderBy(keySelector,
            JoinRepository3MethodsCache.OrderByDescending);
        return result;
    }

    public IGroupByStage<T1, T2, T3, TKey> GroupBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3>, TKey>> keySelector)
    {
        var methodInfo = JoinRepository3MethodsCache.GroupBy.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TKey));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(keySelector)
        );
        return new GroupRepository<T1, T2, T3, TKey>(callExpr, Provider);
    }
    public IJoinRepository<T1, T2, T3, T4> LeftJoin<T4>(ILambdaRepository<T4> table, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        return InternalJoin(table, on, JoinRepository4MethodsCache.LeftJoin);
    }

    public IJoinRepository<T1, T2, T3, T4> RightJoin<T4>(ILambdaRepository<T4> table, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        return InternalJoin(table, on, JoinRepository4MethodsCache.RightJoin);
    }

    public IJoinRepository<T1, T2, T3, T4> InnerJoin<T4>(ILambdaRepository<T4> table, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        return InternalJoin(table, on, JoinRepository4MethodsCache.InnerJoin);
    }

    private IJoinRepository<T1, T2, T3, T4> InternalJoin<T4>(
        ILambdaRepository<T4> joinTable,
        Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on,
        MethodInfo methodInfo
    )
    {
        if (joinTable == null) throw new ArgumentNullException(nameof(joinTable));
        if (on == null) throw new ArgumentNullException(nameof(on));

        methodInfo = methodInfo.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(T4));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            joinTable.Expression,
            Expression.Quote(on));

        var result = new JoinRepository<T1, T2, T3, T4>(callExpr, Provider);
        return result;
    }
}

public class GroupRepository<T1, T2, T3, TKey> : IGroupByStage<T1, T2, T3, TKey>, IBaseLambdaRepository, IHavingStage<T1, T2, T3, TKey>
{
    public GroupRepository(Expression expression, IRepositoryProvider provider)
    {
        this.Expression = expression;
        this.Provider = provider;
    }
    public IRepositoryProvider Provider { get; protected set; }

    public Type ElementType => typeof(T1);

    public ISelectStage<TResult> Select<TResult>(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3>>, TResult>> selector)
    {
        var methodInfo = JoinRepository3MethodsCache.GroupBySelect.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TKey), typeof(TResult));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(selector)
        );

        return new LambdaRepository<TResult>(callExpr, Provider);
    }

    public Expression Expression { get; protected set; }

    public IHavingStage<T1, T2, T3, TKey> Having(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3>>, bool>> predicate)
    {
        var methodInfo = JoinRepository3MethodsCache.Having.MakeGenericMethod(typeof(T1), typeof(T2), typeof(T3), typeof(TKey));
        var callExpr = Expression.Call(
            null,
            methodInfo,
            Expression,
            Expression.Quote(predicate)
        );

        return new GroupRepository<T1, T2, T3, TKey>(callExpr, Provider);
    }
}
