using System;
using System.IO;

namespace ReduzTamanho
{
    public enum JobKind
    {
        VideoCompress,
        WavToMp3
    }

    public enum CompressionMode
    {
        Standard,
        Aggressive
    }

    public enum InstallStatus
    {
        NotInstalled,
        InstalledCurrentPath,
        InstalledOtherPath
    }

    public class VideoProbeInfo
    {
        public double DurationSeconds { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double Fps { get; set; }
        public string AudioCodec { get; set; }
        public bool HasAudio { get; set; }

        public VideoProbeInfo()
        {
            AudioCodec = string.Empty;
        }
    }

    public class CompressionJob
    {
        public string InputPath { get; set; }
        public long OriginalBytes { get; set; }

        public CompressionJob(string inputPath)
        {
            InputPath = inputPath;
            try
            {
                FileInfo fi = new FileInfo(inputPath);
                if (fi.Exists)
                {
                    OriginalBytes = fi.Length;
                }
            }
            catch
            {
                OriginalBytes = 0;
            }
        }
    }

    public class CompressionProgress
    {
        public int JobIndex { get; set; }
        public int TotalJobs { get; set; }
        public string CurrentFileName { get; set; }
        public double Percent { get; set; }
        public bool IsIndeterminate { get; set; }
        public TimeSpan Elapsed { get; set; }
        public TimeSpan? EstimatedRemaining { get; set; }
        public string StatusText { get; set; }
    }

    public class CompressionResult
    {
        public string InputPath { get; set; }
        public string OutputPath { get; set; }
        public long OriginalBytes { get; set; }
        public long OutputBytes { get; set; }
        public bool Success { get; set; }
        public bool Canceled { get; set; }
        public bool AudioReencoded { get; set; }
        public string ErrorMessage { get; set; }

        public CompressionResult()
        {
            OutputPath = string.Empty;
            ErrorMessage = string.Empty;
        }

        public double ReductionPercent
        {
            get
            {
                if (OriginalBytes <= 0 || OutputBytes <= 0)
                {
                    return 0;
                }
                return ((double)(OriginalBytes - OutputBytes) / (double)OriginalBytes) * 100.0;
            }
        }
    }

    public static class FormatHelper
    {
        public static bool IsWavFile(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            try
            {
                string ext = Path.GetExtension(path);
                return string.Equals(ext, ".wav", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0)
            {
                bytes = 0;
            }

            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unitIndex = 0;
            while (value >= 1024.0 && unitIndex < units.Length - 1)
            {
                value /= 1024.0;
                unitIndex++;
            }

            if (unitIndex == 0)
            {
                return string.Format("{0} {1}", bytes, units[unitIndex]);
            }
            if (value >= 100.0)
            {
                return string.Format("{0:0} {1}", value, units[unitIndex]);
            }
            return string.Format("{0:0.0} {1}", value, units[unitIndex]);
        }

        public static string FormatDuration(TimeSpan ts)
        {
            if (ts.TotalSeconds < 0)
            {
                ts = TimeSpan.Zero;
            }

            if (ts.TotalHours >= 1.0)
            {
                return string.Format("{0}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            }
            return string.Format("{0:00}:{1:00}", ts.Minutes, ts.Seconds);
        }

        public static string GetModeDisplayName(CompressionMode mode)
        {
            return GetModeDisplayName(JobKind.VideoCompress, mode);
        }

        public static string GetModeDisplayName(JobKind kind, CompressionMode mode)
        {
            if (kind == JobKind.WavToMp3)
            {
                if (mode == CompressionMode.Standard)
                {
                    return "Melhor Qualidade (MP3 320 kbps)";
                }
                return "Mais Leve (MP3 128 kbps)";
            }

            if (mode == CompressionMode.Standard)
            {
                return "Redução Padrão";
            }
            return "Redução Agressiva";
        }
    }
}
