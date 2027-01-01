using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using StayPilot.Review;

namespace Tests;

[TestClass]
public sealed class ReviewApiTests
{
    private const string Route = "/api/v1/properties/BRUMA/reconciliations";
    private const string Valid = """
      {"source":"simulator","ledger":[
         {"reference":"BRUMA-P1","kind":"deposit","state":"paid","amountCents":5000,"currency":"USD","parent":null}
       ],"statement":[
         {"lineId":"BRUMA-L1","reference":"BRUMA-P1","kind":"deposit","amountCents":5000,"currency":"USD"}
       ]}
      """;

    private static readonly string Bruma = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private static readonly string Rio = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    private sealed class App : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("REVIEW_BRUMA_KEY", Bruma);
            builder.UseSetting("REVIEW_RIO_KEY", Rio);
        }
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string? key, string body,
        string path = Route, string type = "application/json")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (key != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Content = new StringContent(body, Encoding.UTF8, type);
        return await client.SendAsync(request);
    }

    [TestMethod]
    public void EqualPropertyKeysAreNotAccepted()
    {
        var same = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["REVIEW_BRUMA_KEY"] = Bruma,
            ["REVIEW_RIO_KEY"] = Bruma
        }).Build();
        Assert.ThrowsExactly<InvalidOperationException>(() => new LocalProperties(same));
    }

    [TestMethod]
    public async Task PropertyAuthenticationPrecedesInputParsing()
    {
        await using var server = new App();
        using var client = server.CreateClient();
        foreach (var identity in new[] { null, Rio, "invalid" })
        {
            using var denied = await Post(client, identity, "not json");
            Assert.AreEqual(HttpStatusCode.Unauthorized, denied.StatusCode);
            Assert.AreEqual("Bearer", denied.Headers.WwwAuthenticate.Single().Scheme);
        }
        using var wrong = await Post(client, Rio, Valid, Route.Replace("BRUMA", "RIO"));
        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.IsFalse((await wrong.Content.ReadAsStringAsync()).Contains("BRUMA", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task RejectsAmbiguousJsonExtraFieldsAndNonIntegerAmounts()
    {
        await using var server = new App();
        using var client = server.CreateClient();
        foreach (var json in new[]{Valid.Replace("5000","50.00"),Valid.Replace("5000","\"5000\""),
            Valid.Replace("\"source\":","\"customer\":\"blocked\",\"source\":"),
            Valid.Replace("\"source\":","\"source\":\"simulator\",\"source\":"),
            Valid.Replace("\"source\"","\"Source\""),Valid.Replace(",\"parent\":null",""),
            Valid.Replace("\"paid\"","null"),Valid+"{}", "{"})
        {
            using var response = await Post(client, Bruma, json);
            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.IsFalse((await response.Content.ReadAsStringAsync()).Contains("blocked", StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public async Task ByteLimitsAndDeclaredContentTypeAreChecked()
    {
        await using var server = new App();
        using var client = server.CreateClient();
        using var large = await Post(client, Bruma, new string('x', ReviewApi.MaximumBytes + 1));
        Assert.AreEqual(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
        using var badMedia = await Post(client, Bruma, Valid, Route, "text/plain");
        Assert.AreEqual(HttpStatusCode.UnsupportedMediaType, badMedia.StatusCode);
        using var unexpected = await Post(client, Bruma, Valid, Route + "?demo=1");
        Assert.AreEqual(HttpStatusCode.BadRequest, unexpected.StatusCode);
    }

    [TestMethod]
    public async Task OnlyLocalSimulatorRowsAreAllowed()
    {
        await using var server = new App();
        using var client = server.CreateClient();
        foreach (var body in new[]{Valid.Replace("simulator","external"),Valid.Replace("USD","EUR"),
            Valid.Replace("BRUMA-L1","RIO-L1"),Valid.Replace("5000","-3")})
        {
            using var response = await Post(client, Bruma, body);
            Assert.AreEqual(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        }
    }

    [TestMethod]
    public async Task ConcurrentResponsesAreScopedAndExplicitlyUncached()
    {
        await using var server = new App();
        using var client = server.CreateClient();
        var tasks = Enumerable.Range(0, 20).Select(async i =>
        {
            bool first = i % 2 == 0;
            string symbol = first ? "BRUMA" : "RIO";
            using var response = await Post(client, first ? Bruma : Rio, Valid.Replace("BRUMA", symbol), Route.Replace("BRUMA", symbol));
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.IsTrue(response.Headers.CacheControl?.NoStore);
            var data = await response.Content.ReadFromJsonAsync<Report>();
            Assert.IsNotNull(data);
            Assert.AreEqual(symbol, data.Property);
            Assert.AreEqual("balanced", data.Status);
            Assert.AreEqual(1, data.Totals.Matched);
        });
        await Task.WhenAll(tasks);
    }
}
