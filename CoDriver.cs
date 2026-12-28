using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // The co-driver (v22): on a rally stage and on a long route the road is read to the player a few seconds ahead: "LEFT 4, LONG", "HAIRPIN RIGHT", "SHORTCUT LEFT".
 // Bends are graded 1 (walking pace) to 6 (nearly flat out) by how tight the racing line is in them; the notes are written once for each course.
 // Unity's thread; the course's arrays do not change once it is ready.
 public struct RoadNote {public float S,End;public int Side,Grade;public string Text;} // S..End: metres along the lap; Side -1 left, 1 right; Grade 1-6 a bend, 0 something else
 public static class CoDriver {
  public static volatile bool On=true;public const float Long=2500f; // a route this long has one
  static readonly float[] tight={14f,25f,38f,62f,105f,190f}; // the radius (m) up to which a bend is a 1, a 2 ...
  public static int Grade(float curve){float r=1f/Math.Max(1e-5f,Math.Abs(curve));for(int g=0;g<tight.Length;g++)if(r<tight[g])return g+1;return 0;}
  // The notes of a course: points n, distances s, curvature k (right +), slope up +.
  public static List<RoadNote> Write(float[] s,float[] k,float[] slope,int n){List<RoadNote> l=new List<RoadNote>();int i=0;const float least=1f/190f;
   while(i<n){if(Math.Abs(k[i])<least){i++;continue;}int side=k[i]>0f?1:-1,a=i,b=i;float most=0f,angle=0f,mostAt=s[i];for(int j=i;j<n&&s[j]-s[b]<14f;j++){if(k[j]*side<-least)break;float ds=j>0?s[j]-s[j-1]:0f;if(k[j]*side>=least){b=j;angle+=k[j]*side*ds;if(k[j]*side>most){most=k[j]*side;mostAt=s[j];}}}
    i=b+1;float len=s[b]-s[a],deg=angle*Mathf.Rad2Deg;if(deg<14f)continue;int g=Grade(most);if(g==0)continue;string t=deg>140f&&g<3?"HAIRPIN "+(side<0?"LEFT":"RIGHT"):(side<0?"LEFT ":"RIGHT ")+g;if(deg<=140f||g>=3){if(len>90f||deg>125f)t+=", LONG";else if(len>30f&&mostAt>s[a]+len*.66f&&Math.Abs(k[a+(b-a)/4])<most*.55f)t+=", TIGHTENS";}
    l.Add(new RoadNote{S=s[a],End=s[b],Side=side,Grade=g,Text=t});}
   // a crest that lifts the car: the slope falls away by a seventh within 16 m
   if(slope!=null){float last=-99f;for(int j=4;j+4<n;j++)if(slope[j-2]-slope[j+2]>.14f&&s[j]-last>60f){last=s[j];l.Add(new RoadNote{S=s[j]-6f,End=s[j]+6f,Text="JUMP"});}}
   l.Sort((x,y)=>x.S.CompareTo(y.S));return l;}
  // A course's shortcuts among them.
  public static void Shortcuts(List<RoadNote> l,RaceCourse k){RaceCourse[] c=k.Cuts;if(c!=null)for(int q=0;q<c.Length;q++){RaceCourse w=c[q];if(k.JokerRace&&q!=k.JokerAt)continue;float s=w.KnotMain[1]-(k.Closed?w.LapOf*k.LapLength:0f);int at=k.At(0,s);Vector3[] p=w.Way.P;Vector3 m=p[Math.Min(p.Length-1,p.Length/3+1)]-k.C[at];int side=Vector3.Dot(m,k.R[at])<0f?-1:1;l.Add(new RoadNote{S=s,End=s+12f,Side=side,Text=(k.JokerRace?"JOKER ":"SHORTCUT ")+(side<0?"LEFT":"RIGHT")});}l.Sort((x,y)=>x.S.CompareTo(y.S));}
  public static float Ahead(float u){return Math.Max(0f,u)*(2f+.06f*Math.Max(0f,u))+12f;} // so many metres before it a note is read
  // Which note is to be read at s (m along the lap) and speed u, -1 none.
  public static int Now(List<RoadNote> l,float s,float u,float lap){float ahead=Ahead(u);for(int i=0;i<l.Count;i++){float d=l[i].S-s,e=l[i].End-s;if(e<0f&&lap>0f){d+=lap;e+=lap;}if(e>=0f&&d<ahead&&(d>0f||e>(l[i].End-l[i].S)*.4f))return i;}return -1;}

  // ---- on the screen, in the player's seat ----
  static RaceCourse of;static RaceCourse[] cutsOf;static List<RoadNote> notes;static bool wanted;static int said=-1;static float saidAt;
  static bool wasOn=true;static readonly RaceCourse[] none=new RaceCourse[0];
  static bool Wanted(RaceCourse k){if(k.FinishAt<1e8f&&k.FinishAt>Long)return true;int dirt=0;for(int i=0;i<k.LapPoints;i++)if(k.Dirt!=null&&k.Dirt[i])dirt++;return dirt*4>k.LapPoints;}
  internal static void Forget(){of=null;cutsOf=null;notes=null;said=-1;}
  internal static void Paint(ushort car){if(car==0||!RaceEngine.IsPlayer(car))return;RaceCourse k=RaceEngine.CourseOf(car);if(k==null||!k.Ready||!On&&!k.JokerRace)return;RaceCourse[] cuts=k.JokerRace&&k.JokerAt<0?none:k.Cuts; /* (a joker race: where the marked way goes off is always said) */
   if(k!=of||cuts!=cutsOf||On!=wasOn){of=k;cutsOf=cuts;wasOn=On;said=-1;bool bends=On&&Wanted(k);wanted=bends||k.JokerRace;notes=null;if(wanted){notes=bends?Write(k.S,k.K,k.Grade,k.Closed?k.LapPoints:k.Count):new List<RoadNote>();if(ShortcutWork.On||k.JokerRace)Shortcuts(notes,k);}}
   if(!wanted||notes==null||notes.Count==0)return;float s=RaceEngine.OwnS(car),u=Math.Abs(RaceEngine.Speed(car));if(s<0f||s>k.FinishAt)return;float lap=k.Closed?k.LapLength:0f;if(lap>1f)s-=Mathf.Floor(s/lap)*lap;int i=Now(notes,s,u,lap);if(i<0){said=-1;return;}
   if(i!=said){said=i;saidAt=Time.unscaledTime;}RoadNote n=notes[i];float z=Hud.K,w=Mathf.Max(190f*z,Hud.Wide(n.Text,30f)+96f*z),h=54f*z;Rect r=new Rect(Mathf.Round((Screen.width-w)*.5f),Mathf.Round(Screen.height*.17f),w,h);Color c=n.Grade==0?Ui.Info:n.Grade<3?Ui.Bad:n.Grade<5?Ui.Warn:Ui.Good;
   Hud.Panel(r,c,.8f);if(n.Side!=0)Arrow(new Rect(n.Side<0?r.x+16f*z:r.xMax-46f*z,r.y+12f*z,30f*z,30f*z),n.Side,c);Hud.Text(new Rect(r.x+(n.Side<0?40f*z:0f),r.y,r.width-(n.Side!=0?40f*z:0f),h),n.Text,30f,Color.white,TextAnchor.MiddleCenter);
   int j=i+1;if(j<notes.Count&&notes[j].S-notes[i].End<60f)Hud.Text(new Rect(r.x,r.yMax+2f*z,r.width,20f*z),notes[j].Text,15f,Ui.Dim,TextAnchor.MiddleCenter);}
  // Two bars, a point: << or >>, by rectangles turned about its middle.
  static void Arrow(Rect r,int side,Color c){Matrix4x4 m=GUI.matrix;float t=r.height*.22f;for(int q=0;q<2;q++){float x=r.x+r.width*(side<0?.28f+.4f*q:.72f-.4f*q);for(int up=-1;up<=1;up+=2){Rect b=new Rect(x-r.height*.3f,r.center.y-t*.5f+up*r.height*.19f,r.height*.6f,t);GUIUtility.RotateAroundPivot(up*side*45f,b.center);Ui.Fill(b,t*.4f,c);GUI.matrix=m;}}}
 }
}
