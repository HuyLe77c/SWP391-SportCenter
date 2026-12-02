using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authorization;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SportsCenterManagement.Api.Configurations;

public sealed class SuccessEnvelopeOperationFilter(IConfiguration configuration) : IOperationFilter
{
    public void Apply(OpenApiOperation operation,OperationFilterContext context)
    {
        if(context.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute),true))operation.Security=[];
        if(configuration.GetValue<bool>("Api:LegacyResponses"))return;
        foreach(var response in operation.Responses??[])
        {
            if(!int.TryParse(response.Key,out var status)||status is <200 or >=300 or 204)continue;
            foreach(var content in response.Value.Content??new Dictionary<string,IOpenApiMediaType>())
            {
                if(content.Value is not OpenApiMediaType media)continue;
                var data=content.Value.Schema??new OpenApiSchema();
                var responseType=context.ApiDescription.SupportedResponseTypes.FirstOrDefault(x=>x.StatusCode==status)?.Type;
                var items=responseType?.GetProperty("Items");
                if(items is not null && responseType?.GetProperty("Page") is not null)
                    data=context.SchemaGenerator.GenerateSchema(items.PropertyType,context.SchemaRepository);
                media.Schema=new OpenApiSchema
                {
                    Type=JsonSchemaType.Object,
                    Properties=new Dictionary<string,IOpenApiSchema>
                    {
                        ["success"]=new OpenApiSchema{Type=JsonSchemaType.Boolean},
                        ["message"]=new OpenApiSchema{Type=JsonSchemaType.String},
                        ["data"]=data,
                        ["meta"]=new OpenApiSchema{Type=JsonSchemaType.Object|JsonSchemaType.Null,Description="Pagination: page,pageSize,totalCount,totalPages; lists return items in data."},
                        ["errors"]=new OpenApiSchema{Type=JsonSchemaType.Null},
                    },
                    Required=new HashSet<string>{"success","message","data","meta","errors"},
                };
            }
        }
    }
}
