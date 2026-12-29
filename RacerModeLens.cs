using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v25: what happens to the finished picture: water and dirt on the lens (3), air that shimmers (7). The game has no shader for
 // either and a mod can't bring one, but the picture itself can be drawn again in small pieces, looked up a little beside where
 // it is: through a drop the street stands upside down, over hot air it wavers. It sits last on the camera, and is switched off
 // whenever there is nothing to do, so that a dry cool drive costs nothing.
 public sealed class RmLens:MonoBehaviour {
  public struct Patch {public float X,Y,W,H,Strong,Seed;} // on the picture (0-1), its middle and half its size; Strong: how far things are moved (of the height)
  internal readonly RmDrops Drops=new RmDrops(5);internal readonly List<Patch> Hot=new List<Patch>();
  Material copy,shade;bool bad;internal float Crack,Wet,Light=1f; // v30. Crack, Wet: how much there is of the cracks and of the fine beads (0-1); Light: how bright it is out there
  // v30: the player's own mud, flakes, drops and cracks (RmNeon), one material for each sheet; without them the plain ones below.
  readonly Material[] sheets=new Material[RmNeon.Kinds];static Shader flat;static bool flatFor;
  Material Sheet(RmPiece p){Texture2D t=RmNeon.Get(p);if(t==null)return null;Material m=sheets[(int)p];if(m==null){if(!flatFor){flatFor=true;flat=Shader.Find("Sprites/Default");}if(flat==null||!flat.isSupported)return null;sheets[(int)p]=m=new Material(flat){hideFlags=HideFlags.HideAndDontSave};}if(!ReferenceEquals(m.mainTexture,t))m.mainTexture=t;return m;}
  // One of the eight on a sheet, turned; r: half its height.
  static void Stamp(int cell,float x,float y,float r,float tall,float turn,float wide,Color c){float cs=Mathf.Cos(turn),sn=Mathf.Sin(turn),u=cell/8f;GL.Color(c);for(int k=0;k<4;k++){float a=k==1||k==2?1f:-1f,b=k>1?1f:-1f;GL.TexCoord2(u+(a>0f?.1246f:.0004f),b>0f?.998f:.002f);P(x+(a*cs-b*sn)*r*wide,y+(a*sn+b*cs)*r*tall);}}
  void Whole(RmPiece p,Color c){Material m=Sheet(p);if(m==null||!m.SetPass(0))return;GL.Begin(GL.QUADS);GL.Color(c);GL.TexCoord2(0f,0f);P(0f,0f);GL.TexCoord2(0f,1f);P(0f,1f);GL.TexCoord2(1f,1f);P(1f,1f);GL.TexCoord2(1f,0f);P(1f,0f);GL.End();}
  // The drops of one kind from their sheet. False: there is no such sheet.
  bool Stamps(RmPiece p,int kind,float wide){Material m=Sheet(p);if(m==null||!m.SetPass(0))return false;GL.Begin(GL.QUADS);for(int i=0;i<Drops.N;i++){RmDrops.D d=Drops.All[i];if((d.Dirt?1:d.Snow?2:0)!=kind)continue;float on=RmDrops.Shown(d);int cell=(int)(d.Seed*7.99f);
     if(kind==1)Stamp(d.R>.026f?cell%4:4+cell%4,d.X,d.Y,d.R*1.55f,1f,d.Seed*50f,wide,new Color(Light,Light,Light,on*.94f));
     else if(kind==2){float t=d.Age/d.Life;Stamp(d.R>.013f?cell%6:6+cell%2,d.X,d.Y,d.R*(1.25f-.35f*t),1f,d.Seed*50f,wide,new Color(Light,Light,Light,on*(.92f-.3f*t)));}
     else{float tall=1f+Mathf.Clamp01(Math.Abs(d.V)*3f)*.6f;Stamp(cell,d.X,d.Y,d.R*on*1.1f,tall,0f,wide,new Color(.45f+.55f*Light,.45f+.55f*Light,.45f+.55f*Light,.8f));}}GL.End();return true;}const int Round=12,Grid=9;static readonly Vector2[] ring=Ring();
  static Vector2[] Ring(){Vector2[] a=new Vector2[Round+1];for(int i=0;i<=Round;i++){float g=i*Mathf.PI*2f/Round;a[i]=new Vector2(Mathf.Cos(g),Mathf.Sin(g));}return a;}
  internal static RmLens On(Camera cam){RmLens l=cam.GetComponent<RmLens>();if(l==null){l=cam.gameObject.AddComponent<RmLens>();l.enabled=false;}return l;}
  bool Ready(){if(bad)return false;if(copy==null){Shader s=Shader.Find("Hidden/BlitCopy");if(s==null||!s.isSupported){bad=true;return false;}copy=new Material(s){hideFlags=HideFlags.HideAndDontSave};shade=FxShaders.Line(false);if(shade!=null&&shade.HasProperty("_ZTest"))shade.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);}return true;}
  // Once a frame, after everything on it was moved.
  internal void Look(){enabled=!bad&&(Drops.N>0||Drops.BeadN>0||Hot.Count>0||Crack>.01f||Wet>.01f);}
  void OnDestroy(){if(copy!=null)Destroy(copy);if(shade!=null)Destroy(shade);for(int i=0;i<sheets.Length;i++)if(sheets[i]!=null)Destroy(sheets[i]);}
  void OnRenderImage(RenderTexture src,RenderTexture dst){Graphics.Blit(src,dst);RenderTexture was=RenderTexture.active;bool pushed=false;
   try{if(!Ready())return;RenderTexture.active=dst;GL.PushMatrix();pushed=true;GL.LoadOrtho();float wide=src.height/(float)Math.Max(1,src.width);copy.mainTexture=src;
    if(copy.SetPass(0)){if(Hot.Count>0){GL.Begin(GL.QUADS);GL.Color(Color.white);for(int i=0;i<Hot.Count;i++)Shimmer(Hot[i],wide);GL.End();}
     if(Drops.BeadN>0){GL.Begin(GL.QUADS);GL.Color(Color.white);for(int i=0;i<Drops.BeadN;i++)Run(Drops.Beads[i],wide);GL.End();}
     if(Drops.N>0){GL.Begin(GL.TRIANGLES);GL.Color(Color.white);for(int i=0;i<Drops.N;i++)if(!Drops.All[i].Dirt&&!Drops.All[i].Snow)Glass(Drops.All[i],wide);GL.End();}}
    if(Wet>.01f)Whole(RmPiece.Beads,new Color(.5f+.5f*Light,.55f+.45f*Light,.6f+.4f*Light,.55f*Wet));
    if(Drops.N>0){bool a=Stamps(RmPiece.Drops,0,wide),b=Stamps(RmPiece.Mud,1,wide),c=Stamps(RmPiece.Snow,2,wide);if((!a||!b||!c)&&shade!=null&&shade.SetPass(0)){GL.Begin(GL.TRIANGLES);for(int i=0;i<Drops.N;i++){RmDrops.D d=Drops.All[i];if(d.Dirt){if(!b)Mud(d,wide);}else if(!d.Snow&&!a)Edge(d,wide);}GL.End();}}
    if(Crack>.01f){float g=.35f+.65f*Light;Whole(RmPiece.Cracks,new Color(g,g,g,Mathf.Clamp01(Crack)));}}
   catch(Exception ex){bad=true;enabled=false;Debug.LogWarning("[RaceLab] Racer mode, the lens: "+ex);}
   finally{if(pushed)GL.PopMatrix();RenderTexture.active=was;}}
  static void P(float x,float y){GL.Vertex3(x,y,0f);}
  // A bead on the way a drop has run: the street behind it, a little beside where it is.
  static void Run(RmDrops.Bead b,float wide){float k=1f-b.Age/RmDrops.BeadLife,r=b.R*(.45f+.55f*k),h=r*1.7f;for(int c=0;c<4;c++){float u=c==1||c==2?1f:-1f,v=c>1?1f:-1f,x=b.X+u*r*wide,y=b.Y+v*h;GL.TexCoord2(Mathf.Clamp01(b.X-u*r*wide*3.5f*k),Mathf.Clamp01(b.Y-v*h*2.5f*k));P(x,y);}}
  static void Shimmer(Patch p,float wide){float t=RaceFx.Clock;for(int j=0;j<Grid;j++)for(int i=0;i<Grid;i++)for(int c=0;c<4;c++){int a=i+(c==1||c==2?1:0),b=j+(c>1?1:0);float u=a*2f/Grid-1f,v=b*2f/Grid-1f,x=p.X+u*p.W,y=p.Y+v*p.H;Vector2 w=RmHeat.Wave(u,v,t,p.Seed)*p.Strong;GL.TexCoord2(Mathf.Clamp01(x+w.x*wide),Mathf.Clamp01(y+w.y));P(x,y);}}
  // A drop: the whole street in it, small and upside down.
  static void Glass(RmDrops.D d,float wide){float r=d.R*RmDrops.Shown(d),tall=1f+Mathf.Clamp01(Math.Abs(d.V)*3f)*.6f;if(r<.001f)return;const float See=7f;for(int i=0;i<Round;i++){Vector2 a=ring[i],b=ring[i+1];GL.TexCoord2(d.X,d.Y);P(d.X,d.Y);Out(d,a,r,tall,wide,See);Out(d,b,r,tall,wide,See);}}
  static void Out(RmDrops.D d,Vector2 a,float r,float tall,float wide,float see){float x=a.x*r*wide,y=a.y*r*tall;GL.TexCoord2(Mathf.Clamp01(d.X-x*see),Mathf.Clamp01(d.Y-y*see));P(d.X+x,d.Y+y);}
  // Its dark lower rim and the light in it.
  static void Edge(RmDrops.D d,float wide){float r=d.R*RmDrops.Shown(d),tall=1f+Mathf.Clamp01(Math.Abs(d.V)*3f)*.6f;if(r<.001f)return;for(int i=0;i<Round;i++){Vector2 a=ring[i],b=ring[i+1];float da=.1f+.32f*Mathf.Clamp01(-a.y),db=.1f+.32f*Mathf.Clamp01(-b.y);Color n=new Color(0f,0f,0f,0f),ca=new Color(0f,0f,.02f,da),cb=new Color(0f,0f,.02f,db);Vector2 o=new Vector2(r*wide,r*tall),k=o*.68f;
     GL.Color(n);P(d.X+a.x*k.x,d.Y+a.y*k.y);GL.Color(ca);P(d.X+a.x*o.x,d.Y+a.y*o.y);GL.Color(cb);P(d.X+b.x*o.x,d.Y+b.y*o.y);GL.Color(n);P(d.X+a.x*k.x,d.Y+a.y*k.y);GL.Color(cb);P(d.X+b.x*o.x,d.Y+b.y*o.y);GL.Color(n);P(d.X+b.x*k.x,d.Y+b.y*k.y);}
   float gx=d.X-r*wide*.3f,gy=d.Y+r*tall*.35f,g=r*.22f;for(int i=0;i<Round;i+=2){Vector2 a=ring[i],b=ring[i+2];GL.Color(new Color(1f,1f,1f,.55f));P(gx,gy);GL.Color(new Color(1f,1f,1f,0f));P(gx+a.x*g*wide,gy+a.y*g);P(gx+b.x*g*wide,gy+b.y*g);}}
  static void Mud(RmDrops.D d,float wide){float r=d.R,on=RmDrops.Shown(d)*.62f;Color c=new Color(.17f,.13f,.09f,on),z=new Color(.17f,.13f,.09f,0f);for(int i=0;i<Round;i++){float ra=r*(1f+.35f*Mathf.Sin(i%Round*2.3f+d.Seed*30f)),rb=r*(1f+.35f*Mathf.Sin((i+1)%Round*2.3f+d.Seed*30f));Vector2 a=ring[i],b=ring[i+1];GL.Color(c);P(d.X,d.Y);P(d.X+a.x*ra*.6f*wide,d.Y+a.y*ra*.6f);P(d.X+b.x*rb*.6f*wide,d.Y+b.y*rb*.6f);
     P(d.X+a.x*ra*.6f*wide,d.Y+a.y*ra*.6f);GL.Color(z);P(d.X+a.x*ra*wide,d.Y+a.y*ra);P(d.X+b.x*rb*wide,d.Y+b.y*rb);GL.Color(c);P(d.X+a.x*ra*.6f*wide,d.Y+a.y*ra*.6f);GL.Color(z);P(d.X+b.x*rb*wide,d.Y+b.y*rb);GL.Color(c);P(d.X+b.x*rb*.6f*wide,d.Y+b.y*rb*.6f);}}
 }
}
