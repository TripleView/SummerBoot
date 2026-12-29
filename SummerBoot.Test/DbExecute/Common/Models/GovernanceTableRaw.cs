using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SummerBoot.Test.DbExecute.Common.Models
{
    /// <summary>
    /// 与 GovernanceTable 映射同一张物理表，但不实现 ISoftDelete、不带 ConcurrencyCheck，
    /// 用于"裸视角"验证软删除只是打标、全局过滤器只作用于注册类型
    /// </summary>
    [Table("GovernanceTable")]
    [Description("GovernanceTable")]
    public class GovernanceTableRaw
    {
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        [Key]
        public int Id { get; set; }

        [StringLength(100)]
        public string Name { get; set; }

        public int TenantId { get; set; }

        public bool IsDeleted { get; set; }

        public int Version { get; set; }
    }
}
