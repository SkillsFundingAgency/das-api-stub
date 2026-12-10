using Microsoft.ApplicationInsights.DependencyCollector;
using Microsoft.ApplicationInsights.Extensibility;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SFA.DAS.WireMockService.Mappings;
using WireMock.Settings;

namespace SFA.DAS.WireMockServiceApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            CreateHostBuilder(args).Build().Run();
        }

        private static IHostBuilder CreateHostBuilder(string[] args)
            => Host.CreateDefaultBuilder(args)
                .ConfigureServices((host, services) => ConfigureServices(services, host.Configuration));

        private static void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
            services.AddLogging(logging => logging.AddConsole().AddDebug());

            services.AddSingleton<IWireMockService, WireMockService>();
            services.Configure<WireMockServerSettings>(configuration.GetSection("WireMockServerSettings"));

            services.AddHostedService<App>();
            AddMappingSync(services, configuration);
            services.AddApplicationInsightsTelemetryWorkerService();

            var dependencyModule = new DependencyTrackingTelemetryModule();
            dependencyModule.Initialize(TelemetryConfiguration.Active);
        }

        private static void AddMappingSync(IServiceCollection services, IConfiguration configuration)
        {
            var section = configuration.GetSection(MappingSyncOptions.ConfigSection);
            services.Configure<MappingSyncOptions>(section);

            var options = section.Get<MappingSyncOptions>() ?? new MappingSyncOptions();
            if (!options.Enabled) return;

            services.AddSingleton<IMappingTableReader>(_ => new MappingTableReader(options.StorageAccountConnectionString, options.StorageTableName));
            services.AddHostedService<MappingSyncService>();
        }
    }
}