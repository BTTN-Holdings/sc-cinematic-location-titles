using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Navigation;
using System.Diagnostics;

namespace Cinematic;

internal partial class TitleEditor : Window
{
    readonly TitleOverrides titles;
    readonly string face;
    readonly bool effects;
    readonly Target? last;
    readonly LocationSearch search;
    bool loading=true, reset;
    Target target;
    TitleKey key;
    internal Target? Result { get; private set; }

    internal TitleEditor(TitleOverrides store,Target selected,Target? detected,string font,bool animate,ImageSource sky,
        LocationSearch? session=null,bool shadow=true,bool left=false)
    {
        titles=store; face=font; effects=animate; last=detected;
        target=selected;
        key=titles.Find(selected)?.Key ?? selected.Preferred;
        InitializeComponent();
        search=session ?? new LocationSearch();
        Art.DropShadow=shadow;
        Art.AlignLeft=left;
        MaxHeight=SystemParameters.WorkArea.Height;
        SkyPlate.ImageSource=sky;
        SourceInitialized+=(_,_)=>{
            int dark=1;
            Desktop.DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,20,ref dark,4);
        };
        Closed+=(_,_)=>Art.Stop();
        Kind.ItemsSource=new[]{"Name","Record ID"};
        Kind.SelectedIndex=0;
        if (last!=null)
        {
            LastLabel.Text=last.Default.Name+" · "+last.System;
            UseLast.Visibility=Visibility.Visible;
            UseLast.ToolTip=LastLabel.Text;
        }
        RefreshList(key);
    }

    void RefreshList(TitleKey preferred)
    {
        loading=true;
        var rows=titles.Rules.OrderBy(r=>r.Key.System).ThenBy(r=>r.Key.Value).ToArray();
        Saved.ItemsSource=rows;
        SavedLabel.Text=$"Overrides ({rows.Length})";
        Empty.Visibility=rows.Length==0 ? Visibility.Visible : Visibility.Collapsed;
        Restore.Visibility=titles.Keys.Contains(TitleRule.Supervisor.Key) ? Visibility.Collapsed : Visibility.Visible;
        loading=false;
        if (rows.Length==0) Add(this,new RoutedEventArgs());
        else
        {
            Saved.SelectedItem=rows.FirstOrDefault(r=>r.Key==preferred) ?? rows[0];
            Saved.ScrollIntoView(Saved.SelectedItem);
        }
    }

    void Choose(object sender,RoutedEventArgs e)
    {
        if (loading || Saved.SelectedItem is not TitleRule rule) return;
        key=rule.Key;
        target=last!=null && titles.Find(last)?.Key==key ? last : Target.FromKey(key);
        Heading.Text="Edit override";
        Manual.Visibility=Visibility.Collapsed;
        SearchPanel.Visibility=Visibility.Collapsed;
        PreviewPane.Height=213;
        Detail.Text=rule.Selector;
        Detail.ToolTip=Detail.Text;
        Populate(titles.Apply(target));
    }

    void RestoreSupervisor(object sender,RoutedEventArgs e)
    {
        Add(sender,e);
        Pick(new Suggestion("Pyro",Target.Pyam,false,"Preview"));
        TitleBox.Text=TitleRule.Supervisor.Title;
        SubtitleBox.Text=TitleRule.Supervisor.Subtitle;
        Feedback.Text="Save to restore the original Supervisor Station override.";
    }

    void UseDetected(object sender,RoutedEventArgs e)
    {
        if (last==null) return;
        if (titles.Find(last) is { } existing)
        {
            Saved.SelectedItem=existing;
            Saved.ScrollIntoView(existing);
            return;
        }
        Add(sender,e);
        string name=last.ObservedName.Length>0?last.ObservedName:last.Name;
        Pick(new Suggestion(last.System,last.Id.Length>0?last.Id:name,last.Id.Length>0,"Telemetry",name));
        target=last;
        Populate(last.Default);
    }

    void Add(object sender,RoutedEventArgs e)
    {
        loading=true;
        Saved.SelectedIndex=-1;
        Heading.Text="Add override";
        Manual.Visibility=Visibility.Visible;
        PreviewPane.Height=149;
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
        Detail.Text="Starmap UUIDs aren’t verified telemetry IDs.";
        Detail.ToolTip=Detail.Text;
        Populate(titles.Apply(target));
        ShowMatches();
    }

    void StartSearch(object sender,KeyboardFocusChangedEventArgs e) => ShowMatches();
    void CloseSearch(object sender,KeyboardFocusChangedEventArgs e) => SearchPanel.Visibility=Visibility.Collapsed;
    void ShowMatches()
    {
        if (loading || Manual.Visibility!=Visibility.Visible) return;
        var rows=search.Find(ValueBox.Text,SystemBox.Text,Kind.SelectedIndex==1,titles.Keys);
        Matches.ItemsSource=rows;
        SearchPanel.Visibility=rows.Length==0?Visibility.Collapsed:Visibility.Visible;
        if (rows.Length>0) Matches.ScrollIntoView(rows[0]);
    }
    void PickClick(object sender,MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem {DataContext:Suggestion row}) { e.Handled=true; Pick(row); }
    }
    internal void Pick(Suggestion row)
    {
        loading=true;
        SystemBox.Text=row.System;
        Kind.SelectedIndex=row.ById?1:0;
        ValueBox.Text=row.Value;
        ValueBox.CaretIndex=ValueBox.Text.Length;
        loading=false;
        IdentityChanged(this,new RoutedEventArgs());
        if (row.Source=="Telemetry" && row.ById && row.Related.Length>0 && target.Default.Name==key.Value)
        {
            var fallback=Target.FromKey(TitleKey.Create(row.System,false,row.Related));
            target=target with {Default=fallback.Default};
            Populate(titles.Apply(target));
        }
        SearchPanel.Visibility=Visibility.Collapsed;
        TitleBox.Focus();
        TitleBox.SelectAll();
    }
    void SearchKey(object sender,KeyEventArgs e)
    {
        if (e.Key==Key.Down && SearchPanel.Visibility!=Visibility.Visible) ShowMatches();
        if (SearchPanel.Visibility!=Visibility.Visible) return;
        if (e.Key==Key.Escape) SearchPanel.Visibility=Visibility.Collapsed;
        else if (e.Key is Key.Down or Key.Up)
        {
            Matches.SelectedIndex=Math.Clamp(Matches.SelectedIndex+(e.Key==Key.Down?1:-1),0,Matches.Items.Count-1);
            Matches.ScrollIntoView(Matches.SelectedItem);
        }
        else if (e.Key==Key.Enter && Matches.SelectedItem is Suggestion row) Pick(row);
        else return;
        e.Handled=true;
    }
    void OpenReference(object sender,RequestNavigateEventArgs e)
    {
        e.Handled=true;
        try { Process.Start(new ProcessStartInfo(Reference.NavigateUri.AbsoluteUri){UseShellExecute=true}); }
        catch(Exception ex) when(ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { Feedback.Text="Open https://api.star-citizen.wiki/locations in your browser."; }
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
        SaveButton.Content="Save";
        Reset.Content="Remove";
        bool valid=key.System.Length>0 && key.Value.Length>0 && !string.IsNullOrWhiteSpace(TitleBox.Text);
        SaveButton.IsEnabled=valid && !titles.Unreadable;
        Reset.IsEnabled=titles.Keys.Contains(key) && !titles.Unreadable;
        Replay.IsEnabled=valid;
        Feedback.Text=titles.Unreadable?"Could not read titles.json. Your saved file will be left untouched.":
            "Titles appear in uppercase. Leave the subtitle blank to hide it.";
        Art.Play(Draft,face,effects,true,2.6);
    }
    void Defaults(object sender,RoutedEventArgs e)
    {
        if (reset) { Populate(titles.Apply(target)); return; }
        SearchPanel.Visibility=Visibility.Collapsed;
        var fallback=titles.Find(target,key);
        Populate(fallback==null?target.Default:target.Default with {Name=fallback.Title,Context=fallback.Subtitle});
        reset=true;
        Reset.Content="Cancel removal";
        SaveButton.Content="Confirm removal";
        Feedback.Text="Preview after removal. Confirm to delete only this override.";
    }
    void Play(object sender,RoutedEventArgs e)
    {
        SearchPanel.Visibility=Visibility.Collapsed;
        Art.Play(Draft,face,effects,true);
    }
    void Save(object sender,RoutedEventArgs e)
    {
        try
        {
            titles.Save(key,TitleBox.Text,SubtitleBox.Text,reset);
            Result=target;
            bool removed=reset;
            RefreshList(key);
            Feedback.Text=removed?"Override removed.":"Override saved on this PC.";
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
        { Feedback.Text="Could not save the title. Check the location and local file permissions."; }
    }
}
