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
        private const string MutexName = @"Local\ReduzTamanho_SingleInstance_v1";
        private const string PipeName = "ReduzTamanho_Pipe_v1";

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
                if (string.Equals(cmd, "--status", StringComparison.OrdinalIgnoreCase))
                {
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

            // Atualiza silenciosamente o caminho no registro se o usuário moveu o .exe
            ContextMenuInstaller.EnsureCurrentPathIfInstalled(Application.ExecutablePath);

            // Coordenação de instância única para agrupar múltiplos arquivos selecionados no Explorer
            bool createdNew;
            using (Mutex mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    bool forwarded = SendFilesToPrimaryInstance(fileArgs);
                    if (forwarded)
                    {
                        return 0;
                    }
                    // Se não conseguiu conectar (ex.: instância anterior fechando), abre normalmente
                }

                CompressForm form = new CompressForm(fileArgs);
                CancellationTokenSource pipeCts = new CancellationTokenSource();

                Thread pipeThread = new Thread(delegate()
                {
                    RunPipeServer(form, pipeCts.Token);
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
                    TriggerPipeShutdown();
                }
            }

            return 0;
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

        private static bool SendFilesToPrimaryInstance(List<string> files)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(3);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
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

        private static void TriggerPipeShutdown()
        {
            try
            {
                using (NamedPipeClientStream client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(100);
                }
            }
            catch
            {
                // Ignora se o servidor já parou.
            }
        }

        private static void RunPipeServer(CompressForm form, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using (NamedPipeServerStream server = new NamedPipeServerStream(
                        PipeName,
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
                            form.BeginInvoke(new Action(delegate()
                            {
                                if (!form.IsDisposed)
                                {
                                    form.AddFiles(received);
                                    if (form.WindowState == FormWindowState.Minimized)
                                    {
                                        form.WindowState = FormWindowState.Normal;
                                    }
                                    form.Activate();
                                }
                            }));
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
