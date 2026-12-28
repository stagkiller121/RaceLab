using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // v22: the cards over the flares, on the graphics card (FlareText.cs has the letters and the card itself). Four of them, used again and again by both kinds of races, and
 // seven rows of words for the names over the grid. One is made at a time, a row a frame: at the most .4 ms.
 static class RmCards {
  const int Most=4,Words=7,Rows=4;
  sealed class Card {internal int Id;internal readonly string[] Row=new string[Rows];internal int N;internal Color Rim;internal Mesh M;internal bool Ready;internal float Used=-99f;}
  static readonly Card[] all=new Card[Most];static readonly Mesh[] words=new Mesh[Words];static readonly List<Vector3> v=new List<Vector3>(4096);static readonly List<Color> c=new List<Color>(4096);static readonly List<int> t=new List<int>(8192);static int making=-1,stage;static float y;static readonly string[] row=new string[Rows];
  static Card Of(int id){for(int i=0;i<Most;i++)if(all[i]!=null&&all[i].Id==id&&all[i].Used>-90f)return all[i];return null;}
  internal static bool Shows(int id){Card k=Of(id);return k!=null&&k.Ready&&RaceFx.Clock-k.Used<.5f&&k.Used<=RaceFx.Clock;}
  static bool Same(Card k,string[] r,int n,Color rim){if(k.N!=n||k.Rim!=rim)return false;for(int i=0;i<n;i++)if(k.Row[i]!=r[i])return false;return true;}
  static Mesh New(string name){Mesh m=new Mesh{name=name,hideFlags=HideFlags.HideAndDontSave};m.MarkDynamic();return m;}
  static void Fill(Mesh m){m.Clear();m.SetVertices(v);m.SetColors(c);m.SetTriangles(t,0);m.bounds=new Bounds(new Vector3(0f,2f,0f),new Vector3(8f,8f,8f));}
  // From drawing only (Unity's thread), every frame it is to be seen. near: how far off it counts as (a card is read from further away in the city's view).
  internal static void Put(int id,string[] r,int n,Color rim,Vector3 flare,Vector3 eye,float near=1f,float up=2.9f){float x=flare.x-eye.x,z=flare.z-eye.z,yd=flare.y+up-eye.y,far=Mathf.Sqrt(x*x+yd*yd+z*z)*near,a=FlareCard.Shown(far);if(a<=0f||r==null||n<1)return;n=Math.Min(n,Rows);rim.a=1f;float now=RaceFx.Clock;
   Card k=Of(id);if(k==null){int old=0;for(int i=0;i<Most;i++){if(all[i]==null)all[i]=new Card();if(all[i].Used>now+1f)all[i].Used=-99f; /* (another city: the clock starts again) */if(all[i].Used<all[old].Used)old=i;}if(all[old].Used>now-.2f)return; /* (four are in sight already) */k=all[old];if(making==old)making=-1;k.Id=id;k.N=0;k.Ready=false;}
   k.Used=now;int me=Array.IndexOf(all,k);if(making<0&&!Same(k,r,n,rim)){making=me;stage=0;k.N=n;k.Rim=rim;for(int i=0;i<n;i++)k.Row[i]=r[i];}
   if(making>=0&&all[making].Used<now-.5f){all[making].N=0;making=-1;} /* (its player has gone) */
   if(making==me){if(stage==0){for(int i=0;i<Rows;i++)row[i]=i<k.N?k.Row[i]:null;y=FlareCard.Plate(v,c,t,row,k.N,k.Rim);if(y<=0f){k.Ready=false;making=-1;return;}y-=FlareCard.Pad;stage=1;}else if(stage<=k.N){y=FlareCard.Row(v,c,t,row,stage-1,y,k.Rim);stage++;}else{if(k.M==null)k.M=New("RaceLab card");Fill(k.M);k.Ready=true;making=-1;}}
   if(!k.Ready||k.M==null)return;float to=Mathf.Atan2(x,z),s=FlareCard.Scale(far)/near;FxDraw.Put(k.M,FxDraw.Cover,flare+Vector3.up*up,RmMath.Axis(Vector3.up,FlareCard.Turn(now+id%7*.9f,to)),new Vector3(s,s,s),Color.white,Mathf.Lerp(.55f,1f,FxShaders.Day),a);}
  // A name with a word under it, turned to whoever looks. slot 0-6; made once (Say), drawn as long as wanted.
  internal static bool Say(int slot,string name,string word,Color ink){if(making>=0&&(all[making]==null||all[making].Used<RaceFx.Clock-.3f)){if(all[making]!=null)all[making].N=0;making=-1;}if(slot<0||slot>=Words||making>=0)return false;v.Clear();c.Clear();t.Clear();if(!FlareText.Can(name))name="";FlareText.Write(v,c,t,name.ToUpperInvariant(),0f,.42f,.42f,3.4f,0f,ink);FlareText.Write(v,c,t,(word??"").ToUpperInvariant(),0f,0f,.26f,3.4f,0f,new Color(1f,.84f,.35f,1f));if(words[slot]==null)words[slot]=New("RaceLab name");Fill(words[slot]);return true;}
  internal static void Said(int slot,Vector3 at,Vector3 eye,float a){if(slot<0||slot>=Words||words[slot]==null)return;FxDraw.Put(words[slot],FxDraw.Cover,at,RmMath.Axis(Vector3.up,Mathf.Atan2(at.x-eye.x,at.z-eye.z)),Vector3.one,Color.white,Mathf.Lerp(.7f,1f,FxShaders.Day),a);}
  internal static void Clear(){for(int i=0;i<Most;i++){if(all[i]!=null&&all[i].M!=null)UnityEngine.Object.Destroy(all[i].M);all[i]=null;}for(int i=0;i<Words;i++){if(words[i]!=null)UnityEngine.Object.Destroy(words[i]);words[i]=null;}making=-1;}
 }

 public sealed partial class RacerMode {
  readonly string[] cardRow=new string[4];RmEvent cardFor;float cardAt;
  static string Number(float v){return v.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture);}
  internal static string KindLine(RmEvent e){return KindName(e.Kind)+(e.Loop&&e.Laps>0?"  "+e.Laps+(e.Laps==1?" lap":" laps"):e.Cp.Length>1&&e.Kind!=RmKind.Flag&&e.Kind!=RmKind.Frenzy?"  "+e.Cp.Length+" checkpoints":"")+(e.Length>0f&&!e.Arena?"  "+Number(e.Length/1000f)+" km":"");}
  // What is said about a race over its flare. (The one place for it.)
  void CardRows(RmEvent e,string[] r){RmRules q=e.R??RmRules.None;int foes=RmEvent.Others(e.Kind,Foes(e.R));int cl=q.Class;if(cl<0){CarFacts f=CarBook.Of(MyOwn);if(f!=null)cl=f.Class;}
   r[0]=FlareText.Can(e.Name)?e.Name:KindName(e.Kind);r[1]=KindLine(e);r[2]=(foes==0?"Against the clock":foes==1?"1 rival":foes+" rivals")+(cl>=0&&cl<CarBook.Classes.Length?"  class "+CarBook.Classes[cl]:"");
   string no;if(!PlayerLife.CanRace(out no)&&no!=null&&no.Length>0){r[3]=no.Length>46?"You can't race yet":no;return;}
   string s=Stakes(e.R);if(q.Class>=0&&s.StartsWith("class ",StringComparison.Ordinal)){int i=s.IndexOf(", ",StringComparison.Ordinal);s=i<0?"":s.Substring(i+2);}
   if(q.Bet<=0&&!q.Slip&&q.Tag.Length==0&&foes>0&&s.Length==0){int pay=Mathf.RoundToInt(RmTune.Prize(e.Length,foes,q.Skill>=0f?q.Skill:Skill,1)*q.Pay*RealPay/100f)*100;s=pay>0?"Winner gets about "+GarageBench.Money(pay):"";}r[3]=s;}
  // Over the nearest race's flare, while the player drives about. (There, the screen says what Enter does.)
  void CardDraw(RenderManager.CameraInfo info){if(!CardsOn||events.Count==0||HudMode==2)return;Vector3 eye=info.m_position;if(clock>=cardAt||clock<cardAt-1f){cardAt=clock+.5f;RmEvent best=null;float bd=80f*80f;for(int k=0;k<events.Count;k++){float d=(events[k].Start-eye).sqrMagnitude;if(d<bd){bd=d;best=events[k];}}cardFor=best;if(best!=null)CardRows(best,cardRow);}
   if(cardFor!=null)RmCards.Put(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(cardFor),cardRow,4,KindColour(cardFor.Kind),cardFor.Start,eye);}
 }
}
