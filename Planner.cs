using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

public class Item { public string Kind; public double X,Y; public bool Front; public bool? SecondView; public int Turn; }
public class Room { public string Name; public List<Item> Items=new List<Item>(); public override string ToString(){return Name;} }
public class Kid { public string Name; public bool Front; public override string ToString(){return Name+(Front?" • دید مناسب":"");} }
public class Group { public string Name; public List<Kid> Kids=new List<Kid>(); public List<int[]> Pairs=new List<int[]>(); public List<int[]> SeparationSets=new List<int[]>(); public override string ToString(){return Name;} }
public class Plan { public string Name; public Room Room; public Group Group; public int[] Seats; public override string ToString(){return Name;} }
public class Data { public int Theme; public List<Room> Rooms=new List<Room>(); public List<Group> Groups=new List<Group>(); public List<Plan> Plans=new List<Plan>(); }
public class Planner:Window {
 const string Single="میز تک‌نفره", Double="میز دونفره";
 static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClassroomSeatingPlanner");
 static readonly string FileName=Path.Combine(Folder,"classes.json");
 JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}; Data data;
 ComboBox rooms=new ComboBox(),groups=new ComboBox(),plans=new ComboBox(); ListBox kids=new ListBox();
 Canvas map=new Canvas{Focusable=true,Width=960,Height=640,Background=Brushes.White,ClipToBounds=true,FlowDirection=FlowDirection.LeftToRight};
 Room room; Group group; int[] seats; int swap=-1; bool mono; Random random=new Random();

 [STAThread] public static void Main(){
    var app=new Application();
    try{app.Run(new Planner());}
    catch(Exception error){
        var dialog=new Window{Title=AppTitle,Width=400,SizeToContent=SizeToContent.Height,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,FlowDirection=FlowDirection.RightToLeft};
        var body=new StackPanel{Margin=new Thickness(18)};
        body.Children.Add(Heading("باز کردن برنامه ممکن نشد",18));
        body.Children.Add(new TextBlock{Text=error.Message,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)});
        var close=new Button{Content="بستن",IsCancel=true,Margin=new Thickness(4),Padding=new Thickness(4)};
        close.Click+=(o,e)=>dialog.Close();body.Children.Add(close);dialog.Content=body;dialog.ShowDialog();
    }
 }
 void Save(){Directory.CreateDirectory(Folder);string temp=FileName+".tmp";File.WriteAllText(temp,json.Serialize(data));if(File.Exists(FileName))File.Replace(temp,FileName,FileName+".bak");else File.Move(temp,FileName);}
 T Copy<T>(T obj){return json.Deserialize<T>(json.Serialize(obj));}
 Button Button(string s,Action action){var b=new Button{Content=s,Padding=new Thickness(11,6,11,6),Margin=new Thickness(3),Background=surfaceColor,BorderBrush=edgeColor,Foreground=textColor};b.Click+=(o,e)=>{try{action();}catch(Exception ex){Note(ex.Message);}};return b;}
 string Ask(string title,string initial="",Window owner=null){var w=new Window{Title=title,Owner=owner??Application.Current.Windows.OfType<Window>().FirstOrDefault(candidate=>candidate.IsActive)??this,Background=surfaceColor,Foreground=textColor,Width=330,Height=145,WindowStartupLocation=WindowStartupLocation.CenterOwner,FlowDirection=FlowDirection.RightToLeft};var p=new StackPanel{Margin=new Thickness(12)};var t=new TextBox{Text=initial,Margin=new Thickness(3),Background=fieldColor,Foreground=textColor,BorderBrush=edgeColor};p.Children.Add(t);var b=Button("ثبت",()=>{if(t.Text.Trim().Length>0)w.DialogResult=true;});b.IsDefault=true;p.Children.Add(b);w.Content=p;w.Resources.Add(typeof(Button),Resources[typeof(Button)]);t.SelectAll();t.Focus();return w.ShowDialog()==true?t.Text.Trim():null;}
 void Reset(){ClearSeatResult();selection.Clear();marking=false;ResetHistory();Draw();}
 public Planner(){
    data=File.Exists(FileName)?json.Deserialize<Data>(File.ReadAllText(FileName)):new Data();
    Title=AppTitle;Width=1280;Height=840;MinWidth=860;MinHeight=590;
    using(var stream=typeof(Planner).Assembly.GetManifestResourceStream("ClassroomPlanner.AppLogo")){
        var image=new BitmapImage();
        image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
        image.DecodePixelWidth=128;image.StreamSource=stream;image.EndInit();image.Freeze();
        Icon=image;
    }
    FlowDirection=FlowDirection.RightToLeft;FontFamily=new FontFamily("Segoe UI");FontSize=14;
    Background=shellColor;Foreground=textColor; ConfigureTheme();
    Resources.Add(typeof(Button),RoundedButtonStyle());
    var shell=new Grid{FlowDirection=FlowDirection.LeftToRight,Margin=new Thickness(16)};
    Content=shell;
    shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(130)});
    shell.ColumnDefinitions.Add(new ColumnDefinition());
    shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(302)});
    var tools=BuildToolbar();shell.Children.Add(tools);
    var stage=new DockPanel{Margin=new Thickness(12,0,12,0)};
    Grid.SetColumn(stage,1);shell.Children.Add(stage);
    var title=new WrapPanel{FlowDirection=FlowDirection.RightToLeft,Margin=new Thickness(4,0,4,10)};
    DockPanel.SetDock(title,Dock.Top);stage.Children.Add(title);
    mapTitle=Heading("نقشهٔ کلاس",22);
    mapTitle.MaxWidth=230;mapTitle.TextTrimming=TextTrimming.CharacterEllipsis;
    title.Children.Add(mapTitle);
    title.Children.Add(PerspectiveSwitch());
    capacityText=Heading("",13);title.Children.Add(capacityText);
    ConfigureBoxSelection();
    var frame=new Border{Background=fieldColor,BorderBrush=edgeColor,
        BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(12),
        Child=new Viewbox{Child=map,Stretch=Stretch.Uniform}};
    stage.Children.Add(frame);

    var inspector=new DockPanel{FlowDirection=FlowDirection.RightToLeft};
    var inspectorCard=Card(inspector);inspectorCard.Margin=new Thickness(0);
    Grid.SetColumn(inspectorCard,2);shell.Children.Add(inspectorCard);
    var brand=new DockPanel{FlowDirection=FlowDirection.LeftToRight,Margin=new Thickness(2,1,2,2)};
    var logo=new Image{Source=Icon,Width=40,Height=40,Margin=new Thickness(8,0,0,0),FlowDirection=FlowDirection.LeftToRight};
    DockPanel.SetDock(logo,Dock.Right);brand.Children.Add(logo);
    var titleText=Heading(AppTitle,20);titleText.FlowDirection=FlowDirection.RightToLeft;brand.Children.Add(titleText);
    DockPanel.SetDock(brand,Dock.Top);inspector.Children.Add(brand);
    var theme=ThemePicker();DockPanel.SetDock(theme,Dock.Top);inspector.Children.Add(theme);
    var tabs=BuildTabs();DockPanel.SetDock(tabs,Dock.Top);inspector.Children.Add(tabs);
    ConfigureRoster();pages=new FrameworkElement[]{BuildMapTools(),BuildRestrictions(),BuildPlanTools()};
    inspectorBody=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    var credit=new Border{Background=fieldColor,BorderBrush=edgeColor,BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(9),Padding=new Thickness(4,7,4,7),Margin=new Thickness(0,7,0,0),
        Child=new TextBlock{Text="ساخته شده توسط محمد اشرفی",FontSize=13,Foreground=textColor,TextAlignment=TextAlignment.Center}};
    DockPanel.SetDock(credit,Dock.Bottom);inspector.Children.Add(credit);
    inspector.Children.Add(inspectorBody);
    rooms.SelectionChanged+=(o,e)=>{room=rooms.SelectedItem as Room;Reset();};
    groups.SelectionChanged+=(o,e)=>{group=groups.SelectedItem as Group;RefreshKids();Reset();};
    foreach(var r in data.Rooms)rooms.Items.Add(r);
    foreach(var g in data.Groups)groups.Items.Add(g);
    foreach(var p in data.Plans)plans.Items.Add(p);
    rooms.SelectedIndex=groups.SelectedIndex=0;
    ShowPage(0);RefreshKids();ConfigureShortcuts();Draw();
 }
 static SolidColorBrush Paint(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}
 static TextBlock Heading(string text,double size=17){
    return new TextBlock{Text=text,FontSize=size,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4),TextWrapping=TextWrapping.Wrap};
 }
 static WrapPanel Row(Panel parent){
    var row=new WrapPanel{Margin=new Thickness(0,2,0,2)};parent.Children.Add(row);return row;
 }
 Border Card(UIElement content){
    return new Border{Child=content,Background=surfaceColor,BorderBrush=edgeColor,
        BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(12),
        Margin=new Thickness(0,0,0,10)};
 }
 static Style RoundedButtonStyle(){
    return (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""Button"">
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""Button"">
        <Border x:Name=""Surface"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""1"" CornerRadius=""9"" Padding=""{TemplateBinding Padding}"" RenderTransformOrigin="".5,.5"">
          <Border.RenderTransform><ScaleTransform ScaleX="".985"" ScaleY="".985""/></Border.RenderTransform>
          <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center"" RecognizesAccessKey=""True""/>
        </Border>
        <ControlTemplate.Triggers>
          <MultiTrigger>
            <MultiTrigger.Conditions><Condition Property=""IsMouseOver"" Value=""True""/><Condition Property=""IsEnabled"" Value=""True""/></MultiTrigger.Conditions>
            <Setter TargetName=""Surface"" Property=""BorderBrush"" Value=""#7099FF""/>

            <MultiTrigger.EnterActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName=""Surface"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(ScaleTransform.ScaleX)"" To=""1"" Duration=""0:0:0.14""/>
              <DoubleAnimation Storyboard.TargetName=""Surface"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(ScaleTransform.ScaleY)"" To=""1"" Duration=""0:0:0.14""/>
            </Storyboard></BeginStoryboard></MultiTrigger.EnterActions>
            <MultiTrigger.ExitActions><BeginStoryboard><Storyboard>
              <DoubleAnimation Storyboard.TargetName=""Surface"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(ScaleTransform.ScaleX)"" To="".985"" Duration=""0:0:0.15""/>
              <DoubleAnimation Storyboard.TargetName=""Surface"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(ScaleTransform.ScaleY)"" To="".985"" Duration=""0:0:0.15""/>
            </Storyboard></BeginStoryboard></MultiTrigger.ExitActions>
          </MultiTrigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Surface"" Property=""BorderBrush"" Value=""#315ED1""/></Trigger>
          <Trigger Property=""IsPressed"" Value=""True""><Setter TargetName=""Surface"" Property=""Opacity"" Value="".72""/></Trigger>
          <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Surface"" Property=""Opacity"" Value="".4""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>");
 }
 static void Combo(ComboBox box,double width){
    box.Width=width;box.MinHeight=36;box.Margin=new Thickness(4);box.VerticalContentAlignment=VerticalAlignment.Center;
 }
 FrameworkElement Preview(string k){
        var preview=new Canvas{Width=34,Height=24};
        int count=k==Double?2:1;
        double w=k==Board?32:k==Double?32:k=="ورودی"?13:23;
        double h=k==Board?7:k=="ورودی"?19:15;
        for(int i=0;i<count;i++){
            var rect=new Border{Width=w/count,Height=h,CornerRadius=new CornerRadius(2),BorderThickness=new Thickness(1),
                BorderBrush=Paint(113,138,178),Background=k==Board?Paint(24,62,81):Count(new Item{Kind=k})>0?Paint(226,237,251):Paint(250,235,215)};
            Canvas.SetLeft(rect,(34-w)/2+i*w/count);Canvas.SetTop(rect,(24-h)/2);preview.Children.Add(rect);
        }
    return k=="ورودی"?Door(26,false):preview;
 }
 TextBlock CenterIcon(bool vertical){
    return new TextBlock{Text="→│←",FontSize=14,FlowDirection=FlowDirection.LeftToRight,LayoutTransform=new RotateTransform(vertical?90:0)};
 }
 FrameworkElement BuildToolbar(){
    var groupsPanel=new StackPanel();
    Func<string,Panel> section=label=>{
        groupsPanel.Children.Add(new TextBlock{Text=label,Foreground=mutedColor,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,3)});
        var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,HorizontalAlignment=HorizontalAlignment.Center};
        groupsPanel.Children.Add(grid);return grid;
    };
    var stack=section("افزودن");
    foreach(var kind in new[]{Board,"ورودی","میز معلم",Single,Double}){
        string k=kind;
        var button=ToolButton(k,()=>AddLayout(k,1,1));
        button.Content=Preview(k);stack.Children.Add(button);
    }
    stack.Children.Add(IconTool("▦","افزودن چند میز",AddBatch));
    stack=section("ویرایش نقشه");
    AddSelectionAction(stack,"↔","تراز ردیف (E)",()=>Align(true));
    AddSelectionAction(stack,"↕","تراز ستون (C)",()=>Align(false));
    AddSelectionAction(stack,"↻","چرخش",Rotate);
    var vision=new StackPanel();
    AddSelectionAction(vision,"","دید مناسب برای میزهای منتخب (V)",MarkFront);
    var sight=(Button)vision.Children[0];sight.Content=Glasses(26);sight.Width=92;
    AddSelectionAction(stack,"×","حذف وسیله‌های انتخاب‌شده (Delete)",DeleteSelection);
    stack.Children.Add(IconTool("▣","انتخاب همهٔ میزها (Ctrl+A)",SelectDesks));
    AddSelectionAction(stack,"⧉","تکثیر در نزدیک‌ترین فضای خالی (Ctrl+D)",Duplicate);
    AddSelectionAction(stack,"⇥","وسط‌چین افقی روی نقشه",CenterSelection);
    ((Button)stack.Children[stack.Children.Count-1]).Content=CenterIcon(false);
    AddSelectionAction(stack,"","وسط‌چین عمودی روی نقشه",CenterVertical);
    ((Button)stack.Children[stack.Children.Count-1]).Content=CenterIcon(true);
    groupsPanel.Children.Add(new TextBlock{Text="دید مناسب",Foreground=mutedColor,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,3)});
    groupsPanel.Children.Add(vision);
    stack=section("تاریخچه");
    back=IconTool("↶","بازگردانی (Ctrl+Z)",()=>Travel(-1));
    forward=IconTool("↷","انجام دوباره (Ctrl+Y)",()=>Travel(1));
    stack.Children.Add(back);stack.Children.Add(forward);
    var toolbar=new DockPanel();
    var help=IconTool("?","راهنمای برنامه (F1)",ShowShortcuts);
    DockPanel.SetDock(help,Dock.Bottom);toolbar.Children.Add(help);
    toolbar.Children.Add(new ScrollViewer{Content=groupsPanel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    var card=Card(toolbar);
    card.Padding=new Thickness(3);card.Margin=new Thickness(0);return card;
 }
 Button ToolButton(string label,Action action){
    var b=Button(label,()=>{action();if(selection.Count>0)map.Focus();});b.ToolTip=label;b.Width=b.Height=44;b.Margin=new Thickness(2);b.Padding=new Thickness(2);ToolTipService.SetShowOnDisabled(b,true);
    System.Windows.Automation.AutomationProperties.SetName(b,label);return b;
 }
 Button IconTool(string glyph,string label,Action action){
    var button=ToolButton(label,action);
    button.Content=new TextBlock{Text=glyph,FontSize=22,FlowDirection=FlowDirection.LeftToRight};return button;
 }
 void AddSelectionAction(Panel row,string glyph,string label,Action action){
    var button=IconTool(glyph,label,action);selectionActions.Add(button);row.Children.Add(button);
 }
 FrameworkElement BuildMapTools(){
    var panel=new StackPanel();
    panel.Children.Add(ManagementCard("کلاس‌ها",rooms,"کلاس",NewRoom,
        ()=>Manage("مدیریت کلاس‌ها",data.Rooms,rooms,r=>r.Name,(r,n)=>r.Name=n,true)));
    panel.Children.Add(ManagementCard("فهرست دانش‌آموزان",groups,"فهرست",NewGroup,
        ()=>Manage("مدیریت فهرست‌ها",data.Groups,groups,g=>g.Name,(g,n)=>g.Name=n,false)));
    var rosterActions=Row(panel);
    rosterActions.Children.Add(Button("مشاهدهٔ اسامی",OpenRoster));
    rosterActions.Children.Add(Button("اکسل…",ExcelActions));
    selectionText=Heading("",14);panel.Children.Add(selectionText);
    selectionText.ToolTip="برای انتخاب گروهی، از فضای خالی نقشه کادر بکشید یا Ctrl را نگه دارید.";
    return panel;
 }
 FrameworkElement ManagementCard(string title,ComboBox picker,string noun,Action create,Action manage){
    var body=new StackPanel();body.Children.Add(Heading(title,16));
    picker.MinHeight=36;picker.Margin=new Thickness(3);body.Children.Add(picker);
    var actions=Row(body);
    actions.Children.Add(Button("+ "+noun+" جدید",create));
    actions.Children.Add(LabeledIcon("مدیریت",manage,GearIcon()));
    return Card(body);
 }
 void NewRoom(){
    var name=Ask("نام کلاس");if(name==null)return;
    var entry=new Room{Name=name};
    data.Rooms.Add(entry);rooms.Items.Add(entry);rooms.SelectedItem=entry;Save();
 }
 void NewGroup(){
    var name=Ask("نام فهرست");if(name==null)return;
    var entry=new Group{Name=name};
    data.Groups.Add(entry);groups.Items.Add(entry);groups.SelectedItem=entry;Save();
 }
 void AddStudent(){
    NeedGroup();var name=Ask("نام و نام خانوادگی");
    if(name!=null){group.Kids.Add(new Kid{Name=name});Changed();}
 }
 Button LabeledIcon(string label,Action action,FrameworkElement icon){
    var button=Button(label,action);
    var line=new StackPanel{Orientation=Orientation.Horizontal};
    icon.Margin=new Thickness(0,0,6,0);line.Children.Add(icon);
    line.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});
    button.Content=line;System.Windows.Automation.AutomationProperties.SetName(button,label);return button;
 }
 FrameworkElement GearIcon(){
    var path=new System.Windows.Shapes.Path{
        Data=Geometry.Parse("F0 M 9,1 H 13 L 14,4 L 16,5 L 19,4 L 21,7 L 19,10 V 12 L 21,15 L 19,18 L 16,17 L 14,18 L 13,21 H 9 L 8,18 L 6,17 L 3,18 L 1,15 L 3,12 V 10 L 1,7 L 3,4 L 6,5 L 8,4 Z M 7,11 A 4,4 0 1 0 15,11 A 4,4 0 1 0 7,11 Z"),
        Fill=mutedColor,Width=16,Height=16,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center
    };
    return path;
 }
 FrameworkElement SeparationIcon(){
    return new System.Windows.Shapes.Path{
        Data=Geometry.Parse("M 2,7 A 3,3 0 1 0 8,7 A 3,3 0 1 0 2,7 M 16,7 A 3,3 0 1 0 22,7 A 3,3 0 1 0 16,7 M 1,20 V 17 Q 1,13 5,13 Q 9,13 9,17 V 20 M 15,20 V 17 Q 15,13 19,13 Q 23,13 23,17 V 20 M 12,4 V 20"),
        Stroke=mutedColor,StrokeThickness=1.6,StrokeEndLineCap=PenLineCap.Round,
        Width=22,Height=22,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center
    };
 }
 FrameworkElement BuildRestrictions(){
    var body=new StackPanel();
    body.Children.Add(Heading("دید مناسب",16));
    body.Children.Add(LabeledIcon("انتخاب دانش‌آموزان",OpenFrontSettings,Glasses(24)));
    markButton=Button("انتخاب صندلی‌ها روی نقشه",ToggleMarking);
    body.Children.Add(markButton);
    viewStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6),Foreground=mutedColor};
    markButton.ToolTip="برای انتخاب گروهی، میزها را انتخاب کنید و عینک نوار ابزار را بزنید.";
    body.Children.Add(viewStatus);
    body.Children.Add(Heading("فاصلهٔ دانش‌آموزان",16));
    body.Children.Add(LabeledIcon("مجاور نباشند",OpenSeparationSettings,SeparationIcon()));
    restrictionSummary=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(5,10,5,0),Foreground=mutedColor};
    body.Children.Add(restrictionSummary);
    return body;
 }
 TextBlock restrictionSummary;
 readonly TextBox studentSearch=new TextBox{Margin=new Thickness(3),Padding=new Thickness(8,5,8,5)};
 readonly TextBlock studentCount=new TextBlock{Margin=new Thickness(4)};
 readonly System.Collections.ObjectModel.ObservableCollection<ListBoxItem> rosterRows=new System.Collections.ObjectModel.ObservableCollection<ListBoxItem>();
 void ConfigureRoster(){
    kids.SelectionMode=SelectionMode.Extended;
    kids.ItemsSource=rosterRows;
    studentSearch.TextChanged+=(o,e)=>RefreshStudentFilter();
    System.Windows.Data.CollectionViewSource.GetDefaultView(rosterRows).Filter=value=>
        ((Kid)((ListBoxItem)value).Tag).Name.IndexOf(studentSearch.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
 }
 void OpenRoster(){
    NeedGroup();
    var dialog=LocalDialog("اسامی دانش‌آموزان",460);dialog.Height=Math.Min(720,SystemParameters.WorkArea.Height-32);dialog.MinHeight=380;
    var body=new DockPanel();
    var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);body.Children.Add(top);
    top.Children.Add(Heading(group.Name,20));
    var actions=Row(top);actions.Children.Add(Button("+ افزودن نفر",AddStudent));
    actions.Children.Add(Button("اکسل…",()=>{dialog.Close();ExcelActions();}));
    top.Children.Add(Heading("جست‌وجوی نام",13));top.Children.Add(studentSearch);top.Children.Add(studentCount);
    var edit=new WrapPanel();DockPanel.SetDock(edit,Dock.Bottom);body.Children.Add(edit);
    edit.Children.Add(Button("ویرایش نام",EditStudent));edit.Children.Add(Button("حذف از فهرست",DeleteStudents));
    body.Children.Add(kids);
    var card=Card(body);card.Margin=new Thickness(12);dialog.Content=card;
    try{dialog.ShowDialog();}finally{body.Children.Remove(kids);top.Children.Remove(studentCount);top.Children.Remove(studentSearch);}
 }
 void RefreshStudentFilter(){
    System.Windows.Data.CollectionViewSource.GetDefaultView(rosterRows).Refresh();
    studentCount.Text=group==null?"فهرستی انتخاب نشده":kids.Items.Count+" از "+group.Kids.Count+" دانش‌آموز";
 }
 void RefreshFrontSummary(){
    if(restrictionSummary==null)return;
    restrictionSummary.Text=group==null?"از تب کلاس یک فهرست انتخاب کنید.":
        group.Name+"\n"+group.Kids.Count(k=>k.Front)+" نیازمند دید مناسب · "+(group.Pairs.Count+group.SeparationSets.Count)+" قاعدهٔ عدم مجاورت";
 }
 void OpenFrontSettings(){
    NeedGroup();
    var dialog=LocalDialog("نیاز به دید مناسب",440);dialog.Height=Math.Min(700,SystemParameters.WorkArea.Height-32);
    var layout=new DockPanel();var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
    top.Children.Add(Heading("نیاز به دید مناسب",18));
    var search=new TextBox{Padding=new Thickness(8),Margin=new Thickness(4)};top.Children.Add(Heading("جست‌وجوی نام",13));top.Children.Add(search);
    var list=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};
    var entries=group.Kids.Select(k=>StudentRow(k,dialog)).ToList();
    list.ItemsSource=entries;var view=System.Windows.Data.CollectionViewSource.GetDefaultView(entries);
    view.Filter=item=>((Kid)((ListBoxItem)item).Tag).Name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
    search.TextChanged+=(o,e)=>view.Refresh();
    layout.Children.Add(list);var card=Card(layout);card.Margin=new Thickness(12);dialog.Content=card;
    dialog.ShowDialog();RefreshKids();
 }

 void ExcelActions(){
    var dialog=LocalDialog("ورود و قالب اکسل",365);
    dialog.SizeToContent=SizeToContent.Height;dialog.ResizeMode=ResizeMode.NoResize;
    var body=new StackPanel();body.Children.Add(Heading("ورود دانش‌آموزان از اکسل",17));
    body.Children.Add(new TextBlock{Text="نام‌ها را در ستون اولِ برگهٔ اول وارد کنید.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,8,4,8)});
    body.Children.Add(Button("انتخاب فایل اکسل",()=>{dialog.Close();Import();}));
    body.Children.Add(Button("ذخیرهٔ قالب نمونه",()=>{dialog.Close();SaveTemplate();}));
    var card=Card(body);card.Margin=new Thickness(12);dialog.Content=card;dialog.ShowDialog();
 }

 FrameworkElement BuildPlanTools(){
    var body=new StackPanel();planContext=Heading("",15);body.Children.Add(planContext);
    var generate=Button("جانمایی تصادفی",Generate);generate.Background=Paint(48,91,209);generate.Foreground=Brushes.White;
    body.Children.Add(generate);body.Children.Add(Button("ذخیرهٔ جانمایی",SavePlan));
    body.Children.Add(Heading("جانمایی‌های ذخیره‌شده"));
    Combo(plans,248);body.Children.Add(plans);body.Children.Add(Button("باز کردن",OpenPlan));
    body.Children.Add(Heading("خروجی"));
    var bw=new CheckBox{Content="خروجی سیاه‌وسفید",Style=OutputCheckStyle(),Margin=new Thickness(8)};
    bw.Click+=(o,e)=>{mono=bw.IsChecked==true;Draw();};body.Children.Add(bw);
    var output=Row(body);
    output.Children.Add(Button("عکس PNG",()=>Export(false)));output.Children.Add(Button("PDF",()=>Export(true)));
    manualButton=Button("ویرایش دستی جای دانش‌آموزان",ToggleManualSeats);
    body.Children.Insert(2,manualButton);
    manualStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=mutedColor,Margin=new Thickness(4)};
    body.Children.Insert(3,manualStatus);
    return body;
 }
 void SavePlan(){
    if(seats==null){Note("ابتدا جانمایی کنید.");return;}
    if(!ArrangementIsValid()){Note("ملاحظات این جانمایی را بررسی و جای دانش‌آموزان را اصلاح کنید.");return;}
    var name=Ask("نام جانمایی");if(name==null)return;
    var snapshot=new Plan{Name=name,Room=Copy(room),Group=Copy(group),Seats=(int[])seats.Clone()};
    data.Plans.Add(snapshot);plans.Items.Add(snapshot);plans.SelectedItem=snapshot;Save();
 }
 void ShowPage(int index){
    if(index==activeIndex)return;
    bool animate=activeIndex>=0;
    activeIndex=index;if(marking){marking=false;Draw();}if(index!=2&&manualSeats){manualSeats=false;swap=-1;Draw();}
    for(int i=0;i<navigation.Length;i++)navigation[i].Foreground=i==index?Brushes.White:textColor;
    SlideTab(animate);
    inspectorBody.Content=pages[index];
    inspectorBody.ScrollToTop();
    if(animate)FadeIn(inspectorBody);
 }
 readonly SolidColorBrush shellColor=Paint(238,242,248), surfaceColor=Paint(255,255,255),
    edgeColor=Paint(211,221,235), textColor=Paint(25,41,61), mutedColor=Paint(71,85,105),
    fieldColor=Paint(245,248,253), accentColor=Paint(48,91,209), hoverColor=Paint(224,234,254);
 readonly System.Windows.Threading.DispatcherTimer themeTimer=new System.Windows.Threading.DispatcherTimer{
    Interval=TimeSpan.FromSeconds(2)
 };
 Border activeTab;
 Grid tabTrack;
 int activeIndex=-1;
 bool? appliedDark;
 const string AppTitle="سامانه جا نمایی کلاسی";

 sealed class ThemeColor : DependencyObject {
    public static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(Color),typeof(ThemeColor));
    public Color Value{get{return (Color)GetValue(ValueProperty);}set{SetValue(ValueProperty,value);}}
 }
 readonly Dictionary<SolidColorBrush,ThemeColor> themeSources=new Dictionary<SolidColorBrush,ThemeColor>();
 void BindThemeBrush(SolidColorBrush brush){
    var source=new ThemeColor{Value=brush.Color};
    // A data-bound brush stays editable when WPF seals a control template.
    System.Windows.Data.BindingOperations.SetBinding(brush,SolidColorBrush.ColorProperty,
        new System.Windows.Data.Binding("Value"){Source=source,Mode=System.Windows.Data.BindingMode.OneWay});
    themeSources.Add(brush,source);
 }
 void ConfigureTheme(){
    foreach(var brush in new[]{shellColor,surfaceColor,edgeColor,textColor,mutedColor,fieldColor,hoverColor})BindThemeBrush(brush);
    Resources.Add("Field",fieldColor);Resources.Add("Surface",surfaceColor);
    Resources.Add("Edge",edgeColor);Resources.Add("Ink",textColor);Resources.Add("HoverFill",hoverColor);
    Resources.Add(typeof(ComboBox),DropDownStyle());
    foreach(Type type in new[]{typeof(ListBox),typeof(TextBox)}){
        var style=new Style(type);
        style.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Field")));
        style.Setters.Add(new Setter(Control.BorderBrushProperty,new DynamicResourceExtension("Edge")));
        style.Setters.Add(new Setter(Control.ForegroundProperty,new DynamicResourceExtension("Ink")));
        Resources.Add(type,style);
    }
    themeTimer.Tick+=(o,e)=>{if(data.Theme==0)ApplyTheme();};
    themeTimer.Start();
    Closed+=(o,e)=>themeTimer.Stop();
    ApplyTheme();
 }
 void ApplyTheme(){
    bool dark=data.Theme==2||data.Theme==0&&SystemPrefersDark();
    if(appliedDark==dark)return;
    appliedDark=dark;
    themeSources[shellColor].Value=dark?Color.FromRgb(19,24,34):Color.FromRgb(238,242,248);
    themeSources[surfaceColor].Value=dark?Color.FromRgb(29,36,49):Colors.White;
    themeSources[edgeColor].Value=dark?Color.FromRgb(62,75,95):Color.FromRgb(211,221,235);
    themeSources[textColor].Value=dark?Color.FromRgb(239,244,253):Color.FromRgb(25,41,61);
    themeSources[mutedColor].Value=dark?Color.FromRgb(173,190,215):Color.FromRgb(71,85,105);
    themeSources[fieldColor].Value=dark?Color.FromRgb(37,47,63):Color.FromRgb(245,248,253);
    themeSources[hoverColor].Value=dark?Color.FromRgb(54,75,113):Color.FromRgb(224,234,254);
 }
 static bool SystemPrefersDark(){
    try{
        return object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0);
    }catch(System.Security.SecurityException){return false;}
    catch(UnauthorizedAccessException){return false;}
    catch(IOException){return false;}
 }
 FrameworkElement BuildTabs(){
    tabTrack=new Grid{FlowDirection=FlowDirection.LeftToRight,ClipToBounds=true};
    activeTab=new Border{Background=accentColor,CornerRadius=new CornerRadius(8),Margin=new Thickness(3,0,0,0),
        HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false,RenderTransform=new TranslateTransform()};
    tabTrack.Children.Add(activeTab);
    var nav=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,FlowDirection=FlowDirection.RightToLeft};
    string[] titles={"کلاس","ملاحظات","جانمایی"};
    navigation=titles.Select((label,index)=>Button(label,()=>ShowPage(index))).ToArray();
    foreach(var tab in navigation){
        tab.Padding=new Thickness(2,8,2,8);tab.Margin=new Thickness(3,0,3,0);
        tab.Background=Brushes.Transparent;tab.BorderBrush=Brushes.Transparent;nav.Children.Add(tab);
    }
    tabTrack.Children.Add(nav);tabTrack.SizeChanged+=(o,e)=>SlideTab(false);
    return new Border{Child=tabTrack,Background=fieldColor,BorderBrush=edgeColor,BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(12),Padding=new Thickness(4),Margin=new Thickness(0,12,0,10)};
 }
 void SlideTab(bool animate){
    if(activeIndex<0||tabTrack.ActualWidth<=0)return;
    double step=tabTrack.ActualWidth/navigation.Length;
    activeTab.Width=Math.Max(0,step-6);
    double target=(navigation.Length-1-activeIndex)*step;
    MoveTabIndicator(activeTab,target,animate);
 }
 static void MoveTabIndicator(Border indicator,double target,bool animate){
    var shift=(TranslateTransform)indicator.RenderTransform;
    double from=shift.X;
    shift.BeginAnimation(TranslateTransform.XProperty,null);shift.X=target;
    if(animate&&SystemParameters.ClientAreaAnimation){
        shift.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(from,target,
            TimeSpan.FromMilliseconds(210)){
                EasingFunction=new System.Windows.Media.Animation.CubicEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseOut},
                FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop
            });
    }
 }
 static void FadeIn(UIElement element){
    if(!SystemParameters.ClientAreaAnimation)return;
    element.BeginAnimation(UIElement.OpacityProperty,
        new System.Windows.Media.Animation.DoubleAnimation(.48,1,TimeSpan.FromMilliseconds(180)));
 }
 static Style DropDownStyle(){
    return (Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
      <Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/>
      <Setter Property=""ItemContainerStyle""><Setter.Value><Style TargetType=""ComboBoxItem"">
        <Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/>
        <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ComboBoxItem"">
          <Border x:Name=""Option"" Background=""Transparent"" CornerRadius=""6"" Padding=""9,6""><ContentPresenter/></Border>
          <ControlTemplate.Triggers>
            <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""Option"" Property=""Background"" Value=""{DynamicResource Field}""/></Trigger>
            <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""Option"" Property=""Background"" Value=""{DynamicResource HoverFill}""/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
      </Style></Setter.Value></Setter>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ComboBox"">
        <Grid FlowDirection=""LeftToRight"">
          <ToggleButton Focusable=""False"" ClickMode=""Press"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
            <ToggleButton.Template><ControlTemplate TargetType=""ToggleButton"">
              <Border x:Name=""FieldBorder"" Background=""{DynamicResource Field}"" BorderBrush=""{DynamicResource Edge}"" BorderThickness=""1"" CornerRadius=""8"" Padding=""10,5"">
                <DockPanel LastChildFill=""False""><Path DockPanel.Dock=""Right"" Data=""M 0,0 L 4,4 L 8,0"" Stroke=""{DynamicResource Ink}"" StrokeThickness=""1.5"" VerticalAlignment=""Center"" Margin=""3,0""/></DockPanel>
              </Border>
              <ControlTemplate.Triggers><Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""FieldBorder"" Property=""Background"" Value=""{DynamicResource HoverFill}""/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></ToggleButton.Template>
          </ToggleButton>
          <ContentPresenter IsHitTestVisible=""False"" FlowDirection=""RightToLeft"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""10,0,30,0""
            Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""/>
          <Popup FlowDirection=""RightToLeft"" x:Name=""PART_Popup"" AllowsTransparency=""True"" Placement=""Bottom"" PopupAnimation=""Fade"" IsOpen=""{TemplateBinding IsDropDownOpen}"">
            <Border MinWidth=""{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}"" MaxHeight=""{TemplateBinding MaxDropDownHeight}""
              Margin=""0,4,0,0"" Background=""{DynamicResource Surface}"" BorderBrush=""{DynamicResource Edge}"" BorderThickness=""1"" CornerRadius=""9"" Padding=""4"">
              <ScrollViewer VerticalScrollBarVisibility=""Auto""><ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/></ScrollViewer>
            </Border>
          </Popup>
        </Grid>
      </ControlTemplate></Setter.Value></Setter>
      <Style.Triggers><Trigger Property=""IsEnabled"" Value=""False""><Setter Property=""Opacity"" Value="".6""/></Trigger></Style.Triggers>
    </Style>");
 }
 FrameworkElement ThemePicker(){
    var row=new DockPanel{Margin=new Thickness(0,5,0,0)};
    var label=Heading("ظاهر برنامه",13);DockPanel.SetDock(label,Dock.Right);row.Children.Add(label);
    var choice=new ComboBox{MinHeight=31,Margin=new Thickness(4)};
    foreach(var item in new[]{"طبق سیستم","روز","شب"})choice.Items.Add(item);
    choice.SelectedIndex=Math.Max(0,Math.Min(2,data.Theme));
    choice.SelectionChanged+=(o,e)=>{
        if(choice.SelectedIndex<0)return;
        int previous=data.Theme;
        data.Theme=choice.SelectedIndex;
        try{Save();}catch(Exception ex){data.Theme=previous;Note(ex.Message);}
        ApplyTheme();
    };
    row.Children.Add(choice);return row;
 }
 void Manage<T>(string title,IList<T> entries,ComboBox picker,Func<T,string> getName,Action<T,string> rename,bool isRoom) where T:class{
    var dialog=new Window{Title=title,Owner=this,Width=430,Height=Math.Min(620,SystemParameters.WorkArea.Height-32),
        WindowStartupLocation=WindowStartupLocation.CenterOwner,FlowDirection=FlowDirection.RightToLeft,
        Background=surfaceColor,Foreground=textColor,FontFamily=FontFamily,FontSize=14};
    dialog.Resources.Add(typeof(Button),Resources[typeof(Button)]);
    var panel=new DockPanel{Margin=new Thickness(16)};dialog.Content=panel;
    var heading=Heading(title,21);DockPanel.SetDock(heading,Dock.Top);panel.Children.Add(heading);
    var actions=new WrapPanel{Margin=new Thickness(0,8,0,0)};
    DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
    var list=new ListBox{Background=fieldColor,Foreground=textColor,BorderBrush=edgeColor};
    panel.Children.Add(list);
    Action<T> reload=selected=>{
        list.Items.Clear();
        foreach(var entry in entries)list.Items.Add(entry);
        list.SelectedItem=selected;
        if(list.SelectedIndex<0&&list.Items.Count>0)list.SelectedIndex=0;
    };
    reload(picker.SelectedItem as T);
    var open=Button(isRoom?"ویرایش چینش":"باز کردن فهرست",()=>{
        var item=list.SelectedItem as T;if(item==null)return;
        picker.SelectedItem=item;ShowPage(0);dialog.Close();if(!isRoom)OpenRoster();else FadeIn(inspectorBody);
    });
    var edit=Button("ویرایش نام",()=>{
        var item=list.SelectedItem as T;if(item==null)return;
        var name=Ask("ویرایش نام",getName(item),dialog);
        if(string.IsNullOrWhiteSpace(name)||name==getName(item))return;
        rename(item,name);Save();
        var index=picker.Items.IndexOf(item);
        bool selected=ReferenceEquals(picker.SelectedItem,item);
        if(selected){
            // Preserve a current seating result while refreshing the displayed name.
            var result=seats;picker.Items.RemoveAt(index);picker.Items.Insert(index,item);picker.SelectedItem=item;seats=result;
        }else{picker.Items.RemoveAt(index);picker.Items.Insert(index,item);}
        reload(item);Draw();
    });
    var delete=Button("حذف",()=>{
        var item=list.SelectedItem as T;if(item==null)return;
        if(!Prompt(title,"«"+getName(item)+"» حذف شود؟","حذف",dialog))return;
        int index=entries.IndexOf(item);bool selected=ReferenceEquals(picker.SelectedItem,item);
        entries.RemoveAt(index);Save();picker.Items.Remove(item);
        if(selected&&picker.Items.Count>0)picker.SelectedIndex=Math.Min(index,picker.Items.Count-1);
        reload(picker.SelectedItem as T);
    });
    foreach(var button in new[]{open,edit,delete})actions.Children.Add(button);
    list.SelectionChanged+=(o,e)=>{open.IsEnabled=edit.IsEnabled=delete.IsEnabled=list.SelectedItem!=null;};
    open.IsEnabled=edit.IsEnabled=delete.IsEnabled=list.SelectedItem!=null;
    dialog.ShowDialog();
 }
 void EditStudent(){
    var row=kids.SelectedItem as ListBoxItem;
    if(kids.SelectedItems.Count!=1||row==null){Note("یک دانش‌آموز را انتخاب کنید.");return;}
    var student=(Kid)row.Tag;
    var name=Ask("ویرایش نام دانش‌آموز",student.Name);
    if(name!=null){student.Name=name;Save();RefreshKids();Draw();}
 }
 void DeleteStudents(){
    if(group==null||kids.SelectedItems.Count==0){Note("دانش‌آموزان موردنظر را انتخاب کنید.");return;}
    var selected=new HashSet<Kid>(kids.SelectedItems.Cast<ListBoxItem>().Select(row=>(Kid)row.Tag));
    if(!Prompt("حذف از فهرست",selected.Count+" دانش‌آموز از فهرست حذف شوند؟","حذف"))return;
    var positions=new Dictionary<int,int>();var retained=new List<Kid>();
    for(int i=0;i<group.Kids.Count;i++){
        if(selected.Contains(group.Kids[i]))continue;
        positions[i]=retained.Count;retained.Add(group.Kids[i]);
    }
    group.Kids=retained;
    group.SeparationSets=group.SeparationSets.Select(rule=>rule.Where(positions.ContainsKey).Select(i=>positions[i]).ToArray()).Where(rule=>rule.Length>=2).ToList();
    group.Pairs=group.Pairs.Where(pair=>pair.All(positions.ContainsKey))
        .Select(pair=>pair.Select(i=>positions[i]).ToArray()).ToList();
    Changed();
 }
 static FrameworkElement Door(double width,bool mono){
    return new System.Windows.Shapes.Path{
        Data=Geometry.Parse("M 1,65 L 1,1 A 64,64 0 0 1 65,65 Z"),
        Fill=mono?Brushes.White:Paint(222,239,250),
        Stroke=mono?Brushes.Black:Paint(77,94,119),StrokeThickness=1.6,
        StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
        Width=width,Height=width,Stretch=Stretch.Uniform,
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
    };
 }

 void OpenPlan(){var p=plans.SelectedItem as Plan;if(p==null)return; // Restore snapshots as independent working copies.
 var r=Copy(p.Room);var g=Copy(p.Group);r.Name+=" («"+p.Name+"»)";g.Name+=" («"+p.Name+"»)";data.Rooms.Add(r);data.Groups.Add(g);rooms.Items.Add(r);groups.Items.Add(g);rooms.SelectedItem=r;groups.SelectedItem=g;seats=(int[])p.Seats.Clone();ResetHistory();Save();Draw();if(!ArrangementIsValid())Note("این جانمایی ذخیره‌شده با قاعدهٔ جدید مجاورت ناسازگار است. آن را دستی اصلاح کنید یا دوباره جانمایی بگیرید.");}
 void NeedRoom(){if(room==null)throw new Exception("ابتدا یک کلاس بسازید.");}
 void NeedGroup(){if(group==null)throw new Exception("ابتدا یک فهرست بسازید.");}
 static FrameworkElement Glasses(double width){
    var icon=new System.Windows.Shapes.Path{
        Data=Geometry.Parse("M 2,7 A 4,4 0 1 1 10,7 A 4,4 0 1 1 2,7 M 14,7 A 4,4 0 1 1 22,7 A 4,4 0 1 1 14,7 M 10,7 Q 12,5 14,7 M 0,5 L 2,6 M 22,6 L 24,5"),
        Stroke=Paint(13,107,96),StrokeThickness=1.6,Stretch=Stretch.Uniform,Width=width,Height=width*.55,
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
    };
    return icon;
 }
 Style frontToggleStyle;
 FrameworkElement PerspectiveSwitch(){
    const double tabWidth=110;
    var track=new Grid{Width=2*tabWidth,FlowDirection=FlowDirection.LeftToRight,ClipToBounds=true};
    var indicator=new Border{Width=tabWidth-6,Background=accentColor,CornerRadius=new CornerRadius(8),
        Margin=new Thickness(3,0,0,0),HorizontalAlignment=HorizontalAlignment.Left,
        IsHitTestVisible=false,RenderTransform=new TranslateTransform()};
    track.Children.Add(indicator);

    Button students=null,teacher=null;
    Action<bool> refresh=animate=>{
        students.Foreground=teacherView?textColor:Brushes.White;
        teacher.Foreground=teacherView?Brushes.White:textColor;
        MoveTabIndicator(indicator,teacherView?0:tabWidth,animate);
    };
    Action<bool> select=isTeacher=>{
        if(teacherView==isTeacher)return;
        teacherView=isTeacher;
        swap=-1;
        refresh(true);
        Draw();
    };
    students=Button("نمای دانش‌آموزان",()=>select(false));
    teacher=Button("نمای معلم",()=>select(true));
    var tabs=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,FlowDirection=FlowDirection.RightToLeft};
    foreach(var tab in new[]{students,teacher}){
        tab.Padding=new Thickness(2,8,2,8);
        tab.Margin=new Thickness(3,0,3,0);
        tab.Background=Brushes.Transparent;
        tab.BorderBrush=Brushes.Transparent;
        tabs.Children.Add(tab);
    }
    track.Children.Add(tabs);
    refresh(false);
    return new Border{Child=track,Padding=new Thickness(4),Margin=new Thickness(3),
        Background=fieldColor,BorderBrush=edgeColor,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12)};
 }
 Style FrontToggleStyle(){
    if(frontToggleStyle!=null)return frontToggleStyle;
    frontToggleStyle=(Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ToggleButton"">
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ToggleButton"">
        <Border x:Name=""Track"" Width=""36"" Height=""22"" Background=""#64748B"" BorderBrush=""Transparent"" BorderThickness=""1"" CornerRadius=""11"" FlowDirection=""LeftToRight"">
          <Ellipse x:Name=""Thumb"" Width=""16"" Height=""16"" Fill=""White"" HorizontalAlignment=""Left"" VerticalAlignment=""Center"">
            <Ellipse.RenderTransform><TranslateTransform X=""2""/></Ellipse.RenderTransform>
          </Ellipse>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsChecked"" Value=""True"">
            <Setter TargetName=""Track"" Property=""Background"" Value=""#137F72""/>
            <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName=""Thumb"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(TranslateTransform.X)"" To=""16"" Duration=""0:0:0.14""/></Storyboard></BeginStoryboard></Trigger.EnterActions>
            <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName=""Thumb"" Storyboard.TargetProperty=""(UIElement.RenderTransform).(TranslateTransform.X)"" To=""2"" Duration=""0:0:0.14""/></Storyboard></BeginStoryboard></Trigger.ExitActions>
          </Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Track"" Property=""BorderBrush"" Value=""#172554""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>");
    return frontToggleStyle;
 }
 void RefreshKids(){
    rosterRows.Clear();
    if(group!=null)foreach(var student in group.Kids)rosterRows.Add(StudentRow(student,null));
    RefreshFrontSummary();RefreshStudentFilter();
 }
 ListBoxItem StudentRow(Kid student,Window owner){
    var toggle=new System.Windows.Controls.Primitives.ToggleButton{
        IsChecked=student.Front,Style=FrontToggleStyle(),ToolTip="نیاز به دید مناسب",Margin=new Thickness(3)
    };
    System.Windows.Automation.AutomationProperties.SetName(toggle,"نیاز به دید مناسب: "+student.Name);
    var row=new DockPanel{Margin=new Thickness(1,3,1,3)};
    DockPanel.SetDock(toggle,Dock.Right);row.Children.Add(toggle);
    var glasses=Glasses(19);glasses.Margin=new Thickness(3,0,2,0);glasses.Opacity=student.Front?1:.27;
    DockPanel.SetDock(glasses,Dock.Right);row.Children.Add(glasses);
    toggle.Click+=(o,e)=>{
        var previous=student.Front;student.Front=toggle.IsChecked==true;
        try{Save();}catch(Exception ex){student.Front=previous;toggle.IsChecked=previous;Prompt(AppTitle,ex.Message,null,owner);return;}
        ClearSeatResult();ResetHistory();RefreshFrontSummary();Draw();
        glasses.BeginAnimation(UIElement.OpacityProperty,null);
        glasses.Opacity=student.Front?1:.27;if(student.Front)FadeIn(glasses);
    };
    var name=new TextBlock{Text=student.Name,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4)};
    name.ToolTip=student.Name;row.Children.Add(name);
    return new ListBoxItem{Tag=student,Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 }
 void ClearSeatResult(){seats=null;swap=-1;manualSeats=false;}

 void Note(string message){Prompt(AppTitle,message);}
 bool Prompt(string title,string message,string accept=null,Window owner=null){
    if(owner==null)owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.IsActive)??this;
    var dialog=new Window{Title=title,Width=420,SizeToContent=SizeToContent.Height,MaxHeight=620,
        WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
        ShowInTaskbar=false,FlowDirection=FlowDirection.RightToLeft,FontFamily=FontFamily,FontSize=14,
        Background=shellColor,Foreground=textColor};
    if(owner.IsLoaded)dialog.Owner=owner;
    dialog.Resources.Add(typeof(Button),Resources[typeof(Button)]);
    var body=new StackPanel();
    body.Children.Add(Heading(title,19));
    body.Children.Add(new ScrollViewer{MaxHeight=480,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        Margin=new Thickness(4,8,4,8),Content=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap}});
    var actions=Row(body);
    if(accept!=null){
        var yes=Button(accept,()=>dialog.DialogResult=true);
        yes.Background=accentColor;yes.Foreground=Brushes.White;actions.Children.Add(yes);
    }
    var close=Button(accept==null?"باشه":"انصراف",()=>dialog.DialogResult=false);
    close.IsCancel=true;close.IsDefault=true;actions.Children.Add(close);
    var card=Card(body);card.Margin=new Thickness(14);dialog.Content=card;
    dialog.Loaded+=(o,e)=>{close.Focus();FadeIn(card);};
    return dialog.ShowDialog()==true;
 }
 void ConfigureShortcuts(){
    KeyDown+=(o,e)=>{
        if(e.Handled)return;
        if(map.IsMouseCaptureWithin){
            if(e.Key==Key.Escape&&map.IsMouseCaptured)map.ReleaseMouseCapture();
            e.Handled=true;return;
        }
        var modifiers=Keyboard.Modifiers;
        int tab=e.Key==Key.D1?0:e.Key==Key.D2?1:e.Key==Key.D3?2:-1;
        if(modifiers==ModifierKeys.Control&&tab>=0){ShowPage(tab);e.Handled=true;return;}
        if(modifiers==ModifierKeys.None&&e.Key==Key.F1){ShowShortcuts();e.Handled=true;return;}
        if(e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase)return;
        bool onMap=activeIndex==0||map.IsKeyboardFocusWithin;
        Action action=null;
        if(modifiers==ModifierKeys.Control){
            switch(e.Key){
                case Key.D: if(onMap&&selection.Count>0)action=Duplicate;break;
                case Key.A: if(onMap&&room!=null)action=SelectDesks;break;
                case Key.I: action=()=>{ShowPage(0);Import();};break;
                case Key.Z: action=()=>Travel(-1);break;
                case Key.Y: action=()=>Travel(1);break;
                case Key.N: action=()=>{ShowPage(0);NewRoom();};break;
                case Key.E: action=()=>{ShowPage(2);ExportActions();};break;
                case Key.S: action=()=>{ShowPage(2);SavePlan();};break;
                case Key.Enter: action=()=>{ShowPage(2);Generate();};break;
            }
        }else if(modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.Z)action=()=>Travel(1);
        else if(modifiers==ModifierKeys.None&&e.Key==Key.Escape&&marking)action=ToggleMarking;
        else if(modifiers==ModifierKeys.None&&e.Key==Key.Escape&&manualSeats)action=()=>{if(swap>=0){swap=-1;Draw();}else ToggleManualSeats();};
        else if(modifiers==ModifierKeys.None&&onMap){
            if(e.Key==Key.V&&selection.Any(i=>Count(i)>0))action=MarkFront;
            if(e.Key==Key.E&&selection.Count>1)action=()=>Align(true);
            if(e.Key==Key.C&&selection.Count>1)action=()=>Align(false);
            if(e.Key==Key.Delete&&selection.Count>0)action=DeleteSelection;
            if(e.Key==Key.Escape&&selection.Count>0)action=()=>{selection.Clear();PaintSelection();};
        }
        if(action==null)return;
        e.Handled=true;
        try{action();}catch(Exception ex){Note(ex.Message);}
    };
 }
 void SelectDesks(){
    NeedRoom();selection.Clear();selection.UnionWith(room.Items.Where(i=>Count(i)>0));Draw();map.Focus();
 }
 FrameworkElement BuildGuide(StackPanel shortcuts){
    var layout=new DockPanel{Margin=new Thickness(14),FlowDirection=FlowDirection.RightToLeft};
    var menu=new StackPanel{Width=153,Margin=new Thickness(0,0,10,0)};
    var rail=new ScrollViewer{Content=menu,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    DockPanel.SetDock(rail,Dock.Left);layout.Children.Add(rail);
    var reader=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    layout.Children.Add(reader);
    var links=new List<Button>();
    StackPanel page=null;
    Action<string> chapter=title=>{
        var content=new StackPanel{Margin=new Thickness(10,0,10,12)};
        content.Children.Add(Heading(title,20));page=content;
        Button link=null;
        Action show=()=>{
            foreach(var b in links){b.Background=surfaceColor;b.Foreground=textColor;}
            link.Background=Paint(48,91,209);link.Foreground=Brushes.White;
            reader.Content=content;reader.ScrollToTop();
        };
        link=Button(title,show);link.MinHeight=42;links.Add(link);menu.Children.Add(link);
        if(links.Count==1)show();
    };
    Action<object,string> entry=(symbol,description)=>{
        var line=new DockPanel{Margin=new Thickness(0,11,0,11)};
        var label=symbol as string;
        bool isStep=label!=null&&label.Length==1&&char.IsDigit(label[0]);
        var icon=symbol as FrameworkElement??new TextBlock{Text=symbol.ToString(),FontSize=19,Foreground=textColor,TextAlignment=TextAlignment.Center};
        icon.VerticalAlignment=VerticalAlignment.Center;icon.HorizontalAlignment=HorizontalAlignment.Center;
        var box=new Border{Child=icon,Width=46,Height=42,VerticalAlignment=VerticalAlignment.Top,FlowDirection=FlowDirection.LeftToRight,
            Background=fieldColor,BorderBrush=edgeColor,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(9)};
        if(isStep){
            box.Child=new TextBlock{Text="گام "+label,FontSize=12,FontWeight=FontWeights.SemiBold,
                FlowDirection=FlowDirection.RightToLeft,Foreground=Brushes.White,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            box.Background=accentColor;
            box.BorderThickness=new Thickness(0);
            box.CornerRadius=new CornerRadius(15);
            box.Height=30;
            box.Margin=new Thickness(0,6,0,0);
        }
        DockPanel.SetDock(box,Dock.Left);line.Children.Add(box);
        line.Children.Add(new TextBlock{Text=description,Foreground=textColor,TextWrapping=TextWrapping.Wrap,
            LineHeight=28,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
            Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center});
        page.Children.Add(line);
    };
    chapter("شروع سریع");
    entry("۱","در تب «کلاس» یک کلاس و یک فهرست بسازید یا از فهرست‌های ذخیره‌شده انتخاب کنید. اسامی را تک‌تک یا از اکسل وارد کنید.");
    entry("۲","از نوار چپ، تخته و میزها را اضافه کنید و با ماوس بچینید. تعداد صندلی‌ها بالای نقشه دیده می‌شود.");
    entry("۳","در «ملاحظات» نیاز به دید مناسب و گروه‌هایی را که نباید کنار هم بنشینند مشخص کنید. اگر محدودیتی ندارید، این مرحله را رد کنید.");
    entry("۴","در «جانمایی» چیدمان تصادفی بگیرید، در صورت نیاز جای افراد را تغییر دهید و نتیجه را ذخیره یا چاپ کنید.");
    entry("⌄","از «ظاهر برنامه» روز، شب یا پیروی از تنظیمات سیستم را انتخاب کنید. دکمهٔ کم‌رنگ فعلاً در دسترس نیست. برای دیدن نام ابزار، ماوس را روی آن نگه دارید.");
    entry("?","برای جزئیات، بخش مربوط را از کنار همین پنجره انتخاب کنید. برای بستن راهنما Esc یا F1 را بزنید.");
    chapter("کلاس و اسامی");
    entry("+","«کلاس جدید» نقشه‌ای خالی می‌سازد. «فهرست جدید» برای اسامی است. این دو مستقل‌اند و می‌توانید یک نقشه را برای چند فهرست استفاده کنید.");
    entry(GearIcon(),"در «مدیریت» مورد دلخواه را انتخاب کنید. می‌توانید نامش را تغییر دهید، آن را برای ویرایش باز کنید یا حذف کنید. تغییرات نقشه و فهرست روی همین رایانه ذخیره می‌شوند.");
    entry("۱","در «مشاهدهٔ اسامی» با «افزودن نفر» نام وارد کنید. برای ویرایش یا حذف، نام را جست‌وجو و ردیفش را انتخاب کنید.");
    entry("۲","در «اکسل…» قالب نمونه را ذخیره کنید. در ستون اول برگهٔ اول، زیر عنوان، هر نام را در یک ردیف بنویسید و فایل را با پسوند xlsx ذخیره کنید.");
    entry("۳","«انتخاب فایل اکسل» را بزنید و پیش‌نمایش را بررسی کنید. با تأیید، نام‌ها به فهرست فعلی اضافه می‌شوند. یک فایل را دوبار وارد نکنید.");
    entry("!","پیش از تغییر کلاس، فهرست یا ملاحظات، نتیجهٔ دلخواه را با «ذخیرهٔ جانمایی» نگه دارید.");
    chapter("ساخت نقشه");
    entry(Preview(Board),"تخته را در نمای دانش‌آموز بالای نقشه بگذارید.");
    entry(Preview("ورودی"),"ورودی کلاس را کنار دیوار دلخواه بگذارید و جهت بازشدن در را با چرخش تنظیم کنید.");
    entry(Preview("میز معلم"),"میز معلم را بکشید و در محل دلخواه رها کنید. این میز جزو ظرفیت دانش‌آموزان نیست.");
    entry(Preview(Single),"میز تک‌نفره یک صندلی دارد.");
    entry(Preview(Double),"میز دونفره دو صندلی مستقل دارد. میز به‌صورت یک‌جا حرکت می‌کند.");
    entry("▦","برای ساخت چند ردیف منظم، نوع میز، تعداد ردیف‌ها و میزهای هر ردیف را وارد کنید. ظرفیت را بررسی کنید و «افزودن میزها» را بزنید. اگر جا نیست، گروه کوچک‌تری بسازید.");
    entry("▰▱","بالای نقشه دو تب «نمای دانش‌آموزان» و «نمای معلم» قرار دارند. تب آبی نمای فعال را نشان می‌دهد. در نمای دانش‌آموزان، تخته بالای نقشه است. در نمای معلم، نقشه ۱۸۰ درجه می‌چرخد و تخته پایین قرار می‌گیرد. نوشته‌ها صاف می‌مانند و خروجی با نمای فعال ساخته می‌شود.");
    chapter("ویرایش نقشه");
    entry("▣","این دکمه همهٔ میزهای دانش‌آموزان را انتخاب می‌کند. برای چند وسیله از فضای خالی دور مرکز آن‌ها کادر بکشید یا با Ctrl روی هر کدام کلیک کنید. برای لغو انتخاب روی فضای خالی بزنید.");
    entry("↗","دور وسایل منتخب هالهٔ آبی دیده می‌شود. آن‌ها را با ماوس یا کلیدهای جهت‌دار حرکت دهید. با Shift گام حرکت ۱۰ برابر می‌شود.");
    entry("↔","دو یا چند وسیله را در یک ردیف افقی با فاصلهٔ منظم می‌چیند.");
    entry("↕","دو یا چند وسیله را در یک ستون عمودی با فاصلهٔ منظم می‌چیند.");
    entry(CenterIcon(false),"گروه را بین لبه‌های چپ و راست وسط‌چین می‌کند. فاصلهٔ وسایل از هم ثابت می‌ماند.");
    entry(CenterIcon(true),"گروه را بین بالا و پایین نقشه وسط‌چین می‌کند. برای مرکز نقشه هر دو دکمه را بزنید.");
    entry("↻","هر وسیلهٔ منتخب را ۹۰ درجه می‌چرخاند. پس از چرخش یا تراز، هم‌پوشانی میزها را بررسی کنید.");
    entry("⧉","یک نسخه از انتخاب در فضای خالی می‌سازد. صندلی‌های جدید خالی‌اند، اما علامت دید مناسب کپی می‌شود.");
    entry("×","وسایل منتخب را از نقشه حذف می‌کند.");
    entry("↶ ↷","بازگردانی و انجام دوباره تا ۸۰ تغییر نقشه و جانمایی را پوشش می‌دهند. با تغییر کلاس یا فهرست، تاریخچه از نو شروع می‌شود.");
    chapter("ملاحظات");
    entry(Glasses(26),"در «انتخاب دانش‌آموزان» کلید کنار نام را روشن کنید. عینک پررنگ یعنی دانش‌آموز به دید مناسب نیاز دارد. همین کلید در فهرست اسامی هم هست.");
    entry("۱","«انتخاب صندلی‌ها روی نقشه» را بزنید. روی هر صندلی دلخواه کلیک کنید. کلیک دوباره علامت را برمی‌دارد. در پایان Esc یا «پایان انتخاب» را بزنید.");
    entry(Glasses(26),"برای علامت‌گذاری یک‌جای همهٔ صندلی‌های چند میز، میزها را انتخاب کنید و عینک نوار چپ را بزنید. اگر همه علامت دارند، علامت‌ها برداشته می‌شوند.");
    entry("۲","صندلیِ دارای دید مناسب در نقشهٔ رنگی سبز روشن است و وقتی خالی باشد عینک دارد. تعداد این صندلی‌ها باید دست‌کم برابر تعداد افراد نیازمند باشد.");
    entry(SeparationIcon(),"در «مجاور نباشند» حداقل دو نفر را انتخاب و «ثبت گروه» را بزنید. برای گروه بعدی تکرار کنید. برای اصلاح یا حذف، گروه ثبت‌شده را انتخاب کنید.");
    entry("۳","هیچ دو عضو یک گروه نباید هم‌میز یا همسایهٔ مستقیم در چپ، راست، جلو یا عقب باشند. این قاعده بین دو میز هم برقرار است. در ردیف‌های منظم، صندلی‌های مورب مجاور نیستند.");
    chapter("جانمایی و خروجی");
    entry("۱","«جانمایی تصادفی» را بزنید. برای نتیجهٔ دیگر دوباره بزنید. اگر نتیجه‌ای پیدا نشد، ظرفیت، تعداد صندلی‌های دارای دید مناسب و گروه‌های عدم مجاورت را بررسی کنید.");
    entry("۲","«ویرایش دستی جای دانش‌آموزان» را بزنید. روی نام اول و سپس صندلی مقصد کلیک کنید. انتخاب اول زرد می‌شود. مقصد خالی یعنی انتقال و مقصد پُر یعنی تعویض. جابه‌جایی خلاف ملاحظات پذیرفته نمی‌شود.");
    entry("۳","با Esc انتخاب اول را لغو کنید. با «پایان ویرایش دستی» از این حالت خارج شوید. برای نگه‌داشتن نتیجه، «ذخیرهٔ جانمایی» را بزنید و نام بدهید.");
    entry("۴","از «جانمایی‌های ذخیره‌شده» یک مورد را انتخاب و «باز کردن» را بزنید. نسخه‌ای مستقل از نقشه و فهرست برای ویرایش ساخته می‌شود.");
    entry("☑","نمای معلم یا دانش‌آموز را انتخاب کنید. برای چاپ تک‌رنگ «خروجی سیاه‌وسفید» را بزنید. عکس PNG یا PDF را انتخاب کنید. علامت عینک روی خروجی نمی‌آید.");
    entry("↑","در پنجرهٔ فایل، پوشه را با دوبار کلیک باز کنید. فلش بالا به پوشهٔ بالاتر می‌رود. مسیر و نام فایل را بررسی و ذخیره کنید. برای چاپ، PDF را باز کنید.");
    chapter("میان‌برها");page.Children.Add(shortcuts);
    return layout;
 }
 void ShowShortcuts(){
    var dialog=LocalDialog("راهنمای برنامه",Math.Min(790,SystemParameters.WorkArea.Width-30));
    dialog.Height=Math.Min(790,SystemParameters.WorkArea.Height-32);
    var table=new StackPanel{Margin=new Thickness(16)};
    Action<string,string> row=(label,keys)=>{
        var line=new DockPanel{Margin=new Thickness(2,3,2,3)};
        var key=new Border{Width=160,Background=surfaceColor,BorderBrush=edgeColor,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(7),Padding=new Thickness(5),
            Child=new TextBlock{Text=keys,FlowDirection=FlowDirection.LeftToRight,TextAlignment=TextAlignment.Center,Foreground=textColor,FontWeight=FontWeights.SemiBold}};
        DockPanel.SetDock(key,Dock.Right);line.Children.Add(key);
        line.Children.Add(new TextBlock{Text=label,Margin=new Thickness(8,0,8,0),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap});
        table.Children.Add(line);
    };
    table.Children.Add(Heading("نقشه و جانمایی",18));
    row("بازگردانی","Ctrl + Z");row("انجام دوباره","Ctrl + Y");row("انجام دوباره","Ctrl + Shift + Z");
    row("کادر انتخاب از فضای خالی","کشیدن ماوس");row("افزودن به انتخاب","Ctrl + کلیک / کادر");
    row("تکثیر انتخاب","Ctrl + D");row("حرکت دقیق روی نقشه","← ↑ ↓ →");
    row("حرکت با گام بزرگ‌تر","Shift + ← ↑ ↓ →");
    row("انتخاب همهٔ میزها","Ctrl + A");row("تراز ردیف / ستون","E / C");
    row("دید مناسب برای میزهای منتخب","V");row("حذف وسایل منتخب","Delete");
    row("لغو انتخاب یا پایان ویرایش","Esc");
    table.Children.Add(Heading("کلاس و فایل‌ها",18));
    row("کلاس جدید","Ctrl + N");row("ورود اکسل","Ctrl + I");row("جانمایی تصادفی","Ctrl + Enter");
    row("ذخیرهٔ جانمایی","Ctrl + S");row("خروجی تصویر یا PDF","Ctrl + E");
    row("کلاس، ملاحظات، جانمایی","Ctrl + 1 / 2 / 3");row("راهنمای برنامه","F1");
    dialog.Content=BuildGuide(table);
    dialog.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Escape||e.Key==Key.F1)dialog.Close();};
    dialog.ShowDialog();
 }

 Style OutputCheckStyle(){
    var style=(Style)System.Windows.Markup.XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""CheckBox"">
      <Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/>
      <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""CheckBox"">
        <StackPanel Orientation=""Horizontal"" Background=""Transparent"">
          <Border x:Name=""Box"" Width=""20"" Height=""20"" VerticalAlignment=""Center"" Background=""{DynamicResource Field}"" BorderBrush=""{DynamicResource Edge}"" BorderThickness=""1"" CornerRadius=""5"">
            <Path x:Name=""Mark"" FlowDirection=""LeftToRight"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Data=""M 0,4 L 4,8 L 11,0"" Stroke=""White"" StrokeThickness=""2"" Visibility=""Collapsed""/>
          </Border>
          <ContentPresenter VerticalAlignment=""Center"" Margin=""8,0,0,0"" RecognizesAccessKey=""True""/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""Box"" Property=""Background"" Value=""#305BD1""/><Setter TargetName=""Mark"" Property=""Visibility"" Value=""Visible""/></Trigger>
          <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Box"" Property=""BorderBrush"" Value=""#80A5FF""/></Trigger>
          <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Box"" Property=""BorderBrush"" Value=""#80A5FF""/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate></Setter.Value></Setter>
    </Style>");
    return style;
 }

 Window LocalDialog(string title,double width){
    var dialog=new Window{Title=title,Width=width,WindowStartupLocation=WindowStartupLocation.CenterOwner,
        ShowInTaskbar=false,FlowDirection=FlowDirection.RightToLeft,FontFamily=FontFamily,FontSize=14,
        Background=shellColor,Foreground=textColor,Icon=Icon};
    var owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(candidate=>candidate.IsActive)??this;
    if(owner.IsLoaded)dialog.Owner=owner;
    foreach(System.Collections.DictionaryEntry resource in Resources)
        dialog.Resources.Add(resource.Key,resource.Value);
    return dialog;
 }
 sealed class LocalEntry{
    public string Path, Name;
    public bool IsFolder;
    public override string ToString(){return IsFolder?"📁  "+Name:Name;}
 }
 string ChooseFile(string title,string extension,bool save,string suggested=null){
    var dialog=LocalDialog(title,620);dialog.Height=Math.Min(680,SystemParameters.WorkArea.Height-32);dialog.MinHeight=400;dialog.MinWidth=460;
    var current=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    if(!Directory.Exists(current))current=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    if(!Directory.Exists(current))current=Directory.GetCurrentDirectory();
    var root=new DockPanel();var card=Card(root);card.Margin=new Thickness(13);dialog.Content=card;
    var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
    header.Children.Add(Heading(title,19));
    var nav=Row(header);
    var address=new TextBox{FlowDirection=FlowDirection.LeftToRight,Padding=new Thickness(6),Margin=new Thickness(3)};
    var items=new ListBox{Margin=new Thickness(3)};
    var status=new TextBlock{Foreground=mutedColor,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
    var fileName=new TextBox{Text=SafeName(suggested??""),Padding=new Thickness(6),Margin=new Thickness(3)};
    string result=null;
    Action<string> navigate=path=>{
        try{
            var folder=Path.GetFullPath(path.Trim().Trim('"'));
            var directories=Directory.GetDirectories(folder).OrderBy(p=>p,StringComparer.CurrentCultureIgnoreCase);
            var files=Directory.GetFiles(folder).Where(p=>string.Equals(Path.GetExtension(p),extension,StringComparison.OrdinalIgnoreCase))
                .OrderBy(p=>p,StringComparer.CurrentCultureIgnoreCase);
            var entries=directories.Select(p=>new LocalEntry{Path=p,Name=Path.GetFileName(p),IsFolder=true})
                .Concat(files.Select(p=>new LocalEntry{Path=p,Name=Path.GetFileName(p)})).ToArray();
            current=folder;address.Text=current;items.ItemsSource=entries;
            status.Text=entries.Length==0?"فایل یا پوشه‌ای برای نمایش نیست.":"";
        }catch(Exception ex){
            if(!(ex is IOException||ex is UnauthorizedAccessException||ex is ArgumentException||ex is NotSupportedException))throw;
            status.Text="این مسیر باز نشد. نشانی یا دسترسی پوشه را بررسی کنید.";
        }
    };
    nav.Children.Add(Button("↑ پوشهٔ بالاتر",()=>{
        var parent=Directory.GetParent(current);if(parent!=null)navigate(parent.FullName);
    }));
    nav.Children.Add(Button("دسکتاپ",()=>navigate(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory))));
    nav.Children.Add(Button("اسناد",()=>navigate(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments))));
    nav.Children.Add(Button("دانلودها",()=>navigate(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"))));
    nav.Children.Add(Button("رفتن به مسیر",()=>navigate(address.Text)));
    header.Children.Add(address);
    var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
    footer.Children.Add(Heading(save?"نام فایل "+extension:"نام یا مسیر فایل "+extension,13));footer.Children.Add(fileName);
    footer.Children.Add(status);
    var actions=Row(footer);
    Action confirmPath=()=>{
        string input=fileName.Text.Trim().Trim('"');
        if(string.IsNullOrWhiteSpace(input)){status.Text="نام فایل را وارد کنید یا از فهرست انتخاب کنید.";return;}
        string path=Path.GetFullPath(Path.IsPathRooted(input)?input:Path.Combine(current,input));
        if(Directory.Exists(path)){navigate(path);return;}
        if(save&&!path.EndsWith(extension,StringComparison.OrdinalIgnoreCase))path+=extension;
        if(!string.Equals(Path.GetExtension(path),extension,StringComparison.OrdinalIgnoreCase)){
            status.Text="فایل باید پسوند "+extension+" داشته باشد.";return;
        }
        if(!save&&!File.Exists(path)){status.Text="فایل پیدا نشد.";return;}
        if(save&&!Directory.Exists(Path.GetDirectoryName(path))){status.Text="پوشهٔ مقصد پیدا نشد.";return;}
        if(save&&File.Exists(path)&&!Prompt("جایگزینی فایل","«"+Path.GetFileName(path)+"» وجود دارد. جایگزین شود؟","جایگزینی",dialog))return;
        result=path;dialog.DialogResult=true;
    };
    Action commit=()=>{
        try{confirmPath();}
        catch(ArgumentException){status.Text="نام یا مسیر فایل معتبر نیست.";}
        catch(IOException){status.Text="مسیر فایل در دسترس نیست.";}
        catch(NotSupportedException){status.Text="نام یا مسیر فایل معتبر نیست.";}
    };
    actions.Children.Add(Button(save?"ذخیره":"باز کردن",commit));
    var cancel=Button("انصراف",()=>dialog.DialogResult=false);cancel.IsCancel=true;actions.Children.Add(cancel);
    items.SelectionChanged+=(o,e)=>{
        var item=items.SelectedItem as LocalEntry;
        if(item!=null&&!item.IsFolder)fileName.Text=item.Name;
    };
    Action openSelected=()=>{
        var item=items.SelectedItem as LocalEntry;if(item==null)return;
        if(item.IsFolder)navigate(item.Path);else commit();
    };
    items.MouseDoubleClick+=(o,e)=>{if(items.SelectedItem!=null)openSelected();};
    items.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;openSelected();}};
    address.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;navigate(address.Text);}};
    fileName.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;commit();}};
    root.Children.Add(items);navigate(current);dialog.ShowDialog();return result;
 }
 static string SafeName(string name){
    var invalid=Path.GetInvalidFileNameChars();
    return new string(name.Select(c=>invalid.Contains(c)?'_':c).ToArray()).TrimEnd(' ','.');
 }
 void ExportActions(){
    NeedRoom();
    var dialog=LocalDialog("نوع خروجی",340);dialog.SizeToContent=SizeToContent.Height;
    var body=new StackPanel();
    body.Children.Add(Heading("نوع خروجی",17));
    body.Children.Add(Button("تصویر PNG",()=>{dialog.Close();Export(false);}));
    body.Children.Add(Button("فایل PDF",()=>{dialog.Close();Export(true);}));
    var card=Card(body);card.Margin=new Thickness(12);dialog.Content=card;dialog.ShowDialog();
 }

 void SaveTemplate(){var path=ChooseFile("ذخیرهٔ قالب نمونهٔ اکسل",".xlsx",true,"قالب فهرست دانش‌آموزان");if(path!=null)File.WriteAllBytes(path,Files.ExcelTemplate());}
 void Changed(){RefreshKids();Reset();Save();}
 void LayoutChanged(){ClearSeatResult();Remember();Draw();Save();}
 const string Board="تخته";
 const double Gap=16;
 readonly HashSet<Item> selection=new HashSet<Item>();
 readonly List<Button> selectionActions=new List<Button>();
 readonly Dictionary<Item,Border> visuals=new Dictionary<Item,Border>();
 ScrollViewer inspectorBody;
 FrameworkElement[] pages;
 Button[] navigation;
 TextBlock capacityText,selectionText,planContext,mapTitle;
 bool exporting;

 static int Count(Item item){return item.Kind==Single?1:item.Kind==Double?2:0;}
 static double WidthOf(Item item){return item.Kind==Board?300:item.Kind==Double?150:item.Kind=="ورودی"?70:100;}
 static double HeightOf(Item item){return item.Kind==Board?24:item.Kind=="ورودی"?70:50;}
 static double SpanX(Item item){return item.Turn%2==0?WidthOf(item):HeightOf(item);}
 static double SpanY(Item item){return item.Turn%2==0?HeightOf(item):WidthOf(item);}
 void Clamp(Item item){
    item.X=Math.Max(0,Math.Min(map.Width-SpanX(item),item.X));
    item.Y=Math.Max(0,Math.Min(map.Height-SpanY(item),item.Y));
 }
 Rect Bounds(Item i){return new Rect(i.X,i.Y,SpanX(i),SpanY(i));}
 Rect SelectionBounds(){
    Rect bounds=Rect.Empty;
    foreach(var item in selection)bounds.Union(Bounds(item));
    return bounds;
 }
 void SelectBox(Rect box,bool extend){
    if(!extend)selection.Clear();
    if(box.Width>3&&box.Height>3){
        if(teacherView)box=new Rect(map.Width-box.Right,map.Height-box.Bottom,box.Width,box.Height);
        foreach(var item in room.Items){
            var b=Bounds(item);
            if(box.Contains(new Point(b.Left+b.Width/2,b.Top+b.Height/2)))selection.Add(item);
        }
    }
    PaintSelection();
 }
 void ConfigureBoxSelection(){
    var outline=new Border{IsHitTestVisible=false,BorderThickness=new Thickness(2),BorderBrush=Paint(48,91,209),
        Background=new SolidColorBrush(Color.FromArgb(34,48,91,209)),CornerRadius=new CornerRadius(3)};
    Panel.SetZIndex(outline,10);
    Point start=new Point();bool extend=false;
    map.MouseLeftButtonDown+=(o,e)=>{
        if(e.OriginalSource!=map||room==null||manualSeats||marking)return;
        start=e.GetPosition(map);extend=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        map.Focus();if(!map.CaptureMouse())return;
        outline.Width=outline.Height=0;map.Children.Add(outline);e.Handled=true;
    };
    map.MouseMove+=(o,e)=>{
        if(!map.IsMouseCaptured)return;
        var rect=new Rect(start,e.GetPosition(map));
        Canvas.SetLeft(outline,rect.X);Canvas.SetTop(outline,rect.Y);
        outline.Width=rect.Width;outline.Height=rect.Height;
    };
    map.LostMouseCapture+=(o,e)=>{if(e.OriginalSource==map)map.Children.Remove(outline);};
    map.MouseLeftButtonUp+=(o,e)=>{
        if(!map.IsMouseCaptured)return;
        var box=new Rect(start,e.GetPosition(map));
        map.ReleaseMouseCapture();SelectBox(box,extend);e.Handled=true;
    };
    map.PreviewKeyDown+=(o,e)=>{
        if(map.IsMouseCaptureWithin||marking||manualSeats||selection.Count==0)return;
        if(Keyboard.Modifiers!=ModifierKeys.None&&Keyboard.Modifiers!=ModifierKeys.Shift)return;
        int x=e.Key==Key.Left?-1:e.Key==Key.Right?1:0,y=e.Key==Key.Up?-1:e.Key==Key.Down?1:0;
        if(x==0&&y==0)return;
        int step=(Keyboard.Modifiers==ModifierKeys.Shift?10:1)*(teacherView?-1:1);
        e.Handled=true;
        try{ShiftSelection(x*step,y*step);}catch(Exception ex){Note(ex.Message);}
    };
 }
 void ShiftSelection(double x,double y){
    var b=SelectionBounds();
    x=Math.Max(-b.Left,Math.Min(x,map.Width-b.Right));
    y=Math.Max(-b.Top,Math.Min(y,map.Height-b.Bottom));
    if(x==0&&y==0)return;
    foreach(var item in selection){item.X+=x;item.Y+=y;}
    GeometryChanged();map.Focus();
 }
 void CenterVertical(){
    var b=SelectionBounds();
    ShiftSelection(0,(map.Height-b.Height)/2-b.Y);
 }
 void CenterSelection(){
    var b=SelectionBounds();
    ShiftSelection((map.Width-b.Width)/2-b.X,0);
 }
 void Duplicate(){
    if(selection.Count==0)return;
    var b=SelectionBounds();
    var occupied=room.Items.Select(Bounds).ToList();
    var xs=new HashSet<double>{b.X,0,map.Width-b.Width};
    var ys=new HashSet<double>{b.Y,0,map.Height-b.Height};
    foreach(var rect in occupied){
        xs.Add(rect.Right+Gap);xs.Add(rect.Left-b.Width-Gap);
        ys.Add(rect.Bottom+Gap);ys.Add(rect.Top-b.Height-Gap);
    }
    Rect best=Rect.Empty;double distance=double.PositiveInfinity;
    foreach(double x in xs.Where(v=>v>=0&&v+b.Width<=map.Width))
    foreach(double y in ys.Where(v=>v>=0&&v+b.Height<=map.Height)){
        var candidate=new Rect(x,y,b.Width,b.Height);
        double score=(candidate.TopLeft-b.TopLeft).LengthSquared;
        if(score>=distance||occupied.Any(r=>r.IntersectsWith(candidate)))continue;
        best=candidate;distance=score;
    }
    if(best.IsEmpty){Note("برای تکثیر این گروه فضای کافی نیست. گروه کوچک‌تری انتخاب کنید.");return;}
    var copies=room.Items.Where(selection.Contains).Select(i=>Copy(i)).ToList();
    selection.Clear();
    foreach(var i in copies){
        i.X+=best.X-b.X;i.Y+=best.Y-b.Y;room.Items.Add(i);selection.Add(i);
    }
    FinishAdding();
 }
 void FinishAdding(){
    if(seats!=null)seats=seats.Concat(Enumerable.Repeat(-1,selection.Sum(i=>Count(i)))).ToArray();
    GeometryChanged();map.Focus();
 }
 static bool ReadCount(string value,out int number){
    return int.TryParse(new string(value.Select(c=>char.IsDigit(c)?(char)('0'+(int)char.GetNumericValue(c)):c).ToArray()),out number);
 }
 void AddBatch(){
    NeedRoom();
    var dialog=new Window{Title="افزودن چند میز",Owner=this,Width=340,SizeToContent=SizeToContent.Height,Background=surfaceColor,Foreground=textColor,
        ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,FlowDirection=FlowDirection.RightToLeft};
    var panel=new StackPanel{Margin=new Thickness(16)};
    var types=new ComboBox{Margin=new Thickness(4)};types.Items.Add(Single);types.Items.Add(Double);types.SelectedIndex=0;
    var rows=new TextBox{Text="3",Margin=new Thickness(4)};
    var columns=new TextBox{Text="4",Margin=new Thickness(4)};
    panel.Children.Add(Heading("نوع میز"));panel.Children.Add(types);
    panel.Children.Add(Heading("تعداد ردیف‌ها"));panel.Children.Add(rows);
    panel.Children.Add(Heading("تعداد میز در هر ردیف"));panel.Children.Add(columns);
    var add=Button("افزودن میزها",()=>{
        int r,c;
        if(!ReadCount(rows.Text,out r)||!ReadCount(columns.Text,out c)||r<1||c<1){
            Note("برای ردیف و ستون یک عدد صحیح بزرگ‌تر از صفر وارد کنید.");return;
        }
        if(AddLayout((string)types.SelectedItem,r,c))dialog.DialogResult=true;
    });
    var summary=Heading("",14);panel.Children.Add(summary);
    Action update=()=>{
        int r,c;var sample=new Item{Kind=(string)types.SelectedItem};
        add.IsEnabled=false;
        if(!ReadCount(rows.Text,out r)||!ReadCount(columns.Text,out c)||r<1||c<1){summary.Text="تعداد ردیف و میز را وارد کنید.";return;}
        if(c*(WidthOf(sample)+Gap)-Gap>map.Width||r*(HeightOf(sample)+Gap)-Gap>map.Height){
            summary.Text="این چیدمان از نقشه بزرگ‌تر است.";return;
        }
        summary.Text=(r*c)+" میز  ·  "+(r*c*Count(sample))+" صندلی";add.IsEnabled=true;
    };
    rows.TextChanged+=(o,e)=>update();columns.TextChanged+=(o,e)=>update();types.SelectionChanged+=(o,e)=>update();update();
    add.IsDefault=true;panel.Children.Add(add);dialog.Content=panel;
    foreach(System.Collections.DictionaryEntry resource in Resources)dialog.Resources.Add(resource.Key,resource.Value);
    dialog.ShowDialog();
 }
 bool AddLayout(string kind,int rows,int columns){
    NeedRoom();var sample=new Item{Kind=kind};
    double w=WidthOf(sample),h=HeightOf(sample);
    double width=columns*(w+Gap)-Gap,height=rows*(h+Gap)-Gap;
    if(width>map.Width||height>map.Height){Note("این تعداد میز در یک بلوک داخل نقشه جا نمی‌شود.");return false;}
    var occupied=room.Items.Select(i=>new Rect(i.X,i.Y,SpanX(i),SpanY(i))).ToList();
    double left=0,top=0;bool found=false;
    for(double y=0;y+height<=map.Height&&!found;y+=8){
        for(double x=0;x+width<=map.Width;x+=8){
            var bounds=new Rect(x,y,width,height);bounds.Inflate(4,4);
            if(occupied.Any(rect=>rect.IntersectsWith(bounds)))continue;
            left=x;top=y;found=true;break;
        }
    }
    if(!found){Note("برای این گروه جا کافی نیست. میزهای موجود را جابه‌جا کنید یا تعداد کمتری اضافه کنید.");return false;}
    selection.Clear();
    for(int r=0;r<rows;r++)for(int c=0;c<columns;c++){
        var item=new Item{Kind=kind,X=left+c*(w+Gap),Y=top+r*(h+Gap)};
        room.Items.Add(item);selection.Add(item);
    }
    FinishAdding();return true;
 }
 void Align(bool row){
    if(selection.Count<2)return;
    var ordered=room.Items.Where(selection.Contains).OrderBy(i=>row?i.X:i.Y).ToList();
    double span=ordered.Sum(i=>row?SpanX(i):SpanY(i))+Gap*(ordered.Count-1);
    double limit=row?map.Width:map.Height;
    if(span>limit){Note(row?"همهٔ وسیله‌های انتخاب‌شده در یک ردیف جا نمی‌شوند.":"همهٔ وسیله‌های انتخاب‌شده در یک ستون جا نمی‌شوند.");return;}
    double cursor=Math.Min(ordered.Min(i=>row?i.X:i.Y),limit-span);
    double crossLimit=row?map.Height:map.Width;
    double half=ordered.Max(i=>row?SpanY(i):SpanX(i))/2;
    double cross=Math.Max(half,Math.Min(ordered.Average(i=>row?i.Y+SpanY(i)/2:i.X+SpanX(i)/2),crossLimit-half));
    foreach(var item in ordered){
        item.X=row?cursor:cross-SpanX(item)/2;item.Y=row?cross-SpanY(item)/2:cursor;
        cursor+=(row?SpanX(item):SpanY(item))+Gap;
    }
    GeometryChanged();
 }
 void Rotate(){
    foreach(var item in selection){item.Turn=(item.Turn+1)%4;Clamp(item);}
    GeometryChanged();
 }
 bool marking;
 Button markButton,back,forward;
 TextBlock viewStatus;
 bool HasView(Item item,int side){return side==0?item.Front:(item.SecondView??item.Front);}
 bool SlotView(List<Item> slots,int n){return HasView(slots[n],n>0&&slots[n-1]==slots[n]?1:0);}
 int ViewCount(){return room==null?0:room.Items.Sum(i=>Enumerable.Range(0,Count(i)).Count(j=>HasView(i,j)));}
 void ToggleMarking(){
    marking=!marking;selection.Clear();map.Focus();Draw();
 }
 void ToggleView(Item item,int side){
    if(side==1)item.SecondView=!HasView(item,1);
    else{
        if(Count(item)==2)item.SecondView=HasView(item,1);
        item.Front=!item.Front;
    }
    GeometryChanged();
 }
 void MarkFront(){
    var desks=selection.Where(i=>Count(i)>0).ToArray();
    bool front=desks.Any(i=>!i.Front||(Count(i)==2&&!HasView(i,1)));
    foreach(var desk in desks){desk.Front=front;desk.SecondView=null;}
    GeometryChanged();
 }
 void DeleteSelection(){
    room.Items.RemoveAll(selection.Contains);selection.Clear();LayoutChanged();
 }
 void UpdateMapLabels(){
    if(selectionText==null||planContext==null)return;
    selectionText.Visibility=selection.Count==0?Visibility.Collapsed:Visibility.Visible;
    selectionText.Text=selection.Count==0?"انتخاب وسیله":selection.Count+" انتخاب‌شده";
    for(int i=0;i<selectionActions.Count;i++)
        selectionActions[i].IsEnabled=i<2?selection.Count>1:i==3?selection.Any(x=>Count(x)>0):selection.Count>0;
    if(markButton!=null){
        markButton.IsEnabled=marking||(room!=null&&room.Items.Any(i=>Count(i)>0));
        markButton.Content=marking?"پایان انتخاب":"انتخاب صندلی‌ها روی نقشه";
        markButton.Background=marking?Paint(48,91,209):surfaceColor;
        markButton.Foreground=marking?Brushes.White:textColor;
        int available=ViewCount(),needed=group==null?0:group.Kids.Count(k=>k.Front);
        viewStatus.Text=available+" صندلی با دید مناسب"+(needed>available?" · "+(needed-available)+" صندلی کم است":"")+
            (marking?"\nکلیک برای تغییر · Esc برای پایان":"");
    }
    back.IsEnabled=position>0;forward.IsEnabled=position+1<history.Count;
    mapTitle.Text=room==null?"نقشهٔ کلاس":room.Name;
    capacityText.Text=room==null?"":room.Items.Sum(item=>Count(item))+" صندلی";
    planContext.Text=(room==null?"کلاس انتخاب نشده":room.Name)+"  /  "+(group==null?"فهرست انتخاب نشده":group.Name);
 }
 void Draw(){
    map.Children.Clear();visuals.Clear();UpdateMapLabels();UpdateManualControls();
    if(room==null)return;
    int slot=0;
    foreach(var item in room.Items){
        Clamp(item);
        int angle=(item.Turn+(teacherView?2:0))*90;
        int count=Count(item);
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        for(int j=0;j<Math.Max(1,count);j++){
            int seat=slot,side=j;bool good=HasView(item,side);
            string name=count==0?item.Kind:seats==null?(good?"دید مناسب":item.Kind):seats[seat]<0?"خالی":group.Kids[seats[seat]].Name;
            bool marker=!exporting&&count>0&&good&&(marking||seats==null||seats[seat]<0);
            bool dark=item.Kind==Board&&!mono;
            var cell=new Border{
                Width=WidthOf(item)/Math.Max(1,count), Height=HeightOf(item),
                BorderThickness=new Thickness(1),BorderBrush=mono?Brushes.Black:Paint(128,151,179),
                Background=swap==seat&&count>0?Brushes.Gold:mono?Brushes.White:dark?Paint(24,62,81):
                    good?Paint(206,246,236):count>0?Paint(226,237,251):Paint(250,235,215),
                Child=marker?Glasses(25):new TextBlock{Text=name,Foreground=dark?Brushes.White:Paint(23,39,62),TextWrapping=TextWrapping.Wrap,
                    TextAlignment=TextAlignment.Center,FlowDirection=FlowDirection.RightToLeft,VerticalAlignment=VerticalAlignment.Center}
            };
            ((FrameworkElement)cell.Child).LayoutTransform=new RotateTransform(-angle);
            row.Children.Add(cell);
            if(count>0){
                slot++;
                cell.MouseLeftButtonDown+=(o,e)=>{
                    if(marking){e.Handled=true;map.Focus();try{ToggleView(item,side);}catch(Exception ex){Note(ex.Message);}return;}
                    if(!manualSeats||activeIndex!=2)return;
                    e.Handled=true;map.Focus();Swap(seat);
                };
                cell.MouseRightButtonUp+=(o,e)=>{if(activeIndex==2)Swap(seat);};
            }
        }
        UIElement footprint=row;
        if(item.Kind=="ورودی"){
            double size=WidthOf(item);
            var entrance=new Canvas{Width=size,Height=size,FlowDirection=FlowDirection.LeftToRight};
            entrance.Children.Add(Door(size,mono));
            var caption=new Viewbox{StretchDirection=StretchDirection.DownOnly,Width=size*.56,Height=size*.56,IsHitTestVisible=false,
                RenderTransformOrigin=new Point(.5,.5),RenderTransform=new RotateTransform(-angle),
                Child=new TextBlock{Text="ورودی\nکلاس",FlowDirection=FlowDirection.RightToLeft,
                    TextAlignment=TextAlignment.Center,FontFamily=map.GetValue(TextBlock.FontFamilyProperty) as FontFamily,FontSize=FontSize,FontWeight=FontWeights.Normal,
                    Foreground=mono?Brushes.Black:Paint(23,39,62)}};
            Canvas.SetLeft(caption,size*.09);Canvas.SetTop(caption,size*.35);
            entrance.Children.Add(caption);footprint=entrance;
        }
        var holder=new Border{Child=footprint,LayoutTransform=new RotateTransform(angle)};
        holder.ToolTip=count==0?item.Kind:null;
        PositionItem(holder,item);
        map.Children.Add(holder);visuals[item]=holder;
        BindMove(holder,item);
    }
    PaintSelection();
 }
 void PaintSelection(){
    foreach(var pair in visuals){
        bool active=!exporting&&selection.Contains(pair.Key);
        pair.Value.Effect=active?new System.Windows.Media.Effects.DropShadowEffect{
            Color=Color.FromRgb(38,109,206),ShadowDepth=0,BlurRadius=10,Opacity=1}:null;
        Panel.SetZIndex(pair.Value,active?1:0);
    }
    UpdateMapLabels();
 }
 void BindMove(Border holder,Item item){
    Point start=new Point();
    Dictionary<Item,Point> origins=null;
    bool collapse=false;
    holder.MouseLeftButtonDown+=(o,e)=>{
        if(manualSeats&&activeIndex==2)return;

        if((Keyboard.Modifiers&ModifierKeys.Control)!=0){
            map.Focus();if(!selection.Add(item))selection.Remove(item);
            PaintSelection();e.Handled=true;return;
        }
        collapse=selection.Count>1&&selection.Contains(item);
        if(!selection.Contains(item)){selection.Clear();selection.Add(item);}
        start=e.GetPosition(map);origins=selection.ToDictionary(i=>i,i=>new Point(i.X,i.Y));
        map.Focus();holder.CaptureMouse();PaintSelection();e.Handled=true;
    };
    holder.MouseMove+=(o,e)=>{
        if(origins==null||!holder.IsMouseCaptured)return;
        Vector delta=e.GetPosition(map)-start;if(teacherView)delta=-delta;
        if(collapse&&delta.Length<3)return;
        collapse=false;
        double dx=Math.Max(-origins.Values.Min(p=>p.X),Math.Min(delta.X,map.Width-origins.Max(p=>p.Value.X+SpanX(p.Key))));
        double dy=Math.Max(-origins.Values.Min(p=>p.Y),Math.Min(delta.Y,map.Height-origins.Max(p=>p.Value.Y+SpanY(p.Key))));
        foreach(var entry in origins){
            entry.Key.X=entry.Value.X+dx;entry.Key.Y=entry.Value.Y+dy;
            PositionItem(visuals[entry.Key],entry.Key);
        }
    };
    holder.LostMouseCapture+=(o,e)=>{
        if(origins==null)return;
        var moved=origins.Any(p=>p.Key.X!=p.Value.X||p.Key.Y!=p.Value.Y);
        origins=null;
        if(collapse){selection.Clear();selection.Add(item);PaintSelection();}
        if(moved){try{GeometryChanged();}catch(Exception ex){Note(ex.Message);}}
    };
    holder.MouseLeftButtonUp+=(o,e)=>{if(holder.IsMouseCaptured)holder.ReleaseMouseCapture();};
 }

 List<Item> Slots(){return room.Items.SelectMany(i=>Enumerable.Repeat(i,Count(i))).ToList();}
 void OpenSeparationSettings(){
    NeedGroup();
    var dialog=LocalDialog("مجاور نباشند",730);dialog.Height=Math.Min(740,SystemParameters.WorkArea.Height-32);dialog.MinHeight=460;
    var layout=new DockPanel();var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
    top.Children.Add(Heading("گروه‌های عدم مجاورت",20));
    top.Children.Add(new TextBlock{Text="اعضای یک گروه نمی‌توانند در صندلی‌های مجاور چپ، راست، جلو یا عقب بنشینند. این قاعده بین میزهای جدا هم اعمال می‌شود.",
        TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4),Foreground=mutedColor});
    var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
    layout.Children.Add(grid);
    var editor=new DockPanel{Margin=new Thickness(5)};grid.Children.Add(editor);
    var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);editor.Children.Add(header);
    header.Children.Add(Heading("انتخاب دانش‌آموزان",16));
    var search=new TextBox{Padding=new Thickness(8),Margin=new Thickness(3)};search.ToolTip="جست‌وجوی نام";
    header.Children.Add(Heading("جست‌وجوی نام",13));header.Children.Add(search);
    var actions=new StackPanel();DockPanel.SetDock(actions,Dock.Bottom);editor.Children.Add(actions);
    var count=Heading("",13);actions.Children.Add(count);
    var picker=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};
    editor.Children.Add(picker);
    var records=new DockPanel{Margin=new Thickness(5)};Grid.SetColumn(records,1);grid.Children.Add(records);
    var recordsTitle=Heading("قواعد ذخیره‌شده",16);DockPanel.SetDock(recordsTitle,Dock.Top);records.Children.Add(recordsTitle);
    var recordActions=new WrapPanel();DockPanel.SetDock(recordActions,Dock.Bottom);records.Children.Add(recordActions);
    var saved=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};records.Children.Add(saved);

    var selected=new HashSet<int>();int[] editing=null;
    var options=new List<CheckBox>();
    Button apply=null;
    Action update=()=>{
        count.Text=selected.Count+" نفر انتخاب شده";
        apply.IsEnabled=selected.Count>=2;apply.Content=editing==null?"ثبت گروه":"ذخیرهٔ تغییر گروه";
    };
    foreach(var student in group.Kids){
        int index=options.Count;
        var check=new CheckBox{Tag=index,Content=student.Name,Style=OutputCheckStyle(),Padding=new Thickness(4),Margin=new Thickness(5)};
        check.Click+=(o,e)=>{if(check.IsChecked==true)selected.Add(index);else selected.Remove(index);update();};
        options.Add(check);
    }
    picker.ItemsSource=options;
    var view=System.Windows.Data.CollectionViewSource.GetDefaultView(options);
    view.Filter=item=>((string)((CheckBox)item).Content).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
    search.TextChanged+=(o,e)=>view.Refresh();
    Action reload=()=>{
        saved.Items.Clear();
        foreach(var rule in SeparationRules()){
            var label=string.Join("، ",rule.Select(i=>group.Kids[i].Name));
            saved.Items.Add(new ListBoxItem{Tag=rule,Content=new TextBlock{Text=label,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)}});
        }
    };
    Action clear=()=>{
        editing=null;selected.Clear();foreach(var option in options)option.IsChecked=false;search.Clear();update();
    };
    Action<int[]> remove=rule=>{group.Pairs.Remove(rule);group.SeparationSets.Remove(rule);};
    apply=Button("ثبت گروه",()=>{
        var rule=selected.OrderBy(i=>i).ToArray();
        if(rule.Length<2)return;
        if(SeparationRules().Any(p=>!ReferenceEquals(p,editing)&&p.OrderBy(i=>i).SequenceEqual(rule))){
            Prompt("قاعدهٔ تکراری","همین گروه قبلاً ثبت شده است.",null,dialog);return;
        }
        if(editing!=null)remove(editing);
        group.SeparationSets.Add(rule);Changed();reload();clear();search.Focus();
    });
    actions.Children.Add(apply);actions.Children.Add(Button("پاک کردن انتخاب",clear));
    var edit=Button("ویرایش",()=>{
        var entry=saved.SelectedItem as ListBoxItem;if(entry==null)return;
        clear();editing=(int[])entry.Tag;selected.UnionWith(editing);
        foreach(var option in options)option.IsChecked=selected.Contains((int)option.Tag);
        update();search.Focus();
    });
    var delete=Button("حذف",()=>{
        var entry=saved.SelectedItem as ListBoxItem;if(entry==null)return;
        if(!Prompt("حذف قاعده","این قاعده حذف شود؟","حذف",dialog))return;
        var rule=(int[])entry.Tag;remove(rule);Changed();reload();if(ReferenceEquals(rule,editing))clear();
    });
    edit.IsEnabled=delete.IsEnabled=false;
    saved.SelectionChanged+=(o,e)=>edit.IsEnabled=delete.IsEnabled=saved.SelectedItem!=null;
    recordActions.Children.Add(edit);recordActions.Children.Add(delete);
    var card=Card(layout);card.Margin=new Thickness(12);dialog.Content=card;
    reload();update();dialog.ShowDialog();
 }
 IEnumerable<int[]> SeparationRules(){return group.Pairs.Concat(group.SeparationSets);}
 HashSet<int>[] IncompatibleStudents(){
    var result=Enumerable.Range(0,group.Kids.Count).Select(i=>new HashSet<int>()).ToArray();
    foreach(var rule in SeparationRules())
        foreach(int student in rule)
            foreach(int other in rule)
                if(student!=other)result[student].Add(other);
    return result;
 }
 Rect SeatBounds(Item table,int seat){
    double width=WidthOf(table)/Count(table),height=HeightOf(table);
    double offset=seat*width;
    switch(table.Turn%4){
        case 1:return new Rect(table.X,table.Y+offset,height,width);
        case 2:return new Rect(table.X+WidthOf(table)-offset-width,table.Y,width,height);
        case 3:return new Rect(table.X,table.Y+WidthOf(table)-offset-width,height,width);
        default:return new Rect(table.X+offset,table.Y,width,height);
    }
 }
 List<int>[] AdjacentSlots(List<Item> slots){
    var seats=new Rect[slots.Count];
    var links=Enumerable.Range(0,slots.Count).Select(i=>new HashSet<int>()).ToArray();
    for(int i=0;i<slots.Count;i++){
        bool second=i>0&&slots[i]==slots[i-1];
        seats[i]=SeatBounds(slots[i],second?1:0);
        if(second){links[i].Add(i-1);links[i-1].Add(i);}
    }
    for(int i=0;i<seats.Length;i++){
        var closest=new[]{double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity,double.PositiveInfinity};
        var a=seats[i];
        for(int j=0;j<seats.Length;j++){
            if(i==j)continue;
            int side;
            double gap;
            if(CardinalNeighbor(a,seats[j],out side,out gap))closest[side]=Math.Min(closest[side],gap);
        }
        // Keep ties for equally close seats and allow either seat to establish the connection.
        for(int j=0;j<seats.Length;j++){
            if(i==j)continue;
            int side;
            double gap;
            if(CardinalNeighbor(a,seats[j],out side,out gap)&&gap<=closest[side]+.01){
                links[i].Add(j);links[j].Add(i);
            }
        }
    }
    return links.Select(link=>link.ToList()).ToArray();
 }
 static bool CardinalNeighbor(Rect a,Rect b,out int side,out double gap){
    double dx=b.X+b.Width/2-a.X-a.Width/2,dy=b.Y+b.Height/2-a.Y-a.Height/2;
    double overlapY=Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top);
    double overlapX=Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left);
    bool horizontal=Math.Abs(dx)>.01&&overlapY>=Math.Min(a.Height,b.Height)/2;
    bool vertical=Math.Abs(dy)>.01&&overlapX>=Math.Min(a.Width,b.Width)/2;
    if(horizontal&&(!vertical||Math.Abs(dx)/(a.Width+b.Width)>=Math.Abs(dy)/(a.Height+b.Height))){
        side=dx>0?0:1;gap=Math.Max(0,dx>0?b.Left-a.Right:a.Left-b.Right);return true;
    }
    if(vertical){
        side=dy>0?2:3;gap=Math.Max(0,dy>0?b.Top-a.Bottom:a.Top-b.Bottom);return true;
    }
    side=-1;gap=0;return false;
 }
 bool ArrangementIsValid(){
    if(seats==null)return true;
    var slots=Slots();
    if(slots.Count!=seats.Length)return false;
    var incompatible=IncompatibleStudents();var adjacent=AdjacentSlots(slots);
    return Enumerable.Range(0,seats.Length)
        .All(i=>Allowed(seats[i],i,seats,slots,incompatible,adjacent));
 }
 void GeometryChanged(){

    swap=-1;
    if(!ArrangementIsValid()){
        ClearSeatResult();Remember();Draw();Save();
        Note("با تغییر نقشه، جانمایی قبلی با ملاحظات سازگار نیست. دوباره جانمایی کنید.");
        return;
    }
    Remember();Draw();Save();
 }
 bool teacherView;
 void PositionItem(Border holder,Item item){
    Canvas.SetLeft(holder,teacherView?map.Width-item.X-SpanX(item):item.X);
    Canvas.SetTop(holder,teacherView?map.Height-item.Y-SpanY(item):item.Y);
 }

 bool Allowed(int student,int slot,int[] arrangement,List<Item> slots,HashSet<int>[] incompatible,List<int>[] adjacent){
    if(student<0)return true;
    if(group.Kids[student].Front&&!SlotView(slots,slot))return false;
    return !adjacent[slot].Any(i=>incompatible[student].Contains(arrangement[i]));
 }
 public class MapState { public List<Item> Items; public int[] Seats; }
 readonly List<string> history=new List<string>();
 int position=-1;
 void ResetHistory(){history.Clear();position=-1;Remember();}
 void Remember(){
    if(room==null)return;
    var state=json.Serialize(new MapState{Items=room.Items,Seats=seats});
    if(position>=0&&history[position]==state)return;
    history.RemoveRange(position+1,history.Count-position-1);
    history.Add(state);
    if(history.Count>81)history.RemoveAt(0);
    position=history.Count-1;
 }
 void Travel(int step){
    int next=position+step;
    if(room==null||map.IsMouseCaptureWithin||next<0||next>=history.Count)return;
    var state=json.Deserialize<MapState>(history[next]);
    position=next;room.Items=state.Items;seats=state.Seats;
    selection.Clear();swap=-1;if(seats==null)manualSeats=false;
    Draw();Save();
 }
 bool manualSeats;
 Button manualButton;
 TextBlock manualStatus;
 void ToggleManualSeats(){
    if(seats==null){Note("ابتدا جانمایی تصادفی بگیرید یا جانمایی ذخیره‌شده را باز کنید.");return;}
    manualSeats=!manualSeats;swap=-1;selection.Clear();Draw();
 }

 void UpdateManualControls(){
    if(manualButton==null)return;
    manualButton.Content=manualSeats?"پایان ویرایش دستی":"ویرایش دستی جای دانش‌آموزان";
    manualButton.IsEnabled=seats!=null;

    manualStatus.Text=seats==null?"":!manualSeats?"":swap<0?
        "روی صندلی اول کلیک کنید.":"حالا روی صندلی دوم کلیک کنید. صندلی می‌تواند خالی باشد.";
 }
 void Swap(int slot){
    if(seats==null)return;
    if(swap<0){swap=slot;Draw();return;}
    int first=swap;swap=-1;
    if(first==slot){Draw();return;}
    var trial=(int[])seats.Clone();trial[first]=seats[slot];trial[slot]=seats[first];
    var slots=Slots();var incompatible=IncompatibleStudents();var adjacent=AdjacentSlots(slots);
    if(Allowed(trial[first],first,trial,slots,incompatible,adjacent)&&Allowed(trial[slot],slot,trial,slots,incompatible,adjacent)){
        seats=trial;Remember();
    }else Note("این تعویض با قاعدهٔ دید مناسب یا عدم مجاورت سازگار نیست.");
    Draw();
 }

 void Generate(){NeedRoom();NeedGroup();var slots=Slots();if(group.Kids.Count==0||group.Kids.Count>slots.Count){Note("تعداد دانش‌آموزان و ظرفیت میزها را بررسی کنید.");return;}if(group.Kids.Count(k=>k.Front)>ViewCount()){Note("در تب ملاحظات، صندلی‌های بیشتری با دید مناسب مشخص کنید.");return;}
 var incompatible=IncompatibleStudents();var adjacent=AdjacentSlots(slots);var order=Enumerable.Range(0,group.Kids.Count).OrderByDescending(k=>group.Kids[k].Front).ThenByDescending(k=>incompatible[k].Count).ThenBy(k=>random.Next()).ToArray();var a=Enumerable.Repeat(-1,slots.Count).ToArray();var timer=System.Diagnostics.Stopwatch.StartNew();Func<int,bool> fill=null;fill=d=>{if(d==order.Length)return true;foreach(int s in Enumerable.Range(0,a.Length).OrderBy(x=>random.Next())){if(timer.ElapsedMilliseconds>1500)return false;if(a[s]!=-1||!Allowed(order[d],s,a,slots,incompatible,adjacent))continue;a[s]=order[d];if(fill(d+1))return true;a[s]=-1;}return false;};if(!fill(0)){Note("جانمایی پیدا نشد. دوباره تلاش کنید یا ملاحظات را بررسی کنید.");return;}ClearSeatResult();seats=a;Remember();Draw();}
 void Import(){NeedGroup();var path=ChooseFile("انتخاب فایل اکسل",".xlsx",false);if(path==null)return;var names=Files.Names(path);if(names.Count==0){Note("ستون اول برگهٔ اول باید شامل نام‌ها باشد.");return;}if(!Prompt("پیش‌نمایش ستون اول",string.Join("\n",names.Take(8))+(names.Count>8?"\n…":"")+"\n\n"+names.Count+" نام به فهرست افزوده شود؟","افزودن"))return;group.Kids.AddRange(names.Select(n=>new Kid{Name=n}));Changed();}
 void Export(bool pdf){NeedRoom();if(!ArrangementIsValid()){Note("پیش از خروجی، جای دانش‌آموزان را با ملاحظات هماهنگ کنید.");return;}var path=ChooseFile(pdf?"ذخیرهٔ PDF":"ذخیرهٔ تصویر",pdf?".pdf":".png",true,room.Name);if(path==null)return;swap=-1;exporting=true;try{Draw();map.UpdateLayout();var v=new DrawingVisual();using(var dc=v.RenderOpen())dc.DrawRectangle(new VisualBrush(map){Stretch=Stretch.Fill},null,new Rect(0,0,960,640));var bmp=new RenderTargetBitmap(1920,1280,192,192,PixelFormats.Pbgra32);bmp.Render(v);BitmapEncoder enc=pdf?(BitmapEncoder)new JpegBitmapEncoder{QualityLevel=96}:new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var ms=new MemoryStream()){enc.Save(ms);File.WriteAllBytes(path,pdf?Files.Pdf(ms.ToArray()):ms.ToArray());}}finally{exporting=false;Draw();}}
}

















