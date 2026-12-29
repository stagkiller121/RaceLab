using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
namespace CitiesStreetRacing {
 // v16 dents and crumpling (2026-12-21; user: "also add vehicle damage to the racers, like dents, crumple damage
 // mechanics"). Every hard knock pushes the car's bodywork in where it landed, the way it was hit, deeper the harder
 // it was: a dented door, a folded nose with the bonnet buckled up, a crushed roof after a roll. The hits add up.
 // - The engine (RaceEngine: rivals, police, traffic, walls) and the crash physics (CrumpleProbe) report each hit:
 //   where on the car, which way in, how fast. They show once the car is drawn there (the game draws 32 frames behind:
 //   CrumpleRules.Behind - the sparks wait as long, so the fold and the sparks come together).
 // - A car near the camera gets its own copy of its model's mesh with the dents pressed in; the game draws it with that
 //   mesh (Vehicle.RenderInstance: swapped in before, back after), so paint, lights, wheels and shaders stay its own.
 //   Panels with too few points to bend are divided finer first. Wheels (the model's colours mark them) never bend.
 // - Mechanics: an end that is already folded up has no crumple zone left - the next hit there hurts more (Harder), and
 //   where the car is folded costs it a little (Effects: a nose runs hot and drags, a side pulls, a tail loses its
 //   nitro and some power) - both only with the panel's "Dents cost performance" (Mechanics); wings, splitters,
 //   blowers and exhausts come off a crushed end (RacerKits); a crushed nose puts the headlights out, a crushed tail
 //   the tail lights.
 // The dents stay until the car is gone (parked, towed or removed).
 // v17, so that the damage reads on screen: a dented car keeps its full model (the dented one) out to 320 m where the
 // game would have gone back to its plain far model; a car that has burnt is sooty (near and far); a crushed nose
 // steams, a folded end drags and sparks, a door or roof hit throws glass (RaceFx.Dents - racers, police, city cars
 // alike); the models of the cars racing and chasing are divided before any hit, so a first dent is on time. The
 // city's own crashes dent their cars too, and a wreck sliding on its roof or side is ground in there and throws
 // sparks (CrumpleProbe). What a car has taken, in a line: CrumpleRules.Line (RaceEngine.DamageLine).
 // Two tallies per car, each with one meaning. How far a side has FOLDED (m at 1x: what its hits were worth by
 // CrumpleRules.Tally - EngineCar.Crush in the engine, CrumpleBody.Fold here, read with Crumple.Level): the damage, the
 // parts that come off and the lights go by it. How far it is DRAWN pressed in (CrumpleBody.Zone, the sum of its dents):
 // the same at the panel's "Dent depth" 1x, shallower or deeper otherwise - the slider changes the look and nothing else.
 public static class CrumpleRules {
  public const float Free=1.8f,PerSpeed=.026f,Deepest=.45f,MaxEnd=.55f,MaxSide=.24f,MaxRoof=.3f;
  public const int Front=0,Rear=1,Left=2,Right=3,Roof=4;
  // How deep a knock at this speed (m/s, into the panel) presses it in (m).
  public static float Depth(float speed,float strength){return Mathf.Clamp((speed-Free)*PerSpeed*strength,0f,Deepest);}
  // This car's share of a crash between two: the lighter one folds more. (other 0: a wall - all of it)
  public static float Share(float mass,float other){return other<=0f?1f:Mathf.Clamp(1.4f*other/Math.Max(1f,mass+other),.25f,1.2f);}
  // A crumple zone used up takes less out of the next hit: up to 60% more damage.
  public static float Harder(float crushed){return 1f+.6f*Mathf.Clamp01(crushed/.4f);}
  public static float Most(int zone){return zone<=Rear?MaxEnd:zone==Roof?MaxRoof:MaxSide;}
  // Which side a hit came from, by the way in (x right, y up, z forward).
  public static int Zone(Vector3 inward){float x=Math.Abs(inward.x),y=Math.Abs(inward.y),z=Math.Abs(inward.z);return y>.7f?Roof:z>=x?(inward.z<0f?Front:Rear):inward.x>0f?Left:Right;}
  // How much deeper a zone still folds for a knock worth `depth`: easy at first, harder the more it has folded.
  public static float More(float has,float depth,int zone){float room=Math.Max(0f,Most(zone)-has);return Math.Min(depth,room*.7f);}
  // A knock worth `depth` onto a car's tally of how far each side has folded (fold; last, at: that side's last knock).
  // One crash is felt over several steps: within 14 frames of the side's last knock it only counts for what it is
  // harder. True: the same crash still. (The engine and the drawing both keep their tally by this.)
  public static bool Tally(float[] fold,float[] last,uint[] at,int zone,float depth,uint frame){int gap=(int)(frame-at[zone]);bool same=last[zone]>0f&&gap<14&&gap>-14;
   float more=More(fold[zone],same?depth-last[zone]:depth,zone);if(more>0f)fold[zone]+=more;last[zone]=same?Math.Max(depth,last[zone]):depth;if(!same||gap>0)at[zone]=frame;return same;}
  // The lamps of an end folded this far (how much of their light is left; the headlights by the nose, the tail and
  // brake lights by the tail): flickering from 20 cm, out from 34 cm.
  public static float Lamp(float nose,float time,int car){return nose>.34f?0f:nose>.2f&&Mathf.Sin(time*23f+car)+Mathf.Sin(time*7.3f+car*2f)>.6f?.15f:1f;}
  // v17: how long after it happened a hit is seen (simulation frames). The game draws a car out of the frames its steps
  // write, between the one before last and the one before that: at frame R it is where the engine had it at R-32.
  // Sparks, debris (RaceFx.Events) and dents (Crumple) all wait this long - they land together, where the car is seen.
  public const uint Behind=32u;
  // The kit parts a crushed car has lost, by how far its nose, its tail and its worse side have folded (m): the wing
  // from 20 cm of tail, the exhaust tips from 26, the blower from 30 cm of nose, the skirts from 12 cm of side; the
  // splitter is two pieces - the front one goes from 16 cm of nose, the diffuser from 16 cm of tail (Splitter: both).
  // `has`: the parts it had (the bits of RacerKits.Part); only those come back, and a fold never shrinks - so never a
  // part again. The one rule for the drawing (RacerKits) and for anything that tells of it.
  public const int Wing=1,Blower=2,Splitter=8,Skirts=16,Exhaust=32,SplitFront=64,SplitRear=128;
  public static int Lost(int has,float nose,float tail,float side){int g=0;if(tail>.2f)g|=Wing;if(tail>.26f)g|=Exhaust;if(nose>.3f)g|=Blower;if(side>.12f)g|=Skirts;if(nose>.16f)g|=SplitFront;if(tail>.16f)g|=SplitRear;if(nose>.16f&&tail>.16f)g|=Splitter;
   return g&(has|((has&Splitter)!=0?SplitFront|SplitRear:0));}
  // A car that has burnt is sooty: its paint goes towards black the longer it burnt (0 not at all - 1 burnt out), never
  // lighter than it was. Alpha stays (the game keeps the blinkers' state there).
  public static Color Soot(Color paint,float burnt){float k=.92f*Mathf.Clamp01(burnt);if(!(k>0f))return paint;const float s=.07f;
   return new Color(Math.Min(paint.r,paint.r+(s-paint.r)*k),Math.Min(paint.g,paint.g+(s-paint.g)*k),Math.Min(paint.b,paint.b+(s-paint.b)*k),paint.a);}
  // A crushed nose lets the radiator's steam out (0-1): none up to 20 cm of fold, all of it from 45 cm.
  public const float SteamFrom=.2f,DragFrom=.28f;
  public static float Steam(float nose){return nose>SteamFrom?Math.Min(1f,(nose-SteamFrom)/.25f):0f;}
  // An end folded 28 cm hangs down and drags on the road: sparks at over 5 m/s, more the faster (0-1).
  public static float Drag(float fold,float speed){return fold>DragFrom&&speed>5f?Math.Min(1f,.25f+(speed-5f)/25f):0f;}
  // A knock on a door or the roof breaks glass: how many chips fly (none from one under 8 cm deep, or on an end).
  public static int Glass(int zone,float depth){return zone<Left||zone>Roof||!(depth>.08f)?0:(int)Mathf.Clamp(8f+depth*40f,10f,24f);}
  // A car with dents is drawn in full (its dented model) out to this distance (m) where its model's own full-detail
  // distance is shorter - a car's is about 160 m - or it would go back to its plain far model as the camera pulls out.
  public const float Detail=320f;
  public static float Reach(float lod){return lod>0f&&lod<Detail?Detail:lod;}
  // A part torn off a car, a moment on (dt s; only seen - nothing runs into it): it falls, bounces off the road (it
  // keeps .3 of the speed it comes down with, and none under 1.2 m/s), slides to a stop and stops spinning. floor: the
  // height it lies at. True: it lies still.
  public static bool Loose(ref Vector3 pos,ref Vector3 vel,ref Vector3 spin,float floor,float dt){if(!(dt>0f))return false;dt=Math.Min(dt,.05f);
   vel.y-=9.81f*dt;pos+=vel*dt;if(pos.y>floor)return false;
   pos.y=floor;float down=Math.Max(0f,-vel.y);bool bounce=down>1.2f;vel.y=bounce?down*.3f:0f;
   float slide=Mathf.Sqrt(vel.x*vel.x+vel.z*vel.z),left=Math.Max(0f,slide-7f*dt-(bounce?.4f*down:0f)),keep=slide>1e-4f?left/slide:0f;vel.x*=keep;vel.z*=keep;spin*=Math.Max(0f,1f-4f*dt-(bounce?.35f:0f));
   if(bounce||left>=.2f)return false;vel=Vector3.zero;spin=Vector3.zero;return true;}
  // v17 where a car is folded costs it something - a little, and never on top of a part that is hurt as badly: the
  // engine takes the worse of the two (RaceEngine.Folded). By how far each side has folded (m at 1x):
  //  the nose  from 20 cm the radiator is squeezed and the engine runs hot (Cooling, 0-.7 of a cracked radiator's
  //            heat: under that it still cools at full throttle, so the fold alone never boils it - but nitro heats it
  //            sooner and it is slow to cool); from 15 cm the front is in the wind (Drag: up to a fifth more air drag;
  //            Slow: what that takes off its top speed, up to 6% - the engine keeps a car's top speed as a number of
  //            its own, so it is told that too)
  //  a side    from 8 cm the front wheel on that side is knocked askew and the car pulls that way (Pull: its toe, rad,
  //            + to the right, .01 at the most; caved in on both sides, they pull against each other)
  //  the tail  from 20 cm the exhaust is crushed (Power, 0-.2 of an engine's damage: up to 6% of its power); from
  //            30 cm the nitro bottle in the boot is gone (NoNitro)
  public struct Cost {public float Cooling,Drag,Slow,Pull,Power;public bool NoNitro;public bool Any{get{return Cooling>0f||Drag>0f||Pull!=0f||Power>0f||NoNitro;}}}
  public static Cost Effects(float[] crush){float nose=crush[Front],tail=crush[Rear],wind=Mathf.Clamp01((nose-.15f)/.35f);
   return new Cost{Cooling=.7f*Mathf.Clamp01((nose-.2f)/.3f),Drag=.2f*wind,Slow=.06f*wind,Pull=.01f*(Mathf.Clamp01((crush[Right]-.08f)/.16f)-Mathf.Clamp01((crush[Left]-.08f)/.16f)),Power=.2f*Mathf.Clamp01((tail-.2f)/.3f),NoNitro=tail>=.3f};}
  // ... in words, for the panel after what is crumpled ("": it costs nothing yet).
  public static string Why(Cost c){string s="";if(c.Cooling>0f)s="running hot";if(c.Drag>=.05f)s+=(s.Length>0?", ":"")+"dragging";if(Math.Abs(c.Pull)>=.002f)s+=(s.Length>0?", ":"")+(c.Pull>0f?"pulling right":"pulling left");
   if(c.NoNitro)s+=(s.Length>0?", ":"")+"nitro gone";if(c.Power>=.05f)s+=(s.Length>0?", ":"")+"down on power";return s;}
  // v17 a car that can only limp on has its hazard lights going - both blinkers, in the game's own rhythm (a step on,
  // a step off: Blink): one with a wheel on its rim, one nearly out of health, one that is out and rolling to a stop.
  public static bool Limps(float health,bool rim,bool retired){return rim||retired||health<30f;}
  public static bool Blink(uint frame,ushort car){return ((frame+car)&16u)!=0u;}
  // v17 how fast a car met something, for its dent (m/s, as Depth takes it; this car's share of it - Share). The one
  // place the other two ways of counting speed are turned into m/s: the game's frames keep metres a step (InFrames),
  // the crash physics moves its bodies three times as fast as that (InCrash). other: the mass of what it met (0: the
  // road, a wall - or just the speed, unshared).
  public const float InFrames=CarPhysics.StepSeconds,InCrash=CarPhysics.StepSeconds*RoadDrama.CrashRules.VelocityScale;
  public static float Met(float closing,float units,float mass=0f,float other=0f){return closing/units*Share(mass,other);}
  // v17 a wreck sliding along on its roof or its side: from 3 m/s it throws sparks (Grit: how many a burst, 3-10) and
  // the panel it lies on is ground in (Ground: what a rub is worth as a knock, m/s - a dent of 1 to 4 cm). Whoever
  // reports it keeps the pace: a burst every .15 s, a dent a side once a second - a long slide flattens the panel, it
  // doesn't use up the car's dents.
  public const float ScrapeFrom=3f;
  public static int Grit(float slide){return slide>ScrapeFrom?(int)Mathf.Clamp(2f+slide*.5f,3f,10f):0;}
  public static float Ground(float slide){return slide>ScrapeFrom?Free+Mathf.Clamp(.4f+.1f*(slide-ScrapeFrom),.4f,1.5f):0f;}
  // v17 a car's damage in one line, for the standings and for whoever tells how its race or its run ended ("": not a
  // mark on it): what is folded and dented (Crumple.Words), the kit parts it has lost (Lost's bits; scoop: its bonnet
  // part is a scoop, not a blower), wheels down to the rim and flat tyres (the other flats), how many hits it took.
  public static string Line(float[] crush,int lost,bool scoop,int flats,int rims,int hits){List<string> s=new List<string>(),off=new List<string>();string bent=crush!=null?Crumple.Words(crush):"";if(bent.Length>0)s.Add(bent.Replace(" · ",", "));
   if((lost&Wing)!=0)off.Add("wing");if((lost&Blower)!=0)off.Add(scoop?"scoop":"blower");if((lost&SplitFront)!=0)off.Add("splitter");if((lost&SplitRear)!=0)off.Add("diffuser");if((lost&Skirts)!=0)off.Add("skirts");if((lost&Exhaust)!=0)off.Add("exhaust");
   if(off.Count>0){string t="lost "+off[0];for(int i=1;i<off.Count;i++)t+=(i==off.Count-1?" and ":", ")+off[i];s.Add(t);}
   if(rims>0)s.Add(rims==1?"a wheel on its rim":rims+" wheels on their rims");if(flats>rims)s.Add(flats-rims==1?"1 flat tyre":(flats-rims)+" flat tyres");if(hits>0)s.Add(hits==1?"1 hit":hits+" hits");
   return string.Join(", ",s.ToArray());}
  // A car's list of dents is full: the knock deepens the dents that side has, the nearest first (none past Deepest). A
  // side with none, or none with room, gets a place of its own: the shallowest dent elsewhere that its neighbours can
  // take in goes into them. Returns how much went in (m), so the side's tally and what is drawn stay in step.
  public static float Merge(List<Dent> dents,Vector3 p,Vector3 n,float fresh,float seed){int zone=Zone(n);float left=Pour(dents,zone,p,fresh,-1,false);if(left<=1e-5f)return fresh;
   int j=-1;float least=float.MaxValue;for(int i=0;i<dents.Count;i++){Dent d=dents[i];if(Zone(d.N)==zone||d.D>=least)continue;if(Pour(dents,Zone(d.N),d.P,d.D,i,true)<=1e-5f){least=d.D;j=i;}}
   if(j<0)return fresh-left;Dent old=dents[j];Pour(dents,Zone(old.N),old.P,old.D,j,false);dents[j]=new Dent{P=p,N=n,D=left,Seed=seed};return fresh;}
  // `more` metres into one side's dents, the nearest to p first; what found no room comes back (dry: only asked).
  static float Pour(List<Dent> dents,int zone,Vector3 p,float more,int skip,bool dry){
   if(dry){float room=0f;for(int i=0;i<dents.Count;i++)if(i!=skip&&Zone(dents[i].N)==zone)room+=Math.Max(0f,Deepest-dents[i].D);return Math.Max(0f,more-room);}
   while(more>1e-5f){int best=-1;float bd=float.MaxValue;for(int i=0;i<dents.Count;i++){Dent d=dents[i];if(i==skip||d.D>=Deepest-1e-5f||Zone(d.N)!=zone)continue;float q=(d.P-p).sqrMagnitude;if(q<bd){bd=q;best=i;}}
    if(best<0)break;Dent t=dents[best];float add=Math.Min(more,Deepest-t.D);t.D+=add;dents[best]=t;more-=add;}
   return more;}
 }
 public struct Dent {public Vector3 P,N;public float D,Seed;} // where on the model, the way in (unit), how deep (m)
 // A model's mesh as plain arrays, its panels divided finer (no Unity calls: tested offline).
 public sealed class BodyShape {
  public Vector3[] V,N;public Vector4[] T;public Vector2[] UV;public Color32[] C;public int[][] Tri;public bool[] Wheel;public Vector3 Min,Max;
  // How many points a model may be divided into: 11000 does a car; a big model (a bus, a truck) gets room for half as
  // many again as it has, or its long flat panels stay too coarse to show a dent. Never more than one mesh can hold.
  public static int Room(int has){return Math.Min(65000,Math.Max(11000,has+Math.Max(4000,has/2)));}
  public static BodyShape Make(Vector3[] v,Vector3[] n,Vector4[] t,Vector2[] uv,Color32[] c,int[][] tri,Vector4[] tyres,float edge,int cap){
   int count=v.Length;BodyShape b=new BodyShape();bool hasT=t!=null&&t.Length==count,hasUv=uv!=null&&uv.Length==count,hasC=c!=null&&c.Length==count;if(n==null||n.Length!=count){n=new Vector3[count];for(int i=0;i<count;i++)n[i]=Vector3.up;}
   bool[] wheel=SkinMap.Wheels(v,c,tyres); // (one rule for the dents and for what is drawn on a car)
   List<Vector3> lv=new List<Vector3>(v),ln=new List<Vector3>(n);List<Vector4> lt=hasT?new List<Vector4>(t):null;List<Vector2> lu=hasUv?new List<Vector2>(uv):null;List<Color32> lc=hasC?new List<Color32>(c):null;List<bool> lw=new List<bool>(wheel);
   List<int>[] tris=new List<int>[tri.Length];for(int i=0;i<tri.Length;i++)tris[i]=new List<int>(tri[i]);
   for(int pass=0;pass<8&&lv.Count<cap;pass++){float lim=edge*edge;Dictionary<long,int> mid=new Dictionary<long,int>(); // (8 halvings at most: a bus's 12 m panel takes 7 to get under 20 cm, the edges across the triangles last)
    // every edge over the limit is halved - decided by its length alone, so the panels either side agree and no gaps open
    for(int tries=0;tries<14;tries++){mid.Clear();foreach(List<int> s in tris)for(int i=0;i+2<s.Count;i+=3){if(lw[s[i]])continue;for(int q=0;q<3;q++){int a=s[i+q],d=s[i+(q+1)%3];if((lv[a]-lv[d]).sqrMagnitude>lim)mid[Key(a,d)]=-1;}}
     if(lv.Count+mid.Count<=cap)break;lim*=1.7f;if(tries==13)mid.Clear();}
    if(mid.Count==0)break;
    foreach(long key in new List<long>(mid.Keys)){int a=(int)(key>>32),d=(int)(key&0xffffffffL);mid[key]=lv.Count;lv.Add((lv[a]+lv[d])*.5f);Vector3 nn=ln[a]+ln[d];ln.Add(nn.sqrMagnitude>1e-6f?nn.normalized:ln[a]);
     if(lt!=null){Vector4 m=(lt[a]+lt[d])*.5f;Vector3 m3=new Vector3(m.x,m.y,m.z);if(m3.sqrMagnitude>1e-6f)m3.Normalize();lt.Add(new Vector4(m3.x,m3.y,m3.z,lt[a].w));}if(lu!=null)lu.Add((lu[a]+lu[d])*.5f);if(lc!=null)lc.Add(lc[a]);lw.Add(false);}
    for(int k=0;k<tris.Length;k++){List<int> s=tris[k],o=new List<int>(s.Count*2);
     for(int i=0;i+2<s.Count;i+=3){int a=s[i],d=s[i+1],e=s[i+2],ad,de,ea;if(!mid.TryGetValue(Key(a,d),out ad))ad=-1;if(!mid.TryGetValue(Key(d,e),out de))de=-1;if(!mid.TryGetValue(Key(e,a),out ea))ea=-1;int m=(ad>=0?1:0)+(de>=0?1:0)+(ea>=0?1:0);
      if(m==0){Put(o,a,d,e);continue;}
      if(m==3){Put(o,a,ad,ea);Put(o,ad,d,de);Put(o,ea,de,e);Put(o,ad,de,ea);continue;}
      // turned so that the first edge is a halved one (one halved) or the whole one (two halved)
      while(m==1?ad<0:ad>=0){int x=a;a=d;d=e;e=x;x=ad;ad=de;de=ea;ea=x;}
      if(m==1){Put(o,a,ad,e);Put(o,ad,d,e);}else{Put(o,de,e,ea);Put(o,a,d,de);Put(o,a,de,ea);}}
     tris[k]=o;}}
   b.V=lv.ToArray();b.N=ln.ToArray();b.T=lt!=null?lt.ToArray():null;b.UV=lu!=null?lu.ToArray():null;b.C=lc!=null?lc.ToArray():null;b.Wheel=lw.ToArray();b.Tri=new int[tris.Length][];for(int i=0;i<tris.Length;i++)b.Tri[i]=tris[i].ToArray();
   b.Min=Vector3.one*1e6f;b.Max=-b.Min;for(int i=0;i<b.V.Length;i++)if(!b.Wheel[i]){b.Min=Vector3.Min(b.Min,b.V[i]);b.Max=Vector3.Max(b.Max,b.V[i]);}return b;}
  static long Key(int a,int b){return a<b?((long)a<<32)|(uint)b:((long)b<<32)|(uint)a;}
  static void Put(List<int> o,int a,int b,int c){o.Add(a);o.Add(b);o.Add(c);}

