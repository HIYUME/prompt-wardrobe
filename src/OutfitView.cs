using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Kisegae
{
    public static class TagUtil
    {
        public static List<string> Split(string text)
        {
            List<string> parts = new List<string>();
            if (string.IsNullOrEmpty(text)) return parts;

            string[] raw = text.Split(new char[] { ',', '，', '、', ';', '；', '\n', '\r', '|' },
                                      StringSplitOptions.RemoveEmptyEntries);
            foreach (string r in raw)
            {
                string t = r.Trim();
                if (t.Length == 0) continue;
                bool dup = false;
                for (int i = 0; i < parts.Count; i++)
                {
                    if (string.Equals(parts[i], t, StringComparison.OrdinalIgnoreCase))
                    {
                        dup = true;
                        break;
                    }
                }
                if (!dup) parts.Add(t);
            }
            return parts;
        }

        public static string Merge(params string[] texts)
        {
            List<string> all = new List<string>();
            if (texts != null)
            {
                foreach (string t in texts)
                {
                    foreach (string part in Split(t))
                    {
                        bool dup = false;
                        for (int i = 0; i < all.Count; i++)
                        {
                            if (string.Equals(all[i], part, StringComparison.OrdinalIgnoreCase))
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (!dup) all.Add(part);
                    }
                }
            }
            return string.Join(", ", all.ToArray());
        }
    }

    /* ======================= 一键着装 ======================= */

    public class OutfitView : ViewBase
    {
        private Selector personSel;
        private Selector clothingSel;
        private Selector categorySel;
        private readonly List<Clothing> categoryClothes = new List<Clothing>();
        private readonly List<string> categoryValues = new List<string>();
        private PictureBox personPic;
        private PictureBox clothingPic;
        private Field keyField;
        private Field presetField;
        private Field clothNameField;
        private Field clothTagField;
        private Field resultField;
        private Label resultHint;

        private List<Person> persons = new List<Person>();
        private List<Clothing> clothings = new List<Clothing>();
        private Image personImage;
        private Image clothingImage;

        public OutfitView(Repo repo, MainForm shell) : base(repo, shell)
        {
            Build();
            FillData();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposePersonImage();
                DisposeClothingImage();
            }
            base.Dispose(disposing);
        }

        private void Build()
        {
            RoundPanel resultCard = BuildResultArea();
            RoundPanel clothingCard = BuildClothingArea();
            RoundPanel personCard = BuildPersonArea();

            personCard.Dock = DockStyle.Top;
            personCard.Height = 292;
            personCard.Margin = new Padding(0, 0, 0, 12);

            clothingCard.Dock = DockStyle.Top;
            clothingCard.Height = 292;
            clothingCard.Margin = new Padding(0, 0, 0, 12);

            resultCard.Dock = DockStyle.Fill;

            Controls.Add(resultCard);
            Controls.Add(clothingCard);
            Controls.Add(personCard);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 54;
            head.BackColor = Theme.Page;

            Label title = Theme.Heading("一键着装", 14f);
            title.Location = new Point(2, 10);
            head.Controls.Add(title);

            Label sub = Theme.Caption("选人设和服装，下面自动拼出综合 tag");
            sub.Location = new Point(96, 17);
            head.Controls.Add(sub);

            Controls.Add(head);
        }

        private void AddCardHeader(RoundPanel card, string number, string title)
        {
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 30;
            bar.BackColor = Color.Transparent;

            Chip num = new Chip();
            num.Text = number;
            num.Width = 22;
            num.Height = 20;
            num.BackFill = Theme.AccentSoft;
            num.BorderColor = Color.Transparent;
            num.TextColor = Theme.Accent;
            num.Font = Theme.FB(8f);
            num.Location = new Point(0, 4);
            bar.Controls.Add(num);

            Label lab = Theme.Heading(title, 10.5f);
            lab.Location = new Point(30, 6);
            bar.Controls.Add(lab);

            card.Controls.Add(bar);
        }

        private RoundPanel BuildPersonArea()
        {
            RoundPanel card = Theme.Card(16, 10);

            RoundPanel inner = new RoundPanel();
            inner.Dock = DockStyle.Fill;
            inner.Radius = 0;
            inner.Border = Color.Transparent;
            inner.Fill = Theme.Surface;
            card.Controls.Add(inner);

            personSel = new Selector();
            personSel.Dock = DockStyle.Top;
            personSel.Height = 34;
            personSel.Placeholder = "选择人设";
            personSel.SelectionChanged += delegate { OnPersonChanged(); };

            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 162));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.BackColor = Color.Transparent;

            personPic = new PictureBox();
            personPic.Dock = DockStyle.Fill;
            personPic.Margin = new Padding(0, 10, 12, 4);
            personPic.SizeMode = PictureBoxSizeMode.Zoom;
            personPic.BackColor = Theme.ImageBg;

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.Padding = new Padding(0, 10, 0, 4);
            right.BackColor = Color.Transparent;

            keyField = new Field("关键特征", true, 80);
            keyField.Dock = DockStyle.Top;
            keyField.SetReadOnly(true);
            keyField.Margin = new Padding(0, 0, 0, 8);

            presetField = new Field("预设服装", true, 80);
            presetField.Dock = DockStyle.Top;
            presetField.SetReadOnly(true);

            right.Controls.Add(presetField);
            right.Controls.Add(keyField);

            row.Controls.Add(personPic, 0, 0);
            row.Controls.Add(right, 1, 0);

            inner.Controls.Add(row);
            inner.Controls.Add(personSel);

            AddCardHeader(card, "1", "选择人设");
            return card;
        }

        private RoundPanel BuildClothingArea()
        {
            RoundPanel card = Theme.Card(16, 10);

            RoundPanel inner = new RoundPanel();
            inner.Dock = DockStyle.Fill;
            inner.Radius = 0;
            inner.Border = Color.Transparent;
            inner.Fill = Theme.Surface;
            card.Controls.Add(inner);

            // 先选预设库，再选服装：避免一次把几百套全塞进下拉
            Panel pickBar = new Panel();
            pickBar.Dock = DockStyle.Top;
            pickBar.Height = 34;
            pickBar.BackColor = Color.Transparent;

            categorySel = new Selector();
            categorySel.Dock = DockStyle.Left;
            categorySel.Width = 148;
            categorySel.Height = 34;
            categorySel.Placeholder = "先选预设库";
            categorySel.SelectionChanged += delegate { ReloadClothingOptions(); };

            Panel gap = new Panel();
            gap.Dock = DockStyle.Left;
            gap.Width = 8;
            gap.BackColor = Color.Transparent;

            clothingSel = new Selector();
            clothingSel.Dock = DockStyle.Fill;
            clothingSel.Height = 34;
            clothingSel.Placeholder = "不更换服装（保持预设服装）";
            clothingSel.SelectionChanged += delegate { OnClothingChanged(); };
            // 一个预设库底下可能几十上百套，用带搜索的列表选，别弹几百项菜单
            clothingSel.CustomPicker = delegate (string[] items, int current)
            {
                using (ListPickerDialog dlg = new ListPickerDialog("选择服装", items, current))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return -1;
                    return dlg.SelectedIndex;
                }
            };

            pickBar.Controls.Add(clothingSel);
            pickBar.Controls.Add(gap);
            pickBar.Controls.Add(categorySel);

            TableLayoutPanel row = new TableLayoutPanel();
            row.Dock = DockStyle.Fill;
            row.ColumnCount = 2;
            row.RowCount = 1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 162));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            row.BackColor = Color.Transparent;

            clothingPic = new PictureBox();
            clothingPic.Dock = DockStyle.Fill;
            clothingPic.Margin = new Padding(0, 10, 12, 4);
            clothingPic.SizeMode = PictureBoxSizeMode.Zoom;
            clothingPic.BackColor = Theme.ImageBg;

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.Padding = new Padding(0, 10, 0, 4);
            right.BackColor = Color.Transparent;

            clothNameField = new Field("服装名", false, 66);
            clothNameField.Dock = DockStyle.Top;
            clothNameField.SetReadOnly(true);
            clothNameField.Margin = new Padding(0, 0, 0, 8);

            clothTagField = new Field("服装 tag", true, 90);
            clothTagField.Dock = DockStyle.Top;
            clothTagField.SetReadOnly(true);

            right.Controls.Add(clothTagField);
            right.Controls.Add(clothNameField);

            row.Controls.Add(clothingPic, 0, 0);
            row.Controls.Add(right, 1, 0);

            inner.Controls.Add(row);
            inner.Controls.Add(pickBar);

            AddCardHeader(card, "2", "选择服装（先选预设库）");
            return card;
        }

        private RoundPanel BuildResultArea()
        {
            RoundPanel card = Theme.Card(16, 10);

            RoundPanel inner = new RoundPanel();
            inner.Dock = DockStyle.Fill;
            inner.Radius = 0;
            inner.Border = Color.Transparent;
            inner.Fill = Theme.Surface;
            card.Controls.Add(inner);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 40;
            bottom.BackColor = Color.Transparent;

            PillButton copy = Theme.Button("复制", "copy", ButtonKind.Primary);
            copy.Dock = DockStyle.Right;
            copy.Width = 96;
            copy.Click += delegate { CopyResult(); };
            bottom.Controls.Add(copy);

            resultHint = new Label();
            resultHint.AutoSize = false;
            resultHint.Dock = DockStyle.Fill;
            resultHint.ForeColor = Theme.Muted;
            resultHint.Font = Theme.F(8.5f);
            resultHint.TextAlign = ContentAlignment.MiddleLeft;
            bottom.Controls.Add(resultHint);
            resultHint.BringToFront();

            resultField = new Field("合并后的 tag", true, 120);
            resultField.Dock = DockStyle.Fill;
            resultField.SetReadOnly(true);
            resultField.Margin = new Padding(0, 0, 0, 8);

            inner.Controls.Add(resultField);
            inner.Controls.Add(bottom);

            AddCardHeader(card, "3", "综合 tag");
            return card;
        }

        /* ---------------- 数据 ---------------- */

        private void FillData()
        {
            persons = Repo.Persons;
            clothings = Repo.Clothings;

            string[] pnames = new string[persons.Count];
            for (int i = 0; i < persons.Count; i++) pnames[i] = persons[i].Name;
            personSel.Items = pnames;
            personSel.SelectedIndex = persons.Count > 0 ? 0 : -1;
            personSel.Invalidate();

            BuildCategoryOptions();

            if (persons.Count == 0)
            {
                keyField.Text = "还没有人设，去「人设库」新建一位吧";
                presetField.Text = "";
            }
            if (clothings.Count == 0)
            {
                clothTagField.Text = "还没有服装";
            }

            OnPersonChanged();
            OnClothingChanged();
        }

        private Person SelectedPerson()
        {
            int i = personSel.SelectedIndex;
            if (i < 0 || i >= persons.Count) return null;
            return persons[i];
        }

        private Clothing SelectedClothing()
        {
            int i = clothingSel.SelectedIndex;
            if (i <= 0) return null;
            int idx = i - 1;
            if (idx < 0 || idx >= categoryClothes.Count) return null;
            return categoryClothes[idx];
        }

        /// <summary>预设库下拉：只列现有的分类</summary>
        private void BuildCategoryOptions()
        {
            List<string> labels = new List<string>();
            categoryValues.Clear();

            bool hasLoose = false;
            foreach (Clothing c in Repo.Clothings)
                if (string.IsNullOrEmpty(c.Category)) hasLoose = true;

            if (hasLoose)
            {
                labels.Add("（未分配预设库）");
                categoryValues.Add("__none__");
            }
            foreach (string cat in Repo.Categories)
            {
                labels.Add(cat);
                categoryValues.Add(cat);
            }

            if (labels.Count == 0)
            {
                labels.Add("（还没有服装）");
                categoryValues.Add("__none__");
            }

            categorySel.Items = labels.ToArray();
            categorySel.SelectedIndex = 0;
            categorySel.Invalidate();

            ReloadClothingOptions();
        }

        /// <summary>按选中的预设库，只加载这一类的服装</summary>
        private void ReloadClothingOptions()
        {
            int ci = categorySel.SelectedIndex;
            string cat = (ci >= 0 && ci < categoryValues.Count) ? categoryValues[ci] : "__none__";

            categoryClothes.Clear();
            foreach (Clothing c in Repo.Clothings)
            {
                if (cat == "__none__")
                {
                    if (!string.IsNullOrEmpty(c.Category)) continue;
                }
                else if (c.Category != cat) continue;
                categoryClothes.Add(c);
            }

            string[] names = new string[categoryClothes.Count + 1];
            names[0] = "（不更换服装，保持预设服装）";
            for (int i = 0; i < categoryClothes.Count; i++) names[i + 1] = categoryClothes[i].Name;

            clothingSel.Items = names;
            clothingSel.SelectedIndex = 0;
            clothingSel.Invalidate();

            OnClothingChanged();
        }

        private void DisposePersonImage()
        {
            if (personImage != null)
            {
                Image old = personImage;
                personImage = null;
                if (personPic != null) personPic.Image = null;
                old.Dispose();
            }
        }

        private void DisposeClothingImage()
        {
            if (clothingImage != null)
            {
                Image old = clothingImage;
                clothingImage = null;
                if (clothingPic != null) clothingPic.Image = null;
                old.Dispose();
            }
        }

        private void OnPersonChanged()
        {
            Person p = SelectedPerson();
            DisposePersonImage();

            if (p == null)
            {
                keyField.Text = "还没有人设";
                presetField.Text = "";
                RefreshResult();
                return;
            }

            keyField.Text = p.KeyFeatures;
            presetField.Text = p.PresetOutfit;
            if (!string.IsNullOrEmpty(p.Cover))
                personImage = ThumbCache.LoadFit(p.Cover, 700, 700);
            personPic.Image = personImage;

            RefreshResult();
        }

        private void OnClothingChanged()
        {
            Clothing c = SelectedClothing();
            DisposeClothingImage();

            if (c == null)
            {
                clothNameField.Text = "未选择（使用人设的预设服装）";
                clothTagField.Text = "";
                clothingPic.Image = null;
                RefreshResult();
                return;
            }

            clothNameField.Text = c.Name + (string.IsNullOrEmpty(c.Category) ? "" : "（" + c.Category + "）");
            clothTagField.Text = c.Tags;
            if (!string.IsNullOrEmpty(c.Cover))
                clothingImage = ThumbCache.LoadFit(c.Cover, 700, 700);
            clothingPic.Image = clothingImage;

            RefreshResult();
        }

        private void RefreshResult()
        {
            Person p = SelectedPerson();
            Clothing c = SelectedClothing();

            string key = p != null ? p.KeyFeatures : "";
            string outfit = c != null ? c.Tags : (p != null ? p.PresetOutfit : "");

            resultField.Text = TagUtil.Merge(key, outfit);

            if (c != null)
                resultHint.Text = "关键特征 +「" + c.Name + "」的 tag（预设服装已被替换）";
            else
                resultHint.Text = "关键特征 + 预设服装";
        }

        private void CopyResult()
        {
            string text = resultField.Text;
            if (string.IsNullOrEmpty(text))
            {
                Shell.Toast("还没有可以复制的 tag");
                return;
            }
            try
            {
                Clipboard.SetText(text);
                Shell.Toast("已复制综合 tag（" + text.Length + " 字）");
            }
            catch (Exception ex)
            {
                Shell.Toast("复制失败：" + ex.Message);
            }
        }

        public override void OnRefresh()
        {
            FillData();
        }
    }
}
