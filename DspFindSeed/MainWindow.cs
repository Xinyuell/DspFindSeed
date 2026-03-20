using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json;

namespace DspFindSeed
{
    public partial class MainWindow
    {
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (curThread != null)
            {
                curThread.Abort();
            }
            e.Cancel = false;
        }

        void ResetMinCondition ()
        {
            if (searchNecessaryConditions.Count == 0)
                return;
            minConditions.Reset ();
            foreach (var condition in searchNecessaryConditions)
            {
                if (minConditions.planetCount1 > condition.planetCount1)
                    minConditions.planetCount1 = condition.planetCount1;
                if (minConditions.planetCount2 > condition.planetCount2)
                    minConditions.planetCount2 = condition.planetCount2;
                if (minConditions.planetCount3 > condition.planetCount3)
                    minConditions.planetCount3 = condition.planetCount3;
                if (minConditions.gasSpeed > condition.gasSpeed)
                    minConditions.gasSpeed = condition.gasSpeed;
                if (minConditions.dysonLumino > condition.dysonLumino)
                    minConditions.dysonLumino = condition.dysonLumino;
                if (minConditions.distanceToBirth < condition.distanceToBirth)
                    minConditions.distanceToBirth = condition.distanceToBirth;
                if (!condition.isInDsp)
                    minConditions.isInDsp = false;
                if (!condition.hasWater)
                    minConditions.hasWater = false;
                if (!condition.hasAcid)
                    minConditions.hasAcid = false;
                if (!condition.isInDsp2)
                    minConditions.isInDsp2 = false;
            }
        }

        void SearchCustomId ()
        {
            ResetMinCondition ();
            startTime = DateTime.Now;
            for (int i = 0; i < CustomSeedIdS.Count; i++)
            {
                curId = CustomSeedIdS[i];
                var seedStarCount = CustomSeedStarCounts[i];
                StartSearchSeedByIDAndStarCount (curId, seedStarCount);
            }
            var curTime = (DateTime.Now - startTime).TotalSeconds;
            PostMessage (new
            {
                action = "searchComplete",
                message = "搜索自定义种子结束",
                time = curTime,
                seeds = curSeeds,
                lastSeed = lastSeedId,
                progress = 1.0
            });
        }

        void StartSearchSeed ()
        {
            ResetMinCondition ();
            startTime = DateTime.Now;
            for (int j = 0; j < times; j++)
            {
                for (int i = startId + onceCount * j, max = startId + onceCount * (j + 1); i < max; i++)
                {
                    curId = i;
                    SearchGalaxyDataBySeedID (curId);
                }
                var curTime = (DateTime.Now - startTime).TotalSeconds;
                var isComplete = j == times - 1;
                processValue = (j + 1) * 1.0f / times;
                PostMessage (new
                {
                    action = isComplete ? "searchComplete" : "searchProgress",
                    curId,
                    time = curTime,
                    seeds = curSeeds,
                    lastSeed = lastSeedId,
                    progress = processValue
                });
            }
        }

        private string GetEnumName (enumStarType type)
        {
            switch (type)
            {
                case enumStarType.None:        return "未知星系";
                case enumStarType.AStar:       return "A型恒星";
                case enumStarType.BlackHole:   return "黑洞";
                case enumStarType.BlueStar:    return "蓝巨星";
                case enumStarType.BornStar:    return "初始星系";
                case enumStarType.BStar:       return "B型恒星";
                case enumStarType.NeutronStar: return "中子星";
                case enumStarType.NormalStar:  return "MKGF普通星系";
                case enumStarType.OStar:       return "O型恒星";
                case enumStarType.WhiteDwarf:  return "白矮星";
                case enumStarType.OtherGiantStar: return "红黄或白巨星";
                default: return "未知星系";
            }
        }

