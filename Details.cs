using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;
partial class Ticker {
    readonly ToolTip tip=new ToolTip{ShowAlways=true,UseAnimation=false,UseFading=false};
    string hovered;
    DateTime since,displayed;
    class Snapshot {public DateTime time;public string text;}
    Dictionary<string,Snapshot> cache=new Dictionary<string,Snapshot>();
    HashSet<string> loading=new HashSet<string>();
    static decimal Num(object v){return decimal.Parse(v.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture);}
    static string FormatPrice(decimal p){return p.ToString(p>=100?"N2":p>=1?"0.00##":"0.00########",CultureInfo.InvariantCulture);}
    async Task<string> Detail(string coin,int part){
        string symbol=Uri.EscapeDataString(coin+"USDT");
        string prefix=part==0||part==4?"https://api.binance.com/api/v3/":"https://fapi.binance.com/fapi/v1/";
        try{
            if(part>=3){
                var json=await client.GetStringAsync(prefix+"klines?symbol="+symbol+"&interval=1h&limit=24");
                var a=Parser().Deserialize<object[][]>(json).Select(row=>Num(row[4])).ToArray();
                decimal lo=a.Min(),span=a.Max()-lo;
                return (part==4?"现货  ":"永续  ")+new string(a.Select(p=>"▁▂▃▄▅▆▇█"[span==0?3:(int)((p-lo)*7/span)]).ToArray());
            }
            var obj=Parser().Deserialize<Dictionary<string,object>>(await client.GetStringAsync(prefix+(part==2?"premiumIndex":"ticker/24hr")+"?symbol="+symbol));
            if(part==2)return "最近资金费率   "+(Num(obj["lastFundingRate"])*100).ToString("0.0000")+"%";
            return (part==0?"现货":"永续")+"   "+FormatPrice(Num(obj["lastPrice"]))+"    "+Num(obj["priceChangePercent"]).ToString("+0.00;-0.00;0.00")+"%\n低 "+FormatPrice(Num(obj["lowPrice"]))+"    高 "+FormatPrice(Num(obj["highPrice"]));
        }catch{return "";}
    }
    async Task<string> SnapshotText(string coin){
        bool spot=markets[0].Contains(coin),perp=markets[1].Contains(coin);
        var skip=Task.FromResult("");
        var data=await Task.WhenAll(spot?Detail(coin,0):skip,perp?Detail(coin,1):skip,perp?Detail(coin,2):skip,spot?Detail(coin,4):perp?Detail(coin,3):skip);
        string text=string.Join("\n",data.Where(x=>x.Length>0));
        return coin+"/USDT   ·   24h   ·   "+DateTime.Now.ToString("HH:mm:ss")+"\n"+(text==""?"暂无详情":text);
    }
    async void HoverTick(){
        var point=PointToClient(Cursor.Position);
        bool active=Visible&&Enabled&&opt.Details&&!opt.Through&&!ContextMenuStrip.Visible&&!trayMenu.Visible&&ClientRectangle.Contains(point)&&MouseButtons==MouseButtons.None;
        int row=CoinAt(point);
        string coin=active&&row>=offset&&row<offset+rows?coins[row]:null;
        var now=DateTime.UtcNow;
        if(coin!=hovered){tip.Hide(this);hovered=coin;since=now;displayed=DateTime.MinValue;return;}
        if(coin==null||(now-since).TotalMilliseconds<420||loading.Contains(coin))return;
        Snapshot item;
        if(syncing&&markets.All(x=>x.Count==0))return;
        if(!cache.TryGetValue(coin,out item)||(now-item.time).TotalSeconds>30){
            loading.Add(coin);
            var text=await SnapshotText(coin);
            loading.Remove(coin);
            cache[coin]=new Snapshot{time=DateTime.UtcNow,text=text};
            return;
        }
        if(item.time<=displayed)return;
        displayed=item.time;
        tip.Show(item.text,this,Math.Max(0,Math.Min(point.X,Screen.FromControl(this).WorkingArea.Right-Left-300)),Bottom+170<Screen.FromControl(this).WorkingArea.Bottom?Height+4:-155,28000);
    }
}
