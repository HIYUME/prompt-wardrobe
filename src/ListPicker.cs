using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Kisegae
{
    /// <summary>带搜索的列表选择框（条目多的时候用它，比几百项的下拉菜单顺）</summary>
    public class ListPickerDialog : Form
    {
        public int SelectedIndex = -1;

        private readonly string[] all;
        private readonly List<int> shown = new List<int>();
        private ListBox list;
        private TextBox search;
        private Label hint;

        public ListPickerDialog(string title, string[] items, int current)
        {
            all = items ?? new string[0];

            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(470, 580);
            BackColor = Theme.Surface;
            Font = Theme.F(9.5f);
            KeyPreview = true;

            RoundPanel frame = new RoundPanel();
            frame.Dock = DockStyle.Top;
            frame.Height = 36;
            frame.Radius = 8;
            frame.Border = Theme.LineStrong;
            frame.Fill = Theme.Surface;
            frame.Padding = new Padding(10, 8, 10, 8);

            search = new TextBox();
            search.BorderStyle = BorderStyle.None;
            search.Dock = DockStyle.Fill;
            search.Font = Theme.F(10f);
            search.TextChanged += delegate { Refill(); };
            frame.Controls.Add(search);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 46;
            bottom.BackColor = Theme.Surface;

            PillButton ok = Theme.Button("确定", "check", ButtonKind.Primary);
            ok.Width = 92;
            ok.Dock = DockStyle.Right;
            ok.Click += delegate { Accept(); };
            bottom.Controls.Add(ok);

            PillButton cancel = Theme.Button("取消", null, ButtonKind.Ghost);
            cancel.Width = 92;
            cancel.Dock = DockStyle.Right;
            cancel.Margin = new Padding(0, 0, 8, 0);
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Panel cancelHolder = new Panel();
            cancelHolder.Dock = DockStyle.Right;
            cancelHolder.Width = 100;
            cancelHolder.BackColor = Theme.Surface;
            cancelHolder.Padding = new Padding(0, 8, 8, 8);
            cancelHolder.Controls.Add(cancel);
            bottom.Controls.Add(cancelHolder);

            hint = new Label();
            hint.Dock = DockStyle.Fill;
            hint.ForeColor = Theme.Muted;
            hint.Font = Theme.F(8.5f);
            hint.TextAlign = ContentAlignment.MiddleLeft;
            hint.Padding = new Padding(12, 0, 0, 0);
            bottom.Controls.Add(hint);
            hint.BringToFront();

            list = new ListBox();
            list.Dock = DockStyle.Fill;
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Theme.SurfaceAlt;
            list.Font = Theme.F(9.5f);
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 28;
            list.IntegralHeight = false;
            list.DrawItem += List_DrawItem;
            list.DoubleClick += delegate { Accept(); };

            Controls.Add(list);
            Controls.Add(bottom);
            Controls.Add(frame);

            Refill();

            // 定位到当前值
            if (current >= 0 && current < all.Length)
            {
                int pos = shown.IndexOf(current);
                if (pos >= 0)
                {
                    list.SelectedIndex = pos;
                    list.TopIndex = Math.Max(0, pos - 3);
                }
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            search.Focus();
        }

        private void Refill()
        {
            string q = search == null ? "" : search.Text.Trim();
            shown.Clear();

            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < all.Length; i++)
            {
                if (q.Length > 0 && all[i].IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                shown.Add(i);
                list.Items.Add(all[i]);
            }
            list.EndUpdate();

            if (hint != null) hint.Text = "共 " + shown.Count + " 项（输入可筛选）";
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;

            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush b = new SolidBrush(sel ? Theme.AccentSoft : Theme.SurfaceAlt))
                e.Graphics.FillRectangle(b, e.Bounds);

            if (sel)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(b, new Rectangle(e.Bounds.X, e.Bounds.Y + 5, 3, e.Bounds.Height - 10));
            }

            TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font,
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                sel ? Theme.Accent : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void Accept()
        {
            if (list.SelectedIndex < 0 || list.SelectedIndex >= shown.Count) return;
            SelectedIndex = shown[list.SelectedIndex];
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter) { Accept(); return true; }
            if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            if (keyData == Keys.Down)
            {
                if (list.SelectedIndex < list.Items.Count - 1) list.SelectedIndex++;
                return true;
            }
            if (keyData == Keys.Up)
            {
                if (list.SelectedIndex > 0) list.SelectedIndex--;
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
