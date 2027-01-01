using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StayPilot.Review;

public static class ReviewApi
{
    public const int MaximumBytes = 262144;
    private static readonly JsonSerializerOptions Strict = new()
    {
        AllowDuplicateProperties = false,
        MaxDepth = 12,
        NumberHandling = JsonNumberHandling.Strict,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private static IResult Error(int status, string code) => Results.Json(new { error = code }, statusCode: status);

    public static async Task<IResult> Reconcile(string property, HttpContext context, LocalProperties properties)
    {
        var request = context.Request;
        if (!properties.Allows(property, request))
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return Error(401, "service_identity_required");
        }
        if (request.QueryString.HasValue) return Error(400, "unexpected_query");
        if (!string.Equals(request.ContentType?.Split(';', 2)[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase)
            || request.Headers.ContainsKey("Content-Encoding")) return Error(415, "json_required");
        if (request.ContentLength > MaximumBytes) return Error(413, "batch_too_large");

        // Also bound chunked inputs and in-memory test hosts that have no Kestrel body limit.
        var buffer = ArrayPool<byte>.Shared.Rent(MaximumBytes + 1);
        try
        {
            int received = 0;
            while (received <= MaximumBytes)
            {
                int count = await request.Body.ReadAsync(buffer.AsMemory(received, MaximumBytes + 1 - received), context.RequestAborted);
                if (count == 0) break;
                received += count;
            }
            if (received > MaximumBytes) return Error(413, "batch_too_large");
            var batch = JsonSerializer.Deserialize<Batch>(buffer.AsSpan(0, received), Strict);
            var report = SettlementReview.Evaluate(property, batch);
            return Results.Ok(report);
        }
        catch (BadHttpRequestException problem) when (problem.StatusCode == 413)
        {
            return Error(413, "batch_too_large");
        }
        catch (JsonException) { return Error(400, "invalid_json"); }
        catch (BatchError error) { return Error(error.Conflict ? 409 : 422, error.Code); }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }
}
