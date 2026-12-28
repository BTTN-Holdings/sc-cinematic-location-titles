using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Cinematic;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;
using Sc.Game.Telemetry.V1;

internal static class Checks
{
    static void Require(bool test,string name)
    {
        if (!test) throw new InvalidOperationException("Failed: "+name);
        Console.WriteLine("PASS  "+name);
    }

    static TelemetryStreamResponse Frame(ulong number, params (string,string)[] names)
    {
        var location=new ActorLocation();
        foreach(var (key,label) in names) location.Hierarchy.Add(new LocationName{ Id=key, DisplayName=label });
        return new() { Header=new FrameHeader{ Sequence=number },
            Actor=new ActorFrame { State=new ActorState{ Location=location } } };
    }
    static readonly (string,string) SystemNyx=("system_nyx","Nyx"), Parent=("body_1","Delamar"),
        City=("port_5","Levski");
    static readonly (string,string) Pyro=("system_pyro","Pyro"), Bloom=("pyro_3","Bloom"),
        Orbit=("port_3","Orbituary"), Pyam=("asteroid_4","PYAM-SUPVISR-3-4");

    static void SystemGaps()
    {
        var root=("system_pyro","Pyro System");
        var tracker=new ArrivalTracker();
        Place? Read(ulong n,params (string,string)[] path) =>
            tracker.Read(Frame(n,path),TimeSpan.FromMilliseconds(n*50));
        Require(Read(1,root)==null,"connecting in Pyro System stays quiet");
        Require(Read(2,SystemNyx)==null && Read(3,("sys_Stanton","Stanton System"))==null &&
            Read(4,("unknown","Système inconnu"))==null,"unnamed travel across any system stays quiet");
        Require(Read(5,root,("blank","  "))==null && Read(6,root,("",""),("unknown",""))==null,
            "empty descendants never promote a system");
        Require(Read(7,root,("alias","Pyro"))==null && Read(8,Pyro,("alias","PYRO SYSTEM"))==null &&
            Read(9,root,("SYSTEM_PYRO","Пайро"))==null,"duplicate system labels and record IDs are context only");
        Require(Read(10,root,Bloom,Orbit)==Place.Orbituary,"first station after system-only start");
        Require(Read(11,root)==null && Read(12,root,("unknown",""))==null &&
            Read(160,root,Bloom,Orbit)==null,"system-only gap preserves last ID beyond six-second guard");
        Require(Read(161,root)==null && Read(162,root,Pyam)?.Name==Target.Pyam,
            "system-only gap does not defer a new station");
        var travel=Frame(163,root,("Pyro_1","Pyro I"));
        travel.Vehicle=new VehicleFrame{State=new VehicleState{QuantumTravel=new VehicleQuantumTravel{
            State=QuantumTravelState.Traveling }}};
        Require(tracker.Read(travel,TimeSpan.FromSeconds(8.15))==new Place("Pyro I","Pyro System",Motion.Glitch),
            "named planet triggers during quantum with system context and style");
        Require(Read(164,root,Bloom,("moon","Pyro III-a"))==new Place("Pyro III-a","Bloom  ·  Pyro System",Motion.Glitch),
            "named moon retains parent and system");
        Require(Read(165,SystemNyx)==null && Read(166,SystemNyx,Parent,City)==Place.Samples[0],
            "Nyx root stays quiet before immediate Levski arrival");
    }

    static void PyroTriggers()
    {
        var titles=new TitleOverrides(Path.Combine("previews",Guid.NewGuid()+".json"));
        Place? First((string,string) node)
        {
            var first=new ArrivalTracker();
            return first.Read(Frame(1,Pyro,node),TimeSpan.Zero)!=null ? titles.Apply(first.LastArrival!) : null;
        }
        Require(First(Orbit)==Place.Orbituary && First(("station","Orbiturary"))==Place.Orbituary,
            "both spellings resolve to Orbituary on connection");
        Require(First(("Starmap_Pyro_Orbiturary_Station",""))==Place.Orbituary &&
            First(("Pyro3_Orbituary","Localised"))==Place.Orbituary,"Orbituary record fallback");
        Require(First(Pyam) is {Name:"SUPERVISOR STATION 3-4",Subtitle:"PYROTECHNIC AMALGAMATED · PYRO",Style:Motion.Glitch},
            "PYAM exact title and all-caps subtitle");
        Require(First(("loc_PYAM_SUPVISR_03_04_station",""))==Place.Supervisor &&
            First(("asteroid","pyam–supvisr–3–4"))==Place.Supervisor &&
            First(("Pyro.PYAM_SUPERVISOR_3_4","Localised"))==Place.Supervisor,
            "PYAM record fallback and separator variants");
        Require(First(("port","PYAM-SUPVISR-3-40"))?.Name=="PYAM-SUPVISR-3-40" &&
            First(("port","PYAM-SUPVISR-3-5"))?.Name=="PYAM-SUPVISR-3-5" &&
            First(("unrelated","Ruin Station"))?.Name=="Ruin Station","no adjacent station override");
        var tracker=new ArrivalTracker();
        Place? Read(ulong n, params (string,string)[] path)=>tracker.Read(Frame(n,path),TimeSpan.FromMilliseconds(n*50));
        Require(Read(1,Pyro,Bloom,Orbit,("inside","Orbituary Clinic"))==Place.Orbituary &&
            Read(2,Pyro,Bloom,("port_3","Orbiturary"))==null && Read(3)==null &&
            Read(4,Pyro,Bloom,Orbit)==null,"nested station, spelling change and empty data do not replay");
        Require(Read(5,Pyro,Pyam)==Place.Pyam && Read(6,Pyro,Pyam)==null &&
            Read(7,Pyro,("other_id","PYAM-SUPVISR-3-4"))==Place.Pyam,
            "immediate next frame, stable ID filtering and distinct IDs");
    }

