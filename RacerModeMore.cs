using System;
using System.Collections.Generic;
namespace CitiesStreetRacing {
 // v25: the switches of everything that came with it (user: "Add 3,4,5,7, Add all the effects, Add all of the sounds, Add all of
 // the police features, add 32, Add all of the career and driving features"). One line each here is a switch in the settings, on
 // the page in the RaceLab panel, and a line in RaceLabRacer.cfg. Read from any thread: a flag is one byte.
 public enum Mo {Impound,Lens,Beams,Paint,Heat,Loose,Haze,Hydrants,Broken,Litter,CrashCam,Voices,Echo,Doppler,Crowd,Officers,KnownCar,Boxes,Search,Hiding,Detective,Budget,Grudges,Turf,Own,Barns,Showroom,School,Calm,CopCars,Picks,Signs,Dirt,Neon,Cracks,Fly,Server}
 public static class RmMore {
  public sealed class Row {public Mo Is;public string Key,Group,Name,Hint;}
  static Row R(Mo m,string key,string group,string name,string hint){return new Row{Is=m,Key=key,Group=group,Name=name,Hint=hint};}
  public static readonly Row[] All={
   R(Mo.Impound,"m.pound","The law","Arrested: they take the car","Every arrest puts your car in the pound until you pay. The third time they keep it for good. Off: only a most wanted car goes there."),
   R(Mo.CopCars,"m.copcar","The law","Police cars as fast as their model","A plain patrol car stays behind a fast car, and the city's best police cars come for the most wanted. Off: every patrol keeps up with you."),
   R(Mo.Officers,"m.officer","The law","Officers have ranks and habits","Careful, reckless or stubborn: every officer drives and gives up in their own way."),
   R(Mo.KnownCar,"m.known","The law","The police remember your car","They know its color and its plates until you repaint it or change them."),
   R(Mo.Boxes,"m.box","The law","Rolling roadblocks","On wide roads police cars get around you and slow you down together."),
   R(Mo.Search,"m.search","The law","They search for you","Out of sight they go through the streets around the last place they saw you, one by one."),
   R(Mo.Hiding,"m.hide","The law","Hiding places","Parking garages, alleys, and rows of parked cars with your engine and lights off (N)."),
   R(Mo.Detective,"m.detective","The law","A detective on your case","Somebody follows your career and sets traps for you."),
   R(Mo.Budget,"m.budget","The law","Police as strong as the city's","The police budget and the number of stations decide how many come, and how fast."),
   R(Mo.Grudges,"m.grudge","Career","Rivals come looking for you","Somebody you wronged turns up behind you and wants a rematch, there and then."),
   R(Mo.Turf,"m.turf","Career","Crews fight for districts","Every district belongs to a crew. Win there to take it for yours."),
   R(Mo.Own,"m.own","Career","Races of your own","Put on a race: your streets, your entry fee, your prize."),
   R(Mo.Barns,"m.barn","Career","Barn finds","Rusty cars stand forgotten around the city. Find them and restore them."),
   R(Mo.Showroom,"m.show","Career","A garage to walk around in","Buy a hall for your collection and walk among your cars."),
   R(Mo.Picks,"m.picks","Career","Things to pick up in races","In capture the flag, paint the town and frenzy: grip, weight, nitro, and slowing down everyone else."),
   R(Mo.Dirt,"m.dirt","Career","Dirt, stadiums and rally stages","Races on closed tracks, and rally stages with a co-driver's notes."),
   R(Mo.Signs,"m.signs","Career","Hidden signs","Small signs on roofs, in alleys and past big jumps. They unlock parts and cars."),
   R(Mo.School,"m.school","Career","Driving school","Lessons in drifting, drafting and getting away."),
   R(Mo.Neon,"m.neon","Looks","Neon instruments","Metal, neon and paint for the gauge, the map and the messages. Off: the plain ones."),
   R(Mo.Fly,"m.fly","Looks","The menu flies through the city","Each page of the menu has a building of its own, and the camera flies there through your streets. Any key skips the flight. Off: the menu opens at once."),
   R(Mo.Cracks,"m.cracks","Looks","Cracked glass","The more your car is damaged, the more cracks there are around the picture."),
   R(Mo.Lens,"m.lens","Looks","Rain, snow and mud on the camera","Drops run down the lens in the rain, snowflakes melt on it, and mud sticks to it off the road."),
   R(Mo.Beams,"m.beams","Looks","Headlight beams","You see the light itself in fog, rain and at night."),
   R(Mo.Paint,"m.paint","Looks","Paint that shines","Metal flake, chrome and matte paint that answer to the light around the car."),
   R(Mo.Heat,"m.heat","Looks","Hot air","The air shimmers behind exhausts and over hot roads."),
   R(Mo.Loose,"m.loose","Looks","Parts that hang loose","Doors, hoods and bumpers come loose, swing, and fall off."),
   R(Mo.Haze,"m.haze","Looks","Tire smoke that stays","It drifts with the wind, and you can't see through it."),
   R(Mo.Hydrants,"m.hydrant","Looks","Hydrants that burst","They spray water, and the road gets slippery."),
   R(Mo.Broken,"m.broken","Looks","Bent lamp posts and signs","They bend, spark, and stay broken until the city repairs them."),
   R(Mo.Litter,"m.litter","Looks","Leaves and litter","Fast cars pull leaves, paper and dust along."),
   R(Mo.CrashCam,"m.crashcam","Looks","Slow motion for big crashes","The biggest wrecks are shown slowly, from outside."),
   R(Mo.Voices,"m.voices","Sounds","Every engine its own sound","Four cylinders, a V8, electric, turbo: you hear which one it is."),
   R(Mo.Echo,"m.echo","Sounds","Echo between walls","In tunnels, under bridges and between tall buildings."),
   R(Mo.Doppler,"m.doppler","Sounds","Pitch of passing cars","Sirens and cars sound higher as they come and lower as they go."),
   R(Mo.Crowd,"m.crowd","Sounds","Crowds that cheer","For close finishes, drifts and crashes."),
   R(Mo.Calm,"m.calm","Driving","Traffic keeps to the speed limit","While you drive. Off: city cars go about twice as fast as the signs allow, as the game has them."),
   R(Mo.Server,"m.server","Multiplayer","Racing only when you host","The city always runs at normal speed for everybody, nobody builds, and your guests stay in racer mode. Off: friends can build with you, and RaceLab only shows the cars.")};
  static readonly bool[] off=new bool[64];
  public static bool On(Mo m){return !off[(int)m];}
  public static void Put(Mo m,bool on){off[(int)m]=!on;}
  // A line of the settings file. False: not one of these.
  public static bool Read(string key,float v){foreach(Row r in All)if(r.Key==key){Put(r.Is,v>.5f);return true;}return false;}
  // Only what is switched off is written down: what comes later is on.
  public static void Write(List<string> into){foreach(Row r in All)if(!On(r.Is))into.Add(r.Key+"=0");}
  public static void Rows(List<RmItem> l){string at="";foreach(Row r in All){if(r.Group!=at){at=r.Group;l.Add(RmItem.Heading(at));}Mo m=r.Is;l.Add(RmItem.Flag(r.Name,()=>On(m),v=>Put(m,v),r.Hint));}}
 }
}
