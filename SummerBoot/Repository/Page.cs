using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SummerBoot.Repository
{
    public class Page<T> : IPage<T>
    {
        /// <summary>
        /// 总页数
        /// </summary>
        public int TotalPages { set; get; }
        /// <summary>
        /// 总记录数
        /// </summary>
        public int TotalCount { set; get; }
        /// <summary>
        /// 当前页
        /// </summary>
        public int PageNumber { set; get; }
        /// <summary>
        /// 每页大小
        /// </summary>
        public int PageSize { set; get; }
        /// <summary>
        /// 返回结果集
        /// </summary>
        public List<T> Data { set; get; }
    }
}
