using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SummerBoot.Core;
using SummerBoot.Feign.Nacos.Dto;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SummerBoot.Feign.Nacos
{
    /// <summary>
    /// nocas后台服务
    /// </summary>
    public class NacosBackgroundService: BackgroundService
    {
        private readonly IServiceProvider serviceProvider;
        private readonly ILogger<NacosBackgroundService> logger;
        private readonly IConfiguration configuration;
        private readonly NacosOption nacosOption;
        private string ip;
        private Timer timer;
        public NacosBackgroundService(IServiceProvider serviceProvider, ILogger<NacosBackgroundService> logger, IConfiguration configuration, IOptions<NacosOption> nacosOptions)
        {
            this.serviceProvider = serviceProvider.CreateScope().ServiceProvider;
            this.logger = logger;
            this.configuration = configuration;
            this.nacosOption = nacosOptions.Value.GetConfigurationValueOrDefault();
        }

        /// <summary>
        /// 发送心跳
        /// </summary>
        /// <returns></returns>
        private async void SendHeartBeats(object state)
        {
            var cancellationToken = (CancellationToken)state;
            //async void ????????????,?????????;
            //????????,???????????,?????????????
            const int defaultBeatInterval = 30000;
            var nextBeatInterval = defaultBeatInterval;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                var nacosService = serviceProvider.GetService<INacosService>();

                var serviceName = NacosUtil.GetServiceName(nacosOption.GroupName, nacosOption.ServiceName);

                var beatBody = new SendInstanceHeartBeatInstanceInfoDto()
                {
                    Ip = ip,
                    Port = nacosOption.Port!.Value,
                    ServiceName = serviceName,
                    Cluster = "DEFAULT",
                    Scheduled = false,
                    Weight = nacosOption.Weight,
                    MetaData = new Dictionary<string, string>()
                    {
                        {"protocol", nacosOption.Protocol}
                    }
                };

                var result = await nacosService.SendInstanceHeartBeat(new SendInstanceHeartBeatDto()
                {
                    ServiceName = serviceName,
                    Ephemeral = false,
                    NamespaceId = nacosOption.NamespaceId,
                    GroupName = nacosOption.GroupName,
                    ClusterName = "DEFAULT",
                    Ip = ip,
                    Port = nacosOption.Port!.Value,
                    Beat = beatBody
                });

                logger.LogInformation($"{DateTime.Now},nacos Send Instance HeartBeat,result,{result.ClientBeatInterval}");
                nextBeatInterval = result.ClientBeatInterval;
            }
            catch (Exception e)
            {
                //????????????,????????
                Console.WriteLine(e);
            }
            finally
            {
                try
                {
                    timer?.Change(nextBeatInterval, -1);
                }
                catch (Exception)
                {
                    //???????????,??
                }
            }
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
        }

        public override async Task StartAsync(CancellationToken cancellationToken)
        {
            var nacosService = serviceProvider.GetService<INacosService>();

            var serviceName = NacosUtil.GetServiceName(nacosOption.GroupName, nacosOption.ServiceName);

            ip = SbUtil.GetCurrentIp();
            var result = "";
            try
            {
                result = await nacosService.RegisterInstance(new NacosRegisterInstanceDto()
                {
                    Ip = ip,
                    Port = nacosOption.Port!.Value,
                    ServiceName = serviceName,
                    NamespaceId = nacosOption.NamespaceId,
                    GroupName = nacosOption.GroupName,
                    ClusterName = "DEFAULT",
                    Enabled = true,
                    Weight = nacosOption.Weight,
                    Ephemeral = true,
                    Healthy = true,
                    MetaData = new Dictionary<string, string>()
                    {
                        {"protocol",nacosOption.Protocol}
                    }
                });
            }
            catch (Exception e)
            {
                throw new Exception("Failed to register nacos instance, reason:" + e.Message);
            }
            
            timer = new Timer(SendHeartBeats, cancellationToken, 1000, -1);

            if (result == "ok")
            {
                logger.LogInformation("register instance to nacos server");
            }

            await base.StartAsync(cancellationToken);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            timer?.Dispose();

            var nacosService = serviceProvider.GetService<INacosService>();

            var serviceName = NacosUtil.GetServiceName(nacosOption.GroupName, nacosOption.ServiceName);

            ip = SbUtil.GetCurrentIp();


            var result = await nacosService.UnRegisterInstance(new NacosRegisterInstanceDto()
            {
                Ip = ip,
                Port = nacosOption.Port!.Value,
                ServiceName = serviceName,
                NamespaceId = nacosOption.NamespaceId,
                GroupName = nacosOption.GroupName,
                ClusterName = "DEFAULT",
                Enabled = true,
                Ephemeral = true,
                Healthy = true,
            });

            if (result == "ok")
            {
                logger.LogInformation("UnRegister Instance To Nacos Server");
            }

            await base.StopAsync(cancellationToken);
        }
    }
}