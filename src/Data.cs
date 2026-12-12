using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Kisegae
{
    public static class TextFile
    {
        /// <summary>读文本：优先 UTF-8（含 BOM），失败再按 GBK 读，兼容记事本另存的旧文件</summary>
        public static string Read(string path)
        {
            if (path == null || !File.Exists(path)) return "";
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (Exception)
            {
                try { return Encoding.GetEncoding(936).GetString(bytes); }
                catch (Exception) { return Encoding.UTF8.GetString(bytes); }
            }
        }

        public static void Write(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text ?? "", new UTF8Encoding(false));
        }
    }

    public class Person
    {
        public string Folder;
        public string Name;
        public List<string> Images = new List<string>();
        public string KeyFeatures = "";
        public string PresetOutfit = "";
        public string Notes = "";

        public string Cover
        {
            get { return Images.Count > 0 ? Images[0] : null; }
        }
    }

    public class Clothing
    {
        public string Folder;
        public string Category = "";
        public string Name;
        public List<string> Images = new List<string>();
        public string Tags = "";
        public string TagFile;

        public string Cover
        {
            get { return Images.Count > 0 ? Images[0] : null; }
        }
    }

    /// <summary>磁盘读写：人设/服装 的扫描、新建、保存</summary>
    public class Repo
    {
        public readonly string Root;
        public readonly string PersonRoot;
        public readonly string ClothingRoot;
        public readonly string TempRoot;

        public List<Person> Persons = new List<Person>();
        public List<Clothing> Clothings = new List<Clothing>();
        public List<string> Categories = new List<string>();

        public const string NoCategory = "";

        public Repo(string root)
        {
            Root = root;
            PersonRoot = Path.Combine(root, "人设");
            ClothingRoot = Path.Combine(root, "服装");
            TempRoot = Path.Combine(root, "临时");
        }

        public void EnsureFolders()
        {
            Directory.CreateDirectory(PersonRoot);
            Directory.CreateDirectory(ClothingRoot);
        }

        public void CleanTemp()
        {
            try
            {
                if (Directory.Exists(TempRoot)) Directory.Delete(TempRoot, true);
            }
            catch (Exception) { }
        }

        public static bool IsImage(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".gif" || ext == ".bmp";
        }

        public static List<string> ListImages(string dir)
        {
            List<string> list = new List<string>();
            if (!Directory.Exists(dir)) return list;

            foreach (string f in Directory.GetFiles(dir))
                if (IsImage(f)) list.Add(f);

            // 也认「预览图」子文件夹
            string sub = Path.Combine(dir, "预览图");
            if (Directory.Exists(sub))
                foreach (string f in Directory.GetFiles(sub))
                    if (IsImage(f)) list.Add(f);

            list.Sort(StringComparer.CurrentCulture);
            return list;
        }

        public static string FindTagFile(string dir)
        {
            // 认这几种叫法：标签.txt / tag.txt / 任意 *.desc.txt / 目录里唯一的 txt
            string preferred = Path.Combine(dir, "标签.txt");
            if (File.Exists(preferred)) return preferred;

            preferred = Path.Combine(dir, "tag.txt");
            if (File.Exists(preferred)) return preferred;

            string[] txts = Directory.GetFiles(dir, "*.txt");
            foreach (string t in txts)
                if (t.ToLowerInvariant().EndsWith(".desc.txt")) return t;
            if (txts.Length > 0) return txts[0];
            return null;
        }

        public void Reload()
        {
            Persons.Clear();
            Clothings.Clear();
            Categories.Clear();
            EnsureFolders();
            LoadPersons();
            LoadClothings();
        }

        private void LoadPersons()
        {
            foreach (string dir in Directory.GetDirectories(PersonRoot))
            {
                string name = Path.GetFileName(dir);
                if (name.StartsWith(".")) continue;

                Person p = new Person();
                p.Folder = dir;
                p.Name = name;
                p.Images = ListImages(dir);
                p.KeyFeatures = TextFile.Read(Path.Combine(dir, "关键特征.txt"));
                p.PresetOutfit = TextFile.Read(Path.Combine(dir, "预设服装.txt"));
                p.Notes = TextFile.Read(Path.Combine(dir, "备注.txt"));
                Persons.Add(p);
            }
            Persons.Sort(delegate (Person a, Person b)
            {
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
        }

        private void LoadClothings()
        {
            List<string> categoryNames = new List<string>();

            foreach (string dir in Directory.GetDirectories(ClothingRoot))
            {
                string folderName = Path.GetFileName(dir);
                if (folderName.StartsWith(".")) continue;

                List<string> imgs = ListImages(dir);
                if (imgs.Count > 0)
                {
                    // 平铺：服装/<名字>/
                    Clothings.Add(MakeClothing(dir, "", folderName));
                    continue;
                }

                // 分类：服装/<预设库>/<名字>/
                // 空分类文件夹也登记，这样「预设库」下拉里能直接选到（方便往里放衣服）
                if (!categoryNames.Contains(folderName)) categoryNames.Add(folderName);

                foreach (string sub in Directory.GetDirectories(dir))
                {
                    if (ListImages(sub).Count > 0)
                        Clothings.Add(MakeClothing(sub, folderName, Path.GetFileName(sub)));
                }
            }

            Clothings.Sort(delegate (Clothing a, Clothing b)
            {
                int c = string.Compare(a.Category, b.Category, StringComparison.CurrentCulture);
                if (c != 0) return c;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });

            foreach (Clothing c in Clothings)
                if (!string.IsNullOrEmpty(c.Category) && !categoryNames.Contains(c.Category))
                    categoryNames.Add(c.Category);

            categoryNames.Sort(StringComparer.CurrentCulture);
            Categories.AddRange(categoryNames);
        }

        private Clothing MakeClothing(string dir, string category, string name)
        {
            Clothing c = new Clothing();
            c.Folder = dir;
            c.Category = category;
            c.Name = name;
            c.Images = ListImages(dir);
            c.TagFile = FindTagFile(dir);
            if (c.TagFile != null) c.Tags = TextFile.Read(c.TagFile);
            return c;
        }

        /* ---------- 人设 ---------- */

        public Person CreatePerson(string name)
        {
            string dir = Path.Combine(PersonRoot, name);
            Directory.CreateDirectory(dir);
            Person p = new Person();
            p.Folder = dir;
            p.Name = name;
            return p;
        }

        public void SavePerson(Person p, string newName, string keyFeatures, string presetOutfit, string notes)
        {
            newName = (newName ?? "").Trim();
            if (newName.Length == 0) throw new InvalidOperationException("人设名字不能为空");

            string target = Path.Combine(PersonRoot, newName);
            if (!string.Equals(p.Folder, target, StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(target))
                    throw new InvalidOperationException("已经存在同名的人设：" + newName);
                Directory.Move(p.Folder, target);
                p.Folder = target;
            }

            p.Name = newName;
            Directory.CreateDirectory(p.Folder);
            TextFile.Write(Path.Combine(p.Folder, "关键特征.txt"), keyFeatures);
            TextFile.Write(Path.Combine(p.Folder, "预设服装.txt"), presetOutfit);
            TextFile.Write(Path.Combine(p.Folder, "备注.txt"), notes);
        }

        /* ---------- 服装 ---------- */

        public static string CategoryFolder(string clothingRoot, string category)
        {
            if (string.IsNullOrEmpty(category)) return clothingRoot;
            return Path.Combine(clothingRoot, category.Trim());
        }

        public Clothing CreateClothing(string name, string category)
        {
            string parent = CategoryFolder(ClothingRoot, category);
            Directory.CreateDirectory(parent);

            // 允许重名（各自独立文件夹）时自动加后缀
            string target = Path.Combine(parent, name);
            int n = 2;
            while (Directory.Exists(target))
            {
                target = Path.Combine(parent, name + "-" + n);
                n++;
            }
            Directory.CreateDirectory(target);

            Clothing c = new Clothing();
            c.Folder = target;
            c.Name = Path.GetFileName(target);
            c.Category = category ?? "";
            return c;
        }

        public void SaveClothing(Clothing c, string newName, string category, string tags)
        {
            newName = (newName ?? "").Trim();
            if (newName.Length == 0) throw new InvalidOperationException("服装名字不能为空");
            category = category == null ? "" : category.Trim();

            string parent = CategoryFolder(ClothingRoot, category);
            Directory.CreateDirectory(parent);
            string target = Path.Combine(parent, newName);

            if (!string.Equals(c.Folder, target, StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(target))
                    throw new InvalidOperationException("该预设库下已经存在同名服装：" + newName);
                Directory.Move(c.Folder, target);
                c.Folder = target;
            }

            c.Name = newName;
            c.Category = category;

            string tagFile = c.TagFile;
            if (tagFile == null || !File.Exists(tagFile))
                tagFile = Path.Combine(c.Folder, "标签.txt");
            TextFile.Write(tagFile, tags);
            c.TagFile = tagFile;
            c.Tags = tags;
        }

        /* ---------- 图片 ---------- */

        /// <summary>把外部图片复制进实体文件夹，按 01、02 命名</summary>
        public static string ImportImage(string targetDir, string sourcePath)
        {
            Directory.CreateDirectory(targetDir);
            string ext = Path.GetExtension(sourcePath);
            if (string.IsNullOrEmpty(ext)) ext = ".png";

            int n = 1;
            string dest;
            do
            {
                dest = Path.Combine(targetDir, n.ToString("00") + ext);
                n++;
            } while (File.Exists(dest) && n < 10000);

            File.Copy(sourcePath, dest, false);
            return dest;
        }

        public static string RenameImage(string path, string newBaseName)
        {
            newBaseName = (newBaseName ?? "").Trim();
            if (newBaseName.Length == 0) throw new InvalidOperationException("图片名字不能为空");

            string dir = Path.GetDirectoryName(path);
            string ext = Path.GetExtension(path);
            string clean = newBaseName;
            foreach (char bad in Path.GetInvalidFileNameChars())
                clean = clean.Replace(bad.ToString(), "");

            string dest = Path.Combine(dir, clean + ext);
            if (string.Equals(dest, path, StringComparison.OrdinalIgnoreCase)) return path;
            if (File.Exists(dest)) throw new InvalidOperationException("已经有同名图片：" + clean + ext);

            File.Move(path, dest);
            return dest;
        }
    }
}
