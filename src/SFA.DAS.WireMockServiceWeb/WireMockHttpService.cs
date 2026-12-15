using Newtonsoft.Json.Linq;
using SFA.DAS.WireMockService.Mappings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WireMock.Server;

namespace SFA.DAS.WireMockServiceWeb
{
    public interface IWireMockHttpService
    {
        Task<string> GetMappings();
        Task Refresh();
        Task AddOrUpdateMapping(MappingData route);
        Task RemoveMapping(MappingData route);
    }

    public class WireMockHttpClient : HttpClient { }

    public class WireMockHttpService : IWireMockHttpService
    {
        private readonly WireMockHttpClient _client;
        private readonly IDataRepository _repository;
        private readonly WireMockServer _mockServer;

        // The mockServer is only used to build mapping models, and concurrent builds on it clash; anything building mappings on it must honour this lock
        private readonly SemaphoreSlim _mockServerLock = new SemaphoreSlim(1, 1);

        public WireMockHttpService(WireMockHttpClient client, IDataRepository repository)
        {
            _client = client;
            _repository = repository;
            try
            {
                _mockServer = WireMockServer.Start(Guid.NewGuid().ToString());
            }
            catch (Exception e)
            {
                Console.WriteLine("FAILED TO START WIREMOCK SERVICE");
                Console.WriteLine(e);
                throw;
            }
        }

        public async Task<string> GetMappings()
        {
            return await _client.GetStringAsync("/__admin/mappings");
        }

        // Upserts each mapping in place rather than resetting first, so mappings keep being served while it runs.
        // When the API runs on several instances each call can reach a different one; their own sync from table storage covers the rest
        public async Task Refresh()
        {
            await _mockServerLock.WaitAsync();
            try
            {
                var wanted = new HashSet<Guid>();

                foreach (var route in _repository.GetAll())
                {
                    var guid = WireMockMappingBuilder.MappingGuid(route);
                    wanted.Add(guid);
                    await PutMapping(route, guid);
                }

                await RemoveMappingsNotIn(wanted);
            }
            finally
            {
                _mockServerLock.Release();
            }
        }

        public async Task AddOrUpdateMapping(MappingData route)
        {
            await _mockServerLock.WaitAsync();
            try
            {
                await PutMapping(route, WireMockMappingBuilder.MappingGuid(route));
            }
            finally
            {
                _mockServerLock.Release();
            }
        }

        public async Task RemoveMapping(MappingData route)
        {
            await _mockServerLock.WaitAsync();
            try
            {
                await DeleteMapping(WireMockMappingBuilder.MappingGuid(route));
            }
            finally
            {
                _mockServerLock.Release();
            }
        }

        // PUT adds the mapping or replaces it in place, so other mappings keep being served throughout
        private async Task PutMapping(MappingData route, Guid guid)
        {
            WireMockMappingBuilder.AddOrReplaceMapping(_mockServer, route);
            var mapping = _mockServer.MappingModels.Single(m => m.Guid == guid);
            _mockServer.DeleteMapping(guid);

            var response = await _client.PutAsJsonAsync($"/__admin/mappings/{guid}", mapping);
            response.EnsureSuccessStatusCode();
        }

        private async Task DeleteMapping(Guid guid)
        {
            var response = await _client.DeleteAsync($"/__admin/mappings/{guid}");

            // NotFound means WireMock was not serving it, which is the outcome we want
            if (response.StatusCode != HttpStatusCode.NotFound)
            {
                response.EnsureSuccessStatusCode();
            }
        }

        private async Task RemoveMappingsNotIn(ISet<Guid> wanted)
        {
            var served = JArray.Parse(await _client.GetStringAsync("/__admin/mappings"))
                .Select(m => m.Value<string>("Guid"))
                .Where(g => Guid.TryParse(g, out _))
                .Select(Guid.Parse);

            foreach (var guid in served.Where(g => !wanted.Contains(g)))
            {
                await DeleteMapping(guid);
            }
        }
    }
}