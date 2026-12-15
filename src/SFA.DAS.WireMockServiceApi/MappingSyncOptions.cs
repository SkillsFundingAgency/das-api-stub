namespace SFA.DAS.WireMockServiceApi
{
    public class MappingSyncOptions
    {
        public const string ConfigSection = "ApiStubSettings";

        // Left empty, sync is off and mappings only arrive through the admin API, as before
        public string StorageAccountConnectionString { get; set; }
        public string StorageTableName { get; set; } = "WireMockServiceApiData";
        public int SyncIntervalSeconds { get; set; } = 30;

        public bool Enabled => !string.IsNullOrWhiteSpace(StorageAccountConnectionString);
    }
}