        private enumStarType GetStarType (StarData star)
        {
            switch (star.type)
            {
                case EStarType.MainSeqStar:
                    switch (star.spectr)
                    {
                        case ESpectrType.O: return enumStarType.OStar;
                        case ESpectrType.B: return enumStarType.BStar;
                        case ESpectrType.A: return enumStarType.AStar;
                        default: return enumStarType.NormalStar;
                    }
                case EStarType.BlackHole:   return enumStarType.BlackHole;
                case EStarType.NeutronStar: return enumStarType.NeutronStar;
                case EStarType.WhiteDwarf:  return enumStarType.WhiteDwarf;
                case EStarType.GiantStar:
                    if (GetStarTypeString (star) == "蓝巨星")
                        return enumStarType.BlueStar;
                    else
                        return enumStarType.OtherGiantStar;
            }
            return enumStarType.None;
        }

        private SearchCondition GetMagStarData (StarData star, int i, GalaxyData galaxyData, SearchCondition condition, ref int curMagCount)
        {
            var data = GetNormalPlanetData (star, galaxyData, condition, ref curMagCount);
            if (data == null) return null;
            if (star.planetCount < condition.planetCount3) return null;
            if (star.dysonLumino < condition.dysonLumino) return null;
            double distanceToBirth = 0;
            if (i > 0)
                distanceToBirth = (float)(star.uPosition - galaxyData.stars[0].uPosition).magnitude / 2400000.0f;
            if (distanceToBirth > condition.distanceToBirth) return null;
            bool isInDsp = star.dysonRadius * 2 > star.planets[0].sunDistance;
            if (condition.isInDsp && !isInDsp) return null;
            bool isInDsp2 = star.planets.Length >= 2 && star.dysonRadius * 2 > star.planets[1].sunDistance;
            if (condition.isInDsp2 && !isInDsp2) return null;

            data.planetCount3    = star.planetCount;
            data.dysonLumino     = star.dysonLumino;
            data.distanceToBirth = distanceToBirth;
            data.isInDsp         = isInDsp;
            data.isInDsp2        = isInDsp2;
            data.starType        = GetStarType (star);
            return data;
        }

        private SearchCondition GetNormalPlanetData (StarData star, GalaxyData galaxyData, SearchCondition condition, ref int curMagCount)
        {
            bool            hasWater = false;
            bool            hasAcid  = false;
            var             count1   = 0;
            var             count2   = 0;
            var             gas      = 0;
            var             gasSpeed = 0f;
            SearchCondition data     = new SearchCondition ();
            for (int j = 0; j < star.planets.Length; j++)
            {
                var planet = star.planets[j];
                var ResourceCounts = PlanetModelingManager.RefreshPlanetData (planet);
                if (AllPlanetNameDictionary.TryGetValue (GetPlanetTypeString(planet), out int index))
                {
                    data.planetNames[j] = index;
                    if (!data.planetNameCounts.ContainsKey (index))
                        data.planetNameCounts.Add (index, 1);
                    else
                        data.planetNameCounts[index]++;
                }
                if (planet.waterItemId == 1000) hasWater = true;
                if (planet.waterItemId == 1116) hasAcid  = true;
                if (planet.orbitAroundPlanet != null) count1++;
                if (GetPlanetSingularityString (planet).Contains("潮汐锁定永昼永夜")) count2++;
                if (planet.type == EPlanetType.Gas)
                {
                    gas++;
                    if (GetPlanetTypeString(planet) == "气态巨星" && gasSpeed < planet.gasSpeeds[1])
                        gasSpeed = planet.gasSpeeds[1];
                }
                if (planet.type != EPlanetType.Gas && ResourceCounts != null)
                {
                    for (int k = 0; k < data.resourceCount.Length; k++)
                        data.resourceCount[k] += ResourceCounts[k + 1];
                    curMagCount += ResourceCounts[14];
                }
            }
            if (gas >= 2) count1   -= gas - 1;
            if (count1 < 0) count1 =  0;
            if (count1 < condition.planetCount1) return null;
            if (count2 < condition.planetCount2) return null;
            if (!hasWater && condition.hasWater) return null;
            if (!hasAcid && condition.hasAcid) return null;
            if (gasSpeed < condition.gasSpeed) return null;

            data.planetCount1 = count1;
            data.planetCount2 = count2;
            data.hasWater     = hasWater;
            data.hasAcid      = hasAcid;
            data.gasSpeed     = gasSpeed;
            data.starName     = star.displayName;
            return data;
        }

