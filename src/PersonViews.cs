using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Kisegae
{
    public static class Util
    {
        public static bool IsValidName(string name, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(name) || name.Trim().Length == 0)
            {
                error = "名字不能为空";
                return false;
            }
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                error = "名字里不能包含 \\ / : * ? \" < > | 这些字符";
                return false;
            }
            if (name == "." || name == "..")
            {
                error = "这个名字不能用";
                return false;
            }
            return true;
        }
    }

    /* ======================= 人设库列表 ======================= */

    public class PersonListView : ViewBase
    {
        private CardGrid grid;
        private Label countLabel;

        public PersonListView(Repo repo, MainForm shell) : base(repo, shell)
        {
            Build();
        }

        private void Build()
        {
            grid = new CardGrid();
            grid.Dock = DockStyle.Fill;
            grid.CardWidth = 168;
            grid.ImageHeight = 202;
            grid.TitleHeight = 30;
            grid.SubtitleHeight = 0;
            grid.EmptyText = "还没有人设，点左上角的「＋ 新建人设」开始";
            grid.ItemClicked += Grid_ItemClicked;
            Controls.Add(grid);

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 56;
            header.BackColor = Theme.Page;

            Label title = Theme.Heading("人设库", 14f);
            title.Location = new Point(2, 10);
            header.Controls.Add(title);

            countLabel = Theme.Caption("");
            countLabel.Location = new Point(74, 17);
            header.Controls.Add(countLabel);

            Controls.Add(header);

            LoadItems();
        }

        private void LoadItems()
        {
            List<GridItem> items = new List<GridItem>();
            foreach (Person p in Repo.Persons)
            {
                GridItem it = new GridItem();
                it.Key = p.Folder;
                it.Title = p.Name;
                it.ImagePath = p.Cover;
                it.Data = p;
                items.Add(it);
            }

            GridItem add = new GridItem();
            add.IsAdd = true;
            add.AddLabel = "新建人设";
            add.Key = "__add__";
            items.Insert(0, add);

            grid.SetItems(items, false);
            countLabel.Text = "共 " + Repo.Persons.Count + " 位";
        }

        private void Grid_ItemClicked(object sender, GridClickEventArgs e)
        {
            if (e.Item.IsAdd)
            {
                Shell.Navigate(new PersonEditView(Repo, Shell, null));
                return;
            }
            Shell.Navigate(new PersonEditView(Repo, Shell, (Person)e.Item.Data));
        }

        public override void OnRefresh()
        {
            LoadItems();
        }
    }

    /* ======================= 人设详情 / 编辑 ======================= */

    public class PersonEditView : ViewBase
    {
        private Person person;
        private bool isNew;
        private bool editing;

        private string stagingDir;
        private List<string> images = new List<string>();
        private int currentImage;

        private Label headerTitle;
        private PillButton editButton;
        private PillButton saveButton;
        private PillButton importButton;
        private Field nameField;
        private Field keyField;
        private Field presetField;
        private Field noteField;
        private PictureBox preview;
        private FlowLayoutPanel thumbs;
        private Image previewImage;
        private readonly List<PictureBox> thumbBoxes = new List<PictureBox>();

        public PersonEditView(Repo repo, MainForm shell, Person existing) : base(repo, shell)
        {
            person = existing;
            isNew = existing == null;
            editing = true;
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

        /* ---------------- 界面 ---------------- */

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

            headerTitle = Theme.Heading(isNew ? "新建人设" : person.Name, 13f);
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

            saveButton = Theme.Button("保存", "check", ButtonKind.Primary);
            saveButton.Click += delegate { Save(); };
            actions.Controls.Add(saveButton);

            editButton = Theme.Button("编辑", "pencil", ButtonKind.Ghost);
            editButton.Click += delegate { SetEditing(true); };
            actions.Controls.Add(editButton);

            TableLayoutPanel body = new TableLayoutPanel();
            body.Dock = DockStyle.Fill;
            body.ColumnCount = 2;
            body.RowCount = 1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58f));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            body.Padding = new Padding(0, 6, 0, 0);

            /* 左：预览图 */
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

            thumbs = new FlowLayoutPanel();
            thumbs.Dock = DockStyle.Bottom;
            thumbs.Height = 88;
            thumbs.AutoScroll = true;
            thumbs.WrapContents = true;
            thumbs.FlowDirection = FlowDirection.LeftToRight;
            thumbs.BackColor = Color.Transparent;
            thumbs.Padding = new Padding(0, 10, 0, 0);
            leftCard.Controls.Add(thumbs);

            Panel importBar = new Panel();
            importBar.Dock = DockStyle.Bottom;
            importBar.Height = 40;
            importBar.BackColor = Color.Transparent;

            importButton = Theme.Button("导入预览图", "image", ButtonKind.Ghost);
            importButton.Location = new Point(0, 4);
            importButton.Click += delegate { ImportImages(); };
            importBar.Controls.Add(importButton);
            leftCard.Controls.Add(importBar);

            /* 右：文字 */
            RoundPanel rightCard = Theme.Card(18, 10);
            rightCard.Dock = DockStyle.Fill;
            rightCard.Margin = new Padding(8, 0, 0, 0);

            TableLayoutPanel fields = new TableLayoutPanel();
            fields.Dock = DockStyle.Fill;
            fields.ColumnCount = 1;
            fields.RowCount = 4;
            fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 30f));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 28f));
            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));

            nameField = new Field("人设名字", false, 60);
            nameField.Dock = DockStyle.Fill;
            nameField.Margin = new Padding(0, 0, 0, 6);
            fields.Controls.Add(nameField, 0, 0);

            keyField = new Field("人设关键特征（tag，逗号分隔）", true, 120);
            keyField.Dock = DockStyle.Fill;
            keyField.Margin = new Padding(0, 0, 0, 10);
            fields.Controls.Add(keyField, 0, 1);

            presetField = new Field("预设服装（tag，逗号分隔）", true, 120);
            presetField.Dock = DockStyle.Fill;
            presetField.Margin = new Padding(0, 0, 0, 10);
            fields.Controls.Add(presetField, 0, 2);

            noteField = new Field("人设备注 / 角色扮演设定", true, 140);
            noteField.Dock = DockStyle.Fill;
            fields.Controls.Add(noteField, 0, 3);

            rightCard.Controls.Add(fields);

            body.Controls.Add(leftCard, 0, 0);
            body.Controls.Add(rightCard, 1, 0);

            Controls.Add(body);
            Controls.Add(header);
        }

        /* ---------------- 数据 ---------------- */

        private void LoadEntity()
        {
            if (isNew)
            {
                stagingDir = Path.Combine(Repo.TempRoot, "p-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(stagingDir);
            }
            else
            {
                nameField.Text = person.Name;
                keyField.Text = person.KeyFeatures;
                presetField.Text = person.PresetOutfit;
                noteField.Text = person.Notes;
            }

            ReloadImages();
            SetEditing(isNew);
        }

        private void SetEditing(bool on)
        {
            editing = on;

            nameField.SetReadOnly(!on);
            keyField.SetReadOnly(!on);
            presetField.SetReadOnly(!on);
            noteField.SetReadOnly(!on);

            importButton.Visible = on;
            saveButton.Enabled = on;
            editButton.Visible = !on && !isNew;
        }

        private void ReloadImages()
        {
            string dir = isNew ? stagingDir : person.Folder;
            images = Repo.ListImages(dir);
            if (currentImage >= images.Count) currentImage = images.Count - 1;
            if (currentImage < 0) currentImage = 0;
            RefreshThumbs();
            ShowCurrentImage();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (IsDisposed || images.Count == 0) return;
            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (!IsDisposed) RefreshThumbs();
                });
            }
            catch (Exception) { }
        }

        private void RefreshThumbs()
        {
            thumbs.SuspendLayout();
            foreach (Control c in thumbs.Controls) c.Dispose();
            thumbs.Controls.Clear();
            thumbBoxes.Clear();

            bool canLoad = IsHandleCreated;

            for (int i = 0; i < images.Count; i++)
            {
                int idx = i;
                string path = images[i];

                PictureBox pb = new PictureBox();
                pb.Size = new Size(56, 70);
                pb.SizeMode = PictureBoxSizeMode.Zoom;
                pb.BackColor = Theme.ImageBg;
                pb.Cursor = Cursors.Hand;
                pb.Margin = new Padding(0, 0, 8, 4);

                pb.Paint += delegate (object s, PaintEventArgs e)
                {
                    bool sel = idx == currentImage;
                    using (Pen p = new Pen(sel ? Theme.Accent : Theme.Line, sel ? 2 : 1))
                        e.Graphics.DrawRectangle(p, 0, 0, pb.Width - 1, pb.Height - 1);
                };

                EventHandler onLoaded = null;
                onLoaded = delegate
                {
                    if (pb.IsDisposed) return;
                    Image loaded = ThumbCache.Get(path, 56, 70, null, null);
                    if (loaded != null)
                    {
                        pb.Image = loaded;
                        pb.Refresh();
                    }
                };

                if (canLoad)
                {
                    Image cached = ThumbCache.Get(path, 56, 70, this, onLoaded);
                    if (cached != null) pb.Image = cached;
                }

                pb.Click += delegate
                {
                    currentImage = idx;
                    ShowCurrentImage();
                    foreach (Control c in thumbs.Controls) c.Invalidate();
                };

                thumbs.Controls.Add(pb);
                thumbBoxes.Add(pb);
            }
            thumbs.ResumeLayout();

            if (images.Count == 0)
            {
                Label hint = new Label();
                hint.Text = "还没有预览图";
                hint.AutoSize = true;
                hint.ForeColor = Theme.Muted;
                hint.Font = Theme.F(8.5f);
                hint.Margin = new Padding(2, 26, 0, 0);
                thumbs.Controls.Add(hint);
            }
        }

        private void ShowCurrentImage()
        {
            DisposePreview();
            if (images.Count == 0 || currentImage >= images.Count)
            {
                preview.Image = null;
                return;
            }
            previewImage = ThumbCache.LoadFit(images[currentImage], 1400, 1400);
            preview.Image = previewImage;
        }

        /* ---------------- 操作 ---------------- */

        private void ImportImages()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择预览图";
                dlg.Filter = "图片|*.png;*.jpg;*.jpeg;*.gif;*.bmp|所有文件|*.*";
                dlg.Multiselect = true;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string targetDir = isNew ? stagingDir : person.Folder;
                foreach (string f in dlg.FileNames)
                {
                    try
                    {
                        Repo.ImportImage(targetDir, f);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("导入失败：" + f + Environment.NewLine + ex.Message,
                                        "导入预览图", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                ReloadImages();
                Shell.Toast("已导入 " + dlg.FileNames.Length + " 张预览图");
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

            try
            {
                if (isNew)
                {
                    string target = Path.Combine(Repo.PersonRoot, name);
                    if (Directory.Exists(target))
                    {
                        MessageBox.Show("已经存在同名的人设：" + name, "保存失败",
                                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    Person created = Repo.CreatePerson(name);
                    MoveStagedImages(created.Folder);
                    Repo.SavePerson(created, name, keyField.Text, presetField.Text, noteField.Text);
                }
                else
                {
                    Repo.SavePerson(person, name, keyField.Text, presetField.Text, noteField.Text);
                }

                Repo.Reload();
                ClearStaging();
                Shell.GoPersons();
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
            Shell.GoPersons();
        }
    }
}
