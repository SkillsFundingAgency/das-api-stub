using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SFA.DAS.WireMockService.Mappings;
using WireMock.Settings;

namespace SFA.DAS.WireMockServiceApi
{
    public class WireMockServerStartup
    {
        public WireMockServerStartup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        public void ConfigureServices(IServiceCollection services)
        {
            services.AddLogging(logging => logging.AddConsole().AddDebug());

            services.AddSingleton<IWireMockService, WireMockService>();
            services.Configure<WireMockServerSettings>(Configuration.GetSection("WireMockServerSettings"));

            services.AddHostedService<App>();
            AddMappingSync(services, Configuration);
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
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