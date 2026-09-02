using MES.Manager;
using Settings;
using System.Configuration;
using System.Data;
using System.Diagnostics;
using System.Windows;

namespace MES
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        public App()
        {
            string name = Environment.MachineName;
            string processName = Process.GetCurrentProcess().ProcessName;

            if (name != "CSMES-PC-0100M6" && name != "CSMES-PC-0100M5")
            {
                if (Process.GetProcessesByName(processName).Length > 1)
                {
                    Environment.Exit(0);
                    return;
                }
            }
            else
            {
                if (Process.GetProcessesByName(processName).Length > 2)
                {
                    Environment.Exit(0);
                    return;
                }
            }

            // Subscribe to global unhandled exception events
            AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
            {
                GlobalExceptionHandler.HandleException((Exception)args.ExceptionObject);
            };

            Application.Current.DispatcherUnhandledException += (sender, args) =>
            {
                GlobalExceptionHandler.HandleException(args.Exception);
                args.Handled = true;
            };

            // Optional - for handling task scheduler unobserved task exceptions
            TaskScheduler.UnobservedTaskException += (sender, args) =>
            {
                GlobalExceptionHandler.HandleException(args.Exception);
                args.SetObserved();
            };
        }

        public class GlobalExceptionHandler
        {
            public static void HandleException(Exception ex)
            {
                // Log the exception details
                //NLogModule.GetInstance().Error(new LogMsg(DateTime.Now, true, "Error 0001", ex.Message, "全局异常处理", ex));

                MessageBox.Show($"{ex}", "全局异常处理", MessageBoxButton.OK);

                // Additional error handling logic can be added here
            }
        }
    }

}
