using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer mode: the garage (v20) - the player's builds (RacerModeTune.cs) on the cars, the garage buildings in the city
 // (GaragePrefab.cs) and the screen where a car is painted and tuned.
 public sealed partial class RacerMode {
  internal static RmGarage Shop=new RmGarage();static int oldPaint;static bool readShop;
  static readonly Color[] OldPaints={Color.white,new Color(.85f,.07f,.06f),new Color(1f,.42f,.03f),new Color(1f,.8f,.05f),new Color(.15f,.65f,.18f),new Color(.05f,.55f,.75f),new Color(.07f,.16f,.7f),new Color(.4f,.1f,.6f),new Color(.95f,.25f,.55f),new Color(.06f,.06f,.07f),new Color(.6f,.62f,.66f)};
  bool garage;int won; /* garage: its screen is open. won: the prize of the race just finished */
  static string shopFile{get{return Plat.Data("RaceLabGarage.cfg");}}
  internal static void ReadShop(){if(readShop)return;readShop=true;Read();ReadCareer();try{if(File.Exists(shopFile))Shop=RmGarage.Read(File.ReadAllLines(shopFile));
   else if(oldPaint>0&&oldPaint<OldPaints.Length&&Model.Length>0){Color c=OldPaints[oldPaint];RmBuild b=new RmBuild{Model=Model,Painted=true};Color.RGBToHSV(c,out b.Hue,out b.Sat,out b.Val);Shop.Keep(b);} /* (v19 had eleven paints; kept at once: the old setting is gone with the next save) */}catch(Exception ex){Debug.LogWarning("[RaceLab] Garage: "+ex.Message);try{File.Copy(shopFile,shopFile+".old",true);}catch(Exception){} /* (a garage that couldn't be read isn't lost with the next save) */}if(Shop.Old&&Shop.Owned.Count==0&&!Shop.AllCars)FirstCars();GarageDrive.Publish(Shop);}
  // v21: from before there were dealers: every car the player has worked on is theirs, and the one they drive.
  static void FirstCars(){foreach(string n in Shop.Builds.Keys)if(n.Length>0)Shop.Owned.Add(n);if(Model.Length>0)Shop.Owned.Add(Model);if(Shop.Owned.Count>0)SaveShop();}
  internal static int ShopTurn; // goes up whenever the garage was changed for good: lists made from it are made again
  internal static void SaveShop(){ShopTurn++;GarageDrive.Publish(Shop);RacerMode m=On?Me:null;RmWork was=m!=null?m.pace.Turn(RmWork.Files):RmWork.After;try{SafeFile.Lines(shopFile,Shop.Write());}catch(Exception ex){Debug.LogWarning("[RaceLab] Garage: "+ex.Message);}finally{if(m!=null)m.pace.Mark(was);}}
  // The one place a car's numbers are made: whatever builds a car for the player or the police asks here.
  static RmSpec SpecOf(VehicleInfo v,bool cop,RmBuild b){return RmTune.Apply(Stock(v,cop),b,b!=null&&Shop.Free);}
  // A car's colour as the camera sees it now (pearl runs into its second colour as the car is seen from the side).
  static Color PaintOf(Ride r){if(r.B==null)return r.Paint;if(r.B.Finish!=RmFinish.Pearl&&(r.B.Look.At(Lk.Wrap)==0||r.B.Look.At(Lk.Coat)!=3))return r.B.Paint(r.Paint,0f);RenderManager.CameraInfo k=RenderManager.instance.CurrentCameraInfo;return r.B.Paint(r.Paint,k==null?0f:GarageBench.Flip(r.C.P,r.C.Forward,k.m_position));}
  void Swap(VehicleInfo v){if(!Shop.Has(v.name)){Popup("THAT CAR ISN'T YOURS - BUY IT AT A CAR SHOP",2.4f,new Color(1f,.75f,.3f));return;}if(me.Law.Chased&&Shop.Has(me.Info.name)){if(menu)ShutMenu();/* (the words are on the driving screen) */Popup("LOSE THE POLICE FIRST",2f,PoliceBlue);return;} /* (no way out of a chase; one that was lost or taken away is left all the same) */DealLogged();Model=v.name;Vector3 p=me.C.P;float y=me.C.Yaw;Ride old=me;me=Make(v,Own(v),p+Vector3.up*.2f,y,PlayerName,null,false,Shop.For(v.name));me.Law=old.Law;Drop(old);rides.Remove(me);rides.Insert(0,me);city.Player=me.C;Shine(v);}

  // (for the garage's screen outside this class)
  internal static RmSpec SpecFor(VehicleInfo v,RmBuild b){return SpecOf(v,false,b);}
  internal static CarType TypeFor(VehicleInfo v){return TypeOf(v,false);}
  internal static VehicleInfo[] AllCars(){return Cars();}
  internal static VehicleInfo TheCar(){return Chosen();}
  internal static Color Factory(VehicleInfo v){return Own(v);}

  // ---- the buildings ---- (listed once a second, a gold light on each forecourt, dots on the map)
  static readonly Color GarageGold=new Color(1f,.76f,.16f,1f);
  sealed class Forecourt {internal GarageCity.Spot At;internal GameObject Light;}
  readonly List<Forecourt> forecourts=new List<Forecourt>();readonly List<GarageCity.Spot> found=new List<GarageCity.Spot>();float garagesAt=-9f;
  void LookForGarages(){garagesAt=Time.unscaledTime;GarageCity.Find(found);for(int k=forecourts.Count-1;k>=0;k--){bool there=false;foreach(GarageCity.Spot s in found)if(s.Id==forecourts[k].At.Id&&(s.Mark-forecourts[k].At.Mark).sqrMagnitude<.25f)there=true;if(!there){Dim(forecourts[k]);forecourts.RemoveAt(k);}}
   foreach(GarageCity.Spot s in found){bool known=false;foreach(Forecourt f in forecourts)if(f.At.Id==s.Id)known=true;if(!known)forecourts.Add(new Forecourt{At=s});}}
  // Its light goes, and the material the light had for itself (never the one all beams are made from).
  void Dim(Forecourt f){if(f.Light==null)return;Renderer r=f.Light.GetComponent<Renderer>();Material m=r!=null?r.sharedMaterial:null;Destroy(f.Light);f.Light=null;if(m!=null&&m!=beamMat&&m.name.EndsWith("(Instance)",StringComparison.Ordinal))Destroy(m);}
  void Garages(float dt){if(Time.unscaledTime-garagesAt>1f)LookForGarages();bool lit=phase==Phase.Roam;foreach(Forecourt f in forecourts){bool near=lit&&(f.At.Mark-me.C.P).sqrMagnitude<900f*900f;
    if(near&&f.Light==null){f.Light=Beam(new Color(GarageGold.r,GarageGold.g,GarageGold.b,.26f),3.4f,46f);if(f.Light!=null)f.Light.transform.position=f.At.Mark+Vector3.up*22f;}/* (Beacons tints it) */if(f.Light!=null&&f.Light.activeSelf!=near)f.Light.SetActive(near);}}
  // Gold dots on the street map; the nearest one stays at its edge, to be found.
  void MapGarages(){if(phase!=Phase.Roam)return;Forecourt best=null;float d=1e18f;foreach(Forecourt f in forecourts){float q=(f.At.Mark-me.C.P).sqrMagnitude;if(q<d){d=q;best=f;}}foreach(Forecourt f in forecourts)map.Dot(f.At.Mark,4.6f,GarageGold,f==best);}
  // Is there a garage this close? (Races start somewhere else.)
  bool NearGarage(Vector3 at,float r){if(Time.unscaledTime-garagesAt>5f)LookForGarages();foreach(Forecourt f in forecourts){Vector3 d=f.At.Mark-at;if(d.x*d.x+d.z*d.z<r*r)return true;}CimTry(CimHome);if(cimHas&&RmMath.Flat(cimMark-at).sqrMagnitude<r*r)return true;return NearDealer(at,r);}
  // The player has stopped (all but) on a garage's forecourt.
  bool AtGarage{get{if(phase!=Phase.Roam||me==null||me.C.Speed>4f)return false;foreach(Forecourt f in forecourts){Vector3 d=f.At.Mark-me.C.P;if(d.x*d.x+d.z*d.z<5f*5f&&Math.Abs(d.y)<4f)return true;}return false;}}
  // The neon of every garage takes the paint of the racer's car.
  internal static void Shine(VehicleInfo v){if(v==null)return;Color c=GarageBench.Neon(Shop.For(v.name).Paint(Own(v),0f));if(c==GaragePrefab.Accent)return;GaragePrefab.Accent=c;GarageCity.Repaint();}

  // ---- the screen ----
  GarageDesk desk;UiWindow shopWindow;Action shopBody;Func<Vector2,bool> beside;Light keyLamp,backLamp;float shopTilt,shopFree=1f;
  bool shopAsk; // it is a car shop's workshop that opens
  internal void OpenGarage(){if(!On||garage||me==null||city==null)return;if(phase!=Phase.Roam){Popup("FINISH OR LEAVE THE RACE FIRST",2f,new Color(1f,.75f,.3f));return;}if(me.Law.Chased){Popup("LOSE THE POLICE FIRST",2f,new Color(.6f,.72f,1f));return;}
   if(me.Duty)DutyEnd(null);TestDone(false);menu=false;me.Law.Clear(0f);me.In=new RmInput();bool fit=homeAsk||AtGarage||AtHome||Mp.Guest; /* (v35: a guest has no home in this city) */Rest();if(desk==null){desk=new GarageDesk{Choose=PickCar,Fitted=SaveShop};shopBody=()=>desk.Body(shopWindow.Inner);beside=p=>shopWindow==null||!shopWindow.Rect.Contains(p);}
   desk.Open(me.Info,shopAsk?2:0,shopAsk,fit&&!shopAsk);desk.Yaw=RmMath.Wrap(me.C.Yaw+Mathf.PI*.8f);shopTilt=desk.Tilt;shopFree=1f;garage=true;foreach(Forecourt f in forecourts)if(f.Light!=null)f.Light.SetActive(false);} /* (Garages lights them again) */
  // At rest on its wheels: nothing moves while the garage is open.
  void Rest(){RmCar c=me.C;RmInput still=new RmInput{Hand=true};c.Stop();for(int k=0;k<360&&(k<30||!c.Grounded||Math.Abs(c.V.y)>.1f);k++)c.Step(still,city,1f/120f);if(!c.Sane)c.Put(safe+Vector3.up*.3f,safeYaw);c.Stop();c.Hits.Clear();}
  void PickCar(VehicleInfo v){if(!Shop.Has(v.name))return;bool back=desk.Bench.Leave();SaveShop();Swap(v);Save();Rest();desk.Load(v);me.B=desk.Bench.Draft;if(back)Ui.Toast("The parts not paid for went back",Ui.Warn);}
  // The car as its build is now: numbers, a full tank and no dents.
  internal void Refit(){if(me==null||phase!=Phase.Roam)return;me.B=Shop.For(me.Info.name);me.C.S=SpecOf(me.Info,false,me.B);me.C.Shots=me.C.S.Shots;Repair(me);}
  // Something was bolted on, or it was painted, at a car shop: its numbers anew, its dents and what is in its tank as they were.
  void Bolted(){if(me==null)return;int had=me.C.S.Shots,shots=me.C.Shots;me.B=Shop.For(me.Info.name);me.C.S=SpecOf(me.Info,false,me.B);me.C.Shots=Mathf.Clamp(shots+Math.Max(0,me.C.S.Shots-had),0,me.C.S.Shots);}
  void CloseGarage(){garage=false;GUIUtility.keyboardControl=0;bool back=desk.Bench.Leave();SaveShop();Refit();Save();Shine(me.Info);Lamps(false);haveCam=false;if(back)Popup("THE PARTS NOT PAID FOR WENT BACK",2.2f,new Color(1f,.8f,.4f));}
  // The mode ends: whatever was open is left as by its own button, and everything made here goes.
  void LeaveGarage(){if(halling)HallClose();LeaveDealer();if(garage&&desk!=null){garage=false;GUIUtility.keyboardControl=0;desk.Bench.Leave();SaveShop();if(me!=null)Shine(me.Info);}garage=false;Lamps(false);if(desk!=null)desk.Free();foreach(Forecourt f in forecourts)Dim(f);forecourts.Clear();garagesAt=-9f;}
  void Lamps(bool on){if(!on){if(keyLamp!=null)Destroy(keyLamp.gameObject);if(backLamp!=null)Destroy(backLamp.gameObject);keyLamp=backLamp=null;return;}if(keyLamp==null)keyLamp=Lamp(new Color(1f,.95f,.88f));if(backLamp==null)backLamp=Lamp(new Color(.72f,.83f,1f));}
  static Light Lamp(Color c){Light l=new GameObject("RaceLab garage lamp").AddComponent<Light>();l.type=LightType.Point;l.range=16f;l.shadows=LightShadows.None;l.color=c;l.intensity=0f;return l;}
  // Round the car, in the room the window leaves free, never through a wall: where one is in the way it looks from higher up.
  void GarageCamera(){if(halling){HallTick();return;}if(dealing){DealerTick();return;}if(desk==null||desk.Car==null){garage=false;Camera_(0f);return;}if(!UIView.HasModalInput())desk.Tick(beside);if(desk.Done){CloseGarage();Camera_(0f);return;}if(desk.ToDealer){CloseGarage();FindShop();Camera_(0f);return;}me.B=desk.Bench.Draft;
   Camera cam=Camera.main;if(cam==null)return;RmCar c=me.C;Vector3 size=c.S.Size,mid=c.P+Vector3.up*(size.y*.5f);float ut=Mathf.Clamp(Time.unscaledDeltaTime,0f,.1f),dist=desk.Dist*Mathf.Max(size.z,3.4f)*1.1f;const float fov=42f;
   float aside=shopWindow==null?0f:GarageBench.Aside(shopWindow.Rect.x,shopWindow.Rect.xMax,Screen.width),wide=Mathf.Tan(fov*.5f*Mathf.Deg2Rad)*Mathf.Max(.5f,cam.aspect);Vector3 arm=Vector3.zero;Quaternion q=Quaternion.identity;float tilt=desk.Tilt,free=0f,best=-1f;
   for(int k=0;k<4;k++){float t=Mathf.Min(1.25f,desk.Tilt+k*.28f);Vector3 a=Arm(desk.Yaw,t,dist,aside*wide);float f=city.Clear(c,mid,a);if(f>best+.08f){best=f;tilt=t;}if(f*dist>=size.z*.8f)break;}
   shopTilt=Mathf.MoveTowards(shopTilt,tilt,ut*1.6f);if(Math.Abs(shopTilt-desk.Tilt)<.25f&&tilt==desk.Tilt)shopTilt=desk.Tilt; /* (the player's own hand isn't slowed) */arm=Arm(desk.Yaw,shopTilt,dist,aside*wide);free=city.Clear(c,mid,arm);shopFree=free<shopFree?free:Mathf.MoveTowards(shopFree,free,ut*1.2f);
   q=RmMath.Axis(Vector3.up,desk.Yaw)*RmMath.Axis(Vector3.right,shopTilt);Vector3 at=mid+arm*shopFree;float y,g;if(city.Ground(c,at+Vector3.up*.6f,1.2f,out y,out g)&&at.y<y+.3f)at.y=y+.3f;if(at.y<c.P.y+.3f)at.y=c.P.y+.3f;if(!RmMath.Ok(at)||!RmMath.Ok(desk.Yaw)||!RmMath.Ok(shopTilt))return;
   cam.rect=CameraController.kFullScreenRect;cam.nearClipPlane=.25f;cam.fieldOfView=fov;cam.transform.position=at;cam.transform.rotation=q;camPos=at;Lamps(true);float power=(SimulationManager.instance.m_isNightTime?2.3f:.9f)*StageLight.Level;{Quaternion own=RmView.Back(c.Rot);desk.View=new RmView{Ok=true,Eye=own*(at-c.P),Rot=own*q,K=Screen.height*.5f/Mathf.Tan(fov*.5f*Mathf.Deg2Rad),Mid=new Vector2(Screen.width*.5f,Screen.height*.5f)};}Vector3 over=Vector3.up*(size.y+2.2f);keyLamp.transform.position=c.P+over+(q*Vector3.right)*2.6f-(q*Vector3.forward)*3.4f;keyLamp.intensity=power;backLamp.transform.position=c.P+over-(q*Vector3.right)*3.6f+(q*Vector3.forward)*2.2f;backLamp.intensity=power*.75f;}
  static Vector3 Arm(float yaw,float tilt,float dist,float aside){Quaternion q=RmMath.Axis(Vector3.up,yaw)*RmMath.Axis(Vector3.right,tilt);return -(q*Vector3.forward)*dist-(q*Vector3.right)*(dist*aside);}
  void GarageScreen(){if(halling){HallScreen();return;}if(dealing){GUI.depth=-10;if(dealer!=null&&!dealer.Show())dealer.Esc();return;}if(desk==null||desk.Car==null)return;if(shopWindow==null)shopWindow=new UiWindow(984350,"Garage",new Rect(28f,60f,570f,930f),570f,440f,420f){Icon=Ic.Garage};GUI.depth=-10;if(!shopWindow.Draw(shopBody))desk.Leave();}
 }
}
