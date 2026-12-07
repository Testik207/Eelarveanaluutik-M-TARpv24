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
            "api/category-rules/match" => """{"description":"Rimi Tallinn"}""",
            "api/reports/monthly" => """{"month":"2026-11"}""",
            var path when path?.StartsWith("api/category-rules", StringComparison.Ordinal) == true => """{"keyword":"Rimi","categoryId":"20000000-0000-0000-0000-000000000002","priority":10}""",
            var path when path?.StartsWith("api/budgets", StringComparison.Ordinal) == true => """{"amount":500.00}""",
            var path when path?.StartsWith("api/categories", StringComparison.Ordinal) == true => """{"name":"Food"}""",
            var path when path?.StartsWith("api/transactions", StringComparison.Ordinal) == true => """{"categoryId":"20000000-0000-0000-0000-000000000002","amount":12.50,"type":"Expense","date":"2026-11-30","description":"Groceries"}""",
            _ => null
        };
        if (example is not null && operation.RequestBody?.Content?.TryGetValue("application/json", out var content) == true && content is OpenApiMediaType media)
        {
            media.Example = JsonNode.Parse(example);
        }
    }
}
