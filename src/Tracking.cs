using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Landing {
    // Observations are 90-110 ms apart. A camera pan, a missing board or a
    // stale frame resets the streak; no press can be made in that state.
    internal sealed class FrameGate {
        readonly Frame before;
        Frame candidate;
        int stable;
        public string Why="等待游戏画面";
        public int Seen;
        public FrameGate(Frame beforeJump){before=beforeJump;}
        public bool Accept(Frame f){
            Seen++;
            if(f==null||!f.Ready||!f.Advanced(before)){
                stable=0;candidate=null;
                Why=f==null?"正在取景":!f.Ready?f.Reason:"上一跳后画面未切换";
                return false;
            }
            if(!f.Stable(candidate)){
                stable=1;candidate=f;
            }else{
                stable++;
            }
            Why="等待平台停稳";
            return stable>=((f.Small||f.Recovered||!f.HasRoof||f.Quality<.70)?3:2);
        }
    }
    internal sealed class History {
        const int Limit=300;
        readonly List<string> rows=new List<string>();
        string PathName {get{return Path.Combine(Timing.Folder,"recent.txt");}}
        public History(){
            try{
                var file=new FileInfo(PathName);
                if(file.Exists && file.Length<131072)rows.AddRange(File.ReadAllLines(PathName,Encoding.UTF8));
            }catch{}
        }
        // Store only numeric measurements and short status messages. No
        // screenshots, screen coordinates, names or window titles are saved.
        public void Add(string status){
            string s=DateTime.Now.ToString("MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"   "+status;
            rows.Insert(0,s.Replace("\r"," ").Replace("\n"," "));
            if(rows.Count>Limit)rows.RemoveRange(Limit,rows.Count-Limit);
            try{
                Directory.CreateDirectory(Timing.Folder);
                File.WriteAllLines(PathName,rows.ToArray(),Encoding.UTF8);
            }catch{}
        }
        public string Text {get{return rows.Count==0?"暂无记录":string.Join(Environment.NewLine,rows.ToArray());}}
    }
}
