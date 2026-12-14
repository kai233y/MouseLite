// MouseLite, 2026. Protocol adapted from seerge/G-Helper (GPL-3.0).
using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Values=System.Collections.Generic.Dictionary<string,int>;
interface IMouse {
 Values Read(Hid h,bool powerOnly);
 void Apply(Hid h,Values before,Values after);
}
sealed class AimLab : IMouse {
 public static readonly int[] Sources={496,497,498,484,485,486,488,489};
 static int RGB(byte[] r,int i){return r[i]*65536+r[i+1]*256+r[i+2];}
 public Values Read(Hid h,bool powerOnly){
  var v=new Values();
  byte[] r=h.Send(18,7);
  if(r[5]>100)throw new IOException("电量数据无效");
  v["battery"]=r[5];v["charging"]=r[10];v["sleep"]=r[6];v["warn"]=r[7];

  r=h.Send(18,0);
  if(r[11]>4||r[12]<1||r[12]>4)throw new IOException("配置数据异常，请唤醒鼠标");
  v["profile"]=r[11];v["stage"]=r[12];if(powerOnly)return v;
  r=h.Send(18,4,0);
  v["rate"]=r[13]&7;v["debounce"]=r[15];v["snap"]=r[17];v["angle"]=BitConverter.ToInt16(r,19);
  r=h.Send(18,4,2);
  var c=h.Send(18,4,3);
  for(int i=0;i<4;i++){
   v["dpi"+i]=(BitConverter.ToUInt16(r,5+4*i)+1)*50;
   v["color"+i]=RGB(c,5+3*i);
  }
  Optional(delegate{r=h.Send(18,4,1);v["accel"]=r[5];v["decel"]=r[7];});
  Optional(delegate{v["lift"]=h.Send(18,6)[8];});
  Optional(delegate{r=h.Send(18,3,0);v["mode"]=r[5]>6?240:r[5];v["bright"]=r[6];v["rgb"]=RGB(r,7);});
  Optional(delegate{r=h.Send(18,5,0);for(int i=0;i<8;i++)v["key"+i]=BitConverter.ToUInt16(r,5+i*2);});
  return v;
 }
 static void Optional(Action a){try{a();}catch(IOException){}}
 public static List<int[]> Pack(Values b,Values v){
  var list=new List<int[]>();
  Func<string,bool> changed=k=>v.ContainsKey(k)&&b.ContainsKey(k)&&v[k]!=b[k];
  if(changed("profile")){
   if(v["profile"]<0||v["profile"]>4||v.Keys.Count(k=>changed(k))!=1)throw new IOException("请单独切换板载配置");
   list.Add(new[]{80,2,v["profile"]});return list;
  }
  for(int i=0;i<4;i++){
   if(changed("dpi"+i)||changed("color"+i)){
    int d=v["dpi"+i],c=v["color"+i];
    if(d<50||d>36000||d%50!=0)throw new IOException("DPI 应为 50 到 36000，步长 50");
    d=d/50-1;
    list.Add(new[]{81,49,i,0,d&255,d>>8,c>>16,c>>8&255,c&255});
   }
  }
  string[] names={"rate","debounce","snap","accel","decel","stage"};
  for(int i=0;i<names.Length;i++)if(changed(names[i]))list.Add(new[]{81,49,i+4,0,v[names[i]]});
  if(changed("angle"))list.Add(new[]{81,49,11,0,v["angle"]&255,v["angle"]>>8&255});
  if(changed("lift"))list.Add(new[]{81,53,255,0,255,v["lift"]});
  if(changed("sleep")||changed("warn"))list.Add(new[]{81,55,0,0,v["sleep"],0,v["warn"]});
  if(changed("mode")||changed("bright")||changed("rgb")){
   int c=v["rgb"];
   list.Add(new[]{81,40,1,0,v["mode"],v["bright"],c>>16,c>>8&255,c&255,0,0,0});
  }
  foreach(int i in new[]{1,2,3,4,5,6,7,0})if(changed("key"+i)){
   int s=Sources[i],d=v["key"+i];
   list.Add(new[]{81,33,0,0,s&255,s>>8,d&255,d>>8});
  }
  if(Enumerable.Range(0,8).Any(i=>changed("key"+i))&&!Enumerable.Range(0,6).Any(i=>v["key"+i]==496))throw new IOException("至少保留一个左键");
  return list;
 }
 public void Apply(Hid h,Values before,Values after){
  var packets=Pack(before,after);
  var now=Read(h,false);
  if(before.Any(p=>p.Key!="battery"&&p.Key!="charging"&&(!now.ContainsKey(p.Key)||now[p.Key]!=p.Value)))
   throw new IOException("设备设置已改变，请刷新后重试");
  foreach(var cmd in packets)h.Send(cmd);
  if(packets.Count>0){h.Send(80,3);System.Threading.Thread.Sleep(160);}
 }
}


