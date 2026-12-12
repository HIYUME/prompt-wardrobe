using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kisegae
{
    /* ======================= 服装库列表 ======================= */

    public class ClothingListView : ViewBase
    {
        private CardGrid grid;
        private Label countLabel;
        private Selector filterBox;
        private string filter = "全部";
        private readonly List<string> filterValues = new List<string>();

        public ClothingListView(Repo repo, MainForm shell) : base(repo, shell)
        {
            Build();
        }

        private void Build()
        {
            grid = new CardGrid();
            grid.Dock = DockStyle.Fill;
            grid.CardWidth = 168;
            grid.ImageHeight = 196;
            grid.TitleHeight = 0;
            grid.SubtitleHeight = 58;
            grid.EmptyText = "还没有服装，点左上角的「＋ 新增」开始";
            grid.ItemClicked += Grid_ItemClicked;
            Controls.Add(grid);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 56;
            header.BackColor = Theme.Page;

            Label title = Theme.Heading("服装库", 14f);
            title.Location = new Point(2, 10);
            header.Controls.Add(title);

            countLabel = Theme.Caption("");
            countLabel.Location = new Point(74, 17);
            header.Controls.Add(countLabel);

            Label fl = Theme.Caption("预设库");
            fl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            fl.Location = new Point(header.Width - 232, 18);
            header.Controls.Add(fl);

            filterBox = new Selector();
            filterBox.Width = 150;
            filterBox.Height = 32;
            filterBox.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            filterBox.Location = new Point(header.Width - 186, 10);
            filterBox.SelectionChanged += delegate { LoadItems(); };
            header.Controls.Add(filterBox);

            Controls.Add(header);

            FillFilters();
            LoadItems();
        }

        private void FillFilters()
        {
            List<string> labels = new List<string>();
            labels.Add("全部");
            filterValues.Add("全部");

            // 直接散放在 服装/ 根目录下的衣服（不属于任何预设库），单独给一项
            bool hasLoose = false;
            foreach (Clothing c in Repo.Clothings)
                if (string.IsNullOrEmpty(c.Category)) hasLoose = true;

            if (hasLoose)
            {
                labels.Add("（未分配预设库）");
                filterValues.Add("__none__");
            }
            foreach (string cat in Repo.Categories)
            {
                labels.Add(cat);
                filterValues.Add(cat);
            }

            filterBox.Items = labels.ToArray();
            filterBox.SelectedIndex = 0;
            filter = "全部";
        }

        private void LoadItems()
        {
            int sel = filterBox.SelectedIndex;
            filter = (sel >= 0 && sel < filterValues.Count) ? filterValues[sel] : "全部";

            List<GridItem> items = new List<GridItem>();
            int shown = 0;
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

                GridItem it = new GridItem();
                it.Key = c.Folder;
                it.Subtitle = c.Tags;
                it.ImagePath = c.Cover;
                it.Data = c;
                items.Add(it);
                shown++;
            }

            GridItem add = new GridItem();
            add.IsAdd = true;
            add.AddLabel = "新增服装";
            add.Key = "__add__";
            items.Insert(0, add);

            grid.SetItems(items, false);
            countLabel.Text = "共 " + shown + " 套 · 点图片看大图，点 tag 复制";
        }

        private void Grid_ItemClicked(object sender, GridClickEventArgs e)
        {
            if (e.Item.IsAdd)
            {
                Shell.Navigate(new ClothingEditView(Repo, Shell, null));
                return;
            }

            Clothing c = (Clothing)e.Item.Data;
            if (e.OnText)
            {
                if (string.IsNullOrEmpty(c.Tags))
                {
                    Shell.Toast("这套还没有 tag");
                    return;
                }
                CopyText(c.Tags);
                return;
            }

            Shell.Navigate(new ClothingViewerView(Repo, Shell, c));
        }

        private void CopyText(string text)
        {
            try
            {
                Clipboard.SetText(text);
                Shell.Toast("已复制 tag（" + text.Length + " 字）");
            }
            catch (Exception ex)
            {
                Shell.Toast("复制失败：" + ex.Message);
            }
        }
    }

    /* ======================= 服装大图预览 ======================= */

    public class ClothingViewerView : ViewBase
    {
        private Clothing clothing;
        private int index;
        private PictureBox picture;
        private Label nameLabel;
        private Label fileLabel;
        private Chip countChip;
        private RoundPanel stage;
        private PillButton prevButton;
        private PillButton nextButton;
        private Image current;

        public ClothingViewerView(Repo repo, MainForm shell, Clothing c) : base(repo, shell)
        {
            clothing = c;
            Build();
            ShowImage(0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) DisposeCurrent();
            base.Dispose(disposing);
        }

        private void DisposeCurrent()
        {
            if (current != null)
            {
                Image old = current;
                current = null;
                if (picture != null) picture.Image = null;
                old.Dispose();
            }
        }

        private void Build()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 52;
            header.BackColor = Theme.Page;

            PillButton back = Theme.Button("", "back", ButtonKind.Tool);
            back.IconSize = 17;
            back.Width = 32;
            back.Height = 32;
            back.Location = new Point(0, 8);
            back.Click += delegate { Shell.GoClothes(); };
            header.Controls.Add(back);

            nameLabel = Theme.Heading(clothing.Name, 13f);
            nameLabel.Location = new Point(44, 14);
            header.Controls.Add(nameLabel);

            fileLabel = new Label();
            fileLabel.AutoSize = true;
            fileLabel.ForeColor = Theme.Text2;
            fileLabel.Font = Theme.F(9.5f);
            fileLabel.Location = new Point(0, 0);
            header.Controls.Add(fileLabel);

            countChip = new Chip();
            countChip.BackFill = Theme.SurfaceAlt;
            countChip.BorderColor = Theme.Line;
            countChip.TextColor = Theme.Text2;
            countChip.Location = new Point(0, 0);
            header.Controls.Add(countChip);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.AutoSize = true;
            actions.Dock = DockStyle.Right;
            actions.Padding = new Padding(0, 10, 0, 0);
            actions.BackColor = Theme.Page;
            header.Controls.Add(actions);

            PillButton edit = Theme.Button("编辑", "pencil", ButtonKind.Ghost);
            edit.Click += delegate { Shell.Navigate(new ClothingEditView(Repo, Shell, clothing)); };
            actions.Controls.Add(edit);

            stage = new RoundPanel();
            stage.Dock = DockStyle.Fill;
            stage.Radius = 10;
            stage.Fill = Theme.ImageBg;
            stage.Border = Theme.Line;
            stage.Margin = new Padding(0, 6, 0, 0);
            stage.Padding = new Padding(10);

            picture = new PictureBox();
            picture.Dock = DockStyle.Fill;
            picture.SizeMode = PictureBoxSizeMode.Zoom;
            picture.BackColor = Theme.ImageBg;
            stage.Controls.Add(picture);

            prevButton = Theme.Button("", "chevronL", ButtonKind.Ghost);
            prevButton.Width = 38;
            prevButton.Height = 38;
            prevButton.Radius = 19;
            prevButton.IconSize = 18;
            prevButton.Click += delegate { Step(-1); };
            stage.Controls.Add(prevButton);

            nextButton = Theme.Button("", "chevronR", ButtonKind.Ghost);
            nextButton.Width = 38;
            nextButton.Height = 38;
            nextButton.Radius = 19;
            nextButton.IconSize = 18;
            nextButton.Click += delegate { Step(1); };
            stage.Controls.Add(nextButton);

            stage.Resize += delegate { LayoutArrows(); };

            Controls.Add(stage);
            Controls.Add(header);

            LayoutHeaderChips();
            header.Resize += delegate { LayoutHeaderChips(); };
        }

        private void LayoutHeaderChips()
        {
            if (nameLabel == null) return;
            int x = nameLabel.Right + 10;
            fileLabel.Location = new Point(x, 18);
            countChip.Location = new Point(x + fileLabel.Width + 8, 16);
        }

        private void LayoutArrows()
        {
            int y = (stage.Height - prevButton.Height) / 2;
            prevButton.Location = new Point(12, y);
            nextButton.Location = new Point(stage.Width - nextButton.Width - 12, y);
            prevButton.BringToFront();
            nextButton.BringToFront();
        }

        private string FileBase(int i)
        {
            if (clothing.Images.Count == 0) return "无预览图";
            return Path.GetFileNameWithoutExtension(clothing.Images[i]);
        }

        private void Step(int delta)
        {
            int n = clothing.Images.Count;
            if (n == 0) return;
            index = ((index + delta) % n + n) % n;
            ShowImage(index);
        }

        private void ShowImage(int i)
        {
            if (clothing.Images.Count == 0)
            {
                fileLabel.Text = "";
                countChip.Text = "无预览图";
                return;
            }

            index = i;
            DisposeCurrent();
            current = ThumbCache.LoadFit(clothing.Images[i], 1800, 1800);
            picture.Image = current;

            fileLabel.Text = "·  " + FileBase(i);
            countChip.Text = (i + 1) + " / " + clothing.Images.Count;
            LayoutHeaderChips();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Left) { Step(-1); return true; }
            if (keyData == Keys.Right) { Step(1); return true; }
            if (keyData == Keys.Escape) { Shell.GoClothes(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /* ======================= 服装编辑 ======================= */

    public class ClothingEditView : ViewBase
    {
        private Clothing clothing;
        private bool isNew;
        private string stagingDir;
        private List<string> images = new List<string>();
        private int currentImage;

        private Label headerTitle;
        private Field nameField;
        private Field categoryField;
        private Field tagField;
        private ListBox imageList;
        private PictureBox preview;
        private Image previewImage;

        public ClothingEditView(Repo repo, MainForm shell, Clothing existing) : base(repo, shell)
        {
            clothing = existing;
            isNew = existing == null;
            Build();
            LoadEntity();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposePreview();
                ClearStaging();
            }
            base.Dispose(disposing);
        }

        private void DisposePreview()
        {
            if (previewImage != null)
            {
                Image old = previewImage;
                previewImage = null;
                if (preview != null) preview.Image = null;
                old.Dispose();
            }
        }

        private void Build()
        {
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 52;
            header.BackColor = Theme.Page;

            PillButton back = Theme.Button("", "back", ButtonKind.Tool);
            back.IconSize = 17;
            back.Width = 32;
            back.Height = 32;
            back.Location = new Point(0, 8);
            back.Click += delegate { GoBack(); };
            header.Controls.Add(back);

            headerTitle = Theme.Heading(isNew ? "新增服装" : "编辑服装", 13f);
            headerTitle.Location = new Point(44, 14);
            header.Controls.Add(headerTitle);

            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.FlowDirection = FlowDirection.RightToLeft;
            actions.WrapContents = false;
            actions.AutoSize = true;
            actions.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            actions.Dock = DockStyle.Right;
            actions.Padding = new Padding(0, 10, 0, 0);
            actions.BackColor = Theme.Page;
            header.Controls.Add(actions);

            PillButton save = Theme.Button("保存", "check", ButtonKind.Primary);
            save.Click += delegate { Save(); };
            actions.Controls.Add(save);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.Padding = new Padding(0, 6, 0, 0);

            /* 左 */
            RoundPanel leftCard = Theme.Card(14, 10);
            leftCard.Dock = DockStyle.Fill;
            leftCard.Margin = new Padding(0, 0, 8, 0);

            RoundPanel previewFrame = new RoundPanel();
            previewFrame.Dock = DockStyle.Fill;
            previewFrame.Radius = 8;
            previewFrame.Fill = Theme.ImageBg;
            previewFrame.Border = Theme.Line;

            preview = new PictureBox();
            preview.Dock = DockStyle.Fill;
            preview.SizeMode = PictureBoxSizeMode.Zoom;
            preview.BackColor = Theme.ImageBg;
            previewFrame.Controls.Add(preview);
            leftCard.Controls.Add(previewFrame);

            imageList = new ListBox();
            imageList.Dock = DockStyle.Bottom;
            imageList.Height = 116;
            imageList.BorderStyle = BorderStyle.None;
            imageList.Font = Theme.F(9.5f);
            imageList.BackColor = Theme.SurfaceAlt;
            imageList.IntegralHeight = false;
            imageList.DrawMode = DrawMode.OwnerDrawFixed;
            imageList.ItemHeight = 26;
            imageList.DrawItem += ImageList_DrawItem;
            imageList.SelectedIndexChanged += delegate
            {
                if (imageList.SelectedIndex >= 0 && imageList.SelectedIndex < images.Count)
                {
                    currentImage = imageList.SelectedIndex;
                    ShowCurrentImage(false);
                }
            };
            leftCard.Controls.Add(imageList);

            FlowLayoutPanel imgButtons = new FlowLayoutPanel();
            imgButtons.Dock = DockStyle.Bottom;
            imgButtons.Height = 42;
            imgButtons.FlowDirection = FlowDirection.LeftToRight;
            imgButtons.WrapContents = false;
            imgButtons.BackColor = Color.Transparent;
            imgButtons.Padding = new Padding(0, 6, 0, 0);

            PillButton import = Theme.Button("导入图片", "image", ButtonKind.Ghost);
            import.Click += delegate { ImportImages(); };
            imgButtons.Controls.Add(import);

            PillButton rename = Theme.Button("重命名", "text", ButtonKind.Ghost);
            rename.Margin = new Padding(8, 0, 0, 0);
            rename.Click += delegate { RenameImage(); };
            imgButtons.Controls.Add(rename);

            leftCard.Controls.Add(imgButtons);

            /* 右 */
            RoundPanel rightCard = Theme.Card(18, 10);
            rightCard.Dock = DockStyle.Fill;
            rightCard.Margin = new Padding(8, 0, 0, 0);

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 1;
            fields.RowCount = 3;
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            nameField = new Field("服装名字", false, 60);
            nameField.Dock = DockStyle.Fill;
            nameField.Margin = new Padding(0, 0, 0, 6);
            fields.Controls.Add(nameField, 0, 0);

            Panel catRow = new Panel();
            catRow.Dock = DockStyle.Fill;
            catRow.Margin = new Padding(0, 0, 0, 6);
            catRow.BackColor = Color.Transparent;

            categoryField = new Field("预设库（可直接输入新分类，如 制服 / 泳装）", false, 60);
            categoryField.Dock = DockStyle.Fill;
            categoryField.Padding = new Padding(0, 0, 42, 0);
            catRow.Controls.Add(categoryField);

            PillButton pickCat = Theme.Button("", "chevronD", ButtonKind.Tool);
            pickCat.Width = 36;
            pickCat.Height = 32;
            pickCat.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            pickCat.Location = new Point(catRow.Width - 36, 20);
            pickCat.Click += delegate { ShowCategoryMenu(pickCat); };
            catRow.Controls.Add(pickCat);
            pickCat.BringToFront();
            catRow.Resize += delegate
            {
                pickCat.Location = new Point(catRow.Width - 36, 20);
                pickCat.BringToFront();
            };

            fields.Controls.Add(catRow, 0, 1);

            tagField = new Field("tag 说明（逗号分隔）", true, 200);
            tagField.Dock = DockStyle.Fill;
            fields.Controls.Add(tagField, 0, 2);

            rightCard.Controls.Add(fields);

            body.Controls.Add(leftCard, 0, 0);
            body.Controls.Add(rightCard, 1, 0);

            Controls.Add(body);
            Controls.Add(header);
        }

        private void ImageList_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= imageList.Items.Count) return;

            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = sel ? Theme.AccentSoft : Theme.SurfaceAlt;
            using (SolidBrush b = new SolidBrush(bg))
                e.Graphics.FillRectangle(b, e.Bounds);

            if (sel)
            {
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(b, new Rectangle(e.Bounds.X, e.Bounds.Y + 4, 3, e.Bounds.Height - 8));
            }

            string text = imageList.Items[e.Index].ToString();
            Color fore = sel ? Theme.Accent : Theme.Text2;
            TextRenderer.DrawText(e.Graphics, text, imageList.Font,
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 16, e.Bounds.Height),
                fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void ShowCategoryMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.F(9.5f);
            menu.ShowImageMargin = false;

            ToolStripMenuItem none = new ToolStripMenuItem("（不分类 / 未分类）");
            none.Click += delegate { categoryField.Text = ""; };
            menu.Items.Add(none);

            foreach (string c in Repo.Categories)
            {
                string cat = c;
                ToolStripMenuItem item = new ToolStripMenuItem(cat);
                item.Click += delegate { categoryField.Text = cat; };
                menu.Items.Add(item);
            }

            menu.Show(anchor, new Point(0, anchor.Height + 2));
        }

        /* ---------------- 数据 ---------------- */

        private void LoadEntity()
        {
            if (isNew)
            {
                stagingDir = Path.Combine(Repo.TempRoot, "c-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stagingDir);
            }
            else
            {
                nameField.Text = clothing.Name;
                categoryField.Text = clothing.Category;
                tagField.Text = clothing.Tags;
            }

            ReloadImages();
        }

        private void ReloadImages()
        {
            string dir = isNew ? stagingDir : clothing.Folder;
            images = Repo.ListImages(dir);

            imageList.Items.Clear();
            foreach (string f in images) imageList.Items.Add(Path.GetFileName(f));

            if (imageList.Items.Count > 0)
            {
                int idx = Math.Min(currentImage, images.Count - 1);
                if (idx < 0) idx = 0;
                imageList.SelectedIndex = idx;
            }
            else
            {
                ShowCurrentImage(true);
            }
        }

        private void ShowCurrentImage(bool force)
        {
            DisposePreview();
            if (images.Count == 0 || currentImage < 0 || currentImage >= images.Count)
            {
                preview.Image = null;
                return;
            }
            previewImage = ThumbCache.LoadFit(images[currentImage], 1400, 1400);
            preview.Image = previewImage;
            if (force) imageList.SelectedIndex = currentImage;
        }

        /* ---------------- 操作 ---------------- */

        private void ImportImages()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择服装预览图";
                dlg.Filter = "图片|*.png;*.jpg;*.jpeg;*.gif;*.bmp|所有文件|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string targetDir = isNew ? stagingDir : clothing.Folder;
                int added = 0;
                foreach (string f in dlg.FileNames)
                {
                    try
                    {
                        Repo.ImportImage(targetDir, f);
                        added++;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("导入失败：" + f + Environment.NewLine + ex.Message,
                                        "导入图片", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                currentImage = images.Count;
                ReloadImages();
                Shell.Toast("已导入 " + added + " 张图片");
            }
        }

        private void RenameImage()
        {
            if (imageList.SelectedIndex < 0 || imageList.SelectedIndex >= images.Count)
            {
                MessageBox.Show("先在下面的列表里选中一张图片", "重命名图片",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string path = images[imageList.SelectedIndex];
            string current = Path.GetFileNameWithoutExtension(path);
            string result = PromptDialog.Ask(this, "重命名图片", "新的图片名字（扩展名会自动保留）：", current);
            if (result == null) return;

            try
            {
                Repo.RenameImage(path, result);
                ReloadImages();
                Shell.Toast("已重命名为 " + result);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "重命名失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void Save()
        {
            string name = nameField.Text.Trim();
            string error;
            if (!Util.IsValidName(name, out error))
            {
                MessageBox.Show(error, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                nameField.Box.Focus();
                return;
            }

            string category = categoryField.Text.Trim();

            try
            {
                if (isNew)
                {
                    Clothing created = Repo.CreateClothing(name, category);
                    MoveStagedImages(created.Folder);
                    Repo.SaveClothing(created, created.Name, category, tagField.Text);
                }
                else
                {
                    Repo.SaveClothing(clothing, name, category, tagField.Text);
                }

                Repo.Reload();
                ClearStaging();
                Shell.GoClothes();
                Shell.Toast("已保存：" + name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "保存失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MoveStagedImages(string targetFolder)
        {
            if (string.IsNullOrEmpty(stagingDir) || !Directory.Exists(stagingDir)) return;
            foreach (string f in Directory.GetFiles(stagingDir))
            {
                if (!Repo.IsImage(f)) continue;
                try
                {
                    Repo.ImportImage(targetFolder, f);
                    File.Delete(f);
                }
                catch (Exception) { }
            }
        }

        private void ClearStaging()
        {
            if (string.IsNullOrEmpty(stagingDir)) return;
            try
            {
                if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true);
            }
            catch (Exception) { }
            stagingDir = null;
        }

        private void GoBack()
        {
            ClearStaging();
            Shell.GoClothes();
        }
    }
}
