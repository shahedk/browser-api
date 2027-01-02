using System;
using System.Net;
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

        /// <summary>Runs the web app with a browser that returns what <paramref name="getContent"/> returns.</summary>
        private static WebApplicationFactory<Program> CreateApp(Func<BrowserContent> getContent)
        {
            return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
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
