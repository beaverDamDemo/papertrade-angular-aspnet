using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace PaperTrade.Api.Extensions
{
    /// <summary>
    /// Marks every non-nullable property as required in the OpenAPI schema, so the generated TypeScript types
    /// have `price: number` instead of `price?: number`. Nullable properties stay optional.
    /// </summary>
    public class RequiredNonNullableSchemaFilter : ISchemaFilter
    {
        public void Apply(OpenApiSchema schema, SchemaFilterContext context)
        {
            if (schema.Properties == null)
                return;

            foreach (var (name, property) in schema.Properties)
            {
                // A $ref property (e.g. an enum) has Nullable=false on the reference itself; treat it as required too
                if (!property.Nullable)
                    schema.Required.Add(name);
            }
        }
    }
}
