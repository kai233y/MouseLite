using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Collections.Generic;
// HID transport for Windows x64. Protocol based on G-Helper, see NOTICE.
sealed class Hid : IDisposable {
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
 [DllImport("setupapi.dll")] static extern IntPtr SetupDiGetClassDevsW(ref Guid g,IntPtr n,IntPtr w,int flags);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s,IntPtr d,ref Guid g,int i,byte[] data);
 [DllImport("setupapi.dll")] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr s,byte[] data,byte[] path,int len,out int need,IntPtr dev);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr a,int mode,int flags,IntPtr t);
 [DllImport("kernel32.dll")] static extern bool CancelIoEx(SafeFileHandle h,IntPtr op);
 [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);
 static IEnumerable<string> Paths(){
  Guid g; HidD_GetHidGuid(out g);
  var s=SetupDiGetClassDevsW(ref g,IntPtr.Zero,IntPtr.Zero,18);
  try{for(int i=0;;i++){
   var data=new byte[32]; data[0]=32;
   if(!SetupDiEnumDeviceInterfaces(s,IntPtr.Zero,ref g,i,data))break;
   var p=new byte[2048]; p[0]=8; int n;
   if(SetupDiGetDeviceInterfaceDetailW(s,data,p,p.Length,out n,IntPtr.Zero))
    yield return System.Text.Encoding.Unicode.GetString(p,4,n-6).ToLowerInvariant();
  }}finally{SetupDiDestroyDeviceInfoList(s);}
 }
 
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr p);
 [DllImport("hid.dll")] static extern void HidD_FreePreparsedData(IntPtr p);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p,[Out] ushort[] caps);
 FileStream f; SafeFileHandle h; int id,size;
 public string Link;
 Hid(string path,int report,string link){
  id=report;size=id==0?65:64;Link=link;
  h=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
  if(h.IsInvalid)throw new IOException("无法打开 HID · "+Marshal.GetLastWin32Error());
  IntPtr pp; HidD_GetPreparsedData(h,out pp);var caps=new ushort[64];HidP_GetCaps(pp,caps);HidD_FreePreparsedData(pp);if(caps[2]!=size||caps[3]!=size){h.Dispose();throw new IOException("报告长度不匹配");}f=new FileStream(h,FileAccess.ReadWrite,1,true);
 }
 public void Dispose(){f.Dispose();}
 public static Hid Open(){
  var paths=Paths().Where(p=>p.Contains("vid_0b05&pid_")).ToArray();
  foreach(var pid in new[]{"1a92","1a94"}){
   var direct=paths.FirstOrDefault(p=>p.Contains("pid_"+pid+"&mi_00"));
   if(direct!=null)return new Hid(direct,0,pid=="1a92"?"USB":"2.4 GHz");
  }
  foreach(var p in paths.Where(x=>x.Contains("pid_1ace&mi_02&col01"))){
   using(var rx=new Hid(p,1,"OMNI")){
    var b=rx.Send(0xa0,0);
    for(int i=5;i+3<b.Length && BitConverter.ToUInt16(b,i)!=0;i+=4)
     if(BitConverter.ToUInt16(b,i)==0x1a94){
      var paired=paths.FirstOrDefault(x=>x.Contains("pid_1ace&mi_02&col03") && x.Split('#')[2].Split('&')[1]==p.Split('#')[2].Split('&')[1]);
      if(paired!=null)return new Hid(paired,3,"OMNI  ·  2.4 GHz");
     }
   }
  }
  throw new IOException("未发现 Aim Lab 版，请检查连接或配对");
 }
 void Wait(IAsyncResult a,string stage){
  if(!a.IsCompleted && !a.AsyncWaitHandle.WaitOne(2000)){
   CancelIoEx(h,IntPtr.Zero);throw new IOException((id==1?"接收器":"鼠标")+stage+"超时，请检查连接后刷新");
  }
 }
 public byte[] Send(params int[] cmd){
  var b=new byte[size]; b[0]=(byte)id;
  for(int i=0;i<cmd.Length;i++)b[i+1]=(byte)cmd[i];
  HidD_FlushQueue(h);
  var a=f.BeginWrite(b,0,size,null,null);Wait(a,"发送");f.EndWrite(a);
  for(int k=0;k<5;k++){
   var r=new byte[size];a=f.BeginRead(r,0,size,null,null);Wait(a,"接收");int n=f.EndRead(a);
   if(n<21)throw new IOException("响应长度异常");
   if(r[0]==id && r[1]==cmd[0] && r[2]==cmd[1] && (cmd[0]!=18||cmd[1]!=4||r[3]==cmd[2]))return r;
   if(r[1]==255)break;
  }
  throw new IOException("设备响应异常 "+BitConverter.ToString(b,0,4));
 }
}



