using System;
using System.Collections.Concurrent;

namespace Global
{
    public static class Constant
    {
        public static ConcurrentQueue<Msg> ListPLCMessage { get; set; } = new ConcurrentQueue<Msg>();
        public static ConcurrentQueue<Msg> ListMesMessage { get; set; } = new ConcurrentQueue<Msg>();
        public static ConcurrentQueue<Msg> ListScanMessage { get; set; } = new ConcurrentQueue<Msg>();
        public static ConcurrentQueue<Msg> ListOEEMessage { get; set; } = new ConcurrentQueue<Msg>();
        public static ConcurrentQueue<Msg> ListOtherMessage { get; set; } = new ConcurrentQueue<Msg>();
    }
}
