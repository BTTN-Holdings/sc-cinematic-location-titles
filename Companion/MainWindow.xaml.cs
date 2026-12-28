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
    internal const string Caption="SC Cinematic Location Titles · v0.3.2";
    static readonly string SettingsFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SC Cinematic Location Titles","appearance.txt");
    static readonly Brush Green=TitleArt.Paint(116,220,184);
    readonly Overlay overlay=new();
    readonly DispatcherTimer scan=new(){ Interval=TimeSpan.FromSeconds(2) };
    CancellationTokenSource? connection;
    nint game,hwnd;
    bool ready;
    TitleOverrides titles;
    readonly LocationSearch search=new();
    Target? last;
    Target selected=Target.Samples[3];
    internal Place SelectedSample => titles.Apply(selected);
    string Face => TypefacePicker.SelectedItem as string ?? "Bahnschrift";
    readonly string appearance;
    bool ShadowOn => Shadows.IsChecked==true;
    bool AlignLeft => AlignmentPicker.SelectedIndex==1;
    bool Animate => Effects.IsChecked==true;

    public MainWindow() : this(new TitleOverrides(Path.Combine(Path.GetDirectoryName(SettingsFile)!,"titles.json"))) {}
    internal MainWindow(TitleOverrides preferences,string? appearanceFile=null)
    {
        appearance=appearanceFile ?? SettingsFile;
        titles=preferences;
        InitializeComponent();
        Title=Caption;
        MaxHeight=Math.Min(689,SystemParameters.WorkArea.Height);
        Scene.ImageSource=Sky.Create();
        var fonts=Fonts.SystemFontFamilies.Select(f=>f.Source).Distinct().OrderBy(s=>s).ToArray();
        TypefacePicker.ItemsSource=fonts;
        AlignmentPicker.ItemsSource=new[]{"Center","Left"};
        AlignmentPicker.SelectedIndex=0;
        string face="Bahnschrift";
        try
        {
            if (File.Exists(appearance) && File.ReadAllLines(appearance) is [var saved,var effects,.. var extra])
            {
                face=saved;
                Effects.IsChecked=effects!="off";
                Shadows.IsChecked=extra.FirstOrDefault()!="off";
                AlignmentPicker.SelectedIndex=extra.ElementAtOrDefault(1)=="left"?1:0;
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
        TypefacePicker.SelectedItem=fonts.Contains(face)?face:fonts.Contains("Bahnschrift")?"Bahnschrift":"Segoe UI";
        SourceInitialized+=(_,_)=>{
            hwnd=new WindowInteropHelper(this).Handle;
            int dark=1;
            Desktop.DwmSetWindowAttribute(hwnd,20,ref dark,4);
        };
        Deactivated+=(_,_)=>Reveal(false);
        scan.Tick+=(_,_)=>Detect();
        Loaded+=(_,_)=>{ Detect(); scan.Start(); };
        Closed+=(_,_)=>{
            ready=false;
            Reveal(false); Secret.Clear();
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
            Directory.CreateDirectory(Path.GetDirectoryName(appearance)!);
            File.WriteAllLines(appearance,[Face,Animate?"on":"off",ShadowOn?"on":"off",AlignLeft?"left":"center"]);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException)
        { Hint.Text="Appearance changes apply to this session only."; }
    }
    void Sample(object sender,RoutedEventArgs e)
    {
        SelectSample(Target.Samples[int.Parse((string)((Button)sender).Tag)]);
    }
    internal void SelectSample(Target value,double? still=null)
    {
        selected=value;
        Preview(false,still);
    }
    void EditTitles(object sender,RoutedEventArgs e)
    {
        titles=titles.Reload();
        var editor=new TitleEditor(titles,selected,last,Face,Animate,Scene.ImageSource,search,ShadowOn,AlignLeft) {Owner=this};
        editor.ShowDialog();
        if (editor.Result is { } saved) SelectSample(saved,2.6);
    }
    void GamePreview(object sender,RoutedEventArgs e) { Detect(); Preview(true); }
    void Preview(bool onGame,double? still=null)
    {
        var sample=SelectedSample;
        ShowGame.ToolTip=$"Play {sample.Name} over the visible game window";
        StageLabel.Text="PREVIEW";
        int selection=Array.FindIndex(Target.Samples,x=>x.NameKey==selected.NameKey);
        foreach(Button button in Samples.Children)
        {
            bool active=int.Parse((string)button.Tag)==selection;
            button.Background=active?TitleArt.Paint(48,41,68):TitleArt.Paint(28,30,38);
            button.BorderBrush=active?(Brush)FindResource("Purple"):TitleArt.Paint(52,54,64);
        }
        Stage.DropShadow=ShadowOn;
        Stage.AlignLeft=AlignLeft;
        ShadowText.Text=ShadowOn?"On":"Off";
        EffectsText.Text=Animate?"Automatic":"200 ms fade";
        NyxSub.Text=Animate?"Nyx · Sweep":"Nyx · Simple fade";
        StantonSub.Text=Animate?"Stanton · Fade":"Stanton · Simple fade";
        OrbituarySub.Text=Animate?"Pyro · Glitch":"Pyro · Simple fade";
        Stage.Play(sample,Face,Animate,true,still);
        if (onGame) overlay.Play(game,hwnd,sample,Face,Animate,ShadowOn,AlignLeft);
    }
    // Keep the PasswordBox and its selection in place during a momentary reveal.
    internal void Reveal(bool show)
    {
        show=show && Secret.IsEnabled && connection==null;
        ClearText.Text=show?Secret.Password:string.Empty;
        Secret.Opacity=show?0:1;
        Revealed.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        if (show) Revealed.ScrollToRightEnd();
    }
    void Mask(object sender,RoutedEventArgs e) => Reveal(false);
    void PressEye(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        Secret.Focus();
        if (Eye.CaptureMouse()) Reveal(true);
    }
    void ReleaseEye(object sender,MouseButtonEventArgs e)
    {
        e.Handled=true;
        Reveal(false);
        Eye.ReleaseMouseCapture();
    }
    void EyeKey(object sender,KeyEventArgs e)
    {
        if (e.Key!=Key.Space) return;
        if (!e.IsRepeat) Reveal(e.IsDown);
        e.Handled=true;
    }
    void SecretChanged(object sender,RoutedEventArgs e)
    {
        Reveal(false);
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
        overlay.Play(game,hwnd,place,Face,Animate,ShadowOn,AlignLeft);
    }
    async void Toggle(object sender,RoutedEventArgs e)
    {
        Reveal(false);
        if (connection!=null) { connection.Cancel(); return; }
        if (string.IsNullOrWhiteSpace(Secret.Password))
        {
            Hint.Text="Enter the passphrase from Star Citizen’s Game Telemetry settings.";
            Secret.Focus(); return;
        }
        titles=titles.Reload();
        using var current=new CancellationTokenSource();
        connection=current;
        Connect.Content="Cancel";
        Status.Text="Connecting…"; Status.Foreground=(Brush)FindResource("Purple");
        Eye.IsEnabled=Secret.IsEnabled=false;
        Hint.Text="Waiting for the first telemetry frame…";
        string message="Stream closed. Connect again when ready.";
        void Update(Action action)
        {
            Dispatcher.InvokeAsync(()=>{ if (ready && connection==current && !current.IsCancellationRequested) action(); });
        }
        try
        {
            var listening=Telemetry.Listen(Secret.Password.Trim(),()=>Update(Live),
                place=>Update(()=>Display(place)),current.Token,locations:search);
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
                Eye.IsEnabled=Secret.IsEnabled=true; Connect.Content="Connect";
                Status.Text="Disconnected"; Status.Foreground=(Brush)FindResource("Quiet");
                Hint.Text=current.IsCancellationRequested?"Read-only on this PC. Your passphrase is never saved.":message;
            }
        }
    }
}
