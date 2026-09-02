using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Settings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MES.Comm
{
    public class Utils
    {

        /// 增加工位时同步新增 json 

        public static void AddStationConfig(string basePath, string productType, int number, string name)
        {
            if (string.IsNullOrEmpty(productType)) return;

            string productPath = Path.Combine(basePath, "configs", productType);
            string apiPath = Path.Combine(productPath, "api.json");
            string sysPath = Path.Combine(productPath, "sys.json");

            string apijsonStr = File.ReadAllText(apiPath, System.Text.Encoding.UTF8);
            string sysjsonStr = File.ReadAllText(sysPath, System.Text.Encoding.UTF8);

            JObject apijo = JObject.Parse(apijsonStr);
            JObject sysjo = JObject.Parse(sysjsonStr);

            List<ApiSetting> apiList = apijo["ListGroup"]?.ToObject<List<ApiSetting>>();
            List<MesSetting> sysList = sysjo["ListGroup"]?.ToObject<List<MesSetting>>();

            if (apiList != null && apiList.Count > 0)
            {
                var apiSetting = apiList[0].Clone();
                apiSetting.StationNumber = number;
                apiList.Add(apiSetting);
            }

            if (sysList != null && sysList.Count > 0)
            {
                var mesSetting = sysList[0].Clone();
                mesSetting.StationNumber = number;
                mesSetting.StationID = name;
                mesSetting.MachineID = name;
                sysList.Add(mesSetting);
            }

            SaveJson(apiPath, new { ListGroup = apiList });
            SaveJson(sysPath, new { ListGroup = sysList });
        }


        /// 修改工位时同步修改 json 

        public static void EditStationConfig(string basePath, string productType, int oldNumber, string oldName, int newNumber, string newName)
        {
            if (string.IsNullOrEmpty(productType)) return;

            string productPath = Path.Combine(basePath, "configs", productType);
            string apiPath = Path.Combine(productPath, "api.json");
            string sysPath = Path.Combine(productPath, "sys.json");

            string apijsonStr = File.ReadAllText(apiPath, System.Text.Encoding.UTF8);
            string sysjsonStr = File.ReadAllText(sysPath, System.Text.Encoding.UTF8);

            JObject apijo = JObject.Parse(apijsonStr);
            JObject sysjo = JObject.Parse(sysjsonStr);

            List<ApiSetting> apiList = apijo["ListGroup"]?.ToObject<List<ApiSetting>>();
            List<MesSetting> sysList = sysjo["ListGroup"]?.ToObject<List<MesSetting>>();

            if (apiList != null)
            {
                var apiSetting = apiList.FirstOrDefault(x => x.StationNumber == oldNumber);
                if (apiSetting != null)
                {
                    apiSetting.StationNumber = newNumber;
                }
            }

            if (sysList != null)
            {
                var mesSetting = sysList.FirstOrDefault(x => x.StationNumber == oldNumber);
                if (mesSetting != null)
                {
                    mesSetting.StationNumber = newNumber;
                    mesSetting.StationID = newName;
                    mesSetting.MachineID = newName;
                }
            }

            SaveJson(apiPath, new { ListGroup = apiList });
            SaveJson(sysPath, new { ListGroup = sysList });
        }


        /// 删除工位时同步删除 json 配置文件中对应的项

        public static void DeleteStationConfig(string basePath, string productType, int oldNumber, string oldName)
        {
            if (string.IsNullOrEmpty(productType)) return;

            string productPath = Path.Combine(basePath, "configs", productType);
            string apiPath = Path.Combine(productPath, "api.json");
            string sysPath = Path.Combine(productPath, "sys.json");

            string apijsonStr = File.ReadAllText(apiPath, System.Text.Encoding.UTF8);
            string sysjsonStr = File.ReadAllText(sysPath, System.Text.Encoding.UTF8);

            JObject apijo = JObject.Parse(apijsonStr);
            JObject sysjo = JObject.Parse(sysjsonStr);

            List<ApiSetting> apiList = apijo["ListGroup"]?.ToObject<List<ApiSetting>>();
            List<MesSetting> sysList = sysjo["ListGroup"]?.ToObject<List<MesSetting>>();

            if (apiList != null)
            {
                var apiSetting = apiList.FirstOrDefault(x => x.StationNumber == oldNumber);
                if (apiSetting != null)
                {
                    apiList.Remove(apiSetting);
                }
            }

            if (sysList != null)
            {
                var mesSetting = sysList.FirstOrDefault(x => x.StationNumber == oldNumber);
                if (mesSetting != null)
                {
                    sysList.Remove(mesSetting);
                }
            }

            SaveJson(apiPath, new { ListGroup = apiList });
            SaveJson(sysPath, new { ListGroup = sysList });
        }


        // 保存JSON
        private static void SaveJson(string path, object data)
        {
            using (StreamWriter sw = new StreamWriter(path, false, System.Text.Encoding.UTF8))
            using (JsonTextWriter writer = new JsonTextWriter(sw))
            {
                writer.Formatting = Formatting.Indented;
                JsonSerializer serializer = new JsonSerializer();
                serializer.Serialize(writer, data);
            }
        }
    }
}