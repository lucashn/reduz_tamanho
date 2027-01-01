using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ReduzTamanho
{
    internal static class Program
    {
        private const string VideoMutexName = @"Local\ReduzTamanho_Video_v1";
        private const string VideoPipeName = "ReduzTamanho_VideoPipe_v1";

        private const string AudioMutexName = @"Local\ReduzTamanho_Audio_v1";
        private const string AudioPipeName = "ReduzTamanho_AudioPipe_v1";

        [STAThread]
        private static int Main(string[] args)
        {
            FfmpegManager.EnsureTls12();

            // Comandos de linha de comando úteis para instalação/verificação
            if (args != null && args.Length == 1)
            {
                string cmd = args[0].Trim();
                if (string.Equals(cmd, "--install", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        ContextMenuInstaller.Install(Application.ExecutablePath);
                        Console.WriteLine("INSTALLED: " + Application.ExecutablePath);
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("ERROR: " + ex.Message);
                        return 1;
                    }
                }
                if (string.Equals(cmd, "--uninstall", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        ContextMenuInstaller.Uninstall();
                        Console.WriteLine("UNINSTALLED");
                        return 0;
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine("ERROR: " + ex.Message);
                        return 1;
                    }
                }
                if (string.Equals(cmd, "--version", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(cmd, "-v", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("ReduzTamanho " + AppInfo.Version);
                    return 0;
                }
                if (string.Equals(cmd, "--status", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("VERSION: " + AppInfo.Version);
                    string registered;
                    InstallStatus status = ContextMenuInstaller.GetStatus(Application.ExecutablePath, out registered);
                    Console.WriteLine("MENU_STATUS: " + status.ToString());
                    if (!string.IsNullOrEmpty(registered))
                    {
                        Console.WriteLine("MENU_PATH: " + registered);
                    }
                    FfmpegLocation loc = FfmpegManager.Find();
                    if (loc != null && loc.IsValid)
                    {
                        Console.WriteLine("FFMPEG_STATUS: FOUND");
                        Console.WriteLine("FFMPEG_PATH: " + loc.FfmpegPath);
                        Console.WriteLine("FFMPEG_SOURCE: " + loc.SourceLabel);
                    }
                    else
                    {
                        Console.WriteLine("FFMPEG_STATUS: NOT_FOUND");
                    }
                    return 0;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            List<string> fileArgs = CollectExistingFiles(args);

            // Sem arquivos: abre o painel de configuração (instalar/remover menu e baixar FFmpeg)
            if (fileArgs.Count == 0)
            {
                Application.Run(new SetupForm());
                return 0;
            }

            JobKind kind = DetectJobKind(fileArgs);
            string mutexName = kind == JobKind.WavToMp3 ? AudioMutexName : VideoMutexName;
            string pipeName = kind == JobKind.WavToMp3 ? AudioPipeName : VideoPipeName;

            // Coordenação de instância única para agrupar múltiplos arquivos selecionados no Explorer
            bool createdNew;
            using (Mutex mutex = new Mutex(true, mutexName, out createdNew))
            {
                if (!createdNew)
                {
                    bool forwarded = SendFilesToPrimaryInstance(pipeName, fileArgs);
                    if (forwarded)
                    {
                        return 0;
                    }
                    // Se não conseguiu conectar (ex.: instância anterior fechando), abre normalmente
                }

                // Atualiza o caminho no registro apenas na instância primária (evita concorrência na seleção múltipla)
                ContextMenuInstaller.EnsureCurrentPathIfInstalled(Application.ExecutablePath);

                CompressForm form = new CompressForm(fileArgs, kind);
                // Garante criação do handle antes de aceitar mensagens do pipe
                IntPtr ensureHandle = form.Handle;
                if (ensureHandle == IntPtr.Zero)
                {
                    form.CreateControl();
                }

                CancellationTokenSource pipeCts = new CancellationTokenSource();

                Thread pipeThread = new Thread(delegate()
                {
                    RunPipeServer(pipeName, form, pipeCts.Token);
                });
                pipeThread.IsBackground = true;
                pipeThread.Start();

                try
                {
                    Application.Run(form);
                }
                finally
                {
                    pipeCts.Cancel();
                    TriggerPipeShutdown(pipeName);
                }
            }

            return 0;
        }

        public static JobKind DetectJobKind(IList<string> files)
        {
            if (files != null && files.Count > 0 && FormatHelper.IsWavFile(files[0]))
            {
                return JobKind.WavToMp3;
            }
            return JobKind.VideoCompress;
        }

        private static List<string> CollectExistingFiles(string[] args)
        {
            List<string> files = new List<string>();
            if (args == null)
            {
                return files;
            }

            for (int i = 0; i < args.Length; i++)
            {
                string raw = args[i];
                if (string.IsNullOrEmpty(raw))
                {
                    continue;
                }
                string trimmed = raw.Trim().Trim('"');
                if (trimmed.StartsWith("--"))
                {
                    continue;
                }
                try
                {
                    string full = Path.GetFullPath(trimmed);
                    if (File.Exists(full))
                    {
                        files.Add(full);
                    }
                }
                catch
                {
                    // Ignora argumentos que não são caminhos válidos.
                }
            }

            return files;
        }

        private static bool SendFilesToPrimaryInstance(string pipeName, List<string> files)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(3);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out))
                    {
                        client.Connect(250);
                        using (StreamWriter writer = new StreamWriter(client, new UTF8Encoding(false)))
                        {
                            for (int i = 0; i < files.Count; i++)
                            {
                                writer.WriteLine(files[i]);
                            }
                            writer.Flush();
                        }
                        return true;
                    }
                }
                catch
                {
                    Thread.Sleep(50);
                }
            }
            return false;
        }

        private static void TriggerPipeShutdown(string pipeName)
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipeName, PipeDirection.Out))
                {
                    client.Connect(100);
                }
            }
            catch
            {
                // Ignora se o servidor já parou.
            }
        }

        private static void RunPipeServer(string pipeName, CompressForm form, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using (NamedPipeServerStream server = new NamedPipeServerStream(
                        pipeName,
                        PipeDirection.In,
                        NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte))
                    {
                        server.WaitForConnection();
                        if (token.IsCancellationRequested)
                        {
                            break;
                        }

                        List<string> received = new List<string>();
                        using (StreamReader reader = new StreamReader(server, Encoding.UTF8))
                        {
                            string line;
                            while ((line = reader.ReadLine()) != null)
                            {
                                if (!string.IsNullOrEmpty(line))
                                {
                                    received.Add(line);
                                }
                            }
                        }

                        if (received.Count > 0 && !form.IsDisposed)
                        {
                            form.ReceiveExternalFiles(received);
                        }
                    }
                }
                catch
                {
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                    Thread.Sleep(100);
                }
            }
        }
    }
}
