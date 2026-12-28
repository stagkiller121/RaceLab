using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace CitiesStreetRacing {
 // v27: the hidden signs in the city: finding places for them, the ramps to them, what is seen, what they bring (the rules: RacerModeSignsRules.cs).
 public sealed partial class RmCity:IRmLand {
  internal readonly List<RmRoad> Ramps=new List<RmRoad>(); // what the mode itself has built: felt by every car like a road
  readonly RmNear looked_=new RmNear();readonly List<RmContact> met=new List<RmContact>();
  // Looking for places goes on while somebody drives, so it reads one new building's shape at a time and rests after it: some twelve frames, two
  // hundred after a big one. What the cars themselves need comes first and has its own count.
  int lookedCost=-1,lookedRest;
  bool IRmLand.Look(Vector3 at){int keep=budget,f=Time.frameCount;budget=f>=lookedRest?1:0;lookedCost=0;missed=false;try{Gather(looked_,at,Time.realtimeSinceStartup);if(lookedCost>0)lookedRest=f+12+Math.Min(lookedCost,9000)/50;return !missed;}finally{budget=keep;lookedCost=-1;}}
  bool IRmLand.Street(Vector3 at){int k;float t,lat;for(int i=0;i<looked_.Roads.Count;i++){RmRoad r=looked_.Roads[i];if(!r.Tunnel&&r.Find(at.x,at.z,out k,out t,out lat)&&Math.Abs(lat)<r.Half+.4f)return true;}return false;}
  float IRmLand.Top(Vector3 at){float y,g;return Ground(looked_,at,.5f,out y,out g)?y:float.NaN;}
  bool IRmLand.Clear(Vector3 c,float yaw,float w,float l,float y0,float y1){met.Clear();Still(looked_,new RmBox(c,yaw,w,l),y0,y1,met);return met.Count==0;}
  void RampsNear(Vector3 at,List<RmRoad> into){for(int i=0;i<Ramps.Count;i++){RmRoad r=Ramps[i];if(at.x>r.Lo.x-24f&&at.x<r.Hi.x+24f&&at.z>r.Lo.y-24f&&at.z<r.Hi.y+24f)into.Add(r);}}
 }
 public sealed partial class RacerMode {
  readonly List<RmSign> signs=new List<RmSign>();string signCity;int signCheck,signWait,signErrors,signTold=-1,signKeep;readonly int[] signTries=new int[3];Func<int> signAsk;Vector3 signWas;RmSign signNew;
  Mesh signMesh,signPost;readonly Dictionary<int,Mesh> rampMesh=new Dictionary<int,Mesh>();Material[] rampMats;static readonly Color SignTone=new Color(1f,.38f,.72f);const int FestSigns=4,SignMost=1400;
  void SignBad(string what,Exception ex){if(signErrors++<6)Debug.LogWarning("[RaceLab] Racer mode, hidden signs ("+what+"): "+ex);}
  int SignsGot(){int n=0;foreach(RmSign s in signs)if(s.Got)n++;return n;}
  static int SignsAll{get{return Career.Num("signs.all");}}
  void SignsKeep(){Career.Set(RmSigns.Key(caCity),RmSigns.Write(signs));CareerDirty=true;}
  void SignsRamps(){city.Ramps.Clear();foreach(RmSign s in signs)if(s.Ramp&&!s.Shut)city.Ramps.AddRange(RmSigns.Ramp(s.Foot,s.Yaw,s.High));}
  // Once a frame: this city's signs as they were kept, each looked at once (has it been built on?), then a place for one more, one try at a time.
  void SignsStep(){CareerCity();if(signCity!=caCity){signCity=caCity;signs.Clear();signs.AddRange(RmSigns.Read(Career.Get(RmSigns.Key(caCity))));signCheck=signWait=0;signTold=-1;Array.Clear(signTries,0,3);signAsk=null;SignsRamps();signWas=me.C.P;}
   if(phase!=Phase.Roam||graph==null||graph.P.Count<4||Time.frameCount%4!=0)return;IRmLand g=city;if(SignNear(g))return;
   if(signCheck<signs.Count){RmSign s=signs[signCheck];bool mine=s.Ramp&&!s.Shut;if(mine)city.Ramps.Clear(); /* (its own ramp doesn't stand in its way) */int k;try{k=RmSigns.Still(g,s);}finally{if(mine)SignsRamps();}if(k<0&&++signWait<150)return;signWait=0;if(k==0){if(s.Got){s.Shut=true;signCheck++;}else signs.RemoveAt(signCheck);SignsRamps();SignsKeep();}else signCheck++;return;}
   if(signAsk==null){int kind=RmSigns.Seek(signs,signTries,SignMost);if(kind<0){if(signKeep>0){signKeep=0;SignsKeep();}return;}signTries[kind]++;signWait=0;signAsk=kind==0?AskAlley():kind==1?AskJump():AskRoof();if(signAsk==null)return;}
   signNew=null;int got=signAsk();if(got<0&&++signWait<150)return;signAsk=null;if(got<=0||signNew==null)return;RmSign o=signNew;if(!RmSigns.Free(signs,o.P,o.Kind==RmSignKind.Alley?170f:230f)||(o.P-me.C.P).sqrMagnitude<110f*110f||Math.Abs(o.P.x)>8400f||Math.Abs(o.P.z)>8400f||Wet(o.P)||o.Ramp&&Wet(o.Foot))return;
   signs.Add(o);signCheck=signs.Count;if(o.Ramp)SignsRamps();if(++signKeep>=6||signs.Count>=RmSigns.Many){signKeep=0;SignsKeep();}}
  // Coming near one for the first time: now the trees and lamps there are known too. In the way: it goes, before anybody has seen it close, and another is hidden.
  bool SignNear(IRmLand g){for(int i=0;i<signs.Count;i++){RmSign s=signs[i];if(s.Seen||s.Got)continue;float d=(s.P-me.C.P).sqrMagnitude;if(d>120f*120f||d<60f*60f)continue;if(s.Ramp)city.Ramps.Clear();int k;try{k=RmSigns.Still(g,s);}finally{if(s.Ramp)SignsRamps();}if(k<0)return true;s.Seen=true;if(k==0){signs.RemoveAt(i);if(signCheck>i)signCheck--;signTold=-1;SignsRamps();SignsKeep();}return true;}return false;}
  static bool Wet(Vector3 p){return TerrainManager.instance.HasWater(new Vector2(p.x,p.z));}
  Func<int> AskAlley(){int n=rnd.Next(graph.P.Count);List<RmGraph.Edge> l=graph.Out[n];if(l.Count==0)return null;RmRoad r=city.Road(l[rnd.Next(l.Count)].Seg);if(r==null||!r.Ground||r.Tunnel||!r.Drive||r.C.Length<2)return null;int i=rnd.Next(r.C.Length-1);float t=.15f+.7f*(float)rnd.NextDouble();Vector3 m=Vector3.Lerp(r.C[i],r.C[i+1],t),d=r.C[i+1]-r.C[i];d.y=0f;if(d.sqrMagnitude<1f)return null;d.Normalize();Vector3 s=new Vector3(d.z,0f,-d.x)*(rnd.Next(2)==0?1f:-1f);bool strict=signTries[0]<SignMost*3/4;return ()=>RmSigns.Alley(city,m,s,r.Half,strict,out signNew);}
  // A street that ends here, or runs into another one: what lies straight on?
  Func<int> AskJump(){int n=rnd.Next(graph.P.Count);List<RmGraph.Edge> l=graph.Out[n];if(l.Count==0||l.Count>3)return null;RmGraph.Edge e=l[rnd.Next(l.Count)];RmRoad r=city.Road(e.Seg);if(r==null||!r.Ground||r.Tunnel||!r.Drive||e.Len<45f)return null;Vector3 p=graph.P[n],d;if((r.C[0]-p).sqrMagnitude<(r.C[r.C.Length-1]-p).sqrMagnitude)d=r.C[0]-r.C[1];else d=r.C[r.C.Length-1]-r.C[r.C.Length-2];d.y=0f;if(d.sqrMagnitude<.01f)return null;d.Normalize();float half=l.Count==1?1f:0f;
   foreach(RmGraph.Edge o in l){if(o.Seg==e.Seg)continue;Vector3 q=graph.P[o.To]-p;q.y=0f;if(Vector3.Dot(q.normalized,d)>.55f)return null;half=Math.Max(half,o.Half);}return ()=>RmSigns.Jump(city,p,d,half,out signNew);}
  // A low house near some street, from one of its four sides.
  Func<int> AskRoof(){Vector3 p=graph.P[rnd.Next(graph.P.Count)]+new Vector3((float)rnd.NextDouble()*120f-60f,0f,(float)rnd.NextDouble()*120f-60f);BuildingManager bm=BuildingManager.instance;int x=Mathf.Clamp((int)(p.x/64f+135f),0,269),z=Mathf.Clamp((int)(p.z/64f+135f),0,269);ushort id=bm.m_buildingGrid[z*270+x];int skip=rnd.Next(6),guard=0;while(id!=0&&skip-->0&&guard++<64){ushort next=bm.m_buildings.m_buffer[id].m_nextGridBuilding;if(next==0)break;id=next;}if(id==0)return null;
   ref Building b=ref bm.m_buildings.m_buffer[id];if((b.m_flags&(Building.Flags.Created|Building.Flags.Deleted|Building.Flags.Hidden|Building.Flags.Collapsed))!=Building.Flags.Created)return null;BuildingInfo i=b.Info;if(i==null||i.m_isFloating||i.m_size.y<3f||i.m_size.y>26f)return null;float off=Building.CalculateLocalMeshOffset(i,b.Length);Vector3 c=b.m_position+new Vector3(Mathf.Sin(b.m_angle),0f,-Mathf.Cos(b.m_angle))*off;float yaw=RmMath.Wrap(-b.m_angle+rnd.Next(4)*Mathf.PI*.5f);
   return ()=>{int k=RmSigns.Roof(city,c,yaw,out signNew);if(k!=1)return k;Vector3 from=signNew.Foot-new Vector3(Mathf.Sin(yaw),0f,Mathf.Cos(yaw))*22f,at;float y;if(!city.Snap(from,75f,Vector3.forward,out at,out y)||Math.Abs(at.y-from.y)>4f||!city.Sees(at+Vector3.up*1.2f,from+Vector3.up*1.2f)){signNew=null;return 0;}return 1;};}

  void SignsFrame(){if(!RmMore.On(Mo.Signs)){if(city.Ramps.Count>0)city.Ramps.Clear();signCity=null;return;}SignsStep();Vector3 was=signWas,now=me.C.P;signWas=now;if(phase!=Phase.Roam||Testing||!RmMath.Ok(now))return;
   for(int i=0;i<signs.Count;i++){RmSign s=signs[i];if(s.Got)continue;float x=s.P.x-now.x,z=s.P.z-now.z,d=x*x+z*z;if(d>80f*80f)continue;if(signTold!=i&&d<60f*60f){signTold=i;if(SignsAll<4)HudSay(s.Kind==RmSignKind.Alley?"A hidden sign is very near, off the street":s.Kind==RmSignKind.Jump?"A hidden sign hangs in the air here: take the ramp at speed":"A hidden sign stands on a roof here: take the ramp",0);}
    if(!RmSigns.Through(s,was,now))continue;SignGot(s);break;}}
  void SignGot(RmSign s){s.Got=true;Career.Add("signs.all",1);int all=SignsAll,n=SignsGot();Shop.Pay(RmSigns.Cash);RmRep.Gain(Career,RmSigns.Rep);cashDirty=true;sound.Gate();Popup("SIGN "+n+" OF "+signs.Count+"  +"+GarageBench.Money(RmSigns.Cash),2.6f,SignTone);RmLights.Flash(s.P+Vector3.up*1.5f,SignTone,FxTune.GatePower*1.5f,FxTune.GateRange,.35f);
   int had=RmSigns.Parts(all-1),now=RmSigns.Parts(all);if(now>had){RmStock.Unlock(now);RmUpgrade u=RmStock.Rare[now-1];CaTell("NEW PART: "+HudUpper(u.Name),HudGold,4.5f);HudSay("No shop has it. It is in your garage now, for every car of yours",0);}
   float up=RmSigns.Car(all);if(up>=0f)SignCar(up,all);SignsKeep();SaveShop();SaveCareer();Did(RmDeed.Found,1f,"sign");}
  void SignCar(float up,int seed){VehicleInfo[] all=AllCars();List<int> price=new List<int>();List<bool> taken=new List<bool>();foreach(VehicleInfo v in all){CarFacts f=v==null?null:CarBook.Of(v);price.Add(f==null||f.Bike?0:f.Price);taken.Add(v==null||Shop.AllCars||Shop.Owned.Contains(v.name));}int k=RmSigns.Pick(price,taken,up);if(k<0){int cash=5000+Mathf.RoundToInt(20000f*up);Shop.Pay(cash);CaTell("A CAR'S WORTH OF CASH: "+GarageBench.Money(cash),HudGold,4.5f);return;}
   System.Random r=new System.Random(seed*7919);RmBuild b=RmTune.Rival(r,2.2f+.7f*up,.9f);b.Painted=true;b.Hue=.9f;b.Sat=.75f;b.Val=.95f;b.Finish=RmFinish.Pearl;b.Hue2=.62f;GiveCar(all[k].name,b);CaTell("THE SIGNS BRING A CAR: "+HudUpper(CarLine(all[k])),HudGold,5f);CaWhisper("It is tuned already, and it stands with your other cars");}

  // ---- somebody knows where one is ----
  string SignHints{get{return "signs.hint."+caCity;}}
  static string SignId(RmSign s){return Mathf.RoundToInt(s.P.x).ToString(CultureInfo.InvariantCulture)+":"+Mathf.RoundToInt(s.P.z).ToString(CultureInfo.InvariantCulture);}
  bool SignKnown(RmSign s){return Array.IndexOf(Career.Get(SignHints).Split(','),SignId(s))>=0;}
  static Vector3 SignRing(RmSign s){System.Random r=new System.Random(Mathf.RoundToInt(s.P.x)*31+Mathf.RoundToInt(s.P.z));double a=r.NextDouble()*Math.PI*2;float d=RmSigns.Ring*(.2f+.6f*(float)r.NextDouble());return s.P+new Vector3((float)Math.Sin(a)*d,0f,(float)Math.Cos(a)*d);}
  RmSign SignUnknown(){RmSign b=null;float bd=1e18f;foreach(RmSign s in signs){if(s.Got||SignKnown(s))continue;float d=(s.P-me.C.P).sqrMagnitude;if(d<bd){bd=d;b=s;}}return b;}
  void SignAsk(){RmSign s=SignUnknown();if(s==null||!Shop.Spend(RmSigns.Asked))return;string h=Career.Get(SignHints);if(h.Length>600)h="";Career.Set(SignHints,(h.Length>0?h+",":"")+SignId(s));cashDirty=true;SaveShop();FestKeep();}
  void SignRow(List<RmItem> l){if(!RmMore.On(Mo.Signs))return;l.Add(RmItem.Do(Ic.Star,"Hidden signs",()=>FestGo(FestSigns),"Small signs on roofs, in alleys and past jumps. They bring parts no shop has, and cars."));l[l.Count-1].Sub=SignsGot()+" of "+signs.Count+" found in this city";}
  void SignRows(List<RmItem> l){int all=SignsAll,next=RmSigns.Next(all);int[] k={0,0,0},g={0,0,0};foreach(RmSign s in signs){k[(int)s.Kind]++;if(s.Got)g[(int)s.Kind]++;}
   l.Add(RmItem.Text("Pink signs are hidden all over this city: in alleys, on roofs, and in the air behind wooden ramps. Drive through one to take it. The ramps stand where a street ends and next to low houses. You have found "+SignsGot()+" of "+signs.Count+" here"+(signs.Count<RmSigns.Many&&signAsk!=null?" (more are still being hidden)":"")+", and "+all+" in all cities. The next reward comes at "+next+"."));
   for(int i=0;i<3;i++){if(k[i]==0)continue;RmItem r=RmItem.Do(i==0?Ic.Home:i==1?Ic.Up:Ic.Flag,i==0?"In alleys":i==1?"Past jumps":"On roofs",null);r.Side=g[i]+" of "+k[i];l.Add(r);}
   RmItem ask=RmItem.Do(Ic.People,"Ask around",()=>guiTodo=()=>{SignAsk();FestAgain();},"Somebody has seen one near you. The city map shows roughly where.",()=>(Shop.Free||Shop.Cash>=RmSigns.Asked)&&SignUnknown()!=null);ask.Side=GarageBench.Money(-RmSigns.Asked);l.Add(ask);
   foreach(RmSign s in signs){if(s.Got||!SignKnown(s))continue;Vector3 to=SignRing(s);RmItem r=RmItem.Do(Ic.Pin,"One "+RmSigns.Where[(int)s.Kind]+", in "+PlaceName(to),()=>guiTodo=()=>{ShutMenu();aim=pin=new RmEvent{Name="A hidden sign",Start=to,Kind=RmKind.Dash};},"Lights up the way there. Then look around: it is within about "+(int)RmSigns.Ring+" meters.",()=>phase==Phase.Roam);l.Add(r);}
   l.Add(RmItem.Heading("What they bring"));for(int i=0;i<RmStock.Rare.Length;i++){RmUpgrade u=RmStock.Rare[i];bool has=all>=RmSigns.PartAt[i];RmItem r=RmItem.Do(has?Ic.Check:Ic.Lock,u.Name,null,"For every car of yours. Put it on at home or in a race garage.");r.Sub=RmTune.Names[(int)u.Slot]+": "+u.Does;r.Side=has?"Yours":RmSigns.PartAt[i]+" signs";if(has)r.Tint=HudGold;l.Add(r);}
   for(int i=0;i<RmSigns.CarAt.Length;i++){bool has=all>=RmSigns.CarAt[i];RmItem r=RmItem.Do(has?Ic.Check:Ic.Car,i==0?"A tuned car":i==1?"A better one":"One of the best there are",null,"One you don't have yet, with race parts in it.");r.Side=has?"Yours":RmSigns.CarAt[i]+" signs";if(has)r.Tint=HudGold;l.Add(r);}}

  // ---- what is seen ----
  void SignsDraw(RenderManager.CameraInfo info){if(!RmMore.On(Mo.Signs)||garage||signCity==null)return;Vector3 eye=info.m_position;float t=RaceFx.Clock,lit=Mathf.Lerp(.75f,1.05f,FxShaders.Day);
   foreach(RmSign s in signs){float d=(s.P-eye).sqrMagnitude;if(s.Ramp&&!s.Shut&&d<650f*650f)RampDraw(s);if(s.Got||phase!=Phase.Roam||d>260f*260f)continue;if(signMesh==null){signMesh=FxDraw.Own(FxShape.HiddenSign(),"RaceLab hidden sign");signPost=FxDraw.Own(FxShape.SignPost(),"RaceLab sign post");}
    float a=Mathf.Clamp01((260f-Mathf.Sqrt(d))/50f);bool air=s.Kind==RmSignKind.Jump;Vector3 p=s.P+Vector3.up*(air?.95f+.1f*Mathf.Sin(t*2f):1.55f);Quaternion q=RmMath.Axis(Vector3.up,air?Mathf.Repeat(t*1.4f,Mathf.PI*2f):s.Yaw+.35f*Mathf.Sin(t*.9f));FxDraw.Put(signMesh,FxDraw.Cover,p,q,Vector3.one,SignTone,lit*1.15f,a);if(!air)FxDraw.Put(signPost,FxDraw.Cover,s.P,q,Vector3.one,new Color(.75f,.75f,.78f),lit,a);if(d<150f*150f)FxDraw.Halo(p,info.m_rotation,2.4f,SignTone,FxTune.HaloGlow*.6f,a*.4f);}}
  void RampDraw(RmSign s){int k=Mathf.RoundToInt(s.High*20f);Mesh m;if(!rampMesh.TryGetValue(k,out m)){m=RampShape(s.High).Make();m.name="RaceLab ramp";rampMesh[k]=m;}if(rampMats==null){Shader h=Shader.Find("Diffuse")??Shader.Find("Standard");rampMats=new[]{new Material(h){color=new Color(.62f,.47f,.3f)},new Material(h){color=new Color(.4f,.29f,.18f)},new Material(h){color=new Color(.9f,.36f,.62f)}};}Matrix4x4 at=Matrix4x4.TRS(s.Foot,RmMath.Axis(Vector3.up,s.Yaw),Vector3.one);for(int i=0;i<rampMats.Length;i++)Graphics.DrawMesh(m,at,rampMats[i],0,null,i);}
  // Boards on posts, 0 at its foot, going up along z. (sub 0: boards, 1: posts and beams, 2: the painted edge)
  static MeshMaker RampShape(float high){MeshMaker m=new MeshMaker(3);float len=high*RmSigns.Slope,W=RmSigns.Wide,a=Mathf.Atan2(high,len),along=Mathf.Sqrt(len*len+high*high);Quaternion q=RmMath.Axis(Vector3.right,-a),flat=RmMath.Axis(Vector3.up,0f);Vector3 up=q*Vector3.forward,n=q*Vector3.up;int boards=Mathf.Max(8,Mathf.RoundToInt(along/.55f));for(int i=0;i<boards;i++){float s=(i+.5f)*along/boards;m.Box(i>=boards-2?2:0,up*s-n*.05f,new Vector3(W+(i%3==0?.05f:0f),.045f,along/boards*.5f-.02f),q);}
   for(int k=-1;k<=1;k++){m.Box(1,up*(along*.5f)+Vector3.right*(k*(W-.25f))-n*.2f,new Vector3(.08f,.1f,along*.5f-.15f),q);for(float z=len*.35f;z<=len;z+=Mathf.Max(1.4f,len*.32f)){float h=high*z/len-.25f;if(h<.3f)continue;m.Box(1,new Vector3(k*(W-.25f),h*.5f,z-.12f),new Vector3(.09f,h*.5f,.09f),flat);}}
   m.Box(1,new Vector3(0f,high*.45f,len-.12f),new Vector3(W,.09f,.05f),flat);m.Box(1,new Vector3(0f,high*.45f,len-.2f),new Vector3(.07f,Mathf.Sqrt(W*W+high*high*.16f)*.95f,.04f),RmMath.Axis(Vector3.forward,Mathf.Atan2(W,high*.4f)));return m;}
  void SignsEnd(){if(city!=null)city.Ramps.Clear();signCity=null;signs.Clear();signAsk=null;if(signMesh!=null)Destroy(signMesh);if(signPost!=null)Destroy(signPost);signMesh=signPost=null;foreach(Mesh m in rampMesh.Values)if(m!=null)Destroy(m);rampMesh.Clear();if(rampMats!=null)foreach(Material m in rampMats)Destroy(m);rampMats=null;}

  // ================================================================== all of it
  partial void OnEnter_Signs(){signCity=null;signKeep=0;signErrors=0;}
  partial void OnLeave_Signs(){try{if(signKeep>0&&signCity==caCity)SignsKeep();}catch(Exception ex){SignBad("keeping",ex);}SignsEnd();}
  partial void OnFrame_Signs(float dt){if(me==null||city==null||signErrors>=6)return;try{SignsFrame();}catch(Exception ex){SignBad("each frame",ex);signAsk=null;}}
  partial void OnDraw_Signs(RenderManager.CameraInfo info){if(signErrors>=6)return;try{SignsDraw(info);}catch(Exception ex){SignBad("drawing",ex);}}
  partial void OnMap_Signs(){if(phase!=Phase.Roam||map==null||!RmMore.On(Mo.Signs))return;try{Vector3 at=me.C.P;Color32 c=SignTone;foreach(RmSign s in signs){if(s.Got)continue;float x=s.P.x-at.x,z=s.P.z-at.z;if(x*x+z*z<90f*90f){map.Named="Hidden sign";map.Kind="Hidden signs";map.Dot(s.P,3.8f,c,false,2);continue;}if(!SignKnown(s))continue;Vector3 m=SignRing(s);if(map.Sink!=null)for(int k=0;k<20;k++){float a=k*Mathf.PI*.1f,b=a+Mathf.PI*.1f;map.Line(m+new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a))*RmSigns.Ring,m+new Vector3(Mathf.Sin(b),0f,Mathf.Cos(b))*RmSigns.Ring,7f,c);}map.Named="A hidden sign, somewhere here";map.Kind="Hidden signs";map.Dot(m,4.5f,c,true);}}catch(Exception ex){SignBad("the map",ex);}}
 }
 public sealed partial class FxShape {
  // The sign: a plate standing on its corner, 1.2 across, a rim round it and two arrows up on either side.
  public static FxShape HiddenSign(){FxShape s=new FxShape();const float R=.62f,r=.5f,t=.05f;Vector2[] c={new Vector2(0f,1f),new Vector2(1f,0f),new Vector2(0f,-1f),new Vector2(-1f,0f)};for(int side=-1;side<=1;side+=2){int f=s.V.Count;for(int k=0;k<4;k++)s.P(c[k].x*R,c[k].y*R,side*t,1f,1f);for(int k=0;k<4;k++)s.P(c[k].x*r,c[k].y*r,side*t,1f,1f);for(int k=0;k<4;k++){int n=(k+1)%4;Two(s,f+k,f+n,f+4+n,f+4+k,side>0);}int g=s.V.Count;for(int k=0;k<4;k++)s.P(c[k].x*r,c[k].y*r,side*t*.6f,1f,.22f);Two(s,g,g+1,g+2,g+3,side>0);
     for(int a=0;a<2;a++){float y=-.2f+a*.24f;int h=s.V.Count;s.P(-.24f,y,side*t*.9f,1f,1f);s.P(0f,y+.2f,side*t*.9f,1f,1f);s.P(.24f,y,side*t*.9f,1f,1f);s.P(.24f,y-.1f,side*t*.9f,1f,1f);s.P(0f,y+.1f,side*t*.9f,1f,1f);s.P(-.24f,y-.1f,side*t*.9f,1f,1f);Two(s,h,h+1,h+4,h+5,side>0);Two(s,h+1,h+2,h+3,h+4,side>0);}}
   int e=s.V.Count;for(int k=0;k<4;k++){s.P(c[k].x*R,c[k].y*R,t,1f,.6f);s.P(c[k].x*R,c[k].y*R,-t,1f,.6f);}for(int k=0;k<4;k++){int a=e+k*2,b=e+(k+1)%4*2;s.Quad(a,a+1,b+1,b);}return s;}
  static void Two(FxShape s,int a,int b,int c,int d,bool front){if(front)s.Quad(a,b,c,d);else s.Quad(a,d,c,b);}
  public static FxShape SignPost(){FxShape s=new FxShape();s.Turned(6,new[]{0f,.05f,.05f,1f},new[]{.22f,.2f,.035f,.03f},new[]{.6f,.8f,.7f,.9f});return s;}
 }
}