  // How far a dent moves the point p of the undamaged body. It goes by the place alone, so panels that meet stay
  // together: pressed in along the hit, most at the middle and at the skin, less further in (the metal behind folds
  // up); the cabin is stiffer than the bonnet and the boot; a folded end throws the bonnet up; creases all over it.
  // Metal standing proud of the dent's point (a mirror, a bumper) goes with it, less and less the further out it is.
  public Vector3 Move(Vector3 p,Dent d,float lo=1f,float hi=0f){if(!(hi>lo)){lo=Min.y;hi=Max.y;} /* (lo..hi: the height of the whole car, all its pieces together - a load or a light bar bends as the body beside it does) */Vector3 r=p-d.P;float s=Vector3.Dot(r,d.N),len=.35f+2.2f*d.D;if(s>=len||s<=-.8f)return Vector3.zero;
   Vector3 q=r-d.N*s;bool roof=Math.Abs(d.N.y)>.7f;float wide=.42f+1.5f*d.D,tall=roof?wide:.5f+.6f*d.D,qy=q.y/tall,r2=(q.x*q.x+q.z*q.z)/(wide*wide)+qy*qy;if(r2>=1f)return Vector3.zero;
   float a=1f-r2;a=a*a*(3f-2f*a);float into=Math.Max(0f,s),b=1f-into/len;b*=Mathf.Sqrt(b);if(s<-.4f){float o=(s+.8f)/.4f;a*=o*o*(3f-2f*o);}
   float high=Mathf.Clamp01((p.y-lo)/Math.Max(.3f,hi-lo)),stiff=1f;if(!roof){float c=Mathf.Clamp01((high-.58f)/.24f);stiff=1f-.65f*c*c*(3f-2f*c);}
   float f=d.D*a*b*stiff,w1=Mathf.Sin(p.x*13f+d.Seed)*Mathf.Sin(p.y*17f+p.z*6f+d.Seed*1.7f),w2=Mathf.Sin(p.z*15f+d.Seed*2.3f)*Mathf.Sin(p.x*9f+p.y*8f+d.Seed);
   Vector3 m=d.N*(f*(1f+.24f*w1))+Vector3.up*(f*.16f*w2);
   if(!roof&&Math.Abs(d.N.z)>.7f&&high<.85f)m.y+=d.D*.42f*a*Mathf.Sin(Mathf.PI*into/len)*Mathf.Clamp01((high-.3f)/.25f);
   return m;}
  // However many dents: a point never goes further than this from where the model has it.
  static Vector3 Hold(Vector3 o){return new Vector3(Mathf.Clamp(o.x,-.3f,.3f),Mathf.Clamp(o.y,-.32f,.22f),Mathf.Clamp(o.z,-CrumpleRules.MaxEnd,CrumpleRules.MaxEnd));}
  // Press a dent into a car's own copy (moved: how far each point has gone so far; normals turn with the metal).
  public void Press(Dent d,Vector3[] moved,Vector3[] normals,float lo=1f,float hi=0f){const float e=.04f;float reach=1.3f+2f*d.D,reach2=reach*reach;
   for(int i=0;i<V.Length;i++){if(Wheel[i])continue;Vector3 p=V[i];if((p-d.P).sqrMagnitude>reach2)continue;Vector3 m=Move(p,d,lo,hi);if(m.x==0f&&m.y==0f&&m.z==0f)continue;
    moved[i]=Hold(moved[i]+m);
    Vector3 n=normals[i],gx=(Move(p+Vector3.right*e,d,lo,hi)-m)/e,gy=(Move(p+Vector3.up*e,d,lo,hi)-m)/e,gz=(Move(p+Vector3.forward*e,d,lo,hi)-m)/e;
    n-=new Vector3(Vector3.Dot(gx,n),Vector3.Dot(gy,n),Vector3.Dot(gz,n));normals[i]=n.sqrMagnitude>1e-6f?n.normalized:normals[i];}}
  // How far the first `count` dents have moved the body at p (as Press moves a point there): what is bolted on rides with it.
  public Vector3 Shift(Vector3 p,IList<Dent> dents,int count,float lo=1f,float hi=0f){Vector3 o=Vector3.zero;for(int i=0;i<count;i++){Vector3 m=Move(p,dents[i],lo,hi);if(m.x!=0f||m.y!=0f||m.z!=0f)o=Hold(o+m);}return o;}
  // How far along the hit the bodywork is from a dent's point (m: + further in, - it stands proud of the point;
  // float.MaxValue: none in the dent's reach): the outermost panel that faces the hit - not the far side of the car.
  public float Skin(Dent d){float best=float.MaxValue;bool roof=Math.Abs(d.N.y)>.7f;float wide=.42f+1.5f*d.D,tall=roof?wide:.5f+.6f*d.D;
   for(int i=0;i<V.Length;i++){if(Wheel[i]||Vector3.Dot(N[i],d.N)>.3f)continue;Vector3 r=V[i]-d.P;float s=Vector3.Dot(r,d.N);if(s>=best||s<=-1.2f||s>=1.5f)continue;Vector3 q=r-d.N*s;float qy=q.y/tall;if((q.x*q.x+q.z*q.z)/(wide*wide)+qy*qy<1f)best=s;}
   return best;}
  // A knock is reported on the car's outline: a box as wide as its mirrors, square at the corners, the same either side
  // of the middle. The panel it dents is a little way inside that. The dent's point goes onto the bodywork: into its
  // extent, then along the hit to the skin - or the dent would be pressed into thin air, too shallow. The model's first
  // piece is the body itself and decides; its other pieces (doors, loads - not every car of the model shows them all)
  // only when the hit finds nothing of the body there.
  public static Dent Land(Dent d,IList<BodyShape> pieces){Vector3 lo=Vector3.one*1e6f,hi=-lo;
   for(int pass=0;pass<2;pass++){int from=pass,to=pass==0?Math.Min(1,pieces.Count):pieces.Count;Vector3 l=Vector3.one*1e6f,h=-l;for(int i=from;i<to;i++){BodyShape s=pieces[i];if(s!=null&&s.Min.x<=s.Max.x){l=Vector3.Min(l,s.Min);h=Vector3.Max(h,s.Max);}}
    if(l.x>h.x)continue;lo=Vector3.Min(lo,l);hi=Vector3.Max(hi,h);Dent t=d;t.P=In(d.P,l,h);float best=float.MaxValue;for(int i=from;i<to;i++)if(pieces[i]!=null)best=Math.Min(best,pieces[i].Skin(t));
    if(best<float.MaxValue){t.P+=t.N*best;return t;}}
   if(lo.x<=hi.x)d.P=In(d.P,lo,hi);return d;}
  static Vector3 In(Vector3 p,Vector3 lo,Vector3 hi){return new Vector3(Mathf.Clamp(p.x,lo.x,hi.x),Mathf.Clamp(p.y,lo.y,hi.y),Mathf.Clamp(p.z,lo.z,hi.z));}
 }
 // One damaged car: its dents, how far each side is drawn pressed in (Zone, m) and how far it has folded (Fold, m at 1x;
 // FoldD, FoldAt: that side's last knock), its own meshes while the camera is near.
 public sealed class CrumpleBody {
  internal ushort Car,Prefab;internal float Lo=1f,Hi; /* the car's height span its dents were pressed with (Bend) */internal readonly List<Dent> Dents=new List<Dent>();internal readonly float[] Zone=new float[5],Fold=new float[5],FoldD=new float[5];internal readonly uint[] FoldAt=new uint[5];
  // Pressed: dents handed to the pressing so far; Fitted: dents in the mesh it is drawn with; Redo: dents were merged -
  // all pressed again; Gone: the game has released the vehicle (set at once on its thread: nothing of this car counts)
  internal int Holes;internal Vector3 HoleHalf=Vector3.one; /* v25: panels that have come loose are left out of its body (RacerModePanels.cs) */internal int Pressed,Fitted;internal Piece[] Pieces;internal bool Bad,Redo;internal volatile bool Gone;internal Work Job;
  internal CarShell.Shell Want,Shell;internal CrumpleBody Twin; /* v34: the body less what its parts replace: the one it should have, the one its mesh is made of; the same car being pressed anew on another shape */
  internal Vector3 LastP;internal float LastDepth;internal uint LastFrame;
  // v17: the number of the fit its mesh is from (a new one each time it is pressed again - what rides on the panels is
  // placed anew: Crumple.Stamp); its model's full-detail distance while it is raised for this car's draw (Raise)
  internal int Stamp;internal float LodWas,LodSet;
  internal sealed class Piece {internal CarShell.Shell From;internal Mesh Orig,Mine;internal BodyShape Shape;internal Raw Raw;internal Vector3[] Moved,Normals,At;}
  // a model's mesh as read, before it is divided; the pressing under way on another thread (dents From..To)
  internal sealed class Raw {internal Vector3[] V,N;internal Vector4[] T,Tyres;internal Vector2[] UV;internal Color32[] C;internal int[][] Tri;}
  internal sealed class Work {internal Piece[] Pieces;internal Dent[] Dents;internal int From,To;internal float Lo=1f,Hi;internal volatile bool Done;internal Exception Error;}
 }
 public static class Crumple {
  public static volatile bool On=true;public static volatile float Strength=1f; // panel
  public static volatile bool Mechanics=true; // panel, v17 "Dents cost performance": off - dents are looks only (RaceEngine.Fold, Folded)
  public static volatile int Cars,Shown,Unreadable; // numbers
  const int MaxShown=36,MaxDents=28,MaxCars=200,MaxShapes=40;const float Far=600f,Edge=.2f;
  const uint Lead=2; // a dent is taken this many frames before the car is seen at the hit: its pressing takes a frame or two
  struct Knock {public ushort Car,Prefab;public Vector3 P,N;public float Speed;public uint Frame;public bool Warmed;public byte Sparks;} // (Sparks: a scrape - that many fly; Speed 0: and no dent)
  static readonly List<Knock> queue=new List<Knock>(),due=new List<Knock>(),wait=new List<Knock>();
  static readonly CrumpleBody[] bodies=new CrumpleBody[65536];static readonly List<CrumpleBody> live=new List<CrumpleBody>();static volatile bool any;
  // models divided already (the newest 40), models that can't be read, models being divided ahead of a dent (Ready)
  static readonly Dictionary<Mesh,BodyShape> shapes=new Dictionary<Mesh,BodyShape>();static readonly HashSet<Mesh> unreadable=new HashSet<Mesh>();static CrumpleBody open;static int errors;
  sealed class Warm {internal CrumpleBody.Raw Raw;internal BodyShape Shape;internal Exception Error;internal volatile bool Done;}
  static readonly Dictionary<Mesh,Warm> warming=new Dictionary<Mesh,Warm>();static readonly List<Mesh> warmed=new List<Mesh>();
  // v17 the models the cars racing and chasing have now (kept when a model must make room; Ahead), and those seen so far this round
  static HashSet<Mesh> wanted=new HashSet<Mesh>(),seeing=new HashSet<Mesh>();static int scan,fits;
  // v17 soot: how burnt each car is (0-1) and the model it was then (Unity thread: RaceFx's fires raise it, the drawing
  // shows it); glass to throw: a door or roof hit that is seen now, and sparks: a wreck's scrape along the road that is
  // seen now (Unity thread: Take adds, RaceFx.Dents takes)
  static readonly float[] burnt=new float[65536];static readonly ushort[] burntAs=new ushort[65536];static volatile bool sooty;static int soots;
  internal struct Burst {public ushort Car;public Vector3 At,In;public int Count;}
  internal static readonly List<Burst> Glass=new List<Burst>(),Scraped=new List<Burst>();

