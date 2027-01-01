using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ReduzTamanho
{
    public class FfmpegLocation
    {
        public string FfmpegPath { get; set; }
        public string FfprobePath { get; set; }
        public string SourceLabel { get; set; }

        public bool IsValid
        {
            get
            {
                return !string.IsNullOrEmpty(FfmpegPath) && File.Exists(FfmpegPath) &&
                       !string.IsNullOrEmpty(FfprobePath) && File.Exists(FfprobePath);
            }
        }
    }

    public class DownloadProgressInfo
    {
        public string Stage { get; set; }
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public int Percent { get; set; }
    }

    public static class FfmpegManager
    {
        private static readonly string[] DownloadUrls = new string[]
        {
            "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip",
            "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/ffmpeg-master-latest-win64-gpl.zip"
        };

        public static string LocalAppFfmpegDir
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(localAppData, "ReduzTamanho", "ffmpeg");
            }
        }

        public static string PortableFfmpegDir
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg");
            }
        }

        public static FfmpegLocation Find()
        {
            // 1. Pasta portátil "ffmpeg" ao lado do executável
            string portableDir = PortableFfmpegDir;
            FfmpegLocation portable = CheckDirectory(portableDir, "Pasta portátil (ao lado do programa)");
            if (portable != null)
            {
                return portable;
            }

            // 2. Pasta local do usuário (%LOCALAPPDATA%\ReduzTamanho\ffmpeg)
            string localDir = LocalAppFfmpegDir;
            FfmpegLocation local = CheckDirectory(localDir, "Instalado localmente (offline)");
            if (local != null)
            {
                return local;
            }

            // 3. PATH do sistema
            string ffmpegInPath = FindInPath("ffmpeg.exe");
            string ffprobeInPath = FindInPath("ffprobe.exe");
            if (!string.IsNullOrEmpty(ffmpegInPath) && !string.IsNullOrEmpty(ffprobeInPath))
            {
                FfmpegLocation pathLoc = new FfmpegLocation();
                pathLoc.FfmpegPath = ffmpegInPath;
                pathLoc.FfprobePath = ffprobeInPath;
                pathLoc.SourceLabel = "PATH do sistema";
                return pathLoc;
            }

            return null;
        }

        private static FfmpegLocation CheckDirectory(string dir, string label)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                return null;
            }

            string ffmpeg = Path.Combine(dir, "ffmpeg.exe");
            string ffprobe = Path.Combine(dir, "ffprobe.exe");
            if (File.Exists(ffmpeg) && File.Exists(ffprobe))
            {
                FfmpegLocation loc = new FfmpegLocation();
                loc.FfmpegPath = ffmpeg;
                loc.FfprobePath = ffprobe;
                loc.SourceLabel = label;
                return loc;
            }

            return null;
        }

        private static string FindInPath(string fileName)
        {
            string pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrEmpty(pathEnv))
            {
                return null;
            }

            string[] parts = pathEnv.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                try
                {
                    string dir = parts[i].Trim().Trim('"');
                    if (string.IsNullOrEmpty(dir))
                    {
                        continue;
                    }
                    string candidate = Path.Combine(dir, fileName);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // Ignora entradas inválidas no PATH.
                }
            }
            return null;
        }

        public static void EnsureTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol =
                    (SecurityProtocolType)3072 |
                    (SecurityProtocolType)768 |
                    SecurityProtocolType.Tls;
            }
            catch
            {
                // Ignora se o ambiente já impor TLS mais novo.
            }
        }

        public static async Task<FfmpegLocation> DownloadAndInstallAsync(
            IProgress<DownloadProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            EnsureTls12();

            string targetDir = LocalAppFfmpegDir;
            Directory.CreateDirectory(targetDir);

            string tempZip = Path.Combine(
                targetDir,
                string.Format("ffmpeg_download_{0}.tmp.zip", Guid.NewGuid().ToString("N")));

            Exception lastDownloadError = null;
            bool downloaded = false;

            try
            {
                for (int i = 0; i < DownloadUrls.Length; i++)
                {
                    string url = DownloadUrls[i];
                    try
                    {
                        DeleteFileSafe(tempZip);

                        if (progress != null)
                        {
                            DownloadProgressInfo info = new DownloadProgressInfo();
                            info.Stage = i == 0
                                ? "Baixando FFmpeg..."
                                : "Tentando servidor alternativo para baixar FFmpeg...";
                            info.Percent = 0;
                            progress.Report(info);
                        }

                        await DownloadFileAsync(url, tempZip, progress, cancellationToken).ConfigureAwait(false);
                        cancellationToken.ThrowIfCancellationRequested();
                        downloaded = true;
                        break;
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        DeleteFileSafe(tempZip);
                        lastDownloadError = ex;
                    }
                }

                if (!downloaded)
                {
                    if (lastDownloadError != null)
                    {
                        throw new InvalidOperationException(
                            "Não foi possível baixar o FFmpeg automaticamente. Verifique sua conexão com a internet e tente novamente.\n\nDetalhes: " + lastDownloadError.Message,
                            lastDownloadError);
                    }
                    throw new InvalidOperationException("Não foi possível baixar o FFmpeg automaticamente.");
                }

                if (progress != null)
                {
                    DownloadProgressInfo extractInfo = new DownloadProgressInfo();
                    extractInfo.Stage = "Extraindo ffmpeg.exe e ffprobe.exe...";
                    extractInfo.Percent = 100;
                    progress.Report(extractInfo);
                }

                try
                {
                    ExtractBinaries(tempZip, targetDir, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (UnauthorizedAccessException ex)
                {
                    throw new InvalidOperationException(
                        "Não foi possível instalar o FFmpeg porque o arquivo atual está em uso ou bloqueado. Feche outras conversões em andamento e tente novamente.\n\nDetalhes: " + ex.Message,
                        ex);
                }
                catch (IOException ex)
                {
                    throw new InvalidOperationException(
                        "Não foi possível extrair o FFmpeg (verifique se há espaço em disco ou se outra conversão está usando o FFmpeg).\n\nDetalhes: " + ex.Message,
                        ex);
                }

                FfmpegLocation installed = CheckDirectory(targetDir, "Instalado localmente (offline)");
                if (installed == null)
                {
                    throw new InvalidOperationException("O pacote baixado não continha ffmpeg.exe e ffprobe.exe.");
                }
                return installed;
            }
            finally
            {
                DeleteFileSafe(tempZip);
            }
        }

        private static async Task DownloadFileAsync(
            string url,
            string destinationPath,
            IProgress<DownloadProgressInfo> progress,
            CancellationToken cancellationToken)
        {
            HttpClientHandler handler = new HttpClientHandler();
            handler.AllowAutoRedirect = true;
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            using (HttpClient client = new HttpClient(handler))
            {
                client.Timeout = TimeSpan.FromMinutes(15);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ReduzTamanho/" + AppInfo.NumericVersion);

                using (HttpResponseMessage response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();

                    long totalBytes = -1;
                    if (response.Content.Headers.ContentLength.HasValue)
                    {
                        totalBytes = response.Content.Headers.ContentLength.Value;
                    }

                    using (Stream networkStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (FileStream fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        byte[] buffer = new byte[81920];
                        long totalRead = 0;
                        int lastPercent = -1;
                        DateTime lastReport = DateTime.MinValue;

                        while (true)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            int bytesRead = await networkStream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
                            if (bytesRead == 0)
                            {
                                break;
                            }

                            await fileStream.WriteAsync(buffer, 0, bytesRead, cancellationToken).ConfigureAwait(false);
                            totalRead += bytesRead;

                            DateTime now = DateTime.UtcNow;
                            int percent = totalBytes > 0 ? (int)((totalRead * 100L) / totalBytes) : 0;
                            if (percent > 100)
                            {
                                percent = 100;
                            }

                            if (progress != null && (percent != lastPercent || (now - lastReport).TotalMilliseconds >= 250))
                            {
                                lastPercent = percent;
                                lastReport = now;

                                DownloadProgressInfo info = new DownloadProgressInfo();
                                info.BytesReceived = totalRead;
                                info.TotalBytes = totalBytes;
                                info.Percent = percent;
                                if (totalBytes > 0)
                                {
                                    info.Stage = string.Format("Baixando FFmpeg... {0} / {1} ({2}%)",
                                        FormatHelper.FormatBytes(totalRead),
                                        FormatHelper.FormatBytes(totalBytes),
                                        percent);
                                }
                                else
                                {
                                    info.Stage = string.Format("Baixando FFmpeg... {0}", FormatHelper.FormatBytes(totalRead));
                                }
                                progress.Report(info);
                            }
                        }
                    }
                }
            }
        }

        private static void ExtractBinaries(string zipPath, string targetDir, CancellationToken cancellationToken)
        {
            string ffmpegTmp = Path.Combine(targetDir, "ffmpeg.exe.tmp");
            string ffprobeTmp = Path.Combine(targetDir, "ffprobe.exe.tmp");
            string ffmpegFinal = Path.Combine(targetDir, "ffmpeg.exe");
            string ffprobeFinal = Path.Combine(targetDir, "ffprobe.exe");

            DeleteFileSafe(ffmpegTmp);
            DeleteFileSafe(ffprobeTmp);

            bool foundFfmpeg = false;
            bool foundFfprobe = false;

            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                for (int i = 0; i < archive.Entries.Count; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ZipArchiveEntry entry = archive.Entries[i];
                    string entryName = entry.Name;

                    if (!foundFfmpeg && string.Equals(entryName, "ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(ffmpegTmp, true);
                        foundFfmpeg = true;
                    }
                    else if (!foundFfprobe && string.Equals(entryName, "ffprobe.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        entry.ExtractToFile(ffprobeTmp, true);
                        foundFfprobe = true;
                    }

                    if (foundFfmpeg && foundFfprobe)
                    {
                        break;
                    }
                }
            }

            if (!foundFfmpeg || !foundFfprobe)
            {
                DeleteFileSafe(ffmpegTmp);
                DeleteFileSafe(ffprobeTmp);
                throw new InvalidOperationException("Arquivos ffmpeg.exe e/ou ffprobe.exe não foram encontrados no arquivo baixado.");
            }

            ReplaceFile(ffmpegTmp, ffmpegFinal);
            ReplaceFile(ffprobeTmp, ffprobeFinal);
        }

        private static void ReplaceFile(string tempPath, string finalPath)
        {
            if (File.Exists(finalPath))
            {
                File.Delete(finalPath);
            }
            File.Move(tempPath, finalPath);
        }

        private static void DeleteFileSafe(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
                // Ignora erro ao remover arquivo temporário.
            }
        }
    }
}
