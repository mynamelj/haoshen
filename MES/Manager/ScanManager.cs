using Global;
using Hal;
using Mes.Response;
using Settings;
using MES.VM;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Windows;
using static MES.Extension;
using Mes.Request;

namespace MES.Manager
{
    public class ScanManager
    {
        /// <summary>
        /// 扫码枪初始化
        /// </summary>
        /// <param name="item"></param>
        /// <returns></returns>
        public static string ProductCode = "";

        /// <summary>
        /// SN码
        /// </summary>
        public static string SNCode = "";

        private List<BarDevice> scanBar = new List<BarDevice>();

        public bool InitializeScan()
        {
            try
            {
                int i = 0;

                foreach (var item in scanBar)
                {
                    if (item != null && item.IsConnect)
                    {
                        item.Close();
                        item.isRun = false;
                        item.OnReadBar -= ScanBar_OnReadBar;
                    }
                }
                scanBar.Clear();

                foreach (var item in SetHelper.ScanSetting)
                {
                    BarDevice scan = null;

                    //scan = new BarDevice(item.Com, item.BaudRate.String2Int(), item.Parity.String2Parity(), item.DataBits.String2Int(), item.StopBits.String2StopBits()) { Name = "扫码枪" };
                    scan = new BarDevice(item.IP, item.Port) { Name = "扫码枪" };


                    scan.EndLine = item.EndLine.Replace("\\r", "\r").Replace("\\n", "\n");

                    scan.ID = item.ID;

                    if (scan == null)
                    {
                        //Constant.ListScanMessage.ShowInfoQueue("扫码枪初始化失败！");
                        return false;
                    }
                    scan.HardWareIndex = i;
                    scan.Index = i + 1;
                    //连接扫描枪
                    if (!scan.Connect())
                    {
                        //Constant.ListScanMessage.ShowInfoQueue("扫码枪初始化失败！");
                        return false;
                    }
                    scan.OnReadBar += ScanBar_OnReadBar;
                    scan.isRun = true;
                    scan.StartReading();
                    scanBar.Add(scan);
                    i++;
                }
                Constant.ListScanMessage.ShowInfoQueue("扫码枪初始化成功！");
                return true;
            }
            catch (Exception)
            {
                // 不显示扫码枪初始化失败或异常信息，按用户要求静默处理连接问题
                return false;
            }
        }

        public void StopScan()
        {
        }

        public delegate void ScanOpenBox(string ScanCode);

        public event ScanOpenBox OnScanOpenBox;