        public SearchCondition GetNormalStarData (StarData star, int i, GalaxyData galaxyData, SearchCondition condition,
            ref int curBluePlanetCount, ref int curOPlanetCount)
        {
            bool isBluePlanet = GetStarTypeString (star) == "蓝巨星";
            if (isBluePlanet) curBluePlanetCount++;
            bool isOPlanetCount = GetStarTypeString (star) == "O型恒星";
            if (isOPlanetCount) curOPlanetCount++;
            if (star.planetCount < condition.planetCount3) return null;
            if (star.dysonLumino < condition.dysonLumino) return null;
            double toBirth = 0;
            if (i > 0)
                toBirth = (float)(star.uPosition - galaxyData.stars[0].uPosition).magnitude / 2400000.0f;
            if (toBirth > condition.distanceToBirth) return null;
            bool isInDsp = star.dysonRadius * 2 > star.planets[0].sunDistance;
            if (condition.isInDsp && !isInDsp) return null;
            bool isInDsp2 = star.planets.Length >= 2 && star.dysonRadius * 2 > star.planets[1].sunDistance;
            if (condition.isInDsp2 && !isInDsp2) return null;
            int magCount = 0;
            var data = GetNormalPlanetData (star, galaxyData, condition, ref magCount);
            if (data == null) return null;
            data.planetCount3    = star.planetCount;
            data.dysonLumino     = star.dysonLumino;
            data.distanceToBirth = toBirth;
            data.isInDsp         = isInDsp;
            data.isInDsp2        = isInDsp2;
            if (toBirth < 0.5f)
                data.starType = enumStarType.BornStar;
            else
                data.starType = GetStarType (star);
            return data;
        }

        public bool CompareStarDataWithSearchCondition (SearchCondition shortStarData, GalaxyData galaxyData, SearchCondition condition)
        {
            if (condition.starType != enumStarType.None && shortStarData.starType != condition.starType) return false;
            if (shortStarData.planetCount3 < condition.planetCount3) return false;
            if (shortStarData.dysonLumino < condition.dysonLumino) return false;
            if (shortStarData.distanceToBirth > condition.distanceToBirth) return false;
            if (!shortStarData.isInDsp && condition.isInDsp) return false;
            if (shortStarData.planetCount1 < condition.planetCount1) return false;
            if (shortStarData.planetCount2 < condition.planetCount2) return false;
            if (shortStarData.gasSpeed < condition.gasSpeed) return false;
            if (!shortStarData.hasWater && condition.hasWater) return false;
            if (!shortStarData.hasAcid && condition.hasAcid) return false;
            foreach (var pair in condition.planetNameCounts)
            {
                if (!shortStarData.planetNameCounts.ContainsKey (pair.Key)) return false;
                if (shortStarData.planetNameCounts[pair.Key] < pair.Value) return false;
            }
            for (int k = 0; k < shortStarData.resourceCount.Length; k++)
            {
                if (shortStarData.resourceCount[k] < condition.resourceCount[k]) return false;
            }
            return true;
        }

        public void StartSearchSeedByIDAndStarCount (int id, int seedStarCount)
        {
            GameDesc gd = new GameDesc ();
            gd.SetForNewGame(UniverseGen.algoVersion, id, seedStarCount, 1, 1);
            GalaxyData galaxyData = UniverseGen.CreateGalaxy (gd);
            if (galaxyData == null) return;
            SearchGalaxyDataBySeedIDAndStarCount (galaxyData, seedStarCount);
        }

