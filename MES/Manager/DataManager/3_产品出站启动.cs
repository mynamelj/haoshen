using Global;
using Hal;
using Mes.Request;
using Mes.Response;
using MES.Comm;
using MES.View;
using MES.VM;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using S7.Net.Types;
using Settings;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using DateTime = System.DateTime;

namespace MES.Manager
{
    public partial class DataManager
    {
        public static MaterialAlarmView materialAlarmView { get; set; } = new MaterialAlarmView("");
        public static MaterialWarnView materialWarnView { get; set; } = new MaterialWarnView("");

        /// <summary>
        /// 出站
        /// </summary>
        /// <param name="number"></param>
        /// <param name="tray_TN"></param>
        /// <param name="productSn_TN"></param>
        /// <param name="checkInResult_TN"></param>
        /// <param name="checkOutResult_TN"></param>
        /// <returns></returns>
        public bool ProductCheckOut(string number,
            string tray_TN = "载具码", string productSn_TN = "产品SN", string checkInResult_TN = "产品进站结果", string checkOutResult_TN = "产品出站结果", string GZSN = "工装SN", string workresult = "设备工作结果", string D7station = "滴漆工位")
        {
            int iNumber = Convert.ToInt32(number) - 1;

            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;

            bool flag = false;
            object obj = new object();
            //1=OK 2=NG 3=NG+"空载具" 4=OK+"返修件" 5=OK+"返修特殊工位"
            int CheckInResult = 0;
            string carryID = "";
            bool workResult = false;

            if (stationName.ToUpper().Contains("OP1280"))
            {
                SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{D7station}_{number}", ref obj);
                if (obj.Obj2Int() == 1)
                {
                    SetHelper.MesSetting.ListGroup[iNumber].MachineID = SetHelper.MesSetting.ListGroup[iNumber].MachineID + "#L";
                }
                else if (obj.Obj2Int() == 2)
                {
                    SetHelper.MesSetting.ListGroup[iNumber].MachineID = SetHelper.MesSetting.ListGroup[iNumber].MachineID + "#R";
                }
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到机台编号为{SetHelper.MesSetting.ListGroup[iNumber].MachineID}");
            }
            if (stationName.ToUpper().Contains("OP1271") || stationName.ToUpper().Contains("OP1281") || stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1300") || stationName.ToUpper().Contains("OP1270") || stationName.ToUpper().Contains("OP1290") || stationName.ToUpper().Contains("OP1310") || stationName.ToUpper().Contains("OP1320"))
            {
                tray_TN = "滴漆载具码";
            }
            try
            {
                //手动工位增加清除登录状态的功能
                if (SetHelper.MesSetting.ListGroup[iNumber].IsMauaStation == "1")
                {
                    MainWindowViewModel.CheckInOrOut = true;
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_1", false);
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_2", false);
                    SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"操作权限_3", false);
                }
                string SN = SetHelper.NowProductCode;

                #region 读产品SN和载具码以及进站结果


                //6.7增加
                //if (stationName.ToUpper().Contains("OP1110"))
                //{
                //    SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{GZSN}_{number}", ref obj);
                //    GZsn = obj.Obj2String();
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{GZSN}_{number}为{GZsn}");
                //    if (string.IsNullOrEmpty(GZsn))
                //    {
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{GZSN}_{number}为空");
                //        return flag;
                //    }
                //}
                //if (stationName.ToUpper().Contains("OP1110"))
                //{
                //    GZsn = SetHelper.MesSetting.ListGroup[iNumber].SGZSN;
                //    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{GZSN}_{number}为{GZsn}");
                //    if (string.IsNullOrEmpty(GZsn))
                //    {
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{GZSN}_{number}为空");
                //        return flag;
                //    }
                //}
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{productSn_TN}_{number}", ref obj))
                {

                    SN = obj.Obj2String();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{productSn_TN}_{number}为{SN}");
                    if (string.IsNullOrEmpty(SN))
                    {
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}_{number}为空");
                        return flag;
                    }
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{productSn_TN}失败");
                }
                //6.26新增读取工作结果
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{workresult}_{number}", ref obj))
                {
                    workResult = obj.ObjToBool();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{workresult}_{number}为{workResult}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{workresult}失败");
                }
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{tray_TN}_{number}", ref obj))
                {
                    if (tray_TN == "滴漆载具码")
                    {
                        carryID = obj.Obj2String();
                    }
                    else
                    {
                        if (stationName.ToUpper().Contains("OP1070") || stationName.ToUpper().Contains("OP1071"))
                        {
                            int ID = obj.Obj2Int();
                            carryID = $"XCT-QR6-1-CXTP-{ID:D3}";
                        }
                        else
                        {
                            int ID = obj.Obj2Int();
                            carryID = $"CSF-STA-01-MES-{ID:D3}";
                        }

                    }
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{tray_TN}_{number}为{carryID}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{tray_TN}_{number}失败");
                }
                if (SetHelper.siemens.ReadItem(PLCGroupName.WriteGroup, $"{checkInResult_TN}_{number}", ref obj))
                {
                    CheckInResult = obj.Obj2Int();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{checkInResult_TN}_{number}为{CheckInResult}");
                }
                else
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{checkInResult_TN}_{number}失败");
                }


