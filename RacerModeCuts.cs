using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Shortcuts in racer mode (v22): the same search the race maker has (Shortcuts.cs), over the race's own line. Each one found gets a short line of
 // its own; a driver who takes it is put onto that line before he gets there, and back onto the race's line behind it.
 // This class knows nothing of the game: what stands on the land comes through ICutLand.
 public sealed class RmCuts {
  public const float Soft=.8f,Leave=8f;public const int Room=31;public readonly RmLine K;public readonly List<RmLine> Lines=new List<RmLine>();public readonly List<Cut> Ways=new List<Cut>();public readonly List<bool> Shut=new List<bool>(); // in the order they leave the line; Ways[i].Id: its number, for good
  public int Taken;public bool Done{get{return stage==5;}}public readonly RmProof Proof=new RmProof();
  readonly CutSearch search;readonly CutCar car;readonly ICutLand exact;readonly Func<int,bool> ok;AlleySearch alleys;CutLine.Job job;RmLine street;Cut doing;readonly List<Cut> todo=new List<Cut>();List<RmLine> others=new List<RmLine>();readonly List<Vector3[]> known=new List<Vector3[]>();readonly List<string> knownBy=new List<string>();int stage;
  // ok: may a car leave the line's street here (it is on the ground). exact (v29): the land as it is to the hand's breadth, for the ways between houses (null: none of those).
  public RmCuts(RmLine k,ICutLand land,Func<int,bool> ok,CutCar car,ICutLand exact=null){K=k;this.car=car;this.exact=exact;this.ok=ok;Vector3[] d=new Vector3[k.N];for(int i=0;i<k.N;i++)d[i]=new Vector3(-k.R[i].z,0f,k.R[i].x);search=new CutSearch(k.C,d,k.S,k.K,k.N,land,k.Gate,ok,car);}
  // Ways by other streets (RmStreets.Line), before it is done.
  public void Street(RmLine l){if(l!=null)others.Add(l);}
  // A way somebody drove (its places, from the road and back to it): theirs too, when a car can go there and it is quicker. Any time.
  public void Learn(Vector3[] way,string by="you"){if(exact!=null&&way!=null&&way.Length>2){known.Add(way);knownBy.Add(by);if(stage==5)stage=4;}}
  public static float Sure=.84f; // how much slower than the tyres would let it a car turns in between walls
  public int Learned;public string Tell(){return alleys==null?"":alleys.Cells+" squares, "+alleys.Reached+" back on the road, "+alleys.Tried+" drawn, "+alleys.Found.Count+" good "+alleys.Why;}
  // The ways between houses take a second or two of thinking: on a thread of its own, so that no picture waits for it (Behind: off in the tests). It only reads.
  public bool Behind;volatile bool thinking,stop;volatile string wrong;List<Cut> thought;public bool Waiting{get{return thinking;}}public string Wrong{get{return wrong;}}
  AlleySearch Alleys{get{return alleys??(alleys=new AlleySearch(K.C,K.R,K.S,K.Lo,K.Hi,K.K,K.N,exact,K.Gate,ok,car,Ways.ToArray()));}}
  public void Stop(){stop=true;}
  void Think(Func<List<Cut>> what){if(!Behind){thought=what();return;}thinking=true;AlleySearch make=Alleys;System.Threading.Thread t=new System.Threading.Thread(delegate(){List<Cut> l=new List<Cut>();try{l=what();}catch(Exception ex){wrong=ex.ToString();}thought=l;thinking=false;});t.IsBackground=true;t.Priority=System.Threading.ThreadPriority.BelowNormal;t.Name="RaceLab ways";t.Start();}
  List<Cut> All(){while(!stop&&Alleys.Work()){}return stop?new List<Cut>():new List<Cut>(alleys.Found);}
  List<Cut> Seen_(List<Vector3[]> l,List<string> by){List<Cut> o=new List<Cut>();for(int i=0;i<l.Count;i++){if(stop)break;Cut c=Alleys.Driven(l[i],by[i]=="jump"?-.6f:.3f);if(c!=null){c.By=by[i];o.Add(c);}}return o;} /* (over a ramp for the fun of it: it need not be quicker) */
  // One small piece of it; false: all found and laid.
  public bool Work(){if(stage==5)return false;
   if(job!=null){if(!job.Work()){Put(job.L,doing);job=null;}return true;}
   if(street!=null){if(!street.Work()){Judge(street);street=null;}return true;}
   if(todo.Count>0){Cut c=todo[0];todo.RemoveAt(0);if(Lines.Count>=Room)return true;doing=c;job=CutLine.Start(K,c,Soft);return true;}
   if(stage==0){if(!search.Work()){todo.AddRange(search.Found);stage=exact!=null?1:3;}return true;}
   if(stage==1){if(others.Count>0){street=others[0];others.RemoveAt(0);if(Lines.Count>=Room)street=null;}else stage=2;return true;} /* (the other streets first: they come up soonest) */
   if(thinking)return true;if(stage==2){if(thought==null){Think(All);return true;}todo.AddRange(thought);thought=null;stage=4;return true;}
   if(stage==3){if(others.Count>0){street=others[0];others.RemoveAt(0);}else stage=5;return stage!=5;}
   if(thought!=null){foreach(Cut c in thought)if(!Near(c)){Learned++;todo.Add(c);}thought=null;return true;}if(known.Count>0){List<Vector3[]> l=new List<Vector3[]>(known);List<string> by=new List<string>(knownBy);known.Clear();knownBy.Clear();Think(()=>Seen_(l,by));return true;}
   stage=5;return false;}
  // Is there one just like it already?
  bool Near(Cut c){for(int i=0;i<Ways.Count;i++)if(!Ways[i].Street&&Math.Abs(K.S[Ways[i].From]-K.S[c.From])<24f&&Math.Abs(K.S[Ways[i].To]-K.S[c.To])<24f)return true;return false;}
  void Put(RmLine l,Cut c){if(l==null||Lines.Count>=Room)return;if(c.Alley){int m=c.P.Length;for(int i=0;i<l.N;i++)if(l.S[i]>=l.CutIn&&l.S[i]<=l.CutOut){int q=Mathf.Clamp(Mathf.RoundToInt((l.S[i]-l.CutIn)/Math.Max(1f,l.CutOut-l.CutIn)*(m-1)),0,m-1);l.Crest[i]=Math.Min(l.Crest[i],AlleySearch.Narrow(c.L[q]+c.R[q]));}l.Walls=true;for(int i=0;i<l.N;i++){if(l.S[i]<l.CutIn-30f||l.S[i]>l.CutOut+10f)continue;float k=Math.Max(Math.Abs(l.K[i]),i>0&&i<l.N-1?(Math.Abs(l.K[i-1])+Math.Abs(l.K[i+1]))*.5f:0f);if(k>.012f)l.Crest[i]=Math.Min(l.Crest[i],Sure*(float)Math.Sqrt(car.Lat/k));}} /* (no faster than anybody dares between two walls) */
   int at=0;while(at<Lines.Count&&Lines[at].KnotMain[1]<=l.KnotMain[1])at++;c.Id=Lines.Count;Lines.Insert(at,l);Ways.Insert(at,c);Shut.Insert(at,false);}
  // Another street, now that its line is worked out: how it compares, and how likely that makes it.
  void Judge(RmLine l){int a=K.Piece(l.KnotMain[0]),b=Math.Min(K.N-1,K.Piece(l.KnotMain[3])+1),x=l.Piece(l.KnotS[0]);float v0=Speed(K,a),v1=Speed(K,b),saves=RmStreets.Time(K,a,b,car,v0,v1)-RmStreets.Time(l,x,l.N-1,car,v0,v1);if(saves<-4f)return;Put(l,new Cut{From=K.Piece(l.KnotMain[1]),To=K.Piece(l.KnotMain[2]),P=Middle(l),Length=l.CutOut-l.CutIn,Main=l.KnotMain[2]-l.KnotMain[1],Saves=saves,Street=true,Odds=RmStreets.Odds(saves),What=new byte[0]});}
  float Speed(RmLine l,int i){return Math.Min(car.Top,(float)Math.Sqrt(car.Lat/Math.Max(1e-4f,Math.Abs(l.K[i]))));}
  static Vector3[] Middle(RmLine l){int a=l.Piece(l.CutIn),b=l.Piece(l.CutOut);Vector3[] p=new Vector3[Math.Max(2,(b-a)/3+1)];for(int i=0;i<p.Length;i++)p[i]=l.C[Math.Min(l.N-1,a+i*3)];return p;}
  // What the search reckons with: the cars that are in this race, as their drivers drive them.
  public static CutCar Car(IList<RmSpec> field){float lat=0f,brk=0f,acc=0f,top=0f;int n=0;for(int i=0;i<field.Count;i++){RmSpec s=field[i];lat+=.91f*s.Grip;brk+=.81f*s.Brake;acc+=.7f*s.Accel;top+=.8f*s.Top;n++;}if(n==0)return CutCar.Mode;return new CutCar{Lat=lat/n,Brk=brk/n,Acc=acc/n,Top=top/n,Soft=Soft,SoftTop=top/n*.8f};}
  // Where a driver is on the race's line, wherever he drives just now; and how far that is from checkpoint `gate`.
  public static float RoadAlong(RmPilot p){RmLine l=p.L;return l.CutFrom==null?p.Along:CutLine.Map(l.KnotS,l.KnotMain,p.Along);}
  public static float ToGate(RmPilot p,int gate){RmLine l=p.L;return l.CutFrom==null?l.Gate[gate]-p.Along:l.CutFrom.Gate[gate]-RoadAlong(p);}
  // How willing he is: never the bad ones, always looking for one the best; the bold sooner than the careful, and those who are known for it soonest.
  public static float Bold(RmPilot p){float c=p.Brain.Level.Cuts;return c<=0f?0f:Mathf.Clamp01(.15f+.65f*c+.3f*p.Bold+(p.Style==RmStyle.Alleys?.3f:0f));}
  // Does this car fit through, with the air this driver needs on both sides?
  public static bool Fits(RmPilot p,Cut c){return c.Tight>=2f*p.Car.HalfWidth+Mathf.Lerp(.7f,.1f,p.Skill)-(p.Style==RmStyle.Alleys?.2f:0f);}
  // Every frame for each driver: onto a shortcut, or back off it. asked: the ones he has made up his mind about (a bit each). Comes back with the one he went onto (-1: none).
  // behind: 0 first, 1 last; roll: 0-1, luck. about: what stands and drives around (null: he can't see that far); now: seconds, for what he saw others do.
  public int Mind(RmPilot p,ref int asked,float behind,Func<int,bool> open,System.Random r,List<RmDriver.Block> about=null,float now=0f){RmLine l=p.L;if(l==null)return -1;
   if(l.CutFrom!=null){if(p.Along>l.CutOut+Leave)p.Swap(l.CutFrom,CutLine.Map(l.KnotS,l.KnotMain,p.Along));return -1;}
   if(l!=K||p.Home||p.Lost||p.Car.Blown||!p.Car.Grounded||p.Car.Reverse||p.Car.Fell)return -1;float u=p.Car.U;if(u<8f)return -1;float bold=-1f;
   for(int i=0;i<Lines.Count;i++){Cut c=Ways[i];int bit=1<<c.Id;if((asked&bit)!=0||Shut[i])continue;RmLine w=Lines[i];float to=w.KnotMain[1]-p.Along;if(to<CutRules.Late(u)){asked|=bit;continue;}if(to>CutRules.Look(u))return -1;if(p.Along<w.KnotMain[0])continue;asked|=bit;
    float known=Mathf.Clamp(Proof.Gain(c.Id),-3f,3f),jam=about!=null?RmStreets.Jam(K,w.KnotMain[1]-20f,Math.Min(w.KnotMain[1]+240f,w.KnotMain[2]),about):0f,luck=(float)r.NextDouble();
    if(c.Street){float odds=c.Odds+.12f*known+(jam>.75f?.7f:jam>.5f?.3f:0f)+(now-Proof.Last[c.Id]<5f?.08f+.1f*behind:0f)+.1f*(behind-.4f);if(c.Saves<-1.5f&&jam<=.75f)odds*=.6f;if(p.Flee)odds+=.25f;odds=Mathf.Min(odds,jam>.75f?.97f:.78f); /* (never all of them) */if(luck>odds||about!=null&&RmStreets.Jam(w,w.CutIn-20f,w.CutIn+240f,about)>Math.Max(.6f,jam))continue;}
    else{if(p.Car.S.Bike&&p.Rain>.3f)continue;if(bold<0f)bold=p.Flee?1f:Bold(p); /* (with the police behind it: any way out) */if(bold<=0f)continue;float grip=Soft*(1f+.3f*(1f-p.Car.S.Rough))*(1f-.2f*p.Rain),worth=CutRules.Worth(c,grip,Soft)+.5f*known+(jam>.6f?1.5f:0f)+(now-Proof.Last[c.Id]<5f?.3f:0f)+(c.By=="jump"?1f+p.Bold:c.By!=null?.5f:0f);
     if(c.Alley&&!Fits(p,c)||!CutRules.Take(worth,bold,behind,p.Rain*(c.Grass>10f?1f:.4f),Mathf.Clamp01(p.Car.Damage),luck)||open!=null&&!open(i))continue;}
    p.Swap(w,CutLine.Map(w.KnotMain,w.KnotS,p.Along));if(Math.Abs(p.Lat)>12f){p.Swap(K,CutLine.Map(w.KnotS,w.KnotMain,p.Along));return -1;}Taken++;Proof.Last[c.Id]=now;return i;}
   return -1;}
  // How they fare: once a frame for each driver.
  public void Watch(int who,RmPilot p,float now){if(p.L==null||p.L!=K&&p.L.CutFrom!=K)return;float s=RoadAlong(p);for(int i=0;i<Lines.Count;i++){float[] m=Lines[i].KnotMain;if(s<m[1]-60f)break;if(s<m[2]+80f)Proof.At(who&15,Ways[i].Id,s,m[1],m[2],p.L==Lines[i],now);}}
  // Which of them this line is (-1: none).
  public int Of(RmLine l){for(int i=0;i<Lines.Count;i++)if(Lines[i]==l)return i;return -1;}
 }

 public sealed partial class RacerMode {
  internal static bool CutsOn=true; // RaceLabRacer.cfg: cuts
  RmCuts cuts;readonly int[] cutAsked=new int[16],cutHits=new int[16];readonly float[] cutLook=new float[32];readonly bool[] cutFree=new bool[32];Func<int,bool> cutOpen;int cutErrors;bool cutTold,cutBroke,cutSaid;
  // A cut somebody was seen to take: it stays on the map until the game is closed (the last 40).
  static readonly List<Vector3[]> cutSeen=new List<Vector3[]>();internal static void CutsUnload(){cutSeen.Clear();} // (another city)
  bool CutsHere{get{return CutsOn&&race!=null&&!race.Free&&raceLine!=null&&current!=null&&current.Own==null&&!current.Pro&&current.Kind!=RmKind.Hunt&&!current.Open&&current.Kind!=RmKind.Cones&&field.Count>0;}}
  void CutsFail(Exception ex){CutsStop();cutBroke=true;if(cutErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, shortcuts: "+ex);try{for(int k=0;k<field.Count;k++){RmPilot p=field[k].Pilot;if(p!=null&&p.L!=null&&p.L.CutFrom!=null)p.Swap(p.L.CutFrom,RmCuts.RoadAlong(p));}}catch(Exception){}}
  partial void OnRace_Cuts(){try{BrainRace();}catch(Exception ex){BrainFail("before the race",ex);}CutsStop();cutTold=cutBroke=cutSaid=false;TrailDrop();Array.Clear(cutAsked,0,cutAsked.Length);Array.Clear(cutHits,0,cutHits.Length);for(int i=0;i<cutLook.Length;i++)cutLook[i]=-99f;}
  void CutsStop(){if(cuts!=null)cuts.Stop();cuts=null;}
  partial void OnAway_Cuts(){CutsStop();linePilot=null;}
  partial void OnLeave_Cuts(){RmPilot.Quota=int.MaxValue;CutsStop();LineFree();}
  partial void OnRules_Cuts(float dt){RmPilot.Quota=dt>.02f?2:1;try{BrainRules();}catch(Exception ex){BrainFail("in the race",ex);}if(cutBroke)return;if(!CutsHere){try{if(race!=null&&cuts!=null)for(int k=0;k<field.Count;k++){RmPilot p=field[k].Pilot;if(p!=null&&p.L!=null&&p.L.CutFrom!=null)cuts.Mind(p,ref cutAsked[field[k].Runner&15],0f,null,rnd);} /* (switched off meanwhile: whoever is on one finishes it) */}catch(Exception ex){CutsFail(ex);}return;}try{
    if(cuts==null){if(!raceLine.Done||laying.Count>0)return;List<RmSpec> z=new List<RmSpec>();for(int k=0;k<field.Count;k++)z.Add(field[k].C.S);RmLine l=raceLine;cuts=new RmCuts(l,new ShortcutLand(),i=>{float y=TerrainManager.instance.SampleDetailHeightSmooth(l.C[i])-l.C[i].y;return y<.9f&&y>-1.2f;},RmCuts.Car(z),AlleysOn?new ShortcutLand(false,true):null);WaysBegin(l);return;}
    // the search: only when nobody waits for a line, and a small part of the frame
    if(!cuts.Done){if(laying.Count>0||unlaid.Count>0)return;double most=phase==Phase.Count?2.5:.7;layClock.Reset();layClock.Start();while(cuts.Work()&&!cuts.Waiting&&layClock.Elapsed.TotalMilliseconds<most){}if(cuts.Wrong!=null&&cutErrors++<5)Debug.LogWarning("[RaceLab] Racer mode, ways between houses: "+cuts.Wrong);
     if(cuts.Done&&cuts.Lines.Count>0){float s=0f;int al=0,st=0;foreach(Cut c in cuts.Ways){if(c.Street)st++;else{s+=c.Saves;if(c.Alley)al++;}}if(!cutSaid){cutSaid=true;Debug.Log("[RaceLab] Racer mode: "+(cuts.Lines.Count-al-st)+" shortcuts over open land and "+al+" between houses, worth "+s.ToString("0.0")+" s, and "+st+" other streets");}}}
    if(phase!=Phase.Race&&phase!=Phase.Done)return;TrailStep(dt);if(cuts.Lines.Count==0)return;if(cutOpen==null)cutOpen=CutFree;
    for(int k=0;k<field.Count;k++){Ride r=field[k];RmPilot p=r.Pilot;int who=r.Runner&15;if(p==null||p.L==null||r.Gone)continue;
     int on=cuts.Of(p.L);if(on>=0){if(p.Lost||p.Hit>cutHits[who]+2){cuts.Shut[on]=true;cutHits[who]=int.MaxValue-3;} /* (he came to grief there: nobody else goes) */else if(!cutTold||!CutKnown(cuts.Ways[on].P))CutTell(r,p,on);}
     if(r.Law.Caught&&p.L.CutFrom==null)continue;RmRunner w=r.Runner>0&&r.Runner<race.Who.Length?race.Who[r.Runner]:null;float behind=w==null||race.Who.Length<2?0f:(w.Place-1)/(float)(race.Who.Length-1);
     if(cuts.Mind(p,ref cutAsked[who],behind,cutOpen,rnd,(r.C.P-city.Focus).sqrMagnitude<240f*240f?blocks:null,clock)>=0)cutHits[who]=p.Hit;cuts.Watch(who,p,clock);}
   }catch(Exception ex){CutsFail(ex);}}
  // Is it still open (a house may stand there by now)? One look for everybody who comes by within a few seconds.
  bool CutFree(int i){float t=clock;Cut c=cuts.Ways[i];int n=c.Id&31;if(t-cutLook[n]<8f&&t>=cutLook[n])return cutFree[n];cutLook[n]=t;return cutFree[n]=c.Alley?AlleyOpen(c):ShortcutWork.Open(c);}
  // ---- he showed you ----
  static bool CutKnown(Vector3[] p){for(int i=0;i<cutSeen.Count;i++){Vector3[] q=cutSeen[i];if((q[0]-p[0]).sqrMagnitude<400f&&(q[q.Length-1]-p[p.Length-1]).sqrMagnitude<400f)return true;}return false;}
  void CutTell(Ride r,RmPilot p,int on){if(p.Along<p.L.CutIn-4f||p.Along>p.L.CutOut||me==null||(r.C.P-me.C.P).sqrMagnitude>150f*150f)return;if(!Seen(r.C.P))return;if(cuts.Ways[on].Street)return;Vector3[] c=cuts.Ways[on].P;if(CutKnown(c)){cutTold=true;return;}cutTold=true;if(cutSeen.Count>=40)cutSeen.RemoveAt(0);cutSeen.Add(c);Popup(r.Name.ToUpperInvariant()+(cuts.Ways[on].By=="jump"?" TAKES THE JUMP":cuts.Ways[on].By!=null?" TAKES YOUR SHORTCUT":cuts.Ways[on].Alley?" KNOWS A WAY THROUGH":" CUTS ACROSS"),2f,CutHue);}
  static bool Seen(Vector3 p){Camera k=Camera.main;return k==null||Vector3.Dot(p-k.transform.position,k.transform.forward)>0f;}
  static readonly Color32 CutHue=new Color32(255,214,90,255);
  partial void OnMap_Cuts(){if(cutSeen.Count==0||me==null||map==null)return;try{for(int i=0;i<cutSeen.Count;i++){Vector3[] p=cutSeen[i];Vector3 d=p[p.Length/2]-me.C.P;if(map.Sink==null&&d.x*d.x+d.z*d.z>1200f*1200f)continue;for(int k=1;k<p.Length;k+=2)map.Line(p[k-1],p[k],3f,CutHue);}}catch(Exception ex){cutSeen.Clear();BrainFail("the map",ex);}}
 }
}
