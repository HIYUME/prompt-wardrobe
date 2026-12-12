using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Kisegae
{
    /* ==================== 翻译 ==================== */

    public static class Translator
    {
        public static readonly Dictionary<string, string> Dict =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string ApiUrl = "";
        public static string ApiKey = "";
        public static string ApiModel = "";
        public static string LastError = "";

        public static void Load(string root)
        {
            Dict.Clear();
            ApiUrl = ""; ApiKey = ""; ApiModel = "";

            try
            {
                string dictFile = Path.Combine(root, "翻译词典.txt");
                if (File.Exists(dictFile))
                {
                    foreach (string line in File.ReadAllLines(dictFile, Encoding.UTF8))
                    {
                        string s = line.Trim();
                        if (s.Length == 0 || s.StartsWith("#")) continue;
                        int p = s.IndexOf('=');
                        if (p <= 0) continue;
                        string k = s.Substring(0, p).Trim();
                        string v = s.Substring(p + 1).Trim();
                        if (k.Length > 0 && v.Length > 0) Dict[k] = v;
                    }
                }

                string cfgFile = Path.Combine(root, "翻译设置.txt");
                if (File.Exists(cfgFile))
                {
                    foreach (string line in File.ReadAllLines(cfgFile, Encoding.UTF8))
                    {
                        string s = line.Trim();
                        if (s.Length == 0 || s.StartsWith("#")) continue;
                        int p = s.IndexOf('=');
                        if (p <= 0) continue;
                        string k = s.Substring(0, p).Trim();
                        string v = s.Substring(p + 1).Trim();
                        if (k == "地址") ApiUrl = v;
                        else if (k == "密钥") ApiKey = v;
                        else if (k == "模型") ApiModel = v;
                    }
                }
            }
            catch (Exception) { }

            if (ApiModel.Length == 0) ApiModel = "deepseek-chat";
        }

        public static bool ApiReady
        {
            get { return ApiUrl.Length > 0; }
        }

        public static string TryLocal(string word)
        {
            if (string.IsNullOrEmpty(word)) return null;
            string v;
            if (Dict.TryGetValue(word.Trim(), out v)) return v;
            return null;
        }

        /// <summary>批量走 API；返回 原文 -> 译文，失败返回 null</summary>
        public static Dictionary<string, string> TranslateBatch(List<string> words)
        {
            LastError = "";
            if (!ApiReady || words == null || words.Count == 0) return null;

            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < words.Count; i++) sb.AppendLine(words[i]);

                string system = "你是绘画提示词翻译器。用户会给多行英文 tag，请逐行翻译成简体中文，" +
                                "保持行数完全一致，每行输出格式为：原文 ||| 译文。不要额外解释，不要编号。";

                Dictionary<string, object> payload = new Dictionary<string, object>();
                payload["model"] = ApiModel;
                payload["temperature"] = 0.2;
                payload["messages"] = new object[]
                {
                    new Dictionary<string, object> { { "role", "system" }, { "content", system } },
                    new Dictionary<string, object> { { "role", "user" }, { "content", sb.ToString() } }
                };

                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 4 * 1024 * 1024;
                string body = ser.Serialize(payload);

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ApiUrl);
                req.Method = "POST";
                req.ContentType = "application/json";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 30000;
                if (ApiKey.Length > 0) req.Headers["Authorization"] = "Bearer " + ApiKey;

                byte[] data = Encoding.UTF8.GetBytes(body);
                req.ContentLength = data.Length;
                using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);

                string respText;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    respText = reader.ReadToEnd();

                Dictionary<string, object> root = ser.DeserializeObject(respText) as Dictionary<string, object>;
                if (root == null) { LastError = "返回格式看不懂"; return null; }

                object choicesObj;
                if (!root.TryGetValue("choices", out choicesObj)) { LastError = "返回里没有 choices"; return null; }

                object[] choices = choicesObj as object[];
                if (choices == null || choices.Length == 0) { LastError = "choices 是空的"; return null; }

                Dictionary<string, object> first = choices[0] as Dictionary<string, object>;
                Dictionary<string, object> message = first["message"] as Dictionary<string, object>;
                string content = message["content"] as string;
                if (string.IsNullOrEmpty(content)) { LastError = "content 为空"; return null; }

                Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = content.Replace("\r", "").Split('\n');
                foreach (string raw in lines)
                {
                    string line = raw.Trim();
                    if (line.Length == 0) continue;

                    int p = line.IndexOf("|||", StringComparison.Ordinal);
                    if (p <= 0) continue;

                    string k = line.Substring(0, p).Trim().Trim('`', '"', ' ');
                    string v = line.Substring(p + 3).Trim().Trim('`', '"', ' ');
                    if (k.Length > 0 && v.Length > 0) map[k] = v;
                }

                if (map.Count == 0) { LastError = "没解析到译文"; return null; }
                return map;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return null;
            }
        }
    }

    /* ==================== tag 气泡 ==================== */

    public class TagChip : Control
    {
        public string Value = "";
        public string Translation;
        public bool Selected;
        public event EventHandler VisualChanged;
        public event EventHandler CloseClicked;

        private bool hoverClose;

        public TagChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = Theme.F(9f);
        }

        public void Resize2Self()
        {
            int w = TextRenderer.MeasureText(Value, Font).Width + 20 + 16;   // 文字 + 内边距 + ×
            if (Translation != null)
            {
                int tw = TextRenderer.MeasureText(Translation, Theme.F(7.8f)).Width + 20;
                if (tw > w) w = tw;
                Height = 44;
            }
            else
            {
                Height = 28;
            }
            if (w < 44) w = 44;
            if (w > 360) w = 360;
            Width = w;
            Invalidate();
        }

        private Rectangle CloseRect()
        {
            return new Rectangle(Width - 20, (Translation == null ? 0 : 0) + 7, 14, 14);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool over = CloseRect().Contains(e.Location);
            if (over != hoverClose)
            {
                hoverClose = over;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverClose)
            {
                hoverClose = false;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (CloseRect().Contains(e.Location))
            {
                if (CloseClicked != null) CloseClicked(this, EventArgs.Empty);
                return;
            }
            Selected = !Selected;
            Invalidate();
            if (VisualChanged != null) VisualChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.BackgroundOf(Parent));

            int h = Height - 1;
            Rectangle r = new Rectangle(0, 0, Width - 1, h);

            Color fill = Selected ? Theme.AccentSoft : Theme.SurfaceAlt;
            Color border = Selected ? Theme.Accent : Theme.Line;
            Color fore = Selected ? Theme.AccentDark : Theme.Text;

            using (System.Drawing.Drawing2D.GraphicsPath path = Theme.Round(r, 7))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                using (Pen p = new Pen(border, Selected ? 1.4f : 1f)) g.DrawPath(p, path);
            }

            int textW = Width - 20 - 16;
            TextRenderer.DrawText(g, Value, Font, new Rectangle(10, 0, textW, Translation == null ? h : 26),
                fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            if (Translation != null)
            {
                TextRenderer.DrawText(g, Translation, Theme.F(7.8f), new Rectangle(10, 22, Width - 20, 18),
                    Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            // 关闭 ×
            Rectangle cr = CloseRect();
            Color xc = hoverClose ? Theme.Danger : Theme.Muted;
            using (Pen p = new Pen(xc, 1.4f))
            {
                g.DrawLine(p, cr.X + 3, cr.Y + 3, cr.X + 10, cr.Y + 10);
                g.DrawLine(p, cr.X + 10, cr.Y + 3, cr.X + 3, cr.Y + 10);
            }
        }
    }

    /* ==================== 一键换装 ==================== */

    public class TagSwapView : ViewBase
    {
        private Field inputField;
        private FlowLayoutPanel chipsPanel;
        private PillButton translateButton;
        private Label leftHint;

        private Selector categorySel;
        private ListBox clothingList;
        private PictureBox clothingPic;
        private Image clothingImage;

        private Field resultField;
        private Label resultHint;
        private PillButton copyButton;
        private Label midHint;

        private readonly List<string> chips = new List<string>();
        private List<List<string>> lines = new List<List<string>>();
        private readonly List<LineBreakChip> breakChips = new List<LineBreakChip>();
        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> translations =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private List<Clothing> shown = new List<Clothing>();
        private Clothing current;

        private string filter = "全部";
        private readonly List<string> filterValues = new List<string>();
        private bool building;
        private System.Windows.Forms.Timer parseTimer;

        private PillButton autoButton;
        private PillButton weightUpButton;
        private PillButton weightDownButton;
        private PillButton deleteButton;
        private TranslateConfig transCfg;
        private bool translating;
        private string appRoot;

        public TagSwapView(Repo repo, MainForm shell) : base(repo, shell)
        {
            appRoot = repo.Root;
            transCfg = TranslateConfig.Load(appRoot);
            Translator.Load(appRoot);

            Build();
            FillCategories();
            ReloadClothingList();
            UpdateResult();
            UpdateAutoButton();
            UpdateSelectionTools();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeClothingImage();
            base.Dispose(disposing);
        }

        public override void OnShown()
        {
            UpdateAutoButton();
            UpdateSelectionTools();
        }

        /* ---------------- 界面 ---------------- */

        private void Build()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 56;
            header.BackColor = Theme.Page;

            Label title = Theme.Heading("一键换装", 14f);
            title.Location = new Point(2, 10);
            header.Controls.Add(title);

            Label sub = Theme.Caption("左边贴 tag → 点选要替换的气泡 → 中间选服装 → 右边出结果");
            sub.Location = new Point(84, 17);
            header.Controls.Add(sub);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 3;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 31f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.Padding = new Padding(0, 4, 0, 0);

            body.Controls.Add(BuildLeft(), 0, 0);
            body.Controls.Add(BuildMiddle(), 1, 0);
            body.Controls.Add(BuildRight(), 2, 0);

            Controls.Add(body);
            Controls.Add(header);
        }

        private Panel BuildLeft()
        {
            RoundPanel card = Theme.Card(14, 10);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, 8, 0);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 30;
            bar.BackColor = Color.Transparent;

            Label lab = Theme.Heading("① 原始 tag", 10.5f);
            lab.Location = new Point(0, 6);
            bar.Controls.Add(lab);

            FlowLayoutPanel barActs = new FlowLayoutPanel();
            barActs.FlowDirection = FlowDirection.RightToLeft;
            barActs.WrapContents = false;
            barActs.AutoSize = true;
            barActs.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            barActs.Dock = DockStyle.Right;
            barActs.BackColor = Color.Transparent;
            barActs.Padding = new Padding(0, 3, 0, 0);

            PillButton settingsBtn = Theme.Button("设置", null, ButtonKind.Tool);
            settingsBtn.AutoSizeWidth = false;
            settingsBtn.Width = 50;
            settingsBtn.Height = 24;
            settingsBtn.Click += delegate { OpenSettings(); };
            barActs.Controls.Add(settingsBtn);

            translateButton = Theme.Button("一键翻译", "text", ButtonKind.Tool);
            translateButton.AutoSizeWidth = false;
            translateButton.Width = 84;
            translateButton.Height = 24;
            translateButton.Click += delegate { TranslateAll(); };
            barActs.Controls.Add(translateButton);

            bar.Controls.Add(barActs);

            inputField = new Field("粘贴或输入 tag（逗号分隔，换行会保留）", true, 96);
            inputField.Dock = DockStyle.Top;
            inputField.Margin = new Padding(0, 4, 0, 8);
            parseTimer = new System.Windows.Forms.Timer();
            parseTimer.Interval = 350;
            parseTimer.Tick += delegate
            {
                parseTimer.Stop();
                RebuildChips();
            };

            inputField.Box.TextChanged += delegate
            {
                if (building) return;
                parseTimer.Stop();
                parseTimer.Start();
            };

            Panel tools = new Panel();
            tools.Dock = DockStyle.Top;
            tools.Height = 32;
            tools.BackColor = Color.Transparent;

            FlowLayoutPanel toolsFlow = new FlowLayoutPanel();
            toolsFlow.FlowDirection = FlowDirection.LeftToRight;
            toolsFlow.WrapContents = false;
            toolsFlow.AutoSize = true;
            toolsFlow.Location = new Point(0, 2);
            toolsFlow.BackColor = Color.Transparent;
            tools.Controls.Add(toolsFlow);

            autoButton = Theme.Button("自动翻译：关", null, ButtonKind.Tool);
            autoButton.AutoSizeWidth = false;
            autoButton.Width = 96;
            autoButton.Height = 26;
            autoButton.Click += delegate { ToggleAutoTranslate(); };
            toolsFlow.Controls.Add(autoButton);

            PillButton favSave = Theme.Button("收藏当前", null, ButtonKind.Tool);
            favSave.AutoSizeWidth = false;
            favSave.Width = 78;
            favSave.Height = 26;
            favSave.Margin = new Padding(6, 0, 0, 0);
            favSave.Click += delegate { SaveFavorite(); };
            toolsFlow.Controls.Add(favSave);

            PillButton favOpen = Theme.Button("收藏夹", null, ButtonKind.Tool);
            favOpen.AutoSizeWidth = false;
            favOpen.Width = 64;
            favOpen.Height = 26;
            favOpen.Margin = new Padding(6, 0, 0, 0);
            favOpen.Click += delegate { OpenFavorites(); };
            toolsFlow.Controls.Add(favOpen);

            weightUpButton = Theme.Button("权重+", null, ButtonKind.Tool);
            weightUpButton.AutoSizeWidth = false;
            weightUpButton.Width = 60;
            weightUpButton.Height = 26;
            weightUpButton.Margin = new Padding(6, 0, 0, 0);
            weightUpButton.Click += delegate { AdjustWeight(0.1); };
            toolsFlow.Controls.Add(weightUpButton);

            weightDownButton = Theme.Button("权重−", null, ButtonKind.Tool);
            weightDownButton.AutoSizeWidth = false;
            weightDownButton.Width = 60;
            weightDownButton.Height = 26;
            weightDownButton.Margin = new Padding(6, 0, 0, 0);
            weightDownButton.Click += delegate { AdjustWeight(-0.1); };
            toolsFlow.Controls.Add(weightDownButton);

            deleteButton = Theme.Button("删除", null, ButtonKind.Tool);
            deleteButton.AutoSizeWidth = false;
            deleteButton.Width = 50;
            deleteButton.Height = 26;
            deleteButton.Margin = new Padding(6, 0, 0, 0);
            deleteButton.Click += delegate { DeleteSelected(); };
            toolsFlow.Controls.Add(deleteButton);

            chipsPanel = new FlowLayoutPanel();
            chipsPanel.Dock = DockStyle.Fill;
            chipsPanel.AutoScroll = true;
            chipsPanel.WrapContents = true;
            chipsPanel.FlowDirection = FlowDirection.LeftToRight;
            chipsPanel.BackColor = Color.Transparent;
            chipsPanel.Padding = new Padding(0, 2, 0, 2);
            chipsPanel.Resize += delegate { ResizeBreakChips(); };

            leftHint = new Label();
            leftHint.Dock = DockStyle.Bottom;
            leftHint.Height = 22;
            leftHint.Font = Theme.F(8.3f);
            leftHint.ForeColor = Theme.Muted;
            leftHint.TextAlign = ContentAlignment.MiddleLeft;
            leftHint.AutoEllipsis = true;
            leftHint.Text = "点气泡选中／取消，× 删除；选中后会显示中文翻译";

            card.Controls.Add(chipsPanel);
            card.Controls.Add(leftHint);
            card.Controls.Add(tools);
            card.Controls.Add(inputField);
            card.Controls.Add(bar);
            return card;
        }

        private Panel BuildMiddle()
        {
            RoundPanel card = Theme.Card(14, 10);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(8, 0, 8, 0);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 30;
            bar.BackColor = Color.Transparent;

            Label lab = Theme.Heading("② 选择服装", 10.5f);
            lab.Location = new Point(0, 6);
            bar.Controls.Add(lab);

            midHint = new Label();
            midHint.AutoSize = true;
            midHint.Font = Theme.F(8.3f);
            midHint.ForeColor = Theme.Muted;
            midHint.Location = new Point(96, 9);
            bar.Controls.Add(midHint);

            categorySel = new Selector();
            categorySel.Dock = DockStyle.Top;
            categorySel.Height = 32;
            categorySel.Placeholder = "全部预设库";
            categorySel.SelectionChanged += delegate { ReloadClothingList(); };

            clothingList = new ListBox();
            clothingList.Dock = DockStyle.Fill;
            clothingList.BorderStyle = BorderStyle.None;
            clothingList.Font = Theme.F(9f);
            clothingList.BackColor = Theme.SurfaceAlt;
            clothingList.IntegralHeight = false;
            clothingList.DrawMode = DrawMode.OwnerDrawFixed;
            clothingList.ItemHeight = 26;
            clothingList.DrawItem += ClothingList_DrawItem;
            clothingList.SelectedIndexChanged += delegate { OnClothingPicked(); };

            clothingPic = new PictureBox();
            clothingPic.Dock = DockStyle.Bottom;
            clothingPic.Height = 150;
            clothingPic.SizeMode = PictureBoxSizeMode.Zoom;
            clothingPic.BackColor = Theme.ImageBg;

            card.Controls.Add(clothingList);
            card.Controls.Add(categorySel);
            card.Controls.Add(clothingPic);
            card.Controls.Add(bar);

            // Dock 顺序修正：preview 在底部、selector 在标题下方
            clothingPic.Dock = DockStyle.Bottom;
            return card;
        }

        private Panel BuildRight()
        {
            RoundPanel card = Theme.Card(14, 10);
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(8, 0, 0, 0);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 30;
            bar.BackColor = Color.Transparent;

            Label lab = Theme.Heading("③ 生成结果", 10.5f);
            lab.Location = new Point(0, 6);
            bar.Controls.Add(lab);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 38;
            bottom.BackColor = Color.Transparent;

            copyButton = Theme.Button("复制", "copy", ButtonKind.Primary);
            copyButton.AutoSizeWidth = false;
            copyButton.Width = 92;
            copyButton.Dock = DockStyle.Right;
            copyButton.Click += delegate { CopyResult(); };
            bottom.Controls.Add(copyButton);

            resultHint = new Label();
            resultHint.Dock = DockStyle.Fill;
            resultHint.Font = Theme.F(8.3f);
            resultHint.ForeColor = Theme.Muted;
            resultHint.TextAlign = ContentAlignment.MiddleLeft;
            resultHint.AutoEllipsis = true;
            bottom.Controls.Add(resultHint);
            resultHint.BringToFront();

            resultField = new Field("替换后的 tag", true, 200);
            resultField.Dock = DockStyle.Fill;
            resultField.SetReadOnly(true);
            resultField.Margin = new Padding(0, 4, 0, 8);

            card.Controls.Add(resultField);
            card.Controls.Add(bottom);
            card.Controls.Add(bar);
            return card;
        }

        /* ---------------- 数据结构 ---------------- */

        /// <summary>按行解析：换行保留成独立的一行，行内再按逗号拆 tag</summary>
        private List<List<string>> ParseLines()
        {
            List<List<string>> result = new List<List<string>>();
            string text = inputField.Box.Text;
            if (string.IsNullOrEmpty(text)) return result;

            string[] rawLines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            foreach (string raw in rawLines)
            {
                List<string> line = new List<string>();
                string[] parts = raw.Split(new char[] { ',', '，', ';', '；', '、' },
                                           StringSplitOptions.RemoveEmptyEntries);
                foreach (string p in parts)
                {
                    string t = p.Trim().Trim('，', ',', ' ');
                    if (t.Length > 0) line.Add(t);
                }
                if (line.Count > 0) result.Add(line);
            }
            return result;
        }

        /// <summary>把「按行」的结构还原成文本（行内逗号分隔，行间换行）</summary>
        private string LinesToText(List<List<string>> ls)
        {
            List<string> lineStrings = new List<string>();
            foreach (List<string> line in ls)
                lineStrings.Add(string.Join(", ", line.ToArray()));
            return string.Join("\r\n", lineStrings.ToArray());
        }

        private void RebuildChips()
        {
            lines = ParseLines();

            List<string> tags = new List<string>();
            foreach (List<string> line in lines) tags.AddRange(line);

            chips.Clear();
            chips.AddRange(tags);

            // 清理已经不存在的选中项
            List<string> drop = new List<string>();
            foreach (string s in selected)
                if (!Contains(tags, s)) drop.Add(s);
            foreach (string d in drop) selected.Remove(d);

            RenderChips();
            UpdateResult();
            TryAutoTranslate();
        }

        private static bool Contains(List<string> list, string s)
        {
            foreach (string x in list)
                if (string.Equals(x, s, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void RenderChips()
        {
            chipsPanel.SuspendLayout();
            foreach (Control c in chipsPanel.Controls) c.Dispose();
            chipsPanel.Controls.Clear();
            breakChips.Clear();

            for (int li = 0; li < lines.Count; li++)
            {
                foreach (string tag in lines[li])
                {
                    string t = tag;
                    TagChip chip = new TagChip();
                    chip.Value = t;
                    string tr;
                    if (translations.TryGetValue(t, out tr)) chip.Translation = tr;
                    chip.Selected = selected.Contains(t);
                    chip.Margin = new Padding(0, 0, 8, 8);
                    chip.VisualChanged += delegate { ToggleSelect(t); };
                    chip.CloseClicked += delegate { RemoveTag(t); };
                    chip.Resize2Self();
                    chipsPanel.Controls.Add(chip);
                }

                if (li < lines.Count - 1)
                {
                    LineBreakChip br = new LineBreakChip();
                    br.Margin = new Padding(0, 0, 0, 8);
                    br.Width = BreakChipWidth();
                    chipsPanel.Controls.Add(br);
                    breakChips.Add(br);
                }
            }
            chipsPanel.ResumeLayout();

            leftHint.Text = chips.Count == 0
                ? "粘贴 tag 后会自动拆成气泡（换行会保留）"
                : "共 " + chips.Count + " 个 tag / " + lines.Count + " 行，已选 " + selected.Count + " 个";
            UpdateSelectionTools();
        }

        private int BreakChipWidth()
        {
            int w = chipsPanel.ClientSize.Width - chipsPanel.Padding.Horizontal - 24;
            if (w < 160) w = 160;
            return w;
        }

        private void ResizeBreakChips()
        {
            if (breakChips.Count == 0) return;
            int w = BreakChipWidth();
            foreach (LineBreakChip br in breakChips)
                if (!br.IsDisposed) br.Width = w;
        }

        private void ToggleSelect(string tag)
        {
            if (selected.Contains(tag)) selected.Remove(tag);
            else selected.Add(tag);
            leftHint.Text = "共 " + chips.Count + " 个 tag，已选 " + selected.Count + " 个";
            UpdateSelectionTools();
            UpdateResult();
        }

        private void RemoveTag(string tag)
        {
            bool removed = false;
            for (int i = 0; i < lines.Count && !removed; i++)
            {
                for (int j = 0; j < lines[i].Count; j++)
                {
                    if (string.Equals(lines[i][j], tag, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i].RemoveAt(j);
                        removed = true;
                        break;
                    }
                }
            }
            if (!removed) return;

            selected.Remove(tag);
            ApplyLines(lines, selected);
        }

        /* ---------------- 服装列表 ---------------- */

        private void FillCategories()
        {
            filterValues.Clear();
            List<string> labels = new List<string>();
            labels.Add("全部");
            filterValues.Add("全部");

            bool hasLoose = false;
            foreach (Clothing c in Repo.Clothings)
                if (string.IsNullOrEmpty(c.Category)) hasLoose = true;

            if (hasLoose)
            {
                labels.Add("（未分配预设库）");
                filterValues.Add("__none__");
            }
            foreach (string c in Repo.Categories)
            {
                labels.Add(c);
                filterValues.Add(c);
            }

            categorySel.Items = labels.ToArray();
            categorySel.SelectedIndex = 0;
            filter = "全部";
        }

        private void ReloadClothingList()
        {
            int sel = categorySel.SelectedIndex;
            filter = (sel >= 0 && sel < filterValues.Count) ? filterValues[sel] : "全部";

            shown = new List<Clothing>();
            foreach (Clothing c in Repo.Clothings)
            {
                if (filter != "全部")
                {
                    if (filter == "__none__")
                    {
                        if (!string.IsNullOrEmpty(c.Category)) continue;
                    }
                    else if (c.Category != filter) continue;
                }
                shown.Add(c);
            }

            clothingList.BeginUpdate();
            clothingList.Items.Clear();
            foreach (Clothing c in shown) clothingList.Items.Add(c.Name);
            clothingList.EndUpdate();

            midHint.Text = "共 " + shown.Count + " 套";
            if (clothingList.Items.Count > 0) clothingList.SelectedIndex = 0;
            else { current = null; DisposeClothingImage(); UpdateResult(); }
        }

        private void ClothingList_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= clothingList.Items.Count) return;

            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush b = new SolidBrush(sel ? Theme.AccentSoft : Theme.SurfaceAlt))
                e.Graphics.FillRectangle(b, e.Bounds);

            if (sel)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(b, new Rectangle(e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8));
            }

            TextRenderer.DrawText(e.Graphics, clothingList.Items[e.Index].ToString(), clothingList.Font,
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                sel ? Theme.Accent : Theme.Text2,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void OnClothingPicked()
        {
            int i = clothingList.SelectedIndex;
            current = (i >= 0 && i < shown.Count) ? shown[i] : null;

            DisposeClothingImage();
            if (current != null && !string.IsNullOrEmpty(current.Cover))
                clothingImage = ThumbCache.LoadFit(current.Cover, 900, 900);
            clothingPic.Image = clothingImage;

            UpdateResult();
        }

        private void DisposeClothingImage()
        {
            if (clothingImage != null)
            {
                Image old = clothingImage;
                clothingImage = null;
                clothingPic.Image = null;
                old.Dispose();
            }
        }

        /* ---------------- 结果 ---------------- */

        private void UpdateResult()
        {
            if (resultField == null) return;

            List<string> picked = new List<string>();
            foreach (string t in chips)
                if (selected.Contains(t)) picked.Add(t);

            if (picked.Count == 0)
            {
                resultField.Text = LinesToText(lines);
                resultHint.Text = "没有选中任何气泡，结果＝原样（换行也保留）";
                return;
            }

            if (current == null)
            {
                resultField.Text = LinesToText(lines);
                resultHint.Text = "选了 " + picked.Count + " 个 tag，但中间还没选服装";
                return;
            }

            List<string> clothTags = TagUtil.Split(current.Tags);
            if (clothTags.Count == 0)
            {
                resultField.Text = LinesToText(lines);
                resultHint.Text = "「" + current.Name + "」还没有 tag";
                return;
            }

            List<List<string>> outLines = new List<List<string>>();
            bool inserted = false;

            foreach (List<string> line in lines)
            {
                List<string> outLine = new List<string>();
                foreach (string t in line)
                {
                    if (selected.Contains(t))
                    {
                        if (!inserted)
                        {
                            foreach (string ct in clothTags) outLine.Add(ct);
                            inserted = true;
                        }
                        continue;
                    }
                    outLine.Add(t);
                }
                if (outLine.Count > 0) outLines.Add(outLine);
            }

            resultField.Text = LinesToText(outLines);
            resultHint.Text = "已把 " + picked.Count + " 个 tag 换成「" + current.Name + "」的 " +
                              clothTags.Count + " 个 tag（行结构保留）";
        }

        private void CopyResult()
        {
            if (string.IsNullOrEmpty(resultField.Text))
            {
                Shell.Toast("还没有结果");
                return;
            }
            try
            {
                Clipboard.SetText(resultField.Text);
                Shell.Toast("已复制（" + resultField.Text.Length + " 字）");
            }
            catch (Exception ex)
            {
                Shell.Toast("复制失败：" + ex.Message);
            }
        }

        /* ---------------- 翻译 ---------------- */

        private void TranslateAll()
        {
            TranslateAll(false);
        }

        private void TranslateAll(bool silent)
        {
            if (translating) return;
            if (chips.Count == 0)
            {
                if (!silent) Shell.Toast("先粘贴一段 tag");
                return;
            }

            List<string> todo = new List<string>();
            int local = 0;
            foreach (string t in chips)
            {
                if (translations.ContainsKey(t)) continue;
                string v = Translator.TryLocal(t);
                if (v != null)
                {
                    translations[t] = v;
                    local++;
                }
                else todo.Add(t);
            }

            if (todo.Count == 0)
            {
                if (local > 0)
                {
                    RenderChips();
                    if (!silent) Shell.Toast("本地词典翻译了 " + local + " 条");
                }
                else if (!silent) Shell.Toast("都翻译过了");
                return;
            }

            if (!transCfg.IsReady(transCfg.Provider))
            {
                RenderChips();
                if (!silent)
                    Shell.Toast("词典只匹配到 " + local + " 条，其余要先去「设置」里配置翻译服务");
                return;
            }

            translating = true;
            if (!silent)
            {
                translateButton.Enabled = false;
                translateButton.Text = "翻译中…";
            }

            List<string> batch = todo;
            ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, string> map = TransEngine.Translate(batch, transCfg);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        translating = false;
                        translateButton.Enabled = true;
                        translateButton.Text = "一键翻译";

                        int n = 0;
                        foreach (KeyValuePair<string, string> kv in map)
                        {
                            translations[kv.Key] = kv.Value;
                            n++;
                        }
                        RenderChips();

                        if (!silent)
                        {
                            if (n > 0) Shell.Toast("翻译了 " + (n + local) + " 条");
                            else Shell.Toast("翻译失败：" + (TransEngine.LastError.Length > 0 ? TransEngine.LastError : "没有返回"));
                        }
                    });
                }
                catch (Exception)
                {
                    translating = false;
                }
            });
        }

        private void TryAutoTranslate()
        {
            if (!transCfg.AutoTranslate || translating || chips.Count == 0) return;
            foreach (string t in chips)
            {
                if (translations.ContainsKey(t)) continue;
                if (Translator.TryLocal(t) != null) continue;
                TranslateAll(true);
                return;
            }
        }

        private void UpdateAutoButton()
        {
            if (autoButton == null) return;
            autoButton.Text = transCfg.AutoTranslate ? "自动翻译：开" : "自动翻译：关";
        }

        private void ToggleAutoTranslate()
        {
            transCfg.AutoTranslate = !transCfg.AutoTranslate;
            try
            {
                transCfg.Save(appRoot);
            }
            catch (Exception) { }

            UpdateAutoButton();
            Shell.Toast(transCfg.AutoTranslate ? "自动翻译已开启" : "自动翻译已关闭");
            if (transCfg.AutoTranslate) TranslateAll(true);
        }

        private void UpdateSelectionTools()
        {
            bool has = selected.Count > 0;
            if (weightUpButton != null) weightUpButton.Visible = has;
            if (weightDownButton != null) weightDownButton.Visible = has;
            if (deleteButton != null) deleteButton.Visible = has;
        }

        /* ---------------- 快速调整：权重 ---------------- */

        private void AdjustWeight(double delta)
        {
            if (selected.Count == 0) return;

            List<List<string>> outLines = new List<List<string>>();
            HashSet<string> newSel = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (List<string> line in lines)
            {
                List<string> nl = new List<string>();
                foreach (string t in line)
                {
                    if (selected.Contains(t))
                    {
                        string adjusted = WeightUtil.Adjust(t, delta);
                        nl.Add(adjusted);
                        newSel.Add(adjusted);
                    }
                    else nl.Add(t);
                }
                outLines.Add(nl);
            }

            ApplyLines(outLines, newSel);
        }

        private void DeleteSelected()
        {
            if (selected.Count == 0) return;

            List<List<string>> outLines = new List<List<string>>();
            foreach (List<string> line in lines)
            {
                List<string> nl = new List<string>();
                foreach (string t in line)
                    if (!selected.Contains(t)) nl.Add(t);
                if (nl.Count > 0) outLines.Add(nl);
            }

            ApplyLines(outLines, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        }

        private void ApplyLines(List<List<string>> ls, HashSet<string> newSelection)
        {
            building = true;
            inputField.Box.Text = LinesToText(ls);
            building = false;

            selected.Clear();
            foreach (string s in newSelection) selected.Add(s);
            RebuildChips();
        }

        private void ApplyText(string text, HashSet<string> newSelection)
        {
            building = true;
            inputField.Box.Text = text;
            building = false;

            selected.Clear();
            foreach (string s in newSelection) selected.Add(s);
            RebuildChips();
        }

        /* ---------------- 收藏 ---------------- */

        private void SaveFavorite()
        {
            string text = inputField.Box.Text.Trim();
            if (text.Length == 0)
            {
                Shell.Toast("先输入或粘贴一段 tag");
                return;
            }

            string def = text.Length > 24 ? text.Substring(0, 24) : text;
            string name = PromptDialog.Ask(this, "收藏当前 tag", "给这条收藏起个名字：", def);
            if (name == null) return;

            List<FavoriteItem> list = FavoriteStore.Load(appRoot);
            FavoriteItem it = new FavoriteItem();
            it.Name = name.Length > 0 ? name : def;
            it.Text = text;
            it.Time = DateTime.Now.Ticks;
            list.Insert(0, it);

            try
            {
                FavoriteStore.Save(appRoot, list);
                Shell.Toast("已收藏：" + it.Name);
            }
            catch (Exception ex)
            {
                Shell.Toast("收藏失败：" + ex.Message);
            }
        }

        private void OpenFavorites()
        {
            using (FavoritesDialog dlg = new FavoritesDialog(appRoot))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.PickedText != null)
                {
                    ApplyText(dlg.PickedText, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    Shell.Toast("已载入收藏");
                }
            }
        }

        /* ---------------- 设置 ---------------- */

        private void OpenSettings()
        {
            using (TranslateSettingsDialog dlg = new TranslateSettingsDialog(transCfg, appRoot))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    UpdateAutoButton();
                    Shell.Toast("翻译设置已保存：" + Providers.Find(transCfg.Provider).Name);
                }
            }
        }
    }

    /* ==================== 换行标记 ==================== */

    /// <summary>占满整行的「↵ 换行」标记，让后面的气泡从新的一行开始</summary>
    public class LineBreakChip : Control
    {
        public LineBreakChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 18;
            Font = Theme.F(7.5f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.BackgroundOf(Parent));

            int y = Height / 2;
            int labelW = 46;

            TextRenderer.DrawText(g, "↵ 换行", Font, new Rectangle(0, 0, labelW, Height), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            using (Pen p = new Pen(Theme.Line, 1))
            {
                p.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawLine(p, labelW + 2, y, Width - 2, y);
            }
        }
    }

    /* ==================== 权重语法 ==================== */

    public static class WeightUtil
    {
        public static void Parse(string tag, out string baseTag, out double weight)
        {
            baseTag = tag;
            weight = 1.0;

            string t = (tag ?? "").Trim();
            if (t.Length < 4 || !t.StartsWith("(") || !t.EndsWith(")")) return;

            string inner = t.Substring(1, t.Length - 2);
            int idx = inner.LastIndexOf(':');
            if (idx <= 0) return;

            string w = inner.Substring(idx + 1).Trim();
            double v;
            if (!double.TryParse(w, System.Globalization.NumberStyles.Float,
                                  System.Globalization.CultureInfo.InvariantCulture, out v)) return;

            baseTag = inner.Substring(0, idx).Trim();
            weight = v;
        }

        public static string Adjust(string tag, double delta)
        {
            string b;
            double w;
            Parse(tag, out b, out w);

            double nw = Math.Round(w + delta, 2);
            if (nw < 0.1) nw = 0.1;
            if (nw > 2.0) nw = 2.0;
            if (Math.Abs(nw - 1.0) < 0.001) return b;

            return "(" + b + ":" + nw.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }
}
