using UnityEngine;
namespace CitiesStreetRacing {
 // v23 (user: "add a color wheel for the vehicle shop to make the car color variety much larger"): all colours round the rim,
 // paler towards the middle, and a bar for how bright. Used by the car shop and by the garage's paint page.
 public static class ColourWheel {
  // A place on the wheel, seen from its middle (y upwards), and the colour there; the other way round.
  public static bool At(float x,float y,float r,out float hue,out float sat){float d=Mathf.Sqrt(x*x+y*y);sat=r>0f?Mathf.Clamp01(d/r):0f;hue=d<1e-4f?0f:Mathf.Repeat(Mathf.Atan2(x,y)/(2f*Mathf.PI),1f);return d<=r;}
  public static Vector2 Place(float hue,float sat,float r){float a=hue*2f*Mathf.PI;return new Vector2(Mathf.Sin(a),Mathf.Cos(a))*(Mathf.Clamp01(sat)*r);}
  static Texture2D disc;static readonly int HWheel="rlWheel".GetHashCode();
  static Texture2D Disc{get{if(disc!=null)return disc;const int n=192;Color32[] px=new Color32[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++){float h,s,a=x+.5f-n*.5f,b=y+.5f-n*.5f;At(a,b,n*.5f-1f,out h,out s);Color c=Color.HSVToRGB(h,s,1f);c.a=Mathf.Clamp01(n*.5f-Mathf.Sqrt(a*a+b*b));px[y*n+x]=c;}
    disc=new Texture2D(n,n,TextureFormat.RGBA32,false){name="RaceLab colour wheel",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};disc.SetPixels32(px);disc.Apply(false,true);return disc;}}
  // Drawn, and turned by the mouse (held down it may leave the wheel). True: another colour.
  internal static bool Draw(Rect r,ref float hue,ref float sat,float bright){int id=GUIUtility.GetControlID(HWheel,FocusType.Passive,r);Event e=Event.current;float R=r.width*.5f,h,s;Vector2 m=e.mousePosition;bool took=false;
   switch(e.GetTypeForControl(id)){case EventType.MouseDown:if(GUI.enabled&&e.button==0&&Ui.Hot(r)&&At(m.x-r.x-R,r.y+R-m.y,R,out h,out s)){GUIUtility.hotControl=id;GUIUtility.keyboardControl=0;took=true;}break;case EventType.MouseDrag:took=GUIUtility.hotControl==id;break;case EventType.MouseUp:if(GUIUtility.hotControl==id){GUIUtility.hotControl=0;e.Use();}break;
    case EventType.Repaint:{float v=Mathf.Clamp(bright,.22f,1f);Ui.Fill(new Rect(r.x-2f,r.y-2f,r.width+4f,r.height+4f),R+2f,new Color(1f,1f,1f,.22f));Ui.Draw(r,Disc,new Color(v,v,v,1f));Vector2 p=Place(hue,sat,R-3f);float d=Ui.Px(14);Rect q=new Rect(r.x+R+p.x-d*.5f,r.y+R-p.y-d*.5f,d,d);Ui.Fill(new Rect(q.x-1f,q.y-1f,d+2f,d+2f),d,new Color(0f,0f,0f,.7f));Ui.Fill(q,d,Color.white);Color c=Color.HSVToRGB(hue,sat,bright);c.a=1f;Ui.Fill(new Rect(q.x+2f,q.y+2f,d-4f,d-4f),d,c);break;}}
   if(!took)return false;At(m.x-r.x-R,r.y+R-m.y,R,out h,out s);if(s>.02f)hue=h;sat=s<.04f?0f:s;e.Use();return true;} /* (in the middle it is white: the hue stays what it was) */
  // A bar from black to the colour, or (rainbow) through all of them, with the slider on it.
  internal static bool Bar(Rect t,ref float v,float from,float hue,float sat,bool rainbow=false){if(Event.current.type==EventType.Repaint){Ui.Fill(new Rect(t.x-2f,t.y-2f,t.width+4f,t.height+4f),Ui.Px(4),new Color(1f,1f,1f,.22f));const int n=40;float w=t.width/n;for(int i=0;i<n;i++){float f=(i+.5f)/n;Color c=rainbow?Color.HSVToRGB(f,.9f,1f):Color.HSVToRGB(hue,sat,Mathf.Lerp(from,1f,f));c.a=1f;Ui.Draw(new Rect(t.x+i*w,t.y,w+1f,t.height),Texture2D.whiteTexture,c);}}
   float o=GUI.HorizontalSlider(new Rect(t.x,t.y-Ui.Px(3),t.width,Ui.Px(20)),Mathf.Clamp(v,from,1f),from,1f,GUIStyle.none,Ui.Skin.horizontalSliderThumb);if(Mathf.Abs(o-v)<1e-4f)return false;v=o;return true;}
 }
}
