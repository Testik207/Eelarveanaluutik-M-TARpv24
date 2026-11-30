using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Eelarveanaluutik.Api.Documentation;

public class RequestDocumentationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any())
        {
            operation.Security = [];
        }

        var example = context.ApiDescription.RelativePath switch
        {
            "api/auth/register" => """{"email":"user@example.com","displayName":"User","password":"ExamplePassword1!"}""",
            "api/auth/login" => """{"email":"user@example.com","password":"ExamplePassword1!"}""",
            "api/admin/accounts" => """{"email":"worker@example.com","displayName":"Worker","password":"ExamplePassword1!","role":"Service"}""",
            var path when path?.StartsWith("api/categories", StringComparison.Ordinal) == true => """{"name":"Food"}""",
            _ => null
        };
        if (example is not null && operation.RequestBody?.Content?.TryGetValue("application/json", out var content) == true && content is OpenApiMediaType media)
        {
            media.Example = JsonNode.Parse(example);
        }
    }
}
