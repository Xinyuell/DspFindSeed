using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Microsoft.Web.WebView2.Core;

namespace DspFindSeed
{
    public enum enumStarType
    {
        None,
        BornStar,
        BlueStar,
        OtherGiantStar,
        OStar,
        NeutronStar,
        BlackHole,
        WhiteDwarf,
        BStar,
        AStar,
        NormalStar,
    }

    public class SearchCondition
    {
        public string       starName;
        public enumStarType starType = enumStarType.None;
        public int planetCount1 = 0;
        public int planetCount2 = 0;
        public int planetCount3 = 0;
        public double dysonLumino = 0;
        public double distanceToBirth = 0;
        public bool isInDsp = false;
        public bool isInDsp2 = false;
        public int[] resourceCount = new int[14];
        public bool hasWater = false;
        public bool hasAcid = false;
        public int starCount;
        public bool IsLogResource;
        public double gasSpeed;
        public int[] planetNames = { 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        public Dictionary<int, int> planetNameCounts = new Dictionary<int, int> ();

        public void Reset ()
        {
            planetCount1    = 99;
            planetCount2    = 99;
            planetCount3    = 99;
            dysonLumino     = 99;
            gasSpeed        = 99;
            distanceToBirth = 0;
            isInDsp         = true;
            isInDsp2        = true;
            hasWater        = true;
            hasAcid         = true;
        }
    }

    public class SearchConfig
    {
        public int magCount = 0;
        public int bluePlanetCount = 0;
        public int oPlanetCount = 0;
        public int curMinSearchStarSelectIndex = 32;
        public int curMaxSearchSelectIndex     = 32;
        public int onceCount = 1000;
        public int times     = 100;
    }

    public class JsonCondition
    {
        public List<SearchCondition> searchNecessaryConditions = new List<SearchCondition> ();
        public List<SearchCondition> searchLogConditions       = new List<SearchCondition> ();
    }

    public partial class MainWindow
    {
    #region Field
        public JsonCondition         jsonCondition             = new JsonCondition ();
        public List<SearchCondition> searchNecessaryConditions = new List<SearchCondition> ();
        public List<SearchCondition> searchLogConditions       = new List<SearchCondition> ();
        public SearchCondition       minConditions             = new SearchCondition ();
        public SearchConfig          searchConfig              = new SearchConfig ();
        public List<int> CustomSeedIdS;
        public List<int> CustomSeedStarCounts;
        public int magCount = 0;
        public int bluePlanetCount = 0;
        public int oPlanetCount = 0;
        public int       curSelectIndex        = 0;
        public bool      curSelectLog          = false;
        int              startId               = 0;
        private int      curId                 = 0;
        private bool     logInit               = false;
        private int      curMinSearchStarCount = 64;
        private int      curMaxSearchStarCount = 64;
        private DateTime startTime;
        int              onceCount = 1000;
        int              times     = 100;
        public  int      curSeeds;
        public  int      lastSeedId;
        public  Thread   curThread;
        public  string   fileName          = "seed";
        public  string   saveConditionPath = "";
        private string   searchlogContent  = "";
        private float    processValue      = 0;

        private Dictionary<string, int> AllPlanetNameDictionary = new Dictionary<string, int> ()
        {
            { "无要求", 0 },
            { "草原", 1 },
            { "黑石盐滩", 2 },
            { "灰烬冻土", 3 },
            { "冰原冻土", 4 },
            { "火山灰", 5 },
            { "戈壁", 6 },
            { "猩红冰湖", 7 },
            { "气态巨星", 8 },
            { "冰巨星", 9 },
            { "熔岩", 10 },
            { "樱花海", 11 },
            { "飓风石林", 12 },
            { "干旱荒漠", 13 },
            { "贫瘠荒漠", 14 },
            { "水世界", 15 },
            { "海洋丛林", 16 },
            { "红石", 17 },
            { "热带草原", 18 },
            { "橙晶荒漠", 19 },
            { "极寒冻土", 20 },
            { "潘多拉沼泽", 21 },
        };
        private Dictionary<int, string> LogAllPlanetNameDictionary = new Dictionary<int, string> ()
        {
            { 0, "无要求" },
            { 1, "草原" },
            { 2, "黑石盐滩" },
            { 3, "灰烬冻土" },
            { 4, "冰原冻土" },
            { 5, "火山灰" },
            { 6, "戈壁" },
            { 7, "猩红冰湖" },
            { 8, "气态巨星" },
            { 9, "冰巨星" },
            { 10, "熔岩" },
            { 11, "樱花海" },
            { 12, "飓风石林" },
            { 13, "干旱荒漠" },
            { 14, "贫瘠荒漠" },
            { 15, "水世界" },
            { 16, "海洋丛林" },
            { 17, "红石" },
            { 18, "热带草原" },
            { 19, "橙晶荒漠" },
            { 20, "极寒冻土" },
            { 21, "潘多拉沼泽" },
        };
    #endregion

