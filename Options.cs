using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.IO;
using System.Linq;
using Microsoft.Win32;

[assembly:System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly:System.Reflection.AssemblyProduct("行情窗")]
partial class Ticker {
    public class Options {
        public int X,Y,Market,Theme,Seconds=5,Alpha=100,Size=15;
        public bool Horizontal,Rates,Lines;
        public bool Pinned=true,Through,Details=true,Bold=true,Positioned;
        public string Family="Microsoft YaHei UI",Shortcut="H";
    }
    Options opt=new Options();
    string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"USDTPanel-settings.json");
    bool ready,registered,saveError;
    float dpi;
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName="USDTPricePanel";
    const int HotId=734;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    bool Bind(string name){
        if(name=="关闭"){if(registered)UnregisterHotKey(Handle,HotId);registered=false;return true;}
        if(registered && name==opt.Shortcut)return true;
        if(name==null||name.Length!=1||name[0]<'A'||name[0]>'Z')return false;
        if(registered)UnregisterHotKey(Handle,HotId);
        registered=RegisterHotKey(Handle,HotId,0x4003,name[0]);
        if(registered)return true;
        if(opt.Shortcut!=null&&opt.Shortcut.Length==1)registered=RegisterHotKey(Handle,HotId,0x4003,opt.Shortcut[0]);
        return false;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312 && m.WParam.ToInt32()==HotId){TogglePanel();return;}
        base.WndProc(ref m);
    }
    void LoadOptions(){
        dpi=scale;
        try{
            var v=Parser().Deserialize<Options>(File.ReadAllText(config));
            if(v!=null&&v.Size>=10&&v.Size<=30&&v.Alpha>=0&&v.Alpha<=100&&v.Theme>=0&&v.Theme<=2&&v.Market>=0&&v.Market<=2&&new[]{3,5,10,30}.Contains(v.Seconds)&&!string.IsNullOrWhiteSpace(v.Family))opt=v;
        }catch{}
        if(opt.Positioned)Location=new Point(opt.X,opt.Y);
        theme=opt.Theme;view=opt.Market;interval=opt.Seconds;TopMost=opt.Pinned;
        scale=dpi*opt.Size/15f;
    }
    void SaveOptions(){
        if(!ready||selfTest)return;
        opt.X=Left;opt.Y=Top;opt.Positioned=true;opt.Market=view;opt.Seconds=interval;opt.Theme=theme;opt.Pinned=TopMost;
        try{File.WriteAllText(config,Parser().Serialize(opt));}
        catch{if(!saveError){saveError=true;MessageBox.Show("无法保存设置，本次更改仅在运行期间生效。");}}
    }
    bool Startup(){
        using(var k=Registry.CurrentUser.OpenSubKey(RunPath))
            return k!=null&&string.Equals(k.GetValue(RunName) as string,"\""+Application.ExecutablePath+"\"",StringComparison.OrdinalIgnoreCase);
    }
    void SettingsDialog(){
        tip.Hide(this);
        using(var f=new Form{Text="行情窗   /   偏好设置    v1.3.0",ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(418,380),BackColor=Color.White,Font=new Font("Microsoft YaHei UI",10),
            MaximizeBox=false,MinimizeBox=false,TopMost=true,AutoScaleMode=AutoScaleMode.Dpi}){
            Action<string,int> label=(t,y)=>f.Controls.Add(new Label{Text=t,Left=20,Top=y,AutoSize=true});
            label("字体",24);label("字号",68);label("背景不透明度",113);label("显示 / 隐藏",164);
            var font=new ComboBox{Left=142,Top=20,Width=250,DropDownStyle=ComboBoxStyle.DropDownList};
            font.Items.AddRange(new[]{"Microsoft YaHei UI","Segoe UI","Arial","Consolas","Tahoma"});
            font.SelectedItem=opt.Family;if(font.SelectedIndex<0)font.SelectedIndex=0;
            var size=new NumericUpDown{Left=142,Top=64,Minimum=10,Maximum=30,Value=opt.Size,Width=82};
            var bold=new CheckBox{Text="加粗",Left=255,Top=64,Checked=opt.Bold};
            var slider=new TrackBar{Minimum=0,Maximum=100,TickStyle=TickStyle.None,Left=138,Top=111,Width=198,Value=theme==2?0:opt.Alpha};
            var pct=new Label{Text=slider.Value+"%",Left=342,Top=112,AutoSize=true};
            slider.ValueChanged+=(s,e)=>pct.Text=slider.Value+"%";
            var hot=new ComboBox{Left=142,Top=160,Width=250,DropDownStyle=ComboBoxStyle.DropDownList};
            hot.Items.Add("关闭");for(char ch='A';ch<='Z';ch++)hot.Items.Add("Ctrl + Alt + "+ch);
            hot.SelectedIndex=registered?opt.Shortcut[0]-64:0;
            var run=new CheckBox{Text="登录 Windows 后自动启动",Left=20,Top=207,AutoSize=true};
            try{run.Checked=Startup();}catch{run.Enabled=false;}
            bool initial=run.Checked;
            var hover=new CheckBox{Text="悬停查看 24 小时行情和资金费率",Left=20,Top=242,AutoSize=true,Checked=opt.Details};
            var click=new CheckBox{Text="鼠标穿透（可从系统托盘关闭）",Left=20,Top=277,AutoSize=true,Checked=opt.Through};
            click.CheckedChanged+=(s,e)=>hover.Enabled=!click.Checked;hover.Enabled=!click.Checked;
            var cancel=new Button{Text="取消",Left=192,Top=326,Width=94,Height=36,DialogResult=DialogResult.Cancel};
            var ok=new Button{Text="保存",Left=298,Top=326,Width=94,Height=36};
            f.Controls.AddRange(new Control[]{font,size,bold,slider,pct,hot,run,hover,click,cancel,ok});f.AcceptButton=ok;f.CancelButton=cancel;
            ok.Click+=(s,e)=>{
                string shortcut=hot.SelectedIndex==0?"关闭":((char)(64+hot.SelectedIndex)).ToString();
                string original=registered?opt.Shortcut:"关闭";
                if(!Bind(shortcut)){MessageBox.Show(f,"快捷键已被占用，请换一个字母。");return;}
                opt.Shortcut=shortcut;
                try{
                    if(run.Checked!=initial)using(var k=Registry.CurrentUser.CreateSubKey(RunPath)){
                        if(run.Checked)k.SetValue(RunName,"\""+Application.ExecutablePath+"\"");
                        else k.DeleteValue(RunName,false);
                    }
                }catch{Bind(original);opt.Shortcut=original;MessageBox.Show(f,"开机启动设置失败，请检查当前用户权限。");return;}
                opt.Size=(int)size.Value;opt.Family=(string)font.SelectedItem;opt.Bold=bold.Checked;opt.Details=hover.Checked;
                scale=dpi*opt.Size/15f;
                if(slider.Value>0){opt.Alpha=slider.Value;if(theme==2)theme=0;}else theme=2;
                SetThrough(click.Checked);ResizePanel();SaveOptions();f.Close();
            };
            if(selfTest)f.Shown+=(s,e)=>f.BeginInvoke((Action)(()=>{slider.Value=56;size.Value=18;bold.Checked=false;ok.PerformClick();}));
            f.ShowDialog(this);
            if(selfTest){
                selectionTest+=" Options="+(opt.Alpha==56&&opt.Size==18&&!opt.Bold);
                opt=new Options();scale=dpi;ResizePanel();
            }
        }
    }
    void AddOptions(ContextMenuStrip menu){
        menu.Items.Add("价格与异动提醒…",null,(s,e)=>AlertDialog());
        LayoutMenu(menu);
        menu.Items.Add("偏好设置…",null,(s,e)=>SettingsDialog());
        var pass=menu.Items.Add("鼠标穿透",null,(s,e)=>{SetThrough(!opt.Through);SaveOptions();}) as ToolStripMenuItem;
        menu.Opening+=(s,e)=>{pass.Checked=opt.Through;tip.Hide(this);};
    }
}
