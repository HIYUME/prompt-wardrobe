using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace Kisegae
{
    /// <summary>数据层自检：不弹窗，只跑文件读写，结果写到 exe 旁边的「自检结果.txt」</summary>
    public static class SelfTest
    {
        private static int fail;
        private static List<string> log = new List<string>();

        private static void Check(bool ok, string name)
        {
            Check(ok, name, null);
        }

        private static void Check(bool ok, string name, string detail)
        {
            if (!ok) fail++;
            string line = (ok ? "PASS  " : "FAIL  ") + name + (detail == null ? "" : "  -> " + detail);
            log.Add(line);
            Console.WriteLine(line);
        }

        public static int Run()
        {
            string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                                       "_selftest_" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);

                Repo repo = new Repo(root);
                repo.EnsureFolders();
                repo.Reload();

                Check(repo.Persons.Count == 0 && repo.Clothings.Count == 0, "空目录初次扫描", "0/0");

                /* ---- 1. 新建人设 ---- */
                Person p = repo.CreatePerson("小雅");
                string png = Path.Combine(root, "sample.png");
                MakePng(png, 60, 80);
                Repo.ImportImage(p.Folder, png);
                TextFile.Write(Path.Combine(p.Folder, "关键特征.txt"), "银发, 蓝眼, 双马尾");
                TextFile.Write(Path.Combine(p.Folder, "预设服装.txt"), "白色连衣裙, 长袜");
                TextFile.Write(Path.Combine(p.Folder, "备注.txt"), "说话轻声细语");

                repo.Reload();
                Check(repo.Persons.Count == 1, "人设被扫描到", repo.Persons.Count.ToString());
                Person loaded = repo.Persons[0];
                Check(loaded.Name == "小雅", "中文文件夹名识别", loaded.Name);
                Check(loaded.Images.Count == 1, "人设预览图识别", loaded.Images.Count.ToString());
                Check(loaded.KeyFeatures == "银发, 蓝眼, 双马尾", "关键特征读取", loaded.KeyFeatures);
                Check(loaded.PresetOutfit == "白色连衣裙, 长袜", "预设服装读取", loaded.PresetOutfit);
                Check(loaded.Notes == "说话轻声细语", "备注读取", loaded.Notes);

                /* ---- 2. GBK 编码的 txt 也能读 ---- */
                byte[] gbk = Encoding.GetEncoding(936).GetBytes("黑色风衣, 墨镜");
                File.WriteAllBytes(Path.Combine(p.Folder, "预设服装.txt"), gbk);
                repo.Reload();
                Check(repo.Persons[0].PresetOutfit == "黑色风衣, 墨镜", "GBK 文本兼容", repo.Persons[0].PresetOutfit);

                /* ---- 3. 服装：分类结构 ---- */
                Clothing c1 = repo.CreateClothing("水手服", "制服");
                Repo.ImportImage(c1.Folder, png);
                TextFile.Write(Path.Combine(c1.Folder, "标签.txt"), "sailor uniform, 蓝白");

                /* ---- 4. 服装：平铺结构 + desc.txt ---- */
                string flat = Path.Combine(repo.ClothingRoot, "晚礼服");
                Directory.CreateDirectory(flat);
                Repo.ImportImage(flat, png);
                TextFile.Write(Path.Combine(flat, "晚礼服.png.desc.txt"), "evening gown, 银色");

                repo.Reload();
                Check(repo.Clothings.Count == 2, "服装数量", repo.Clothings.Count.ToString());

                Clothing sailor = null, gown = null;
                foreach (Clothing c in repo.Clothings)
                {
                    if (c.Name == "水手服") sailor = c;
                    if (c.Name == "晚礼服") gown = c;
                }
                Check(sailor != null && sailor.Category == "制服", "预设库（分类文件夹）识别",
                      sailor == null ? "null" : sailor.Category);
                Check(sailor != null && sailor.Tags == "sailor uniform, 蓝白", "标签.txt 读取",
                      sailor == null ? "null" : sailor.Tags);
                Check(gown != null && gown.Category == "", "平铺服装归为未分类",
                      gown == null ? "null" : "[" + gown.Category + "]");
                Check(gown != null && gown.Tags == "evening gown, 银色", "desc.txt 标签兼容",
                      gown == null ? "null" : gown.Tags);
                Check(repo.Categories.Count == 1 && repo.Categories[0] == "制服", "分类列表",
                      string.Join("/", repo.Categories.ToArray()));

                /* ---- 5. 人设改名 = 文件夹改名 ---- */
                repo.SavePerson(repo.Persons[0], "小雅-改", "银发", "白裙", "备注");
                Check(Directory.Exists(Path.Combine(repo.PersonRoot, "小雅-改")), "人设改名后文件夹移动");
                repo.Reload();
                Check(repo.Persons[0].Name == "小雅-改", "改名后重新扫描", repo.Persons[0].Name);

                /* ---- 6. 服装换分类 ---- */
                repo.SaveClothing(sailor, "水手服", "泳装", "sailor uniform");
                Check(Directory.Exists(Path.Combine(repo.ClothingRoot, "泳装", "水手服")), "服装换分类后文件夹移动");
                repo.Reload();
                Clothing moved = null;
                foreach (Clothing c in repo.Clothings)
                    if (c.Name == "水手服") moved = c;
                Check(moved != null && moved.Category == "泳装", "换分类后重新扫描",
                      moved == null ? "null" : moved.Category);

                /* ---- 7. 图片导入编号 ---- */
                string second = Repo.ImportImage(moved.Folder, png);
                Check(Path.GetFileName(second) == "02.png", "第二张图片命名为 02.png", Path.GetFileName(second));

                /* ---- 8. 图片重命名 ---- */
                string renamed = Repo.RenameImage(second, "三视图");
                Check(Path.GetFileName(renamed) == "三视图.png", "图片重命名", Path.GetFileName(renamed));

                /* ---- 9. tag 合并 ---- */
                string merged = TagUtil.Merge("a, b，c", "b、d");
                Check(merged == "a, b, c, d", "tag 合并去重", merged);

                string nameError;
                Check(!Util.IsValidName("a/b", out nameError), "非法名字被拦截", "a/b");
            }
            catch (Exception ex)
            {
                fail++;
                log.Add("EXCEPTION " + ex);
                Console.WriteLine("EXCEPTION " + ex);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(root)) Directory.Delete(root, true);
                }
                catch (Exception) { }
            }

            string outFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "自检结果.txt");
            try
            {
                File.WriteAllText(outFile,
                    "共 " + (log.Count - fail) + "/" + log.Count + " 项通过" + Environment.NewLine + Environment.NewLine +
                    string.Join(Environment.NewLine, log.ToArray()) + Environment.NewLine,
                    new UTF8Encoding(false));
            }
            catch (Exception) { }

            return fail;
        }

        private static void MakePng(string path, int w, int h)
        {
            using (Bitmap bmp = new Bitmap(w, h))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(120, 160, 210));
                    g.FillEllipse(Brushes.White, w / 4, h / 4, w / 2, h / 2);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }
    }
}
