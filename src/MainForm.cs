using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Kisegae
{
    /* ==================== 左侧图标栏 ==================== */

    public class NavRail : Control
    {
        public int Active = 0;
        public event Action<int> NavClicked;

        private struct Item
        {
            public string Label;
            public string Icon;
            public Rectangle Rect;
        }

        private List<Item> items = new List<Item>();
        private int hover = -1;

        public NavRail()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Width = 66;
            BackColor = Theme.Shell;
            Cursor = Cursors.Default;
        }

        private void Build()
        {
            items.Clear();
            int y = 14;
            string[] labels = new string[] { "人设库", "服装库", "一键着装", "一键换装" };
            string[] icons = new string[] { "persons", "hanger", "swap", "tag" };

            for (int i = 0; i < labels.Length; i++)
            {
                Item it = new Item();
                it.Label = labels[i];
                it.Icon = icons[i];
                it.Rect = new Rectangle(9, y, 48, 52);
                items.Add(it);
                y += 56;
            }

            Item update = new Item();
            update.Label = "更新";
            update.Icon = "refresh";
            update.Rect = new Rectangle(9, Height - 64, 48, 52);
            items.Add(update);
        }

        public void RefreshLayout()
        {
            Build();
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Build();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != hover)
            {
                hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1)
            {
                hover = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        private int HitTest(Point p)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Rect.Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int idx = HitTest(e.Location);
            if (idx < 0) return;

            if (idx != 3)
            {
                Active = idx;
                Invalidate();
            }
            if (NavClicked != null) NavClicked(idx);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Shell);

            if (items.Count == 0) Build();

            for (int i = 0; i < items.Count; i++)
            {
                Item it = items[i];
                bool active = i == Active && i < items.Count - 1;
                bool isHover = i == hover;

                if (active)
                {
                    using (GraphicsPath path = Theme.Round(it.Rect, 11))
                    {
                        using (SolidBrush b = new SolidBrush(Theme.Surface))
                            g.FillPath(b, path);
                        using (Pen p = new Pen(Theme.Line, 1))
                            g.DrawPath(p, path);
                    }
                }
                else if (isHover)
                {
                    using (GraphicsPath path = Theme.Round(it.Rect, 11))
                    using (SolidBrush b = new SolidBrush(Theme.Hover))
                        g.FillPath(b, path);
                }

                Color fore = active ? Theme.Accent : (isHover ? Theme.Text : Theme.Text2);
                IconPainter.Draw(g, it.Icon, new Rectangle(it.Rect.X + 14, it.Rect.Y + 9, 20, 20), fore, 1.7f);

                Rectangle textRect = new Rectangle(it.Rect.X, it.Rect.Y + 32, it.Rect.Width, 16);
                TextRenderer.DrawText(g, it.Label, Theme.F(7.8f), textRect, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                if (i == 2)
                {
                    using (Pen p = new Pen(Theme.Line, 1))
                        g.DrawLine(p, 18, it.Rect.Bottom + 8, 48, it.Rect.Bottom + 8);
                }
            }

            using (Pen p = new Pen(Theme.Line, 1))
                g.DrawLine(p, Width - 1, 0, Width - 1, Height);
        }
    }

    /* ==================== 窗口按钮 ==================== */

    public class WindowButton : Control
    {
        public string Kind = "close";
        public bool IsMaximized;

        private bool hover;

        public WindowButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Size = new Size(46, 38);
            Cursor = Cursors.Hand;
            BackColor = Theme.Shell;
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = Theme.Shell;
            Color fore = Theme.Text2;

            if (hover)
            {
                if (Kind == "close")
                {
                    bg = Theme.Danger;
                    fore = Color.White;
                }
                else
                {
                    bg = Color.FromArgb(228, 232, 237);
                    fore = Theme.Text;
                }
            }

            using (SolidBrush b = new SolidBrush(bg))
                g.FillRectangle(b, ClientRectangle);

            string icon = Kind == "min" ? "minus" : (Kind == "max" ? (IsMaximized ? "restore" : "square") : "close");
            IconPainter.Draw(g, icon, new Rectangle((Width - 14) / 2, (Height - 14) / 2, 14, 14), fore, 1.4f);
        }
    }

    /* ==================== 提示条 ==================== */

    public class ToastBox : Control
    {
        public ToastBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.F(9f);
            Height = 34;
            Visible = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Page);

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Theme.Round(r, 17))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(42, 48, 56)))
                g.FillPath(b, path);

            TextRenderer.DrawText(g, Text, Font, r, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }
    }

    /* ==================== 页面基类 ==================== */

    public abstract class ViewBase : UserControl
    {
        protected Repo Repo;
        protected MainForm Shell;

        protected ViewBase(Repo repo, MainForm shell)
        {
            Repo = repo;
            Shell = shell;
            Dock = DockStyle.Fill;
            BackColor = Theme.Page;
            Font = Theme.F(9.5f);
        }

        public virtual void OnRefresh() { }
        public virtual void OnShown() { }
    }

    /* ==================== 主窗口 ==================== */

    public class MainForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public readonly Repo Repo;
        public string InitialPage = "persons";
        public string InitialName = "";

        private Panel content;
        private NavRail rail;
        private Panel titleBar;
        private ToastBox toast;
        private Timer toastTimer;
        private WindowButton btnMax;

        private int section;

        public MainForm(Repo repo)
        {
            Repo = repo;
            Text = "人设服装存储器";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1360, 884);
            MinimumSize = new Size(1100, 720);
            BackColor = Theme.LineStrong;
            Padding = new Padding(1);
            Font = Theme.F(9.5f);
            DoubleBuffered = true;
            KeyPreview = true;

            try
            {
                Icon winIcon = LoadWindowIcon();
                if (winIcon != null) Icon = winIcon;
            }
            catch (Exception) { }

            // Dock 布局按「后加的先排」：内容 -> 图标栏 -> 标题栏
            BuildContent();
            BuildRail();
            BuildTitleBar();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateMaxBounds();
        }

        private void UpdateMaxBounds()
        {
            try
            {
                MaximizedBounds = Screen.FromControl(this).WorkingArea;
            }
            catch (Exception) { }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (btnMax != null) btnMax.IsMaximized = WindowState == FormWindowState.Maximized;
            if (btnMax != null) btnMax.Invalidate();
        }

        /* ---------- 无边框：拖动 / 缩放 ---------- */

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;

            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);

                int lp = m.LParam.ToInt32();
                Point screen = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                Point p = PointToClient(screen);
                int b = 6;

                bool left = p.X <= b;
                bool right = p.X >= ClientSize.Width - b;
                bool top = p.Y <= b;
                bool bottom = p.Y >= ClientSize.Height - b;

                if (top && left) m.Result = (IntPtr)13;
                else if (top && right) m.Result = (IntPtr)14;
                else if (bottom && left) m.Result = (IntPtr)16;
                else if (bottom && right) m.Result = (IntPtr)17;
                else if (left) m.Result = (IntPtr)10;
                else if (right) m.Result = (IntPtr)11;
                else if (top) m.Result = (IntPtr)12;
                else if (bottom) m.Result = (IntPtr)15;
                else m.Result = (IntPtr)1;
                return;
            }

            base.WndProc(ref m);
        }

        /* ---------- 标题栏 ---------- */

        private void BuildTitleBar()
        {
            titleBar = new Panel();
            titleBar.Dock = DockStyle.Top;
            titleBar.Height = 38;
            titleBar.BackColor = Theme.Shell;
            titleBar.Paint += new PaintEventHandler(DrawTitleBar);
            titleBar.MouseDown += new MouseEventHandler(TitleBar_MouseDown);
            titleBar.MouseDoubleClick += new MouseEventHandler(TitleBar_DoubleClick);

            WindowButton close = new WindowButton();
            close.Kind = "close";
            close.Dock = DockStyle.Right;
            close.Click += delegate { Close(); };

            btnMax = new WindowButton();
            btnMax.Kind = "max";
            btnMax.Dock = DockStyle.Right;
            btnMax.Click += delegate
            {
                if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
                else
                {
                    UpdateMaxBounds();
                    WindowState = FormWindowState.Maximized;
                }
            };

            WindowButton min = new WindowButton();
            min.Kind = "min";
            min.Dock = DockStyle.Right;
            min.Click += delegate { WindowState = FormWindowState.Minimized; };

            // Dock=Right 是「后加的先排」，所以倒着加：最小化 → 最大化 → 关闭（关闭在最右）
            titleBar.Controls.Add(min);
            titleBar.Controls.Add(btnMax);
            titleBar.Controls.Add(close);

            Controls.Add(titleBar);
        }

        private static Image appIcon;
        private static bool appIconTried;

        /// <summary>图标目录：exe 同级的 ico 文件夹，换图标直接改这里的文件就行</summary>
        public static string IconFolder
        {
            get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ico"); }
        }

        private static string FindIconFile(string ext)
        {
            try
            {
                string dir = IconFolder;
                if (!System.IO.Directory.Exists(dir)) return null;

                string named = System.IO.Path.Combine(dir, "图标" + ext);
                if (System.IO.File.Exists(named)) return named;

                string[] files = System.IO.Directory.GetFiles(dir, "*" + ext);
                if (files.Length > 0) return files[0];
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>标题栏用的图片：优先 ico\图标.png，没有就用 ico 里的 .ico 转一张</summary>
        public static Image AppIcon()
        {
            if (appIconTried) return appIcon;
            appIconTried = true;

            // 先看 ico 文件夹（方便随时替换）
            try
            {
                string png = FindIconFile(".png");
                if (png != null)
                {
                    // 不能锁住文件，先读进内存
                    byte[] bytes = System.IO.File.ReadAllBytes(png);
                    using (System.IO.MemoryStream ms = new System.IO.MemoryStream(bytes))
                        appIcon = Image.FromStream(ms);
                    return appIcon;
                }

                string ico = FindIconFile(".ico");
                if (ico != null)
                {
                    using (Icon icon = new Icon(ico, 128, 128))
                        appIcon = icon.ToBitmap();
                    return appIcon;
                }
            }
            catch (Exception) { }

            // 兜底：exe 里内嵌的那张
            try
            {
                System.IO.Stream s = typeof(Program).Assembly.GetManifestResourceStream("appicon.png");
                if (s != null)
                {
                    using (s) appIcon = Image.FromStream(s);
                }
            }
            catch (Exception) { }

            return appIcon;
        }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        /// <summary>任务栏 / Alt+Tab 用的窗口图标：优先 ico\图标.ico</summary>
        private static Icon LoadWindowIcon()
        {
            try
            {
                string icoPath = FindIconFile(".ico");
                if (icoPath != null) return new Icon(icoPath, 128, 128);

                // 没有外置 ico 就用 exe 内嵌的那个
                Icon builtIn = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (builtIn != null) return builtIn;

                Image img = AppIcon();
                if (img == null) return null;

                Bitmap bmp = img as Bitmap;
                bool own = false;
                if (bmp == null)
                {
                    bmp = new Bitmap(img);
                    own = true;
                }

                IntPtr h = bmp.GetHicon();
                try
                {
                    using (Icon tmp = Icon.FromHandle(h))
                        return (Icon)tmp.Clone();
                }
                finally
                {
                    DestroyIcon(h);
                    if (own) bmp.Dispose();
                }
            }
            catch (Exception) { }
            return null;
        }

        private void DrawTitleBar(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Shell);

            using (Pen p = new Pen(Theme.Line, 1))
                g.DrawLine(p, 0, titleBar.Height - 1, titleBar.Width, titleBar.Height - 1);

            // 左上角图标
            Rectangle mark = new Rectangle(13, 8, 22, 22);
            Image logo = AppIcon();
            if (logo != null)
            {
                GraphicsState state = g.Save();
                using (GraphicsPath path = Theme.Round(mark, 6))
                {
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(logo, mark);
                }
                g.Restore(state);
            }
            else
            {
                using (GraphicsPath path = Theme.Round(mark, 5))
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    g.FillPath(b, path);
                TextRenderer.DrawText(g, "人", Theme.FB(7.5f), mark, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            TextRenderer.DrawText(g, "人设服装存储器", Theme.FB(9.5f),
                new Point(44, 11), Theme.Text);
        }

        private void TitleBar_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            ReleaseCapture();
            SendMessage(Handle, 0x00A1, (IntPtr)2, IntPtr.Zero);
        }

        private void TitleBar_DoubleClick(object sender, MouseEventArgs e)
        {
            if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
            else
            {
                UpdateMaxBounds();
                WindowState = FormWindowState.Maximized;
            }
        }

        /* ---------- 图标栏 ---------- */

        private void BuildRail()
        {
            rail = new NavRail();
            rail.Dock = DockStyle.Left;
            rail.NavClicked += delegate (int idx)
            {
                switch (idx)
                {
                    case 0: GoPersons(); break;
                    case 1: GoClothes(); break;
                    case 2: GoOutfit(); break;
                    case 3: GoTagSwap(); break;
                    default: RefreshAll(); break;
                }
            };
            Controls.Add(rail);
        }

        /* ---------- 内容区 ---------- */

        private void BuildContent()
        {
            content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Theme.Page;
            content.Padding = new Padding(20, 16, 20, 18);
            Controls.Add(content);

            toast = new ToastBox();
            toast.Visible = false;
            Controls.Add(toast);
            toast.BringToFront();

            toastTimer = new Timer();
            toastTimer.Interval = 1800;
            toastTimer.Tick += delegate
            {
                toastTimer.Stop();
                toast.Visible = false;
            };
        }

        public void Toast(string message)
        {
            if (string.IsNullOrEmpty(message) || toast == null) return;

            toast.Text = message;
            int w = TextRenderer.MeasureText(message, toast.Font).Width + 40;
            toast.Size = new Size(Math.Min(560, Math.Max(180, w)), 34);
            toast.Left = rail.Right + (ClientSize.Width - rail.Right - toast.Width) / 2;
            toast.Top = ClientSize.Height - 62;
            toast.Visible = true;
            toast.BringToFront();

            toastTimer.Stop();
            toastTimer.Start();
        }

        public void Navigate(Control view)
        {
            content.SuspendLayout();

            List<Control> olds = new List<Control>();
            foreach (Control c in content.Controls) olds.Add(c);
            content.Controls.Clear();
            foreach (Control c in olds) c.Dispose();

            view.Dock = DockStyle.Fill;
            content.Controls.Add(view);
            content.ResumeLayout();

            ViewBase vb = view as ViewBase;
            if (vb != null) vb.OnShown();
        }

        public void GoPersons()
        {
            section = 0;
            rail.Active = 0;
            rail.Invalidate();
            Navigate(new PersonListView(Repo, this));
        }

        public void GoClothes()
        {
            section = 1;
            rail.Active = 1;
            rail.Invalidate();
            Navigate(new ClothingListView(Repo, this));
        }

        public void GoOutfit()
        {
            section = 2;
            rail.Active = 2;
            rail.Invalidate();
            Navigate(new OutfitView(Repo, this));
        }

        public void GoTagSwap()
        {
            section = 3;
            rail.Active = 3;
            rail.Invalidate();
            Navigate(new TagSwapView(Repo, this));
        }

        public void RefreshAll()
        {
            Repo.Reload();
            if (section == 0) GoPersons();
            else if (section == 1) GoClothes();
            else if (section == 2) GoOutfit();
            else GoTagSwap();

            Toast("已同步：" + Repo.Persons.Count + " 套人设 / " + Repo.Clothings.Count + " 套服装");
        }

        public void ApplyInitialPage()
        {
            switch (InitialPage)
            {
                case "clothes":
                    GoClothes();
                    break;
                case "outfit":
                    GoOutfit();
                    break;
                case "tagswap":
                    GoTagSwap();
                    break;
                case "person":
                    {
                        Person p = Repo.Persons.Find(delegate (Person x) { return x.Name == InitialName; });
                        GoPersons();
                        if (p != null) Navigate(new PersonEditView(Repo, this, p));
                        else if (string.IsNullOrEmpty(InitialName)) Navigate(new PersonEditView(Repo, this, null));
                        break;
                    }
                case "viewer":
                    {
                        Clothing c = Repo.Clothings.Find(delegate (Clothing x) { return x.Name == InitialName; });
                        GoClothes();
                        if (c != null) Navigate(new ClothingViewerView(Repo, this, c));
                        break;
                    }
                case "clothing-edit":
                    {
                        Clothing c = Repo.Clothings.Find(delegate (Clothing x) { return x.Name == InitialName; });
                        GoClothes();
                        if (c != null) Navigate(new ClothingEditView(Repo, this, c));
                        else if (string.IsNullOrEmpty(InitialName)) Navigate(new ClothingEditView(Repo, this, null));
                        break;
                    }
                default:
                    GoPersons();
                    break;
            }
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory;
            Repo repo = new Repo(root);
            Translator.Load(root);

            if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
            {
                Environment.ExitCode = SelfTest.Run();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += delegate (object s, System.Threading.ThreadExceptionEventArgs e)
            {
                ReportError(root, e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs e)
            {
                ReportError(root, e.ExceptionObject as Exception);
            };

            try
            {
                repo.CleanTemp();
                repo.EnsureFolders();
                repo.Reload();
            }
            catch (Exception ex)
            {
                ReportError(root, ex);
            }

            MainForm form = new MainForm(repo);
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--page", StringComparison.OrdinalIgnoreCase))
                    form.InitialPage = args[i + 1];
                else if (string.Equals(args[i], "--name", StringComparison.OrdinalIgnoreCase))
                    form.InitialName = args[i + 1];
            }
            form.ApplyInitialPage();

            Application.Run(form);
        }

        private static void ReportError(string root, Exception ex)
        {
            if (ex == null) return;
            try
            {
                string log = System.IO.Path.Combine(root, "错误日志.txt");
                System.IO.File.AppendAllText(log,
                    "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + ex.ToString() + Environment.NewLine + Environment.NewLine,
                    new System.Text.UTF8Encoding(false));
            }
            catch (Exception) { }

            MessageBox.Show("出错了：" + ex.Message + Environment.NewLine + Environment.NewLine +
                            "详细信息已写入 exe 所在文件夹的「错误日志.txt」。",
                            "人设服装存储器", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
