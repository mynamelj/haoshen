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
            string upperStationName = stationName.ToUpperInvariant();
            bool useLocalQualityResult = upperStationName.Contains("OP1260")
                || upperStationName.Contains("OP1270")
                || upperStationName.Contains("OP1271")
                || upperStationName.Contains("OP1280")
                || upperStationName.Contains("OP1281")
                || upperStationName.Contains("OP1290")
                || upperStationName.Contains("OP1300")
                || upperStationName.Contains("OP1310")
                || upperStationName.Contains("OP1320");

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
                int rawWorkResultInt = 0;
                if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{workresult}_{number}", ref obj))
                {
                    // 保留原始整数值以便决定是否强制FAIL
                    rawWorkResultInt = obj.Obj2Int();
                    workResult = obj.ObjToBool();
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{workresult}_{number}为{rawWorkResultInt}");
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
                            carryID = obj.Obj2String();
                            //int ID = obj.Obj2Int();
                            //carryID = $"XCT-QR6-1-CXTP-{ID:D3}";
                        }
                        else
                        {
                            carryID = obj.Obj2String();
                            //int ID = obj.Obj2Int();
                            //carryID = $"CSF-STA-01-MES-{ID:D3}";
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
                bool localQualityPassed = true;

                //string json = File.ReadAllText(SetHelper.materialpath);
                ObservableCollection<MaterailModel> materails = SetHelper.ReadSys<ObservableCollection<MaterailModel>>(SetHelper.materialpath);

                //string jsonGlue = File.ReadAllText(SetHelper.gluepath);
                ObservableCollection<MaterailOnOffModel> glueMaterails = SetHelper.ReadSys<ObservableCollection<MaterailOnOffModel>>(SetHelper.gluepath);
                if (stationName.ToUpper().Contains("OP1270"))
                {
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"preheat-time2_{number}", ref obj))
                    {
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到preheat-time2_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "preheat-time2", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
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
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到curing-time_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "curing-time1", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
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
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到curing-time_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "curing-time2", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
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
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到heating-time_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "heating-time2", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
                        {
                            Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读heating-time_{number}为空");
                            return flag;
                        }
                    }
                    if (SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"cooling-time_{number}", ref obj))
                    {
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到cooling-time_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "cooling-time1", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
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
                        string attr_Value = obj.Obj2String();
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到cooling-time_{number}为{attr_Value}");
                        attrList.Add(new AttrList() { Attr_Key = "cooling-time2", Attr_Value = attr_Value });
                        if (string.IsNullOrEmpty(attr_Value))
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
                    var dic = SetHelper.siemens.DicDataItems[PLCGroupName.CheckOutGroup.ToString()];

                    //修复：Contains会错匹配_1与_10，改用EndsWith
                    dic = dic.Where(it => it.Key.EndsWith("_" + number)).ToDictionary(it => it.Key, it => it.Value);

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
                            Dictionary<string, DC_Info> itemDic = new Dictionary<string, DC_Info>();

                            for (int i = 0; i < datarray.Length; i++)
                            {
                                Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 读到{TagNameList[i]}为{datarray[i]}");

                                PLCTag tag = SetHelper.PLCSetting.ListGroup
                                    .FirstOrDefault(x => x.GroupType == PLCGroupName.CheckOutGroup.ToString())?
                                    .ListTag.FirstOrDefault(x => string.Equals(
                                        Siemens.GetDataItemTagName(x.TagName), TagNameList[i], StringComparison.Ordinal));

                                string lowerTagName = TagNameList[i].ToLower();
                                bool isQrQuality = lowerTagName.Contains("qr") && lowerTagName.Contains("code");

                                if (TagNameList[i].EndsWith("_result_" + number))
                                {
                                    string suffix = "_result_" + number;
                                    string mainItemName = TagNameList[i].Substring(0, TagNameList[i].Length - suffix.Length);
                                    string valStr = datarray[i]?.ToString() ?? "";
                                    string finalResult = int.TryParse(valStr, out int code) && code == 1 ? "Pass" : "Fail";

                                    //====新增：_result点位Fail加入ngItemList，实现弹窗提示====
                                    if (finalResult == "Fail")
                                    {
                                        ngItemList.Add($"【{mainItemName}】PLC结果点位值={valStr}判定为Fail");
                                    }

                                    if (itemDic.TryGetValue(mainItemName, out var existingInfo))
                                    {
                                        // 【核心修复】：如果C#代码已经判定为Fail，则不允许被PLC的Pass结果覆盖
                                        if (existingInfo.Result != "Fail" || finalResult == "Fail")
                                        {
                                            existingInfo.Result = finalResult;
                                        }
                                    }
                                    else
                                    {
                                        DC_Info dcInfo = new DC_Info() { Item = mainItemName, Value = valStr, Result = finalResult };
                                        dcInfoList.Add(dcInfo);
                                        itemDic.Add(mainItemName, dcInfo);
                                    }
                                }
                                else
                                {
                                    int lastUnderIndex = TagNameList[i].LastIndexOf('_');
                                    string itemName = lastUnderIndex >= 0 ? TagNameList[i].Substring(0, lastUnderIndex) : TagNameList[i];
                                    string valStr = datarray[i]?.ToString() ?? "";
                                    string currentResult = "Pass";

                                    // 1.二维码质量判定
                                    if (isQrQuality)
                                    {
                                        string plcGrade = valStr.Trim().ToUpper();
                                        string localGrade = (SetHelper.QrCodeQualityConfig?.CurrentGrade ?? "C").Trim().ToUpper();

                                        if (string.IsNullOrEmpty(plcGrade))
                                        {
                                            currentResult = "Fail";
                                            ngItemList.Add($"【{itemName}】二维码质量等级读取为空，判定不合格");
                                        }
                                        else if (!string.IsNullOrEmpty(localGrade) && plcGrade[0] > localGrade[0])
                                        {
                                            currentResult = "Fail";
                                            ngItemList.Add($"【{itemName}】二维码质量等级: {plcGrade}, 合格要求: <={localGrade}");
                                        }
                                    }

                                    //2.数值上下限判定
                                    else if (tag != null && !string.Equals(tag.DataType, "string", StringComparison.OrdinalIgnoreCase)
                                             && double.TryParse(valStr, out double numVal))
                                    {
                                        double upLimit = Math.Max(tag.UpLimit, tag.LowLimit);
                                        double lowLimit = Math.Min(tag.UpLimit, tag.LowLimit);

                                        if (numVal < lowLimit || numVal > upLimit)
                                        {
                                            currentResult = "Fail";
                                            ngItemList.Add($"【{itemName}】采集值: {valStr}, 合格范围: [{lowLimit}, {upLimit}]");
                                        }
                                    }

                                    //3.字典更新DC_Info
                                    if (itemDic.TryGetValue(itemName, out var info))
                                    {
                                        info.Value = valStr;
                                        if (currentResult == "Fail")
                                        {
                                            info.Result = "Fail";
                                        }
                                    }
                                    else
                                    {
                                        DC_Info dcInfo = new DC_Info() { Item = itemName, Value = valStr, Result = currentResult };
                                        dcInfoList.Add(dcInfo);
                                        itemDic.Add(itemName, dcInfo);
                                    }
                                }
                            }

                            //存在不合格项弹窗
                            if (ngItemList.Count > 0)
                            {
                                string ngMsg = $"工站【{stationName}】产品出站数据上下限校验不合格：\r\n" + string.Join("\r\n", ngItemList);
                                Constant.ListPLCMessage.ShowInfoQueue(ngMsg);
                                Constant.ListMesMessage.ShowInfoQueue(ngMsg);

                                SetHelper.resultModel[iNumber].Result3 = "NG";
                                SetHelper.resultModel[iNumber].CheckOutSN = SN;

                                //WPF空安全，防止后台线程Application.Current为null崩溃
                                Application.Current?.Dispatcher?.BeginInvoke(() =>
                                {
                                    if (SetHelper.IsMsgWindowOpen)
                                    {
                                        popupWindow?.Close();
                                    }
                                    popupWindow = new PopupWindow(ngMsg);
                                    popupWindow.Show();
                                    SetHelper.IsMsgWindowOpen = true; //标记窗口已打开
                                });

                                SetHelper.DateEnd = DateTime.Now;
                                //⚠️没有return false; 继续执行MES上传
                            }
                        }
                       
                    }
             

