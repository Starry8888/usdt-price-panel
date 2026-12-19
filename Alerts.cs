using System;
using System.Linq;
using System.IO;
using System.Media;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Ticker {
    static readonly string[] conditions={"向上突破","向下跌破","涨幅达到","跌幅达到"};
    static readonly string[] venues={"现货","永续"};
    static string Exact(decimal p){return p.ToString("0.############",CultureInfo.InvariantCulture);}
    public class AlertRule {
        public string Coin {get;set;}
        public int Venue {get;set;}
        public int Kind {get;set;}
        public int Minutes {get;set;}
        public int Cooldown {get;set;}
        public decimal Limit {get;set;}
        public bool Enabled {get;set;}
        public long LastTicks {get;set;}
        DateTime seen;
        decimal previous;
        bool inside;
        public void Reset(){extremes.Clear();previous=0;inside=false;seen=DateTime.MinValue;}
        public bool Valid(){
            return !string.IsNullOrWhiteSpace(Coin)&&Venue>=0&&Venue<=1&&Kind>=0&&Kind<4&&
                new[]{1,5,15}.Contains(Minutes)&&Cooldown>=0&&Cooldown<=1440&&Limit>0&&Limit<=1000000000m&&
                (Kind!=3||Limit<100);
        }
        public string Description(){
            return (Kind>=2?Minutes+" 分钟":"")+conditions[Kind]+" "+Exact(Limit)+(Kind>=2?"%":" USDT");
        }
        public bool Same(AlertRule r){
            return Coin==r.Coin&&Venue==r.Venue&&Kind==r.Kind&&Limit==r.Limit&&(Kind<2||Minutes==r.Minutes);
        }
        public bool Observe(DateTime now,decimal value,int maxGap){
            if(!Enabled||value<=0){Reset();return false;}
            if(now<seen||(now-seen).TotalSeconds>maxGap)Reset();
            seen=now;
            bool signal=false;
            if(Kind<2){
                signal=previous>0&&(Kind==0?previous<Limit&&value>=Limit:previous>Limit&&value<=Limit);
                previous=value;
            }else{
                var start=now.AddMinutes(-Minutes);
                // A monotone queue retains the rolling low for rises and high for falls.
                while(extremes.Count>0&&extremes.First.Value.Item1<start)extremes.RemoveFirst();
                while(extremes.Count>0&&(Kind==2?extremes.Last.Value.Item2>=value:extremes.Last.Value.Item2<=value))extremes.RemoveLast();
                extremes.AddLast(Tuple.Create(now,value));
                decimal basis=extremes.First.Value.Item2;
                bool hit=(Kind==2?value-basis:basis-value)*100>=basis*Limit;
                signal=hit&&!inside;
                inside=hit;
            }
            if(!signal||now.Ticks-LastTicks<TimeSpan.FromMinutes(Cooldown).Ticks)return false;
            LastTicks=now.Ticks;
            return true;
        }
        readonly LinkedList<Tuple<DateTime,decimal>> extremes=new LinkedList<Tuple<DateTime,decimal>>();
    }
    public class AlertData {
        public List<AlertRule> Rules=new List<AlertRule>();
        public List<string> Log=new List<string>();
        public string Wav="";
        public bool Audio;
    }
    AlertData alerts=new AlertData();
    string alertPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"USDTPanel-alerts.json");
    SoundPlayer player;
    bool alertSaveWarning;
    event Action AlertsChanged;
    void LoadAlerts(){
        if(!File.Exists(alertPath))return;
        try{
            var data=Parser().Deserialize<AlertData>(File.ReadAllText(alertPath));
            if(data==null||data.Rules==null||data.Log==null||data.Rules.Any(r=>r==null||!r.Valid()))throw new FormatException();
            alerts=data;
        }catch{MessageBox.Show("无法读取提醒配置，已暂停加载。请检查 "+alertPath);}
    }
    void SaveAlerts(){
        try{
            string temp=alertPath+".tmp";
            File.WriteAllText(temp,Parser().Serialize(alerts));
            if(File.Exists(alertPath))File.Replace(temp,alertPath,null);
            else File.Move(temp,alertPath);
            alertSaveWarning=false;
        }catch{
            if(!alertSaveWarning&&tray!=null)tray.ShowBalloonTip(4000,"提醒保存失败","本次修改仅在当前会话生效。",ToolTipIcon.Warning);
            alertSaveWarning=true;
        }
        if(AlertsChanged!=null)AlertsChanged();
    }
    bool Watches(int venue){return alerts.Rules.Any(r=>r.Enabled&&r.Venue==venue);}
    void Sound(){
        if(!alerts.Audio)return;
        if(!string.IsNullOrEmpty(alerts.Wav)&&File.Exists(alerts.Wav)){
            try{
                if(player!=null)player.Dispose();
                player=new SoundPlayer(alerts.Wav);
                player.Play();return;
            }catch{}
        }
        SystemSounds.Asterisk.Play();
    }
    void ProcessAlerts(int index){
        if((!selfTest&&(!ready||tray==null))||!Watches(index))return;
        var hits=new List<string>();
        foreach(var r in alerts.Rules.Where(r=>r.Enabled&&r.Venue==index)){
            Price p;
            if(failed[index]||!markets[index].Contains(r.Coin)||!quotes[index].TryGetValue(r.Coin,out p)){
                r.Reset();continue;
            }
            if(!r.Observe(stamp[index],p.value,interval+15))continue;
            string text=r.Coin+" "+venues[index]+" · "+r.Description()+" · 现价 "+Exact(p.value);
            hits.Add(text);
            alerts.Log.Insert(0,stamp[index].ToLocalTime().ToString("MM-dd HH:mm:ss")+"  "+text);
        }
        if(hits.Count==0)return;
        if(alerts.Log.Count>50)alerts.Log.RemoveRange(50,alerts.Log.Count-50);
        SaveAlerts();
        if(selfTest)return;
        tray.ShowBalloonTip(6000,"行情窗 · "+hits.Count+" 条提醒",string.Join("\n",hits.Take(2)),ToolTipIcon.Info);
        Sound();
    }
}
