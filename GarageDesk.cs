using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The garage's screen (v20): paint, parts, set-up and the choice of car, over the workbench (GarageBench.cs). Used by
 // racer mode round the real car (RacerModeGarage.cs) and by the garage window in the city (GarageShop.cs).
 //  Mouse: everything; drag beside the window to turn the car, the wheel to come closer.
 //  Keyboard: arrows or W/S and A/D choose and change, Enter or Space the button, Q/E the pages, B pays, Z undoes, Esc leaves.
 //  Controller: stick or cross, A the button, LB/RB the pages, X pays, Y undoes, B leaves, right stick turns, triggers zoom.
 internal sealed partial class GarageDesk { // (v22: GarageDraw.cs)
  internal readonly GarageBench Bench;internal VehicleInfo Car;internal float Yaw,Tilt,Dist; /* how the car is looked at: Dist in lengths of the car */internal bool Done; /* the player has left, and let go of the button that did it */
  internal Action<VehicleInfo> Choose; /* another car was picked (from Tick, never while the screen is drawn) */internal Action Fitted; /* something was paid for */internal bool Every; /* any car, not only the player's own (the Race maker's "You race too") */internal bool ToDealer; /* asked for: a dealer (whoever opened this closes it and opens one) */Action todo;
  static readonly string[] Pages={"Paint","Wrap","Body","Parts","Set-up","Saved","Cars"};static readonly Ic[] PageIcons={Ic.Paint,Ic.Star,Ic.Flag,Ic.Gear,Ic.Gauge,Ic.Lock,Ic.Car};
  static readonly int[] Of={0,3,4,1,2,5,-1};const int CarPage=6; // which of the bench's tabs each page shows
  int page,focus=-1,cost;float share=1f;bool keys,first=true,leaving,bring,drag,pay;string title="",kind="",search="";VehicleInfo want;Vector2 lastMouse;float idle=9f;ushort was;readonly KeyRepeat side=new KeyRepeat(),up=new KeyRepeat();
  readonly Vector2[] scroll=new Vector2[7];float viewH=400f;Rect focused;
  internal GarageDesk(){Bench=new GarageBench(RacerMode.Shop);Wire();}
  internal void Open(VehicleInfo v,int at=0,bool shop=false,bool fit=true){RacerMode.Discount();Bench.SellsParts=false;Bench.SellsKits=shop;Bench.MayFit=fit;Bench.Shop=RacerMode.Shop;Bench.Tabs[5]=Bench.Saved();ToDealer=false;todo=null;page=at;Bench.Moving=held=false;View=new RmView();focus=-1;keys=drag=leaving=Done=pay=false;first=true;want=null;search="";shownFor=null;idle=9f;Yaw=.6f;Tilt=.2f;Dist=1.55f;for(int i=0;i<scroll.Length;i++)scroll[i]=Vector2.zero;Load(v);}
  // Its build on the bench. (Not while the screen is being drawn: it asks the graphics card for a picture.)
  internal void Load(VehicleInfo v){Car=v;Bench.Take(v.name);title=GarageWindow.Nice(v);RmSpec s=RacerMode.SpecFor(v,null);facts=CarBook.Of(v);kind=(facts!=null?CarBook.Kinds[(int)facts.Kind]:CarTypes.Name(s.Type))+"  -  "+(s.Power==RmPower.Focus?"Focus":s.Power==RmPower.Ram?"Ram":"Shockwave");share=MaskShare(v);Bench.NoPaint=share<.03f;Look_(v);if(focus>=0&&page!=CarPage)focus=GarageBench.Next(Bench.Tabs[Of[page]],-1,1);measured=-1;}
  CarFacts facts;
  internal void Leave(){leaving=true;Bench.Moving=held=false;Glow_();StageLight.Keep();}

  // ================================================================== every frame, before it is drawn
  // free: whether a place on the screen turns the car (beside the window; the stage).
  internal void Tick(Func<Vector2,bool> free){float ut=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f);bool typing=GUIUtility.keyboardControl!=0||Ui.Typing;Bench.NoGlow=!RaceFx.Underglow;RmHorns.Late();RacerKits.benchAt=Time.frameCount;Glow_();
   if(pay){pay=false;Pay();}if(todo!=null){Action a=todo;todo=null;a();}
   if(!Every&&want==null&&!Bench.Shop.Has(Car.name)){VehicleInfo own=RacerMode.TheCar();if(own!=null&&own!=Car&&Bench.Shop.Has(own.name))want=own;} /* (cars are no longer all free: back into one of their own) */if(want!=null){VehicleInfo v=want;want=null;if(v!=Car&&Choose!=null)Choose(v);}
   XPad p;bool has=Pads.Read(out p);ushort b=has?p.Buttons:(ushort)0;if(first)was=b;ushort press=(ushort)(b&~was);was=b;int h=0,v2=0;
   if(!typing){if(Input.GetKey(KeyCode.LeftArrow)||Input.GetKey(KeyCode.A))h--;if(Input.GetKey(KeyCode.RightArrow)||Input.GetKey(KeyCode.D))h++;if(Input.GetKey(KeyCode.UpArrow)||Input.GetKey(KeyCode.W))v2--;if(Input.GetKey(KeyCode.DownArrow)||Input.GetKey(KeyCode.S))v2++;}
   float zoom=0f;if(has){if((b&1)!=0)v2--;if((b&2)!=0)v2++;if((b&4)!=0)h--;if((b&8)!=0)h++;float lx=p.LX/32767f,ly=p.LY/32767f;if(Math.Abs(lx)>.55f&&Math.Abs(lx)>Math.Abs(ly))h+=Math.Sign(lx);else if(Math.Abs(ly)>.55f)v2-=Math.Sign(ly);
    float rx=p.RX/32767f,ry=p.RY/32767f;if(Math.Abs(rx)>.2f){Yaw+=rx*2.4f*ut;idle=0f;}if(Math.Abs(ry)>.2f){Tilt+=ry*1.2f*ut;idle=0f;}zoom=(p.LT-p.RT)/255f*1.4f*ut;}
   h=Math.Sign(h);v2=Math.Sign(v2);if(first){first=false;side.Hold(h);up.Hold(v2);lastMouse=Input.mousePosition;return;} /* (the press that opened it is not for it) */
   h=side.Tick(h,ut);v2=up.Tick(v2,ut);
   // the mouse beside the window
   Vector2 m=Input.mousePosition;Vector2 at=new Vector2(m.x,Screen.height-m.y),move=m-lastMouse;lastMouse=m;if(move.sqrMagnitude>16f)keys=false;bool open=free==null||free(at);
   bool has2=MoveMouse(at,move,open);if((Input.GetMouseButtonDown(0)&&!has2||Input.GetMouseButtonDown(1))&&open&&GUIUtility.hotControl==0){drag=true;GUIUtility.keyboardControl=0;}if(!Input.GetMouseButton(0)&&!Input.GetMouseButton(1))drag=false;
   if(drag){Yaw+=move.x*.008f;Tilt-=move.y*.005f;idle=0f;}else if(!Moves){idle+=ut;if(idle>4f)Yaw+=.22f*Mathf.Clamp01(idle-4f)*ut;}
   if(open&&Input.mouseScrollDelta.y!=0f){if(Moves&&(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)))Sized(Input.mouseScrollDelta.y*.04f);else zoom-=Input.mouseScrollDelta.y*.12f;}Yaw=RmMath.Wrap(Yaw);Tilt=Mathf.Clamp(Tilt,.03f,.95f);Dist=Mathf.Clamp(Dist+zoom,1.1f,2.7f);
   // buttons
   bool go=(press&XPad.A)!=0,out_=(press&XPad.B)!=0,buy=(press&XPad.X)!=0,undo=(press&XPad.Y)!=0;int turn=((press&XPad.RB)!=0?1:0)-((press&XPad.LB)!=0?1:0);
   if(!typing){go|=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.Space);out_|=Input.GetKeyDown(KeyCode.Escape);buy|=Input.GetKeyDown(KeyCode.B);undo|=Input.GetKeyDown(KeyCode.Z);if(Input.GetKeyDown(KeyCode.E))turn++;if(Input.GetKeyDown(KeyCode.Q))turn--;}
   if(leaving){if((b&(XPad.A|XPad.B|0x10))==0)Done=true;return;} /* (A is the nitro and B the handbrake outside) */
   if(!leaving&&MoveKeys(h,v2,press,typing))return;if(out_){Leave();return;}if(turn!=0){keys=true;Page((page+turn+Pages.Length)%Pages.Length);}if(h!=0||v2!=0||go)keys=true;if(buy&&Bench.Cost>0)Pay();if(undo&&Bench.Changed)Bench.Undo();
   if(page==CarPage){if(v2!=0&&shown.Count>0){focus=Mathf.Clamp(focus+v2,0,shown.Count-1);bring=true;}if(go&&focus>=0&&focus<shown.Count)want=shown[focus];return;}
   BenchRow[] rows=Bench.Tabs[Of[page]];if((h!=0||v2!=0||go)&&(focus<0||focus>=rows.Length||!rows[focus].Live||!rows[focus].Seen)){focus=GarageBench.Next(rows,-1,1);bring=true;return;}
   if(v2!=0){focus=GarageBench.Next(rows,focus,v2);bring=true;}if(focus<0||focus>=rows.Length)return;if(h!=0)rows[focus].Nudge(h);if(go)rows[focus].Push();}
  void Pay(){int due=Bench.Cost;if(due<=0)return;if(!Bench.Buy()){Ui.Toast("That costs "+GarageBench.Money(due-Bench.Shop.Cash)+" more than you have",Ui.Warn);return;}Ui.Toast("Fitted. "+GarageBench.Money(due)+" paid");RacerMode.SaveShop();if(Fitted!=null)Fitted();}
  void Page(int n){page=n;Bench.Moving=held=false;focus=-1;bring=false;if(keys)focus=n==CarPage?Math.Max(0,shown.IndexOf(Car)):GarageBench.Next(Bench.Tabs[Of[n]],-1,1);if(n==CarPage&&keys)bring=true;GUIUtility.keyboardControl=0;}

  // ================================================================== drawn
  static readonly GUILayoutOption[] Full={GUILayout.ExpandWidth(true)};static bool Painting{get{return Event.current.type==EventType.Repaint;}}
  static readonly int HCell="rlGarage".GetHashCode();
  static bool Click(Rect r){int id=GUIUtility.GetControlID(HCell,FocusType.Passive,r);Event e=Event.current;if(!GUI.enabled)return false;switch(e.GetTypeForControl(id)){
    case EventType.MouseDown:if(e.button==0&&Ui.Hot(r)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;e.Use();}break;case EventType.MouseDrag:if(GUIUtility.hotControl==id)e.Use();break;
    case EventType.MouseUp:if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;bool hit=Ui.Hot(r);e.Use();return hit;}break;}return false;}
  static void Right(Rect r,string t,GUIStyle s,Color c){float w=Ui.Wide(t,s);Ui.Write(new Rect(r.xMax-w,r.y,w+2f,r.height),t,s,c);}
  static void Middle(Rect r,string t,GUIStyle s,Color c){float w=Ui.Wide(t,s);Ui.Write(new Rect(r.x+Mathf.Max(0f,(r.width-w)*.5f),r.y,Mathf.Min(w+2f,r.width),r.height),t,s,c);}

  internal void Body(float w){if(Car==null)return;if(Event.current.type==EventType.Layout)Prepare();Header();Working();int t=Ui.Pills(page,Pages,4,PageIcons,32f);if(t!=page){keys=false;Page(t);}
   if(page==2||page==3||page==4)Sheet();if(page==CarPage){Cars();Footer();return;}
   scroll[page]=Ui.BeginScroll(scroll[page]);BenchRow[] rows=Bench.Tabs[Of[page]];if(page==0&&share<.15f){Ui.Hint(share<.03f?"This model's colour is part of its picture and can't be painted over."+(Bench.NoSkin?"":" A wrap covers it."):"Only small parts of this model take paint."+(Bench.NoSkin?"":" A wrap covers all of it."));if(!Bench.NoSkin&&Ui.Button(Ic.Star,"To the wraps",null,30f))todo=()=>Page(1);}
   for(int i=0;i<rows.Length;i++){if(!rows[i].Seen)continue;GUILayout.BeginVertical();Row(rows[i],w);GUILayout.EndVertical();if(i==focus&&keys&&Painting){focused=GUILayoutUtility.GetLastRect();Mark(focused);}}
   Ui.EndScroll();if(Painting){viewH=GUILayoutUtility.GetLastRect().height;if(bring){bring=false;Bring(focus==GarageBench.Next(rows,-1,1)?0f:focused.y,focused.yMax);}}Footer();}
  void Bring(float y0,float y1){float pad=Ui.Px(10),y=scroll[page].y;if(y0-pad<y)y=Mathf.Max(0f,y0-pad);else if(y1+pad>y+viewH)y=y1+pad-viewH;scroll[page].y=y;}
  static void Mark(Rect r){Ui.Fill(r,Ui.Px(8),new Color(Ui.Accent.r,Ui.Accent.g,Ui.Accent.b,.13f));Ui.Fill(new Rect(r.x,r.y+Ui.Px(5),Ui.Px(3),Mathf.Max(4f,r.height-Ui.Px(10))),Ui.Px(2),Ui.Accent);}
  // What the screen shows, worked out once a frame: the lines there are, the figures, the list of cars.
  int measured=-1;float measureAt;RmFigures old,now;int oldRating,newRating;string[] figNames,figOld,figNew;float[] f0=new float[4],f1=new float[4];
  void Prepare(){cost=Bench.Cost;if(page!=CarPage)foreach(BenchRow r in Bench.Tabs[Of[page]])r.Seen=r.When==null||r.When();else List();Strips();
   if(measured==Bench.Edits||measured>=0&&Time.unscaledTime<measureAt)return;measured=Bench.Edits;measureAt=Time.unscaledTime+.12f;RmSpec a=RacerMode.SpecFor(Car,Bench.Shop.For(Car.name)),b=RacerMode.SpecFor(Car,Bench.Draft);old=RmTune.Measure(a);now=RmTune.Measure(b);oldRating=RmTune.Rating(a);newRating=RmTune.Rating(b);
   bool mph=RacerMode.Mph;figNames=FigureNames(mph);figOld=Told(old,mph);figNew=Told(now,mph);Marks(old,f0);Marks(now,f1);Bench_(a,b);}
  internal static string[] Told(RmFigures f,bool mph){float k=mph?.62137f:1f;string u=mph?" mph":" km/h";return new[]{f.T100<0f?"over 20 s":f.T100.ToString("0.00")+" s",Mathf.RoundToInt(f.Kmh*k)+u,Mathf.RoundToInt(f.Corner*k)+u,f.Stop.ToString("0.0")+" m"};}
  // how good each is, 0-1, for its bar
  internal static void Marks(RmFigures f,float[] o){o[0]=f.T100<0f?.03f:Mathf.Clamp(1f-(f.T100-2.4f)/9f,.03f,1f);o[1]=Mathf.Clamp((f.Kmh-130f)/220f,.03f,1f);o[2]=Mathf.Clamp((f.Corner-68f)/30f,.03f,1f);o[3]=Mathf.Clamp(1f-(f.Stop-20f)/22f,.03f,1f);}

  void Header(){Rect r=GUILayoutUtility.GetRect(1f,Ui.Px(62),Full);if(!Painting)return;Rect c=new Rect(r.x,r.y,Ui.Px(54),Ui.Px(54));bool diff=newRating!=oldRating;Ui.Fill(c,Ui.Px(9),Ui.CardHover);Ui.Fill(new Rect(c.x,c.yMax-Ui.Px(20),c.width,Ui.Px(20)),Ui.Px(7),diff?newRating>oldRating?Ui.Good:Ui.Bad:Ui.Accent);
   Middle(new Rect(c.x,c.y+Ui.Px(3),c.width,Ui.Px(28)),facts!=null?CarBook.Classes[Mathf.Clamp(facts.Class,0,3)]:GarageBench.Class(newRating),Ui.Value,Color.white);Ui.Tip(c,"Its class, D to A, and below it how good it is as it stands now, from 100 to 999.");Middle(new Rect(c.x,c.yMax-Ui.Px(20),c.width,Ui.Px(20)),newRating.ToString(),Ui.Num,diff&&newRating>oldRating?Ui.Sunk:Color.white);
   string cash=Bench.Shop.Free?"Free":GarageBench.Money(Bench.Shop.Cash);float cw=Mathf.Max(Ui.Wide(cash,Ui.Value),Ui.Px(70));Right(new Rect(r.x,r.y+Ui.Px(2),r.width-Ui.Px(4),Ui.Px(28)),cash,Ui.Value,Ui.Gold);Right(new Rect(r.x,r.y+Ui.Px(32),r.width-Ui.Px(4),Ui.Px(16)),Bench.Shop.Free?"parts and cars":Bench.Shop.Off>0f?(RacerMode.HomeOff>0f?"REP and home: ":"REP: ")+Mathf.RoundToInt(Bench.Shop.Off*100f)+"% off":"your money",Ui.Caption,Color.white);
   float x=c.xMax+Ui.Px(12);if(facts!=null&&RmDraw.Badge(new Rect(x,r.y+Ui.Px(3),Ui.Px(48),Ui.Px(48)),facts.Maker,facts.Brand))x+=Ui.Px(58);float w=r.xMax-x-cw-Ui.Px(16);Ui.Write(new Rect(x,r.y+Ui.Px(3),w,Ui.Px(26)),title,Ui.H1,Color.white);Ui.Write(new Rect(x,r.y+Ui.Px(30),w,Ui.Px(20)),kind,Ui.Caption,Color.white);}
  void Figures(){Rect r=GUILayoutUtility.GetRect(1f,Ui.Px(116),Full);if(Painting&&figNew!=null)Bars(r,figNames,figOld,figNew,f0,f1);}
  // Four lines: what it does now, what it would do, and a bar for each. (The dealer's window too: the car driven against the one for sale.)
  internal static string[] FigureNames(bool mph){return new[]{mph?"0 - 62 mph":"0 - 100 km/h","Top speed","In a bend",mph?"Stops from 62 mph":"Stops from 100 km/h"};}
  internal static void Bars(Rect r,string[] figNames,string[] figOld,string[] figNew,float[] f0,float[] f1){Ui.Fill(r,Ui.Px(8),Ui.Card);float lh=Ui.Px(25),y=r.y+Ui.Px(8);
   for(int i=0;i<4;i++,y+=lh){float a=f0[i],b=f1[i];bool same=figOld[i]==figNew[i],better=b>a;Color k=same?Ui.Text:better?Ui.Good:Ui.Bad;Ui.Write(new Rect(r.x+Ui.Px(12),y,Ui.Px(140),lh),figNames[i],Ui.Caption,Color.white);
    float vw=Ui.Px(168);Rect v=new Rect(r.xMax-vw-Ui.Px(10),y,vw,lh);Right(v,figNew[i],Ui.One,k);if(!same){float n=Ui.Wide(figNew[i],Ui.One);Right(new Rect(v.x,y,vw-n-Ui.Px(20),lh),figOld[i],Ui.Caption,Color.white);Ui.Icon(new Rect(v.xMax-n-Ui.Px(17),y,Ui.Px(14),lh),Ic.Right,Ui.Dim);}
    Rect t=new Rect(r.x+Ui.Px(152),y+lh*.5f-Ui.Px(3),v.x-r.x-Ui.Px(160),Ui.Px(6));if(t.width<8f)continue;Ui.Fill(t,Ui.Px(3),Ui.Quiet);if(!same&&better)Ui.Fill(new Rect(t.x,t.y,t.width*b,t.height),Ui.Px(3),Ui.Good);if(!same&&!better)Ui.Fill(new Rect(t.x,t.y,t.width*a,t.height),Ui.Px(3),Ui.Bad);Ui.Fill(new Rect(t.x,t.y,t.width*Mathf.Min(a,b),t.height),Ui.Px(3),Ui.Accent);}}
  void Footer(){GUILayout.Space(Ui.Px(6));GUILayout.BeginHorizontal();
   if(cost>0){if(cost<=Bench.Shop.Cash){if(Ui.Button(Ic.Cash,"Buy and fit  "+GarageBench.Money(cost),Ui.Primary,38f))pay=true;}else{bool en=GUI.enabled;GUI.enabled=false;Ui.Button(Ic.Lock,GarageBench.Money(cost-Bench.Shop.Cash)+" short",Ui.Primary,38f);GUI.enabled=en;}if(Ui.Button(Ic.Refresh,"Undo",null,38f))Bench.Undo();if(Ui.Button(Ic.Close,"Leave",null,38f))Leave();}
   else{if(Ui.Button(Ic.Check,"Done",Ui.Primary,38f))Leave();if(Ui.Button(Ic.Refresh,"Undo",null,38f))Bench.Undo();}
   GUILayout.EndHorizontal();Rect r=GUILayoutUtility.GetRect(1f,Ui.Px(20),Full);Ui.Write(r,cost>0?"What you haven't paid for stays here when you leave.":"Arrows and Enter work too, or a controller. Q and E: the pages. Esc: leave.",Ui.Caption,Color.white);}

  // ---- the lines ----
  void Row(BenchRow r,float w){switch(r.Kind){
    case BenchKind.Head:Ui.Section(r.Label,r.Icon);break;case BenchKind.Note:Ui.Hint(r.Tell!=null?r.Tell()??"":r.Label);break;
    case BenchKind.Kit:Kit(r);break;case BenchKind.Text:Written(r);break;case BenchKind.Saved:Saved(r);break;
    case BenchKind.Slide:if(r.Strip>0){Strip(r);break;}{float v=r.Get(),n=Ui.Slider(r.Label,v,r.Min,r.Max,r.Shown(),r.Hint,r.Def);if(n!=v)r.Set(Mathf.Round(n/.05f)*.05f);}break;
    case BenchKind.Pick:{Rect l=GUILayoutUtility.GetRect(1f,Ui.Px(24),Full);Ui.Write(new Rect(l.x+Ui.Px(8),l.y+Ui.Px(2),l.width,l.height),r.Label,Ui.One,Color.white);Ui.Tip(l,r.Hint);int v=r.At,n=Ui.Pills(v,r.Names,99,null,30f);if(n!=v)r.Set(n);if(r.Hint!=null)GUILayout.Label(r.Hint,Ui.Small);break;}
    case BenchKind.Colours:Colours(r,w);break;case BenchKind.Wheel:Wheel(r);break;case BenchKind.Part:Part(r);break;
    case BenchKind.Flip:{bool v=r.Get()>.5f,n=Ui.Switch(v,r.Label,r.Hint);if(n!=v)r.Set(n?1f:0f);break;}
    case BenchKind.Do:GUILayout.Space(Ui.Px(8));if(Ui.Button(r.Icon,r.Label,Ui.Ghost,32f))r.Push();break;}}
  void Colours(BenchRow r,float w){Vector3[] mix=r.Mix??GarageBench.Swatches;int n=mix.Length,per=Mathf.Clamp((int)((w-Ui.Px(12))/Ui.Px(38)),4,n);if(per<n)per=Mathf.Max(4,(n+1)/2>per?per:(n+1)/2);int lines=(n+per-1)/per;float s=Mathf.Min(Ui.Px(38),(w-Ui.Px(12))/per);Rect a=GUILayoutUtility.GetRect(1f,lines*s+Ui.Px(8),Full);int at=r.At;
   int over=-1;Vector2 m=Event.current.mousePosition;for(int i=0;i<n;i++){Rect q=new Rect(a.x+Ui.Px(6)+i%per*s,a.y+Ui.Px(4)+i/per*s,s,s);if(q.Contains(m)&&Ui.Hot(q))over=i;if(!Painting)continue;float d=s-Ui.Px(i==over?6:9);Rect c=new Rect(q.x+(s-d)*.5f,q.y+(s-d)*.5f,d,d);if(i==at)Ui.Fill(new Rect(q.x+1f,q.y+1f,s-2f,s-2f),s,Color.white);else Ui.Fill(new Rect(c.x-1f,c.y-1f,d+2f,d+2f),s,new Color(1f,1f,1f,.18f));if(i==at)Ui.Fill(new Rect(q.x+3f,q.y+3f,s-6f,s-6f),s,Ui.Back);Ui.Fill(c,s,GarageBench.Of(mix[i]));if(i==over&&r.MixNames!=null)Ui.Tip(q,r.MixNames[i]);}
   if(Click(a)&&over>=0)r.Set(over);}
  // v23: the wheel for the paint, beside a patch of the colour as it is.
  void Wheel(BenchRow r){Rect a=GUILayoutUtility.GetRect(1f,Ui.Px(140),Full);float d=Ui.Px(128);Rect w=new Rect(a.x+Ui.Px(12),a.y+Ui.Px(6),d,d);RmBuild b=Bench.Draft;float h=b.Hue,s=b.Sat;if(ColourWheel.Draw(w,ref h,ref s,b.Val)){b.Hue=h;b.Sat=s;if(b.Val<.12f)b.Val=.8f;b.Painted=true;Bench.Edits++;}
   if(!Painting)return;float x=w.xMax+Ui.Px(16);Ui.Write(new Rect(x,a.y+Ui.Px(8),a.xMax-x,Ui.Px(22)),r.Label,Ui.One,Color.white);Color c=Color.HSVToRGB(b.Hue,b.Sat,b.Val);c.a=1f;Rect q=new Rect(x,a.y+Ui.Px(36),Ui.Px(96),Ui.Px(40));Ui.Fill(new Rect(q.x-1f,q.y-1f,q.width+2f,q.height+2f),Ui.Px(8),new Color(1f,1f,1f,.3f));Ui.Fill(q,Ui.Px(8),c);Ui.Write(new Rect(x,a.y+Ui.Px(84),a.xMax-x,Ui.Px(20)),"Click or drag on the wheel.",Ui.Caption,Color.white);}
  // A strip of colours with the slider on it.
  Texture2D[] strips;Vector3 stripFor=-Vector3.one;readonly Color32[] line=new Color32[96];
  void Strips(){if(strips==null||strips[0]==null)strips=new[]{New(),New(),New()};Vector3 k=Bench.Mixing(page==CarPage?0:Of[page]);if(k==stripFor)return;bool all=stripFor.x<0f;stripFor=k;for(int s=all?0:1;s<3;s++){for(int i=0;i<96;i++){float f=i/95f;line[i]=s==0?Color.HSVToRGB(f>=1f?0f:f,.9f,1f):s==1?Color.HSVToRGB(k.x,f,Mathf.Max(.45f,k.z)):Color.HSVToRGB(k.x,k.y,f);}strips[s].SetPixels32(line);strips[s].Apply(false);}}
  static Texture2D New(){return new Texture2D(96,1,TextureFormat.RGBA32,false){name="RaceLab garage strip",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};}
  void Strip(BenchRow r){Rect a=GUILayoutUtility.GetRect(1f,Ui.Px(25),Full),b=GUILayoutUtility.GetRect(1f,Ui.Px(26),Full);Rect t=new Rect(a.x+Ui.Px(10),b.y+Ui.Px(3),a.width-Ui.Px(20),Ui.Px(14));
   if(Painting){Ui.Write(new Rect(a.x+Ui.Px(8),a.y+Ui.Px(3),a.width,Ui.Px(22)),r.Label,Ui.One,Color.white);if(r.Shown!=null)Right(new Rect(a.x,a.y+Ui.Px(3),a.width-Ui.Px(12),Ui.Px(22)),r.Shown(),Ui.One,Ui.AccentHot);if(r.Swatch!=null){Color c=r.Swatch();c.a=1f;Rect q=new Rect(a.xMax-Ui.Px(48),a.y+Ui.Px(5),Ui.Px(38),Ui.Px(16));Ui.Fill(new Rect(q.x-1f,q.y-1f,q.width+2f,q.height+2f),Ui.Px(6),new Color(1f,1f,1f,.3f));Ui.Fill(q,Ui.Px(6),c);}
    Ui.Fill(new Rect(t.x-2f,t.y-2f,t.width+4f,t.height+4f),Ui.Px(4),Ui.Quiet);if(strips!=null)Ui.Draw(t,strips[r.Strip-1],Color.white);}
   float v=r.Get(),n=GUI.HorizontalSlider(new Rect(t.x,t.y-Ui.Px(2),t.width,Ui.Px(20)),Mathf.Clamp(v,r.Min,r.Max),r.Min,r.Max,GUIStyle.none,Ui.Skin.horizontalSliderThumb);if(Math.Abs(n-v)>1e-4f)r.Set(n);}
  // Its place on the car, and what there is for it: the part it came with, the plain ones, those with a name (v23: only what they have; a shop sells more).
  void Part(BenchRow r){int p=(int)r.Part,at=r.At,due=0;int[] c=r.Codes();bool free=Bench.Shop.Free;if(at>=c.Length)return;if(c[at]>0)due=Bench.Price(r.Part,c[at]);RmUpgrade up=c[at]<0?RmStock.Of(-c[at]):null;Rect a=GUILayoutUtility.GetRect(1f,Ui.Px(30),Full);
   if(Painting){Ui.Icon(new Rect(a.x+Ui.Px(6),a.y+Ui.Px(6),Ui.Px(18),Ui.Px(22)),r.Icon,Ui.AccentHot);Ui.Write(new Rect(a.x+Ui.Px(32),a.y+Ui.Px(6),a.width*.6f,Ui.Px(22)),r.Label,Ui.One,Color.white);Right(new Rect(a.x,a.y+Ui.Px(6),a.width-Ui.Px(8),Ui.Px(22)),due>0?GarageBench.Money(due)+" to pay":up!=null?up.Name:RmTune.Levels[c[at]],due>0?Ui.One:Ui.Caption,due>0?Ui.Gold:Color.white);}
   GUILayout.Label(up!=null?up.Does:r.Hint,Ui.Small);int n=c.Length,per=n<=4?Mathf.Max(n,3):3,lines=(n+per-1)/per;float h=Ui.Px(44);Rect b=GUILayoutUtility.GetRect(1f,lines*h+Ui.Px(4),Full);float w=(b.width-Ui.Px(12))/per;int over=-1;Vector2 m=Event.current.mousePosition;bool can=r.Can==null||r.Can(0);
   for(int i=0;i<n;i++){Rect q=new Rect(b.x+Ui.Px(6)+i%per*w,b.y+i/per*h,w-Ui.Px(4),h-Ui.Px(4));if(q.Contains(m)&&Ui.Hot(q))over=i;if(!Painting)continue;bool on=i==at;int k=c[i],price=k>0?Bench.Price(r.Part,k):0;RmUpgrade u=k<0?RmStock.Of(-k):null;Ui.Fill(q,Ui.Px(7),on?due>0?new Color(.52f,.4f,.1f):Ui.Accent:Ui.Sunk);if(i==over&&!on&&can)Ui.Fill(q,Ui.Px(7),new Color(1f,1f,1f,.08f));
    string s=k==0?"as it comes":price>0?GarageBench.Money(price):u!=null?RmTune.Levels[u.Tier].ToLowerInvariant()+(free&&!Bench.Draft.HasUp(u.Id)?", free":""):free&&k>Bench.Draft.Own[p]?"free":"yours";Middle(new Rect(q.x+2f,q.y+Ui.Px(3),q.width-4f,Ui.Px(20)),u!=null?u.Name:RmTune.Levels[k],u!=null?Ui.Small:Ui.One,can||on?Color.white:Ui.Dim);Middle(new Rect(q.x,q.y+Ui.Px(21),q.width,Ui.Px(16)),s,Ui.Num,price>0?price<=Bench.Shop.Cash?Ui.Gold:Ui.Bad:on?Color.white:Ui.Dim);if(u!=null)Ui.Tip(q,u.Does);}
   if(Click(b)&&over>=0&&over!=at){if(can)r.Set(over);else Ui.Toast(r.Cant,Ui.Warn);}}

  // ---- the cars ----
  readonly List<VehicleInfo> shown=new List<VehicleInfo>();string shownFor;int shownTurn=-1;VehicleInfo[] all;string[] names,kinds;readonly List<int> index=new List<int>();
  void List(){VehicleInfo[] cars=RacerMode.AllCars();if(cars!=all){all=cars;names=new string[all.Length];kinds=new string[all.Length];for(int i=0;i<all.Length;i++)names[i]=all[i]!=null?GarageWindow.Nice(all[i]):"";shownFor=null;}
   int turn=RacerMode.ShopTurn*4096+Bench.Shop.Owned.Count+(Bench.Shop.AllCars||Bench.Shop.Free?1<<30:0);if(shownFor==search&&turn==shownTurn)return;shownFor=search;if(turn!=shownTurn){shownTurn=turn;Array.Clear(kinds,0,kinds.Length);}shown.Clear();index.Clear();string s=search.Trim();for(int i=0;i<all.Length;i++){if(all[i]==null||!Every&&!Bench.Shop.Has(all[i].name)||s.Length>0&&names[i].IndexOf(s,StringComparison.OrdinalIgnoreCase)<0&&all[i].name.IndexOf(s,StringComparison.OrdinalIgnoreCase)<0)continue;shown.Add(all[i]);index.Add(i);}if(focus>=shown.Count)focus=shown.Count-1;}
  void Cars(){GUILayout.BeginHorizontal();Rect g=GUILayoutUtility.GetRect(Ui.Px(24),Ui.Px(30),GUILayout.Width(Ui.Px(24)));Ui.Icon(g,Ic.Search,Ui.Dim);search=Ui.Field(search,"Find a car by its name",40);Rect n=GUILayoutUtility.GetRect(Ui.Px(76),Ui.Px(30),GUILayout.Width(Ui.Px(76)));Right(n,shown.Count+(shown.Count==1?" car":" cars"),Ui.Caption,Color.white);GUILayout.EndHorizontal();
   if(!Every){if(Ui.Button(Ic.Cash,"Way to a car shop",null,32f))todo=()=>ToDealer=true;bool mine=Bench.Shop.AllCars,now=Ui.Switch(mine,"Every car is mine","Every car of the city is yours to drive, as before there were dealers. Off: the ones you bought.");if(now!=mine)todo=()=>{Bench.Shop.AllCars=now;RacerMode.SaveShop();};}
   scroll[CarPage]=Ui.BeginScroll(scroll[CarPage]);float h=Ui.Px(48);Rect r=GUILayoutUtility.GetRect(1f,Mathf.Max(1,shown.Count)*h,Full);int over=-1;Vector2 m=Event.current.mousePosition;if(r.Contains(m)&&Ui.Hot(r))over=(int)((m.y-r.y)/h);
   if(Painting){if(shown.Count==0)Ui.Write(new Rect(r.x+Ui.Px(8),r.y,r.width,h),shown.Count==0&&search.Trim().Length==0?"No car of yours is in this city.":"No car of yours by that name.",Ui.Muted,Color.white);int a=Mathf.Max(0,(int)(scroll[CarPage].y/h)-1),z=Mathf.Min(shown.Count,a+(int)(viewH/h)+4);
    for(int i=a;i<z;i++){VehicleInfo v=shown[i];Rect q=new Rect(r.x,r.y+i*h,r.width,h-Ui.Px(4));bool on=v==Car;Ui.Fill(q,Ui.Px(8),on?new Color(Ui.Accent.r,Ui.Accent.g,Ui.Accent.b,.3f):i==over?Ui.CardHover:Ui.Card);if(i==focus&&keys)Mark(q);Rect t=new Rect(q.x+Ui.Px(6),q.y+Ui.Px(4),Ui.Px(58),q.height-Ui.Px(8));if(!Picture(t,v))Ui.Icon(new Rect(t.x,t.y,t.width,t.height),Ic.Car,Ui.Dim);
     int k=index[i];if(kinds[k]==null)kinds[k]=RacerMode.CarLine(v);CarFacts fact=CarBook.Of(v);float x=t.xMax+Ui.Px(10);if(fact!=null&&RmDraw.Badge(new Rect(x,q.y+Ui.Px(4),q.height-Ui.Px(8),q.height-Ui.Px(8)),fact.Maker,fact.Brand))x+=q.height;RmBuild b;bool built=Bench.Shop.Builds.TryGetValue(v.name,out b)&&!b.Stock;if(built)Ui.Icon(new Rect(q.xMax-Ui.Px(30),q.y,Ui.Px(18),q.height),Ic.Gear,Ui.Gold);Ui.Write(new Rect(x,q.y+Ui.Px(3),q.xMax-x-Ui.Px(36),Ui.Px(22)),names[k],Ui.One,Color.white);Ui.Write(new Rect(x,q.y+Ui.Px(24),q.xMax-x-Ui.Px(36),Ui.Px(16)),kinds[k],Ui.Caption,Color.white);}}
   if(Click(r)&&over>=0&&over<shown.Count){want=shown[over];focus=over;}Ui.EndScroll();if(Painting){viewH=GUILayoutUtility.GetLastRect().height;if(bring){bring=false;Bring(focus*h,(focus+1)*h);}}}
  static bool Picture(Rect r,VehicleInfo v){if(v.m_Atlas==null||string.IsNullOrEmpty(v.m_Thumbnail)||v.m_Atlas.texture==null)return false;ColossalFramework.UI.UITextureAtlas.SpriteInfo s=v.m_Atlas[v.m_Thumbnail];if(s==null||s.width<1||s.height<1)return false;float f=Mathf.Min(r.width/s.width,r.height/s.height),w=s.width*f,h=s.height*f;GUI.DrawTextureWithTexCoords(new Rect(r.x+(r.width-w)*.5f,r.y+(r.height-h)*.5f,w,h),v.m_Atlas.texture,s.region);return true;}

  // How much of the model takes a colour (its _ACIMap, made small and read back once for each model).
  static readonly Dictionary<string,float> shares=new Dictionary<string,float>();
  internal static float MaskShare(VehicleInfo v){float s;if(shares.TryGetValue(v.name,out s))return s;s=1f;RenderTexture t=null,was=RenderTexture.active;Texture2D o=null;
   try{Material m=v.m_material;Texture a=m!=null&&m.HasProperty("_ACIMap")?m.GetTexture("_ACIMap"):null;if(a!=null){t=RenderTexture.GetTemporary(64,64,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);Graphics.Blit(a,t);RenderTexture.active=t;o=new Texture2D(64,64,TextureFormat.RGB24,false,true);o.ReadPixels(new Rect(0f,0f,64f,64f),0,0);s=GarageBench.Share(o.GetPixels32());}}
   catch(Exception ex){Debug.LogWarning("[RaceLab] Garage, the paint of "+v.name+": "+ex.Message);}finally{RenderTexture.active=was;if(t!=null)RenderTexture.ReleaseTemporary(t);if(o!=null)UnityEngine.Object.Destroy(o);}shares[v.name]=s;return s;}
  // The strips' pictures go (the mode has ended, the city is left).
  internal void Free(){if(strips!=null)foreach(Texture2D t in strips)if(t!=null)UnityEngine.Object.Destroy(t);strips=null;stripFor=-Vector3.one;if(dyno!=null)UnityEngine.Object.Destroy(dyno);dyno=null;}
 }
}
