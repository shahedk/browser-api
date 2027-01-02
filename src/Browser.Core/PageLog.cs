using System;
using System.Text;

namespace Browser.Core
{
    /// <summary>The log that is returned with the content, with one entry per line.</summary>
    internal sealed class PageLog
    {
        private readonly StringBuilder _builder = new StringBuilder();
        private readonly bool _enabled;
        private readonly bool _logToConsole;

        public PageLog(bool enabled, bool logToConsole)
        {
            _enabled = enabled;
            _logToConsole = logToConsole;
        }

        public void Add(string message)
        {
            if (!_enabled)
            {
                return;
            }

            var line = $"{DateTime.Now:HH:mm:ss}: {message.ReplaceLineEndings(" ")}";

            // The browser reports page errors from another thread
            lock (_builder)
            {
                _builder.AppendLine(line);
            }

            if (_logToConsole)
            {
                Console.WriteLine(line);
            }
        }

        public override string ToString()
        {
            lock (_builder)
            {
                return _builder.ToString();
            }
        }
    }
}