#endregion 读取产品需要上传MES的数据

                localQualityPassed = !dcInfoList.Exists(x => string.Equals(x.Result, "Fail", StringComparison.OrdinalIgnoreCase));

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
                    response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, carryID, carryID, iNumber, 0, workResult, rawWorkResultInt, attrList), iNumber).Result;
                    //response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, carryID, carryID, iNumber, 0), iNumber).Result;

                }
                else
                {
                    response = SetHelper.mesManager.CheckOut(dcInfoList.GetSNCheckoutModel(compList, SN, carryID, iNumber, 0, workResult, rawWorkResultInt, attrList), iNumber).Result;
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

                bool mesReturnedAlarm = false;
                try
                {
                    mesReturnedAlarm = string.Equals(JObject.Parse(response.Item4)?["Result"]?.ToString(), "Alarm", StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception ex)
                {
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 解析 MES 出站返回结果失败：{ex.Message}");
                }
                bool insufficientDeduction = response.Item2?.Contains("上料数量不够扣料") == true;
                bool mesCheckoutPassed = response.Item1 || mesReturnedAlarm;
                bool combinedQualityPassed = localQualityPassed && mesCheckoutPassed;

                SetHelper.resultModel[iNumber].Result3 = useLocalQualityResult
                    ? (combinedQualityPassed ? "OK" : "NG")
                    : (response.Item1 ? "OK" : "NG");
                //SetHelper.resultModel[iNumber].Result3 = "OK";
                //SetHelper.resultModel[iNumber].Result2 = "PASS";

                SetHelper.resultModel[iNumber].CheckOutSN = SN;

                #endregion 数据上传MES

                #region 写出站完成
                //2026.9.14 修改出站物料不足和物料报警的处理逻辑，物料不足报警为NG，物料报警为OK
                if (insufficientDeduction)
                {
                    checkOutResult = 2;
                    SetHelper.resultModel[iNumber].Result3 = "NG";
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
                else if (mesReturnedAlarm)
                {
                    checkOutResult = useLocalQualityResult && !localQualityPassed ? 2 : 1;
                    SetHelper.resultModel[iNumber].Result3 = checkOutResult == 1 ? "OK" : "NG";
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
                else if (useLocalQualityResult)
                {
                    checkOutResult = combinedQualityPassed ? 1 : 2;
                }

                bool result = false;
                WriteOp1331FlowResult(stationName, number, checkOutResult, false);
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
