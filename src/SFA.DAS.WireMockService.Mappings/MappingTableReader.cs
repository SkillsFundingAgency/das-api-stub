using Microsoft.Azure.Cosmos.Table;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SFA.DAS.WireMockService.Mappings
{
    public interface IMappingTableReader
    {
        Task<IReadOnlyList<MappingData>> GetAll(CancellationToken cancellationToken);
    }

    public class MappingTableReader : IMappingTableReader
    {
        private readonly CloudTable _table;

        public MappingTableReader(string storageAccountConnectionString, string tableName)
        {
            var storageAccount = CloudStorageAccount.Parse(storageAccountConnectionString);
            _table = storageAccount.CreateCloudTableClient().GetTableReference(tableName);
        }

        public async Task<IReadOnlyList<MappingData>> GetAll(CancellationToken cancellationToken)
        {
            var results = new List<MappingData>();
            TableContinuationToken token = null;

            do
            {
                var segment = await _table.ExecuteQuerySegmentedAsync(new TableQuery<MappingData>(), token, null, null, cancellationToken);
                results.AddRange(segment.Results);
                token = segment.ContinuationToken;
            }
            while (token != null);

            return results;
        }
    }
}
