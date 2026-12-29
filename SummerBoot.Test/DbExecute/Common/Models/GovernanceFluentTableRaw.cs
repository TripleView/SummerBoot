using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SummerBoot.Test.DbExecute.Common.Models
{
    /// <summary>
    /// 与 GovernanceFluentTable 映射同一张物理表，但不注册任何治理语义，用于裸视角验证
    /// </summary>
    [Table("GovernanceFluentTable")]
    [Description("GovernanceFluentTable")]
    public class GovernanceFluentTableRaw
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
