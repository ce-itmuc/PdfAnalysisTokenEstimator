using System.Text;
using log4net.Appender;
using log4net.Core;

namespace PdfAnalysisTokenEstimator.ConsoleHost;

public sealed class BoundedFileAppender : AppenderSkeleton
{
    public const int MaximumBytes = 10 * 1024 * 1024;
    public const int MinimumBytes = 1024;
    private readonly FileStream _stream;
    private readonly int _maximumBytes;

    public bool HasFailed
    {
        get; private set;
    }

    public BoundedFileAppender(string path, int maximumBytes = MaximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, MinimumBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBytes, MaximumBytes);
        _maximumBytes = maximumBytes;
        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _stream = new FileStream(fullPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (_stream.Length > _maximumBytes)
        {
            _stream.SetLength(0);
        }

        _stream.Seek(0, SeekOrigin.End);
    }

    protected override void Append(LoggingEvent loggingEvent)
    {
        try
        {
            var text = RenderLoggingEvent(loggingEvent);
            byte[] bytes;
            if (Encoding.UTF8.GetByteCount(text) > _maximumBytes)
            {
                var suffix = "\n[Log event truncated to keep the single log file within its configured size limit.]\n"u8;
                bytes = new byte[_maximumBytes];
                Encoding.UTF8.GetEncoder().Convert(text.AsSpan(), bytes.AsSpan(0, _maximumBytes - suffix.Length),
                    true, out _, out var bytesUsed, out _);
                suffix.CopyTo(bytes.AsSpan(bytesUsed));
                Array.Resize(ref bytes, bytesUsed + suffix.Length);
            }
            else
            {
                bytes = Encoding.UTF8.GetBytes(text);
            }

            if (_stream.Length + bytes.Length > _maximumBytes)
            {
                _stream.SetLength(0);
                _stream.Position = 0;
            }

            _stream.Write(bytes);
            _stream.Flush();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            HasFailed = true;
        }
    }

    protected override void OnClose()
    {
        _stream.Dispose();
        base.OnClose();
    }
}
