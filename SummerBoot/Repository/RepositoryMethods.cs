using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

namespace SummerBoot.Repository;

internal static class RepositoryMethods
{
    public static IWhereStage<T> Where<T>(IWhereProvider<T> source, Expression<Func<T, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IHavingStage<T, TKey> Having<T, TKey>(IHavingProvider<T, TKey> source, Expression<Func<IGroupContext<TKey, T>, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }
    public static ISetValueStage<T> SetValue<T>(ISetValueProvider<T> source, Expression<Func<T, object>> predicate, object value)
    {
        throw new NotSupportedException("Only for expression translation.");
    }
    public static IDistinctStage<T> Distinct<T>(IDistinctProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }
    public static int ToUpdate<T>(ISetValueStage<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IOrderByStage<T> OrderBy<T, TKey>(IOrderByProvider<T> source, Expression<Func<T, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IOrderByStage<T> OrderByDescending<T, TKey>(IOrderByProvider<T> source, Expression<Func<T, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IThenByStage<T> ThenBy<T, TKey>(IThenByProvider<T> source, Expression<Func<T, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static IThenByStage<T> ThenByDescending<T, TKey>(IThenByProvider<T> source, Expression<Func<T, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }


    public static IGroupByStage<T, TKey> GroupBy<T, TKey>(IGroupByProvider<T> source, Expression<Func<T, TKey>> keySelector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ISelectStage<TResult> Select<T, TResult>(ISelectProvider<T> source, Expression<Func<T, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ISelectStage<TResult> Select<T, TKey, TResult>(IGroupBySelectProvider<T, TKey> source, Expression<Func<IGroupContext<TKey, T>, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static List<T> ToList<T>(IExecuteProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ITakeStage<T> Take<T>(ITakeProvider<T> source, int count)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static ISkipStage<T> Skip<T>(ISkipProvider<T> source, int count)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static int Count<T>(IExecuteProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static int Count<T>(IExecuteProvider<T> source, Expression<Func<T, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }


    public static T First<T>(IExecuteProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static T First<T>(IExecuteProvider<T> source, Expression<Func<T, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static int Delete<T>(IBaseRepository<T> source, Expression<Func<T, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static T FirstOrDefault<T>(IExecuteProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static T FirstOrDefault<T>(IExecuteProvider<T> source, Expression<Func<T, bool>> predicate)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    /// <summary>
    /// 生成经过分页的结果
    /// </summary>
    /// <returns></returns>
    public static Page<T> ToPage<T>(IExecuteProvider<T> source, IPageable pageable)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    /// <summary>
    /// 生成经过分页的结果
    /// </summary>
    /// <returns></returns>
    public static Page<T> ToPage<T>(IExecuteProvider<T> source)
    {
        throw new NotSupportedException("Only for expression translation.");
    }

    public static TResult Max<T, TResult>(IExecuteProvider<T> source, Expression<Func<T, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }


    public static TResult Min<T, TResult>(IExecuteProvider<T> source, Expression<Func<T, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }


    public static TResult Sum<T, TResult>(IExecuteProvider<T> source, Expression<Func<T, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }


    public static TResult Average<T, TResult>(IExecuteProvider<T> source, Expression<Func<T, TResult>> selector)
    {
        throw new NotSupportedException("Only for expression translation.");
    }
}

internal static class RepositoryMethodsCache
{
    public static readonly MethodInfo SetValue =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.SetValue) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);

    public static readonly MethodInfo Distinct =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Distinct) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);
    
    public static readonly MethodInfo ToUpdate =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ToUpdate) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);


    public static readonly MethodInfo Where =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Where) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);

    public static readonly MethodInfo OrderBy =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.OrderBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo OrderByDescending =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.OrderByDescending) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo ThenBy =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ThenBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo ThenByDescending =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ThenByDescending) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo GroupBy =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.GroupBy) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo Select =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Select) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo GroupBySelect =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Select) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 3);

    public static readonly MethodInfo Having =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Having) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);
    
    public static readonly MethodInfo ToList =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ToList) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);

    public static readonly MethodInfo Take =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Take) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);

    public static readonly MethodInfo Skip =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Skip) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1);

    public static readonly MethodInfo Count =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Count) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 1);

    public static readonly MethodInfo First =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.First) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 1);


    public static readonly MethodInfo DeleteWithPredicate =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Delete) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 2);

    public static readonly MethodInfo FirstOrDefault =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.FirstOrDefault) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 1);

    public static readonly MethodInfo FirstOrDefaultWithPredicate =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.FirstOrDefault) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 2);

    public static readonly MethodInfo ToPage =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ToPage) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 2);


    public static readonly MethodInfo ToPageNoPageParameter =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.ToPage) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && m.GetParameters().Length == 1);


    public static readonly MethodInfo Max =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Max) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo Min =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Min) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo Sum =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Sum) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);

    public static readonly MethodInfo Average =
        typeof(RepositoryMethods)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == nameof(RepositoryMethods.Average) && m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 2);
    
}