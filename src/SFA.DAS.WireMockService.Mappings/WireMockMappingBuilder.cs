using System;
using System.Security.Cryptography;
using System.Text;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace SFA.DAS.WireMockService.Mappings
{
    public static class WireMockMappingBuilder
    {
        // Derived from the route, so save, delete, refresh and sync all address the same WireMock mapping on every instance
        public static Guid MappingGuid(MappingData route)
        {
            using var md5 = MD5.Create();
            var hash = md5.ComputeHash(Encoding.UTF8.GetBytes($"{route.HttpMethod.ToUpperInvariant()}_{route.Url}"));
            return new Guid(hash);
        }

        // Adding a mapping with a Guid that already exists replaces it
        public static void AddOrReplaceMapping(WireMockServer server, MappingData mappingData)
        {
            var route = new RouteDefinition(mappingData);
            var request = Request
                .Create()
                .UsingMethod(route.HttpMethod)
                .WithPath(route.BaseUrl);

            foreach (var (key, value) in route.Parameters)
            {
                request.WithParam(key, value);
            }

            server
                .Given(request)
                .WithGuid(MappingGuid(mappingData))
                .RespondWith(
                    Response.Create()
                        .WithHeader("Content-Type", "application/json")
                        .WithBody(route.Data)
                        .WithStatusCode(route.HttpStatusCode)
                    );
        }
    }
}