        public void SearchGalaxyDataBySeedID (int id)
        {
            for (int i = curMinSearchStarCount; i <= curMaxSearchStarCount; i++)
            {
                GameDesc gd = new GameDesc ();
                gd.SetForNewGame(UniverseGen.algoVersion, id, i, 1, 1);
                GalaxyData galaxyData = UniverseGen.CreateGalaxy (gd);
                if (galaxyData == null) return;
                SearchGalaxyDataBySeedIDAndStarCount (galaxyData, i);
            }
        }

        public void SearchGalaxyDataBySeedIDAndStarCount (GalaxyData galaxyData, int starCount)
        {
            Dictionary<int, List<SearchCondition>> necessaryShortStarDatas = new Dictionary<int, List<SearchCondition>> ();
            Dictionary<int, List<SearchCondition>> logShortStarDatas       = new Dictionary<int, List<SearchCondition>> ();
            int curMagCount        = 0;
            int curBluePlanetCount = 0;
            int curOPlanetCount    = 0;
            for (int i = 0, max = galaxyData.stars.Length; i < max; i++)
            {
                var             star      = galaxyData.stars[i];
                SearchCondition shortData = null;
                if (star.type != EStarType.BlackHole && star.type != EStarType.NeutronStar)
                {
                    shortData = GetNormalStarData (star, i, galaxyData, minConditions, ref curBluePlanetCount, ref curOPlanetCount);
                    if (shortData == null) continue;
                }
                else
                {
                    shortData = GetMagStarData (star, i, galaxyData, minConditions, ref curMagCount);
                    if (shortData == null) continue;
                }

                for (int j = 0, maxConditions = searchNecessaryConditions.Count; j < maxConditions; j++)
                {
                    var condition = searchNecessaryConditions[j];
                    if (!CompareStarDataWithSearchCondition (shortData, galaxyData, condition)) continue;
                    if (!necessaryShortStarDatas.ContainsKey (j))
                        necessaryShortStarDatas.Add (j, new List<SearchCondition> ());
                    necessaryShortStarDatas[j].Add (shortData);
                }
                for (int j = 0, maxConditions = searchLogConditions.Count; j < maxConditions; j++)
                {
                    var condition = searchLogConditions[j];
                    if (!CompareStarDataWithSearchCondition (shortData, galaxyData, condition)) continue;
                    if (!logShortStarDatas.ContainsKey (j))
                        logShortStarDatas.Add (j, new List<SearchCondition> ());
                    logShortStarDatas[j].Add (shortData);
                }
            }
            if (curMagCount < magCount) return;
            if (curBluePlanetCount < bluePlanetCount) return;
            if (curOPlanetCount < oPlanetCount) return;
            bool isFail = false;
            for (int j = 0, maxConditions = searchNecessaryConditions.Count; j < maxConditions; j++)
            {
                if (!necessaryShortStarDatas.ContainsKey (j)) { isFail = true; break; }
                var condition = searchNecessaryConditions[j];
                if (condition.starCount > necessaryShortStarDatas[j].Count) { isFail = true; break; }
            }
            if (isFail) return;
            curSeeds++;
            lastSeedId = galaxyData.seed;
            LogFile (curMagCount, curBluePlanetCount, curOPlanetCount, necessaryShortStarDatas, logShortStarDatas, starCount);
        }

        readonly string ConstSingleTitle = "星系名字,星区数量,亮度,行星,距离,星系类型,是否环内行星,星球类型,最大重氢速率,卫星总数,潮汐锁定,是否有水,是否有硫酸,铁矿脉,铜矿脉,硅矿脉,钛矿脉,石矿脉,煤矿脉,原油涌泉,可燃冰矿,金伯利矿,分形硅矿,有机晶体矿,光栅石矿,刺笋矿脉,单极磁矿\n";
        private  string CommonTitle      = "种子ID,星区数量,磁石总数,蓝巨星总数,0型恒星总数,星系数据1,星系数据2,星系数据3,星系数据4,星系数据5,星系数据6,星系数据7,星系数据8,星系数据9,星系数据10,星系数据11\n";

