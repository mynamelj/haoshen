using Hal;
using MES.Comm;
using MES.Manager;
using PropertyChanged;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace MES.ViewModel
{
    [AddINotifyPropertyChangedInterface]
    public static class MonitorHelper
    {
        public static Siemens siemens = new Siemens();
    }
}