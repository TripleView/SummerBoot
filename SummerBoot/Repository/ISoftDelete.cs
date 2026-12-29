using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace SummerBoot.Repository
{
    /// <summary>
    /// 软删除标记：实现该接口的实体删除时只把 IsDeleted 置为 true（UPDATE 而非 DELETE），
    /// 并且所有查询自动附加 IsDeleted = false 过滤条件
    /// </summary>
    public interface ISoftDelete
    {
        bool IsDeleted { get; set; }
    }

    /// <summary>
    /// 乐观并发异常：更新时数据行的版本与实体携带的版本不一致（数据已被他人修改）
    /// </summary>
    public class ConcurrencyException : Exception
    {
        public ConcurrencyException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 乐观锁版本属性查找缓存：按实体类型缓存 [ConcurrencyCheck] 标注的属性，
    /// 仓储与表达式翻译器共用（非泛型静态类，缓存跨实体类型共享）
    /// </summary>
    internal static class ConcurrencyCheckCache
    {
        private static readonly ConcurrentDictionary<Type, PropertyInfo> cache =
            new ConcurrentDictionary<Type, PropertyInfo>();

        /// <summary>
        /// 查找实体类型上标注 [ConcurrencyCheck] 的属性，没有则返回 null；结果按类型缓存
        /// </summary>
        public static PropertyInfo GetVersionProperty(Type entityType)
        {
            return cache.GetOrAdd(entityType, type =>
            {
                foreach (var property in type.GetProperties())
                {
                    if (property.GetCustomAttribute<System.ComponentModel.DataAnnotations.ConcurrencyCheckAttribute>() != null)
                    {
                        return property;
                    }
                }

                return null;
            });
        }
    }
}
