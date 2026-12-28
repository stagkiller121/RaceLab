using System;
using System.Collections.Generic;
using UnityEngine;
namespace CitiesStreetRacing {
 // Choosing one car by its picture (v20): a search field and the cars that match, in a box of its own that scrolls. Only the
 // ones in sight are drawn. (The Race maker's own car, racer mode's.)
 public sealed class CarPicker {
  static readonly Dictionary<string,string> nice=new Dictionary<string,string>(); // (kept: else a look into the game's texts for every car on every frame)
  readonly List<VehicleInfo> shown=new List<VehicleInfo>();string search="";string shownFor;object shownFrom;Vector2 scroll;
  public static string Nice(string model){if(string.IsNullOrEmpty(model))return "";string n;if(nice.TryGetValue(model,out n))return n;VehicleInfo v=PrefabCollection<VehicleInfo>.FindLoaded(model);return nice[model]=v!=null?GarageWindow.Nice(v):model;}
  internal static void Forget(){nice.Clear();} // (another city has other cars)
  // The model chosen now: "now", or the one just clicked.
  public string Draw(VehicleInfo[] from,string now,float w){search=Ui.Field(search,"Find a car...");
   if(Event.current.type==EventType.Layout&&(shownFor!=search||shownFrom!=(object)from)){shownFor=search;shownFrom=from;scroll.y=0f;shown.Clear();foreach(VehicleInfo v in from)if(v!=null&&(search.Length==0||v.name.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||Nice(v.name).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))shown.Add(v);}
   if(shown.Count==0){Ui.Hint("No car by that name.");return now;}
   float gap=Ui.Px(6),area=Mathf.Max(Ui.Px(120),w-Ui.Px(46));int cols=Mathf.Clamp((int)((area+gap)/Ui.Px(122)),2,9);float tw=(area-gap*(cols-1))/cols,ph=Mathf.Round(tw*.56f),step=ph+Ui.Px(24)+gap,box=Ui.Px(230);int rows=(shown.Count+cols-1)/cols;
   scroll=Ui.BeginScroll(scroll,GUILayout.Height(Mathf.Min(box,rows*step+Ui.Px(4))));Rect all=GUILayoutUtility.GetRect(area,rows*step,GUILayout.Width(area),GUILayout.Height(rows*step));Event e=Event.current;
   if(e.type==EventType.Repaint||e.type==EventType.MouseDown){int first=Mathf.Max(0,(int)(scroll.y/step)),last=Mathf.Min(rows,first+(int)(box/step)+2);for(int i=first*cols;i<shown.Count&&i<last*cols;i++){VehicleInfo v=shown[i];if(v==null)continue;Rect r=new Rect(Mathf.Round(all.x+i%cols*(tw+gap)),all.y+i/cols*step,Mathf.Round(tw),step-gap);bool on=v.name==now,hot=Ui.Hot(r);
     if(e.type==EventType.MouseDown){if(e.button==0&&hot){now=v.name;GUIUtility.keyboardControl=0;GUI.changed=true;e.Use();break;}continue;}
     float q=on?2f:1f;Ui.Fill(r,Ui.Px(7),on?Ui.Accent:hot?Ui.Quiet:Ui.CardHover);Ui.Fill(new Rect(r.x+q,r.y+q,r.width-2f*q,r.height-2f*q),Ui.Px(7),Ui.Panel);GarageWindow.Picture(new Rect(r.x+Ui.Px(4),r.y+Ui.Px(4),r.width-Ui.Px(8),ph-Ui.Px(4)),v);string n=Nice(v.name);Ui.Write(new Rect(r.x+Ui.Px(7),r.y+ph+Ui.Px(3),r.width-Ui.Px(12),Ui.Px(18)),n,Ui.Caption,on?Color.white:new Color(1f,1f,1f,.85f));Ui.Tip(r,n);}}
   Ui.EndScroll();return now;}
 }
}