    static void Triggers()
    {
        var tracker=new ArrivalTracker();
        Place? Read(TelemetryStreamResponse f,double t=0)=>tracker.Read(f,TimeSpan.FromSeconds(t));
        Require(Read(new())==null && Read(Frame(1))==null,"empty and menu frames");
        Require(Read(Frame(2,SystemNyx,Parent,City))==Place.Samples[0],"first connected frame at Levski");
        Require(Read(Frame(2,("other","Different")))==null,"repeated sequence ignored");
        Require(Read(Frame(3))==null && Read(Frame(4,SystemNyx,Parent,("port_5","Левски")),11)==null,
            "missing data and localized name changes do not repeat");
        Require(Read(Frame(5,("sys_Pyro","Пайро"),("p","Станция")),12) is {Name:"Станция",Style:Motion.Glitch},
            "localized label and system ID");
        Require(Read(Frame(6,("sys_Stanton","Stanton"),("area","Orison")),12.01)?.Style==Motion.Fade,
            "new system triggers immediately");
        Require(Read(Frame(7,("sys_Pyro","Pyro"),("p","Station")),12.1)==null,"boundary replay ignored");
        Require(Read(Frame(8,SystemNyx,Parent),19)?.Name=="Delamar" &&
            Read(Frame(9,SystemNyx,Parent,City),19.05)?.Name=="Levski","Levski appears on next 20 Hz frame");
        Require(Read(Frame(10,SystemNyx,Parent,City,("blank"," ")),20)==null,"empty leaf ignored");
        Require(Read(Frame(11,SystemNyx,Parent,("id2","Levski")),20)?.Name=="Levski","distinct IDs with same label");
    }

