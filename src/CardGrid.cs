using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Kisegae
{
    public class GridItem
    {
        public string Key;
        public string Title;
        public string Subtitle;
        public string ImagePath;
        public bool IsAdd;
        public string AddLabel;
        public object Data;
    }

    public class GridClickEventArgs : EventArgs
    {
        public GridItem Item;
        public int Index;
        public bool OnImage;
        public bool OnText;
    }

    /// <summary>卡片网格：自绘卡片 + 自绘细滚动条 + 按需加载缩略图</summary>
    public class CardGrid : Control
    {
        public List<GridItem> Items = new List<GridItem>();
        public event EventHandler<GridClickEventArgs> ItemClicked;

        public int CardWidth = 168;
        public int ImageHeight = 202;
        public int TitleHeight = 30;
        public int SubtitleHeight = 0;
        public int GapX = 16;
        public int GapY = 16;
        public int PaddingX = 2;
        public int PaddingY = 2;
        public string EmptyText = "这里还没有内容";

        private const int ScrollBarW = 10;
        private int scrollValue;
        private int hoverIndex = -1;
        private int columns = 1;
        private int rows;

        private bool draggingThumb;
        private int dragStartY;
        private int dragStartValue;

        public CardGrid()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Theme.Page;
        }

        public int CardHeight
        {
            get { return ImageHeight + TitleHeight + SubtitleHeight; }
        }

        public void SetItems(List<GridItem> items, bool keepScroll)
        {
            int old = scrollValue;
            Items = items ?? new List<GridItem>();
            hoverIndex = -1;
            Recalc();
            scrollValue = keepScroll ? Math.Min(old, MaxScroll()) : 0;
            Invalidate();
        }

        private int ViewHeight
        {
            get { return Height - PaddingY * 2; }
        }

        private int ContentHeight
        {
            get { return rows * (CardHeight + GapY) - GapY; }
        }

        private int MaxScroll()
        {
            int max = ContentHeight - ViewHeight;
            return max > 0 ? max : 0;
        }

        private void Recalc()
        {
            int usable = Width - PaddingX * 2 - ScrollBarW;
            if (usable < CardWidth) usable = CardWidth;
            columns = (usable + GapX) / (CardWidth + GapX);
            if (columns < 1) columns = 1;
            rows = Items.Count == 0 ? 0 : (Items.Count + columns - 1) / columns;

            int max = MaxScroll();
            if (scrollValue > max) scrollValue = max;
            if (scrollValue < 0) scrollValue = 0;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Recalc();
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            int max = MaxScroll();
            if (max > 0)
            {
                int v = scrollValue - Math.Sign(e.Delta) * (CardHeight / 2);
                if (v < 0) v = 0;
                if (v > max) v = max;
                scrollValue = v;
                Invalidate();
            }
            base.OnMouseWheel(e);
        }

        /* ---------- 滚动条 ---------- */

        private Rectangle ThumbRect()
        {
            int contentH = ContentHeight;
            int viewH = ViewHeight;
            if (contentH <= viewH || contentH <= 0) return Rectangle.Empty;

            int trackH = viewH;
            int thumbH = Math.Max(36, (int)((long)viewH * viewH / contentH));
            int max = MaxScroll();
            int t = max > 0 ? (int)((long)scrollValue * (trackH - thumbH) / max) : 0;

            return new Rectangle(Width - ScrollBarW + 2, PaddingY + t, 6, thumbH);
        }

        private Rectangle TrackRect()
        {
            return new Rectangle(Width - ScrollBarW, PaddingY, ScrollBarW, ViewHeight);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;

            Rectangle thumb = ThumbRect();
            if (thumb.IsEmpty) return;

            if (thumb.Contains(e.Location))
            {
                draggingThumb = true;
                dragStartY = e.Y;
                dragStartValue = scrollValue;
                Capture = true;
            }
            else if (TrackRect().Contains(e.Location))
            {
                int max = MaxScroll();
                scrollValue += e.Y < thumb.Y ? -ViewHeight : ViewHeight;
                if (scrollValue < 0) scrollValue = 0;
                if (scrollValue > max) scrollValue = max;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (draggingThumb)
            {
                Rectangle thumb = ThumbRect();
                int trackH = ViewHeight;
                int span = trackH - thumb.Height;
                if (span > 0)
                {
                    int max = MaxScroll();
                    int delta = (int)((long)(e.Y - dragStartY) * max / span);
                    int v = dragStartValue + delta;
                    if (v < 0) v = 0;
                    if (v > max) v = max;
                    scrollValue = v;
                    Invalidate();
                }
                return;
            }

            bool dummy1, dummy2;
            int idx = HitTest(e.Location, out dummy1, out dummy2);
            bool onThumb = !ThumbRect().IsEmpty && ThumbRect().Contains(e.Location);
            Cursor cur = onThumb ? Cursors.Hand : (idx >= 0 ? Cursors.Hand : Cursors.Default);

            if (idx != hoverIndex || Cursor != cur)
            {
                hoverIndex = idx;
                Cursor = cur;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (draggingThumb)
            {
                draggingThumb = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1)
            {
                hoverIndex = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        private Rectangle CardRect(int index)
        {
            int col = index % columns;
            int row = index / columns;
            return new Rectangle(
                PaddingX + col * (CardWidth + GapX),
                PaddingY + row * (CardHeight + GapY) - scrollValue,
                CardWidth,
                CardHeight);
        }

        private int HitTest(Point p, out bool onImage, out bool onText)
        {
            onImage = false;
            onText = false;
            if (rows == 0 || p.X > Width - ScrollBarW) return -1;

            int relY = p.Y - PaddingY + scrollValue;
            if (relY < 0) return -1;

            int row = relY / (CardHeight + GapY);
            int col = (p.X - PaddingX) / (CardWidth + GapX);
            if (col < 0 || col >= columns) return -1;

            int index = row * columns + col;
            if (index < 0 || index >= Items.Count) return -1;

            Rectangle r = CardRect(index);
            if (!r.Contains(p)) return -1;

            onImage = p.Y < r.Y + ImageHeight;
            onText = !onImage;
            return index;
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.X > Width - ScrollBarW) return;

            bool onImage, onText;
            int idx = HitTest(e.Location, out onImage, out onText);
            if (idx < 0 || ItemClicked == null) return;

            GridClickEventArgs args = new GridClickEventArgs();
            args.Item = Items[idx];
            args.Index = idx;
            args.OnImage = onImage;
            args.OnText = onText;
            ItemClicked(this, args);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            if (Items.Count == 0)
            {
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    using (SolidBrush b = new SolidBrush(Theme.Muted))
                        g.DrawString(EmptyText, Theme.F(10f), b, ClientRectangle, sf);
                }
                return;
            }

            Rectangle clip = e.ClipRectangle;
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = CardRect(i);
                if (r.Bottom < clip.Top - 4 || r.Top > clip.Bottom + 4) continue;
                DrawCard(g, Items[i], r, i == hoverIndex);
            }

            DrawScrollbar(g);
        }

        private void DrawScrollbar(Graphics g)
        {
            Rectangle thumb = ThumbRect();
            if (thumb.IsEmpty) return;

            using (GraphicsPath path = Theme.Round(thumb, 3))
            {
                bool active = draggingThumb || (hoverIndex >= 0 && false);
                Color c = draggingThumb ? Color.FromArgb(150, 158, 170) : Color.FromArgb(198, 205, 213);
                using (SolidBrush b = new SolidBrush(c))
                    g.FillPath(b, path);
            }
        }

        private void DrawCard(Graphics g, GridItem item, Rectangle r, bool hover)
        {
            int radius = 10;

            using (GraphicsPath path = Theme.Round(r, radius))
            {
                using (SolidBrush bg = new SolidBrush(Theme.Surface))
                    g.FillPath(bg, path);

                if (item.IsAdd)
                {
                    using (Pen pen = new Pen(Theme.LineStrong, 1.2f))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        using (GraphicsPath inset = Theme.Round(Rectangle.Inflate(r, -1, -1), radius))
                            g.DrawPath(pen, inset);
                    }
                }
                else
                {
                    using (Pen pen = new Pen(hover ? Theme.Accent : Theme.Line, hover ? 1.6f : 1f))
                        g.DrawPath(pen, path);
                }

                Rectangle imgRect = new Rectangle(r.X, r.Y, r.Width, ImageHeight);
                if (!item.IsAdd && !string.IsNullOrEmpty(item.ImagePath))
                {
                    Image thumb = ThumbCache.Get(item.ImagePath, imgRect.Width, imgRect.Height,
                                                 this, delegate { Invalidate(); });
                    Region old = g.Clip;
                    g.SetClip(path);
                    if (thumb != null)
                        g.DrawImage(thumb, imgRect);
                    else
                    {
                        using (SolidBrush ph = new SolidBrush(Theme.ImageBg))
                            g.FillRectangle(ph, imgRect);
                    }
                    g.Clip = old;
                    if (old != null) old.Dispose();
                }
                else if (!item.IsAdd)
                {
                    using (SolidBrush ph = new SolidBrush(Theme.ImageBg))
                    using (GraphicsPath top = Theme.Round(
                        Rectangle.FromLTRB(r.X, r.Y, r.Right, r.Y + ImageHeight), radius))
                        g.FillPath(ph, top);
                }
            }

            if (item.IsAdd)
            {
                DrawAddCard(g, item, r);
                return;
            }

            int y = r.Y + ImageHeight;
            if (TitleHeight > 0 && !string.IsNullOrEmpty(item.Title))
            {
                Rectangle tr = new Rectangle(r.X + 10, y + 3, r.Width - 20, TitleHeight - 6);
                TextRenderer.DrawText(g, item.Title, Theme.FB(8.8f), tr, Theme.Text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                y += TitleHeight;
            }

            if (SubtitleHeight > 0 && !string.IsNullOrEmpty(item.Subtitle))
            {
                Rectangle sr = new Rectangle(r.X + 10, y + 3, r.Width - 20, SubtitleHeight - 8);
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Near;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags = StringFormatFlags.LineLimit;
                    using (SolidBrush b = new SolidBrush(Theme.Text2))
                        g.DrawString(item.Subtitle, Theme.F(8f), b, sr, sf);
                }
            }
        }

        private void DrawAddCard(Graphics g, GridItem item, Rectangle r)
        {
            Point center = new Point(r.X + r.Width / 2, r.Y + r.Height / 2 - 12);

            using (SolidBrush b = new SolidBrush(Theme.AccentSoft))
                g.FillEllipse(b, center.X - 25, center.Y - 25, 50, 50);

            IconPainter.Draw(g, "plus", new Rectangle(center.X - 10, center.Y - 10, 20, 20), Theme.Accent, 1.8f);

            Rectangle tr = new Rectangle(r.X + 8, center.Y + 32, r.Width - 16, 26);
            TextRenderer.DrawText(g, item.AddLabel ?? "新增", Theme.F(9f), tr, Theme.Text2,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
