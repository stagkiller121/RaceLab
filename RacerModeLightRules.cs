using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // The rules of a car's lamps while it is driven (v22). No Unity calls.
 public static class LightRules {
  // Which headlight a knock breaks: 0 none, 1 left, 2 right; never both. along, across: where on the car it was, from its middle, + forward and right; kind: 0 a wall, 1 a car; had: what is broken already.
  public static int Breaks(float along,float across,float halfLong,float halfWide,float speed,byte kind,int had){return had!=0||kind>1||!(speed>10f)||!(along>halfLong*.5f)||!(Mathf.Abs(across)>halfWide*.3f)?0:across<0f?1:2;}
  // How far off the police see a car that drives without lights, against one with: half as far, at night only.
  public static float Reach(bool dark,float night){return dark&&night>.35f?.5f:1f;}
  // The bend of a way (kc: 1/m every step metres, + right) from `along` on, over the next `ahead` metres: how far round it goes.
  public static float Bend(float[] kc,float step,float along,float ahead){if(kc==null||kc.Length==0||!(step>0f)||!(along>=0f)||!(ahead>0f))return 0f;float s=0f;int a=(int)(along/step),b=Math.Min(kc.Length-1,(int)((along+ahead)/step));for(int i=a;i<=b;i++)s+=kc[i]*step;return s;}
  // The side to blink for that: from 40 degrees on, and till the last 12 of them. -1 left, 1 right.
  public static int Turning(float bend,int now){float least=now!=0?.21f:.7f;return bend>least?1:bend<-least?-1:0;}
  // The side the player's own wheel asks for: a slow turn, not a slide and not a bend at speed.
  public static int Asks(float steer,float speed,bool reverse,bool slide){return !reverse&&!slide&&speed>1.5f&&speed<14f&&Mathf.Abs(steer)>.45f?steer>0f?1:-1:0;}
  // On after a moment, off a little later: t counts.
  public static int Hold(int now,int want,ref float t,float dt){if(want==now){t=0f;return now;}t+=dt;if(t<(now==0?.22f:.7f))return now;t=0f;return want;}
  public static bool Blink(float clock){return Mathf.Repeat(clock,.72f)<.4f;}
 }
 // Another engine's sound in a car: bought once for a car, kept in the career's notes ("lamps.engine.<car>" = 1 + which; nothing: as it comes).
 public static class EngineSwap {
  public const int Price=1500;public static readonly EngineVoice[] Voices={EngineVoice.Four,EngineVoice.Six,EngineVoice.Eight,EngineVoice.Twin};
  public static readonly string[] Names={"As it comes","Four cylinders","Six cylinders","Eight cylinders","Big twin"};
  public static string Key(string model){return "lamps.engine."+(model??"").Replace('=','~');}
  public static int At(RmCareer c,string model){int n=c.Num(Key(model));return n<0||n>Voices.Length?0:n;}
  public static EngineVoice Voice(int at,EngineVoice own){return at<1||at>Voices.Length?own:Voices[at-1];}
  // Paid for and put in; its own back in costs nothing. False: not enough money, and nothing changes.
  public static bool Fit(RmCareer c,RmGarage s,string model,int at){if(at<0||at>Voices.Length||string.IsNullOrEmpty(model))return false;if(at==At(c,model))return true;if(at>0&&!s.Spend(Price))return false;if(at==0)c.Set(Key(model),(string)null);else c.Set(Key(model),at);return true;}
 }
}
