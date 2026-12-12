using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Kisegae
{
    /* ==================== 翻译服务商定义 ==================== */

    public class ProviderField
    {
        public string Key;
        public string Label;
        public string Default;
        public bool Secret;

        public ProviderField(string key, string label, string def, bool secret)
        {
            Key = key; Label = label; Default = def; Secret = secret;
        }

        public ProviderField(string key, string label) : this(key, label, "", false) { }
        public ProviderField(string key, string label, string def) : this(key, label, def, false) { }
    }

    public class ProviderSpec
    {
        public string Key;
        public string Name;
        public string Group;
        public ProviderField[] Fields;

        public ProviderSpec(string key, string name, string group, params ProviderField[] fields)
        {
            Key = key; Name = name; Group = group; Fields = fields;
        }
    }

    public static class Providers
    {
        public static readonly List<ProviderSpec> All = new List<ProviderSpec>();

        static Providers()
        {
            All.Add(new ProviderSpec("mymemory", "MyMemory（免密钥）", "免密钥"));
            All.Add(new ProviderSpec("baidu", "百度翻译", "需要密钥",
                new ProviderField("appid", "APP ID"),
                new ProviderField("key", "密钥", "", true)));
            All.Add(new ProviderSpec("deepl", "DeepL", "需要密钥",
                new ProviderField("key", "Auth Key", "", true),
                new ProviderField("url", "接口地址", "https://api-free.deepl.com/v2/translate")));
            All.Add(new ProviderSpec("google", "Google Cloud 翻译", "需要密钥",
                new ProviderField("key", "API Key", "", true)));
            All.Add(new ProviderSpec("microsoft", "微软 Azure 翻译", "需要密钥",
                new ProviderField("key", "订阅密钥", "", true),
                new ProviderField("region", "区域", "eastasia")));
            All.Add(new ProviderSpec("openai", "OpenAI 兼容（DeepSeek 等）", "大模型",
                new ProviderField("url", "接口地址", "https://api.deepseek.com/chat/completions"),
                new ProviderField("key", "密钥", "", true),
                new ProviderField("model", "模型", "deepseek-chat")));
            All.Add(new ProviderSpec("custom", "自定义 HTTP GET", "其他",
                new ProviderField("url", "地址模板（用 {q} 占位，返回纯文本）", ""),
                new ProviderField("key", "鉴权头（可选，形如 Authorization: Bearer xxx）", "", true)));
        }

        public static ProviderSpec Find(string key)
        {
            foreach (ProviderSpec p in All) if (p.Key == key) return p;
            return All[0];
        }
    }

    /* ==================== 设置持久化 ==================== */

    public class TranslateConfig
    {
        public string Provider = "mymemory";
        public bool AutoTranslate;
        public Dictionary<string, Dictionary<string, string>> Values =
            new Dictionary<string, Dictionary<string, string>>();

        public static string PathOf(string root)
        {
            return Path.Combine(root, "翻译设置.json");
        }

        public static TranslateConfig Load(string root)
        {
            TranslateConfig cfg = new TranslateConfig();
            try
            {
                string path = PathOf(root);
                if (File.Exists(path))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> rootMap =
                        ser.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                    if (rootMap != null)
                    {
                        object v;
                        if (rootMap.TryGetValue("provider", out v) && v != null) cfg.Provider = v.ToString();
                        if (rootMap.TryGetValue("autoTranslate", out v) && v is bool) cfg.AutoTranslate = (bool)v;
                        if (rootMap.TryGetValue("values", out v) && v is Dictionary<string, object>)
                        {
                            foreach (KeyValuePair<string, object> kv in (Dictionary<string, object>)v)
                            {
                                Dictionary<string, object> inner = kv.Value as Dictionary<string, object>;
                                if (inner == null) continue;
                                Dictionary<string, string> fields = new Dictionary<string, string>();
                                foreach (KeyValuePair<string, object> f in inner)
                                    fields[f.Key] = f.Value == null ? "" : f.Value.ToString();
                                cfg.Values[kv.Key] = fields;
                            }
                        }
                    }
                }
                else
                {
                    // 兼容老版纯 txt 配置
                    string legacy = Path.Combine(root, "翻译设置.txt");
                    if (File.Exists(legacy))
                    {
                        string url = "", key = "", model = "";
                        foreach (string line in File.ReadAllLines(legacy, Encoding.UTF8))
                        {
                            string s = line.Trim();
                            if (s.Length == 0 || s.StartsWith("#")) continue;
                            int p = s.IndexOf('=');
                            if (p <= 0) continue;
                            string k = s.Substring(0, p).Trim();
                            string val = s.Substring(p + 1).Trim();
                            if (k == "地址") url = val;
                            else if (k == "密钥") key = val;
                            else if (k == "模型") model = val;
                        }
                        if (url.Length > 0)
                        {
                            cfg.Provider = "openai";
                            Dictionary<string, string> fields = new Dictionary<string, string>();
                            fields["url"] = url;
                            fields["key"] = key;
                            fields["model"] = model.Length > 0 ? model : "deepseek-chat";
                            cfg.Values["openai"] = fields;
                        }
                    }
                }
            }
            catch (Exception) { }
            return cfg;
        }

        public void Save(string root)
        {
            Dictionary<string, object> rootMap = new Dictionary<string, object>();
            rootMap["provider"] = Provider;
            rootMap["autoTranslate"] = AutoTranslate;

            Dictionary<string, object> values = new Dictionary<string, object>();
            foreach (KeyValuePair<string, Dictionary<string, string>> kv in Values)
            {
                Dictionary<string, object> inner = new Dictionary<string, object>();
                foreach (KeyValuePair<string, string> f in kv.Value) inner[f.Key] = f.Value;
                values[kv.Key] = inner;
            }
            rootMap["values"] = values;

            JavaScriptSerializer ser = new JavaScriptSerializer();
            File.WriteAllText(PathOf(root), ser.Serialize(rootMap), new UTF8Encoding(false));
        }

        public Dictionary<string, string> FieldsOf(string provider)
        {
            Dictionary<string, string> fields;
            if (!Values.TryGetValue(provider, out fields))
            {
                fields = new Dictionary<string, string>();
                Values[provider] = fields;
            }
            ProviderSpec spec = Providers.Find(provider);
            foreach (ProviderField f in spec.Fields)
            {
                if (!fields.ContainsKey(f.Key)) fields[f.Key] = f.Default == null ? "" : f.Default;
            }
            return fields;
        }

        public bool IsReady(string provider)
        {
            ProviderSpec spec = Providers.Find(provider);
            Dictionary<string, string> fields = FieldsOf(provider);
            foreach (ProviderField f in spec.Fields)
            {
                string v;
                fields.TryGetValue(f.Key, out v);
                if (string.IsNullOrEmpty(v)) return false;
            }
            return true;
        }
    }

    /* ==================== 具体翻译实现 ==================== */

    public static class TransEngine
    {
        public static string LastError = "";

        public static Dictionary<string, string> Translate(List<string> words, TranslateConfig cfg)
        {
            LastError = "";
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (words == null || words.Count == 0) return result;

            ProviderSpec spec = Providers.Find(cfg.Provider);
            Dictionary<string, string> f = cfg.FieldsOf(cfg.Provider);

            try
            {
                switch (cfg.Provider)
                {
                    case "mymemory": return MyMemory(words, result);
                    case "baidu": return Baidu(words, Field(f, "appid"), Field(f, "key"), result);
                    case "deepl": return DeepL(words, Field(f, "key"), Field(f, "url"), result);
                    case "google": return Google(words, Field(f, "key"), result);
                    case "microsoft": return Microsoft(words, Field(f, "key"), Field(f, "region"), result);
                    case "openai": return OpenAi(words, Field(f, "url"), Field(f, "key"), Field(f, "model"), result);
                    case "custom": return Custom(words, Field(f, "url"), Field(f, "key"), result);
                    default:
                        LastError = "未知的翻译服务商";
                        return result;
                }
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                return result;
            }
        }

        private static string Field(Dictionary<string, string> f, string key)
        {
            string v = "";
            if (f != null && f.TryGetValue(key, out v) && v != null) return v.Trim();
            return "";
        }

        /* ---- MyMemory（免费） ---- */
        private static Dictionary<string, string> MyMemory(List<string> words, Dictionary<string, string> result)
        {
            int i = 0;
            foreach (string w in words)
            {
                i++;
                string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(w) +
                             "&langpair=en|zh-CN";
                string json = HttpGet(url, null);
                Dictionary<string, object> root =
                    new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) continue;

                object rd;
                if (root.TryGetValue("responseData", out rd) && rd is Dictionary<string, object>)
                {
                    object t;
                    if (((Dictionary<string, object>)rd).TryGetValue("translatedText", out t) && t != null)
                    {
                        string v = t.ToString();
                        if (v.Length > 0 && !v.Contains("MYMEMORY WARNING")) result[w] = v;
                    }
                }
                if (i % 8 == 0) System.Threading.Thread.Sleep(400);
            }
            if (result.Count == 0) LastError = "MyMemory 没有返回结果（可能被限流），稍后再试";
            return result;
        }

        /* ---- 百度 ---- */
        private static Dictionary<string, string> Baidu(List<string> words, string appid, string key,
                                                        Dictionary<string, string> result)
        {
            foreach (string w in words)
            {
                string salt = DateTime.Now.Ticks.ToString();
                string sign = Md5(appid + w + salt + key);
                string url = "https://fanyi-api.baidu.com/api/trans/vip/translate?q=" + Uri.EscapeDataString(w) +
                             "&from=auto&to=zh&appid=" + Uri.EscapeDataString(appid) +
                             "&salt=" + salt + "&sign=" + sign;
                string json = HttpGet(url, null);
                Dictionary<string, object> root =
                    new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                if (root == null) continue;

                object errCode;
                if (root.TryGetValue("error_code", out errCode))
                {
                    LastError = "百度返回错误码 " + errCode;
                    return result;
                }

                object tr;
                if (root.TryGetValue("trans_result", out tr) && tr is object[])
                {
                    object[] arr = (object[])tr;
                    if (arr.Length > 0)
                    {
                        Dictionary<string, object> first = arr[0] as Dictionary<string, object>;
                        object dst;
                        if (first != null && first.TryGetValue("dst", out dst) && dst != null)
                            result[w] = dst.ToString();
                    }
                }
            }
            return result;
        }

        /* ---- DeepL ---- */
        private static Dictionary<string, string> DeepL(List<string> words, string key, string url,
                                                        Dictionary<string, string> result)
        {
            if (url.Length == 0) url = "https://api-free.deepl.com/v2/translate";
            StringBuilder body = new StringBuilder();
            foreach (string w in words)
                body.Append("&text=").Append(Uri.EscapeDataString(w));
            body.Append("&target_lang=ZH");

            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Authorization"] = "DeepL-Auth-Key " + key;
            string resp = HttpPost(url, body.ToString().TrimStart('&'),
                                   "application/x-www-form-urlencoded", headers);
            Dictionary<string, object> root =
                new JavaScriptSerializer().DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null) return result;

            object tr;
            if (root.TryGetValue("translations", out tr) && tr is object[])
            {
                object[] arr = (object[])tr;
                for (int i = 0; i < arr.Length && i < words.Count; i++)
                {
                    Dictionary<string, object> item = arr[i] as Dictionary<string, object>;
                    object text;
                    if (item != null && item.TryGetValue("text", out text) && text != null)
                        result[words[i]] = text.ToString();
                }
            }
            return result;
        }

        /* ---- Google ---- */
        private static Dictionary<string, string> Google(List<string> words, string key, Dictionary<string, string> result)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            List<object> qs = new List<object>();
            foreach (string w in words) qs.Add(w);

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["q"] = qs.ToArray();
            payload["target"] = "zh-CN";
            payload["format"] = "text";

            string url = "https://translation.googleapis.com/language/translate/v2?key=" + Uri.EscapeDataString(key);
            string resp = HttpPost(url, ser.Serialize(payload), "application/json", null);
            Dictionary<string, object> root = ser.DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null) return result;

            object data;
            if (root.TryGetValue("data", out data) && data is Dictionary<string, object>)
            {
                object tr;
                if (((Dictionary<string, object>)data).TryGetValue("translations", out tr) && tr is object[])
                {
                    object[] arr = (object[])tr;
                    for (int i = 0; i < arr.Length && i < words.Count; i++)
                    {
                        Dictionary<string, object> item = arr[i] as Dictionary<string, object>;
                        object text;
                        if (item != null && item.TryGetValue("translatedText", out text) && text != null)
                            result[words[i]] = DecodeHtml(text.ToString());
                    }
                }
            }
            return result;
        }

        /* ---- 微软 ---- */
        private static Dictionary<string, string> Microsoft(List<string> words, string key, string region,
                                                            Dictionary<string, string> result)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer();
            List<object> arr = new List<object>();
            foreach (string w in words)
            {
                Dictionary<string, object> item = new Dictionary<string, object>();
                item["Text"] = w;
                arr.Add(item);
            }

            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Ocp-Apim-Subscription-Key"] = key;
            if (region.Length > 0) headers["Ocp-Apim-Subscription-Region"] = region;

            string url = "https://api.cognitive.microsofttranslator.com/translate?api-version=3.0&to=zh-Hans";
            string resp = HttpPost(url, ser.Serialize(arr.ToArray()), "application/json", headers);
            object[] list = ser.DeserializeObject(resp) as object[];
            if (list == null) return result;

            for (int i = 0; i < list.Length && i < words.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                object tr;
                if (!item.TryGetValue("translations", out tr) || !(tr is object[])) continue;
                object[] ts = (object[])tr;
                if (ts.Length == 0) continue;
                Dictionary<string, object> first = ts[0] as Dictionary<string, object>;
                object text;
                if (first != null && first.TryGetValue("text", out text) && text != null)
                    result[words[i]] = text.ToString();
            }
            return result;
        }

        /* ---- OpenAI 兼容 ---- */
        private static Dictionary<string, string> OpenAi(List<string> words, string url, string key, string model,
                                                         Dictionary<string, string> result)
        {
            if (url.Length == 0) { LastError = "没填接口地址"; return result; }
            if (model.Length == 0) model = "deepseek-chat";

            StringBuilder sb = new StringBuilder();
            foreach (string w in words) sb.AppendLine(w);

            string system = "你是绘画提示词翻译器。用户会给多行英文 tag，请逐行翻译成简体中文，" +
                            "保持行数完全一致，每行输出格式为：原文 ||| 译文。不要额外解释，不要编号。";

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["model"] = model;
            payload["temperature"] = 0.2;
            payload["messages"] = new object[]
            {
                new Dictionary<string, object> { { "role", "system" }, { "content", system } },
                new Dictionary<string, object> { { "role", "user" }, { "content", sb.ToString() } }
            };

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 4 * 1024 * 1024;

            Dictionary<string, string> headers = new Dictionary<string, string>();
            if (key.Length > 0) headers["Authorization"] = "Bearer " + key;

            string resp = HttpPost(url, ser.Serialize(payload), "application/json", headers);
            Dictionary<string, object> root = ser.DeserializeObject(resp) as Dictionary<string, object>;
            if (root == null) return result;

            object choicesObj;
            if (!root.TryGetValue("choices", out choicesObj)) { LastError = "返回里没有 choices"; return result; }
            object[] choices = choicesObj as object[];
            if (choices == null || choices.Length == 0) return result;

            Dictionary<string, object> first0 = choices[0] as Dictionary<string, object>;
            Dictionary<string, object> message = first0["message"] as Dictionary<string, object>;
            string content = message["content"] as string;
            if (string.IsNullOrEmpty(content)) return result;

            foreach (string raw in content.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                int p = line.IndexOf("|||", StringComparison.Ordinal);
                if (p <= 0) continue;
                string k = line.Substring(0, p).Trim().Trim('`', '"', ' ');
                string v = line.Substring(p + 3).Trim().Trim('`', '"', ' ');
                if (k.Length > 0 && v.Length > 0) result[k] = v;
            }
            return result;
        }

        /* ---- 自定义 GET ---- */
        private static Dictionary<string, string> Custom(List<string> words, string url, string auth,
                                                        Dictionary<string, string> result)
        {
            if (url.Length == 0) { LastError = "没填地址模板"; return result; }

            Dictionary<string, string> headers = null;
            if (auth.Length > 0)
            {
                headers = new Dictionary<string, string>();
                int p = auth.IndexOf(':');
                if (p > 0) headers[auth.Substring(0, p).Trim()] = auth.Substring(p + 1).Trim();
            }

            foreach (string w in words)
            {
                string u = url.Replace("{q}", Uri.EscapeDataString(w));
                string text = HttpGet(u, headers).Trim();
                if (text.Length > 0 && text.Length < 200) result[w] = text;
            }
            return result;
        }

        /* ---- 工具 ---- */

        private static string HttpGet(string url, Dictionary<string, string> headers)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.UserAgent = "Kisegae/1.0";
            if (headers != null)
                foreach (KeyValuePair<string, string> h in headers) req.Headers[h.Key] = h.Value;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        private static string HttpPost(string url, string body, string contentType, Dictionary<string, string> headers)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = contentType;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            req.UserAgent = "Kisegae/1.0";
            if (headers != null)
                foreach (KeyValuePair<string, string> h in headers) req.Headers[h.Key] = h.Value;

            byte[] data = Encoding.UTF8.GetBytes(body);
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        private static string Md5(string s)
        {
            using (MD5 md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(s));
                StringBuilder sb = new StringBuilder();
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static string DecodeHtml(string s)
        {
            return s.Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&amp;", "&")
                    .Replace("&lt;", "<").Replace("&gt;", ">");
        }
    }

    /* ==================== 翻译设置对话框 ==================== */

    public class TranslateSettingsDialog : Form
    {
        private TranslateConfig cfg;
        private readonly string root;
        private ComboBox providerBox;
        private TableLayoutPanel fieldsPanel;
        private Label testLabel;
        private readonly Dictionary<string, TextBox> boxes = new Dictionary<string, TextBox>();
        private readonly List<ProviderSpec> shown = new List<ProviderSpec>();

        public TranslateSettingsDialog(TranslateConfig config, string appRoot)
        {
            cfg = config;
            root = appRoot;

            Text = "翻译设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(560, 470);
            BackColor = Theme.Surface;
            Font = Theme.F(9.5f);

            Label head = Theme.Heading("翻译服务", 12f);
            head.Location = new Point(22, 18);
            Controls.Add(head);

            Label tip = Theme.Caption("先选服务商，再填下面的参数；测试通过后点保存");
            tip.Location = new Point(22, 46);
            Controls.Add(tip);

            providerBox = new ComboBox();
            providerBox.DropDownStyle = ComboBoxStyle.DropDownList;
            providerBox.Font = Theme.F(9.5f);
            providerBox.Location = new Point(22, 72);
            providerBox.Width = 516;

            string lastGroup = "";
            foreach (ProviderSpec p in Providers.All)
            {
                if (p.Group != lastGroup)
                {
                    providerBox.Items.Add("—— " + p.Group + " ——");
                    shown.Add(null);
                    lastGroup = p.Group;
                }
                providerBox.Items.Add(p.Name);
                shown.Add(p);
                if (p.Key == cfg.Provider) providerBox.SelectedIndex = providerBox.Items.Count - 1;
            }
            if (providerBox.SelectedIndex < 0) providerBox.SelectedIndex = 1;
            providerBox.SelectedIndexChanged += delegate { LoadProvider(); };
            Controls.Add(providerBox);

            fieldsPanel = new TableLayoutPanel();
            fieldsPanel.Location = new Point(22, 112);
            fieldsPanel.Size = new Size(516, 250);
            fieldsPanel.ColumnCount = 1;
            fieldsPanel.BackColor = Theme.Surface;
            Controls.Add(fieldsPanel);

            testLabel = new Label();
            testLabel.AutoSize = false;
            testLabel.Location = new Point(22, 372);
            testLabel.Size = new Size(516, 40);
            testLabel.ForeColor = Theme.Text2;
            testLabel.Font = Theme.F(8.8f);
            Controls.Add(testLabel);

            PillButton test = Theme.Button("测试", "refresh", ButtonKind.Ghost);
            test.Location = new Point(22, 418);
            test.Click += delegate { DoTest(); };
            Controls.Add(test);

            PillButton save = Theme.Button("保存", "check", ButtonKind.Primary);
            save.Location = new Point(392, 418);
            save.Click += delegate { DoSave(); };
            Controls.Add(save);

            PillButton cancel = Theme.Button("取消", null, ButtonKind.Ghost);
            cancel.Location = new Point(476, 418);
            cancel.Click += delegate { Close(); };
            Controls.Add(cancel);

            LoadProvider();
        }

        private ProviderSpec Current
        {
            get
            {
                int i = providerBox.SelectedIndex;
                if (i >= 0 && i < shown.Count) return shown[i];
                return null;
            }
        }

        /** 把当前面板上填的值存回指定服务商（切换服务商时不丢已填内容） */
        private void StashInto(ProviderSpec spec)
        {
            if (spec == null) return;
            Dictionary<string, string> f = cfg.FieldsOf(spec.Key);
            foreach (ProviderField fd in spec.Fields)
            {
                TextBox box;
                if (boxes.TryGetValue(fd.Key, out box)) f[fd.Key] = box.Text.Trim();
            }
        }

        private ProviderSpec loadedSpec;

        private void LoadProvider()
        {
            StashInto(loadedSpec);

            foreach (Control c in fieldsPanel.Controls) c.Dispose();
            fieldsPanel.Controls.Clear();
            fieldsPanel.RowStyles.Clear();
            boxes.Clear();

            ProviderSpec spec = Current;
            if (spec == null) return;

            cfg.Provider = spec.Key;
            Dictionary<string, string> f = cfg.FieldsOf(spec.Key);

            fieldsPanel.RowCount = Math.Max(1, spec.Fields.Length);
            for (int i = 0; i < spec.Fields.Length; i++)
            {
                ProviderField fd = spec.Fields[i];
                fieldsPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));

                Panel cell = new Panel();
                cell.Dock = DockStyle.Fill;
                cell.BackColor = Theme.Surface;

                Label lab = Theme.Caption(fd.Label);
                lab.Dock = DockStyle.Top;
                lab.Height = 20;

                RoundPanel frame = new RoundPanel();
                frame.Dock = DockStyle.Top;
                frame.Height = 34;
                frame.Radius = 8;
                frame.Border = Theme.LineStrong;
                frame.Padding = new Padding(10, 6, 10, 6);

                TextBox box = new TextBox();
                box.BorderStyle = BorderStyle.None;
                box.Dock = DockStyle.Fill;
                box.Font = Theme.F(9.5f);
                string v;
                f.TryGetValue(fd.Key, out v);
                box.Text = v ?? "";
                if (fd.Secret) box.PasswordChar = '•';

                frame.Controls.Add(box);
                cell.Controls.Add(frame);
                cell.Controls.Add(lab);
                fieldsPanel.Controls.Add(cell, 0, i);
                boxes[fd.Key] = box;
            }

            if (spec.Fields.Length == 0)
            {
                Label free = Theme.Caption("这个服务不需要填密钥，直接点「测试」就行。");
                free.Dock = DockStyle.Top;
                fieldsPanel.Controls.Add(free, 0, 0);
            }

            loadedSpec = spec;
            testLabel.Text = "";
        }

        private void DoSave()
        {
            StashInto(loadedSpec);
            if (loadedSpec != null) cfg.Provider = loadedSpec.Key;
            if (!cfg.IsReady(cfg.Provider))
            {
                MessageBox.Show("这个服务还有参数没填完。", "保存失败",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                cfg.Save(root);
            }
            catch (Exception ex)
            {
                MessageBox.Show("保存失败：" + ex.Message, "保存失败",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
            Close();
        }

        private void DoTest()
        {
            StashInto(loadedSpec);
            if (loadedSpec != null) cfg.Provider = loadedSpec.Key;
            if (!cfg.IsReady(cfg.Provider))
            {
                testLabel.ForeColor = Theme.Danger;
                testLabel.Text = "参数还没填完。";
                return;
            }

            testLabel.ForeColor = Theme.Text2;
            testLabel.Text = "测试中…";
            Application.DoEvents();

            try
            {
                List<string> words = new List<string>();
                words.Add("long black hair");
                Dictionary<string, string> r = TransEngine.Translate(words, cfg);
                string v;
                if (r.TryGetValue("long black hair", out v))
                {
                    testLabel.ForeColor = Theme.AccentDark;
                    testLabel.Text = "成功：long black hair → " + v;
                }
                else
                {
                    testLabel.ForeColor = Theme.Danger;
                    testLabel.Text = "失败：" + (TransEngine.LastError.Length > 0 ? TransEngine.LastError : "没返回结果");
                }
            }
            catch (Exception ex)
            {
                testLabel.ForeColor = Theme.Danger;
                testLabel.Text = "失败：" + ex.Message;
            }
        }
    }

}
