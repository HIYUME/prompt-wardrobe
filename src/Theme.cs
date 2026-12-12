using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Kisegae
{
    public enum ButtonKind
    {
        Primary,
        Ghost,
        Tool,
        Danger
    }

    /// <summary>设计令牌 + 通用控件（参考 Penna 的浅色扁平风格）</summary>
    public static class Theme
    {
        /* ---------- 颜色 ---------- */
        public static readonly Color Shell = Color.FromArgb(241, 243, 245);   // 标题栏 / 图标栏
        public static readonly Color Page = Color.FromArgb(247, 248, 250);    // 页面底色
        public static readonly Color Surface = Color.FromArgb(255, 255, 255); // 卡片
        public static readonly Color SurfaceAlt = Color.FromArgb(250, 251, 252);
        public static readonly Color Line = Color.FromArgb(230, 234, 240);    // 细边框
        public static readonly Color LineStrong = Color.FromArgb(216, 222, 230);
        public static readonly Color Text = Color.FromArgb(43, 48, 56);       // 主文字
        public static readonly Color Text2 = Color.FromArgb(107, 114, 128);   // 次要文字
        public static readonly Color Muted = Color.FromArgb(154, 163, 175);   // 弱文字
        public static readonly Color Accent = Color.FromArgb(75, 126, 238);   // 主色
        public static readonly Color AccentDark = Color.FromArgb(56, 104, 214);
        public static readonly Color AccentSoft = Color.FromArgb(238, 243, 254);
        public static readonly Color Hover = Color.FromArgb(240, 243, 247);
        public static readonly Color AmberBg = Color.FromArgb(255, 251, 235);
        public static readonly Color AmberLine = Color.FromArgb(245, 217, 160);
        public static readonly Color AmberText = Color.FromArgb(178, 120, 26);
        public static readonly Color Danger = Color.FromArgb(224, 82, 82);
        public static readonly Color ImageBg = Color.FromArgb(243, 245, 248);

        /* ---------- 字体 ---------- */
        private const string Family = "Microsoft YaHei UI";

        public static Font F(float size)
        {
            return new Font(Family, size, FontStyle.Regular);
        }

        public static Font FB(float size)
        {
            return new Font(Family, size, FontStyle.Bold);
        }

        /// <summary>向上找第一个不透明父级的背景色，自绘控件用它铺底</summary>
        public static Color BackgroundOf(Control c)
        {
            Control cur = c;
            while (cur != null)
            {
                if (cur.BackColor.A == 255) return cur.BackColor;
                cur = cur.Parent;
            }
            return Page;
        }

        /* ---------- 路径 ---------- */
        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /* ---------- 按钮 ---------- */
        public static PillButton Button(string text, string icon, ButtonKind kind)
        {
            PillButton b = new PillButton();
            b.Kind = kind;
            b.Text = text;
            b.Icon = icon;
            b.Height = 30;
            b.Font = F(9f);
            b.Cursor = Cursors.Hand;
            b.Width = b.PreferredWidth;
            return b;
        }

        /* ---------- 卡片 ---------- */
        public static RoundPanel Card(int padding, int radius)
        {
            RoundPanel p = new RoundPanel();
            p.Radius = radius;
            p.Padding = new Padding(padding);
            p.Margin = new Padding(0);
            return p;
        }

        public static Label Caption(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = Muted;
            l.Font = F(8.5f);
            return l;
        }

        public static Label Heading(string text, float size)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.ForeColor = Text;
            l.Font = FB(size);
            return l;
        }
    }

    /* ==================== 胶囊按钮 ==================== */

    public class PillButton : Control
    {
        public ButtonKind Kind = ButtonKind.Ghost;
        public string Icon;
        public int Radius = 8;
        public int IconSize = 15;
        public bool AutoSizeWidth = true;

        private bool hover;
        private bool down;

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.F(9f);
        }

        /// <summary>等同于点一下（供键盘回车使用）</summary>
        public void PerformClickCompat()
        {
            if (!Enabled) return;
            OnClick(EventArgs.Empty);
        }

        public int PreferredWidth
        {
            get
            {
                int w = 26;
                if (!string.IsNullOrEmpty(Icon)) w += IconSize + 6;
                if (!string.IsNullOrEmpty(Text))
                    w += TextRenderer.MeasureText(Text, Font).Width;
                return Math.Max(w, 44);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            down = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            down = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            if (AutoSizeWidth) Width = PreferredWidth;
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.BackgroundOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool on = Enabled;
            Color fill, border, fore;
            switch (Kind)
            {
                case ButtonKind.Primary:
                    fill = hover ? Theme.AccentDark : Theme.Accent;
                    border = Color.Transparent;
                    fore = Color.White;
                    break;
                case ButtonKind.Tool:
                    fill = hover ? Theme.Hover : Color.Transparent;
                    border = Color.Transparent;
                    fore = hover ? Theme.Text : Theme.Text2;
                    break;
                case ButtonKind.Danger:
                    fill = hover ? Color.FromArgb(196, 56, 56) : Theme.Danger;
                    border = Color.Transparent;
                    fore = Color.White;
                    break;
                default:
                    fill = hover ? Theme.Hover : Theme.Surface;
                    border = Theme.LineStrong;
                    fore = Theme.Text;
                    break;
            }
            if (down) fill = Kind == ButtonKind.Tool ? Theme.Hover : fill;

            if (!on)
            {
                fill = Kind == ButtonKind.Tool ? Color.Transparent : Theme.SurfaceAlt;
                border = Kind == ButtonKind.Tool ? Color.Transparent : Theme.Line;
                fore = Theme.Muted;
            }

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                if (fill.A != 0)
                    using (SolidBrush b = new SolidBrush(fill))
                        g.FillPath(b, path);
                if (border.A != 0)
                    using (Pen p = new Pen(border, 1))
                        g.DrawPath(p, path);
            }

            int iconW = string.IsNullOrEmpty(Icon) ? 0 : IconSize;
            int gap = (iconW > 0 && !string.IsNullOrEmpty(Text)) ? 6 : 0;
            int textW = string.IsNullOrEmpty(Text) ? 0 : TextRenderer.MeasureText(Text, Font).Width;
            int contentW = iconW + gap + textW;
            int x = (Width - contentW) / 2;
            int cy = Height / 2;

            if (iconW > 0)
            {
                IconPainter.Draw(g, Icon, new Rectangle(x, cy - IconSize / 2, IconSize, IconSize), fore, 1.6f);
                x += iconW + gap;
            }

            if (!string.IsNullOrEmpty(Text))
            {
                Size size = TextRenderer.MeasureText(Text, Font);
                TextRenderer.DrawText(g, Text, Font, new Point(x, cy - size.Height / 2), fore);
            }
        }
    }

    /* ==================== 圆角面板 ==================== */

    public class RoundPanel : Panel
    {
        public int Radius = 10;
        public Color Border = Theme.Line;
        public Color Fill = Theme.Surface;

        public RoundPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BackgroundOf(Parent));

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(Fill))
                    g.FillPath(b, path);
                if (Border.A != 0)
                {
                    using (Pen p = new Pen(Border, 1))
                        g.DrawPath(p, path);
                }
            }
        }
    }

    /* ==================== 输入字段 ==================== */

    public class Field : Panel
    {
        public TextBox Box;
        private RoundPanel frame;
        private Label caption;
        private bool multiline;

        public Field(string captionText, bool multilineField, int height)
        {
            BackColor = Color.Transparent;
            Height = height;
            multiline = multilineField;

            caption = new Label();
            caption.Text = captionText;
            caption.AutoSize = false;
            caption.Dock = DockStyle.Top;
            caption.Height = 18;
            caption.ForeColor = Theme.Muted;
            caption.Font = Theme.F(8.5f);
            caption.TextAlign = ContentAlignment.MiddleLeft;

            frame = new RoundPanel();
            frame.Radius = 8;
            frame.Fill = Theme.Surface;
            frame.Border = Theme.LineStrong;
            frame.Padding = new Padding(10, multiline ? 7 : 6, 10, 4);
            if (multiline)
            {
                frame.Dock = DockStyle.Fill;
            }
            else
            {
                frame.Dock = DockStyle.Top;
                frame.Height = 36;
            }

            Box = new TextBox();
            Box.BorderStyle = BorderStyle.None;
            Box.Font = Theme.F(9.5f);
            Box.ForeColor = Theme.Text;
            Box.BackColor = Theme.Surface;
            Box.Dock = DockStyle.Fill;
            Box.Multiline = multiline;
            if (multiline)
            {
                Box.ScrollBars = ScrollBars.Vertical;
                Box.AcceptsReturn = true;
            }

            frame.Controls.Add(Box);
            Controls.Add(frame);
            Controls.Add(caption);
        }

        public override string Text
        {
            get { return Box.Text; }
            set { Box.Text = value; }
        }

        public void SetReadOnly(bool ro)
        {
            Box.ReadOnly = ro;
            Box.TabStop = !ro;
            if (ro)
            {
                Box.SelectionStart = 0;
                Box.SelectionLength = 0;
            }
            Color bg = ro ? Theme.ImageBg : Theme.Surface;
            frame.Fill = bg;
            Box.BackColor = bg;
            Box.ForeColor = ro ? Theme.Text2 : Theme.Text;
            frame.Invalidate();
        }
    }

    /* ==================== 小圆角标签 ==================== */

    public class Chip : Control
    {
        public Color BackFill = Theme.SurfaceAlt;
        public Color BorderColor = Theme.Line;
        public Color TextColor = Theme.Text2;
        public int Radius = 7;

        public Chip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Font = Theme.F(8.5f);
            BackColor = Color.Transparent;
            Height = 22;
        }

        public void FitWidth()
        {
            Width = TextRenderer.MeasureText(Text, Font).Width + 18;
        }

        protected override void OnTextChanged(EventArgs e)
        {
            FitWidth();
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BackgroundOf(Parent));

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(BackFill))
                    g.FillPath(b, path);
                if (BorderColor.A != 0)
                {
                    using (Pen p = new Pen(BorderColor, 1))
                        g.DrawPath(p, path);
                }
            }

            TextRenderer.DrawText(g, Text, Font, r, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /* ==================== 图标（矢量绘制） ==================== */

    public static class IconPainter
    {
        public static void Draw(Graphics g, string kind, Rectangle r, Color c, float w)
        {
            if (string.IsNullOrEmpty(kind)) return;

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float sx = r.Width / 20f;
            float sy = r.Height / 20f;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(sx, sy);

            using (Pen pen = new Pen(c, w))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                switch (kind)
                {
                    case "persons":
                        g.DrawEllipse(pen, 7.0f, 2.5f, 6.0f, 6.0f);
                        g.DrawArc(pen, 3.5f, 11.0f, 13.0f, 11.0f, 180, 180);
                        break;

                    case "hanger":
                        g.DrawArc(pen, 8.5f, 2.0f, 3.0f, 3.0f, 200, 300);
                        g.DrawLine(pen, 10.0f, 5.0f, 10.0f, 7.0f);
                        g.DrawLine(pen, 10.0f, 7.0f, 3.0f, 12.5f);
                        g.DrawLine(pen, 10.0f, 7.0f, 17.0f, 12.5f);
                        g.DrawLine(pen, 3.0f, 12.5f, 17.0f, 12.5f);
                        g.DrawLine(pen, 3.0f, 12.5f, 4.8f, 16.0f);
                        g.DrawLine(pen, 17.0f, 12.5f, 15.2f, 16.0f);
                        break;

                    case "swap":
                        g.DrawLine(pen, 3.5f, 6.5f, 16.5f, 6.5f);
                        g.DrawLine(pen, 13.0f, 3.5f, 16.5f, 6.5f);
                        g.DrawLine(pen, 13.0f, 9.5f, 16.5f, 6.5f);
                        g.DrawLine(pen, 16.5f, 13.5f, 3.5f, 13.5f);
                        g.DrawLine(pen, 7.0f, 10.5f, 3.5f, 13.5f);
                        g.DrawLine(pen, 7.0f, 16.5f, 3.5f, 13.5f);
                        break;

                    case "refresh":
                        g.DrawArc(pen, 3.5f, 3.5f, 13.0f, 13.0f, 40, 300);
                        g.DrawLine(pen, 14.4f, 2.6f, 15.4f, 6.6f);
                        g.DrawLine(pen, 14.4f, 2.6f, 10.4f, 3.4f);
                        break;

                    case "plus":
                        g.DrawLine(pen, 10.0f, 4.0f, 10.0f, 16.0f);
                        g.DrawLine(pen, 4.0f, 10.0f, 16.0f, 10.0f);
                        break;

                    case "back":
                        g.DrawLine(pen, 12.0f, 4.5f, 6.0f, 10.0f);
                        g.DrawLine(pen, 6.0f, 10.0f, 12.0f, 15.5f);
                        break;

                    case "pencil":
                        g.DrawLine(pen, 4.0f, 16.0f, 5.4f, 12.0f);
                        g.DrawLine(pen, 5.4f, 12.0f, 13.4f, 4.0f);
                        g.DrawLine(pen, 13.4f, 4.0f, 16.0f, 6.6f);
                        g.DrawLine(pen, 16.0f, 6.6f, 8.0f, 14.6f);
                        g.DrawLine(pen, 8.0f, 14.6f, 4.0f, 16.0f);
                        break;

                    case "check":
                        g.DrawLine(pen, 4.5f, 10.5f, 8.5f, 14.5f);
                        g.DrawLine(pen, 8.5f, 14.5f, 15.5f, 5.5f);
                        break;

                    case "image":
                        g.DrawRectangle(pen, 3.5f, 4.5f, 13.0f, 11.0f);
                        g.DrawEllipse(pen, 6.0f, 7.0f, 2.6f, 2.6f);
                        g.DrawLine(pen, 5.0f, 14.0f, 9.0f, 10.0f);
                        g.DrawLine(pen, 9.0f, 10.0f, 13.5f, 14.0f);
                        break;

                    case "copy":
                        g.DrawRectangle(pen, 7.5f, 7.5f, 9.0f, 9.0f);
                        g.DrawLine(pen, 4.5f, 12.5f, 4.5f, 4.5f);
                        g.DrawLine(pen, 4.5f, 4.5f, 12.5f, 4.5f);
                        break;

                    case "text":
                        g.DrawLine(pen, 4.0f, 5.0f, 16.0f, 5.0f);
                        g.DrawLine(pen, 10.0f, 5.0f, 10.0f, 15.5f);
                        break;

                    case "close":
                        g.DrawLine(pen, 5.0f, 5.0f, 15.0f, 15.0f);
                        g.DrawLine(pen, 15.0f, 5.0f, 5.0f, 15.0f);
                        break;

                    case "minus":
                        g.DrawLine(pen, 5.0f, 10.0f, 15.0f, 10.0f);
                        break;

                    case "square":
                        g.DrawRectangle(pen, 5.0f, 5.0f, 10.0f, 10.0f);
                        break;

                    case "restore":
                        g.DrawRectangle(pen, 4.5f, 7.0f, 8.5f, 8.5f);
                        g.DrawLine(pen, 7.0f, 7.0f, 7.0f, 4.5f);
                        g.DrawLine(pen, 7.0f, 4.5f, 15.5f, 4.5f);
                        g.DrawLine(pen, 15.5f, 4.5f, 15.5f, 13.0f);
                        break;

                    case "chevronL":
                        g.DrawLine(pen, 12.0f, 5.0f, 7.0f, 10.0f);
                        g.DrawLine(pen, 7.0f, 10.0f, 12.0f, 15.0f);
                        break;

                    case "chevronR":
                        g.DrawLine(pen, 8.0f, 5.0f, 13.0f, 10.0f);
                        g.DrawLine(pen, 13.0f, 10.0f, 8.0f, 15.0f);
                        break;

                    case "chevronD":
                        g.DrawLine(pen, 5.0f, 8.0f, 10.0f, 13.0f);
                        g.DrawLine(pen, 10.0f, 13.0f, 15.0f, 8.0f);
                        break;

                    case "tag":
                        // 标签形：左方右尖，中间一个孔
                        g.DrawLine(pen, 3.0f, 7.0f, 9.5f, 7.0f);
                        g.DrawLine(pen, 9.5f, 7.0f, 16.0f, 10.5f);
                        g.DrawLine(pen, 16.0f, 10.5f, 9.5f, 14.0f);
                        g.DrawLine(pen, 9.5f, 14.0f, 3.0f, 14.0f);
                        g.DrawLine(pen, 3.0f, 14.0f, 3.0f, 7.0f);
                        g.DrawEllipse(pen, 5.6f, 9.4f, 2.2f, 2.2f);
                        break;
                }
            }

            g.Restore(state);
        }
    }

    /* ==================== 下拉选择框 ==================== */

    public class Selector : Control
    {
        public string[] Items = new string[0];
        public int SelectedIndex = -1;
        public string Placeholder = "未选择";
        public int Radius = 8;
        public event EventHandler SelectionChanged;

        /// <summary>条目太多时改用自己的选择器：返回选中索引，-1 表示取消</summary>
        public Func<string[], int, int> CustomPicker;
        public int PickerThreshold = 40;

        private bool hover;

        public Selector()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Height = 34;
            Font = Theme.F(9.5f);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        public string SelectedText
        {
            get
            {
                if (SelectedIndex >= 0 && SelectedIndex < Items.Length) return Items[SelectedIndex];
                return null;
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (Items == null || Items.Length == 0) return;

            if (CustomPicker != null && Items.Length > PickerThreshold)
            {
                int picked = CustomPicker(Items, SelectedIndex);
                if (picked >= 0 && picked < Items.Length)
                {
                    SelectedIndex = picked;
                    Invalidate();
                    if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                }
                return;
            }

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.F(9.5f);
            menu.ShowImageMargin = false;
            for (int i = 0; i < Items.Length; i++)
            {
                int idx = i;
                ToolStripMenuItem item = new ToolStripMenuItem(Items[i]);
                item.Click += delegate
                {
                    SelectedIndex = idx;
                    Invalidate();
                    if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
                };
                menu.Items.Add(item);
            }
            menu.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.BackgroundOf(Parent));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, Radius))
            {
                using (SolidBrush b = new SolidBrush(hover ? Theme.SurfaceAlt : Theme.Surface))
                    g.FillPath(b, path);
                using (Pen p = new Pen(hover ? Theme.Accent : Theme.LineStrong, 1))
                    g.DrawPath(p, path);
            }

            string text = SelectedText;
            Color fore = text == null ? Theme.Muted : Theme.Text;
            if (text == null) text = Placeholder;

            TextRenderer.DrawText(g, text, Font,
                new Rectangle(12, 0, Width - 42, Height), fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            IconPainter.Draw(g, "chevronD", new Rectangle(Width - 28, (Height - 14) / 2, 14, 14), Theme.Muted, 1.6f);
        }
    }

    /* ==================== 单行输入弹窗 ==================== */

    public class PromptDialog : Form
    {
        public string Value;
        private TextBox box;

        public PromptDialog(string title, string label, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(414, 168);
            BackColor = Theme.Surface;
            Font = Theme.F(9.5f);

            Label l = new Label();
            l.Text = label;
            l.AutoSize = true;
            l.Location = new Point(22, 20);
            l.ForeColor = Theme.Text2;
            l.Font = Theme.F(9f);
            Controls.Add(l);

            RoundPanel frame = new RoundPanel();
            frame.Radius = 8;
            frame.Border = Theme.LineStrong;
            frame.Fill = Theme.Surface;
            frame.Padding = new Padding(10, 7, 10, 7);
            frame.Location = new Point(22, 48);
            frame.Size = new Size(370, 36);

            box = new TextBox();
            box.Text = initial ?? "";
            box.BorderStyle = BorderStyle.None;
            box.Dock = DockStyle.Fill;
            box.Font = Theme.F(10f);
            frame.Controls.Add(box);
            Controls.Add(frame);

            PillButton ok = Theme.Button("确定", "check", ButtonKind.Primary);
            ok.Location = new Point(196, 108);
            ok.Click += delegate
            {
                Value = box.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            PillButton cancel = Theme.Button("取消", null, ButtonKind.Ghost);
            cancel.Location = new Point(296, 108);
            cancel.Click += delegate
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(cancel);

            KeyPreview = true;
            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { ok.PerformClickCompat(); e.Handled = true; }
                else if (e.KeyCode == Keys.Escape) { cancel.PerformClickCompat(); e.Handled = true; }
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            box.Focus();
            box.SelectAll();
        }

        public static string Ask(IWin32Window owner, string title, string label, string initial)
        {
            using (PromptDialog d = new PromptDialog(title, label, initial))
            {
                if (d.ShowDialog(owner) != DialogResult.OK) return null;
                return d.box.Text.Trim();
            }
        }
    }
}
