using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.IO;
using System.Threading;

partial class Ticker:Form {
 static readonly HttpClient client=new HttpClient(new HttpClientHandler{UseProxy=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(12)};
 string[] coins={"BTC","ETH"};
 static readonly string[] urls={"https://api.binance.com/api/v3/ticker/price","https://fapi.binance.com/fapi/v2/ticker/price"};
 static readonly Color paper=Color.FromArgb(237,242,251), muted=Color.FromArgb(153,171,193), mint=Color.FromArgb(79,224,185), coral=Color.FromArgb(255,125,129), amber=Color.FromArgb(255,191,87);

 class Price { public decimal value;public int change; }
 Dictionary<string,Price>[] quotes={new Dictionary<string,Price>(),new Dictionary<string,Price>()};
 HashSet<string>[] markets={new HashSet<string>(),new HashSet<string>()};
 DateTime[] stamp=new DateTime[2];bool[] failed=new bool[2],busy=new bool[2];
 int offset,rows,extra;
 string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"USDTPanel-coins.txt");
 string[] popular="BTC ETH SOL BNB XRP DOGE ADA TRX LINK AVAX SUI LTC BCH DOT UNI AAVE PEPE NEAR TON WIF ARB OP FIL ETC XLM HBAR ZEC".Split(' ');
 static JavaScriptSerializer Parser(){return new JavaScriptSerializer{MaxJsonLength=32000000};}
 async Task LoadMarket(int j){
 try{
 var data=await client.GetStringAsync(j==0?"https://api.binance.com/api/v3/exchangeInfo?symbolStatus=TRADING":"https://fapi.binance.com/fapi/v1/exchangeInfo");
 var result=await Task.Run(()=>{
 var list=new HashSet<string>();

 var obj=(Dictionary<string,object>)Parser().DeserializeObject(data);
 foreach(Dictionary<string,object> row in (object[])obj["symbols"]){
 string coin=(string)row["baseAsset"];
 if((string)row["quoteAsset"]=="USDT"&&(string)row["status"]=="TRADING"&&(string)row["symbol"]==coin+"USDT"&&(j==0?(bool)row["isSpotTradingAllowed"]:(string)row["contractType"]=="PERPETUAL"))list.Add(coin);
 }return list;});
 if(result.Count>0)markets[j]=result;
 }catch(Exception ex){System.Diagnostics.Debug.WriteLine(ex);}
 }
 bool syncing;
 DateTime retryMarkets;
 async Task LoadBoth(){
 if(syncing)return;
 syncing=true;
 await Task.WhenAll(LoadMarket(0),LoadMarket(1));
 syncing=false;
 retryMarkets=DateTime.UtcNow.AddMinutes(markets.Any(x=>x.Count==0)?1:30);
 if(!IsDisposed)cache.Clear();
 }
 bool selfTest; string selectionTest=""; void Pick(){
 using(var form=new Form{ShowInTaskbar=false,Text="选择币种  ·  USDT",ClientSize=new Size(378,505),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Microsoft YaHei UI",10),TopMost=TopMost,BackColor=Color.White}){
 var search=new TextBox{Left=15,Top=14,Width=348};
 var hint=new Label{Left=15,Top=49,Width=350,Height=24,Text="搜索币种代码，可输入 BTC 或 BTCUSDT"};
 var list=new CheckedListBox{Left=15,Top=77,Width=348,Height=320,CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
 var info=new Label{Left=15,Top=405,Width=355,Height=30};
 var clear=new Button{Text="清空",Left=15,Top=450,Height=35,Width=80};
 var cancel=new Button{Text="取消",Left=182,Top=450,Height=35,Width=85,DialogResult=DialogResult.Cancel};
 var save=new Button{Text="应用",Left=278,Top=450,Height=35,Width=85,DialogResult=DialogResult.OK};
 form.Controls.AddRange(new Control[]{search,hint,list,info,clear,cancel,save});form.CancelButton=cancel;
 var chosen=coins.ToList();var shown=new List<string>();bool loading=false;
 Action count=()=>{save.Enabled=chosen.Count>0;info.Text="已选 "+chosen.Count+" 个  ·  按勾选顺序显示，超出屏幕可滚动";};
 Action fill=()=>{
 loading=true;list.BeginUpdate();list.Items.Clear();shown.Clear();
 string q=search.Text.Trim().ToUpperInvariant().Replace("/","");if(q.EndsWith("USDT"))q=q.Substring(0,q.Length-4);
 var all=markets[0].Union(markets[1]).OrderBy(x=>x).ToArray();
 foreach(string name in chosen.Concat(popular.Where(x=>all.Length==0||all.Contains(x))).Concat(all).Distinct().Where(x=>x.ToUpperInvariant().Contains(q)).OrderByDescending(x=>x==q)){
 int mask=(markets[0].Contains(name)?1:0)+(markets[1].Contains(name)?2:0);
 string label=new[]{"待核实","现货","永续","现货 + 永续"}[mask];
 shown.Add(name);list.Items.Add(name+"     ·     "+label,chosen.Contains(name));
 }
 hint.Text=markets.Any(x=>x.Count==0)?"市场列表加载中或不可用，已保留常用币种":"搜索代码  ·  "+all.Length+" 个币种  ·  缺少的报价显示 —";
 list.EndUpdate();loading=false;count();};
 list.ItemCheck+=(o,e)=>{if(loading)return;var name=shown[e.Index];if(e.NewValue==CheckState.Checked)chosen.Add(name);else chosen.Remove(name);count();};
 search.TextChanged+=(o,e)=>fill();clear.Click+=(o,e)=>{chosen.Clear();fill();};
  form.Shown+=async(o,e)=>{search.Focus();
 if(selfTest){
 form.BeginInvoke((Action)(()=>{
 try{clear.PerformClick();search.Text="solusdt";list.SetItemChecked(0,true);search.Text="doge";list.SetItemChecked(0,true);search.Text="sol";selectionTest+=" "+string.Join(",",chosen)+" retained="+list.GetItemChecked(0)+" save="+save.Enabled;}
 catch(Exception ex){selectionTest=ex.Message;}
 form.DialogResult=DialogResult.Cancel;form.Close();}));return;}
 if(markets.All(x=>x.Count>0))return;while(syncing&&form.Visible)await Task.Delay(100);if(markets.Any(x=>x.Count==0))await LoadBoth();if(!form.IsDisposed&&form.Visible)fill();};
 fill();
 if(form.ShowDialog(this)==DialogResult.OK&&chosen.Count>0){
 coins=chosen.ToArray();offset=0;ResizePanel();RefreshAll();
 try{File.WriteAllLines(settings,coins);}catch{MessageBox.Show("本次选择已应用，无法保存到本地。");}
 }
 }}
 protected override void OnMouseWheel(MouseEventArgs e){offset=Math.Max(0,Math.Min(coins.Length-rows,offset-Math.Sign(e.Delta)*3));Render();}
 int interval=5,view=0; DateTime next; float scale;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=500};
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 [DllImport("user32.dll")] static extern bool ReleaseCapture();
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [STAThread] static void Main(string[] args){
 ServicePointManager.DefaultConnectionLimit=12;ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;SetProcessDPIAware();Application.EnableVisualStyles();
 if(args.Length>0&&args[0]=="--test-alerts"){AlertTests();return;}
 bool test=args.Length>0&&args[0]=="--test";
 bool first;
 using(var mutex=new Mutex(true,test?null:"EmberQuoteUSDTPanel",out first)){
 if(!first)return;
 using(var f=new Ticker()){
 if(test){f.Check();return;}
 Application.Run(f);}
 }}
 void Check(){

 opt=new Options();view=0;theme=0;scale=dpi;coins="BTC ETH SOL DOGE XRP".Split(' ');ResizePanel();
 var task=Task.WhenAll(Fetch(0),Fetch(1),LoadBoth());
 while(!task.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(15);}
 string log=markets[0].Count+" / "+markets[1].Count+" markets; prices "+quotes[0].Count+" / "+quotes[1].Count+Environment.NewLine;
 foreach(var name in coins)log+=name+" "+markets[0].Contains(name)+" "+markets[1].Contains(name)+Environment.NewLine;
 var info=SnapshotText("BTC");while(!info.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(15);}
 log+=info.Result+Environment.NewLine;
 SetThrough(true);bool pass=(GetWindowLong(Handle,-20)&Pass)!=0;SetThrough(false);
 log+="Layered="+Render()+" Through="+(pass&&(GetWindowLong(Handle,-20)&Pass)==0)+Environment.NewLine;
 config=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".json");
 ready=true;opt.Alpha=77;SaveOptions();opt.Alpha=100;scale=dpi;LoadOptions();
 log+="Settings="+(opt.Alpha==77)+Environment.NewLine;
 opt.Alpha=100;ready=false;
 bool hot=Bind("H");
 log+="Hotkey="+hot+" Released="+Bind("关闭")+Environment.NewLine;
 opt.Shortcut="关闭";
 selfTest=true;SettingsDialog();Pick();File.WriteAllText(root+"check.txt",log+selectionTest);
  for(int i=0;i<3;i++){SetTheme(i);using(var img=new Bitmap(Width,Height)){using(var g=Graphics.FromImage(img)){PaintPanel(g);}img.Save(root+new[]{"preview","white","clear"}[i]+".png");}}
 LayoutTest();
 }
 Ticker(){
 ShowInTaskbar=false;Text="行情窗 · Binance USDT";FormBorderStyle=FormBorderStyle.None;TopMost=true;DoubleBuffered=true;
 BackColor=Color.FromArgb(17,24,36);StartPosition=FormStartPosition.Manual;
 using(var g=CreateGraphics())scale=g.DpiX/96f;
 try{var saved=File.ReadAllLines(settings).Where(x=>x.Length>0).Distinct().ToArray();if(saved.Length>0)coins=saved;}catch{}
 var r=Screen.PrimaryScreen.WorkingArea;Location=new Point(r.Right-(int)(264*scale)-20,r.Top+24);LoadOptions();ResizePanel();
 var m=ContextMenuStrip=new ContextMenuStrip();
 m.Items.Add("选择币种…",null,(s,e)=>Pick());m.Items.Add("立即刷新",null,(s,e)=>RefreshAll());
 var show=new ToolStripMenuItem("显示市场");m.Items.Add(show);
 for(int i=0;i<3;i++){int k=i;show.DropDownItems.Add(new[]{"现货 + 永续","仅现货","仅永续"}[i],null,(s,e)=>{view=k;ResizePanel();RefreshAll();});}
 var speed=new ToolStripMenuItem("刷新间隔");m.Items.Add(speed);
 foreach(int n in new[]{3,5,10,30}){int k=n;speed.DropDownItems.Add(n+" 秒",null,(s,e)=>{interval=k;SaveOptions();RefreshAll();});}
 var pin=new ToolStripMenuItem("始终置顶"){CheckOnClick=true,Checked=TopMost};pin.CheckedChanged+=(s,e)=>{TopMost=pin.Checked;SaveOptions();};m.Items.Add(pin);
 var themes=new ToolStripMenuItem("背景");m.Items.Insert(0,themes);
 for(int i=0;i<3;i++){int k=i;themes.DropDownItems.Add(new[]{"黑色","白色","透明"}[k],null,(s,e)=>SetTheme(k));}
 themes.DropDownOpening+=(s,e)=>{for(int i=0;i<3;i++)((ToolStripMenuItem)themes.DropDownItems[i]).Checked=i==theme;};
 AddOptions(m);
 m.Items.Add("隐藏到托盘",null,(s,e)=>TogglePanel());
 m.Items.Add("退出",null,(s,e)=>Close());
 Shown+=async(s,e)=>{LoadAlerts();CreateTray();ready=true;SetThrough(opt.Through);
 if(!Bind(opt.Shortcut))tray.ShowBalloonTip(4000,"行情窗","快捷键不可用，可在偏好设置中更换。",ToolTipIcon.Info);
 Render();RefreshAll();timer.Start();await LoadBoth();if(!IsDisposed)Render();};
 timer.Tick+=async(s,e)=>{if(DateTime.UtcNow>=next){RefreshAll();Render();}UpdateStats();HoverTick();if(!syncing&&DateTime.UtcNow>=retryMarkets)await LoadBoth();};
 FormClosing+=(s,e)=>{SaveOptions();if(registered)UnregisterHotKey(Handle,HotId);ready=false;};
 FormClosed+=(s,e)=>{timer.Dispose();tip.Dispose();if(player!=null)player.Dispose();if(tray!=null){tray.Visible=false;tray.Dispose();trayMenu.Dispose();chartIcon.Dispose();}};
 }
 NotifyIcon tray;
 ContextMenuStrip trayMenu;
 Icon chartIcon;
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
 void TogglePanel(){
 if(!Enabled)return;
 if(Visible){tip.Hide(this);Hide();return;}
 Show();Render();Activate();RefreshAll();
 }
 void CreateTray(){
 using(var bmp=new Bitmap(32,32)){
 using(var g=Graphics.FromImage(bmp)){
 g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
 using(var bg=new SolidBrush(Color.FromArgb(11,122,103)))g.FillEllipse(bg,0,0,31,31);
 using(var pen=new Pen(Color.White,3)){
 g.DrawLines(pen,new Point[]{new Point(5,21),new Point(12,14),new Point(16,18),new Point(25,9)});
 g.DrawLines(pen,new Point[]{new Point(17,9),new Point(25,9),new Point(25,17)});
 }}
 IntPtr h=bmp.GetHicon();
 try{using(var icon=Icon.FromHandle(h))chartIcon=(Icon)icon.Clone();}finally{DestroyIcon(h);}
 }
 trayMenu=new ContextMenuStrip();
 var toggle=trayMenu.Items.Add("隐藏行情窗",null,(s,e)=>TogglePanel());
 trayMenu.Items.Add("选择币种…",null,(s,e)=>{if(!Visible)TogglePanel();Pick();});
 AddOptions(trayMenu);trayMenu.Items.Add("退出",null,(s,e)=>Close());
 trayMenu.Opening+=(s,e)=>{e.Cancel=!Enabled;toggle.Text=Visible?"隐藏行情窗":"显示行情窗";};
 tray=new NotifyIcon{Icon=chartIcon,Text="行情窗 · 单击显示或隐藏",ContextMenuStrip=trayMenu};
 tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)TogglePanel();};
 tray.Visible=true;
 }
 void ResizePanel(){
 var area=Screen.FromPoint(Location).WorkingArea;


 using(var measure=new Font(opt.Family,14,FontStyle.Bold,GraphicsUnit.Pixel))extra=Math.Max(0,coins.Max(x=>TextRenderer.MeasureText(x,measure).Width)-39);
 Fit(area);
 Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-Height));

 Left=Math.Max(area.Left,Math.Min(Left,area.Right-Width));if(ready){Render();SaveOptions();}}
 protected override void OnMouseDown(MouseEventArgs e){
 if(e.Button!=MouseButtons.Left)return;

 tip.Hide(this);ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);SaveOptions();}
 void RefreshAll(){next=DateTime.UtcNow.AddSeconds(interval);for(int i=0;i<2;i++)if(!busy[i]&&(view==0||view==i+1||Watches(i)))StartFetch(i);}
 async void StartFetch(int i){await Fetch(i);if(!IsDisposed){ProcessAlerts(i);Render();}}
 async Task Fetch(int i){
 busy[i]=true;
 try{

 string json=await client.GetStringAsync(urls[i]);
 var previous=quotes[i];
 var data=await Task.Run(()=>{
 var nextQuotes=new Dictionary<string,Price>();
 foreach(var row in Parser().Deserialize<Dictionary<string,object>[]>(json)){
 string symbol=(string)row["symbol"];if(!symbol.EndsWith("USDT",StringComparison.Ordinal))continue;
 string coin=symbol.Substring(0,symbol.Length-4);
 decimal value;Price old;
 if(decimal.TryParse((string)row["price"],NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&value>0)
 nextQuotes[coin]=new Price{value=value,change=previous.TryGetValue(coin,out old)?value.CompareTo(old.value):0};
 }return nextQuotes;});
 quotes[i]=data;stamp[i]=DateTime.UtcNow;failed[i]=false;
 }catch{failed[i]=true;}finally{busy[i]=false;}
 }

 void LabelAt(Graphics g,string str,float x,float y,float size,Color col,bool right=false,bool bold=false){
 using(var f=new Font(opt.Family,size,bold&&opt.Bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
 using(var brush=new SolidBrush(col))
 using(var fmt=new StringFormat()){fmt.Alignment=right?StringAlignment.Far:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center; if(theme==2||opt.Alpha<65)for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)g.DrawString(str,f,theme==1?Brushes.White:Brushes.Black,x+i,y+j,fmt);
 g.DrawString(str,f,brush,x,y,fmt);}
 }
 int theme;
 void SetTheme(int n){theme=n;if(ready){Render();SaveOptions();}}
 void PaintPanel(Graphics g){
 Background(g);
 g.ScaleTransform(scale,scale);
 g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
 Color fg=theme==1?Color.Black:Color.White;
 for(int k=offset;k<offset+rows;k++){
 int col=(k-offset)%columns,left=col*cellWidth,y=20+26*((k-offset)/columns);
 if(col>0)using(var pen=new Pen(Color.FromArgb(85,fg)))g.DrawLine(pen,left,y-7,left,y+7);
 LabelAt(g,coins[k],left+11,y,14,fg,false,true);
 for(int j=0;j<2;j++){
 if(view!=0&&view!=j+1)continue;

 int i=j,x=left+146+extra+((view==0)?marketWidth*j:0);
 Price p;
 if(!quotes[i].TryGetValue(coins[k],out p))p=new Price();
 bool stale=failed[i]||p.value==0||(markets[i].Count>0&&!markets[i].Contains(coins[k]))||(DateTime.UtcNow-stamp[i]).TotalSeconds>interval+9;
 string v=stale?"—":FormatPrice(p.value);
 Color color=stale?fg:Direction(p.change,fg);
 DrawExtras(g,coins[k],i,x,y,stale,fg);
 LabelAt(g,v,x,y,v.Length>10?12:15,color,true,true);
 }}}
}
