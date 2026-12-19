using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Ticker {
    int columns=1,cellWidth,marketWidth;
    void LayoutMenu(ContextMenuStrip menu){
        var layout=new ToolStripMenuItem("显示布局");
        var across=new ToolStripMenuItem("横向排列");
        var rate=new ToolStripMenuItem("24 小时涨跌幅");
        var line=new ToolStripMenuItem("迷你走势 · 24 根小时线");
        layout.DropDownItems.AddRange(new ToolStripItem[]{across,rate,line,new ToolStripSeparator()});
        layout.DropDownOpening+=(s,e)=>{
            across.Checked=opt.Horizontal;rate.Checked=opt.Rates;line.Checked=opt.Lines;
        };
        across.Click+=(s,e)=>{opt.Horizontal=!opt.Horizontal;ResizePanel();};
        rate.Click+=(s,e)=>{opt.Rates=!opt.Rates;ResizePanel();};
        line.Click+=(s,e)=>{opt.Lines=!opt.Lines;ResizePanel();};
        layout.DropDownItems.Add("恢复极简竖排",null,(s,e)=>{
            opt.Horizontal=opt.Rates=opt.Lines=false;ResizePanel();
        });
        menu.Items.Add(layout);
    }
    void Fit(Rectangle area){
        marketWidth=106+(opt.Rates?78:0)+(opt.Lines?78:0);
        cellWidth=52+extra+marketWidth*(view==0?2:1);
        scale=Math.Min(dpi*opt.Size/15f,(area.Width-2f)/cellWidth);
        columns=opt.Horizontal?Math.Min(coins.Length,Math.Max(1,(int)(area.Width/scale/cellWidth))):1;
        int maxLines=Math.Max(1,(int)((area.Height/scale-14)/26));
        rows=Math.Min(coins.Length,columns*maxLines);
        offset=Math.Min(offset,coins.Length-rows);
        int lines=(rows+columns-1)/columns;
        ClientSize=new Size((int)Math.Ceiling(cellWidth*columns*scale),(int)Math.Ceiling((14+26*lines)*scale));
        hovered=null;tip.Hide(this);
    }
    int CoinAt(Point p){
        int col=(int)(p.X/scale/cellWidth);
        return offset+Math.Min(columns-1,col)+columns*Math.Max(0,(int)((p.Y/scale-7)/26));
    }
    class Stats {
        public decimal? percent;
        public decimal[] prices;
        public DateTime rateTime,lineTime,rateRetry,lineRetry;
    }
    readonly Dictionary<string,Stats> stats=new Dictionary<string,Stats>();
    readonly HashSet<string> pending=new HashSet<string>();
    static string StatsId(string coin,int j){return j+"/"+coin;}
    async Task ReadStats(string coin,int j,bool chart){
        string id=StatsId(coin,j);
        Stats item;
        if(!stats.TryGetValue(id,out item))stats[id]=item=new Stats();
        string prefix=j==0?"https://api.binance.com/api/v3/":"https://fapi.binance.com/fapi/v1/";
        string symbol=Uri.EscapeDataString(coin+"USDT");
        try{
            if(chart){
                var data=await client.GetStringAsync(prefix+"klines?symbol="+symbol+"&interval=1h&limit=24");
                var prices=Parser().Deserialize<object[][]>(data).Select(row=>Num(row[4])).ToArray();
                if(prices.Length<2)throw new FormatException();
                item.prices=prices;item.lineTime=DateTime.UtcNow;item.lineRetry=item.lineTime.AddMinutes(5);
            }else{
                var data=await client.GetStringAsync(prefix+"ticker/24hr?symbol="+symbol);
                var obj=Parser().Deserialize<Dictionary<string,object>>(data);
                item.percent=Num(obj["priceChangePercent"]);item.rateTime=DateTime.UtcNow;
                item.rateRetry=item.rateTime.AddMinutes(1);
            }
        }catch{
            if(chart)item.lineRetry=DateTime.UtcNow.AddSeconds(30);
            else item.rateRetry=DateTime.UtcNow.AddSeconds(30);
        }
    }
    int cursor;
    async void UpdateStats(){
        if(!Visible||(!opt.Lines&&!opt.Rates))return;
        // Only queue visible instruments. Leave the regular quote loop independent.
        for(int attempt=0;attempt<rows*2;attempt++){
            int slot=cursor%(rows*2);
            int k=offset+slot/2,j=slot%2;
            if(pending.Count>=4)return;
            cursor=slot+1;
            var coin=coins[k];
            if((view!=0&&view!=j+1)||!markets[j].Contains(coin))continue;
            string id=StatsId(coin,j);
            if(pending.Contains(id))continue;
            Stats item;
            if(!stats.TryGetValue(id,out item))stats[id]=item=new Stats();
            var jobs=new List<Task>();
            if(opt.Rates&&item.rateRetry<=DateTime.UtcNow)jobs.Add(ReadStats(coin,j,false));
            if(opt.Lines&&item.lineRetry<=DateTime.UtcNow)jobs.Add(ReadStats(coin,j,true));
            if(jobs.Count==0)continue;
            pending.Add(id);
            await Task.WhenAll(jobs);
            pending.Remove(id);
            if(!IsDisposed&&Visible)Render();
            return;
        }
    }
    Color Direction(decimal delta,Color fg){
        if(delta==0)return fg;
        if(delta>0)return theme==1?Color.FromArgb(0,119,87):mint;
        return theme==1?Color.FromArgb(196,38,54):coral;
    }
    void DrawExtras(Graphics g,string coin,int market,int x,int y,bool stale,Color fg){
        Stats item;
        stats.TryGetValue(StatsId(coin,market),out item);
        if(opt.Rates){
            x+=78;
            if(!stale&&item!=null&&item.percent.HasValue&&(DateTime.UtcNow-item.rateTime).TotalMinutes<3){
                decimal n=item.percent.Value;
                string text=n.ToString("+0.00;-0.00;0.00",CultureInfo.InvariantCulture)+"%";
                LabelAt(g,text,x,y,text.Length>8?10:13,Direction(n,fg),true,true);
            }else LabelAt(g,"—",x,y,12,fg,true);
        }
        if(!opt.Lines)return;
        if(stale||item==null||item.prices==null||(DateTime.UtcNow-item.lineTime).TotalMinutes>10){
            LabelAt(g,"—",x+50,y,12,fg,true);return;
        }
        var a=item.prices;decimal low=a.Min(),range=a.Max()-low;
        var points=new PointF[a.Length];
        for(int i=0;i<a.Length;i++)points[i]=new PointF(x+13+i*62f/(a.Length-1),range==0?y:y+7-14*(float)((a[i]-low)/range));
        Color col=Direction(a.Last()-a.First(),fg);
        if(theme==2||opt.Alpha<65)using(var edge=new Pen(theme==1?Color.White:Color.Black,3.5f))g.DrawLines(edge,points);
        using(var pen=new Pen(col,1.6f)){pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;g.DrawLines(pen,points);}
        using(var dot=new SolidBrush(col))g.FillEllipse(dot,x+73,points.Last().Y-2,4,4);
    }
    void LayoutTest(){
        view=0;theme=0;opt.Rates=opt.Lines=true;
        var batch=new List<Task>();
        foreach(var name in coins.Take(2))for(int j=0;j<2;j++){
            batch.Add(ReadStats(name,j,true));batch.Add(ReadStats(name,j,false));
        }
        var task=Task.WhenAll(batch);
        while(!task.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(15);}
        coins=coins.Take(2).ToArray();
        int cases=0;
        for(int mode=0;mode<3;mode++)for(int mask=0;mask<8;mask++){
            view=mode;opt.Horizontal=(mask&1)!=0;opt.Rates=(mask&2)!=0;opt.Lines=(mask&4)!=0;
            ResizePanel();
            for(int i=0;i<rows;i++){
                var pt=new Point((int)((cellWidth*(i%columns)+20)*scale),(int)((20+i/columns*26)*scale));
                if(!ClientRectangle.Contains(pt)||CoinAt(pt)!=i)throw new InvalidOperationException("Hover target");
            }
            using(var img=new Bitmap(Width,Height)){
                using(var g=Graphics.FromImage(img))PaintPanel(g);
                if(mode==0&&mask==6)img.Save(root+"stats.png");
                if(mode==1&&mask==7)img.Save(root+"strip.png");
            }
            cases++;
        }
        System.IO.File.AppendAllText(root+"check.txt",Environment.NewLine+"Layouts="+cases+" Rates="+stats.Values.Count(x=>x.percent.HasValue)+" Charts="+stats.Values.Count(x=>x.prices!=null));
    }
}
