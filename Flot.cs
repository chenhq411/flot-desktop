using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

public class Todo {
 public string Title {get;set;} public string Kind {get;set;} public string Due {get;set;} public string Date {get;set;} public string Tag {get;set;} public bool Done {get;set;}
}
public class Island : Window {
 const double Head=54, Pad=12, IdleW=52, IdleH=44, PanelW=470, PanelH=347;
 static readonly string[] Kinds={"未分类","策划与研究","创作与制作","沟通与协作","会议","审阅与确认","技术与维护","交付与发布","日常事务"};
 static string Group(string original){
   switch(original){
     case "剪辑":case "主持人":case "拍摄":return "创作与制作";
     case "日常":return "日常事务";
     default:return Array.IndexOf(Kinds,original)>=0?original:"未分类";
   }
 }
 static string TagText(Todo t){return !String.IsNullOrWhiteSpace(t.Tag)?t.Tag:!String.IsNullOrEmpty(t.Kind)&&Array.IndexOf(Kinds,t.Kind)<0&&t.Kind!="日常"?t.Kind:"";}
 static string Display(Todo t){string cat=Group(t.Kind),tag=TagText(t);return tag.Length==0?cat:cat=="未分类"?tag:cat+" · "+tag;}
 static readonly Brush Ink=B("#F6F6FA"), Muted=B("#989BA9"), Blue=B("#9BC9FF"), Green=B("#8CE9B2");
 static Brush B(string color){return (SolidColorBrush)new BrushConverter().ConvertFromString(color);}
 const int HotId=20541;
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out NR r);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder s,int n);
 [StructLayout(LayoutKind.Sequential)] struct NR{public int L,T,R,B;}
 readonly bool isTest; readonly string path;
 readonly Border shell; readonly Grid root; readonly StackPanel headCopy;
 readonly Grid headGrid,idleMark; readonly Border idleDot; readonly TextBlock stamp,headline,badge;
 readonly Border cardHolder; readonly Button head,quick;
 readonly Grid body; readonly DispatcherTimer screenTimer, revealTimer, tuckTimer; bool pinned, suppressHover, testPointer;
 List<Todo> all; Todo recent; string feedback=null, draft="", draftTag="", draftDue="", draftDate="", draftKind="未分类", oldMode="compact", mode="compact";
 int feedbackId; Todo editing; TextBox input,dueBox,tagBox,dateBox; ComboBox kindBox; TextBlock formHint; Button saveButton; bool loadFailed;
 double fw,fh,tw,th,paintW=IdleW,paintH=IdleH,haloFrom,haloTo;
 readonly RectangleGeometry silhouette=new RectangleGeometry();
 readonly RectangleGeometry rimShape=new RectangleGeometry();
 readonly System.Windows.Shapes.Path rim; readonly Rectangle glint; readonly TranslateTransform glintShift=new TranslateTransform();
 readonly LinearGradientBrush edge;
 readonly DispatcherTimer pointerTimer;
 bool wasInside;
 double CenterX{get{return PanelW/2;}}
 Stopwatch animation; bool ticking; IntPtr hwnd; bool hotOk;
 static List<Todo> Sample(){return new List<Todo>{
   new Todo{Title="审阅演示稿",Kind="剪辑",Due="15:00"},
   new Todo{Title="复核测试样例",Kind="主持人",Due="17:30"},
   new Todo{Title="整理《示例项目 B》拍摄清单",Kind="拍摄",Due=""}
 };}
 public Island(bool test,string data){
   isTest=test;path=data;
   WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ResizeMode=ResizeMode.NoResize;
   ShowInTaskbar=false;Topmost=true;ShowActivated=false;Title="浮岛 · Windows 待办";
   UseLayoutRounding=true;SnapsToDevicePixels=true;FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");if(test)Opacity=0;
   all=Load();var surround=new Grid();surround.Margin=new Thickness(Pad,4,Pad,Pad);Content=surround;
   shell=new Border{Background=new LinearGradientBrush(Color.FromRgb(23,27,39),Color.FromRgb(10,11,16),90),Clip=silhouette,SnapsToDevicePixels=true};
   Width=PanelW+Pad*2;Height=PanelH+Pad+4;Center();
   surround.Children.Add(shell);
   var surface=new Grid();shell.Child=surface;
   root=new Grid();surface.Children.Add(root);
   edge=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.22),MappingMode=BrushMappingMode.RelativeToBoundingBox};
   edge.GradientStops.Add(new GradientStop(Color.FromRgb(61,71,94),0));
   edge.GradientStops.Add(new GradientStop(Color.FromRgb(61,71,94),.4));
   edge.GradientStops.Add(new GradientStop(Color.FromRgb(125,177,252),.5));
   edge.GradientStops.Add(new GradientStop(Color.FromRgb(61,71,94),.6));
   edge.GradientStops.Add(new GradientStop(Color.FromRgb(61,71,94),1));
   rim=new System.Windows.Shapes.Path{Data=rimShape,Stroke=edge,StrokeThickness=1,IsHitTestVisible=false};
   surface.Children.Add(rim);
   var glow=new RadialGradientBrush();
   glow.GradientStops.Add(new GradientStop(Color.FromArgb(106,112,184,255),0));
   glow.GradientStops.Add(new GradientStop(Color.FromArgb(0,112,184,255),1));
   glint=new Rectangle{Width=162,Height=13,Fill=glow,Opacity=0,Margin=new Thickness(0,-4,0,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,RenderTransform=glintShift,IsHitTestVisible=false};
   surface.Children.Add(glint);root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(Head)});
   root.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
   headGrid=new Grid{Margin=new Thickness(10,0,9,0)};
   headGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(43)});
   headGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   headGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
   cardHolder=new Border{Width=33,Height=33,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};headGrid.Children.Add(cardHolder);
   headCopy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(1,0,7,0)};
   stamp=Label("",10,Muted,FontWeights.SemiBold); headline=Label("",13,Ink,FontWeights.SemiBold);headline.TextTrimming=TextTrimming.CharacterEllipsis;
   headCopy.Children.Add(stamp);headCopy.Children.Add(headline);Grid.SetColumn(headCopy,1);headGrid.Children.Add(headCopy);
   badge=Label("",11,Muted,FontWeights.Medium);badge.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(badge,2);headGrid.Children.Add(badge);
   var face=new Grid();face.Children.Add(headGrid);
   idleMark=new Grid{Width=31,Height=31,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,6,0,0),IsHitTestVisible=false};
   idleMark.Children.Add(Art("浮岛标记",31));
   idleDot=new Border{Width=8,Height=8,Background=B("#B9F3D6"),BorderBrush=B("#162235"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(4),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom};
   idleMark.Children.Add(idleDot);face.Children.Add(idleMark);
   head=Btn(face,Brushes.Transparent,Ink,0);head.HorizontalContentAlignment=HorizontalAlignment.Stretch;head.VerticalContentAlignment=VerticalAlignment.Stretch;head.Padding=new Thickness(0);AutomationProperties.SetName(head,"展开或收起浮岛");
   root.Children.Add(head);head.Click+=(s,e)=>{
     if(mode=="compact"){pinned=true;Change("list");}
     else if(mode=="list"&&!pinned){pinned=true;tuckTimer.Stop();}
     else if(mode=="list"){Dismiss();}
     else Change("list");
   };
   body=new Grid{Margin=new Thickness(13,2,13,13),VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true};Grid.SetRow(body,1);root.Children.Add(body);
   quick=Btn("＋",B("#A5CBFC"),B("#0F1D32"),15);quick.Width=33;quick.Height=30;AutomationProperties.SetName(quick,"新建待办");quick.ToolTip="新建待办 · Ctrl + Alt + J";quick.Click+=(s,e)=>Change("add");
   var menu=new ContextMenu();var newItem=new MenuItem{Header="新建待办  Ctrl + Alt + J"};newItem.Click+=(s,e)=>Change("add");menu.Items.Add(newItem);
   var quiet=new MenuItem{Header="收起浮岛"};quiet.Click+=(s,e)=>Dismiss();menu.Items.Add(quiet);
   var exit=new MenuItem{Header="退出浮岛"};exit.Click+=(s,e)=>Close();menu.Items.Add(exit);shell.ContextMenu=menu;
   revealTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
   tuckTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(460)};
   revealTimer.Tick+=(s,e)=>{revealTimer.Stop();if(PointerIn()&&mode=="compact"&&!suppressHover&&!menu.IsOpen)Change("list");};
   tuckTimer.Tick+=(s,e)=>{tuckTimer.Stop();if(!PointerIn()&&mode=="list"&&!pinned&&!menu.IsOpen)Change("compact");};
   pointerTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(32)};
   pointerTimer.Tick+=(s,e)=>{
     bool inside=PointerIn();
     if(inside!=wasInside){wasInside=inside;if(inside)PointerEnter();else PointerLeave();}
   };
   if(!isTest)pointerTimer.Start();
   menu.Closed+=(s,e)=>{if(!PointerIn())PointerLeave();};
   SourceInitialized+=(s,e)=>{hwnd=new WindowInteropHelper(this).Handle;HwndSource.FromHwnd(hwnd).AddHook(Hook);if(!isTest)hotOk=RegisterHotKey(hwnd,HotId,0x4003,0x4A);};
   Closed+=(s,e)=>{if(hotOk)UnregisterHotKey(hwnd,HotId);screenTimerStop();pointerTimer.Stop();revealTimer.Stop();tuckTimer.Stop();if(ticking)CompositionTarget.Rendering-=Animate;};
   PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(mode=="add")Change("list");else Dismiss();e.Handled=true;}};
   Deactivated+=(s,e)=>{if(!isTest&&mode=="list"&&!PointerIn()&&!pinned&&!menu.IsOpen)PointerLeave();};
   screenTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};
   screenTimer.Tick+=(s,e)=>{if(isTest)return;bool full=Fullscreen();if(full&&IsVisible&&mode!="add"){pinned=false;Change("compact");Hide();}else if(!full&&!IsVisible){ShowActivated=false;Show();}Center();};
   if(!isTest)screenTimer.Start();
   RefreshHead();Dimensions(IdleW,IdleH,0);body.Visibility=Visibility.Collapsed;
 }
 Rect Region(double w,double h){
   return new Rect(CenterX-w/2,0,w,h);
 }
 bool PointerIn(){
   if(isTest)return testPointer;
   if(!IsVisible||hwnd==IntPtr.Zero)return false;
   var mouse=System.Windows.Forms.Cursor.Position;
   var pos=shell.PointFromScreen(new Point(mouse.X,mouse.Y));
   bool idle=mode=="compact";
   var target=idle?Region(IdleW,IdleH):Region(PanelW,mode=="list"?ListHeight():252);
   if(!idle)target.Inflate(9,8);
   return target.Contains(pos);
 }
 void PointerEnter(){tuckTimer.Stop();if(mode=="compact"&&!suppressHover){revealTimer.Stop();revealTimer.Start();}}
 void PointerLeave(){
   revealTimer.Stop();suppressHover=false;
   if(mode=="list"&&!pinned){tuckTimer.Stop();tuckTimer.Start();}
 }
 void Dismiss(){suppressHover=PointerIn();pinned=false;Change("compact");}
 void screenTimerStop(){if(screenTimer!=null)screenTimer.Stop();}
 IntPtr Hook(IntPtr h,int m,IntPtr w,IntPtr l,ref bool handled){if(m==0x0312&&w.ToInt32()==HotId){if(!Fullscreen())Change("add");handled=true;}return IntPtr.Zero;}
 bool Fullscreen(){
   IntPtr f=GetForegroundWindow();if(f==IntPtr.Zero||f==hwnd)return false;
   var n=new System.Text.StringBuilder(64);GetClassName(f,n,64);
   if(n.ToString()=="Progman"||n.ToString()=="WorkerW"||n.ToString()=="Shell_TrayWnd")return false;
   NR r;if(!GetWindowRect(f,out r))return false;
   int w=System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width,h=System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height;
   return r.L<=0&&r.T<=0&&r.R>=w-1&&r.B>=h-1;
 }
 List<Todo> Load(){
   try{if(File.Exists(path)){using(var f=File.OpenRead(path)){var read=(List<Todo>)new DataContractJsonSerializer(typeof(List<Todo>)).ReadObject(f);if(read!=null)return read;}}}catch(Exception){loadFailed=true;}
   return isTest?Sample():new List<Todo>();
 }
 bool Save(){
   try{
     if(loadFailed)throw new IOException("现有待办无法读取，已阻止覆盖。");Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
     string tmp=path+".new";using(var f=File.Create(tmp))new DataContractJsonSerializer(typeof(List<Todo>)).WriteObject(f,all);
     if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
     return true;
   }catch(Exception){
     var message=loadFailed?"旧待办无法读取，未覆盖原文件。":"没能写入本地待办，原记录未改动。";
     if(mode=="add"&&formHint!=null){formHint.Text=message;formHint.Foreground=B("#FFD1A8");}
     else if(!isTest)MessageBox.Show(message,"浮岛",MessageBoxButton.OK,MessageBoxImage.Warning);
     return false;
   }
 }
 static readonly System.Globalization.CultureInfo Inv=System.Globalization.CultureInfo.InvariantCulture;
 static string DateText(Todo t){
   DateTime date;
   return DateTime.TryParseExact(t.Date,"yyyy-MM-dd",Inv,System.Globalization.DateTimeStyles.None,out date)?date.ToString("M月d日",Inv):"";
 }
 static string When(Todo t){return String.Join(" ",new[]{DateText(t),t.Due??""}.Where(x=>x.Length!=0));}
 static bool MonthDay(string raw,int year,out string result){
   result="";
   var clean=raw.Trim().Normalize(System.Text.NormalizationForm.FormKC);
   if(clean.Length==0)return true;
   var m=System.Text.RegularExpressions.Regex.Match(clean,@"^([0-9]{1,2})\s*[/.\-月]\s*([0-9]{1,2})\s*日?$");
   if(!m.Success)return false;
   int month=int.Parse(m.Groups[1].Value,Inv),day=int.Parse(m.Groups[2].Value,Inv);
   if(month<1||month>12||day<1||day>DateTime.DaysInMonth(year,month))return false;
   result=new DateTime(year,month,day).ToString("yyyy-MM-dd",Inv);return true;
 }
 List<Todo> Open(){
   string today=DateTime.Today.ToString("yyyy-MM-dd",Inv);
   return all.Where(t=>!t.Done)
     .OrderBy(t=>!String.IsNullOrEmpty(t.Date)?t.Date:!String.IsNullOrEmpty(t.Due)?today:"9999-12-31",StringComparer.Ordinal)
     .ThenBy(t=>String.IsNullOrEmpty(t.Due)?"99:99":t.Due,StringComparer.Ordinal).ToList();
 }
 static TextBlock Label(string s,double z,Brush b,FontWeight w){return new TextBlock{Text=s,FontSize=z,Foreground=b,FontWeight=w,VerticalAlignment=VerticalAlignment.Center};}
 static Button Btn(object s,Brush bg,Brush fg,double r){
   var b=new Button{Content=s,Background=bg,Foreground=fg,Padding=new Thickness(8,4,8,4),BorderThickness=new Thickness(0),Cursor=Cursors.Hand,HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
   var factory=new FrameworkElementFactory(typeof(Border));factory.SetValue(Border.CornerRadiusProperty,new CornerRadius(r));
   factory.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
   var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
   content.SetValue(ContentPresenter.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
   content.SetValue(ContentPresenter.VerticalAlignmentProperty,new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
   content.SetValue(FrameworkElement.MarginProperty,new TemplateBindingExtension(Control.PaddingProperty));factory.AppendChild(content);b.Template=new ControlTemplate(typeof(Button)){VisualTree=factory};
   b.MouseEnter+=(o,e)=>b.Opacity=.83;b.MouseLeave+=(o,e)=>b.Opacity=1;
   b.GotKeyboardFocus+=(o,e)=>b.Opacity=.84;b.LostKeyboardFocus+=(o,e)=>b.Opacity=1;
   return b;
 }
 void RefreshHead(){
   var left=Open();Todo t=left.FirstOrDefault();
   stamp.Text=feedback!=null?"已完成":mode=="add"?"快速录入":t==null?"浮岛":(When(t).Length==0?Display(t):When(t)+"  ·  "+Display(t));
   stamp.TextTrimming=TextTrimming.CharacterEllipsis;stamp.ToolTip=stamp.Text;stamp.Foreground=feedback!=null?Green:Blue;headline.Text=feedback??(t==null?"现在没有待办":t.Title);
   var idle=mode=="compact";
   idleMark.IsHitTestVisible=false;
   idleDot.Visibility=left.Count>0?Visibility.Visible:Visibility.Collapsed;
   headGrid.IsHitTestVisible=!idle;
   badge.Text=mode=="list"&&left.Count>0?left.Count+" 项":"";
   AutomationProperties.SetName(head,idle?"浮岛，悬停或点击查看待办":"待办，点击固定或收起");
   cardHolder.Child=Art(feedback!=null?"完成":mode=="add"?"新建":t==null?"日常":t.Kind,33);
 }
 void Center(){
   var area=SystemParameters.WorkArea;
   double x=area.Left+(area.Width-Width)/2,y=area.Top+6;
   if(Left!=x)Left=x;if(Top!=y)Top=y;
 }
 static double Clamp01(double x){return Math.Max(0,Math.Min(1,x));}
 static double Ease(double x){x=Clamp01(x);return x*x*(3-2*x);}
 static double Out(double x){x=1-Clamp01(x);return 1-x*x*x;}
 void Dimensions(double w,double h,double sweep){
   paintW=w;paintH=h;
   double blur=Clamp01((w-IdleW)/(PanelW-IdleW)), radius=Math.Min(h*.5,22+10*blur);
   var visible=Region(w,h);
   silhouette.Rect=visible;silhouette.RadiusX=radius;silhouette.RadiusY=radius;
   visible.Inflate(-.6,-.6);
   rimShape.Rect=visible;rimShape.RadiusX=radius-.6;rimShape.RadiusY=radius-.6;
   double p=.10+.80*sweep;
   edge.GradientStops[1].Offset=p-.10;edge.GradientStops[2].Offset=p;edge.GradientStops[3].Offset=p+.10;
   edge.GradientStops[2].Color=Color.FromRgb((byte)(65+82*blur*Math.Sin(sweep*Math.PI)),(byte)(78+129*blur*Math.Sin(sweep*Math.PI)),(byte)(108+137*blur*Math.Sin(sweep*Math.PI)));
   glint.Opacity=blur*Math.Sin(sweep*Math.PI);
   glintShift.X=visible.Left+visible.Width*sweep-81;
   idleMark.Opacity=1-Ease((blur-.47)/.35);
   headGrid.Opacity=Ease((blur-.85)/.15);
   body.Opacity=Ease((h-Head-14)/80)*Ease((blur-.86)/.14);
 }
 void MoveTo(double w,double h){
   fw=paintW;fh=paintH;tw=w;th=h;
   haloFrom=0;haloTo=tw>fw?1:0;
   if(!SystemParameters.ClientAreaAnimation||isTest||(fw==tw&&fh==th)){
     if(ticking){ticking=false;CompositionTarget.Rendering-=Animate;}
     Dimensions(tw,th,haloTo);if(mode=="compact")body.Visibility=Visibility.Collapsed;return;
   }
   animation=Stopwatch.StartNew();if(!ticking){ticking=true;CompositionTarget.Rendering+=Animate;}
 }
 void PaintFrame(double t){
   bool closing=tw<fw;
   double rw=closing?Ease((t-.13)/.87):Out(t/.91);
   double rh=closing?Ease(t/.86):Out((t-.06)/.94);
   Dimensions(fw+(tw-fw)*rw,fh+(th-fh)*rh,haloFrom+(haloTo-haloFrom)*t);
 }
 void Animate(object sender,EventArgs e){
   double t=Clamp01(animation.Elapsed.TotalMilliseconds/(tw<fw?275:365));
   PaintFrame(t);
   if(t>=1){ticking=false;CompositionTarget.Rendering-=Animate;if(mode=="compact")body.Visibility=Visibility.Collapsed;}
 }
 void Change(string next){
   revealTimer.Stop();tuckTimer.Stop();
   if(mode=="add"&&input!=null&&editing==null){draft=input.Text;draftTag=tagBox.Text;draftDue=dueBox.Text;draftDate=dateBox.Text;draftKind=kindBox.SelectedItem as string??"未分类";}
   oldMode=mode;mode=next;
   if(next=="list"){editing=null;BuildList();body.Height=ListHeight()-Head-15;body.Visibility=Visibility.Visible;MoveTo(PanelW,ListHeight());if(!PointerIn()&&!pinned)tuckTimer.Start();}
   else if(next=="add"){BuildForm();body.Height=252-Head-15;body.Visibility=Visibility.Visible;MoveTo(PanelW,252);if(!isTest)Activate();Dispatcher.BeginInvoke(new Action(()=>{if(mode=="add"){input.Focus();input.CaretIndex=input.Text.Length;}}),DispatcherPriority.Input);}
   else {pinned=false;MoveTo(IdleW,IdleH);}
   RefreshHead();
 }
 void RevealCard(Border card,int order){
   if(isTest||!SystemParameters.ClientAreaAnimation||oldMode!="compact"||order>3)return;
   var slide=new TranslateTransform(0,-9);card.RenderTransform=slide;
   var delay=TimeSpan.FromMilliseconds(85+order*31);
   var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
   slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(-9,0,TimeSpan.FromMilliseconds(195)){BeginTime=delay,EasingFunction=ease});
   card.Opacity=0;
   card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)){BeginTime=delay,EasingFunction=ease});
 }
 double ListHeight(){return 143+Math.Max(1,Math.Min(4,Open().Count))*51;}
 void BuildList(){
   body.Children.Clear();var layout=new Grid();body.Children.Add(layout);
   layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(35)});layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(26)});
   var heading=new DockPanel{Margin=new Thickness(2,0,0,5)}; if(quick.Parent is DockPanel)((DockPanel)quick.Parent).Children.Remove(quick);
   DockPanel.SetDock(quick,Dock.Right);heading.Children.Add(quick);heading.Children.Add(Label("待办",17,Ink,FontWeights.SemiBold));layout.Children.Add(heading);
   var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetRow(scroll,1);layout.Children.Add(scroll);
   var rows=new StackPanel();scroll.Content=rows;
   foreach(var t in Open()){
     var row=new Grid{Height=47,Margin=new Thickness(0,0,0,4)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(34)});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
     var card=new Border{Background=B("#191A22"),CornerRadius=new CornerRadius(13),Padding=new Thickness(7,0,8,0),Child=row};
     var art=Art(t.Kind,26);art.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(art);
     var title=Label(t.Title,12,Ink,FontWeights.Medium);title.TextTrimming=TextTrimming.CharacterEllipsis;title.Margin=new Thickness(4,0,6,0);var sub=Label(Display(t),10,Muted,FontWeights.Medium);sub.TextTrimming=TextTrimming.CharacterEllipsis;sub.Margin=new Thickness(4,0,6,0);var copy=new StackPanel{VerticalAlignment=VerticalAlignment.Center};copy.Children.Add(title);copy.Children.Add(sub);var edit=Btn(copy,Brushes.Transparent,Ink,0);edit.HorizontalContentAlignment=HorizontalAlignment.Stretch;edit.Padding=new Thickness(0);edit.ToolTip=t.Title+"  /  "+Display(t);AutomationProperties.SetName(edit,"编辑："+t.Title);edit.Click+=(s,e)=>{editing=t;Change("add");};Grid.SetColumn(edit,1);row.Children.Add(edit);
     var done=Btn("○",Brushes.Transparent,Blue,12);done.Padding=new Thickness(6,0,4,0);done.FontSize=17;done.Click+=(s,e)=>Complete(t);AutomationProperties.SetName(done,"勾选完成："+t.Title);
     var trailing=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};trailing.Children.Add(Label(When(t),10,Muted,FontWeights.Medium));trailing.Children.Add(done); Grid.SetColumn(trailing,2);row.Children.Add(trailing);RevealCard(card,rows.Children.Count);rows.Children.Add(card);
   }
   if(rows.Children.Count==0)rows.Children.Add(Label("没有待办，留一点空白。",12,Muted,FontWeights.Normal));
   var footer=new DockPanel{Margin=new Thickness(2,3,1,0)};Grid.SetRow(footer,2);layout.Children.Add(footer);
   if(recent!=null){var u=Btn("撤回",Brushes.Transparent,Blue,0);u.Padding=new Thickness(5,0,1,0);DockPanel.SetDock(u,Dock.Right);footer.Children.Add(u);u.Click+=(s,e)=>{recent.Done=false;if(Save()){recent=null;feedback=null;++feedbackId;Change("list");}else recent.Done=true;};}
   footer.Children.Add(Label(hotOk?"Ctrl + Alt + J  快速录入":"悬停查看 · 点击顶部固定",10,Muted,FontWeights.Medium));
 }
 void Complete(Todo t){
   t.Done=true;if(!Save()){t.Done=false;return;}
   recent=t;feedback=t.Title;int id=++feedbackId;Change("list");
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1450)};
   timer.Tick+=(s,e)=>{timer.Stop();if(id==feedbackId){feedback=null;RefreshHead();}};if(!isTest)timer.Start();
 }
 void BuildForm(){
   body.Children.Clear();var box=new StackPanel{Margin=new Thickness(2,1,2,0)};body.Children.Add(box);
   input=new TextBox{Text=editing!=null?editing.Title:draft,Height=38,FontSize=14,Margin=new Thickness(0,0,0,9),Padding=new Thickness(8,5,8,3),MaxLength=100,Background=B("#22232D"),Foreground=Ink,BorderBrush=B("#515A73"),CaretBrush=Blue};
   var inputLabel=Label("事项内容",10,Muted,FontWeights.SemiBold);inputLabel.Margin=new Thickness(2,0,0,4);box.Children.Add(inputLabel);AutomationProperties.SetName(input,"待办内容");input.ToolTip="输入待办，回车保存";box.Children.Add(input);
   var fields=new Grid{Margin=new Thickness(0,0,0,10)};box.Children.Add(fields);
   fields.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(119)});
   fields.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   fields.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(87)});
   fields.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(69)});
   var catWrap=new StackPanel{Margin=new Thickness(0,0,8,0)};fields.Children.Add(catWrap);
   catWrap.Children.Add(Label("工作类型",10,Muted,FontWeights.SemiBold));
   kindBox=new ComboBox{ItemsSource=Kinds,Background=B("#262834"),Foreground=B("#171A27"),BorderBrush=B("#6E758E"),SelectedItem=editing==null?draftKind:Group(editing.Kind),Height=29,Margin=new Thickness(0,4,0,0)};
   AutomationProperties.SetName(kindBox,"工作类型");catWrap.Children.Add(kindBox);
   var tagWrap=new StackPanel{Margin=new Thickness(0,0,8,0)};Grid.SetColumn(tagWrap,1);fields.Children.Add(tagWrap);
   tagWrap.Children.Add(Label("项目 / 自定义标签 · 选填",10,Muted,FontWeights.SemiBold));
   tagBox=new TextBox{Text=editing==null?draftTag:TagText(editing),Height=29,Margin=new Thickness(0,4,0,0),Padding=new Thickness(6,4,4,0),MaxLength=24,Background=B("#22232D"),Foreground=Ink,BorderBrush=B("#515A73"),CaretBrush=Blue};
   AutomationProperties.SetName(tagBox,"自定义标签，选填");tagBox.ToolTip="可填项目名或子类，例如 示例项目 A、设备维护";tagWrap.Children.Add(tagBox);
   var dateWrap=new StackPanel{Margin=new Thickness(0,0,8,0)};Grid.SetColumn(dateWrap,2);fields.Children.Add(dateWrap);
   dateWrap.Children.Add(Label("月／日",10,Muted,FontWeights.SemiBold));
   dateBox=new TextBox{Text=editing==null?draftDate:DateText(editing),Height=29,Margin=new Thickness(0,4,0,0),Padding=new Thickness(6,4,3,0),MaxLength=16,Background=B("#22232D"),Foreground=Ink,BorderBrush=B("#515A73"),CaretBrush=Blue};
   AutomationProperties.SetName(dateBox,"月日，选填");dateBox.ToolTip="例如 12/8 或 12月8日，年份默认当年";dateWrap.Children.Add(dateBox);
   var dueWrap=new StackPanel();Grid.SetColumn(dueWrap,3);fields.Children.Add(dueWrap);
   dueWrap.Children.Add(Label("几点 · 选填",10,Muted,FontWeights.SemiBold));
   dueBox=new TextBox{Text=editing==null?draftDue:(editing.Due??""),Height=29,Margin=new Thickness(0,4,0,0),Padding=new Thickness(6,4,3,0),MaxLength=5,Background=B("#22232D"),Foreground=Ink,BorderBrush=B("#515A73"),CaretBrush=Blue};
   AutomationProperties.SetName(dueBox,"截止时间，选填");dueBox.ToolTip="例如 15:00";dueWrap.Children.Add(dueBox);
   var actions=new DockPanel{LastChildFill=true};box.Children.Add(actions);
   var save=Btn("保存 ↵",B("#A5CBFC"),B("#0F1D32"),12);save.Height=28;DockPanel.SetDock(save,Dock.Right);actions.Children.Add(save);save.Click+=(s,e)=>Submit();
   var back=Btn("返回",Brushes.Transparent,Muted,0);DockPanel.SetDock(back,Dock.Right);actions.Children.Add(back);back.Click+=(s,e)=>Change("list");
   saveButton=save;AutomationProperties.SetName(saveButton,"保存待办");
   formHint=Label("如 12/8，年份默认当年；日期和时间都可留空",10,Muted,FontWeights.Medium);formHint.TextWrapping=TextWrapping.Wrap;actions.Children.Add(formHint);
   foreach(var field in new[]{input,dateBox,dueBox})field.TextChanged+=(s,e)=>{formHint.Text="如 12/8，年份默认当年；日期和时间都可留空";formHint.Foreground=Muted;};
   dateBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
   tagBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
   input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
   dueBox.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;Submit();}};
 }
 bool Bad(string message,TextBox field){
   formHint.Text=message;formHint.Foreground=B("#FFD1A8");field.Focus();field.SelectAll();return false;
 }
 bool Submit(){
   string t=input.Text.Trim(),d=dueBox.Text.Trim().Normalize(System.Text.NormalizationForm.FormKC),date;
   if(t.Length==0)return Bad("请先填写事项内容。",input);
   if(editing!=null&&dateBox.Text.Trim()==DateText(editing))date=editing.Date;
   else if(!MonthDay(dateBox.Text,DateTime.Today.Year,out date))return Bad("月日不正确，请写 12/8 或 12月8日。",dateBox);
   DateTime time;if(d.Length>0){if(!DateTime.TryParseExact(d,new[]{"H:mm","HH:mm"},System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out time)){return Bad("几点请写 09:30，也可以留空。",dueBox);}d=time.ToString("HH:mm");}
   string cat=kindBox.SelectedItem as string??"未分类",tag=tagBox.Text.Trim();
   var item=new Todo{Title=t,Kind=cat,Tag=tag,Due=d,Date=date,Done=editing!=null&&editing.Done};
   int index=editing==null?-1:all.IndexOf(editing);Todo prior=editing;if(index<0)all.Add(item);else all[index]=item;if(!Save()){if(index<0)all.Remove(item);else all[index]=prior;return false;}editing=null;input.Text="";tagBox.Text="";dueBox.Text="";dateBox.Text="";kindBox.SelectedItem="未分类";draft="";Change("list");return true;
 }


 static FrameworkElement Art(string name,int size){
   string a,b,c,line;
   switch(name){
    case "剪辑":a="#5B60C7";b="#172551";c="#D8D7FF";line="M5 16 L23 16 23 23 5 23 Z M5 14 L21 9 22 12 6 17 M10 13 L13 15 M16 11 L19 13";break;
    case "主持人":a="#3F8AA7";b="#123753";c="#C9F5FF";line="M10 16 L10 10 Q10 6 14 6 Q18 6 18 10 L18 16 Q18 20 14 20 Q10 20 10 16 M7 15 Q7 23 14 23 Q21 23 21 15 M14 23 L14 26";break;
    case "拍摄":a="#B9715C";b="#462945";c="#FFE0BC";line="M5 10 L10 10 12 7 17 7 19 10 23 10 23 22 5 22 Z M18 16 A4 4 0 1 0 10 16 A4 4 0 1 0 18 16";break;
    case "策划与研究":a="#555EB1";b="#262650";c="#E4DFFF";line="M9 10 A5 5 0 1 1 18 14 A5 5 0 1 1 9 10 M17 17 L22 22";break;
    case "创作与制作":a="#8853A4";b="#3F235B";c="#F7E2FF";line="M6 10 L10 10 12 7 17 7 19 10 22 10 22 21 6 21 Z M18 15 A4 4 0 1 0 10 15 A4 4 0 1 0 18 15";break;
    case "沟通与协作":a="#407FBB";b="#213959";c="#D9F1FF";line="M7 8 L21 8 21 18 13 18 9 22 9 18 7 18 Z M11 12 L17 12 M11 15 L16 15";break;
    case "审阅与确认":a="#AE7945";b="#4F3026";c="#FFEBC8";line="M8 5 L17 5 21 9 21 23 8 23 Z M17 5 L17 9 21 9 M11 16 L13 18 18 13";break;
    case "技术与维护":a="#437F88";b="#1A4249";c="#D6FFFC";line="M10 9 L5 14 10 19 M18 9 L23 14 18 19 M16 7 L12 21";break;
    case "交付与发布":a="#3F8566";b="#233F39";c="#D5FFE8";line="M7 16 L7 22 21 22 21 16 M14 18 L14 6 M9 11 L14 6 19 11";break;
    case "日常事务":a="#7E657F";b="#373246";c="#F9E1FA";line="M7 8 L21 8 21 22 7 22 Z M7 12 L21 12 M11 6 L11 10 M17 6 L17 10 M11 17 L17 17";break;
    case "会议":a="#316C89";b="#172A47";c="#C7F1FF";line="M6 8 L22 8 22 22 6 22 Z M6 12 L22 12 M10 6 L10 10 M18 6 L18 10 M10 16 L10.1 16 M14 16 L14.1 16 M18 16 L18.1 16 M10 19 L10.1 19 M14 19 L14.1 19";break;
    case "完成":a="#2D855F";b="#173E34";c="#D2FFE4";line="M7 14 L12 19 22 9";break;
    case "浮岛标记":a="#334D72";b="#171D30";c="#DEF0FF";line="M11 7 L21 7 M11 14 L21 14 M11 21 L18 21 M5 7.1 L6.8 8.8 9 5.5 M5.8 14 L6.5 14 M5.8 21 L6.5 21";break;
    case "新建":a="#607EC4";b="#263858";c="#E0EDFF";line="M7 14 L21 14 M14 7 L14 21";break;
    default:a="#7887A7";b="#35405A";c="#EDF2FF";line="M6 9 L22 9 M6 14 L22 14 M6 19 L17 19";break;
   }
   var g=new Canvas{Width=28,Height=28,Clip=new RectangleGeometry(new Rect(0,0,28,28),8,8)};
   var grad=new LinearGradientBrush(((SolidColorBrush)B(a)).Color,((SolidColorBrush)B(b)).Color,new Point(0,0),new Point(1,1));
   g.Children.Add(new Rectangle{Width=28,Height=28,RadiusX=8,RadiusY=8,Fill=grad,Stroke=B("#46FFFFFF"),StrokeThickness=.65});
   var orb=new Ellipse{Width=20,Height=20,Fill=B("#25ECF3FF")};Canvas.SetLeft(orb,-8);Canvas.SetTop(orb,-7);g.Children.Add(orb);
   var arc=new Ellipse{Width=22,Height=22,Fill=B("#17475583")};Canvas.SetLeft(arc,15);Canvas.SetTop(arc,13);g.Children.Add(arc);
   g.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(line),Stroke=B(c),StrokeThickness=1.45,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
   return new Viewbox{Width=size,Height=size,Child=g,Stretch=Stretch.Uniform,IsHitTestVisible=false};
 }
 void Shot(string name){
   this.UpdateLayout();var el=(FrameworkElement)Content;
   var bmp=new RenderTargetBitmap((int)Math.Ceiling(ActualWidth),(int)Math.Ceiling(ActualHeight),96,96,PixelFormats.Pbgra32);
   bmp.Render(el);
   byte[] pixels=new byte[4];bmp.CopyPixels(new Int32Rect(2,2,1,1),pixels,4,0);Assert(pixels[3]==0,"transparent outside silhouette");
   int x=(int)Math.Floor(Pad+CenterX-paintW/2)-6,y=0;
   int cropW=(int)Math.Ceiling(paintW)+13,cropH=(int)Math.Ceiling(paintH)+10;
   var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(new CroppedBitmap(bmp,new Int32Rect(x,y,cropW,cropH))));
   using(var f=File.Create(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path),name+".png")))enc.Save(f);
 }
 void Assert(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
 void WaitUi(int milliseconds){
   var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};
   timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
 }
 void Verify(){
   Assert(AllowsTransparency&&WindowStyle==WindowStyle.None&&Topmost&&!ShowInTaskbar,"window");
   Assert(mode=="compact"&&Math.Abs(paintW-IdleW)<2&&idleMark.Opacity==1&&headGrid.Opacity==0,"compact/art: "+mode+" "+Width+" "+(cardHolder.Child!=null));Shot("compact");
   double windowWidth=Width, windowHeight=Height, anchorLeft=Left,anchorTop=Top;
   testPointer=true;PointerEnter();WaitUi(260);Assert(mode=="list"&&paintW>400&&headGrid.Opacity==1,"hover expand");Shot("list");
   fw=IdleW;fh=IdleH;tw=PanelW;th=ListHeight();haloFrom=0;haloTo=1;
   double prevW=0,prevH=0;
   for(int frame=0;frame<=60;frame++){
     PaintFrame(frame/60.0);
     Assert(paintW>=prevW&&paintH>=prevH&&Math.Abs(silhouette.Rect.X+silhouette.Rect.Width/2-CenterX)<.001,"monotonic anchor "+frame);
     Assert(Width==windowWidth&&Height==windowHeight&&Left==anchorLeft&&Top==anchorTop,"native bounds unchanged");
     prevW=paintW;prevH=paintH;
     if(frame==19)Shot("motion");if(frame==32)Shot("motion-late");
   }
   testPointer=false;PointerLeave();WaitUi(185);testPointer=true;PointerEnter();WaitUi(490);Assert(mode=="list","brief edge exit should not collapse");
   testPointer=false;PointerLeave();WaitUi(555);Assert(mode=="compact"&&idleMark.Opacity==1,"leave collapse");
   testPointer=true;PointerEnter();WaitUi(260);head.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   testPointer=false;PointerLeave();WaitUi(515);Assert(mode=="list"&&pinned,"click pins list");
   head.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(mode=="compact","click collapses pin");
   head.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(mode=="list"&&pinned,"click expands without hover");
   quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PointerLeave();WaitUi(515);Assert(mode=="add"&&input!=null,"edition survives pointer leave");Shot("add");
      Assert(Kinds.Length==9&&Display(all[0])=="创作与制作 · 剪辑"&&TagText(all[1])=="主持人","legacy categories");
   foreach(var k in Kinds)Assert(Art(k,26)!=null,"card art "+k);
   input.Text="审阅演示稿（验证）";kindBox.SelectedItem="审阅与确认";tagBox.Text="示例项目 A";dueBox.Text="15:00";Shot("tagged-add");Assert(Submit()&&mode=="list","save");
   var t=Open().Single(x=>x.Title=="审阅演示稿（验证）");Assert(t.Kind=="审阅与确认"&&t.Due=="15:00"&&Load().Any(x=>x.Title==t.Title&&x.Tag=="示例项目 A")&&Display(t)=="审阅与确认 · 示例项目 A","reload");Shot("tagged-list");
   editing=t;Change("add");Assert(input.Text==t.Title&&dueBox.Text=="15:00"&&tagBox.Text=="示例项目 A"&&(string)kindBox.SelectedItem=="审阅与确认","edit entry");input.Text="审阅演示稿（已改）";
   Assert(Submit()&&all.Count==4,"edit save");t=Open().Single(x=>x.Title=="审阅演示稿（已改）");
   Assert(Load().Any(x=>x.Kind=="剪辑"&&x.Title==all[0].Title),"old records unchanged");
   quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(tagBox.Text==""&&(string)kindBox.SelectedItem=="未分类","fresh defaults");
   input.Text="仅录事项";Assert(Submit()&&Load().Any(x=>x.Title=="仅录事项"&&x.Kind=="未分类"&&x.Tag==""),"optional fields");
   quick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));input.Text="周会";tagBox.Text="示例项目 B";kindBox.SelectedItem="会议";dueBox.Text="09:00";
      var now=DateTime.Today;string yyyy=now.ToString("yyyy-MM-dd",Inv);
   dateBox.Text="2月30日";saveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Assert(mode=="add"&&formHint.Text.StartsWith("月日不正确")&&!Load().Any(x=>x.Title=="周会"),"invalid date preserves form");
   dateBox.Text=now.ToString("M/d",Inv);Shot("date-entry");saveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   Assert(mode=="list"&&Load().Any(x=>x.Title=="周会"&&x.Kind=="会议"&&x.Due=="09:00"&&x.Tag=="示例项目 B"&&x.Date==yyyy)&&stamp.Text.Contains("会议"),"meeting save, order and display");Shot("meeting");
   var meeting=Open().First();editing=meeting;Change("add");Assert(dateBox.Text==DateText(meeting),"reopen date editor");Change("list");
   string parsed;Assert(MonthDay("１２月８日",2026,out parsed)&&parsed=="2026-12-08"&&MonthDay("2/29",2028,out parsed)&&!MonthDay("2/29",2026,out parsed),"normalization and leap year");
   Complete(t);Assert(!Open().Contains(t)&&stamp.Text=="已完成"&&headline.Text==t.Title,"complete feedback");Shot("done");
   Change("compact");Assert(body.Visibility==Visibility.Collapsed&&Math.Abs(paintW-IdleW)<2,"shrink: "+Width+" "+body.Visibility);Close();
 }
 [STAThread] public static int Main(string[] args){
   bool test=args.Length==2&&args[0]=="--verify";
   string data=test?System.IO.Path.Combine(args[1],"verify.json"):System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FlotDesk","todos.json");
   Mutex instance=null;
   try {
    bool first=true;
    if(!test){instance=new Mutex(true,@"Local\FlotDeskNativeV04",out first);if(!first){MessageBox.Show("浮岛已经在运行。按 Ctrl + Alt + J 可快速录入。","浮岛");return 0;}}
    var app=new Application();var win=new Island(test,data);
    int result=0;
    if(test)win.Loaded+=(s,e)=>win.Dispatcher.BeginInvoke(new Action(()=>{try{win.Verify();File.WriteAllText(System.IO.Path.Combine(args[1],"verification.txt"),"PASS");}catch(Exception x){result=1;File.WriteAllText(System.IO.Path.Combine(args[1],"verification.txt"),x.ToString());win.Close();}}),DispatcherPriority.ApplicationIdle);
    app.Run(win);return result;
   }catch(Exception x){if(test)File.WriteAllText(System.IO.Path.Combine(args[1],"verification.txt"),x.ToString());else MessageBox.Show("浮岛未能启动："+x.Message,"浮岛");return 1;}
   finally{if(instance!=null)instance.Dispose();}
 }
}








