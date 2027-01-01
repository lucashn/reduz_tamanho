using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ReduzTamanho
{
    public class VideoCompressor
    {
        private static readonly HashSet<string> Mp4CompatibleAudioCodecs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "aac",
            "mp3",
            "ac3",
            "eac3",
            "alac"
        };

        private static readonly Regex StreamKeyRegex = new Regex(
            @"^streams\.stream\.(\d+)\.([a-zA-Z0-9_]+)=(.*)$",
            RegexOptions.Compiled);

        public static string BuildUniqueOutputPath(string inputPath, CompressionMode mode)
        {
            string fullInput = Path.GetFullPath(inputPath);
            string dir = Path.GetDirectoryName(fullInput);
            if (string.IsNullOrEmpty(dir))
            {
                dir = Environment.CurrentDirectory;
            }
            string baseName = Path.GetFileNameWithoutExtension(fullInput);
            string suffix = mode == CompressionMode.Standard ? "_reducao_padrao" : "_reducao_agressiva";

            string candidate = Path.Combine(dir, baseName + suffix + ".mp4");
            if (!File.Exists(candidate) && !string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            int counter = 2;
            while (counter < 10000)
            {
                candidate = Path.Combine(dir, string.Format("{0}{1} ({2}).mp4", baseName, suffix, counter));
                if (!File.Exists(candidate) && !string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
                counter++;
            }

            return Path.Combine(dir, string.Format("{0}{1}_{2}.mp4", baseName, suffix, DateTime.Now.ToString("yyyyMMddHHmmss")));
        }

        public static string BuildUniqueAudioOutputPath(string inputPath)
        {
            string fullInput = Path.GetFullPath(inputPath);
            string dir = Path.GetDirectoryName(fullInput);
            if (string.IsNullOrEmpty(dir))
            {
                dir = Environment.CurrentDirectory;
            }
            string baseName = Path.GetFileNameWithoutExtension(fullInput);

            string candidate = Path.Combine(dir, baseName + ".mp3");
            if (!File.Exists(candidate) && !string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            int counter = 2;
            while (counter < 10000)
            {
                candidate = Path.Combine(dir, string.Format("{0} ({1}).mp3", baseName, counter));
                if (!File.Exists(candidate) && !string.Equals(candidate, fullInput, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
                counter++;
            }

            return Path.Combine(dir, string.Format("{0}_{1}.mp3", baseName, DateTime.Now.ToString("yyyyMMddHHmmss")));
        }

        public static VideoProbeInfo ParseFfprobeFlatOutput(string flatOutput)
        {
            VideoProbeInfo info = new VideoProbeInfo();
            if (string.IsNullOrEmpty(flatOutput))
            {
                return info;
            }

            Dictionary<int, Dictionary<string, string>> streams = new Dictionary<int, Dictionary<string, string>>();
            string[] lines = flatOutput.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("format.duration=", StringComparison.OrdinalIgnoreCase))
                {
                    string val = Unquote(line.Substring("format.duration=".Length));
                    double duration;
                    if (double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out duration) && duration > 0)
                    {
                        info.DurationSeconds = duration;
                    }
                    continue;
                }

                Match m = StreamKeyRegex.Match(line);
                if (!m.Success)
                {
                    continue;
                }

                int streamIndex;
                if (!int.TryParse(m.Groups[1].Value, out streamIndex))
                {
                    continue;
                }
                string key = m.Groups[2].Value;
                string value = Unquote(m.Groups[3].Value);

                Dictionary<string, string> props;
                if (!streams.TryGetValue(streamIndex, out props))
                {
                    props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    streams[streamIndex] = props;
                }
                props[key] = value;
            }

            List<int> indices = new List<int>(streams.Keys);
            indices.Sort();

            bool videoFound = false;
            bool audioFound = false;

            for (int i = 0; i < indices.Count; i++)
            {
                Dictionary<string, string> props = streams[indices[i]];
                string codecType;
                if (!props.TryGetValue("codec_type", out codecType))
                {
                    continue;
                }

                if (!videoFound && string.Equals(codecType, "video", StringComparison.OrdinalIgnoreCase))
                {
                    videoFound = true;
                    string wStr;
                    int w;
                    if (props.TryGetValue("width", out wStr) && int.TryParse(wStr, out w))
                    {
                        info.Width = w;
                    }
                    string hStr;
                    int h;
                    if (props.TryGetValue("height", out hStr) && int.TryParse(hStr, out h))
                    {
                        info.Height = h;
                    }

                    string avgRate;
                    double fps = 0;
                    if (props.TryGetValue("avg_frame_rate", out avgRate))
                    {
                        fps = ParseFrameRate(avgRate);
                    }
                    if (fps <= 0)
                    {
                        string rRate;
                        if (props.TryGetValue("r_frame_rate", out rRate))
                        {
                            fps = ParseFrameRate(rRate);
                        }
                    }
                    info.Fps = fps;
                }
                else if (!audioFound && string.Equals(codecType, "audio", StringComparison.OrdinalIgnoreCase))
                {
                    audioFound = true;
                    info.HasAudio = true;
                    string codecName;
                    if (props.TryGetValue("codec_name", out codecName))
                    {
                        info.AudioCodec = codecName.Trim().ToLowerInvariant();
                    }
                }
            }

            return info;
        }

        private static double ParseFrameRate(string rateText)
        {
            if (string.IsNullOrEmpty(rateText))
            {
                return 0;
            }
            string trimmed = rateText.Trim();
            int slash = trimmed.IndexOf('/');
            if (slash > 0)
            {
                double num;
                double den;
                if (double.TryParse(trimmed.Substring(0, slash), NumberStyles.Float, CultureInfo.InvariantCulture, out num) &&
                    double.TryParse(trimmed.Substring(slash + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out den) &&
                    den > 0)
                {
                    return num / den;
                }
                return 0;
            }

            double val;
            if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out val) && val > 0)
            {
                return val;
            }
            return 0;
        }

        private static string Unquote(string raw)
        {
            if (raw == null)
            {
                return string.Empty;
            }
            string s = raw.Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            {
                s = s.Substring(1, s.Length - 2);
                s = s.Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
            return s;
        }

        public static bool IsAudioCodecMp4Compatible(string audioCodec)
        {
            if (string.IsNullOrEmpty(audioCodec))
            {
                return false;
            }
            return Mp4CompatibleAudioCodecs.Contains(audioCodec.Trim());
        }

        public static string BuildVideoFilter(CompressionMode mode, VideoProbeInfo probe)
        {
            int maxShortSide = mode == CompressionMode.Standard ? 1080 : 720;
            string scaleExpr = string.Format(
                "scale=if(gt(min(iw\\,ih)\\,{0})\\,if(lte(iw\\,ih)\\,{0}\\,-2)\\,trunc(iw/2)*2):if(gt(min(iw\\,ih)\\,{0})\\,if(gt(iw\\,ih)\\,{0}\\,-2)\\,trunc(ih/2)*2)",
                maxShortSide);

            if (mode == CompressionMode.Aggressive && probe != null && probe.Fps > 30.5)
            {
                return scaleExpr + ",fps=30";
            }
            return scaleExpr;
        }

        public static string BuildFfmpegArguments(
            string inputPath,
            string outputPath,
            CompressionMode mode,
            VideoProbeInfo probe,
            bool forceReencodeAudio)
        {
            int crf = mode == CompressionMode.Standard ? 24 : 28;
            string vf = BuildVideoFilter(mode, probe);

            string audioArgs = "-an";
            if (probe != null && probe.HasAudio)
            {
                if (!forceReencodeAudio && IsAudioCodecMp4Compatible(probe.AudioCodec))
                {
                    audioArgs = "-c:a copy";
                }
                else
                {
                    audioArgs = "-c:a aac -b:a 192k";
                }
            }
            else if (probe == null)
            {
                // Sem probe disponível, tenta copiar ou reencodar se forçado
                audioArgs = forceReencodeAudio ? "-c:a aac -b:a 192k" : "-c:a copy";
            }

            return string.Format(
                "-hide_banner -loglevel error -progress pipe:1 -nostats -y -i \"{0}\" -map 0:v:0 -map 0:a:0? -map_metadata 0 -vf \"{1}\" -c:v libx264 -preset medium -crf {2} -pix_fmt yuv420p {3} -movflags +faststart \"{4}\"",
                inputPath,
                vf,
                crf,
                audioArgs,
                outputPath);
        }

        public static string BuildAudioFfmpegArguments(
            string inputPath,
            string outputPath,
            CompressionMode mode)
        {
            string bitrate = mode == CompressionMode.Standard ? "320k" : "128k";
            return string.Format(
                "-hide_banner -loglevel error -progress pipe:1 -nostats -y -i \"{0}\" -vn -map 0:a:0 -map_metadata 0 -c:a libmp3lame -b:a {1} -id3v2_version 3 \"{2}\"",
                inputPath,
                bitrate,
                outputPath);
        }

        public static VideoProbeInfo ProbeVideo(string ffprobePath, string inputPath, CancellationToken cancellationToken)
        {
            string args = string.Format(
                "-v error -print_format flat -show_entries format=duration:stream=codec_type,codec_name,width,height,r_frame_rate,avg_frame_rate \"{0}\"",
                inputPath);

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ffprobePath;
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();

            using (Process proc = new Process())
            {
                proc.StartInfo = psi;
                proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (stdout)
                        {
                            stdout.AppendLine(e.Data);
                        }
                    }
                };
                proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (stderr)
                        {
                            if (stderr.Length < 8192)
                            {
                                stderr.AppendLine(e.Data);
                            }
                        }
                    }
                };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                while (!proc.WaitForExit(100))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        KillProcessSafe(proc);
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                }
                proc.WaitForExit();

                if (proc.ExitCode != 0)
                {
                    return null;
                }
            }

            return ParseFfprobeFlatOutput(stdout.ToString());
        }

        public static CompressionResult CompressSingle(
            FfmpegLocation ffmpeg,
            CompressionJob job,
            CompressionMode mode,
            int jobIndex,
            int totalJobs,
            Action<CompressionProgress> onProgress,
            CancellationToken cancellationToken)
        {
            CompressionResult result = new CompressionResult();
            result.InputPath = job.InputPath;
            result.OriginalBytes = job.OriginalBytes;

            if (!File.Exists(job.InputPath))
            {
                result.ErrorMessage = "Arquivo original não encontrado.";
                return result;
            }

            string outputPath = BuildUniqueOutputPath(job.InputPath, mode);
            result.OutputPath = outputPath;

            VideoProbeInfo probe = null;
            try
            {
                probe = ProbeVideo(ffmpeg.FfprobePath, job.InputPath, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                result.Canceled = true;
                return result;
            }
            catch
            {
                probe = null;
            }

            bool willCopyAudio = (probe == null) || (probe.HasAudio && IsAudioCodecMp4Compatible(probe.AudioCodec));
            bool hasAudio = (probe == null) || probe.HasAudio;
            bool forceReencodeAudio = hasAudio && !willCopyAudio;

            Stopwatch sw = Stopwatch.StartNew();
            string errorText;
            bool canceled;
            int exitCode = RunFfmpegPass(
                ffmpeg.FfmpegPath,
                job,
                outputPath,
                mode,
                probe,
                forceReencodeAudio,
                jobIndex,
                totalJobs,
                sw,
                onProgress,
                cancellationToken,
                out errorText,
                out canceled);

            // Se falhou ao copiar o áudio (ex.: stream ADTS ou codec raro incompatível com MP4), tenta reencodar áudio para AAC 192k
            if (!canceled && exitCode != 0 && hasAudio && !forceReencodeAudio)
            {
                DeleteFileSafe(outputPath);
                forceReencodeAudio = true;

                if (onProgress != null)
                {
                    CompressionProgress retryProgress = new CompressionProgress();
                    retryProgress.JobIndex = jobIndex;
                    retryProgress.TotalJobs = totalJobs;
                    retryProgress.CurrentFileName = Path.GetFileName(job.InputPath);
                    retryProgress.Percent = 0;
                    retryProgress.Elapsed = sw.Elapsed;
                    retryProgress.StatusText = "Áudio original incompatível com MP4 — convertendo áudio para AAC 192 kbps...";
                    onProgress(retryProgress);
                }

                exitCode = RunFfmpegPass(
                    ffmpeg.FfmpegPath,
                    job,
                    outputPath,
                    mode,
                    probe,
                    true,
                    jobIndex,
                    totalJobs,
                    sw,
                    onProgress,
                    cancellationToken,
                    out errorText,
                    out canceled);
            }

            if (canceled)
            {
                DeleteFileSafe(outputPath);
                result.Canceled = true;
                return result;
            }

            if (exitCode != 0 || !File.Exists(outputPath))
            {
                DeleteFileSafe(outputPath);
                result.ErrorMessage = string.IsNullOrEmpty(errorText)
                    ? string.Format("O FFmpeg terminou com erro (código {0}).", exitCode)
                    : errorText.Trim();
                return result;
            }

            PreserveTimestampsSafe(job.InputPath, outputPath);

            try
            {
                FileInfo outInfo = new FileInfo(outputPath);
                result.OutputBytes = outInfo.Length;
            }
            catch
            {
                result.OutputBytes = 0;
            }

            result.AudioReencoded = forceReencodeAudio;
            result.Success = true;
            return result;
        }

        public static CompressionResult ConvertWavToMp3Single(
            FfmpegLocation ffmpeg,
            CompressionJob job,
            CompressionMode mode,
            int jobIndex,
            int totalJobs,
            Action<CompressionProgress> onProgress,
            CancellationToken cancellationToken)
        {
            CompressionResult result = new CompressionResult();
            result.InputPath = job.InputPath;
            result.OriginalBytes = job.OriginalBytes;

            if (!File.Exists(job.InputPath))
            {
                result.ErrorMessage = "Arquivo original não encontrado.";
                return result;
            }

            string outputPath = BuildUniqueAudioOutputPath(job.InputPath);
            result.OutputPath = outputPath;

            VideoProbeInfo probe = null;
            try
            {
                probe = ProbeVideo(ffmpeg.FfprobePath, job.InputPath, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                result.Canceled = true;
                return result;
            }
            catch
            {
                probe = null;
            }

            string args = BuildAudioFfmpegArguments(job.InputPath, outputPath, mode);
            double durationSeconds = (probe != null && probe.DurationSeconds > 0) ? probe.DurationSeconds : 0;

            Stopwatch sw = Stopwatch.StartNew();
            string errorText;
            bool canceled;
            int exitCode = RunFfmpegArgs(
                ffmpeg.FfmpegPath,
                args,
                Path.GetFileName(job.InputPath),
                durationSeconds,
                jobIndex,
                totalJobs,
                sw,
                onProgress,
                cancellationToken,
                out errorText,
                out canceled);

            if (canceled)
            {
                DeleteFileSafe(outputPath);
                result.Canceled = true;
                return result;
            }

            if (exitCode != 0 || !File.Exists(outputPath))
            {
                DeleteFileSafe(outputPath);
                result.ErrorMessage = string.IsNullOrEmpty(errorText)
                    ? string.Format("O FFmpeg terminou com erro (código {0}).", exitCode)
                    : errorText.Trim();
                return result;
            }

            PreserveTimestampsSafe(job.InputPath, outputPath);

            try
            {
                FileInfo outInfo = new FileInfo(outputPath);
                result.OutputBytes = outInfo.Length;
            }
            catch
            {
                result.OutputBytes = 0;
            }

            result.Success = true;
            return result;
        }

        private static int RunFfmpegPass(
            string ffmpegPath,
            CompressionJob job,
            string outputPath,
            CompressionMode mode,
            VideoProbeInfo probe,
            bool forceReencodeAudio,
            int jobIndex,
            int totalJobs,
            Stopwatch sw,
            Action<CompressionProgress> onProgress,
            CancellationToken cancellationToken,
            out string errorOutput,
            out bool canceled)
        {
            string args = BuildFfmpegArguments(job.InputPath, outputPath, mode, probe, forceReencodeAudio);
            double durationSeconds = (probe != null && probe.DurationSeconds > 0) ? probe.DurationSeconds : 0;
            string fileName = Path.GetFileName(job.InputPath);

            return RunFfmpegArgs(
                ffmpegPath,
                args,
                fileName,
                durationSeconds,
                jobIndex,
                totalJobs,
                sw,
                onProgress,
                cancellationToken,
                out errorOutput,
                out canceled);
        }

        private static int RunFfmpegArgs(
            string ffmpegPath,
            string args,
            string fileName,
            double durationSeconds,
            int jobIndex,
            int totalJobs,
            Stopwatch sw,
            Action<CompressionProgress> onProgress,
            CancellationToken cancellationToken,
            out string errorOutput,
            out bool canceled)
        {
            canceled = false;

            ProcessStartInfo psi = new ProcessStartInfo();
            psi.FileName = ffmpegPath;
            psi.Arguments = args;
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;

            StringBuilder stderr = new StringBuilder();
            DateTime lastReport = DateTime.MinValue;
            double lastPercent = -1;

            using (Process proc = new Process())
            {
                proc.StartInfo = psi;

                proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (string.IsNullOrEmpty(e.Data))
                    {
                        return;
                    }

                    string line = e.Data.Trim();
                    double currentSeconds = -1;

                    if (line.StartsWith("out_time_us=", StringComparison.Ordinal))
                    {
                        long us;
                        if (long.TryParse(line.Substring("out_time_us=".Length), out us) && us >= 0)
                        {
                            currentSeconds = us / 1000000.0;
                        }
                    }
                    else if (line.StartsWith("out_time_ms=", StringComparison.Ordinal))
                    {
                        // No FFmpeg, out_time_ms também é reportado em microssegundos.
                        long us;
                        if (long.TryParse(line.Substring("out_time_ms=".Length), out us) && us >= 0)
                        {
                            currentSeconds = us / 1000000.0;
                        }
                    }
                    else if (line == "progress=end")
                    {
                        if (onProgress != null)
                        {
                            CompressionProgress doneP = new CompressionProgress();
                            doneP.JobIndex = jobIndex;
                            doneP.TotalJobs = totalJobs;
                            doneP.CurrentFileName = fileName;
                            doneP.Percent = 100.0;
                            doneP.Elapsed = sw.Elapsed;
                            doneP.EstimatedRemaining = TimeSpan.Zero;
                            doneP.StatusText = "Finalizando arquivo...";
                            onProgress(doneP);
                        }
                        return;
                    }

                    if (currentSeconds < 0 || onProgress == null)
                    {
                        return;
                    }

                    DateTime now = DateTime.UtcNow;
                    double percent = 0;
                    TimeSpan? eta = null;

                    if (durationSeconds > 0)
                    {
                        percent = (currentSeconds / durationSeconds) * 100.0;
                        if (percent > 99.5)
                        {
                            percent = 99.5;
                        }
                        if (percent < 0)
                        {
                            percent = 0;
                        }

                        if (currentSeconds > 1.0 && sw.Elapsed.TotalSeconds > 1.5 && percent > 1.0)
                        {
                            double remainingSec = sw.Elapsed.TotalSeconds * ((100.0 - percent) / percent);
                            if (remainingSec >= 0 && remainingSec < 864000)
                            {
                                eta = TimeSpan.FromSeconds(remainingSec);
                            }
                        }
                    }

                    if ((now - lastReport).TotalMilliseconds >= 180 || Math.Abs(percent - lastPercent) >= 1.0)
                    {
                        lastReport = now;
                        lastPercent = percent;

                        CompressionProgress p = new CompressionProgress();
                        p.JobIndex = jobIndex;
                        p.TotalJobs = totalJobs;
                        p.CurrentFileName = fileName;
                        p.Percent = percent;
                        p.IsIndeterminate = (durationSeconds <= 0);
                        p.Elapsed = sw.Elapsed;
                        p.EstimatedRemaining = eta;
                        p.StatusText = durationSeconds > 0
                            ? string.Format("Convertendo... {0:0}%", percent)
                            : string.Format("Convertendo... ({0})", FormatHelper.FormatDuration(TimeSpan.FromSeconds(currentSeconds)));
                        onProgress(p);
                    }
                };

                proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        lock (stderr)
                        {
                            if (stderr.Length < 16384)
                            {
                                stderr.AppendLine(e.Data);
                            }
                        }
                    }
                };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                while (!proc.WaitForExit(100))
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        canceled = true;
                        KillProcessSafe(proc);
                        try
                        {
                            proc.WaitForExit(2000);
                        }
                        catch
                        {
                        }
                        break;
                    }
                }

                if (!canceled)
                {
                    proc.WaitForExit();
                }

                lock (stderr)
                {
                    errorOutput = stderr.ToString();
                }
                return canceled ? -1 : proc.ExitCode;
            }
        }

        private static void PreserveTimestampsSafe(string sourcePath, string destPath)
        {
            try
            {
                if (File.Exists(sourcePath) && File.Exists(destPath))
                {
                    DateTime modifiedUtc = File.GetLastWriteTimeUtc(sourcePath);
                    File.SetLastWriteTimeUtc(destPath, modifiedUtc);
                }
            }
            catch
            {
                // Ignora se o sistema de arquivos não permitir ajustar a data.
            }
        }

        private static void KillProcessSafe(Process proc)
        {
            try
            {
                if (proc != null && !proc.HasExited)
                {
                    proc.Kill();
                }
            }
            catch
            {
                // Ignora se já encerrou.
            }
        }

        private static void DeleteFileSafe(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignora erro ao remover arquivo parcial.
            }
        }
    }
}