  public static void Install(Harmony h){MethodInfo draw=null;foreach(MethodInfo m in typeof(Vehicle).GetMethods(BindingFlags.Public|BindingFlags.Static))if(m.Name=="RenderInstance"&&m.GetParameters().Length>=12)draw=m;
   h.Patch(typeof(VehicleManager).GetMethod("ReleaseVehicle",new Type[]{typeof(ushort)}),prefix:new HarmonyMethod(typeof(Crumple).GetMethod("Released"))); // (first: what is kept per vehicle number is let go with it, drawing or no drawing)
   if(draw==null){Debug.LogWarning("[RaceLab] Dents: the game's vehicle drawing wasn't found; no dents will show");return;}
   h.Patch(draw,prefix:new HarmonyMethod(typeof(Crumple).GetMethod("DrawBefore")),postfix:new HarmonyMethod(typeof(Crumple).GetMethod("DrawAfter")));}

  // ---- reports (any thread) ----
  // A hit in the world: the car's middle and heading, where it was hit, the way in, how fast (m/s, this car's share),
  // the simulation frame it happened in (0: now). An upright car - one lying on its side or roof: Local.
  internal static void Strike(ushort car,Vector3 centre,Vector3 fw,Vector3 at,Vector3 inward,float speed,uint frame=0u){if(!On||speed<=CrumpleRules.Free)return;fw.y=0f;if(fw.sqrMagnitude<1e-4f)return;fw.Normalize();Vector3 rt=new Vector3(fw.z,0f,-fw.x),d=at-centre;
   Local(car,new Vector3(Vector3.Dot(d,rt),.5f,Vector3.Dot(d,fw)),new Vector3(Vector3.Dot(inward,rt),0f,Vector3.Dot(inward,fw)),speed,frame);}
  // ... on the car (x right, y up from the road, z forward). It shows 32 frames after it happened (CrumpleRules.Behind),
  // when the game draws the car there.
  internal static void Local(ushort car,Vector3 at,Vector3 inward,float speed,uint frame=0u){if(!On||speed<=CrumpleRules.Free||float.IsNaN(speed))return;Report(car,at,inward,speed,0,frame);}
  // v17 a wreck sliding along on its roof or its side (CrumpleProbe; slide: how fast, m/s): sparks where it rubs on
  // what it lies on and - dent: a side once a second at most - the panel ground in a little. Seen 32 frames on, as a
  // hit is: the wreck is drawn that far behind its body in the crash physics.
  internal static void Scrape(ushort car,Vector3 at,Vector3 inward,float slide,bool dent){int sparks=CrumpleRules.Grit(slide);if(On&&sparks>0)Report(car,at,inward,dent?CrumpleRules.Ground(slide):0f,sparks,0u);}
  static void Report(ushort car,Vector3 at,Vector3 inward,float speed,int sparks,uint frame){if(float.IsNaN(at.x+at.y+at.z)||float.IsNaN(inward.x+inward.y+inward.z)||inward.sqrMagnitude<1e-4f)return;
   ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[car];if((v.m_flags&Vehicle.Flags.Inverted)!=0){at.x=-at.x;at.z=-at.z;inward.x=-inward.x;inward.z=-inward.z;} // (a trailer coupled back to front: the game draws its model turned round)
   Knock k=new Knock{Car=car,Prefab=v.m_infoIndex,P=at,N=inward.normalized,Speed=speed,Sparks=(byte)sparks,Frame=(frame!=0u?frame:SimulationManager.instance.m_currentFrameIndex)+CrumpleRules.Behind-Lead};lock(queue)if(queue.Count<400)queue.Add(k);}
  // The car is gone (its number may be used again at once): its dents go with it.
  public static void Released(ushort vehicle){RaceEngine.Forgot(vehicle); /* (v17: and the line that told of its damage) */if(!any&&!sooty&&queue.Count==0)return;CrumpleBody b=bodies[vehicle];if(b!=null)b.Gone=true;lock(queue){queue.RemoveAll(k=>k.Car==vehicle);if(b!=null||burnt[vehicle]>0f)queue.Add(new Knock{Car=vehicle,Speed=-1f});}} // (its soot too)
  // How far a side has folded (m): 0 front, 1 rear, 2 left, 3 right, 4 roof. Always the fold at 1x (CrumpleRules.Tally
  // of what the hits were worth), never what the "Dent depth" slider draws, and whether or not dents are shown: the
  // engine starts a car's own tally from it (EngineCar.Crush, kept by the same rule), kit parts come off by it and the
  // headlights go out by it, so the three agree. (It follows the engine's own tally by the 30 frames a dent waits.)
  public static float Level(ushort car,int zone){CrumpleBody b=bodies[car];return b==null||b.Gone?0f:b.Fold[zone];}
  // How far the dents have moved the body at p (on the car: x right, y up, z forward) as it is drawn now - nothing for
  // a car drawn with its model's own mesh. What is bolted on there rides with the panel. (Unity thread)
  internal static Vector3 Shift(ushort car,ushort prefab,Vector3 p){CrumpleBody b=bodies[car];if(b==null||!On||b.Gone||b.Prefab!=prefab||b.Fitted<=0)return Vector3.zero;CrumpleBody.Piece[] ps=b.Pieces;CrumpleBody.Piece q=ps!=null&&ps.Length>0?ps[0]:null;
   BodyShape s=q!=null&&(object)q.Mine!=null?q.Shape:null;return s==null?Vector3.zero:s.Shift(p,b.Dents,Math.Min(b.Fitted,b.Dents.Count),b.Lo,b.Hi);}
  // A hit on that side told and not yet taken: Level does not know of it for the 30 frames the picture is behind.
  internal static bool Coming(ushort car,int zone){lock(queue)foreach(Knock k in queue)if(k.Car==car&&k.Sparks==0 /* (not a scrape: the probe's own, told a statement earlier) */&&k.Speed>CrumpleRules.Free&&CrumpleRules.Zone(k.N)==zone)return true;return false;}
  // The number of the fit the car is drawn with now (0: its model's own mesh - Shift is nothing). It changes whenever
  // Shift's answers may: what rides on the panels works its place out once a fit, not every frame. (Unity thread)
  internal static int Stamp(ushort car,ushort prefab){CrumpleBody b=bodies[car];if(b==null||!On||b.Gone||b.Prefab!=prefab||b.Fitted<=0)return 0;CrumpleBody.Piece[] ps=b.Pieces;CrumpleBody.Piece q=ps!=null&&ps.Length>0?ps[0]:null;
   return q!=null&&(object)q.Mine!=null&&q.Shape!=null?b.Stamp:0;}
  // v17 a car on fire gets sootier (more: 0-1 of the way to burnt out; model: the vehicle's m_infoIndex). It stays so
  // until the vehicle is gone. (Unity thread)
  internal static void Scorch(ushort car,ushort model,float more){if(car==0||!(more>0f))return;float has=burnt[car];if(!(has>0f))soots++;else if(burntAs[car]!=model)has=0f; /* (another car had the number) */burntAs[car]=model;burnt[car]=Math.Min(1f,has+more);sooty=true;}
  internal static float Burnt(ushort car,ushort model){return On&&burntAs[car]==model?burnt[car]:0f;} // (what is bolted on is as sooty as the car: RacerKits)
  // v17 the cars with an end folded far enough to steam or to drag on the road (Unity thread; RaceFx.Dents).
  internal static void Crushed(List<ushort> into){into.Clear();if(!On)return;foreach(CrumpleBody b in live)if(!b.Gone&&(b.Fold[0]>CrumpleRules.SteamFrom||b.Fold[1]>CrumpleRules.DragFrom))into.Add(b.Car);}

