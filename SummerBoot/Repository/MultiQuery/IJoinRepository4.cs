using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace SummerBoot.Repository.MultiQuery;

public interface IExecuteProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    int Count(Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> predicate);

    Task<int> CountAsync(Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> predicate);

    TResult Max<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);

    TResult Min<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);
    TResult Average<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);

    TResult Sum<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);

    Task<TResult> MaxAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);

    Task<TResult> MinAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);
    Task<TResult> AverageAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);

    Task<TResult> SumAsync<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);
}

public interface ISelectProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    ISelectStage<TResult> Select<TResult>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector);
}

public interface IWhereProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    IWhereStage<T1, T2, T3, T4> Where(Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> predicate);
    IWhereStage<T1, T2, T3, T4> WhereIf(bool condition, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> predicate);
}

public interface IDistinctProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    IExecuteProvider<T1, T2, T3, T4> Distinct();
}

public interface IWhereStage<T1, T2, T3, T4> : IWhereProvider<T1, T2, T3, T4>, IOrderByProvider<T1, T2, T3, T4>, ISelectProvider<T1, T2, T3, T4>, IGroupByProvider<T1, T2, T3, T4>, IExecuteProvider<T1, T2, T3, T4>, IDistinctProvider<T1, T2, T3, T4>
{

}

public interface IOrderByProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    IOrderByStage<T1, T2, T3, T4> OrderBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector);
    IOrderByStage<T1, T2, T3, T4> OrderByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector);
}

public interface IOrderByStage<T1, T2, T3, T4> : IThenByProvider<T1, T2, T3, T4>, ISelectProvider<T1, T2, T3, T4>, IExecuteProvider<T1, T2, T3, T4>
{

}

public interface IThenByProvider<T1, T2, T3, T4> : IBaseLambdaRepository
{
    IThenByStage<T1, T2, T3, T4> ThenBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector);

    IThenByStage<T1, T2, T3, T4> ThenByDescending<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector);
}

public interface IThenByStage<T1, T2, T3, T4> : ISelectProvider<T1, T2, T3, T4>, IThenByProvider<T1, T2, T3, T4>, IExecuteProvider<T1, T2, T3, T4>
{

}

public interface IHavingProvider<T1, T2, T3, T4, TKey>
{
    IHavingStage<T1, T2, T3, T4, TKey> Having(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4>>, bool>> predicate);
}

public interface IHavingStage<T1, T2, T3, T4, TKey> : IGroupBySelectProvider<T1, T2, T3, T4, TKey>
{

}

public interface IGroupByProvider<T1, T2, T3, T4>
{
    IGroupByStage<T1, T2, T3, T4, TKey> GroupBy<TKey>(Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector);
}

public interface IGroupByStage<T1, T2, T3, T4, TKey> : IGroupBySelectProvider<T1, T2, T3, T4, TKey>, IHavingProvider<T1, T2, T3, T4, TKey>
{

}

public interface IGroupBySelectProvider<T1, T2, T3, T4, TKey> : IBaseLambdaRepository
{
    ISelectStage<TResult> Select<TResult>(Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4>>, TResult>> selector);
}

public interface IJoinRepository<T1, T2, T3, T4> : IBaseLambdaRepository, ISelectProvider<T1, T2, T3, T4>, IExecuteProvider<T1, T2, T3, T4>, IOrderByStage<T1, T2, T3, T4>, IThenByStage<T1, T2, T3, T4>, IWhereStage<T1, T2, T3, T4>, IGroupByProvider<T1, T2, T3, T4>
{
    IJoinRepository<T1, T2, T3, T4, T5> LeftJoin<T5>(ILambdaRepository<T5> table, Expression<Func<JoinCondition<T1, T2, T3, T4, T5>, bool>> on);

    IJoinRepository<T1, T2, T3, T4, T5> RightJoin<T5>(ILambdaRepository<T5> table, Expression<Func<JoinCondition<T1, T2, T3, T4, T5>, bool>> on);

    IJoinRepository<T1, T2, T3, T4, T5> InnerJoin<T5>(ILambdaRepository<T5> table, Expression<Func<JoinCondition<T1, T2, T3, T4, T5>, bool>> on);}
