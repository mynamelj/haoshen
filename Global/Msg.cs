using PropertyChanged;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media;

namespace Global
{
    [AddINotifyPropertyChangedInterface]
    public class Msg
    {
        public DateTime DTNow { get; set; } = DateTime.Now;
        public string Info { get; set; }

        public Brush FailBrush { get; set; } = Brushes.Black;

    }
}
