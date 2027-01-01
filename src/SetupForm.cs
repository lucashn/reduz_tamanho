using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ReduzTamanho
{
    public class SetupForm : Form
    {
        private static readonly Color BgColor = Color.FromArgb(245, 247, 250);
        private static readonly Color CardColor = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(218, 224, 232);
        private static readonly Color PrimaryText = Color.FromArgb(24, 32, 44);
        private static readonly Color SecondaryText = Color.FromArgb(90, 102, 120);
        private static readonly Color AccentBlue = Color.FromArgb(30, 100, 210);
        private static readonly Color AccentGreen = Color.FromArgb(22, 138, 78);
        private static readonly Color AccentOrange = Color.FromArgb(196, 118, 20);
        private static readonly Color AccentRed = Color.FromArgb(186, 52, 45);

        private Label _lblMenuStatus;
        private Label _lblMenuDetail;
        private Button _btnInstallMenu;
        private Button _btnUninstallMenu;

        private Label _lblFfmpegStatus;
        private Label _lblFfmpegDetail;
        private ProgressBar _progressDownload;
        private Label _lblDownloadStage;
        private Button _btnDownloadFfmpeg;
        private Button _btnOpenFfmpegFolder;

        private CancellationTokenSource _downloadCts;
        private bool _isDownloading;
        private bool _closeAfterCancel;

        public SetupForm()
        {
            InitializeComponents();
            UiHelpers.TryLoadAppIcon(this);
            RefreshStatus();
        }

        private void InitializeComponents()
        {
            this.SuspendLayout();

            this.Text = string.Format("ReduzTamanho {0} — Configuração", AppInfo.Version);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.ClientSize = new Size(640, 504);
            this.BackColor = BgColor;
            this.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            this.FormClosing += OnFormClosing;

            Label lblTitle = new Label();
            lblTitle.Text = "ReduzTamanho";
            lblTitle.Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold, GraphicsUnit.Point);
            lblTitle.ForeColor = PrimaryText;
            lblTitle.Location = new Point(28, 22);
            lblTitle.Size = new Size(460, 34);
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            Label lblVersion = new Label();
            lblVersion.Text = AppInfo.Version;
            lblVersion.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            lblVersion.ForeColor = SecondaryText;
            lblVersion.Location = new Point(500, 28);
            lblVersion.Size = new Size(112, 26);
            lblVersion.TextAlign = ContentAlignment.MiddleRight;

            Label lblSubtitle = new Label();
            lblSubtitle.Text =
                "Reduza vídeos e converta arquivos WAV para MP3 pelo menu de contexto, 100% offline.\n" +
                "O arquivo original nunca é alterado — sempre é criado um novo arquivo.";
            lblSubtitle.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            lblSubtitle.ForeColor = SecondaryText;
            lblSubtitle.Location = new Point(28, 60);
            lblSubtitle.Size = new Size(584, 44);
            lblSubtitle.TextAlign = ContentAlignment.TopLeft;

            // Card 1: Menu de Contexto
            Panel menuCard = UiHelpers.CreateCard(28, 120, 584, 134, CardColor, BorderColor);

            Label lblMenuTitle = new Label();
            lblMenuTitle.Text = "1. Menu de Contexto do Windows";
            lblMenuTitle.Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold, GraphicsUnit.Point);
            lblMenuTitle.ForeColor = PrimaryText;
            lblMenuTitle.Location = new Point(20, 18);
            lblMenuTitle.Size = new Size(544, 26);
            lblMenuTitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblMenuStatus = new Label();
            _lblMenuStatus.Location = new Point(20, 52);
            _lblMenuStatus.Size = new Size(356, 22);
            _lblMenuStatus.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            _lblMenuStatus.TextAlign = ContentAlignment.MiddleLeft;

            _lblMenuDetail = new Label();
            _lblMenuDetail.Location = new Point(20, 76);
            _lblMenuDetail.Size = new Size(356, 46);
            _lblMenuDetail.Font = new Font("Segoe UI", 8.75F, FontStyle.Regular, GraphicsUnit.Point);
            _lblMenuDetail.ForeColor = SecondaryText;
            _lblMenuDetail.TextAlign = ContentAlignment.TopLeft;

            _btnInstallMenu = new Button();
            _btnInstallMenu.Text = "Instalar no Menu";
            _btnInstallMenu.Location = new Point(394, 40);
            _btnInstallMenu.Size = new Size(170, 38);
            _btnInstallMenu.BackColor = AccentBlue;
            _btnInstallMenu.ForeColor = Color.White;
            _btnInstallMenu.FlatStyle = FlatStyle.Flat;
            _btnInstallMenu.FlatAppearance.BorderSize = 0;
            _btnInstallMenu.UseVisualStyleBackColor = false;
            _btnInstallMenu.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            _btnInstallMenu.TextAlign = ContentAlignment.MiddleCenter;
            _btnInstallMenu.Padding = new Padding(8, 4, 8, 4);
            _btnInstallMenu.Cursor = Cursors.Hand;
            _btnInstallMenu.Click += OnInstallMenuClick;

            _btnUninstallMenu = new Button();
            _btnUninstallMenu.Text = "Remover do Menu";
            _btnUninstallMenu.Location = new Point(394, 88);
            _btnUninstallMenu.Size = new Size(170, 32);
            _btnUninstallMenu.FlatStyle = FlatStyle.System;
            _btnUninstallMenu.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            _btnUninstallMenu.TextAlign = ContentAlignment.MiddleCenter;
            _btnUninstallMenu.Padding = new Padding(8, 2, 8, 2);
            _btnUninstallMenu.Click += OnUninstallMenuClick;

            menuCard.Controls.Add(lblMenuTitle);
            menuCard.Controls.Add(_lblMenuStatus);
            menuCard.Controls.Add(_lblMenuDetail);
            menuCard.Controls.Add(_btnInstallMenu);
            menuCard.Controls.Add(_btnUninstallMenu);

            // Card 2: FFmpeg
            Panel ffmpegCard = UiHelpers.CreateCard(28, 270, 584, 158, CardColor, BorderColor);

            Label lblFfmpegTitle = new Label();
            lblFfmpegTitle.Text = "2. FFmpeg (motor de conversão offline)";
            lblFfmpegTitle.Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold, GraphicsUnit.Point);
            lblFfmpegTitle.ForeColor = PrimaryText;
            lblFfmpegTitle.Location = new Point(20, 18);
            lblFfmpegTitle.Size = new Size(544, 26);
            lblFfmpegTitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblFfmpegStatus = new Label();
            _lblFfmpegStatus.Location = new Point(20, 52);
            _lblFfmpegStatus.Size = new Size(356, 22);
            _lblFfmpegStatus.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            _lblFfmpegStatus.TextAlign = ContentAlignment.MiddleLeft;

            _lblFfmpegDetail = new Label();
            _lblFfmpegDetail.Location = new Point(20, 76);
            _lblFfmpegDetail.Size = new Size(356, 40);
            _lblFfmpegDetail.Font = new Font("Segoe UI", 8.75F, FontStyle.Regular, GraphicsUnit.Point);
            _lblFfmpegDetail.ForeColor = SecondaryText;
            _lblFfmpegDetail.TextAlign = ContentAlignment.TopLeft;

            _btnDownloadFfmpeg = new Button();
            _btnDownloadFfmpeg.Text = "Baixar FFmpeg";
            _btnDownloadFfmpeg.Location = new Point(394, 40);
            _btnDownloadFfmpeg.Size = new Size(170, 38);
            _btnDownloadFfmpeg.BackColor = AccentGreen;
            _btnDownloadFfmpeg.ForeColor = Color.White;
            _btnDownloadFfmpeg.FlatStyle = FlatStyle.Flat;
            _btnDownloadFfmpeg.FlatAppearance.BorderSize = 0;
            _btnDownloadFfmpeg.UseVisualStyleBackColor = false;
            _btnDownloadFfmpeg.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            _btnDownloadFfmpeg.TextAlign = ContentAlignment.MiddleCenter;
            _btnDownloadFfmpeg.Padding = new Padding(8, 4, 8, 4);
            _btnDownloadFfmpeg.Cursor = Cursors.Hand;
            _btnDownloadFfmpeg.Click += OnDownloadFfmpegClick;

            _btnOpenFfmpegFolder = new Button();
            _btnOpenFfmpegFolder.Text = "Abrir pasta";
            _btnOpenFfmpegFolder.Location = new Point(394, 88);
            _btnOpenFfmpegFolder.Size = new Size(170, 32);
            _btnOpenFfmpegFolder.FlatStyle = FlatStyle.System;
            _btnOpenFfmpegFolder.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            _btnOpenFfmpegFolder.TextAlign = ContentAlignment.MiddleCenter;
            _btnOpenFfmpegFolder.Padding = new Padding(8, 2, 8, 2);
            _btnOpenFfmpegFolder.Click += OnOpenFfmpegFolderClick;

            _progressDownload = new ProgressBar();
            _progressDownload.Location = new Point(20, 118);
            _progressDownload.Size = new Size(356, 16);
            _progressDownload.Visible = false;

            _lblDownloadStage = new Label();
            _lblDownloadStage.Location = new Point(20, 136);
            _lblDownloadStage.Size = new Size(544, 18);
            _lblDownloadStage.Font = new Font("Segoe UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
            _lblDownloadStage.ForeColor = SecondaryText;
            _lblDownloadStage.TextAlign = ContentAlignment.MiddleLeft;
            _lblDownloadStage.Text = "";

            ffmpegCard.Controls.Add(lblFfmpegTitle);
            ffmpegCard.Controls.Add(_lblFfmpegStatus);
            ffmpegCard.Controls.Add(_lblFfmpegDetail);
            ffmpegCard.Controls.Add(_btnDownloadFfmpeg);
            ffmpegCard.Controls.Add(_btnOpenFfmpegFolder);
            ffmpegCard.Controls.Add(_progressDownload);
            ffmpegCard.Controls.Add(_lblDownloadStage);

            // Rodapé
            Label lblWin11Note = new Label();
            lblWin11Note.Text = "No Windows 11, clique com o botão direito em vídeos ou arquivos WAV → \"Mostrar mais opções\" (ou Shift + botão direito).";
            lblWin11Note.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            lblWin11Note.ForeColor = SecondaryText;
            lblWin11Note.Location = new Point(28, 442);
            lblWin11Note.Size = new Size(448, 46);
            lblWin11Note.TextAlign = ContentAlignment.TopLeft;

            Button btnClose = new Button();
            btnClose.Text = "Fechar";
            btnClose.Location = new Point(492, 446);
            btnClose.Size = new Size(120, 36);
            btnClose.FlatStyle = FlatStyle.System;
            btnClose.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            btnClose.TextAlign = ContentAlignment.MiddleCenter;
            btnClose.Padding = new Padding(8, 2, 8, 2);
            btnClose.Click += delegate(object s, EventArgs e) { this.Close(); };

            this.CancelButton = btnClose;

            this.Controls.Add(lblTitle);
            this.Controls.Add(lblVersion);
            this.Controls.Add(lblSubtitle);
            this.Controls.Add(menuCard);
            this.Controls.Add(ffmpegCard);
            this.Controls.Add(lblWin11Note);
            this.Controls.Add(btnClose);

            this.AutoScaleDimensions = new SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private void RefreshStatus()
        {
            string registeredPath;
            InstallStatus menuStatus = ContextMenuInstaller.GetStatus(Application.ExecutablePath, out registeredPath);

            if (menuStatus == InstallStatus.InstalledCurrentPath)
            {
                _lblMenuStatus.ForeColor = AccentGreen;
                _lblMenuStatus.Text = "● Instalado";
                _lblMenuDetail.Text = "Atalhos ativos para vídeos e arquivos WAV (não requer permissão de administrador).";
                _btnInstallMenu.Text = "Reinstalar";
                _btnUninstallMenu.Enabled = true;
            }
            else if (menuStatus == InstallStatus.InstalledOtherPath)
            {
                _lblMenuStatus.ForeColor = AccentOrange;
                _lblMenuStatus.Text = "● Atualização recomendada";
                _lblMenuDetail.Text = string.Format("Atualize para ativar vídeos e WAV no caminho atual.\nAtual: {0}",
                    UiHelpers.ShortenPathMiddle(registeredPath, 42));
                _btnInstallMenu.Text = "Atualizar atalhos";
                _btnUninstallMenu.Enabled = true;
            }
            else
            {
                _lblMenuStatus.ForeColor = AccentRed;
                _lblMenuStatus.Text = "● Não instalado";
                _lblMenuDetail.Text = "Clique em \"Instalar no Menu\" para adicionar os atalhos a vídeos e arquivos WAV.";
                _btnInstallMenu.Text = "Instalar no Menu";
                _btnUninstallMenu.Enabled = false;
            }

            FfmpegLocation ffmpeg = FfmpegManager.Find();
            if (ffmpeg != null && ffmpeg.IsValid)
            {
                _lblFfmpegStatus.ForeColor = AccentGreen;
                _lblFfmpegStatus.Text = "● Pronto para uso offline";
                string dir = Path.GetDirectoryName(ffmpeg.FfmpegPath);
                _lblFfmpegDetail.Text = string.Format("{0}\n{1}",
                    ffmpeg.SourceLabel,
                    UiHelpers.ShortenPathMiddle(dir, 46));
                _btnDownloadFfmpeg.Text = _isDownloading ? "Cancelar download" : "Baixar novamente";
                _btnOpenFfmpegFolder.Enabled = true;
            }
            else
            {
                _lblFfmpegStatus.ForeColor = AccentOrange;
                _lblFfmpegStatus.Text = "● Não instalado ainda";
                _lblFfmpegDetail.Text = "Baixe agora ou o programa fará o download automaticamente na primeira conversão.";
                _btnDownloadFfmpeg.Text = _isDownloading ? "Cancelar download" : "Baixar FFmpeg";
                _btnOpenFfmpegFolder.Enabled = Directory.Exists(FfmpegManager.LocalAppFfmpegDir);
            }
        }

        private void OnInstallMenuClick(object sender, EventArgs e)
        {
            try
            {
                ContextMenuInstaller.Install(Application.ExecutablePath);
                RefreshStatus();
                MessageBox.Show(
                    this,
                    "Atalhos \"Reduzir tamanho do vídeo\" (vídeos) e \"Converter WAV para MP3\" (.wav) instalados no menu de contexto com sucesso!\n\nNo Windows 11, clique com o botão direito nos arquivos e escolha \"Mostrar mais opções\" (ou use Shift + botão direito).",
                    "Instalado",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "Não foi possível instalar no menu de contexto:\n\n" + ex.Message,
                    "Erro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OnUninstallMenuClick(object sender, EventArgs e)
        {
            try
            {
                ContextMenuInstaller.Uninstall();
                RefreshStatus();
                MessageBox.Show(
                    this,
                    "Atalhos removidos do menu de contexto.",
                    "Removido",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "Não foi possível remover do menu de contexto:\n\n" + ex.Message,
                    "Erro",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async void OnDownloadFfmpegClick(object sender, EventArgs e)
        {
            if (_isDownloading)
            {
                if (_downloadCts != null)
                {
                    _downloadCts.Cancel();
                }
                return;
            }

            _isDownloading = true;
            _closeAfterCancel = false;
            _downloadCts = new CancellationTokenSource();
            _btnDownloadFfmpeg.Text = "Cancelar download";
            _btnDownloadFfmpeg.BackColor = AccentRed;
            _progressDownload.Visible = true;
            _progressDownload.Style = ProgressBarStyle.Marquee;
            _lblDownloadStage.Text = "Conectando ao servidor...";

            try
            {
                IProgress<DownloadProgressInfo> progress = new Progress<DownloadProgressInfo>(delegate(DownloadProgressInfo info)
                {
                    if (this.IsDisposed)
                    {
                        return;
                    }
                    UiHelpers.ApplyDownloadProgress(_progressDownload, _lblDownloadStage, info);
                });

                await FfmpegManager.DownloadAndInstallAsync(progress, _downloadCts.Token);
                if (!_closeAfterCancel)
                {
                    _lblDownloadStage.Text = "Download concluído!";
                    MessageBox.Show(
                        this,
                        "FFmpeg instalado com sucesso! Agora o programa funciona 100% offline.",
                        "Pronto",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (OperationCanceledException)
            {
                if (!_closeAfterCancel)
                {
                    _lblDownloadStage.Text = "Download cancelado.";
                }
            }
            catch (Exception ex)
            {
                if (!_closeAfterCancel)
                {
                    _lblDownloadStage.Text = "Erro ao baixar FFmpeg.";
                    MessageBox.Show(
                        this,
                        ex.Message,
                        "Erro no download",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            finally
            {
                _isDownloading = false;
                _btnDownloadFfmpeg.BackColor = AccentGreen;
                _progressDownload.Visible = false;
                if (_downloadCts != null)
                {
                    _downloadCts.Dispose();
                    _downloadCts = null;
                }
                if (_closeAfterCancel && !this.IsDisposed)
                {
                    this.Close();
                }
                else if (!this.IsDisposed)
                {
                    RefreshStatus();
                }
            }
        }

        private void OnOpenFfmpegFolderClick(object sender, EventArgs e)
        {
            string dir = FfmpegManager.LocalAppFfmpegDir;
            FfmpegLocation loc = FfmpegManager.Find();
            if (loc != null && loc.IsValid)
            {
                dir = Path.GetDirectoryName(loc.FfmpegPath);
            }
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                try
                {
                    Process.Start("explorer.exe", string.Format("\"{0}\"", dir));
                }
                catch
                {
                }
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_isDownloading && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (!_closeAfterCancel)
                {
                    _closeAfterCancel = true;
                    _lblDownloadStage.Text = "Cancelando download...";
                    if (_downloadCts != null)
                    {
                        _downloadCts.Cancel();
                    }
                }
            }
        }
    }
}
