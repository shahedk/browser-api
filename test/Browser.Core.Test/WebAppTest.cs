using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Browser.Core.Test
{
    public class WebAppTest
    {
        [Fact]
        public async Task Unhandled_Error_Returns_Problem_Details_In_Production()
        {
            using var app = CreateApp(() => throw new InvalidOperationException("internal detail"));

            var response = await app.CreateClient().GetAsync("/RawHtml?url=http://example.com", TestContext.Current.CancellationToken);
            var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.DoesNotContain("internal detail", body);
        }

        [Theory]
        [InlineData("")]
        [InlineData("{ not json")]
        [InlineData("null")]
        [InlineData("{\"url\": \"http://example.com\", \"width\": \"wide\"}")]
        public async Task Script_Rejects_Invalid_Body(string json)
        {
            using var app = CreateApp(() => new BrowserContent("id", false, false));

            var response = await app.CreateClient().PostAsync("/Script", Json(json), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Script_Is_Optional()
        {
            using var app = CreateApp(() => new BrowserContent("id", false, false));

            var response = await app.CreateClient().PostAsync("/Script", Json("{\"url\": \"http://example.com\"}"), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Theory]
        [InlineData("/Screenshot?url=http://example.com")]
        [InlineData("/Script")]
        [InlineData("/RawHtml?url=http://example.com")]
        public async Task Failed_Page_Returns_Bad_Gateway_With_Error(string path)
        {
            using var app = CreateApp(() => new BrowserContent("id", false, false) { Error = "Page failed" });

            var response = await app.CreateClient().PostAsync(path, Json("{\"url\": \"http://example.com\"}"), TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
            Assert.Contains("Page failed", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        [Fact]
        public async Task RawHtml_Download_Name_Has_No_Server_Path()
        {
            var content = new BrowserContent("raw-html-name-test", false, true);
            await File.WriteAllTextAsync(content.RawHtmlPath, "<p>Hello</p>", TestContext.Current.CancellationToken);
            using var app = CreateApp(() => content);

            var response = await app.CreateClient().GetAsync("/RawHtml?url=http://example.com", TestContext.Current.CancellationToken);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("raw-html-name-test.html", response.Content.Headers.ContentDisposition?.FileName);
        }

        [Fact]
        public async Task Rejects_Requests_Beyond_Limit_And_Queue()
        {
            using var started = new ManualResetEventSlim();
            using var release = new ManualResetEventSlim();
            using var app = CreateApp(() =>
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(30));
                return new BrowserContent("id", false, false);
            }, ("Browser:MaxConcurrentPages", "1"), ("Browser:MaxQueuedPages", "0"));
            var client = app.CreateClient();
            var token = TestContext.Current.CancellationToken;

            var first = client.PostAsync("/Screenshot?url=http://example.com", null, token);
            Assert.True(await Task.Run(() => started.Wait(TimeSpan.FromSeconds(30)), token));
            var second = await client.PostAsync("/Screenshot?url=http://example.com", null, token);
            release.Set();

            Assert.Equal(HttpStatusCode.ServiceUnavailable, second.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await first).StatusCode);
        }

        private static StringContent Json(string json) => new StringContent(json, Encoding.UTF8, "application/json");

        /// <summary>Runs the web app with a browser that returns what <paramref name="getContent"/> returns.</summary>
        private static WebApplicationFactory<Program> CreateApp(
            Func<BrowserContent> getContent, params (string Key, string Value)[] settings)
        {
            return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                foreach (var (key, value) in settings)
                {
                    builder.UseSetting(key, value);
                }

                builder.ConfigureTestServices(services =>
                    services.AddSingleton<IBrowserService>(new FakeBrowserService(getContent)));
            });
        }

        private class FakeBrowserService : IBrowserService
        {
            private readonly Func<BrowserContent> _getContent;

            public FakeBrowserService(Func<BrowserContent> getContent) => _getContent = getContent;

            public BrowserContent GetRawHtml(string url, string script, int height, int width) => _getContent();
            public BrowserContent GetRawHtml(string url, int height, int width) => _getContent();
            public BrowserContent TakeScreenShot(string url, string script, int height, int width) => _getContent();
            public BrowserContent TakeScreenShot(string url, int height, int width) => _getContent();
            public BrowserContent GetContent(string url, int height, int width, bool takeScreenshot, bool saveRawHtml) => _getContent();
            public BrowserContent GetContent(string url, string script, int height, int width, bool takeScreenshot, bool saveRawHtml) => _getContent();
        }
    }
}
