using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ReduzTamanho
{
    public static class ContextMenuInstaller
    {
        private const string VideoVerbName = "ReduzTamanho";
        private const string VideoMenuLabel = "Reduzir tamanho do vídeo";
        private const string VideoKeyPath = @"Software\Classes\*\shell\" + VideoVerbName;

        private const string WavVerbName = "ReduzTamanhoWav";
        private const string WavMenuLabel = "Converter WAV para MP3";
        private const string WavKeyPath = @"Software\Classes\*\shell\" + WavVerbName;

        private const string VideoAppliesTo =
            "System.FileExtension:=.mp4 OR " +
            "System.FileExtension:=.mov OR " +
            "System.FileExtension:=.mkv OR " +
            "System.FileExtension:=.avi OR " +
            "System.FileExtension:=.wmv OR " +
            "System.FileExtension:=.webm OR " +
            "System.FileExtension:=.m4v OR " +
            "System.FileExtension:=.3gp OR " +
            "System.FileExtension:=.3g2 OR " +
            "System.FileExtension:=.mts OR " +
            "System.FileExtension:=.m2ts OR " +
            "System.FileExtension:=.ts OR " +
            "System.FileExtension:=.flv OR " +
            "System.FileExtension:=.mpg OR " +
            "System.FileExtension:=.mpeg OR " +
            "System.FileExtension:=.vob OR " +
            "System.FileExtension:=.ogv";

        private const string WavAppliesTo = "System.FileExtension:=.wav";

        private static readonly string[] LegacyKeyPaths = new string[]
        {
            @"Software\Classes\SystemFileAssociations\video\shell\" + VideoVerbName,
            @"Software\Classes\SystemFileAssociations\.flv\shell\" + VideoVerbName
        };

        private const uint SHCNE_ASSOCCHANGED = 0x08000000u;
        private const uint SHCNF_IDLIST = 0x0000u;

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static string RegisteredKeyPath
        {
            get { return @"HKCU\" + VideoKeyPath; }
        }

        public static string RegisteredWavKeyPath
        {
            get { return @"HKCU\" + WavKeyPath; }
        }

        public static string AppliesToFilter
        {
            get { return VideoAppliesTo; }
        }

        public static string WavAppliesToFilter
        {
            get { return WavAppliesTo; }
        }

        public static void Install(string exePath)
        {
            if (string.IsNullOrEmpty(exePath))
            {
                throw new ArgumentException("Caminho do executável inválido.", "exePath");
            }

            string fullExePath = Path.GetFullPath(exePath);
            string commandValue = string.Format("\"{0}\" \"%1\"", fullExePath);
            string iconValue = string.Format("{0},0", fullExePath);

            RemoveLegacyKeys();

            InstallVerb(VideoKeyPath, VideoMenuLabel, iconValue, VideoAppliesTo, commandValue);
            InstallVerb(WavKeyPath, WavMenuLabel, iconValue, WavAppliesTo, commandValue);

            NotifyShellChanged();
        }

        private static void InstallVerb(
            string keyPath,
            string menuLabel,
            string iconValue,
            string appliesTo,
            string commandValue)
        {
            using (RegistryKey verbKey = Registry.CurrentUser.CreateSubKey(keyPath))
            {
                if (verbKey == null)
                {
                    throw new InvalidOperationException("Não foi possível criar a chave do registro: HKCU\\" + keyPath);
                }

                verbKey.SetValue(string.Empty, menuLabel, RegistryValueKind.String);
                verbKey.SetValue("MUIVerb", menuLabel, RegistryValueKind.String);
                verbKey.SetValue("Icon", iconValue, RegistryValueKind.String);
                verbKey.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                verbKey.SetValue("AppliesTo", appliesTo, RegistryValueKind.String);

                using (RegistryKey commandKey = verbKey.CreateSubKey("command"))
                {
                    if (commandKey == null)
                    {
                        throw new InvalidOperationException("Não foi possível criar a subchave command em: HKCU\\" + keyPath);
                    }
                    commandKey.SetValue(string.Empty, commandValue, RegistryValueKind.String);
                }
            }
        }

        public static void Uninstall()
        {
            DeleteKeyTreeSafe(VideoKeyPath);
            DeleteKeyTreeSafe(WavKeyPath);
            RemoveLegacyKeys();
            NotifyShellChanged();
        }

        public static InstallStatus GetStatus(string currentExePath, out string registeredExePath)
        {
            registeredExePath = null;
            string expectedExePath = string.Empty;
            if (!string.IsNullOrEmpty(currentExePath))
            {
                expectedExePath = Path.GetFullPath(currentExePath);
            }

            string videoPath;
            InstallStatus videoStatus = GetVerbStatus(VideoKeyPath, expectedExePath, out videoPath);

            string wavPath;
            InstallStatus wavStatus = GetVerbStatus(WavKeyPath, expectedExePath, out wavPath);

            registeredExePath = !string.IsNullOrEmpty(videoPath) ? videoPath : wavPath;

            if (videoStatus == InstallStatus.NotInstalled && wavStatus == InstallStatus.NotInstalled)
            {
                return InstallStatus.NotInstalled;
            }

            if (videoStatus == InstallStatus.InstalledCurrentPath && wavStatus == InstallStatus.InstalledCurrentPath)
            {
                return InstallStatus.InstalledCurrentPath;
            }

            return InstallStatus.InstalledOtherPath;
        }

        private static InstallStatus GetVerbStatus(string keyPath, string expectedExePath, out string registeredExePath)
        {
            registeredExePath = null;
            using (RegistryKey verbKey = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                if (verbKey == null)
                {
                    return InstallStatus.NotInstalled;
                }

                string appliesTo = verbKey.GetValue("AppliesTo") as string;
                using (RegistryKey commandKey = verbKey.OpenSubKey("command", false))
                {
                    if (commandKey == null)
                    {
                        return InstallStatus.NotInstalled;
                    }

                    string raw = commandKey.GetValue(string.Empty) as string;
                    string parsed = ExtractExePathFromCommand(raw);
                    if (string.IsNullOrEmpty(parsed))
                    {
                        return InstallStatus.NotInstalled;
                    }

                    registeredExePath = parsed;

                    bool pathMatches = false;
                    try
                    {
                        pathMatches = string.Equals(Path.GetFullPath(parsed), expectedExePath, StringComparison.OrdinalIgnoreCase);
                    }
                    catch
                    {
                        pathMatches = false;
                    }

                    if (pathMatches && !string.IsNullOrEmpty(appliesTo))
                    {
                        return InstallStatus.InstalledCurrentPath;
                    }

                    return InstallStatus.InstalledOtherPath;
                }
            }
        }

        public static void EnsureCurrentPathIfInstalled(string currentExePath)
        {
            string registered;
            InstallStatus status = GetStatus(currentExePath, out registered);
            if (status == InstallStatus.InstalledOtherPath)
            {
                try
                {
                    Install(currentExePath);
                }
                catch
                {
                    // Não interrompe a conversão se não conseguir atualizar.
                }
            }
        }

        private static void RemoveLegacyKeys()
        {
            for (int i = 0; i < LegacyKeyPaths.Length; i++)
            {
                DeleteKeyTreeSafe(LegacyKeyPaths[i]);
            }
        }

        private static void DeleteKeyTreeSafe(string subKeyPath)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(subKeyPath, false);
            }
            catch
            {
                // Ignora caso a chave já não exista.
            }
        }

        private static void NotifyShellChanged()
        {
            try
            {
                SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
                // Ignora falha na notificação do Shell.
            }
        }

        private static string ExtractExePathFromCommand(string rawCommand)
        {
            if (string.IsNullOrEmpty(rawCommand))
            {
                return null;
            }

            string trimmed = rawCommand.Trim();
            if (trimmed.StartsWith("\""))
            {
                int closingQuote = trimmed.IndexOf('"', 1);
                if (closingQuote > 1)
                {
                    return trimmed.Substring(1, closingQuote - 1);
                }
            }

            int spaceIndex = trimmed.IndexOf(' ');
            if (spaceIndex > 0)
            {
                return trimmed.Substring(0, spaceIndex);
            }
            return trimmed;
        }
    }
}