        public void LoadDsp ()
        {
            ThemeProto[] themeArr = LDB.themes.dataArray;
            ThemeProto.themeIds = new int[themeArr.Length];
            for (int index = 0; index < themeArr.Length; ++index)
                ThemeProto.themeIds[index] = themeArr[index].ID;
        }

        public MainWindow ()
        {
            InitializeComponent ();
            RandomTable.Init ();
            saveConditionPath = System.Environment.CurrentDirectory;
            LoadDsp ();
            PlanetModelingManager.Start ();

            InitWebView ();

            if (!File.Exists (saveConditionPath + "\\config.json"))
                return;
            string text = File.ReadAllText (saveConditionPath + "\\config.json");
            if (string.IsNullOrEmpty (text))
                return;
            searchConfig = JsonConvert.DeserializeObject<SearchConfig> (text);
        }

        private async void InitWebView ()
        {
            await webView.EnsureCoreWebView2Async (null);

            // 注册 C# 对象供 JS 调用
            webView.CoreWebView2.WebMessageReceived += OnWebMessageReceived;

            // 加载本地 HTML 文件
            string htmlPath = Path.Combine (AppDomain.CurrentDomain.BaseDirectory, "web", "index.html");
            if (File.Exists (htmlPath))
            {
                webView.CoreWebView2.Navigate (new Uri (htmlPath).AbsoluteUri);
            }
            else
            {
                // 开发时如果文件不存在，显示提示
                webView.CoreWebView2.NavigateToString ("<h1 style='color:white;background:#1a1a2e;padding:40px;font-family:sans-serif'>index.html not found at: " + htmlPath + "</h1>");
            }
        }

        /// <summary>
        /// 接收来自 JS 前端的消息，统一分发处理
        /// </summary>
        private void OnWebMessageReceived (object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string jsonMessage = e.WebMessageAsJson;
            var msg = JsonConvert.DeserializeObject<Dictionary<string, object>> (jsonMessage);
            if (msg == null || !msg.ContainsKey ("action"))
                return;

            string action = msg["action"].ToString ();
            switch (action)
            {
                case "init":
                    SendInitData ();
                    break;
                case "startSearch":
                    HandleStartSearch (msg);
                    break;
                case "stopSearch":
                    HandleStopSearch ();
                    break;
                case "addNecessary":
                    HandleAddCondition (msg, true);
                    break;
                case "addLog":
                    HandleAddCondition (msg, false);
                    break;
                case "deleteCondition":
                    HandleDeleteCondition (msg);
                    break;
                case "selectCondition":
                    HandleSelectCondition (msg);
                    break;
                case "importCondition":
                    HandleImportCondition ();
                    break;
                case "exportCondition":
                    HandleExportCondition (msg);
                    break;
                case "importSeedFile":
                    HandleImportSeedFile ();
                    break;
                case "saveConfig":
                    HandleSaveConfig (msg);
                    break;
            }
        }

        /// <summary>
        /// 向 JS 前端发送消息
        /// </summary>
        private void PostMessage (object data)
        {
            string json = JsonConvert.SerializeObject (data);
            this.Dispatcher.BeginInvoke ((System.Threading.ThreadStart)(() =>
            {
                webView.CoreWebView2.PostWebMessageAsJson (json);
            }));
        }

        /// <summary>
        /// 发送初始化数据给前端（配置、恒星数范围等）
        /// </summary>
        private void SendInitData ()
        {
            var starCounts = new List<int> ();
            for (int i = 32; i <= 64; i++)
                starCounts.Add (i);

            PostMessage (new
            {
                action = "initData",
                config = searchConfig,
                starCounts = starCounts,
                necessaryCount = searchNecessaryConditions.Count,
                logCount = searchLogConditions.Count,
            });
        }

        private SearchCondition ParseConditionFromMsg (Dictionary<string, object> msg)
        {
            var conditionJson = msg.ContainsKey ("condition") ? msg["condition"].ToString () : "{}";
            return JsonConvert.DeserializeObject<SearchCondition> (conditionJson);
        }

