using System;

namespace Browser.Core
{
    public class BrowserSettings
    {
        public string PageUrl { get; set; }
        public int WindowHeight { get; set; } = 800;
        public int WindowWidth { get; set; } = 1200;

        /// <summary>JavaScript to run on the page after it has loaded.</summary>
        public string Script { get; set; }

        public bool TakeScreenShot { get; set; } = true;
        public bool SaveRawHtml { get; set; } = true;

        public string UniqueId { get; set; } = Guid.NewGuid().ToString().Replace("-", "");

        /// <summary>Add details to the log that is returned with the content.</summary>
        public bool IsDebugMode { get; set; } = true;

        /// <summary>Also write that log, which includes the url, to the server's console.</summary>
        public bool LogToConsole { get; set; } = false;

        public bool AllowPrivateNetworks { get; set; } = false;
        public int TimeoutSeconds { get; set; } = 60;
    }
}
