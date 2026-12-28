using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cinematic;

public partial class MainWindow : Window
{
    internal const string Caption="SC Cinematic Location Titles · v0.3";
    static readonly string SettingsFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SC Cinematic Location Titles","appearance.txt");
    static readonly Brush Green=TitleArt.Paint(116,220,184);
    readonly Overlay overlay=new();
    readonly DispatcherTimer scan=new(){ Interval=TimeSpan.FromSeconds(2) };
    CancellationTokenSource? connection;
    nint game,hwnd;
    bool ready;
    readonly TitleOverrides titles;
    Target? last;
    Target selected=Target.Samples[3];
    internal Place SelectedSample => titles.Apply(selected);
    string Face => TypefacePicker.SelectedItem as string ?? "Bahnschrift";
    bool Animate => Effects.IsChecked==true;

    public MainWindow() : this(new TitleOverrides(Path.Combine(Path.GetDirectoryName(SettingsFile)!,"titles.json"))) {}
    internal MainWindow(TitleOverrides preferences)
    {
        titles=preferences;
        InitializeComponent();
        Title=Caption;
        MaxHeight=Math.Min(689,SystemParameters.WorkArea.Height);
        Scene.ImageSource=Sky.Create();
        var fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().OrderBy(s=>s).ToArray();
        TypefacePicker.ItemsSource=fonts;
        string face="Bahnschrift";
        try
        {
            if (File.Exists(SettingsFile) && File.ReadAllLines(SettingsFile) is [var saved,var effects])
            {
                face=saved;
                Effects.IsChecked=effects!="off";
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
        TypefacePicker.SelectedItem=fonts.Contains(face)?face:fonts.Contains("Bahnschrift")?"Bahnschrift":"Segoe UI";
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            int dark=1;
            Desktop.DwmSetWindowAttribute(hwnd,20,ref dark,4);
        };
        scan.Tick+=(_,_)=>Detect();
        Loaded+=(_,_)=>{ Detect(); scan.Start(); };
        Closed+=(_,_)=>{
            ready=false;
            connection?.Cancel();
            scan.Stop(); Stage.Stop(); overlay.Stop(); overlay.Close();
        };
        ready=true;
        Preview(false,2.5);
    }

    void Detect()
    {
        game=Desktop.Locate();
        bool visible=Desktop.Area(game,out _);
        GameLabel.Text=visible?"Game window found":game!=0?"Game minimized":"Game not found";
        GameDot.Fill=visible?Green:(Brush)FindResource("Quiet");
        ShowGame.IsEnabled=visible;
    }
    void Change(object sender,RoutedEventArgs e)
    {
        if (!ready) return;
        Preview(false);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllLines(SettingsFile,[Face,Animate?"on":"off"]);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        { Hint.Text="Appearance changes apply to this session only."; }
    }
    void Sample(object sender,RoutedEventArgs e)
    {
        selected=Target.Samples[int.Parse((string)((Button)sender).Tag)];
        Preview(false);
    }
    void EditTitles(object sender,RoutedEventArgs e)
    {
        var editor=new TitleEditor(titles,selected,last,Face,Animate,Scene.ImageSource) {Owner=this};
        if (editor.ShowDialog()==true)
        {
            selected=editor.Result!;
            Preview(false,2.6);
        }
    }
    void GamePreview(object sender,RoutedEventArgs e) { Detect(); Preview(true); }
    void Preview(bool onGame,double? still=null)
    {
        var sample=SelectedSample;
        ShowGame.ToolTip=$"Play {sample.Name} over the visible game window";
        StageLabel.Text="PREVIEW";
        int selection=Array.FindIndex(Target.Samples,x=>x.NameKey==selected.NameKey);
        Button[] buttons=[Nyx,Stanton,Pyro,Orbituary,Supervisor];
        for(int i=0;i<buttons.Length;i++)
        {
            buttons[i].Background=i==selection?TitleArt.Paint(48,41,68):TitleArt.Paint(28,30,38);
            buttons[i].BorderBrush=i==selection?(Brush)FindResource("Purple"):TitleArt.Paint(52,54,64);
        }
        EffectsText.Text=Animate?"Automatic by system":"Static for 4 seconds";
        NyxSub.Text=Animate?"Nyx · Sweep":"Nyx · Static";
        StantonSub.Text=Animate?"Stanton · Fade":"Stanton · Static";
        OrbituarySub.Text=SupervisorSub.Text=PyroSub.Text=Animate?"Pyro · Glitch":"Pyro · Static";
        Stage.Play(sample,Face,Animate,true,still);
        if (onGame) overlay.Play(game,hwnd,sample,Face,Animate);
    }
    void SecretChanged(object sender,RoutedEventArgs e)
    {
        using var masked=Secret.SecurePassword;
        Placeholder.Visibility=masked.Length==0 ? Visibility.Visible:Visibility.Hidden;
    }
    void SecretKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Enter && connection==null) Toggle(sender,e);
    }
    void Live()
    {
        Status.Text="Connected"; Status.Foreground=Green;
        Hint.Text="Listening for location changes on this PC.";
        Connect.Content="Disconnect";
    }
    internal void Display(Target target)
    {
        last=selected=target;
        var place=titles.Apply(target);
        var original=target.Default;
        Location.Text=original.Name+(original.Context.Length>0?"  ·  "+original.Context:"");
        Location.ToolTip=Location.Text;
        When.Text=DateTime.Now.ToString("HH:mm:ss.fff");
        Preview(false);
        StageLabel.Text="LAST ARRIVAL";
        if (game==0) Detect();
        overlay.Play(game,hwnd,place,Face,Animate);
    }
    async void Toggle(object sender,RoutedEventArgs e)
    {
        if (connection!=null) { connection.Cancel(); return; }
        if (string.IsNullOrWhiteSpace(Secret.Password))
        {
            Hint.Text="Enter the passphrase from Star Citizen’s Game Telemetry settings.";
            Secret.Focus(); return;
        }
        using var current=new CancellationTokenSource();
        connection=current;
        Connect.Content="Cancel";
        Status.Text="Connecting…"; Status.Foreground=(Brush)FindResource("Purple");
        Secret.IsEnabled=false;
        Hint.Text="Waiting for the first telemetry frame…";
        string message="Stream closed. Connect again when ready.";
        void Update(Action action)
        {
            Dispatcher.InvokeAsync(()=>{ if (ready && connection==current && !current.IsCancellationRequested) action(); });
        }
        try
        {
            var listening=Telemetry.Listen(Secret.Password.Trim(),()=>Update(Live),
                place=>Update(()=>Display(place)),current.Token);
            Secret.Clear();
            await listening;
        }
        catch(Exception ex) { message=Telemetry.Explain(ex); }
        finally
        {
            connection=null;
            if (ready)
            {
                overlay.Stop();
                Secret.IsEnabled=true; Connect.Content="Connect";
                Status.Text="Disconnected"; Status.Foreground=(Brush)FindResource("Quiet");
                Hint.Text=current.IsCancellationRequested?"Read-only on this PC. Your passphrase is never saved.":message;
            }
        }
    }
}
