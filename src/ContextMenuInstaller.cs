using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ReduzTamanho
{
    public static class ContextMenuInstaller
    {
        private const string VerbName = "ReduzTamanho";
        private const string MenuLabel = "Reduzir tamanho do vídeo";
        private const string MainKeyPath = @"Software\Classes\*\shell\" + VerbName;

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

        private static readonly string[] LegacyKeyPaths = new string[]
        {
            @"Software\Classes\SystemFileAssociations\video\shell\" + VerbName,
            @"Software\Classes\SystemFileAssociations\.flv\shell\" + VerbName
        };

        private const uint SHCNE_ASSOCCHANGED = 0x08000000u;
        private const uint SHCNF_IDLIST = 0x0000u;

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static string RegisteredKeyPath
        {
            get { return @"HKCU\" + MainKeyPath; }
        }

        public static string AppliesToFilter
        {
            get { return VideoAppliesTo; }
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

            using (RegistryKey verbKey = Registry.CurrentUser.CreateSubKey(MainKeyPath))
            {
                if (verbKey == null)
                {
                    throw new InvalidOperationException("Não foi possível criar a chave do registro: HKCU\\" + MainKeyPath);
                }

                verbKey.SetValue(string.Empty, MenuLabel, RegistryValueKind.String);
                verbKey.SetValue("MUIVerb", MenuLabel, RegistryValueKind.String);
                verbKey.SetValue("Icon", iconValue, RegistryValueKind.String);
                verbKey.SetValue("MultiSelectModel", "Player", RegistryValueKind.String);
                verbKey.SetValue("AppliesTo", VideoAppliesTo, RegistryValueKind.String);

                using (RegistryKey commandKey = verbKey.CreateSubKey("command"))
                {
                    if (commandKey == null)
                    {
                        throw new InvalidOperationException("Não foi possível criar a subchave command em: HKCU\\" + MainKeyPath);
                    }
                    commandKey.SetValue(string.Empty, commandValue, RegistryValueKind.String);
                }
            }

            NotifyShellChanged();
        }

        public static void Uninstall()
        {
            DeleteKeyTreeSafe(MainKeyPath);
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

            using (RegistryKey verbKey = Registry.CurrentUser.OpenSubKey(MainKeyPath, false))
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
