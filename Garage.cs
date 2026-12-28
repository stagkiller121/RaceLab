using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Racer classes (Need for Speed style) and per-racer stats. Each car model belongs to a class; when a car races it
 // rolls its own stats inside its class ranges, so no two racers drive the same. Edited in the garage window.
 public sealed class RacerClass {
  public string Name;public float TopMin,TopMax,Accel,Handling,Aggression;
  public RacerClass Copy(){return (RacerClass)MemberwiseClone();}
 }
 public sealed class RacerStats {public float Top,Accel,Handling,Aggression;public int Class;
  // v6: every racer also rolls its own car setup (0..1): Grip (tyres), Drift (how readily it hangs the tail out),
  // Brakes (how late and hard it brakes), Suspension (stiff = flat, soft = leans and dives).
  public float Grip=.6f,Drift=.5f,Brakes=.6f,Suspension=.5f,LastSpeed,AvoidAt;
  // Full-road driving (v6): where across the road this racer likes to run on straights (-1 left edge .. 1 right edge),
  // and how far it may move sideways from its lane right now (from the road it is on).
  public float LineBias,LatMin=-1.5f,LatMax=1.5f;public bool Verge;
  // The body's tilt and lift from the ground under its wheels (game sway units: x roll, y lift, z pitch).
  public Vector3 Body;
  // Driving state (simulation thread): sideways shift while overtaking, time held up, detour waypoint.
  public float Lateral,LateralTarget,SlowFor,DetourUntil;public ushort Blocker;public Vector3 Goal,Detour;public bool Detouring;public int Look;
  // Need for Speed behaviours: drift slip angle (body vs travel direction), nitro, slipstream, burnout launch.
  public float Slip,LastYaw,Rate,NitroUntil,LaunchUntil,RaceStart;public int Nitro;public bool Draft,HasTrue;public Quaternion TrueRotation;}
 public static class NfsRules {
  public const float MaxSlip=35f,NitroBoost=1.35f,NitroSeconds=3f,DraftBoost=1.08f,DraftRange=22f,LaunchSeconds=1.6f;
  // Slip angle (degrees) for a turn rate (degrees per frame) at a speed: fast bends kick the tail out, more with poor
  // handling; nothing below speed 4.
  public static float Slip(float yawRate,float speed,float handling){if(speed<4f)return 0f;return Mathf.Clamp(yawRate*speed*2.5f*(1.3f-handling),-MaxSlip,MaxSlip);}
  // With the car's setup: drifty cars on loose tyres slide much more, grippy ones stay planted.
  public static float Slip(float yawRate,float speed,float handling,float grip,float drift){return Mathf.Clamp(Slip(yawRate,speed,handling)*(.55f+.9f*drift)*(1.45f-.9f*grip),-MaxSlip,MaxSlip);}
  // Body roll in bends and dive / squat under braking and acceleration, more on soft suspension (game sway units).
  public static Vector3 Lean(float yawRate,float speed,float accel,float suspension){float soft=1.25f-suspension;return Vector3.ClampMagnitude(new Vector3(-yawRate*speed*.035f*soft,0f,-accel*.9f*soft),.6f);}
  // Nitro charges by class: Street 1, Tuner 2, Muscle 2, Exotic 3.
  public static int Charges(int racerClass){return racerClass<=0?1:racerClass>=3?3:2;}
  // Fire nitro on a straight at speed when a rival is ahead, or late in the race (small chance each look).
  public static bool WantsNitro(int charges,float yawRate,float speedRatio,bool rivalAhead,float raceSeconds,double roll){if(charges<=0||Math.Abs(yawRate)>.3f||speedRatio<.6f)return false;if(rivalAhead)return roll<.25;return raceSeconds>20f&&roll<.03;}
  public static float SpeedFactor(bool nitro,bool draft){return (nitro?NitroBoost:1f)*(draft?DraftBoost:1f);}
 }
 // Overtaking and shortcuts: racers pass slower cars through a free gap (adjacent or oncoming lane) and take detours
 // through other junctions when held up, instead of queueing behind traffic on one fixed route.
 // Racers use the whole road (v6, user: "make sure they are allowed to use the entire road, not just the one lane"):
 // the lane positions a racer steers along are moved sideways anywhere across the carriageway, both directions included.
 public static class LineRules {
  public const float CarHalf=1.1f,Junction=1.5f,Spacing=1.7f,Clear=2f,Verge=3f;
  // How far a car may move sideways from its lane: to either kerb (laneOffset = lane centre from the road centre, to the right).
  public static void Bounds(float laneOffset,float drivableHalf,out float min,out float max){Bounds(laneOffset,drivableHalf,0f,out min,out max);}
  // verge: open ground beside the road a racer may also use (roads without a sidewalk).
  public static void Bounds(float laneOffset,float drivableHalf,float verge,out float min,out float max){float h=Math.Max(0f,drivableHalf-CarHalf)+Math.Max(0f,verge);min=-h-laneOffset;max=h-laneOffset;if(min>max){min=max=0f;}}
  // Where a racer wants to be: on its route (its lane) give or take its own small offset; the rest of the road is for room.
  public static float Home(float bias,float min,float max){return Mathf.Clamp(Mathf.Clamp(bias,-1f,1f)*.8f,Math.Min(min,max),Math.Max(min,max));}
  // Body on the ground: nose down when the back wheels stand higher, right side up when the right wheels do; lift to the
  // wheels' average height. Angles in radians, in the game's sway units (x roll, y lift, z pitch).
  public static Vector3 Contact(float front,float back,float left,float right,float centreY,float halfLength,float halfWidth,float pitchNow){
   float pitch=Mathf.Atan2(back-front,2f*Math.Max(.5f,halfLength))-pitchNow,roll=Mathf.Atan2(right-left,2f*Math.Max(.5f,halfWidth));
   return new Vector3(Mathf.Clamp(-roll,-.45f,.45f),Mathf.Clamp((front+back+left+right)*.25f-centreY,-1.2f,1.2f),Mathf.Clamp(pitch,-.45f,.45f));}
  // The racer's own line on a straight: its bias across the whole road.
  public static float Cruise(float bias,float min,float max){return Mathf.Lerp(min,max,(Mathf.Clamp(bias,-1f,1f)+1f)*.5f);}
  // In a bend: towards the inside (right when turning right), more the faster and tighter.
  public static float Corner(float yawRate,float speed,float min,float max,float cruise){float k=Mathf.Clamp01(Math.Abs(yawRate)*speed/10f);return Mathf.Lerp(cruise,yawRate>0?max:min,k);}
  // Something on a line: within 2 m of it, from just behind to far enough ahead for the closing speed.
  public static bool Busy(float otherX,float otherZ,float line,float closing){float reach=Mathf.Clamp(28f+Math.Max(0f,closing)*2.5f,28f,90f);return Math.Abs(otherX-line)<Clear&&otherZ>-6f&&otherZ<reach;}
 }
 public static class PassRules {
  public const float Offset=3.3f,Ahead=32f,ReturnBehind=7f,ShiftPerFrame=.2f,HeldUp=4f,DetourMin=150f,DetourMax=350f,DetourSeconds=25f;
  // A car in my lane ahead, closer than 32 m and slower than me: worth passing.
  public static bool Blocking(float localX,float localZ,float mySpeed,float otherSpeed){return Math.Abs(localX)<2.2f&&localZ>2f&&localZ<Ahead&&otherSpeed<mySpeed*.85f+.2f;}
  // Something in the gap I want to use: within 1.9 m of the target line, from just behind me to well ahead.
  public static bool InGap(float localX,float localZ,float side){return Math.Abs(localX-side)<1.9f&&localZ>-7f&&localZ<Ahead+10f;}
  // The car I am passing is behind me: pull back in.
  public static bool Passed(float blockerLocalZ){return blockerLocalZ<-ReturnBehind;}
  public static float Step(float current,float target){return current<target?Math.Min(target,current+ShiftPerFrame):Math.Max(target,current-ShiftPerFrame);}
  // A detour junction: 150-350 m away, closer to the finish than I am, and not backwards.
  public static bool GoodDetour(float toNode,float nodeToGoal,float meToGoal,float headingDot){return toNode>=DetourMin&&toNode<=DetourMax&&nodeToGoal<meToGoal-50f&&headingDot>.2f;}
 }
 public static class RacerRules {
  // Speed units are the game's vehicle speed units (ordinary city driving is ~2-6; the old racer cap was 8).
  public const float MinTop=5f,MaxTop=20f; // v8: up from 14 (user: "Add a higher max speed limit for them")
  public static RacerClass[] Defaults(){return new[]{
   new RacerClass{Name="Street",TopMin=9f,TopMax=11f,Accel=.45f,Handling=.62f,Aggression=.45f},
   new RacerClass{Name="Tuner",TopMin=10f,TopMax=12f,Accel=.7f,Handling=.8f,Aggression=.6f},
   new RacerClass{Name="Muscle",TopMin=11f,TopMax=13.5f,Accel=.6f,Handling=.5f,Aggression=.75f},
   new RacerClass{Name="Exotic",TopMin=12.5f,TopMax=15f,Accel=.85f,Handling=.75f,Aggression=.55f}};}
  // Roll a racer inside the class: top speed uniform in range; acceleration/handling/aggression +-15%.
  public static RacerStats Roll(RacerClass c,int classIndex,double u1,double u2,double u3,double u4){
   float top=Mathf.Clamp(c.TopMin+(float)u1*Math.Max(0,c.TopMax-c.TopMin),MinTop,MaxTop);
   return new RacerStats{Class=classIndex,Top=top,Accel=Mathf.Clamp01(c.Accel*(float)(.85+.3*u2)),Handling=Mathf.Clamp(c.Handling*(float)(.85+.3*u3),.3f,.98f),Aggression=Mathf.Clamp01(c.Aggression*(float)(.85+.3*u4))};
  }
  // The car setup, around the class: grip follows handling, drift is the opposite tendency, brakes and suspension vary freely.
  public static void Setup(RacerStats s,double u1,double u2,double u3,double u4){s.Grip=Mathf.Clamp01(s.Handling*.8f+(float)u1*.35f-.1f);s.Drift=Mathf.Clamp01(1.1f-s.Grip+(float)(u2-.5)*.5f);s.Brakes=Mathf.Clamp01(.35f+(float)u3*.6f);s.Suspension=Mathf.Clamp01(.2f+(float)u4*.75f);}
  // A police pursuit car (v11; one roll for the game-driven units, Pursuits.PoliceStats, the engine's units and the
  // bench): a tuned saloon between the tuner and muscle classes - top speed 10.8-12.6 before the Top speed scale - quick,
  // grippy, little drift, strong brakes. u1-u3: rolls 0..1 for top speed, acceleration and handling.
  public static RacerStats Police(float u1,float u2,float u3){return new RacerStats{Class=1,Top=10.8f+u1*1.8f,Accel=.65f+u2*.2f,Handling=.72f+u3*.15f,Aggression=.7f,Grip=.75f,Drift=.35f,Brakes=.8f,Suspension=.6f};}
  // v27: the same, for the model it is (CarBook.Duty; null: as above). A patrol of class C does 10.2 to 11.4, one of class A 12.7 to 14.5: about what a racer of that class does.
  public static RacerStats Police(float u1,float u2,float u3,CarFacts f){if(f==null)return Police(u1,u2,u3);int c=Mathf.Clamp(f.Class,0,3);return new RacerStats{Class=1,Top=pTop[c]+u1*pMore[c],Accel=pPull[c]+u2*.12f,Handling=pHand[c]+u3*.1f,Aggression=.7f,Grip=pGrip[c],Drift=.35f,Brakes=pStop[c],Suspension=.6f};}
  static readonly float[] pTop={9.2f,10.2f,11.3f,12.7f},pMore={1.2f,1.2f,1.4f,1.8f},pPull={.48f,.58f,.7f,.83f},pHand={.62f,.7f,.76f,.83f},pGrip={.64f,.7f,.76f,.84f},pStop={.7f,.75f,.8f,.9f};
  // Target speed: top speed on straights; corners slow a racer according to handling (curve > .08 is a bend).
  public static float Target(RacerStats s,float curve){if(curve<=.08f)return s.Top;float bend=Mathf.Clamp01((curve-.08f)*4f);float corner=Mathf.Lerp(.45f,.9f,s.Handling*.6f+s.Grip*.4f);return s.Top*Mathf.Lerp(1f,corner,bend);}
  // Extra acceleration per frame (multiplier on velocity while below target).
  public static float Boost(RacerStats s){return 1f+.006f+.03f*s.Accel;}
  // Only add acceleration while the car is not braking (slower than last frame = the game is braking it for something).
  public static bool Accelerating(float speed,float lastSpeed,float top){return speed>.5f&&speed<top&&speed>=lastSpeed-.01f;}
  public const float WreckClosing=6f; // rolling into a wreck slower than this is a nudge, not a crash
  // Aggressive drivers brake later and leave smaller gaps.
  public static float Braking(float maxBraking,RacerStats s){return maxBraking*(1f+s.Aggression)*(.7f+.6f*s.Brakes);} // average brakes (.5) neutral
  public static float Gap(float maxDistance,RacerStats s){return maxDistance*(1f-.4f*s.Aggression);}
  // Losing control alone: percent per minute of racing, more at high speed (half the rate at 50% of top).
  // v13 (user: no "Crashing on their own" slider - "the AI can make mistakes depending on their handling and their
  // recklessness"): how often a game-driven racer loses it alone (percent a minute at its top speed) comes from its car's
  // handling and grip, its own aggression and the Recklessness setting - about 2% a minute for an average racer, as the
  // old slider's default; a planted car and a careful driver much less, a twitchy one with a reckless driver up to ~6%.
  public static float LossRate(RacerStats s){if(s==null)return 2f;float reckless=.55f+.45f*Mathf.Clamp(RaceDriver.Reckless,0f,2f);
   return 2f*Mathf.Lerp(1.6f,.5f,Mathf.Clamp01(s.Handling))*(.6f+.8f*Mathf.Clamp01(s.Aggression))*(1.3f-.6f*Mathf.Clamp01(s.Grip))*reckless/1.2f;}
  public static bool SelfCrash(float percentPerMinute,float speed,float top,float seconds,double roll){if(percentPerMinute<=0||top<=0)return false;float p=percentPerMinute/100f*seconds/60f*Mathf.Clamp(speed/top,0f,1.2f);return roll<p;}
  // Contact with another vehicle: overlap of two boxes (local x/z of the other car, half extents summed).
  public static bool Overlap(float localX,float localZ,float dy,float halfWidthSum,float halfLengthSum){return Math.Abs(dy)<2f&&Math.Abs(localX)<halfWidthSum*.9f&&Math.Abs(localZ)<halfLengthSum*.9f;}
  public const float CrashClosing=5f; // closing speed above which a contact is a crash
 }
 public static class Garage {
  static readonly object gate=new object();
  public static volatile RacerClass[] Classes=RacerRules.Defaults();
  static readonly Dictionary<string,int> classOf=new Dictionary<string,int>();
  static readonly string file=CitiesStreetRacing.Plat.Data("StreetRacing.garage");
  // Unassigned models: sports-looking names go to Exotic/Muscle/Tuner, everything else is Street.
  public static int ClassOf(string model){lock(gate){int c;if(classOf.TryGetValue(model,out c)&&c>=0&&c<Classes.Length)return c;}return Guess(model);}
  // The player has said themselves what it is.
  public static bool Assigned(string model){lock(gate)return model!=null&&classOf.ContainsKey(model);}
  public static int Guess(string model){string n=(model??"").ToLowerInvariant();if(n.Contains("sport")||n.Contains("super")||n.Contains("exotic")||n.Contains("lambo")||n.Contains("ferrari"))return 3;if(n.Contains("muscle")||n.Contains("mustang")||n.Contains("camaro")||n.Contains("charger"))return 2;if(n.Contains("gtr")||n.Contains("tuner")||n.Contains("civic")||n.Contains("supra")||n.Contains("evo"))return 1;return 0;}
  public static void Assign(string model,int c){lock(gate)classOf[model]=Math.Max(0,Math.Min(Classes.Length-1,c));}
  public static RacerStats Roll(string model,ref ColossalFramework.Math.Randomizer r){int c=ClassOf(model);RacerClass k=Classes[c];RacerStats s=RacerRules.Roll(k,c,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0);RacerRules.Setup(s,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0,r.Int32(10000u)/10000.0);s.LineBias=(r.Int32(2001u)/1000f-1f)*.85f;return s;}
  public static void ResetClasses(){Classes=RacerRules.Defaults();}
  // The class top speeds before v8 (8-9.5, 8.5-10, 9.5-11.5, 10.5-12.5): a garage file saved with them untouched.
  static bool Untouched(RacerClass[] list){float[] tops={8f,9.5f,8.5f,10f,9.5f,11.5f,10.5f,12.5f};if(list.Length!=4)return false;
   for(int i=0;i<4;i++)if(Math.Abs(list[i].TopMin-tops[i*2])>.001f||Math.Abs(list[i].TopMax-tops[i*2+1])>.001f)return false;return true;}
  public static void Read(){lock(gate){try{if(!File.Exists(file))return;using(BinaryReader r=new BinaryReader(File.OpenRead(file))){if(r.ReadInt32()!=1)return;int n=r.ReadInt32();if(n<1||n>16)return;RacerClass[] list=new RacerClass[n];
    for(int i=0;i<n;i++)list[i]=new RacerClass{Name=r.ReadString(),TopMin=Mathf.Clamp(r.ReadSingle(),RacerRules.MinTop,RacerRules.MaxTop),TopMax=Mathf.Clamp(r.ReadSingle(),RacerRules.MinTop,RacerRules.MaxTop),Accel=Mathf.Clamp01(r.ReadSingle()),Handling=Mathf.Clamp(r.ReadSingle(),.3f,.98f),Aggression=Mathf.Clamp01(r.ReadSingle())};
    if(Untouched(list))list=RacerRules.Defaults(); // v8: the old defaults never changed - the new, faster ones (the model assignments are kept)
    Classes=list;int m=r.ReadInt32();if(m<0||m>8192)return;classOf.Clear();for(int i=0;i<m;i++){string name=r.ReadString();int c=r.ReadInt32();if(c>=0&&c<n)classOf[name]=c;}}}catch(Exception ex){Debug.LogWarning("[StreetRacing] Garage: "+ex.Message);}}}
  public static void Save(){lock(gate){try{SafeFile.Binary(file,w=>{RacerClass[] list=Classes;w.Write(1);w.Write(list.Length);foreach(RacerClass c in list){w.Write(c.Name??"Class");w.Write(c.TopMin);w.Write(c.TopMax);w.Write(c.Accel);w.Write(c.Handling);w.Write(c.Aggression);}w.Write(classOf.Count);foreach(KeyValuePair<string,int> p in classOf){w.Write(p.Key);w.Write(p.Value);}});}catch(Exception ex){Debug.LogWarning("[StreetRacing] Garage save: "+ex.Message);}}}
 }
}
