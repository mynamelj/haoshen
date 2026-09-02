using PropertyChanged;

namespace Settings
{
    [AddINotifyPropertyChangedInterface]
    public class ProductType
    {
        /// <summary>
        /// 产品型号ID 对应PLC中产品型号
        /// </summary>
        public int ProductID { get; set; }
        /// <summary>
        /// 产品型号名称
        /// </summary>
        public string ProductName { get; set; }
    }
}
