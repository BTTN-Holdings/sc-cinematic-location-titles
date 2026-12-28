using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Cinematic;

internal partial class TitleEditor : Window
{
    readonly TitleOverrides titles;
    readonly string face;
    readonly bool effects;
    readonly Target? last;
    readonly List<(Target target,TitleKey key)> options=[];
    bool loading=true, reset;
    Target target;
    TitleKey key;
    internal Target? Result { get; private set; }

    internal TitleEditor(TitleOverrides store,Target selected,Target? detected,string font,bool animate,ImageSource sky)
    {
        titles=store; face=font; effects=animate; last=detected;
        target=selected;
        key=titles.Find(selected)?.Key ?? selected.Preferred;
        InitializeComponent();
        MaxHeight=Math.Min(Height,SystemParameters.WorkArea.Height);
        SkyPlate.ImageSource=sky;
        SourceInitialized+=(_,_)=>{
            int dark=1;
            Desktop.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);
        };
        Closed+=(_,_)=>Art.Stop();
        Kind.ItemsSource=new[]{"Name","Record ID"};
        Kind.SelectedIndex=0;
        void Option(string label, Target t,TitleKey k)
        {
            options.Add((t,k));
            Locations.Items.Add(label);
        }
        if (last!=null) Option($"Last detected   ·   {last.Name}   /   {last.System}",last,titles.Find(last)?.Key ?? last.Preferred);
        foreach(var t in Target.Samples)
            Option($"Preview   ·   {t.Name}   /   {t.System}",t,t.NameKey);
        foreach (var k in titles.Keys.OrderBy(k=>k.Value))
            if (!options.Any(o=>o.key==k)) Option($"Saved   ·   {k.Value}   /   {k.System}",Target.FromKey(k),k);
        int index=options.FindIndex(o=>o.target==selected);
        if (index<0) index=options.FindIndex(o=>o.key==key);
        if (index<0) {index=options.Count; Option($"Selected   ·   {target.Name}   /   {target.System}",target,key);}
        loading=false;
        Locations.SelectedIndex=index;
    }

    void Choose(object sender,RoutedEventArgs e)
    {
        if (loading || Locations.SelectedIndex<0) return;
        Manual.Visibility=Visibility.Collapsed;
        Height=580;
        (target,key)=options[Locations.SelectedIndex];
        Detail.Text=$"{target.System}   ·   {(key.ById?"Record ID":"Name")}   ·   {key.Value}";
        if (!key.ById && target.Id.Length>0) Detail.Text+="   ·   ID  "+target.Id;
        Detail.ToolTip=Detail.Text;
        Populate(titles.Apply(target));
    }

    void Add(object sender,RoutedEventArgs e)
    {
        loading=true;
        Locations.SelectedIndex=-1;
        Manual.Visibility=Visibility.Visible;
        Height=662;
        SystemBox.Text=target.System;
        Kind.SelectedIndex=0;
        ValueBox.Clear();
        loading=false;
        IdentityChanged(sender,e);
        ValueBox.Focus();
    }

    void IdentityChanged(object sender,RoutedEventArgs e)
    {
        if (loading) return;
        key=TitleKey.Create(SystemBox.Text,Kind.SelectedIndex==1,ValueBox.Text);
        target=Target.FromKey(key);
        Detail.Text=key.ById?"Use the exact record ID. This takes priority over a name in the same system.":
            "Matches this whole name in the selected system. Capitalization is ignored.";
        Detail.ToolTip=Detail.Text;
        Populate(titles.Apply(target));
    }

    void Populate(Place place)
    {
        loading=true;
        TitleBox.Text=place.Name.ToUpperInvariant();
        SubtitleBox.Text=place.Subtitle;
        loading=false;
        DraftChanged(this,new RoutedEventArgs());
    }

    Place Draft => target.Default with { Name=TitleBox.Text.Trim().ToUpperInvariant(), Context=SubtitleBox.Text.Trim().ToUpperInvariant() };
    void DraftChanged(object sender,RoutedEventArgs e)
    {
        if (loading) return;
        reset=false;
        SaveButton.Content="Save title";
        bool valid=key.System.Length>0 && key.Value.Length>0 && !string.IsNullOrWhiteSpace(TitleBox.Text);
        SaveButton.IsEnabled=valid && !titles.Unreadable;
        Reset.IsEnabled=titles.Keys.Contains(key);
        Replay.IsEnabled=valid;
        Feedback.Text=titles.Unreadable?"Could not read titles.json. Your saved file will be left untouched.":
            "Titles appear in uppercase. Leave the subtitle blank to hide it.";
        Art.Play(Draft,face,effects,true,2.6);
    }
    void Defaults(object sender,RoutedEventArgs e)
    {
        Populate(target.Default);
        reset=true;
        SaveButton.Content="Save reset";
        Feedback.Text="Save to remove this rule and use the default from live telemetry or the preview.";
    }
    void Play(object sender,RoutedEventArgs e)=>Art.Play(Draft,face,effects,true);
    void Save(object sender,RoutedEventArgs e)
    {
        try
        {
            titles.Save(key,TitleBox.Text,SubtitleBox.Text,reset);
            Result=target;
            if (IsVisible) DialogResult=true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
        { Feedback.Text="Could not save the title. Check the location and local file permissions."; }
    }
}
