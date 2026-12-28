// Offline tests: what the review of the garage put right. See VerifyStreet.cs.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using CitiesStreetRacing;
public static partial class VerifyHarmony {
 // "My garage build" is still the choice in the next game; a settings file from before it reads as it did.
 static void V20_GarageChoiceKept(){bool was=GarageDrive.On;string model=PlayerDrive.Model;try{MemoryStream m=new MemoryStream();GarageDrive.On=true;PlayerDrive.Model="a car";BinaryWriter w=new BinaryWriter(m);RaceEditor.Write(w);w.Flush();byte[] all=m.ToArray();
   GarageDrive.On=false;RaceEditor.Read(new BinaryReader(new MemoryStream(all)));Require(GarageDrive.On&&PlayerDrive.Model=="a car","garage build in a race: the choice is kept between games");
   byte[] old=new byte[all.Length-1];Array.Copy(all,old,old.Length);GarageDrive.On=false;RaceEditor.Read(new BinaryReader(new MemoryStream(old)));Require(!GarageDrive.On&&PlayerDrive.Model=="a car","garage build in a race: a file without the choice is read as before");}
  finally{GarageDrive.On=was;PlayerDrive.Model=model;}}
 // The player's own paint is worn with the crews' colours off; nobody else's is.
 static void V20_GaragePaintWorn(){bool on=GarageDrive.On,worn=GarageDrive.Painted,sig=Street.SignaturePaint;ushort car=PlayerDrive.Car;try{Street.Paint[7]=Color.red;Street.PaintOn[7]=true;Street.Paint[8]=Color.red;Street.PaintOn[8]=true;PlayerDrive.Car=7;GarageDrive.On=GarageDrive.Painted=true;Street.SignaturePaint=false;
   Color a=Color.white,b=Color.white,c=Color.white;Street.PaintColor(7,InfoManager.InfoMode.None,ref a);Street.PaintColor(8,InfoManager.InfoMode.None,ref b);Street.PaintColor(7,InfoManager.InfoMode.Traffic,ref c);Require(a==Color.red&&b==Color.white&&c==Color.white,"garage build in a race: the player's paint shows, the crews' colours stay off");
   GarageDrive.Painted=false;a=Color.white;Street.PaintColor(7,InfoManager.InfoMode.None,ref a);Require(a==Color.white,"garage build without a paint of its own: the crew's colour stays off too");GarageDrive.Painted=true;
   GarageDrive.On=false;a=Color.white;Street.PaintColor(7,InfoManager.InfoMode.None,ref a);Require(a==Color.white,"without a garage build the switch counts for the player too");}
  finally{Street.PaintOn[7]=Street.PaintOn[8]=false;PlayerDrive.Car=car;GarageDrive.On=on;GarageDrive.Painted=worn;Street.SignaturePaint=sig;}}
 // The far model's pictures can be compressed (sides of four, powers of two), as every far model's in the game is.
 static void V20_GarageFarPictures(){int n=GarageModel.T/8;Require(n>=4&&(n&n-1)==0&&n%4==0&&GarageModel.Shrink(new Color32[GarageModel.T*GarageModel.T],GarageModel.T,8).Length==n*n,"garage far model: its pictures can be compressed ("+n+")");}
 // Saved through the settings files' safe way and read back whole: the money, what was bought, a car's name with anything in it.
 static void V20_GarageFile(){string f=Path.Combine(Path.GetTempPath(),"RaceLabGarage-test-"+Guid.NewGuid().ToString("N")+".cfg");try{RmGarage g=new RmGarage{Cash=1234567,Earned=9999999};RmBuild b=g.For("123.My = car, \u00e9_Data");b.Own[2]=b.Fit[2]=3;b.Own[4]=2;b.Painted=true;b.Hue=.3333f;b.Gear=-.4f;g.Builds[b.Model]=b;for(int k=0;k<2;k++)SafeFile.Lines(f,g.Write());
   RmGarage r=RmGarage.Read(File.ReadAllLines(f));RmBuild c=r.For(b.Model);Require(r.Cash==1234567&&r.Earned==9999999&&c.Own[2]==3&&c.Fit[2]==3&&c.Own[4]==2&&c.Fit[4]==0&&c.Painted&&c.Hue==.3333f&&c.Gear==-.4f&&!File.Exists(f+".tmp"),"garage file: written safely, read back whole");}finally{File.Delete(f);}}
}