                #endregion 读产品SN和载具码以及进站结果

                object data = new object();
                // 1=OK 2=NG 3=物料不足预警，4=物料不足
                int checkOutResult = 1;
                List<DC_Info> dcInfoList = new List<DC_Info>();
                List<CompList> compList = new List<CompList>();
                List<AttrList> attrList = new List<AttrList>();

                //string json = File.ReadAllText(SetHelper.materialpath);
                ObservableCollection<MaterailModel> materails = SetHelper.ReadSys<ObservableCollection<MaterailModel>>(SetHelper.materialpath);

                //string jsonGlue = File.ReadAllText(SetHelper.gluepath);
                ObservableCollection<MaterailOnOffModel> glueMaterails = SetHelper.ReadSys<ObservableCollection<MaterailOnOffModel>>(SetHelper.gluepath);
                if (stationName.ToUpper().Contains("OP1270"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"preheat-time2_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到preheat-time2_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"preheat-time2", Value = attr_Key,Result="PASS"});
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读preheat-time2_{number}为空");
                            return flag;
                        }
                    }
                }
                else if (stationName.ToUpper().Contains("OP1281"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"curing-time_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到curing-time_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"curing-time1", Value = attr_Key,Result="PASS" });
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读curing-time_{number}为空");
                            return flag;
                        }
                    }
                }
                else if (stationName.ToUpper().Contains("OP1290"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"curing-time_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到curing-time_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"curing-time2", Value = attr_Key,Result="PASS" });
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读curing-time_{number}为空");
                            return flag;
                        }
                    }
                }
                else if (stationName.ToUpper().Contains("OP1310"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"heating-time_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到heating-time_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"heating-time2", Value = attr_Key,Result="PASS" });
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读heating-time_{number}为空");
                            return flag;
                        }
                    }
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"cooling-time_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到cooling-time_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"cooling-time1", Value = attr_Key,Result="PASS" });
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读cooling-time_{number}为空");
                            return flag;
                        }
                    }
                }
                else if (stationName.ToUpper().Contains("OP1320"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"cooling-time_{number}", ref obj))
                    {
                        string attr_Key = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到cooling-time_{number}为{attr_Key}");
                        dcInfoList.Add(new DC_Info() { Item = $"cooling-time2", Value = attr_Key,Result="PASS" });
                        if (string.IsNullOrEmpty(attr_Key))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读cooling-time_{number}为空");
                            return flag;
                        }
                    }
                }
                
                //if (stationName.ToUpper().Contains("OP1270"))
                //{
                //    string plcTag = $"preheat-time2_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag}为{attr_Value}");
                //        // 上报key不带后缀
                //        attrList.Add(new AttrList() { Attr_Key = "preheat-time2", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag}为空");
                //            return flag;
                //        }
                //    }
                //}
                //else if (stationName.ToUpper().Contains("OP1281"))
                //{
                //    string plcTag = $"curing-time_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag}为{attr_Value}");
                //        attrList.Add(new AttrList() { Attr_Key = "curing-time1", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag}为空");
                //            return flag;
                //        }
                //    }
                //}
                //else if (stationName.ToUpper().Contains("OP1290"))
                //{
                //    string plcTag = $"curing-time_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag}为{attr_Value}");
                //        attrList.Add(new AttrList() { Attr_Key = "curing-time2", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag}为空");
                //            return flag;
                //        }
                //    }
                //}
                //else if (stationName.ToUpper().Contains("OP1310"))
                //{
                //    string plcTag1 = $"heating-time_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag1, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag1}为{attr_Value}");
                //        attrList.Add(new AttrList() { Attr_Key = "heating-time2", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag1}为空");
                //            return flag;
                //        }
                //    }

                //    string plcTag2 = $"cooling-time_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag2, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag2}为{attr_Value}");
                //        attrList.Add(new AttrList() { Attr_Key = "cooling-time1", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag2}为空");
                //            return flag;
                //        }
                //    }
                //}
                //else if (stationName.ToUpper().Contains("OP1320"))
                //{
                //    string plcTag = $"cooling-time_{number}";
                //    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, plcTag, ref obj))
                //    {
                //        string attr_Value = obj.Obj2String();
                //        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{plcTag}为{attr_Value}");
                //        attrList.Add(new AttrList() { Attr_Key = "cooling-time2", Attr_Value = attr_Value });
                //        if (string.IsNullOrEmpty(attr_Value))
                //        {
                //            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读{plcTag}为空");
                //            return flag;
                //        }
                //    }
                //}
                if (CheckInResult != 5)
                {
                    #region 读取产品需要上传MES的数据

                    var dic = SetHelper.siemens.DicDataItems[PLCGroupName.CheckOutGroup.ToString()];//<TagName,DataItem>
                                                                                                    //读取对应工位的参数
                    dic = dic.Where(it => it.Key.Contains("_" + number)).ToDictionary(it => it.Key, it => it.Value);
                    if (dic.Count != 0)
                    {
                        List<string> TagNameList = dic.Keys.ToList();
                        var dataItems = dic.Select(x => x.Value).ToArray();
                        if (!SetHelper.siemens.ReadItems(dataItems, ref data))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读取产品出站数据失败！");
                        }
                        if (data is object[] datarray)
                        {
                            List<string> ngItemList = new List<string>();
                            //====================新增缓存字典，用于快速匹配DC_Info====================
                            Dictionary<string, DC_Info> itemDic = new Dictionary<string, DC_Info>();
                            for (int i = 0; i < datarray.Length; i++)
                            {
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{TagNameList[i]}为{datarray[i]}");
                                PLCTag tag = SetHelper.PLCSetting.ListGroup.FirstOrDefault(x => x.GroupType == PLCGroupName.CheckOutGroup.ToString())?
                                    .ListTag.FirstOrDefault(x => TagNameList[i].Contains(x.TagName));
                                //if (tag?.DataType.ToLower() == "string")//物料数据
                                //{
                                //    compList.Add(new CompList() { CompID = datarray[i].ToString(), Qty = 1 });
                                //}
                                //else//非字符串的数据认为是需要上传MES的质量数据
                                //{
                                //====================分result标签/普通标签处理====================
                                if (TagNameList[i].EndsWith("_result_" + number))
                                {
                                    // 是 xxx_result 点位
                                    string mainItemName = TagNameList[i].Split('_')[0];
                                    string valStr = datarray[i]?.ToString() ?? "";
                                    // 判断1=Pass 其余Fail
                                    string finalResult = int.TryParse(valStr, out int code) && code == 1 ? "Pass" : "Fail";

                                    if (itemDic.ContainsKey(mainItemName))
                                    {
                                        // 已有对应主数据，仅更新Result，不新增
                                        itemDic[mainItemName].Result = finalResult;
                                        var item = dcInfoList.FirstOrDefault(t => t.Item == mainItemName);
                                        if (item != null)
                                        {
                                            item.Result = finalResult; // 直接修改属性，List自动更新
                                        }
                                    }
                                    else
                                    {
                                        // 无对应主数据，新建插入
                                        DC_Info dcInfo = new DC_Info()
                                        {
                                            Item = mainItemName,
                                            Value = valStr,
                                            Result = finalResult
                                        };
                                        dcInfoList.Add(dcInfo);
                                        itemDic.Add(mainItemName, dcInfo);
                                    }
                                }
                                else
                                {
                                    // 普通质量点位
                                    int lastUnderIndex = TagNameList[i].LastIndexOf('_');
                                    string itemName = lastUnderIndex >= 0 ? TagNameList[i].Substring(0, lastUnderIndex) : TagNameList[i];
                                    string valStr = datarray[i]?.ToString() ?? "";
                                    string currentResult = "Pass";

                                    // 上下限判定（string类型不判定；数值类型大于等于下限 且 小于等于上限 为合格）
                                    bool isStringType = string.Equals(tag?.DataType, "string", StringComparison.OrdinalIgnoreCase);
                                    if (tag != null && !isStringType && double.TryParse(valStr, out double numVal))
                                    {
                                        double upLimit = Math.Max(tag.UpLimit, tag.LowLimit);
                                        double lowLimit = Math.Min(tag.UpLimit, tag.LowLimit);
                                        if (numVal < lowLimit || numVal > upLimit)
                                        {
                                            currentResult = "Fail";
                                            ngItemList.Add($"【{itemName}】采集值: {valStr}, 合格范围: [{lowLimit}, {upLimit}]");
                                        }
                                    }

                                    if (itemDic.ContainsKey(itemName))
                                    {
                                        // 已存在同Item，只更新Value，保留之前result设置的Result
                                        itemDic[itemName].Value = valStr;
                                        if (currentResult == "Fail")
                                        {
                                            itemDic[itemName].Result = "Fail";
                                            var item = dcInfoList.FirstOrDefault(t => t.Item == itemName);
                                            if (item != null)
                                            {
                                                item.Result = "Fail";
                                            }
                                        }
                                    }
                                    else
                                    {
                                        // 不存在则新建
                                        DC_Info dcInfo = new DC_Info()
                                        {
                                            Item = itemName,
                                            Value = valStr,
                                            Result = currentResult
                                        };
                                        dcInfoList.Add(dcInfo);
                                        itemDic.Add(itemName, dcInfo);
                                    }
                                }
                                //合并质量数据里的数据和结果
                                //DC_Info dC_Info = new DC_Info()
                                //{
                                //    Item = TagNameList[i].Substring(0, TagNameList[i].LastIndexOf('_')),//去掉下划线
                                //    Value = datarray[i].ToString(),
                                //    Result = "Pass",
                                //};
                                //dcInfoList.Add(dC_Info);
                            }

                            // 如果存在不合格的项，弹窗提示，给PLC写入NG并返回
                            if (ngItemList.Count > 0)
                            {
                                string ngMsg = $"工站【{stationName}】产品出站数据上下限校验不合格：\r\n" + string.Join("\r\n", ngItemList);
                                Constant.ListPLCMessage.ShowInfoQueue(ngMsg);
                                Constant.ListMesMessage.ShowInfoQueue(ngMsg);

                                SetHelper.resultModel[iNumber].Result3 = "NG";
                                SetHelper.resultModel[iNumber].CheckOutSN = SN;

                                // 写入PLC出站结果为NG (2)
                                bool resultNG = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkOutResult_TN}_{number}", 2);
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 出站数据超限NG，{checkOutResult_TN}_{number}写2,{(resultNG ? "成功" : "失败")}");

                                // 弹窗提示不合格项
                                Application.Current.Dispatcher.BeginInvoke(() =>
                                {
                                    if (SetHelper.IsMsgWindowOpen)
                                    {
                                        popupWindow.Close();
                                    }
                                    popupWindow = new PopupWindow(ngMsg);
                                    popupWindow.Show();
                                });

                                SetHelper.DateEnd = DateTime.Now;
                                return false;
                            }
                        }
                    }

                    #endregion 读取产品需要上传MES的数据

                    #region 获取compList物料信息 放批次号及使用的数量

                    if (materails != null && materails.Count > 0)
                    {
                        #region 选垫工位特殊

                        if (SetHelper.MesSetting.ListGroup[iNumber].IsSelectStation == "1")//选垫工位
                        {
                            //如果配置多个垫片物料，读取多个地址
                            var tags = SetHelper.PLCSetting.ListGroup
                                .FirstOrDefault(x => x.GroupType == PLCGroupName.ReadGroup.ToString())?
                                .ListTag.Where(x => x.TagName.Contains("灯号")).ToList();
                            if (tags.Count > 0)
                            {
                                foreach (var tag in tags)
                                {
                                    //int lightID = 2;//测试用
                                    int lightID = 0;
                                    string TagName = tag.TagName;
                                    //选垫工位需要根据PLC提供的灯号选择对应的垫片
                                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{TagName}_{number}", ref obj))
                                    {
                                        lightID = obj.Obj2Int();
                                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到出站{TagName}_{number}为{lightID}");
                                    }
                                    else
                                    {
                                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读出站{TagName}_{number}失败");
                                    }

                                    foreach (var item in materails)
                                    {
                                        //除了垫片外其他灯号设置为0
                                        if (!string.IsNullOrEmpty(item.GlueCode) && item.LocationNo == stationName
                                            && (item.LightNumber == lightID || item.LightNumber == 0))
                                        {
                                            compList.Add(new CompList() { CompID = item.GlueCode, Qty = item.UseCountOnce });
                                        }
                                    }
                                }
                            }
                            //无灯号，配0
                            else
                            {
                                foreach (var item in materails)
                                {
                                    //除了垫片外其他灯号设置为0
                                    if (!string.IsNullOrEmpty(item.GlueCode) && item.LocationNo == stationName && (item.LightNumber == 0))
                                    {
                                        compList.Add(new CompList() { CompID = item.GlueCode, Qty = item.UseCountOnce });
                                    }
                                }
                            }
                        }

                        #endregion 选垫工位特殊

                        #region 一般工位

                        else
                        {
                            foreach (var item in materails)//添加物料批次号
                            {
                                if (!string.IsNullOrEmpty(item.GlueCode) && item.LocationNo == stationName)
                                {
                                    compList.Add(new CompList() { CompID = item.GlueCode, Qty = item.UseCountOnce });
                                }
                            }
                        }

                        #endregion 一般工位
                    }

                    #region 胶水工位

                    if (glueMaterails != null && glueMaterails.Count > 0)
                    {
                        #region 选垫工位

                        if (SetHelper.MesSetting.ListGroup[iNumber].IsSelectStation == "1")
                        {
                            foreach (var item in glueMaterails)//添加胶水批次号
                            {
                                if (!string.IsNullOrEmpty(item.GlueCode) && item.LocationNo == stationName)
                                {
                                    compList.Add(new CompList() { CompID = item.GlueCode, Qty = 1 });
                                }
                            }
                        }

                        #endregion 选垫工位

                        else
                        {
                            #region 胶水工位

                            if (SetHelper.MesSetting.ListGroup[iNumber].IsGlueStation == "1")
                            {
                                foreach (var item in glueMaterails)//添加胶水批次号
                                {
                                    if (!string.IsNullOrEmpty(item.GlueCode) && item.LocationNo == stationName)
                                    {
                                        compList.Add(new CompList() { CompID = item.GlueCode, Qty = 1 });
                                    }
                                }
                            }

                            #endregion 胶水工位
                        }
                    }

                    #endregion 胶水工位

                    #endregion 获取compList物料信息 放批次号及使用的数量
                }

                #region 数据上传MES

                //SN = "1033115GA1000000STC00190";//测试用
                //carryID = "CSF-G01-1-KTRZ-991";//测试用
                (bool, string, SN_InfoItem[], string) response = (true, "", null, "");//测试用

                //(bool, string, SN_InfoItem[], string) response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, SN, carryID, iNumber, 0, GZsn), iNumber).Result;
                if (stationName.ToUpper().Contains("OP1070") || stationName.ToUpper().Contains("OP1270") || stationName.ToUpper().Contains("OP1290") || stationName.ToUpper().Contains("OP1310") || stationName.ToUpper().Contains("OP1320"))
                {
                    response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, carryID, carryID, iNumber, 0, workResult, attrList), iNumber).Result;
                    //response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, carryID, carryID, iNumber, 0), iNumber).Result;

                }
                else
                {
                    response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, SN, carryID, iNumber, 0, workResult, attrList), iNumber).Result;
                    //response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, SN, carryID, iNumber, 0), iNumber).Result;

                }


                //(bool, string, SN_InfoItem[], string) response = (false, "该工位物料报警", null, "完整JSON\r\n"+"1"+"\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n" + "1" + "\r\n");
                string msg = $"{stationName} 载具码:{carryID} \r\n\r\nSN码:{SN}  产品出站结果：{response.Item1},\r\n\r\nMES返回消息：{response.Item2}\r\n\r\nMES返回完整信息:\r\n{response.Item4}";
                //滴漆写入铁芯SN
                if (stationName.ToUpper().Contains("OP1270") || stationName.ToUpper().Contains("OP1280") || stationName.ToUpper().Contains("OP1290") || stationName.ToUpper().Contains("OP1300") || stationName.ToUpper().Contains("OP1310") || stationName.ToUpper().Contains("OP1320"))
                {
                    bool Nresult = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{productSn_TN}_{number}", response.Item3[0].SN);
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {carryID}--{stationName} {productSn_TN}_{number}写入SN{(Nresult ? "成功" : "失败")}");
                }
                Constant.ListMesMessage.ShowInfoQueue(msg);
                checkOutResult = response.Item1 ? 1 : 2;
                //checkOutResult = 1;

                SetHelper.resultModel[iNumber].Result3 = response.Item1 ? "OK" : "NG";
                //SetHelper.resultModel[iNumber].Result3 = "OK";
                //SetHelper.resultModel[iNumber].Result2 = "PASS";

                SetHelper.resultModel[iNumber].CheckOutSN = SN;

                #endregion 数据上传MES

                #region 写出站完成

                // 20250417 增加物料不足预警及报警功能  //李昕 4月29日 修改：原来先判断物料不足再判断物料不足预警，现在将顺序颠倒
                if (response.Item2.Contains("物料不足") && response.Item2.Contains("预警"))
                {
                    checkOutResult = 3;
                    Application.Current.Dispatcher.BeginInvoke(() =>
                   {
                       if (!MaterialWarnView.IsOpened)
                       {
                           materialWarnView = new MaterialWarnView("");
                           materialWarnView.Msg = msg;
                           materialWarnView.Show();
                       }
                       else
                       {
                           materialWarnView.Close();
                           materialWarnView = new MaterialWarnView("");
                           materialWarnView.Msg = msg;
                           materialWarnView.Show();
                       }
                   });
                }
                else if (response.Item2.Contains("物料不足"))
                {
                    checkOutResult = 4;
                    Application.Current.Dispatcher.BeginInvoke(() =>
                   {
                       if (!MaterialAlarmView.IsOpened)
                       {
                           materialAlarmView = new MaterialAlarmView("");
                           materialAlarmView.Msg = msg;
                           materialAlarmView.Show();
                       }
                       else
                       {
                           materialAlarmView.Close();
                           materialAlarmView = new MaterialAlarmView("");
                           materialAlarmView.Msg = msg;
                           materialAlarmView.Show();
                       }
                   });
                }

                bool result = false;
                result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"{checkOutResult_TN}_{number}", checkOutResult);
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} {checkOutResult_TN}_{number}写{checkOutResult},{(result ? "成功" : "失败")}");
                SetHelper.NowProductCode = "";

                #region 如果出站结果中MES返回某物料数量不够的时候将上料页面对应的码清空

                if (response.Item3 != null && materails != null)
                {
                    if (response.Item1 == false && response.Item3.Count() > 0)
                    {
                        //string json1 = File.ReadAllText(SetHelper.materialpath);
                        //ObservableCollection<MaterailModel> strings = JSON.FromJson<ObservableCollection<MaterailModel>>(json);
                        foreach (var sninfo in response.Item3)
                        {
                            foreach (var item in materails)
                            {
                                if (item.GlueCode == sninfo.SN && sninfo.Msg_ID.Contains("不够扣料"))
                                {
                                    item.GlueCode = "";
                                }
                            }
                        }
                        //发布到物料页面修改物料码显示
                        MessageManager.PublishMessage(materails);
                    }
                }

                #endregion 如果出站结果中MES返回某物料数量不够的时候将上料页面对应的码清空

                #endregion 写出站完成

                if (!response.Item1)
                {
                    Application.Current.Dispatcher.BeginInvoke(() =>
                   {
                       //MessageBox.Show("校验失败：" + msg);
                       if (SetHelper.IsMsgWindowOpen)
                       {
                           popupWindow.Close();
                       }
                       popupWindow = new PopupWindow(msg);
                       popupWindow.Show();
                   });
                }
                SetHelper.DateEnd = DateTime.Now;
                flag = response.Item1;
                // GetOEEDataAsync(carryID);
            }
            catch (Exception ex)
            {
                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 产品出站出错--{ex.ToString()}");
            }

            return flag;
        }
    }
}