using System.Windows;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Cinematic;

public partial class App : Application
{
    // Allow an older connected build to keep streaming until the player switches over.
    readonly Mutex instance = new(false, @"Local\SC.Cinematic.LocationTitles.v0.3.2");
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint hwnd,int command);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool quiet=e.Args.Contains("--quiet");
        bool first;
        try { first=instance.WaitOne(0); }
        catch (AbandonedMutexException) { first=true; }
        if (!first)
        {
            if (!quiet)
            {
                using var me=Process.GetCurrentProcess();
                foreach (var other in Process.GetProcessesByName(me.ProcessName))
                {
                    using (other)
                    {
                        if (other.Id!=me.Id && other.SessionId==me.SessionId &&
                            other.MainWindowTitle==Cinematic.MainWindow.Caption && other.MainWindowHandle!=0)
                            ShowWindowAsync(other.MainWindowHandle,4);
                    }
                }
            }
            Shutdown();
            return;
        }
        Exit+=(_,_)=>{ instance.ReleaseMutex(); instance.Dispose(); };
        var window=new MainWindow();
        MainWindow=window;
        if (quiet)
        {
            window.ShowActivated=false;
            window.WindowState=WindowState.Minimized;
        }
        window.Show();
    }
}
