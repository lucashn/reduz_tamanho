using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReduzTamanho
{
    public class CompressForm : Form
    {
        private enum UiState
        {
            SelectMode,
            DownloadingFfmpeg,
            Compressing,
            Completed
        }

        private readonly object _jobsLock = new object();
        private readonly List<CompressionJob> _jobs = new List<CompressionJob>();
        private readonly HashSet<string> _jobPathSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CompressionResult> _results = new List<CompressionResult>();

        private UiState _state = UiState.SelectMode;
        private CompressionMode _selectedMode = CompressionMode.Standard;
        private CancellationTokenSource _cts;
        private bool _isBusy;

        // Cores
        private static readonly Color BgColor = Color.FromArgb(245, 247, 250);
        private static readonly Color CardColor = Color.White;
        private static readonly Color BorderColor = Color.FromArgb(218, 224, 232);
        private static readonly Color PrimaryText = Color.FromArgb(24, 32, 44);
        private static readonly Color SecondaryText = Color.FromArgb(90, 102, 120);
        private static readonly Color AccentBlue = Color.FromArgb(30, 100, 210);
        private static readonly Color AccentGreen = Color.FromArgb(22, 138, 78);
        private static readonly Color AccentRed = Color.FromArgb(196, 52, 45);

        // Cabeçalho
        private Label _lblTitle;
        private Label _lblSubtitle;

        // Painéis de estado
        private Panel _panelSelect;
        private ListBox _lstSelectFiles;
        private Button _btnStandard;
        private Button _btnAggressive;
        private Button _btnCancelSelect;

        private Panel _panelProgress;
        private Label _lblProgressHeading;
        private Label _lblProgressFile;
        private ProgressBar _progressBar;
        private Label _lblProgressDetail;
        private Button _btnCancelProgress;

        private Panel _panelDone;
        private Label _lblDoneSummary;
        private Label _lblDoneDetail;
        private ListBox _lstDoneResults;
        private Button _btnOpenFolder;
        private Button _btnClose;

        public CompressForm(IEnumerable<string> initialFiles)
        {
            InitializeComponents();
            TryLoadAppIcon();
            AddFiles(initialFiles);
            ShowState(UiState.SelectMode);
        }

        private void TryLoadAppIcon()
        {
            try
            {
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null)
                {
                    this.Icon = ico;
                }
            }
            catch
            {
                // Ignora se não conseguir extrair o ícone.
            }
        }

        private void InitializeComponents()
        {
            this.SuspendLayout();

            this.Text = "Reduzir tamanho do vídeo";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.ClientSize = new Size(640, 464);
            this.BackColor = BgColor;
            this.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            this.FormClosing += OnFormClosing;

            // Cabeçalho
            _lblTitle = new Label();
            _lblTitle.Text = "Reduzir tamanho do vídeo";
            _lblTitle.Font = new Font("Segoe UI Semibold", 16F, FontStyle.Bold, GraphicsUnit.Point);
            _lblTitle.ForeColor = PrimaryText;
            _lblTitle.Location = new Point(28, 22);
            _lblTitle.Size = new Size(584, 34);
            _lblTitle.TextAlign = ContentAlignment.MiddleLeft;

            _lblSubtitle = new Label();
            _lblSubtitle.Text = "Escolha o nível de redução. O arquivo original nunca é alterado —\nserá criada uma cópia reduzida na mesma pasta.";
            _lblSubtitle.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            _lblSubtitle.ForeColor = SecondaryText;
            _lblSubtitle.Location = new Point(28, 58);
            _lblSubtitle.Size = new Size(584, 40);
            _lblSubtitle.TextAlign = ContentAlignment.TopLeft;

            this.Controls.Add(_lblTitle);
            this.Controls.Add(_lblSubtitle);

            BuildSelectPanel();
            BuildProgressPanel();
            BuildDonePanel();

            this.AutoScaleDimensions = new SizeF(96F, 96F);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.ResumeLayout(false);
            this.PerformLayout();
        }

        private void BuildSelectPanel()
        {
            _panelSelect = new Panel();
            _panelSelect.Location = new Point(28, 106);
            _panelSelect.Size = new Size(584, 336);
            _panelSelect.BackColor = Color.Transparent;

            _lstSelectFiles = new ListBox();
            _lstSelectFiles.Location = new Point(0, 0);
            _lstSelectFiles.Size = new Size(584, 96);
            _lstSelectFiles.BorderStyle = BorderStyle.FixedSingle;
            _lstSelectFiles.BackColor = CardColor;
            _lstSelectFiles.ForeColor = PrimaryText;
            _lstSelectFiles.HorizontalScrollbar = true;
            _lstSelectFiles.IntegralHeight = false;

            // Card Redução Padrão
            Panel cardStandard = CreateOptionCard(
                0, 112, 584, 82,
                "Redução Padrão",
                "Melhor qualidade — até 1080p, FPS e áudio originais (H.264 MP4)",
                AccentBlue,
                delegate(object s, EventArgs e) { StartProcessing(CompressionMode.Standard); },
                out _btnStandard);

            // Card Redução Agressiva
            Panel cardAggressive = CreateOptionCard(
                0, 208, 584, 82,
                "Redução Agressiva",
                "Bem leve p/ WhatsApp — até 720p, máx. 30 fps e áudio original",
                AccentGreen,
                delegate(object s, EventArgs e) { StartProcessing(CompressionMode.Aggressive); },
                out _btnAggressive);

            Label lblTip = new Label();
            lblTip.Text = "Cópia salva com sufixo _reducao_padrao ou _reducao_agressiva.";
            lblTip.ForeColor = SecondaryText;
            lblTip.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            lblTip.Location = new Point(0, 306);
            lblTip.Size = new Size(446, 26);
            lblTip.TextAlign = ContentAlignment.MiddleLeft;

            _btnCancelSelect = new Button();
            _btnCancelSelect.Text = "Cancelar";
            _btnCancelSelect.Location = new Point(464, 302);
            _btnCancelSelect.Size = new Size(120, 34);
            _btnCancelSelect.FlatStyle = FlatStyle.System;
            _btnCancelSelect.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            _btnCancelSelect.TextAlign = ContentAlignment.MiddleCenter;
            _btnCancelSelect.Padding = new Padding(8, 2, 8, 2);
            _btnCancelSelect.Click += delegate(object s, EventArgs e) { this.Close(); };

            _panelSelect.Controls.Add(_lstSelectFiles);
            _panelSelect.Controls.Add(cardStandard);
            _panelSelect.Controls.Add(cardAggressive);
            _panelSelect.Controls.Add(lblTip);
            _panelSelect.Controls.Add(_btnCancelSelect);

            this.Controls.Add(_panelSelect);
        }

        private Panel CreateOptionCard(
            int x,
            int y,
            int width,
            int height,
            string title,
            string description,
            Color accent,
            EventHandler onClick,
            out Button actionButton)
        {
            Panel card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(width, height);
            card.BackColor = CardColor;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderColor, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
                using (SolidBrush stripe = new SolidBrush(accent))
                {
                    e.Graphics.FillRectangle(stripe, 0, 0, 6, card.Height);
                }
            };

            Label lblOptTitle = new Label();
            lblOptTitle.Text = title;
            lblOptTitle.Font = new Font("Segoe UI Semibold", 11.25F, FontStyle.Bold, GraphicsUnit.Point);
            lblOptTitle.ForeColor = PrimaryText;
            lblOptTitle.Location = new Point(20, 15);
            lblOptTitle.Size = new Size(406, 26);
            lblOptTitle.TextAlign = ContentAlignment.MiddleLeft;
            lblOptTitle.Cursor = Cursors.Hand;
            lblOptTitle.Click += onClick;

            Label lblOptDesc = new Label();
            lblOptDesc.Text = description;
            lblOptDesc.Font = new Font("Segoe UI", 8.75F, FontStyle.Regular, GraphicsUnit.Point);
            lblOptDesc.ForeColor = SecondaryText;
            lblOptDesc.Location = new Point(20, 44);
            lblOptDesc.Size = new Size(406, 24);
            lblOptDesc.TextAlign = ContentAlignment.TopLeft;
            lblOptDesc.Cursor = Cursors.Hand;
            lblOptDesc.Click += onClick;

            Button btn = new Button();
            btn.Text = "Escolher";
            btn.Location = new Point(width - 142, (height - 38) / 2);
            btn.Size = new Size(122, 38);
            btn.BackColor = accent;
            btn.ForeColor = Color.White;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.UseVisualStyleBackColor = false;
            btn.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.Padding = new Padding(8, 4, 8, 4);
            btn.Cursor = Cursors.Hand;
            btn.Click += onClick;

            card.Cursor = Cursors.Hand;
            card.Click += onClick;

            card.Controls.Add(lblOptTitle);
            card.Controls.Add(lblOptDesc);
            card.Controls.Add(btn);

            actionButton = btn;
            return card;
        }

        private void BuildProgressPanel()
        {
            _panelProgress = new Panel();
            _panelProgress.Location = new Point(28, 112);
            _panelProgress.Size = new Size(584, 316);
            _panelProgress.BackColor = CardColor;
            _panelProgress.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderColor, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, _panelProgress.Width - 1, _panelProgress.Height - 1);
                }
            };

            _lblProgressHeading = new Label();
            _lblProgressHeading.Text = "Preparando...";
            _lblProgressHeading.Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold, GraphicsUnit.Point);
            _lblProgressHeading.ForeColor = PrimaryText;
            _lblProgressHeading.Location = new Point(24, 30);
            _lblProgressHeading.Size = new Size(536, 28);
            _lblProgressHeading.TextAlign = ContentAlignment.MiddleLeft;

            _lblProgressFile = new Label();
            _lblProgressFile.Text = "";
            _lblProgressFile.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            _lblProgressFile.ForeColor = SecondaryText;
            _lblProgressFile.Location = new Point(24, 64);
            _lblProgressFile.Size = new Size(536, 44);
            _lblProgressFile.TextAlign = ContentAlignment.TopLeft;

            _progressBar = new ProgressBar();
            _progressBar.Location = new Point(24, 126);
            _progressBar.Size = new Size(536, 28);
            _progressBar.Minimum = 0;
            _progressBar.Maximum = 100;
            _progressBar.Value = 0;

            _lblProgressDetail = new Label();
            _lblProgressDetail.Text = "";
            _lblProgressDetail.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            _lblProgressDetail.ForeColor = SecondaryText;
            _lblProgressDetail.Location = new Point(24, 168);
            _lblProgressDetail.Size = new Size(536, 44);
            _lblProgressDetail.TextAlign = ContentAlignment.TopLeft;

            _btnCancelProgress = new Button();
            _btnCancelProgress.Text = "Cancelar";
            _btnCancelProgress.Location = new Point(440, 256);
            _btnCancelProgress.Size = new Size(120, 36);
            _btnCancelProgress.FlatStyle = FlatStyle.System;
            _btnCancelProgress.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            _btnCancelProgress.TextAlign = ContentAlignment.MiddleCenter;
            _btnCancelProgress.Padding = new Padding(8, 2, 8, 2);
            _btnCancelProgress.Click += delegate(object s, EventArgs e)
            {
                CancelActiveWork();
            };

            _panelProgress.Controls.Add(_lblProgressHeading);
            _panelProgress.Controls.Add(_lblProgressFile);
            _panelProgress.Controls.Add(_progressBar);
            _panelProgress.Controls.Add(_lblProgressDetail);
            _panelProgress.Controls.Add(_btnCancelProgress);

            this.Controls.Add(_panelProgress);
        }

        private void BuildDonePanel()
        {
            _panelDone = new Panel();
            _panelDone.Location = new Point(28, 106);
            _panelDone.Size = new Size(584, 336);
            _panelDone.BackColor = Color.Transparent;

            Panel summaryCard = new Panel();
            summaryCard.Location = new Point(0, 0);
            summaryCard.Size = new Size(584, 88);
            summaryCard.BackColor = CardColor;
            summaryCard.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(BorderColor, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, summaryCard.Width - 1, summaryCard.Height - 1);
                }
            };

            _lblDoneSummary = new Label();
            _lblDoneSummary.Text = "Concluído!";
            _lblDoneSummary.Font = new Font("Segoe UI Semibold", 13.5F, FontStyle.Bold, GraphicsUnit.Point);
            _lblDoneSummary.ForeColor = AccentGreen;
            _lblDoneSummary.Location = new Point(20, 16);
            _lblDoneSummary.Size = new Size(544, 30);
            _lblDoneSummary.TextAlign = ContentAlignment.MiddleLeft;

            _lblDoneDetail = new Label();
            _lblDoneDetail.Text = "";
            _lblDoneDetail.Font = new Font("Segoe UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point);
            _lblDoneDetail.ForeColor = PrimaryText;
            _lblDoneDetail.Location = new Point(20, 50);
            _lblDoneDetail.Size = new Size(544, 24);
            _lblDoneDetail.TextAlign = ContentAlignment.MiddleLeft;

            summaryCard.Controls.Add(_lblDoneSummary);
            summaryCard.Controls.Add(_lblDoneDetail);

            _lstDoneResults = new ListBox();
            _lstDoneResults.Location = new Point(0, 104);
            _lstDoneResults.Size = new Size(584, 178);
            _lstDoneResults.BorderStyle = BorderStyle.FixedSingle;
            _lstDoneResults.BackColor = CardColor;
            _lstDoneResults.ForeColor = PrimaryText;
            _lstDoneResults.HorizontalScrollbar = true;
            _lstDoneResults.IntegralHeight = false;

            _btnOpenFolder = new Button();
            _btnOpenFolder.Text = "Abrir pasta";
            _btnOpenFolder.Location = new Point(316, 298);
            _btnOpenFolder.Size = new Size(140, 36);
            _btnOpenFolder.BackColor = AccentBlue;
            _btnOpenFolder.ForeColor = Color.White;
            _btnOpenFolder.FlatStyle = FlatStyle.Flat;
            _btnOpenFolder.FlatAppearance.BorderSize = 0;
            _btnOpenFolder.UseVisualStyleBackColor = false;
            _btnOpenFolder.Font = new Font("Segoe UI Semibold", 9.25F, FontStyle.Bold, GraphicsUnit.Point);
            _btnOpenFolder.TextAlign = ContentAlignment.MiddleCenter;
            _btnOpenFolder.Padding = new Padding(8, 4, 8, 4);
            _btnOpenFolder.Cursor = Cursors.Hand;
            _btnOpenFolder.Click += OnOpenFolderClick;

            _btnClose = new Button();
            _btnClose.Text = "Fechar";
            _btnClose.Location = new Point(468, 298);
            _btnClose.Size = new Size(116, 36);
            _btnClose.FlatStyle = FlatStyle.System;
            _btnClose.Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            _btnClose.TextAlign = ContentAlignment.MiddleCenter;
            _btnClose.Padding = new Padding(8, 2, 8, 2);
            _btnClose.Click += delegate(object s, EventArgs e) { this.Close(); };

            _panelDone.Controls.Add(summaryCard);
            _panelDone.Controls.Add(_lstDoneResults);
            _panelDone.Controls.Add(_btnOpenFolder);
            _panelDone.Controls.Add(_btnClose);

            this.Controls.Add(_panelDone);
        }

        public void AddFiles(IEnumerable<string> paths)
        {
            if (paths == null)
            {
                return;
            }

            bool addedAny = false;
            lock (_jobsLock)
            {
                foreach (string raw in paths)
                {
                    if (string.IsNullOrEmpty(raw))
                    {
                        continue;
                    }
                    string trimmed = raw.Trim().Trim('"');
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        continue;
                    }
                    string fullPath;
                    try
                    {
                        fullPath = Path.GetFullPath(trimmed);
                    }
                    catch
                    {
                        continue;
                    }
                    if (!File.Exists(fullPath))
                    {
                        continue;
                    }
                    if (_jobPathSet.Contains(fullPath))
                    {
                        continue;
                    }
                    _jobPathSet.Add(fullPath);
                    _jobs.Add(new CompressionJob(fullPath));
                    addedAny = true;
                }
            }

            if (addedAny)
            {
                RefreshFileListUi();
            }
        }

        private void RefreshFileListUi()
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(RefreshFileListUi));
                return;
            }

            List<CompressionJob> snapshot;
            lock (_jobsLock)
            {
                snapshot = new List<CompressionJob>(_jobs);
            }

            long totalBytes = 0;
            _lstSelectFiles.BeginUpdate();
            _lstSelectFiles.Items.Clear();
            for (int i = 0; i < snapshot.Count; i++)
            {
                CompressionJob j = snapshot[i];
                totalBytes += j.OriginalBytes;
                _lstSelectFiles.Items.Add(string.Format("{0}  ({1})",
                    Path.GetFileName(j.InputPath),
                    FormatHelper.FormatBytes(j.OriginalBytes)));
            }
            _lstSelectFiles.EndUpdate();

            if (_state == UiState.SelectMode)
            {
                if (snapshot.Count == 1)
                {
                    _lblSubtitle.Text = string.Format(
                        "1 vídeo selecionado ({0}). O arquivo original nunca é alterado —\nserá criada uma cópia reduzida na mesma pasta.",
                        FormatHelper.FormatBytes(totalBytes));
                }
                else
                {
                    _lblSubtitle.Text = string.Format(
                        "{0} vídeos selecionados ({1} no total). Processamento em fila.\nOs arquivos originais nunca são alterados — serão criadas cópias reduzidas.",
                        snapshot.Count,
                        FormatHelper.FormatBytes(totalBytes));
                }
            }
        }

        private void ShowState(UiState state)
        {
            _state = state;
            _panelSelect.Visible = (state == UiState.SelectMode);
            _panelProgress.Visible = (state == UiState.DownloadingFfmpeg || state == UiState.Compressing);
            _panelDone.Visible = (state == UiState.Completed);

            if (state == UiState.DownloadingFfmpeg)
            {
                _lblTitle.Text = "Preparando o FFmpeg";
                _lblSubtitle.Text = "Apenas na primeira vez. Depois o programa funciona 100% offline.";
                _btnCancelProgress.Enabled = true;
            }
            else if (state == UiState.Compressing)
            {
                _lblTitle.Text = FormatHelper.GetModeDisplayName(_selectedMode);
                _lblSubtitle.Text = "Aguarde enquanto a cópia reduzida é criada.\nO arquivo original permanece intacto.";
                _btnCancelProgress.Enabled = true;
            }
            else if (state == UiState.Completed)
            {
                _lblTitle.Text = "Conversão finalizada";
                _lblSubtitle.Text = "O arquivo original foi mantido intacto. A cópia reduzida foi salva na mesma pasta.";
            }
            else
            {
                _lblTitle.Text = "Reduzir tamanho do vídeo";
                RefreshFileListUi();
            }
        }

        private async void StartProcessing(CompressionMode mode)
        {
            int count;
            lock (_jobsLock)
            {
                count = _jobs.Count;
            }
            if (count == 0 || _isBusy)
            {
                return;
            }

            _selectedMode = mode;
            _isBusy = true;
            _results.Clear();
            _cts = new CancellationTokenSource();

            try
            {
                // 1. Verifica ou baixa o FFmpeg
                FfmpegLocation ffmpeg = FfmpegManager.Find();
                if (ffmpeg == null || !ffmpeg.IsValid)
                {
                    ShowState(UiState.DownloadingFfmpeg);
                    _lblProgressHeading.Text = "Baixando FFmpeg automaticamente...";
                    _lblProgressFile.Text = "O FFmpeg é necessário para reduzir os vídeos e será salvo no seu computador para uso offline.";
                    _lblProgressDetail.Text = "Conectando ao servidor...";
                    _progressBar.Style = ProgressBarStyle.Marquee;

                    IProgress<DownloadProgressInfo> dlProgress = new Progress<DownloadProgressInfo>(delegate(DownloadProgressInfo info)
                    {
                        if (this.IsDisposed)
                        {
                            return;
                        }
                        if (info.TotalBytes > 0)
                        {
                            if (_progressBar.Style != ProgressBarStyle.Continuous)
                            {
                                _progressBar.Style = ProgressBarStyle.Continuous;
                            }
                            int val = info.Percent;
                            if (val < 0) val = 0;
                            if (val > 100) val = 100;
                            _progressBar.Value = val;
                        }
                        else if (info.Stage != null && info.Stage.IndexOf("Extraindo", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            _progressBar.Style = ProgressBarStyle.Marquee;
                        }
                        _lblProgressDetail.Text = info.Stage ?? string.Empty;
                    });

                    ffmpeg = await FfmpegManager.DownloadAndInstallAsync(dlProgress, _cts.Token);
                }

                // 2. Processa a fila de vídeos um por vez
                ShowState(UiState.Compressing);
                _progressBar.Style = ProgressBarStyle.Continuous;
                _progressBar.Value = 0;

                int index = 0;
                while (true)
                {
                    CompressionJob currentJob = null;
                    int totalNow;
                    lock (_jobsLock)
                    {
                        totalNow = _jobs.Count;
                        if (index < _jobs.Count)
                        {
                            currentJob = _jobs[index];
                        }
                    }

                    if (currentJob == null)
                    {
                        break;
                    }

                    _lblProgressHeading.Text = string.Format("Vídeo {0} de {1}", index + 1, totalNow);
                    _lblProgressFile.Text = Path.GetFileName(currentJob.InputPath);
                    _lblProgressDetail.Text = "Analisando vídeo...";
                    _progressBar.Value = 0;

                    int capturedIndex = index;
                    FfmpegLocation capturedFfmpeg = ffmpeg;
                    CancellationToken token = _cts.Token;

                    Action<CompressionProgress> onProgress = delegate(CompressionProgress p)
                    {
                        if (this.IsDisposed)
                        {
                            return;
                        }
                        this.BeginInvoke(new Action(delegate()
                        {
                            if (this.IsDisposed || _state != UiState.Compressing)
                            {
                                return;
                            }
                            int totalDynamic;
                            lock (_jobsLock)
                            {
                                totalDynamic = _jobs.Count;
                            }
                            _lblProgressHeading.Text = string.Format("Vídeo {0} de {1}", capturedIndex + 1, totalDynamic);

                            int barVal = (int)Math.Round(p.Percent);
                            if (barVal < 0) barVal = 0;
                            if (barVal > 100) barVal = 100;
                            _progressBar.Value = barVal;

                            string detail = p.StatusText;
                            if (p.Elapsed.TotalSeconds >= 1.0)
                            {
                                detail += string.Format("  |  Decorrido: {0}", FormatHelper.FormatDuration(p.Elapsed));
                            }
                            if (p.EstimatedRemaining.HasValue && p.EstimatedRemaining.Value.TotalSeconds >= 1.0)
                            {
                                detail += string.Format("  |  Restante aprox.: {0}", FormatHelper.FormatDuration(p.EstimatedRemaining.Value));
                            }
                            _lblProgressDetail.Text = detail;
                        }));
                    };

                    CompressionResult result = await Task.Run(delegate()
                    {
                        return VideoCompressor.CompressSingle(
                            capturedFfmpeg,
                            currentJob,
                            _selectedMode,
                            capturedIndex,
                            totalNow,
                            onProgress,
                            token);
                    });

                    _results.Add(result);
                    if (result.Canceled || _cts.IsCancellationRequested)
                    {
                        break;
                    }
                    index++;
                }

                if (_cts.IsCancellationRequested)
                {
                    ShowCompletedState(true);
                }
                else
                {
                    ShowCompletedState(false);
                }
            }
            catch (OperationCanceledException)
            {
                ShowCompletedState(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "Não foi possível concluir",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                ShowState(UiState.SelectMode);
            }
            finally
            {
                _isBusy = false;
                if (_cts != null)
                {
                    _cts.Dispose();
                    _cts = null;
                }
            }
        }

        private void CancelActiveWork()
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _btnCancelProgress.Enabled = false;
                _lblProgressDetail.Text = "Cancelando e limpando arquivo parcial...";
                _cts.Cancel();
            }
        }

        private void ShowCompletedState(bool wasCanceled)
        {
            ShowState(UiState.Completed);

            int okCount = 0;
            int errCount = 0;
            long totalOrig = 0;
            long totalOut = 0;

            _lstDoneResults.BeginUpdate();
            _lstDoneResults.Items.Clear();

            for (int i = 0; i < _results.Count; i++)
            {
                CompressionResult r = _results[i];
                string name = Path.GetFileName(r.InputPath);

                if (r.Canceled)
                {
                    _lstDoneResults.Items.Add(string.Format("[Cancelado] {0}", name));
                }
                else if (r.Success)
                {
                    okCount++;
                    totalOrig += r.OriginalBytes;
                    totalOut += r.OutputBytes;
                    string deltaText = FormatDelta(r.OriginalBytes, r.OutputBytes);
                    string audioNote = r.AudioReencoded ? " [áudio convertido p/ AAC]" : "";
                    _lstDoneResults.Items.Add(string.Format("{0} -> {1} ({2})  |  {3}{4}",
                        FormatHelper.FormatBytes(r.OriginalBytes),
                        FormatHelper.FormatBytes(r.OutputBytes),
                        deltaText,
                        Path.GetFileName(r.OutputPath),
                        audioNote));
                }
                else
                {
                    errCount++;
                    _lstDoneResults.Items.Add(string.Format("[Erro] {0}: {1}", name, ShortError(r.ErrorMessage)));
                }
            }

            _lstDoneResults.EndUpdate();

            if (wasCanceled)
            {
                _lblDoneSummary.ForeColor = SecondaryText;
                _lblDoneSummary.Text = okCount > 0
                    ? string.Format("Cancelado ({0} vídeo(s) já concluído(s))", okCount)
                    : "Operação cancelada";
            }
            else if (errCount == 0 && okCount > 0)
            {
                _lblDoneSummary.ForeColor = AccentGreen;
                _lblDoneSummary.Text = okCount == 1
                    ? "Vídeo reduzido com sucesso!"
                    : string.Format("{0} vídeos reduzidos com sucesso!", okCount);
            }
            else if (okCount > 0 && errCount > 0)
            {
                _lblDoneSummary.ForeColor = Color.FromArgb(190, 115, 20);
                _lblDoneSummary.Text = string.Format("{0} concluído(s), {1} com erro", okCount, errCount);
            }
            else
            {
                _lblDoneSummary.ForeColor = AccentRed;
                _lblDoneSummary.Text = "Não foi possível reduzir o vídeo";
            }

            if (okCount > 0 && totalOrig > 0)
            {
                _lblDoneDetail.Text = string.Format("Total: {0}  →  {1}  ({2})",
                    FormatHelper.FormatBytes(totalOrig),
                    FormatHelper.FormatBytes(totalOut),
                    FormatDelta(totalOrig, totalOut));
            }
            else if (wasCanceled)
            {
                _lblDoneDetail.Text = "Nenhum arquivo parcial foi deixado para trás.";
            }
            else
            {
                _lblDoneDetail.Text = "Verifique os detalhes abaixo.";
            }

            _btnOpenFolder.Enabled = (okCount > 0);
        }

        private static string FormatDelta(long origBytes, long outBytes)
        {
            if (origBytes <= 0)
            {
                return "0%";
            }
            double pct = ((double)(outBytes - origBytes) / (double)origBytes) * 100.0;
            if (pct <= 0)
            {
                return string.Format("{0:0}%", pct);
            }
            return string.Format("+{0:0}%", pct);
        }

        private static string ShortError(string error)
        {
            if (string.IsNullOrEmpty(error))
            {
                return "erro desconhecido";
            }
            string oneLine = error.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (oneLine.Length > 140)
            {
                return oneLine.Substring(0, 140) + "...";
            }
            return oneLine;
        }

        private void OnOpenFolderClick(object sender, EventArgs e)
        {
            List<CompressionResult> successes = new List<CompressionResult>();
            for (int i = 0; i < _results.Count; i++)
            {
                if (_results[i].Success && File.Exists(_results[i].OutputPath))
                {
                    successes.Add(_results[i]);
                }
            }

            if (successes.Count == 0)
            {
                return;
            }

            try
            {
                if (successes.Count == 1)
                {
                    Process.Start("explorer.exe", string.Format("/select,\"{0}\"", successes[0].OutputPath));
                }
                else
                {
                    string folder = Path.GetDirectoryName(successes[0].OutputPath);
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    {
                        Process.Start("explorer.exe", string.Format("\"{0}\"", folder));
                    }
                }
            }
            catch
            {
                // Ignora se não conseguir abrir o Explorer.
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (_isBusy && e.CloseReason == CloseReason.UserClosing)
            {
                DialogResult answer = MessageBox.Show(
                    this,
                    "Ainda há uma operação em andamento. Deseja cancelar e sair?",
                    "Cancelar operação",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (answer != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }

                CancelActiveWork();
            }
        }
    }
}
