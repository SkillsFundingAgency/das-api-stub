using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SFA.DAS.WireMockService.Mappings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SFA.DAS.WireMockServiceApi
{
    // Each instance loads the mappings from table storage itself, so every instance serves the same set
    // however many instances the app runs on and whichever instance the stub UI's admin calls land on
    public class MappingSyncService : BackgroundService
    {
        private readonly IWireMockService _wireMockService;
        private readonly IMappingTableReader _tableReader;
        private readonly MappingSyncOptions _options;
        private readonly ILogger<MappingSyncService> _logger;

        // ETag of the table row each Guid was last built from, so unchanged mappings are not rebuilt
        private readonly Dictionary<Guid, string> _synced = new Dictionary<Guid, string>();

        public MappingSyncService(IWireMockService wireMockService, IMappingTableReader tableReader, IOptions<MappingSyncOptions> options, ILogger<MappingSyncService> logger)
        {
            _wireMockService = wireMockService;
            _tableReader = tableReader;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var interval = TimeSpan.FromSeconds(Math.Max(5, _options.SyncIntervalSeconds));
            _logger.LogInformation("Mapping sync started, table {table}, every {interval}", _options.StorageTableName, interval);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await SyncOnce(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception e)
                {
                    _logger.LogError(e, "Mapping sync failed, retrying in {interval}", interval);
                }

                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        public async Task SyncOnce(CancellationToken cancellationToken)
        {
            var server = _wireMockService.Server;
            if (server == null) return;

            var rows = await _tableReader.GetAll(cancellationToken);
            var wanted = rows
                .GroupBy(WireMockMappingBuilder.MappingGuid)
                .ToDictionary(g => g.Key, g => g.Last());

            // Checked every time, as a reset through the admin API can clear mappings this service added
            var present = server.Mappings.Select(m => m.Guid).ToHashSet();

            var added = 0;
            foreach (var (guid, row) in wanted)
            {
                if (present.Contains(guid) && _synced.TryGetValue(guid, out var etag) && etag == row.ETag) continue;

                WireMockMappingBuilder.AddOrReplaceMapping(server, row);
                _synced[guid] = row.ETag;
                added++;
            }

            // Only removes mappings this service added, so mappings posted straight to the admin API are left alone
            var removed = 0;
            foreach (var guid in _synced.Keys.Where(g => !wanted.ContainsKey(g)).ToList())
            {
                server.DeleteMapping(guid);
                _synced.Remove(guid);
                removed++;
            }

            if (added > 0 || removed > 0)
            {
                _logger.LogInformation("Mapping sync applied {added} added or changed and {removed} removed, {total} in table", added, removed, wanted.Count);
            }
        }
    }
}
