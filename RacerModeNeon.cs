using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // v30: the look of the instruments, from pictures the player made (cut by MakeHud.py; they lie in the DLL). What glows in them was
 // taken off the metal and is drawn over it in a color of its own, so it can follow the revs, the police and the player's taste.
 // One picture a frame is read when the mode opens; until all are there, and with the switch off, the plain instruments are drawn.
 public enum RmPiece {Dial,Tube,Needle,Bottles,Ring,RingLight,Panel,PanelLight,Icons,Splash,SplashWhite,Letters,Cracks,Mud,Snow,Drops,Beads}
 public static class RmNeon {
  public const int Kinds=17,Hud=12; // the first 12 are the instruments', the others lie on the lens
  static readonly Texture2D[] made=new Texture2D[Kinds];static int next;static bool bad;
  public static string Name(RmPiece p){return "RaceLab.Hud."+p.ToString().ToLowerInvariant()+".png";}
  public static Texture2D Get(RmPiece p){return made[(int)p];}
  public static bool On{get{return RmMore.On(Mo.Neon)&&(RmDraw.Probe!=null||next>=Hud&&!bad);}}
  // One more of them, from the DLL. (main thread, while the screen is drawn)
  internal static void Tick(){if(next>=Kinds)return;int k=next++;try{using(Stream s=typeof(RmNeon).Assembly.GetManifestResourceStream(Name((RmPiece)k))){if(s==null)throw new Exception("not in the DLL");byte[] b=new byte[s.Length];int n=0,g;while(n<b.Length&&(g=s.Read(b,n,b.Length-n))>0)n+=g;bool mips=k<Hud&&(RmPiece)k!=RmPiece.Tube;
     Texture2D t=new Texture2D(2,2,TextureFormat.RGBA32,mips){name="RaceLab "+(RmPiece)k,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,filterMode=mips?FilterMode.Trilinear:FilterMode.Bilinear};if(!t.LoadImage(b,true)){UnityEngine.Object.Destroy(t);throw new Exception("no picture");}t.wrapMode=TextureWrapMode.Clamp;made[k]=t;}}
   catch(Exception ex){if(k<Hud)bad=true;Debug.LogWarning("[RaceLab] Racer mode, the picture "+(RmPiece)k+": "+ex.Message);}}
  internal static void Free(){for(int i=0;i<Kinds;i++){if(made[i]!=null)UnityEngine.Object.Destroy(made[i]);made[i]=null;}next=0;bad=false;}

  // ---- the player's color ----
  public static readonly string[] Tones={"cyan","blue","purple","pink","green","orange","red","white"};
  static readonly Color[] tone={new Color(.10f,.94f,.96f),new Color(.25f,.55f,1f),new Color(.66f,.36f,1f),new Color(1f,.2f,.72f),new Color(.3f,1f,.42f),new Color(1f,.6f,.16f),new Color(1f,.26f,.2f),new Color(.93f,.97f,1f)};
  static int which;public static int Which{get{return which;}set{which=Mathf.Clamp(value,0,Tones.Length-1);}}public static Color Tone{get{return tone[which];}}

  // ---- drawing ---- uv: the part of the picture (0-1, from below); deg: turned about mid, clockwise
  public static readonly Rect All=new Rect(0f,0f,1f,1f);
  public static void Put(RmPiece p,Rect r,Rect uv,Color c,float deg=0f,Vector2 mid=default(Vector2)){if(!(c.a>.004f)||!RmMath.Ok(deg)||!(r.width>0f)||!(r.height>0f)||!RmMath.Ok(r.x+r.y+r.width+r.height)||!RmMath.Ok(c.r+c.g+c.b))return;
   if(RmDraw.Probe!=null){RmDraw.Probe.Add(new RmMark{Kind='N',R=r,What=(int)p,C=c,Deg=deg,Mid=mid,Uv=uv,T=""});return;}
   if(Event.current.type!=EventType.Repaint)return;Texture2D t=made[(int)p];if(t==null)return;Color o=GUI.color;Matrix4x4 m=GUI.matrix;if(deg!=0f)GUIUtility.RotateAroundPivot(deg,mid);GUI.color=c;GUI.DrawTextureWithTexCoords(r,t,uv);if(deg!=0f)GUI.matrix=m;GUI.color=o;}
  public static void Put(RmPiece p,Rect r,Color c){Put(p,r,All,c);}
  // One of the eight: 0 alley, 1 weaving, 2 drifting, 3 ram bumper, 4 shield, 5 nitro, 6 steering wheel, 7 siren.
  public static void Icon(Rect r,int i,Color c){if(i>=0&&i<8)Put(RmPiece.Icons,r,new Rect(i/8f,0f,.125f,1f),c);}
  // What somebody is known for, as one of them (-1: nothing).
  public static int IconOf(RmStyle s){return s==RmStyle.None?-1:(int)s-1;}

  // The tube of light round the gauge, from -159.3 degrees on, f of its 318; R: the radius of the gauge's rim.
  public const float TubeFrom=-159.3f,TubeAll=318.1f;const float Fine=90f/32f;
  public static int Steps(float f){return f>0f?Mathf.Clamp(Mathf.RoundToInt(f*TubeAll/Fine),0,113):0;}
  public static void Tube(Vector2 mid,float R,float f,Color c){int n=Steps(f);float s=R*528f/555f;Rect r=new Rect(mid.x,mid.y-s,s,s);for(int q=0;n>0;q++,n-=32){int k=Math.Min(n,32)-1;Put(RmPiece.Tube,r,new Rect((k&7)/8f+.0004f,(k>>3)/4f+.0008f,.1242f,.2484f),c,TubeFrom+90f*q,mid);}}
  // Where the needle points: 0 to 7 on the gauge's face.
  public static float Needle(float rpm){return rpm>0f?-152.9f+305.6f*Mathf.Clamp01(rpm):-152.9f;}
  public const float Red=6f/7f; // from here on its marks are red

  // A panel round what stands in r: metal with a line of light on its left. Its ends keep their shape, the middle is as long as it has to be.
  public const float Over=.126f,Under=.716f,Left=.5f,Right=.35f; // above r; r's share of its height; left and right of r, in heights
  public static Rect Round(Rect r){float h=r.height/Under;return new Rect(r.x-Left*h,r.y-Over*h,r.width+(Left+Right)*h,h);}
  public static void Slab(Rect r,Color light,Color metal){Rect o=Round(r);float a=1.205f*o.height,b=.948f*o.height,most=o.width/(a+b);if(most<1f){a*=most;b*=most;}/* (whole pixels: no line where they meet) */o.x=Mathf.Round(o.x);o.y=Mathf.Round(o.y);o.width=Mathf.Round(o.width);o.height=Mathf.Round(o.height);a=Mathf.Round(a);b=Mathf.Round(b);const float u=.3776f,w=.7031f;Put(RmPiece.Panel,new Rect(o.x,o.y,a,o.height),new Rect(0f,0f,u,1f),metal);if(o.width>a+b+.5f)Put(RmPiece.Panel,new Rect(o.x+a,o.y,o.width-a-b,o.height),new Rect(u+.002f,0f,w-u-.004f,1f),metal);Put(RmPiece.Panel,new Rect(o.xMax-b,o.y,b,o.height),new Rect(w,0f,1f-w,1f),metal);light.a*=metal.a;Put(RmPiece.PanelLight,new Rect(o.x,o.y,a,o.height),new Rect(0f,0f,u,1f),light);}
  public static void Slab(Rect r,Color light){Slab(r,light,Color.white);}

  // A bottle standing on a ring of radius `foot` round mid, turned to deg. full: how much is in it.
  public static void Bottle(Vector2 mid,float foot,float high,float deg,float full,Color c){float w=high*93f/256f;Rect r=new Rect(mid.x-w*.5f,mid.y-foot-high,w,high);if(deg==0f)deg=.001f;if(full>=.995f){Put(RmPiece.Bottles,r,new Rect(0f,0f,.5f,1f),c,deg,mid);return;}Put(RmPiece.Bottles,r,new Rect(.5f,0f,.5f,1f),c,deg,mid);if(full>.01f){float f=.05f+.71f*full;Put(RmPiece.Bottles,new Rect(r.x,r.yMax-high*f,w,high*f),new Rect(0f,0f,.5f,f),c,deg,mid);}}

  // ---- the racing letters ---- (the plain font takes over for whatever isn't on their sheet)
  public static bool Can(string t){for(int i=0;i<t.Length;i++){int c=t[i]-HudFont.First;if(c<0||c>=HudFont.Count)return false;}return true;}
  public static float Wide(string t,float px){float w=0f;for(int i=0;i<t.Length;i++){int c=t[i]-HudFont.First;if(c>=0&&c<HudFont.Count)w+=HudFont.Step[c];}return w*px/HudFont.Em;}
  // px: how high the letters are set, in pixels.
  public static void Words(Rect r,string t,float px,Color c,TextAnchor a){if(RmDraw.Probe!=null){RmDraw.Probe.Add(new RmMark{Kind='T',R=r,T=t,Size=px,C=c,A=a,Lean=true,What=7});return;}
   if(Event.current.type!=EventType.Repaint)return;Texture2D s=made[(int)RmPiece.Letters];if(s==null)return;float k=px/HudFont.Em,w=Wide(t,px),x=(int)a%3==0?r.x:(int)a%3==1?r.x+(r.width-w)*.5f:r.xMax-w,base_=((int)a/3==0?r.y+.75f*px:(int)a/3==1?r.y+r.height*.5f+.345f*px:r.yMax-.2f*px);x=Mathf.Round(x);base_=Mathf.Round(base_);Color o=GUI.color;GUI.color=c;
   for(int i=0;i<t.Length;i++){int g=t[i]-HudFont.First;if(g<0||g>=HudFont.Count)continue;if(g>0){Rect q,uv;Letter(g,x,base_,k,out q,out uv);GUI.DrawTextureWithTexCoords(q,s,uv);}x+=HudFont.Step[g]*k;}GUI.color=o;}
  // Where letter g goes with the pen at x on the line at y (y down), and where it is on the sheet.
  public static void Letter(int g,float x,float y,float k,out Rect at,out Rect uv){int o=g*4;float sx=HudFont.At[o],sy=HudFont.At[o+1],sw=HudFont.At[o+2],l=HudFont.At[o+3];at=new Rect(x+(l-HudFont.Pad)*k,y-(HudFont.Up+HudFont.Pad)*k,sw*k,HudFont.High*k);uv=new Rect(sx/HudFont.Wide,1f-(sy+HudFont.High)/HudFont.Tall,sw/HudFont.Wide,HudFont.High/(float)HudFont.Tall);}

  // The paint behind the big words: in its own pink and purple, or (police, trouble) in the words' color.
  public static bool Own(Color c){return !(c.b>.8f&&c.r<.65f&&c.g<.8f)&&!(c.r>.85f&&c.g<.52f);}
  public static Rect Paint(Vector2 mid,float words,float S){float w=Mathf.Max(430f*S,words*1.8f),h=Mathf.Min(w*.577f,310f*S);return new Rect(mid.x-w*.482f,mid.y-h*.457f,w,h);}
 }
}
