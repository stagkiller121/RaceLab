using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25, the rules (no Unity objects: VerifyV25Career.cs) of 41 races the player puts on, 42 cars forgotten in barns, 45 the driving school.

 // 41: a race of the player's own. The streets are the places they marked while driving; everybody who comes pays the fee, the player adds what they like, and the best share it.
 public sealed class RmOwnRace {
  public const int Most=8,Marks=12;public static readonly int[] Fees={0,100,250,500,1000,2500,5000,10000,25000};
  public static readonly string[] Splits={"Winner takes all","First three share","Half of them win something"};public static readonly RmKind[] Kinds={RmKind.Sprint,RmKind.Circuit,RmKind.Hunt,RmKind.Knock};
  public string Name="";public int Kind,Laps=2,Rivals=5,Fee=3,Extra,Split;public readonly List<Vector3> P=new List<Vector3>();
  // How much anybody would pay for a race of theirs: a name has to be made first. (the last of Fees they may ask)
  public static int MostFee(int rep){int k=0;for(int i=0;i<Fees.Length;i++)if(Fees[i]<=250+3L*Math.Max(0,rep))k=i;return k;}
  public int FeePaid{get{return Fees[Mathf.Clamp(Fee,0,Fees.Length-1)];}}
  public int Added{get{return Mathf.Clamp(Extra,0,40)*500;}}
  public bool Loop{get{RmKind k=Kinds[Mathf.Clamp(Kind,0,Kinds.Length-1)];return k==RmKind.Circuit||k==RmKind.Knock;}}
  // What it takes to be run: a start and somewhere to go. ("" : it can be)
  public string Lacks{get{return P.Count==0?"First mark where it starts":P.Count<(Loop?3:2)?Loop?"A circuit needs two more places to go through":"Mark at least one more place: the last one is the finish":"";}}
  public int Costs{get{return FeePaid+Added;}}
  // How many come: a race worth the fee draws them, a big name too. (never fewer than two; a knockout needs three)
  public static int Come(int want,int fee,int added,int rep){want=Mathf.Clamp(want,1,7);if(fee<=0)return want;float draw=.45f+.35f*Mathf.Clamp01(added/(fee*2f))+.3f*Mathf.Clamp01(rep/3000f)-.12f*Mathf.Clamp01((fee-1000)/20000f);return Mathf.Clamp(Mathf.RoundToInt(want*Mathf.Min(1f,draw)),Math.Min(2,want),want);}
  // The more there is to win, the better they are.
  public static float Skill(float usual,int pot){return Mathf.Clamp01(usual+.22f*Mathf.Clamp01(Mathf.Log10(1f+pot/1000f)/1.8f)-.04f);}
  public static int Pot(int fee,int added,int others){return (int)Math.Min(100000000L,(long)fee*(others+1)+added);}
  static readonly float[][] shares={new[]{1f},new[]{.6f,.27f,.13f},new[]{.45f,.25f,.17f,.13f}};
  public static int Paid(int pot,int split,int place,int runners){if(place<1||place>runners||pot<=0)return 0;float[] s=shares[Mathf.Clamp(split,0,2)];int n=Math.Min(s.Length,split==0?1:split==1?Math.Min(3,runners):Math.Max(1,(runners+1)/2));if(place>n)return 0;float all=0f;for(int i=0;i<n;i++)all+=s[i];return Mathf.RoundToInt(pot*(s[place-1]/all));}
  // ---- in the career's notes ----
  static string N(float v){return Mathf.RoundToInt(v*10f).ToString(CultureInfo.InvariantCulture);}
  public string Write(){StringBuilder b=new StringBuilder(RmGarage.Named(Name.Replace(';',' ')));foreach(int v in new[]{Kind,Laps,Rivals,Fee,Extra,Split})b.Append('|').Append(v.ToString(CultureInfo.InvariantCulture));b.Append('|');for(int i=0;i<P.Count;i++)b.Append(i>0?";":"").Append(N(P[i].x)).Append(',').Append(N(P[i].y)).Append(',').Append(N(P[i].z));return b.ToString();}
  static int I(string s,int lo,int hi){int n;return int.TryParse(s,NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?Mathf.Clamp(n,lo,hi):lo;}
  public static RmOwnRace Read(string s){string[] p=(s??"").Split('|');if(p.Length!=8)return null;RmOwnRace o=new RmOwnRace{Name=RmGarage.Named(p[0]),Kind=I(p[1],0,Kinds.Length-1),Laps=I(p[2],1,8),Rivals=I(p[3],1,7),Fee=I(p[4],0,Fees.Length-1),Extra=I(p[5],0,40),Split=I(p[6],0,2)};if(p[7].Length>0)foreach(string q in p[7].Split(';')){string[] c=q.Split(',');if(c.Length==3&&o.P.Count<Marks)o.P.Add(new Vector3(I(c[0],-90000,90000)*.1f,I(c[1],-20000,40000)*.1f,I(c[2],-90000,90000)*.1f));}return o;}
  public static string Key(string city,int i){return "own."+city+"."+i.ToString(CultureInfo.InvariantCulture);}
  // The race itself (null: it lacks something).
  public RmEvent Event(int i){if(Lacks.Length>0)return null;RmKind k=Kinds[Mathf.Clamp(Kind,0,Kinds.Length-1)];RmEvent e=new RmEvent{Name=Name.Length>0?Name:"Your own race",Kind=k,Start=P[0],Laps=Loop?Mathf.Clamp(Laps,1,8):1};List<Vector3> cp=new List<Vector3>();for(int n=1;n<P.Count;n++)cp.Add(P[n]);if(Loop)cp.Add(P[0]);e.Cp=cp.ToArray();Vector3 f=cp[0]-P[0];f.y=0f;e.Facing=f.sqrMagnitude>.01f?f.normalized:Vector3.forward;Vector3 last=P[0];foreach(Vector3 q in cp){e.Length+=(q-last).magnitude*1.2f;last=q;}e.Length*=e.Laps;e.R=new RmRules{Tag="own:"+i.ToString(CultureInfo.InvariantCulture),Pay=0f};return e;}
 }

 // 42: twelve cars stand forgotten in barns round the city. "barn.<city>.<n>" = "x,y,z,yaw|model|<step>": step -1 not found yet, 0-3 so much of it is done, 4 it drives.
 public sealed class RmBarn {
  public const int Many=12,Steps=4;public static readonly string[] Work={"Body and glass","Engine and gearbox","Seats and wiring","Paint"};static readonly float[] costs={.10f,.13f,.06f,.06f};
  public Vector3 At;public float Yaw;public string Model="";public int Step=-1;
  public bool Found{get{return Step>=0;}}public bool Done{get{return Step>=Steps;}}
  public static int Cost(int price,int step){return step<0||step>=Steps?0:Mathf.Max(200,Mathf.RoundToInt(Mathf.Max(4000,price)*costs[step]/50f)*50);}
  public static int Whole(int price){int n=0;for(int i=0;i<Steps;i++)n+=Cost(price,i);return n;}
  public static string Key(string city,int i){return "barn."+city+"."+i.ToString(CultureInfo.InvariantCulture);}
  static string N(float v){return v.ToString("0.0",CultureInfo.InvariantCulture);}
  public string Write(){return N(At.x)+","+N(At.y)+","+N(At.z)+","+Yaw.ToString("0.00",CultureInfo.InvariantCulture)+"|"+Model.Replace('|','/')+"|"+Step.ToString(CultureInfo.InvariantCulture);}
  public static RmBarn Read(string s){string[] p=(s??"").Split('|');if(p.Length!=3)return null;string[] a=p[0].Split(',');RmBarn b=new RmBarn();float[] f=new float[4];if(a.Length!=4)return null;for(int i=0;i<4;i++)if(!float.TryParse(a[i],NumberStyles.Float,CultureInfo.InvariantCulture,out f[i])||!RmMath.Ok(f[i]))return null;if(!int.TryParse(p[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out b.Step))return null;b.At=new Vector3(f[0],f[1],f[2]);b.Yaw=f[3];b.Model=p[1];b.Step=Mathf.Clamp(b.Step,-1,Steps);return b;}
  // The next car for one: by their prices, cheap ones more often; not one that is taken (true in `taken`). -1: there is none.
  public static int Pick(IList<int> prices,IList<bool> taken,double r){float all=0f;for(int i=0;i<prices.Count;i++)if(!taken[i])all+=W(prices[i]);if(all<=0f)return -1;float at=(float)r*all;int last=-1;for(int i=0;i<prices.Count;i++){if(taken[i])continue;last=i;if((at-=W(prices[i]))<=0f)return i;}return last;}
  static float W(int price){return price<=0?0f:1f/Mathf.Sqrt(Mathf.Clamp(price,5000,400000));}
  // Where a rumor points to: near it, never at it.
  public static Vector3 Rumor(Vector3 at,int seed){System.Random r=new System.Random(seed);double a=r.NextDouble()*Math.PI*2;float d=50f+100f*(float)r.NextDouble();return at+new Vector3((float)Math.Sin(a)*d,0f,(float)Math.Cos(a)*d);}
  public const float Ring=190f,Reach=11f;public const int Asked=750; // what somebody who has heard something wants for it
  // A coat of rust and dust, by how much is done.
  public static Color Coat(Color own,int step){Color rust=new Color(.34f,.2f,.11f);return step>=Steps?own:step==3?new Color(.42f,.42f,.43f):Color.Lerp(rust,own,step<=0?.12f:.25f+.1f*step);}
 }

 // 45: lessons, each measured by one number. Bronze, silver and gold.
 public enum SchoolKind {Drift,Draft,Escape}
 public sealed class RmLesson {
  public string Name="",How="",Unit="";public SchoolKind Kind;public float Time,Bronze,Silver,Gold;public bool Less; // Less: the smaller number is the better one
  public static readonly string[] Groups={"Drifting","Drafting","Escaping"},Medals={"","Bronze","Silver","Gold"};
  public static readonly RmLesson[] All={
   new RmLesson{Name="Hold it",Kind=SchoolKind.Drift,Time=60f,Bronze=1.5f,Silver=2.5f,Gold=4f,Unit=" s",How="One long slide. Turn in, tap the handbrake (Space), then hold it with the throttle and steer into the slide. Your longest one counts."},
   new RmLesson{Name="Sideways",Kind=SchoolKind.Drift,Time=60f,Bronze=60f,Silver=130f,Gold=220f,Unit=" m",How="As many meters sideways as you can in a minute. Slides of any length count."},
   new RmLesson{Name="In their air",Kind=SchoolKind.Draft,Time=75f,Bronze=6f,Silver=12f,Gold=20f,Unit=" s",How="Follow the instructor closely, right behind the car, at speed. The time you spend in the slipstream counts."},
   new RmLesson{Name="Slingshot",Kind=SchoolKind.Draft,Time=90f,Bronze=1f,Silver=2f,Gold=3f,Unit="",How="Fill the slipstream behind the instructor, then press nitro to shoot past. Drop back and do it again."},
   new RmLesson{Name="Lose them",Kind=SchoolKind.Escape,Time=90f,Bronze=75f,Silver=50f,Gold=30f,Unit=" s",Less=true,How="The instructor hunts you. Turn corners until they can't see you for five seconds. The sooner, the better."},
   new RmLesson{Name="Go dark",Kind=SchoolKind.Escape,Time=100f,Bronze=4f,Silver=8f,Gold=14f,Unit=" s",How="Get out of the instructor's sight, stop, and switch off engine and lights (N). The time you stay hidden like that counts."}};
  public int Medal(float v){if(Less)return v<=0f?0:v<=Gold?3:v<=Silver?2:v<=Bronze?1:0;return v>=Gold?3:v>=Silver?2:v>=Bronze?1:0;}
  static readonly int[] pay={0,400,900,1800};public static int Pays(int had,int now){return now<=had?0:pay[Mathf.Clamp(now,0,3)]-pay[Mathf.Clamp(had,0,3)];}
  public const int Diploma=6000,DiplomaRep=250;public static string Key(int i){return "school."+i.ToString(CultureInfo.InvariantCulture);}
  public string Shown(float v){return (Unit==" s"?v.ToString("0.0",CultureInfo.InvariantCulture):Mathf.FloorToInt(v).ToString(CultureInfo.InvariantCulture))+Unit;}
 }
 // One lesson being driven.
 public sealed class RmLessonRun {
  public readonly int N;public readonly RmLesson L;public float T,Best;public bool Over;float now,unseen;bool slipped,went;
  public RmLessonRun(int n){N=n;L=RmLesson.All[n];}
  public float Left{get{return Mathf.Max(0f,L.Time-T);}}
  // speed m/s; sliding: a real slide; draft: in the slipstream; slip: its boost is on; seen: the instructor sees the car; dark: standing with the engine off.
  public void Tick(float dt,float speed,bool sliding,bool draft,bool slip,bool seen,bool dark){if(Over||!(dt>0f))return;T+=dt;
   switch(N){
    case 0:if(sliding){now+=dt;Best=Mathf.Max(Best,now);}else now=0f;break;
    case 1:if(sliding)Best+=speed*dt;break;
    case 2:if(draft)Best+=dt;break;
    case 3:if(slip&&!slipped)Best+=1f;slipped=slip;break;
    case 4:if(seen){unseen=0f;went=true;}else if(went){unseen+=dt;if(unseen>=5f){Best=T-5f;Over=true;}}break;
    case 5:if(!seen&&dark)Best+=dt;break;}
   if(T>=L.Time){Over=true;if(N==4&&unseen<5f)Best=0f;}else if(!L.Less&&Best>=L.Gold)Over=true;}
  public int Medal{get{return L.Medal(Best);}}
  public string Now{get{return N==4?unseen>0f?"OUT OF SIGHT "+unseen.ToString("0.0",CultureInfo.InvariantCulture)+" / 5 s":"THEY SEE YOU":L.Shown(Best);}}
 }
}
