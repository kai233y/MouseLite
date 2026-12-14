using System.Windows.Documents;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using F=System.Windows.Forms;
using D=System.Drawing;
using V=System.Collections.Generic.Dictionary<string,int>;
using Microsoft.Win32;
class PanelApp {
 Window w; TabControl tabs; TextBlock msg; Button apply,refresh;
 F.NotifyIcon tray; IMouse mouse=new AimLab();
 V original,edit; bool rendered,busy,exit,low,online,testing;
 string connection; StackPanel page;
 const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string prefs=@"Software\MouseLite";
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 static SolidColorBrush Ink(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));}
 T Get<T>(string name){return (T)w.FindName(name);}
 bool Pref(string key,bool fallback){
  using(var k=Registry.CurrentUser.OpenSubKey(prefs))return k==null?fallback:(int)k.GetValue(key,fallback?1:0)!=0;
 }
 bool Dirty(){return original!=null&&original.Any(p=>edit[p.Key]!=p.Value);}
 void Status(string s,bool error=false){msg.Text=s;msg.Foreground=Ink(error?"B83B23":"52667E");}
 void Buttons(){
  apply.IsEnabled=!busy&&online&&Dirty();refresh.IsEnabled=!busy;
  tabs.IsEnabled=!busy||original!=null&&online&&!saving;
 }
 bool saving;
 void Set(string k,int value){
  edit[k]=value; Buttons();Status(Dirty()?"有未保存的更改 · 应用后写入鼠标":"没有待保存的更改");
 }
 void Tab(string title){
  page=new StackPanel{Tag=title,Margin=new Thickness(0,0,4,0)};
  TextElement.SetForeground(page,Ink("172841"));TextElement.SetFontWeight(page,FontWeights.Normal);
  tabs.Items.Add(new TabItem{Header=title,Content=new ScrollViewer{Content=page,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}});
 }
 void Note(string t){
  page.Children.Add(new TextBlock{Text=t,Foreground=Ink("576D89"),Margin=new Thickness(4,7,0,9),FontSize=12,TextWrapping=TextWrapping.Wrap});
 }
 void Row(string title,FrameworkElement control){
  var dock=new DockPanel();
  DockPanel.SetDock(control,Dock.Right);dock.Children.Add(control);
  dock.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center});
  page.Children.Add(new Border{Child=dock,Background=Brushes.White,CornerRadius=new CornerRadius(9),Padding=new Thickness(15,9,12,9),Margin=new Thickness(0,0,0,5),BorderBrush=Ink("E2E8F0"),BorderThickness=new Thickness(1)});
 }
 Button Btn(string title,Action act){
  var b=new Button{Content=title};b.Click+=delegate{act();};return b;
 }
 void Choice(string title,string key,string[] labels,params int[] values){
  if(!edit.ContainsKey(key))return;
  if(values.Length==0)values=Enumerable.Range(0,labels.Length).ToArray();
  var list=values.ToList();
  var c=new ComboBox{Width=190,ItemsSource=labels,SelectedIndex=list.IndexOf(edit[key])};
  if(c.SelectedIndex<0){c.ItemsSource=labels.Concat(new[]{"设备值 "+edit[key]}).ToArray();c.SelectedIndex=labels.Length;list.Add(edit[key]);}
  c.SelectionChanged+=delegate{if(c.SelectedIndex>=0)Set(key,list[c.SelectedIndex]);};
  Row(title,c);
 }
 void Range(string title,string key,int min,int max,string suffix){
  Choice(title,key,Enumerable.Range(min,max-min+1).Select(x=>x+suffix).ToArray(),Enumerable.Range(min,max-min+1).ToArray());
 }
 Button Swatch(string key){
  var b=new Button{Width=42,Height=31,Background=Ink(edit[key].ToString("X6")),ToolTip="选择颜色"};
  b.Click+=delegate{
   using(var d=new F.ColorDialog{FullOpen=true,Color=D.Color.FromArgb(edit[key]|unchecked((int)0xff000000))})
   {dialog=true;F.DialogResult answer;try{answer=d.ShowDialog();}finally{dialog=false;}
   if(answer==F.DialogResult.OK){Set(key,d.Color.ToArgb()&0xffffff);b.Background=Ink(edit[key].ToString("X6"));}}
  };return b;
 }
 readonly Button[] stages=new Button[4];
 int queued=-1;
 void Highlight(){
  for(int i=0;i<4;i++){
   var b=stages[i];if(b==null)continue;
   bool active=original["stage"]==i+1;
   b.Content=(active?"●   ":"○   ")+"档位 "+(i+1)+(active?"    当前":"");
   b.Background=Ink(active?"DCEEFF":"F2F6FB");
   b.Foreground=Ink(active?"005ABA":"304767");
   b.BorderBrush=Ink(active?"74AFF0":"DBE5F1");
   b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
  }
 }
 static V StageTarget(V initial,V draft,int i){
  var target=new V(initial);
  target["stage"]=i+1;
  target["dpi"+i]=draft["dpi"+i];
  return target;
 }
 void ActivateStage(int i){
  if(!online){Status("设备离线，正在等待重连",true);return;}
  if(busy){if(!saving)queued=i;return;}
  int n=edit["dpi"+i];
  if(n<50||n>36000||n%50!=0){Status("该档 DPI 需要在 50 到 36000 之间，步长 50",true);return;}
  if(original["stage"]==i+1&&original["dpi"+i]==n){Status("已在使用该档位");return;}
  Run(true,false,i);
 }
 void Dpi(int i){
  string key="dpi"+i;
  var group=new StackPanel{Orientation=Orientation.Horizontal};
  var box=new TextBox{Width=135,Text=edit[key].ToString(),Padding=new Thickness(8,4,0,4),Margin=new Thickness(0,0,13,0),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=5};
  box.TextChanged+=delegate{int n;int.TryParse(box.Text,out n);Set(key,n);box.BorderBrush=n>=50&&n<=36000&&n%50==0?Ink("B7C9DB"):Brushes.Red;};
  group.Children.Add(box);group.Children.Add(Swatch("color"+i));
  var b=stages[i]=Btn("",()=>ActivateStage(i));
  b.ToolTip="立即应用本档 DPI 并切换，不保存其他修改";
  b.Cursor=System.Windows.Input.Cursors.Hand;
  b.Margin=new Thickness(0,0,15,0);
  box.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;ActivateStage(i);}};
  var row=new DockPanel();DockPanel.SetDock(group,Dock.Right);row.Children.Add(group);row.Children.Add(b);
  page.Children.Add(new Border{Child=row,Background=Brushes.White,CornerRadius=new CornerRadius(9),Padding=new Thickness(10),Margin=new Thickness(0,0,0,6)});
 }
 void Keys(){
  var names=new[]{"左键","右键","中键","后退","前进","DPI 切换","滚轮向上","滚轮向下"};
  var actions=names.Concat(new[]{"双击","音量加","音量减","静音","播放 / 暂停","上一首","下一首","停止","禁用"}).ToList();
  var codes=AimLab.Sources.Concat(new[]{483,246,245,244,240,243,242,241,0}).ToList();
  int code=4;
  foreach(char ch in "ABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890"){actions.Add("键盘   "+ch);codes.Add(code++);}
  foreach(string n in "Enter Escape Backspace Tab Space".Split(' ')){actions.Add(n);codes.Add(code++);}
  for(int i=1;i<=12;i++){actions.Add("F"+i);codes.Add(57+i);}
  for(int i=0;i<8;i++)Choice(names[i],"key"+i,actions.ToArray(),codes.ToArray());
  if(edit.ContainsKey("key0"))Row("仅恢复按键，应用后生效",Btn("恢复默认",delegate{
   for(int i=0;i<8;i++)Set("key"+i,AimLab.Sources[i]);Render();
  }));else Note("设备没有返回按键数据");
 }
 void Check(string title,string key,bool def){
  var c=new CheckBox{IsChecked=Pref(key,def),Margin=new Thickness(8)};
  c.Click+=delegate{try{using(var k=Registry.CurrentUser.CreateSubKey(prefs))k.SetValue(key,c.IsChecked==true?1:0);}catch(Exception e){Status(e.Message,true);}};
  Row(title,c);
 }
 void Options(){
  Tab("应用");Note("MouseLite   /   0.2     ·     当前用户设置，立即生效");
  Check("关闭窗口时驻留托盘","tray",true);Check("低电量时发送通知","alert",true);
  var c=new CheckBox{Margin=new Thickness(8)};
  using(var k=Registry.CurrentUser.OpenSubKey(run))c.IsChecked=k!=null&&k.GetValue("MouseLite")!=null;
  c.Click+=delegate{try{using(var k=Registry.CurrentUser.CreateSubKey(run)){
   if(c.IsChecked==true)k.SetValue("MouseLite","\""+F.Application.ExecutablePath+"\" --tray");else k.DeleteValue("MouseLite",false);
  }}catch(Exception e){c.IsChecked=!c.IsChecked;Status(e.Message,true);}};
  Row("登录 Windows 时在托盘启动",c);
  Row("结束后台进程",Btn("退出应用",Quit));
  Note("仅支持 Harpe Ace Aim Lab Edition。通过 USB 或 2.4 GHz 连接。\n前台每 3 秒同步状态，托盘每分钟检查一次。\n\n协议参考 G-Helper  ·  GPL-3.0");
 }
 void Render(){
  rendered=true;int index=Math.Max(0,tabs.SelectedIndex);tabs.Items.Clear();
  Tab("灵敏度");
  if(original==null){Note("请连接 Aim Lab 版鼠标并移动鼠标唤醒。\n若响应超时，请重新插入接收器，避免其他管理软件同时读写。");}
  else{
   Note("点击档位或输入后按 Enter，立即应用该档 DPI 并切换。");
   for(int i=0;i<4;i++)Dpi(i);
   Highlight();Note("50 – 36,000 DPI，步长 50。其他修改请点「应用更改」。");
   Choice("回报率","rate",new[]{"125 Hz","250 Hz","500 Hz","1000 Hz"});
   var p=new ComboBox{Width=102,ItemsSource=Enumerable.Range(1,5).Select(i=>"配置 "+i).ToArray(),SelectedIndex=original["profile"]};
   var g=new StackPanel{Orientation=Orientation.Horizontal};
   g.Children.Add(p);g.Children.Add(Btn("切换",delegate{
    if(Dirty()){Status("请先应用或刷新以放弃当前修改",true);return;}
    if(p.SelectedIndex!=original["profile"]){Set("profile",p.SelectedIndex);Run(true,false);}
   }));Row("板载配置",g);
   Tab("性能");
   Choice("抬升距离","lift",new[]{"低","高"});
   Choice("按键防抖","debounce",new[]{"12 ms","16 ms","20 ms","24 ms","28 ms","32 ms"},2,3,4,5,6,7);
   Choice("直线修正","snap",new[]{"关闭","开启"});
   Range("角度调整","angle",-30,30,"°");Range("加速","accel",0,9,"");Range("减速","decel",0,9,"");
   Note("加速与减速设为 0 时关闭。角度调整范围为 ±30°。");
   Tab("按键");Keys();
   Tab("灯光与电源");
   Note("滚轮灯光");
   if(edit.ContainsKey("mode")){
    Choice("灯效","mode",new[]{"关闭","常亮","呼吸","色彩循环","触发","电量指示"},240,0,1,2,4,6);
    Range("亮度","bright",0,100,"%");Row("常亮、呼吸与触发颜色",Swatch("rgb"));
   }else Note("设备没有返回灯光数据");
   Note("无线电源管理");
   Choice("自动休眠","sleep",new[]{"1 分钟","2 分钟","3 分钟","5 分钟","10 分钟","从不"},0,1,2,3,4,255);
   Choice("低电量提醒","warn",new[]{"关闭","10%","20%","30%","40%","50%"},0,10,20,30,40,50);
  }
  Options();tabs.SelectedIndex=Math.Min(index,tabs.Items.Count-1);
 }
 void Battery(V v){
  bool ok=v!=null;int n=ok?v["battery"]:0;bool charging=ok&&v["charging"]!=0;
  string value=ok?n+"%":"—";
  Get<TextBlock>("percent").Text=value;Get<ProgressBar>("meter").Value=n;
  Get<TextBlock>("power").Text=ok?(charging?"正在充电":"剩余电量"):"未连接";
  Get<TextBlock>("link").Text=ok?connection+"   /   P"+(original["profile"]+1)+"   ·   "+original["dpi"+(original["stage"]-1)]+" DPI":"设备离线";
  if(testing)return;
  tray.Text="MouseLite · "+(ok?value+(charging?" 充电中":"")+" · "+connection:"设备离线");
  using(var bmp=new D.Bitmap(32,32))using(var g=D.Graphics.FromImage(bmp))
  using(var font=new D.Font("Segoe UI",n==100?13:17,D.FontStyle.Bold))
  using(var bg=new D.SolidBrush(!ok?D.Color.SlateGray:charging?D.Color.RoyalBlue:n<=20?D.Color.Firebrick:n<=50?D.Color.DarkGoldenrod:D.Color.Teal))
  using(var fmt=new D.StringFormat{Alignment=D.StringAlignment.Center,LineAlignment=D.StringAlignment.Center}){
   g.FillEllipse(bg,0,0,32,32);g.TextRenderingHint=D.Text.TextRenderingHint.AntiAliasGridFit;
   g.DrawString(ok?n.ToString():"–",font,D.Brushes.White,new D.RectangleF(-3,-1,38,34),fmt);
   IntPtr ptr=bmp.GetHicon();var old=tray.Icon;
   try{using(var temp=D.Icon.FromHandle(ptr))tray.Icon=(D.Icon)temp.Clone();}finally{DestroyIcon(ptr);}
   if(old!=null)old.Dispose();
  }
  if(ok){
   bool warn=!charging&&v["warn"]>0&&n<=v["warn"];
   if(warn&&!low&&Pref("alert",true))tray.ShowBalloonTip(4000,"MouseLite","鼠标电量剩余 "+value,F.ToolTipIcon.Warning);
   low=warn;
  }
 }
 int cycles;
 bool dialog;
 void Sync(V data,bool full){
  bool changed=data.Any(p=>p.Key!="stage"&&p.Key!="battery"&&p.Key!="charging"&&(!original.ContainsKey(p.Key)||original[p.Key]!=p.Value));
  if(data["profile"]==original["profile"]){
   original["stage"]=edit["stage"]=data["stage"];
   Highlight();
  }
  if(!changed)return;
  if(Dirty()||dialog||System.Windows.Input.Keyboard.FocusedElement is TextBox||System.Windows.Input.Mouse.Captured!=null){
   Status("设备设置有变化，已保留编辑内容，请核对后刷新",true);return;
  }
  if(!full){cycles=9;return;}
  original=data;edit=new V(data);if(w.IsVisible)Render();else rendered=false;
  Status("已同步设备设置");
 }
 async void Run(bool write,bool power,int selected=-1){
  if(busy)return;
  if(power&&original==null)power=false;
  var target=edit==null?null:new V(edit);
  if(selected>=0)target=StageTarget(original,edit,selected);
  var before=original;
  bool full=!power||!online||++cycles%10==0;
  busy=true;saving=write||!power;Buttons();
  if(!power)Status(write?"正在写入并回读…":"正在读取鼠标…");
  try{
   if(write)AimLab.Pack(before,target);
   var result=await Task.Run(delegate{
    using(var h=Hid.Open()){
     connection=h.Link;
     if(write)mouse.Apply(h,before,target);
     var data=mouse.Read(h,!full);
     if(!full&&(data["profile"]!=before["profile"]||data["sleep"]!=before["sleep"]||data["warn"]!=before["warn"])){full=true;data=mouse.Read(h,false);}
     return data;
    }
   });
   bool reconnect=!online;online=true;
   if(!power){
    var draft=edit;
    original=result;edit=new V(result);
    if(selected>=0)foreach(var p in draft)
     if(p.Key!="stage"&&p.Key!="dpi"+selected&&before[p.Key]!=p.Value&&result.ContainsKey(p.Key))edit[p.Key]=p.Value;
    if(w.IsVisible)Render();else rendered=false;
    bool mismatch=write&&target.Any(p=>p.Value!=before[p.Key]&&(!result.ContainsKey(p.Key)||result[p.Key]!=p.Value));
    Status(mismatch?"回读不一致，已显示设备实际值":(write?"已写入并核对更改":"已读取设备设置")+"   ·   "+DateTime.Now.ToString("HH:mm:ss"),mismatch);
    if(selected>=0&&!mismatch)Status("已切换至档位 "+(selected+1)+(Dirty()?" · 已保留其他未应用修改":""));
   }else{
    if(reconnect)Status("已重新连接");
    Sync(result,full);
   }
   Battery(result);
  }catch(Exception e){
   if(!write){online=false;Battery(null);if(!rendered&&w.IsVisible)Render();}
   if(write&&edit.ContainsKey("profile"))edit["profile"]=before["profile"];
   Status((write?"未确认保存，请刷新核对 · ":"")+e.Message,true);
  }finally{busy=false;saving=false;Buttons();if(queued>=0){int i=queued;queued=-1;if(online)ActivateStage(i);}}
 }
 void Open(){
  if(!rendered)Render();w.Show();w.WindowState=WindowState.Normal;w.Activate();
  if(!Dirty())Run(false,false);
 }
 void Quit(){if(!saving){exit=true;w.Close();}else Status("请等待设备操作完成");}
 void Quick(string key,int n){
  if(!online||busy||Dirty()){Open();return;}Set(key,n);Run(true,false);
 }
 void SetupTray(){
  tray=new F.NotifyIcon{Icon=(D.Icon)D.SystemIcons.Application.Clone(),Text="MouseLite"};
  var menu=new F.ContextMenuStrip();
  menu.Items.Add("打开 MouseLite",null,delegate{Open();});
  var stage=new F.ToolStripMenuItem("DPI 档位");var rate=new F.ToolStripMenuItem("回报率");menu.Items.Add(stage);menu.Items.Add(rate);
  menu.Opening+=delegate{
   stage.Enabled=rate.Enabled=online&&!busy&&!Dirty();
   if(!stage.Enabled)return;
   stage.DropDownItems.Clear();rate.DropDownItems.Clear();
   for(int i=0;i<4;i++){
    int j=i;
    stage.DropDownItems.Add(new F.ToolStripMenuItem(original["dpi"+i]+" DPI",null,delegate{Quick("stage",j+1);}){Checked=original["stage"]==i+1});
    rate.DropDownItems.Add(new F.ToolStripMenuItem((125<<i)+" Hz",null,delegate{Quick("rate",j);}){Checked=original["rate"]==i});
   }
  };
  menu.Items.Add("退出",null,delegate{Quit();});
  tray.ContextMenuStrip=menu;tray.MouseClick+=delegate(object s,F.MouseEventArgs e){if(e.Button==F.MouseButtons.Left)Open();};tray.Visible=true;
 }
 void Start(string[] args){
  testing=args.Contains("--check");
  var app=new Application();
  using(var stream=typeof(PanelApp).Assembly.GetManifestResourceStream("Shell.xaml"))
   w=(Window)System.Windows.Markup.XamlReader.Load(stream);
  tabs=Get<TabControl>("tabs");msg=Get<TextBlock>("message");apply=Get<Button>("apply");refresh=Get<Button>("refresh");
  apply.Click+=delegate{Run(true,false);};
  refresh.Click+=delegate{if(!Dirty()||MessageBox.Show(w,"放弃尚未应用的更改并重新读取？","MouseLite",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Run(false,false);};
  if(!args.Contains("--tray"))Render();
  if(testing){
   using(var h=Hid.Open()){connection=h.Link;original=mouse.Read(h,false);}
   edit=new V(original);Render();Battery(original);Status("已读取设备设置");w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-4000;w.ShowInTaskbar=false;w.ShowActivated=false;w.Show();
   for(int i=0;i<tabs.Items.Count;i++){
    tabs.SelectedIndex=i;w.UpdateLayout();
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(580,699,96,96,PixelFormats.Pbgra32);
    bmp.Render((Visual)w.Content);
    var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
    using(var file=System.IO.File.Create("tab"+i+".png"))enc.Save(file);
   }
   if(Dirty()||AimLab.Pack(original,edit).Count!=0)throw new Exception("Unexpected changes");
   using(var live=Hid.Open()){
    var current=mouse.Read(live,true);
    Sync(current,false);Battery(current);
    if(original["stage"]!=current["stage"])throw new Exception("Live stage");
   }
   int oldStage=original["stage"],next=oldStage%4;
   edit["dpi"+next]=1250;edit["rate"]=(original["rate"]+1)%4;
   var plan=StageTarget(original,edit,next);
   if(plan["rate"]!=original["rate"]||plan["stage"]!=next+1||plan["dpi"+next]!=1250)throw new Exception("Stage isolation");
   var sample=new V(original);sample["stage"]=next+1;Sync(sample,false);
   if(original["stage"]!=next+1||edit["dpi"+next]!=1250||!Dirty()||!stages[next].Content.ToString().Contains("当前"))throw new Exception("Sync");
   original["stage"]=oldStage;
   System.IO.File.WriteAllLines("check.txt",original.Select(x=>x.Key+"="+x.Value));return;
  }
  SetupTray();
  w.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
   if(!exit&&Pref("tray",true)){e.Cancel=true;w.Hide();return;}
   if(saving||Dirty()&&MessageBox.Show("退出并放弃未应用的修改？","MouseLite",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;exit=false;}
  };
  w.Closed+=delegate{tray.Visible=false;tray.Dispose();app.Shutdown();};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  int ticks=0;
  timer.Tick+=delegate{
   if(w.IsVisible&&w.WindowState!=WindowState.Minimized||++ticks>=20){ticks=0;if(!dialog)Run(false,true);}
  };timer.Start();
  if(!args.Contains("--tray"))w.Show();
  app.Dispatcher.BeginInvoke(new Action(()=>Run(false,false)));
  if(args.Contains("--smoke")){
   var stop=new DispatcherTimer{Interval=TimeSpan.FromSeconds(6)};
   stop.Tick+=delegate{System.IO.File.WriteAllText("smoke.txt",online+" "+msg.Text+" "+System.Diagnostics.Process.GetCurrentProcess().WorkingSet64+" private="+System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64);stop.Stop();Quit();};stop.Start();
  }
  app.Run();
 }
 [STAThread] static void Main(string[] args){
  SetProcessDPIAware();
  bool first;
  using(var mutex=new System.Threading.Mutex(true,args.Contains("--check")?"MouseLite.Check":"MouseLite.AimLab",out first)){
   if(!first){MessageBox.Show("MouseLite 已在运行，请点击托盘电量图标。");return;}
   try{new PanelApp().Start(args);}catch(Exception e){
    if(args.Contains("--check")||args.Contains("--smoke"))System.IO.File.WriteAllText("error.txt",e.ToString());else MessageBox.Show(e.Message,"MouseLite");
   }
  }
 }
}



