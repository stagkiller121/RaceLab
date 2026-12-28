using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v28 (user: "improve the dirty and Rallycross races and give them the same mechanics and physics too. Also add random races for those"):
 // dirt tracks and rallycross, the plain maths of it - no engine calls, both the city's races (TrackDays.cs) and racer mode
 // (RacerModeDirt.cs) use it. A track is a loop of points about four metres apart, with earth jumps on its straights.
 public sealed class DirtLoop {
  public Vector3[] P=new Vector3[0];public readonly List<int> Jumps=new List<int>();public float Length;public float Half=5f; // P: from the start line on, closed; Jumps: at which points
  public int N{get{return P.Length;}}
  public Vector3 Dir(int i){int n=P.Length;Vector3 d=P[(i+1)%n]-P[(i+n-1)%n];d.y=0f;float m=d.magnitude;return m<.01f?Vector3.forward:d/m;}
  // How sharply it turns there (1/m), over sixteen metres.
  public float Bend(int i){int n=P.Length;return Math.Abs(EngineRules.Curvature(P[(i+n-2)%n],P[i%n],P[(i+2)%n]));}
  void Measure(){Length=0f;for(int i=0;i<P.Length;i++)Length+=(P[(i+1)%P.Length]-P[i]).magnitude;}

  // Points somebody clicked: a smooth curve through all of them, evenly spaced.
  public static DirtLoop Through(IList<Vector3> k,Func<float,float,float> ground){int n=k.Count;if(n<3)return null;List<Vector3> p=new List<Vector3>();
   for(int i=0;i<n;i++){Vector3 a=k[(i-1+n)%n],b=k[i],c=k[(i+1)%n],d=k[(i+2)%n];for(int q=0;q<12;q++){float t=q/12f,t2=t*t,t3=t2*t;p.Add(.5f*(2f*b+(c-a)*t+(2f*a-5f*b+4f*c-d)*t2+(3f*b-a-3f*c+d)*t3));}}return Even(p,ground);}
  // Corners joined by straights, each rounded off.
  public static DirtLoop Round(IList<Vector3> k,float leg,Func<float,float,float> ground){int n=k.Count;if(n<3)return null;List<Vector3> p=new List<Vector3>();
   for(int i=0;i<n;i++){Vector3 a=k[(i-1+n)%n],b=k[i],c=k[(i+1)%n];float la=Math.Min(leg,(a-b).magnitude*.46f),lc=Math.Min(leg,(c-b).magnitude*.46f);Vector3 s=b+(a-b).normalized*la,e=b+(c-b).normalized*lc;for(int q=0;q<=10;q++){float t=q/10f,u=1f-t;p.Add(s*(u*u)+b*(2f*u*t)+e*(t*t));}}return Even(p,ground);}
  static DirtLoop Even(List<Vector3> p,Func<float,float,float> ground){float all=0f;int n=p.Count;for(int i=0;i<n;i++)all+=Flat(p[(i+1)%n]-p[i]);if(!(all>60f&&all<6000f))return null;int m=Mathf.RoundToInt(all/RaceCourse.Spacing);float step=all/m,left=0f;List<Vector3> o=new List<Vector3>();
   for(int i=0;i<n&&o.Count<m;i++){Vector3 a=p[i],b=p[(i+1)%n];float l=Flat(b-a),at=left;while(at<l&&o.Count<m){o.Add(Vector3.Lerp(a,b,at/Math.Max(.001f,l)));at+=step;}left=at-l;}
   DirtLoop d=new DirtLoop{P=o.ToArray()};if(ground!=null)for(int i=0;i<d.P.Length;i++)d.P[i].y=ground(d.P[i].x,d.P[i].z);d.Ease();d.Measure();return d;}
  // (the ground's own bumps, smoothed: a track is graded)
  void Ease(){int n=P.Length;float[] y=new float[n];for(int pass=0;pass<4;pass++){for(int i=0;i<n;i++)y[i]=.25f*P[(i+n-1)%n].y+.5f*P[i].y+.25f*P[(i+1)%n].y;for(int i=0;i<n;i++)P[i].y=y[i];}}
  static float Flat(Vector3 v){return Mathf.Sqrt(v.x*v.x+v.z*v.z);}

  // The start goes to the middle of its longest straight, a little before it.
  public void StartOnStraight(){int n=P.Length,best=0,most=-1;for(int i=0;i<n;i++){int k=0;while(k<n&&Bend(i+k)<.008f)k++;if(k>most){most=k;best=i;}}int from=(best+Math.Max(0,most/2-3))%n;Vector3[] q=new Vector3[n];for(int i=0;i<n;i++)q[i]=P[(from+i)%n];for(int i=0;i<Jumps.Count;i++)Jumps[i]=(Jumps[i]-from+n)%n;P=q;}
  // Is there room for a jump at i: straight from three points before it to six after (they land straight), and not on the grid or right after the start.
  public bool JumpFits(int i){int n=P.Length;if(i<16||i>n-9)return false;for(int k=-3;k<=6;k++)if(Bend((i+k+n)%n)>.02f)return false;foreach(int j in Jumps)if(Math.Abs(j-i)<13)return false;return true;}
  // Up to `want` jumps, where the straights are longest.
  public void AddJumps(int want,System.Random r){for(int k=0;k<want;k++){int best=-1;float bs=-1f;for(int i=0;i<P.Length;i++){if(!JumpFits(i))continue;int a=0;while(a<20&&Bend((i+a)%P.Length)<.02f)a++;float s=a+(float)r.NextDouble()*6f;if(s>bs){bs=s;best=i;}}if(best<0)return;Jumps.Add(best);}}
  // A jump somebody clicked `along` metres round: the nearest place it fits (-1: none within thirty metres).
  public int Nearest(float along){int n=P.Length;if(n==0||Length<1f)return -1;int at=Mathf.RoundToInt(Mathf.Repeat(along,Length)/Length*n)%n;for(int d=0;d<8;d++)for(int s=-1;s<=1;s+=2){int i=at+d*s;if(i>=0&&i<n&&JumpFits(i))return i;}return -1;}

  // The course of it for the racing engine. surface: 1 dirt all round, 2 rallycross - every other stretch of about sixty metres is tarmac.
  public RaceCourse Course(string name,int surface,int laps,Func<float,float,float> ground){RaceCourse k=new RaceCourse{Name=name,Venue=true,NoMemory=true};for(int i=0;i<P.Length;i++)k.Add(P[i],P[i],Half,Half+3f,false,false,false,0,false,Loose(i,surface));if(Jumps.Count>0){k.Mounds=new List<Vector3>();foreach(int j in Jumps)k.Mounds.Add(P[j]);}k.Terrain=ground;k.Finish(true,Math.Max(1,laps));return k.Ready?k:null;}
  public static bool Loose(int i,int surface){return surface==1||surface==2&&(i/15&1)==1;}

  // Where `slot` (0 the front) of n cars stands: two and two behind each other, the first row behind the line.
  public const float Row=7.5f;public static float GridAt(int slot,int n){return 5f+((n-1)/2-slot/2)*Row;}public static float GridSide(int slot){return slot%2==0?-2.1f:2.1f;}
 }

 // A loop laid out by chance on open ground. free(x,z): nothing stands within a car and a half of there, and it is dry land.
 public static class DirtPlan {
  public const float Climb=.13f;
  public static DirtLoop Lay(Vector3 near,Func<float,float,float> ground,Func<float,float,bool> free,System.Random r){
   float size=64f+46f*(float)r.NextDouble();int n=5+r.Next(3);double a0=r.NextDouble()*Math.PI*2.0;int dent=r.Next(n);List<Vector3> k=new List<Vector3>();float wide=.72f+.28f*(float)r.NextDouble(),turn=(float)(r.NextDouble()*Math.PI);
   for(int i=0;i<n;i++){double a=a0+(i+(r.NextDouble()-.5)*.35)*Math.PI*2.0/n;float d=size*(i==dent&&n>5?.5f:.8f+.35f*(float)r.NextDouble()),x=(float)Math.Sin(a)*d,z=(float)Math.Cos(a)*d*wide;float c=Mathf.Cos(turn),s=Mathf.Sin(turn);k.Add(near+new Vector3(x*c+z*s,0f,z*c-x*s));}
   if(r.Next(2)==0)k.Reverse();DirtLoop l=DirtLoop.Round(k,26f,null);if(l==null||!Fits(l,ground,free))return null;l=DirtLoop.Round(k,26f,ground);if(l==null)return null;l.StartOnStraight();l.AddJumps(1+r.Next(3),r);return l.Jumps.Count>0?l:null;}
  // Drivable: no bend tighter than ten metres, nothing in the way, no steep climb along or across, no two stretches running into each other.
  public static bool Fits(DirtLoop l,Func<float,float,float> ground,Func<float,float,bool> free){int n=l.N;if(n<45)return false;for(int i=0;i<n;i++)if(l.Bend(i)>.1f)return false;
   for(int i=0;i<n;i++)for(int j=i+7;j<n;j++){if(n-(j-i)<7)continue;Vector3 d=l.P[i]-l.P[j];if(d.x*d.x+d.z*d.z<15f*15f)return false;}
   float lo=float.MaxValue,hi=float.MinValue;for(int i=0;i<n;i+=2){Vector3 p=l.P[i],s=l.Dir(i);float y=ground(p.x,p.z),a=ground(p.x+s.z*6f,p.z-s.x*6f),b=ground(p.x-s.z*6f,p.z+s.x*6f),q=ground(l.P[(i+2)%n].x,l.P[(i+2)%n].z);if(Math.Abs(a-b)>12f*Climb||Math.Abs(y-(a+b)*.5f)>.7f||Math.Abs(q-y)>8f*Climb)return false;lo=Math.Min(lo,y);hi=Math.Max(hi,y);if(!free(p.x,p.z)||!free(p.x+s.z*5f,p.z-s.x*5f)||!free(p.x-s.z*5f,p.z+s.x*5f))return false;}
   return hi-lo<14f;}
  // Which of these points (a stadium's track, about four metres apart) are far enough from a bend for a jump: at most `most`, spread out.
  public static List<Vector3> JumpsOn(IList<Vector3> p,bool closed,int most){List<Vector3> o=new List<Vector3>();int n=p.Count;if(n<60)return o;List<int> ok=new List<int>();for(int i=25;i<n-12;i++){bool fits=true;for(int k=-6;k<=8&&fits;k++){int q=i+k;Vector3 a=p[Mathf.Clamp(q-2,0,n-1)],b=p[Mathf.Clamp(q,0,n-1)],c=p[Mathf.Clamp(q+2,0,n-1)];if(Math.Abs(EngineRules.Curvature(a,b,c))>.008f||Math.Abs(c.y-a.y)>.9f)fits=false;}if(fits)ok.Add(i);}
   int last=-999;float every=ok.Count/(float)Math.Max(1,most);for(int k=0;k<most&&ok.Count>0;k++){int i=ok[Mathf.Min(ok.Count-1,(int)((k+.5f)*every))];if(i-last<30)continue;o.Add(p[i]);last=i;}return o;}
 }
}