  // ---- drawing (Unity thread) ----
  public static void DrawBefore(VehicleInfo info,InstanceID id,Vehicle.Flags flags,ref Vector4 lightState,ref Color color,out CrumpleBody __state){__state=null;if(!On||!any&&!sooty)return;
   if(open!=null)try{Back(open,null);}catch(Exception){open=null;} // (a draw that threw: its model gets its mesh and its distance back before anything else is drawn)
   ushort car=id.Vehicle;if(car==0||info==null)return;
   // v17 a car that has burnt: sooty paint, on the near model and the far one (the game hands this colour to both) -
   // not in an info view, where the colour says something else
   if(sooty){try{float k=burnt[car];if(k>0f&&burntAs[car]==(ushort)info.m_prefabDataIndex&&InfoManager.instance.CurrentMode==InfoManager.InfoMode.None)color=CrumpleRules.Soot(color,k);}catch(Exception){sooty=false;}}
   CrumpleBody b=bodies[car];if(b==null||b.Gone||info.m_prefabDataIndex!=b.Prefab)return;
   // a folded nose: the headlights flicker, then go out - near or far (the game's far model shows its lights too). A
   // trailer coupled back to front: the game swaps the two ends' lights after this.
   float nose=b.Fold[0];if(nose>.2f){float lamp=CrumpleRules.Lamp(nose,SimulationManager.instance.m_simulationTimer,car); /* (the game's own clock: still while paused) */if((flags&Vehicle.Flags.Inverted)!=0)lightState.y*=lamp;else lightState.x*=lamp;}
   // v17 a folded tail: its tail and brake lights the same (the game's light state: x headlights, y tail and brake
   // lights, z and w the left and right blinkers - CarAI.SimulationStep writes them so)
   float tail=b.Fold[1];if(tail>.2f){float lamp=CrumpleRules.Lamp(tail,SimulationManager.instance.m_simulationTimer,car+3);if((flags&Vehicle.Flags.Inverted)!=0)lightState.x*=lamp;else lightState.y*=lamp;}
   if(b.Pieces==null)return;
   try{if(open!=null)Back(open,null);open=b;Swap(b,info,true);Raise(b,info);__state=b;}
   catch(Exception ex){b.Bad=true;if(errors++<3)Debug.LogError("[RaceLab] Dents, drawing "+info.name+": "+ex);try{Bare(b);}catch(Exception){b.Pieces=null;if(open==b)open=null;}} // (whatever went wrong here, the game's own drawing goes on)
  }
  public static void DrawAfter(VehicleInfo info,CrumpleBody __state){if(__state==null)return;try{Back(__state,info);}catch(Exception){}} // (not put back: the next frame does it - Update)
  static void Back(CrumpleBody b,VehicleInfo info){if(info==null)info=PrefabCollection<VehicleInfo>.GetPrefab(b.Prefab);if(info!=null){Lower(b,info);if(b.Pieces!=null)Swap(b,info,false);}if(open==b)open=null;}
  // v17 a dented car stays on its full model further out than the game shows its kind in full (CrumpleRules.Reach):
  // the model's full-detail distance is raised for this one car's draw and put back straight after it, with its mesh
  // (Back: after the draw, and from Update when a draw threw) - so only cars with dent meshes, 36 at most, are drawn
  // so. Put back only if it is still what was set here: the game sets it anew when the detail option changes.
  static void Raise(CrumpleBody b,VehicleInfo info){if(b.Fitted<=0||b.LodSet>0f)return;float has=info.m_lodRenderDistance,want=CrumpleRules.Reach(has);if(want>has){b.LodWas=has;b.LodSet=want;info.m_lodRenderDistance=want;}}
  static void Lower(CrumpleBody b,VehicleInfo info){if(b.LodSet>0f){if(info.m_lodRenderDistance==b.LodSet)info.m_lodRenderDistance=b.LodWas;b.LodSet=0f;}}
  static void Swap(CrumpleBody b,VehicleInfo info,bool mine){for(int i=0;i<b.Pieces.Length;i++){CrumpleBody.Piece p=b.Pieces[i];if(p==null||(object)p.Mine==null)continue;VehicleInfoBase holds=Holder(info,i);if(holds==null)continue;Mesh from=mine?p.Orig:p.Mine,to=mine?p.Mine:p.Orig;if((object)holds.m_mesh==(object)from)holds.m_mesh=to;}}
  static VehicleInfoBase Holder(VehicleInfo info,int i){if(i==0)return info;return info.m_subMeshes!=null&&i-1<info.m_subMeshes.Length&&info.m_subMeshes[i-1]!=null?info.m_subMeshes[i-1].m_subInfo:null;}
  // Near enough for the car to be drawn in full: within the distance a dented car is (CrumpleRules.Reach: 320 m, or
  // its model's own full-detail distance if that is more - it goes by the model's size and the Level of detail
  // option; 30 m more for the way it covers before it is drawn there). Further off the game shows its plain far model,
  // and a dented mesh made for it would never be seen.
  static bool Close(VehicleInfo info,float sqr){if(info==null)return false;float d=Math.Min(Far-60f,CrumpleRules.Reach(info.m_lodRenderDistance)+30f);if(!(d>=120f))d=120f;return sqr<=d*d;}

