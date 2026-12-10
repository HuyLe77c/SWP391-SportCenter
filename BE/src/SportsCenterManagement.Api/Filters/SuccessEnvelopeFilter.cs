using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Api.Filters;

public sealed record ApiSuccessEnvelope(bool Success,string Message,object? Data,object? Meta,object? Errors);

/// <summary>§20.3 canonical response; legacy hosts explicitly opt out during client migration.</summary>
public sealed class SuccessEnvelopeFilter(IConfiguration configuration,IOptions<JsonOptions> options) : IResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<ProviderWebhookResponseAttribute>() is not null) return;
        if(configuration.GetValue<bool>("Api:LegacyResponses")) return;
        var status = context.Result switch { ObjectResult o=>o.StatusCode??200, ContentResult c=>c.StatusCode??200,_=>0 };
        if(status is <200 or >=300 or 204)return;
        JsonElement json;
        if(context.Result is ObjectResult {Value: not ProblemDetails and not ApiSuccessEnvelope} result)
            json=JsonSerializer.SerializeToElement(result.Value,options.Value.JsonSerializerOptions);
        else if(context.Result is ContentResult {ContentType:"application/json",Content: not null} content)
            json=JsonSerializer.Deserialize<JsonElement>(content.Content);
        else return;
        object? data=json;object? meta=null;
        if(json.ValueKind==JsonValueKind.Object && json.TryGetProperty("items",out var items)
            &&json.TryGetProperty("page",out var page)&&json.TryGetProperty("pageSize",out var pageSize)&&json.TryGetProperty("totalCount",out var total))
        {
            data=items;
            var metaMap=new System.Collections.Generic.Dictionary<string,JsonElement>(System.StringComparer.Ordinal)
            {
                ["page"]=page,
                ["pageSize"]=pageSize,
                ["totalCount"]=total,
                ["totalPages"]=JsonSerializer.SerializeToElement((int)Math.Ceiling((double)total.GetInt32()/pageSize.GetInt32())),
            };
            foreach(var property in json.EnumerateObject())
            {
                if(property.NameEquals("items")||property.NameEquals("page")||property.NameEquals("pageSize")
                    ||property.NameEquals("totalCount")||property.NameEquals("totalPages")) continue;
                metaMap[property.Name]=property.Value;
            }
            meta=metaMap;
        }
        context.Result=new ObjectResult(new ApiSuccessEnvelope(true,"Operation completed successfully",data,meta,null)){StatusCode=status};
    }
    public void OnResultExecuted(ResultExecutedContext context) { }
}
