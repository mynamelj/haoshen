using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Hal
{
    /// <summary>
    /// 设备的异常事件拓展
    /// </summary>
    public class HardWareException : Exception
    {
        public Exception exception;
        public HardWareException(string _exception)
        {
            exception = new Exception(_exception);
        }

    }

    public class Hardware
    {

        public Encoding encoding = Encoding.ASCII;

        /// <summary>
        /// 硬件的通信方式 TCP还是串口
        /// </summary>
        public HardWareType HareWareType
        {
            get;
        }

        internal IDevice Conmunicate;

        public Hardware(HardWareType HardWareType)
        {
            HareWareType = HardWareType;
        }

        /// <summary>
        /// TCP类型初始化
        /// </summary>
        /// <param name="strIP"></param>
        /// <param name="port"></param>
        /// <returns></returns>
        public bool SetPara(string strIP, int port)
        {
            if (HareWareType == HardWareType.TCP)
            {
                Conmunicate = new TCPDevice(strIP, port);
            }
            return true;
        }

        /// <summary>
        /// 串口类型的初始化
        /// </summary>
        /// <param name="_port"></param>
        /// <param name="_baudRate"></param>
        /// <param name="_parity"></param>
        /// <param name="_dataBits"></param>
        /// <param name="_stopBits"></param>
        /// <returns></returns>
        public bool SetPara(int _port, int _baudRate, Parity _parity, int _dataBits, StopBits _stopBits)
        {
            if (HareWareType == HardWareType.RTU)
            {
                Conmunicate = new ComDevice(_port, _baudRate, _parity, _dataBits, _stopBits);
                return true;
            }
            return false;
        }

        public int Write(byte[] byteData, int length = -1)
        {
            return Conmunicate.Write(byteData, length);
        }

        public int Read(ref byte[] byteData, int length = -1)
        {
            return Conmunicate.Read(ref byteData, length);
        }

        public void Close()
        {
            Conmunicate.Close();
        }

        public bool Connect()
        {
            return Conmunicate.Connect();
        }

        public bool IsConn
        {
            get { return Conmunicate.IsConnect(); }
        }

        public void DiscardBuff()
        {
            Conmunicate.DiscardBuff();
        }
    }
}
