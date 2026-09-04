using Global;
using Hal;
using MES.Comm;
using System.Text.RegularExpressions;

namespace MES.Manager
{
    public partial class DataManager
    {
        /// <summary>OP1331 进出站共用流向点位，先更新流向，再写进出站结果。</summary>
        private void WriteOp1331FlowResult(string stationName, string stationNumber, int result, bool isCheckIn)
        {
            // 允许 OP1331 后附工站名称，但不匹配 OP13310 等其他工站。
            if (!Regex.IsMatch(stationName ?? "", @"^OP1331(?!\d)", RegexOptions.IgnoreCase)) return;

            int flowResult = isCheckIn
                ? (result == 1 || result == 4 || result == 5 ? 1 : 2)
                : (result == 1 || result == 3 ? 1 : 2);
            string tagName = $"流向判定结果_{stationNumber}";
            bool written = SetHelper.siemens.WriteItem(PLCGroupName.WriteGroup, tagName, flowResult);
            string phase = isCheckIn ? "进站" : "出站";
            Constant.ListPLCMessage.ShowInfoQueue(
                $"{stationName} {phase}结果{result}，{tagName}写{flowResult}{(written ? "成功" : "失败")}");
        }
    }
}
