using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Globalization;
using System.Media;

partial class Ticker {
    static Button AlertButton(string text,int x,int y,int w){
        return new Button{Text=text,Left=x,Top=y,Width=w,Height=33,FlatStyle=FlatStyle.System};
    }
    void AlertDialog(){
        tip.Hide(this);
        using(var f=new Form{Text="行情窗   /   价格与异动提醒",ClientSize=new Size(644,505),StartPosition=FormStartPosition.CenterScreen,
            MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,TopMost=true,FormBorderStyle=FormBorderStyle.FixedDialog,
            BackColor=Color.White,Font=new Font("Microsoft YaHei UI",9.5f),AutoScaleMode=AutoScaleMode.Dpi}){
            var list=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable,Bounds=new Rectangle(16,52,612,158)};
            foreach(var col in new[]{"币种","市场","条件","冷却","状态"})list.Columns.Add(col,new[]{100,65,260,92,66}[list.Columns.Count]);
            var note=new Label{Text="仅在行情窗运行时监测，隐藏到托盘后仍有效。双击规则可编辑。",Bounds=new Rectangle(16,17,614,28)};
            var add=AlertButton("新建提醒",16,218,115);
            var edit=AlertButton("编辑",141,218,90);
            var pause=AlertButton("暂停",241,218,90);
            var del=AlertButton("删除",341,218,90);
            var test=AlertButton("测试通知",513,218,115);
            var sound=new CheckBox{Text="附加提示音",Checked=alerts.Audio,Bounds=new Rectangle(16,266,115,29)};
            var choose=AlertButton("选择 WAV",141,265,110);
            var reset=AlertButton("系统音",262,265,90);
            var filename=new Label{Bounds=new Rectangle(365,271,255,26),AutoEllipsis=true};
            var heading=new Label{Text="最近触发记录  ·  最多保留 50 条",Bounds=new Rectangle(16,316,605,26)};
            var log=new ListBox{HorizontalScrollbar=true,Bounds=new Rectangle(16,342,612,108),IntegralHeight=false};
            var done=AlertButton("关闭",525,460,103);
            var status=new Label{Bounds=new Rectangle(16,466,498,28),ForeColor=Color.DarkSlateGray};
            f.Controls.AddRange(new Control[]{list,note,add,edit,pause,del,test,sound,choose,reset,filename,heading,log,done,status});
            f.CancelButton=done;
            Func<AlertRule> selected=()=>list.SelectedItems.Count==0?null:(AlertRule)list.SelectedItems[0].Tag;
            Action buttons=()=>{
                var r=selected();pause.Enabled=del.Enabled=edit.Enabled=r!=null;
                pause.Text=r!=null&&!r.Enabled?"启用":"暂停";
            };
            Action fill=()=>{
                var current=selected();
                list.BeginUpdate();list.Items.Clear();
                foreach(var r in alerts.Rules){
                    var item=new ListViewItem(new[]{r.Coin,venues[r.Venue],r.Description(),r.Cooldown+" 分钟",r.Enabled?"监测中":"已暂停"}){Tag=r};
                    if(!r.Enabled)item.ForeColor=Color.Gray;
                    list.Items.Add(item);item.Selected=r==current;
                }
                list.EndUpdate();buttons();
                log.BeginUpdate();log.Items.Clear();log.Items.AddRange(alerts.Log.ToArray());log.EndUpdate();
                filename.Text=string.IsNullOrEmpty(alerts.Wav)?"Windows 默认提示音":Path.GetFileName(alerts.Wav);
                status.Text=alertSaveWarning?"无法写入本地配置":alerts.Rules.Count==0?"尚未添加规则，点击「新建提醒」开始。":"已启用 "+alerts.Rules.Count(r=>r.Enabled)+" 条 · 冷却期间不重复通知";
            };
            list.SelectedIndexChanged+=(s,e)=>buttons();
            add.Click+=(s,e)=>EditAlert(f,null);
            edit.Click+=(s,e)=>{if(selected()!=null)EditAlert(f,selected());};
            list.DoubleClick+=(s,e)=>edit.PerformClick();
            pause.Click+=(s,e)=>{var r=selected();if(r==null)return;r.Enabled=!r.Enabled;r.Reset();SaveAlerts();RefreshAll();};
            del.Click+=(s,e)=>{var r=selected();if(r!=null&&MessageBox.Show(f,"删除 "+r.Coin+" "+venues[r.Venue]+" "+r.Description()+"？","删除提醒",MessageBoxButtons.YesNo)==DialogResult.Yes){alerts.Rules.Remove(r);SaveAlerts();}};
            sound.CheckedChanged+=(s,e)=>{alerts.Audio=sound.Checked;SaveAlerts();};
            reset.Click+=(s,e)=>{alerts.Wav="";sound.Checked=true;SaveAlerts();};
            choose.Click+=(s,e)=>{
                using(var picker=new OpenFileDialog{Filter="WAV 音频|*.wav",CheckFileExists=true}){
                    if(picker.ShowDialog(f)!=DialogResult.OK)return;
                    try{
                        using(var p=new SoundPlayer(picker.FileName))p.Load();
                        alerts.Wav=picker.FileName;sound.Checked=true;SaveAlerts();
                    }catch{MessageBox.Show(f,"无法读取音频，请选择 PCM WAV 文件。");}
                }
            };
            test.Click+=(s,e)=>{tray.ShowBalloonTip(5000,"行情窗 · 通知测试","这是一条测试通知，未触发真实行情提醒。",ToolTipIcon.Info);Sound();};
            done.Click+=(s,e)=>f.Close();
            if(selfTest)f.Shown+=(s,e)=>f.BeginInvoke((Action)(()=>{
                add.PerformClick();
                if(list.Items.Count>0){
                    list.Items[0].Selected=true;buttons();PreviewForm(f,"alerts");
                    pause.PerformClick();
                }
                f.Close();
            }));
            AlertsChanged+=fill;
            try{fill();f.ShowDialog(this);}finally{AlertsChanged-=fill;}
        }
    }

    void EditAlert(Form parent,AlertRule original){
        var r=original??new AlertRule{Coin=coins[0],Venue=view==2?1:0,Kind=0,Minutes=5,Cooldown=10,Enabled=true};
        using(var f=new Form{Text=original==null?"新建提醒":"编辑提醒",BackColor=Color.White,ShowInTaskbar=false,TopMost=true,
            Font=parent.Font,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(414,397),MinimizeBox=false,MaximizeBox=false,
            FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.Dpi}){
            Func<string,int,Label> label=(text,y)=>{
                var l=new Label{Text=text,Bounds=new Rectangle(18,y+4,y==94||y==297?372:138,26)};f.Controls.Add(l);return l;
            };
            Func<int,string[],int,ComboBox> combo=(y,values,index)=>{
                var c=new ComboBox{Left=160,Top=y,Width=232,DropDownStyle=ComboBoxStyle.DropDownList};
                c.Items.AddRange(values);c.SelectedIndex=index;f.Controls.Add(c);c.BringToFront();return c;
            };
            label("自选币种",17);var names=coins.Concat(new[]{r.Coin}).Distinct().ToArray();
            var coin=combo(17,names,Array.IndexOf(names,r.Coin));
            label("市场",59);var market=combo(59,venues,r.Venue);
            var price=label("",94);price.ForeColor=Color.DarkSlateGray;
            label("触发条件",132);var kind=combo(132,conditions,r.Kind);
            label("统计时间",174);var period=combo(174,new[]{"1 分钟","5 分钟","15 分钟"},Array.IndexOf(new[]{1,5,15},r.Minutes));
            var unit=label("",216);
            var limit=new TextBox{Text=original==null?"":Exact(r.Limit),Bounds=new Rectangle(160,216,232,30)};
            label("冷却时间（分钟）",258);
            var cooldown=new NumericUpDown{Minimum=0,Maximum=1440,Value=r.Cooldown,Bounds=new Rectangle(160,258,232,30)};
            var help=label("",297);help.Height=43;help.ForeColor=Color.DimGray;
            var save=AlertButton("保存",285,348,107);var cancel=AlertButton("取消",169,348,105);
            cancel.DialogResult=DialogResult.Cancel;f.CancelButton=cancel;f.AcceptButton=save;
            f.Controls.AddRange(new Control[]{limit,cooldown,save,cancel});limit.BringToFront();cooldown.BringToFront();
            Action hint=()=>{
                int j=market.SelectedIndex;string name=(string)coin.SelectedItem;
                Price q;
                price.Text="最近报价   "+(!failed[j]&&(DateTime.UtcNow-stamp[j]).TotalSeconds<=interval+9&&quotes[j].TryGetValue(name,out q)?Exact(q.value)+" USDT":"—");
                period.Enabled=kind.SelectedIndex>=2;
                unit.Text=period.Enabled?"幅度（%）":"目标价（USDT）";
                help.Text=period.Enabled?"从时间窗口内的最低价算上涨，或从最高价算下跌。首次达到阈值时通知。":"从下一笔有效报价开始监测。只有穿越目标价时才提醒，已越线时不会立即通知。";
            };
            coin.SelectedIndexChanged+=(s,e)=>hint();market.SelectedIndexChanged+=(s,e)=>hint();
            kind.SelectedIndexChanged+=(s,e)=>{limit.Clear();hint();};
            save.Click+=(s,e)=>{
                decimal value;
                if(!decimal.TryParse(limit.Text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value)||value<=0||value>1000000000m||value!=decimal.Round(value,12)||kind.SelectedIndex==3&&value>=100){
                    MessageBox.Show(f,"请输入正数，使用小数点，不带千位分隔符。跌幅需小于 100%。");return;
                }
                var rule=new AlertRule{Coin=(string)coin.SelectedItem,Venue=market.SelectedIndex,Kind=kind.SelectedIndex,
                    Minutes=new[]{1,5,15}[period.SelectedIndex],Limit=value,Cooldown=(int)cooldown.Value,Enabled=r.Enabled};
                if(markets[rule.Venue].Count>0&&!markets[rule.Venue].Contains(rule.Coin)){MessageBox.Show(f,"币安当前没有该市场的 USDT 交易对。");return;}
                if(alerts.Rules.Any(x=>x!=original&&rule.Same(x))){MessageBox.Show(f,"已有相同条件的提醒。");return;}
                if(original==null)alerts.Rules.Add(rule);
                else if(original.Same(rule))original.Cooldown=rule.Cooldown;
                else alerts.Rules[alerts.Rules.IndexOf(original)]=rule;
                SaveAlerts();RefreshAll();f.Close();
            };
            if(selfTest)f.Shown+=(s,e)=>f.BeginInvoke((Action)(()=>{
                limit.Text="50000";PreviewForm(f,"alert-editor");save.PerformClick();
            }));
            hint();f.ShowDialog(parent);
        }
    }
}
