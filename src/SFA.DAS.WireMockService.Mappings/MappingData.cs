using Microsoft.Azure.Cosmos.Table;

namespace SFA.DAS.WireMockService.Mappings
{
    public class MappingData : TableEntity
    {
        public string HttpMethod { get; set; }
        public string Url { get; set; }
        public string Data { get; set; }
        public int HttpStatusCode { get; set; }
    }
}