        private string FetchLogStr (Dictionary<int, List<SearchCondition>> ShortStarDatas, bool isNecessary = true)
        {
            var str = "";
            foreach (var item in ShortStarDatas)
            {
                for (int i = 0; i < item.Value.Count; i++)
                {
                    var data           = item.Value[i];
                    var planetNameInfo = ";";
                    foreach (var pair in data.planetNameCounts)
                    {
                        planetNameInfo += LogAllPlanetNameDictionary[pair.Key] + pair.Value + ";";
                    }
                    str += GetEnumName (data.starType) + data.starName + ";卫星" + data.planetCount1 + ";潮汐" + data.planetCount2 + planetNameInfo + ";最大重氢" + data.gasSpeed.ToString ("F3") + ";光度"
                         + data.dysonLumino.ToString ("F4") + ";初始距离"
                         + data.distanceToBirth.ToString ("F1") + ";戴森球" + (data.isInDsp ? "包括" : "不包括") + "1号行星;" + (data.isInDsp2 ? "包括" : "不包括") + "第二行星;"
                         + "磁石：" + data.resourceCount[13] +  (data.hasWater ? ";有" : ";没有") + "水;" + (data.hasAcid ? "有" : "没有") + "硫酸";
                    if (data.IsLogResource)
                    {
                        for (int k = 0; k < data.resourceCount.Length; k++)
                        {
                            var count = data.resourceCount[k];
                            var name  = LDB.veins.dataArray[k];
                            str += ";" + name + ":" + count + ";";
                        }
                    }
                    str += "(" + item.Key + "号" + (isNecessary ? "必须" : "仅记录") + "条件的第" + i + "个星系数据),";
                }
            }
            return str;
        }

        private void LogFile (int curMagCount, int curBluePlanetCount, int curOPlanetCount, Dictionary<int, List<SearchCondition>> necessaryShortStar,
            Dictionary<int, List<SearchCondition>> logShortStar, int starCount)
        {
            var str = "";
            if (!logInit)
            {
                str     += CommonTitle;
                logInit =  true;
            }
            str += lastSeedId + "," + starCount + "," + curMagCount + "," + curBluePlanetCount + "," + curOPlanetCount + ",";
            str += FetchLogStr (necessaryShortStar);
            str += FetchLogStr (logShortStar, false);
            str += "\n";
            File.AppendAllText (Environment.CurrentDirectory + "\\" + fileName + ".csv", str, Encoding.UTF8);
        }

        string GetStarTypeString(StarData star)
        {
            string typeString = "";
            if (star.type == EStarType.GiantStar)
                typeString = star.spectr > ESpectrType.K ? (star.spectr > ESpectrType.F ? (star.spectr != ESpectrType.A ? typeString + "蓝巨星" : typeString + "白巨星") : typeString + "黄巨星") : typeString + "红巨星";
            else if (star.type == EStarType.WhiteDwarf)
                typeString += "白矮星";
            else if (star.type == EStarType.NeutronStar)
                typeString += "中子星";
            else if (star.type == EStarType.BlackHole)
                typeString += "黑洞";
            else if (star.type == EStarType.MainSeqStar)
                typeString = typeString + star.spectr + "型恒星";
            return typeString;
        }

        string GetPlanetTypeString (PlanetData planetData)
        {
            string     typeString = "未知";
            ThemeProto themeProto = LDB.themes.Select(planetData.theme);
            if (themeProto != null)
                typeString = themeProto.DisplayName;
            return typeString;
        }