    static async Task StreamCheck()
    {
        var builder=WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options=>options.Listen(IPAddress.Loopback,0,x=>x.Protocols=HttpProtocols.Http2));
        await using var app=builder.Build();
        string simulated=Guid.NewGuid().ToString("N");
        int calls=0;
        app.MapPost("/sc.game.telemetry.v1.GameTelemetryService/TelemetryStream", async ctx=>{
            calls++;
            await ctx.Request.Body.CopyToAsync(Stream.Null);
            ctx.Response.ContentType="application/grpc";
            ctx.Response.DeclareTrailer("grpc-status");
            await ctx.Response.StartAsync();
            if (ctx.Request.Headers.Authorization!="Bearer "+simulated)
            {
                ctx.Response.AppendTrailer("grpc-status","16");
                return;
            }
            foreach(var frame in new[]{Frame(1),Frame(2,SystemNyx,Parent),Frame(3,SystemNyx,Parent,City),
                Frame(4,SystemNyx,Parent,City),Frame(5,SystemNyx),Frame(6,SystemNyx,Parent,City),
                Frame(7,Pyro,Bloom,Orbit),Frame(8,Pyro,Bloom,Orbit),
                Frame(9,Pyro,("Starmap_Pyro_PYAM_SUPVISR_3_4","")),Frame(10,Pyro,Pyam with {Item1="Starmap_Pyro_PYAM_SUPVISR_3_4"})})
            {
                byte[] bytes=frame.ToByteArray(),prefix=new byte[5];
                BinaryPrimitives.WriteInt32BigEndian(prefix.AsSpan(1),bytes.Length);
                await ctx.Response.Body.WriteAsync(prefix);
                await ctx.Response.Body.WriteAsync(bytes);
                await ctx.Response.Body.FlushAsync();
                await Task.Delay(50);
            }
            ctx.Response.AppendTrailer("grpc-status","0");
        });
        await app.StartAsync();
        int port=new Uri(app.Urls.Single()).Port;
        using var limit=new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var places=new List<Place>();
        int connections=0;
        var search=new LocationSearch();
        var titles=new TitleOverrides(Path.Combine("previews",Guid.NewGuid()+".json"));
        await Telemetry.Listen(simulated,()=>connections++,target=>places.Add(titles.Apply(target)),limit.Token,port,search);
        Require(search.Find("supvisr","Pyro",false,[]).Any(r=>r.Source=="Telemetry" && r.Value==Target.Pyam)
            && search.Find("system_","",true,[]).Length==0,"stream adds actual selectors, excluding systems");
        Require(connections==1 && places.Count==4 && places[0].Name=="Delamar" && places[1]==Place.Samples[0]
            && places[2]==Place.Orbituary && places[3]==Place.Supervisor,
            "real gRPC client on simulated loopback HTTP/2 stream");
        bool rejected=false;
        try { await Telemetry.Listen("invalid",()=>connections++,target=>places.Add(target.Default),limit.Token,port); }
        catch(RpcException ex) { rejected=ex.StatusCode==StatusCode.Unauthenticated; }
        Require(rejected && calls==2 && connections==1,"authentication rejection with no retry");
        await app.StopAsync();
    }

    static BitmapSource Render(FrameworkElement view,int w,int h,string? name=null)
    {
        view.Measure(new Size(w,h));
        view.Arrange(new Rect(0,0,w,h));
        view.UpdateLayout();
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        if (name==null) return bmp;
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        using var file=File.Create(Path.Combine("previews",name+".png"));
        png.Save(file);
        return bmp;
    }
    static void EditorTests(TitleOverrides store,string path,ImageSource sky,MainWindow main)
    {
        static void Click(System.Windows.Controls.Button button)
        {
            if (!button.IsEnabled) throw new Exception("Disabled control: "+button.Name);
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        }
        static void Screenshot(TitleEditor editor,string name)
        {
            var content=(FrameworkElement)editor.Content;
            editor.Content=null;
            var box=new System.Windows.Controls.Border {Background=editor.Background,Resources=editor.Resources,Child=content};
            box.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,editor.Foreground);
            box.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,editor.FontSize);
            box.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,editor.FontFamily);
            Render(box,(int)editor.Width-16,(int)editor.Height-44,name);
            Require(((System.Windows.Controls.ScrollViewer)content).ScrollableHeight<1,name+" controls fit");
        }
        var tracker=new ArrivalTracker();
        tracker.Read(Frame(1,Pyro,Pyam),TimeSpan.Zero);
        var detected=tracker.LastArrival!;
        var sample=Target.Samples[4];
        var edit=new TitleEditor(store,Target.Samples[3],detected,"Bahnschrift",true,sky);
        Require(edit.SavedLabel.Text=="Overrides (1)" && edit.Saved.Items.Count==1 &&
            edit.Saved.SelectedItem is TitleRule {Key.Value:Target.Pyam},"fresh profile lists Supervisor only even with Orbituary selected");
        Require(edit.TitleBox.Text=="SUPERVISOR STATION 3-4" && edit.SubtitleBox.Text=="PYROTECHNIC AMALGAMATED · PYRO",
            "editor shows built-in Supervisor mapping");
        Screenshot(edit,"Edit-location-titles");
        edit.TitleBox.Text="Gate Three"; edit.SubtitleBox.Text="Bloom · Pyro";
        Click(edit.Replay); Click(edit.SaveButton);
        Require(edit.Result?.NameKey==sample.NameKey && store.Apply(detected)==new Place("GATE THREE","BLOOM · PYRO",Motion.Glitch)
            && edit.Saved.Items.Count==1,
            "preview edit applies to live station without changing effect");
        main.SelectSample(edit.Result!);
        Require(main.SelectedSample.Name=="GATE THREE" && main.ShowGame.ToolTip.ToString()!.Contains("GATE THREE"),
            "saved preview feeds Test on game");
        var reopened=new TitleOverrides(path);
        Require(reopened.Apply(sample)==store.Apply(detected) && !File.ReadAllText(path).Contains("passphrase",StringComparison.OrdinalIgnoreCase),
            "title-only preferences persist across restart");
        var reset=new TitleEditor(reopened,detected,detected,"Bahnschrift",false,sky);
        Require(reset.Saved.SelectedIndex==0 && reset.TitleBox.Text=="GATE THREE","last detected selection loads saved title");
        Click(reset.Reset);
        Require(reset.TitleBox.Text==Target.Pyam && reopened.Apply(detected).Name=="GATE THREE","preview telemetry before confirming removal");
        Click(reset.Reset);
        Require(reset.TitleBox.Text=="GATE THREE","cancel removal preserves saved rule");
        Click(reset.Reset); Click(reset.SaveButton);
        var empty=new TitleOverrides(path);
        Require(!empty.Keys.Any() && reset.Saved.Items.Count==0 && reset.Restore.Visibility==Visibility.Visible &&
            empty.Apply(detected)==Place.Pyam && empty.Apply(sample)==Place.Pyam,"Supervisor removal survives restart for live and preview");
        var localized=new ArrivalTracker();
        localized.Read(Frame(1,Pyro,Bloom,("loc_PYAM_SUPVISR_3_4","Local Port"),("room","Clinic")),TimeSpan.Zero);
        Require(empty.Apply(localized.LastArrival!)==new Place("Local Port","Bloom  ·  Pyro",Motion.Glitch),
            "removed mapping uses actual local name, parent and system, even with nested rooms");
        Click(reset.Restore); Click(reset.SaveButton);
        Require(new TitleOverrides(path).Apply(sample)==Place.Supervisor && reopened.Apply(detected)==Place.Supervisor,
            "explicit restore re-adds Supervisor for preview and live");
        var add=new TitleEditor(reopened,sample,detected,"Bahnschrift",true,sky);
        Click(add.NewLocation); add.SystemBox.Text="Pyro System"; add.Kind.SelectedIndex=1;
        add.ValueBox.Text="asteroid_4"; add.TitleBox.Text="The key station"; add.SubtitleBox.Text="";
        Screenshot(add,"Add-location");
        Click(add.SaveButton);
        Require(new TitleOverrides(path).Apply(detected) is {Name:"THE KEY STATION",Context:"",Style:Motion.Glitch},
            "manual ID and blank subtitle persist");
        Require(reopened.Apply(detected with {System="Nyx"})==Place.Pyam &&
            reopened.Apply(detected with {Id="asteroid_40"})==Place.Supervisor,"exact ID and system scope");
        reopened.Save(sample.NameKey,"generic name","Pyro");
        Require(reopened.Apply(sample).Name=="GENERIC NAME" && reopened.Apply(detected).Name=="THE KEY STATION",
            "exact ID beats name-only fallback");
        Require(tracker.Read(Frame(2,Pyro),TimeSpan.FromSeconds(8))==null &&
            tracker.Read(Frame(3,Pyro,Pyam),TimeSpan.FromSeconds(9))==null &&
            tracker.Read(Frame(4,Pyro,Bloom),TimeSpan.FromSeconds(9.05))?.Name=="Bloom",
            "text edits cannot trigger system or repeat titles");
        var newName=new TitleEditor(reopened,sample,tracker.LastArrival,"Bahnschrift",false,sky);
        Click(newName.UseLast);
        Require(newName.ValueBox.Text=="pyro_3" && newName.Kind.SelectedIndex==1 && newName.TitleBox.Text=="BLOOM",
            "use last detected fills real ID and original name");
        Click(newName.NewLocation); newName.ValueBox.Text="Bloom"; newName.TitleBox.Text="New Bloom";
        Click(newName.SaveButton);
        Require(reopened.Apply(tracker.LastArrival!).Name=="NEW BLOOM" &&
            reopened.Apply(tracker.LastArrival! with {Name="Bloom East"}).Name=="Bloom" &&
            reopened.Apply(tracker.LastArrival! with {System="Nyx"}).Name=="Bloom","manual exact name in one system");
        var search=new LocationSearch();
        var observer=new ArrivalTracker(search);
        observer.Read(Frame(1,Pyro,("root","Pyro System")),TimeSpan.Zero);
        observer.Read(Frame(2,Pyro,Bloom,("Pyro_Orbituary_Port","Orbituary")),TimeSpan.Zero);
        observer.Read(Frame(3,Pyro,("Moon_A","Moon Alpha")),TimeSpan.FromSeconds(1));
        var all=search.Find("","Pyro",false,reopened.Keys);
        Require(all.All(s=>s.Value!="Pyro System" && s.Value!="root" && s.Value!="GENERIC NAME" &&
            s.Value!="NEW BLOOM" && s.Value!="SUPERVISOR STATION 3-4") &&
            all.Any(s=>s.Source=="Telemetry" && s.Value=="Bloom") &&
            all.Any(s=>s.Source=="Saved" && s.ById && s.Value=="ASTEROID_4"),"raw values, parents and saved keys only");
        Require(all.Any(s=>s.Value==Target.Pyam) && all.Any(s=>s.Value=="Ruin Station") &&
            all.Where(s=>s.Source=="Preview").All(s=>!s.ById),"editor preserves other previews without inventing IDs");
        var find=new TitleEditor(reopened,sample,detected,"Bahnschrift",true,sky,search,false,true);
        Click(find.NewLocation);
        find.ValueBox.Text="orbi";
        Require(find.Matches.Items.Count==2 && find.Reference.NavigateUri.AbsoluteUri=="https://api.star-citizen.wiki/locations"
            && !find.Art.DropShadow && find.Art.AlignLeft,"editor filters partial names, links reference and honors appearance");
        Screenshot(find,"Location-search");
        find.Pick((Suggestion)find.Matches.Items[0]);
        Require(find.Kind.SelectedIndex==0 && find.ValueBox.Text=="Orbituary" && find.SystemBox.Text=="Pyro" &&
            find.SearchPanel.Visibility==Visibility.Collapsed,"select exact observed name");
        find.SystemBox.Text="Nyx";
        find.ValueBox.Text="n_a";
        find.Pick((Suggestion)find.Matches.Items[0]);
        Require(find.Kind.SelectedIndex==1 && find.ValueBox.Text=="Moon_A" && find.SystemBox.Text=="Pyro"
            && find.TitleBox.Text=="MOON ALPHA","partial record ID fills exact spelling, system and paired name");
        find.ValueBox.Text="Unlisted place";
        Require(find.SearchPanel.Visibility==Visibility.Collapsed && find.SaveButton.IsEnabled,"free entry with no results");
        find.Pick(search.Find("evsk","Pyro",true,reopened.Keys).Single());
        Require(find.Kind.SelectedIndex==0 && find.SystemBox.Text=="Nyx" && find.ValueBox.Text=="Levski",
            "preview suggestions set the correct system and name type");
        Require(new LocationSearch().Find("Moon_A","",true,reopened.Keys).Length==0,"observations expire with the session");
        var manage=new TitleEditor(reopened,Target.Samples[0],null,"Bahnschrift",false,sky);
        int count=reopened.Keys.Count();
        Require(manage.Saved.Items.Count==count && count==3,"every saved selector available independently of search");
        manage.Saved.SelectedIndex=0;
        Require(manage.Detail.Text.Contains("Record ID") && manage.Detail.Text.Contains("ASTEROID_4") &&
            manage.TitleBox.Text=="THE KEY STATION" && manage.SubtitleBox.Text=="","saved ID opens the right rule");
        manage.TitleBox.Text="Wayfarer Station"; manage.SubtitleBox.Text="Bloom · Pyro";
        Click(manage.SaveButton);
        var updated=new TitleOverrides(path);
        Require(updated.Keys.Count()==count && updated.Apply(detected).Name=="WAYFARER STATION","update saved override without duplicating");
        var remove=new TitleEditor(updated,Target.Samples[0],null,"Bahnschrift",true,sky);
        remove.Saved.SelectedIndex=0;
        Screenshot(remove,"Saved-overrides");
        Click(remove.Reset);
        Require(updated.Keys.Count()==count && (string)remove.SaveButton.Content=="Confirm removal","remove requires confirmation");
        Click(remove.SaveButton);
        var after=new TitleOverrides(path);
        Require(after.Keys.Count()==count-1 && after.Apply(detected).Name=="GENERIC NAME" &&
            after.Apply(tracker.LastArrival!).Name=="NEW BLOOM","removing one rule keeps fallback and unrelated entries after restart");
        File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(after.Rules));
        var legacy=new TitleOverrides(path);
        Require(legacy.Keys.Count()==2 && legacy.Apply(detected).Name=="GENERIC NAME",
            "legacy custom Supervisor takes priority and appears once");
        File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(after.Rules.Where(r=>r.Key!=sample.NameKey)));
        var imported=new TitleOverrides(path);
        Require(imported.Keys.Count()==2 && imported.Apply(detected)==Place.Supervisor &&
            imported.Apply(tracker.LastArrival!).Name=="NEW BLOOM","legacy array keeps other edits and gains one default");
        var migrated=new TitleEditor(imported,sample,tracker.LastArrival,"Bahnschrift",true,sky);
        Screenshot(migrated,"Overrides");
        migrated.Close();
        imported.Save(sample.NameKey,"","",true);
        var reloaded=new TitleOverrides(path);
        Require(reloaded.Keys.Count()==1 && reloaded.Apply(detected)==Place.Pyam &&
            reloaded.Apply(tracker.LastArrival!).Name=="NEW BLOOM","removing Supervisor preserves imported edits");
        edit.Close(); reset.Close(); add.Close(); newName.Close(); find.Close(); manage.Close(); remove.Close();
    }
    static void AppearanceChecks(MainWindow main,TitleOverrides store,string path,FrameworkElement content)
    {
        Require(main.Stage.DropShadow && !main.Stage.AlignLeft,"center and shadow on by default");
        main.Shadows.IsChecked=false;
        main.AlignmentPicker.SelectedIndex=1;
        main.Effects.IsChecked=false;
        main.SelectSample(Target.Samples[0],2.6);
        Render(content,646,645,"Settings-Left");
        var saved=new MainWindow(store,path);
        Require(!saved.Stage.DropShadow && saved.Stage.AlignLeft && saved.Effects.IsChecked==false,
            "alignment, shadow and effects persist independently");
        saved.Shadows.IsChecked=true;
        Require(saved.Stage.DropShadow && saved.Stage.AlignLeft && saved.Effects.IsChecked==false,"shadow independent of animation");
        saved.Close();
        File.WriteAllLines(path,["Segoe UI","off"]);
        var legacy=new MainWindow(store,path);
        Require(legacy.Stage.DropShadow && !legacy.Stage.AlignLeft && legacy.Effects.IsChecked==false &&
            (string)legacy.TypefacePicker.SelectedItem=="Segoe UI","legacy settings retain font and effects");
        legacy.Close();
        string dummy=Guid.NewGuid().ToString("N");
        main.Secret.Password=dummy;
        bool Masked()=>main.Secret.Opacity==1 && main.Revealed.Visibility==Visibility.Collapsed && main.ClearText.Text.Length==0;
        Require(Masked(),"passphrase masked by default");
        main.Reveal(true);
        Require(main.ClearText.Text==dummy && main.Secret.Opacity==0,"deliberate temporary reveal");
        main.Reveal(false);
        Require(Masked() && main.Secret.Password==dummy,"release clears reveal while keeping input");
        main.Reveal(true);
        main.Eye.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0)
            {RoutedEvent=UIElement.MouseLeaveEvent});
        Require(Masked(),"leaving the eye button remasks input");
        main.Secret.Password=" ";
        main.Reveal(true);
        main.Connect.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Require(Masked() && main.Secret.IsEnabled && main.Status.Text=="Disconnected","connect remasks before validation");
        main.Secret.Password=dummy;
        main.Reveal(true);
        main.Secret.Clear();
        Require(Masked() && !File.ReadAllText(path).Contains(dummy),"input changes clear reveal without persistence");
        File.Delete(path);
    }
    static void TimingChecks()
    {
        const int w=960,h=192,stride=w*4;
        byte[] Pixels(TitleArt art)
        {
            var pixels=new byte[h*stride];
            Render(art,w,h).CopyPixels(pixels,stride,0);
            return pixels;
        }
        byte[] Sample(Place place,double seconds,bool effects=false,bool keep=false,bool shadow=true)
        {
            var art=new TitleArt {DropShadow=shadow};
            art.Play(place,"Bahnschrift",effects,keep,seconds);
            return Pixels(art);
        }

        // With effects off, every premultiplied channel of both lines and the
        // shadow should follow the exact same opacity, independent of system.
        foreach(var place in new[]{Place.Orbituary,Place.Samples[0],Place.Samples[1]})
        {
            var baseline=Sample(place,2);
            foreach(var (t,alpha) in new[]{(0d,0d),(.05,.25),(.1,.5),(.2,1d),(3.8,1d),(3.9,.5),(3.95,.25),(4d,0d)})
            {
                var frame=Sample(place,t);
                var preview=Sample(place,t,keep:true);
                bool shared=frame.AsSpan().SequenceEqual(preview);
                for(int i=0;shared && i<frame.Length;i++)
                    shared=Math.Abs(frame[i]-alpha*baseline[i])<=3;
                Require(shared,$"{place.Name} simple fade shared opacity {alpha:P0} at {t}s, preview and overlay");
            }
        }
        var single=Place.Supervisor with {Context=""};
        Require(Sample(single,.1,shadow:false).SequenceEqual(Sample(single,3.9,shadow:false)),
            "simple fade symmetry without shadow or subtitle");
        foreach(var location in new[]{Place.Samples[0],Place.Samples[1]})
            Require(Sample(location,2.8,true).SequenceEqual(Sample(location,3.65,true)),
                location.Name+" settled text remains stationary");

        // Measure actual jumps on vertical stems, independent of the amber fringes.
        var stem=Place.Orbituary with {Name="IIII",Context=""};
        var steady=Sample(stem,2.6,true,shadow:false);
        int jump=0;
        foreach(var instant in new[]{.15,.2,.28,.35})
        {
            var glitch=Sample(stem,instant,true,shadow:false);
            for(int y=83;y<109;y++)
            {
                int Edge(byte[] data)
                {
                    for(int x=0;x<w;x++) if (data[y*stride+x*4]>95) return x;
                    return -1;
                }
                int a=Edge(steady),b=Edge(glitch);
                if (a>=0 && b>=0) jump=Math.Max(jump,Math.Abs(a-b));
            }
        }
        Require(jump>=4 && jump<=Math.Ceiling(16.5*h/430)+1,
            $"Pyro intro still moves with half-range displacement ({jump}px)");

        // Compare a quiet frame and a slice pulse, including one during exit.
        // Holding the outer opacity constant isolates distortion from fading.
        foreach(var (a,b) in new[]{(2.5,2.805),(5.03,5.295),(5.85,6.125)})
        {
            var first=Sample(Place.Orbituary,a,true,true);
            var second=Sample(Place.Orbituary,b,true,true);
            int changes=0,strongRows=0;
            for(int y=0;y<h;y++)
            {
                int peak=0;
                for(int i=y*stride;i<(y+1)*stride;i++) peak=Math.Max(peak,Math.Abs(first[i]-second[i]));
                if (peak>0) changes++;
                if (peak>45) strongRows++;
            }
            Require(changes>3 && strongRows is >0 and <=5 &&
                first.AsSpan(110*stride).SequenceEqual(second.AsSpan(110*stride)),
                $"Pyro scan drift and narrow slice only, fixed subtitle at {b}s");
        }
        var exit=Sample(Place.Orbituary,5.6,true);
        Require(exit.Max()>0 && exit.Max()<200 && Sample(Place.Orbituary,6.2,true).Max()==0,
            "Pyro still fades out on the 6.2 second timeline");

        var timed=new TitleArt();
        var loop=new System.Windows.Threading.DispatcherFrame();
        var deadline=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromSeconds(7)};
        bool finished=false;
        timed.Finished+=()=>{finished=true;loop.Continue=false;};
        deadline.Tick+=(_,_)=>loop.Continue=false;
        deadline.Start();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        timed.Play(Place.Orbituary,"Bahnschrift",false,true);
        System.Windows.Threading.Dispatcher.PushFrame(loop);
        deadline.Stop();
        Require(finished && clock.Elapsed.TotalSeconds is >=4 and <5 && Pixels(timed).Max()==0,
            "timed settings/editor preview ends transparent after four seconds without snapping back");
    }
    static void LayoutChecks(ImageSource sky)
    {
        const int w=1536,h=302;
        foreach (bool effects in new[]{true,false})
        {
            byte[] Pixels(bool left,bool shadow)
            {
                var art=new TitleArt {AlignLeft=left,DropShadow=shadow};
                art.Play(Place.Supervisor,"Bahnschrift",effects,true,2.6);
                var image=Render(art,w,h,$"layout-{effects}-{left}-{shadow}");
                var data=new byte[w*h*4];
                image.CopyPixels(data,4*w,0);
                return data;
            }
            var center=Pixels(false,true);
            var left=Pixels(true,true);
            var clean=Pixels(true,false);
            foreach(var (from,to) in new[]{(0,170),(170,h)})
            {
                (int first,int last,int top,int bottom) Bounds(byte[] pixels)
                {
                    int start=w,end=0,top=h,bottom=0;
                    for(int y=from;y<to;y++) for(int x=0;x<w;x++)
                    {
                        if (pixels[(y*w+x)*4+3]<12) continue;
                        start=Math.Min(x,start); end=Math.Max(x,end);
                        top=Math.Min(y,top); bottom=Math.Max(y,bottom);
                    }
                    return (start,end,top,bottom);
                }
                var c=Bounds(center);
                var l=Bounds(left);
                string line=from==0?"title":"subtitle";
                Require(Math.Abs(c.first+c.last-w)<5 && Math.Abs(l.first-w*.065)<5 &&
                    l.last<w*.94 && l.first<l.last && Math.Abs(c.top-l.top)<2 && Math.Abs(c.bottom-l.bottom)<2,
                    $"long {line} centered or left with stable height and safe margins, effects={effects}");
                int shadows=0;
                for(int i=4*w*from;i<4*w*to;i+=4)
                    if (left[i+3]>clean[i+3]+10) shadows++;
                Require(shadows>200,$"{line} shadow pixels toggle, effects={effects}");
            }
        }
        var plate=new TitleArt {AlignLeft=true};
        plate.Play(Place.Supervisor,"Bahnschrift",true,true,2.6);
        Render(new System.Windows.Controls.Border {Background=new ImageBrush(sky),Child=plate},1260,388,"Supervisor-Left");
    }
    static void PaletteTests(ImageSource sky)
    {
        foreach (var (system,location,instant) in new[] {("Nyx",Target.Samples[0],1.16),
            ("Stanton",Target.Samples[1],.95),("Pyro",Target.Samples[4],.35)})
        {
            bool Accent(int r,int g,int b) => system switch {
                "Nyx"=>b>r+24 && g>r+12 && b>g+5,
                "Stanton"=>g>r+24 && g>b+10,
                _=>r>b+30 && g>b+8 && r>g+6 };
            foreach (var (effects,time,label) in new[]{(true,2.6,"settled"),(false,2.6,"static"),(true,instant,"motion")})
            {
                var plate=new TitleArt();
                plate.Play(location.Default,"Bahnschrift",effects,true,time);
                Render(new System.Windows.Controls.Border {Background=new ImageBrush(sky),Child=plate},1260,388,system+"-"+label);
                var custom=new TitleArt();
                custom.Play(location.Default with {Name="CUSTOM TITLE",Context="CUSTOM SUBTITLE"},"Bahnschrift",effects,false,time);
                var image=Render(custom,1536,302,system+"-custom-"+label);
                var bytes=new byte[1536*302*4];
                image.CopyPixels(bytes,1536*4,0);
                int white=0,color=0,sub=0;
                for(int i=0;i<bytes.Length;i+=4)
                {
                    int b=bytes[i],g=bytes[i+1],r=bytes[i+2];
                    if (i/(1536*4)<170)
                    {
                        if (r>232 && g>232 && b>232) white++;
                        if (Accent(r,g,b)) color++;
                    }
                    else if (Accent(r,g,b)) sub++;
                }
                if (label=="motion") Require(color>60,system+" incoming effect uses the system color");
                else Require(white>3000 && sub>180 && (!effects ? color==0 : color<white),
                    system+" "+label+" neutral title, colored subtitle on custom text");
            }
        }
    }
    static void Visuals()
    {
        Directory.CreateDirectory("previews");
        string file=Path.GetFullPath(Path.Combine("previews","rules-"+Guid.NewGuid()+".json"));
        var store=new TitleOverrides(file);
        var main=new MainWindow(store,file+".appearance");
        var content=(FrameworkElement)main.Content;
        var surround=new System.Windows.Controls.Border { Background=main.Background };
        main.Content=null;
        surround.Child=content;
        surround.Resources=main.Resources;
        surround.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,main.Foreground);
        surround.SetValue(System.Windows.Documents.TextElement.FontSizeProperty,main.FontSize);
        surround.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty,main.FontFamily);
        Render(surround,646,645,"Settings-Pyro");
        Require(main.SelectedSample==Place.Orbituary,"Orbituary selected on launch");
        Require(main.Samples.Children.Count==3,"three quick previews");
        foreach(var (i,expected) in new[]{(0,Place.Orbituary),(1,Place.Samples[0]),(2,Place.Samples[1])})
        {
            main.Samples.Children[i].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
            Require(main.SelectedSample==expected && main.ShowGame.ToolTip.ToString()!.Contains(expected.Name),
                expected.Name+" preview and Test on game share selection");
        }
        AppearanceChecks(main,store,file+".appearance",surround);
        Require(main.TypefacePicker.Items.Count>0 && main.Effects.IsChecked.HasValue,"installed fonts and effect switch");
        foreach(var sample in Place.Samples.Take(3).Append(Place.Samples[0] with {Style=Motion.SimpleFade}))
        {
            var art=new TitleArt();
            art.Play(sample,"Bahnschrift",true,true,sample.Style switch {
                Motion.Glitch=>.34,Motion.Eclipse=>1.16,Motion.Fade=>.95,_=>2.6 });
            var plate=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=art};
            Render(plate,840,258,sample.Style.ToString());
            var overlayArt=new TitleArt();
            overlayArt.Play(sample,"Bahnschrift",true,true,2.65);
            var bmp=Render(overlayArt,1536,302,sample.Style+"-overlay");
            var bytes=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
            bmp.CopyPixels(bytes,bmp.PixelWidth*4,0);
            int filled=0;
            for(int i=3;i<bytes.Length;i+=4) if (bytes[i]!=0) filled++;
            Require(filled>2000 && filled<110000 && bytes[3]==0,sample.Style+" alpha and title coverage");
        }
        foreach (var sample in new[] {Place.Orbituary, Place.Supervisor})
        {
            string key=sample==Place.Orbituary ? "Orbituary" : "Supervisor-Station-3-4";
            var art=new TitleArt();
            art.Play(sample,"Bahnschrift",true,true,2.6);
            var plate=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=art};
            Render(plate,1260,388,key);
            if (sample==Place.Supervisor)
            {
                var tracker=new ArrivalTracker();
                tracker.Read(Frame(1,Pyro,Pyam),TimeSpan.Zero);
                var arrival=store.Apply(tracker.LastArrival!);
                foreach (bool effects in new[]{true,false})
                {
                    byte[] Pixels(Place place,bool preview)
                    {
                        var layer=new TitleArt();
                        layer.Play(place,"Bahnschrift",effects,preview,2.6);
                        var bg=new System.Windows.Controls.Border {Background=new ImageBrush(main.Scene.ImageSource),Child=layer};
                        var result=Render(bg,1260,388,key+(preview?"-preview":"-arrival")+(effects?"-on":"-off"));
                        var data=new byte[1260*388*4];
                        result.CopyPixels(data,1260*4,0);
                        return data;
                    }
                    Require(Pixels(sample,true).SequenceEqual(Pixels(arrival,false)),
                        $"Supervisor preview and telemetry pixels match with effects={effects}");
                }
            }
            foreach (var (w,h,face,on,t) in new[]{(592,182,"Bahnschrift",true,2.6),
                (1024,202,"Arial Black",false,2.6),(1536,302,"Segoe UI",true,.35),(1536,302,"Bahnschrift",true,2.6)})
            {
                var overlayArt=new TitleArt();
                overlayArt.Play(sample,face,on,true,t);
                var bitmap=Render(overlayArt,w,h,key+"-"+w+(t<1?"-glitch":""));
                var pixels=new byte[w*h*4];
                bitmap.CopyPixels(pixels,w*4,0);
                int count=0,left=w,right=0,top=h,bottom=0;
                for(int y=0;y<h;y++) for(int x=0;x<w;x++)
                {
                    if(pixels[(y*w+x)*4+3]<8) continue;
                    count++;
                    left=Math.Min(left,x); right=Math.Max(right,x);
                    top=Math.Min(top,y); bottom=Math.Max(bottom,y);
                }
                Require(count>450 && left>4 && right<w-5 && top>4 && bottom<h-5,
                    $"{key} fits {w}x{h} {face} effects={on} t={t}");
            }
        }
        PaletteTests(main.Scene.ImageSource);
        TimingChecks();
        LayoutChecks(main.Scene.ImageSource);
        try { EditorTests(store,file,main.Scene.ImageSource,main); }
        finally { if (File.Exists(file)) File.Delete(file); }
        var overlay=new Overlay();
        nint foreground=Desktop.GetForegroundWindow();
        var handle=new WindowInteropHelper(overlay).EnsureHandle();
        Require((Desktop.GetStyle(handle,-20)&Overlay.ExFlags)==Overlay.ExFlags && !overlay.ShowActivated
            && !overlay.IsHitTestVisible && Desktop.GetForegroundWindow()==foreground,
            "layered click-through, no-activate window flags");
        var fake=new Window { Width=1200,Height=760,Left=-18000,Top=-18000,ShowActivated=false,
            WindowStyle=WindowStyle.None,ShowInTaskbar=false,Opacity=0 };
        fake.Show();
        nint target=new WindowInteropHelper(fake).Handle;
        overlay.Play(target,foreground,Place.Samples[0],"Bahnschrift",true,false,true);
        Require(overlay.Content is TitleArt {DropShadow:false,AlignLeft:true},"overlay receives alignment and shadow preferences");
        bool Aligned()
        {
            return Desktop.Area(target,out var expected) && GetWindowRect(handle,out var actual)
                && expected.Equals(actual) && overlay.IsVisible;
        }
        Require(Aligned() && foreground==Desktop.GetForegroundWindow(),"overlay matches off-screen test window without focus change");
        Desktop.SetWindowPos(target,0,-17000,-16000,900,510,0x14);
        var frame=new System.Windows.Threading.DispatcherFrame();
        var timer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(220)};
        timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        Require(Aligned(),"tracking after move and resize");
        overlay.Stop();
        fake.Close();
        overlay.Close();
        main.Close();
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out Desktop.Box rect);

    [STAThread] static void Main()
    {
        Triggers();
        SystemGaps();
        PyroTriggers();
        StreamCheck().GetAwaiter().GetResult();
        Visuals();
    }
}