        public async void ScanBar_OnReadBar(List<string> listBar, int hardIndex)
        {
            string str = string.Join("", listBar);
            string stationName = "";
            Constant.ListScanMessage.ShowInfoQueue(stationName + " 扫描到条码为" + str.ToString());

            #region 第二把扫描枪处理逻辑

            try
            {
                //if (hardIndex == 2)
                //{
                //    stationName = SetHelper.StationNumber.numberGroups[1].Name;
                //    if (stationName.Contains("OP4130"))
                //    {
                //        (bool, string, string) response = await SetHelper.mesManager.FeedingCheck(str.GetFeedingCheck(1), 1);
                //        bool result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "端盖校验结果_" + (hardIndex).ToString(), response.Item1);
                //        Constant.ListPLCMessage.ShowInfoQueue($"加热工位发送端盖校验结果_{hardIndex} {response.Item1} {(result1 ? "成功" : "失败")}");

                //        if (response.Item1)
                //        {
                //            result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, "扫描材料码_" + (hardIndex).ToString(), str.Trim());
                //            Constant.ListPLCMessage.ShowInfoQueue($"加热工位发送扫描材料码_{hardIndex} {str.Trim()} {(result1 ? "成功" : "失败")}");
                //        }
                //        return;
                //    }
                //}
            }
            catch
            {
                Constant.ListScanMessage.ShowInfoQueue($"未找到第{hardIndex + 1}个扫码枪对应的工位");
                return;
            }

            #endregion 第二把扫描枪处理逻辑

            stationName = SetHelper.StationNumber.numberGroups[hardIndex].Name;
            //Constant.ListScanMessage.ShowInfoQueue($"{stationName} 1=>");
            // NGInput 绑定流程已经在 ProductCheckIn 中等待扫码结果。
            // 此处只传递扫描到的 SN，不再次触发“产品进站启动”，避免启动第二个进站流程。
            // 该处理必须放在 RegexRule 和 SNCodeLen 判断之前，因为 NGInput 可能没有配置 SNCodeLen。
            if (stationName != null && stationName.IndexOf("NGInput", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string scannedSN = str.Trim();
                if (!string.IsNullOrEmpty(scannedSN))
                {
                    SNCode = scannedSN;
                    bool result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"扫描材料码_{(hardIndex + 1).ToString()}", scannedSN);
                    Constant.ListScanMessage.ShowInfoQueue($"{stationName} 已将扫描SN传递给绑定流程：{scannedSN}");
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 扫描材料码_{(hardIndex + 1).ToString()}写{scannedSN},{(result1 ? "成功" : "失败")}", true, EnumLogType.log.ToString(), result1);
                }

                return;
            }

            int bindSubFixIndex = -1;
            int stationCount = SetHelper.IsOpen.Length;
            if (SetHelper.StationNumber.numberGroups.Count < stationCount)
            {
                stationCount = SetHelper.StationNumber.numberGroups.Count;
            }

            for (int i = 0; i < stationCount; i++)
            {
                if (SetHelper.IsOpen[i]
                    && string.Equals(SetHelper.StationNumber.numberGroups[i].Name, "Bind_SubFix", StringComparison.OrdinalIgnoreCase))
                {
                    bindSubFixIndex = i;
                    break;
                }
            }

            if (bindSubFixIndex >= 0 && SetHelper.NowMaterialCode.Length > bindSubFixIndex)
            {
                string childCarrierCode = str.Trim();
                if (!string.IsNullOrEmpty(childCarrierCode))
                {
                    SetHelper.NowMaterialCode[bindSubFixIndex] = childCarrierCode;
                    OnScanOpenBox(childCarrierCode);
                    Constant.ListScanMessage.ShowInfoQueue(
                        $"Bind_SubFix 已接收子托盘码：{childCarrierCode}");
                }

                return;
            }

            #region 需要配置扫码规则

            if (SetHelper.MesSetting.ListGroup[hardIndex].RegexRule != "")
            {
                Regex regex = new Regex(SetHelper.MesSetting.ListGroup[hardIndex].RegexRule);

                #region 多工位时,弹窗非当前工位，不处理

                //if (stationName != SetHelper.NowScanStation)
                //{
                //    MessageBox.Show($"非此工位{SetHelper.NowScanStation}扫码枪扫描");
                //    return;
                //}

                #endregion 多工位时,弹窗非当前工位，不处理

                #region 正则表达式判断当前扫码内容

                bool isOk = regex.IsMatch(str);
                if (!isOk)
                {
                    MessageBox.Show("条码包含非法字符，请检查条码并重新扫描");
                    //break;
                    return;
                }

                #endregion 正则表达式判断当前扫码内容

                SetHelper.NowMaterialCode[hardIndex] = str;
                OnScanOpenBox(str);//将各个页面的码更新

                //部分工位例如OP1010直接扫码进站，用码的长度来识别是否为进站的码，内部包含是否需要FeedingCheck
                if (SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen > 0)
                {
                    //Constant.ListScanMessage.ShowInfoQueue($"{stationName} 2=>");

                    #region MES扫描枪 扫描分总成进站

                    if (stationName.ToUpper().Contains("OPXXXX"))
                    {
                        //Constant.ListScanMessage.ShowInfoQueue($"{stationName} 3=>{hardIndex} {str.Trim().Length} {SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen}");

                        #region 扫码长度等于产品码长度，认为是当前条码为产品码

                        if (str.Trim().Length == SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen)
                        {    //弹窗未关闭
                            if (DataManager.IsOP1010ViewOpen)
                            {
                                if (str.Trim().Length == SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen)
                                {
                                    // Constant.ListScanMessage.ShowInfoQueue($"{stationName} 4=>{str}");
                                    SNCode = str;
                                    var x1 = Task.Run(() =>
                                    {
                                        SetHelper.dataManager.Siemens_OnDataChange($"产品进站启动_{(hardIndex + 1).ToString()}", 0, 0, true);//扫描触发
                                    });
                                }
                                else
                                {
                                    if (!SetHelper.IsOpen[hardIndex])
                                    {
                                        Constant.ListScanMessage.ShowInfoQueue($"{stationName} 扫码长度:{str.Trim().Length} 与设定SN码长度:{SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen}不符,不触发进站");
                                    }
                                }
                            }
                            else
                            {
                                Constant.ListScanMessage.ShowInfoQueue($"{stationName} 扫码SN码窗口已经关闭,扫码不触发进站");
                            }
                        }

                        #endregion 扫码长度等于产品码长度，认为是当前条码为产品码

                        #region 扫码长度不等于产品码长度,且当前弹窗提示扫码产品码

                        if (str.Trim().Length != SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen && DataManager.IsOP1010ViewOpen)
                        {
                            Constant.ListScanMessage.ShowInfoQueue($"{stationName} 扫码长度:{str.Trim().Length} 与设定SN码长度:{SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen}不符,不触发进站");
                        }

                        #endregion 扫码长度不等于产品码长度,且当前弹窗提示扫码产品码
                    }

                    #endregion MES扫描枪 扫描分总成进站

                    #region 返修上线

                    else if (stationName != null && stationName.IndexOf("NGInput", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        // 返修工站（名称包含 NGInput）扫描处理
                        SNCode = str;
                        bool result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"扫描材料码_{(hardIndex + 1).ToString()}", str.Trim());
                        Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 扫描材料码_{(hardIndex + 1).ToString()}写{str.Trim()},{(result1 ? "成功" : "失败")}", true, EnumLogType.log.ToString(), result1);
                        var x1 = Task.Run(() =>
                        {
                            // 使用产品进站触发（扫码触发方式），与其他扫码触发保持一致
                            SetHelper.dataManager.Siemens_OnDataChange($"产品进站启动_{(hardIndex + 1).ToString()}", 0, 0, true);//扫描触发
                        });
                    }

                    #endregion 返修上线
                }
                //Constant.ListScanMessage.ShowInfoQueue($"{stationName} 6=>{SetHelper.MesSetting.ListGroup[hardIndex].FeedingSNCodeLen} {SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen} {!SetHelper.IsOpen[hardIndex]}");
                //OP3030等直接扫码FeedingCheck，判断当不需要进站，但需要FeedingCheck时，直接触发FeedingCheck 如果设置不需要feedcheck直接给码则直接发码
                if (SetHelper.MesSetting.ListGroup[hardIndex].FeedingSNCodeLen > 0 && SetHelper.MesSetting.ListGroup[hardIndex].SNCodeLen <= 0
                        && !SetHelper.IsOpen[hardIndex])//如果linkcomp中，则不触发
                {
                    #region 条码长度等于FeedingSN的长度

                    if (str.Trim().Length == SetHelper.MesSetting.ListGroup[hardIndex].FeedingSNCodeLen)
                    {
                        string rule = SetHelper.MesSetting.ListGroup[hardIndex].CodeRule;
                        if (!string.IsNullOrEmpty(rule))
                        {
                            bool isCodeOK = str.Length >= rule.Length && str.Substring(0, rule.Length) == rule;
                            if (!isCodeOK)
                            {
                                MessageBox.Show($"{str} 条码规则不符合 {rule}！");
                                return;
                            }
                        }

                        var x2 = Task.Run(async () =>
                         {
                             //将扫码结果发送给PLC
                             bool result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"扫描材料码_{(hardIndex + 1).ToString()}", str.Trim());
                             Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 扫描材料码写{str.Trim()},{(result1 ? "成功" : "失败")}", true, EnumLogType.log.ToString(), result1);

                             if (SetHelper.MesSetting.ListGroup[hardIndex].IsGivePlcCode == "1")
                             {
                                 bool result = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"检查材料合法性结果_{(hardIndex + 1).ToString()}", result1 ? 1 : 2);
                                 Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 材料合法性校验结果写{result1},{(result ? "成功" : "失败")}");
                             }
                             else
                             {
                                 SetHelper.dataManager.FeedingCheck((hardIndex + 1).ToString(), str.Trim(), "扫描材料码结果", 1, 2, "", "");
                             }
                         });
                    }

                    #endregion 条码长度等于FeedingSN的长度

                    else
                    {
                        Constant.ListScanMessage.ShowInfoQueue($"{stationName} 扫码长度:{str.Trim().Length} 与材料码长度:{SetHelper.MesSetting.ListGroup[hardIndex].FeedingSNCodeLen}不符,不写给PLC或触发FeedingCheck");
                    }
                }
            }
            else
            {
                // 如果没有配置正则规则，但该扫码枪对应的是 NGInput 类型工位，也应处理返修扫码逻辑
                if (stationName != null && stationName.IndexOf("NGInput", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    SNCode = str;
                    bool result1 = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, $"扫描材料码_{(hardIndex + 1).ToString()}", str.Trim());
                    Constant.ListPLCMessage.ShowInfoQueue($"{stationName} 扫描材料码_{(hardIndex + 1).ToString()}写{str.Trim()},{(result1 ? "成功" : "失败")}", true, EnumLogType.log.ToString(), result1);
                        var x1 = Task.Run(() =>
                        {
                            // 使用产品进站触发（扫码触发方式），与其他扫码触发保持一致
                            SetHelper.dataManager.Siemens_OnDataChange($"产品进站启动_{(hardIndex + 1).ToString()}", 0, 0, true);//扫描触发
                        });
                }
            }

            #endregion 需要配置扫码规则
        }
    }
}