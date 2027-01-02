using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Browser.Core
{
    public class PhantomJsBrowser : IBrowser
    {
        public string Name { get; } = "PhantomJS";

        private const int MaxWindowSize = 10000;
        private const string FailedMarker = "$$ScriptRunner::Failed$$";

        public BrowserContent GetContent(BrowserSettings settings)
        {
            var content = new BrowserContent(settings.UniqueId, settings.TakeScreenShot, settings.SaveRawHtml);

            try
            {
                content.ConsoleOutput = LoadContent(settings);

                var dataFilePath = Constants.OutputFolderPath + settings.ParsedDataFilePath;

                content.ParsedData = File.ReadAllText(dataFilePath);
                File.Delete(dataFilePath);
            }
            catch (Exception ex)
            {
                content.Error = ex.Message;
            }

            return content;
        }

        #region Private Methods
        private string LoadContent(BrowserSettings browserSettings)
        {
            var fileName = Constants.OutputFolderPath + GetExeName();
            var startInfo = new ProcessStartInfo()
            {
                FileName = fileName,
                WorkingDirectory = Constants.OutputFolderPath,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true
            };

            // ArgumentList escapes each value, so a url can't add arguments of its own
            foreach (var arg in BuildArguments(browserSettings))
            {
                startInfo.ArgumentList.Add(arg);
            }

            // PhantomJS bundles OpenSSL 1.0, which fails to start when it reads the
            // OpenSSL 3 system config, so point it at an empty one.
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                startInfo.Environment["OPENSSL_CONF"] = "/dev/null";
            }

            using var process = Process.Start(startInfo);

            // Killing the process closes its output, which ends the read loop below
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(browserSettings.TimeoutSeconds));
            using var killOnTimeout = timeout.Token.Register(() => Kill(process));

            var completed = false;
            var builder = new StringBuilder();
            while (!process.StandardOutput.EndOfStream)
            {
                var line = process.StandardOutput.ReadLine();

                if (browserSettings.LogToConsole)
                {
                    Console.WriteLine(line);
                }

                if (line != null && line.Contains("$$ScriptRunner::ExitBrowser$$"))
                {
                    completed = true;
                    break;
                }

                if (line != null && line.StartsWith(FailedMarker, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(line.Substring(FailedMarker.Length));
                }

                builder.AppendLine(line);
            }

            if (!completed && timeout.IsCancellationRequested)
            {
                throw new TimeoutException($"Page did not finish within {browserSettings.TimeoutSeconds} seconds.");
            }

            if (!completed)
            {
                throw new InvalidOperationException("The browser stopped before the page was finished.");
            }

            // The work is done at this point; don't leave a browser behind if it is slow to exit
            if (!process.WaitForExit(5000))
            {
                Kill(process);
            }

            return builder.ToString();
        }

        private static void Kill(Process process)
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
                // Already exited
            }
        }

        private string GetExeName()
        {
            var exe = "win\\phantomjs.exe";

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                exe = "win\\phantomjs.exe";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                exe = "linux/phantomjs";
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                exe = "osx/phantomjs";
            }

            return exe;
        }

        private static string[] BuildArguments(BrowserSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.RunnerScriptPath))
            {
                throw new Exception("Could not find RunnerScript!");
            }

            if (settings.WindowWidth < 1 || settings.WindowWidth > MaxWindowSize ||
                settings.WindowHeight < 1 || settings.WindowHeight > MaxWindowSize)
            {
                throw new ArgumentException($"Width and height must be between 1 and {MaxWindowSize}.");
            }

            var args = new[]
            {
                settings.RunnerScriptPath,                                                  //0
                UrlValidator.Validate(settings.PageUrl, settings.AllowPrivateNetworks),     //1
                settings.WindowWidth.ToString(),                                            //2
                settings.WindowHeight.ToString(),                                           //3
                settings.ParserScriptName,                                                  //4
                settings.TakeScreenShot.ToString(),                                         //5
                settings.SaveRawHtml.ToString(),                                            //6
                settings.UniqueId,                                                          //7
                Constants.ScreenShotFolderName,                                             //8
                Constants.RawHtmlFolderName,                                                //9
                settings.ParsedDataFilePath,                                                //10
                Constants.OutputTmpFolderPath,                                              //11
                settings.IsDebugMode.ToString()                                             //12
            };

            if (settings.LogToConsole)
            {
                Console.WriteLine(string.Join(" ", args));
            }

            return args;
        }

        #endregion
    }
}
