using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Kisegae
{
    public class FavoriteItem
    {
        public string Name = "";
        public string Text = "";
        public long Time;
    }

    public static class FavoriteStore
    {
        public static string PathOf(string root)
        {
            return Path.Combine(root, "收藏.json");
        }

        public static List<FavoriteItem> Load(string root)
        {
            List<FavoriteItem> list = new List<FavoriteItem>();
            try
            {
                string path = PathOf(root);
                if (!File.Exists(path)) return list;

                JavaScriptSerializer ser = new JavaScriptSerializer();
                object[] arr = ser.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as object[];
                if (arr == null) return list;

                foreach (object o in arr)
                {
                    Dictionary<string, object> m = o as Dictionary<string, object>;
                    if (m == null) continue;

                    FavoriteItem it = new FavoriteItem();
                    object v;
                    if (m.TryGetValue("name", out v) && v != null) it.Name = v.ToString();
                    if (m.TryGetValue("text", out v) && v != null) it.Text = v.ToString();
                    if (m.TryGetValue("time", out v) && v != null)
                    {
                        long t;
                        if (long.TryParse(v.ToString(), out t)) it.Time = t;
                    }
                    if (it.Text.Length > 0) list.Add(it);
                }
            }
            catch (Exception) { }
            return list;
        }

        public static void Save(string root, List<FavoriteItem> list)
        {
            List<object> arr = new List<object>();
            foreach (FavoriteItem it in list)
            {
                Dictionary<string, object> m = new Dictionary<string, object>();
                m["name"] = it.Name;
                m["text"] = it.Text;
                m["time"] = it.Time;
                arr.Add(m);
            }
            JavaScriptSerializer ser = new JavaScriptSerializer();
            File.WriteAllText(PathOf(root), ser.Serialize(arr.ToArray()), new UTF8Encoding(false));
        }
    }

    /* ==================== 收藏夹窗口 ==================== */

    public class FavoritesDialog : Form
    {
        public string PickedText;

        private readonly string root;
        private List<FavoriteItem> items;
        private ListBox list;

        public FavoritesDialog(string appRoot)
        {
            root = appRoot;
            items = FavoriteStore.Load(root);

            Text = "收藏夹";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(620, 460);
            BackColor = Theme.Surface;
            Font = Theme.F(9.5f);

            Label head = Theme.Heading("收藏夹", 12f);
            head.Location = new Point(22, 16);
            Controls.Add(head);

            Label tip = Theme.Caption("双击载入到左边输入框；也可以只复制");
            tip.Location = new Point(22, 44);
            Controls.Add(tip);

            list = new ListBox();
            list.Location = new Point(22, 72);
            list.Size = new Size(576, 300);
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Theme.SurfaceAlt;
            list.Font = Theme.F(9f);
            list.IntegralHeight = false;
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 44;
            list.DrawItem += List_DrawItem;
            list.DoubleClick += delegate { LoadPicked(); };
            Controls.Add(list);

            PillButton load = Theme.Button("载入", "check", ButtonKind.Primary);
            load.Location = new Point(22, 392);
            load.Click += delegate { LoadPicked(); };
            Controls.Add(load);

            PillButton copy = Theme.Button("复制", "copy", ButtonKind.Ghost);
            copy.Location = new Point(134, 392);
            copy.Click += delegate { CopyPicked(); };
            Controls.Add(copy);

            PillButton del = Theme.Button("删除", null, ButtonKind.Ghost);
            del.Location = new Point(246, 392);
            del.Click += delegate { DeletePicked(); };
            Controls.Add(del);

            PillButton close = Theme.Button("关闭", null, ButtonKind.Ghost);
            close.Location = new Point(498, 392);
            close.Click += delegate { Close(); };
            Controls.Add(close);

            Refresh();
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }

        private new void Refresh()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (FavoriteItem it in items) list.Items.Add(it);
            list.EndUpdate();
            if (items.Count == 0) list.Items.Add("（还没有收藏，先去「一键换装」页点「收藏当前」）");
        }

        private FavoriteItem Selected()
        {
            if (items.Count == 0) return null;
            int i = list.SelectedIndex;
            if (i < 0 || i >= items.Count) return null;
            return items[i];
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;

            bool isItem = e.Index < items.Count;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

            using (SolidBrush b = new SolidBrush(sel ? Theme.AccentSoft : Theme.SurfaceAlt))
                e.Graphics.FillRectangle(b, e.Bounds);

            if (!isItem)
            {
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(),
                    Theme.F(9f), e.Bounds, Theme.Muted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            FavoriteItem it = items[e.Index];
            TextRenderer.DrawText(e.Graphics, it.Name, Theme.FB(9f),
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 6, e.Bounds.Width - 24, 20),
                sel ? Theme.AccentDark : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(e.Graphics, it.Text, Theme.F(8f),
                new Rectangle(e.Bounds.X + 12, e.Bounds.Y + 24, e.Bounds.Width - 24, 18),
                Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        private void LoadPicked()
        {
            FavoriteItem it = Selected();
            if (it == null) return;
            PickedText = it.Text;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void CopyPicked()
        {
            FavoriteItem it = Selected();
            if (it == null) return;
            try
            {
                Clipboard.SetText(it.Text);
                MessageBox.Show("已复制到剪贴板。", "收藏夹", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制失败：" + ex.Message, "收藏夹", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void DeletePicked()
        {
            FavoriteItem it = Selected();
            if (it == null) return;
            if (MessageBox.Show("删掉这条收藏？\n\n" + it.Name, "收藏夹",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            items.Remove(it);
            try
            {
                FavoriteStore.Save(root, items);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败：" + ex.Message, "收藏夹", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            Refresh();
            if (items.Count > 0) list.SelectedIndex = 0;
        }
    }
}
