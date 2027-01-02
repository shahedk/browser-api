using System;
using System.IO;

namespace Browser.Core
{
    public static class OutputCleaner
    {
        /// <summary>Deletes screenshots, html and data files last written before <paramref name="cutoffUtc"/>.</summary>
        /// <returns>The number of files deleted.</returns>
        public static int DeleteOlderThan(DateTime cutoffUtc)
        {
            return DeleteFiles(Path.Combine(Constants.OutputFolderPath, Constants.ScreenShotFolderName), "*.png", cutoffUtc)
                   + DeleteFiles(Constants.RawHtmlFolderPath, "*.html", cutoffUtc)
                   + DeleteFiles(Constants.OutputFolderPath, "*.txt", cutoffUtc);
        }

        private static int DeleteFiles(string folder, string pattern, DateTime cutoffUtc)
        {
            var deleted = 0;

            foreach (var file in new DirectoryInfo(folder).EnumerateFiles(pattern))
            {
                try
                {
                    if (file.LastWriteTimeUtc < cutoffUtc)
                    {
                        file.Delete();
                        deleted++;
                    }
                }
                catch (IOException)
                {
                    // In use, for example by a download. The next run tries again.
                }
            }

            return deleted;
        }
    }
}
