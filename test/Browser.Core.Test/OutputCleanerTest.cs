using System;
using System.IO;
using Xunit;

namespace Browser.Core.Test
{
    public class OutputCleanerTest
    {
        [Fact]
        public void Deletes_Only_Old_Files()
        {
            var old = CreateFile("cleaner-old", DateTime.UtcNow.AddDays(-30));
            var recent = CreateFile("cleaner-recent", DateTime.UtcNow);

            OutputCleaner.DeleteOlderThan(DateTime.UtcNow.AddDays(-20));

            Assert.False(File.Exists(old));
            Assert.True(File.Exists(recent));
            File.Delete(recent);
        }

        [Fact]
        public void Submitted_Script_Is_Deleted_After_Use()
        {
            using var server = new TestServer(_ => TestServer.Html("<p>Hello</p>"));
            var service = new BrowserService(new BrowserOptions { AllowPrivateNetworks = true });

            var content = service.GetContent(server.Url, "scan_status = 'done';");

            Assert.True(string.IsNullOrEmpty(content.Error), content.Error);
            Assert.False(File.Exists(Path.Combine(Constants.OutputFolderPath, Constants.ScriptFolderName, content.UniqueId + ".js")));
        }

        private static string CreateFile(string name, DateTime lastWriteUtc)
        {
            var path = Path.Combine(Constants.RawHtmlFolderPath, name + ".html");
            File.WriteAllText(path, "");
            File.SetLastWriteTimeUtc(path, lastWriteUtc);
            return path;
        }
    }
}
