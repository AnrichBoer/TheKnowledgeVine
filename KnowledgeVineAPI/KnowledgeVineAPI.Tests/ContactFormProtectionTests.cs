using System.Net;
using System.Text.Json;
using KnowledgeVineAPI.Models;
using KnowledgeVineAPI.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KnowledgeVineAPI.Tests;

public class ContactFormProtectionTests
{
    [Fact]
    public async Task Returns429AfterThreePostsFromTheSameClient()
    {
        await using var app = new ContactApp();
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.10")).Status);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.10")).Status);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.10")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Post("203.0.113.10")).Status);
        Assert.Equal(3, app.Email.Calls);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.11")).Status);
        Assert.Equal(4, app.Email.Calls);
    }

    [Fact]
    public async Task Returns429AfterTheHourlyLimit()
    {
        await using var app = new ContactApp { BurstLimit = 100, HourlyLimit = 2 };
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.20")).Status);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.20")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Post("203.0.113.20")).Status);
        Assert.Equal(2, app.Email.Calls);
    }

    [Fact]
    public async Task UsesTheForwardedClientOnlyWhenThePeerIsAKnownProxy()
    {
        await using var app = new ContactApp { BurstLimit = 1, HourlyLimit = 10, TrustedProxy = "192.0.2.10" };
        Assert.Equal(HttpStatusCode.OK, (await app.Post("192.0.2.10", forwardedFor: "203.0.113.30")).Status);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("192.0.2.10", forwardedFor: "203.0.113.31")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Post("192.0.2.10", forwardedFor: "203.0.113.30")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Post("192.0.2.10", forwardedFor: "198.51.100.9, 203.0.113.31")).Status);
        Assert.Equal(2, app.Email.Calls);
    }

    [Fact]
    public async Task IgnoresSpoofedForwardedAddressesFromAnUnknownPeer()
    {
        await using var app = new ContactApp { BurstLimit = 1, HourlyLimit = 10, TrustedProxy = "192.0.2.10" };
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.40", forwardedFor: "198.51.100.1")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await app.Post("203.0.113.40", forwardedFor: "198.51.100.2")).Status);
        Assert.Equal(HttpStatusCode.OK, (await app.Post("203.0.113.41", forwardedFor: "198.51.100.1")).Status);
        Assert.Equal(2, app.Email.Calls);
    }

    [Fact]
    public async Task HoneypotAcceptsThePostAndDoesNotSendEmail()
    {
        await using var app = new ContactApp();
        var blocked = await app.Post("203.0.113.50", companyWebsite: "https://spam.example");
        Assert.Equal(HttpStatusCode.OK, blocked.Status);
        Assert.Contains("\"success\":true", blocked.Body);
        Assert.Equal(0, app.Email.Calls);
        var accepted = await app.Post("203.0.113.50");
        Assert.Equal(HttpStatusCode.OK, accepted.Status);
        Assert.Equal(1, app.Email.Calls);
    }

    private sealed class CountingEmail : IEmailService
    {
        public int Calls;
        public Task<bool> SendEmailAsync(EmailRequest request)
        {
            Calls++;
            return Task.FromResult(true);
        }
    }

    private sealed class ContactApp : WebApplicationFactory<Program>
    {
        public CountingEmail Email { get; } = new();
        public int BurstLimit { get; init; } = 3;
        public int HourlyLimit { get; init; } = 10;
        public string? TrustedProxy { get; init; }

        public async Task<(HttpStatusCode Status, string Body)> Post(string remoteIp, string? forwardedFor = null, string? companyWebsite = null)
        {
            var payload = new Dictionary<string, string>
            {
                ["name"] = "Parent",
                ["contactNumber"] = "0613041993",
                ["email"] = "parent@example.com",
                ["message"] = "Can we arrange a visit?",
            };
            if (companyWebsite is not null) payload["companyWebsite"] = companyWebsite;
            var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
            var context = await Server.SendAsync(http =>
            {
                http.Request.Method = HttpMethods.Post;
                http.Request.Scheme = "https";
                http.Request.Path = "/Email/SendEmail";
                http.Request.ContentType = "application/json";
                http.Request.ContentLength = bytes.Length;
                http.Request.Body = new MemoryStream(bytes);
                http.Connection.RemoteIpAddress = IPAddress.Parse(remoteIp);
                if (forwardedFor is not null) http.Request.Headers["X-Forwarded-For"] = forwardedFor;
            });
            using var reader = new StreamReader(context.Response.Body);
            return ((HttpStatusCode)context.Response.StatusCode, await reader.ReadToEndAsync());
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                var settings = new Dictionary<string, string?>
                {
                    ["ConnectionStrings:KnowledgeVine"] = "",
                    ["ContactForm:BurstLimit"] = BurstLimit.ToString(),
                    ["ContactForm:HourlyLimit"] = HourlyLimit.ToString(),
                    ["ContactForm:BurstWindowMinutes"] = "10",
                    ["ContactForm:HourlyWindowMinutes"] = "60",
                };
                if (TrustedProxy is not null) settings["Portal:TrustedProxyAddresses:0"] = TrustedProxy;
                config.AddInMemoryCollection(settings);
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailService>();
                services.AddSingleton<IEmailService>(Email);
            });
        }
    }
}
