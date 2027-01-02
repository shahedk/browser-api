namespace Browser.Core
{
    public class BrowserOptions
    {
        /// <summary>Allow pages on loopback, private and link-local addresses.</summary>
        public bool AllowPrivateNetworks { get; set; } = false;

        /// <summary>Kill the browser if a page takes longer than this.</summary>
        public int TimeoutSeconds { get; set; } = 60;

        /// <summary>Write each request's log, including its url, to the server's console.</summary>
        public bool LogToConsole { get; set; } = false;

        /// <summary>Delete screenshots and html files after this many minutes. 0 keeps them.</summary>
        public int OutputRetentionMinutes { get; set; } = 60;

        /// <summary>Pages that can be open at the same time.</summary>
        public int MaxConcurrentPages { get; set; } = 4;

        /// <summary>Requests that can wait for a free page. More than this are rejected.</summary>
        public int MaxQueuedPages { get; set; } = 20;
    }
}