        private void HandleStartSearch (Dictionary<string, object> msg)
        {
            var dataJson = msg.ContainsKey ("data") ? msg["data"].ToString () : "{}";
            var data = JsonConvert.DeserializeObject<Dictionary<string, object>> (dataJson);

            int searchType = data.ContainsKey ("searchType") ? Convert.ToInt32 (data["searchType"]) : 0;
            startId = data.ContainsKey ("seedId") ? Convert.ToInt32 (data["seedId"]) : 0;
            onceCount = data.ContainsKey ("onceCount") ? Convert.ToInt32 (data["onceCount"]) : 1000;
            times = data.ContainsKey ("times") ? Convert.ToInt32 (data["times"]) : 100;
            fileName = data.ContainsKey ("fileName") ? data["fileName"].ToString () : "seed";
            magCount = data.ContainsKey ("magCount") ? Convert.ToInt32 (data["magCount"]) : 0;
            bluePlanetCount = data.ContainsKey ("bluePlanetCount") ? Convert.ToInt32 (data["bluePlanetCount"]) : 0;
            oPlanetCount = data.ContainsKey ("oPlanetCount") ? Convert.ToInt32 (data["oPlanetCount"]) : 0;

            int minStar = data.ContainsKey ("minStarCount") ? Convert.ToInt32 (data["minStarCount"]) : -1;
            int maxStar = data.ContainsKey ("maxStarCount") ? Convert.ToInt32 (data["maxStarCount"]) : -1;

            if (minStar <= 0 && maxStar <= 0)
            {
                PostMessage (new { action = "error", message = "星区数量至少选一个值" });
                return;
            }

            curMinSearchStarCount = 0;
            curMaxSearchStarCount = 0;
            if (minStar <= 0) { curMinSearchStarCount = maxStar; curMaxSearchStarCount = maxStar; }
            else if (maxStar <= 0) { curMinSearchStarCount = minStar; curMaxSearchStarCount = minStar; }
            else if (minStar == maxStar) { curMinSearchStarCount = minStar; curMaxSearchStarCount = minStar; }
            else if (maxStar > minStar) { curMinSearchStarCount = minStar; curMaxSearchStarCount = maxStar; }
            else { curMinSearchStarCount = maxStar; curMaxSearchStarCount = minStar; }

            switch (searchType)
            {
                case 0:
                    logInit = false;
                    curSeeds = 0;
                    lastSeedId = 0;
                    if (curThread != null) curThread.Abort ();
                    curThread = new Thread (StartSearchSeed);
                    curThread.Start ();
                    break;
                case 1:
                    logInit = false;
                    fileName = fileName + "_single";
                    if (curThread != null) curThread.Abort ();
                    curThread = new Thread (SingleSearch);
                    curThread.Start ();
                    break;
                case 2:
                    logInit = false;
                    curSeeds = 0;
                    lastSeedId = 0;
                    if (curThread != null) curThread.Abort ();
                    curThread = new Thread (SearchCustomId);
                    curThread.Start ();
                    break;
            }
        }

        private void HandleStopSearch ()
        {
            if (curThread == null || curThread.ThreadState == System.Threading.ThreadState.Aborted || curThread.ThreadState == System.Threading.ThreadState.Stopped)
                return;
            curThread.Abort ();
            curThread = null;
            PostMessage (new { action = "searchStopped", curId, curSeeds, lastSeedId });
        }

        private void HandleAddCondition (Dictionary<string, object> msg, bool isNecessary)
        {
            var condition = ParseConditionFromMsg (msg);
            // 重建 planetNameCounts
            condition.planetNameCounts = new Dictionary<int, int> ();
            for (int i = 0; i < condition.planetNames.Length; i++)
            {
                int v = condition.planetNames[i];
                if (v > 0)
                {
                    if (!condition.planetNameCounts.ContainsKey (v))
                        condition.planetNameCounts.Add (v, 1);
                    else
                        condition.planetNameCounts[v]++;
                }
            }

            if (isNecessary)
                searchNecessaryConditions.Add (condition);
            else
                searchLogConditions.Add (condition);

            PostMessage (new
            {
                action = "conditionUpdated",
                necessaryCount = searchNecessaryConditions.Count,
                logCount = searchLogConditions.Count,
            });
        }

