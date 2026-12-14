using System;
using System.Linq;
using V=System.Collections.Generic.Dictionary<string,int>;
class Tests {
 static V b=new V{{"profile",0},{"dpi0",800},{"color0",0xc100ff},{"angle",0},{"stage",3},{"rate",3},{"key0",496},{"key1",497},{"key2",498},{"key3",484},{"key4",485},{"key5",486},{"sleep",2},{"warn",20},{"mode",2},{"rgb",0xff0000},{"bright",50},{"lift",0}};
 static void Check(string k,int n,params int[] expected){
  var v=new V(b);v[k]=n;
  if(!AimLab.Pack(b,v).Single().SequenceEqual(expected))throw new Exception(k);
 }
 static void Reject(string k,int n){
  var v=new V(b);v[k]=n;
  try{AimLab.Pack(b,v);}catch(System.IO.IOException){return;}throw new Exception(k);
 }
 static void Main(){
  if(AimLab.Pack(b,b).Count!=0)throw new Exception();
  Check("dpi0",36000,81,49,0,0,207,2,193,0,255);
  Check("dpi0",50,81,49,0,0,0,0,193,0,255);
  Check("angle",-30,81,49,11,0,226,255);
  Check("rate",2,81,49,4,0,2);
  Check("stage",1,81,49,9,0,1);
  Check("profile",4,80,2,4);
  Check("key3",246,81,33,0,0,228,1,246,0);
  Check("sleep",255,81,55,0,0,255,0,20);
  Check("mode",1,81,40,1,0,1,50,255,0,0,0,0,0);
  Check("lift",1,81,53,255,0,255,1);
  Reject("key0",0);Reject("dpi0",0);Reject("dpi0",815);Reject("dpi0",36050);Reject("profile",5);
  Console.WriteLine("16 tests passed");
 }
}
