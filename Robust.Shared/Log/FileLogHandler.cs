using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using Robust.Shared.Utility;
using Serilog.Events;

namespace Robust.Shared.Log
{
    /// <summary>
    ///     Log handler that appends to a file. The file is written by a thread of its own: a log call only puts
    ///     the finished line in a queue, so a slow disk never holds up the thread that logs.
    /// </summary>
    internal sealed class FileLogHandler : ILogHandler, IDisposable
    {
        private readonly StreamWriter _writer;
        private readonly BlockingCollection<Entry> _queue = new();
        private readonly Thread _thread;

        // A line to write, or a marker to set once everything before it is in the file.
        private readonly record struct Entry(string? Line, ManualResetEventSlim? Reached);

        public FileLogHandler(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            _writer = new StreamWriter(
                new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read | FileShare.Delete),
                EncodingHelpers.UTF8);

            _thread = new Thread(WriteLoop) {IsBackground = true, Name = "File log"};
            _thread.Start();

            // A background thread dies with the process: write what is still queued first.
            AppDomain.CurrentDomain.ProcessExit += (_, _) => WaitUntilWritten();
            AppDomain.CurrentDomain.UnhandledException += (_, _) => WaitUntilWritten();
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _thread.Join(TimeSpan.FromSeconds(5));
            _writer.Dispose();
        }

        public void Log(string sawmillName, LogEvent message)
        {
            var name = LogMessage.LogLevelToName(message.Level.ToRobust());
            var line = string.Format("{0:o} [{1}] {2}: {3}", DateTime.Now, name, sawmillName, message.RenderMessage());

            if (message.Exception != null)
            {
                line += Environment.NewLine + message.Exception;
            }

            if (!TryQueue(new Entry(line, null)))
                return;

            // The process may be about to die: have it in the file before going on.
            if (message.Level >= LogEventLevel.Fatal)
                WaitUntilWritten();
        }

        private bool TryQueue(Entry entry)
        {
            try
            {
                _queue.Add(entry);
                return true;
            }
            catch (InvalidOperationException)
            {
                // Disposed: nothing writes any more.
                return false;
            }
        }

        /// <summary>
        ///     Blocks until every line queued so far is in the file (or two seconds have passed).
        /// </summary>
        private void WaitUntilWritten()
        {
            if (Thread.CurrentThread == _thread)
                return;

            using var reached = new ManualResetEventSlim();
            if (TryQueue(new Entry(null, reached)))
                reached.Wait(TimeSpan.FromSeconds(2));
        }

        private void WriteLoop()
        {
            try
            {
                foreach (var entry in _queue.GetConsumingEnumerable())
                {
                    if (entry.Line != null)
                        _writer.WriteLine(entry.Line);

                    // Keep the file current: flush whenever there is nothing more to write right now.
                    if (entry.Reached != null || _queue.Count == 0)
                        _writer.Flush();

                    try
                    {
                        entry.Reached?.Set();
                    }
                    catch (ObjectDisposedException)
                    {
                        // Its waiter gave up.
                    }
                }

                _writer.Flush();
            }
            catch (Exception)
            {
                // The file is gone or the disk is full: logging to it stops, the program goes on.
                _queue.CompleteAdding();
            }
        }
    }
}
