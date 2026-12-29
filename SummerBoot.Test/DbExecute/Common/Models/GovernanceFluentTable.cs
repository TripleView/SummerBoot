using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SummerBoot.Test.DbExecute.Common.Models
{
    /// <summary>
    /// fluent 注册测试实体：不实现 ISoftDelete、不带 [ConcurrencyCheck]，
    /// 软删除/乐观锁语义完全由 databaseUnit.EnableSoftDelete / EnableConcurrencyCheck 注册。
    /// 软删除标记属性故意用非 IsDeleted 的名字（DeletedFlag），验证属性选择器的通用性
    /// </summary>
    [Description("GovernanceFluentTable")]
    public class GovernanceFluentTable
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Key]
        public int Id { get; set; }

        [StringLength(100)]
        public string Name { get; set; }

        public bool DeletedFlag { get; set; }

        public int Version { get; set; }
    }
}
