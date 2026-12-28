using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22, plain rules of the moments of a race (VerifyV22Marks.cs).
 public static class RmMoments {
  // A clock at every checkpoint, for everybody. Which gap is worth telling: to the one just ahead at that checkpoint (+ behind, - ahead), or, where nobody has been yet, to the first who comes after.
  public sealed class Splits {
   readonly float[,] at;readonly int[] seen;readonly int gates;int asked=-1;float was=float.NaN;
   public Splits(int who,int gates_){gates=Math.Max(0,gates_);at=new float[who,Math.Max(1,gates)];seen=new int[who];for(int i=0;i<who;i++)for(int k=0;k<gates;k++)at[i,k]=-1f;}
   // got: how many checkpoints runner i has now. True: tell `gap` to runner `to`; better: +1 won since the last one told, -1 lost, 0 neither.
   public bool See(int i,int got,float time,out int to,out float gap,out int better){to=-1;gap=0f;better=0;if(i<0||i>=seen.Length||got<=seen[i])return false;int g=Math.Min(got,gates)-1;for(int k=seen[i];k<=g;k++)at[i,k]=time;seen[i]=got;if(g<0)return false;
    if(i==0){asked=-1;float best=-1f;for(int k=1;k<seen.Length;k++)if(at[k,g]>=0f&&at[k,g]>best){best=at[k,g];to=k;}if(to<0){asked=g;return false;}gap=time-best;}
    else{if(g!=asked||at[0,g]<0f)return false;asked=-1;to=i;gap=at[0,g]-time;}
    better=float.IsNaN(was)||Math.Abs(gap-was)<.05f?0:gap<was?1:-1;was=gap;return true;}
  }
  // The bends of a line worth a warning: sharper than 45 m and more than 35 degrees round. The sharpest `most` of them, in the order they come: where each is sharpest, + for one to the right.
  public static List<Vector2> Bends(float[] s,float[] k,int n,int most){List<Vector3> l=new List<Vector3>();for(int i=1;i<n-1;){if(Math.Abs(k[i])<1f/45f){i++;continue;}float g=Mathf.Sign(k[i]),round=0f,top=0f,at=s[i];while(i<n-1&&k[i]*g>1f/60f){float a=k[i]*g;round+=a*(s[i+1]-s[i]);if(a>top){top=a;at=s[i];}i++;}if(round>.61f)l.Add(new Vector3(at,g,top*Mathf.Min(round,2f)));}
   if(l.Count>most){l.Sort((a,b)=>b.z.CompareTo(a.z));l.RemoveRange(most,l.Count-most);l.Sort((a,b)=>a.x.CompareTo(b.x));}List<Vector2> o=new List<Vector2>(l.Count);for(int i=0;i<l.Count;i++)o.Add(new Vector2(l[i].x,l[i].y));return o;}
  public static int Marked(float skill,int laps){return (skill<.4f?12:skill<.75f?6:0)*Math.Max(1,laps);} // how many bends are marked, by how good the others are
  // Whether something goes past within this frame: ahead by `along` now, coming nearer by `rel` m/s (less than 0: falling back).
  public static bool Passes(float along,float rel,float dt){float was=along+rel*dt;return was>0f!=along>0f&&Math.Abs(was-along)<12f;}
  // Seconds between two cars at the line (NaN: too far apart to say).
  public static float Close(float metres,float speed){return !(speed>8f)||!(Math.Abs(metres)<6f)?float.NaN:Math.Abs(metres)/speed;}
 }
 public sealed partial class RmSound {
  static AudioClip whoosh;
  // Air pushed aside by something that goes past. k 0-1, from the left (-1) or the right.
  public void Whoosh(float k){if(shots==null||!(k>.05f))return;if(whoosh==null)whoosh=Clip("whoosh",Noise(.35f,.01f,.16f,11,x=>Mathf.Sin(Mathf.PI*Mathf.Pow(x,.7f))*Mathf.Exp(-1.5f*x)));shots.PlayOneShot(whoosh,Master*.55f*k);}
 }

 public sealed partial class RacerMode {
  // ================================================================== what the countdown and the race set alight
  readonly int[] countH=new int[6];float countOff,startS;int countLit;
  RmMoments.Splits splits;float toneTill;
  List<Vector2> bends;int bendAt;readonly int[] bendH=new int[6];readonly int[] bendOf={-1,-1};
  float whooshRest;int meetMade;readonly string[] meetHint=new string[7];string introName="",introWhat="";
  static readonly Color BendWhite=new Color(.95f,.95f,1f);

  // A race has just been set up (OnRace_Show; never fails it).
  void MomentsBegin(){MomentsEnd();introAt=-1;introPlain=false;gateTone=GateAmber;if(race==null||current==null)return;introName=HudUpper(current.Name);introWhat=KindLine(current);bool line=raceLine!=null&&!race.Free&&current.Kind!=RmKind.Hunt&&race.Gate!=null;
   if(raceLine!=null&&!race.Free){startS=0f;for(int k=-1;k<field.Count;k++){RmCar c=k<0?me.C:field[k].C;int h=0;float lat,s=raceLine.Find(c.P,ref h,60,out lat);if(Math.Abs(lat)<20f)startS=Mathf.Max(startS,s);}startS=Mathf.Min(startS+4f,raceLine.Length-2f);}else startS=-1f;
   splits=line&&race.Who.Length>1&&SplitsOn?new RmMoments.Splits(race.Who.Length,current.Gates):null;
   if(line&&!rules.Rolling){float sk=rules.Skill>=0f?rules.Skill:Skill;int most=RmMoments.Marked(sk,current.Loop?current.Laps:1);if(most>0)bends=RmMoments.Bends(raceLine.S,raceLine.KC,raceLine.N,most);}
   for(int k=0;k<meetHint.Length;k++)meetHint[k]=k<field.Count?RmPilot.Hint_(field[k].Name):"";}
  void MomentsEnd(){for(int k=0;k<6;k++){RmFlares.Out(ref countH[k]);RmFlares.Out(ref bendH[k]);}bendOf[0]=bendOf[1]=-1;countLit=0;countOff=0f;bends=null;bendAt=0;splits=null;toneTill=0f;meetMade=0;whooshRest=0f;}
  // From HookRules, in the countdown and in the race.
  void RaceMoments(float dt){Countdown();if(phase!=Phase.Race)return;if(splits!=null)Split();if(toneTill>0f&&clock>toneTill){toneTill=0f;GatesTone(GateAmber);}if(bends!=null)BendFlares();}
  // 3, 2, 1: one pair at the kerbs after the other catches fire; at GO they flare up green.
  void Countdown(){if(startS<0f||raceLine==null)return;if(phase==Phase.Count){int want=counted>3?0:4-counted;while(countLit<want&&countLit<3){Vector3 l,r;RmFlareMath.Kerbs(raceLine,Mathf.Min(startS+countLit*5f,raceLine.Length-1f),out l,out r);FlareFoot(ref l);FlareFoot(ref r);countH[countLit*2]=RmFlares.Light(l,GateAmber,1.2f);countH[countLit*2+1]=RmFlares.Light(r,GateAmber,1.2f);countLit++;}return;}
   if(countLit==0)return;if(countOff<=0f){countOff=clock+3f;for(int k=0;k<6;k++){RmFlares.Tone(countH[k],GateGreen);RmFlares.Up(countH[k],1f);}}else if(clock>countOff){countLit=0;for(int k=0;k<6;k++)RmFlares.Out(ref countH[k]);}}
  // How far ahead or behind at each checkpoint, to the car next to the player's; the flares ahead turn green or red for a moment.
  void Split(){for(int k=0;k<race.Who.Length;k++){RmRunner w=race.Who[k];int to,better;float gap;if(!splits.See(k,w.Got,race.Time,out to,out gap,out better)||w.Out||race.Who[0].Done>=0f||Math.Abs(gap)>99f)continue;
     Popup((gap>=0f?"+":"-")+Number(Math.Abs(gap))+"  "+HudUpper(race.Who[to].Name),1.6f,gap>0f?new Color(1f,.55f,.4f):new Color(.5f,1f,.55f));if(better!=0){GatesTone(better>0?GateGreen:GateLost);toneTill=clock+1.6f;}}}
  // White flares on the outside of the next two sharp bends.
  void BendFlares(){int h=Mathf.Clamp(meHint,0,raceLine.N-2);float s=raceLine.S[h];while(bendAt<bends.Count&&bends[bendAt].x<s-6f)bendAt++;while(bendAt>0&&bends[bendAt-1].x>s+60f)bendAt--; /* (turned back) */
   for(int q=0;q<2;q++){int b=bendOf[q];if(b>=0&&(b<bendAt||b>bendAt+1)){for(int k=0;k<3;k++)RmFlares.Out(ref bendH[q*3+k]);bendOf[q]=-1;}}
   for(int b=bendAt;b<bendAt+2&&b<bends.Count;b++){if(bendOf[0]==b||bendOf[1]==b||bends[b].x>s+400f)continue;int q=bendOf[0]<0?0:bendOf[1]<0?1:-1;if(q<0)break;bendOf[q]=b;for(int k=0;k<3;k++){float at=Mathf.Clamp(bends[b].x+(k-1)*9f,0f,raceLine.Length-1f);Vector3 l,r;RmFlareMath.Kerbs(raceLine,at,out l,out r);Vector3 p=bends[b].y>0f?l:r;FlareFoot(ref p);bendH[q*3+k]=RmFlares.Light(p,BendWhite,.8f);}break;}}
  // Something goes past close and fast: the air is heard, and the camera feels it.
  void Whooshes(float dt){if(whooshRest>0f){whooshRest-=dt;return;}RmCar c=me.C;if(c.Speed<14f&&field.Count==0)return;Vector3 f=c.Forward,side=c.Right;float best=0f,way=0f;Ride who=null;
   for(int k=0;k<rides.Count;k++){Ride r=rides[k];if(r==me)continue;if(r.WhooshRest>0f){r.WhooshRest-=dt;continue;}float x=Passing(r.C.P,r.C.V,r.C.HalfWidth,f,side,dt);if(Math.Abs(x)>Math.Abs(best)){best=x;who=r;}}
   List<RmMover> l=city.Close;for(int k=0;k<l.Count;k++){RmMover m=l[k];if(m.Parked)continue;float x=Passing(m.P,m.V,m.Size.x*.5f,f,side,dt);if(Math.Abs(x)>Math.Abs(best)){best=x;who=null;}}
   way=Mathf.Sign(best);best=Math.Abs(best);if(best<.12f)return;whooshRest=.22f;if(who!=null)who.WhooshRest=.6f;sound.Whoosh(best);if(!FxQ.Calm)kick.Hit(side*-way,7f*best*FeelK);}
  // How loud (0-1; less than 0: on the left).
  float Passing(Vector3 p,Vector3 v,float half,Vector3 f,Vector3 side,float dt){Vector3 d=p-me.C.P;if(d.x*d.x+d.z*d.z>144f||Math.Abs(d.y)>3f)return 0f;Vector3 dv=me.C.V-v;float rel=dv.x*f.x+dv.z*f.z;if(!RmMoments.Passes(d.x*f.x+d.z*f.z,rel,dt))return 0f;float lat=d.x*side.x+d.z*side.z;return RmFeel.Whoosh(Math.Abs(rel),Math.Max(0f,Math.Abs(lat)-half-me.C.HalfWidth))*(lat>=0f?1f:-1f);}
  // The cars against the flares (OnFrame_Show): one that is hit falls over and rolls away burning.
  void FlaresHit(){Vector3 eye=city.Focus;for(int k=0;k<rides.Count;k++){RmCar c=rides[k].C;if(c.Speed<1.5f&&rides[k]!=me||!c.Grounded||(c.P-eye).sqrMagnitude>140f*140f)continue;if(RmFlares.Hit(c.P,c.Forward,c.HalfWidth,c.S.Size.z*.5f,c.V)>0&&rides[k]==me)sound.Pop();}}
  // Two cars at the line together: the picture nearly stands still, with the time between them.
  bool PhotoFinish(){if(!CloseSlow||raceLine==null||current.Kind==RmKind.Hunt||race.Free)return false;int h=Mathf.Clamp(meHint,0,raceLine.N-2);float lat,mine=raceLine.Find(me.C.P,ref h,60,out lat),best=float.NaN;for(int k=0;k<field.Count;k++){Ride r=field[k];RmRunner w=r.Runner>0&&r.Runner<race.Who.Length?race.Who[r.Runner]:null;if(w==null||w.Out||w.Got<current.Gates-1||(r.C.P-me.C.P).sqrMagnitude>400f)continue;int q=h;float s=raceLine.Find(r.C.P,ref q,30,out lat),gap=RmMoments.Close(s-mine,(me.C.Speed+r.C.Speed)*.5f);if(gap<=.05f&&!(gap>=best))best=gap;}
   if(float.IsNaN(best))return false;photoLeft=.9f;photoText="PHOTO FINISH   "+best.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" s";return true;}

  // ================================================================== the introduction of a race (within the countdown)
  bool Intro{get{return IntroOn&&StartRound&&phase==Phase.Count&&!sweepOff&&race!=null&&current!=null&&!rules.Rolling&&raceLine!=null&&startS>=0f;}}
  int introAt=-1;float introFree;bool introPlain;
  // 0 beside the first flares, 1 along the grid; true: it has the picture. (Shot 2 is the round, Camera_'s own.)
  bool IntroCamera(Camera cam){if(sweepNow<=0f||!Intro||introPlain){introAt=-1;return false;}float f;int shot=RmIntro.Shot(clock,field.Count,out f);if(shot>1){introAt=shot;return false;}Vector3 l,r,at,look;
   if(shot==0){RmFlareMath.Kerbs(raceLine,Mathf.Min(startS+16f-2.5f*f,raceLine.Length-1f),out l,out r);at=Vector3.Lerp(r,l,.12f)+Vector3.up*(1f+.25f*f);RmFlareMath.Kerbs(raceLine,Mathf.Max(0f,startS-6f),out l,out r);look=(l+r)*.5f+Vector3.up*.9f;}
   else{float back=Mathf.Clamp(field.Count*4.5f+4f,10f,36f),s=Mathf.Clamp(startS+3f-back*Mathf.SmoothStep(0f,1f,f),1f,raceLine.Length-1f);RmFlareMath.Kerbs(raceLine,s,out l,out r);at=Vector3.Lerp(r,l,.06f)+Vector3.up*1.7f;RmFlareMath.Kerbs(raceLine,Mathf.Max(0f,s-9f),out l,out r);look=(l+r)*.5f+Vector3.up*.9f;}
   if(!RmMath.Ok(at)||!RmMath.Ok(look)||(look-at).sqrMagnitude<.01f)return false;if(shot!=introAt){introAt=shot;if(eyeCar==null)eyeCar=new RmCar(me.C.S,at,0f);eyeCar.P=at-Vector3.up;introFree=city.Clear(eyeCar,look,(at-look)*.97f);}if(introFree<.9f){introPlain=true;introAt=-1;return false;} /* (something is in the way: the plain round) */
   haveCam=false;camYaw=me.C.Yaw;cam.nearClipPlane=.25f;cam.rect=CameraController.kFullScreenRect;cam.fieldOfView=shot==0?46f:52f;cam.transform.position=at;cam.transform.rotation=Quaternion.LookRotation(look-at);camPos=at;return true;}
  void IntroWords(){if(introAt<0||introAt>1||!Intro||HudMode==2||introName.Length==0)return;float K=RmDraw.K,H=RmDraw.H,a=Mathf.Clamp01(clock*4f);Color c=KindColour(current.Kind);c.a=a;RmDraw.Big(new Rect(60f*K,H*.74f,RmDraw.W,74f*K),introName,58f,new Color(1f,1f,1f,a));RmDraw.Big(new Rect(60f*K,H*.74f+72f*K,RmDraw.W,40f*K),introWhat,28f,c);}
  // Every rival's name over its car, with what to look out for.
  void DrawNames(RenderManager.CameraInfo info){if(phase!=Phase.Count||!Intro||field.Count<2||HudMode==2)return;int n=Math.Min(field.Count,7);if(meetMade<n&&RmCards.Say(meetMade,field[meetMade].Name,meetHint[meetMade],Color.white))meetMade++;float a=Mathf.Clamp01((clock-1.0f)*5f)*Mathf.Clamp01((2.6f-clock)*4f);if(a<=0f||introAt!=1)return;for(int k=0;k<meetMade&&k<field.Count;k++){Ride r=field[k];RmCards.Said(k,r.Drawn+Vector3.up*(r.C.S.Size.y+.45f),info.m_position,a);}}

  // ================================================================== the feel of speed
  float uWas,pull,feelSide,feelTurn;
  // Once a frame, from Camera_: how hard the car pulls, brakes and turns, smoothed.
  void Feel_(float ut){RmCar c=me.C;if(!(ut>0f)){return;}float a=(c.U-uWas)/ut;uWas=c.U;if(!RmMath.Ok(a)||Math.Abs(a)>40f)a=0f;pull=Mathf.Lerp(pull,a,RmMath.Smooth(4f,ut));feelSide=Mathf.Lerp(feelSide,c.U*c.YawRate,RmMath.Smooth(5f,ut));feelTurn=Mathf.Lerp(feelTurn,c.Speed>5f?c.YawRate:0f,RmMath.Smooth(4f,ut));if(!RmMath.Ok(pull+feelSide+feelTurn))pull=feelSide=feelTurn=0f;}
  static Texture2D edgeTex;
  // The dark edge of the picture at speed: one small picture, stretched over the screen.
  internal static void DarkEdge(float v,float k){float a=RmFeel.Edge(v,k);if(a<.01f||RmDraw.Probe!=null)return;if(edgeTex==null){const int n=64;edgeTex=new Texture2D(n,n,TextureFormat.ARGB32,false){hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};Color32[] p=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float dx=Math.Abs(x+.5f-n*.5f)/(n*.5f),dy=Math.Abs(y+.5f-n*.5f)/(n*.5f),m=Mathf.Clamp01((Math.Max(dx,dy)*.6f+Mathf.Sqrt(dx*dx+dy*dy)*.4f-.55f)/.6f);p[y*n+x]=new Color32(0,0,0,(byte)(255f*m*m*(3f-2f*m)));}edgeTex.SetPixels32(p);edgeTex.Apply(false,true);}
   Color was=GUI.color;GUI.color=new Color(1f,1f,1f,a);GUI.DrawTexture(new Rect(0f,0f,RmDraw.W,RmDraw.H),edgeTex);GUI.color=was;}
 }
}
