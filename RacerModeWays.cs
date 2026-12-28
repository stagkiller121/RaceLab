using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v29: other streets to the same checkpoint. At every place where the race could go by another street as well, a driver chooses anew,
 // with odds: so the pack splits up and comes together again (user: "copying the entire way the race behavior is"). A way round is a line
 // of its own, like a shortcut's (RacerModeCuts.cs), from the junction where it leaves the race's streets to the one where it is back.
 public static class RmStreets {
  public sealed class Way {public List<RmGraph.Edge> Streets;public int Out,Back;public int First,Last;public float Length,Main;} // Out, Back: the race's streets (their numbers) after which it leaves and before which it is back; First, Last: its own streets among Streets
  public const float Before=140f,After=250f,Shortest=110f,Longest=1100f;
  // way: the race's streets; legs: how many of them lie before each checkpoint. At most `most`, spread over the race.
  public static List<Way> Find(RmGraph g,List<RmGraph.Edge> way,IList<int> legs,int most,System.Random r){List<Way> all=new List<Way>();if(g==null||way==null||way.Count<4||legs==null)return all;int from=0;float sum=0f;foreach(RmGraph.Edge e in way)sum+=e.Len;int tries=0;
   for(int k=0;k<legs.Count&&all.Count<most*3;k++){int to=legs[k];int a=Math.Max(from,0),b=to-1;from=to;while(b-a>=2&&tries++<60){
      // a stretch of it no longer than a detour may be
      int e=a+1;float l=way[e].Len;while(e<b-1&&l+way[e+1].Len<Longest){e++;l+=way[e].Len;}if(l>=Shortest){Way w=One(g,way,a,e+1);if(w==null&&e-a>4){int m=(a+e)/2;w=One(g,way,a,m)??One(g,way,m-1,e+1);}if(w!=null)all.Add(w);}a=e;}}
   while(all.Count>most)all.RemoveAt(r.Next(all.Count));return all;}
  // From the end of street a to the start of street b by other streets.
  static Way One(RmGraph g,List<RmGraph.Edge> way,int a,int b){if(b<=a+1||b>=way.Count)return null;int s=way[a].To,t=way[b-1].To;if(s==t)return null;HashSet<ushort> dear=new HashSet<ushort>();float main=0f;for(int i=a+1;i<b;i++){dear.Add(way[i].Seg);main+=way[i].Len;}if(main<Shortest)return null;
   List<RmGraph.Edge> p=new List<RmGraph.Edge>();g.Dear=dear;try{g.SpreadOn(s,main*1.6f+400f,way[a],t);if(!(g.Dist(t)<float.MaxValue)||!g.Last(s,t,p))return null;}finally{g.Dear=null;}
   // what it has in common with the race's own streets is left off at both ends; of the rest the first stretch
   int x=0;while(x<p.Count&&a+1+x<b&&p[x].Seg==way[a+1+x].Seg)x++;if(x>=p.Count)return null;int y=x;while(y<p.Count&&!dear.Contains(p[y].Seg))y++;int join=p[y-1].To,back=-1;for(int i=a+x;i<b;i++)if(way[i].To==join){back=i+1;break;}if(back<0||back<=a+x+1)return null;int leave=a+x;
   Way w=new Way{Out=leave,Back=back};for(int i=x;i<y;i++)w.Length+=p[i].Len;for(int i=leave+1;i<back;i++)w.Main+=way[i].Len;if(w.Main<Shortest||w.Length>w.Main*1.35f+90f||w.Length<40f)return null;
   if(Turned(g,way[leave],p[x])||back<way.Count&&Turned(g,p[y-1],way[back]))return null;
   List<RmGraph.Edge> z=new List<RmGraph.Edge>();float pre=0f;for(int i=leave;i>=0&&pre<Before;i--){z.Insert(0,way[i]);pre+=way[i].Len;}w.First=z.Count;for(int i=x;i<y;i++)z.Add(p[i]);w.Last=z.Count-1;float post=0f;for(int i=back;i<way.Count&&post<After;i++){z.Add(way[i]);post+=way[i].Len;}w.Streets=z;return pre<30f||post<30f?null:w;}
  static Vector3 Run(RmGraph g,RmGraph.Edge e,int at){Vector3 d=Vector3.zero;foreach(RmGraph.Edge o in g.Out[e.To])if(o.Seg==e.Seg&&o.Back!=e.Back)d=g.P[e.To]-g.P[o.To];d.y=0f;return d.normalized;}
  static bool Turned(RmGraph g,RmGraph.Edge a,RmGraph.Edge b){return a.Seg==b.Seg||Vector3.Dot(Run(g,a,0),Run(g,b,0))<-.6f;}
  // Its line, cut into the race's line k (null: they don't meet as they should). It still has to be worked out (RmLine.Work).
  public static RmLine Line(RmLine k,Way w,Func<ushort,RmRoad> road,float side,Func<ushort,RmBed> bed){RmLine l=RmLine.Start(w.Streets,road,side,null,null,bed);if(l==null||l.Nth==null||k.Nth==null)return null;
   int o0=-1,o1=-1,m0=-1,m1=-1;for(int i=0;i<l.N;i++){if(l.Nth[i]<w.First)o0=i;if(o1<0&&l.Nth[i]>w.Last)o1=i;}for(int i=0;i<k.N;i++){if(k.Nth[i]<=w.Out)m0=i;if(m1<0&&k.Nth[i]>=w.Back)m1=i;}if(o0<8||o1<0||o1>l.N-10||m0<8||m1<0||m1>k.N-10||m1<=m0)return null;
   o0=Math.Max(4,o0-6);o1=Math.Min(l.N-5,o1+6);m0=Same(k,l.C[o0],m0);m1=Same(k,l.C[o1],m1);if(m0<0||m1<0||m1<m0+6)return null;
   l.CutFrom=k;l.CutIn=l.S[o0];l.CutOut=l.S[o1];float in_=k.S[m0],out_=k.S[m1];l.KnotS=new[]{0f,l.CutIn,l.CutOut,l.Length};l.KnotMain=new[]{in_-l.CutIn,in_,out_,out_+l.Length-l.CutOut};if(l.KnotMain[0]<0f){l.KnotMain[0]=0f;l.KnotS[0]=Math.Max(0f,l.CutIn-in_);}
   if(k.Gate!=null){for(int q=0;q<k.Gate.Length;q++)if(k.Gate[q]>in_-2f&&k.Gate[q]<out_+2f)return null;l.Gate=new float[k.Gate.Length];for(int q=0;q<l.Gate.Length;q++)l.Gate[q]=CutLine.Map(l.KnotMain,l.KnotS,k.Gate[q]);}return l;}
  static int Same(RmLine k,Vector3 p,int at){int i=-1;float bd=36f;for(int q=Math.Max(2,at-24);q<Math.Min(k.N-2,at+24);q++){float x=k.C[q].x-p.x,z=k.C[q].z-p.z,d=x*x+z*z;if(d<bd){bd=d;i=q;}}return i;}
  // Seconds from point a to point b of a line for this car, coming in and going out at these speeds.
  public static float Time(RmLine l,int a,int b,CutCar c,float into,float out_){int n=b-a+1;if(n<3)return 0f;float[] v=new float[n];for(int q=0;q<n;q++)v[q]=Math.Min(c.Top,Math.Min(l.Crest[a+q],(float)Math.Sqrt(c.Lat*(l.G!=null?l.G[a+q]:1f)/Math.Max(1e-4f,Math.Abs(l.K[a+q])))));v[n-1]=Math.Min(v[n-1],out_);for(int q=n-2;q>=0;q--)v[q]=Math.Min(v[q],(float)Math.Sqrt(v[q+1]*v[q+1]+2f*c.Brk*(l.S[a+q+1]-l.S[a+q])));v[0]=Math.Min(v[0],into);
   float t=0f;for(int q=1;q<n;q++){float d=l.S[a+q]-l.S[a+q-1];v[q]=Math.Min(v[q],(float)Math.Sqrt(v[q-1]*v[q-1]+2f*c.Acc*d));t+=d*2f/Math.Max(1f,v[q]+v[q-1]);}return t;}
  // How likely somebody goes this way: about one in four when neither is quicker, more when it is.
  public static float Odds(float saves){return Mathf.Clamp(.3f+.07f*saves,.06f,.65f);}
  // How much of the road standing cars and wrecks take between these places (1: no way through).
  public static float Jam(RmLine l,float from,float to,List<RmDriver.Block> about){int a=l.Piece(Math.Max(0f,from)),b=Math.Min(l.N-1,l.Piece(Math.Min(l.Length,to))+1);if(b-a<2)return 0f;float worst=0f;Array.Clear(fill,0,fill.Length);
   for(int k=0;k<about.Count;k++){RmDriver.Block o=about[k];if(o.Racer||o.V.x*o.V.x+o.V.z*o.V.z>9f)continue;int i=-1;float bd=15f*15f;for(int q=a;q<=b;q+=2){float x=l.C[q].x-o.P.x,z=l.C[q].z-o.P.z,d=x*x+z*z;if(d<bd){bd=d;i=q;}}if(i<0||Math.Abs(l.C[i].y-o.P.y)>4f)continue;float lat=(o.P.x-l.C[i].x)*l.R[i].x+(o.P.z-l.C[i].z)*l.R[i].z;if(lat>l.Hi[i]+1f||lat<l.Lo[i]-1f)continue;
    float across=Math.Abs(o.F.x*l.R[i].x+o.F.z*l.R[i].z),wide=2f*(o.Half*(1f-across)+o.Long*across)+.9f,road=Math.Max(3f,l.Hi[i]-l.Lo[i]+2.7f);int s=((i-a)/3)&127;fill[s]+=wide/road;worst=Math.Max(worst,fill[s]+(s>0?fill[s-1]:0f));}return worst;}
  static readonly float[] fill=new float[128];
 }

 // What is known about the ways off the race's streets while it is run: how long each took, for the ones who went by it and the ones who did not.
 public sealed class RmProof {
  readonly float[] took=new float[32],stayed=new float[32];readonly int[] nt=new int[32],ns=new int[32];readonly float[,] into=new float[16,32];readonly bool[,] by=new bool[16,32];public readonly float[] Last=new float[32]; // Last: when somebody was seen to go there
  public RmProof(){for(int i=0;i<16;i++)for(int k=0;k<32;k++)into[i,k]=-1f;for(int k=0;k<32;k++)Last[k]=-99f;}
  // Driver `who` is at `s` on the race's line; the way with this number leaves it at a and is back at b.
  public void At(int who,int id,float s,float a,float b,bool on,float now){if(into[who,id]<0f){if(s>=a&&s<a+60f){into[who,id]=now;by[who,id]=on;}return;}if(on)by[who,id]=true;if(s<a-40f){into[who,id]=-1f;return;}if(s<b)return;float t=now-into[who,id];into[who,id]=-1f;if(s>b+80f||t<=0f)return;if(by[who,id]){took[id]+=t;nt[id]++;}else{stayed[id]+=t;ns[id]++;}}
  // Seconds it has turned out to save (0: nobody knows yet).
  public float Gain(int id){return nt[id]==0||ns[id]==0?0f:stayed[id]/ns[id]-took[id]/nt[id];}
 }

 // The ways the player was seen to take that were quicker than the road: theirs from then on, in every race that comes by there (kept with the career, for each city its own).
 public static class RmKnown {
  public const int Most=16,Points=40;
  public static string Write(List<Vector3[]> l){System.Text.StringBuilder b=new System.Text.StringBuilder();foreach(Vector3[] w in l){if(b.Length>0)b.Append('|');for(int i=0;i<w.Length;i++){if(i>0)b.Append(';');b.Append(w[i].x.ToString("0.#",CultureInfo.InvariantCulture)).Append(',').Append(w[i].z.ToString("0.#",CultureInfo.InvariantCulture));}}return b.ToString();}
  public static List<Vector3[]> Read(string s){List<Vector3[]> l=new List<Vector3[]>();if(string.IsNullOrEmpty(s))return l;foreach(string w in s.Split('|')){List<Vector3> p=new List<Vector3>();foreach(string q in w.Split(';')){string[] x=q.Split(',');float a,b;if(x.Length==2&&float.TryParse(x[0],NumberStyles.Float,CultureInfo.InvariantCulture,out a)&&float.TryParse(x[1],NumberStyles.Float,CultureInfo.InvariantCulture,out b)&&Math.Abs(a)<9000f&&Math.Abs(b)<9000f)p.Add(new Vector3(a,0f,b));}if(p.Count>=3&&l.Count<Most)l.Add(p.ToArray());}return l;}
  // A trail with a point every few metres, no more than Points of them.
  public static Vector3[] Thin(List<Vector3> t){int n=Math.Min(Points,t.Count);Vector3[] o=new Vector3[n];for(int i=0;i<n;i++)o[i]=t[n<2?0:i*(t.Count-1)/(n-1)];return o;}
  public static bool Has(List<Vector3[]> l,Vector3[] w){foreach(Vector3[] o in l)if(Flat(o[0]-w[0])<400f&&Flat(o[o.Length-1]-w[w.Length-1])<400f&&Flat(o[o.Length/2]-w[w.Length/2])<900f)return true;return false;}
  static float Flat(Vector3 d){return d.x*d.x+d.z*d.z;}
 }
}
