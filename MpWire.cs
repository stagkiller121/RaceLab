using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v35, several players in one city, what goes over the wire. CSM ("Cities: Skylines Multiplayer") keeps the city itself the same on
 // every computer and carries our packets on its own connection: they begin with a zero, which none of its own ever does, and are taken
 // out before it looks at them (MpLink.cs). The host speaks first (Hello), so somebody without RaceLab never gets one.
 // Nothing here touches the engine or trusts the other side: every length is bounded, every number checked.
 public enum MpKind:byte {None,Hello,Me,Card,Gone,State,States,Players,Free,Town,Roads}
 public enum MpDoing:byte {Drive,Race,Chase,Garage,Menu,City,Away}

 public sealed class MpOut {
  readonly List<byte> b=new List<byte>(64);
  public const byte Protocol=1;public const int Head=5;
  public MpOut(MpKind k){b.Add(0);b.Add((byte)'R');b.Add((byte)'L');b.Add(Protocol);b.Add((byte)k);}
  public int Length{get{return b.Count;}}public byte[] All{get{return b.ToArray();}}
  public MpOut Byte(int v){b.Add((byte)v);return this;}
  public MpOut Short(int v){b.Add((byte)v);b.Add((byte)(v>>8));return this;}
  public MpOut Int(uint v){Short((int)(v&0xFFFF));return Short((int)(v>>16));}
  public MpOut Float(float v){byte[] f=BitConverter.GetBytes(RmMath.Ok(v)?v:0f);if(!BitConverter.IsLittleEndian)Array.Reverse(f);b.AddRange(f);return this;}
  // v within +-most, as 16 bits
  public MpOut Part(float v,float most){return Short(Mathf.RoundToInt(Mathf.Clamp(RmMath.Ok(v)?v/most:0f,-1f,1f)*32767f));}
  public MpOut Text(string s,int most){byte[] t=Encoding.UTF8.GetBytes(Cut(s,most));Short(t.Length);b.AddRange(t);return this;}
  static string Cut(string s,int most){s=s??"";return s.Length>most?s.Substring(0,most):s;}
 }

 // Reads what MpOut wrote. Past the end it gives zeros and says so (Bad): the packet is then thrown away as a whole.
 public sealed class MpIn {
  readonly byte[] d;int at;readonly int end;public bool Bad;public readonly MpKind Kind;
  public MpIn(byte[] data,int from,int length){d=data;at=from;end=from+length;if(!Ours(data,from,length)){Bad=true;return;}Kind=(MpKind)data[from+4];at=from+MpOut.Head;}
  public static bool Ours(byte[] d,int from,int length){return d!=null&&from>=0&&length>=MpOut.Head&&from+length<=d.Length&&d[from]==0&&d[from+1]==(byte)'R'&&d[from+2]==(byte)'L';}
  public static bool Known(byte[] d,int from){return d[from+3]==MpOut.Protocol;}
  public int Left{get{return end-at;}}
  public int Byte(){if(at>=end){Bad=true;return 0;}return d[at++];}
  public int UShort(){int a=Byte();return a|Byte()<<8;}
  public int Short(){return (short)UShort();}
  public uint Int(){uint a=(uint)UShort();return a|(uint)UShort()<<16;}
  public float Float(){if(at+4>end){Bad=true;at=end;return 0f;}float f;if(BitConverter.IsLittleEndian)f=BitConverter.ToSingle(d,at);else f=BitConverter.ToSingle(new[]{d[at+3],d[at+2],d[at+1],d[at]},0);at+=4;if(!RmMath.Ok(f)){Bad=true;return 0f;}return f;}
  public float Part(float most){return Short()/32767f*most;}
  public string Text(int most){int n=UShort();if(n>most*4||at+n>end){Bad=true;at=end;return "";}string s;try{s=Encoding.UTF8.GetString(d,at,n);}catch(Exception){Bad=true;s="";}at+=n;if(s.Length>most)s=s.Substring(0,most);return s;}
 }

 // Where a car is, and what it does there. As small as it can be: it goes out many times a second.
 public struct MpState {
  public uint T;public Vector3 P,V;public Quaternion Q;public float Steer,Damage,Lean;public byte Flags;public MpDoing Do; // T: the sender's own clock, milliseconds
  public const byte Car=1,Brake=2,Ground=4,Nitro=8,Hand=16,Drift=32,Back=64,Gas=128;public const int Size=36;
  public bool Is(byte f){return (Flags&f)!=0;}
  public void Write(MpOut o){o.Int(T).Float(P.x).Float(P.y).Float(P.z).Part(V.x,200f).Part(V.y,200f).Part(V.z,200f).Part(Q.x,1f).Part(Q.y,1f).Part(Q.z,1f).Part(Q.w,1f).Byte(Mathf.RoundToInt(Mathf.Clamp(Steer,-1f,1f)*100f)+100).Byte(Mathf.RoundToInt(Mathf.Clamp01(Damage)*255f)).Byte(Mathf.RoundToInt(Mathf.Clamp(Lean,-1f,1f)*100f)+100).Byte(Flags).Byte((int)Do).Byte(0);}
  // false: no such place (the map is 17 km wide), or cut short
  public static bool Read(MpIn i,out MpState s){s=new MpState{T=i.Int()};s.P=new Vector3(i.Float(),i.Float(),i.Float());s.V=new Vector3(i.Part(200f),i.Part(200f),i.Part(200f));s.Q=new Quaternion(i.Part(1f),i.Part(1f),i.Part(1f),i.Part(1f));s.Steer=Mathf.Clamp((i.Byte()-100)*.01f,-1f,1f);s.Damage=i.Byte()/255f;s.Lean=Mathf.Clamp((i.Byte()-100)*.01f,-1f,1f);s.Flags=(byte)i.Byte();int d=i.Byte();s.Do=d<=(int)MpDoing.Away?(MpDoing)d:MpDoing.Drive;i.Byte();
   float m=s.Q.x*s.Q.x+s.Q.y*s.Q.y+s.Q.z*s.Q.z+s.Q.w*s.Q.w;if(m<.5f||m>1.5f)s.Q=new Quaternion(0f,0f,0f,1f);else s.Q=RmMath.Norm(s.Q);return !i.Bad&&Math.Abs(s.P.x)<12000f&&Math.Abs(s.P.z)<12000f&&s.P.y>-1000f&&s.P.y<5000f;}
 }

 // Who somebody is: said once, and again when they change cars or colours.
 public sealed class MpCard {
  public int Id;public string Name="",Car="",Look="";public Vector3 Size=new Vector3(1.8f,1.4f,4.4f);public Color32 Paint=new Color32(200,200,200,255);public int Rating,Class,Kind;public bool Bike; // Look: RmStyles.Pack
  public const int NameMost=32,CarMost=200,LookMost=6000;
  public void Write(MpOut o){o.Short(Id).Text(Name,NameMost).Text(Car,CarMost).Float(Size.x).Float(Size.y).Float(Size.z).Byte(Paint.r).Byte(Paint.g).Byte(Paint.b).Short(Rating).Byte(Class+1).Byte(Kind+1).Byte(Bike?1:0).Text(Look,LookMost);}
  public static MpCard Read(MpIn i){MpCard c=new MpCard{Id=i.UShort(),Name=Clean(i.Text(NameMost)),Car=i.Text(CarMost)};c.Size=new Vector3(Mathf.Clamp(i.Float(),.4f,5f),Mathf.Clamp(i.Float(),.4f,6f),Mathf.Clamp(i.Float(),1f,20f));c.Paint=new Color32((byte)i.Byte(),(byte)i.Byte(),(byte)i.Byte(),255);c.Rating=Mathf.Clamp(i.UShort(),0,9999);c.Class=i.Byte()-1;c.Kind=i.Byte()-1;c.Bike=i.Byte()!=0;c.Look=i.Text(LookMost);if(c.Look.IndexOf('\n')>=0||c.Look.IndexOf('\r')>=0)c.Look="";if(c.Name.Length==0)c.Name="Racer "+c.Id;return i.Bad?null:c;}
  // A name on the screen: nothing the game's text would take for a colour or a line of its own.
  public static string Clean(string s){StringBuilder b=new StringBuilder();foreach(char c in s??""){if(char.IsControl(c)||c=='<'||c=='>'||b.Length>=NameMost)continue;b.Append(c);}return b.ToString().Trim();}
  public bool Same(MpCard o){return o!=null&&o.Name==Name&&o.Car==Car&&o.Look==Look&&o.Rating==Rating&&o.Class==Class&&o.Kind==Kind&&o.Paint.r==Paint.r&&o.Paint.g==Paint.g&&o.Paint.b==Paint.b;}
 }

 public struct MpPose {public Vector3 P,V;public Quaternion Q;public MpState Now;public float Old;} // Old: seconds since the newest of them, as far as this one goes

 // The way of one other car, from what comes in: always shown a little late (Delay), so that there is something before and after it to go
 // between, however unevenly the packets come. When none comes it rolls on for a moment, then stands.
 public sealed class MpTrack {
  const int N=40;readonly MpState[] s=new MpState[N];int n;double off,last=-1e9,shown=-1e9;float spread;bool any;
  public const float Ahead=.35f;public int Count{get{return n;}}public float Delay{get{return Mathf.Clamp(.075f+spread*1.25f,.1f,.4f);}}
  public MpState Newest{get{return n>0?s[n-1]:new MpState();}}
  public double Silent(double now){return now-last;}
  public void Clear(){n=0;any=false;spread=0f;shown=-1e9;}
  // now: this computer's clock, seconds. false: an old one that came late
  public bool Add(MpState x,double now){if(n>0){int d=unchecked((int)(x.T-s[n-1].T));if(d<=0&&d>-4000)return false;if(d<=0||d>8000)Clear(); /* (their clock began anew, or they were away) */}
   double o=now-x.T*.001;if(!any){off=o;any=true;}else if(o<off)off=o;else{spread=Mathf.Max(spread*.985f,(float)Math.Min(1.0,o-off));off+=Math.Min((o-off)*.02,.001);} /* (the quickest packet says how far the clocks are apart; slowly forgotten, should they drift) */
   if(n==N){Array.Copy(s,1,s,0,N-1);n--;}s[n++]=x;last=now;return true;}
  public bool At(double now,out MpPose p){p=new MpPose();if(n==0)return false;double t=now-off-Delay;if(t<shown&&shown-t<1.0)t=shown;shown=t;
   int k=n-1;while(k>0&&Ago(k,t)<0.0)k--;double a=Ago(k,t);p.Now=s[k];p.Old=k==n-1?(float)Math.Max(0.0,a):0f;
   if(a<=0.0){p.P=s[k].P;p.V=s[k].V;p.Q=s[k].Q;return true;}
   if(k==n-1){float e=(float)Math.Min(a,Ahead);p.P=s[k].P+s[k].V*(e-e*e/(2f*Ahead)*.6f);p.V=a<Ahead?s[k].V*(1f-.6f*e/Ahead):Vector3.zero;p.Q=s[k].Q;return true;}
   float dt=unchecked((int)(s[k+1].T-s[k].T))*.001f,u=Mathf.Clamp01((float)a/dt);if(Leaps(s[k],s[k+1],dt)){p.P=s[k].P;p.V=Vector3.zero;p.Q=s[k].Q;return true;}
   float u2=u*u,u3=u2*u;p.P=s[k].P*(2f*u3-3f*u2+1f)+s[k].V*((u3-2f*u2+u)*dt)+s[k+1].P*(3f*u2-2f*u3)+s[k+1].V*((u3-u2)*dt);p.V=s[k].V+(s[k+1].V-s[k].V)*u;p.Q=Between(s[k].Q,s[k+1].Q,u);return true;}
  double Ago(int k,double t){return t-s[k].T*.001;}
  // Put somewhere else (the garage, a race's grid, the reset key): it is there at once, and doesn't fly across the city.
  public static bool Leaps(MpState a,MpState b,float dt){float v=Mathf.Max(a.V.magnitude,b.V.magnitude);return (b.P-a.P).magnitude>v*dt*1.7f+9f;}
  public static Quaternion Between(Quaternion a,Quaternion b,float t){float d=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w,s=d<0f?-t:t,r=1f-t;return RmMath.Norm(new Quaternion(a.x*r+b.x*s,a.y*r+b.y*s,a.z*r+b.z*s,a.w*r+b.w*s));}
 }

 // Whether two copies of the city are still the same one. The host goes through its buildings and streets, a few at a time, and says what
 // stands where; whoever has something else there puts it right (MpTown.cs), or counts it.
 public static class MpCheck {
  public const int Part=64,Few=20,Nothing=0xFFFF; // a part: this many places in the game's list
  public static byte[] Write(MpKind k,int first,int[] what){MpOut o=new MpOut(k);o.Int((uint)first).Byte(what.Length);bool any=false;foreach(int w in what)any|=w!=Nothing;o.Byte(any?1:0);if(any)foreach(int w in what)o.Short(w);return o.All;}
  public static int[] Read(MpIn i,out int first){first=(int)Math.Min(i.Int(),1u<<20);int n=i.Byte();bool any=i.Byte()!=0;if(n>Part)return null;int[] w=new int[n];for(int k=0;k<n;k++)w[k]=any?i.UShort():Nothing;return i.Bad?null:w;}
  // A street: its kind and both its ends, in 16 bits.
  public static int Road(int info,int a,int b){uint h=2166136261;foreach(int v in new[]{info,Math.Min(a,b),Math.Max(a,b)}){h=(h^(uint)(v&255))*16777619;h=(h^(uint)(v>>8&255))*16777619;}int r=(int)((h>>16^h)&0xFFFF);return r==Nothing?1:r;}
 }

 // May they come in? A city from RaceLab has buildings of its own in the game's list, and CSM names buildings by their number there: with
 // another RaceLab, or none, a school here would be a shop there. The number of the release travels in a field CSM only counts with.
 public static class MpDoor {
  public const int Mark=0x8000;
  public static int Number(string release){int n=0;foreach(char c in release??"")if(c>='0'&&c<='9')n=n*10+(c-'0');else if(n>0)break;return Mathf.Clamp(n,0,0x7FFF);}
  public static int Code(string release){return Mark|Number(release);}
  // null: welcome. (CSM opens windows of its own for the words "Mods" and "DLC": they are not in here)
  public static string Refuse(int said,string mine){int v=JoinList.Asked(said)&&(said&Mark)!=0?said&0x7FFF:JoinList.Asked(said)?-1:0,own=Number(mine);if(v==own)return null;
   if(v==0)return "This is a RaceLab racing server: get RaceLab "+mine+" from the Steam Workshop, switch it on and join again.";
   return "This server runs RaceLab "+mine+" and yours is "+(v<0?"older":"v"+v)+". "+(v<own?"Update yours (restart Steam to fetch it) and join again.":"The host has to update theirs first.");}
 }

 // The world's clock on a racing server: it always runs, at normal speed. This says what the host has to do about it.
 public sealed class MpClock {
  public enum Do {Nothing,Play,Free}
  float bad,wrong,rest;public const float Stuck=20f;
  // joining: somebody is loading the city (CSM keeps it still for them); stable: CSM isn't in the middle of agreeing on something
  public Do Step(bool joining,bool stable,bool paused,int speed,float dt){rest-=dt;bad=stable?0f:bad+dt;if(bad>Stuck){bad=0f;rest=3f;wrong=0f;return Do.Free;} /* (CSM waits for an answer from somebody who has left: v2612 never stops waiting) */
   if(joining||!stable){wrong=0f;return Do.Nothing;}wrong=paused||speed!=1?wrong+dt:0f;if(wrong>.4f&&rest<=0f){rest=1.5f;wrong=0f;return Do.Play;}return Do.Nothing;}
 }

 public static class MpWords {
  static readonly string[] does={"Driving","In a race","Chased by the police","In the garage","In the menu","Looking at the city","Away"};
  public static string Does(MpDoing d){return does[Mathf.Clamp((int)d,0,does.Length-1)];}
  public static string Ping(int ms){return ms<0?"":ms+" ms";}
  public static readonly Color[] Tones={new Color(1f,.45f,.2f),new Color(.3f,.75f,1f),new Color(.45f,1f,.45f),new Color(1f,.4f,.75f),new Color(1f,.85f,.25f),new Color(.7f,.5f,1f),new Color(.3f,1f,.85f),new Color(1f,.6f,.6f)};
  public static Color Tone(int id){return Tones[((id%Tones.Length)+Tones.Length)%Tones.Length];} // each player's own, the same on every screen
 }
}
