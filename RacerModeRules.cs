using System;
using System.Collections.Generic;
namespace CitiesStreetRacing {
 // v21: what a race is run under (RmRules, on the event: "Race again" and the lists carry it), who is in it (RmFoe), how it
 // ended (RmWhy), and what the player does that counts for something (RmDeed, RacerMode.Did). Plain data: no engine calls.
 public enum RmWhy {Finished,Busted,TimeUp,KnockedOut,Wrecked,Forfeit}
 public sealed class RmFoe {public string Name="",Model="";public RmBuild B;public float Talent=.5f;public bool Mate,Boss;} // Model "": any car of the race's class. B null: parts like the player's
 public sealed class RmRules {
  public int Rivals=-1;public float Skill=-1f;               // less than 0: the player's own settings
  public RmFoe[] Foes;                                       // null: somebody picked at random
  public int Class=-1,Kind=-1;                               // only cars of this class (CarBook.Classes) or category (CarKind); -1: the player's own class, any category
  public int Bet;public bool Slip,Rolling;                   // Bet: the player's stake; Slip: the winner takes the car; Rolling: no grid, off from where they are
  public float Limit;                                        // seconds to begin with (0: none)
  public float Pay=1f;                                       // times the usual prize
  public bool Limited;public int Night=-1;                                       // v22: only for cars up to tonight's number (RacerModeCustom.cs)
  public string Tag="";public int Round;                     // whose race it is: "boss:3", "cup:2", "meet:17" ... (the one who made it knows)
  public RmRules Copy(){return (RmRules)MemberwiseClone();}
  public static readonly RmRules None=new RmRules();
 }
 public enum RmDeed {Drift,Jump,NearMiss,Combo,Smash,Crash,Takedown,TopSpeed,Metres,Escape,Busted,RaceDone,RaceWon,BossBeaten,CupWon,PinkWon,PinkLost,Found,CarBought,CarSold,Meet,CityChase,GhostBeaten,MateWon,SpeedTrap,Job,KnockedDown}
 // What a deed was: Points (drift points, metres, seconds in the air, m/s, dollars: as it is counted) and what it was about.
 public struct RmDid {public RmDeed What;public float Much;public string About;}
}
