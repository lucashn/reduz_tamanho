using System;
using System.Drawing;
using System.Windows.Forms;

namespace ReduzTamanho
{
    internal static class UiHelpers
    {
        public static void TryLoadAppIcon(Form form)
        {
            if (form == null)
            {
                return;
            }
            try
            {
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null)
                {
                    form.Icon = ico;
                }
            }
            catch
            {
                // Ignora se não conseguir extrair o ícone.
            }
        }

        public static Panel CreateCard(int x, int y, int width, int height, Color cardColor, Color borderColor)
        {
            Panel card = new Panel();
            card.Location = new Point(x, y);
            card.Size = new Size(width, height);
            card.BackColor = cardColor;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(borderColor, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };
            return card;
        }

        public static void ApplyDownloadProgress(ProgressBar bar, Label stageLabel, DownloadProgressInfo info)
        {
            if (info == null)
            {
                return;
            }

            if (bar != null && !bar.IsDisposed)
            {
                if (info.TotalBytes > 0)
                {
                    if (bar.Style != ProgressBarStyle.Continuous)
                    {
                        bar.Style = ProgressBarStyle.Continuous;
                    }
                    int val = info.Percent;
                    if (val < 0) val = 0;
                    if (val > 100) val = 100;
                    bar.Value = val;
                }
                else if (info.Stage != null && info.Stage.IndexOf("Extraindo", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bar.Style = ProgressBarStyle.Marquee;
                }
            }

            if (stageLabel != null && !stageLabel.IsDisposed)
            {
                stageLabel.Text = info.Stage ?? string.Empty;
            }
        }

        public static void UpdateHorizontalExtent(ListBox listBox)
        {
            if (listBox == null || listBox.IsDisposed)
            {
                return;
            }

            int maxWidth = 0;
            for (int i = 0; i < listBox.Items.Count; i++)
            {
                object item = listBox.Items[i];
                if (item == null)
                {
                    continue;
                }
                string text = item.ToString();
                Size sz = TextRenderer.MeasureText(text, listBox.Font);
                if (sz.Width > maxWidth)
                {
                    maxWidth = sz.Width;
                }
            }

            listBox.HorizontalExtent = maxWidth > 0 ? maxWidth + 24 : 0;
        }

        public static void CopySelectedItemToClipboard(ListBox listBox)
        {
            if (listBox == null || listBox.SelectedItem == null)
            {
                return;
            }
            try
            {
                string text = listBox.SelectedItem.ToString();
                if (!string.IsNullOrEmpty(text))
                {
                    Clipboard.SetText(text);
                }
            }
            catch
            {
                // Ignora erro de acesso temporário à área de transferência.
            }
        }

        public static string ShortenPathMiddle(string path, int maxChars)
        {
            if (string.IsNullOrEmpty(path) || path.Length <= maxChars || maxChars < 12)
            {
                return path ?? string.Empty;
            }

            int keepStart = Math.Max(4, (maxChars - 3) / 3);
            int keepEnd = maxChars - 3 - keepStart;
            if (keepEnd < 4)
            {
                keepEnd = 4;
            }

            return path.Substring(0, keepStart) + "..." + path.Substring(path.Length - keepEnd);
        }
    }
}