  // ---- every frame (Unity thread, CrumpleShop) ----
  internal static void Update(Vector3 eye){if(open!=null)try{Back(open,null);}catch(Exception){open=null;} // (a draw that threw: the model gets its own mesh back)
   Harvest();due.Clear();
   // switched off: every car is drawn with its model's own mesh again at once. The dents are kept, the hits still on
   // their way in too (the engine has counted them), so all of it is back when it is switched on again; only cars that
   // are gone are forgotten.
   if(!On){if(live.Count==0&&queue.Count==0)return;lock(queue){due.AddRange(queue);queue.Clear();}
    foreach(Knock k in due){try{if(k.Speed<0f)Forget(k.Car);else Take(k);}catch(Exception){}}foreach(CrumpleBody b in live)if(b.Pieces!=null)Bare(b);Shown=0;Cars=live.Count;return;}
   uint now=SimulationManager.instance.m_referenceFrameIndex;wait.Clear(); // (the clock the game draws vehicles by: it runs up to 14 frames ahead of the simulation when that cannot keep up)
   lock(queue)for(int i=0;i<queue.Count;i++){Knock k=queue[i];if(k.Speed>=0f&&(int)(k.Frame-now)>0){if(!k.Warmed&&k.Speed>CrumpleRules.Free&&wait.Count<4){k.Warmed=true;queue[i]=k;wait.Add(k);}continue;} /* (a scrape that only sparks needs no mesh) */due.Add(k);queue.RemoveAt(i--);}
   foreach(Knock k in wait)Ready(k,eye);
   try{Ahead(eye);}catch(Exception ex){if(errors++<3)Debug.LogError("[RaceLab] Dents, reading the racers' models ahead: "+ex);}
   foreach(Knock k in due){try{if(k.Speed<0f)Forget(k.Car);else Take(k);}catch(Exception ex){if(errors++<3)Debug.LogError("[RaceLab] Dents, a hit on vehicle "+k.Car+": "+ex);}}
   if(live.Count==0)return;Vehicle[] vs=VehicleManager.instance.m_vehicles.m_buffer;int budget=2,shown=0,have=0;CrumpleBody last=null;float lastAt=-2f;foreach(CrumpleBody x in live)if(x.Pieces!=null)have++; // (have: cars with meshes of their own - at most MaxShown)
   for(int i=live.Count-1;i>=0;i--){CrumpleBody b=live[i];ref Vehicle v=ref vs[b.Car];if(b.Gone||(v.m_flags&Vehicle.Flags.Created)==0||v.m_infoIndex!=b.Prefab){if(b.Pieces!=null)have--;Forget(b.Car);continue;}
    float far=(v.GetLastFramePosition()-eye).sqrMagnitude;if(b.Pieces!=null){if(far>Far*Far){Bare(b);have--;continue;}shown++;}
    if(b.Bad||budget<=0)continue;bool had=b.Pieces!=null;
    try{if(b.Job!=null){if(b.Job.Done){budget--;Fit(b);}}else if(working<2&&(b.Redo||b.Pressed<b.Dents.Count)){VehicleInfo info=v.Info;if(Close(info,far)&&(had||!Dividing(info))){
      if(!had&&have>=MaxShown){if(lastAt<-1f||last!=null&&last.Pieces==null)last=Furthest(vs,eye,out lastAt); /* (looked for once a frame - again if this loop has bared that one itself since) */if(last!=null&&last!=b&&lastAt>far*2.25f){Bare(last);have--;last=null;lastAt=-2f;}} // every mesh is out: the furthest car gives its up to one half as near again
      if(had||have<MaxShown){budget--;Press(b,info);if(!had&&b.Pieces!=null)have++;}}}}
    catch(Exception ex){if(had){have--;shown--;}Bare(b);b.Bad=true;if(errors++<3)Debug.LogError("[RaceLab] Dents on "+(v.Info!=null?v.Info.name:"?")+": "+ex);}}
   Shown=shown;Cars=live.Count;}
  // A hit onto the car's list. How far the side has folded: every hit counts (CrumpleRules.Tally, as in the engine).
  // What is drawn: one crash is felt over several steps - the same spot again at once only counts for more when it is
  // harder; a side is pressed in up to its limit; a car with all the dents it can have gets its dents deepened.
  static void Take(Knock k){ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[k.Car];if((v.m_flags&Vehicle.Flags.Created)==0||v.m_infoIndex!=k.Prefab||v.Info==null||(v.Info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)return;
   if(k.Sparks>0&&On&&Scraped.Count<32)Scraped.Add(new Burst{Car=k.Car,At=k.P,In=k.N,Count=k.Sparks});if(k.Speed<=CrumpleRules.Free)return; // v17 a scrape: its sparks fly now; only now and then is it a dent too
   CrumpleBody b=bodies[k.Car];if(b!=null&&(b.Prefab!=k.Prefab||b.Gone)){Forget(k.Car);b=null;}
   if(b==null){if(live.Count>=MaxCars&&!Evict())return;b=new CrumpleBody{Car=k.Car,Prefab=k.Prefab};bodies[k.Car]=b;live.Add(b);any=true;}
   int zone=CrumpleRules.Zone(k.N);CrumpleRules.Tally(b.Fold,b.FoldD,b.FoldAt,zone,CrumpleRules.Depth(k.Speed,1f),k.Frame);
   float depth=CrumpleRules.Depth(k.Speed,Strength),fresh=depth;int gap=(int)(k.Frame-b.LastFrame);
   if(b.LastDepth>0f&&gap<14&&gap>-14&&(k.P-b.LastP).sqrMagnitude<.36f){fresh=depth-b.LastDepth;if(gap>0)b.LastFrame=k.Frame;} /* (the same crash still: it lasts as long as the knocks keep coming) */
   fresh=CrumpleRules.More(b.Zone[zone],fresh,zone);if(fresh<.008f)return;float seed=(k.Car*37+b.Dents.Count*101)%628*.01f;
   if(b.Dents.Count<MaxDents)b.Dents.Add(new Dent{P=k.P,N=k.N,D=fresh,Seed=seed});else{fresh=CrumpleRules.Merge(b.Dents,k.P,k.N,fresh,seed);if(fresh<=0f)return;b.Redo=true;}
   b.Zone[zone]+=fresh;b.LastP=k.P;b.LastDepth=depth;b.LastFrame=k.Frame;
   int chips=On?CrumpleRules.Glass(zone,fresh):0;if(chips>0&&Glass.Count<16)Glass.Add(new Burst{Car=k.Car,At=k.P,In=k.N,Count=chips});} // v17: a door or the roof pushed in breaks glass
  // The list of damaged cars is full: one that is drawn with its model's own mesh and that the engine doesn't drive
  // gives up its dents (the one damaged longest ago) - a new crash near the camera is worth more than an old one far off.
  static CrumpleBody Furthest(Vehicle[] vs,Vector3 eye,out float sqr){CrumpleBody worst=null;sqr=-1f;foreach(CrumpleBody x in live){if(x.Pieces==null||x.Gone)continue;float d=(vs[x.Car].GetLastFramePosition()-eye).sqrMagnitude;if(d>sqr){sqr=d;worst=x;}}return worst;}
  static bool Evict(){for(int i=0;i<live.Count;i++){CrumpleBody b=live[i];if(b.Pieces==null&&b.Job==null&&!RaceEngine.Drives(b.Car)){Drop(b.Car);return true;}}return false;}
  // A model's mesh into plain arrays (null: it can't be read - a mod that frees its models' memory; said once a model).
  static CrumpleBody.Raw Read(Mesh m,VehicleInfoBase holds){if(unreadable.Contains(m))return null;
   if(!m.isReadable||m.vertexCount<=0){unreadable.Add(m);Unreadable++;Debug.Log("[RaceLab] Dents: the model "+holds.name+" can't be read, so it won't show dents");return null;}
   int[][] tri=new int[m.subMeshCount][];for(int q=0;q<tri.Length;q++)tri[q]=m.GetTriangles(q);return new CrumpleBody.Raw{V=m.vertices,N=m.normals,T=m.tangents,UV=m.uv,C=m.colors32,Tri=tri,Tyres=holds.m_generatedInfo!=null?holds.m_generatedInfo.m_tyres:null};}
  // A divided model is kept for the next car of its kind (40 at most: one makes room for the next - one that no car
  // racing or chasing has, if there is such a one).
  static void Keep(Mesh m,BodyShape s){if(shapes.ContainsKey(m)){shapes[m]=s;return;}if(shapes.Count>=MaxShapes){Mesh spare=Spare();if(spare==null)foreach(Mesh k in shapes.Keys){spare=k;break;}shapes.Remove(spare);}shapes[m]=s;}
  static Mesh Spare(){foreach(Mesh k in shapes.Keys)if(!wanted.Contains(k))return k;return null;}
  // A hit that is waiting for the picture to catch up (30 frames): if its car is near enough to show the dent, its
  // model is read and divided now, on another thread - the slow part, 10-300 ms the first time a model is hit - so that
  // only the quick pressing is left when the dent is due, and it shows with the crash, not after it.
  static void Ready(Knock k,Vector3 eye){
   try{CrumpleBody b=bodies[k.Car];if(b!=null&&(b.Pieces!=null||b.Bad))return;ref Vehicle v=ref VehicleManager.instance.m_vehicles.m_buffer[k.Car];if((v.m_flags&Vehicle.Flags.Created)==0||v.m_infoIndex!=k.Prefab)return;
    VehicleInfo info=v.Info;if(info==null||(info.m_vehicleType&VehicleInfo.VehicleType.Car)==0||!Close(info,(v.GetLastFramePosition()-eye).sqrMagnitude))return;Begin(info,3);}
   catch(Exception ex){if(errors++<3)Debug.LogError("[RaceLab] Dents, reading a model ahead of its dent: "+ex);}}
  // A model's meshes that aren't divided yet are read and handed to another thread to divide (`most` of them now, three
  // at work at a time). How many were begun.
  static int Begin(VehicleInfo info,int most){int n=1+(info.m_subMeshes!=null?info.m_subMeshes.Length:0),begun=0;
   for(int i=0;i<n&&begun<most&&warming.Count<3;i++){VehicleInfoBase holds=Holder(info,i);if(holds==null||holds.m_mesh==null)continue;Mesh m=holds.m_mesh;if(shapes.ContainsKey(m)||warming.ContainsKey(m))continue;
    CrumpleBody.Raw raw=Read(m,holds);if(raw==null)continue;Warm w=new Warm{Raw=raw};warming[m]=w;if(System.Threading.ThreadPool.QueueUserWorkItem(Divide,w))begun++;else warming.Remove(m);}
   return begun;}
  // v17 before any hit: the models of the cars that are racing or chasing (the ones the engine drives - not the city
  // cars it has taken on for a while) are divided while nothing is happening, so the first dent on one shows with its
  // crash. Every frame a slice of the vehicles is looked through (all of them in about two seconds) and at most one
  // model's mesh is read - reading is the part that can't leave this thread. Only for cars near enough to show a dent,
  // only into room that is free or held by a model no such car has any more, and never more than 32 models: a field
  // of more kinds than that waits for its hits (Ready).
  static void Ahead(Vector3 eye){Vehicle[] vs=VehicleManager.instance.m_vehicles.m_buffer;int most=Math.Min(vs.Length,65536);bool busy=warming.Count>=2;
   for(int i=0;i<512;i++){if(++scan>=most){scan=0;HashSet<Mesh> t=wanted;wanted=seeing;seeing=t;seeing.Clear();continue;}ushort car=(ushort)scan;if(!RaceEngine.Drives(car)||RaceEngine.IsCivil(car))continue;
    ref Vehicle v=ref vs[car];if((v.m_flags&Vehicle.Flags.Created)==0)continue;VehicleInfo info=v.Info;if(info==null||(info.m_vehicleType&VehicleInfo.VehicleType.Car)==0)continue;
    int n=1+(info.m_subMeshes!=null?info.m_subMeshes.Length:0);for(int q=0;q<n;q++){VehicleInfoBase holds=Holder(info,q);if(holds!=null&&holds.m_mesh!=null&&seeing.Count<64)seeing.Add(holds.m_mesh);}
    if(busy||!Close(info,(v.GetLastFramePosition()-eye).sqrMagnitude))continue;
    if(shapes.Count+warming.Count>=MaxShapes-8){if(wanted.Count>MaxShapes-8||!Missing(info))continue;Mesh spare=Spare();if(spare==null)continue;shapes.Remove(spare);}
    if(Begin(info,1)>0)busy=true;}}
  // (one of the model's meshes is neither divided nor being divided nor known as unreadable)
  // (one of the model's meshes is being divided this moment - Ready, Ahead: a frame or two more; it takes none of the frame's budget)
  static bool Dividing(VehicleInfo info){int n=1+(info.m_subMeshes!=null?info.m_subMeshes.Length:0);for(int i=0;i<n;i++){VehicleInfoBase holds=Holder(info,i);if(holds!=null&&holds.m_mesh!=null&&warming.ContainsKey(holds.m_mesh))return true;}return false;}
  static bool Missing(VehicleInfo info){int n=1+(info.m_subMeshes!=null?info.m_subMeshes.Length:0);for(int i=0;i<n;i++){VehicleInfoBase holds=Holder(info,i);if(holds==null||holds.m_mesh==null)continue;Mesh m=holds.m_mesh;if(!shapes.ContainsKey(m)&&!warming.ContainsKey(m)&&!unreadable.Contains(m)&&m.isReadable&&m.vertexCount>0)return true;}return false;}
  // (another thread: arrays only)
  static void Divide(object state){Warm w=(Warm)state;try{CrumpleBody.Raw r=w.Raw;w.Shape=BodyShape.Make(r.V,r.N,r.T,r.UV,r.C,r.Tri,r.Tyres,Edge,BodyShape.Room(r.V.Length));}catch(Exception ex){w.Error=ex;}finally{w.Done=true;}}
  // The models divided ahead since the last frame, kept. One that couldn't be divided won't show dents (said once).
  static void Harvest(){if(warming.Count==0)return;warmed.Clear();foreach(KeyValuePair<Mesh,Warm> p in warming)if(p.Value.Done)warmed.Add(p.Key);
   foreach(Mesh m in warmed){Warm w=warming[m];warming.Remove(m);if(w.Shape!=null&&w.Error==null)Keep(m,w.Shape);else if(unreadable.Add(m)){Unreadable++;Debug.Log("[RaceLab] Dents: a model couldn't be divided, so it won't show dents: "+w.Error);}}}
  // The next dents of a car: its model's mesh read here (once per model, if Ready hasn't already), the dividing and
  // pressing done on another thread (a crash mustn't make the game stutter), the result put into its meshes here
  // again (Fit).
  static int working;
  static void Press(CrumpleBody b,VehicleInfo info){if(info==null)return;
   if(b.Pieces==null){int n=1+(info.m_subMeshes!=null?info.m_subMeshes.Length:0);
    if(Dividing(info))return;
    CrumpleBody.Piece[] ps=new CrumpleBody.Piece[n];bool got=false;b.Shell=b.Want!=null&&b.Want.M!=null?b.Want:null;
    for(int i=0;i<n;i++){VehicleInfoBase holds=Holder(info,i);if(holds==null||holds.m_mesh==null)continue;Mesh m=holds.m_mesh;CrumpleBody.Piece p=new CrumpleBody.Piece{Orig=m};
     if(i==0&&b.Shell!=null){ShellMesh s=b.Shell.M;p.From=b.Shell;p.Shape=b.Shell.Dent;if(p.Shape==null)p.Raw=new CrumpleBody.Raw{V=s.V,N=s.N,T=s.T,UV=s.UV,C=s.C,Tri=s.Tri,Tyres=b.Shell.Tyres};ps[i]=p;got=true;continue;}
     if(!shapes.TryGetValue(m,out p.Shape)||p.Shape==null){p.Shape=null;p.Raw=Read(m,holds);if(p.Raw==null)continue;}
     ps[i]=p;got=true;}
    if(!got){b.Bad=true;return;}b.Pieces=ps;b.Pressed=b.Fitted=0;b.Redo=false;}
   // dents that were merged: every dent pressed again from the model's own shape (no work is under way on this car
   // here, so nobody else has these arrays; the mesh it is drawn with stays as it is until the new one is ready)
   if(b.Redo){b.Redo=false;b.Pressed=0;foreach(CrumpleBody.Piece p in b.Pieces)if(p!=null)p.Moved=p.Normals=p.At=null;}
   CrumpleBody.Work w=new CrumpleBody.Work{Pieces=b.Pieces,From=b.Pressed,To=b.Dents.Count,Dents=b.Dents.GetRange(b.Pressed,b.Dents.Count-b.Pressed).ToArray()};b.Job=w;System.Threading.Interlocked.Increment(ref working);
   if(!System.Threading.ThreadPool.QueueUserWorkItem(Bend,w)){System.Threading.Interlocked.Decrement(ref working);b.Job=null;}}
  // (another thread: arrays only)
  static void Bend(object state){CrumpleBody.Work w=(CrumpleBody.Work)state;
   try{BodyShape[] all=new BodyShape[w.Pieces.Length];
    for(int k=0;k<all.Length;k++){CrumpleBody.Piece p=w.Pieces[k];if(p==null)continue;
     if(p.Shape==null){CrumpleBody.Raw r=p.Raw;p.Shape=BodyShape.Make(r.V,r.N,r.T,r.UV,r.C,r.Tri,r.Tyres,Edge,BodyShape.Room(r.V.Length));}
     if(p.Moved==null){p.Moved=new Vector3[p.Shape.V.Length];p.Normals=(Vector3[])p.Shape.N.Clone();p.At=(Vector3[])p.Shape.V.Clone();}all[k]=p.Shape;}
    float lo=1e6f,hi=-1e6f;foreach(BodyShape s in all)if(s!=null&&s.Min.y<=s.Max.y){lo=Math.Min(lo,s.Min.y);hi=Math.Max(hi,s.Max.y);}w.Lo=lo;w.Hi=hi;
    for(int i=0;i<w.Dents.Length;i++)w.Dents[i]=BodyShape.Land(w.Dents[i],all); // each dent onto the bodywork (Fit keeps where it landed)
    foreach(CrumpleBody.Piece p in w.Pieces){if(p==null)continue;foreach(Dent d in w.Dents)p.Shape.Press(d,p.Moved,p.Normals,lo,hi);for(int i=0;i<p.At.Length;i++)p.At[i]=p.Shape.V[i]+p.Moved[i];}}
   catch(Exception ex){w.Error=ex;}
   finally{System.Threading.Interlocked.Decrement(ref working);w.Done=true;}}
  static void Fit(CrumpleBody b){CrumpleBody.Work w=b.Job;b.Job=null;if(w.Error!=null)throw w.Error;
   foreach(CrumpleBody.Piece p in b.Pieces){if(p==null)continue;BodyShape s=p.Shape;if(p.Raw!=null){p.Raw=null;if(p.From!=null)p.From.Dent=s;else Keep(p.Orig,s);}
    if((object)p.Mine==null){Mesh m=new Mesh{name="RaceLab dents"};m.MarkDynamic();p.Mine=m;m.vertices=p.At;m.normals=p.Normals;if(s.T!=null)m.tangents=s.T;if(s.UV!=null)m.uv=s.UV;if(s.C!=null)m.colors32=s.C;m.subMeshCount=s.Tri.Length;for(int q=0;q<s.Tri.Length;q++)m.SetTriangles(s.Tri[q],q);m.RecalculateBounds();}
    else{p.Mine.vertices=p.At;p.Mine.normals=p.Normals;}}
   // where each dent landed on the bodywork: pressed again later (the car seen again after a while far off), it lands
   // there again (not after a merge: the list has changed under this work, and all of it is pressed again anyway)
   if(!b.Redo)for(int i=0;i<w.Dents.Length&&w.From+i<b.Dents.Count;i++){Dent d=b.Dents[w.From+i];d.P=w.Dents[i].P;b.Dents[w.From+i]=d;}
   b.Pressed=b.Fitted=w.To;b.Lo=w.Lo;b.Hi=w.Hi;if(++fits==0)fits=1;b.Stamp=fits;}
  static void Bare(CrumpleBody b){if(open==b)Back(b,null);if(b.Pieces!=null)foreach(CrumpleBody.Piece p in b.Pieces)if(p!=null&&p.Mine!=null)UnityEngine.Object.Destroy(p.Mine);b.Pieces=null;b.Pressed=b.Fitted=0;b.Job=null;if(b.Twin!=null){CrumpleBody t=b.Twin;b.Twin=null;Bare(t);}} // (work still under way is on arrays nobody uses any more)
  static void Drop(ushort car){CrumpleBody b=bodies[car];if(b==null)return;Bare(b);bodies[car]=null;live.Remove(b);any=live.Count>0;Cars=live.Count;}
  // The vehicle is gone: its dents and its soot (Drop alone: a car that only gives up its dents).
  static void Forget(ushort car){if(burnt[car]>0f){burnt[car]=0f;if(--soots<=0){soots=0;sooty=false;}}Drop(car);}
  // ---- v19 racer mode: a car that is not one of the game's vehicles keeps its dents itself (Unity thread) ----
  internal static CrumpleBody OwnNew(VehicleInfo info){return new CrumpleBody{Prefab=(ushort)info.m_prefabDataIndex};}
  // Hit at `at` (on the car: x right, y up, z forward), pushed `inward`, at a speed (m/s): it shows as soon as it is pressed.
  internal static void OwnHit(CrumpleBody b,Vector3 at,Vector3 inward,float speed){if(!On||speed<=CrumpleRules.Free||inward.sqrMagnitude<1e-4f)return;Vector3 n=inward.normalized;int zone=CrumpleRules.Zone(n);float fresh=CrumpleRules.More(b.Zone[zone],CrumpleRules.Depth(speed,Strength),zone);if(fresh<.008f)return;float seed=(b.Dents.Count*101)%628*.01f;
   if(b.Dents.Count<MaxDents)b.Dents.Add(new Dent{P=at,N=n,D=fresh,Seed=seed});else{fresh=CrumpleRules.Merge(b.Dents,at,n,fresh,seed);if(fresh<=0f)return;b.Redo=true;}b.Zone[zone]+=fresh;}
  // v34: the body it is to be drawn with (null: the model's own). A dented one keeps its old look until its dents are pressed into the new one.
  internal static void OwnShell(CrumpleBody b,CarShell.Shell s){if(b!=null)b.Want=s;}
  static void Twin(CrumpleBody b,VehicleInfo info){CrumpleBody t=b.Twin;if(t!=null&&t.Want!=b.Want){b.Twin=null;Bare(t);t=null;}if(t==null){t=b.Twin=new CrumpleBody{Prefab=b.Prefab,Want=b.Want};t.Dents.AddRange(b.Dents);}
   if(t.Job!=null){if(t.Job.Done)Fit(t);}else if(t.Pressed<t.Dents.Count&&working<2&&(t.Pieces!=null||!Dividing(info)))Press(t,info);if(t.Bad){b.Want=b.Shell;b.Twin=null;Bare(t);return;}if(t.Job!=null||t.Fitted<=0||t.Pieces==null)return;
   foreach(CrumpleBody.Piece p in b.Pieces)if(p!=null&&p.Mine!=null)UnityEngine.Object.Destroy(p.Mine);b.Pieces=t.Pieces;b.Shell=t.Shell;b.Want=t.Want;b.Lo=t.Lo;b.Hi=t.Hi;b.Pressed=b.Fitted=Math.Min(t.Fitted,b.Dents.Count);b.Stamp=t.Stamp;b.Twin=null;t.Pieces=null;}
  internal static void OwnTick(CrumpleBody b,VehicleInfo info){if(!On||b.Bad)return;try{if(b.Want!=b.Shell&&b.Pieces!=null&&b.Fitted>0&&b.Job==null){Twin(b,info);if(b.Bad||b.Twin!=null&&b.Twin.Job!=null)return;}if(b.Job!=null){if(b.Job.Done)Fit(b);}else if(working<2&&(b.Redo||b.Pressed<b.Dents.Count)&&(b.Pieces!=null||!Dividing(info)))Press(b,info);}catch(Exception ex){Bare(b);b.Bad=true;if(errors++<3)Debug.LogError("[RaceLab] Dents on the racer's car: "+ex);}}
  internal static void OwnDraw(CrumpleBody b,VehicleInfo info,bool mine){if(On&&b.Pieces!=null&&b.Fitted>0)Swap(b,info,mine);}
  internal static void OwnEnd(CrumpleBody b){Bare(b);}
  // v22: Shift, Stamp and Level for such a car (what its owner bolted on and drew on it goes with its panels), and a city car's dents while they are drawn.
  internal static Vector3 OwnShift(CrumpleBody b,Vector3 p){BodyShape s=OwnStamp(b)==0?null:b.Pieces[0].Shape;return s==null?Vector3.zero:s.Shift(p,b.Dents,Math.Min(b.Fitted,b.Dents.Count),b.Lo,b.Hi);}
  internal static int OwnStamp(CrumpleBody b){return b==null||!On||b.Gone||b.Fitted<=0||b.Pieces==null||b.Pieces.Length==0||b.Pieces[0]==null||(object)b.Pieces[0].Mine==null||b.Pieces[0].Shape==null?0:Math.Max(1,b.Stamp);}
  internal static float OwnLevel(CrumpleBody b,int zone){return b==null?0f:b.Fold[zone];}
  internal static CrumpleBody BodyOf(ushort car,VehicleInfo v){CrumpleBody b=On?bodies[car]:null;return b==null||b.Gone||v==null||b.Prefab!=(ushort)v.m_prefabDataIndex?null:b;}
  internal static void Clear(){lock(queue)queue.Clear();foreach(CrumpleBody b in new List<CrumpleBody>(live))Drop(b.Car);live.Clear();shapes.Clear();warming.Clear();unreadable.Clear();any=false;Cars=Shown=Unreadable=0; // (another city: its models are counted afresh)
   wanted.Clear();seeing.Clear();scan=0;Glass.Clear();Scraped.Clear();Array.Clear(burnt,0,burnt.Length);soots=0;sooty=false;}
  // In words, for the race panel ("" whole).
  public static string Words(float[] crushed){string[] at={"nose","tail","left side","right side"};string bent="",folded="";for(int i=0;i<4;i++){if(crushed[i]>=.2f&&i<2||crushed[i]>=.14f&&i>=2)folded+=(folded.Length>0?", ":"")+at[i];else if(crushed[i]>=.04f)bent+=(bent.Length>0?", ":"")+at[i];}
   return (folded.Length>0?folded+" crumpled":"")+(folded.Length>0&&bent.Length>0?" · ":"")+(bent.Length>0?bent+" dented":"");}
 }
 // Presses the dents in as the cars near the camera take them.
 public sealed class CrumpleShop:MonoBehaviour {
  void Update(){if(!Street.Active)return;Camera cam=Camera.main;if(cam!=null)Crumple.Update(cam.transform.position);}
  void OnDestroy(){Crumple.Clear();}
 }
 // On a wreck's body in the crash physics (RoadCrash.CrashEffects): what it lands on and runs into dents it too - the
 // road under its wheels doesn't. A wreck tumbles: what counts is how fast the part that lands was moving into what it
 // met (the body's spin included), taken before each physics step - by the time a contact is told, the step has
 // already stopped it. It is asked on every step the body touches something, since a car rolling over stays on the
 // road all the way round: its roof comes down without ever having left it.
 // v17: this is also where the cars of a crash no racer was in are dented - the city's own accidents, a car ploughing
 // into a wreck. They are both wrecks by the time they touch, or become wrecks touching: each is dented where they
 // met, by how fast they closed, the lighter one more (CrumpleRules.Met) - from the body's very first step on (Prime).
 // And a wreck sliding along on its roof or its side throws sparks and has that panel ground in (Crumple.Scrape).
 public sealed class CrumpleProbe:MonoBehaviour {
  public ushort Car;Rigidbody body;Vector3 v0,w0,c0,p0;Quaternion r0=Quaternion.identity;bool roofed;readonly float[] last={-9f,-9f,-9f,-9f,-9f},ground={-9f,-9f,-9f,-9f,-9f};float scraped=-9f;
  void FixedUpdate(){if(body==null){body=GetComponent<Rigidbody>();if(body==null)return;}Note();}
  void Note(){v0=body.velocity;w0=body.angularVelocity;c0=body.worldCenterOfMass;p0=body.position;r0=body.rotation;}
  // The body has just been made and set moving (CrashEffects): how it goes into its first step - before this
  // component has been asked once. Two cars that became wrecks touching each other meet in that step.
  internal void Prime(Rigidbody b){if(b==null)return;body=b;Note();}
  void OnCollisionEnter(Collision c){Report(c);}
  void OnCollisionStay(Collision c){Report(c);}
  // How fast a point of the body was moving as the step began (crash physics units).
  internal Vector3 Before(Vector3 point){return v0+Vector3.Cross(w0,point-c0);}
  void Report(Collision c){
   try{if(!Crumple.On||body==null)return;ContactPoint[] ks=c.contacts;if(ks==null||ks.Length==0)return;Rigidbody ob=c.rigidbody;CrumpleProbe other=ob!=null?ob.GetComponent<CrumpleProbe>():null;
    Quaternion inv=Quaternion.Inverse(r0);float best=0f,slide=0f,now=Time.fixedTime;Vector3 bp=Vector3.zero,bn=Vector3.zero,sp=Vector3.zero,sn=Vector3.zero;
    foreach(ContactPoint k in ks){Vector3 vp=Before(k.point);if(other!=null)vp-=other.Before(k.point);else if(ob!=null)vp-=ob.GetPointVelocity(k.point);
     Vector3 p=inv*(k.point-p0),n=inv*k.normal;if(n.y>.6f&&p.y<.35f)continue; // (the road under its wheels)
     float into=-Vector3.Dot(vp,k.normal),along=(vp+k.normal*into).magnitude;if(along>slide){slide=along;sp=p;sn=n;} /* (into what it met, and along it - crash physics units) */
     if(into>best){best=into;bp=p;bn=n;}}
    // v17 sliding along on what it lies on: sparks every .15 s at the most, that side ground in once a second at the most
    slide=CrumpleRules.Met(slide,CrumpleRules.InCrash);if(slide>CrumpleRules.ScrapeFrom&&now-scraped>=.15f){scraped=now;int side=CrumpleRules.Zone(sn);bool dent=now-ground[side]>=1f;if(dent)ground[side]=now;Crumple.Scrape(Car,sp,sn,slide,dent);}
    if(best<=0f)return;int zone=CrumpleRules.Zone(bn);best=CrumpleRules.Met(best,CrumpleRules.InCrash,body.mass,ob!=null?ob.mass:0f); // (m/s; against another wreck the lighter of the two folds more, as between two cars in the engine)
    // the first time it comes to lie on its roof on the road, the car's weight comes down on it: a dent to see, however
    // slowly it went over (the engine's own rollovers have stamped theirs already)
    if(zone==CrumpleRules.Roof&&bn.y<0f&&ob==null&&!roofed){roofed=true;if(Crumple.Level(Car,CrumpleRules.Roof)<.1f&&!Crumple.Coming(Car,CrumpleRules.Roof))best=Math.Max(best,6f);}
    if(best<=CrumpleRules.Free||now-last[zone]<.5f)return;last[zone]=now;Crumple.Local(Car,bp,bn,Math.Min(best,20f));} // (one dent a side each half second: a landing is felt over several steps)
   catch(Exception){}}
 }
}
