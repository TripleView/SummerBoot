using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SummerBoot.Repository.MultiQuery;

public interface IExecuteProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    int Count(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, bool>> predicate);

    Task<int> CountAsync(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, bool>> predicate);

    TResult Max<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);

    TResult Min<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);
    TResult Average<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);

    TResult Sum<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);

    Task<TResult> MaxAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);

    Task<TResult> MinAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);
    Task<TResult> AverageAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);

    Task<TResult> SumAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);
}

public interface ISelectProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    ISelectStage<TResult> Select<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TResult>> selector);
}

public interface IWhereProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    IWhereStage<T1, T2, T3, T4, T5, T6, T7> Where(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, bool>> predicate);
    IWhereStage<T1, T2, T3, T4, T5, T6, T7> WhereIf(bool condition, Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, bool>> predicate);
}

public interface IDistinctProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    IExecuteProvider<T1, T2, T3, T4, T5, T6, T7> Distinct();
}

public interface IWhereStage<T1, T2, T3, T4, T5, T6, T7> : IWhereProvider<T1, T2, T3, T4, T5, T6, T7>, IOrderByProvider<T1, T2, T3, T4, T5, T6, T7>, ISelectProvider<T1, T2, T3, T4, T5, T6, T7>, IGroupByProvider<T1, T2, T3, T4, T5, T6, T7>, IExecuteProvider<T1, T2, T3, T4, T5, T6, T7>, IDistinctProvider<T1, T2, T3, T4, T5, T6, T7>
{

}

public interface IOrderByProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    IOrderByStage<T1, T2, T3, T4, T5, T6, T7> OrderBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TKey>> keySelector);
    IOrderByStage<T1, T2, T3, T4, T5, T6, T7> OrderByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TKey>> keySelector);
}

public interface IOrderByStage<T1, T2, T3, T4, T5, T6, T7> : IThenByProvider<T1, T2, T3, T4, T5, T6, T7>, ISelectProvider<T1, T2, T3, T4, T5, T6, T7>, IExecuteProvider<T1, T2, T3, T4, T5, T6, T7>
{

}

public interface IThenByProvider<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository
{
    IThenByStage<T1, T2, T3, T4, T5, T6, T7> ThenBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TKey>> keySelector);

    IThenByStage<T1, T2, T3, T4, T5, T6, T7> ThenByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TKey>> keySelector);
}

public interface IThenByStage<T1, T2, T3, T4, T5, T6, T7> : ISelectProvider<T1, T2, T3, T4, T5, T6, T7>, IThenByProvider<T1, T2, T3, T4, T5, T6, T7>, IExecuteProvider<T1, T2, T3, T4, T5, T6, T7>
{

}

public interface IHavingProvider<T1, T2, T3, T4, T5, T6, T7, TKey>
{
    IHavingStage<T1, T2, T3, T4, T5, T6, T7, TKey> Having(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4, T5, T6, T7>>, bool>> predicate);
}

public interface IHavingStage<T1, T2, T3, T4, T5, T6, T7, TKey> : IGroupBySelectProvider<T1, T2, T3, T4, T5, T6, T7, TKey>
{

}

public interface IGroupByProvider<T1, T2, T3, T4, T5, T6, T7>
{
    IGroupByStage<T1, T2, T3, T4, T5, T6, T7, TKey> GroupBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4, T5, T6, T7>, TKey>> keySelector);
}

public interface IGroupByStage<T1, T2, T3, T4, T5, T6, T7, TKey> : IGroupBySelectProvider<T1, T2, T3, T4, T5, T6, T7, TKey>, IHavingProvider<T1, T2, T3, T4, T5, T6, T7, TKey>
{

}

public interface IGroupBySelectProvider<T1, T2, T3, T4, T5, T6, T7, TKey> : IBaseLambdaRepository
{
    ISelectStage<TResult> Select<TResult>(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4, T5, T6, T7>>, TResult>> selector);
}

public interface IJoinRepository<T1, T2, T3, T4, T5, T6, T7> : IBaseLambdaRepository, ISelectProvider<T1, T2, T3, T4, T5, T6, T7>, IExecuteProvider<T1, T2, T3, T4, T5, T6, T7>, IOrderByStage<T1, T2, T3, T4, T5, T6, T7>, IThenByStage<T1, T2, T3, T4, T5, T6, T7>, IWhereStage<T1, T2, T3, T4, T5, T6, T7>, IGroupByProvider<T1, T2, T3, T4, T5, T6, T7>
{
}
