using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Browser.Core.Test
{
    public class ScriptingTest
    {
        [Fact]
        public void Returns_Data_Collected_By_Script()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));
            var service = new BrowserService(new BrowserOptions { AllowPrivateNetworks = true });
            var script = File.ReadAllText(Path.Combine("Test_Data", "Scripts", "page-info.js"));

            var content = service.GetContent(server.Url, script);

            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
            Assert.Equal("Test title", (string)JObject.Parse(content.ParsedData)["data"][0]["title"]);
        }
    }
}
