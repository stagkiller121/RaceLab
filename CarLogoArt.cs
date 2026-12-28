using System;
using System.IO;
using UnityEngine;
namespace CitiesStreetRacing {
 // The makers' badges as pictures: the sheet (Logos.jpg, in the DLL) is read once, the first time one is drawn. Main thread, in OnGUI (Repaint).
 public static partial class CarLogos {
  static Texture2D sheet;static bool tried;
  public static int Index(string maker){return string.IsNullOrEmpty(maker)?-1:Array.BinarySearch(Names,maker,StringComparer.Ordinal);}
  // Where a badge is on the sheet, for GUI.DrawTextureWithTexCoords (from the bottom, half a pixel in so that no neighbour shows).
  public static Rect Cut(int i){const float w=Cell*Across,h=Cell*Down;int x=i%Across*Cell,y=(Down-1-i/Across)*Cell;return new Rect((x+.5f)/w,(y+.5f)/h,(Cell-1f)/w,(Cell-1f)/h);}
  public static Texture2D Sheet{get{if(sheet==null&&!tried){tried=true;try{using(Stream s=typeof(CarLogos).Assembly.GetManifestResourceStream("RaceLab.Logos.jpg"))if(s!=null){byte[] b=new byte[s.Length];int n=0,k;while(n<b.Length&&(k=s.Read(b,n,b.Length-n))>0)n+=k;Texture2D t=new Texture2D(2,2,TextureFormat.RGB24,false){name="RaceLab badges",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};if(t.LoadImage(b,true))sheet=t;else UnityEngine.Object.Destroy(t);}}catch(Exception ex){Debug.LogWarning("[RaceLab] Badges: "+ex.Message);}}return sheet;}}
  // The maker's badge in r (square, its own tile behind it). False: nobody knows it, nothing was drawn.
  public static bool Draw(Rect r,string maker,float alpha=1f){int i=Index(maker);if(i<0)return false;Texture2D t=Sheet;if(t==null)return false;if(Event.current.type!=EventType.Repaint)return true;Color was=GUI.color;GUI.color=new Color(1f,1f,1f,was.a*alpha);GUI.DrawTextureWithTexCoords(r,t,Cut(i));GUI.color=was;return true;}
  public static void Free(){if(sheet!=null)UnityEngine.Object.Destroy(sheet);sheet=null;tried=false;}
 }
}
