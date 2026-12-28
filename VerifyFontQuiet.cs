using System;
using System.Reflection;
using UnityEngine;
using CitiesStreetRacing;
 public static partial class VerifyHarmony {
  // v21: the method Unity calls for a rebuilt font is there under its name and takes what our patch takes; another font's
  // rebuild goes on as before; a car whose numbers went wrong stands where it last was sound; the badges' list and sheet agree.
  static void V21_Quiet(){
   MethodInfo m=typeof(Font).GetMethod("InvokeTextureRebuilt_Internal",BindingFlags.NonPublic|BindingFlags.Static,null,new Type[]{typeof(Font)},null);Require(m!=null&&m.ReturnType==typeof(void)&&m.GetParameters()[0].Name=="font","quiet fonts: Unity's own method");
   Require(FontQuiet.Rebuilt(null)&&FontQuiet.Kept==0,"quiet fonts: nobody else's font is kept quiet");
   CarState st=new CarState();st.Pos=new Vector3(3f,4f,5f);st.Yaw=1f;st.U=30f;Require(st.Sound(),"broken car: a sound one is sound");st.Pos=new Vector3(6f,4f,5f);st.V=float.NaN;Require(!st.Sound(),"broken car: seen");st.Mend();Require(st.Sound()&&st.Pos.x==3f&&st.Yaw==1f&&st.U==0f,"broken car: set right");
   CarState b=new CarState();b.Fz[2]=float.PositiveInfinity;b.Mu[1]=float.NaN;Require(!b.Sound(),"broken car: a wheel's numbers count too");b.Mend();Require(b.Sound(),"broken car: a wheel set right");
   Require(CarLogos.Names.Length==CarLogos.Dark.Length&&CarLogos.Names.Length<=CarLogos.Across*CarLogos.Down,"badges: the list fits the sheet");for(int i=1;i<CarLogos.Names.Length;i++)Require(string.CompareOrdinal(CarLogos.Names[i-1],CarLogos.Names[i])<0,"badges: in order at "+CarLogos.Names[i]);
   using(System.IO.Stream s=typeof(CarLogos).Assembly.GetManifestResourceStream("RaceLab.Logos.jpg"))Require(s!=null&&s.Length>100000,"badges: the sheet is in the DLL");
   Console.WriteLine("v21 quiet fonts, broken cars, badges: OK");}
 }