        private void HandleDeleteCondition (Dictionary<string, object> msg)
        {
            int index = msg.ContainsKey ("index") ? Convert.ToInt32 (msg["index"]) : -1;
            bool isLog = msg.ContainsKey ("isLog") && Convert.ToBoolean (msg["isLog"]);
            if (index < 0) return;

            if (isLog && index < searchLogConditions.Count)
                searchLogConditions.RemoveAt (index);
            else if (!isLog && index < searchNecessaryConditions.Count)
                searchNecessaryConditions.RemoveAt (index);

            PostMessage (new
            {
                action = "conditionUpdated",
                necessaryCount = searchNecessaryConditions.Count,
                logCount = searchLogConditions.Count,
            });
        }

        private void HandleSelectCondition (Dictionary<string, object> msg)
        {
            int index = msg.ContainsKey ("index") ? Convert.ToInt32 (msg["index"]) : -1;
            bool isLog = msg.ContainsKey ("isLog") && Convert.ToBoolean (msg["isLog"]);
            if (index < 0) return;

            SearchCondition condition = null;
            if (isLog && index < searchLogConditions.Count)
                condition = searchLogConditions[index];
            else if (!isLog && index < searchNecessaryConditions.Count)
                condition = searchNecessaryConditions[index];

            if (condition == null) return;
            curSelectIndex = index;
            curSelectLog = isLog;

            PostMessage (new { action = "conditionData", condition });
        }

        private void HandleImportCondition ()
        {
            var dialog = new System.Windows.Forms.OpenFileDialog ();
            dialog.Multiselect = false;
            dialog.Title = "请选择条件文件";
            dialog.Filter = "json|*.json";
            dialog.InitialDirectory = saveConditionPath;
            if (dialog.ShowDialog () == System.Windows.Forms.DialogResult.OK)
            {
                string text = File.ReadAllText (dialog.FileName);
                jsonCondition = JsonConvert.DeserializeObject<JsonCondition> (text);
                searchNecessaryConditions = jsonCondition.searchNecessaryConditions;
                searchLogConditions = jsonCondition.searchLogConditions;
                curSelectIndex = 0;
                curSelectLog = false;

                PostMessage (new
                {
                    action = "conditionUpdated",
                    necessaryCount = searchNecessaryConditions.Count,
                    logCount = searchLogConditions.Count,
                });
            }
        }

        private void HandleExportCondition (Dictionary<string, object> msg)
        {
            string fn = msg.ContainsKey ("fileName") ? msg["fileName"].ToString () : "seed";
            var dialog = new System.Windows.Forms.FolderBrowserDialog ();
            dialog.Description = "请选择文件路径";
            dialog.SelectedPath = saveConditionPath;
            if (dialog.ShowDialog () == System.Windows.Forms.DialogResult.OK)
            {
                saveConditionPath = dialog.SelectedPath;
                jsonCondition.searchNecessaryConditions = searchNecessaryConditions;
                jsonCondition.searchLogConditions = searchLogConditions;
                string text = JsonConvert.SerializeObject (jsonCondition);
                File.WriteAllText (saveConditionPath + "\\conditon_" + fn + ".json", text, Encoding.UTF8);
                PostMessage (new { action = "info", message = "导出成功" });
            }
        }

        private void HandleImportSeedFile ()
        {
            var dialog = new System.Windows.Forms.OpenFileDialog ();
            dialog.Multiselect = false;
            dialog.Title = "请选择种子ID文件";
            dialog.Filter = "csv|*.csv";
            dialog.InitialDirectory = saveConditionPath;
            if (dialog.ShowDialog () == System.Windows.Forms.DialogResult.OK)
            {
                if (!CsvUtil.OpenCSV (dialog.FileName, out CustomSeedIdS, out CustomSeedStarCounts))
                {
                    PostMessage (new { action = "error", message = "该文件没有找到正确的种子ID" });
                }
                else
                {
                    PostMessage (new { action = "info", message = "导入成功，共 " + CustomSeedIdS.Count + " 个种子ID" });
                }
            }
        }

        private void HandleSaveConfig (Dictionary<string, object> msg)
        {
            var dataJson = msg.ContainsKey ("data") ? msg["data"].ToString () : "{}";
            var data = JsonConvert.DeserializeObject<SearchConfig> (dataJson);
            if (data != null)
                searchConfig = data;
            string text = JsonConvert.SerializeObject (searchConfig);
            File.WriteAllText (saveConditionPath + "\\config.json", text, Encoding.UTF8);
            PostMessage (new { action = "info", message = "配置保存成功" });
        }
    }
}
