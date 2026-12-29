using System.Linq.Expressions;
using System.Linq;
using System.Reflection;
using System;
using System.Collections.Generic;

namespace SummerBoot.Repository.MultiQuery;

public static class JoinRepository4Methods
{
    public static IJoinRepository<T1, T2, T3, T4> LeftJoin<T1, T2, T3, T4>(
        IJoinRepository<T1, T2, T3> source,
        IBaseRepository<T4> second,
        Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IJoinRepository<T1, T2, T3, T4> RightJoin<T1, T2, T3, T4>(
        IJoinRepository<T1, T2, T3> source,
        IBaseRepository<T4> second,
        Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IJoinRepository<T1, T2, T3, T4> InnerJoin<T1, T2, T3, T4>(
        IJoinRepository<T1, T2, T3> source,
        IBaseRepository<T4> second,
        Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> on)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IExecuteProvider<T1, T2, T3, T4> Distinct<T1, T2, T3, T4>(IDistinctProvider<T1, T2, T3, T4> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IOrderByStage<T1, T2, T3, T4> OrderBy<T1, T2, T3, T4, TKey>(IOrderByProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IOrderByStage<T1, T2, T3, T4> OrderByDescending<T1, T2, T3, T4, TKey>(IOrderByProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IThenByStage<T1, T2, T3, T4> ThenBy<T1, T2, T3, T4, TKey>(IThenByProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IThenByStage<T1, T2, T3, T4> ThenByDescending<T1, T2, T3, T4, TKey>(IThenByProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IGroupByStage<T1, T2, T3, T4, TKey> GroupBy<T1, T2, T3, T4, TKey>(IGroupByProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ISelectStage<TResult> Select<T1, T2, T3, T4, TResult>(ISelectProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IWhereStage<T1, T2, T3, T4> Where<T1, T2, T3, T4>(IWhereProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static TResult Max<T1, T2, T3, T4, TResult>(IExecuteProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static TResult Min<T1, T2, T3, T4, TResult>(IExecuteProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static TResult Sum<T1, T2, T3, T4, TResult>(IExecuteProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static TResult Average<T1, T2, T3, T4, TResult>(IExecuteProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static int Count<T1, T2, T3, T4>(IExecuteProvider<T1, T2, T3, T4> source, Expression<Func<JoinCondition<T1, T2, T3, T4>, bool>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ISelectStage<TResult> Select<T1, T2, T3, T4, TKey, TResult>(IGroupBySelectProvider<T1, T2, T3, T4, TKey> source, Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4>>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IHavingStage<T1, T2, T3, T4, TKey> Having<T1, T2, T3, T4, TKey>(IHavingProvider<T1, T2, T3, T4, TKey> source, Expression<Func<IGrouping<TKey, JoinCondition<T1, T2, T3, T4>>, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }
}

internal static class JoinRepository4MethodsCache
{
    public static readonly MethodInfo LeftJoin =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.LeftJoin) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo RightJoin =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.RightJoin) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo InnerJoin =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.InnerJoin) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo Distinct =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Distinct) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo OrderBy =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.OrderBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo ThenBy =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.ThenBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo OrderByDescending =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.OrderByDescending) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo ThenByDescending =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.ThenByDescending) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Select =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Select) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Where =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Where) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo Count =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Count) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 4);

    public static readonly MethodInfo GroupBy =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.GroupBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo GroupBySelect =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Select) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 6);

    public static readonly MethodInfo Max =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Max) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Min =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Min) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Sum =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Sum) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Average =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Average) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);

    public static readonly MethodInfo Having =
        typeof(JoinRepository4Methods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(JoinRepository4Methods.Having) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 5);
}
