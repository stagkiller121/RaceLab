using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, RaceLab's own car shops as numbers and words (no engine calls: VerifyV22Shops.cs drives it offline): what the five
 // are, where one grows, which standing shop becomes one, and how their models are written in CarShops.bin.
 public sealed class CarShopKind {public string Key,Title,About;public int X,Z,Mask;public string[] Names;} // Key: the building's name in the save - never change it
 public static class CarShopRules {
  static CarShopKind K(string key,string title,string about,int x,int z,int mask,string names){return new CarShopKind{Key=key,Title=title,About=about,X=x,Z=z,Mask=mask,Names=names.Split('|')};}
  // (the order is that of CarShops.bin)
  public static readonly CarShopKind[] All={
   K("RaceLab Car Dealership","Car dealership","New cars of every kind. Your racer can buy one here.",4,4,DealerBook.All,"Volterra Motors|Volterra City|Volterra Drive|Volterra Autohaus|Volterra Select|Volterra Plaza"),
   K("RaceLab Tuning Shop","Tuning shop","Import tuners, built and sold here.",3,2,DealerBook.Tuned,"Apex Tuning|Redline Works|Boost Garage|Night Shift Tuning|Launch Control|Full Send Motorsport"),
   K("RaceLab Auto Repair","Auto repair and sales","Classics and muscle cars, put right and sold.",3,3,DealerBook.Old,"Second Gear Auto|Old Iron Garage|Main Street Auto|Hank's Auto Repair|Corner Garage|Chrome and Steel"),
   K("RaceLab Quick Lube","Quick lube and used cars","An oil change in ten minutes, and used cars in the yard.",3,3,DealerBook.All,"Quick Lube Express|Ten Minute Lube|Lube and Go|Drip Stop|Slick's Quick Lube|Express Oil and Cars"),
   K("RaceLab Tire Center","Tire and wheel center","Tires, wheels, and the trucks to put them on.",2,3,DealerBook.Trucks,"Tire and Wheel Center|Round Trip Tires|Big Tread|Four Corners Tire|Rolling Stock Wheels|Grip City Tires")};
  public static int Of(string building){for(int i=0;i<All.Length;i++)if(All[i].Key==building)return i;return -1;}
  public const int Chance=60; // of a thousand lots one would fit on
  public const float FirstWait=180f,Clear=250f; // seconds of running city before a standing shop is turned into one; metres from the player it stays away
  // How many of ours at most, in a city with this many small shops and `known` car shops of other kinds.
  public static int Cap(int shops,int known){int c=Math.Max(3,Math.Min(12,2+Math.Max(0,shops)/40));return known>=2?Math.Min(c,2):c;}
  // Which of them comes on a lot where the game wants to build an ordinary small shop (-1: the ordinary one).
  // standing: ours by kind, those being built too; given: handed out since they were counted; none: the city has no car shop at all.
  public static int Grow(int width,int length,int[] standing,int given,int shops,int known,bool on,uint roll){int all=given;foreach(int n in standing)all+=n;bool none=all==0&&known==0;
   if(!none&&(!on||all>=Cap(shops,known)||roll%1000u>=Chance))return -1;return Fit(width,length,standing,roll/1000u);}
  // The one for a lot: as wide as it, no longer than it; one the city has fewest of, then the longest, then by the number.
  public static int Fit(int width,int length,int[] standing,uint roll){int best=-1,score=int.MinValue;for(int k=0;k<All.Length;k++){int i=(int)((k+roll)%(uint)All.Length);CarShopKind q=All[i];if(q.X!=width||q.Z>length)continue;int s=-100*(standing!=null?standing[i]:0)+q.Z;if(s>score){score=s;best=i;}}return best;}
  // Is it time to turn a standing shop into one? ran: seconds the city has run since the first count; asked: somebody looks for a car shop
  public static bool Turn(bool none,bool asked,float ran){return none&&(asked||ran>=FirstWait);}
  // The level it has after going up (0-2): all its levels are the same building.
  public static byte Up(byte level){return (byte)Math.Min(2,level+1);}

  // ---- CarShops.bin ---- "RLCS", int 1, byte count; for each: byte length + key, byte x, byte z, 8 pieces (int length, bytes):
  // near model, colour (jpg 1024), XYS (jpg 512), ACI (jpg 512), far model, colour, XYS, ACI (png 128)
  public sealed class Shop {public string Key;public int X,Z;public byte[][] Piece=new byte[8][];}
  public sealed class Model {public Vector3[] V,N;public Vector4[] T;public Vector2[] U;public int[] I;public Vector3 Low,High;}
  static int Int(byte[] b,ref int at){if(at<0||at>b.Length-4)throw new FormatException("CarShops: cut off");int v=b[at]|b[at+1]<<8|b[at+2]<<16|b[at+3]<<24;at+=4;return v;}
  static float Num(byte[] b,ref int at){Int(b,ref at);return BitConverter.ToSingle(b,at-4);}
  public static List<Shop> Read(byte[] b){int at=0;if(b==null||b.Length<9||b[0]!='R'||b[1]!='L'||b[2]!='C'||b[3]!='S')throw new FormatException("CarShops: not that file");at=4;if(Int(b,ref at)!=1)throw new FormatException("CarShops: another version");int n=b[at++];List<Shop> o=new List<Shop>();
   for(int i=0;i<n;i++){if(at>=b.Length||at+b[at]+3>b.Length)throw new FormatException("CarShops: cut off");Shop s=new Shop();int l=b[at++];s.Key=Encoding.ASCII.GetString(b,at,l);at+=l;s.X=b[at++];s.Z=b[at++];for(int k=0;k<8;k++){int len=Int(b,ref at);if(len<=0||len>b.Length-at)throw new FormatException("CarShops: cut off");s.Piece[k]=new byte[len];Buffer.BlockCopy(b,at,s.Piece[k],0,len);at+=len;}o.Add(s);}return o;}
  static Vector3 Oct(byte a,byte b){float x=(sbyte)a/127f,y=(sbyte)b/127f,z=1f-Math.Abs(x)-Math.Abs(y);if(z<0f){float t=x;x=(1f-Math.Abs(y))*(t>=0f?1f:-1f);y=(1f-Math.Abs(t))*(y>=0f?1f:-1f);}float l=(float)Math.Sqrt(x*x+y*y+z*z);return new Vector3(x/l,y/l,z/l);}
  // int corners, int indices, 6 floats (lowest, highest corner); then place 3 x ushort, uv 2 x ushort, normal 2 x sbyte, tangent 2 x sbyte, its sign 1 byte, each for all corners; indices ushort
  public static Model Mesh(byte[] b){int at=0,n=Int(b,ref at),m=Int(b,ref at);if(n<3||n>65000||m<3||m%3!=0||b.Length!=32+n*15+m*2)throw new FormatException("CarShops: a model of the wrong size");Model o=new Model{V=new Vector3[n],N=new Vector3[n],T=new Vector4[n],U=new Vector2[n],I=new int[m]};
   o.Low=new Vector3(Num(b,ref at),Num(b,ref at),Num(b,ref at));o.High=new Vector3(Num(b,ref at),Num(b,ref at),Num(b,ref at));Vector3 d=o.High-o.Low;int p=32,u=p+n*6,q=u+n*4,t=q+n*2,w=t+n*2,x=w+n;
   for(int i=0;i<n;i++){o.V[i]=new Vector3(o.Low.x+d.x*U2(b,p+i*6)/65535f,o.Low.y+d.y*U2(b,p+i*6+2)/65535f,o.Low.z+d.z*U2(b,p+i*6+4)/65535f);o.U[i]=new Vector2(U2(b,u+i*4)/65535f,U2(b,u+i*4+2)/65535f);o.N[i]=Oct(b[q+i*2],b[q+i*2+1]);Vector3 g=Oct(b[t+i*2],b[t+i*2+1]);o.T[i]=new Vector4(g.x,g.y,g.z,b[w+i]!=0?-1f:1f);}
   for(int i=0;i<m;i++){int k=U2(b,x+i*2);if(k>=n)throw new FormatException("CarShops: a corner that is not there");o.I[i]=k;}return o;}
  static int U2(byte[] b,int at){return b[at]|b[at+1]<<8;}
 }
}
