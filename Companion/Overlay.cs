using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cinematic;

internal static class Desktop
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Box { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct Point { public int X,Y; }
    [DllImport("user32.dll")] static extern bool GetClientRect(nint window,out Box box);
    [DllImport("user32.dll")] static extern bool ClientToScreen(nint window,ref Point point);
    [DllImport("user32.dll")] static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(nint window,nint after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] internal static extern nint GetStyle(nint window,int key);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] internal static extern nint SetStyle(nint window,int key,nint value);
    [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(nint window,int key,ref int value,int size);
    internal static nint Locate()
    {
        foreach (var process in Process.GetProcessesByName("StarCitizen"))
        {
            using (process)
            {
                try { if (process.MainWindowHandle != 0) return process.MainWindowHandle; }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        return 0;
    }

    internal static bool Area(nint game,out Box target)
    {
        target = default;
        var pt = new Point();
        if (game == 0 || !IsWindowVisible(game) || IsIconic(game) ||
            !GetClientRect(game,out var client) || !ClientToScreen(game,ref pt)) return false;
        int w=client.Right, h=client.Bottom;
        if (w<200 || h<120) return false;
        // Position a small layered surface, in physical client pixels, around the lower third.
        target = new Box { Left=pt.X+w/10, Top=pt.Y+h*57/100, Right=pt.X+w*9/10, Bottom=pt.Y+h*85/100 };
        return true;
    }
}

internal sealed class Overlay : Window
{
    internal const int ExFlags = 0x08000000 | 0x00000080 | 0x00000020 | 0x00080000;
    readonly TitleArt title = new();
    readonly DispatcherTimer follow = new() {Interval=TimeSpan.FromMilliseconds(50)};
    nint hwnd, game, companion;
    Desktop.Box last;

    internal Overlay()
    {
        AllowsTransparency=true; WindowStyle=WindowStyle.None; Background=Brushes.Transparent;
        ShowInTaskbar=false; ShowActivated=false; Topmost=true; Focusable=false;
        IsHitTestVisible=false; ResizeMode=ResizeMode.NoResize;
        Width=1; Height=1;
        Content=title;
        SourceInitialized += (_,_) => {
            hwnd=new WindowInteropHelper(this).Handle;
            Desktop.SetStyle(hwnd,-20,Desktop.GetStyle(hwnd,-20) | ExFlags);
            HwndSource.FromHwnd(hwnd).AddHook(HandleMessage);
        };
        title.Finished += Stop;
        follow.Tick += (_,_) => Align();
    }

    static nint HandleMessage(nint hwnd,int message,nint w,nint l,ref bool handled)
    {
        if (message==0x84) { handled=true; return -1; } // HTTRANSPARENT
        if (message==0x21) { handled=true; return 3; } // MA_NOACTIVATE
        return 0;
    }
    internal void Stop()
    {
        follow.Stop(); title.Stop();
        if (IsVisible) Hide();
    }
    internal void Play(nint target,nint settings,Place place,string font,bool effects,bool shadow=true,bool left=false)
    {
        Stop();
        if (target == 0) return;
        game=target; companion=settings;
        title.DropShadow=shadow;
        title.AlignLeft=left;
        title.Play(place,font,effects);
        Align(); follow.Start();
    }
    void Align()
    {
        var active=Desktop.GetForegroundWindow();
        if ((active!=game && active!=companion) || !Desktop.Area(game,out var box))
        {
            if (IsVisible) Hide();
            return;
        }
        if (IsVisible && last.Equals(box)) return;
        if (!IsVisible) Show();
        Desktop.SetWindowPos(hwnd,-1,box.Left,box.Top,box.Right-box.Left,box.Bottom-box.Top,0x10);
        last=box;
    }
}
