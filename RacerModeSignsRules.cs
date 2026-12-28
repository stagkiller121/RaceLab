using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v27 (user: "hidden collectibles: small signs on rooftops, in alleys and at the end of big jumps. Finding them unlocks special parts and cars").
 // The rules and the sums, no engine calls (VerifyV27Signs.cs). Where they stand in a city, and what is seen: RacerModeSigns.cs.
 public enum RmSignKind {Alley,Jump,Roof}
 public sealed class RmSign {public Vector3 P;public RmSignKind Kind;public bool Got,Shut,Seen;public float Yaw,High;public Vector3 Foot;public bool Ramp{get{return Kind!=RmSignKind.Alley;}}} // P: where a car has to be; Foot, Yaw, High: of the ramp to it; Shut: something was built where that stood; Seen: looked at from close by
 // What can be asked about a city's ground (RmCity; in the tests a made-up one). Look first: false, its shapes aren't ready yet, ask again in a moment.
 public interface IRmLand {
  bool Look(Vector3 at);           // about this place, some 20 m around it
  float Top(Vector3 at);           // the highest surface there that is no higher than at (or half a meter more)
  bool Street(Vector3 at);         // on a street, a path or another ramp
  bool Clear(Vector3 c,float yaw,float halfW,float halfL,float y0,float y1); // nothing solid in this box
 }
 public static class RmSigns {
  public const int Many=30;public static readonly int[] Want={14,9,7};public static readonly string[] Where={"in an alley","past a jump","on a roof"};
  public const float Slope=3.7f,High=2.6f,Wide=2.7f; // a ramp: how long for each meter of height, how high it is on open ground, half its width
  public const float Reach=3.6f,Up=2.3f;public const int Asked=500;public const float Ring=130f;

  // ---- what they bring: by how many were found in all cities together ----
  public const int Cash=250,Rep=15;public static readonly int[] PartAt={3,6,9,12,16,20},CarAt={10,20,30};
  public static int Parts(int found){int n=0;foreach(int k in PartAt)if(found>=k)n++;return n;}
  // The car that is due when this one is found: how far up the price list it stands (0-1; -1: none). Every thirty after the first thirty bring another.
  public static float Car(int found){for(int i=0;i<CarAt.Length;i++)if(found==CarAt[i])return i==0?.5f:i==1?.75f:.96f;return found>30&&found%30==0?.96f:-1f;}
  public static int Next(int found){int n=int.MaxValue;foreach(int k in PartAt)if(k>found)n=Math.Min(n,k);foreach(int k in CarAt)if(k>found)n=Math.Min(n,k);return n==int.MaxValue?(found/30+1)*30:n;}
  // Of cars with these prices, the one that far up; one they have (true in taken) never. -1: none.
  public static int Pick(IList<int> prices,IList<bool> taken,float up){List<int> l=new List<int>();for(int i=0;i<prices.Count;i++)if(!taken[i]&&prices[i]>0)l.Add(i);if(l.Count==0)return -1;l.Sort((a,b)=>prices[a]!=prices[b]?prices[a].CompareTo(prices[b]):a.CompareTo(b));return l[Mathf.Clamp(Mathf.RoundToInt((l.Count-1)*up),0,l.Count-1)];}

  // ---- kept as one line for each city ----
  static string N(float v){return v.ToString("0.##",CultureInfo.InvariantCulture);}
  public static string Key(string city){return "signs."+city;}
  public static string Write(List<RmSign> l){StringBuilder b=new StringBuilder();foreach(RmSign s in l){if(b.Length>0)b.Append(';');b.Append((int)s.Kind).Append(',').Append(s.Got?'1':'0');foreach(float v in new[]{s.P.x,s.P.y,s.P.z})b.Append(',').Append(N(v));if(s.Ramp)foreach(float v in new[]{s.Foot.x,s.Foot.y,s.Foot.z,s.Yaw,s.High})b.Append(',').Append(N(v));}return b.ToString();}
  // Whatever is spoilt is left out; nothing throws.
  public static List<RmSign> Read(string t){List<RmSign> l=new List<RmSign>();if(string.IsNullOrEmpty(t))return l;foreach(string p in t.Split(';')){string[] w=p.Split(',');if(l.Count>=Many||w.Length<5)continue;float[] f=new float[w.Length];bool ok=true;for(int i=0;i<w.Length;i++)if(!float.TryParse(w[i],NumberStyles.Float,CultureInfo.InvariantCulture,out f[i])||!RmMath.Ok(f[i])||Math.Abs(f[i])>20000f)ok=false;int k=ok?(int)f[0]:-1;if(k<0||k>2||k>0&&(w.Length<10||f[9]<1f||f[9]>9f))continue;
    RmSign s=new RmSign{Kind=(RmSignKind)k,Got=f[1]>.5f,P=new Vector3(f[2],f[3],f[4])};if(k>0){s.Foot=new Vector3(f[5],f[6],f[7]);s.Yaw=f[8];s.High=f[9];}l.Add(s);}return l;}
  // Is a car at p there?
  public static bool There(RmSign s,Vector3 p){float x=p.x-s.P.x,z=p.z-s.P.z;return x*x+z*z<Reach*Reach&&Math.Abs(p.y-s.P.y)<Up;}
  // Between two moments: at 40 m/s a car is a good half meter on in every step, in the air too.
  public static bool Through(RmSign s,Vector3 was,Vector3 now){Vector3 d=now-was;if(d.sqrMagnitude>400f)return There(s,now);int n=Math.Max(1,Mathf.CeilToInt(d.magnitude/1.5f));for(int i=1;i<=n;i++)if(There(s,was+d*(i/(float)n)))return true;return false;}
  public static bool Free(List<RmSign> l,Vector3 p,float apart){foreach(RmSign s in l)if((s.P-p).sqrMagnitude<apart*apart)return false;return true;}
  public static int Count(List<RmSign> l,RmSignKind k){int n=0;foreach(RmSign s in l)if(s.Kind==k)n++;return n;}
  // The kind that is looked for next: whichever lacks most; when a kind finds no room in this city (tries used up), alleys take its place. -1: enough.
  public static int Seek(List<RmSign> l,int[] tries,int most){if(l.Count>=Many)return -1;int best=-1;float bs=0f;for(int k=0;k<3;k++){if(tries[k]>=most)continue;float lack=(Want[k]-Count(l,(RmSignKind)k))/(float)Want[k];if(lack>bs){bs=lack;best=k;}}return best>=0?best:tries[0]<most*2?0:-1;}

  // ---- a ramp, as the cars feel it: a short piece of road going up, and a low wall under its lip ----
  public static RmRoad[] Ramp(Vector3 foot,float yaw,float high){float Long=high*Slope,High=high;Vector3 d=new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw)),r=new Vector3(d.z,0f,-d.x);RmRoad a=new RmRoad{Half=Wide,Kerb=Wide,C=new[]{foot,foot+d*Long+Vector3.up*High}};a.Bound();
   RmRoad w=new RmRoad{Half=.08f,Kerb=.08f,WallTop=High*.62f,C=new[]{foot+d*(Long-.2f)-r*(Wide-.2f),foot+d*(Long-.2f)+r*(Wide-.2f)},RailL=new[]{true,true},RailR=new[]{true,true}};w.Bound();return new[]{a,w};}
  sealed class Air:IRmWorld {public readonly List<RmRoad> L=new List<RmRoad>();
   public bool Ground(RmCar car,Vector3 at,float reach,out float y,out float grip){bool t;grip=1f;if(!RmRoad.Under(L,at,at.y+reach,out y,out t)||y<0f)y=0f;car.Bends|=RmRoad.Bent;return true;}
   public void Touch(RmCar car,RmBox box,float y0,float y1,List<RmContact> hits){foreach(RmRoad r in L)r.Touch(box,y0,y1,hits,null);}public void Struck(RmCar car,RmContact c,float closing,Vector2 push){}}
  // How a car flies off it at v: for each step x (from the foot, along) and y (above the foot) until it is down again. The mod's own physics.
  public static Vector2[] Fly(RmSpec s,float v){const float Long=High*Slope;Air w=new Air();w.L.AddRange(Ramp(Vector3.zero,0f,High));RmCar c=new RmCar(s,new Vector3(0f,0f,-6f),0f);c.V=new Vector3(0f,0f,v);List<Vector2> p=new List<Vector2>();RmInput go=new RmInput{Throttle=.6f};bool up=false;for(int i=0;i<720;i++){c.Step(go,w,1f/120f);c.Hits.Clear();p.Add(new Vector2(c.P.z,c.P.y));if(!c.Grounded&&c.P.z>Long)up=true;else if(up&&c.Grounded)break;}return p.ToArray();}
  public const float Usual=30f; // m/s: what the signs in the air are hung for (108 km/h)
  static Vector2[] usual;public static Vector2[] Arc{get{return usual??(usual=Fly(RmSpec.For(CarType.Street,new Vector3(1.9f,1.35f,4.5f)),Usual));}}
  // Its height x beyond the foot (NaN: it is down by then).
  public static float At(Vector2[] arc,float x){for(int i=1;i<arc.Length;i++)if(arc[i].x>=x){float t=Mathf.Clamp01((x-arc[i-1].x)/Math.Max(1e-4f,arc[i].x-arc[i-1].x));return Mathf.Lerp(arc[i-1].y,arc[i].y,t);}return float.NaN;}
  public static float Lands(Vector2[] arc){return arc.Length==0?0f:arc[arc.Length-1].x;}
  // The place in the air the sign hangs at: a little past the highest point.
  public static Vector2 Hang(Vector2[] arc){int b=0;for(int i=1;i<arc.Length;i++)if(arc[i].y>arc[b].y)b=i;float x=arc[b].x+2f;float y=At(arc,x);return new Vector2(x,float.IsNaN(y)?arc[b].y:y);}

  // ================================================================== places for them. 1: found; 0: not here; -1: ask again (a shape isn't ready)
  static Vector3 Dir(float yaw){return new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw));}
  static float Top(IRmLand g,Vector3 p,float y){p.y=y;return g.Top(p);}
  // Nothing over it: no roof, no bridge (inside a big house a car would touch no wall).
  static bool Sky(IRmLand g,Vector3 p,float y){return Top(g,p,y+400f)<y+1.4f;}
  // From the street at m, off to the side s: as far in as a car gets, and houses round it.
  public static int Alley(IRmLand g,Vector3 m,Vector3 s,float half,bool strict,out RmSign o){o=null;if(!g.Look(m+s*(half+10f)))return -1;float yaw=Mathf.Atan2(s.x,s.z),y=m.y,last=0f;Vector3 r=new Vector3(s.z,0f,-s.x);
   for(float x=half+.5f;x<=half+32f;x+=1.5f){Vector3 p=m+s*x;float t=Top(g,p,y+.9f);if(!(Math.Abs(t-y)<.55f)||!g.Clear(p,yaw,1.35f,1.1f,t+.45f,t+1.7f))break;y=t;last=x;}
   // The deepest place with walls about it (a passage open at its far end: somewhere between the houses).
   for(last-=1.2f;last>=half+7.8f;last-=1.5f){Vector3 at=m+s*last;float h=Top(g,at,y+.9f);if(!(Math.Abs(h-y)<.9f))continue;at.y=y=h;if(!Sky(g,at,y)||g.Street(at))continue;int shut=0;for(int k=-1;k<=1;k+=2)if(!g.Clear(at+r*(k*5f),yaw,3.4f,1.5f,y+.6f,y+2.2f))shut++;if(!g.Clear(at+s*4.5f,yaw,1.3f,3f,y+.6f,y+2.2f))shut++;if(shut<(strict?2:1))continue;
    o=new RmSign{Kind=RmSignKind.Alley,P=at,Yaw=yaw};return 1;}return 0;}
  // The ground under a ramp and before it: even, dry of anything solid. y: how high its foot stands.
  static bool Bed(IRmLand g,Vector3 foot,float yaw,float len,float before,ref float y){Vector3 d=Dir(yaw),r=new Vector3(d.z,0f,-d.x);float at=y;for(float x=-before;x<=len+.1f;x+=3f){float t=Top(g,foot+d*x,at+.9f);if(!(Math.Abs(t-at)<(x>0f?.45f:.7f)))return false;at=t;if(x>=0f&&x<3f)y=t;if(x>=0f)for(int k=-1;k<=1;k++)if(g.Street(foot+d*x+r*(k*(Wide+.4f))))return false;}
   for(int k=-1;k<=1;k+=2)for(float x=0f;x<=len;x+=len*.5f){float t=Top(g,foot+d*x+r*(k*Wide),y+1.4f);if(!(Math.Abs(t-y)<1f))return false;}
   return Sky(g,foot,y)&&Sky(g,foot+d*(len*.6f),y)&&g.Clear(foot+d*(len*.5f),yaw,Wide+.3f,len*.5f+.5f,y+.5f,y+4f)&&(before<=0f||g.Clear(foot-d*(before*.5f),yaw,1.6f,before*.5f,y+.6f,y+1.8f));}
  // Where a street ends at p (it comes along d, and none goes on): a ramp behind, on open ground, and the sign in the air.
  public static int Jump(IRmLand g,Vector3 p,Vector3 d,float half,out RmSign o){o=null;float yaw=Mathf.Atan2(d.x,d.z),Long=High*Slope;if(!g.Look(p+d*(half+8f)))return -1;Vector2[] arc=Arc;
   for(float more=2.5f;more<13f;more+=5f){Vector3 foot=p+d*(half+more);float y=Top(g,foot,p.y+.9f);if(!(Math.Abs(y-p.y)<.9f)||!Bed(g,foot,yaw,Long,more+half*.5f,ref y))continue;if(!Way(g,foot,d,yaw,y,Long,18f,arc))continue;if(!g.Look(foot+d*32f))return -1;if(!Way(g,foot,d,yaw,y,18f,Lands(arc)+14f,arc))return 0;
    foot.y=y;Vector2 h=Hang(arc);o=new RmSign{Kind=RmSignKind.Jump,Foot=foot,Yaw=yaw,High=High,P=foot+d*h.x+Vector3.up*h.y};return 1;}return 0;}
  // Nothing in the way of a car that flies from x to `to`, and somewhere to come down.
  static bool Way(IRmLand g,Vector3 foot,Vector3 d,float yaw,float y,float x,float to,Vector2[] arc){for(;x<=to;x+=3.5f){float h=At(arc,x);if(float.IsNaN(h))h=0f;Vector3 p=foot+d*x;float t=Top(g,p,y+h+.9f);if(!(t<y+h+.7f)||t<y-6f)return false;if(!g.Clear(p,yaw,1.7f,1.9f,Math.Max(t,y+h)+.6f,Math.Max(t,y+h)+1.9f))return false;}return true;}
  // A flat roof a storey or so high, the house's middle at c: a ramp of its height from the open ground on one side (turned by yaw), over a gap onto it.
  public const float Gap=3.5f,Low=2.7f,Tall=6.8f;
  public static int Roof(IRmLand g,Vector3 c,float yaw,out RmSign o){o=null;if(!g.Look(c))return -1;Vector3 d=Dir(yaw),r=new Vector3(d.z,0f,-d.x);float h=Top(g,c,c.y+Tall-.5f);if(!(h>c.y+Low&&h<c.y+Tall))return 0;float a=0f,b=0f;while(a<26f&&Flat(g,c-d*(a+1f),r,h))a+=1f;while(b<26f&&Flat(g,c+d*(b+1f),r,h))b+=1f;if(a+b<11f||a>25f)return 0;
   for(float x=-a+1f;x<Math.Min(b,-a+13f);x+=3f)if(!g.Clear(c+d*x,yaw,1.6f,1.6f,h+.5f,h+1.8f))return 0; /* (nothing on the roof where they come down) */
   Vector3 edge=c-d*a;float y=Top(g,edge-d*(Gap+8f),c.y+1.2f);if(float.IsNaN(y)||Math.Abs(y-c.y)>1.5f)return 0;float high=h-y+.45f,len=high*Slope;if(high<Low||high>Tall+1f)return 0;Vector3 foot=edge-d*(Gap+len);if(!g.Look(foot))return -1;float at=y;if(!Bed(g,foot,yaw,len,27f,ref at)||Math.Abs(at-y)>.4f)return 0;
   foot.y=at;o=new RmSign{Kind=RmSignKind.Roof,Foot=foot,Yaw=yaw,High=h-at+.45f,P=edge+d*Math.Min(7f,(a+b)*.55f)};o.P.y=h;return 1;}
  static bool Flat(IRmLand g,Vector3 p,Vector3 r,float h){for(int k=-1;k<=1;k++){float t=Top(g,p+r*(k*2.2f),h+1.2f);if(!(Math.Abs(t-h)<.35f))return false;}return true;}
  // Does it still stand free? (the city has been built on since)
  public static int Still(IRmLand g,RmSign s){if(!g.Look(s.Ramp?s.Foot:s.P))return -1;if(!s.Ramp){float t=Top(g,s.P,s.P.y+.9f);return Math.Abs(t-s.P.y)<1.2f&&Sky(g,s.P,t)&&!g.Street(s.P)&&g.Clear(s.P,s.Yaw,1.1f,1.1f,s.P.y+.6f,s.P.y+1.6f)?1:0;}
   float y=s.Foot.y;if(!Bed(g,s.Foot,s.Yaw,s.High*Slope,6f,ref y)||Math.Abs(y-s.Foot.y)>1f)return 0;if(s.Kind!=RmSignKind.Roof)return 1;if(!g.Look(s.P))return -1;return Math.Abs(Top(g,s.P,s.P.y+.9f)-s.P.y)<.5f?1:0;}
 }
}
