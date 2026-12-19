using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Ticker {
    static void AlertTests(){
        int passed=0;
        Action<bool,string> check=(ok,text)=>{if(!ok)throw new Exception(text);passed++;};
        try{
            var t=DateTime.UtcNow;
            var r=new AlertRule{Coin="BTC",Venue=0,Kind=0,Limit=100,Minutes=1,Cooldown=1,Enabled=true};
            Func<int,decimal,bool> at=(s,p)=>r.Observe(t.AddSeconds(s),p,20);
            check(!at(0,101),"initial");
            check(!at(5,99)&&at(10,100),"cross up");
            check(!at(15,100)&&!at(20,102),"duplicate");
            check(!at(25,98)&&!at(30,101),"cooldown");
            check(!at(45,97)&&!at(60,98)&&at(70,101),"rearm");
            r.Cooldown=0;r.Kind=1;r.Reset();
            check(!at(75,101)&&at(80,99),"cross down");
            check(!at(85,110)&&!at(125,80),"gap");
            r.Kind=2;r.Limit=5;r.Reset();
            check(!at(130,100)&&!at(135,98)&&at(140,103),"rolling rise");
            check(!at(145,107)&&!at(150,107),"rolling latch");
            check(!at(155,100)&&at(160,104),"rolling rearm");
            r.Kind=3;r.Reset();
            check(!at(165,101)&&!at(170,110)&&at(175,104),"rolling fall");
            r.Reset();at(180,120);
            foreach(int s in new[]{195,210,225,240})at(s,119);
            check(!at(241,114),"expired high");
            r.Kind=0;r.Limit=0.00000125m;r.Reset();
            check(!at(245,0.00000124m)&&at(246,0.00000125m),"precision");
            r.Enabled=false;check(!at(247,100),"pause");
            r.Enabled=true;
            var restored=Parser().Deserialize<AlertRule>(Parser().Serialize(r));
            check(restored.Valid()&&restored.Same(r)&&restored.LastTicks==r.LastTicks,"serialization");
            using(var f=new Ticker()){
                f.selfTest=true;f.coins=new[]{"BTC","ETH"};
                f.alertPath=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString()+".json");
                f.alerts.Rules.Add(restored);
                f.SaveAlerts();f.SaveAlerts();f.alerts=new AlertData();f.LoadAlerts();
                check(f.Watches(0)&&!f.Watches(1)&&f.alerts.Rules.Count==1,"save and load");
                f.alerts.Rules.Clear();
                f.AlertDialog();
                check(f.alerts.Rules.Count==1&&f.alerts.Rules[0].Limit==50000m,"create rule");
                check(!f.alerts.Rules[0].Enabled,"pause rule");
                var rule=f.alerts.Rules[0];rule.Enabled=true;rule.Cooldown=0;
                f.markets[rule.Venue].Add(rule.Coin);
                Action<int,decimal> input=(n,p)=>{
                    f.stamp[rule.Venue]=t.AddSeconds(n);
                    f.quotes[rule.Venue][rule.Coin]=new Price{value=p};
                    f.ProcessAlerts(rule.Venue);
                };
                input(0,49999);input(3,50001);input(6,50002);
                check(f.alerts.Log.Count==1&&f.alerts.Log[0].Contains("50001"),"trigger log");
                input(9,49000);f.failed[rule.Venue]=true;input(12,49000);
                f.failed[rule.Venue]=false;input(15,51000);
                check(f.alerts.Log.Count==1,"no reconnect notification");
                f.LoadAlerts();check(f.alerts.Log.Count==1,"log retention");
            }
            File.WriteAllText(root+"alert-tests.txt","PASS "+passed);
        }catch(Exception e){File.WriteAllText(root+"alert-tests.txt",e.ToString());Environment.ExitCode=1;}
    }
    static void PreviewForm(Form f,string name){
        using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(root+name+".png");}
    }
}
