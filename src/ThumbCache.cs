using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Kisegae
{
    /// <summary>
    /// 缩略图缓存：按需加载、后台解码、LRU 淘汰。
    /// 430 套图不会一次性读进内存。
    /// </summary>
    public static class ThumbCache
    {
        private const int MaxEntries = 260;

        private static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();
        private static readonly HashSet<string> loading = new HashSet<string>();
        private static readonly LinkedList<string> order = new LinkedList<string>();
        private static readonly object gate = new object();

        public static Image Get(string path, int w, int h, Control invoker, EventHandler onReady)
        {
            if (string.IsNullOrEmpty(path) || w <= 0 || h <= 0) return null;
            string key = path + "|" + w + "x" + h;

            lock (gate)
            {
                Image img;
                if (cache.TryGetValue(key, out img))
                {
                    Touch(key);
                    return img;
                }
                if (loading.Contains(key)) return null;
                loading.Add(key);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                Image result = null;
                try
                {
                    result = Load(path, w, h);
                }
                catch (Exception) { }

                lock (gate)
                {
                    loading.Remove(key);
                    if (result != null)
                    {
                        cache[key] = result;
                        order.AddLast(key);
                        Trim();
                    }
                }

                if (result != null && invoker != null && onReady != null)
                {
                    try
                    {
                        if (invoker.IsHandleCreated && !invoker.IsDisposed)
                            invoker.BeginInvoke(onReady, new object[] { invoker, EventArgs.Empty });
                    }
                    catch (Exception) { }
                }
            });

            return null;
        }

        private static void Touch(string key)
        {
            LinkedListNode<string> node = order.Find(key);
            if (node != null)
            {
                order.Remove(node);
                order.AddLast(node);
            }
        }

        private static void Trim()
        {
            while (cache.Count > MaxEntries && order.Count > 0)
            {
                string oldest = order.First.Value;
                order.RemoveFirst();
                Image img;
                if (cache.TryGetValue(oldest, out img))
                {
                    cache.Remove(oldest);
                    try { img.Dispose(); } catch (Exception) { }
                }
            }
        }

        private static Image Load(string path, int w, int h)
        {
            if (!File.Exists(path)) return null;

            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image src = Image.FromStream(ms))
            {
                // 按「填满」比例缩放，居中裁切
                double sw = (double)w / src.Width;
                double sh = (double)h / src.Height;
                double scale = Math.Max(sw, sh);
                int dw = (int)Math.Ceiling(src.Width * scale);
                int dh = (int)Math.Ceiling(src.Height * scale);

                Bitmap bmp = new Bitmap(w, h);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.FromArgb(232, 236, 240));
                    // 竖图优先保留上半部分（头发/脸），别按正中间裁
                    int ox = (w - dw) / 2;
                    int oy = (int)((h - dh) * 0.18);
                    g.DrawImage(src, new Rectangle(ox, oy, dw, dh));
                }
                return bmp;
            }
        }

        /// <summary>原图（按比例缩放到容器内，用于大图预览）</summary>
        public static Image LoadFit(string path, int maxW, int maxH)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image src = Image.FromStream(ms))
            {
                double scale = Math.Min((double)maxW / src.Width, (double)maxH / src.Height);
                if (scale > 1.0) scale = 1.0;
                int dw = Math.Max(1, (int)(src.Width * scale));
                int dh = Math.Max(1, (int)(src.Height * scale));

                Bitmap bmp = new Bitmap(dw, dh);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(src, new Rectangle(0, 0, dw, dh));
                }
                return bmp;
            }
        }
    }
}
