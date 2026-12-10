using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SFA.DAS.WireMockService.Mappings;
using SFA.DAS.WireMockServiceApi;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using WireMock.Server;

namespace SFA.DAS.WireMockServiceWeb.IntegrationTests
{
    public class WhenSynced
    {
        private FakeTableReader _table;
        private FakeWireMockService _wireMock;
        private MappingSyncService _sut;
        private HttpClient _client;

        [SetUp]
        public void Setup()
        {
            _table = new FakeTableReader();
            _wireMock = new FakeWireMockService();
            _sut = new MappingSyncService(_wireMock, _table, Options.Create(new MappingSyncOptions()), NullLogger<MappingSyncService>.Instance);
            _client = new HttpClient { BaseAddress = new Uri(_wireMock.Server.Urls.First()) };
        }

        [TearDown]
        public void TearDown()
        {
            _client.Dispose();
            _wireMock.Server.Stop();
        }

        [Test]
        public async Task mappings_in_the_table_are_served()
        {
            _table.Upsert("GET", "/sync/one", "{\"Id\":1}");
            _table.Upsert("GET", "/sync/two?id=2", "{\"Id\":2}");

            await _sut.SyncOnce(CancellationToken.None);

            (await _client.GetStringAsync("/sync/one")).Should().Be("{\"Id\":1}");
            (await _client.GetStringAsync("/sync/two?id=2")).Should().Be("{\"Id\":2}");
        }

        [Test]
        public async Task changed_rows_replace_the_served_mapping()
        {
            _table.Upsert("GET", "/sync/changed", "{\"v\":1}");
            await _sut.SyncOnce(CancellationToken.None);

            _table.Upsert("GET", "/sync/changed", "{\"v\":2}");
            await _sut.SyncOnce(CancellationToken.None);

            (await _client.GetStringAsync("/sync/changed")).Should().Be("{\"v\":2}");
            _wireMock.Server.Mappings.Count().Should().Be(1);
        }

        [Test]
        public async Task rows_removed_from_the_table_stop_being_served()
        {
            _table.Upsert("GET", "/sync/kept", "{}");
            _table.Upsert("GET", "/sync/removed", "{}");
            await _sut.SyncOnce(CancellationToken.None);

            _table.Remove("GET", "/sync/removed");
            await _sut.SyncOnce(CancellationToken.None);

            (await _client.GetAsync("/sync/kept")).StatusCode.Should().Be(HttpStatusCode.OK);
            (await _client.GetAsync("/sync/removed")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        [Test]
        public async Task mappings_cleared_by_an_admin_reset_are_restored()
        {
            _table.Upsert("GET", "/sync/reset", "{}");
            await _sut.SyncOnce(CancellationToken.None);

            _wireMock.Server.ResetMappings();
            await _sut.SyncOnce(CancellationToken.None);

            (await _client.GetAsync("/sync/reset")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        [Test]
        public async Task mappings_added_through_the_admin_api_are_left_alone()
        {
            _wireMock.Server.Given(WireMock.RequestBuilders.Request.Create().WithPath("/adhoc").UsingGet())
                .RespondWith(WireMock.ResponseBuilders.Response.Create().WithStatusCode(200));
            _table.Upsert("GET", "/sync/table", "{}");

            await _sut.SyncOnce(CancellationToken.None);
            _table.Remove("GET", "/sync/table");
            await _sut.SyncOnce(CancellationToken.None);

            (await _client.GetAsync("/adhoc")).StatusCode.Should().Be(HttpStatusCode.OK);
        }

        private class FakeWireMockService : IWireMockService
        {
            public FakeWireMockService() => Start();
            public void Start() => Server = WireMockServer.Start();
            public void Stop() => Server.Stop();
            public WireMockServer Server { get; private set; }
        }

        private class FakeTableReader : IMappingTableReader
        {
            private readonly Dictionary<string, MappingData> _rows = new Dictionary<string, MappingData>();
            private int _version;

            public void Upsert(string method, string url, string data) =>
                _rows[$"{method}_{url}"] = new MappingData { HttpMethod = method, Url = url, Data = data, HttpStatusCode = 200, ETag = $"v{++_version}" };

            public void Remove(string method, string url) => _rows.Remove($"{method}_{url}");

            public Task<IReadOnlyList<MappingData>> GetAll(CancellationToken cancellationToken) =>
                Task.FromResult<IReadOnlyList<MappingData>>(_rows.Values.ToList());
        }
    }
}
