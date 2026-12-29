using System;
using UnityEngine;
namespace CitiesStreetRacing {
 // v34: the colors and the measures of the garage's lines (no drawing in here: VerifyV34.cs looks at them). Everything stands on a
 // dark page, so a box is lighter than the page, and the words in it are white or close to it.
 public static class GarageLook {
  public static readonly Color Plate=new Color(.17f,.2f,.26f,1f),PlateHot=new Color(.26f,.31f,.39f,1f),Edge=new Color(.34f,.4f,.5f,1f),Unpaid=new Color(.5f,.37f,.06f,1f),Soft=new Color(.8f,.84f,.9f,1f),Dear=new Color(1f,.5f,.46f,1f);
  // Back, the page's number and More in one line, together in the middle of it. S: points for each unit
  public static void Pager(float x,float y,float w,float S,out Rect lo,out Rect no,out Rect hi){float b=Mathf.Round(Mathf.Min(104f*S,w*.27f)),n=Mathf.Round(Mathf.Min(112f*S,w*.3f)),g=Mathf.Round(6f*S),h=Mathf.Round(30f*S),from=Mathf.Round(x+(w-2f*b-n-2f*g)*.5f),top=Mathf.Round(y+4f*S);lo=new Rect(from,top,b,h);no=new Rect(from+b+g,top,n,h);hi=new Rect(from+b+g+n+g,top,b,h);}
  // As many whole words as fit, and dots.
  public static string Cut(string s,Func<string,bool> fits){if(string.IsNullOrEmpty(s)||fits(s))return s??"";int at=s.Length;while((at=s.LastIndexOf(' ',at-1))>0){string t=s.Substring(0,at).TrimEnd(' ',',')+"...";if(fits(t))return t;if(at==0)break;}for(int n=s.Length-1;n>0;n--){string t=s.Substring(0,n)+"...";if(fits(t))return t;}return "...";}
  // How much two colors differ in brightness, as an eye reads it (1 to 21; words need about 4.5).
  public static float Contrast(Color a,Color b){float x=Lum(a)+.05f,y=Lum(b)+.05f;return x>y?x/y:y/x;}
  static float Lum(Color c){return .2126f*Lin(c.r)+.7152f*Lin(c.g)+.0722f*Lin(c.b);}static float Lin(float v){return v<=.03928f?v/12.92f:Mathf.Pow((v+.055f)/1.055f,2.4f);}
 }
}
