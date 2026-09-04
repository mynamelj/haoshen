using Newtonsoft.Json;
using PropertyChanged;
using System;
using System.Collections.ObjectModel;

namespace Settings
{
    [Serializable]
    [AddINotifyPropertyChangedInterface]
    public class QrCodeQualityConfig
    {
        /// <summary>
        /// 所有的质量等级
        /// </summary>
        [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
        public ObservableCollection<string> GradeList { get; set; } = new ObservableCollection<string>();

        /// <summary>
        /// 保存/当前选择的质量等级
        /// </summary>
        public string CurrentGrade { get; set; } = "C";
    }
}
