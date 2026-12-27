namespace Browser.Core
{
    public class BrowserOptions
    {
        /// <summary>Allow pages on loopback, private and link-local addresses.</summary>
        public bool AllowPrivateNetworks { get; set; } = false;

        /// <summary>Kill the browser if a page takes longer than this.</summary>
        public int TimeoutSeconds { get; set; } = 60;
    }
}
