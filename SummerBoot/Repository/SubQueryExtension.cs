using System;
using System.Linq.Expressions;

namespace SummerBoot.Repository
{
    /// <summary>
    /// 子查询算子：只能写在 Where/Having 的表达式树内部，由表达式翻译器生成
    /// EXISTS / NOT EXISTS / IN(子查询)。
    /// 在表达式树之外直接调用会抛 NotSupportedException。
    /// 用法示例：
    ///   .Where(x => orderDetailRepository.Where(d =&gt; d.OrderHeaderId == x.Id).Any())
    ///   .Where(x => orderDetailRepository.Where(d =&gt; d.OrderHeaderId == x.Id).Any(d =&gt; d.Quantity &gt; 1))
    ///   .Where(x => orderDetailRepository.Where(d =&gt; d.OrderHeaderId == x.Id).All(d =&gt; d.Quantity &gt; 0))
    ///   .Where(x => orderDetailRepository.Select(d =&gt; d.OrderHeaderId).Contains(x.Id))
    /// </summary>
    public static class SubQueryExtension
    {
        /// <summary>
        /// EXISTS (SELECT ... WHERE ...)：子查询存在任意行
        /// </summary>
        public static bool Any<T>(this IExecuteProvider<T> source)
        {
            throw new NotSupportedException("Only for expression translation.");
        }

        /// <summary>
        /// EXISTS (SELECT ... WHERE ... AND predicate)：子查询存在满足条件的行
        /// </summary>
        public static bool Any<T>(this IExecuteProvider<T> source, Expression<Func<T, bool>> predicate)
        {
            throw new NotSupportedException("Only for expression translation.");
        }

        /// <summary>
        /// NOT EXISTS (SELECT ... WHERE ... AND NOT predicate)：子查询所有行都满足条件
        /// </summary>
        public static bool All<T>(this IExecuteProvider<T> source, Expression<Func<T, bool>> predicate)
        {
            throw new NotSupportedException("Only for expression translation.");
        }

        /// <summary>
        /// item IN (SELECT ...)：值存在于子查询的单列投影中
        /// </summary>
        public static bool Contains<T>(this ISelectStage<T> source, T item)
        {
            throw new NotSupportedException("Only for expression translation.");
        }
    }
}
