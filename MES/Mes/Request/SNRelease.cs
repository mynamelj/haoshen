using MES.Manager;

namespace Mes.Request
{
    public class SNReleaseModel : BaseModel
    {
        /// <summary>
        /// 通讯事件名称
        /// </summary>
        public string EventID { get; set; } = "SN_RELEASE";

        /// <summary>
        ///
        /// </summary>
        public string Token { get; set; }

        /// <summary>
        /// 固资SN
        /// </summary>
        public string FixSN { get; set; }

        /// <summary>
        /// 扫码编号
        /// </summary>
        public string SN { get; set; }

        /// <summary>
        /// 托盘码
        /// </summary>
        public string CarrierID { get; set; }
    }

    public static class SNReleaseModelModelHelper
    {
        public static SNReleaseModel SNReleaseModel(this string SN, int number, string CarrierID)
        {
            SNReleaseModel model = new SNReleaseModel()
            {
                Line = SetHelper.MesSetting.ListGroup[number].Line,
                MachineID = SetHelper.MesSetting.ListGroup[number].MachineID,
                StationID = SetHelper.MesSetting.ListGroup[number].StationID,
                FixSN = SetHelper.MesSetting.ListGroup[number].FixSN,
                Token = SetHelper.MesSetting.ListGroup[number].Token,
                OPID = "",
                SN = SN,
                CarrierID = CarrierID
            };
            return model;
        }
    }
}