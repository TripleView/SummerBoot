using System.Collections.Generic;
using System.Threading.Tasks;
using SummerBoot.Core;
using SummerBoot.Repository;
using SummerBoot.Repository.Attributes;
using SummerBoot.Test.Model;
using SummerBoot.Test.Oracle.Models;

namespace SummerBoot.Test.Oracle.Repository
{
    [OracleAutoRepository]
    public interface IGuidModelRepository : IBaseRepository<GuidModel>
    {
        
    }

  
    public interface IGuidModelForListParameterRepository : IBaseRepository<GuidModel>
    {
        Task<List<GuidModel>> GetListByNames(List<string> names);
        Task<TestReturnStruct> TestStructAsParameter(TestReturnStruct p);
    }

    [OracleManualRepository(typeof(IGuidModelForListParameterRepository))]
    public class GuidModelForListParameterRepository : CustomBaseRepository<GuidModel>,
        IGuidModelForListParameterRepository
    {
        public GuidModelForListParameterRepository(IUnitOfWork1 uow) :base(uow)
        {
            
        }

        public async Task<List<GuidModel>> GetListByNames(List<string> names)
        {
            try
            {
                this.OpenDb();
                var r = await this.QueryListAsync<GuidModel>("select * from GuidModel where Name in :names",
                    new { names = names });
                return r;
            }
            finally
            {
                this.CloseDb();
            }
        }
        public async Task<TestReturnStruct> TestStructAsParameter(TestReturnStruct p)
        {
            try
            {
                this.OpenDb();
                var r = await this.QueryFirstOrDefaultAsync<TestReturnStruct>("select * from GuidModel where Name = :name",
                    p);
                return r;
            }
            finally
            {
                this.CloseDb();
            }
        }
    }

    [OracleAutoRepository]
    public interface ITestStructAsParametersOrReturnValuesRepository : IBaseRepository<GuidModel>
    {
        [Select("select name,id as Guid from GuidModel order by id")]
        Task<List<TestReturnStruct>> TestReturnStruct();

        [Select("select name,id as Guid from GuidModel order by id")]
        Task<List<TestReturnClass>> TestReturnClass();

     
    }
}