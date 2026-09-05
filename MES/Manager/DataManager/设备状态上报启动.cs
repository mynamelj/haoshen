using Global;
using Hal;
using Mes.Request;
using Mes.Response;
using MES.Comm;
using MES.View;
using MES.VM;
using Newtonsoft.Json;
using S7.Net.Types;
using Settings;
using System.Collections;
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
        private Dictionary<int, int> NumberAndTime { get; set; } = new Dictionary<int, int>();

        /// <summary>
        /// 设备运行状态
        /// </summary>
        private int[] status { get; set; }

        private CancellationTokenSource _statusTokenSource;

        public async Task StatusUpLoad(string number, int statusValue)
        {
            int iNumber = Convert.ToInt32(number) - 1;

            //更新当前工位的状态
            status[iNumber] = statusValue;
            //SetHelper.ListPLCMessage.ShowInfoQueue("收到PLC设备状态信号:" + statusValue);
            //1. Run  运行
            //2.Stop  停机
            //3.Maintain  保养
            //4.Idle  
            //5.Standby  

            //设备状态变化发布
            StatusManager.PublishMessage(status);
        }
        public void GetStatusInfo()
        {
            // 核心安全逻辑：如果之前已经有任务在运行，先发送取消请求并释放，防止切型或重载时线程重叠泄漏
            if (_statusTokenSource != null)
            {
                _statusTokenSource.Cancel(); // 通知所有正在运行的工位监控子线程安全退出
                _statusTokenSource.Dispose();
            }

            // 实例化全新的令牌源
            _statusTokenSource = new CancellationTokenSource();
            CancellationToken token = _statusTokenSource.Token;

            Task.Run(async () =>
            {
                int flag = 0;
                while (flag <= 10 && !SetHelper.StartOk)
                {
                    if (token.IsCancellationRequested) return;
                    await Task.Delay(500);

                    flag++;
                }

                // 配置加载完成后，获取实际的工位总数
                int count = SetHelper.StationNumber.numberGroups.Count;

                // 为各个工位声明独立的已发送警报缓存
                string[] lastSentAlarms = new string[count];
                for (int i = 0; i < count; i++)
                {
                    lastSentAlarms[i] = "";
                }

                // 为每一个工位平行启动一个专属监控线程
                for (int i = 0; i < count; i++)
                {
                    int stationIndex = i;
                    _ = StartIndividualStationMonitorAsync(stationIndex, lastSentAlarms, token);
                }

            });
        }
        /// <summary>
        /// 专属工位状态高效防抖与监控线程（按 ListenPLC 状态机标准重写）
        /// </summary>
        private Task StartIndividualStationMonitorAsync(int iNumber, string[] lastSentAlarms, CancellationToken token)
        {
            return Task.Run(async () =>
            {
                string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
                string statusTagItem = "设备运行状态_" + (iNumber + 1);

                // 核心通信及控制参数（可根据项目实际需求微调）
                int heartbeatInterval = 15 * 1000; // 客户要求的 15 秒定时心跳周期
                int pollInterval = 200;           // 高频采样间隔 200ms
                int debounceDuration = 400;       // 防抖稳定所需时间 400ms
                int requiredCount = Math.Max(1, debounceDuration / pollInterval); // 稳定所需的连续相同采样次数

                int? lastConfirmedStatus = null;   // 最终成功上报给 MES 端的、已确认的稳定状态旧值
                int? pendingValue = null;          // 当前处于防抖观测期的候选状态值
                int stableCount = 0;               // 连续相同值计数器

                Stopwatch heartbeatWatch = new Stopwatch();
                heartbeatWatch.Start();

                // 初始化时错开各工位的心跳上报时间（例如工位1加0s，工位2加2s），防止同一秒内由于并发请求导致上位机网卡瞬时堵塞
                int initialOffset = (SetHelper.StationNumber.numberGroups.Count - iNumber - 1) * 2000;

                while (!token.IsCancellationRequested)
                {
                    try
                    {
                        object tempStatus = null;
                        // 从 PLC 中高频同步读取该工位状态
                        bool readStatus = SetHelper.siemens.ReadItem(PLCGroupName.TriggerGroup, statusTagItem, ref tempStatus);

                        if (readStatus)
                        {
                            int intValue = tempStatus.Obj2Int();

                            if (intValue != 0)
                            {
                                // 防抖
                                if (pendingValue.HasValue && intValue == pendingValue.Value)
                                {
                                    stableCount++;
                                    // 信号持续稳定时间达到了 requiredCount (400ms)
                                    if (stableCount >= requiredCount)
                                    {
                                        // 检查这个稳定的新状态是否与上一次成功上报的值不同
                                        if (intValue != lastConfirmedStatus)
                                        {
                                            lastConfirmedStatus = intValue;

                                            // 极速沿响应：检测到状态真正切换（如 1运行->2停止），立刻绕过心跳计时上报MES！
                                            await UploadStatusAlarmInfoAsync(intValue, iNumber, lastSentAlarms);
                                            // 跳变上报成功后，重置心跳计时器，重新开始计算下一个15秒
                                            heartbeatWatch.Restart();
                                            initialOffset = 0; // 发生跳变后，清理首次启动产生的偏移
                                        }
                                    }
                                }
                                else
                                {
                                    // 状态发生改变，重新开始防抖技术确认
                                    pendingValue = intValue;
                                    stableCount = 1;
                                }
                            }
                        }
                        //定时心跳上报逻辑
                        if (heartbeatWatch.ElapsedMilliseconds + initialOffset > heartbeatInterval)
                        {
                            // 优先选取已经防抖确认的稳定状态，如果没有，则拿 pendingValue 做保底，确保不会漏发
                            int statusToSend = lastConfirmedStatus ?? (pendingValue ?? 0);

                            if (statusToSend != 0)
                            {
                                // SetHelper.ListOEEMessage.ShowInfoQueue($"[定时心跳] 工位 {stationName} 触发 15 秒定时状态上报 (当前状态: {statusToSend}).");
                                await UploadStatusAlarmInfoAsync(statusToSend, iNumber, lastSentAlarms);
                            }

                            heartbeatWatch.Restart();
                            initialOffset = 0; // 清理首次启动产生的偏移
                        }

                        // 不使用 Task.Delay(..., token)，避免正常取消时抛出 TaskCanceledException 干扰调试输出。
                        if (await DelayOrCancellationAsync(pollInterval, token)) break;
                    }
                    catch (Exception ex)
                    {
                        // 通信异常时延迟 2 秒重试，防止 PLC 报错或断网时出现死循环刷屏导致 CPU 占满
                        if (await DelayOrCancellationAsync(2000, token)) break;
                    }
                }

            });
        }

        /// <summary>
        /// 等待指定时间或取消信号。返回 true 表示已取消；整个过程不通过异常控制流程。
        /// </summary>
        private static async Task<bool> DelayOrCancellationAsync(int milliseconds, CancellationToken token)
        {
            if (token.IsCancellationRequested) return true;
            Task delayTask = Task.Delay(milliseconds);
            var cancellationTaskSource = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (token.Register(() => cancellationTaskSource.TrySetResult(true)))
            {
                Task completedTask = await Task.WhenAny(delayTask, cancellationTaskSource.Task);
                return completedTask == cancellationTaskSource.Task;
            }
        }

        // 改变了函数签名，新增了一个string警报数组参数
        public async Task UploadStatusAlarmInfoAsync(int status, int iNumber, string[] lastAlarms, bool AlarmChange = false,  string currentAlarmId = "")
        {
            string stationName = SetHelper.StationNumber.numberGroups[iNumber].Name;
            if (!AlarmChange)
            {
                object o = new object();
                bool res = SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "设备报警_" + (iNumber + 1), ref o);
                string currentAlarm = o.Obj2String();
                await SetHelper.mesManager.EQStatus(status.ToString().GetStatusModel(iNumber), iNumber);
            }
            // 读取 PLC 标签 "设备报警_" 的值，作为新的触发条件
            object alarmObj = new object();
            SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "设备报警_" + (iNumber + 1), ref alarmObj);
            int alarmValue = alarmObj.Obj2Int(); // 将读取到的对象转换为整数
            if (alarmValue != 0)
            {
                object obj = new object();
                SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, "设备报警_" + (iNumber + 1), ref obj);
                string shortStationName = stationName.Length >= 6 ? stationName.Substring(2, 4) : stationName;
                currentAlarmId = $"M1{shortStationName}{obj.Obj2Int().ToString().PadLeft(4, '0')}";
                // 使用 lastAlarms[iNumber] 比较，确保每个工位数据独立
                if (!string.IsNullOrEmpty(currentAlarmId) && !currentAlarmId.Equals(lastAlarms[iNumber]))
                {
                    await SetHelper.mesManager.EQAlarm(currentAlarmId.GetAlarmModel(iNumber), iNumber);
                    lastAlarms[iNumber] = currentAlarmId; // 记录该工位已经发送过的报警
                }
                else
                {
                    lastAlarms[iNumber] = string.Empty;
                }
            }
            
        }

        private string LastAlarm { get; set; } = "";


        public void UploadStatusAlarmInfo(int status, int iNumber, bool AlarmChange = false, string alarmCode_TN = "设备报警")
        {
            #region 设备状态

            if (!AlarmChange)
            {
                (bool, string) reuslt = SetHelper.mesManager.EQStatus(status.ToString().GetStatusModel(iNumber), iNumber).Result;
                if (!reuslt.Item1) Constant.ListPLCMessage.ShowInfoQueue($"状态上传出错--{reuslt.Item2}");
            }

            #endregion 设备状态

            if (status != 2)
                return;

            #region 设备状态

            object obj = new object();
            bool result = SetHelper.siemens.ReadItem(PLCGroupName.ReadGroup, $"{alarmCode_TN}_{iNumber + 1}", ref obj);
            string AlarmId = obj.Obj2String();

            if (result && AlarmId != "" && LastAlarm != AlarmId)
            {
                SetHelper.mesManager.EQAlarm(AlarmId.GetAlarmModel(iNumber), iNumber);
                LastAlarm = AlarmId;
            }

            #endregion 设备状态
        }

    }
}
