using System;
using System.Collections.Generic;

// 编译真实的 OP1331 流向方法，通过 PLC 替身验证写入值、点位、顺序及工站隔离。
namespace Hal { public enum PLCGroupName { WriteGroup } }
namespace MES.Comm { }
namespace Global
{
    internal static class Constant
    {
        internal static readonly TestLog ListPLCMessage = new TestLog();
    }
    internal sealed class TestLog
    {
        internal string Last;
        internal void ShowInfoQueue(string message) { Last = message; }
    }
}
namespace MES.Manager
{
    internal static class SetHelper
    {
        internal static readonly TestPlc siemens = new TestPlc();
    }
    internal sealed class TestPlc
    {
        internal readonly List<(Hal.PLCGroupName Group, string Tag, int Value)> Writes = new List<(Hal.PLCGroupName, string, int)>();
        internal bool Success = true;
        internal bool WriteItem(Hal.PLCGroupName group, string tag, object value)
        {
            Writes.Add((group, tag, (int)value));
            return Success;
        }
    }
    public partial class DataManager
    {
        private static void Assert(bool value, string message)
        {
            if (!value) throw new Exception(message);
        }

        public static void Main()
        {
            var manager = new DataManager();
            // 索引依次对应结果 -1、0、1、2、3、4、5、6。
            int[] checkIn = { 2, 2, 1, 2, 2, 1, 1, 2 };
            int[] checkOut = { 2, 2, 1, 2, 1, 2, 2, 2 };
            for (int result = -1; result <= 6; result++)
            {
                int count = SetHelper.siemens.Writes.Count;
                manager.WriteOp1331FlowResult("OP1331", "2", result, true);
                manager.WriteOp1331FlowResult("op1331Output", "2", result, false);
                Assert(SetHelper.siemens.Writes.Count == count + 2, "每次进出站各写一次");
                var first = SetHelper.siemens.Writes[count];
                var second = SetHelper.siemens.Writes[count + 1];
                Assert(first.Group == Hal.PLCGroupName.WriteGroup && second.Group == first.Group, "应写入 WriteGroup");
                Assert(first.Tag == "流向判定结果_2" && second.Tag == first.Tag, "进出站应复用当前工站的同一地址");
                Assert(first.Value == checkIn[result + 1] && second.Value == checkOut[result + 1], "流向映射错误：" + result);
            }
            int before = SetHelper.siemens.Writes.Count;
            foreach (string station in new[] { "OP1240", "OP13310", "OP1330", "", null })
            {
                manager.WriteOp1331FlowResult(station, "1", 1, true);
                manager.WriteOp1331FlowResult(station, "1", 1, false);
            }
            Assert(SetHelper.siemens.Writes.Count == before, "其他工站不得写流向");
            SetHelper.siemens.Success = false;
            manager.WriteOp1331FlowResult("OP1331NGOut", "1", 3, true);
            Assert(Global.Constant.ListPLCMessage.Last.Contains("流向判定结果_1写2失败"), "PLC 写入失败应记录工位、值及失败状态");
            Console.WriteLine("PASS: OP1331 flow mapping, shared address, station isolation and failure logging.");
        }
    }
}
