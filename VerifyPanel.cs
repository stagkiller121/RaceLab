// Offline tests: the panel's file saving, its words and sums (SafeFile.cs, PanelText.cs). See VerifyStreet.cs.
using System;
using System.IO;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 static void V20_SafeFile(){string dir=Path.Combine(Path.GetTempPath(),"racelab-safefile-"+System.Diagnostics.Process.GetCurrentProcess().Id);Directory.CreateDirectory(dir);try{
   string a=Path.Combine(dir,"RaceLab.test"),t=a+".tmp";
   SafeFile.Binary(a,w=>{w.Write(7);w.Write("one");});using(BinaryReader r=new BinaryReader(File.OpenRead(a)))Require(r.ReadInt32()==7&&r.ReadString()=="one"&&!File.Exists(t),"settings files: written, nothing left beside it");
   SafeFile.Binary(a,w=>w.Write(8));using(BinaryReader r=new BinaryReader(File.OpenRead(a)))Require(r.ReadInt32()==8&&r.BaseStream.Length==4&&!File.Exists(t),"settings files: the new one takes the old one's place");
   bool threw=false;try{SafeFile.Binary(a,w=>{w.Write(9);throw new InvalidOperationException("stop");});}catch(InvalidOperationException){threw=true;}using(BinaryReader r=new BinaryReader(File.OpenRead(a)))Require(threw&&r.ReadInt32()==8,"settings files: a save that fails half-way leaves the old settings");
   File.WriteAllText(t,"half a fi");SafeFile.Recover(dir);using(BinaryReader r=new BinaryReader(File.OpenRead(a)))Require(!File.Exists(t)&&r.ReadInt32()==8,"settings files: what an unfinished save left is cleared away");
   SafeFile.Lines(a,"x=1","y=\u20a1");string[] l=File.ReadAllLines(a);Require(l.Length==2&&l[0]=="x=1"&&l[1]=="y=\u20a1","settings files: lines come back as they were");
   File.Move(a,t);string other=Path.Combine(dir,"SomeMod.tmp");File.WriteAllText(other,"not ours");SafeFile.Recover(dir);Require(File.Exists(a)&&!File.Exists(t)&&File.Exists(other),"settings files: one that was being swapped in is put in its place; other mods' files are left alone");
   SafeFile.Recover(null);SafeFile.Recover(Path.Combine(dir,"nowhere"));
   Require(SafeFile.Ours("StreetRacing.settings.tmp")&&SafeFile.Ours("RaceLabGarage.cfg.tmp")&&SafeFile.Ours("CityDrama.settings.tmp")&&!SafeFile.Ours("gameSettings.cgs.tmp")&&!SafeFile.Ours("RaceLab.settings"),"settings files: our own names only");}
  finally{Directory.Delete(dir,true);}}
 static void V20_PanelText(){Vector2 hd=new Vector2(1920,1080),uhd=new Vector2(3840,2160),wide=new Vector2(3440,1440),small=new Vector2(1366,768);
  Rect r=new Rect(970,340,950,740),u=PanelText.Refit(r,hd,uhd);Require(Math.Abs(u.width-1900f)<1f&&Math.Abs(u.height-1480f)<1f&&Math.Abs(u.xMax-3840f)<2f,"windows: from 1080p to 4K, twice as big and still at the right edge ("+u+")");
  foreach(Vector2 a in new[]{hd,uhd,wide,small})foreach(Vector2 b in new[]{hd,uhd,wide,small})for(int i=0;i<20;i++){Rect p=new Rect(a.x*.05f*i,a.y*.04f*i,Mathf.Min(950f*PanelText.Auto(a.x,a.y),a.x),Mathf.Min(740f*PanelText.Auto(a.x,a.y),a.y)),q=PanelText.Refit(p,a,b);
    if(float.IsNaN(q.x+q.y+q.width+q.height)||q.x<0f||q.y<0f||q.xMax>b.x+1f||q.yMax>b.y+1f||q.width<200f)Fail("windows: "+p+" on "+a+" becomes "+q+" on "+b);if(a==b&&p.xMax<=a.x&&p.yMax<=a.y&&(Math.Abs(p.x-q.x)>1f||Math.Abs(p.width-q.width)>1f))Fail("windows: the same screen moves "+p+" to "+q);}
  Require(PanelText.Refit(r,Vector2.zero,uhd)==r,"windows: a file with no screen in it changes nothing");
  Require(PanelText.Auto(1920,1080)==1f&&PanelText.Auto(3840,2160)==2f&&Math.Abs(PanelText.Auto(3440,1440)-1.333f)<.01f&&PanelText.Auto(1280,720)==.8f&&PanelText.Auto(7680,4320)==2.4f,"windows: the scale for each screen");
  Require(PanelText.Many(1,"lap")=="1 lap"&&PanelText.Many(0,"lap")=="0 laps"&&PanelText.Many(3,"pass","passes")=="3 passes"&&PanelText.Length(842f)=="840 m"&&PanelText.Length(2440f)=="2.4 km"&&PanelText.Length(0f)=="","words: one and many, lengths");
  Require(PanelText.Cut("Sunset Boulevard",8).Length<=8&&PanelText.Cut("Short",8)=="Short"&&PanelText.Cut(null,8)=="","words: long names cut");
  Track t=new Track{Kind=TrackKind.Circuit,Laps=3,Meet=Vector3.zero};t.Points.Add(new Vector3(500,0,0));t.Points.Add(new Vector3(500,0,500));string s=PanelText.Route(t);Require(s=="2 checkpoints, 3 laps of about 2.0 km","words: a circuit: "+s);
  t.Kind=TrackKind.Sprint;t.Rally=true;s=PanelText.Route(t);Require(s=="2 checkpoints, about 1.2 km, dirt roads first","words: a sprint: "+s);
  s=PanelText.Route(new Track{Kind=TrackKind.Radius,Radius=600f,Laps=2});Require(s=="A circle 1.2 km across: a new random route every race, 2 laps when it is a circuit","words: a radius race: "+s);
  Require(PanelText.Setup(6,"Race",1,false)=="6 racers, race, police may show up"&&PanelText.Setup(8,"Drift battle",-1,true)=="8 racers, drift battle, rolling start","words: the set-up in a line");}
 // The race set-up at the end of the settings file: what is written is what is read, and nonsense is kept in bounds.
 static void V20_RaceSetup(){MemoryStream m=new MemoryStream();RaceEditor.TestRacers=12;RaceEditor.TestAnyCar=true;RaceEditor.TestPoliceMode=2;RaceEditor.NewFormation=GridFormation.Arrowhead;PlayerDrive.Model="123.Car_Data";PlayerDrive.Top=.25f;PlayerDrive.Slot=1;
  BinaryWriter w=new BinaryWriter(m);RaceEditor.Write(w);w.Flush();long size=m.Length;RaceEditor.TestRacers=2;RaceEditor.TestAnyCar=false;RaceEditor.TestPoliceMode=0;RaceEditor.NewFormation=GridFormation.SideBySide;PlayerDrive.Model="";PlayerDrive.Top=.9f;PlayerDrive.Slot=0;
  m.Position=0;RaceEditor.Read(new BinaryReader(m));Require(m.Position==size&&RaceEditor.TestRacers==12&&RaceEditor.TestAnyCar&&RaceEditor.TestPoliceMode==2&&RaceEditor.NewFormation==GridFormation.Arrowhead&&PlayerDrive.Model=="123.Car_Data"&&PlayerDrive.Top==.25f&&PlayerDrive.Slot==1,"the race set-up is kept between games");
  RaceEditor.TestRacers=5000;PlayerDrive.Top=float.NaN;m=new MemoryStream();w=new BinaryWriter(m);RaceEditor.Write(w);w.Flush();m.Position=0;RaceEditor.Read(new BinaryReader(m));Require(RaceEditor.TestRacers==RaceEditor.MaxRacers&&PlayerDrive.Top>=0f&&PlayerDrive.Top<=1f,"the race set-up: a spoilt file is kept in bounds");
  RaceEditor.TestRacers=6;RaceEditor.TestAnyCar=false;RaceEditor.TestPoliceMode=0;RaceEditor.NewFormation=GridFormation.Staggered;PlayerDrive.Model="";PlayerDrive.Top=.6f;PlayerDrive.Slot=2;}
}