        string GetPlanetSingularityString (PlanetData planetData)
        {
            string singularityString = "";
            if (planetData.orbitAround > 0)
                singularityString += "卫星";
            if ((planetData.singularity & EPlanetSingularity.TidalLocked) != EPlanetSingularity.None)
                singularityString += "潮汐锁定永昼永夜";
            if ((planetData.singularity & EPlanetSingularity.TidalLocked2) != EPlanetSingularity.None)
                singularityString += "潮汐锁定1:2";
            if ((planetData.singularity & EPlanetSingularity.TidalLocked4) != EPlanetSingularity.None)
                singularityString += "潮汐锁定1:4";
            if ((planetData.singularity & EPlanetSingularity.LaySide) != EPlanetSingularity.None)
                singularityString += "横躺自转";
            if ((planetData.singularity & EPlanetSingularity.ClockwiseRotate) != EPlanetSingularity.None)
                singularityString += "反向自转";
            if ((planetData.singularity & EPlanetSingularity.MultipleSatellites) != EPlanetSingularity.None)
                singularityString += "多卫星";
            return singularityString;
        }

        void SingleSearch ()
        {
            startTime = DateTime.Now;
            var singleTitle = ConstSingleTitle;
            for (int k = curMinSearchStarCount; k <= curMaxSearchStarCount; k++)
            {
                GameDesc gd = new GameDesc ();
                gd.SetForNewGame(UniverseGen.algoVersion, startId, k, 1, 1);
                GalaxyData galaxyData = UniverseGen.CreateGalaxy (gd);
                if (galaxyData == null) return;
                for (int i = 0, max = galaxyData.stars.Length; i < max; i++)
                {
                    var  star    = galaxyData.stars[i];
                    var  distanc = (float)(star.uPosition - galaxyData.stars[0].uPosition).magnitude / 2400000.0f;
                    bool isInDsp = star.dysonRadius * 2 > star.planets[0].sunDistance;

                    singleTitle += star.name + "," + k + "," + star.dysonLumino.ToString ("F4") + "," + star.planetCount + "," +
                                   distanc.ToString ("F3") + "," + GetStarTypeString(star) + "," + (isInDsp ? "是" : "否") + ",";
                    int   cxsdcount      = 0;
                    int[] resource       = new int[LDB.veins.Length];
                    bool  hasWater       = false;
                    bool  hasAcid        = false;
                    var   planetCount1   = 0;
                    float gasSpeed       = 0;
                    var   planetNameInfo = "";
                    foreach (var planet in star.planets)
                    {
                        var counts = PlanetModelingManager.RefreshPlanetData (planet);
                        if (counts != null)
                        {
                            for (int j = 0; j < LDB.veins.Length; j++)
                                resource[j] += counts[j+1];
                        }
                        planetNameInfo += GetPlanetTypeString(planet);
                        if (!string.IsNullOrEmpty (GetPlanetSingularityString (planet)))
                            planetNameInfo += "-" + GetPlanetSingularityString (planet);
                        planetNameInfo += ";";
                        if (planet.waterItemId == 1000) hasWater = true;
                        if (planet.waterItemId == 1116) hasAcid  = true;
                        if (GetPlanetTypeString(planet) == "气态巨星")
                        {
                            if (gasSpeed < planet.gasSpeeds[1])
                                gasSpeed = planet.gasSpeeds[1];
                        }
                        if (planet.orbitAroundPlanet != null) planetCount1++;
                        if (GetPlanetSingularityString (planet).Contains ("潮汐锁定")) cxsdcount++;
                    }
                    singleTitle += planetNameInfo + "," + gasSpeed + "," + planetCount1 + "," + cxsdcount +
                                   "," + (hasWater ? "是," : "否,") + (hasAcid ? "是," : "否,");
                    for (int j = 0; j < LDB.veins.Length; j++)
                        singleTitle += resource[j] + ",";
                    singleTitle += "\n";
                }
            }
            File.WriteAllText (Environment.CurrentDirectory + "\\" + fileName + ".csv", singleTitle, Encoding.UTF8);
            var curTime = (DateTime.Now - startTime).TotalSeconds;
            PostMessage (new
            {
                action = "searchComplete",
                message = "成功写入单个种子 " + startId + " 的所有信息",
                time = curTime,
                progress = 1.0
            });
        }
    }
}
