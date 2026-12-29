using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SummerBoot.Repository;

namespace SummerBoot.Test.DbExecute.Common.Models
{
    /// <summary>
    /// 数据治理测试实体：软删除 + 乐观锁
    /// </summary>
    [Description("GovernanceTable")]
    public class GovernanceTable : ISoftDelete
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Key]
        public int Id { get; set; }

        [StringLength(100)]
        public string Name { get; set; }

        public int TenantId { get; set; }

        public bool IsDeleted { get; set; }

        [ConcurrencyCheck]
        public int Version { get; set; }
    }
}
